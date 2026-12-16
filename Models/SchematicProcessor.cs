using System.Collections.Immutable;
using System.Linq;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Contrafactum;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Models;

/// <summary>
/// Domain-bridge node in the deep structure tree that converts non-temporal
/// <see cref="ChantSchematic"/> data (percent-space pitch degrees) into chronon-timed
/// surface entries (<see cref="SchematicProcessorOutput"/>).
///
/// Architectural position (Diatonic Modal Monophony Studio):
///   WordNode (produces ChantSchematic directly)
///     → SchematicProcessor (this node — converts to chronon-timed entries)
///       → feeds INTO the composition blackboard
///
/// The SchematicProcessor is a leaf-like node whose purpose is:
///   1. Accept a <see cref="ChantSchematic"/> (produced by the WordNode).
///   2. Distribute its own <see cref="DeepStructureNode.Length"/> (chronons) across the
///      pitch degrees proportionally, informed by the <see cref="TextureState"/> and
///      <see cref="Services.Generators.GregorianChant.Structure.RhythmApproach"/>.
///   3. Convert scale degrees → semitones → absolute MIDI pitches using
///      <see cref="ModalContract.DegreeToSemitone"/> and the finalis MIDI note.
///   4. Store the result in <see cref="Output"/> for the blackboard to consume.
///
/// Per copilot-instructions: generators do NOT write output directly to composition
/// surface channels.  The SchematicProcessor feeds INTO the blackboard, not directly
/// to the surface.
/// </summary>
public sealed class SchematicProcessor : DeepStructureNode
{
    // ──────────── Configuration ────────────

    /// <summary>
    /// Target surface channel index for the generated entries.
    /// Set by the generation coordinator before <see cref="Process"/> is called.
    /// </summary>
    public int TargetChannel { get; set; }

    /// <summary>
    /// Rhythmic interpretation approach governing the type of surface events emitted.
    /// <list type="bullet">
    ///   <item><see cref="Structure.RhythmApproach.PseudoMetric"/>: metric bars with <see cref="ZyNote"/> events.</item>
    ///   <item><see cref="Structure.RhythmApproach.Solesmes"/> /
    ///         <see cref="Structure.RhythmApproach.Semiological"/>:
    ///         a-metric bars with <see cref="ZyAMNote"/> events.</item>
    /// </list>
    /// (Solesmes still selects the near-equalist <see cref="SolesmesRhythmAllocator"/>
    /// for its durations; only the surface packaging is a-metric.)
    /// </summary>
    public RhythmApproach RhythmApproach { get; set; } = RhythmApproach.PseudoMetric;

    /// <summary>
    /// Name ID from the local assets list, used to identify the melody resource
    /// this processor's output belongs to. Corresponds to the Configuration Name ID
    /// in the <see cref="Views.Controls.ChantResourceStorageControl"/>.
    /// </summary>
    public string? ResourceNameId { get; set; }

    /// <summary>
    /// When true, the budget (<see cref="DeepStructureNode.Length"/>) already
    /// proportionally accounts for bridge notes that
    /// <see cref="ApplyClosurePolicy"/> may add.  The processor will not
    /// expand Length for bridge notes.
    ///
    /// Set by <see cref="ChantMelodyGenerator.ProcessAndEmitAll"/> when the budget
    /// comes from <see cref="ProportionalBudgetAllocator"/>, which distributes
    /// proportionally to <see cref="ChantSchematic.EstimatedChronons"/> — and that
    /// estimate already includes bridge notes.
    /// </summary>
    public bool BudgetIncludesBridgeNotes { get; set; }

    /// <summary>
    /// This word's span within its phrase, expressed as fractions in [0,1]
    /// (0 = phrase start, 1 = phrase end). Used only by the PseudoMetric
    /// metered-agogic gradient (<see cref="RhythmRealizationParameters.EnableMeteredGradient"/>)
    /// so the per-note note-length ramp spans the whole phrase rather than the
    /// single word. Defaults to the full window [0,1]; when left at the default
    /// the gradient degrades to a per-word ramp. Set by
    /// <see cref="Zylafaun.Services.Generators.GregorianChant.MetricSurfaceEmissionStrategy"/>.
    /// </summary>
    public double PhraseProgressStart { get; set; } = 0.0;

    /// <inheritdoc cref="PhraseProgressStart"/>
    public double PhraseProgressEnd { get; set; } = 1.0;

    /// <summary>
    /// True when this word holds the chant's last sounding note (the last word of the unit
    /// that has notes). D443 eighteenth amendment: only there may the Pseudo-metric page's
    /// "Whole (final only)" slider write a whole note; a word ending a phrase inside the chant
    /// carries the same final cadence mark and must not. Set by the emission strategies.
    /// </summary>
    public bool EndsTheChant { get; set; }

    /// <summary>
    /// The word's note lengths worked out for it across its phrase (D434 first amendment:
    /// the cadence approach reaching back over the word join, and the thesis broadening),
    /// one per sounding. When set and of the right length it replaces the lengths this
    /// processor makes, as the last step; null (the default) leaves them as made. Set by
    /// the emission strategies from <see cref="Services.Generators.GregorianChant.PhraseCadenceApproach"/>.
    /// </summary>
    public ulong[]? DurationOverride { get; set; }

    /// <summary>
    /// The word's phrase's Arsis Urgency and Thesis Ritardando amounts in [0, 1] (D443),
    /// handed to the Solesmes rhythm, where they set its shaping by melodic direction (an
    /// ascending run quickens, a descending run slows). Read only under Solesmes. Null (the
    /// default) leaves that shaping to the values stored with the Solesmes parameters. Set
    /// by the emission strategies from the unit's phrase amounts.
    /// </summary>
    public (double Arsis, double Thesis)? SolesmesBreath { get; set; }

    // ──────────── Output ────────────

    /// <summary>
    /// The timed entries produced by the most recent call to <see cref="Process"/>.
    /// Null before processing or when the parent provides no <see cref="ChantSchematic"/>.
    /// </summary>
    public SchematicProcessorOutput? Output { get; private set; }

    // ──────────── Processing ────────────

    /// <summary>
    /// Converts a <see cref="ChantSchematic"/> into chronon-timed surface entries.
    /// </summary>
    /// <param name="schematic">
    /// The chant schematic to process.  In the Diatonic Modal Monophony Studio pipeline,
    /// produced directly by the WordNode.
    /// </param>
    public void Process(ChantSchematic schematic)
    {
        Output = null;
        if (schematic is null || !schematic.IsValid)
            return;

        // Adopt the schematic's estimated duration when this node's Length
        // has not been allocated by the tree (still zero).
        bool budgetFromEstimate = false;
        if (Length == 0 && schematic.EstimatedChronons > 0)
        {
            Length = schematic.EstimatedChronons;
            budgetFromEstimate = true;
        }

        if (Length == 0)
            return;

        var normalizedDegrees = ApplyClosurePolicy(schematic.ClosurePolicy, schematic.Degrees);
        int count = normalizedDegrees.Length;

        // When closure policy added bridge notes the budget must grow
        // to accommodate them — but ONLY when Length was set externally (by the
        // tree) and the budget does not already account for them.
        //
        // Suppress expansion when:
        //   (a) budgetFromEstimate: Length was adopted from EstimatedChronons,
        //       which already includes bridge notes in its calculation.
        //   (b) BudgetIncludesBridgeNotes: Length came from
        //       ProportionalBudgetAllocator, which distributes proportionally
        //       to EstimatedChronons — so bridge notes are already covered
        //       in the proportional share.  Expanding again would double-count
        //       them, inflating the unit's footprint beyond its budget.
        int bridgeNotesAdded = count - schematic.Degrees.Length;
        if (bridgeNotesAdded > 0 && !budgetFromEstimate && !BudgetIncludesBridgeNotes)
            Length += (ulong)bridgeNotesAdded * ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        // When closure policy added bridge notes, extend the NoteFlags
        // array so the pseudo-metric allocator sees flags for every note.
        // Bridge notes are stepwise passing tones (internal neume → Short).
            // Cadence flags are migrated from the
        // old last note to the new last note because the bridge notes descend
        // to the true finalis.
        var noteFlags = schematic.NoteFlags;
        if (!noteFlags.IsDefaultOrEmpty && count > noteFlags.Length)
        {
            var extended = ImmutableArray.CreateBuilder<ChantNoteFlags>(count);
            extended.AddRange(noteFlags);

            // Migrate cadence flags from the original last note to the new last.
            const ChantNoteFlags cadenceMask =
                ChantNoteFlags.CadenceFinal |
                ChantNoteFlags.CadenceConfinal |
                ChantNoteFlags.CadenceInternal;
            int origLast = noteFlags.Length - 1;
            ChantNoteFlags migratedCadence = origLast >= 0
                ? extended[origLast] & cadenceMask
                : ChantNoteFlags.None;
            if (migratedCadence != ChantNoteFlags.None)
                extended[origLast] &= ~cadenceMask;

            for (int i = noteFlags.Length; i < count; i++)
                extended.Add(ChantNoteFlags.None);

            if (migratedCadence != ChantNoteFlags.None)
                extended[count - 1] |= migratedCadence;
            noteFlags = extended.MoveToImmutable();
        }
        else if (!noteFlags.IsDefaultOrEmpty && count < noteFlags.Length)
        {
            // Closure policy trimmed the tail (PermitFinalisResolution
            // dropped sub-finalis overshoot). Keep noteFlags length-aligned
            // with the new degree count and migrate any cadence flag from
            // the dropped last note to the new last note — the surviving
            // finalis is now where the cadence lands.
            const ChantNoteFlags cadenceMask =
                ChantNoteFlags.CadenceFinal |
                ChantNoteFlags.CadenceConfinal |
                ChantNoteFlags.CadenceInternal;
            int origLast = noteFlags.Length - 1;
            ChantNoteFlags migratedCadence = noteFlags[origLast] & cadenceMask;

            var trimmed = ImmutableArray.CreateBuilder<ChantNoteFlags>(count);
            for (int i = 0; i < count; i++)
                trimmed.Add(noteFlags[i]);

            if (migratedCadence != ChantNoteFlags.None && count > 0)
                trimmed[count - 1] |= migratedCadence;

            noteFlags = trimmed.MoveToImmutable();
        }

        // ── Repercussion (strophic) expansion ───────────────────────────────
        // A degree carrying a count > 1 is one structural note SOUNDED that many
        // times (bistropha = 2, tristropha = 3). Expand here — downstream of every
        // grammar gate and the schematic round-trip, but BEFORE the rhythm allocator —
        // so each sounding becomes a real note slot the allocator gives a full
        // note-value (the MULTIPLY time model) and EnforceApexAgogic shapes the run
        // long–short, and each sounding is independently floored and snapped to the
        // eighth grid below. Counts align to the LEADING degrees exactly as
        // SemitoneAdjustments do (trailing closure bridge notes sound once). When no
        // count exceeds 1 the block is skipped and the pipeline is byte-identical.
        int[]? repercussionStructuralIndex = null;
        int[]? repercussionAttackSubIndex = null;
        double[]? expandedAccents = null;
        int[]? expandedAdjustments = null;
        if (RepercussionExpansion.HasExpansion(schematic.RepercussionCounts))
        {
            (repercussionStructuralIndex, repercussionAttackSubIndex) =
                RepercussionExpansion.BuildIndexMaps(schematic.RepercussionCounts, count);

            normalizedDegrees =
                [.. RepercussionExpansion.ExpandValues(normalizedDegrees, repercussionStructuralIndex)];

            if (!noteFlags.IsDefaultOrEmpty)
                noteFlags = [.. RepercussionExpansion.ExpandFlags(
                    noteFlags, repercussionStructuralIndex, repercussionAttackSubIndex)];

            expandedAccents = RepercussionExpansion.ExpandAccents(
                schematic.AccentWeights.IsDefaultOrEmpty
                    ? Array.Empty<double>()
                    : schematic.AccentWeights,
                repercussionStructuralIndex, repercussionAttackSubIndex,
                RepercussionArticulationParameters.Current.TailAccentDamping,
                RepercussionArticulationParameters.Current.TailAccentFloor);

            if (!schematic.SemitoneAdjustments.IsDefaultOrEmpty)
                expandedAdjustments = RepercussionExpansion.ExpandValues(
                    schematic.SemitoneAdjustments, repercussionStructuralIndex);

            count = normalizedDegrees.Length;
        }

        // Select the rhythm allocator based on the current RhythmApproach.
        // - PseudoMetric: priority-ordered multiplier matrix (4:2:1:0.5).
        // - Solesmes: near-equalist elementary values with episema/cadence broadening.
        // - Semiological: flat currens core with injected cadence-approach broadening.
        // - No flags: uniform allocation fallback.
        // Each regime is a pluggable timing function over the same regime-blind
        // skeleton (the tenor rhythm-decoupling contract): same flags in, three
        // distinct duration streams out, junctions never relocated.
        ulong[] durations;

        if (RhythmApproach == RhythmApproach.Solesmes)
        {
            durations = !noteFlags.IsDefaultOrEmpty
                ? SolesmesRhythmAllocator.Allocate(
                    noteFlags, count, schematic.Texture, Length,
                    normalizedDegrees, SolesmesBreath)
                : AllocateChronons(count, schematic.Texture);
        }
        else if (RhythmApproach == RhythmApproach.Semiological)
        {
            durations = !noteFlags.IsDefaultOrEmpty
                ? SemiologicalRhythmAllocator.Allocate(
                    noteFlags, count, schematic.Texture, Length)
                : AllocateChronons(count, schematic.Texture);
        }
        else
        {
            durations = !noteFlags.IsDefaultOrEmpty
                ? PseudoMetricRhythmAllocator.Allocate(
                    noteFlags, count, schematic.Texture, Length, forceProportional: false,
                    normalizedDegrees, schematic.Mode,
                    PhraseProgressStart, PhraseProgressEnd, EndsTheChant)
                : AllocateChronons(count, schematic.Texture);
        }

        // Contrafactum repeat: freely re-roll the per-note durations (same pitches,
        // new timing; total span free to differ — Length is reconciled to the
        // emitted total below). No-op for ordinary words (salt 0), so their
        // durations are byte-identical.
        if (schematic.RhythmRerollSalt != 0)
            durations = ContrafactumDurationReroll.Reroll(durations, noteFlags, schematic.RhythmRerollSalt);

        // Tenor rhythm ornamentation (per-unit slider, set ambiently for the unit):
        // on recitation (Sustained) words, flatten the non-cadence CORE toward an even
        // currens as the slider falls from 1 (the active regime's full differentiation)
        // toward 0 (flat). Cadence/junction notes are left untouched — the rhythm
        // contract keeps boundaries strict and only the recitation core loose. The
        // default strength 1.0 is a no-op, so non-recitation words and units that never
        // set the slider stay byte-identical.
        double tenorRhythmStrength =
            Services.Generators.GregorianChant.Stochastic.TenorOrnamentationParameters.RhythmStrength;
        if (tenorRhythmStrength < 1.0
            && schematic.SegmentKind.GetCategory() == MelodicSegmentCategory.Sustained)
        {
            ApplyTenorRhythmOrnament(durations, noteFlags, tenorRhythmStrength);
        }

        // Quick ornament delivery (D280 second amendment, 2026-09-04): an
        // elaboration-inserted tone whose figure drew the QUICK delivery keeps the
        // short value (an eighth); its surplus time goes to the tone the figure
        // decorates (the first following non-quick note), so the word total — and
        // with it the bar math and the chronon estimate — is unchanged. An empty
        // mask (no quick figure in this word) leaves every duration alone.
        // D530 (2026-11-19, session choice): under Pseudo-metric the note ending a word is
        // not lengthened in writing (D443 seventeenth amendment), so a quick figure that
        // decorates the word's LAST note keeps the lengths the rhythm drew for its tones
        // and hands that note nothing; a figure decorating any other note is delivered
        // quick as before.
        if (!schematic.OrnamentQuickDelivery.IsDefaultOrEmpty)
            ApplyQuickOrnamentDelivery(
                durations, schematic.OrnamentQuickDelivery, repercussionStructuralIndex,
                lastNoteTakesNoSurplus: RhythmApproach == RhythmApproach.PseudoMetric
                    && PseudoMetricRhythmAllocator.Parameters.PseudoMetric);

        // D278 as amended: the LAST sounding of a repercussion run of 3+ gains a FIXED
        // chronon increment (his rule, corpus-checked; the absolute increment realizes
        // his velocity scaling — quick soundings gain proportionally more, long ones
        // less, and the run's count never reduces it). Applied after every allocator
        // and rhythm ornament so all three approaches take it, and before the
        // floor/snap chokepoint below; the eighth-note default keeps the eighth grid.
        // Increment 0 (the init default every pre-D278 recipe rehydrates to) is a no-op.
        if (repercussionStructuralIndex is not null)
        {
            var repParams = RepercussionArticulationParameters.Current;
            RepercussionExpansion.ApplyFinalSoundingExtension(
                durations, repercussionStructuralIndex, repercussionAttackSubIndex!,
                repParams.FinalSoundingExtensionChronons,
                repParams.FinalSoundingExtensionMinimumCount);
        }

        // "Fine" pseudo-metric words (PseudoMetric, ≥ 2 notes, flagged) may
        // *intentionally* carry sub-eighth values that are nonetheless grid-coherent at
        // every unit boundary: the sixteenth half of a dotted-eighth + sixteenth pair
        // (from the metered gradient's Extended realization, or from a sprinkled
        // sixteenth) always sums back to a quarter. Such words bypass both the
        // minimum-eighth floor and the eighth-grid snap below — either would destroy the
        // subdivision and shove the following notes off the grid. This is active when
        // the gradient is on OR the sixteenth-sprinkle weight is non-zero; every other
        // word still flows through both passes unchanged.
        var mensParams = PseudoMetricRhythmAllocator.Parameters;
        bool gradientWord =
            RhythmApproach == RhythmApproach.PseudoMetric
            && mensParams.PseudoMetric
            && (mensParams.EnableMeteredGradient || mensParams.UsageWeightPrimum > 0.0)
            && !noteFlags.IsDefaultOrEmpty
            && count >= 2;

        // Enforce minimum eighth-note durations.  This is the final
        // chokepoint before durations become TimedPitchEntry values —
        // every allocation path (pseudo-metric, Solesmes, AllocateChronons
        // fallback) must pass through here.
        if (!gradientWord)
            EnforcePseudoMetricMinimumEighth(durations);

        // Bar-grid integrity (metric pseudo-metricist only). Some upstream
        // paths can yield durations that are NOT whole multiples of the eighth
        // grid: a single-note word returns its raw budget
        // (PseudoMetricRhythmAllocator.Allocate) and a flag-less word falls back
        // to AllocateChronons, which splits the budget proportionally into
        // arbitrary chronon values. In a metric rhythm those off-grid durations
        // make every following note — and every bar line — drift, which is the
        // reported "bar line misalignment". The pseudo-metric body is already
        // snapped to {eighth,quarter,half,whole}; here we extend that guarantee
        // to EVERY emitted metric duration by snapping to the nearest eighth.
        // Durations already on the grid (incl. dotted-quarter cadences = 3×eighth)
        // are left untouched. A-metric approaches (Solesmes / Semiological) and
        // proportional (non-strict) pseudo-metric are intentionally left to float.
        if (RhythmApproach == RhythmApproach.PseudoMetric
            && PseudoMetricRhythmAllocator.Parameters.PseudoMetric
            && !gradientWord)
        {
            SnapDurationsToEighthGrid(durations);
        }

        // D523: under Pseudo-metric an ordinary word ends on a longer note (after the grid
        // snap above, which would round it away).
        if (ChantTempoCurve.ShapesByTempo(RhythmApproach, mensParams))
            LengthenOrdinaryWordEnd(durations, noteFlags, schematic.SegmentKind);

        // D434: the notes approaching a cadence never get shorter, in every rhythm. Last,
        // after every pass that sets a length, so nothing undoes it. A shorter note is
        // raised to the length of the note before it, so the values stay on the rhythm's
        // grid and the word grows by what the raised notes gain.
        bool[]? approachStartsAfter = null;
        if (!noteFlags.IsDefaultOrEmpty)
        {
            // The lengthened last sounding of a repercussion run (D278) keeps its length:
            // an approach begins after it.
            if (repercussionStructuralIndex is not null)
            {
                var repParams = RepercussionArticulationParameters.Current;
                approachStartsAfter = RepercussionExpansion.ExtendedSoundings(
                    repercussionStructuralIndex, repercussionAttackSubIndex!,
                    repParams.FinalSoundingExtensionChronons, repParams.FinalSoundingExtensionMinimumCount);
            }
            // D443 eighth amendment: an Initium's mark inside its phrase starts no thesis (an
            // initium is arsis). The chant's final mark always ends the phrase, so an Initium
            // carrying it keeps its approach; the phrase's plan (PhraseCadenceApproach) keeps any
            // other mark that ends the phrase.
            bool initiumInner = schematic.SegmentKind == MelodicSegmentKind.Initium
                && !noteFlags.Any(f => (f & ChantNoteFlags.CadenceFinal) != 0);
            if (!initiumInner)
                CadenceApproachSlowing.Apply(durations, noteFlags,
                    CadenceApproachSlowing.GridFor(RhythmApproach, mensParams), approachStartsAfter);
        }

        // D434 first amendment: the phrase's approach across its words, worked out by
        // PhraseCadenceApproach from this word's own lengths, replaces them when given.
        if (DurationOverride is { } given && given.Length == durations.Length)
            durations = (ulong[])given.Clone();

        var entries = ImmutableArray.CreateBuilder<TimedPitchEntry>();
        var contract = ModalContract.Get(schematic.Mode);

        // D488: a recitation word's recited pitch, carried on each of its notes — read from
        // the notes as they sound (D489: a struck repeat counts each time it is struck).
        int? recitedDegree = schematic.SegmentKind is MelodicSegmentKind.Tenor or MelodicSegmentKind.Flexa
            ? Services.Generators.GregorianChant.Grammar.RecitationOrnament.RecitedDegree(normalizedDegrees, contract.TenorDegree)
            : null;

        // SemitoneAdjustments is keyed to the original schematic degrees (before
        // closure-policy bridge notes were appended). Align by leading index;
        // any appended bridge notes carry an implicit zero adjustment.
        var adjustments = schematic.SemitoneAdjustments;
        bool hasAdjustments = !adjustments.IsDefaultOrEmpty
            && adjustments.Length == schematic.Degrees.Length;

        ulong cursor = 0;
        for (int i = 0; i < count; i++)
        {
            // Scale degree → semitones above finalis → absolute MIDI pitch
            int semitoneOffset = contract.DegreeToSemitone(normalizedDegrees[i]);
            if (expandedAdjustments is not null)
                semitoneOffset += expandedAdjustments[i];
            else if (hasAdjustments && i < adjustments.Length)
                semitoneOffset += adjustments[i];
            int midiPitch = schematic.FinalisMidi + semitoneOffset;
            double accent = expandedAccents is not null
                ? expandedAccents[i]
                : schematic.AccentWeights.IsDefaultOrEmpty
                    ? 0.5
                    : i < schematic.AccentWeights.Length
                        ? schematic.AccentWeights[i]
                        : schematic.AccentWeights[^1];

            // Stamp a progenitor link on every emitted entry — the entry index is the
            // join key that lets a downstream surface event resolve back to
            // the exact note slot in this schematic, and through it to the
            // originating word node.  Rests aren't constructed here, so the
            // rest-vs-note guard in TimedPitchEntry is preserved by the caller.
            int structuralIndex = repercussionStructuralIndex is null ? i : repercussionStructuralIndex[i];
            int attackSubIndex = repercussionAttackSubIndex is null ? 0 : repercussionAttackSubIndex[i];

            var progenitorLink = new ProgenitorLink(
                SchematicId: schematic.SchematicId,
                SourceWordId: schematic.SourceWordId,
                EntryIndex: structuralIndex,
                SegmentKind: schematic.SegmentKind,
                PhraseComponent: schematic.PhraseComponent,
                AttackSubIndex: attackSubIndex,
                // D483: the word's material tag travels with every note it made, so the
                // note can say which cell, stored word or figure it came from.
                SourceTag: schematic.CentoReference,
                // D483 first amendment: what the note is in the mode (the final, the
                // reciting tone) is read from its degree and the word's mode.
                Degree: normalizedDegrees[i],
                Mode: schematic.Mode,
                RecitedDegree: recitedDegree);

            // Chant role record (D124 chant half): mint the note's annotation from
            // what the schematic knows at this point — the expanded per-note flags,
            // the word's supply route and authored-formula region, the repercussion
            // maps, and the word's segment category. Written whole at emission and
            // copied verbatim onto the surface event.
            var mintedFlags = noteFlags.IsDefaultOrEmpty ? ChantNoteFlags.None : noteFlags[i];
            const ChantNoteFlags CadenceMask =
                ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
                | ChantNoteFlags.CadenceInternal | ChantNoteFlags.CadenceTenor;
            // D483: a note the closing rule ADDED after the word's own notes (the steps to
            // the final, ForceFinalis) is neither the word's supply nor a cell tone.
            bool isFinalisBridge = bridgeNotesAdded > 0 && structuralIndex >= schematic.Degrees.Length;
            bool inFormulaRegion = !isFinalisBridge
                && schematic.CellRegionStart >= 0
                && structuralIndex >= schematic.CellRegionStart;
            // D282: a per-note origin overlay outranks the two-region derivation —
            // it is how an elaboration-inserted ornament tone reads as inserted
            // while its authored neighbors keep AuthoredCell. Notes past the
            // overlay (an appended closure bridge) are the bridge's (D483).
            // A profile word's region is its closing figure (D483): its notes stay the
            // profile's, the formula position counting them.
            var origin = isFinalisBridge
                ? Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.FinalisBridge
                : !schematic.NoteOrigins.IsDefaultOrEmpty
                    && structuralIndex < schematic.NoteOrigins.Length
                ? schematic.NoteOrigins[structuralIndex]
                : inFormulaRegion
                    && schematic.SupplyRoute != Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.WordProfile
                    ? Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.AuthoredCell
                    : schematic.SupplyRoute;
            var function = (mintedFlags & CadenceMask) != 0
                ? Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.CadenceTone
                : schematic.SegmentKind.GetCategory() == MelodicSegmentCategory.Sustained
                    ? Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.RecitationTone
                    : schematic.SegmentKind.GetCategory() == MelodicSegmentCategory.Opening
                        ? Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.OpeningTone
                        : Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.FreeTone;
            var role = Services.Generators.GregorianChant.NoteRoles.ChantNoteRole.Make(
                noteFlags: mintedFlags,
                origin: origin,
                cadentialRole: (mintedFlags & CadenceMask) != 0 ? schematic.CadentialRole : null,
                isRepercussionRepetition: attackSubIndex > 0,
                formulaPosition: inFormulaRegion ? structuralIndex - schematic.CellRegionStart + 1 : 0,
                function: function,
                // D280 second amendment: the quick-delivery mark travels with the
                // note so the annotation display can say how the ornament was paced.
                isQuickDeliveryOrnament: !schematic.OrnamentQuickDelivery.IsDefaultOrEmpty
                    && structuralIndex < schematic.OrnamentQuickDelivery.Length
                    && schematic.OrnamentQuickDelivery[structuralIndex]);

            entries.Add(new TimedPitchEntry(
                MidiPitch: midiPitch,
                ChrononStart: cursor,
                ChrononDuration: durations[i],
                AccentWeight: accent,
                TargetChannel: TargetChannel)
            {
                ProgenitorLink = progenitorLink,
                Role = role
            });

            cursor += durations[i];
        }

        // Keep total chronons consistent with emitted durations.
        Length = cursor;

        Output = new SchematicProcessorOutput
        {
            Entries = entries.ToImmutable(),
            TotalChronons = cursor,
            Mode = schematic.Mode,
            FinalisMidi = schematic.FinalisMidi,
            ResourceNameId = ResourceNameId,
            NoteFlags = noteFlags.IsDefaultOrEmpty || noteFlags.Length != count
                ? ImmutableArray<ChantNoteFlags>.Empty
                : noteFlags,
            ApproachStartsAfter = approachStartsAfter is { } stops && stops.Length == count
                ? [.. stops]
                : ImmutableArray<bool>.Empty,
        };
    }

    /// <summary>
    /// Applies a melodic closure policy to a raw degree sequence, returning the
    /// REALIZED degrees the surface is emitted from (a finalis bridge may be
    /// appended, or a sub-finalis overshoot trimmed). Pure and idempotent for the
    /// no-op cases. Exposed so read-only consumers (e.g. the Word Editor, ISS-066)
    /// can reproduce the exact post-closure degree list the surface — and every
    /// <see cref="ProgenitorLink.EntryIndex"/> — is built over.
    /// </summary>
    public static ImmutableArray<int> ApplyClosurePolicy(
        MelodicClosurePolicy closurePolicy,
        ImmutableArray<int> degrees)
    {
        return closurePolicy switch
        {
            MelodicClosurePolicy.ForceFinalis => NormalizeEndingToFinalis(degrees),
            // Permitted finalis resolution: when an inflection/appendage word
            // touches the finalis as part of its descent, the soft-closure
            // contract is satisfied there. Any further descent past the
            // finalis (sub-tonic notes appended by stochastic descent bias)
            // is an overshoot — it shapes the gesture as a true cadence on
            // the wrong scale degree. Trim trailing sub-finalis notes back
            // to the last finalis touch. If the tail never reaches the
            // finalis the policy is a no-op (resolution is permitted, not
            // required).
            MelodicClosurePolicy.PermitFinalisResolution => TrimSubFinalisOvershoot(degrees),
            _ => degrees,
        };
    }

    private static ImmutableArray<int> TrimSubFinalisOvershoot(ImmutableArray<int> degrees)
    {
        if (degrees.IsDefaultOrEmpty)
            return degrees;

        // Only act if the sequence ends below the finalis. A sub-finalis
        // mid-phrase (passing tone) followed by a non-negative tail is fine.
        if (degrees[^1] >= 0)
            return degrees;

        // Walk back to the last index where the line touched the finalis (0).
        // Anything after that index is the overshoot to drop.
        int lastFinalisIdx = -1;
        for (int i = degrees.Length - 1; i >= 0; i--)
        {
            if (degrees[i] == 0)
            {
                lastFinalisIdx = i;
                break;
            }
        }

        // No finalis to anchor to — policy permits resolution but the
        // generator never offered one, so leave the line alone.
        if (lastFinalisIdx < 0)
            return degrees;

        // Already ends on the finalis with no trailing overshoot.
        if (lastFinalisIdx == degrees.Length - 1)
            return degrees;

        return ImmutableArray.Create(degrees, 0, lastFinalisIdx + 1);
    }

    private static ImmutableArray<int> NormalizeEndingToFinalis(ImmutableArray<int> degrees)
    {
        if (degrees.IsDefaultOrEmpty)
            return degrees;

        int last = degrees[^1];
        if (last == 0)
            return degrees;

        var bridge = ImmutableArray.CreateBuilder<int>();
        bridge.AddRange(degrees);

        int current = last;
        int guard = 0;
        while (current != 0 && guard++ < 32)
        {
            int next = current > 0 ? current - 1 : current + 1;
            bridge.Add(next);
            current = next;
        }

        return bridge.ToImmutable();
    }

    /// <summary>
    /// Quick ornament delivery (D280 second amendment, 2026-09-04): every note the
    /// schematic's <see cref="ChantSchematic.OrnamentQuickDelivery"/> mask marks true
    /// (an elaboration-inserted tone whose figure drew the quick delivery) is held at
    /// the eighth-note value; the chronons removed from it are added to the first
    /// following unmarked note — the tone the figure decorates — so the word's total
    /// is preserved exactly and every changed value stays on the eighth grid. Notes
    /// already at or under an eighth are untouched. The mask indexes STRUCTURAL notes;
    /// <paramref name="structuralIndex"/> (the repercussion expansion map) translates
    /// when the durations array holds expanded soundings, null when it does not.
    /// <para>D530: with <paramref name="lastNoteTakesNoSurplus"/> (Pseudo-metric), a figure
    /// whose receiver would be the word's last note is left at the lengths the rhythm drew,
    /// so that note — a cadence note in a cell word — is not lengthened in writing.</para>
    /// </summary>
    internal static void ApplyQuickOrnamentDelivery(
        ulong[] durations, ImmutableArray<bool> quickMask, int[]? structuralIndex,
        bool lastNoteTakesNoSurplus = false)
    {
        if (durations.Length == 0 || quickMask.IsDefaultOrEmpty) return;

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        bool IsQuick(int i)
        {
            int s = structuralIndex is null ? i : structuralIndex[i];
            return s >= 0 && s < quickMask.Length && quickMask[s];
        }

        for (int i = 0; i < durations.Length; i++)
        {
            if (!IsQuick(i) || durations[i] <= eighth) continue;

            int receiver = i + 1;
            while (receiver < durations.Length && IsQuick(receiver)) receiver++;
            if (receiver >= durations.Length)
            {
                // Defensive only: a figure is always inserted BEFORE an authored
                // tone, so a receiver exists; fall back to the note before the run.
                receiver = i - 1;
                while (receiver >= 0 && IsQuick(receiver)) receiver--;
                if (receiver < 0) continue;
            }

            if (lastNoteTakesNoSurplus && receiver == durations.Length - 1) continue;

            durations[receiver] += durations[i] - eighth;
            durations[i] = eighth;
        }
    }

    /// <summary>
    /// Flattens the recitation core toward an even currens by the tenor rhythm-ornament
    /// slider (<see cref="Services.Generators.GregorianChant.Stochastic.TenorOrnamentationParameters.RhythmStrength"/>).
    /// Non-cadence ("core") durations are blended toward their mean by (1 − strength);
    /// cadence-flagged notes are left fixed so boundary timing stays strict (the rhythm
    /// contract keeps the junctions strict and only the core loose). The core total is
    /// preserved exactly. strength = 1 → unchanged; strength = 0 → a uniform core.
    /// </summary>
    internal static void ApplyTenorRhythmOrnament(
        ulong[] durations, ImmutableArray<ChantNoteFlags> noteFlags, double strength)
    {
        if (durations.Length == 0) return;
        strength = strength < 0 ? 0 : strength > 1 ? 1 : strength;

        const ChantNoteFlags cadenceMask =
            ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
            | ChantNoteFlags.CadenceTenor | ChantNoteFlags.CadenceInternal;
        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == durations.Length;

        var core = new List<int>(durations.Length);
        ulong coreSum = 0;
        for (int i = 0; i < durations.Length; i++)
        {
            if (hasFlags && (noteFlags[i] & cadenceMask) != 0) continue;
            core.Add(i);
            coreSum += durations[i];
        }
        if (core.Count < 2 || coreSum == 0) return;

        double mean = (double)coreSum / core.Count;
        ulong assigned = 0;
        for (int k = 0; k < core.Count - 1; k++)
        {
            int idx = core[k];
            double blended = durations[idx] * strength + mean * (1.0 - strength);
            ulong v = (ulong)System.Math.Max(1.0, System.Math.Round(blended));
            durations[idx] = v;
            assigned += v;
        }
        // The last core note absorbs the rounding remainder so the core total is exact.
        int lastIdx = core[^1];
        durations[lastIdx] = coreSum > assigned ? coreSum - assigned : 1;
    }

    private static void EnforcePseudoMetricMinimumEighth(ulong[] durations)
    {
        if (durations.Length == 0) return;

        ulong minDur = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

        ulong deficit = 0;
        for (int i = 0; i < durations.Length; i++)
        {
            if (durations[i] < minDur)
            {
                deficit += minDur - durations[i];
                durations[i] = minDur;
            }
        }

        if (deficit == 0) return;

        var donors = Enumerable.Range(0, durations.Length)
            .Where(i => durations[i] > minDur)
            .OrderByDescending(i => durations[i])
            .ToArray();

        foreach (int i in donors)
        {
            if (deficit == 0) break;
            ulong spare = durations[i] - minDur;
            if (spare == 0) continue;
            ulong take = spare >= deficit ? deficit : spare;
            durations[i] -= take;
            deficit -= take;
        }

        // If deficit remains, all notes are still floor-clamped; total duration expands.
    }

    /// <summary>
    /// D523 (his "yes, build it" 2026-11-17, to: "the last note of each ordinary word, half as
    /// long again: that crotchet becomes a dotted crotchet"): under Pseudo-metric the last note
    /// of an ordinary (Body) word of two notes or more is made half as long again — drawn, an
    /// eighth becomes a dotted eighth; written at twice (D519), a crotchet becomes a dotted
    /// crotchet. Only where that note is still the ordinary eighth and carries no cadence mark
    /// (a Body word ending on the final is a cadence and is already longer); a one-note word
    /// keeps its eighth (D481). The word grows by a sixteenth drawn, so the next word begins a
    /// written quaver off the beat until another ordinary word puts it back.
    /// </summary>
    internal static void LengthenOrdinaryWordEnd(
        ulong[] durations, ImmutableArray<ChantNoteFlags> noteFlags, MelodicSegmentKind kind)
    {
        if (kind != MelodicSegmentKind.Body || durations.Length < 2)
            return;
        int last = durations.Length - 1;
        if (!noteFlags.IsDefaultOrEmpty && noteFlags.Length == durations.Length
            && CadenceApproachSlowing.IsCadenceMark(noteFlags[last]))
            return;
        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        if (durations[last] == eighth)
            durations[last] = eighth + eighth / 2;
    }

    /// <summary>
    /// Snaps each duration to the nearest whole multiple of an eighth note so
    /// metric output tiles the bar grid exactly (no cumulative drift / off-grid
    /// bar lines). Durations already on the grid — eighth, quarter, dotted-quarter
    /// (3×eighth), half, whole, etc. — are left unchanged; only genuinely off-grid
    /// values move. Never snaps below a single eighth.
    /// </summary>
    private static void SnapDurationsToEighthGrid(ulong[] durations)
    {
        const ulong unit = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        for (int i = 0; i < durations.Length; i++)
        {
            ulong rem = durations[i] % unit;
            if (rem == 0) continue;

            ulong down = durations[i] - rem;
            durations[i] = (rem * 2 >= unit) ? down + unit : down;
            if (durations[i] < unit) durations[i] = unit;
        }
    }

    // ──────────── Surface emission ────────────

    /// <summary>
    /// Emits the most recent <see cref="Output"/> as concrete surface events
    /// (<see cref="ZyNote"/> or <see cref="ZyAMNote"/>) packaged in a
    /// <see cref="SurfaceEmission"/> bundle.
    ///
    /// The <see cref="RhythmApproach"/> determines whether metric or a-metric
    /// events are produced.  Returns null when <see cref="Output"/> is null/empty.
    /// </summary>
    /// <param name="measureNumber">Measure number for the generated bar (1-based).</param>
    public SurfaceEmission? Emit(int measureNumber = 1)
        => SchematicSurfaceEmitter.Emit(Output, RhythmApproach, TargetChannel, measureNumber);

    // ──────────── Duration allocation ────────────

    /// <summary>
    /// Distributes the node's chronon <see cref="DeepStructureNode.Length"/> across
    /// <paramref name="noteCount"/> notes using integer arithmetic with exact-sum
    /// remainder distribution (same algorithm as ChantDeepStructureProjector).
    ///
    /// The <paramref name="texture"/> influences weighting:
    ///   - Recitative: uniform (all notes equal duration)
    ///   - SemiOrnate: uniform (slight bias possible in future)
    ///   - Ornate: front-weighted (first notes get more time for melismatic expansion)
    /// </summary>
    private ulong[] AllocateChronons(int noteCount, TextureState texture)
    {
        if (noteCount <= 0)
            return [];

        if (noteCount == 1)
            return [Length];

        var lengths = new ulong[noteCount];
        double[] weights = BuildWeights(noteCount, texture);
        double totalWeight = 0;
        for (int i = 0; i < noteCount; i++)
            totalWeight += weights[i];

        // Floor pass
        ulong allocated = 0;
        var fractions = new double[noteCount];
        for (int i = 0; i < noteCount; i++)
        {
            double exact = (weights[i] / totalWeight) * Length;
            lengths[i] = (ulong)exact;
            fractions[i] = exact - lengths[i];
            allocated += lengths[i];
        }

        // Distribute remainder by largest-fractional-part
        ulong remainder = Length - allocated;
        if (remainder > 0)
        {
            var indices = Enumerable.Range(0, noteCount)
                .OrderByDescending(i => fractions[i])
                .ToArray();

            for (int r = 0; r < (int)remainder && r < noteCount; r++)
                lengths[indices[r]]++;
        }

        return lengths;
    }

    private static double[] BuildWeights(int count, TextureState texture)
    {
        var weights = new double[count];

        switch (texture)
        {
            case TextureState.Ornate:
                // Front-weighted: first note gets double weight for melismatic expansion
                for (int i = 0; i < count; i++)
                    weights[i] = i == 0 ? 2.0 : 1.0;
                break;

            case TextureState.Recitative:
            case TextureState.SemiOrnate:
            default:
                // Uniform distribution
                Array.Fill(weights, 1.0);
                break;
        }

        return weights;
    }

    public override string ToString() =>
        $"SchematicProcessor '{Name}' [{Offset}, {Offset + Length}) " +
        $"Ch={TargetChannel} Entries={Output?.Entries.Length ?? 0}";
}

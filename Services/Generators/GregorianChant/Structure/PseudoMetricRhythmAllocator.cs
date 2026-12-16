using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Converts a <see cref="Models.ChantSchematic"/> pitch list and its associated
/// <see cref="ChantNoteFlags"/> into discrete rhythmic durations following the
/// 18th-century French pseudo-metric tradition (<i>plein-chant musical</i>).
///
/// <para><b>Core ratio</b>: a 2:1 proportional system with four quantized multipliers:</para>
/// <list type="table">
///   <listheader><term>Category</term><description>Multiplier (V_i)</description></listheader>
///   <item><term>Maxim (Double Square)</term><description>4.0 — CadenceFinal</description></item>
///   <item><term>Long (Stemmed Square)</term><description>2.0 — AccentWord, CadenceConfinal</description></item>
///   <item><term>Normal (Square)</term><description>1.0 — StartOfSyllable, default</description></item>
///   <item><term>Short (Diamond/Lozenge)</term><description>0.5 — Liquescent, internal neume notes</description></item>
/// </list>
///
/// <para>Assignment uses a priority-ordered decision matrix (first match wins),
/// followed by contextual post-processing for Quilisma preparation, prosodic
/// cadence patterns (spondaic/dactylic), and texture-based overrides.</para>
///
/// <para>After all V_i values are assigned they are globally scaled so that
/// <c>Sum(Duration_i) == budgetChronons</c>.</para>
/// </summary>
public static class PseudoMetricRhythmAllocator
{
    // ════════════════════════════════════════════════════════════════
    // Pseudo-metric multiplier constants
    // ════════════════════════════════════════════════════════════════

    private const double Maxim = 4.0;
    private const double Long = 2.0;
    private const double Normal = 1.0;
    private const double Short = 0.5;

    private static RhythmRealizationParameters _parameters = RhythmRealizationParameters.PlaygroundDefault;

    public static RhythmRealizationParameters Parameters
    {
        get => ChantGenerationOptions.Current?.PseudoMetricRhythm ?? _parameters;
        set => _parameters = value ?? RhythmRealizationParameters.PlaygroundDefault;
    }

    // ════════════════════════════════════════════════════════════════
    // Public API
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Assigns pseudo-metric multipliers to each pitch in the schematic and scales
    /// them to fit <paramref name="budgetChronons"/>, returning exact chronon
    /// durations that sum to the budget.
    /// </summary>
    /// <param name="noteFlags">
    /// Per-note structural/performance flags.  When empty, every note receives
    /// the <see cref="Normal"/> multiplier (uniform allocation).
    /// </param>
    /// <param name="noteCount">Number of pitches in the schematic.</param>
    /// <param name="texture">
    /// Texture state controlling override behavior:
    /// <list type="bullet">
    ///   <item><b>Recitative</b>: inhibits the internal-neume-note rule (Rule 7).</item>
    ///   <item><b>Ornate</b>: MelodyPeak notes that would otherwise default get Normal instead of Short.</item>
    ///   <item><b>SemiOrnate</b>: follows the matrix as written.</item>
    /// </list>
    /// </param>
    /// <param name="budgetChronons">
    /// Total chronon budget.  The returned durations will sum exactly to this value.
    /// </param>
    /// <returns>
    /// Array of <paramref name="noteCount"/> chronon durations summing to
    /// <paramref name="budgetChronons"/>.  Empty array when
    /// <paramref name="noteCount"/> ≤ 0 or <paramref name="budgetChronons"/> is 0.
    /// </returns>
    public static ulong[] Allocate(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture,
        ulong budgetChronons,
        bool forceProportional = false,
        ImmutableArray<int> degrees = default,
        int mode = 0,
        double phraseStart = 0.0,
        double phraseEnd = 1.0,
        bool endsTheChant = false)
    {
        if (noteCount <= 0 || budgetChronons == 0)
            return [];

        var p = Parameters;

        // D481: a one-note word takes the length the rhythm gives any note of its kind — in
        // the strict and metered realizations an eighth for a plain note, a cadence note's
        // floor for a cadence note — not the whole time set aside for the word, which made a
        // one-note word a minim and, through the cadence approach (D434), every later note of
        // its phrase too. Only the proportional realization, which shares the word's time
        // among its notes, gives a lone note the word's time.
        if (noteCount == 1 && !(p.PseudoMetric && !forceProportional))
            return [budgetChronons];

        // Phase 1: Assign raw multipliers via the priority decision matrix.
        double[] multipliers = AssignMultipliers(noteFlags, noteCount, texture, p);

        // Phase 2: Apply contextual post-processing (Quilisma, prosodic cadence).
        ApplyQuilismaRule(multipliers, noteFlags, noteCount, p);
        ApplyProsodicCadenceLogic(multipliers, noteFlags, noteCount, p);

        // Phase 2c: Apply user-facing ratio parameters to multipliers.
        ApplyRatioParameters(multipliers, noteFlags, noteCount, p);

        if (p.PseudoMetric && p.EnableMeteredGradient && !forceProportional)
        {
            // Metered realization on the bar grid. The Strict/Free dropdown distinction
            // is GradientRealization (0 = Strict, 1 = Free):
            //
            //   • STRICT (our non-historical sense): an even-eighth body whose ONLY
            //     differentiation is a bounded, strength-scaled broadening INTO each
            //     cadence (RealizeStrictMetered). Deterministic — no phrase-position
            //     ramp, no random draw. Arsis–thesis within the body is carried by the
            //     dynamics layer, not by note length; rhythm marks only the local
            //     settling at each thesis (cadence).
            //   • FREE: the weighted note values, graduated in mid-phrase by added
            //     16ths/32nds/64ths (RealizeMeteredGradient). Its per-phrase ramp was
            //     removed (D443 first amendment); the Arsis / Thesis drawer shapes tempo.
            //
            // Both are self-contained and grid-coherent (every unit is a whole multiple
            // of an eighth), so the matrix-era shaping / float agogic / SnapDurationsToGrid
            // passes are bypassed; only the (total-preserving) cadence floor and the
            // opt-in Duration-Rate embellishments are layered on top.
            bool strict = p.GradientRealization < 0.5;
            var metered = strict
                ? RealizeStrictMetered(noteFlags, noteCount, p)
                : RealizeMeteredGradient(multipliers, noteFlags, noteCount, p, phraseStart, phraseEnd);
            EnforceCadenceMinimums(metered, noteFlags);
            ApplyDurationRates(metered, noteFlags, degrees, p, phraseStart, phraseEnd, endsTheChant);
            return metered;
        }

        if (p.PseudoMetric && !forceProportional)
        {
            // Pseudo-metric: snap each multiplier to a fixed chronon value.
            // Global shaping and terminal constraints are bypassed so that
            // every note of a given category has identical duration.
            var strictDurations = QuantizeToFixed(multipliers, noteFlags, p);
            EnforceCadenceApproachDominance(strictDurations, noteFlags, p, preserveTotal: false);
            EnforceLeapFulfillmentAgogic(strictDurations, noteFlags, degrees, p, preserveTotal: false);
            EnforceApexAgogic(strictDurations, noteFlags, degrees, mode, p, preserveTotal: false);
            EnforceMoraVocis(strictDurations, noteFlags, p, preserveTotal: false);

            // Phase 5: Cluster thinning then redistribution.
            ApplyClusterThinning(strictDurations, noteFlags, p);
            ApplyClusterRedistribution(strictDurations, noteFlags, p);

            // Phase 6: Blend toward equal (Volpiano) durations.
            ApplyParameterizationBlend(strictDurations, p.ParameterizationBlend);

            // Final grid realignment: post-processing phases (cluster
            // redistribution, blend, mora vocis) use floating-point
            // interpolation that can push durations off the pseudo-metric grid.
            // Re-snap every duration to the nearest standard level so the
            // pseudo-metric contract is honoured in the emitted output.
            SnapDurationsToGrid(strictDurations);

            // Cadence/mediatio minimum-duration rule also applies in strict mode:
            // dotted-quarter floor on Final, quarter floor on Confinal/Internal.
            EnforceCadenceMinimums(strictDurations, noteFlags);

            // Duration-Rate embellishments: sprinkled sixteenths + whole-note final.
            // Runs last so the fixed-grid passes above don't snap the sixteenths away.
            ApplyDurationRates(strictDurations, noteFlags, degrees, p, phraseStart, phraseEnd, endsTheChant);

            return strictDurations;
        }

        // Phase 2b: Apply global modal/obligation shaping (proportional mode only).
        ApplyGlobalShaping(multipliers, noteFlags, noteCount, p);

        // Phase 3: Scale multipliers → exact chronon durations.
        var durations = ScaleToChronons(multipliers, budgetChronons);

        // Phase 4: Enforce terminal cadence plausibility constraints.
        EnforceTerminalConstraints(durations, noteFlags, noteCount, p);
        EnforceCadenceApproachDominance(durations, noteFlags, p, preserveTotal: true);
        EnforceLeapFulfillmentAgogic(durations, noteFlags, degrees, p, preserveTotal: true);
        EnforceApexAgogic(durations, noteFlags, degrees, mode, p, preserveTotal: true);
        EnforceMoraVocis(durations, noteFlags, p, preserveTotal: true);

        // Phase 5: Cluster thinning then redistribution (proportional mode).
        ApplyClusterThinning(durations, noteFlags, p);
        ApplyClusterRedistribution(durations, noteFlags, p);

        // Phase 6: Blend toward equal (Volpiano) durations.
        ApplyParameterizationBlend(durations, p.ParameterizationBlend);

        // Final safety net: ensure no duration is below an eighth note.
        EnforceMinimumEighth(durations);

        // Cadence/mediatio minimum-duration rule (per chant rhythm spec):
        //   • CadenceFinal     → at least a dotted quarter (no eighth finals).
        //   • CadenceConfinal  → at least a quarter (mediatio: phrase-medial).
        //   • CadenceInternal  → at least a quarter (mediatio: word-medial).
        // Eighth notes are musically inadmissible at these structural points.
        EnforceCadenceMinimums(durations, noteFlags);

        return durations;
    }

    /// <summary>
    /// Returns the raw pseudo-metric multipliers without scaling.  Useful for
    /// inspection and testing of the decision matrix in isolation.
    /// </summary>
    public static double[] ComputeMultipliers(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture)
    {
        if (noteCount <= 0)
            return [];

        var p = Parameters;
        double[] multipliers = AssignMultipliers(noteFlags, noteCount, texture, p);
        ApplyQuilismaRule(multipliers, noteFlags, noteCount, p);
        ApplyProsodicCadenceLogic(multipliers, noteFlags, noteCount, p);
        ApplyGlobalShaping(multipliers, noteFlags, noteCount, p);
        return multipliers;
    }

    /// <summary>
    /// Computes the total chronon duration that pseudo-metric quantization
    /// will produce for the given note flags. Runs phases 1–2 (decision matrix +
    /// contextual post-processing), snaps each multiplier to a fixed chronon value,
    /// and sums them.  This allows <see cref="ChantWordProjector.EstimateChronons"/>
    /// to predict the exact total without duplicating logic.
    /// </summary>
    public static ulong EstimatePseudoMetricChronons(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture,
        ImmutableArray<int> degrees = default,
        int mode = 0)
    {
        if (noteCount <= 0)
            return 0;
        // D481: a single note is realized as any note is (an eighth when plain), so it is
        // estimated the same way; it was estimated at a quarter, which also set the time a
        // one-note word was given in Solesmes and Semiological.

        var p = Parameters;

        // Strict metered (the dropdown's "Pseudo-metric"): even-eighth body + bounded
        // cadence broadening. Predict by running the SAME deterministic realization and
        // summing, so EstimatedChronons stays in lockstep with the emitted footprint —
        // breath-gap and budget math then see the real, mostly-eighth length rather than
        // the larger category-based total the proportional mirror below would predict.
        if (p.EnableMeteredGradient && p.GradientRealization < 0.5
            && !noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount)
        {
            var strictMetered = RealizeStrictMetered(noteFlags, noteCount, p);
            ulong sumStrict = 0;
            for (int i = 0; i < strictMetered.Length; i++)
                sumStrict += strictMetered[i];
            return sumStrict;
        }
        double[] multipliers = AssignMultipliers(noteFlags, noteCount, texture, p);
        ApplyQuilismaRule(multipliers, noteFlags, noteCount, p);
        ApplyProsodicCadenceLogic(multipliers, noteFlags, noteCount, p);
        // Phase 2c: user-facing ratio tuning. The live Allocate path runs this
        // before quantization; omitting it caused the estimator to predict a
        // much larger total than the allocator emits when the user has dialled
        // down ShortToNormalRatio (random demotion of normals to shorts) or
        // LongToNormalRatio (scaling of longs toward normal).
        ApplyRatioParameters(multipliers, noteFlags, noteCount, p);

        var strictDurations = QuantizeToFixed(multipliers, noteFlags, p);
        EnforceCadenceApproachDominance(strictDurations, noteFlags, p, preserveTotal: false);
        // Leap-fulfillment agogic: lengthens the cadence terminal when the
        // approach contains a melodic leap. The estimator must mirror this
        // to stay in sync with the allocator's emitted total.
        EnforceLeapFulfillmentAgogic(strictDurations, noteFlags, degrees, p, preserveTotal: false);
        // Apex agogic lengthens a repeated up-arch apex's first note; in strict
        // mode it expands the total, so the estimator must mirror it to predict
        // the allocator's emitted total exactly.
        EnforceApexAgogic(strictDurations, noteFlags, degrees, mode, p, preserveTotal: false);
        EnforceMoraVocis(strictDurations, noteFlags, p, preserveTotal: false);

        // Mirror the same post-processing phases that Allocate applies
        // so the estimate exactly predicts the allocated total.
        ApplyClusterThinning(strictDurations, noteFlags, p);
        ApplyClusterRedistribution(strictDurations, noteFlags, p);
        ApplyParameterizationBlend(strictDurations, p.ParameterizationBlend);
        SnapDurationsToGrid(strictDurations);

        // Final cadence minimums (dotted-quarter on Final, quarter on
        // Confinal/Internal). Allocate applies this last; the estimator must too.
        EnforceCadenceMinimums(strictDurations, noteFlags);

        ulong total = 0;
        for (int i = 0; i < strictDurations.Length; i++)
            total += strictDurations[i];
        return total;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 1: Priority-ordered decision matrix
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Evaluates each note against the priority-ordered rule table.
    /// First matching rule wins.
    ///
    /// | Priority | Condition                          | V_i                         |
    /// |----------|------------------------------------|---------------------------  |
    /// | 1        | CadenceFinal                       | MoraVocisFinalMult (2.0)    |
    /// | 2        | CadenceTenor                       | CadenceTenorMult (1.75)     |
    /// | 3        | CadenceConfinal                    | Long (2.0)                  |
    /// | 4        | CadenceInternal                    | CadenceInternalMult (1.5)   |
    /// | 5        | Quilisma                           | Short (0.5)                 |
    /// | 6        | AccentWord                         | Long (2.0)                  |
    /// | 7        | StartOfSyllable                    | Normal (1.0)                |
    /// | 8        | Liquescent                         | Short (0.5)                 |
    /// | 9        | NOT StartOfNeume (internal neume)  | Short (0.5)                 |
    /// | 10       | Default                            | Normal (1.0)                |
    ///
    /// Texture overrides applied inline:
    /// - Recitative: Rule 8 is inhibited (internal neume notes get 1.0).
    /// - Ornate: If Rule 9 is reached AND MelodyPeak is set, assign 1.0.
    /// </summary>
    private static double[] AssignMultipliers(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture,
        RhythmRealizationParameters p)
    {
        var multipliers = new double[noteCount];
        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount;

        for (int i = 0; i < noteCount; i++)
        {
            if (!hasFlags)
            {
                multipliers[i] = p.NormalMultiplier;
                continue;
            }

            var f = noteFlags[i];

            // Priority 1: CadenceFinal (mora vocis — doubled relative to syllabic notes)
            if ((f & ChantNoteFlags.CadenceFinal) != 0)
            {
                multipliers[i] = p.MoraVocisFinalMultiplier;
                continue;
            }

            // Priority 2: CadenceTenor (imperfect cadence on the modal Tenor)
            // These carry both CadenceTenor and CadenceConfinal, so check before
            // the general CadenceConfinal rule.
            if ((f & ChantNoteFlags.CadenceTenor) != 0)
            {
                multipliers[i] = p.CadenceTenorMultiplier;
                continue;
            }

            // Priority 3: CadenceConfinal (phrase-level medial cadence)
            if ((f & ChantNoteFlags.CadenceConfinal) != 0)
            {
                multipliers[i] = p.LongMultiplier;
                continue;
            }

            // Priority 4: CadenceInternal (word-level boundary; minor structural pause)
            if ((f & ChantNoteFlags.CadenceInternal) != 0)
            {
                multipliers[i] = p.CadenceInternalMultiplier;
                continue;
            }

            // Priority 5: Quilisma (short passing note; preparation handled in Phase 2)
            if ((f & ChantNoteFlags.Quilisma) != 0)
            {
                multipliers[i] = p.ShortMultiplier;
                continue;
            }

            // Priority 6: AccentWord
            if ((f & ChantNoteFlags.AccentWord) != 0)
            {
                multipliers[i] = p.LongMultiplier;
                continue;
            }

            // Priority 7: StartOfSyllable
            if ((f & ChantNoteFlags.StartOfSyllable) != 0)
            {
                multipliers[i] = p.NormalMultiplier;
                continue;
            }

            // Priority 8: Liquescent
            if ((f & ChantNoteFlags.Liquescent) != 0)
            {
                multipliers[i] = p.ShortMultiplier;
                continue;
            }

            // Priority 9: Internal neume note (NOT StartOfNeume)
            // Recitative override: inhibit this rule — treat all notes as Normal.
            if ((f & ChantNoteFlags.StartOfNeume) == 0 && texture != TextureState.Recitative)
            {
                multipliers[i] = p.ShortMultiplier;
                continue;
            }

            // Priority 10: Default
            // Ornate override: MelodyPeak notes that reach the default get Normal
            // (ensuring melodic high points remain stable rather than falling to Short).
            if (texture == TextureState.Ornate && (f & ChantNoteFlags.MelodyPeak) != 0)
            {
                multipliers[i] = p.NormalMultiplier;
                continue;
            }

            multipliers[i] = p.NormalMultiplier;
        }

        return multipliers;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 2: Contextual post-processing
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Quilisma preparation rule (Section 3A of the spec):
    /// When a Quilisma is found at position i, force-lengthen the preceding
    /// note to Long (2.0), set the Quilisma itself to Short (0.5), and
    /// normalize the goal note (i+1) to Normal (1.0).
    /// </summary>
    private static void ApplyQuilismaRule(
        double[] multipliers,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        RhythmRealizationParameters p)
    {
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != noteCount)
            return;

        for (int i = 0; i < noteCount; i++)
        {
            if ((noteFlags[i] & ChantNoteFlags.Quilisma) == 0)
                continue;

            // Quilisma itself is Short (already set by the matrix, but ensure it).
            multipliers[i] = p.ShortMultiplier;

            // Force-lengthen the preceding note (preparation).
            if (i > 0)
                multipliers[i - 1] = p.LongMultiplier;

            // Normalize the goal note to Normal.
            if (i + 1 < noteCount)
                multipliers[i + 1] = p.NormalMultiplier;
        }
    }

    private static void EnforceCadenceApproachDominance(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        RhythmRealizationParameters p,
        bool preserveTotal)
    {
        if (durations.Length < 2)
            return;
        if (p.CadenceApproachDominanceScope == CadenceDominanceScope.Disabled)
            return;
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != durations.Length)
            return;

        for (int cadenceIndex = 1; cadenceIndex < durations.Length; cadenceIndex++)
        {
            if (!IsCadenceTarget(noteFlags[cadenceIndex], p.CadenceApproachDominanceScope))
                continue;

            int approachStart = Math.Max(0, cadenceIndex - 3);
            ulong approachMax = 0;
            for (int i = approachStart; i < cadenceIndex; i++)
                approachMax = Math.Max(approachMax, durations[i]);

            if (durations[cadenceIndex] > approachMax)
                continue;

            ulong requiredBoost = (approachMax + 1UL) - durations[cadenceIndex];
            if (requiredBoost == 0)
                continue;

            if (!preserveTotal)
            {
                durations[cadenceIndex] += requiredBoost;
                continue;
            }

            ulong borrowed = BorrowChrononsForCadence(durations, cadenceIndex, requiredBoost);
            durations[cadenceIndex] += borrowed;
        }
    }

    private static bool IsCadenceTarget(ChantNoteFlags flags, CadenceDominanceScope scope)
    {
        bool isFinal = (flags & ChantNoteFlags.CadenceFinal) != 0;
        bool isConfinal = (flags & ChantNoteFlags.CadenceConfinal) != 0;
        bool isInternal = (flags & ChantNoteFlags.CadenceInternal) != 0;
        // CadenceTenor (half-cadence on the modal dominant) is structurally a
        // medial cadence and therefore must be subject to approach-dominance
        // alongside CadenceConfinal/CadenceInternal.  Without this, a tenor
        // half-cadence terminal can land on a note shorter than its approach.
        bool isTenor = (flags & ChantNoteFlags.CadenceTenor) != 0;

        return scope switch
        {
            CadenceDominanceScope.FinalOnly => isFinal,
            CadenceDominanceScope.FinalAndMedial => isFinal || isConfinal || isInternal || isTenor,
            _ => false
        };
    }

    private static ulong BorrowChrononsForCadence(ulong[] durations, int cadenceIndex, ulong needed)
    {
        ulong borrowed = 0;

        for (int i = cadenceIndex - 1; i >= 0 && borrowed < needed; i--)
        {
            if (i >= cadenceIndex - 3)
                borrowed += BorrowFromIndex(durations, i, needed - borrowed);
        }

        for (int i = cadenceIndex - 1; i >= 0 && borrowed < needed; i--)
        {
            if (i < cadenceIndex - 3)
                borrowed += BorrowFromIndex(durations, i, needed - borrowed);
        }

        for (int i = durations.Length - 1; i > cadenceIndex && borrowed < needed; i--)
            borrowed += BorrowFromIndex(durations, i, needed - borrowed);

        return borrowed;
    }

    private static ulong BorrowFromIndex(ulong[] durations, int index, ulong needed)
    {
        if (needed == 0 || durations[index] <= 1)
            return 0;

        ulong available = durations[index] - 1;
        ulong take = Math.Min(available, needed);
        durations[index] -= take;
        return take;
    }

    /// <summary>
    /// Mora vocis enforcement: ensures every <see cref="ChantNoteFlags.CadenceFinal"/>
    /// note has a duration ≥ <see cref="RhythmRealizationParameters.MoraVocisMinRatio"/>
    /// × the immediately preceding note's duration.
    ///
    /// Only <c>CadenceFinal</c> triggers this rule — <c>CadenceConfinal</c> and
    /// <c>CadenceInternal</c> already receive appropriate multipliers from the
    /// decision matrix and do not need the relative-doubling enforcement.
    /// Applying the ratio to approach notes as well would cascade (confinal doubles
    /// its predecessor, then the final doubles the confinal → 4:1 ratio).
    ///
    /// In pseudo-metric mode (<paramref name="preserveTotal"/> = false), the finalis
    /// is simply bumped upward.  In proportional mode (<paramref name="preserveTotal"/> = true),
    /// chronons are borrowed from the preceding note first, then from earlier notes.
    /// </summary>
    private static void EnforceMoraVocis(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        RhythmRealizationParameters p,
        bool preserveTotal)
    {
        if (!p.EnableMoraVocis || p.MoraVocisMinRatio <= 0)
            return;
        if (durations.Length < 2)
            return;
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != durations.Length)
            return;

        for (int i = 1; i < durations.Length; i++)
        {
            if ((noteFlags[i] & ChantNoteFlags.CadenceFinal) == 0)
                continue;

            ulong preceding = durations[i - 1];
            if (preceding == 0)
                continue;

            ulong required = (ulong)Math.Ceiling(preceding * p.MoraVocisMinRatio);
            if (durations[i] >= required)
                continue;

            ulong deficit = required - durations[i];

            if (!preserveTotal)
            {
                durations[i] = required;
                continue;
            }

            // Borrow from the preceding note first (shrink the penultimate),
            // then from earlier notes if needed.
            ulong borrowed = BorrowFromIndex(durations, i - 1, deficit);
            for (int j = i - 2; j >= 0 && borrowed < deficit; j--)
                borrowed += BorrowFromIndex(durations, j, deficit - borrowed);

            durations[i] += borrowed;
        }
    }

    /// <summary>
    /// Leap-fulfillment agogic: when a cadence terminal (Final/Confinal/
    /// Internal/Tenor) is approached by a melodic leap within a short
    /// window, the terminal must be lengthened so the leap has room to
    /// "settle" — the singer needs time to relax from the jump and the
    /// note needs duration enough to fade and convey resolution.
    ///
    /// <para>This is the same instinct that produces the mora vocis at the
    /// finalis and the agogic broadening of mediatio terminals in Solesmes
    /// practice, but keyed off the <i>interval of approach</i> (a true
    /// leap, i.e. a diatonic third or larger) rather than only the cadence
    /// flag.  Without it, an eighth-note half-cadence on the dominant after
    /// a leap up sounds like an abrupt jerk instead of a relaxed landing.</para>
    ///
    /// <para>The required terminal duration is
    /// <c>LeapFulfillmentRatio</c> × the largest approach-window duration.
    /// In strict mode the terminal is simply bumped up; in proportional
    /// mode the deficit is borrowed first from the preceding (leaping)
    /// note, then from earlier non-cadence notes, mirroring
    /// <see cref="EnforceMoraVocis"/>.</para>
    /// </summary>
    private static void EnforceLeapFulfillmentAgogic(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        ImmutableArray<int> degrees,
        RhythmRealizationParameters p,
        bool preserveTotal)
    {
        if (!p.EnableLeapFulfillmentAgogic) return;
        if (p.LeapFulfillmentRatio <= 1.0) return;
        if (p.LeapFulfillmentApproachWindow <= 0) return;
        if (p.LeapFulfillmentMinDegreeSpan <= 0) return;
        if (durations.Length < 2) return;
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != durations.Length) return;
        if (degrees.IsDefaultOrEmpty || degrees.Length != durations.Length) return;

        int window = p.LeapFulfillmentApproachWindow;
        int minSpan = p.LeapFulfillmentMinDegreeSpan;

        for (int i = 1; i < durations.Length; i++)
        {
            // Any cadence-marked terminal qualifies — Final, Confinal,
            // Internal, and Tenor (half-cadence) all express a landing
            // that must absorb the energy of an approach leap.
            if ((noteFlags[i] & (ChantNoteFlags.CadenceFinal
                               | ChantNoteFlags.CadenceConfinal
                               | ChantNoteFlags.CadenceInternal
                               | ChantNoteFlags.CadenceTenor)) == 0)
                continue;

            // Look back through the approach window for a leap into i and
            // for the largest approach-note duration.  A leap is defined
            // as a diatonic-degree distance ≥ minSpan (default 2 = third).
            int start = Math.Max(0, i - window);
            bool leapFound = false;
            ulong approachMax = 0;
            for (int j = start; j < i; j++)
            {
                int span = Math.Abs(degrees[i] - degrees[j]);
                if (span >= minSpan)
                    leapFound = true;
                if (durations[j] > approachMax)
                    approachMax = durations[j];
            }

            if (!leapFound || approachMax == 0)
                continue;

            ulong required = (ulong)Math.Ceiling(approachMax * p.LeapFulfillmentRatio);
            if (durations[i] >= required)
                continue;

            ulong deficit = required - durations[i];

            if (!preserveTotal)
            {
                durations[i] = required;
                continue;
            }

            // Borrow from the preceding leap note first, then earlier
            // non-cadence notes, mirroring the mora vocis pattern.
            ulong borrowed = BorrowFromIndex(durations, i - 1, deficit);
            for (int j = i - 2; j >= 0 && borrowed < deficit; j--)
            {
                if ((noteFlags[j] & (ChantNoteFlags.CadenceFinal
                                   | ChantNoteFlags.CadenceConfinal
                                   | ChantNoteFlags.CadenceInternal
                                   | ChantNoteFlags.CadenceTenor)) != 0)
                    continue;
                borrowed += BorrowFromIndex(durations, j, deficit - borrowed);
            }

            durations[i] += borrowed;
        }
    }

    /// <summary>
    /// Apex-agogic enforcement (ISS-059, user obs 2026-06-14). The FIRST note of a
    /// REPEATED up-arch apex — a maximal run of an identical degree that the line
    /// ROSE into and then falls away from (or that ends the word) — must not be
    /// shorter than the note that approached the apex. The high point of an arch
    /// carries agogic weight; a clipped repercussion there sounds weak. (Generated
    /// chant routinely lands here because <c>ShortToNormalRatio</c> randomly demotes
    /// interior notes to eighths — including an apex sitting above a quarter-note
    /// approach.)
    ///
    /// <para>A STRUCTURAL apex (final / tenor, via
    /// <see cref="ModalContract.IsStructuralLeapTarget"/>) is always lengthened to ≥
    /// its approach. A NON-structural apex is lengthened too, EXCEPT for a rare
    /// deterministic exception
    /// (<see cref="RhythmRealizationParameters.ApexAgogicNonStructuralShortChance"/>)
    /// where a shorter first note is musically valid — the user's "rarely … and then
    /// only if not on a structural tone". VALLEYS (downward-arch minima) are
    /// deliberately untouched: a short note at the bottom of an arch is valid.</para>
    ///
    /// <para>Cadence-flagged apex notes are skipped (the cadence rules govern their
    /// length). Requires the degree sequence and a valid mode (1–8); a no-op
    /// otherwise, so every caller that does not supply the mode is unchanged. In
    /// strict mode (<paramref name="preserveTotal"/> = false) the apex is simply
    /// bumped up; in proportional mode the deficit is borrowed from the apex's own
    /// repeated tail first (a long–short repercussion), then later notes, then
    /// earlier notes other than the approach.</para>
    /// </summary>
    private static void EnforceApexAgogic(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        ImmutableArray<int> degrees,
        int mode,
        RhythmRealizationParameters p,
        bool preserveTotal)
    {
        if (!p.EnableApexAgogic) return;
        if (durations.Length < 3) return; // need an approach + a repeated apex (≥ 2)
        if (degrees.IsDefaultOrEmpty || degrees.Length != durations.Length) return;
        if (!ModalContract.IsValidMode(mode)) return;

        var contract = ModalContract.Get(mode);
        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == durations.Length;

        // Deterministic "rare exception" roll for non-structural apexes, seeded
        // from the degree sequence so the decision reproduces exactly.
        var rng = new Random(ApexAgogicSeed(degrees));

        const ChantNoteFlags cadenceMask = ChantNoteFlags.CadenceFinal
            | ChantNoteFlags.CadenceConfinal
            | ChantNoteFlags.CadenceInternal
            | ChantNoteFlags.CadenceTenor;

        int n = durations.Length;
        int i = 0;
        while (i < n)
        {
            // Maximal run of an identical degree, [i..j].
            int j = i;
            while (j + 1 < n && degrees[j + 1] == degrees[i]) j++;

            // A repeated up-arch apex: the run is ≥ 2 notes, the line ROSE into it,
            // and it is a contour maximum (falls away after, or the word ends).
            bool repeated = j > i;
            bool roseInto = i > 0 && degrees[i] > degrees[i - 1];
            bool isPeak = j == n - 1 || degrees[j + 1] < degrees[i];

            if (repeated && roseInto && isPeak
                && (!hasFlags || (noteFlags[i] & cadenceMask) == 0))
            {
                ulong approach = durations[i - 1];
                if (approach > 0 && durations[i] < approach)
                {
                    bool structural = contract.IsStructuralLeapTarget(degrees[i]);
                    bool allowShort = !structural
                        && rng.NextDouble() < p.ApexAgogicNonStructuralShortChance;

                    if (!allowShort)
                    {
                        ulong deficit = approach - durations[i];
                        if (!preserveTotal)
                        {
                            durations[i] = approach;
                        }
                        else
                        {
                            // Borrow from the apex's own repeated tail first (the
                            // second+ soundings give back — a long–short repercussion),
                            // then notes after the run, then earlier notes EXCEPT the
                            // approach itself (shrinking it would move the target).
                            ulong borrowed = 0;
                            for (int k = i + 1; k <= j && borrowed < deficit; k++)
                                borrowed += BorrowFromIndex(durations, k, deficit - borrowed);
                            for (int k = j + 1; k < n && borrowed < deficit; k++)
                                borrowed += BorrowFromIndex(durations, k, deficit - borrowed);
                            for (int k = i - 2; k >= 0 && borrowed < deficit; k--)
                                borrowed += BorrowFromIndex(durations, k, deficit - borrowed);
                            durations[i] += borrowed;
                        }
                    }
                }
            }

            i = j + 1;
        }
    }

    /// <summary>
    /// Deterministic seed for the apex-agogic non-structural exception roll,
    /// derived from the degree sequence so the same melody reproduces the same
    /// decision. Mirrors the seeding discipline in
    /// <see cref="ApplyRatioParameters"/> (never <see cref="Random.Shared"/> in the
    /// chant generation path).
    /// </summary>
    private static int ApexAgogicSeed(ImmutableArray<int> degrees)
    {
        int seed = unchecked(degrees.Length * 73856093);
        for (int i = 0; i < degrees.Length; i++)
            seed = unchecked(seed * 19349663 ^ degrees[i]);
        return seed;
    }

    /// <summary>
    /// Prosodic cadence logic (Section 3B of the spec):
    ///
    /// <b>Spondaic ending</b> (AccentWord immediately followed by CadenceFinal):
    ///   V_accent = Long, V_final = MoraVocisFinalMultiplier (default 2.0)
    ///
    /// <b>Dactylic ending</b> (AccentWord, one unstressed syllable, then CadenceFinal):
    ///   V_accent = Long, V_unstressed = Short, V_final = MoraVocisFinalMultiplier (default 2.0)
    /// </summary>
    private static void ApplyProsodicCadenceLogic(
        double[] multipliers,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        RhythmRealizationParameters p)
    {
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != noteCount)
            return;

        for (int i = 0; i < noteCount; i++)
        {
            if ((noteFlags[i] & ChantNoteFlags.AccentWord) == 0)
                continue;

            // Spondaic: AccentWord immediately followed by CadenceFinal
            if (i + 1 < noteCount
                && (noteFlags[i + 1] & ChantNoteFlags.CadenceFinal) != 0)
            {
                multipliers[i] = p.LongMultiplier;
                multipliers[i + 1] = p.MoraVocisFinalMultiplier;
                continue;
            }

            // Dactylic: AccentWord, one unstressed syllable, then CadenceFinal
            if (i + 2 < noteCount
                && (noteFlags[i + 1] & ChantNoteFlags.CadenceFinal) == 0
                && (noteFlags[i + 1] & ChantNoteFlags.AccentWord) == 0
                && (noteFlags[i + 2] & ChantNoteFlags.CadenceFinal) != 0)
            {
                multipliers[i] = p.LongMultiplier;
                multipliers[i + 1] = p.ShortMultiplier;
                multipliers[i + 2] = p.MoraVocisFinalMultiplier;
            }
        }
    }

    private static void ApplyGlobalShaping(
        double[] multipliers,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        RhythmRealizationParameters p)
    {
        if (noteCount <= 0)
            return;

        if (p.EnableObligationTrajectory)
        {
            for (int i = 0; i < noteCount; i++)
            {
                double t = noteCount == 1 ? 1.0 : (double)i / (noteCount - 1);
                double opening = (1.0 - t) * p.OpeningObligation;
                double medial = (1.0 - Math.Abs((t - 0.5) * 2.0)) * p.MedialObligation;
                double closure = t * p.ClosureObligation;
                multipliers[i] *= (1.0 + opening + medial + closure);
            }
        }

        if (p.EnableModalRoleInfluence)
        {
            // Without explicit finalis/tenor pitch channel here, approximate modal gravity
            // from phrase position and cadence tags.
            for (int i = 0; i < noteCount; i++)
            {
                double t = noteCount == 1 ? 1.0 : (double)i / (noteCount - 1);
                int distanceFromEnd = (noteCount - 1) - i;

                if (distanceFromEnd <= p.FinalisInfluenceWindow)
                {
                    double endProximity = 1.0 - ((double)distanceFromEnd / Math.Max(1, p.FinalisInfluenceWindow));
                    multipliers[i] *= (1.0 + p.FinalisInfluence * endProximity);
                }

                // Tenor influence modeled as a broad medial stabilizer.
                double medial = 1.0 - Math.Abs((t - 0.5) * 2.0);
                multipliers[i] *= (1.0 + p.TenorInfluence * medial * 0.5);
            }
        }

        if (p.SmoothingStrength > 0 && noteCount > 2)
        {
            var copy = (double[])multipliers.Clone();
            for (int i = 1; i < noteCount - 1; i++)
            {
                double localMean = (copy[i - 1] + copy[i] + copy[i + 1]) / 3.0;
                multipliers[i] = copy[i] * (1.0 - p.SmoothingStrength) + localMean * p.SmoothingStrength;
            }
        }
    }

    private static void EnforceTerminalConstraints(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        RhythmRealizationParameters p)
    {
        if (!p.EnforceCadenceTerminalConstraint || noteCount < 2)
            return;

        int finalIndex = -1;
        if (!noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount)
        {
            for (int i = noteCount - 1; i >= 0; i--)
            {
                if ((noteFlags[i] & ChantNoteFlags.CadenceFinal) != 0)
                {
                    finalIndex = i;
                    break;
                }
            }
        }

        if (finalIndex <= 0)
            finalIndex = noteCount - 1;

        int penult = finalIndex - 1;
        if (penult < 0)
            return;

        ulong finalDur = durations[finalIndex];
        ulong penultDur = durations[penult];
        if (penultDur == 0)
            return;

        double ratio = (double)finalDur / penultDur;
        if (ratio >= p.FinalToPenultMinRatio)
            return;

        ulong needed = (ulong)Math.Ceiling(penultDur * p.FinalToPenultMinRatio);
        if (needed <= finalDur)
            return;

        ulong delta = needed - finalDur;
        if (durations[penult] > delta)
        {
            durations[penult] -= delta;
            durations[finalIndex] += delta;
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 2c: Ratio parameter application
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Adjusts raw multipliers to reflect user-facing ratio parameters.
    ///
    /// <para><b>Short-to-Normal demotion</b>:
    /// <see cref="RhythmRealizationParameters.ShortToNormalRatio"/> is the
    /// probability that a Normal-or-longer non-cadence note <em>keeps</em> its
    /// original multiplier.  Notes that fail the roll are demoted to
    /// <see cref="Short"/> (0.5), randomly interspersing eighths among quarters
    /// and longer values.  A value of 1.0 disables demotion entirely.</para>
    ///
    /// <para><b>Long-to-Normal scaling</b>:
    /// <see cref="RhythmRealizationParameters.LongToNormalRatio"/> scales
    /// Long and Maxim multipliers relative to Normal for surviving (non-demoted)
    /// notes, identical to the previous behavior.</para>
    ///
    /// Cadence notes (Final, Confinal, Internal, Tenor) are always protected
    /// from both demotion and long-scaling.
    /// </summary>
    private static void ApplyRatioParameters(
        double[] multipliers,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        RhythmRealizationParameters p)
    {
        double demotionChance = 1.0 - p.ShortToNormalRatio;  // 0.0 at default (1.0)
        double longScale = p.LongToNormalRatio / 2.0;        // 1.0 at default (2.0)

        bool hasDemotion = demotionChance > 0.001;
        bool hasLongScale = Math.Abs(longScale - 1.0) > 0.001;

        if (!hasDemotion && !hasLongScale)
            return;

        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount;

        // Deterministic local RNG: seed derived from the note-flag pattern
        // and note count so the demotion roll reproduces exactly when the
        // same input arrives.  The upstream user-controlled seed flows in
        // through the degree/flag content selected by the generators, so
        // changing the user seed changes this seed too.  Avoids Random.Shared
        // in the chant generation path.
        int demotionSeed = unchecked(noteCount * 73856093);
        if (hasFlags)
        {
            for (int i = 0; i < noteCount; i++)
                demotionSeed = unchecked(demotionSeed * 19349663 ^ (int)noteFlags[i]);
        }
        var demotionRng = new Random(demotionSeed);

        for (int i = 0; i < noteCount; i++)
        {
            // Skip cadence notes — their multipliers are structurally assigned.
            if (hasFlags)
            {
                var f = noteFlags[i];
                if ((f & (ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
                        | ChantNoteFlags.CadenceInternal | ChantNoteFlags.CadenceTenor)) != 0)
                    continue;
            }

            // Random demotion: Normal-or-longer notes may become Short (eighth).
            if (hasDemotion && multipliers[i] >= Normal
                && demotionRng.NextDouble() < demotionChance)
            {
                multipliers[i] = Short;
                continue; // demoted — skip long-scaling
            }

            // Scale surviving Long/Maxim notes.
            if (hasLongScale && multipliers[i] > Normal)
                multipliers[i] *= longScale;
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 5: Cluster thinning & redistribution
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Detects dense clusters of "long" notes (duration above eighth note)
    /// using a sliding window of size <see cref="RhythmRealizationParameters.ClusterWindowSize"/>.
    /// A window is flagged when the fraction of long notes meets or exceeds
    /// <see cref="RhythmRealizationParameters.ClusterDensityThreshold"/>.
    /// Overlapping flagged windows are merged into a single cluster region.
    /// The structurally weakest notes in each cluster are demoted toward eighth
    /// note duration, controlled by
    /// <see cref="RhythmRealizationParameters.ClusterThinningStrength"/>.
    /// </summary>
    private static void ApplyClusterThinning(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        RhythmRealizationParameters p)
    {
        int windowSize = p.ClusterWindowSize;
        if (windowSize <= 0 || p.ClusterThinningStrength <= 0)
            return;

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == durations.Length;
        int n = durations.Length;
        if (n < windowSize)
            return;

        // Mark each note index as belonging to a flagged window.
        var inCluster = new bool[n];
        for (int i = 0; i <= n - windowSize; i++)
        {
            int longCount = 0;
            for (int j = i; j < i + windowSize; j++)
                if (durations[j] > eighth) longCount++;

            if ((double)longCount / windowSize >= p.ClusterDensityThreshold)
            {
                for (int j = i; j < i + windowSize; j++)
                    inCluster[j] = true;
            }
        }

        // Extract merged cluster regions.
        int regionStart = -1;
        for (int i = 0; i <= n; i++)
        {
            bool active = i < n && inCluster[i];
            if (active && regionStart < 0)
            {
                regionStart = i;
            }
            else if (!active && regionStart >= 0)
            {
                int regionLen = i - regionStart;
                ThinCluster(durations, noteFlags, hasFlags, regionStart, regionLen, eighth, p);
                regionStart = -1;
            }
        }
    }

    private static void ThinCluster(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        bool hasFlags,
        int start, int length,
        ulong eighth,
        RhythmRealizationParameters p)
    {
        // Score each note by structural importance (higher = keep).
        var scores = new (int index, int importance)[length];
        for (int j = 0; j < length; j++)
        {
            int idx = start + j;
            int imp = 0;
            if (hasFlags && idx < noteFlags.Length)
            {
                var f = noteFlags[idx];
                if ((f & ChantNoteFlags.CadenceFinal) != 0) imp += 100;
                if ((f & ChantNoteFlags.CadenceConfinal) != 0) imp += 80;
                if ((f & ChantNoteFlags.CadenceTenor) != 0) imp += 70;
                if ((f & ChantNoteFlags.CadenceInternal) != 0) imp += 60;
                if ((f & ChantNoteFlags.AccentWord) != 0) imp += 50;
                if ((f & ChantNoteFlags.AccentPhrase) != 0) imp += 40;
                if ((f & ChantNoteFlags.StartOfSyllable) != 0) imp += 20;
                if ((f & ChantNoteFlags.StartOfNeume) != 0) imp += 10;
            }
            scores[j] = (idx, imp);
        }

        // Sort by importance ascending — weakest first for demotion.
        Array.Sort(scores, (a, b) => a.importance.CompareTo(b.importance));

        // Count long notes in the cluster to determine how many to demote.
        int longInCluster = 0;
        for (int j = 0; j < length; j++)
            if (durations[start + j] > eighth) longInCluster++;

        int demoteCount = (int)Math.Ceiling(longInCluster * p.ClusterThinningStrength);
        demoteCount = Math.Min(demoteCount, length);

        for (int d = 0; d < demoteCount; d++)
        {
            int idx = scores[d].index;
            durations[idx] = eighth;
        }
    }

    /// <summary>
    /// After thinning, performs a second density-based scan for remaining
    /// long-note clusters and redistributes durations within them using
    /// randomized variation (not a mechanical pattern).  The degree of
    /// redistribution is controlled by
    /// <see cref="RhythmRealizationParameters.ClusterRedistributionStrength"/>.
    /// The cluster's total chronon budget is always preserved.
    /// </summary>
    private static void ApplyClusterRedistribution(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        RhythmRealizationParameters p)
    {
        int windowSize = p.ClusterWindowSize;
        if (windowSize <= 0 || p.ClusterRedistributionStrength <= 0)
            return;

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        int n = durations.Length;
        if (n < windowSize)
            return;

        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == n;

        var inCluster = new bool[n];
        for (int i = 0; i <= n - windowSize; i++)
        {
            int longCount = 0;
            for (int j = i; j < i + windowSize; j++)
                if (durations[j] > eighth) longCount++;

            if ((double)longCount / windowSize >= p.ClusterDensityThreshold)
            {
                for (int j = i; j < i + windowSize; j++)
                    inCluster[j] = true;
            }
        }

        int regionStart = -1;
        for (int i = 0; i <= n; i++)
        {
            bool active = i < n && inCluster[i];
            if (active && regionStart < 0)
            {
                regionStart = i;
            }
            else if (!active && regionStart >= 0)
            {
                int regionLen = i - regionStart;
                RedistributeCluster(durations, noteFlags, hasFlags, regionStart, regionLen, eighth, p);
                regionStart = -1;
            }
        }
    }

    /// <summary>
    /// Breaks up a dense run of long notes by randomly SHORTENING some of them: each
    /// long note (longer than an eighth) is, with probability
    /// <see cref="RhythmRealizationParameters.ClusterRedistributionStrength"/>, replaced
    /// by a randomly chosen shorter grid value (eighth / quarter / half, whichever are
    /// shorter than it). It does NOT preserve the cluster total — that is the point: the
    /// long-note density is thinned into shorter values, more or less at random. Accent
    /// and cadence notes are left long. Deterministic per cluster (seeded from its start).
    /// </summary>
    private static void RedistributeCluster(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        bool hasFlags,
        int start, int length,
        ulong eighth,
        RhythmRealizationParameters p)
    {
        double s = Math.Clamp(p.ClusterRedistributionStrength, 0.0, 1.0);
        if (s <= 0.0 || length <= 0)
            return;

        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;
        ulong[] grid = { eighth, quarter, half }; // ascending shorter-value pool

        // Deterministic per-cluster RNG (same seed form as before, so regen is stable).
        var rng = new Random(start * 31 + length * 17);
        const ChantNoteFlags protectMask = CadenceMask | ChantNoteFlags.AccentWord;

        for (int j = 0; j < length; j++)
        {
            int idx = start + j;
            if (durations[idx] <= eighth)
                continue; // already short — nothing to break down
            if (hasFlags && idx < noteFlags.Length && (noteFlags[idx] & protectMask) != 0)
                continue; // never randomly shorten an accent or a cadence
            if (rng.NextDouble() >= s)
                continue; // strength gates how many longs get broken down

            // Pick a random grid value strictly shorter than this note.
            int count = 0;
            foreach (var g in grid) if (g < durations[idx]) count++;
            if (count == 0) continue;
            int pick = rng.Next(count);
            int seen = 0;
            foreach (var g in grid)
            {
                if (g >= durations[idx]) continue;
                if (seen == pick) { durations[idx] = g; break; }
                seen++;
            }
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 6: Volpiano → Parameterized blend
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Blends the shaped duration array toward equal (Volpiano) durations.
    /// At blend 1.0 the array is unchanged; at 0.0 every note gets the same
    /// duration (total / noteCount).  The total chronon budget is preserved.
    /// </summary>
    private static void ApplyParameterizationBlend(ulong[] durations, double blend)
    {
        if (blend >= 1.0 || durations.Length <= 1)
            return;

        ulong total = 0;
        for (int i = 0; i < durations.Length; i++)
            total += durations[i];

        double uniform = (double)total / durations.Length;
        double b = Math.Clamp(blend, 0.0, 1.0);
        ulong minDur = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

        ulong runningSum = 0;
        for (int i = 0; i < durations.Length - 1; i++)
        {
            double blended = uniform * (1.0 - b) + durations[i] * b;
            durations[i] = Math.Max(minDur, (ulong)Math.Round(blended));
            runningSum += durations[i];
        }

        // Assign remainder to the last note to preserve the exact total.
        durations[^1] = total > runningSum ? total - runningSum : minDur;
    }

    // ════════════════════════════════════════════════════════════════
    // Final safety net: minimum eighth-note floor
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Clamps every duration to at least one eighth note, redistributing any
    /// deficit from the longest donors.  Called as the final step before
    /// returning from <see cref="Allocate"/> to guarantee that no post-processing
    /// phase (cluster redistribution, parametrization blend) leaves behind
    /// sub-eighth-note slivers.
    /// </summary>
    private static void EnforceMinimumEighth(ulong[] durations)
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

        // Redistribute deficit from the longest notes.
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
    }

    // ════════════════════════════════════════════════════════════════
    // Cadence / mediatio minimum-duration enforcement
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Enforces the cadence/mediatio minimum-duration contract:
    ///   • <see cref="ChantNoteFlags.CadenceFinal"/>    → ≥ dotted quarter
    ///     (3 × eighth).  Phrase finals are never permitted to be eighths.
    ///   • <see cref="ChantNoteFlags.CadenceConfinal"/> → ≥ quarter.
    ///     Phrase-medial mediatio.
    ///   • <see cref="ChantNoteFlags.CadenceInternal"/> → ≥ quarter.
    ///     Word-medial mediatio.
    ///
    /// Shortfall is borrowed from the longest non-cadence donor.  If no donor
    /// has surplus, the cadence note is still raised to the floor and the
    /// total chronon sum is allowed to expand slightly — the rule is
    /// musically inviolable; budget exactness is secondary.
    /// </summary>
    private static void EnforceCadenceMinimums(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags)
    {
        if (durations.Length == 0) return;
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != durations.Length)
            return;

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong dottedQuarter = quarter + eighth;

        for (int i = 0; i < durations.Length; i++)
        {
            var f = noteFlags[i];

            // Determine the required floor for this note.  Final dominates
            // Confinal/Internal/Tenor because a single note can carry both the
            // CadenceFinal flag and a medial cadence flag.  CadenceTenor
            // (half-cadence on the dominant) is treated as a medial cadence
            // for floor purposes — a quarter-note minimum prevents an
            // "eighth-note half-cadence" jerk where the leap into the tenor
            // has no room to settle.
            ulong floor = 0;
            if ((f & ChantNoteFlags.CadenceFinal) != 0)
                floor = dottedQuarter;
            else if ((f & (ChantNoteFlags.CadenceConfinal
                         | ChantNoteFlags.CadenceInternal
                         | ChantNoteFlags.CadenceTenor)) != 0)
                floor = quarter;
            else
                continue;

            if (durations[i] >= floor)
                continue;

            ulong deficit = floor - durations[i];
            durations[i] = floor;

            // Borrow from the longest non-cadence donor that can spare
            // chronons without itself dropping below an eighth note.
            while (deficit > 0)
            {
                int donor = -1;
                ulong donorDur = 0;
                for (int j = 0; j < durations.Length; j++)
                {
                    if (j == i) continue;
                    var df = noteFlags[j];
                    if ((df & (ChantNoteFlags.CadenceFinal
                             | ChantNoteFlags.CadenceConfinal
                             | ChantNoteFlags.CadenceInternal
                             | ChantNoteFlags.CadenceTenor)) != 0)
                        continue;
                    if (durations[j] <= eighth) continue;
                    if (durations[j] > donorDur)
                    {
                        donor = j;
                        donorDur = durations[j];
                    }
                }

                if (donor < 0) break; // accept slight total expansion

                ulong spare = durations[donor] - eighth;
                ulong take = spare >= deficit ? deficit : spare;
                durations[donor] -= take;
                deficit -= take;
            }
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Final pseudo-metric grid realignment
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Re-snaps every duration in <paramref name="durations"/> to the nearest
    /// standard pseudo-metric chronon value (eighth / quarter / half / whole).
    /// Called as the final step of the pseudo-metric path to undo any
    /// grid drift introduced by cluster redistribution, parametrization
    /// blend, or mora vocis adjustments.
    /// </summary>
    private static void SnapDurationsToGrid(ulong[] durations)
    {
        for (int i = 0; i < durations.Length; i++)
            durations[i] = SnapToNearestGridChronons(durations[i]);
    }

    /// <summary>
    /// Snaps every duration to the nearest multiple of <paramref name="unit"/> (floor: one
    /// unit) — the finest value the Free Metric realization permits, its granularity
    /// (D441: a 16th, 32nd or 64th; the 32nd until then). Unlike
    /// <see cref="SnapDurationsToGrid"/>, which collapses to the standard note levels
    /// (eighth/quarter/half/whole), this preserves the metered path's stepped
    /// graduations (eighth+32nd, dotted-eighth, eighth+64th, …) while removing
    /// float-blend residue that lands between grid points.
    /// </summary>
    private static void SnapDurationsToFineGrid(ulong[] durations, ulong unit)
    {
        if (unit == 0) unit = ChrononTime.CHRONONS_PER_32ND_NOTE;
        for (int i = 0; i < durations.Length; i++)
        {
            ulong k = (durations[i] + unit / 2) / unit;
            if (k < 1) k = 1;
            durations[i] = k * unit;
        }
    }

    /// <summary>
    /// Snaps an absolute chronon duration to the nearest standard pseudo-metric
    /// level using midpoint thresholds between adjacent grid values.
    ///
    /// <list type="table">
    ///   <listheader><term>Range</term><description>Snapped to</description></listheader>
    ///   <item><term>&lt; midpoint(eighth, quarter)</term><description>Eighth note</description></item>
    ///   <item><term>&lt; midpoint(quarter, half)</term><description>Quarter note</description></item>
    ///   <item><term>&lt; midpoint(half, whole)</term><description>Half note</description></item>
    ///   <item><term>≥ midpoint(half, whole)</term><description>Whole note</description></item>
    /// </list>
    /// </summary>
    private static ulong SnapToNearestGridChronons(ulong chronons)
    {
        const ulong eighth  = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        const ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        const ulong half    = ChrononTime.CHRONONS_PER_HALF_NOTE;
        const ulong whole   = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        const ulong midEighthQuarter = (eighth + quarter) / 2;
        const ulong midQuarterHalf   = (quarter + half) / 2;
        const ulong midHalfWhole     = (half + whole) / 2;

        if (chronons < midEighthQuarter) return eighth;
        if (chronons < midQuarterHalf)   return quarter;
        if (chronons < midHalfWhole)     return half;
        return whole;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 3a: Pseudo-metric quantization
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Maps each multiplier to a fixed chronon value based on the 2:1 pseudo-metric
    /// proportional system.  Every note with the same multiplier receives the
    /// identical chronon duration regardless of how many notes are in the word or
    /// what the total budget is.
    ///
    /// <list type="table">
    ///   <listheader><term>Multiplier</term><description>Chronon value</description></listheader>
    ///   <item><term>4.0 (Maxim)</term><description><see cref="ChrononTime.CHRONONS_PER_WHOLE_NOTE"/></description></item>
    ///   <item><term>2.0 (Long)</term><description><see cref="ChrononTime.CHRONONS_PER_HALF_NOTE"/></description></item>
    ///   <item><term>1.0 (Normal)</term><description><see cref="ChrononTime.CHRONONS_PER_QUARTER_NOTE"/></description></item>
    ///   <item><term>0.5 (Short)</term><description><see cref="ChrononTime.CHRONONS_PER_EIGHTH_NOTE"/></description></item>
    /// </list>
    ///
    /// Values that fall between the standard multipliers (e.g. from contextual
    /// post-processing) are snapped to the nearest standard level.
    /// </summary>
    internal static ulong[] QuantizeToFixed(
        double[] multipliers,
        ImmutableArray<ChantNoteFlags> noteFlags,
        RhythmRealizationParameters p)
    {
        int count = multipliers.Length;
        var durations = new ulong[count];

        for (int i = 0; i < count; i++)
        {
            durations[i] = SnapToFixedChronons(multipliers[i]);
        }

        return durations;
    }

    /// <summary>
    /// Snaps a continuous multiplier value to the nearest standard pseudo-metric
    /// chronon duration using midpoint thresholds between adjacent levels.
    /// </summary>
    private static ulong SnapToFixedChronons(double multiplier)
    {
        // Thresholds are midpoints between adjacent multiplier values:
        // Short(0.5) ←0.75→ Normal(1.0) ←1.5→ Long(2.0) ←3.0→ Maxim(4.0)
        return multiplier switch
        {
            >= 3.0 => ChrononTime.CHRONONS_PER_WHOLE_NOTE,
            >= 1.5 => ChrononTime.CHRONONS_PER_HALF_NOTE,
            >= 0.75 => ChrononTime.CHRONONS_PER_QUARTER_NOTE,
            _ => ChrononTime.CHRONONS_PER_EIGHTH_NOTE
        };
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 3a″: Strict metered realization (even-eighth body + cadence broadening)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Realizes "pseudo-metric" in our (non-historical) sense: an even string of
    /// eighths — the shortest basic note length — whose ONLY rhythmic differentiation
    /// is a broadening INTO each cadence. Fully deterministic: no random draw and no
    /// phrase-position ramp, so the result is a pure function of the note-flag pattern
    /// (and therefore of the user's seed). Arsis–thesis within the body is intentionally
    /// NOT expressed in duration here — it is carried by the dynamics layer; rhythm marks
    /// only the local settling at each thesis (cadence).
    ///
    /// <para>The cadence-approach broadening is <b>bounded, proportional, and
    /// strength-scaled</b>:</para>
    /// <list type="bullet">
    ///   <item>The cadence note is pinned to its grid floor — final → dotted quarter,
    ///         confinal / internal / tenor → quarter.</item>
    ///   <item>The notes immediately before a cadence are lengthened from an eighth to a
    ///         quarter. A FINAL cadence broadens over
    ///         <see cref="RhythmRealizationParameters.StrictCadenceApproachWindow"/> notes;
    ///         a medial cadence over half that (min 1) — the stronger thesis broadens
    ///         longer (the cadence note itself is also longer: dotted quarter vs quarter).</item>
    ///   <item>The window is capped at half the notes since the previous cadence, so it
    ///         never crosses a neighbouring cadence and never swallows the member: an
    ///         even-eighth core always survives and the broadening reads by contrast.</item>
    /// </list>
    /// Every value is a whole multiple of an eighth (eighth, quarter = 2×, dotted quarter
    /// = 3×), so the word total is grid-coherent and bar lines never drift. Internal for
    /// direct unit testing.
    /// </summary>
    internal static ulong[] RealizeStrictMetered(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        RhythmRealizationParameters p)
    {
        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong dottedQuarter = quarter + eighth;

        // Even-eighth body — the pseudo-metric baseline.
        var dur = new ulong[noteCount];
        for (int i = 0; i < noteCount; i++)
            dur[i] = eighth;

        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount;
        if (!hasFlags)
            return dur; // no structural flags → flat eighths

        // Pin each cadence note to its grid floor (strength-ranked).
        for (int i = 0; i < noteCount; i++)
        {
            if ((noteFlags[i] & ChantNoteFlags.CadenceFinal) != 0)
                dur[i] = dottedQuarter;
            else if ((noteFlags[i] & (ChantNoteFlags.CadenceConfinal
                                    | ChantNoteFlags.CadenceInternal
                                    | ChantNoteFlags.CadenceTenor)) != 0)
                dur[i] = quarter;
        }

        // Bounded, proportional, strength-scaled approach broadening.
        int maxWindow = Math.Max(1, p.StrictCadenceApproachWindow);
        int prevCadence = -1;
        for (int c = 0; c < noteCount; c++)
        {
            if ((noteFlags[c] & CadenceMask) == 0)
                continue;

            bool isFinal = (noteFlags[c] & ChantNoteFlags.CadenceFinal) != 0;
            int desired = isFinal ? maxWindow : Math.Max(1, (maxWindow + 1) / 2);

            // Never cross the previous cadence; never take more than half the notes
            // since it, so an even-eighth core always remains between cadences.
            int available = c - 1 - prevCadence;
            int window = Math.Min(desired, Math.Max(0, available / 2));

            for (int k = 1; k <= window; k++)
            {
                int j = c - k;
                if (j <= prevCadence || j < 0)
                    break;
                if (dur[j] < quarter)
                    dur[j] = quarter; // lengthen body eighths; never shorten a cadence
            }

            prevCadence = c;
        }

        return dur;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 3a′: Metered agogic gradient realization
    // ════════════════════════════════════════════════════════════════

    private const ChantNoteFlags CadenceMask =
        ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
        | ChantNoteFlags.CadenceInternal | ChantNoteFlags.CadenceTenor;

    /// <summary>
    /// Realizes Free Metric's note values on the bar grid: each note drawn from the
    /// note-value weights as set (the same anywhere in the phrase — the phrase ramp that
    /// once tilted the draw was removed by the D443 first amendment), then, in the middle
    /// of the phrase, short runs lengthened by graduations: a 16th added to each note of a
    /// pair (two dotted eighths = a dotted quarter), a 32nd to each note of a quad (four
    /// eighth+32nds = five eighths), or (granularity 64) a 64th to each note of an octet.
    /// The added values sum to exactly one eighth per group, so the run realigns to the
    /// grid, and no note is ever shorter than an eighth. A group is built on the value
    /// drawn for its first note (quarter-based on a quarter or longer, else eighth-based).
    ///
    /// <para>The phrase-relative window [<paramref name="phraseStart"/>,
    /// <paramref name="phraseEnd"/>] (this word's span within its phrase, 0 = phrase
    /// start … 1 = phrase end) places the graduations: most at the middle of the phrase,
    /// none at its ends (<see cref="GraduationChanceAt"/>), each chance scaled by
    /// <see cref="RhythmRealizationParameters.GradientRealization"/>.</para>
    ///
    /// <para><b>Grid contract</b>: every emitted unit (an eighth, a quarter, a cadence
    /// floor, or a 16th-/32nd-extension group) is a whole multiple of an eighth, so the
    /// word total is too — bar lines never drift and the downstream
    /// <c>SnapDurationsToEighthGrid</c> may be safely skipped for gradient words. No
    /// note is shorter than an eighth.</para>
    ///
    /// <para>The realization is deterministic: its RNG is seeded from the note-flag
    /// pattern, note count, and phrase window — all of which derive from the user's
    /// seed — so identical inputs reproduce identical durations.</para>
    /// </summary>
    private static ulong[] RealizeMeteredGradient(
        double[] multipliers,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        RhythmRealizationParameters p,
        double phraseStart,
        double phraseEnd)
    {
        ulong thirtySecond = ChrononTime.CHRONONS_PER_32ND_NOTE;   // ¼ eighth
        ulong sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE; // ½ eighth
        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;
        ulong dottedQuarter = quarter + eighth;
        // Extension values — an eighth or a quarter *lengthened* by a 16th or a 32nd.
        // The stepped realization uses these; no value is ever shorter than an eighth
        // (the singer never sees a bare 16th/32nd note).
        ulong eighthPlus32 = eighth + thirtySecond;   // eighth + a 32nd
        ulong dottedEighth = eighth + sixteenth;      // eighth + a 16th  (1½ eighths)
        ulong quarterPlus32 = quarter + thirtySecond; // quarter + a 32nd
        ulong quarterPlus16 = quarter + sixteenth;    // quarter + a 16th
        ulong sixtyFourth = ChrononTime.CHRONONS_PER_64TH_NOTE;
        ulong eighthPlus64 = eighth + sixtyFourth;    // eighth + a 64th
        ulong quarterPlus64 = quarter + sixtyFourth;  // quarter + a 64th
        // D441: the granularity (16, 32 or 64) — the finest tail allowed.
        int granularity = p.FreeMetricGranularity is 16 or 64 ? p.FreeMetricGranularity : 32;

        var dur = new ulong[noteCount];
        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount;
        double subBlend = Math.Clamp(p.GradientRealization, 0.0, 1.0);

        if (phraseEnd < phraseStart)
            (phraseStart, phraseEnd) = (phraseEnd, phraseStart);

        // Deterministic seed from structural content + phrase window. Mirrors the
        // pattern in ApplyRatioParameters so the gradient reproduces from the seed.
        int seed = unchecked(noteCount * 73856093);
        if (hasFlags)
            for (int i = 0; i < noteCount; i++)
                seed = unchecked(seed * 19349663 ^ (int)noteFlags[i]);
        seed = unchecked(seed * 83492791 ^ (int)Math.Round(phraseStart * 1000.0));
        seed = unchecked(seed * 83492791 ^ (int)Math.Round(phraseEnd * 1000.0));
        var rng = new Random(seed);

        // ── Pass A: weighted vocabulary draw on the eighth grid ──
        // Each non-cadence note is an eighth, quarter, or half, drawn from the per-length
        // weights as set, the same anywhere in the phrase: the phrase ramp that tilted this
        // draw toward long values late in the phrase (or early) was removed by the D443
        // first amendment — the Arsis / Thesis drawer's Thesis Ritardando slows the
        // approach to a cadence and its Arsis Extent and Urgency shape the phrase's start.
        // Cadence notes are pinned to their grid floor so the gradient never shortens a
        // cadence.
        for (int i = 0; i < noteCount; i++)
        {
            if (hasFlags && (noteFlags[i] & CadenceMask) != 0)
            {
                dur[i] = (noteFlags[i] & ChantNoteFlags.CadenceFinal) != 0 ? dottedQuarter : quarter;
                continue;
            }

            // Weighted draw over {eighth, quarter, half}. The eighth is the floor — no
            // value below an eighth comes from here (16ths arrive only via the sprinkle in
            // ApplyDurationRates; 32nds only via Pass C in Free).
            double w8 = Math.Max(0.0, p.UsageWeightDuplex);
            double w4 = Math.Max(0.0, p.UsageWeightQuadruplex);
            double w2 = Math.Max(0.0, p.UsageWeightOctuplum);
            double tot = w8 + w4 + w2;
            if (tot <= 0.0)
            {
                dur[i] = eighth; // every weight zero → flat eighths (the floor)
            }
            else
            {
                double r = rng.NextDouble() * tot;
                dur[i] = r < w8 ? eighth : (r < w8 + w4 ? quarter : half);
            }
        }

        // ── Pass B: density clustering (grid-safe) ──
        // Thin demotes weak notes in dense long-note runs to eighths; redistribution
        // varies the remaining durations. Redistribution can land off the eighth grid, so
        // we re-snap non-cadence notes to the nearest eighth afterward (the gradient path
        // skips SchematicProcessor's grid snap, so we keep it metered here).
        ApplyClusterThinning(dur, noteFlags, p);
        ApplyClusterRedistribution(dur, noteFlags, p);
        if (p.ClusterWindowSize > 0)
        {
            for (int i = 0; i < noteCount; i++)
            {
                if (hasFlags && (noteFlags[i] & CadenceMask) != 0)
                    continue;
                ulong k = (dur[i] + eighth / 2) / eighth;
                if (k < 1) k = 1;
                dur[i] = k * eighth;
            }
        }

        // ── Pass C: Free-only stepped graduation ──
        // Lengthen a small run by adding a 16th (a pair) or a 32nd (a quad) to each note;
        // the added short values sum to exactly one eighth across the group, so the run
        // realigns to the grid and no note is ever shorter than an eighth. Skipped
        // entirely when GradientRealization is 0 (Strict) — which is why Strict never
        // produces a thirty-second.
        if (subBlend > 0.0)
        {
            int n = 0;
            while (n < noteCount)
            {
                if (hasFlags && (noteFlags[n] & CadenceMask) != 0) { n++; continue; }

                // Where the graduations fall (kept by the D443 first amendment when the
                // phrase ramp was removed): most in the middle of the phrase, none at its
                // ends — the bell the ramp's transition zone drew at its old default.
                double transitional = GraduationChanceAt(n, noteCount, phraseStart, phraseEnd);
                if (rng.NextDouble() < subBlend * transitional)
                {
                    // A group is built on the value drawn for its first note: on a quarter
                    // (or longer) it lengthens quarters, on an eighth it lengthens eighths.
                    bool quarterRegion = dur[n] >= quarter;

                    // D441, granularity 64: 64th-extension octet: eight notes each +1
                    // sixty-fourth (8 × 64th = one eighth ⇒ the group realigns). Needs seven
                    // non-cadence partners. Drawn first; at 32 and 16 no draw is made here,
                    // so those granularities' streams are untouched.
                    if (granularity == 64)
                    {
                        bool octetOk = n + 7 < noteCount;
                        for (int k = 1; octetOk && k <= 7; k++)
                            if (hasFlags && (noteFlags[n + k] & CadenceMask) != 0) octetOk = false;
                        if (octetOk && rng.NextDouble() < 0.5)
                        {
                            ulong ov = quarterRegion ? quarterPlus64 : eighthPlus64;
                            for (int k = 0; k < 8; k++) dur[n + k] = ov;
                            n += 8;
                            continue;
                        }
                    }

                    // 32nd-extension quad: four notes each +1 thirty-second (4 × 32nd = one
                    // eighth ⇒ the group realigns). Needs three non-cadence partners. Not at
                    // granularity 16 (D441).
                    bool quadOk = granularity >= 32 && n + 3 < noteCount
                        && !(hasFlags && ((noteFlags[n + 1] | noteFlags[n + 2] | noteFlags[n + 3]) & CadenceMask) != 0);
                    if (quadOk && rng.NextDouble() < 0.5)
                    {
                        ulong qv = quarterRegion ? quarterPlus32 : eighthPlus32;
                        dur[n] = qv; dur[n + 1] = qv; dur[n + 2] = qv; dur[n + 3] = qv;
                        n += 4;
                        continue;
                    }

                    // 16th-extension pair: two notes each +1 sixteenth (2 × 16th = one
                    // eighth ⇒ the group realigns). Needs one non-cadence partner.
                    bool pairOk = n + 1 < noteCount
                        && !(hasFlags && (noteFlags[n + 1] & CadenceMask) != 0);
                    if (pairOk)
                    {
                        ulong pv = quarterRegion ? quarterPlus16 : dottedEighth;
                        dur[n] = pv; dur[n + 1] = pv;
                        n += 2;
                        continue;
                    }
                }
                n++;
            }
        }

        // ── Volpiano → Parameterized blend ──
        // Blend the shaped durations toward equal (raw-Volpiano) lengths. At 1.0 (the
        // default) this is a no-op and the metered output is untouched; below 1.0 it
        // moves toward flat, unshaped recitation — the deliberate "less metered" end.
        ApplyParameterizationBlend(dur, p.ParameterizationBlend);

        // The blend interpolates with floats and can land a note BETWEEN grid points
        // (the studio showed a 27/40-quarter — 5.4 thirty-seconds — under a 0.30 blend).
        // Free Metric permits nothing finer than its granularity (D441: 1/16, 1/32 or
        // 1/64; 1/32 until then), so re-snap every note to the nearest grid point. This
        // restores the grid-coherence the rest of this method maintains (so the grid-safe
        // ApplyDurationRates sprinkle then operates on clean values), and it preserves the
        // stepped graduations (eighth+32nd, dotted-eighth, eighth+64th, …) that the
        // coarser SnapDurationsToGrid would collapse.
        SnapDurationsToFineGrid(dur, p.FreeMetricGrainChronons);

        return dur;
    }

    /// <summary>
    /// Phrase-relative position of note <paramref name="i"/> within the window
    /// [<paramref name="phraseStart"/>, <paramref name="phraseEnd"/>], clamped to [0,1].
    /// </summary>
    private static double PhraseProgressAt(int i, int noteCount, double phraseStart, double phraseEnd)
    {
        double local = noteCount <= 1 ? 1.0 : (double)i / (noteCount - 1);
        double t = phraseStart + (phraseEnd - phraseStart) * local;
        return Math.Clamp(t, 0.0, 1.0);
    }

    /// <summary>Classic smoothstep ease (3t² − 2t³) on [0,1].</summary>
    private static double Smoothstep(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    /// <summary>
    /// Free Metric's chance, in [0, 1], that a graduated group starts at note
    /// <paramref name="i"/>: 1 at the middle of the phrase, falling to 0 at its two ends
    /// along the smoothstep curve. It is the transition zone of the phrase ramp at its
    /// default (+1), kept when the ramp was removed (D443 first amendment) so the
    /// graduations stay where they were and do not fill every note.
    /// </summary>
    private static double GraduationChanceAt(int i, int noteCount, double phraseStart, double phraseEnd)
    {
        double s = Smoothstep(PhraseProgressAt(i, noteCount, phraseStart, phraseEnd));
        return 1.0 - Math.Abs(s - 0.5) * 2.0;
    }

    // ════════════════════════════════════════════════════════════════
    // Duration Rates: weight-driven embellishments (sixteenths, whole-final)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Applies the user-tunable <b>Duration Rate</b> embellishments on top of an
    /// already-realized pseudo-metric duration array — without disturbing the
    /// metered-gradient ramp or the matrix assignment that produced it:
    ///
    /// <list type="bullet">
    ///   <item><b>Sprinkled sixteenths</b> (<see cref="RhythmRealizationParameters.UsageWeightPrimum"/>):
    ///     a short note dropped in "here and there." Realized grid-safely from a single
    ///     eighth — the eighth is halved to a sixteenth and the preceding note (an
    ///     eighth, quarter or half) is lengthened by the borrowed sixteenth (a
    ///     long-short flick). The (prev, note) total is preserved, so the total — and
    ///     the phrase final — never move. Working on any isolated eighth (not only
    ///     eighth-pairs) keeps sixteenths from being starved in syllabic lines. The
    ///     chance is the weight scaled by a <i>taper</i> that falls linearly toward the
    ///     final (fewer sixteenths approaching the cadence); it never touches an accent
    ///     or cadence note, and no two sixteenths fall within
    ///     <see cref="RhythmRealizationParameters.MinSixteenthSpacing"/> notes.</item>
    ///   <item><b>Whole-note final</b> (<see cref="RhythmRealizationParameters.UsageWeightSedecuplum"/>):
    ///     with probability equal to the weight, the <see cref="ChantNoteFlags.CadenceFinal"/>
    ///     note is lengthened to a whole note. Available <i>only</i> in the word holding the
    ///     chant's last note (<c>endsTheChant</c>) — never at a mediatio, and never at the end
    ///     of a phrase inside the chant (D443 eighteenth amendment).</item>
    /// </list>
    ///
    /// Sixteenths violate strict Gregorian practice (this is deliberately a "playground"
    /// embellishment); the taper, spacing and accent rules keep their use sparse and
    /// musically placed. Deterministic: the RNG is seeded from the note-flag pattern,
    /// note count and phrase window (a salt keeps it independent of the gradient RNG).
    /// </summary>
    private static void ApplyDurationRates(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        ImmutableArray<int> degrees,
        RhythmRealizationParameters p,
        double phraseStart,
        double phraseEnd,
        bool endsTheChant)
    {
        int count = durations.Length;
        if (count == 0)
            return;

        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == count;
        bool hasDegrees = !degrees.IsDefaultOrEmpty && degrees.Length == count;
        if (phraseEnd < phraseStart)
            (phraseStart, phraseEnd) = (phraseEnd, phraseStart);

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;
        ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        ulong dottedEighth = eighth + sixteenth;

        // Deterministic seed (distinct salt 0x5126 so it does not track the gradient RNG).
        int seed = unchecked(count * 26021969 ^ 0x51260000);
        if (hasFlags)
            for (int i = 0; i < count; i++)
                seed = unchecked(seed * 16777619 ^ (int)noteFlags[i]);
        seed = unchecked(seed * 83492791 ^ (int)Math.Round(phraseStart * 1000.0));
        seed = unchecked(seed * 83492791 ^ (int)Math.Round(phraseEnd * 1000.0));
        var rng = new Random(seed);

        // ── Sprinkled sixteenths ──
        // A passing/ornamental sixteenth: shorten an eighth-ish note to a sixteenth
        // and hand the borrowed time to the note before it (a quick long–short flick).
        // The (prev, note) total is preserved, so every unit boundary stays on the
        // grid. Two gates keep this musical:
        //   • Melodic — NO leap on either side: both the approach AND the departure
        //     must be a step (a 2nd) or a repeat (a unison). A third counts as a leap,
        //     so a sixteenth never leaps in or out. Repeats are fine, so a sixteenth
        //     inside or at the extrema of a repeated-note recitation is admissible.
        //     EXCEPTION: a sixteenth that BEGINS A REPETITION — the same pitch follows,
        //     held for a dotted-eighth or longer — is the quick articulated onset of
        //     that held note (a repercussion); a leap INTO it is then allowed.
        //   • Density — occurrence tapers from phrase start toward the final and obeys
        //     a minimum spacing, so sixteenths thin out approaching the cadence and
        //     never cluster.
        double w16 = Math.Clamp(p.UsageWeightPrimum, 0.0, 1.0);
        if (w16 > 0.0)
        {
            // ≥ 2 so a carved sixteenth is never the preceding note of the next carve
            // (lengthening it would clobber the placed sixteenth).
            int minSpacing = Math.Max(2, p.MinSixteenthSpacing);
            int lastPlaced = -minSpacing - 1;
            const ChantNoteFlags protectMask = CadenceMask | ChantNoteFlags.AccentWord;

            for (int i = 1; i < count; i++)
            {
                // Never carve the word's last note. It is a word ending (often a
                // phrase final or a medial cadence) and must never collapse to a
                // quick sixteenth — a final is ≥ a quarter, a medial ≥ a quarter.
                if (i == count - 1)
                    continue;
                // Source must be an eighth-ish note (an eighth up to just under a
                // quarter): long enough to give up a sixteenth, short enough that the
                // result reads as a quick passing note rather than a recomposed long.
                // This band thins toward the final on its own, because the gradient
                // lengthens notes to quarters near the cadence — so the occurrence is
                // derived from the gradient, exactly as required.
                if (durations[i] < eighth || durations[i] >= quarter)
                    continue;
                // Spacing: keep sixteenths from clustering.
                if (i - lastPlaced < minSpacing)
                    continue;
                // Never shorten an accent/cadence note, nor lengthen one (as the prev).
                if (hasFlags && ((noteFlags[i] | noteFlags[i - 1]) & protectMask) != 0)
                    continue;
                // The preceding note must be able to absorb the borrowed time without
                // clobbering a sixteenth already placed there.
                if (durations[i - 1] <= sixteenth)
                    continue;
                // Melodic gate: NO leap on either side. Both the approach and the
                // departure must be a step (a 2nd) or a repeat (a unison); a 3rd or
                // larger on EITHER side disqualifies the note, so a sixteenth never
                // leaps in or out. (i is never the last note here, so the following
                // neighbour always exists.) Without a degree sequence (e.g. tests) the
                // gate is open so the sprinkle still functions.
                if (hasDegrees)
                {
                    bool leapBefore = Math.Abs(degrees[i] - degrees[i - 1]) >= 2;
                    bool leapAfter = Math.Abs(degrees[i + 1] - degrees[i]) >= 2;
                    // A sixteenth that begins a repetition (same pitch follows, held for
                    // a dotted-eighth or longer) is a repercussion onset — a leap INTO
                    // it is the leap onto the held note, so it is permitted. (Its
                    // departure is a unison, so leapAfter is already false here.)
                    bool beginsRepetition = degrees[i + 1] == degrees[i]
                                          && durations[i + 1] >= dottedEighth;
                    if (!beginsRepetition && (leapBefore || leapAfter))
                        continue;
                }

                double progress = PhraseProgressAt(i, count, phraseStart, phraseEnd);
                double taper = 1.0 - progress; // linear: fewer toward the final
                if (rng.NextDouble() < w16 * taper)
                {
                    durations[i - 1] += durations[i] - sixteenth; // lengthen the preceding note
                    durations[i] = sixteenth;                     // the dropped-in sixteenth (weak, off-beat)
                    lastPlaced = i;
                }
            }
        }

        // ── Whole-note final (the chant's last note only) ──
        // D443 eighteenth amendment (his "yes, final only" 2026-11-15): a word ending a phrase
        // inside the chant carries the same CadenceFinal mark, and the whole note had landed
        // there too; practice lengthens those by about a doubling, which the rhythm already
        // gives. Only the word holding the chant's last note may take the whole note.
        double wWhole = Math.Clamp(p.UsageWeightSedecuplum, 0.0, 1.0);
        if (wWhole > 0.0 && hasFlags && endsTheChant)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                if ((noteFlags[i] & ChantNoteFlags.CadenceFinal) == 0)
                    continue;
                if (rng.NextDouble() < wWhole)
                    durations[i] = whole;
                break; // only the final
            }
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 3b: Proportional temporal scaling (budget-fit)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Scales the multiplier array so that the resulting integer durations sum
    /// exactly to <paramref name="budgetChronons"/>.
    ///
    /// Algorithm:
    ///   1. S = Σ V_i
    ///   2. B = budgetChronons / S  (unit duration for Normal = 1.0)
    ///   3. Duration_i = V_i × B   (truncated to ulong)
    ///   4. Remainder distributed one chronon at a time to the notes with the
    ///      largest fractional parts (largest-remainder method).
    /// </summary>
    private static ulong[] ScaleToChronons(double[] multipliers, ulong budgetChronons)
    {
        int count = multipliers.Length;
        var durations = new ulong[count];
        var fractions = new double[count];

        double sum = 0;
        for (int i = 0; i < count; i++)
            sum += multipliers[i];

        if (sum <= 0)
        {
            // Safety fallback: uniform distribution
            ulong each = budgetChronons / (ulong)count;
            Array.Fill(durations, each);
            durations[count - 1] += budgetChronons - each * (ulong)count;
            return durations;
        }

        // Floor pass
        ulong allocated = 0;
        for (int i = 0; i < count; i++)
        {
            double exact = (multipliers[i] / sum) * budgetChronons;
            durations[i] = (ulong)exact;
            fractions[i] = exact - durations[i];
            allocated += durations[i];
        }

        // Distribute remainder by largest-fractional-part
        ulong remainder = budgetChronons - allocated;
        if (remainder > 0)
        {
            var indices = Enumerable.Range(0, count)
                .OrderByDescending(i => fractions[i])
                .ToArray();

            for (int r = 0; r < (int)remainder && r < count; r++)
                durations[indices[r]]++;
        }

        return durations;
    }
}

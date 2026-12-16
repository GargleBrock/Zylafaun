using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Phase 1 end-to-end implementation of the Ductus chant generation pipeline.
    /// Activated by <see cref="DuctusPipelineSwitch.Active"/> from inside
    /// <see cref="ChantGenerationCoordinator.GenerateMelodies"/> (the coordinator,
    /// not the static <see cref="ChantMelodyGenerator.GenerateMelodies"/>).
    ///
    /// <para>This path walks the existing <see cref="ChantSuiteNode"/> tree (ChantUnit →
    /// Phrase → Word) and emits the same <see cref="ChantMelodyGenerator.ChantUnitResult"/>
    /// / <see cref="ChantMelodyGenerator.WordSchematic"/> / <see cref="ChantSchematic"/>
    /// shape the sibling pipeline emits, so downstream consumers (composition mapping,
    /// surface event emission, 3D Navigator) need no changes.</para>
    ///
    /// <para><b>Architectural role — read before editing.</b></para>
    /// <para>This is an IMPLEMENTATION PATH, not the public entry point. The public
    /// entry point is <see cref="ChantGenerationCoordinator.GenerateMelodies"/>,
    /// which dispatches between this path and <see cref="ChantMelodyGenerator"/>
    /// via <see cref="DuctusPipelineSwitch.Active"/>. The two paths are sibling
    /// realizations kept as alternatives — NOT a legacy-vs-modern pair, and
    /// NEITHER is being retired.</para>
    /// <para>Do NOT add dispatch logic, switch consultation, or routing decisions to
    /// this file. Those belong in the coordinator. Cross-cutting fixes that should
    /// apply to both pipelines belong in shared helpers — primarily
    /// <see cref="ChantWordProjectionEngine"/> — which both paths route through.</para>
    ///
    /// <para>Phase 1 scope (deliberately narrow):</para>
    /// <list type="bullet">
    ///   <item>Identity elaborators only — one elaborated note per ductus skeletal offset;
    ///         no neumatic ornamentation, no texture-driven density.</item>
    ///   <item><see cref="EvidenceWeights.Mixed"/> default with no per-genre tuning.</item>
    ///   <item>No <see cref="PhraseFractionBudget"/> enforcement (unconstrained).</item>
    ///   <item>No formula memory, no centonization, no obligation/fulfillment, no corpus
    ///         fitting / cantus selection, no differentia conjunction.</item>
    ///   <item><see cref="MelodicSegmentKind.Inventio"/> / <see cref="MelodicSegmentKind.Transitus"/>
    ///         words trigger a warning <see cref="MessageBox"/> and are skipped so that
    ///         generation continues for the remaining words.</item>
    /// </list>
    /// </summary>
    internal static class DuctusMelodyGenerator
    {
        // Single shared library + elaborator registry. The catalogue is immutable at
        // runtime, so one instance is safe across all generation invocations and avoids
        // re-walking the catalogue on every call.
        private static readonly DuctusLibrary _library = BuiltInModalDuctusCatalogue.CreateLibrary();
        private static readonly DuctusElaboratorRegistry _elaborators = DuctusElaboratorRegistry.CreateDefault();

        // Notes-per-syllable hint used to estimate chronons per word in Phase 1 syllabic
        // texture. Mirrors the legacy "1 quarter note per syllable" rule of thumb so the
        // 3D Navigator and chronon budgeting behave reasonably without a real texture model.
        private const ulong ChrononsPerNote = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        /// <summary>
        /// End-to-end Ductus pipeline entry point. Mirrors the public surface of
        /// <see cref="ChantMelodyGenerator.GenerateMelodies"/> for the parameters that
        /// the Phase 1 path actually uses.
        /// </summary>
        public static List<ChantMelodyGenerator.ChantUnitResult> GenerateMelodies(
            ChantSuiteNode root,
            Random rng,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(root);
            ArgumentNullException.ThrowIfNull(rng);

            // Selector is per-call so the supplied RNG seed governs reproducibility
            // (the seed param of the constructor is bypassed; we plug the RNG directly
            // by deriving an int seed from it — keeps Phase 1 selector contract intact).
            var selector = new DefaultDuctusSelector(_library, seed: rng.Next());
            var settings = DuctusElaborationSettings.FromSharedSettings(new SharedSettingsStore().Load());
            // Probabilistic weights treat SourceAttested / ScholarlyFunctional /
            // CorpusExpected entries equally, so the seed actually changes which
            // ductus is picked from each (mode × function) bucket. Mixed weights
            // bias so heavily toward the (often single) source-attested entry that
            // different seeds produced near-identical melodies — wrong tone for a
            // playground app where variety beats orthodoxy.
            var weights = EvidenceWeights.Probabilistic;

            var results = new List<ChantMelodyGenerator.ChantUnitResult>();
            root.ClearCantusSelections();

            // Tree-shape preprocessing parity with the legacy path: detect bookend reprises
            // dynamically and clear stale differentia IDs before generation.
            new DefaultRepriseResolver().DetectAndStamp(root);
            foreach (var c in root.Children.OfType<ChantUnitNode>().ToList())
                c.DifferentiaId = null;

            var resultsBySlot = new Dictionary<int, ChantMelodyGenerator.ChantUnitResult>();
            int slotIndex = 0;

            // Snapshot pre-generation user durations for the same proportional budgeting
            // pass the legacy path runs at the end.
            var unitNodes = root.Children.OfType<ChantUnitNode>().ToList();
            var preGenDurations = new Dictionary<ChantUnitNode, double>(unitNodes.Count);
            foreach (var u in unitNodes) preGenDurations[u] = u.Duration;

            foreach (var child in root.Children.ToList())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (child is not ChantUnitNode unitNode) continue;

                int currentSlot = slotIndex++;
                ChantMelodyGenerator.ChantUnitResult unitResult;

                if (unitNode.IsReprise
                    && unitNode.RepriseSourceIndex >= 0
                    && resultsBySlot.TryGetValue(unitNode.RepriseSourceIndex, out var sourceResult))
                {
                    // Reprise: copy the source unit's words exactly (parity with legacy).
                    unitResult = new ChantMelodyGenerator.ChantUnitResult(
                        unitNode.ChantLevelKind,
                        unitNode.Label,
                        sourceResult.Mode,
                        new List<ChantMelodyGenerator.WordSchematic>(sourceResult.Words),
                        sourceResult.CantusSelection,
                        sourceResult.PhraseStartIndices,
                        IsReprise: true,
                        RepriseSourceIndex: unitNode.RepriseSourceIndex);
                }
                else
                {
                    unitResult = GenerateChantUnit(unitNode, root, selector, weights, rng, settings, cancellationToken);
                }

                resultsBySlot[currentSlot] = unitResult;
                results.Add(unitResult);
            }

            // Back-propagate durations bottom-up so sibling proportions stay consistent
            // for the 3D Navigator and any downstream chronon-budget consumers.
            ChantMelodyGenerator.BackPropagateDurations(root);

            // Mirror durations onto reprise units after back-propagation so a reprise
            // shares its source's actual generated duration.
            var unitSnapshots = root.Children.OfType<ChantUnitNode>().ToList();
            foreach (var c in unitSnapshots)
            {
                if (c.IsReprise && c.RepriseSourceIndex >= 0)
                {
                    var source = unitSnapshots.ElementAtOrDefault(c.RepriseSourceIndex);
                    if (source is not null) c.Duration = source.Duration;
                }
            }

            // Phase 1: do not distribute UnitChrononBudget (legacy parity for that pass is
            // out of scope). ProcessAndEmitAll falls back to per-word EstimatedChronons.
            return results;
        }

        /// <summary>
        /// Generate one chant unit by walking its phrases and words, selecting and
        /// elaborating a ductus per word. A unit with no phrase children emits an empty result.
        /// </summary>
        private static ChantMelodyGenerator.ChantUnitResult GenerateChantUnit(
            ChantUnitNode unitNode,
            ChantSuiteNode root,
            DefaultDuctusSelector selector,
            EvidenceWeights weights,
            Random rng,
            DuctusElaborationSettings settings,
            CancellationToken cancellationToken)
        {
            int mode = unitNode.Mode ?? 1;
            int finalisMidi = ChantMelodyGenerator.DefaultFinalisMidi(mode);
            var contract = ModalContract.Get(mode);
            var words = new List<ChantMelodyGenerator.WordSchematic>();
            var phraseStartIndices = new List<int>();

            // Tracks the last sounded scale-degree from the most recently emitted word so
            // the next word can bridge an unprepared cross-word leap with a passing tone.
            // Reset to null at every phrase boundary — a phrase rest already provides
            // breath/articulation, so a fresh starting interval is musically idiomatic.
            int? previousLastDegree = null;
            int postLeapDirectionToHeal = 0;
            int postLeapOppositeStepsRemaining = 0;

            foreach (var phraseChild in unitNode.Children.ToList())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (phraseChild is not PhraseNode phraseNode) continue;

                phraseStartIndices.Add(words.Count);
                // Phrase boundary: the breath rest inserted downstream resets voice-leading
                // expectations, so the first word of a new phrase may start anywhere in the
                // ambitus without bridging from the previous phrase's terminus.
                previousLastDegree = null;
                postLeapDirectionToHeal = 0;
                postLeapOppositeStepsRemaining = 0;

                // Crude phrase-note estimate: 1 word ≈ 1 skeletal event. Texture inflates
                // it via NotesPerEventHint so β phrase budgets stay proportional to the
                // ornament density the user requested on this phrase.
                var phraseWordNodes = phraseNode.Children.OfType<WordNode>().ToList();
                int wordChildCount = phraseWordNodes.Count;
                var phraseTexture = MapTexture(phraseNode.TextureState
                    ?? Zylafaun.Views.Controls.StructuralTimeline.TextureState.SemiOrnate);
                int phraseNoteEstimate = (int)Math.Max(
                    1,
                    Math.Round(wordChildCount * phraseTexture.NotesPerEventHint));

                // ── Cell-layer pre-pass ─────────────────────────────────────────────
                // Spec (user-confirmed): a phrase may carry AT MOST two resolved
                // cadential cells — one terminal cell on the very last cell-eligible
                // word (only when that cell actually resolves on the finalis, degree 0),
                // and one medial cell chosen by proximity to the phrase's TEMPORAL
                // centre (chronon-space, derived from WordNode.Duration). All other
                // cell-eligible words fall through to the normal ductus / centonization
                // pathway. Mirrors ChantPhraseOrchestrator's cell wiring under
                // Convention A while enforcing the "one cadence per phrase" rule.
                var placements = PlanPhraseCellPlacements(phraseWordNodes, mode, rng);

                for (int wIdx = 0; wIdx < phraseWordNodes.Count; wIdx++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var wordNode = phraseWordNodes[wIdx];

                    // Resolve α/β from the deepest non-zero ancestor weights, then sample
                    // a concrete realization path for this word. When the chain has no
                    // weights set, defaults to pure α (legacy Ductus behavior).
                    var vector = RealizationVector.Resolve(root, unitNode, phraseNode, wordNode);
                    var path = vector.Sample(rng);

                    // Per-word texture: word's own TextureState overrides the phrase's
                    // (it's set independently on each ChantTimelineNode), but elaboration
                    // density still uses the word's value directly.
                    var wordTexture = MapTexture(wordNode.TextureState
                        ?? Zylafaun.Views.Controls.StructuralTimeline.TextureState.SemiOrnate);

                    var placement = placements[wIdx];
                    var ws = TryGenerateWord(
                        wordNode, mode, finalisMidi, contract, path,
                        wordTexture, phraseNoteEstimate,
                        selector, weights,
                        previousLastDegree,
                        ref postLeapDirectionToHeal,
                        ref postLeapOppositeStepsRemaining,
                        settings,
                        rng,
                        placement);
                    if (ws is not null)
                    {
                        words.Add(ws);
                        // Remember this word's last degree so the next word in the same
                        // phrase can decide whether a bridging passing tone is needed.
                        var degs = ws.Schematic.Degrees;
                        if (!degs.IsDefaultOrEmpty)
                            previousLastDegree = degs[degs.Length - 1];
                    }

                    // The next iteration receives previousLastDegree as the actual
                    // tail of this word. When the next word is a Resolved cell,
                    // EmitFromCell forwards that value to ChantWordProjectionEngine
                    // as PreviousTailDegree so the engine's approach generator
                    // bridges from here to the cell's JoinFinalRelative entry pitch.
                }
            }

            return new ChantMelodyGenerator.ChantUnitResult(
                unitNode.ChantLevelKind,
                unitNode.Label,
                mode,
                words,
                CantusSelection: null,
                PhraseStartIndices: phraseStartIndices);
        }

        /// <summary>
        /// Generate one word's <see cref="ChantMelodyGenerator.WordSchematic"/> by
        /// dispatching to the realization path resolved for this word:
        /// <list type="bullet">
        ///   <item>α (Stochastic) — the Phase 1 ductus path: select a ductus for the
        ///         word's modal function and elaborate it.</item>
        ///   <item>β (Centonization) — same as α but the selector is allowed to borrow
        ///         a ductus from another mode if the in-mode bucket is empty.</item>
        /// </list>
        /// (γ, corpus fitting, went with the three-point mixer: D375, D288.)
        /// Returns <c>null</c> only when the word should be wholly skipped (e.g.
        /// Inventio / Transitus).
        /// </summary>
        private static ChantMelodyGenerator.WordSchematic? TryGenerateWord(
            WordNode wordNode,
            int mode,
            int finalisMidi,
            ModalContract contract,
            RealizationPath path,
            TextureProfile texture,
            int phraseNoteEstimate,
            DefaultDuctusSelector selector,
            EvidenceWeights weights,
            int? previousLastDegree,
            ref int postLeapDirectionToHeal,
            ref int postLeapOppositeStepsRemaining,
            DuctusElaborationSettings settings,
            Random rng,
            CellPlacement? plannedCell)
        {
            var segment = wordNode.MelodicSegment;
            var textureState = wordNode.TextureState
                ?? Zylafaun.Views.Controls.StructuralTimeline.TextureState.SemiOrnate;

            // Cell short-circuit: a phrase-scoped pre-pass may have planned an
            // authored cadential cell for this word (terminal cell on the phrase's
            // last cell-eligible word, or one medial cell at the temporal centre of
            // the phrase). Cells outrank α/β — the cell IS the word. EmitFromCell
            // routes through ChantWordProjectionEngine.Project, which splices a
            // generated approach figure in front of the authored cell pitches so
            // the cadence has audible pre-cadential material bridging from the
            // previous word's tail (per Convention A — abutting handoff with a
            // soft adjacency target on JoinFinalRelative).
            if (plannedCell is { Outcome: CellPlacementOutcome.Resolved } resolvedCell)
            {
                return EmitFromCell(
                    wordNode, segment, mode, finalisMidi, textureState,
                    resolvedCell, previousLastDegree, rng);
            }

            // Segment kinds without a ductus role (Preparatio, Inventio, Transitus, …)
            // bypass the ductus selector entirely and are realized by the legacy
            // centonization behavior. The user-confirmed rule: "if they don't have a
            // ductus, they have to go to Centonization." See MelodicSegmentMapping.
            if (!MelodicSegmentMapping.IsDuctusEligible(segment))
            {
                return TryCentonizeFallback(
                    wordNode, segment, mode, finalisMidi, contract,
                    textureState, phraseNoteEstimate, rng);
            }

            ModalFunction function;
            GenreTag? genre;
            try
            {
                (function, genre) = MelodicSegmentMapping.Map(segment);
            }
            catch (NotImplementedException)
            {
                // Defensive: IsDuctusEligible should already have routed these away.
                // If the eligibility table drifts out of sync with Map, keep generation
                // running by routing the word through the centonization fallback.
                return TryCentonizeFallback(
                    wordNode, segment, mode, finalisMidi, contract,
                    textureState, phraseNoteEstimate, rng);
            }

            Ductus ductus;
            try
            {
                ductus = path == RealizationPath.Beta
                    ? selector.SelectWithModeRelaxation(mode, function, genre, weights)
                    : selector.Select(mode, function, genre, weights);
            }
            catch (InvalidOperationException)
            {
                // No ductus is available for this (mode, function, genre) bucket;
                // route to centonization rather than dropping the word silently.
                return TryCentonizeFallback(
                    wordNode, segment, mode, finalisMidi, contract,
                    textureState, phraseNoteEstimate, rng);
            }

            // Phrase budget: Terminatio gets the calibrated 0.22-target budget; all
            // other functions still ride Unconstrained pending empirical fractions.
            var budget = function == ModalFunction.Terminatio
                ? PhraseFractionBudget.TerminatioDefault(phraseNoteEstimate)
                : PhraseFractionBudget.Unconstrained(phraseNoteEstimate);

            var elaborator = _elaborators.Get(function);
            var notes = elaborator.Elaborate(ductus, texture, budget, settings, rng);

            // Translate octave-aware ElaboratedNotes into ChantSchematic degrees and
            // simultaneously build the per-note ChantNoteFlags array. The flags are what
            // unlock PseudoMetricRhythmAllocator's 4:2:1:0.5 priority matrix downstream;
            // without them every note is allocated equal duration (Phase 1's monotony).
            //
            // Mapping rationale:
            //   - Structural anchors → StartOfNeume | StartOfSyllable
            //     (the anchor is where syllabic stress lands; a neume begins here).
            //   - Ornamenting passing/neighbor notes → no StartOfNeume
            //     (Priority 9 in the allocator gives these the Short=0.5 multiplier,
            //     so ornaments breeze past while anchors hold).
            //   - Final note of the word →
            //         CadenceConfinal for Terminatio (phrase-final breath; Priority 3),
            //         CadenceInternal for everything else (word-internal pause; Priority 4).
            //     This gives the last note of each word audible weight without requiring
            //     the elaborator to know phrase context.
            int noteCount = notes.Count;
            var degreesBuilder = ImmutableArray.CreateBuilder<int>(noteCount);
            var flagsBuilder = ImmutableArray.CreateBuilder<ChantNoteFlags>(noteCount);
            for (int i = 0; i < noteCount; i++)
            {
                var n = notes[i];
                int degree = DuctusDegreeMapping.ToDegree(n, mode);

                // ── Ambitus clamp ──
                // Modal contracts publish per-mode AmbitusFloor / Ambitusceiling in scale
                // degrees relative to the finalis. Phase 1 elaboration walks the diatonic
                // ladder anchor-relative without consulting the contract, so a ductus that
                // dips below the subfinal or pokes above the octave can produce out-of-mode
                // pitches (e.g. Mode 1 Bb3 below the C subfinal). Clamp here so the
                // emitted melody never breaches the modal range.
                if (degree < contract.AmbitusFloor) degree = contract.AmbitusFloor;
                else if (degree > contract.Ambitusceiling) degree = contract.Ambitusceiling;

                degreesBuilder.Add(degree);

                var flags = ChantNoteFlags.None;
                if (n.IsStructural)
                    flags |= ChantNoteFlags.StartOfNeume | ChantNoteFlags.StartOfSyllable;
                if (i == noteCount - 1)
                {
                    // Word-final: stamp a cadence flag so the rhythm allocator broadens
                    // this note. Terminatio gets CadenceConfinal (the strongest cadence
                    // flag we can claim without phrase-level context); other functions
                    // get CadenceInternal so word boundaries are at least audible.
                    flags |= function == ModalFunction.Terminatio
                        ? ChantNoteFlags.CadenceConfinal
                        : ChantNoteFlags.CadenceInternal;
                }
                flagsBuilder.Add(flags);
            }

            // ── Cross-word leap bridging ──
            // Independent ductus selection per word can produce an unprepared leap from
            // the previous word's last sounded degree to this word's first degree.
            // When the seam exceeds the texture's exposed-gap allowance, insert enough
            // non-structural passing tones at the word opening to keep the sounded line
            // within policy. Syllabic texture exposes up to a third; neumatic and
            // melismatic textures suppress exposed leaps so the seam enters by step.
            // Skip when the new word is empty or when there is no previous degree
            // (phrase opening).
            //
            // Units: scale-degrees relative to the finalis. In the diatonic ladder this
            // matches IdentityElaboratorBase's signed ladder-step distance, so the same
            // LeapPolicy threshold governs both bridging seams in the pipeline.
            if (previousLastDegree is int prev && degreesBuilder.Count > 0)
            {
                int first = degreesBuilder[0];
                int gap = first - prev;
                int absGap = Math.Abs(gap);
                bool leap = LeapPolicy.IsLeap(gap);
                bool postLeapHealingBlocksLeap = leap && postLeapOppositeStepsRemaining > 0;
                bool exposeLeap = leap
                    && !postLeapHealingBlocksLeap
                    && LeapPolicy.ShouldExposeLeap(gap, texture.Kind, settings, rng);

                if (leap && exposeLeap)
                {
                    postLeapDirectionToHeal = -Math.Sign(gap);
                    postLeapOppositeStepsRemaining = settings.PostLeapOppositeStepsRequired;
                }
                else if (absGap > LeapPolicy.MelismaticMaxExposedDiatonicGap)
                {
                    int direction = Math.Sign(gap);
                    var bridges = new List<int>();
                    for (int step = LeapPolicy.MelismaticMaxExposedDiatonicGap; step < absGap; step += LeapPolicy.MelismaticMaxExposedDiatonicGap)
                    {
                        int bridge = prev + direction * step;
                        if (bridge < contract.AmbitusFloor) bridge = contract.AmbitusFloor;
                        else if (bridge > contract.Ambitusceiling) bridge = contract.Ambitusceiling;

                        if (bridges.Count == 0 || bridges[^1] != bridge)
                            bridges.Add(bridge);
                    }

                    for (int i = bridges.Count - 1; i >= 0; i--)
                    {
                        degreesBuilder.Insert(0, bridges[i]);
                        flagsBuilder.Insert(0, ChantNoteFlags.None);
                        noteCount++;
                    }

                    for (int i = 0; i < bridges.Count; i++)
                        CountPostLeapHealingStep(direction, ref postLeapDirectionToHeal, ref postLeapOppositeStepsRemaining);
                }
                else
                {
                    CountPostLeapHealingStep(Math.Sign(gap), ref postLeapDirectionToHeal, ref postLeapOppositeStepsRemaining);
                }
            }

            for (int i = 0; i < degreesBuilder.Count - 1; i++)
            {
                int gap = degreesBuilder[i + 1] - degreesBuilder[i];
                if (LeapPolicy.IsLeap(gap))
                {
                    postLeapDirectionToHeal = -Math.Sign(gap);
                    postLeapOppositeStepsRemaining = settings.PostLeapOppositeStepsRequired;
                }
                else
                {
                    CountPostLeapHealingStep(Math.Sign(gap), ref postLeapDirectionToHeal, ref postLeapOppositeStepsRemaining);
                }
            }

            var schematic = new ChantSchematic
            {
                Degrees = degreesBuilder.ToImmutable(),
                NoteFlags = flagsBuilder.ToImmutable(),
                Mode = mode,
                FinalisMidi = finalisMidi,
                Texture = textureState,
                SegmentKind = segment,
                ClosurePolicy = MelodicClosurePolicy.PreserveGeneratedEnding,
                // Estimate enough chronons for the allocator to express the 4:2:1:0.5
                // multiplier matrix without crushing ornaments to the eighth-note floor.
                // A quarter per note is the legacy baseline; bump cadence-bearing words
                // by one extra quarter so the final long lands clearly.
                EstimatedChronons = (ulong)noteCount * ChrononsPerNote + ChrononsPerNote,
                SourceWordId = wordNode.Id.ToString("N"),
                PhraseComponent = wordNode.PhraseComponent,
                CentoReference = path == RealizationPath.Beta
                    ? $"ductus:{ductus.Id}:beta"
                    : $"ductus:{ductus.Id}:alpha",
            };

            wordNode.LastSchematic = schematic;
            var stampedSchematic = wordNode.LastSchematic ?? schematic;

            return new ChantMelodyGenerator.WordSchematic(
                segment,
                wordNode.Label,
                stampedSchematic);
        }

        /// <summary>
        /// Map the UI-facing <see cref="TextureState"/> onto an elaboration
        /// <see cref="TextureProfile"/>:
        /// Recitative→Syllabic, SemiOrnate→Neumatic, Ornate→Melismatic.
        /// Keeps the rest of the elaboration pipeline driven by a single density knob.
        /// </summary>
        private static TextureProfile MapTexture(TextureState state) => state switch
        {
            TextureState.Recitative => TextureProfile.DefaultFor(TextureKind.Syllabic),
            TextureState.SemiOrnate => TextureProfile.DefaultFor(TextureKind.Neumatic),
            TextureState.Ornate     => TextureProfile.DefaultFor(TextureKind.Melismatic),
            _                       => TextureProfile.DefaultFor(TextureKind.Syllabic),
        };

        private static void CountPostLeapHealingStep(
            int stepDirection,
            ref int postLeapDirectionToHeal,
            ref int postLeapOppositeStepsRemaining)
        {
            if (postLeapOppositeStepsRemaining <= 0 || stepDirection == 0)
                return;

            if (stepDirection == postLeapDirectionToHeal)
            {
                postLeapOppositeStepsRemaining--;
                if (postLeapOppositeStepsRemaining == 0)
                    postLeapDirectionToHeal = 0;
            }
        }

        /// <summary>
        /// Realize a word that has no ductus role (or whose ductus bucket is empty)
        /// through the legacy centonization behavior. Mirrors the request shape used
        /// by <see cref="ChantWordProjector"/> so segment-specific constraints
        /// (e.g. Preparatio's lead-into-next-word filter) remain in force, while
        /// keeping all input data sourced from what the Ductus generator already
        /// has in hand for this word.
        /// </summary>
        private static ChantMelodyGenerator.WordSchematic? TryCentonizeFallback(
            WordNode wordNode,
            MelodicSegmentKind segment,
            int mode,
            int finalisMidi,
            ModalContract contract,
            TextureState textureState,
            int phraseNoteEstimate,
            Random rng)
        {
            var behaviorMeta = MelodicSegmentBehaviorRegistry.ForKind(segment);
            var executor = MelodicSegmentBehaviorDispatcher.Resolve(segment);

            // Target degree count: scale the phrase estimate down to a single word's
            // share so the centonization picker is asked for an appropriately-sized
            // fragment. Floor at 2 so the picker has something to land on.
            int target = Math.Max(2, phraseNoteEstimate);

            var request = new MelodicSegmentRequest
            {
                SegmentKind = segment,
                Behavior = behaviorMeta,
                Mode = mode,
                FinalisMidi = finalisMidi,
                Texture = textureState,
                Hint = RealizationHint.Centonize,
                TargetDegreeCount = target,
                Rng = rng,
                FragmentPicker = CentoFragmentPickerProvider.Instance,
            };

            var result = executor.Generate(request);
            var degrees = result.Degrees;
            if (degrees.IsDefaultOrEmpty)
                return null;

            // Clamp to modal ambitus to match the ductus path's safety net.
            var degreesBuilder = ImmutableArray.CreateBuilder<int>(degrees.Length);
            var flagsBuilder = ImmutableArray.CreateBuilder<ChantNoteFlags>(degrees.Length);
            for (int i = 0; i < degrees.Length; i++)
            {
                int d = degrees[i];
                if (d < contract.AmbitusFloor) d = contract.AmbitusFloor;
                else if (d > contract.Ambitusceiling) d = contract.Ambitusceiling;
                degreesBuilder.Add(d);

                // Centonization-realized words have no per-note structural anchors;
                // mark only the word-final note with an internal-cadence flag so the
                // rhythm allocator still broadens the seam between words.
                var flags = ChantNoteFlags.None;
                if (i == degrees.Length - 1)
                    flags |= ChantNoteFlags.CadenceInternal;
                flagsBuilder.Add(flags);
            }

            var schematic = new ChantSchematic
            {
                Degrees = degreesBuilder.ToImmutable(),
                NoteFlags = flagsBuilder.ToImmutable(),
                Mode = mode,
                FinalisMidi = finalisMidi,
                Texture = textureState,
                SegmentKind = segment,
                ClosurePolicy = result.ClosurePolicy,
                EstimatedChronons = (ulong)degrees.Length * ChrononsPerNote + ChrononsPerNote,
                SourceWordId = wordNode.Id.ToString("N"),
                PhraseComponent = wordNode.PhraseComponent,
                CentoReference = result.CentoReference ?? $"centonize-fallback:{segment}",
            };

            wordNode.LastSchematic = schematic;
            var stamped = wordNode.LastSchematic ?? schematic;
            return new ChantMelodyGenerator.WordSchematic(segment, wordNode.Label, stamped);
        }

        /// <summary>
        /// Phrase-scoped cell pre-pass for the Ductus pipeline. Returns a placement
        /// per word index, with at most TWO non-null entries:
        /// <list type="bullet">
        ///   <item>One terminal cell: at the last cell-eligible word in the phrase
        ///         whose <see cref="CellSlotRequest.Function"/> is
        ///         <see cref="CellFunction.PhraseFinal"/>, and only when the resolved
        ///         cell actually ends on the modal final (degree 0). A terminal-shaped
        ///         word that resolves but doesn't land on the finalis is rejected so
        ///         the word falls through to its normal ductus pathway.</item>
        ///   <item>One medial cell: the medial-class candidate
        ///         (<see cref="CellFunction.Mediatio"/> or <see cref="CellFunction.Preparatio"/>)
        ///         whose temporal centre (cumulative WordNode.Duration midpoint within
        ///         the phrase) is closest to the phrase's temporal centre. Ties resolve
        ///         to the earlier word.</item>
        /// </list>
        /// All other cell-eligible words return <c>null</c> in the output array and run
        /// through their normal ductus/centonization realization.
        /// </summary>
        private static CellPlacement?[] PlanPhraseCellPlacements(
            IReadOnlyList<WordNode> phraseWords,
            int mode,
            Random rng)
        {
            var placements = new CellPlacement?[phraseWords.Count];
            if (phraseWords.Count == 0) return placements;

            // Classify candidates by cell slot.
            var terminalCandidates = new List<int>();
            var medialCandidates = new List<int>();
            for (int i = 0; i < phraseWords.Count; i++)
            {
                var slot = MelodicSegmentToCellSlot.TryMap(phraseWords[i].MelodicSegment, mode);
                if (slot is null) continue;
                if (slot.Function == CellFunction.PhraseFinal) terminalCandidates.Add(i);
                else medialCandidates.Add(i); // Mediatio / Preparatio
            }

            if (terminalCandidates.Count == 0 && medialCandidates.Count == 0)
                return placements;

            var planner = new CellPlacementPlanner();

            // Terminal cell: last cell-eligible terminal-class word in the phrase.
            // Reject if the resolved cell does not land on degree 0 (finalis).
            if (terminalCandidates.Count > 0)
            {
                int idx = terminalCandidates[^1];
                var slot = MelodicSegmentToCellSlot.TryMap(phraseWords[idx].MelodicSegment, mode);
                if (slot is not null)
                {
                    var placement = planner.Plan(slot, rng);
                    if (placement.Outcome == CellPlacementOutcome.Resolved
                        && !placement.FinalRelativePitches.IsDefaultOrEmpty
                        && placement.FinalRelativePitches[^1] == 0)
                    {
                        placements[idx] = placement;
                    }
                    // Missing or non-finalis resolution → leave null so the word
                    // falls through to its normal realization pathway.
                }
            }

            // Medial cell: pick by temporal proximity to phrase centre.
            if (medialCandidates.Count > 0)
            {
                // Build cumulative chronon-space midpoints from WordNode.Duration.
                // Duration is unitless "relative" in the timeline domain; using the
                // same scalar for every word makes the ratios faithful to perceived
                // word lengths regardless of absolute units.
                double totalDuration = 0.0;
                var midpoints = new double[phraseWords.Count];
                for (int i = 0; i < phraseWords.Count; i++)
                {
                    double d = Math.Max(0.0, phraseWords[i].Duration);
                    midpoints[i] = totalDuration + d * 0.5;
                    totalDuration += d;
                }
                double phraseCentre = totalDuration * 0.5;

                int bestIdx = -1;
                double bestDistance = double.PositiveInfinity;
                foreach (int idx in medialCandidates)
                {
                    double distance = Math.Abs(midpoints[idx] - phraseCentre);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestIdx = idx;
                    }
                    // Tie-break to earlier word: strict '<' above already achieves this
                    // because medialCandidates is in ascending index order.
                }

                if (bestIdx >= 0)
                {
                    var slot = MelodicSegmentToCellSlot.TryMap(phraseWords[bestIdx].MelodicSegment, mode);
                    if (slot is not null)
                    {
                        var placement = planner.Plan(slot, rng);
                        if (placement.Outcome == CellPlacementOutcome.Resolved)
                            placements[bestIdx] = placement;
                        // Missing → leave null; the diagnostic surfaces when the
                        // catalog gains Preparatio coverage. Mediatio is covered today.
                    }
                }
            }

            return placements;
        }

        /// <summary>
        /// Emit a word's <see cref="ChantSchematic"/> from a resolved cell by
        /// delegating to <see cref="ChantWordProjectionEngine.Project"/>. That engine
        /// generates a short approach figure aimed at the cell's
        /// <see cref="CellPlacement.JoinFinalRelative"/> and splices it in front of
        /// the authored cell pitches, so the terminal word carries audible
        /// pre-cadential material rather than just the cell alone.
        ///
        /// <para>Using the engine here keeps the Ductus path and the non-Ductus
        /// path on a single source of truth for cell handling — see the cell
        /// branch at the top of <see cref="ChantWordProjectionEngine.Project"/>.
        /// If the dispatcher returns no approach degrees (e.g. when the embedded
        /// corpus is unavailable in a headless context), the engine falls back
        /// to cell-only emission, so this call always produces a valid schematic.</para>
        /// </summary>
        private static ChantMelodyGenerator.WordSchematic EmitFromCell(
            WordNode wordNode,
            MelodicSegmentKind segment,
            int mode,
            int finalisMidi,
            TextureState textureState,
            CellPlacement placement,
            int? previousLastDegree,
            Random rng)
        {
            var cadentialRole = placement.Request.Function == CellFunction.PhraseFinal
                ? CadentialEventRole.Terminatio
                : CadentialEventRole.Mediatio;

            var projectionRequest = new ChantWordProjectionRequest(
                SegmentKind:          segment,
                CadentialRole:        cadentialRole,
                InternalCadentialKind: InternalCadentialKind.Unspecified,
                Texture:              textureState,
                Hint:                 RealizationHint.Centonize,
                CentoReference:       null,
                Mode:                 mode,
                FinalisMidi:          finalisMidi,
                TargetDegreeCount:    0,
                EndAnchorDegree:      null,
                FragmentPicker:       CentoFragmentPickerProvider.Instance,
                Rng:                  rng,
                ObligationState:      null,
                FormulaMemory:        null,
                FormulaRoleId:        null,
                PreviousTailDegree:   previousLastDegree,
                NextWordOpeningHint:  null,
                InflectionPolicy:     null,
                PlannedCellPlacement: placement);

            var projected = ChantWordProjectionEngine.Project(projectionRequest);
            // Defensive: the cell branch of Project always returns a non-null
            // schematic when the placement is Resolved with non-empty pitches,
            // which is exactly the precondition for reaching EmitFromCell. Treat
            // a null return as a programming error rather than silently producing
            // an empty word.
            if (projected is null)
                throw new InvalidOperationException(
                    $"ChantWordProjectionEngine.Project returned null for a resolved cell " +
                    $"(word '{wordNode.Label}', segment {segment}).");

            var stamped = projected with
            {
                SourceWordId    = wordNode.Id.ToString("N"),
                PhraseComponent = wordNode.PhraseComponent,
            };

            // Tenor-cadence refinement (CadenceConfinal | CadenceTenor for cells
            // whose slot targets CellTargetRole.Tenor) is applied inside
            // ChantWordProjectionEngine.BuildNoteFlags — see that function for
            // the rationale. No additional stamping needed here.

            wordNode.LastSchematic = stamped;
            return new ChantMelodyGenerator.WordSchematic(segment, wordNode.Label, stamped);
        }

        /// <summary>
        /// Show a non-blocking warning <see cref="MessageBox"/> for an unsupported
        /// melodic segment. Marshalled to the UI thread when needed; falls back to a
        /// no-op when no Application/Dispatcher is available (e.g. unit tests).
        /// </summary>
        private static void ShowUnsupportedSegmentWarning(MelodicSegmentKind segment, WordNode wordNode)
        {
            string message =
                $"The Ductus chant generation pipeline does not yet support " +
                $"MelodicSegmentKind.{segment} (word \"{wordNode.Label}\").\n\n" +
                $"The free-invention generator pathway is not yet designed; this word " +
                $"will be skipped and generation will continue for the remaining words.";

            try
            {
                var app = Application.Current;
                if (app?.Dispatcher is { } dispatcher)
                {
                    if (dispatcher.CheckAccess())
                    {
                        Zylafaun.Views.Dialogs.HouseMessageBox.Show(message,
                            "Ductus pipeline — unsupported segment",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                    }
                    else
                    {
                        dispatcher.Invoke(() => Zylafaun.Views.Dialogs.HouseMessageBox.Show(message,
                            "Ductus pipeline — unsupported segment",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning));
                    }
                }
            }
            catch
            {
                // Headless / test contexts have no Application; swallow so generation
                // continues. The skip itself is the user-visible behavior in that case.
            }
        }
    }
}

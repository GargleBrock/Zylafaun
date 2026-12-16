using System.Collections.Immutable;
using System.Linq;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Contrafactum;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Standalone melody generator for the Diatonic Modal Monophony Studio.
/// Walks the <see cref="ChantSuiteNode"/> tree (ChantUnit → Phrase → Word)
/// directly — no <see cref="Composition"/> or Sheaf dependency — and produces
/// <see cref="ChantSchematic"/> output at each leaf <see cref="WordNode"/>.
///
/// <para>The generator is <b>blind</b>: it knows nothing about surrounding musical
/// context, other voices, or the blackboard. It takes a fully configured tree in,
/// runs the obligation-threaded differentiation pipeline, and returns the generated
/// schematics grouped by chant unit.</para>
///
/// <para>The blackboard may call this once (cantus firmus) or repeatedly
/// (candidate testing against other voices). Each call is stateless with respect
/// to prior invocations.</para>
///
/// <para><b>Architectural role — read before editing.</b></para>
/// <para>This is an IMPLEMENTATION PATH, not the public entry point. The public
/// entry point is <see cref="ChantGenerationCoordinator.GenerateMelodies"/>, which
/// dispatches between this path and <see cref="Ductus.DuctusMelodyGenerator"/>
/// based on <see cref="Ductus.DuctusPipelineSwitch.Active"/>. The two paths are
/// sibling realizations kept as alternatives — NOT a legacy-vs-modern pair, and
/// NEITHER is being retired.</para>
/// <para>Do NOT add dispatch logic, switch consultation, or routing decisions to
/// this file. Those belong in the coordinator. Cross-cutting fixes that should
/// apply to both pipelines belong in shared helpers — primarily
/// <see cref="ChantWordProjectionEngine"/> — which both paths route through.</para>
/// </summary>
public static class ChantMelodyGenerator
{
    /// <summary>
    /// Generates melodies for all chant units under the given root node.
    /// Walks ChantUnit → Phrase → Word, creating <see cref="ChantWordProjector"/>
    /// instances from <see cref="WordNode"/> properties and orchestrating them via
    /// <see cref="ChantPhraseOrchestrator"/>.
    /// </summary>
    /// <param name="root">
    /// The chant suite root whose <see cref="ChantTimelineNode.Children"/> are
    /// <see cref="ChantUnitNode"/> instances. The tree must be populated
    /// (e.g., via <see cref="StructuralTimelineViewModel.FinishTree"/>).
    /// </param>
    /// <param name="fragmentPicker">
    /// Optional cento fragment picker for centonization pathway.
    /// Null if centonization is unavailable.
    /// </param>
    /// <param name="rng">Random source. Defaults to a fixed-seed instance.</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations.</param>
    /// <returns>
    /// A list of <see cref="ChantUnitResult"/> — one per chant unit — each containing
    /// the generated schematics for its word-level leaves.
    /// </returns>
    public static List<ChantUnitResult> GenerateMelodies(
        ChantSuiteNode root,
        CentoFragmentPicker? fragmentPicker = null,
        Random? rng = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(root);
        rng ??= new Random(0);

        // Reset per-run diagnostic dedup so recurring coverage gaps log once.
        ChantPhraseOrchestrator.ResetCellGapLog();

        var formulaMemory = new FormulaMemory();
        // D294 ninety-fifth amendment: the profile, when the suite's words are its.
        var profileSource = root.WordMaker == Structure.Morphology.Profile.ChantWordMaker.Profile
            ? Structure.Morphology.Profile.ProfileWordSource.For(
                root, Centonization.Syllabic.CellCatalogProvider.Default.Catalog)
            : null;
        IRepriseResolver repriseResolver = new DefaultRepriseResolver();
        IDifferentiaCoordinator differentiaCoordinator = new DefaultDifferentiaCoordinator();

        var results = new List<ChantUnitResult>();
        root.ClearCantusSelections();

        // Detect bookend reprises dynamically so user-arranged cycles
        // (not just template-driven ones) get symmetric antiphon treatment.
        repriseResolver.DetectAndStamp(root);

        // Clear stale differentia IDs from all chant unit nodes so that
        // re-generation always selects fresh differentia based on the
        // current antiphon opening pitch, even if the tree was previously
        // generated with a different seed or realization vector.
        // Snapshot: PropertyChanged on DifferentiaId may trigger UI callbacks.
        foreach (var child in root.Children.OfType<ChantUnitNode>().ToList())
            child.DifferentiaId = null;

        // Index results by slot position so reprise units can copy their source.
        var resultsBySlot = new Dictionary<int, ChantUnitResult>();
        int slotIndex = 0;

        // Stage timing (2026-07-19): the studio's pipeline line showed "generate"
        // owns nearly all wall time; this breakdown shows where INSIDE generate it
        // goes. One Inspector line per run, emitted just before returning.
        var swGen = System.Diagnostics.Stopwatch.StartNew();
        var unitTimes = new List<(string Label, long Ms)>();

        // ── Snapshot the user's pre-generation proportions ───────────────
        // Before generation and BackPropagateDurations overwrite durations
        // bottom-up from EstimatedChronons, capture the Duration the user
        // set on each unit.  These proportions will govern the top-down
        // chronon budget distributed to ProcessAndEmitAll.
        var unitNodes = root.Children.OfType<ChantUnitNode>().ToList();
        var preGenDurations = new Dictionary<ChantUnitNode, double>(unitNodes.Count);
        foreach (var u in unitNodes)
            preGenDurations[u] = u.Duration;

        // Suite-level cell-elaboration dials, ambient for the whole generation run
        // (the projection engine reads them at the cell splice). Share 0 leaves
        // the run's cells verbatim.
        using var cellElaborationScope = Centonization.Syllabic.CellElaborationParameters.BeginScope(
            root.CellElaborationDial, root.CellElaborationExtent, root.CellElaborationDegree,
            root.CellElaborationLowerPreference, root.CellElaborationQuickDeliveryShare);

        // Snapshot: Duration feedback fires NotifyStructureChanged → RenderTimeline
        // on the UI thread, which can modify Children during enumeration.
        foreach (var child in root.Children.ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (child is not ChantUnitNode unitNode)
                continue;

            long unitStartMs = swGen.ElapsedMilliseconds;
            int currentSlot = slotIndex++;
            ChantUnitResult unitResult;

            if (unitNode.IsReprise
                && unitNode.RepriseSourceIndex >= 0
                && resultsBySlot.TryGetValue(unitNode.RepriseSourceIndex, out var sourceResult))
            {
                // ── Reprise: reuse the source unit's melodic material ──────
                // Literal repeat (ContrafactumRepeat == false): copy verbatim —
                // same pitches, same rhythm. Contrafactum repeat (== true): keep
                // the source's pitches but re-realize the rhythm/accent. Replaces
                // the old suite-wide contrafactum slider with a per-repeat choice.
                List<WordSchematic> repriseWords = new(sourceResult.Words);
                if (unitNode.ContrafactumRepeat)
                {
                    int? repeatSeed = root.NodeSeed is int rootSeed
                        ? root.EffectiveSeedForChild(rootSeed, unitNode)
                        : (int?)null;
                    Random contrafactumRng = repeatSeed is int rs ? new Random(rs) : rng;
                    repriseWords = ReRealizeContrafactumRhythm(repriseWords, sourceResult.Mode, contrafactumRng);
                }

                unitResult = new ChantUnitResult(
                    unitNode.ChantLevelKind,
                    unitNode.Label,
                    sourceResult.Mode,
                    repriseWords,
                    sourceResult.CantusSelection,
                    sourceResult.PhraseStartIndices,
                    IsReprise: true,
                    RepriseSourceIndex: unitNode.RepriseSourceIndex,
                    PhraseTypes: sourceResult.PhraseTypes,
                    ContrafactumRepeat: unitNode.ContrafactumRepeat,
                    PhraseThesis: sourceResult.PhraseThesis,
                    PhraseArsis: sourceResult.PhraseArsis,
                    PhraseArsisStrengths: sourceResult.PhraseArsisStrengths);

                // Inherit differentia from source antiphon so the data model
                // is consistent — the closing antiphon shares the same
                // conjunction context as the opening antiphon.
                repriseResolver.InheritDifferentiaFromSource(unitNode, root);

                // NOTE: Duration mirroring is deferred until after
                // BackPropagateDurations so the source unit's duration
                // reflects its actual generated content, not the stale
                // FinishTree estimate.
            }
            else
            {
                // ── Normal generation ─────────────────────────────────────
                // Seed-tree mode (ISS-033): when the suite root carries a stored
                // seed, derive this unit's effective seed so each unit (and the
                // words within) generates from its own seed — regenerating one
                // subtree leaves other units byte-identical. When null, the shared
                // rng stream is used (legacy, bit-identical for existing callers).
                int? unitSeed = root.NodeSeed is int rootSeed
                    ? root.EffectiveSeedForChild(rootSeed, unitNode)
                    : (int?)null;

                // In seed-tree mode the unit's own rng is per-unit (so the corpus
                // path and any other req.Rng consumer is isolated too); the projector
                // path derives finer per-word seeds from unitSeed.
                Random unitRng = unitSeed is int us ? new Random(us) : rng;

                // Resolve the unit's effective stochastic-walk dials: its own
                // override when set, otherwise the suite default.
                double conjunctDial = unitNode.ConjunctDominanceDialOverride ?? root.ConjunctDominanceDial;
                double repercussionDial = unitNode.RepercussionDialOverride ?? root.RepercussionDial;

                // D229: resolve the unit's effective walker parameter record — the
                // suite's record with the unit's sparse overrides applied (phrase
                // overrides nest deeper, inside the unit strategy's contour scope).
                var walkerParameters = unitNode.WalkerOverrides is { IsEmpty: false } wov
                    ? wov.Apply(root.WalkerParameters)
                    : root.WalkerParameters;

                ChantUnitResult MakeUnit(Random makingRng, int? makingSeed) => GenerateChantUnit(
                    unitNode, fragmentPicker, makingRng,
                    root.RealizationAlpha, root.RealizationBeta, root.RealizationGamma,
                    // Per-word contrafactum intensity is 0 here: contrafactum is no
                    // longer a suite-wide slider, only a per-repeat binary applied in
                    // the reprise branch above. The downstream borrower plumbing stays
                    // but is inert (intensity 0 = no-op).
                    formulaMemory, 0.0,
                    conjunctDial, repercussionDial, walkerParameters, cancellationToken, makingSeed,
                    suiteRootLocked: root.IsLocked,
                    arsisThesisSuiteDefault: root.ArsisThesisDials,
                    profile: profileSource);

                // D294 hundredth amendment: with the suite's switch on, a Profile antiphon takes
                // its range from a real antiphon and is made again, its plan kept, until it
                // sounds that range's lowest and highest notes.
                // (The switch is read first: with it off, no number is taken from the unit's stream.)
                var rangeDraw = profileSource is not null && profileSource.Suite.RangeFromARealAntiphon == true
                    && unitNode.ChantLevelKind == ChantLevelKind.Antiphon && !unitNode.IsReprise
                    ? profileSource.DrawAntiphonRange(unitNode, unitNode.Mode ?? 1,
                        new Random(unitSeed is int drawSeed ? drawSeed ^ RangeDrawSeedMask : unitRng.Next()))
                    : null;
                unitResult = rangeDraw is null
                    ? MakeUnit(unitRng, unitSeed)
                    : MakeAntiphonInRange(rangeDraw, MakeUnit, unitRng, unitSeed, formulaMemory, cancellationToken);
            }

            resultsBySlot[currentSlot] = unitResult;
            results.Add(unitResult);

            if (unitResult.CantusSelection is { } selection)
            {
                root.RecordCantusSelection(new ChantSuiteNode.CantusSelectionRecord(
                    selection.ChantUnitNodeId,
                    selection.ChantLabel,
                    selection.ChantKind,
                    selection.Mode,
                    selection.GenreCode,
                    selection.CantusMelodyId,
                    selection.GenreCandidateCount,
                    selection.CandidateCount,
                    selection.SelectionRoute,
                    DateTimeOffset.UtcNow,
                    selection.TargetNoteCount,
                    selection.PickedNoteCount));
            }

            // ── Differentia selection for antiphon → psalm tone conjunction ──
            // After generating an antiphon, select the best differentia so the
            // psalm tone termination can smoothly connect back to the antiphon.
            if (!unitNode.IsReprise
                && unitNode.ChantLevelKind == ChantLevelKind.Antiphon
                && unitResult.Words.Count > 0)
            {
                differentiaCoordinator.SelectForConjunction(
                    unitNode, unitResult.Mode, unitResult.Words[0].Schematic.Degrees, root);
            }

            unitTimes.Add((unitNode.Label, swGen.ElapsedMilliseconds - unitStartMs));
        }

        long msUnits = swGen.ElapsedMilliseconds;

        // ── WriteBackPhase: structural tree mutations ────────────────────
        // Back-propagates durations bottom-up and mirrors reprise unit durations.
        // All other tree mutations (word Duration, LastSchematic) are applied
        // inline by the unit strategies for now — see WriteBackPhase for context.
        WriteBackPhase.Apply(results, root);

        // ── Distribute top-down chronon budgets to results ──────────────
        // The total chronon pool is the sum of all units' EstimatedChronons
        // (post-back-propagation, so it reflects actual note counts).
        // We distribute this pool proportionally according to the user's
        // pre-generation Duration ratios, with genre-aware heuristics for
        // inherently short forms (antiphons, psalm tones) that would
        // otherwise receive more chronons than their content can fill.
        ulong totalPool = 0;
        foreach (var r in results)
        {
            ulong unitEstimate = 0;
            foreach (var w in r.Words)
                unitEstimate += w.Schematic.EstimatedChronons;
            totalPool += unitEstimate;
        }

        if (totalPool > 0)
        {
            // Sum of pre-generation user durations (for ratio computation).
            double totalPreGenDuration = 0;
            foreach (var u in unitNodes)
                totalPreGenDuration += preGenDurations.GetValueOrDefault(u, 1.0);

            if (totalPreGenDuration > 0)
            {
                int ri = 0;
                foreach (var child in root.Children.ToList())
                {
                    if (child is not ChantUnitNode unitNode)
                        continue;
                    if (ri >= results.Count)
                        break;

                    double userRatio = preGenDurations.GetValueOrDefault(unitNode, 1.0) / totalPreGenDuration;

                    // Raw proportional budget from the user's ratios.
                    ulong rawBudget = (ulong)(totalPool * userRatio);

                    // Compute the unit's bottom-up estimate for clamping.
                    ulong bottomUp = 0;
                    foreach (var w in results[ri].Words)
                        bottomUp += w.Schematic.EstimatedChronons;

                    // Genre-aware floor: inherently short chant forms (antiphons,
                    // psalm tones) have compact note sequences.  If the user's
                    // proportion gives them more chronons than their content can
                    // fill, clamp down to the genre-adjusted estimate to avoid
                    // excess padding.  The genre extension factor allows slightly
                    // more room for genres that benefit from spacious delivery.
                    double genreExtensionFactor = ProportionalBudgetAllocator
                        .GenreExtensionFactor(unitNode.ChantLevelKind);
                    ulong genreCeiling = bottomUp > 0
                        ? (ulong)(bottomUp * genreExtensionFactor)
                        : rawBudget;

                    // Budget: use the user's proportion but never exceed what the
                    // genre can musically sustain, and never go below the bottom-up
                    // estimate (the content must fit).
                    ulong budget = Math.Clamp(rawBudget, bottomUp, genreCeiling);

                    results[ri] = results[ri] with { UnitChrononBudget = budget };
                    ri++;
                }
            }
        }

        long msWriteBack = swGen.ElapsedMilliseconds - msUnits;

        // D236 first amendment: each B's colour by the E or F near it, across words; B's that
        // follow one another agree. Off when ModalColorOptions.DecideBByNearbyEOrF is false.
        // D575: the suite's switch "Some antiphons without B-flat" (the Experimental tab).
        Modal.ContextualBColour.Apply(results,
            Modal.ModalColorOptions.Current with { SomeAntiphonsWithoutBFlat = root.SomeAntiphonsWithoutBFlat });

        LogGrammarFindings(results);
        long msAudits = swGen.ElapsedMilliseconds - msUnits - msWriteBack;

        TraceLogger.LogInspectorEvent(
            "Timing",
            $"generate breakdown: units {msUnits} ms " +
            $"({string.Join(", ", unitTimes.Select(t => $"'{t.Label}' {t.Ms}"))}), " +
            $"write-back {msWriteBack}, audits {msAudits}");

        return results;
    }

    /// <summary>
    /// Detect-only grammar audit (ISS-040 Phase 1b). Runs <see cref="MelodicGrammarAnalyzer"/>
    /// over each unit's concatenated word degrees — which makes word- and phrase-join
    /// adjacencies visible — and logs any findings to the Inspector via
    /// <see cref="TraceLogger.LogInspectorEventBatch"/> (one batched append for the
    /// whole run). It logs nothing when clean, never alters generation, and consumes
    /// no RNG: pure visibility ahead of enforcement.
    /// Unit-to-unit joins are out of scope here (covered later by JOIN-ALL-01).
    /// </summary>
    private static void LogGrammarFindings(IReadOnlyList<ChantUnitResult> results)
    {
        // Findings accumulate here and reach the Inspector as ONE batched append at
        // the end (identical lines, same order). Emitting each finding separately
        // re-copied the whole grown Inspector log per line and made this detect-only
        // pass the most expensive stage of a save (~380 ms of a ~430 ms generate).
        var findings = new List<(string Category, string Message)>();

        for (int u = 0; u < results.Count; u++)
        {
            var unit = results[u];
            if (unit.Words is null || unit.Words.Count == 0) continue;
            if (!ModalContract.IsValidMode(unit.Mode)) continue; // analyzer needs a real mode

            // Flatten the unit's degrees, tracking which word each index belongs to so a
            // finding can name the offending word.
            var degrees = new List<int>();
            var wordOfIndex = new List<string>();
            foreach (var w in unit.Words)
            {
                if (w.Schematic.Degrees.IsDefaultOrEmpty) continue;
                foreach (int d in w.Schematic.Degrees)
                {
                    degrees.Add(d);
                    wordOfIndex.Add(w.Name);
                }
            }
            if (degrees.Count == 0) continue;

            // D294 ninety-seventh amendment: a unit with words from the profile is read against the
            // profile's own highest note (in a plagal mode the octave above the final, ninety-ninth).
            var gradeContract = ModalContract.Get(unit.Mode);
            if (unit.Words.Any(w => w.Schematic?.SupplyRoute == NoteRoles.ChantNoteOrigin.WordProfile))
            {
                int top = Structure.Morphology.Profile.WordRegisterOptions.Current.HighestNote(unit.Mode);
                if (top != gradeContract.Ambitusceiling) gradeContract = gradeContract with { Ambitusceiling = top };
            }
            foreach (var f in MelodicGrammarAnalyzer.Analyze(degrees, gradeContract))
            {
                string word = f.Index >= 0 && f.Index < wordOfIndex.Count ? wordOfIndex[f.Index] : "?";
                findings.Add((
                    "GrammarCheck",
                    $"Unit {u} '{unit.Label}' (mode {unit.Mode}) word '{word}': " +
                    $"[{f.Severity} {f.RuleId}] {f.Reason}"));
            }

            // FUNCTIONAL conformance (detect-only, per word): did each word DO its
            // job — Opening establishes the tenor, recitation recites, Preparatio
            // doesn't steal the cadence. Same visibility-only contract as above.
            var contract = Modal.ModalContract.Get(unit.Mode);
            foreach (var w in unit.Words)
            {
                if (w.Schematic.Degrees.IsDefaultOrEmpty) continue;
                foreach (var f in FunctionalConformanceAnalyzer.Analyze(
                    w.Schematic.Degrees, w.Schematic.SegmentKind, contract))
                {
                    findings.Add((
                        "GrammarCheck",
                        $"Unit {u} '{unit.Label}' (mode {unit.Mode}) word '{w.Name}': " +
                        $"[{f.Severity} {f.RuleId}] {f.Reason}"));
                }
            }

            // LIKELIHOOD (detect-only, per word — walker-derived). Replays each word
            // through the SAME step evaluator the walker generates with and surfaces notes
            // that are hard-ILLEGAL under the walker's own grammar — the leaks the stateless
            // analyzer misses (e.g. D-G-C stacked fourths, the B♭→E diabolus). The
            // conjunct-dominance and dead-end failures are density-/regime-sensitive (they
            // depend on the active conjunct dial, which the per-word stochastic draw chose),
            // so the auto-log reports only the never-acceptable shapes; the full strict
            // analysis (incl. angular density) is available on demand via ScoreAsset.
            // Visibility-only — no feedback into the realized output.
            foreach (var w in unit.Words)
            {
                if (w.Schematic.Degrees.IsDefaultOrEmpty) continue;
                var lk = Stochastic.StochasticWordGenerator.ScoreLikelihood(
                    unit.Mode, w.Schematic.SegmentKind, w.Schematic.Texture, w.Schematic.Degrees);
                foreach (var n in lk.Notes)
                {
                    if (n.Legal) continue;
                    // Auto-log only the never-acceptable shapes (the authored gate's policy),
                    // so the Inspector isn't noised up by the walker's generation heuristics
                    // (repeated notes, motifs, neighbour figures, out-of-ambitus).
                    if (n.FailedRule is not { } rule
                        || !Stochastic.StochasticWordGenerator.IsNeverAcceptable(rule))
                        continue;
                    findings.Add((
                        "LikelihoodCheck",
                        $"Unit {u} '{unit.Label}' (mode {unit.Mode}) word '{w.Name}': " +
                        $"note {n.Index} (degree {n.Degree}) is unreachable by the walker — [{n.FailedRule}]."));
                }
            }

            // FUNC-PREP-02 (sequence-scoped, ISS-074): a Preparatio with no closure
            // word after it in its phrase is a stranded preparation — it should be a
            // Mediatio. The projector pipeline's PreparationRoleResolver reclassifies
            // these at generation; this is the visibility safety net for units that
            // reached the surface by another route (corpus / legacy). Slice the word
            // kinds by PhraseStartIndices when present; otherwise treat the whole unit
            // as a single phrase so a unit-final stranded Preparatio is still caught.
            {
                var unitKinds = new List<MelodicSegmentKind>(unit.Words.Count);
                foreach (var w in unit.Words)
                    unitKinds.Add(w.Schematic.SegmentKind);

                var prepStarts = unit.PhraseStartIndices is { Count: > 0 } ps
                    ? ps
                    : (IReadOnlyList<int>)new[] { 0 };

                for (int p = 0; p < prepStarts.Count; p++)
                {
                    int start = prepStarts[p];
                    if (start < 0 || start >= unitKinds.Count) continue;
                    int end = p + 1 < prepStarts.Count ? prepStarts[p + 1] : unitKinds.Count;
                    end = Math.Min(end, unitKinds.Count);
                    if (end <= start) continue;

                    var phraseKinds = unitKinds.GetRange(start, end - start);
                    foreach (int idx in FunctionalConformanceAnalyzer.FindUnresolvedPreparations(phraseKinds))
                    {
                        int wordIndex = start + idx;
                        string wname = wordIndex < unit.Words.Count ? unit.Words[wordIndex].Name : "?";
                        findings.Add((
                            "GrammarCheck",
                            $"Unit {u} '{unit.Label}' (mode {unit.Mode}) word '{wname}': " +
                            "[Review FUNC-PREP-02] Preparatio has no closure word after it in its phrase — " +
                            "a stranded preparation (it should be a Mediatio)."));
                    }
                }
            }

            // PHRASE conformance (detect-only, per phrase — ISS-044 step 1): did
            // each phrase honor the tripartite contract its type declares (entry
            // window / behavior / exit window)? Requires the phrase identities the
            // projector-pipeline strategy threads alongside PhraseStartIndices;
            // corpus/legacy units carry none and are skipped.
            if (unit.PhraseTypes is { Count: > 0 } phraseTypes
                && unit.PhraseStartIndices is { Count: > 0 } phraseStarts
                && phraseTypes.Count == phraseStarts.Count)
            {
                for (int p = 0; p < phraseStarts.Count; p++)
                {
                    if (phraseTypes[p] is not { } phraseType) continue;

                    int start = phraseStarts[p];
                    int end = p + 1 < phraseStarts.Count ? phraseStarts[p + 1] : unit.Words.Count;
                    var phraseDegrees = ImmutableArray.CreateBuilder<int>();
                    var phraseWordOfIndex = new List<string>();
                    for (int wi = start; wi < end && wi < unit.Words.Count; wi++)
                    {
                        var w = unit.Words[wi];
                        if (w.Schematic.Degrees.IsDefaultOrEmpty) continue;
                        foreach (int d in w.Schematic.Degrees)
                        {
                            phraseDegrees.Add(d);
                            phraseWordOfIndex.Add(w.Name);
                        }
                    }
                    if (phraseDegrees.Count == 0) continue;

                    foreach (var f in PhraseConformanceAnalyzer.Analyze(
                        phraseDegrees.ToImmutable(), phraseType, contract))
                    {
                        string word = f.Index >= 0 && f.Index < phraseWordOfIndex.Count
                            ? phraseWordOfIndex[f.Index] : "?";
                        findings.Add((
                            "GrammarCheck",
                            $"Unit {u} '{unit.Label}' (mode {unit.Mode}) phrase {p} " +
                            $"({Navigation.PhraseTypeRegistry.GetDisplayName(phraseType)}) word '{word}': " +
                            $"[{f.Severity} {f.RuleId}] {f.Reason}"));
                    }
                }
            }
        }

        TraceLogger.LogInspectorEventBatch(findings);
    }

    /// <summary>
    /// Generates one unit through <see cref="ProjectorPipelineUnitStrategy"/>, the
    /// phrase/word projector path. (The corpus-fitting strategy, which took a whole corpus
    /// melody when γ dominated, was removed with the three-point mixer: D375, D288.)
    /// </summary>
    /// <summary>D294 hundredth amendment: mixed into the unit's seed for the range draw, so the
    /// draw is its own stream and does not take the unit's first numbers.</summary>
    private const int RangeDrawSeedMask = 0x5bd1e995;

    /// <summary>D294 hundredth amendment: each making after the first is seeded this far on from
    /// the one before (a prime, as trialled).</summary>
    private const int RangeMakingSeedStep = 15485863;

    /// <summary>
    /// D294 hundredth amendment: makes the antiphon until it sounds the lowest and highest notes
    /// of the range drawn for it (and, with the second switch, its highest note exactly as often
    /// as the real antiphon), at most <see cref="Structure.Morphology.Profile.WordRegisterOptions.RangeMakings"/>
    /// times; the last making is kept when none does. The plan — the unit's phrases and words — is
    /// kept; each making draws new notes from its own seed (the unit's seed for the first, so a
    /// first making that fits is the antiphon the seed gives). A word or phrase the user has
    /// given a seed of its own keeps it, and so its notes, in every making. What a making that
    /// is not kept stored in the formula memory is forgotten.
    /// </summary>
    private static ChantUnitResult MakeAntiphonInRange(
        Structure.Morphology.Profile.AntiphonRangeDraw draw,
        Func<Random, int?, ChantUnitResult> makeUnit,
        Random unitRng,
        int? unitSeed,
        FormulaMemory formulaMemory,
        CancellationToken cancellationToken)
    {
        int makings = Math.Max(1, Structure.Morphology.Profile.WordRegisterOptions.Current.RangeMakings);
        var memoryBefore = formulaMemory.Snapshot();
        ChantUnitResult made = null!;
        Structure.Morphology.Profile.AntiphonRange.AntiphonsDrawn++;
        for (int t = 0; t < makings; t++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (t > 0) formulaMemory.RestoreTo(memoryBefore);
            Structure.Morphology.Profile.AntiphonRange.MakingsMade++;
            int? seed = unitSeed is int us ? unchecked(us + t * RangeMakingSeedStep) : null;
            var makingRng = t == 0 || seed is null ? unitRng : new Random(seed.Value);
            draw.StartMaking();
            using (Structure.Morphology.Profile.AntiphonRangeScope.Begin(draw))
                made = makeUnit(makingRng, seed);
            var words = made.Words
                .Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty)
                .Select(w => (IReadOnlyList<int>)w.Schematic.Degrees);
            if (draw.Matches(words))
            {
                Structure.Morphology.Profile.AntiphonRange.AntiphonsSounded++;
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("WordProfile",
                    $"Antiphon range from a real antiphon (lowest {draw.Drawn.Low}, highest {draw.Drawn.High} steps from the final, {draw.Drawn.Words} words; plan {draw.PlannedWords} words): sounded in making {t + 1}.");
                return made;
            }
        }
        Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("WordProfile",
            $"Antiphon range from a real antiphon (lowest {draw.Drawn.Low}, highest {draw.Drawn.High} steps from the final): not sounded in {makings} makings; the last is kept.");
        return made;
    }

    private static ChantUnitResult GenerateChantUnit(
        ChantUnitNode unitNode,
        CentoFragmentPicker? fragmentPicker,
        Random rng,
        double realizationAlpha,
        double realizationBeta,
        double realizationGamma,
        FormulaMemory formulaMemory,
        double contrafactumIntraUnit,
        double conjunctDominanceDial,
        double repercussionDial,
        Stochastic.WalkerParameters walkerParameters,
        CancellationToken cancellationToken,
        int? unitSeed = null,
        bool suiteRootLocked = false,
        Obligation.ArsisThesisControls? arsisThesisSuiteDefault = null,
        Structure.Morphology.Profile.ProfileWordSource? profile = null)
    {
        var req = new ChantUnitStrategyRequest(
            unitNode, fragmentPicker, rng,
            realizationAlpha, realizationBeta, realizationGamma,
            formulaMemory, contrafactumIntraUnit, unitSeed, suiteRootLocked,
            arsisThesisSuiteDefault, profile);

        // Apply this unit's resolved (override ?? suite-default) stochastic-walk
        // dials for the duration of its generation, reusing the per-node contour
        // scope. Any per-phrase ContourOverrides inside the strategy nest within
        // this and restore back to the unit's values. Mirrors how the former
        // process-global dials were set, but scoped per unit.
        using var dialScope = Stochastic.PhraseContourScope.Begin(
            new Stochastic.PhraseContourOverrides
            {
                ConjunctDominanceDial = conjunctDominanceDial,
                RepercussionDial = repercussionDial
            });

        // D229: the unit's resolved walker parameter record becomes the ambient
        // record for this unit's whole generation; per-phrase Walker overrides nest
        // within it via the phrase-level contour scope and restore on exit.
        using var walkerScope = Stochastic.WalkerParameters.BeginScope(walkerParameters);

        // Apply this unit's tenor ornamentation sliders (pure per-unit values) for the
        // duration of its generation. PitchDensity drives the tenor decoration grammar;
        // RhythmStrength scales the rhythm regime's recitation differentiation.
        using var tenorScope = Stochastic.TenorOrnamentationParameters.BeginScope(
            unitNode.TenorPitchOrnament, unitNode.TenorRhythmOrnament);

        return new ProjectorPipelineUnitStrategy().Generate(req, cancellationToken)
            ?? new ChantUnitResult(unitNode.ChantLevelKind, unitNode.Label, unitNode.Mode ?? 1, [], null);
    }

    /// <summary>
    /// Returns the standard MIDI note for the Finalis of the given Chant mode.
    ///
    /// Each mode's finalis is placed at the highest octave that keeps the
    /// corpus-derived ambitus ceiling (<see cref="ConstraintFilter"/>
    /// <c>CantusAmbitusProfile.MaxAllowed</c>) within the medieval Guidonian
    /// gamut ceiling of E5 = MIDI 76.
    ///
    /// <list type="table">
    ///   <listheader><term>Mode</term><description>Finalis (MIDI)</description></listheader>
    ///   <item><term>1 (Dorian auth.)</term>    <description>D4 = 62  — ceiling degree 8 → E5 = 76</description></item>
    ///   <item><term>2 (Hypodorian plag.)</term><description>D4 = 62  — ceiling degree 6 → C5 = 72</description></item>
    ///   <item><term>3 (Phrygian auth.)</term>  <description>E4 = 64  — ceiling degree 7 → E5 = 76</description></item>
    ///   <item><term>4 (Hypophrygian plag.)</term><description>E4 = 64 — ceiling degree 5 → C5 = 72</description></item>
    ///   <item><term>5 (Lydian auth.)</term>    <description>F3 = 53  — ceiling degree 7 → F4 = 65 (F4=65 would reach F5=77, above gamut)</description></item>
    ///   <item><term>6 (Hypolydian plag.)</term><description>F4 = 65  — ceiling degree 4 → C5 = 72</description></item>
    ///   <item><term>7 (Mixolydian auth.)</term><description>G3 = 55  — ceiling degree 7 → G4 = 67 (G4=67 would reach G5=79, above gamut)</description></item>
    ///   <item><term>8 (Hypomixolydian plag.)</term><description>G4 = 67 — ceiling degree 5 → D5 = 76</description></item>
    ///   <item><term>9 (Aeolian auth.)</term>     <description>A3 = 57  — ceiling degree 7 → A4 = 69</description></item>
    /// </list>
    /// </summary>
    public static int DefaultFinalisMidi(int mode) => mode switch
    {
        1 => 62,  // D4  — authentic Dorian, ceiling degree 8 → E5=76
        2 => 62,  // D4  — plagal Hypodorian, ceiling degree 6 → C5=72
        3 => 64,  // E4  — authentic Phrygian, ceiling degree 7 → E5=76
        4 => 64,  // E4  — plagal Hypophrygian, ceiling degree 5 → C5=72
        5 => 53,  // F3  — authentic Lydian, ceiling degree 7 → F4=65
        6 => 65,  // F4  — plagal Hypolydian, ceiling degree 4 → C5=72
        7 => 55,  // G3  — authentic Mixolydian, ceiling degree 7 → G4=67
        8 => 67,  // G4  — plagal Hypomixolydian, ceiling degree 5 → D5=76
        9 => 57,  // A3  — authentic Aeolian, ceiling degree 7 → A4=69
        _ => 62
    };

    /// <summary>
    /// Walks the node tree bottom-up, setting each non-leaf node's Duration to
    /// the sum of its children's durations. Called once after all generation is
    /// complete so that sibling nodes at every level are proportioned consistently
    /// across different parents — a word with 2 notes under one phrase is the same
    /// width as a word with 2 notes under a different phrase.
    /// </summary>
    internal static void BackPropagateDurations(ChantTimelineNode node)
    {
        // Recurse into children first (post-order traversal)
        // Snapshot: SumChildrenDurations sets Duration which fires
        // NotifyStructureChanged → UI re-render during enumeration.
        foreach (var child in node.Children.ToList())
            BackPropagateDurations(child);

        // Then sum this node's duration from its children
        node.SumChildrenDurations();
    }

    /// <summary>
    /// Where an emission's last note ends, in chronons from the emission's start — read as
    /// the merge reads it (bar <c>i</c> begins at <c>i × <paramref name="barWidth"/></c>;
    /// notes only, rests and artifacts skipped). The merge places the next unit this far
    /// after the emission's start plus its verse-end rest (D441 tracks the same positions).
    /// </summary>
    internal static ulong ContentEndChronons(SurfaceEmission emission, ulong barWidth)
    {
        ulong end = 0;
        for (int barIndex = 0; barIndex < emission.Bars.Length; barIndex++)
        {
            ulong barOrigin = (ulong)barIndex * barWidth;
            foreach (var evt in emission.Bars[barIndex].Events)
            {
                if (evt is not (ZyNote or ZyAMNote)) continue;
                ulong e = barOrigin + evt.StartTime + (evt.MetricChronons ?? 0UL);
                if (e > end) end = e;
            }
        }
        return end;
    }

    /// <summary>
    /// D519 (2026-11-16, his order "use crochets for our metric forms and quavers for the other
    /// two", then "keep the sound as it is now"): PSEUDO-METRIC WRITES ITS ORDINARY NOTE AS A
    /// CROTCHET. The rhythm draws the chant on its quaver grid as before; the finished emission
    /// is then written at twice the length — every note, every rest between notes, the hole
    /// spans, the verse-end rest — and the piece is played at twice the tempo
    /// (<see cref="Structure.ChantTempoCurve"/> reads <see cref="SurfaceEmission.LengthFactor"/>),
    /// so it sounds as it did. Free Metric already writes its ordinary note as a crotchet;
    /// Solesmes and Semiological stay on the quaver.
    /// <para>Notes are fused from their tie chains, doubled, and split again at the emission's
    /// bar lines as the merge splits them; the gaps become rests, the stretch after the last
    /// note an artifact, as the emitter leaves them.</para>
    /// </summary>
    /// <summary>Tests only (per thread): leave a Pseudo-metric piece at its drawn lengths, to
    /// compare how it sounds with the piece as written (D519).</summary>
    [ThreadStatic] internal static bool KeepDrawnLengthsForTest;

    /// <summary>D519: how many times its drawn length Pseudo-metric is written at.</summary>
    internal const int PseudoMetricLengthFactor = 2;

    internal static SurfaceEmission DoubleWrittenLengths(SurfaceEmission emission, ulong barWidth, ulong fallbackVerseEndRest)
    {
        const int factor = PseudoMetricLengthFactor;
        if (emission.BarKind != SurfaceBarKind.Metric || barWidth == 0 || emission.LengthFactor != 1)
            return emission;

        var notes = new List<(ulong AbsStart, ulong Duration, ChannelEvent Source)>();
        for (int barIndex = 0; barIndex < emission.Bars.Length; barIndex++)
        {
            ulong barOrigin = (ulong)barIndex * barWidth;
            foreach (var evt in emission.Bars[barIndex].Events)
                if (evt is ZyNote)
                    notes.Add((barOrigin + evt.StartTime, evt.MetricChronons ?? 0UL, evt));
        }
        notes.Sort((a, b) => a.AbsStart.CompareTo(b.AbsStart));

        int barCount = Math.Max(1, emission.Bars.Length * factor);
        var bars = new ChannelBar_Voice[barCount];
        for (int b = 0; b < barCount; b++)
            bars[b] = new ChannelBar_Voice(channelIndex: emission.ChannelIndex, measureNumber: b + 1);
        var events = new List<(ulong Abs, ChannelEvent Evt)>();

        ulong cursor = 0;
        void Fill(ulong from, ulong to, bool trailing)
        {
            while (from < to)
            {
                int bar = (int)Math.Min((ulong)(barCount - 1), from / barWidth);
                ulong barEnd = ((ulong)bar + 1) * barWidth;
                ulong end = bar == barCount - 1 ? to : Math.Min(to, barEnd);
                ulong local = from - (ulong)bar * barWidth;
                ChannelEvent fill = trailing
                    ? new ZyArtifact(local, end - from, emission.ChannelIndex)
                    : new ZyRest(local, end - from, emission.ChannelIndex, EventSourceKind.Generated);
                fill.AbsoluteStartTime = from;
                bars[bar].AddEventDirect(fill);
                events.Add((from, fill));
                from = end;
            }
        }

        foreach (var (absStart, dur, source) in SchematicSurfaceEmitter.FuseTiedNoteChains(notes))
        {
            ulong start = absStart * factor, length = dur * factor;
            if (start > cursor) Fill(cursor, start, trailing: false);
            foreach (var piece in SchematicSurfaceEmitter.ComposeBarGridPieces(start, length, barWidth))
            {
                int bar = (int)Math.Min((ulong)(barCount - 1), piece.AbsStart / barWidth);
                var placed = (ZyNote)((ZyNote)source).Clone();
                placed.StartTime = piece.AbsStart - (ulong)bar * barWidth;
                placed.AbsoluteStartTime = piece.AbsStart;
                placed.MetricChronons = piece.Duration;
                if (placed.PerformedChronons is ulong performed)
                    placed.PerformedChronons = performed * factor;
                placed.IsExtensionValue = piece.IsExtensionValue;
                SchematicSurfaceEmitter.ApplyTie(placed, piece.Tie);
                bars[bar].AddEventDirect(placed);
                events.Add((piece.AbsStart, placed));
            }
            if (start + length > cursor) cursor = start + length;
        }
        ulong total = (ulong)barCount * barWidth;
        if (cursor < total) Fill(cursor, total, trailing: true);

        ulong rest = emission.InterUnitRestChronons > 0 ? emission.InterUnitRestChronons : fallbackVerseEndRest;
        return emission with
        {
            Bars = [.. bars],
            Events = [.. events.OrderBy(e => e.Abs).Select(e => e.Evt)],
            TotalChronons = emission.TotalChronons * factor,
            RelativeLocalMaxima = [.. emission.RelativeLocalMaxima.Select(m => m with { ChrononStart = m.ChrononStart * factor })],
            HoleSpans = [.. emission.HoleSpans.Select(h => new ChrononSpan(h.Start * factor, h.Duration * factor))],
            InterUnitRestChronons = rest * factor,
            LengthFactor = factor,
        };
    }

    /// <summary>
    /// D441 first amendment: lengthens the emission's last-ending note (the tail of a tie
    /// chain, if it is one) by <paramref name="added"/> chronons, so the piece ends on a bar
    /// line. The merge reads absolute note spans, fuses tie chains and splits them again at
    /// the merged bar lines, so the longer tail may run past the emission's own last bar.
    /// </summary>
    internal static void ExtendLastNote(SurfaceEmission emission, ulong added, ulong barWidth)
    {
        if (added == 0) return;
        ChannelEvent? last = null;
        ulong lastEnd = 0;
        for (int barIndex = 0; barIndex < emission.Bars.Length; barIndex++)
        {
            ulong barOrigin = (ulong)barIndex * barWidth;
            foreach (var evt in emission.Bars[barIndex].Events)
            {
                if (evt is not (ZyNote or ZyAMNote)) continue;
                ulong e = barOrigin + evt.StartTime + (evt.MetricChronons ?? 0UL);
                if (last is null || e >= lastEnd) { last = evt; lastEnd = e; }
            }
        }
        if (last is null) return;
        last.MetricChronons = (last.MetricChronons ?? 0UL) + added;
        if (last.PerformedChronons is ulong performed)
            last.PerformedChronons = performed + added;
    }

    /// <summary>The emission's last-ending note and its absolute start, or null.</summary>
    private static (ChannelEvent Note, ulong Start)? LastEndingNote(SurfaceEmission emission, ulong barWidth)
    {
        ChannelEvent? last = null;
        ulong lastStart = 0, lastEnd = 0;
        for (int barIndex = 0; barIndex < emission.Bars.Length; barIndex++)
        {
            ulong barOrigin = (ulong)barIndex * barWidth;
            foreach (var evt in emission.Bars[barIndex].Events)
            {
                if (evt is not (ZyNote or ZyAMNote)) continue;
                ulong s = barOrigin + evt.StartTime;
                ulong e = s + (evt.MetricChronons ?? 0UL);
                if (last is null || e >= lastEnd) { last = evt; lastStart = s; lastEnd = e; }
            }
        }
        return last is null ? null : (last, lastStart);
    }

    /// <summary>
    /// D486: the length of the emission's last note, a tie chain counted whole (its tied
    /// segments, walked back from the last-ending one) — what decides whether a rest after
    /// it may move back by taking a sixteenth from it. 0 when the emission has no note.
    /// </summary>
    internal static ulong LastNoteLength(SurfaceEmission emission, ulong barWidth)
    {
        if (LastEndingNote(emission, barWidth) is not { } tail) return 0;
        var segments = new List<(ulong Start, ulong End, ChannelEvent Note)>();
        for (int barIndex = 0; barIndex < emission.Bars.Length; barIndex++)
        {
            ulong barOrigin = (ulong)barIndex * barWidth;
            foreach (var evt in emission.Bars[barIndex].Events)
                if (evt is ZyNote or ZyAMNote)
                    segments.Add((barOrigin + evt.StartTime,
                        barOrigin + evt.StartTime + (evt.MetricChronons ?? 0UL), evt));
        }
        ulong length = tail.Note.MetricChronons ?? 0UL;
        var current = tail.Note;
        ulong currentStart = tail.Start;
        while (current is ZyNote { Tie: var tie } note && (tie & TieFlags.Left) != 0)
        {
            int pitch = note.MidiNoteNum;
            var previous = segments.FirstOrDefault(s => s.End == currentStart
                && s.Note is ZyNote p && p.MidiNoteNum == pitch && (p.Tie & TieFlags.Right) != 0);
            if (previous.Note is null) break;
            length += previous.End - previous.Start;
            current = previous.Note;
            currentStart = previous.Start;
        }
        return length;
    }

    /// <summary>
    /// D486: shortens the emission's last-ending note (the tail of a tie chain, if it is one)
    /// by <paramref name="removed"/> chronons, so the rest after it can move back onto a
    /// crotchet line. False, and nothing changed, when that segment is not longer than
    /// <paramref name="removed"/>.
    /// </summary>
    internal static bool ShortenLastNote(SurfaceEmission emission, ulong removed, ulong barWidth)
    {
        if (removed == 0) return true;
        if (LastEndingNote(emission, barWidth) is not { } tail) return false;
        ulong length = tail.Note.MetricChronons ?? 0UL;
        if (length <= removed) return false;
        tail.Note.MetricChronons = length - removed;
        if (tail.Note.PerformedChronons is ulong performed)
            tail.Note.PerformedChronons = performed > removed ? performed - removed : performed;
        return true;
    }

    /// <summary>
    /// Chains generated <see cref="ChantUnitResult"/>s through the appropriate
    /// <see cref="ISurfaceEmissionStrategy"/>, producing a <see cref="SurfaceEmission"/>
    /// per chant unit. Metric approaches (PseudoMetric, FreeMetric, Solesmes) use
    /// <see cref="MetricSurfaceEmissionStrategy"/>; all others use
    /// <see cref="AmetricSurfaceEmissionStrategy"/>.
    /// </summary>
    /// <param name="unitResults">Output from <see cref="GenerateMelodies"/>.</param>
    /// <param name="approach">Rhythmic interpretation approach for the surface events.</param>
    /// <param name="resourceNameId">Configuration Name ID from the Asset Storage field.</param>
    /// <param name="rng">Random source for finalis sustain choice. Defaults to a fixed-seed instance.</param>
    /// <returns>One <see cref="SurfaceEmission"/> per chant unit (null entries are excluded).</returns>
    /// <param name="root">
    /// Optional chant-suite root. When supplied, after all units are emitted the per-word
    /// chronon footprints from the surface events are folded back into
    /// <see cref="ChantTimelineNode.Duration"/> on each <see cref="WordNode"/>, then
    /// <see cref="BackPropagateDurations"/> is run to refresh phrase and unit durations.
    /// This keeps the Navigator's word-width display in sync with the actual emitted
    /// playback duration — the pre-allocation <see cref="ChantSchematic.EstimatedChronons"/>
    /// estimate can diverge from the rhythm allocator's real output, and the highlight
    /// follows the Navigator timeline, so a divergence here desyncs highlight from audio.
    /// </param>
    public static List<SurfaceEmission> ProcessAndEmitAll(
        IReadOnlyList<ChantUnitResult> unitResults,
        RhythmApproach approach,
        string resourceNameId,
        Random? rng = null,
        ChantSuiteNode? root = null)
    {
        ArgumentNullException.ThrowIfNull(unitResults);
        rng ??= new Random(0);

        var emissions = new List<SurfaceEmission>();
        var emissionsBySlot = new Dictionary<int, SurfaceEmission>();
        var repriseResolver = new DefaultRepriseResolver();

        ISurfaceEmissionStrategy strategy = approach is RhythmApproach.PseudoMetric
                                                      or RhythmApproach.Solesmes
            ? new MetricSurfaceEmissionStrategy()
            : new AmetricSurfaceEmissionStrategy();

        // Seed-tree mode (ISS-033): emission gets a per-unit seed derived from the
        // unit node's effective seed, so each unit's rhythm realization is reproducible
        // and independent — regenerating one subtree leaves other units' emissions
        // byte-identical. unitResults align 1:1 with the root's ChantUnitNode children
        // (GenerateMelodies adds one result per unit, in order). When the root carries
        // no stored seed (or no root is supplied), the shared rng stream is used.
        var unitNodesBySlot = root?.NodeSeed is int rootEmitSeed
            ? root.Children.OfType<ChantUnitNode>().ToList()
            : null;

        // ISS-073: per-unit resolution of the graded rest lengths. Independent of seed-tree
        // mode — units carry their own RestLengthOverrides bag. The unit list aligns 1:1 with
        // unitResults (one result per unit, in order). When no root is supplied, every unit
        // uses the byte-identical Default.
        var restUnitNodes = root?.Children.OfType<ChantUnitNode>().ToList();
        var suiteRestLengths = root?.RestLengths ?? RestLengthControls.Default;

        // D441: where each unit begins on the piece's timeline, exactly as the merge
        // (DiatonicModalMonophonyStudioWindow, HeadlessChantAssetPipeline) will place it —
        // the first at 0, each next one after the last note of the one before plus its
        // verse-end rest. In Free Metric the verse-end rest is lengthened to end on a beat
        // or bar line (FreeMetricRestAlignment), and each unit's own rests are aligned from
        // its origin. Other rhythms keep the rest exactly as set.
        bool alignVerseEnds = approach == RhythmApproach.PseudoMetric
            && PseudoMetricRhythmAllocator.Parameters.IsFreeMetric;
        ulong alignBar = SchematicSurfaceEmitter.ActiveBarWidthChronons;
        ulong alignBeat = SchematicSurfaceEmitter.ActiveBeatChronons;
        ulong unitOrigin = 0;
        ulong lastContentEnd = 0;
        var verseEndBaseBySlot = new Dictionary<int, ulong>();
        SurfaceEmission PlaceAfter(SurfaceEmission e, ulong verseEndRest)
        {
            ulong contentEnd = unitOrigin + ContentEndChronons(e, alignBar);
            ulong gap = verseEndRest;
            if (alignVerseEnds)
            {
                // D486: as every Free Metric rest — moved back onto a crotchet line a
                // sixteenth or less behind its end by shortening the unit's last note (a
                // crotchet or longer), else lengthened to the next one.
                var placement = FreeMetricRestAlignment.Place(contentEnd, verseEndRest,
                    LastNoteLength(e, alignBar), alignBar, alignBeat);
                if (placement.PullBack > 0 && !ShortenLastNote(e, placement.PullBack, alignBar))
                    placement = FreeMetricRestAlignment.Place(contentEnd, verseEndRest, 0, alignBar, alignBeat);
                contentEnd -= placement.PullBack;
                gap = placement.Length;
            }
            lastContentEnd = contentEnd;
            unitOrigin = contentEnd + gap;
            return e with { InterUnitRestChronons = gap };
        }

        for (int slotIndex = 0; slotIndex < unitResults.Count; slotIndex++)
        {
            var unit = unitResults[slotIndex];

            if (unit.Words.Count == 0)
                continue;

            // ── Literal-reprise short-circuit: clone the finished emission ─────
            // A LITERAL repeat copies finished notes verbatim — we clone the source
            // emission with fresh ChannelBar instances (mutable ObservableCollection)
            // so each emission can be iterated/merged independently.
            //
            // A CONTRAFACTUM repeat must NOT clone: it keeps the source's pitches but
            // re-realizes the rhythm and accents. Its words were already re-flagged and
            // salted (RhythmRerollSalt) in GenerateMelodies, so it falls through to
            // strategy.Emit below — where SchematicProcessor honors the salt (fresh
            // durations) and the new accent layer. Cloning here would silently discard
            // all of that, which is why a contrafactum sounded identical to its source.
            if (unit.IsReprise
                && !unit.ContrafactumRepeat
                && unit.RepriseSourceIndex >= 0
                && emissionsBySlot.TryGetValue(unit.RepriseSourceIndex, out var sourceEmission))
            {
                var cloned = repriseResolver.CloneEmission(sourceEmission);
                // Its verse-end rest: the source's as set, aligned at the copy's own place.
                cloned = PlaceAfter(cloned, verseEndBaseBySlot.TryGetValue(unit.RepriseSourceIndex, out var srcRest)
                    ? srcRest : sourceEmission.InterUnitRestChronons);
                emissions.Add(cloned);
                emissionsBySlot[slotIndex] = cloned;
                continue;
            }

            Random emitRng = rng;
            if (unitNodesBySlot is not null
                && root!.NodeSeed is int rootEmitSeedForUnit
                && slotIndex < unitNodesBySlot.Count)
            {
                emitRng = new Random(Zylafaun.Services.ChantStudio.ChantSeedDerivation
                    .DeriveEmissionSeed(root.EffectiveSeedForChild(rootEmitSeedForUnit, unitNodesBySlot[slotIndex])));
            }

            var unitRestOverride = (restUnitNodes is not null && slotIndex < restUnitNodes.Count)
                ? restUnitNodes[slotIndex].RestLengthOverrides
                : null;
            var resolvedRestLengths = RestLengthControls.Cascade(suiteRestLengths, unitRestOverride);

            var emission = strategy.Emit(unit, approach, resourceNameId, emitRng, resolvedRestLengths,
                originChronon: unitOrigin);
            if (emission is not null)
            {
                // Tag the emission with its resolved verse-end (Chant Unit) rest so the
                // multi-unit merge can place a per-unit inter-chant gap after it — in Free
                // Metric lengthened to a beat or bar line (D441).
                verseEndBaseBySlot[slotIndex] = resolvedRestLengths.ChantUnit;
                emission = PlaceAfter(emission, resolvedRestLengths.ChantUnit);
                emissions.Add(emission);
                emissionsBySlot[slotIndex] = emission;
            }
        }

        // D441 first amendment (his answer 2026-11-08): in Free Metric the piece's last note
        // is lengthened to the end of its bar. Done here, on the finished last emission, so a
        // literal repeat that ends the piece (antiphon - psalm - antiphon) is reached too.
        if (alignVerseEnds && emissions.Count > 0)
            ExtendLastNote(emissions[^1], FreeMetricRestAlignment.ToBarLine(lastContentEnd, alignBar), alignBar);

        // D519: Pseudo-metric (not Free Metric) writes its ordinary note as a crotchet — each
        // finished emission at twice its drawn length, played at twice the tempo.
        if (!KeepDrawnLengthsForTest && ChantTempoCurve.ShapesByTempo(approach, PseudoMetricRhythmAllocator.Parameters))
        {
            ulong fallbackRest = root?.InterChantRestChronons ?? 0UL;
            for (int i = 0; i < emissions.Count; i++)
                emissions[i] = DoubleWrittenLengths(emissions[i], alignBar, fallbackRest);
        }

        if (root is not null)
        {
            // Build a parallel "is reprise" mask so the realignment can skip
            // cloned reprise emissions. Reprise notes carry the source's
            // ProgenitorLinks; counting them again would inflate the source's
            // word durations by an extra full copy.
            var isReprise = new bool[emissions.Count];
            int emissionIdx = 0;
            for (int slotIndex = 0; slotIndex < unitResults.Count; slotIndex++)
            {
                var u = unitResults[slotIndex];
                if (u.Words.Count == 0) continue;
                if (emissionIdx >= emissions.Count) break;
                isReprise[emissionIdx] = u.IsReprise;
                emissionIdx++;
            }
            RealignWordDurationsFromEmissions(root, emissions, isReprise);
        }

        return emissions;
    }

    /// <summary>
    /// Replaces each <see cref="WordNode.Duration"/> with the actual chronon footprint
    /// emitted for that word, expressed in quarter-note units (same convention as the
    /// generator's initial assignment in <c>ProjectorPipelineUnitStrategy</c>).
    /// Then re-runs <see cref="BackPropagateDurations"/> so phrase and unit durations
    /// reflect the new word widths.
    ///
    /// <para>Without this realignment, the Navigator timeline uses
    /// <see cref="ChantSchematic.EstimatedChronons"/> (which is a pre-allocation
    /// prediction that can be off by an order of magnitude for some segment kinds
    /// in pseudo-metric mode). The piano-roll-to-Navigator highlight follows the
    /// Navigator's word positions, so a stale Duration leaves the highlight chasing
    /// a different timeline from the one the audio engine is playing.</para>
    /// </summary>
    private static void RealignWordDurationsFromEmissions(
        ChantSuiteNode root,
        IReadOnlyList<SurfaceEmission> emissions,
        IReadOnlyList<bool> isReprise)
    {
        // Build a lookup from WordNode.Id-as-N-string (the SourceWordId encoding
        // used by SchematicProcessor.cs:241-246) to the live WordNode.
        var wordById = new Dictionary<string, WordNode>(StringComparer.Ordinal);
        foreach (var node in WalkDescendants(root))
        {
            if (node is WordNode w)
                wordById[w.Id.ToString("N")] = w;
        }

        // Sum the chronon duration of every surface event by its originating word.
        // Skip reprise emissions: their notes are clones with ProgenitorLinks still
        // pointing at the SOURCE unit's words, so including them would inflate the
        // source's WordNode.Duration by another full copy. Reprise units' own
        // Duration is mirrored from the source below, after the source is realigned.
        var chrononsBySourceWordId = new Dictionary<string, ulong>(StringComparer.Ordinal);
        for (int ei = 0; ei < emissions.Count; ei++)
        {
            if (ei < isReprise.Count && isReprise[ei]) continue;
            foreach (var evt in emissions[ei].Events)
            {
                // Count both metric (ZyNote) and a-metric (ZyAMNote) surface notes.
                // Solesmes now emits ZyAMNote; without this an a-metric emission would
                // leave WordNode.Duration at the pre-allocation estimate, desyncing the
                // Navigator timeline from the audio engine for the piano-roll highlight.
                ProgenitorLink? noteLink = evt switch
                {
                    ZyNote zn => zn.ProgenitorLink,
                    ZyAMNote za => za.ProgenitorLink,
                    _ => null,
                };
                if (noteLink is not { } link) continue;
                var id = link.SourceWordId;
                if (string.IsNullOrEmpty(id)) continue;
                ulong d = evt.MetricChronons ?? 0UL;
                chrononsBySourceWordId.TryGetValue(id, out var existing);
                chrononsBySourceWordId[id] = existing + d;
            }
        }

        foreach (var (sourceWordId, totalChronons) in chrononsBySourceWordId)
        {
            if (!wordById.TryGetValue(sourceWordId, out var wordNode)) continue;
            if (totalChronons == 0) continue;
            wordNode.Duration = (double)totalChronons / ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        }

        BackPropagateDurations(root);

        // Re-mirror reprise unit durations from their (now-realigned) sources.
        // GenerateMelodies does the same mirror after its initial back-propagation,
        // but using the pre-realignment (estimated) source duration — so without
        // this step the reprise unit's Duration in the Navigator stays at the
        // pre-realignment over-estimate while the source is corrected, making the
        // reprise appear much wider than the original.
        var units = root.Children.OfType<ChantUnitNode>().ToList();
        for (int i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            if (!unit.IsReprise || unit.RepriseSourceIndex < 0) continue;
            if (unit.RepriseSourceIndex >= units.Count) continue;
            var source = units[unit.RepriseSourceIndex];
            unit.Duration = source.Duration;
        }
    }

    private static IEnumerable<ChantTimelineNode> WalkDescendants(ChantTimelineNode node)
    {
        foreach (var child in node.Children)
        {
            yield return child;
            foreach (var descendant in WalkDescendants(child))
                yield return descendant;
        }
    }

    /// <summary>
    /// Ensures the last note of a phrase-boundary or unit-final word carries
    /// the correct cadential flag before the rhythm allocator processes it.
    /// </summary>
    internal static ChantSchematic ApplyPhraseBoundaryCadence(
        ChantSchematic schematic, bool isLastWordOfPhrase, bool isLastWordOfUnit)
    {
        if (!isLastWordOfPhrase && !isLastWordOfUnit)
            return schematic;

        // D277 second half (2026-09-03): a boundary word with no flags at all
        // (a free-walked word never touched by BuildNoteFlags' cadence branch)
        // must still take the stamp — the unit's LAST NOTE carries the final
        // lengthening regardless of what kind of word it belongs to. Build a
        // bare flag array to stamp into; a word with no notes (a rest) has
        // nothing to stamp and returns unchanged.
        if (schematic.NoteFlags.IsDefaultOrEmpty)
        {
            if (schematic.Degrees.IsDefaultOrEmpty)
                return schematic;
            schematic = schematic with
            {
                NoteFlags = [.. new ChantNoteFlags[schematic.Degrees.Length]]
            };
        }

        int last = schematic.NoteFlags.Length - 1;
        var newFlags = schematic.NoteFlags.ToBuilder();

        if (isLastWordOfUnit)
        {
            if ((newFlags[last] & ChantNoteFlags.CadenceFinal) == 0)
                newFlags[last] = (newFlags[last] & ~ChantNoteFlags.CadenceInternal & ~ChantNoteFlags.CadenceConfinal)
                               | ChantNoteFlags.CadenceFinal;
        }
        else
        {
            if ((newFlags[last] & ChantNoteFlags.CadenceConfinal) == 0)
                newFlags[last] = (newFlags[last] & ~ChantNoteFlags.CadenceInternal)
                               | ChantNoteFlags.CadenceConfinal;
        }

        return schematic with { NoteFlags = newFlags.ToImmutable() };
    }

    // The per-phrase 12-second budget cap that stood here was REMOVED by his
    // 2026-08-13 ruling: the 12-second figure was single-singer breath
    // physiology, and a choir sustains past it by staggered breathing — a
    // phrase gets NO length ceiling, and breath is a MARK (a slight
    // shortening of a note inside its own time), never a cap or a cadence.

    /// <summary>
    /// Result for a single chant unit containing all generated word schematics.
    /// </summary>
    /// <param name="Genre">The chant genre (Antiphon, Responsory, Hymn, etc.).</param>
    /// <param name="Label">Display label for the chant unit.</param>
    /// <param name="Mode">Chant mode (1–8) used for this chant unit.</param>
    /// <param name="Words">The generated word-level schematics in phrase order.</param>
    /// <param name="CantusSelection">Corpus-fitting cantus provenance for this unit, when applicable.</param>
    /// <param name="PhraseStartIndices">
    /// Starting index in <paramref name="Words"/> for each phrase.
    /// Used by <see cref="ProcessAndEmitAll"/> to insert inter-phrase rests.
    /// Null when phrase boundaries are unknown (e.g., legacy callers).
    /// </param>
    /// <param name="IsReprise">True when this unit is a reprise (closing antiphon) that should
    /// share the source unit's finished emission rather than being re-processed.</param>
    /// <param name="RepriseSourceIndex">Slot index of the source unit whose emission should be
    /// cloned, or -1 when this unit is not a reprise.</param>
    /// <param name="UnitChrononBudget">Top-down chronon budget derived from the user's
    /// percent-space proportions.  When &gt; 0, <see cref="ProcessAndEmitAll"/> uses
    /// <see cref="ProportionalBudgetAllocator"/> to distribute this budget across words
    /// and absorb post-allocation overhead within it.  Zero means "use bottom-up
    /// EstimatedChronons" (legacy/fallback behavior).</param>
    /// <param name="PhraseTypes">
    /// The <see cref="Navigation.PhraseTypeKind"/> of each phrase, parallel to
    /// <paramref name="PhraseStartIndices"/> (entry p describes the phrase starting at
    /// PhraseStartIndices[p]). Used by the detect-only phrase-conformance audit
    /// (ISS-044). Null when phrase identity is unknown (legacy/corpus callers); a null
    /// ENTRY means that phrase carries no type (free composition).</param>
    /// <param name="ContrafactumRepeat">True when this reprise is re-realized as a contrafactum.</param>
    /// <param name="PhraseThesis">
    /// Each phrase's thesis amount in [0, 1], parallel to <paramref name="PhraseStartIndices"/>:
    /// its resolved rhythmic arsis–thesis dial's weight times its lean toward thesis
    /// (D434 first amendment), which broadens the approach to the phrase's cadences. Null
    /// (strategies that resolve no dials) = 0 for every phrase.</param>
    /// <param name="PhraseArsis">
    /// Each phrase's arsis urgency amount in [0, 1], parallel to
    /// <paramref name="PhraseStartIndices"/> (D443 second amendment): the resolved Rhythmic
    /// dial's weight times the Arsis Urgency, which slows the phrase's first notes a little and
    /// hurries the later ones of its arsis. Null = 0 for every phrase.</param>
    /// <param name="PhraseArsisStrengths">
    /// Each phrase's arsis strengths, parallel to <paramref name="PhraseStartIndices"/> (D443
    /// fifth amendment): how strongly its arsis acts if it opens melodically, and on a melisma.
    /// Null = the default strengths for every phrase.</param>
    public sealed record ChantUnitResult(
        ChantLevelKind Genre,
        string Label,
        int Mode,
        List<WordSchematic> Words,
        CantusSelectionInfo? CantusSelection,
        IReadOnlyList<int>? PhraseStartIndices = null,
        bool IsReprise = false,
        int RepriseSourceIndex = -1,
        ulong UnitChrononBudget = 0,
        IReadOnlyList<Navigation.PhraseTypeKind?>? PhraseTypes = null,
        bool ContrafactumRepeat = false,
        IReadOnlyList<double>? PhraseThesis = null,
        IReadOnlyList<double>? PhraseArsis = null,
        IReadOnlyList<Structure.CadenceApproachSlowing.ArsisStrengths>? PhraseArsisStrengths = null);

    public sealed record CantusSelectionInfo(
        Guid ChantUnitNodeId,
        string ChantLabel,
        ChantLevelKind ChantKind,
        int Mode,
        string? GenreCode,
        string CantusMelodyId,
        int GenreCandidateCount,
        int CandidateCount,
        string SelectionRoute,
        int TargetNoteCount = 0,
        int PickedNoteCount = 0);

    /// <summary>
    /// Re-realizes a reprised unit's words as a contrafactum — same pitches, new
    /// rhythm/accent. Each non-rest word gets two things, both keyed off the same
    /// deterministic <paramref name="rng"/>:
    /// <list type="number">
    /// <item>a fresh accent/articulation layer: the source's transferable marks are
    /// stripped and the borrower lays down a new pattern (always available now via
    /// the same-length-window fallback), preserving structural marks (cadences,
    /// phrase/word/neume starts); and</item>
    /// <item>a non-zero <see cref="ChantSchematic.RhythmRerollSalt"/> so the rhythm
    /// pass freely re-rolls the per-note durations (new timing; total span free to
    /// differ — the word's Length is reconciled to whatever it emits).</item>
    /// </list>
    /// Deterministic for a given <paramref name="rng"/>; rests and single-note words
    /// pass through unchanged.
    /// </summary>
    private static List<WordSchematic> ReRealizeContrafactumRhythm(
        List<WordSchematic> words, int mode, Random rng)
    {
        var result = new List<WordSchematic>(words.Count);
        foreach (var word in words)
        {
            var schematic = word.Schematic;
            if (word.IsRest || schematic.Degrees.Length < 2)
            {
                result.Add(word);
                continue;
            }

            // Deterministic, non-zero salt → re-rolled durations downstream.
            int rhythmSalt = rng.Next();
            if (rhythmSalt == 0) rhythmSalt = 1;

            ImmutableArray<ChantNoteFlags> newFlags = schematic.NoteFlags;
            if (!schematic.NoteFlags.IsDefaultOrEmpty)
            {
                var stripped = StripTransferableFlags(schematic.NoteFlags);
                newFlags = ContrafactumRhythmBorrower.ApplyToFlags(
                    schematic.Degrees, stripped, mode, intensity: 1.0, rng);
            }

            result.Add(word with
            {
                Schematic = schematic with
                {
                    NoteFlags = newFlags,
                    RhythmRerollSalt = rhythmSalt,
                    Provenance = WordProvenance.Contrafactum
                }
            });
        }
        return result;
    }

    /// <summary>
    /// Clears the borrower's transferable marks (accent / neume articulation /
    /// contour / syllable) from every note, leaving structural marks intact, so a
    /// fresh accent layer can replace rather than accumulate on the old one.
    /// </summary>
    private static ImmutableArray<ChantNoteFlags> StripTransferableFlags(
        ImmutableArray<ChantNoteFlags> flags)
    {
        var builder = ImmutableArray.CreateBuilder<ChantNoteFlags>(flags.Length);
        foreach (var f in flags)
            builder.Add(f & ~ContrafactumRhythmBorrower.TransferableFlags);
        return builder.MoveToImmutable();
    }

    /// <summary>
    /// A single word's generated output, pairing the segment identity with its schematic.
    /// </summary>
    /// <param name="Segment">The melodic segment kind (Initium, Tenor, etc.).</param>
    /// <param name="Name">Display name of the word.</param>
    /// <param name="Schematic">The generated pitch-degree schematic.</param>
    /// <param name="IsRest">True when this entry carries no pitch content and stands for a
    /// HOLE — a user-emptied phrase/word slot that must sound as a rest of
    /// <paramref name="RestChronons"/> until it is refilled. Emission strategies lay it out
    /// as empty bar(s); the load pipeline's gap-fill then materializes the silence.</param>
    /// <param name="RestChronons">Length in chronons of the rest, when <paramref name="IsRest"/>.</param>
    public sealed record WordSchematic(
        MelodicSegmentKind Segment,
        string Name,
        ChantSchematic Schematic,
        bool IsRest = false,
        ulong RestChronons = 0)
    {
        /// <summary>
        /// Builds a rest "word" that holds <paramref name="chronons"/> of time but emits no
        /// pitch, so a deleted sub-unit slot (a hole) sounds as a rest of its own duration.
        /// </summary>
        public static WordSchematic Rest(string name, ulong chronons, int mode, int finalisMidi, string? sourceWordId)
            => new(
                MelodicSegmentKind.Tenor, // arbitrary; never realized as pitch
                name,
                new ChantSchematic
                {
                    Degrees = ImmutableArray<int>.Empty,
                    Mode = mode,
                    FinalisMidi = finalisMidi,
                    EstimatedChronons = chronons,
                    SourceWordId = sourceWordId,
                },
                IsRest: true,
                RestChronons: chronons);
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.ChantStudio;

/// <summary>
/// The studio's Save Asset pipeline, callable headlessly: recipe + seed in,
/// finished <see cref="MelodyAsset"/> out — GenerateMelodies → ProcessAndEmitAll
/// under the recipe's bar width → emission merge → dynamics bake → recipe
/// capture. Transcribed from <c>DiatonicModalMonophonyStudioWindow.RunMelodyPipeline</c>
/// (keep in behavioral sync with the window); extracted here from the batch
/// harness (<c>BatchMelodyAssetGenerationHarness</c>, which now delegates) so
/// the app side — e.g. the cantus-firmus commissioner — and the harness share
/// ONE transcription instead of drifting copies.
///
/// Headless-safe: no UI, no Dispatcher. Does NOT register the asset anywhere —
/// the caller decides whether it goes into the melody store.
/// </summary>
public static class HeadlessChantAssetPipeline
{
    /// <summary>
    /// Generate one melody asset from <paramref name="recipe"/> under
    /// <paramref name="seed"/>, deterministically. Returns null when generation
    /// or emission produced nothing (a defect in the recipe, not an exception).
    /// </summary>
    /// <param name="recipe">The full generation recipe (settings + suite tree).</param>
    /// <param name="seed">Root seed; the whole seed tree derives from it.</param>
    /// <param name="resourceTitle">The produced asset's ResourceNameId.</param>
    /// <param name="forceChurchMode">When set (1–9), the suite's framing mode is
    /// forced to this church mode and every per-node override is cleared, so the
    /// whole piece is generated in the requested mode.</param>
    /// <param name="transformTree">Optional structural transform applied to the
    /// rehydrated tree before seeding (the harness's versify hook).</param>
    /// <param name="forcePseudoMetric">The rhythm is Pseudo-metric, whatever the recipe's (ruling
    /// C217); the recipe's other rhythm values stay, and the asset's own recipe records it.</param>
    public static MelodyAsset? Generate(
        ChantGenerationRecipe recipe,
        int seed,
        string resourceTitle,
        int? forceChurchMode = null,
        Action<ChantSuiteNode>? transformTree = null,
        bool forcePseudoMetric = false)
    {
        if (recipe is null) throw new ArgumentNullException(nameof(recipe));

        // The recipe's tuning is adopted into process-global statics for the run
        // (GenerateCore below). Unlike the studio (where adopting the recipe's
        // dials IS the point), a headless generation must not leave them changed:
        // it runs inside someone else's process state (the CF commissioner
        // mid-session, a test suite), and a leak permanently reprograms the
        // caller's live tuning. Snapshot, run, restore.
        var priorSolesmes = SolesmesRhythmAllocator.Parameters;
        var priorPseudoMetric = PseudoMetricRhythmAllocator.Parameters;
        double priorConjunct = Generators.GregorianChant.Stochastic.ConjunctDominanceParameters.Dial;
        double priorRepercussion = Generators.GregorianChant.Stochastic.RepercussionParameters.Dial;
        double priorCrotchet = ChantTempo.CrotchetMilliseconds;
        try
        {
            return GenerateCore(recipe, seed, resourceTitle, forceChurchMode, transformTree, forcePseudoMetric);
        }
        finally
        {
            SolesmesRhythmAllocator.Parameters = priorSolesmes;
            PseudoMetricRhythmAllocator.Parameters = priorPseudoMetric;
            Generators.GregorianChant.Stochastic.ConjunctDominanceParameters.Dial = priorConjunct;
            Generators.GregorianChant.Stochastic.RepercussionParameters.Dial = priorRepercussion;
            ChantTempo.CrotchetMilliseconds = priorCrotchet;
        }
    }

    private static MelodyAsset? GenerateCore(
        ChantGenerationRecipe recipe,
        int seed,
        string resourceTitle,
        int? forceChurchMode,
        Action<ChantSuiteNode>? transformTree,
        bool forcePseudoMetric)
    {
        // The recipe's process-global statics — the same ones ApplyRecipe restores
        // in the studio — so rhythm and conjunct density match the recipe.
        if (recipe.SolesmesRhythm != null)
            SolesmesRhythmAllocator.Parameters = recipe.SolesmesRhythm;
        if (recipe.PseudoMetricRhythm != null)
            PseudoMetricRhythmAllocator.Parameters = recipe.PseudoMetricRhythm;
        if (forcePseudoMetric) // as the chant studio's Rhythm box sets it
            PseudoMetricRhythmAllocator.Parameters = PseudoMetricRhythmAllocator.Parameters with
            {
                PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0,
            };
        if (recipe.ConjunctDominanceDial is double dial)
            Generators.GregorianChant.Stochastic.ConjunctDominanceParameters.Dial = dial;
        if (recipe.RepercussionDial is double repercussion)
            Generators.GregorianChant.Stochastic.RepercussionParameters.Dial = repercussion;
        if (recipe.CrotchetMilliseconds is double crotchet)
            ChantTempo.CrotchetMilliseconds = crotchet;

        int tsNum = recipe.TimeSignatureNumerator ?? 4;
        int tsDen = recipe.TimeSignatureDenominator ?? 4;
        ulong barWidthChronons = SchematicSurfaceEmitter.BarWidthForSignature(tsNum, tsDen);
        var approach = forcePseudoMetric ? RhythmApproach.PseudoMetric : recipe.RhythmApproach;

        // Rehydrate the recipe's suite onto a fresh tree; wipe its stored seed
        // tree and anchor the requested root seed — the same state a fresh studio
        // Generate would produce under these settings.
        var root = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(root, recipe);
        transformTree?.Invoke(root);

        if (forceChurchMode is int mode)
        {
            root.FramingMode = mode; // setter clamps to 1..9
            ClearModeOverrides(root);
            root.PropagateMode(root.FramingMode);
        }

        ClearStoredSeeds(root);
        root.NodeSeed = seed;

        var generationRng = new Random(seed);
        var emissionRng = new Random(unchecked(seed * 397 ^ 0x5A5A5A5A));

        var coordinator = new ChantGenerationCoordinator();
        var unitResults = coordinator.GenerateMelodies(
            root,
            fragmentPicker: CentoFragmentPickerProvider.Instance,
            rng: generationRng);
        if (unitResults.Count == 0)
            return null;

        List<SurfaceEmission> emissions;
        using (SchematicSurfaceEmitter.WithBarWidth(barWidthChronons, SchematicSurfaceEmitter.BeatForSignature(tsNum, tsDen)))
        {
            emissions = coordinator.ProcessAndEmitAll(
                unitResults, approach, resourceTitle, emissionRng, root);
        }
        if (emissions.Count == 0)
            return null;

        return AssembleAsset(
            root, unitResults, emissions, approach, resourceTitle,
            barWidthChronons, tsNum, tsDen, seed, recipe);
    }

    private static void ClearStoredSeeds(ChantTimelineNode node)
    {
        node.NodeSeed = null;
        foreach (var child in node.Children)
            ClearStoredSeeds(child);
    }

    private static void ClearModeOverrides(ChantTimelineNode node)
    {
        foreach (var child in node.Children)
        {
            child.Mode = null;
            ClearModeOverrides(child);
        }
    }

    /// <summary>
    /// The studio's emission-merge + asset-assembly tail (Pass 1 absolute rebase,
    /// inter-chant gap, Pass 2 bar quantization, a-metric fill, dynamics bake,
    /// recipe capture). Moved verbatim from the batch harness.
    /// </summary>
    public static MelodyAsset AssembleAsset(
        ChantSuiteNode suiteNode,
        List<ChantMelodyGenerator.ChantUnitResult> unitResults,
        List<SurfaceEmission> emissions,
        RhythmApproach approach,
        string resourceTitle,
        ulong barWidth,
        int tsNum,
        int tsDen,
        int seed,
        ChantGenerationRecipe sourceRecipe)
    {
        SurfaceBarKind barKind = emissions[0].BarKind;
        ulong interChantRest = suiteNode.InterChantRestChronons;

        // Pass 1: compute absolute offsets per emission and collect all events.
        var absoluteNotes = new List<(ulong absStart, ulong duration, ChannelEvent source)>();
        // D443 tenth amendment: each note's tempo speed (1 unless Pseudo-metric shaped it).
        var tempoNotes = new List<(ulong Start, ulong Length, double Speed)>();
        ulong cursor = 0;

        for (int emissionIndex = 0; emissionIndex < emissions.Count; emissionIndex++)
        {
            var emission = emissions[emissionIndex];
            bool isLastEmission = emissionIndex == emissions.Count - 1;

            for (int barIndex = 0; barIndex < emission.Bars.Length; barIndex++)
            {
                ulong barOrigin = cursor + (ulong)barIndex * barWidth;
                foreach (var evt in emission.Bars[barIndex].Events.ToList())
                {
                    if (evt is not (ZyNote or ZyAMNote))
                        continue;
                    ulong absStart = barOrigin + evt.StartTime;
                    ulong dur = evt.MetricChronons ?? 0UL;
                    absoluteNotes.Add((absStart, dur, evt));
                    tempoNotes.Add((absStart, dur, ChantTempoCurve.SpeedOf(emission, evt)));
                }
            }

            cursor += (ulong)emission.Bars.Length * barWidth;

            ulong contentEnd = 0;
            {
                ulong emissionOrigin = cursor - (ulong)emission.Bars.Length * barWidth;
                for (int barIndex = 0; barIndex < emission.Bars.Length; barIndex++)
                {
                    ulong barOrigin = emissionOrigin + (ulong)barIndex * barWidth;
                    foreach (var evt in emission.Bars[barIndex].Events.ToList())
                    {
                        if (evt is ZyNote or ZyAMNote)
                        {
                            ulong end = barOrigin + evt.StartTime + (evt.MetricChronons ?? 0UL);
                            if (end > contentEnd)
                                contentEnd = end;
                        }
                    }
                }
            }
            // 2026-11-11 (found with the D443 eighth amendment): the piece ends with its last
            // note's bar. A last unit that begins mid-bar has its own bars counted from there,
            // so its last own bar overhangs the merged grid; sizing by it added an empty bar.
            if (isLastEmission && contentEnd > 0)
                cursor = contentEnd;

            if (!isLastEmission)
            {
                // ISS-073: per-unit Chant Unit rest, falling back to the suite-level value.
                // The gap is EXACT (user ruling, 2026-07-10): the verse-end rest on the
                // surface IS the configured length. The old round-up to the next barline
                // padded it to varying 5/8–1 1/8-whole gaps and was ruled a bug. Later
                // units may therefore begin mid-bar (and a pre-sliced note may overhang
                // its merged bar); playback and the piano roll read absolute times — the
                // merged bar grid is a transcription reference only.
                ulong gapRest = emission.InterUnitRestChronons > 0
                    ? emission.InterUnitRestChronons
                    : interChantRest;
                cursor = contentEnd + gapRest;
            }
        }

        // Pass 2: quantize absolute events into uniform bars.
        ulong totalAbsoluteSpan = cursor;
        ulong lastNoteEnd = 0;
        foreach (var (absStart, dur, _) in absoluteNotes)
        {
            ulong end = absStart + dur;
            if (end > lastNoteEnd)
                lastNoteEnd = end;
        }
        int totalBarCount = (int)((Math.Max(lastNoteEnd, totalAbsoluteSpan) + barWidth - 1) / barWidth);
        if (totalBarCount < 1) totalBarCount = 1;

        // C215: only some of the antiphon's measures make the piece (as the studio's merge does).
        var selection = barKind == SurfaceBarKind.Ametric ? null : MeasureSelection.Of(suiteNode, totalBarCount, barWidth);
        if (selection is not null)
        {
            totalBarCount = selection.Count;
            tempoNotes = selection.Tempos(tempoNotes);
            lastNoteEnd = 0;
        }

        var mergedBars = ImmutableArray.CreateBuilder<ChannelBar>();
        var mergedEvents = ImmutableArray.CreateBuilder<ChannelEvent>();

        if (barKind != SurfaceBarKind.Ametric)
        {
            // Metric path: fuse per-emission tie chains (split against each unit's
            // PRIVATE bar grid) back into logical notes and re-derive the splitting
            // against the MERGED grid — extension values keep their ruled base|tail
            // form (ISS-105), notes split at real barlines only, and a within-bar
            // span with no single written form splits into single-glyph tied
            // values. Mirrors the studio merge exactly.
            var metricBars = new ChannelBar_Voice[totalBarCount];
            for (int b = 0; b < totalBarCount; b++)
                metricBars[b] = new ChannelBar_Voice(channelIndex: 0, measureNumber: b + 1);

            var fusedNotes = SchematicSurfaceEmitter.FuseTiedNoteChains(absoluteNotes);
            if (selection is not null) fusedNotes = selection.Notes(fusedNotes);
            foreach (var (absStart, dur, source) in fusedNotes)
            {
                if (source is not (ZyNote or ZyAMNote))
                    continue;

                foreach (var piece in SchematicSurfaceEmitter.ComposeBarGridPieces(
                             absStart, dur, barWidth))
                {
                    int targetBar = (int)(piece.AbsStart / barWidth);
                    if (targetBar >= totalBarCount)
                        targetBar = totalBarCount - 1;
                    ulong localStart = piece.AbsStart - (ulong)targetBar * barWidth;

                    ZyNote placed;
                    if (source is ZyNote srcNote)
                    {
                        placed = (ZyNote)srcNote.Clone();
                        placed.StartTime = localStart;
                        placed.Channel = 0;
                    }
                    else
                    {
                        var srcAM = (ZyAMNote)source;
                        placed = new ZyNote(
                            startTime: localStart,
                            duration: piece.Duration,
                            pitch: srcAM.MidiNoteNum,
                            velocity: srcAM.Velocity,
                            channel: 0,
                            sourceKind: EventSourceKind.Generated);
                        placed.ProgenitorLink = srcAM.ProgenitorLink;
                        placed.Role = srcAM.Role;
                    }
                    placed.AbsoluteStartTime = piece.AbsStart;
                    placed.MetricChronons = piece.Duration;
                    placed.IsExtensionValue = piece.IsExtensionValue;
                    SchematicSurfaceEmitter.ApplyTie(placed, piece.Tie);

                    metricBars[targetBar].AddEventDirect(placed);
                    mergedEvents.Add(placed);
                }
            }

            foreach (var bar in metricBars)
                mergedBars.Add(bar);
        }
        else
        {
            for (int b = 0; b < totalBarCount; b++)
                mergedBars.Add(new ChannelBar_AMetricVoice(channelIndex: 0, measureNumber: b + 1));

            foreach (var (absStart, dur, source) in absoluteNotes)
            {
                int targetBar = (int)(absStart / barWidth);
                if (targetBar >= totalBarCount)
                    targetBar = totalBarCount - 1;
                ulong localStart = absStart - (ulong)targetBar * barWidth;

                ChannelEvent placed;
                if (source is ZyNote srcNote)
                {
                    var clone = (ZyNote)srcNote.Clone();
                    clone.StartTime = localStart;
                    clone.Channel = 0;
                    clone.AbsoluteStartTime = absStart;
                    placed = clone;
                }
                else if (source is ZyAMNote srcAM)
                {
                    placed = new ZyAMNote(
                        startTime: localStart,
                        duration: dur,
                        pitch: srcAM.MidiNoteNum,
                        velocity: srcAM.Velocity,
                        offVelocity: srcAM.OffVelocity,
                        channel: 0)
                    {
                        SourceKind = srcAM.SourceKind,
                        ProgenitorLink = srcAM.ProgenitorLink
                    };
                    placed.AbsoluteStartTime = absStart;
                }
                else
                {
                    continue;
                }

                mergedBars[targetBar].AddEventDirect(placed);
                mergedEvents.Add(placed);
            }
        }

        // Total = full bars up to the last NOTE-BEARING bar + its content span
        // (ISS-112: measuring the last bar of the ARRAY overshot by a full bar
        // when the merge left a trailing empty bar). Content spans include a
        // note's overhang past its start bar, so this reaches the true last
        // note end; the guard below is a belt for the degenerate no-bars case.
        ulong mergedChronons = MergedBarTotals.TotalChronons(mergedBars, barWidth);
        if (lastNoteEnd > mergedChronons) mergedChronons = lastNoteEnd;

        // A-metric fill (gaps → ZyAMRest, tail → ZyAMArtifact).
        if (barKind == SurfaceBarKind.Ametric && mergedBars.Count > 0)
        {
            void PlaceAmetricFill(ChannelEvent fill, ulong absStart, ulong duration)
            {
                if (duration == 0) return;
                int targetBar = (int)(absStart / barWidth);
                if (targetBar >= mergedBars.Count) targetBar = mergedBars.Count - 1;
                if (targetBar < 0) return;
                fill.StartTime = absStart - (ulong)targetBar * barWidth;
                fill.Channel = 0;
                fill.AbsoluteStartTime = absStart;
                mergedBars[targetBar].AddEventDirect(fill);
                mergedEvents.Add(fill);
            }

            var amCoverage = mergedEvents
                .Where(e => e is ZyAMNote or ZyNote)
                .OrderBy(e => e.AbsoluteStartTime)
                .ToList();

            ulong fillCursor = 0;
            foreach (var n in amCoverage)
            {
                ulong nStart = n.AbsoluteStartTime;
                ulong nEnd = nStart + (n.MetricChronons ?? 0UL);
                if (nStart > fillCursor)
                    PlaceAmetricFill(new ZyAMRest(0UL, nStart - fillCursor, 0), fillCursor, nStart - fillCursor);
                if (nEnd > fillCursor) fillCursor = nEnd;
            }
            if (fillCursor < mergedChronons)
                PlaceAmetricFill(new ZyAMArtifact("trail", 0UL, mergedChronons - fillCursor, 0), fillCursor, mergedChronons - fillCursor);
        }

        int mode = unitResults.Count > 0 ? unitResults[0].Mode : 1;
        int finalisMidi = ChantMelodyGenerator.DefaultFinalisMidi(mode);

        var mergedEmission = new SurfaceEmission
        {
            Bars = mergedBars.ToImmutable(),
            Events = mergedEvents.ToImmutable(),
            BarKind = barKind,
            RhythmApproach = approach,
            ResourceNameId = resourceTitle,
            TotalChronons = mergedChronons,
            ChannelIndex = 0
        };

        // Dynamics bake — deterministic, no RNG (see the studio pipeline).
        // D104: the composer writes onto the notes; the bars carry the dynamics.
        VelocityEnvelopeComposer.ComposeInto(suiteNode, mergedEmission.Events);

        return new MelodyAsset
        {
            Bars = mergedEmission.Bars,
            BarKind = mergedEmission.BarKind,
            RhythmApproach = mergedEmission.RhythmApproach,
            ChannelKey = 0,
            ResourceNameId = resourceTitle,
            Mode = mode,
            FinalisMidi = finalisMidi,
            // D479: the crotchet reference; D519 second amendment: held at the Tempo lane's top
            // where the piece is written at twice its drawn length.
            DefaultTempoBpm = ChantTempoCurve.WrittenTempoBpm(ChantTempoCurve.LengthFactorOf(emissions)),
            TimeSignature = new TimeSignature(tsNum, tsDen),
            TotalChronons = mergedEmission.TotalChronons,
            // D443 tenth amendment: Pseudo-metric's arsis and thesis, as the tempo.
            FunctionCurves = ChantTempoCurve.Build(tempoNotes, mergedEmission.TotalChronons, ChantTempo.WrittenTempoBpm)
                is { } tempoCurve ? ImmutableArray.Create(tempoCurve) : ImmutableArray<MelodyFunctionCurve>.Empty,
            GeneratedUtc = DateTime.UtcNow,
            Recipe = ChantGenerationRecipeService.Build(
                suiteNode, seed, approach, "System", resourceTitle,
                sourceRecipe.ModePresetName, sourceRecipe.Stochastic, tsNum, tsDen)
        };
    }

}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Stage-3 consumption tests for ISS-073: the graded <see cref="RestLengthControls"/> resolved
/// per unit actually drives the cadence/breath terminator durations in surface emission. Uses
/// the Solesmes a-metric path (the form that surfaced the bug, and which does not slice rests
/// at bar boundaries, so a multi-eighth rest survives as a single event for assertion).
/// </summary>
public class RestLengthEmissionTests
{
    private const ulong Eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private const ulong Half = ChrononTime.CHRONONS_PER_HALF_NOTE;

    private static List<ulong> RestDurations(IEnumerable<SurfaceEmission> emissions) =>
        emissions.SelectMany(e => e.Events)
            .OfType<ZyAMRest>()
            .Select(r => r.MetricChronons ?? 0)
            .Where(d => d > 0)
            .ToList();

    [Fact]
    public void GradedPhraseFinalCadence_ProducesAHalfNoteRest_WhereDefaultProducesNone()
    {
        // The phrase-boundary terminator is the PhraseFinalCadence level. With the default
        // (eighth) no half-note rest can appear; raising that level to a half note must make
        // the phrase-boundary rest a half note — proving the control reaches emission and that
        // the default stays byte-identical.
        bool exercisedAMultiPhraseUnit = false;

        for (int seed = 0; seed < 60; seed++)
        {
            // A built unit on the projector's path (D375 removed the corpus fitting
            // this test once drove with γ = 1 on a bare unit).
            var root = new ChantSuiteNode();
            root.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));

            var units = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed));
            if (units.Count == 0) continue;

            var result = units[0];
            var phraseStarts = result.PhraseStartIndices ?? new[] { 0 };
            if (phraseStarts.Count < 2) continue; // need an interior phrase boundary
            exercisedAMultiPhraseUnit = true;

            // Default: phrase-boundary rests are eighths — no half-note rest.
            root.RestLengths = RestLengthControls.Default;
            var defaultRests = RestDurations(ChantMelodyGenerator.ProcessAndEmitAll(
                new[] { result }, RhythmApproach.Solesmes, $"def-{seed}", new Random(seed), root));
            Assert.DoesNotContain(Half, defaultRests);

            // Graded: the phrase-final cadence becomes a half-note breath.
            root.RestLengths = RestLengthControls.Default.With(RestLevel.PhraseFinalCadence, Half);
            var gradedRests = RestDurations(ChantMelodyGenerator.ProcessAndEmitAll(
                new[] { result }, RhythmApproach.Solesmes, $"grd-{seed}", new Random(seed), root));
            Assert.Contains(Half, gradedRests);

            break;
        }

        Assert.True(exercisedAMultiPhraseUnit,
            "Expected at least one seed in [0,60) to produce a multi-phrase unit.");
    }

    [Fact]
    public void UnitOverride_WidensJustThatUnitsVerseEndRest()
    {
        // The per-unit ChantUnit override travels onto the emission as InterUnitRestChronons,
        // so the multi-unit merge can give one verse a broader stop than its siblings.
        for (int seed = 0; seed < 30; seed++)
        {
            var root = new ChantSuiteNode();
            var overridden = ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1);
            overridden.RestLengthOverrides = new RestLengthOverrides { ChantUnit = Half };
            root.Children.Add(overridden);

            var units = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed));
            if (units.Count == 0) continue;

            var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
                units, RhythmApproach.Solesmes, $"override-{seed}", new Random(seed), root);
            if (emissions.Count == 0) continue;

            Assert.Equal(Half, emissions[0].InterUnitRestChronons);
            return;
        }

        Assert.Fail("Expected at least one seed in [0,30) to produce a non-empty emission.");
    }

    [Fact]
    public void PhraseFinalCadenceRest_CarriesThePrecedingWordsProvenance()
    {
        // A breath/cadence rest belongs to the phrase that just cadenced, so the
        // emitter stamps it with that word's SourceWordId (EntryIndex -1), making
        // rests part of their node instead of orphaned timeline filler.
        //
        // Built deterministically: two real words; PhraseStartIndices marks word B
        // as a new phrase, so word A is a phrase-final word and gets a phrase-final
        // cadence rest after it. That rest must carry word A's id.
        const int mode = 1;
        int finalis = ChantMelodyGenerator.DefaultFinalisMidi(mode);

        ChantMelodyGenerator.WordSchematic Word(string id, int[] degrees) => new(
            MelodicSegmentKind.Tenor,
            id,
            new ChantSchematic
            {
                Degrees = degrees.ToImmutableArray(),
                Mode = mode,
                FinalisMidi = finalis,
                EstimatedChronons = ChrononTime.CHRONONS_PER_QUARTER_NOTE * (ulong)degrees.Length,
                SourceWordId = id,
            });

        var unit = new ChantMelodyGenerator.ChantUnitResult(
            Genre: ChantLevelKind.Antiphon,
            Label: "test",
            Mode: mode,
            Words: new List<ChantMelodyGenerator.WordSchematic>
            {
                Word("wordA", new[] { 0, 1, 2 }),
                Word("wordB", new[] { 2, 1, 0 }),
            },
            CantusSelection: null,
            PhraseStartIndices: new[] { 0, 1 });

        var restLengths = RestLengthControls.Default.With(RestLevel.PhraseFinalCadence, Half);
        var emission = new MetricSurfaceEmissionStrategy().Emit(
            unit, RhythmApproach.Solesmes, "test", new Random(0), restLengths);

        Assert.NotNull(emission);

        // The phrase-final rest follows word A and carries word A's provenance.
        var stampedRest = emission!.Events
            .OfType<ZyAMRest>()
            .FirstOrDefault(r => r.ProgenitorLink?.SourceWordId != null);

        Assert.NotNull(stampedRest);
        Assert.Equal("wordA", stampedRest!.ProgenitorLink!.Value.SourceWordId);
        Assert.Equal(-1, stampedRest.ProgenitorLink.Value.EntryIndex);
    }

    [Fact]
    public void ALineOfEvenQuarters_TakesNoBreathMark_ForNoNoteIsLong()
    {
        // D462: a breath mark falls only after a note long against the two before it.
        // Built deterministically: one phrase of three words, the first long enough
        // (over the twelve-second breath target) that a breath is due at its boundary,
        // with rising non-cadential degrees so the boundary is not promoted to a medial
        // cadence. Every note but the last is a quarter, so no breath falls. (Before
        // D462 a breath fell at the word join whatever the lengths; the mark's own shape,
        // a sixteenth out of the note it follows, is BreathPlacementTests'.)
        // D479: at a crotchet of 800 ms the sixteen quarters of the first word take 12.8 s,
        // over the target (at the 400 at start they would take 6.4 s and no breath be due).
        double priorCrotchet = ChantTempo.CrotchetMilliseconds;
        ChantTempo.CrotchetMilliseconds = 800;
        try
        {
            ALineOfEvenQuarters_AtTheReferenceInForce();
        }
        finally
        {
            ChantTempo.CrotchetMilliseconds = priorCrotchet;
        }
    }

    private static void ALineOfEvenQuarters_AtTheReferenceInForce()
    {
        const int mode = 1;
        int finalis = ChantMelodyGenerator.DefaultFinalisMidi(mode);
        ulong sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;

        ChantMelodyGenerator.WordSchematic Word(string id, int[] degrees) => new(
            MelodicSegmentKind.Tenor,
            id,
            new ChantSchematic
            {
                Degrees = degrees.ToImmutableArray(),
                Mode = mode,
                FinalisMidi = finalis,
                EstimatedChronons = ChrononTime.CHRONONS_PER_QUARTER_NOTE * (ulong)degrees.Length,
                SourceWordId = id,
            });

        var longRising = new[] { 0, 1, 2, 3, 4, 3, 4, 5, 4, 5, 6, 5, 6, 7, 6, 7 };
        var unit = new ChantMelodyGenerator.ChantUnitResult(
            Genre: ChantLevelKind.Antiphon,
            Label: "subordinate-pause",
            Mode: mode,
            Words: new List<ChantMelodyGenerator.WordSchematic>
            {
                Word("long", longRising),
                Word("middle", new[] { 7, 6, 5 }),
                Word("last", new[] { 2, 1, 0 }),
            },
            CantusSelection: null,
            PhraseStartIndices: new[] { 0 });

        var emission = new MetricSurfaceEmissionStrategy().Emit(
            unit, RhythmApproach.Solesmes, "subordinate-pause", new Random(0),
            RestLengthControls.Default);
        Assert.NotNull(emission);

        var events = emission!.Events.OrderBy(e => e.AbsoluteStartTime).ToList();
        Assert.True(events.OfType<ZyAMNote>().Count(n => (n.MetricChronons ?? 0) == ChrononTime.CHRONONS_PER_QUARTER_NOTE) >= 19,   // D443 eighth amendment: the last word's first note is no longer raised across the join
            "the line is of even quarters");
        Assert.True(BreathPlacement.Seconds(events.OfType<ZyAMNote>().Take(16).Aggregate(0UL, (t, n) => t + (n.MetricChronons ?? 0))) > 12.0,
            "a breath is due inside the line");
        Assert.DoesNotContain(events.OfType<ZyAMRest>(), r => (r.MetricChronons ?? 0) == sixteenth);
    }

    [Fact]
    public void NoRoot_FallsBackToByteIdenticalDefault()
    {
        // Without a root there is no RestLengths to read; the emission must use the Default
        // (eighth phrase rests) — byte-identical to pre-feature behavior.
        var root = new ChantSuiteNode();
        root.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));
        var units = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(3));
        Assert.NotEmpty(units);

        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            units, RhythmApproach.Solesmes, "noroot"); // no root passed
        var rests = RestDurations(emissions);

        Assert.DoesNotContain(Half, rests);
        // The Default's ChantUnit level is a quarter note — the legacy inter-unit rest, so the
        // merge's verse-end gap is byte-identical to pre-feature behavior.
        Assert.All(emissions, e => Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE, e.InterUnitRestChronons));
    }
}

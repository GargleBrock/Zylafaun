using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D434 and its first amendment: the notes approaching a cadence never get shorter, in every
/// rhythm. Where a note in the approach (the cadence note and the eight before it) is shorter
/// than the one before it, it is raised to that note's length — across word joins within a
/// phrase — and the rhythmic arsis–thesis dial's lean toward thesis broadens the approach.
/// </summary>
public class CadenceApproachSlowingTests : IDisposable
{
    private const ulong T32 = ChrononTime.CHRONONS_PER_32ND_NOTE;
    private const ulong Eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private readonly RhythmRealizationParameters _savedParameters;

    public CadenceApproachSlowingTests() => _savedParameters = PseudoMetricRhythmAllocator.Parameters;
    public void Dispose() => PseudoMetricRhythmAllocator.Parameters = _savedParameters;

    private static ulong[] In32nds(params int[] values) => values.Select(v => (ulong)v * T32).ToArray();
    private static int[] As32nds(ulong[] values) => values.Select(v => (int)(v / T32)).ToArray();

    private static ChantNoteFlags[] CadenceLast(int count, ChantNoteFlags cadence = ChantNoteFlags.CadenceFinal)
    {
        var flags = Enumerable.Repeat(ChantNoteFlags.StartOfNeume, count).ToArray();
        flags[^1] |= cadence;
        return flags;
    }

    [Fact]
    public void TheReportedCadence_SlowsAllTheWayIn()
    {
        // Seed 6667, bar 8, Free Metric: the Termination F E D C D at 8, 8, 6, 9, 18
        // thirty-seconds, the D shorter than the E before it. The D is raised to the E's 8.
        var d = In32nds(8, 8, 6, 9, 18);
        CadenceApproachSlowing.Apply(d, CadenceLast(5), T32);
        Assert.Equal(new[] { 8, 8, 8, 9, 18 }, As32nds(d));
    }

    [Fact]
    public void OnlyShorterNotesChange_AndOnlyByLengthening()
    {
        var before = In32nds(4, 8, 6, 9, 6, 8, 12);
        var d = (ulong[])before.Clone();
        CadenceApproachSlowing.Apply(d, CadenceLast(7), T32);
        Assert.Equal(new[] { 4, 8, 8, 9, 9, 9, 12 }, As32nds(d));
        for (int i = 0; i < d.Length; i++)
            Assert.True(d[i] >= before[i]);
    }

    [Fact]
    public void ALineThatAlreadyRises_IsLeftAsDrawn()
    {
        var d = In32nds(4, 5, 5, 9, 12);
        CadenceApproachSlowing.Apply(d, CadenceLast(5), T32);
        Assert.Equal(new[] { 4, 5, 5, 9, 12 }, As32nds(d));
    }

    [Fact]
    public void ACadenceNoteShorterThanTheNoteBefore_TakesItsLength()
    {
        var d = In32nds(4, 4, 16, 12);
        CadenceApproachSlowing.Apply(d, CadenceLast(4, ChantNoteFlags.CadenceConfinal), Eighth);
        Assert.Equal(new[] { 4, 4, 16, 16 }, As32nds(d));
    }

    [Fact]
    public void OnlyTheEightNotesBeforeTheCadence_AreHeld()
    {
        // Twelve notes: the first three lie outside the approach and keep their lengths.
        var d = In32nds(16, 4, 8, 8, 4, 8, 4, 8, 4, 8, 4, 12);
        CadenceApproachSlowing.Apply(d, CadenceLast(12), T32);
        Assert.Equal(new[] { 16, 4, 8 }, As32nds(d).Take(3));
        Assert.Equal(new[] { 8, 8, 8, 8, 8, 8, 8, 8, 12 }, As32nds(d).Skip(3));
    }

    [Fact]
    public void TheRepeatsAfterARepeatedCadenceNote_AreNotTouched()
    {
        // A doubled final: the cadence flag stays on its first sounding; the tail after it
        // keeps its own length.
        var withTail = CadenceLast(4).Append(ChantNoteFlags.StartOfNeume).ToArray();
        var d = In32nds(8, 4, 6, 12, 10);
        CadenceApproachSlowing.Apply(d, withTail, T32);
        Assert.Equal(new[] { 8, 8, 8, 12, 10 }, As32nds(d));
    }

    [Fact]
    public void ALengthenedLastRepeat_KeepsItsLength_AndTheApproachBeginsAfterIt()
    {
        // A tristropha (three soundings, the last lengthened by D278) four notes before the
        // cadence: it keeps its length; the notes after it rise into the cadence.
        var flags = CadenceLast(7);
        var stops = new[] { false, false, true, false, false, false, false };
        var d = In32nds(4, 4, 8, 6, 4, 6, 12);
        CadenceApproachSlowing.Apply(d, flags, T32, stops);
        Assert.Equal(new[] { 4, 4, 8, 6, 6, 6, 12 }, As32nds(d));
    }

    [Fact]
    public void AWordWithNoCadence_IsUnchanged()
    {
        var d = In32nds(8, 4, 8, 4);
        CadenceApproachSlowing.Apply(d, Enumerable.Repeat(ChantNoteFlags.StartOfNeume, 4).ToArray(), T32);
        Assert.Equal(new[] { 8, 4, 8, 4 }, As32nds(d));
    }

    [Fact]
    public void TheApproach_StopsAtAnEarlierCadenceNote()
    {
        var flags = Enumerable.Repeat(ChantNoteFlags.StartOfNeume, 6).ToArray();
        flags[2] |= ChantNoteFlags.CadenceInternal;
        flags[5] |= ChantNoteFlags.CadenceFinal;
        var d = In32nds(8, 4, 8, 12, 4, 12);
        CadenceApproachSlowing.Apply(d, flags, T32);
        Assert.Equal(new[] { 8, 8, 8, 12, 12, 12 }, As32nds(d));
    }

    // ── D434 first amendment: the thesis broadening and the approach across words ──

    [Fact]
    public void FullThesis_BroadensTheWholeApproach_TheCadenceToTwiceTheFirstNote()
    {
        var d = In32nds(4, 4, 8, 8, 12);
        CadenceApproachSlowing.Apply(d, CadenceLast(5), T32, thesis: 1.0);
        // D443 seventh amendment: the cadence note doubles (Ritardando Depth ×2).
        Assert.Equal(new[] { 5, 7, 13, 14, 24 }, As32nds(d));
    }

    [Fact]
    public void HalfThesis_BroadensLess_AndOverFewerNotes()
    {
        var d = In32nds(4, 4, 8, 8, 12);
        CadenceApproachSlowing.Apply(d, CadenceLast(5), T32, thesis: 0.5);
        Assert.Equal(new[] { 4, 4, 9, 12, 18 }, As32nds(d));
    }

    [Fact]
    public void TheThesisAmount_IsTheWeightTimesTheLeanTowardThesis()
    {
        Assert.Equal(0.0, CadenceApproachSlowing.ThesisFrom(Services.Generators.GregorianChant.Obligation.Dial.Neutral));
        Assert.Equal(1.0, CadenceApproachSlowing.ThesisFrom(new(1.0, -1.0)));
        Assert.Equal(0.25, CadenceApproachSlowing.ThesisFrom(new(0.5, -0.5)), 12);
        Assert.Equal(0.0, CadenceApproachSlowing.ThesisFrom(new(1.0, 1.0)));
    }

    private static ChantMelodyGenerator.WordSchematic Word(MelodicSegmentKind kind)
        => new(kind, kind.ToString(), new ChantSchematic { Degrees = [0], Mode = 1, FinalisMidi = 62 });

    private static SchematicProcessorOutput Output(int[] lengths32, ChantNoteFlags[] flags)
        => new()
        {
            Entries = [.. lengths32.Select(v => new TimedPitchEntry(62, 0, (ulong)v * T32, 0.5, 0))],
            NoteFlags = [.. flags],
        };

    [Fact]
    public void TheApproach_NoLongerReachesBackAcrossTheWordJoin()
    {
        // A recitation word at 7s, then a cadence word starting shorter (6). D443 eighth
        // amendment: the approach begins at the cadence word's first note, so nothing is raised
        // across the join (it was raised to 7 before); the cadence word's own line rises.
        var unit = new ChantMelodyGenerator.ChantUnitResult(ChantLevelKind.Antiphon, "u", 1,
            [Word(MelodicSegmentKind.Tenor), Word(MelodicSegmentKind.Termination)], null, [0]);
        var outputs = new[]
        {
            Output([7, 7, 7, 7], Enumerable.Repeat(ChantNoteFlags.StartOfNeume, 4).ToArray()),
            Output([6, 8, 8, 9, 18], CadenceLast(5)),
        };
        var planned = PhraseCadenceApproach.Plan(unit, w => outputs[w], T32);
        Assert.Null(planned[0]);
        Assert.Null(planned[1]);
    }

    [Fact]
    public void AHoleBeforeTheCadenceWord_StopsTheApproach()
    {
        var unit = new ChantMelodyGenerator.ChantUnitResult(ChantLevelKind.Antiphon, "u", 1,
            [Word(MelodicSegmentKind.Tenor),
             ChantMelodyGenerator.WordSchematic.Rest("hole", Eighth, 1, 62, null),
             Word(MelodicSegmentKind.Termination)], null, [0]);
        var outputs = new SchematicProcessorOutput?[]
        {
            Output([9, 9, 9], Enumerable.Repeat(ChantNoteFlags.StartOfNeume, 3).ToArray()),
            null,
            Output([8, 8, 9, 18], CadenceLast(4)),
        };
        var planned = PhraseCadenceApproach.Plan(unit, w => outputs[w], T32);
        Assert.Null(planned[0]);
        Assert.Null(planned[2]);
    }

    [Fact]
    public void ThePhrasesThesis_ComesFromItsRhythmicDial_AndLengthensThePiece()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 1.0,
        };
        static ChantSuiteNode Dialled(double weight, double bias)
        {
            var s = Suite();
            s.ArsisThesisDials = s.ArsisThesisDials.With(
                Services.Generators.GregorianChant.Obligation.ObligationDimension.Rhythmic, new(weight, bias));
            return s;
        }

        var neutral = ChantMelodyGenerator.GenerateMelodies(Dialled(0, 0), rng: new Random(7));
        var thesis = ChantMelodyGenerator.GenerateMelodies(Dialled(1, -1), rng: new Random(7));
        Assert.All(neutral[0].PhraseThesis!, t => Assert.Equal(0.0, t));
        Assert.All(thesis[0].PhraseThesis!, t => Assert.Equal(1.0, t));

        var a = ChantMelodyGenerator.ProcessAndEmitAll(neutral, RhythmApproach.PseudoMetric, "n");
        var b = ChantMelodyGenerator.ProcessAndEmitAll(thesis, RhythmApproach.PseudoMetric, "t");
        Assert.True(b[0].TotalChronons > a[0].TotalChronons,
            $"thesis {b[0].TotalChronons} not longer than neutral {a[0].TotalChronons}");
        Assert.Equal(
            a[0].Events.OfType<ZyNote>().Select(n => n.MidiNoteNum).Distinct().Count(),
            b[0].Events.OfType<ZyNote>().Select(n => n.MidiNoteNum).Distinct().Count());
    }

    private static ChantSuiteNode Suite()
    {
        var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile, NodeSeed = 2026 };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        var first = new PhraseNode(PhraseComponentKind.Intonation);
        foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Body, MelodicSegmentKind.Tenor, MelodicSegmentKind.Mediatio })
            first.Children.Add(new WordNode(k));
        var second = new PhraseNode(PhraseComponentKind.Intonation);
        foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor, MelodicSegmentKind.Cauda, MelodicSegmentKind.Termination })
            second.Children.Add(new WordNode(k));
        unit.Children.Add(first);
        unit.Children.Add(second);
        root.Children.Add(unit);
        return root;
    }

    [Theory]
    [InlineData(RhythmApproach.PseudoMetric, 1.0)]   // Free Metric
    [InlineData(RhythmApproach.PseudoMetric, 0.0)]   // Pseudo-metric
    [InlineData(RhythmApproach.Solesmes, 1.0)]
    [InlineData(RhythmApproach.Semiological, 1.0)]
    public void InTheCadenceWordOfEveryPhrase_NoNoteIsShorterOnTheWayIn(RhythmApproach approach, double gradient)
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = gradient,
        };
        ulong grid = CadenceApproachSlowing.GridFor(approach, PseudoMetricRhythmAllocator.Parameters);
        int phrasesChecked = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            var unit = ChantMelodyGenerator.GenerateMelodies(Suite(), rng: new Random(seed))[0];
            SchematicProcessorOutput? Realize(int w, ulong[]? given = null)
            {
                if (unit.Words[w].IsRest) return null;
                var proc = new SchematicProcessor { RhythmApproach = approach, DurationOverride = given };
                proc.Process(unit.Words[w].Schematic);
                return proc.Output;
            }
            var planned = PhraseCadenceApproach.Plan(unit, w => Realize(w), grid);

            var starts = unit.PhraseStartIndices!;
            for (int p = 0; p < starts.Count; p++)
            {
                int last = p + 1 < starts.Count ? starts[p + 1] - 1 : unit.Words.Count - 1;
                var durations = new List<ulong>();
                var flags = new List<ChantNoteFlags>();
                var stops = new List<bool>();
                for (int w = starts[p]; w <= last; w++)
                {
                    var o = Realize(w, planned[w]);
                    if (o is null) continue;
                    durations.AddRange(o.Entries.Select(e => e.ChrononDuration));
                    flags.AddRange(o.NoteFlags.Length == o.Entries.Length
                        ? o.NoteFlags : Enumerable.Repeat(ChantNoteFlags.None, o.Entries.Length));
                    stops.AddRange(o.ApproachStartsAfter.Length == o.Entries.Length
                        ? o.ApproachStartsAfter : Enumerable.Repeat(false, o.Entries.Length));
                    // D443 eighth amendment: the approach begins at the cadence word's first note (a
                    // word's last note ends any approach), and an Initium's inner mark is none.
                    stops[^1] = true;
                    if (unit.Words[w].Segment == MelodicSegmentKind.Initium && w < last)
                        for (int i = flags.Count - o.Entries.Length; i < flags.Count; i++)
                            flags[i] &= ~CadenceApproachSlowing.CadenceMarks;
                }
                phrasesChecked++;
                Assert.False(CadenceApproachSlowing.HasShorterApproachNote(durations, flags, stops),
                    $"seed {seed} phrase {p}: {string.Join(" ", durations.Select(x => x / T32))}");
            }
        }
        Assert.True(phrasesChecked >= 40, $"only {phrasesChecked} phrases checked");
    }

    [Theory]
    [InlineData(RhythmApproach.PseudoMetric, 1.0, 1.0)]   // Free Metric
    [InlineData(RhythmApproach.PseudoMetric, 1.0, 0.15)]  // Free Metric, the blend his 6667 used
    [InlineData(RhythmApproach.PseudoMetric, 0.0, 1.0)]   // Pseudo-metric
    [InlineData(RhythmApproach.Solesmes, 1.0, 1.0)]
    [InlineData(RhythmApproach.Semiological, 1.0, 1.0)]
    public void InEveryRhythm_NoCadenceWordHasAShorterNoteOnTheWayIn(RhythmApproach approach, double gradient, double blend)
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true,
            EnableMeteredGradient = true,
            GradientRealization = gradient,
            ParameterizationBlend = blend,
        };

        int checkedWords = 0;
        for (int seed = 1; seed <= 25; seed++)
        {
            var units = ChantMelodyGenerator.GenerateMelodies(Suite(), rng: new Random(seed));
            foreach (var word in units.SelectMany(u => u.Words))
            {
                if (word.IsRest || !word.Schematic.IsValid || word.Schematic.NoteFlags.IsDefaultOrEmpty)
                    continue;
                var proc = new SchematicProcessor { RhythmApproach = approach };
                proc.Process(word.Schematic);
                var durations = proc.Output!.Entries.Where(e => !e.IsRest).Select(e => e.ChrononDuration).ToArray();

                IReadOnlyList<ChantNoteFlags> flags = word.Schematic.NoteFlags;
                bool[]? stops = null;
                if (RepercussionExpansion.HasExpansion(word.Schematic.RepercussionCounts))
                {
                    var (sIdx, subIdx) = RepercussionExpansion.BuildIndexMaps(
                        word.Schematic.RepercussionCounts, word.Schematic.Degrees.Length);
                    flags = RepercussionExpansion.ExpandFlags(word.Schematic.NoteFlags, sIdx, subIdx);
                    var rep = RepercussionArticulationParameters.Current;
                    stops = RepercussionExpansion.ExtendedSoundings(sIdx, subIdx,
                        rep.FinalSoundingExtensionChronons, rep.FinalSoundingExtensionMinimumCount);
                }
                if (flags.Count != durations.Length)
                    continue; // closure-policy bridge notes: the flags no longer line up here
                checkedWords++;
                Assert.False(CadenceApproachSlowing.HasShorterApproachNote(durations, flags, stops),
                    $"seed {seed} {word.Segment}: {string.Join(" ", durations.Select(x => x / T32))}");
            }
        }
        Assert.True(checkedWords > 100, $"only {checkedWords} words checked");
    }
}

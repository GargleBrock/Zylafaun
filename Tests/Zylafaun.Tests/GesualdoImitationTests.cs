using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C204 nineteenth amendment (2026-12-29), his "raise the imitation entries to Gesualdo's own
/// figures first": the three values by which more voices take up a soggetto in his style. The planner
/// of the points alone on four sections of eight bars, and the search on two statements; how much
/// imitation the pieces then have is measured, not tested.
/// </summary>
public class GesualdoImitationTests
{
    private readonly ITestOutputHelper _output;
    public GesualdoImitationTests(ITestOutputHelper output) => _output = output;

    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly int[] WhiteKeys = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly long[] Seeds = Enumerable.Range(1, 60).Select(s => (long)s).ToArray();
    private static readonly ImitationProfile His = GesualdoProfiles.Imitation;

    private static ModeContext DDorian() => new(Finalis: 62, PitchClasses: ImmutableArray.Create(WhiteKeys), AllowFicta: true);

    private static FreeVoiceSlotSpec Slot(string name, bool above, int stack, int lowest, int highest) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(lowest, highest),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static readonly int[] Line =
    {
        62, 65, 64, 62, 60, 62, 64, 62,
        69, 67, 65, 64, 62, 64, 65, 64,
        67, 69, 71, 72, 71, 69, 67, 65,
        62, 64, 65, 67, 65, 64, 64, 62,
    };
    private const int SectionBars = 8, SoggettoTones = 5;

    private static IReadOnlyList<ImitationPlanEntry> Plan(ImitationProfile style, long seed) =>
        ImitationPlanner.Plan(Line.Select((pitch, i) => new VoiceEvent(i * W, W, pitch)).ToList(),
            Enumerable.Range(0, Line.Length / SectionBars)
                .Select(s => ((ulong)(s * SectionBars * W), (ulong)((s + 1) * SectionBars * W))).ToList(),
            new[]
            {
                Slot("Voice 1", true, 2, 62, 79), Slot("Voice 2", true, 1, 55, 72),
                Slot("Voice 3", false, 1, 50, 67), Slot("Voice 4", false, 2, 43, 60),
            },
            DDorian(), ImitationPlannerOptions.PracticeDefault with { EntryRestsOfWholeBars = true, SoggettoToneCount = SoggettoTones },
            seed, cantusSounds: false, cadencePlans: null, style: style, statementsRunPastTheCadence: true);

    /// <summary>The notes a statement plans: start and length in crotchets from the piece's start.</summary>
    private static List<(int Start, int Length, int Pitch)> Notes(ImitationEntry entry)
    {
        var shapes = entry.Shapes.ToDictionary(s => s.GivenIndex, s => (GivenNoteRhythm?)s.Shape);
        return entry.Pins.OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal).Select(pin =>
        {
            var time = ImitationPlanner.TimeOf(pin, g => shapes.GetValueOrDefault(g) ?? GivenNoteRhythm.SingleNote, g => (g * W, W))!.Value;
            return ((int)(time.Start * 4 / W), (int)((time.End - time.Start) * 4 / W), pin.Pitch);
        }).ToList();
    }

    private static List<ImitationEntry> Whole(ImitationPlanEntry point) => point.Entries.Where(e => e.Pins.Count == SoggettoTones).ToList();

    private static string AsText(IEnumerable<ImitationPlanEntry> plans) => string.Join("\n", plans.SelectMany(p => p.Entries.Select(e =>
        $"{p.Phrase} {e.Slot}: " + string.Join(" ", Notes(e)))));

    /// <summary>Every answer a semibreve after the voice before it, and all four voices wanted: with one
    /// rhythm and one interval that is seldom to be had.</summary>
    private static readonly ImitationProfile OneDistanceFourVoices = His with
    {
        EntryLagWeights = new[] { 1, 0, 0, 0, 0, 0 }, EntryHalfLagWeights = new int[6],
        VoicesStatingWeights = His.VoicesStatingWeights with { FourVoices = new[] { 0, 0, 1 } },
    };

    [Fact]
    public void ASoggettoTriedInManyDesigns_IsTakenUpByMoreVoices()
    {
        double PerPoint(int tried, out int alone)
        {
            var points = Seeds.SelectMany(seed => Plan(OneDistanceFourVoices with { SoggettoDesignsTried = tried }, seed)).Where(p => p.Phrase > 0).ToList();
            alone = points.Count(p => Whole(p).Count < 2);
            return points.Average(p => (double)Whole(p).Count);
        }
        double one = PerPoint(1, out int aloneWithOne), forty = PerPoint(40, out int aloneWithForty);
        _output.WriteLine($"voices to a point: {one:0.00} with one design, {forty:0.00} with forty; points of fewer than two: {aloneWithOne} and {aloneWithForty} of {3 * Seeds.Length}");
        Assert.True(forty > one + 0.3 && 2 * aloneWithForty < aloneWithOne);
    }

    [Fact]
    public void WithManyDesigns_TheStatementsOfAPlanStillAgree_AndTheSameSeedGivesTheSamePlan()
    {
        int together = 0;
        foreach (long seed in Seeds)
        {
            var plan = Plan(His, seed);
            Assert.Equal(AsText(plan), AsText(Plan(His, seed)));
            var stated = plan.SelectMany(p => p.Entries).Select(e => (e.Slot, Notes: Notes(e))).ToList();
            for (int a = 0; a < stated.Count; a++)
                for (int b = a + 1; b < stated.Count; b++)
                    foreach (var one in stated[a].Notes)
                        foreach (var other in stated[b].Notes)
                        {
                            if (one.Start >= other.Start + other.Length || other.Start >= one.Start + one.Length) continue;
                            Assert.NotEqual(stated[a].Slot, stated[b].Slot);
                            Assert.True(Math.Abs(one.Pitch - other.Pitch) % 12 is 0 or 3 or 4 or 7 or 8 or 9,
                                $"seed {seed}: {one.Pitch} against {other.Pitch} at crotchet {Math.Max(one.Start, other.Start)}");
                            together++;
                        }
        }
        _output.WriteLine($"{together} pairs of notes sounding together");
        Assert.True(together > 100);
    }

    [Fact]
    public void ADistanceDrawnForEachAnswer_IsKept_AndChangesInsideAPoint()
    {
        List<List<int>> Apart(bool forEach, int[] whole) => Seeds.SelectMany(seed => Plan(His with
            {
                EntryDistanceDrawnForEachAnswer = forEach, EntryLagWeights = whole, EntryHalfLagWeights = new int[6], AnswerFirstNoteChangedShare = 0,
                VoicesStatingWeights = His.VoicesStatingWeights with { FourVoices = new[] { 0, 0, 1 } },
            }, seed)).Where(p => p.Phrase > 0).Select(Whole).Where(e => e.Count > 1)
            .Select(e => e.Zip(e.Skip(1)).Select(x => Notes(x.Second)[0].Start - Notes(x.First)[0].Start).ToList()).ToList();
        int[] oneSemibreve = { 1, 0, 0, 0, 0, 0 }, any = { 1, 1, 1, 1, 0, 0 };
        // Only one distance has a weight: every answer stands at it. Drawn once with the soggetto, an
        // answer that cannot stand there is moved.
        var kept = Apart(true, oneSemibreve).SelectMany(d => d).ToList();
        var moved = Apart(false, oneSemibreve).SelectMany(d => d).ToList();
        Assert.True(kept.Count > 20);
        Assert.All(kept, d => Assert.Equal(4, d));
        Assert.Contains(moved, d => d != 4);
        var points = Apart(true, any).Where(d => d.Count > 1).ToList();
        int changing = points.Count(d => d.Distinct().Count() > 1);
        _output.WriteLine($"{changing} of {points.Count} points have answers at more than one distance");
        Assert.True(points.Count > 20 && changing > points.Count / 3);
        Assert.All(points.SelectMany(d => d), d => Assert.True(d is 4 or 8 or 12 or 16));
    }

    /// <summary>One voice below the given line states C E D F D, then the same soggetto on D, a second from C,
    /// where it is planned. On G, a fifth from C, it can be sung without a clash too.</summary>
    [Fact]
    public void AStatementThatIsMoved_StandsAtAnotherInterval_WhereTheStylesShareAllowsIt()
    {
        int[] given = { 62, 64, 62, 59, 60, 62, 64, 60, 62, 64, 62 };
        var line = given.Select((pitch, i) => new VoiceEvent(i * W, W, pitch)).ToList();
        ImitationEntry Statement(int bar, int[] notes, params int[][] others) => new(0, PreStatement: false, BreathTones: Array.Empty<BreathTone>(),
            EntryGivenIndex: bar,
            Shapes: Enumerable.Range(bar, 3).Select(b => new PlannedShape(b, GivenNoteRhythm.TwoNotes)).ToArray(),
            Pins: notes.Select((pitch, i) => new PlannedPitch(bar + i / 2, i % 2, pitch)).ToArray(), RestMinims: 2, OtherPitches: others);
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 0, FirstGivenIndex: 0, Entries: new[]
            {
                Statement(1, new[] { 48, 52, 50, 53, 50 }, new[] { 55, 59, 57, 60, 57 }),
                Statement(5, new[] { 50, 53, 52, 55, 52 }, new[] { 43, 47, 45, 48, 45 }),
            }),
        };
        int OnD(double share)
        {
            int onD = 0;
            for (long seed = 1; seed <= 24; seed++)
            {
                var outcome = new JointVoiceSearchEngine(new SonorityPolicy(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2)).Solve(
                    new JointVoiceSearchRequest(new List<FixedVoiceSpec> { new("Cantus", line, JudgePairwise: true) },
                        new List<FreeVoiceSlotSpec> { Slot("Below", false, 1, 43, 60) },
                        new List<(ulong, ulong)> { (0UL, (ulong)(given.Length * W)) }, DDorian(), RuleWeights.None, Seed: seed,
                        ImitationPlans: plans, SoggettoNotesKeptClear: true, StatementsAtOtherIntervalsShare: share));
                if (outcome is not JointVoiceSearchSuccess success) continue;
                var below = success.Voices.Single().Events;
                if (new[] { 50, 53, 52, 55, 52 }.Select((pitch, i) => (Pitch: pitch, Start: 5 * W + i * W / 2))
                    .All(n => below.Any(e => e.StartChronons == n.Start && e.Pitch == n.Pitch))) onD++;
            }
            return onD;
        }
        int never = OnD(0), always = OnD(1);
        _output.WriteLine($"the answer stands a second away in {never} of 24 searches at a share of 0, in {always} at a share of 1");
        Assert.True(always >= 18 && never < always / 2);
    }

    [Fact]
    public void TheThreeValues_AreHisAlone()
    {
        Assert.Equal((0.54, true, 40), (His.StatementsAtOtherIntervalsShare, His.EntryDistanceDrawnForEachAnswer, His.SoggettoDesignsTried));
        foreach (var other in new[] { PalestrinaCorpusProfiles.Imitation, LassusProfiles.Imitation, new ImitationProfile() })
            Assert.Equal((0.15, false, 1), (other.StatementsAtOtherIntervalsShare, other.EntryDistanceDrawnForEachAnswer, other.SoggettoDesignsTried));
    }
}

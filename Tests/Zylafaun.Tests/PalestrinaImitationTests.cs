using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C203 first amendment (2026-12-25): his phrases begin in imitation as often as Palestrina's
/// (66.2 of 100 in four voices). A statement is planned with the other notes it may begin on, and with
/// a rest before it, so that it begins a phrase; the planner's parts of it here on four sections of
/// eight bars, then whole pieces.
/// </summary>
public class PalestrinaImitationTests
{
    private readonly ITestOutputHelper _output;
    public PalestrinaImitationTests(ITestOutputHelper output) => _output = output;

    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly int[] WhiteKeys = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly long[] Seeds = Enumerable.Range(1, 60).Select(s => (long)s).ToArray();
    private static readonly ImitationProfile Shipped = PalestrinaCorpusProfiles.Imitation;

    private static FreeVoiceSlotSpec Slot(string name, bool above, int stack, int lowest, int highest) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(lowest, highest),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static readonly FreeVoiceSlotSpec[] Voices =
    {
        Slot("Voice 1", true, 2, 62, 79), Slot("Voice 2", true, 1, 55, 72),
        Slot("Voice 3", false, 1, 50, 67), Slot("Voice 4", false, 2, 43, 60),
    };

    private static readonly int[] Line =
    {
        62, 65, 64, 62, 60, 62, 64, 62,
        69, 67, 65, 64, 62, 64, 65, 64,
        67, 69, 71, 72, 71, 69, 67, 65,
        62, 64, 65, 67, 65, 64, 64, 62,
    };
    private const int SectionBars = 8;

    private static List<VoiceEvent> Bars(int[]? line = null) => (line ?? Line).Select((pitch, i) => new VoiceEvent(i * W, W, pitch)).ToList();
    private static List<(ulong, ulong)> Sections() => Enumerable.Range(0, Line.Length / SectionBars)
        .Select(s => ((ulong)(s * SectionBars * W), (ulong)((s + 1) * SectionBars * W))).ToList();

    private static IReadOnlyList<ImitationPlanEntry> Plan(ImitationProfile style, long seed, bool melodySounds = false, int[]? line = null) =>
        ImitationPlanner.Plan(Bars(line), Sections(), Voices,
            new ModeContext(Finalis: 62, PitchClasses: ImmutableArray.Create(WhiteKeys), AllowFicta: true),
            ImitationPlannerOptions.PracticeDefault with { EntryRestsOfWholeBars = true },
            seed, cantusSounds: melodySounds, cadencePlans: null, style: style, statementsRunPastTheCadence: false);

    private static int Degree(int pitch) => 7 * (pitch / 12) + Array.IndexOf(WhiteKeys, pitch % 12);
    private static string Steps(IEnumerable<int> pitches)
    {
        var degrees = pitches.Select(Degree).ToList();
        return string.Join(" ", degrees.Skip(1).Select((d, i) => d - degrees[i]));
    }

    // ── The other notes a statement may begin on ─────────────────────────────

    [Fact]
    public void AStatementsOtherPitches_KeepItsSteps_AndLieInTheVoicesRange()
    {
        int statements = 0, withOthers = 0;
        foreach (var entry in Seeds.SelectMany(seed => Plan(Shipped, seed)).SelectMany(p => p.Entries).Where(e => e.Pins.Count >= 2))
        {
            statements++;
            if (entry.OtherPitches is not { Count: > 0 } others) continue;
            withOthers++;
            var planned = entry.Pins.Select(pin => pin.Pitch).ToArray();
            var window = Voices[entry.Slot].Window;
            Assert.DoesNotContain(others, other => other[0] == planned[0]);
            Assert.Equal(others.Count, others.Select(other => other[0]).Distinct().Count());
            foreach (var other in others)
            {
                Assert.Equal(Steps(planned), Steps(other));
                Assert.All(other, pitch => Assert.InRange(pitch, window.Lowest, window.Highest));
            }
        }
        _output.WriteLine($"{withOthers} of {statements} statements may begin on another note");
        Assert.True(withOthers > statements / 2, $"{withOthers} of {statements}");
    }

    [Fact]
    public void WithTheValueOff_OrAroundAMelodyThatSounds_AStatementHasNoOtherPitches()
    {
        foreach (long seed in Seeds.Take(20))
        {
            Assert.All(Plan(Shipped with { StatementsMovedToAnotherPitch = false }, seed).SelectMany(p => p.Entries), e => Assert.Null(e.OtherPitches));
            Assert.All(Plan(Shipped, seed, melodySounds: true).SelectMany(p => p.Entries), e => Assert.Null(e.OtherPitches));
        }
    }

    private static ImitationEntry Statement(int slot, int bar, int[] pitches, bool atMiddle = true) => new(slot, false, Array.Empty<BreathTone>(), bar,
        new[] { new PlannedShape(bar, atMiddle ? GivenNoteRhythm.RestThenNote : GivenNoteRhythm.TwoNotes), new PlannedShape(bar + 1, GivenNoteRhythm.TwoNotes) },
        atMiddle
            ? new[] { new PlannedPitch(bar, 0, pitches[0]), new PlannedPitch(bar + 1, 0, pitches[1]), new PlannedPitch(bar + 1, 1, pitches[2]) }
            : new[] { new PlannedPitch(bar, 0, pitches[0]), new PlannedPitch(bar, 1, pitches[1]), new PlannedPitch(bar + 1, 0, pitches[2]) },
        RestMinims: atMiddle ? 1 : 0, EntryAtBarMiddle: atMiddle);

    [Fact]
    public void TheOtherPitches_AreThoseTheAnswerMayStandAt_BeforeTheRest()
    {
        // D E F in the voice from D to G, answering a statement that began on D: the octave, the fifth
        // and the fourth from it, each nearest first, and the tones at other intervals last.
        var others = ImitationPlanner.OtherPitchesOf(Statement(0, 4, new[] { 62, 64, 65 }), new Ambitus(62, 79), WhiteKeys,
            answered: 62, new[] { 0, 7, 5 })!;
        Assert.Equal(new[] { 74, 69, 67 }, others.Take(3).Select(p => p[0]));
        Assert.Equal(new[] { 69, 71, 72 }, others[1]);
        Assert.DoesNotContain(others, p => p[2] > 79);
        // A note outside the scale: the statement stands as it was planned.
        Assert.Null(ImitationPlanner.OtherPitchesOf(Statement(0, 4, new[] { 62, 61, 62 }), new Ambitus(62, 79), WhiteKeys, 62, new[] { 0, 7, 5 }));
    }

    [Theory]
    [InlineData(new[] { 60, 64, 67, 65 }, true)]     // two thirds up
    [InlineData(new[] { 67, 62, 59, 60 }, true)]     // a fourth and a third down
    [InlineData(new[] { 60, 64, 60, 62 }, false)]    // up and back
    [InlineData(new[] { 60, 67, 65, 62 }, false)]    // a leap, then a step
    [InlineData(new[] { 60, 62 }, false)]
    public void TwoLeapsOneWay_AreFound(int[] pitches, bool expected) =>
        Assert.Equal(expected, ImitationPlanner.LeapsTwiceOneWay(pitches));

    /// <summary>The first section begins D F A, the third G E C: the first takes the second's soggetto,
    /// the third too.</summary>
    [Fact]
    public void ASectionWhoseFirstNotesLeapTwiceOneWay_TakesAnotherSectionsSoggetto_TheFirstSectionToo()
    {
        int[] line = Line.ToArray();
        new[] { 62, 65, 69, 67, 65 }.CopyTo(line, 0);
        new[] { 67, 64, 60, 62, 64 }.CopyTo(line, 2 * SectionBars);
        int Leaping(ImitationProfile style, int section) => Seeds.SelectMany(seed => Plan(style, seed, line: line))
            .Where(p => p.Phrase == section).SelectMany(p => p.Entries)
            .Count(e => ImitationPlanner.LeapsTwiceOneWay(e.Pins.Select(pin => pin.Pitch).ToArray()));
        var without = Shipped with { StatementsMovedToAnotherPitch = false };
        foreach (int section in new[] { 0, 2 })
        {
            Assert.Equal(0, Leaping(Shipped, section));
            Assert.True(Leaping(without, section) > 0, $"section {section}: no such statement without the rule");
        }
        Assert.Contains(Seeds.SelectMany(seed => Plan(Shipped, seed, line: line)), p => p.Phrase == 0 && p.Entries.Any(e => e.Pins.Count >= 4));
    }

    // ── The rest before a statement ──────────────────────────────────────────

    private static bool RestsBefore(ImitationEntry entry) => entry.RestMinims > 0;

    [Fact]
    public void AStatementIsGivenARestBeforeIt_AtTheStylesShare()
    {
        (int Rested, int All) Count(double share)
        {
            var later = Seeds.SelectMany(seed => Plan(Shipped with { StatementsAfterARestShare = share }, seed))
                .Where(p => p.FirstGivenIndex > 0).SelectMany(p => p.Entries).Where(e => e.Pins.Count > 0).ToList();
            return (later.Count(RestsBefore), later.Count);
        }
        var none = Count(0);
        var half = Count(0.5);
        var all = Count(1);
        _output.WriteLine($"rested before: {none} at 0, {half} at 0.5, {all} at 1");
        double Of((int Rested, int All) c) => (double)c.Rested / c.All;
        Assert.True(Of(none) < Of(half) && Of(half) < Of(all), $"{none} {half} {all}");
        Assert.True(Of(all) > 0.8, $"{all}");
    }

    [Fact]
    public void ARestThatReachesBeforeThePoint_EndsAtTheStatement_AndLeavesTwoVoicesSinging()
    {
        int reaching = 0;
        foreach (long seed in Seeds)
        {
            var plans = Plan(Shipped, seed);
            var resting = new Dictionary<int, int>();
            foreach (var point in plans)
                foreach (var entry in point.Entries.Where(e => e.RestReachesBeforeThePoint))
                {
                    reaching++;
                    int from = entry.RestFromGivenIndex(point.FirstGivenIndex);
                    Assert.InRange(from, 0, entry.EntryGivenIndex);
                    // Its minims: the whole bars, and the half bar that makes the number odd.
                    int half = entry.HalfRestGivenIndex(point.FirstGivenIndex);
                    Assert.Equal(entry.RestMinims, 2 * (entry.EntryGivenIndex - from) + (entry.EntryAtBarMiddle || half >= 0 ? 1 : 0));
                    // No statement of the voice stands in the bars it rests through.
                    var stated = plans.SelectMany(p => p.Entries).Where(e => e.Slot == entry.Slot && e.EntryGivenIndex < entry.EntryGivenIndex)
                        .SelectMany(e => e.Pins).Select(pin => pin.GivenIndex).ToHashSet();
                    for (int g = from; g < entry.EntryGivenIndex; g++) Assert.DoesNotContain(g, stated);
                }
        }
        Assert.True(reaching > Seeds.Length, $"{reaching}");
    }

    [Fact]
    public void ACadencesVoiceThatOnlyFillsTheChord_LosesItsPartWhereItRests_AndNoOtherVoice()
    {
        CadenceVoicePlan Part(int slot, CadenceRole role) => new(slot, role, CadenceDevice.None,
            new[] { new PlannedShape(6, GivenNoteRhythm.SingleNote), new PlannedShape(7, GivenNoteRhythm.SingleNote) },
            new[] { new PlannedPitch(6, 0, 60), new PlannedPitch(7, 0, 62) });
        var cadence = new CadencePlanEntry(0, CadenceGrade.Full, 62, new[]
        {
            Part(0, CadenceRole.Cantizans), Part(1, CadenceRole.Altizans), Part(2, CadenceRole.Altizans), Part(3, CadenceRole.Basizans),
        });
        ImitationPlanEntry Point(int slot, bool reaches) => new(1, 8, new[]
        {
            Statement(slot, 9, new[] { 62, 64, 65 }) with { RestMinims = 7, RestReachesBeforeThePoint = reaches },
        });
        int[] Left(int slot, bool reaches) => ImitationPlanner.WithoutThePartsOfRestingVoices(new[] { cadence }, new[] { Point(slot, reaches) })
            .Single().Voices.Select(v => v.Slot).ToArray();
        // Voice 1 rests three bars and a half to the middle of bar 9: from bar 6, through the cadence.
        Assert.Equal(new[] { 0, 2, 3 }, Left(1, reaches: true));
        Assert.Equal(new[] { 0, 1, 2, 3 }, Left(1, reaches: false));   // its rest begins with the point
        Assert.Equal(new[] { 0, 1, 2, 3 }, Left(0, reaches: true));    // the rising voice sings its close
        Assert.Equal(new[] { 0, 1, 2, 3 }, Left(3, reaches: true));    // and the lowest
    }

    [Fact]
    public void BeforeASectionWithAStatement_NoVoiceIsRestedAtTheJoin_WhereTheRestsStandBeforeStatements()
    {
        var cadences = CadencePlanner.Plan(Bars(), Sections(), Voices,
            new ModeContext(Finalis: 62, PitchClasses: ImmutableArray.Create(WhiteKeys), AllowFicta: true),
            CadencePlannerOptions.PracticeDefault, seed: 7, cantusSounds: false);
        int restedWithout = 0;
        for (long seed = 1; seed <= 12; seed++)
        {
            var points = Plan(Shipped, seed);
            var stated = points.Where(p => p.Entries.Any(e => e.Pins.Count > 0)).Select(p => p.Phrase).ToHashSet();
            List<SeamPlanEntry> Joins(double share) => SeamPlanner.Plan(Bars(), Sections(), Voices, cadences, points,
                SeamPlannerOptions.PracticeDefault with { RestRate = 1, RestsStandBeforeStatementsShare = share }, seed)
                .Where(join => stated.Contains(join.Boundary + 1)).ToList();
            Assert.All(Joins(1), join => Assert.Empty(join.RestingSlots));
            restedWithout += Joins(0).Count(join => join.RestingSlots.Count > 0);
        }
        Assert.True(restedWithout > 0);
    }

    // ── A statement sung after a cadence, and the record of what was sung ────

    [Fact]
    public void AnotherStatement_IsSungFromTheMiddleOfAGivenBar_InTheVoicesRange()
    {
        var source = Statement(0, 4, new[] { 74, 76, 77 }) with { OtherPitches = new[] { new[] { 69, 71, 72 }, new[] { 67, 69, 71 } } };
        var window = new Ambitus(43, 60);
        var moved = ImitationPlanner.StatementFromTheMiddleOf(11, 3, source, window)!;
        Assert.Equal((3, 11, 1, true, false), (moved.Slot, moved.EntryGivenIndex, moved.RestMinims, moved.EntryAtBarMiddle, moved.RestReachesBeforeThePoint));
        Assert.Equal(new[] { 11, 12 }, moved.Shapes.Select(sh => sh.GivenIndex));
        Assert.Equal(source.Shapes.Select(sh => sh.Shape), moved.Shapes.Select(sh => sh.Shape));
        Assert.Equal(new[] { 11, 12, 12 }, moved.Pins.Select(pin => pin.GivenIndex));
        Assert.All(moved.OtherPitches!.Append(moved.Pins.Select(pin => pin.Pitch).ToArray()), pitches =>
        {
            Assert.Equal("1 1", Steps(pitches));
            Assert.All(pitches, pitch => Assert.InRange(pitch, window.Lowest, window.Highest));
        });
        Assert.Contains((moved.Pins[0].Pitch - 74) % 12, new[] { 0, -5, -7 });
        // A statement that begins with its bar, or one with no other pitches, is not taken over.
        Assert.Null(ImitationPlanner.StatementFromTheMiddleOf(11, 3, Statement(0, 4, new[] { 74, 76, 77 }, atMiddle: false), window));
        Assert.Null(ImitationPlanner.StatementFromTheMiddleOf(11, 3, source with { OtherPitches = null }, window));
        // A range that holds none of them.
        Assert.Null(ImitationPlanner.StatementFromTheMiddleOf(11, 3, source, new Ambitus(63, 65)));
    }

    [Fact]
    public void ThePointsAreRecorded_OnTheNotesTheStatementsWereSungOn()
    {
        var planned = new[] { new ImitationPlanEntry(1, 8, new[] { Statement(0, 8, new[] { 74, 76, 77 }), Statement(2, 9, new[] { 62, 64, 65 }) }) };
        var sung = new[] { new ImitationPlanEntry(1, 8, new[] { Statement(2, 9, new[] { 57, 59, 60 }) }) };
        var recorded = ImitationPlanner.AsSung(planned, sung)!;
        Assert.Equal(new[] { 74, 76, 77 }, recorded[0].Entries[0].Pins.Select(pin => pin.Pitch));
        Assert.Equal(new[] { 57, 59, 60 }, recorded[0].Entries[1].Pins.Select(pin => pin.Pitch));
        Assert.Same(planned, ImitationPlanner.AsSung(planned, null));
    }

    // ── Whole pieces ─────────────────────────────────────────────────────────

    private static readonly long Crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

    /// <summary>A piece in Palestrina's style composed from its own plan, each voice's notes in order.</summary>
    private static List<List<VoiceEvent>> Compose(long seed)
    {
        const string style = StyleSettingsPresets.Palestrina;
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var agent = CounterpointStyleAgentDefinition.CreateNew("Palestrina imitation test agent",
                new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
            with
            {
                RealizationManner = "StyleApproximation",
                DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
                StyleLabel = style,
                StyleYear = 1575,
                UsesStylePresets = true,
                PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
            };
            var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                agent, seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                Commissioner: new GregorianCantusFirmusCommissioner(),
                TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(240), _ => false), CaptureAnnotations: false));
            Assert.True(result.Success, result.Message);
            var voices = result.Piece!.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList();
            if (result.Piece.CantusFirmus.Count > 0) voices.Add(result.Piece.CantusFirmus.OrderBy(e => e.StartChronons).ToList());
            return voices;
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>The phrases of five notes or more, and those of them whose first four intervals another
    /// phrase begun within eight breves has too, each in the same direction and within a semitone: the
    /// count that finds 66.2 of 100 in Palestrina's music in four voices.</summary>
    private static (int InImitation, int All) PhrasesInImitation(List<List<VoiceEvent>> voices)
    {
        var phrases = new List<(long Start, int[] Intervals)>();
        foreach (var line in voices)
            for (int i = 0; i < line.Count;)
            {
                int j = i;
                while (j + 1 < line.Count && line[j + 1].StartChronons == line[j].StartChronons + line[j].LengthChronons) j++;
                if (j - i >= 4) phrases.Add((line[i].StartChronons, Enumerable.Range(i + 1, 4).Select(k => line[k].Pitch - line[k - 1].Pitch).ToArray()));
                i = j + 1;
            }
        bool Alike(int[] a, int[] b) => a.Zip(b).All(x => Math.Sign(x.First) == Math.Sign(x.Second) && Math.Abs(Math.Abs(x.First) - Math.Abs(x.Second)) <= 1);
        int found = Enumerable.Range(0, phrases.Count).Count(i => Enumerable.Range(0, phrases.Count).Any(j => j != i
            && Math.Abs(phrases[i].Start - phrases[j].Start) <= 64 * Crotchet && Alike(phrases[i].Intervals, phrases[j].Intervals)));
        return (found, phrases.Count);
    }

    /// <summary>Eight pieces, and the first of them once more.</summary>
    private static readonly Lazy<List<List<VoiceEvent>>[]> Pieces = new(() =>
    {
        var pieces = new List<List<VoiceEvent>>[9];
        Parallel.For(0, pieces.Length, new ParallelOptions { MaxDegreeOfParallelism = pieces.Length }, i => pieces[i] = Compose(i < 8 ? i + 1 : 1));
        return pieces;
    });

    /// <summary>The share of the time that lies in passages of one common rhythm, and the share of the
    /// moments a voice strikes at which four voices strike: a passage is a breve in which, while three
    /// voices or more sound, something is struck at least three times and three quarters of the
    /// sounding voices strike on average. The count that finds 33.7 and 10 of 100 in Palestrina's 497
    /// movements in four voices.</summary>
    private static (int Common, int Time, int AllFour, int Struck) TogetherIn(List<List<VoiceEvent>> voices)
    {
        long quaver = Crotchet / 2;
        int length = (int)(voices.Max(line => line[^1].StartChronons + line[^1].LengthChronons) / quaver);
        int[] sounding = new int[length], striking = new int[length];
        foreach (var note in voices.SelectMany(line => line))
        {
            int start = (int)(note.StartChronons / quaver);
            if (start < length) striking[start]++;
            for (int g = start; g < Math.Min(length, (note.StartChronons + note.LengthChronons) / quaver); g++) sounding[g]++;
        }
        var common = new bool[length];
        for (int from = 0; from + 16 <= length; from += 2)
        {
            var struck = Enumerable.Range(from, 16).Where(g => sounding[g] >= 3 && striking[g] > 0).ToList();
            if (struck.Count >= 3 && struck.Average(g => (double)striking[g] / sounding[g]) >= 0.75)
                for (int g = from; g < from + 16; g++) common[g] = true;
        }
        var moments = Enumerable.Range(0, length).Where(g => sounding[g] >= 3 && striking[g] > 0).ToList();
        return (common.Count(c => c), length, moments.Count(g => striking[g] >= 4), moments.Count);
    }

    /// <summary>His order of 2026-12-25: "fix the voices moving together in one rhythm too often"
    /// (ruling C205). Ninety-six pieces were measured: 34.7 of 100 of their time in one common rhythm
    /// (51.1 before), and all four voices at 12 of 100 strokes (16). Ruling C206 left it so (48 pieces
    /// in Dorian: 36.1, and 35.0 before it). A few pieces vary more: of single pieces 20 to 59.</summary>
    [Fact]
    public void TheVoicesMoveInOneRhythm_AboutAsOftenAsPalestrinas()
    {
        var counts = Pieces.Value.Take(8).Select(TogetherIn).ToList();
        double common = 100.0 * counts.Sum(c => c.Common) / counts.Sum(c => c.Time), allFour = 100.0 * counts.Sum(c => c.AllFour) / counts.Sum(c => c.Struck);
        _output.WriteLine($"in one rhythm {common:0.0} of 100 ({string.Join(", ", counts.Select(c => $"{100.0 * c.Common / c.Time:0}"))}); all four strike at {allFour:0.0} of 100");
        Assert.InRange(common, 20, 46);
        Assert.InRange(allFour, 7, 15);
    }

    /// <summary>His order of 2026-12-25: "it's extremely important that we match Palestrina's rate of
    /// phrases that open with imitations". Forty-eight pieces in all the modes were measured for the
    /// fitting; here eight, which vary more, and one of them twice.</summary>
    [Fact]
    public void MostPhrasesBeginInImitation_AndTheSameSeedGivesTheSamePiece()
    {
        var pieces = Pieces.Value;
        static string AsText(List<List<VoiceEvent>> piece) => string.Join("\n", piece.Select(line =>
            string.Join(" ", line.Select(e => $"{e.Pitch}@{e.StartChronons}+{e.LengthChronons}"))));
        Assert.Equal(AsText(pieces[0]), AsText(pieces[8]));
        var counts = pieces.Take(8).Select(PhrasesInImitation).ToList();
        int found = counts.Sum(c => c.InImitation), all = counts.Sum(c => c.All);
        _output.WriteLine(string.Join(", ", counts.Select(c => $"{c.InImitation} of {c.All}")) + $"; together {100.0 * found / all:0.0} of 100");
        Assert.InRange(100.0 * found / all, 50, 85);
    }
}

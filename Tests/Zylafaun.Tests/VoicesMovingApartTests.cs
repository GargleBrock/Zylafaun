using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C205 (2026-12-25), the voices moving in one rhythm no more often than Palestrina's: a
/// soggetto begun at the middle of a bar has rhythms of its own and may hold a note over the bar
/// line. The planner's parts of it, on four sections of eight bars; the whole pieces are measured in
/// <see cref="PalestrinaImitationTests"/>.
/// </summary>
public class VoicesMovingApartTests
{
    private readonly ITestOutputHelper _output;
    public VoicesMovingApartTests(ITestOutputHelper output) => _output = output;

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

    private static IReadOnlyList<ImitationPlanEntry> Plan(ImitationProfile style, long seed) =>
        ImitationPlanner.Plan(Line.Select((pitch, i) => new VoiceEvent(i * W, W, pitch)).ToList(),
            Enumerable.Range(0, Line.Length / SectionBars)
                .Select(s => ((ulong)(s * SectionBars * W), (ulong)((s + 1) * SectionBars * W))).ToList(),
            Voices, new ModeContext(Finalis: 62, PitchClasses: ImmutableArray.Create(WhiteKeys), AllowFicta: true),
            ImitationPlannerOptions.PracticeDefault with { EntryRestsOfWholeBars = true },
            seed, cantusSounds: false, cadencePlans: null, style: style, statementsRunPastTheCadence: false);

    /// <summary>A statement as its place in the bar and its notes' lengths, in crotchets.</summary>
    private static string Rhythm(ImitationEntry entry)
    {
        var shapes = entry.Shapes.ToDictionary(s => s.GivenIndex, s => (GivenNoteRhythm?)s.Shape);
        var times = entry.Pins.OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal)
            .Select(pin => ImitationPlanner.TimeOf(pin, g => shapes.GetValueOrDefault(g) ?? GivenNoteRhythm.SingleNote, g => (g * W, W))!.Value).ToList();
        return $"{times[0].Start * 4 / W % 4}: {string.Join(" ", times.Select(t => (t.End - t.Start) * 4 / W))}";
    }

    [Theory]
    [InlineData(new[] { 4, 2, 2, 2 }, true, true)]      // from the middle, the semibreve is held over the bar line
    [InlineData(new[] { 2, 4, 2, 2 }, true, true)]      // from the start, the second note is
    [InlineData(new[] { 3, 1, 2, 2 }, true, true)]
    [InlineData(new[] { 4, 2, 3, 1 }, true, true)]
    [InlineData(new[] { 6, 2, 2, 2 }, true, false)]     // from the middle it would fill a bar it is not struck in
    [InlineData(new[] { 2, 2, 2, 4 }, false, true)]     // the last note would be held into a bar with no note of the soggetto
    [InlineData(new[] { 2, 2, 2, 4, 2 }, true, true)]
    public void ASoggettosRhythm_IsWrittenFromAPlace_WhereItsBarsHaveARhythm(int[] lengths, bool fromTheStart, bool fromTheMiddle)
    {
        Assert.Equal(fromTheStart, ImitationPlanner.CanBeWritten(lengths, atBarMiddle: false));
        Assert.Equal(fromTheMiddle, ImitationPlanner.CanBeWritten(lengths, atBarMiddle: true));
    }

    [Fact]
    public void EachPlaceHasRhythmsOfItsOwn_AndANoteIsHeldOverTheBarLine()
    {
        var style = Shipped with
        {
            HeadRhythmWeights = SoggettoHeadRhythmWeights.None with { FourMinims = 1 },
            HeadRhythmWeightsFromBarMiddle = SoggettoHeadRhythmWeights.None with { SemibreveThreeMinims = 1 },
            PointEntersAtBarMiddleShare = 1, AnswerFirstNoteChangedShare = 0, SoggettoCarriedOnShare = 0,
        };
        var first = new List<string>();
        var later = new List<string>();
        foreach (var point in Seeds.SelectMany(seed => Plan(style, seed)))
            (point.Phrase == 0 ? first : later).AddRange(point.Entries.Where(e => e.Pins.Count == 5).Select(Rhythm));
        _output.WriteLine(string.Join(" | ", later.GroupBy(r => r).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} x{g.Count()}")));
        // No piece begins in the middle of a bar: its first soggetto has the other table's rhythm.
        Assert.True(first.Count >= 20 && later.Count >= 100, $"{first.Count} {later.Count}");
        Assert.All(first, r => Assert.EndsWith(": 2 2 2 2 2", r));
        Assert.All(later, r => Assert.EndsWith(": 4 2 2 2 2", r));
        Assert.True(later.Count(r => r.StartsWith("2:", StringComparison.Ordinal)) > later.Count / 2);
    }

    [Fact]
    public void WithoutRhythmsForTheMiddle_NoNoteOfASoggettoIsHeldOverTheBarLine()
    {
        int Held(ImitationProfile style) => Seeds.SelectMany(seed => Plan(style, seed)).SelectMany(p => p.Entries)
            .Count(e => e.Shapes.Any(s => VoiceRhythmGrid.ShapeTiesOver(s.Shape)));
        Assert.Equal(0, Held(Shipped with { HeadRhythmWeightsFromBarMiddle = SoggettoHeadRhythmWeights.None }));
        Assert.Equal(0, Held(LassusProfiles.Imitation));
        Assert.True(Held(Shipped) > 100);
    }

    [Fact]
    public void ASoggettosPlaceIsDrawnAtTheStylesShare_ThenItsRhythmByTheWeightsOfThatPlace()
    {
        int[] soggetto = { 62, 64, 65, 64, 62 };
        var drawn = Enumerable.Range(1, 4000).Select(seed => SoggettoImitationDesign.Draw(seed, soggetto, WhiteKeys, 40, Shipped)).ToList();
        double middle = drawn.Count(d => d.AtBarMiddle == true) / (double)drawn.Count;
        double Share(bool atMiddle, params int[] rhythm) => drawn.Count(d => d.AtBarMiddle == atMiddle && d.HeadRhythm.SequenceEqual(rhythm))
            / (double)drawn.Count(d => d.AtBarMiddle == atMiddle);
        _output.WriteLine($"from the middle {middle:0.00}; 2 2 2 2 there {Share(true, 2, 2, 2, 2):0.00}, from the start {Share(false, 2, 2, 2, 2):0.00}; 4 4 4 4 {Share(true, 4, 4, 4, 4):0.00} and {Share(false, 4, 4, 4, 4):0.00}");
        Assert.InRange(middle, 0.70, 0.80);
        // Palestrina: four minims in 19 of 100 from the middle and in 1 from the start; four semibreves the other way.
        Assert.True(Share(true, 2, 2, 2, 2) > 0.12 && Share(false, 2, 2, 2, 2) < 0.03);
        Assert.True(Share(true, 4, 4, 4, 4) < 0.01 && Share(false, 4, 4, 4, 4) > 0.06);
        Assert.All(Enumerable.Range(1, 200), seed => Assert.NotEqual(true,
            SoggettoImitationDesign.Draw(seed, soggetto, WhiteKeys, 40, Shipped, opensThePiece: true).AtBarMiddle));
    }

    [Fact]
    public void LassusAndGesualdo_KeepTheNoteLengthsTheyWereFittedWith()
    {
        // Gesualdo's factors are his own since ruling C204's twenty-ninth amendment; the weights by place are the same.
        foreach (var (style, factors) in new[] { (StyleLibrary.Lassus, (0.4, 2.0, 1.0)), (StyleLibrary.Gesualdo, (8.0, 20.0, 0.3)) })
            foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            {
                var his = ByLengthPitchTogetherWritingSettings.ShippedFor(mode, style);
                Assert.Equal(factors, (his.LengthOverBarLineFactorLowest, his.LengthOverBarLineFactorUpper, his.LengthEndingWhereAllVoicesStrikeFactor));
                Assert.Equal(new[] { (1, 9.0), (2, 43.0), (3, 52.0), (4, 166.0), (6, 31.0), (8, 142.0) }, his.NoteLengthWeightsByPlace[0]);
                Assert.Equal(new[] { (1, 11.0), (2, 52.0), (3, 84.0), (4, 120.0) }, his.NoteLengthWeightsByPlace[2]);
            }
        Assert.All(ByLengthPitchTogetherWritingSettings.FittedModes, mode =>
        {
            var palestrinas = ByLengthPitchTogetherWritingSettings.ShippedFor(mode);
            Assert.Equal((5.0, 14.0, 0.01), (palestrinas.LengthOverBarLineFactorLowest, palestrinas.LengthOverBarLineFactorUpper, palestrinas.LengthEndingWhereAllVoicesStrikeFactor));
        });
    }
}

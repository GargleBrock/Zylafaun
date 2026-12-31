using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.Form;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C202 (2026-12-24): the figures of Palestrina's that stood typed into the planners are values
/// of the style: the entries of a point of imitation, the ranges of the voices, the layout of a piece,
/// the ways a cadence is evaded, the rests at the joins, and the lengths of the sections. Each planner
/// follows the value it is given, and without one it reads Palestrina's.
/// </summary>
public class StyleFigureValuesTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static readonly ModeContext Dorian =
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static readonly int[] Scale = { 0, 2, 4, 5, 7, 9, 11 };

    private static readonly int[][] Soggetti =
        { new[] { 62, 64, 65, 64 }, new[] { 62, 69, 67, 65 }, new[] { 65, 64, 62, 64 }, new[] { 69, 67, 65, 67 } };

    private static ImitationProfile Imitation => PalestrinaCorpusProfiles.Imitation;

    private static IEnumerable<SoggettoImitationDesign> Designs(ImitationProfile? style) =>
        from soggetto in Soggetti
        from seed in Enumerable.Range(1, 60)
        select SoggettoImitationDesign.Draw(seed, soggetto, Scale, style: style);

    // ── The points of imitation ──────────────────────────────────────────────────

    [Fact]
    public void WithoutAProfile_TheEntriesAreDrawnFromPalestrinas()
    {
        Assert.Equal(
            Designs(Imitation).Select(d => (string.Join(" ", d.HeadRhythm), d.LagGivenNotes, d.EntryIntervalSemitones)),
            Designs(null).Select(d => (string.Join(" ", d.HeadRhythm), d.LagGivenNotes, d.EntryIntervalSemitones)));
        Assert.True(Designs(null).Select(d => d.LagGivenNotes).Distinct().Count() >= 4);
        Assert.True(Designs(null).Select(d => d.EntryIntervalSemitones).Distinct().Count() == 3);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void TheVoicesEnterAtTheDistanceTheStyleWeighs(int semibreves)
    {
        var only = Imitation with { EntryLagWeights = Enumerable.Range(1, 6).Select(k => k == semibreves ? 1 : 0).ToArray(), EntryHalfLagWeights = new int[6] };
        Assert.All(Designs(only), d => Assert.Equal(semibreves, d.LagGivenNotes));
    }

    [Theory]
    [InlineData(1, 0, 0, 0)]
    [InlineData(0, 1, 0, 5)]
    [InlineData(0, 0, 1, 7)]
    public void TheSoggettoIsAnsweredAtTheIntervalTheStyleWeighs(int octave, int fourth, int fifth, int semitones)
    {
        var only = Imitation with { EntryOctaveWeight = octave, EntryFourthWeight = fourth, EntryFifthWeight = fifth };
        Assert.All(Designs(only), d => Assert.Equal(semitones, d.EntryIntervalSemitones));
    }

    [Fact]
    public void TheSoggettosRhythmIsOneTheStyleWeighs()
    {
        var only = Imitation with { HeadRhythmWeights = SoggettoHeadRhythmWeights.None with { TwoSemibrevesTwoMinims = 1 }, HeadRhythmWeightsFromBarMiddle = SoggettoHeadRhythmWeights.None };
        Assert.All(Designs(only), d => Assert.Equal(new[] { 4, 4, 2, 2 }, d.HeadRhythm));
        Assert.All(Soggetti, s => Assert.Equal(new[] { 4, 4, 2, 2 }, SoggettoHeadRhythms.Draw(7, s, only)));
    }

    [Theory]
    [InlineData(4, 0, 2)]
    [InlineData(4, 1, 3)]
    [InlineData(4, 2, 4)]
    [InlineData(5, 3, 5)]
    [InlineData(3, 0, 2)]
    public void AsManyVoicesTakeTheSoggettoAsTheStyleWeighs(int voices, int only, int stating)
    {
        int[] Row(int length) => Enumerable.Range(0, length).Select(i => i == only ? 1 : 0).ToArray();
        var style = Imitation with { VoicesStatingWeights = new WeightsByVoices(Row(2), Row(3), Row(4), Row(5)) };
        for (int point = 0; point < 20; point++)
            Assert.Equal(stating, EntryCounts.Draw(11, point, voices, voices, style));
    }

    [Fact]
    public void AVoiceRestsBeforeItsEntryAsLongAsTheStyleWeighs()
    {
        int[] row = Enumerable.Range(1, 24).Select(k => k == 8 ? 1 : 0).ToArray();
        var style = Imitation with { RestBeforeEntryWeights = new WeightsByVoices(row, row, row, row) };
        for (int point = 0; point < 20; point++)
            Assert.Equal(8, EntryRests.Draw(11, point, 1, 8, 4, style));
        Assert.True(Enumerable.Range(0, 40).Select(p => EntryRests.Draw(11, p, 1, 8, 4)).Distinct().Count() > 3);
    }

    // ── The layout of a piece ────────────────────────────────────────────────────

    private static FormPlan Plan(FormProfile? form, long seed = 777, int points = 12)
    {
        int[] first = { 62, 64, 62, 60, 62, 64, 65, 64, 62 }, second = { 65, 64, 62, 64, 65, 67, 65, 64, 62 };
        var cf = first.Concat(second).Select((p, i) => new VoiceEvent(i * W, W, p)).ToList();
        var vocabulary = FigureVocabularyPlanner.Plan(cf,
            new List<(ulong, ulong)> { (0UL, (ulong)(9 * W)), ((ulong)(9 * W), (ulong)(18 * W)) },
            Dorian, FigureVocabularyOptions.PracticeDefault, 5);
        return FormPlanner.Plan(points, cf, vocabulary, Dorian, FormPlannerOptions.PracticeDefault with { Form = form }, seed)!;
    }

    [Fact]
    public void ThePointsAreAsLongAsTheStyleWeighs()
    {
        var plan = Plan(PalestrinaCorpusProfiles.Form with { PointLengthWeights = new[] { (Semibreves: 17, Weight: 1) } });
        Assert.All(plan.Points, p => Assert.Equal(17 * W, p.LengthChronons));
        // Without a profile the plan is Palestrina's.
        Assert.Equal(Plan(PalestrinaCorpusProfiles.Form).Points.Select(p => p.LengthChronons), Plan(null).Points.Select(p => p.LengthChronons));
        Assert.True(Plan(null).Points.Select(p => p.LengthChronons).Distinct().Count() > 3);
    }

    [Fact]
    public void TheJoinsRunIntoEachOtherAtTheStylesShare()
    {
        Assert.All(Plan(PalestrinaCorpusProfiles.Form with { ElisionRate = 0 }).Points, p => Assert.False(p.ElidesIntoNext));
        int Elided(double rate) => Enumerable.Range(1, 8).Sum(seed => Plan(PalestrinaCorpusProfiles.Form with { ElisionRate = rate }, seed).Points.Count(p => p.ElidesIntoNext));
        Assert.True(Elided(1) > Elided(0.3), $"{Elided(1)} against {Elided(0.3)}");
    }

    [Fact]
    public void ASoggettoThatComesBackIsOneOfTheMostRecent_AsManyAsTheStyleSays()
    {
        // The example has two soggetti: the first two points take them, every later one takes one up again.
        FormProfile Form(int window) => PalestrinaCorpusProfiles.Form with { RepeatRateByTercile = new[] { 0.0, 0.0, 0.0 }, RepeatRecentWindow = window };
        var last = Plan(Form(1)).Points.Select(p => p.Soggetto).ToList();
        Assert.NotSame(last[0], last[1]);
        Assert.All(last.Skip(2), s => Assert.Same(last[1], s));
        Assert.Contains(Plan(Form(2)).Points.Select(p => p.Soggetto).Skip(2), s => ReferenceEquals(s, last[0]) || s.FirstGivenIndex == last[0].FirstGivenIndex);
        // At a share of 1 the first soggetto comes back at once.
        var always = Plan(PalestrinaCorpusProfiles.Form with { RepeatRateByTercile = new[] { 1.0, 1.0, 1.0 } }).Points.Select(p => p.Soggetto).ToList();
        Assert.All(always, s => Assert.Same(always[0], s));
    }

    // ── The ranges of the voices ─────────────────────────────────────────────────

    private static VoiceRangeProfile Ranges => PalestrinaCorpusProfiles.VoiceRanges;

    private static int[] Nine(int figure) => Enumerable.Repeat(figure, 9).ToArray();

    [Fact]
    public void TheVoicesTakeTheSpansAndPlacesTheStyleStates()
    {
        var style = Ranges with
        {
            Spans = new FiguresByPart(Nine(9), Nine(9), Nine(11), Nine(9), Nine(9)),
            LowestNoteAgainstTheTenors = new FiguresByPart(Nine(12), Nine(5), null, Nine(-4), Nine(-7)),
        };
        int final = MultiVoiceComposer.PartFinal(Dorian, style);
        for (int seed = 0; seed < 50; seed++)
        {
            var tenor = MultiVoiceComposer.DrawTenorCompass("Dorian", final, new Random(seed),
                MultiVoiceComposer.PartWindowKind.DrawnLowestThenSpan, style);
            Assert.Equal(11, tenor.High - tenor.Low);
            var top = MultiVoiceComposer.DrawnPartWindow(MultiVoiceComposer.PartPosition.OuterTop, tenor, new Random(seed),
                MultiVoiceComposer.PartWindowKind.DrawnLowestThenSpan, style);
            Assert.Equal((tenor.Low + 12, tenor.Low + 21), (top.Lowest, top.Highest));
        }
    }

    [Fact]
    public void TheTenorLiesInTheOctaveTheStyleNames()
    {
        var style = Ranges with { TenorLowestNoteOctaveFrom = 53 };
        int final = MultiVoiceComposer.PartFinal(Dorian, style);
        for (int seed = 0; seed < 50; seed++)
            Assert.InRange(MultiVoiceComposer.DrawTenorCompass("Dorian", final, new Random(seed),
                MultiVoiceComposer.PartWindowKind.DrawnLowestThenSpan, style).Low, 53, 64);
    }

    [Fact]
    public void NoVoiceReachesOutsideTheStylesLowestAndHighestNote()
    {
        var style = Ranges with { LowestNote = 45, HighestNote = 72 };
        var kept = MultiVoiceComposer.WithinTheStylesLimits(() => new Ambitus(41, 55), Dorian, style);
        Assert.True(kept.Lowest >= 45 && kept.Highest <= 72, $"{kept}");
        Assert.Equal(new Ambitus(41, 55), MultiVoiceComposer.WithinTheStylesLimits(() => new Ambitus(41, 55), Dorian));
    }

    // ── The joins between phrases ────────────────────────────────────────────────

    [Fact]
    public void TheRestsAtTheJoinsAreTheStyles()
    {
        Assert.Equal(SeamPlannerOptions.PracticeDefault, SeamPlannerOptions.Of(null, null));
        var options = SeamPlannerOptions.Of(PalestrinaCorpusProfiles.Texture with
            { FullEnsembleTimeShare = 0.4, SubsetRotationShare = 0.1, RestIntoTheNextPhraseGivenNotes = 6 }, PalestrinaCorpusProfiles.Cadence);
        Assert.Equal((0.6, 0.1, 6), (options.RestRate, options.RestRotationRate, options.RestExtensionGivenNotes));
        Assert.Same(PalestrinaCorpusProfiles.Cadence, options.Cadence);
    }

    // ── The sections of By length pitch together ─────────────────────────────────

    /// <summary>Minims up and down by step from D to D, for as many measures as asked (a multiple of 4).</summary>
    private static List<VoiceEvent> Steps(int measures)
    {
        int[] pitches = { 62, 64, 65, 67, 69, 67, 65, 64 };
        return Enumerable.Range(0, measures * 2 + 1).Select(i => new VoiceEvent(i * W / 2, i == measures * 2 ? W : W / 2, pitches[i % 8])).ToList();
    }

    [Fact]
    public void TheSectionsAreCutToTheLengthsOfTheTechnique()
    {
        var melody = Steps(64);
        List<double> Cut(ChantLedPlanBuilder.SectionLengths? lengths) =>
            ChantLedPlanBuilder.BuildFree(melody, Dorian, strict: true, lengths: lengths).Phrases.Select(p => (p.End - p.Start) / (double)W).ToList();
        var shipped = new ByLengthPitchTogetherWritingSettings();
        // C208 first amendment: two measures more for each soggetto note beyond five.
        Assert.Equal(new ChantLedPlanBuilder.SectionLengths(7, 4, 12, 2), shipped.SectionLengths);
        Assert.Equal(new ChantLedPlanBuilder.SectionLengths(7, 4, 12), new ChantLedPlanBuilder.SectionLengths());
        Assert.Equal(Cut(null), Cut(shipped.SectionLengths));
        Assert.All(Cut(null).SkipLast(1), b => Assert.InRange(b, 4, 12));

        var longer = Cut((shipped with { SectionLengthAimedAtMeasures = 14, ShortestSectionMeasures = 12, LongestSectionMeasures = 20 }).SectionLengths);
        Assert.All(longer, b => Assert.InRange(b, 12, 24));
        Assert.True(longer.Count < Cut(null).Count);
        // A shortest length above the longest is read as the longest too.
        Assert.NotEmpty(Cut(new ChantLedPlanBuilder.SectionLengths(7, 9, 3)));
    }

    // ── Lassus ───────────────────────────────────────────────────────────────────

    /// <summary>Lassus's figures stand in objects of his own: no table of the three profiles is
    /// Palestrina's object, whatever its figures.</summary>
    [Fact]
    public void LassussTablesAreHisOwn()
    {
        Assert.Empty(Shared(PalestrinaCorpusProfiles.Imitation, LassusProfiles.Imitation, "ImitationProfile"));
        Assert.Empty(Shared(PalestrinaCorpusProfiles.VoiceRanges, LassusProfiles.VoiceRanges, "VoiceRangeProfile"));
        Assert.Empty(Shared(PalestrinaCorpusProfiles.Form, LassusProfiles.Form, "FormProfile"));
        Assert.Empty(Shared(PalestrinaCorpusProfiles.Melodic, LassusProfiles.Melodic, "MelodicProfile"));
        // The check finds a shared table.
        Assert.Contains("ImitationProfile/EntryLagWeights",
            Shared(PalestrinaCorpusProfiles.Imitation, PalestrinaCorpusProfiles.Imitation with { }, "ImitationProfile"));
    }

    private static List<string> Shared(object one, object other, string path)
    {
        var shared = new List<string>();
        if (ReferenceEquals(one, other)) { shared.Add(path); return shared; }
        if (one is IEnumerable many && other is IEnumerable others)
        {
            int i = 0;
            foreach (var (a, b) in many.Cast<object>().Zip(others.Cast<object>()))
                if (!a.GetType().IsValueType && a is not string) shared.AddRange(Shared(a, b, $"{path}/{++i}"));
            return shared;
        }
        foreach (var property in one.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0 || property.PropertyType.IsValueType || property.PropertyType == typeof(string)) continue;
            if (property.GetValue(one) is { } a && property.GetValue(other) is { } b) shared.AddRange(Shared(a, b, path + "/" + property.Name));
        }
        return shared;
    }
}

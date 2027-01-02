using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C224 (2027-01-01, his words: "I don't think a style for every number of voices is
/// necessarily the right way to go. ... Would it be simpler to parameterize the Palestrina style in
/// such a way that it adapts to the number of voices it's writing?"): ONE Palestrina style. A value
/// holds one figure, read for every number of voices, or beside it a figure for five voices and for
/// six. It takes the place of ruling C209 first amendment (three Palestrina styles).
/// </summary>
public class PalestrinaByNumberOfVoicesTests
{
    private const string Palestrina = StyleLibrary.Palestrina;
    private const string Peak = "MelodicProfile/PeakRetouchPrice", Triad = "ByLengthPitchTogether/AllModes/IncompleteTriadPrice";
    private const string Fifth = "CadenceProfile/FullCadenceShareOnTheFifth", Strict = "ByLengthPitchTogether/AllModes/StrictCadenceTest";

    private static CounterpointStyleAgentDefinition Agent(int above, int below, string style = Palestrina) =>
        CounterpointStyleAgentDefinition.CreateNew("Number of voices agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: below) })
        with { StyleLabel = style, StyleYear = 1575, UsesStylePresets = true };

    [Fact]
    public void ThereIsOnePalestrinaStyle_AndItHoldsFiguresForFiveAndForSixVoices()
    {
        var library = new StyleLibrary();
        Assert.DoesNotContain(library.Index, e => e.Name.Contains("voices", StringComparison.OrdinalIgnoreCase));
        Assert.Null(library.Entry("Palestrina, five voices"));
        Assert.Null(StyleSettingsPresets.ShippedFor("Palestrina, five voices"));
        Assert.Equal(new[] { 5, 6 }, library.VoicesWithFiguresOf(Palestrina));
        Assert.Equal(new[] { 5, 6 }, library.VoicesWithFiguresOf("Roman school"));
        Assert.Empty(library.VoicesWithFiguresOf(StyleLibrary.Lassus));
        Assert.Empty(library.VoicesWithFiguresOf(StyleLibrary.Gesualdo));
        Assert.Empty(library.VoicesWithFiguresOf(null));

        // A figure for a number of voices is a value of the style, under the path of its value.
        Assert.Equal("ForVoices/5/" + Fifth, StyleLibrary.VoicesPath(5, Fifth));
        Assert.True(StyleLibrary.IsVoicesPath(StyleLibrary.VoicesPath(6, Triad), out int voices, out string path));
        Assert.Equal((6, Triad), (voices, path));
        Assert.False(StyleLibrary.IsVoicesPath(Fifth, out voices, out path));
        Assert.Equal((0, Fifth), (voices, path));
    }

    [Theory]
    [InlineData(Palestrina, 5, 5, Palestrina)]
    [InlineData(Palestrina, 6, 6, Palestrina)]
    [InlineData("Roman school", 5, 5, Palestrina)]
    [InlineData("Roman school", 4, null, "Roman school")]
    [InlineData(Palestrina, 2, null, Palestrina)]
    [InlineData(Palestrina, 4, null, Palestrina)]
    [InlineData(Palestrina, 7, null, Palestrina)]
    [InlineData(StyleLibrary.Lassus, 5, null, StyleLibrary.Lassus)]
    [InlineData("Josquin", 5, null, "Josquin")]
    public void TheNumberOfVoices_DecidesWhichFiguresAreRead(string style, int voices, int? figuresFor, string named)
    {
        var read = StyleSettingsPresets.ShippedFor(style, null, voices)!;
        Assert.Equal((figuresFor, named), (read.FiguresForVoices, read.StyleLabel));
        if (figuresFor is null) Assert.Same(StyleSettingsPresets.ShippedFor(style), read);
    }

    [Fact]
    public void AStyleThatIsNotThere_HasNoValuesForAnyNumberOfVoices() =>
        Assert.Null(StyleSettingsPresets.ShippedFor(null, null, 5));

    [Fact]
    public void AValueThatHoldsOneFigure_IsOneValue_NotACopy()
    {
        var palestrinas = StyleSettingsPresets.ShippedFor(Palestrina)!;
        foreach (int voices in new[] { 5, 6 })
        {
            var his = StyleSettingsPresets.ShippedFor(Palestrina, null, voices)!;
            Assert.Same(palestrinas.RuleWeightSettings, his.RuleWeightSettings);
            Assert.Same(palestrinas.MelodicProfile, his.MelodicProfile);
            // The five values of the cadences that C222 fitted again for four voices keep their
            // former figures for five and for six; every other value of the cadences is the one figure.
            Assert.Equal(palestrinas.CadenceProfile! with
            {
                SuspensionCadencesOnOtherDegrees = false,
                RisingVoiceClosesInItsOwnRange = false,
                FullCadenceShareOnTheFifth = 1.0,
                LowestVoiceStepsDownUnderTheSuspensionShare = 0.78,
                VoiceAboveStepsDownOverTheSuspensionShare = 0,
            }, his.CadenceProfile);
            Assert.Same(palestrinas.ImitationProfile, his.ImitationProfile);
            Assert.Same(palestrinas.VoiceRangeProfile!.RangesByMode, his.VoiceRangeProfile!.RangesByMode);
        }

        // In the library the style's values are its one figures, then the figures for five voices,
        // then those for six. No figure for a number of voices repeats the one figure of its value.
        var library = new StyleLibrary();
        var values = library.ValuesOf(Palestrina);
        var one = values.Where(v => !StyleLibrary.IsVoicesPath(v.Path, out _, out _)).ToDictionary(v => v.Path, v => v.Shipped);
        foreach (int voices in new[] { 5, 6 })
        {
            var figures = values.Select(v => (v, Is: StyleLibrary.IsVoicesPath(v.Path, out int of, out string path), of, path))
                .Where(x => x.Is && x.of == voices).ToDictionary(x => x.path, x => x.v.Shipped);
            Assert.All(figures, f => Assert.False(one.TryGetValue(f.Key, out object? same) && Equals(same, f.Value), f.Key));
            // The ranges by place, which no other number of voices reads.
            var ranges = figures.Keys.Where(p => p.StartsWith("VoiceRangeProfile/RangesByPlace/", StringComparison.Ordinal)).ToList();
            Assert.Equal((voices - 1) * 3 * 9, ranges.Count);
            Assert.All(figures.Keys.Except(one.Keys), p => Assert.StartsWith("VoiceRangeProfile/RangesByPlace/", p));
            Assert.Contains("VoiceRangeProfile/RangesByPlace/SecondVoiceFromTheTop/Span/9", figures.Keys);
            // The cadences' five, and the writing technique's.
            Assert.Equal(1.0, figures[Fifth]);
            Assert.Equal(0.9, one[Fifth]);
            Assert.Equal(5, figures.Keys.Count(p => p.StartsWith("CadenceProfile/", StringComparison.Ordinal)));
            Assert.Equal(true, figures[Strict]);
            Assert.Equal(false, one[Strict]);
            // A value with one figure has no figure for a number of voices.
            Assert.DoesNotContain(Peak, figures.Keys);
            Assert.DoesNotContain(Triad, figures.Keys);
        }
    }

    [Fact]
    public void AChangeOfAOneFigureValue_IsReadForEveryNumberOfVoices_AndAChangeOfAFigureForFive_ForFiveAlone()
    {
        var library = new StyleLibrary();
        StyleSettingsPreset Read(int voices) => library.Effective(StyleSettingsPresets.ShippedFor(Palestrina, null, voices)!);
        ByLengthPitchTogetherWritingSettings Technique(int voices) => library.Effective("Dorian",
            ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian", Palestrina, voices), Palestrina, voices is 5 or 6 ? voices : 0);
        double PeakOf(int voices) => Read(voices).MelodicProfile!.PeakRetouchPrice;
        double FifthOf(int voices) => Read(voices).CadenceProfile!.FullCadenceShareOnTheFifth;
        double TriadOf(int voices) => Technique(voices).IncompleteTriadPrice;
        bool StrictOf(int voices) => Technique(voices).StrictCadenceTest;
        int[] numbers = { 3, 4, 5, 6, 7 };
        double peak = PeakOf(4), triad = TriadOf(4);
        Assert.Equal(new[] { 0.9, 0.9, 1.0, 1.0, 0.9 }, numbers.Select(FifthOf));
        Assert.Equal(new[] { false, false, true, true, false }, numbers.Select(StrictOf));

        // One figure: one change, read for every number of voices.
        Assert.Null(library.Change(Palestrina, Peak, peak + 15));
        Assert.Null(library.Change(Palestrina, Triad, triad + 100));
        Assert.All(numbers, n => Assert.Equal((peak + 15, triad + 100), (PeakOf(n), TriadOf(n))));
        Assert.Equal(2, library.ChangedCount(Palestrina));

        // A figure for five voices: read for five alone.
        Assert.Null(library.Change(Palestrina, StyleLibrary.VoicesPath(5, Fifth), 0.5));
        Assert.Null(library.Change(Palestrina, StyleLibrary.VoicesPath(5, Strict), false));
        Assert.Equal(new[] { 0.9, 0.9, 0.5, 1.0, 0.9 }, numbers.Select(FifthOf));
        Assert.Equal(new[] { false, false, false, true, false }, numbers.Select(StrictOf));

        // The one figure of a value that holds a figure for five and for six: not read by those.
        Assert.Null(library.Change(Palestrina, Fifth, 0.7));
        Assert.Null(library.Change(Palestrina, Strict, true));
        Assert.Equal(new[] { 0.7, 0.7, 0.5, 1.0, 0.7 }, numbers.Select(FifthOf));
        Assert.Equal(new[] { true, true, false, true, true }, numbers.Select(StrictOf));
        Assert.Equal(6, library.ChangedCount(Palestrina));

        // No other style reads any of it (ruling C223), Lassus's pieces of five voices neither.
        var lassus = StyleSettingsPresets.ShippedFor(StyleLibrary.Lassus, null, 5)!;
        Assert.Same(lassus, library.Effective(lassus));

        // A figure for a number of voices is restored like any other value.
        Assert.Equal(1, library.RestoreDefaults(Palestrina, new[] { StyleLibrary.VoicesPath(5, Fifth) }));
        Assert.Equal(new[] { 0.7, 0.7, 1.0, 1.0, 0.7 }, numbers.Select(FifthOf));
        Assert.Equal(5, library.RestoreDefaults(Palestrina));
        Assert.All(numbers, n => Assert.Equal((peak, triad), (PeakOf(n), TriadOf(n))));
        Assert.All(new[] { 5, 6 }, n => Assert.Same(StyleSettingsPresets.ShippedFor(Palestrina, null, n), Read(n)));

        // A figure for a number of voices the style holds none for, or of a value that has none, is refused.
        Assert.NotNull(library.Change(Palestrina, StyleLibrary.VoicesPath(7, Fifth), 0.5));
        Assert.NotNull(library.Change(Palestrina, StyleLibrary.VoicesPath(5, Peak), 1.0));
        Assert.NotNull(library.Change(StyleLibrary.Lassus, StyleLibrary.VoicesPath(5, Fifth), 0.5));
    }

    [Fact]
    public void AnAgentInPalestrinasStyle_ReadsTheFiguresForItsNumberOfVoices_AndItsStyleIsPalestrina()
    {
        static (int Voices, int? FiguresFor, string? Style) Of(CounterpointStyleAgentDefinition agent) =>
            (agent.NumberOfVoices, agent.ResolvedStylePreset?.FiguresForVoices, agent.ResolvedStylePreset?.StyleLabel);
        Assert.Equal((4, null, Palestrina), Of(Agent(2, 1)));
        Assert.Equal((5, 5, Palestrina), Of(Agent(3, 1)));
        Assert.Equal((5, 5, Palestrina), Of(Agent(2, 2)));
        // An agent composes five voices at most (FreeVoiceLimits), whatever it asks for.
        Assert.Equal((5, 5, Palestrina), Of(Agent(4, 1)));
        Assert.Equal((6, 6, Palestrina), Of(Agent(4, 1) with { VoicesGivenByTheSystem = 6 }));
        Assert.Equal((5, 5, Palestrina), Of(Agent(3, 1, "Roman school")));
        Assert.Equal((5, null, StyleLibrary.Lassus), Of(Agent(3, 1, StyleLibrary.Lassus)));

        // One style, whatever the number of voices: where it may be applied, and whose values a piece keeps.
        Assert.Equal(Palestrina, AgentStyleRule.StyleOf(Agent(3, 1)));
        Assert.Equal(Palestrina, StoredStyleValues.StyleReadBy(Agent(3, 1)));
        // An agent that sets no number of voices has the style's own four.
        var unset = Agent(0, 0) with { TextureSection = new List<TextureUnitEntry> { new("cf-free-above-below", 1.0) } };
        Assert.Equal((4, null, Palestrina), Of(unset));
        // An agent saved with no style reads the technique's values of Palestrina.
        var none = Agent(3, 1) with { StyleLabel = null, UsesStylePresets = null };
        Assert.Null(none.ResolvedStylePreset);
        Assert.Equal((Palestrina, Palestrina), (StoredStyleValues.TechniqueStyleOf(none), StoredStyleValues.StyleReadBy(none)));
    }

    // ── The piece ────────────────────────────────────────────────────

    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>A melody of six whole notes in bars 1 to 6 of the lowest but one of five staves.</summary>
    private static Composition Score()
    {
        var score = new Composition(surfaceChannelCount: 5, initialMeasureCount: 6);
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = IdiomDefaults.DefaultCMajorLike();
        record.StyleName = Palestrina;
        var attribute = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "50" });
        record.Attributes.TryAdd(attribute);
        int staff = score.GetSurfaceChannelsByScoreOrder().ElementAt(3).ChannelIndex;
        int[] pitches = { 50, 53, 55, 57, 52, 50 };
        for (int i = 0; i < pitches.Length; i++)
        {
            var measure = score.GetMeasure(1 + i)!;
            measure.GetChannelBar(staff)!.AddEvent(
                new ZyNote(0UL, W, pitches[i], velocity: 90, channel: staff, sourceKind: EventSourceKind.User)
                {
                    AbsoluteStartTime = measure.StartTime, MetricChronons = W,
                });
        }
        return score;
    }

    private static string Notes(Composition score) => string.Join(" ", score.GetSurfaceChannelsByScoreOrder()
        .Select(c => string.Join(",", score.Measures.SelectMany(m => m.GetChannelBar(c.ChannelIndex)!.Events.OfType<ZyNote>()
            .Select(n => $"{m.StartTime + n.StartTime}:{n.MidiNoteNum}:{n.MetricChronons}")))));

    [Fact]
    public void AFigureChangedForFiveVoices_ChangesAPieceOfFive_AndNotAPieceOfFour_AndThePieceKeepsIt()
    {
        var library = StyleLibrary.Current;
        // The weight of a crotchet at a bar's start: 11 in the value's one figure, 8 in its figure for five voices.
        string path = StyleLibrary.VoicesPath(5, "ByLengthPitchTogether/AllModes/NoteLengthWeightsByPlace/1/1/Weight");
        Assert.Contains(library.ValuesOf(Palestrina), v => v.Path == path);

        (string Notes, GeneratorRecord Record) Compose(int above)
        {
            var score = Score();
            var agent = Agent(above, 1) with
            {
                RealizationManner = "StyleApproximation",
                PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
            };
            var outcome = CounterpointAgentApplication.Apply(score, new ChrononSpan(0, 6 * W), agent, seed: 3);
            Assert.True(outcome.Success, outcome.Message);
            return (Notes(score), score.GenerativeTree!.Generator!);
        }

        var four = Compose(2);
        var five = Compose(3);
        Assert.Equal((Palestrina, Palestrina), (four.Record.Style, five.Record.Style));
        // A piece keeps every value of its style, the figures for each number of voices among them.
        Assert.Equal(four.Record.StyleValues!.Keys.OrderBy(k => k, StringComparer.Ordinal), five.Record.StyleValues!.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Contains(StyleLibrary.VoicesPath(5, "VoiceRangeProfile/RangesByPlace/HighestVoice/Span/1"), five.Record.StyleValues!.Keys);
        Assert.Contains(path, five.Record.StyleValues!.Keys);
        try
        {
            Assert.Null(library.Change(Palestrina, path, 300));
            var changed = Compose(3);
            Assert.NotEqual(five.Notes, changed.Notes);
            Assert.Equal(new[] { path }, changed.Record.StyleValuesChanged.Select(v => v.Path));
            Assert.Equal(four.Notes, Compose(2).Notes);
        }
        finally
        {
            library.RestoreDefaults(Palestrina);
        }
    }
}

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
/// Ruling C209 first amendment (2026-12-27, his "2b"): three Palestrina styles, one for each
/// number of voices. A piece in the style Palestrina reads the one for its number of voices. A
/// change made in one of the three is in force in that one alone (ruling C223, 2026-12-31).
/// </summary>
public class PalestrinaByNumberOfVoicesTests
{
    private const string Five = StyleLibrary.PalestrinaFiveVoices, Six = StyleLibrary.PalestrinaSixVoices;
    private const string Peak = "MelodicProfile/PeakRetouchPrice", Triad = "ByLengthPitchTogether/AllModes/IncompleteTriadPrice";

    private static CounterpointStyleAgentDefinition Agent(int above, int below, string style = StyleLibrary.Palestrina) =>
        CounterpointStyleAgentDefinition.CreateNew("Number of voices agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: below) })
        with { StyleLabel = style, StyleYear = 1575, UsesStylePresets = true };

    [Fact]
    public void TheTwoStyles_StandUnderPalestrina_AndNoListOffersThemToBePicked()
    {
        var library = new StyleLibrary();
        var names = library.Index.Select(e => e.Name).ToList();
        int palestrina = names.IndexOf(StyleLibrary.Palestrina);
        Assert.Equal(new[] { Five, Six }, names.Skip(palestrina + 1).Take(2));
        foreach (var (name, voices) in new[] { (Five, 5), (Six, 6) })
        {
            var entry = library.Entry(name)!;
            Assert.Equal((voices, StyleLibrary.Palestrina, true), (entry.ReadForVoices, entry.InThePlaceOf, entry.HasSettings));
            // The lists styles are picked from hold the styles held by a collection, and the wheel's labels.
            Assert.Null(entry.HeldBy);
            Assert.DoesNotContain(name, StyleSettingsPresets.PresetLabels);
            Assert.Equal(name, StyleSettingsPresets.ShippedFor(name)!.StyleLabel);
        }
    }

    [Theory]
    [InlineData(StyleLibrary.Palestrina, 5, Five)]
    [InlineData(StyleLibrary.Palestrina, 6, Six)]
    [InlineData("Roman school", 5, Five)]
    [InlineData("Roman school", 4, "Roman school")]
    [InlineData(StyleLibrary.Palestrina, 2, StyleLibrary.Palestrina)]
    [InlineData(StyleLibrary.Palestrina, 4, StyleLibrary.Palestrina)]
    [InlineData(StyleLibrary.Palestrina, 7, StyleLibrary.Palestrina)]
    [InlineData(StyleLibrary.Lassus, 5, StyleLibrary.Lassus)]
    [InlineData("Josquin", 5, "Josquin")]
    [InlineData(null, 5, null)]
    public void TheNumberOfVoices_DecidesWhichStyleIsRead(string? style, int voices, string? read)
        => Assert.Equal(read, new StyleLibrary().NameForVoices(style, voices));

    [Fact]
    public void AValueNotFittedToTheNumberOfVoices_IsPalestrinasOwn_NotACopy()
    {
        var palestrinas = StyleSettingsPresets.ShippedFor(StyleLibrary.Palestrina)!;
        foreach (string name in new[] { Five, Six })
        {
            var his = StyleSettingsPresets.ShippedFor(name)!;
            Assert.Same(palestrinas.RuleWeightSettings, his.RuleWeightSettings);
            Assert.Same(palestrinas.MelodicProfile, his.MelodicProfile);
            // Ruling C223 at the merge of ruling C222 (2026-12-31): the five values of the cadences
            // that C222 fitted again for four voices keep their former figures here; every other
            // value of the cadences is Palestrina's.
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

        // The values the five-voice style holds of its own are the ranges by place; it does not
        // hold the ranges they replace, nor how many voices the style has.
        var library = new StyleLibrary();
        var four = library.ValuesOf(StyleLibrary.Palestrina).ToDictionary(v => v.Path, v => v.Shipped);
        var five = library.ValuesOf(Five).ToDictionary(v => v.Path, v => v.Shipped);
        Assert.All(five.Keys.Except(four.Keys), p => Assert.StartsWith("VoiceRangeProfile/RangesByPlace/", p));
        Assert.Equal(4 * 3 * 9, five.Keys.Except(four.Keys).Count());
        Assert.Equal(5 * 3 * 9, library.ValuesOf(Six).Select(v => v.Path).Except(four.Keys).Count());
        Assert.All(four.Keys.Except(five.Keys), p => Assert.True(
            p is "FreeVoicesAbove" or "FreeVoicesBelow" || p.StartsWith("VoiceRangeProfile/", StringComparison.Ordinal), p));
        Assert.Contains("VoiceRangeProfile/Spans/Tenor/1", five.Keys);
        Assert.Contains("VoiceRangeProfile/RangesByPlace/SecondVoiceFromTheTop/Span/9", five.Keys);
    }

    [Fact]
    public void AChangeMadeInOneOfTheThree_IsInForceInThatOneAlone()
    {
        var library = new StyleLibrary();
        double PeakOf(string label) => library.Effective(StyleSettingsPresets.ShippedFor(label)!).MelodicProfile!.PeakRetouchPrice;
        double TriadOf(string style) => library.Effective("Dorian", ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian", style), style).IncompleteTriadPrice;
        double peak = PeakOf(StyleLibrary.Palestrina), triad = TriadOf(StyleLibrary.Palestrina);

        Assert.Null(library.Change(StyleLibrary.Palestrina, Peak, peak + 15));
        Assert.Null(library.Change(StyleLibrary.Palestrina, Triad, triad + 100));
        Assert.Equal((peak + 15, triad + 100), (PeakOf(StyleLibrary.Palestrina), TriadOf(StyleLibrary.Palestrina)));
        foreach (string style in new[] { Five, Six })
            Assert.Equal((peak, triad), (PeakOf(style), TriadOf(style)));
        Assert.Equal((2, 0, 0), (library.ChangedCount(StyleLibrary.Palestrina), library.ChangedCount(Five), library.ChangedCount(Six)));

        Assert.Null(library.Change(Five, Triad, triad + 400));
        Assert.Equal((triad + 100, triad + 400, triad), (TriadOf(StyleLibrary.Palestrina), TriadOf(Five), TriadOf(Six)));

        // Restore Defaults of one leaves the others as they stand.
        Assert.Equal(1, library.RestoreDefaults(Five));
        Assert.Equal((triad + 100, triad), (TriadOf(StyleLibrary.Palestrina), TriadOf(Five)));
    }

    [Fact]
    public void AnAgentInPalestrinasStyle_ReadsTheStyleForItsNumberOfVoices_AndKeepsTheNamePalestrina()
    {
        Assert.Equal((4, StyleLibrary.Palestrina), (Agent(2, 1).NumberOfVoices, Agent(2, 1).ResolvedStylePreset!.StyleLabel));
        Assert.Equal((5, Five), (Agent(3, 1).NumberOfVoices, Agent(3, 1).ResolvedStylePreset!.StyleLabel));
        Assert.Equal((5, Five), (Agent(2, 2).NumberOfVoices, Agent(2, 2).ResolvedStylePreset!.StyleLabel));
        // Until stage 6 an agent composes five voices at most (FreeVoiceLimits), whatever it asks for.
        Assert.Equal((5, Five), (Agent(4, 1).NumberOfVoices, Agent(4, 1).ResolvedStylePreset!.StyleLabel));
        Assert.Equal(Six, (Agent(4, 1) with { VoicesGivenByTheSystem = 6 }).ResolvedStylePreset!.StyleLabel);
        Assert.Equal((5, Five), (Agent(3, 1, "Roman school").NumberOfVoices, Agent(3, 1, "Roman school").ResolvedStylePreset!.StyleLabel));
        Assert.Equal(StyleLibrary.Lassus, Agent(3, 1, StyleLibrary.Lassus).ResolvedStylePreset!.StyleLabel);

        // The style the agent is judged by, where it may be applied, is Palestrina.
        Assert.Equal(StyleLibrary.Palestrina, AgentStyleRule.StyleOf(Agent(3, 1)));
        Assert.Equal(Five, StoredStyleValues.StyleReadBy(Agent(3, 1)));
        // An agent that sets no number of voices has the style's own four.
        var unset = Agent(0, 0) with { TextureSection = new List<TextureUnitEntry> { new("cf-free-above-below", 1.0) } };
        Assert.Equal((4, StyleLibrary.Palestrina), (unset.NumberOfVoices, unset.ResolvedStylePreset!.StyleLabel));
        // An agent saved with no style reads the technique's values of Palestrina, by the number of voices.
        var none = Agent(3, 1) with { StyleLabel = null, UsesStylePresets = null };
        Assert.Null(none.ResolvedStylePreset);
        Assert.Equal((Five, Five), (StoredStyleValues.TechniqueStyleOf(none), StoredStyleValues.StyleReadBy(none)));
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
        record.StyleName = StyleLibrary.Palestrina;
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
    public void AValueSetForFiveVoices_ChangesAPieceOfFive_AndNotAPieceOfFour_AndThePieceKeepsIt()
    {
        var library = StyleLibrary.Current;
        const string path = "ByLengthPitchTogether/AllModes/CompleteTriadStrength";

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
        Assert.Equal((StyleLibrary.Palestrina, StyleLibrary.Palestrina), (four.Record.Style, five.Record.Style));
        Assert.DoesNotContain(four.Record.StyleValues!.Keys, p => p.StartsWith("VoiceRangeProfile/RangesByPlace/", StringComparison.Ordinal));
        Assert.Contains("VoiceRangeProfile/RangesByPlace/HighestVoice/Span/1", five.Record.StyleValues!.Keys);
        try
        {
            Assert.Null(library.Change(Five, path, 3000));
            var changed = Compose(3);
            Assert.NotEqual(five.Notes, changed.Notes);
            Assert.Equal(new[] { path }, changed.Record.StyleValuesChanged.Select(v => v.Path));
            Assert.Equal(four.Notes, Compose(2).Notes);
        }
        finally
        {
            library.RestoreDefaults(Five);
        }
    }
}

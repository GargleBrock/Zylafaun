using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C204 (2026-12-24): Gesualdo is a style with values of his own, begun as copies of Lassus's;
/// some are fitted to his five-voice madrigals, provisionally. An agent whose style is Gesualdo is
/// composed from Gesualdo's values and from none that are Palestrina's alone; given Lassus's values it
/// composes Lassus's piece.
/// </summary>
public class GesualdoStyleTests
{
    private readonly ITestOutputHelper _output;
    public GesualdoStyleTests(ITestOutputHelper output) => _output = output;

    private static readonly long Crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

    // ── The values ───────────────────────────────────────────────────────────────

    /// <summary>The values fitted to Gesualdo (provisional, 2026-12-24): the only ones in which he
    /// differs from Lassus as shipped. A value fitted later joins this list.</summary>
    private static IReadOnlyDictionary<string, double> FittedToGesualdo()
    {
        const string all = "ByLengthPitchTogether/AllModes/";
        var fitted = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            [all + "SectionLengthAimedAtMeasures"] = 6,
            [all + "ShortestSectionMeasures"] = 5,
            [all + "LongestSectionMeasures"] = 9,
            [all + "FullStopAtSectionEndShare"] = 0.8,
            [all + "FullStopLengthWeights/A semibreve"] = 1,
            [all + "FullStopLengthWeights/A breve"] = 0,
            [all + "RestAfterFullStopWeights/A minim"] = 1,
            [all + "RestAfterFullStopWeights/A semibreve"] = 0,
            [all + "Tempo"] = 90,
            [all + "ChromaticTurnAtFullStopShare"] = 0.6,
            // The three paces of his Books V and VI (fifteenth amendment), and how they follow one another.
            [all + "SectionPaceWeights/Slow"] = 35,
            [all + "SectionPaceWeights/In crotchets"] = 29,
            [all + "SectionPaceWeights/With quavers"] = 36,
            [all + "PaceChangeShare"] = 0.6,
            [all + "PieceBeginsSlowShare"] = 0.8,
            [all + "SlowMeasuresAtTheEnd"] = 4,
            [all + "OneQuaverShare"] = 1,
            [all + "TwoQuaversShare"] = 0.3,
            [all + "QuaverRunsPerHundredCrotchets"] = 10,
            [all + "AnsweredRunShare"] = 0.51,
            [all + "RunAnswersTogetherShare"] = 0.6,
            [all + "BackAndForthBesideRunWeight"] = 0.2,
            [all + "ChromaticSuccessionsPerHundredCrotchets"] = 16,
            [all + "RepeatedQuaverShare"] = 0.3,
            [all + "DissonantQuaverShare"] = 0.15,
            [all + "SemiquaverShare"] = 0.3,
            // The figures with quick notes his voices take from one another (twentieth amendment).
            [all + "QuickFigurePointsPerHundredCrotchets"] = 10,
            [all + "QuickFigureTogetherShare"] = 0.6,
            [all + "QuickFigureAfterRestShare"] = 0.33,
            [all + "QuickFigureReturnShare"] = 0.5,
            // How often the user's own figures are written, once one has a weight (twenty-fifth amendment).
            [all + "EnteredOrnamentsPerHundredCrotchets"] = 3,
            [all + "EnteredVoiceToVoicePassagesPerHundredCrotchets"] = 3,
            [all + "SeamRestRate"] = 0.6,
            [all + "VoiceCrossingPrice"] = 300,
            [all + "MinorTriadPrice"] = 500,
            [all + "InflectedReturnRefused"] = 0,
            ["SonorityProfile/ThirdInLowestVoicePrice"] = PalestrinaCorpusProfiles.Sonority.ThirdInLowestVoicePrice,
            ["SonorityProfile/OtherFormStraightAfterRefused"] = 0,
            ["SonorityProfile/LastSonorityUnplannedMajorThirdRefused"] = 0,
            ["SonorityProfile/LastSonorityUnplannedMajorThirdPrice"] = 0,
            // His cadences fitted again (twenty-third amendment), with the lowest voice held under the suspension.
            ["CadenceProfile/SuspensionAtAFullStopShare"] = 0.25,
            ["CadenceProfile/FullCadenceShareOnTheFinal"] = 0.35,
            ["CadenceProfile/FullCadenceShareOnOtherDegrees"] = 0.9,
            ["CadenceProfile/LowestVoiceStepsDownUnderTheSuspensionShare"] = 0.6,
            ["CadenceProfile/QuaversAtTheResolutionShare"] = 0.1,
            ["CadenceProfile/LastSonorityMajorThirdDorian"] = 1,
            ["CadenceProfile/LastSonorityMajorThirdLydian"] = 1,
            ["CadenceProfile/LastSonorityMajorThirdMixolydian"] = 1,
            ["CadenceProfile/LastSonorityMajorThirdAeolian"] = 1,
            ["CadenceProfile/LastSonorityMajorThirdIonian"] = 1,
            // C207 first amendment: his high points. C206's cadence rule is not measured in his
            // madrigals and is off.
            ["MelodicProfile/TopVoiceCeilingOnceShare"] = 0.23,
            ["MelodicProfile/HighestNoteLeftByLeapPrice"] = 0,
            ["MelodicProfile/PhraseBeginsOnItsHighPointShare"] = 0.33,
            ["MelodicProfile/TopCeilingRetouchPrice"] = 100,
            ["CadenceProfile/TopVoiceClosesOnItsHighestNoteShare"] = 1,
            ["ImitationProfile/PairedOpeningShare"] = 0.15,
            // His imitation (nineteenth amendment): how a soggetto is tried, moved and answered.
            ["ImitationProfile/StatementsMovedToAnotherPitch"] = 1,
            ["ImitationProfile/StatementsAtOtherIntervalsShare"] = 0.54,
            ["ImitationProfile/StatementsAfterARestShare"] = 1,
            ["ImitationProfile/EntryOctaveWeight"] = 218,
            ["ImitationProfile/EntryFourthWeight"] = 212,
            ["ImitationProfile/EntryFifthWeight"] = 333,
            ["ImitationProfile/EntryOtherIntervalWeight"] = 878,
            ["ImitationProfile/EntryDistanceDrawnForEachAnswer"] = 1,
            ["ImitationProfile/SoggettoDesignsTried"] = 40,
            ["ImitationProfile/PointEntersAtBarMiddleShare"] = 0.51,
            ["ImitationProfile/AnswerFirstNoteChangedShare"] = 0.08,
            ["ImitationProfile/SoggettoCarriedOnShare"] = 0.4,
            ["RuleWeightSettings/cross-relation"] = 25,
        };
        foreach (var (path, figures) in new[]
        {
            ("PeakPositionShares", new[] { 37.7, 11.5, 7.4, 8.4, 7.7, 8.5, 5.2, 5.8, 2.4, 5.3 }),
            ("OtherPhrasesStepsBelowTheHighestShares", new[] { 45.1, 25.6, 14.9, 9.4, 3.6, 1.4 }),
            ("HighestNoteInMorePhrasesShares", new[] { 15.9, 14, 9.3, 9.3, 6.5, 5.6, 12.1 }),
        })
            for (int i = 0; i < figures.Length; i++) fitted[$"MelodicProfile/{path}/{i + 1}"] = figures[i];
        // The tables of his imitation; a figure that is the same as Lassus's is no difference.
        var lassussImitation = new StyleLibrary().ValuesOf(StyleLibrary.Lassus)
            .Where(v => v.Path.StartsWith("ImitationProfile/", StringComparison.Ordinal)).ToDictionary(v => v.Path, v => Convert.ToDouble(v.Shipped));
        foreach (var (table, figures) in new[]
        {
            ("EntryLagWeights", new[] { 900, 120, 40, 40, 20, 20 }), ("EntryHalfLagWeights", new[] { 900, 20, 20, 10, 10, 10 }),
            ("VoicesStatingWeights/FourVoices", new[] { 1000, 350, 150 }), ("VoicesStatingWeights/FiveVoices", new[] { 443, 192, 98, 74 }),
            ("RestBeforeEntryWeights/FourVoices", new[] { 2700, 1566, 952, 768, 614, 396, 393, 272, 159, 94, 119, 126, 71, 98, 34, 51, 30, 33, 27, 43, 0, 18, 0, 28 }),
            ("RestBeforeEntryWeights/FiveVoices", new[] { 778, 453, 268, 218, 173, 113, 107, 76, 45, 27, 35, 35, 21, 28, 10, 15, 8, 10, 8, 12, 0, 5, 0, 8 }),
        })
            for (int i = 0; i < figures.Length; i++)
                if (lassussImitation[$"ImitationProfile/{table}/{i + 1}"] != figures[i]) fitted[$"ImitationProfile/{table}/{i + 1}"] = figures[i];
        foreach (var (rhythm, atStart, atMiddle) in new[]
        {
            ("SemibreveThreeMinims", 50, 0), ("FourMinims", 5, 114), ("SemibreveTwoMinimsSemibreve", 70, 14), ("TwoSemibrevesTwoMinims", 0, 0),
            ("FourSemibreves", 8, 0), ("TwoMinimsSemibreveMinim", 55, 5), ("ThreeSemibrevesMinim", 22, 0), ("TwoMinimsTwoSemibreves", 7, 4),
            ("DottedMinimCrotchetTwoMinims", 1, 14), ("DottedMinimThreeCrotchets", 0, 3), ("MinimDottedMinimCrotchetMinim", 3, 90),
            ("ThreeMinimsSemibreve", 31, 158), ("MinimSemibreveTwoMinims", 8, 8), ("MinimTwoCrotchetsMinim", 80, 8), ("TwoMinimsTwoCrotchets", 23, 6),
            ("ThreeMinimsDottedMinim", 1, 17), ("SemibreveMinimSemibreveMinim", 0, 18), ("SemibreveMinimDottedMinimCrotchet", 0, 1),
        })
            foreach (var (table, weight) in new[] { ("HeadRhythmWeights/", atStart), ("HeadRhythmWeightsFromBarMiddle/", atMiddle) })
                if (lassussImitation["ImitationProfile/" + table + rhythm] != weight) fitted["ImitationProfile/" + table + rhythm] = weight;
        // The runs of quick notes (fourth amendment): his shapes, how often each passes from voice to
        // voice, and how soon.
        foreach (var (shape, weight) in QuaverRunShapes.Gesualdos) fitted[all + "QuaverRunShapeWeights/" + shape] = weight;
        // The kinds of chromatic succession of his Books V and VI (ninth amendment).
        foreach (var (kind, weight) in ChromaticSuccessions.Gesualdos) fitted[all + "ChromaticSuccessionWeights/" + kind] = weight;
        // The half-step slides of two voices, by the triad arrived at (seventeenth amendment).
        fitted[all + "HalfStepSlidesPerHundredCrotchets"] = 0.8;
        foreach (var (name, weight) in AlteredTriads.GesualdosSlides) fitted[all + "HalfStepSlideWeights/" + name] = weight;
        // The triads he alters, how long they last and in what music (fifteenth amendment). A figure that is 1
        // is the other styles' too.
        foreach (var (name, table) in new[]
        {
            ("AlteredTriadWeights", AlteredTriads.Gesualdos), ("FirstTriadLengthWeights", AlteredTriads.GesualdosFirstLengths),
            ("SecondTriadLengthWeights", AlteredTriads.GesualdosSecondLengths), ("ChromaticWritingByPaceWeights", AlteredTriads.GesualdosByPace),
            ("ChromaticWritingNearCadenceShares", AlteredTriads.GesualdosNearCadences),   // eighteenth amendment
        })
            foreach (var (entry, weight) in table)
                if (weight != 1) fitted[all + name + "/" + entry] = weight;
        foreach (var (weight, i) in new double[] { 172, 73, 59, 28, 27, 33 }.Select((w, i) => (w, i))) fitted[all + $"RunAnswerCountWeights/{i + 1}"] = weight;
        foreach (var (weight, i) in new double[] { 11, 33, 4, 9, 3, 4, 2, 3 }.Select((w, i) => (w, i))) fitted[all + $"RunAnswerDelayWeights/{i + 1}"] = weight;
        foreach (var (table, weights) in new[]
        {
            ("QuickFigureStatementCountWeights", new[] { 20, 40, 60, 60, 60, 60, 60.0 }), ("QuickFigureDelayWeights", new[] { 12, 19, 7, 10, 4, 7, 2, 5.0 }),
            ("QuickFigureNoteCountWeights", new[] { 0.3, 0.5, 1, 4, 12, 25 }),
        })
            for (int i = 0; i < weights.Length; i++) fitted[all + $"{table}/{i + 1}"] = weights[i];
        foreach (var (table, names, weights) in new[]
        {
            ("QuickFigureRhythmWeights", QuickFigures.Rhythms, new[] { 36, 30, 32, 6.0 }), ("QuickFigureMelodyWeights", QuickFigures.Melodies, new[] { 13, 11, 17, 30, 45, 20.0 }),
            ("QuickFigureEntryIntervalWeights", QuickFigures.Intervals, new[] { 18, 31, 29, 22.0 }),
        })
            foreach (var (name, weight) in names.Zip(weights)) fitted[all + table + "/" + name] = weight;
        // By mode: Lassus's value of the mode, shifted alike in every mode.
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
        {
            var lassuss = ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Lassus);
            foreach (var (voice, move, shift) in new[] { (1, 1, 15), (2, 1, 15), (3, 1, 15), (1, 3, -40), (1, 4, -40), (2, 3, -40), (3, 3, -40) })
                fitted[$"ByLengthPitchTogether/{mode}/MovePricesByVoice/{voice}/{move}"] = lassuss.MovePricesByVoice[voice - 1][move - 1] + shift;
        }
        return fitted;
    }

    [Fact]
    public void GesualdoHoldsEveryValueLassusHolds_InObjectsOfHisOwn_AndDiffersInTheFittedOnesOnly()
    {
        var library = new StyleLibrary();
        var lassuss = library.ValuesOf(StyleLibrary.Lassus);
        var his = library.ValuesOf(StyleLibrary.Gesualdo);
        Assert.Equal(lassuss.Select(v => (v.Path, v.Kind)), his.Select(v => (v.Path, v.Kind)));
        var differing = lassuss.Zip(his).Where(p => !Equals(p.First.Shipped, p.Second.Shipped))
            .OrderBy(p => p.Second.Path, StringComparer.Ordinal).Select(p => (p.Second.Path, Convert.ToDouble(p.Second.Shipped))).ToList();
        foreach (var (path, value) in differing) _output.WriteLine($"{path} = {value}");
        Assert.Equal(FittedToGesualdo().OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => (v.Key, v.Value)), differing);
        Assert.All(his, v => Assert.False(v.Changed));
        Assert.Equal(StyleLibrary.Gesualdo, library.SettingsOwnerOf(StyleLibrary.Gesualdo));

        var gesualdo = StyleSettingsPresets.ShippedFor(StyleLibrary.Gesualdo)!;
        var lassus = StyleSettingsPresets.ShippedFor(StyleLibrary.Lassus)!;
        Assert.NotSame(lassus.RuleWeightSettings, gesualdo.RuleWeightSettings);
        Assert.NotSame(lassus.RefusedDevices, gesualdo.RefusedDevices);
        Assert.NotSame(lassus.MelodicProfile, gesualdo.MelodicProfile);
        Assert.NotSame(lassus.RhythmProfile, gesualdo.RhythmProfile);
        Assert.NotSame(lassus.CadenceProfile, gesualdo.CadenceProfile);
        Assert.NotSame(lassus.SonorityProfile, gesualdo.SonorityProfile);
        Assert.NotSame(lassus.TextureProfile, gesualdo.TextureProfile);
        Assert.NotSame(lassus.ImitationProfile, gesualdo.ImitationProfile);
        Assert.NotSame(lassus.RunProfile, gesualdo.RunProfile);
        Assert.NotSame(lassus.VoiceRangeProfile, gesualdo.VoiceRangeProfile);
        Assert.NotSame(lassus.FormProfile, gesualdo.FormProfile);
        Assert.NotSame(lassus.CadenceProfile!.LastCloseProcedures, gesualdo.CadenceProfile!.LastCloseProcedures);
        Assert.NotSame(lassus.CadenceProfile.LastBassWaysDorian, gesualdo.CadenceProfile.LastBassWaysDorian);
        Assert.NotSame(lassus.ImitationProfile!.EntryLagWeights, gesualdo.ImitationProfile!.EntryLagWeights);
        Assert.NotSame(lassus.ImitationProfile.EntryHalfLagWeights, gesualdo.ImitationProfile.EntryHalfLagWeights);
        Assert.NotSame(lassus.VoiceRangeProfile!.RangesByMode, gesualdo.VoiceRangeProfile!.RangesByMode);
        Assert.NotSame(lassus.FormProfile!.PointLengthWeights, gesualdo.FormProfile!.PointLengthWeights);
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            Assert.NotSame(ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Lassus),
                ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Gesualdo));
        // Written florid, as Lassus is; no label of the wheel; his own cadence degrees.
        Assert.Equal(StyleFloridShapeChooser.ByStyle[StyleLibrary.Lassus], StyleFloridShapeChooser.ByStyle[StyleLibrary.Gesualdo]);
        Assert.DoesNotContain(StyleLibrary.Gesualdo, StyleSettingsPresets.PresetLabels);
        Assert.Same(CadenceDegreeDraw.Gesualdo, CadenceDegreeDraw.DegreesFor("Phrygian", StyleLibrary.Gesualdo));
        Assert.Equal(100.0, CadenceDegreeDraw.Gesualdo.Sum(), 6);
    }

    /// <summary>Gesualdo starts from Lassus, who starts from Palestrina: a value all three ship alike
    /// follows a change of Palestrina's through Lassus, and a change of Lassus's; his own change is his
    /// alone.</summary>
    [Fact]
    public void AnUnchangedValueFollowsLassus_AndThroughHimPalestrina()
    {
        const string peak = "MelodicProfile/PeakRetouchPrice", triad = "ByLengthPitchTogether/AllModes/IncompleteTriadPrice";
        var library = new StyleLibrary();
        double PeakOf(string label) => library.Effective(StyleSettingsPresets.ShippedFor(label)!).MelodicProfile!.PeakRetouchPrice;
        double TriadOf(string style) => library.Effective("Dorian", ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian", style), style).IncompleteTriadPrice;

        Assert.Null(library.Change(StyleLibrary.Palestrina, peak, 45));
        Assert.Null(library.Change(StyleLibrary.Palestrina, triad, 700));
        Assert.Equal((45.0, 45.0), (PeakOf(StyleLibrary.Lassus), PeakOf(StyleLibrary.Gesualdo)));
        Assert.Equal((700.0, 700.0), (TriadOf(StyleLibrary.Lassus), TriadOf(StyleLibrary.Gesualdo)));
        Assert.Equal(0, library.ChangedCount(StyleLibrary.Gesualdo));

        // Lassus's own change is followed in place of Palestrina's.
        Assert.Null(library.Change(StyleLibrary.Lassus, triad, 1200));
        Assert.Equal((700.0, 1200.0, 1200.0), (TriadOf(StyleLibrary.Palestrina), TriadOf(StyleLibrary.Lassus), TriadOf(StyleLibrary.Gesualdo)));

        // His own change is his alone.
        Assert.Null(library.Change(StyleLibrary.Gesualdo, triad, 300));
        Assert.Equal((700.0, 1200.0, 300.0), (TriadOf(StyleLibrary.Palestrina), TriadOf(StyleLibrary.Lassus), TriadOf(StyleLibrary.Gesualdo)));
        Assert.Equal(1, library.RestoreDefaults(StyleLibrary.Gesualdo));
        Assert.Equal(1200.0, TriadOf(StyleLibrary.Gesualdo));

        // A value fitted to Gesualdo follows no change of Lassus's or Palestrina's.
        const string stops = "ByLengthPitchTogether/AllModes/FullStopAtSectionEndShare";
        Assert.Null(library.Change(StyleLibrary.Palestrina, stops, 0.3));
        Assert.Null(library.Change(StyleLibrary.Lassus, stops, 0.2));
        Assert.Equal(0.8, library.ValuesOf(StyleLibrary.Gesualdo).Single(v => v.Path == stops).Current);
    }

    // ── The piece ────────────────────────────────────────────────────────────────

    private static CounterpointStyleAgentDefinition Agent(string style, WritingTechnique technique) =>
        CounterpointStyleAgentDefinition.CreateNew(
            "Gesualdo style test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
            StyleLabel = style,
            StyleYear = 1600,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = technique },
        };

    /// <summary>A melody in D Dorian, two phrases with a bar's rest between them (lengths in crotchets).</summary>
    private static MelodyAsset Melody()
    {
        (int Pitch, int Crotchets)[] notes =
        {
            (62, 2), (65, 2), (67, 2), (69, 2), (69, 1), (67, 1), (65, 2), (64, 2), (65, 1), (67, 1),
            (69, 2), (67, 2), (65, 2), (64, 2), (62, 4), (-1, 4),
            (69, 2), (72, 2), (71, 2), (69, 2), (67, 2), (65, 2), (64, 2), (65, 2), (67, 2), (65, 2), (64, 4), (62, 4),
        };
        var events = new List<VoiceEvent>();
        long at = 0;
        foreach (var (pitch, crotchets) in notes)
        {
            if (pitch >= 0) events.Add(new VoiceEvent(at, crotchets * Crotchet, pitch));
            at += crotchets * Crotchet;
        }
        return CounterpointAgentApplication.MelodyAssetOf(events, (ulong)at,
            CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Dorian, ModeAmbitus.Authentic, 2), "Gesualdo test melody");
    }

    /// <summary>The piece an agent in <paramref name="style"/> writes, note by note as text (or why
    /// none was written), and the names of Palestrina's own values read while it was written.</summary>
    private static (string Piece, bool Written, List<string> PalestrinasRead) Compose(string style, WritingTechnique technique, long seed)
    {
        var agent = Agent(style, technique);
        var read = new HashSet<string>(StringComparer.Ordinal);
        PalestrinaValueReads.Probe = name => { lock (read) read.Add(name); };
        try
        {
            var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                agent, seed, GivenMelody: Melody(), Commissioner: new GregorianCantusFirmusCommissioner(),
                TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false), CaptureAnnotations: false));
            string piece = result is { Success: true, Piece: { } p }
                ? string.Join("\n", p.Voices.Select(v => v.Name + ": " + Notes(v.Events)).Append("Cantus: " + Notes(p.CantusFirmus)))
                : "not written: " + result.Message;
            return (piece, result.Success, read.OrderBy(n => n, StringComparer.Ordinal).ToList());
        }
        finally
        {
            PalestrinaValueReads.Probe = null;
        }

        static string Notes(IEnumerable<VoiceEvent> events) =>
            string.Join(" ", events.Select(e => $"{e.Pitch}@{e.StartChronons / (double)Crotchet:0.##}+{e.LengthChronons / (double)Crotchet:0.##}"));
    }

    /// <summary>THE GUARD. The values fitted to Gesualdo are set back to Lassus's, so that under the
    /// technique that reads only values of the library the two pieces must be the same note for note:
    /// a value of Gesualdo's that does not reach the composing code, or reaches it by another way than
    /// Lassus's, shows as a difference. Under both techniques a Gesualdo piece reads no value that is
    /// Palestrina's alone. (Under By length pitch together his cadence degrees are a table of his own
    /// in the code, so the pieces differ there.)</summary>
    [Theory]
    [InlineData(WritingTechnique.ByRhythmFigureFirst, new long[] { 1, 4 }, true)]
    [InlineData(WritingTechnique.ByLengthPitchTogether, new long[] { 1, 3 }, false)]
    public void GivenLassussValues_AGesualdoPieceIsLassuss_AndReadsNoValueThatIsPalestrinasAlone(
        WritingTechnique technique, long[] seeds, bool sameNotes)
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var inForce = StyleLibrary.Current.ValuesOf(StyleLibrary.Lassus).ToDictionary(v => v.Path, v => v.Current);
            foreach (string path in FittedToGesualdo().Keys)
                Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, path, inForce[path]));
            foreach (long seed in seeds)
            {
                var lassus = Compose(StyleLibrary.Lassus, technique, seed);
                var gesualdo = Compose(StyleLibrary.Gesualdo, technique, seed);
                Assert.True(lassus.Written, lassus.Piece);
                Assert.True(gesualdo.Written, gesualdo.Piece);
                if (sameNotes) Assert.Equal(lassus.Piece, gesualdo.Piece);
                Assert.Empty(gesualdo.PalestrinasRead);
                _output.WriteLine($"{technique}, seed {seed}: Gesualdo read " + string.Join(", ", gesualdo.PalestrinasRead));
            }
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Gesualdo);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 second amendment: QUAVERS. A Gesualdo piece in D Dorian (seed 1) has quavers
    /// written into it, more than one note in forty; every quaver stands on a quaver's place and the
    /// voices have no gap and no overlap that the piece without quavers does not have. With their
    /// shares at 0, or with every section slow, none is written, and the piece's notes are those of the piece with
    /// quavers before they were written: the composing is not changed by them. A Lassus piece has only
    /// the quavers of ruling C200, at cadences.</summary>
    [Fact]
    public void AGesualdoPieceHasQuavers_AndNotWhereTheValueIsZero()
    {
        var planBefore = CounterpointPlanSettings.Current;
        const string shares = "ByLengthPitchTogether/AllModes/";
        long quaver = Crotchet / 2, least = Crotchet / 4;
        (bool Written, int Groups, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            int groups = -1;
            MultiVoiceComposer.ProbeQuavers = q => groups = q.Groups;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), 1, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, groups, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeQuavers = null;
            }
        }
        try
        {
            // Every section with quavers (fifteenth amendment), and no runs, which take the place of composed
            // notes (fourth amendment): the smaller groups alone, all of them written.
            void Set(string value, double to) => Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, shares + value, to));
            Set("SectionPaceWeights/Slow", 0); Set("SectionPaceWeights/In crotchets", 0); Set("PieceBeginsSlowShare", 0);
            Set("SemiquaverShare", 1); Set("QuaverRunsPerHundredCrotchets", 0); Set("ChromaticSuccessionsPerHundredCrotchets", 0);
            // Nor the closing passage sung again: which passage that is depends on the finished notes, the quavers among them.
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, "CadenceProfile/ClosingRepetitionShare", 0.0));
            var gesualdo = Compose(StyleLibrary.Gesualdo);
            Assert.True(gesualdo.Written);
            Assert.True(gesualdo.Groups >= 8, $"only {gesualdo.Groups} group(s) of quavers were written");
            var all = gesualdo.Voices.SelectMany(v => v).ToList();
            int quavers = all.Count(e => e.LengthChronons <= quaver);
            Assert.True(quavers * 40 > all.Count, $"{quavers} quavers and semiquavers of {all.Count} notes");
            Assert.All(all, e => Assert.True(e.LengthChronons >= least && e.StartChronons % least == 0));
            _output.WriteLine($"{gesualdo.Groups} groups; {quavers} quavers and semiquavers of {all.Count} notes");

            foreach (string kind in new[] { "OneQuaverShare", "TwoQuaversShare", "FourQuaversShare", "RepeatedQuaverShare" }) Set(kind, 0);
            var without = Compose(StyleLibrary.Gesualdo);
            Assert.True(without.Written);
            Assert.Equal(-1, without.Groups);   // the writing is not called
            // The piece with quavers holds every note of the piece without, at its place and pitch.
            for (int v = 0; v < without.Voices.Count; v++)
                foreach (var e in without.Voices[v])
                    Assert.Contains(gesualdo.Voices[v], w => w.StartChronons == e.StartChronons && w.Pitch == e.Pitch);
            // And no voice has a gap or an overlap the piece without quavers does not have.
            for (int v = 0; v < without.Voices.Count; v++)
            {
                long Sung(List<VoiceEvent> line) => line.Sum(e => e.LengthChronons);
                Assert.Equal(Sung(without.Voices[v]), Sung(gesualdo.Voices[v]));
                for (int i = 0; i + 1 < gesualdo.Voices[v].Count; i++)
                    Assert.True(gesualdo.Voices[v][i].StartChronons + gesualdo.Voices[v][i].LengthChronons <= gesualdo.Voices[v][i + 1].StartChronons);
            }

            // Every section slow: nothing is written, whatever the shares, and the piece has only the quavers of
            // ruling C200, two at a cadence's resolution.
            Set("OneQuaverShare", 1); Set("TwoQuaversShare", 1);
            Set("SectionPaceWeights/Slow", 1); Set("SectionPaceWeights/With quavers", 0);
            var slow = Compose(StyleLibrary.Gesualdo);
            Assert.True(slow.Written);
            Assert.Equal(-1, slow.Groups);
            Assert.True(slow.Voices.SelectMany(v => v).Count(e => e.LengthChronons <= quaver) <= 8);

            var lassus = Compose(StyleLibrary.Lassus);
            Assert.True(lassus.Written);
            Assert.Equal(-1, lassus.Groups);
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Gesualdo);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 third amendment: SECTIONS AT HALF THE NOTE VALUES. A Gesualdo piece in D
    /// Dorian (seed 1), with no quavers written so that the halving stands alone: some of its sections
    /// are halved, and it is then the piece composed without halving, note for note in every voice, with
    /// each note no later, no longer and no less than half as long; it is shorter, and it has quavers
    /// where the other has crotchets. A Lassus piece has no halved section.</summary>
    [Fact]
    public void AGesualdoPieceHasSectionsAtHalfTheNoteValues_TheSameNotesHalfAsLong()
    {
        var planBefore = CounterpointPlanSettings.Current;
        const string all = "ByLengthPitchTogether/AllModes/";
        long quaver = Crotchet / 2;
        (bool Written, int Halved, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            int halved = -1;
            MultiVoiceComposer.ProbeHalvedSections = h => halved = h;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), 1, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, halved, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeHalvedSections = null;
            }
        }
        try
        {
            // Nor any triad altered (ninth amendment): how many depends on how long the piece sounds.
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, all + "ChromaticSuccessionsPerHundredCrotchets", 0.0));
            // Every section with quavers, but none written.
            foreach (string value in new[] { "SectionPaceWeights/Slow", "SectionPaceWeights/In crotchets", "PieceBeginsSlowShare", "SemiquaverShare",
                "OneQuaverShare", "TwoQuaversShare", "RepeatedQuaverShare", "QuaverRunsPerHundredCrotchets", "QuickFigurePointsPerHundredCrotchets" })
                Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, all + value, 0.0));
            var halved = Compose(StyleLibrary.Gesualdo);
            Assert.True(halved.Written);
            Assert.True(halved.Halved >= 3, $"only {halved.Halved} section(s) were halved");

            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, all + "SectionPaceWeights/With quavers", 0.0));
            var plain = Compose(StyleLibrary.Gesualdo);
            Assert.True(plain.Written);
            Assert.Equal(0, plain.Halved);

            Assert.Equal(plain.Voices.Count, halved.Voices.Count);
            long End(List<List<VoiceEvent>> voices) => voices.SelectMany(v => v).Max(e => e.StartChronons + e.LengthChronons);
            Assert.True(End(halved.Voices) < End(plain.Voices));
            Assert.Equal(0, End(halved.Voices) % (4 * Crotchet));   // whole measures still
            for (int v = 0; v < plain.Voices.Count; v++)
            {
                Assert.Equal(plain.Voices[v].Select(e => e.Pitch), halved.Voices[v].Select(e => e.Pitch));
                for (int i = 0; i < plain.Voices[v].Count; i++)
                {
                    VoiceEvent was = plain.Voices[v][i], now = halved.Voices[v][i];
                    Assert.True(now.StartChronons <= was.StartChronons);
                    Assert.True(now.LengthChronons <= was.LengthChronons && 2 * now.LengthChronons >= was.LengthChronons);
                }
            }
            int Quavers(List<List<VoiceEvent>> voices) => voices.SelectMany(v => v).Count(e => e.LengthChronons == quaver);
            Assert.True(Quavers(halved.Voices) > Quavers(plain.Voices) + 20);
            _output.WriteLine($"{halved.Halved} sections halved; {End(plain.Voices) / (4 * Crotchet)} measures become {End(halved.Voices) / (4 * Crotchet)}; "
                + $"{Quavers(halved.Voices)} quavers ({Quavers(plain.Voices)} as composed)");

            var lassus = Compose(StyleLibrary.Lassus);
            Assert.True(lassus.Written);
            Assert.Equal(0, lassus.Halved);
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Gesualdo);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 ninth amendment: CHROMATIC SUCCESSIONS OF TRIADS. A Gesualdo piece in D Dorian
    /// (seed 1) holds them at about the rate of his Books V and VI; with the value at 0 no triad is
    /// altered, and in a Lassus piece none is. Taken alone, without quick notes: every note keeps its
    /// place and is a semitone from the composed one at most.</summary>
    [Fact]
    public void AGesualdoPieceHasChromaticSuccessionsOfTriads_AndNotWhereTheValueIsZero()
    {
        var planBefore = CounterpointPlanSettings.Current;
        const string all = "ByLengthPitchTogether/AllModes/";
        (bool Written, List<AlteredTriad>? Altered, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            List<AlteredTriad>? altered = null;
            MultiVoiceComposer.ProbeChromaticTriads = t => altered = t;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), 1, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, altered, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeChromaticTriads = null;
            }
        }
        double PerHundredCrotchets(List<List<VoiceEvent>> voices)
        {
            var triads = ChromaticTriadWriting.Triads(voices, new[] { 0, 2, 4, 5, 7, 9, 11 });
            int chromatic = Enumerable.Range(1, triads.Count - 1).Count(i => triads[i].Follows
                && new ChromaticSuccession(triads[i - 1].Major, (triads[i].Root - triads[i - 1].Root + 12) % 12, triads[i].Major).IsChromatic);
            return 100.0 * chromatic * Crotchet / voices.SelectMany(v => v).Max(e => e.StartChronons + e.LengthChronons);
        }
        try
        {
            foreach (string value in new[] { "SectionPaceWeights/In crotchets", "SectionPaceWeights/With quavers" })
                Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, all + value, 0.0));
            var his = Compose(StyleLibrary.Gesualdo);
            Assert.True(his.Written);
            Assert.True(his.Altered is { Count: >= 10 }, $"{his.Altered?.Count} triads were altered");
            Assert.All(his.Altered!, t => Assert.True(t.End - t.Start >= 2 * Crotchet));   // twelfth amendment: a minim or longer

            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, all + "ChromaticSuccessionsPerHundredCrotchets", 0.0));
            var without = Compose(StyleLibrary.Gesualdo);
            Assert.True(without.Written);
            Assert.Null(without.Altered);   // the writing is not called
            double with = PerHundredCrotchets(his.Voices), composed = PerHundredCrotchets(without.Voices);
            _output.WriteLine($"{his.Altered!.Count} triads altered, {his.Altered.Sum(t => t.NotesAltered)} notes; {with:0.0} chromatic successions in 100 crotchets, {composed:0.0} as composed");
            Assert.InRange(with, 4, 12);
            Assert.True(with > composed + 2);

            // A note moves by a semitone; for the sake of a half-step slide, while a triad is held, now and then by
            // a whole tone or a third (seventeenth amendment).
            int further = 0;
            for (int v = 0; v < without.Voices.Count; v++)
            {
                Assert.Equal(without.Voices[v].Sum(e => e.LengthChronons), his.Voices[v].Sum(e => e.LengthChronons));
                foreach (var e in his.Voices[v])
                {
                    var was = without.Voices[v].Last(w => w.StartChronons <= e.StartChronons);
                    Assert.InRange(Math.Abs(e.Pitch - was.Pitch), 0, 4);
                    if (Math.Abs(e.Pitch - was.Pitch) > 1) further++;
                    Assert.True(e.StartChronons + e.LengthChronons <= was.StartChronons + was.LengthChronons);
                }
            }
            Assert.InRange(further, 0, 6);
            // The last sonority is the composed one.
            Assert.Equal(without.Voices.Select(v => v[^1].Pitch), his.Voices.Select(v => v[^1].Pitch));

            var lassus = Compose(StyleLibrary.Lassus);
            Assert.True(lassus.Written);
            Assert.Null(lassus.Altered);
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Gesualdo);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 twentieth amendment: IMITATION ON QUICK FIGURES. A Gesualdo piece in D Dorian (seed 1) holds passages in
    /// which two voices or more sing one figure with quick notes, and every statement is in the finished piece note for note, at half
    /// the lengths where its section is halved: no triad is altered in it and no smaller group written over it. With the value at 0 there is
    /// none, and a Lassus piece has none.</summary>
    [Fact]
    public void AGesualdoPieceHasQuickFiguresInImitation_AndNotWhereTheValueIsZero() => QuickFiguresInImitation(seed: 1);

    internal void QuickFiguresInImitation(long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        const string value = "ByLengthPitchTogether/AllModes/QuickFigurePointsPerHundredCrotchets";
        (bool Written, List<WrittenRun>? Figures, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            List<WrittenRun>? figures = null;
            MultiVoiceComposer.ProbeQuickFigures = f => figures = f;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                // The piece keeps its cantus voice, the last of the voices composed, apart from the others: a statement may be that voice's.
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => (IReadOnlyList<VoiceEvent>)v.Events).Append(piece.CantusFirmus)
                        .Select(v => v.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, figures, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeQuickFigures = null;
            }
        }
        try
        {
            var his = Compose(StyleLibrary.Gesualdo);
            Assert.True(his.Written);
            var points = his.Figures!.GroupBy(f => f.Passing).ToList();
            _output.WriteLine($"{points.Count} points, {his.Figures!.Count} statements");
            Assert.True(points.Count >= 3);
            Assert.All(points, p => Assert.True(p.Select(s => s.Voice).Distinct().Count() > 1));
            foreach (var s in his.Figures!)
            {
                // The figure's notes in the voice it was written for, one after another: the lengths as sung, and the moves up, down or none.
                long semiquaver = Crotchet / 4;
                var line = his.Voices[s.Voice];
                bool found = Enumerable.Range(0, Math.Max(0, line.Count - s.Shape.Lengths.Length + 1)).Any(i =>
                    Enumerable.Range(0, s.Shape.Lengths.Length).All(k => line[i + k].LengthChronons == s.Shape.Lengths[k] * semiquaver
                        && (k == 0 || line[i + k].StartChronons == line[i + k - 1].StartChronons + line[i + k - 1].LengthChronons
                            && Math.Sign(line[i + k].Pitch - line[i + k - 1].Pitch) == Math.Sign(s.Shape.Moves[k - 1]))));
                Assert.True(found, $"voice {s.Voice + 1}: {string.Join(" ", s.Shape.Lengths)} / {string.Join(" ", s.Shape.Moves)} is not in the finished piece");
            }
            Assert.All(his.Voices.SelectMany(v => v), e => Assert.True(e.LengthChronons >= Crotchet / 4));

            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, value, 0.0));
            var without = Compose(StyleLibrary.Gesualdo);
            Assert.True(without.Written && without.Figures is null or { Count: 0 });
            var lassus = Compose(StyleLibrary.Lassus);
            Assert.True(lassus.Written && lassus.Figures is null or { Count: 0 });
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Gesualdo);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 fourth amendment: RUNS OF QUICK NOTES. A Gesualdo piece in D Dorian (seed 1) holds
    /// runs in his shapes, at about the rate of his madrigals; every one is sung in the finished piece
    /// note for note, at half the lengths where its section is halved; some shapes pass to another
    /// voice. With the value at 0 none is written, and a Lassus piece has none. Taken alone, without the figures of the
    /// twentieth amendment, whose runs count among those asked for.</summary>
    [Fact]
    public void AGesualdoPieceHasRunsInHisShapes_SomeAnsweredByAnotherVoice_AndNotWhereTheValueIsZero()
    {
        var planBefore = CounterpointPlanSettings.Current;
        (bool Written, List<Zylafaun.Services.Generators.Counterpoint.Figures.WrittenRun>? Runs, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            List<Zylafaun.Services.Generators.Counterpoint.Figures.WrittenRun>? runs = null;
            MultiVoiceComposer.ProbeQuaverRuns = r => runs = r;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), 1, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, runs, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeQuaverRuns = null;
            }
        }
        try
        {
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, "ByLengthPitchTogether/AllModes/QuickFigurePointsPerHundredCrotchets", 0.0));
            var gesualdo = Compose(StyleLibrary.Gesualdo);
            Assert.True(gesualdo.Written);
            Assert.NotNull(gesualdo.Runs);
            double crotchets = gesualdo.Voices.SelectMany(v => v).Max(e => e.StartChronons + e.LengthChronons) / (double)Crotchet;
            Assert.InRange(gesualdo.Runs!.Count, 4, 0.1 * crotchets);
            Assert.All(gesualdo.Runs, r => Assert.Contains(r.Shape.Name, QuaverRunShapes.Gesualdos.Keys));
            var passed = gesualdo.Runs.GroupBy(r => r.Passing).Where(g => g.Count() > 1).ToList();
            Assert.NotEmpty(passed);
            Assert.All(passed, g => Assert.True(g.Select(r => r.Voice).Distinct().Count() > 1 && g.Select(r => r.Shape).Distinct().Count() == 1));
            // No voice sings two notes at once, and none sings a note shorter than a semiquaver.
            Assert.All(gesualdo.Voices, line => Assert.All(line.Zip(line.Skip(1)), p => Assert.True(p.First.StartChronons + p.First.LengthChronons <= p.Second.StartChronons)));
            Assert.All(gesualdo.Voices.SelectMany(v => v), e => Assert.True(e.LengthChronons >= Crotchet / 4));
            _output.WriteLine($"{gesualdo.Runs.Count} runs in {crotchets} crotchets, {passed.Count} shapes pass from voice to voice");

            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, "ByLengthPitchTogether/AllModes/QuaverRunsPerHundredCrotchets", 0.0));
            var without = Compose(StyleLibrary.Gesualdo);
            Assert.True(without.Written);
            Assert.Empty(without.Runs!);

            var lassus = Compose(StyleLibrary.Lassus);
            Assert.True(lassus.Written);
            Assert.True(lassus.Runs is null || lassus.Runs.Count == 0);
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Gesualdo);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C207 second amendment (his "Could we try reselecting the high points?"): a piece whose search
    /// is stuck has the Soprano's high points still to come chosen again, and is finished with a plan. The
    /// highest pitches are the same ones, in phrases beside those they were first planned for. Since C204's
    /// nineteenth amendment his pieces are seldom stuck (none of 48); without the statements moved to another
    /// pitch this one is, as before.</summary>
    [Fact]
    public void APieceThatIsStuck_HasItsHighPointsChosenAgain_AndIsFinishedWithThem() => AStuckPiece(seed: 9);

    /// <summary>The seed is chosen by measurement: the piece must be stuck at least once and still be finished. Seed 9 since
    /// ruling C204's twenty-third amendment (2026-12-29); of seeds 1 to 32, 6, 9, 12, 14, 27 and 32 meet what is asserted.</summary>
    internal void AStuckPiece(long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        var stuck = new List<string>(); var plans = new List<int[]?>();
        MultiVoiceComposer.ProbeSeedIncrementTrace = line => { if (line.StartsWith("increment", StringComparison.Ordinal)) stuck.Add(line); };
        MultiVoiceComposer.ProbeHighPoints = (voices, _) => plans.Add(voices.FirstOrDefault(v => v.HighestByPhrase is not null)?.HighestByPhrase!.ToArray());
        try
        {
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, "ImitationProfile/StatementsMovedToAnotherPitch", false));
            var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                Agent(StyleLibrary.Gesualdo, WritingTechnique.ByLengthPitchTogether), seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                Commissioner: new GregorianCantusFirmusCommissioner(),
                TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
            foreach (string line in stuck) _output.WriteLine(line);
            Assert.True(result.Success);
            Assert.NotEmpty(stuck);
            Assert.All(stuck, line => Assert.Contains("high points chosen again", line));
            Assert.Equal(stuck.Count + 1, plans.Count);
            var first = plans[0]!; int highest = first.Max();
            for (int n = 1; n < plans.Count; n++)
            {
                Assert.NotNull(plans[n]);
                Assert.NotEqual(plans[n - 1], plans[n]);
                Assert.Equal(first.OrderBy(h => h), plans[n]!.OrderBy(h => h));
                var places = Enumerable.Range(0, first.Length).ToList();
                Assert.All(places.Where(p => first[p] == highest).Zip(places.Where(p => plans[n]![p] == highest)), p => Assert.InRange(p.Second, p.First - 1, p.First + 1));
            }
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Gesualdo);
            MultiVoiceComposer.ProbeSeedIncrementTrace = null;
            MultiVoiceComposer.ProbeHighPoints = null;
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 first amendment: THE CHROMATIC TURN. A Gesualdo piece in D Dorian (seed 3: five
    /// full stops) has it planned at some of its full stops, and sung: a minim of a major triad, then a
    /// minim of the major triad a major third below it, one voice falling a semitone from the first
    /// triad's major third. With the value at 0 none is planned, and a Lassus piece plans none.</summary>
    [Fact]
    public void AGesualdoPieceTurnsChromaticallyAtSomeFullStops_AndNotWhereTheValueIsZero() => TheChromaticTurn(seed: 6);

    /// <summary>The seed is chosen by measurement, since any change to the pieces moves it. Seed 6 since
    /// ruling C180's eighth amendment of 2026-12-29 (the lowest voice held under a suspension): of seeds 1
    /// to 24, 18 meet what is asserted, and 6, 20, 17 and 24 are composed soonest; seed 8, used from
    /// 2026-12-27, then ran past the time allowed in the ordinary build.</summary>
    internal void TheChromaticTurn(long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        const string share = "ByLengthPitchTogether/AllModes/ChromaticTurnAtFullStopShare";
        (int Turned, bool Written, List<(int Tone, double At)> Falls) Compose(string style)
        {
            int turned = -1;
            MultiVoiceComposer.ProbeChromaticTurns = t => turned = t.Turned;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var falls = new List<(int, double)>();
                if (result is { Success: true, Piece: { } piece })
                    foreach (var voice in piece.Voices)
                    {
                        var notes = voice.Events.OrderBy(e => e.StartChronons).ToList();
                        // A minim falling a semitone to a minim, and a rest after it: a full stop's chord lasts a semibreve
                        // (sixteenth amendment).
                        for (int i = 0; i + 1 < notes.Count; i++)
                            if (notes[i].LengthChronons == 2 * Crotchet && notes[i + 1].LengthChronons == 2 * Crotchet
                                && notes[i + 1].StartChronons == notes[i].StartChronons + 2 * Crotchet
                                && i + 2 < notes.Count && notes[i + 2].StartChronons > notes[i + 1].StartChronons + 2 * Crotchet
                                && notes[i + 1].Pitch == notes[i].Pitch - 1 && notes[i].Pitch % 12 is 1 or 6 or 8 or 3)
                                falls.Add((notes[i].Pitch, notes[i].StartChronons / (double)Crotchet));
                    }
                return (turned, result.Success, falls);
            }
            finally
            {
                MultiVoiceComposer.ProbeChromaticTurns = null;
            }
        }
        try
        {
            // The chromatic writing in the finished piece also lets a minim fall a semitone to a minim (D major, then
            // D minor); without it only the turns do.
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, "ByLengthPitchTogether/AllModes/ChromaticSuccessionsPerHundredCrotchets", 0.0));
            var gesualdo = Compose(StyleLibrary.Gesualdo);
            Assert.True(gesualdo.Written);
            Assert.True(gesualdo.Turned > 0, "no chromatic turn was planned");
            Assert.NotEmpty(gesualdo.Falls);
            _output.WriteLine($"{gesualdo.Turned} turn(s) planned; a sharpened note falls a chromatic semitone at crotchet "
                + string.Join(", ", gesualdo.Falls.Select(f => $"{f.At:0} (from {f.Tone})")));

            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, share, 0.0));
            var without = Compose(StyleLibrary.Gesualdo);
            Assert.True(without.Written);
            Assert.Equal(-1, without.Turned);   // the planner is not called
            Assert.Empty(without.Falls);

            var lassus = Compose(StyleLibrary.Lassus);
            Assert.Equal(-1, lassus.Turned);
            Assert.Empty(lassus.Falls);
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Gesualdo);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>With the values fitted to him a Gesualdo piece is his own, and still reads nothing that
    /// is Palestrina's alone.</summary>
    [Theory]
    [InlineData(WritingTechnique.ByLengthPitchTogether, 1)]
    [InlineData(WritingTechnique.ByRhythmFigureFirst, 2)]
    public void WithHisFittedValues_AGesualdoPieceDiffersFromLassuss(WritingTechnique technique, long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var lassus = Compose(StyleLibrary.Lassus, technique, seed);
            var gesualdo = Compose(StyleLibrary.Gesualdo, technique, seed);
            Assert.True(lassus.Written, lassus.Piece);
            Assert.True(gesualdo.Written, gesualdo.Piece);
            Assert.NotEqual(lassus.Piece, gesualdo.Piece);
            Assert.Empty(gesualdo.PalestrinasRead);
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }
}

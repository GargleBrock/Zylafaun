using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C155 tenth amendment (2026-12-22): Lassus is a style with values of his own, begun as
/// copies of Palestrina's; some are now fitted to Lassus, provisionally. An agent whose style is Lassus
/// is composed from Lassus's values and from none that are Palestrina's alone; given Palestrina's values
/// it composes Palestrina's piece.
/// </summary>
public class LassusStyleTests
{
    private readonly ITestOutputHelper _output;
    public LassusStyleTests(ITestOutputHelper output) => _output = output;

    private static readonly long Crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
    private const string Late = StyleSettingsPresets.Palestrina;

    /// <summary>Palestrina's tables that stand in the composing code and are not values of a style
    /// yet, so that a Lassus piece still reads them where the switch they belong to is on. A table
    /// given a Lassus counterpart leaves this list; nothing may join it unseen.</summary>
    private static readonly string[] NotYetStyleValues =
    {
        "cadence degrees drawn by mode", "closes at a line's ending", "last note before a rest",
    };

    // ── The values ───────────────────────────────────────────────────────────────

    /// <summary>The values fitted to Lassus (provisional, 2026-12-22): the only ones in which he differs
    /// from Palestrina as shipped. A value fitted later joins this list.</summary>
    private static IReadOnlyDictionary<string, double> FittedToLassus()
    {
        const string all = "ByLengthPitchTogether/AllModes/";
        var fitted = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            [all + "WeakCrotchetMovePrices/Same"] = -220,
            [all + "PassingOnlyShare"] = 0.15,
            [all + "PassingCrotchetPreference"] = 150,
            [all + "HeldUnderPassingCrotchetPreference"] = 150,
            [all + "SuspenderOnlyShare"] = 0,
            [all + "SuspenderOnlyMinimShare"] = 0,
            [all + "NoteLengthWeightsByPlace/1/1/Weight"] = 9,
            [all + "NoteLengthWeightsByPlace/1/2/Weight"] = 43,
            [all + "NoteLengthWeightsByPlace/3/1/Weight"] = 11,
            [all + "NoteLengthWeightsByPlace/3/2/Weight"] = 52,
            [all + "NoteLengthWeightsByPlace/1/3/Weight"] = 52,
            [all + "NoteLengthWeightsByPlace/1/4/Weight"] = 166,
            [all + "NoteLengthWeightsByPlace/3/3/Weight"] = 84,
            [all + "NoteLengthWeightsByPlace/3/4/Weight"] = 120,
            // Ruling C205 fitted these to Palestrina again; Lassus keeps what they were.
            [all + "NoteLengthWeightsByPlace/1/5/Weight"] = 31,
            [all + "NoteLengthWeightsByPlace/1/6/Weight"] = 142,
            [all + "LengthOverBarLineFactorLowest"] = 0.4,
            [all + "LengthOverBarLineFactorUpper"] = 2,
            [all + "LengthEndingWhereAllVoicesStrikeFactor"] = 1,
            [all + "LengthWithPassingNoteAheadPreference"] = 80,
            // Ruling C180 ninth amendment made this 1 for Palestrina; Lassus keeps what it was.
            [all + "EntryRestEndsAtBarMiddleShare"] = 0,
            // C208 first amendment: where the program sets the number, his soggetti have five notes alone.
            [all + "SoggettoToneWeightsWhereTheProgramSets/1"] = 0,
            [all + "SoggettoToneWeightsWhereTheProgramSets/2"] = 1,
            [all + "SoggettoToneWeightsWhereTheProgramSets/3"] = 0,
            [all + "SoggettoToneWeightsWhereTheProgramSets/4"] = 0,
            [all + "SoggettoToneWeightsWhereTheProgramSets/5"] = 0,
            [all + "SoggettoToneWeightsWhereTheProgramSets/6"] = 0,
            [all + "MovePrices/Same"] = -130,
            [all + "MovePrices/Leap"] = 60,
            [all + "CompleteTriadStrength"] = 3000,
            ["SonorityProfile/ThirdInLowestVoicePrice"] = 1500,
            // Ruling C200 (2026-12-23): the techniques the scholars name.
            [all + "VoiceCrossingPrice"] = 1500,
            [all + "MinorTriadPrice"] = 700,
            [all + "RootMovePrices/FallsAFifth"] = -150,
            [all + "RootMovePrices/FallsAThird"] = 300,
            [all + "RootMovePrices/RisesAThird"] = 450,
            [all + "RootMovePrices/FallsAStep"] = 200,
            [all + "RootMovePrices/RisesAStep"] = 150,
            [all + "RootMovePrices/MovesATritone"] = 1000,
            [all + "SeamRestRate"] = 0.2,
            ["SonorityProfile/RootPositionTriadsByStepAsHeardRefused"] = 0,
            ["CadenceProfile/SuspensionAtThePhrygianClose"] = 1,
            // Ruling C222 (2026-12-31), the fitting of all Palestrina's values together: three values Lassus had
            // of his own are Palestrina's too now (the cadence degree drawn by mode, suspension cadences on other
            // degrees, the rising voice closing in its own range) and are no difference any more; and these are
            // Palestrina's new values, of which Lassus keeps what they were.
            ["CadenceProfile/FullCadenceShareOnTheFifth"] = 1,
            ["CadenceProfile/VoiceAboveStepsDownOverTheSuspensionShare"] = 0,
            [all + "StrictCadenceTest"] = 1,
            [all + "CrotchetAfterCrotchetFactor"] = 1,
            [all + "SectionMeasuresMoreForEachSoggettoToneAroundAGivenMelody"] = 2,
            [all + "EntryOnAMinimAtBarStartBeginsAMinimEarlierShare"] = 0,
            [all + "EntryOnAMinimAtBarMiddleBeginsAMinimEarlierShare"] = 0,
            [all + "ShortLastNoteBeforeARestHeldABarLongerShare"] = 0,
            [all + "LowestFallingCrotchetDissonantWithAllOnTheSecondWithheldShare"] = 0,
            [all + "LowestFallingCrotchetDissonantWithAllOnTheFourthWithheldShare"] = 0,
            [all + "LowestStepIntoUnisonAfterTheSecondCrotchetWithheldShare"] = 0,
            [all + "LowestStepIntoUnisonAfterTheFourthCrotchetWithheldShare"] = 0,
            // Fitted again by its second amendment, since C180's eighth (the lowest voice held under the suspension), and by
            // C203 second amendment, since fewer planned cadences are lost.
            ["CadenceProfile/FullCadenceShareOnTheFinal"] = 0.53,
            ["CadenceProfile/FullCadenceShareOnOtherDegrees"] = 0.41,
            ["CadenceProfile/EvasionRate"] = 0.5,
            ["CadenceProfile/LowestVoiceStepsDownUnderTheSuspensionShare"] = 0.25,
            ["CadenceProfile/QuaversAtTheResolutionShare"] = 0.55,
            ["CadenceProfile/ClosingRepetitionShare"] = 0.4,
            // Its first amendment: from Pfisterer's study.
            ["CadenceProfile/InnerVoiceStepsDownUnderTheSuspensionShare"] = 0.9,
            ["CadenceProfile/SupplementumShare"] = 0.45,
            // C206: the top voice where a cadence's goal is its highest note, and its returns there.
            ["MelodicProfile/TopCeilingRetouchPrice"] = 200,
            // C207 first amendment: his high points.
            ["MelodicProfile/TopVoiceCeilingOnceShare"] = 0.42,
            ["MelodicProfile/HighestNoteEarlyAndLate"] = 0,
            // C207 third amendment, fitted again by C203 second amendment: he leaves the highest note by leap at
            // 12% of its strikes; the two prices are Palestrina's again, in force in a share of the phrases.
            ["MelodicProfile/HighestNoteLeftByLeapPricedShare"] = 0.4,
            ["MelodicProfile/PhraseBeginsOnItsHighPointShare"] = 0.21,
            ["CadenceProfile/TopVoiceClosesOnItsHighestNoteShare"] = 0.07,
            ["CadenceProfile/TopVoiceRisesToTheLowerOctaveShare"] = 0.12,
            ["CadenceProfile/TopVoiceClosesOnTheLowerGoalWeight"] = 7.2,
            ["CadenceProfile/TopVoiceClosesOnTheThirdWeight"] = 52.4,
            ["CadenceProfile/TopVoiceClosesOnTheFifthWeight"] = 7.1,
            // C201: the opening in two pairs.
            ["ImitationProfile/PairedOpeningShare"] = 0.4,
            // C203: the entries of his points of imitation, and how they are kept.
            [all + "LeadingEntryRestsThroughTheCadenceShare"] = 1,
            [all + "LeadingEntryBeginsAtBarMiddleShare"] = 1,
            [all + "CadenceVoiceRestsAMinimAfterTheArrivalShare"] = 0,
            // C203 second amendment: his statements are moved as Palestrina's are (no difference any more),
            // and only a share of his sections is a point of imitation.
            ["ImitationProfile/SectionsWithAPointShare"] = 0.56,
            ["ImitationProfile/StuckVoiceRestsEarly"] = 0,
            ["ImitationProfile/StatementsAfterARestShare"] = 0,
            ["ImitationProfile/EntryOctaveWeight"] = 195,
            ["ImitationProfile/EntryFourthWeight"] = 65,
            ["ImitationProfile/EntryFifthWeight"] = 112,
            ["ImitationProfile/EntryOtherIntervalWeight"] = 122,
            ["ImitationProfile/AnswerFirstNoteChangedShare"] = 0.2,
            ["ImitationProfile/SoggettoCarriedOnShare"] = 0.2,
        };
        // The tables of C203: every figure is counted in his music, and one that is the same
        // as Palestrina's is no difference.
        var before = new StyleLibrary().ValuesOf(StyleLibrary.Palestrina).ToDictionary(v => v.Path, v => Convert.ToDouble(v.Shipped is string ? 0 : v.Shipped));
        void Share(string path, params double[] figures)
        {
            for (int i = 0; i < figures.Length; i++)
                if (before[$"MelodicProfile/{path}/{i + 1}"] != figures[i]) fitted[$"MelodicProfile/{path}/{i + 1}"] = figures[i];
        }
        Share("PeakPositionShares", 28.7, 10.6, 8.6, 11, 10.8, 7.9, 7.2, 5.1, 4, 6.1);
        Share("OtherPhrasesStepsBelowTheHighestShares", 36.2, 23.8, 22, 11.7, 5.8, 0.5);
        Share("HighestNoteInMorePhrasesShares", 19, 17, 2, 8, 4, 6, 2);
        void Table(string path, params int[] figures)
        {
            for (int i = 0; i < figures.Length; i++)
                if (before[$"ImitationProfile/{path}/{i + 1}"] != figures[i]) fitted[$"ImitationProfile/{path}/{i + 1}"] = figures[i];
        }
        Table("EntryLagWeights", 65, 64, 66, 31, 22, 20);
        Table("EntryHalfLagWeights", 42, 19, 21, 19, 15, 10);
        Table("VoicesStatingWeights/ThreeVoices", 10, 8);
        Table("VoicesStatingWeights/FourVoices", 20, 6, 7);
        Table("VoicesStatingWeights/FiveVoices", 79, 29, 17, 8);
        Table("VoicesStatingWeights/SixVoices", 34, 11, 5, 0, 0);
        Table("RestBeforeEntryWeights/ThreeVoices", 37, 2, 4, 3, 3, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        Table("RestBeforeEntryWeights/FourVoices", 59, 22, 11, 11, 3, 3, 1, 1, 0, 3, 1, 1, 1, 0, 1, 0, 0, 2, 0, 0, 0, 0, 0, 0);
        Table("RestBeforeEntryWeights/FiveVoices", 179, 44, 54, 31, 29, 10, 11, 6, 9, 8, 5, 4, 2, 1, 0, 1, 0, 1, 0, 0, 0, 0, 0, 6);
        Table("RestBeforeEntryWeights/SixVoices", 48, 9, 17, 5, 16, 3, 3, 7, 3, 2, 3, 2, 1, 1, 1, 0, 0, 0, 0, 1, 2, 0, 0, 0);
        foreach (var (rhythm, weight) in new[]
        {
            ("SemibreveThreeMinims", 19), ("FourMinims", 28), ("SemibreveTwoMinimsSemibreve", 4), ("TwoSemibrevesTwoMinims", 1),
            ("FourSemibreves", 0), ("TwoMinimsSemibreveMinim", 1), ("ThreeSemibrevesMinim", 0), ("TwoMinimsTwoSemibreves", 0),
            ("DottedMinimCrotchetTwoMinims", 16), ("DottedMinimThreeCrotchets", 16), ("MinimDottedMinimCrotchetMinim", 10),
            ("ThreeMinimsSemibreve", 9), ("MinimSemibreveTwoMinims", 7), ("MinimTwoCrotchetsMinim", 6), ("TwoMinimsTwoCrotchets", 5),
            ("ThreeMinimsDottedMinim", 0), ("SemibreveMinimSemibreveMinim", 0), ("SemibreveTwoMinimsDottedMinim", 0),
            ("SemibreveMinimDottedMinimCrotchet", 0), ("SemibreveMinimTwoSemibreves", 0), ("DottedSemibreveThreeMinims", 0),
        })
        {
            if (before["ImitationProfile/HeadRhythmWeights/" + rhythm] != weight) fitted["ImitationProfile/HeadRhythmWeights/" + rhythm] = weight;
            // No rhythms of their own for the soggetti begun at the middle of a bar.
            if (before["ImitationProfile/HeadRhythmWeightsFromBarMiddle/" + rhythm] != 0) fitted["ImitationProfile/HeadRhythmWeightsFromBarMiddle/" + rhythm] = 0;
        }
        // By mode: Palestrina's value of the mode, shifted alike in every mode.
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
        {
            var palestrinas = ByLengthPitchTogetherWritingSettings.ShippedFor(mode);
            foreach (var (voice, move, shift) in new[] { (1, 1, -25), (2, 1, -70), (3, 1, -70), (2, 4, 160), (3, 4, 20) })
                fitted[$"ByLengthPitchTogether/{mode}/MovePricesByVoice/{voice}/{move}"] = palestrinas.MovePricesByVoice[voice - 1][move - 1] + shift;
            fitted[$"ByLengthPitchTogether/{mode}/HeldSuspensionPreference"] = Math.Round(0.4 * palestrinas.HeldSuspensionPreference);
        }
        return fitted;
    }

    [Fact]
    public void LassusHoldsEveryValuePalestrinaHolds_InObjectsOfHisOwn_AndDiffersInTheFittedOnesOnly()
    {
        var library = new StyleLibrary();
        // Palestrina's values with one figure each: his figures for five and for six voices (ruling C224) are
        // his alone, and Lassus has none yet.
        var palestrinas = library.ValuesOf(StyleLibrary.Palestrina).Where(v => !StyleLibrary.IsVoicesPath(v.Path, out _, out _)).ToList();
        var his = library.ValuesOf(StyleLibrary.Lassus);
        Assert.DoesNotContain(his, v => StyleLibrary.IsVoicesPath(v.Path, out _, out _));
        Assert.Equal(palestrinas.Select(v => (v.Path, v.Kind)), his.Select(v => (v.Path, v.Kind)));
        Assert.Equal(
            FittedToLassus().OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => (v.Key, v.Value)),
            palestrinas.Zip(his).Where(p => !Equals(p.First.Shipped, p.Second.Shipped))
                .OrderBy(p => p.Second.Path, StringComparer.Ordinal).Select(p => (p.Second.Path, Convert.ToDouble(p.Second.Shipped))));
        Assert.All(his, v => Assert.False(v.Changed));
        Assert.Equal(StyleLibrary.Lassus, library.SettingsOwnerOf(StyleLibrary.Lassus));

        var lassus = StyleSettingsPresets.ShippedFor(StyleLibrary.Lassus)!;
        var palestrina = StyleSettingsPresets.ShippedFor(Late)!;
        Assert.NotSame(palestrina.RuleWeightSettings, lassus.RuleWeightSettings);
        Assert.NotSame(palestrina.RefusedDevices, lassus.RefusedDevices);
        Assert.NotSame(palestrina.MelodicProfile, lassus.MelodicProfile);
        Assert.NotSame(palestrina.RhythmProfile, lassus.RhythmProfile);
        Assert.NotSame(palestrina.CadenceProfile, lassus.CadenceProfile);
        Assert.NotSame(palestrina.SonorityProfile, lassus.SonorityProfile);
        Assert.NotSame(palestrina.TextureProfile, lassus.TextureProfile);
        Assert.NotSame(palestrina.ImitationProfile, lassus.ImitationProfile);
        Assert.NotSame(palestrina.RunProfile, lassus.RunProfile);
        Assert.NotSame(palestrina.VoiceRangeProfile, lassus.VoiceRangeProfile);
        Assert.NotSame(palestrina.FormProfile, lassus.FormProfile);
        // The tables Palestrina's cadence profile leaves unstated are stated.
        Assert.NotNull(lassus.CadenceProfile!.LastCloseProcedures);
        Assert.NotNull(lassus.CadenceProfile.LastBassWaysDorian);
        Assert.Null(palestrina.CadenceProfile!.LastCloseProcedures);
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            Assert.NotSame(ByLengthPitchTogetherWritingSettings.ShippedFor(mode),
                ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Lassus));
        // Written florid, as Palestrina is; no label of the wheel.
        Assert.Equal(StyleFloridShapeChooser.ByStyle[Late], StyleFloridShapeChooser.ByStyle[StyleLibrary.Lassus]);
        Assert.DoesNotContain(StyleLibrary.Lassus, StyleSettingsPresets.PresetLabels);
    }

    [Fact]
    public void AChangeOfLassusIsHisAlone_AndAChangeOfPalestrinaDoesNotReachHim()
    {
        const string peak = "MelodicProfile/PeakRetouchPrice", triad = "ByLengthPitchTogether/AllModes/IncompleteTriadPrice";
        var library = new StyleLibrary();
        double PeakOf(string label) => library.Effective(StyleSettingsPresets.ShippedFor(label)!).MelodicProfile!.PeakRetouchPrice;
        double TriadOf(string style) => library.Effective("Dorian", ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian", style), style).IncompleteTriadPrice;

        // Lassus's change reaches Lassus only.
        Assert.Null(library.Change(StyleLibrary.Lassus, triad, 1200));
        Assert.Equal((800.0, 1200.0), (TriadOf(StyleLibrary.Palestrina), TriadOf(StyleLibrary.Lassus)));
        Assert.Equal((0, 1), (library.ChangedCount(StyleLibrary.Palestrina), library.ChangedCount(StyleLibrary.Lassus)));

        // Palestrina's change is Palestrina's alone, also where Lassus ships the same figure (ruling C223).
        Assert.Null(library.Change(StyleLibrary.Palestrina, peak, 45));
        Assert.Null(library.Change(StyleLibrary.Palestrina, triad, 700));
        Assert.Equal((45.0, 30.0), (PeakOf(Late), PeakOf(StyleLibrary.Lassus)));
        Assert.Equal((700.0, 1200.0), (TriadOf(StyleLibrary.Palestrina), TriadOf(StyleLibrary.Lassus)));
        Assert.Equal(1, library.ChangedCount(StyleLibrary.Lassus));
        var his = library.ValuesOf(StyleLibrary.Lassus).Single(v => v.Path == peak);
        Assert.Equal((30.0, 30.0, false), (his.Shipped, his.Current, his.Changed));

        // Restore Defaults of one leaves the other's changes standing.
        Assert.Equal(1, library.RestoreDefaults(StyleLibrary.Lassus));
        Assert.Equal((30.0, 800.0), (PeakOf(StyleLibrary.Lassus), TriadOf(StyleLibrary.Lassus)));
        Assert.Equal((45.0, 700.0), (PeakOf(Late), TriadOf(StyleLibrary.Palestrina)));
    }

    [Fact]
    public void TheFileKeepsLassussChanges_BesidePalestrinas()
    {
        string file = Path.Combine(Path.GetTempPath(), "zylafaun-lassus-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var library = new StyleLibrary();
            library.LoadFrom(file);
            Assert.Null(library.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45));
            Assert.Null(library.Change(StyleLibrary.Lassus, "MelodicProfile/PeakRetouchPrice", 20));
            Assert.Null(library.Change(StyleLibrary.Lassus, "SonorityProfile/LastSonorityOtherTonesRefused", false));

            var again = new StyleLibrary();
            again.LoadFrom(file);
            Assert.Equal(0, again.UnreadCount);
            Assert.Equal((1, 2), (again.ChangedCount(StyleLibrary.Palestrina), again.ChangedCount(StyleLibrary.Lassus)));
            Assert.Equal(20.0, again.Effective(StyleSettingsPresets.ShippedFor(StyleLibrary.Lassus)!).MelodicProfile!.PeakRetouchPrice);
            Assert.Equal(45.0, again.Effective(StyleSettingsPresets.ShippedFor(Late)!).MelodicProfile!.PeakRetouchPrice);
        }
        finally
        {
            File.Delete(file);
        }
    }

    // ── The piece ────────────────────────────────────────────────────────────────

    private static CounterpointStyleAgentDefinition Agent(string style, WritingTechnique technique) =>
        CounterpointStyleAgentDefinition.CreateNew(
            "Lassus style test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
            StyleLabel = style,
            StyleYear = 1575,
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
            CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Dorian, ModeAmbitus.Authentic, 2), "Lassus test melody");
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

    /// <summary>Changes of Palestrina's values made in the Style Library: with them a Lassus given
    /// Palestrina's values must still compose the piece Palestrina composes. The switches of the cadence
    /// planners are among them.</summary>
    private static readonly (string Path, object Value)[] ChangesOfPalestrina =
    {
        ("ByLengthPitchTogether/AllModes/CadenceDegreeDrawnByMode", true),
        ("ByLengthPitchTogether/AllModes/CadenceVoiceRestsAMinimAfterTheArrivalShare", 0.3),
        ("ByLengthPitchTogether/AllModes/LeadingEntryBeginsAtBarMiddleShare", 1),
        ("ByLengthPitchTogether/AllModes/LeadingEntryBeginsBeforeTheArrivalShare", 1),
        ("ByLengthPitchTogether/AllModes/LeadingEntryRestsThroughTheCadenceShare", 0.6),
        ("ByLengthPitchTogether/AllModes/SeamRestEndsAtBarMiddleShare", 0.6),
        ("CadenceProfile/FullCadenceShareOnOtherDegrees", 0.75),
        ("CadenceProfile/FullCadenceShareOnTheFinal", 0.55),
        ("CadenceProfile/RisingVoiceClosesInItsOwnRange", true),
        ("CadenceProfile/SuspensionCadencesOnOtherDegrees", true),
    };

    /// <summary>THE GUARD. It fails, naming the value, when a Lassus piece reads a value that is
    /// Palestrina's alone. The values fitted to Lassus are set back to Palestrina's here, so that the
    /// two pieces must be the same note for note: a value of Lassus's that does not reach the composing
    /// code, or reaches it by another way than Palestrina's, shows as a difference.</summary>
    [Theory]
    [InlineData(WritingTechnique.ByLengthPitchTogether, false, new long[] { 1, 3 })]
    [InlineData(WritingTechnique.ByLengthPitchTogether, true, new long[] { 1, 3 })]
    [InlineData(WritingTechnique.ByRhythmFigureFirst, false, new long[] { 16, 22 })]
    [InlineData(WritingTechnique.ByRhythmFigureFirst, true, new long[] { 2 })]
    public void GivenPalestrinasValues_ALassusPieceIsPalestrinas_AndReadsNoValueThatIsPalestrinasAlone(
        WritingTechnique technique, bool palestrinaChanged, long[] seeds)
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            if (palestrinaChanged)
                foreach (var (path, value) in ChangesOfPalestrina)
                    Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Palestrina, path, value));
            // Palestrina's value in force: where the test changed one that Lassus has of his own, his
            // does not follow the change.
            var inForce = StyleLibrary.Current.ValuesOf(StyleLibrary.Palestrina).ToDictionary(v => v.Path, v => v.Current);
            foreach (string path in FittedToLassus().Keys)
                Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Lassus, path, inForce[path]));
            // Seeds whose pieces are written in a few seconds (2026-12-22), side by side; within a seed
            // Palestrina's piece first, as before, so that a table made at its first use is made for him.
            var pieces = SideBySide.Compose(seeds, seed => (Compose(Late, technique, seed), Compose(StyleLibrary.Lassus, technique, seed)));
            foreach (var (seed, (palestrina, lassus)) in seeds.Zip(pieces))
            {
                Assert.True(palestrina.Written, palestrina.Piece);
                Assert.Equal(palestrina.Piece, lassus.Piece);
                // The marks work: Palestrina's piece reads his values.
                Assert.Contains("style preset", palestrina.PalestrinasRead);
                Assert.Empty(lassus.PalestrinasRead.Except(NotYetStyleValues));
                if (!palestrinaChanged) Assert.Empty(lassus.PalestrinasRead);
                _output.WriteLine($"{technique}, seed {seed}: Palestrina read "
                    + string.Join(", ", palestrina.PalestrinasRead) + "; Lassus read " + string.Join(", ", lassus.PalestrinasRead));
            }
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Lassus);
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Palestrina);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>With the values fitted to him a Lassus piece is his own, and still reads nothing that is
    /// Palestrina's alone.</summary>
    [Theory]
    [InlineData(WritingTechnique.ByLengthPitchTogether)]
    [InlineData(WritingTechnique.ByRhythmFigureFirst)]
    public void WithHisFittedValues_ALassusPieceDiffersFromPalestrinas(WritingTechnique technique)
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            const long seed = 5;   // written in a few seconds by both techniques (2026-12-27)
            var palestrina = Compose(Late, technique, seed);
            var lassus = Compose(StyleLibrary.Lassus, technique, seed);
            Assert.True(palestrina.Written, palestrina.Piece);
            Assert.True(lassus.Written, lassus.Piece);
            Assert.NotEqual(palestrina.Piece, lassus.Piece);
            Assert.Empty(lassus.PalestrinasRead);
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>C203 second amendment (2027-01-01). Seed 2 draws an alto and a tenor of a minor seventh each, a
    /// tone apart, in every mode (one seed of 300 does). Until his statements were moved to another pitch, and
    /// the voices went back where they could not go on, the piece was not finished within two minutes in these
    /// four modes; each now takes 11 to 24 seconds beside 29 others.</summary>
    [Fact]
    public void TheSeedWithTwoNarrowInnerRangesATonesApart_IsFinishedInTheModesItWasLostIn()
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var modes = new[]
            {
                new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                new PolyphonyModeSignature(2, 0, PolyphonyMode.Phrygian, ModeAmbitus.Plagal),
                new PolyphonyModeSignature(4, 0, PolyphonyMode.Mixolydian, ModeAmbitus.Authentic),
                new PolyphonyModeSignature(4, 0, PolyphonyMode.Mixolydian, ModeAmbitus.Plagal),
            };
            var pieces = SideBySide.Compose(modes, mode =>
            {
                var ranges = new List<(string Name, int Lowest, int Highest)>();
                MultiVoiceComposer.ProbeHighPoints = (voices, _) =>
                {
                    if (ranges.Count == 0) ranges.AddRange(voices.Select(v => (v.Name, v.Window.Lowest, v.Window.Highest)));
                };
                try
                {
                    var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                        Agent(StyleLibrary.Lassus, WritingTechnique.ByLengthPitchTogether), 2, Mode: mode,
                        Commissioner: new GregorianCantusFirmusCommissioner(),
                        TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false), CaptureAnnotations: false));
                    return (result.Success, result.Message, Ranges: ranges);
                }
                finally
                {
                    MultiVoiceComposer.ProbeHighPoints = null;
                }
            });
            foreach (var (mode, piece) in modes.Zip(pieces))
            {
                // What makes the seed hard: the two inner voices, second and third from the top.
                var inner = piece.Ranges.OrderByDescending(r => r.Lowest + r.Highest).Skip(1).Take(2).ToList();
                _output.WriteLine($"{mode.Mode} {mode.Ambitus}: " + string.Join("; ", piece.Ranges.Select(r => $"{r.Name} {r.Lowest}-{r.Highest}")));
                Assert.Equal(2, inner.Count);
                Assert.All(inner, r => Assert.Equal(10, r.Highest - r.Lowest));
                Assert.Equal(2, inner[0].Lowest - inner[1].Lowest);
                Assert.True(piece.Success, $"{mode.Mode} {mode.Ambitus}: {piece.Message}");
            }
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>A value given to Lassus is heard in his piece and not in Palestrina's.</summary>
    [Theory]
    [InlineData(WritingTechnique.ByLengthPitchTogether, "ByLengthPitchTogether/AllModes/IncompleteTriadPrice", 3000, new long[] { 1, 3, 4 })]
    [InlineData(WritingTechnique.ByRhythmFigureFirst, "SonorityProfile/ThirdInLowestVoicePrice", 0, new long[] { 5, 1, 3 })]
    public void AValueGivenToLassusChangesHisPiece_AndNotPalestrinas(WritingTechnique technique, string path, double value, long[] seeds)
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            bool changed = false;
            foreach (long seed in seeds)   // seeds whose pieces are written in a few seconds (2026-12-22)
            {
                if (changed) break;
                var before = Compose(Late, technique, seed);
                var lassusBefore = Compose(StyleLibrary.Lassus, technique, seed);
                if (!before.Written || !lassusBefore.Written)
                {
                    _output.WriteLine($"seed {seed}: Palestrina {(before.Written ? "written" : before.Piece)}; Lassus {(lassusBefore.Written ? "written" : lassusBefore.Piece)}");
                    continue;
                }
                Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Lassus, path, value));
                Assert.Equal(before.Piece, Compose(Late, technique, seed).Piece);
                changed = Compose(StyleLibrary.Lassus, technique, seed).Piece != lassusBefore.Piece;
                StyleLibrary.Current.RestoreDefaults(StyleLibrary.Lassus);
            }
            Assert.True(changed, $"{path} = {value} changed no Lassus piece");
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Lassus);
            CounterpointPlanSettings.Current = planBefore;
        }
    }
}

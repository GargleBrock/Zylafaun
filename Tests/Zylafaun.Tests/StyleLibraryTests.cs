using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Styles;
using Zylafaun.Views.Controls.StyleTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The style library (ruling C155 and its amendments, 2026-11-24): the index of the
/// styles defined, each under its idiom and its kind; a style's values read one by one
/// out of the shipped data; a value changed, kept in the file and put in force for the
/// composing code; Restore Defaults. A library that holds no change of his gives the
/// shipped objects themselves, so nothing composes differently until he changes a value.
/// </summary>
public sealed class StyleLibraryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zy-style-library-" + Guid.NewGuid().ToString("N"));

    public StyleLibraryTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private const string Late = StyleSettingsPresets.Palestrina;
    private const string Collection = StyleSettingsPresets.LateRenaissancePolyphony;

    // ── Reading a style's values out of its data, and putting one back ───────────

    [Fact]
    public void EveryValueOfEveryStyle_PutBackAsItIs_LeavesEveryValueAsItWas()
    {
        var library = new StyleLibrary();
        foreach (var entry in library.Index.Where(e => e.HasSettings))
        {
            var values = library.ValuesOf(entry.Name);
            Assert.NotEmpty(values);
            foreach (var value in values)
            {
                Assert.Null(library.Change(entry.Name, value.Path, value.Shipped));
                Assert.Equal(0, library.ChangedCount(entry.Name));
            }
        }
    }

    [Fact]
    public void AValueChangedInACopy_ChangesThatValueOnly_AndLeavesTheGivenDataAsItWas()
    {
        var shipped = StyleSettingsPresets.ShippedFor(Late)!;
        var before = StyleValueTree.Flatten(shipped);

        var changed = (StyleSettingsPreset)StyleValueTree.With(shipped, "MelodicProfile/BassFourthLeapCost", 0.15);

        Assert.Equal(0.15, changed.MelodicProfile!.BassFourthLeapCost);
        Assert.Equal(0.1, shipped.MelodicProfile!.BassFourthLeapCost);
        Assert.Equal(before.Select(v => (v.Path, v.Value)), StyleValueTree.Flatten(shipped).Select(v => (v.Path, v.Value)));
        var differing = before.Zip(StyleValueTree.Flatten(changed)).Where(p => !Equals(p.First.Value, p.Second.Value)).ToList();
        Assert.Equal("MelodicProfile/BassFourthLeapCost", Assert.Single(differing).First.Path);
        // What was not on the way to the value is shared, not copied.
        Assert.Same(shipped.SonorityProfile, changed.SonorityProfile);
        Assert.Same(shipped.RuleWeightSettings, changed.RuleWeightSettings);
        Assert.Equal(Late, changed.StyleLabel);
    }

    [Fact]
    public void ARuleWeight_AWholeNumber_AChoice_AndASetOfNames_AreChangedInACopy()
    {
        var shipped = StyleSettingsPresets.ShippedFor(Late)!;
        string rule = shipped.RuleWeightSettings.Keys.First();

        var weight = (StyleSettingsPreset)StyleValueTree.With(shipped, "RuleWeightSettings/" + rule, 41.5);
        Assert.Equal(41.5, weight.RuleWeightSettings[rule]);
        Assert.Equal(shipped.RuleWeightSettings.Count, weight.RuleWeightSettings.Count);
        Assert.NotEqual(41.5, shipped.RuleWeightSettings[rule]);

        var voices = (StyleSettingsPreset)StyleValueTree.With(shipped, "FreeVoicesAbove", "3");
        Assert.Equal(3, voices.FreeVoicesAbove);

        var table = (StyleSettingsPreset)StyleValueTree.With(shipped, "IntervalTableId", IntervalTables.Medieval.Id);
        Assert.Equal(IntervalTables.Medieval.Id, table.IntervalTableId);

        var refused = (StyleSettingsPreset)StyleValueTree.With(shipped, "RefusedDevices", ModalRuleKeys.EscapeTone + ", " + ModalRuleKeys.Cambiata);
        Assert.Equal(new[] { ModalRuleKeys.Cambiata, ModalRuleKeys.EscapeTone }.OrderBy(n => n, StringComparer.Ordinal),
            refused.RefusedDevices!.OrderBy(n => n, StringComparer.Ordinal));

        Assert.Throws<ArgumentException>(() => StyleValueTree.With(shipped, "FreeVoicesAbove", 2.5));
        Assert.Throws<ArgumentException>(() => StyleValueTree.With(shipped, "MelodicProfile/NoSuchValue", 1));
        Assert.Throws<ArgumentException>(() => StyleValueTree.With(shipped, "MelodicProfile/BassFourthLeapCost", "much"));
    }

    [Fact]
    public void ATechniquesTuples_Lists_AndTables_AreChangedInACopy()
    {
        var shipped = ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian");
        var before = StyleValueTree.Flatten(shipped);
        Assert.Contains(before, v => v.Path == "MovePrices/TurnBack");
        Assert.Contains(before, v => v.Path == "NoteLengthWeightsByPlace/1/4/Weight");
        Assert.Contains(before, v => v.Path == "NoteLengthFactorsByVoice/2/3");

        var turn = (ByLengthPitchTogetherWritingSettings)StyleValueTree.With(shipped, "MovePrices/TurnBack", -7);
        Assert.Equal(-7, turn.MovePrices.TurnBack);
        Assert.Equal(shipped.MovePrices.Step, turn.MovePrices.Step);

        var weight = (ByLengthPitchTogetherWritingSettings)StyleValueTree.With(shipped, "NoteLengthWeightsByPlace/1/4/Weight", 170);
        Assert.Equal(170, weight.NoteLengthWeightsByPlace[0][3].Weight);
        Assert.Equal(shipped.NoteLengthWeightsByPlace[0][3].Crotchets, weight.NoteLengthWeightsByPlace[0][3].Crotchets);
        Assert.Equal(700.0, shipped.NoteLengthWeightsByPlace[0][3].Weight);

        var factor = (ByLengthPitchTogetherWritingSettings)StyleValueTree.With(shipped, "NoteLengthFactorsByVoice/2/3", 0.33);
        Assert.Equal(0.33, factor.NoteLengthFactorsByVoice[1][2]);
        Assert.NotEqual(0.33, shipped.NoteLengthFactorsByVoice[1][2]);

        var price = (ByLengthPitchTogetherWritingSettings)StyleValueTree.With(shipped, "StruckOverHeldLowestNotLeftDownPrices/2", 950);
        Assert.Equal(950, price.StruckOverHeldLowestNotLeftDownPrices[1]);

        var yesNo = (ByLengthPitchTogetherWritingSettings)StyleValueTree.With(shipped, "UpperNeighbourRefused", "No");
        Assert.False(yesNo.UpperNeighbourRefused);

        Assert.Equal(before.Select(v => (v.Path, v.Value)), StyleValueTree.Flatten(shipped).Select(v => (v.Path, v.Value)));
    }

    // ── The index ────────────────────────────────────────────────────────────────

    [Fact]
    public void TheIndex_HoldsEveryStyleWithSettings_UnderDiatonicModalityAndPolyphony()
    {
        var library = new StyleLibrary();
        Assert.Equal(DiatonicModalityStyleCatalog.IdiomName, StyleLibrary.DiatonicModality);
        Assert.All(library.Index, e => Assert.Equal((StyleLibrary.DiatonicModality, StyleVoiceKind.Polyphony), (e.Idiom, e.Kind)));

        // The twelve styles that stand in the list themselves, and the collection Late
        // Renaissance polyphony, a name to find its four by (D546; D599 third amendment).
        Assert.Equal(
            StyleSettingsPresets.PresetLabels,
            library.Index.Where(e => e.HeldBy is null && !e.HoldsStyles && e.ReadForVoices is null).Select(e => e.Name));
        Assert.Equal(new[] { Collection }, library.Index.Where(e => e.HoldsStyles).Select(e => e.Name));
        Assert.Equal(
            new[] { StyleLibrary.Palestrina, StyleLibrary.Byrd, StyleLibrary.Lassus, StyleLibrary.Gesualdo },
            library.Index.Where(e => e.HeldBy == Collection).Select(e => e.Name));

        var holder = library.Entry(Collection)!;
        Assert.True(holder.HoldsStyles);
        Assert.False(holder.HasSettings);
        Assert.True(library.Entry(StyleLibrary.Palestrina)!.HasSettings);
        Assert.False(library.Entry(StyleLibrary.Byrd)!.HasSettings);
        // Lassus has values of his own, begun as copies of Palestrina's (C155 tenth amendment).
        Assert.True(library.Entry(StyleLibrary.Lassus)!.HasSettings);
        Assert.Equal(StyleLibrary.Palestrina, library.Entry(StyleLibrary.Lassus)!.StartsFrom);
        // Gesualdo has values of his own, begun as copies of Lassus's (ruling C204).
        Assert.True(library.Entry(StyleLibrary.Gesualdo)!.HasSettings);
        Assert.Equal(StyleLibrary.Lassus, library.Entry(StyleLibrary.Gesualdo)!.StartsFrom);
        Assert.Equal(StyleLibrary.Palestrina, library.Entry(StyleSettingsPresets.RomanSchool)!.SameSettingsAs);

        // Which style's settings each entry reads.
        Assert.Equal(StyleLibrary.Palestrina, library.SettingsOwnerOf(StyleLibrary.Palestrina));
        // The collection is no style: no settings are read by its name, and no preset has it.
        Assert.Null(library.SettingsOwnerOf(Collection));
        Assert.Empty(library.ValuesOf(Collection));
        Assert.Null(StyleSettingsPresets.For(Collection));
        Assert.Null(StyleSettingsPresets.ShippedFor(Collection));
        Assert.Equal(StyleLibrary.Palestrina, library.SettingsOwnerOf(StyleSettingsPresets.RomanSchool));
        Assert.Equal(StyleSettingsPresets.Josquin, library.SettingsOwnerOf(StyleSettingsPresets.Josquin));
        Assert.Null(library.SettingsOwnerOf(StyleLibrary.Byrd));
        Assert.Null(library.SettingsOwnerOf("no such style"));
        Assert.Empty(library.ValuesOf(StyleLibrary.Byrd));
    }

    [Fact]
    public void PalestrinasValues_HoldTheProfileBlocks_TheLastCloseByMode_AndTheTechniqueByMode()
    {
        var library = new StyleLibrary();
        var values = library.ValuesOf(StyleLibrary.Palestrina);
        var paths = values.Select(v => v.Path).ToList();
        Assert.Equal(paths.Count, paths.Distinct().Count());
        Assert.All(values, v => Assert.False(v.Changed));

        Assert.DoesNotContain("StyleLabel", paths);
        Assert.Contains("DissonanceMethodId", paths);
        Assert.Contains("MelodicProfile/BassFourthLeapCost", paths);
        Assert.Contains("SonorityProfile/LastSonorityOtherTonesRefused", paths);
        Assert.Contains("RunProfile/LengthShares/1", paths);
        Assert.Contains("ImitationProfile/EntryLagWeights/6", paths);
        // The tables the cadence profile leaves unstated are written out, a line a mode.
        Assert.Contains("CadenceProfile/LastBassWaysDorian/FromTheFifth", paths);
        Assert.Contains("CadenceProfile/LastCloseProcedures/Phrygian/Procedure", paths);
        Assert.DoesNotContain(paths, p => p.EndsWith("/Mode", StringComparison.Ordinal));
        Assert.DoesNotContain(paths, p => p.EndsWith("/ThirdKept", StringComparison.Ordinal));

        var method = values.Single(v => v.Path == "DissonanceMethodId");
        Assert.Equal(StyleValueKind.Choice, method.Kind);
        Assert.Contains(GrammarParser.Id, method.Choices!);
        var procedure = values.Single(v => v.Path == "CadenceProfile/LastCloseProcedures/Phrygian/Procedure");
        Assert.Equal(nameof(LastCloseProcedure.MajorThirdFirst), procedure.Shipped);

        // The writing technique: one value for all modes where the eight agree, eight where they differ.
        Assert.Contains("ByLengthPitchTogether/AllModes/RockingPrice", paths);
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            Assert.Contains($"ByLengthPitchTogether/{mode}/HeldSuspensionPreference", paths);
        Assert.DoesNotContain("ByLengthPitchTogether/AllModes/HeldSuspensionPreference", paths);
        Assert.DoesNotContain("ByLengthPitchTogether/Dorian/RockingPrice", paths);

        // Roman school reads the same values; another style holds its own, without the technique's.
        Assert.Equal(paths, library.ValuesOf(StyleSettingsPresets.RomanSchool).Select(v => v.Path));
        Assert.Equal(paths, library.ValuesOf(Late).Select(v => v.Path));
        var josquin = library.ValuesOf(StyleSettingsPresets.Josquin).Select(v => v.Path).ToList();
        Assert.Contains("RuleWeightSettings/" + ModalRuleKeys.Suspension76, josquin);
        Assert.DoesNotContain(josquin, p => p.StartsWith("ByLengthPitchTogether/", StringComparison.Ordinal));
        Assert.DoesNotContain(josquin, p => p.StartsWith("MelodicProfile/", StringComparison.Ordinal));
    }

    // ── Changing a value; Restore Defaults ───────────────────────────────────────

    [Fact]
    public void AChange_IsHeldBesideTheShippedValue_AndAChangeBackIsNoChange()
    {
        var library = new StyleLibrary();
        int raised = 0;
        library.Changed += (_, _) => raised++;

        Assert.Null(library.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", "45"));
        var value = library.ValuesOf(StyleLibrary.Palestrina).Single(v => v.Path == "MelodicProfile/PeakRetouchPrice");
        Assert.Equal((30.0, 45.0, true), (value.Shipped, value.Current, value.Changed));
        Assert.Equal(1, library.ChangedCount(StyleLibrary.Palestrina));
        // The entries that read Palestrina's settings show the same change.
        Assert.Equal(1, library.ChangedCount(StyleSettingsPresets.RomanSchool));
        Assert.Equal(1, library.ChangedCount(Late));
        Assert.Equal(0, library.ChangedCount(StyleSettingsPresets.Josquin));

        Assert.Null(library.Change(StyleSettingsPresets.RomanSchool, "MelodicProfile/PeakRetouchPrice", 30));
        Assert.Equal(0, library.ChangedCount(StyleLibrary.Palestrina));
        Assert.Equal(2, raised);
    }

    [Fact]
    public void AValueThatCannotBeRead_IsRefusedInPlainWords_AndNothingChanges()
    {
        var library = new StyleLibrary();
        Assert.NotNull(library.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", "a lot"));
        Assert.NotNull(library.Change(StyleLibrary.Palestrina, "FreeVoicesAbove", "2.5"));
        Assert.NotNull(library.Change(StyleLibrary.Palestrina, "IntervalTableId", "no-such-table"));
        Assert.NotNull(library.Change(StyleLibrary.Palestrina, "RefusedDevices", "no-such-rule"));
        Assert.NotNull(library.Change(StyleLibrary.Palestrina, "NoSuchValue", 1));
        Assert.NotNull(library.Change(StyleLibrary.Byrd, "FreeVoicesAbove", 2));
        Assert.NotNull(library.Change("no such style", "FreeVoicesAbove", 2));
        Assert.Equal(0, library.ChangedCount(StyleLibrary.Palestrina));

        // The names of a set are kept in order, whatever order they are typed in.
        Assert.Null(library.Change(StyleLibrary.Palestrina, "RefusedDevices",
            library.ValuesOf(StyleLibrary.Palestrina).Single(v => v.Path == "RefusedDevices").Shipped));
        Assert.Equal(0, library.ChangedCount(StyleLibrary.Palestrina));
    }

    [Fact]
    public void RestoreDefaults_RemovesHisChangesOfOneStyle_AndLeavesAnotherStylesAlone()
    {
        var library = new StyleLibrary();
        Assert.Null(library.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45));
        Assert.Null(library.Change(StyleLibrary.Palestrina, "SonorityProfile/LastSonorityOtherTonesRefused", false));
        Assert.Null(library.Change(StyleSettingsPresets.Josquin, "FreeVoicesBelow", 2));

        Assert.Equal(2, library.RestoreDefaults(StyleLibrary.Palestrina));
        Assert.Equal(0, library.ChangedCount(StyleLibrary.Palestrina));
        Assert.All(library.ValuesOf(StyleLibrary.Palestrina), v => Assert.False(v.Changed));
        Assert.Equal(1, library.ChangedCount(StyleSettingsPresets.Josquin));
        Assert.Equal(0, library.RestoreDefaults(StyleLibrary.Palestrina));
    }

    /// <summary>Ruling C204 twenty-first amendment (2026-12-29): some of a style's values restored, the rest left as he set them.</summary>
    [Fact]
    public void RestoreDefaults_OfNamedValues_LeavesHisOtherChanges()
    {
        const string points = "ByLengthPitchTogether/AllModes/QuickFigurePointsPerHundredCrotchets", scale = "ByLengthPitchTogether/AllModes/QuickFigureMelodyWeights/Falling scale";
        var library = new StyleLibrary();
        Assert.Null(library.Change(StyleLibrary.Palestrina, points, 10));
        Assert.Null(library.Change(StyleLibrary.Palestrina, scale, 1));
        Assert.Null(library.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45));

        Assert.Equal(0, library.RestoreDefaults(StyleLibrary.Palestrina, new[] { "MelodicProfile/ThirdSkipPrice" }));
        Assert.Equal(2, library.RestoreDefaults(StyleLibrary.Palestrina, new[] { points, scale }));
        Assert.Equal("MelodicProfile/PeakRetouchPrice", Assert.Single(library.ValuesOf(StyleLibrary.Palestrina), v => v.Changed).Path);
        Assert.Equal(1, library.RestoreDefaults(StyleLibrary.Palestrina, new[] { "MelodicProfile/PeakRetouchPrice" }));
        Assert.Equal(0, library.ChangedCount(StyleLibrary.Palestrina));
    }

    /// <summary>His ruling 2026-12-29: "weights for these ornaments and flourishes for Palestrina and Lassus must have default values of
    /// zero as they do not use them." Every value of the quick figures, in both styles.</summary>
    [Theory]
    [InlineData(StyleLibrary.Palestrina)]
    [InlineData(StyleLibrary.Lassus)]
    public void TheQuickFigures_AreShippedAtZero_ForPalestrinaAndLassus(string style)
    {
        var values = new StyleLibrary().ValuesOf(style).Where(v => v.Path.Contains("/QuickFigure")).ToList();
        Assert.Equal(39, values.Count);
        Assert.All(values, v => Assert.Equal(0.0, Convert.ToDouble(v.Shipped)));
    }

    // ── The values in force ──────────────────────────────────────────────────────

    [Fact]
    public void WithNoChange_ThePresetInForceIsTheShippedPresetItself()
    {
        var library = new StyleLibrary();
        foreach (string label in StyleSettingsPresets.PresetLabels)
        {
            var shipped = StyleSettingsPresets.ShippedFor(label)!;
            Assert.Same(shipped, library.Effective(shipped));
            // And so for the library the program reads, which holds no change in a test run.
            Assert.Same(shipped, StyleSettingsPresets.For(label));
        }
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            Assert.Same(ByLengthPitchTogetherWritingSettings.ShippedFor(mode),
                library.Effective(mode, ByLengthPitchTogetherWritingSettings.ShippedFor(mode)));
    }

    [Fact]
    public void AChangeOfPalestrinas_IsInForceForBothEntriesThatReadHisSettings_AndForNoOtherStyle()
    {
        var library = new StyleLibrary();
        Assert.Null(library.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45));
        Assert.Null(library.Change(StyleLibrary.Palestrina, "CadenceProfile/LastCloseProcedures/Phrygian/Procedure",
            nameof(LastCloseProcedure.LowestVoiceFirst)));

        var late = library.Effective(StyleSettingsPresets.ShippedFor(Late)!);
        var roman = library.Effective(StyleSettingsPresets.ShippedFor(StyleSettingsPresets.RomanSchool)!);
        Assert.Equal((45.0, Late), (late.MelodicProfile!.PeakRetouchPrice, late.StyleLabel));
        Assert.Equal((45.0, StyleSettingsPresets.RomanSchool), (roman.MelodicProfile!.PeakRetouchPrice, roman.StyleLabel));
        Assert.Equal(LastCloseProcedure.LowestVoiceFirst, late.CadenceProfile!.LastCloseProcedureFor("Phrygian"));
        Assert.Equal(LastCloseProcedure.LowestVoiceFirst, late.CadenceProfile.LastCloseProcedureFor("Dorian"));
        // The line's other values stand: his share of the voices that hold the major third.
        Assert.Equal(
            PalestrinaLastCloseProcedures.ByMode.Single(l => l.Mode == "Phrygian").ThirdVoice,
            late.CadenceProfile.LastCloseLineFor("Phrygian")!.ThirdVoice);
        Assert.Same(late, library.Effective(StyleSettingsPresets.ShippedFor(Late)!));

        var josquin = StyleSettingsPresets.ShippedFor(StyleSettingsPresets.Josquin)!;
        Assert.Same(josquin, library.Effective(josquin));
        // The shipped preset is as it was.
        Assert.Equal(30.0, StyleSettingsPresets.ShippedFor(Late)!.MelodicProfile!.PeakRetouchPrice);
    }

    [Fact]
    public void ATechniqueValueForAllModes_IsInForceInEveryMode_AndAModesOwnValueInThatModeOnly()
    {
        var library = new StyleLibrary();
        Assert.Null(library.Change(StyleLibrary.Palestrina, "ByLengthPitchTogether/AllModes/RockingPrice", 450));
        Assert.Null(library.Change(StyleLibrary.Palestrina, "ByLengthPitchTogether/Phrygian/HeldSuspensionPreference", 99));
        Assert.Null(library.Change(StyleLibrary.Palestrina, "ByLengthPitchTogether/Lydian/MovePrices/TurnBack", -9));

        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
        {
            var shipped = ByLengthPitchTogetherWritingSettings.ShippedFor(mode);
            var inForce = library.Effective(mode, shipped);
            Assert.Equal(450, inForce.RockingPrice);
            Assert.Equal(mode == "Phrygian" ? 99 : shipped.HeldSuspensionPreference, inForce.HeldSuspensionPreference);
            Assert.Equal(mode == "Lydian" ? -9 : shipped.MovePrices.TurnBack, inForce.MovePrices.TurnBack);
            Assert.Equal(600, shipped.RockingPrice);
        }
        // A change of a style's own values leaves the technique's settings the shipped ones.
        var other = new StyleLibrary();
        Assert.Null(other.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45));
        Assert.Same(ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian"),
            other.Effective("Dorian", ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian")));
    }

    [Fact]
    public void TheLibraryTheProgramReads_PutsAChangeInForce_ForTheComposingCodesTwoDoors()
    {
        try
        {
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45));
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Palestrina, "ByLengthPitchTogether/Hypodorian/ConsonantFourthWeight", 9));

            Assert.Equal(45.0, StyleSettingsPresets.For(Late)!.MelodicProfile!.PeakRetouchPrice);
            Assert.Equal(45.0, StyleSettingsPresets.For(StyleSettingsPresets.RomanSchool)!.MelodicProfile!.PeakRetouchPrice);
            Assert.Equal(30.0, StyleSettingsPresets.ShippedFor(Late)!.MelodicProfile!.PeakRetouchPrice);
            Assert.Equal(9, ByLengthPitchTogetherWritingSettings.For(ChantMode.Dorian, ModeAmbitus.Plagal).ConsonantFourthWeight);
            Assert.Equal(13, ByLengthPitchTogetherWritingSettings.For(ChantMode.Dorian, ModeAmbitus.Authentic).ConsonantFourthWeight);
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Palestrina);
        }
        Assert.Same(StyleSettingsPresets.ShippedFor(Late), StyleSettingsPresets.For(Late));
    }

    // ── The file ─────────────────────────────────────────────────────────────────

    [Fact]
    public void TheFile_KeepsOnlyTheValuesHeChanged_AndAnotherCopyReadsThem()
    {
        string path = Path.Combine(_dir, "StyleLibrary.json");
        var library = new StyleLibrary();
        library.LoadFrom(path);
        Assert.False(File.Exists(path));
        Assert.True(library.KeepsChanges);

        Assert.Null(library.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45));
        Assert.Null(library.Change(StyleLibrary.Palestrina, "SonorityProfile/LastSonorityOtherTonesRefused", false));
        Assert.Null(library.Change(StyleLibrary.Palestrina, "ByLengthPitchTogether/AllModes/RockingPrice", 450));
        Assert.Null(library.Change(StyleSettingsPresets.Josquin, "IntervalTableId", IntervalTables.Medieval.Id));

        string text = File.ReadAllText(path);
        Assert.Contains("\"Style\": \"Palestrina\"", text);
        Assert.Contains("\"Idiom\": \"Diatonic Modality\"", text);
        Assert.Contains("\"Kind\": \"Polyphony\"", text);
        Assert.Contains("\"MelodicProfile/PeakRetouchPrice\": 45", text);
        Assert.Contains("\"SonorityProfile/LastSonorityOtherTonesRefused\": false", text);
        Assert.Contains("\"IntervalTableId\": \"medieval\"", text);
        Assert.DoesNotContain("BassFourthLeapCost", text);
        Assert.False(File.Exists(path + ".writing"));

        var another = new StyleLibrary();
        another.LoadFrom(path);
        Assert.Equal(3, another.ChangedCount(StyleLibrary.Palestrina));
        Assert.Equal(1, another.ChangedCount(StyleSettingsPresets.Josquin));
        Assert.Equal(0, another.UnreadCount);
        Assert.Equal(45.0, another.Effective(StyleSettingsPresets.ShippedFor(Late)!).MelodicProfile!.PeakRetouchPrice);
        Assert.Equal(450, another.Effective("Lydian", ByLengthPitchTogetherWritingSettings.ShippedFor("Lydian")).RockingPrice);

        // Restore Defaults takes the style out of the file; the other style stays.
        Assert.Equal(3, another.RestoreDefaults(StyleLibrary.Palestrina));
        string after = File.ReadAllText(path);
        Assert.DoesNotContain("Palestrina", after);
        Assert.Contains("\"Style\": \"Josquin\"", after);
    }

    [Fact]
    public void WhatTheFileHoldsThatThisCopyCannotRead_IsCounted_NotPutInForce_AndLeftInTheFile()
    {
        string path = Path.Combine(_dir, "StyleLibrary.json");
        File.WriteAllText(path, """
            {
              "Version": 1,
              "Styles": [
                {
                  "Idiom": "Diatonic Modality",
                  "Kind": "Polyphony",
                  "Style": "Palestrina",
                  "ChangedValues": {
                    "MelodicProfile/PeakRetouchPrice": 45,
                    "MelodicProfile/AValueOfAnotherCopy": 7,
                    "FreeVoicesAbove": "many"
                  }
                },
                {
                  "Idiom": "Diatonic Modality",
                  "Kind": "Polyphony",
                  "Style": "A style of another copy",
                  "ChangedValues": { "FreeVoicesAbove": 2 }
                }
              ]
            }
            """);

        var library = new StyleLibrary();
        library.LoadFrom(path);
        Assert.Equal(1, library.ChangedCount(StyleLibrary.Palestrina));
        Assert.Equal(3, library.UnreadCount);

        Assert.Null(library.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 50));
        string text = File.ReadAllText(path);
        Assert.Contains("\"MelodicProfile/PeakRetouchPrice\": 50", text);
        Assert.Contains("\"MelodicProfile/AValueOfAnotherCopy\": 7", text);
        Assert.Contains("\"FreeVoicesAbove\": \"many\"", text);
        Assert.Contains("\"Style\": \"A style of another copy\"", text);
    }

    [Fact]
    public void ACopyThatMayNotWrite_ReadsTheFile_AndLeavesItAsItIs()
    {
        string path = Path.Combine(_dir, "StyleLibrary.json");
        var writer = new StyleLibrary();
        writer.LoadFrom(path);
        Assert.Null(writer.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 45));
        string before = File.ReadAllText(path);

        var reader = new StyleLibrary();
        reader.LoadFrom(path, mayWrite: false);
        Assert.False(reader.KeepsChanges);
        Assert.Equal(1, reader.ChangedCount(StyleLibrary.Palestrina));
        Assert.Null(reader.Change(StyleLibrary.Palestrina, "MelodicProfile/PeakRetouchPrice", 60));
        Assert.Equal(60.0, reader.Effective(StyleSettingsPresets.ShippedFor(Late)!).MelodicProfile!.PeakRetouchPrice);
        Assert.Equal(before, File.ReadAllText(path));
    }
}

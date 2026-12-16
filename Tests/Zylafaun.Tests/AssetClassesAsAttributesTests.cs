using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Resources.Tunings;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Colors;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Palettes;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D252 seventeenth amendment (his words 2026-12-15: "Meters, cadences, melodies, rhythms,
/// counterpoint agents, motifs, rows, ID fixie, Leitmotifs, tunings, and idioms should all
/// be available as attributes. Their sememes correspond to their asset classes") and D258
/// twelfth amendment ("Library attributes should be at the top of the available drop
/// list, so that's what [it] is showing when the studio opens"), and D252 eighteenth
/// amendment ("The assets should be in the library of attributes").
/// </summary>
public class AssetClassesAsAttributesTests
{
    [Theory]
    [InlineData(AssetAttributes.MeterKind, ZySymbol.Meter)]
    [InlineData(AssetAttributes.CadenceKind, ZySymbol.Cadence)]
    [InlineData(AssetAttributes.MelodyKind, ZySymbol.Melody)]
    [InlineData(AssetAttributes.RhythmKind, ZySymbol.Rhythm)]
    [InlineData(AssetAttributes.RhythmicCellKind, ZySymbol.RhythmicCells)]
    [InlineData(AssetAttributes.CounterpointAgentKind, ZySymbol.CounterpointAgent)]
    [InlineData(AssetAttributes.MotifKind, ZySymbol.Motif)]
    [InlineData(AssetAttributes.RowKind, ZySymbol.Row)]
    [InlineData(AssetAttributes.IdeeFixeKind, ZySymbol.IdeeFixe)]
    [InlineData(AssetAttributes.LeitmotifKind, ZySymbol.Leitmotif)]
    [InlineData(AssetAttributes.TuningKind, ZySymbol.Tuning)]
    [InlineData(AssetAttributes.IdiomKind, ZySymbol.Idiom)]
    public void EveryAssetClass_HasTheSememeOfItsClass(string kind, ZySymbol sememe)
    {
        Assert.Equal(sememe, AssetAttributes.SymbolOf(kind));
        Assert.False(ZySymbolGroups.IsSentinel(sememe));
    }

    [Fact]
    public void TheMusicaSeminaFolders_GiveTheirKinds()
    {
        Assert.Equal(AssetAttributes.MotifKind, AssetAttributes.KindOfFolder(SententiaeMusicae.Motifs));
        Assert.Equal(AssetAttributes.RowKind, AssetAttributes.KindOfFolder(SententiaeMusicae.Rows));
        Assert.Equal(AssetAttributes.IdeeFixeKind, AssetAttributes.KindOfFolder(SententiaeMusicae.IdeeFixe));
        Assert.Equal(AssetAttributes.LeitmotifKind, AssetAttributes.KindOfFolder(SententiaeMusicae.Leitmotifs));
        Assert.Null(AssetAttributes.KindOfFolder(""));
    }

    [Fact]
    public void AMeter_BecomesAnAttributeNamedByItsSignatureAndGrouping_AndItsCopyReadsBack()
    {
        var signature = new TimeSignature(5, 4);
        var beats = new BeatMap(signature);
        beats.SetAccents(1, new[] { 1.0, 0.5, 0.8, 0.5, 0.5 });
        var meter = new ZyMeter(signature, beats, "meter-id", "5-4_2plus3");

        Assert.Equal("5/4 2+3", AssetAttributes.NameOf(meter));
        Assert.Equal("4/4", AssetAttributes.NameOf(new ZyMeter(new TimeSignature(4, 4), null, null, "4-4_Standard")));

        var attribute = AssetAttributes.Make(meter);
        Assert.Equal("5/4 2+3", attribute.Name);
        Assert.Equal(ZySymbol.Meter, attribute.PrimarySymbol);
        var back = Assert.IsType<ZyMeter>(AssetAttributes.AssetOf(attribute));
        Assert.Equal(signature, back.Signature);
        Assert.Equal(new[] { 1.0, 0.5, 0.8, 0.5, 0.5 }, back.BeatMap.GetAccents(1));

        // It is found by its signature among the atom tags, as a rhythm is.
        var found = new AttributeSearchIndex(new[] { attribute }).Search("? ? 5/4");
        Assert.Equal(new[] { 0 }, found.Attributes);
    }

    [Fact]
    public void ATuning_BecomesAnAttribute_AndItsCopyReadsBack()
    {
        var tuning = TuningAsset.EqualTemperament("Test ET");
        var attribute = AssetAttributes.Make(tuning);
        Assert.Equal(ZySymbol.Tuning, attribute.PrimarySymbol);
        var back = Assert.IsType<TuningAsset>(AssetAttributes.AssetOf(attribute));
        Assert.Equal(tuning.ScaleFileText, back.ScaleFileText);
    }

    [Fact]
    public void ARecordedIdiom_BecomesAnAttribute_AndItsCopyReadsBack()
    {
        var idiom = new IdiomAsset { Name = "Test idiom", IdiomName = "Diatonic Modal", StyleName = "Late Renaissance", Weight = 0.5 };
        var attribute = AssetAttributes.Make(idiom);
        Assert.Equal(ZySymbol.Idiom, attribute.PrimarySymbol);
        var back = Assert.IsType<IdiomAsset>(AssetAttributes.AssetOf(attribute));
        Assert.Equal("Test idiom", back.Name);
        Assert.Equal("Late Renaissance", back.StyleName);
    }

    [Fact]
    public void ACounterpointAgent_BecomesAnAttribute_AndItsCopyReadsBack()
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Test agent", new List<TextureUnitEntry> { new("organum-a", 1.0) });
        var attribute = AssetAttributes.Make(agent);
        Assert.Equal(ZySymbol.CounterpointAgent, attribute.PrimarySymbol);
        var back = Assert.IsType<CounterpointStyleAgentDefinition>(AssetAttributes.AssetOf(attribute));
        Assert.Equal(agent.AgentId, back.AgentId);
        Assert.Equal("Test agent", back.Name);
    }

    [Fact]
    public void InAFolderOfMusicaSemina_ARowAndAMelodyAreToldApartByTheirCopies()
    {
        var row = ToneRowResource.Create(Enumerable.Range(0, 12)) with { ResourceNameId = "Test row" };
        var asRow = AssetAttributes.Make(AssetAttributes.RowKind, row.ResourceNameId, row);
        Assert.Equal(ZySymbol.Row, asRow.PrimarySymbol);
        var backRow = Assert.IsType<ToneRowResource>(AssetAttributes.AssetOf(asRow));
        Assert.Equal(Enumerable.Range(0, 12), backRow.Row);

        // A tone row filed in Leitmotifs is a leitmotif; its copy is still a row.
        var asLeitmotif = AssetAttributes.Make(AssetAttributes.LeitmotifKind, row.ResourceNameId, row);
        Assert.Equal(ZySymbol.Leitmotif, asLeitmotif.PrimarySymbol);
        Assert.IsType<ToneRowResource>(AssetAttributes.AssetOf(asLeitmotif));

        var melody = new MelodyAsset
        {
            Bars = ImmutableArray<ChannelBar>.Empty,
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = default,
            ChannelKey = 0,
            ResourceNameId = "Test motif",
            TotalChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
        };
        var asMotif = AssetAttributes.Make(AssetAttributes.MotifKind, melody.ResourceNameId, melody);
        Assert.Equal(ZySymbol.Motif, asMotif.PrimarySymbol);
        var backMelody = Assert.IsType<MelodyAsset>(AssetAttributes.AssetOf(asMotif));
        Assert.Equal("Test motif", backMelody.ResourceNameId);
    }

    [Fact]
    public void TheNewSememes_TakeTheColorsOfTheirAssetTypes_AndCadenceKeepsItsOwn()
    {
        Assert.Equal(AttributeTypeColors.Of(AttributeType.Meters), SememeColors.Of(ZySymbol.Meter));
        Assert.Equal(AttributeTypeColors.Of(AttributeType.Tunings), SememeColors.Of(ZySymbol.Tuning));
        Assert.Equal(AttributeTypeColors.Of(AttributeType.Rows), SememeColors.Of(ZySymbol.Row));
        Assert.NotEqual(AttributeTypeColors.Of(AttributeType.Cadences), SememeColors.Of(ZySymbol.Cadence));
        Assert.NotEqual(AttributeTypeColors.PassiveOutline, SememeColors.Of(ZySymbol.Idiom));
    }

    [Fact]
    public void TheCatalog_OffersTheLibraryAttributes_ThenRhythmicCellAndRhythm_AndNoEntryForTheOtherClasses()
    {
        // D252 eighteenth amendment: the assets stand in the library of attributes, not
        // in drop-list entries of their own; Rhythmic Cell and Rhythm stay as before.
        Assert.Equal(
            new[] { PaletteCandidateCatalog.AttributesKey, AssetAttributes.RhythmicCellKind, AssetAttributes.RhythmKind },
            PaletteCandidateCatalog.Types.Select(t => t.Key));
    }

    [Fact]
    public void TheLibrary_ListsTheAssetsAsAttributesOfTheirClasses_AmongTheStoredAttributes_InListOrder()
    {
        var stored = new ZyAttribute { Name = "Final", PrimarySymbol = ZySymbol.Cadence };
        var tuning = AssetAttributes.Make(TuningAsset.EqualTemperament("Test ET"));
        var meter = AssetAttributes.Make(new ZyMeter(new TimeSignature(3, 4), null, null, "3-4_Standard"));
        var agent = AssetAttributes.Make(CounterpointStyleAgentDefinition.CreateNew(
            "Test agent", new List<TextureUnitEntry> { new("organum-a", 1.0) }));

        using var library = SystemAttributeLibrary.UseStandIn(stored);
        using var assets = PaletteCandidateCatalog.UseAssetStandIn(tuning, meter, agent);

        var listed = PaletteCandidateCatalog.ByKey(PaletteCandidateCatalog.AttributesKey)!.Enumerate(null);

        // The stored attribute is a System reference; each asset has none until it is
        // put on a palette, and its Sememe is its class.
        Assert.Equal(4, listed.Count);
        Assert.Equal(PaletteScope.System, listed.Single(c => c.Attribute == stored).Reference!.Scope);
        Assert.All(listed.Where(c => c.Attribute != stored), c =>
        {
            Assert.Null(c.Reference);
            Assert.NotNull(AssetAttributes.AssetAtomOf(c.Attribute));
            Assert.Equal(c.Attribute.Name, c.Display);
        });
        Assert.Equal(
            AttributeClassification.InListOrder(new[] { stored, tuning, meter, agent }).Select(a => a.Name),
            listed.Select(c => c.Attribute.Name));
    }

    [Fact]
    public void AnAsset_TheSystemLibraryHoldsAnAttributeOfAlready_IsListedOnce_AsThatAttribute()
    {
        var tuning = AssetAttributes.Make(TuningAsset.EqualTemperament("Test ET"));
        // Put on a palette before, under another name because the first was taken.
        var held = tuning.Clone();
        held.Name = "Test ET 2";

        using var library = SystemAttributeLibrary.UseStandIn(held);
        using var assets = PaletteCandidateCatalog.UseAssetStandIn(tuning);

        var listed = PaletteCandidateCatalog.ByKey(PaletteCandidateCatalog.AttributesKey)!.Enumerate(null);
        var only = Assert.Single(listed);
        Assert.Equal("Test ET 2", only.Attribute.Name);
        Assert.NotNull(only.Reference);
    }

    [Fact]
    public void WithAStandInLibrary_AndNoAssetsGiven_TheLibraryListsNoneOfTheUsersAssets()
    {
        using var library = SystemAttributeLibrary.UseStandIn(new ZyAttribute { Name = "Final", PrimarySymbol = ZySymbol.Cadence });
        var listed = PaletteCandidateCatalog.ByKey(PaletteCandidateCatalog.AttributesKey)!.Enumerate(null);
        Assert.Equal("Final", Assert.Single(listed).Attribute.Name);
    }

    [Fact]
    public void TheUsersOwnAssets_EachBecomeAnAttributeOfItsClass_WithoutAReference()
    {
        // His stores, read only: every asset made into an attribute stands for its asset.
        var all = PaletteCandidateCatalog.Assets().ToList();
        Assert.All(all, c =>
        {
            Assert.Null(c.Reference);
            var atom = AssetAttributes.AssetAtomOf(c.Attribute);
            Assert.NotNull(atom);
            Assert.Equal(AssetAttributes.SymbolOf(atom!.AssetKind), c.Attribute.PrimarySymbol);
        });
        Assert.Contains(all, c => c.Attribute.PrimarySymbol == ZySymbol.RhythmicCells);
    }

    [Fact]
    public void TheStudio_OpensOnLibraryAttribute_AtTheTopOfTheDropList_WithNewAttributeUnderIt()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
            };
            studio.CloseAskOverride = _ => true;
            studio.Show();
            try
            {
                Pump();
                var entries = studio.CandidateTypeList.Items.OfType<PaletteCandidateType>().ToList();
                Assert.Equal(PaletteCandidateCatalog.AttributesKey, entries[0].Key);
                Assert.Equal("NewAttribute", entries[1].Key);
                Assert.Same(entries[0], studio.CandidateTypeList.SelectedItem);
                // The Search lane and its three lists show at once.
                Assert.Equal(Visibility.Visible, studio.AttributeSearchBox.Visibility);
                Assert.Equal(Visibility.Visible, studio.SememeTagList.Visibility);
                Assert.Equal(Visibility.Visible, studio.AtomTagList.Visibility);
            }
            finally
            {
                studio.Close();
            }
        });
    }

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }
}

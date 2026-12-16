using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Palettes;
using Zylafaun.Views.Controls.Palettes;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D252 sixteenth amendment (his words 2026-12-13: "palettes hold attributes only, assets
/// added to palettes are first converted into attributes"; the attribute holds a copy of
/// the asset): what an asset becomes, where it goes, what a second adding does, the
/// palettes saved before, and the Palette Creation Studio. A library of the test's own
/// stands in for the system attribute library wherever one is written.
/// </summary>
public class AssetAttributesTests
{
    private static RhythmAsset Habanera => SystemTraditionalRhythms.All.First(r => r.ResourceNameId == "Habanera");
    private static RhythmCell Gallop => SystemRhythmCells.ByName("Gallop")!;

    private static bool Never(IReadOnlyList<string> _) => throw new Xunit.Sdk.XunitException("Nothing was to be asked.");

    // ── The copy ────────────────────────────────────────────────────────────

    [Fact]
    public void EveryCellOfTheProgram_IsReadBackWhole()
    {
        Assert.Equal(49, SystemRhythmCells.All.Count);
        foreach (var cell in SystemRhythmCells.All)
        {
            var back = Assert.IsType<RhythmCell>(AssetAttributes.Read(
                AssetAttributes.RhythmicCellKind, AssetAttributes.Write(cell)));

            Assert.Equal(cell.Name, back.Name);
            Assert.Equal(cell.AuthoredUnitDenominator, back.AuthoredUnitDenominator);
            Assert.Equal(cell.TotalChronons, back.TotalChronons);
            Assert.Equal(cell.TotalUnits, back.TotalUnits);
            Assert.Equal(cell.HasTuplet, back.HasTuplet);
            Assert.Equal(cell.Lengths.ToArray(), back.Lengths.ToArray());
            Assert.Equal(cell.Onsets.ToArray(), back.Onsets.ToArray());
            Assert.Equal(cell.Events.Select(e => e.Chronons), back.Events.Select(e => e.Chronons));
            Assert.Equal(cell.Events.Select(e => e.Note.WrittenValue), back.Events.Select(e => e.Note.WrittenValue));
            Assert.Equal(cell.Events.Select(e => e.Note.Tie), back.Events.Select(e => e.Note.Tie));
        }
    }

    [Fact]
    public void EveryRhythmOfTheProgram_IsReadBackWhole()
    {
        foreach (var rhythm in SystemTraditionalRhythms.All)
        {
            string text = AssetAttributes.Write(rhythm)!;
            var back = Assert.IsType<RhythmAsset>(AssetAttributes.Read(AssetAttributes.RhythmKind, text));
            Assert.Equal(text, AssetAttributes.Write(back));
            Assert.Equal(rhythm.ResourceNameId, back.ResourceNameId);
            Assert.Equal(rhythm.Signature, back.Signature);
            Assert.Equal(rhythm.UpbeatPositions, back.UpbeatPositions);
            Assert.Equal(rhythm.EnumerateNotes(), back.EnumerateNotes());
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"Name\":\"x\",\"Unit\":0,\"Lengths\":[1]}")]
    [InlineData("{\"Name\":\"x\",\"Unit\":8,\"Notes\":[{\"Value\":0}]}")]
    public void ATextThatIsNoAsset_ReadsAsNone(string? text)
    {
        Assert.Null(AssetAttributes.Read(AssetAttributes.RhythmKind, text));
        Assert.Null(AssetAttributes.Read(AssetAttributes.RhythmicCellKind, text));
        Assert.Null(AssetAttributes.Read("Meters", text));
    }

    // ── The attribute ───────────────────────────────────────────────────────

    [Fact]
    public void ARhythmBecomesAnAttributeOfItsName_SememeRhythm_WithOneAtomHoldingIt()
    {
        var attribute = AssetAttributes.Make(Habanera);

        Assert.Equal("Habanera", attribute.Name);
        Assert.Equal(ZySymbol.Rhythm, attribute.PrimarySymbol);
        Assert.Equal(BasicCurveShape.None, attribute.TimeShape);
        Assert.Equal(TimeShapeTarget.None, attribute.TimeShapeTarget);
        var atom = Assert.Single(attribute.Atoms);
        Assert.Equal(ZySymbol.Rhythm, atom.Symbol);
        Assert.Equal("Asset", atom.ValueType);
        Assert.Equal("Rhythm: Habanera", atom.DisplayText);

        Assert.Equal(ZySymbol.RhythmicCells, AssetAttributes.Make(Gallop).PrimarySymbol);

        // Whole again out of the library's file.
        var back = SystemAttributeLibrary.Deserialize(SystemAttributeLibrary.Serialize(new[] { attribute })).Single();
        Assert.Equal(attribute.ComputeContentHash(), back.ComputeContentHash());
        Assert.Equal(AssetAttributes.Write(Habanera), AssetAttributes.Write(AssetAttributes.AssetOf(back)));
    }

    [Fact]
    public void AnAttributeStandsForAnAsset_OnlyWhenItsSememeSaysSo_AndItHoldsOne()
    {
        var attribute = AssetAttributes.Make(Habanera);
        Assert.IsType<RhythmAsset>(AssetAttributes.AssetOf(attribute));

        // Another atom beside it changes nothing.
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64", Value = "96" });
        Assert.IsType<RhythmAsset>(AssetAttributes.AssetOf(attribute));

        // A second rhythm: which one it stands for cannot be said.
        attribute.Atoms.Add(AssetAttributes.Make(SystemTraditionalRhythms.All[0]).Atoms[0]);
        Assert.Null(AssetAttributes.AssetOf(attribute));

        var cadence = AssetAttributes.Make(Habanera);
        cadence.PrimarySymbol = ZySymbol.Cadence;
        Assert.Null(AssetAttributes.AssetOf(cadence));
        Assert.Null(AssetAttributes.AssetOf(new ZyAttribute { Name = "bare", PrimarySymbol = ZySymbol.Rhythm }));
    }

    // ── Entering it, and entering it again ──────────────────────────────────

    private static (Composition Composition, IAttributeStore Store) Empty()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        return (composition, new CompositionAttributes(composition));
    }

    [Fact]
    public void TheSameAssetAgain_UsesTheAttributeThereIs()
    {
        var (composition, store) = Empty();
        var made = new[] { AssetAttributes.Make(Habanera), AssetAttributes.Make(Gallop) };

        Assert.Equal(new[] { "Habanera", "Gallop" }, AssetAttributes.PutInto(store, made, Never));
        Assert.Equal(new[] { "Habanera", "Gallop" }, AssetAttributes.PutInto(store, made, Never));
        Assert.Equal(2, composition.Attributes.Count);

        // Saved again without a change, a rhythm has only a new date.
        var sameButLater = AssetAttributes.Make(Habanera with { CreatedUtc = new DateTime(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc) });
        Assert.Equal(new[] { "Habanera" }, AssetAttributes.PutInto(store, new[] { sameButLater }, Never));
    }

    [Fact]
    public void AnAssetChangedSince_AsksOnce_AndOnlyAYesUpdates_KeepingWhatElseTheAttributeHolds()
    {
        var (composition, store) = Empty();
        AssetAttributes.PutInto(store, new[] { AssetAttributes.Make(Habanera) }, Never);
        composition.Attributes["Habanera"]!.Atoms.Add(new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64", Value = "96" });

        var changed = Habanera with { Onsets = Habanera.Onsets.RemoveAt(0) };
        int attacks = Habanera.Onsets.Length;
        int Held() => ((RhythmAsset)AssetAttributes.AssetOf(composition.Attributes["Habanera"])!).Onsets.Length;

        var asked = new List<string>();
        bool Answer(IReadOnlyList<string> names, bool answer) { asked.AddRange(names); return answer; }

        Assert.Equal(new[] { "Habanera" }, AssetAttributes.PutInto(store, new[] { AssetAttributes.Make(changed) }, n => Answer(n, false)));
        Assert.Equal(new[] { "Habanera" }, asked);
        Assert.Equal(attacks, Held());

        Assert.Equal(new[] { "Habanera" }, AssetAttributes.PutInto(store, new[] { AssetAttributes.Make(changed) }, n => Answer(n, true)));
        Assert.Equal(attacks - 1, Held());
        Assert.Equal(2, composition.Attributes["Habanera"]!.Atoms.Count);
        Assert.Single(composition.Attributes);
    }

    [Fact]
    public void ANameTakenByAnotherAttribute_TakesTheNextNumber_AndIsFoundUnderItAgain()
    {
        var (composition, store) = Empty();
        composition.Attributes.TryAdd(new ZyAttribute { Name = "habanera", PrimarySymbol = ZySymbol.Cadence });

        Assert.Equal(new[] { "Habanera 2" }, AssetAttributes.PutInto(store, new[] { AssetAttributes.Make(Habanera) }, Never));
        Assert.Equal(new[] { "Habanera 2" }, AssetAttributes.PutInto(store, new[] { AssetAttributes.Make(Habanera) }, Never));
        Assert.Equal(2, composition.Attributes.Count);
        Assert.Equal(ZySymbol.Cadence, composition.Attributes["Habanera"]!.PrimarySymbol);
    }

    // ── The palettes saved before ───────────────────────────────────────────

    private const string OlderStore = """
        {
          "Palettes": [
            { "EditorKey": "Palette", "Name": "Cells", "Scope": "System", "ButtonHeight": 36, "IsUserExtensible": true,
              "Buttons": [
                { "Scope": "System", "Kind": "Asset", "TypeKey": "RhythmicCells", "TargetId": "Gallop", "IsComplete": true },
                { "Scope": "System", "Kind": "Asset", "TypeKey": "RhythmicCells", "TargetId": "Dotted", "IsComplete": true, "AddedByUser": true } ] },
            { "EditorKey": "Palette", "Name": "Mixed", "Scope": "System", "ButtonHeight": 24, "IsUserExtensible": false,
              "Buttons": [
                { "Scope": "System", "Kind": "Attribute", "TypeKey": "", "TargetId": "Mine", "IsComplete": true },
                { "Scope": "System", "Kind": "Asset", "TypeKey": "Rhythms", "TargetId": "Habanera", "IsComplete": true },
                { "Scope": "System", "Kind": "Asset", "AssetCategoryName": "Rhythms", "TargetId": "Deleted since", "IsComplete": true },
                { "Scope": "System", "Kind": "Asset", "TypeKey": "RhythmicCells", "TargetId": "Gallop", "IsComplete": true } ] }
          ]
        }
        """;

    private static object? Find(string? kind, string name) => kind == AssetAttributes.RhythmKind
        ? SystemTraditionalRhythms.All.FirstOrDefault(r => r.ResourceNameId == name)
        : SystemRhythmCells.ByName(name);

    /// <summary>A library kept in a file of the test's own.</summary>
    private sealed class FileLibrary : IAttributeStore
    {
        private readonly AttributeIndex _held = new();
        private readonly string _path;
        private readonly bool _writes;
        public FileLibrary(string path, bool writes, params ZyAttribute[] attributes)
        {
            _path = path;
            _writes = writes;
            foreach (var attribute in attributes) _held.TryAdd(attribute);
            File.WriteAllText(path, SystemAttributeLibrary.Serialize(_held));
        }
        public int Count => _held.Count;
        public ZyAttribute? Get(string name) => _held[name];
        public int AddAll(IReadOnlyList<ZyAttribute> attributes)
        {
            int added = attributes.Count(_held.TryAdd);
            if (_writes) File.WriteAllText(_path, SystemAttributeLibrary.Serialize(_held));
            return added;
        }
        public bool TryApplyChanges(string name, ZyAttribute changed) => throw new NotSupportedException();
    }

    private static void InAFolder(Action<string, string, string> body)
    {
        string folder = Path.Combine(Path.GetTempPath(), "ZylafaunPalettes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string palettes = Path.Combine(folder, "Palettes.json");
            File.WriteAllText(palettes, OlderStore);
            body(folder, palettes, Path.Combine(folder, "Library.json"));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void SavedPalettesHoldingAssets_AreConvertedOnce_OrderAndMarksKept_AndBothFilesCopiedFirst()
    {
        InAFolder((folder, palettes, libraryPath) =>
        {
            var library = new FileLibrary(libraryPath, writes: true, new ZyAttribute { Name = "Mine", PrimarySymbol = ZySymbol.Cadence });
            string libraryBefore = File.ReadAllText(libraryPath);

            var outcome = SavedPaletteConversion.ConvertFile(palettes, libraryPath, library, Find);

            Assert.NotNull(outcome);
            Assert.Equal(2, outcome!.Palettes);
            Assert.Equal(4, outcome.Buttons);
            Assert.Equal(new[] { "Rhythms: Deleted since" }, outcome.NotFound);
            Assert.Equal(4, library.Count);   // Mine, Gallop, Dotted, Habanera: Gallop once

            string text = File.ReadAllText(palettes);
            Assert.DoesNotContain("TypeKey", text);
            Assert.DoesNotContain("Kind", text);
            var read = PaletteAssetRegistry.Deserialize(text);
            Assert.Equal(new[] { "Cells", "Mixed" }, read.Select(p => p.Name));
            Assert.Equal(new[] { 36.0, 24.0 }, read.Select(p => p.ButtonHeight));
            Assert.Equal(new[] { true, false }, read.Select(p => p.IsUserExtensible));
            Assert.Equal(new[] { "Gallop", "Dotted" }, read[0].Buttons.Select(b => b.TargetId));
            Assert.Equal(new[] { false, true }, read[0].Buttons.Select(b => b.AddedByUser));
            Assert.Equal(new[] { "Mine", "Habanera", "Deleted since", "Gallop" }, read[1].Buttons.Select(b => b.TargetId));

            string[] copies = Directory.GetFiles(folder, "*.before-attributes-*.json");
            Assert.Equal(2, copies.Length);
            Assert.Contains(copies, path => File.ReadAllText(path) == OlderStore);
            Assert.Contains(copies, path => File.ReadAllText(path) == libraryBefore);

            // The next start finds nothing to do.
            Assert.Null(SavedPaletteConversion.ConvertFile(palettes, libraryPath, library, Find));
            Assert.Equal(2, Directory.GetFiles(folder, "*.before-attributes-*.json").Length);
        });
    }

    [Fact]
    public void WhenTheLibraryCannotBeWritten_ThePalettesStayAsTheyWere()
    {
        InAFolder((_, palettes, libraryPath) =>
        {
            var library = new FileLibrary(libraryPath, writes: false);
            Assert.Null(SavedPaletteConversion.ConvertFile(palettes, libraryPath, library, Find));
            Assert.Equal(OlderStore, File.ReadAllText(palettes));
        });
    }

    // ── The studio ──────────────────────────────────────────────────────────

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static void Click(System.Windows.Controls.Primitives.ButtonBase button)
    {
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));
        Pump();
    }

    private static PaletteCandidate CandidateOf(object row) =>
        (PaletteCandidate)row.GetType().GetProperty("Candidate")!.GetValue(row)!;

    private static void AddCell(PaletteCreationStudioDialog studio, string name)
    {
        studio.AvailableList.UnselectAll();
        studio.AvailableList.SelectedItem = studio.AvailableList.Items.Cast<object>().First(row => CandidateOf(row).Attribute.Name == name);
        Pump();
        Assert.NotNull(studio.PreviewVisualBox.Child);   // the preview draws the cell before any attribute exists
        Click(studio.AddButton);
    }

    private static void WithStudio(Composition composition, Action<PaletteCreationStudioDialog> body) =>
        TestApplication.RunOnApplicationThread(() =>
        {
            using var library = SystemAttributeLibrary.UseStandIn();
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => composition,
            };
            studio.CloseAskOverride = _ => true;
            studio.StartOverAskOverride = _ => true;
            studio.NoticeOverride = _ => { };
            studio.UpdateAskOverride = _ => throw new Xunit.Sdk.XunitException("Nothing was to be asked.");
            studio.Show();
            try
            {
                Pump();
                // The studio opens on Library Attribute (D258 twelfth amendment); these
                // tests work on the rhythmic cells, picked as a pick by hand would.
                studio.CandidateTypeList.SelectedItem = PaletteCandidateCatalog.ByKey(PaletteCandidateCatalog.RhythmicCellsKey);
                typeof(PaletteCreationStudioDialog)
                    .GetMethod("CandidateTypeList_SelectedItemChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                    .Invoke(studio, new object?[] { studio.CandidateTypeList, EventArgs.Empty });
                Pump();
                body(studio);
            }
            finally
            {
                if (studio.ButtonMenu is { } menu) menu.IsOpen = false;
                try { studio.Close(); } catch (InvalidOperationException) { }
            }
        });

    [Fact]
    public void InTheStudio_ACellAddedGoesWhereTheSystemLocalButtonPoints_AndItsButtonIsAnAttributes()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        WithStudio(composition, studio =>
        {
            // The studio opens on Rhythmic Cell, on System.
            AddCell(studio, "Gallop");
            Assert.Equal("System attribute: Gallop", Assert.Single(studio.PaletteButtons).ToString());
            Assert.Equal(Gallop.ToString(), AssetAttributes.AssetOf(SystemAttributeLibrary.Instance.Get("Gallop"))!.ToString());
            Assert.Equal(1, studio.PaletteShown!.ButtonCount);
            Assert.Empty(composition.Attributes);

            // Ctrl+Z takes the button off; the attribute stays, and is used again.
            Assert.True(studio.Undo());
            Assert.Empty(studio.PaletteButtons);
            AddCell(studio, "Gallop");
            Assert.Single(SystemAttributeLibrary.Instance.GetAll());
            Assert.Single(studio.PaletteButtons);

            // On Local, into the composition.
            Click(studio.StartOverButton);
            Click(studio.ScopeToggle);
            AddCell(studio, "Dotted");
            Assert.Equal("Local attribute: Dotted", Assert.Single(studio.PaletteButtons).ToString());
            Assert.NotNull(composition.Attributes["Dotted"]);
            Assert.Single(SystemAttributeLibrary.Instance.GetAll());
        });
    }

    [Fact]
    public void InTheStudio_ARhythmsButtonOffersTheEditorAndTheRhythmStudio_AndTheEditorKeepsTheRhythm()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        Assert.True(composition.Attributes.TryAdd(AssetAttributes.Make(Habanera)));
        string before = composition.Attributes["Habanera"]!.ComputeContentHash();
        WithStudio(composition, studio =>
        {
            Assert.True(studio.LoadPalette(new PaletteDefinition
            {
                Name = "Local", Scope = PaletteScope.Local,
                Buttons = { new PaletteReference { Scope = PaletteScope.Local, TargetId = "Habanera" } },
            }));
            Pump();

            studio.PaletteShown!.RightClickButton(0);
            Pump();
            Assert.Equal(new[] { "Open in the Attribute Editor", "Show in the Rhythm Studio", "Remove from Palette" },
                studio.ButtonMenu!.Items.OfType<MenuItem>().Select(i => (string)i.Header));
            studio.ButtonMenu.IsOpen = false;

            studio.PaletteShown!.DoubleClickButton(0);
            Pump();
            Assert.Equal("Habanera", studio.EditingAttributeName);
            Click(studio.AttributeDefiner.AddAttributeToButton);
            Assert.Null(studio.EditingAttributeName);
            Assert.Equal(before, composition.Attributes["Habanera"]!.ComputeContentHash());
        });
    }

    [Fact]
    public void InTheStudio_ACellChangedSince_IsAskedAbout_AndUpdatingItOnThePaletteIsNoRefusal()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        WithStudio(composition, studio =>
        {
            AddCell(studio, "Gallop");
            // As if the cell had been another when the attribute took its copy.
            var held = SystemAttributeLibrary.Instance.Get("Gallop")!;
            held.Atoms[0].Value = AssetAttributes.Write(RhythmCell.FromUnits("Gallop", 8, 4, 4));

            string? asked = null, notice = null;
            studio.NoticeOverride = text => notice = text;
            studio.UpdateAskOverride = text => { asked = text; return false; };
            AddCell(studio, "Gallop");
            Assert.Contains("\"Gallop\" has been changed since", asked);
            Assert.Contains("already on this palette", notice);
            Assert.Equal("4+4", ((RhythmCell)AssetAttributes.AssetOf(held)!).DescribeLengths());

            notice = null;
            studio.UpdateAskOverride = _ => true;
            AddCell(studio, "Gallop");
            Assert.Null(notice);
            Assert.Equal(Gallop.DescribeLengths(), ((RhythmCell)AssetAttributes.AssetOf(
                SystemAttributeLibrary.Instance.Get("Gallop"))!).DescribeLengths());
        });
    }

    [Fact]
    public void ARhythmOrCellAttribute_IsDrawnAsItsNotation_AndByItsNameWhenTheCopyCannotBeRead()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var context = new PaletteVisualContext { ButtonHeight = 36 };
            foreach (var attribute in new[] { AssetAttributes.Make(Habanera), AssetAttributes.Make(Gallop) })
            {
                var drawn = Assert.IsType<Border>(PaletteButtonVisualRegistry.CreateVisual(attribute, context));
                Assert.IsType<Viewbox>(drawn.Child);

                attribute.Atoms[0].Value = "{}";
                var plate = Assert.IsType<Border>(PaletteButtonVisualRegistry.CreateVisual(attribute, context));
                Assert.Equal(attribute.Name, Assert.IsType<TextBlock>(plate.Child).Text);
            }
        });
    }
}

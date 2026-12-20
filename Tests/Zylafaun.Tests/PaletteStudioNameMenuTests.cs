using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Palettes;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D258 fourteenth amendment (his words 2026-12-19): "When a user right-clicks an attribute
/// name in the leftmost listbox, it should offer to delete the attribute from the system
/// with a warning box. And it should offer to open the attribute in the attribute
/// editor/viewer." The system attribute library is a stand-in throughout, and while it is
/// one a deletion never reaches the palettes saved on this computer.
/// </summary>
public class PaletteStudioNameMenuTests
{
    private const string OpenEntry = "Open in the Attribute Editor";
    private const string DeleteFromSystem = "Delete from the System";
    private const string DeleteFromComposition = "Delete from the Composition";

    private static ZyAttribute Attribute(string name, ZySymbol sememe) =>
        new() { Name = name, PrimarySymbol = sememe, TimeShape = BasicCurveShape.None };

    private static PaletteReference System_(string name) => new() { Scope = PaletteScope.System, TargetId = name };
    private static PaletteReference Local(string name) => new() { Scope = PaletteScope.Local, TargetId = name };

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    /// <summary>
    /// The studio over a system library of two Cadence attributes and a Tempo one, the asset
    /// "Asset cell" that no library holds, and a composition with an attribute of its own.
    /// Its Local palette "Both trees" holds "Cad one" and "Own one".
    /// </summary>
    private static void WithStudio(Action<PaletteCreationStudioDialog, Composition> body) =>
        TestApplication.RunOnApplicationThread(() =>
        {
            var cell = SystemRhythmCells.All[0];
            var asset = AssetAttributes.Make(cell);
            using var library = SystemAttributeLibrary.UseStandIn(
                Attribute("Cad one", ZySymbol.Cadence), Attribute("Cad two", ZySymbol.Cadence), Attribute("Tempo one", ZySymbol.Tempo));
            using var assets = PaletteCandidateCatalog.UseAssetStandIn(asset);

            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            Assert.True(composition.Attributes.TryAdd(Attribute("Own one", ZySymbol.Cadence)));
            composition.Palettes.Add(new PaletteDefinition
            {
                Name = "Both trees",
                Scope = PaletteScope.Local,
                Buttons = { System_("Cad one"), Local("Own one") },
            });
            composition.MarkSaved();

            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => composition,
            };
            // No question or notice may stand and wait for a click in a test.
            studio.CloseAskOverride = _ => true;
            studio.NoticeOverride = text => Assert.Fail($"A notice: {text}");
            studio.ConfirmDeletionOverride = _ => false;
            studio.AttributeDefiner.LeaveEntryAskOverride = _ => 1;
            studio.Show();
            try
            {
                Pump();
                body(studio, composition);
            }
            finally
            {
                if (studio.NameMenu is { } menu) menu.IsOpen = false;
                studio.Close();
            }
        });

    /// <summary>Rolls the editor's bar shut and waits until it says so, which it does when its movement ends.</summary>
    private static void RollShut(PaletteCreationStudioDialog studio)
    {
        bool closed = false;
        studio.AttributeEditorBar.Closed += (_, _) => closed = true;
        studio.AttributeEditorBar.IsOpen = false;
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (!closed && DateTime.UtcNow < limit) Pump();
        Assert.True(closed, "The bar never said it was shut.");
    }

    private static string[] Names(PaletteCreationStudioDialog studio) =>
        studio.AvailableList.Items.Cast<object>().Select(item => item.ToString()!).ToArray();

    private static string AssetName => SystemRhythmCells.All[0].Name;

    /// <summary>The right button pressed and let go on a name, as the mouse gives it.</summary>
    private static ContextMenu RightClick(PaletteCreationStudioDialog studio, string name)
    {
        int place = Array.IndexOf(Names(studio), name);
        Assert.True(place >= 0, $"\"{name}\" is not in the Names list: {string.Join(", ", Names(studio))}");
        studio.AvailableList.ScrollIntoView(studio.AvailableList.Items[place]);
        Pump();
        var row = (ListBoxItem)studio.AvailableList.ItemContainerGenerator.ContainerFromIndex(place);
        foreach (var part in new[] { Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent, Mouse.PreviewMouseUpEvent, Mouse.MouseUpEvent })
            row.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right) { RoutedEvent = part });
        Pump();
        Assert.Equal(name, Assert.Single(studio.AvailableList.SelectedItems.Cast<object>()).ToString());
        return studio.NameMenu!;
    }

    private static MenuItem Entry(ContextMenu menu, string header) =>
        menu.Items.OfType<MenuItem>().Single(item => (string)item.Header == header);

    private static void Choose(ContextMenu menu, string header)
    {
        var entry = Entry(menu, header);
        Assert.True(entry.IsEnabled);
        menu.IsOpen = false;
        entry.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, entry));
        Pump();
    }

    private static string[] Buttons(PaletteDefinition palette) => palette.Buttons.Select(b => b.TargetId).ToArray();

    [Fact]
    public void ARightClickedName_IsHighlightedAlone_AndOffersTheEditorAndTheDeletion()
    {
        WithStudio((studio, _) =>
        {
            studio.AvailableList.SelectAll();
            var menu = RightClick(studio, "Cad two");
            Assert.True(menu.IsOpen);
            Assert.Equal(new[] { OpenEntry, DeleteFromSystem }, menu.Items.OfType<MenuItem>().Select(i => (string)i.Header));
            Assert.All(menu.Items.OfType<MenuItem>(), item => Assert.True(item.IsEnabled));
            menu.IsOpen = false;

            Assert.Equal(new[] { OpenEntry, DeleteFromComposition },
                RightClick(studio, "Own one").Items.OfType<MenuItem>().Select(i => (string)i.Header));
        });
    }

    [Fact]
    public void Open_OpensTheAttributeToBeChanged_AndTheChangeGoesIntoTheLibrary()
    {
        WithStudio((studio, _) =>
        {
            Choose(RightClick(studio, "Tempo one"), OpenEntry);

            Assert.Equal("Tempo one", studio.EditingAttributeName);
            Assert.True(studio.AttributeEditorBar.IsOpen);
            Assert.Equal("Change Attribute", studio.AttributeEditorBar.Title);
            Assert.Equal("Apply the changes", studio.AttributeDefiner.AddAttributeToButton.Content);
            Assert.Equal("Tempo one", studio.AttributeDefiner.AttributeNameBox.Text);
            // Nothing is put on the palette by looking at an attribute.
            Assert.Empty(studio.PaletteButtons);
        });
    }

    [Fact]
    public void Delete_AsksFirst_AndCancelLeavesEverything()
    {
        WithStudio((studio, composition) =>
        {
            string? asked = null;
            studio.ConfirmDeletionOverride = text => { asked = text; return false; };
            Choose(RightClick(studio, "Cad one"), DeleteFromSystem);

            Assert.Contains("DELETE the attribute \"Cad one\" from the system?", asked);
            Assert.Contains("\"Both trees\"", asked);
            Assert.Contains("THIS CANNOT BE UNDONE", asked);
            Assert.DoesNotContain("The asset it was made from", asked);
            Assert.True(SystemAttributeLibrary.Instance.Contains("Cad one"));
            Assert.Contains("Cad one", Names(studio));
            Assert.Equal(new[] { "Cad one", "Own one" }, Buttons(composition.Palettes[0]));
            Assert.False(composition.HasUnsavedChanges);
        });
    }

    [Fact]
    public void Delete_TakesTheAttributeOutOfTheLibrary_AndItsButtonOffThePalettes_AndCtrlZDoesNotBringItBack()
    {
        WithStudio((studio, composition) =>
        {
            Assert.True(studio.LoadPalette(composition.Palettes[0]));
            Pump();
            studio.ConfirmDeletionOverride = _ => true;

            // A step of the window's history that stands with the button: Tempo one is put on.
            studio.AvailableList.SelectedItem = studio.AvailableList.Items.Cast<object>().Single(i => i.ToString() == "Tempo one");
            studio.AddButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, studio.AddButton));
            Pump();
            Assert.Equal(new[] { "Cad one", "Own one", "Tempo one" }, studio.PaletteButtons.Select(b => b.TargetId));

            Choose(RightClick(studio, "Cad one"), DeleteFromSystem);

            Assert.False(SystemAttributeLibrary.Instance.Contains("Cad one"));
            Assert.True(SystemAttributeLibrary.Instance.Contains("Cad two"));
            Assert.DoesNotContain("Cad one", Names(studio));
            Assert.Contains("Cad two", Names(studio));
            Assert.Equal(new[] { "Own one" }, Buttons(composition.Palettes[0]));
            Assert.True(composition.HasUnsavedChanges);
            Assert.Equal(new[] { "Own one", "Tempo one" }, studio.PaletteButtons.Select(b => b.TargetId));

            Assert.True(studio.Undo());
            Assert.Equal(new[] { "Own one" }, studio.PaletteButtons.Select(b => b.TargetId));
            Assert.True(studio.Redo());
            Assert.Equal(new[] { "Own one", "Tempo one" }, studio.PaletteButtons.Select(b => b.TargetId));
        });
    }

    [Fact]
    public void Delete_OfTheCompositionsOwnAttribute_LeavesTheSystemLibraryAlone()
    {
        WithStudio((studio, composition) =>
        {
            string? asked = null;
            studio.ConfirmDeletionOverride = text => { asked = text; return true; };
            Choose(RightClick(studio, "Own one"), DeleteFromComposition);

            Assert.Contains("from this composition?", asked);
            Assert.Null(composition.Attributes["Own one"]);
            Assert.Equal(new[] { "Cad one" }, Buttons(composition.Palettes[0]));
            Assert.True(composition.HasUnsavedChanges);
            Assert.Equal(3, SystemAttributeLibrary.Instance.GetAll().Count);
        });
    }

    [Fact]
    public void Delete_OfTheAttributeOpenInTheEditor_EmptiesTheEditorAndRollsItsBarShut()
    {
        WithStudio((studio, _) =>
        {
            Choose(RightClick(studio, "Cad two"), OpenEntry);
            studio.AttributeDefiner.TimeShapeTargetList.SelectedIndex = (int)TimeShapeTarget.Attribute;
            Pump();
            Assert.True(studio.AttributeDefiner.HoldsEntryWork);

            string? asked = null;
            studio.ConfirmDeletionOverride = text => { asked = text; return true; };
            Choose(RightClick(studio, "Cad two"), DeleteFromSystem);

            Assert.Contains("the changes not applied there go with it", asked);
            Assert.False(studio.AttributeEditorBar.IsOpen);
            Assert.Null(studio.EditingAttributeName);
            Assert.False(studio.AttributeDefiner.HoldsEntryWork);
            Assert.Equal("", studio.AttributeDefiner.AttributeNameBox.Text);
        });
    }

    /// <summary>The Sememe clicked stays picked while its attributes are deleted one by one, and goes with the last of them.</summary>
    [Fact]
    public void Delete_KeepsThePickedSememe_UntilNoAttributeCarriesIt()
    {
        WithStudio((studio, _) =>
        {
            studio.ConfirmDeletionOverride = _ => true;
            studio.SememeTagList.SelectedItem = "Cadence";
            Pump();
            Assert.Equal(new[] { "Cad one", "Cad two", "Own one" }, Names(studio).OrderBy(n => n));

            Choose(RightClick(studio, "Cad one"), DeleteFromSystem);
            Assert.Equal("Cadence", studio.SememeTagList.SelectedItem);
            Assert.Equal(new[] { "Cad two", "Own one" }, Names(studio).OrderBy(n => n));

            Choose(RightClick(studio, "Cad two"), DeleteFromSystem);
            Choose(RightClick(studio, "Own one"), DeleteFromComposition);
            Assert.Null(studio.SememeTagList.SelectedItem);
            Assert.DoesNotContain("Cadence", studio.SememeTagList.Items.Cast<string>());
            Assert.Contains("Tempo one", Names(studio));
        });
    }

    /// <summary>An asset is no attribute of any library yet: it can be looked at and added, and not deleted here.</summary>
    [Fact]
    public void AnAsset_OpensAsTheAttributeItWouldBecome_AndIsNotDeletedHere()
    {
        WithStudio((studio, _) =>
        {
            var menu = RightClick(studio, AssetName);
            Assert.False(Entry(menu, DeleteFromSystem).IsEnabled);
            Choose(menu, OpenEntry);

            Assert.True(studio.AttributeEditorBar.IsOpen);
            Assert.Equal("New Attribute", studio.AttributeEditorBar.Title);
            Assert.Equal("Add attribute to Palette", studio.AttributeDefiner.AddAttributeToButton.Content);
            Assert.Equal(AssetName, studio.AttributeDefiner.AttributeNameBox.Text);
            Assert.False(studio.AttributeDefiner.HoldsEntryWork);
            Assert.False(SystemAttributeLibrary.Instance.Contains(AssetName));

            // Rolled shut unchanged, the editor is empty again and asks nothing.
            studio.AttributeDefiner.LeaveEntryAskOverride = text => { Assert.Fail(text); return -1; };
            RollShut(studio);
            Pump();
            Assert.Equal("", studio.AttributeDefiner.AttributeNameBox.Text);

            // Opened again and submitted, it is in the library and on the palette.
            Choose(RightClick(studio, AssetName), OpenEntry);
            studio.AttributeDefiner.AddAttributeToButton.RaiseEvent(
                new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, studio.AttributeDefiner.AddAttributeToButton));
            Pump();
            Assert.True(SystemAttributeLibrary.Instance.Contains(AssetName));
            Assert.Equal(new[] { AssetName }, studio.PaletteButtons.Select(b => b.TargetId));
        });
    }

    /// <summary>An attribute made from an asset that is still there: the warning says the name will stand in the list all the same.</summary>
    [Fact]
    public void TheWarning_SaysThatTheAssetStays()
    {
        WithStudio((studio, _) =>
        {
            Assert.True(SystemAttributeLibrary.Instance.TryAdd(AssetAttributes.Make(SystemRhythmCells.All[0])));
            // Entered behind the window's back, so it reads the attributes again at the next search.
            studio.NoteCameToFront();
            studio.AttributeSearchBox.Text = AssetName[..3];
            Pump();

            string? asked = null;
            studio.ConfirmDeletionOverride = text => { asked = text; return true; };
            Choose(RightClick(studio, AssetName), DeleteFromSystem);

            Assert.Contains($"The asset it was made from, \"{AssetName}\", is not deleted", asked);
            Assert.False(SystemAttributeLibrary.Instance.Contains(AssetName));
            Assert.Contains(AssetName, Names(studio));
            Assert.False(Entry(RightClick(studio, AssetName), DeleteFromSystem).IsEnabled);
        });
    }

    [Fact]
    public void RemoveButtonsOf_TakesEveryButtonOfTheAttribute_AndNoneOfTheOtherTrees()
    {
        var palette = new PaletteDefinition
        {
            Scope = PaletteScope.Local,
            Buttons = { System_("Cad"), Local("Cad"), System_("cad"), System_("Other") },
        };
        Assert.True(palette.HoldsButtonOf(System_("CAD")));
        Assert.Equal(2, palette.RemoveButtonsOf(System_("CAD")));
        Assert.Equal(new[] { Local("Cad"), System_("Other") }, palette.Buttons);
        Assert.Equal(0, palette.RemoveButtonsOf(System_("CAD")));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Services;
using Zylafaun.Services.Palettes;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D252 fourteenth amendment (his words 2026-12-03: "The remove button should be
/// disabled when a system palette is loaded and a system palette button is selected.
/// It should be enabled for user system extension palette buttons that have been added
/// by the user."). Each button carries a stored mark, <see cref="PaletteReference.AddedByUser"/>;
/// in the Palette Creation Studio, Remove and Remove from Palette are greyed out while a
/// selected button is one of the own entries of the saved System palette opened there.
/// The System palettes here are built in the test of attributes made from the compiled
/// rhythmic cells and handed to the studio; nothing is saved, and a library of the test's
/// own stands in for the system attribute library, so neither store is read or written.
/// </summary>
public class PaletteStudioOwnEntriesTests
{
    private static PaletteReference Cell(string id, bool addedByUser = false) => new()
    {
        Scope = PaletteScope.System,
        TargetId = id,
        AddedByUser = addedByUser,
    };

    // ── The mark, in the model ──────────────────────────────────────────────

    [Fact]
    public void TheMark_IsNotPartOfTheButtonsIdentity_AndACopyCarriesIt()
    {
        var mine = Cell("a", addedByUser: true);
        var own = Cell("a");
        Assert.Equal(own, mine);
        Assert.Equal(own.GetHashCode(), mine.GetHashCode());
        Assert.True(mine.Clone().AddedByUser);

        // A palette refuses the same object twice, whoever added it.
        var palette = new PaletteDefinition { Buttons = { own } };
        Assert.False(palette.TryAdd(mine));
    }

    [Fact]
    public void TheSystemStore_KeepsTheMark_AndWritesItOnlyWhenSet()
    {
        var palette = new PaletteDefinition
        {
            Name = "Marks",
            Scope = PaletteScope.System,
            IsUserExtensible = true,
            Buttons = { Cell("a"), Cell("b", addedByUser: true) },
        };

        string json = PaletteAssetRegistry.Serialize(new[] { palette });
        Assert.Equal(1, json.Split("AddedByUser").Length - 1);

        var read = PaletteAssetRegistry.Deserialize(json).Single();
        Assert.Equal(new[] { false, true }, read.Buttons.Select(b => b.AddedByUser));
        Assert.Equal(new[] { "a" }, read.OwnEntries().Select(b => b.TargetId));

        // A store written before the mark existed reads every button as an own entry.
        var older = PaletteAssetRegistry.Deserialize(json.Replace("\"AddedByUser\": true", "\"Unused\": true"));
        Assert.All(older.Single().Buttons, b => Assert.False(b.AddedByUser));
    }

    [Fact]
    public void MarkWhoAdded_KeepsTheOwnEntries_AndMarksWhatWasPutOnSinceByTheChoice()
    {
        PaletteDefinition Opened() => new()
        {
            Scope = PaletteScope.System,
            Buttons = { Cell("own"), Cell("earlier", addedByUser: true), Cell("new") },
        };
        var ownWhenOpened = new[] { Cell("own") };

        // User Extensible, opened from the store: the new button is the user's.
        var extensible = Opened();
        extensible.MarkWhoAdded(ownWhenOpened, asUserAdditions: true);
        Assert.Equal(new[] { false, true, true }, extensible.Buttons.Select(b => b.AddedByUser));

        // System Fixed: the new button becomes an own entry; the user's earlier one stays the user's.
        var fixedOne = Opened();
        fixedOne.MarkWhoAdded(ownWhenOpened, asUserAdditions: false);
        Assert.Equal(new[] { false, true, false }, fixedOne.Buttons.Select(b => b.AddedByUser));

        // Begun afresh: no own entries when opened, every button its own.
        var fresh = new PaletteDefinition { Buttons = { Cell("x"), Cell("y") } };
        fresh.MarkWhoAdded(Array.Empty<PaletteReference>(), asUserAdditions: false);
        Assert.All(fresh.Buttons, b => Assert.False(b.AddedByUser));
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

    private static readonly MethodInfo TypePicked = typeof(PaletteCreationStudioDialog).GetMethod(
        "CandidateTypeList_SelectedItemChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static string NameOf(object availableItem) =>
        ((PaletteCandidate)availableItem.GetType().GetProperty("Candidate")!.GetValue(availableItem)!).Attribute.Name;

    /// <summary>Picks Rhythmic Cell in the drop list, as a pick by hand would.</summary>
    private static List<object> PickRhythmicCells(PaletteCreationStudioDialog studio)
    {
        studio.CandidateTypeList.SelectedItem = PaletteCandidateCatalog.ByKey(PaletteCandidateCatalog.RhythmicCellsKey);
        TypePicked.Invoke(studio, new object?[] { studio.CandidateTypeList, EventArgs.Empty });
        Pump();
        return studio.AvailableList.Items.Cast<object>().ToList();
    }

    /// <summary>Highlights the Available list's entry for the given cell, as it stands now, and clicks Add.</summary>
    private static void AddFromAvailable(PaletteCreationStudioDialog studio, object cell)
    {
        string targetId = NameOf(cell);
        var entry = studio.AvailableList.Items.Cast<object>().FirstOrDefault(item => NameOf(item) == targetId)
            ?? PickRhythmicCells(studio).First(item => NameOf(item) == targetId);
        studio.AvailableList.UnselectAll();
        studio.AvailableList.SelectedItem = entry;
        Pump();
        Click(studio.AddButton);
    }

    private static void Select(PaletteCreationStudioDialog studio, params int[] indices)
    {
        studio.PaletteShown!.SetSelection(indices);
        Pump();
    }

    private static MenuItem RemoveEntryOfMenuOn(PaletteCreationStudioDialog studio, int index)
    {
        studio.PaletteShown!.RightClickButton(index);
        Pump();
        var menu = studio.ButtonMenu!;
        var remove = menu.Items.OfType<MenuItem>().Single(i => ((string)i.Header).StartsWith("Remove", StringComparison.Ordinal));
        menu.IsOpen = false;
        return remove;
    }

    private static string[] Ids(PaletteCreationStudioDialog studio) =>
        studio.PaletteButtons.Select(b => b.TargetId).ToArray();

    [Fact]
    public void OnAnOpenedSystemPalette_RemoveIsGreyedForItsOwnEntries_AndActsOnTheUsersAndOnNewButtons()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            // The first three cells are attributes already, as a saved palette's are; the
            // fourth becomes one when it is added.
            using var library = SystemAttributeLibrary.UseStandIn(PaletteCandidateCatalog.ByKey(PaletteCandidateCatalog.RhythmicCellsKey)!
                .Enumerate(null).Take(3).Select(candidate => candidate.Attribute).ToArray());
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            composition.MarkSaved();
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => composition,
            };
            studio.CloseAskOverride = _ => true;
            studio.StartOverAskOverride = _ => true;
            studio.NoticeOverride = _ => { };
            studio.Show();
            try
            {
                Pump();
                var cells = PickRhythmicCells(studio);
                Assert.True(cells.Count >= 4, $"the compiled rhythmic cells: {cells.Count}");
                string[] id = cells.Take(4).Select(c => NameOf(c)).ToArray();

                // A saved System palette, User Extensible: two own entries and one button the user added.
                var saved = new PaletteDefinition
                {
                    Name = "Own entries test",
                    Scope = PaletteScope.System,
                    IsUserExtensible = true,
                    Buttons = { Cell(id[0]), Cell(id[1]), Cell(id[2], addedByUser: true) },
                };
                Assert.True(studio.LoadPalette(saved));
                Pump();
                Assert.Equal(id.Take(3), Ids(studio));

                // An own entry selected: Remove and the menu's Remove from Palette greyed out.
                Select(studio, 0);
                Assert.False(studio.RemoveButton.IsEnabled);
                Assert.False(RemoveEntryOfMenuOn(studio, 1).IsEnabled);

                // The button the user added: Remove lit, and the menu's entry too.
                Select(studio, 2);
                Assert.True(studio.RemoveButton.IsEnabled);
                Assert.True(RemoveEntryOfMenuOn(studio, 2).IsEnabled);

                // Both selected: greyed out — an own entry is among them.
                Select(studio, 0, 2);
                Assert.False(studio.RemoveButton.IsEnabled);
                Click(studio.RemoveButton);
                Assert.Equal(id.Take(3), Ids(studio));

                // A button put on since the palette was opened can come off.
                AddFromAvailable(studio, cells[3]);
                Assert.Equal(id, Ids(studio));
                Select(studio, 3);
                Assert.True(studio.RemoveButton.IsEnabled);
                Click(studio.RemoveButton);
                Assert.Equal(id.Take(3), Ids(studio));
                AddFromAvailable(studio, cells[3]);

                // Saved now, User Extensible: the new button goes in as the user's.
                var toSave = studio.PaletteToSaveAsSystem();
                Assert.Equal(new[] { false, false, true, true }, toSave.Buttons.Select(b => b.AddedByUser));

                // Made System Fixed: the new button would become an own entry.
                Click(studio.ExtensibleToggle);
                Assert.Equal("System Fixed", studio.ExtensibleToggle.Content);
                Assert.Equal(new[] { false, false, true, false },
                    studio.PaletteToSaveAsSystem().Buttons.Select(b => b.AddedByUser));

                // Made Local, it is a Local palette: any button can be removed.
                Click(studio.ScopeToggle);
                Assert.Equal("Local", studio.ScopeToggle.Content);
                Select(studio, 0);
                Assert.True(studio.RemoveButton.IsEnabled);

                // Back to System: the own entries are kept again.
                Click(studio.ScopeToggle);
                Assert.Equal("System", studio.ScopeToggle.Content);
                Select(studio, 0);
                Assert.False(studio.RemoveButton.IsEnabled);

                // Start a New Palette: a palette begun afresh has no own entries ...
                Click(studio.StartOverButton);
                Assert.Empty(Ids(studio));
                AddFromAvailable(studio, cells[0]);
                Select(studio, 0);
                Assert.True(studio.RemoveButton.IsEnabled);

                // ... and Ctrl+Z, taken back to before it, brings the opened palette back with them.
                Assert.True(studio.UndoKey(System.Windows.Input.Key.Z, System.Windows.Input.ModifierKeys.Control, studio));
                Pump();
                Assert.True(studio.UndoKey(System.Windows.Input.Key.Z, System.Windows.Input.ModifierKeys.Control, studio));
                Pump();
                Assert.Equal(id, Ids(studio));
                Select(studio, 1);
                Assert.False(studio.RemoveButton.IsEnabled);
            }
            finally
            {
                if (studio.ButtonMenu is { } menu) menu.IsOpen = false;
                try { studio.Close(); } catch (InvalidOperationException) { }
            }
        });
    }
}

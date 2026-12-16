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
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D258 seventh amendment (his note 2026-12-01: "Deleting/removing items from a palette
/// under construction cannot be undone"): every change to the palette being built in the
/// Palette Creation Studio can be taken back with Undo and brought forward with Redo,
/// Start a New Palette included. D258 sixth amendment (the same note: "Move it below the
/// sample palette"): the attribute editor's bar stands below the palette. Everything here
/// is LOCAL, in a composition made by the test, so the system attribute library and the
/// system palette store on this computer are read and never written.
/// </summary>
public class PaletteStudioUndoTests
{
    private static PaletteReference Local(string name) =>
        new() { Scope = PaletteScope.Local, TargetId = name };

    private static Composition CompositionWithThreeCadences()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        foreach (var name in new[] { "Cadence_1", "Cadence_2", "Cadence_3" })
            Assert.True(composition.Attributes.TryAdd(new ZyAttribute
                { Name = name, PrimarySymbol = ZySymbol.Cadence, AttributeType = AttributeType.Cadences }));
        composition.MarkSaved();
        return composition;
    }

    private static PaletteDefinition ThreeButtonPalette() => new()
    {
        Name = "Undo palette",
        Scope = PaletteScope.Local,
        ButtonHeight = 30,
        Buttons = { Local("Cadence_1"), Local("Cadence_2"), Local("Cadence_3") },
    };

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static void WithStudio(Action<PaletteCreationStudioDialog> body) =>
        TestApplication.RunOnApplicationThread(() =>
        {
            var composition = CompositionWithThreeCadences();
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => composition,
            };
            studio.CloseAskOverride = _ => true;
            studio.StartOverAskOverride = _ => true;
            studio.NoticeOverride = _ => { };
            studio.AttributeDefiner.LeaveEntryAskOverride = _ => 1;
            studio.Show();
            try
            {
                Pump();
                Assert.True(studio.LoadPalette(ThreeButtonPalette()));
                Pump();
                body(studio);
            }
            finally
            {
                try { studio.Close(); } catch (InvalidOperationException) { }
            }
        });

    private static string[] Names(PaletteCreationStudioDialog studio) =>
        studio.PaletteButtons.Select(b => b.TargetId).ToArray();

    private static void Select(PaletteCreationStudioDialog studio, int index)
    {
        studio.PaletteShown!.SetSelection(new[] { index });
        Pump();
    }

    private static void Click(System.Windows.Controls.Primitives.ButtonBase button)
    {
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));
        Pump();
    }

    /// <summary>Ctrl+Z, as the window's key handler reads it, pressed with the window itself holding the keyboard.</summary>
    private static bool CtrlZ(PaletteCreationStudioDialog studio)
    {
        bool acted = studio.UndoKey(Key.Z, ModifierKeys.Control, studio);
        Pump();
        return acted;
    }

    /// <summary>Ctrl+Shift+Z, likewise.</summary>
    private static bool CtrlShiftZ(PaletteCreationStudioDialog studio)
    {
        bool acted = studio.UndoKey(Key.Z, ModifierKeys.Control | ModifierKeys.Shift, studio);
        Pump();
        return acted;
    }

    [Fact]
    public void ARemovedButton_ComesBackInItsPlaceWithCtrlZ_AndGoesAgainWithCtrlShiftZ()
    {
        WithStudio(studio =>
        {
            // D258 eighth amendment: no Undo or Redo buttons; the keys only.
            Assert.Null(studio.FindName("UndoButton"));
            Assert.Null(studio.FindName("RedoButton"));

            // A palette just opened has nothing to take back.
            Assert.False(CtrlZ(studio));

            Select(studio, 1);
            Click(studio.RemoveButton);
            Assert.Equal(new[] { "Cadence_1", "Cadence_3" }, Names(studio));
            Assert.Equal("Remove 1 button", studio.NextUndo);

            Assert.True(CtrlZ(studio));
            Assert.Equal(new[] { "Cadence_1", "Cadence_2", "Cadence_3" }, Names(studio));
            // The button that came back is selected again, as it was when it went.
            Assert.Equal(new[] { 1 }, studio.PaletteShown!.SelectedIndices);
            Assert.True(studio.HasUnsavedWork);

            Assert.True(CtrlShiftZ(studio));
            Assert.Equal(new[] { "Cadence_1", "Cadence_3" }, Names(studio));
            Assert.False(CtrlShiftZ(studio));
        });
    }

    [Fact]
    public void TheKeys_AreLeftToATextBox_AndOtherKeysDoNothing()
    {
        WithStudio(studio =>
        {
            Select(studio, 0);
            Click(studio.RemoveButton);

            // In a text box (the name box) Ctrl+Z takes back the box's own typing.
            Assert.False(studio.UndoKey(Key.Z, ModifierKeys.Control, studio.NameBox));
            // Z alone, Ctrl+Y and Ctrl+Alt+Z are not the keys.
            Assert.False(studio.UndoKey(Key.Z, ModifierKeys.None, studio));
            Assert.False(studio.UndoKey(Key.Y, ModifierKeys.Control, studio));
            Assert.False(studio.UndoKey(Key.Z, ModifierKeys.Control | ModifierKeys.Alt, studio));
            Assert.Equal(2, Names(studio).Length);

            // In the attribute editor they are the editor's own (D444 sixth amendment):
            // the palette is left as it is, there and anywhere inside the editor.
            Assert.False(studio.UndoKey(Key.Z, ModifierKeys.Control, studio.AttributeDefiner));
            Assert.False(studio.UndoKey(Key.Z, ModifierKeys.Control, studio.AttributeDefiner.AddAtomToAttributeButton));
            Pump();
            Assert.Equal(2, Names(studio).Length);

            // Outside it, the palette's.
            Assert.True(studio.UndoKey(Key.Z, ModifierKeys.Control, studio));
            Pump();
            Assert.Equal(3, Names(studio).Length);
        });
    }

    [Fact]
    public void SeveralChanges_AreTakenBackOneAtATime_AndANewChangeEndsRedo()
    {
        WithStudio(studio =>
        {
            Select(studio, 0);
            Click(studio.MoveLaterButton);
            Assert.Equal(new[] { "Cadence_2", "Cadence_1", "Cadence_3" }, Names(studio));

            studio.PaletteShown!.SetSelection(new[] { 0, 2 });
            Pump();
            Click(studio.RemoveButton);
            Assert.Equal(new[] { "Cadence_1" }, Names(studio));
            Assert.Equal("Remove 2 buttons", studio.NextUndo);

            Assert.True(studio.Undo());
            Pump();
            Assert.Equal(new[] { "Cadence_2", "Cadence_1", "Cadence_3" }, Names(studio));
            Assert.Equal("Move a button later", studio.NextUndo);
            Assert.True(studio.Undo());
            Pump();
            Assert.Equal(new[] { "Cadence_1", "Cadence_2", "Cadence_3" }, Names(studio));
            Assert.False(studio.Undo());

            // Redo once, then a new change: what was left to bring forward goes.
            Assert.True(studio.Redo());
            Pump();
            Assert.Equal("Remove 2 buttons", studio.NextRedo);
            Select(studio, 2);
            Click(studio.RemoveButton);
            Assert.Null(studio.NextRedo);
            Assert.False(CtrlShiftZ(studio));
        });
    }

    [Fact]
    public void StartANewPalette_IsTakenBackWhole_NameHeightAndButtons()
    {
        WithStudio(studio =>
        {
            int asked = 0;
            studio.StartOverAskOverride = _ => { asked++; return true; };

            // A palette just opened and not changed is saved: emptied without the question.
            Assert.Equal("Undo palette", studio.NameBox.Text);
            Click(studio.StartOverButton);
            Assert.Equal(0, asked);
            Assert.Empty(Names(studio));
            Assert.Equal("", studio.NameBox.Text);
            Assert.Equal(PaletteDefinition.DefaultButtonHeight, studio.ButtonHeightSlider.Value);
            Assert.Equal("Start a New Palette", studio.NextUndo);

            Assert.True(CtrlZ(studio));
            Assert.Equal(new[] { "Cadence_1", "Cadence_2", "Cadence_3" }, Names(studio));
            Assert.Equal("Undo palette", studio.NameBox.Text);
            Assert.Equal(30, studio.ButtonHeightSlider.Value);
            Assert.Equal("Local", studio.ScopeToggle.Content);

            // An empty window has nothing for Start a New Palette to keep.
            Click(studio.StartOverButton);
            Click(studio.StartOverButton);
            Assert.Equal("Start a New Palette", studio.NextUndo);
            Assert.True(CtrlZ(studio));
            Assert.Equal(new[] { "Cadence_1", "Cadence_2", "Cadence_3" }, Names(studio));
        });
    }

    /// <summary>
    /// D258 ninth amendment (his words 2026-12-02: "if palette data has been entered, start
    /// a new palette action should have a warning message box"): with a palette not saved,
    /// Start a New Palette asks first, and Keep It leaves everything as it was.
    /// </summary>
    [Fact]
    public void StartANewPalette_AsksFirst_WhenThePaletteIsNotSaved()
    {
        WithStudio(studio =>
        {
            Select(studio, 0);
            Click(studio.RemoveButton);
            Assert.True(studio.HasUnsavedWork);

            string? question = null;
            studio.StartOverAskOverride = text => { question = text; return false; };
            Click(studio.StartOverButton);
            Assert.Equal(PaletteCreationStudioDialog.StartOverQuestion, question);
            // Kept: nothing changed, and nothing new to take back.
            Assert.Equal(new[] { "Cadence_2", "Cadence_3" }, Names(studio));
            Assert.Equal("Undo palette", studio.NameBox.Text);
            Assert.Equal("Remove 1 button", studio.NextUndo);

            studio.StartOverAskOverride = _ => true;
            Click(studio.StartOverButton);
            Assert.Empty(Names(studio));
            Assert.Equal("Start a New Palette", studio.NextUndo);

            // A name typed in an empty window is work too.
            question = null;
            studio.NameBox.Text = "Just a name";
            Pump();
            studio.StartOverAskOverride = text => { question = text; return false; };
            Click(studio.StartOverButton);
            Assert.NotNull(question);
            Assert.Equal("Just a name", studio.NameBox.Text);
        });
    }

    [Fact]
    public void ButtonHeight_IsNotAStep_AndAnUndoLeavesItWhereItWasPut()
    {
        WithStudio(studio =>
        {
            Select(studio, 0);
            Click(studio.RemoveButton);
            studio.ButtonHeightSlider.Value = 40;
            Pump();
            Assert.Equal("Remove 1 button", studio.NextUndo);

            Assert.True(CtrlZ(studio));
            Assert.Equal(3, Names(studio).Length);
            Assert.Equal(40, studio.ButtonHeightSlider.Value);
            Assert.Equal(40, studio.PaletteShown!.Palette.ButtonHeight);
        });
    }

    [Fact]
    public void TheAttributeEditorsBar_StandsBelowThePalette()
    {
        WithStudio(studio =>
        {
            var palette = (FrameworkElement)studio.FindName("PreviewHost");
            int paletteRow = Grid.GetRow(palette);
            int barRow = Grid.GetRow(studio.AttributeEditorBar);
            // Remove stands in a row of buttons inside the palette lane; Save in one inside the bottom lane.
            var paletteLane = (FrameworkElement)((FrameworkElement)studio.RemoveButton.Parent).Parent;
            var bottomLane = (FrameworkElement)((FrameworkElement)studio.SaveButton.Parent).Parent;
            Assert.True(Grid.GetRow(paletteLane) < paletteRow, "the palette lane stands above the palette");
            Assert.True(barRow > paletteRow, "the bar stands below the palette");
            Assert.True(barRow < Grid.GetRow(bottomLane), "the bar stands above Start a New Palette and Save");

            // On screen too: the bar's top is below the palette's bottom.
            double paletteBottom = palette.TranslatePoint(new Point(0, palette.ActualHeight), studio).Y;
            double barTop = studio.AttributeEditorBar.TranslatePoint(new Point(0, 0), studio).Y;
            Assert.True(barTop >= paletteBottom, $"bar top {barTop} below palette bottom {paletteBottom}");
        });
    }
}

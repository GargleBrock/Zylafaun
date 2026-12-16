using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Controls.Palettes;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D258 fifth amendment (his words 2026-11-29): a right-click on a palette button in
/// the Palette Creation Studio offers to remove it; a double-click opens its attribute
/// in the editor, to be changed; closing the studio with work in it asks first; and a
/// palette counts as a control in a house dialog, so the window's own OK / Cancel menu
/// never opens on it. Everything here is LOCAL, in a composition made by the test, so
/// the system attribute library and the system palette store on this computer are read
/// and never written.
/// </summary>
public class PaletteStudioButtonMenuTests
{
    private static PaletteReference Local(string name) =>
        new() { Scope = PaletteScope.Local, TargetId = name };

    /// <summary>A composition holding a Cadences attribute, a Meters one, and one whose Type was never set.</summary>
    private static Composition CompositionWithThreeAttributes()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute
            { Name = "Cadence_1", PrimarySymbol = ZySymbol.Cadence, AttributeType = AttributeType.Cadences }));
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute
            { Name = "Meter_1", PrimarySymbol = ZySymbol.Cadence, AttributeType = AttributeType.Meters }));
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute
            { Name = "Untyped", PrimarySymbol = ZySymbol.Cadence, AttributeType = AttributeType.Undefined }));
        composition.MarkSaved();
        return composition;
    }

    /// <summary>A Local palette holding the three, in the order the Types gather them.</summary>
    private static PaletteDefinition ThreeButtonPalette() => new()
    {
        Name = "Test palette",
        Scope = PaletteScope.Local,
        Buttons = { Local("Cadence_1"), Local("Meter_1"), Local("Untyped") },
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

    private static void WithStudio(Composition composition, Action<PaletteCreationStudioDialog> body) =>
        TestApplication.RunOnApplicationThread(() =>
        {
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => composition,
            };
            // No question or notice may stand and wait for a click in a test.
            studio.CloseAskOverride = _ => true;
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
                if (studio.ButtonMenu is { } menu) menu.IsOpen = false;
                // A test that closed the window itself has nothing left to close.
                try { studio.Close(); } catch (InvalidOperationException) { }
            }
        });

    private static string[] ButtonNames(PaletteCreationStudioDialog studio) =>
        studio.PaletteShown!.Palette.Buttons.Select(b => b.TargetId).ToArray();

    private static int IndexOf(PaletteCreationStudioDialog studio, string name) =>
        Array.IndexOf(ButtonNames(studio), name);

    private static void ClickButton(System.Windows.Controls.Primitives.ButtonBase button) =>
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));

    [Fact]
    public void ARightClickedAttributeButton_OffersTheEditorAndRemoval_AndRemoveTakesItOff()
    {
        WithStudio(CompositionWithThreeAttributes(), studio =>
        {
            Assert.Equal(new[] { "Cadence_1", "Meter_1", "Untyped" }, ButtonNames(studio));

            studio.PaletteShown!.RightClickButton(IndexOf(studio, "Meter_1"));
            Pump();

            var menu = studio.ButtonMenu!;
            Assert.NotNull(menu);
            Assert.Equal(new[] { "Open in the Attribute Editor", "Remove from Palette" },
                menu.Items.OfType<MenuItem>().Select(i => (string)i.Header));
            // The right-click selected the button it landed on.
            Assert.Equal(new[] { IndexOf(studio, "Meter_1") }, studio.PaletteShown.SelectedIndices);

            var remove = menu.Items.OfType<MenuItem>().Single(i => (string)i.Header == "Remove from Palette");
            menu.IsOpen = false;
            remove.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, remove));
            Pump();

            Assert.Equal(new[] { "Cadence_1", "Untyped" }, ButtonNames(studio));
        });
    }

    [Fact]
    public void ADoubleClickedAttributeButton_OpensTheAttributeInTheEditor_ToBeChanged()
    {
        WithStudio(CompositionWithThreeAttributes(), studio =>
        {
            studio.PaletteShown!.DoubleClickButton(IndexOf(studio, "Untyped"));
            Pump();

            var editor = studio.AttributeDefiner;
            Assert.Equal("Untyped", studio.EditingAttributeName);
            Assert.True(studio.AttributeEditorBar.IsOpen);
            Assert.Equal("Change Attribute", studio.AttributeEditorBar.Title);
            Assert.Equal("Apply the changes", editor.AddAttributeToButton.Content);
            Assert.Equal("Untyped", editor.AttributeNameBox.Text);
        });
    }

    /// <summary>The Domain(s) list (Time shape until D531 sixth amendment) set to None.</summary>
    private static void SetDomainsToNone(AttributeDefinitionControl editor) =>
        editor.TimeShapeTargetList.SelectedIndex = (int)TimeShapeTarget.None;

    /// <summary>
    /// D258 fifth amendment: an attribute opened from the palette and changed is
    /// written into the attribute where it lives. Until 2026-12-06 the change tried here
    /// was a Type given to an attribute stored without one (his report 2026-11-29,
    /// "Coloring seems inconsistent"); the editor has no Type list since D394 fifth
    /// amendment, and an opened attribute keeps the Type it carries, so its button
    /// keeps its place among the buttons of that Type.
    /// </summary>
    [Fact]
    public void AChangeToAnOpenedAttribute_IsAppliedWhereItLives_AndItKeepsItsType()
    {
        var composition = CompositionWithThreeAttributes();
        WithStudio(composition, studio =>
        {
            studio.PaletteShown!.DoubleClickButton(IndexOf(studio, "Cadence_1"));
            Pump();

            SetDomainsToNone(studio.AttributeDefiner);
            ClickButton(studio.AttributeDefiner.AddAttributeToButton);
            Pump();

            var changed = composition.Attributes["Cadence_1"]!;
            Assert.Equal(BasicCurveShape.None, changed.TimeShape);
            Assert.Equal(AttributeType.Cadences, changed.AttributeType);
            Assert.True(composition.HasUnsavedChanges);
            Assert.Null(studio.EditingAttributeName);
            Assert.Equal("Add attribute to Palette", studio.AttributeDefiner.AddAttributeToButton.Content);
            Assert.Equal(new[] { "Cadence_1", "Meter_1", "Untyped" }, ButtonNames(studio));
        });
    }

    [Fact]
    public void AnOpenedAttributesName_CannotBeChanged_AndTheEntryStays()
    {
        var composition = CompositionWithThreeAttributes();
        WithStudio(composition, studio =>
        {
            string? notice = null;
            studio.NoticeOverride = text => notice = text;
            studio.PaletteShown!.DoubleClickButton(IndexOf(studio, "Untyped"));
            Pump();

            studio.AttributeDefiner.AttributeNameBox.Text = "Renamed";
            SetDomainsToNone(studio.AttributeDefiner);
            ClickButton(studio.AttributeDefiner.AddAttributeToButton);
            Pump();

            Assert.Contains("cannot be changed here", notice);
            Assert.Null(composition.Attributes["Renamed"]);
            Assert.Null(composition.Attributes["Untyped"]!.TimeShape);
            Assert.Equal("Untyped", studio.EditingAttributeName);
            Assert.Equal("Renamed", studio.AttributeDefiner.AttributeNameBox.Text);
        });
    }

    /// <summary>His report: the house menu's Cancel closed the studio "losing everything".</summary>
    [Fact]
    public void ClosingTheStudioWithAnUnsavedPalette_AsksFirst_AndKeepItKeepsTheWindow()
    {
        WithStudio(CompositionWithThreeAttributes(), studio =>
        {
            // A change makes the loaded palette unsaved work.
            studio.PaletteShown!.RightClickButton(IndexOf(studio, "Meter_1"));
            Pump();
            var remove = studio.ButtonMenu!.Items.OfType<MenuItem>().Single(i => (string)i.Header == "Remove from Palette");
            studio.ButtonMenu.IsOpen = false;
            remove.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, remove));
            Pump();
            Assert.True(studio.HasUnsavedWork);

            string? asked = null;
            bool closing = false;
            studio.Closing += (_, _) => closing = true;

            studio.CloseAskOverride = text => { asked = text; return false; };
            DialogLiteWindow.CancelCommand.Execute(null, studio);
            Pump();
            Assert.Contains("a palette that is not saved", asked);
            Assert.False(closing);
            Assert.True(studio.IsVisible);

            studio.CloseAskOverride = _ => true;
            DialogLiteWindow.CancelCommand.Execute(null, studio);
            Pump();
            Assert.True(closing);
        });
    }

    [Fact]
    public void ClosingTheStudioWithNothingUnsaved_AsksNothing()
    {
        WithStudio(CompositionWithThreeAttributes(), studio =>
        {
            Assert.False(studio.HasUnsavedWork);
            bool asked = false;
            studio.CloseAskOverride = _ => { asked = true; return false; };
            bool closing = false;
            studio.Closing += (_, _) => closing = true;

            DialogLiteWindow.CancelCommand.Execute(null, studio);
            Pump();
            Assert.False(asked);
            Assert.True(closing);
        });
    }

    /// <summary>A palette is a control to a house dialog: no window drag and no OK / Cancel menu on it.</summary>
    [Fact]
    public void APaletteCountsAsAControl_InAHouseDialog()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var palette = new PaletteControl(new PaletteConfiguration(new PaletteDefinition(), null, 200, 60));
            var isControl = typeof(DialogLiteWindow).GetMethod("IsInteractiveDescendant",
                BindingFlags.Static | BindingFlags.NonPublic)!;
            Assert.True((bool)isControl.Invoke(null, new object[] { palette })!);
        });
    }
}

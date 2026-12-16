using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D258 third and fourth amendments (his orders 2026-11-28): the Palette Creation
/// Studio lists every saved palette, and the Delete key deletes the highlighted one
/// after a stern warning box. Only LOCAL palettes are made and deleted here, in a
/// composition made by the test, so the system palette store on this computer is
/// read and never written.
/// </summary>
public class PaletteStudioSavedListTests
{
    private static Composition CompositionWithTwoLocalPalettes()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Cadence_1", AttributeType = AttributeType.Cadences }));
        foreach (string name in new[] { "Second local", "First local" })
        {
            composition.Palettes.Add(new PaletteDefinition
            {
                Name = name,
                Scope = PaletteScope.Local,
                Buttons = { new PaletteReference { Scope = PaletteScope.Local, TargetId = "Cadence_1" } },
            });
        }
        composition.MarkSaved();
        return composition;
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

    private static void WithStudio(Composition composition, Action<PaletteCreationStudioDialog> body) =>
        TestApplication.RunOnApplicationThread(() =>
        {
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => composition,
            };
            studio.Show();
            try
            {
                Pump();
                body(studio);
            }
            finally { studio.Close(); }
        });

    private static void Click(System.Windows.Controls.Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));
        Pump();
    }

    /// <summary>
    /// D258 eleventh amendment (his order 2026-12-14): a toggle above the list reads
    /// "System Palettes" or "&lt;the composition's title&gt;: Palettes", and the list
    /// shows that tree's palettes only, by name, with no headings.
    /// </summary>
    [Fact]
    public void TheToggleAboveTheList_ShowsTheSystemPalettesOrTheCompositionsPalettes()
    {
        var composition = CompositionWithTwoLocalPalettes();
        composition.Title = "Aeolian seed 4";
        composition.MarkSaved();
        WithStudio(composition, studio =>
        {
            Assert.Equal(PaletteScope.System, studio.SavedPalettesShown);
            Assert.Equal("System Palettes", studio.SavedPalettesToggleLabel.Text);
            Assert.Equal(Zylafaun.Views.Controls.SplitBorderToggleState.Initial,
                Zylafaun.Views.Controls.SplitBorderToggle.GetState(studio.SavedPalettesToggle));
            Assert.DoesNotContain(studio.SavedPaletteRowTexts, row => row.Contains(" local ("));

            Click(studio.SavedPalettesToggle);
            Assert.Equal(PaletteScope.Local, studio.SavedPalettesShown);
            Assert.Equal("Aeolian seed 4: Palettes", studio.SavedPalettesToggleLabel.Text);
            Assert.Equal(Zylafaun.Views.Controls.SplitBorderToggleState.Alternate,
                Zylafaun.Views.Controls.SplitBorderToggle.GetState(studio.SavedPalettesToggle));
            Assert.Equal(new[] { "First local (1 button)", "Second local (1 button)" }, studio.SavedPaletteRowTexts);

            Click(studio.SavedPalettesToggle);
            Assert.Equal(PaletteScope.System, studio.SavedPalettesShown);
            Assert.Equal("System Palettes", studio.SavedPalettesToggleLabel.Text);

            // The toggle stands straight above the list, as wide as it.
            double toggleLeft = studio.SavedPalettesToggle.TranslatePoint(new Point(0, 0), studio).X;
            double listLeft = studio.SavedPalettesList.TranslatePoint(new Point(0, 0), studio).X;
            Assert.Equal(listLeft, toggleLeft, 1);
            Assert.Equal(studio.SavedPalettesList.ActualWidth, studio.SavedPalettesToggle.ActualWidth, 1);
            Assert.True(studio.SavedPalettesToggle.TranslatePoint(new Point(0, 0), studio).Y
                        < studio.SavedPalettesList.TranslatePoint(new Point(0, 0), studio).Y);
        });
    }

    [Fact]
    public void WithNoCompositionOpen_TheCompositionSideSaysSo()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => null,
            };
            studio.Show();
            try
            {
                Pump();
                Click(studio.SavedPalettesToggle);
                Assert.Equal("Composition: Palettes", studio.SavedPalettesToggleLabel.Text);
                Assert.Equal(new[] { "no composition open" }, studio.SavedPaletteRowTexts);
            }
            finally { studio.Close(); }
        });
    }

    /// <summary>
    /// D531 ninth amendment (his order 2026-12-14): in the studio the line under the
    /// editor's sections reaches the left and right edges of the drop bar the editor
    /// stands in.
    /// </summary>
    [Fact]
    public void TheLineUnderTheEditorsSections_ReachesTheEdgesOfItsDropBar()
    {
        var composition = CompositionWithTwoLocalPalettes();
        WithStudio(composition, studio =>
        {
            studio.CloseAskOverride = _ => true;
            studio.AttributeEditorBar.IsActionable = true;
            studio.AttributeEditorBar.IsOpen = true;
            for (int i = 0; i < 10; i++) Pump();

            var bar = studio.AttributeEditorBar;
            var line = studio.AttributeDefiner.SectionsFootLine;
            double barLeft = bar.TranslatePoint(new Point(0, 0), studio).X;
            double barRight = bar.TranslatePoint(new Point(bar.ActualWidth, 0), studio).X;
            double lineLeft = line.TranslatePoint(new Point(0, 0), studio).X;
            double lineRight = line.TranslatePoint(new Point(line.ActualWidth, 0), studio).X;
            double editorLeft = studio.AttributeDefiner.TranslatePoint(new Point(0, 0), studio).X;
            string where = $"bar {barLeft:0.0} to {barRight:0.0}, editor from {editorLeft:0.0} width {studio.AttributeDefiner.ActualWidth:0.0}, line {lineLeft:0.0} to {lineRight:0.0}";
            Assert.True(Math.Abs(barLeft - lineLeft) < 1 && Math.Abs(barRight - lineRight) < 1, where);

            // Placed there is not drawn there: no element between the line and the bar
            // may cut the line's drawing short (his report of 2026-12-14 was of what is
            // drawn; a clip at the editor's padding first hid the line's ends).
            // (The drawer rolls open over time, so a clip's height is not read here; its
            // left and right edges must take in the whole line.)
            var clips = new System.Collections.Generic.List<string>();
            for (DependencyObject? node = line; node is not null && !ReferenceEquals(node, bar); node = System.Windows.Media.VisualTreeHelper.GetParent(node))
            {
                if (node is not UIElement element || System.Windows.Media.VisualTreeHelper.GetClip(element) is not { } clip) continue;
                double clipLeft = element.TranslatePoint(new Point(clip.Bounds.Left, 0), studio).X;
                double clipRight = element.TranslatePoint(new Point(clip.Bounds.Right, 0), studio).X;
                if (clipLeft > lineLeft + 0.5 || clipRight < lineRight - 0.5)
                    clips.Add($"{element.GetType().Name} {(element as FrameworkElement)?.Name}: {clipLeft:0.0} to {clipRight:0.0}");
            }
            Assert.True(clips.Count == 0, where + "; clips cutting the line: " + string.Join("; ", clips));
        });
    }

    /// <summary>
    /// D258 eleventh amendment: the foot lane of Start a New Palette and Save has a
    /// background of its own, unlike the window's and unlike the buttons', from side to
    /// side of the window.
    /// </summary>
    [Fact]
    public void TheFootLane_HasABackgroundOfItsOwn_FromSideToSide()
    {
        var composition = CompositionWithTwoLocalPalettes();
        WithStudio(composition, studio =>
        {
            var lane = studio.BottomLaneBackground;
            var laneColor = ((System.Windows.Media.SolidColorBrush)lane.Background).Color;
            var windowColor = ((System.Windows.Media.SolidColorBrush)studio.FindResource("ZyWndBackground")).Color;
            var buttonColor = ((System.Windows.Media.SolidColorBrush)studio.SaveButton.Background).Color;
            Assert.NotEqual(windowColor, laneColor);
            Assert.NotEqual(buttonColor, laneColor);

            // From the window's left edge to its right: as wide as the bar of the editor above it.
            var bar = studio.AttributeEditorBar;
            Assert.Equal(bar.TranslatePoint(new Point(0, 0), studio).X, lane.TranslatePoint(new Point(0, 0), studio).X, 1);
            Assert.Equal(bar.ActualWidth, lane.ActualWidth, 1);
            Assert.True(lane.IsAncestorOf(studio.SaveButton) && lane.IsAncestorOf(studio.StartOverButton));
        });
    }

    [Fact]
    public void ALocalPaletteIsDeletedOnlyThroughTheWarning_AndTheCompositionThenCountsAsChanged()
    {
        var composition = CompositionWithTwoLocalPalettes();
        WithStudio(composition, studio =>
        {
            var palette = studio.SavedPaletteListed(PaletteScope.Local, "First local")!;
            Assert.NotNull(palette);

            string warning = studio.DeletionWarning(palette);
            Assert.Contains("DELETE the Local palette \"First local\"", warning);
            Assert.Contains("THIS CANNOT BE UNDONE", warning);
            Assert.Contains("not touched", warning);

            // Cancel: nothing goes.
            string? asked = null;
            studio.ConfirmDeletionOverride = text => { asked = text; return false; };
            Assert.False(studio.DeleteSavedPalette(palette));
            Assert.Equal(warning, asked);
            Assert.Equal(2, composition.Palettes.Count);
            Assert.False(composition.HasUnsavedChanges);

            // Delete: it goes from the composition and from the list.
            studio.ConfirmDeletionOverride = _ => true;
            Assert.True(studio.DeleteSavedPalette(palette));
            Assert.Equal(new[] { "Second local" }, composition.Palettes.Select(p => p.Name));
            Assert.True(composition.HasUnsavedChanges);
            Assert.Null(studio.SavedPaletteListed(PaletteScope.Local, "First local"));
            Assert.NotNull(studio.SavedPaletteListed(PaletteScope.Local, "Second local"));
        });
    }

    /// <summary>
    /// D252 thirteenth amendment (his words 2026-11-30): "Local palettes are always
    /// extensible. System palettes may or may not be extensible." The studio's System
    /// Fixed / User Extensible button gives a System palette the choice; on a Local
    /// palette it reads User Extensible, greyed out, and a click changes nothing.
    /// </summary>
    [Fact]
    public void TheExtensibilityButton_GivesASystemPaletteTheChoice_AndTakesNoClickOnALocalPalette()
    {
        var composition = CompositionWithTwoLocalPalettes();
        WithStudio(composition, studio =>
        {
            studio.CloseAskOverride = _ => true;
            void Click(System.Windows.Controls.Button button)
            {
                button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));
                Pump();
            }

            // A new palette is a System palette, fixed until the button is clicked.
            Assert.Equal("System", studio.ScopeToggle.Content);
            Assert.Equal("System Fixed", studio.ExtensibleToggle.Content);
            Assert.True(studio.ExtensibleToggle.IsEnabled);

            // Made Local: extensible, the button greyed out; a click changes nothing.
            Click(studio.ScopeToggle);
            Assert.Equal("Local", studio.ScopeToggle.Content);
            Assert.Equal("User Extensible", studio.ExtensibleToggle.Content);
            Assert.False(studio.ExtensibleToggle.IsEnabled);
            Assert.Equal(Zylafaun.Views.Controls.SplitBorderToggleState.Alternate,
                Zylafaun.Views.Controls.SplitBorderToggle.GetState(studio.ExtensibleToggle));
            Click(studio.ExtensibleToggle);
            Assert.Equal("User Extensible", studio.ExtensibleToggle.Content);

            // Back to System: the choice it had there, and the button takes clicks again.
            Click(studio.ScopeToggle);
            Assert.Equal("System", studio.ScopeToggle.Content);
            Assert.Equal("System Fixed", studio.ExtensibleToggle.Content);
            Assert.True(studio.ExtensibleToggle.IsEnabled);
            Click(studio.ExtensibleToggle);
            Assert.Equal("User Extensible", studio.ExtensibleToggle.Content);
            Click(studio.ExtensibleToggle);
            Assert.Equal("System Fixed", studio.ExtensibleToggle.Content);
        });
    }

    /// <summary>
    /// D260 first amendment (his words 2026-11-28): in the studio the editor's submit
    /// reads "Add attribute to Palette" and puts the new attribute's button on the
    /// palette; the attribute itself enters the tree the System / Local button names
    /// (Local here, so the system attribute library is never written).
    /// </summary>
    [Fact]
    public void TheEditorsSubmit_PutsTheNewAttributeOnThePalette_AndEntersItInTheComposition()
    {
        var composition = CompositionWithTwoLocalPalettes();
        WithStudio(composition, studio =>
        {
            studio.ScopeToggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, studio.ScopeToggle));
            Pump();
            Assert.Equal("Local", studio.ScopeToggle.Content);
            Assert.Equal("Add attribute to Palette", studio.AttributeDefiner.AddAttributeToButton.Content);

            var submit = typeof(PaletteCreationStudioDialog).GetMethod("AttributeDefiner_AttributeDefined",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            void Enter(string name, ZySymbol sememe, bool expectAccepted)
            {
                var args = new Zylafaun.Views.Controls.AttributeDefinedEventArgs(new ZyAttribute { Name = name, PrimarySymbol = sememe });
                submit.Invoke(studio, new object?[] { studio.AttributeDefiner, args });
                Pump();
                Assert.Equal(expectAccepted, args.Accepted);
            }

            Enter("Cadence_new", ZySymbol.Cadence, true);
            Enter("Meter_new", ZySymbol.Tempo, true);
            Enter("Cadence_newer", ZySymbol.Cadence, true);

            var palette = Assert.IsType<Zylafaun.Views.Controls.Palettes.StudioPaletteControl>(studio.PreviewHost.Child);
            Assert.Equal(new[] { "Cadence_new", "Cadence_newer", "Meter_new" }, palette.Palette.Buttons.Select(b => b.TargetId));
            Assert.All(palette.Palette.Buttons, b => Assert.Equal(PaletteScope.Local, b.Scope));
            Assert.Equal(new[] { 1 }, palette.SelectedIndices);   // the last one entered, where it went
            Assert.True(composition.Attributes.Contains("Cadence_new"));
            Assert.True(composition.Attributes.Contains("Meter_new"));
            Assert.True(composition.Attributes.Contains("Cadence_newer"));
        });
    }

    [Fact]
    public void APaletteDeletedWhileOpenHere_StaysInTheWindowAsUnsavedWork()
    {
        var composition = CompositionWithTwoLocalPalettes();
        WithStudio(composition, studio =>
        {
            var palette = studio.SavedPaletteListed(PaletteScope.Local, "Second local")!;
            Assert.True(studio.OpenSavedPalette(palette));
            Pump();
            // Opened, the palette's own tree shows in the list, the palette marked there.
            Assert.Equal(PaletteScope.Local, studio.SavedPalettesShown);
            Assert.Contains("Second local (open here)", studio.SavedPaletteRowTexts);
            Assert.False(studio.HasUnsavedWork);
            Assert.Contains("open in this window", studio.DeletionWarning(palette));

            studio.ConfirmDeletionOverride = _ => true;
            Assert.True(studio.DeleteSavedPalette(studio.SavedPaletteListed(PaletteScope.Local, "Second local")!));

            Assert.Equal("Second local", studio.NameBox.Text);
            Assert.True(studio.HasUnsavedWork);
            Assert.DoesNotContain(studio.SavedPaletteRowTexts, row => row.Contains("open here"));
        });
    }
}

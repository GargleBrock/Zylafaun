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
    /// The Palette Selector as the studio makes it, shown off screen; closed after the body.
    /// </summary>
    private static void WithSelector(PaletteCreationStudioDialog studio, Action<PaletteSelectorDialog> body)
    {
        var selector = studio.MakeSelector();
        selector.WindowStartupLocation = WindowStartupLocation.Manual;
        selector.Left = -4000;
        selector.Top = -4000;
        selector.ShowActivated = false;
        selector.Show();
        try
        {
            Pump();
            body(selector);
        }
        finally
        {
            if (selector.IsVisible) selector.Close();
        }
    }

    /// <summary>
    /// D258 thirteenth amendment (his order 2026-12-18): the Saved palettes list and its
    /// toggle left the studio for the Palette Selector, and the lists of what can go on a
    /// palette took their room: the Names list is the width the old list and its gap
    /// gave up wider than it was (about 160 then).
    /// </summary>
    [Fact]
    public void TheStudio_HoldsNoSavedPalettesList_AndTheNamesListTookItsRoom()
    {
        var composition = CompositionWithTwoLocalPalettes();
        WithStudio(composition, studio =>
        {
            Assert.Null(studio.FindName("SavedPalettesList"));
            Assert.Null(studio.FindName("SavedPalettesToggle"));

            // The studio opens on Library Attribute (D258 twelfth amendment): the three lists show.
            Assert.Equal(Visibility.Visible, studio.AtomTagList.Visibility);
            Assert.True(studio.AvailableList.ActualWidth >= 360, $"Names list {studio.AvailableList.ActualWidth:0.0} wide");
            Assert.Equal(studio.AvailableArea.TranslatePoint(new Point(0, 0), studio).X,
                         studio.NameListHeading.TranslatePoint(new Point(0, 0), studio).X, 1);

            // Open a Saved Palette stands in the foot lane, left of Start a New Palette.
            Assert.True(studio.BottomLaneBackground.IsAncestorOf(studio.OpenSavedPaletteButton));
            Assert.True(studio.OpenSavedPaletteButton.TranslatePoint(new Point(0, 0), studio).X
                        < studio.StartOverButton.TranslatePoint(new Point(0, 0), studio).X);
        });
    }

    /// <summary>
    /// D258 thirteenth amendment: the selector's top lane is the toggle that stood above
    /// the studio's list (D258 eleventh amendment), "System Palettes" or "&lt;the
    /// composition's title&gt;: Palettes", and the list shows that tree's palettes under
    /// a heading for their kind.
    /// </summary>
    [Fact]
    public void TheSelectorsTopLane_ShowsTheSystemPalettesOrTheCompositionsPalettes()
    {
        var composition = CompositionWithTwoLocalPalettes();
        composition.Title = "Aeolian seed 4";
        composition.MarkSaved();
        WithStudio(composition, studio => WithSelector(studio, selector =>
        {
            // A new palette here is System, so the selector opens on the System palettes.
            Assert.Equal(PaletteScope.System, selector.ShownTree);
            Assert.Equal("System Palettes", selector.TreeToggleLabel.Text);
            Assert.Equal(Zylafaun.Views.Controls.SplitBorderToggleState.Initial,
                Zylafaun.Views.Controls.SplitBorderToggle.GetState(selector.TreeToggle));
            Assert.DoesNotContain(selector.RowTexts, row => row.Contains(" local ("));

            Click(selector.TreeToggle);
            Assert.Equal(PaletteScope.Local, selector.ShownTree);
            Assert.Equal("Aeolian seed 4: Palettes", selector.TreeToggleLabel.Text);
            Assert.Equal(Zylafaun.Views.Controls.SplitBorderToggleState.Alternate,
                Zylafaun.Views.Controls.SplitBorderToggle.GetState(selector.TreeToggle));
            // Cadence_1 has no Sememe, so both palettes are of that kind.
            Assert.Equal(new[] { "[No Sememe]", "First local (1 button)", "Second local (1 button)" }, selector.RowTexts);

            Click(selector.TreeToggle);
            Assert.Equal(PaletteScope.System, selector.ShownTree);
            Assert.Equal("System Palettes", selector.TreeToggleLabel.Text);

            // The toggle stands at the top, as wide as the list below it.
            double toggleTop = selector.TreeToggle.TranslatePoint(new Point(0, 0), selector).Y;
            double listTop = selector.PaletteList.TranslatePoint(new Point(0, 0), selector).Y;
            Assert.True(toggleTop < listTop);
            Assert.Equal(selector.PaletteList.ActualWidth, selector.TreeToggle.ActualWidth, 1);
        }));
    }

    /// <summary>
    /// D258 thirteenth amendment: "The palettes should be grouped by general type ...
    /// We would expect composition palettes to be mixed fairly often." A palette whose
    /// buttons are all of one kind (the standing of their Sememes) is under that kind;
    /// buttons of two kinds put it under Mixed; the kinds by name, Mixed after them.
    /// </summary>
    [Fact]
    public void TheSelector_GroupsThePalettesByKind_MixedAfterTheKinds()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1) { Title = "Kinds" };
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Final", PrimarySymbol = ZySymbol.Cadence }));
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Half", PrimarySymbol = ZySymbol.Cadence }));
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Slow", PrimarySymbol = ZySymbol.Tempo }));
        PaletteDefinition Palette(string name, params string[] attributes) => new()
        {
            Name = name,
            Scope = PaletteScope.Local,
            Buttons = attributes.Select(a => new PaletteReference { Scope = PaletteScope.Local, TargetId = a }).ToList(),
        };
        composition.Palettes.Add(Palette("Tempi", "Slow"));
        composition.Palettes.Add(Palette("Both", "Final", "Slow"));
        composition.Palettes.Add(Palette("Cadences", "Half", "Final"));
        composition.Palettes.Add(Palette("Closes", "Final"));
        composition.MarkSaved();

        WithStudio(composition, studio => WithSelector(studio, selector =>
        {
            selector.ShownTree = PaletteScope.Local;
            Pump();
            Assert.Equal(new[]
            {
                "[Cadence]", "Cadences (2 buttons)", "Closes (1 button)",
                "[Tempo]", "Tempi (1 button)",
                "[Mixed]", "Both (2 buttons)",
            }, selector.RowTexts);

            // A heading takes no click: only a palette can be highlighted and opened.
            Assert.False(selector.OpenButton.IsEnabled);
            Assert.True(selector.Highlight(PaletteScope.Local, "Both"));
            Pump();
            Assert.True(selector.OpenButton.IsEnabled);
        }));
    }

    /// <summary>The kind of a palette and the order of the kinds, without a window.</summary>
    [Fact]
    public void PaletteKinds_OfOneKind_Mixed_Empty_InOrder()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Final", PrimarySymbol = ZySymbol.Cadence }));
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Slow", PrimarySymbol = ZySymbol.Tempo }));
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Bare" }));
        PaletteDefinition Palette(string name, params string[] attributes) => new()
        {
            Name = name,
            Scope = PaletteScope.Local,
            Buttons = attributes.Select(a => new PaletteReference { Scope = PaletteScope.Local, TargetId = a }).ToList(),
        };

        Assert.Equal("Cadence", Zylafaun.Services.Palettes.PaletteKinds.KindOf(Palette("a", "Final"), composition).Heading);
        Assert.Equal("Mixed", Zylafaun.Services.Palettes.PaletteKinds.KindOf(Palette("b", "Final", "Slow"), composition).Heading);
        Assert.Equal("Empty", Zylafaun.Services.Palettes.PaletteKinds.KindOf(Palette("c"), composition).Heading);
        Assert.Equal("No Sememe", Zylafaun.Services.Palettes.PaletteKinds.KindOf(Palette("d", "Bare"), composition).Heading);
        Assert.Equal("No Sememe", Zylafaun.Services.Palettes.PaletteKinds.KindOf(Palette("e", "Missing"), composition).Heading);

        var groups = Zylafaun.Services.Palettes.PaletteKinds.Group(new[]
        {
            Palette("z", "Final"), Palette("y"), Palette("x", "Final", "Slow"), Palette("w", "Bare"), Palette("v", "Slow"), Palette("A", "Final"),
        }, composition);
        Assert.Equal(new[] { "Cadence", "Tempo", "No Sememe", "Mixed", "Empty" }, groups.Select(g => g.Kind.Heading));
        Assert.Equal(new[] { "A", "z" }, groups[0].Palettes.Select(p => p.Name));
    }

    [Fact]
    public void WithNoCompositionOpen_TheSelectorsCompositionSideSaysSo()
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
                WithSelector(studio, selector =>
                {
                    Click(selector.TreeToggle);
                    Assert.Equal("Composition: Palettes", selector.TreeToggleLabel.Text);
                    Assert.Equal(new[] { "no composition open" }, selector.RowTexts);
                });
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
        WithStudio(composition, studio => WithSelector(studio, selector =>
        {
            var palette = selector.Listed(PaletteScope.Local, "First local")!;
            Assert.NotNull(palette);

            string warning = selector.DeletionWarning(palette);
            Assert.Contains("DELETE the Local palette \"First local\"", warning);
            Assert.Contains("THIS CANNOT BE UNDONE", warning);
            Assert.Contains("not touched", warning);

            // Cancel: nothing goes.
            string? asked = null;
            selector.ConfirmDeletionOverride = text => { asked = text; return false; };
            Assert.False(selector.DeletePalette(palette));
            Assert.Equal(warning, asked);
            Assert.Equal(2, composition.Palettes.Count);
            Assert.False(composition.HasUnsavedChanges);

            // Delete: it goes from the composition and from the list.
            selector.ConfirmDeletionOverride = _ => true;
            Assert.True(selector.DeletePalette(palette));
            Assert.Equal(new[] { "Second local" }, composition.Palettes.Select(p => p.Name));
            Assert.True(composition.HasUnsavedChanges);
            Assert.Null(selector.Listed(PaletteScope.Local, "First local"));
            Assert.NotNull(selector.Listed(PaletteScope.Local, "Second local"));
        }));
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

            // Saved, the palette is in the composition, the studio empties (a new palette
            // is System), and the Palette Selector opens on the composition's palettes,
            // where the one just saved is (D258 thirteenth amendment, choice (e)).
            studio.NameBox.Text = "Saved here";
            studio.SaveButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, studio.SaveButton));
            Pump();
            Assert.Contains(composition.Palettes, p => p.Name == "Saved here");
            Assert.Equal("System", studio.ScopeToggle.Content);
            WithSelector(studio, selector =>
            {
                Assert.Equal(PaletteScope.Local, selector.ShownTree);
                Assert.Contains("Saved here (3 buttons)", selector.RowTexts);
            });
        });
    }

    [Fact]
    public void APaletteChosenInTheSelector_OpensInTheStudio_AndOneDeletedWhileOpenThere_StaysAsUnsavedWork()
    {
        var composition = CompositionWithTwoLocalPalettes();
        WithStudio(composition, studio =>
        {
            // Chosen in the selector (Open or a double-click), it opens in the studio.
            PaletteDefinition? chosen = null;
            WithSelector(studio, selector =>
            {
                Assert.True(selector.Highlight(PaletteScope.Local, "Second local"));
                Pump();
                Click(selector.OpenButton);
                chosen = selector.SelectedPalette;
                Assert.False(selector.IsVisible);
            });
            Assert.NotNull(chosen);
            Assert.Equal(PaletteScope.Local, chosen!.Scope);
            Assert.True(studio.OpenSavedPalette(chosen));
            Pump();
            Assert.Equal("Second local", studio.NameBox.Text);
            Assert.False(studio.HasUnsavedWork);

            // Opened again from the studio, the selector shows the palette's tree and marks it.
            WithSelector(studio, selector =>
            {
                Assert.Equal(PaletteScope.Local, selector.ShownTree);
                Assert.Contains("Second local (open in the studio)", selector.RowTexts);
                var palette = selector.Listed(PaletteScope.Local, "Second local")!;
                Assert.Contains("open in the Palette Creation Studio", selector.DeletionWarning(palette));

                selector.ConfirmDeletionOverride = _ => true;
                Assert.True(selector.DeletePalette(palette));
                Assert.DoesNotContain(selector.RowTexts, row => row.Contains("open in the studio"));
            });

            Assert.Equal("Second local", studio.NameBox.Text);
            Assert.True(studio.HasUnsavedWork);
        });
    }
}

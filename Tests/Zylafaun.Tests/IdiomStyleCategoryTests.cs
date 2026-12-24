using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Services.Serialization;
using Zylafaun.Views.Controls;
using TimeSpan = System.TimeSpan;

namespace Zylafaun.Tests;

/// <summary>
/// D546 second amendment (his order 2026-12-12): "We should not have a category of
/// substyle, only styles. The style drop list includes both fundamental styles and style
/// categories, such as late Renaissance polyphony. For that and similar cases, selecting
/// them opens another drop list immediately beside it, as if it were a pop-up menu that has
/// the actual styles of that style class. When a style is selected from the second pop-up
/// menu drop list it is shown at the top of the style drop list." D546 (2026-11-24) gave
/// the three styles of that category, Palestrina, Byrd and Lassus; its first amendment made
/// the one picked the idiom's style. The style library names them, and Byrd is greyed while it
/// holds no values for him (D599 second amendment, his words 2026-12-23: "Late Renaissance
/// polyphony now includes Orlando di Lasso. Late Renaissance polyphony is a collection of styles.").
/// </summary>
public class IdiomStyleCategoryTests
{
    private const string Category = "Late Renaissance polyphony";

    private static Idiom Diatonic() => new(
        System.Collections.Immutable.ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
        IdiomOrigin.UserSpecified("C"), Syntax.DiatonicModalTempered);

    private static ComboBoxItem? StyleItem(IdiomSpecControl editor, string name) =>
        editor.StyleComboBox.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Content == name);

    private static DropListSubmenu CategoryEntry(IdiomSpecControl editor) =>
        editor.StyleComboBox.Items.OfType<DropListSubmenu>().Single(s => s.Label == Category);

    /// <summary>What a click on an entry of a category's list does.</summary>
    private static void PickInCategory(DropList list, DropListSubmenu category, object entry) =>
        typeof(DropList).GetMethod("PickSubmenuEntry", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(list, new[] { category, entry });

    [Fact]
    public void The_Style_list_holds_the_category_and_its_styles_open_beside_it()
    {
        RunOnStaThread(() =>
        {
            var editor = new IdiomSpecControl();
            var window = Host(editor);
            window.Show();
            try
            {
                Pump();
                editor.Open();
                Pump();

                // There is no Substyle lane.
                Assert.Null(editor.FindName("SubstyleComboBox"));
                Assert.True(editor.StyleComboBox.SubmenuPickIsValue);

                editor.IdiomComboBox.SelectedIndex = 0;   // Diatonic Modal
                Pump();

                // The category is an entry that opens a list of its own, not a style
                // that can be selected; its styles: Palestrina and Lassus, and Byrd greyed.
                Assert.Null(StyleItem(editor, Category));
                var category = CategoryEntry(editor);
                Assert.Equal(new[] { "Palestrina", "Byrd", "Lassus", "Gesualdo" }, category.Entries.Select(e => e.ToString()));
                Assert.IsType<string>(category.Entries[0]);
                Assert.IsType<DropListGreyedEntry>(category.Entries[1]);
                Assert.IsType<string>(category.Entries[2]);
                // The fundamental styles stand in the list itself.
                Assert.NotNull(StyleItem(editor, "Roman school"));
                Assert.Null(StyleItem(editor, "Palestrina"));

                // Nothing picked yet: the box is empty, the style falls back to the idiom's name.
                Assert.Null(editor.StyleComboBox.PickedEntry);
                Assert.Equal("Diatonic Modal", editor.StyleName);

                // A style picked in the category's list is shown in the Style box and is
                // the idiom's style.
                PickInCategory(editor.StyleComboBox, category, "Palestrina");
                Pump();
                Assert.Equal("Palestrina", editor.StyleComboBox.PickedEntry);
                Assert.Equal("Palestrina", editor.StyleName);
                Assert.Null(editor.StyleComboBox.SelectedItem);
                PickInCategory(editor.StyleComboBox, category, "Lassus");
                Pump();
                Assert.Equal("Lassus", editor.StyleComboBox.PickedEntry);
                Assert.Equal("Lassus", editor.StyleName);

                // A style of the list itself, then the category's again, then the same
                // style of the list once more: each is the style in its turn.
                editor.StyleComboBox.SelectedItem = StyleItem(editor, "Roman school");
                Pump();
                Assert.Equal("Roman school", editor.StyleComboBox.PickedEntry);
                Assert.Equal("Roman school", editor.StyleName);
                PickInCategory(editor.StyleComboBox, category, "Palestrina");
                Pump();
                Assert.Equal("Palestrina", editor.StyleName);
                editor.StyleComboBox.SelectedItem = StyleItem(editor, "Roman school");
                Pump();
                Assert.Equal("Roman school", editor.StyleName);

                // Another idiom empties the box.
                editor.IdiomComboBox.SelectedIndex = 1;   // 12-Tone Row
                Pump();
                Assert.Null(editor.StyleComboBox.PickedEntry);
                Assert.Empty(editor.StyleComboBox.Items.OfType<DropListSubmenu>());
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void An_idiom_in_a_style_of_the_category_opens_with_that_style_in_the_box()
    {
        RunOnStaThread(() =>
        {
            var editor = new IdiomSpecControl();
            var window = Host(editor);
            window.Show();
            try
            {
                Pump();

                // Saved in the style Palestrina: the box shows Palestrina, and nothing
                // is added to the list for it.
                editor.Open(initial: Diatonic(), existingName: "Palestrina", editSlot: 0);
                Pump();
                Assert.Equal("Palestrina", editor.StyleComboBox.PickedEntry);
                Assert.Equal("Palestrina", editor.StyleName);
                Assert.Null(StyleItem(editor, "Palestrina"));
                Assert.Single(editor.StyleComboBox.Items.OfType<DropListSubmenu>());

                editor.Open(initial: Diatonic(), existingName: "Lassus", editSlot: 0);
                Pump();
                Assert.Equal("Lassus", editor.StyleComboBox.PickedEntry);
                Assert.Null(StyleItem(editor, "Lassus"));

                // Saved under the category's own name (before 2026-11-24's first
                // amendment): a collection of styles is no style, and none is picked.
                editor.Open(initial: Diatonic(), existingName: Category, editSlot: 0);
                Pump();
                Assert.Null(editor.StyleComboBox.PickedEntry);
                Assert.Equal("Diatonic Modal", editor.StyleName);
                Assert.Null(StyleItem(editor, Category));

                // A style of the list itself.
                editor.Open(initial: Diatonic(), existingName: "Roman school", editSlot: 0);
                Pump();
                Assert.Equal("Roman school", editor.StyleName);
                Assert.Same(StyleItem(editor, "Roman school"), editor.StyleComboBox.SelectedItem);

                // A name typed by hand long ago is kept as an entry of its own.
                editor.Open(initial: Diatonic(), existingName: "My own style", editSlot: 0);
                Pump();
                Assert.Equal("My own style", editor.StyleName);
                Assert.NotNull(StyleItem(editor, "My own style"));

                // Read-only greys the Style list; the style stays shown.
                editor.Open(initial: Diatonic(), existingName: "Palestrina", editSlot: 0);
                editor.SetReadOnly(true);
                Assert.False(editor.StyleComboBox.IsEnabled);
                Assert.Equal("Palestrina", editor.StyleName);
                editor.SetReadOnly(false);
                Assert.True(editor.StyleComboBox.IsEnabled);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>A category selected by code (a click opens its list instead) is no style:
    /// it picks none and is not left selected.</summary>
    [Fact]
    public void A_category_selected_by_code_picks_no_style()
    {
        RunOnStaThread(() =>
        {
            var editor = new IdiomSpecControl();
            var window = Host(editor);
            window.Show();
            try
            {
                Pump();
                editor.Open();
                editor.IdiomComboBox.SelectedIndex = 0;
                Pump();
                editor.StyleComboBox.SelectedItem = CategoryEntry(editor);
                Pump();
                Assert.Null(editor.StyleComboBox.PickedEntry);
                Assert.Null(editor.StyleComboBox.SelectedItem);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>The lists opened for real, off screen: the category's list stands open
    /// beside the Style list; Byrd is grey and a click on it does nothing, both lists
    /// staying open; a click on Palestrina closes both and puts it in the box.</summary>
    [Fact]
    public void In_the_open_category_list_a_greyed_style_cannot_be_picked()
    {
        RunOnStaThread(() =>
        {
            var editor = new IdiomSpecControl();
            var window = Host(editor);
            window.Show();
            try
            {
                Pump();
                editor.Open();
                editor.IdiomComboBox.SelectedIndex = 0;
                Pump();
                var list = editor.StyleComboBox;
                var category = CategoryEntry(editor);

                list.OpenWithSubmenu(category);
                Wait(TimeSpan.FromMilliseconds(400));
                Assert.True(list.IsDropDownOpen);
                Assert.True(list.IsSubmenuOpen, "the category's list did not open");

                var entries = list.SubmenuEntries!;
                var palestrina = (FrameworkElement)entries.ItemContainerGenerator.ContainerFromIndex(0);
                var byrd = (FrameworkElement)entries.ItemContainerGenerator.ContainerFromIndex(1);
                var grey = System.Windows.Media.Color.FromRgb(0x6E, 0x6E, 0x6E);
                Assert.Equal(grey, ForegroundOf(byrd));
                Assert.NotEqual(grey, ForegroundOf(palestrina));

                // The category's list stands at the right of the Style list's entry.
                var owner = (FrameworkElement)list.ItemContainerGenerator.ContainerFromItem(category);
                Assert.True(palestrina.PointToScreen(new Point(0, 0)).X >= owner.PointToScreen(new Point(owner.ActualWidth, 0)).X - 0.5);

                Release(byrd);
                Pump();
                Assert.True(list.IsDropDownOpen, "a click on a greyed style closed the list");
                Assert.True(list.IsSubmenuOpen, "a click on a greyed style closed the category's list");
                Assert.Null(list.PickedEntry);

                Release(palestrina);
                Wait(TimeSpan.FromMilliseconds(300));
                Assert.False(list.IsDropDownOpen);
                Assert.Equal("Palestrina", list.PickedEntry);
                Assert.Equal("Palestrina", editor.StyleName);
            }
            finally { window.Close(); }
        });
    }

    private static System.Windows.Media.Color ForegroundOf(FrameworkElement entry)
    {
        var plate = (DependencyObject)System.Windows.Media.VisualTreeHelper.GetChild(entry, 0);
        return ((System.Windows.Media.SolidColorBrush)System.Windows.Documents.TextElement.GetForeground(plate)).Color;
    }

    private static void Release(UIElement entry) =>
        entry.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(
            System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Left)
        { RoutedEvent = UIElement.PreviewMouseUpEvent });

    private static void Wait(TimeSpan time)
    {
        var frame = new DispatcherFrame();
        var stop = new DispatcherTimer { Interval = time };
        stop.Tick += (_, _) => { stop.Stop(); frame.Continue = false; };
        stop.Start();
        Dispatcher.PushFrame(frame);
    }

    [Fact]
    public void A_style_of_a_category_is_saved_as_the_idioms_style()
    {
        var comp = new Composition { Title = "Mass setting" };
        var record = comp.Idioms[0];
        record.Name = "Mass";
        record.Idiom = Diatonic();
        record.StyleName = "Palestrina";

        string path = Path.Combine(Path.GetTempPath(), "ZylafaunStyleCategory_" + Guid.NewGuid().ToString("N") + ".zycomp");
        try
        {
            CompositionFileService.Save(comp, path);
            Assert.DoesNotContain("substyleName", File.ReadAllText(path), StringComparison.OrdinalIgnoreCase);
            var read = CompositionFileService.Load(path).Composition;
            Assert.Equal("Palestrina", read.Idioms[0].StyleName);
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
    }

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void Pump()
    {
        for (int i = 0; i < 3; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static Window Host(FrameworkElement content) => new()
    {
        Content = content,
        Left = -20000, Top = -20000, Width = 1200, Height = 500,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };
}

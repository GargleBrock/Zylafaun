using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Colors;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D484 (his order 2026-11-10): the undivided composition block gets Add/Edit Channels,
/// its channels standing for the whole composition and saved with it though the sketch
/// holds no member; the drawer shows the channel list at the very top and the channel
/// initialization inside it, with no bar of its own, disabled until a clef is chosen;
/// the clef list reads "Treble" (no "(G)") and has no Treble 15ma; a new channel starts
/// in the color most distinct from the colors already in use.
/// </summary>
public class CompositionChannelDrawerTests
{
    // ── The model: channels at the composition itself ─────────────────────────

    [Fact]
    public void CompositionChannels_Materialize_RoundTripWithNoMember_AndUndo()
    {
        var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "Opus 1" };
        var voice = comp.ChannelResources.Add(new ChannelResource
        {
            Name = "Voice 1", ClefType = ClefType.TrebleG, DisplayColor = "#12AB34",
        });
        comp.SketchForm.ChannelInstantiations.Add(voice.Id);
        Assert.Empty(comp.SketchForm.Members);

        comp.SyncSurfaceChannelsToInstantiations();
        var materialized = comp.ChannelMetadata.Values.Single(c => c.IsSurface);
        Assert.Equal(voice.Id, materialized.Parameters["ChannelResourceId"]);

        // Saved although the sketch holds no member.
        var file = CompositionMapper.ToFileDto(comp);
        Assert.NotNull(file.Composition.SketchForm);
        var restored = CompositionMapper.FromFileDto(file);
        Assert.Equal(voice.Id, Assert.Single(restored.SketchForm.ChannelInstantiations));
        Assert.Empty(restored.SketchForm.Members);

        // The sketch's undo carries the composition's list too.
        string snapshot = SketchFormSnapshot.Capture(comp.SketchForm, comp.ChannelResources);
        var list = comp.SketchForm.ChannelInstantiations;
        list.Clear();
        Assert.True(SketchFormSnapshot.RestoreInto(comp.SketchForm, comp.ChannelResources, snapshot));
        Assert.Same(list, comp.SketchForm.ChannelInstantiations);
        Assert.Equal(new[] { voice.Id }, list);
    }

    [Fact]
    public void AnEmptySketch_IsStillNotWritten()
    {
        var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2);
        Assert.Null(CompositionMapper.ToFileDto(comp).Composition.SketchForm);
    }

    // ── The new channel's color ──────────────────────────────────────────────

    [Fact]
    public void NextDistinct_KeepsAwayFromEveryColorInUse()
    {
        var inUse = new List<string?>();
        var picks = new List<RgbColor>();
        for (int i = 0; i < 8; i++)
        {
            string next = ChannelColors.NextDistinct(inUse);
            Assert.True(ChannelColors.TryRead(next, out var color));
            picks.Add(color);
            inUse.Add(next);
        }

        Assert.Equal(picks.Count, picks.Distinct().Count());

        // Each pick stands well apart from every color before it and from the background.
        for (int i = 0; i < picks.Count; i++)
        {
            var lab = OkLab.FromSrgb(picks[i]);
            Assert.True(OkLab.Distance(lab, OkLab.FromSrgb(ChannelColors.Background)) > 0.3);
            for (int j = 0; j < i; j++)
                Assert.True(OkLab.Distance(lab, OkLab.FromSrgb(picks[j])) > 0.1,
                    $"pick {i} {picks[i]} is close to pick {j} {picks[j]}");
        }

        // Deterministic.
        Assert.Equal(inUse[3], ChannelColors.NextDistinct(inUse.Take(3)));
    }

    [Fact]
    public void NextDistinct_ReadsWpfColorsAndPassesOverJunk()
    {
        // WPF writes "#AARRGGBB"; the alpha is dropped.
        Assert.True(ChannelColors.TryRead("#FF12AB34", out var argb));
        Assert.Equal(new RgbColor(0x12, 0xAB, 0x34), argb);
        Assert.True(ChannelColors.TryRead("#12AB34", out var rgb));
        Assert.Equal(argb, rgb);
        Assert.False(ChannelColors.TryRead("junk", out _));
        Assert.False(ChannelColors.TryRead(null, out _));

        string alone = ChannelColors.NextDistinct(Array.Empty<string?>());
        Assert.Equal(alone, ChannelColors.NextDistinct(new[] { "junk", null, "" }));
        Assert.NotEqual(alone, ChannelColors.NextDistinct(new[] { alone }));
    }

    // ── The view ─────────────────────────────────────────────────────────────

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

    private static void Pump(int rounds = 8)
    {
        for (int i = 0; i < rounds; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static object? Call(object target, string method, params object?[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .Invoke(target, args);

    /// <summary>
    /// Picks MIDI number <paramref name="number"/> (1 to 48) in the entry's Channel list as
    /// he does: the number's entry in the submenu of its group of sixteen (D281 fourth and
    /// seventh amendments), then the dispatcher run so the pick is reported.
    /// </summary>
    private static void PickMidiNumber(SurfaceChannelInitializationControl entry, int number)
    {
        var list = (DropList)entry.FindName("MidiChannelComboBox");
        var groups = list.Items.Cast<DropListSubmenu>().ToList();
        var group = groups[(number - 1) / 16];
        Call(list, "PickSubmenuEntry", group, group.Entries[(number - 1) % 16]);
        Pump();
    }

    private static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target)!;

    /// <summary>The open context menu's item of that header, found among the popups on show.</summary>
    private static MenuItem? OpenMenuItem(string header)
    {
        foreach (PresentationSource source in PresentationSource.CurrentSources)
        {
            // Other tests' windows live on other threads; touching them throws.
            if (!source.CheckAccess()) continue;
            if (source.RootVisual is not DependencyObject root) continue;
            var found = Descendants(root).OfType<MenuItem>().FirstOrDefault(m => (m.Header as string) == header);
            if (found != null) return found;
        }
        return null;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        int n = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i)))
                yield return d;
    }

    /// <summary>
    /// D80 amendment 9 (his choice 2026-11-25, "1, submenus"): a list too long for the
    /// screen opens on groups. In the channel's entry, From and To (128 pitches) open on
    /// the eleven octaves, each a submenu of its notes, and the note picked is the list's
    /// value; Instrument (26) opens whole. Every list of the entry is a DropList.
    /// </summary>
    [Fact]
    public void FromAndTo_OpenOnTheOctaves_AndTheNotePickedIsTheValue()
    {
        RunOnStaThread(() =>
        {
            var panel = new SurfaceChannelInitializationControl();
            var from = Assert.IsType<DropList>(panel.FindName("LowestPitchComboBox"));
            var to = Assert.IsType<DropList>(panel.FindName("HighestPitchComboBox"));
            Assert.True(from.SubmenuPickIsValue);
            Assert.True(to.SubmenuPickIsValue);
            Assert.IsType<DropList>(panel.FindName("MidiProgramComboBox"));

            var octaves = from.Items.Cast<DropListSubmenu>().ToList();
            Assert.Equal(11, octaves.Count);
            Assert.Equal("C-1 – B-1", octaves[0].Label);
            Assert.Equal("C4 – B4", octaves[5].Label);
            Assert.Equal("C9 – G9", octaves[10].Label);
            Assert.Equal(12, octaves[5].Entries.Count);
            Assert.Equal(8, octaves[10].Entries.Count);
            Assert.Equal("C4 (60)", octaves[5].Entries[0].ToString());

            // A clef's usual range is shown as the two values.
            panel.Open(ClefType.BassF);
            Assert.Equal("C2 (36)", from.PickedEntry?.ToString());
            Assert.Equal("C4 (60)", to.PickedEntry?.ToString());

            // A note picked in an octave's submenu becomes the value, and the entry
            // reports the change and reads it.
            int changes = 0;
            panel.Changed += (_, _) => changes++;
            Call(to, "PickSubmenuEntry", octaves[5], octaves[5].Entries[7]);
            Pump();
            Assert.Equal("G4 (67)", to.PickedEntry?.ToString());
            Assert.Equal(1, changes);
            Assert.True(panel.TryCapture());
            Assert.Equal(36, panel.LowestPitch);
            Assert.Equal(67, panel.HighestPitch);

            // At rest both show nothing.
            panel.Rest();
            Assert.Null(from.PickedEntry);
            Assert.Null(to.PickedEntry);
        });
    }

    /// <summary>D80 amendment 9 in the house DropList: with SubmenuPickIsValue off (the
    /// default, D422's action menus) a submenu pick leaves no value.</summary>
    [Fact]
    public void A_submenu_pick_is_a_value_only_where_the_list_says_so()
    {
        RunOnStaThread(() =>
        {
            var group = new DropListSubmenu("Group", new object[] { "a", "b" });
            var plain = new DropList { ItemsSource = new[] { group } };
            Call(plain, "PickSubmenuEntry", group, "b");
            Assert.Null(plain.PickedEntry);

            var valued = new DropList { ItemsSource = new[] { group }, SubmenuPickIsValue = true };
            Call(valued, "PickSubmenuEntry", group, "b");
            Assert.Equal("b", valued.PickedEntry);
        });
    }

    [Fact]
    public void TheClefList_ReadsTreble_AndHasNoTreble15ma_AndRestsDisabled()
    {
        RunOnStaThread(() =>
        {
            var panel = new SurfaceChannelInitializationControl();
            var combo = (ComboBox)panel.FindName("ClefTypeComboBox");
            var names = combo.Items.Cast<object>()
                .Select(i => (string)i.GetType().GetProperty("DisplayName")!.GetValue(i)!).ToList();
            Assert.Equal("Treble", names[0]);
            Assert.DoesNotContain("Treble (G)", names);
            Assert.DoesNotContain("Treble 15ma", names);
            Assert.Contains("Treble 15mb", names);
            // D484 first amendment: Alto keeps its (C); Bass loses its (F).
            Assert.Contains("Alto (C)", names);
            Assert.Contains("Bass", names);
            Assert.DoesNotContain("Bass (F)", names);

            // Constructed for the modal window, it is enabled, its OK / Cancel lane clear,
            // the buttons 6px under the color row and 10px from the right and the foot.
            var fields = (FrameworkElement)panel.FindName("EntryFields");
            var buttons = (FrameworkElement)panel.FindName("ButtonRow");
            var lane = (Border)panel.FindName("ButtonLane");
            Assert.True(panel.IsEnabled);
            Assert.Null(panel.ButtonLaneBackground);
            Assert.Equal(new Thickness(10, 6, 10, 10), panel.ButtonLanePadding);
            Assert.Same(lane, buttons.Parent);
            // At rest, disabled: the fields and the buttons dim, the lane's own
            // background does not (D484 fourteenth amendment: the Sketch's lane is black).
            panel.Rest();
            Assert.False(panel.IsEnabled);
            Assert.Equal(SurfaceChannelInitializationControl.DisabledOpacity, fields.Opacity);
            Assert.Equal(SurfaceChannelInitializationControl.DisabledOpacity, buttons.Opacity);
            Assert.Equal(1.0, panel.Opacity);
            Assert.Equal(1.0, lane.Opacity);
            Assert.Equal("", ((TextBox)panel.FindName("ChannelNameTextBox")).Text);
            panel.Open(ClefType.BassF);
            Assert.True(panel.IsEnabled);
            Assert.Equal(1.0, fields.Opacity);
            Assert.Equal(1.0, buttons.Opacity);
        });
    }

    [Fact]
    public void TheCompositionBlock_OpensTheDrawerOnTheComposition_AndTheEntryWaitsForAClef()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "Opus 1" };
            var view = new SketchView();
            var window = new Window
            {
                Content = view,
                Left = -20000, Top = -20000, Width = 1400, Height = 900,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                view.SetComposition(comp);
                Pump();

                // The layout (D484 twelfth and fourteenth amendments): the clef-selection
                // row at the very top, the list under it, the two in the channel group at
                // the left; the time, key and tempo right of them; the entry under both,
                // across the drawer. The Time, Key and Tempo bar is gone.
                var list = (ListBox)view.FindName("ChannelListBox");
                var entry = (SurfaceChannelInitializationControl)view.FindName("ChannelInitPanel");
                var group = (StackPanel)view.FindName("ChannelGroup");
                var signatures = (Grid)view.FindName("SignatureContent");
                Assert.Same(group, ((FrameworkElement)view.FindName("ChannelEditLane")).Parent);
                Assert.Same(group, ((FrameworkElement)list.Parent).Parent);
                Assert.Equal(0, group.Children.IndexOf((UIElement)view.FindName("ChannelEditLane")));
                Assert.Equal((0, 0), (Grid.GetRow(group), Grid.GetColumn(group)));
                Assert.Equal((0, 1), (Grid.GetRow(signatures), Grid.GetColumn(signatures)));
                Assert.Equal((1, 0, 3), (Grid.GetRow(entry), Grid.GetColumn(entry), Grid.GetColumnSpan(entry)));
                Assert.Same(view.FindName("ChannelContent"), signatures.Parent);
                Assert.Null(view.FindName("SignatureBar"));
                Assert.Null(view.FindName("ChannelInitBar"));
                Assert.False(entry.IsEnabled);

                // A right-click on the undivided composition's block offers Add/Edit Channels.
                var block = Field<FrameworkElement>(view, "_compositionBlockElement");
                block.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right)
                {
                    RoutedEvent = UIElement.MouseRightButtonUpEvent,
                });
                Pump();
                var item = OpenMenuItem("Add/Edit Channels");
                Assert.NotNull(item);
                item!.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                ((ContextMenu)ItemsControl.ItemsControlFromItemContainer(item)).IsOpen = false;
                Pump();

                var bar = (DropdownBar)view.FindName("ChannelBar");
                Assert.Equal(Visibility.Visible, bar.Visibility);
                Assert.Contains("Opus 1", bar.Title);
                Assert.Same(comp.SketchForm.ChannelInstantiations, Field<List<int>>(view, "_channelTargetIds"));
                Assert.False(entry.IsEnabled);

                // D484 thirteenth amendment: no − button (the Delete key takes a staff
                // out); the list's right edge stands under the ↓ button's right edge; the
                // four short lists of the entry are house DropLists.
                Pump();
                var lane = (WrapPanel)view.FindName("ChannelEditLane");
                Assert.DoesNotContain(lane.Children.OfType<Button>(), b => (b.Content as TextBlock)?.Text == "−");
                var down = (Button)view.FindName("ChannelDownButton");
                var content = (FrameworkElement)view.FindName("ChannelContent");
                var frame = (Border)view.FindName("ChannelListFrame");
                Assert.True(down.ActualWidth > 0, "The drawer's row was not laid out.");
                double downRight = down.TransformToAncestor(content).Transform(new Point(down.ActualWidth, 0)).X;
                double frameRight = frame.TransformToAncestor(content).Transform(new Point(frame.ActualWidth, 0)).X;
                Assert.InRange(frameRight, downRight - 0.5, downRight + 0.5);

                // D484 fourteenth amendment: the drawer's content runs the drawer's width;
                // the clef row, the list and the entry's fields stand 10px from its left
                // edge; the time, key and tempo 20px right of the clef row.
                double X(FrameworkElement e) => e.TransformToAncestor(content).Transform(new Point(0, 0)).X;
                Assert.InRange(content.ActualWidth, bar.ActualWidth - 0.5, bar.ActualWidth + 0.5);
                Assert.InRange(X(lane), 9.5, 10.5);
                Assert.InRange(X(frame), 9.5, 10.5);
                Assert.InRange(X((FrameworkElement)entry.FindName("ChannelNameTextBox")), 9.5, 10.5);
                Assert.InRange(X(signatures), X(group) + group.ActualWidth + 19.5, X(group) + group.ActualWidth + 20.5);

                // D558: the entry shows no OK / Cancel lane of its own in the Sketch. The black
                // lane with OK and Cancel runs across the very bottom of the Sketch window, as
                // high as the entry's lane was at the drawer's foot, the two buttons at its right
                // end 10px in; a light gray line 1px high crosses the window 6px above it.
                Assert.False(entry.ShowsButtonLane);
                Assert.Equal(Visibility.Collapsed, ((Border)entry.FindName("ButtonLane")).Visibility);
                double VX(FrameworkElement e) => e.TransformToAncestor(view).Transform(new Point(0, 0)).X;
                double VY(FrameworkElement e) => e.TransformToAncestor(view).Transform(new Point(0, 0)).Y;
                var sketchLane = (Border)view.FindName("SketchOkCancelLane");
                var line = (Border)view.FindName("SketchOkCancelLine");
                Assert.Equal(Colors.Black, ((SolidColorBrush)sketchLane.Background).Color);
                Assert.InRange(VX(sketchLane), -0.5, 0.5);
                Assert.InRange(sketchLane.ActualWidth, view.ActualWidth - 0.5, view.ActualWidth + 0.5);
                Assert.InRange(VY(sketchLane) + sketchLane.ActualHeight, view.ActualHeight - 0.5, view.ActualHeight + 0.5);
                var ok = (Button)view.FindName("SketchOkButton");
                var cancel = (Button)view.FindName("SketchCancelButton");
                Assert.Equal("OK", ok.Content);
                Assert.Equal("Cancel", cancel.Content);
                Assert.InRange(VX(cancel) + cancel.ActualWidth, view.ActualWidth - 10.5, view.ActualWidth - 9.5);
                Assert.True(VX(ok) < VX(cancel), "OK stands left of Cancel.");
                var was = new SurfaceChannelInitializationControl { ButtonLanePadding = new Thickness(10, 6, 10, 6) };
                var wasLane = (Border)was.FindName("ButtonLane");
                wasLane.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.InRange(sketchLane.ActualHeight, wasLane.DesiredSize.Height - 0.5, wasLane.DesiredSize.Height + 0.5);
                Assert.Equal(1.0, line.ActualHeight);
                Assert.InRange(line.ActualWidth, view.ActualWidth - 0.5, view.ActualWidth + 0.5);
                Assert.InRange(VY(sketchLane) - (VY(line) + line.ActualHeight), 5.5, 6.5);
                Assert.Equal(Color.FromRgb(0xA0, 0xA0, 0xA0), ((SolidColorBrush)line.Background).Color);
                Assert.False(entry.IsEnabled);
                Assert.Equal(1.0, entry.Opacity);
                foreach (var name in new[] { "ClefTypeComboBox", "OctaveOffsetComboBox", "SemitoneOffsetComboBox", "MidiChannelComboBox" })
                    Assert.IsType<DropList>(entry.FindName(name));
                // The Sketch's Form Templates list is a DropList drawn as one: no
                // ChevronComboBox style laid over it (it still was, until 2026-11-26).
                var templates = Assert.IsType<DropList>(view.FindName("FormTemplateCombo"));
                Assert.Null(templates.Style);

                // A clef chosen: the channel is the composition's, its entry enabled,
                // its color the most distinct one.
                Call(view, "AddChannelAtTarget", ClefType.TrebleG);
                var first = comp.ChannelResources.Find(Assert.Single(comp.SketchForm.ChannelInstantiations))!;
                Assert.True(entry.IsEnabled);
                Assert.Equal(ChannelColors.NextDistinct(Array.Empty<string?>()), first.DisplayColor);
                Assert.Single(comp.ChannelMetadata.Values, c => c.IsSurface);
                Assert.Single(list.Items);

                // The entry's Cancel puts it at rest again; the staff stays.
                Call(view, "ChannelEntryCancelButton_Click", entry, new RoutedEventArgs());
                Assert.False(entry.IsEnabled);
                Assert.Single(comp.SketchForm.ChannelInstantiations);

                // The next channel keeps its distance from the first.
                Call(view, "AddChannelAtTarget", ClefType.BassF);
                var second = comp.ChannelResources.Find(comp.SketchForm.ChannelInstantiations[1])!;
                Assert.NotEqual(first.DisplayColor, second.DisplayColor);
                Assert.Equal(ChannelColors.NextDistinct(new[] { first.DisplayColor }), second.DisplayColor);

                // Set Values applies and rests.
                Call(view, "ChannelEntryKeepButton_Click", entry, new RoutedEventArgs());
                Assert.False(entry.IsEnabled);
                Assert.Equal(2, list.Items.Count);

                // A double-click on a row is a clef chosen too.
                list.SelectedIndex = 0;
                Call(view, "ChannelListBox_MouseDoubleClick", list,
                    new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent });
                Assert.True(entry.IsEnabled);
                Assert.Equal("Voice 1", ((TextBox)entry.FindName("ChannelNameTextBox")).Text);

                // D484 second amendment: a color chosen reaches the channel at once,
                // with no OK, and its row stays selected.
                string before = first.DisplayColor;
                var red = Color.FromRgb(0xFF, 0x00, 0x00);
                entry.ChooseColor(red);
                Assert.Equal(red.ToString(), first.DisplayColor);
                Assert.Equal(0, list.SelectedIndex);
                Assert.True(entry.IsEnabled);

                // So does a list choice: the MIDI number.
                PickMidiNumber(entry, 5);
                Assert.Equal(5, first.MidiChannel);

                // Opening another channel's entry leaves the first as changed.
                list.SelectedIndex = 1;
                Call(view, "ChannelListBox_MouseDoubleClick", list,
                    new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent });
                Assert.Equal(red.ToString(), first.DisplayColor);
                Assert.NotEqual(red.ToString(), second.DisplayColor);

                // The entry's Cancel puts back what the channel held when its entry opened.
                string secondBefore = second.DisplayColor;
                entry.ChooseColor(red);
                Assert.Equal(red.ToString(), second.DisplayColor);
                Call(view, "ChannelEntryCancelButton_Click", entry, new RoutedEventArgs());
                Assert.Equal(secondBefore, second.DisplayColor);
                Assert.NotEqual(before, first.DisplayColor);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>A Sketch on a new composition, shown off screen, its voice drawer open on the
    /// whole composition.</summary>
    private static (Composition Comp, SketchView View, Window Window) ShowSketch(string title)
    {
        var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = title };
        var view = new SketchView();
        var window = new Window
        {
            Content = view,
            Left = -20000, Top = -20000, Width = 1400, Height = 900,
            ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
        };
        window.Show();
        view.SetComposition(comp);
        Pump();
        Call(view, "OpenChannelDrawer", Field<object>(view, "_customForm"), $"{title} (the whole composition)");
        Pump();
        return (comp, view, window);
    }

    /// <summary>
    /// D484 fifteenth amendment (his order 2026-11-30) as named by the sixteenth: the voice
    /// entry's two buttons stand under the channel list, their right edge under the list's.
    /// A staff just made with a clef button: Set Values and Cancel, at once. A staff opened by
    /// a double-click on its row: Keep Edits and Cancel, as soon as a value of its entry
    /// differs from what it was opened with. Set Values / Keep Edits keeps the values and
    /// closes the entry; Cancel puts the staff back as it was and closes the entry.
    /// </summary>
    [Fact]
    public void TheVoiceEntry_ClosesWithSetValuesOrKeepEdits_AndCancel()
    {
        RunOnStaThread(() =>
        {
            var (comp, view, window) = ShowSketch("Opus 2");
            try
            {
                var list = (ListBox)view.FindName("ChannelListBox");
                var entry = (SurfaceChannelInitializationControl)view.FindName("ChannelInitPanel");
                var row = (FrameworkElement)view.FindName("ChannelEditDecisionRow");
                var keep = (Button)view.FindName("ChannelEntryKeepButton");
                var cancel = (Button)view.FindName("ChannelEntryCancelButton");
                var name = (TextBox)entry.FindName("ChannelNameTextBox");
                Assert.Equal("Cancel", cancel.Content);
                Assert.Equal(Visibility.Collapsed, row.Visibility);

                // A staff made with a clef button: Set Values and Cancel, shown at once.
                Call(view, "AddChannelAtTarget", ClefType.TrebleG);
                Assert.True(entry.IsEnabled);
                Assert.Equal("Set Values", keep.Content);
                Assert.Equal(Visibility.Visible, row.Visibility);
                PickMidiNumber(entry, 4);
                Call(view, "ChannelEntryKeepButton_Click", keep, new RoutedEventArgs());
                Assert.False(entry.IsEnabled);
                Assert.Equal(Visibility.Collapsed, row.Visibility);
                var voice = comp.ChannelResources.Find(Assert.Single(comp.SketchForm.ChannelInstantiations))!;
                Assert.Equal(4, voice.MidiChannel);

                // Double-clicked: the row's space is kept, the buttons not yet shown.
                void DoubleClickFirst()
                {
                    list.SelectedIndex = 0;
                    Call(view, "ChannelListBox_MouseDoubleClick", list,
                        new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent });
                    Pump();
                }
                DoubleClickFirst();
                Assert.True(entry.IsEnabled);
                Assert.Equal("Keep Edits", keep.Content);
                Assert.Equal(Visibility.Hidden, row.Visibility);
                Assert.False(entry.HasChangedSinceOpened);

                // The first change shows them, right edge under the list's right edge.
                PickMidiNumber(entry, 7);
                Assert.Equal(7, voice.MidiChannel);
                Assert.Equal(Visibility.Visible, row.Visibility);
                Pump();
                var content = (FrameworkElement)view.FindName("ChannelContent");
                var frame = (Border)view.FindName("ChannelListFrame");
                var buttons = (FrameworkElement)cancel.Parent;
                double Right(FrameworkElement e) => e.TransformToAncestor(content).Transform(new Point(e.ActualWidth, 0)).X;
                double Top(FrameworkElement e) => e.TransformToAncestor(content).Transform(new Point(0, 0)).Y;
                Assert.InRange(Right(buttons), Right(frame) - 0.5, Right(frame) + 0.5);
                Assert.True(Top(keep) > Top(frame) + frame.ActualHeight - 0.5, "The buttons stand under the list.");
                Assert.True(Right(keep) <= Right(cancel) - cancel.ActualWidth + 0.5, "Keep Edits stands left of Cancel.");

                // Cancel: the staff back as it was, the entry at rest, the buttons gone.
                Call(view, "ChannelEntryCancelButton_Click", cancel, new RoutedEventArgs());
                Assert.Equal(4, voice.MidiChannel);
                Assert.False(entry.IsEnabled);
                Assert.Equal(Visibility.Collapsed, row.Visibility);

                // A keystroke in the name box is a change; set back, the buttons stay.
                DoubleClickFirst();
                name.Text = voice.Name + "x";
                Assert.Equal(Visibility.Visible, row.Visibility);
                name.Text = voice.Name;
                Assert.False(entry.HasChangedSinceOpened);
                Assert.Equal(Visibility.Visible, row.Visibility);

                // Keep Edits: a name typed and not yet written is kept; the entry rests.
                name.Text = "Cantus";
                Call(view, "ChannelEntryKeepButton_Click", keep, new RoutedEventArgs());
                Assert.Equal("Cantus", voice.Name);
                Assert.False(entry.IsEnabled);
                Assert.Equal(Visibility.Collapsed, row.Visibility);

                // A drawer re-aimed while the buttons show: the entry rests, the buttons go.
                DoubleClickFirst();
                PickMidiNumber(entry, 10);
                Assert.Equal(Visibility.Visible, row.Visibility);
                Call(view, "OpenChannelDrawer", Field<object>(view, "_customForm"), "Opus 2 (the whole composition)");
                Assert.False(entry.IsEnabled);
                Assert.Equal(Visibility.Collapsed, row.Visibility);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D484 sixteenth amendment (his words 2026-11-30: "As each staff is added, the channel
    /// number should be incremented"): a pitched staff takes the lowest MIDI channel no staff
    /// of the piece uses, passing over 10 (General MIDI's drums); a percussion staff takes 10.
    /// </summary>
    [Fact]
    public void EachNewStaff_TakesTheNextMidiChannel()
    {
        Assert.Equal(1, SketchView.NextMidiChannel(Array.Empty<int>(), ClefType.TrebleG));
        Assert.Equal(3, SketchView.NextMidiChannel(new[] { 1, 2 }, ClefType.BassF));
        Assert.Equal(2, SketchView.NextMidiChannel(new[] { 1, 3 }, ClefType.AltoC));
        Assert.Equal(11, SketchView.NextMidiChannel(Enumerable.Range(1, 9), ClefType.TrebleG));
        Assert.Equal(10, SketchView.NextMidiChannel(new[] { 1 }, ClefType.Percussion));
        Assert.Equal(10, SketchView.NextMidiChannel(Array.Empty<int>(), ClefType.PercussionWithDrumMap));
        // D281 fourth and seventh amendments: the numbers run on to 48, three ports of 16,
        // and 26 and 42, the percussion channels of the second and third ports, are passed
        // over as 10 is.
        Assert.Equal(17, SketchView.NextMidiChannel(Enumerable.Range(1, 16), ClefType.TrebleG));
        Assert.Equal(27, SketchView.NextMidiChannel(Enumerable.Range(1, 25), ClefType.TrebleG));
        Assert.Equal(43, SketchView.NextMidiChannel(Enumerable.Range(1, 41), ClefType.BassF));
        Assert.Equal(26, SketchView.NextMidiChannel(new[] { 10 }, ClefType.Percussion));
        Assert.Equal(1, SketchView.NextMidiChannel(Enumerable.Range(1, 48), ClefType.TrebleG));
        Assert.Equal(10, SketchView.NextMidiChannel(new[] { 10, 26, 42 }, ClefType.Percussion));

        RunOnStaThread(() =>
        {
            var (comp, view, window) = ShowSketch("Opus 3");
            try
            {
                foreach (var clef in new[] { ClefType.TrebleG, ClefType.AltoC, ClefType.Percussion, ClefType.BassF })
                {
                    Call(view, "AddChannelAtTarget", clef);
                    Call(view, "ChannelEntryKeepButton_Click", view, new RoutedEventArgs());
                }
                var channels = comp.SketchForm.ChannelInstantiations
                    .Select(id => comp.ChannelResources.Find(id)!.MidiChannel).ToList();
                Assert.Equal(new[] { 1, 2, 10, 3 }, channels);
                // The entry opened on a new staff shows its channel.
                Call(view, "AddChannelAtTarget", ClefType.TrebleG);
                var entry = (SurfaceChannelInitializationControl)view.FindName("ChannelInitPanel");
                Assert.Equal("4", ((DropList)entry.FindName("MidiChannelComboBox")).PickedEntry);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D558 (his words 2026-11-30: the OK and Cancel lane "applies to the sketch window as a
    /// whole"): Cancel, asking first, puts the whole sketch back as it stood when the piece was
    /// opened or at the last OK, as one sketch edit Ctrl+Z takes back; with nothing changed it
    /// asks nothing. OK makes the sketch as it stands the new point, keeping an open voice
    /// entry as Set Values would.
    /// </summary>
    [Fact]
    public void TheSketchsOkAndCancel_ActOnTheWholeSketch()
    {
        RunOnStaThread(() =>
        {
            var (comp, view, window) = ShowSketch("Opus 4");
            try
            {
                var entry = (SurfaceChannelInitializationControl)view.FindName("ChannelInitPanel");
                var asked = new List<string>();
                bool answer = true;
                view.SketchCancelAskOverride = text => { asked.Add(text); return answer; };
                void Press(string handler) { Call(view, handler, view, new RoutedEventArgs()); Pump(); }

                // Nothing changed: nothing asked.
                Press("SketchCancelButton_Click");
                Assert.Empty(asked);

                // Two sections and a staff, then Cancel: back to the opening, one question.
                Press("AddSectionButton_Click");
                Press("AddSectionButton_Click");
                Call(view, "AddChannelAtTarget", ClefType.TrebleG);
                Press("ChannelEntryKeepButton_Click");
                Assert.Equal(2, comp.SketchForm.Members.Count);
                Assert.Single(comp.SketchForm.ChannelInstantiations);

                answer = false;
                Press("SketchCancelButton_Click");
                Assert.Single(asked);
                Assert.Contains("when the piece was opened", asked[0]);
                Assert.Equal(2, comp.SketchForm.Members.Count);   // "Keep it": nothing changes

                answer = true;
                Press("SketchCancelButton_Click");
                Assert.Equal(2, asked.Count);
                Assert.Empty(comp.SketchForm.Members);
                Assert.Empty(comp.SketchForm.ChannelInstantiations);

                // Ctrl+Z brings it all back.
                Call(view, "UndoSketchEdit");
                Pump();
                Assert.Equal(2, comp.SketchForm.Members.Count);
                Assert.Single(comp.SketchForm.ChannelInstantiations);

                // OK with a voice entry open: the entry is kept and closed, and the point moves.
                // (A restore leaves the drawer unaimed, as Ctrl+Z always has: aim it again.)
                Call(view, "OpenChannelDrawer", Field<object>(view, "_customForm"), "Opus 4 (the whole composition)");
                Pump();
                Call(view, "AddChannelAtTarget", ClefType.BassF);
                Assert.True(entry.IsEnabled);
                Press("SketchOkButton_Click");
                Assert.False(entry.IsEnabled);
                Assert.Equal(2, comp.SketchForm.ChannelInstantiations.Count);
                Press("SketchCancelButton_Click");
                Assert.Equal(2, asked.Count);                       // nothing changed since OK

                // A third section, Cancel: back to the OK, two sections and two staves.
                Press("AddSectionButton_Click");
                Assert.Equal(3, comp.SketchForm.Members.Count);
                Press("SketchCancelButton_Click");
                Assert.Equal(3, asked.Count);
                Assert.Contains("at the last OK", asked[2]);
                Assert.Equal(2, comp.SketchForm.Members.Count);
                Assert.Equal(2, comp.SketchForm.ChannelInstantiations.Count);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D558: "Reset" is renamed "Clear", and it asks first: Save &amp; Clear (a save that does
    /// not go through stops it), Clear, or Cancel. An empty timeline: nothing, asking nothing.
    /// </summary>
    [Fact]
    public void Clear_AsksFirst_AndSaveAndClearNeedsTheSave()
    {
        RunOnStaThread(() =>
        {
            var (comp, view, window) = ShowSketch("Opus 5");
            try
            {
                var clear = (Button)view.FindName("ClearSketchButton");
                Assert.Equal("Clear", clear.Content);
                Assert.Null(view.FindName("ResetTimelineButton"));

                int asks = 0, saves = 0;
                var choice = Zylafaun.Views.Dialogs.SaveClearChoice.Cancel;
                bool saveGoesThrough = false;
                view.ClearAskOverride = () => { asks++; return choice; };
                view.SaveComposition = () => { saves++; return saveGoesThrough; };
                void Press(string handler) { Call(view, handler, view, new RoutedEventArgs()); Pump(); }

                Press("ClearSketchButton_Click");
                Assert.Equal(0, asks);                              // empty: nothing asked

                Press("AddSectionButton_Click");
                Press("AddSectionButton_Click");
                Press("ClearSketchButton_Click");
                Assert.Equal(1, asks);
                Assert.Equal(2, comp.SketchForm.Members.Count);     // Cancel

                choice = Zylafaun.Views.Dialogs.SaveClearChoice.SaveAndClear;
                Press("ClearSketchButton_Click");
                Assert.Equal(1, saves);
                Assert.Equal(2, comp.SketchForm.Members.Count);     // the save did not go through

                saveGoesThrough = true;
                Press("ClearSketchButton_Click");
                Assert.Equal(2, saves);
                Assert.Empty(comp.SketchForm.Members);

                Call(view, "UndoSketchEdit");
                Pump();
                Assert.Equal(2, comp.SketchForm.Members.Count);     // Ctrl+Z brings it back

                choice = Zylafaun.Views.Dialogs.SaveClearChoice.ClearWithoutSave;
                Press("ClearSketchButton_Click");
                Assert.Equal(2, saves);
                Assert.Empty(comp.SketchForm.Members);
            }
            finally { window.Close(); }
        });
    }
}

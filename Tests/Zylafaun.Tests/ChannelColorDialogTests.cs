using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Colors;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D522 (his order 2026-11-17): the color window — a palette holding a patch for each channel
/// (since the second amendment, 2026-11-22, every channel, its color chosen or not; under
/// Note Lanes the notes scattered at random with no borders), the channel being colored in a bordered patch (an empty
/// outline until a color is picked when it was never chosen); a disk with hue round it and
/// saturation along the radius, white at the center; a brightness band round it, white at
/// the top to black at the bottom on both sides. D484 tenth amendment: the Delete key takes
/// the highlighted staff out of the channel list as the − button does.
/// </summary>
public class ChannelColorDialogTests
{
    // ── The arithmetic ───────────────────────────────────────────────────────

    [Fact]
    public void TheDisk_PutsThePrimariesAThirdOfATurnApart_RedAtTheTop_WhiteAtTheCenter()
    {
        Assert.Equal(new RgbColor(255, 0, 0), ColorWheel.Compose(ColorWheel.HueAt(0), 1, 1));
        Assert.Equal(new RgbColor(0, 255, 0), ColorWheel.Compose(ColorWheel.HueAt(120), 1, 1));
        Assert.Equal(new RgbColor(0, 0, 255), ColorWheel.Compose(ColorWheel.HueAt(240), 1, 1));
        Assert.Equal(new RgbColor(255, 255, 255), ColorWheel.Compose(ColorWheel.HueAt(77), 0, 1));

        // Clockwise from the top, screen y growing downward: right is 90, bottom 180.
        Assert.Equal(0, ColorWheel.AngleOf(0, -10), 6);
        Assert.Equal(90, ColorWheel.AngleOf(10, 0), 6);
        Assert.Equal(180, ColorWheel.AngleOf(0, 10), 6);
        Assert.Equal(270, ColorWheel.AngleOf(-10, 0), 6);
    }

    [Fact]
    public void TheBand_IsWhiteAtTheTop_BlackAtTheBottom_TheSameOnBothSides_WithNoSeam()
    {
        Assert.Equal(1.0, ColorWheel.BrightnessAt(0), 9);
        Assert.Equal(0.0, ColorWheel.BrightnessAt(180), 9);
        Assert.Equal(0.5, ColorWheel.BrightnessAt(90), 9);
        Assert.Equal(0.5, ColorWheel.BrightnessAt(270), 9);
        for (double a = 0; a <= 180; a += 7.5)
            Assert.Equal(ColorWheel.BrightnessAt(a), ColorWheel.BrightnessAt(360 - a), 9);
        Assert.Equal(ColorWheel.BrightnessAt(359.999), ColorWheel.BrightnessAt(0.001), 6);

        // The line for a brightness stands on the right-hand side.
        foreach (double v in new[] { 0.0, 0.2, 0.5, 0.9, 1.0 })
            Assert.Equal(v, ColorWheel.BrightnessAt(ColorWheel.BandAngleFor(v)), 9);
        Assert.InRange(ColorWheel.BandAngleFor(0.3), 0, 180);
    }

    [Fact]
    public void AColor_SplitsAndJoinsAgain_AndTheNumberTakesTheReadableShade()
    {
        foreach (var c in new[] { new RgbColor(0x1D, 0xDD, 0xE0), new RgbColor(200, 30, 90), new RgbColor(12, 12, 12), new RgbColor(255, 255, 0) })
        {
            var (h, s, v) = ColorWheel.Decompose(c);
            var back = ColorWheel.Compose(h, s, v);
            Assert.InRange(Math.Abs(back.R - c.R), 0, 1);
            Assert.InRange(Math.Abs(back.G - c.G), 0, 1);
            Assert.InRange(Math.Abs(back.B - c.B), 0, 1);
        }
        Assert.Equal(new RgbColor(0, 0, 0), ColorWheel.TextOn(new RgbColor(255, 255, 0)));
        Assert.Equal(new RgbColor(255, 255, 255), ColorWheel.TextOn(new RgbColor(0, 0, 160)));
    }

    // ── The palette ──────────────────────────────────────────────────────────

    private static readonly Color Yellow = Color.FromRgb(255, 255, 0);
    private static readonly Color Magenta = Color.FromRgb(255, 0, 255);
    private static readonly Color Teal = Color.FromRgb(0x1D, 0xDD, 0xE0);

    [Fact]
    public void ThePalette_HoldsEveryChannel_ChosenOrInItsAutomaticColor_AndTheOneBeingColored()
    {
        // No channels: one patch for the color being set.
        var lone = ChannelColorDialog.PatchesToShow(Teal, null);
        Assert.True(Assert.Single(lone).IsBeingColored);

        // Voice 1 chosen, voice 2 not (its automatic color), voice 3 being colored: all three
        // stand (D522 second amendment), in the composition's order.
        var channels = new List<ChannelColorPatch>
        {
            new(1, "Voice 1", Yellow, Chosen: true, IsBeingColored: false),
            new(2, "Voice 2", Magenta, Chosen: false, IsBeingColored: false),
            new(3, "Voice 3", Teal, Chosen: false, IsBeingColored: true),
        };
        var shown = ChannelColorDialog.PatchesToShow(Teal, channels);
        Assert.Equal(new[] { 1, 2, 3 }, shown.Select(p => p.Number));
        Assert.Equal(Magenta, shown[1].Color);
    }

    // ── The window ───────────────────────────────────────────────────────────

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

    [Fact]
    public void TheWindow_OutlinesANeverChosenChannel_UntilAColorIsPicked_AndAnswersTheDiskAndBand()
    {
        RunOnStaThread(() =>
        {
            var channels = new List<ChannelColorPatch>
            {
                new(1, "Voice 1", Yellow, true, false),
                new(2, "Voice 2", Magenta, false, false),
                new(3, "Voice 3", Teal, false, true),
            };
            var dialog = new ChannelColorDialog(Teal, channels)
            {
                Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                ScatterSeed = 7,
            };
            dialog.Show();
            try
            {
                Pump();
                // Every channel has its square in Contrast, Voice 2 in its automatic color too.
                Assert.Equal(new[] { 1, 2, 3 }, dialog.ShownPatches.Select(p => p.Number));
                Assert.Equal(3, ((WrapPanel)dialog.FindName("PatchPanel")).Children.Count);
                Assert.False(dialog.BeingColoredPatchFilled);
                // Untouched, the window holds the channel's own color.
                Assert.Equal(Teal, dialog.SelectedColor);

                // Green at the rim, full brightness at the top of the band.
                dialog.PickOnDisk(120, 1.0);
                Assert.True(dialog.BeingColoredPatchFilled);
                dialog.PickOnBand(0);
                Assert.Equal(Color.FromRgb(0, 255, 0), dialog.SelectedColor);

                // The band's bottom is black, whichever side the line came round.
                dialog.PickOnBand(180);
                Assert.Equal(Color.FromRgb(0, 0, 0), dialog.SelectedColor);
                dialog.PickOnBand(270);   // half way down the left side: half brightness
                Assert.Equal(0, dialog.SelectedColor.R);
                Assert.InRange(dialog.SelectedColor.G, 127, 128);
                Assert.Equal(0, dialog.SelectedColor.B);

                // Another channel's patch: start from its color.
                dialog.TakePatchColor(channels[0]);
                Assert.Equal(Yellow, dialog.SelectedColor);

                // Contrast (the start): the color held fills the palette behind the squares.
                var toggle = (Button)dialog.FindName("BackgroundToggle");
                var area = (Border)dialog.FindName("PaletteArea");
                var lanes = (Canvas)dialog.FindName("LaneBackground");
                var squares = (WrapPanel)dialog.FindName("PatchPanel");
                Assert.False(dialog.ShowsNoteLanes);
                Assert.Equal(ChannelColorDialog.ContrastLabel, toggle.Content);
                Assert.Equal(SplitBorderToggleState.Initial, SplitBorderToggle.GetState(toggle));
                Assert.Equal(Yellow, ((SolidColorBrush)area.Background).Color);
                Assert.Equal(Visibility.Visible, squares.Visibility);
                Assert.Equal(Visibility.Collapsed, lanes.Visibility);

                // Note Lanes: the lanes, no squares, the colors as notes.
                toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump();
                Assert.True(dialog.ShowsNoteLanes);
                Assert.True(ChannelColorDialog.LastShowsNoteLanes);
                Assert.Equal(ChannelColorDialog.NoteLanesLabel, toggle.Content);
                Assert.Equal(SplitBorderToggleState.Alternate, SplitBorderToggle.GetState(toggle));
                Assert.Equal(Visibility.Collapsed, squares.Visibility);
                Assert.Equal(Visibility.Visible, lanes.Visibility);

                // The palette's inside is 24 rows of a third of 14 pixels; the notes take the
                // palette's order in turn, Voice 1, 2, then 3 (being colored, the color held).
                Assert.Equal(112, dialog.PaletteInside.Height, 6);
                Assert.Equal(24, PaletteNoteScatter.RowsIn(dialog.PaletteInside.Height, ChannelColorDialog.NoteLaneRowHeight));
                var notes = dialog.DrawnNotes;
                Assert.Equal(PaletteNoteScatter.NoteCount, notes.Count);
                Assert.Equal(new[] { 1, 2, 3, 1 }, notes.Take(4).Select(n => n.Channel.Number));
                Assert.Equal(dialog.PaletteInside.Width / 12, notes[0].Place.Width, 6);

                // No note has a border (D522 second amendment), the one being colored included.
                var drawn = lanes.Children.OfType<System.Windows.Shapes.Rectangle>()
                    .Where(r => r.ToolTip != null).ToList();
                Assert.Equal(notes.Count, drawn.Count);
                Assert.All(drawn, r => Assert.Null(r.Stroke));
                Assert.All(drawn, r => Assert.NotNull(r.Fill));

                // A pick on the disk redraws the notes in the same places and keeps Note Lanes.
                var placesBefore = notes.Select(n => n.Place).ToList();
                dialog.PickOnDisk(240, 1.0);
                dialog.PickOnBand(0);
                Assert.Equal(Color.FromRgb(0, 0, 255), dialog.SelectedColor);
                Assert.True(dialog.ShowsNoteLanes);
                Assert.Equal(placesBefore, dialog.DrawnNotes.Select(n => n.Place));

                // Kept for the next window while the program runs.
                var second = new ChannelColorDialog(Teal, channels);
                Assert.True(second.ShowsNoteLanes);
                second.Close();

                // Back to Contrast.
                toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.False(dialog.ShowsNoteLanes);
                Assert.Equal(Color.FromRgb(0, 0, 255), ((SolidColorBrush)area.Background).Color);
                Assert.Equal(Visibility.Visible, squares.Visibility);
            }
            finally
            {
                ChannelColorDialog.LastShowsNoteLanes = false;
                dialog.Close();
            }
        });
    }

    // ── The scattered notes (D522 second amendment) ──────────────────────────

    [Fact]
    public void TheScatter_NotesATwelfthWide_InsideThePalette_NeverOverlappingInOneRow()
    {
        const double width = 358, row = 14.0 / 3.0;
        foreach (int seed in new[] { 1, 2, 3, 42, 2026 })
        {
            var notes = PaletteNoteScatter.Layout(width, 112, row, seed);
            Assert.Equal(PaletteNoteScatter.NoteCount, notes.Count);
            for (int i = 0; i < notes.Count; i++)
            {
                Assert.Equal(i, notes[i].Index);
                Assert.Equal(width / 12, notes[i].Width, 9);
                Assert.InRange(notes[i].Left, 0, width - notes[i].Width + 1e-9);
                Assert.InRange(notes[i].RowFromBottom, 0, 23);
            }
            foreach (var lane in notes.GroupBy(n => n.RowFromBottom))
            {
                var inRow = lane.OrderBy(n => n.Left).ToList();
                for (int k = 1; k < inRow.Count; k++)
                    Assert.True(inRow[k].Left >= inRow[k - 1].Left + inRow[k - 1].Width - 1e-9);
            }
            // Scattered, not a figure: more than a few rows are used.
            Assert.True(notes.Select(n => n.RowFromBottom).Distinct().Count() > 8);
        }
    }

    [Fact]
    public void TheScatter_SameSeedSamePlaces_AnotherSeedOtherPlaces_AndAFullRowLeavesNotesOut()
    {
        const double row = 14.0 / 3.0;
        Assert.Equal(PaletteNoteScatter.Layout(358, 112, row, 5), PaletteNoteScatter.Layout(358, 112, row, 5));
        Assert.NotEqual(PaletteNoteScatter.Layout(358, 112, row, 5), PaletteNoteScatter.Layout(358, 112, row, 6));

        // One row holds at most twelve notes side by side: the rest find no room.
        var one = PaletteNoteScatter.Layout(360, 1, 1, 9);
        Assert.InRange(one.Count, 1, 12);
        Assert.All(one, n => Assert.Equal(0, n.RowFromBottom));

        // A part row is not a row; nothing to draw in.
        Assert.Equal(1, PaletteNoteScatter.RowsIn(1.9, 1));
        Assert.Empty(PaletteNoteScatter.Layout(360, 0.5, 1, 9));
        Assert.Empty(PaletteNoteScatter.Layout(0, 112, 1, 9));
    }

    // ── The drawer ───────────────────────────────────────────────────────────

    [Fact]
    public void TheDrawer_CountsAColorAsChosen_OnlyWhenPicked_CancelPutsItBack_AndDeleteTakesTheStaffOut()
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
                var list = (ListBox)view.FindName("ChannelListBox");
                var entry = (SurfaceChannelInitializationControl)view.FindName("ChannelInitPanel");

                Call(view, "AddChannelAtTarget", ClefType.TrebleG);
                Call(view, "AddChannelAtTarget", ClefType.BassF);
                var ids = comp.SketchForm.ChannelInstantiations;
                var first = comp.ChannelResources.Find(ids[0])!;
                var second = comp.ChannelResources.Find(ids[1])!;

                // A new channel's automatic color is not a chosen one.
                Assert.False(first.ColorChosen);
                Assert.False(second.ColorChosen);

                // The palette the window is given: every channel, the open one marked.
                var palette = entry.PaletteSource!.Invoke();
                Assert.Equal(new[] { first.Id, second.Id }, palette.Select(p => p.Number));
                Assert.Equal(new[] { false, true }, palette.Select(p => p.IsBeingColored));

                // A color picked: chosen, at once.
                entry.ChooseColor(Magenta);
                Assert.True(second.ColorChosen);
                Assert.Equal(Magenta.ToString(), second.DisplayColor);

                // Cancel puts back what the channel held when its entry opened: not chosen.
                Call(entry, "Cancel_Click", entry, new RoutedEventArgs());
                Assert.False(second.ColorChosen);

                // Saved and read back.
                second.ColorChosen = true;
                var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));
                Assert.True(restored.ChannelResources.Find(second.Id)!.ColorChosen);
                Assert.False(restored.ChannelResources.Find(first.Id)!.ColorChosen);

                // Delete (D484 tenth amendment): the highlighted staff goes, the next row
                // is highlighted; nothing highlighted, nothing goes.
                list.SelectedIndex = 0;
                Assert.True((bool)Call(view, "RemoveSelectedChannel")!);
                Assert.Equal(new[] { second.Id }, comp.SketchForm.ChannelInstantiations);
                Assert.Equal(0, list.SelectedIndex);
                list.SelectedIndex = -1;
                Assert.False((bool)Call(view, "RemoveSelectedChannel")!);
                Assert.Single(comp.SketchForm.ChannelInstantiations);
            }
            finally { window.Close(); }
        });
    }
}

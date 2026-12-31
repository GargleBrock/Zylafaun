using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His two orders of 2026-12-31 for the velocity lane: a solo hides the other voices'
    /// marks (D183 second amendment), and a box selects the points on show, which then move
    /// together (D379 second amendment). Three voices of four quarter notes each, a bar of
    /// 4/4, voice 1 at velocity 100, voice 2 at 80, voice 3 at 40; 100 units to a quarter.
    /// </summary>
    public class VelocityLaneGroupSelectTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private static readonly int[] Velocities = { 0, 100, 80, 40 };

        [Fact]
        public void A_solo_draws_the_soloed_voices_alone_and_its_end_brings_the_others_back()
        {
            InAWindow((bar, c) =>
            {
                Assert.Equal(new[] { 1, 2, 3 }, VoicesWithDiamonds(bar));
                PressCircle(bar, 2);
                Assert.Equal(new[] { 2 }, VoicesWithDiamonds(bar));
                PressCircle(bar, 3);
                Assert.Equal(new[] { 2, 3 }, VoicesWithDiamonds(bar));
                PressCircle(bar, 2);
                Assert.Equal(new[] { 3 }, VoicesWithDiamonds(bar));
                PressCircle(bar, 3);
                Assert.Equal(new[] { 1, 2, 3 }, VoicesWithDiamonds(bar));
            });
        }

        [Fact]
        public void A_hidden_voice_cannot_be_pressed()
        {
            InAWindow((bar, c) =>
            {
                PressCircle(bar, 2);
                Drag(bar, At(bar, 1, 0), At(bar, 1, 0, up: 10));
                Assert.Equal(new[] { 100, 100, 100, 100 }, Now(c, 1));
            });
        }

        [Fact]
        public void A_box_takes_the_points_inside_it_and_a_drag_of_one_moves_them_all()
        {
            InAWindow((bar, c) =>
            {
                // Round the second and third notes of voices 1 and 2.
                Drag(bar, new Point(60, At(bar, 1, 1).Y - 6), new Point(240, At(bar, 2, 1).Y + 6));
                Assert.Equal(4, Selected(bar));

                Drag(bar, At(bar, 2, 1), At(bar, 2, 1, up: 20));
                Assert.Equal(new[] { 100, 120, 120, 100 }, Now(c, 1));
                Assert.Equal(new[] { 80, 100, 100, 80 }, Now(c, 2));
                Assert.Equal(new[] { 40, 40, 40, 40 }, Now(c, 3));
                Assert.Equal(4, Selected(bar));
                Assert.True(Note(c, 1, 1).AlteredByUser);
                Assert.False(Note(c, 1, 0).AlteredByUser);

                // One undo step for the whole group.
                UndoRedoManager.Instance.Undo();
                Assert.Equal(new[] { 100, 100, 100, 100 }, Now(c, 1));
                Assert.Equal(new[] { 80, 80, 80, 80 }, Now(c, 2));
                Assert.False(Note(c, 1, 1).AlteredByUser);
                UndoRedoManager.Instance.Redo();
                Assert.Equal(new[] { 80, 100, 100, 80 }, Now(c, 2));
            });
        }

        [Fact]
        public void The_group_stops_together_when_its_first_point_reaches_an_edge()
        {
            InAWindow((bar, c) =>
            {
                Drag(bar, new Point(60, -5), new Point(140, bar.PlotCanvas.ActualHeight + 5));   // the second notes
                Assert.Equal(3, Selected(bar));
                Drag(bar, At(bar, 3, 1), At(bar, 3, 1, up: 80));
                Assert.Equal(new[] { 127, 107, 67 }, new[] { Now(c, 1)[1], Now(c, 2)[1], Now(c, 3)[1] });
                Drag(bar, At(bar, 1, 1), At(bar, 1, 1, up: -120));
                Assert.Equal(new[] { 60, 40, 0 }, new[] { Now(c, 1)[1], Now(c, 2)[1], Now(c, 3)[1] });
            });
        }

        [Fact]
        public void While_a_solo_runs_the_box_takes_the_soloed_voices_only()
        {
            InAWindow((bar, c) =>
            {
                PressCircle(bar, 1);
                PressCircle(bar, 3);
                Drag(bar, new Point(-5, -5), new Point(390, bar.PlotCanvas.ActualHeight + 5));
                Assert.Equal(8, Selected(bar));
                Drag(bar, At(bar, 3, 0), At(bar, 3, 0, up: 10));
                Assert.Equal(new[] { 110, 110, 110, 110 }, Now(c, 1));
                Assert.Equal(new[] { 80, 80, 80, 80 }, Now(c, 2));
                Assert.Equal(new[] { 50, 50, 50, 50 }, Now(c, 3));
            });
        }

        [Fact]
        public void A_point_a_solo_hides_leaves_the_selection()
        {
            InAWindow((bar, c) =>
            {
                Drag(bar, new Point(-5, -5), new Point(390, bar.PlotCanvas.ActualHeight + 5));
                Assert.Equal(12, Selected(bar));
                PressCircle(bar, 1);
                PressCircle(bar, 1);
                Assert.Equal(4, Selected(bar));
                Drag(bar, At(bar, 1, 0), At(bar, 1, 0, up: 10));
                Assert.Equal(new[] { 110, 110, 110, 110 }, Now(c, 1));
                Assert.Equal(new[] { 80, 80, 80, 80 }, Now(c, 2));
            });
        }

        [Fact]
        public void Shift_adds_a_box_and_Ctrl_Shift_one_point_and_a_bare_click_clears()
        {
            InAWindow((bar, c) =>
            {
                double top = At(bar, 1, 0).Y - 6, under = At(bar, 1, 0).Y + 4;
                Drag(bar, new Point(-5, top), new Point(20, under));
                Assert.Equal(1, Selected(bar));
                Drag(bar, new Point(80, top), new Point(120, under), ModifierKeys.Shift);
                Assert.Equal(2, Selected(bar));
                bar.Press(At(bar, 3, 2), ModifierKeys.Control | ModifierKeys.Shift);
                bar.Release();
                Assert.Equal(3, Selected(bar));
                bar.Press(At(bar, 3, 2), ModifierKeys.Control | ModifierKeys.Shift);
                bar.Release();
                Assert.Equal(2, Selected(bar));

                // A press on a point outside the group takes that one alone.
                Drag(bar, At(bar, 2, 3), At(bar, 2, 3, up: 10));
                Assert.Equal(1, Selected(bar));
                Assert.Equal(new[] { 100, 100, 100, 100 }, Now(c, 1));
                Assert.Equal(new[] { 80, 80, 80, 90 }, Now(c, 2));

                Drag(bar, new Point(50, 5), new Point(50, 5));
                Assert.Equal(0, Selected(bar));
            });
        }

        [Fact]
        public void A_bare_Shift_click_on_the_dark_area_still_opens_the_level_slider()
        {
            InAWindow((bar, c) =>
            {
                var between = new Point(50, At(bar, 3, 0).Y);
                bar.Press(between, ModifierKeys.Shift);
                Assert.Empty(bar.VolumeSliderRow.Children);
                bar.Release();
                Assert.Single(bar.VolumeSliderRow.Children);
                bar.ChannelVolumePopup.IsOpen = false;
            });
        }

        [Fact]
        public void In_A_the_box_takes_the_aftertouch_circles_too_and_Delete_removes_them()
        {
            InAWindow((bar, c) =>
            {
                var note = Note(c, 2, 1);
                note.InsertAftertouchAnchor(Q / 4, 90);
                note.InsertAftertouchAnchor(Q / 2, 60);
                PressCircle(bar, 2);
                Press(bar.VelocityModeToggle);

                Drag(bar, new Point(60, -5), new Point(160, bar.PlotCanvas.ActualHeight + 5));
                Assert.Equal(3, Selected(bar));
                Drag(bar, At(bar, 2, 1), At(bar, 2, 1, up: -20));
                Assert.Equal(new[] { 80, 60, 80, 80 }, Now(c, 2));
                Assert.Equal(new[] { 70, 40 }, note.AftertouchAnchors.Select(a => a.Value));
                Assert.Equal(new[] { Q / 4, Q / 2 }, note.AftertouchAnchors.Select(a => a.OffsetChronons));

                bar.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(bar)!, 0, Key.Delete) { RoutedEvent = Keyboard.KeyDownEvent });
                Assert.Empty(note.AftertouchAnchors);
                Assert.Equal(1, Selected(bar));
                UndoRedoManager.Instance.Undo();
                Assert.Equal(new[] { 70, 40 }, note.AftertouchAnchors.Select(a => a.Value));
                UndoRedoManager.Instance.Undo();
                Assert.Equal(new[] { 90, 60 }, note.AftertouchAnchors.Select(a => a.Value));
                Assert.Equal(new[] { 80, 80, 80, 80 }, Now(c, 2));
            });
        }

        [Fact]
        public void On_the_map_no_point_is_drawn_and_none_can_be_pressed_or_boxed()
        {
            InAWindow((bar, c) =>
            {
                bar.OverviewMode = true;
                Drag(bar, At(bar, 1, 1), At(bar, 1, 1, up: -40));
                Assert.Equal(new[] { 100, 100, 100, 100 }, Now(c, 1));
                Drag(bar, new Point(-5, -5), new Point(390, bar.PlotCanvas.ActualHeight + 5));
                Assert.Equal(0, Selected(bar));
            });
        }

        [Fact]
        public void The_mouses_own_events_begin_and_end_a_gesture_on_the_plot()
        {
            InAWindow((bar, c) =>
            {
                bool Busy() => (bool)Field(bar, "_isBoxSelecting") || (bool)Field(bar, "_isDragging");
                var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent };
                bar.PlotCanvas.RaiseEvent(down);
                Assert.True(Busy());
                Assert.True(down.Handled);
                bar.PlotCanvas.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Mouse.MouseUpEvent });
                Assert.False(Busy());
                Assert.False(bar.PlotCanvas.IsMouseCaptured);
            });
        }

        // ── the lane as the tests read it ──

        private static ZyNote Note(Composition c, int voice, int index) =>
            c.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>().Where(n => n.Channel == voice)
                .OrderBy(n => n.AbsoluteStartTime).ElementAt(index);

        private static int[] Now(Composition c, int voice) => Enumerable.Range(0, 4).Select(i => Note(c, voice, i).EffectiveVelocity).ToArray();

        /// <summary>Where a note's diamond stands on the plot, or stands <paramref name="up"/> velocities higher.</summary>
        private static Point At(VelocityAftertouchLane bar, int voice, int index, int up = 0)
        {
            int velocity = Note(bar.Composition!, voice, index).EffectiveVelocity + up;
            return new Point(index * 100.0, (1.0 - velocity / 127.0) * (bar.PlotCanvas.ActualHeight - 1));
        }

        private static void Drag(VelocityAftertouchLane bar, Point from, Point to, ModifierKeys keys = ModifierKeys.None)
        {
            bar.Press(from, keys);
            bar.MoveTo(new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2));
            bar.MoveTo(to);
            bar.Release();
        }

        private static object Field(VelocityAftertouchLane bar, string name) =>
            typeof(VelocityAftertouchLane).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(bar)!;

        private static int Selected(VelocityAftertouchLane bar) => ((System.Collections.IEnumerable)Field(bar, "_selection")).Cast<object>().Count();

        private static int[] VoicesWithDiamonds(VelocityAftertouchLane bar)
        {
            var drawn = bar.PlotCanvas.Children.OfType<Polygon>().Select(p => ((SolidColorBrush)p.Fill).Color).ToHashSet();
            return new[] { 1, 2, 3 }.Where(v => drawn.Contains(NoteChannelColors.FillColor(v))).ToArray();
        }

        private static void PressCircle(VelocityAftertouchLane bar, int channel)
        {
            Press(Descendants<Button>(bar.ChannelButtonsPanel).Single(b => b.Tag is ChannelViewInfo v && v.ChannelIndex == channel));
        }

        private static void Press(ButtonBase button)
        {
            typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(button, null);
            button.UpdateLayout();
        }

        private static System.Collections.Generic.IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T t) yield return t;
                foreach (var d in Descendants<T>(child)) yield return d;
            }
        }

        private static void InAWindow(Action<VelocityAftertouchLane, Composition> body, [System.Runtime.CompilerServices.CallerMemberName] string test = "")
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    typeof(StreamListTests).GetMethod("EnsureApplicationResources", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
                    UndoRedoManager.Instance.Clear();
                    var c = new Composition(surfaceChannelCount: 3, initialMeasureCount: 1);
                    var measures = c.Measures.ToList();
                    for (int voice = 1; voice <= 3; voice++)
                        for (int beat = 0; beat < 4; beat++)
                            NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)beat * Q, 84 - 12 * voice, new MetricLength(1), Velocities[voice], voice);
                    var bar = new VelocityAftertouchLane { IsOpen = true, Composition = c, PixelsPerUnit = 100, VerticalScale = 2, DataContext = new PianoRollViewModel() };
                    var window = new Window
                    {
                        Left = -4000, Top = -4000, Width = 500, Height = 200, ShowInTaskbar = false, ShowActivated = false,
                        WindowStyle = WindowStyle.None, Content = bar, Background = Brushes.Black
                    };
                    window.Show();
                    try
                    {
                        window.UpdateLayout();
                        body(bar, c);
                        SavePicture(bar, test);
                    }
                    finally { window.Close(); }
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        /// <summary>With VELOCITY_GROUP_PICTURE set to a folder, the lane as each test left it.</summary>
        private static void SavePicture(VelocityAftertouchLane bar, string test)
        {
            string? folder = Environment.GetEnvironmentVariable("VELOCITY_GROUP_PICTURE");
            if (string.IsNullOrEmpty(folder)) return;
            // A box being drawn over the first two notes, for the look of it.
            if (test.StartsWith("While_a_solo", StringComparison.Ordinal)) { bar.Press(new Point(45, 8), ModifierKeys.Shift); bar.MoveTo(new Point(145, 95)); }
            const double scale = 2.25;
            bar.UpdateLayout();
            var drawing = new DrawingVisual();
            using (var dc = drawing.RenderOpen())
            {
                dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, bar.ActualWidth, bar.ActualHeight));
                dc.DrawRectangle(new VisualBrush(bar) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, bar.ActualWidth, bar.ActualHeight));
            }
            var bitmap = new RenderTargetBitmap((int)(bar.ActualWidth * scale), (int)(bar.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(drawing);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(System.IO.Path.Combine(folder, test + ".png"));
            encoder.Save(file);
        }
    }
}

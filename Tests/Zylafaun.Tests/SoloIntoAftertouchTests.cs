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
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D183 first amendment, his order 2026-12-27: the button left of the voices' circles in
    /// the Velocity / Aftertouch bar reads S (solo) or A (aftertouch), and the voices soloed
    /// in S stay soloed in A. Three voices, one bar of 4/4, a whole note each. The circles and
    /// the button are pressed with the mouse's own events, in a window off the screen.
    /// </summary>
    public class SoloIntoAftertouchTests
    {
        private static Composition Piece()
        {
            var c = new Composition(surfaceChannelCount: 3, initialMeasureCount: 1);
            var measures = c.Measures.ToList();
            NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 72, new MetricLength(4), 90, 1);
            NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 64, new MetricLength(4), 80, 2);
            NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 48, new MetricLength(4), 70, 3);
            return c;
        }

        [Fact]
        public void The_button_reads_S_then_A()
        {
            InAWindow((bar, c, vm) =>
            {
                Assert.Equal("S", bar.VelocityModeToggle.Content);
                PressModeButton(bar);
                Assert.Equal("A", bar.VelocityModeToggle.Content);
                PressModeButton(bar);
                Assert.Equal("S", bar.VelocityModeToggle.Content);
            });
        }

        [Fact]
        public void The_voices_soloed_in_S_stay_soloed_in_A_and_are_the_ones_drawn()
        {
            InAWindow((bar, c, vm) =>
            {
                PressCircle(bar, 1);
                PressCircle(bar, 3);
                Assert.Equal(new[] { 1, 3 }, Soloed(c));
                Assert.Equal(new[] { 1, 3 }, Drawn(bar));   // S too, since D183 second amendment

                PressModeButton(bar);
                Assert.Equal(new[] { 1, 3 }, Soloed(c));
                Assert.Equal(new[] { 1, 3 }, Drawn(bar));
                Assert.Equal(new[] { 1, 3 }, Lit(bar));
                Assert.Equal(new[] { 2 }, Black(bar));

                // And back: the solo is still there, and its voices are still the ones drawn.
                PressModeButton(bar);
                Assert.Equal(new[] { 1, 3 }, Soloed(c));
                Assert.Equal(new[] { 1, 3 }, Drawn(bar));
                Assert.Equal(new[] { 1, 3 }, Lit(bar));
                Assert.Equal(new[] { 2 }, Black(bar));
            });
        }

        [Fact]
        public void In_A_a_circle_joins_and_leaves_a_running_solo()
        {
            InAWindow((bar, c, vm) =>
            {
                PressCircle(bar, 1);
                PressModeButton(bar);

                PressCircle(bar, 2);
                Assert.Equal(new[] { 1, 2 }, Soloed(c));
                Assert.Equal(new[] { 1, 2 }, Drawn(bar));

                PressCircle(bar, 1);
                Assert.Equal(new[] { 2 }, Soloed(c));
                Assert.Equal(new[] { 2 }, Drawn(bar));

                // The last one taken out ends the solo: every voice sounds, none is picked.
                PressCircle(bar, 2);
                Assert.Empty(Soloed(c));
                Assert.Empty(Drawn(bar));
                Assert.Empty(Lit(bar));
                Assert.Empty(Black(bar));
            });
        }

        [Fact]
        public void With_nothing_soloed_a_circle_in_A_shows_its_voice_and_silences_none()
        {
            InAWindow((bar, c, vm) =>
            {
                PressModeButton(bar);
                Assert.Empty(Drawn(bar));
                Assert.Empty(Lit(bar));

                PressCircle(bar, 2);
                Assert.Empty(Soloed(c));
                Assert.Equal(new[] { 2 }, Drawn(bar));
                Assert.Equal(new[] { 2 }, Lit(bar));
                Assert.Empty(Black(bar));

                PressModeButton(bar);
                Assert.Empty(Soloed(c));
                Assert.Equal(new[] { 1, 2, 3 }, Lit(bar));
            });
        }

        [Fact]
        public void The_circles_name_where_a_drag_writes_only_in_A_with_nothing_soloed()
        {
            InAWindow((bar, c, vm) =>
            {
                PressModeButton(bar);
                PressCircle(bar, 2);
                PressCircle(bar, 3);
                Assert.Equal(new[] { 2, 3 }, vm.TransferDestinationChannels);
                PressModeButton(bar);
                Assert.Empty(vm.TransferDestinationChannels);

                // Two soloed voices carried into A: a drag in one must not write to both.
                PressCircle(bar, 1);
                PressCircle(bar, 2);
                PressModeButton(bar);
                Assert.Equal(new[] { 1, 2 }, Drawn(bar));
                Assert.Empty(vm.TransferDestinationChannels);
                PressCircle(bar, 3);
                Assert.Empty(vm.TransferDestinationChannels);
            });
        }

        [Fact]
        public void Another_piece_opened_while_A_shows_a_solo_starts_with_none()
        {
            InAWindow((bar, c, vm) =>
            {
                PressCircle(bar, 1);
                PressModeButton(bar);
                c.SetSoloedChannels(Array.Empty<int>());   // what opening a piece does
                bar.TakeSoloFromComposition();
                Assert.Empty(bar.SoloChannelIndices);
                Assert.Empty(Drawn(bar));
                Assert.Empty(Lit(bar));
                Assert.Empty(Black(bar));
            });
        }

        [Fact]
        public void A_bar_filled_again_in_A_keeps_the_solo_and_draws_it()
        {
            InAWindow((bar, c, vm) =>
            {
                PressCircle(bar, 3);
                PressModeButton(bar);
                typeof(VelocityAftertouchLane).GetMethod("RebuildChannelList", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(bar, null);
                Assert.Equal(new[] { 3 }, Soloed(c));
                Assert.Equal(new[] { 3 }, Drawn(bar));
                Assert.Equal(new[] { 1, 2 }, Black(bar));
            });
        }

        private static int[] Soloed(Composition c) => c.SoloedChannelIndices().OrderBy(i => i).ToArray();
        private static int[] Drawn(VelocityAftertouchLane bar) => bar.VisibleChannelIndices.OrderBy(i => i).ToArray();
        private static int[] Lit(VelocityAftertouchLane bar) => bar.VelocityChannels.Where(v => v.IsSelected).Select(v => v.ChannelIndex).ToArray();
        private static int[] Black(VelocityAftertouchLane bar) => bar.VelocityChannels.Where(v => v.IsDimmedBySolo).Select(v => v.ChannelIndex).ToArray();

        private static void PressCircle(VelocityAftertouchLane bar, int channel) =>
            Press(Descendants<Button>(bar.ChannelButtonsPanel).Single(b => b.Tag is ChannelViewInfo v && v.ChannelIndex == channel));

        private static void PressModeButton(VelocityAftertouchLane bar) => Press(bar.VelocityModeToggle);

        /// <summary>A press and a release with the mouse's own events. A button off the screen
        /// has no real pointer over it, so its click is raised by its own OnClick after them.</summary>
        private static void Press(ButtonBase button)
        {
            foreach (var routed in new[] { Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent, Mouse.PreviewMouseUpEvent, Mouse.MouseUpEvent })
                button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routed });
            if (button.IsMouseCaptured) button.ReleaseMouseCapture();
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

        private static void InAWindow(Action<VelocityAftertouchLane, Composition, PianoRollViewModel> body)
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var vm = new PianoRollViewModel();
                var bar = new VelocityAftertouchLane { HeaderText = "Velocity / Aftertouch", IsOpen = true, Composition = c, DataContext = vm };
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 500, Height = 160, ShowInTaskbar = false, ShowActivated = false,
                    WindowStyle = WindowStyle.None, Content = bar, Background = Brushes.Black
                };
                window.Show();
                try
                {
                    window.UpdateLayout();
                    body(bar, c, vm);
                    SavePicture(window);
                }
                finally { window.Close(); }
            });
        }

        /// <summary>With SOLO_AFTERTOUCH_PICTURE set to a folder, the bar as each test left it.</summary>
        private static void SavePicture(Window window)
        {
            string? folder = Environment.GetEnvironmentVariable("SOLO_AFTERTOUCH_PICTURE");
            if (string.IsNullOrEmpty(folder)) return;
            const double scale = 2.25;
            var content = (FrameworkElement)window.Content;
            content.UpdateLayout();
            var drawing = new DrawingVisual();
            using (var dc = drawing.RenderOpen())
                dc.DrawRectangle(new VisualBrush(content), null, new Rect(0, 0, content.ActualWidth, content.ActualHeight));
            var bitmap = new RenderTargetBitmap((int)(content.ActualWidth * scale), (int)(content.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(drawing);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(folder, Guid.NewGuid().ToString("N") + ".png"));
            encoder.Save(file);
        }

        private static void OnUiThread(Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    typeof(StreamListTests).GetMethod("EnsureApplicationResources", BindingFlags.Static | BindingFlags.NonPublic)!
                        .Invoke(null, null);
                    UndoRedoManager.Instance.Clear();
                    body();
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

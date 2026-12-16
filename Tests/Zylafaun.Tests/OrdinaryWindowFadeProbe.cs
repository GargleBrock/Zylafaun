using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Whether WPF draws correctly into an ordinary window that Windows fades in
    /// (<see cref="OrdinaryWindowFade"/>, 2026-12-08), and keeps drawing its changes once the
    /// fade has ended. Does nothing unless ORDINARY_FADE_PROBE_OUT names a folder: it then
    /// shows a small window at the top left of the main screen for about two seconds, without
    /// taking the keyboard, reads the colour at its middle off the screen while it fades and
    /// after, changes its colour twice, and writes what it read to fade-probe.txt there.
    /// </summary>
    public class OrdinaryWindowFadeProbe
    {
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr hdc, int x, int y);

        private static (int R, int G, int B) ScreenColour(Point screenPixel)
        {
            IntPtr dc = GetDC(IntPtr.Zero);
            try
            {
                uint c = GetPixel(dc, (int)screenPixel.X, (int)screenPixel.Y);
                return ((int)(c & 0xFF), (int)((c >> 8) & 0xFF), (int)((c >> 16) & 0xFF));
            }
            finally { ReleaseDC(IntPtr.Zero, dc); }
        }

        private static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(ms), DispatcherPriority.Send,
                (s, _) => { ((DispatcherTimer)s!).Stop(); frame.Continue = false; }, Dispatcher.CurrentDispatcher);
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        [Fact]
        public void An_ordinary_window_fades_in_and_then_draws_its_changes()
        {
            string? outDir = Environment.GetEnvironmentVariable("ORDINARY_FADE_PROBE_OUT");
            if (string.IsNullOrEmpty(outDir)) return;
            Directory.CreateDirectory(outDir);

            var lines = new List<string>();
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { Run(lines); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            File.WriteAllLines(Path.Combine(outDir, "fade-probe.txt"), lines);
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void Run(List<string> lines)
        {
            // A first window, shown and closed, so the drawing machinery is started before the
            // window that is timed.
            var warm = new Window
            {
                WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = 20, Top = 20, Width = 4, Height = 4,
            };
            warm.Show();
            Pump(300);
            warm.Close();

            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = false,
                ShowActivated = false,
                ShowInTaskbar = false,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = 20,
                Top = 20,
                Width = 160,
                Height = 100,
                Background = new SolidColorBrush(Color.FromRgb(255, 0, 255)),
            };
            var clock = Stopwatch.StartNew();
            window.SourceInitialized += (_, _) =>
            {
                BorderlessWindowCorners.KeepSquareWithoutBorder(window);
                bool made = OrdinaryWindowFade.MakeInvisible(window);
                lines.Add($"{clock.ElapsedMilliseconds,5} ms  in SourceInitialized: made invisible={made}, layered={OrdinaryWindowFade.IsLayered(window)}");
            };

            window.Show();
            lines.Add($"{clock.ElapsedMilliseconds,5} ms  after Show: layered={OrdinaryWindowFade.IsLayered(window)}");
            OrdinaryWindowFade.FadeIn(window, 0.5);
            lines.Add($"{clock.ElapsedMilliseconds,5} ms  after FadeIn: layered={OrdinaryWindowFade.IsLayered(window)}");
            Point middle = window.PointToScreen(new Point(80, 50));
            lines.Add($"middle of the window at screen pixel {middle.X:0},{middle.Y:0}");

            ((int R, int G, int B) Colour, bool Layered) Read(string what)
            {
                var c = ScreenColour(middle);
                bool layered = OrdinaryWindowFade.IsLayered(window);
                lines.Add($"{clock.ElapsedMilliseconds,5} ms  {what,-28} colour {c.R,3},{c.G,3},{c.B,3}  layered={layered}");
                return (c, layered);
            }

            var readings = new List<((int R, int G, int B) Colour, bool Layered)> { Read("just shown") };
            for (int i = 0; i < 24; i++)
            {
                Pump(30);
                readings.Add(Read("fading or faded"));
            }
            var faded = readings[^1];

            window.Background = new SolidColorBrush(Color.FromRgb(0, 255, 0));
            Pump(250);
            var green = Read("changed to green");

            window.Background = new SolidColorBrush(Color.FromRgb(0, 0, 255));
            Pump(250);
            var blue = Read("changed to blue");

            window.Close();

            // Part way: magenta's green part stays near 0 while its red part climbs from the
            // screen behind, so a reading with red well short of full and the window layered
            // is a blend.
            Assert.Contains(readings, r => r.Layered && r.Colour.R > 60 && r.Colour.R < 220);
            Assert.False(faded.Layered);
            Assert.Equal((255, 0, 255), faded.Colour);
            Assert.Equal((0, 255, 0), green.Colour);
            Assert.Equal((0, 0, 255), blue.Colour);
        }
    }
}

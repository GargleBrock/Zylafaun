using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Xunit;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His order 2026-11-04 on the chant studio's Extrema Map: read-only; the nodes white;
    /// within a few pixels across of a node, a vertical line through it and its note name,
    /// highlighted, and no percentage anywhere (his correction the same evening); a piano
    /// keyboard at the left 60% as wide as the piano roll's. Built off-screen.
    /// </summary>
    public class ExtremaMapUiTests
    {
        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        // Mode 1 on D4 (62): the lanes run from G3 (55) to G5 (79) as the studio pads them.
        private static ExtremaFunctionEditorControl BuildMap()
        {
            var map = new ExtremaFunctionEditorControl { Width = 600, Height = 220 };
            map.Measure(new Size(600, 220));
            map.Arrange(new Rect(0, 0, 600, 220));
            map.UpdateLayout();
            map.ApplyModeContext(1, "Dorian", true, 62, 79, 55, 74, 60);
            map.SetTypedPoints(new[]
            {
                new ExtremaPoint(0.0, 62, ExtremaPointKind.Endpoint),
                new ExtremaPoint(0.25, 69, ExtremaPointKind.Maxima),
                new ExtremaPoint(0.60, 70, ExtremaPointKind.Maxima),
                new ExtremaPoint(1.0, 62, ExtremaPointKind.Endpoint),
            });
            map.UpdateLayout();
            return map;
        }

        private static double LanesWidth(ExtremaFunctionEditorControl map)
            => ((Canvas)map.FindName("FunctionCanvas")).ActualWidth;

        [Fact]
        public void Near_a_node_the_line_and_the_name_with_its_place_show_elsewhere_nothing()
        {
            RunOnStaThread(() =>
            {
                var map = BuildMap();
                double w = LanesWidth(map);
                Assert.True(w > 400, $"lanes {w} wide");

                Assert.Equal(string.Empty, map.ReadoutText);
                Assert.False(map.IsReadLineShown);

                map.ReadAt(0.25 * w + 5);
                Assert.Equal("A4", map.ReadoutText);
                Assert.True(map.IsReadLineShown);

                map.ReadAt(0.60 * w - 3);
                Assert.Equal("B♭4", map.ReadoutText);

                // Out of reach of every node: nothing.
                map.ReadAt(0.45 * w);
                Assert.Equal(string.Empty, map.ReadoutText);
                Assert.False(map.IsReadLineShown);

                // The end anchors are not read.
                map.ReadAt(1.0);
                Assert.Equal(string.Empty, map.ReadoutText);

                map.ReadAt(0.25 * w);
                map.ReadAt(null);
                Assert.Equal(string.Empty, map.ReadoutText);
                Assert.False(map.IsReadLineShown);
            });
        }

        // His answer 2026-11-08: "a measure number every fifth bar plus a black vertical line at
        // every chant unit and a lighter line at the end of every phrase."
        [Fact]
        public void The_bar_scale_numbers_every_fifth_bar_and_the_units_and_phrases_are_lined()
        {
            RunOnStaThread(() =>
            {
                var map = BuildMap();
                const ulong Bar = 3072;
                map.SetPieceTimeline(12 * Bar, Bar,
                    unitStarts: new ulong[] { 0, 6 * Bar },
                    phraseEnds: new ulong[] { 3 * Bar, 5 * Bar + Bar / 2, 9 * Bar, 12 * Bar });
                map.UpdateLayout();

                Assert.Equal(new[] { 5, 10 }, map.BarNumbersShown);
                var scale = (Canvas)map.FindName("BarScaleCanvas");
                Assert.Equal(13, scale.Children.OfType<Line>().Count());   // a tick at each bar line, 1 to 13

                var sections = ((Canvas)map.FindName("SectionCanvas")).Children.OfType<Line>().ToList();
                var units = sections.Where(l => (string)l.Tag == "unit").ToList();
                var phrases = sections.Where(l => (string)l.Tag == "phrase").ToList();
                Assert.Equal(2, units.Count);
                Assert.Equal(3, phrases.Count);              // the piece's last phrase ends at its right edge
                Assert.All(units, l => Assert.Equal(Colors.Black, ((SolidColorBrush)l.Stroke).Color));
                Assert.All(phrases, l => Assert.Equal(ExtremaFunctionEditorControl.PhraseLineColor, ((SolidColorBrush)l.Stroke).Color));
                double w = LanesWidth(map);
                Assert.Equal(w / 2, units[1].X1, 0.5);
                Assert.Equal(0.25 * w, phrases[0].X1, 0.5);

                string? dir = Environment.GetEnvironmentVariable("ZZ_PROBE_OUT");
                if (!string.IsNullOrEmpty(dir))
                {
                    var bmp = new RenderTargetBitmap((int)(600 * 2.25), (int)(220 * 2.25), 216, 216, PixelFormats.Pbgra32);
                    bmp.Render(map);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(bmp));
                    using var fs = File.Create(System.IO.Path.Combine(dir, "extrema-map-bars.png"));
                    enc.Save(fs);
                }
            });
        }

        [Fact]
        public void The_nodes_are_white_and_the_keyboard_has_a_key_per_lane()
        {
            RunOnStaThread(() =>
            {
                var map = BuildMap();
                var dots = ((Canvas)map.FindName("FunctionCanvas")).Children.OfType<Ellipse>().ToList();
                Assert.Equal(4, dots.Count);
                Assert.Equal(Colors.White, ((SolidColorBrush)dots[1].Fill).Color);
                Assert.Equal(Colors.White, ((SolidColorBrush)dots[2].Fill).Color);

                var keyboard = (Canvas)map.FindName("KeyboardCanvas");
                Assert.Equal(ExtremaFunctionEditorControl.KeyboardWidth, keyboard.Width);
                Assert.Equal(0.6 * 54, ExtremaFunctionEditorControl.KeyboardWidth, 0.5);
                Assert.Equal(new Thickness(6, 0, 6, 0), keyboard.Margin);
                var keys = keyboard.Children.OfType<Rectangle>().ToList();
                Assert.Equal(79 - 55 + 1, keys.Count);
                Assert.Equal(Color.FromRgb(22, 22, 22), ((SolidColorBrush)keys.Single(k => (int)k.Tag == 70).Fill).Color);
                Assert.Equal(Color.FromRgb(230, 230, 230), ((SolidColorBrush)keys.Single(k => (int)k.Tag == 69).Fill).Color);

                string? dir = Environment.GetEnvironmentVariable("ZZ_PROBE_OUT");
                if (!string.IsNullOrEmpty(dir))
                {
                    map.ReadAt(0.25 * LanesWidth(map) + 2);
                    map.UpdateLayout();
                    var bmp = new RenderTargetBitmap((int)(600 * 2.25), (int)(220 * 2.25), 216, 216, PixelFormats.Pbgra32);
                    bmp.Render(map);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(bmp));
                    using var fs = File.Create(System.IO.Path.Combine(dir, "extrema-map.png"));
                    enc.Save(fs);
                }
            });
        }
    }
}

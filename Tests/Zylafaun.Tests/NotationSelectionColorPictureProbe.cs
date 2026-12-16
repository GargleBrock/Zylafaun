using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Notation;
using AtColor = AlphaTab.Model.Color;
using AtImageBridge = AlphaTab.Platform.Skia.AlphaSkiaBridge.AlphaSkiaImage;
using AtRenderArgs = AlphaTab.Rendering.RenderFinishedEventArgs;
using AtScoreRenderer = AlphaTab.Rendering.ScoreRenderer;
using AtSettings = AlphaTab.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D559: pictures of the selected note's colour on the Notation's grounds, for a session
    /// to look at before he does. Does nothing unless SELECTION_PICTURE_OUT names a folder;
    /// then writes one PNG per ground: the white ground at each gray named in
    /// SELECTION_PICTURE_GRAYS (percent of the Gray slider, "60,70,85,100" by default) and
    /// the black ground. Each picture shows the same two bars side by side, the third note
    /// (an F sharp, with its stem) in each colour named in SELECTION_PICTURE_COLORS (hex,
    /// "FF4242,FF00FF,02D1D4" by default: the colour of the D559 first amendment, the cursor's
    /// magenta it replaced, and the house teal before that).
    /// Each label gives the colour and its contrast of brightness against the ground and
    /// against the notes (the accessibility guidelines' ratio: 1 is none, 21 black on white).
    /// </summary>
    public class NotationSelectionColorPictureProbe
    {
        [Fact]
        public void Writes_pictures_of_the_selected_note_on_each_ground()
        {
            string? outDir = Environment.GetEnvironmentVariable("SELECTION_PICTURE_OUT");
            if (string.IsNullOrEmpty(outDir)) return;
            var grays = (Environment.GetEnvironmentVariable("SELECTION_PICTURE_GRAYS") ?? "60,70,85,100")
                .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToList();
            var colors = (Environment.GetEnvironmentVariable("SELECTION_PICTURE_COLORS") ?? "FF4242,FF00FF,02D1D4")
                .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Parse).ToList();

            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    Directory.CreateDirectory(outDir);
                    foreach (double percent in grays)
                    {
                        // The white ground: the Gray slider is the ground's gray, the notes black.
                        byte ground = (byte)Math.Round(Math.Clamp(percent, 0.0, 100.0) * 2.55);
                        var cells = colors.Select(c => (Label(c, (ground, ground, ground), (0, 0, 0)), Cell(c, null))).ToList();
                        Save(cells, (ground, ground, ground), Brushes.Black, Path.Combine(outDir, $"selection-white-ground-gray-{percent:0}.png"));
                    }
                    // The black ground: the Gray slider is the notes' gray (70% as the program starts).
                    byte notes = (byte)Math.Round(70 * 2.55);
                    var onBlack = colors.Select(c => (Label(c, (0x0D, 0x0D, 0x0D), (notes, notes, notes)), Cell(c, notes))).ToList();
                    Save(onBlack, (0x0D, 0x0D, 0x0D), Brushes.White, Path.Combine(outDir, "selection-black-ground.png"));
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static (byte R, byte G, byte B) Parse(string hex)
        {
            hex = hex.Trim().TrimStart('#');
            return (Convert.ToByte(hex.Substring(0, 2), 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16));
        }

        private static string Label((byte R, byte G, byte B) c, (byte R, byte G, byte B) ground, (byte R, byte G, byte B) notes)
            => string.Create(CultureInfo.InvariantCulture,
                $"#{c.R:X2}{c.G:X2}{c.B:X2}  ground {Contrast(c, ground):0.0} : notes {Contrast(c, notes):0.0}");

        private static double Luminance((byte R, byte G, byte B) c)
        {
            static double Linear(byte channel)
            {
                double v = channel / 255.0;
                return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
        }

        private static double Contrast((byte R, byte G, byte B) a, (byte R, byte G, byte B) b)
        {
            double ya = Luminance(a), yb = Luminance(b);
            return (Math.Max(ya, yb) + 0.05) / (Math.Min(ya, yb) + 0.05);
        }

        /// <summary>
        /// Two bars, the third note of the first in the given colour; the notes black, or on
        /// the black ground the given gray (as <c>NotationView.BuildSettings</c> sets them).
        /// </summary>
        private static BitmapSource Cell((byte R, byte G, byte B) color, byte? notesGrayOnBlack)
        {
            const ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            int channel = comp.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
            int[][] bars = { new[] { 72, 74, 78, 79 }, new[] { 76, 74, 72, 71 } };
            ZyNote? selected = null;
            for (int i = 0; i < bars.Length; i++)
                for (int b = 0; b < bars[i].Length; b++)
                {
                    var note = new ZyNote((ulong)b * q, q, bars[i][b], 80, channel, EventSourceKind.User);
                    comp.Measures[i].GetChannelBar(channel)!.AddEvent(note, comp);
                    if (i == 0 && b == 2) selected = note;
                }

            var map = new NotationBuildMap();
            var score = CompositionToAlphaTab.Build(comp.Measures.ToList(), new[] { channel }, "", _ => "", map);
            NotationNoteColoring.Apply(map, new Dictionary<ZyNote, AtColor> { [selected!] = new AtColor(color.R, color.G, color.B, 255) });

            var settings = new AtSettings();
            settings.Display.Scale = 1.5;
            settings.Display.LayoutMode = AlphaTab.LayoutMode.Page;
            var res = settings.Display.Resources;
            if (notesGrayOnBlack is byte g)
            {
                res.MainGlyphColor = new AtColor(g, g, g, 255);
                res.SecondaryGlyphColor = new AtColor(g, g, g, 102);
                res.ScoreInfoColor = new AtColor(g, g, g, 255);
                res.StaffLineColor = new AtColor(150, 150, 150, 255);
                res.BarSeparatorColor = new AtColor(g, g, g, 255);
                res.BarNumberColor = new AtColor(g, g, g, 255);
            }
            else res.StaffLineColor = new AtColor(0, 0, 0, 255);
            var el = settings.Notation.Elements;
            el.Set(AlphaTab.NotationElement.ScoreTitle, false);
            el.Set(AlphaTab.NotationElement.ScoreSubTitle, false);
            el.Set(AlphaTab.NotationElement.ScoreArtist, false);
            el.Set(AlphaTab.NotationElement.ScoreAlbum, false);
            el.Set(AlphaTab.NotationElement.ScoreWords, false);
            el.Set(AlphaTab.NotationElement.ScoreMusic, false);
            el.Set(AlphaTab.NotationElement.ScoreWordsAndMusic, false);
            el.Set(AlphaTab.NotationElement.ScoreCopyright, false);

            var renderer = new AtScoreRenderer(settings) { Width = 560 };
            var partials = new List<AtRenderArgs>();
            var painted = new List<(AtRenderArgs args, BitmapSource bmp)>();
            renderer.PartialLayoutFinished.On(a => partials.Add(a));
            renderer.PartialRenderFinished.On(a => painted.Add((a, ToBitmap(a))));
            var errors = new List<Exception>();
            renderer.Error.On(e => errors.Add(e));
            renderer.RenderScore(score, new List<double> { 0 });
            foreach (var a in partials.ToList()) renderer.RenderResult(a.Id);
            if (errors.Count > 0) throw errors[0];

            int width = (int)Math.Ceiling(painted.Max(p => p.args.X + p.bmp.PixelWidth));
            int height = (int)Math.Ceiling(painted.Max(p => p.args.Y + p.bmp.PixelHeight));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
                foreach (var (args, bmp) in painted)
                    dc.DrawImage(bmp, new Rect(args.X, args.Y, bmp.PixelWidth, bmp.PixelHeight));
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        private static BitmapSource ToBitmap(AtRenderArgs a)
        {
            var bridge = (AtImageBridge)a.RenderResult!;
            try
            {
                var img = bridge.Image;
                var wb = new WriteableBitmap(img.Width, img.Height, 96, 96, PixelFormats.Pbgra32, null);
                wb.Lock();
                img.ReadPixels(wb.BackBuffer, (ulong)wb.BackBufferStride);
                wb.AddDirtyRect(new Int32Rect(0, 0, img.Width, img.Height));
                wb.Unlock();
                wb.Freeze();
                return wb;
            }
            finally { bridge.Dispose(); }
        }

        /// <summary>The cells in a row on the ground's colour, each under its label.</summary>
        private static void Save(List<(string Label, BitmapSource Picture)> cells, (byte R, byte G, byte B) ground, Brush labelBrush, string path)
        {
            const int labelHeight = 26;
            int cellWidth = cells.Max(c => c.Picture.PixelWidth);
            int width = cellWidth * cells.Count;
            int height = labelHeight + cells.Max(c => c.Picture.PixelHeight);
            var groundBrush = new SolidColorBrush(Color.FromRgb(ground.R, ground.G, ground.B));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(groundBrush, null, new Rect(0, 0, width, height));
                for (int i = 0; i < cells.Count; i++)
                {
                    var text = new FormattedText(cells[i].Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface("Segoe UI"), 15, labelBrush, 1.0);
                    dc.DrawText(text, new Point(i * cellWidth + 12, 4));
                    dc.DrawImage(cells[i].Picture, new Rect(i * cellWidth, labelHeight, cells[i].Picture.PixelWidth, cells[i].Picture.PixelHeight));
                }
            }
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(path);
            enc.Save(fs);
        }
    }
}

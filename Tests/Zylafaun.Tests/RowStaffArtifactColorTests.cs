using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Controls;
using AtSettings = AlphaTab.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D390 twentieth amendment (2026-11-03): "Can we indicate the artifacts in the notation by
    /// setting them purple in color?" The row staff passes the keypad's artifact purple to the
    /// score builder; this checks that the engine host PAINTS it — an artifact's rest shape in
    /// purple, a written rest's in black — not only that the beat carries the style.
    /// </summary>
    public class RowStaffArtifactColorTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = Q / 2;

        [Fact]
        public void TheArtifactIsPaintedPurple_TheRestBlack()
        {
            Exception? failure = null;
            var thread = new Thread(() => { try { Body(); } catch (Exception ex) { failure = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        private static void Body()
        {
            var bar = new ChannelBar_Voice(0, 1);
            for (int b = 0; b < 4; b++) bar.AddEventDirect(new ZyNote((ulong)b * Q, Q, 60 + 2 * b, 80, 0, EventSourceKind.User));
            var m = new Measure(1, 1);
            m.SetChannelBar(0, bar);
            var bars = new List<Measure> { m };
            var notes = bar.Events.OfType<ZyNote>().ToList();
            StreamPush.SetNoteLength(bars, notes[1], E, LengthenMode.Overwrite);                           // an eighth artifact
            StreamPush.PlaceRest(bars, 0, 3 * Q, E, LengthenMode.Overwrite, null, overrideRules: true);   // an eighth rest

            var map = new NotationBuildMap();
            var score = CompositionToAlphaTab.Build(bars, new[] { 0 }, map: map, artifactColor: EngravedStaffControl.ArtifactColor);
            var host = new AlphaTabEngineHost();
            int finished = 0;
            Exception? error = null;
            host.RenderFinished += (_, _) => finished++;
            host.Error += (_, ex) => error = ex;
            Layout(host, 700);
            var settings = new AtSettings();
            settings.Display.Scale = 1.5;
            settings.Display.LayoutMode = AlphaTab.LayoutMode.Horizontal;
            settings.Core.IncludeNoteBounds = true;
            host.Render(score, new[] { 0 }, settings);
            Assert.True(PumpUntil(() => finished >= 1 || error != null, 15000), "the layout should land");
            Assert.Null(error);

            var beats = host.Bounds!.StaffSystems[0].Bars[0].Bars[0].Beats;
            var restBeats = beats.Where(b => b.Notes == null || b.Notes.Count == 0).ToList();
            Assert.Equal(2, restBeats.Count);

            // D390 twenty-second amendment: each drawn rest shape is a box a click can land on,
            // and the build map names the artifact and the rest it was drawn for.
            var drawnFor = restBeats.Select(b => map.RestSourceOf[b.Beat]).ToList();
            Assert.True(StreamPush.IsArtifact(drawnFor[0]));
            Assert.False(StreamPush.IsArtifact(drawnFor[1]));
            Assert.All(restBeats, b => Assert.True(b.VisualBounds.W > 2 && b.VisualBounds.H > 2,
                $"rest box {b.VisualBounds.X},{b.VisualBounds.Y} {b.VisualBounds.W}x{b.VisualBounds.H}"));

            (int purple, int dark) Count(double rx, double ry, double rw, double rh, byte[] pixels, int stride)
            {
                int purple = 0, dark = 0;
                for (int y = (int)ry; y < (int)(ry + rh); y++)
                    for (int x = (int)rx; x < (int)(rx + rw); x++)
                    {
                        int i = y * stride + x * 4;
                        if (i < 0 || i + 3 >= pixels.Length) continue;
                        byte b = pixels[i], g = pixels[i + 1], rr = pixels[i + 2], a = pixels[i + 3];
                        if (a < 200) continue;
                        if (rr > 150 && b > 180 && g < 130) purple++;
                        else if (rr < 80 && g < 80 && b < 80) dark++;
                    }
                return (purple, dark);
            }

            (int purple, int dark) artifact = default, rest = default;
            Assert.True(PumpUntil(() =>
            {
                var (pixels, stride) = Snapshot(host);
                var a = restBeats[0].VisualBounds;
                var r = restBeats[1].VisualBounds;
                artifact = Count(a.X, a.Y, a.W, a.H, pixels, stride);
                rest = Count(r.X, r.Y, r.W, r.H, pixels, stride);
                return artifact.purple > 10 && rest.dark > 10;
            }, 15000), $"artifact purple {artifact.purple} dark {artifact.dark}; rest purple {rest.purple} dark {rest.dark}");
            Assert.Equal(0, rest.purple);
        }

        private static (byte[] Pixels, int Stride) Snapshot(AlphaTabEngineHost host)
        {
            Layout(host, host.ActualWidth);
            int w = (int)Math.Ceiling(host.ActualWidth), h = (int)Math.Ceiling(host.ActualHeight);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            var pixels = new byte[w * h * 4];
            rtb.CopyPixels(pixels, w * 4, 0);
            return (pixels, w * 4);
        }

        private static void Layout(AlphaTabEngineHost host, double width)
        {
            host.Measure(new Size(width, double.PositiveInfinity));
            host.Arrange(new Rect(0, 0, width, Math.Max(1, host.DesiredSize.Height)));
        }

        private static bool PumpUntil(Func<bool> done, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (!done() && sw.ElapsedMilliseconds < timeoutMs)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(5);
            }
            return done();
        }
    }
}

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
using Zylafaun.Services.Notation;
using Zylafaun.Views.Controls;
using AtColor = AlphaTab.Model.Color;
using AtNote = AlphaTab.Model.Note;
using AtScoreRenderer = AlphaTab.Rendering.ScoreRenderer;
using AtSettings = AlphaTab.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The engine host (D395): alphaTab's renderer on an element of ours. Exercised on an
    /// STA thread with the element measured and arranged by hand and its dispatcher pumped
    /// until the engine thread's results land. Also the cursor arithmetic the Notation tab
    /// draws from (the stock control's cursor went with the stock control).
    /// </summary>
    public class AlphaTabEngineHostTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static List<Measure> SampleMeasures(int bars, int channels)
        {
            var list = new List<Measure>();
            for (int i = 0; i < bars; i++)
            {
                var m = new Measure(i + 1, channels);
                for (int ch = 0; ch < channels; ch++)
                {
                    var bar = new ChannelBar_Voice(ch, i + 1);
                    for (int b = 0; b < 4; b++)
                        bar.AddEventDirect(new ZyNote((ulong)b * Q, Q, 55 + ch * 12 + ((i + b) % 7), 80, ch, EventSourceKind.Generated));
                    m.SetChannelBar(ch, bar);
                }
                list.Add(m);
            }
            return list;
        }

        private static AtSettings PlainSettings()
        {
            var s = new AtSettings();
            s.Display.Scale = 0.75;
            s.Display.LayoutMode = AlphaTab.LayoutMode.Page;
            s.Core.IncludeNoteBounds = true;
            s.Core.EnableLazyLoading = true;
            return s;
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        // Runs the calling thread's dispatcher until the condition holds or the time is up.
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

        private static void Layout(AlphaTabEngineHost host, double width)
        {
            host.Measure(new Size(width, double.PositiveInfinity));
            host.Arrange(new Rect(0, 0, width, Math.Max(1, host.DesiredSize.Height)));
        }

        private static (byte b, byte g, byte r, byte a) PixelAt(AlphaTabEngineHost host, double x, double y)
        {
            Layout(host, host.ActualWidth);
            int w = (int)Math.Ceiling(host.ActualWidth), h = (int)Math.Ceiling(host.ActualHeight);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            var buf = new byte[4];
            rtb.CopyPixels(new Int32Rect(Math.Clamp((int)Math.Round(x), 0, w - 1), Math.Clamp((int)Math.Round(y), 0, h - 1), 1, 1), buf, 4, 0);
            return (buf[0], buf[1], buf[2], buf[3]);
        }

        // ---------------------------------------------------------------- cursor arithmetic

        [Fact]
        public void CursorGeometry_LineX_InterpolatesBetweenOnsetsAndToTheBarEnd()
        {
            var onsets = new List<(double tick, double x)> { (0, 100), (960, 200), (1920, 300), (2880, 400) };
            // On an onset: its x. Between: linear. After the last: toward the right edge.
            Assert.Equal(100, NotationCursorGeometry.LineXAt(onsets, 0, 3840, 80, 500), 6);
            Assert.Equal(150, NotationCursorGeometry.LineXAt(onsets, 480, 3840, 80, 500), 6);
            Assert.Equal(300, NotationCursorGeometry.LineXAt(onsets, 1920, 3840, 80, 500), 6);
            Assert.Equal(450, NotationCursorGeometry.LineXAt(onsets, 3360, 3840, 80, 500), 6);
            // Before the first onset (an anacrusis gap): from the left edge toward it.
            var late = new List<(double tick, double x)> { (960, 200), (1920, 300) };
            Assert.Equal(140, NotationCursorGeometry.LineXAt(late, 480, 3840, 80, 500), 6);
            // Equal ticks across staves share the smallest x.
            var chord = new List<(double tick, double x)> { (0, 120), (0, 100), (960, 200) };
            Assert.Equal(100, NotationCursorGeometry.LineXAt(chord, 0, 1920, 80, 500), 6);
            // No onsets at all: the bar's span, linearly.
            Assert.Equal(290, NotationCursorGeometry.LineXAt(new List<(double, double)>(), 960, 1920, 80, 500), 6);
        }

        [Fact]
        public void CursorGeometry_TickAtX_GivesBackTheTickOfEveryLineX()
        {
            // D419 third amendment: the grab's X read back to a tick is the inverse of the line's X.
            var sets = new[]
            {
                new List<(double tick, double x)> { (0, 100), (960, 200), (1920, 300), (2880, 400) },
                new List<(double tick, double x)> { (960, 200), (1920, 300) },              // an anacrusis gap
                new List<(double tick, double x)> { (0, 120), (0, 100), (960, 200) },       // a chord across staves
                new List<(double tick, double x)>(),                                        // an empty bar
            };
            foreach (var onsets in sets)
            {
                double barTicks = onsets.Count == 3 ? 1920 : 3840;
                for (double t = 0; t <= barTicks; t += 120)
                {
                    double x = NotationCursorGeometry.LineXAt(onsets, t, barTicks, 80, 500);
                    Assert.Equal(t, NotationCursorGeometry.TickAtX(onsets, x, barTicks, 80, 500), 6);
                }
            }
            var plain = sets[0];
            // Left of the first onset (on the bar's start) is the bar's start; past the right edge, its end.
            Assert.Equal(0, NotationCursorGeometry.TickAtX(plain, 90, 3840, 80, 500), 6);
            Assert.Equal(3840, NotationCursorGeometry.TickAtX(plain, 520, 3840, 80, 500), 6);
        }

        [Fact]
        public void CursorGeometry_PlacesOnTheRealLayout()
        {
            RunOnStaThread(() =>
            {
                var measures = SampleMeasures(8, 2);
                var map = new NotationBuildMap();
                var score = CompositionToAlphaTab.Build(measures, new[] { 0, 1 }, "", null, map);
                var renderer = new AtScoreRenderer(PlainSettings()) { Width = 800 };
                renderer.RenderScore(score, new List<double> { 0, 1 });
                var bl = renderer.BoundsLookup!;
                Assert.True(bl.IsFinished);

                // Bar 3 (index 2), halfway through its second quarter.
                double chronons = 2 * 4.0 * Q + 1.5 * Q;
                Assert.True(NotationCursorGeometry.TryPlace(bl, map, chronons, out var p));
                Assert.Equal(2, p.BarIndex);
                var mb = bl.FindMasterBarByIndex(2)!;
                Assert.Equal(mb.VisualBounds.X, p.BarX, 6);
                Assert.True(p.LineX > p.BarX && p.LineX < p.BarX + p.BarW, $"line {p.LineX} inside bar {p.BarX}..{p.BarX + p.BarW}");
                // Between the second and third beat onsets of the bar.
                var beats = mb.Bars[0].Beats;
                Assert.True(p.LineX > beats[1].OnNotesX && p.LineX < beats[2].OnNotesX);

                // Beyond the rendered bars: the last bar, clamped to its end.
                Assert.True(NotationCursorGeometry.TryPlace(bl, map, 1000.0 * Q, out var pEnd));
                Assert.Equal(7, pEnd.BarIndex);
                renderer.Destroy();
            });
        }

        // ---------------------------------------------------------------- the host element

        [Fact]
        public void Host_LaysOutAndPaints_RecolorsOneNote_ReflowsOnResize_MeasuresSystems()
        {
            RunOnStaThread(() =>
            {
                var measures = SampleMeasures(16, 2);
                var map = new NotationBuildMap();
                var score = CompositionToAlphaTab.Build(measures, new[] { 0, 1 }, "Host", null, map);

                var host = new AlphaTabEngineHost();
                int finished = 0;
                Exception? error = null;
                host.RenderFinished += (_, _) => finished++;
                host.Error += (_, ex) => error = ex;

                // The element needs a width before it renders: measure and arrange by hand.
                Layout(host, 800);
                host.Render(score, new[] { 0, 1 }, PlainSettings());
                Assert.True(PumpUntil(() => finished >= 1 || error != null, 15000), "the first layout should land");
                Assert.Null(error);
                Assert.NotNull(host.Bounds);
                Assert.True(host.ContentHeight > 100);
                int systems = host.Bounds!.StaffSystems.Count;
                Assert.True(systems >= 2);

                // Tiles rasterize after the layout; a notehead pixel is opaque and dark.
                var nb = host.Bounds.StaffSystems[0].Bars[0].Bars[0].Beats[0].Notes![0];
                var head = nb.NoteHeadBounds;
                double cx = head.X + head.W / 2, cy = head.Y + head.H / 2;
                Assert.True(PumpUntil(() => PixelAt(host, cx, cy).a > 200, 15000), "the first system's tile should be painted");
                var before = PixelAt(host, cx, cy);
                Assert.True(before.r < 80 && before.g < 80, $"notehead should be dark, was r{before.r} g{before.g} b{before.b}");

                // One note recolored: only its system repaints, no layout lands.
                int finishedBefore = finished;
                host.RecolorNotes(new[] { new KeyValuePair<AtNote, AtColor?>(nb.Note, new AtColor(0x02, 0xD1, 0xD4, 255)) });
                Assert.True(PumpUntil(() => PixelAt(host, cx, cy).g > 150, 15000), "the notehead should turn teal");
                Assert.Equal(finishedBefore, finished);
                Assert.Null(error);

                // Back to default.
                host.RecolorNotes(new[] { new KeyValuePair<AtNote, AtColor?>(nb.Note, null) });
                Assert.True(PumpUntil(() => PixelAt(host, cx, cy).g < 80, 15000), "the notehead should return to black");

                // A narrower width reflows into more systems through the resize path.
                int finishedBeforeResize = finished;
                Layout(host, 500);
                Assert.True(PumpUntil(() => finished > finishedBeforeResize, 15000), "the resize layout should land");
                Assert.True(host.Bounds!.StaffSystems.Count > systems);
                Assert.Null(error);

                // The scout measures systems without showing them.
                IReadOnlyList<ScoutedSystem>? scouted = null;
                var pageScore = CompositionToAlphaTab.Build(measures.Take(8).ToList(), new[] { 0, 1 }, "", null);
                host.MeasureSystems(pageScore, new[] { 0, 1 }, PlainSettings(), 800, s => scouted = s);
                Assert.True(PumpUntil(() => scouted != null, 15000), "the scout should report");
                Assert.True(scouted!.Count >= 1);
                Assert.Equal(0, scouted[0].FirstBarIndex);
                Assert.True(scouted[^1].Bottom > 0);
                Assert.Equal(7, scouted[^1].LastBarIndex);

                // A burst of render requests (a slider drag) lays out at most a couple of
                // times: the ones superseded while queued skip themselves (his 2026-10-23
                // report of a redraw that "takes forever" after a Size change).
                int finishedBeforeBurst = finished;
                for (int i = 0; i < 20; i++)
                {
                    var s = PlainSettings();
                    s.Display.Scale = 0.5 + i * 0.02;
                    host.Render(score, new[] { 0, 1 }, s);
                }
                Assert.True(PumpUntil(() => finished > finishedBeforeBurst && host.Bounds != null && Math.Abs(host.Bounds.StaffSystems[0].Bars[0].VisualBounds.H) > 0, 20000), "the last of the burst should land");
                PumpUntil(() => false, 400); // let any stragglers through
                int landed = finished - finishedBeforeBurst;
                Assert.True(landed <= 3, $"a burst of 20 requests landed {landed} layouts; superseded ones should skip");
                Assert.Null(error);

                // Clear empties everything.
                host.Clear();
                Assert.Null(host.Bounds);
                Assert.Equal(0, host.ContentHeight);
                host.Dispose();
            });
        }

        [Fact]
        public void Host_KeepsARecoloredNotesColor_WhenTheSameScoreIsLaidOutAgain()
        {
            // Found with D559: a note recolored on the laid-out glyphs kept its color only
            // until the next layout of the same score (another size on the Size slider, the
            // ground flipped), which reads each notehead's color from the score's own note
            // and found the color the score was built with.
            RunOnStaThread(() =>
            {
                var measures = SampleMeasures(8, 2);
                var map = new NotationBuildMap();
                var score = CompositionToAlphaTab.Build(measures, new[] { 0, 1 }, "Host", null, map);
                var teal = new AtColor(0x02, 0xD1, 0xD4, 255);

                // As the Notation builds a score: the note selected then (the first bar's second
                // note) is teal on the score itself.
                var selectedAtBuild = measures[0].GetChannelBar(0)!.Events.OfType<ZyNote>().OrderBy(n => n.StartTime).ElementAt(1);
                NotationNoteColoring.Apply(map, new Dictionary<ZyNote, AtColor> { [selectedAtBuild] = teal });
                var earlier = map.NotesFor(selectedAtBuild)[0];

                var host = new AlphaTabEngineHost();
                int finished = 0;
                Exception? error = null;
                host.RenderFinished += (_, _) => finished++;
                host.Error += (_, ex) => error = ex;

                Layout(host, 800);
                host.Render(score, new[] { 0, 1 }, PlainSettings());
                Assert.True(PumpUntil(() => finished >= 1 || error != null, 15000), "the first layout should land");
                Assert.Null(error);

                (byte b, byte g, byte r, byte a) Head(AtNote note)
                {
                    var head = host.Bounds!.StaffSystems[0].Bars[0].Bars
                        .SelectMany(staffBar => staffBar.Beats)
                        .SelectMany(beat => (IEnumerable<AlphaTab.Rendering.Utils.NoteBounds>?)beat.Notes
                                            ?? Enumerable.Empty<AlphaTab.Rendering.Utils.NoteBounds>())
                        .First(n => ReferenceEquals(n.Note, note)).NoteHeadBounds;
                    return PixelAt(host, head.X + head.W / 2, head.Y + head.H / 2);
                }
                bool IsTeal(AtNote note) { var p = Head(note); return p.a > 200 && p.g > 150; }
                bool IsBlack(AtNote note) { var p = Head(note); return p.a > 200 && p.g < 80; }

                Assert.True(PumpUntil(() => IsTeal(earlier), 15000), "the note selected at the build should be painted teal");

                // The selection moves to the first note, as a click does: the colors are
                // changed on the laid-out glyphs, with no layout.
                var later = host.Bounds!.StaffSystems[0].Bars[0].Bars[0].Beats[0].Notes![0].Note;
                Assert.NotSame(earlier, later);
                host.RecolorNotes(new[]
                {
                    new KeyValuePair<AtNote, AtColor?>(earlier, null),
                    new KeyValuePair<AtNote, AtColor?>(later, teal),
                });
                Assert.True(PumpUntil(() => IsTeal(later) && IsBlack(earlier), 15000), "the teal should move to the first note");

                // The same score at another size: a whole new layout, read from the score.
                int finishedBefore = finished;
                var larger = PlainSettings();
                larger.Display.Scale = 0.9;
                host.Render(score, new[] { 0, 1 }, larger);
                Assert.True(PumpUntil(() => finished > finishedBefore || error != null, 15000), "the second layout should land");
                Assert.Null(error);
                Assert.True(PumpUntil(() => Head(later).a > 200 && Head(earlier).a > 200, 15000), "the first system should be painted again");
                Assert.True(IsTeal(later), "the note selected last should still be teal after the same score is laid out again");
                Assert.True(IsBlack(earlier), "the note selected at the build should still be black after the same score is laid out again");
                host.Dispose();
            });
        }
    }
}

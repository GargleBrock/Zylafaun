using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Notation;
using AtSettings = AlphaTab.Settings;
using AtScoreRenderer = AlphaTab.Rendering.ScoreRenderer;
using AtRenderArgs = AlphaTab.Rendering.RenderFinishedEventArgs;
using AtImageBridge = AlphaTab.Platform.Skia.AlphaSkiaBridge.AlphaSkiaImage;
using AtColor = AlphaTab.Model.Color;
using AtNoteStyle = AlphaTab.Model.NoteStyle;
using AtNoteSubElement = AlphaTab.Model.NoteSubElement;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Phase 0 of the engine-host plan (Design, etc/ALPHATAB_ENGINE_HOST_PLAN.md): alphaTab's
    /// rendering engine driven directly, with no stock control. Proves offscreen that the
    /// Skia backend boots by itself, that a render on the calling thread yields one lazy
    /// partial per system whose pixels copy into a WPF bitmap, that one system can be
    /// repainted alone after a note's color changes (no re-layout), that the DPI factor
    /// multiplies the pixel size while the layout size stands, and that a width change
    /// re-lays out through ResizeRender. Set ZYLAFAUN_SPIKE_OUT to a folder to also get the
    /// composite PNG and a timings file.
    /// </summary>
    public class AlphaTabEngineHostSpikeTests
    {
        /// <summary>alphaTab's render hints are an interface; this is the plain record
        /// handed to <c>ScoreRenderer.Render</c> for a partial update.</summary>
        private sealed class PartialHints : AlphaTab.Rendering.RenderHints
        {
            public bool? ReuseViewport { get; set; }
            public double? FirstChangedMasterBar { get; set; }
        }

        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private readonly ITestOutputHelper _out;

        public AlphaTabEngineHostSpikeTests(ITestOutputHelper output) { _out = output; }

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

        private static (byte b, byte g, byte r, byte a) PixelAt(BitmapSource bmp, int x, int y)
        {
            var buf = new byte[4];
            bmp.CopyPixels(new Int32Rect(Math.Clamp(x, 0, bmp.PixelWidth - 1), Math.Clamp(y, 0, bmp.PixelHeight - 1), 1, 1), buf, 4, 0);
            return (buf[0], buf[1], buf[2], buf[3]);
        }

        private static void SetHighDpiFactor(double f)
        {
            var p = typeof(AlphaTab.Environment).GetProperty("HighDpiFactor", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(p);
            p!.SetValue(null, f);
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

        [Fact]
        public void Engine_RendersOffscreen_OneTilePerSystem_RepaintsOneSystemForColor_ScalesForDpi_Resizes()
        {
            RunOnStaThread(() =>
            {
                var log = new List<string>();
                void Log(string s) { log.Add(s); _out.WriteLine(s); }

                var measures = SampleMeasures(24, 2);
                var map = new NotationBuildMap();
                var score = CompositionToAlphaTab.Build(measures, new[] { 0, 1 }, "Spike", null, map);

                var settings = new AtSettings();
                settings.Display.Scale = 0.75;
                settings.Display.LayoutMode = AlphaTab.LayoutMode.Page;
                settings.Core.IncludeNoteBounds = true;
                settings.Core.EnableLazyLoading = true;

                SetHighDpiFactor(1.0);
                var sw = Stopwatch.StartNew();
                var renderer = new AtScoreRenderer(settings) { Width = 800 };
                Log($"renderer construction (backend + font boot): {sw.ElapsedMilliseconds} ms");

                var layoutArgs = new List<AtRenderArgs>();
                var painted = new List<(AtRenderArgs args, BitmapSource bmp)>();
                var errors = new List<Exception>();
                int layoutThread = -1, paintThread = -1, finishedThread = -1;
                double totalW = 0, totalH = 0;
                renderer.PartialLayoutFinished.On(a => { layoutThread = Thread.CurrentThread.ManagedThreadId; layoutArgs.Add(a); });
                renderer.PartialRenderFinished.On(a => { paintThread = Thread.CurrentThread.ManagedThreadId; painted.Add((a, ToBitmap(a))); });
                renderer.RenderFinished.On(a => { finishedThread = Thread.CurrentThread.ManagedThreadId; totalW = a.TotalWidth; totalH = a.TotalHeight; });
                renderer.Error.On(e => errors.Add(e));

                // 1. Layout: synchronous on the calling thread, one lazy partial per system
                //    (plus the score-info partials), nothing rasterized yet.
                sw.Restart();
                renderer.RenderScore(score, new List<double> { 0, 1 });
                long layoutMs = sw.ElapsedMilliseconds;
                Assert.Empty(errors);
                Assert.Equal(Thread.CurrentThread.ManagedThreadId, finishedThread);
                Assert.Equal(Thread.CurrentThread.ManagedThreadId, layoutThread);
                Assert.Empty(painted);
                var bl = renderer.BoundsLookup!;
                Assert.True(bl.IsFinished);
                var systemPartials = layoutArgs.Where(a => a.FirstMasterBarIndex >= 0).ToList();
                var otherPartials = layoutArgs.Where(a => a.FirstMasterBarIndex < 0).ToList();
                Assert.Equal(bl.StaffSystems.Count, systemPartials.Count);
                Log($"layout of 24 bars x 2 voices at width 800: {layoutMs} ms; {systemPartials.Count} system partials, {otherPartials.Count} other partials (heights {string.Join(",", otherPartials.Select(o => o.Height))}); total {totalW}x{totalH}");
                for (int i = 0; i < systemPartials.Count; i++)
                {
                    var sys = bl.StaffSystems[i];
                    Assert.Equal(sys.Bars[0].Index, systemPartials[i].FirstMasterBarIndex);
                    Log($"  system {i}: bounds Y {sys.RealBounds.Y:F1} H {sys.RealBounds.H:F1}; partial Y {systemPartials[i].Y:F1} H {systemPartials[i].Height:F1}");
                }

                // 2. Rasterize every partial on request; each arrives on the requesting thread.
                sw.Restart();
                foreach (var a in layoutArgs.ToList()) renderer.RenderResult(a.Id);
                long paintMs = sw.ElapsedMilliseconds;
                Assert.Empty(errors);
                Assert.Equal(layoutArgs.Count, painted.Count);
                Assert.Equal(Thread.CurrentThread.ManagedThreadId, paintThread);
                Log($"rasterizing all {painted.Count} partials: {paintMs} ms");
                foreach (var (a, bmp) in painted)
                {
                    Log($"  tile {a.Width:F2}x{a.Height:F2} at ({a.X:F1},{a.Y:F1}) -> {bmp.PixelWidth}x{bmp.PixelHeight} px");
                    Assert.True(Math.Abs(a.Width - bmp.PixelWidth) <= 1.0, $"tile width {a.Width} vs {bmp.PixelWidth} px");
                    Assert.True(Math.Abs(a.Height - bmp.PixelHeight) <= 1.0, $"tile height {a.Height} vs {bmp.PixelHeight} px");
                }

                // 3. Color: one note's style set, ONE system repainted by id, the notehead pixel
                //    turns teal, nothing re-laid out.
                var sys0 = bl.StaffSystems[0];
                var beat0 = sys0.Bars[0].Bars[0].Beats[0];
                var nb = beat0.Notes![0];
                var head = nb.NoteHeadBounds;
                var tile0Args = systemPartials[0];
                var tile0 = painted.First(p => ReferenceEquals(p.args, tile0Args)).bmp;
                int px = (int)Math.Round(head.X + head.W / 2 - tile0Args.X);
                int py = (int)Math.Round(head.Y + head.H / 2 - tile0Args.Y);
                var before = PixelAt(tile0, px, py);
                Log($"notehead centre pixel before: b{before.b} g{before.g} r{before.r} a{before.a} at ({px},{py}) in tile {tile0.PixelWidth}x{tile0.PixelHeight}; head bounds {head.X:F1},{head.Y:F1} {head.W:F1}x{head.H:F1}");
                Assert.True(before.a > 200 && before.r < 80, "the notehead centre should be an opaque dark pixel before coloring");

                var teal = new AtColor(0x02, 0xD1, 0xD4, 255);

                // 3a. FINDING: alphaTab copies Note.Style into the notehead glyph while laying
                //     out, so a style set after the layout and a plain repaint changes nothing.
                var style = new AtNoteStyle();
                style.Colors.Set(AtNoteSubElement.StandardNotationNoteHead, teal);
                style.Colors.Set(AtNoteSubElement.StandardNotationAccidentals, teal);
                nb.Note.Style = style;
                int layoutCountBefore = layoutArgs.Count;
                painted.Clear();
                renderer.RenderResult(tile0Args.Id);
                Assert.Single(painted);
                Assert.Equal(layoutCountBefore, layoutArgs.Count);
                var styleOnly = PixelAt(painted[0].bmp, px, py);
                Log($"style set + plain repaint: pixel b{styleOnly.b} g{styleOnly.g} r{styleOnly.r} (unchanged = the color lives in the laid-out glyph)");
                Assert.True(styleOnly.r < 80 && styleOnly.g < 80, "a plain repaint must not pick up a post-layout style (documents the engine's behaviour)");

                // 3b. The retained glyph's override set directly, then ONE system repainted.
                painted.Clear();
                sw.Restart();
                bool reached = EngravedNoteRecolor.TryApply(renderer, nb.Note, teal);
                renderer.RenderResult(tile0Args.Id);
                long repaintMs = sw.ElapsedMilliseconds;
                Assert.True(reached, "the retained notehead glyph must be reachable");
                Assert.Empty(errors);
                Assert.Single(painted);
                Assert.Equal(layoutCountBefore, layoutArgs.Count); // still no re-layout
                var after = PixelAt(painted[0].bmp, px, py);
                Log($"glyph override + one-system repaint ({repaintMs} ms): pixel b{after.b} g{after.g} r{after.r} a{after.a}");
                Assert.True(after.g > 150 && after.b > 150 && after.r < 80, "the notehead centre should now be teal");

                // 3c. The engine's own partial path: Render with FirstChangedMasterBar re-lays
                //     out from that bar's system to the end and re-registers the earlier
                //     systems unchanged. Color a note in the LAST system through its style.
                var sysLast = bl.StaffSystems[bl.StaffSystems.Count - 1];
                var nbLast = sysLast.Bars[0].Bars[0].Beats[0].Notes![0];
                var styleLast = new AtNoteStyle();
                styleLast.Colors.Set(AtNoteSubElement.StandardNotationNoteHead, teal);
                nbLast.Note.Style = styleLast;
                int lastBarIndex = (int)sysLast.Bars[0].Index;
                layoutArgs.Clear(); painted.Clear();
                sw.Restart();
                renderer.Render(new PartialHints { FirstChangedMasterBar = lastBarIndex, ReuseViewport = true });
                long partialMs = sw.ElapsedMilliseconds;
                Assert.Empty(errors);
                var bl3 = renderer.BoundsLookup!;
                Assert.True(bl3.IsFinished);
                var reEmitted = layoutArgs.Where(a => a.FirstMasterBarIndex >= 0).ToList();
                Log($"partial update from bar {lastBarIndex + 1}: {partialMs} ms; {reEmitted.Count} system partials re-emitted, ids of the first {systemPartials.Count - 1} unchanged: {Enumerable.Range(0, systemPartials.Count - 1).All(i => reEmitted[i].Id == systemPartials[i].Id)}; last id changed: {reEmitted[^1].Id != systemPartials[^1].Id}");
                var lastArgs = reEmitted[^1];
                var sysLast3 = bl3.StaffSystems[bl3.StaffSystems.Count - 1];
                var headLast = sysLast3.Bars[0].Bars[0].Beats[0].Notes![0].NoteHeadBounds;
                painted.Clear();
                renderer.RenderResult(lastArgs.Id);
                Assert.Single(painted);
                var afterLast = PixelAt(painted[0].bmp, (int)Math.Round(headLast.X + headLast.W / 2 - lastArgs.X), (int)Math.Round(headLast.Y + headLast.H / 2 - lastArgs.Y));
                Log($"last-system notehead after partial update: b{afterLast.b} g{afterLast.g} r{afterLast.r}");
                Assert.True(afterLast.g > 150 && afterLast.b > 150 && afterLast.r < 80, "the partial update must engrave the new style");
                systemPartials = reEmitted;

                // 4. DPI: the pixel size doubles, the layout size (args) does not.
                SetHighDpiFactor(2.0);
                painted.Clear();
                renderer.RenderResult(tile0Args.Id);
                Assert.Single(painted);
                Log($"at DPI factor 2: args {tile0Args.Width}x{tile0Args.Height}, pixels {painted[0].bmp.PixelWidth}x{painted[0].bmp.PixelHeight}");
                Assert.True(Math.Abs(tile0Args.Width * 2 - painted[0].bmp.PixelWidth) <= 2.0, "pixel width should be twice the layout width");
                Assert.True(Math.Abs(tile0Args.Height * 2 - painted[0].bmp.PixelHeight) <= 2.0, "pixel height should be twice the layout height");
                SetHighDpiFactor(1.0);

                // 5. Composite PNG of the whole page for the eye (optional).
                string? outDir = System.Environment.GetEnvironmentVariable("ZYLAFAUN_SPIKE_OUT");
                if (!string.IsNullOrEmpty(outDir))
                {
                    painted.Clear();
                    foreach (var a in layoutArgs.ToList()) renderer.RenderResult(a.Id);
                    var dv = new DrawingVisual();
                    using (var dc = dv.RenderOpen())
                    {
                        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, totalW, totalH));
                        foreach (var (a, bmp) in painted)
                            dc.DrawImage(bmp, new Rect(a.X, a.Y, a.Width, a.Height));
                    }
                    var rtb = new RenderTargetBitmap((int)Math.Ceiling(totalW), (int)Math.Ceiling(totalH), 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(dv);
                    Directory.CreateDirectory(outDir);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(rtb));
                    using (var fs = File.Create(Path.Combine(outDir, "spike-page.png"))) enc.Save(fs);
                    Log($"composite written to {Path.Combine(outDir, "spike-page.png")}");
                }

                // 6. Resize: a narrower width re-lays out through ResizeRender (more systems).
                layoutArgs.Clear();
                painted.Clear();
                renderer.Width = 500;
                sw.Restart();
                renderer.ResizeRender();
                long resizeMs = sw.ElapsedMilliseconds;
                Assert.Empty(errors);
                var bl2 = renderer.BoundsLookup!;
                Assert.True(bl2.IsFinished);
                int systems2 = layoutArgs.Count(a => a.FirstMasterBarIndex >= 0);
                Log($"resize to width 500: {resizeMs} ms, {systems2} systems (was {systemPartials.Count})");
                Assert.True(systems2 > systemPartials.Count);
                Assert.Equal(bl2.StaffSystems.Count, systems2);

                // 7. A fresh full render of a bigger piece, for the per-bar cost on this path.
                var big = SampleMeasures(256, 2);
                var bigScore = CompositionToAlphaTab.Build(big, new[] { 0, 1 }, "Big", null, new NotationBuildMap());
                layoutArgs.Clear(); painted.Clear();
                renderer.Width = 800;
                sw.Restart();
                renderer.RenderScore(bigScore, new List<double> { 0, 1 });
                long bigLayout = sw.ElapsedMilliseconds;
                sw.Restart();
                foreach (var a in layoutArgs.ToList()) renderer.RenderResult(a.Id);
                long bigPaint = sw.ElapsedMilliseconds;
                Assert.Empty(errors);
                Log($"256 bars x 2 voices: layout {bigLayout} ms, rasterize all {painted.Count} partials {bigPaint} ms");

                if (!string.IsNullOrEmpty(outDir))
                    File.WriteAllLines(Path.Combine(outDir, "spike-timings.txt"), log);

                renderer.Destroy();
            });
        }
    }
}

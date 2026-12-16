using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Notation;
using AtImageBridge = AlphaTab.Platform.Skia.AlphaSkiaBridge.AlphaSkiaImage;
using AtRenderArgs = AlphaTab.Rendering.RenderFinishedEventArgs;
using AtScoreRenderer = AlphaTab.Rendering.ScoreRenderer;
using AtSettings = AlphaTab.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D552: a picture of the clefs the program chooses, for a session to look at. Does
    /// nothing unless CLEF_PICTURE_OUT names a folder; then draws Beethoven's Fourth, first
    /// movement (from the symphony corpus), its low parts, over the bars CLEF_PICTURE_BARS
    /// names ("1-12,105-140" by default), one PNG per range.
    /// </summary>
    public class AutomaticClefsPictureProbe
    {
        [Fact]
        public void Writes_pictures_of_the_chosen_clefs()
        {
            string? outDir = Environment.GetEnvironmentVariable("CLEF_PICTURE_OUT");
            // CLEF_PICTURE_FILE names another MIDI file, all of whose parts are drawn (with
            // two flats, as for the Beethoven); without it, Beethoven's Fourth, its low parts.
            string? other = Environment.GetEnvironmentVariable("CLEF_PICTURE_FILE");
            string path = string.IsNullOrEmpty(other) ? @"E:\ZylaphonX\SymphonyMIDI\Annotated\Beethoven\Beethoven_Sym4_Op60_mvt1.mid" : other;
            if (string.IsNullOrEmpty(outDir) || !File.Exists(path)) return;
            string ranges = Environment.GetEnvironmentVariable("CLEF_PICTURE_BARS") ?? "1-12,105-140";

            Exception? error = null;
            var t = new Thread(() =>
            {
                try { Draw(path, outDir, ranges); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        /// <summary>
        /// D552 second amendment: the piece for the sixth check of audition row 0gt3, written
        /// as a composition file he opens. Does nothing unless CLEF_AUDIT_FILE_OUT names a
        /// folder; then writes "Clef check 6 (date).zycomp" there: a Violoncello and a
        /// "Voice 1" set up in the bass clef with the same notes (two low bars, six high
        /// bars, four low bars) and a Flute set up in the treble clef. The file is opened
        /// again and the clefs chosen from it are written to the test's output; where
        /// CLEF_PICTURE_OUT names a folder too, a picture of the opened file goes there.
        /// </summary>
        [Fact]
        public void Writes_the_piece_for_the_named_clef_check()
        {
            string? fileDir = Environment.GetEnvironmentVariable("CLEF_AUDIT_FILE_OUT");
            if (string.IsNullOrEmpty(fileDir)) return;
            string? pictureDir = Environment.GetEnvironmentVariable("CLEF_PICTURE_OUT");

            const ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            int[] low = { 48, 50, 52, 53 }, high = { 67, 69, 71, 72 };
            int[][] lines = { low, low, high, high, high, high, high, high, low, low, low, low };
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: lines.Length) { Title = "Clef check 6" };
            var setUp = new (string Name, ClefType Clef, int Program, int Shift)[]
            {
                ("Flute", ClefType.TrebleG, 74, 24),
                ("Voice 1", ClefType.BassF, 53, 0),
                ("Violoncello", ClefType.BassF, 43, 0),
            };
            int midiChannel = 1;
            foreach (var (name, clef, program, _) in setUp)
            {
                var entry = comp.ChannelResources.Add(new ChannelResource
                {
                    Name = name, ClefType = clef, MidiChannel = midiChannel++, MidiProgram = program,
                });
                comp.SketchForm.ChannelInstantiations.Add(entry.Id);
            }
            comp.SyncSurfaceChannelsToInstantiations();
            foreach (var (name, _, _, shift) in setUp)
            {
                int channel = comp.ChannelMetadata.Values.Single(m => m.IsSurface && m.Name == name).ChannelIndex;
                for (int i = 0; i < lines.Length; i++)
                    for (int b = 0; b < lines[i].Length; b++)
                        comp.Measures[i].GetChannelBar(channel)!
                            .AddEvent(new ZyNote((ulong)b * q, q, lines[i][b] + shift, 80, channel, EventSourceKind.User), comp);
            }

            Directory.CreateDirectory(fileDir);
            string path = Path.Combine(fileDir, $"Clef check 6 {DateTime.Now:yyyy-MM-dd}.zycomp");
            Zylafaun.Services.Serialization.CompositionFileService.Save(comp, path, storeDerivedAnnotations: false);

            var opened = Zylafaun.Services.Serialization.CompositionFileService.Load(path).Composition;
            var parts = opened.ChannelMetadata.Values.Where(m => m.IsSurface)
                .OrderBy(m => m.ScoreOrder ?? 0).ThenBy(m => m.ChannelIndex).ToList();
            foreach (var part in parts)
            {
                var clefs = new StaffClefs(opened.Measures, part.ChannelIndex, part);
                var bars = opened.Measures.Select(m => clefs.At(m.StartTime)).ToList();
                var changes = new List<string>();
                for (int b = 0; b < bars.Count; b++)
                    if (b == 0 || bars[b] != bars[b - 1]) changes.Add($"bar {b + 1}: {bars[b]}");
                _out.WriteLine($"{part.Name,-12} set up in {BarSignatures.MetadataClefOf(part),-8} | {string.Join(", ", changes)}");
            }
            _out.WriteLine(path);

            if (string.IsNullOrEmpty(pictureDir)) return;
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    Directory.CreateDirectory(pictureDir);
                    DrawParts(opened, parts, StaffLetterMap.ForKey(new KeySignature(0, "Major")),
                        $"1-{lines.Length}", pictureDir, "clef-check-6-bars");
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private readonly Xunit.Abstractions.ITestOutputHelper _out;
        public AutomaticClefsPictureProbe(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

        private static void Draw(string path, string outDir, string ranges)
        {
            Directory.CreateDirectory(outDir);
            if (path.EndsWith(".zycomp", StringComparison.OrdinalIgnoreCase))
            {
                // A composition file (D552 fourth amendment): every voice, in score order, with
                // no key signature.
                var piece = Zylafaun.Services.Serialization.CompositionFileService.Load(path).Composition;
                var voices = piece.ChannelMetadata.Values.Where(m => m.IsSurface && m.ChannelKind == ChannelKind.MetricPitchSurface)
                    .OrderBy(m => m.ScoreOrder ?? 0).ThenBy(m => m.ChannelIndex).ToList();
                DrawParts(piece, voices, StaffLetterMap.ForKey(new KeySignature(0, "Major")), ranges, outDir,
                    Path.GetFileNameWithoutExtension(path) + "-bars");
                return;
            }
            var comp = MidiFileImporter.Import(path).Composition;
            bool beethoven = path.Contains("Beethoven_Sym4_Op60_mvt1");
            var parts = comp.ChannelMetadata.Values
                .Where(m => m.IsSurface && (!beethoven || m.Name.StartsWith("Fagotto") || m.Name.StartsWith("Corno")
                    || m.Name is "Viola" or "Violoncello" or "Basso"))
                .OrderBy(m => m.ChannelIndex).ToList();
            DrawParts(comp, parts, StaffLetterMap.ForKey(new KeySignature(10, "Major")), ranges, outDir,
                beethoven ? "clefs-bars" : Path.GetFileNameWithoutExtension(path) + "-bars");
        }

        /// <summary>One PNG per range of bars: the parts' staves in the clefs <see cref="StaffClefs"/> gives them.</summary>
        private static void DrawParts(Composition comp, List<ChannelMetadata> parts, StaffLetterMap letters,
            string ranges, string outDir, string filePrefix)
        {
            var clefs = parts.ToDictionary(m => m.ChannelIndex, m => new StaffClefs(comp.Measures, m.ChannelIndex, m));

            foreach (var range in ranges.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var ends = range.Split('-');
                int from = int.Parse(ends[0]), to = int.Parse(ends[^1]);
                var measures = comp.Measures.Skip(from - 1).Take(to - from + 1).ToList();
                var score = CompositionToAlphaTab.Build(measures, parts.Select(p => p.ChannelIndex).ToList(), $"Bars {from} to {to}",
                    ch => parts.First(p => p.ChannelIndex == ch).Name, null, (ch, m) => letters,
                    clefForBar: (ch, m) => clefs[ch].At(m.StartTime));

                var settings = new AtSettings();
                settings.Display.Scale = 0.9;
                settings.Display.LayoutMode = AlphaTab.LayoutMode.Page;
                var renderer = new AtScoreRenderer(settings) { Width = 1800 };
                var partials = new List<AtRenderArgs>();
                var painted = new List<(AtRenderArgs args, BitmapSource bmp)>();
                renderer.PartialLayoutFinished.On(a => partials.Add(a));
                renderer.PartialRenderFinished.On(a => painted.Add((a, ToBitmap(a))));
                var errors = new List<Exception>();
                renderer.Error.On(e => errors.Add(e));
                renderer.RenderScore(score, Enumerable.Range(0, parts.Count).Select(i => (double)i).ToList());
                foreach (var a in partials.ToList()) renderer.RenderResult(a.Id);
                if (errors.Count > 0) throw errors[0];
                SaveComposite(painted, Path.Combine(outDir, $"{filePrefix}-{from}-{to}.png"));
            }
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

        private static void SaveComposite(List<(AtRenderArgs args, BitmapSource bmp)> painted, string path)
        {
            int width = (int)Math.Ceiling(painted.Max(p => p.args.X + p.bmp.PixelWidth));
            int height = (int)Math.Ceiling(painted.Max(p => p.args.Y + p.bmp.PixelHeight));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
                foreach (var (args, bmp) in painted)
                    dc.DrawImage(bmp, new Rect(args.X, args.Y, bmp.PixelWidth, bmp.PixelHeight));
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

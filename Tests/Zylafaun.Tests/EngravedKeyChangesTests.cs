using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D399 seventh amendment (2026-12-12; his report: a key put Before the clicked note "is
    /// supposed to set the place where the key signature is to be shown and to begin to be applied.
    /// It does not."): in the Notation a key or mode that changes inside a measure is drawn before
    /// the note it changes at, the notes from there read in it, and the next measure does not draw
    /// the change again. Set ZYLAFAUN_SPIKE_OUT to a folder for pictures.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class EngravedKeyChangesTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private readonly ITestOutputHelper _out;
        public EngravedKeyChangesTests(ITestOutputHelper output) => _out = output;

        // Two staves, four measures of 4/4: quarters above (G A B C, then F), whole notes below.
        private static Composition Piece()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            foreach (var m in comp.Measures)
            {
                int[] line = { 65, 67, 70, 66 };      // F, G, B flat, F sharp
                for (int b = 0; b < 4; b++)
                    m.GetChannelBar(1)!.AddEvent(new ZyNote((ulong)b * Q, Q, line[b], channel: 1), comp);
                m.GetChannelBar(2)!.AddEvent(new ZyNote(0, 4 * Q, 60, channel: 2), comp);
            }
            return comp;
        }

        private static void SetKey(Composition comp, int measure, int beat, KeySignature key, int channel = 1)
        {
            var result = BarSignatureEditor.Apply(comp, channel, measure,
                new BarSignatureEdit(null, true, key, null, KeyAllStaves: false, KeyOffset: (ulong)beat * Q));
            Assert.True(result.KeyChanged, result.Summary);
        }

        private void WithNotation(Composition composition, string picture, Action<NotationView, AlphaTabEngineHost> body)
        {
            var vm = new PianoRollViewModel { Composition = composition };
            var view = new NotationView();
            var host = (AlphaTabEngineHost)view.FindName("NotationHost");
            Exception? engineError = null;
            host.Error += (_, ex) => engineError = ex;
            void Layout() { view.Measure(new Size(1000, 620)); view.Arrange(new Rect(0, 0, 1000, 620)); view.UpdateLayout(); }
            try
            {
                Layout();
                view.LoadFromPianoRoll(vm);
                bool landed = NotationSpanLaneTests.PumpUntil(() => { Layout(); return engineError != null || (host.Bounds != null && view.IsDrawn && host.IsSettled); }, 20000);
                Assert.Null(engineError);
                Assert.True(landed, "the composition should be laid out");
                Picture(view, picture);
                body(view, host);
                Assert.Null(engineError);
            }
            finally { view.Shutdown(); }
        }

        private static void Picture(NotationView view, string name)
        {
            string? folder = Environment.GetEnvironmentVariable("ZYLAFAUN_SPIKE_OUT");
            if (string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            view.UpdateLayout();
            var bitmap = new RenderTargetBitmap(2000, 1240, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(view);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(folder, name + ".png"));
            encoder.Save(file);
        }

        [Fact]
        public void TheEngineCanBeExtended()
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                CompositionToAlphaTab.Build(Piece().Measures.ToList(), new[] { 1 });
                Assert.Null(EngravedKeyChanges.InstallError);
                Assert.True(EngravedKeyChanges.IsInstalled);
            });
        }

        [Fact]
        public void AKeyBeforeANote_IsDrawnThere_AndTheNextMeasureDrawsNone()
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var comp = Piece();
                SetKey(comp, 2, 2, new KeySignature(2, "Major"));    // D major before the third note of measure 2
                WithNotation(comp, "key-inside-sharps", (view, host) =>
                {
                    var bars = host.Bounds!.StaffSystems.SelectMany(s => s.Bars).OrderBy(b => b.Index).ToList();
                    var second = bars[1].Bars.First(b => (int)b.Bar.Staff.Track.Index == 0);
                    var (beat, change) = Assert.Single(EngravedKeyChanges.In(second.Bar));
                    Assert.Equal(2, change.Fifths);
                    Assert.Equal(2, (int)beat.Index);
                    Assert.True(change.Width > 10, "the two sharps take room");
                    foreach (var b in second.Beats)
                        _out.WriteLine($"beat {b.Beat.Index}: real {b.RealBounds.X:0.0} w {b.RealBounds.W:0.0}, visual {b.VisualBounds.X:0.0} w {b.VisualBounds.W:0.0}, on notes {b.OnNotesX:0.0}");
                    _out.WriteLine($"lead {change.Lead:0.0}, width {change.Width:0.0}");
                    // The bar's own key at its start is untouched, and the next bar stands in the
                    // new one and draws no signature at its bar line.
                    Assert.Equal(0, (int)second.Bar.KeySignature);
                    var third = bars[2].Bars.First(b => (int)b.Bar.Staff.Track.Index == 0).Bar;
                    Assert.Equal(2, (int)third.KeySignature);
                    Assert.Null(EngravedModeLetters.DrawnPlaceOf(third));

                    // The left button held on the two sharps: the key's name above the staff.
                    var lines = second.VisualBounds;
                    var third3 = second.Beats.First(b => ReferenceEquals(b.Beat, beat));
                    var on = new Point(third3.RealBounds.X + change.Lead + change.Width / 2, lines.Y + lines.H / 2);
                    var begin = typeof(NotationView).GetMethod("BeginSignatureHoldAt", Any)!;
                    var end = typeof(NotationView).GetMethod("EndSignatureHold", Any)!;
                    Assert.Same(second.Bar, view.KeySignatureAt(on));
                    Assert.Null(view.KeySignatureAt(new Point(third3.OnNotesX + 2, on.Y)));   // on the note itself
                    Assert.True((bool)begin.Invoke(view, new object[] { on })!);
                    Assert.Equal("D Major", view.ShownKeyName);
                    end.Invoke(view, null);
                    Assert.Null(view.ShownKeyName);
                });
            });
        }

        /// <summary>The notes after the change read in the new key: F sharp needs no sign under two
        /// sharps, F natural in the next measure does; before the change the old key's signs stand.</summary>
        [Fact]
        public void TheNotesFromThereRead_InTheNewKey()
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var comp = Piece();
                SetKey(comp, 2, 2, new KeySignature(2, "Major"));
                WithNotation(comp, "key-inside-signs", (view, host) =>
                {
                    var renderer = RendererOf(host);
                    var staff = host.Bounds!.StaffSystems.SelectMany(s => s.Bars).OrderBy(b => b.Index)
                        .Select(b => b.Bars.First(x => (int)x.Bar.Staff.Track.Index == 0).Bar).ToList();
                    Assert.Equal(new[] { "", "", "Flat", "Flat" }, SignsIn(renderer, staff[0]));      // F G B♭ G♭ in C
                    Assert.Equal(new[] { "", "", "Flat", "" }, SignsIn(renderer, staff[1]));          // F G | B♭ F♯ in D
                    Assert.Equal(new[] { "Natural", "", "Flat", "Sharp" }, SignsIn(renderer, staff[2]));
                });
            });
        }

        private static AlphaTab.Rendering.ScoreRenderer RendererOf(AlphaTabEngineHost host)
        {
            var engine = typeof(AlphaTabEngineHost).GetField("_engine", Any)!.GetValue(host)!;
            return (AlphaTab.Rendering.ScoreRenderer)engine.GetType().GetField("_renderer", Any)!.GetValue(engine)!;
        }

        // The accidental the engine draws at each beat of a bar, by its name; "" where none.
        private static string[] SignsIn(AlphaTab.Rendering.ScoreRenderer renderer, AlphaTab.Model.Bar bar)
        {
            var barRenderer = EngravedModeLetters.RendererFor(renderer, bar)!;
            return bar.Voices[0].Beats.Select(beat =>
            {
                var container = barRenderer.GetType().GetMethod("GetBeatContainer", Any)!.Invoke(barRenderer, new object[] { beat })!;
                var pre = container.GetType().GetProperty("PreNotes", Any)!.GetValue(container)!;
                var group = pre.GetType().GetProperty("Accidentals", Any)?.GetValue(pre);
                if (group?.GetType().GetProperty("Glyphs", Any)?.GetValue(group) is not System.Collections.IEnumerable glyphs) return "";
                foreach (var g in glyphs)
                    return (g.GetType().GetProperty("Symbol", Any)!.GetValue(g)!.ToString() ?? "?").Replace("Accidental", "");
                return "";
            }).ToArray();
        }

        /// <summary>Each staff's changes are its own. One with no note or rest after it in the
        /// measure is drawn at the next measure, as before.</summary>
        [Fact]
        public void AChangeWithNoNoteAfterIt_IsDrawnAtTheNextMeasure()
        {
            var comp = Piece();
            // On the lower staff, whose one note holds the whole measure.
            comp.Measures[1].GetChannelBar(2)!.AddEvent(new ZyKeySignature(new KeySignature(2, "Major"))
                { StartTime = 2 * Q, AbsoluteStartTime = comp.Measures[1].StartTime + 2 * Q }, comp);
            var changes = KeyChangesInMeasure.Of(comp, 2, comp.Measures[1]);
            Assert.Equal(2 * Q, Assert.Single(changes).Offset);
            Assert.Equal(2, changes[0].Letters.Signature);
            Assert.Empty(KeyChangesInMeasure.Of(comp, 1, comp.Measures[1]));

            StaffLetterMap At(int ch, Measure m) => StaffLetterMap.Resolve(comp, ch, m.StartTime);
            IReadOnlyList<KeyChangeInMeasure> Inside(int ch, Measure m) => KeyChangesInMeasure.Of(comp, ch, m);
            var score = CompositionToAlphaTab.Build(comp.Measures.ToList(), new[] { 1, 2 }, lettersForBar: At, keyChangesInBar: Inside);
            Assert.Empty(EngravedKeyChanges.In(score.Tracks[1].Staves[0].Bars[1]));
            Assert.Equal(2, (int)score.Tracks[1].Staves[0].Bars[2].KeySignature);
            Assert.False(EngravedKeyChanges.IsTouched(score.Tracks[1].Staves[0].Bars[2]));

            // A page ending after that measure still shows it as a courtesy; one whose change was
            // drawn inside the last measure does not.
            Assert.True(CompositionToAlphaTab.NeedsCourtesy(comp.Measures[1], comp.Measures[2], new[] { 1, 2 }, At, Inside));
            var drawn = Piece();
            SetKey(drawn, 2, 2, new KeySignature(2, "Major"));
            Assert.False(CompositionToAlphaTab.NeedsCourtesy(drawn.Measures[1], drawn.Measures[2], new[] { 1, 2 },
                (ch, m) => StaffLetterMap.Resolve(drawn, ch, m.StartTime), (ch, m) => KeyChangesInMeasure.Of(drawn, ch, m)));
        }

        [Theory]
        [InlineData("mode", "Dorian")]
        [InlineData("flats", "Minor")]
        public void ItIsDrawn_ForAModeAndForFlats(string picture, string mode)
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var comp = Piece();
                SetKey(comp, 1, 0, new KeySignature(4, "Major"));    // E major from the start
                if (IdiomSignature.IsLetteredMode(mode))
                    comp.Measures[1].GetChannelBar(1)!.AddEvent(new ZyKeySignature(new KeySignature(2, mode)) { StartTime = Q, AbsoluteStartTime = comp.Measures[1].StartTime + Q }, comp);
                else SetKey(comp, 2, 1, new KeySignature(0, mode));
                SetKey(comp, 4, 2, new KeySignature(0, "Major"));    // C major before the third note of measure 4
                WithNotation(comp, "key-inside-" + picture, (view, host) =>
                {
                    var bars = host.Bounds!.StaffSystems.SelectMany(s => s.Bars).OrderBy(b => b.Index).ToList();
                    var second = bars[1].Bars.First(b => (int)b.Bar.Staff.Track.Index == 0);
                    var (_, change) = Assert.Single(EngravedKeyChanges.In(second.Bar));
                    Assert.Equal(IdiomSignature.IsLetteredMode(mode), change.Mark != null);
                    Assert.True(change.Width > 10);
                });
            });
        }

        /// <summary>On his own piece, where it is found: a mode set at the half measure of measure 6,
        /// the one point in its first eight measures where every staff has a note beginning.</summary>
        [Fact]
        public void OnHisPiece_AModeInsideMeasureSix_IsDrawnOnEveryStaff()
        {
            const string path = @"E:\ZylaphonX\ZyComps\Aeolian and Ionian 2026-12-04\ByLengthPitchTogether Ionian seed 1.zycomp";
            if (!File.Exists(path)) return;
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var comp = Services.Serialization.CompositionFileService.Load(path).Composition;
                var staves = BarSignatureEditor.PitchedStaves(comp);
                var measure = comp.Measures[5];
                if (staves.Any(ch => measure.GetChannelBar(ch)?.Events.Any(e => e is ZyNote && e.StartTime == 2 * Q) != true)) return;
                var result = BarSignatureEditor.Apply(comp, staves[0], 6,
                    new BarSignatureEdit(null, true, new KeySignature(7, "Dorian"), null, KeyOffset: 2 * Q));
                Assert.True(result.KeyChanged, result.Summary);
                WithNotation(comp, "key-inside-his-piece", (view, host) =>
                {
                    var bar = host.Bounds!.StaffSystems.SelectMany(s => s.Bars).First(b => (int)b.Index == 5);
                    Assert.Equal(staves.Count, bar.Bars.Count);
                    Assert.All(bar.Bars, b => Assert.Equal("D", Assert.Single(EngravedKeyChanges.In(b.Bar)).Change.Mark!.Letter));
                });
            });
        }
    }
}

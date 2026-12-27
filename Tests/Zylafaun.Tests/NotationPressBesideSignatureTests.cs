using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using AtBarBounds = AlphaTab.Rendering.Utils.BarBounds;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report of 2026-12-26 (piece 271, the Notation at 75%): a click on the note on the first
    /// beat of a measure that shows a mode's symbol did not select the note but showed the mode's
    /// name, "not always, but nearly always". The room of a drawn signature was kept in the
    /// engraver's own units, and a press is in the units of the drawing, which are those times the
    /// Size slider: under 100% the room was read too wide and too far right, over the note. At
    /// every size a press on a notehead is the note's, and the signature answers where it is drawn.
    /// Set ZYLAFAUN_SPIKE_OUT to a folder for pictures.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class NotationPressBesideSignatureTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private readonly ITestOutputHelper _out;
        public NotationPressBesideSignatureTests(ITestOutputHelper output) => _out = output;

        // Two staves, sixteen measures of 4/4, so that several lines begin with the signature.
        private static Composition Piece()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 16);
            foreach (var m in comp.Measures)
            {
                int[] line = { 65, 67, 69, 72 };
                for (int b = 0; b < 4; b++)
                    m.GetChannelBar(1)!.AddEvent(new ZyNote((ulong)b * Q, Q, line[b], channel: 1), comp);
                m.GetChannelBar(2)!.AddEvent(new ZyNote(0, 4 * Q, 60, channel: 2), comp);
            }
            return comp;
        }

        private static bool Press(NotationView view, Point at)
        {
            bool taken = (bool)typeof(NotationView).GetMethod("BeginSignatureHoldAt", Any)!.Invoke(view, new object[] { at })!;
            typeof(NotationView).GetMethod("EndSignatureHold", Any)!.Invoke(view, null);
            return taken;
        }

        private void WithNotation(Composition composition, double size, Action<NotationView, AlphaTabEngineHost> body)
        {
            var vm = new PianoRollViewModel { Composition = composition };
            var view = new NotationView();
            ((ZySlider)view.FindName("ScaleSlider")).Value = size;
            var host = (AlphaTabEngineHost)view.FindName("NotationHost");
            Exception? engineError = null;
            host.Error += (_, ex) => engineError = ex;
            void Layout() { view.Measure(new Size(1000, 620)); view.Arrange(new Rect(0, 0, 1000, 620)); view.UpdateLayout(); }
            try
            {
                Layout();
                view.LoadFromPianoRoll(vm);
                Assert.True(NotationSpanLaneTests.PumpUntil(() => { Layout(); return engineError != null || (host.Bounds != null && view.IsDrawn && host.IsSettled); }, 20000),
                    "the composition should be laid out");
                Assert.Null(engineError);
                body(view, host);
                Assert.Null(engineError);
            }
            finally { view.Shutdown(); }
        }

        // Every staff's first bar in every line that draws a signature at its start.
        private static List<AtBarBounds> LineStarts(AlphaTabEngineHost host)
            => host.Bounds!.StaffSystems.Where(s => s?.Bars != null && s.Bars.Count > 0)
                .SelectMany(s => s.Bars[0].Bars)
                .Where(b => b?.Bar != null && EngravedModeLetters.DrawnPlaceOf(b.Bar) != null)
                .ToList();

        // The room the view reads the signature in: the leftmost and rightmost place on the
        // staff's middle where a press is taken for it.
        private static (double Left, double Right) RoomRead(NotationView view, AtBarBounds staffBar)
        {
            var lines = staffBar.VisualBounds;
            double middle = lines.Y + lines.H / 2, left = double.NaN, right = double.NaN;
            for (double x = lines.X; x <= lines.X + lines.W; x += 0.5)
            {
                if (view.KeySignatureAt(new Point(x, middle)) == null) continue;
                if (double.IsNaN(left)) left = x;
                right = x;
            }
            return (left, right);
        }

        private void CheckEveryLineStart(NotationView view, AlphaTabEngineHost host, double size)
        {
            var starts = LineStarts(host);
            Assert.NotEmpty(starts);
            int notes = 0, taken = 0;
            foreach (var staffBar in starts)
            {
                var lines = staffBar.VisualBounds;
                var first = staffBar.Beats.OrderBy(b => b.RealBounds.X).First();
                var (left, right) = RoomRead(view, staffBar);
                Assert.False(double.IsNaN(left), "the signature answers a press somewhere");
                string where = $"size {size:0.00}, bar {(int)staffBar.Bar.Index + 1}, staff {(int)staffBar.Bar.Staff.Track.Index + 1}: " +
                    $"room {left - lines.X:0.0} to {right - lines.X:0.0}, first beat from {first.RealBounds.X - lines.X:0.0}";
                foreach (var note in first.Notes ?? new List<AlphaTab.Rendering.Utils.NoteBounds>())
                {
                    var head = note.NoteHeadBounds;
                    notes++;
                    var centre = new Point(head.X + head.W / 2, head.Y + head.H / 2);
                    bool wrong = Press(view, centre)
                        || Press(view, new Point(head.X + 0.5, centre.Y)) || Press(view, new Point(head.X + head.W - 0.5, centre.Y));
                    if (wrong) taken++;
                    where += $", notehead {head.X - lines.X:0.0} to {head.X + head.W - lines.X:0.0}{(wrong ? "  TAKEN FOR THE SIGNATURE" : "")}";
                }
                _out.WriteLine(where);
                Assert.True(right <= first.RealBounds.X + 1, "the signature's room ends before the first beat begins; " + where);
            }
            Assert.True(notes > 0, "a line should begin with a note");
            Assert.Equal(0, taken);
        }

        [Theory]
        [InlineData(0.35)]
        [InlineData(0.50)]
        [InlineData(0.75)]
        [InlineData(1.00)]
        [InlineData(1.25)]
        public void APressOnTheNoteAfterAModesSymbol_IsTheNotes_AtEverySize(double size)
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var comp = Piece();
                Assert.True(GeneratedPieceMode.PutOnEveryStaff(comp, new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic)) > 0);
                WithNotation(comp, size, (view, host) =>
                {
                    Picture(view, host, $"press-mode-{size * 100:0}.png");
                    CheckEveryLineStart(view, host, size);
                });
            });
        }

        [Theory]
        [InlineData(0.50)]
        [InlineData(0.75)]
        [InlineData(1.25)]
        public void APressOnTheNoteAfterSharps_IsTheNotes_AtEverySize(double size)
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var comp = Piece();
                foreach (int staff in BarSignatureEditor.PitchedStaves(comp))
                    BarSignatureEditor.Apply(comp, staff, 1, new BarSignatureEdit(null, true, new KeySignature(4, "Major"), null));
                WithNotation(comp, size, (view, host) =>
                {
                    Picture(view, host, $"press-sharps-{size * 100:0}.png");
                    CheckEveryLineStart(view, host, size);
                });
            });
        }

        /// <summary>A signature drawn inside a measure (D399 seventh amendment), before the note it
        /// changes at: the same at every size.</summary>
        [Theory]
        [InlineData(0.50)]
        [InlineData(0.75)]
        [InlineData(1.25)]
        public void APressOnTheNoteAfterASignatureInsideAMeasure_IsTheNotes_AtEverySize(double size)
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var comp = Piece();
                var result = BarSignatureEditor.Apply(comp, 1, 2,
                    new BarSignatureEdit(null, true, new KeySignature(2, "Major"), null, KeyAllStaves: false, KeyOffset: 2 * Q));
                Assert.True(result.KeyChanged, result.Summary);
                WithNotation(comp, size, (view, host) =>
                {
                    Picture(view, host, $"press-inside-{size * 100:0}.png");
                    var second = host.Bounds!.StaffSystems.SelectMany(s => s.Bars).First(b => (int)b.Index == 1)
                        .Bars.First(b => (int)b.Bar.Staff.Track.Index == 0);
                    var (beat, _) = Assert.Single(EngravedKeyChanges.In(second.Bar));
                    var changed = second.Beats.First(b => ReferenceEquals(b.Beat, beat));
                    var before = second.Beats.First(b => (int)b.Beat.Index == (int)beat.Index - 1);
                    var (left, right) = RoomRead(view, second);
                    var head = Assert.Single(changed.Notes).NoteHeadBounds;
                    var headBefore = Assert.Single(before.Notes).NoteHeadBounds;
                    double x0 = second.VisualBounds.X;
                    _out.WriteLine($"size {size:0.00}: notehead before {headBefore.X - x0:0.0} to {headBefore.X + headBefore.W - x0:0.0}, " +
                        $"signature read {left - x0:0.0} to {right - x0:0.0}, notehead {head.X - x0:0.0} to {head.X + head.W - x0:0.0}");
                    Assert.True(left > headBefore.X + headBefore.W, "right of the note before it");
                    Assert.True(right < head.X, "left of the note it stands before");
                    Assert.False(Press(view, new Point(head.X + head.W / 2, head.Y + head.H / 2)));
                });
            });
        }

        /// <summary>On the piece he reported, where it is found.</summary>
        [Fact]
        public void OnHisPiece271_EveryLinesFirstNoteIsPressed()
        {
            const string path = @"E:\ZylaphonX\ZyComps\Audit 2026-12-21\271 evaded cadence, Glossary entry (D Dorian, seed 5).zycomp";
            if (!File.Exists(path)) return;
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var comp = Services.Serialization.CompositionFileService.Load(path).Composition;
                WithNotation(comp, 0.75, (view, host) =>
                {
                    Picture(view, host, "press-piece-271.png");
                    CheckEveryLineStart(view, host, 0.75);
                });
            });
        }

        // The view with every line start's room, as the view reads it, framed in red.
        private static void Picture(NotationView view, AlphaTabEngineHost host, string name)
        {
            string? folder = Environment.GetEnvironmentVariable("ZYLAFAUN_SPIKE_OUT");
            if (string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            var overlay = (Canvas)view.FindName("KeyNameOverlay");
            var frames = new List<UIElement>();
            foreach (var staffBar in host.Bounds!.StaffSystems.SelectMany(s => s.Bars).SelectMany(b => b.Bars))
            {
                if (staffBar?.Bar == null) continue;
                var (left, right) = RoomRead(view, staffBar);
                if (double.IsNaN(left)) continue;
                var frame = new Rectangle { Width = Math.Max(1, right - left), Height = staffBar.VisualBounds.H, Stroke = Brushes.Red, StrokeThickness = 0.7 };
                Canvas.SetLeft(frame, left);
                Canvas.SetTop(frame, staffBar.VisualBounds.Y);
                overlay.Children.Add(frame);
                frames.Add(frame);
            }
            NotationSpanLaneTests.PumpUntil(() => false, 300);
            view.UpdateLayout();
            var bitmap = new RenderTargetBitmap(2000, 1240, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(view);
            foreach (var frame in frames) overlay.Children.Remove(frame);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(System.IO.Path.Combine(folder, name));
            encoder.Save(file);
        }
    }
}

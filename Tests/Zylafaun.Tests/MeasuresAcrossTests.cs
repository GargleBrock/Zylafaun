using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.ViewModels;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D617 (his order 2026-12-31): the transport's ⏪ and ⏩ move the cursor eight measures, and a
    /// piece or an asset opens with ten measures across the roll.
    /// </summary>
    public class MeasuresAcrossTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

        private static Composition Piece(int measures, string title = "a piece")
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: measures) { Title = title };
            foreach (var m in comp.Measures.ToList())
                for (int b = 0; b < 4; b++)
                    m.GetChannelBar(1)!.AddEvent(new ZyNote((ulong)b * Q, Q, 60 + b, channel: 1), comp);
            return comp;
        }

        // ── counting measures, with no window ──

        [Theory]
        [InlineData(0.0, 8, 8.0)]
        [InlineData(2.25, 8, 10.25)]     // as far into the measure as before
        [InlineData(15.0, 8, 20.0)]      // fewer than eight left: the end
        [InlineData(20.0, 8, 20.0)]
        [InlineData(20.0, -8, 12.0)]     // from the end: the start of the eighth measure back
        [InlineData(10.25, -8, 2.25)]
        [InlineData(3.0, -8, 0.0)]
        public void EightMeasuresOn_AndBack(double from, int count, double to)
            => Assert.Equal(to * W, MeasureSteps.Move(Piece(20).Measures.ToList(), from * W, count), 1.0);

        [Fact]
        public void OverAChangeOfMeter_EightMeasuresAreStillEight()
        {
            var comp = Piece(12);
            Assert.True(MeterRewrite.Apply(comp,
                new MeterRewriteRequest(7, 12, new ZyMeter(new TimeSignature(3, 4)), MeterRewriteMode.Rebar), () => { }).Changed);
            var measures = comp.Measures.ToList();
            Assert.Equal(measures[11].StartTime, MeasureSteps.Move(measures, measures[3].StartTime, 8));
            Assert.Equal(measures[3].StartTime + Q, MeasureSteps.Move(measures, measures[11].StartTime + Q, -8));
            Assert.Equal(measures[10].StartTime, MeasureSteps.Move(measures, measures[2].StartTime + 3 * Q, 8));   // no fourth beat there
        }

        [Fact]
        public void TheScale_ShowsThatManyMeasures_AndAShortPieceHasMeasuresOfTheSameWidth()
        {
            double ten = MeasureSteps.ScaleShowing(Piece(20).Measures.ToList(), 10, 1000, 1.0 / Q);
            Assert.Equal(1000, ten * 10 * 4, 6);
            Assert.Equal(ten, MeasureSteps.ScaleShowing(Piece(3).Measures.ToList(), 10, 1000, 1.0 / Q), 9);
            Assert.Equal(0, MeasureSteps.ScaleShowing(null, 10, 1000, 1.0 / Q));
        }

        // ── the roll ──

        private static double Scale(PianoRollView view) => (double)typeof(PianoRollView).GetField("_horizontalScale", Priv)!.GetValue(view)!;

        /// <summary>How many 4/4 measures the roll's visible width holds, from the first lane's left edge.</summary>
        private static double MeasuresShown(PianoRollView view)
        {
            var lane = FindLane(view);
            double origin = lane.NotesCanvas!.TranslatePoint(new Point(0, 0), view.TimelineScrollViewer).X + view.TimelineScrollViewer.HorizontalOffset;
            return (view.TimelineScrollViewer.ViewportWidth - origin) / (Scale(view) * 80.0 * 4);
        }

        private static Zylafaun.Views.Controls.NoteChannelLane FindLane(DependencyObject root)
        {
            Zylafaun.Views.Controls.NoteChannelLane? Look(DependencyObject at)
            {
                if (at is Zylafaun.Views.Controls.NoteChannelLane lane) return lane;
                for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(at); i++)
                    if (Look(System.Windows.Media.VisualTreeHelper.GetChild(at, i)) is { } found) return found;
                return null;
            }
            return Look(root)!;
        }

        private static void Open(PianoRollView view, Composition comp)
        {
            view.EnsureDefaultTempoCurve(comp);
            ((PianoRollViewModel)view.DataContext).Composition = comp;
            view.LoadComposition(comp);
            Pump(700);
        }

        private static void Zoom(PianoRollView view, double scale)   // as the W + wheel zoom does
        {
            typeof(PianoRollView).GetField("_horizontalScale", Priv)!.SetValue(view, scale);
            typeof(PianoRollView).GetMethod("ApplyHorizontalZoom", Priv)!.Invoke(view, null);
            Pump(200);
        }

        private static double CursorInMeasures(PianoRollView view)
            => (double)typeof(PianoRollView).GetField("_playheadXTicks", Priv)!.GetValue(view)! / W;

        [Fact]
        public void APieceOpensWithTenMeasuresAcross_AndTheButtonsMoveEight() => OnSta(() =>
        {
            var view = new PianoRollView();
            var window = new Window
            {
                Width = 1400, Height = 800, Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Content = view,
            };
            window.Show();
            try
            {
                Pump(500);
                var first = Piece(30, "first");
                Open(view, first);
                Assert.Equal(10, MeasuresShown(view), 2);

                // The window made wider: still ten.
                window.Width = 1900;
                Pump(700);
                Assert.Equal(10, MeasuresShown(view), 2);

                // The buttons.
                Assert.Equal("Forward 8 measures", view.GetAdvanceNextTooltip());
                Assert.Equal("Back 8 measures", view.GetRewindPreviousTooltip());
                view.Transport_AdvanceNext();
                Assert.Equal(8, CursorInMeasures(view), 6);
                view.Transport_AdvanceNext();
                Assert.Equal(16, CursorInMeasures(view), 6);
                view.Transport_RewindPrevious();
                Assert.Equal(8, CursorInMeasures(view), 6);
                view.Transport_RewindPrevious();
                view.Transport_RewindPrevious();
                Assert.Equal(0, CursorInMeasures(view), 6);

                // A zoom set by hand stays through a redraw and a change of width.
                Zoom(view, 1.7);
                view.LoadComposition(first);
                window.Width = 1500;
                Pump(700);
                Assert.Equal(1.7, Scale(view), 9);

                // Another piece opens at ten; one made again under the same name keeps the zoom;
                // the first one brought back has the zoom it was left at.
                Open(view, Piece(4, "second"));
                Assert.Equal(10, MeasuresShown(view), 2);
                Zoom(view, 0.9);
                Open(view, Piece(12, "second"));
                Assert.Equal(0.9, Scale(view), 9);
                Open(view, first);
                Assert.Equal(1.7, Scale(view), 9);

                // An asset opens at ten as well.
                var bars = Enumerable.Range(0, 12).Select(i =>
                {
                    var bar = new ChannelBar_Voice(0, i + 1);
                    bar.AddEventDirect(new ZyNote(0UL, W, 60 + i, 80) { AbsoluteStartTime = (ulong)i * W });
                    return (ChannelBar)bar;
                }).ToImmutableArray();
                ((PianoRollViewModel)view.DataContext).LoadMelodyAsset(new MelodyAsset
                {
                    Bars = bars, BarKind = SurfaceBarKind.Metric, ResourceNameId = "twelve bars", TotalChronons = 12 * W,
                });
                Pump(700);
                Assert.Equal(10, MeasuresShown(view), 2);
            }
            finally { window.Close(); }
        });

        private static void Pump(int ms)
        {
            var until = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < until)
            {
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Thread.Sleep(10);
            }
        }

        private static void OnSta(Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    typeof(StreamListTests).GetMethod("EnsureApplicationResources", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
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

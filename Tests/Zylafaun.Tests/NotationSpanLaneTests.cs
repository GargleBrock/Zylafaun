using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Spans;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D566 (his words 2026-12-04: "To place spans in the score, we'll need a demarcated lane
    /// similar to the one for the piano roll."): the Notation's span lane above every line.
    /// In the alone collection: the edit span is one for the whole program, and its changes
    /// go into the one undo history.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class NotationSpanLaneTests
    {
        internal static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
        }

        internal static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        internal static bool PumpUntil(Func<bool> done, int timeoutMs)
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

        private static SpanLane Lane(double start, double end, double top)
            => new(0, 0, 10, 110, top, top + NotationSpanLanes.Height, start, end, Array.Empty<double>());

        [Fact]
        public void Parts_ClipTheSpanToEachLineItReaches()
        {
            var lanes = new[] { Lane(0, 100, 0), Lane(100, 200, 50), Lane(200, 300, 100) };
            var parts = NotationSpanLanes.Parts(lanes, 50, 250);
            Assert.Equal(new[] { (0, 50.0, 100.0), (1, 100.0, 200.0), (2, 200.0, 250.0) }, parts);
            // A span ending on a line's end reaches no further line; one of no length has no parts.
            Assert.Equal(new[] { (0, 50.0, 100.0) }, NotationSpanLanes.Parts(lanes, 50, 100));
            Assert.Empty(NotationSpanLanes.Parts(lanes, 120, 120));
        }

        [Fact]
        public void LaneOfEnd_PutsAStartOnTheLineItBegins_AndAnEndOnTheLineItEnds()
        {
            var lanes = new[] { Lane(0, 100, 0), Lane(100, 200, 50) };
            // At a line break: a start stands at the next line's left edge, an end at the line's right edge.
            Assert.Equal(1, NotationSpanLanes.LaneOfEnd(lanes, 100, isEndOfSpan: false));
            Assert.Equal(0, NotationSpanLanes.LaneOfEnd(lanes, 100, isEndOfSpan: true));
            Assert.Equal(0, NotationSpanLanes.LaneOfEnd(lanes, 0, isEndOfSpan: false));
            Assert.Equal(1, NotationSpanLanes.LaneOfEnd(lanes, 200, isEndOfSpan: true));
            // A lone end at the very end of the score: the last line's right edge.
            Assert.Equal(1, NotationSpanLanes.LaneOfEnd(lanes, 200, isEndOfSpan: false));
            Assert.Equal(-1, NotationSpanLanes.LaneOfEnd(lanes, 250, isEndOfSpan: true));
        }

        [Fact]
        public void LaneAt_FindsTheLaneUnderAPoint_AndNoneBesideIt()
        {
            var lanes = new[] { Lane(0, 100, 0), Lane(100, 200, 50) };
            Assert.Equal(0, NotationSpanLanes.LaneAt(lanes, 50, 8));
            Assert.Equal(1, NotationSpanLanes.LaneAt(lanes, 10, 50 + NotationSpanLanes.Height));
            Assert.Equal(-1, NotationSpanLanes.LaneAt(lanes, 50, 30));     // between the lanes: the line
            Assert.Equal(-1, NotationSpanLanes.LaneAt(lanes, 5, 8));       // left of the line's bars
        }

        /// <summary>
        /// Every line has its lane: 16 high, its bottom on the line's top (where the cursor line
        /// begins), across the line's bars, clear of the line above; the span is drawn yellow in
        /// the lanes it reaches and nowhere else; a press in a lane is the lane's, a press on the
        /// staff is not.
        /// </summary>
        [Fact]
        public void NotationView_D566_EveryLineHasASpanLane_ThatShowsTheEditSpan()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                var overlay = (System.Windows.Controls.Canvas)view.FindName("SpanLaneOverlay");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); view.UpdateLayout(); }
                var span = MarkedSpans.EditSpan;
                span.Clear();
                try
                {
                    Layout();
                    view.LoadFromPianoRoll(vm);
                    Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000),
                                "the composition should be laid out");
                    var systems = host.Bounds!.StaffSystems.Where(s => s?.Bars != null && s.Bars.Count > 0).ToList();
                    var lanes = view.SpanLanes;
                    Assert.True(lanes.Count >= 3, $"the piece should run over several lines ({lanes.Count})");
                    Assert.Equal(systems.Count, lanes.Count);
                    for (int i = 0; i < lanes.Count; i++)
                    {
                        var lane = lanes[i];
                        var sys = systems[i];
                        Assert.Equal(NotationSpanLanes.Height, lane.Bottom - lane.Top, 3);
                        Assert.Equal(sys.VisualBounds.Y, lane.Bottom, 3);
                        Assert.Equal(sys.Bars[0].VisualBounds.X, lane.Left, 3);
                        Assert.Equal(sys.Bars.Count - 1, lane.BarLineXs.Count);
                        if (i > 0)
                            Assert.True(lane.Top > systems[i - 1].VisualBounds.Y + systems[i - 1].VisualBounds.H,
                                        $"lane {i} should stand clear of the line above it");
                    }

                    // A span from the start of the second line's second bar to the middle of the third line.
                    var second = lanes[1];
                    var third = lanes[2];
                    ulong from = composition.Measures[second.FirstBar + 1].StartTime;
                    ulong to = composition.Measures[third.FirstBar + 1].StartTime;
                    span.Set(from, to);
                    Assert.True(PumpUntil(() => overlay.Children.OfType<System.Windows.Shapes.Rectangle>()
                        .Count(r => ReferenceEquals(r.Fill, PianoRollView._editSpanFill)) == 2, 3000),
                        "the span should be drawn in the two lanes it reaches");
                    var bands = overlay.Children.OfType<System.Windows.Shapes.Rectangle>()
                        .Where(r => ReferenceEquals(r.Fill, PianoRollView._editSpanFill))
                        .Select(r => (Left: System.Windows.Controls.Canvas.GetLeft(r), Width: r.Width, Top: System.Windows.Controls.Canvas.GetTop(r)))
                        .OrderBy(b => b.Top).ToList();
                    // On the second line from its second bar's line to the line's end; on the third
                    // from the line's start to its second bar's line.
                    Assert.Equal(second.BarLineXs[0], bands[0].Left, 1);
                    Assert.Equal(second.Right, bands[0].Left + bands[0].Width, 1);
                    Assert.Equal(third.Left, bands[1].Left, 1);
                    Assert.Equal(third.BarLineXs[0], bands[1].Left + bands[1].Width, 1);
                    Assert.True(bands[0].Top > second.Top && bands[0].Top < second.Bottom);
                    Assert.True(bands[1].Top > third.Top && bands[1].Top < third.Bottom);

                    // A press in a lane is the lane's (with no piano roll it does nothing more);
                    // a press on the staff below it is not.
                    var inLane = new Point((second.Left + second.Right) / 2, (second.Top + second.Bottom) / 2);
                    Assert.Equal(1, view.SpanLaneAt(inLane));
                    Assert.True(view.SpanLanePress(inLane, System.Windows.Input.ModifierKeys.Control));
                    Assert.Equal(from, span.Start);
                    var onStaff = new Point(inLane.X, systems[1].VisualBounds.Y + systems[1].VisualBounds.H / 2);
                    Assert.Equal(-1, view.SpanLaneAt(onStaff));
                    Assert.False(view.SpanLanePress(onStaff, System.Windows.Input.ModifierKeys.Control));

                    // Cleared, the lanes show no span.
                    span.Clear();
                    Assert.True(PumpUntil(() => !overlay.Children.OfType<System.Windows.Shapes.Rectangle>()
                        .Any(r => ReferenceEquals(r.Fill, PianoRollView._editSpanFill)), 3000));
                }
                finally
                {
                    span.Clear();
                    view.Shutdown();
                }
            });
        }

        /// <summary>
        /// D566 first and second amendments and D568 (his words 2026-12-05): the bar numbers
        /// stand just above the lane, over the bar lines, clear of the line above, as often as
        /// the Settings say; alphaTab writes none of its own over the staff; and the lane stands
        /// the gap above the highest note of its line — never nearer, and on a line with a high
        /// note no farther.
        /// </summary>
        [Fact]
        public void NotationView_D566SecondAmendment_NumbersStandAboveTheLane_AndTheLaneClearsTheHighestNote()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); view.UpdateLayout(); }
                try
                {
                    BarNumbering.Set(BarNumberInterval.EveryBar, inPianoRoll: false);
                    Layout();
                    view.LoadFromPianoRoll(vm);
                    Assert.True(PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn && view.SpanLanes.Count > 0; }, 20000),
                                "the composition should be laid out");
                    var lanes = view.SpanLanes;

                    // Every bar: one number for each bar drawn, just above its line's lane, over its
                    // bar line, clear of the line above.
                    int barsDrawn = lanes.Sum(l => l.LastBar - l.FirstBar + 1);
                    Assert.Equal(barsDrawn, view.LaneNumbers.Count);
                    var systems = host.Bounds!.StaffSystems.Where(s => s?.Bars != null && s.Bars.Count > 0)
                        .OrderBy(s => s.VisualBounds.Y).ToList();
                    foreach (var (ink, bar) in view.LaneNumbers)
                    {
                        int li = lanes.ToList().FindIndex(l => bar >= l.FirstBar && bar <= l.LastBar);
                        var lane = lanes[li];
                        // D566 fourth amendment: inside the outlined measure lane, centred in it.
                        Assert.True(ink.Top > lane.MeasureLaneTop + 1 && ink.Bottom < lane.Top,
                            $"bar {bar + 1}'s number should stand inside its measure lane");
                        Assert.Equal((lane.MeasureLaneTop + 1 + lane.Top) / 2, (ink.Top + ink.Bottom) / 2, 1);
                        Assert.True(ink.Height > 4, $"bar {bar + 1}'s number should have ink ({ink.Height:0.0} px)");
                        if (li > 0)
                        {
                            var above = systems[li - 1];
                            Assert.True(ink.Top > above.VisualBounds.Y + above.VisualBounds.H + 1,
                                $"bar {bar + 1}'s number should stand clear of the line above");
                        }
                        else Assert.True(ink.Top >= 0, "the first line's numbers should stand inside the page");
                        // D566 fifth amendment: just right of its bar line (the line's first: of the lane's left edge).
                        double lineX = bar == lane.FirstBar ? lane.Left : lane.BarLineXs[bar - lane.FirstBar - 1];
                        Assert.Equal(lineX + NotationSpanLanes.NumberGapRightOfLine, ink.Left, 1);
                        // A press on a number is its own bar's place above the staff (a single
                        // click there changes nothing; a right-click opens Add bars for that bar),
                        // on either half of it, and not the lane's.
                        foreach (double x in new[] { ink.Left + 1, ink.Right - 1 })
                        {
                            var on = new Point(x, (ink.Top + ink.Bottom) / 2);
                            Assert.Same(composition.Measures[bar], view.BarAboveStaffAt(on));
                            Assert.Equal(-1, view.SpanLaneAt(on));
                        }
                    }

                    // D566 fourth amendment (his order 2026-12-15: "the measure lane needs an
                    // outline"): one outline a line, from the measure lane's top down onto the span
                    // lane's top edge, clear of the line above. Fifth amendment (the same day:
                    // "Darken the background just enough so it looks different from the background
                    // around the measure number lane"): filled a shade darker than the ground.
                    var laneOverlay = (System.Windows.Controls.Canvas)view.FindName("SpanLaneOverlay");
                    var groundBrush = (System.Windows.Media.SolidColorBrush)((System.Windows.Controls.Border)view.FindName("NotationGround")).Background;
                    System.Windows.Media.Color Shaded(System.Windows.Media.Color g) => System.Windows.Media.Color.FromRgb(
                        NotationSpanLanes.MeasureLaneShadeOf(g.R), NotationSpanLanes.MeasureLaneShadeOf(g.G), NotationSpanLanes.MeasureLaneShadeOf(g.B));
                    var outlines = laneOverlay.Children.OfType<System.Windows.Shapes.Rectangle>()
                        .Where(r => Math.Abs(r.Height - (NotationSpanLanes.MeasureLaneHeight + 1)) < 0.01).ToList();
                    Assert.Equal(lanes.Count, outlines.Count);
                    var measureLaneBarLines = new System.Collections.Generic.List<System.Windows.Shapes.Line>();
                    for (int i = 0; i < lanes.Count; i++)
                    {
                        var lane = lanes[i];
                        var outline = outlines[i];
                        Assert.Equal(lane.Left, System.Windows.Controls.Canvas.GetLeft(outline), 3);
                        Assert.Equal(lane.MeasureLaneTop, System.Windows.Controls.Canvas.GetTop(outline), 3);
                        Assert.Equal(lane.Right - lane.Left, outline.Width, 3);
                        Assert.Equal(lane.Top + 1, lane.MeasureLaneTop + outline.Height, 3);
                        Assert.NotNull(outline.Stroke);
                        var fill = ((System.Windows.Media.SolidColorBrush)outline.Fill).Color;
                        Assert.Equal(Shaded(groundBrush.Color), fill);
                        Assert.NotEqual(groundBrush.Color, fill);
                        if (i > 0)
                            Assert.True(lane.MeasureLaneTop > systems[i - 1].VisualBounds.Y + systems[i - 1].VisualBounds.H,
                                $"line {i + 1}'s measure lane should stand clear of the line above");

                        // Fifth amendment (his words: "Extend the bar lines up from the cursor lane
                        // in through the measure number lane"): every bar line of the span lane
                        // runs on up through the measure lane, from under its top edge to the edge
                        // the two lanes share.
                        var upperLines = laneOverlay.Children.OfType<System.Windows.Shapes.Line>()
                            .Where(l => l.X1 == l.X2 && Math.Abs(l.Y1 - (lane.MeasureLaneTop + 1)) < 0.01 && Math.Abs(l.Y2 - lane.Top) < 0.01).ToList();
                        measureLaneBarLines.AddRange(upperLines);
                        var upper = upperLines.Select(l => l.X1).OrderBy(x => x).ToList();
                        // In a gray set off from the measure lane's ground.
                        Assert.All(upperLines, l => Assert.Equal(
                            NotationSpanLanes.MeasureLaneBarLineOf(groundBrush.Color.R),
                            ((System.Windows.Media.SolidColorBrush)l.Stroke).Color.R));
                        var lower = laneOverlay.Children.OfType<System.Windows.Shapes.Line>()
                            .Where(l => l.X1 == l.X2 && Math.Abs(l.Y1 - (lane.Top + 1)) < 0.01 && Math.Abs(l.Y2 - (lane.Bottom - 1)) < 0.01)
                            .Select(l => l.X1).OrderBy(x => x).ToList();
                        Assert.Equal(lane.BarLineXs.OrderBy(x => x).ToList(), upper);
                        Assert.Equal(lower, upper);
                    }
                    // The shade follows the ground (the Gray slider, the black ground): 255 gives
                    // 237, the black ground's 13 gives 31; a gray ground drawn anew shades the lanes.
                    Assert.Equal(237, NotationSpanLanes.MeasureLaneShadeOf(255));
                    Assert.Equal(31, NotationSpanLanes.MeasureLaneShadeOf(0x0D));
                    // Its bar lines 100 levels off the lane: on the white page 137 (the span lane's
                    // #888888 is 136), on a 63% gray page 43, on the black ground 131.
                    Assert.Equal(137, NotationSpanLanes.MeasureLaneBarLineOf(255));
                    Assert.Equal(43, NotationSpanLanes.MeasureLaneBarLineOf(161));
                    Assert.Equal(131, NotationSpanLanes.MeasureLaneBarLineOf(0x0D));
                    Assert.NotEmpty(measureLaneBarLines);
                    var grayGround = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(200, 200, 200));
                    ((System.Windows.Controls.Border)view.FindName("NotationGround")).Background = grayGround;
                    typeof(NotationView).GetMethod("ShadeMeasureLanes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .Invoke(view, null);
                    Assert.All(outlines, o => Assert.Equal(System.Windows.Media.Color.FromRgb(182, 182, 182), ((System.Windows.Media.SolidColorBrush)o.Fill).Color));
                    Assert.All(measureLaneBarLines, l => Assert.Equal(System.Windows.Media.Color.FromRgb(82, 82, 82), ((System.Windows.Media.SolidColorBrush)l.Stroke).Color));
                    ((System.Windows.Controls.Border)view.FindName("NotationGround")).Background = groundBrush;

                    // His words the same day: "when the cursor moves from the score into those (the
                    // measure and cursor lane, and actually anywhere out of the reach of the
                    // score), it should return to the arrow cursor".
                    {
                        var lane = lanes[0];
                        var topStaff = systems[0].Bars[0].Bars[0].VisualBounds;
                        double midX = (lane.Left + lane.Right) / 2;
                        var ground = (System.Windows.FrameworkElement)view.FindName("NotationGround");
                        (string Where, System.Windows.Point At, bool Reach)[] places =
                        {
                            ("on the top staff", new(midX, topStaff.Y + topStaff.H / 2), true),
                            ("between the span lane and the staff", new(midX, (lane.Bottom + topStaff.Y) / 2), true),
                            ("in the span lane", new(midX, (lane.Top + lane.Bottom) / 2), false),
                            ("in the measure lane", new(midX, (lane.MeasureLaneTop + lane.Top) / 2), false),
                            ("above the measure lane", new(midX, lane.MeasureLaneTop - 3), false),
                            ("left of the line's first bar", new(lane.Left - 3, topStaff.Y + topStaff.H / 2), false),
                            ("right of the line's last bar", new(lane.Right + 3, topStaff.Y + topStaff.H / 2), false),
                            ("off the page", new(-20, -20), false),
                        };
                        foreach (var (where, at, reach) in places)
                        {
                            Assert.True(reach == view.WithinScoreReach(at), $"{where}: within the score's reach should be {reach}");
                            view.ShowPointerFor(at);
                            if (reach) Assert.NotSame(System.Windows.Input.Cursors.Arrow, ground.Cursor);
                            else Assert.Same(System.Windows.Input.Cursors.Arrow, ground.Cursor);
                        }
                        var last = systems[^1];
                        double lowest = last.Bars.SelectMany(mb => mb.Bars).Max(b => b.VisualBounds.Y + b.VisualBounds.H);
                        double spaces8 = 2 * last.Bars[0].Bars[0].VisualBounds.H;
                        Assert.True(view.WithinScoreReach(new(midX, lowest + spaces8 - 1)), "eight spaces below the last staff is within reach");
                        Assert.False(view.WithinScoreReach(new(midX, lowest + spaces8 + 40)), "far below the last line is out of reach");
                    }

                    // alphaTab's own numbers are off: the settings the view lays the score out with say so.
                    var settings = (AlphaTab.Settings)typeof(NotationView)
                        .GetMethod("BuildSettings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .Invoke(view, new object[] { false })!;
                    Assert.True(settings.Notation.Elements.Has(AlphaTab.NotationElement.BarNumber));
                    Assert.False(settings.Notation.Elements.Get(AlphaTab.NotationElement.BarNumber) ?? true);

                    // Every fifth bar: bar 1, 5, 10, 15 …; the first of each line: one a line.
                    BarNumbering.Set(BarNumberInterval.EveryFifthBar, inPianoRoll: false);
                    Assert.True(PumpUntil(() => view.LaneNumbers.Count < barsDrawn, 3000));
                    var numbered = view.LaneNumbers.Select(n => n.Bar + 1).OrderBy(b => b).ToList();
                    Assert.Equal(Enumerable.Range(1, barsDrawn).Where(b => b == 1 || b % 5 == 0).ToList(), numbered);
                    BarNumbering.Set(BarNumberInterval.FirstBarOfEachLine, inPianoRoll: false);
                    Assert.True(PumpUntil(() => view.LaneNumbers.Count == lanes.Count, 3000));
                    Assert.Equal(lanes.Select(l => l.FirstBar).ToList(), view.LaneNumbers.Select(n => n.Bar).ToList());

                    // The lane clears every note of its line's top staff by the gap; on some line a
                    // high note sets the lane's place, and stands just the gap below it.
                    var bl = host.Bounds!;
                    double nearest = double.MaxValue;
                    foreach (var nb in NotationClickTarget.EnumerateNoteBounds(bl))
                    {
                        var system = nb.BeatBounds?.BarBounds?.MasterBarBounds?.StaffSystemBounds;
                        if (system == null || nb.BeatBounds?.BarBounds?.Bar?.Staff?.Track?.Index != 0) continue;
                        var lane = lanes.FirstOrDefault(l => Math.Abs(l.Bottom - system.VisualBounds.Y) < 0.5);
                        if (lane.Bottom == 0) continue;
                        double gap = nb.NoteHeadBounds.Y - lane.Bottom;
                        Assert.True(gap >= NotationSpanLanes.GapBelowLane - 0.5,
                            $"a note of bar {nb.BeatBounds!.BarBounds!.MasterBarBounds!.Index + 1} stands {gap:0.0} px below the lane");
                        nearest = Math.Min(nearest, gap);
                    }
                    Assert.True(nearest <= NotationSpanLanes.GapBelowLane + 2.0,
                        $"the highest note of the piece should stand the gap below its lane ({nearest:0.0} px)");

                    // D566 third amendment (his order 2026-12-06: "change their color to black
                    // from red"): the numbers in the engraving's ink, black on the white ground;
                    // on the black ground the gray the Gray slider gives the notes there.
                    var overlay = (System.Windows.Controls.Canvas)view.FindName("SpanLaneOverlay");
                    System.Collections.Generic.List<System.Windows.Media.Color> NumberInk() => overlay.Children
                        .OfType<System.Windows.Shapes.Path>()
                        .Select(p => ((System.Windows.Media.SolidColorBrush)p.Fill).Color).Distinct().ToList();
                    Assert.Equal(new[] { System.Windows.Media.Colors.Black }, NumberInk());
                    var invert = (System.Windows.Controls.Button)view.FindName("InvertButton");
                    invert.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    var slider = (System.Windows.Controls.Primitives.RangeBase)view.FindName("GraySlider");
                    byte g = (byte)Math.Round(Math.Clamp(slider.Value, 0.0, 100.0) * 2.55);
                    var gray = System.Windows.Media.Color.FromRgb(g, g, g);
                    Assert.True(PumpUntil(() => { Layout(); var ink = NumberInk(); return ink.Count == 1 && ink[0] == gray; }, 20000),
                        $"on the black ground the numbers should be drawn in the notes' gray {gray}, were {string.Join(", ", NumberInk())}");
                    invert.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Assert.True(PumpUntil(() => { Layout(); var ink = NumberInk(); return ink.Count == 1 && ink[0] == System.Windows.Media.Colors.Black; }, 20000),
                        "on the white ground again the numbers should be black");
                }
                finally
                {
                    BarNumbering.Set(BarNumberInterval.EveryBar, inPianoRoll: false);
                    BarNumbering.ResetForTests();
                    view.Shutdown();
                }
            });
        }

        /// <summary>The view drawn into <paramref name="folder"/> as name.png, 900 by 600.</summary>
        internal static void Picture(FrameworkElement view, string folder, string name)
        {
            System.IO.Directory.CreateDirectory(folder);
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(900, 600, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(view);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var file = System.IO.File.Create(System.IO.Path.Combine(folder, name + ".png"));
            png.Save(file);
        }
    }
}

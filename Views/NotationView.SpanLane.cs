using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Models.Spans;
using Zylafaun.Services.Settings;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;

namespace Zylafaun.Views
{
    /// <summary>
    /// D566 (his words 2026-12-04: "To place spans in the score, we'll need a demarcated lane
    /// similar to the one for the piano roll."): above every line of the score a white lane,
    /// edged in the roll's dark gray, its bar lines drawn in it and the bar numbers standing
    /// above it over those lines (first and second amendments), in an outlined measure lane of
    /// their own (fourth amendment), a shade darker than the ground, the bar lines running up
    /// through it and each number just right of its line (fifth amendment), the cursor's grab riding in its
    /// lower half as the roll's grip rides in the roll's cursor lane. The lane
    /// shows the one edit span (<see cref="MarkedSpans.EditSpan"/>) in the roll's yellow and
    /// gold, and takes the roll's cursor-lane gestures, each run by the roll's own code
    /// (<see cref="PianoRollView"/>'s D566 part), so the snapping, the undo steps and the menu
    /// are the roll's:
    /// <list type="bullet">
    /// <item>Ctrl+click marks an end of the span; a second Ctrl+click the other end; a
    /// Ctrl+click on a marked span begins a new one.</item>
    /// <item>A press on an end of the span drags it, onto another line too.</item>
    /// <item>A right-click opens the roll's span menu: Clear span, Channels, Apply agent.</item>
    /// <item>A plain click elsewhere in the lane moves the cursor there, as a click on the
    /// roll's cursor lane does.</item>
    /// </list>
    /// </summary>
    public partial class NotationView
    {
        private static readonly Brush _spanLaneFill = FrozenBrush(0xFF, 0xFF, 0xFF);
        private static readonly Brush _spanLaneEdge = FrozenBrush(0x55, 0x55, 0x55);
        private static readonly Brush _spanLaneBarLine = FrozenBrush(0x88, 0x88, 0x88);
        // D566 THIRD AMENDMENT (his order 2026-12-06: "change their color to black from red"):
        // the bar numbers over the lanes are drawn in the engraving's own ink, black on the
        // white ground; on the black ground, where black would not be seen, in the gray the
        // Gray slider gives the notes there. (Until then the red they had over the staff.)
        private Brush LaneNumberBrush()
        {
            if (!_blackGround) return Brushes.Black;
            var g = (byte)Math.Round(Math.Clamp(GraySlider?.Value ?? 78.0, 0.0, 100.0) * 2.55);
            return FrozenBrush(g, g, g);
        }

        /// <summary>The ink the bar numbers over the lanes are drawn in now (tests read it).</summary>
        internal Color LaneNumberColor => ((SolidColorBrush)LaneNumberBrush()).Color;

        // The numbers drawn over the lanes: each one's ink and its bar (an index of the render).
        private readonly List<(Rect Ink, int Bar)> _laneNumbers = new();

        // Within this many pixels of an end of the span, a press takes hold of it (the roll's reach).
        private const double SpanEndReach = 6;

        private List<SpanLane> _spanLanes = new();
        private bool _spanEndDragging;

        // D566 fifth amendment (his order 2026-12-15: "Darken the background just enough so it
        // looks different from the background around the measure number lane"): the measure
        // lanes as drawn, so a change of the ground (the Gray slider, the black ground) shades
        // them again without drawing the lanes anew.
        private readonly List<Rectangle> _measureLanes = new();
        private readonly List<Line> _measureLaneBarLines = new();

        private Color PageGround => (NotationGround?.Background as SolidColorBrush)?.Color ?? Colors.White;

        // The measure lane's ground: the page's ground a shade darker (lighter on the black ground).
        private Brush MeasureLaneFill()
        {
            var ground = PageGround;
            return FrozenBrush(NotationSpanLanes.MeasureLaneShadeOf(ground.R),
                               NotationSpanLanes.MeasureLaneShadeOf(ground.G),
                               NotationSpanLanes.MeasureLaneShadeOf(ground.B));
        }

        // The bar lines' gray in the measure lane: set off from the lane's ground, whatever the ground.
        private Brush MeasureLaneBarLineBrush()
        {
            var ground = PageGround;
            return FrozenBrush(NotationSpanLanes.MeasureLaneBarLineOf(ground.R),
                               NotationSpanLanes.MeasureLaneBarLineOf(ground.G),
                               NotationSpanLanes.MeasureLaneBarLineOf(ground.B));
        }

        // Called when the ground changes (ApplyGroundBrush).
        private void ShadeMeasureLanes()
        {
            if (_measureLanes.Count == 0) return;
            var fill = MeasureLaneFill();
            foreach (var measureLane in _measureLanes) measureLane.Fill = fill;
            var stroke = MeasureLaneBarLineBrush();
            foreach (var barLine in _measureLaneBarLines) barLine.Stroke = stroke;
        }

        private static Brush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private void HookSpanLane()
        {
            MarkedSpans.EditSpan.Changed += OnEditSpanChangedForLane;
            BarNumbering.Changed += OnEditSpanChangedForLane;   // D568: the Settings window's OK
            AltoClefChoice.Changed += OnAltoClefChoiceChanged;   // D552 sixth amendment: the same OK
        }

        private void UnhookSpanLane()
        {
            MarkedSpans.EditSpan.Changed -= OnEditSpanChangedForLane;
            BarNumbering.Changed -= OnEditSpanChangedForLane;
            AltoClefChoice.Changed -= OnAltoClefChoiceChanged;
        }

        // D552 sixth amendment: the voices' clefs are chosen when the score is built, so a
        // new choice in the Settings window builds the score again.
        private void OnAltoClefChoiceChanged(object? sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(RebuildContent));
                return;
            }
            RebuildContent();
        }

        private void OnEditSpanChangedForLane(object? sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(DrawSpanLanes));
                return;
            }
            DrawSpanLanes();
        }

        /// <summary>Where the rendered score's time begins: a page's first bar, else the piece's start.</summary>
        private double RenderStartChronon => _renderIsPage ? _pageStartChronon : 0.0;

        // The bars of the render that are measures: on a page, its own (not its courtesy bar, D400).
        private int RealBarCount()
        {
            if (_renderIsPage && _currentPage >= 0 && _currentPage < _pages.Count)
                return _pages[_currentPage].EndMeasureExclusive - _pages[_currentPage].StartMeasure;
            return _map?.BarCount ?? 0;
        }

        /// <summary>The lanes as last drawn (tests read them).</summary>
        internal IReadOnlyList<SpanLane> SpanLanes => _spanLanes;

        /// <summary>
        /// Draws every line's lane and the span over it: the white lane with its edge, the
        /// span's yellow band (under the bar lines, as on the roll), the lane's bar lines, a gold
        /// line at each end of the span, and over a lone end (a span being marked) the roll's
        /// gold triangle, point down. A span limited to some channels names them in its band.
        /// </summary>
        private void DrawSpanLanes()
        {
            if (SpanLaneOverlay == null) return;
            SpanLaneOverlay.Children.Clear();
            _measureLanes.Clear();
            _measureLaneBarLines.Clear();
            try
            {
                _spanLanes = NotationSpanLanes.Of(NotationHost.Bounds, _map, RealBarCount());
            }
            catch (Exception ex)
            {
                _spanLanes = new List<SpanLane>();
                TraceLogger.LogInspectorEvent("Notation", "The span lanes could not be placed: " + ex.Message);
                return;
            }
            if (_spanLanes.Count == 0) return;

            var measureLaneFill = MeasureLaneFill();
            foreach (var lane in _spanLanes)
            {
                // D566 fourth amendment (his order 2026-12-15: "the measure lane needs an
                // outline"): the measure lane, where the bar numbers stand, outlined in the span
                // lane's edge; and (fifth amendment, the same day) filled a shade darker than the
                // ground. One pixel taller than the lane, so its bottom edge lies on the span
                // lane's top edge and the two share one line.
                var measureLane = new Rectangle
                {
                    Width = Math.Max(0, lane.Right - lane.Left),
                    Height = NotationSpanLanes.MeasureLaneHeight + 1,
                    Fill = measureLaneFill,
                    Stroke = _spanLaneEdge,
                    StrokeThickness = 1,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(measureLane, lane.Left);
                Canvas.SetTop(measureLane, lane.MeasureLaneTop);
                SpanLaneOverlay.Children.Add(measureLane);
                _measureLanes.Add(measureLane);

                var ground = new Rectangle
                {
                    Width = Math.Max(0, lane.Right - lane.Left),
                    Height = NotationSpanLanes.Height,
                    Fill = _spanLaneFill,
                    Stroke = _spanLaneEdge,
                    StrokeThickness = 1,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(ground, lane.Left);
                Canvas.SetTop(ground, lane.Top);
                SpanLaneOverlay.Children.Add(ground);
            }

            var span = MarkedSpans.EditSpan;
            double origin = RenderStartChronon;
            var bounds = NotationHost.Bounds;

            // The band, line by line.
            if (span.IsSet)
            {
                bool labelled = span.AppliesToAllChannels;
                foreach (var (index, start, end) in NotationSpanLanes.Parts(_spanLanes, span.Start!.Value - origin, span.End!.Value - origin))
                {
                    var lane = _spanLanes[index];
                    double x1 = NotationSpanLanes.XOf(lane, bounds, _map, start);
                    double x2 = NotationSpanLanes.XOf(lane, bounds, _map, end);
                    if (x2 <= x1) continue;
                    var band = new Rectangle
                    {
                        Width = x2 - x1,
                        Height = NotationSpanLanes.Height - 2,
                        Fill = PianoRollView._editSpanFill,
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(band, x1);
                    Canvas.SetTop(band, lane.Top + 1);
                    SpanLaneOverlay.Children.Add(band);
                    // A span on some channels names them, on its first part, as the roll's band does.
                    if (!labelled)
                    {
                        labelled = true;
                        var label = new TextBlock
                        {
                            Text = "Ch " + string.Join(", ", span.Channels),
                            Foreground = Brushes.Black,
                            FontSize = 11,
                            FontWeight = FontWeights.SemiBold,
                            MaxWidth = Math.Max(0, x2 - x1 - 6),
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            IsHitTestVisible = false
                        };
                        Canvas.SetLeft(label, x1 + 4);
                        Canvas.SetTop(label, lane.Top);
                        SpanLaneOverlay.Children.Add(label);
                    }
                }
            }

            DrawLaneBarLinesAndNumbers();

            foreach (var (at, isEnd) in SpanEnds(span))
            {
                if (!TryPlaceSpanEnd(at - origin, isEnd, out var lane, out double x)) continue;
                SpanLaneOverlay.Children.Add(new Line
                {
                    X1 = x, X2 = x, Y1 = lane.Top, Y2 = lane.Bottom,
                    Stroke = PianoRollView._editSpanMarker,
                    StrokeThickness = 2,
                    IsHitTestVisible = false
                });
                // D480 fifth amendment's triangle over the one end of a span being marked.
                if (!span.IsSet)
                    SpanLaneOverlay.Children.Add(new Polygon
                    {
                        Points = new PointCollection(new[]
                        {
                            new Point(x - 4, lane.Top + 1),
                            new Point(x + 4, lane.Top + 1),
                            new Point(x, lane.Top + 13)
                        }),
                        Fill = PianoRollView._editSpanMarker,
                        Stroke = Brushes.Black,
                        StrokeThickness = 0.75,
                        StrokeLineJoin = PenLineJoin.Miter,
                        IsHitTestVisible = false
                    });
            }

            // The numbers last, so a gold end standing on a numbered bar line leaves it readable.
            foreach (var number in _pendingNumbers) SpanLaneOverlay.Children.Add(number);
            _pendingNumbers.Clear();
        }

        // The numbers placed by DrawLaneBarLinesAndNumbers, added over everything else.
        private readonly List<UIElement> _pendingNumbers = new();

        /// <summary>
        /// D566 first amendment (his order 2026-12-05: "Place the measure numbers above the bar
        /// lines in the cursor lane") as corrected by its second amendment (his words the same
        /// day: "The measure numbers must be above the cursor lane, not in it"): each lane's bar
        /// lines as ticks the lane's height, and over a bar's line, above the lane, the bar's
        /// number, in the outlined measure lane (D566 fourth amendment). D566 fifth amendment
        /// (his order 2026-12-15: "Extend the bar lines up from the cursor lane in through the
        /// measure number lane"): each tick runs on up through the measure lane, broken only by
        /// the edge the two lanes share, and its number stands just right of it, as on the
        /// piano roll (the first bar of a line: just inside the lane's left edge, the line's own
        /// start being the lane's edge). Which bars have a number is the Settings window's Bar
        /// numbers choice (D568).
        /// </summary>
        private void DrawLaneBarLinesAndNumbers()
        {
            _laneNumbers.Clear();
            _pendingNumbers.Clear();
            double pixelsPerDip = 1.0;
            try { pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip; } catch { }
            var ink = LaneNumberBrush();
            var measureLaneBarLine = MeasureLaneBarLineBrush();
            foreach (var lane in _spanLanes)
            {
                for (int bar = lane.FirstBar; bar <= lane.LastBar; bar++)
                {
                    bool startsLine = bar == lane.FirstBar;
                    int k = bar - lane.FirstBar - 1;
                    if (!startsLine && k >= lane.BarLineXs.Count) break;
                    double x = startsLine ? lane.Left : lane.BarLineXs[k];
                    int? number = MeasureOfDrawnBar(bar)?.MeasureNumber;
                    if (number is int n && BarNumbering.ShowsInNotation(n, startsLine))
                    {
                        var drawn = DrawLaneNumber(n, x, lane, pixelsPerDip, ink);
                        if (!drawn.IsEmpty) _laneNumbers.Add((drawn, bar));
                    }
                    if (startsLine) continue;
                    SpanLaneOverlay.Children.Add(new Line
                    {
                        X1 = x, X2 = x, Y1 = lane.Top + 1, Y2 = lane.Bottom - 1,
                        Stroke = _spanLaneBarLine,
                        StrokeThickness = 1,
                        IsHitTestVisible = false
                    });
                    // On up through the measure lane (fifth amendment), in a gray set off from its ground.
                    var upper = new Line
                    {
                        X1 = x, X2 = x, Y1 = lane.MeasureLaneTop + 1, Y2 = lane.Top,
                        Stroke = measureLaneBarLine,
                        StrokeThickness = 1,
                        IsHitTestVisible = false
                    };
                    SpanLaneOverlay.Children.Add(upper);
                    _measureLaneBarLines.Add(upper);
                }
            }
        }

        // One bar number over a lane: its ink (the digits' own outline, not the text's line box)
        // centred from top to bottom inside the measure lane's outline (D566 fourth amendment),
        // and NumberGapRightOfLine right of the bar line, or at a line's start of the lane's
        // left edge (fifth amendment). Returns the ink's rectangle (empty when none drawn).
        private Rect DrawLaneNumber(int number, double x, SpanLane lane, double pixelsPerDip, Brush inkBrush)
        {
            var text = new FormattedText(
                number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                NotationSpanLanes.NumberFontSize,
                inkBrush,
                pixelsPerDip);
            var geometry = text.BuildGeometry(new Point(0, 0));
            var ink = geometry.Bounds;
            if (ink.IsEmpty || ink.Width <= 0) return Rect.Empty;
            double left = x + NotationSpanLanes.NumberGapRightOfLine;
            // Inside the outline: from one pixel under the measure lane's top to the span lane's top.
            double middle = (lane.MeasureLaneTop + 1 + lane.Top) / 2.0;
            double top = middle - ink.Height / 2.0;
            geometry.Transform = new TranslateTransform(left - ink.X, top - ink.Y);
            _pendingNumbers.Add(new System.Windows.Shapes.Path
            {
                Data = geometry,
                Fill = inkBrush,
                IsHitTestVisible = false
            });
            return new Rect(left, top, ink.Width, ink.Height);
        }

        /// <summary>The bar numbers as last drawn over the lanes: each one's ink and its bar (tests read them).</summary>
        internal IReadOnlyList<(Rect Ink, int Bar)> LaneNumbers => _laneNumbers;

        // The bar whose number over a lane is under a point (three pixels round its ink), or null.
        private Measure? LaneNumberAt(Point at)
        {
            foreach (var (ink, bar) in _laneNumbers)
            {
                var reach = ink;
                reach.Inflate(3, 3);
                if (reach.Contains(at)) return MeasureOfDrawnBar(bar);
            }
            return null;
        }

        // The span's ends that stand, each with whether it is the span's end (not its start).
        private static IEnumerable<(ulong At, bool IsEnd)> SpanEnds(MarkedSpan span)
        {
            if (span.Start is ulong s) yield return (s, false);
            if (span.End is ulong e && span.End != span.Start) yield return (e, span.IsSet);
        }

        // The lane and x where an end of the span (chronons from the render's start) is drawn.
        private bool TryPlaceSpanEnd(double rel, bool isEnd, out SpanLane lane, out double x)
            => TryPlaceSpanEnd(rel, isEnd, out _, out lane, out x);

        private bool TryPlaceSpanEnd(double rel, bool isEnd, out int index, out SpanLane lane, out double x)
        {
            lane = default;
            x = 0;
            index = NotationSpanLanes.LaneOfEnd(_spanLanes, rel, isEnd);
            if (index < 0) return false;
            lane = _spanLanes[index];
            x = NotationSpanLanes.XOf(lane, NotationHost.Bounds, _map, rel);
            return true;
        }

        // The end of the span within reach of a point in lane i, or null.
        private ulong? SpanEndNear(int laneIndex, Point at)
        {
            ulong? best = null;
            double bestDistance = SpanEndReach;
            foreach (var (end, isEnd) in SpanEnds(MarkedSpans.EditSpan))
            {
                if (!TryPlaceSpanEnd(end - RenderStartChronon, isEnd, out int onLane, out _, out double x)) continue;
                if (onLane != laneIndex) continue;
                double d = Math.Abs(x - at.X);
                if (d <= bestDistance) { bestDistance = d; best = end; }
            }
            return best;
        }

        /// <summary>The span lane holding a point of the engraving, or -1.</summary>
        internal int SpanLaneAt(Point at) => NotationSpanLanes.LaneAt(_spanLanes, at.X, at.Y);

        /// <summary>The span lane whose measure lane holds a point of the engraving, or -1 (D566 fourth amendment).</summary>
        internal int MeasureLaneAt(Point at) => NotationSpanLanes.MeasureLaneAt(_spanLanes, at.X, at.Y);

        // The time (absolute chronons) a point of lane i stands for.
        private bool TrySpanLaneChronon(int laneIndex, double x, out ulong chronon)
        {
            chronon = 0;
            if (laneIndex < 0 || laneIndex >= _spanLanes.Count) return false;
            if (!NotationSpanLanes.TryChrononAt(_spanLanes[laneIndex], NotationHost.Bounds, _map, x, out double rel)) return false;
            chronon = (ulong)Math.Max(0, Math.Round(rel + RenderStartChronon));
            return true;
        }

        /// <summary>
        /// A left press in a span lane: Ctrl marks an end of the span, a press on an end of it
        /// takes hold of the end, and a plain press elsewhere moves the cursor there. A
        /// double-click on a bar's number over a lane opens the bar signatures window for that
        /// bar (D566 first and second amendments: the number keeps what a double-click on it did
        /// over the staff, D562; asked first, so the number's ink, not the place under it,
        /// names the bar). True when the press was in a lane (the lane takes every press
        /// made in it) or opened the window.
        /// </summary>
        internal bool SpanLanePress(Point at, ModifierKeys modifiers, int clickCount = 1)
        {
            var roll = Roll();
            if (clickCount == 2 && modifiers == ModifierKeys.None && roll != null && LaneNumberAt(at) is { } numbered)
            {
                TraceLogger.LogInspectorEvent("Notation", $"Double-click on bar {numbered.MeasureNumber}'s number: the bar signatures window.");
                try { roll.ShowBarSignatures(numbered, NotationHost.PointToScreen(at)); }
                catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Opening the bar signatures window failed: " + ex.Message); }
                return true;
            }
            int i = SpanLaneAt(at);
            if (i < 0) return false;
            if (modifiers.HasFlag(ModifierKeys.Shift)) return true;
            if (modifiers.HasFlag(ModifierKeys.Control))
            {
                if (roll == null || !TrySpanLaneChronon(i, at.X, out ulong chronon)) return true;
                try { roll.MarkEditSpanEndFromAnotherSurface(chronon); }
                catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Marking the span through the piano roll failed: " + ex.Message); }
                ShowRollStatus();
                return true;
            }
            if (roll != null && SpanEndNear(i, at) is ulong held)
            {
                bool holding = false;
                try { holding = roll.BeginEditSpanEndDragFromAnotherSurface(held); }
                catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Taking hold of the span's end failed: " + ex.Message); }
                if (holding)
                {
                    _spanEndDragging = true;
                    NotationHost.CaptureMouse();
                }
                return true;
            }
            if (TrySpanLaneChronon(i, at.X, out ulong to))
                SeekRollTo(to, "Moving the piano roll's cursor to the span lane's click");
            return true;
        }

        /// <summary>The held end of the span moved to the place under the pointer, on the line nearest it.</summary>
        internal void MoveSpanEndDragTo(Point at)
        {
            if (!_spanEndDragging || _spanLanes.Count == 0) return;
            int i = 0;
            double bestDistance = double.MaxValue;
            for (int k = 0; k < _spanLanes.Count; k++)
            {
                var lane = _spanLanes[k];
                // From the lane's top to the next lane's top belongs to this line.
                double bottom = k + 1 < _spanLanes.Count ? _spanLanes[k + 1].Top : double.MaxValue;
                double d = at.Y < lane.Top ? lane.Top - at.Y : at.Y > bottom ? at.Y - bottom : 0;
                if (d < bestDistance) { bestDistance = d; i = k; }
            }
            if (!TrySpanLaneChronon(i, at.X, out ulong chronon)) return;
            try { Roll()?.MoveEditSpanEndFromAnotherSurface(chronon); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Moving the span's end failed: " + ex.Message); }
            ShowRollStatus();
        }

        /// <summary>The held end let go: the drag is one undo step in the roll's history.</summary>
        internal void EndSpanEndDrag()
        {
            if (!_spanEndDragging) return;
            _spanEndDragging = false;
            try { Roll()?.EndEditSpanEndDragFromAnotherSurface(); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Letting go of the span's end failed: " + ex.Message); }
            if (NotationHost.IsMouseCaptured) NotationHost.ReleaseMouseCapture();
        }

        /// <summary>A right-click in a span lane: the roll's span menu. True when the click was in a lane.</summary>
        private bool SpanLaneRightClick(Point at)
        {
            if (SpanLaneAt(at) < 0) return false;
            try { Roll()?.ShowEditSpanMenuFromAnotherSurface(NotationHost); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Opening the span menu failed: " + ex.Message); }
            return true;
        }

        // The pointer over a lane shows where an end of the span can be taken hold of.
        private void ShowSpanLanePointer(Point at)
        {
            int i = SpanLaneAt(at);
            bool overEnd = i >= 0 && SpanEndNear(i, at) is not null;
            if (overEnd) NotationHost.Cursor = Cursors.SizeWE;
            else if (ReferenceEquals(NotationHost.Cursor, Cursors.SizeWE)) NotationHost.Cursor = null;
        }

        // What the roll said of the span, shown in this view's status line too, until its next message.
        private void ShowRollStatus()
        {
            if (_vm?.StatusText is { Length: > 0 } text) StatusReadout.Text = text;
        }
    }
}

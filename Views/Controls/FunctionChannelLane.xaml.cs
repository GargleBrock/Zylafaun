using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Services.Editing;
using Zylafaun.ViewModels;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls
{
    public partial class FunctionChannelLane : UserControl, ITimelineChannel // range scale: FunctionChannelLane.RangeScale.cs
    {
        // TODO(cursor-line): Add the vertical playhead cursor line to this lane.
        // Goal: when the global playhead moves, show a thin vertical line that spans this lane's full height.
        // Suggested approach (non-breaking):
        //1) Keep an invisible `Line` (e.g., _cursorLine) in `CurveCanvas` with Panel.ZIndex high enough.
        //2) Expose a public method `UpdateCursorLine(double contentX)` that positions the line at X=contentX
        // and sets Y1=0, Y2=CurveCanvas.Height. Do not touch layout; only set X1/X2/Y1/Y2.
        //3) In PianoRollView, raise a lightweight notification (event or shared service) on playhead updates
        // with the current contentX. Hook lanes (via ChannelSetHost) to forward this to each lane.
        //4) Respect visibility: hide the line when not needed (e.g., when lane IsOpen=false or out of view).
        // This keeps the line in the same content coordinate space as the lane and avoids cross-tree transforms.
        // NOTE(observed-bug): When the piano roll is first displayed with no notes, pressing Play shows the
        // cursor line offset to the right by approximately the keyboard width. The line then moves
        // synchronously with the playhead handle but remains advanced by that fixed offset.
        // Likely cause: contentX computed in a parent (global/content) coordinate space without subtracting
        // the piano keyboard panel width, or the line is placed in the ScrollViewer/host space instead of
        // the lane�s inner canvas space. Fix: ensure `contentX` is lane-content-relative (subtract keyboard
        // column actual width) or transform from global to the lane canvas via `TransformToVisual` before set.
        // Re-test with an empty composition (no notes) to catch initialization/measurement timing issues.

        private const int LeftEdgeHandleIndex = -1000;
		private const double AnchorRadius = 3.15;
        private const double MinDxPx = 2.0;
        private const double BaseContentHeight = 56.0; // baseline lane content height
        private const double MinContentHeight = 28.0; // do not collapse too small

        private bool _showLeftEdgeHandle;
        private readonly List<(int index, Point pt)> _anchorScreen = new();
        private readonly Dictionary<int, Ellipse> _anchorVisuals = new();
        private int _hotAnchorIndex = -1;
        private int _dragAnchorIndex = -1;
        private int _selectedAnchorIndex = -1;
        private bool _isDragging;

        // D379 (his order 2026-10-18): the selected GROUP of control points, by index.
        // _selectedAnchorIndex is the one the header indicator and SelectedAnchorChanged
        // speak of — the point last clicked — and is a member of this set when not -1.
        private readonly HashSet<int> _selectedAnchors = new();

        // D379: a box being dragged on the lane's empty space; on release the control
        // points inside it are selected (a plain box replaces, a Shift box adds).
        private bool _isBoxSelecting;
        private bool _boxAddsToSelection;
        private Point _boxSelectStart;
        private Rectangle? _selectionBox;

        // D379 first amendment: a group drag — every selected point moves by ONE
        // displacement, in quarters and in Y, from where it stood at the press.
        private bool _groupDragging;
        private Point _groupDragStartCanvas;
        private readonly Dictionary<int, (double Q, double Y)> _groupDragOrigins = new();

        // Line (segment) drag: grab the plotted curve between two control points and shift
        // that span vertically — both endpoints move together, horizontal position fixed,
        // and the neighbouring spline segments re-solve.
        private const double SegmentGrabPx = 2.0; // ±px pick tolerance to the drawn line
        private const double AnchorSnapPx = 2.0;  // ±px proximity that snaps to a control point
        private int _dragSegmentIndex = -1;        // left control point of the grabbed span; -1 = none
        private bool _segmentDragging;
        private double _segStartMouseY, _segLeftStartY, _segRightStartY;

        // Green (line-coloured) snap marker that rides the line while the pointer hovers within tolerance.
        private Ellipse? _snapDot;
        private static readonly SolidColorBrush HighlightBrush = MakeFrozen(Color.FromRgb(0x02, 0xD1, 0xD4));
        private static SolidColorBrush MakeFrozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        private bool _suppressCurveChangeRedraw;
        private bool _pendingRedraw;
        private Geometry? _curveGeometry; // keep for hot-reload compatibility
        private double _cursorQuarters = -1; // mouse cursor position in quarters for live value display
        private double _playbackBpm = -1; // instantaneous BPM from the player (-1 = not playing)
        private double _externalCursorQuarters = -1; // playhead position in quarters forwarded from PianoRollView (-1 = not set)
        private ICurveChangeSource? _subscribedChangeSource;

        // D378 (his report 2026-10-18, "Undo does not work in the function lanes"): the
        // gesture being recorded for undo — begun at the press that starts a drag, or
        // just before a one-step change, and committed when the gesture ends.
        private CurveUndoableEdit? _activeEdit;

        /// <summary>
        /// Begins recording a gesture on this lane's curve for undo (D378). A gesture
        /// still open — a drag whose release never arrived — is recorded first, so
        /// nothing it changed is lost to the history.
        /// </summary>
        private void BeginCurveEdit(string description)
        {
            _activeEdit?.Commit();
            if (_gestureOpen) GestureEnded?.Invoke(this, EventArgs.Empty);
            _gestureOpen = true;
            CaptureRangeMapForEdit(); // D520
            // A lane hosted outside the piano roll (the sketch's time-shape lane, D450)
            // records nothing here: its gestures would otherwise enter the piano roll's
            // history and, being on a stand-in piece, clear it. Its host records the
            // finished curve in its own history, on GestureEnded.
            if (!RecordsUndo) { _activeEdit = null; return; }
            _activeEdit = CurveUndoableEdit.Begin(description, Composition,
                Curve as IEditablePiecewiseMeteredCurve, AfterCurveRestore);
        }

        /// <summary>
        /// Whether this lane's gestures go into the piano roll's undo history (D378).
        /// True for every lane under the piano roll; false for a lane hosted elsewhere
        /// (D450, the sketch's time-shape lane), whose host records the result itself.
        /// </summary>
        public bool RecordsUndo { get; set; } = true;

        /// <summary>
        /// Whether the lane's readout shows the curve's height as a MIDI value, 0 to 127, in
        /// place of a percentage: true for a voice's mod wheel lane (D281 fourteenth amendment).
        /// </summary>
        public bool ShowsMidiValue { get; set; }

        /// <summary>
        /// Raised when a gesture on the curve has ended (a drag released, an anchor added
        /// or deleted, a span's kind changed) — the moment the piano roll records it for
        /// undo. A host keeping the curve elsewhere copies it out here (D450).
        /// </summary>
        public event EventHandler? GestureEnded;

        private bool _gestureOpen;

        private void CommitCurveEdit()
        {
            if (_gestureOpen)
            {
                _gestureOpen = false;
                GestureEnded?.Invoke(this, EventArgs.Empty);
            }
            _activeEdit?.Commit();
            _activeEdit = null;
        }

        /// <summary>
        /// After an undo or a redo has written a recorded state back into the curve: the
        /// control point indices the lane holds may no longer stand for the same points,
        /// so any drag, the selection and the hover are dropped and the lane redraws.
        /// </summary>
        private void AfterCurveRestore()
        {
            _isDragging = false;
            _segmentDragging = false;
            _dragAnchorIndex = -1;
            _dragSegmentIndex = -1;
            _selectedAnchorIndex = -1;
            _hotAnchorIndex = -1;
            _selectedAnchors.Clear();
            _groupDragging = false;
            _groupDragOrigins.Clear();
            EndBoxSelection();
            if (CurveCanvas != null && CurveCanvas.IsMouseCaptured) CurveCanvas.ReleaseMouseCapture();
            Redraw();
            UpdateHeaderIndicator();
            RaiseSelectedAnchorChanged(null);
        }

        public FunctionChannelLane()
        {
            InitializeComponent();
            Loaded += (_, __) =>
            {
                if (!IsOnScreen) return;
                HookCanvasInput(); HookViewportWidth(); UpdateHeaderLabel(); Redraw(); HookWindowKeys();
            };
            Unloaded += (_, __) => { UnhookViewportWidth(); UnsubscribeCurveEvents(); UnhookWindowKeys(); };
            SizeChanged += (_, __) => { if (!_isDragging) ScheduleRedraw(); };
            PreviewMouseWheel += FunctionChannelLane_PreviewMouseWheel; // E+Wheel per-lane vertical scaling
            Focusable = true;
        }

        // The lane's own size does not change with the window, so the bar's width and the
        // drawn stretch follow the scroller's visible width, as in VelocityAftertouchLane.
        private ScrollViewer? _viewportScroller;

        private void HookViewportWidth()
        {
            UnhookViewportWidth();
            _viewportScroller = this.FindParent<ScrollViewer>();
            if (_viewportScroller != null) _viewportScroller.ScrollChanged += OnViewportScrollChanged;
        }

        private void UnhookViewportWidth()
        {
            if (_viewportScroller != null) _viewportScroller.ScrollChanged -= OnViewportScrollChanged;
            _viewportScroller = null;
        }

        private void OnViewportScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.ViewportWidthChange != 0) ScheduleRedraw();
        }

        private void FunctionChannelLane_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && TryShiftFlatTempoLine(e))
            {
                e.Handled = true;
                return;
            }
            if (!Keyboard.IsKeyDown(Key.E)) return; // only when E is held on this lane
            const double VerticalZoomFactorPerNotch = 1.10;
            double notches = e.Delta / 120.0;
            double factor = notches > 0 ? VerticalZoomFactorPerNotch : (1.0 / VerticalZoomFactorPerNotch);
            double newV = VerticalScale;
            for (int i = 0; i < System.Math.Abs((int)notches); i++) newV *= factor;
            // clamp to sane range
            newV = System.Math.Clamp(newV, 0.25, 5.0);
            if (System.Math.Abs(newV - VerticalScale) > 0.0001)
            {
                VerticalScale = newV;
                Redraw();
            }
            e.Handled = true; // prevent parent/global handlers
        }

        // Ctrl+Wheel on a flat tempo curve shifts the constant line up/down by 2 BPM per notch
        // on the lane's fixed absolute 40..208 BPM range (Composition.TempoLaneBpmMin/Max).
        private bool TryShiftFlatTempoLine(MouseWheelEventArgs e)
        {
            if (Composition == null || Curve is not IEditablePiecewiseMeteredCurve edit) return false;
            if (Curve.Anchors.Count == 0) return false;
            if (!Composition.TryGetFunctionCurve(ChannelId, Composition.TempoCurveName, out var tempoCurve) ||
                !ReferenceEquals(tempoCurve, Curve)) return false;

            const double flatTol = 1e-6;
            double currentY = Curve.Anchors[0].Y;
            for (int i = 1; i < Curve.Anchors.Count; i++)
            {
                if (System.Math.Abs(Curve.Anchors[i].Y - currentY) > flatTol) return false;
            }

            double notches = e.Delta / 120.0;
            double deltaY = notches * 2.0 / (Models.Composition.TempoLaneBpmMax - Models.Composition.TempoLaneBpmMin);
            double newY = System.Math.Clamp(currentY + deltaY, 0.0, 1.0);
            if (System.Math.Abs(newY - currentY) < flatTol) return true;

            // Each notch of the wheel is one undo step (D378).
            BeginCurveEdit("Shift the tempo line");
            for (int i = 0; i < Curve.Anchors.Count; i++)
            {
                var a = Curve.Anchors[i];
                edit.SetAnchor(i, new MeteredAnchor(a.Position, newY, a.In, a.Out));
            }
            CommitCurveEdit();
            return true;
        }

        public string ChannelTypeName => "Function";

        public static readonly DependencyProperty CompositionProperty = DependencyProperty.Register(
            nameof(Composition), typeof(Composition), typeof(FunctionChannelLane), new PropertyMetadata(null, OnViewportChanged));
        public Composition? Composition { get => (Composition?)GetValue(CompositionProperty); set => SetValue(CompositionProperty, value); }

        public static readonly DependencyProperty ViewportCenterX01Property = DependencyProperty.Register(
            nameof(ViewportCenterX01), typeof(double), typeof(FunctionChannelLane), new PropertyMetadata(0.5, OnViewportChanged));
        public double ViewportCenterX01 { get => (double)GetValue(ViewportCenterX01Property); set => SetValue(ViewportCenterX01Property, value); }

        public static readonly DependencyProperty PixelsPerUnitProperty = DependencyProperty.Register(
            nameof(PixelsPerUnit), typeof(double), typeof(FunctionChannelLane), new PropertyMetadata(100.0, OnViewportChanged));
        public double PixelsPerUnit { get => (double)GetValue(PixelsPerUnitProperty); set => SetValue(PixelsPerUnitProperty, value); }

        public static readonly DependencyProperty MeasurePositions01Property = DependencyProperty.Register(
            nameof(MeasurePositions01), typeof(IReadOnlyList<double>), typeof(FunctionChannelLane), new PropertyMetadata(null, OnMeasuresChanged));
        public IReadOnlyList<double>? MeasurePositions01 { get => (IReadOnlyList<double>?)GetValue(MeasurePositions01Property); set => SetValue(MeasurePositions01Property, value); }

        public static readonly DependencyProperty ShowMeasureLinesProperty = DependencyProperty.Register(
            nameof(ShowMeasureLines), typeof(bool), typeof(FunctionChannelLane), new PropertyMetadata(true, OnShowMeasureLinesChanged));
        public bool ShowMeasureLines { get => (bool)GetValue(ShowMeasureLinesProperty); set => SetValue(ShowMeasureLinesProperty, value); }

        public static readonly DependencyProperty HeaderTextProperty = DependencyProperty.Register(
            nameof(HeaderText), typeof(string), typeof(FunctionChannelLane), new PropertyMetadata("Function Lane", OnHeaderTextChanged));
        public string HeaderText { get => (string)GetValue(HeaderTextProperty); set => SetValue(HeaderTextProperty, value); }

        public static readonly DependencyProperty ChannelIdProperty = DependencyProperty.Register(
            nameof(ChannelId), typeof(int), typeof(FunctionChannelLane), new PropertyMetadata(-1));
        public int ChannelId
        {
            get => (int)GetValue(ChannelIdProperty);
            set => SetValue(ChannelIdProperty, value);
        }

        private static void OnHeaderTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is FunctionChannelLane lane)
            {
                lane.UpdateHeaderLabel();
            }
        }

        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
            nameof(IsOpen), typeof(bool), typeof(FunctionChannelLane), new PropertyMetadata(true, OnOpenChanged));
        public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

        public static readonly DependencyProperty CurveProperty = DependencyProperty.Register(
            nameof(Curve), typeof(IPiecewiseMeteredCurve), typeof(FunctionChannelLane), new PropertyMetadata(null, OnCurveChanged));
        public IPiecewiseMeteredCurve? Curve { get => (IPiecewiseMeteredCurve?)GetValue(CurveProperty); set => SetValue(CurveProperty, value); }

        public static readonly DependencyProperty VerticalScaleProperty = DependencyProperty.Register(
            nameof(VerticalScale), typeof(double), typeof(FunctionChannelLane), new PropertyMetadata(1.0, OnViewportChanged));
        public double VerticalScale { get => (double)GetValue(VerticalScaleProperty); set => SetValue(VerticalScaleProperty, value); }

        public static readonly DependencyProperty HorizontalHeaderOffsetProperty = DependencyProperty.Register(
            nameof(HorizontalHeaderOffset), typeof(double), typeof(FunctionChannelLane), new PropertyMetadata(0.0));
        public double HorizontalHeaderOffset { get => (double)GetValue(HorizontalHeaderOffsetProperty); set => SetValue(HorizontalHeaderOffsetProperty, value); }

        public static readonly DependencyProperty HorizontalContentOffsetProperty = DependencyProperty.Register(
            nameof(HorizontalContentOffset), typeof(double), typeof(FunctionChannelLane), new PropertyMetadata(0.0, OnContentOffsetChanged));
        public double HorizontalContentOffset { get => (double)GetValue(HorizontalContentOffsetProperty); set => SetValue(HorizontalContentOffsetProperty, value); }

        // Band of content pixels the last Redraw actually covered (visible
        // viewport ± one viewport of overdraw). While the viewport stays inside
        // this band a scroll-offset change needs NO redraw — everything is drawn
        // in absolute content coordinates and scrolls for free. Rebuilding the
        // full vector content 60×/s during playback scrolling was the dominant
        // source of the ISS-009 stutter (~75 gen0 GCs/s, fps 60→53).
        private double _drawnBandStartPx = double.NaN;
        private double _drawnBandEndPx = double.NaN;

        private static void OnContentOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FunctionChannelLane lane) return;
            double viewport = lane.GetViewportWidth();
            if (viewport <= 0) return; // nothing is visible; the lane is drawn when the window is made wider
            double newStart = (double)e.NewValue;
            if (!double.IsNaN(lane._drawnBandStartPx)
                && newStart >= lane._drawnBandStartPx
                && newStart + viewport <= lane._drawnBandEndPx)
            {
                // Still inside the drawn band: only the header value readout
                // (viewport-center evaluation) depends on the offset.
                lane.UpdateValueDisplay();
                return;
            }
            lane.Redraw();
        }

        public static readonly DependencyProperty IsPlotHoveredProperty = DependencyProperty.Register(
            nameof(IsPlotHovered), typeof(bool), typeof(FunctionChannelLane), new PropertyMetadata(false));
        public bool IsPlotHovered { get => (bool)GetValue(IsPlotHoveredProperty); set => SetValue(IsPlotHoveredProperty, value); }

        /// <summary>The whole header bar toggles open/closed, not only the chevron
        /// button (a click on the button itself is swallowed by the button and never
        /// reaches this handler, so it cannot double-toggle).</summary>
        private void HeaderBar_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
            => IsOpen = !IsOpen;

        private static void OnOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is FunctionChannelLane lane)
            {
                var rd = lane.FindName("ContentRowDef") as RowDefinition;
                lane.OnOpenStateChanged?.Invoke(lane, EventArgs.Empty);
                if (lane.IsOpen)
                {
                    // Restore content first (Redraw sets the row's final pixel height),
                    // then roll the row up from 0 to that height.
                    lane.CurveCanvas.Visibility = Visibility.Visible;
                    lane.Redraw();
                    if (rd != null)
                        LaneRoll.Open(rd, rd.Height.IsAbsolute && rd.Height.Value > 0.5
                            ? rd.Height.Value : lane.ContentHeightPx());
                }
                else if (rd != null)
                {
                    // Roll closed; the content collapses only after the roll completes.
                    LaneRoll.Close(rd, () =>
                    {
                        rd.Height = new GridLength(0);
                        lane.CurveCanvas.Visibility = Visibility.Collapsed;
                        lane.Redraw();
                    });
                }
                else
                {
                    lane.CurveCanvas.Visibility = Visibility.Collapsed;
                    lane.Redraw();
                }
            }
        }
        // Asked for, not drawn at once (2026-10-14): a zoom sets these three in a row and
        // then draws explicitly, which cancels the asked-for draw; until then each set
        // drew the lane again, three times per zoom.
        private static void OnViewportChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        { if (d is FunctionChannelLane lane) lane.ScheduleRedraw(); }
        private static void OnMeasuresChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        { if (d is FunctionChannelLane lane) lane.ScheduleRedraw(); }
        private static void OnShowMeasureLinesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        { if (d is FunctionChannelLane lane) lane.ScheduleRedraw(); }
        private static void OnCurveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is FunctionChannelLane lane)
            {
                lane.UnsubscribeCurveEvents(e.OldValue as IPiecewiseMeteredCurve);
                lane.SubscribeCurveEvents(e.NewValue as IPiecewiseMeteredCurve);
                lane.UpdateHeaderLabel();
                lane.Redraw();
            }
        }

        public event EventHandler? OnOpenStateChanged;
        public void RenderContent() => Redraw();

        private double PixelsPerQuarter => Math.Max(0.0001, PixelsPerUnit);

        private IReadOnlyList<(double Quarters, double Drawn)>? _horizontalWarp;

        /// <summary>
        /// An optional bend of the lane's horizontal scale (ruling D461 first amendment):
        /// knots of (quarters, drawn quarters), both rising from 0 to the lane's total,
        /// joined by straight pieces. A time at <c>q</c> quarters is drawn where the plain
        /// scale would put <c>W(q)</c>, and a pixel is read back through the inverse. Null,
        /// the default, is the plain even scale every other user of the lane has. The
        /// sketch sets it so each member's stretch of a curve stands under that member's
        /// block, whose drawn width is not in proportion to its time where a block is held
        /// open at its minimum width.
        /// </summary>
        public IReadOnlyList<(double Quarters, double Drawn)>? HorizontalWarp
        {
            get => _horizontalWarp;
            set
            {
                _horizontalWarp = value;
                Redraw();
            }
        }

        private IReadOnlyList<double>? _divisionLines;

        /// <summary>
        /// The unit division lines a Shift+click sends a control point to (D472), as times
        /// in the lane's quarters. Null, the default, means the lane's own bar lines, while
        /// it shows them. The sketch sets the times where the members shown meet, the gray
        /// marker lines over its plot.
        /// </summary>
        public IReadOnlyList<double>? DivisionLines
        {
            get => _divisionLines;
            set => _divisionLines = value;
        }

        /// <summary>The division lines in force: the host's, or the bar lines shown.</summary>
        private IReadOnlyList<double> CurrentDivisionLines() =>
            _divisionLines ?? (ShowMeasureLines ? BuildCumulativeMeasureQuarters() : Array.Empty<double>());

        /// <summary>Through the knots from one coordinate to the other: straight between
        /// knots, and at slope 1 past the ends.</summary>
        private static double ThroughKnots(IReadOnlyList<(double Quarters, double Drawn)> knots, double x, bool forward)
        {
            double From(int i) => forward ? knots[i].Quarters : knots[i].Drawn;
            double To(int i) => forward ? knots[i].Drawn : knots[i].Quarters;
            int n = knots.Count;
            if (n == 0) return x;
            if (x <= From(0)) return To(0) + (x - From(0));
            for (int i = 1; i < n; i++)
            {
                if (x > From(i)) continue;
                double span = From(i) - From(i - 1);
                if (span <= 1e-12) return To(i);
                return To(i - 1) + (x - From(i - 1)) / span * (To(i) - To(i - 1));
            }
            return To(n - 1) + (x - From(n - 1));
        }

        private double QuartersToPixels(double quarters) =>
            (_horizontalWarp is { Count: > 1 } w ? ThroughKnots(w, quarters, forward: true) : quarters) * PixelsPerQuarter;

        private double PixelsToQuarters(double pixels)
        {
            double drawn = pixels / PixelsPerQuarter;
            return _horizontalWarp is { Count: > 1 } w ? ThroughKnots(w, drawn, forward: false) : drawn;
        }

        // Every bar's start, with the last bar's end after it (an empty list without a
        // composition). Read from the composition's kept sums (Composition.BarStartQuarters,
        // 2026-12-08): these helpers each summed every bar from the first, once per sample of
        // the drawn line, which made a draw of the lane late in a long piece cost tens of ms.
        private IReadOnlyList<double> BuildCumulativeMeasureQuarters() =>
            Composition?.BarStartQuarters() ?? Array.Empty<double>();

        private static double QuartersAt(StartPositionEx p, Composition comp)
        {
            // Quarters of all prior measures, then intra-measure quarters
            int targetMeasure = Math.Max(1, p.MeasureNumber);
            var starts = comp.BarStartQuarters();
            double quarters = starts[Math.Min(targetMeasure - 1, starts.Count - 1)];
            var cur = comp.Measures[Math.Clamp(targetMeasure - 1, 0, Math.Max(0, comp.Measures.Count - 1))];
            var sig = MeterLookup.SharedTime(cur);
            double qPerBeat = 4.0 / Math.Max(1, sig.BeatUnit);
            double beatIndex0 = Math.Max(0, p.BeatNumber - 1);
            double frac = (p.FractionDenominator > 0) ? (double)p.FractionNumerator / p.FractionDenominator : 0.0;
            quarters += (beatIndex0 + Math.Clamp(frac, 0.0, 0.999)) * qPerBeat;
            return quarters;
        }

        private static readonly int[] AllowedFractionDenominators = [1, 2, 3, 4, 5, 6, 8, 10, 12, 16, 24, 32, 48, 64];

        private StartPositionEx QuartersToPosition(double quarters)
        {
            if (Composition == null || Composition.Measures.Count == 0)
                return StartPositionEx.Create(1, 1, 0, 1);

            // The bar holding the time, found among the kept bar starts by halving
            // (2026-12-08; it was found by walking every bar from the first).
            double q = Math.Max(0, quarters);
            var starts = Composition.BarStartQuarters();
            int barCount = starts.Count - 1;
            if (q < starts[barCount])
            {
                int lo = 0, hi = barCount - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (starts[mid] <= q) lo = mid; else hi = mid - 1;
                }
                var m = Composition.Measures[lo];
                double remaining = q - starts[lo];
                var sig = MeterLookup.SharedTime(m);
                double qPerBeat = 4.0 / Math.Max(1, sig.BeatUnit);
                int beatIndex0 = (int)(remaining / qPerBeat);
                beatIndex0 = Math.Clamp(beatIndex0, 0, Math.Max(0, sig.BeatsPerMeasure - 1));
                double fracOfBeat = (remaining - beatIndex0 * qPerBeat) / qPerBeat;
                fracOfBeat = Math.Clamp(fracOfBeat, 0, 0.999999);

                int bestDen = 1, bestNum = 0;
                double bestErr = double.MaxValue;
                foreach (var den in AllowedFractionDenominators)
                {
                    int num = (int)Math.Round(fracOfBeat * den);
                    if (num >= den) num = den - 1;
                    double err = Math.Abs((double)num / den - fracOfBeat);
                    if (err < bestErr)
                    {
                        bestErr = err; bestDen = den; bestNum = num;
                        if (bestErr < 1e-6) break;
                    }
                }
                return StartPositionEx.Create(m.MeasureNumber, beatIndex0 + 1, Math.Max(0, bestNum), Math.Max(1, bestDen));
            }
            var last = Composition.Measures[^1];
            var lastSig = MeterLookup.SharedTime(last);
            return StartPositionEx.Create(last.MeasureNumber, Math.Max(1, lastSig.BeatsPerMeasure), 0, 1);
        }

        private double TotalQuarters()
        {
            if (Composition == null) return 0;
            var starts = Composition.BarStartQuarters();
            double total = starts[starts.Count - 1];
            return total;
        }

		private double PosToPixelX(StartPositionEx p)
		{
			if (Composition == null) return 0.0;
			return QuartersToPixels(QuartersAt(p, Composition));
		}

		private double PixelToQuarters(double canvasX)
		{
			return PixelsToQuarters(canvasX);
		}

        private double GetParentScrollOffset()
        {
            // Not used for conversion anymore; retained for compatibility
            try
            {
                ScrollViewer? sv = null;
                DependencyObject? current = this;
                while (current != null)
                {
                    if (current is ScrollViewer s) { sv = s; break; }
                    current = VisualTreeHelper.GetParent(current);
                }
                return sv?.HorizontalOffset ?? 0.0;
            }
            catch { return 0.0; }
        }

        /// <summary>
        /// Whether the lane stands in a window now. A lane that does not draws nothing and hooks
        /// nothing. When the piano roll is taken off the screen and put back — the docking
        /// library rebuilds the main window's panes when a docking window is dropped among the
        /// side panels — its channel set builds new lanes, and the old ones, already removed,
        /// still receive the Loaded event raised for the tree they were in. With no scroll area
        /// above it, the old tempo lane took the whole piece for its view and drew all of it:
        /// 0.4 s with a 96-bar piece, for a lane no one could see (his 2026-10-30 report of a
        /// second's wait after the drop).
        /// </summary>
        private bool IsOnScreen => PresentationSource.FromVisual(this) != null;

        private void ScheduleRedraw()
        {
            if (_pendingRedraw || _isDragging || _suppressCurveChangeRedraw) return;
            _pendingRedraw = true;
            // An explicit Redraw in the meantime clears the flag and this one stands down.
            Dispatcher.BeginInvoke(new Action(() => { if (!_pendingRedraw) return; Redraw(); }));
        }

        private void Redraw()
        {
            _pendingRedraw = false;
            if (!IsLoaded || !IsOnScreen) return;
            var redrawTimer = System.Diagnostics.Stopwatch.StartNew();
            Debug.WriteLine($"[FunctionChannelLane] Redraw ChannelId={ChannelId}, IsOpen={IsOpen}, Curve={(Curve != null ? Curve.GetType().Name : "null")}");
            CurveCanvas.Children.Clear();
            _snapDot = null; // the marker lives in CurveCanvas; the clear just removed it
            _anchorScreen.Clear();
            _anchorVisuals.Clear();
            _curveGeometry = null;
            if (!IsOpen) { CurveCanvas.Visibility = Visibility.Collapsed; return; }

            // Ensure no layout transform skew
            CurveCanvas.LayoutTransform = Transform.Identity;

            // Determine content height from vertical scale and apply to container and canvas
            double contentHeight = Math.Max(MinContentHeight, BaseContentHeight * Math.Max(0.1, VerticalScale));
            // Override any XAML MinHeight to allow down-scaling below56
            if (FrameBorder != null)
            {
                FrameBorder.MinHeight = MinContentHeight;
                FrameBorder.Height = contentHeight;
            }
            // Also set the row definition height explicitly (pixel) so Grid honors our scaled size
            if (FindName("ContentRowDef") is RowDefinition rd)
            {
                rd.Height = new GridLength(contentHeight);
            }
            CurveCanvas.Height = contentHeight;

		// Determine viewport/canvas extents using quarter-note coordinate space.
		// PixelsPerUnit = pixels per quarter note, so conversion is: quarters * PixelsPerUnit.
		double viewportWidth = Math.Max(1.0, GetViewportWidth());

		// Constrain the header bar to viewport width so its internal layout
		// (e.g., centered ValueDisplay) stays within the visible area.
		if (HeaderBorder != null)
			HeaderBorder.Width = viewportWidth;

		double h = contentHeight;
		if (h <= 0) return;
		CurveCanvas.Visibility = Visibility.Visible;

		double viewStartPx = 0.0;
		double viewEndPx = viewportWidth;
		double contentWidth = viewportWidth;
		double cullPadPx = viewportWidth;
		double cullStartPx = 0.0;
		double cullEndPx = viewportWidth;
		double domainStartQ = 0.0;
		double domainEndQ = 1.0;
		double viewStartQ = 0.0;
		double viewEndQ = 1.0;

		if (Composition != null)
		{
			double totalQ = TotalQuarters();
			contentWidth = Math.Max(viewportWidth, Math.Max(1.0, QuartersToPixels(totalQ)));
			double maxOffset = Math.Max(0, contentWidth - viewportWidth);
			double scrollPx = Math.Clamp(HorizontalContentOffset, 0, maxOffset);
			viewStartPx = scrollPx;
			viewEndPx = viewStartPx + viewportWidth;
			cullStartPx = Math.Max(0, viewStartPx - cullPadPx);
			cullEndPx = Math.Min(contentWidth, viewEndPx + cullPadPx);

			domainStartQ = 0.0;
			domainEndQ = totalQ;
			if (Curve != null)
			{
				domainStartQ = QuartersAt(Curve.Domain.Start, Composition);
				domainEndQ = QuartersAt(Curve.Domain.End, Composition);
				if (domainEndQ <= domainStartQ) domainEndQ = domainStartQ + 0.001;
			}

			// Sample the curve across the whole cull band (viewport ± one
			// viewport of overdraw), not just the visible viewport, so scroll
			// can travel a full viewport in either direction before the next
			// Redraw is needed (see OnContentOffsetChanged band skip).
			viewStartQ = Math.Max(domainStartQ, Math.Min(domainEndQ, PixelsToQuarters(cullStartPx)));
			viewEndQ = Math.Max(viewStartQ + 1e-6, Math.Min(domainEndQ, PixelsToQuarters(cullEndPx)));

			if (ShowMeasureLines)
			{
				var brush = new SolidColorBrush(Color.FromArgb(200, 200, 200, 200));
				brush.Freeze();
				var cumulativeQ = BuildCumulativeMeasureQuarters();
				for (int mi = 0; mi < cumulativeQ.Count; mi++)
				{
					double worldX = QuartersToPixels(cumulativeQ[mi]);
					if (worldX < cullStartPx || worldX > cullEndPx) continue;
					var mLine = new Line { X1 = worldX, X2 = worldX, Y1 = 0, Y2 = h, Stroke = brush, StrokeThickness = 1, SnapsToDevicePixels = true };
					// Aliased: identical look for 1 px verticals, cheaper raster.
					RenderOptions.SetEdgeMode(mLine, EdgeMode.Aliased);
					CurveCanvas.Children.Add(mLine);
				}
			}
		}

		// Record the pixel band this draw covers, for the offset-change skip.
		if (Composition != null)
		{
			_drawnBandStartPx = cullStartPx;
			_drawnBandEndPx = cullEndPx;
		}
		else
		{
			// No composition: nothing drawn depends on the offset.
			_drawnBandStartPx = double.NegativeInfinity;
			_drawnBandEndPx = double.PositiveInfinity;
		}

		CurveCanvas.Width = contentWidth;
		// Anchor the canvas to the left edge of its parent. Without this the canvas's
		// explicit Width (often much larger than the parent cell) makes WPF center it
		// when arranged under default Stretch alignment, pushing canvas-x=0 off-screen
		// to the left of the FrameBorder clip and hiding the entire plotted curve.
		CurveCanvas.HorizontalAlignment = HorizontalAlignment.Left;

		if (Curve != null && Composition != null)
		{
			double quarterSpan = Math.Max(1e-6, viewEndQ - viewStartQ);
			var pathPoints = new List<Point>();
			// ~1 sample per 2 band pixels (band ≈ 3 viewports since the overdraw
			// change) — indistinguishable at 1 px stroke, halves tessellation
			// and raster cost on the render thread (ISS-009 round 5).
			int sampleCount = (int)Math.Clamp(Math.Round(Math.Max(viewportWidth, cullEndPx - cullStartPx) / 2.0), 256, 16384);
			double sampleCountD = Math.Max(1.0, sampleCount);
			double plotH = Math.Max(1, h - 1);
			// D472: where two control points share a time the line jumps there; it is drawn
			// straight up or down at that time rather than slanted across one sample.
			var jumps = new List<(double Q, double YLeft, double YRight)>();
			for (int k = 0; k + 1 < Curve.Anchors.Count; k++)
			{
				if (PositionComparer.Compare(Curve.Anchors[k].Position, Curve.Anchors[k + 1].Position) != 0) continue;
				jumps.Add((QuartersAt(Curve.Anchors[k].Position, Composition),
					Shown(Curve.Anchors[k].Y), Shown(Curve.Anchors[k + 1].Y)));
			}
			int nextJump = 0;
			for (int i = 0; i <= sampleCount; i++)
			{
				double t01 = i / sampleCountD;
				double qExact = viewStartQ + quarterSpan * t01;
				qExact = Math.Max(domainStartQ, Math.Min(domainEndQ, qExact));
				while (nextJump < jumps.Count && jumps[nextJump].Q <= qExact)
				{
					var jump = jumps[nextJump++];
					if (jump.Q < viewStartQ || pathPoints.Count == 0) continue;
					double jumpX = QuartersToPixels(jump.Q);
					pathPoints.Add(new Point(jumpX, (1.0 - jump.YLeft) * plotH));
					pathPoints.Add(new Point(jumpX, (1.0 - jump.YRight) * plotH));
				}
				var pos = QuartersToPosition(qExact);
				double yNorm = Math.Clamp(Curve.Evaluate(pos), 0, 1);
				double worldX = QuartersToPixels(qExact);
				double ypx = (1.0 - yNorm) * Math.Max(1, h - 1);
				pathPoints.Add(new Point(worldX, ypx));
			}
			if (pathPoints.Count >= 2)
			{
				var geo = new StreamGeometry();
				using var ctx = geo.Open();
				ctx.BeginFigure(pathPoints[0], false, false);
				for (int i = 1; i < pathPoints.Count; i++) ctx.LineTo(pathPoints[i], true, false);
				geo.Freeze();
				_curveGeometry = geo;
				CurveCanvas.Children.Add(new System.Windows.Shapes.Path { Stroke = Brushes.Lime, StrokeThickness = 1, SnapsToDevicePixels = true, Data = geo });
			}
		}

		if (Curve != null && Composition != null)
		{
		for (int i = 0; i < Curve.Anchors.Count; i++)
		{
			var a = Curve.Anchors[i];
			double anchorQ = QuartersAt(a.Position, Composition);
			double canvasX = QuartersToPixels(anchorQ);
			if (canvasX < cullStartPx - AnchorRadius * 2 || canvasX > cullEndPx + AnchorRadius * 2) continue;
			double ypx = (1.0 - Shown(a.Y)) * Math.Max(1, h - 1); // D520: drawn at its shown value
			_anchorScreen.Add((i, new Point(canvasX, ypx)));
			var ellipse = new Ellipse
			{
				Width = AnchorRadius * 2,
				Height = AnchorRadius * 2,
				Fill = (i == _hotAnchorIndex
						|| i == _selectedAnchorIndex
						|| _selectedAnchors.Contains(i)
						|| (_dragSegmentIndex >= 0 && (i == _dragSegmentIndex || i == _dragSegmentIndex + 1)))
					? HighlightBrush : Brushes.Yellow,
				Stroke = Brushes.Black,
				StrokeThickness = 1,
				ToolTip = $"{a.Position} : {a.Y:0.###}"
			};
			CurveCanvas.Children.Add(ellipse);
			_anchorVisuals[i] = ellipse;
			Canvas.SetLeft(ellipse, canvasX - AnchorRadius);
			Canvas.SetTop(ellipse, ypx - AnchorRadius);
		}
		}

		// Left edge handle at domain start
		if (_showLeftEdgeHandle && Curve != null && Composition != null)
		{
			double canvasX = QuartersToPixels(domainStartQ);
			if (canvasX >= cullStartPx - AnchorRadius * 2 && canvasX <= cullEndPx + AnchorRadius * 2)
			{
				var leftSp = Curve.Domain.Start;
				double yLeftNorm = Math.Clamp(Curve.Evaluate(leftSp), 0, 1);
				double yLeft = (1.0 - yLeftNorm) * Math.Max(1, h - 1);
				var edge = new Rectangle { Width = AnchorRadius * 2, Height = AnchorRadius * 2, Fill = Brushes.Yellow, Stroke = Brushes.Black, StrokeThickness = 1 };
				CurveCanvas.Children.Add(edge);
				_anchorScreen.Add((LeftEdgeHandleIndex, new Point(canvasX, yLeft)));
				Canvas.SetLeft(edge, canvasX - AnchorRadius);
				Canvas.SetTop(edge, yLeft - AnchorRadius);
			}
		}

				UpdateHeaderIndicator();
				UpdateValueDisplay();

			// Band redraws should be rare (~once per viewport of scroll) but
			// each one can cost a frame; log slow ones so PlaybackPerf gaps
			// can be correlated with them (ISS-009 instrumentation).
			redrawTimer.Stop();
			if (redrawTimer.Elapsed.TotalMilliseconds > 2.0)
				Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
					"PlaybackPerf", $"LaneRedraw ch={ChannelId} {redrawTimer.Elapsed.TotalMilliseconds:F1}ms");
        }

        private void UpdateHeaderLabel()
        {
            try
            {
                string text = HeaderText;
                if (Curve is PiecewiseCurve pc && !string.IsNullOrWhiteSpace(pc.Title))
                {
                    text = pc.Title!;
                }
                if (string.IsNullOrWhiteSpace(text)) text = "Function Lane";

                // Defer until visual tree is ready
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    var tb = HeaderLabel ?? (FindName("HeaderLabel") as TextBlock);
                    if (tb != null)
                    {
                        tb.Text = text;
                        tb.Visibility = Visibility.Visible;
                        // Ensure normal styling
                        tb.ClearValue(TextBlock.BackgroundProperty);
                        tb.ClearValue(Panel.ZIndexProperty);
                        tb.ClearValue(TextBlock.FontSizeProperty);
                    }

                    // Restore header defaults if previously overridden during diagnostics
                    var hdr = FindName("HeaderBorder") as Border;
                    if (hdr != null)
                    {
                        hdr.ClearValue(Border.BackgroundProperty);
                        hdr.ClearValue(Border.HeightProperty);
                        hdr.ClearValue(Panel.ZIndexProperty);
                        // Do not override the bound TranslateTransform; leave as-is
                    }

                    // Restore lane background if it was overridden during diagnostics
                    this.ClearValue(BackgroundProperty);
                }), System.Windows.Threading.DispatcherPriority.Loaded);
            }
            catch { }
        }

        private void UpdateValueDisplay()
        {
            if (ValueDisplay == null) return;

            if (Curve == null || Composition == null)
            {
                ValueDisplay.Text = string.Empty;
                return;
            }

            try
            {
                double domainStartQ = QuartersAt(Curve.Domain.Start, Composition);
                double domainEndQ = QuartersAt(Curve.Domain.End, Composition);
                if (domainEndQ <= domainStartQ) domainEndQ = domainStartQ + 0.001;

                // Priority: playback BPM > mouse hover > external cursor (playhead) > selected anchor > viewport center
                // During playback, the player passes the actual computed BPM directly � no re-derivation.
                if (_playbackBpm >= 0 && IsTempoCurve())
                {
                    ValueDisplay.Text = $"\u25B6 {_playbackBpm:F0} BPM";
                    return;
                }

                double yNorm;
                if (IsPlotHovered && _cursorQuarters >= 0)
                {
                    double clampedQ = Math.Clamp(_cursorQuarters, domainStartQ, domainEndQ);
                    var cursorPos = QuartersToPosition(clampedQ);
                    yNorm = Math.Clamp(Curve.Evaluate(cursorPos), 0, 1);
                }
                else if (_externalCursorQuarters >= 0)
                {
                    double clampedQ = Math.Clamp(_externalCursorQuarters, domainStartQ, domainEndQ);
                    var cursorPos = QuartersToPosition(clampedQ);
                    yNorm = Math.Clamp(Curve.Evaluate(cursorPos), 0, 1);
                }
                else if (_selectedAnchorIndex >= 0 && _selectedAnchorIndex < Curve.Anchors.Count)
                {
                    yNorm = Shown(Curve.Anchors[_selectedAnchorIndex].Y);
                }
                else
                {
                    // Evaluate at viewport center
                    double viewportWidth = Math.Max(1.0, GetViewportWidth());
                    double centerPx = HorizontalContentOffset + viewportWidth / 2.0;
                    double centerQ = Math.Clamp(PixelsToQuarters(centerPx), domainStartQ, domainEndQ);
                    var centerPos = QuartersToPosition(centerQ);
                    yNorm = Math.Clamp(Curve.Evaluate(centerPos), 0, 1);
                }

                // Format: tempo curves display BPM, a mod wheel lane its MIDI value, others
                // display percentage
                if (IsTempoCurve())
                {
                    double bpm = Models.Composition.TempoBpmFromCurveY(yNorm);
                    ValueDisplay.Text = $"{bpm:F0} BPM";
                }
                else if (ShowsMidiValue)
                {
                    ValueDisplay.Text = Zylafaun.Services.Midi.ModWheelCurveSampler.ValueOf(yNorm).ToString();
                }
                else
                {
                    ValueDisplay.Text = $"{yNorm * 100.0:F0}%";
                }
            }
            catch
            {
                ValueDisplay.Text = string.Empty;
            }
        }

        private bool IsTempoCurve()
        {
            if (Curve == null || Composition == null) return false;
            try
            {
                if (Composition.TryGetFunctionCurve(ChannelId, Composition.TempoCurveName, out var tc)
                    && ReferenceEquals(tc, Curve))
                    return true;
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Set the instantaneous playback BPM as computed by the player.
        /// Pass a negative value to indicate playback has stopped.
        /// </summary>
        public void SetPlaybackBpm(double bpm)
        {
            _playbackBpm = bpm;
            UpdateValueDisplay();
        }

        /// <summary>
        /// Set the external cursor (playhead) position in quarter notes.
        /// Used by PianoRollView to communicate the playhead position to all function lanes.
        /// Pass a negative value to clear.
        /// </summary>
        public void SetCursorQuarters(double quarters)
        {
            _externalCursorQuarters = quarters;
            UpdateValueDisplay();
        }

        private void UpdateHeaderIndicator()
        {
            // Resolve by name to avoid compile-time dependency on x:Name fields
            var circle = this.FindName("HeaderCircle") as Ellipse;
            var leftTxt = this.FindName("LeftSegmentText") as TextBlock;
            var rightTxt = this.FindName("RightSegmentText") as TextBlock;

            if (Curve == null || circle == null || leftTxt == null || rightTxt == null)
                return;

            if (_selectedAnchorIndex < 0 || _selectedAnchorIndex >= Curve.Anchors.Count)
            {
                circle.Fill = Brushes.Transparent;
                leftTxt.Text = string.Empty;
                rightTxt.Text = string.Empty;
                return;
            }

            circle.Fill = Brushes.Red;
            leftTxt.Text = _selectedAnchorIndex > 0 && Curve.Segments.Count >= _selectedAnchorIndex
                ? Curve.Segments[_selectedAnchorIndex - 1].Kind.ToString()
                : string.Empty;
            rightTxt.Text = _selectedAnchorIndex < Curve.Anchors.Count - 1 && Curve.Segments.Count >= _selectedAnchorIndex + 1
                ? Curve.Segments[_selectedAnchorIndex].Kind.ToString()
                : string.Empty;
        }

        // Input handling
        private void HookCanvasInput()
        {
            if (CurveCanvas == null) return;
            CurveCanvas.MouseLeftButtonDown -= CurveCanvas_MouseLeftButtonDown;
            CurveCanvas.MouseLeftButtonDown += CurveCanvas_MouseLeftButtonDown;
            CurveCanvas.MouseMove -= CurveCanvas_MouseMove;
            CurveCanvas.MouseMove += CurveCanvas_MouseMove;
            CurveCanvas.MouseLeftButtonUp -= CurveCanvas_MouseLeftButtonUp;
            CurveCanvas.MouseLeftButtonUp += CurveCanvas_MouseLeftButtonUp;
            CurveCanvas.MouseRightButtonDown -= CurveCanvas_MouseRightButtonDown;
            CurveCanvas.MouseRightButtonDown += CurveCanvas_MouseRightButtonDown;
            CurveCanvas.MouseEnter -= CurveCanvas_MouseEnter;
            CurveCanvas.MouseEnter += CurveCanvas_MouseEnter;
            CurveCanvas.MouseLeave -= CurveCanvas_MouseLeave;
            CurveCanvas.MouseLeave += CurveCanvas_MouseLeave;
            CurveCanvas.LostMouseCapture -= CurveCanvas_LostMouseCapture;
            CurveCanvas.LostMouseCapture += CurveCanvas_LostMouseCapture;
            this.KeyDown -= FunctionChannelLane_KeyDown;
            this.KeyDown += FunctionChannelLane_KeyDown;
        }

        private void CurveCanvas_MouseEnter(object sender, MouseEventArgs e) => IsPlotHovered = true;

        private void CurveCanvas_MouseLeave(object sender, MouseEventArgs e)
        {
            IsPlotHovered = false;
            _cursorQuarters = -1;
            CurveCanvas.Cursor = Cursors.Arrow;
            if (_hotAnchorIndex != -1) { _hotAnchorIndex = -1; Redraw(); } // un-highlight + clear marker
            else HideSnapDot();
            UpdateValueDisplay();
        }

        private void CurveCanvas_LostMouseCapture(object? sender, MouseEventArgs e)
        {
            _isDragging = false;
            _dragAnchorIndex = -1;
            _segmentDragging = false;
            _dragSegmentIndex = -1;
            // Do NOT clear _selectedAnchorIndex to keep indicator persistent
            UpdateHeaderIndicator();
        }

        private void FunctionChannelLane_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Delete) return;
            if (Curve is not IEditablePiecewiseMeteredCurve edit) return;
            int count = Curve?.Anchors.Count ?? 0;

            // D379 first amendment: a group of two or more goes together, the first and
            // last points of the line excepted; one undo step. Highest index first, so
            // each removal leaves the lower indices where they are.
            if (_selectedAnchors.Count > 1)
            {
                var removable = _selectedAnchors.Where(i => i > 0 && i < count - 1).OrderByDescending(i => i).ToList();
                if (removable.Count == 0) return;
                BeginCurveEdit("Delete the selected control points");
                try
                {
                    _suppressCurveChangeRedraw = true;
                    foreach (int i in removable) edit.RemoveAnchorAt(i);
                }
                finally { _suppressCurveChangeRedraw = false; }
                CommitCurveEdit();
                _selectedAnchors.Clear();
                _selectedAnchorIndex = -1;
                _hotAnchorIndex = -1;
                Redraw();
                UpdateHeaderIndicator();
                RaiseSelectedAnchorChanged(null);
                e.Handled = true;
                return;
            }

            // Target the highlighted (hovered/snapped) control point; fall back to the
            // click-selected one. The first and last control points cannot be removed.
            int target = _hotAnchorIndex >= 0 ? _hotAnchorIndex : _selectedAnchorIndex;
            if (target > 0 && target < count - 1)
            {
                BeginCurveEdit("Delete a control point");
                edit.RemoveAnchorAt(target);
                CommitCurveEdit();
                if (_hotAnchorIndex == target) _hotAnchorIndex = -1;
                ReindexSelectionAfterRemoval(target);
                e.Handled = true;
            }
        }

        /// <summary>
        /// After one control point is removed, the points above it move down one index:
        /// the selection follows them, and the removed point leaves it.
        /// </summary>
        private void ReindexSelectionAfterRemoval(int removed)
        {
            var kept = _selectedAnchors.Where(i => i != removed).Select(i => i > removed ? i - 1 : i).ToList();
            _selectedAnchors.Clear();
            foreach (int i in kept) _selectedAnchors.Add(i);
            if (_selectedAnchorIndex == removed) _selectedAnchorIndex = -1;
            else if (_selectedAnchorIndex > removed) _selectedAnchorIndex--;
        }

        private void CurveCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            if (Curve == null || Composition == null) return;
            var pos = e.GetPosition(CurveCanvas);

            // D520: Alt+click anywhere on the lane opens its range-scale slider.
            if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0)
            {
                OpenRangeScaleSlider();
                e.Handled = true;
                return;
            }

            // Ctrl is add-a-point mode, and the ONLY way to add a control point: Ctrl+click
            // close to the line drops one ON the line at the pointer. Ctrl never grabs.
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                // D472: Ctrl+Shift+click on a point adds it to the group, or takes it out
                // (D379's Shift+click, moved when Shift+click went to the division lines).
                int toggled = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? HitAnchor(pos) : -1;
                if (toggled >= 0)
                {
                    ToggleInGroup(toggled);
                    e.Handled = true;
                    return;
                }
                if (Curve is IEditablePiecewiseMeteredCurve editAdd && HitSegment(pos) >= 0 && HitAnchor(pos) < 0)
                {
                    BeginCurveEdit("Add a control point");
                    AddPointOnLine(editAdd, pos);
                    CommitCurveEdit();
                }
                e.Handled = true;
                return;
            }

            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            int hit = HitAnchor(pos);
            if (hit >= 0)
            {
                if (shift)
                {
                    // D472 (his words 2026-11-08): Shift+click sends the point sideways to
                    // the nearest unit division line. No drag starts.
                    if (Curve is IEditablePiecewiseMeteredCurve snapEdit)
                        SnapAnchorToDivisionLine(snapEdit, hit);
                    e.Handled = true;
                    return;
                }

                if (_selectedAnchors.Count > 1 && _selectedAnchors.Contains(hit) && Curve is IEditablePiecewiseMeteredCurve)
                {
                    // D379 first amendment: a press on a point of the group drags the group.
                    _selectedAnchorIndex = hit;
                    BeginGroupDrag(pos);
                    e.Handled = true;
                    return;
                }

                _selectedAnchors.Clear();
                _selectedAnchors.Add(hit);
                _selectedAnchorIndex = hit;
                _isDragging = true;
                _dragAnchorIndex = hit;
                BeginCurveEdit("Move a control point");
                CurveCanvas.CaptureMouse();
                Redraw();
                UpdateHeaderIndicator(); // ensure indicator shows immediately
                RaiseSelectedAnchorChanged(Curve.Anchors.ElementAtOrDefault(_selectedAnchorIndex));
                e.Handled = true;
                return;
            }

            // A click on the plotted line away from any anchor grabs that segment for a
            // vertical drag.
            // (D520 first amendment: with Shift held the press is not a grab of the line; it
            // falls through to the Shift box below, whose bare click opens the move-all slider.)
            int seg = shift ? -1 : HitSegment(pos);
            if (seg >= 0 && Curve is IEditablePiecewiseMeteredCurve)
            {
                BeginCurveEdit("Move a span of the line");
                BeginSegmentDrag(seg, pos);
                e.Handled = true;
                return;
            }

            // D379: a press on the lane's empty space starts a selection box. A plain box
            // replaces the selection (so a bare click on empty space clears it); a Shift
            // box adds to it.
            if (Curve is IEditablePiecewiseMeteredCurve)
            {
                StartBoxSelection(pos, addToSelection: shift);
                e.Handled = true;
            }
        }

        // Ctrl+click's landing: drop a point ON the line (the curve's own value there) so
        // the line's shape is unchanged, then select it. Adding never drags/moves the line.
        private void AddPointOnLine(IEditablePiecewiseMeteredCurve edit, Point pos)
        {
            if (Curve == null || Composition == null) return;
            var sp = QuartersToPosition(ApplySnapToQuarters(PixelToQuarters(pos.X)));
            if (PositionComparer.Compare(sp, Curve.Domain.Start) < 0) sp = Curve.Domain.Start;
            else if (PositionComparer.Compare(sp, Curve.Domain.End) > 0) sp = Curve.Domain.End;
            // Two points at one time are the sides of a jump (D472), made only by Shift+click;
            // an added point never lands on a time a point already holds.
            if (Curve.Anchors.Any(a => PositionComparer.Compare(a.Position, sp) == 0))
            {
                LogLane("A control point already stands at that time; none was added.");
                return;
            }
            // D520: the new point's set value is the line's set-value height there, so the
            // drawn line is unchanged whatever the range scale.
            double yOnLine = Math.Clamp(Scaled?.EvaluateSetValue(sp) ?? Curve.Evaluate(sp), 0, 1);
            try
            {
                _suppressCurveChangeRedraw = true;
                edit.InsertAnchor(sp, yOnLine);
            }
            finally { _suppressCurveChangeRedraw = false; }
            // A freshly added point is NOT selected/highlighted — it looks like every other
            // unselected point on the line until the user hovers or selects it. The group,
            // whose indices the insertion has shifted, is dropped with it.
            _selectedAnchorIndex = -1;
            _selectedAnchors.Clear();
            _hotAnchorIndex = -1;
            Redraw();
            UpdateHeaderIndicator();
            RaiseSelectedAnchorChanged(null);
        }

        /// <summary>
        /// D379's one-point group gesture, on Ctrl+Shift+click since D472: adds the point to
        /// the group, or takes it out if it is already there. No drag starts.
        /// </summary>
        private void ToggleInGroup(int hit)
        {
            if (Curve == null) return;
            if (!_selectedAnchors.Remove(hit)) _selectedAnchors.Add(hit);
            _selectedAnchorIndex = _selectedAnchors.Contains(hit) ? hit
                : _selectedAnchors.Count > 0 ? _selectedAnchors.Max() : -1;
            Redraw();
            UpdateHeaderIndicator();
            RaiseSelectedAnchorChanged(_selectedAnchorIndex >= 0 ? Curve.Anchors.ElementAtOrDefault(_selectedAnchorIndex) : null);
        }

        /// <summary>
        /// A point this close to a division line, in quarters, stands on it (D472): one
        /// sixty-fourth of a quarter, the finest grid a control point is placed on. A line
        /// at an exact third of the piece and a point stored on that grid differ by less.
        /// </summary>
        private const double OnLineQ = 1.0 / 64;

        /// <summary>True when control points <paramref name="i"/> and <paramref name="j"/>
        /// stand at the same time: the two sides of a jump (D472).</summary>
        private bool SamePlace(int i, int j) =>
            Curve != null && i >= 0 && j >= 0 && i < Curve.Anchors.Count && j < Curve.Anchors.Count &&
            PositionComparer.Compare(Curve.Anchors[i].Position, Curve.Anchors[j].Position) == 0;

        /// <summary>
        /// D472 (his words 2026-11-08: "shift-clicking a control point in a function lane
        /// should cause that point to shift horizontally to the closest unit division line.
        /// This should be possible from both the right and the left so that we could have
        /// two control points at the same vertical position resulting in a discontinuity in
        /// the curve"). The point keeps its height and moves in time only, to the division
        /// line nearest it ON SCREEN among those between its two neighbours, a neighbour's
        /// own place included: a point brought onto a line its neighbour already stands on
        /// makes the two sides of a jump, the line rising or falling straight up there. It
        /// never passes a neighbour, the first and last points keep their time, and no line
        /// takes a third point. The point is selected alone afterwards. One gesture (one undo
        /// step in the piano roll; the sketch stores it).
        /// </summary>
        internal bool SnapAnchorToDivisionLine(IEditablePiecewiseMeteredCurve edit, int index)
        {
            if (Curve == null || Composition == null) return false;
            int last = Curve.Anchors.Count - 1;
            if (index <= 0 || index >= last)
            {
                LogLane("The first and last control points keep their time; a Shift+click moves only the points between them.");
                return false;
            }

            var anchor = Curve.Anchors[index];
            double q = QuartersAt(anchor.Position, Composition);
            double leftQ = QuartersAt(Curve.Anchors[index - 1].Position, Composition);
            double rightQ = QuartersAt(Curve.Anchors[index + 1].Position, Composition);
            // A neighbour already paired at its own place is a jump: a third point may not join it.
            bool leftTaken = SamePlace(index - 1, index - 2);
            bool rightTaken = SamePlace(index + 1, index + 2);

            double? best = null;
            double bestPx = double.PositiveInfinity;
            double pointPx = QuartersToPixels(q);
            foreach (double line in CurrentDivisionLines())
            {
                if (line < leftQ - OnLineQ || line > rightQ + OnLineQ) continue;
                if (Math.Abs(line - leftQ) <= OnLineQ && (leftTaken || index - 1 == 0)) continue;
                if (Math.Abs(line - rightQ) <= OnLineQ && (rightTaken || index + 1 == last)) continue;
                double px = Math.Abs(QuartersToPixels(line) - pointPx);
                // Equally near two lines: the earlier one.
                if (px < bestPx - 1e-9) { best = line; bestPx = px; }
            }
            if (best is not double target)
            {
                LogLane("No division line lies between this point's neighbours; the point stays where it is.");
                return false;
            }
            if (Math.Abs(target - q) <= OnLineQ)
            {
                LogLane("The point already stands on the nearest division line.");
                return false;
            }

            // Onto a neighbour's own place: take that place exactly, so the two are one time.
            var place = Math.Abs(target - leftQ) <= OnLineQ ? Curve.Anchors[index - 1].Position
                : Math.Abs(target - rightQ) <= OnLineQ ? Curve.Anchors[index + 1].Position
                : QuartersToPosition(target);

            BeginCurveEdit("Move a control point to the nearest division line");
            try
            {
                _suppressCurveChangeRedraw = true;
                edit.SetAnchor(index, new MeteredAnchor(place, anchor.Y, anchor.In, anchor.Out));
            }
            finally { _suppressCurveChangeRedraw = false; }
            CommitCurveEdit();

            _selectedAnchors.Clear();
            _selectedAnchors.Add(index);
            _selectedAnchorIndex = index;
            _hotAnchorIndex = -1;
            Redraw();
            UpdateHeaderIndicator();
            RaiseSelectedAnchorChanged(Curve.Anchors.ElementAtOrDefault(index));
            bool jump = SamePlace(index, index - 1) || SamePlace(index, index + 1);
            LogLane(jump
                ? "Control point moved onto the division line beside its neighbour: the line jumps there."
                : "Control point moved to the nearest division line.");
            return true;
        }

        private static void LogLane(string message)
        {
            try { Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Function lane", message); }
            catch { }
        }

        private void BeginSegmentDrag(int segIndex, Point pos)
        {
            if (Curve == null || Composition == null) return;
            if (segIndex < 0 || segIndex + 1 >= Curve.Anchors.Count) return;

            _dragSegmentIndex = segIndex;
            _segmentDragging = true;
            _selectedAnchorIndex = -1; // a span, not a single control point, is grabbed
            _selectedAnchors.Clear();
            _hotAnchorIndex = -1;

            _segStartMouseY = YFromCanvas(pos.Y);
            _segLeftStartY = Curve.Anchors[segIndex].Y;
            _segRightStartY = Curve.Anchors[segIndex + 1].Y;

            CurveCanvas.CaptureMouse();
            Redraw();
            RaiseSelectedAnchorChanged(null);
        }

        private void UpdateSegmentDrag(IEditablePiecewiseMeteredCurve edit, Point pos)
        {
            if (Curve == null || Composition == null) return;
            int i = _dragSegmentIndex;
            if (i < 0 || i + 1 >= Curve.Anchors.Count) return;

            // Vertical drag only: shift the whole span, both endpoints together, keeping it
            // rigid and inside [0,1]. Horizontal position is untouched; the neighbouring
            // spline segments re-solve from the moved endpoints.
            double dy = SetDeltaFromShown(YFromCanvas(pos.Y) - _segStartMouseY);
            double dyMin = -Math.Min(_segLeftStartY, _segRightStartY);
            double dyMax = 1.0 - Math.Max(_segLeftStartY, _segRightStartY);
            dy = Math.Clamp(dy, dyMin, dyMax);

            var newLeft = Curve.Anchors[i] with { Y = Math.Clamp(_segLeftStartY + dy, 0, 1) };
            var newRight = Curve.Anchors[i + 1] with { Y = Math.Clamp(_segRightStartY + dy, 0, 1) };

            try
            {
                _suppressCurveChangeRedraw = true;
                edit.SetAnchor(i, newLeft);
                edit.SetAnchor(i + 1, newRight);
            }
            finally { _suppressCurveChangeRedraw = false; }

            _cursorQuarters = PixelToQuarters(pos.X);
            Redraw(); // live: the span and its endpoints follow the mouse vertically
        }

        // ===== D379: a group of control points — box selection, group drag, group menu =====

        /// <summary>
        /// Begins dragging the selected group from a press at <paramref name="pos"/>: every
        /// selected point's place in quarters and in Y is remembered, and the drag moves
        /// all of them by one displacement from there (D379 first amendment, item 1).
        /// </summary>
        private void BeginGroupDrag(Point pos)
        {
            if (Curve == null || Composition == null) return;
            _groupDragOrigins.Clear();
            foreach (int i in _selectedAnchors)
            {
                if (i < 0 || i >= Curve.Anchors.Count) continue;
                var a = Curve.Anchors[i];
                _groupDragOrigins[i] = (QuartersAt(a.Position, Composition), a.Y);
            }
            if (_groupDragOrigins.Count == 0) return;
            _groupDragging = true;
            _groupDragStartCanvas = pos;
            _hotAnchorIndex = -1;
            HideSnapDot();
            BeginCurveEdit("Move the selected control points");
            CurveCanvas.CaptureMouse();
            Redraw();
            UpdateHeaderIndicator();
            RaiseSelectedAnchorChanged(Curve.Anchors.ElementAtOrDefault(_selectedAnchorIndex));
        }

        /// <summary>
        /// Moves the group rigidly: one displacement in quarters and one in Y, clamped so
        /// that no selected point passes an unselected neighbour or leaves the line's
        /// range, and none leaves the lane's top or bottom. The first and last points of
        /// the line keep their time and move up and down only, as they do alone.
        /// </summary>
        private void UpdateGroupDrag(IEditablePiecewiseMeteredCurve edit, Point pos)
        {
            if (Curve == null || Composition == null || _groupDragOrigins.Count == 0) return;
            int last = Curve.Anchors.Count - 1;
            // The difference of two readings, not a reading of the difference: the same
            // on the plain scale, and right where a HorizontalWarp bends it.
            double dq = PixelsToQuarters(pos.X) - PixelsToQuarters(_groupDragStartCanvas.X);
            double dy = SetDeltaFromShown(YFromCanvas(pos.Y) - YFromCanvas(_groupDragStartCanvas.Y));

            double minDxQ = MinDxPx / Math.Max(1e-12, PixelsPerQuarter);
            double dqMin = double.NegativeInfinity, dqMax = double.PositiveInfinity;
            double dyMin = double.NegativeInfinity, dyMax = double.PositiveInfinity;
            bool heldInTime = false;
            foreach (var (i, origin) in _groupDragOrigins)
            {
                dyMin = Math.Max(dyMin, -origin.Y);
                dyMax = Math.Min(dyMax, 1.0 - origin.Y);
                if (i == 0 || i == last) continue; // an endpoint holds its time
                // D472: a side of a jump whose other side is not in the group holds the
                // jump's time, and the group, moving rigidly, holds its time with it.
                if ((SamePlace(i, i - 1) && !_groupDragOrigins.ContainsKey(i - 1)) ||
                    (SamePlace(i, i + 1) && !_groupDragOrigins.ContainsKey(i + 1)))
                {
                    heldInTime = true;
                    continue;
                }

                // The nearest UNSELECTED neighbour on each side bounds the move; a
                // selected neighbour moves along and is no bound. The line's endpoints
                // bound it in any case, since they do not move in time.
                int left = i - 1;
                while (left > 0 && _groupDragOrigins.ContainsKey(left)) left--;
                int right = i + 1;
                while (right < last && _groupDragOrigins.ContainsKey(right)) right++;
                double leftQ = QuartersAt(Curve.Anchors[left].Position, Composition) + minDxQ * (i - left);
                double rightQ = QuartersAt(Curve.Anchors[right].Position, Composition) - minDxQ * (right - i);
                dqMin = Math.Max(dqMin, leftQ - origin.Q);
                dqMax = Math.Min(dqMax, rightQ - origin.Q);
            }
            dq = heldInTime || dqMin > dqMax ? 0 : Math.Clamp(dq, dqMin, dqMax);
            dy = dyMin > dyMax ? 0 : Math.Clamp(dy, dyMin, dyMax);

            try
            {
                _suppressCurveChangeRedraw = true;
                foreach (var (i, origin) in _groupDragOrigins)
                {
                    if (i < 0 || i > last) continue;
                    var a = Curve.Anchors[i];
                    bool endpoint = i == 0 || i == last;
                    // A group held in time keeps each place exactly, never moved since the
                    // press (a jump's two sides stay one time).
                    var sp = endpoint || heldInTime ? a.Position : QuartersToPosition(origin.Q + dq);
                    edit.SetAnchor(i, new MeteredAnchor(sp, Math.Clamp(origin.Y + dy, 0, 1), a.In, a.Out));
                }
            }
            finally { _suppressCurveChangeRedraw = false; }

            _cursorQuarters = PixelToQuarters(pos.X);
            Redraw();
            UpdateValueDisplay();
        }

        private void EndGroupDrag()
        {
            _groupDragging = false;
            _groupDragOrigins.Clear();
            if (CurveCanvas.IsMouseCaptured) CurveCanvas.ReleaseMouseCapture();
            CommitCurveEdit();
            Redraw();
            RaiseSelectedAnchorChanged(Curve?.Anchors.ElementAtOrDefault(_selectedAnchorIndex));
        }

        /// <summary>
        /// Starts a selection box at <paramref name="start"/> (D379): the same dashed
        /// box the note lanes draw. On release the control points inside it are
        /// selected, replacing the selection or, with Shift, adding to it.
        /// </summary>
        private void StartBoxSelection(Point start, bool addToSelection)
        {
            _isBoxSelecting = true;
            _boxAddsToSelection = addToSelection;
            _boxSelectStart = start;
            _hotAnchorIndex = -1;
            HideSnapDot();
            _selectionBox = new Rectangle
            {
                Stroke = new SolidColorBrush(Color.FromRgb(0, 200, 255)),
                StrokeThickness = 2,
                Fill = new SolidColorBrush(Color.FromArgb(30, 0, 200, 255)),
                StrokeDashArray = new DoubleCollection { 4, 2 },
                IsHitTestVisible = false,
                Width = 0,
                Height = 0
            };
            CurveCanvas.Children.Add(_selectionBox);
            Canvas.SetLeft(_selectionBox, start.X);
            Canvas.SetTop(_selectionBox, start.Y);
            CurveCanvas.CaptureMouse();
        }

        private void UpdateBoxSelection(Point current)
        {
            if (_selectionBox == null) return;
            Canvas.SetLeft(_selectionBox, Math.Min(_boxSelectStart.X, current.X));
            Canvas.SetTop(_selectionBox, Math.Min(_boxSelectStart.Y, current.Y));
            _selectionBox.Width = Math.Abs(current.X - _boxSelectStart.X);
            _selectionBox.Height = Math.Abs(current.Y - _boxSelectStart.Y);
        }

        private void CompleteBoxSelection()
        {
            // D520 first amendment: a Shift+click that drew no box (pressed and released in
            // one place, off any control point) opens the lane's move-all slider and leaves
            // the selection as it was. A Shift+drag still draws the box that adds to it.
            if (_selectionBox != null && _boxAddsToSelection && _selectionBox.Width < 3 && _selectionBox.Height < 3)
            {
                EndBoxSelection();
                OpenMoveAllSlider();
                return;
            }
            if (_selectionBox != null)
            {
                var box = new Rect(Canvas.GetLeft(_selectionBox), Canvas.GetTop(_selectionBox),
                    _selectionBox.Width, _selectionBox.Height);
                if (!_boxAddsToSelection) _selectedAnchors.Clear();
                foreach (var (index, pt) in _anchorScreen)
                    if (index >= 0 && box.Contains(pt)) _selectedAnchors.Add(index);
            }
            EndBoxSelection();
            _selectedAnchorIndex = _selectedAnchors.Count > 0 ? _selectedAnchors.Min() : -1;
            Redraw();
            UpdateHeaderIndicator();
            RaiseSelectedAnchorChanged(_selectedAnchorIndex >= 0 ? Curve?.Anchors.ElementAtOrDefault(_selectedAnchorIndex) : null);
        }

        private void EndBoxSelection()
        {
            _isBoxSelecting = false;
            if (_selectionBox != null)
            {
                CurveCanvas?.Children.Remove(_selectionBox);
                _selectionBox = null;
            }
            if (CurveCanvas != null && CurveCanvas.IsMouseCaptured && !_isDragging && !_segmentDragging && !_groupDragging)
                CurveCanvas.ReleaseMouseCapture();
        }

        /// <summary>
        /// The right-click menu for a group (D379 first amendment, item 3): one choice,
        /// straight or curved, applied to every span from the lowest selected point to
        /// the highest — the stretch the selection bounds. One undo step.
        /// </summary>
        private ContextMenu BuildGroupCurveTypeMenu(IEditablePiecewiseMeteredCurve edit)
        {
            var menu = new ContextMenu { Style = (Style)Application.Current.Resources["DarkContextMenuStyle"] };
            int lo = _selectedAnchors.Min(), hi = _selectedAnchors.Max();
            var spans = Enumerable.Range(lo, Math.Max(0, hi - lo))
                .Where(s => s >= 0 && s < (Curve?.Segments.Count ?? 0)).ToList();
            menu.Items.Add(new MenuItem
            {
                Header = spans.Count == 1 ? "The span between the selected points" : $"The {spans.Count} spans between the selected points",
                IsEnabled = false,
                Style = (Style)Application.Current.Resources["DarkMenuItemStyle"]
            });
            foreach (var (label, kind) in new (string, CurveSegmentKind)[] { ("Linear", CurveSegmentKind.Linear), ("Curve", CurveSegmentKind.CubicBezier) })
            {
                bool allThisKind = spans.Count > 0 && spans.All(s => (Curve!.Segments[s].Kind == CurveSegmentKind.Linear) == (kind == CurveSegmentKind.Linear));
                var mi = new MenuItem { Header = label, IsCheckable = true, IsChecked = allThisKind, Style = (Style)Application.Current.Resources["DarkMenuItemStyle"] };
                if (allThisKind) mi.FontWeight = FontWeights.Bold;
                mi.Click += (_, __) =>
                {
                    if (spans.Count == 0) return;
                    BeginCurveEdit("Change the selected spans' kind");
                    try
                    {
                        _suppressCurveChangeRedraw = true;
                        foreach (int s in spans)
                        {
                            SegmentParams newParams = kind == CurveSegmentKind.Linear ? new LinearParams() : new CubicBezierParams();
                            edit.SetSegmentKindAfterAnchor(s, kind, newParams);
                        }
                    }
                    finally { _suppressCurveChangeRedraw = false; }
                    CommitCurveEdit();
                    Redraw();
                    UpdateHeaderIndicator();
                };
                menu.Items.Add(mi);
            }
            return menu;
        }

		private double ApplySnapToQuarters(double quarters)
		{
			var snap = GetSnapSettings();
			if (!snap.enabled || snap.option == null) return quarters;
			double quantum = snap.option.Label switch
			{
				"Whole" => 4.0,
				"1/2" => 2.0,
				"1/4" => 1.0,
				"1/8" => 0.5,
				"1/16" => 0.25,
				_ => 0.0
			};
			if (quantum <= 0) return quarters;
			return Math.Round(quarters / quantum) * quantum;
		}

        private (bool enabled, PianoRollViewModel.SnapOption? option) GetSnapSettings()
        {
            try
            {
                DependencyObject? current = this;
                while (current != null)
                {
                    if (current is FrameworkElement fe && fe.DataContext is PianoRollViewModel vm)
						return (vm.SnapEnabled, vm.SelectedSnapTo);
                    current = VisualTreeHelper.GetParent(current);
                }
            }
            catch { }
			return (false, null);
        }

		private void CurveCanvas_MouseMove(object sender, MouseEventArgs e)
		{
			if (Curve == null || Composition == null) return;
			var pos = e.GetPosition(CurveCanvas);
			if (_isBoxSelecting)
			{
				UpdateBoxSelection(pos);
				e.Handled = true;
				return;
			}
			if (_groupDragging && Curve is IEditablePiecewiseMeteredCurve groupEdit)
			{
				UpdateGroupDrag(groupEdit, pos);
				e.Handled = true;
				return;
			}
			if (_segmentDragging && _dragSegmentIndex >= 0 && Curve is IEditablePiecewiseMeteredCurve segEdit)
			{
				UpdateSegmentDrag(segEdit, pos);
				e.Handled = true;
				return;
			}
			if (_isDragging && _dragAnchorIndex >= 0 && Curve is IEditablePiecewiseMeteredCurve edit)
			{
				bool isEndpoint = _dragAnchorIndex == 0 || _dragAnchorIndex == Curve.Anchors.Count - 1;
				// D472: one side of a jump holds the jump's time while dragged, as an end does;
				// the minimum gap from its neighbours would otherwise push it off the line.
				bool inJump = SamePlace(_dragAnchorIndex, _dragAnchorIndex - 1) || SamePlace(_dragAnchorIndex, _dragAnchorIndex + 1);
				double clampedQ;
				if (isEndpoint || inJump)
				{
					// The first/last control point fixes the domain span: it moves vertically
					// only, keeping its time position.
					clampedQ = QuartersAt(Curve.Anchors[_dragAnchorIndex].Position, Composition);
				}
				else
				{
					double curQ = PixelToQuarters(pos.X);
					double minDxQ = MinDxPx / Math.Max(1e-12, PixelsPerQuarter);
					double leftQ = QuartersAt(Curve.Anchors[_dragAnchorIndex - 1].Position, Composition) + minDxQ;
					double rightQ = QuartersAt(Curve.Anchors[_dragAnchorIndex + 1].Position, Composition) - minDxQ;
					clampedQ = Math.Clamp(curQ, leftQ, rightQ);
				}
				var old = Curve.Anchors[_dragAnchorIndex];
				// A held time is kept exactly, not re-read through quarters.
				var sp = isEndpoint || inJump ? old.Position : QuartersToPosition(clampedQ);
				var updated = new MeteredAnchor(sp, SetValueFromShown(YFromCanvas(pos.Y), old.Y), old.In, old.Out);
				try
				{
					_suppressCurveChangeRedraw = true;
					edit.SetAnchor(_dragAnchorIndex, updated);
				}
				finally
				{
					_suppressCurveChangeRedraw = false;
				}
				// Live visual update
				if (_anchorVisuals.TryGetValue(_dragAnchorIndex, out var ellipse))
				{
					double canvasX = QuartersToPixels(clampedQ);
					double yNorm = Shown(Math.Clamp(updated.Y, 0, 1));
					double newYpx = (1.0 - yNorm) * Math.Max(1, (FrameBorder?.ActualHeight > 0 ? FrameBorder.ActualHeight : (ActualHeight > 16 ? ActualHeight - 16 : BaseContentHeight)) - 1);
					Canvas.SetLeft(ellipse, canvasX - AnchorRadius);
					Canvas.SetTop(ellipse, newYpx - AnchorRadius);
					ellipse.Fill = HighlightBrush; // highlight while grabbed
					// update cached hit positions
					for (int i = 0; i < _anchorScreen.Count; i++)
					{
						if (_anchorScreen[i].index == _dragAnchorIndex)
						{
							_anchorScreen[i] = (_dragAnchorIndex, new Point(canvasX, newYpx));
							break;
						}
					}
				}
				_cursorQuarters = clampedQ;
				UpdateValueDisplay();
				e.Handled = true;
				return;
			}
			else
			{
				UpdateHoverFeedback(pos);
			}
		}

        // Re-evaluates cursor + snap marker + hover highlight for a pointer position. Called
        // on mouse move and also when Ctrl is pressed/released over the plot, so add-mode
        // engages the instant the key changes — not only on the next mouse move.
        private void UpdateHoverFeedback(Point pos)
        {
            if (Curve == null || Composition == null) return;
            _cursorQuarters = PixelToQuarters(pos.X);
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            int hidx = HitAnchor(pos);
            bool nearLine = HitSegment(pos) >= 0;

            if (ctrl)
            {
                // Ctrl = add-a-point mode: crosshair over the line, green marker at the spot
                // the click will drop the point. No control point highlights (can't add on one).
                if (_hotAnchorIndex != -1) { _hotAnchorIndex = -1; Redraw(); }
                if (nearLine && hidx < 0) { ShowSnapDotOnLine(pos.X); CurveCanvas.Cursor = Cursors.Cross; }
                else { HideSnapDot(); CurveCanvas.Cursor = Cursors.Arrow; }
            }
            else
            {
                // Recolour anchors only when the snapped control point changes (this clears the
                // marker, which lives in CurveCanvas, so it is re-added below).
                if (_hotAnchorIndex != hidx) { _hotAnchorIndex = hidx; Redraw(); }

                if (hidx >= 0)
                {
                    // On a control point: highlighted (teal), ready to drag in its plane; take
                    // focus so Delete targets it.
                    HideSnapDot();
                    CurveCanvas.Cursor = Cursors.SizeAll;
                    if (!IsKeyboardFocusWithin) Focus();
                }
                else if (nearLine)
                {
                    // Within ±2px of the line: the green marker snaps onto it and the vertical
                    // cursor signals a drag shifts the span up/down.
                    ShowSnapDotOnLine(pos.X);
                    CurveCanvas.Cursor = Cursors.SizeNS;
                }
                else
                {
                    HideSnapDot();
                    CurveCanvas.Cursor = Cursors.Arrow;
                }
            }
            UpdateValueDisplay();
        }

        private Window? _keyHookWindow;

        // Ctrl must flip the cursor to/from the crosshair the instant it is pressed or released
        // while hovering — even with the pointer stationary — so we listen at the window level
        // (the lane need not hold keyboard focus for that).
        private void HookWindowKeys()
        {
            var w = Window.GetWindow(this);
            if (ReferenceEquals(w, _keyHookWindow)) return;
            UnhookWindowKeys();
            _keyHookWindow = w;
            if (_keyHookWindow != null)
            {
                _keyHookWindow.PreviewKeyDown += OnWindowCtrlKey;
                _keyHookWindow.PreviewKeyUp += OnWindowCtrlKey;
            }
        }

        private void UnhookWindowKeys()
        {
            if (_keyHookWindow == null) return;
            _keyHookWindow.PreviewKeyDown -= OnWindowCtrlKey;
            _keyHookWindow.PreviewKeyUp -= OnWindowCtrlKey;
            _keyHookWindow = null;
        }

        private void OnWindowCtrlKey(object sender, KeyEventArgs e)
        {
            if (e.IsRepeat) return;
            if (e.Key != Key.LeftCtrl && e.Key != Key.RightCtrl) return;
            if (_isDragging || _segmentDragging || !IsPlotHovered) return;
            UpdateHoverFeedback(Mouse.GetPosition(CurveCanvas));
        }

        private void CurveCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isBoxSelecting)
            {
                CompleteBoxSelection();
                e.Handled = true;
                return;
            }
            if (_groupDragging)
            {
                EndGroupDrag();
                e.Handled = true;
                return;
            }
            if (_segmentDragging)
            {
                _segmentDragging = false;
                _dragSegmentIndex = -1;
                CurveCanvas.ReleaseMouseCapture();
                CommitCurveEdit();
                e.Handled = true;
                Redraw();
                return;
            }
            if (_isDragging)
            {
                _isDragging = false;
                _dragAnchorIndex = -1;
                CurveCanvas.ReleaseMouseCapture();
                CommitCurveEdit();
                e.Handled = true;
                Redraw(); // keep selection persistent
                RaiseSelectedAnchorChanged(Curve?.Anchors.ElementAtOrDefault(_selectedAnchorIndex));
            }
        }

        private void CurveCanvas_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (Curve == null || Composition == null)
                return;

            var pos = e.GetPosition(CurveCanvas);
            int hit = HitAnchor(pos);
            if (hit < 0)
                return;

            // A right-click on a point of the group keeps the group (D379 first amendment,
            // item 3); on any other point it selects that one alone, as before.
            if (_selectedAnchors.Count <= 1 || !_selectedAnchors.Contains(hit))
            {
                _selectedAnchors.Clear();
                _selectedAnchors.Add(hit);
            }
            _selectedAnchorIndex = hit; // keep selection consistent for header indicator
            UpdateHeaderIndicator();
            Redraw();

            if (Curve is IEditablePiecewiseMeteredCurve edit)
            {
                var menu = _selectedAnchors.Count > 1 ? BuildGroupCurveTypeMenu(edit) : BuildCurveTypeMenu(hit, edit);
                menu.Placement = PlacementMode.MousePoint;
                menu.IsOpen = true;
                e.Handled = true;
            }
        }

        private ContextMenu BuildCurveTypeMenu(int anchorIndex, IEditablePiecewiseMeteredCurve edit)
        {
            var menu = new ContextMenu
            {
                Style = (Style)Application.Current.Resources["DarkContextMenuStyle"]
            };

            // Left segment (segment before anchorIndex)
            if (anchorIndex > 0 && Curve!.Segments.Count >= anchorIndex)
            {
                menu.Items.Add(new MenuItem { Header = "Left Segment", IsEnabled = false, Style = (Style)Application.Current.Resources["DarkMenuItemStyle"] });
                AddCurveTypeChoices(menu, anchorIndex - 1, edit);
                menu.Items.Add(new Separator { Style = (Style)Application.Current.Resources["DarkSeparatorStyle"] });
            }

            // Right segment (segment after anchorIndex)
            if (anchorIndex < Curve!.Anchors.Count - 1 && Curve.Segments.Count >= anchorIndex + 1)
            {
                menu.Items.Add(new MenuItem { Header = "Right Segment", IsEnabled = false, Style = (Style)Application.Current.Resources["DarkMenuItemStyle"] });
                AddCurveTypeChoices(menu, anchorIndex, edit);
            }

            return menu;
        }

        private void AddCurveTypeChoices(ContextMenu menu, int segmentIndex, IEditablePiecewiseMeteredCurve edit)
        {
            foreach (var (label, kind) in new (string, CurveSegmentKind)[] { ("Linear", CurveSegmentKind.Linear), ("Curve", CurveSegmentKind.CubicBezier) })
            {
                var currentKind = Curve!.Segments.Count > segmentIndex ? Curve.Segments[segmentIndex].Kind : CurveSegmentKind.Linear;
                if (currentKind != CurveSegmentKind.Linear) currentKind = CurveSegmentKind.CubicBezier;
                var mi = new MenuItem { Header = label, IsCheckable = true, Style = (Style)Application.Current.Resources["DarkMenuItemStyle"] };
                if ((kind == CurveSegmentKind.Linear && currentKind == CurveSegmentKind.Linear) || (kind == CurveSegmentKind.CubicBezier && currentKind != CurveSegmentKind.Linear))
                {
                    mi.IsChecked = true;
                    mi.FontWeight = FontWeights.Bold;
                }
                mi.Click += (_, __) =>
                {
                    BeginCurveEdit("Change a span's kind");
                    try
                    {
                        _suppressCurveChangeRedraw = true;
                        SegmentParams newParams = kind == CurveSegmentKind.Linear ? new LinearParams() : new CubicBezierParams();
                        edit.SetSegmentKindAfterAnchor(segmentIndex, kind, newParams);
                    }
                    finally { _suppressCurveChangeRedraw = false; }
                    CommitCurveEdit();
                    Redraw();
                    UpdateHeaderIndicator();
                };
                menu.Items.Add(mi);
            }
        }

        // ===== Helpers for events and math =====
        private void SubscribeCurveEvents(IPiecewiseMeteredCurve? curve)
        {
            // ISS-002: probe the change-notification contract instead of downcasting
            // to concrete curve types, so any ICurveChangeSource is observed uniformly.
            if (curve is ICurveChangeSource src)
            {
                _subscribedChangeSource = src;
                src.Changed -= OnCurveChangedEvent;
                src.Changed += OnCurveChangedEvent;
            }
        }
        private void UnsubscribeCurveEvents(IPiecewiseMeteredCurve? oldCurve = null)
        {
            if (oldCurve is ICurveChangeSource srcOld)
            {
                srcOld.Changed -= OnCurveChangedEvent;
                if (ReferenceEquals(_subscribedChangeSource, srcOld)) _subscribedChangeSource = null;
            }
            if (oldCurve == null && _subscribedChangeSource != null)
            {
                _subscribedChangeSource.Changed -= OnCurveChangedEvent;
                _subscribedChangeSource = null;
            }
        }
        private void OnCurveChangedEvent(object? sender, EventArgs e)
        {
            if (_isDragging || _suppressCurveChangeRedraw) return;
            ScheduleRedraw();
        }
        private int HitAnchor(Point canvasPos)
        {
            for (int i = 0; i < _anchorScreen.Count; i++)
            {
                var p = _anchorScreen[i].pt;
                double dx = p.X - canvasPos.X; double dy = p.Y - canvasPos.Y;
                if ((dx * dx + dy * dy) <= (AnchorRadius + AnchorSnapPx) * (AnchorRadius + AnchorSnapPx)) return _anchorScreen[i].index;
            }
            if (_showLeftEdgeHandle && canvasPos.X <= AnchorRadius * 2)
            {
                return LeftEdgeHandleIndex;
            }
            return -1;
        }

        private double ContentHeightPx() => Math.Max(MinContentHeight, BaseContentHeight * Math.Max(0.1, VerticalScale));

        // Index of the segment (its left anchor) whose plotted curve lies within
        // SegmentGrabPx of the click, or -1. Uses exact curve evaluation, so it works
        // for straight and curved segments alike. Callers test HitAnchor first, so a
        // click near a breakpoint grabs the point, not the segment.
        private int HitSegment(Point canvasPos)
        {
            if (Curve == null || Composition == null || Curve.Anchors.Count < 2) return -1;

            double domainStartQ = QuartersAt(Curve.Domain.Start, Composition);
            double domainEndQ = QuartersAt(Curve.Domain.End, Composition);
            double q = PixelToQuarters(canvasPos.X);
            if (q < domainStartQ - 1e-6 || q > domainEndQ + 1e-6) return -1;

            double yNorm = Math.Clamp(Curve.Evaluate(QuartersToPosition(Math.Clamp(q, domainStartQ, domainEndQ))), 0, 1);
            double h = ContentHeightPx();
            double curveY = (1.0 - yNorm) * Math.Max(1, h - 1);
            if (Math.Abs(curveY - canvasPos.Y) > SegmentGrabPx) return -1;

            for (int i = 0; i < Curve.Anchors.Count - 1; i++)
            {
                double xi = QuartersAt(Curve.Anchors[i].Position, Composition);
                double xi1 = QuartersAt(Curve.Anchors[i + 1].Position, Composition);
                if (q >= xi - 1e-6 && q <= xi1 + 1e-6) return i;
            }
            return -1;
        }

        // The line's canvas Y at content-x canvasX, matching the drawn curve exactly.
        private double CurveCanvasYAt(double canvasX)
        {
            if (Curve == null || Composition == null) return 0;
            double dS = QuartersAt(Curve.Domain.Start, Composition);
            double dE = QuartersAt(Curve.Domain.End, Composition);
            double q = Math.Clamp(PixelToQuarters(canvasX), dS, dE);
            double yNorm = Math.Clamp(Curve.Evaluate(QuartersToPosition(q)), 0, 1);
            return (1.0 - yNorm) * Math.Max(1, ContentHeightPx() - 1);
        }

        // Teal marker snapped onto the line at the pointer's x; created lazily in CurveCanvas.
        private void ShowSnapDotOnLine(double canvasX)
        {
            const double r = 3.5;
            double y = CurveCanvasYAt(canvasX);
            if (_snapDot == null)
            {
                _snapDot = new Ellipse { Width = r * 2, Height = r * 2, Fill = Brushes.Lime, Stroke = Brushes.Black, StrokeThickness = 1, IsHitTestVisible = false };
                Panel.SetZIndex(_snapDot, 1000);
                CurveCanvas.Children.Add(_snapDot);
            }
            else if (!CurveCanvas.Children.Contains(_snapDot))
            {
                CurveCanvas.Children.Add(_snapDot);
            }
            Canvas.SetLeft(_snapDot, canvasX - r);
            Canvas.SetTop(_snapDot, y - r);
        }

        private void HideSnapDot()
        {
            if (_snapDot != null) CurveCanvas.Children.Remove(_snapDot);
            _snapDot = null;
        }

        private double YFromCanvas(double canvasY)
        {
            double h = FrameBorder?.ActualHeight > 0 ? FrameBorder.ActualHeight : (ActualHeight > 16 ? ActualHeight - 16 : BaseContentHeight);
			return Math.Clamp(1.0 - (canvasY / Math.Max(1, h)), 0, 1);
		}

		// Inside a scroller the visible width is the scroller's, also when that is 0 (the roll
		// made no wider than its keys). The lane's own width must not stand in for it there: the
		// drawing is as wide as the visible width at least, and the frame adds 2 pixels, so the
		// lane grew at every layout and was drawn again without end (his report 2026-12-23).
		private double GetViewportWidth()
		{
			var scrollViewer = this.FindParent<ScrollViewer>();
			if (scrollViewer != null && !double.IsInfinity(scrollViewer.ViewportWidth))
			{
				return scrollViewer.ViewportWidth;
			}

			double width = FrameBorder?.ActualWidth ?? ActualWidth;
			if (double.IsNaN(width) || width <= 0)
			{
				width = CurveCanvas.ActualWidth;
			}

			if (double.IsNaN(width) || width <= 0)
			{
				width = 400.0;
			}

			return width;
		}

public event EventHandler<SelectedAnchorChangedEventArgs>? SelectedAnchorChanged;

private void RaiseSelectedAnchorChanged(MeteredAnchor? anchor)
{
    try { SelectedAnchorChanged?.Invoke(this, new SelectedAnchorChangedEventArgs(anchor)); } catch { }
}

public sealed class SelectedAnchorChangedEventArgs : EventArgs
{
    public MeteredAnchor? Anchor { get; }
    public SelectedAnchorChangedEventArgs(MeteredAnchor? anchor) => Anchor = anchor;
}
    }
}

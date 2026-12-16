using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls.StyleTimeline;

/// <summary>
/// The style-period wheel (user design, 2026-07-07): a thumb scroll wheel of
/// dates on the left; beside it a STACK OF LANES without dividers, each style
/// span parked in its allocated lane and scrolled through it as time scrubs;
/// a center reticle with a year label. The visible window extends well left
/// and right of the reticle so what is coming up and what has been left
/// behind stay in view. Concurrent styles legitimately sit under the reticle
/// together — the year→style mapping is one-to-many.
///
/// Interaction: drag the thumb wheel vertically, turn the mouse wheel
/// anywhere, or grab the lane surface and drag it horizontally. All three
/// scrub <see cref="CurrentYear"/>; no key chords are involved.
/// </summary>
public sealed class StyleTimelineControl : FrameworkElement
{
    // ── geometry ──
    private const double WheelWidth = 13;   // the thumb wheel strip on the right
    private const double TopBand = 6;       // breathing room above the first lane
                                            // (the year label lives OUTSIDE the
                                            // box, in the host's "Style" line)
    private const double LaneHeight = 21;
    private const double AxisBand = 18;     // century/half-century ticks at the bottom
    private const double PlotPad = 6;

    // ── scrub tuning ──
    private const double YearsPerWheelNotch = 10;
    private const double YearsPerWheelDragPixel = 1.0;

    // ── palette (the studio's dark theme; reticle magenta = the ZySlider magenta) ──
    private static readonly Brush BackgroundBrush = Frozen(0x1E, 0x1E, 0x22);
    private static readonly Brush WheelStripBrush = Frozen(0x14, 0x14, 0x16);
    private static readonly Pen WheelRidgePen = FrozenPen(0x3A, 0x3A, 0x40, 1);
    // Hover teal for the ridges, held to the same brightness as the resting
    // gray (user: dimmer than the extent-rail teal).
    private static readonly Pen WheelRidgeHotPen = FrozenPen(0x0E, 0x52, 0x54, 1);
    private static readonly Pen RailPassivePen = FrozenPen(0x3F, 0x3F, 0x46, 1);
    private static readonly Pen RailActivePen = FrozenPen(0x12, 0x76, 0x78, 1);
    private static readonly Pen RailDisabledPen = FrozenPen(0x2E, 0x2E, 0x33, 1);
    private static readonly Brush LabelPassiveBrush = Frozen(0xB8, 0xB8, 0xBE);
    private static readonly Brush LabelActiveBrush = Frozen(0x1D, 0xDD, 0xE0);
    private static readonly Brush LabelDisabledBrush = Frozen(0x5C, 0x5C, 0x62);
    private static readonly Brush AxisTextBrush = Frozen(0x80, 0x80, 0x88);
    private static readonly Pen AxisTickPen = FrozenPen(0x50, 0x50, 0x58, 1);
    private static readonly Pen ReticlePen = FrozenPen(0xFF, 0x00, 0xFF, 1);

    private static readonly Typeface LabelTypeface = new("Consolas");

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(byte r, byte g, byte b, double thickness)
    {
        var pen = new Pen(Frozen(r, g, b), thickness);
        pen.Freeze();
        return pen;
    }

    // ── state ──
    private IReadOnlyList<StyleSpan> _spans = Array.Empty<StyleSpan>();
    private StyleLaneAllocator.Allocation _allocation = StyleLaneAllocator.Allocate(Array.Empty<StyleSpan>());
    private double _currentYear = 1550;
    private int _minYear = 700;
    private int _maxYear = 1750;

    private enum DragMode { None, Wheel, Plot }
    private DragMode _drag = DragMode.None;
    private Point _dragStart;
    private double _dragStartYear;
    private bool _wheelHot; // pointer anywhere inside the style control → teal ridges

    public StyleTimelineControl()
    {
        Focusable = false;
        SnapsToDevicePixels = true;
    }

    /// <summary>The dated spans to display. Lane allocation reruns on set.</summary>
    public IReadOnlyList<StyleSpan> Spans
    {
        get => _spans;
        set
        {
            _spans = value ?? Array.Empty<StyleSpan>();
            _allocation = StyleLaneAllocator.Allocate(_spans);
            if (_spans.Count > 0)
            {
                _minYear = _spans.Min(s => s.StartYear) - 40;
                _maxYear = _spans.Max(s => s.EndYear) + 40;
            }
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    /// <summary>
    /// How many years the visible window spans (reticle at its center). 135 since
    /// ruling C155 fourth amendment (2026-11-24; 170 before): at the Studio's
    /// width, a wheel 524 pixels wide, "Late Renaissance polyphony" takes 171.5
    /// pixels and its 50 years gave it 142.9 at 170 years in view, so the name
    /// was cut off at both ends; at 135 they give 181. A test holds every name
    /// of the catalog to its span (StyleWheelNamesShownWholeTests).
    /// </summary>
    public double VisibleYears { get; set; } = 135;

    private string _emptyPlaceholderText = "Select Idiom";

    /// <summary>
    /// Text shown centered in an otherwise EMPTY wheel (no spans assigned): the
    /// host leaves the wheel unfilled until its precondition is met — the studio
    /// fills it only once a base idiom is chosen (user, 2026-07-08).
    /// </summary>
    public string EmptyPlaceholderText
    {
        get => _emptyPlaceholderText;
        set { _emptyPlaceholderText = value ?? string.Empty; InvalidateVisual(); }
    }

    private ISet<string> _disabledLabels = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    /// Labels of styles that make no sense for the current texture(s): grayed,
    /// never removed (user, 2026-07-07), and never lit teal under the reticle.
    /// </summary>
    public ISet<string> DisabledStyleLabels
    {
        get => _disabledLabels;
        set
        {
            _disabledLabels = value ?? new HashSet<string>(StringComparer.Ordinal);
            InvalidateVisual();
        }
    }

    /// <summary>The year under the reticle. Clamped to the catalog's padded range.</summary>
    public double CurrentYear
    {
        get => _currentYear;
        set
        {
            double clamped = Math.Max(_minYear, Math.Min(_maxYear, value));
            if (Math.Abs(clamped - _currentYear) < 0.001) return;
            _currentYear = clamped;
            InvalidateVisual();
            CurrentYearChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? CurrentYearChanged;

    /// <summary>Every span whose period contains the reticle year — one-to-many by design.</summary>
    public IReadOnlyList<StyleSpan> SpansAtCurrentYear
    {
        get
        {
            int year = (int)Math.Round(_currentYear);
            return _spans.Where(s => s.Contains(year)).ToList();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 520 : availableSize.Width;
        double height = TopBand + Math.Max(1, _allocation.LaneCount) * LaneHeight + AxisBand;
        return new Size(width, height);
    }

    // ── interaction ──

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (_spans.Count == 0) return; // empty wheel ("Select Idiom"): nothing to scrub

        // Wheel down = later years (scrolling forward through the history).
        // Holding Shift triples the notch for a fast scrub across the centuries.
        double notch = YearsPerWheelNotch;
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            notch *= 3;
        CurrentYear += (e.Delta > 0 ? -1 : 1) * notch;
        e.Handled = true;
    }

    private bool InWheelStrip(Point p) => p.X >= ActualWidth - WheelWidth;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (_spans.Count == 0) return; // empty wheel: nothing to scrub

        _dragStart = e.GetPosition(this);
        _dragStartYear = _currentYear;
        _drag = InWheelStrip(_dragStart) ? DragMode.Wheel : DragMode.Plot;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        // The ridges light while the pointer is anywhere within the style
        // control, and only extinguish when it leaves (user, 2026-07-07).
        if (!_wheelHot && _spans.Count > 0)
        {
            _wheelHot = true;
            InvalidateVisual();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_spans.Count == 0)
        {
            Cursor = Cursors.Arrow; // empty wheel: no scrub affordances
            return;
        }

        if (_drag == DragMode.None)
        {
            Cursor = InWheelStrip(e.GetPosition(this)) ? Cursors.SizeNS : Cursors.SizeWE;
            return;
        }

        Point pos = e.GetPosition(this);
        if (_drag == DragMode.Wheel)
        {
            // Thumb wheel: drag down = later years.
            CurrentYear = _dragStartYear + (pos.Y - _dragStart.Y) * YearsPerWheelDragPixel;
        }
        else
        {
            // Grab the tape: drag left pulls later years toward the reticle.
            double pxPerYear = PixelsPerYear();
            if (pxPerYear > 0)
                CurrentYear = _dragStartYear - (pos.X - _dragStart.X) / pxPerYear;
        }
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_drag != DragMode.None)
        {
            _drag = DragMode.None;
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        if (_wheelHot && _drag == DragMode.None)
        {
            _wheelHot = false;
            InvalidateVisual();
        }
    }

    // ── rendering ──

    private double PlotLeft => PlotPad;
    private double PlotRight => Math.Max(PlotLeft + 1, ActualWidth - WheelWidth - PlotPad);
    private double PixelsPerYear() => (PlotRight - PlotLeft) / Math.Max(1, VisibleYears);

    private double XOf(double year)
    {
        double center = (PlotLeft + PlotRight) / 2;
        return center + (year - _currentYear) * PixelsPerYear();
    }

    /// <summary>
    /// The room a span's name has on the wheel and the width the name takes, in
    /// WPF pixels, at the control's present width. The room is the span's own
    /// length less the 2 pixels kept clear at each of its ends (DrawSpans); a
    /// name wider than its room is cut off at the span's ends. A test holds every
    /// name of the catalog to its room at the Studio's width (ruling C155 fourth
    /// amendment: a name is shown whole).
    /// </summary>
    internal (double Room, double Width) LabelRoomAndWidth(StyleSpan span)
    {
        var label = new FormattedText(
            span.Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            LabelTypeface, 12, LabelPassiveBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if (span.Kind == StyleSpanKind.Composer)
            label.SetFontStyle(FontStyles.Italic);
        return ((span.EndYear - span.StartYear) * PixelsPerYear() - 4, label.Width);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 0 || height <= 0) return;

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        dc.DrawRectangle(BackgroundBrush, null, new Rect(0, 0, width, height));

        // Empty state: no vocabulary loaded yet — just the placeholder text,
        // no wheel, lanes, axis, or reticle.
        if (_spans.Count == 0)
        {
            var placeholder = new FormattedText(
                _emptyPlaceholderText, CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, LabelTypeface, 12, LabelDisabledBrush,
                pixelsPerDip);
            dc.DrawText(placeholder, new Point(
                (width - placeholder.Width) / 2, (height - placeholder.Height) / 2));
            return;
        }

        DrawThumbWheel(dc, height);

        // Everything time-mapped clips to the plot area.
        double plotLeft = PlotLeft, plotRight = PlotRight;
        dc.PushClip(new RectangleGeometry(new Rect(plotLeft, 0, plotRight - plotLeft, height)));

        DrawAxis(dc, height, pixelsPerDip);
        DrawSpans(dc, pixelsPerDip);

        dc.Pop();

        DrawReticle(dc, height);
    }

    /// <summary>The ridged thumb wheel on the right edge: its ridges track the
    /// year so scrubbing visibly rolls the wheel, and they light up in the dim
    /// highlight teal (the extent-rail color) while the pointer is inside.</summary>
    private void DrawThumbWheel(DrawingContext dc, double height)
    {
        double left = ActualWidth - WheelWidth;
        dc.DrawRectangle(WheelStripBrush, null, new Rect(left, 0, WheelWidth, height));

        var ridgePen = _wheelHot ? WheelRidgeHotPen : WheelRidgePen;
        const double ridgeSpacing = 7;
        double offset = ((_currentYear % ridgeSpacing) + ridgeSpacing) % ridgeSpacing;
        for (double y = offset; y < height; y += ridgeSpacing)
        {
            double snapped = Math.Round(y) + 0.5;
            dc.DrawLine(ridgePen, new Point(left + 2, snapped), new Point(ActualWidth - 2, snapped));
        }
    }

    private void DrawAxis(DrawingContext dc, double height, double pixelsPerDip)
    {
        double axisTop = height - AxisBand;
        int firstTick = (int)Math.Floor((_currentYear - VisibleYears) / 50) * 50;
        int lastTick = (int)Math.Ceiling((_currentYear + VisibleYears) / 50) * 50;

        for (int year = firstTick; year <= lastTick; year += 50)
        {
            double x = Math.Round(XOf(year)) + 0.5;
            bool century = year % 100 == 0;
            dc.DrawLine(AxisTickPen, new Point(x, axisTop), new Point(x, axisTop + (century ? 7 : 4)));
            if (century)
            {
                var text = new FormattedText(
                    year.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, LabelTypeface, 10, AxisTextBrush, pixelsPerDip);
                dc.DrawText(text, new Point(x - text.Width / 2, axisTop + 6));
            }
        }
    }

    private void DrawSpans(DrawingContext dc, double pixelsPerDip)
    {
        int reticleYear = (int)Math.Round(_currentYear);
        double plotLeft = PlotLeft, plotRight = PlotRight;

        foreach (var placement in _allocation.Placements)
        {
            var span = placement.Span;
            double x1 = XOf(span.StartYear);
            double x2 = XOf(span.EndYear);
            if (x2 < plotLeft || x1 > plotRight) continue; // off-window

            bool disabled = _disabledLabels.Contains(span.Label);
            bool active = !disabled && span.Contains(reticleYear);
            double laneCenterY = TopBand + placement.Lane * LaneHeight + LaneHeight / 2;
            double railY = Math.Round(laneCenterY + 6) + 0.5;

            // The extent rail with end ticks — what is coming up / left behind.
            var railPen = disabled ? RailDisabledPen : active ? RailActivePen : RailPassivePen;
            dc.DrawLine(railPen, new Point(x1, railY), new Point(x2, railY));
            dc.DrawLine(railPen, new Point(Math.Round(x1) + 0.5, railY - 3), new Point(Math.Round(x1) + 0.5, railY + 3));
            dc.DrawLine(railPen, new Point(Math.Round(x2) + 0.5, railY - 3), new Point(Math.Round(x2) + 0.5, railY + 3));

            // The label slides through its lane: centered over the VISIBLE part
            // of the span, so an entering style's name arrives from the edge and
            // a leaving one recedes with it — but always CONFINED to its own
            // span (clamped inside when it fits, clipped at the span edges when
            // it doesn't), so neighbors in the same lane can never collide.
            var label = new FormattedText(
                span.Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                LabelTypeface, 12,
                disabled ? LabelDisabledBrush : active ? LabelActiveBrush : LabelPassiveBrush,
                pixelsPerDip);
            if (span.Kind == StyleSpanKind.Composer)
                label.SetFontStyle(FontStyles.Italic);

            double visibleLeft = Math.Max(x1, plotLeft);
            double visibleRight = Math.Min(x2, plotRight);
            double ideal = (visibleLeft + visibleRight) / 2 - label.Width / 2;
            // While the label can sit fully visible inside its span, it slides
            // against the window edge to stay readable; once the visible part
            // of the span is narrower than the text, it recedes with the span.
            double slideLow = Math.Max(x1 + 2, plotLeft + 2);
            double slideHigh = Math.Min(x2 - 2, plotRight - 2) - label.Width;
            double labelX;
            if (slideHigh >= slideLow)
                labelX = Math.Max(slideLow, Math.Min(slideHigh, ideal));
            else if (x2 > plotRight && x1 >= plotLeft)
                labelX = x1 + 2;                        // arriving: lead with the head
            else if (x1 < plotLeft && x2 <= plotRight)
                labelX = x2 - 2 - label.Width;          // leaving: recede tail-last
            else
                labelX = ideal;
            double labelY = laneCenterY - 6 - label.Height / 2;

            dc.PushClip(new RectangleGeometry(new Rect(x1 - 2, labelY, x2 - x1 + 4, label.Height + 8)));
            // Knock the rail out behind the text so the line never strikes through.
            dc.DrawRectangle(BackgroundBrush, null,
                new Rect(labelX - 3, labelY, label.Width + 6, label.Height + 8));
            dc.DrawText(label, new Point(labelX, labelY));
            dc.Pop();
        }
    }

    /// <summary>The magenta reticle line, running from the box's top edge (the
    /// year label sits just above it, outside the box, in the host's Style
    /// line) down through the lanes to the axis.</summary>
    private void DrawReticle(DrawingContext dc, double height)
    {
        double x = Math.Round((PlotLeft + PlotRight) / 2) + 0.5;
        dc.DrawLine(ReticlePen, new Point(x, 0), new Point(x, height - AxisBand + 8));
    }
}

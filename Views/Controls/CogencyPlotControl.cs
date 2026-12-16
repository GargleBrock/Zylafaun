using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Services.Analysis.Cogency;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The read-only multi-curve plot of a harmonic-cogency measurement (C91): each
    /// named series drawn as a STEP holding across its event's span (the value literally
    /// holds over the span), a gap wherever the value does not exist (his 2d — stretch
    /// openings lack prospect, closes lack retrospect). Two value scales share the plot:
    /// the bits series (Prospect, Retrospect, Revelation, Piece so far) read against the
    /// LEFT axis, and the 0-to-1 series (Authority, Root strength) against the RIGHT.
    /// The pointer's event is banded and reported through <see cref="HoveredEventChanged"/>
    /// for the window's readout. Colors are drafts (flagged in C91; his at audition);
    /// <see cref="ColorOf"/> hands them to the window's toggles so button and curve can
    /// never disagree (his order 2026-09-07).
    ///
    /// Navigation (his order 2026-09-07, the piano roll's gestures): W + wheel expands
    /// or compresses the measure widths, anchored at the pointer; Q + wheel scrolls the
    /// view horizontally. The fit-to-window width is the floor. <see cref="SetSolo"/>
    /// draws only the soloed curves while any is soloed (C91 eighth amendment), and
    /// <see cref="SetTranslucent"/> draws a curve see-through so it does not dominate.
    /// </summary>
    public sealed class CogencyPlotControl : FrameworkElement
    {
        static readonly (string Name, Color Color, bool UnitScale)[] SeriesLook =
        {
            ("Prospect",      Color.FromRgb(0x5E, 0xFC, 0xFF), false),   // LightTeal
            // Redder than the first draft's 0xFFA94D (his order 2026-09-07: it read
            // too close to Root strength's dull yellow).
            ("Retrospect",    Color.FromRgb(0xFF, 0x7A, 0x3C), false),
            ("Revelation",    Color.FromRgb(0xFF, 0x5E, 0xA0), false),
            ("Piece so far",  Color.FromRgb(0x9B, 0xE5, 0x64), false),
            ("Authority",     Color.FromRgb(0x8C, 0x8C, 0xC8), true),
            ("Root strength", Color.FromRgb(0xE0, 0xD0, 0x60), true),
        };

        /// <summary>The drawing color of one named curve, for anything that labels it
        /// (the window's toggles color their text with this). Null for an unknown name.</summary>
        public static Color? ColorOf(string name)
        {
            var look = SeriesLook.FirstOrDefault(l => l.Name == name);
            return look.Name is null ? null : look.Color;
        }

        /// <summary>Whether a named curve runs 0 to 1 and reads against the RIGHT scale
        /// (Authority, Root strength); false for the bits curves of the left scale and
        /// for an unknown name.</summary>
        public static bool IsUnitScale(string name)
            => SeriesLook.FirstOrDefault(l => l.Name == name).UnitScale;

        /// <summary>The two scale columns at the plot's sides.</summary>
        public enum ScaleColumn { Left, Right }

        /// <summary>Raised by a click in a scale column (C91 eleventh amendment, his
        /// order 2026-10-31): press and release inside the same column, the left
        /// column for the bits curves, the right for the 0-to-1 curves.</summary>
        public event EventHandler<ScaleColumn>? ScaleColumnClicked;

        ScaleColumn? _pressedColumn;
        ScaleColumn? _hoveredColumn;
        ScaleColumn? _activeColumn;

        /// <summary>The fill of a scale column under the pointer, and of the column whose
        /// curves stand soloed (C91 eleventh amendment's second amendment): the dim teal
        /// the drop lists highlight their entries with.</summary>
        static readonly Brush ColumnHighlight = FrozenBrush(Color.FromRgb(0x0E, 0x52, 0x54));

        static Brush FrozenBrush(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }

        /// <summary>Marks the scale column whose curves are exactly the soloed ones, so it
        /// stays highlighted while that solo stands; null marks neither. The window
        /// decides, since the solos are its state.</summary>
        public void SetActiveScaleColumn(ScaleColumn? column)
        {
            if (_activeColumn == column) return;
            _activeColumn = column;
            InvalidateVisual();
        }

        const double LeftAxis = 34, RightAxis = 30, TopPad = 8, BottomPad = 20;

        /// <summary>Keeps a curve at the top or bottom of a scale visibly inside the
        /// frame instead of on it (a value of exactly 1.00 otherwise draws on the frame
        /// line, where the frame paints over it — the "no values in measure one" report,
        /// 2026-09-07).</summary>
        const double ValueInset = 4;

        const double MaxScale = 40, ZoomStep = 0.15, ScrollStepPx = 80;

        CogencyMeasurement? _measurement;
        ulong _totalChronons;
        IReadOnlyList<(ulong Start, int Number)> _barStarts = Array.Empty<(ulong, int)>();
        readonly HashSet<string> _soloed = new();
        readonly HashSet<string> _translucent = new();
        int _hovered = -1;

        /// <summary>The opacity of a translucent curve (C91 eighth amendment; about 20%
        /// since its first amendment, his "increase the transparency" from 40%).</summary>
        public const byte TranslucentAlpha = 0x33;

        // Playback following (C91 fourth amendment): while the transport runs, the
        // highlight is the event under the PLAYHEAD, not the pointer, and the view
        // scrolls the piano roll's way — the highlight moves right until it reaches
        // the view's center, then the plot moves under it (emerges from one clamp:
        // the wanted offset centers the playhead, clamped to [0, max], so before
        // center it clamps to 0 and past the end it clamps to max).
        double? _playbackChronon;
        int _playbackEvent = -1;

        // View state: 1.0 = the whole composition fits the plot width; the offset is
        // the view's left edge in content pixels at the current scale, clamped at use.
        double _scale = 1.0;
        double _offsetPx;

        public CogencyPlotControl()
        {
            MinHeight = 220;
            UseLayoutRounding = true;
        }

        /// <summary>Raised when the pointer moves onto a different event (index into the
        /// measurement's Events), or off every event (-1). The POINTER only — the
        /// playback highlight reports through <see cref="PlaybackEventChanged"/>.</summary>
        public event EventHandler<int>? HoveredEventChanged;

        /// <summary>Raised when the pointer, over a stretch where no event was measured
        /// (no chord is read there: one voice alone, or voices in unison or octaves),
        /// moves to a different place for the piano roll's cursor — the start of the bar
        /// under it, or the end of the event before it when that is later (C91
        /// fourteenth amendment, his report 2026-11-02). Null when the pointer moves onto
        /// an event or off the plot.</summary>
        public event EventHandler<ulong?>? HoveredBlankChanged;

        ulong? _hoveredBlank;

        /// <summary>Raised when the playback-followed event changes (index into the
        /// measurement's Events; -1 when the position leaves every event or the
        /// following ends).</summary>
        public event EventHandler<int>? PlaybackEventChanged;

        /// <summary>The playhead position in chronons while the transport runs — the
        /// event under it becomes the highlight and the view follows the piano roll's
        /// way (right until center, then the plot moves under it). Null ends the
        /// following: the highlight returns to the pointer, the view stays put.</summary>
        public void SetPlaybackChronon(double? chronons)
        {
            _playbackChronon = chronons;

            int index = -1;
            double plotW = ActualWidth - LeftAxis - RightAxis;
            if (chronons is { } c && _measurement is not null && plotW > 0)
            {
                index = EventIndexAt((ulong)Math.Max(0, c));

                if (_scale > 1)
                {
                    double xContent = c / _totalChronons * plotW * _scale;
                    _offsetPx = Math.Max(0, Math.Min(xContent - plotW / 2, plotW * (_scale - 1)));
                }
            }

            if (index != _playbackEvent)
            {
                _playbackEvent = index;
                PlaybackEventChanged?.Invoke(this, index);
            }
            InvalidateVisual();
        }

        int EventIndexAt(ulong chronon)
        {
            if (_measurement is null || _measurement.Events.Count == 0) return -1;
            var evs = _measurement.Events;
            int lo = 0, hi = evs.Count - 1, best = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (evs[mid].StartChronon <= chronon) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return best >= 0 && chronon < evs[best].EndChronon ? best : -1;
        }

        /// <summary>The measurement to draw, with the composition's total length and its
        /// bar grid (start chronon and 1-based bar number per measure). Null clears.
        /// The view resets to the whole-composition width.</summary>
        public void SetMeasurement(CogencyMeasurement? measurement, ulong totalChronons,
            IReadOnlyList<(ulong Start, int Number)> barStarts)
        {
            _measurement = measurement;
            _totalChronons = Math.Max(1, totalChronons);
            _barStarts = barStarts ?? Array.Empty<(ulong, int)>();
            _scale = 1.0;
            _offsetPx = 0;
            _playbackChronon = null;
            _playbackEvent = -1;
            SetHovered(-1);
            SetHoveredBlank(null);
            InvalidateVisual();
        }

        /// <summary>Solos or releases one named curve (C91 eighth amendment, his order
        /// 2026-10-31): while any curve is soloed only the soloed curves are drawn, and
        /// with none soloed every curve is. The axes and grid stand either way.</summary>
        public void SetSolo(string name, bool soloed)
        {
            if (soloed ? _soloed.Add(name) : _soloed.Remove(name)) InvalidateVisual();
        }

        /// <summary>Draws one named curve see-through (or opaque again), so that it can
        /// stand among the others without dominating them.</summary>
        public void SetTranslucent(string name, bool translucent)
        {
            if (translucent ? _translucent.Add(name) : _translucent.Remove(name)) InvalidateVisual();
        }

        /// <summary>Whether a named curve is drawn under the current solos.</summary>
        public bool IsSeriesVisible(string name) => _soloed.Count == 0 || _soloed.Contains(name);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var p = e.GetPosition(this);
            PointerAt(p.X);
            SetHoveredColumn(ColumnAt(p));
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            SetHovered(-1);
            SetHoveredBlank(null);
            SetHoveredColumn(null);
            _pressedColumn = null;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            _pressedColumn = ColumnAt(e.GetPosition(this));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            var column = ColumnAt(e.GetPosition(this));
            bool clicked = column is not null && column == _pressedColumn;
            _pressedColumn = null;
            if (clicked) ScaleColumnClicked?.Invoke(this, column!.Value);
        }

        void SetHoveredColumn(ScaleColumn? column)
        {
            if (_hoveredColumn == column) return;
            _hoveredColumn = column;
            InvalidateVisual();
        }

        /// <summary>The scale column under a point — the strip left of the plot frame or
        /// right of it, as tall as the frame (C91 eleventh amendment's second amendment;
        /// the bar-number row's corners below are no longer part of it) — or null.</summary>
        ScaleColumn? ColumnAt(Point p)
        {
            double plotW = ActualWidth - LeftAxis - RightAxis;
            double plotH = ActualHeight - TopPad - BottomPad;
            if (plotW <= 10 || plotH <= 10) return null;
            if (p.Y < TopPad || p.Y > TopPad + plotH) return null;
            if (p.X < LeftAxis) return ScaleColumn.Left;
            if (p.X > LeftAxis + plotW) return ScaleColumn.Right;
            return null;
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            double notches = e.Delta / 120.0;
            bool wDown = Keyboard.IsKeyDown(Key.W);
            bool qDown = Keyboard.IsKeyDown(Key.Q);

            if (wDown)
            {
                double plotW = ActualWidth - LeftAxis - RightAxis;
                if (plotW > 0)
                {
                    double newScale = Math.Max(1.0, Math.Min(MaxScale, _scale * (1.0 + ZoomStep * notches)));
                    if (Math.Abs(newScale - _scale) > 0.0001)
                    {
                        // Anchor the zoom at the pointer: the moment under it stays put.
                        double xAnchor = e.GetPosition(this).X;
                        double frac = (xAnchor - LeftAxis + ClampedOffset(plotW)) / (plotW * _scale);
                        _scale = newScale;
                        _offsetPx = frac * plotW * _scale - (xAnchor - LeftAxis);
                        _offsetPx = Math.Max(0, Math.Min(_offsetPx, plotW * (_scale - 1)));
                        PointerAt(xAnchor);
                        InvalidateVisual();
                    }
                }
                e.Handled = true;
                return;
            }

            if (qDown)
            {
                double plotW = ActualWidth - LeftAxis - RightAxis;
                if (plotW > 0)
                {
                    _offsetPx = Math.Max(0, Math.Min(
                        ClampedOffset(plotW) - notches * ScrollStepPx, plotW * (_scale - 1)));
                    PointerAt(e.GetPosition(this).X);
                    InvalidateVisual();
                }
                e.Handled = true;
                return;
            }

            base.OnMouseWheel(e);
        }

        double ClampedOffset(double plotW)
            => Math.Max(0, Math.Min(_offsetPx, plotW * (_scale - 1)));

        void SetHovered(int index)
        {
            if (index == _hovered) return;
            _hovered = index;
            HoveredEventChanged?.Invoke(this, index);
            InvalidateVisual();
        }

        /// <summary>The pointer at a horizontal position: the event under it, or — over
        /// a stretch with no event — the place the piano roll's cursor goes to.</summary>
        internal void PointerAt(double x)
        {
            int index = HitEvent(x);
            SetHovered(index);
            SetHoveredBlank(index < 0 ? BlankSeekAt(x) : null);
        }

        void SetHoveredBlank(ulong? chronon)
        {
            if (chronon == _hoveredBlank) return;
            _hoveredBlank = chronon;
            HoveredBlankChanged?.Invoke(this, chronon);
        }

        /// <summary>The composition time under a horizontal position, or null off the plot.</summary>
        ulong? ChrononAt(double x)
        {
            if (_measurement is null) return null;
            double plotW = ActualWidth - LeftAxis - RightAxis;
            if (plotW <= 0) return null;
            if (x < LeftAxis || x > LeftAxis + plotW) return null;
            double frac = (x - LeftAxis + ClampedOffset(plotW)) / (plotW * _scale);
            if (frac < 0 || frac > 1) return null;
            return (ulong)(frac * _totalChronons);
        }

        int HitEvent(double x) => ChrononAt(x) is { } c ? EventIndexAt(c) : -1;

        /// <summary>Over a stretch with no event: the start of the bar under the
        /// position, or the end of the event before it when that is later, so the
        /// cursor never steps back into the event the pointer has left. Null on an
        /// event or off the plot.</summary>
        ulong? BlankSeekAt(double x)
        {
            if (ChrononAt(x) is not { } c || _measurement is null || EventIndexAt(c) >= 0) return null;
            ulong barStart = 0;
            foreach (var (start, _) in _barStarts)
                if (start <= c && start > barStart) barStart = start;
            ulong gapStart = 0;
            foreach (var ev in _measurement.Events)
            {
                if (ev.StartChronon > c) break;
                if (ev.EndChronon <= c && ev.EndChronon > gapStart) gapStart = ev.EndChronon;
            }
            return Math.Max(barStart, gapStart);
        }

        protected override void OnRender(DrawingContext dc)
        {
            var bg = TryFindResource("ZyWndBackground") as Brush
                     ?? new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30));
            dc.DrawRectangle(bg, null, new Rect(0, 0, ActualWidth, ActualHeight));

            double plotW = ActualWidth - LeftAxis - RightAxis;
            double plotH = ActualHeight - TopPad - BottomPad;
            if (plotW <= 10 || plotH <= 10) return;
            var plotRect = new Rect(LeftAxis, TopPad, plotW, plotH);
            double offset = ClampedOffset(plotW);

            var outline = TryFindResource("ZyPassiveOutline") as Brush
                          ?? new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A));
            var gridPen = new Pen(new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x3C)), 1);
            var zeroPen = new Pen(new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x58)), 1);
            var framePen = new Pen(outline, 1);
            gridPen.Freeze(); zeroPen.Freeze(); framePen.Freeze();
            var dimText = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9A));
            dimText.Freeze();
            double ppd = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var face = new Typeface("Consolas");

            var m = _measurement;

            // ONE fixed, symmetric scale (C91 tenth amendment, his order 2026-10-31: "the
            // scale range should not change from dimension to dimension, and the scale
            // should extend equally in both the positive and negative vertical
            // directions"). The bits range is set by the largest magnitude among ALL the
            // bits series of this measurement, soloed or not, rounded up to a whole bit,
            // and runs from minus that to plus that, so soloing never rescales the plot.
            // The 0-to-1 series read on a right scale of -1 to +1, so both scales share
            // the zero line at the middle.
            // Headroom (C91 eleventh amendment, third amendment, his order 2026-11-01:
            // "the scale to run one unit larger in each direction than the greatest value
            // that occurs in the composition"): the scale ends exactly one bit beyond the
            // largest magnitude, not at a numbered division — a reach of 5.37 bits ends
            // the scale at ±6.37, its numbered divisions running to 6. Divisions are one
            // bit apart while that end is at most 8, two bits apart beyond.
            double bitsReach = 0;
            if (m is not null)
                foreach (var s in m.Series)
                {
                    var look = SeriesLook.FirstOrDefault(l => l.Name == s.Name);
                    if (look.Name is null || look.UnitScale) continue;
                    foreach (var v in s.Values)
                        if (!double.IsNaN(v)) bitsReach = Math.Max(bitsReach, Math.Abs(v));
                }
            double bitsHalf = bitsReach + 1;
            int bitsStep = bitsHalf > 8 ? 2 : 1;

            double XOf(ulong c) => LeftAxis + c / (double)_totalChronons * plotW * _scale - offset;
            double valueH = plotH - 2 * ValueInset;
            double YBits(double v) => TopPad + ValueInset + (bitsHalf - v) / (2 * bitsHalf) * valueH;
            double YUnit(double v) => TopPad + ValueInset + (1 - v) / 2 * valueH;

            // Bar grid with numbers at a readable spacing.
            if (_barStarts.Count > 1)
            {
                double barW = plotW * _scale / _barStarts.Count;
                int step = Math.Max(1, (int)Math.Ceiling(34 / Math.Max(1e-9, barW)));
                foreach (var (start, number) in _barStarts)
                {
                    double x = Math.Round(XOf(start)) + 0.5;
                    if (x < LeftAxis - 0.5 || x > LeftAxis + plotW + 0.5) continue;
                    dc.DrawLine(gridPen, new Point(x, TopPad), new Point(x, TopPad + plotH));
                    if ((number - 1) % step == 0)
                    {
                        var ft = new FormattedText(number.ToString(CultureInfo.InvariantCulture),
                            CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 10, dimText, ppd);
                        dc.DrawText(ft, new Point(x + 2, TopPad + plotH + 3));
                    }
                }
            }

            // The scale columns' highlight, under their numbers: the column under the
            // pointer, and the column whose curves stand soloed.
            foreach (var column in new[] { ScaleColumn.Left, ScaleColumn.Right })
                if (column == _hoveredColumn || column == _activeColumn)
                    dc.DrawRectangle(ColumnHighlight, null, column == ScaleColumn.Left
                        ? new Rect(0, TopPad, LeftAxis, plotH)
                        : new Rect(LeftAxis + plotW, TopPad, RightAxis, plotH));

            // Bits gridlines and both axes' numbers, outward from the zero line so it is
            // always drawn whatever the step.
            for (double k = 0; k <= bitsHalf + 1e-9; k += bitsStep)
                foreach (double b in k == 0 ? new[] { 0.0 } : new[] { k, -k })
                {
                    double y = Math.Round(YBits(b)) + 0.5;
                    dc.DrawLine(b == 0 ? zeroPen : gridPen,
                        new Point(LeftAxis, y), new Point(LeftAxis + plotW, y));
                    var ft = new FormattedText(b.ToString("0", CultureInfo.InvariantCulture),
                        CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 10, dimText, ppd);
                    dc.DrawText(ft, new Point(LeftAxis - ft.Width - 4, y - ft.Height / 2));
                }
            foreach (double u in new[] { -1.0, -0.5, 0.0, 0.5, 1.0 })
            {
                double y = YUnit(u);
                var ft = new FormattedText(u.ToString("0.#", CultureInfo.InvariantCulture),
                    CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 10, dimText, ppd);
                dc.DrawText(ft, new Point(LeftAxis + plotW + 4, y - ft.Height / 2));
            }

            // The highlighted event, banded under the curves: while the transport
            // runs the playhead's event, otherwise the pointer's.
            int banded = _playbackChronon is null ? _hovered : _playbackEvent;
            if (m is not null && banded >= 0 && banded < m.Events.Count)
            {
                var e = m.Events[banded];
                var band = new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
                band.Freeze();
                double bx1 = Math.Max(LeftAxis, XOf(e.StartChronon));
                double bx2 = Math.Min(LeftAxis + plotW, XOf(e.EndChronon));
                if (bx2 > bx1)
                    dc.DrawRectangle(band, null, new Rect(bx1, TopPad, Math.Max(1, bx2 - bx1), plotH));
            }

            // The step curves.
            if (m is not null && m.Events.Count > 0)
            {
                dc.PushClip(new RectangleGeometry(plotRect));
                foreach (var s in m.Series)
                {
                    var look = SeriesLook.FirstOrDefault(l => l.Name == s.Name);
                    if (look.Name is null || !IsSeriesVisible(s.Name)) continue;
                    var color = _translucent.Contains(s.Name)
                        ? Color.FromArgb(TranslucentAlpha, look.Color.R, look.Color.G, look.Color.B)
                        : look.Color;
                    var pen = new Pen(new SolidColorBrush(color), 1.5)
                    { LineJoin = PenLineJoin.Miter };
                    pen.Freeze();

                    double prevY = double.NaN; ulong prevEnd = 0;
                    for (int i = 0; i < m.Events.Count; i++)
                    {
                        double v = s.Values[i];
                        var e = m.Events[i];
                        if (double.IsNaN(v)) { prevY = double.NaN; continue; }
                        double y = look.UnitScale ? YUnit(v) : YBits(v);
                        double x1 = XOf(e.StartChronon), x2 = XOf(e.EndChronon);
                        if (x2 >= LeftAxis && x1 <= LeftAxis + plotW)
                        {
                            if (!double.IsNaN(prevY) && prevEnd == e.StartChronon && Math.Abs(prevY - y) > 0.01)
                                dc.DrawLine(pen, new Point(x1, prevY), new Point(x1, y));
                            dc.DrawLine(pen, new Point(x1, y), new Point(x2, y));
                        }
                        prevY = y; prevEnd = e.EndChronon;
                    }
                }
                dc.Pop();
            }

            dc.DrawRectangle(null, framePen, new Rect(
                Math.Round(plotRect.X) + 0.5, Math.Round(plotRect.Y) + 0.5,
                Math.Round(plotRect.Width), Math.Round(plotRect.Height)));
        }
    }
}

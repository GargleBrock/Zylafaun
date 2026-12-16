using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The project's standard horizontal slider. Drop-in for <see cref="Slider"/> — it
    /// inherits Value, Minimum, Maximum, TickFrequency, IsSnapToTickEnabled and the
    /// ValueChanged event, and only restyles the visuals:
    ///   • a black indicator rail,
    ///   • a highlight-colored fill extending from the left to the current value,
    ///   • a 1-pixel-wide vertical magenta line terminating the fill, and
    ///   • a small downward-pointing magenta triangle whose tip meets that line.
    /// The look is defined by the default style in Themes/Generic.xaml.
    ///
    /// One behavioral addition: pressing ANYWHERE on the rail both jumps the value
    /// to the pointer and begins a thumb drag in the same gesture, so the slider
    /// tracks the mouse immediately. Stock Slider behavior only drags when the
    /// press lands on the Thumb itself — and this template's thumb is a 1px-wide
    /// element (the triangle is drawn outside its bounds), so a rail press merely
    /// jumped the value and a SECOND press was needed to drag ("double-click to
    /// track", fixed 2026-07-08).
    /// </summary>
    public class ZySlider : Slider
    {
        static ZySlider()
        {
            // Use the control template keyed to ZySlider in Themes/Generic.xaml.
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(ZySlider),
                new System.Windows.FrameworkPropertyMetadata(typeof(ZySlider)));
            // D520 seventh amendment: the value is kept within the range (as RangeBase does)
            // and, while the pointer drags, pulled onto the reference mark when near it.
            ValueProperty.OverrideMetadata(
                typeof(ZySlider),
                new FrameworkPropertyMetadata(0.0,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.Journal,
                    null, CoerceValueToRangeAndReference));
        }

        // ---- D520 seventh amendment: the reference mark ----
        //
        // His words 2026-11-18: "Those slider controls need reference marks at the point where
        // the slider was when the control was first opened, so the user can return to those. The
        // control should probably snap to those points when the cursor is within 3.3 pixels of it."

        public static readonly DependencyProperty ReferenceValueProperty = DependencyProperty.Register(
            nameof(ReferenceValue), typeof(double?), typeof(ZySlider),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The value a reference mark is drawn at — where the slider stood when it was opened —
        /// a small white triangle on the side of the rail opposite the value's magenta
        /// triangle, pointing at the rail. Null: no mark.
        /// </summary>
        public double? ReferenceValue
        {
            get => (double?)GetValue(ReferenceValueProperty);
            set => SetValue(ReferenceValueProperty, value);
        }

        public static readonly DependencyProperty ReferenceSnapDistanceProperty = DependencyProperty.Register(
            nameof(ReferenceSnapDistance), typeof(double), typeof(ZySlider), new FrameworkPropertyMetadata(0.0));

        /// <summary>
        /// How near the reference mark, in units along the rail, a value set by the pointer is
        /// pulled onto it; 0: never. Only while the left button is down on the slider, so the
        /// mouse wheel and the keys pass the mark freely.
        /// </summary>
        public double ReferenceSnapDistance
        {
            get => (double)GetValue(ReferenceSnapDistanceProperty);
            set => SetValue(ReferenceSnapDistanceProperty, value);
        }

        private static readonly Brush ReferenceMarkBrush = MakeFrozen(Brushes.White);
        private static Brush MakeFrozen(Brush b) { var c = b.Clone(); c.Freeze(); return c; }

        private static object CoerceValueToRangeAndReference(DependencyObject d, object baseValue)
        {
            var slider = (ZySlider)d;
            double v = (double)baseValue;
            if (double.IsNaN(v)) return baseValue;
            double min = slider.Minimum, max = Math.Max(slider.Minimum, slider.Maximum);
            v = Math.Clamp(v, min, max);
            return slider.PulledOntoReference(v);
        }

        private double PulledOntoReference(double v)
        {
            if (ReferenceValue is not double reference || ReferenceSnapDistance <= 0) return v;
            if (Mouse.LeftButton != MouseButtonState.Pressed || !(IsMouseCaptureWithin || IsMouseOver)) return v;
            double range = Maximum - Minimum, length = RailLength();
            if (range <= 0 || length <= 0) return v;
            return Math.Abs(v - reference) / range * length <= ReferenceSnapDistance ? reference : v;
        }

        /// <summary>The distance the value point travels from the minimum to the maximum.</summary>
        private double RailLength()
            => _track == null ? 0.0 : Math.Max(0.0, _track.ActualWidth - (_track.Thumb?.ActualWidth ?? 0.0));

        protected override void OnRender(DrawingContext drawingContext)
        {
            base.OnRender(drawingContext);
            if (ReferenceValue is not double reference || _track == null) return;
            double range = Maximum - Minimum, length = RailLength();
            if (range <= 0 || length <= 0) return;
            double fraction = (Math.Clamp(reference, Minimum, Maximum) - Minimum) / range;
            if (IsDirectionReversed) fraction = 1.0 - fraction;
            // The rail (2 units tall) runs along the track's middle; the value's thumb has its
            // left edge on the value (Themes/Generic.xaml), so the value's place is the track's
            // left edge plus the fraction of the travel.
            Point railMiddle = _track.TranslatePoint(new Point(0, _track.ActualHeight / 2.0), this);
            double x = railMiddle.X + fraction * length, y = railMiddle.Y;
            var mark = new StreamGeometry();
            using (var c = mark.Open())
            {
                c.BeginFigure(new Point(x, y + 1.0), true, true);
                c.LineTo(new Point(x - 4.0, y + 7.0), true, false);
                c.LineTo(new Point(x + 4.0, y + 7.0), true, false);
            }
            mark.Freeze();
            drawingContext.DrawGeometry(ReferenceMarkBrush, null, mark);
        }

        private Track? _track;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _track = GetTemplateChild("PART_Track") as Track;
        }

        protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnPreviewMouseLeftButtonDown(e);

            // A press already on the thumb drags natively; leave it alone.
            if (_track?.Thumb is not Thumb thumb || thumb.IsMouseOver)
                return;

            // Jump the value to the pointer (what IsMoveToPointEnabled did), then
            // settle layout so the thumb sits at the new position before it takes
            // the drag origin from the current pointer/screen coordinates.
            Value = SnapIfNeeded(_track.ValueFromPoint(e.GetPosition(_track)));
            UpdateLayout();
            Focus();

            // Hand this same press to the thumb: it captures the mouse and starts
            // its drag, so the gesture continues as a live drag with no second press.
            thumb.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, MouseButton.Left)
            {
                RoutedEvent = MouseLeftButtonDownEvent,
                Source = thumb,
            });
            e.Handled = true; // the track's repeat buttons must not also process the press
        }

        /// <summary>The click-to-position value with the slider's own tick snapping applied
        /// (setting Value directly bypasses the Slider's internal snap path).</summary>
        private double SnapIfNeeded(double value)
        {
            if (IsSnapToTickEnabled && TickFrequency > 0)
                value = Minimum + Math.Round((value - Minimum) / TickFrequency) * TickFrequency;
            return Math.Clamp(value, Minimum, Maximum);
        }
    }
}

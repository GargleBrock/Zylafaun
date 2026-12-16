using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The vertical volume slider the velocity lane's Alt+Click gesture opens —
    /// built to the user's specification of 2026-08-05 (a deliberate bespoke
    /// control, like the Navigator's SlimSliders; NOT a ZySlider):
    /// white background; a narrow black vertical bar at the center; a horizontal
    /// bar crossing it that moves by grabbing or by the scroll wheel; the rail
    /// below the horizontal bar wears the highlight color (#FF1DDDE0) and above
    /// it stays black; 1px tick marks extend in from both sides, alternating
    /// longer/shorter, and never reach the bar; the bar keeps a 5px margin to
    /// the control's bottom and a 4px margin at its top below the value text,
    /// which reads 0.0 at the bottom of travel and 1.0 at the top.
    /// <see cref="Value"/> is that 0..1 number; the caller maps it to its range.
    /// Takes no focus and is no tab stop, so no keystroke can act on it.
    /// </summary>
    public class VerticalVolumeSlider : FrameworkElement
    {
        private const double TextBandHeight = 12.0; // value readout at the top
        private const double TopMargin = 4.0;       // text box → top of the bar
        private const double BottomMargin = 5.0;    // bottom of the bar → control bottom
        private const double RailWidth = 2.0;
        private const double ThumbWidth = 11.0;
        private const double ThumbHeight = 3.0;
        private const double TickLong = 6.0;
        private const double TickShort = 4.0;
        private const int TickCount = 21;           // every 0.05 of travel, alternating
        private const double ThumbGrabSlopPx = 5.0;

        private static readonly Brush RailBrush = Brushes.Black;
        private static readonly Brush ThumbBrush = Brushes.Black;
        private static readonly Brush TickBrush = Brushes.Black;
        private static readonly Brush FillBrush;
        private static readonly Typeface ValueTypeface = new(
            new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        static VerticalVolumeSlider()
        {
            var fill = new SolidColorBrush(Color.FromRgb(0x1D, 0xDD, 0xE0));
            fill.Freeze();
            FillBrush = fill;
        }

        private bool _isDragging;

        public VerticalVolumeSlider()
        {
            Focusable = false;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(double), typeof(VerticalVolumeSlider),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender, OnValueChanged, CoerceValue01));

        /// <summary>The volume position, 0.0 (bar at the bottom) to 1.0 (bar at the top).</summary>
        public double Value
        {
            get => (double)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        private static object CoerceValue01(DependencyObject d, object baseValue)
            => Math.Clamp((double)baseValue, 0.0, 1.0);

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((VerticalVolumeSlider)d).ValueChanged?.Invoke(d,
                new RoutedPropertyChangedEventArgs<double>((double)e.OldValue, (double)e.NewValue));

        public event RoutedPropertyChangedEventHandler<double>? ValueChanged;

        // ---- D520 seventh amendment: the reference mark ----

        public static readonly DependencyProperty ReferenceValueProperty = DependencyProperty.Register(
            nameof(ReferenceValue), typeof(double?), typeof(VerticalVolumeSlider),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// D520 seventh amendment (his words 2026-11-18: "reference marks at the point where the
        /// slider was when the control was first opened, so the user can return to those"): the
        /// position (0..1) a magenta outline is drawn round, where the horizontal bar stood when
        /// the slider opened. Null: no mark.
        /// </summary>
        public double? ReferenceValue
        {
            get => (double?)GetValue(ReferenceValueProperty);
            set => SetValue(ReferenceValueProperty, value);
        }

        /// <summary>
        /// How near the reference mark, in units, a drag of the bar is pulled onto it ("snap to
        /// those points when the cursor is within 3.3 pixels of it"); 0: never. The mouse wheel
        /// passes the mark freely.
        /// </summary>
        public double ReferenceSnapDistance { get; set; }

        private static readonly Brush ReferenceMarkPen = MakeFrozenBrush(Color.FromRgb(0xFF, 0x00, 0xFF));
        private static Brush MakeFrozenBrush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        private const double ReferenceMarkHalfWidth = 7.0;   // 1.5 wider than the bar on each side
        private const double ReferenceMarkHalfHeight = 3.5;  // 2 taller than the bar on each side

        private double RailTop => TextBandHeight + TopMargin;
        private double RailBottom => Math.Max(RailTop + 1, ActualHeight - BottomMargin);
        private double ThumbY => RailBottom - Value * (RailBottom - RailTop);

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            // White background — also the hit-test surface.
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));

            double cx = Math.Round(w / 2.0);
            double railTop = RailTop, railBottom = RailBottom;
            double thumbY = ThumbY;

            // The value text box: current position, 0.0..1.0.
            var text = new FormattedText(
                Value.ToString("0.00", CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                ValueTypeface, 9.0, Brushes.Black,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, new Point(cx - text.Width / 2.0, (TextBandHeight - text.Height) / 2.0));

            // Tick marks: 1px lines extending IN from both sides, stopping short of
            // the bar. Alternating longer, shorter, longer, shorter from the bottom.
            for (int i = 0; i < TickCount; i++)
            {
                double t = i / (double)(TickCount - 1);
                double y = Math.Round(railBottom - t * (railBottom - railTop));
                double len = i % 2 == 0 ? TickLong : TickShort;
                dc.DrawRectangle(TickBrush, null, new Rect(0, y, len, 1));
                dc.DrawRectangle(TickBrush, null, new Rect(w - len, y, len, 1));
            }

            // The vertical bar: highlight color below the horizontal bar, black above.
            double railX = cx - RailWidth / 2.0;
            if (thumbY > railTop)
                dc.DrawRectangle(RailBrush, null, new Rect(railX, railTop, RailWidth, thumbY - railTop));
            if (railBottom > thumbY)
                dc.DrawRectangle(FillBrush, null, new Rect(railX, thumbY, RailWidth, railBottom - thumbY));

            // D520 seventh amendment: the reference mark, a 1-unit magenta outline round the
            // place the bar stood when the slider opened; the bar sits inside it there.
            if (ReferenceValue is double reference)
            {
                double ry = RailBottom - Math.Clamp(reference, 0.0, 1.0) * (railBottom - railTop);
                var pen = new Pen(ReferenceMarkPen, 1.0);
                pen.Freeze();
                dc.DrawRectangle(null, pen, new Rect(cx - ReferenceMarkHalfWidth + 0.5, ry - ReferenceMarkHalfHeight,
                    2 * ReferenceMarkHalfWidth - 1.0, 2 * ReferenceMarkHalfHeight));
            }

            // The horizontal bar (the grabbable value marker) crossing the vertical bar.
            dc.DrawRectangle(ThumbBrush, null,
                new Rect(cx - ThumbWidth / 2.0, thumbY - ThumbHeight / 2.0, ThumbWidth, ThumbHeight));
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            var pos = e.GetPosition(this);
            if (Math.Abs(pos.Y - ThumbY) <= ThumbGrabSlopPx + ThumbHeight / 2.0)
            {
                _isDragging = true;
                CaptureMouse();
                e.Handled = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_isDragging) return;
            double y = e.GetPosition(this).Y;
            double span = RailBottom - RailTop;
            if (span <= 0) return;
            double value = (RailBottom - y) / span;
            // D520 seventh amendment: within the snap distance of the reference mark the bar
            // sits on the mark.
            if (ReferenceValue is double reference && ReferenceSnapDistance > 0
                && Math.Abs(value - reference) * span <= ReferenceSnapDistance)
                value = reference;
            Value = value;
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (_isDragging)
            {
                _isDragging = false;
                ReleaseMouseCapture();
                e.Handled = true;
            }
        }
    }
}

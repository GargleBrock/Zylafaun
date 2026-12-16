using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A small ridged thumb wheel, the miniature of the counterpoint studio's
    /// style-period scrub wheel (<c>StyleTimelineControl</c>): a narrow vertical
    /// strip with a barrel shading across its width and horizontal knurl ridges
    /// whose offset tracks <see cref="Value"/>, so turning it visibly ROLLS the
    /// ridges. Drag it vertically (down = higher) or spin the mouse wheel to change
    /// the value; the ridges light the highlight teal while the pointer is over it.
    /// Stretches to the height of whatever it sits beside (here, the big rate digit).
    /// </summary>
    public sealed class KnurledThumbWheel : FrameworkElement
    {
        private const double RidgeSpacing = 5.0;   // knurl pitch (smaller than the studio wheel's 7)
        private const double RollPxPerUnit = 2.0;   // how far the ridges roll per value step
        private const double DragPxPerUnit = 5.0;   // drag sensitivity

        private static readonly Brush BarrelBrush = MakeBarrel();
        private static readonly Pen RidgePen = FrozenPen(0x3A, 0x3A, 0x40, 1);
        private static readonly Pen RidgeHotPen = FrozenPen(0x12, 0x76, 0x78, 1);
        private static readonly Pen EdgePen = FrozenPen(0x00, 0x00, 0x00, 1);

        private bool _hot;
        private bool _dragging;
        private Point _dragStart;
        private int _dragStartValue;

        public KnurledThumbWheel()
        {
            Focusable = false;
            SnapsToDevicePixels = true;
            Width = 16;
            Cursor = Cursors.SizeNS;
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(int), typeof(KnurledThumbWheel),
            new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsRender, OnValueChanged));

        public int Value
        {
            get => (int)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
            nameof(Minimum), typeof(int), typeof(KnurledThumbWheel), new PropertyMetadata(1));

        public int Minimum
        {
            get => (int)GetValue(MinimumProperty);
            set => SetValue(MinimumProperty, value);
        }

        public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
            nameof(Maximum), typeof(int), typeof(KnurledThumbWheel), new PropertyMetadata(64));

        public int Maximum
        {
            get => (int)GetValue(MaximumProperty);
            set => SetValue(MaximumProperty, value);
        }

        public event EventHandler? ValueChanged;

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var wheel = (KnurledThumbWheel)d;
            int clamped = Math.Clamp((int)e.NewValue, wheel.Minimum, wheel.Maximum);
            if (clamped != (int)e.NewValue)
            {
                wheel.Value = clamped; // re-enters with the clamped value
                return;
            }
            wheel.ValueChanged?.Invoke(wheel, EventArgs.Empty);
        }

        protected override void OnMouseEnter(MouseEventArgs e)
        {
            _hot = true;
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            if (!_dragging)
            {
                _hot = false;
                InvalidateVisual();
            }
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            Value = Math.Clamp(Value + (e.Delta > 0 ? 1 : -1), Minimum, Maximum);
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            _dragging = true;
            _dragStart = e.GetPosition(this);
            _dragStartValue = Value;
            CaptureMouse();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_dragging) return;
            double dy = e.GetPosition(this).Y - _dragStart.Y; // down = increase
            Value = Math.Clamp(_dragStartValue + (int)Math.Round(dy / DragPxPerUnit), Minimum, Maximum);
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (_dragging)
            {
                _dragging = false;
                ReleaseMouseCapture();
                if (!IsMouseOver) _hot = false;
                InvalidateVisual();
                e.Handled = true;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            var rect = new Rect(0, 0, w, h);
            dc.DrawRectangle(BarrelBrush, EdgePen, rect);

            dc.PushClip(new RectangleGeometry(rect));
            var pen = _hot ? RidgeHotPen : RidgePen;
            // Ridges roll as Value changes: the offset shifts by RollPxPerUnit per step.
            double roll = ((Value * RollPxPerUnit) % RidgeSpacing + RidgeSpacing) % RidgeSpacing;
            for (double y = roll; y < h; y += RidgeSpacing)
            {
                double snapped = Math.Round(y) + 0.5;
                dc.DrawLine(pen, new Point(1.5, snapped), new Point(w - 1.5, snapped));
            }
            dc.Pop();
        }

        // Cross-width shading that reads as a cylinder seen edge-on: dark rims, lit center.
        private static Brush MakeBarrel()
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0),
                GradientStops =
                {
                    new GradientStop(Color.FromRgb(0x10, 0x10, 0x12), 0.0),
                    new GradientStop(Color.FromRgb(0x2C, 0x2C, 0x31), 0.5),
                    new GradientStop(Color.FromRgb(0x10, 0x10, 0x12), 1.0)
                }
            };
            brush.Freeze();
            return brush;
        }

        private static Pen FrozenPen(byte r, byte g, byte b, double thickness)
        {
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(r, g, b)), thickness);
            pen.Freeze();
            return pen;
        }
    }
}

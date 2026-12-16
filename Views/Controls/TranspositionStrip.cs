using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The strip of numbers over the piano roll's keyboard (D577, his order 2026-12-12): whole
    /// numbers rising from left to right on a white strip, and in front of them, at the middle,
    /// a magenta reticle that stays still. The number under the reticle is the strip's value.
    /// "Dragging right pulls the list of numbers into the negative direction. Dragging left
    /// pulls the strip of numbers into the positive direction."
    ///
    /// <para>The reticle is two short lines, one above the number and one below it, so that the
    /// number between them can be read.</para>
    ///
    /// <para>The strip stands at the left edge of the window, and so near the edge of the
    /// screen, where a pointer dragged left would soon have no room left to move. So while the
    /// button is held the pointer is out of sight and is set back to where the drag began after
    /// each movement: the drag has no end in either direction, and the pointer is found where it
    /// was when the button is let go.</para>
    ///
    /// <para>It only shows and reports a number. What the number does is its owner's: the owner
    /// sets <see cref="Minimum"/> and <see cref="Maximum"/> at <see cref="DragStarting"/>, acts
    /// at each <see cref="ValueDragged"/>, and finishes at <see cref="DragFinished"/>.</para>
    /// </summary>
    public sealed class TranspositionStrip : FrameworkElement
    {
        /// <summary>The distance from one number to the next, in WPF pixels: room for "−12" and a gap.</summary>
        public const double NumberSpacing = 20.0;

        private const double ReticleLength = 3.0, ReticleWidth = 1.5, NumberSize = 10.5;

        private static readonly Brush ReticleBrush = Frozen(Color.FromRgb(0xFF, 0x00, 0xFF));   // the cursor's magenta
        private static readonly Typeface NumberFace = new(
            new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        private double _position;      // the place on the strip under the reticle; whole when at rest
        private int _value;
        private bool _dragging;
        private ScreenPoint _pressedAt;

        public TranspositionStrip()
        {
            Cursor = Cursors.SizeWE;
            ClipToBounds = true;
            SnapsToDevicePixels = true;
        }

        /// <summary>The whole number under the reticle.</summary>
        public int Value => _value;

        /// <summary>The place on the strip under the reticle, between two numbers in the middle of a drag.</summary>
        internal double Position => _position;

        /// <summary>The lowest number the strip can be dragged to.</summary>
        public int Minimum { get; private set; } = -127;

        /// <summary>The highest number the strip can be dragged to.</summary>
        public int Maximum { get; private set; } = 127;

        /// <summary>True while the button is held on the strip.</summary>
        public bool IsDragging => _dragging;

        /// <summary>The button went down on the strip; nothing has moved yet.</summary>
        public event EventHandler? DragStarting;

        /// <summary>Another number came under the reticle in the middle of a drag.</summary>
        public event EventHandler? ValueDragged;

        /// <summary>The button was let go (or the mouse was taken away): the strip rests on its number.</summary>
        public event EventHandler? DragFinished;

        /// <summary>The numbers the strip can be dragged between.</summary>
        public void SetLimits(int minimum, int maximum)
        {
            Minimum = minimum;
            Maximum = Math.Max(minimum, maximum);
            InvalidateVisual();
        }

        /// <summary>Puts <paramref name="value"/> under the reticle. Raises nothing: the owner did it.</summary>
        public void Show(int value)
        {
            _value = value;
            _position = value;
            InvalidateVisual();
        }

        // ── The drag ─────────────────────────────────────────────────────────

        internal void BeginDrag()
        {
            if (_dragging) return;
            _dragging = true;
            DragStarting?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The strip moves with the pointer, <paramref name="pixels"/> to the right (or left, below 0).</summary>
        internal void DragBy(double pixels)
        {
            if (!_dragging || pixels == 0) return;
            _position = Math.Clamp(_position - pixels / NumberSpacing, Minimum, Maximum);
            int nearest = (int)Math.Round(_position, MidpointRounding.AwayFromZero);
            InvalidateVisual();
            if (nearest == _value) return;
            _value = nearest;
            ValueDragged?.Invoke(this, EventArgs.Empty);
        }

        internal void EndDrag()
        {
            if (!_dragging) return;
            _dragging = false;
            _position = _value;
            InvalidateVisual();
            DragFinished?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (!GetCursorPos(out _pressedAt) || !CaptureMouse()) return;
            Cursor = Cursors.None;
            BeginDrag();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging || !IsMouseCaptured || !GetCursorPos(out var now)) return;
            int moved = now.X - _pressedAt.X;
            if (moved != 0 || now.Y != _pressedAt.Y) SetCursorPos(_pressedAt.X, _pressedAt.Y);
            // Screen pixels to the window's own.
            DragBy(moved / VisualTreeHelper.GetDpi(this).DpiScaleX);
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (!_dragging) return;
            ReleaseMouseCapture();
            e.Handled = true;
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            Cursor = Cursors.SizeWE;
            EndDrag();
        }

        // ── Drawing ──────────────────────────────────────────────────────────

        protected override Size MeasureOverride(Size availableSize) => new(0, 0);

        protected override void OnRender(DrawingContext dc)
        {
            double width = ActualWidth, height = ActualHeight;
            if (width <= 0 || height <= 0) return;
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));

            double middle = width / 2;
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            int reach = (int)Math.Ceiling(middle / NumberSpacing) + 1;
            int nearest = (int)Math.Round(_position, MidpointRounding.AwayFromZero);
            for (int n = Math.Max(Minimum, nearest - reach); n <= Math.Min(Maximum, nearest + reach); n++)
            {
                var number = new FormattedText(Written(n), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    NumberFace, NumberSize, Brushes.Black, pixelsPerDip);
                dc.DrawText(number, new Point(
                    middle + (n - _position) * NumberSpacing - number.Width / 2, (height - number.Height) / 2));
            }

            double left = middle - ReticleWidth / 2;
            dc.DrawRectangle(ReticleBrush, null, new Rect(left, 0, ReticleWidth, ReticleLength));
            dc.DrawRectangle(ReticleBrush, null, new Rect(left, height - ReticleLength, ReticleWidth, ReticleLength));
        }

        /// <summary>A number as the strip writes it, with a true minus sign.</summary>
        public static string Written(int number)
            => number < 0 ? "−" + (-number).ToString(CultureInfo.InvariantCulture)
                : number.ToString(CultureInfo.InvariantCulture);

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        // ── The pointer ──────────────────────────────────────────────────────

        [StructLayout(LayoutKind.Sequential)]
        private struct ScreenPoint { public int X; public int Y; }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out ScreenPoint point);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetCursorPos(int x, int y);
    }
}

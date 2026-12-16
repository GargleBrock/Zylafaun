using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A row of piano keys that shows and plays MIDI notes (ruling D330). A key is LIT
    /// while its note is held — by the mouse on the key, or by a caller reporting a
    /// note from elsewhere through <see cref="SetNoteLit"/>. Pressing a key with the
    /// mouse raises <see cref="KeyPressed"/>, releasing it raises
    /// <see cref="KeyReleased"/>; dragging along the row with the button held moves
    /// from key to key. The control sounds nothing itself: its owner decides where a
    /// pressed key goes.
    /// </summary>
    public sealed class MidiKeyboardStrip : FrameworkElement
    {
        /// <summary>The lowest key drawn. Must be a C; the row runs up to <see cref="HighestPitch"/>, also a C.</summary>
        public int LowestPitch { get; set; } = 36;   // C2

        /// <summary>The highest key drawn.</summary>
        public int HighestPitch { get; set; } = 96;  // C7

        /// <summary>Raised when the mouse presses a key (its MIDI pitch).</summary>
        public event EventHandler<int>? KeyPressed;

        /// <summary>Raised when the mouse lets a key go (its MIDI pitch).</summary>
        public event EventHandler<int>? KeyReleased;

        private static readonly bool[] IsBlackInOctave =
            { false, true, false, true, false, false, true, false, true, false, true, false };

        private static readonly Brush WhiteKeyBrush = Frozen(Color.FromRgb(0xF2, 0xF2, 0xF2));
        private static readonly Brush BlackKeyBrush = Frozen(Color.FromRgb(0x18, 0x18, 0x18));
        private static readonly Brush LitKeyBrush = Frozen(Color.FromRgb(0x5E, 0xFC, 0xFF));   // the house lit colour
        private static readonly Brush LitBlackKeyBrush = Frozen(Color.FromRgb(0x1D, 0xDD, 0xE0));
        private static readonly Pen KeyEdgePen = FrozenPen(Color.FromRgb(0x3A, 0x3A, 0x3A), 1);
        private static readonly Brush OctaveLabelBrush = Frozen(Color.FromRgb(0x70, 0x70, 0x70));

        // How many holders each pitch has: the mouse and an outside source can hold the
        // same key at once, and it stays lit until both have let go.
        private readonly int[] _litCount = new int[128];
        private int _mousePitch = -1;

        public MidiKeyboardStrip()
        {
            Height = 56;
            Focusable = false;
            SnapsToDevicePixels = true;
        }

        /// <summary>
        /// Lights or unlights a key for a note sounding from outside the control. Each
        /// lit call must be answered by one unlit call. A pitch outside the row is ignored.
        /// </summary>
        public void SetNoteLit(int pitch, bool lit)
        {
            if (pitch < 0 || pitch > 127) return;
            _litCount[pitch] = Math.Max(0, _litCount[pitch] + (lit ? 1 : -1));
            InvalidateVisual();
        }

        /// <summary>Unlights every key and lets go of the key the mouse is holding, raising its release.</summary>
        public void ReleaseAll()
        {
            ReleaseMouseKey();
            Array.Clear(_litCount, 0, _litCount.Length);
            InvalidateVisual();
        }

        private static bool IsBlack(int pitch) => IsBlackInOctave[((pitch % 12) + 12) % 12];

        private int WhiteKeyCount()
        {
            int count = 0;
            for (int p = LowestPitch; p <= HighestPitch; p++) if (!IsBlack(p)) count++;
            return Math.Max(1, count);
        }

        // The rectangle each key is drawn in and hit-tested against. Black keys come
        // last in the list so they are drawn over, and found before, the white keys.
        private List<(int Pitch, Rect Bounds, bool Black)> KeyLayout()
        {
            var keys = new List<(int, Rect, bool)>();
            double width = ActualWidth, height = ActualHeight;
            if (width <= 0 || height <= 0) return keys;

            double whiteWidth = width / WhiteKeyCount();
            double blackWidth = whiteWidth * 0.62;
            double blackHeight = height * 0.62;

            var blacks = new List<(int, Rect, bool)>();
            int whiteIndex = 0;
            for (int p = LowestPitch; p <= HighestPitch; p++)
            {
                if (IsBlack(p))
                {
                    // A black key straddles the line between the white key before it and the one after.
                    blacks.Add((p, new Rect(whiteIndex * whiteWidth - blackWidth / 2, 0, blackWidth, blackHeight), true));
                }
                else
                {
                    keys.Add((p, new Rect(whiteIndex * whiteWidth, 0, whiteWidth, height), false));
                    whiteIndex++;
                }
            }
            keys.AddRange(blacks);
            return keys;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            // The whole strip takes the mouse, including the hairlines between keys.
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));

            var typeface = new Typeface("Segoe UI");
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            foreach (var (pitch, bounds, black) in KeyLayout())
            {
                bool lit = _litCount[pitch] > 0;
                Brush fill = black ? (lit ? LitBlackKeyBrush : BlackKeyBrush) : (lit ? LitKeyBrush : WhiteKeyBrush);
                dc.DrawRectangle(fill, KeyEdgePen, bounds);

                if (!black && pitch % 12 == 0)
                {
                    // Each C carries its octave number, middle C being C4.
                    var label = new FormattedText($"C{pitch / 12 - 1}", System.Globalization.CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight, typeface, 8, OctaveLabelBrush, pixelsPerDip);
                    dc.DrawText(label, new Point(bounds.X + (bounds.Width - label.Width) / 2, bounds.Bottom - label.Height - 1));
                }
            }
        }

        private int PitchAt(Point point)
        {
            var keys = KeyLayout();
            for (int i = keys.Count - 1; i >= 0; i--)
                if (keys[i].Bounds.Contains(point)) return keys[i].Pitch;
            return -1;
        }

        private void PressMouseKey(int pitch)
        {
            if (pitch == _mousePitch) return;
            ReleaseMouseKey();
            if (pitch < 0) return;
            _mousePitch = pitch;
            _litCount[pitch]++;
            InvalidateVisual();
            KeyPressed?.Invoke(this, pitch);
        }

        private void ReleaseMouseKey()
        {
            if (_mousePitch < 0) return;
            int pitch = _mousePitch;
            _mousePitch = -1;
            _litCount[pitch] = Math.Max(0, _litCount[pitch] - 1);
            InvalidateVisual();
            KeyReleased?.Invoke(this, pitch);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            CaptureMouse();
            PressMouseKey(PitchAt(e.GetPosition(this)));
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
                PressMouseKey(PitchAt(e.GetPosition(this)));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            ReleaseMouseKey();
            ReleaseMouseCapture();
            e.Handled = true;
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            ReleaseMouseKey();
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            InvalidateVisual();
        }

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static Pen FrozenPen(Color color, double thickness)
        {
            var pen = new Pen(Frozen(color), thickness);
            pen.Freeze();
            return pen;
        }
    }
}

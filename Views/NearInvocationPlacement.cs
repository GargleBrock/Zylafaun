using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace Zylafaun.Views
{
    /// <summary>
    /// Places a window near the point where it was invoked — the mouse cursor's
    /// position at the moment the caller decided to show it — instead of the center
    /// of the owner or the screen (his order 2026-08-24: "when our message boxes
    /// appear, they should appear reasonably close to where they were invoked").
    ///
    /// The invocation point is the CURSOR, captured when <see cref="Apply"/> runs,
    /// because nearly every message box is raised by a mouse gesture and the cursor
    /// is where that gesture happened. Two named consequences: a box raised by a
    /// KEY press appears near wherever the mouse is resting, and a box raised by
    /// background code (a load, a timer) appears near wherever the mouse happens to
    /// be — in both cases still where the user is working, which is the intent.
    ///
    /// The two parts Windows makes tricky, and how each is handled:
    /// 1. A SizeToContent window does not know its size until it is measured, and
    ///    it cannot be clamped to the screen without a size. So the window is set
    ///    to Manual placement and positioned in its Loaded handler — Loaded fires
    ///    after measure but before the first frame is drawn, so the window never
    ///    appears at one spot and jumps to another.
    /// 2. The cursor is reported in physical pixels; Window.Left/Top are in
    ///    device-independent units. The conversion uses the shown window's own
    ///    CompositionTarget transform. This application is system-DPI-aware (no
    ///    per-monitor manifest), so one scale governs every monitor and the
    ///    conversion is exact everywhere.
    ///
    /// The box's top-left corner lands a small offset below-right of the cursor —
    /// the title reads right at the point of invocation — and is pulled back inside
    /// the working area of the monitor the CURSOR is on (not the primary, not the
    /// owner's) when it would overhang an edge.
    /// </summary>
    internal static class NearInvocationPlacement
    {
        /// <summary>Offset from the cursor to the window's top-left corner, in DIPs.</summary>
        internal const double CursorOffset = 12.0;

        /// <summary>
        /// Captures the cursor position NOW and arranges for <paramref name="window"/>
        /// to appear near it when shown. Call before ShowDialog/Show. When the cursor
        /// cannot be read (it happens on a secure desktop), the window is left with
        /// whatever startup placement it already had — the caller's fallback stands.
        /// </summary>
        internal static void Apply(Window window)
        {
            if (!GetCursorPos(out POINT pt))
                return;

            window.WindowStartupLocation = WindowStartupLocation.Manual;
            RoutedEventHandler? onLoaded = null;
            onLoaded = (_, _) =>
            {
                window.Loaded -= onLoaded;
                try { PlaceNear(window, pt); }
                catch { /* placement is a convenience; never let it break the show */ }
            };
            window.Loaded += onLoaded;
        }

        private static void PlaceNear(Window window, POINT physicalCursor)
        {
            // Physical pixels → DIPs, by the shown window's own transform.
            double scaleX = 1.0, scaleY = 1.0;
            var source = PresentationSource.FromVisual(window);
            if (source?.CompositionTarget != null)
            {
                scaleX = source.CompositionTarget.TransformToDevice.M11;
                scaleY = source.CompositionTarget.TransformToDevice.M22;
            }
            if (scaleX <= 0) scaleX = 1.0;
            if (scaleY <= 0) scaleY = 1.0;

            double cursorX = physicalCursor.X / scaleX;
            double cursorY = physicalCursor.Y / scaleY;

            Rect area = MonitorWorkArea.ForPhysicalPoint(physicalCursor, window);

            double w = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
            double h = window.ActualHeight > 0 ? window.ActualHeight : window.Height;
            if (double.IsNaN(w) || w <= 0) w = 0;
            if (double.IsNaN(h) || h <= 0) h = 0;

            (double left, double top) = PlaceAndClamp(cursorX, cursorY, w, h, area);
            window.Left = left;
            window.Top = top;
        }

        /// <summary>
        /// The placement arithmetic, kept free of window state so it is unit-testable:
        /// top-left at the cursor plus the offset, pulled back inside
        /// <paramref name="area"/> when the window would overhang its right or bottom
        /// edge, and never pushed past its left or top. A window larger than the area
        /// pins to the area's top-left rather than being pulled two ways at once.
        /// </summary>
        internal static (double Left, double Top) PlaceAndClamp(
            double cursorX, double cursorY, double width, double height, Rect area)
        {
            double left = cursorX + CursorOffset;
            double top = cursorY + CursorOffset;

            if (area.Width > 0 && area.Height > 0)
            {
                left = Math.Min(left, area.Right - width);
                top = Math.Min(top, area.Bottom - height);
                left = Math.Max(left, area.Left);
                top = Math.Max(top, area.Top);
            }

            return (left, top);
        }

        /// <summary>The cursor's position in physical pixels; false when it cannot be
        /// read (a secure desktop).</summary>
        internal static bool TryGetCursorPos(out POINT point) => GetCursorPos(out point);

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINT { public int X, Y; }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT lpPoint);
    }
}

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
        /// <param name="clearOfTaskbar">True keeps the window off the strip beside the taskbar
        /// when it is asked for from there (<see cref="ClearOfTaskbar"/>).</param>
        internal static void Apply(Window window, bool clearOfTaskbar = false)
        {
            if (!GetCursorPos(out POINT pt))
                return;

            // Read now, while the taskbar's preview still stands under the pointer.
            int? previewTop = clearOfTaskbar ? TopOfOtherProgramsWindowAt(pt) : null;

            window.WindowStartupLocation = WindowStartupLocation.Manual;
            RoutedEventHandler? onLoaded = null;
            onLoaded = (_, _) =>
            {
                window.Loaded -= onLoaded;
                try { PlaceNear(window, pt, clearOfTaskbar, previewTop); }
                catch { /* placement is a convenience; never let it break the show */ }
            };
            window.Loaded += onLoaded;
        }

        private static void PlaceNear(Window window, POINT physicalCursor, bool clearOfTaskbar, int? previewTop)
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
            if (clearOfTaskbar)
            {
                area = ClearOfTaskbar(cursorX, cursorY, area,
                    MonitorWorkArea.WholeScreenForPhysicalPoint(physicalCursor, window), previewTop / scaleY);
                Diagnostics.StartupLogger.Log($"Exit box asked for with the pointer at {physicalCursor.X},{physicalCursor.Y}; "
                    + $"upper edge of another program's window under it: {previewTop?.ToString() ?? "none"}");
            }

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

        /// <summary>The share of the screen beside the taskbar where Windows stands its own
        /// lists and window previews: they open against the taskbar and end inside it.</summary>
        internal const double TaskbarListShare = 1.0 / 3.0;

        /// <summary>The space left between a taskbar preview and the box above it, in DIPs.</summary>
        internal const double GapAbovePreview = 8.0;

        /// <summary>How far above the cursor the box ends when no preview's upper edge was
        /// found, in DIPs: more than the height of the row that holds a preview's X.</summary>
        internal const double GapAboveCursor = 48.0;

        /// <summary>The farthest above the cursor a preview's upper edge is looked for, in
        /// DIPs. The X stands at the preview's top. An edge farther off belongs to the
        /// right-click list, which is gone before the box comes.</summary>
        internal const double PreviewEdgeReach = 96.0;

        /// <summary>
        /// D606: the part of <paramref name="area"/> a window may stand in when it was asked for
        /// from the taskbar. Windows draws the taskbar's right-click list and its window previews
        /// in layers above every program's windows, topmost ones too, so nothing of ours can be
        /// put in front of them; and a preview stays for as long as the pointer rests on it.
        ///
        /// Taskbar at the bottom, the cursor above it in the strip where previews stand: the area
        /// ends just above the preview (<paramref name="previewTop"/>), or a little above the
        /// cursor where no preview's edge was found (D606 first amendment). The cursor on the
        /// taskbar itself, or a taskbar on another edge: the whole strip, a third of the area, is
        /// taken off. The cursor anywhere else: the area as it is. The taskbar's edge is the one
        /// where <paramref name="area"/> falls short of <paramref name="screen"/>; where none does
        /// (a taskbar that hides itself), the bottom.
        /// </summary>
        internal static Rect ClearOfTaskbar(double cursorX, double cursorY, Rect area, Rect screen, double? previewTop)
        {
            if (area.IsEmpty || area.Width <= 0 || area.Height <= 0) return area;
            double across = area.Width * TaskbarListShare, down = area.Height * TaskbarListShare;

            if (!screen.IsEmpty && area.Bottom >= screen.Bottom)
            {
                if (area.Top > screen.Top)
                    return cursorY >= area.Top + down ? area
                        : new Rect(area.Left, area.Top + down, area.Width, area.Height - down);
                if (area.Left > screen.Left)
                    return cursorX >= area.Left + across ? area
                        : new Rect(area.Left + across, area.Top, area.Width - across, area.Height);
                if (area.Right < screen.Right)
                    return cursorX <= area.Right - across ? area
                        : new Rect(area.Left, area.Top, area.Width - across, area.Height);
            }
            if (cursorY <= area.Bottom - down) return area;

            double end = cursorY >= area.Bottom ? area.Bottom - down
                : previewTop is double top && top <= cursorY && cursorY - top <= PreviewEdgeReach ? top - GapAbovePreview
                : cursorY - GapAboveCursor;
            return new Rect(area.Left, area.Top, area.Width, Math.Max(0, end - area.Top));
        }

        /// <summary>The upper edge, in physical pixels, of the window under <paramref name="at"/>
        /// when it belongs to another program (the taskbar's preview, for one); null when it is
        /// ours or its edge is not within 400 pixels. The edge is looked for point by point, since
        /// the window that holds the previews is as large as the screen and is clear, to the eye
        /// and to the mouse, everywhere but at the preview.</summary>
        private static int? TopOfOtherProgramsWindowAt(POINT at)
        {
            try
            {
                IntPtr under = GetAncestor(WindowFromPoint(at), GA_ROOT);
                if (under == IntPtr.Zero) return null;
                GetWindowThreadProcessId(under, out uint owner);
                if (owner == (uint)Environment.ProcessId) return null;
                for (int up = 1; up <= 400; up++)
                    if (GetAncestor(WindowFromPoint(new POINT { X = at.X, Y = at.Y - up }), GA_ROOT) != under)
                        return at.Y - up + 1;
                return null;
            }
            catch { return null; }
        }

        private const uint GA_ROOT = 2;

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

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

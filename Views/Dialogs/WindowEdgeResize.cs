using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// Resizing a borderless house window from its edges and corners (D415 eighth amendment,
    /// his order 2026-11-26: "I'd like to be able to resize the Notation window"). A
    /// DialogLite has no frame of Windows' own (WindowStyle None, AllowsTransparency), so
    /// Windows offers no edges to drag; with <c>ResizeMode="CanResize"</c> the window still
    /// carries the sizing style, and answering Windows' hit test with an edge's code there
    /// makes Windows run the resize itself: its resize pointers, its live resize, its
    /// snapping, and the window's MinWidth and MinHeight.
    ///
    /// <para>The edges are a band <c>side</c> units wide on the left, right and bottom and
    /// <c>top</c> units high along the top, the corners the first <c>corner</c> units of each
    /// band from a corner. The window must paint the bands (a layered window's clear pixels
    /// are never hit-tested). Rectangles given as kept for the window (its title-bar buttons)
    /// stay the window's own. Only the Notation window uses it for now; DialogLiteWindow and
    /// its style are not changed.</para>
    /// </summary>
    public static class WindowEdgeResize
    {
        internal const int HTCLIENT = 1;
        internal const int HTLEFT = 10;
        internal const int HTRIGHT = 11;
        internal const int HTTOP = 12;
        internal const int HTTOPLEFT = 13;
        internal const int HTTOPRIGHT = 14;
        internal const int HTBOTTOM = 15;
        internal const int HTBOTTOMLEFT = 16;
        internal const int HTBOTTOMRIGHT = 17;

        private const int WM_NCHITTEST = 0x0084;

        /// <summary>Lets <paramref name="window"/> be resized from its edges once it has a
        /// handle. <paramref name="keptRects"/> gives, in window coordinates, the rectangles
        /// that stay the window's own (asked at each hit test, so they follow the layout).</summary>
        public static void Attach(Window window, double side, double top, double corner, Func<IEnumerable<Rect>>? keptRects)
        {
            void Install()
            {
                if (PresentationSource.FromVisual(window) is not HwndSource source) return;
                source.AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                {
                    if (msg != WM_NCHITTEST) return IntPtr.Zero;
                    if (window.WindowState != WindowState.Normal || window.ResizeMode is ResizeMode.NoResize or ResizeMode.CanMinimize)
                        return IntPtr.Zero;
                    try
                    {
                        long l = lParam.ToInt64();
                        var screen = new Point(unchecked((short)(l & 0xFFFF)), unchecked((short)((l >> 16) & 0xFFFF)));
                        var p = window.PointFromScreen(screen);
                        int code = HitTest(new Size(window.ActualWidth, window.ActualHeight), p, side, top, corner, keptRects?.Invoke());
                        if (code == HTCLIENT) return IntPtr.Zero;
                        handled = true;
                        return new IntPtr(code);
                    }
                    catch { return IntPtr.Zero; }
                });
            }

            if (PresentationSource.FromVisual(window) != null) Install();
            else window.SourceInitialized += (_, _) => Install();
        }

        /// <summary>
        /// The hit-test code for a point in a window of the given size: an edge or a corner
        /// inside the bands, the window's own (HTCLIENT) everywhere else and inside the kept
        /// rectangles.
        /// </summary>
        internal static int HitTest(Size window, Point p, double side, double top, double corner, IEnumerable<Rect>? kept)
        {
            if (p.X < 0 || p.Y < 0 || p.X >= window.Width || p.Y >= window.Height) return HTCLIENT;
            if (kept != null)
                foreach (var r in kept)
                    if (r.Contains(p)) return HTCLIENT;

            bool left = p.X < side, right = p.X >= window.Width - side;
            bool topBand = p.Y < top, bottom = p.Y >= window.Height - side;
            bool nearLeft = p.X < corner, nearRight = p.X >= window.Width - corner;
            bool nearTop = p.Y < corner, nearBottom = p.Y >= window.Height - corner;

            if ((topBand && nearLeft) || (left && nearTop)) return HTTOPLEFT;
            if ((topBand && nearRight) || (right && nearTop)) return HTTOPRIGHT;
            if ((bottom && nearLeft) || (left && nearBottom)) return HTBOTTOMLEFT;
            if ((bottom && nearRight) || (right && nearBottom)) return HTBOTTOMRIGHT;
            if (left) return HTLEFT;
            if (right) return HTRIGHT;
            if (topBand) return HTTOP;
            if (bottom) return HTBOTTOM;
            return HTCLIENT;
        }
    }
}

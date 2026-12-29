using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Zylafaun.Views
{
    /// <summary>
    /// The usable area of the monitor a window is on, in device-independent units —
    /// the screen minus whatever the taskbar and any other appbar reserve.
    ///
    /// WPF has no per-monitor equivalent. <c>SystemParameters.WorkArea</c> reports the
    /// PRIMARY monitor only, and <c>SystemParameters.VirtualScreen*</c> reports the
    /// bounding rectangle of all monitors together, which on unequal displays includes
    /// space no monitor covers. Neither answers "where may this window go", so the
    /// question is put to Windows directly.
    /// </summary>
    internal static class MonitorWorkArea
    {
        /// <summary>
        /// The working area of the monitor <paramref name="window"/> mostly sits on, in
        /// DIPs. Returns the primary monitor's working area if the window has no handle
        /// yet or Windows declines to answer.
        /// </summary>
        internal static Rect For(Window window)
        {
            var fallback = SystemParameters.WorkArea;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return fallback;

                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (monitor == IntPtr.Zero) return fallback;

                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (!GetMonitorInfo(monitor, ref info)) return fallback;

                // GetMonitorInfo answers in physical pixels; Left/Top are in DIPs.
                double scaleX = 1.0, scaleY = 1.0;
                var source = PresentationSource.FromVisual(window);
                if (source?.CompositionTarget != null)
                {
                    scaleX = source.CompositionTarget.TransformToDevice.M11;
                    scaleY = source.CompositionTarget.TransformToDevice.M22;
                }
                if (scaleX <= 0) scaleX = 1.0;
                if (scaleY <= 0) scaleY = 1.0;

                return new Rect(
                    info.rcWork.left / scaleX,
                    info.rcWork.top / scaleY,
                    (info.rcWork.right - info.rcWork.left) / scaleX,
                    (info.rcWork.bottom - info.rcWork.top) / scaleY);
            }
            catch
            {
                return fallback;
            }
        }

        /// <summary>
        /// The working area of the monitor holding <paramref name="physicalPoint"/>
        /// (a point in physical pixels — a cursor position), in DIPs. The DIP
        /// conversion uses <paramref name="dpiContext"/>'s presentation transform;
        /// this application is system-DPI-aware, so that one scale is exact for
        /// every monitor. Falls back to the primary monitor's working area when
        /// Windows declines to answer.
        /// </summary>
        internal static Rect ForPhysicalPoint(NearInvocationPlacement.POINT physicalPoint, Window dpiContext)
            => AreaForPhysicalPoint(physicalPoint, dpiContext, wholeScreen: false);

        /// <summary>As <see cref="ForPhysicalPoint"/>, but the whole monitor, the taskbar's
        /// strip with it: set against the working area it tells which edge the taskbar is on.</summary>
        internal static Rect WholeScreenForPhysicalPoint(NearInvocationPlacement.POINT physicalPoint, Window dpiContext)
            => AreaForPhysicalPoint(physicalPoint, dpiContext, wholeScreen: true);

        private static Rect AreaForPhysicalPoint(
            NearInvocationPlacement.POINT physicalPoint, Window dpiContext, bool wholeScreen)
        {
            var fallback = SystemParameters.WorkArea;
            try
            {
                IntPtr monitor = MonitorFromPoint(physicalPoint, MONITOR_DEFAULTTONEAREST);
                if (monitor == IntPtr.Zero) return fallback;

                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (!GetMonitorInfo(monitor, ref info)) return fallback;

                double scaleX = 1.0, scaleY = 1.0;
                var source = PresentationSource.FromVisual(dpiContext);
                if (source?.CompositionTarget != null)
                {
                    scaleX = source.CompositionTarget.TransformToDevice.M11;
                    scaleY = source.CompositionTarget.TransformToDevice.M22;
                }
                if (scaleX <= 0) scaleX = 1.0;
                if (scaleY <= 0) scaleY = 1.0;

                RECT part = wholeScreen ? info.rcMonitor : info.rcWork;
                return new Rect(
                    part.left / scaleX,
                    part.top / scaleY,
                    (part.right - part.left) / scaleX,
                    (part.bottom - part.top) / scaleY);
            }
            catch
            {
                return fallback;
            }
        }

        /// <summary>
        /// D415 seventh amendment (2026-11-08): the working area, in DIPs, of a monitor
        /// OTHER than the one <paramref name="window"/> mostly sits on — the largest such
        /// monitor when there are several. Null when there is only one monitor, when the
        /// window has no handle yet, or when Windows declines to answer.
        /// </summary>
        internal static Rect? OtherThan(Window window)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return null;
                IntPtr own = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (own == IntPtr.Zero) return null;

                RECT? best = null;
                long bestArea = -1;
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
                {
                    if (monitor == own) return true;
                    var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                    if (!GetMonitorInfo(monitor, ref info)) return true;
                    long area = (long)(info.rcWork.right - info.rcWork.left) * (info.rcWork.bottom - info.rcWork.top);
                    if (area > bestArea) { bestArea = area; best = info.rcWork; }
                    return true;
                }, IntPtr.Zero);
                if (best is not RECT r) return null;

                // Physical pixels to DIPs: this application is system-DPI-aware, so the
                // window's one presentation scale is exact for every monitor.
                double scaleX = 1.0, scaleY = 1.0;
                var source = PresentationSource.FromVisual(window);
                if (source?.CompositionTarget != null)
                {
                    scaleX = source.CompositionTarget.TransformToDevice.M11;
                    scaleY = source.CompositionTarget.TransformToDevice.M22;
                }
                if (scaleX <= 0) scaleX = 1.0;
                if (scaleY <= 0) scaleY = 1.0;
                return new Rect(r.left / scaleX, r.top / scaleY,
                    (r.right - r.left) / scaleX, (r.bottom - r.top) / scaleY);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// D500 third amendment (2026-11-16): the top edge of <paramref name="window"/> as it
        /// shows on the screen, in DIPs — the top of its title bar, not of its content. A
        /// maximized window's own rectangle starts a few pixels above its monitor, so the
        /// answer is never above the top of that monitor's working area. Null when the
        /// window has no handle yet or Windows declines to answer.
        /// </summary>
        internal static double? VisibleTopOf(Window window)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return null;
                if (!GetWindowRect(hwnd, out RECT outer)) return null;
                int top = outer.top;

                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (monitor != IntPtr.Zero)
                {
                    var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                    if (GetMonitorInfo(monitor, ref info) && top < info.rcWork.top) top = info.rcWork.top;
                }

                double scaleY = 1.0;
                var source = PresentationSource.FromVisual(window);
                if (source?.CompositionTarget != null) scaleY = source.CompositionTarget.TransformToDevice.M22;
                if (scaleY <= 0) scaleY = 1.0;
                return top / scaleY;
            }
            catch
            {
                return null;
            }
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr lprcMonitor, IntPtr data);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc callback, IntPtr data);

        private const uint MONITOR_DEFAULTTONEAREST = 2;

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(NearInvocationPlacement.POINT pt, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }
    }
}

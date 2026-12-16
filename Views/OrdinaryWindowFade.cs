using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Zylafaun.Views
{
    /// <summary>
    /// Fades an ordinary (not see-through) window in, with Windows applying one transparency
    /// level to the whole window, and makes it an ordinary window again when the fade ends
    /// (his order 2026-12-08: "try the simpler way first").
    ///
    /// <para>Why: a see-through WPF window (<c>AllowsTransparency</c>) is copied back from the
    /// graphics card every time anything in it changes. The Transport window's running time
    /// changes about thirty times a second, and while it was open the piano roll's playback ran
    /// at half its frame rate. A window faded this way is treated specially by Windows only for
    /// the half second of its fade.</para>
    /// </summary>
    internal static class OrdinaryWindowFade
    {
        private const int GwlExStyle = -20;
        private const long WsExLayered = 0x00080000;
        private const uint LwaAlpha = 0x2;
        private const uint RdwInvalidate = 0x1, RdwErase = 0x4, RdwAllChildren = 0x80, RdwFrame = 0x400;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint colorKey, byte alpha, uint flags);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);

        /// <summary>The fade under way on a window, so a second fade on it replaces the first.</summary>
        private sealed class FadeRun
        {
            public EventHandler? Step;
        }

        private static readonly ConditionalWeakTable<Window, FadeRun> Running = new();

        private const int WmStyleChanging = 0x007C;

        /// <summary>
        /// Per window: whether the layered style is wanted now, and the message hook that keeps
        /// it. WPF takes the layered style off any window not made see-through as soon as it is
        /// put on (its own handling of the style-changing message), so while a fade wants it the
        /// hook puts it back into the style being set.
        /// </summary>
        private sealed class LayeredHold
        {
            public bool Wanted;
            public HwndSourceHook? Hook;
        }

        private static readonly ConditionalWeakTable<Window, LayeredHold> Holds = new();

        private static IntPtr HandleOf(Window window) => new WindowInteropHelper(window).Handle;

        private static LayeredHold HoldFor(Window window, IntPtr hwnd)
        {
            var hold = Holds.GetValue(window, _ => new LayeredHold());
            if (hold.Hook == null && HwndSource.FromHwnd(hwnd) is HwndSource source)
            {
                hold.Hook = (IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                {
                    if (msg == WmStyleChanging && wParam.ToInt64() == GwlExStyle && hold.Wanted && lParam != IntPtr.Zero)
                    {
                        // STYLESTRUCT: the old style, then the new one.
                        int styleNew = Marshal.ReadInt32(lParam, 4);
                        Marshal.WriteInt32(lParam, 4, styleNew | (int)WsExLayered);
                        handled = true;
                    }
                    return IntPtr.Zero;
                };
                source.AddHook(hold.Hook);
            }
            return hold;
        }

        /// <summary>
        /// Whether Windows is applying a transparency level to the window now (its layered
        /// style is set). False once a fade has ended.
        /// </summary>
        public static bool IsLayered(Window window)
        {
            var hwnd = HandleOf(window);
            return hwnd != IntPtr.Zero && (GetWindowLongPtr(hwnd, GwlExStyle).ToInt64() & WsExLayered) != 0;
        }

        /// <summary>
        /// Makes the window fully transparent, so that when it is next shown its first frame is
        /// not seen at full strength before the fade starts. Call before showing it (in
        /// SourceInitialized for the first showing, or when it is hidden). False when the
        /// window has no handle yet.
        /// </summary>
        public static bool MakeInvisible(Window window)
        {
            var hwnd = HandleOf(window);
            if (hwnd == IntPtr.Zero) return false;
            HoldFor(window, hwnd).Wanted = true;
            SetLayered(hwnd, true);
            SetLayeredWindowAttributes(hwnd, 0, 0, LwaAlpha);
            return true;
        }

        /// <summary>
        /// Fades the window from fully transparent to fully opaque over
        /// <paramref name="seconds"/>, one step each frame, then makes it an ordinary window
        /// again. A window with no handle, or closed during the fade, is left as it is.
        /// </summary>
        public static void FadeIn(Window window, double seconds)
        {
            var hwnd = HandleOf(window);
            if (hwnd == IntPtr.Zero) return;

            StopRunning(window);
            MakeInvisible(window);

            var clock = Stopwatch.StartNew();
            var run = new FadeRun();
            run.Step = (_, _) =>
            {
                if (PresentationSource.FromVisual(window) == null)
                {
                    StopRunning(window);
                    return;
                }

                double done = seconds <= 0 ? 1.0 : clock.Elapsed.TotalSeconds / seconds;
                if (done < 1.0)
                {
                    SetLayeredWindowAttributes(hwnd, 0, (byte)Math.Round(255 * done), LwaAlpha);
                    return;
                }

                StopRunning(window);
                HoldFor(window, hwnd).Wanted = false;
                MakeOrdinary(hwnd);
            };
            Running.AddOrUpdate(window, run);
            CompositionTarget.Rendering += run.Step;
        }

        /// <summary>Ends any fade under way on the window, leaving its transparency where it stands.</summary>
        private static void StopRunning(Window window)
        {
            if (Running.TryGetValue(window, out var run))
            {
                if (run.Step != null) CompositionTarget.Rendering -= run.Step;
                Running.Remove(window);
            }
        }

        /// <summary>Full strength, then the layered style taken off, and the window drawn again.</summary>
        private static void MakeOrdinary(IntPtr hwnd)
        {
            SetLayeredWindowAttributes(hwnd, 0, 255, LwaAlpha);
            SetLayered(hwnd, false);
            RedrawWindow(hwnd, IntPtr.Zero, IntPtr.Zero, RdwErase | RdwInvalidate | RdwFrame | RdwAllChildren);
        }

        private static void SetLayered(IntPtr hwnd, bool layered)
        {
            long style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
            long wanted = layered ? style | WsExLayered : style & ~WsExLayered;
            if (wanted != style) SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(wanted));
        }
    }
}

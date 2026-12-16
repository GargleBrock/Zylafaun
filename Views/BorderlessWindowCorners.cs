using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Zylafaun.Views
{
    /// <summary>
    /// Keeps a borderless ordinary window's corners square and its edge free of the line
    /// Windows 11 draws round windows. A see-through ("layered") window never had either; a
    /// window made ordinary instead, so that it is not copied back from the graphics card at
    /// every change (2026-12-08), keeps the look it had. Harmless where Windows does not know
    /// the settings (Windows 10).
    /// </summary>
    internal static class BorderlessWindowCorners
    {
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwcpDoNotRound = 1;
        private const int DwmwaBorderColor = 34;
        private const int DwmwaColorNone = unchecked((int)0xFFFFFFFE);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>Call once the window has its handle (in or after SourceInitialized).</summary>
        public static void KeepSquareWithoutBorder(Window window)
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;
                int doNotRound = DwmwcpDoNotRound, noBorder = DwmwaColorNone;
                _ = DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref doNotRound, sizeof(int));
                _ = DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref noBorder, sizeof(int));
            }
            catch { }
        }
    }
}

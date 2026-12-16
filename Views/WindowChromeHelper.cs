using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Zylafaun.Views
{
    /// <summary>
    /// Helpers for tinting the OS-drawn window caption via DWM attributes.
    /// Requires Windows 11 22H2+ (build 22000+). On older OS the calls are no-ops
    /// (HRESULT non-zero is ignored) and the caption falls back to default theme.
    /// </summary>
    internal static class WindowChromeHelper
    {
        // DWMWINDOWATTRIBUTE values (dwmapi.h)
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;
        private const int DWMWA_BORDER_COLOR = 34;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref uint attrValue, int attrSize);

        /// <summary>
        /// Apply a caption (title bar) color to <paramref name="window"/>.
        /// Safe to call before or after the HWND is created; defers until source is ready.
        /// </summary>
        public static void ApplyCaptionColor(Window window, Color captionColor, Color? textColor = null, Color? borderColor = null)
        {
            ArgumentNullException.ThrowIfNull(window);

            void Apply()
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;

                uint caption = ToColorRef(captionColor);
                _ = DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref caption, sizeof(uint));

                if (textColor is { } tc)
                {
                    uint text = ToColorRef(tc);
                    _ = DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref text, sizeof(uint));
                }

                if (borderColor is { } bc)
                {
                    uint border = ToColorRef(bc);
                    _ = DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(uint));
                }
            }

            if (new WindowInteropHelper(window).Handle != IntPtr.Zero)
            {
                Apply();
            }
            else
            {
                window.SourceInitialized += (_, _) => Apply();
            }
        }

        // DWM expects 0x00BBGGRR (COLORREF), alpha ignored.
        private static uint ToColorRef(Color c)
            => (uint)(c.R | (c.G << 8) | (c.B << 16));
    }
}

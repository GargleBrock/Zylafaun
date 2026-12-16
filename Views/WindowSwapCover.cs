using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views
{
    /// <summary>
    /// A still picture of a part of the screen, held over it while one window is replaced by
    /// another (D415 fifth amendment: the Notation window turned into the docking Notation and
    /// back). The picture is taken before the change and shown in a borderless window above
    /// every other, at exactly the captured screen pixels; the change begins only once Windows
    /// shows the picture (<see cref="WhenShown"/>), and the picture is removed only once the new
    /// window has drawn itself completely (<see cref="RemoveWhenDrawn"/>). So the change is seen
    /// in one step: no moment with no window, no half-built window or half-drawn score, no
    /// Windows opening or closing animation.
    /// </summary>
    internal sealed class WindowSwapCover
    {
        private readonly Window _window;
        private DispatcherTimer? _safety;
        private bool _removed;

        private WindowSwapCover(Window window) => _window = window;

        /// <summary>
        /// Takes the picture of <paramref name="screenPixels"/> (screen pixels) and shows it
        /// there at once, above every other window, without taking the keyboard. Null when the
        /// picture cannot be taken; the change then simply happens uncovered.
        /// </summary>
        public static WindowSwapCover? Show(Int32Rect screenPixels)
        {
            if (screenPixels.Width <= 0 || screenPixels.Height <= 0) return null;
            try
            {
                var picture = CaptureScreen(screenPixels);
                if (picture == null) return null;

                var image = new Image { Source = picture, Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
                var window = new Window
                {
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Topmost = true,
                    Focusable = false,
                    Background = Brushes.Black,
                    Content = image,
                    WindowStartupLocation = WindowStartupLocation.Manual
                };

                // Placed in WPF units first, so the window is created about there; then put
                // on the exact screen pixels, which WPF units at this display scale cannot name.
                var scale = Application.Current?.MainWindow is { } main
                    ? VisualTreeHelper.GetDpi(main)
                    : new DpiScale(1, 1);
                window.Left = screenPixels.X / scale.DpiScaleX;
                window.Top = screenPixels.Y / scale.DpiScaleY;
                window.Width = screenPixels.Width / scale.DpiScaleX;
                window.Height = screenPixels.Height / scale.DpiScaleY;

                var hwnd = new WindowInteropHelper(window).EnsureHandle();
                DisableTransitions(hwnd);
                int doNotRound = DWMWCP_DONOTROUND, noBorder = unchecked((int)DWMWA_COLOR_NONE);
                _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref doNotRound, sizeof(int));
                _ = DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref noBorder, sizeof(int));
                PlaceExactly(hwnd, screenPixels);
                window.Show();
                PlaceExactly(hwnd, screenPixels);
                return new WindowSwapCover(window);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "The still picture for the window change could not be shown: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Runs <paramref name="then"/> once the picture is really on the screen — drawn by
        /// WPF and then shown by Windows — so the window under it can be taken away without a
        /// moment of nothing in its place. Taking the window away in the same moment the
        /// picture was asked for left a blink: the picture was not yet shown. Runs it after a
        /// quarter second whatever happens.
        /// </summary>
        public void WhenShown(Action then)
        {
            bool done = false;
            DispatcherTimer? fallback = null;
            void Go()
            {
                if (done) return;
                done = true;
                fallback?.Stop();
                _ = DwmFlush();   // waits for Windows to show the frame holding the picture
                then();
            }
            _window.ContentRendered += (_, _) => Go();
            fallback = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Normal, (_, _) => Go(), _window.Dispatcher);
        }

        /// <summary>
        /// Removes the picture once the new window has drawn itself completely. After the
        /// dispatcher has gone idle (every pending layout and drawing done),
        /// <paramref name="afterFirstDrawing"/> runs — a correction of the new window's
        /// place, say; then, idle again, the picture waits until <paramref name="isDrawn"/>
        /// says the window's content is complete (the Notation's score drawn, every system in
        /// view), and for Windows to show two more frames, and goes. It goes after two seconds
        /// whatever happens.
        /// </summary>
        public void RemoveWhenDrawn(Action? afterFirstDrawing = null, Func<bool>? isDrawn = null)
        {
            var dispatcher = _window.Dispatcher;
            _safety = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Normal, (_, _) =>
            {
                TraceLogger.LogInspectorEvent("Notation", "The still picture was taken away before the new window had finished drawing (two seconds).");
                Remove();
            }, dispatcher);
            dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                try { afterFirstDrawing?.Invoke(); }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Notation", "Placing the new Notation window failed: " + ex.Message);
                }
                dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
                {
                    DispatcherTimer? poll = null;
                    poll = new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.ContextIdle, (_, _) =>
                    {
                        bool drawn;
                        try { drawn = isDrawn?.Invoke() ?? true; }
                        catch { drawn = true; }
                        if (!drawn) return;
                        poll!.Stop();
                        _ = DwmFlush();
                        _ = DwmFlush();
                        Remove();
                    }, dispatcher);
                }));
            }));
        }

        /// <summary>Removes the picture now.</summary>
        public void Remove()
        {
            if (_removed) return;
            _removed = true;
            _safety?.Stop();
            try { _window.Close(); }
            catch (InvalidOperationException) { }
        }

        /// <summary>
        /// Turns off Windows' opening and closing animation for <paramref name="window"/>,
        /// creating its window handle first if it has none yet (allowed before it is shown).
        /// </summary>
        public static void DisableTransitions(Window window)
        {
            try { DisableTransitions(new WindowInteropHelper(window).EnsureHandle()); }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Could not turn off a window's opening animation: " + ex.Message);
            }
        }

        private static void DisableTransitions(IntPtr hwnd)
        {
            int on = 1;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_TRANSITIONS_FORCEDISABLED, ref on, sizeof(int));
        }

        private static void PlaceExactly(IntPtr hwnd, Int32Rect r)
            => SetWindowPos(hwnd, HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, SWP_NOACTIVATE);

        /// <summary>The screen's pixels in <paramref name="r"/>, as a frozen bitmap.</summary>
        private static BitmapSource? CaptureScreen(Int32Rect r)
        {
            IntPtr screen = GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) return null;
            IntPtr memory = IntPtr.Zero, bitmap = IntPtr.Zero, previous = IntPtr.Zero;
            try
            {
                memory = CreateCompatibleDC(screen);
                bitmap = CreateCompatibleBitmap(screen, r.Width, r.Height);
                if (memory == IntPtr.Zero || bitmap == IntPtr.Zero) return null;
                previous = SelectObject(memory, bitmap);
                if (!BitBlt(memory, 0, 0, r.Width, r.Height, screen, r.X, r.Y, SRCCOPY | CAPTUREBLT)) return null;
                SelectObject(memory, previous);
                previous = IntPtr.Zero;
                var source = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally
            {
                if (previous != IntPtr.Zero) SelectObject(memory, previous);
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                if (memory != IntPtr.Zero) DeleteDC(memory);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }

        // DWMWINDOWATTRIBUTE values and flags (dwmapi.h, winuser.h, wingdi.h).
        private const int DWMWA_TRANSITIONS_FORCEDISABLED = 3;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWCP_DONOTROUND = 1;
        private const uint DWMWA_COLOR_NONE = 0xFFFFFFFE;
        private static readonly IntPtr HWND_TOPMOST = new(-1);
        private const uint SWP_NOACTIVATE = 0x0010;
        private const int SRCCOPY = 0x00CC0020;
        private const int CAPTUREBLT = 0x40000000;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmFlush();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr destination, int x, int y, int width, int height,
            IntPtr source, int sourceX, int sourceY, int operation);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);
    }
}

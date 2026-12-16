using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Zylafaun.Services.Infrastructure;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Shows the processes on <see cref="LongRunningWork"/>'s list (ruling D430): a small box
    /// at the bottom right corner of the main window, one line per process — a moving bar,
    /// the process's name, and how long it has been running.
    /// <para>The box is drawn by a thread of its own. Most of the app's long work runs on the
    /// thread that draws the main window, and while it runs nothing in the main window can
    /// move or repaint; a box drawn by the same thread would stand still too.</para>
    /// <para>A process is shown only once it has run <see cref="ShowAfter"/>, so quick ones
    /// never flash the box. The box never takes the keyboard, and the pointer passes through
    /// it to the main window underneath. It stays above other windows while it shows; it
    /// hides while the main window is minimized, and while another program's window is in
    /// front and covers that corner.</para>
    /// </summary>
    public static class LongRunningWorkIndicator
    {
        /// <summary>How long a process runs before its line appears.</summary>
        public static readonly TimeSpan ShowAfter = TimeSpan.FromSeconds(0.5);

        private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(100);
        private const double MarginFromCornerDip = 12;
        private const double NameMaxWidthDip = 480;
        private const double TrackWidthDip = 48;
        private const double TrackHeightDip = 6;
        private const double MovingSegmentWidthDip = 14;

        private static int _started;
        private static IntPtr _mainWindow;
        private static Dispatcher? _dispatcher;
        private static HouseColors _colors;

        // Touched only on the indicator's own thread.
        private static Window? _box;
        private static StackPanel? _lines;
        private static DispatcherTimer? _timer;
        private static readonly List<Line> _shownLines = new();

        /// <summary>The house colors, read from the app's resources on the main thread: the
        /// indicator's thread may not touch those resources itself.</summary>
        private readonly record struct HouseColors(Color Background, Color Outline, Color Bar, Color Track, Color Text);

        /// <summary>Starts the indicator for <paramref name="mainWindow"/>. Call once, on the
        /// main window's thread, once the main window has its handle.</summary>
        public static void Start(Window mainWindow)
        {
            if (Interlocked.Exchange(ref _started, 1) != 0) return;
            _mainWindow = new WindowInteropHelper(mainWindow).Handle;
            _colors = new HouseColors(
                Background: ResourceColor(mainWindow, "ZyWndBackgroundColor", System.Windows.Media.Colors.DimGray),
                Outline: ResourceColor(mainWindow, "ZyPassiveOutlineColor", System.Windows.Media.Colors.Gray),
                Bar: ResourceColor(mainWindow, "MediumTealColor", System.Windows.Media.Colors.Teal),
                Track: System.Windows.Media.Colors.Black,
                Text: System.Windows.Media.Colors.White);

            using var ready = new ManualResetEventSlim();
            var thread = new Thread(() =>
            {
                _dispatcher = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            })
            {
                Name = "LongRunningWorkIndicator",
                IsBackground = true,
            };
            if (OperatingSystem.IsWindows()) thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            ready.Wait();

            mainWindow.Dispatcher.ShutdownStarted += (_, _) => _dispatcher?.BeginInvokeShutdown(DispatcherPriority.Normal);
            LongRunningWork.Changed += () => _dispatcher?.BeginInvoke(StartTicking);
            _dispatcher!.BeginInvoke(StartTicking);
        }

        private static Color ResourceColor(FrameworkElement source, string key, Color fallback) =>
            source.TryFindResource(key) is Color color ? color : fallback;

        private static void StartTicking()
        {
            if (_timer is null)
            {
                _timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TickInterval };
                _timer.Tick += (_, _) => Tick();
            }
            if (!_timer.IsEnabled) _timer.Start();
            Tick();
        }

        private static void Tick()
        {
            var running = LongRunningWork.Running;
            var due = new List<LongRunningWork.Snapshot>();
            foreach (var process in running)
                if (process.Elapsed >= ShowAfter) due.Add(process);

            if (running.Count == 0) _timer?.Stop();

            // The main window's own visibility is not asked: while its thread is busy for
            // more than a few seconds Windows may hide it behind a stand-in copy of itself,
            // which is exactly when the box is wanted.
            if (due.Count == 0 || IsIconic(_mainWindow) || CornerCoveredByAnotherProgram())
            {
                _box?.Hide();
                return;
            }

            EnsureBox();
            while (_shownLines.Count < due.Count) AddLine();
            while (_shownLines.Count > due.Count) RemoveLastLine();
            for (int i = 0; i < due.Count; i++)
            {
                _shownLines[i].Name.Text = due[i].Name;
                _shownLines[i].Elapsed.Text = FormatElapsed(due[i].Elapsed);
            }

            if (!_box!.IsVisible) _box.Show();
            PlaceAtMainWindowCorner();
        }

        /// <summary>True when the window in front belongs to another program and covers the
        /// main window's bottom right corner, where the box sits. The box is kept above
        /// other windows, so without this it would show on top of that program. The stand-in
        /// Windows draws for a busy window (class "Ghost") counts as this program's own.</summary>
        private static bool CornerCoveredByAnotherProgram()
        {
            var front = GetForegroundWindow();
            if (front == IntPtr.Zero || front == _mainWindow) return false;
            GetWindowThreadProcessId(front, out uint owner);
            if (owner == (uint)Environment.ProcessId) return false;
            var className = new System.Text.StringBuilder(64);
            if (GetClassName(front, className, className.Capacity) > 0 && className.ToString() == "Ghost") return false;
            if (!GetWindowRect(_mainWindow, out var main) || !GetWindowRect(front, out var other)) return false;
            int cornerX = main.Right - 2, cornerY = main.Bottom - 2;
            return cornerX >= other.Left && cornerX < other.Right && cornerY >= other.Top && cornerY < other.Bottom;
        }

        /// <summary>"12 s" under a minute, "3 min 05 s" from a minute on.</summary>
        public static string FormatElapsed(TimeSpan elapsed)
        {
            int seconds = (int)elapsed.TotalSeconds;
            return seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min {seconds % 60:00} s";
        }

        private static void EnsureBox()
        {
            if (_box is not null) return;
            _lines = new StackPanel { Margin = new Thickness(8, 5, 8, 5) };
            _box = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                ShowActivated = false,
                Focusable = false,
                Topmost = true,
                SizeToContent = SizeToContent.WidthAndHeight,
                UseLayoutRounding = true,
                Title = "Processes running",
                Content = new Border
                {
                    Background = Frozen(_colors.Background),
                    BorderBrush = Frozen(_colors.Outline),
                    BorderThickness = new Thickness(1),
                    Child = _lines,
                },
            };
            TextOptions.SetTextFormattingMode(_box, TextFormattingMode.Display);
            _box.SourceInitialized += (_, _) =>
            {
                var hwnd = new WindowInteropHelper(_box).Handle;
                long style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
                style |= WsExNoActivate | WsExToolWindow | WsExTransparent | WsExLayered;
                SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style));
            };
        }

        private sealed record Line(Grid Row, TextBlock Name, TextBlock Elapsed);

        private static void AddLine()
        {
            var segmentShift = new TranslateTransform();
            var track = new Canvas
            {
                Width = TrackWidthDip,
                Height = TrackHeightDip,
                Background = Frozen(_colors.Track),
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };
            track.Children.Add(new Border
            {
                Width = MovingSegmentWidthDip,
                Height = TrackHeightDip,
                Background = Frozen(_colors.Bar),
                RenderTransform = segmentShift,
            });
            segmentShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation
            {
                From = -MovingSegmentWidthDip,
                To = TrackWidthDip,
                Duration = TimeSpan.FromSeconds(1.2),
                RepeatBehavior = RepeatBehavior.Forever,
            });

            var name = Text(TextTrimming.CharacterEllipsis);
            name.MaxWidth = NameMaxWidthDip;
            var elapsed = Text(TextTrimming.None);
            elapsed.Margin = new Thickness(10, 0, 0, 0);
            elapsed.MinWidth = 70;
            elapsed.TextAlignment = TextAlignment.Right;

            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(track, 0);
            Grid.SetColumn(name, 1);
            Grid.SetColumn(elapsed, 2);
            row.Children.Add(track);
            row.Children.Add(name);
            row.Children.Add(elapsed);

            _lines!.Children.Add(row);
            _shownLines.Add(new Line(row, name, elapsed));
        }

        private static void RemoveLastLine()
        {
            var last = _shownLines[^1];
            _shownLines.RemoveAt(_shownLines.Count - 1);
            _lines!.Children.Remove(last.Row);
        }

        private static TextBlock Text(TextTrimming trimming) => new()
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12,
            Foreground = Frozen(_colors.Text),
            TextTrimming = trimming,
            VerticalAlignment = VerticalAlignment.Center,
        };

        private static SolidColorBrush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        /// <summary>Puts the box inside the main window's bottom right corner. Works in screen
        /// pixels throughout, so the two windows' scale factors never need converting.</summary>
        private static void PlaceAtMainWindowCorner()
        {
            var box = new WindowInteropHelper(_box!).Handle;
            if (box == IntPtr.Zero || !GetWindowRect(_mainWindow, out var main) || !GetWindowRect(box, out var self))
                return;
            int margin = (int)Math.Round(MarginFromCornerDip * GetDpiForWindow(box) / 96.0);
            int x = main.Right - (self.Right - self.Left) - margin;
            int y = main.Bottom - (self.Bottom - self.Top) - margin;
            if (x == self.Left && y == self.Top) return;
            SetWindowPos(box, HwndTopmost, x, y, 0, 0, SwpNoSize | SwpNoActivate);
        }

        private const int GwlExStyle = -20;
        private const long WsExTransparent = 0x00000020;
        private const long WsExToolWindow = 0x00000080;
        private const long WsExLayered = 0x00080000;
        private const long WsExNoActivate = 0x08000000;
        private static readonly IntPtr HwndTopmost = new(-1);
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoActivate = 0x0010;

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int capacity);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    }
}

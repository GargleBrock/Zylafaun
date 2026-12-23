using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Input;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Mouse presses given to WPF where Windows gives it its own, so that WPF itself decides which
    /// element gets each one and counts the clicks. The real pointer is neither read nor moved.
    /// (An event raised on an element by a test always arrives there; one of these is lost
    /// wherever the user's own press would be lost.)
    /// </summary>
    internal sealed class SyntheticMouse
    {
        private static readonly Assembly Core = typeof(InputManager).Assembly;
        private static readonly Type Actions = Core.GetType("System.Windows.Input.RawMouseActions", throwOnError: true)!;
        private static readonly Type Report = Core.GetType("System.Windows.Input.RawMouseInputReport", throwOnError: true)!;
        private static readonly Type ReportArgs = Core.GetType("System.Windows.Input.InputReportEventArgs", throwOnError: true)!;
        private static readonly RoutedEvent PreviewReport = (RoutedEvent)typeof(InputManager)
            .GetField("PreviewInputReportEvent", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(null)!;

        private readonly PresentationSource _source;
        private int _time = Environment.TickCount;
        private Point _place;

        public SyntheticMouse(FrameworkElement inWindow) => _source = PresentationSource.FromVisual(inWindow)!;

        /// <summary>Where to put a window (up to 1100 by 650) that is to get these presses: off
        /// the screen, and at a place no other test's window stands at. WPF asks Windows which
        /// window lies under a press, so a press is lost where a window of another test process
        /// covers this one; most window tests put theirs at -4000, -4000, and the whole suite
        /// runs in several processes at once (found 2026-12-23).</summary>
        public static Point PlaceOfAWindowOfItsOwn
        {
            get
            {
                double scale = GetDpiForSystem() / 96.0;
                var places = Enumerable.Range(Environment.ProcessId / 4, 24).Select(i => i % 24)
                    .Select(slot => new Point(-5200 - 1200 * (slot % 4), -5000 - 750 * (slot / 4))).ToList();
                return places.FirstOrDefault(p => new[] { new Point(5, 5), new Point(550, 325), new Point(1095, 645) }
                    .All(inIt => WindowFromPoint(new NativePoint((int)((p.X + inIt.X) * scale), (int)((p.Y + inIt.Y) * scale))) == IntPtr.Zero),
                    places[0]);
            }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private readonly record struct NativePoint(int X, int Y);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(NativePoint place);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        /// <summary>Moves to a place in <paramref name="element"/>.</summary>
        public void MoveTo(FrameworkElement element, Point place)
        {
            var inRoot = element.TranslatePoint(place, (UIElement)_source.RootVisual);
            _place = _source.CompositionTarget!.TransformToDevice.Transform(inRoot);
            Send("Activate, AbsoluteMove", 0);
        }

        /// <summary>One click of the left button, <paramref name="afterMilliseconds"/> after the last event.</summary>
        public void Click(int afterMilliseconds)
        {
            Send("Button1Press", afterMilliseconds);
            Send("Button1Release", 80);
        }

        private void Send(string actions, int afterMilliseconds)
        {
            _time += afterMilliseconds;
            var report = Activator.CreateInstance(Report, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null,
                new object[] { InputMode.Foreground, _time, _source, Enum.Parse(Actions, actions), (int)_place.X, (int)_place.Y, 0, IntPtr.Zero }, null)!;
            var args = (InputEventArgs)Activator.CreateInstance(ReportArgs, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null,
                new object[] { Mouse.PrimaryDevice, report }, null)!;
            args.RoutedEvent = PreviewReport;
            InputManager.Current.ProcessInput(args);
        }
    }
}

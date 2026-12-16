using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D579 first amendment (his words 2026-12-13: "If I give a window that is not part of the
    /// Zylaphon running instance, the focus then move the mouse cursor back over the Zylaphon
    /// notation or piano lane/roll lanes. The cursor switches back to the crosshair, but hitting
    /// Control no longer marks it as armed, so focus would have to be shifted back based on where
    /// the mouse cursor is."): the pointer brought back over the lanes or the score gives the
    /// window under it the keyboard, as a click there would, so that Ctrl, Space and the other
    /// keys are heard again.
    ///
    /// <para>Two things keep it from taking the keyboard out of his typing in another program.
    /// The pointer must have been moved from where it stood when this program lost the keyboard:
    /// the roll scrolling under a pointer that stands still is no move. And it must come to rest:
    /// a pointer crossing the lanes on its way elsewhere takes nothing.</para>
    ///
    /// <para>D579 second amendment (his words the same day: "I type in another program, move the
    /// cursor over the piano roll or the notation window, and then move the cursor back into the
    /// window where I was, and typing doesn't go anywhere."): the window the keyboard was taken
    /// from is remembered, and has it again as soon as the pointer is over it.</para>
    /// </summary>
    internal static class PointerTakesKeyboard
    {
        /// <summary>How often the pointer's place is looked at while it is over the music and another program has the keyboard.</summary>
        internal const int LookEveryMs = 100;

        /// <summary>The pointer has come to rest when it moved no further than this between two looks (screen pixels; a hand is never quite still).</summary>
        internal const double RestsWithin = 24;

        /// <summary>The pointer has been moved when it is further than this from where this program lost the keyboard (screen pixels).</summary>
        internal const double MovedBeyond = 24;

        private static DispatcherTimer? _look;
        private static IPlaysUnderPointer? _over;
        private static Point _lostAt;
        private static Point _lastAt;

        // While both are set: the other program's window the keyboard was taken from, and the
        // window of this program that has it since.
        private static DispatcherTimer? _lookForReturn;
        private static IntPtr _takenFrom;
        private static IntPtr _takenFor;

        /// <summary>
        /// Wires it for the whole program. Called from App.OnStartup, and never in a test copy
        /// (D417); a second call does nothing.
        /// </summary>
        internal static void Register(Application app)
        {
            if (_look != null) return;
            _look = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(LookEveryMs) };
            _look.Tick += (_, _) => Look();
            _lookForReturn = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(LookEveryMs) };
            _lookForReturn.Tick += (_, _) => LookForReturn();
            _lostAt = PointerOnScreen();
            app.Deactivated += (_, _) => _lostAt = PointerOnScreen();
            var moved = new MouseEventHandler(OnPointerMoved);
            EventManager.RegisterClassHandler(typeof(PianoRollView), UIElement.PreviewMouseMoveEvent, moved, handledEventsToo: true);
            EventManager.RegisterClassHandler(typeof(NotationView), UIElement.PreviewMouseMoveEvent, moved, handledEventsToo: true);
        }

        private static void OnPointerMoved(object sender, MouseEventArgs e)
        {
            if (_look!.IsEnabled || ProgramHasKeyboard()) return;
            if (PointerPlaceKeys.PlayerAt(Mouse.DirectlyOver as DependencyObject) is not { } player) return;
            var at = PointerOnScreen();
            if (!HasMoved(_lostAt, at)) return;
            _over = player;
            _lastAt = at;
            _look.Start();
        }

        private static void Look()
        {
            var over = PointerPlaceKeys.PlayerAt(Mouse.DirectlyOver as DependencyObject);
            if (over == null || !ReferenceEquals(over, _over) || ProgramHasKeyboard() || ComponentDispatcher.IsThreadModal)
            {
                _look!.Stop();
                return;
            }
            var at = PointerOnScreen();
            bool rests = HasComeToRest(_lastAt, at, AnyMouseButtonDown());
            _lastAt = at;
            if (!rests) return;
            _look!.Stop();
            if (!TakeFor((DependencyObject)over))
            {
                // Asked again only after another move.
                _lostAt = at;
                TraceLogger.LogInspectorEvent("Pointer", "Windows did not give this window the keyboard; a click in it does.");
                return;
            }
            // Ctrl may be held already: its press went to the other program.
            _look.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(PointerPlaceKeys.RefreshUnderPointer));
        }

        /// <summary>True when the pointer is away from the place where this program lost the keyboard.</summary>
        internal static bool HasMoved(Point lostAt, Point now) => (now - lostAt).Length > MovedBeyond;

        /// <summary>True when the pointer stands, or nearly, and nothing is being dragged.</summary>
        internal static bool HasComeToRest(Point before, Point now, bool buttonDown)
            => !buttonDown && (now - before).Length <= RestsWithin;

        private static bool TakeFor(DependencyObject view)
        {
            if (PresentationSource.FromDependencyObject(view) is not HwndSource { IsDisposed: false } source) return false;
            var window = GetAncestor(source.Handle, RootWindow);
            if (window == IntPtr.Zero || !IsWindowEnabled(window)) return false;
            var before = GetForegroundWindow();
            if (!GiveKeyboardTo(window)) return false;
            RememberForReturn(before, window);
            return true;
        }

        private static bool GiveKeyboardTo(IntPtr window)
        {
            // Windows lets a program move the keyboard only when the last input came from it or to
            // it; a mouse input that moves nothing and presses nothing makes it so.
            SendInput(1, new INPUT[1], Marshal.SizeOf<INPUT>());
            SetForegroundWindow(window);
            return GetForegroundWindow() == window;
        }

        /// <summary>What to do about the window the keyboard was taken from.</summary>
        internal enum ReturnStep { Wait, GiveBack, Forget }

        /// <summary>
        /// The keyboard goes back once the pointer is over the window it was taken from, with no
        /// rest asked: he may be typing already. It is no longer to be given back when any other
        /// window has it: he chose that window himself, or the program opened a dialog.
        /// </summary>
        internal static ReturnStep NextReturnStep(IntPtr takenFrom, IntPtr takenFor, IntPtr hasKeyboard, IntPtr underPointer, bool buttonDown)
        {
            // Between two windows Windows names none; and a press may be a drag, or a click that has not arrived yet.
            if (buttonDown || hasKeyboard == IntPtr.Zero) return ReturnStep.Wait;
            if (hasKeyboard != takenFor) return ReturnStep.Forget;
            return underPointer == takenFrom ? ReturnStep.GiveBack : ReturnStep.Wait;
        }

        private static void RememberForReturn(IntPtr from, IntPtr takenFor)
        {
            ForgetReturn();
            if (from == IntPtr.Zero) return;
            _takenFrom = from;
            _takenFor = takenFor;
            InputManager.Current.PreNotifyInput += OnInput;
            _lookForReturn!.Start();
        }

        private static void ForgetReturn()
        {
            _lookForReturn!.Stop();
            InputManager.Current.PreNotifyInput -= OnInput;
            _takenFrom = _takenFor = IntPtr.Zero;
        }

        private static void LookForReturn()
        {
            switch (NextReturnStep(_takenFrom, _takenFor, GetForegroundWindow(), WindowUnderPointer(), AnyMouseButtonDown()))
            {
                case ReturnStep.Forget:
                    ForgetReturn();
                    break;
                case ReturnStep.GiveBack:
                    var to = _takenFrom;
                    ForgetReturn();
                    if (!GiveKeyboardTo(to))
                        TraceLogger.LogInspectorEvent("Pointer", "Windows did not give the other program's window the keyboard back; a click in it does.");
                    break;
            }
        }

        /// <summary>
        /// A click on the music (a note written, a note selected) leaves the keyboard to be given
        /// back. A click anywhere else in a window of this program keeps it here, as any click does.
        /// </summary>
        private static void OnInput(object sender, NotifyInputEventArgs e)
        {
            if (e.StagingItem.Input is not MouseButtonEventArgs press || press.RoutedEvent != Mouse.PreviewMouseDownEvent) return;
            if (Mouse.DirectlyOver is not DependencyObject over) return;
            if (PresentationSource.FromDependencyObject(over) is not HwndSource { IsDisposed: false } source) return;
            var window = GetAncestor(source.Handle, RootWindow);
            // An open menu or drop list is a window that never has the keyboard: the click that opened it has counted.
            if (window != GetForegroundWindow()) return;
            if (PointerPlaceKeys.PlayerAt(over) != null) _takenFor = window;
            else ForgetReturn();
        }

        private static bool ProgramHasKeyboard()
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out uint process);
            return process == (uint)Environment.ProcessId;
        }

        private static Point PointerOnScreen() => GetCursorPos(out var at) ? new Point(at.X, at.Y) : default;

        private static IntPtr WindowUnderPointer() => GetCursorPos(out var at) ? GetAncestor(WindowFromPoint(at), RootWindow) : IntPtr.Zero;

        // Asked of Windows, not of WPF: the drag may be another program's.
        private static bool AnyMouseButtonDown() => GetAsyncKeyState(0x01) < 0 || GetAsyncKeyState(0x02) < 0 || GetAsyncKeyState(0x04) < 0;

        private const uint RootWindow = 2;   // GA_ROOT

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        // A mouse INPUT (type 0): the one kind used here, and the largest, so it has the size Windows asks for.
        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT { public uint Type; public MOUSEINPUT Mouse; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT { public int X; public int Y; public uint Data; public uint Flags; public uint Time; public IntPtr Extra; }

        [DllImport("user32.dll")] private static extern uint SendInput(uint count, INPUT[] inputs, int size);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint which);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT at);
        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT at);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    }
}

using System;
using System.Runtime.InteropServices;

namespace Zylafaun.Diagnostics
{
    /// <summary>
    /// Keeps a TEST COPY from taking the keyboard (D417): whenever one of this program's
    /// windows becomes the window that receives the keyboard, the keyboard is handed straight
    /// back to the window that had it before — the program he is typing in. A test copy opens
    /// its main window unactivated and never brings itself to the front, but other steps (a
    /// document made active when a piece is loaded, a window shown) can still ask Windows for
    /// the keyboard; this answers all of them at one place. Started only for a test copy.
    /// </summary>
    internal static class TestCopyKeyboardGuard
    {
        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;

        private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        // Held for the life of the program: the hook calls it.
        private static WinEventProc? _onForeground;
        private static IntPtr _hook;
        private static IntPtr _lastOtherWindow;
        private static uint _ownProcess;

        /// <summary>Starts the guard; call once, on the UI thread, which pumps the hook's messages.</summary>
        public static void Start()
        {
            if (_hook != IntPtr.Zero) return;
            _ownProcess = (uint)Environment.ProcessId;
            var now = GetForegroundWindow();
            if (now != IntPtr.Zero && !IsOwn(now)) _lastOtherWindow = now;
            _onForeground = OnForeground;
            _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero,
                _onForeground, 0, 0, WINEVENT_OUTOFCONTEXT);
            StartupLogger.Log(_hook != IntPtr.Zero
                ? "TestCopyKeyboardGuard: started"
                : "TestCopyKeyboardGuard: could not start");
        }

        private static void OnForeground(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (hwnd == IntPtr.Zero) return;
            if (!IsOwn(hwnd))
            {
                _lastOtherWindow = hwnd;
                return;
            }
            if (_lastOtherWindow != IntPtr.Zero && IsWindow(_lastOtherWindow))
                StartupLogger.Log(SetForegroundWindow(_lastOtherWindow)
                    ? "TestCopyKeyboardGuard: handed the keyboard back"
                    : "TestCopyKeyboardGuard: could not hand the keyboard back");
        }

        private static bool IsOwn(IntPtr hwnd)
        {
            GetWindowThreadProcessId(hwnd, out uint process);
            return process == _ownProcess;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module,
            WinEventProc callback, uint process, uint thread, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
    }
}

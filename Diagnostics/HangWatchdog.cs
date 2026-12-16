using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;

namespace Zylafaun.Diagnostics
{
    /// <summary>
    /// TEMPORARY diagnostic (like the ISS-066 ArrowDiag instrumentation): a UI-thread
    /// hang catcher. A background thread pings the UI dispatcher once a second; if the
    /// UI thread stops answering for <see cref="ThresholdMs"/>, the app is frozen, so
    /// the watchdog writes a full-memory process dump next to the exe and logs it to
    /// startup-log.txt. The dump captures every thread's stack — including the wedged
    /// UI thread — so we can see WHERE it is stuck (analyze with `dotnet-dump analyze`
    /// or Visual Studio). Without this, a hang is invisible: the in-app Inspector log
    /// lives only in memory and dies with the process, and a frozen UI thread cannot
    /// write anything more itself.
    ///
    /// Cost when healthy: one Background-priority no-op posted to the dispatcher per
    /// second. Fail-safe: every path swallows its own exceptions; the thread is a
    /// background thread and never blocks shutdown. Remove once the hang is diagnosed.
    /// </summary>
    public static class HangWatchdog
    {
        /// <summary>How long the UI thread may be unresponsive before it counts as a hang.</summary>
        private const long ThresholdMs = 5000;

        /// <summary>How often the background thread pings the UI thread.</summary>
        private const int CheckIntervalMs = 1000;

        /// <summary>Cap on dumps per session, so a long hang can't fill the disk.</summary>
        private const int MaxDumpsPerSession = 3;

        private static int _started;
        private static int _dumpsWritten;

        /// <summary>Start the watchdog against the UI dispatcher. Idempotent.</summary>
        public static void Start(Dispatcher uiDispatcher)
        {
            if (uiDispatcher is null) return;
            if (Interlocked.Exchange(ref _started, 1) != 0) return;

            var thread = new Thread(() => Loop(uiDispatcher))
            {
                Name = "HangWatchdog",
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal,
            };
            thread.Start();
            StartupLogger.Log($"HangWatchdog started (threshold {ThresholdMs}ms).");
        }

        private static void Loop(Dispatcher uiDispatcher)
        {
            long lastPong = Environment.TickCount64;
            bool pingOutstanding = false;
            bool inHang = false;

            while (!uiDispatcher.HasShutdownStarted)
            {
                try
                {
                    // Post a single outstanding ping. While the UI thread is wedged it
                    // never runs, so lastPong freezes and the measured lag grows. Keeping
                    // only one in flight bounds the queue during a long hang.
                    if (!pingOutstanding)
                    {
                        pingOutstanding = true;
                        uiDispatcher.InvokeAsync(() =>
                        {
                            Volatile.Write(ref lastPong, Environment.TickCount64);
                            pingOutstanding = false;
                        }, DispatcherPriority.Background);
                    }

                    Thread.Sleep(CheckIntervalMs);

                    long lag = Environment.TickCount64 - Volatile.Read(ref lastPong);
                    if (lag >= ThresholdMs)
                    {
                        if (!inHang)
                        {
                            inHang = true;
                            OnHangDetected(lag);
                        }
                    }
                    else if (inHang)
                    {
                        inHang = false;
                        StartupLogger.Log($"HangWatchdog: UI responsive again (was hung ~{lag}ms behind at last check).");
                    }
                }
                catch (Exception ex)
                {
                    // Never let the watchdog itself throw out of its loop.
                    StartupLogger.Log("HangWatchdog loop error: " + ex.Message);
                    Thread.Sleep(CheckIntervalMs);
                }
            }
        }

        private static void OnHangDetected(long lagMs)
        {
            StartupLogger.Log($"HangWatchdog: UI THREAD UNRESPONSIVE for ~{lagMs}ms — capturing hang dump.");

            if (_dumpsWritten >= MaxDumpsPerSession)
            {
                StartupLogger.Log($"HangWatchdog: dump cap ({MaxDumpsPerSession}) reached this session — not writing another.");
                return;
            }

            try
            {
                string path = Path.Combine(
                    AppContext.BaseDirectory,
                    $"hang-{DateTime.Now:yyyyMMdd-HHmmss}.dmp");

                using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                using (var process = Process.GetCurrentProcess())
                {
                    bool ok = MiniDumpWriteDump(
                        process.Handle,
                        (uint)process.Id,
                        fs.SafeFileHandle,
                        DumpType,
                        IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

                    if (!ok)
                    {
                        int err = Marshal.GetLastWin32Error();
                        StartupLogger.Log($"HangWatchdog: MiniDumpWriteDump failed (Win32 error {err}).");
                        return;
                    }
                }

                _dumpsWritten++;
                long sizeMb = new FileInfo(path).Length / (1024 * 1024);
                StartupLogger.Log($"HangWatchdog: hang dump written ({sizeMb} MB) → {path}");
            }
            catch (Exception ex)
            {
                StartupLogger.Log("HangWatchdog: writing dump failed: " + ex);
            }
        }

        // MINIDUMP_TYPE flags: full memory + handle data + thread info give
        // dotnet-dump / WinDbg enough to reconstruct every thread's MANAGED stack.
        private const int DumpType =
            0x00000002 /* WithFullMemory */
          | 0x00000004 /* WithHandleData */
          | 0x00001000 /* WithThreadInfo */;

        [DllImport("dbghelp.dll", SetLastError = true)]
        private static extern bool MiniDumpWriteDump(
            IntPtr hProcess,
            uint processId,
            SafeFileHandle hFile,
            int dumpType,
            IntPtr exceptionParam,
            IntPtr userStreamParam,
            IntPtr callbackParam);
    }
}

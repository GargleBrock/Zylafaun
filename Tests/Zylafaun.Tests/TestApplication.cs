using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The one Application of the test run, made when the test assembly loads, on a thread
    /// that keeps its dispatcher running to the end of the run. The window tests' own
    /// EnsureApplicationResources then find it and skip their setup.
    /// Found at the 2026-11-02 full merge: the window tests made the Application on their
    /// own short-lived threads, and AvalonDock's DockingManager, on loading, waits on
    /// Application.Current's dispatcher (FocusElementManager.SetupFocusManagement); with
    /// that thread already gone, DocumentTabEnabledTests hung the full suite.
    /// </summary>
    internal static class TestApplication
    {
#pragma warning disable CA2255 // the test assembly is not a library
        [ModuleInitializer]
#pragma warning restore CA2255
        internal static void Start()
        {
            // Every test run gives way to the user's mouse and programs, whichever tab or
            // script starts it (his rule of 2026-12-28, ISS-277): the run lowers itself.
            using (var self = System.Diagnostics.Process.GetCurrentProcess())
            {
                if (self.PriorityClass == System.Diagnostics.ProcessPriorityClass.Normal)
                    self.PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal;
            }
            // And it keeps off the cores set aside in the Inspector, and waits while too many
            // test processes run (D607).
            TestRunLimit.Take();

            // The idioms a test installs are recorded in a folder of the test run's
            // own, never in the user's System Assets (D576). Set before anything
            // can have used the store.
            Zylafaun.Services.IdiomAssetRegistry.StorageFolderOverride ??= System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "ZylafaunTests", "Idioms-" + Environment.ProcessId);

            // Playback, exporting and single notes read how the instrument on each MIDI number
            // takes its aftertouch; a test run reads none of the user's (D281 fifteenth amendment).
            Zylafaun.Services.Midi.MidiInstrumentSettings.PathOverride ??= System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "ZylafaunTests", "Instruments-" + Environment.ProcessId, "midi-instrument-settings.json");

            if (Application.Current != null) return;
            using var made = new ManualResetEventSlim();
            Exception? error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    // MenuStyles is here too (2026-12-05): window tests that added it from
                    // their own threads left its objects owned by that thread, and a help
                    // window drawn on another test's thread then failed ("Cannot use a
                    // DependencyObject that belongs to a different thread"), depending on
                    // which test ran first.
                    foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox", "MenuStyles" })
                    {
                        app.Resources.MergedDictionaries.Add(new ResourceDictionary
                        {
                            Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                        });
                    }
                }
                catch (Exception ex) { error = ex; }
                made.Set();
                if (error == null) Dispatcher.Run();
            })
            { IsBackground = true, Name = "Test Application" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            made.Wait();
            if (error != null) throw new InvalidOperationException("The test run's Application could not be made.", error);
        }

        /// <summary>
        /// Runs a window test's body on the test run's one Application thread and
        /// throws what it threw. Every test that opens a Counterpoint Agent Studio
        /// runs through here: found 2026-11-24, two Studio windows opened on two
        /// different threads in one test run do not go together (the second fails
        /// at its Show with "the calling thread cannot access this object because a
        /// different thread owns it"; which shared object it is was not traced), and
        /// on one thread they do, as two windows of the running program do.
        /// </summary>
        internal static void RunOnApplicationThread(Action body)
        {
            Start();
            Exception? error = null;
            Application.Current.Dispatcher.Invoke(() =>
            {
                try { body(); }
                catch (Exception ex) { error = ex; }
            });
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

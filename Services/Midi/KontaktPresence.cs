using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Threading;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Midi
{
    /// <summary>
    /// Whether the Kontakt sampler is open and can be played from here (ruling D281
    /// eleventh amendment): its program is running, and it is listening at the far
    /// end of the MIDI cable that one of the MIDI out ports is open on. While that is
    /// so, a composition plays through MIDI Out and not through the soundfont engine
    /// (<see cref="Playback.PlaybackOutputs"/>).
    ///
    /// <para>Running alone is not enough: a Kontakt that does not take its MIDI from
    /// the cable would receive nothing, and with the soundfont engine off the piece
    /// would be silent. Which program listens to which MIDI endpoint is known to the
    /// Windows MIDI service, and is read from the report of its own console tool.
    /// Where that tool is not installed, Kontakt is never taken to be ready. Whether
    /// an instrument is loaded in Kontakt cannot be seen from outside it.</para>
    /// </summary>
    public static class KontaktPresence
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(3);

        // While Kontakt is ready, every check looks whether its program still runs,
        // and every fifth one reads the report again, which starts a process.
        private const int ChecksPerReportWhileReady = 5;
        private const int ReportTimeoutMs = 5000;

        // The device interface class of a MIDI input, in the endpoint paths.
        private const string MidiInputInterfaceClass = "{504be32c-ccf6-4d2c-b73f-6f8b3747e22b}";

        private static readonly Regex KontaktProcessName =
            new(@"^Kontakt( \d+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex ReportProcessLine =
            new(@"^\S.*\[(?<id>\d+)\]\s*$", RegexOptions.CultureInvariant);
        private static readonly Regex ReportEndpointPath =
            new(@"\\\\\?\\\S+", RegexOptions.CultureInvariant);

        private static DispatcherTimer? _timer;
        private static bool _checking;
        private static int _checksSinceReport;
        private static string? _lastObstacle;

        /// <summary>True while Kontakt is open and listening to a MIDI out port. Read and written on the UI thread.</summary>
        public static bool IsReady { get; private set; }

        /// <summary>Raised on the UI thread after <see cref="IsReady"/> changed.</summary>
        public static event EventHandler? ReadyChanged;

        /// <summary>Begins looking for Kontakt, now and every few seconds. Called on the UI thread; a second call does nothing.</summary>
        public static void Start()
        {
            if (_timer != null) return;
            _timer = new DispatcherTimer { Interval = CheckInterval };
            _timer.Tick += (_, __) => CheckAsync();
            _timer.Start();
            CheckAsync();
        }

        private static async void CheckAsync()
        {
            if (_checking) return;
            _checking = true;
            try
            {
                bool wasReady = IsReady;
                bool readReport = !wasReady || ++_checksSinceReport >= ChecksPerReportWhileReady;
                if (readReport) _checksSinceReport = 0;

                var (ready, obstacle) = await Task.Run(() => Look(wasReady, readReport));
                if (obstacle != null && obstacle != _lastObstacle)
                    TraceLogger.LogInspectorEvent("Kontakt", obstacle);
                _lastObstacle = obstacle;
                SetReady(ready);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Kontakt", $"check failed: {ex.Message}");
            }
            finally { _checking = false; }
        }

        /// <summary>Records whether Kontakt is ready, and tells whoever listens when that changed.</summary>
        internal static void SetReady(bool ready)
        {
            if (ready == IsReady) return;
            IsReady = ready;
            if (!ready) Playback.PlaybackOutputs.ForgetChoicesMadeByHand();
            TraceLogger.LogInspectorEvent("Kontakt", ready
                ? "open and listening to a MIDI out port: MIDI Out is on and Soundfont is off"
                : "closed, or no longer listening: each composition's own playback outputs are back");
            ReadyChanged?.Invoke(null, EventArgs.Empty);
        }

        // One look, off the UI thread. The second value says, for the Inspector log, why
        // a Kontakt that is running is not ready; null when it is ready or not running.
        private static (bool Ready, string? Obstacle) Look(bool wasReady, bool readReport)
        {
            var kontaktIds = RunningKontaktIds(mustRespond: !wasReady);
            if (kontaktIds.Count == 0) return (false, null);
            if (!readReport) return (wasReady, null);

            var outputPaths = MidiOutputService.Instance.OpenDevicePaths();
            if (outputPaths.Count == 0)
                return (false, "Kontakt is open, but no MIDI out port has an open device");

            string? report = ReadSessionReport();
            // A report that could not be read says nothing: what was known stands.
            if (report == null)
                return (wasReady, "Kontakt is open, but Windows' report of MIDI connections could not be read");

            return IsListening(report, kontaktIds, outputPaths)
                ? (true, null)
                : (false, "Kontakt is open, but it is not listening to the device of any MIDI out port");
        }

        // A Kontakt still starting has no window, or one that does not answer. That is
        // asked only until it is ready: one busy loading a patch later is still open.
        private static HashSet<int> RunningKontaktIds(bool mustRespond)
        {
            var ids = new HashSet<int>();
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        if (!KontaktProcessName.IsMatch(process.ProcessName)) continue;
                        if (mustRespond && (process.MainWindowHandle == IntPtr.Zero || !process.Responding)) continue;
                        ids.Add(process.Id);
                    }
                    catch { }   // the process ended while it was being looked at
                }
            }
            return ids;
        }

        private static string? ReadSessionReport()
        {
            string tool = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Windows MIDI Services", "Tools", "midi.exe");
            if (!File.Exists(tool)) return null;
            try
            {
                using var process = Process.Start(new ProcessStartInfo(tool, "enumerate active-sessions --verbose")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8,
                });
                if (process == null) return null;
                var output = process.StandardOutput.ReadToEndAsync();
                if (!process.WaitForExit(ReportTimeoutMs))
                {
                    try { process.Kill(); } catch { }
                    return null;
                }
                return process.ExitCode == 0 ? output.GetAwaiter().GetResult() : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// Reads the MIDI service's report of active sessions: true when one of the
        /// processes <paramref name="processIds"/> is connected to the far end of a
        /// device in <paramref name="outputPaths"/>. The report names each process on
        /// a line of its own ending with its id in brackets, and lists the endpoints
        /// it is connected to on the indented lines below.
        /// </summary>
        internal static bool IsListening(
            string report, IReadOnlySet<int> processIds, IReadOnlyCollection<string> outputPaths)
        {
            bool inWantedProcess = false;
            foreach (var line in report.Split('\n'))
            {
                var processLine = ReportProcessLine.Match(line);
                if (processLine.Success)
                {
                    inWantedProcess = int.TryParse(processLine.Groups["id"].Value, out int id)
                                      && processIds.Contains(id);
                    continue;
                }
                if (!inWantedProcess) continue;
                var endpoint = ReportEndpointPath.Match(line);
                if (!endpoint.Success) continue;
                foreach (var outputPath in outputPaths)
                    if (IsFarEnd(outputPath, endpoint.Value)) return true;
            }
            return false;
        }

        /// <summary>
        /// True when <paramref name="endpointPath"/> is the MIDI input that receives
        /// what is sent to the MIDI output <paramref name="outputPath"/>. Both paths
        /// are parts joined by "#"; the third part names the cable, and the input's
        /// adds two numbers to it ("_0_0").
        /// </summary>
        internal static bool IsFarEnd(string outputPath, string endpointPath)
        {
            var output = outputPath.Split('#');
            var endpoint = endpointPath.Split('#');
            if (output.Length < 4 || endpoint.Length < 4) return false;
            return string.Equals(endpoint[3], MidiInputInterfaceClass, StringComparison.OrdinalIgnoreCase)
                   && Regex.IsMatch(endpoint[2], "^" + Regex.Escape(output[2]) + @"_\d+_\d+$",
                       RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }
}

using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Stands between the sound chain and the output device, and puts the thread that asks
    /// for sound in Windows' "Pro Audio" class the first time that thread asks (D253 first
    /// amendment). The output library gives its thread a priority only one step above
    /// ordinary work, so a build running in another program could delay a block of sound
    /// long enough to leave a gap (measured 2026-12-12: 44 ms for a block that takes 3).
    ///
    /// <para>The sound passes through unchanged. The registration belongs to the thread and
    /// ends with it. A refusal by Windows leaves the thread as it was; the outcome is
    /// written to the Inspector log, once for each output opened.</para>
    /// </summary>
    internal sealed class ProAudioThreadWaveProvider : IWaveProvider
    {
        private readonly IWaveProvider _source;
        private readonly Func<bool> _register;
        private readonly Action<bool> _report;
        private int _registeredThreadId;   // touched only by the thread asking for sound

        public ProAudioThreadWaveProvider(IWaveProvider source)
            : this(source, RegisterCurrentThread, ReportToInspector)
        {
        }

        /// <summary>For the tests: the registration and the report are passed in.</summary>
        internal ProAudioThreadWaveProvider(IWaveProvider source, Func<bool> register, Action<bool> report)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _register = register ?? throw new ArgumentNullException(nameof(register));
            _report = report ?? throw new ArgumentNullException(nameof(report));
        }

        public WaveFormat WaveFormat => _source.WaveFormat;

        public int Read(Span<byte> buffer)
        {
            int threadId = Environment.CurrentManagedThreadId;
            if (threadId != _registeredThreadId)
            {
                _registeredThreadId = threadId;
                // Never the window's own thread, should the library ever fill its first
                // blocks from the caller of Play.
                if (System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread) == null)
                    _report(_register());
            }
            return _source.Read(buffer);
        }

        /// <summary>Asks Windows to schedule the calling thread as "Pro Audio" work.</summary>
        internal static bool RegisterCurrentThread()
        {
            try
            {
                uint taskIndex = 0;
                return AvSetMmThreadCharacteristics("Pro Audio", ref taskIndex) != IntPtr.Zero;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                return false;
            }
        }

        // On a worker thread: the log waits for the window, and the sound must not.
        private static void ReportToInspector(bool registered) => Task.Run(() =>
            TraceLogger.LogInspectorEvent("Playback", registered
                ? "Sound thread runs as Windows \"Pro Audio\" work."
                : "Windows refused the sound thread the \"Pro Audio\" class; it runs at its ordinary priority."));

        [DllImport("avrt.dll", EntryPoint = "AvSetMmThreadCharacteristicsW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr AvSetMmThreadCharacteristics(string taskName, ref uint taskIndex);
    }
}

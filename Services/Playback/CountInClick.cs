using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// The click that sounds while a take waits for its first note (ruling D336): a
    /// steady plain click, one every beat, from the press of Start. It runs on its own
    /// thread and its own clock, because nothing else is running yet — the playback
    /// clock starts with the first note.
    ///
    /// <para>The click instants are fixed when it starts: click <c>k</c> is asked for at
    /// <see cref="FirstClickTimestamp"/> plus <c>k</c> beats. That is what lets the take
    /// carry on from it without a break — the take's clock is started so that its own
    /// clicks fall on the same instants (see <see cref="NearestInstant"/>).</para>
    /// </summary>
    internal sealed class CountInClick
    {
        private readonly Action<bool> _sink;
        private Thread? _thread;
        private volatile bool _stopRequested;
        private long _lastClickTimestamp = long.MaxValue;

        public CountInClick(double beatMs, Action<bool> sink)
        {
            BeatMs = Math.Max(1.0, beatMs);
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        }

        /// <summary>The time between clicks, in milliseconds.</summary>
        public double BeatMs { get; }

        /// <summary>The Stopwatch timestamp the first click was asked for at. Zero before <see cref="Start"/>.</summary>
        public long FirstClickTimestamp { get; private set; }

        /// <summary>Starts clicking; the first click is asked for at once.</summary>
        public void Start()
        {
            if (_thread != null) return;
            FirstClickTimestamp = Stopwatch.GetTimestamp();
            _thread = new Thread(Run) { IsBackground = true, Name = "CountInClick", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        /// <summary>
        /// Lets the clicks due at or before <paramref name="timestamp"/> sound and none
        /// after it: from there the take's own click carries on.
        /// </summary>
        public void EndAfter(long timestamp) => Interlocked.Exchange(ref _lastClickTimestamp, timestamp);

        /// <summary>Stops clicking at once.</summary>
        public void Stop() => _stopRequested = true;

        /// <summary>
        /// Of the instants one beat apart that begin <paramref name="offsetMs"/> after
        /// the first click, the one nearest <paramref name="timestamp"/>; never one
        /// before the first. All three times are Stopwatch timestamps.
        /// </summary>
        public static long NearestInstant(long firstClickTimestamp, double beatMs, double offsetMs, long timestamp)
        {
            double ticksPerMs = Stopwatch.Frequency / 1000.0;
            double first = firstClickTimestamp + offsetMs * ticksPerMs;
            double beat = Math.Max(1.0, beatMs) * ticksPerMs;
            double k = Math.Max(0, Math.Round((timestamp - first) / beat));
            return (long)Math.Round(first + k * beat);
        }

        private void Run()
        {
            bool periodSet = false;
            try { periodSet = TimeBeginPeriod(1) == 0; } catch { }
            try
            {
                double beatTicks = BeatMs * Stopwatch.Frequency / 1000.0;
                long next = 0;
                while (!_stopRequested)
                {
                    long due = FirstClickTimestamp + (long)Math.Round(next * beatTicks);
                    if (due > Interlocked.Read(ref _lastClickTimestamp)) break;
                    if (Stopwatch.GetTimestamp() >= due)
                    {
                        try { _sink(false); } catch { }
                        next++;
                        continue;
                    }
                    Thread.Sleep(1);
                }
            }
            finally
            {
                if (periodSet) { try { TimeEndPeriod(1); } catch { } }
            }
        }

        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint TimeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint TimeEndPeriod(uint uPeriod);
    }
}

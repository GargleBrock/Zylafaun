using System;
using System.Diagnostics;
using System.Threading;

namespace Zylafaun.Diagnostics
{
    /// <summary>
    /// Times the sound output's blocks for the playback summary in the Inspector log
    /// (his report 2026-12-08 of a glitch heard near the end of the Beethoven, with no
    /// garbage collection in that stretch). The output thread asks for one block of
    /// sound about every 20 ms and holds four blocks queued (three until 2026-12-12); a
    /// block asked for much later than that, or one that takes long to make, is where a
    /// glitch is heard.
    ///
    /// <para><see cref="BlockStarted"/> and <see cref="BlockEnded"/> run on the sound
    /// output thread; <see cref="Take"/> runs on the UI thread and resets the figures.
    /// Nothing here allocates.</para>
    /// </summary>
    internal static class AudioBlockTiming
    {
        /// <summary>A block asked for this long after the one before it is counted as late:
        /// two of the four queued blocks of 20 ms are all that is left to play. A late block
        /// is a warning, not a gap in the sound: the gap comes when the queue is empty.</summary>
        public const double LateIntervalMs = 40.0;

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static long _lastStartTicks;      // output thread only
        private static long _startTicks;          // output thread only
        private static long _maxMakeBits;         // double bits, written by the output thread
        private static long _maxIntervalBits;     // double bits, written by the output thread
        private static int _lateCount;
        private static int _blockCount;

        public static void BlockStarted()
        {
            long now = Clock.ElapsedTicks;
            if (_lastStartTicks != 0)
            {
                double intervalMs = (now - _lastStartTicks) * 1000.0 / Stopwatch.Frequency;
                RaiseMax(ref _maxIntervalBits, intervalMs);
                if (intervalMs > LateIntervalMs) Interlocked.Increment(ref _lateCount);
            }
            _lastStartTicks = now;
            _startTicks = now;
        }

        public static void BlockEnded()
        {
            double makeMs = (Clock.ElapsedTicks - _startTicks) * 1000.0 / Stopwatch.Frequency;
            RaiseMax(ref _maxMakeBits, makeMs);
            Interlocked.Increment(ref _blockCount);
        }

        /// <summary>The figures since the last call: the longest time one block took to make,
        /// the longest interval between two blocks being asked for, how many intervals were
        /// over <see cref="LateIntervalMs"/>, and how many blocks were made.</summary>
        public static (double MaxMakeMs, double MaxIntervalMs, int Late, int Blocks) Take() =>
            (BitConverter.Int64BitsToDouble(Interlocked.Exchange(ref _maxMakeBits, 0L)),
             BitConverter.Int64BitsToDouble(Interlocked.Exchange(ref _maxIntervalBits, 0L)),
             Interlocked.Exchange(ref _lateCount, 0),
             Interlocked.Exchange(ref _blockCount, 0));

        /// <summary>Forgets the time of the last block, so the pause between two playbacks is
        /// not counted as a late block.</summary>
        public static void Restart() => _lastStartTicks = 0;

        private static void RaiseMax(ref long bits, double value)
        {
            while (true)
            {
                long seen = Interlocked.Read(ref bits);
                if (value <= BitConverter.Int64BitsToDouble(seen)) return;
                if (Interlocked.CompareExchange(ref bits, BitConverter.DoubleToInt64Bits(value), seen) == seen) return;
            }
        }
    }
}

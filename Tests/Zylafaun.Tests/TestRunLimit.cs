using System;
using System.Threading;
using Zylafaun.Services.Infrastructure;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Keeps the computer usable while tests run, however they are started (D607, ISS-277; his
    /// order of 2026-12-29, after three whole suites that overlapped cost him the mouse for 20
    /// minutes): a test process keeps off the cores set aside in the Inspector, and no more than
    /// <see cref="ProcessesAtOnce"/> test processes run at a time, those of all trees together.
    /// The rest wait for one to end. Waiting has no time limit and shows nothing: a run that
    /// stands still at its start may be waiting for its turn.
    /// </summary>
    internal static class TestRunLimit
    {
        /// <summary>
        /// One whole suite, as suite.sh starts it: 29 parts and the listing. Measured 2026-12-29
        /// with 16 of 32 cores set aside: Windows then makes and closes a small window in 5 ms
        /// (idle: 4); with suites that overlapped, in 15 to 35 ms, at worst in 228.
        /// </summary>
        internal const int ProcessesAtOnce = 30;

        /// <summary>How often the number set in the Inspector is read again while tests run.</summary>
        private const int ReadAgainMs = 2000;

        /// <summary>The turn this process holds until it ends; -1 before it has one.</summary>
        internal static int Turn { get; private set; } = -1;

        private static int _asked;

        /// <summary>
        /// Called as the test assembly loads; returns when this process may run. The window tests
        /// come by here again (TestApplication.Start): a process takes one turn, not one each time.
        /// </summary>
        internal static void Take()
        {
            if (Interlocked.Exchange(ref _asked, 1) != 0) return;

            // The test that sets a number of its own has its own file; this is always the user's.
            int setAside = CoresSetAside.Read() ?? CoresSetAside.AtFirst;
            CoresSetAside.KeepThisProcessOff(setAside);

            // A mutex belongs to the thread that took it, and is free again when that thread ends.
            // So a thread of its own holds it, to the end of the process, however the process ends.
            // That thread touches no static of this assembly: the assembly is still loading, and
            // it would wait for the loading to end while the loading waits for it.
            int turn = -1;
            using var taken = new ManualResetEventSlim();
            new Thread(() =>
            {
                var turns = new Mutex[ProcessesAtOnce];
                for (int i = 0; i < turns.Length; i++) turns[i] = new Mutex(false, "ZylafaunTestRun-" + i);
                try { turn = WaitHandle.WaitAny(turns); }
                catch (AbandonedMutexException ended) { turn = ended.MutexIndex; }   // its process has ended: the turn is ours
                taken.Set();
                while (true)
                {
                    Thread.Sleep(ReadAgainMs);
                    if (CoresSetAside.PathOverride == null && CoresSetAside.Read() is { } now && now != setAside)
                        CoresSetAside.KeepThisProcessOff(setAside = now);
                    GC.KeepAlive(turns);
                }
            })
            { IsBackground = true, Name = "Test run's turn" }.Start();
            taken.Wait();
            Turn = turn;
        }
    }
}

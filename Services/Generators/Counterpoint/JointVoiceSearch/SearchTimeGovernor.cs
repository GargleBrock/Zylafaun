namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    /// <summary>
    /// The time allotment on a counterpoint search (ruling C43, 2026-08-12):
    /// the search may run for an allotment of wall-clock time; when the
    /// allotment is spent, the OWNER of the run is asked whether to grant
    /// more, and a declined grant ends the search as a dead end
    /// (<see cref="DeadEndCause.TimeAllotmentDeclined"/>).
    /// <para>Determinism (ruling A4): the governor never discards work on its
    /// own — it only pauses to ask — so a solve that is allowed to run to
    /// completion is identical for a given seed on any machine. The only
    /// machine-speed-dependent fact is WHEN (and whether) the question
    /// appears; that limitation is named in C43.</para>
    /// <para>Threading: <see cref="ShouldContinue"/> is called from the
    /// search's own thread (a worker under the studio, ISS-148), and the
    /// grant callback runs there too — a window passes a callback that
    /// marshals to its dispatcher. The engine holds the governor per run;
    /// one governor instance covers every internal rebuild attempt of that
    /// run, so a decline ends them all (the refusal latches).</para>
    /// </summary>
    public sealed class SearchTimeGovernor
    {
        /// <summary>The first allotment, and the size of each further grant
        /// (ruling C43). [DESIGNER] value awaiting his tuning.</summary>
        public static readonly System.TimeSpan DefaultAllotment =
            System.TimeSpan.FromSeconds(60);

        // The clock counts the SEARCH's time only (2026-12-09, his audit of seed 2028: three
        // questions about rests in the given melody took him 56 seconds to answer, and the
        // box "working for 60 seconds without reaching an answer" came 4 seconds after the
        // last, the search hardly begun). It starts at the search's first decision, not when
        // the governor is made, and it stands still while the owner is asked for more time.
        private readonly System.Diagnostics.Stopwatch _clock = new();
        private readonly System.TimeSpan _grantSize;
        private readonly System.Func<System.TimeSpan, bool> _grantMoreTime;
        private System.TimeSpan _allotment;
        private bool _declined;

        /// <param name="firstAllotment">Time the search may run before the
        /// first ask; each grant extends by the same amount.</param>
        /// <param name="grantMoreTime">Asked with the elapsed time when the
        /// allotment is spent; true grants another allotment, false ends the
        /// search. Called on the search's thread.</param>
        public SearchTimeGovernor(
            System.TimeSpan firstAllotment,
            System.Func<System.TimeSpan, bool> grantMoreTime)
        {
            _grantSize = firstAllotment;
            _allotment = firstAllotment;
            _grantMoreTime = grantMoreTime
                ?? throw new System.ArgumentNullException(nameof(grantMoreTime));
        }

        /// <summary>The time the search itself has worked under this governor: from its
        /// first decision, without the time the owner took to answer a question about more
        /// time. Zero before the search has begun.</summary>
        public System.TimeSpan Elapsed => _clock.Elapsed;

        /// <summary>True = keep searching; false = the owner declined more
        /// time. Once declined, false forever — every later attempt of the
        /// same run stops at once without asking again.</summary>
        // The clock is read on the first call and once in every 64 after it
        // (2026-11-04): the search asks at every decision, and each read is a
        // call into the operating system. A piece that solves inside its
        // allotment is unaffected; one that runs out is asked within 64
        // decisions of the moment it would have been, a few microseconds later.
        private int _calls;

        public bool ShouldContinue()
        {
            if (_declined) return false;
            if ((_calls++ & 63) != 0) return true;
            if (!_clock.IsRunning) _clock.Start();
            if (_clock.Elapsed < _allotment) return true;
            _clock.Stop();
            bool granted;
            try { granted = _grantMoreTime(_clock.Elapsed); }
            finally { _clock.Start(); }
            if (granted)
            {
                _allotment += _grantSize;
                return true;
            }
            _declined = true;
            return false;
        }
    }
}

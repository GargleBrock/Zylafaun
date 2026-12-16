using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Zylafaun.Services.Playback
{
    /// <summary>One strike to play: when it falls, and how hard.</summary>
    public readonly record struct RhythmStrike(double TimeMs, int Velocity);

    /// <summary>
    /// Plays a rhythm on one General MIDI percussion instrument through the synth
    /// Windows itself provides — the Microsoft GS Wavetable Synth, reached as a MIDI
    /// output device rather than as a file.
    /// <para>This is a SEPARATE path from the app's FluidSynth engine, and on purpose.
    /// FluidSynth plays SoundFonts, and the only SoundFont this project ships is an
    /// organ pipe with no percussion in it. Windows does ship a General MIDI sound
    /// set, but as <c>gm.dls</c> — a DLS file, which FluidSynth cannot read. What is
    /// reachable is the synth that plays that same sound set, through the multimedia
    /// MIDI API. So a rhythm audition needs no new audio asset and disturbs nothing
    /// the composition playback does.</para>
    /// <para>Channel 10 (index 9) is the General MIDI percussion channel: a note number
    /// there names an instrument rather than a pitch, so no program change is needed.</para>
    /// </summary>
    public sealed class WindowsGeneralMidiRhythmPlayer : IDisposable
    {
        /// <summary>Acoustic Snare, the General MIDI percussion note.</summary>
        public const int AcousticSnareNote = 38;

        private const int PercussionChannel = 9;   // channel 10, counting from zero
        private const int NoteOffDelayMs = 60;     // a struck note needs only a brief gate
        private const int MidiMapper = -1;         // the system's default output device

        private readonly object _gate = new();
        private IntPtr _handle;
        private CancellationTokenSource? _cancel;
        private Task? _playing;
        private volatile bool _loop;

        /// <summary>
        /// Whether the run repeats: at the end of each pass through the strikes, the
        /// next pass starts one loop period after the last one did, until this is
        /// false or <see cref="Stop"/> is called. Read at the end of every pass, so it
        /// may be switched while a run is sounding — switched off, the pass under way
        /// completes and the run ends; switched on, the next pass follows. Looping
        /// needs a loop period given to <see cref="Play"/>; with none it plays once.
        /// </summary>
        public bool Loop
        {
            get => _loop;
            set => _loop = value;
        }

        /// <summary>
        /// Raised on the playing thread as each strike is sent, carrying the strike's
        /// index into the list given to <see cref="Play"/>. On a looping run the
        /// indices come round again each pass. The caller marshals to the UI thread
        /// itself.
        /// </summary>
        public event EventHandler<int>? Struck;

        /// <summary>True while a rhythm is sounding.</summary>
        public bool IsPlaying
        {
            get { lock (_gate) return _playing is { IsCompleted: false }; }
        }

        /// <summary>
        /// Raised on the thread pool when playing ends — whether it ran to the end or
        /// was stopped. The caller marshals to the UI thread itself.
        /// </summary>
        public event EventHandler? Finished;

        /// <summary>
        /// True when Windows offers a MIDI output device at all. False on a machine
        /// with no synth, where the caller should leave its play control disabled.
        /// </summary>
        public static bool IsAvailable => midiOutGetNumDevs() > 0;

        /// <summary>
        /// Starts playing the strikes, in order, timed from now. Any run already
        /// under way is stopped first. <paramref name="loopPeriodMs"/> is the length
        /// of one pass — the bars the rhythm covers, not the time of its last strike —
        /// and is what <see cref="Loop"/> repeats on; zero means the run cannot loop.
        /// </summary>
        public void Play(IReadOnlyList<RhythmStrike> strikes, int midiNote = AcousticSnareNote,
            double loopPeriodMs = 0)
        {
            ArgumentNullException.ThrowIfNull(strikes);
            Stop();
            if (strikes.Count == 0) return;

            lock (_gate)
            {
                if (_handle == IntPtr.Zero && midiOutOpen(out _handle, MidiMapper, IntPtr.Zero, IntPtr.Zero, 0) != 0)
                {
                    _handle = IntPtr.Zero;
                    return;
                }

                _cancel = new CancellationTokenSource();
                var token = _cancel.Token;
                _playing = Task.Run(() => Run(strikes, midiNote, loopPeriodMs, token), token);
            }
        }

        /// <summary>Stops at once, silencing anything still sounding.</summary>
        public void Stop()
        {
            CancellationTokenSource? cancel;
            Task? playing;
            lock (_gate)
            {
                cancel = _cancel;
                playing = _playing;
                _cancel = null;
                _playing = null;
            }

            if (cancel == null) return;
            cancel.Cancel();
            try { playing?.Wait(500); } catch (AggregateException) { /* cancellation */ }
            cancel.Dispose();
            AllNotesOff();
        }

        private void Run(IReadOnlyList<RhythmStrike> strikes, int midiNote, double loopPeriodMs,
            CancellationToken token)
        {
            // The default timer granularity is far too coarse for rhythm; the same
            // millisecond resolution PlaybackNoteScheduler asks for is needed here.
            timeBeginPeriod(1);
            var clock = Stopwatch.StartNew();
            var pendingOff = new List<(double AtMs, int Note)>();

            try
            {
                // Each pass is timed from its own start, which advances by the loop
                // period — never from the last strike, so the rests at the end of the
                // bars are kept and the repeat lands on the downbeat.
                double passStartMs = 0;
                do
                {
                    for (int i = 0; i < strikes.Count; i++)
                    {
                        double dueMs = passStartMs + strikes[i].TimeMs;
                        while (!token.IsCancellationRequested)
                        {
                            double remaining = dueMs - clock.Elapsed.TotalMilliseconds;
                            if (remaining <= 0.5) break;
                            ReleaseDue(pendingOff, clock.Elapsed.TotalMilliseconds);
                            Thread.Sleep(remaining > 4 ? 1 : 0);
                        }
                        if (token.IsCancellationRequested) return;

                        Send(0x90 | PercussionChannel, midiNote, Math.Clamp(strikes[i].Velocity, 1, 127));
                        pendingOff.Add((clock.Elapsed.TotalMilliseconds + NoteOffDelayMs, midiNote));
                        Struck?.Invoke(this, i);
                    }
                    passStartMs += loopPeriodMs;

                    // A looping pass waits out its own rests before the next one is
                    // decided on, so a loop switched off late in the pass still ends on
                    // the bar. A pass that was not looping when its strikes ran out ends
                    // as soon as they gate off, as it always did.
                    bool waitOut = _loop && loopPeriodMs > 0;
                    while (waitOut && !token.IsCancellationRequested
                           && clock.Elapsed.TotalMilliseconds < passStartMs - 0.5)
                    {
                        ReleaseDue(pendingOff, clock.Elapsed.TotalMilliseconds);
                        Thread.Sleep(1);
                    }
                }
                while (_loop && loopPeriodMs > 0 && !token.IsCancellationRequested);

                // Let the last strikes gate off before reporting the run finished.
                while (!token.IsCancellationRequested && pendingOff.Count > 0)
                {
                    ReleaseDue(pendingOff, clock.Elapsed.TotalMilliseconds);
                    Thread.Sleep(1);
                }
            }
            finally
            {
                foreach (var (_, note) in pendingOff) Send(0x80 | PercussionChannel, note, 0);
                timeEndPeriod(1);
                clock.Stop();
                Finished?.Invoke(this, EventArgs.Empty);
            }
        }

        private void ReleaseDue(List<(double AtMs, int Note)> pending, double nowMs)
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (pending[i].AtMs > nowMs) continue;
                Send(0x80 | PercussionChannel, pending[i].Note, 0);
                pending.RemoveAt(i);
            }
        }

        private void Send(int status, int data1, int data2)
        {
            IntPtr handle;
            lock (_gate) handle = _handle;
            if (handle == IntPtr.Zero) return;
            midiOutShortMsg(handle, (uint)(status | (data1 << 8) | (data2 << 16)));
        }

        private void AllNotesOff()
        {
            IntPtr handle;
            lock (_gate) handle = _handle;
            if (handle != IntPtr.Zero) midiOutReset(handle);
        }

        public void Dispose()
        {
            Stop();
            lock (_gate)
            {
                if (_handle == IntPtr.Zero) return;
                midiOutReset(_handle);
                midiOutClose(_handle);
                _handle = IntPtr.Zero;
            }
        }

        [DllImport("winmm.dll")]
        private static extern int midiOutGetNumDevs();

        [DllImport("winmm.dll")]
        private static extern int midiOutOpen(
            out IntPtr handle, int deviceId, IntPtr callback, IntPtr instance, int flags);

        [DllImport("winmm.dll")]
        private static extern int midiOutShortMsg(IntPtr handle, uint message);

        [DllImport("winmm.dll")]
        private static extern int midiOutReset(IntPtr handle);

        [DllImport("winmm.dll")]
        private static extern int midiOutClose(IntPtr handle);

        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint timeBeginPeriod(uint ms);

        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint timeEndPeriod(uint ms);
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Fires MIDI note on/off events for piano-roll playback on a dedicated
    /// high-priority background thread, decoupled from the WPF dispatcher.
    ///
    /// <para>Rationale (ISS-009 follow-up): note scheduling previously ran in
    /// the UI <c>DispatcherTimer</c> tick at Background priority, so every
    /// layout/render hitch (playback scrolling re-arranges the timeline each
    /// tick; navigator word highlighting does 3D work at word boundaries)
    /// delayed note-ons audibly. This thread sleeps ~1 ms between checks and
    /// touches nothing but the <see cref="SoundfontPlayer"/> (which is
    /// internally locked) and its own immutable snapshot data.</para>
    ///
    /// <para>Variable tempo is supported via a pre-sampled tempo map (yNorm
    /// per fixed tick step) built on the UI thread at playback start, so the
    /// scheduler never reads shared curve/composition objects. The UI reads
    /// <see cref="CurrentTicks"/> / <see cref="InstantBpm"/> /
    /// <see cref="FiredNoteCount"/> to drive visuals from the same clock.</para>
    /// </summary>
    internal sealed class PlaybackNoteScheduler
    {
        internal readonly struct NoteEvent
        {
            public NoteEvent(int pitch, int channel, int velocity, long start, long end, AftertouchCurveSnapshot? curve = null)
            {
                Pitch = pitch; Channel = channel; Velocity = velocity; Start = start; End = end; Curve = curve;
            }
            public int Pitch { get; }
            public int Channel { get; }
            public int Velocity { get; }
            public long Start { get; }
            public long End { get; }

            /// <summary>
            /// This note's aftertouch curve, or null when it carries none. A note with
            /// a curve is struck at the composition's velocity ceiling instead of its
            /// own velocity, and the curve pulls the level down from there (D136 first
            /// amendment).
            /// </summary>
            public AftertouchCurveSnapshot? Curve { get; }
        }

        /// <summary>A note currently sounding.</summary>
        private sealed class ActiveNote
        {
            public ActiveNote(NoteEvent ev) { Ev = ev; }
            public readonly NoteEvent Ev;
        }

        /// <summary>
        /// The pressure byte last sent for each channel and key, so a value is only
        /// transmitted when it actually changes.
        ///
        /// <para>Pressure is deliberately NOT reset when a note ends: the note is still
        /// in its release, and resetting would make it jump back up to the ceiling as it
        /// died away. It is reset instead by the next note-on on that key, which always
        /// states the pressure it needs. The two rules together mean a curve can never
        /// leak onto a later note, and a release tail keeps the level its curve ended
        /// at.</para>
        /// </summary>
        private void SendPressure(int[] sent, int channel, int pitch, int pressure)
        {
            // A sounding channel, 0 to 47 (D281 fourth amendment); the clamp only
            // keeps a stray value inside the table.
            int ch = Math.Clamp(channel, 0, Midi.MidiChannelRouting.SoundingChannelCount - 1);
            int key = Math.Clamp(pitch, 0, 127);
            int idx = ch * 128 + key;
            if (sent[idx] == pressure) return;
            sent[idx] = pressure;
            foreach (var sink in _sinks) { try { sink.KeyPressure(ch, key, pressure); } catch { } }
        }

        /// <summary>
        /// True when a note still sounding holds <paramref name="pitch"/> on
        /// <paramref name="channel"/>. Staves that hold the same MIDI number sound
        /// on one channel (D281 ninth amendment), and a MIDI note-off ends every
        /// note of its key on its channel; so when two of them sound the same pitch
        /// at once, the note-off is sent only when the last of them ends, and the
        /// unison lasts as long as its longer note.
        /// </summary>
        private static bool KeyStillHeld(List<ActiveNote> active, int channel, int pitch)
        {
            for (int i = 0; i < active.Count; i++)
                if (active[i].Ev.Channel == channel && active[i].Ev.Pitch == pitch) return true;
            return false;
        }

        // The destinations note events are sent to (ruling D281): any of the
        // soundfont engine and the MIDI output, chosen at playback start from
        // the composition's two output toggles. Empty is legal — "neither" —
        // and plays silently while the clock still runs.
        private readonly IPlaybackNoteSink[] _sinks;
        private readonly NoteEvent[] _notes;            // sorted by Start
        private readonly int _startNoteIndex;           // first note with Start >= startTicks
        private readonly double _startTicks;
        private readonly long _endTick;
        private readonly double _baseMsPerTick;
        private readonly double _baseTempoBpm;
        private readonly double _ticksPerQuarter;
        private readonly double[]? _tempoMap;           // curve Y samples on the fixed 40..208 BPM lane range, null = constant rate
        private readonly double _tempoMapStepTicks;
        private readonly int _velocityCeiling;          // the velocity a note carrying an aftertouch curve is struck at

        private Thread? _thread;
        private volatile bool _stopRequested;
        private volatile bool _finished;
        private volatile int _firedNoteCount;
        private long _currentTicksBits;
        private long _instantBpmBits;
        private long _maxLoopGapMsBits;

        public PlaybackNoteScheduler(
            IPlaybackNoteSink[] sinks,
            NoteEvent[] notesSortedByStart,
            int startNoteIndex,
            double startTicks,
            long endTick,
            double baseMsPerTick,
            double baseTempoBpm,
            double ticksPerQuarter,
            double[]? tempoMap,
            double tempoMapStepTicks,
            int velocityCeiling = AftertouchLevels.DefaultVelocityCeiling)
        {
            _velocityCeiling = AftertouchLevels.ClampCeiling(velocityCeiling);
            _sinks = sinks ?? Array.Empty<IPlaybackNoteSink>();
            _notes = notesSortedByStart ?? Array.Empty<NoteEvent>();
            _startNoteIndex = Math.Clamp(startNoteIndex, 0, _notes.Length);
            _startTicks = Math.Max(0, startTicks);
            _endTick = endTick;
            _baseMsPerTick = Math.Max(1e-12, baseMsPerTick);
            _baseTempoBpm = Math.Max(1, baseTempoBpm);
            _ticksPerQuarter = Math.Max(1e-9, ticksPerQuarter);
            _tempoMap = (tempoMap != null && tempoMap.Length > 0) ? tempoMap : null;
            _tempoMapStepTicks = Math.Max(1, tempoMapStepTicks);
            _currentTicksBits = BitConverter.DoubleToInt64Bits(_startTicks);
            _instantBpmBits = BitConverter.DoubleToInt64Bits(_baseTempoBpm);
            _firedNoteCount = _startNoteIndex;
        }

        // The metronome click (ruling D315): where each click falls, whether it is the
        // accented first beat of its measure, and what sounds it. Fired from this
        // thread's own clock so the click and the notes cannot drift apart. Null = no click.
        private long[]? _clickTicks;
        private bool[]? _clickAccents;
        private Action<bool>? _clickSink;

        /// <summary>
        /// Gives this run a metronome click. Call before <see cref="Start"/>.
        /// <paramref name="ticksSorted"/> are the click positions in ascending order,
        /// <paramref name="accents"/> marks the ones to accent, and
        /// <paramref name="sink"/> is called on the scheduler thread for each click as
        /// its position is reached (true = accented). Clicks before the start position
        /// are skipped.
        /// </summary>
        public void SetClicks(long[] ticksSorted, bool[] accents, Action<bool> sink)
        {
            if (_thread != null) return;
            if (ticksSorted == null || accents == null || sink == null || ticksSorted.Length != accents.Length) return;
            _clickTicks = ticksSorted;
            _clickAccents = accents;
            _clickSink = sink;
        }

        /// <summary>Current playback position in ticks (chronons / MIDI ticks).</summary>
        public double CurrentTicks => BitConverter.Int64BitsToDouble(Interlocked.Read(ref _currentTicksBits));

        /// <summary>Instantaneous BPM as integrated by the scheduler.</summary>
        public double InstantBpm => BitConverter.Int64BitsToDouble(Interlocked.Read(ref _instantBpmBits));

        /// <summary>
        /// Index one past the last note-on fired so far (starts at the initial
        /// note index). The UI uses this to run playback-driven highlights for
        /// exactly the notes that actually sounded.
        /// </summary>
        public int FiredNoteCount => _firedNoteCount;

        /// <summary>True once the scheduler ran past the end tick.</summary>
        public bool Finished => _finished;

        /// <summary>
        /// Largest gap (ms) between scheduler loop iterations since the last
        /// call; reading resets it. A healthy loop stays under ~3 ms; spikes
        /// here mean note timing jittered (perf instrumentation, ISS-009).
        /// </summary>
        public double TakeMaxLoopGapMs()
            => BitConverter.Int64BitsToDouble(Interlocked.Exchange(ref _maxLoopGapMsBits, 0L));

        public void Start()
        {
            if (_thread != null) return;
            _thread = new Thread(Run)
            {
                IsBackground = true,
                Name = "ZylafaunNoteScheduler",
                Priority = ThreadPriority.Highest
            };
            _thread.Start();
        }

        /// <summary>
        /// Requests stop and waits briefly for the thread to silence its
        /// active notes. Safe to call from the UI thread (the loop wakes
        /// every ~1 ms).
        /// </summary>
        public void Stop()
        {
            _stopRequested = true;
            try { _thread?.Join(250); } catch { /* never block shutdown */ }
        }

        private void Run()
        {
            bool periodSet = false;
            try { periodSet = TimeBeginPeriod(1) == 0; } catch { }

            var active = new List<ActiveNote>(16);
            var sentPressure = new int[Midi.MidiChannelRouting.SoundingChannelCount * 128];   // last pressure byte per sounding channel and key
            try
            {
                int nextOn = _startNoteIndex;
                double ticks = _startTicks;

                var clickTicks = _clickTicks;
                var clickAccents = _clickAccents;
                var clickSink = _clickSink;
                int nextClick = 0;
                if (clickTicks != null)
                    while (nextClick < clickTicks.Length && clickTicks[nextClick] < (long)_startTicks) nextClick++;

                var watch = Stopwatch.StartNew();
                double lastMs = 0;

                while (!_stopRequested)
                {
                    double nowMs = watch.Elapsed.TotalMilliseconds;
                    double deltaMs = nowMs - lastMs;
                    lastMs = nowMs;

                    if (deltaMs > BitConverter.Int64BitsToDouble(Interlocked.Read(ref _maxLoopGapMsBits)))
                        Interlocked.Exchange(ref _maxLoopGapMsBits, BitConverter.DoubleToInt64Bits(deltaMs));

                    double msPerTick = MsPerTickAt(ticks, out double bpm);
                    ticks += deltaMs / msPerTick;
                    long cur = (long)ticks;

                    if (clickTicks != null)
                    {
                        while (nextClick < clickTicks.Length && clickTicks[nextClick] <= cur)
                        {
                            try { clickSink!(clickAccents![nextClick]); } catch { }
                            nextClick++;
                        }
                    }

                    for (int i = active.Count - 1; i >= 0; i--)
                    {
                        if (active[i].Ev.End <= cur)
                        {
                            var n = active[i].Ev;
                            active.RemoveAt(i);
                            if (KeyStillHeld(active, n.Channel, n.Pitch)) continue;
                            foreach (var sink in _sinks) { try { sink.NoteOff(n.Channel, n.Pitch); } catch { } }
                        }
                    }

                    while (nextOn < _notes.Length && _notes[nextOn].Start <= cur)
                    {
                        var n = _notes[nextOn];
                        nextOn++;

                        // Every note-on states the pressure its key is to sound at,
                        // which is what stops a finished curve from quietly attenuating
                        // the next note to land on the same key. SendPressure skips the
                        // message when the key already holds that value, so a
                        // composition with no curves in it sends none at all.
                        if (n.Curve != null)
                        {
                            // Strike at the ceiling and place the level with pressure.
                            // The pressure goes FIRST: a voice reads the channel's key
                            // pressure when it starts, so the curve's opening level is
                            // in force from the note's first sample.
                            SendPressure(sentPressure, n.Channel, n.Pitch,
                                AftertouchLevels.PressureByte(n.Curve.LevelAt(0), _velocityCeiling));
                            foreach (var sink in _sinks) { try { sink.NoteOn(n.Channel, n.Pitch, _velocityCeiling); } catch { } }
                        }
                        else
                        {
                            SendPressure(sentPressure, n.Channel, n.Pitch, 0);
                            foreach (var sink in _sinks) { try { sink.NoteOn(n.Channel, n.Pitch, n.Velocity); } catch { } }
                        }

                        active.Add(new ActiveNote(n));
                        _firedNoteCount = nextOn;
                    }

                    // Walk each sounding curve to where it now stands. Sending only on
                    // a change is the whole rate limit this needs: a curve passes
                    // through at most 128 distinct pressure values however long it is.
                    for (int i = 0; i < active.Count; i++)
                    {
                        var a = active[i];
                        if (a.Ev.Curve == null) continue;

                        long offset = cur - a.Ev.Start;
                        if (offset < 0) continue;

                        SendPressure(sentPressure, a.Ev.Channel, a.Ev.Pitch,
                            AftertouchLevels.PressureByte(a.Ev.Curve.LevelAt((ulong)offset), _velocityCeiling));
                    }

                    Interlocked.Exchange(ref _currentTicksBits, BitConverter.DoubleToInt64Bits(ticks));
                    Interlocked.Exchange(ref _instantBpmBits, BitConverter.DoubleToInt64Bits(bpm));

                    if (cur >= _endTick) { _finished = true; break; }

                    Thread.Sleep(1);
                }
            }
            finally
            {
                for (int i = 0; i < active.Count; i++)
                {
                    foreach (var sink in _sinks) { try { sink.NoteOff(active[i].Ev.Channel, active[i].Ev.Pitch); } catch { } }
                }

                // Playback is over: leave every key at rest, so a later playback that
                // starts before this scheduler's state is rebuilt cannot inherit a
                // pressure value from it.
                for (int idx = 0; idx < sentPressure.Length; idx++)
                {
                    if (sentPressure[idx] == 0) continue;
                    foreach (var sink in _sinks) { try { sink.KeyPressure(idx / 128, idx % 128, 0); } catch { } }
                }
                if (periodSet) { try { TimeEndPeriod(1); } catch { } }
            }
        }

        private double MsPerTickAt(double ticks, out double bpm)
        {
            var map = _tempoMap;
            if (map == null)
            {
                bpm = _baseTempoBpm;
                return _baseMsPerTick;
            }

            double fi = ticks / _tempoMapStepTicks;
            int i0 = (int)Math.Floor(fi);
            if (i0 < 0) i0 = 0;
            if (i0 >= map.Length - 1)
            {
                double yLast = map[map.Length - 1];
                bpm = Models.Composition.TempoBpmFromCurveY(yLast);
                return 60000.0 / (bpm * _ticksPerQuarter);
            }
            double frac = fi - i0;
            double y = map[i0] + (map[i0 + 1] - map[i0]) * frac;
            bpm = Models.Composition.TempoBpmFromCurveY(y);
            return 60000.0 / (bpm * _ticksPerQuarter);
        }

        // 1 ms system timer resolution while playing, so Thread.Sleep(1)
        // actually wakes ~every 1-2 ms instead of the default 15.6 ms.
        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint TimeBeginPeriod(uint uMilliseconds);

        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint TimeEndPeriod(uint uMilliseconds);
    }
}

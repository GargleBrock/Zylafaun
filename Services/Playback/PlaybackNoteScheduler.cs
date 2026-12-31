using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Zylafaun.Models;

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
    /// touches nothing but its <see cref="IPlaybackNoteSink"/> destinations
    /// (which are internally locked) and its own immutable snapshot data.</para>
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
            public NoteEvent(int pitch, int channel, int velocity, long start, long end, AftertouchCurveSnapshot? curve = null,
                ChannelAftertouch? aftertouch = null, int? midiOutChannel = null, int? expression = null)
            {
                Pitch = pitch; Channel = channel; Velocity = velocity; Start = start; End = end; Curve = curve;
                Aftertouch = aftertouch ?? ChannelAftertouch.Default;
                MidiOutChannel = midiOutChannel ?? channel;
                Expression = Math.Clamp(expression ?? ChannelMetadata.FullExpression, 1, ChannelMetadata.FullExpression);
            }
            public int Pitch { get; }

            /// <summary>The sounding channel of the note's voice, which the soundfont engine sounds it on.</summary>
            public int Channel { get; }

            /// <summary>
            /// The sounding channel the note is sent on to a destination outside the program.
            /// It is <see cref="Channel"/> unless the voice's instrument does not have the note
            /// and it was passed to another (D281 twelfth amendment).
            /// </summary>
            public int MidiOutChannel { get; }
            public int Velocity { get; }
            public long Start { get; }
            public long End { get; }

            /// <summary>
            /// This note's aftertouch curve, or null when it carries none. On the
            /// soundfont engine a note with a curve is struck at the composition's
            /// velocity ceiling instead of its own velocity, and the curve pulls the
            /// level down from there (D136 first amendment). On a destination outside
            /// the program it is struck at its own velocity (D136 second amendment).
            /// </summary>
            public AftertouchCurveSnapshot? Curve { get; }

            /// <summary>
            /// How the note's channel sends its aftertouch to a destination outside the
            /// program (D281 tenth amendment). The soundfont engine does not read it.
            /// </summary>
            public ChannelAftertouch Aftertouch { get; }

            /// <summary>
            /// The Expression, controller 11, of the note's channel, 1 to 127, sent to a
            /// destination outside the program when playback starts (D281 thirteenth
            /// amendment). When the channel sends its aftertouch as Expression, it is also the
            /// value sent for the level 127, and the note's level goes out in proportion to it
            /// (D281 fourteenth amendment). The soundfont engine does not read it.
            /// </summary>
            public int Expression { get; }

            /// <summary>The level (0 to 127) the note stands at: its curve's, or its velocity when it has none.</summary>
            public int LevelAt(ulong offsetChronons) => Curve?.LevelAt(offsetChronons) ?? Velocity;
        }

        /// <summary>
        /// Passes each note of <paramref name="notes"/> that its own instrument does not have to
        /// an instrument that does (D281 twelfth amendment). Only the channel it has over MIDI
        /// out changes. A passed note takes the aftertouch setting and the Expression of the
        /// channel it goes to, when a voice of the piece sounds there: they fit the instrument
        /// that sounds the note. When none does, it takes the aftertouch setting of that MIDI
        /// number in <paramref name="instrumentSettings"/> (fifteenth amendment).
        /// </summary>
        internal static void PassOutOfRangeNotes(NoteEvent[] notes, Midi.OutOfRangeNotePassing passing,
            Midi.MidiInstrumentSettings? instrumentSettings = null)
        {
            var aftertouchOf = new Dictionary<int, ChannelAftertouch>();
            var expressionOf = new Dictionary<int, int>();
            foreach (var n in notes)
            {
                aftertouchOf.TryAdd(n.Channel, n.Aftertouch);
                expressionOf.TryAdd(n.Channel, n.Expression);
            }

            for (int i = 0; i < notes.Length; i++)
            {
                var n = notes[i];
                int to = passing.ChannelFor(n.Channel, n.Pitch);
                if (to == n.Channel) continue;
                notes[i] = new NoteEvent(n.Pitch, n.Channel, n.Velocity, n.Start, n.End, n.Curve,
                    aftertouchOf.GetValueOrDefault(to) ?? instrumentSettings?.Of(to + 1).Aftertouch ?? n.Aftertouch, to,
                    expressionOf.GetValueOrDefault(to, n.Expression));
            }
        }

        /// <summary>
        /// A voice's mod wheel lane as playback sends it (D281 fourteenth amendment): the
        /// sounding channel it goes out on, and the wheel's value at every
        /// <paramref name="StepTicks"/> from the start of the piece, read from the curve on the
        /// UI thread when playback starts.
        /// </summary>
        internal sealed record ModWheelLane(int Channel, long StepTicks, int[] Values)
        {
            /// <summary>The value at <paramref name="ticks"/>; past the end, the last one.</summary>
            public int ValueAt(long ticks)
            {
                if (Values.Length == 0) return 0;
                long i = Math.Max(0, ticks) / Math.Max(1, StepTicks);
                return Values[(int)Math.Min(i, Values.Length - 1)];
            }
        }

        /// <summary>
        /// The mod wheels that stand at one position while the piece plays (D281 sixteenth
        /// amendment): each channel <paramref name="notes"/> go to outside the program whose
        /// MIDI number has a mod wheel position, as a lane of that one value. Not a channel
        /// whose notes move the wheel themselves. Given after the voices' own lanes
        /// (<see cref="SetModWheelLanes"/>), which come first on their channels.
        /// </summary>
        internal static List<ModWheelLane> ModWheelsAtRest(IReadOnlyCollection<NoteEvent> notes, Midi.MidiInstrumentSettings instrumentSettings)
        {
            var movedByNotes = notes.Where(n => n.Aftertouch.Message == AftertouchMessage.ModWheel)
                .Select(n => n.MidiOutChannel).ToHashSet();
            var lanes = new List<ModWheelLane>();
            foreach (int channel in notes.Select(n => n.MidiOutChannel).Distinct())
                if (!movedByNotes.Contains(channel) && instrumentSettings.Of(channel + 1).ModWheelPosition is { } position)
                    lanes.Add(new ModWheelLane(channel, 1, new[] { position }));
            return lanes;
        }

        /// <summary>A note currently sounding.</summary>
        private sealed class ActiveNote
        {
            public ActiveNote(NoteEvent ev) { Ev = ev; }
            public readonly NoteEvent Ev;
        }

        /// <summary>
        /// Sends a pressure byte to <paramref name="sinks"/> when it differs from the one
        /// last sent for that channel and key, which <paramref name="sent"/> holds.
        ///
        /// <para>Pressure is deliberately NOT reset when a note ends: the note is still
        /// in its release, and resetting would make it jump back up to the ceiling as it
        /// died away. It is reset instead by the next note-on on that key, which always
        /// states the pressure it needs. The two rules together mean a curve can never
        /// leak onto a later note, and a release tail keeps the level its curve ended
        /// at.</para>
        /// </summary>
        private static void SendPressure(IPlaybackNoteSink[] sinks, int[] sent, int channel, int pitch, int pressure)
        {
            // A sounding channel, 0 to 47 (D281 fourth amendment); the clamp only
            // keeps a stray value inside the table.
            int ch = Math.Clamp(channel, 0, Midi.MidiChannelRouting.SoundingChannelCount - 1);
            int key = Math.Clamp(pitch, 0, 127);
            int idx = PressureIndex(ch, key);
            if (sent[idx] == pressure) return;
            sent[idx] = pressure;
            foreach (var sink in sinks) { try { sink.KeyPressure(ch, key, pressure); } catch { } }
        }

        /// <summary>
        /// Moves the mod wheel of a sounding channel on the destinations outside the
        /// program, when the value differs from the one last sent there.
        /// </summary>
        private void SendModWheel(int[] sent, int channel, int value)
        {
            int ch = Math.Clamp(channel, 0, Midi.MidiChannelRouting.SoundingChannelCount - 1);
            if (sent[ch] == value) return;
            sent[ch] = value;
            foreach (var sink in _externalSinks) { try { sink.ModWheel(ch, value); } catch { } }
        }

        /// <summary>
        /// Moves the Expression, controller 11, of a sounding channel on the destinations
        /// outside the program, when the value differs from the one last sent there by a note
        /// (D281 fourteenth amendment).
        /// </summary>
        private void SendExpressionLevel(int[] sent, int channel, int value)
        {
            int ch = Math.Clamp(channel, 0, Midi.MidiChannelRouting.SoundingChannelCount - 1);
            if (sent[ch] == value) return;
            sent[ch] = value;
            foreach (var sink in _externalSinks) { try { sink.Expression(ch, value); } catch { } }
        }

        /// <summary>
        /// Sends a note's level as the controller its channel takes it as, when that is one
        /// value for the whole channel: the mod wheel, in proportion to the channel's highest
        /// mod wheel value (D281 tenth amendment); or Expression, in proportion to the
        /// channel's Expression (D281 fourteenth amendment). Key pressure is sent elsewhere.
        /// </summary>
        private void SendChannelLevel(in NoteEvent n, int level, int[] sentModWheel, int[] sentExpression)
        {
            // A channel whose wheel a voice's mod wheel lane moves is not moved by its notes.
            if (n.Aftertouch.Message == AftertouchMessage.ModWheel && !WheelFromALane(n.MidiOutChannel))
                SendModWheel(sentModWheel, n.MidiOutChannel, n.Aftertouch.ModWheelValueOf(level));
            else if (n.Aftertouch.Message == AftertouchMessage.Expression)
                SendExpressionLevel(sentExpression, n.MidiOutChannel, ChannelAftertouch.InProportion(level, n.Expression));
        }

        /// <summary>
        /// Sends each channel the piece's notes go to outside the program the Expression,
        /// controller 11, of its voice, before any note (D281 thirteenth amendment). It is
        /// sent at every start, so a value left there by another piece, or set by hand on the
        /// instrument, does not stay. Where two voices share a channel, the value of the one
        /// whose note comes first is sent. <paramref name="sentExpression"/> records it, so a
        /// note that sends its level as Expression and stands at that value sends nothing more.
        /// </summary>
        private void SendExpressions(int[] sentExpression)
        {
            var sent = new HashSet<int>();
            foreach (var n in _notes)
            {
                int ch = Math.Clamp(n.MidiOutChannel, 0, Midi.MidiChannelRouting.SoundingChannelCount - 1);
                if (!sent.Add(ch)) continue;
                sentExpression[ch] = n.Expression;
                foreach (var sink in _externalSinks) { try { sink.Expression(ch, n.Expression); } catch { } }
            }
        }

        /// <summary>
        /// Strikes a note on the soundfont engine. Every note-on states the pressure its
        /// key is to sound at, which is what stops a finished curve from quietly
        /// attenuating the next note to land on the same key. <see cref="SendPressure"/>
        /// skips the message when the key already holds that value, so a composition with
        /// no curves in it sends none at all.
        /// </summary>
        private void StrikeOnEngine(in NoteEvent n, int[] sentPressure)
        {
            if (_engineSinks.Length == 0) return;
            if (n.Curve != null)
            {
                // Strike at the ceiling and place the level with pressure. The pressure
                // goes FIRST: a voice reads the channel's key pressure when it starts, so
                // the curve's opening level is in force from the note's first sample.
                SendPressure(_engineSinks, sentPressure, n.Channel, n.Pitch,
                    AftertouchLevels.PressureByte(n.Curve.LevelAt(0), _velocityCeiling));
                foreach (var sink in _engineSinks) { try { sink.NoteOn(n.Channel, n.Pitch, _velocityCeiling); } catch { } }
            }
            else
            {
                SendPressure(_engineSinks, sentPressure, n.Channel, n.Pitch, 0);
                foreach (var sink in _engineSinks) { try { sink.NoteOn(n.Channel, n.Pitch, n.Velocity); } catch { } }
            }
        }

        /// <summary>
        /// Strikes a note on the destinations outside the program, at its own velocity
        /// (D136 second amendment; D281 tenth amendment).
        /// </summary>
        private void StrikeOutside(in NoteEvent n, int[] sentPressure, int[] sentModWheel, int[] sentExpression)
        {
            if (_externalSinks.Length == 0) return;

            bool pressed = n.Curve != null && n.Aftertouch.Message == AftertouchMessage.KeyPressure;

            // A key left pressed by an earlier note's curve is let go before a note that
            // has no pressure of its own.
            if (!pressed)
                SendPressure(_externalSinks, sentPressure, n.MidiOutChannel, n.Pitch, 0);

            // The wheel or the Expression goes BEFORE the note, so the note begins at its
            // level. Every note of such a channel states it, a curve or none: an instrument
            // that takes its loudness from that controller has no other way to be told the
            // note's level, which a note with no curve has from its velocity.
            SendChannelLevel(n, n.LevelAt(0), sentModWheel, sentExpression);

            foreach (var sink in _externalSinks) { try { sink.NoteOn(n.MidiOutChannel, n.Pitch, n.Velocity); } catch { } }

            // Pressure goes AFTER the note: MIDI defines it for a key that is down, and a
            // synthesizer may begin each note at no pressure. So it is sent here even when
            // the key was left at the same value.
            if (pressed)
            {
                sentPressure[PressureIndex(n.MidiOutChannel, n.Pitch)] = -1;
                SendPressure(_externalSinks, sentPressure, n.MidiOutChannel, n.Pitch, n.LevelAt(0));
            }
        }

        private static int PressureIndex(int channel, int pitch)
            => Math.Clamp(channel, 0, Midi.MidiChannelRouting.SoundingChannelCount - 1) * 128 + Math.Clamp(pitch, 0, 127);

        /// <summary>
        /// True when a note still sounding holds <paramref name="pitch"/> on
        /// <paramref name="channel"/>. Staves that hold the same MIDI number sound
        /// on one channel (D281 ninth amendment), and a MIDI note-off ends every
        /// note of its key on its channel; so when two of them sound the same pitch
        /// at once, the note-off is sent only when the last of them ends, and the
        /// unison lasts as long as its longer note. With <paramref name="outside"/> the
        /// channels compared are those of MIDI out, where a note may have been passed to
        /// another voice's channel (D281 twelfth amendment).
        /// </summary>
        private static bool KeyStillHeld(List<ActiveNote> active, int channel, int pitch, bool outside)
        {
            for (int i = 0; i < active.Count; i++)
            {
                var ev = active[i].Ev;
                if ((outside ? ev.MidiOutChannel : ev.Channel) == channel && ev.Pitch == pitch) return true;
            }
            return false;
        }

        /// <summary>
        /// True when the note at <paramref name="index"/> is the one its sounding channel's
        /// mod wheel, or Expression, follows: the note struck last among those still sounding
        /// there that send their level as the same controller. A channel has one mod wheel and
        /// one Expression, so its notes cannot each have their own level. The notes stand in
        /// <paramref name="active"/> in the order they were struck.
        /// </summary>
        private static bool SetsItsChannelValue(List<ActiveNote> active, int index)
        {
            int channel = active[index].Ev.MidiOutChannel;
            var message = active[index].Ev.Aftertouch.Message;
            for (int i = index + 1; i < active.Count; i++)
                if (active[i].Ev.MidiOutChannel == channel && active[i].Ev.Aftertouch.Message == message)
                    return false;
            return true;
        }

        // The destinations note events are sent to (ruling D281): any of the
        // soundfont engine and the MIDI output, chosen at playback start from
        // the composition's two output toggles. Empty is legal — "neither" —
        // and plays silently while the clock still runs. The destinations outside the
        // program are held apart, because an aftertouch curve goes to them in another
        // form (D136 second amendment).
        private readonly IPlaybackNoteSink[] _engineSinks;
        private readonly IExternalNoteSink[] _externalSinks;
        private readonly NoteEvent[] _notes;            // sorted by Start
        private readonly int _startNoteIndex;           // first note with Start >= startTicks
        private readonly double _startTicks;
        private readonly long _endTick;
        private readonly double _baseMsPerTick;
        private readonly double _baseTempoBpm;
        private readonly double _ticksPerQuarter;
        private readonly double[]? _tempoMap;           // curve Y samples on the fixed 40..208 BPM lane range, null = constant rate
        private readonly double _tempoMapStepTicks;
        private readonly int _velocityCeiling;          // the velocity a note carrying an aftertouch curve is struck at on the soundfont engine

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
            sinks ??= Array.Empty<IPlaybackNoteSink>();
            _externalSinks = sinks.OfType<IExternalNoteSink>().ToArray();
            _engineSinks = sinks.Where(s => s is not IExternalNoteSink).ToArray();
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

        // A scheduler that plays the same stretch, one look ahead before this one (ruling D612).
        private PlaybackNoteScheduler? _ahead;
        private Action<bool>? _aheadEnded;

        // In that scheduler: the destination, and the frames of its look ahead not yet worked
        // through. Set once they are.
        private ILookAhead? _lookAhead;
        private int _framesToWorkThrough;
        private readonly ManualResetEventSlim _workedThrough = new(false);

        // How finely the notes of the look ahead are placed while it is worked through: 1.5 ms.
        private const int WorkThroughFrames = 64;

        /// <summary>
        /// A scheduler over the same stretch, tempo and level ceiling as this one, not started,
        /// that sends other notes to other destinations.
        /// </summary>
        public PlaybackNoteScheduler Alongside(IPlaybackNoteSink[] sinks, NoteEvent[] notesSortedByStart)
        {
            int start = 0;
            while (start < notesSortedByStart.Length && notesSortedByStart[start].Start < _startTicks) start++;
            return new PlaybackNoteScheduler(sinks, notesSortedByStart, start, _startTicks, _endTick,
                _baseMsPerTick, _baseTempoBpm, _ticksPerQuarter, _tempoMap, _tempoMapStepTicks, _velocityCeiling);
        }

        /// <summary>
        /// Has <paramref name="ahead"/> start and stop with this scheduler, and send its notes one
        /// look ahead of <paramref name="destination"/> before this one does (ruling D612). At
        /// the start it sends the notes of the first look ahead at once, each in its place, while
        /// the destination works through that stretch, silent, as fast as it can. Then both
        /// clocks run. So the first note is not waited for. Call before <see cref="Start"/>.
        /// </summary>
        /// <param name="ended">Called once, by <see cref="Stop"/>, on its thread: true when
        /// playback was stopped before its end.</param>
        public void SetAhead(PlaybackNoteScheduler ahead, ILookAhead destination, Action<bool> ended)
        {
            if (_thread != null || ahead == null) return;
            _ahead = ahead;
            _aheadEnded = ended;
            ahead._lookAhead = destination;
            ahead._framesToWorkThrough = destination.LookAheadFrames;
        }

        /// <summary>Has the destination work through up to <paramref name="frames"/> of what is
        /// left of its look ahead; the last of them lets both clocks run.</summary>
        private void WorkThrough(int frames)
        {
            if (_framesToWorkThrough <= 0) return;
            frames = Math.Min(frames, _framesToWorkThrough);
            try { _lookAhead!.WorkThrough(frames); } catch { }
            _framesToWorkThrough -= frames;
            if (_framesToWorkThrough > 0) return;
            try { _lookAhead!.EndLookAhead(); } catch { }
            _workedThrough.Set();
        }

        // The metronome click (ruling D315): where each click falls, whether it is the
        // accented first beat of its measure, and what sounds it. Fired from this
        // thread's own clock so the click and the notes cannot drift apart. Null = no click.
        private long[]? _clickTicks;
        private bool[]? _clickAccents;
        private Action<bool>? _clickSink;

        // The voices' mod wheel lanes (D281 fourteenth amendment), one per sounding channel.
        private ModWheelLane[] _modWheelLanes = Array.Empty<ModWheelLane>();
        private readonly bool[] _wheelFromLane = new bool[Midi.MidiChannelRouting.SoundingChannelCount];

        /// <summary>
        /// Gives this run the voices' mod wheel lanes, sent to the destinations outside the
        /// program as the mod wheel. Where two lanes go out on one channel, the first is kept.
        /// The notes of a channel a lane moves do not move its wheel. Call before
        /// <see cref="Start"/>.
        /// </summary>
        public void SetModWheelLanes(IEnumerable<ModWheelLane> lanes)
        {
            if (_thread != null || lanes == null) return;
            var kept = new List<ModWheelLane>();
            foreach (var lane in lanes)
            {
                if (lane == null || lane.Values.Length == 0) continue;
                int ch = Math.Clamp(lane.Channel, 0, Midi.MidiChannelRouting.SoundingChannelCount - 1);
                if (_wheelFromLane[ch]) continue;
                _wheelFromLane[ch] = true;
                kept.Add(lane with { Channel = ch });
            }
            _modWheelLanes = kept.ToArray();
        }

        private bool WheelFromALane(int channel)
            => _wheelFromLane[Math.Clamp(channel, 0, Midi.MidiChannelRouting.SoundingChannelCount - 1)];

        /// <summary>Moves each lane's wheel to where its curve stands at <paramref name="ticks"/>.</summary>
        private void SendModWheelLanes(int[] sentModWheel, long ticks)
        {
            foreach (var lane in _modWheelLanes)
                SendModWheel(sentModWheel, lane.Channel, lane.ValueAt(ticks));
        }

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
            _ahead?.Start();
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
            _ahead?.Stop();
            try { _thread?.Join(250); } catch { /* never block shutdown */ }
            var ended = _aheadEnded;
            _aheadEnded = null;
            ended?.Invoke(!_finished);
        }

        private void Run()
        {
            bool periodSet = false;
            try { periodSet = TimeBeginPeriod(1) == 0; } catch { }

            var active = new List<ActiveNote>(16);
            // The last pressure byte per sounding channel and key, and the last mod wheel and
            // Expression values a note sent per sounding channel (-1: none sent yet, so the
            // first note always sends).
            var sentPressure = new int[Midi.MidiChannelRouting.SoundingChannelCount * 128];
            var sentPressureOutside = new int[Midi.MidiChannelRouting.SoundingChannelCount * 128];
            var sentModWheel = new int[Midi.MidiChannelRouting.SoundingChannelCount];
            Array.Fill(sentModWheel, -1);
            var sentExpression = new int[Midi.MidiChannelRouting.SoundingChannelCount];
            Array.Fill(sentExpression, -1);
            try
            {
                if (_externalSinks.Length > 0)
                {
                    SendExpressions(sentExpression);
                    // The lanes' wheels stand where their curves do before any note sounds.
                    SendModWheelLanes(sentModWheel, (long)_startTicks);
                }
                int nextOn = _startNoteIndex;
                double ticks = _startTicks;

                var clickTicks = _clickTicks;
                var clickAccents = _clickAccents;
                var clickSink = _clickSink;
                int nextClick = 0;
                if (clickTicks != null)
                    while (nextClick < clickTicks.Length && clickTicks[nextClick] < (long)_startTicks) nextClick++;

                // The destination that looks ahead has its first notes before this clock runs. It
                // takes some milliseconds; a plugin that hangs does not hold the rest for ever.
                _ahead?._workedThrough.Wait(2000);

                var watch = Stopwatch.StartNew();
                double lastMs = 0;
                double workedThroughMs = 0;

                while (!_stopRequested)
                {
                    double nowMs = workedThroughMs + (_framesToWorkThrough > 0 ? 0 : watch.Elapsed.TotalMilliseconds);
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
                            if (!KeyStillHeld(active, n.Channel, n.Pitch, outside: false))
                                foreach (var sink in _engineSinks) { try { sink.NoteOff(n.Channel, n.Pitch); } catch { } }
                            if (!KeyStillHeld(active, n.MidiOutChannel, n.Pitch, outside: true))
                                foreach (var sink in _externalSinks) { try { sink.NoteOff(n.MidiOutChannel, n.Pitch); } catch { } }
                        }
                    }

                    // The lanes' wheels move before the notes that start now, so a note
                    // begins at the wheel's value at its start.
                    if (_externalSinks.Length > 0 && _modWheelLanes.Length > 0)
                        SendModWheelLanes(sentModWheel, cur);

                    while (nextOn < _notes.Length && _notes[nextOn].Start <= cur)
                    {
                        var n = _notes[nextOn];
                        nextOn++;

                        StrikeOnEngine(n, sentPressure);
                        StrikeOutside(n, sentPressureOutside, sentModWheel, sentExpression);

                        active.Add(new ActiveNote(n));
                        _firedNoteCount = nextOn;
                    }

                    // Walk each sounding curve to where it now stands. Sending only on
                    // a change is the whole rate limit this needs: a curve passes
                    // through at most 128 distinct pressure values however long it is.
                    for (int i = 0; i < active.Count; i++)
                    {
                        var a = active[i];
                        bool setsItsChannelValue = _externalSinks.Length > 0
                            && a.Ev.Aftertouch.IsOneValuePerChannel
                            && SetsItsChannelValue(active, i);
                        if (a.Ev.Curve == null && !setsItsChannelValue) continue;

                        long offset = cur - a.Ev.Start;
                        if (offset < 0) continue;

                        int level = a.Ev.LevelAt((ulong)offset);
                        if (setsItsChannelValue)
                            SendChannelLevel(a.Ev, level, sentModWheel, sentExpression);
                        if (a.Ev.Curve == null) continue;

                        if (_engineSinks.Length > 0)
                            SendPressure(_engineSinks, sentPressure, a.Ev.Channel, a.Ev.Pitch,
                                AftertouchLevels.PressureByte(level, _velocityCeiling));
                        if (_externalSinks.Length > 0 && a.Ev.Aftertouch.Message == AftertouchMessage.KeyPressure)
                            SendPressure(_externalSinks, sentPressureOutside, a.Ev.MidiOutChannel, a.Ev.Pitch, level);
                    }

                    Interlocked.Exchange(ref _currentTicksBits, BitConverter.DoubleToInt64Bits(ticks));
                    Interlocked.Exchange(ref _instantBpmBits, BitConverter.DoubleToInt64Bits(bpm));

                    if (cur >= _endTick) { _finished = true; break; }

                    if (_framesToWorkThrough > 0)
                    {
                        workedThroughMs += Math.Min(WorkThroughFrames, _framesToWorkThrough) * 1000.0 / _lookAhead!.FramesPerSecond;
                        WorkThrough(WorkThroughFrames);
                        watch.Restart();
                        continue;
                    }

                    Thread.Sleep(1);
                }
            }
            finally
            {
                // A piece shorter than the look ahead, or one stopped within it.
                while (_framesToWorkThrough > 0) WorkThrough(PluginInstrumentOutput.BlockFrames);

                for (int i = 0; i < active.Count; i++)
                {
                    var ev = active[i].Ev;
                    foreach (var sink in _engineSinks) { try { sink.NoteOff(ev.Channel, ev.Pitch); } catch { } }
                    foreach (var sink in _externalSinks) { try { sink.NoteOff(ev.MidiOutChannel, ev.Pitch); } catch { } }
                }

                // Playback is over: leave every key at rest, so a later playback that
                // starts before this scheduler's state is rebuilt cannot inherit a
                // pressure value from it. A mod wheel is left where the last note put it:
                // its place at rest belongs to the instrument, and this program does not
                // know it.
                for (int idx = 0; idx < sentPressure.Length; idx++)
                {
                    SendPressure(_engineSinks, sentPressure, idx / 128, idx % 128, 0);
                    SendPressure(_externalSinks, sentPressureOutside, idx / 128, idx % 128, 0);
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

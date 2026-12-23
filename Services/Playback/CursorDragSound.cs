using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Midi;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Sounds the notes one drag of the cursor crosses, on the destinations playback would
    /// sound them on (D585 first amendment, his report 2026-12-23: with Kontakt open the drag
    /// played the program's own voices). <see cref="CursorDragAudition"/> finds the notes;
    /// this sends them.
    ///
    /// <para>A destination outside the program is sent what playback sends it, so a note
    /// sounds there as it does in playback: a note its own instrument does not have goes to
    /// one that does, and the channel's Expression and mod wheel are set before the note is
    /// struck (D281 tenth to fourteenth amendments). A drag does not follow a note's
    /// aftertouch: the note stands at the level it begins at.</para>
    ///
    /// <para>One of these is made for each drag, so a drag ends its notes on the destinations
    /// it began them on. UI thread only.</para>
    /// </summary>
    internal sealed class CursorDragSound
    {
        private readonly IPlaybackNoteSink[] _engineSinks;
        private readonly IExternalNoteSink[] _externalSinks;
        private readonly Dictionary<(int Channel, int Pitch, long Start), PlaybackNoteScheduler.NoteEvent> _notes = new();
        private readonly Dictionary<(int Channel, int Pitch, long Start), PlaybackNoteScheduler.NoteEvent> _held = new();
        private readonly Dictionary<int, PlaybackNoteScheduler.ModWheelLane> _laneOf = new();
        private readonly Dictionary<int, int> _sentModWheel = new();
        private readonly Dictionary<int, int> _sentExpression = new();

        /// <param name="sinks">The destinations in effect; none sounds nothing.</param>
        /// <param name="joinedNotes">The notes the drag is measured against (<see cref="CursorDragAudition.JoinTiedNotes"/>).</param>
        /// <param name="composition">The piece, or null for an asset, which has no staves.</param>
        /// <param name="passing">Finds the instrument of a note outside its own one's range; null passes none.</param>
        /// <param name="modWheelLanes">The voices' mod wheel lanes; where two go out on one channel, the first is kept.</param>
        public CursorDragSound(
            IReadOnlyCollection<IPlaybackNoteSink> sinks,
            IReadOnlyList<ZyNote> joinedNotes,
            Composition? composition,
            OutOfRangeNotePassing? passing = null,
            IEnumerable<PlaybackNoteScheduler.ModWheelLane>? modWheelLanes = null)
        {
            Sinks = sinks;
            _externalSinks = sinks.OfType<IExternalNoteSink>().ToArray();
            _engineSinks = sinks.Where(s => s is not IExternalNoteSink).ToArray();
            foreach (var lane in modWheelLanes ?? Enumerable.Empty<PlaybackNoteScheduler.ModWheelLane>())
                _laneOf.TryAdd(lane.Channel, lane);

            var soundingChannels = composition == null ? null : StaffMidiNumbers.SoundingChannels(composition);
            var keys = new List<(int Channel, int Pitch, long Start)>(joinedNotes.Count);
            var events = new List<PlaybackNoteScheduler.NoteEvent>(joinedNotes.Count);
            foreach (var note in joinedNotes)
            {
                int soundingChannel;
                if (soundingChannels == null)
                    soundingChannel = StaffMidiNumbers.SoundingChannelOf(null, note.Channel);
                else if (!soundingChannels.TryGetValue(note.Channel, out soundingChannel))
                    continue;   // a staff with no MIDI number does not sound

                var voice = composition?.GetChannelMetadata(note.Channel);
                long start = unchecked((long)note.AbsoluteStartTime);
                keys.Add((note.Channel, note.MidiNoteNum, start));
                events.Add(new PlaybackNoteScheduler.NoteEvent(
                    note.MidiNoteNum, soundingChannel, Math.Clamp(note.Velocity, 1, 127),
                    start, start + unchecked((long)(note.MetricChronons ?? 0)),
                    aftertouch: voice?.Aftertouch, expression: voice?.Expression));
            }

            var sent = events.ToArray();
            if (passing != null) PlaybackNoteScheduler.PassOutOfRangeNotes(sent, passing);
            for (int i = 0; i < sent.Length; i++) _notes.TryAdd(keys[i], sent[i]);
        }

        /// <summary>The destinations this drag sounds on.</summary>
        public IReadOnlyCollection<IPlaybackNoteSink> Sinks { get; }

        /// <summary>Moves each lane's mod wheel to where its curve stands at the cursor.</summary>
        public void MoveWheelsTo(long chronon)
        {
            if (_externalSinks.Length == 0) return;
            foreach (var (channel, lane) in _laneOf)
                SendModWheel(channel, lane.ValueAt(chronon));
        }

        /// <summary>Begins the note of an attack step.</summary>
        public void Strike(in CursorDragAudition.Step step)
        {
            var key = (step.Channel, step.Pitch, step.Start);
            if (!_notes.TryGetValue(key, out var n) || !_held.TryAdd(key, n)) return;

            foreach (var sink in _engineSinks) sink.NoteOn(n.Channel, n.Pitch, n.Velocity);
            if (_externalSinks.Length == 0) return;
            SendChannelLevel(n);
            foreach (var sink in _externalSinks) sink.NoteOn(n.MidiOutChannel, n.Pitch, n.Velocity);
        }

        /// <summary>Ends the note of a release step.</summary>
        public void Release(in CursorDragAudition.Step step) => End((step.Channel, step.Pitch, step.Start));

        /// <summary>Ends every note this drag has sounding.</summary>
        public void Silence()
        {
            foreach (var key in _held.Keys.ToList()) End(key);
        }

        // A MIDI note-off ends every note of its key on its channel, so where two notes hold
        // one key the note-off goes out when the last of them ends, as in playback.
        private void End((int Channel, int Pitch, long Start) key)
        {
            if (!_held.Remove(key, out var n)) return;
            if (!_held.Values.Any(h => h.Channel == n.Channel && h.Pitch == n.Pitch))
                foreach (var sink in _engineSinks) sink.NoteOff(n.Channel, n.Pitch);
            if (!_held.Values.Any(h => h.MidiOutChannel == n.MidiOutChannel && h.Pitch == n.Pitch))
                foreach (var sink in _externalSinks) sink.NoteOff(n.MidiOutChannel, n.Pitch);
        }

        // The channel is set before the note, so the note begins at its level. An instrument
        // that takes its loudness from the wheel or Expression has no other way to be told it.
        private void SendChannelLevel(in PlaybackNoteScheduler.NoteEvent n)
        {
            int level = n.LevelAt(0);
            SendExpression(n.MidiOutChannel, n.Aftertouch.Message == AftertouchMessage.Expression
                ? ChannelAftertouch.InProportion(level, n.Expression)
                : n.Expression);
            if (n.Aftertouch.Message == AftertouchMessage.ModWheel && !_laneOf.ContainsKey(n.MidiOutChannel))
                SendModWheel(n.MidiOutChannel, n.Aftertouch.ModWheelValueOf(level));
        }

        private void SendModWheel(int channel, int value)
        {
            if (_sentModWheel.TryGetValue(channel, out int sent) && sent == value) return;
            _sentModWheel[channel] = value;
            foreach (var sink in _externalSinks) sink.ModWheel(channel, value);
        }

        private void SendExpression(int channel, int value)
        {
            if (_sentExpression.TryGetValue(channel, out int sent) && sent == value) return;
            _sentExpression[channel] = value;
            foreach (var sink in _externalSinks) sink.Expression(channel, value);
        }
    }
}

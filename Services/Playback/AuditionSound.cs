using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Services.Midi;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Sounds single notes outside playback, on the destinations playback would sound them on
    /// (D585 first and second amendments, his report 2026-12-23: with Kontakt open the cursor's
    /// drag played the program's own voices). Used for the notes a drag of the cursor crosses,
    /// for a note clicked, dragged, stepped to or placed in the note lane, and for the voicing
    /// under the pointer in the Harmonic Flow Analysis window.
    ///
    /// <para>A destination outside the program is sent what playback sends it, so a note
    /// sounds there as it does in playback: a note its own instrument does not have goes to
    /// one that does, and the channel's Expression and mod wheel are set before the note is
    /// struck (D281 tenth to fourteenth amendments). A note's aftertouch is not followed: it
    /// stands at the level it begins at.</para>
    ///
    /// <para>One of these is made for each gesture (a drag, a click), so the gesture ends its
    /// notes on the destinations it began them on. UI thread only.</para>
    /// </summary>
    internal sealed class AuditionSound
    {
        private readonly IPlaybackNoteSink[] _engineSinks;
        private readonly IExternalNoteSink[] _externalSinks;
        private readonly Composition? _piece;
        private readonly OutOfRangeNotePassing? _passing;
        private readonly MidiInstrumentSettings _instrumentSettings;
        private readonly int _unnumberedStaffSoundsOn;
        private readonly IReadOnlyDictionary<int, int>? _soundingChannels;
        private readonly Dictionary<int, ChannelMetadata> _voiceOn = new();
        private readonly Dictionary<int, IPiecewiseMeteredCurve> _wheelCurveOn = new();
        private readonly Dictionary<(int Channel, int Pitch, long Start), PlaybackNoteScheduler.NoteEvent> _held = new();
        private readonly Dictionary<int, int> _sentModWheel = new();
        private readonly Dictionary<int, int> _sentExpression = new();

        /// <param name="sinks">The destinations in effect; none sounds nothing.</param>
        /// <param name="piece">The composition whose staves the notes stand on, or null for an asset, which has no staves.</param>
        /// <param name="passing">Finds the instrument of a note outside its own one's range; null passes none.</param>
        /// <param name="unnumberedStaffSoundsOn">The sounding channel for a staff with no MIDI number; -1 sounds nothing.</param>
        /// <param name="instrumentSettings">How the instrument on each MIDI number is played; null sets nothing.</param>
        public AuditionSound(
            IReadOnlyCollection<IPlaybackNoteSink> sinks,
            Composition? piece,
            OutOfRangeNotePassing? passing = null,
            int unnumberedStaffSoundsOn = -1,
            MidiInstrumentSettings? instrumentSettings = null)
        {
            _instrumentSettings = instrumentSettings ?? new MidiInstrumentSettings();
            Sinks = sinks;
            _externalSinks = sinks.OfType<IExternalNoteSink>().ToArray();
            _engineSinks = sinks.Where(s => s is not IExternalNoteSink).ToArray();
            _piece = piece;
            _passing = passing;
            _unnumberedStaffSoundsOn = unnumberedStaffSoundsOn;
            if (piece == null) return;

            _soundingChannels = StaffMidiNumbers.SoundingChannels(piece);
            if (_externalSinks.Length == 0) return;
            foreach (var (voice, channel) in _soundingChannels)
                if (piece.GetChannelMetadata(voice) is { } metadata)
                    _voiceOn.TryAdd(channel, metadata);
            foreach (var (channel, curve) in ModWheelCurveSampler.CurvesByChannel(piece))
                _wheelCurveOn.TryAdd(channel, curve);
        }

        /// <summary>
        /// The sound of one gesture on the outputs in effect now.
        /// </summary>
        /// <param name="open">The composition whose output buttons hold, as for Play; null when none is open.</param>
        /// <param name="piece">The composition the notes stand on; null for an asset.</param>
        /// <param name="player">The soundfont engine.</param>
        /// <param name="unnumberedStaffSoundsOn">The sounding channel for a staff with no MIDI number; -1 sounds nothing.</param>
        public static AuditionSound OnOutputsInEffect(
            Composition? open, Composition? piece, SoundfontPlayer? player, int unnumberedStaffSoundsOn = -1)
        {
            var sinks = PlaybackOutputs.SinksInEffect(open, player);
            if (player != null && sinks.Contains(player)) player.Start();
            // The plugin sounds through the player's output, which the gesture starts
            // (PlaybackOutputs.SinksInEffect). MIDI out and the plugin are both instruments
            // outside the program (D611).
            var passing = OutOfRangeNotePassing.For(sinks);
            return new AuditionSound(sinks, piece,
                passing,
                unnumberedStaffSoundsOn,
                passing != null ? MidiInstrumentSettings.Load() : null);
        }

        /// <summary>The destinations this gesture sounds on.</summary>
        public IReadOnlyCollection<IPlaybackNoteSink> Sinks { get; }

        /// <summary>Moves the mod wheel of each voice that has a mod wheel lane to where its curve stands at the cursor.</summary>
        public void MoveWheelsTo(long chronon)
        {
            foreach (var channel in _wheelCurveOn.Keys) MoveWheelTo(channel, chronon);
        }

        /// <summary>Begins a note of the voice on <paramref name="channel"/>; one already sounding is left as it is.</summary>
        public void Strike(int channel, int pitch, int velocity, long start)
        {
            int own = SoundingChannelOf(channel);
            if (own < 0) return;

            int outside = _passing?.ChannelFor(own, pitch) ?? own;
            var voice = _piece?.GetChannelMetadata(channel);
            var aftertouch = _instrumentSettings.AftertouchInForce(voice, own);
            // A passed note takes the settings of the instrument that sounds it, as in playback.
            if (outside != own)
            {
                var voiceThere = _voiceOn.GetValueOrDefault(outside);
                if (voiceThere != null || _instrumentSettings.Of(outside + 1).Aftertouch != null)
                    aftertouch = _instrumentSettings.AftertouchInForce(voiceThere, outside);
                voice = voiceThere ?? voice;
            }
            var n = new PlaybackNoteScheduler.NoteEvent(pitch, own, Math.Clamp(velocity, 1, 127), start, start,
                aftertouch: aftertouch, midiOutChannel: outside, expression: voice?.Expression);
            if (!_held.TryAdd((channel, pitch, start), n)) return;

            foreach (var sink in _engineSinks) sink.NoteOn(n.Channel, n.Pitch, n.Velocity);
            if (_externalSinks.Length == 0) return;
            SendChannelLevel(n);
            foreach (var sink in _externalSinks) sink.NoteOn(n.MidiOutChannel, n.Pitch, n.Velocity);
        }

        /// <summary>
        /// Ends a note begun by <see cref="Strike"/> with the same channel, pitch and start. A
        /// MIDI note-off ends every note of its key on its channel, so where two notes hold one
        /// key the note-off goes out when the last of them ends, as in playback.
        /// </summary>
        public void Release(int channel, int pitch, long start)
        {
            if (!_held.Remove((channel, pitch, start), out var n)) return;
            if (!_held.Values.Any(h => h.Channel == n.Channel && h.Pitch == n.Pitch))
                foreach (var sink in _engineSinks) sink.NoteOff(n.Channel, n.Pitch);
            if (!_held.Values.Any(h => h.MidiOutChannel == n.MidiOutChannel && h.Pitch == n.Pitch))
                foreach (var sink in _externalSinks) sink.NoteOff(n.MidiOutChannel, n.Pitch);
        }

        /// <summary>Ends every note this gesture has sounding.</summary>
        public void Silence()
        {
            foreach (var (channel, pitch, start) in _held.Keys.ToList()) Release(channel, pitch, start);
        }

        private int SoundingChannelOf(int channel)
            => _soundingChannels == null ? StaffMidiNumbers.SoundingChannelOf(null, channel)
                : _soundingChannels.TryGetValue(channel, out int sounding) ? sounding
                : _unnumberedStaffSoundsOn;

        // The channel is set before the note, so the note begins at its level. An instrument
        // that takes its loudness from the wheel or Expression has no other way to be told it.
        private void SendChannelLevel(in PlaybackNoteScheduler.NoteEvent n)
        {
            int channel = n.MidiOutChannel, level = n.LevelAt(0);
            SendExpression(channel, n.Aftertouch.Message == AftertouchMessage.Expression
                ? ChannelAftertouch.InProportion(level, n.Expression)
                : n.Expression);
            if (_wheelCurveOn.ContainsKey(channel))
            {
                if (!_sentModWheel.ContainsKey(channel)) MoveWheelTo(channel, n.Start);
            }
            else if (n.Aftertouch.Message == AftertouchMessage.ModWheel)
                SendModWheel(channel, n.Aftertouch.ModWheelValueOf(level));
            else if (_instrumentSettings.ModWheelPositionInForce(channel, n.Aftertouch) is { } position)
                SendModWheel(channel, position);
        }

        private void MoveWheelTo(int channel, long chronon)
        {
            if (ModWheelCurveSampler.ValueAt(_piece!, _wheelCurveOn[channel], (ulong)Math.Max(0, chronon)) is { } value)
                SendModWheel(channel, value);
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

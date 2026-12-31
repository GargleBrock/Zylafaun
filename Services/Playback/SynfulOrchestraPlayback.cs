using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Midi;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Playback through SynfulOrchestra, when it is the plugin of the Plugin output (ruling
    /// D612). SynfulOrchestra shapes the end of a note for the note that follows, so it must know
    /// its notes one second before they sound (his word, D610 first amendment: "the lookahead is
    /// essential"). It gets them from a clock of its own, one second ahead of the clock of
    /// everything else, and sounds each one second after it was sent. At the start it is sent the
    /// first second of notes at once and works through that second, silent, in some milliseconds,
    /// so nothing waits for it (D612 first amendment).
    ///
    /// <para>A note's level, its velocity or its aftertouch curve, goes to SynfulOrchestra as
    /// Expression, which is what sets its loudness while a note sounds. The settings kept for
    /// the MIDI numbers (note ranges, mod wheel positions) belong to the instruments played
    /// over MIDI out and are not used for it.</para>
    /// </summary>
    internal sealed class SynfulOrchestraPlayback
    {
        private static string? _lastAccount;

        private readonly PlaybackNoteScheduler.NoteEvent[] _notes;
        private readonly IReadOnlyDictionary<int, int> _channelOf;

        private SynfulOrchestraPlayback(PlaybackNoteScheduler.NoteEvent[] notes, IReadOnlyDictionary<int, int> channelOf)
            => (_notes, _channelOf) = (notes, channelOf);

        /// <summary>
        /// Takes SynfulOrchestra out of <paramref name="sinks"/> and gives it the instruments of
        /// <paramref name="piece"/>'s staves, to be played from a clock of its own
        /// (<see cref="Join"/>). Null when it is not among them, or when this version of it
        /// cannot be given them; it then stays where it is. UI thread.
        /// </summary>
        public static SynfulOrchestraPlayback? Take(
            List<IPlaybackNoteSink> sinks, IReadOnlyCollection<PlaybackNoteScheduler.NoteEvent> notes, Composition? piece)
        {
            var plugin = PluginInstrumentOutput.Instance;
            if (!plugin.IsSynfulOrchestra || !sinks.Contains(plugin)) return null;

            var (instruments, channelOf) = ChannelsOf(piece, notes.Select(n => (n.Channel, n.Pitch)));
            if (!plugin.GiveSynfulOrchestra(instruments, lookAhead: true, anew: true, piece?.VibratoEnabled ?? true, channelOf)) return null;
            sinks.Remove(plugin);
            return new SynfulOrchestraPlayback(
                notes.Where(n => channelOf.ContainsKey(n.Channel)).Select(n => ForSynful(n, channelOf[n.Channel])).ToArray(), channelOf);
        }

        /// <summary>A note as SynfulOrchestra is sent it: on the channel that plays its staff, its level as Expression.</summary>
        internal static PlaybackNoteScheduler.NoteEvent ForSynful(PlaybackNoteScheduler.NoteEvent n, int channel)
            => new(n.Pitch, channel, n.Velocity, n.Start, n.End, n.Curve,
                new ChannelAftertouch(AftertouchMessage.Expression), channel, n.Expression);

        /// <summary>
        /// Has SynfulOrchestra start and stop with <paramref name="scheduler"/>, one second ahead
        /// of it. Stopped before the end, SynfulOrchestra is silenced at once, with the second of
        /// music it already knows. Call before <paramref name="scheduler"/> is started.
        /// </summary>
        /// <param name="wheels">The voices' own mod wheel lanes; the mod wheel is its vibrato.</param>
        public void Join(PlaybackNoteScheduler scheduler, IEnumerable<PlaybackNoteScheduler.ModWheelLane> wheels)
        {
            var plugin = PluginInstrumentOutput.Instance;
            var ahead = scheduler.Alongside(new IPlaybackNoteSink[] { plugin }, _notes);
            ahead.SetModWheelLanes(wheels.Where(w => _channelOf.ContainsKey(w.Channel))
                .Select(w => w with { Channel = _channelOf[w.Channel] }).DistinctBy(w => w.Channel));
            plugin.PlaysAhead = true;
            plugin.BeginLookAhead();
            scheduler.SetAhead(ahead, plugin, endedEarly =>
            {
                plugin.PlaysAhead = false;
                if (endedEarly) plugin.SilenceSynfulOrchestra();
            });
        }

        /// <summary>
        /// Gives SynfulOrchestra the instruments of <paramref name="piece"/>'s staves with the
        /// look ahead off, for single notes sounded outside playback: nothing follows them, and
        /// they must sound at once. Nothing is done while playback has it. UI thread.
        /// </summary>
        public static void GiveForSingleNotes(Composition? piece)
        {
            var plugin = PluginInstrumentOutput.Instance;
            if (!plugin.IsSynfulOrchestra || plugin.PlaysAhead) return;
            var (instruments, channelOf) = ChannelsOf(piece, Array.Empty<(int, int)>());
            plugin.GiveSynfulOrchestra(instruments, lookAhead: false, anew: false, piece?.VibratoEnabled ?? true, channelOf);
        }

        /// <summary>
        /// The instrument for each sounding channel that has a staff, percussion left out.
        /// </summary>
        /// <param name="notes">The notes on each sounding channel, used where <paramref name="piece"/> is null.</param>
        internal static IReadOnlyDictionary<int, SynfulInstrument> InstrumentsOf(
            Composition? piece, IEnumerable<(int Channel, int Pitch)> notes)
            => new SortedDictionary<int, SynfulInstrument>(StavesOf(piece, notes).Where(s => s.Plays != null).ToDictionary(s => s.Channel, s => s.Plays!.Value));

        /// <summary>
        /// The instrument for each channel of SynfulOrchestra, and the channel that plays each
        /// sounding channel. The Inspector log says which staves have which, once for each new answer.
        /// </summary>
        internal static (IReadOnlyDictionary<int, SynfulInstrument> Instruments, IReadOnlyDictionary<int, int> ChannelOf) ChannelsOf(
            Composition? piece, IEnumerable<(int Channel, int Pitch)> notes)
        {
            var staves = StavesOf(piece, notes);
            var played = staves.Where(s => s.Plays != null).ToList();
            var channelOf = SynfulOrchestraInstruments.Channels(played.Select(s => (s.Channel, s.Plays!.Value, s.How != ByItsRange, s.Notes)).ToList());
            var instruments = new SortedDictionary<int, SynfulInstrument>();
            foreach (var staff in played)
                if (channelOf.TryGetValue(staff.Channel, out int channel)) instruments[channel] = staff.Plays!.Value;

            string line = "SynfulOrchestra by MIDI number: " + string.Join(", ", staves.Select(s =>
                $"{s.Channel + 1} {(string.IsNullOrWhiteSpace(s.Name) ? "" : $"\"{s.Name}\" ")}"
                + (s.Plays == null ? "silent (percussion)"
                    : !channelOf.TryGetValue(s.Channel, out int channel) ? "silent (it has no channel left)"
                    : $"{s.Plays.Value.Name} ({s.How}{(played.Any(o => o.Channel != s.Channel && channelOf.TryGetValue(o.Channel, out int other) && other == channel) ? ", its channel shared" : "")})")))
                + (piece is { VibratoEnabled: false } ? "; without vibrato" : "");
            if (staves.Count > 0 && line != _lastAccount) TraceLogger.LogInspectorEvent("Plugin", line);
            _lastAccount = line;
            return (instruments, channelOf);
        }

        /// <summary>A staff by its sounding channel: its name, what plays it (null for percussion), how that was found, and how many notes it has.</summary>
        private sealed record Staff(int Channel, string? Name, SynfulInstrument? Plays, string How, int Notes);

        private const string ByItsRange = "by its range";

        private static List<Staff> StavesOf(Composition? piece, IEnumerable<(int Channel, int Pitch)> notes)
        {
            var result = new List<Staff>();
            var staves = new Dictionary<int, (string? Instrument, string? Name, int? Program)>();
            if (piece != null)
            {
                var soundingChannels = StaffMidiNumbers.SoundingChannels(piece);
                foreach (var (staff, channel) in soundingChannels)
                {
                    var metadata = piece.GetChannelMetadata(staff);
                    staves.TryAdd(channel, (metadata?.Instrument?.Name, metadata?.Name,
                        metadata?.Parameters is { } parameters && parameters.TryGetValue("MidiProgram", out var program) && program is int number ? number : null));
                }
                notes = piece.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes()
                    .Where(n => soundingChannels.ContainsKey(n.Channel))
                    .Select(n => (soundingChannels[n.Channel], n.MidiNoteNum));
            }
            var onChannel = notes.GroupBy(n => n.Channel).ToDictionary(g => g.Key, g => (Lowest: g.Min(n => n.Pitch), Count: g.Count()));
            var score = SynfulOrchestraInstruments.Score(staves.Values.Select(s => (s.Name, s.Instrument)).ToList());

            foreach (int channel in staves.Keys.Union(onChannel.Keys).OrderBy(c => c))
            {
                // A staff with no notes yet: any string will do until it has some.
                var (lowestNote, count) = onChannel.GetValueOrDefault(channel, (60, 0));
                var (instrument, name, program) = staves.GetValueOrDefault(channel);
                if (channel % MidiChannelRouting.ChannelsPerPort == SynfulOrchestraInstruments.PercussionChannel
                    || SynfulOrchestraInstruments.IsPercussion(name, instrument))
                {
                    result.Add(new(channel, name, null, "", count));
                    continue;
                }
                string how = "by its name";
                if (SynfulOrchestraInstruments.Named(name, instrument, lowestNote, score) is not { } plays)
                {
                    plays = SynfulOrchestraInstruments.For(program, lowestNote, out bool isItsOwn);
                    how = isItsOwn ? "by its sound number" : ByItsRange;
                }
                if (piece is { VibratoEnabled: false }) plays = SynfulOrchestraInstruments.WithoutVibrato(plays);
                result.Add(new(channel, name, plays, how, count));
            }
            return result;
        }
    }
}

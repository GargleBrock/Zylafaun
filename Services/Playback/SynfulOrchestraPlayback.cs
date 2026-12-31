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
        // The MIDI channel of percussion, which SynfulOrchestra has no instruments for.
        private const int PercussionChannel = 9;

        private static string? _lastAccount;

        private readonly PlaybackNoteScheduler.NoteEvent[] _notes;

        private SynfulOrchestraPlayback(PlaybackNoteScheduler.NoteEvent[] notes) => _notes = notes;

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

            var instruments = InstrumentsOf(piece, notes.Select(n => (n.Channel, n.Pitch)));
            if (!plugin.GiveSynfulOrchestra(instruments, lookAhead: true, anew: true)) return null;
            sinks.Remove(plugin);
            return new SynfulOrchestraPlayback(notes.Where(n => instruments.ContainsKey(n.Channel)).Select(ForSynful).ToArray());
        }

        /// <summary>A note as SynfulOrchestra is sent it: on its own staff's channel, its level as Expression.</summary>
        internal static PlaybackNoteScheduler.NoteEvent ForSynful(PlaybackNoteScheduler.NoteEvent n)
            => new(n.Pitch, n.Channel, n.Velocity, n.Start, n.End, n.Curve,
                new ChannelAftertouch(AftertouchMessage.Expression), n.Channel, n.Expression);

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
            ahead.SetModWheelLanes(wheels);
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
            plugin.GiveSynfulOrchestra(InstrumentsOf(piece, Array.Empty<(int, int)>()), lookAhead: false, anew: false);
        }

        /// <summary>
        /// The instrument for each sounding channel, 0 to 15, that has a staff. The Inspector log
        /// says which staves have which, once for each new answer.
        /// </summary>
        /// <param name="notes">The notes on each sounding channel, used where <paramref name="piece"/> is null.</param>
        internal static IReadOnlyDictionary<int, SynfulInstrument> InstrumentsOf(
            Composition? piece, IEnumerable<(int Channel, int Pitch)> notes)
        {
            var result = new SortedDictionary<int, SynfulInstrument>();
            var programs = new Dictionary<int, int?>();
            if (piece != null)
            {
                var soundingChannels = StaffMidiNumbers.SoundingChannels(piece);
                foreach (var (staff, channel) in soundingChannels)
                    programs.TryAdd(channel, piece.GetChannelMetadata(staff)?.Parameters is { } parameters
                        && parameters.TryGetValue("MidiProgram", out var program) && program is int number ? number : null);
                notes = piece.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes()
                    .Where(n => soundingChannels.ContainsKey(n.Channel))
                    .Select(n => (soundingChannels[n.Channel], n.MidiNoteNum));
            }
            var lowest = notes.GroupBy(n => n.Channel).ToDictionary(g => g.Key, g => g.Min(n => n.Pitch));

            var account = new List<string>();
            foreach (int channel in programs.Keys.Union(lowest.Keys).OrderBy(c => c))
            {
                if (channel is < 0 or >= SynfulOrchestraInstruments.ChannelCount or PercussionChannel) continue;
                // A staff with no notes yet: any string will do until it has some.
                result[channel] = SynfulOrchestraInstruments.For(
                    programs.GetValueOrDefault(channel), lowest.GetValueOrDefault(channel, 60), out bool isItsOwn);
                account.Add($"{channel + 1} {result[channel].Name}{(isItsOwn ? "" : " (by its range)")}");
            }

            string line = "SynfulOrchestra by MIDI number: " + string.Join(", ", account);
            if (account.Count > 0 && line != _lastAccount) TraceLogger.LogInspectorEvent("Plugin", line);
            _lastAccount = line;
            return result;
        }
    }
}

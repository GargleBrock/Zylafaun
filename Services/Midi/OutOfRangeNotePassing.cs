using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Midi
{
    /// <summary>
    /// Finds the MIDI out channel of each note (D281 twelfth amendment). A note goes to its own
    /// voice's instrument when that instrument has the note. When it does not, the note is
    /// passed to an instrument that does, so that it is heard.
    ///
    /// <para>Among several instruments that have the note, the one whose range lies nearest the
    /// voice's own is taken: the middles of the two ranges are compared, and the lower MIDI
    /// number decides between two equally near. Only a number with a range set here is passed a
    /// note, because nothing is known of the others.</para>
    ///
    /// <para>The sounding channels are a staff's MIDI number less one, 0 to 47
    /// (<see cref="MidiChannelRouting"/>).</para>
    /// </summary>
    public sealed class OutOfRangeNotePassing
    {
        private readonly MidiNoteRanges _ranges;
        private readonly Func<int, bool> _isHeard;

        /// <param name="ranges">The instruments' ranges.</param>
        /// <param name="isHeard">True for a sounding channel whose MIDI out port has an open
        /// device; a note is never passed to one that has none. Null: all have.</param>
        public OutOfRangeNotePassing(MidiNoteRanges ranges, Func<int, bool>? isHeard = null)
        {
            _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
            _isHeard = isHeard ?? (_ => true);
        }

        /// <summary>
        /// The passing in force now, with this computer's ranges, for the destinations in <paramref name="sinks"/>, or null when
        /// none of them is an instrument outside the program (D611). An instrument is heard on
        /// a sounding channel when MIDI out is among them and that channel's port has an open
        /// device, or when the plugin is among them and has that channel.
        /// </summary>
        public static OutOfRangeNotePassing? For(IReadOnlyCollection<Playback.IPlaybackNoteSink> sinks)
        {
            // The ranges kept for the MIDI numbers are not SynfulOrchestra's, which is given an
            // instrument that fits each staff (D612).
            bool synful = Playback.PluginInstrumentOutput.Instance.IsSynfulOrchestra;
            bool plugin = !synful && sinks.Contains(Playback.PluginInstrumentOutput.Instance);
            if (!sinks.Any(sink => sink is Playback.IExternalNoteSink && !(synful && sink is Playback.PluginInstrumentOutput))) return null;

            bool midiOut = sinks.Contains(MidiOutputService.Instance);
            return new(MidiNoteRanges.Load(),
                channel => (midiOut && MidiChannelRouting.DestinationOf(channel) is { } to
                                && MidiOutputService.Instance.IsPortOpen(to.PortIndex))
                           || (plugin && Playback.PluginInstrumentOutput.PluginChannelOf(channel) != null));
        }

        /// <summary>
        /// The sounding channel the note <paramref name="pitch"/> of a voice on
        /// <paramref name="soundingChannel"/> goes to over MIDI out. It is the voice's own when
        /// its instrument has the note, when no range is set for it, and when no instrument has
        /// the note.
        /// </summary>
        public int ChannelFor(int soundingChannel, int pitch)
        {
            if (_ranges.Of(soundingChannel + 1) is not { } own || own.Holds(pitch))
                return soundingChannel;

            int nearest = soundingChannel;
            int nearestDistance = int.MaxValue;
            foreach (var (number, range) in _ranges.ByNumber)
            {
                int channel = number - 1;
                if (channel == soundingChannel || !range.Holds(pitch) || !_isHeard(channel)) continue;
                // Twice the distance between the two middles, which keeps it a whole number.
                int distance = Math.Abs(range.Lowest + range.Highest - own.Lowest - own.Highest);
                if (distance >= nearestDistance) continue;
                nearest = channel;
                nearestDistance = distance;
            }
            return nearest;
        }

        /// <summary>True when the voice's own instrument does not have the note.</summary>
        public bool IsOutOfRange(int soundingChannel, int pitch)
            => _ranges.Of(soundingChannel + 1) is { } own && !own.Holds(pitch);

        /// <summary>
        /// One line for the Inspector log on the notes outside their own instrument's range:
        /// how many went from which MIDI number to which, and how many no instrument has. Null
        /// when every note is within its range.
        /// </summary>
        public string? Account(IEnumerable<(int SoundingChannel, int Pitch)> notes)
        {
            var outside = notes.Where(n => IsOutOfRange(n.SoundingChannel, n.Pitch))
                .Select(n => (From: n.SoundingChannel + 1, To: ChannelFor(n.SoundingChannel, n.Pitch) + 1, n.Pitch))
                .ToList();
            if (outside.Count == 0) return null;

            var parts = outside.Where(n => n.To != n.From)
                .GroupBy(n => (n.From, n.To)).OrderBy(g => g.Key)
                .Select(g => $"{g.Count()} from MIDI number {g.Key.From} to {g.Key.To}").ToList();
            parts.AddRange(outside.Where(n => n.To == n.From)
                .GroupBy(n => n.From).OrderBy(g => g.Key)
                .Select(g => $"{g.Count()} of MIDI number {g.Key} that no instrument has (notes {string.Join(", ", g.Select(n => n.Pitch).Distinct().OrderBy(p => p))})"));
            return "Notes outside their instrument's range: " + string.Join("; ", parts);
        }
    }
}

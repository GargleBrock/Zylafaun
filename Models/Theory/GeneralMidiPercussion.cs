using System.Collections.Generic;

namespace Zylafaun.Models.Theory
{
    /// <summary>
    /// The General MIDI percussion key map: which instrument each MIDI note number
    /// names on a drum-map channel. This is the published GM1 assignment for notes
    /// 35–81; notes outside that span carry no GM instrument.
    /// <para>A drum map is exactly this kind of table — a note number standing for an
    /// instrument rather than a pitch — so a rhythm written as pitches can be read as
    /// instruments once a map is applied. GM is the default map; a composition may
    /// later carry its own.</para>
    /// </summary>
    public static class GeneralMidiPercussion
    {
        /// <summary>Lowest MIDI note the GM percussion map names.</summary>
        public const int LowestMappedNote = 35;

        /// <summary>Highest MIDI note the GM percussion map names.</summary>
        public const int HighestMappedNote = 81;

        private static readonly string[] Names =
        {
            "Acoustic Bass Drum", "Bass Drum 1", "Side Stick", "Acoustic Snare",
            "Hand Clap", "Electric Snare", "Low Floor Tom", "Closed Hi-Hat",
            "High Floor Tom", "Pedal Hi-Hat", "Low Tom", "Open Hi-Hat",
            "Low-Mid Tom", "Hi-Mid Tom", "Crash Cymbal 1", "High Tom",
            "Ride Cymbal 1", "Chinese Cymbal", "Ride Bell", "Tambourine",
            "Splash Cymbal", "Cowbell", "Crash Cymbal 2", "Vibraslap",
            "Ride Cymbal 2", "Hi Bongo", "Low Bongo", "Mute Hi Conga",
            "Open Hi Conga", "Low Conga", "High Timbale", "Low Timbale",
            "High Agogo", "Low Agogo", "Cabasa", "Maracas",
            "Short Whistle", "Long Whistle", "Short Guiro", "Long Guiro",
            "Claves", "Hi Wood Block", "Low Wood Block", "Mute Cuica",
            "Open Cuica", "Mute Triangle", "Open Triangle"
        };

        /// <summary>
        /// The GM instrument this note number names, or null when the note falls
        /// outside the mapped span.
        /// </summary>
        public static string? NameFor(int midiNote) =>
            midiNote >= LowestMappedNote && midiNote <= HighestMappedNote
                ? Names[midiNote - LowestMappedNote]
                : null;

        /// <summary>Every mapped note number with its instrument, low to high.</summary>
        public static IEnumerable<(int MidiNote, string Name)> All()
        {
            for (int n = LowestMappedNote; n <= HighestMappedNote; n++)
                yield return (n, Names[n - LowestMappedNote]);
        }
    }
}

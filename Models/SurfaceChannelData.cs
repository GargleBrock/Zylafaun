using System.Windows.Media;
using Zylafaun.Models.Theory;

namespace Zylafaun.Models
{
    /// <summary>
    /// Data structure representing a surface channel configuration
    /// </summary>
    public class SurfaceChannelData
    {
        public string ChannelName { get; set; }
        public ClefType ClefType { get; set; }
        public int LowestPitch { get; set; }
        public int HighestPitch { get; set; }
        public int OctaveOffset { get; set; }
        public int SemitoneOffset { get; set; }
        public bool IsPercussion { get; set; }
        public bool UseDrumMap { get; set; }
        public int MidiChannel { get; set; }
        public int MidiProgram { get; set; }
        public Color DisplayColor { get; set; }

        /// <summary>D522: the display color was chosen in the color window (not the automatic one).</summary>
        public bool ColorChosen { get; set; }

        public SurfaceChannelData(
            string channelName,
            ClefType clefType,
            int lowestPitch,
            int highestPitch,
            int octaveOffset,
            int semitoneOffset,
            bool isPercussion,
            bool useDrumMap,
            int midiChannel,
            int midiProgram,
            Color displayColor)
        {
            ChannelName = channelName;
            ClefType = clefType;
            LowestPitch = lowestPitch;
            HighestPitch = highestPitch;
            OctaveOffset = octaveOffset;
            SemitoneOffset = semitoneOffset;
            IsPercussion = isPercussion;
            UseDrumMap = useDrumMap;
            MidiChannel = midiChannel;
            MidiProgram = midiProgram;
            DisplayColor = displayColor;
        }

        /// <summary>
        /// Returns a display-friendly string representation of the channel
        /// </summary>
        public override string ToString()
        {
            return $"{ChannelName} - {ClefType} (MIDI Ch: {MidiChannel}, Prog: {MidiProgram})";
        }
    }
}

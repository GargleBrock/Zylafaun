namespace Zylafaun.Services.Midi
{
    /// <summary>
    /// Where one staff's events go over MIDI: which output port (one port = one
    /// opened output device, 16 MIDI channels each) and which MIDI channel 0-15
    /// on it.
    /// </summary>
    public readonly record struct MidiDestination(int PortIndex, int MidiChannel);

    /// <summary>
    /// The rule that takes a sounding channel to its MIDI destination (ruling
    /// D281, fourth and seventh amendments): a staff's MIDI number runs 1 to 48
    /// in one sequence across three output ports, and the port follows from the
    /// number — 1 to 16 on the first port, 17 to 32 on the second, 33 to 48 on
    /// the third. Nothing is stored for the port.
    ///
    /// <para>A SOUNDING CHANNEL is a staff's MIDI number less one, 0 to 47. It
    /// is what the playback scheduler hands to both note sinks
    /// (<see cref="Playback.IPlaybackNoteSink"/>): the soundfont engine uses it
    /// as its own channel, and this rule spreads it across the ports.
    /// <see cref="StaffMidiNumbers"/> gives each staff its number.</para>
    /// </summary>
    public static class MidiChannelRouting
    {
        /// <summary>MIDI channels per port, fixed by the MIDI standard.</summary>
        public const int ChannelsPerPort = 16;

        /// <summary>The output ports the channels are spread across (D281 fourth amendment).</summary>
        public const int PortCount = 3;

        /// <summary>The sounding channels there are: 48, three ports of 16.</summary>
        public const int SoundingChannelCount = ChannelsPerPort * PortCount;

        /// <summary>
        /// The destination of a sounding channel (0 to 47): port = channel / 16,
        /// MIDI channel = channel mod 16. Null for a channel outside that range —
        /// the caller sends nothing for it.
        /// </summary>
        public static MidiDestination? DestinationOf(int soundingChannel)
            => soundingChannel is >= 0 and < SoundingChannelCount
                ? new MidiDestination(soundingChannel / ChannelsPerPort, soundingChannel % ChannelsPerPort)
                : null;
    }
}

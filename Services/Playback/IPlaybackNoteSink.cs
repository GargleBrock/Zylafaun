namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// A destination the playback scheduler sends note events to. Two exist
    /// (ruling D281): the soundfont engine (<see cref="SoundfontPlayer"/>) and
    /// the MIDI output (<see cref="Midi.MidiOutputService"/>). The composition
    /// carries one on/off toggle for each, so playback may sound through
    /// either, both, or neither. Implementations are called from the
    /// scheduler's high-priority thread and must be internally thread-safe
    /// and non-blocking; they must never throw for out-of-range values.
    ///
    /// <para>The channel of every call is a SOUNDING CHANNEL (D281 fourth and
    /// seventh amendments): the staff's MIDI number less one, 0 to 47, as
    /// <see cref="Midi.StaffMidiNumbers.SoundingChannels"/> gives it. It is not
    /// the composition's channel index. The soundfont engine uses it as its own
    /// channel; the MIDI output spreads it across three ports of 16.</para>
    /// </summary>
    public interface IPlaybackNoteSink
    {
        /// <summary>Strike a note on a sounding channel (0 to 47).</summary>
        void NoteOn(int channel, int pitch, int velocity);

        /// <summary>Release a note.</summary>
        void NoteOff(int channel, int pitch);

        /// <summary>
        /// Polyphonic key pressure, which carries the aftertouch curve (D136). What the
        /// number means depends on the destination. To the soundfont engine it is how far
        /// the note is turned DOWN from the velocity ceiling, 0 being not at all
        /// (<see cref="AftertouchLevels.PressureByte"/>). To an
        /// <see cref="IExternalNoteSink"/> it is the level drawn, 127 being the greatest
        /// (D136 second amendment).
        /// </summary>
        void KeyPressure(int channel, int pitch, int pressure);
    }

    /// <summary>
    /// A destination outside the program: a synthesizer this program knows nothing about,
    /// reached over MIDI. It is sent what MIDI itself means by each message (D136 second
    /// amendment): the note's own velocity, and key pressure that grows with the level. A
    /// channel may have its aftertouch sent as mod wheel movements instead (D281 tenth
    /// amendment, <see cref="Models.ChannelAftertouch"/>).
    /// </summary>
    public interface IExternalNoteSink : IPlaybackNoteSink
    {
        /// <summary>Move the mod wheel (controller 1) of a sounding channel to 0 to 127.</summary>
        void ModWheel(int channel, int value);

        /// <summary>
        /// Set the Expression (controller 11) of a sounding channel to 0 to 127 (D281
        /// thirteenth amendment).
        /// </summary>
        void Expression(int channel, int value);
    }
}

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

        /// <summary>Polyphonic key pressure — the aftertouch-curve level (D136).</summary>
        void KeyPressure(int channel, int pitch, int pressure);
    }
}

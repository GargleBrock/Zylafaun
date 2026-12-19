using System;

namespace Zylafaun.Models
{
    /// <summary>
    /// The MIDI message a channel's aftertouch is sent as over MIDI out and in an exported
    /// MIDI file (D281 tenth amendment). In a saved composition the names are in lower case
    /// with hyphens: "key-pressure", "mod-wheel" (D536).
    /// </summary>
    public enum AftertouchMessage
    {
        /// <summary>Polyphonic key pressure: one value for each key held.</summary>
        KeyPressure,

        /// <summary>The mod wheel, controller 1: one value for the whole MIDI channel.</summary>
        ModWheel
    }

    /// <summary>
    /// How one channel's aftertouch leaves the program over MIDI (D281 tenth amendment, his
    /// order 2026-12-19: "This should be done on a channel-by-channel basis. Not all channels
    /// will necessarily play on the same synthesizer"). Held by
    /// <see cref="ChannelMetadata.Aftertouch"/> and set through
    /// <see cref="Composition.SetChannelAftertouch"/>. The soundfont engine does not read it.
    ///
    /// <para>Immutable, so the playback thread may hold one while the user changes the
    /// channel's.</para>
    /// </summary>
    public sealed record ChannelAftertouch
    {
        /// <summary>The highest value the mod wheel has in MIDI.</summary>
        public const int ModWheelMaximum = 127;

        /// <summary>What a channel has until the user sets otherwise: key pressure.</summary>
        public static readonly ChannelAftertouch Default = new(AftertouchMessage.KeyPressure);

        public ChannelAftertouch(AftertouchMessage message, int highestModWheelValue = ModWheelMaximum)
        {
            Message = message;
            HighestModWheelValue = Math.Clamp(highestModWheelValue, 1, ModWheelMaximum);
        }

        /// <summary>The message the channel's aftertouch is sent as.</summary>
        public AftertouchMessage Message { get; }

        /// <summary>
        /// The mod wheel value sent for the level 127, 1 to 127; every lower level is sent in
        /// proportion. Read only when <see cref="Message"/> is
        /// <see cref="AftertouchMessage.ModWheel"/>, and kept when it is not, so that going
        /// back to the mod wheel finds the number as it was.
        /// </summary>
        public int HighestModWheelValue { get; }

        /// <summary>
        /// The mod wheel value for a level of 0 to 127: the level times
        /// <see cref="HighestModWheelValue"/> over 127, to the nearest whole number.
        /// </summary>
        public int ModWheelValueOf(int level)
            => (2 * Math.Clamp(level, 0, 127) * HighestModWheelValue + 127) / 254;

        /// <summary>The message's name in a saved composition.</summary>
        public static string SavedNameOf(AftertouchMessage message)
            => message == AftertouchMessage.ModWheel ? "mod-wheel" : "key-pressure";

        /// <summary>
        /// The setting a saved composition holds. A composition saved before the setting
        /// existed holds neither value, and its channels have <see cref="Default"/>.
        /// </summary>
        public static ChannelAftertouch FromSaved(string? messageName, int? highestModWheelValue)
            => new(messageName == SavedNameOf(AftertouchMessage.ModWheel)
                    ? AftertouchMessage.ModWheel
                    : AftertouchMessage.KeyPressure,
                highestModWheelValue ?? ModWheelMaximum);
    }
}

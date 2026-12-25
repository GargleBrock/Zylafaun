using System;

namespace Zylafaun.Models
{
    /// <summary>
    /// The MIDI message a channel's aftertouch is sent as over MIDI out and in an exported
    /// MIDI file (D281 tenth amendment). In a saved composition the names are in lower case
    /// with hyphens: "key-pressure", "mod-wheel", "expression" (D536).
    /// </summary>
    public enum AftertouchMessage
    {
        /// <summary>Polyphonic key pressure: one value for each key held.</summary>
        KeyPressure,

        /// <summary>The mod wheel, controller 1: one value for the whole MIDI channel.</summary>
        ModWheel,

        /// <summary>
        /// Expression, controller 11: one value for the whole MIDI channel, which moves the
        /// loudness alone (D281 fourteenth amendment: the note's velocity sets its starting
        /// loudness, its aftertouch shape the loudness after). The channel's
        /// <see cref="ChannelMetadata.Expression"/> is the value sent for the level 127.
        /// </summary>
        Expression
    }

    /// <summary>
    /// How one channel's aftertouch leaves the program over MIDI (D281 tenth amendment, his
    /// order 2026-12-19: "This should be done on a channel-by-channel basis. Not all channels
    /// will necessarily play on the same synthesizer"). One is kept on this computer for the
    /// instrument on each MIDI number (<see cref="Services.Midi.MidiInstrumentSettings"/>,
    /// fifteenth amendment); a voice may have its own instead, held by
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

        /// <summary>What a channel has when nothing is set for it or for its MIDI number: key pressure.</summary>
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
        public int ModWheelValueOf(int level) => InProportion(level, HighestModWheelValue);

        /// <summary>
        /// A level of 0 to 127 sent in proportion to <paramref name="highest"/>, the value
        /// sent for the level 127: the level times it over 127, to the nearest whole number.
        /// The rule of <see cref="HighestModWheelValue"/>, and of the Expression a channel
        /// sends its levels under when its message is <see cref="AftertouchMessage.Expression"/>.
        /// </summary>
        public static int InProportion(int level, int highest)
            => (2 * Math.Clamp(level, 0, 127) * Math.Clamp(highest, 0, 127) + 127) / 254;

        /// <summary>
        /// True when the message is a controller with one value for the whole MIDI channel
        /// (the mod wheel, Expression), which the note struck last sets.
        /// </summary>
        public bool IsOneValuePerChannel => Message != AftertouchMessage.KeyPressure;

        /// <summary>The message's name in a saved composition.</summary>
        public static string SavedNameOf(AftertouchMessage message) => message switch
        {
            AftertouchMessage.ModWheel => "mod-wheel",
            AftertouchMessage.Expression => "expression",
            _ => "key-pressure"
        };

        /// <summary>
        /// The setting a saved file holds; null when it names no message, as for a channel with
        /// no setting of its own.
        /// </summary>
        public static ChannelAftertouch? FromSaved(string? messageName, int? highestModWheelValue)
        {
            if (messageName == null) return null;
            var message = AftertouchMessage.KeyPressure;
            foreach (var candidate in new[] { AftertouchMessage.ModWheel, AftertouchMessage.Expression })
                if (messageName == SavedNameOf(candidate)) message = candidate;
            return new ChannelAftertouch(message, highestModWheelValue ?? ModWheelMaximum);
        }
    }
}

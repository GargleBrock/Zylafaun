using System;

namespace Zylafaun.Models
{
    /// <summary>
    /// The instrument a voice is written for: its name and the key it is in (D412, his ruling
    /// 2026-10-26: "Zylaphon voice channels should carry a field for instrument which would
    /// hold both the name and the key the instrument is in"; built at his "yes" the same
    /// evening, D412 first amendment). Held by <see cref="ChannelMetadata.Instrument"/>;
    /// null there means no instrument has been given.
    ///
    /// <para>The key is a NOTE NAME, a letter and its alteration, as key-signature markers
    /// hold their tonic since D404: the note the instrument sounds when it plays a written C
    /// (B♭ for a clarinet in B♭, G for a horn in G); C for an instrument that sounds as
    /// written. The octave is not held, so a horn in B♭ alto and one in B♭ basso, or a
    /// piccolo and a flute, carry the same key. Nothing is transposed by it: in composition
    /// mode every voice is shown at concert pitch (D405 first amendment).</para>
    /// </summary>
    public sealed record VoiceInstrument
    {
        /// <param name="name">The instrument's name ("Horn"); blank when only the key is known.</param>
        /// <param name="keyLetter">The key's letter, 0 = C … 6 = B.</param>
        /// <param name="keyAlteration">The key's alteration: −1 flat, +1 sharp, 0 natural (±2 double).</param>
        public VoiceInstrument(string? name, int keyLetter, int keyAlteration)
        {
            Name = name?.Trim() ?? string.Empty;
            KeyLetter = Math.Clamp(keyLetter, 0, 6);
            KeyAlteration = Math.Clamp(keyAlteration, -2, 2);
        }

        /// <summary>The instrument's name; empty when none was given.</summary>
        public string Name { get; init; }

        /// <summary>The key's letter, 0 = C … 6 = B.</summary>
        public int KeyLetter { get; init; }

        /// <summary>The key's alteration: −1 flat, +1 sharp, 0 natural (±2 double).</summary>
        public int KeyAlteration { get; init; }

        /// <summary>The key's name as text: "C", "B♭", "F♯".</summary>
        public string KeyName => new KeySignature(KeyLetter, KeyAlteration, "Major").TonicName;

        /// <summary>The key's pitch class, 0 = C … 11 = B.</summary>
        public int KeyPitchClass => new KeySignature(KeyLetter, KeyAlteration, "Major").TonicPitchClass;

        /// <summary>True when the instrument sounds as written: its key is C.</summary>
        public bool SoundsAsWritten => KeyLetter == 0 && KeyAlteration == 0;

        public override string ToString() =>
            Name.Length > 0 ? $"{Name} in {KeyName}" : $"in {KeyName}";
    }
}

using System;
using System.Numerics;

namespace Zylafaun.Models
{
    /// <summary>
    /// A note's or a rest's notated value in four bytes (ruling D458 and its first amendment,
    /// stage 1 of <c>Design, etc/NOTATED_VALUE_PLAN.md</c>): its notated length — note value,
    /// dots, and its tuplet number at each of two nesting levels — and, for a note, its
    /// notated pitch — letter, accidental, octave.
    ///
    /// <para>Layout of the 32 bits:</para>
    /// <list type="bullet">
    /// <item>bits 0–2: note value as a power of two, 0 whole … 7 a 128th;</item>
    /// <item>bits 3–4: dots plus one, 1 to 3 for 0 to 2 dots; 0 means the length is not notated;</item>
    /// <item>bits 5–7: letter plus one, 1 to 7 for C D E F G A B; 0 means the pitch is not notated;</item>
    /// <item>bits 8–10: accidental (<see cref="Models.Accidental"/>: 0 double flat … 4 double sharp);</item>
    /// <item>bits 11–14: octave plus two, 0 to 15 for octaves −2 to 13 (C4 is middle C; a B♯
    /// spelling of MIDI 0 stands in octave −2);</item>
    /// <item>bit 15: spare (the breve and the long would take it, limitation (f) of the plan);</item>
    /// <item>bits 16–23: the tuplet number of the outer group, 0 for none (3 a triplet member, 5 a
    /// quintuplet member …);</item>
    /// <item>bits 24–31: the tuplet number of the inner group, 0 for none.</item>
    /// </list>
    ///
    /// <para>The count a tuplet's members stand in the time of (3 in the time of 2) is not here:
    /// it is held by the tuplet brace only (the plan's named choice). So a tuplet member's exact
    /// length needs its brace. <c>default</c> is a value with nothing notated.</para>
    /// </summary>
    public readonly struct NotatedValue : IEquatable<NotatedValue>
    {
        private const int ValueShift = 0, DotsShift = 3, LetterShift = 5, AccidentalShift = 8,
            OctaveShift = 11, TupletShift = 16, InnerTupletShift = 24;
        private const uint ValueMask = 0x7u, DotsMask = 0x3u, LetterMask = 0x7u,
            AccidentalMask = 0x7u, OctaveMask = 0xFu, ByteMask = 0xFFu;
        private const uint LengthBits = (ValueMask << ValueShift) | (DotsMask << DotsShift)
            | (ByteMask << TupletShift) | (ByteMask << InnerTupletShift);
        private const uint PitchBits = (LetterMask << LetterShift) | (AccidentalMask << AccidentalShift)
            | (OctaveMask << OctaveShift);

        /// <summary>The lowest and highest octave the four octave bits hold.</summary>
        public const int LowestOctave = -2, HighestOctave = 13;

        /// <summary>Semitones of each letter's natural above C: C D E F G A B.</summary>
        private static readonly int[] NaturalOfLetter = { 0, 2, 4, 5, 7, 9, 11 };
        private static readonly string[] LetterNames = { "C", "D", "E", "F", "G", "A", "B" };

        private readonly uint _bits;

        private NotatedValue(uint bits) => _bits = bits;

        /// <summary>Nothing notated: no length, no pitch.</summary>
        public static NotatedValue None => default;

        /// <summary>The four bytes as one number, as the composition file saves them.</summary>
        public uint Raw => _bits;

        /// <summary>The value whose four bytes are <paramref name="raw"/>; one that breaks the
        /// layout (a letter or note value out of range) reads as nothing notated in that part.</summary>
        public static NotatedValue FromRaw(uint raw)
        {
            var value = new NotatedValue(raw);
            if (value.HasPitch && (int)value.Accidental > (int)Models.Accidental.DoubleSharp)
                value = value.WithoutPitch();
            return value;
        }

        // ─────────────────────────────── length ───────────────────────────────

        /// <summary>Whether the length is notated.</summary>
        public bool HasLength => ((_bits >> DotsShift) & DotsMask) != 0;

        /// <summary>The note value as a denominator: 1 whole, 2 half, 4 quarter … 128.</summary>
        public int BaseNote => 1 << (int)((_bits >> ValueShift) & ValueMask);

        /// <summary>Dots, 0 to 2. Meaningful only with <see cref="HasLength"/>.</summary>
        public int Dots => HasLength ? (int)((_bits >> DotsShift) & DotsMask) - 1 : 0;

        /// <summary>The outer group's tuplet number, 0 when the value is not a tuplet member.</summary>
        public int Tuplet => (int)((_bits >> TupletShift) & ByteMask);

        /// <summary>The inner group's tuplet number, 0 when there is no inner group.</summary>
        public int InnerTuplet => (int)((_bits >> InnerTupletShift) & ByteMask);

        /// <summary>
        /// This value with its length set to <paramref name="baseNote"/> (1 to 128, a power of
        /// two), <paramref name="dots"/> (0 to 2) and the two tuplet numbers (0 to 255 each).
        /// </summary>
        public NotatedValue WithLength(int baseNote, int dots, int tuplet = 0, int innerTuplet = 0)
        {
            if (baseNote < 1 || baseNote > 128 || (baseNote & (baseNote - 1)) != 0)
                throw new ArgumentOutOfRangeException(nameof(baseNote), baseNote, "A note value is a whole note to a 128th.");
            if ((uint)dots > 2) throw new ArgumentOutOfRangeException(nameof(dots), dots, "Dots are 0, 1 or 2.");
            if ((uint)tuplet > 255) throw new ArgumentOutOfRangeException(nameof(tuplet));
            if ((uint)innerTuplet > 255) throw new ArgumentOutOfRangeException(nameof(innerTuplet));
            if (tuplet == 0 && innerTuplet != 0)
                throw new ArgumentException("An inner tuplet stands inside an outer one.", nameof(innerTuplet));
            uint length = ((uint)BitOperations.Log2((uint)baseNote) << ValueShift)
                | ((uint)(dots + 1) << DotsShift)
                | ((uint)tuplet << TupletShift)
                | ((uint)innerTuplet << InnerTupletShift);
            return new NotatedValue((_bits & ~LengthBits) | length);
        }

        /// <summary>This value with its length not notated.</summary>
        public NotatedValue WithoutLength() => new(_bits & ~LengthBits);

        /// <summary>
        /// The length part for a written value, when the written value has one: a note value
        /// from a whole note to a 128th, 0 to 2 dots, and a tuplet divisor (1 meaning none).
        /// False for anything else (a breve, three dots).
        /// </summary>
        public static bool TryLengthOf(MetricLength? written, out NotatedValue lengthOnly)
        {
            lengthOnly = None;
            if (written == null) return false;
            int b = written.BaseNote;
            if (b < 1 || b > 128 || (b & (b - 1)) != 0) return false;
            if ((uint)written.Dots > 2) return false;
            int tuplet = written.TupletDivisor > 1 ? written.TupletDivisor : 0;
            if (tuplet > 255) return false;
            lengthOnly = None.WithLength(b, written.Dots, tuplet);
            return true;
        }

        /// <summary>
        /// The length as chronons, worked out from the note value and dots alone — exact for a
        /// value that is no tuplet member; null for a tuplet member (its length needs its
        /// brace's count) or when the length is not notated.
        /// </summary>
        public ulong? PlainChronons => HasLength && Tuplet == 0 ? WrittenChronons : null;

        /// <summary>
        /// The length the note value and dots stand for as written, the tuplet numbers left
        /// out — for a tuplet member, its plain value before its group's count applies (a
        /// member of a quarter-note triplet: an eighth). Null when the length is not notated.
        /// </summary>
        public ulong? WrittenChronons
        {
            get
            {
                if (!HasLength) return null;
                ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                ulong one = whole / (ulong)BaseNote;
                ulong total = one;
                ulong part = one;
                for (int d = 0; d < Dots; d++) { part /= 2; total += part; }
                return total;
            }
        }

        // ─────────────────────────────── pitch ────────────────────────────────

        /// <summary>Whether the pitch is notated (a rest has none).</summary>
        public bool HasPitch => ((_bits >> LetterShift) & LetterMask) != 0;

        /// <summary>The letter, 0 C, 1 D, 2 E, 3 F, 4 G, 5 A, 6 B; −1 when the pitch is not notated.</summary>
        public int Letter => (int)((_bits >> LetterShift) & LetterMask) - 1;

        /// <summary>The accidental written against the letter. Meaningful only with <see cref="HasPitch"/>.</summary>
        public Accidental Accidental => (Accidental)((_bits >> AccidentalShift) & AccidentalMask);

        /// <summary>The octave of the letter (C4 is middle C). Meaningful only with <see cref="HasPitch"/>.</summary>
        public int Octave => (int)((_bits >> OctaveShift) & OctaveMask) + LowestOctave;

        /// <summary>The accidental as semitones against the letter's natural: −2 to +2.</summary>
        public int AccidentalSemitones => (int)Accidental - (int)Models.Accidental.Natural;

        /// <summary>
        /// The MIDI key number the notated pitch sounds as, worked out exactly from the letter,
        /// the accidental and the octave; null when the pitch is not notated.
        /// </summary>
        public int? KeyNumber => HasPitch
            ? 12 * (Octave + 1) + NaturalOfLetter[Letter] + AccidentalSemitones
            : null;

        /// <summary>
        /// This value with its pitch set to <paramref name="letter"/> (0 C … 6 B), an accidental
        /// of <paramref name="semitones"/> against the letter (−2 to +2) and <paramref name="octave"/>.
        /// </summary>
        public NotatedValue WithPitch(int letter, int semitones, int octave)
        {
            if ((uint)letter > 6) throw new ArgumentOutOfRangeException(nameof(letter), letter, "Letters are 0 (C) to 6 (B).");
            if (semitones < -2 || semitones > 2) throw new ArgumentOutOfRangeException(nameof(semitones), semitones, "Accidentals are double flat to double sharp.");
            if (octave < LowestOctave || octave > HighestOctave) throw new ArgumentOutOfRangeException(nameof(octave), octave, "The octave bits hold −2 to 13.");
            uint pitch = ((uint)(letter + 1) << LetterShift)
                | ((uint)(semitones + (int)Models.Accidental.Natural) << AccidentalShift)
                | ((uint)(octave - LowestOctave) << OctaveShift);
            return new NotatedValue((_bits & ~PitchBits) | pitch);
        }

        /// <summary>This value with its pitch not notated.</summary>
        public NotatedValue WithoutPitch() => new(_bits & ~PitchBits);

        /// <summary>This value's length with <paramref name="other"/>'s pitch.</summary>
        public NotatedValue WithPitchOf(NotatedValue other) => new((_bits & ~PitchBits) | (other._bits & PitchBits));

        /// <summary>This value's pitch with <paramref name="other"/>'s length.</summary>
        public NotatedValue WithLengthOf(NotatedValue other) => new((_bits & ~LengthBits) | (other._bits & LengthBits));

        // ─────────────────────────────── text ─────────────────────────────────

        /// <summary>"F♯4 quarter.", "B♭3 eighth, triplet", "rest half" style text for logs and tests.</summary>
        public override string ToString()
        {
            string pitch = HasPitch
                ? LetterNames[Letter] + (AccidentalSemitones switch { 2 => "𝄪", 1 => "♯", -1 => "♭", -2 => "𝄫", _ => "" }) + Octave
                : "no pitch";
            if (!HasLength) return pitch + " no length";
            string value = BaseNote switch
            {
                1 => "whole", 2 => "half", 4 => "quarter", 8 => "eighth", 16 => "16th",
                32 => "32nd", 64 => "64th", _ => "128th"
            };
            string text = pitch + " " + value + new string('.', Dots);
            if (Tuplet != 0) text += ", tuplet " + Tuplet;
            if (InnerTuplet != 0) text += " in " + InnerTuplet;
            return text;
        }

        public bool Equals(NotatedValue other) => _bits == other._bits;
        public override bool Equals(object? obj) => obj is NotatedValue other && Equals(other);
        public override int GetHashCode() => (int)_bits;
        public static bool operator ==(NotatedValue left, NotatedValue right) => left._bits == right._bits;
        public static bool operator !=(NotatedValue left, NotatedValue right) => left._bits != right._bits;
    }
}

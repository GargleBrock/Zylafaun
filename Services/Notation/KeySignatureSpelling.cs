using System;
using System.Collections.Generic;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// How a key — a tonic pitch class and a mode name, the <see cref="KeySignature"/>
    /// value a key-signature marker carries — is written as a KEY SIGNATURE on a staff:
    /// a count of sharps (positive) or flats (negative) along the circle of fifths, and
    /// the staff position each of those accidentals stands on under a given clef.
    /// Written for the piano roll's bar-signatures window (D398, 2026-10-24) and kept
    /// here so every staff drawing spells a key the same way.
    /// </summary>
    public static class KeySignatureSpelling
    {
        /// <summary>
        /// The signature of <paramref name="key"/> as a count along the circle of fifths:
        /// positive = that many sharps, negative = that many flats, 0 = none. The tonic is
        /// read by its stored NAME (D404: G♭ major is six flats, F♯ major six sharps; a key
        /// saved before D404 has its black-key tonic named as a flat), and a mode pushes
        /// the count by its distance from the major scale on the same tonic — D Dorian has
        /// none, E Phrygian none, F Lydian none. The result is held within seven either way
        /// by respelling across the circle (B♭ Locrian is seven flats; D♭ Locrian is two
        /// sharps, read as C♯ Locrian).
        /// </summary>
        public static int Fifths(KeySignature key)
        {
            int fifths = key.TonicFifths + ModeOffset(key.Mode);
            if (fifths > 7) fifths -= 12;
            if (fifths < -7) fifths += 12;
            return fifths;
        }

        /// <summary>
        /// A mode's distance in fifths from the major scale on the same tonic: the number
        /// of sharps it takes away (negative) or adds (positive). The names are the harmonic
        /// analyzer's mode symbols as the marker dialog stores them; the minor variants
        /// (harmonic, ascending, descending) all take the natural-minor signature, their
        /// raised degrees being accidentals in the music, not in the signature. An unknown
        /// name reads as major.
        /// </summary>
        public static int ModeOffset(string? mode) => (mode ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "" or "major" or "ionian" => 0,
            "minor" or "aeolian" or "naturalminor" or "harmonicminor" or "melodicminor"
                or "minorascending" or "minordescending" => -3,
            "dorian" => -2,
            "phrygian" or "phrygiandominant" => -4,
            "lydian" => 1,
            "mixolydian" => -1,
            "locrian" => -5,
            _ => 0
        };

        /// <summary>The seven letter names, in the order the editor's first drop list shows them (D399 second amendment).</summary>
        public static readonly string[] Letters = { "A", "B", "C", "D", "E", "F", "G" };

        // The pitch class of each letter of Letters.
        private static readonly int[] LetterPitchClass = { 9, 11, 0, 2, 4, 5, 7 };

        /// <summary>The pitch class of a letter (index into <see cref="Letters"/>) raised (+1) or lowered (−1).</summary>
        public static int TonicPitchClass(int letterIndex, int alteration)
            => ((LetterPitchClass[Math.Clamp(letterIndex, 0, 6)] + alteration) % 12 + 12) % 12;

        /// <summary>
        /// The letter (index into <see cref="Letters"/>) and alteration a key's tonic is shown
        /// with: its stored name (D404).
        /// </summary>
        public static (int LetterIndex, int Alteration) SpellTonic(KeySignature key)
            => ((key.TonicLetter + 2) % 7, key.TonicAlteration);   // C-first letter → A-first index

        /// <summary>
        /// The key a letter (index into <see cref="Letters"/>), an alteration and a mode name:
        /// the name kept (D404).
        /// </summary>
        public static KeySignature KeyOf(int letterIndex, int alteration, string mode)
            => new(((Math.Clamp(letterIndex, 0, 6) + 5) % 7), alteration, mode);   // A-first index → C-first letter

        /// <summary>
        /// The letter and alteration a stored tonic pitch class is shown with: a white key as its
        /// letter, a black key as the flat of the letter above (D♭ E♭ G♭ A♭ B♭), as the
        /// key-signature marker dialog has always named them.
        /// </summary>
        public static (int LetterIndex, int Alteration) SpellTonic(int pitchClass)
        {
            int pc = ((pitchClass % 12) + 12) % 12;
            for (int i = 0; i < 7; i++)
                if (LetterPitchClass[i] == pc) return (i, 0);
            for (int i = 0; i < 7; i++)
                if (LetterPitchClass[i] == (pc + 1) % 12) return (i, -1);
            return (2, 0);
        }

        /// <summary>
        /// Major or Minor for a stored mode name, as the editor's third drop list offers them;
        /// null for a mode that is neither (Dorian, Lydian …), which the list then shows blank.
        /// </summary>
        public static bool? IsMinorMode(string? mode) => ModeOffset(mode) switch
        {
            0 when IsMajorName(mode) => false,
            -3 => true,
            _ => null
        };

        private static bool IsMajorName(string? mode)
            => (mode ?? string.Empty).Trim().ToLowerInvariant() is "" or "major" or "ionian";

        /// <summary>Plain words for a fifths count: "two sharps", "one flat", "no sharps or flats".</summary>
        public static string Describe(int fifths)
        {
            if (fifths == 0) return "no sharps or flats";
            int n = Math.Abs(fifths);
            string word = fifths > 0 ? "sharp" : "flat";
            return $"{n} {word}{(n == 1 ? string.Empty : "s")}";
        }

        // Where the accidentals of a key signature stand, in half-spaces up from the
        // bottom staff line (line 1 = 0, the space above it = 1, line 2 = 2 … line 5 = 8),
        // in the order they are written: sharps F C G D A E B, flats B E A D G C F.
        // Treble, alto and bass share one shape; tenor begins its sharps low and climbs
        // (the engraving convention); soprano and baritone follow the same alternation
        // kept inside the staff. In bass clef the seventh flat (F♭) would fall in the space
        // below the staff by the treble shape, so it is written on the fourth line.
        private static readonly int[] TrebleSharps = { 8, 5, 9, 6, 3, 7, 4 };
        private static readonly int[] TrebleFlats = { 4, 7, 3, 6, 2, 5, 1 };
        private static readonly int[] BassSharps = { 6, 3, 7, 4, 1, 5, 2 };
        private static readonly int[] BassFlats = { 2, 5, 1, 4, 0, 3, 6 };
        private static readonly int[] AltoSharps = { 7, 4, 8, 5, 2, 6, 3 };
        private static readonly int[] AltoFlats = { 3, 6, 2, 5, 1, 4, 0 };
        private static readonly int[] TenorSharps = { 2, 6, 3, 7, 4, 8, 5 };
        private static readonly int[] TenorFlats = { 5, 8, 4, 7, 3, 6, 2 };
        private static readonly int[] SopranoSharps = { 3, 7, 4, 8, 5, 2, 6 };
        private static readonly int[] SopranoFlats = { 6, 2, 5, 1, 4, 0, 3 };
        private static readonly int[] BaritoneSharps = { 4, 8, 5, 2, 6, 3, 7 };
        private static readonly int[] BaritoneFlats = { 0, 3, 6, 2, 5, 1, 4 };

        /// <summary>
        /// The staff positions (half-spaces up from the bottom line) of the accidentals a
        /// signature of <paramref name="fifths"/> writes under <paramref name="clef"/>, in
        /// writing order. Empty for no sharps or flats and for the percussion clefs, which
        /// carry no key signature. The octave clefs take their base clef's places.
        /// </summary>
        public static IReadOnlyList<int> StaffPositions(int fifths, ClefType clef)
        {
            if (fifths == 0) return Array.Empty<int>();
            int count = Math.Min(7, Math.Abs(fifths));
            bool sharps = fifths > 0;
            int[]? table = clef switch
            {
                ClefType.TrebleG or ClefType.TrebleG_OctaveUp or ClefType.TrebleG_DoubleOctaveUp
                    or ClefType.TrebleG_OctaveDown or ClefType.TrebleG_DoubleOctaveDown
                    => sharps ? TrebleSharps : TrebleFlats,
                ClefType.BassF or ClefType.BassF_OctaveUp or ClefType.BassF_OctaveDown => sharps ? BassSharps : BassFlats,
                ClefType.AltoC => sharps ? AltoSharps : AltoFlats,
                ClefType.TenorC => sharps ? TenorSharps : TenorFlats,
                ClefType.SopranoC => sharps ? SopranoSharps : SopranoFlats,
                ClefType.BaritoneF => sharps ? BaritoneSharps : BaritoneFlats,
                _ => null
            };
            if (table == null) return Array.Empty<int>();
            var positions = new int[count];
            Array.Copy(table, positions, count);
            return positions;
        }

        /// <summary>
        /// The staff position (half-spaces up from the bottom line) the clef glyph's
        /// reference line stands on: the G line for a G clef, the F line for an F clef,
        /// the C line for a C clef, the middle line for the percussion clef.
        /// </summary>
        public static int ClefLinePosition(ClefType clef) => clef switch
        {
            ClefType.TrebleG or ClefType.TrebleG_OctaveUp or ClefType.TrebleG_DoubleOctaveUp
                or ClefType.TrebleG_OctaveDown or ClefType.TrebleG_DoubleOctaveDown => 2,
            ClefType.BassF or ClefType.BassF_OctaveUp or ClefType.BassF_OctaveDown => 6,
            ClefType.BaritoneF => 4,
            ClefType.AltoC => 4,
            ClefType.TenorC => 6,
            ClefType.SopranoC => 0,
            _ => 4
        };
    }
}

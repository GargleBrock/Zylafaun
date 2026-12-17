using System;
using Zylafaun.Models;

namespace Zylafaun.Services.Chords
{
    /// <summary>
    /// Spells the notes of a chord built by superposition of thirds, against the key in
    /// force (his ruling, 2026-08-15: "Then spell it against a key"). This replaced the
    /// coarse first rule, which spelled a whole chord sharp or flat by the quality that
    /// built it.
    ///
    /// <para><b>The letter names come from the stack, not from the key.</b> A chord built by
    /// superposition is a run of thirds, and a third in letters is always two letters up:
    /// C to E to G to B. So the letter of every tone above the root is fixed by its position
    /// in the stack, and the accidental is then whatever turns that letter into the pitch
    /// actually sounding. That is why an augmented triad on C spells C E G♯ and not C E A♭ —
    /// the third tone of the stack is a G by construction, so a G it must be, sharpened.
    /// </para>
    ///
    /// <para><b>The key spells the ROOT, and only the root.</b> MIDI 61 is C♯ in some keys
    /// and D♭ in others, and nothing in the stack can decide that — the key must. Once the
    /// root has a letter, every tone above it follows from the stack.</para>
    ///
    /// <para>With no key in force the root is spelled from the sharp names, C♯ rather than
    /// D♭, which is what the note lane already does when nothing says otherwise.</para>
    /// </summary>
    public static class ChordSpelling
    {
        // Letters as pitch classes: C D E F G A B.
        private static readonly int[] LetterPitchClasses = { 0, 2, 4, 5, 7, 9, 11 };

        /// <summary>
        /// The letter a pitch class is spelled with in the key whose tonic is
        /// <paramref name="tonicPitchClass"/>, as an index into C D E F G A B.
        ///
        /// <para>A pitch class in the key takes the letter of the scale degree it is. One
        /// outside the key takes the letter of the nearest degree below it and is raised, or
        /// of the degree above and lowered, whichever needs the smaller alteration — a
        /// SHARP in a sharp key and a FLAT in a flat key, which is what makes a raised
        /// fourth in G major an F♯ rather than a G♭.</para>
        /// </summary>
        private static int LetterForPitchClass(int pitchClass, int tonicPitchClass, bool preferFlats)
        {
            pitchClass = ((pitchClass % 12) + 12) % 12;

            // An exact letter is always right when there is one.
            for (int letter = 0; letter < 7; letter++)
            {
                if (LetterPitchClasses[letter] == pitchClass) return letter;
            }

            // Otherwise take the neighbouring letter and alter it, in the direction the key
            // reads: flat keys lower the letter above, sharp keys raise the letter below.
            int step = preferFlats ? 1 : -1;
            int probe = ((pitchClass + step) % 12 + 12) % 12;
            for (int letter = 0; letter < 7; letter++)
            {
                if (LetterPitchClasses[letter] == probe) return letter;
            }

            return 0;
        }

        /// <summary>
        /// The letter (0 = C … 6 = B) a note of <paramref name="midiNoteNum"/> is written with
        /// under <paramref name="accidental"/>: C♯ and D♭ are one pitch on two letters.
        /// </summary>
        internal static int LetterOf(int midiNoteNum, Accidental accidental)
        {
            int offset = accidental switch
            {
                Accidental.DoubleFlat => -2,
                Accidental.Flat => -1,
                Accidental.Sharp => 1,
                Accidental.DoubleSharp => 2,
                _ => 0,
            };
            int natural = (((midiNoteNum - offset) % 12) + 12) % 12;
            int letter = Array.IndexOf(LetterPitchClasses, natural);
            return letter >= 0 ? letter : LetterForPitchClass(midiNoteNum, 0, false);
        }

        /// <summary>
        /// Whether the key reads with flats. Keys whose tonic is itself a flat degree, and
        /// the flat side of the circle, spell alterations downward.
        /// </summary>
        private static bool PrefersFlats(KeySignature? key)
        {
            if (key is not { } signature) return false;

            // F and the flat-named tonics (B♭ E♭ A♭ D♭ G♭ C♭) are the flat side; the rest
            // read sharp. Read from the tonic's stored name (D404), so F♯ reads sharp and G♭
            // flat; a key saved before D404 names its black-key tonic as a flat, as before.
            return signature.TonicFifths < 0;
        }

        /// <summary>
        /// The accidental for a note of <paramref name="midiNoteNum"/> that must be spelled
        /// with <paramref name="letterIndex"/> (0 = C … 6 = B). Returns null when the note
        /// cannot be spelled with that letter inside a double accidental, which a chord of
        /// stacked thirds does not produce but a caller could ask for.
        /// </summary>
        internal static Accidental? AccidentalFor(int midiNoteNum, int letterIndex)
        {
            int pitchClass = ((midiNoteNum % 12) + 12) % 12;
            int natural = LetterPitchClasses[letterIndex % 7];

            // The shortest way round the octave, so B natural against a C letter reads as
            // one flat rather than eleven sharps.
            int offset = pitchClass - natural;
            if (offset > 6) offset -= 12;
            if (offset < -6) offset += 12;

            return offset switch
            {
                -2 => Accidental.DoubleFlat,
                -1 => Accidental.Flat,
                0 => Accidental.Natural,
                1 => Accidental.Sharp,
                2 => Accidental.DoubleSharp,
                _ => null,
            };
        }

        /// <summary>
        /// Spells a stack of superposed thirds, lowest first, against
        /// <paramref name="key"/>. The returned array runs parallel to
        /// <paramref name="pitches"/>.
        ///
        /// <para>The root takes the key's spelling; every tone above it takes the letter two
        /// steps up from the one below, because that is what a third is, and the accidental
        /// that makes it sound as it should.</para>
        /// </summary>
        public static Accidental[] SpellStack(System.Collections.Generic.IReadOnlyList<int> pitches, KeySignature? key)
        {
            if (pitches == null || pitches.Count == 0) return Array.Empty<Accidental>();

            bool flats = PrefersFlats(key);
            int tonic = key?.TonicPitchClass ?? 0;

            int rootLetter = LetterForPitchClass(pitches[0], tonic, flats);

            var spellings = new Accidental[pitches.Count];
            for (int i = 0; i < pitches.Count; i++)
            {
                // Each step up the stack is a third, which is two letters.
                int letter = (rootLetter + 2 * i) % 7;
                spellings[i] = AccidentalFor(pitches[i], letter) ?? Accidental.Natural;
            }

            return spellings;
        }
    }
}

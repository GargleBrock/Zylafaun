using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Chords
{
    /// <summary>
    /// A chord read back from its pitches as one of the standard triads or seventh chords.
    /// </summary>
    /// <param name="RootPitchClass">The root's pitch class, 0 = C.</param>
    /// <param name="RootMidiNoteNum">The lowest note of the chord whose pitch class is the root's.</param>
    /// <param name="RootPositionPitches">The chord's distinct pitch classes stacked in thirds
    /// upward from <paramref name="RootMidiNoteNum"/>, root first.</param>
    /// <param name="Presses">The quality keys that build this stack by superposition
    /// (<see cref="ChordSuperposition"/>): one for a triad, two for a seventh chord.</param>
    /// <param name="Inversion">0 root position, 1 first inversion, and so on, read from
    /// which chord member is in the bass.</param>
    /// <param name="QualityName">"major triad", "dominant seventh", and so on.</param>
    public sealed record RecognizedChord(
        int RootPitchClass,
        int RootMidiNoteNum,
        IReadOnlyList<int> RootPositionPitches,
        IReadOnlyList<TriadQuality> Presses,
        int Inversion,
        string QualityName)
    {
        /// <summary>3 for a triad, 4 for a seventh chord.</summary>
        public int Size => RootPositionPitches.Count;
    }

    /// <summary>
    /// D381 (2026-10-19): reads a chord's pitches as a standard triad or seventh chord, for
    /// the keypad's chord name and its lit keys while a chord is being edited. "Standard"
    /// is his limit of 2026-08-15, the one the inversion keys follow: "we only will address
    /// the inversions for the standard triads and seventh chords". Anything else — two
    /// pitch classes, a ninth, a stack with a gap of a second, an added tone — is not
    /// recognized and gets no name.
    ///
    /// <para>Doublings are allowed: the chord is read by its distinct pitch classes, and the
    /// bass decides the inversion. The augmented triad and the diminished seventh divide
    /// the octave equally, so every member could be the root; for those the bass is taken
    /// as the root, and they always read as root position.</para>
    /// </summary>
    public static class ChordRecognition
    {
        /// <summary>The standard stacks, as the sizes of their thirds from the root upward.</summary>
        private static readonly (int[] Thirds, string Name)[] Standard =
        {
            (new[] { 4, 3 }, "major triad"),
            (new[] { 3, 4 }, "minor triad"),
            (new[] { 3, 3 }, "diminished triad"),
            (new[] { 4, 4 }, "augmented triad"),
            (new[] { 4, 3, 4 }, "major seventh"),
            (new[] { 4, 3, 3 }, "dominant seventh"),
            (new[] { 3, 4, 3 }, "minor seventh"),
            (new[] { 3, 3, 4 }, "half-diminished seventh"),
            (new[] { 3, 3, 3 }, "diminished seventh"),
            (new[] { 3, 4, 4 }, "minor-major seventh"),
            (new[] { 4, 4, 3 }, "augmented major seventh"),
        };

        private static readonly string[] InversionWords =
            { "root position", "first inversion", "second inversion", "third inversion" };

        /// <summary>The chord <paramref name="pitches"/> make, or null when it is not a standard triad or seventh chord.</summary>
        public static RecognizedChord? Recognize(IReadOnlyList<int> pitches)
        {
            if (pitches == null || pitches.Count < 3) return null;

            int bass = pitches.Min();
            int bassPc = Pc(bass);
            var pcs = pitches.Select(Pc).Distinct().ToList();
            if (pcs.Count < 3 || pcs.Count > 4) return null;

            // The bass first, so a symmetric stack takes the bass as its root.
            pcs.Sort((a, b) => a == bassPc ? -1 : b == bassPc ? 1 : a.CompareTo(b));

            foreach (int root in pcs)
            {
                var above = pcs.Select(pc => Pc(pc - root)).OrderBy(i => i).ToList();
                var thirds = new int[above.Count - 1];
                for (int i = 1; i < above.Count; i++) thirds[i - 1] = above[i] - above[i - 1];

                var match = Standard.FirstOrDefault(s => s.Thirds.SequenceEqual(thirds));
                if (match.Name == null) continue;

                int rootMidi = pitches.Where(p => Pc(p) == root).Min();
                var stack = above.Select(i => rootMidi + i).ToList();
                int inversion = above.IndexOf(Pc(bassPc - root));

                return new RecognizedChord(root, rootMidi, stack, PressesOf(thirds), inversion, match.Name);
            }
            return null;
        }

        /// <summary>
        /// The quality presses that build a stack of these thirds: each press is the triad
        /// standing on one third and the next (major = 4 then 3, minor = 3 then 4,
        /// augmented = 4 then 4, diminished = 3 then 3), as <see cref="ChordSuperposition"/>
        /// builds it.
        /// </summary>
        private static IReadOnlyList<TriadQuality> PressesOf(int[] thirds)
        {
            var presses = new List<TriadQuality>();
            for (int i = 0; i + 1 < thirds.Length; i++)
            {
                presses.Add((thirds[i], thirds[i + 1]) switch
                {
                    (4, 3) => TriadQuality.Major,
                    (3, 4) => TriadQuality.Minor,
                    (4, 4) => TriadQuality.Augmented,
                    _ => TriadQuality.Diminished,
                });
            }
            return presses;
        }

        /// <summary>
        /// The chord's name on two lines, e.g. "E♭ major triad" and "first inversion (6)".
        /// The root is spelled as the chord-building keys spell it, by the key in force
        /// (<see cref="ChordSpelling.SpellStack"/>); with no key, flats.
        /// </summary>
        public static string DisplayName(RecognizedChord chord, KeySignature? key)
        {
            string root = RootName(chord, key);
            string position = chord.Inversion >= 0 && chord.Inversion < InversionWords.Length
                ? InversionWords[chord.Inversion]
                : string.Empty;

            string figure = string.Empty;
            foreach (var pair in ChordInversionKeys.All)
            {
                if (pair.Value.NoteCount != chord.Size || pair.Value.Inversion != chord.Inversion) continue;
                figure = pair.Value.FigureBottom == null
                    ? pair.Value.FigureTop
                    : $"{pair.Value.FigureTop}/{pair.Value.FigureBottom}";
                break;
            }

            string second = figure.Length > 0 ? $"{position} ({figure})" : position;
            return $"{root} {chord.QualityName}\n{second}";
        }

        private static readonly string[] Letters = { "C", "D", "E", "F", "G", "A", "B" };
        private static readonly int[] LetterPcs = { 0, 2, 4, 5, 7, 9, 11 };

        private static string RootName(RecognizedChord chord, KeySignature? key)
        {
            var spellings = ChordSpelling.SpellStack(chord.RootPositionPitches, key);
            Accidental accidental = spellings.Length > 0 ? spellings[0] : Accidental.Natural;
            int offset = accidental switch
            {
                Accidental.DoubleFlat => -2,
                Accidental.Flat => -1,
                Accidental.Sharp => 1,
                Accidental.DoubleSharp => 2,
                _ => 0,
            };
            int letterPc = Pc(chord.RootPitchClass - offset);
            int letter = System.Array.IndexOf(LetterPcs, letterPc);
            if (letter < 0) return chord.RootPitchClass.ToString();

            string sign = accidental switch
            {
                Accidental.DoubleFlat => "𝄫",
                Accidental.Flat => "♭",
                Accidental.Sharp => "♯",
                Accidental.DoubleSharp => "𝄪",
                _ => string.Empty,
            };
            return Letters[letter] + sign;
        }

        private static int Pc(int pitch) => ((pitch % 12) + 12) % 12;
    }
}

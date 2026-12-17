using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Chords
{
    /// <summary>
    /// The four triad qualities the keypad's quality keys build, his assignment of
    /// 2026-08-14: plus builds major, minus minor, times augmented, divide diminished.
    ///
    /// <para>Minor moved to the MINUS key that day, from the Enter key it had been given
    /// on 2026-08-13 — "to feel the least bit intuitive, we are going to have to use the
    /// minus key for minor and the plus key for major." That freed Enter and spent the
    /// minus key, which he had been holding for a quick switch back to the last palette.
    /// </para>
    /// </summary>
    public enum TriadQuality
    {
        Major,
        Minor,
        Augmented,
        Diminished,
    }

    /// <summary>
    /// Builds chords by SUPERPOSITION BY THIRDS — his principle, 2026-08-14.
    ///
    /// <para>The first quality key pressed builds a triad of that quality on the selected
    /// note. Every press after it builds a triad of the named quality whose ROOT is the
    /// THIRD of the chord the press before it built, and the stack takes the new triad's
    /// third and fifth on top. So each press after the first adds exactly one note: press
    /// one gives a triad, press two a seventh chord, press three a ninth, and so on, with
    /// no limit here beyond <see cref="ZyChord.MaxNotes"/> at the far end.</para>
    ///
    /// <para><b>The previous chord's fifth does not survive</b> — it is replaced by the new
    /// triad's third, both sitting a third above the note they share. This is what his
    /// worked examples show and it is the part that would be easy to get wrong by taking
    /// the union of the two chords instead: from C, pressing plus twice gives C E G♯ B, not
    /// C E G G♯ B. His three examples, all from MIDI 60:</para>
    /// <list type="bullet">
    ///   <item><description>plus, plus → C E G♯ B (the G is gone, replaced by G♯)</description></item>
    ///   <item><description>plus, minus → C E G B</description></item>
    ///   <item><description>plus, divide → C E G B♭</description></item>
    /// </list>
    ///
    /// <para>Nothing here touches the composition. It computes pitches and their spelling
    /// and hands back a <see cref="ZyChord"/>; placing that in a bar is a separate step and
    /// is not built (his ruling on what a bar does with a chord is still wanted).</para>
    /// </summary>
    public static class ChordSuperposition
    {
        /// <summary>
        /// A triad quality as the two intervals above its root, in semitones: the third,
        /// then the fifth.
        /// </summary>
        internal static (int Third, int Fifth) IntervalsOf(TriadQuality quality) => quality switch
        {
            TriadQuality.Major => (4, 7),
            TriadQuality.Minor => (3, 7),
            TriadQuality.Augmented => (4, 8),
            TriadQuality.Diminished => (3, 6),
            _ => throw new ArgumentOutOfRangeException(nameof(quality)),
        };

        /// <summary>
        /// The MIDI note numbers of the stack built by pressing <paramref name="qualities"/>
        /// in order on a chord rooted at <paramref name="rootMidiNoteNum"/>, lowest first.
        /// An empty press list gives the root alone, nothing having been built yet.
        /// </summary>
        public static IReadOnlyList<int> BuildPitches(int rootMidiNoteNum, IReadOnlyList<TriadQuality> qualities)
        {
            var stack = new List<int> { rootMidiNoteNum };
            if (qualities == null || qualities.Count == 0) return stack;

            // The note the NEXT press builds its triad on: the third of the chord the last
            // press built. For the first press that is the selected note itself.
            int nextRoot = rootMidiNoteNum;

            for (int i = 0; i < qualities.Count; i++)
            {
                var (third, fifth) = IntervalsOf(qualities[i]);

                // The new triad's third replaces whatever sat above nextRoot — the previous
                // chord's fifth on every press but the first, where there is nothing yet.
                int indexOfRoot = stack.IndexOf(nextRoot);
                if (indexOfRoot >= 0 && indexOfRoot + 1 < stack.Count)
                    stack.RemoveRange(indexOfRoot + 1, stack.Count - indexOfRoot - 1);

                stack.Add(nextRoot + third);
                stack.Add(nextRoot + fifth);

                nextRoot += third;
            }

            return stack;
        }

        /// <summary>
        /// Builds the chord as a <see cref="ZyChord"/>, one <see cref="ZyNote"/> per pitch
        /// at <paramref name="velocity"/>, with the root recorded and the inversion set to
        /// root position — superposition always builds upward from the root, so a stack is
        /// in root position until something inverts it.
        ///
        /// <para>Returns null when the press list is empty or would exceed
        /// <see cref="ZyChord.MaxNotes"/>, rather than handing back a chord missing its top
        /// notes.</para>
        /// </summary>
        public static ZyChord? Build(
            int rootMidiNoteNum,
            IReadOnlyList<TriadQuality> qualities,
            int velocity = 80,
            int channel = 0,
            KeySignature? key = null)
        {
            if (qualities == null || qualities.Count == 0) return null;

            var pitches = BuildPitches(rootMidiNoteNum, qualities);
            if (pitches.Count > ZyChord.MaxNotes) return null;

            var chord = new ZyChord
            {
                Channel = channel,
                RootMidiNoteNum = rootMidiNoteNum,
                Inversion = 0,
            };

            // Spelled per degree against the key in force (his ruling 2026-08-15), not by
            // the quality that built the chord — see ChordSpelling for why the letters come
            // from the stack and the key spells only the root.
            Accidental[] spellings = ChordSpelling.SpellStack(pitches, key);

            for (int i = 0; i < pitches.Count; i++)
            {
                chord.AddNote(new ZyNote
                {
                    MidiNoteNum = Math.Clamp(pitches[i], 0, 127),
                    Velocity = Math.Clamp(velocity, 1, 127),
                    Channel = channel,
                    Accidental = spellings[i],
                });
            }

            return chord;
        }

        /// <summary>
        /// The stack rotated into <paramref name="inversion"/>: 0 root position, 1 first
        /// inversion, and so on. Each step takes the lowest note up an octave, which is what
        /// puts the next chord member in the bass — the third for the first inversion, the
        /// fifth for the second, the seventh for the third.
        ///
        /// <para>An inversion at or past the number of notes wraps back round to root
        /// position an octave higher, so the caller cannot ask for a position the chord does
        /// not have. HIS LIMIT, not enforced here: only triads and seventh chords are to be
        /// offered inversions on the keypad, and no key is assigned to any of them yet.</para>
        /// </summary>
        public static IReadOnlyList<int> Invert(IReadOnlyList<int> pitches, int inversion)
        {
            if (pitches == null || pitches.Count == 0 || inversion <= 0)
                return pitches ?? Array.Empty<int>();

            var rotated = pitches.OrderBy(p => p).ToList();
            for (int i = 0; i < inversion; i++)
            {
                int lowest = rotated[0];
                rotated.RemoveAt(0);
                rotated.Add(lowest + 12);
            }
            return rotated;
        }
    }
}

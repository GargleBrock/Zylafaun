using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Chords
{
    /// <summary>
    /// A placed chord changed in quality or in position, its tones changed where they stand.
    /// <paramref name="Pitches"/> and <paramref name="Spellings"/> run parallel to the tones
    /// the change was asked for; a tone the change leaves alone keeps its pitch and spelling.
    /// </summary>
    /// <param name="Pitches">Each tone's new MIDI note number.</param>
    /// <param name="Spellings">Each tone's new accidental.</param>
    /// <param name="Reading">The chord the new pitches make.</param>
    public sealed record ChangedChord(IReadOnlyList<int> Pitches, IReadOnlyList<Accidental> Spellings, RecognizedChord Reading);

    /// <summary>
    /// D178 second amendment (his order 2026-12-17: "It should indicate the chord state, but,
    /// for example, allow me to click the minus button to change it to a minor chord or change
    /// the inversion"): what the Chords palette's keys do to a chord already placed. Only the
    /// standard triads and seventh chords are changed (<see cref="ChordRecognition"/>), the
    /// chords the keypad names and lights. Every tone keeps its place in the chord's voicing:
    /// a doubling stays a doubling, and a tone moves only as far as the change asks. The view
    /// writes the result into the chord; nothing here touches a chord (D78).
    /// </summary>
    public static class ChordQualityAndPosition
    {
        private static int Pc(int pitch) => ((pitch % 12) + 12) % 12;

        /// <summary>
        /// The chord with its triad (root, third and fifth) made of <paramref name="quality"/>:
        /// every third moves to the new third above the root, every fifth to the new fifth; the
        /// roots and a seventh chord's seventh stay where they are, so a dominant seventh made
        /// minor is a minor seventh. The bass member stays the bass, so the position is kept.
        /// Null, with <paramref name="reason"/> saying why, when the chord is not a standard
        /// triad or seventh chord, is of that quality already, or would not be a standard
        /// seventh chord afterwards (an augmented triad under a minor seventh, for one).
        /// </summary>
        public static ChangedChord? WithQuality(
            IReadOnlyList<int> pitches, IReadOnlyList<Accidental> spellings, TriadQuality quality, out string reason)
        {
            var read = ChordRecognition.Recognize(pitches);
            if (read == null)
            {
                reason = "This chord is not a standard triad or seventh chord; the quality keys change only those.";
                return null;
            }
            if (read.Presses[0] == quality)
            {
                reason = $"The chord's triad is {QualityWord(quality)} already.";
                return null;
            }

            var (third, fifth) = ChordSuperposition.IntervalsOf(quality);
            int oldThird = read.RootPositionPitches[1] - read.RootMidiNoteNum;
            int oldFifth = read.RootPositionPitches[2] - read.RootMidiNoteNum;
            int rootLetter = RootLetter(read, pitches, spellings);

            var newPitches = new int[pitches.Count];
            var newSpellings = new Accidental[pitches.Count];
            for (int i = 0; i < pitches.Count; i++)
            {
                int above = Pc(pitches[i] - read.RootPitchClass);
                int member, shift;
                if (above == Pc(oldThird)) { member = 1; shift = third - oldThird; }
                else if (above == Pc(oldFifth)) { member = 2; shift = fifth - oldFifth; }
                else { member = -1; shift = 0; }

                newPitches[i] = pitches[i] + shift;
                newSpellings[i] = shift == 0
                    ? spellings[i]
                    : ChordSpelling.AccidentalFor(newPitches[i], rootLetter + 2 * member) ?? spellings[i];
            }

            if (newPitches.Any(p => p < 0 || p > 127))
            {
                reason = "The changed chord would leave the keyboard; nothing changed.";
                return null;
            }
            var after = ChordRecognition.Recognize(newPitches);
            if (after == null || after.Size != read.Size)
            {
                reason = $"A {QualityWord(quality)} triad under this chord's seventh is not a standard seventh chord; nothing changed.";
                return null;
            }

            reason = $"The chord is now a {after.QualityName}.";
            return new ChangedChord(newPitches, newSpellings, after);
        }

        /// <summary>
        /// The chord put into the position <paramref name="numberKey"/> names (the keypad's 1 to
        /// 7, <see cref="ChordInversionKeys"/>), with the member that position names in the bass.
        /// The other tones keep the voicing they have. Two ways are tried and the one whose bass
        /// lies nearer the old bass is taken, the first when they are as near: the tones below the
        /// new bass note go up by octaves above it (as the keypad turns a chord it is building),
        /// or the new bass note goes down by octaves below them all. A tone that would land on a
        /// pitch the chord holds goes up a further octave. Null, with <paramref name="reason"/>
        /// saying why, when the chord is not a standard triad or seventh chord, the key names a
        /// position of another size, the chord stands in that position already, or the chord
        /// divides the octave equally (an augmented triad, a diminished seventh), whose bass is
        /// always read as its root.
        /// </summary>
        public static ChangedChord? InPosition(
            IReadOnlyList<int> pitches, IReadOnlyList<Accidental> spellings, int numberKey, out string reason)
        {
            var read = ChordRecognition.Recognize(pitches);
            if (read == null)
            {
                reason = "This chord is not a standard triad or seventh chord; the position keys change only those.";
                return null;
            }
            if (ChordInversionKeys.For(numberKey) is not { } wanted)
            {
                reason = $"The {numberKey} key carries no position.";
                return null;
            }
            if (wanted.NoteCount != read.Size)
            {
                reason = read.Size == 3
                    ? "This chord is a triad; that key is for a seventh chord."
                    : "This chord is a seventh chord; that key is for a triad.";
                return null;
            }
            if (wanted.Inversion == read.Inversion)
            {
                reason = "The chord is in that position already.";
                return null;
            }

            int bassPc = Pc(read.RootPositionPitches[wanted.Inversion]);
            int oldBass = pitches.Min();
            int newBass = pitches.Where(p => Pc(p) == bassPc).Min();

            var raised = RaiseBelow(pitches, newBass);
            var lowered = LowerBass(pitches, newBass);
            var candidates = new[] { raised, lowered }
                .Where(c => c != null && c.All(p => p >= 0 && p <= 127))
                .Select(c => c!)
                .OrderBy(c => Math.Abs(c.Min() - oldBass))
                .ToList();
            if (candidates.Count == 0)
            {
                reason = "The chord would leave the keyboard in that position; nothing changed.";
                return null;
            }

            var newPitches = candidates[0];
            var after = ChordRecognition.Recognize(newPitches);
            if (after == null || after.Inversion != wanted.Inversion)
            {
                reason = $"A {read.QualityName} divides the octave equally: its bass is always read as its root, so it has no other position.";
                return null;
            }

            reason = $"The chord is now in {wanted.Name.Substring(wanted.Name.IndexOf(", ") + 2)}.";
            return new ChangedChord(newPitches, spellings.ToArray(), after);
        }

        // Every tone below the new bass note goes up by octaves until it lies above it.
        private static int[] RaiseBelow(IReadOnlyList<int> pitches, int newBass)
        {
            var result = pitches.ToArray();
            var held = new HashSet<int>(pitches.Where(p => p >= newBass));
            for (int i = 0; i < result.Length; i++)
            {
                if (result[i] >= newBass) continue;
                int p = result[i];
                while (p < newBass || held.Contains(p)) p += 12;
                held.Add(p);
                result[i] = p;
            }
            return result;
        }

        // The new bass note goes down by octaves until it lies below every other tone.
        private static int[]? LowerBass(IReadOnlyList<int> pitches, int newBass)
        {
            int index = -1;
            for (int i = 0; i < pitches.Count; i++)
                if (pitches[i] == newBass) { index = i; break; }
            if (index < 0) return null;

            int lowestOther = pitches.Where((p, i) => i != index).Min();
            int p = newBass;
            while (p >= lowestOther) p -= 12;
            var result = pitches.ToArray();
            result[index] = p;
            return result;
        }

        // The root's letter as the chord writes it: a root tone's own spelling, so C♯ stays C♯.
        private static int RootLetter(RecognizedChord read, IReadOnlyList<int> pitches, IReadOnlyList<Accidental> spellings)
        {
            for (int i = 0; i < pitches.Count; i++)
                if (pitches[i] == read.RootMidiNoteNum)
                    return ChordSpelling.LetterOf(pitches[i], spellings[i]);
            return ChordSpelling.LetterOf(read.RootMidiNoteNum, ChordSpelling.SpellStack(read.RootPositionPitches, null)[0]);
        }

        private static string QualityWord(TriadQuality quality) => quality switch
        {
            TriadQuality.Major => "major",
            TriadQuality.Minor => "minor",
            TriadQuality.Augmented => "augmented",
            _ => "diminished",
        };
    }
}

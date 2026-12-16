using System;
using System.Collections.Generic;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The Notation tab's pitch edit (ruling D397, 2026-10-23): a notehead dragged up or
    /// down the staff moves its note one staff position per step, landing on the destination
    /// letter's own pitch under the key or mode in force (<see cref="StaffLetterMap"/>).
    /// Applied to the model notes themselves — the engraving is a projection and redraws
    /// afterwards; a tied chain is one sound and moves whole. Pure model operations, so a
    /// caller with no window can drive them (D78); the gesture, the undo recording and the
    /// redraw are the view's.
    /// </summary>
    public static class NotationPitchEdit
    {
        /// <summary>
        /// False for a note that stands in no bar. The engraving shows a chord as its tones,
        /// and those are CLONES of the chord's notes (<see cref="SoundingNoteExpansion"/>), not
        /// events of a bar — so a chord's tone cannot be edited here yet; moving one would have
        /// to go through the chord.
        /// </summary>
        public static bool CanEdit(ZyNote note) => note.OwningBar != null;

        /// <summary>The segments of the note's tied chain, in order — the note alone when it is not tied or not found.</summary>
        public static List<ZyNote> Chain(IList<Measure> measures, ZyNote note)
        {
            try
            {
                var chain = StreamPush.TiedChain(measures, note);
                if (chain.Contains(note)) return chain;
            }
            catch (Exception)
            {
                // A malformed chain: the note alone.
            }
            return new List<ZyNote> { note };
        }

        /// <summary>
        /// Puts the note — every segment of its tied chain — on the pitch
        /// <paramref name="steps"/> staff positions from where it stood when the gesture began
        /// (<paramref name="originalMidi"/>, <paramref name="originalSpelling"/>), and writes
        /// the spelling the destination letter needs: sharp where the letter is raised, the
        /// flat default otherwise. The same step count always gives the same pitch, and zero
        /// restores the original pitch and spelling. Returns the pitch now standing, or null
        /// when the note cannot be edited.
        /// </summary>
        public static int? SetSteps(IList<Measure> measures, ZyNote note, int originalMidi, Accidental originalSpelling,
            int steps, StaffLetterMap letters)
        {
            if (!CanEdit(note)) return null;
            int target = steps == 0 ? originalMidi : letters.Step(originalMidi, originalSpelling, steps);
            var spelling = steps == 0
                ? originalSpelling
                : letters.Place(target, Accidental.Natural).Offset > 0 ? Accidental.Sharp : Accidental.Natural;
            foreach (var segment in Chain(measures, note))
            {
                segment.MidiNoteNum = target;
                segment.Accidental = spelling;
                if (steps != 0) segment.IsSpellingManual = false;   // the manual choice was about the old pitch (D142 first amendment)
            }
            return target;
        }

        /// <summary>
        /// Marks the note's chain as moved by the user's hand (D141). Called once the gesture
        /// has ended on a pitch other than the original — a drag that returns to its start
        /// marks nothing.
        /// </summary>
        public static void MarkUserSet(IList<Measure> measures, ZyNote note)
        {
            foreach (var segment in Chain(measures, note)) segment.AlteredByUser = true;
        }
    }
}

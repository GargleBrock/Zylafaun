using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// The row operations the Motivic Row Studio window's transformation
    /// buttons combine (his order 2026-08-10, D130): pure pitch computation,
    /// callable with no window (D78), so the same math backs both the
    /// button-driven display and any future non-UI caller.
    ///
    /// Retrograde reads the row's order positions back to front. Inversion
    /// mirrors every pitch around the row's own first pitch — the standard
    /// twelve-tone definition, matching <c>TwelveToneRowDialog.ComputeInvertedSeries</c>'s
    /// own axis-mirror math — so the first note is the one pitch Inversion
    /// never moves. Retrograde-Inversion is not a third function: it is
    /// <c>Inversion(Retrograde(row))</c>, mirroring the ALREADY-REVERSED row
    /// around ITS OWN first pitch (the original row's last pitch) — his
    /// words, "down-arrow and left-arrow inverts the reverse order row."
    /// </summary>
    internal static class RowForms
    {
        internal static IReadOnlyList<int> Retrograde(IReadOnlyList<int> pitches)
            => pitches.Reverse().ToArray();

        internal static IReadOnlyList<int> Inversion(IReadOnlyList<int> pitches)
        {
            if (pitches.Count == 0) return pitches;
            int axis = pitches[0];
            return pitches.Select(p => 2 * axis - p).ToArray();
        }

        /// <summary>
        /// <paramref name="pitches"/> shifted by a single whole-octave amount
        /// — every pitch by the SAME number of octaves, so the intervals
        /// between them are untouched — chosen to bring their average as
        /// close as possible to <paramref name="reference"/>'s own average
        /// (his order 2026-08-10: "if a transformation substantially changes
        /// the tessitura of the spans, transpose them by octaves as needed to
        /// place them closer to their original tessituras"). Each pitch's
        /// pitch class is unchanged — only its octave moves — so a
        /// transformation's own pitch classes (Inversion's in particular,
        /// which are generally not the row's own) are exactly preserved; this
        /// only chooses which octave they sound in.
        /// </summary>
        internal static IReadOnlyList<int> OctaveFoldToward(IReadOnlyList<int> pitches, IReadOnlyList<int> reference)
        {
            if (pitches.Count == 0 || reference.Count == 0) return pitches;
            double shiftOctaves = (reference.Average() - pitches.Average()) / 12.0;
            int shift = 12 * (int)System.Math.Round(shiftOctaves, System.MidpointRounding.AwayFromZero);
            return shift == 0 ? pitches : pitches.Select(p => p + shift).ToArray();
        }
    }
}

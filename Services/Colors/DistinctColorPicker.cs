using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Colors
{
    /// <summary>
    /// Picks colors that are as easy as possible to tell from one another and from a
    /// set of colors already in use. The method put to him on 2026-10-22 and ordered
    /// built on 2026-10-23 (D252 seventh amendment): distances are measured in OKLab,
    /// and each pick is the candidate FARTHEST from everything chosen so far — the
    /// colors already taken and the picks before it — where "farthest" means the
    /// candidate whose nearest neighbor in that set is the most distant (the maximin,
    /// or farthest-point, choice).
    /// <para>
    /// The picks come out in order of distinctness, the first the most distinct, and
    /// an earlier pick never changes when more picks are asked for: asking for n+1
    /// colors gives the n colors asked for before and one more. So a table built
    /// from these keeps its colors when a new entry is appended to it.
    /// </para>
    /// </summary>
    public static class DistinctColorPicker
    {
        /// <summary>
        /// Picks <paramref name="count"/> colors from <paramref name="candidates"/>,
        /// each the farthest from the <paramref name="taken"/> colors and from the
        /// picks before it. Deterministic: a tie goes to the earlier candidate. With
        /// nothing taken, the first pick is the first candidate. Fewer than
        /// <paramref name="count"/> are returned only when the candidates run out of
        /// colors that differ from everything already chosen.
        /// </summary>
        public static IReadOnlyList<RgbColor> Pick(
            int count, IReadOnlyList<RgbColor> taken, IReadOnlyList<RgbColor> candidates)
        {
            ArgumentNullException.ThrowIfNull(taken);
            ArgumentNullException.ThrowIfNull(candidates);
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count), count, "A count cannot be negative.");

            var picks = new List<RgbColor>(count);
            if (count == 0 || candidates.Count == 0) return picks;

            var labs = new OkLabColor[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
                labs[i] = OkLab.FromSrgb(candidates[i]);

            // For each candidate, how far its nearest chosen color stands. Updated
            // with every pick, so each round costs one pass over the candidates.
            var nearest = new double[candidates.Count];
            Array.Fill(nearest, double.PositiveInfinity);
            foreach (var color in taken)
                Approach(nearest, labs, OkLab.FromSrgb(color));

            for (int k = 0; k < count; k++)
            {
                int best = 0;
                for (int i = 1; i < nearest.Length; i++)
                    if (nearest[i] > nearest[best]) best = i;

                // Every remaining candidate coincides with a chosen color.
                if (nearest[best] <= 0) break;

                picks.Add(candidates[best]);
                Approach(nearest, labs, labs[best]);
            }

            return picks;
        }

        /// <summary>
        /// The candidates: every color on a grid through the sRGB cube, the grid
        /// stepping <paramref name="step"/> per channel from 0 (255 is on the grid
        /// when the step divides it), keeping the colors at least
        /// <paramref name="minLightness"/> light and at least
        /// <paramref name="minChroma"/> vivid in OKLab. The two floors leave out the
        /// dark colors that a thin line on a dark surface cannot show and the grays
        /// that read as no color at all.
        /// </summary>
        public static IReadOnlyList<RgbColor> CandidateGrid(int step, double minLightness, double minChroma)
        {
            if (step < 1 || step > 255) throw new ArgumentOutOfRangeException(nameof(step), step, "The step runs 1 to 255.");

            var grid = new List<RgbColor>();
            for (int r = 0; r <= 255; r += step)
                for (int g = 0; g <= 255; g += step)
                    for (int b = 0; b <= 255; b += step)
                    {
                        var color = new RgbColor((byte)r, (byte)g, (byte)b);
                        var lab = OkLab.FromSrgb(color);
                        if (lab.L >= minLightness && lab.Chroma >= minChroma)
                            grid.Add(color);
                    }

            return grid;
        }

        /// <summary>Lowers each candidate's nearest-chosen distance for one more chosen color.</summary>
        private static void Approach(double[] nearest, OkLabColor[] labs, OkLabColor chosen)
        {
            for (int i = 0; i < labs.Length; i++)
            {
                double d = OkLab.Distance(labs[i], chosen);
                if (d < nearest[i]) nearest[i] = d;
            }
        }
    }
}

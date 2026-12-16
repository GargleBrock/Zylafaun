using System;

namespace Zylafaun.Services.Generators.Periodicity
{
    /// <summary>
    /// How long an event of the resultant is written, given how many lattice positions
    /// pass between it and the next attack. The named settings of the transform.
    /// <para><see cref="Scale"/> multiplies the measured gap before anything else: 1.0
    /// writes each event right up to the next attack, below 1.0 detaches the events
    /// from one another (shorter written values, the remainder read as silence), above
    /// 1.0 writes them longer than their gap. <see cref="MinGridSteps"/> is the
    /// shortest an event may be written, <see cref="MaxGridSteps"/> the longest (0 =
    /// no ceiling). <see cref="SnapToNotatable"/> rounds the result down to a value
    /// that can be written as one note — a plain or single-dotted value — instead of an
    /// arbitrary count of positions.</para>
    /// <para>FIRST CUT: these defaults are a starting point, not a user ruling. The
    /// defaults are deliberately the plain reading — each event lasts until the next
    /// attack, snapped to something writable.</para>
    /// </summary>
    public sealed record ResultantLengthPolicy(
        double Scale = 1.0,
        int MinGridSteps = 1,
        int MaxGridSteps = 0,
        bool SnapToNotatable = true)
    {
        public static ResultantLengthPolicy Default { get; } = new();
    }

    /// <summary>
    /// The transform from consecutive attacks to written event lengths, for the
    /// one-line percussion staff. Pure and deterministic.
    /// <para>The resultant arrives as bare onset positions, which carry no length of
    /// their own; a single line has to write each event as some note value. The measure
    /// taken is the count of lattice positions from one attack to the next consecutive
    /// attack — the gap — which <see cref="ResultantLengthPolicy"/> then scales, bounds
    /// and rounds to a writable value.</para>
    /// </summary>
    public static class ResultantEventLength
    {
        /// <summary>
        /// Lengths writable as ONE note on a lattice of equal positions: the plain
        /// values 1, 2, 4, 8, 16, 32 positions and the single-dotted 3, 6, 12, 24.
        /// Anything else needs a tie, which this transform does not write.
        /// </summary>
        private static readonly int[] NotatableSteps = { 1, 2, 3, 4, 6, 8, 12, 16, 24, 32 };

        /// <summary>
        /// The written length, in lattice positions, of an event whose next attack is
        /// <paramref name="gapToNextAttack"/> positions away. The final event of a span
        /// passes the distance to the end of the span.
        /// </summary>
        public static int InGridSteps(int gapToNextAttack, ResultantLengthPolicy? policy = null)
        {
            policy ??= ResultantLengthPolicy.Default;
            if (gapToNextAttack < 1) return Math.Max(1, policy.MinGridSteps);

            int floor = Math.Max(1, policy.MinGridSteps);
            double scaled = gapToNextAttack * Math.Max(0, policy.Scale);
            int steps = (int)Math.Round(scaled, MidpointRounding.AwayFromZero);

            if (policy.MaxGridSteps > 0) steps = Math.Min(steps, policy.MaxGridSteps);
            steps = Math.Max(steps, floor);

            return policy.SnapToNotatable ? SnapDown(steps, floor) : steps;
        }

        /// <summary>
        /// The largest writable length no longer than <paramref name="steps"/>, never
        /// going below <paramref name="floor"/>. Rounding DOWN keeps an event from
        /// being written past the attack that follows it.
        /// </summary>
        private static int SnapDown(int steps, int floor)
        {
            int best = NotatableSteps[0];
            foreach (int candidate in NotatableSteps)
                if (candidate <= steps) best = candidate;

            // Past the longest single writable value, keep whole multiples of it rather
            // than collapsing a very long event down to 32 positions.
            int longest = NotatableSteps[^1];
            if (steps > longest) best = steps / longest * longest;

            return Math.Max(best, floor);
        }
    }
}

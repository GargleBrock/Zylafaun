using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Periodicity
{
    /// <summary>
    /// One regular pulse stream — an impulse clock. Its <see cref="Period"/> is an
    /// integer count of lattice positions between strikes (the caller maps a position
    /// to an actual note value). This is the input a clock-rate control supplies.
    /// <para><see cref="Phase"/> offsets where the clock's strikes fall: period 5,
    /// phase 2 strikes at 2, 7, 12, … instead of 0, 5, 10, …. Because the clock is
    /// periodic, a phase is only meaningful modulo the period — phase 7 on period 5
    /// is the same clock as phase 2 — so generation reduces it that way and the whole
    /// span is always covered from the first reduced position. Default 0 (in phase).
    /// A silent clock's phase is ignored.</para>
    /// <para>Period 0 is the SILENT clock: the clock is present but strikes nothing.
    /// It contributes no onset, does not enter the cycle length, and does not count
    /// toward <see cref="PeriodicityPattern.MaxCoincidence"/> — so silencing a clock
    /// leaves the remaining clocks' accent scale exactly as it would be had that clock
    /// never been there. This is how a clock is turned off without removing its
    /// control or its display row.</para>
    /// </summary>
    public readonly record struct ImpulseClock(int Period, int Phase = 0)
    {
        public int Period { get; init; } = Period >= 0
            ? Period
            : throw new ArgumentOutOfRangeException(nameof(Period), "Clock period must be ≥ 0 (0 = silent).");

        public int Phase { get; init; } = Phase >= 0
            ? Phase
            : throw new ArgumentOutOfRangeException(nameof(Phase), "Clock phase must be ≥ 0.");

        /// <summary>True when this clock strikes at all — that is, when it is not silent.</summary>
        public bool Strikes => Period >= 1;

        /// <summary>The position of this clock's first strike: the phase reduced modulo the period.</summary>
        public int FirstStrike => Strikes ? Phase % Period : 0;
    }

    /// <summary>
    /// A repeating rhythm as onsets over a cycle — the durable object. It carries the
    /// union of every clock's strikes across the span (<see cref="Onsets"/>), how many
    /// clocks land on each onset (<see cref="Coincidence"/>, the natural accent), each
    /// clock's own strike train (<see cref="ClockOnsets"/>), and the true repeat length
    /// (<see cref="CycleLength"/> = the least common multiple of the periods). Interference
    /// by impulse clocks is one way to make one of these; the object does not depend on it.
    /// </summary>
    public sealed class PeriodicityPattern
    {
        public required int Span { get; init; }
        public required int CycleLength { get; init; }
        public required IReadOnlyList<ImpulseClock> Clocks { get; init; }
        public required IReadOnlyList<int> Onsets { get; init; }
        public required IReadOnlyList<int> Coincidence { get; init; }
        public required IReadOnlyList<IReadOnlyList<int>> ClockOnsets { get; init; }

        /// <summary>
        /// The top of the accent scale — every STRIKING clock at once. With all phases 0
        /// this occurs at the cycle start; unequal phases can make it unreachable, but the
        /// ceiling stays fixed so an accent's meaning does not shift when a phase changes.
        /// Silent clocks (period 0) are excluded: they can never land on an onset, so
        /// counting them would put a ceiling on the scale that no onset could ever reach.
        /// </summary>
        public int MaxCoincidence => Clocks.Count(c => c.Strikes);
    }

    /// <summary>
    /// Generates a <see cref="PeriodicityPattern"/> from a set of impulse clocks over a
    /// span of lattice positions. Pure and deterministic: same clocks + span → same
    /// pattern, no seed. Every striking clock strikes at its reduced phase, then every
    /// period after, below the span; the union is the resultant, and each onset's
    /// coincidence count is how many clocks struck it (with all phases 0, every striking
    /// clock coincides at position 0). A silent clock
    /// (period 0) takes no part in any of that but keeps its index. Interference only —
    /// accent policy, note values, meter, and rest placement are the caller's, downstream.
    /// </summary>
    public static class PeriodicityRhythm
    {
        public static PeriodicityPattern Generate(IReadOnlyList<ImpulseClock> clocks, int span)
        {
            ArgumentNullException.ThrowIfNull(clocks);
            if (span < 1) throw new ArgumentOutOfRangeException(nameof(span), "Span must be ≥ 1 position.");

            if (clocks.Count == 0)
            {
                return new PeriodicityPattern
                {
                    Span = span,
                    CycleLength = 1,
                    Clocks = Array.Empty<ImpulseClock>(),
                    Onsets = Array.Empty<int>(),
                    Coincidence = Array.Empty<int>(),
                    ClockOnsets = Array.Empty<IReadOnlyList<int>>()
                };
            }

            // Each clock's own strike train, and a per-position coincidence tally. A
            // silent clock (period 0) keeps its place in the list with an empty train,
            // so ClockOnsets stays index-aligned with Clocks and a caller's display row
            // per clock does not move when a clock is silenced.
            var clockOnsets = new List<IReadOnlyList<int>>(clocks.Count);
            int[] tally = new int[span];
            foreach (var clock in clocks)
            {
                if (!clock.Strikes)
                {
                    clockOnsets.Add(Array.Empty<int>());
                    continue;
                }

                var strikes = new List<int>();
                for (int pos = clock.FirstStrike; pos < span; pos += clock.Period)
                {
                    strikes.Add(pos);
                    tally[pos]++;
                }
                clockOnsets.Add(strikes);
            }

            var onsets = new List<int>();
            var coincidence = new List<int>();
            for (int pos = 0; pos < span; pos++)
            {
                if (tally[pos] > 0)
                {
                    onsets.Add(pos);
                    coincidence.Add(tally[pos]);
                }
            }

            // Cycle length over the STRIKING clocks only. A silent clock has no period
            // to reconcile, and folding its 0 in would collapse the least common
            // multiple to 0. With every clock silent the cycle is 1, as for no clocks.
            long cycle = 1;
            foreach (var clock in clocks)
                if (clock.Strikes) cycle = Lcm(cycle, clock.Period);

            return new PeriodicityPattern
            {
                Span = span,
                CycleLength = (int)Math.Min(cycle, int.MaxValue),
                Clocks = clocks.ToArray(),
                Onsets = onsets,
                Coincidence = coincidence,
                ClockOnsets = clockOnsets
            };
        }

        private static long Gcd(long a, long b)
        {
            while (b != 0) { (a, b) = (b, a % b); }
            return a < 0 ? -a : a;
        }

        private static long Lcm(long a, long b) => a == 0 || b == 0 ? 0 : a / Gcd(a, b) * b;
    }
}

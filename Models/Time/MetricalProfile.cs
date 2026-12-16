using System;
using System.Collections.Immutable;

namespace Zylafaun.Models.Time
{
    /// <summary>
    /// Optional, locally-derived metrical perception over chronon positions.
    /// This does not imply meter is primary; it is a query layer consumers may use for scoring/placement.
    /// </summary>
    public sealed class MetricalProfile
    {
        public static readonly MetricalProfile Neutral = new(
            label: "Neutral",
            cycles: ImmutableArray<MetricalCycle>.Empty);

        public string Label { get; }
        public ImmutableArray<MetricalCycle> Cycles { get; }

        public MetricalProfile(string label, ImmutableArray<MetricalCycle> cycles)
        {
            Label = string.IsNullOrWhiteSpace(label) ? "Unnamed" : label;
            Cycles = cycles.IsDefault ? ImmutableArray<MetricalCycle>.Empty : cycles;
        }

        /// <summary>
        /// Returns a non-negative salience value at a given chronon position.
        /// 0 indicates neutral/unknown. Larger values indicate stronger perceived structural points.
        /// </summary>
        public double GetStrength(long position)
        {
            if (Cycles.IsDefaultOrEmpty) return 0.0;

            double sum = 0.0;
            foreach (var c in Cycles)
            {
                sum += c.GetStrength(position);
            }
            return sum;
        }
    }

    public readonly record struct MetricalCycle(
        long Origin,
        long Period,
        ImmutableArray<long> Accents,
        double Weight = 1.0)
    {
        public double GetStrength(long position)
        {
            if (Period <= 0) return 0.0;
            if (Accents.IsDefaultOrEmpty) return 0.0;
            if (Weight <= 0.0) return 0.0;

            long offset = position - Origin;
            long mod = offset % Period;
            if (mod < 0) mod += Period;

            for (int i = 0; i < Accents.Length; i++)
            {
                if (Accents[i] == mod)
                    return Weight;
            }

            return 0.0;
        }
    }
}

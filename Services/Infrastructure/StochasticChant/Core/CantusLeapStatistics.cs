using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    internal sealed record CantusLeapStatistics(
        int MelodyCount,
        int TotalIntervals,
        double LeapRate,
        double ConsecutiveLeapRate,
        double HealedLeapRate,
        int P95AbsStep,
        int MaxAbsStepObserved);

    internal static class CantusLeapStatisticsExtractor
    {
        public static IReadOnlyDictionary<int, CantusLeapStatistics> Compute(CantusMelodyCorpus corpus)
        {
            if (corpus.Melodies.IsDefaultOrEmpty)
                return ImmutableDictionary<int, CantusLeapStatistics>.Empty;

            var dict = new Dictionary<int, CantusLeapStatistics>();

            foreach (var g in corpus.Melodies.GroupBy(m => m.Mode))
            {
                dict[g.Key] = ComputeForMode(g);
            }

            return dict;
        }

        private static CantusLeapStatistics ComputeForMode(IEnumerable<CantusMelodyEntry> melodies)
        {
            int melodyCount = 0;
            int totalIntervals = 0;
            int leaps = 0;
            int consecutiveLeaps = 0;
            int leapFollowedByHealing = 0;
            int maxAbsStep = 0;

            var absSteps = new List<int>();

            foreach (var m in melodies)
            {
                melodyCount++;

                var steps = m.RelativeSteps;
                if (steps.IsDefaultOrEmpty)
                    continue;

                int prevWasLeap = 0;
                int lastLeapDelta = 0;

                for (int i = 0; i < steps.Length; i++)
                {
                    int d = steps[i];
                    int ad = Math.Abs(d);
                    maxAbsStep = Math.Max(maxAbsStep, ad);
                    absSteps.Add(ad);

                    totalIntervals++;

                    bool isLeap = ad >= 2;
                    if (isLeap)
                    {
                        leaps++;
                        if (prevWasLeap == 1)
                            consecutiveLeaps++;
                        prevWasLeap = 1;
                        lastLeapDelta = d;
                    }
                    else
                    {
                        // Healing proxy: after a leap, a step in opposite direction.
                        if (prevWasLeap == 1 && ad == 1)
                        {
                            if ((lastLeapDelta > 0 && d < 0) || (lastLeapDelta < 0 && d > 0))
                                leapFollowedByHealing++;
                        }

                        prevWasLeap = 0;
                        lastLeapDelta = 0;
                    }
                }
            }

            absSteps.Sort();
            int p95 = absSteps.Count == 0
                ? 3
                : absSteps[(int)Math.Clamp(Math.Floor(absSteps.Count * 0.95), 0, absSteps.Count - 1)];

            double leapRate = totalIntervals == 0 ? 0.0 : (double)leaps / totalIntervals;
            double consecutiveRate = leaps == 0 ? 0.0 : (double)consecutiveLeaps / leaps;
            double healedRate = leaps == 0 ? 0.0 : (double)leapFollowedByHealing / leaps;

            return new CantusLeapStatistics(
                MelodyCount: melodyCount,
                TotalIntervals: totalIntervals,
                LeapRate: leapRate,
                ConsecutiveLeapRate: consecutiveRate,
                HealedLeapRate: healedRate,
                P95AbsStep: p95,
                MaxAbsStepObserved: maxAbsStep);
        }
    }
}

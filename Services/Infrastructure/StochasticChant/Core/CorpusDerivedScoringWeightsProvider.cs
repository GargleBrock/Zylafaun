using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    public static class CorpusDerivedScoringWeightsProvider
    {
        private static readonly ImmutableDictionary<int, ScoringWeights> HardcodedFallback =
            new Dictionary<int, ScoringWeights>
            {
                // Keep close to ScoringWeights defaults; vary slightly by mode so preset changes are observable.
                { 1, new ScoringWeights { StepBonus = 5.0f, DirectionChangePenalty = -1.0f, NewExtremePenalty = -3.0f, DirectionalRunBonus = 2.0f } },
                { 2, new ScoringWeights { StepBonus = 5.1f, DirectionChangePenalty = -1.1f, NewExtremePenalty = -3.1f, DirectionalRunBonus = 2.0f } },
                { 3, new ScoringWeights { StepBonus = 5.2f, DirectionChangePenalty = -1.2f, NewExtremePenalty = -3.2f, DirectionalRunBonus = 1.9f } },
                { 4, new ScoringWeights { StepBonus = 5.1f, DirectionChangePenalty = -1.1f, NewExtremePenalty = -3.2f, DirectionalRunBonus = 1.9f } },
                { 5, new ScoringWeights { StepBonus = 5.0f, DirectionChangePenalty = -1.0f, NewExtremePenalty = -3.0f, DirectionalRunBonus = 2.0f } },
                { 6, new ScoringWeights { StepBonus = 5.0f, DirectionChangePenalty = -1.1f, NewExtremePenalty = -3.1f, DirectionalRunBonus = 2.0f } },
                { 7, new ScoringWeights { StepBonus = 5.0f, DirectionChangePenalty = -1.0f, NewExtremePenalty = -3.0f, DirectionalRunBonus = 2.1f } },
                { 8, new ScoringWeights { StepBonus = 5.0f, DirectionChangePenalty = -1.1f, NewExtremePenalty = -3.1f, DirectionalRunBonus = 2.0f } }
            }.ToImmutableDictionary();

        private static readonly Lazy<ImmutableDictionary<int, ScoringWeights>> Cache = new(BuildInternal);

        public static ScoringWeights GetForModeOrFallback(int mode)
        {
            if (Cache.Value.TryGetValue(mode, out var w))
                return Clone(w);

            if (HardcodedFallback.TryGetValue(mode, out var fallback))
                return Clone(fallback);

            return ScoringWeights.CreateDefault();
        }

        private static ImmutableDictionary<int, ScoringWeights> BuildInternal()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return HardcodedFallback;

            var perMode = corpus.Melodies
                .GroupBy(m => m.Mode)
                .ToDictionary(g => g.Key, g => DeriveFromMelodies(g));

            if (perMode.Count == 0)
                return HardcodedFallback;

            var dict = new Dictionary<int, ScoringWeights>();
            for (int mode = 1; mode <= 8; mode++)
            {
                if (perMode.TryGetValue(mode, out var w))
                    dict[mode] = w;
                else if (HardcodedFallback.TryGetValue(mode, out var fb))
                    dict[mode] = fb;
            }

            return dict.ToImmutableDictionary();
        }

        private static ScoringWeights DeriveFromMelodies(IEnumerable<CantusMelodyEntry> melodies)
        {
            // Heuristic, theory-agnostic fitting from interval deltas (`RelativeSteps`).
            int step = 0;
            int leap = 0;
            int dirChanges = 0;
            int intervals = 0;
            int maxRange = 0;

            foreach (var m in melodies)
            {
                var steps = m.RelativeSteps;
                if (steps.IsDefaultOrEmpty)
                    continue;

                int pos = 0;
                int localMin = 0;
                int localMax = 0;

                int prevDelta = 0;
                for (int i = 0; i < steps.Length; i++)
                {
                    int d = steps[i];
                    int ad = Math.Abs(d);

                    intervals++;
                    if (ad <= 1) step++; else leap++;

                    if (i > 0)
                    {
                        if ((prevDelta > 0 && d < 0) || (prevDelta < 0 && d > 0))
                            dirChanges++;
                    }
                    prevDelta = d;

                    pos += d;
                    localMin = Math.Min(localMin, pos);
                    localMax = Math.Max(localMax, pos);
                }

                maxRange = Math.Max(maxRange, localMax - localMin);
            }

            double stepRate = intervals == 0 ? 0.75 : (double)step / intervals;
            double dirChangeRate = intervals <= 1 ? 0.2 : (double)dirChanges / (intervals - 1);

            var w = ScoringWeights.CreateDefault();

            w.StepBonus = (float)Math.Clamp(4.0 + stepRate * 3.0, 4.0, 8.0);

            // Default is -1.0. If many direction changes appear in corpus, penalize less strongly.
            w.DirectionChangePenalty = (float)Math.Clamp(-1.3 + dirChangeRate * 0.8, -1.3, -0.3);

            // Larger typical range => slightly less penalty for extremes.
            w.NewExtremePenalty = (float)Math.Clamp(-3.8 + Math.Clamp(maxRange, 4, 14) * 0.1, -3.8, -2.0);

            w.DirectionalRunBonus = (float)Math.Clamp(1.6 + (1.0 - dirChangeRate) * 1.0, 1.6, 3.0);

            return w;
        }

        private static ScoringWeights Clone(ScoringWeights w)
        {
            return new ScoringWeights
            {
                StepBonus = w.StepBonus,
                LeapPenaltyBase = w.LeapPenaltyBase,
                RepeatPenalty = w.RepeatPenalty,
                DirectionChangePenalty = w.DirectionChangePenalty,
                DirectionalRunBonus = w.DirectionalRunBonus,
                ApexOvershootPenalty = w.ApexOvershootPenalty,
                NewExtremePenalty = w.NewExtremePenalty,
                DegreePreferenceWeight = w.DegreePreferenceWeight,
                CadenceLockBonus = w.CadenceLockBonus,
                CadenceDeviationPenalty = w.CadenceDeviationPenalty,
                MetricalSalienceWeight = w.MetricalSalienceWeight
            };
        }
    }
}

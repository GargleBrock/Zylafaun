using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    public static class CorpusDerivedLeapPolicyProvider
    {
        private static readonly ImmutableDictionary<int, LeapPolicy> HardcodedFallback =
            new Dictionary<int, LeapPolicy>
            {
                // Conservative defaults (close to CreateSoftMode()) but per-mode varied slightly so UI changes are visible.
                { 1, new LeapPolicy { StrictMode = false, MaxAllowedLeapSize = 4, SmallLeapPenalty = -2.0f, MediumLeapPenalty = -5.0f, LargeLeapPenalty = -10.0f, UnhealedLeapPenalty = -8.0f } },
                { 2, new LeapPolicy { StrictMode = false, MaxAllowedLeapSize = 4, SmallLeapPenalty = -2.2f, MediumLeapPenalty = -5.2f, LargeLeapPenalty = -10.5f, UnhealedLeapPenalty = -8.2f } },
                { 3, new LeapPolicy { StrictMode = false, MaxAllowedLeapSize = 3, SmallLeapPenalty = -2.3f, MediumLeapPenalty = -5.5f, LargeLeapPenalty = -11.0f, UnhealedLeapPenalty = -8.5f } },
                { 4, new LeapPolicy { StrictMode = false, MaxAllowedLeapSize = 3, SmallLeapPenalty = -2.3f, MediumLeapPenalty = -5.7f, LargeLeapPenalty = -11.5f, UnhealedLeapPenalty = -8.7f } },
                { 5, new LeapPolicy { StrictMode = false, MaxAllowedLeapSize = 4, SmallLeapPenalty = -2.0f, MediumLeapPenalty = -5.0f, LargeLeapPenalty = -10.0f, UnhealedLeapPenalty = -8.0f } },
                { 6, new LeapPolicy { StrictMode = false, MaxAllowedLeapSize = 4, SmallLeapPenalty = -2.1f, MediumLeapPenalty = -5.2f, LargeLeapPenalty = -10.4f, UnhealedLeapPenalty = -8.1f } },
                { 7, new LeapPolicy { StrictMode = false, MaxAllowedLeapSize = 4, SmallLeapPenalty = -2.0f, MediumLeapPenalty = -5.0f, LargeLeapPenalty = -10.0f, UnhealedLeapPenalty = -8.0f } },
                { 8, new LeapPolicy { StrictMode = false, MaxAllowedLeapSize = 4, SmallLeapPenalty = -2.1f, MediumLeapPenalty = -5.1f, LargeLeapPenalty = -10.3f, UnhealedLeapPenalty = -8.1f } }
            }.ToImmutableDictionary();

        private static readonly Lazy<ImmutableDictionary<int, LeapPolicy>> Cache = new(BuildInternal);

        public static LeapPolicy GetForModeOrFallback(int mode)
        {
            if (Cache.Value.TryGetValue(mode, out var p))
                return Clone(p);

            if (HardcodedFallback.TryGetValue(mode, out var fallback))
                return Clone(fallback);

            return LeapPolicy.CreateSoftMode();
        }

        private static ImmutableDictionary<int, LeapPolicy> BuildInternal()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return HardcodedFallback;

            var stats = CantusLeapStatisticsExtractor.Compute(corpus);
            if (stats == null || stats.Count == 0)
                return HardcodedFallback;

            var dict = new Dictionary<int, LeapPolicy>();
            for (int mode = 1; mode <= 8; mode++)
            {
                if (stats.TryGetValue(mode, out var s))
                {
                    dict[mode] = DeriveFromStats(s);
                }
                else if (HardcodedFallback.TryGetValue(mode, out var fb))
                {
                    dict[mode] = fb;
                }
            }

            return dict.Count == 0 ? HardcodedFallback : dict.ToImmutableDictionary();
        }

        private static LeapPolicy DeriveFromStats(CantusLeapStatistics s)
        {
            // Base: soft mode.
            var p = LeapPolicy.CreateSoftMode();

            // MaxAllowedLeapSize: driven by typical large intervals, but robust to outliers.
            // If p95 is 3 or 4 (common), this will be stable; if a mode exhibits larger motion, allow it.
            int maxAllowed = Math.Clamp(Math.Max(3, s.P95AbsStep), 3, 6);
            p.MaxAllowedLeapSize = maxAllowed;

            // Leap penalty scaling based on leap density.
            // Higher leap rate => penalize leaps less (corpus tolerates them).
            // Lower leap rate => penalize more (corpus avoids them).
            // Typical leap rates for stepwise melodies often live in ~0.10..0.30.
            float leapRate = (float)Math.Clamp(s.LeapRate, 0.0, 1.0);
            float leapTolerance = (float)Math.Clamp((leapRate - 0.12f) / 0.18f, 0.0f, 1.0f); // 0 at 0.12, 1 at 0.30
            float penaltyScale = 1.25f - 0.5f * leapTolerance; // 1.25 (strict) .. 0.75 (tolerant)

            p.SmallLeapPenalty *= penaltyScale;
            p.MediumLeapPenalty *= penaltyScale;
            p.LargeLeapPenalty *= penaltyScale;

            // Consecutive leaps: if corpus frequently uses consecutive leaps, allow them and reduce the penalty.
            float cons = (float)Math.Clamp(s.ConsecutiveLeapRate, 0.0, 1.0);
            p.ConsecutiveLeapAllowed = cons >= 0.05f;

            // Base penalty (-10). If consecutive leaps are common, soften toward -6; otherwise harden toward -14.
            p.ConsecutiveLeapBasePenalty = (float)Math.Clamp(-14.0 + cons * 160.0, -14.0, -6.0);

            // Healing: if corpus tends to heal immediately, penalize unhealed leaps more.
            float healed = (float)Math.Clamp(s.HealedLeapRate, 0.0, 1.0);
            float healingExpect = (float)Math.Clamp((healed - 0.25f) / 0.40f, 0.0f, 1.0f); // 0 at 0.25, 1 at 0.65
            p.UnhealedLeapPenalty = (float)Math.Clamp(-6.0f - healingExpect * 6.0f, -12.0f, -6.0f);
            p.HealedLeapBonus = (float)Math.Clamp(2.0f + healingExpect * 2.0f, 2.0f, 4.0f);

            // Relaxed healing is mostly a stylistic choice; bias it off when healing is already strong.
            p.RelaxedHealingAllowed = healed < 0.60;

            return p;
        }

        // Retained for fallback-only code paths.
        private static LeapPolicy DeriveFromMelodies(IEnumerable<CantusMelodyEntry> melodies)
        {
            // Heuristic: compute 95th percentile of absolute relative steps within melodies.
            // `CantusMelodyEntry.RelativeSteps` are already interval deltas.
            var absSteps = new List<int>();

            foreach (var m in melodies)
            {
                var steps = m.RelativeSteps;
                if (steps.IsDefaultOrEmpty)
                    continue;

                foreach (var s in steps)
                    absSteps.Add(Math.Abs(s));
            }

            absSteps.Sort();

            int p95 = absSteps.Count == 0
                ? 3
                : absSteps[(int)Math.Clamp(Math.Floor(absSteps.Count * 0.95), 0, absSteps.Count - 1)];

            int maxAllowed = Math.Clamp(p95, 3, 6);

            // Map higher typical step sizes to slightly stronger penalties.
            float scale = maxAllowed >= 5 ? 1.15f : maxAllowed == 4 ? 1.05f : 1.0f;

            var p = LeapPolicy.CreateSoftMode();
            p.MaxAllowedLeapSize = maxAllowed;
            p.SmallLeapPenalty *= scale;
            p.MediumLeapPenalty *= scale;
            p.LargeLeapPenalty *= scale;
            p.UnhealedLeapPenalty *= scale;

            return p;
        }

        private static LeapPolicy Clone(LeapPolicy p)
        {
            return new LeapPolicy
            {
                StrictMode = p.StrictMode,
                MaxAllowedLeapSize = p.MaxAllowedLeapSize,
                ConsecutiveLeapAllowed = p.ConsecutiveLeapAllowed,
                ConsecutiveLeapBasePenalty = p.ConsecutiveLeapBasePenalty,
                SmallLeapPenalty = p.SmallLeapPenalty,
                MediumLeapPenalty = p.MediumLeapPenalty,
                LargeLeapPenalty = p.LargeLeapPenalty,
                UnhealedLeapPenalty = p.UnhealedLeapPenalty,
                HealedLeapBonus = p.HealedLeapBonus,
                RelaxedHealingAllowed = p.RelaxedHealingAllowed,
                RelaxedHealingBonus = p.RelaxedHealingBonus,
                PostLeapStepwiseWindowMin = p.PostLeapStepwiseWindowMin,
                PostLeapStepwiseWindowMax = p.PostLeapStepwiseWindowMax,
                PostLeapStepwiseWindowProbabilityDistribution = new Dictionary<int, float>(p.PostLeapStepwiseWindowProbabilityDistribution),
                PostLeapStepwisePenalty = p.PostLeapStepwisePenalty,
                RequireImmediateHealing = p.RequireImmediateHealing
            };
        }
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Windows;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    public sealed record CorpusDerivedConstraintDefaults(
        float OscillationAllowance,
        int SmoothHillContourLimit,
        float RepeatedPatternAllowance,
        float ConsecutiveLeapsAllowance,
        float UnhealedLeapsAllowance,
        int MaxDirectionalRun,
        float PercentAboveDominant = 0.05f);

    internal static class CorpusDerivedConstraintDefaultsProvider
    {
        private static readonly ImmutableDictionary<int, CorpusDerivedConstraintDefaults> HardcodedFallback =
            new Dictionary<int, CorpusDerivedConstraintDefaults>
            {
                // Reasonable, distinct defaults per mode so UI reflects preset changes when corpus data is absent.
                // PercentAboveDominant values derived from corpus degree frequency analysis:
                //   Mode 1: ~6%, Mode 2: ~24%, Mode 3: ~2%, Mode 4: ~8%
                //   Mode 5: ~6%, Mode 6: ~9%, Mode 7: ~4%, Mode 8: ~4%
                { 1, new CorpusDerivedConstraintDefaults(1.0f, 4, 1.0f, 0.0f, 0.0f, 10, 0.06f) },  // Dorian
                { 2, new CorpusDerivedConstraintDefaults(0.8f, 8, 0.9f, 0.0f, 0.0f, 9, 0.24f) },   // Hypodorian
                { 3, new CorpusDerivedConstraintDefaults(0.7f, 6, 0.8f, 0.0f, 0.0f, 8, 0.02f) },   // Phrygian
                { 4, new CorpusDerivedConstraintDefaults(0.6f, 7, 0.7f, 0.0f, 0.0f, 8, 0.08f) },   // Hypophrygian
                { 5, new CorpusDerivedConstraintDefaults(1.1f, 7, 1.0f, 0.0f, 0.0f, 10, 0.06f) },  // Lydian
                { 6, new CorpusDerivedConstraintDefaults(0.9f, 8, 0.9f, 0.0f, 0.0f, 9, 0.09f) },   // Hypolydian
                { 7, new CorpusDerivedConstraintDefaults(1.0f, 6, 1.1f, 0.0f, 0.0f, 10, 0.04f) },  // Mixolydian
                { 8, new CorpusDerivedConstraintDefaults(0.8f, 7, 0.8f, 0.0f, 0.0f, 9, 0.04f) }    // Hypomixolydian
            }.ToImmutableDictionary();

        private static readonly Lazy<ImmutableDictionary<int, CorpusDerivedConstraintDefaults>> Cache = new(BuildInternal);
        private static bool _corpusUnavailableNotified;

        private static ImmutableDictionary<int, CorpusDerivedConstraintDefaults> BuildFallbackDefaults()
        {
            return HardcodedFallback;
        }

        public static CorpusDerivedConstraintDefaults GetForModeOrFallback(int mode)
        {
            if (Cache.Value.TryGetValue(mode, out var v))
                return v;

            return Cache.Value.TryGetValue(1, out var dorian) ? dorian : new CorpusDerivedConstraintDefaults(
                OscillationAllowance: 1.0f,
                SmoothHillContourLimit: 7,
                RepeatedPatternAllowance: 1.0f,
                ConsecutiveLeapsAllowance: 0.0f,
                UnhealedLeapsAllowance: 0.0f,
                MaxDirectionalRun: 10,
                PercentAboveDominant: 0.06f);
        }

        private static ImmutableDictionary<int, CorpusDerivedConstraintDefaults> BuildInternal()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
            {
                NotifyCorpusUnavailable();
                return BuildFallbackDefaults();
            }

            var stats = CantusConstraintStatisticsExtractor.Compute(corpus);
            if (stats == null || stats.Count == 0)
            {
                NotifyCorpusUnavailable();
                return BuildFallbackDefaults();
            }

            var dict = new Dictionary<int, CorpusDerivedConstraintDefaults>();
            for (int mode = 1; mode <= 8; mode++)
            {
                if (!stats.TryGetValue(mode, out var s))
                    continue;

                dict[mode] = Derive(s);
            }

            if (dict.Count == 0)
            {
                NotifyCorpusUnavailable();
                return BuildFallbackDefaults();
            }

            return dict.ToImmutableDictionary();
        }

        private static void NotifyCorpusUnavailable()
        {
            if (_corpusUnavailableNotified)
                return;

            _corpusUnavailableNotified = true;
            try
            {
                System.Diagnostics.Debug.WriteLine("Cantus corpus not distributed with this copy. Using fallback constraint defaults.");
            }
            catch
            {
                // Ignore UI notification failures (e.g., non-UI context)
            }
        }

        private static CorpusDerivedConstraintDefaults Derive(CantusConstraintStatistics s)
        {
            float osc = ToAllowance(s.SiteOscillationRate, scale: 100.0);
            float rpt = ToAllowance(s.RepeatedPatternRate3To5, scale: 100.0);

            int hill = Math.Clamp(s.SmoothHillP95Length, 2, 12);
            int run = Math.Clamp(s.DirectionalRunP95Length, 3, 16);

            float consLeaps = 0.0f;
            float unhealed = 0.0f;

            // PercentAboveDominant is derived from corpus degree frequency analysis
            // and stored in HardcodedFallback; use it if available
            float pctAboveDom = HardcodedFallback.TryGetValue(s.Mode, out var fb) ? fb.PercentAboveDominant : 0.06f;

            return new CorpusDerivedConstraintDefaults(
                OscillationAllowance: osc,
                SmoothHillContourLimit: hill,
                RepeatedPatternAllowance: rpt,
                ConsecutiveLeapsAllowance: consLeaps,
                UnhealedLeapsAllowance: unhealed,
                MaxDirectionalRun: run,
                PercentAboveDominant: pctAboveDom);
        }

        private static float ToAllowance(double rate, double scale)
        {
            if (rate <= 0) return 0.0f;
            return (float)Math.Clamp(rate * scale, 0.0, 10.0);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    internal static class CorpusDerivedEmbeddedModeDefaults
    {
        private static readonly Lazy<ImmutableDictionary<int, ModeProfileDefaults>> Cache = new(BuildInternal);

        // Preset-derived defaults for every mode, including corpus-less ones
        // (mode 9 = Aeolian). Used as the last-resort fallback so a mode without
        // corpus data still answers "load defaults" with its hand-designed preset.
        private static readonly Lazy<ImmutableDictionary<int, ModeProfileDefaults>> PresetFallback = new(BuildFallbackFromPresets);

        private static ImmutableDictionary<int, ModeProfileDefaults> BuildFallbackFromPresets()
        {
            var dict = new Dictionary<int, ModeProfileDefaults>();
            foreach (var mode in ModePresets.GetAllModes())
            {
                dict[mode.ModeNumber] = new ModeProfileDefaults
                {
                    ModeNumber = mode.ModeNumber,
                    IsAuthentic = mode.IsAuthentic,
                    Final = mode.Final,
                    Dominant = mode.Dominant,
                    AmbitusLow = mode.AmbitusLow,
                    AmbitusHigh = mode.AmbitusHigh,
                    PreferredDegrees = mode.PreferredDegrees ?? new Dictionary<int, float>(),
                    AvoidedDegrees = mode.AvoidedDegrees ?? new Dictionary<int, float>(),
                    IncipitPreferredDegrees = mode.IncipitPreferredDegrees ?? new Dictionary<int, float>(),
                    IncipitLockInWindowSize = mode.IncipitLockInWindowSize,
                    ConfusionPriorityModes = mode.ConfusionPriorityModes ?? new List<int>(),
                    RecitingTonePolicy = mode.RecitingTonePolicy ?? new RecitingTonePolicy()
                };
            }

            return dict.ToImmutableDictionary();
        }

        public static ModeProfileDefaults GetOrThrow(int mode)
        {
            if (mode is < 1 or > 9)
                throw new ArgumentOutOfRangeException(nameof(mode), "Mode must be between 1 and 9.");

            var generated = Zylafaun.Services.Generators.GregorianChant.Corpus.CantusGeneratedDataAccess.TryGetGeneratedModeDefaults();
            if (generated != null && generated.TryGetValue(mode, out var g))
                return g;

            if (Cache.Value.TryGetValue(mode, out var d))
                return d;

            // Corpus-less modes (9 = Aeolian) never appear in generated or
            // corpus-derived data; their defaults are the hand-designed preset.
            if (PresetFallback.Value.TryGetValue(mode, out var p))
                return p;

            throw new KeyNotFoundException($"No defaults available for mode {mode}.");
        }

        public static IReadOnlyDictionary<int, ModeProfileDefaults> GetAll()
        {
            var generated = Zylafaun.Services.Generators.GregorianChant.Corpus.CantusGeneratedDataAccess.TryGetGeneratedModeDefaults();
            if (generated != null)
                return generated;

            return Cache.Value;
        }

        private static ImmutableDictionary<int, ModeProfileDefaults> BuildInternal()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return BuildFallbackFromPresets();

            var stats = CantusModeStatisticsExtractor.Compute(corpus);
            if (stats == null || stats.Count == 0)
                return BuildFallbackFromPresets();

            var incipitProfiles = ModalIncipitProfileAnalyzer.BuildProfiles(corpus);
            var confusionPriorityModes = ModalIncipitProfileAnalyzer.BuildConfusionPriorityModes(incipitProfiles);

            var enrichedStats = new Dictionary<int, CantusModeStatistics>();
            foreach (var (mode, s) in stats)
            {
                if (!incipitProfiles.TryGetValue(mode, out var incipitProfile))
                {
                    throw new InvalidOperationException(
                        $"Corpus-derived incipit profile missing for mode {mode}. " +
                        "Embedded corpus-derived mode defaults require empirical incipit lock-in data.");
                }

                enrichedStats[mode] = s with
                {
                    IncipitLockInWindowSize = incipitProfile.LockInWindowSize,
                    IncipitWindowDegreeDistribution = incipitProfile.IncipitWindowDegreeDistribution
                        .ToDictionary(kv => kv.Key, kv => kv.Value)
                };
            }

            var dict = new Dictionary<int, ModeProfileDefaults>();

            for (int mode = 1; mode <= 8; mode++)
            {
                var s = GetStatsOrFallback(enrichedStats, mode);
                var profile = CorpusDerivedModePresetFactory.CreateFromCorpus(s);

                profile.ModeNumber = mode;
                profile.IsAuthentic = mode % 2 == 1;
                profile.ConfusionPriorityModes = confusionPriorityModes.TryGetValue(mode, out var rivals)
                    ? rivals.ToList()
                    : ModePresets.GetEmpiricalConfusionPriorityModes(mode);

                dict[mode] = new ModeProfileDefaults
                {
                    ModeNumber = profile.ModeNumber,
                    IsAuthentic = profile.IsAuthentic,
                    Final = profile.Final,
                    Dominant = profile.Dominant,
                    AmbitusLow = profile.AmbitusLow,
                    AmbitusHigh = profile.AmbitusHigh,
                    PreferredDegrees = profile.PreferredDegrees ?? new Dictionary<int, float>(),
                    AvoidedDegrees = profile.AvoidedDegrees ?? new Dictionary<int, float>(),
                    IncipitPreferredDegrees = profile.IncipitPreferredDegrees ?? new Dictionary<int, float>(),
                    IncipitLockInWindowSize = profile.IncipitLockInWindowSize,
                    ConfusionPriorityModes = profile.ConfusionPriorityModes ?? new List<int>(),
                    RecitingTonePolicy = profile.RecitingTonePolicy ?? new RecitingTonePolicy()
                };
            }

            return dict.Count == 0 ? BuildFallbackFromPresets() : dict.ToImmutableDictionary();
        }

        private static CantusModeStatistics GetStatsOrFallback(IReadOnlyDictionary<int, CantusModeStatistics> stats, int mode)
        {
            if (stats.TryGetValue(mode, out var exact))
                return exact;

            // Sample corpus may not contain all modes. Prefer same authentic/plagal parity.
            int sameParityNeighbor = mode % 2 == 1
                ? Math.Clamp(mode - 2, 1, 8)
                : Math.Clamp(mode + 2, 1, 8);

            if (stats.TryGetValue(sameParityNeighbor, out var parity))
                return parity;

            // Otherwise, any available mode.
            var any = stats.Values.FirstOrDefault();
            if (any != null)
                return any;

            // Extreme fallback: a reasonable empty-stat default.
            return new CantusModeStatistics(
                Mode: mode,
                MelodyCount: 0,
                FinalRelativeIndex: 0,
                AmbitusLowRelative: -5,
                AmbitusHighRelative: 8,
                DominantRelative: 5,
                DegreeFrequency: new Dictionary<int, double>());
        }
    }
}

using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    public static class CorpusDerivedModePresetFactory
    {
        public static ModeProfile CreateFromCorpus(CantusModeStatistics stats)
        {
            if (stats == null) throw new ArgumentNullException(nameof(stats));

            var preferred = new Dictionary<int, float>();
            foreach (var kvp in stats.DegreeFrequency
                         .OrderByDescending(k => k.Value)
                         .ThenBy(k => k.Key))
            {
                // Map frequency (0..1) to a light preference weight.
                preferred[kvp.Key] = (float)Math.Clamp(0.5 + kvp.Value * 4.0, 0.5, 3.0);
            }

            if (!preferred.ContainsKey(0))
                preferred[0] = 1.5f;

            // Populate incipit preferences from corpus (full distribution, all observed degrees)
            var incipitPreferred = new Dictionary<int, float>();
            foreach (var kvp in stats.IncipitDegreeFrequency)
            {
                // Store the raw frequency (0.0 to 1.0) - scoring model will scale appropriately
                incipitPreferred[kvp.Key] = (float)kvp.Value;
            }

            var profile = new ModeProfile
            {
                ModeNumber = stats.Mode,
                IsAuthentic = stats.IsAuthentic,
                ModeName = $"Corpus-derived Mode {stats.Mode} ({(stats.IsAuthentic ? "Authentic" : "Plagal")})",

                Final = 0,

                // Dominant proxy from corpus. Fallback if out of range.
                Dominant = stats.DominantRelative,

                // Use absolute min/max from corpus (not percentiles) for full ambitus range
                AmbitusLow = stats.AmbitusMinAbsolute,
                AmbitusHigh = stats.AmbitusMaxAbsolute,

                PreferredDegrees = preferred,
                AvoidedDegrees = new Dictionary<int, float>(),
                IncipitPreferredDegrees = incipitPreferred,
                IncipitLockInWindowSize = stats.IncipitLockInWindowSize,

                // Keep cadence sets generic; built-in cadences are degree-relative.
                FinalApproachPatterns = new List<CadencePattern>
                {
                    BuiltInCadencePatterns.ExtendedAuthentic,
                    BuiltInCadencePatterns.DirectToFinal
                },
                // MediationCadencePatterns is set below, after the dominant is clamped,
                // so To Dominant lands on the profile's actual dominant degree.
                RecitingTonePolicy = new RecitingTonePolicy
                {
                    DominantAttractionWeight = stats.IsAuthentic ? 5.0f : 4.5f,
                    AllowedRecitationDeviation = stats.IsAuthentic ? 2 : 3,
                    RecitationStabilityBonus = 3.0f
                }
            };

            // Ensure invariants required by ModeProfile.Validate.
            if (profile.AmbitusLow >= profile.AmbitusHigh)
            {
                profile.AmbitusLow = Math.Min(profile.AmbitusLow, -5);
                profile.AmbitusHigh = Math.Max(profile.AmbitusHigh, 8);
            }

            profile.Dominant = Math.Clamp(profile.Dominant, profile.AmbitusLow, profile.AmbitusHigh);

            profile.MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(profile.Dominant)
            };

            return profile;
        }
    }
}

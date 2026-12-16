using Zylafaun.Services.Settings;

namespace Zylafaun.ViewModels.ChantStudio
{
    /// <summary>
    /// Bridges the chant Dynamics dialog's settings to persistent
    /// <see cref="SharedSettings"/> so the last-used values are remembered across
    /// new chants and app restarts. Factory constants here are the single source
    /// of truth for the dialog's out-of-box defaults.
    /// </summary>
    public static class ChantDynamicsDefaults
    {
        public const int FactoryMin = 55;
        public const int FactoryBase = 80;
        public const int FactoryMax = 105;
        public const int FactoryMaxDelta = 12;
        public const double FactoryArsisThesis = 60.0;
        public const double FactorySemiological = 43.0;
        public const double FactoryPitchContour = 23.0;
        public const bool FactoryVariabilityByPhrase = true;

        /// <summary>
        /// Seeds <paramref name="suite"/>'s dynamics from the persisted last-used
        /// settings, falling back to the factory constants for any value never
        /// saved. Used at studio session start and on studio reset.
        /// </summary>
        public static void ApplyTo(ChantSuiteNode suite)
        {
            if (suite == null) return;
            SharedSettings s;
            try { s = new SharedSettingsStore().Load(); }
            catch { s = new SharedSettings(); }

            suite.IntensityMin = s.DynamicsIntensityMin ?? FactoryMin;
            suite.IntensityBase = s.DynamicsIntensityBase ?? FactoryBase;
            suite.IntensityMax = s.DynamicsIntensityMax ?? FactoryMax;
            suite.ArsisThesisStrength = s.DynamicsArsisThesisStrength ?? FactoryArsisThesis;
            suite.SemiologicalStrength = s.DynamicsSemiologicalStrength ?? FactorySemiological;
            suite.PitchContourPercent = s.DynamicsPitchContourPercent ?? FactoryPitchContour;
            suite.MaxDeltaBetweenNotes = s.DynamicsMaxDeltaBetweenNotes ?? FactoryMaxDelta;
            suite.ArsisThesisStrengthVariabilityByPhrase =
                s.DynamicsArsisThesisVariabilityByPhrase ?? FactoryVariabilityByPhrase;
        }

        /// <summary>
        /// Persists the given dynamics values as the new last-used defaults.
        /// Called when the Dynamics dialog is accepted.
        /// </summary>
        public static void Save(
            int min, int @base, int max,
            double arsisThesis, double semiological, double pitchContour,
            int maxDelta, bool variabilityByPhrase)
        {
            try
            {
                var store = new SharedSettingsStore();
                var s = store.Load();
                s.DynamicsIntensityMin = min;
                s.DynamicsIntensityBase = @base;
                s.DynamicsIntensityMax = max;
                s.DynamicsArsisThesisStrength = arsisThesis;
                s.DynamicsSemiologicalStrength = semiological;
                s.DynamicsPitchContourPercent = pitchContour;
                s.DynamicsMaxDeltaBetweenNotes = maxDelta;
                s.DynamicsArsisThesisVariabilityByPhrase = variabilityByPhrase;
                store.Save(s);
            }
            catch
            {
                // Persisting last-used dynamics is best-effort; a failed write
                // must never block the user's velocity recompute.
            }
        }
    }
}

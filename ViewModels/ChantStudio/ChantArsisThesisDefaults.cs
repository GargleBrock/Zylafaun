using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Settings;

namespace Zylafaun.ViewModels.ChantStudio
{
    /// <summary>
    /// Bridges the suite-default arsis/thesis breath (ArsisThesis_DimensionalDials.md §11 —
    /// "depth defaults are settings") to persistent <see cref="SharedSettings"/>, so a new
    /// or reset chant suite starts from the user's saved per-dimension baseline (weight =
    /// the folded "depth"/amplitude, bias, phase) and breath apex rather than the inert
    /// Neutral. Mirrors <see cref="ChantDynamicsDefaults"/>.
    ///
    /// <para>Until a baseline is saved the setting is null, so <see cref="ApplyTo"/> seeds
    /// <see cref="Factory"/>. Authoring UI (the unified dialog) is Stage 8; this is the
    /// storage + seeding seam it will write through.</para>
    /// </summary>
    public static class ChantArsisThesisDefaults
    {
        /// <summary>
        /// The factory baseline used when nothing has been saved: the starting breath
        /// (<see cref="ArsisThesisControls.Starting"/>, D443 ninth amendment — the ritardando and
        /// the arsis on at half), no longer the all-zero <see cref="ArsisThesisControls.Neutral"/>.
        /// </summary>
        public static ArsisThesisControls Factory => ArsisThesisControls.Starting;

        /// <summary>
        /// Seeds <paramref name="suite"/>'s arsis/thesis dials from the persisted default,
        /// falling back to <see cref="Factory"/> when none was saved. Used at studio session
        /// start and on studio reset. Loading is best-effort: a failed read falls back to the
        /// factory baseline rather than throwing.
        /// </summary>
        public static void ApplyTo(ChantSuiteNode suite)
        {
            if (suite == null) return;
            SharedSettings s;
            try { s = new SharedSettingsStore().Load(); }
            catch { s = new SharedSettings(); }

            suite.ArsisThesisDials = s.ChantArsisThesisDefault ?? Factory;
        }

        /// <summary>
        /// Persists <paramref name="controls"/> as the new suite-default breath. Best-effort:
        /// a failed write must never block the user. (Called by the unified dialog in Stage 8.)
        /// </summary>
        public static void Save(ArsisThesisControls controls)
        {
            if (controls == null) return;
            try
            {
                var store = new SharedSettingsStore();
                var s = store.Load();
                s.ChantArsisThesisDefault = controls;
                store.Save(s);
            }
            catch
            {
                // Persisting the default breath is best-effort, like ChantDynamicsDefaults.Save.
            }
        }
    }
}

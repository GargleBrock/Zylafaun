using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Settings;

namespace Zylafaun.ViewModels.ChantStudio
{
    /// <summary>
    /// Bridges the Rest Length dialog's graded breathing hierarchy (ISS-073) to persistent
    /// <see cref="SharedSettings"/> so the last-used rest lengths are remembered across new
    /// chants and app restarts. Mirrors <see cref="ChantArsisThesisDefaults"/> /
    /// <see cref="ChantDynamicsDefaults"/>.
    ///
    /// <para>Only the concrete suite-level set is a "setting"; per-unit override bags are
    /// local to a unit and are never persisted as the system default.</para>
    /// </summary>
    public static class ChantRestLengthDefaults
    {
        /// <summary>
        /// The factory baseline used when nothing has been saved — byte-identical to
        /// pre-feature behavior (<see cref="RestLengthControls.Default"/>).
        /// </summary>
        public static RestLengthControls Factory => RestLengthControls.Default;

        /// <summary>
        /// Seeds <paramref name="suite"/>'s rest lengths from the persisted default, falling
        /// back to <see cref="Factory"/> when none was saved. Used at studio session start and
        /// on studio reset. Loading is best-effort: a failed read falls back to the factory
        /// baseline rather than throwing.
        /// </summary>
        public static void ApplyTo(ChantSuiteNode suite)
        {
            if (suite == null) return;
            SharedSettings s;
            try { s = new SharedSettingsStore().Load(); }
            catch { s = new SharedSettings(); }

            suite.RestLengths = s.ChantRestLengthDefault ?? Factory;
        }

        /// <summary>
        /// Persists <paramref name="controls"/> as the new suite-default rest lengths.
        /// Best-effort: a failed write must never block the user. Called when the Rest Length
        /// dialog is accepted in suite mode.
        /// </summary>
        public static void Save(RestLengthControls controls)
        {
            if (controls == null) return;
            try
            {
                var store = new SharedSettingsStore();
                var s = store.Load();
                s.ChantRestLengthDefault = controls;
                store.Save(s);
            }
            catch
            {
                // Persisting the default rest lengths is best-effort, like ChantDynamicsDefaults.Save.
            }
        }
    }
}

using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Settings;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Process-wide runtime switch that controls whether the Ductus chant generation
    /// pipeline is active. This is the single source of truth at runtime: callers should
    /// read <see cref="Active"/> rather than re-reading <see cref="SharedSettings"/> from
    /// disk on each generation invocation.
    ///
    /// <para><b>Initialization.</b> The hosting application is expected to seed
    /// <see cref="Active"/> from <see cref="SharedSettings.UseDuctusPipeline"/> once at
    /// startup (or whenever the user toggles the persisted setting). Until that happens
    /// the switch defaults to <c>false</c> — the legacy formula pipeline.</para>
    ///
    /// <para><b>Test usage.</b> Tests assign <see cref="Active"/> directly and restore the
    /// previous value in a <c>finally</c> block; no settings file is touched.</para>
    /// </summary>
    public static class DuctusPipelineSwitch
    {
        private static bool _active;

        /// <summary>
        /// When <c>true</c>, the chant generator routes through the new Ductus pipeline
        /// (currently a stub that throws until end-to-end wiring lands). When <c>false</c>
        /// (the default), the legacy formula pipeline runs.
        /// </summary>
        public static bool Active
        {
            get => ChantGenerationOptions.Current?.UseDuctusPipeline ?? _active;
            set => _active = value;
        }

        /// <summary>
        /// Convenience: copy the persisted <see cref="SharedSettings.UseDuctusPipeline"/>
        /// flag into <see cref="Active"/>. Intended to be called once at app startup.
        /// </summary>
        public static void InitializeFrom(SharedSettings settings)
        {
            if (settings is null) return;
            Active = settings.UseDuctusPipeline;
        }
    }
}

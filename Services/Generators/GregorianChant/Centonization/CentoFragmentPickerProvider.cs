using System;
using System.Threading;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization
{
    /// <summary>
    /// Lazy, process-wide accessor for a <see cref="CentoFragmentPicker"/> backed by
    /// the embedded Cantus corpus and functional index.
    ///
    /// <para>The picker is stateless aside from its index/corpus references, and the
    /// underlying <see cref="CantusIndexCentoFragmentSource"/> already routes every
    /// corpus-backed lookup through <see cref="VolpianoIndexMapService.Instance"/>'s
    /// per-melody cache, so a single shared instance is appropriate. Construction is
    /// guarded by <see cref="LazyThreadSafetyMode.ExecutionAndPublication"/> so the
    /// first caller pays the build cost exactly once.</para>
    ///
    /// <para>If <see cref="CantusEmbeddedData"/> cannot supply both a non-empty corpus
    /// and a non-empty functional index (e.g. headless test contexts where the
    /// generated data assemblies are absent), the provider returns <c>null</c>. Callers
    /// must treat <c>null</c> as "centonization unavailable" and degrade gracefully —
    /// <see cref="ChantWordProjector"/> already does this by falling back to
    /// stochastic generation when its <see cref="ChantWordProjector.FragmentPicker"/>
    /// is unset.</para>
    /// </summary>
    public static class CentoFragmentPickerProvider
    {
        private static readonly Lazy<CentoFragmentPicker?> _instance =
            new(BuildPickerOrNull, LazyThreadSafetyMode.ExecutionAndPublication);

        /// <summary>
        /// The shared corpus-backed picker, or <c>null</c> if the embedded corpus or
        /// functional index is unavailable. Safe to call from any thread.
        /// </summary>
        public static CentoFragmentPicker? Instance => _instance.Value;

        private static CentoFragmentPicker? BuildPickerOrNull()
        {
            try
            {
                var corpus = CantusEmbeddedData.GetMelodyCorpus();
                var index = CantusEmbeddedData.GetFunctionalIndex();

                if (corpus is null || corpus.Melodies.IsDefaultOrEmpty)
                    return null;
                if (index is null || index.Modes.IsDefaultOrEmpty)
                    return null;

                var source = new CantusIndexCentoFragmentSource(index, corpus);
                return new CentoFragmentPicker(source);
            }
            catch
            {
                // Generated data assemblies may be missing in headless or test contexts.
                // Degrade silently — callers handle null as "centonization unavailable".
                return null;
            }
        }
    }
}

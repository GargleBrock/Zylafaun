using System;
using System.Linq;
using System.Reflection;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class LocalCantusCorpusPreflightTests
    {
        [Fact]
        public void GeneratedCorpus_WhenPresent_HasExpectedMelodyCount()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            Assert.True(corpus.Melodies.Length > 0);
        }

        [Fact]
        public void GeneratedCorpus_WhenPresent_ComputesConstraintStats()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            var stats = CantusConstraintStatisticsExtractor.Compute(corpus);

            Assert.NotNull(stats);
            Assert.True(stats.Count > 0);
            Assert.True(stats.Values.Sum(s => s.MelodyCount) > 0);
        }

        [Fact]
        public void GeneratedCorpus_WhenPresent_ComputesModeDefaultsAndConstraintDefaults()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            Assert.True(corpus.Melodies.Length > 0);

            var modesPresent = corpus.Melodies.Select(m => m.Mode).Distinct().Where(m => m is >= 1 and <= 8).ToArray();
            Assert.NotEmpty(modesPresent);

            var modeDefaultsType = Type.GetType(
                "Zylafaun.Services.Infrastructure.StochasticChant.Core.CorpusDerivedEmbeddedModeDefaults, Zylafaun",
                throwOnError: false);

            Assert.NotNull(modeDefaultsType);

            var getOrThrow = modeDefaultsType!.GetMethod(
                "GetOrThrow",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

            Assert.NotNull(getOrThrow);

            foreach (var mode in modesPresent)
            {
                var defaults = getOrThrow!.Invoke(null, new object[] { mode });
                Assert.NotNull(defaults);
            }

            var constraintDefaultsType = Type.GetType(
                "Zylafaun.Services.Infrastructure.StochasticChant.Core.CorpusDerivedConstraintDefaultsProvider, Zylafaun",
                throwOnError: false);

            Assert.NotNull(constraintDefaultsType);

            var getForMode = constraintDefaultsType!.GetMethod(
                "GetForModeOrFallback",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

            Assert.NotNull(getForMode);

            foreach (var mode in modesPresent)
            {
                var v = getForMode!.Invoke(null, new object[] { mode });
                Assert.NotNull(v);
            }
        }
    }
}

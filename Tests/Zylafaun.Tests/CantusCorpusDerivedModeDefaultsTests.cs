using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class CantusCorpusDerivedModeDefaultsTests
    {
        [Fact]
        public void GetCorpusDerivedDefaults_WhenGeneratedCorpusPresent_ProducesProfilesForPresentModes()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            var defaults = ModePresets.GetCorpusDerivedDefaults(corpus);

            Assert.NotEmpty(defaults);
            Assert.All(defaults.Values, p => Assert.True(p.Validate(out _)));
        }

        [Fact]
        public void GetModeOrCorpusDefault_WhenGeneratedCorpusPresent_FallsBackToCorpusWhenModeMissingFromBuiltins()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            var mode = ModePresets.GetModeOrCorpusDefault(99, corpus);
            Assert.Equal(1, mode.ModeNumber);
        }

        [Fact]
        public void CorpusDerivedProfile_WhenGeneratedCorpusPresent_UsesModeNumberAndAuthenticFlagConsistently()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            var defaults = ModePresets.GetCorpusDerivedDefaults(corpus);

            var any = defaults.Values.First();
            Assert.InRange(any.ModeNumber, 1, 8);
            Assert.Equal(any.ModeNumber % 2 == 1, any.IsAuthentic);
        }
    }
}

using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class CantusCorpusConstraintDefaultsTests
    {
        [Fact]
        public void CreateDefault_UsesValidConstraintDefaultRanges()
        {
            var cfg = StochasticChantConfig.CreateDefault();

            // Regardless of which strategy is active, values must be in valid ranges.
            Assert.InRange(cfg.OscillationAllowance, 0.0f, 10.0f);
            Assert.InRange(cfg.RepeatedPatternAllowance, 0.0f, 10.0f);
            Assert.InRange(cfg.SmoothHillContourLimit, 2, 12);
            Assert.InRange(cfg.MaxDirectionalRun, 3, 16);
        }

        [Fact]
        public void CorpusConstraintStatistics_Compute_WhenGeneratedCorpusPresent_ReturnsStats()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            var stats = CantusConstraintStatisticsExtractor.Compute(corpus);
            Assert.NotEmpty(stats);
        }
    }
}

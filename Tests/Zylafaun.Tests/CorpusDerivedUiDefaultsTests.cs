using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class CorpusDerivedUiDefaultsTests
    {
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(6)]
        [InlineData(7)]
        [InlineData(8)]
        public void CorpusDerivedLeapPolicyProvider_ReturnsValidPolicy(int mode)
        {
            var p = CorpusDerivedLeapPolicyProvider.GetForModeOrFallback(mode);
            Assert.NotNull(p);
            Assert.InRange(p.MaxAllowedLeapSize, 2, 12);
            Assert.True(p.Validate(out _));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        [InlineData(8)]
        public void CorpusDerivedScoringWeightsProvider_ReturnsIndependentInstances(int mode)
        {
            var a = CorpusDerivedScoringWeightsProvider.GetForModeOrFallback(mode);
            var b = CorpusDerivedScoringWeightsProvider.GetForModeOrFallback(mode);

            Assert.NotSame(a, b);
            a.StepBonus = 999;
            Assert.NotEqual(a.StepBonus, b.StepBonus);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        [InlineData(8)]
        public void CorpusDerivedLeapPolicyProvider_ReturnsIndependentInstances(int mode)
        {
            var a = CorpusDerivedLeapPolicyProvider.GetForModeOrFallback(mode);
            var b = CorpusDerivedLeapPolicyProvider.GetForModeOrFallback(mode);

            Assert.NotSame(a, b);
            a.MaxAllowedLeapSize = 12;
            Assert.NotEqual(a.MaxAllowedLeapSize, b.MaxAllowedLeapSize);
        }

        [Fact]
        public void CorpusDerivedLeapPolicyProvider_WhenCorpusAvailable_ProducesSomeModeVariation()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
            {
                // Corpus might be absent in some environments; provider must still work.
                return;
            }

            // If corpus exists, we expect derived stats to sometimes differ by mode.
            // Rather than asserting a specific mode-ranking, just require we don't get identical
            // policy fingerprints across all modes.
            var fingerprints = new System.Collections.Generic.HashSet<string>();
            for (int mode = 1; mode <= 8; mode++)
            {
                var p = CorpusDerivedLeapPolicyProvider.GetForModeOrFallback(mode);
                fingerprints.Add($"{p.MaxAllowedLeapSize}|{p.SmallLeapPenalty:0.000}|{p.MediumLeapPenalty:0.000}|{p.LargeLeapPenalty:0.000}|{p.UnhealedLeapPenalty:0.000}|{p.ConsecutiveLeapAllowed}|{p.ConsecutiveLeapBasePenalty:0.000}|{p.RelaxedHealingAllowed}");
            }

            Assert.True(fingerprints.Count >= 2);
        }
    }
}

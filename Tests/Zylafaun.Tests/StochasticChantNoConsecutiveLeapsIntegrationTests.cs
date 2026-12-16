using System.Collections.Generic;
using System.Threading;
using Xunit;
using Zylafaun.Services;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class StochasticChantNoConsecutiveLeapsIntegrationTests
    {
        [Fact]
        public async void StochasticChantGenerator_ConsecutiveLeapsAllowanceZero_ProducesNoConsecutiveLeaps()
        {
            var config = StochasticChantConfig.CreateDefault();
            config.Mode = ModePresets.Dorian;
            config.PhrasePlan = PhrasePlanPresets.SimpleChant;
            config.LeapPolicy = LeapPolicy.CreateSoftMode();
            config.Seed = 123;
            config.ConsecutiveLeapsAllowance = 0.0f;

            var generator = new StochasticChantMaterialGenerator(config);
            var context = new GenerationContext
            {
                StartMeasure = 1,
                EndMeasure = config.PhrasePlan.NumPhrases,
                TargetChannels = new List<int> { 0 }
            };

            context.Parameters[StochasticChantCompositionGenerator.GenerationModeParameterKey] = "Deterministic";

            var result = await generator.GenerateMaterialAsync(context, CancellationToken.None);
            Assert.True(result.Success, result.ErrorMessage ?? "Generation failed");

            Assert.True(result.AdditionalData.TryGetValue("MelodyDegrees", out var melodyObj));
            var melody = Assert.IsType<List<int>>(melodyObj);

            for (int i = 2; i < melody.Count; i++)
            {
                int a = melody[i - 2];
                int b = melody[i - 1];
                int c = melody[i];

                bool leap1 = CandidateProposer.IsLeap(a, b);
                bool leap2 = CandidateProposer.IsLeap(b, c);

                Assert.False(leap1 && leap2, $"Consecutive leaps detected at indices {i - 2},{i - 1},{i}: {a}->{b}->{c}");
            }
        }
    }
}

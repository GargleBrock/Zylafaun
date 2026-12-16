using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests.GregorianChant
{
    public class GregorianGeneratorIntegrationTests
    {
        [Fact]
        public async System.Threading.Tasks.Task GenerateAsync_PersistsMelodyDegreesInResult()
        {
            var generator = new StochasticChantCompositionGenerator(
                ModePresets.Dorian,
                PhrasePlanPresets.SimpleChant,
                LeapPolicy.CreateSoftMode(),
                ScoringWeights.CreateDefault(),
                seed: 123,
                verboseLogging: false);

            var composition = new Composition { Title = "Test" };
            var context = new Zylafaun.Services.GenerationContext
            {
                StartMeasure = 1,
                EndMeasure = 1,
                TargetChannels = new List<int> { 0 }
            };

            var result = await generator.GenerateAsync(composition, context);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.True(result.AdditionalData.TryGetValue("MelodyDegrees", out var melodyObj));
            Assert.IsType<List<int>>(melodyObj);
            Assert.NotEmpty((List<int>)melodyObj);
        }

        [Fact]
        public async System.Threading.Tasks.Task GenerateAsync_MultiPhraseVariesAcrossSeeds_AndIsDeterministicPerSeed()
        {
            // Use a multi-phrase plan to cover the reported bug.
            var phrasePlan = PhrasePlanPresets.Antiphon;
            Assert.True(phrasePlan.NumPhrases >= 2);

            async System.Threading.Tasks.Task<List<int>> RunAsync(int seed)
            {
                var generator = new StochasticChantCompositionGenerator(
                    ModePresets.Dorian,
                    phrasePlan,
                    LeapPolicy.CreateSoftMode(),
                    ScoringWeights.CreateDefault(),
                    seed: seed,
                    verboseLogging: false);

                var composition = new Composition { Title = "Test" };
                var context = new Zylafaun.Services.GenerationContext
                {
                    StartMeasure = 1,
                    EndMeasure = phrasePlan.NumPhrases,
                    TargetChannels = new List<int> { 0 }
                };

                var result = await generator.GenerateAsync(composition, context);
                Assert.True(result.Success, result.ErrorMessage);
                Assert.True(result.AdditionalData.TryGetValue("MelodyDegrees", out var melodyObj));
                return Assert.IsType<List<int>>(melodyObj);
            }

            var a1 = await RunAsync(123);
            var a2 = await RunAsync(123);
            Assert.Equal(a1, a2);

            var b = await RunAsync(456);
            Assert.NotEqual(a1, b);
        }

        [Fact]
        public async System.Threading.Tasks.Task GenerateAsync_WhenUsingCorpusAcrossPhrases_AvoidsRepeatingSameCorpusMelodyId()
        {
            // Prefer a multi-phrase plan likely to trigger corpus use.
            var phrasePlan = PhrasePlanPresets.PsalmTone;
            Assert.True(phrasePlan.NumPhrases >= 2);

            var generator = new StochasticChantCompositionGenerator(
                ModePresets.Dorian,
                phrasePlan,
                LeapPolicy.CreateSoftMode(),
                ScoringWeights.CreateDefault(),
                seed: 123,
                verboseLogging: false);

            var composition = new Composition { Title = "Test" };
            var context = new Zylafaun.Services.GenerationContext
            {
                StartMeasure = 1,
                EndMeasure = phrasePlan.NumPhrases,
                TargetChannels = new List<int> { 0 }
            };

            var result = await generator.GenerateAsync(composition, context);
            Assert.True(result.Success, result.ErrorMessage);

            // If corpus wasn't used, this test isn't meaningful.
            if (!result.AdditionalData.TryGetValue("CantusCorpusPhrasesUsingCorpus", out var usingObj) || usingObj is not int usingCount)
                return;

            if (usingCount < 2)
                return;

            Assert.True(result.AdditionalData.TryGetValue("CantusCorpusSelectedMelodyIds", out var idsObj));
            var ids = Assert.IsType<List<string>>(idsObj);

            // If we pulled from corpus for multiple phrases, we should not repeat the same id for all phrases.
            Assert.True(ids.Distinct().Count() > 1);
        }
    }
}

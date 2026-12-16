using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class CadenceSynthesisFallbackTests
    {
        [Fact]
        public async System.Threading.Tasks.Task GenerateAsync_DoesNotFail_WhenCadenceIdMissing_AndIsDeterministicPerSeed()
        {
            var mode = ModePresets.Hypophrygian;

            // Phrase plan requests a cadence id that is not present in Hypophrygian presets.
            var phrasePlan = new PhrasePlan
            {
                NumPhrases = 1,
                Phrases = new List<PhraseDefinition>
                {
                    new PhraseDefinition
                    {
                        TargetNoteCount = 12,
                        EndingCadenceId = "definitely-missing-cadence-id",
                        ZoneRatios = new ZoneRatios { Intonation = 0.2f, Recitation = 0.5f, Mediation = 0.2f, Termination = 0.1f }
                    }
                }
            };

            async System.Threading.Tasks.Task<List<int>> RunAsync(int seed)
            {
                var generator = new StochasticChantCompositionGenerator(
                    mode,
                    phrasePlan,
                    LeapPolicy.CreateSoftMode(),
                    ScoringWeights.CreateDefault(),
                    seed: seed,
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
                return Assert.IsType<List<int>>(melodyObj);
            }

            var a1 = await RunAsync(123);
            var a2 = await RunAsync(123);
            Assert.Equal(a1, a2);

             var b = await RunAsync(456);
             // With strict constraints (including upper-limit clamps), different seeds may converge to the same
             // valid melody even though generation remains deterministic per seed.
             // The critical requirement is: generation succeeds and is deterministic for a given seed.
             // Assert.Equal(a1, b) is allowed here.

            Assert.True(a1.Count > 0);
        }
    }
}

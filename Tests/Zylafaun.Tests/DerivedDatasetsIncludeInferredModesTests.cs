using System;
using System.Collections.Immutable;
using System.IO;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class DerivedDatasetsIncludeInferredModesTests
    {
        private sealed class AlwaysMode1Inference : ICantusModeInferenceService
        {
            public CantusInferredMode? TryInferMode(string melodyId, string rawVolpiano)
                => new CantusInferredMode(1, 1.0);
        }

        [Fact]
        public void BuildWithStats_IncludesFormerUnknownModes_AfterInference()
        {
            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(
                    new CantusMelodyEntry("k", "", 1, "1--d--d--d--d--d--d--d", ImmutableArray<int>.Empty),
                    new CantusMelodyEntry("u", "", 0, "1--d--d--d--d--d--d--d", ImmutableArray<int>.Empty)));

            var built = CantusFunctionalDatasetBuilder.BuildWithStats(corpus, new AlwaysMode1Inference(), confidenceThreshold: 0.0);

            // Both melodies should now be included because the unknown one is inferred to mode 1.
            Assert.Equal(2, built.Annotated.Melodies.Length);
            Assert.Contains(built.Annotated.Melodies, m => m.MelodyId == "u" && m.Mode == 1);
            Assert.Equal(1, built.Stats.ModeInference.ProcessedUnknownModes);
            Assert.Equal(1, built.Stats.ModeInference.AssignedModes);
        }
    }
}

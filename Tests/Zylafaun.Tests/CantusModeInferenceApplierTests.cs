using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class CantusModeInferenceApplierTests
    {
        private sealed class FakeInference : ICantusModeInferenceService
        {
            private readonly CantusInferredMode? _result;

            public FakeInference(CantusInferredMode? result) => _result = result;

            public CantusInferredMode? TryInferMode(string melodyId, string rawVolpiano) => _result;
        }

        [Fact]
        public void ApplyInferredModes_DoesNotChangeKnownMode()
        {
            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(
                    new CantusMelodyEntry("a", "", 1, "cde", ImmutableArray<int>.Empty)));

            var applied = CantusModeInferenceApplier.ApplyInferredModes(corpus, new FakeInference(new CantusInferredMode(8, 1.0)), 0.1);
            Assert.Equal(1, applied.Melodies[0].Mode);
        }

        [Fact]
        public void ApplyInferredModes_DoesNotAssign_WhenBelowThreshold()
        {
            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(
                    new CantusMelodyEntry("a", "", 0, "cde", ImmutableArray<int>.Empty)));

            var applied = CantusModeInferenceApplier.ApplyInferredModes(corpus, new FakeInference(new CantusInferredMode(1, 0.49)), 0.50);
            Assert.Equal(0, applied.Melodies[0].Mode);
        }

        [Fact]
        public void ApplyInferredModes_Assigns_WhenAtOrAboveThreshold()
        {
            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(
                    new CantusMelodyEntry("a", "", 0, "cde", ImmutableArray<int>.Empty)));

            var applied = CantusModeInferenceApplier.ApplyInferredModes(corpus, new FakeInference(new CantusInferredMode(3, 0.50)), 0.50);
            Assert.Equal(3, applied.Melodies[0].Mode);
        }

        [Fact]
        public void ApplyInferredModes_DoesNotAssign_WhenInferenceReturnsUnknownMode()
        {
            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(
                    new CantusMelodyEntry("a", "", 0, "cde", ImmutableArray<int>.Empty)));

            var applied = CantusModeInferenceApplier.ApplyInferredModes(corpus, new FakeInference(new CantusInferredMode(0, 1.0)), 0.0);
            Assert.Equal(0, applied.Melodies[0].Mode);
        }
    }
}

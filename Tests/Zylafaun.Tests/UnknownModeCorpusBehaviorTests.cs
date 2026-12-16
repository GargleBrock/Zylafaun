using System;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class UnknownModeCorpusBehaviorTests
    {
        [Fact]
        public void CorpusIndex_IgnoresUnknownModeInQuery()
        {
            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(
                    new CantusMelodyEntry("a", "", 0, "c", ImmutableArray.Create(0, 1, 1)),
                    new CantusMelodyEntry("b", "", 1, "c", ImmutableArray.Create(0, 1, 1))));

            var index = new CantusMelodyCorpusIndex(corpus);

            Assert.Empty(index.Query(0));
            Assert.NotEmpty(index.Query(1));
        }

        [Fact]
        public void ConstraintStatistics_IgnoreUnknownMode()
        {
            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(
                    new CantusMelodyEntry("unknown", "", 0, "cde--f", ImmutableArray<int>.Empty),
                    new CantusMelodyEntry("known", "", 1, "cde--f", ImmutableArray<int>.Empty)));

            // Compute() should not throw and should not create a mode bucket for 0.
            var stats = CantusConstraintStatisticsExtractor.Compute(corpus);
            Assert.DoesNotContain(0, stats.Keys);
        }
    }
}

using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class GeneratedCantusFunctionalIndexAvailabilityTests
    {
        [Fact]
        public void EmbeddedFunctionalIndex_CoversModes1To8()
        {
            var index = CantusEmbeddedData.GetFunctionalIndex();
            Assert.NotNull(index);

            for (int mode = 1; mode <= 8; mode++)
                Assert.NotNull(index.Modes.SingleOrDefault(m => m.Mode == mode));
        }

        [Fact]
        public void EmbeddedFunctionalIndex_HasAtLeastOneSegment()
        {
            var index = CantusEmbeddedData.GetFunctionalIndex();

            int total = index.Modes
                .SelectMany(m => m.Functions)
                .Sum(f => f.Items.Length);

            Assert.True(total > 0, "Functional index contains no items.");
        }

        [Fact]
        public void EmbeddedFunctionalIndex_ContainsIncipitOrTermination()
        {
            var index = CantusEmbeddedData.GetFunctionalIndex();

            bool any = index.Modes
                .SelectMany(m => m.Functions)
                .Any(f => (f.Kind == CantusFunctionalKind.Incipit || f.Kind == CantusFunctionalKind.Termination) && f.Items.Length > 0);

            Assert.True(any, "Functional index has no incipit/termination items.");
        }
    }
}

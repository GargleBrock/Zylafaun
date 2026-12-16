using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class CantusCorpusModeMatchingTests
    {
        [Fact]
        public void Query_WhenGeneratedCorpusPresent_FiltersByMode()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            var index = new CantusMelodyCorpusIndex(corpus);

            var modesPresent = corpus.Melodies.Select(m => m.Mode).Distinct().Where(m => m is >= 1 and <= 8).ToArray();
            Assert.NotEmpty(modesPresent);

            var mode = modesPresent[0];
            Assert.NotEmpty(index.Query(mode));
        }
    }
}

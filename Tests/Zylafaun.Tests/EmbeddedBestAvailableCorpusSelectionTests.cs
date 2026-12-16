using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class EmbeddedBestAvailableCorpusSelectionTests
    {
        [Fact]
        public void GeneratedCorpus_WhenPresent_LoadsAndHasMelodies()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            Assert.True(corpus.Melodies.Length > 0);
        }
    }
}

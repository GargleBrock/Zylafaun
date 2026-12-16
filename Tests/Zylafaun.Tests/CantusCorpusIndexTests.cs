using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class CantusCorpusIndexTests
    {
        [Fact]
        public void Index_WhenGeneratedCorpusPresent_HasItems()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            var index = new CantusMelodyCorpusIndex(corpus);
            Assert.True(index.Count > 0);
        }

        [Fact]
        public void GeneratedCorpus_WhenPresent_HasNoContaminatedRawTokens()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return;

            var badTokens = new[] { "Model", "Mode", "Cantus", "&" };

            var bad = corpus.Melodies
                .Where(m => !string.IsNullOrWhiteSpace(m.Raw))
                .Where(m => badTokens.Any(t => m.Raw.Contains(t, StringComparison.OrdinalIgnoreCase)))
                .Select(m => new { m.MelodyId, m.Raw })
                .Take(5)
                .ToList();

            Assert.True(bad.Count == 0, "Generated corpus contains contaminated Raw entries (expected 0). Example(s): " +
                                      string.Join(" | ", bad.Select(b => $"{b.MelodyId}: {b.Raw}")));
        }
    }
}

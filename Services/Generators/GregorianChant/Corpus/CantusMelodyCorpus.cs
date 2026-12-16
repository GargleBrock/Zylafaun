using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed record CantusMelodyCorpus(
        string Source,
        string License,
        ImmutableArray<CantusMelodyEntry> Melodies,
        IReadOnlyDictionary<string, int>? ListPageByMelodyId = null);
}

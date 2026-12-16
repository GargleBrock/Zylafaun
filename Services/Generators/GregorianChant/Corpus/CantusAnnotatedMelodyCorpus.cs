using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed record CantusAnnotatedMelodyCorpus(
        string Source,
        string License,
        ImmutableArray<CantusAnnotatedMelodyEntry> Melodies);
}

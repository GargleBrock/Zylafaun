using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed record CantusAnnotatedMelodyEntry(
        string MelodyId,
        int Mode,
        string Raw,
        ImmutableArray<int> Pitches,
        ImmutableArray<CantusFunctionalSegment> Segments);
}

using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed record CantusFunctionalIndex(
        string Source,
        string License,
        ImmutableArray<CantusFunctionalIndexModeBucket> Modes);

    public sealed record CantusFunctionalIndexModeBucket(
        int Mode,
        ImmutableArray<CantusFunctionalIndexFunctionBucket> Functions);

    public sealed record CantusFunctionalIndexFunctionBucket(
        CantusFunctionalKind Kind,
        ImmutableArray<CantusFunctionalIndexItem> Items);
}

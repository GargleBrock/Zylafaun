namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed record CantusFunctionalSegment(
        CantusFunctionalKind Kind,
        PitchIndexRange Range,
        double Confidence = 1.0);
}

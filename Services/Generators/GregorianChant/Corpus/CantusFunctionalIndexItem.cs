namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed record CantusFunctionalIndexItem(
        string MelodyId,
        PitchIndexRange Range,
        double Confidence = 1.0);
}

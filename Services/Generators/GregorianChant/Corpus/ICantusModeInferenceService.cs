using System;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public readonly record struct CantusInferredMode(int Mode, double Confidence)
    {
        public bool IsKnown => Mode is >= 1 and <= 8;
    }

    public interface ICantusModeInferenceService
    {
        CantusInferredMode? TryInferMode(string melodyId, string rawVolpiano);
    }

    internal sealed class NullCantusModeInferenceService : ICantusModeInferenceService
    {
        public CantusInferredMode? TryInferMode(string melodyId, string rawVolpiano) => null;
    }
}

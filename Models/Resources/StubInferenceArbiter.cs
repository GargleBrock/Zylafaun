namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Stub Integrator: minimal pass-through implementation that returns inputs as-is with no influences.
    /// Replace with real Schematic logic (conflict resolution, influence derivation) later.
    /// </summary>
    public sealed class StubInferenceArbiter : IInferenceArbiter
    {
        public (IReadOnlyList<ResolvedResource> locals, IReadOnlyDictionary<string, object?> influences) Arbitrate(
            int channelIndex, Span segment, IReadOnlyList<ResolvedResource> resolvedLocalCandidates)
        {
            return (resolvedLocalCandidates.ToList(), new Dictionary<string, object?>());
        }
    }
}

namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Integrator: arbitrates complex Local Intent cases and produces derived influences.
    /// Core component of the Schematic layer (penultimate) that resolves conflicts between
    /// overlapping resources and generates contextual influences (register bias, density curves, etc.)
    /// before passing the unified ChannelSchematic to Voice/Surface channels (ultimate).
    /// </summary>
    public interface IInferenceArbiter
    {
        (IReadOnlyList<ResolvedResource> locals, IReadOnlyDictionary<string, object?> influences)
            Arbitrate(int channelIndex, Span segment, IReadOnlyList<ResolvedResource> resolvedLocalCandidates);
    }
}

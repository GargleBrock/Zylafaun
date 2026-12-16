namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Resolves authoritative resources referenced by surface span descriptors.
    /// Minimal contract to support generators and analysis without embedding payloads in spans.
    /// </summary>
    public interface ISpanResolutionService
    {
        /// <summary>
        /// Resolve all resource references in the descriptor to concrete payloads via the registry.
        /// Returns a list of successful resolutions (Kind, Id, VersionUsed, Payload).
        /// </summary>
        IReadOnlyList<ResolvedResource> ResolveResources(Zylafaun.Models.SurfaceSpanDescriptor descriptor);

        /// <summary>
        /// Try resolve a single resource reference to its payload.
        /// </summary>
        bool TryResolve(ResourceRef reference, out ResolvedResource? resolved);
    }

    /// <summary>
    /// Result of resolving a resource reference (identity + payload).
    /// </summary>
    public sealed record ResolvedResource(ResourceKind Kind, string Id, int VersionUsed, object Payload);
}
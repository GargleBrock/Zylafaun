namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Minimal implementation that resolves references using ResourceRegistry.
    /// No blending/precedence logic is applied here; that will be layered on top later.
    /// </summary>
    public sealed class SpanResolutionService : ISpanResolutionService
    {
        private readonly ResourceRegistry _registry;

        public SpanResolutionService(ResourceRegistry registry)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        public IReadOnlyList<ResolvedResource> ResolveResources(Zylafaun.Models.SurfaceSpanDescriptor descriptor)
        {
            var list = new List<ResolvedResource>(descriptor.ResourceRefs.Length);
            foreach (var r in descriptor.ResourceRefs)
            {
                if (TryResolve(r, out var resolved) && resolved != null)
                {
                    list.Add(resolved);
                }
            }
            return list;
        }

        public bool TryResolve(ResourceRef reference, out ResolvedResource? resolved)
        {
            resolved = null;
            if (_registry.TryResolve(reference, out var payload) && payload != null)
            {
                // Determine the effective version: either the pinned version or latest from registry
                int version = reference.Version ?? GetLatestVersion(reference.Kind, reference.Id);
                if (version >= 0)
                {
                    resolved = new ResolvedResource(reference.Kind, reference.Id, version, payload);
                    return true;
                }
            }
            return false;
        }

        private int GetLatestVersion(ResourceKind kind, string id)
        {
            var versions = _registry.GetVersions(kind, id);
            if (versions.Count == 0) return -1;
            // versions is sorted ascending due to SortedList usage in registry
            return versions[^1];
        }
    }
}
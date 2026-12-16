using System.Collections.Immutable;

namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Selects winning surface span descriptors over a time window using precedence and specificity.
    /// Part of the Schematic layer: resolves conflicts before passing unified context to Integrator.
    /// - Lower Precedence values win (see PrecedencePolicy).
    /// - For equal precedence, shorter spans (higher specificity) win.
    /// - For equal specificity, earlier start wins.
    /// Returns one winning descriptor per precedence category. No blending in this minimal version.
    /// </summary>
    public sealed class PrecedenceSelectionService
    {
        private readonly SurfaceSpanStore _store;
        private readonly ISpanResolutionService _resolver;
        private readonly IInferenceArbiter? _arbiter;

        public PrecedenceSelectionService(SurfaceSpanStore store, ISpanResolutionService resolver)
            : this(store, resolver, null)
        {
        }

        public PrecedenceSelectionService(SurfaceSpanStore store, ISpanResolutionService resolver, IInferenceArbiter? arbiter)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
            _arbiter = arbiter;
        }

        public ImmutableArray<SurfaceSpanDescriptor> SelectWinningDescriptors(int channelIndex, Span length)
        {
            var candidates = _store.Query(channelIndex, length);
            if (candidates.IsEmpty)
                return ImmutableArray<SurfaceSpanDescriptor>.Empty;

            // Order: precedence ASC (lower wins), specificity ASC (shorter span wins),
            // start ASC (earlier start wins), then by id for determinism.
            var ordered = candidates
                .OrderBy(d => d.Precedence)
                .ThenBy(d => d.Time.End - d.Time.Start) // shorter span => higher specificity (ascending length)
                .ThenBy(d => d.Time.Start)
                .ThenBy(d => d.Id, StringComparer.Ordinal)
                .ToArray();

            var selected = new List<SurfaceSpanDescriptor>(ordered.Length);
            var seenCategories = new HashSet<int>();
            foreach (var d in ordered)
            {
                if (seenCategories.Add(d.Precedence))
                {
                    selected.Add(d);
                }
            }

            return selected.ToImmutableArray();
        }

        public ImmutableArray<ResolvedResource> SelectAndResolveResources(int channelIndex, Span length)
        {
            var winners = SelectWinningDescriptors(channelIndex, length);
            if (winners.IsEmpty)
                return ImmutableArray<ResolvedResource>.Empty;

            var resolved = new List<ResolvedResource>();
            foreach (var d in winners)
            {
                var list = _resolver.ResolveResources(d);
                if (list != null && list.Count > 0)
                    resolved.AddRange(list);
            }
            return resolved.ToImmutableArray();
        }

        /// <summary>
        /// Select, resolve, and arbitrate resources, returning both resolved resources and derived influences.
        /// </summary>
        public (ImmutableArray<ResolvedResource> Resources, IReadOnlyDictionary<string, object?> Influences)
            SelectAndResolveWithInfluences(int channelIndex, Span length)
        {
            var winners = SelectWinningDescriptors(channelIndex, length);
            if (winners.IsEmpty)
                return (ImmutableArray<ResolvedResource>.Empty, new Dictionary<string, object?>());

            // Resolve all winners
            var allResolved = new List<ResolvedResource>();
            foreach (var d in winners)
            {
                var list = _resolver.ResolveResources(d);
                if (list != null && list.Count > 0)
                    allResolved.AddRange(list);
            }

            // If arbiter exists, use it to derive influences
            if (_arbiter != null && allResolved.Count > 0)
            {
                var (arbitratedResources, influences) = _arbiter.Arbitrate(channelIndex, length, allResolved);
                return (arbitratedResources.ToImmutableArray(), influences);
            }

            // No arbiter - return resolved resources with empty influences
            return (allResolved.ToImmutableArray(), new Dictionary<string, object?>());
        }
    }
}
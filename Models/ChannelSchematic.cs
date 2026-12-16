using System.Collections.Immutable;
using Zylafaun.Models.Resources;

namespace Zylafaun.Models
{
    /// <summary>
    /// ChannelSchematic: unified context snapshot produced by the Schematic layer
    /// for a channel over a time segment. Immutable; built from authoritative intents
    /// (Foundation, Structural, Role) and derived influences via the Integrator.
    /// 
    /// The Schematic layer (penultimate) resolves deep structure resources and arbitrates
    /// conflicts before passing this schematic to the composition blackboard for integration.
    /// 
    /// <see cref="ChannelIndex"/> is a domain-partitioned key managed by
    /// <see cref="ChannelKeyManager"/>. Use <see cref="ChannelKeyManager.GetDomain"/>
    /// to determine whether a key belongs to Composition, LocalResource, or System scope.
    /// </summary>
    public sealed class ChannelSchematic
    {
        public int ChannelIndex { get; }
        public Span Segment { get; }

        // Single-source intents
        public ResolvedResource? Foundation { get; }
        public ResolvedResource? Structural { get; }
        public ResolvedResource? Role { get; }

        // Arbitrated local intents (e.g., motifs, constraints)
        public ImmutableArray<ResolvedResource> LocalIntents { get; }

        // Derived influences (e.g., register bias, density curve)
        public ImmutableDictionary<string, object?> Influences { get; }

        // Provenance: which descriptors contributed
        public ImmutableArray<SurfaceSpanDescriptor> Sources { get; }

        public ChannelSchematic(
            int channelIndex,
            Span segment,
            ResolvedResource? foundation,
            ResolvedResource? structural,
            ResolvedResource? role,
            IEnumerable<ResolvedResource>? localIntents,
            IEnumerable<KeyValuePair<string, object?>>? influences,
            IEnumerable<SurfaceSpanDescriptor>? sources)
        {
            ChannelIndex = channelIndex;
            Segment = segment;
            Foundation = foundation;
            Structural = structural;
            Role = role;
            LocalIntents = (localIntents ?? Array.Empty<ResolvedResource>()).ToImmutableArray();
            Influences = (influences ?? Array.Empty<KeyValuePair<string, object?>>()).ToImmutableDictionary(StringComparer.Ordinal);
            Sources = (sources ?? Array.Empty<SurfaceSpanDescriptor>()).ToImmutableArray();
        }
    }
}

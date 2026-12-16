using System.Collections.Immutable;
using Zylafaun.Models.Resources;

namespace Zylafaun.Models
{
    /// <summary>
    /// Lightweight descriptor for a surface span on a specific channel that references authoritative resources.
    /// Contains identity, temporal bounds (in chronons), and small local parameters; heavy payloads live in resources.
    /// Time.Start and Time.End are chronon positions in the score (composition mode metric grid).
    /// </summary>
    public sealed class SurfaceSpanDescriptor
    {
        public string Id { get; }
        public int ChannelIndex { get; }
        public Span Time { get; }
        public ImmutableArray<ResourceRef> ResourceRefs { get; }
        public ImmutableDictionary<string, object?> LocalParams { get; }
        public int Precedence { get; }

        public SurfaceSpanDescriptor(
            string id,
            int channelIndex,
            Span time,
            IEnumerable<ResourceRef> resourceRefs,
            IEnumerable<KeyValuePair<string, object?>>? localParams = null,
            int precedence = PrecedencePolicy.DefaultLocalPrecedence)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Span descriptor id must be provided.", nameof(id));
            if (time.End <= time.Start) throw new ArgumentException("Time span must be non-empty.", nameof(time));

            Id = id.Trim();
            ChannelIndex = channelIndex;
            Time = time;
            ResourceRefs = (resourceRefs ?? Array.Empty<ResourceRef>()).ToImmutableArray();
            LocalParams = (localParams ?? Array.Empty<KeyValuePair<string, object?>>()).ToImmutableDictionary(StringComparer.Ordinal);
            Precedence = precedence;
        }

        public override string ToString()
        {
            return $"{Id}@ch{ChannelIndex}[{Time.Start},{Time.End}) refs:{ResourceRefs.Length} precedence:{Precedence}";
        }
    }
}
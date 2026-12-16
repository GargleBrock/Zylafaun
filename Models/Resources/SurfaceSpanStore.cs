using System.Collections.Immutable;

namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// In-memory store for surface span descriptors keyed by channel index.
    /// Provides simple interval queries (chronon-based) and deterministic ordering.
    /// Spans represent metric positions in composition mode, not performance-time ticks.
    /// </summary>
    public sealed class SurfaceSpanStore
    {
        // Per-channel list of descriptors; kept sorted by start then end for determinism
        private readonly Dictionary<int, List<SurfaceSpanDescriptor>> _byChannel = new();

        private readonly object _sync = new();

        public void Upsert(SurfaceSpanDescriptor descriptor)
        {
            if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));

            lock (_sync)
            {
                if (!_byChannel.TryGetValue(descriptor.ChannelIndex, out var list))
                {
                    list = new List<SurfaceSpanDescriptor>();
                    _byChannel[descriptor.ChannelIndex] = list;
                }

                int idx = list.FindIndex(d => d.Id.Equals(descriptor.Id, StringComparison.Ordinal));
                if (idx >= 0) list[idx] = descriptor;
                else list.Add(descriptor);

                list.Sort((a, b) =>
                {
                    int c = a.Time.Start.CompareTo(b.Time.Start);
                    if (c != 0) return c;
                    return a.Time.End.CompareTo(b.Time.End);
                });
            }
        }

        public bool Remove(int channelIndex, string descriptorId)
        {
            if (string.IsNullOrWhiteSpace(descriptorId)) return false;
            lock (_sync)
            {
                if (!_byChannel.TryGetValue(channelIndex, out var list)) return false;
                int idx = list.FindIndex(d => d.Id.Equals(descriptorId, StringComparison.Ordinal));
                if (idx < 0) return false;
                list.RemoveAt(idx);
                return true;
            }
        }

        public ImmutableArray<SurfaceSpanDescriptor> Query(int channelIndex, Span length)
        {
            lock (_sync)
            {
                if (!_byChannel.TryGetValue(channelIndex, out var list) || list.Count == 0)
                    return ImmutableArray<SurfaceSpanDescriptor>.Empty;

                var results = new List<SurfaceSpanDescriptor>(list.Count);
                foreach (var d in list)
                {
                    if (d.Time.Overlaps(length))
                        results.Add(d);
                }
                return results.ToImmutableArray();
            }
        }

        public ImmutableArray<SurfaceSpanDescriptor> GetAll(int channelIndex)
        {
            lock (_sync)
            {
                if (!_byChannel.TryGetValue(channelIndex, out var list) || list.Count == 0)
                    return ImmutableArray<SurfaceSpanDescriptor>.Empty;
                return list.ToImmutableArray();
            }
        }

        public IEnumerable<SurfaceSpanDescriptor> EnumerateAll()
        {
            lock (_sync)
            {
                foreach (var kvp in _byChannel)
                {
                    foreach (var desc in kvp.Value)
                        yield return desc;
                }
            }
        }

        public void ClearAll()
        {
            lock (_sync) _byChannel.Clear();
        }
    }
}
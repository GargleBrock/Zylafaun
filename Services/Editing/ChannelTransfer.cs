using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The channel arithmetic behind a drag that carries events from one set of
    /// channels onto another (ruling D219). The velocity lane's circle buttons, in
    /// their A state with no solo running, name the DESTINATION channels; the events the drag is carrying
    /// name the SOURCE channels. This class answers the one question that is neither
    /// drawing nor pointer handling: which source channel's material lands on which
    /// destination channel.
    ///
    /// <para>It holds no view state and touches no composition. A caller with no
    /// window can ask it the same question with the same two lists (D78).</para>
    /// </summary>
    public static class ChannelTransfer
    {
        /// <summary>
        /// The resolved answer: for each source channel, the destination channels its
        /// material is written to. A source may map to several destinations (the same
        /// material is written to each) and several sources may map to one destination
        /// (their material is merged there).
        /// </summary>
        public sealed record Mapping(IReadOnlyDictionary<int, IReadOnlyList<int>> SourceToDestinations)
        {
            /// <summary>Every destination channel named by the mapping, ascending.</summary>
            public IReadOnlyList<int> Destinations => SourceToDestinations.Values
                .SelectMany(v => v).Distinct().OrderBy(c => c).ToList();

            /// <summary>
            /// True when the mapping leaves every source channel writing to itself —
            /// nothing crosses channels, so the drag is an ordinary in-place move or
            /// copy and the destination machinery is not needed.
            /// </summary>
            public bool IsIdentity => SourceToDestinations
                .All(kv => kv.Value.Count == 1 && kv.Value[0] == kv.Key);
        }

        /// <summary>
        /// Maps <paramref name="sourceChannels"/> onto <paramref name="destinationChannels"/>
        /// by the ruled correspondence (D219):
        /// <list type="bullet">
        /// <item>No destinations picked — null is returned with no refusal. The drag is
        /// an ordinary move or copy and every event stays on its own channel.</item>
        /// <item>Equal counts — the two lists pair off in ascending channel-index
        /// order, first with first.</item>
        /// <item>One source, several destinations — that source's material is written
        /// to every destination.</item>
        /// <item>Several sources, one destination — every source's material is merged
        /// onto that destination.</item>
        /// <item>Any other unequal pair (both counts above one and different) — no
        /// mapping is produced and <paramref name="refusalReason"/> states both
        /// counts. There is no correspondence to guess at.</item>
        /// </list>
        /// </summary>
        /// <param name="sourceChannels">The channels the dragged events sit on. Order is
        /// immaterial; the method sorts ascending.</param>
        /// <param name="destinationChannels">The channels picked on the velocity lane.
        /// Order is immaterial; the method sorts ascending.</param>
        /// <param name="refusalReason">Set to the reason when no mapping can be made and
        /// the caller must refuse the drag; null when a mapping was produced OR when
        /// there was simply nothing to map.</param>
        public static Mapping? MapChannels(
            IReadOnlyList<int> sourceChannels,
            IReadOnlyList<int> destinationChannels,
            out string? refusalReason)
        {
            refusalReason = null;
            if (sourceChannels == null) throw new ArgumentNullException(nameof(sourceChannels));

            var sources = sourceChannels.Distinct().OrderBy(c => c).ToList();
            var destinations = (destinationChannels ?? Array.Empty<int>())
                .Distinct().OrderBy(c => c).ToList();

            if (sources.Count == 0) return null;
            if (destinations.Count == 0) return null;

            var map = new Dictionary<int, IReadOnlyList<int>>();

            if (sources.Count == destinations.Count)
            {
                for (int i = 0; i < sources.Count; i++)
                    map[sources[i]] = new[] { destinations[i] };
                return new Mapping(map);
            }

            if (sources.Count == 1)
            {
                map[sources[0]] = destinations;
                return new Mapping(map);
            }

            if (destinations.Count == 1)
            {
                foreach (var s in sources) map[s] = new[] { destinations[0] };
                return new Mapping(map);
            }

            refusalReason =
                $"The dragged events lie on {sources.Count} channels and " +
                $"{destinations.Count} destination channels are picked on the " +
                "Velocity / Aftertouch lane. Those counts do not correspond: the " +
                "channels pair off only when the counts are equal, when one channel " +
                "is dragged onto several, or when several are dragged onto one. Pick " +
                $"a destination count of 1 or {sources.Count} and drag again.";
            return null;
        }
    }
}

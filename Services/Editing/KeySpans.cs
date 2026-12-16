using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The measures a key stands in on one staff (D399 eleventh amendment, his order 2026-12-14:
    /// "The key lane needs the same toggle, start and end fields, and labels as the meter lane").
    /// A key is stored as a marker that governs the staff until its next key marker, the master
    /// channel's standing in where the staff has none of its own yet; these methods read where
    /// such a key begins and ends. A marker that names the key already standing is no change, and
    /// a staff without any key reads as C major.
    /// </summary>
    public static class KeySpans
    {
        private static readonly IdiomSignature NoSignature = IdiomSignature.FromKey(new KeySignature(0, "Major"));

        /// <summary>The key the staff stands in at the instant; C major where no marker governs it.</summary>
        public static IdiomSignature KeyAt(Composition composition, int channel, ulong at)
            => KeyChangePoints.InForce(composition, channel, at)?.Signature ?? NoSignature;

        /// <summary>The first instant after <paramref name="at"/> at which the staff's key is another
        /// than at <paramref name="at"/>; null when it stands to the end of the piece.</summary>
        public static ulong? NextChange(Composition composition, int channel, ulong at)
        {
            var here = KeyAt(composition, channel, at);
            foreach (ulong t in MarkerTimes(composition, channel).Where(t => t > at))
                if (!Equals(KeyAt(composition, channel, t), here)) return t;
            return null;
        }

        /// <summary>
        /// The first and the last measure the key standing at the instant stands in. A change inside
        /// a measure leaves that measure in both keys: it is the last of the one and the first of the other.
        /// </summary>
        public static (int First, int Last) RunAround(Composition composition, int channel, ulong at)
        {
            var here = KeyAt(composition, channel, at);
            ulong from = 0;
            foreach (ulong t in MarkerTimes(composition, channel).Where(t => t <= at).Append(0UL).OrderByDescending(t => t))
            {
                if (!Equals(KeyAt(composition, channel, t), here)) break;
                from = t;
            }
            int last = NextChange(composition, channel, at) is ulong next
                ? KeyChangePoints.MeasureNumberAt(composition, next - 1)
                : composition.Measures.Count == 0 ? 1 : composition.Measures[^1].MeasureNumber;
            return (KeyChangePoints.MeasureNumberAt(composition, from), last);
        }

        /// <summary>The instant a span ending with that measure ends at; null when the piece has no such measure.</summary>
        public static ulong? EndOf(Composition composition, int measureNumber)
            => composition.GetMeasure(measureNumber) is { } measure ? measure.StartTime + measure.Duration : null;

        /// <summary>True when the staff stands in <paramref name="signature"/>, by a marker, from the
        /// one instant up to the other (null: to the end of the piece).</summary>
        internal static bool StandsThroughout(Composition composition, int channel, ulong from, ulong? until, IdiomSignature signature)
            => MarkerTimes(composition, channel).Where(t => t > from && (until == null || t < until)).Prepend(from)
                .All(t => Equals(KeyChangePoints.InForce(composition, channel, t)?.Signature, signature));

        /// <summary>
        /// What the staff reads from the instant on, as it is now: its key there and, where it
        /// follows the master channel, each later change it takes from there before a marker of its
        /// own. A marker of the staff's own written before the instant would hide these.
        /// </summary>
        internal static IReadOnlyList<(ulong At, IdiomSignature Key)> ReadingsFrom(Composition composition, int channel, ulong at)
        {
            if (composition.Measures.Count == 0 || at >= composition.Measures[^1].StartTime + composition.Measures[^1].Duration)
                return Array.Empty<(ulong, IdiomSignature)>();
            var readings = new List<(ulong At, IdiomSignature Key)> { (at, KeyAt(composition, channel, at)) };
            foreach (ulong t in MarkerTimes(composition, channel).Where(t => t > at))
            {
                if (composition.ChannelKeySignatureAt(channel, t) != null) break;
                var key = KeyAt(composition, channel, t);
                if (!Equals(key, readings[^1].Key)) readings.Add((t, key));
            }
            return readings;
        }

        /// <summary>The staff's own key markers after the one instant and before the other (null: to the end of the piece).</summary>
        internal static IReadOnlyList<(ChannelBar Bar, ZyKeySignature Marker)> OwnMarkersBetween(
            Composition composition, int channel, ulong after, ulong? until)
            => composition.Measures
                .Select(m => m.GetChannelBar(channel)).OfType<ChannelBar>()
                .SelectMany(bar => bar.Events.OfType<ZyKeySignature>().Select(marker => (Bar: bar, Marker: marker)))
                .Where(p => p.Marker.Origin == ChronOrigin.Authored
                            && p.Marker.AbsoluteStartTime > after && (until == null || p.Marker.AbsoluteStartTime < until))
                .ToList();

        /// <summary>Where the key markers stand that the staff can read, its own and the master channel's, in order.</summary>
        private static IReadOnlyList<ulong> MarkerTimes(Composition composition, int channel)
        {
            int master = composition.GetFoundationChannel()?.ChannelIndex ?? channel;
            var times = new SortedSet<ulong>();
            foreach (var measure in composition.Measures)
                foreach (int ch in master == channel ? new[] { channel } : new[] { channel, master })
                    if (measure.GetChannelBar(ch) is { } bar)
                        foreach (var key in bar.Events.OfType<ZyKeySignature>())
                            if (key.Origin == ChronOrigin.Authored) times.Add(key.AbsoluteStartTime);
            return times.ToList();
        }

        /// <summary>The mode one of the piece's pitched staves but <paramref name="except"/> stands in
        /// somewhere from the one instant up to the other, or null when none does.</summary>
        internal static LetteredModeSignature? ModeOfOtherStavesBetween(
            Composition composition, ulong from, ulong until, int? except)
            => ModalStaves.PitchedStaves(composition).Where(ch => ch != except)
                .SelectMany(ch => MarkerTimes(composition, ch).Where(t => t > from && t < until).Prepend(from)
                    .Select(t => KeyAt(composition, ch, t)))
                .OfType<LetteredModeSignature>().FirstOrDefault();
    }
}

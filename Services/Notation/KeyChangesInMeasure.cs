using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Editing;

namespace Zylafaun.Services.Notation
{
    /// <summary>A key or mode that begins inside a measure: where, in chronons from the measure's
    /// start, and the staff letters in force from there.</summary>
    public readonly record struct KeyChangeInMeasure(ulong Offset, StaffLetterMap Letters);

    /// <summary>
    /// Where a channel's key changes inside a measure (D399 seventh amendment, 2026-12-12): at each
    /// key-signature marker standing after the measure's start, the channel's own or the master
    /// channel's. The key at the measure's start is not among them.
    /// </summary>
    public static class KeyChangesInMeasure
    {
        private static readonly IReadOnlyList<KeyChangeInMeasure> None = Array.Empty<KeyChangeInMeasure>();

        /// <summary>The changes inside a measure of a composition, in time order.</summary>
        public static IReadOnlyList<KeyChangeInMeasure> Of(Composition? composition, int channel, Measure measure)
        {
            if (composition == null || measure == null) return None;
            var offsets = Offsets(measure, channel);
            if (composition.GetFoundationChannel()?.ChannelIndex is int root && root != channel)
                offsets = offsets.Concat(Offsets(measure, root));
            return Read(offsets, o => StaffLetterMap.Resolve(composition, channel, measure.StartTime + o));
        }

        /// <summary>The same for an asset's workspace (D475).</summary>
        public static IReadOnlyList<KeyChangeInMeasure> OfAsset(
            IReadOnlyList<Measure> measures, int channel, Measure measure, MelodyAsset? asset)
            => measures == null || measure == null
                ? None
                : Read(Offsets(measure, channel), o => StaffLetterMap.ResolveForAsset(measures, channel, measure.StartTime + o, asset));

        private static IReadOnlyList<KeyChangeInMeasure> Read(IEnumerable<ulong> offsets, Func<ulong, StaffLetterMap> letters)
        {
            List<KeyChangeInMeasure>? changes = null;
            foreach (ulong offset in offsets.Distinct().OrderBy(o => o))
                (changes ??= new()).Add(new KeyChangeInMeasure(offset, letters(offset)));
            return changes ?? None;
        }

        private static IEnumerable<ulong> Offsets(Measure measure, int channel)
            => measure.GetChannelBar(channel)?.Events.OfType<ZyKeySignature>()
                   .Where(k => k.Origin == ChronOrigin.Authored && k.StartTime > 0)
                   .Select(k => k.StartTime)
               ?? Enumerable.Empty<ulong>();

        /// <summary>The letters in force at a point of a measure: the last change at or before it,
        /// else those of the measure's start.</summary>
        public static StaffLetterMap At(ulong offset, StaffLetterMap atStart, IReadOnlyList<KeyChangeInMeasure> changes)
        {
            var letters = atStart;
            foreach (var change in changes)
            {
                if (change.Offset > offset) break;
                letters = change.Letters;
            }
            return letters;
        }
    }
}

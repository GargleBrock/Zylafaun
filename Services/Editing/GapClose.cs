using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The arithmetic of the Close the Gap delete choice (ruling D259): the deleted
    /// events' spans become removed slices of the timeline, and every event starting
    /// at or after a slice's end moves leftward by the summed length of the slices
    /// before it, so the deleted time closes instead of being filled. Pure math over
    /// (start, end) chronon pairs, so it is testable with no window (D78); the
    /// piano-roll lane applies the results to the channel bars.
    /// </summary>
    public static class GapClose
    {
        /// <summary>
        /// Merges raw spans into disjoint, ascending slices. Overlapping and
        /// exactly-adjacent spans join into one slice; empty spans (end &lt;= start)
        /// are dropped.
        /// </summary>
        public static List<(ulong Start, ulong End)> MergeSlices(IEnumerable<(ulong Start, ulong End)> spans)
        {
            var merged = new List<(ulong Start, ulong End)>();
            foreach (var (s, e) in spans.Where(x => x.End > x.Start).OrderBy(x => x.Start))
            {
                if (merged.Count > 0 && s <= merged[^1].End)
                {
                    if (e > merged[^1].End) merged[^1] = (merged[^1].Start, e);
                }
                else
                {
                    merged.Add((s, e));
                }
            }
            return merged;
        }

        /// <summary>
        /// The distance an event starting at <paramref name="eventStart"/> moves
        /// leftward: the summed length of every slice ending at or before it. An
        /// event before the first slice moves 0.
        /// </summary>
        public static ulong ShiftAmountAt(ulong eventStart, IReadOnlyList<(ulong Start, ulong End)> slices)
        {
            ulong shift = 0;
            foreach (var (s, e) in slices)
            {
                if (e <= eventStart) shift += e - s;
                else break;
            }
            return shift;
        }

        /// <summary>
        /// True when the span [<paramref name="eventStart"/>, <paramref name="eventEnd"/>)
        /// overlaps any slice. Touching endpoints do not overlap, and a zero-length
        /// span overlaps nothing.
        /// </summary>
        public static bool OverlapsAny(ulong eventStart, ulong eventEnd, IReadOnlyList<(ulong Start, ulong End)> slices)
        {
            if (eventEnd <= eventStart) return false;
            foreach (var (s, e) in slices)
            {
                if (s >= eventEnd) break;
                if (e > eventStart) return true;
            }
            return false;
        }
    }
}

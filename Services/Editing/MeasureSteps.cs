using System;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// D617 (his order 2026-12-31): moving by a number of measures, and the zoom that shows a
    /// number of measures. The measures are counted, not a length: over a change of meter eight
    /// measures are still eight.
    /// </summary>
    public static class MeasureSteps
    {
        /// <summary>
        /// The place <paramref name="count"/> measures after <paramref name="at"/> (before it when
        /// negative), as far into its measure as <paramref name="at"/> is into its own; the start
        /// of that measure when it is too short for that. Never before the first measure's start
        /// nor past the last one's end.
        /// </summary>
        public static double Move(IReadOnlyList<Measure> measures, double at, int count)
        {
            if (measures.Count == 0) return at;
            double start = measures[0].StartTime, end = measures[^1].EndTime;
            at = Math.Clamp(at, start, end);

            int index = measures.Count;   // at the very end: the start of the measure that would follow
            double into = 0;
            for (int i = 0; i < measures.Count; i++)
                if (at < measures[i].EndTime)
                {
                    (index, into) = (i, at - measures[i].StartTime);
                    break;
                }

            int target = index + count;
            if (target < 0) return start;
            if (target >= measures.Count) return end;
            return measures[target].StartTime + (into < measures[target].Duration ? into : 0);
        }

        /// <summary>
        /// The horizontal scale at which the first <paramref name="count"/> measures fill
        /// <paramref name="width"/>. A piece with fewer has measures as wide as if there were that
        /// many. 0 when there is nothing to measure.
        /// </summary>
        public static double ScaleShowing(IReadOnlyList<Measure>? measures, int count, double width, double pixelsPerChrononAtScaleOne)
        {
            if (measures == null || measures.Count == 0 || width <= 0 || pixelsPerChrononAtScaleOne <= 0) return 0;
            int have = Math.Min(count, measures.Count);
            double length = 0;
            for (int i = 0; i < have; i++) length += measures[i].Duration;
            if (length <= 0) return 0;
            return width / (length * count / have * pixelsPerChrononAtScaleOne);
        }
    }
}

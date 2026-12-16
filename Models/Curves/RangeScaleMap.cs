using System;
using System.Collections.Generic;

namespace Zylafaun.Models.Curves
{
    /// <summary>
    /// D520 fourth amendment (his words 2026-11-17: "The Alt-click range compression slider
    /// should move all points towards the average of all points, but it must do that
    /// proportionally so that one point which was once higher than another never changes in
    /// that relationship"): the arithmetic of a range scale, shared by the line lanes
    /// (<see cref="IRangeScaledCurve"/>) and a voice's velocities
    /// (<c>Services.Editing.VelocityRangeScale</c>).
    ///
    /// <para>The AVERAGE is the plain mean of the points' set values: of a line's control
    /// points, or of a voice's notes. Every shown value is the average plus the point's
    /// distance from the average times one factor, so the order of the points never changes
    /// and the distances between them keep their proportions.</para>
    ///
    /// <para>−1: the factor is 0, every point stands on the average. Between −1 and 0: the
    /// factor is 1 + m, each point that fraction of its distance from the average. 0: the set
    /// values. Between 0 and +1: the factor grows from 1 toward the largest factor that keeps
    /// every point inside the dimension; at +1 the point that reaches an edge first (the top
    /// or the bottom) stands on it, and the others are spread about the average in the same
    /// proportion. Points that all have one set value have nothing to scale.</para>
    /// </summary>
    public static class RangeScaleMap
    {
        /// <summary>
        /// The gain and offset for a range scale <paramref name="scale"/> (−1 to +1) over the
        /// points' set values <paramref name="setValues"/>, on a dimension running from 0 to
        /// <paramref name="top"/>: shown = set × gain + offset.
        /// </summary>
        public static (double Gain, double Offset) About(double scale, IEnumerable<double> setValues, double top)
        {
            double m = double.IsNaN(scale) ? 0.0 : Math.Clamp(scale, -1.0, 1.0);
            if (m == 0.0) return (1.0, 0.0);

            double sum = 0, lo = double.MaxValue, hi = double.MinValue;
            int count = 0;
            foreach (double v in setValues)
            {
                sum += v;
                count++;
                if (v < lo) lo = v;
                if (v > hi) hi = v;
            }
            if (count == 0 || hi - lo < 1e-9 * Math.Max(1.0, top)) return (1.0, 0.0);
            double mean = sum / count;

            double factor;
            if (m < 0.0)
            {
                factor = 1.0 + m;
            }
            else
            {
                // The largest factor that keeps the highest point at or below the top and the
                // lowest at or above the bottom.
                double most = double.MaxValue;
                if (hi > mean) most = Math.Min(most, (top - mean) / (hi - mean));
                if (lo < mean) most = Math.Min(most, mean / (mean - lo));
                if (most == double.MaxValue || most < 1.0) most = 1.0;
                factor = 1.0 + m * (most - 1.0);
            }
            return (factor, mean * (1.0 - factor));
        }
    }
}

using System.Collections.Generic;

namespace Zylafaun.Views.Controls.Palettes
{
    /// <summary>One lane of a palette: the run of buttons it holds, and its total width.</summary>
    public readonly record struct PaletteLane(int FirstIndex, int Count, double Width);

    /// <summary>
    /// The palette's lane arithmetic (ruling D252 point 7), kept apart from the panel
    /// that draws it so it can be exercised with no window: the buttons flow in
    /// order, a button joins the lane being filled while it fits, and starts the next
    /// lane when it does not.
    /// </summary>
    public static class PaletteLaneLayout
    {
        /// <summary>
        /// Fills the lanes for buttons of the given widths.
        /// <paramref name="availableWidth"/> not positive or infinite puts every
        /// button in one lane. A button wider than the whole width stands alone in
        /// its own lane rather than being dropped.
        /// </summary>
        public static IReadOnlyList<PaletteLane> Fill(
            IReadOnlyList<double> buttonWidths, double itemSpacing, double availableWidth)
        {
            var lanes = new List<PaletteLane>();
            if (buttonWidths.Count == 0) return lanes;

            bool unbounded = double.IsInfinity(availableWidth) || availableWidth <= 0;

            int first = 0;
            int inLane = 0;
            double laneWidth = 0;

            for (int i = 0; i < buttonWidths.Count; i++)
            {
                double width = buttonWidths[i];
                double added = inLane == 0 ? width : laneWidth + itemSpacing + width;

                if (inLane > 0 && !unbounded && added > availableWidth)
                {
                    lanes.Add(new PaletteLane(first, inLane, laneWidth));
                    first = i;
                    inLane = 1;
                    laneWidth = width;
                    continue;
                }

                inLane++;
                laneWidth = added;
            }

            if (inLane > 0)
                lanes.Add(new PaletteLane(first, inLane, laneWidth));

            return lanes;
        }

        /// <summary>
        /// Where a lane's run starts, so that it is CENTER-JUSTIFIED in the given
        /// width. A lane wider than the panel starts at 0 rather than being pushed
        /// off the left edge.
        /// </summary>
        public static double LaneLeft(double laneWidth, double availableWidth)
        {
            double left = (availableWidth - laneWidth) / 2;
            return left > 0 ? left : 0;
        }
    }
}

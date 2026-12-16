using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Zylafaun.Views.Controls.Palettes
{
    /// <summary>
    /// The palette's layout (ruling D252 point 7): the buttons flow in order, each
    /// lane taking the buttons that fit in it, and the buttons of a lane are
    /// CENTER-JUSTIFIED within it. Lanes stack downward.
    /// <para>
    /// A WrapPanel flows the same way but packs every lane to the left, so it cannot
    /// serve; the centering per lane is the reason this panel exists.
    /// </para>
    /// <para>
    /// The panel knows nothing of the buttons' types (his order 2026-10-22: the
    /// buttons of one type stand together). That is in the order of the definition's
    /// button list, kept by <c>PaletteDefinition.TryAdd</c> and <c>CanMove</c>, and
    /// is shown by each button's outline color (D252 seventh amendment, 2026-10-23).
    /// The shaded bands this panel drew behind the buttons of each type from
    /// 2026-10-22 are gone at his word: "the bands do not work for me."
    /// </para>
    /// </summary>
    public sealed class PaletteLanePanel : Panel
    {
        /// <summary>The gap between two buttons in a lane. A knob, defaulting to 4.</summary>
        public static readonly DependencyProperty ItemSpacingProperty =
            DependencyProperty.Register(nameof(ItemSpacing), typeof(double), typeof(PaletteLanePanel),
                new FrameworkPropertyMetadata(4.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        /// <summary>The gap between two lanes. A knob, defaulting to 4.</summary>
        public static readonly DependencyProperty LaneSpacingProperty =
            DependencyProperty.Register(nameof(LaneSpacing), typeof(double), typeof(PaletteLanePanel),
                new FrameworkPropertyMetadata(4.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double ItemSpacing
        {
            get => (double)GetValue(ItemSpacingProperty);
            set => SetValue(ItemSpacingProperty, value);
        }

        public double LaneSpacing
        {
            get => (double)GetValue(LaneSpacingProperty);
            set => SetValue(LaneSpacingProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (UIElement child in InternalChildren)
                child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            var lanes = BuildLanes(availableSize.Width);

            double widest = 0;
            double total = 0;
            for (int i = 0; i < lanes.Count; i++)
            {
                widest = Math.Max(widest, lanes[i].Width);
                total += LaneHeight(lanes[i]);
                if (i > 0) total += LaneSpacing;
            }

            // With no width given, the panel asks for the width of its widest lane —
            // which, unconstrained, is every button in one lane.
            double width = double.IsInfinity(availableSize.Width) ? widest : availableSize.Width;
            return new Size(width, total);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var lanes = BuildLanes(finalSize.Width);

            double y = 0;
            foreach (var lane in lanes)
            {
                double laneHeight = LaneHeight(lane);
                double x = PaletteLaneLayout.LaneLeft(lane.Width, finalSize.Width);

                for (int i = 0; i < lane.Count; i++)
                {
                    var child = InternalChildren[lane.FirstIndex + i];
                    var size = child.DesiredSize;
                    child.Arrange(new Rect(x, y, size.Width, laneHeight));
                    x += size.Width + ItemSpacing;
                }

                y += laneHeight + LaneSpacing;
            }

            return finalSize;
        }

        /// <summary>
        /// The lane's height: the tallest button in it. Every button on a palette
        /// carries the same height, so this is that height wherever the palette was
        /// built as ruled; it is taken from the buttons rather than assumed.
        /// </summary>
        private double LaneHeight(PaletteLane lane)
        {
            double height = 0;
            for (int i = 0; i < lane.Count; i++)
                height = Math.Max(height, InternalChildren[lane.FirstIndex + i].DesiredSize.Height);
            return height;
        }

        /// <summary>Fills the lanes from the children's measured widths.</summary>
        private IReadOnlyList<PaletteLane> BuildLanes(double availableWidth)
        {
            var widths = new List<double>(InternalChildren.Count);
            foreach (UIElement child in InternalChildren)
                widths.Add(child.DesiredSize.Width);

            return PaletteLaneLayout.Fill(widths, ItemSpacing, availableWidth);
        }
    }
}

using System;
using System.Windows;
using System.Windows.Controls;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A control lane that folds onto further rows when its window is narrow (D415 eighth
    /// amendment, his words 2026-11-26: "The Control lanes could fold to fit"). The children
    /// stand left to right, each kept whole; a child that does not fit on the row begins the
    /// next one. The LAST child is the lane's text: it takes the rest of the last row when at
    /// least <see cref="LastChildMinWidth"/> is left there, and otherwise a row of its own,
    /// the lane's full width; it is given that width, so a text trimmed with "…" ends at the
    /// lane's edge. Where the text goes depends on the lane's width alone, never on the
    /// text's length, so a readout that changes during playback never moves the rows.
    /// </summary>
    public sealed class FoldingLanePanel : Panel
    {
        public static readonly DependencyProperty LastChildMinWidthProperty = DependencyProperty.Register(
            nameof(LastChildMinWidth), typeof(double), typeof(FoldingLanePanel),
            new FrameworkPropertyMetadata(160.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public static readonly DependencyProperty RowGapProperty = DependencyProperty.Register(
            nameof(RowGap), typeof(double), typeof(FoldingLanePanel),
            new FrameworkPropertyMetadata(4.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        /// <summary>The least width the last child is given beside the other children; with
        /// less left on the row it goes to a row of its own.</summary>
        public double LastChildMinWidth
        {
            get => (double)GetValue(LastChildMinWidthProperty);
            set => SetValue(LastChildMinWidthProperty, value);
        }

        /// <summary>The space between two rows.</summary>
        public double RowGap
        {
            get => (double)GetValue(RowGapProperty);
            set => SetValue(RowGapProperty, value);
        }

        /// <summary>How many rows the last arrangement used.</summary>
        public int RowCount { get; private set; }

        protected override Size MeasureOverride(Size availableSize)
        {
            var rects = Lay(availableSize.Width, measure: true, out double height, out double width, out int rows);
            RowCount = rows;
            return new Size(double.IsInfinity(availableSize.Width) ? width : Math.Min(width, availableSize.Width), height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var rects = Lay(finalSize.Width, measure: false, out double height, out _, out int rows);
            RowCount = rows;
            int i = 0;
            foreach (UIElement child in InternalChildren)
            {
                if (child == null) { i++; continue; }
                child.Arrange(rects[i]);
                i++;
            }
            return new Size(finalSize.Width, Math.Max(finalSize.Height, height));
        }

        /// <summary>Places every child for a lane <paramref name="laneWidth"/> wide. Children
        /// collapsed take no place. While measuring, each child is measured as it is placed.</summary>
        private Rect[] Lay(double laneWidth, bool measure, out double height, out double widest, out int rows)
        {
            int count = InternalChildren.Count;
            var rects = new Rect[count];
            bool unbounded = double.IsInfinity(laneWidth) || double.IsNaN(laneWidth);
            double x = 0, rowTop = 0, rowHeight = 0;
            widest = 0;
            rows = 0;
            int rowStart = 0;
            var placed = new (int Index, double X, double W)[count];
            int placedCount = 0;

            void EndRow(int upTo)
            {
                // Each child of the row gets the row's height, so VerticalAlignment centres it.
                for (int k = rowStart; k < upTo; k++)
                {
                    var p = placed[k];
                    rects[p.Index] = new Rect(p.X, rowTop, p.W, rowHeight);
                }
                rowTop += rowHeight + RowGap;
                rowHeight = 0;
                x = 0;
                rowStart = upTo;
            }

            int last = -1;
            for (int i = count - 1; i >= 0; i--)
                if (InternalChildren[i] is { Visibility: not Visibility.Collapsed }) { last = i; break; }

            for (int i = 0; i < count; i++)
            {
                var child = InternalChildren[i];
                if (child == null || child.Visibility == Visibility.Collapsed) { rects[i] = Rect.Empty; continue; }

                double w, h;
                if (i == last)
                {
                    double left = unbounded ? double.PositiveInfinity : laneWidth - x;
                    if (!unbounded && x > 0 && left < LastChildMinWidth)
                    {
                        EndRow(placedCount);
                        rows++;
                        left = laneWidth;
                    }
                    if (measure) child.Measure(new Size(Math.Max(0, left), double.PositiveInfinity));
                    w = unbounded ? child.DesiredSize.Width : Math.Max(0, left);
                    h = child.DesiredSize.Height;
                }
                else
                {
                    if (measure) child.Measure(new Size(unbounded ? double.PositiveInfinity : laneWidth, double.PositiveInfinity));
                    w = child.DesiredSize.Width;
                    h = child.DesiredSize.Height;
                    if (!unbounded && x > 0 && x + w > laneWidth)
                    {
                        EndRow(placedCount);
                        rows++;
                    }
                }

                if (placedCount == rowStart && rows == 0) rows = 1;
                placed[placedCount++] = (i, x, w);
                x += w;
                widest = Math.Max(widest, x);
                rowHeight = Math.Max(rowHeight, h);
            }

            if (placedCount > rowStart) EndRow(placedCount);
            if (placedCount == 0) rows = 0;
            height = Math.Max(0, rowTop - RowGap);
            if (placedCount == 0) height = 0;
            return rects;
        }
    }
}

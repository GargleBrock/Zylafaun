using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Zylafaun.Converters
{
    /// <summary>
    /// Turns a rendered width into a left margin, so an element can begin where
    /// a NEIGHBOUR's drawing ends rather than where the layout would put it.
    /// The gap to leave between the two is the converter parameter, in pixels.
    ///
    /// Written for the Motivic Row Studio tab (his order 2026-08-09, D122): the
    /// spans display begins 8px past the right edge of the row display's black
    /// rectangle and runs on to the window's right edge. That edge is a
    /// RENDER-time fact — the row control ends its rectangle where its last
    /// note ends, and publishes the position as BackdropWidth — so no column
    /// width or alignment can express it; only a margin read off the rendered
    /// width can.
    ///
    /// Both controls sit in the SAME grid cell for this: the row control takes
    /// the full width and draws its rectangle over the part of it the row
    /// occupies, and the spans control is pushed clear of that rectangle by
    /// this margin. Reading the width does not feed back into it — the row
    /// control's own width comes from the cell, not from the spans control.
    /// </summary>
    public sealed class LeftInsetFromWidthConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            double width = value is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : 0.0;

            double gap = 0.0;
            if (parameter is double p) gap = p;
            else if (parameter is string s
                     && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                gap = parsed;

            return new Thickness(Math.Max(width + gap, 0.0), 0, 0, 0);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => Binding.DoNothing;
    }
}

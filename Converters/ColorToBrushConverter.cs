using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Zylafaun.Converters
{
    /// <summary>
    /// Converts a Color to a SolidColorBrush
    /// </summary>
    public class ColorToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Color color)
            {
                // Avoid invisible swatches when a color is present but fully transparent.
                if (color.A == 0)
                {
                    return new SolidColorBrush(Colors.Gray);
                }

                return new SolidColorBrush(color);
            }
            return new SolidColorBrush(Colors.Gray);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is SolidColorBrush brush)
            {
                return brush.Color;
            }
            return Colors.Gray;
        }
    }
}

using System;
using System.Globalization;
using System.Windows.Data;
using Zylafaun.Models.Theory;

namespace Zylafaun.Converters
{
    /// <summary>
    /// Converts a ClefType to its Unicode musical symbol character
    /// </summary>
    public class ClefToUnicodeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ClefType clefType)
            {
                return clefType switch
                {
                    ClefType.TrebleG => "\U0001D11E",                    // ??
                    ClefType.TrebleG_OctaveUp => "\U0001D11E\u00B8",     // ???
                    ClefType.TrebleG_DoubleOctaveUp => "\U0001D11E\u00B9\u2075", // ??¹?
                    ClefType.TrebleG_OctaveDown => "\U0001D11E\u2088",   // ???
                    ClefType.TrebleG_DoubleOctaveDown => "\U0001D11E\u2081\u2085", // ????
                    ClefType.AltoC => "\U0001D121",                      // ??
                    ClefType.TenorC => "\U0001D121",                     // ??
                    ClefType.SopranoC => "\U0001D121",                   // ??
                    ClefType.BaritoneF => "\U0001D122",                  // ??
                    ClefType.BassF => "\U0001D122",                      // ??
                    ClefType.BassF_OctaveUp => "\U0001D122⁸",       // bass clef, superscript 8
                    ClefType.BassF_OctaveDown => "\U0001D122₈",     // bass clef, subscript 8
                    ClefType.Percussion => "\U0001D125",                 // ??
                    ClefType.PercussionWithDrumMap => "\U0001D125",      // ??
                    _ => "?"
                };
            }
            return "?";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}

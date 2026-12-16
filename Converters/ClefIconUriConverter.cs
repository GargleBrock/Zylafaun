using System;
using System.Globalization;
using System.Windows.Data;
using Zylafaun.Models.Theory;

namespace Zylafaun.Converters
{
    public class ClefIconUriConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            ClefType? type = value switch
            {
                ClefOption opt => opt.Type,
                ClefType t => t,
                _ => null
            };
            if (type == null) return null;
            var id = type.Value switch
            {
                ClefType.TrebleG => "treble-g",
                ClefType.TrebleG_OctaveUp => "treble-g-8va",
                ClefType.TrebleG_DoubleOctaveUp => "treble-g-15ma",
                ClefType.TrebleG_OctaveDown => "treble-g-8vb",
                ClefType.TrebleG_DoubleOctaveDown => "treble-g-15mb",
                ClefType.AltoC => "alto-c",
                ClefType.TenorC => "tenor-c",
                ClefType.SopranoC => "soprano-c",
                ClefType.BaritoneF => "baritone-f",
                ClefType.BassF or ClefType.BassF_OctaveUp or ClefType.BassF_OctaveDown => "bass-f",
                ClefType.Percussion => "percussion",
                ClefType.PercussionWithDrumMap => "percussion-map",
                _ => type.Value.ToString().ToLowerInvariant()
            };
            // Default to sprite path; SvgViewbox resolves pack URIs with fragments.
            return $"pack://application:,,,/Assets/Icons/clefs.svg#{id}";
        }

        public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}

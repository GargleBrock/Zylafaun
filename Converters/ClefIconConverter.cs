using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Icons;

namespace Zylafaun.Converters
{
    public class ClefIconConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // Expect either ClefOption or ClefType
            ClefType? type = value switch
            {
                ClefOption opt => opt.Type,
                ClefType t => t,
                _ => null
            };
            if (type == null) return null;
            var id = GetId(type.Value);
            // prefer individual file to avoid sprite fragment issues
            var candidates = new[]
            {
                $"pack://application:,,,/Assets/Icons/{id}.svg",
            };
            foreach (var uri in candidates)
            {
                var img = IconLoader.Load(uri);
                if (img != null) return img; // DrawingImage
            }
            return null;
        }

        public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static string GetId(ClefType type) => type switch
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
            _ => type.ToString().ToLowerInvariant()
        };
    }
}

using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Maps each BasicCurveShape enum value to the small stroke glyph drawn on
    /// sketch palette buttons and in shape pickers, and to its display name.
    /// Every geometry lives in a 14 × 8 box and is stroked, not filled.
    /// </summary>
    public static class BasicCurveShapeGlyphs
    {
        /// <summary>
        /// The stroke width every glyph is drawn with. A geometry whose extreme sits
        /// at y = 0 or y = 8 puts half this width outside the 14 × 8 box, where the
        /// picker's item bounds clip it away, so a vertical extreme must stay at
        /// least half of this inside the edge. (Horizontal ends need no inset — the
        /// line caps are flat.)
        /// </summary>
        private const double StrokeWidth = 1.3;

        public static Geometry GeometryFor(BasicCurveShape shape)
        {
            var geometry = Geometry.Parse(PathFor(shape));
            geometry.Freeze();
            return geometry;
        }

        private static string PathFor(BasicCurveShape shape) => shape switch
        {
            // A period: this attribute has no time shape (D456; the mark the retired
            // "not relevant" shape used).
            BasicCurveShape.None => "M 6.4,4 A 0.6,0.6 0 1 1 7.6,4 A 0.6,0.6 0 1 1 6.4,4",
            BasicCurveShape.Constant => "M 0,4 L 14,4",
            // A drawn curve: a rise easing in and out. The extremes sit at 0.75 / 7.25
            // rather than 0 / 8 so the whole stroke stays inside the box.
            BasicCurveShape.Curve => "M 0,7.25 C 5,7.25 9,0.75 14,0.75",
            _ => "M 0,4 L 14,4",
        };

        /// <summary>The shape's name as the picker shows it.</summary>
        public static string DisplayNameFor(BasicCurveShape shape) => shape.ToString();

        /// <summary>A ready-made Path element for one glyph.</summary>
        public static System.Windows.Shapes.Path BuildGlyphPath(BasicCurveShape shape, Brush stroke)
            => new()
            {
                Data = GeometryFor(shape),
                Stroke = stroke,
                StrokeThickness = StrokeWidth,
                Width = 14,
                Height = 8,
                Stretch = Stretch.None,
            };
    }

    /// <summary>
    /// Binding converter: BasicCurveShape (possibly nullable) → its glyph
    /// geometry, for Path.Data bindings in palette-button templates.
    /// </summary>
    public sealed class BasicCurveShapeToGeometryConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is BasicCurveShape shape ? BasicCurveShapeGlyphs.GeometryFor(shape) : null;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}

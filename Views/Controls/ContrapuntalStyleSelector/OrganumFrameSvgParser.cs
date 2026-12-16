using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;

namespace Zylafaun.Views.Controls.ContrapuntalStyleSelector;

/// <summary>
/// Renders the OrganumSelectorFrames SVG files (CorelDRAW exports) to WPF drawings.
/// These frames are simple stroked line art — a border rect plus wavy voice paths —
/// whose path data and CSS stroke classes map directly onto WPF geometry, so a
/// dedicated parser is exact and dependency-free. (The general SharpVectors loader
/// rejects these files: they carry a DOCTYPE, which the default XML reader refuses.)
/// </summary>
public static partial class OrganumFrameSvgParser
{
    private sealed record StrokeStyle(Color Color, double Thickness, double[]? DashArray);

    /// <summary>
    /// Floor for stroke thickness, in SVG user units (the files use 0.26). The
    /// frame is displayed at roughly 0.47x scale in the palette chip (20px against
    /// a ~42-unit-tall viewBox) and roughly 0.97x in the timeline chip, so a floor
    /// of 0.8 rendered under 1 device pixel in both places: sub-pixel diagonal and
    /// curved strokes look stair-stepped even antialiased, because there isn't
    /// enough stroke width for partial-coverage blending to read as a smooth line.
    /// This floor is picked so the timeline (the larger, ~1:1 context) lands
    /// comfortably above 1px.
    /// </summary>
    private const double MinStrokeThickness = 1.6;

    /// <summary>How far stroke colors are pushed toward white (0 = unchanged, 1 = white).</summary>
    private const double BrightenAmount = 0.55;

    private static Color Brighten(Color c)
    {
        byte Lift(byte v) => (byte)(v + (255 - v) * BrightenAmount);
        return Color.FromRgb(Lift(c.R), Lift(c.G), Lift(c.B));
    }

    [GeneratedRegex(@"\.(\w+)\s*\{([^}]*)\}")]
    private static partial Regex CssClassRegex();

    [GeneratedRegex(@"stroke\s*:\s*([^;]+)")]
    private static partial Regex StrokeRegex();

    [GeneratedRegex(@"stroke-width\s*:\s*([\d.]+)")]
    private static partial Regex StrokeWidthRegex();

    [GeneratedRegex(@"stroke-dasharray\s*:\s*([\d.\s]+)")]
    private static partial Regex DashArrayRegex();

    /// <summary>Parses SVG markup into a frozen DrawingImage; null if unusable.</summary>
    public static DrawingImage? Parse(string svgMarkup)
    {
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null,
            };
            using var stringReader = new StringReader(svgMarkup);
            using var xmlReader = XmlReader.Create(stringReader, settings);
            var doc = XDocument.Load(xmlReader);
            XNamespace svg = "http://www.w3.org/2000/svg";
            var root = doc.Root;
            if (root == null) return null;

            var styles = ParseStyles(root.Descendants(svg + "style")
                .Select(s => s.Value)
                .DefaultIfEmpty(string.Empty)
                .Aggregate((a, b) => a + b));

            var drawings = new List<GeometryDrawing>();
            var inkBounds = Rect.Empty;

            foreach (var element in root.Descendants())
            {
                Geometry? geometry = null;
                if (element.Name == svg + "rect")
                {
                    // The only rect in these frames is the green border frame,
                    // which is presentation chrome, not texture content: skip it.
                    continue;
                }
                else if (element.Name == svg + "path")
                {
                    string? data = (string?)element.Attribute("d");
                    if (!string.IsNullOrWhiteSpace(data))
                        geometry = Geometry.Parse(data);
                }
                if (geometry == null) continue;

                var style = ResolveStroke(element, styles);
                if (style == null) continue;

                // The files' hairline strokes (0.26 units) render sub-pixel at chip
                // sizes and antialias to a murky gray: thicken to a visible floor
                // and brighten the ink substantially toward white.
                double thickness = Math.Max(style.Thickness, MinStrokeThickness);
                var pen = new Pen(new SolidColorBrush(Brighten(style.Color)), thickness)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round,
                };
                if (style.DashArray is { Length: > 0 })
                {
                    // WPF dash values are in multiples of the pen thickness; the
                    // file's values are absolute units.
                    pen.DashStyle = new DashStyle(
                        style.DashArray.Select(v => v / thickness), 0);
                }
                pen.Freeze();
                drawings.Add(new GeometryDrawing(null, pen, geometry));
                inkBounds.Union(geometry.GetRenderBounds(pen));
            }

            if (drawings.Count == 0 || inkBounds.IsEmpty) return null;

            // Trim the horizontal bounds to the ink so tiled repetitions butt
            // drawing-to-drawing with no dead margin (the files carry side
            // whitespace inherited from the old frame). Vertically keep the
            // viewBox framing so the voice bands sit at their drawn heights.
            var bounds = TryParseViewBox((string?)root.Attribute("viewBox"), out var viewBox)
                ? new Rect(inkBounds.X, viewBox.Y, inkBounds.Width, viewBox.Height)
                : inkBounds;

            var group = new DrawingGroup { ClipGeometry = new RectangleGeometry(bounds) };
            group.Children.Add(new GeometryDrawing(
                Brushes.Transparent, null, new RectangleGeometry(bounds)));
            foreach (var drawing in drawings) group.Children.Add(drawing);

            group.Freeze();
            var image = new DrawingImage(group);
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private static Dictionary<string, StrokeStyle> ParseStyles(string css)
    {
        var styles = new Dictionary<string, StrokeStyle>();
        foreach (Match m in CssClassRegex().Matches(css))
        {
            string body = m.Groups[2].Value;
            var strokeMatch = StrokeRegex().Match(body);
            if (!strokeMatch.Success) continue;
            var color = ParseColor(strokeMatch.Groups[1].Value.Trim());
            if (color == null) continue;

            double thickness = 1.0;
            var widthMatch = StrokeWidthRegex().Match(body);
            if (widthMatch.Success)
                thickness = double.Parse(widthMatch.Groups[1].Value,
                    System.Globalization.CultureInfo.InvariantCulture);

            double[]? dashes = null;
            var dashMatch = DashArrayRegex().Match(body);
            if (dashMatch.Success)
            {
                dashes = dashMatch.Groups[1].Value
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture))
                    .ToArray();
            }

            styles[m.Groups[1].Value] = new StrokeStyle(color.Value, thickness, dashes);
        }
        return styles;
    }

    private static StrokeStyle? ResolveStroke(XElement element, Dictionary<string, StrokeStyle> styles)
    {
        string? classes = (string?)element.Attribute("class");
        if (classes == null) return null;
        foreach (string name in classes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (styles.TryGetValue(name, out var style)) return style;
        }
        return null;
    }

    private static Color? ParseColor(string value)
    {
        if (value.StartsWith('#') && value.Length == 7)
        {
            return Color.FromRgb(
                Convert.ToByte(value.Substring(1, 2), 16),
                Convert.ToByte(value.Substring(3, 2), 16),
                Convert.ToByte(value.Substring(5, 2), 16));
        }
        return value.ToLowerInvariant() switch
        {
            "white" => Colors.White,
            "black" => Colors.Black,
            "none" => null,
            _ => null,
        };
    }

    private static double Length(XElement element, string attribute)
    {
        string? v = (string?)element.Attribute(attribute);
        return v == null
            ? 0
            : double.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool TryParseViewBox(string? viewBox, out Rect rect)
    {
        rect = Rect.Empty;
        if (viewBox == null) return false;
        var parts = viewBox.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4) return false;
        double[] v = parts
            .Select(p => double.Parse(p, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        rect = new Rect(v[0], v[1], v[2], v[3]);
        return true;
    }
}

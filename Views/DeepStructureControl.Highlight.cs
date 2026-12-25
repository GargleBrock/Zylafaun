using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Zylafaun.Models;

namespace Zylafaun.Views
{
    /// <summary>
    /// D509 third amendment (his order 2026-12-24: "Change the navigator background to pure black
    /// and make the highlight color bright blue"): the one colour of the highlight, on the chosen
    /// node, on every node from a chosen note's node to the root, and on the lines joining them.
    /// <para>The lamps of the scene light a face turned to the viewer by about seven tenths, which
    /// makes a blue dull and the black name on it hard to read. A highlighted shape and its label
    /// therefore give light of their own, and stand in the colour itself.</para>
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>The highlight: bright blue.</summary>
        internal static readonly Color HighlightColor = Color.FromRgb(0x33, 0x99, 0xFF);

        // What the lamps leave out of a face turned to the viewer: 1 less the ambient light's
        // 0.125, the first lamp's 0.408 and the second's 0.178 (DeepStructureControl.xaml).
        private const double LightOfItsOwn = 0.289;

        private static readonly Brush HighlightGlow = (Brush)new SolidColorBrush(Color.FromRgb(
            (byte)(HighlightColor.R * LightOfItsOwn),
            (byte)(HighlightColor.G * LightOfItsOwn),
            (byte)(HighlightColor.B * LightOfItsOwn))).GetAsFrozen();

        /// <summary>The material of a box, a line or a sphere in this colour.</summary>
        private static Material ShapeMaterial(Color color)
        {
            var lit = new DiffuseMaterial(new SolidColorBrush(color));
            if (color != HighlightColor) return lit;
            return new MaterialGroup { Children = { lit, new EmissiveMaterial(HighlightGlow) } };
        }

        private static SolidColorBrush? ShapeBrush(GeometryModel3D model)
        {
            var material = model.Material is MaterialGroup group ? group.Children[0] : model.Material;
            return (material as DiffuseMaterial)?.Brush as SolidColorBrush;
        }

        /// <summary>The colour a box, a line or a sphere was given.</summary>
        private static Color ShapeColor(GeometryModel3D model) => ShapeBrush(model)?.Color ?? Colors.Transparent;

        /// <summary>True for a shape that gives light of its own: a highlighted one.</summary>
        private static bool Glows(GeometryModel3D model) => model.Material is MaterialGroup;

        /// <summary>Gives a drawn box, line or sphere another colour.</summary>
        private static void SetShapeColor(GeometryModel3D model, Color color)
        {
            if (ShapeBrush(model) is not { } brush || brush.Color == color) return;
            if (color == HighlightColor || Glows(model))
                model.Material = model.BackMaterial = ShapeMaterial(color);
            else
                brush.Color = color;
        }

        /// <summary>The material a label's picture is shown on: lit by the lamps, or, highlighted,
        /// giving its own light alone, so that the name stays black on the full blue.</summary>
        private static Material LabelMaterial(bool glows)
        {
            Material host = glows ? new EmissiveMaterial { Brush = Brushes.White } : new DiffuseMaterial { Brush = Brushes.White };
            Viewport2DVisual3D.SetIsVisualHostMaterial(host, true);
            return glows ? new MaterialGroup { Children = { new DiffuseMaterial(Brushes.Black), host } } : host;
        }

        /// <summary>Puts a label on the material its plate's colour asks for. The label of an
        /// isolated-out node is partly transparent and is left to the lamps (D492).</summary>
        private void SetLabelGlow(DeepStructureNode node, Border container, Color plate)
        {
            if (!_labelVisualByNode.TryGetValue(node, out var label)) return;
            bool glows = plate == HighlightColor && container.Opacity == 1.0;
            if (glows != label.Material is MaterialGroup) label.Material = LabelMaterial(glows);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Zylafaun.Models;

namespace Zylafaun.Views
{
    /// <summary>
    /// D509 second amendment (his order 2026-12-23, after "The scrolling has gotten jerky"): the
    /// highlight that follows the notes changes the colours of the drawn tree and draws nothing
    /// again. The tree was erased and every box, line and label drawn again for each note the
    /// highlight moved to; the piano roll scrolls on the same thread and stood still meanwhile.
    /// <para>What a colour is, and whether a node shows its label, is asked of the same methods the
    /// full drawing asks (<see cref="DrawnBoxColor"/>, <see cref="DrawnRodColor"/>,
    /// <see cref="ShowsLabel"/>), and each shape is compared with what it shows now, so the tree
    /// looks as a full drawing would leave it. Where the shapes themselves would be others, the
    /// tree is drawn again as before.</para>
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>A box, a note's sphere or a line, as the last full drawing made it.</summary>
        private sealed class DrawnShape
        {
            public required GeometryModel3D Model;
            /// <summary>Its place in the order of drawing, kept in the solid and the translucent layer alike.</summary>
            public required int Order;
            public required bool Translucent;
            /// <summary>The node, or for a line the node it leaves.</summary>
            public required DeepStructureNode Node;
            /// <summary>For a line, the node it reaches; null for a node's own shape.</summary>
            public DeepStructureNode? Child;

            // The node as it was when drawn: a tree changed since is drawn again.
            public ulong Offset, Length;
            public int ChildCount;
            public string? Name;

            // A node's own shape only. Width and Projected (pixels) are those without the widening
            // a narrow node gets while selected.
            public Point3D Center;
            public double Width, Projected, WorldPerPixel, BoxHeight;
            public bool IsSphere, Widened, KeptOnlyBySelection, MayHaveLabel;
            public string LabelText = "";
            public double? LabelFontSize;

            public bool NodeIsAsDrawn => Node.Offset == Offset && Node.Length == Length && Node.Children.Count == ChildCount
                && string.Equals(Node.Name, Name, StringComparison.Ordinal);
        }

        private readonly List<DrawnShape> _drawnShapes = new();
        private readonly Dictionary<DeepStructureNode, DrawnShape> _drawnNodes = new();
        private readonly Dictionary<GeometryModel3D, DrawnShape> _drawnShapeOf = new();
        private DeepStructureNode? _drawnRoot;

        /// <summary>How many times the whole tree has been drawn, for the tests.</summary>
        internal int FullDrawings { get; private set; }

        /// <summary>How far the size of a pixel at the chosen node may differ from that of the last
        /// full drawing before the tree is drawn again (its labels are pictures made for one size).</summary>
        private const double SameDistanceTolerance = 0.05;

        private void ForgetDrawnShapes()
        {
            _drawnShapes.Clear();
            _drawnNodes.Clear();
            _drawnShapeOf.Clear();
            _drawnRoot = null;
            if (_rootNode is null) ForgetPhrasePictures();
        }

        /// <summary>Notes a shape the full drawing has made and puts it in its layer's list.</summary>
        private DrawnShape AddDrawnShape(GeometryModel3D model, Color color, DeepStructureNode node, DeepStructureNode? child)
        {
            var shape = new DrawnShape
            {
                Model = model, Order = _drawnShapes.Count, Translucent = color.A < 255, Node = node, Child = child,
                Offset = node.Offset, Length = node.Length, ChildCount = node.Children.Count, Name = node.Name
            };
            _drawnShapes.Add(shape);
            _drawnShapeOf[model] = shape;
            if (child is null) _drawnNodes[node] = shape;
            (shape.Translucent ? _currentTransparentModels! : _currentOpaqueModels!).Add(model);
            return shape;
        }

        private bool IsSelectedNode(DeepStructureNode node) => _selectedNode == node || _selectedNodes.Contains(node);

        /// <summary>The colour of a node's box or sphere while nothing points at it.</summary>
        private Color DrawnBoxColor(DeepStructureNode node, bool isSelected)
        {
            // Outside an Alt+click isolated branch (D492): partly transparent, so it goes into the
            // translucent layer, and kept from the hit tests.
            if (IsFadedByIsolation(node)) return IsolationFadedBoxColor(isSelected);

            // A HOLE / artifact (a deleted slot) is a translucent "ghost" box, so the slot reads as
            // a visible gap rather than a normal solid node. Selection keeps the highlight's tint;
            // otherwise a dim warm grey.
            if (node.IsHole)
            {
                const byte holeAlpha = 64;
                return isSelected
                    ? Color.FromArgb(holeAlpha, HighlightColor.R, HighlightColor.G, HighlightColor.B)
                    : Color.FromArgb(holeAlpha, 130, 120, 110);
            }
            return RestingBoxColor(node, isSelected);
        }

        /// <summary>The colour of the line from <paramref name="parent"/> to <paramref name="child"/>.</summary>
        private Color DrawnRodColor(DeepStructureNode parent, DeepStructureNode child)
        {
            bool lateral = child.BranchIndex != parent.BranchIndex;
            Color resting = lateral ? Colors.Orange : Color.FromRgb(160, 160, 160);

            // The line leaving an isolated-out node fades with it (D492); inside the isolated
            // branch every parent is shown, so its lines are drawn as they are.
            if (IsFadedByIsolation(parent)) return WithIsolationFade(resting);
            // D509 first amendment: a line of the path from a chosen note's node to the root.
            if (IsLitPathLine(parent, child)) return HighlightColor;
            if (_selectedNode is { } selected && parent.BranchIndex != selected.BranchIndex)
            {
                // Beside the selected branch, as faded as its boxes (the Transp slider, at most
                // nine tenths): orange as it is, grey a little lighter.
                byte alpha = (byte)(255 * (1.0 - _transparencyLevel * 0.9));
                return lateral ? Color.FromArgb(alpha, 255, 165, 0) : Color.FromArgb(alpha, 200, 200, 200);
            }
            return resting;
        }

        /// <summary>
        /// Labels stand on the selected branch, or on every branch when the Transp slider is at
        /// zero. Never on a HOLE: it is an empty placeholder, not a named node, and the slot could
        /// hold any of several components; the deleted node's old name would be misleading (and is
        /// what made deleted nodes look like they "reappeared" when drawn again).
        /// </summary>
        private bool ShowsLabel(DeepStructureNode node) =>
            (!FadesBesideSelectedBranch(node) || _transparencyLevel == 0.0) && !node.IsHole;

        /// <summary>Shows the selection just made: by colours alone where that is enough, else by
        /// drawing the tree again.</summary>
        private void LightSelection()
        {
            if (!TryLightByColorsAlone()) RenderScene(recalculateScale: false);
        }

        /// <summary>False, with nothing changed, when the tree must be drawn again.</summary>
        private bool TryLightByColorsAlone()
        {
            if (_rootNode is null || !ReferenceEquals(_drawnRoot, _rootNode) || _isExpandingTree) return false;
            // A node too narrow to have been drawn has no shape to colour.
            if (_selectedNode is null || !_drawnNodes.TryGetValue(_selectedNode, out var chosen)) return false;
            double worldPerPixel = UnitsPerPixelAt(chosen.Center).ux;
            if (Math.Abs(worldPerPixel - chosen.WorldPerPixel) > SameDistanceTolerance * chosen.WorldPerPixel) return false;

            var narrowed = new List<DrawnShape>();   // or widened: a narrow node is widened while selected
            foreach (var shape in _drawnShapes)
            {
                if (!shape.NodeIsAsDrawn) return false;
                if (shape.Child is not null) continue;
                bool isSelected = IsSelectedNode(shape.Node);
                if (shape.KeptOnlyBySelection && !isSelected) return false;
                if (WidenedWhile(isSelected, shape) == shape.Widened) continue;
                // The lines from a node to its children are drawn after its width.
                if (shape.ChildCount > 0) return false;
                narrowed.Add(shape);
            }

            foreach (var shape in narrowed) ChangeWidth(shape);
            foreach (var shape in _drawnShapes)
            {
                Color color = shape.Child is { } child
                    ? DrawnRodColor(shape.Node, child)
                    : DrawnBoxColor(shape.Node, IsSelectedNode(shape.Node));
                SetShapeColor(shape.Model, color);
                if (color.A < 255 != shape.Translucent) MoveToOtherLayer(shape);

                if (!shape.MayHaveLabel) continue;
                bool shows = ShowsLabel(shape.Node);
                if (shows == _labelContainerByNode.ContainsKey(shape.Node)) continue;
                if (shows) AddLabelOf(shape); else RemoveLabelOf(shape.Node);
            }
            UpdateLabelSelectionHighlighting();
            return true;
        }

        private static bool WidenedWhile(bool isSelected, DrawnShape shape) =>
            isSelected && shape.Projected > 0 && shape.Projected < MinSelectedNodePixels;

        /// <summary>The width a node is drawn with, widened to <see cref="MinSelectedNodePixels"/>
        /// while it is selected and narrower than that.</summary>
        private static double DrawnWidth(DrawnShape shape) =>
            shape.Widened ? shape.Width * MinSelectedNodePixels / shape.Projected : shape.Width;

        /// <summary>Widens a narrow node that has become selected, or gives it its own width again.</summary>
        private void ChangeWidth(DrawnShape shape)
        {
            shape.Widened = !shape.Widened;
            _nodeWidth[shape.Node] = DrawnWidth(shape);
            if (shape.IsSphere) return;   // every sphere keeps the one size (D515 third amendment)

            var layer = LayerOf(shape);
            int at = layer.IndexOf(shape.Model);
            _nodeByModel.Remove(shape.Model);
            _drawnShapeOf.Remove(shape.Model);
            shape.Model = CreateBox(shape.Center.X, shape.Center.Y, shape.Center.Z, DrawnWidth(shape), shape.BoxHeight, BoxDepth, Colors.Transparent);
            _nodeByModel[shape.Model] = shape.Node;
            _drawnShapeOf[shape.Model] = shape;
            layer[at] = shape.Model;
            RemoveLabelOf(shape.Node);       // made again at the new width
            _trackBoundsValid = false;
        }

        private Model3DCollection LayerOf(DrawnShape shape) => (shape.Translucent ? _translucentModel : sceneModel).Children;

        /// <summary>Moves a shape between the solid and the translucent layer, to its place in the
        /// order of drawing.</summary>
        private void MoveToOtherLayer(DrawnShape shape)
        {
            LayerOf(shape).Remove(shape.Model);
            shape.Translucent = !shape.Translucent;
            var layer = LayerOf(shape);
            int low = 0, high = layer.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (layer[middle] is GeometryModel3D other && _drawnShapeOf.TryGetValue(other, out var there) && there.Order > shape.Order)
                    high = middle;
                else
                    low = middle + 1;
            }
            layer.Insert(low, shape.Model);
        }

        private void AddLabelOf(DrawnShape shape)
        {
            // Slightly before the box's face, so that the two do not fight for the same place.
            double frontFaceZ = shape.Center.Z + BoxDepth / 2 + 0.01;
            if (TryAddLabelWithPhrase(shape, frontFaceZ)) return;
            AddTextLabelAtLeftEnd(shape.Center.X, shape.Center.Y, frontFaceZ, shape.LabelText, DrawnWidth(shape), shape.Node, shape.BoxHeight, shape.LabelFontSize);
        }

        private void RemoveLabelOf(DeepStructureNode node)
        {
            if (!_labelContainerByNode.Remove(node) || !_labelVisualByNode.Remove(node, out var visual)) return;
            _labelToNodeMap.Remove(visual);
            _labelVisuals.Remove(visual);
            viewport.Children.Remove(visual);
        }

        /// <summary>Puts a label's plate before the translucent layer, where the full drawing has the
        /// labels of the shown nodes; that of an isolated-out node goes last (D492).</summary>
        private void PlaceLabelVisual(Viewport2DVisual3D label, DeepStructureNode node)
        {
            int layer = _translucentLayer is null || IsFadedByIsolation(node) ? -1 : viewport.Children.IndexOf(_translucentLayer);
            if (layer >= 0) viewport.Children.Insert(layer, label);
            else viewport.Children.Add(label);
        }

        /// <summary>Everything drawn, in the order it is drawn, for the test that holds the tree lit by
        /// colours alone against the tree drawn again.</summary>
        internal IEnumerable<string> DescribeDrawing()
        {
            foreach (var (name, layer) in new[] { ("solid", sceneModel.Children), ("translucent", _translucentModel.Children) })
                foreach (var model in layer.OfType<GeometryModel3D>())
                {
                    string what = _nodeByModel.TryGetValue(model, out var node) ? $"{node.Name} [{node.HierarchicalPath}] width {_nodeWidth[node]:G9}" : "line";
                    var b = model.Bounds;
                    yield return $"{name}: {what} {ShapeColor(model)}{(Glows(model) ? " glowing" : "")} at {b.X:G9} {b.Y:G9} {b.Z:G9}, {b.SizeX:G9} by {b.SizeY:G9} by {b.SizeZ:G9}";
                }
            bool beforeTranslucent = true;
            var labels = new List<string>();
            foreach (var visual in viewport.Children)
            {
                if (ReferenceEquals(visual, _translucentLayer)) beforeTranslucent = false;
                if (visual is not Viewport2DVisual3D label || !_labelToNodeMap.TryGetValue(label, out var node)) continue;
                var plate = (Border)label.Visual;
                labels.Add($"label: {node.Name} [{node.HierarchicalPath}] {(plate.Background as SolidColorBrush)?.Color}{(label.Material is MaterialGroup ? " glowing" : "")} opacity {plate.Opacity}, "
                    + $"{plate.Width:G9} by {plate.Height:G9}{(PhraseIn(plate) is { } phrase ? $" with a phrase {phrase.PixelWidth} by {phrase.PixelHeight}" : "")}, plate {label.Geometry.Bounds}, {(beforeTranslucent ? "before" : "after")} the translucent layer");
            }
            foreach (string label in labels.OrderBy(l => l, StringComparer.Ordinal)) yield return label;
        }
    }
}

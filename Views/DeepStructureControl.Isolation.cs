using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Zylafaun.Models;

namespace Zylafaun.Views
{
    /// <summary>
    /// D492: Alt+click isolation. Alt+click on a node keeps that node and every node
    /// above it in its branch (its children, theirs, on to the surface) drawn as they
    /// are, and makes the rest of the tree partly transparent. The transparent nodes
    /// take no clicks: a click on one passes through it to whatever stands behind it,
    /// and the pointer does not light them, the wheel does not aim at them, and the
    /// arrow keys do not step onto them.
    ///
    /// Alt+click on the isolated node again, or on empty space or a transparent node,
    /// brings the whole tree back. Opening another tree in the Navigator ends it too.
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>Opacity of a node outside the isolated branch: its box, its connector and its label.</summary>
        internal const double IsolationFadeOpacity = 0.25;

        private DeepStructureNode? _isolatedNode;

        // Set by an Alt+click; the Alt key's release then is kept from Windows (HandleKeyUp).
        private bool _altClickedDuringAltHold;

        // The isolated node's Id, to find it again when the tree is rebuilt with new
        // node objects (the same recovery the selection uses).
        private string? _isolatedNodeId;

        // The isolated node and everything above it, worked out at each render; null
        // while nothing is isolated.
        private HashSet<DeepStructureNode>? _isolatedBranch;

        // Translucent geometry — isolated-out nodes, the branches the Transp slider
        // fades, holes — draws in a layer of its own placed after the labels, so a
        // translucent box standing in front of a solid node's label does not hide it.
        // The labels of isolated-out nodes are moved after that layer.
        private readonly Model3DGroup _translucentModel = new();
        private ModelVisual3D? _translucentLayer;

        /// <summary>The node whose branch is isolated, or null when the whole tree is shown.</summary>
        public DeepStructureNode? IsolatedNode => _isolatedNode;

        /// <summary>
        /// Isolates <paramref name="node"/> and its branch, making the rest of the tree
        /// partly transparent and unclickable; null shows the whole tree again.
        /// </summary>
        public void IsolateNode(DeepStructureNode? node)
        {
            if (ReferenceEquals(node, _isolatedNode)) return;
            _isolatedNode = node;
            _isolatedNodeId = node?.Id;
            if (_rootNode != null) RenderScene(recalculateScale: false);
        }

        /// <summary>
        /// The Alt+click: on a node, isolates it, or shows the whole tree again when it
        /// is the node already isolated; on empty space or a transparent node (which
        /// <paramref name="hitNode"/> is then null for), shows the whole tree again.
        /// </summary>
        /// <summary>
        /// Shows the whole tree — every voice at full strength with its labels — for Escape
        /// and the face-on view (D492 second and third amendments). Ending the isolation
        /// alone is not enough: a selected node puts its own voice in focus and fades the
        /// others (the Transp slider), so the selection is cleared as well, as Show All
        /// Branches clears it.
        /// </summary>
        internal void ShowWholeTree()
        {
            _isolatedNode = null;
            _isolatedNodeId = null;
            ForgetClickedNodes();   // D515 fifth amendment
            if (_selectedNode != null || _selectedNodes.Count > 0 || _selectedNodeId != null)
            {
                _selectedNode = null;
                _selectedNodes.Clear();
                _selectedNodeId = null;     // or the next redraw restores it by its Id
                UpdateSelectedNodeDisplay();
                _composition?.ClearSheafSelection();
            }
            if (_rootNode != null) RenderScene(recalculateScale: false);
        }

        internal void ApplyIsolationClick(DeepStructureNode? hitNode)
        {
            IsolateNode(hitNode != null && !ReferenceEquals(hitNode, _isolatedNode) ? hitNode : null);
        }

        private bool IsFadedByIsolation(DeepStructureNode node) =>
            _isolatedBranch != null && !_isolatedBranch.Contains(node);

        /// <summary>
        /// Finds the isolated node in the tree now shown — by reference, or by Id after
        /// a rebuild — and collects its branch. Isolation ends when it is gone.
        /// </summary>
        private void RefreshIsolatedBranch()
        {
            _isolatedBranch = null;
            if (_rootNode == null || (_isolatedNode == null && _isolatedNodeId == null)) return;

            DeepStructureNode? live = null;
            if (_isolatedNode != null && IsInShownTree(_isolatedNode))
                live = _isolatedNode;
            else if (_isolatedNodeId != null)
                live = _rootNode.SelfAndDescendants().FirstOrDefault(n => n.Id == _isolatedNodeId);

            _isolatedNode = live;
            _isolatedNodeId = live?.Id;
            if (live != null)
                _isolatedBranch = live.SelfAndDescendants().ToHashSet();
        }

        private bool IsInShownTree(DeepStructureNode node)
        {
            for (var cur = node; cur != null; cur = cur.Parent)
                if (ReferenceEquals(cur, _rootNode)) return true;
            return false;
        }

        /// <summary>
        /// A box outside the isolated branch: light grey, or the highlight colour while selected,
        /// at <see cref="IsolationFadeOpacity"/>.
        /// </summary>
        private static Color IsolationFadedBoxColor(bool isSelected) =>
            WithIsolationFade(isSelected ? HighlightColor : Color.FromRgb(180, 180, 180));

        private static Color WithIsolationFade(Color color) =>
            Color.FromArgb((byte)Math.Round(255 * IsolationFadeOpacity), color.R, color.G, color.B);

        private void ClearTranslucentLayer() => _translucentModel.Children.Clear();

        /// <summary>
        /// Puts the render's translucent models in their layer and orders the viewport:
        /// solid geometry, the labels of the shown nodes, the translucent layer, and last
        /// the labels of isolated-out nodes.
        /// </summary>
        private void PlaceTranslucentGeometry(IEnumerable<GeometryModel3D> translucentModels)
        {
            _translucentModel.Transform = _sceneTransform;
            foreach (var model in translucentModels)
                _translucentModel.Children.Add(model);

            _translucentLayer ??= new ModelVisual3D { Content = _translucentModel };
            viewport.Children.Remove(_translucentLayer);
            viewport.Children.Add(_translucentLayer);

            if (_isolatedBranch == null) return;
            foreach (var (visual, node) in _labelToNodeMap)
            {
                if (!IsFadedByIsolation(node)) continue;
                viewport.Children.Remove(visual);
                viewport.Children.Add(visual);
            }
        }

        /// <summary>Bounds of all scene geometry, solid and translucent.</summary>
        private Rect3D SceneGeometryBounds()
        {
            var bounds = GetBounds(sceneModel);
            bounds.Union(GetBounds(_translucentModel));
            return bounds;
        }

        /// <summary>
        /// The node whose label is under the pointer, skipping the labels of
        /// isolated-out nodes so a click passes through them.
        /// </summary>
        private DeepStructureNode? HitTestLabelNode(Point pos) => LabelAt(pos)?.Node;

        /// <summary>The label under the pointer, as <see cref="HitTestLabelNode"/>, and how far
        /// along its plate the pointer stands: 0 at the left end, 1 at the right.</summary>
        private (DeepStructureNode Node, double Along)? LabelAt(Point pos)
        {
            (DeepStructureNode Node, double Along)? result = null;
            VisualTreeHelper.HitTest(viewport, null, r =>
            {
                if (r is RayMeshGeometry3DHitTestResult { VisualHit: Viewport2DVisual3D label } ray
                    && _labelToNodeMap.TryGetValue(label, out var node) && !IsFadedByIsolation(node))
                {
                    var (corners, plate) = (ray.MeshHit.Positions, ray.MeshHit.Bounds);
                    double x = corners[ray.VertexIndex1].X * ray.VertexWeight1
                        + corners[ray.VertexIndex2].X * ray.VertexWeight2 + corners[ray.VertexIndex3].X * ray.VertexWeight3;
                    result = (node, plate.SizeX > 0 ? (x - plate.X) / plate.SizeX : 0);
                    return HitTestResultBehavior.Stop;
                }
                return HitTestResultBehavior.Continue;
            }, new PointHitTestParameters(pos));
            return result;
        }

        /// <summary>The node under the pointer by its box, else by its label; never an isolated-out node.</summary>
        internal DeepStructureNode? HitTestNodeOrLabel(Point pos) => HitTestNode(pos) ?? HitTestLabelNode(pos);

        /// <summary>
        /// Every drawn box with its node, its colour, and whether it is in the
        /// translucent layer — what the isolation tests read.
        /// </summary>
        internal IEnumerable<(DeepStructureNode Node, Color Color, bool InTranslucentLayer, double? LabelOpacity, bool IsSphere, Rect3D Bounds)> RenderedBoxes() =>
            _nodeByModel.Select(kv => (
                kv.Value,
                ShapeColor(kv.Key),
                _translucentModel.Children.Contains(kv.Key),
                _labelContainerByNode.TryGetValue(kv.Value, out var label) ? label.Opacity : (double?)null,
                // A box's mesh has 24 points; the note sphere's (D493) has 187.
                kv.Key.Geometry is MeshGeometry3D { Positions.Count: > 24 },
                kv.Key.Bounds));

        /// <summary>The bounds of every drawn rod (every model that is no node), solid and translucent.</summary>
        internal IEnumerable<Rect3D> RenderedRodBounds() =>
            sceneModel.Children.Concat(_translucentModel.Children)
                .OfType<GeometryModel3D>()
                .Where(m => !_nodeByModel.ContainsKey(m))
                .Select(m => m.Bounds);

        /// <summary>
        /// The arrow keys' step left or right along a level, passing over isolated-out
        /// nodes; null when every other node on the level is isolated out.
        /// </summary>
        private DeepStructureNode? StepAlongLevelPastIsolatedOut(DeepStructureNode from, bool forward)
        {
            var nodes = GetAllNodesAtDepth(from.DepthFromRoot);
            int start = nodes.IndexOf(from);
            if (start < 0) return null;
            for (int k = 1; k < nodes.Count; k++)
            {
                var candidate = nodes[((forward ? start + k : start - k) % nodes.Count + nodes.Count) % nodes.Count];
                if (!IsFadedByIsolation(candidate)) return candidate;
            }
            return null;
        }
    }
}

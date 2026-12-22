using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Zylafaun.Models;

namespace Zylafaun.Views
{
    /// <summary>
    /// D509 first amendment (his order 2026-12-22: a note clicked in the piano roll or the
    /// Notation "highlights the little terminal note node ... It should go ahead and highlight
    /// its path back to the root"): the node a chosen note lights stands yellow as before, and
    /// every node from it to the root, with the lines joining them, takes the path's colour.
    /// The path stays lit while that node stays selected; a click in the Navigator ends it.
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>The boxes, label plates and lines from a chosen note's node to the root.</summary>
        internal static readonly Color PathToRootColor = Color.FromRgb(0xFF, 0xB0, 0x00);

        // The node a chosen note lit; its path is shown while it is the selected node.
        private DeepStructureNode? _pathLitFrom;

        // The nodes below it toward the root, the root included, and what they were worked out for.
        private readonly HashSet<DeepStructureNode> _pathToRoot = new();
        private DeepStructureNode? _pathComputedFor, _pathComputedIn;

        /// <summary>The node whose path to the root is lit now, or null.</summary>
        internal DeepStructureNode? PathLitFrom =>
            _pathLitFrom is { } from && ReferenceEquals(from, _selectedNode) ? from : null;

        /// <summary>The nodes lit as the path to the root, for the tests.</summary>
        internal IReadOnlyCollection<DeepStructureNode> PathToRootNodes { get { RefreshPathToRoot(); return _pathToRoot; } }

        /// <summary>The colour of every drawn rod (every model that is no node), solid and translucent, for the tests.</summary>
        internal IEnumerable<Color> RenderedRodColors() =>
            sceneModel.Children.Concat(_translucentModel.Children)
                .OfType<GeometryModel3D>()
                .Where(m => !_nodeByModel.ContainsKey(m))
                .Select(m => m.Material is DiffuseMaterial { Brush: SolidColorBrush brush } ? brush.Color : Colors.Transparent);

        /// <summary>True for a node between the chosen note's node and the root, the root included.</summary>
        private bool IsOnLitPath(DeepStructureNode node)
        {
            RefreshPathToRoot();
            return _pathToRoot.Contains(node);
        }

        /// <summary>True for the line from <paramref name="parent"/> to <paramref name="child"/>
        /// when both stand on the lit path.</summary>
        private bool IsLitPathLine(DeepStructureNode parent, DeepStructureNode child) =>
            IsOnLitPath(parent) && (IsOnLitPath(child) || ReferenceEquals(child, PathLitFrom));

        /// <summary>Works out the lit path again when the chosen node or the tree has changed
        /// since; true when other nodes are lit than before.</summary>
        private bool RefreshPathToRoot()
        {
            var from = PathLitFrom;
            if (ReferenceEquals(_pathComputedFor, from) && ReferenceEquals(_pathComputedIn, _rootNode))
                return false;
            _pathComputedFor = from;
            _pathComputedIn = _rootNode;
            var lit = new HashSet<DeepStructureNode>();
            for (var node = from?.Parent; node != null; node = node.Parent)
            {
                lit.Add(node);
                if (ReferenceEquals(node, _rootNode)) break;   // the root drawn is the path's end
            }
            bool changed = !lit.SetEquals(_pathToRoot);
            _pathToRoot.Clear();
            _pathToRoot.UnionWith(lit);
            return changed;
        }
    }
}

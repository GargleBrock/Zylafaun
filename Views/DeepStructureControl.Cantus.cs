using System;
using System.Collections.Generic;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Composing;

namespace Zylafaun.Views
{
    /// <summary>
    /// D597 (2026-12-20): the Cantus as the trunk of a generated piece's tree. It stands
    /// directly on the root with its sections on it, in a colour of its own, and the phrase
    /// each voice made from a section stands on that section, at the voice's own depth (first
    /// amendment, 2026-12-23). Selecting a section lights the phrases made from it; selecting
    /// such a phrase lights its section. What the trunk is and what was made from what is
    /// <see cref="CantusTrunk"/>'s to say; here it is only drawn.
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>The boxes of the Cantus and of what stands on its own line.</summary>
        internal static readonly Color CantusBoxColor = Color.FromRgb(150, 90, 190);

        /// <summary>The same, faded with its tree while a voice is selected, and the plates of its labels.</summary>
        internal static readonly Color CantusPlateColor = Color.FromRgb(222, 196, 245);

        /// <summary>The boxes and label plates joined to the selected node by what was made from what.</summary>
        internal static readonly Color MadeWithSelectionColor = Color.FromRgb(0x02, 0xD1, 0xD4);

        private DeepStructureNode? _cantusTrunk;

        // The Cantus and everything on its own line: its sections, or its units, phrases and words.
        private readonly HashSet<DeepStructureNode> _cantusLine = new();

        // How many levels above the Cantus the voices' phrases stand: one above the highest node
        // of its own line.
        private int _levelsFromCantusToVoices;

        // How many levels above the Cantus each node of its own line stands, the Cantus itself 0.
        private readonly Dictionary<DeepStructureNode, int> _levelOnCantusLine = new();

        // Where the root and the Cantus's line stand in depth, counted in voices from the front.
        private double _trunkDepth;

        // How far the outermost voice made from the Cantus stands from the middle of them all,
        // counted in voices: for four voices 1.5.
        private double _voicesFromMiddleToOutermost;

        /// <summary>
        /// D597 fifth amendment (his order 2026-12-24: "what I think we want to maintain is the
        /// angle made by connecting the rightmost and leftmost branches, which terminate at the
        /// top of our trunk level"). The ROOT TREE is the root and what grows from it directly,
        /// without a lateral branch: in a cut piece the root, the Cantus and the sections. Its
        /// TOP is where the first lateral branches begin (third amendment). The lines from there
        /// to the two outermost voices meet at this angle, in degrees, however many voices there
        /// are and however far apart the Depth slider sets them.
        /// </summary>
        internal const double AngleOfTheOutermostBranches = 90;

        /// <summary>
        /// How far the voices' phrases stand above the top of the root tree, whose boxes are
        /// <paramref name="boxHeight"/> high: as far as the angle asks, and never nearer than the
        /// other levels are to each other (<paramref name="levelDistance"/>), so that a single
        /// voice, or voices drawn close together, still have lines long enough to see.
        /// </summary>
        private double DistanceToTheLateralChildren(double levelDistance, double boxHeight)
        {
            double sideways = _voicesFromMiddleToOutermost * BranchDepthSpacing;
            double rise = sideways / Math.Tan(AngleOfTheOutermostBranches / 2 * Math.PI / 180);
            // A line runs from the top of the section's box to the bottom of the phrase's.
            return Math.Max(levelDistance, rise + boxHeight);
        }

        /// <summary>The row the lateral children of the root tree stand on, counted from the
        /// root's; null in a tree without a Cantus.</summary>
        private int? RowOfTheLateralChildren => _cantusTrunk is null ? null : 1 + _levelsFromCantusToVoices;

        // The nodes lit by the selection, and the selection and root they were worked out for.
        private HashSet<DeepStructureNode> _madeWithSelection = new();
        private DeepStructureNode? _madeWithComputedFor, _madeWithComputedIn;

        /// <summary>Finds the Cantus in the tree now shown; done at each render.</summary>
        private void RefreshCantusTrunk()
        {
            _cantusLine.Clear();
            _levelOnCantusLine.Clear();
            _trunkDepth = 0;
            _voicesFromMiddleToOutermost = 0;
            _cantusTrunk = CantusTrunk.Of(_rootNode);
            if (_cantusTrunk is null) return;
            var voices = CantusTrunk.VoicesOf(_rootNode).Where(v => v.IsMadeFromTheCantus).Select(v => v.BranchIndex).ToList();
            if (voices.Count > 0)
            {
                _trunkDepth = (voices.Min() + voices.Max()) / 2.0;
                _voicesFromMiddleToOutermost = (voices.Max() - voices.Min()) / 2.0;
            }
            _levelsFromCantusToVoices = 1 + CantusTrunk.OwnLevelsAbove(_cantusTrunk);
            void Add(DeepStructureNode node, int level)
            {
                _cantusLine.Add(node);
                _levelOnCantusLine[node] = level;
                foreach (var child in node.Children)
                    if (child.BranchIndex == _cantusTrunk!.BranchIndex) Add(child, level + 1);
            }
            Add(_cantusTrunk, 0);
        }

        /// <summary>
        /// Where a node stands in depth: each voice in a plane of its own, one behind another.
        /// <para>D597 second amendment (his order 2026-12-23: "move the Cantus tree and its two
        /// other levels under the center of the four voice phrase lines"): the root, the Cantus
        /// and its sections stand under the middle of the voices made from the Cantus, as many of
        /// them in front as behind. In a tree without a Cantus the root's own line is at the
        /// front.</para>
        /// </summary>
        private double DepthOf(DeepStructureNode node) =>
            -(_cantusTrunk is { } trunk && node.BranchIndex == trunk.BranchIndex ? _trunkDepth : node.BranchIndex)
            * BranchDepthSpacing;

        /// <summary>
        /// How many levels above its parent a node is drawn; 0 for one that stands on its
        /// parent's own level, straight behind or in front of it.
        /// <para>D507 and its amendments (his words 2026-11-15: "let's change that to two levels
        /// below for the root node. That makes its edges easier to see"): every child of the
        /// root stands two levels above it, the level between left empty; every other lateral
        /// branch stands on its parent's level; every other node one level above its parent.</para>
        /// <para>D597: the Cantus is the one child of the root that stands directly on it, one
        /// level above. The voices' phrases stand one level above everything on the Cantus's
        /// own line, so that nothing of it hides them, whichever node of that line they grow
        /// from; a fixed voice, which grows from the root, stands on that same level beside
        /// them.</para>
        /// </summary>
        private int LevelsAboveParent(DeepStructureNode node)
        {
            if (node.Parent is not { } parent) return 0;
            if (ReferenceEquals(parent, _rootNode))
                return _cantusTrunk is null ? 2
                    : ReferenceEquals(node, _cantusTrunk) ? 1
                    : 1 + _levelsFromCantusToVoices;
            if (node.BranchIndex == parent.BranchIndex) return 1;
            return _levelOnCantusLine.TryGetValue(parent, out int level) ? _levelsFromCantusToVoices - level : 0;
        }

        private bool IsMadeWithSelection(DeepStructureNode node)
        {
            RefreshMadeWithSelection();
            return _madeWithSelection.Contains(node);
        }

        /// <summary>Works out which nodes the selection lights, when the selection or the tree
        /// has changed since; true when other nodes are lit than before.</summary>
        private bool RefreshMadeWithSelection()
        {
            if (ReferenceEquals(_madeWithComputedFor, _selectedNode) && ReferenceEquals(_madeWithComputedIn, _rootNode))
                return false;
            _madeWithComputedFor = _selectedNode;
            _madeWithComputedIn = _rootNode;
            var lit = new HashSet<DeepStructureNode>(CantusTrunk.MadeWith(_rootNode, _selectedNode));
            bool changed = !lit.SetEquals(_madeWithSelection);
            _madeWithSelection = lit;
            return changed;
        }

        /// <summary>True for a node of another branch than the selected node's, which fades (the
        /// Transp slider), unless the selection lights it.</summary>
        private bool FadesBesideSelectedBranch(DeepStructureNode node) =>
            _selectedNode is { } selected && node.BranchIndex != selected.BranchIndex && !IsMadeWithSelection(node)
            && !IsOnLitPath(node);   // D509 first amendment: the path to the root never fades

        /// <summary>A node's box colour while nothing points at it: faded beside the selected
        /// branch, the highlight colour when selected or between a chosen note's node and the
        /// root, teal when made from the selection or the selection from it, else the Cantus's
        /// colour or the plain grey.</summary>
        private Color RestingBoxColor(DeepStructureNode node, bool isSelected)
        {
            if (FadesBesideSelectedBranch(node))
            {
                // The Transp slider: 0 % = opaque, 100 % = nine tenths transparent. Lighter
                // than the plain colours, to be seen against the dark background.
                byte alpha = (byte)(255 * (1.0 - _transparencyLevel * 0.9));
                var faded = _cantusLine.Contains(node) ? CantusPlateColor : Color.FromRgb(180, 180, 180);
                return Color.FromArgb(alpha, faded.R, faded.G, faded.B);
            }
            if (isSelected || IsOnLitPath(node)) return HighlightColor;
            if (IsMadeWithSelection(node)) return MadeWithSelectionColor;
            return _cantusLine.Contains(node) ? CantusBoxColor : Color.FromRgb(80, 80, 80);
        }
    }
}

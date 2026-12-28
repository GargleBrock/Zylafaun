using System;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// D515 fifth amendment (2026-12-27): the nodes the user clicked in the Navigator's tree,
    /// whose part of the score the Notation highlights. One for the whole program, as the edit
    /// span is: the Navigator sets it, every Notation reads it. It holds the nodes, not their
    /// times, so a bar added to the score or a section moved in the Sketch moves the highlight
    /// at the next drawing.
    /// </summary>
    public static class ClickedTreeNodes
    {
        /// <summary>The tree the nodes stand in; null when none is clicked.</summary>
        public static INavigableTreeRoot? Tree { get; private set; }

        /// <summary>The clicked nodes: one after a plain click, several after Ctrl+clicks.</summary>
        public static IReadOnlyList<DeepStructureNode> Nodes { get; private set; } = Array.Empty<DeepStructureNode>();

        /// <summary>Raised on the UI thread after a click has set or cleared the nodes.</summary>
        public static event EventHandler? Changed;

        public static void Set(INavigableTreeRoot? tree, IReadOnlyList<DeepStructureNode> nodes)
        {
            if (tree is null || nodes.Count == 0) { Clear(); return; }
            Tree = tree;
            Nodes = nodes;
            Changed?.Invoke(null, EventArgs.Empty);
        }

        public static void Clear()
        {
            if (Tree is null) return;
            Tree = null;
            Nodes = Array.Empty<DeepStructureNode>();
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }
}

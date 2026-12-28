using System;
using System.Linq;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Services.Notation;

namespace Zylafaun.Views
{
    /// <summary>
    /// D515 fifth amendment (his order 2026-12-27: "When the user clicks on a node in the tree,
    /// the expanse of score that is covered by that node should have a slight highlighting in its
    /// background"): tells the Notation which nodes were clicked
    /// (<see cref="ClickedTreeNodes"/>). Only the user's own acts in the Navigator change them: a
    /// click on a node, an arrow key, a click on empty space, Escape, another tree. The
    /// selection the program moves by itself, following the playback or the cursor, does not, so
    /// the highlight stands while the piece plays.
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>After a click on <paramref name="node"/>: that node alone; after a Ctrl+click,
        /// every node now selected. After a Shift+click the clicked node alone too: the nodes on its
        /// way to the root, which that click also selects, cover it and in the end the whole piece.</summary>
        private void NoteClickedNodes(DeepStructureNode node, bool multi)
        {
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            ClickedTreeNodes.Set(_treeRoot, multi && !shift ? _selectedNodes.ToList() : new[] { node });
        }

        // Nothing is clicked any more. Another Navigator's nodes (a test's) are left alone.
        private void ForgetClickedNodes()
        {
            if (ReferenceEquals(ClickedTreeNodes.Tree, _treeRoot)) ClickedTreeNodes.Clear();
        }
    }
}

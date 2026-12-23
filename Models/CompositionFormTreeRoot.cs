namespace Zylafaun.Models
{
    /// <summary>
    /// An <see cref="INavigableTreeRoot"/> wrapping a composition's SHEAF form-tree so
    /// it can be shown in the 3D Navigator. A <see cref="Sheaf"/> already IS a
    /// <see cref="DeepStructureNode"/> (see Sheaf.cs), so this adapter is only the thin
    /// shell the Navigator's contract requires — a display name, a root-kind
    /// discriminator, and the distance recalculation pass — over a root the tree
    /// builder already produced.
    ///
    /// This is the FIRST bridge from a composition's form-tree (the Sheaf family) into
    /// the Navigator, which until now rendered only chant trees
    /// (<see cref="ChantTimelineTreeRoot"/>). It surfaces the tree EXACTLY as the
    /// composer built it — no reshaping — so the built structure can be seen and judged
    /// (the current flat CF phrase-spine included). The one exception is D571: a gap
    /// between sibling sheaves is closed, since every sheaf covers its whole span.
    /// </summary>
    public sealed class CompositionFormTreeRoot : INavigableTreeRoot
    {
        public string DisplayName { get; }

        public DeepStructureNode RootNode { get; }

        public NavigableRootKind RootKind => NavigableRootKind.Composition;

        /// <summary>
        /// Wrap an already-built form-tree root. <paramref name="root"/> is typically a
        /// <see cref="Sheaf"/> from a form-tree builder; any <see cref="DeepStructureNode"/>
        /// is accepted since the Navigator only needs the node contract.
        /// </summary>
        public CompositionFormTreeRoot(string displayName, DeepStructureNode root)
        {
            RootNode = root ?? throw new System.ArgumentNullException(nameof(root));
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Composition" : displayName;

            // D571: every sheaf covers its whole span, at every level. The builder now
            // makes its trees so; a tree saved before that, with rests left bare between
            // its phrases, is closed up here, so no composition opens with gaps. A tree whose
            // voices' phrases stand on the sections of the Cantus was made closed, and is left
            // as it is: a phrase whose last note is held past its section ends after it, and
            // the voice's next phrase starts there (D597 first amendment).
            if (!RootNode.Children.Exists(c => c.Voices is not null))
                RootNode.CloseGapsBetweenChildren();

            // The tree builder does not link Parent/sibling pointers or distances; the
            // Navigator relies on both. Do it once here, up front, mirroring the chant
            // adapter's finalize step.
            RootNode.BuildNavigationLinks();
            RootNode.CalculateDistanceToSurface();
        }

        public void RecalculateDeepStructureDistances()
            => RootNode.CalculateDistanceToSurface();
    }
}

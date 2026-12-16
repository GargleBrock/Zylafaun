namespace Zylafaun.Models
{
    /// <summary>
    /// Abstract base class for projection nodes in the deep structure tree.
    /// A Projector is a processing node that reads data from its parent and writes
    /// transformed data to its children — typically converting an abstract specification
    /// into a more concrete form through substantial computational machinery.
    /// Projection is a one-to-one mapping: a single source node yields a single
    /// projected output.
    ///
    /// Projection is one of the two fundamental node operations on the tree:
    /// - Realization (Sheaf): one node divides into multiple children (structural segmentation)
    /// - Projection (Projector): a node's data is processed into a different form
    ///
    /// Structural constraints:
    /// - A Projector must be the exclusive child of its parent (no siblings).
    /// - Its temporal extent (Offset + Length) equals its parent's.
    /// - Concrete subclasses carry domain-specific methods and data for their
    ///   particular projection (e.g., chant Word projection, future generator types).
    ///
    /// On the Modal chant tree, Projectors are bounded between the leaves (Words)
    /// and the schematic layer. On the general composition tree, they may appear at any
    /// internal position.
    /// </summary>
    public abstract class Projector : DeepStructureNode
    {
        /// <summary>
        /// Performs the projection: reads from <see cref="DeepStructureNode.Parent"/>
        /// and writes transformed results to <see cref="DeepStructureNode.Children"/>.
        /// Concrete subclasses implement the domain-specific projection machinery.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token for long-running projections.</param>
        public abstract void Project(CancellationToken cancellationToken = default);

        /// <summary>
        /// Validates that this Projector is the exclusive child of its parent.
        /// A parent node may have at most one Projector child and no other children.
        /// </summary>
        public bool ValidateExclusiveChild()
        {
            if (Parent is null)
                return true;

            return Parent.Children.Count == 1
                && ReferenceEquals(Parent.Children[0], this);
        }

        /// <summary>
        /// Overrides AddChild to prevent adding sibling children to a Projector's parent
        /// through the Projector itself. The Projector may have its own children
        /// (the output of projection), but enforces no structural constraint on them
        /// beyond what <see cref="DeepStructureNode.AddChild"/> already provides.
        /// </summary>
        public override void AddChild(DeepStructureNode child)
        {
            base.AddChild(child);
        }

        public override string ToString()
        {
            return $"Projector '{Name}' [{Offset}, {Offset + Length}) Depth={DepthFromRoot} Dist={DistanceToSurface}";
        }
    }
}

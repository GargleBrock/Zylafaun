namespace Zylafaun.Models
{
    /// <summary>
    /// Represents a root that can be navigated in the 3D deep structure navigator.
    /// Implemented by Composition and resource classes to enable tree visualization
    /// independent of the specific root type.
    /// </summary>
    public interface INavigableTreeRoot
    {
        /// <summary>
        /// Display name shown in the navigator UI.
        /// </summary>
        string DisplayName { get; }

        /// <summary>
        /// The root node of the navigable tree structure.
        /// </summary>
        DeepStructureNode RootNode { get; }

        /// <summary>
        /// Discriminator for UI to distinguish between root types.
        /// </summary>
        NavigableRootKind RootKind { get; }

        /// <summary>
        /// Recalculates DistanceToSurface for all nodes in the tree.
        /// Call after tree modifications are complete.
        /// </summary>
        void RecalculateDeepStructureDistances();
    }

    /// <summary>
    /// Identifies the kind of navigable tree root for UI discrimination.
    /// </summary>
    public enum NavigableRootKind
    {
        /// <summary>
        /// A full composition with measures, channels, and events.
        /// </summary>
        Composition,

        /// <summary>
        /// A Gregorian chant resource (melodic formulae, centonization patterns).
        /// </summary>
        ChantResource,

        /// <summary>
        /// A generic resource tree (scales, rhythm patterns, etc.).
        /// </summary>
        Resource
    }
}

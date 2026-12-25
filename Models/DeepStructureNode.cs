namespace Zylafaun.Models
{
    /// <summary>
    /// Base class for hierarchical temporal nodes in the deep structure.
    /// A Sheaf IS a DeepStructureNode with temporal properties (Offset, Length).
    /// 
    /// The deep structure is a Directed Acyclic Graph (DAG), not a uniform tree.
    /// Different paths from Foundation to Surface can have different depths.
    /// 
    /// Architecture:
    /// - Foundation (singular): Single root node at depth 0
    /// - Structural (variable): One or more intermediate layers of varying depth
    /// - Schematic (singular): Single penultimate layer that produces unified ChannelSchematic
    /// - Surface (singular): Single ultimate layer that generates ZyNote/ZyRest events
    /// 
    /// Not all paths traverse the same number of Structural levels - some musical material
    /// may require more hierarchical refinement than others before reaching Schematic.
    /// </summary>
    public class DeepStructureNode
    {
        /// <summary>
        /// Unique identifier for this node (used for goal-sheaf linkage and tracking)
        /// Auto-generated if not provided
        /// </summary>
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>
        /// Display name for this node
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Start position within parent node (in chronons, relative to parent's start)
        /// Root composition has Offset = 0
        /// </summary>
        public ulong Offset { get; set; }

        /// <summary>
        /// Duration of this node (in chronons)
        /// Children must be contiguous and sum to this Length
        /// </summary>
        public ulong Length { get; set; }

        /// <summary>
        /// Distance from root (Foundation)
        /// Root = 0, children = parent + 1
        /// Used for "Depth from Root" visualization mode
        /// </summary>
        public int DepthFromRoot { get; set; }

        /// <summary>
        /// Distance to nearest surface node
        /// Surface = 0, parents = min(children) + 1
        /// Calculated bottom-up after tree is built
        /// Used for "Distance to Surface" visualization mode
        /// </summary>
        public int DistanceToSurface { get; set; }

        /// <summary>
        /// Is this node at the surface level?
        /// Surface nodes generate visible/audible events (ZyNote, ZyRest, etc.)
        /// </summary>
        public bool IsSurface { get; set; }

        /// <summary>
        /// Semantic role (optional annotation, not structural constraint)
        /// Examples: "Foundation", "Structural", "Schematic", "Surface"
        /// 
        /// Layer hierarchy (foundation to surface):
        /// - Foundation: Single root abstract form (depth 0)
        /// - Structural: One or more intermediate layers for sectioning, phrasing, harmonic progression,
        ///               or any other hierarchical refinement needed. Variable depth - different paths
        ///               may traverse different numbers of Structural levels depending on musical complexity.
        /// - Schematic: Single penultimate layer that resolves conflicts and produces ChannelSchematic
        /// - Surface: Single ultimate layer that generates visible/audible events (ZyNote, ZyRest)
        /// 
        /// Note: The deep structure is a DAG (Directed Acyclic Graph), not a uniform tree.
        /// Different paths from Foundation to Surface can have different depths - not all paths
        /// need pass through the same number of Structural levels. However, Foundation, Schematic,
        /// and Surface are singular layers that all paths must traverse.
        /// 
        /// The specific musical paradigms used at Structural levels (e.g., phrases, motifs, sections,
        /// harmonic progressions) are determined by the concrete implementation, not prescribed here.
        /// 
        /// Used for display and filtering, but not positioning.
        /// </summary>
        public string? Role { get; set; }

        /// <summary>
        /// Lateral branch index for asynchronous segmentation
        /// 0 = Main branch (synchronous with parent's segmentation)
        /// >0 = Lateral branch (segmentation diverges from parent)
        /// 
        /// Lateral branching occurs when a child Sheaf's segmentation boundaries
        /// do NOT align with its parent's segmentation boundaries.
        /// </summary>
        public int BranchIndex { get; set; }

        /// <summary>
        /// True when this node projects a HOLE / artifact — a slot the user emptied by
        /// deleting a sub-unit node. It holds its place and duration but carries no
        /// content; views render it as a visible gap (a translucent "ghost") rather than
        /// a normal node, so a deleted node reads as an absence, not a lingering node.
        /// </summary>
        public bool IsHole { get; set; }

        // === Navigation Properties for Efficient Tree Traversal ===
        // These enable O(1) bidirectional navigation for both UI and algorithms

        /// <summary>
        /// Parent node in the tree hierarchy (null for root)
        /// Enables upward traversal and parent-finding algorithms
        /// </summary>
        public DeepStructureNode? Parent { get; set; }

        /// <summary>
        /// Next sibling in the parent's children list (null if last child)
        /// Enables forward horizontal traversal at the same depth level
        /// </summary>
        public DeepStructureNode? NextSibling { get; set; }

        /// <summary>
        /// Previous sibling in the parent's children list (null if first child)
        /// Enables backward horizontal traversal at the same depth level
        /// </summary>
        public DeepStructureNode? PreviousSibling { get; set; }

        /// <summary>
        /// Whether this node was created/edited by the user.
        /// User-authored nodes cannot be auto-modified except by explicit user action.
        /// </summary>
        public bool IsUserAuthored { get; set; }

        /// <summary>
        /// FUTURE: Extracted pattern data (null for manually-created or generated nodes).
        /// Populated when IPatternExtractor analyzes surface events and creates deep structure nodes.
        /// 
        /// Stores structural relationships (intervals, rhythmic ratios) rather than absolute values
        /// (pitches, chronon durations), enabling musical transformations like transposition, inversion,
        /// retrograde, and mode shifts.
        /// 
        /// See: md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md for design specification.
        /// </summary>
        public object? ExtractedPattern { get; set; }

        /// <summary>
        /// Optional reference to the source domain object that was projected into this node.
        /// Set during projection so that editors can access type-specific properties
        /// (e.g., ChantUnitNode.ChantLevelKind, PhraseNode.PhraseTypeKind).
        /// Not persisted — transient runtime link.
        /// </summary>
        public object? SourceNode { get; set; }

        /// <summary>
        /// D508 fourth amendment, D597: on the CANTUS of a composed piece's tree (the trunk
        /// the voices grow from), the plan every voice was written from, one record per
        /// section. Null on every other node and
        /// on a tree no plan was recorded for. Saved with the tree.
        /// </summary>
        public List<PlanSectionRecord>? PlanSections { get; set; }

        /// <summary>
        /// D508 fourth amendment: on a voice's PHRASE node, what governed that voice's
        /// notes in the phrase. Null elsewhere. Saved with the tree.
        /// </summary>
        public VoicePhraseRecord? PhraseRecord { get; set; }

        /// <summary>
        /// D508 tenth amendment: on the ROOT of a composed piece's tree, the mode the Cantus
        /// and every voice were composed in. Null elsewhere. Saved with the tree.
        /// </summary>
        public PieceModeRecord? PieceMode { get; set; }

        /// <summary>
        /// D583 sixth amendment: on the ROOT of a composed piece's tree, the generator the
        /// piece was composed by: the agent whole, its style and the style's changed values,
        /// the seed, and the passage it was applied over. Null elsewhere. Saved with the tree.
        /// </summary>
        public GeneratorRecord? Generator { get; set; }

        /// <summary>
        /// D508 tenth amendment: on the CANTUS, the preferences the voices' notes were chosen
        /// by, one set for the top voice, one for the inner voices, one for the bottom voice.
        /// Null elsewhere, and where the voices were composed without such sets. Saved with
        /// the tree.
        /// </summary>
        public List<VoicePreferencesRecord>? VoicePreferences { get; set; }

        /// <summary>
        /// D508 tenth amendment: on the CANTUS, the order the voices were composed in, the
        /// first first. Each entry holds the branch numbers of the voices composed together at
        /// that point: one number for a voice composed alone. Null elsewhere. Saved with the tree.
        /// </summary>
        public List<List<int>>? VoicesInTheOrderComposed { get; set; }

        /// <summary>
        /// D597 first amendment: on the CANTUS, one record for each voice made from it, in the
        /// order the voices were put on it. Where it is present the voices' phrases stand on the
        /// sections. Null elsewhere. Saved with the tree.
        /// </summary>
        public List<VoiceRecord>? Voices { get; set; }

        /// <summary>
        /// D508 tenth amendment: on a composed VOICE's own node, its range and its place among
        /// the voices. Only a piece saved on 2026-12-22 or 23 has it there; since D597's first
        /// amendment it stands in the voice's record on the Cantus (<see cref="Voices"/>).
        /// Null elsewhere. Saved with the tree.
        /// </summary>
        public VoiceRangeAndPlaceRecord? VoiceRangeAndPlace { get; set; }

        /// <summary>
        /// Hierarchical path from root in format "BranchIndex:path.to.node"
        /// Example: "0:2.0.1" = Main branch (0), 3rd child of root (2), 1st child (0), 2nd child (1)
        /// Example: "1:0" = First lateral branch (1), 1st child of lateral root (0)
        /// Calculated during rendering traversal
        /// </summary>
        public string? HierarchicalPath { get; set; }

        /// <summary>
        /// Child nodes created by this node's expression
        /// When a Sheaf expresses itself, it segments into multiple child Sheaf.
        /// Children must be:
        /// - Contiguous (no gaps)
        /// - Sum to parent's Length
        /// </summary>
        public List<DeepStructureNode> Children { get; set; } = new();

        /// <summary>
        /// This node and every node above it in its branch — its children, their
        /// children, and on to the surface, lateral children included. The Navigator's
        /// Alt+click isolation (D492) keeps exactly these opaque.
        /// </summary>
        public IEnumerable<DeepStructureNode> SelfAndDescendants()
        {
            var pending = new Stack<DeepStructureNode>();
            pending.Push(this);
            while (pending.Count > 0)
            {
                var node = pending.Pop();
                yield return node;
                for (int i = node.Children.Count - 1; i >= 0; i--)
                    pending.Push(node.Children[i]);
            }
        }

        /// <summary>
        /// Absolute start time (calculated from root)
        /// </summary>
        public ulong AbsoluteStartTime
        {
            get
            {
                // Calculate by walking up to root
                ulong absolute = Offset;
                var current = this;
                // Note: In real implementation, would need Parent reference or calculate from tree structure
                return absolute;
            }
        }

        /// <summary>
        /// Absolute end time
        /// </summary>
        public ulong AbsoluteEndTime => AbsoluteStartTime + Length;

        /// <summary>
        /// Validates that children are contiguous and sum to parent's length
        /// </summary>
        public bool ValidateChildren()
        {
            if (Children.Count == 0) return true;

            // Sort by offset
            var sorted = Children.OrderBy(c => c.Offset).ToList();

            // Check contiguity
            for (int i = 0; i < sorted.Count - 1; i++)
            {
                if (sorted[i].Offset + sorted[i].Length != sorted[i + 1].Offset)
                    return false; // Gap or overlap detected
            }

            // Check sum equals parent length
            ulong totalLength = 0;
            foreach (var c in sorted)
                totalLength += c.Length;
            return totalLength == Length;
        }

        /// <summary>
        /// Adds a child node with automatic depth assignment and navigation link maintenance.
        /// Enforces the exclusive-child constraint for Projector nodes:
        /// a Projector must be the sole child, and a parent that already contains
        /// a Projector cannot accept additional children.
        /// </summary>
        public virtual void AddChild(DeepStructureNode child)
        {
            if (child == null)
                throw new ArgumentNullException(nameof(child));

            // Projector exclusive-child constraint:
            // 1. If the new child is a Projector, the parent must have no existing children.
            if (child is Projector && Children.Count > 0)
                throw new InvalidOperationException(
                    $"Cannot add Projector '{child.Name}' to '{Name}': parent already has {Children.Count} child(ren). A Projector must be the exclusive child.");

            // 2. If the parent already contains a Projector, no further children may be added.
            if (Children.Count == 1 && Children[0] is Projector existing)
                throw new InvalidOperationException(
                    $"Cannot add '{child.Name}' to '{Name}': parent already contains Projector '{existing.Name}' as its exclusive child.");

            child.DepthFromRoot = DepthFromRoot + 1;
            child.Parent = this;

            // Link siblings: new child becomes next sibling of current last child
            if (Children.Count > 0)
            {
                var lastChild = Children[Children.Count - 1];
                lastChild.NextSibling = child;
                child.PreviousSibling = lastChild;
            }

            Children.Add(child);
        }

        /// <summary>
        /// Calculates DistanceToSurface for entire tree (bottom-up traversal)
        /// Call this on root after tree is fully constructed
        /// </summary>
        public int CalculateDistanceToSurface()
        {
            if (IsSurface)
            {
                DistanceToSurface = 0;
                return 0;
            }

            if (Children.Count == 0)
            {
                // Leaf node but not marked as surface - treat as surface
                DistanceToSurface = 0;
                return 0;
            }

            // Calculate for all children first (bottom-up)
            int minChildDistance = int.MaxValue;
            foreach (var child in Children)
            {
                int childDistance = child.CalculateDistanceToSurface();
                minChildDistance = Math.Min(minChildDistance, childDistance);
            }

            DistanceToSurface = minChildDistance + 1;
            return DistanceToSurface;
        }

        /// <summary>
        /// Determines if this node's segmentation is synchronous with its parent.
        /// Synchronous = child boundaries align with parent's child boundaries
        /// Asynchronous = child boundaries diverge, creating a lateral branch
        /// </summary>
        public bool IsSynchronousWithParent(DeepStructureNode parent)
        {
            if (parent == null || parent.Children.Count == 0)
                return true; // No parent or no siblings = default to synchronous

            // Check if this node's boundaries align with any parent child boundary
            foreach (var sibling in parent.Children.Where(c => c != this && c.BranchIndex == 0))
            {
                if (Offset == sibling.Offset || Offset == sibling.Offset + sibling.Length)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// D571: make every node of this subtree covered exactly by its children, at every
        /// level, with no gap between them. Children are taken by branch (a lateral branch is
        /// its own group, covering the whole node) and in time order: the first starts at the
        /// node's start, each later one at the end of the one before, so a gap goes to the
        /// leading edge of the child after it, and the last ends at the node's end. The same
        /// rule as the composition tree builder's. Offsets are parent-relative, so a child
        /// that moves its start shifts its own children back by as much, and nothing above it
        /// changes time. Returns how many nodes changed span.
        /// </summary>
        public int CloseGapsBetweenChildren()
        {
            int changed = 0;
            foreach (var group in Children.GroupBy(c => c.BranchIndex))
            {
                var kids = group.OrderBy(c => c.Offset).ToList();
                ulong cursor = 0;
                for (int i = 0; i < kids.Count; i++)
                {
                    var kid = kids[i];
                    bool isLast = i == kids.Count - 1;
                    ulong contentEnd = kid.Offset + kid.Length;
                    ulong newEnd = isLast ? Length : Math.Max(contentEnd, cursor + 1);
                    if (newEnd > Length) newEnd = Length;
                    if (newEnd <= cursor) newEnd = cursor + 1;
                    ulong newStart = cursor;
                    if (kid.Offset != newStart || kid.Length != newEnd - newStart)
                    {
                        long shift = (long)kid.Offset - (long)newStart;
                        if (shift != 0)
                            foreach (var grandchild in kid.Children)
                                grandchild.Offset = (ulong)Math.Max(0L, (long)grandchild.Offset + shift);
                        kid.Offset = newStart;
                        kid.Length = newEnd - newStart;
                        changed++;
                    }
                    cursor = newEnd;
                }
            }
            foreach (var kid in Children)
                changed += kid.CloseGapsBetweenChildren();
            return changed;
        }

        /// <summary>
        /// Builds navigation links (Parent, NextSibling, PreviousSibling) for entire tree
        /// Call this on root after loading/deserializing trees created before navigation properties existed
        /// </summary>
        public void BuildNavigationLinks()
        {
            // Recursively build links for this node and all descendants
            BuildNavigationLinksRecursive(this, null);
        }

        /// <summary>
        /// Recursive helper to build navigation links
        /// </summary>
        private static void BuildNavigationLinksRecursive(DeepStructureNode node, DeepStructureNode? parent)
        {
            // Set parent reference
            node.Parent = parent;

            // Link siblings
            for (int i = 0; i < node.Children.Count; i++)
            {
                var child = node.Children[i];

                // Set previous sibling
                child.PreviousSibling = i > 0 ? node.Children[i - 1] : null;

                // Set next sibling
                child.NextSibling = i < node.Children.Count - 1 ? node.Children[i + 1] : null;

                // Recurse into child
                BuildNavigationLinksRecursive(child, node);
            }
        }

        /// <summary>
        /// Gets the maximum depth from root in this subtree
        /// </summary>
        public int GetMaxDepthFromRoot()
        {
            if (Children.Count == 0)
                return DepthFromRoot;

            return Children.Max(c => c.GetMaxDepthFromRoot());
        }

        /// <summary>
        /// Gets the maximum distance to surface in this subtree
        /// </summary>
        public int GetMaxDistanceToSurface()
        {
            if (Children.Count == 0)
                return DistanceToSurface;

            return Children.Max(c => c.GetMaxDistanceToSurface());
        }

        public override string ToString()
        {
            return $"{Name} [{Offset}, {Offset + Length}) Depth={DepthFromRoot} Dist={DistanceToSurface} Branch={BranchIndex} Surface={IsSurface}";
        }
    }
}

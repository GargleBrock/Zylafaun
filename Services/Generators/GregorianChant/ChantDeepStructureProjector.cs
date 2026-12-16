using Zylafaun.Models;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Projects the chant structural timeline hierarchy into the composition's deep structure DAG.
/// Walks the <see cref="ChantTimelineNode.Children"/> tree to build a Sheaf subtree
/// under <see cref="Composition.RootSheaf"/>.
///
/// Duration conversion: each node's floating-point Duration is proportionally mapped to chronons
/// against the composition's TotalDuration. All child chronon lengths sum exactly to their parent's.
/// </summary>
public static class ChantDeepStructureProjector
{
    /// <summary>
    /// Projects the full chant timeline hierarchy into the composition's deep structure.
    /// Clears any previous chant-projected sheaves (identified by Role starting with "Chant")
    /// before rebuilding.
    /// </summary>
    /// <param name="vm">The structural timeline ViewModel containing the node hierarchy.</param>
    /// <param name="composition">The composition whose RootSheaf will receive the projected hierarchy.</param>
    /// <returns>The number of sheaves created.</returns>
    public static int ProjectToDeepStructure(StructuralTimelineViewModel vm, Composition composition)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ArgumentNullException.ThrowIfNull(composition);

        var rootSheaf = composition.RootSheaf;
        ulong compositionLength = rootSheaf.Length;
        if (compositionLength == 0)
            return 0;

        // Remove previously projected chant sheaves to avoid duplicates
        ClearChantSheaves(rootSheaf);

        // Get the top-level nodes from the ViewModel
        var topNodes = vm.TopLevelNodes;
        if (topNodes.Count == 0)
        {
            // No structure at all; project current nodes as a flat layer
            int flatCount = ProjectFlatLayer(vm.Nodes, rootSheaf, compositionLength, composition, "ChantTimeline");
            composition.RecalculateDeepStructureDistances();
            ResponsorialSectionDerivation.Regenerate(composition);
            composition.NotifyDeepStructureChanged();
            return flatCount;
        }

        // Build top-level sheaves
        string topRolePrefix = topNodes.Count > 0 && topNodes[0] is ChantUnitNode
            ? "ChantSuite" : "ChantTimeline";
        var topSheaves = ProjectLevel(topNodes, rootSheaf, compositionLength, composition, topRolePrefix);
        int sheafCount = topSheaves.Count;

        // Recursively project deeper levels via node.Children
        sheafCount += ProjectChildrenRecursive(topSheaves, topNodes, composition);

        composition.RecalculateDeepStructureDistances();
        System.Diagnostics.Debug.WriteLine($"[ChantProjector] Projected {sheafCount} sheaves, rootChildren={composition.RootSheaf.Children.Count}, rootLength={composition.RootSheaf.Length}");
        ResponsorialSectionDerivation.Regenerate(composition);
        composition.NotifyDeepStructureChanged();
        return sheafCount;
    }

    /// <summary>
    /// Recursively projects children for each timeline node that has them.
    /// Walks <see cref="ChantTimelineNode.Children"/> to build the full tree.
    /// </summary>
    private static int ProjectChildrenRecursive(
        List<Sheaf> parentSheaves,
        IReadOnlyList<ChantTimelineNode> timelineNodes,
        Composition composition)
    {
        int sheafCount = 0;

        // Resolve sibling list once so reprise units can borrow children from
        // their source unit. FinishTree intentionally leaves reprise units
        // childless (the generator copies the source unit's emission wholesale),
        // but for navigation and editing the user still needs to drill into the
        // reprise's phrases/words. We project the source unit's children under
        // the reprise sheaf so the deep structure tree mirrors the source.
        IReadOnlyList<ChantTimelineNode> siblings = timelineNodes;

        for (int i = 0; i < parentSheaves.Count && i < timelineNodes.Count; i++)
        {
            var parentSheaf = parentSheaves[i];
            var tn = timelineNodes[i];

            IReadOnlyList<ChantTimelineNode> effectiveChildren = tn.Children;

            if (effectiveChildren.Count == 0
                && tn is ChantUnitNode { IsReprise: true, RepriseSourceIndex: int srcIdx }
                && srcIdx >= 0 && srcIdx < siblings.Count
                && siblings[srcIdx] is ChantUnitNode source
                && !source.IsReprise
                && source.Children.Count > 0)
            {
                effectiveChildren = source.Children;
            }

            if (effectiveChildren.Count == 0)
                continue;

            string rolePrefix = GetRolePrefixForChildren(effectiveChildren);
            var childSheaves = ProjectLevel(effectiveChildren, parentSheaf, parentSheaf.Length, composition, rolePrefix);
            sheafCount += childSheaves.Count;

            sheafCount += ProjectChildrenRecursive(childSheaves, effectiveChildren, composition);
        }

        return sheafCount;
    }

    /// <summary>
    /// Derives a role prefix from the type of child nodes.
    /// </summary>
    private static string GetRolePrefixForChildren(IReadOnlyList<ChantTimelineNode> children)
    {
        if (children.Count == 0)
            return "Structural";

        var first = children[0];
        if (first is ChantUnitNode)
            return "ChantSuite";
        if (first is PhraseNode)
            return "Phrase";
        if (first is WordNode)
            return "Component";
        return "Structural";
    }

    /// <summary>
    /// Projects a list of timeline nodes as Sheaf children of the given parent,
    /// distributing the parent's chronon length proportionally by duration.
    /// </summary>
    /// <returns>The created sheaves in order.</returns>
    private static List<Sheaf> ProjectLevel(
        IReadOnlyList<ChantTimelineNode> nodes,
        DeepStructureNode parent,
        ulong parentLength,
        Composition composition,
        string rolePrefix)
    {
        var sheaves = new List<Sheaf>();
        if (nodes.Count == 0 || parentLength == 0)
            return sheaves;

        // Calculate total duration for proportional allocation
        double totalDuration = 0;
        foreach (var node in nodes)
            totalDuration += node.Duration;

        if (totalDuration <= 0)
            return sheaves;

        // Allocate chronons proportionally, ensuring exact sum via remainder distribution
        var lengths = AllocateChronons(nodes, totalDuration, parentLength);

        ulong currentOffset = 0;
        for (int i = 0; i < nodes.Count; i++)
        {
            var timelineNode = nodes[i];
            ulong length = lengths[i];

            var sheaf = new Sheaf
            {
                Id = timelineNode.Id.ToString("N"),
                Name = timelineNode.Label,
                Offset = currentOffset,
                Length = length,
                Role = $"{rolePrefix}: {timelineNode.Label}",
                SourceNode = timelineNode
            };

            parent.AddChild(sheaf);
            sheaves.Add(sheaf);
            currentOffset += length;
        }

        return sheaves;
    }

    /// <summary>
    /// Projects current timeline nodes as a flat layer (when no structure exists).
    /// </summary>
    private static int ProjectFlatLayer(
        TimelineList nodes,
        DeepStructureNode parent,
        ulong parentLength,
        Composition composition,
        string rolePrefix)
    {
        if (nodes.Count == 0 || parentLength == 0)
            return 0;

        var nodeList = new List<ChantTimelineNode>();
        var current = nodes.Head;
        while (current != null)
        {
            nodeList.Add(current);
            current = current.Next;
        }

        var sheaves = ProjectLevel(nodeList, parent, parentLength, composition, rolePrefix);
        return sheaves.Count;
    }

    /// <summary>
    /// Allocates chronons proportionally across nodes using exact integer arithmetic.
    /// Distributes remainder one chronon at a time to the largest-fractional-part nodes
    /// so that all lengths sum exactly to <paramref name="totalChronons"/>.
    /// </summary>
    private static ulong[] AllocateChronons(
        IReadOnlyList<ChantTimelineNode> nodes,
        double totalDuration,
        ulong totalChronons)
    {
        int count = nodes.Count;
        var lengths = new ulong[count];
        var fractions = new double[count];

        ulong allocated = 0;
        for (int i = 0; i < count; i++)
        {
            double exact = (nodes[i].Duration / totalDuration) * totalChronons;
            lengths[i] = (ulong)exact; // floor
            fractions[i] = exact - lengths[i];
            allocated += lengths[i];
        }

        // Distribute remainder chronons to nodes with largest fractional parts
        ulong remainder = totalChronons - allocated;
        if (remainder > 0)
        {
            // Create index array sorted by descending fractional part
            var indices = Enumerable.Range(0, count).OrderByDescending(i => fractions[i]).ToArray();
            for (ulong r = 0; r < remainder && r < (ulong)count; r++)
            {
                lengths[indices[(int)r]]++;
            }
        }

        return lengths;
    }

    /// <summary>
    /// Removes previously projected chant sheaves from the root's children.
    /// Identifies chant sheaves by Role prefix.
    /// </summary>
    private static void ClearChantSheaves(DeepStructureNode root)
    {
        root.Children.RemoveAll(child =>
            child.Role != null && (
                child.Role.StartsWith("ChantSuite:", StringComparison.Ordinal) ||
                child.Role.StartsWith("ChantTimeline:", StringComparison.Ordinal)));
    }
}

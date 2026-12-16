using System.ComponentModel;
using System.Runtime.CompilerServices;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Navigation;

namespace Zylafaun.Models;

/// <summary>
/// An <see cref="INavigableTreeRoot"/> built from the chant structural timeline,
/// enabling 3D Navigator visualization without requiring a <see cref="Composition"/>.
///
/// Builds a <see cref="DeepStructureNode"/> tree from <see cref="StructuralTimelineViewModel"/>
/// node hierarchy. Timeline node durations (floating-point, proportional) are mapped to
/// integer lengths suitable for the navigator renderer.
///
/// Uses the structural <see cref="ChantTimelineNode.Children"/> property to walk the
/// hierarchy recursively — no external dictionary bookkeeping needed.
///
/// A single instance is shared between the Diatonic Modal Monophony Studio and the 3D Navigator.
/// Call <see cref="Rebuild"/> to update the tree in-place; the Navigator listens for
/// <see cref="INotifyPropertyChanged"/> and calls <see cref="DeepStructureControl.Refresh"/>
/// when <see cref="RootNode"/> changes.
/// </summary>
public sealed class ChantTimelineTreeRoot : INavigableTreeRoot, INotifyPropertyChanged
{
    /// <summary>
    /// Scale factor to convert floating-point timeline durations to integer lengths.
    /// Using 1000 gives sufficient resolution for proportional layout.
    /// </summary>
    private const ulong DurationScale = 1000;

    private string _displayName;
    private DeepStructureNode _rootNode;

    public string DisplayName
    {
        get => _displayName;
        private set { if (_displayName != value) { _displayName = value; OnPropertyChanged(); } }
    }

    public DeepStructureNode RootNode
    {
        get => _rootNode;
        private set { if (!ReferenceEquals(_rootNode, value)) { _rootNode = value; OnPropertyChanged(); } }
    }

    public NavigableRootKind RootKind => NavigableRootKind.ChantResource;

    /// <summary>
    /// The view model this tree was built from. Lets the 3D Navigator reach
    /// <see cref="StructuralTimelineViewModel.CompleteSubtreePreservingLayout"/>
    /// so auto-complete-on-close works from the navigator too (ISS-020).
    /// </summary>
    public StructuralTimelineViewModel? ViewModel { get; private set; }

    private ChantTimelineTreeRoot(string displayName, DeepStructureNode rootNode)
    {
        _displayName = displayName;
        _rootNode = rootNode;
    }

    public void RecalculateDeepStructureDistances()
    {
        RootNode.CalculateDistanceToSurface();
    }

    /// <summary>
    /// Rebuilds the tree in-place from the current state of a
    /// <see cref="StructuralTimelineViewModel"/>.
    /// The Navigator detects the <see cref="RootNode"/> property change and refreshes.
    /// Returns false if the timeline is empty (tree is left unchanged).
    /// </summary>
    public bool Rebuild(StructuralTimelineViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);

        var (root, name) = BuildTree(vm);
        if (root == null)
            return false;

        ViewModel = vm;
        DisplayName = name!;
        RootNode = root;
        return true;
    }

    /// <summary>
    /// Creates a navigable tree root from the current state of a
    /// <see cref="StructuralTimelineViewModel"/>.
    /// Returns null if the timeline is empty.
    /// </summary>
    public static ChantTimelineTreeRoot? FromViewModel(StructuralTimelineViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);

        var (root, name) = BuildTree(vm);
        if (root == null)
            return null;

        return new ChantTimelineTreeRoot(name!, root) { ViewModel = vm };
    }

    private static (DeepStructureNode? root, string? name) BuildTree(StructuralTimelineViewModel vm)
    {
        // Get the top-level nodes (from TopLevelNodes property which handles
        // whether we're at top level or drilled deeper).
        var topNodes = vm.TopLevelNodes;

        // If we have content, calculate its duration
        double totalDuration = 0;
        foreach (var n in topNodes)
            totalDuration += n.Duration;

        ulong rootLength = (ulong)(totalDuration * DurationScale);

        // If content is empty, use a default visible length so the root node is still renderable/selectable
        if (rootLength == 0)
            rootLength = DurationScale * 10;

        // Determine the display name for the Chant Suite
        var ChantSuiteNode = vm.ChantSuiteRoot;
        string suiteTitle = ChantSuiteNode?.Title ?? "New Chant Suite";
        string suiteName;

        if (string.IsNullOrWhiteSpace(suiteTitle) || suiteTitle.Trim().Equals("New Chant Suite", StringComparison.OrdinalIgnoreCase))
        {
            suiteName = "Unnamed Chant Suite";
        }
        else
        {
            suiteName = suiteTitle.EndsWith(" Chant Suite", StringComparison.OrdinalIgnoreCase)
                ? suiteTitle
                : $"{suiteTitle} Chant Suite";
        }

        DeepStructureNode root;
        string displayName;

        // Visual Context: Visualization root strategy
        // If a composition is present, it becomes the visual root (Foundation),
        // and the Chant Suite becomes a lateral branch (BranchIndex 1).
        
        // Check if we are viewing the root level (Cycle items) or drilled down (Units/Phrases)
        bool isCompositionRootLevel = vm.CurrentLevel == EditingLevel.CompositionRoot;

        if (vm.Composition != null)
        {
            // Root is Composition
            string compName = string.IsNullOrWhiteSpace(vm.Composition.Title) ? "Composition" : vm.Composition.Title;
            displayName = compName;

            root = new DeepStructureNode
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = compName,
                Offset = 0,
                Length = rootLength, // Visual placeholder length
                DepthFromRoot = 0,
                Role = "Foundation",
                BranchIndex = 0,
                SourceNode = vm.Composition
            };

            if (isCompositionRootLevel)
            {
                // The nodes ARE the Chant Suite roots themselves (e.g. "New Chant Suite").
                // Project them directly as children of Composition.
                ProjectChildren(root, topNodes, rootLength);
                ProjectChildrenRecursive(root, topNodes);

                // Modify the projected children to ensure they are lateral branches and correctly named
                foreach (var child in root.Children)
                {
                    if (child.SourceNode is ChantSuiteNode)
                    {
                        child.Name = suiteName; // Apply our naming logic
                        child.BranchIndex = 1;  // Make lateral
                        child.Role = "Structural"; 
                    }
                }
            }
            else
            {
                // We are inside the Chant Suite.
                // We must create a wrapper node for the Chant Suite itself, then project contents into it.
                var suiteDsn = new DeepStructureNode
                {
                    Id = vm.ChantSuiteRoot?.Id.ToString("N") ?? Guid.NewGuid().ToString("N"),
                    Name = suiteName,
                    Offset = 0,
                    Length = rootLength,
                    BranchIndex = 1,
                    Role = "Structural",
                    SourceNode = vm.ChantSuiteRoot
                };

                // Add to root (sets Depth)
                root.AddChild(suiteDsn);

                // Project children into suiteDsn
                ProjectChildren(suiteDsn, topNodes, rootLength);
                ProjectChildrenRecursive(suiteDsn, topNodes);
            }
        }
        else
        {
            // No composition - the Chant Suite is the root resource structure
            displayName = suiteName;

            if (topNodes.Count == 1 && topNodes[0] is ChantSuiteNode suiteNode)
            {
                // Single cycle node — promote it to root whether at CompositionRoot
                // level or drilled deeper (the stashed topNodes still hold it).
                root = new DeepStructureNode
                {
                    Id = suiteNode.Id.ToString("N"),
                    Name = suiteName,
                    Offset = 0,
                    Length = rootLength,
                    DepthFromRoot = 0,
                    Role = "Foundation",
                    SourceNode = suiteNode
                };

                // Project its children (Units/Phrases/Segments)
                ProjectChildren(root, suiteNode.Children, rootLength);
                ProjectChildrenRecursive(root, suiteNode.Children);
            }
            else
            {
                // Container needed (multiple roots or non-cycle top nodes)
                root = new DeepStructureNode
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = suiteName,
                    Offset = 0,
                    Length = rootLength,
                    DepthFromRoot = 0,
                    Role = "Foundation",
                    SourceNode = vm.ChantSuiteRoot
                };

                ProjectChildren(root, topNodes, rootLength);
                ProjectChildrenRecursive(root, topNodes);
            }
        }

        // Finalize (links & distances)
        root.BuildNavigationLinks();
        root.CalculateDistanceToSurface();

        return (root, displayName);
    }

    #region INotifyPropertyChanged

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    #endregion

    /// <summary>
    /// Projects timeline nodes as children of a parent <see cref="DeepStructureNode"/>.
    /// Durations are proportionally mapped to fill the parent's length exactly.
    /// </summary>
    private static void ProjectChildren(
        DeepStructureNode parent,
        IReadOnlyList<ChantTimelineNode> timelineNodes,
        ulong parentLength)
    {
        double totalDuration = 0;
        foreach (var n in timelineNodes)
            totalDuration += n.Duration;

        if (totalDuration <= 0)
            return;

        ulong currentOffset = 0;
        for (int i = 0; i < timelineNodes.Count; i++)
        {
            var tn = timelineNodes[i];
            bool isLast = i == timelineNodes.Count - 1;

            // Proportional length, last node absorbs rounding remainder
            ulong childLength = isLast
                ? parentLength - currentOffset
                : (ulong)(tn.Duration / totalDuration * parentLength);

            if (childLength == 0)
                childLength = 1;

            var child = new DeepStructureNode
            {
                Id = tn.Id.ToString("N"),
                Name = tn.Label,
                Offset = currentOffset,
                Length = childLength,
                Role = GetRoleForNode(tn),
                IsHole = tn.IsHole,
                SourceNode = tn
            };

            parent.AddChild(child);
            currentOffset += childLength;
        }
    }

    /// <summary>
    /// Recursively projects children for each timeline node that has them.
    /// Walks the <see cref="ChantTimelineNode.Children"/> list to build the full tree.
    /// </summary>
    private static void ProjectChildrenRecursive(
        DeepStructureNode parentDsn,
        IReadOnlyList<ChantTimelineNode> timelineNodes)
    {
        // Reprise units (e.g. "Antiphon Repeat", "Respond Repeat", "Repetenda")
        // ALWAYS borrow the source unit's children for DSN projection, regardless
        // of whether the reprise unit happens to carry its own children. The
        // reprise content comes from cloning the source's emission wholesale —
        // the reprise unit's own children (if any) are stale placeholders, and
        // their WordNode.Ids do not match the cloned notes' ProgenitorLinks (which
        // still point at the SOURCE's words). Borrowing source's children produces
        // DSN leaves whose Ids match the cloned notes, which keeps the piano-roll →
        // Navigator highlight sync working through reprise material (with the
        // earlier source leaf marked as the secondary blue highlight).
        for (int i = 0; i < parentDsn.Children.Count && i < timelineNodes.Count; i++)
        {
            var dsn = parentDsn.Children[i];
            var tn = timelineNodes[i];

            IReadOnlyList<ChantTimelineNode> effectiveChildren = tn.Children;

            if (tn is ChantUnitNode { IsReprise: true, RepriseSourceIndex: int srcIdx }
                && srcIdx >= 0 && srcIdx < timelineNodes.Count
                && timelineNodes[srcIdx] is ChantUnitNode source
                && !source.IsReprise
                && source.Children.Count > 0)
            {
                effectiveChildren = source.Children;
            }

            if (effectiveChildren.Count == 0)
                continue;

            ProjectChildren(dsn, effectiveChildren, dsn.Length);
            ProjectChildrenRecursive(dsn, effectiveChildren);
        }
    }

    /// <summary>
    /// Derives a semantic role string from a timeline node's type.
    /// </summary>
    private static string GetRoleForNode(ChantTimelineNode node)
    {
        if (node is ChantUnitNode)
            return "ChantUnit";
        if (node is PhraseNode)
            return "Phrase";
        if (node is WordNode)
            return "Component";
        return "Structural";
    }
}

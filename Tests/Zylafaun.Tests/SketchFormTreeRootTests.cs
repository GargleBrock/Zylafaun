using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Tests;

/// <summary>
/// The sketch timeline's nested members map onto a composition tree of SHEAF
/// nodes, shown in the 3D Navigator (his order of 2026-08-01). These tests hold
/// the mapping to what a sheaf requires and to what the timeline shows: one node
/// per member in order, a division's sections and a section's subsections as its
/// children, spans that tile their parent exactly at every level, and the same
/// proportions the strip lays out. A tree whose children did not tile would have
/// been refused by <see cref="Sheaf.Express(System.Collections.Generic.IEnumerable{Sheaf}, bool)"/>
/// at build time, so these tests also prove the build never throws.
/// </summary>
public class SketchFormTreeRootTests
{
    private static FormDefinition Form(params FormTimelineMember[] members)
    {
        var form = new FormDefinition();
        form.Members.AddRange(members);
        return form;
    }

    private static FormSection Section(string label, double weight = 1.0, params FormSection[] subsections)
    {
        var section = new FormSection { Label = label, RelativeWeight = weight };
        section.Subsections.AddRange(subsections);
        return section;
    }

    private static FormDivision Division(string label, double weight, params FormSection[] sections)
    {
        var division = new FormDivision { Label = label, RelativeWeight = weight };
        division.Sections.AddRange(sections);
        return division;
    }

    /// <summary>
    /// Every node's children begin at 0, abut one another, and sum to the node's
    /// own span — the invariant a sheaf tree is built on, checked at every level.
    /// </summary>
    private static void AssertTilesExactly(DeepStructureNode node)
    {
        if (node.Children.Count > 0)
        {
            ulong cursor = 0;
            foreach (var child in node.Children)
            {
                Assert.Equal(cursor, child.Offset);
                Assert.True(child.Length > 0, $"'{child.Name}' has no span of its own.");
                cursor += child.Length;
            }
            Assert.Equal(node.Length, cursor);
        }

        foreach (var child in node.Children) AssertTilesExactly(child);
    }

    [Fact]
    public void EmptySketch_HasNoTree()
    {
        Assert.Null(SketchFormTreeRoot.From("Untitled", new FormDefinition()));
    }

    [Fact]
    public void TopLevelMembers_BecomeChildrenOfTheRootInOrder()
    {
        var root = SketchFormTreeRoot.From("Piece", Form(
            Section("A"), Section("B"), Section("C")))!;

        Assert.Equal(SketchFormTreeRoot.RootSpan, root.RootNode.Length);
        Assert.Equal(new[] { "A", "B", "C" }, root.RootNode.Children.Select(c => c.Name));
        AssertTilesExactly(root.RootNode);
    }

    // ── Which node stands for which member (the Navigator highlight) ─────────

    [Fact]
    public void EveryMemberKnowsItsOwnNode()
    {
        // His order of 2026-08-02: moving through the sketch lights the matching
        // sheaf nodes, which needs the member-to-node mapping to be exact.
        var exposition = Division("Exposition", 2.0, Section("P"), Section("S"));
        var development = Section("Development", 1.0, Section("d1"));
        var root = SketchFormTreeRoot.From("Piece", Form(exposition, development))!;

        Assert.Equal("Exposition", root.NodeFor(exposition)!.Name);
        Assert.Equal("P", root.NodeFor(exposition.Sections[0])!.Name);
        Assert.Equal("d1", root.NodeFor(development.Subsections[0])!.Name);

        // The node really is the one in the tree, not a copy of it.
        Assert.Same(root.RootNode.Children[0], root.NodeFor(exposition));
        Assert.Same(root.RootNode.Children[0].Children[1], root.NodeFor(exposition.Sections[1]));
    }

    [Fact]
    public void TwoMembersWithTheSameNameKeepSeparateNodes()
    {
        // Keyed by reference: a rondo's two A returns are two members.
        var first = Section("A");
        var second = Section("A");
        var root = SketchFormTreeRoot.From("Rondo", Form(first, Section("B"), second))!;

        Assert.NotSame(root.NodeFor(first), root.NodeFor(second));
        Assert.Same(root.RootNode.Children[0], root.NodeFor(first));
        Assert.Same(root.RootNode.Children[2], root.NodeFor(second));
    }

    [Fact]
    public void AMemberThisTreeWasNotBuiltFromHasNoNode()
    {
        var root = SketchFormTreeRoot.From("Piece", Form(Section("A")))!;

        Assert.Null(root.NodeFor(null));
        Assert.Null(root.NodeFor(Section("stranger")));
    }

    [Fact]
    public void ARebuildHandsBackTheNewNodesAndNotTheDiscardedOnes()
    {
        // A rebuild throws the old nodes away. A highlight still pointing at one
        // of them would light nothing, so the mapping must move with the tree.
        var kept = Section("A");
        var form = Form(kept);
        var root = SketchFormTreeRoot.From("Piece", form)!;
        var before = root.NodeFor(kept);

        form.Members.Add(Section("B"));
        Assert.True(root.Rebuild("Piece", form));

        var after = root.NodeFor(kept);
        Assert.NotNull(after);
        Assert.NotSame(before, after);
        Assert.Same(root.RootNode.Children[0], after);
    }

    [Fact]
    public void ARebuildThatChangesNothingLeavesTheNodesAlone()
    {
        // Rebuild returns false and keeps the tree, so a highlight already
        // pointing into it stays valid.
        var kept = Section("A");
        var form = Form(kept);
        var root = SketchFormTreeRoot.From("Piece", form)!;
        var before = root.NodeFor(kept);

        Assert.False(root.Rebuild("Piece", form));
        Assert.Same(before, root.NodeFor(kept));
    }

    [Fact]
    public void ASketchEmptiedOfItsMembersRebuildsToTheCompositionAlone()
    {
        // His report 2026-11-25: Delete All Children on the Navigator's root took the
        // sections out of the Sketch but the Navigator still showed them. An emptied
        // sketch is the undivided composition (D464 first amendment), and the
        // Navigator shows it as the root with no children.
        var a = Section("A");
        var form = Form(a, Section("B"));
        var root = SketchFormTreeRoot.From("Piece", form)!;

        form.Members.Clear();
        Assert.True(root.Rebuild("Piece", form));

        Assert.Empty(root.RootNode.Children);
        Assert.Equal("Piece", root.RootNode.Name);
        Assert.Null(root.NodeFor(a));

        // Nothing moved since: the tree is left alone.
        Assert.False(root.Rebuild("Piece", form));

        // Sections added again grow the tree again.
        form.Members.Add(Section("C"));
        Assert.True(root.Rebuild("Piece", form));
        Assert.Equal(new[] { "C" }, root.RootNode.Children.Select(c => c.Name));
    }

    [Fact]
    public void EveryNodeIsASheaf()
    {
        var root = SketchFormTreeRoot.From("Piece", Form(
            Division("Exposition", 2.0, Section("P"), Section("S")),
            Section("Development", 1.0, Section("d1"))))!;

        Assert.IsType<Sheaf>(root.RootNode);
        foreach (var node in Descendants(root.RootNode))
            Assert.IsType<Sheaf>(node);
    }

    private static IEnumerable<DeepStructureNode> Descendants(DeepStructureNode node)
    {
        foreach (var child in node.Children)
        {
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }

    [Fact]
    public void DivisionSections_AndSectionSubsections_BecomeChildren()
    {
        var root = SketchFormTreeRoot.From("Piece", Form(
            Division("Exposition", 1.0, Section("P"), Section("TR"), Section("S")),
            Section("Coda", 1.0, Section("c1"), Section("c2"))))!;

        var exposition = root.RootNode.Children[0];
        Assert.Equal("Exposition", exposition.Name);
        Assert.Equal("Division", exposition.Role);
        Assert.Equal(new[] { "P", "TR", "S" }, exposition.Children.Select(c => c.Name));

        var coda = root.RootNode.Children[1];
        Assert.Equal("Section", coda.Role);
        Assert.Equal(new[] { "c1", "c2" }, coda.Children.Select(c => c.Name));

        AssertTilesExactly(root.RootNode);
    }

    [Fact]
    public void WeightsSetTheProportions_TheSameOnesTheStripLaysOut()
    {
        // Three to one: the first member takes three quarters of the span.
        var root = SketchFormTreeRoot.From("Piece", Form(
            Section("Long", 3.0), Section("Short", 1.0)))!;

        double whole = SketchFormTreeRoot.RootSpan;
        Assert.Equal(0.75, root.RootNode.Children[0].Length / whole, 6);
        Assert.Equal(0.25, root.RootNode.Children[1].Length / whole, 6);
    }

    [Fact]
    public void ASubsectionsWeightDividesItsParentOnly()
    {
        // The parent's own claim is half the timeline whatever its subsections do
        // (ruling D54(3) / D55) — putting anything inside it must not move it.
        var root = SketchFormTreeRoot.From("Piece", Form(
            Section("Held", 1.0, Section("x", 9.0), Section("y", 1.0)),
            Section("Other", 1.0)))!;

        var held = root.RootNode.Children[0];
        double whole = SketchFormTreeRoot.RootSpan;
        Assert.Equal(0.5, held.Length / whole, 6);
        Assert.Equal(0.9, held.Children[0].Length / (double)held.Length, 6);
        AssertTilesExactly(root.RootNode);
    }

    [Fact]
    public void ADivisionKeepsItsOwnClaim_NotItsSectionsSum()
    {
        // D55: a division has its own weight, and its sections divide it.
        var root = SketchFormTreeRoot.From("Piece", Form(
            Division("Big", 1.0, Section("a"), Section("b"), Section("c"), Section("d")),
            Section("Small", 1.0)))!;

        double whole = SketchFormTreeRoot.RootSpan;
        Assert.Equal(0.5, root.RootNode.Children[0].Length / whole, 6);
    }

    [Fact]
    public void TwelveLevelsOfNesting_StillTileExactly()
    {
        var deepest = Section("level 12");
        var current = deepest;
        for (int level = 11; level >= 1; level--)
            current = Section($"level {level}", 1.0, current);

        var root = SketchFormTreeRoot.From("Piece", Form(current))!;

        AssertTilesExactly(root.RootNode);

        int depth = 0;
        var walk = root.RootNode;
        while (walk.Children.Count > 0) { walk = walk.Children[0]; depth++; }
        Assert.Equal(FormSection.MaxNestingDepth, depth);
        Assert.True(walk.Length > 0);
    }

    [Fact]
    public void LopsidedWeights_StillTileExactly()
    {
        // Weights far apart are where cumulative rounding could open a gap.
        var root = SketchFormTreeRoot.From("Piece", Form(
            Section("vast", 50.0),
            Section("sliver", 0.1),
            Section("sliver 2", 0.1),
            Section("middling", 7.3)))!;

        AssertTilesExactly(root.RootNode);
    }

    [Fact]
    public void AnUnnamedMemberIsNamedForWhatItIs()
    {
        var root = SketchFormTreeRoot.From("Piece", Form(
            new FormSection { Label = "" },
            new FormSection { Label = "", Kind = FormSectionKind.Introduction },
            new FormDivision { Label = "", RelativeWeight = 1.0 }))!;

        Assert.Equal("Section", root.RootNode.Children[0].Name);
        Assert.Equal("Introduction", root.RootNode.Children[1].Name);
        Assert.Equal("Division", root.RootNode.Children[2].Name);
    }

    [Fact]
    public void EachNodeCarriesTheMemberItWasBuiltFrom()
    {
        var section = Section("A");
        var division = Division("D", 1.0, Section("d1"));
        var root = SketchFormTreeRoot.From("Piece", Form(section, division))!;

        Assert.Same(section, root.RootNode.Children[0].SourceNode);
        Assert.Same(division, root.RootNode.Children[1].SourceNode);
        Assert.Same(division.Sections[0], root.RootNode.Children[1].Children[0].SourceNode);
    }

    [Fact]
    public void RebuildReportsAChangeOnlyWhenTheStructureMoved()
    {
        var form = Form(Section("A"), Section("B"));
        var root = SketchFormTreeRoot.From("Piece", form)!;
        var firstTree = root.RootNode;

        // Nothing moved: the Navigator must not be made to redraw.
        Assert.False(root.Rebuild("Piece", form));
        Assert.Same(firstTree, root.RootNode);

        // A weight moved.
        ((FormSection)form.Members[0]).RelativeWeight = 4.0;
        Assert.True(root.Rebuild("Piece", form));
        Assert.NotSame(firstTree, root.RootNode);

        // A member arrived.
        form.Members.Add(Section("C"));
        Assert.True(root.Rebuild("Piece", form));
        Assert.Equal(3, root.RootNode.Children.Count);

        // A subsection arrived, deep in the tree.
        ((FormSection)form.Members[2]).Subsections.Add(Section("c1"));
        Assert.True(root.Rebuild("Piece", form));
        Assert.Single(root.RootNode.Children[2].Children);
    }

    [Fact]
    public void RebuildRaisesRootNodeChanged_WhichIsWhatTheNavigatorListensFor()
    {
        var form = Form(Section("A"));
        var root = SketchFormTreeRoot.From("Piece", form)!;

        var heard = new List<string?>();
        root.PropertyChanged += (_, args) => heard.Add(args.PropertyName);

        form.Members.Add(Section("B"));
        root.Rebuild("Piece", form);

        Assert.Contains(nameof(SketchFormTreeRoot.RootNode), heard);
    }

    [Fact]
    public void NavigationLinksAndSurfaceDistancesAreBuilt()
    {
        var root = SketchFormTreeRoot.From("Piece", Form(
            Division("D", 1.0, Section("a"), Section("b")),
            Section("C")))!;

        var division = root.RootNode.Children[0];
        Assert.Same(root.RootNode, division.Parent);
        Assert.Same(root.RootNode.Children[1], division.NextSibling);
        Assert.Same(division.Children[0], division.Children[1].PreviousSibling);

        // A leaf is at the surface end of its branch; the root is furthest from it.
        Assert.Equal(0, division.Children[0].DistanceToSurface);
        Assert.Equal(1, division.DistanceToSurface);
        Assert.Equal(1, root.RootNode.DistanceToSurface);
        Assert.Equal(0, root.RootNode.DepthFromRoot);
        Assert.Equal(2, division.Children[0].DepthFromRoot);
    }
}

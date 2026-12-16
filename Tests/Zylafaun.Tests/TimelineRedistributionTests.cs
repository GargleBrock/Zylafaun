using System;
using System.Linq;
using Xunit;
using Zylafaun.Views.Controls.UniversalTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The universal timeline's redistribution arithmetic (ISS-088): the units always
/// tile the whole domain, so every drag operation conserves the total weight while
/// rebalancing the groups the interaction grammar names. Pure logic, no UI.
/// </summary>
public class TimelineRedistributionTests
{
    private static double[] Equal(int n) => Enumerable.Repeat(1.0, n).ToArray();

    private static void AssertTotalConserved(double[] before, double[] after)
        => Assert.Equal(before.Sum(), after.Sum(), 9);

    // ── Plain drag: node + toward-side compress, far side expands ──────────

    [Fact]
    public void PlainDrag_Right_CompressesNodeAndRightSide_ExpandsLeft()
    {
        var w = Equal(4);
        var before = (double[])w.Clone();
        Assert.True(TimelineRedistribution.PlainDrag(w, 1, +0.1));

        AssertTotalConserved(before, w);
        Assert.True(w[0] > before[0]);              // left side expanded
        Assert.True(w[1] < before[1]);              // the node itself compressed
        Assert.True(w[2] < before[2] && w[3] < before[3]); // right side compressed
    }

    [Fact]
    public void PlainDrag_Left_CompressesNodeAndLeftSide_ExpandsRight()
    {
        var w = Equal(4);
        var before = (double[])w.Clone();
        Assert.True(TimelineRedistribution.PlainDrag(w, 2, -0.1));

        AssertTotalConserved(before, w);
        Assert.True(w[0] < before[0] && w[1] < before[1] && w[2] < before[2]);
        Assert.True(w[3] > before[3]);
    }

    [Fact]
    public void PlainDrag_CompressionIsProportional()
    {
        var w = new[] { 2.0, 1.0, 1.0, 1.0 };
        Assert.True(TimelineRedistribution.PlainDrag(w, 2, -0.1));
        // Compressed group [0..2] keeps its internal proportions (2:1:1).
        Assert.Equal(2.0, w[0] / w[1], 9);
        Assert.Equal(1.0, w[1] / w[2], 9);
    }

    [Fact]
    public void PlainDrag_FirstNodeMovedRight_HasNothingToExpand_NoOp()
    {
        var w = Equal(3);
        var before = (double[])w.Clone();
        Assert.False(TimelineRedistribution.PlainDrag(w, 0, +0.1));
        Assert.Equal(before, w);
    }

    [Fact]
    public void PlainDrag_LastNodeMovedLeft_HasNothingToExpand_NoOp()
    {
        var w = Equal(3);
        Assert.False(TimelineRedistribution.PlainDrag(w, 2, -0.1));
    }

    // ── Shift drag: node keeps its size and translates ─────────────────────

    [Fact]
    public void ShiftDrag_Right_NodeKeepsSize_RightCompresses_LeftExpands()
    {
        var w = Equal(4);
        var before = (double[])w.Clone();
        Assert.True(TimelineRedistribution.ShiftDrag(w, 1, +0.1));

        AssertTotalConserved(before, w);
        Assert.Equal(before[1], w[1], 9);           // the node's size is preserved
        Assert.True(w[0] > before[0]);
        Assert.True(w[2] < before[2] && w[3] < before[3]);
    }

    [Fact]
    public void ShiftDrag_AtEitherTerminus_NoOp()
    {
        // No opposite side to expand (or no toward side to compress): no motion.
        var w = Equal(3);
        Assert.False(TimelineRedistribution.ShiftDrag(w, 0, -0.1));
        Assert.False(TimelineRedistribution.ShiftDrag(w, 2, +0.1));
    }

    // ── Edge drag: grabbed edge moves, opposite edge stationary ────────────

    [Fact]
    public void EdgeDrag_RightEdgeRight_GrowsNode_CompressesOnlyRightSide()
    {
        var w = Equal(4);
        var before = (double[])w.Clone();
        Assert.True(TimelineRedistribution.EdgeDrag(w, 1, leftEdge: false, +0.1));

        AssertTotalConserved(before, w);
        Assert.Equal(before[0], w[0], 9);           // stationary side untouched
        Assert.True(w[1] > before[1]);
        Assert.True(w[2] < before[2] && w[3] < before[3]);
    }

    [Fact]
    public void EdgeDrag_RightEdgeLeft_ShrinksNode_ExpandsRightSide()
    {
        var w = Equal(4);
        var before = (double[])w.Clone();
        Assert.True(TimelineRedistribution.EdgeDrag(w, 1, leftEdge: false, -0.1));

        AssertTotalConserved(before, w);
        Assert.Equal(before[0], w[0], 9);
        Assert.True(w[1] < before[1]);
        Assert.True(w[2] > before[2] && w[3] > before[3]);
    }

    [Fact]
    public void EdgeDrag_LeftEdgeLeft_GrowsNode_CompressesOnlyLeftSide()
    {
        var w = Equal(4);
        var before = (double[])w.Clone();
        Assert.True(TimelineRedistribution.EdgeDrag(w, 2, leftEdge: true, -0.1));

        AssertTotalConserved(before, w);
        Assert.Equal(before[3], w[3], 9);           // stationary side untouched
        Assert.True(w[2] > before[2]);
        Assert.True(w[0] < before[0] && w[1] < before[1]);
    }

    [Fact]
    public void EdgeDrag_OutermostDomainEdges_NoOp()
    {
        // The domain's bounds are fixed: nothing beyond them to absorb the change.
        var w = Equal(3);
        Assert.False(TimelineRedistribution.EdgeDrag(w, 0, leftEdge: true, -0.1));
        Assert.False(TimelineRedistribution.EdgeDrag(w, 2, leftEdge: false, +0.1));
    }

    // ── Symmetric resize (scroll wheel): center stays, both sides absorb ────

    [Fact]
    public void SymmetricResize_Grow_TakesHalfFromEachSide()
    {
        var w = Equal(3);
        var before = (double[])w.Clone();
        Assert.True(TimelineRedistribution.SymmetricResize(w, 1, +0.2));

        AssertTotalConserved(before, w);
        Assert.True(w[1] > before[1]);
        Assert.Equal(w[0], w[2], 9);                // both sides gave equally
        // The unit's center is unmoved: left side lost exactly what keeps it centered.
        Assert.Equal(before[0] - (w[1] - before[1]) / 2, w[0], 9);
    }

    [Fact]
    public void SymmetricResize_Shrink_GivesHalfBackToEachSide()
    {
        var w = Equal(3);
        var before = (double[])w.Clone();
        Assert.True(TimelineRedistribution.SymmetricResize(w, 1, -0.2));

        AssertTotalConserved(before, w);
        Assert.True(w[1] < before[1]);
        Assert.Equal(w[0], w[2], 9);
    }

    [Fact]
    public void SymmetricResize_AtTerminus_RoutesWholeChangeToTheOneSide()
    {
        var w = Equal(3);
        var before = (double[])w.Clone();
        Assert.True(TimelineRedistribution.SymmetricResize(w, 0, +0.2));

        AssertTotalConserved(before, w);
        Assert.True(w[0] > before[0]);
        // Only the right side absorbed; proportions within it preserved.
        Assert.Equal(1.0, w[1] / w[2], 9);
    }

    [Fact]
    public void SymmetricResize_SingleUnit_NoOp()
    {
        var w = new[] { 1.0 };
        Assert.False(TimelineRedistribution.SymmetricResize(w, 0, +0.2));
    }

    // ── The MinFraction floor ───────────────────────────────────────────────

    [Fact]
    public void Compression_StopsAtTheMinimumFraction_NeverInverts()
    {
        var w = Equal(4);
        // Ask for far more compression than the floor allows.
        TimelineRedistribution.EdgeDrag(w, 0, leftEdge: false, +10.0);

        double total = w.Sum();
        Assert.Equal(4.0, total, 9);
        for (int i = 1; i < w.Length; i++)
        {
            Assert.True(w[i] > 0);
            Assert.True(w[i] / total >= TimelineRedistribution.MinFraction - 1e-9);
        }
    }

    [Fact]
    public void Compression_AlreadyAtFloor_NoOp()
    {
        var w = Equal(4);
        TimelineRedistribution.EdgeDrag(w, 0, leftEdge: false, +10.0); // drive to floor
        var atFloor = (double[])w.Clone();
        Assert.False(TimelineRedistribution.EdgeDrag(w, 0, leftEdge: false, +0.1));
        Assert.Equal(atFloor, w);
    }

    // ── Insertion weight ────────────────────────────────────────────────────

    [Fact]
    public void DefaultInsertWeight_IsTheMeanOfExistingUnits()
    {
        Assert.Equal(2.0, TimelineRedistribution.DefaultInsertWeight([1.0, 3.0]), 9);
        Assert.Equal(1.0, TimelineRedistribution.DefaultInsertWeight(Array.Empty<double>()), 9);
    }
}

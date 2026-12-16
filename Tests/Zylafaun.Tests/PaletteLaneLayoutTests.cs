using System.Linq;
using Xunit;
using Zylafaun.Views.Controls.Palettes;

namespace Zylafaun.Tests;

/// <summary>
/// The palette's lane arithmetic (ruling D252 point 7): the buttons flow in order,
/// each lane takes those that fit, and each lane's run is center-justified.
/// </summary>
public class PaletteLaneLayoutTests
{
    private const double Spacing = 4;

    [Fact]
    public void ButtonsThatFitStayInOneLane()
    {
        var lanes = PaletteLaneLayout.Fill(new double[] { 100, 100, 100 }, Spacing, 320);

        var lane = Assert.Single(lanes);
        Assert.Equal(0, lane.FirstIndex);
        Assert.Equal(3, lane.Count);
        Assert.Equal(308, lane.Width);   // 300 of button plus two 4px gaps
    }

    [Fact]
    public void TheButtonThatDoesNotFitStartsTheNextLane()
    {
        var lanes = PaletteLaneLayout.Fill(new double[] { 100, 100, 100 }, Spacing, 210);

        Assert.Equal(2, lanes.Count);
        Assert.Equal(2, lanes[0].Count);
        Assert.Equal(204, lanes[0].Width);
        Assert.Equal(2, lanes[1].FirstIndex);
        Assert.Equal(1, lanes[1].Count);
        Assert.Equal(100, lanes[1].Width);
    }

    [Fact]
    public void FlowOrderIsKept()
    {
        var lanes = PaletteLaneLayout.Fill(new double[] { 60, 60, 60, 60, 60 }, Spacing, 130);

        // Two per lane at 124, then the last alone.
        Assert.Equal(new[] { 0, 2, 4 }, lanes.Select(l => l.FirstIndex));
        Assert.Equal(new[] { 2, 2, 1 }, lanes.Select(l => l.Count));
    }

    [Fact]
    public void AButtonWiderThanThePaletteStandsAloneRatherThanBeingDropped()
    {
        var lanes = PaletteLaneLayout.Fill(new double[] { 50, 400, 50 }, Spacing, 200);

        Assert.Equal(3, lanes.Count);
        Assert.Equal(400, lanes[1].Width);
        Assert.Equal(1, lanes[1].Count);
    }

    [Fact]
    public void NoWidthGivenPutsEverythingInOneLane()
    {
        Assert.Single(PaletteLaneLayout.Fill(new double[] { 100, 100, 100 }, Spacing, double.PositiveInfinity));
        Assert.Single(PaletteLaneLayout.Fill(new double[] { 100, 100, 100 }, Spacing, 0));
    }

    [Fact]
    public void NoButtonsMakeNoLanes()
    {
        Assert.Empty(PaletteLaneLayout.Fill(System.Array.Empty<double>(), Spacing, 200));
    }

    [Fact]
    public void ALaneIsCenteredInTheWidthItIsGiven()
    {
        Assert.Equal(50, PaletteLaneLayout.LaneLeft(100, 200));
        Assert.Equal(0, PaletteLaneLayout.LaneLeft(200, 200));
    }

    [Fact]
    public void ALaneWiderThanThePaletteStartsAtTheLeftEdge()
    {
        Assert.Equal(0, PaletteLaneLayout.LaneLeft(400, 200));
    }
}

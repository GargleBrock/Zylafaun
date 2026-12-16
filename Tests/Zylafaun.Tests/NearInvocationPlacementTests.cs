using System.Windows;
using Xunit;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// The placement arithmetic behind near-invocation message-box placement (his order
/// 2026-08-24): top-left at cursor + offset, pulled back inside the monitor's working
/// area when the box would overhang, pinned to the area's top-left when it cannot fit.
/// Pure math — no window, no WPF dispatcher needed.
/// </summary>
public class NearInvocationPlacementTests
{
    private static readonly Rect Area = new(0, 0, 1920, 1040); // a work area: screen minus taskbar

    [Fact]
    public void CursorInTheOpen_BoxSitsOffsetBelowRightOfCursor()
    {
        var (left, top) = NearInvocationPlacement.PlaceAndClamp(500, 400, 300, 150, Area);
        Assert.Equal(500 + NearInvocationPlacement.CursorOffset, left);
        Assert.Equal(400 + NearInvocationPlacement.CursorOffset, top);
    }

    [Fact]
    public void CursorNearRightEdge_BoxPullsBackToFitInsideTheArea()
    {
        var (left, top) = NearInvocationPlacement.PlaceAndClamp(1900, 400, 300, 150, Area);
        Assert.Equal(Area.Right - 300, left); // flush with the right edge, fully visible
        Assert.Equal(400 + NearInvocationPlacement.CursorOffset, top);
    }

    [Fact]
    public void CursorNearBottomEdge_BoxPullsUpToFitInsideTheArea()
    {
        var (left, top) = NearInvocationPlacement.PlaceAndClamp(500, 1030, 300, 150, Area);
        Assert.Equal(500 + NearInvocationPlacement.CursorOffset, left);
        Assert.Equal(Area.Bottom - 150, top);
    }

    [Fact]
    public void CursorInBottomRightCorner_BoxPullsBackOnBothAxes()
    {
        var (left, top) = NearInvocationPlacement.PlaceAndClamp(1915, 1035, 300, 150, Area);
        Assert.Equal(Area.Right - 300, left);
        Assert.Equal(Area.Bottom - 150, top);
    }

    [Fact]
    public void AreaWithNonZeroOrigin_SecondMonitor_ClampsAgainstThatAreaNotThePrimary()
    {
        // A monitor to the right of the primary: its work area starts at x=1920.
        var second = new Rect(1920, 0, 1920, 1040);
        var (left, top) = NearInvocationPlacement.PlaceAndClamp(3830, 400, 300, 150, second);
        Assert.Equal(second.Right - 300, left);
        Assert.Equal(400 + NearInvocationPlacement.CursorOffset, top);
        Assert.True(left >= second.Left);
    }

    [Fact]
    public void BoxTallerThanTheArea_PinsToTheAreaTop_NeverPushedAboveIt()
    {
        var (_, top) = NearInvocationPlacement.PlaceAndClamp(500, 400, 300, 2000, Area);
        Assert.Equal(Area.Top, top); // pinned, not pulled two ways
    }

    [Fact]
    public void EmptyArea_NoClamping_OffsetPlacementStands()
    {
        // Windows declined to describe the monitor: place by the cursor alone.
        var (left, top) = NearInvocationPlacement.PlaceAndClamp(500, 400, 300, 150, Rect.Empty);
        Assert.Equal(500 + NearInvocationPlacement.CursorOffset, left);
        Assert.Equal(400 + NearInvocationPlacement.CursorOffset, top);
    }
}

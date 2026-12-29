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

    // D606: a box asked for from the taskbar stands clear of the strip where Windows opens the
    // taskbar's lists and previews, which it draws above every program's windows.
    // His left screen: 3840 x 2160 at 225%, the taskbar 108 pixels at the bottom.
    private static readonly Rect HisScreen = new(0, 0, 3840 / 2.25, 960);
    private static readonly Rect HisArea = new(0, 0, 3840 / 2.25, 2052 / 2.25);

    [Fact]
    public void ThePreviewsX_TheBoxStandsJustAboveThePreview()
    {
        // The X, the preview's upper edge 30 pixels above it.
        double x = 3300 / 2.25, y = 1700 / 2.25, previewTop = 1670 / 2.25;
        var clear = NearInvocationPlacement.ClearOfTaskbar(x, y, HisArea, HisScreen, previewTop);
        var (left, top) = NearInvocationPlacement.PlaceAndClamp(x, y, 427, 124, clear);
        Assert.Equal(previewTop - NearInvocationPlacement.GapAbovePreview, top + 124, 6);
        Assert.InRange(left, 0, HisArea.Right - 427);
    }

    [Theory]
    [InlineData(null)]     // the list is gone already
    [InlineData(1665.0)]   // the list still stands: its upper edge, as measured, is far off
    public void CloseWindowInTheList_TheBoxStandsALittleAboveTheCursor(double? listTop)
    {
        double x = 3124 / 2.25, y = 1978 / 2.25;
        var clear = NearInvocationPlacement.ClearOfTaskbar(x, y, HisArea, HisScreen, listTop / 2.25);
        var (_, top) = NearInvocationPlacement.PlaceAndClamp(x, y, 427, 124, clear);
        Assert.Equal(y - NearInvocationPlacement.GapAboveCursor, top + 124, 6);
    }

    [Fact]
    public void OnTheTaskbarItself_TheBoxLeavesTheWholeStrip()
    {
        // A preview can stand anywhere above the cursor there: its edge is not known.
        var clear = NearInvocationPlacement.ClearOfTaskbar(3124 / 2.25, 2100 / 2.25, HisArea, HisScreen, 2052 / 2.25);
        Assert.Equal(HisArea.Height * 2 / 3, clear.Bottom, 6);
    }

    [Fact]
    public void AskedForFromElsewhere_TheBoxStaysByTheCursor()
    {
        // The X of the title bar and File > Exit, both at the top of the window.
        Assert.Equal(HisArea, NearInvocationPlacement.ClearOfTaskbar(1690, 10, HisArea, HisScreen, null));
        Assert.Equal(HisArea, NearInvocationPlacement.ClearOfTaskbar(40, 300, HisArea, HisScreen, null));
    }

    [Fact]
    public void OnTheSecondScreen_TheStripIsThatScreens()
    {
        var screen = new Rect(3840 / 2.25, 0, 3840 / 2.25, 960);
        var area = new Rect(3840 / 2.25, 0, 3840 / 2.25, 2052 / 2.25);
        var clear = NearInvocationPlacement.ClearOfTaskbar(6000 / 2.25, 2100 / 2.25, area, screen, null);
        Assert.Equal(area.Left, clear.Left);
        Assert.Equal(area.Height * 2 / 3, clear.Bottom, 6);
    }

    [Fact]
    public void TheStripIsOnTheTaskbarsOwnEdge()
    {
        var screen = new Rect(0, 0, 1800, 900);

        var top = NearInvocationPlacement.ClearOfTaskbar(900, 10, new Rect(0, 60, 1800, 840), screen, null);
        Assert.Equal(60 + 280, top.Top, 6);
        Assert.Equal(900, top.Bottom, 6);

        var left = NearInvocationPlacement.ClearOfTaskbar(10, 450, new Rect(60, 0, 1740, 900), screen, null);
        Assert.Equal(60 + 580, left.Left, 6);
        Assert.Equal(1800, left.Right, 6);

        var right = NearInvocationPlacement.ClearOfTaskbar(1790, 450, new Rect(0, 0, 1740, 900), screen, null);
        Assert.Equal(0, right.Left, 6);
        Assert.Equal(1160, right.Right, 6);

        // A taskbar that hides itself takes nothing off the working area: the bottom edge.
        var hidden = NearInvocationPlacement.ClearOfTaskbar(900, 890, screen, screen, null);
        Assert.Equal(890 - NearInvocationPlacement.GapAboveCursor, hidden.Bottom, 6);
    }

    [Fact]
    public void EmptyArea_NothingIsTakenOff()
        => Assert.Equal(Rect.Empty, NearInvocationPlacement.ClearOfTaskbar(500, 900, Rect.Empty, Rect.Empty, null));
}

using Xunit;
using Zylafaun.Services.Generators.Periodicity;

namespace Zylafaun.Tests;

/// <summary>
/// The transform from consecutive attacks to written event lengths on the one-line
/// percussion staff: the gap between one attack and the next, scaled, bounded and
/// rounded to a length writable as a single note.
/// </summary>
public class ResultantEventLengthTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]   // dotted
    [InlineData(4, 4)]
    [InlineData(6, 6)]   // dotted
    [InlineData(8, 8)]
    public void WritableGap_IsWrittenAsItStands(int gap, int expected)
    {
        Assert.Equal(expected, ResultantEventLength.InGridSteps(gap));
    }

    [Theory]
    [InlineData(5, 4)]    // no single note is 5 positions long
    [InlineData(7, 6)]
    [InlineData(9, 8)]
    [InlineData(11, 8)]
    [InlineData(13, 12)]
    public void UnwritableGap_RoundsDown_SoNoEventRunsPastTheNextAttack(int gap, int expected)
    {
        Assert.Equal(expected, ResultantEventLength.InGridSteps(gap));
    }

    [Fact]
    public void ScaleBelowOne_DetachesTheEvents()
    {
        // Half of an 8-position gap is 4: the event is written short and the rest of
        // the gap reads as silence.
        var detached = new ResultantLengthPolicy(Scale: 0.5);
        Assert.Equal(4, ResultantEventLength.InGridSteps(8, detached));
    }

    [Fact]
    public void Ceiling_CapsALongGap()
    {
        var capped = new ResultantLengthPolicy(MaxGridSteps: 4);
        Assert.Equal(4, ResultantEventLength.InGridSteps(16, capped));
    }

    [Fact]
    public void Floor_HoldsAnEventAboveTheShortestWritten()
    {
        var floored = new ResultantLengthPolicy(Scale: 0.1, MinGridSteps: 2);
        Assert.Equal(2, ResultantEventLength.InGridSteps(4, floored));
    }

    [Fact]
    public void WithoutSnapping_TheScaledGapStandsAsItIs()
    {
        var raw = new ResultantLengthPolicy(SnapToNotatable: false);
        Assert.Equal(5, ResultantEventLength.InGridSteps(5, raw));
    }

    [Fact]
    public void VeryLongGap_KeepsWholeMultiplesOfTheLongestWrittenValue()
    {
        // 70 positions is not one note; it must not collapse to 32 and lose a bar.
        Assert.Equal(64, ResultantEventLength.InGridSteps(70));
    }

    [Fact]
    public void GapOfNothing_IsStillWrittenAsTheShortestEvent()
    {
        Assert.Equal(1, ResultantEventLength.InGridSteps(0));
    }
}

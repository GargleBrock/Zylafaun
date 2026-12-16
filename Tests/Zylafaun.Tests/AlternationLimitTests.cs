using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Grammar;

namespace Zylafaun.Tests;

/// <summary>
/// D502 (his words 2026-11-14: "The oscillation that starts the piece goes on one too long"):
/// an unbroken run of notes going back and forth between the same two pitches may be at most
/// six notes long within a phrase (D502 first amendment, 2026-11-15; five before), across word
/// joins as well as inside a word.
/// </summary>
public class AlternationLimitTests
{
    [Fact]
    public void TheLongestOscillation_IsCountedInNotes()
    {
        Assert.Equal(0, AlternationLimit.Longest(new int[0]));
        Assert.Equal(1, AlternationLimit.Longest(new[] { 2 }));
        Assert.Equal(1, AlternationLimit.Longest(new[] { 2, 2, 2 }));
        Assert.Equal(2, AlternationLimit.Longest(new[] { 2, 1, 0 }));
        Assert.Equal(5, AlternationLimit.Longest(new[] { 2, 1, 2, 1, 2, 2, 2 }));
        Assert.Equal(7, AlternationLimit.Longest(new[] { 2, 1, 2, 1, 2, 1, 2, 2, 2 }));
        // A third pitch ends it; the run then starts again from the last two notes.
        Assert.Equal(3, AlternationLimit.Longest(new[] { 2, 1, 2, 3, 2, 1 }));
    }

    [Fact]
    public void TheOpeningOfAsdf5_BreaksTheLimitAtTheWordJoin()
    {
        // The Initium word F E F E (degrees 2 1 2 1 in mode 2) and the recitation word F E F F F.
        var initium = new[] { 2, 1, 2, 1 };
        Assert.True(AlternationLimit.Breaks(initium, new[] { 2, 1, 2, 2, 2 }));
        // One dip fewer: F E F E then F F F — five notes, allowed.
        Assert.False(AlternationLimit.Breaks(initium, new[] { 2, 2, 2 }));
        // A sixth note of the oscillation is allowed (first amendment), a seventh refused.
        Assert.False(AlternationLimit.Breaks(new[] { 2, 1, 2, 1, 2 }, new[] { 1, 0 }));
        Assert.True(AlternationLimit.Breaks(new[] { 2, 1, 2, 1, 2, 1 }, new[] { 2, 0 }));
    }

    [Fact]
    public void AnOscillationWhollyInThePrecedingNotes_IsNotTheWordsToAnswerFor()
        => Assert.False(AlternationLimit.Breaks(new[] { 2, 1, 2, 1, 2, 1, 2, 2 }, new[] { 2, 3, 2 }));

    [Fact]
    public void AnOscillationInsideOneWord_Breaks()
    {
        Assert.True(AlternationLimit.Breaks(null, new[] { 2, 1, 2, 1, 2, 1, 2 }));
        Assert.False(AlternationLimit.Breaks(null, new[] { 2, 1, 2, 1, 2, 1 }));
    }

    [Fact]
    public void AStruckRepeat_IsCountedEachTimeItIsStruck_AndEndsTheOscillation()
    {
        var sounding = AlternationLimit.Sounding(ImmutableArray.Create(2, 1, 2), ImmutableArray.Create(1, 1, 3));
        Assert.Equal(new[] { 2, 1, 2, 2, 2 }, sounding);
        Assert.Equal(3, AlternationLimit.Longest(sounding));
    }
}

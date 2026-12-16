using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C162 first amendment (2026-11-30, later evening): which notes the chant may strike
/// on the bar's middle under a written voice's held note. Each is reached and left by step:
/// a minim passing note or neighbour, a note shorter than a minim passing downward, or a
/// note longer than a minim.
/// </summary>
public class ChantMiddleStepFigureTests
{
    private const long Whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const long Minim = Whole / 2;
    private const long Crotchet = Whole / 4;
    private const long Middle = 3 * Whole + Minim;

    private static bool Figure(long start, long length, int entry, int exit)
        => JointVoiceSearchEngine.MiddleStepFigure(start, start + length, Whole, entry, exit);

    [Theory]
    [InlineData(-2, -1)]   // a minim passing note, downward
    [InlineData(1, 2)]     // a minim passing note, upward
    [InlineData(-1, 1)]    // a minim lower neighbour
    [InlineData(2, -2)]    // a minim upper neighbour
    public void A_minim_reached_and_left_by_step_is_licensed(int entry, int exit)
        => Assert.True(Figure(Middle, Minim, entry, exit));

    [Fact]
    public void A_crotchet_passing_downward_is_licensed()
        => Assert.True(Figure(Middle, Crotchet, -2, -1));

    [Theory]
    [InlineData(1, 2)]     // passing upward
    [InlineData(-1, 1)]    // lower neighbour
    [InlineData(2, -2)]    // upper neighbour
    public void A_crotchet_passing_upward_or_turning_back_is_not(int entry, int exit)
        => Assert.False(Figure(Middle, Crotchet, entry, exit));

    [Theory]
    [InlineData(-2, 1)]
    [InlineData(1, 1)]
    public void A_note_longer_than_a_minim_reached_and_left_by_step_is_licensed(int entry, int exit)
        => Assert.True(Figure(Middle, Whole, entry, exit));

    [Theory]
    [InlineData(-4, -2)]   // reached by leap
    [InlineData(-2, 3)]    // left by leap
    [InlineData(0, -2)]    // after a rest (no entry)
    [InlineData(-2, 0)]    // no note after it
    public void A_note_reached_or_left_otherwise_is_not(int entry, int exit)
    {
        Assert.False(Figure(Middle, Minim, entry, exit));
        Assert.False(Figure(Middle, Whole, entry, exit));
    }

    [Theory]
    [InlineData(3 * Whole)]                 // the bar's start
    [InlineData(3 * Whole + Crotchet)]      // a weak crotchet
    [InlineData(3 * Whole + 3 * Crotchet)]
    public void Off_the_bar_s_middle_this_rule_licenses_nothing(long start)
        => Assert.False(Figure(start, Minim, -2, -1));
}

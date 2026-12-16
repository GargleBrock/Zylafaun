using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;

namespace Zylafaun.Tests;

/// <summary>
/// Percussion-line lattice arithmetic: value representability per meter grid,
/// written-value selection (largest single value within duration and measure),
/// and greedy rest decomposition split at barlines.
/// </summary>
public class RhythmNotationMathTests
{
    private static readonly TimeSignature FourFour = new(4, 4);
    private static readonly TimeSignature SixEight = new(6, 8);

    [Fact]
    public void PositionsPerWholeNote_BinaryGrid()
    {
        // 4/4 with 8 positions per measure: one measure = one whole = 8 positions.
        Assert.Equal(8, RhythmNotationMath.PositionsPerWholeNote(FourFour, 8));

        // 6/8 with 12 positions per measure: measure = 3/4 whole → 16 per whole.
        Assert.Equal(16, RhythmNotationMath.PositionsPerWholeNote(SixEight, 12));
    }

    [Fact]
    public void DurationPositions_PlainAndDotted()
    {
        // 4/4, 8-position grid (grid unit = eighth).
        Assert.Equal(8, RhythmNotationMath.DurationPositions(FourFour, 8, 1, 0));   // whole
        Assert.Equal(2, RhythmNotationMath.DurationPositions(FourFour, 8, 4, 0));   // quarter
        Assert.Equal(3, RhythmNotationMath.DurationPositions(FourFour, 8, 4, 1));   // dotted quarter
        Assert.Null(RhythmNotationMath.DurationPositions(FourFour, 8, 16, 0));      // 16th: below grid
        Assert.Null(RhythmNotationMath.DurationPositions(FourFour, 8, 8, 1));       // dotted 8th: 1.5 positions
    }

    /// <summary>
    /// The second dot adds a quarter of the plain value, so a double dot needs a grid
    /// twice as fine as a single dot does on the same value.
    /// </summary>
    [Fact]
    public void DurationPositions_DoubleDotted()
    {
        // 4/4, 8-position grid (eighth): a whole is 8 positions, so 8 + 4 + 2 = 14.
        Assert.Equal(14, RhythmNotationMath.DurationPositions(FourFour, 8, 1, 2));
        // A quarter is 2 positions there — halving it twice misses the lattice.
        Assert.Null(RhythmNotationMath.DurationPositions(FourFour, 8, 4, 2));
        // On a 16-position grid (sixteenth) a quarter is 4 positions: 4 + 2 + 1 = 7.
        Assert.Equal(4, RhythmNotationMath.DurationPositions(FourFour, 16, 4, 0));
        Assert.Equal(6, RhythmNotationMath.DurationPositions(FourFour, 16, 4, 1));
        Assert.Equal(7, RhythmNotationMath.DurationPositions(FourFour, 16, 4, 2));

        // Out-of-range counts are refused rather than clamped.
        Assert.Null(RhythmNotationMath.DurationPositions(FourFour, 16, 4, 3));
        Assert.Null(RhythmNotationMath.DurationPositions(FourFour, 16, 4, -1));
    }

    [Fact]
    public void LargestValueWithin_PrefersDottedWhenItFits()
    {
        // Cap of 3 positions on the eighth grid: dotted quarter (3) beats quarter (2).
        var value = RhythmNotationMath.LargestValueWithin(FourFour, 8, 3);
        Assert.Equal((4, 1, 3), (value!.Value.Denominator, value.Value.Dots, value.Value.Positions));
    }

    /// <summary>
    /// Where two spellings come out the same length, the one with fewer dots wins — a
    /// plain value must never be written as a double-dotted shorter one.
    /// </summary>
    [Fact]
    public void RepresentableValues_PrefersFewerDotsAtEqualLength()
    {
        foreach (var group in RhythmNotationMath.RepresentableValues(FourFour, 32).GroupBy(v => v.Positions))
        {
            var inOrder = group.ToList();
            Assert.Equal(inOrder.OrderBy(v => v.Dots).ToList(), inOrder);
        }

        // And the whole list stays sorted longest-first.
        var all = RhythmNotationMath.RepresentableValues(FourFour, 32);
        for (int i = 1; i < all.Length; i++)
            Assert.True(all[i - 1].Positions >= all[i].Positions);
    }

    [Fact]
    public void BuildSymbols_AttackWithoutWrittenDuration_FillsGap()
    {
        // Attacks at 0 and 4 on the eighth grid: two half notes, no rests.
        var levels = new int[8];
        levels[0] = 8;
        levels[4] = 6;

        var symbols = RhythmNotationMath.BuildSymbols(FourFour, 8, levels, null);

        Assert.Equal(2, symbols.Count);
        Assert.All(symbols, s => Assert.False(s.IsRest));
        Assert.Equal(2, symbols[0].Denominator);
        Assert.Equal(2, symbols[1].Denominator);
    }

    [Fact]
    public void BuildSymbols_WrittenDuration_EmitsRestRemainder()
    {
        // Quarter written at 0, next attack at 4: quarter note + quarter rest + half note.
        var levels = new int[8];
        levels[0] = 8;
        levels[4] = 6;
        var durations = new int?[8];
        durations[0] = 2;

        var symbols = RhythmNotationMath.BuildSymbols(FourFour, 8, levels, durations);

        Assert.Equal(3, symbols.Count);
        Assert.False(symbols[0].IsRest);
        Assert.Equal(4, symbols[0].Denominator);
        Assert.True(symbols[1].IsRest);
        Assert.Equal(4, symbols[1].Denominator);
        Assert.False(symbols[2].IsRest);
    }

    [Fact]
    public void BuildSymbols_LeadingSilence_BecomesRests()
    {
        var levels = new int[8];
        levels[2] = 5; // attack on beat 2 of 4/4 (eighth grid)

        var symbols = RhythmNotationMath.BuildSymbols(FourFour, 8, levels, null);

        Assert.True(symbols[0].IsRest);
        Assert.Equal(4, symbols[0].Denominator); // quarter rest fills positions 0-1
        Assert.False(symbols[1].IsRest);
    }

    [Fact]
    public void BuildSymbols_ValueAndRestsSplitAtBarline()
    {
        // 2 bars of 4/4, quarter grid (4/measure). One attack on beat 4 of bar 1,
        // nothing afterwards: the shown value cannot cross the barline, so it is a
        // quarter; bar 2 is a whole rest (not one five-quarter symbol).
        var levels = new int[8];
        levels[3] = 4;

        var symbols = RhythmNotationMath.BuildSymbols(FourFour, 4, levels, null);

        var attack = symbols.Single(s => !s.IsRest);
        Assert.Equal(4, attack.Denominator);            // clamped at the barline
        var barTwoRest = symbols.Last();
        Assert.True(barTwoRest.IsRest);
        Assert.Equal(1, barTwoRest.Denominator);        // whole rest fills bar 2
        Assert.Equal(4, barTwoRest.StartPosition);
    }

    [Fact]
    public void BuildSymbols_TripletGrid_UsesFillerForResidue()
    {
        // 4/4 with 12 positions (triplet subdivision: 3 per beat). One position =
        // 1/12 whole — representable values are only whole (12), half (6), dotted
        // half (9), quarter (3), dotted whole (18). An attack lasting 1 position has
        // no single-value spelling → filler, not a crash.
        var levels = new int[12];
        levels[0] = 8;
        levels[1] = 4;

        var symbols = RhythmNotationMath.BuildSymbols(FourFour, 12, levels, null);

        Assert.True(symbols[0].IsFiller);
        Assert.False(symbols[0].IsRest);
        Assert.Equal(8, symbols[0].Level);
    }
}

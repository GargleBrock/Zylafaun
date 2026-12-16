using System.Linq;
using Xunit;
using Zylafaun.Services.Chords;

namespace Zylafaun.Tests;

/// <summary>
/// The inversions on number keys 1 to 7 (his instruction 2026-08-15), in the order of the
/// table he sent: a triad's three positions, then a seventh chord's four.
/// </summary>
public class ChordInversionKeysTests
{
    private static int[] Triad => ChordSuperposition.BuildPitches(60, new[] { TriadQuality.Major }).ToArray();

    private static int[] Seventh => ChordSuperposition
        .BuildPitches(60, new[] { TriadQuality.Major, TriadQuality.Minor }).ToArray();   // C E G B

    /// <summary>Keys 1 to 3 give the triad the three positions of his table.</summary>
    [Theory]
    [InlineData(1, 60, 64, 67)]   // C E G
    [InlineData(2, 64, 67, 72)]   // E G C
    [InlineData(3, 67, 72, 76)]   // G C E
    public void TriadPositionsAreOnKeysOneToThree(int key, int a, int b, int c)
    {
        var inverted = ChordInversionKeys.TryInvert(Triad, key, out _);
        Assert.Equal(new[] { a, b, c }, inverted!.ToArray());
    }

    /// <summary>Keys 4 to 7 give the seventh chord its four, Cmaj7 through Cmaj7/B.</summary>
    [Theory]
    [InlineData(4, 60, 64, 67, 71)]   // C E G B
    [InlineData(5, 64, 67, 71, 72)]   // E G B C
    [InlineData(6, 67, 71, 72, 76)]   // G B C E
    [InlineData(7, 71, 72, 76, 79)]   // B C E G
    public void SeventhPositionsAreOnKeysFourToSeven(int key, int a, int b, int c, int d)
    {
        var inverted = ChordInversionKeys.TryInvert(Seventh, key, out _);
        Assert.Equal(new[] { a, b, c, d }, inverted!.ToArray());
    }

    /// <summary>
    /// A key that does not fit the chord in hand does NOTHING and says why. Pressing 5 on
    /// a triad would be asking for a seventh chord's first inversion, and which seventh to
    /// add is the quality keys' business, not an inversion key's.
    /// </summary>
    [Fact]
    public void AKeyThatDoesNotFitTheChordChangesNothingAndSaysWhy()
    {
        Assert.Null(ChordInversionKeys.TryInvert(Triad, 5, out string reason));
        Assert.Contains("3 notes", reason);
        Assert.Contains("needs 4", reason);

        Assert.Null(ChordInversionKeys.TryInvert(Seventh, 2, out reason));
        Assert.Contains("4 notes", reason);
    }

    /// <summary>
    /// His limit — inversions are for the standard triads and seventh chords only, so a
    /// ninth or larger stack has no inversion key at all.
    /// </summary>
    [Fact]
    public void LargerStacksHaveNoInversionKey()
    {
        var ninth = ChordSuperposition
            .BuildPitches(60, new[] { TriadQuality.Major, TriadQuality.Minor, TriadQuality.Minor }).ToArray();

        for (int key = 1; key <= 7; key++)
            Assert.Null(ChordInversionKeys.TryInvert(ninth, key, out _));
    }

    [Fact]
    public void KeysEightNineAndZeroCarryNoInversion()
    {
        Assert.Null(ChordInversionKeys.For(8));
        Assert.Null(ChordInversionKeys.For(9));
        Assert.Null(ChordInversionKeys.For(0));
        Assert.Equal(7, ChordInversionKeys.All.Count);
    }
}

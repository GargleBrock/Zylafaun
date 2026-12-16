using Zylafaun.Models;
using Zylafaun.Views.Controls;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// The written-piece decomposition behind the rhythm palette button (D276 first
/// amendment): a duration that is one writable value is one piece; one that is not
/// splits into tied pieces at the strongest boundary; nothing written crosses a
/// barline. Pure arithmetic, so it is driven directly.
/// </summary>
public class RhythmAssetStripTests
{
    private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const ulong Eighth = W / 8;

    // One 4/4 measure on an eighth lattice, the Charleston's frame.
    private const ulong Measure = W;

    [Fact]
    public void WritableDuration_IsOnePiece()
    {
        // The Charleston's first attack: three eighths = one dotted quarter.
        var pieces = RhythmAssetStrip.DecomposePieces(0, 3 * Eighth, Measure, Eighth);

        var piece = Assert.Single(pieces);
        Assert.Equal((4, 1), (piece.Denominator, piece.Dots));
    }

    [Fact]
    public void CharlestonSecondAttack_IsEighthTiedToHalf_SplitAtBeatThree()
    {
        // From the and-of-2 to the bar's end: five eighths. Practice writes an
        // eighth up to beat 3 and a half from there - never a rounded-down half.
        var pieces = RhythmAssetStrip.DecomposePieces(3 * Eighth, 5 * Eighth, Measure, Eighth);

        Assert.Equal(2, pieces.Count);
        Assert.Equal((8, 0), (pieces[0].Denominator, pieces[0].Dots));
        Assert.Equal((2, 0), (pieces[1].Denominator, pieces[1].Dots));
    }

    [Fact]
    public void WritableDuration_CrossingABarline_TiesAtTheBarline()
    {
        // Son Clave 3-2's third stroke: four eighths from position 6, over the
        // barline at 8 - quarter tied to quarter, never one half across the bar.
        var pieces = RhythmAssetStrip.DecomposePieces(6 * Eighth, 4 * Eighth, Measure, Eighth);

        Assert.Equal(2, pieces.Count);
        Assert.Equal((4, 0), (pieces[0].Denominator, pieces[0].Dots));
        Assert.Equal((4, 0), (pieces[1].Denominator, pieces[1].Dots));
    }

    [Fact]
    public void PieceLengths_AlwaysSumToTheDuration()
    {
        // Every start/length pair on a 16-position lattice adds up - no time is
        // lost anywhere a lattice boundary exists to split at.
        ulong sixteenth = W / 16;
        for (ulong start = 0; start < 16; start++)
        {
            for (ulong length = 1; length <= 32 - start; length++)
            {
                var pieces = RhythmAssetStrip.DecomposePieces(
                    start * sixteenth, length * sixteenth, Measure, sixteenth);

                ulong sum = 0;
                foreach (var piece in pieces) sum += piece.Chronons;
                Assert.Equal(length * sixteenth, sum);
            }
        }
    }

    [Fact]
    public void TupletDuration_WithNoBoundaryInside_RoundsDown()
    {
        // A third of a quarter (a triplet eighth) is no writable value and holds
        // no lattice boundary when the lattice IS thirds: the round-down keeps
        // the pre-amendment behavior rather than recursing forever.
        ulong tripletEighth = W / 12;
        var pieces = RhythmAssetStrip.DecomposePieces(0, tripletEighth, Measure, tripletEighth);

        var piece = Assert.Single(pieces);
        Assert.Equal((16, 0), (piece.Denominator, piece.Dots));
    }
}

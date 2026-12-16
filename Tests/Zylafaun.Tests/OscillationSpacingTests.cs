using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Grammar;

namespace Zylafaun.Tests;

/// <summary>
/// D502 second amendment (his words 2026-11-15: "oscillations in a voice should be penalized if
/// there are oscillations in its past measure"): a word that makes an oscillation of four notes
/// or more beginning within eight notes after an earlier one in its phrase is penalized.
/// </summary>
public class OscillationSpacingTests
{
    [Fact]
    public void AnOscillationSoonAfterAnother_Crowds()
    {
        // 2 1 2 1 (an oscillation), then 3 4, then the word 5 4 5 4: it starts two notes after.
        Assert.True(OscillationSpacing.Crowds(new[] { 2, 1, 2, 1, 3, 4 }, new[] { 5, 4, 5 }));
        // Two oscillations inside one word count too.
        Assert.True(OscillationSpacing.Crowds(null, new[] { 2, 1, 2, 1, 3, 4, 3, 4 }));
    }

    [Fact]
    public void AnOscillationFarFromTheLast_OrWithNoneBefore_DoesNotCrowd()
    {
        // Nine plain notes between: past the eight-note window.
        Assert.False(OscillationSpacing.Crowds(new[] { 2, 1, 2, 1, 3, 4, 5, 6, 7, 6, 5, 4, 3 }, new[] { 2, 3, 2, 3 }));
        // No oscillation before.
        Assert.False(OscillationSpacing.Crowds(new[] { 0, 1, 2, 3 }, new[] { 4, 3, 4, 3 }));
    }

    [Fact]
    public void ANeighbourNote_IsNotAnOscillationForThisRule()
        // a b a (three notes) after an oscillation: not four notes, not penalized.
        => Assert.False(OscillationSpacing.Crowds(new[] { 2, 1, 2, 1, 3 }, new[] { 4, 3, 5 }));

    [Fact]
    public void AWordThatOnlyContinuesAnOscillationAlreadyMade_DoesNotCrowd()
        // The preceding notes already hold 2 1 2 1 2 1 and a 3 4 3 4 before it; the word adds
        // one more note to the second: not a new oscillation of the word's making.
        => Assert.False(OscillationSpacing.Crowds(new[] { 2, 1, 2, 1, 5, 3, 4, 3, 4 }, new[] { 3 }));
}

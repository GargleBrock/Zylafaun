using System;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Contrafactum;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests;

public class ContrafactumRhythmBorrowerTests
{
    // ── Partition tests ────────────────────────────────────────────────────

    [Theory]
    [InlineData(0, new int[0])]
    [InlineData(1, new int[0])]
    [InlineData(2, new[] { 2 })]
    [InlineData(3, new[] { 3 })]
    [InlineData(4, new[] { 2, 2 })]
    [InlineData(5, new[] { 3, 2 })]
    [InlineData(6, new[] { 2, 2, 2 })]
    [InlineData(7, new[] { 3, 2, 2 })]
    [InlineData(8, new[] { 2, 2, 2, 2 })]
    [InlineData(9, new[] { 3, 2, 2, 2 })]
    [InlineData(10, new[] { 2, 2, 2, 2, 2 })]
    [InlineData(11, new[] { 3, 2, 2, 2, 2 })]
    [InlineData(12, new[] { 2, 2, 2, 2, 2, 2 })]
    public void ComputePartition_MatchesCanonicalDecomposition(int n, int[] expected)
    {
        Assert.Equal(expected, ContrafactumRhythmBorrower.ComputePartition(n));
    }

    [Theory]
    [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)]
    [InlineData(10)] [InlineData(11)] [InlineData(12)] [InlineData(20)]
    public void ComputePartition_SumsToInput(int n)
    {
        int sum = 0;
        foreach (var p in ContrafactumRhythmBorrower.ComputePartition(n))
            sum += p;
        Assert.Equal(n, sum);
    }

    [Theory]
    [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)]
    [InlineData(10)] [InlineData(11)] [InlineData(20)] [InlineData(50)]
    public void ComputePartition_OnlyTwosAndThrees(int n)
    {
        foreach (var p in ContrafactumRhythmBorrower.ComputePartition(n))
            Assert.True(p == 2 || p == 3, $"Partition element {p} for n={n} must be 2 or 3.");
    }

    // ── Borrower behavior tests ────────────────────────────────────────────

    [Fact]
    public void ApplyToFlags_IntensityZero_ReturnsInputUnchanged()
    {
        var degrees = ImmutableArray.Create(0, 1, 2, 3, 4);
        var baseFlags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var result = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, mode: 1, intensity: 0.0, new Random(0));

        Assert.Equal(baseFlags, result);
    }

    [Fact]
    public void ApplyToFlags_SingleNote_ReturnsInputUnchanged()
    {
        var degrees = ImmutableArray.Create(0);
        var baseFlags = ImmutableArray.Create(ChantNoteFlags.StartOfWord | ChantNoteFlags.CadenceFinal);

        var result = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, mode: 1, intensity: 1.0, new Random(0));

        Assert.Equal(baseFlags, result);
    }

    [Fact]
    public void ApplyToFlags_NeverImportsCadenceClaims()
    {
        // Even with intensity=1 and a multi-fragment word, no fragment should
        // import structural-position flags (cadence claims, phrase/word boundary
        // starts) from its corpus match.
        var degrees = ImmutableArray.Create(0, 2, 4, 2, 0, 2);
        var baseFlags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var result = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, mode: 1, intensity: 1.0, new Random(42));

        // Cadence claims in the result must match the baseline (one CadenceFinal at the last note).
        for (int i = 0; i < result.Length - 1; i++)
        {
            Assert.Equal(ChantNoteFlags.None,
                result[i] & (ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
                            | ChantNoteFlags.CadenceInternal | ChantNoteFlags.CadenceTenor));
        }
        // Last note keeps its baseline CadenceFinal.
        Assert.Equal(ChantNoteFlags.CadenceFinal,
            result[^1] & ChantNoteFlags.CadenceFinal);
    }

    [Fact]
    public void ApplyToFlags_NeverImportsPhraseOrWordStart()
    {
        var degrees = ImmutableArray.Create(0, 2, 4, 2, 0);
        var baseFlags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);

        var result = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, mode: 1, intensity: 1.0, new Random(7));

        // Only note 0 should be StartOfWord; no later note may be promoted by the borrow.
        for (int i = 1; i < result.Length; i++)
        {
            Assert.Equal(ChantNoteFlags.None, result[i] & ChantNoteFlags.StartOfWord);
            Assert.Equal(ChantNoteFlags.None, result[i] & ChantNoteFlags.StartOfPhrase);
        }
    }

    [Fact]
    public void ApplyToFlags_DegreesAndLengthPreserved()
    {
        var degrees = ImmutableArray.Create(0, 1, 2, 3, 4, 5);
        var baseFlags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord,
            ChantNoteFlags.None,
            ChantNoteFlags.None,
            ChantNoteFlags.None,
            ChantNoteFlags.None,
            ChantNoteFlags.CadenceFinal);

        var result = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, mode: 1, intensity: 1.0, new Random(99));

        Assert.Equal(baseFlags.Length, result.Length);
    }

    [Fact]
    public void ApplyToFlags_AbsentCorpusMatches_FallsBackToRandomWindow()
    {
        // Pitches that appear in no corpus chant: the exact-pitch lookup misses on
        // every fragment, so the borrow falls back to a random same-length window in
        // the mode. It no longer leaves the word untouched — contrafactum just needs
        // a fresh rhythm/accent pattern, not a pitch twin.
        var degrees = ImmutableArray.Create(99, 98, 97, 96);
        var baseFlags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord,
            ChantNoteFlags.None,
            ChantNoteFlags.None,
            ChantNoteFlags.CadenceFinal);

        var result = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, mode: 1, intensity: 1.0, new Random(0));

        Assert.Equal(baseFlags.Length, result.Length);
        Assert.NotEqual(baseFlags, result);            // the fallback imported a fresh pattern

        // Structural-position marks are still never imported, regardless of source.
        Assert.Equal(ChantNoteFlags.CadenceFinal, result[^1] & ChantNoteFlags.CadenceFinal);
        for (int i = 1; i < result.Length; i++)
        {
            Assert.Equal(ChantNoteFlags.None, result[i] & ChantNoteFlags.StartOfWord);
            Assert.Equal(ChantNoteFlags.None, result[i] & ChantNoteFlags.StartOfPhrase);
        }
    }
}

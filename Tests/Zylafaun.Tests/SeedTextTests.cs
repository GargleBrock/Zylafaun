using Xunit;
using Zylafaun.Services;

namespace Zylafaun.Tests;

/// <summary>
/// Pins the seed-text translation (user request 2026-07-11): literal numbers
/// pass through untouched, phrases hash deterministically (FNV-1a 64 over the
/// normalized text), blank text resolves to nothing. The golden-value test is
/// the seed-reproducibility pin — if it fails, the algorithm changed and every
/// phrase would silently re-seed.
/// </summary>
public class SeedTextTests
{
    [Theory]
    [InlineData("12345", 12345L)]
    [InlineData("  12345  ", 12345L)]
    [InlineData("-7", -7L)]
    [InlineData("0", 0L)]
    [InlineData("9223372036854775807", long.MaxValue)]
    public void LiteralNumbers_PassThroughExactly(string text, long expected)
    {
        var r = SeedText.Resolve(text);
        Assert.False(r.IsEmpty);
        Assert.False(r.FromText);
        Assert.Equal(expected, r.Seed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void BlankText_ResolvesToNothing(string? text)
    {
        var r = SeedText.Resolve(text);
        Assert.True(r.IsEmpty);
    }

    [Fact]
    public void Phrase_HashesToThePinnedGoldenValue()
    {
        // FNV-1a 64 of "kyrie eleison" (already normalized). Computed
        // independently of SeedText; a change here means every phrase seed in
        // the world just changed — do not update this constant, fix the code.
        var r = SeedText.Resolve("kyrie eleison");
        Assert.False(r.IsEmpty);
        Assert.True(r.FromText);
        Assert.Equal(-6505097707871028158L, r.Seed);
    }

    [Theory]
    [InlineData("kyrie eleison")]
    [InlineData("Kyrie Eleison")]
    [InlineData("KYRIE  ELEISON")]
    [InlineData("  kyrie \t eleison  ")]
    public void CaseAndWhitespace_AreForgiven(string variant)
    {
        // All variants normalize to "kyrie eleison" and share its seed.
        Assert.Equal(-6505097707871028158L, SeedText.Resolve(variant).Seed);
    }

    [Fact]
    public void DifferentPhrases_GetDifferentSeeds()
    {
        Assert.NotEqual(
            SeedText.Resolve("kyrie eleison").Seed,
            SeedText.Resolve("dorian test one").Seed);
        // And the second phrase's own golden pin.
        Assert.Equal(530441706023555658L, SeedText.Resolve("dorian test one").Seed);
    }

    [Fact]
    public void NumberLikeButNotParseable_IsHashedNotRejected()
    {
        // Grouped digits, decimals, and stray signs are not literal longs;
        // they translate like any other text instead of blocking the compose.
        Assert.True(SeedText.Resolve("12,345").FromText);
        Assert.True(SeedText.Resolve("3.14").FromText);
        Assert.True(SeedText.Resolve("42 is the answer").FromText);
    }

    [Fact]
    public void Resolve_IsDeterministic()
    {
        Assert.Equal(
            SeedText.Resolve("veni creator spiritus").Seed,
            SeedText.Resolve("veni creator spiritus").Seed);
    }
}

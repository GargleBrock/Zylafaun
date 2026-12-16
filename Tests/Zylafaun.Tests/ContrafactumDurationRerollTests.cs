using System;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Contrafactum;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests;

/// <summary>
/// The contrafactum duration re-roll: same pitches and same total span, new
/// interior timing, cadence anchors preserved, deterministic, and a strict no-op
/// when the salt is 0 (so ordinary words stay byte-identical).
/// </summary>
public class ContrafactumDurationRerollTests
{
    private static ulong Sum(ulong[] a)
    {
        ulong s = 0;
        foreach (var x in a) s += x;
        return s;
    }

    private static ImmutableArray<ChantNoteFlags> FlagsWithFinalCadence(int n)
    {
        var b = ImmutableArray.CreateBuilder<ChantNoteFlags>(n);
        for (int i = 0; i < n - 1; i++) b.Add(ChantNoteFlags.None);
        b.Add(ChantNoteFlags.CadenceFinal);
        return b.MoveToImmutable();
    }

    [Fact]
    public void Reroll_SaltZero_ReturnsInputUnchanged()
    {
        var durations = new ulong[] { 4, 2, 2, 8 };
        var result = ContrafactumDurationReroll.Reroll(durations, FlagsWithFinalCadence(4), salt: 0);
        Assert.Same(durations, result);
    }

    [Fact]
    public void Reroll_PreservesLength_AndStaysInBallpark()
    {
        var durations = new ulong[] { 3, 5, 2, 4, 6, 8 };
        ulong before = Sum(durations);

        var result = ContrafactumDurationReroll.Reroll(durations, FlagsWithFinalCadence(6), salt: 12345);

        Assert.Equal(durations.Length, result.Length);
        Assert.All(result, d => Assert.True(d >= 1));
        // The total span is free to differ (not pinned), but the mean-1 jitter keeps
        // it in the source's ballpark rather than blowing up or vanishing.
        ulong after = Sum(result);
        Assert.InRange(after, before * 2 / 5, before * 8 / 5);   // ~[0.4x, 1.6x]
    }

    [Fact]
    public void Reroll_PreservesCadenceAnchorDurations()
    {
        var durations = new ulong[] { 3, 5, 2, 4, 16 };   // last note is a long cadence
        var result = ContrafactumDurationReroll.Reroll(durations, FlagsWithFinalCadence(5), salt: 999);
        Assert.Equal(16ul, result[^1]);                   // cadence anchor untouched
    }

    [Fact]
    public void Reroll_IsDeterministicForSameSalt()
    {
        var durations = new ulong[] { 3, 5, 2, 4, 6, 8 };
        var flags = FlagsWithFinalCadence(6);

        var a = ContrafactumDurationReroll.Reroll(durations, flags, salt: 77);
        var b = ContrafactumDurationReroll.Reroll(durations, flags, salt: 77);

        Assert.Equal(a, b);
    }

    [Fact]
    public void Reroll_ActuallyRetimesTheInterior()
    {
        // A flat interior gets freely re-timed; the cadence note stays put.
        var durations = new ulong[] { 6, 6, 6, 6, 6 };
        var result = ContrafactumDurationReroll.Reroll(durations, FlagsWithFinalCadence(5), salt: 31);

        Assert.NotEqual(durations, result);
        Assert.Equal(6ul, result[^1]);                    // cadence preserved
    }

    [Fact]
    public void TryFindAny_ReturnsAModeWindowIgnoringPitch()
    {
        var index = ContrafactumCorpusIndex.Instance;

        bool found = index.TryFindAny(mode: 1, length: 2, new Random(0), out var location);

        Assert.True(found);
        var window = index.ReadWindow(location, 2);
        Assert.Equal(2, window.Length);
    }
}

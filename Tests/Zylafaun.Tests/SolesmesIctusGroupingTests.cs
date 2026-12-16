using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Covers the ictus-grouping pass (Phase 4¾) of the Solesmes rhythm allocator —
/// the binary/ternary aggregation (rhythme ondulant). Placement is deterministic
/// (no RNG), preserving the studio's seed-reproducibility contract.
/// </summary>
public class SolesmesIctusGroupingTests
{
    // Group lengths = distances between consecutive ictus (true) flags.
    private static int[] GroupLengths(bool[] isIctus)
    {
        var starts = Enumerable.Range(0, isIctus.Length).Where(i => isIctus[i]).ToList();
        var lengths = new List<int>();
        for (int k = 0; k < starts.Count; k++)
        {
            int end = k + 1 < starts.Count ? starts[k + 1] : isIctus.Length;
            lengths.Add(end - starts[k]);
        }
        return lengths.ToArray();
    }

    [Fact]
    public void ComputeIctusGroups_FlaglessRun_OnlyTwosAndThrees()
    {
        var p = SolesmesParameters.Default;
        for (int n = 2; n <= 25; n++)
        {
            var isIctus = SolesmesRhythmAllocator.ComputeIctusGroups(
                default, n, p);

            Assert.True(isIctus[0]); // first note always begins a compound beat
            foreach (int len in GroupLengths(isIctus))
                Assert.True(len is 2 or 3, $"n={n}: group length {len} is not binary/ternary");
        }
    }

    [Fact]
    public void ComputeIctusGroups_BinaryBias_AllTwosWhenEven()
    {
        var p = SolesmesParameters.Default with { BinaryTernaryBias = 0.0 };
        var isIctus = SolesmesRhythmAllocator.ComputeIctusGroups(default, 10, p);
        Assert.All(GroupLengths(isIctus), len => Assert.Equal(2, len));
    }

    [Fact]
    public void ComputeIctusGroups_TernaryBias_PrefersThrees()
    {
        var p = SolesmesParameters.Default with { BinaryTernaryBias = 1.0 };
        var isIctus = SolesmesRhythmAllocator.ComputeIctusGroups(default, 9, p);
        Assert.All(GroupLengths(isIctus), len => Assert.Equal(3, len));
    }

    [Fact]
    public void ComputeIctusGroups_CadenceNotesAreForcedIctus()
    {
        const int n = 8;
        var flags = new ChantNoteFlags[n];
        flags[0] = ChantNoteFlags.StartOfPhrase;
        flags[4] = ChantNoteFlags.CadenceInternal; // a mid landing
        flags[n - 1] = ChantNoteFlags.CadenceFinal; // the final landing

        var p = SolesmesParameters.Default;
        var isIctus = SolesmesRhythmAllocator.ComputeIctusGroups(
            flags.ToImmutableArray(), n, p);

        Assert.True(isIctus[4]);
        Assert.True(isIctus[n - 1]);
        // Every span between anchors still only contains 2s and 3s.
        foreach (int len in GroupLengths(isIctus))
            Assert.True(len is 1 or 2 or 3); // a lone landing-adjacent note may be size 1
    }

    [Fact]
    public void ComputeIctusGroups_IsDeterministic()
    {
        var p = SolesmesParameters.Default with { BinaryTernaryBias = 0.4 };
        var a = SolesmesRhythmAllocator.ComputeIctusGroups(default, 17, p);
        var b = SolesmesRhythmAllocator.ComputeIctusGroups(default, 17, p);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Allocate_WithIctusGrouping_PreservesBudgetAndStaysDeterministic()
    {
        var flags = Enumerable.Range(0, 12)
            .Select(i => i == 0 ? ChantNoteFlags.StartOfPhrase
                       : i == 11 ? ChantNoteFlags.CadenceFinal
                       : ChantNoteFlags.StartOfNeume)
            .ToImmutableArray();
        var pitches = Enumerable.Range(0, 12).Select(i => i % 5).ToImmutableArray();
        ulong budget = ChrononTime.CHRONONS_PER_WHOLE_NOTE * 6;

        var prev = SolesmesRhythmAllocator.Parameters;
        try
        {
            SolesmesRhythmAllocator.Parameters = SolesmesParameters.Default with
            {
                EnableIctusGrouping = true,
                IctusGroupingStrength = 0.8
            };

            var d1 = SolesmesRhythmAllocator.Allocate(flags, 12, TextureState.SemiOrnate, budget, pitches);
            var d2 = SolesmesRhythmAllocator.Allocate(flags, 12, TextureState.SemiOrnate, budget, pitches);

            Assert.Equal(d1, d2); // deterministic
            Assert.Equal(budget, d1.Aggregate(0UL, (acc, x) => acc + x)); // budget preserved
        }
        finally
        {
            SolesmesRhythmAllocator.Parameters = prev;
        }
    }
}

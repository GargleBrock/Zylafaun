using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Covers the Semiological (Cardine) rhythm allocator: the third pluggable timing
/// function over the regime-blind skeleton. Asserts the regime is genuinely
/// distinct (it was previously aliased to the PseudoMetric allocator), that its
/// signature behaviour — a flat currens core that broadens only into the cadence
/// approach — holds, and that it is deterministic and budget-exact.
/// </summary>
public class SemiologicalRhythmAllocatorTests : IDisposable
{
    private const ulong Budget = ChrononTime.CHRONONS_PER_WHOLE_NOTE * 2;

    // SemiologicalRhythmAllocator.Parameters is a static mutable global, shared
    // across the parallel test run. Be a good steward: save the caller's value,
    // pin a known default for these tests, and restore on dispose.
    private readonly SemiologicalParameters _saved;

    public SemiologicalRhythmAllocatorTests()
    {
        _saved = SemiologicalRhythmAllocator.Parameters;
        SemiologicalRhythmAllocator.Parameters = SemiologicalParameters.Default;
    }

    public void Dispose()
    {
        SemiologicalRhythmAllocator.Parameters = _saved;
    }

    /// <summary>A recitation-like skeleton: a flat syllabic core ending in a final cadence.</summary>
    private static ImmutableArray<ChantNoteFlags> RecitationFlags() => ImmutableArray.Create(
        ChantNoteFlags.StartOfPhrase | ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfSyllable,
        ChantNoteFlags.StartOfSyllable,
        ChantNoteFlags.StartOfSyllable,
        ChantNoteFlags.StartOfSyllable,
        ChantNoteFlags.StartOfSyllable,
        ChantNoteFlags.StartOfSyllable,
        ChantNoteFlags.StartOfSyllable | ChantNoteFlags.CadenceFinal);

    [Fact]
    public void Allocate_SumsToBudget()
    {
        var flags = RecitationFlags();
        var d = SemiologicalRhythmAllocator.Allocate(flags, flags.Length, TextureState.SemiOrnate, Budget);

        Assert.Equal(flags.Length, d.Length);
        Assert.Equal(Budget, d.Aggregate(0UL, (a, b) => a + b));
    }

    [Fact]
    public void Allocate_IsDeterministic()
    {
        var flags = RecitationFlags();
        var a = SemiologicalRhythmAllocator.Allocate(flags, flags.Length, TextureState.SemiOrnate, Budget);
        var b = SemiologicalRhythmAllocator.Allocate(flags, flags.Length, TextureState.SemiOrnate, Budget);

        Assert.Equal(a, b);
    }

    [Fact]
    public void Core_NoFlags_IsFlatCurrens()
    {
        // With no structural flags the recitation core is perfectly even — the
        // undifferentiated currens, with no boundary lift.
        var w = SemiologicalRhythmAllocator.ComputeWeights(default, 6, TextureState.SemiOrnate);

        Assert.Equal(6, w.Length);
        Assert.All(w, v => Assert.Equal(w[0], v, 6));
    }

    [Fact]
    public void Cadence_BroadensOnlyTheApproach()
    {
        var flags = RecitationFlags();
        var d = SemiologicalRhythmAllocator.Allocate(flags, flags.Length, TextureState.SemiOrnate, Budget);

        // The default approach window is 3, so notes 0..3 are pure core and notes
        // 4,5 are the approach ramping into the final at index 6.
        // Core notes (outside the window) are flat.
        Assert.Equal(d[0], d[1]);
        Assert.Equal(d[1], d[2]);

        // The cadence final is the longest note — the injected arrival.
        Assert.True(d[6] > d[0], "Cadence final must broaden above the currens core.");

        // The approach note immediately before the final is broadened above the
        // flat core but stays below the final (a rising ramp).
        Assert.True(d[5] > d[0], "Approach note must broaden above the core.");
        Assert.True(d[5] < d[6], "Approach must rise into, not exceed, the final.");
    }

    [Fact]
    public void Recitative_IsFlatterThanSemiOrnate()
    {
        var flags = RecitationFlags();
        var recit = SemiologicalRhythmAllocator.Allocate(flags, flags.Length, TextureState.Recitative, Budget);
        var semi = SemiologicalRhythmAllocator.Allocate(flags, flags.Length, TextureState.SemiOrnate, Budget);

        // Recitative damps the cadence-approach broadening, so the final-to-core
        // contrast is smaller than under SemiOrnate.
        double recitRatio = (double)recit[6] / recit[0];
        double semiRatio = (double)semi[6] / semi[0];

        Assert.True(semiRatio > recitRatio,
            $"SemiOrnate contrast ({semiRatio:F2}) should exceed Recitative ({recitRatio:F2}).");
    }

    [Fact]
    public void Semiological_DistinctFromPseudoMetricAndSolesmes()
    {
        // The core of the audit fix: Semiological must NOT alias to PseudoMetric.
        // Same skeleton + same budget through all three regimes must yield three
        // distinct duration streams (junctions are identical; only IOIs differ).
        var flags = RecitationFlags();
        var pitches = ImmutableArray.Create(4, 4, 4, 4, 4, 3, 2); // tenor-ish recitation to finalis

        var savedMen = PseudoMetricRhythmAllocator.Parameters;
        var savedSol = SolesmesRhythmAllocator.Parameters;
        try
        {
            PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault;
            SolesmesRhythmAllocator.Parameters = SolesmesParameters.Default;

            var semi = SemiologicalRhythmAllocator.Allocate(flags, flags.Length, TextureState.SemiOrnate, Budget);
            var men = PseudoMetricRhythmAllocator.Allocate(flags, flags.Length, TextureState.SemiOrnate, Budget,
                forceProportional: false, pitches, mode: 1);
            var sol = SolesmesRhythmAllocator.Allocate(flags, flags.Length, TextureState.SemiOrnate, Budget, pitches);

            // All three preserve the budget (junction-invariant timing functions).
            Assert.Equal(Budget, semi.Aggregate(0UL, (a, b) => a + b));
            Assert.Equal(Budget, men.Aggregate(0UL, (a, b) => a + b));
            Assert.Equal(Budget, sol.Aggregate(0UL, (a, b) => a + b));

            // But the streams themselves are distinct.
            Assert.False(semi.SequenceEqual(men), "Semiological must differ from PseudoMetric.");
            Assert.False(semi.SequenceEqual(sol), "Semiological must differ from Solesmes.");
        }
        finally
        {
            PseudoMetricRhythmAllocator.Parameters = savedMen;
            SolesmesRhythmAllocator.Parameters = savedSol;
        }
    }

    [Fact]
    public void Final_MeetsCadenceMinimumFloor()
    {
        // Even on a tiny budget the final must clear the dotted-quarter floor.
        var flags = RecitationFlags();
        ulong tiny = ChrononTime.CHRONONS_PER_QUARTER_NOTE; // smaller than 7 dotted quarters
        var d = SemiologicalRhythmAllocator.Allocate(flags, flags.Length, TextureState.SemiOrnate, tiny);

        ulong dottedQuarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE + ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        Assert.True(d[6] >= dottedQuarter, "CadenceFinal must meet the dotted-quarter floor.");
    }
}

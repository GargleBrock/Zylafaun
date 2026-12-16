using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;

namespace Zylafaun.Tests;

/// <summary>
/// The tenor rhythm-ornament pass flattens the recitation core toward an even currens
/// as the slider falls from 1 (full regime differentiation) to 0 (flat), while leaving
/// cadence/junction notes fixed and preserving the core's total duration.
/// </summary>
public class TenorRhythmOrnamentTests
{
    private static ulong Sum(ulong[] d) => d.Aggregate(0UL, (a, b) => a + b);

    [Fact]
    public void StrengthOne_IsNoOp()
    {
        var durations = new ulong[] { 100, 300, 50, 200 };
        var before = (ulong[])durations.Clone();
        SchematicProcessor.ApplyTenorRhythmOrnament(durations, default, 1.0);
        Assert.Equal(before, durations);
    }

    [Fact]
    public void StrengthZero_FlattensCoreToUniform_PreservingTotal()
    {
        // Four core notes, no flags → all are "core". Total 600 / 4 = 150 each.
        var durations = new ulong[] { 100, 300, 50, 150 };
        ulong total = Sum(durations);
        SchematicProcessor.ApplyTenorRhythmOrnament(durations, default, 0.0);

        Assert.Equal(total, Sum(durations));           // total preserved
        Assert.All(durations, v => Assert.Equal(150UL, v)); // uniform core
    }

    [Fact]
    public void CadenceNotes_AreLeftFixed()
    {
        // Index 3 is a final cadence — it must not be flattened; only the 3 core
        // notes (indices 0..2) move toward their own mean.
        var durations = new ulong[] { 90, 300, 60, 999 };
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfSyllable,
            ChantNoteFlags.StartOfSyllable,
            ChantNoteFlags.StartOfSyllable,
            ChantNoteFlags.CadenceFinal);

        SchematicProcessor.ApplyTenorRhythmOrnament(durations, flags, 0.0);

        Assert.Equal(999UL, durations[3]);             // cadence untouched
        // Core (90+300+60 = 450) → 150 each, total preserved.
        Assert.Equal(150UL, durations[0]);
        Assert.Equal(150UL, durations[1]);
        Assert.Equal(150UL, durations[2]);
    }

    [Fact]
    public void PartialStrength_BlendsTowardMean()
    {
        // strength 0.5: each core note moves halfway to the mean (150).
        var durations = new ulong[] { 100, 200, 150, 150 }; // mean 150
        SchematicProcessor.ApplyTenorRhythmOrnament(durations, default, 0.5);

        // 100 → 125, 200 → 175; the last note absorbs the remainder to keep the total.
        Assert.Equal(125UL, durations[0]);
        Assert.Equal(175UL, durations[1]);
        Assert.Equal(600UL, Sum(durations));
    }
}

using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Periodicity;

namespace Zylafaun.Tests;

/// <summary>
/// The impulse-clock interference engine: union of strikes, per-onset coincidence
/// (the accent evidence), each clock's own train, and the true cycle length.
/// </summary>
public class PeriodicityRhythmTests
{
    private static ImpulseClock[] Clocks(params int[] periods) =>
        periods.Select(p => new ImpulseClock(p)).ToArray();

    [Fact]
    public void TwoAgainstThree_UnionAndCoincidence()
    {
        // Periods 2 and 3 over 12 positions.
        var p = PeriodicityRhythm.Generate(Clocks(2, 3), span: 12);

        Assert.Equal(new[] { 0, 2, 3, 4, 6, 8, 9, 10 }, p.Onsets);
        // Coincidence: both clocks land on multiples of 6 (0, 6); everywhere else one.
        Assert.Equal(new[] { 2, 1, 1, 1, 2, 1, 1, 1 }, p.Coincidence);
        Assert.Equal(6, p.CycleLength);       // lcm(2, 3)
        Assert.Equal(2, p.MaxCoincidence);
    }

    [Fact]
    public void ComponentTrains_AreEachClocksOwnStrikes()
    {
        var p = PeriodicityRhythm.Generate(Clocks(2, 3), span: 12);

        Assert.Equal(new[] { 0, 2, 4, 6, 8, 10 }, p.ClockOnsets[0]);
        Assert.Equal(new[] { 0, 3, 6, 9 }, p.ClockOnsets[1]);
    }

    [Fact]
    public void AllClocksCoincideAtPositionZero()
    {
        var p = PeriodicityRhythm.Generate(Clocks(2, 3, 5), span: 30);

        Assert.Equal(0, p.Onsets[0]);
        Assert.Equal(3, p.Coincidence[0]); // every clock strikes the downbeat
        Assert.Equal(30, p.CycleLength);   // lcm(2, 3, 5)
    }

    [Fact]
    public void SharedFactorClocks_AreRedundant_LowerCycle()
    {
        // 2 and 4 share a factor: 4's strikes are a subset of 2's on even positions.
        var p = PeriodicityRhythm.Generate(Clocks(2, 4), span: 8);

        Assert.Equal(new[] { 0, 2, 4, 6 }, p.Onsets); // 4 adds nothing new
        Assert.Equal(4, p.CycleLength);               // lcm(2, 4) = 4
    }

    [Fact]
    public void SingleClock_IsItsOwnPulse()
    {
        var p = PeriodicityRhythm.Generate(Clocks(3), span: 12);

        Assert.Equal(new[] { 0, 3, 6, 9 }, p.Onsets);
        Assert.All(p.Coincidence, c => Assert.Equal(1, c));
        Assert.Equal(3, p.CycleLength);
    }

    [Fact]
    public void EmptyClockSet_YieldsNoOnsets()
    {
        var p = PeriodicityRhythm.Generate(System.Array.Empty<ImpulseClock>(), span: 8);

        Assert.Empty(p.Onsets);
        Assert.Equal(0, p.MaxCoincidence);
    }

    // ── The silent clock: rate 0 ──

    [Fact]
    public void SilentClock_StrikesNothing_ButKeepsItsPlace()
    {
        // The middle clock is silent, so its train is empty and the other two
        // interfere exactly as they would on their own — but it is still clock 1.
        var p = PeriodicityRhythm.Generate(Clocks(2, 0, 3), span: 12);

        Assert.Equal(3, p.ClockOnsets.Count);
        Assert.Empty(p.ClockOnsets[1]);
        Assert.Equal(new[] { 0, 2, 4, 6, 8, 10 }, p.ClockOnsets[0]);
        Assert.Equal(new[] { 0, 3, 6, 9 }, p.ClockOnsets[2]);
        Assert.Equal(new[] { 0, 2, 3, 4, 6, 8, 9, 10 }, p.Onsets);
    }

    [Fact]
    public void SilentClock_LeavesTheAccentScaleToTheClocksThatStrike()
    {
        // Two striking clocks and one silent: full coincidence is 2, not 3, so the
        // onsets both clocks share still reach the top of the accent scale.
        var p = PeriodicityRhythm.Generate(Clocks(2, 3, 0), span: 12);

        Assert.Equal(2, p.MaxCoincidence);
        Assert.Equal(2, p.Coincidence[0]);
    }

    [Fact]
    public void SilentClock_TakesNoPartInTheCycleLength()
    {
        // A silent clock has no period to reconcile: the cycle is lcm(2, 3), and the
        // 0 must not collapse it.
        var p = PeriodicityRhythm.Generate(Clocks(2, 0, 3), span: 12);

        Assert.Equal(6, p.CycleLength);
    }

    [Fact]
    public void EveryClockSilent_IsAsQuietAsNoClocksAtAll()
    {
        var p = PeriodicityRhythm.Generate(Clocks(0, 0, 0), span: 8);

        Assert.Empty(p.Onsets);
        Assert.Equal(0, p.MaxCoincidence);
        Assert.Equal(1, p.CycleLength);
        Assert.Equal(3, p.ClockOnsets.Count); // the clocks are still there
    }

    [Fact]
    public void NegativeRate_IsStillRejected()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new ImpulseClock(-1));
    }

    // ── Phase ──

    [Fact]
    public void Phase_OffsetsTheStrikeTrain()
    {
        // Period 5, phase 2: strikes at 2, 7, 12, 17 (the specification's example).
        var p = PeriodicityRhythm.Generate(new[] { new ImpulseClock(5, Phase: 2) }, span: 20);

        Assert.Equal(new[] { 2, 7, 12, 17 }, p.Onsets);
    }

    [Fact]
    public void Phase_ReducesModuloThePeriod()
    {
        // Phase 7 on period 5 is the same cyclic clock as phase 2 — the span is
        // covered from position 2, not left empty before position 7.
        var a = PeriodicityRhythm.Generate(new[] { new ImpulseClock(5, Phase: 7) }, span: 20);
        var b = PeriodicityRhythm.Generate(new[] { new ImpulseClock(5, Phase: 2) }, span: 20);

        Assert.Equal(b.Onsets, a.Onsets);
    }

    [Fact]
    public void Phase_MovesCoincidenceOffTheCycleStart()
    {
        // Periods 2 and 3, the second clock a position late: they meet where
        // pos ≡ 0 (mod 2) and pos ≡ 1 (mod 3) — positions 4 and 10 in 12.
        var p = PeriodicityRhythm.Generate(
            new[] { new ImpulseClock(2), new ImpulseClock(3, Phase: 1) }, span: 12);

        Assert.Equal(new[] { 0, 1, 2, 4, 6, 7, 8, 10 }, p.Onsets);
        int[] twos = p.Onsets.Where((_, i) => p.Coincidence[i] == 2).ToArray();
        Assert.Equal(new[] { 4, 10 }, twos);
        Assert.Equal(6, p.CycleLength);     // phases do not change the repeat length
        Assert.Equal(2, p.MaxCoincidence);  // the accent ceiling stays the clock count
    }

    [Fact]
    public void DefaultPhaseZero_LeavesEveryExistingResultUnchanged()
    {
        var plain = PeriodicityRhythm.Generate(Clocks(2, 3), span: 12);
        var phased = PeriodicityRhythm.Generate(
            new[] { new ImpulseClock(2, Phase: 0), new ImpulseClock(3, Phase: 0) }, span: 12);

        Assert.Equal(plain.Onsets, phased.Onsets);
        Assert.Equal(plain.Coincidence, phased.Coincidence);
    }

    [Fact]
    public void NegativePhase_IsRejected()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new ImpulseClock(5, Phase: -1));
    }
}

/// <summary>
/// The Rhythm value type — the sequence of duration/accent events the transform
/// pipeline will pass along — and its construction from an interference pattern.
/// </summary>
public class RhythmValueTests
{
    private static ImpulseClock[] Clocks(params int[] periods) =>
        periods.Select(p => new ImpulseClock(p)).ToArray();

    [Fact]
    public void SeedResultant_FiveAgainstThree_IsTheSpecificationExample()
    {
        // Periods 3 and 5 over one full cycle of 15: onsets 0,3,5,6,9,10,12 and
        // the duration sequence [3,2,1,3,1,2,3] (the final 3 closes the cycle).
        var rhythm = Rhythm.FromPeriodicityPattern(
            PeriodicityRhythm.Generate(Clocks(3, 5), span: 15));

        Assert.Equal(new[] { 3, 2, 1, 3, 1, 2, 3 }, rhythm.Events.Select(e => e.Duration));
        Assert.True(rhythm.IsCyclic);
        Assert.Equal(15, rhythm.TotalDuration);
    }

    [Fact]
    public void SeedResultant_AccentsAreTheCoincidenceCounts()
    {
        var rhythm = Rhythm.FromPeriodicityPattern(
            PeriodicityRhythm.Generate(Clocks(2, 3), span: 12));

        // Onsets 0,2,3,4,6,8,9,10 — both clocks land on 0 and 6.
        Assert.Equal(new[] { 2, 1, 1, 1, 2, 1, 1, 1 }, rhythm.Events.Select(e => e.Accent));
    }

    [Fact]
    public void SeedResultant_PhaseLeadIn_IsCarriedByTheClosingEvent()
    {
        // One clock, period 4, phase 1, span 12: onsets 1, 5, 9. The closing event
        // runs from 9 to the end (3) plus back to the next cycle's first onset (1),
        // so the durations still sum to the span.
        var rhythm = Rhythm.FromPeriodicityPattern(PeriodicityRhythm.Generate(
            new[] { new ImpulseClock(4, Phase: 1) }, span: 12));

        Assert.Equal(new[] { 4, 4, 4 }, rhythm.Events.Select(e => e.Duration));
        Assert.Equal(12, rhythm.TotalDuration);
    }

    [Fact]
    public void EmptyPattern_YieldsTheEmptyRhythm()
    {
        var rhythm = Rhythm.FromPeriodicityPattern(
            PeriodicityRhythm.Generate(System.Array.Empty<ImpulseClock>(), span: 8));

        Assert.Empty(rhythm.Events);
    }

    [Fact]
    public void EventDurations_MustBePositive()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new RhythmEvent(0, 0));
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new RhythmEvent(2, -1));
    }
}

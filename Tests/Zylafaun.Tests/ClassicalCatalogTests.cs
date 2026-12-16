using System;
using System.Linq;
using Xunit;
using Zylafaun.Services;
using Zylafaun.Services.Generators.Periodicity;

namespace Zylafaun.Tests;

/// <summary>
/// The classical-catalog work of 2026-08-23 (the mapping document's phases 1 and 2):
/// the dotted-family cells and aliases, the catalog's cell validation rules, its
/// interference check, and the five new pipeline steps — displace, mirror, syncopate,
/// regroup, phase — with the lead-in they introduced.
/// Catalog test numbers refer to Classical_Western_Rhythm_Catalog.md §18.
/// </summary>
public class ClassicalCatalogTests
{
    private static Rhythm R(params int[] durations) =>
        new(durations.Select(d => new RhythmEvent(d, 0)), isCyclic: true);

    private static Rhythm RA(params (int Duration, int Accent)[] events) =>
        new(events.Select(e => new RhythmEvent(e.Duration, e.Accent)), isCyclic: true);

    private static RhythmTransformContext Ctx() => new(new[] { Rhythm.Empty }, 0);

    private static int[] Durations(Rhythm r) => r.Events.Select(e => e.Duration).ToArray();
    private static int[] Accents(Rhythm r) => r.Events.Select(e => e.Accent).ToArray();

    // ── Phase 1: cells (catalog tests 1–3) ──

    [Fact]
    public void EveryCell_RoundTripsBetweenLengthsAndOnsets()
    {
        foreach (var cell in SystemRhythmCells.All)
        {
            // Onsets are the running totals of the lengths…
            Assert.Equal(cell.Lengths.Length, cell.Onsets.Length);
            int running = 0;
            for (int i = 0; i < cell.Lengths.Length; i++)
            {
                Assert.Equal(running, cell.Onsets[i]);
                running += cell.Lengths[i];
            }
            // …and the lengths are recoverable as the differences, the last closing
            // the total — so the two forms carry the same cell.
            Assert.Equal(running, cell.TotalUnits);
            for (int i = 0; i < cell.Onsets.Length - 1; i++)
                Assert.Equal(cell.Lengths[i], cell.Onsets[i + 1] - cell.Onsets[i]);
        }
    }

    [Fact]
    public void EveryCell_LengthsArePositive_AndOnsetsUniqueSortedInsideTheCycle()
    {
        foreach (var cell in SystemRhythmCells.All)
        {
            Assert.All(cell.Lengths, l => Assert.True(l >= 1));
            Assert.Equal(cell.Onsets.Length, cell.Onsets.Distinct().Count());
            Assert.True(cell.Onsets.SequenceEqual(cell.Onsets.OrderBy(o => o)));
            Assert.All(cell.Onsets, o => Assert.InRange(o, 0, cell.TotalUnits - 1));
        }
    }

    [Fact]
    public void TheSixMedievalModes_CarryTheCanonicalGeometries()
    {
        Assert.Equal(new[] { 2, 1 }, SystemRhythmCells.ByName("Rhythmic Mode I (Trochee)")!.Lengths);
        Assert.Equal(new[] { 1, 2 }, SystemRhythmCells.ByName("Rhythmic Mode II (Iamb)")!.Lengths);
        Assert.Equal(new[] { 2, 1, 1 }, SystemRhythmCells.ByName("Rhythmic Mode III (Dactyl)")!.Lengths);
        Assert.Equal(new[] { 1, 1, 2 }, SystemRhythmCells.ByName("Rhythmic Mode IV (Anapest)")!.Lengths);
        Assert.Equal(new[] { 2, 2 }, SystemRhythmCells.ByName("Rhythmic Mode V (Spondee)")!.Lengths);
        Assert.Equal(new[] { 1, 1, 1 }, SystemRhythmCells.ByName("Rhythmic Mode VI (Tribrach)")!.Lengths);
    }

    [Fact]
    public void TheDottedFamilies_Ship_WithTheCatalogGeometries()
    {
        Assert.Equal(new[] { 3, 1 }, SystemRhythmCells.ByName("Dotted")!.Lengths);
        Assert.Equal(new[] { 1, 3 }, SystemRhythmCells.ByName("Reverse Dotted")!.Lengths);
        Assert.Equal(new[] { 7, 1 }, SystemRhythmCells.ByName("Double-Dotted")!.Lengths);
        Assert.Equal(new[] { 1, 7 }, SystemRhythmCells.ByName("Reverse Double-Dotted")!.Lengths);
    }

    // Catalog test 4, the half of it a cell can carry: the snap's geometry. Its accent
    // lives on the beat by D213 (a cell holds no accents); Alla Zoppa's displaced accent
    // is covered on the traditional rhythm below.
    [Fact]
    public void ScotchSnap_KeepsItsShortLongGeometry()
    {
        Assert.Equal(new[] { 1, 3 }, SystemRhythmCells.ByName("Scotch Snap")!.Lengths);
    }

    [Fact]
    public void AllaZoppa_KeepsItsDisplacedAccent()
    {
        var zoppa = SystemTraditionalRhythms.All.Single(r => r.ResourceNameId == "Alla Zoppa");
        Assert.Equal(new[] { 0, 1, 3 }, zoppa.Onsets.Select(o => o.Index).ToArray());
        // The accented attack is the displaced central long value (catalog §5.2):
        // the one onset above the unaccented level.
        Assert.Equal(new[] { 1 },
            zoppa.Onsets.Where(o => o.Level > 1).Select(o => o.Index).ToArray());
    }

    // Catalog test 17: aliases resolve case-insensitively; canonical names stay.
    [Fact]
    public void Aliases_ResolveCaseInsensitively_ToTheOneCell()
    {
        Assert.Equal("Scotch Snap", SystemRhythmCells.ByNameOrAlias("Scottish Snap")!.Name);
        Assert.Equal("Scotch Snap", SystemRhythmCells.ByNameOrAlias("lombard rhythm")!.Name);
        Assert.Equal("Scotch Snap", SystemRhythmCells.ByNameOrAlias("LOMBARDIC RHYTHM")!.Name);
        Assert.Equal("Amphimacer", SystemRhythmCells.ByNameOrAlias("cretic")!.Name);
        Assert.Equal("Amphimacer", SystemRhythmCells.ByNameOrAlias("Amphimacer")!.Name);
        Assert.Equal("Dotted", SystemRhythmCells.ByNameOrAlias("dotted")!.Name);
        Assert.Null(SystemRhythmCells.ByNameOrAlias("no such cell"));
        // ByName stays the exact lookup for stored references.
        Assert.Null(SystemRhythmCells.ByName("cretic"));
    }

    // Catalog test 15: periods 5 and 3 reproduce the stated onsets through horizon 15.
    [Fact]
    public void Interference_Periods5And3_ReproduceTheCatalogOnsets()
    {
        var pattern = PeriodicityRhythm.Generate(
            new[] { new ImpulseClock(5), new ImpulseClock(3) }, span: 16);
        // The catalog's horizon 15 includes the terminal boundary onset at 15.
        Assert.Equal(new[] { 0, 3, 5, 6, 9, 10, 12, 15 }, pattern.Onsets);
    }

    // ── Phase 2: the five steps ──

    [Fact]
    public void Displace_OpensSilenceAtTheFront_AndLeavesTheEventsAlone()
    {
        var displaced = new DisplaceStep(3).Apply(R(2, 1, 1), Ctx());
        Assert.Equal(3, displaced.LeadInPositions);
        Assert.Equal(new[] { 2, 1, 1 }, Durations(displaced));
        Assert.Equal(7, displaced.OccupiedSpan);

        // Back again; past the grid start fails.
        var back = new DisplaceStep(-3).Apply(displaced, Ctx());
        Assert.Equal(0, back.LeadInPositions);
        Assert.Throws<RhythmTransformException>(() => new DisplaceStep(-1).Apply(back, Ctx()));
    }

    [Fact]
    public void Displace_IsCarriedThroughScaleRepeatAndConstraintTotals()
    {
        var displaced = new DisplaceStep(2).Apply(R(2, 2), Ctx());

        var scaled = new ScaleStep(2).Apply(displaced, Ctx());
        Assert.Equal(4, scaled.LeadInPositions);
        Assert.Equal(new[] { 4, 4 }, Durations(scaled));

        // The lead-in is not a whole count after scaling → the step fails.
        Assert.Throws<RhythmTransformException>(
            () => new ScaleStep(1, 4).Apply(new DisplaceStep(1).Apply(R(4, 4), Ctx()), Ctx()));

        // The duration constraints count the occupied span, lead-in included.
        var constraints = new RhythmConstraints { ExactDuration = 6 };
        Assert.Null(constraints.FirstViolation(displaced));
    }

    [Fact]
    public void Mirror_MakesAPalindrome_BothWays()
    {
        var withAxisOnce = new MirrorStep(RepeatAxis: false).Apply(RA((3, 2), (2, 0), (1, 1)), Ctx());
        Assert.Equal(new[] { 3, 2, 1, 2, 3 }, Durations(withAxisOnce));
        Assert.Equal(new[] { 2, 0, 1, 0, 2 }, Accents(withAxisOnce));

        var withAxisTwice = new MirrorStep(RepeatAxis: true).Apply(RA((3, 2), (2, 0), (1, 1)), Ctx());
        Assert.Equal(new[] { 3, 2, 1, 1, 2, 3 }, Durations(withAxisTwice));
        Assert.Equal(new[] { 2, 0, 1, 1, 0, 2 }, Accents(withAxisTwice));

        // Both read the same forward and backward.
        Assert.Equal(Durations(withAxisOnce), Durations(withAxisOnce).Reverse().ToArray());
        Assert.Equal(Durations(withAxisTwice), Durations(withAxisTwice).Reverse().ToArray());
    }

    [Fact]
    public void Syncopate_TiesTheEventBeforeTheBeatThroughIt()
    {
        // Eighths in 2/4 at grid 4: attacks at 0,1,2,3; tying across position 2 (the
        // second beat) merges the attack at 1 through it: [1, 3] → attacks 0,1.
        var tied = new SyncopateStep(new[] { 2 }).Apply(RA((1, 2), (1, 0), (2, 1)), Ctx());
        Assert.Equal(new[] { 1, 3 }, Durations(tied));
        Assert.Equal(new[] { 2, 0 }, Accents(tied)); // the earlier attack's accent survives

        // A position with no attack is left alone; all positions empty-handed fails.
        var untouched = new SyncopateStep(new[] { 2, 3 }).Apply(R(1, 1, 2), Ctx());
        Assert.Equal(new[] { 1, 3 }, Durations(untouched));
        Assert.Throws<RhythmTransformException>(
            () => new SyncopateStep(new[] { 3 }).Apply(R(2, 2), Ctx()));
        // Position 0 has nothing before it to hold.
        Assert.Throws<RhythmTransformException>(
            () => new SyncopateStep(new[] { 0 }).Apply(R(2, 2), Ctx()));
    }

    [Fact]
    public void Regroup_AccentsByGridPosition_TheHemiola()
    {
        // Six even units under a 3-grouping: attacks at 0..5, groups start 0 and 3.
        var hemiola = new RegroupStep(GroupUnits: 3, Phase: 0, Level: 2)
            .Apply(R(1, 1, 1, 1, 1, 1), Ctx());
        Assert.Equal(new[] { 2, 0, 0, 2, 0, 0 }, Accents(hemiola));

        // The same six units regrouped in 2s: 0, 2, 4 — what accentEvery cannot say
        // once durations differ, since it counts attacks, not positions.
        var duple = new RegroupStep(GroupUnits: 2).Apply(R(1, 1, 1, 1, 1, 1), Ctx());
        Assert.Equal(new[] { 1, 0, 1, 0, 1, 0 }, Accents(duple));

        // Uneven durations: attacks at 0,3,4 — only 0 and 3 fall on the 3-lattice.
        var uneven = new RegroupStep(GroupUnits: 3, Phase: 0, Level: 5).Apply(R(3, 1, 2), Ctx());
        Assert.Equal(new[] { 5, 5, 0 }, Accents(uneven));
    }

    [Fact]
    public void Phase_ShiftsEachCopyFurtherRoundItsOwnCycle()
    {
        // [2,1,1] (span 4), two copies, shift 1: copy 0 attacks at 0,2,3; copy 1 at
        // 5,7,4 → sorted 4,5,7. Durations are the gaps, the last closing to 8.
        var phased = new PhaseStep(Increment: 1, Copies: 2).Apply(RA((2, 1), (1, 0), (1, 0)), Ctx());
        Assert.Equal(0, phased.LeadInPositions);
        Assert.Equal(new[] { 2, 1, 1, 1, 2, 1 }, Durations(phased));
        // Copy 1's attacks keep their accents through the shift: position 5 is the
        // shifted first event (accent 1).
        Assert.Equal(new[] { 1, 0, 0, 0, 1, 0 }, Accents(phased));
        Assert.Equal(8, phased.OccupiedSpan);

        // Shift 0 is Repeat.
        var repeated = new PhaseStep(Increment: 0, Copies: 3).Apply(R(2, 2), Ctx());
        Assert.Equal(new[] { 2, 2, 2, 2, 2, 2 }, Durations(repeated));

        // Deterministic: the same inputs give the same output.
        var again = new PhaseStep(Increment: 1, Copies: 2).Apply(RA((2, 1), (1, 0), (1, 0)), Ctx());
        Assert.Equal(Durations(phased), Durations(again));
        Assert.Equal(Accents(phased), Accents(again));
    }
}

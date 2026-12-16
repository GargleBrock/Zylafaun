using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Tests for the generalized cell-splice seam guard (ISS-040, generalizing the
/// ISS-039 join-tritone guard) in <see cref="ChantWordProjectionEngine"/>: at the
/// approach→cell splice the full local grammar applies — no tritone
/// (MOD-TRITONE-02), no interval wider than a fifth (LEAP-MAX-01), no
/// uncompensated leap (LEAP-HEAL-03), and no period-2/3 figure rotation straddling
/// the seam (anti-oscillation). Predicate tests hit the internal helpers directly;
/// the integration test drives the real orchestrator over a synthetic single-variant
/// catalog (so sibling-swap cannot resolve and the approach repair must).
/// </summary>
public class ChantWordProjectionSeamGuardTests
{
    private static ModalContract Mode1 => ModalContract.Get(1); // D final, tenor = 4 (A)
    private static ModalContract Mode3 => ModalContract.Get(3); // E final, live F–B tritone

    // ───────────────────────── predicate: clean seams ─────────────────────────

    [Fact]
    public void StepJoin_IsClean()
    {
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(
            [0, 1, 2], [3, 2, 1, 0], Mode1));
    }

    [Fact]
    public void FourthLeapLandingOnTenor_IsClean()
    {
        // 0 → 4 is the final→tenor fifth — discharged by the structural landing.
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(
            [2, 1, 0], [4, 5, 4], Mode1));
    }

    [Fact]
    public void FourthLeapHealedByContraryStepInsideCell_IsClean()
    {
        // 6 → 3 is a fourth down onto a non-structural tone (mode-1 tenor is 4),
        // but the cell continues 3 → 4 — a contrary step inside the heal window.
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(
            [4, 5, 6], [3, 4, 3], Mode1));
    }

    [Fact]
    public void LoneNeighbourTurnAtSeam_IsClean()
    {
        // ...1 | 4,3,4 — the cell's own A-B-A turn is legal; only a full second
        // rotation straddling the seam is forbidden.
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(
            [0, 2, 1], [4, 3, 4], Mode1));
    }

    // ───────────────────────── predicate: dirty seams ─────────────────────────

    [Fact]
    public void LeapWiderThanAFifth_IsDirty()
    {
        // 6 → 0 is a seventh: Hard LEAP-MAX-01 even though it lands on the final.
        Assert.False(ChantWordProjectionEngine.IsSpliceSeamClean(
            [4, 5, 6], [0, 1, 0], Mode1));
    }

    [Fact]
    public void TritoneAtSeam_IsDirty()
    {
        // Mode 3 (E-Phrygian): degree 1 (F) → degree 4 (B) is the diabolus —
        // the exact ISS-039 case.
        Assert.False(ChantWordProjectionEngine.IsSpliceSeamClean(
            [3, 2, 1], [4, 5], Mode3));
    }

    [Fact]
    public void UncompensatedFourthAtSeam_IsDirty()
    {
        // 6 → 3 is a fourth down onto a non-structural tone, and the cell continues
        // 3 → 5 (a third, not a healing step): Hard LEAP-HEAL-03.
        Assert.False(ChantWordProjectionEngine.IsSpliceSeamClean(
            [4, 5, 6], [3, 5, 4], Mode1));
    }

    [Fact]
    public void Period2RotationStraddlingSeam_IsDirty()
    {
        // The issue's example: approach ends on 3, cell [4,3,4] → 3,4,3,4.
        Assert.False(ChantWordProjectionEngine.IsSpliceSeamClean(
            [0, 4, 3], [4, 3, 4], Mode1));
    }

    [Fact]
    public void Period4RotationStraddlingSeam_IsDirty()
    {
        // The melody-6 v2 washing machine at a splice: approach ends …B,C,D',C
        // and the cell opens B,C,D',C — the four-note figure's second rotation
        // straddles the seam (degrees (5,6,7,6)(5,6,7,6)).
        Assert.False(ChantWordProjectionEngine.IsSpliceSeamClean(
            [4, 5, 6, 7, 6, 5], [6, 7, 6], Mode1));
    }

    [Fact]
    public void SeamLeapWhileApproachDebtOutstanding_IsDirty()
    {
        // D248 (2026-08-26): a fifth now owes ONE contrary step (the corpus
        // median recovery), so the melody-3 m44 approach 3,-1,0 discharges its
        // debt at the single step up and its seam reads CLEAN under the
        // corpus-shaped economy — the pre-D248 rule (fifth owes 3) read it as
        // dirty, per the user's original m44 roughness report. The
        // debt-outstanding seam case is kept alive with an approach whose debt
        // genuinely survives: 4,0,0 (a fifth down, then a deferring repetition)
        // into the same cell — the 0→4 seam fifth is a leap taken while debt
        // is outstanding.
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(
            [3, -1, 0], [4, 3, 4], Mode1));
        Assert.False(ChantWordProjectionEngine.IsSpliceSeamClean(
            [4, 0, 0], [4, 3, 4], Mode1));

        // Same opening shape with the fifth fully repaid (three contrary steps)
        // before descending back to the final is clean: the 0→4 seam is then the
        // idiomatic unencumbered final→tenor fifth.
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(
            [3, -1, 0, 1, 2, 1, 0], [4, 3, 4], Mode1));
    }

    // ──────────────── shape discipline straddling the seam (ISS-048) ────────────────

    [Fact]
    public void UnanchoredMirrorStraddlingSeam_IsDirty()
    {
        // ...4,3 | 2,3,4 splices to A-G-F-G-A (mode 1): the strictly-moving mirror
        // assembled ACROSS the seam — endpoints on the tenor, center on the mediant,
        // final absent (CONTOUR-SYM-01, the melody-2 mm. 4–5 figure).
        Assert.False(ChantWordProjectionEngine.IsSpliceSeamClean(
            [4, 3], [2, 3, 4], Mode1));
    }

    [Fact]
    public void FinalAnchoredMirrorStraddlingSeam_IsClean()
    {
        // ...0,1 | 2,1,0 splices to D-E-F-E-D: the same mirror shape anchored on the
        // final — idiomatic, exempt.
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(
            [0, 1], [2, 1, 0], Mode1));
    }

    [Fact]
    public void OffTriadThirdChainStraddlingSeam_IsDirty()
    {
        // ...7,6 | 4,2,... : D'-C | A-F in mode 1 — the splice chains two descending
        // thirds through degree 6, off the modal triad (the F–A–C harmonic skeleton
        // from the melody-2 specimen's second half).
        Assert.False(ChantWordProjectionEngine.IsSpliceSeamClean(
            [7, 6], [4, 2, 1], Mode1));
    }

    [Fact]
    public void TriadArpeggiationStraddlingSeam_IsClean()
    {
        // ...0,2 | 4,... : D-F | A — the authentic modal-triad arpeggiation is the
        // one licensed third-chain (LEAP-CONSEC-04 StackedThirdsAllowed).
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(
            [0, 2], [4, 3, 4], Mode1));
    }


    [Fact]
    public void CirclingTheFinalStraddlingSeam_IsDirty()
    {
        // …D,C | D,E,D assembles D-C-D-E-D across the splice: the final struck
        // three times with opposite-side neighbors (CONTOUR-CIRC-01, the melody-7
        // class) — a turn ornament that spends the cadence.
        Assert.False(ChantWordProjectionEngine.IsSpliceSeamClean(
            [0, -1], [0, 1, 0], Mode1));
    }

    [Fact]
    public void CirclingTheTenorStraddlingSeam_IsClean()
    {
        // …A,G | A,B♭,A centred on the reciting tone: the hover idiom — licensed.
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(
            [4, 3], [4, 5, 4], Mode1));
    }

    // ───────────────────────── repair ─────────────────────────

    [Fact]
    public void Repair_SnapsLandingAdjacentToOpening()
    {
        // 6 → 1 is a sixth: no sibling can help (caller's business); the repair
        // must re-converge the approach landing next to the cell opening and
        // produce a clean seam, altering ONLY the landing.
        var repaired = ChantWordProjectionEngine.TryRepairApproachLanding(
            [3, 4, 6], [1, 2, 1], Mode1);

        Assert.NotNull(repaired);
        var r = repaired!.Value;
        Assert.Equal(3, r.Length);
        Assert.Equal(3, r[0]);
        Assert.Equal(4, r[1]);
        Assert.NotEqual(6, r[^1]); // the landing was snapped
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(r, [1, 2, 1], Mode1));
    }

    [Fact]
    public void Repair_BFlatPenultIntoECell_IsUnrepairable_FallsThrough()
    {
        // Penult B♭ (degree 5) into an E-opening cell: every landing candidate is
        // cursed — snapping ONTO the opening is the E–B♭ tritone itself (the
        // ISS-045 semitone rule), G→E→F re-creates an off-triad third chain
        // (ISS-048), F→E→F→E oscillates, and anything farther is a sixth. A
        // landing-only snap cannot fix this seam, so the designed fallthrough
        // (null; the Phase-1b GrammarCheck log surfaces the dirty seam) is the
        // correct answer.
        Assert.Null(ChantWordProjectionEngine.TryRepairApproachLanding(
            [4, 5, 6], [1, 2, 1], Mode1));
    }

    [Fact]
    public void Repair_FixesTheOscillationSeam()
    {
        var repaired = ChantWordProjectionEngine.TryRepairApproachLanding(
            [0, 4, 3], [4, 3, 4], Mode1);

        Assert.NotNull(repaired);
        var r = repaired!.Value;
        Assert.Equal(0, r[0]);
        Assert.Equal(4, r[1]);
        Assert.True(ChantWordProjectionEngine.IsSpliceSeamClean(r, [4, 3, 4], Mode1));
    }

    // ───────────────────────── integration (real orchestrator) ─────────────────────────

    [Fact]
    public void ProjectedCellWords_HaveCleanSeams_AcrossSeeds()
    {
        // Single-variant Mediatio/Tenor set whose cell [4,3,4] is the issue's
        // oscillation seam case AND whose opening invites fourth-leap landings —
        // with no sibling to swap to, the approach repair is the only resolution.
        // Across seeds the realized splice must always satisfy the seam predicate.
        var cell = new SyllableCell
        {
            FinalRelative = ImmutableArray.Create(4, 3, 4),
            Weight = 1.0
        };
        var set = new FunctionalCellSet
        {
            Id = "TEST_SEAM_SET",
            Mode = 1,
            Function = CellFunction.Mediatio,
            TargetRole = CellTargetRole.Tenor,
            CellKind = CellKind.FinalResolutionCell,
            Weight = 1.0,
            Cells = ImmutableArray.Create(cell)
        };
        var planner = new CellPlacementPlanner(new CellResolver(new[] { set }));

        // D530: with the medial cadence word's note count drawn from the corpus, a word may be
        // the cell alone or its last note alone, so the approach this test examines exists only
        // in some words. The knob is switched off here so EVERY word has an approach to check;
        // the drawn counts are tested in MedialCadenceWordNoteCountsTests.
        using var walkerScope = WalkerParameters.BeginScope(WalkerParameters.Default with
        {
            MedialCadenceWords = new WalkerMedialCadenceWordParameters { NoteCountFromCorpus = false }
        });

        for (int seed = 0; seed < 60; seed++)
        {
            var rng = new Random(seed);
            var words = new List<ChantWordProjector>
            {
                new()
                {
                    SegmentKind = MelodicSegmentKind.Initium,
                    Texture = TextureState.SemiOrnate,
                    Hint = RealizationHint.Stochastic,
                    Mode = 1,
                    FinalisMidi = 62,
                    Rng = rng
                },
                new()
                {
                    SegmentKind = MelodicSegmentKind.Mediatio,
                    Texture = TextureState.SemiOrnate,
                    Hint = RealizationHint.Stochastic,
                    Mode = 1,
                    FinalisMidi = 62,
                    Rng = rng
                }
            };

            ChantPhraseOrchestrator.ProjectPhrase(
                words, mode: 1, cellPlanner: planner, cellRng: new Random(seed));

            Assert.NotNull(words[1].Output);
            var output = words[1].Output!.Degrees;

            // The single-variant cell always forms the tail.
            Assert.True(output.Length > 3, $"seed {seed}: no approach in front of the cell");
            Assert.Equal(new[] { 4, 3, 4 }, output[^3..]);

            var approach = output[..^3];
            Assert.True(
                ChantWordProjectionEngine.IsSpliceSeamClean(approach, [4, 3, 4], Mode1),
                $"seed {seed}: dirty seam {string.Join(",", approach)} | 4,3,4");
        }
    }
}

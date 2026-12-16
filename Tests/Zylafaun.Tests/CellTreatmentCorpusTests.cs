using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Corpus-shaped cell treatment (his order 2026-09-04: "bring the cell treatment
/// in line with what the corpus indicates"). Corpus, 658 mode-known chants,
/// cadential words n=664: 10.4% hold a repercussion run of 2+ (1.1% of 3+,
/// sites interior-heavy), 54.8% hold a neighbor figure (56% decorating from
/// below), and two-pitch cycling never exceeds depth 5 on the collapsed stream.
/// The build: sampled per-word repercussion in BuildRepercussionCounts, the
/// calibrated elaboration defaults (dial 0.10, lower preference 0.56), and the
/// alternation depth cap in the cell-word gate.
/// </summary>
public class CellTreatmentCorpusTests
{
    private static readonly int[] FinalisMidiByMode = { 0, 62, 62, 64, 64, 65, 65, 67, 67 };

    /// <summary>Projects every catalog cell variant across <paramref name="seeds"/> seeds
    /// under the given articulation parameters and elaboration target share, yielding
    /// each resulting schematic.</summary>
    private static IEnumerable<ChantSchematic> ProjectCatalog(
        RepercussionArticulationParameters reps, double share, int seeds,
        double lowerPreference = 0.56, int extent = 4)
    {
        var prior = RepercussionArticulationParameters.Current;
        RepercussionArticulationParameters.Current = reps;
        try
        {
            using var scope = CellElaborationParameters.BeginScope(
                share, extent, 1, lowerPreference, quickDeliveryShare: 0.394);
            foreach (var set in CellCatalogProvider.Default.Catalog)
            {
                if (set.Mode is < 1 or > 8 || set.Cells.IsDefaultOrEmpty) continue;
                var contract = ModalContract.Get(set.Mode);
                foreach (var cell in set.Cells)
                {
                    if (cell.FinalRelative.IsDefaultOrEmpty) continue;
                    for (int seed = 0; seed < seeds; seed++)
                    {
                        var schematic = ProjectOne(set, cell, contract, seed);
                        if (schematic is not null && !schematic.Degrees.IsDefaultOrEmpty)
                            yield return schematic;
                    }
                }
            }
        }
        finally
        {
            RepercussionArticulationParameters.Current = prior;
        }
    }

    private static ChantSchematic? ProjectOne(
        FunctionalCellSet set, SyllableCell cell, ModalContract contract, int seed,
        RealizationHint hint = RealizationHint.Stochastic)
    {
        var placement = CellPlacement.FromResolved(
            new CellSlotRequest(set.Mode, set.Function, set.TargetRole), cell);
        var request = new ChantWordProjectionRequest(
            SegmentKind: set.Function == CellFunction.PhraseFinal
                ? MelodicSegmentKind.Termination
                : MelodicSegmentKind.Mediatio,
            CadentialRole: CadentialEventRole.Terminatio,
            InternalCadentialKind: InternalCadentialKind.Unspecified,
            Texture: TextureState.SemiOrnate,
            Hint: hint,
            CentoReference: null,
            Mode: set.Mode,
            FinalisMidi: FinalisMidiByMode[set.Mode],
            TargetDegreeCount: 0,
            EndAnchorDegree: null,
            FragmentPicker: null,
            Rng: new Random(seed),
            ObligationState: null,
            FormulaMemory: null,
            FormulaRoleId: null,
            PreviousTailDegree: contract.TenorDegree,
            NextWordOpeningHint: null,
            InflectionPolicy: null,
            PlannedCellPlacement: placement);
        return ChantWordProjectionEngine.Project(request);
    }

    private static int DeepestTwoPitchAlternation(ImmutableArray<int> degrees)
    {
        var c = new List<int>();
        foreach (int d in degrees)
            if (c.Count == 0 || c[^1] != d)
                c.Add(d);
        int deepest = 0, i = 0;
        while (i + 2 < c.Count)
        {
            if (c[i + 2] != c[i] || c[i + 1] == c[i]) { i++; continue; }
            int x = c[i], y = c[i + 1];
            int j = i + 2;
            while (j + 1 < c.Count && c[j + 1] == (c[j] == x ? y : x))
                j++;
            deepest = Math.Max(deepest, j - i + 1);
            i = j;
        }
        return deepest;
    }

    [Fact]
    public void AssembledCellWords_NeverCycleTwoPitchesPastDepth5()
    {
        // The 2001-2 repair: the corpus's ceiling is depth 5 (X-Y-X-Y-X); the
        // cell-word gate rejects deeper cycling and redraws the approach.
        foreach (var schematic in ProjectCatalog(
            RepercussionArticulationParameters.Default, share: 0.548, seeds: 40))
        {
            int deepest = DeepestTwoPitchAlternation(schematic.Degrees);
            Assert.True(deepest <= 5,
                $"[{string.Join(",", schematic.Degrees)}] cycles two pitches to depth {deepest}.");
        }
    }

    [Fact]
    public void SampledRepercussion_HitsTheCorpusRates()
    {
        long words = 0, withRun = 0, withTri = 0;
        foreach (var schematic in ProjectCatalog(
            RepercussionArticulationParameters.Default, share: 0.548, seeds: 40))
        {
            words++;
            if (schematic.RepercussionCounts.IsDefaultOrEmpty) continue;
            bool run = false, tri = false;
            foreach (int k in schematic.RepercussionCounts)
            {
                if (k >= 2) run = true;
                if (k >= 3) tri = true;
            }
            if (run) withRun++;
            if (tri) withTri++;
        }

        Assert.True(words > 500, $"too few projected words to judge (n={words})");
        double runShare = (double)withRun / words;
        double triShare = (double)withTri / words;
        Assert.True(runShare is > 0.06 and < 0.16,
            $"run share {runShare:F3} should sit near the corpus's 0.104 (n={words})");
        Assert.True(triShare is > 0.002 and < 0.03,
            $"tristropha share {triShare:F3} should sit near the corpus's 0.011 (n={words})");
    }

    [Fact]
    public void SampledRepercussion_IsSeedReproducible()
    {
        // The sampling seam itself (BuildRepercussionCounts, internal): a given
        // rng seed yields the same counts every time, and the draw is consumed
        // from the passed rng only. (Whole-word replay under a fragment picker is
        // the orchestrator's contract, guarded by the recipe byte-identity tests.)
        var prior = RepercussionArticulationParameters.Current;
        RepercussionArticulationParameters.Current = RepercussionArticulationParameters.Default;
        try
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var a = ChantWordProjectionEngine.BuildRepercussionCounts(
                    8, 4, default, cadentialTenorCount: 1, new Random(seed));
                var b = ChantWordProjectionEngine.BuildRepercussionCounts(
                    8, 4, default, cadentialTenorCount: 1, new Random(seed));
                // Element-wise: ImmutableArray's own IEquatable compares the
                // underlying array reference, not the contents.
                Assert.Equal(
                    a.IsDefaultOrEmpty ? [] : a.ToArray(),
                    b.IsDefaultOrEmpty ? [] : b.ToArray());
            }
        }
        finally
        {
            RepercussionArticulationParameters.Current = prior;
        }
    }

    [Fact]
    public void ProbabilityZero_SamplesNothing_TheOldRecipeWorld()
    {
        // The INIT default (what every stored recipe rehydrates to) is probability
        // 0 — under it no word ever gains a sampled run: only authored counts remain
        // (D527 retired the Direct Cadence's opening bistropha with its descent).
        var oldWorld = new RepercussionArticulationParameters(); // init defaults
        Assert.Equal(0.0, oldWorld.CadentialWordRunProbability);

        long withRunOutsideDirectCadence = 0;
        foreach (var schematic in ProjectCatalog(oldWorld, share: 0.0, seeds: 20))
        {
            if (schematic.RepercussionCounts.IsDefaultOrEmpty) continue;
            for (int i = 1; i < schematic.RepercussionCounts.Length; i++)
                if (schematic.RepercussionCounts[i] >= 2)
                    withRunOutsideDirectCadence++;
        }
        Assert.Equal(0, withRunOutsideDirectCadence);
    }

    // ── The target-share dial (D280 second amendment, 2026-09-04) ──────────

    [Fact]
    public void TargetShareOne_EveryCellWordCarriesAFigure()
    {
        // Dial 1.0 means "every word, knowingly": a word already figured counts
        // by itself; every other word gains one inserted figure (unless the
        // grammar gate rejected all four attempts — allow a small remainder).
        // D529: a closing word of one note (the final alone, about one closing word in
        // thirteen) has no second pitch to alternate with and is left out of the count.
        // D529 first amendment: a closing word of one to three notes taken as the corpus wrote
        // it is not a cell word and takes no ornament; it is left out of the count too.
        long words = 0, figured = 0;
        foreach (var schematic in ProjectCatalog(
            RepercussionArticulationParameters.Default, share: 1.0, seeds: 20))
        {
            if (schematic.Degrees.Length == 1) continue;
            if (schematic.CentoReference is not string reference || !reference.StartsWith("cell:", StringComparison.Ordinal)) continue;
            words++;
            if (DeepestTwoPitchAlternation(schematic.Degrees) >= 3) figured++;
        }

        Assert.True(words > 250, $"too few projected words to judge (n={words})");
        double shareRealized = (double)figured / words;
        Assert.True(shareRealized > 0.97,
            $"at dial 1.0 the figured share is {shareRealized:F3}; only gate rejections may fall short");
    }

    [Fact]
    public void TargetShareAtOrBelowTheAuthoredFloor_DrawsNothing()
    {
        // The authored cells' own figures give ~48.3% of words a figure; the
        // dial cannot remove them, so a target at or under the floor inserts
        // nothing — every word ships its plain assembly (no ElaborationInserted
        // origin anywhere).
        foreach (var schematic in ProjectCatalog(
            RepercussionArticulationParameters.Default,
            share: CellElaborationParameters.AuthoredFigureFloor, seeds: 10))
        {
            Assert.True(schematic.NoteOrigins.IsDefaultOrEmpty,
                "a word gained an inserted figure although the dial sat at the authored floor");
        }
    }

    [Fact]
    public void TargetShareCorpusDefault_LandsTheFiguredShareNearTheCorpus()
    {
        // Dial 0.548 (the corpus's measured share): the realized share is the
        // authored floor plus the solved insertions, less what the grammar gate
        // rejects — it must land near 0.548. D527: the floor (0.597) now sits above
        // the target, so nothing is inserted and the share stands at the floor —
        // still inside the band; the plain assembly itself measures it.
        long words = 0, figured = 0;
        foreach (var schematic in ProjectCatalog(
            RepercussionArticulationParameters.Default, share: 0.548, seeds: 40))
        {
            words++;
            if (DeepestTwoPitchAlternation(schematic.Degrees) >= 3) figured++;
        }

        Assert.True(words > 500, $"too few projected words to judge (n={words})");
        double shareRealized = (double)figured / words;
        Assert.True(shareRealized is > 0.48 and < 0.62,
            $"figured share {shareRealized:F3} should sit near the corpus's 0.548 (n={words})");
    }
}

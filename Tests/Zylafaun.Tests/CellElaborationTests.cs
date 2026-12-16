using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// The cell-elaboration feature under the D280 second amendment (2026-09-04):
/// <see cref="CellElaborator"/> inserts ONE ornament figure into an authored
/// functional cell, at a site drawn from the corpus's figure-position
/// distribution and with a length drawn from the corpus's figure-size
/// distribution. Figure contract (user spec 2026-07-07): a figure opens ON the
/// elaborated note, moves stepwise with at most ONE leap of at most a third,
/// never strays more than Degree steps from the elaborated note (and may restate
/// it), and terminates one step above or below it, after which the authored tone
/// follows. Authored tones (opening = splice-join target, final = cadential
/// landing) survive verbatim.
/// </summary>
public class CellElaborationTests
{
    private sealed class CountingRandom : Random
    {
        public int Draws { get; private set; }
        public CountingRandom(int seed) : base(seed) { }
        public override double NextDouble() { Draws++; return base.NextDouble(); }
        public override int Next(int maxValue) { Draws++; return base.Next(maxValue); }
        public override int Next(int minValue, int maxValue) { Draws++; return base.Next(minValue, maxValue); }
    }

    // ── Elaborator core ────────────────────────────────────────────────────

    [Fact]
    public void ElaborateAtSite_PreservesAuthoredTones_InOrder()
    {
        var rng = new Random(7);
        ImmutableArray<int> cell = [4, 2, 1, 0];

        var (pitches, _, inserted) = CellElaborator.ElaborateAtSite(
            cell, default, rng, siteIndex: 2, figureLength: 3, degree: 2);

        // Every authored tone survives, in order (the elaborated sequence contains
        // the cell as a subsequence), and the endpoints are untouched.
        Assert.Equal(cell[0], pitches[0]);
        Assert.Equal(cell[^1], pitches[^1]);
        int cursor = 0;
        foreach (int p in pitches)
            if (cursor < cell.Length && p == cell[cursor]) cursor++;
        Assert.Equal(cell.Length, cursor);
        Assert.Equal(cell.Length + 3, pitches.Length);

        // The inserted mask marks exactly the figure's tones, sitting between
        // authored indices 1 and 2.
        Assert.Equal(pitches.Length, inserted.Length);
        for (int i = 0; i < inserted.Length; i++)
            Assert.Equal(i is >= 2 and <= 4, inserted[i]);
    }

    [Fact]
    public void Figures_OpenOnElaboratedNote_EndOneStepAway_AtMostOneThirdLeap()
    {
        // Single-site cell so the inserted figure is unambiguous:
        // elaborated = [3, figure..., 0]; the elaborated note is 0.
        ImmutableArray<int> cell = [3, 0];
        const int degree = 3;

        for (int seed = 0; seed < 500; seed++)
        {
            int figureLength = 2 + seed % 4; // 2..5
            var (pitches, _, _) = CellElaborator.ElaborateAtSite(
                cell, default, new Random(seed), siteIndex: 1, figureLength, degree);

            Assert.Equal(cell.Length + figureLength, pitches.Length);
            Assert.Equal(3, pitches[0]);
            Assert.Equal(0, pitches[^1]);

            // Opens ON the elaborated note; terminates one step above or below it,
            // so the authored tone that follows arrives by step.
            Assert.Equal(0, pitches[1]);
            Assert.Equal(1, Math.Abs(pitches[^2]));

            int leaps = 0;
            for (int i = 2; i <= pitches.Length - 2; i++)
            {
                // Motion inside the figure: step or the single licensed third.
                int d = Math.Abs(pitches[i] - pitches[i - 1]);
                Assert.InRange(d, 1, 2);
                if (d == 2) leaps++;

                // Never strays more than Degree from the elaborated note
                // (restating the elaborated note itself is allowed).
                Assert.InRange(Math.Abs(pitches[i]), 0, degree);
            }
            Assert.InRange(leaps, 0, 1);
        }
    }

    [Fact]
    public void DegreeOne_KeepsTheWholeFigureWithinOneStepOfTheElaboratedNote()
    {
        ImmutableArray<int> cell = [2, 0];

        for (int seed = 0; seed < 200; seed++)
        {
            var (pitches, _, _) = CellElaborator.ElaborateAtSite(
                cell, default, new Random(seed), siteIndex: 1,
                figureLength: 2 + seed % 4, degree: 1);

            for (int i = 1; i < pitches.Length - 1; i++)
                Assert.InRange(Math.Abs(pitches[i]), 0, 1);
        }
    }

    [Fact]
    public void RepercussionCounts_StayParallel_InsertedNotesSoundOnce()
    {
        ImmutableArray<int> cell = [4, 2, 0];
        ImmutableArray<int> cellReps = [1, 3, 2];

        for (int seed = 0; seed < 50; seed++)
        {
            var (pitches, reps, _) = CellElaborator.ElaborateAtSite(
                cell, cellReps, new Random(seed), siteIndex: 1 + seed % 2,
                figureLength: 2, degree: 2);

            Assert.Equal(pitches.Length, reps.Length);
            // Authored counts ride with their tones; ornaments sound once.
            int cursor = 0;
            for (int i = 0; i < pitches.Length; i++)
            {
                if (cursor < cell.Length && pitches[i] == cell[cursor]
                    && reps[i] == cellReps[cursor]) { cursor++; continue; }
                Assert.Equal(1, reps[i]);
            }
            Assert.Equal(cell.Length, cursor);
        }
    }

    [Fact]
    public void InvalidSiteOrLength_ReturnsInputUnchanged()
    {
        var rng = new CountingRandom(3);
        ImmutableArray<int> cell = [2, 0];

        var (atZero, _, maskZero) = CellElaborator.ElaborateAtSite(
            cell, default, rng, siteIndex: 0, figureLength: 2, degree: 1);
        var (tooShort, _, maskShort) = CellElaborator.ElaborateAtSite(
            cell, default, rng, siteIndex: 1, figureLength: 1, degree: 1);

        Assert.Equal(cell, atZero);
        Assert.Equal(cell, tooShort);
        Assert.True(maskZero.IsEmpty);
        Assert.True(maskShort.IsEmpty);
        Assert.Equal(0, rng.Draws);
    }

    // ── Direction preference (corpus cell treatment, 2026-09-04) ───────────

    [Fact]
    public void LowerPreferenceOne_EveryFigureEndsBelowTheElaboratedNote()
    {
        // Single-site cell [3, 0]: the elaborated note is 0, and the inserted
        // figure's last note (the one before the authored 0) is its terminal.
        for (int seed = 0; seed < 200; seed++)
        {
            var (pitches, _, _) = CellElaborator.ElaborateAtSite(
                [3, 0], default, new Random(seed), siteIndex: 1,
                figureLength: 2 + seed % 4, degree: 3, lowerNeighborPreference: 1.0);
            Assert.Equal(-1, pitches[^2]);
        }
    }

    [Fact]
    public void LowerPreferenceZero_EveryFigureEndsAboveTheElaboratedNote()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var (pitches, _, _) = CellElaborator.ElaborateAtSite(
                [3, 0], default, new Random(seed), siteIndex: 1,
                figureLength: 2 + seed % 4, degree: 3, lowerNeighborPreference: 0.0);
            Assert.Equal(1, pitches[^2]);
        }
    }

    [Fact]
    public void LowerPreferenceHalf_DrawsNoDirectionRng()
    {
        // Exactly 0.5 means no preference: the direction draw is skipped and the
        // walk itself settles the terminal side.
        var neutral = new CountingRandom(11);
        CellElaborator.ElaborateAtSite([3, 0], default, neutral, 1, 2, 1,
            lowerNeighborPreference: 0.5);

        var directed = new CountingRandom(11);
        CellElaborator.ElaborateAtSite([3, 0], default, directed, 1, 2, 1,
            lowerNeighborPreference: 0.56);

        Assert.Equal(neutral.Draws + 1, directed.Draws);
    }

    // ── Corpus-shaped draws (D280 second amendment) ────────────────────────

    [Fact]
    public void DrawFigureLength_RespectsTheExtentCap_AndFavorsTheTwoNoteFigure()
    {
        var counts = new Dictionary<int, int>();
        var rng = new Random(5);
        for (int i = 0; i < 4000; i++)
        {
            int len = CellElaborator.DrawFigureLength(rng, extent: 4);
            counts[len] = counts.GetValueOrDefault(len) + 1;
            Assert.InRange(len, 2, 4);
        }

        // Corpus size distribution: 2 tones 89.4%, 3 tones 9.4%, deeper 1.2%.
        Assert.InRange(counts.GetValueOrDefault(2) / 4000.0, 0.85, 0.93);
        Assert.InRange(counts.GetValueOrDefault(3) / 4000.0, 0.06, 0.13);
        Assert.True(counts.GetValueOrDefault(4) > 0, "the deep tail never drew");
    }

    [Fact]
    public void DrawFigureLength_ExtentTwo_AlwaysTwo_NoRngDrawn()
    {
        var rng = new CountingRandom(9);
        for (int i = 0; i < 20; i++)
            Assert.Equal(2, CellElaborator.DrawFigureLength(rng, extent: 2));
        Assert.Equal(0, rng.Draws);
    }

    [Fact]
    public void DrawInsertionSite_FavorsTheSiteOnTheFinal()
    {
        // A five-tone cell with distinct pitches: collapsed distances to the
        // final are 3,2,1,0 for sites 1..4. The corpus's largest position class
        // (35.3%) is distance 0 — the figure decorating the final itself.
        ImmutableArray<int> cell = [4, 3, 2, 1, 0];
        var counts = new int[cell.Length];
        var rng = new Random(13);
        for (int i = 0; i < 4000; i++)
            counts[CellElaborator.DrawInsertionSite(cell, rng)]++;

        Assert.Equal(0, counts[0]); // the opening is never a site
        Assert.InRange(counts[4] / 4000.0, 0.30, 0.41); // distance 0: 35.3%
        Assert.InRange(counts[3] / 4000.0, 0.11, 0.20); // distance 1: 15.2%
        // The 4+ bucket (32.5%) has no exact site in a cell this short; it
        // falls to the nearest available distance, 3 — site 1 carries its own
        // 7.3% plus that mass.
        Assert.InRange(counts[1] / 4000.0, 0.33, 0.47);
    }

    [Fact]
    public void DrawInsertionSite_CollapsesRepeatedTones_WhenMeasuringDistance()
    {
        // [3, 2, 0, 0]: the doubled final is ONE collapsed sounding, so site 2
        // and site 3 both sit at collapsed distance 0 and split that bucket.
        ImmutableArray<int> cell = [3, 2, 0, 0];
        var counts = new int[cell.Length];
        var rng = new Random(17);
        for (int i = 0; i < 3000; i++)
            counts[CellElaborator.DrawInsertionSite(cell, rng)]++;

        Assert.True(counts[2] > 0 && counts[3] > 0,
            "both distance-0 sites should receive draws");
    }

    // ── Parameter scope ────────────────────────────────────────────────────

    [Fact]
    public void BeginScope_SetsAndRestoresTheAmbientDials()
    {
        double priorShare = CellElaborationParameters.TargetFigureShare;
        int priorExtent = CellElaborationParameters.Extent;
        int priorDegree = CellElaborationParameters.Degree;
        double priorLower = CellElaborationParameters.LowerNeighborPreference;
        double priorQuick = CellElaborationParameters.QuickDeliveryShare;

        using (CellElaborationParameters.BeginScope(0.6, 3, 2, 0.7, 0.2))
        {
            Assert.Equal(0.6, CellElaborationParameters.TargetFigureShare);
            Assert.Equal(3, CellElaborationParameters.Extent);
            Assert.Equal(2, CellElaborationParameters.Degree);
            Assert.Equal(0.7, CellElaborationParameters.LowerNeighborPreference);
            Assert.Equal(0.2, CellElaborationParameters.QuickDeliveryShare);
        }

        Assert.Equal(priorShare, CellElaborationParameters.TargetFigureShare);
        Assert.Equal(priorExtent, CellElaborationParameters.Extent);
        Assert.Equal(priorDegree, CellElaborationParameters.Degree);
        Assert.Equal(priorLower, CellElaborationParameters.LowerNeighborPreference);
        Assert.Equal(priorQuick, CellElaborationParameters.QuickDeliveryShare);
    }

    // ── Recipe persistence (seed-reproducibility contract) ────────────────

    [Fact]
    public void Build_CapturesSuiteCellElaborationDials()
    {
        var suite = new ChantSuiteNode
        {
            CellElaborationDial = 0.7,
            CellElaborationExtent = 3,
            CellElaborationDegree = 2,
            CellElaborationLowerPreference = 0.8,
            CellElaborationQuickDeliveryShare = 0.25
        };

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 42, RhythmApproach.PseudoMetric,
            "System", "Test", null, null);

        Assert.Equal(0.7, recipe.CellElaborationDial);
        Assert.Equal(3, recipe.CellElaborationExtent);
        Assert.Equal(2, recipe.CellElaborationDegree);
        Assert.Equal(0.8, recipe.CellElaborationLowerPreference);
        Assert.Equal(0.25, recipe.CellElaborationQuickDeliveryShare);
    }

    [Fact]
    public void Dials_SurviveJsonRoundTrip_AndApplyToSuite()
    {
        var suite = new ChantSuiteNode
        {
            CellElaborationDial = 0.4,
            CellElaborationExtent = 5,
            CellElaborationDegree = 3,
            CellElaborationLowerPreference = 0.3,
            CellElaborationQuickDeliveryShare = 0.9
        };

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 7, RhythmApproach.PseudoMetric,
            "System", "Test", null, null);

        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);
        Assert.NotNull(reloaded);

        var restored = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(restored, reloaded!);

        Assert.Equal(0.4, restored.CellElaborationDial);
        Assert.Equal(5, restored.CellElaborationExtent);
        Assert.Equal(3, restored.CellElaborationDegree);
        Assert.Equal(0.3, restored.CellElaborationLowerPreference);
        Assert.Equal(0.9, restored.CellElaborationQuickDeliveryShare);
    }

    [Fact]
    public void LegacyRecipeWithoutDials_MapsToTheOldWorld_NotTheCorpusDefaults()
    {
        // A recipe from before these fields existed was generated with the
        // feature inert and every figure syllable-paced. ApplyToSuite maps the
        // missing values to that old world EXPLICITLY — keeping the suite's
        // corpus defaults would change a stored melody's regeneration. (Recipes
        // stored under the pre-2026-09-04 per-site dial meaning were all deleted
        // at his order; only the field-missing case needs a mapping.)
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"Seed\":5}");

        Assert.NotNull(reloaded);
        Assert.Null(reloaded!.CellElaborationDial);
        Assert.Null(reloaded.CellElaborationExtent);
        Assert.Null(reloaded.CellElaborationDegree);
        Assert.Null(reloaded.CellElaborationLowerPreference);
        Assert.Null(reloaded.CellElaborationQuickDeliveryShare);

        var restored = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(restored, reloaded);

        Assert.Equal(0.0, restored.CellElaborationDial);
        Assert.Equal(0.5, restored.CellElaborationLowerPreference);
        Assert.Equal(0.0, restored.CellElaborationQuickDeliveryShare);
    }

    [Fact]
    public void FreshSuite_CarriesTheCorpusDefaults()
    {
        var suite = new ChantSuiteNode();
        Assert.Equal(ChantSuiteNode.CorpusDefaultCellElaborationDial, suite.CellElaborationDial);
        Assert.Equal(0.548, suite.CellElaborationDial);
        Assert.Equal(4, suite.CellElaborationExtent);
        Assert.Equal(1, suite.CellElaborationDegree);
        Assert.Equal(0.56, suite.CellElaborationLowerPreference);
        Assert.Equal(0.394, suite.CellElaborationQuickDeliveryShare);
    }
}

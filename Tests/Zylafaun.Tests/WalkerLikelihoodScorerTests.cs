using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Serialization.Dtos;
using Zylafaun.Views.Controls.StructuralTimeline;
using HardRule = Zylafaun.Services.Generators.GregorianChant.Stochastic.StochasticWordGenerator.HardRuleFailure;

namespace Zylafaun.Tests;

// Shares the non-parallel collection with the golden-vector test so the global
// conjunct/repercussion dials stay stable while these tests set them.
[Collection("WalkerGolden")]
public class WalkerLikelihoodScorerTests
{
    private static ImmutableArray<int> Deg(params int[] d) => [.. d];

    // Mirrors the authored gate's policy: reject only on never-acceptable grammar truths.
    private static bool HasNeverAcceptable(SequenceLikelihood lk) =>
        lk.Notes.Any(n => !n.Legal && n.FailedRule is { } r
            && StochasticWordGenerator.IsNeverAcceptable(r));

    // ── Drift guard (the single-authority enforcement) ─────────────────────────────
    // Every note the WALKER emits is, by construction, hard-legal. Replaying those words
    // through the shared evaluator (matched to the walker's strict conjunct regime) must
    // therefore flag ZERO illegal notes. If the evaluator's hard filters ever drift from
    // the walker's, some walker-emitted note becomes "illegal" here and this fails.
    [Fact]
    public void Scorer_FlagsNoWalkerEmittedNoteAsIllegal()
    {
        double priorConj = ConjunctDominanceParameters.Dial;
        double priorRep = RepercussionParameters.Dial;
        try
        {
            // Pin the walker to the strictest conjunct regime (4,1) — the scorer's default —
            // and disable repercussion forcing, so walker and scorer share an identical
            // hard-filter configuration.
            ConjunctDominanceParameters.Dial = 1.0;
            RepercussionParameters.Dial = 0.0;

            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int mode = 1; mode <= 8; mode++)
                {
                    for (int seed = 0; seed < 12; seed++)
                    {
                        // D248: figures off — the scorer's contract covers the SAMPLED
                        // walk; a corpus initium figure is authored material the scorer
                        // may legitimately flag (stated limit of the D248 landing).
                        var word = StochasticWordGenerator.Generate(
                            mode, kind, TextureState.SemiOrnate, null, 8, new Random(seed),
                            parameters: WalkerParameters.Default with
                            {
                                Opening = WalkerParameters.Default.Opening with { UseCorpusInitiumFigures = false }
                            });
                        if (word.IsDefaultOrEmpty) continue;

                        var lk = StochasticWordGenerator.ScoreLikelihood(
                            mode, kind, TextureState.SemiOrnate, word);

                        Assert.True(lk.IllegalNoteCount == 0,
                            $"Walker word {kind} mode {mode} seed {seed} [{string.Join(",", word)}] " +
                            $"flagged {lk.IllegalNoteCount} illegal: " +
                            string.Join("; ", lk.Notes.Where(n => !n.Legal)
                                .Select(n => $"idx{n.Index}={n.Degree}:{n.FailedRule}")));
                    }
                }
            }
        }
        finally
        {
            ConjunctDominanceParameters.Dial = priorConj;
            RepercussionParameters.Dial = priorRep;
        }
    }

    // ── Bad-shape regressions (the leaks the stateless analyzer misses) ─────────────

    [Fact]
    public void DGC_StackedFourths_FlaggedConsecutiveLeap()
    {
        // mode 1: D=0, G=3, C=6 — two ascending fourths. The walker bans consecutive
        // leaps; the authored-word gate did not, which is how D-G-C reached m32.
        var lk = StochasticWordGenerator.ScoreLikelihood(
            1, MelodicSegmentKind.Termination, TextureState.SemiOrnate, Deg(0, 3, 6));

        Assert.True(lk.IllegalNoteCount > 0);
        Assert.Equal(HardRule.ConsecutiveLeap, lk.Notes[2].FailedRule);
    }

    [Fact]
    public void FAEG_Angularity_FlaggedByConjunctDominance()
    {
        // mode 1: F=2, A=4, E=1, G=3 — three disjunct intervals in a row (no stepwise
        // relief). Caught by the conjunct-dominance budget at the strict regime.
        var lk = StochasticWordGenerator.ScoreLikelihood(
            1, MelodicSegmentKind.Termination, TextureState.SemiOrnate, Deg(2, 4, 1, 3));

        Assert.True(lk.IllegalNoteCount > 0);
        Assert.Contains(lk.Notes, n => n.FailedRule == HardRule.ConjunctDominance);
    }

    [Fact]
    public void ACBbED_Termination_FlaggedTritone()
    {
        // mode 1: A=4, C=6, B♭=5, E=1, D=0 — the documented B♭→E diabolus (ISS-055).
        var lk = StochasticWordGenerator.ScoreLikelihood(
            1, MelodicSegmentKind.Termination, TextureState.SemiOrnate, Deg(4, 6, 5, 1, 0));

        Assert.True(lk.IllegalNoteCount > 0);
        Assert.Equal(HardRule.Tritone, lk.Notes[3].FailedRule);
    }

    [Fact]
    public void ADA_DoubleFifthBounce_FlaggedConsecutiveLeap()
    {
        // mode 1: A=4, D=0, A=4 — a descending fifth answered by an ascending fifth.
        var lk = StochasticWordGenerator.ScoreLikelihood(
            1, MelodicSegmentKind.Termination, TextureState.SemiOrnate, Deg(4, 0, 4));

        Assert.True(lk.IllegalNoteCount > 0);
        Assert.Equal(HardRule.ConsecutiveLeap, lk.Notes[2].FailedRule);
    }

    [Fact]
    public void CleanStepwiseWord_ScoresLegal_WithFiniteSurprisal()
    {
        // A plain conjunct ascent/descent must be fully legal and finitely surprising.
        var lk = StochasticWordGenerator.ScoreLikelihood(
            1, MelodicSegmentKind.Body, TextureState.SemiOrnate, Deg(0, 1, 2, 3, 2, 1, 0));

        Assert.Equal(0, lk.IllegalNoteCount);
        Assert.All(lk.Notes, n => Assert.True(double.IsFinite(n.Surprisal)));
        Assert.True(lk.MeanSurprisal >= 0.0);
    }

    [Fact]
    public void OutOfAmbitusNote_FlaggedAmbitus()
    {
        // Degree 99 is far outside any modal ambitus pool.
        var lk = StochasticWordGenerator.ScoreLikelihood(
            1, MelodicSegmentKind.Body, TextureState.SemiOrnate, Deg(0, 1, 99));

        Assert.True(lk.IllegalNoteCount > 0);
        Assert.Equal(HardRule.Ambitus, lk.Notes[2].FailedRule);
    }

    // ── Corpus-positive calibration (the scorer must not reject authentic chant) ────
    [Fact]
    public void CorpusWords_AreMostlyLegal()
    {
        double priorRep = RepercussionParameters.Dial;
        try
        {
            RepercussionParameters.Dial = 0.0;
            int total = 0, fullyLegal = 0;

            for (int mode = 1; mode <= 8; mode++)
            {
                var candidates = ChantCorpusHydrator.QueryCorpusWords(
                    mode, contour: null, minNotes: 3, maxNotes: 12, requireCadence: null);

                foreach (var c in candidates.Take(60))
                {
                    if (c.Degrees.IsDefaultOrEmpty) continue;
                    total++;
                    var lk = StochasticWordGenerator.ScoreLikelihood(
                        mode, MelodicSegmentKind.Body, TextureState.SemiOrnate, c.Degrees);
                    if (lk.IllegalNoteCount == 0) fullyLegal++;
                }
            }

            // Corpus may be unavailable in some environments — only assert when we got data.
            if (total > 0)
            {
                double legalFraction = (double)fullyLegal / total;
                Assert.True(legalFraction >= 0.4,
                    $"Only {fullyLegal}/{total} ({legalFraction:P0}) corpus words scored fully legal; " +
                    "the scorer may be rejecting authentic chant (false positives).");
            }
        }
        finally
        {
            RepercussionParameters.Dial = priorRep;
        }
    }

    // ── On-demand asset scoring (degrees read from the recipe, never from MIDI) ─────

    [Fact]
    public void ScoreAsset_ReadsDegreesFromRecipe_AndFlagsBadWord()
    {
        var recipe = new ChantGenerationRecipe();
        recipe.Suite.Children.Add(new ChantTimelineNodeSnapshot
        {
            Kind = "Word",
            LastSchematic = new ChantSchematicDto
            {
                Degrees = new() { 0, 3, 6 }, // D-G-C stacked fourths
                Mode = 1,
                SegmentKind = "Termination",
                Texture = "SemiOrnate",
            },
        });

        var asset = new MelodyAsset
        {
            Bars = ImmutableArray<ChannelBar>.Empty,
            ResourceNameId = "test",
            Recipe = recipe,
        };

        var result = StochasticWordGenerator.ScoreAsset(asset);

        Assert.True(result.HadRecipe);
        Assert.Single(result.Words);
        Assert.True(result.TotalIllegalNotes > 0);
    }

    [Fact]
    public void ScoreAsset_NoRecipe_ReportsHadRecipeFalse_WithoutTouchingMidi()
    {
        var asset = new MelodyAsset
        {
            Bars = ImmutableArray<ChannelBar>.Empty,
            ResourceNameId = "imported",
            // Recipe deliberately unset (hand-authored / imported melody).
        };

        var result = StochasticWordGenerator.ScoreAsset(asset);

        Assert.False(result.HadRecipe);
        Assert.Empty(result.Words);
    }

    // ── Enforce-config validation (conjunct density OFF, as the authored gate uses) ──

    [Fact]
    public void EnforceConfig_StillCatches_DGC_and_FAEG()
    {
        // The authored gate (ViolatesHardCentoGrammar) scores with conjunct-dominance
        // disabled (budget -1) so it never re-walks legitimately dense corpus words. Both
        // motivating shapes must still be rejected by DIAL-INDEPENDENT rules.
        var dgc = StochasticWordGenerator.ScoreLikelihood(
            1, MelodicSegmentKind.Termination, TextureState.SemiOrnate, Deg(0, 3, 6),
            conjunctWindow: 0, conjunctBudget: -1);
        Assert.True(HasNeverAcceptable(dgc), "D-G-C must be rejected by the gate (consecutive leap)");

        var faeg = StochasticWordGenerator.ScoreLikelihood(
            1, MelodicSegmentKind.Termination, TextureState.SemiOrnate, Deg(2, 4, 1, 3),
            conjunctWindow: 0, conjunctBudget: -1);
        Assert.True(HasNeverAcceptable(faeg), "F-A-E-G must be rejected by the gate (leap-heal)");
    }

    [Fact]
    public void CorpusWords_MostlyPassTheEnforceGate()
    {
        // The enforce gate must not re-walk authentic chant wholesale. With density off,
        // corpus words should overwhelmingly pass the dial-independent hard rules.
        double priorRep = RepercussionParameters.Dial;
        try
        {
            RepercussionParameters.Dial = 0.0;
            int total = 0, pass = 0;

            for (int mode = 1; mode <= 8; mode++)
            {
                var candidates = ChantCorpusHydrator.QueryCorpusWords(
                    mode, contour: null, minNotes: 3, maxNotes: 12, requireCadence: null);

                foreach (var c in candidates.Take(60))
                {
                    if (c.Degrees.IsDefaultOrEmpty) continue;
                    total++;
                    var lk = StochasticWordGenerator.ScoreLikelihood(
                        mode, MelodicSegmentKind.Body, TextureState.SemiOrnate, c.Degrees,
                        conjunctWindow: 0, conjunctBudget: -1);
                    if (!HasNeverAcceptable(lk)) pass++;
                }
            }

            if (total > 0)
            {
                double passFraction = (double)pass / total;
                Assert.True(passFraction >= 0.85,
                    $"Enforce gate passed only {pass}/{total} ({passFraction:P0}) corpus words; " +
                    "it may be re-walking authentic chant too aggressively.");
            }
        }
        finally
        {
            RepercussionParameters.Dial = priorRep;
        }
    }
}

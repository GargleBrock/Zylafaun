using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Role correctness for the Preparatio (FUNC-PREP-02 / ISS-074): a Preparatio
/// with no closure word after it in its phrase has nothing to prepare and is
/// reclassified to a Mediatio. Covers the pure resolver, the analyzer's
/// sequence-scoped detection, and the orchestrator integration.
/// </summary>
public class PreparationRoleResolverTests
{
    // ── PreparationRoleResolver (pure) ──────────────────────────────────────

    [Fact]
    public void Preparatio_FollowedByTermination_StaysAPreparatio()
    {
        var words = new[]
        {
            Word(MelodicSegmentKind.Preparatio),
            Word(MelodicSegmentKind.Termination),
        };

        int flipped = PreparationRoleResolver.ResolveStrandedPreparations(words);

        Assert.Equal(0, flipped);
        Assert.Equal(MelodicSegmentKind.Preparatio, words[0].SegmentKind);
    }

    [Fact]
    public void Preparatio_WithNoClosureAfter_BecomesAMediatio()
    {
        // Phrase-final Preparatio (nothing after) and Preparatio→Tenor (no closure
        // after) are both stranded — the canonical ISS-074 cases.
        var phraseFinal = new[] { Word(MelodicSegmentKind.Tenor), Word(MelodicSegmentKind.Preparatio) };
        var prepThenTenor = new[] { Word(MelodicSegmentKind.Preparatio), Word(MelodicSegmentKind.Tenor) };

        Assert.Equal(1, PreparationRoleResolver.ResolveStrandedPreparations(phraseFinal));
        Assert.Equal(MelodicSegmentKind.Mediatio, phraseFinal[1].SegmentKind);

        Assert.Equal(1, PreparationRoleResolver.ResolveStrandedPreparations(prepThenTenor));
        Assert.Equal(MelodicSegmentKind.Mediatio, prepThenTenor[0].SegmentKind);
    }

    [Fact]
    public void OnlyTheStrandedPreparation_IsFlipped()
    {
        // First Preparatio prepares the Termination (kept); the second has nothing
        // after it (flipped).
        var words = new[]
        {
            Word(MelodicSegmentKind.Preparatio),
            Word(MelodicSegmentKind.Termination),
            Word(MelodicSegmentKind.Preparatio),
        };

        Assert.Equal(1, PreparationRoleResolver.ResolveStrandedPreparations(words));
        Assert.Equal(MelodicSegmentKind.Preparatio, words[0].SegmentKind);
        Assert.Equal(MelodicSegmentKind.Mediatio, words[2].SegmentKind);
    }

    // ── FUNC-PREP-02 analyzer detection (sequence-scoped) ───────────────────

    [Fact]
    public void Analyzer_FindsStrandedPreparation_ByPhraseSequence()
    {
        var stranded = FunctionalConformanceAnalyzer.FindUnresolvedPreparations(new[]
        {
            MelodicSegmentKind.Tenor,
            MelodicSegmentKind.Preparatio, // index 1 — no closure after
            MelodicSegmentKind.Tenor,
        });
        Assert.Equal(new[] { 1 }, stranded);

        var clean = FunctionalConformanceAnalyzer.FindUnresolvedPreparations(new[]
        {
            MelodicSegmentKind.Preparatio,
            MelodicSegmentKind.Termination,
        });
        Assert.Empty(clean);
    }

    // ── Orchestrator integration ────────────────────────────────────────────

    [Fact]
    public void Orchestrator_ReclassifiesStrandedPreparatio_BeforeRealization()
    {
        var prep = Projector(MelodicSegmentKind.Preparatio, seed: 1);
        var tenor = Projector(MelodicSegmentKind.Tenor, seed: 2);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { prep, tenor }, mode: 1);

        Assert.Equal(MelodicSegmentKind.Mediatio, prep.SegmentKind);
    }

    [Fact]
    public void Orchestrator_LeavesAGenuinePreparatio_Intact()
    {
        var prep = Projector(MelodicSegmentKind.Preparatio, seed: 3);
        var term = Projector(MelodicSegmentKind.Termination, seed: 4);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { prep, term }, mode: 1);

        Assert.Equal(MelodicSegmentKind.Preparatio, prep.SegmentKind);
    }

    private static ChantWordProjector Word(MelodicSegmentKind kind) => new() { SegmentKind = kind };

    private static ChantWordProjector Projector(MelodicSegmentKind kind, int seed) => new()
    {
        SegmentKind = kind,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Stochastic,
        Mode = 1,
        FinalisMidi = 62,
        Rng = new System.Random(seed)
    };
}

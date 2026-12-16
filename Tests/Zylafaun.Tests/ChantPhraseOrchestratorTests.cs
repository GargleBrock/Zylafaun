using System;
using System.Collections.Generic;
using System.Threading;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

public class ChantPhraseOrchestratorTests
{
    // ═══════════════════════════════════════════════════════════════
    // Basic orchestration — phrase with obligation state
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ProjectPhrase_AllWordsProduceOutput()
    {
        var cwds = CreateWordProjectors(mode: 1, count: 3, seed: 42);

        int produced = ChantPhraseOrchestrator.ProjectPhrase(cwds, mode: 1).Produced;

        Assert.Equal(3, produced);
        foreach (var cwd in cwds)
        {
            Assert.NotNull(cwd.Output);
            Assert.False(cwd.Output!.Degrees.IsDefaultOrEmpty);
        }
    }

    [Fact]
    public void ProjectPhrase_SetsObligationStateOnEachWord()
    {
        var cwds = CreateWordProjectors(mode: 1, count: 3, seed: 100);

        ChantPhraseOrchestrator.ProjectPhrase(cwds, mode: 1);

        // The orchestrator wires ObligationState into each CWD
        foreach (var cwd in cwds)
        {
            Assert.NotNull(cwd.ObligationState);
        }
    }

    [Fact]
    public void ProjectPhrase_EmptyList_ReturnsZero()
    {
        int produced = ChantPhraseOrchestrator.ProjectPhrase([], mode: 1).Produced;

        Assert.Equal(0, produced);
    }

    [Fact]
    public void ProjectPhrase_SingleWord_Succeeds()
    {
        var cwds = CreateWordProjectors(mode: 1, count: 1, seed: 55);

        int produced = ChantPhraseOrchestrator.ProjectPhrase(cwds, mode: 1).Produced;

        Assert.Equal(1, produced);
        Assert.NotNull(cwds[0].Output);
    }

    // ═══════════════════════════════════════════════════════════════
    // Chant-section accumulation — multi-phrase tracking
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ProjectPhrase_WithChantSectionState_AdvancesCompletedPhrases()
    {
        var contract = ModalContract.Get(1);
        var chantSectionState = new ChantSectionObligationState(contract, totalPhrases: 3);

        var phrase1 = CreateWordProjectors(mode: 1, count: 2, seed: 10);
        ChantPhraseOrchestrator.ProjectPhrase(phrase1, mode: 1, chantSectionState);
        Assert.Equal(1, chantSectionState.CompletedPhrases);

        var phrase2 = CreateWordProjectors(mode: 1, count: 2, seed: 20);
        ChantPhraseOrchestrator.ProjectPhrase(phrase2, mode: 1, chantSectionState);
        Assert.Equal(2, chantSectionState.CompletedPhrases);

        var phrase3 = CreateWordProjectors(mode: 1, count: 2, seed: 30);
        ChantPhraseOrchestrator.ProjectPhrase(phrase3, mode: 1, chantSectionState);
        Assert.Equal(3, chantSectionState.CompletedPhrases);
    }

    [Fact]
    public void ProjectPhrase_WithChantSectionState_AccumulatesVisits()
    {
        var contract = ModalContract.Get(1);
        var chantSectionState = new ChantSectionObligationState(contract, totalPhrases: 2);

        // Generate enough phrases that the tenor (degree 4 in mode 1) should be visited
        var phrase1 = CreateWordProjectors(mode: 1, count: 4, seed: 42);
        ChantPhraseOrchestrator.ProjectPhrase(phrase1, mode: 1, chantSectionState);

        var phrase2 = CreateWordProjectors(mode: 1, count: 4, seed: 84);
        ChantPhraseOrchestrator.ProjectPhrase(phrase2, mode: 1, chantSectionState);

        // After multiple phrases, the chant section should have observed some ambitus
        Assert.True(chantSectionState.ObservedAmbitus > 0,
            "Chant section should have observed some pitch range across two phrases.");
    }

    // ═══════════════════════════════════════════════════════════════
    // All 8 modes — basic smoke test
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void ProjectPhrase_AllModes_ProducesOutput(int mode)
    {
        var cwds = CreateWordProjectors(mode, count: 3, seed: mode * 100);

        int produced = ChantPhraseOrchestrator.ProjectPhrase(cwds, mode).Produced;

        Assert.True(produced > 0, $"Mode {mode}: no words produced output.");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void ProjectPhrase_AllModes_OutputWithinAmbitus(int mode)
    {
        var contract = ModalContract.Get(mode);
        var cwds = CreateWordProjectors(mode, count: 3, seed: mode * 200);

        ChantPhraseOrchestrator.ProjectPhrase(cwds, mode);

        foreach (var cwd in cwds)
        {
            if (cwd.Output is null)
                continue;

            foreach (int d in cwd.Output.Degrees)
            {
                Assert.True(d >= contract.AmbitusFloor && d <= contract.Ambitusceiling,
                    $"Mode {mode}: degree {d} outside [{contract.AmbitusFloor}, {contract.Ambitusceiling}]");
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Cancellation support
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ProjectPhrase_Cancellation_ThrowsOperationCanceled()
    {
        var cts = new CancellationTokenSource();
        cts.Cancel();

        var cwds = CreateWordProjectors(mode: 1, count: 3, seed: 42);

        Action act = () =>
            ChantPhraseOrchestrator.ProjectPhrase(cwds, mode: 1, cancellationToken: cts.Token);
        Assert.Throws<OperationCanceledException>(act);
    }

    // ═══════════════════════════════════════════════════════════════
    // Segment variety — mixed segment kinds
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ProjectPhrase_MixedSegments_AllProduceOutput()
    {
        var segments = new[]
        {
            MelodicSegmentKind.Initium,
            MelodicSegmentKind.Tenor,
            MelodicSegmentKind.Mediatio,
            MelodicSegmentKind.ConjunctiveClosure
        };

        var cwds = new List<ChantWordProjector>();
        var rng = new Random(42);
        foreach (var seg in segments)
        {
            cwds.Add(new ChantWordProjector
            {
                SegmentKind = seg,
                Texture = TextureState.SemiOrnate,
                Hint = RealizationHint.Stochastic,
                Mode = 1,
                FinalisMidi = 62,
                Rng = rng
            });
        }

        int produced = ChantPhraseOrchestrator.ProjectPhrase(cwds, mode: 1).Produced;

        Assert.Equal(4, produced);
    }

    // ═══════════════════════════════════════════════════════════════
    // Mediatio promotion — at most one Mediatio per phrase
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ProjectPhrase_TwoMediatioWords_BothKeepTheirRole()
    {
        // D532 (2026-11-19): every Mediatio-kind word in a phrase keeps the Mediatio role (and
        // its cell); before, the cadential-event spec let only one through and demoted the
        // other to InternalCadentialEvent.
        var rng = new Random(123);
        var cwds = new List<ChantWordProjector>
        {
            new() { SegmentKind = MelodicSegmentKind.Initium,  Texture = TextureState.SemiOrnate, Hint = RealizationHint.Stochastic, Mode = 1, FinalisMidi = 62, Rng = rng },
            new() { SegmentKind = MelodicSegmentKind.Mediatio, Texture = TextureState.SemiOrnate, Hint = RealizationHint.Stochastic, Mode = 1, FinalisMidi = 62, Rng = rng, EndAnchorDegree = 4 },
            new() { SegmentKind = MelodicSegmentKind.Body,     Texture = TextureState.SemiOrnate, Hint = RealizationHint.Stochastic, Mode = 1, FinalisMidi = 62, Rng = rng },
            new() { SegmentKind = MelodicSegmentKind.Mediatio, Texture = TextureState.SemiOrnate, Hint = RealizationHint.Stochastic, Mode = 1, FinalisMidi = 62, Rng = rng, EndAnchorDegree = 4 },
            new() { SegmentKind = MelodicSegmentKind.Termination, Texture = TextureState.SemiOrnate, Hint = RealizationHint.Stochastic, Mode = 1, FinalisMidi = 62, Rng = rng, EndAnchorDegree = 0 },
        };

        ChantPhraseOrchestrator.ProjectPhrase(cwds, mode: 1);

        int mediatioCount = 0;
        int demotedMediatioWords = 0;
        foreach (var cwd in cwds)
        {
            if (cwd.CadentialRole == CadentialEventRole.Mediatio) mediatioCount++;
            if (cwd.SegmentKind == MelodicSegmentKind.Mediatio
                && cwd.CadentialRole == CadentialEventRole.InternalCadentialEvent)
            {
                demotedMediatioWords++;
            }
        }
        Assert.Equal(2, mediatioCount);
        Assert.Equal(0, demotedMediatioWords);
        Assert.Equal(CadentialEventRole.Terminatio, cwds[^1].CadentialRole);
    }

    // ═══════════════════════════════════════════════════════════════
    // Helpers
    // ═══════════════════════════════════════════════════════════════

    private static List<ChantWordProjector> CreateWordProjectors(
        int mode, int count, int seed)
    {
        var rng = new Random(seed);
        var cwds = new List<ChantWordProjector>(count);

        var segmentCycle = new[]
        {
            MelodicSegmentKind.Initium,
            MelodicSegmentKind.Tenor,
            MelodicSegmentKind.Mediatio,
            MelodicSegmentKind.ConjunctiveClosure
        };

        for (int i = 0; i < count; i++)
        {
            cwds.Add(new ChantWordProjector
            {
                SegmentKind = segmentCycle[i % segmentCycle.Length],
                Texture = TextureState.SemiOrnate,
                Hint = RealizationHint.Stochastic,
                Mode = mode,
                FinalisMidi = mode switch
                {
                    1 or 2 => 62,
                    3 or 4 => 64,
                    5 or 6 => 65,
                    7 or 8 => 67,
                    _ => 62
                },
                Rng = rng
            });
        }

        return cwds;
    }
}

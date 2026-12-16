using System;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Tier 1 + Tier 2 obligation wiring tests. Verifies that
/// <see cref="ChantPhraseOrchestrator.ProjectPhrase"/> threads scalar
/// close/link pressure through the phrase per
/// continuity_and_obligation_model.md and that the engine's
/// BuildAccentWeights bias responds to accumulated pressure on cadential and
/// opening words.
/// </summary>
public class PhraseObligationWiringTests
{
    private static ChantWordProjector MakeWord(MelodicSegmentKind kind, int seed) => new()
    {
        SegmentKind = kind,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Stochastic,
        Mode = 1,
        FinalisMidi = 62,
        TargetDegreeCount = 3,
        Rng = new Random(seed)
    };

    // ─────────────────────────────────────────────────────────────────────
    // Tier 1: plumbing — final obligation is returned & evolves correctly
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void EmptyPhrase_ReturnsInitialObligation()
    {
        var result = ChantPhraseOrchestrator.ProjectPhrase(Array.Empty<ChantWordProjector>(), mode: 1);
        Assert.Equal(0, result.Produced);
        Assert.Equal(0.0, result.FinalObligation.Close);
        Assert.Equal(0.0, result.FinalObligation.Link);
    }

    [Fact]
    public void EmptyPhrase_PreservesInitialObligationParameter()
    {
        var initial = new ObligationState(0.4, 0.7);
        var result = ChantPhraseOrchestrator.ProjectPhrase(
            Array.Empty<ChantWordProjector>(), mode: 1,
            initialObligation: initial);
        Assert.Equal(0.4, result.FinalObligation.Close);
        Assert.Equal(0.7, result.FinalObligation.Link);
    }

    [Fact]
    public void PhraseEndingInTermination_FullyDischargesObligation()
    {
        // Tenor (PhraseComponent = StableRecitation, gen=(0,0.1)) twice, then
        // Termination (PhraseComponent = Cadential, dis=(∞,∞)). Per the spec
        // strong-cadence rule, both close and link should drop to zero.
        var words = new[]
        {
            MakeWord(MelodicSegmentKind.Tenor, 1),
            MakeWord(MelodicSegmentKind.Tenor, 2),
            MakeWord(MelodicSegmentKind.Termination, 3)
        };

        var result = ChantPhraseOrchestrator.ProjectPhrase(words, mode: 1);

        Assert.Equal(0.0, result.FinalObligation.Close);
        Assert.Equal(0.0, result.FinalObligation.Link);
    }

    [Fact]
    public void PhraseWithoutCadence_AccumulatesObligation()
    {
        // Opening (Intonation, gen=(0.2,0.4)) then two Body words
        // (PhraseComponent maps to StableRecitation, gen=(0.0, 0.1) each).
        // Final state should accumulate close=0.2, link=0.6 (no discharge).
        var words = new[]
        {
            MakeWord(MelodicSegmentKind.Initium, 10),
            MakeWord(MelodicSegmentKind.Body, 11),
            MakeWord(MelodicSegmentKind.Body, 12)
        };

        var result = ChantPhraseOrchestrator.ProjectPhrase(words, mode: 1);

        Assert.Equal(0.2, result.FinalObligation.Close, precision: 2);
        Assert.Equal(0.6, result.FinalObligation.Link, precision: 2);
    }

    [Fact]
    public void InitialObligation_IsThreadedIntoFirstWord()
    {
        // When the caller passes an initialObligation, the first word's
        // ScalarObligationAtStart should reflect it (carryover across phrase
        // boundaries, modelled by the orchestrator's caller).
        var words = new[] { MakeWord(MelodicSegmentKind.Body, 20) };
        var initial = new ObligationState(0.6, 0.3);

        ChantPhraseOrchestrator.ProjectPhrase(words, mode: 1, initialObligation: initial);

        Assert.NotNull(words[0].ScalarObligationAtStart);
        Assert.Equal(0.6, words[0].ScalarObligationAtStart!.Value.Close, precision: 2);
        Assert.Equal(0.3, words[0].ScalarObligationAtStart!.Value.Link, precision: 2);
    }

    // ─────────────────────────────────────────────────────────────────────
    // Tier 2: bias — accent weights respond to accumulated pressure
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void IsolatedProjector_NoObligation_KeepsDefaultWeights()
    {
        // Without orchestrator threading, ScalarObligationAtStart stays null,
        // so the Tier-2 bias never fires. A Termination projector should
        // produce the behavior-default final accent weight (0.9, from the
        // Terminal-category default in MelodicSegmentBehaviorRegistry).
        var w = MakeWord(MelodicSegmentKind.Termination, 30);
        w.Project();
        Assert.NotNull(w.Output);
        Assert.Equal(0.9, w.Output!.AccentWeights[^1], precision: 4);
    }

    [Fact]
    public void HighClosurePressure_BoostsTerminationFinalAccent()
    {
        // Accumulate O_close via Progressive-mapped words, then end on
        // Termination. The Termination's last note should have its final accent
        // weight nudged above the 0.9 default by the Tier-2 bias.
        // Mapping note: MelodicSegmentKind.WideBody → PhraseComponentKind.Progressive
        // (gen=(1.0, 0.7)). One WideBody pushes O_close from 0 to 1.0,
        // triggering the nudge cap (+0.1 → 1.0).
        var words = new[]
        {
            MakeWord(MelodicSegmentKind.WideBody, 40),
            MakeWord(MelodicSegmentKind.Termination, 41)
        };

        ChantPhraseOrchestrator.ProjectPhrase(words, mode: 1);

        Assert.NotNull(words[1].Output);
        // After the first word, O_close = 1.0; nudge = min(0.1, 1.0*0.05) = 0.05.
        // Termination's default final weight (0.9) + nudge (0.05) = 0.95.
        Assert.Equal(0.95, words[1].Output!.AccentWeights[^1], precision: 4);
    }

    [Fact]
    public void BiasIsBounded_NeverExceedsOne()
    {
        // Saturate close pressure via three Progressive-mapped words, then
        // Termination. Even at extreme accumulated pressure, the additive
        // nudge is capped at +0.1 and the final weight is clamped to [0, 1].
        var words = new[]
        {
            MakeWord(MelodicSegmentKind.WideBody, 50),
            MakeWord(MelodicSegmentKind.WideBody, 51),
            MakeWord(MelodicSegmentKind.WideBody, 52),
            MakeWord(MelodicSegmentKind.Termination, 53)
        };

        ChantPhraseOrchestrator.ProjectPhrase(words, mode: 1);

        Assert.NotNull(words[3].Output);
        double finalWeight = words[3].Output!.AccentWeights[^1];
        Assert.True(finalWeight <= 1.0, $"final weight {finalWeight} must not exceed 1.0");
        // Even with O_close ≥ 3.0, the nudge stays at +0.1 (Math.Min cap).
        // Termination default 0.9 + 0.1 = 1.0.
        Assert.Equal(1.0, finalWeight, precision: 4);
    }

    [Fact]
    public void BiasDisabledViaParameters_KeepsDefaultWeights()
    {
        // Master switch on ObligationBiasParameters.Current.Enabled bypasses
        // the entire Tier-2 path. With Enabled=false, even saturating O_close
        // leaves the Termination's final accent at its behavior default (0.9).
        // try/finally restores the global per the codebase's established
        // test-isolation pattern.
        var saved = ObligationBiasParameters.Current;
        ObligationBiasParameters.Current = ObligationBiasParameters.Neutral;
        try
        {
            var words = new[]
            {
                MakeWord(MelodicSegmentKind.WideBody, 60),
                MakeWord(MelodicSegmentKind.Termination, 61)
            };

            ChantPhraseOrchestrator.ProjectPhrase(words, mode: 1);

            Assert.NotNull(words[1].Output);
            Assert.Equal(0.9, words[1].Output!.AccentWeights[^1], precision: 4);
        }
        finally
        {
            ObligationBiasParameters.Current = saved;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-070 Stage 3b — the structure-layer debt pre-pass
/// (<see cref="ThesisDebtLedger"/>). Verifies the conservation law: at the Neutral
/// profile the ledger is inert (resolved == authored, byte-identical); when a phrase
/// incurs an arsis violation it ends elevated and the debt is repaid as thesis settling
/// in its successor(s); the terminal phrase never incurs (a violation can never leave a
/// unit open); and resolution is deterministic for a given seed.
/// </summary>
public class ThesisDebtLedgerTests
{
    // A run of `count` all-Neutral authored phrases.
    private static List<ArsisThesisControls> NeutralPhrases(int count) =>
        Enumerable.Range(0, count).Select(_ => ArsisThesisControls.Neutral).ToList();

    // A profile that always fires (Rate 1) and sculpts entirely on the Dynamic dimension.
    private static ThesisViolationProfile AlwaysDynamic(double weight = 0.5) => new()
    {
        Rate = 1.0,
        Sculpt = ViolationSculpt.Neutral.With(ObligationDimension.Dynamic, weight),
    };

    [Fact]
    public void Neutral_profile_is_inert_resolved_equals_authored()
    {
        var phrases = NeutralPhrases(4);
        var resolved = ThesisDebtLedger.Resolve(phrases, ThesisViolationProfile.Neutral, seed: 7);

        Assert.Equal(phrases.Count, resolved.Count);
        for (int i = 0; i < phrases.Count; i++)
            Assert.Equal(phrases[i], resolved[i]); // value-equal, byte-identical
    }

    [Fact]
    public void Empty_sculpt_incurs_nothing_even_at_full_rate()
    {
        var phrases = NeutralPhrases(4);
        var profile = new ThesisViolationProfile { Rate = 1.0, Sculpt = ViolationSculpt.Neutral };
        var resolved = ThesisDebtLedger.Resolve(phrases, profile, seed: 3);

        for (int i = 0; i < phrases.Count; i++)
            Assert.Equal(0.0, resolved[i].Dynamic.Bias, 9);
    }

    [Fact]
    public void Incurred_arsis_is_repaid_so_the_unit_nets_to_zero()
    {
        var phrases = NeutralPhrases(4);
        var resolved = ThesisDebtLedger.Resolve(phrases, AlwaysDynamic(0.5), seed: 1);

        // Conservation: across the unit, every dimension's total bias returns to zero
        // (arsis incurred == thesis repaid). Nothing is created or destroyed.
        foreach (var dim in ObligationDimensions.All)
        {
            double sum = resolved.Sum(c => c[dim].Bias);
            Assert.Equal(0.0, sum, 6);
        }
    }

    [Fact]
    public void At_least_one_phrase_leans_arsis_when_rate_is_full()
    {
        var resolved = ThesisDebtLedger.Resolve(NeutralPhrases(4), AlwaysDynamic(0.5), seed: 1);

        // Full rate + a non-terminal phrase with room ⇒ a real incurrence happened:
        // some phrase ends elevated (arsis), some other settles (thesis).
        Assert.Contains(resolved, c => c.Dynamic.Bias > 0.0);
        Assert.Contains(resolved, c => c.Dynamic.Bias < 0.0);
    }

    [Fact]
    public void Terminal_phrase_never_incurs_arsis()
    {
        // Across many seeds the last phrase may REPAY (thesis, <= 0) but must never be
        // left elevated (arsis, > 0) — a violation can never leave a unit open.
        for (int seed = 0; seed < 50; seed++)
        {
            var resolved = ThesisDebtLedger.Resolve(NeutralPhrases(4), AlwaysDynamic(0.5), seed);
            Assert.True(resolved[^1].Dynamic.Bias <= 1e-9,
                $"terminal phrase left open at seed {seed}: {resolved[^1].Dynamic.Bias}");
        }
    }

    [Fact]
    public void Single_phrase_unit_cannot_incur()
    {
        // One phrase is terminal by definition — no successor to repay into.
        var resolved = ThesisDebtLedger.Resolve(NeutralPhrases(1), AlwaysDynamic(0.5), seed: 9);
        Assert.Equal(0.0, resolved[0].Dynamic.Bias, 9);
    }

    [Fact]
    public void Resolution_is_deterministic_for_a_given_seed()
    {
        var a = ThesisDebtLedger.Resolve(NeutralPhrases(5), AlwaysDynamic(0.4), seed: 42);
        var b = ThesisDebtLedger.Resolve(NeutralPhrases(5), AlwaysDynamic(0.4), seed: 42);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Dial_weights_are_preserved_through_resolution()
    {
        // Authored phrases carrying a non-zero Dynamic weight: the ledger touches Bias
        // only, never Weight.
        var weighted = Enumerable.Range(0, 4)
            .Select(_ => ArsisThesisControls.Neutral.With(
                ObligationDimension.Dynamic, new Dial(Weight: 0.7, Bias: 0.0)))
            .ToList();
        var resolved = ThesisDebtLedger.Resolve(weighted, AlwaysDynamic(0.5), seed: 5);

        foreach (var c in resolved)
            Assert.Equal(0.7, c.Dynamic.Weight, 9);
    }

    [Fact]
    public void In_kind_repayment_stays_in_the_incurred_dimension_when_capacity_suffices()
    {
        // A small Dynamic-only debt repaid into all-Neutral successors (each with a full
        // unit of in-kind Dynamic capacity) should never spill into other dimensions.
        var resolved = ThesisDebtLedger.Resolve(NeutralPhrases(4), AlwaysDynamic(0.3), seed: 2);

        foreach (var dim in ObligationDimensions.All)
        {
            if (dim == ObligationDimension.Dynamic) continue;
            Assert.All(resolved, c => Assert.Equal(0.0, c[dim].Bias, 9));
        }
    }

    [Fact]
    public void Bias_residuals_stay_within_range()
    {
        for (int seed = 0; seed < 25; seed++)
        {
            var resolved = ThesisDebtLedger.Resolve(NeutralPhrases(6), AlwaysDynamic(0.9), seed);
            foreach (var c in resolved)
                foreach (var dim in ObligationDimensions.All)
                {
                    Assert.True(c[dim].Bias >= -1.0 - 1e-9);
                    Assert.True(c[dim].Bias <= 1.0 + 1e-9);
                }
        }
    }
}

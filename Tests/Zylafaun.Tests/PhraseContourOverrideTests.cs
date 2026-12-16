using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Per-phrase pitch-contour overrides: the apply/restore <see cref="PhraseContourScope"/>,
/// its no-op behavior for un-overridden phrases (the "don't break anything" contract),
/// and recipe round-trip of <see cref="PhraseNode.ContourOverrides"/>.
///
/// These tests mutate the process-global contour dials; each restores them in a finally
/// block, and assembly-wide test parallelization is disabled (see AssemblyTestConfig).
/// </summary>
public class PhraseContourOverrideTests
{
    [Fact]
    public void Scope_AppliesOverriddenDials_AndRestoresOnDispose()
    {
        double priorConjunct = ConjunctDominanceParameters.Dial;
        double priorRepercussion = RepercussionParameters.Dial;
        var priorObligation = ObligationBiasParameters.Current;
        try
        {
            ConjunctDominanceParameters.Dial = 1.0;
            RepercussionParameters.Dial = 0.5;
            ObligationBiasParameters.Current = ObligationBiasParameters.Default;

            var overrides = new PhraseContourOverrides
            {
                ConjunctDominanceDial = 0.2,
                RepercussionDial = 0.9,
                ObligationBias = ObligationBiasParameters.Neutral
            };

            using (PhraseContourScope.Begin(overrides))
            {
                Assert.Equal(0.2, ConjunctDominanceParameters.Dial);
                Assert.Equal(0.9, RepercussionParameters.Dial);
                Assert.Same(ObligationBiasParameters.Neutral, ObligationBiasParameters.Current);
            }

            // Restored exactly to the pre-scope values.
            Assert.Equal(1.0, ConjunctDominanceParameters.Dial);
            Assert.Equal(0.5, RepercussionParameters.Dial);
            Assert.Same(ObligationBiasParameters.Default, ObligationBiasParameters.Current);
        }
        finally
        {
            ConjunctDominanceParameters.Dial = priorConjunct;
            RepercussionParameters.Dial = priorRepercussion;
            ObligationBiasParameters.Current = priorObligation;
        }
    }

    [Theory]
    [InlineData(false)] // null override
    [InlineData(true)]  // present-but-empty override
    public void Scope_WithNoEffectiveOverride_IsNoOp(bool emptyNotNull)
    {
        double priorConjunct = ConjunctDominanceParameters.Dial;
        double priorRepercussion = RepercussionParameters.Dial;
        var priorObligation = ObligationBiasParameters.Current;
        try
        {
            ConjunctDominanceParameters.Dial = 0.73;
            RepercussionParameters.Dial = 0.31;
            var sentinel = ObligationBiasParameters.Default with { FinalAccentNudgeCap = 0.123 };
            ObligationBiasParameters.Current = sentinel;

            PhraseContourOverrides? overrides = emptyNotNull ? new PhraseContourOverrides() : null;

            using (PhraseContourScope.Begin(overrides))
            {
                // No knob is overridden — the ambient statics are untouched DURING the scope.
                Assert.Equal(0.73, ConjunctDominanceParameters.Dial);
                Assert.Equal(0.31, RepercussionParameters.Dial);
                Assert.Same(sentinel, ObligationBiasParameters.Current);
            }

            // ...and after.
            Assert.Equal(0.73, ConjunctDominanceParameters.Dial);
            Assert.Equal(0.31, RepercussionParameters.Dial);
            Assert.Same(sentinel, ObligationBiasParameters.Current);
        }
        finally
        {
            ConjunctDominanceParameters.Dial = priorConjunct;
            RepercussionParameters.Dial = priorRepercussion;
            ObligationBiasParameters.Current = priorObligation;
        }
    }

    [Fact]
    public void Scope_LeavesNonOverriddenDials_Untouched()
    {
        double priorConjunct = ConjunctDominanceParameters.Dial;
        double priorRepercussion = RepercussionParameters.Dial;
        var priorObligation = ObligationBiasParameters.Current;
        try
        {
            ConjunctDominanceParameters.Dial = 1.0;
            RepercussionParameters.Dial = 0.5;
            ObligationBiasParameters.Current = ObligationBiasParameters.Default;

            // Override ONLY the conjunct dial.
            var overrides = new PhraseContourOverrides { ConjunctDominanceDial = 0.0 };

            using (PhraseContourScope.Begin(overrides))
            {
                Assert.Equal(0.0, ConjunctDominanceParameters.Dial);
                // The un-overridden knobs keep the global value.
                Assert.Equal(0.5, RepercussionParameters.Dial);
                Assert.Same(ObligationBiasParameters.Default, ObligationBiasParameters.Current);
            }

            Assert.Equal(1.0, ConjunctDominanceParameters.Dial);
        }
        finally
        {
            ConjunctDominanceParameters.Dial = priorConjunct;
            RepercussionParameters.Dial = priorRepercussion;
            ObligationBiasParameters.Current = priorObligation;
        }
    }

    [Fact]
    public void IsEmpty_TrueOnlyWhenAllFieldsNull()
    {
        Assert.True(new PhraseContourOverrides().IsEmpty);
        Assert.False(new PhraseContourOverrides { ConjunctDominanceDial = 0.5 }.IsEmpty);
        Assert.False(new PhraseContourOverrides { RepercussionDial = 0.5 }.IsEmpty);
        Assert.False(new PhraseContourOverrides { ObligationBias = ObligationBiasParameters.Neutral }.IsEmpty);
    }

    // ── Triad-outline detection (ISS-061) ──

    [Theory]
    // A-F-E-D cadence: triad classes 4,2,0 all present, E(1) the lone passing tone.
    [InlineData(new[] { 4, 2, 1, 0 }, false, true)]
    // Bare descending arpeggio A-F-D.
    [InlineData(new[] { 4, 2, 0 }, false, true)]
    // Opening arpeggio D-F-A at the head.
    [InlineData(new[] { 0, 2, 4, 3 }, true, true)]
    // Stepwise cadence F-E-D: no fifth (class 4) → not an outline.
    [InlineData(new[] { 2, 1, 0 }, false, false)]
    // Two passing tones break the "proximate" outline (nonTriad > 1).
    [InlineData(new[] { 4, 3, 1, 0 }, false, false)]
    public void ContainsTonicTriadOutline_DetectsArpeggios(int[] degrees, bool atStart, bool expected)
    {
        Assert.Equal(expected,
            MelodicGrammarAnalyzer.ContainsTonicTriadOutline(
                ImmutableArray.Create(degrees), TriadOutlineParameters.WindowSize, atStart));
    }

    [Theory]
    // Descending cells ramp in over [0, 0.5]; certain at 0.5+.
    [InlineData(0.0, true, 0.0)]
    [InlineData(0.25, true, 0.5)]
    [InlineData(0.5, true, 1.0)]
    [InlineData(1.0, true, 1.0)]
    // Ascending rises ramp in over [0.5, 1.0]; spared up to 0.5.
    [InlineData(0.0, false, 0.0)]
    [InlineData(0.5, false, 0.0)]
    [InlineData(0.75, false, 0.5)]
    [InlineData(1.0, false, 1.0)]
    public void SuppressionProbability_IsDirectionalGradient(double strength, bool descending, double expected)
    {
        Assert.Equal(expected, TriadOutlineParameters.SuppressionProbability(strength, descending), 3);
    }

    [Fact]
    public void TriadScope_AppliesAndRestoresActiveStrengths()
    {
        double priorOpening = TriadOutlineParameters.ActiveOpeningStrength;
        double priorCadence = TriadOutlineParameters.ActiveCadenceStrength;
        try
        {
            using (TriadOutlineParameters.BeginScope(0.4, 0.9))
            {
                Assert.Equal(0.4, TriadOutlineParameters.ActiveOpeningStrength);
                Assert.Equal(0.9, TriadOutlineParameters.ActiveCadenceStrength);
            }
            Assert.Equal(priorOpening, TriadOutlineParameters.ActiveOpeningStrength);
            Assert.Equal(priorCadence, TriadOutlineParameters.ActiveCadenceStrength);
        }
        finally
        {
            TriadOutlineParameters.ActiveOpeningStrength = priorOpening;
            TriadOutlineParameters.ActiveCadenceStrength = priorCadence;
        }
    }

    [Fact]
    public void Recipe_RoundTrips_ContourOverrides_OnPhrase()
    {
        var overrides = new PhraseContourOverrides
        {
            ConjunctDominanceDial = 0.25,
            RepercussionDial = 0.8,
            ObligationBias = new ObligationBiasParameters
            {
                Enabled = false,
                FinalAccentNudgeCap = 0.2,
                FinalAccentNudgeScale = 0.1,
                OpeningAccentNudgeCap = 0.15,
                OpeningAccentNudgeScale = 0.07
            },
            TriadSuppression = new TriadSuppressionOverride
            {
                Beginning = 1.0,
                Mediatio = 0.5,
                Final = 0.9
            }
        };

        var suite = new ChantSuiteNode { NodeSeed = 1000 };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon, PhraseComponentKind.Intonation, 1.0);
        var phrase = new PhraseNode(PhraseComponentKind.Intonation, 1.0) { ContourOverrides = overrides };
        unit.Children.Add(phrase);
        suite.Children.Add(unit);

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 42, RhythmApproach.PseudoMetric, "System", "Test", null, null);

        // Persist the same way the asset does.
        string json = JsonSerializer.Serialize(recipe);
        var restored = JsonSerializer.Deserialize<ChantGenerationRecipe>(json)!;

        var freshRoot = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(freshRoot, restored);

        var rUnit = Assert.IsType<ChantUnitNode>(freshRoot.Children.Single());
        var rPhrase = Assert.IsType<PhraseNode>(rUnit.Children.Single());

        // Record value-equality proves every field survived the round-trip.
        Assert.Equal(overrides, rPhrase.ContourOverrides);
    }

    [Fact]
    public void Recipe_PhraseWithoutOverrides_RestoresNull()
    {
        var suite = new ChantSuiteNode { NodeSeed = 1 };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon, PhraseComponentKind.Intonation, 1.0);
        unit.Children.Add(new PhraseNode(PhraseComponentKind.Intonation, 1.0));
        suite.Children.Add(unit);

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 1, RhythmApproach.PseudoMetric, "System", "Test", null, null);
        string json = JsonSerializer.Serialize(recipe);
        var restored = JsonSerializer.Deserialize<ChantGenerationRecipe>(json)!;

        var freshRoot = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(freshRoot, restored);

        var rUnit = Assert.IsType<ChantUnitNode>(freshRoot.Children.Single());
        var rPhrase = Assert.IsType<PhraseNode>(rUnit.Children.Single());
        Assert.Null(rPhrase.ContourOverrides);
    }
}

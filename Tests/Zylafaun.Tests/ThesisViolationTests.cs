using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// Tests for the thesis-violation profile (ArsisThesis_DimensionalDials.md §10): the
/// among-phrases statistical control — <c>{ Rate, per-dimension Sculpt }</c> — authored
/// at the suite (default) and overridable at the chant unit (no phrase/word). Covers the
/// value types and the suite→unit persistence through <see cref="ChantGenerationRecipe"/>.
/// </summary>
public class ThesisViolationTests
{
    private static ChantGenerationRecipe BuildRecipe(ChantSuiteNode suite) =>
        ChantGenerationRecipeService.Build(
            suite, seed: 123, RhythmApproach.PseudoMetric, "System", "Test", null, null);

    [Fact]
    public void Neutral_IsNoViolation()
    {
        var p = ThesisViolationProfile.Neutral;
        Assert.Equal(0.0, p.Rate);
        Assert.Equal(ViolationSculpt.Neutral, p.Sculpt);
    }

    [Fact]
    public void Sculpt_Indexer_And_With_AreConsistent()
    {
        var sculpt = ViolationSculpt.Neutral.With(ObligationDimension.Registral, 0.8);

        Assert.Equal(0.8, sculpt[ObligationDimension.Registral]);
        Assert.Equal(0.8, sculpt.Registral);
        Assert.Equal(0.0, sculpt[ObligationDimension.Rhythmic]); // With touched only Registral
        Assert.Equal(0.0, sculpt.Dynamic);
    }

    [Fact]
    public void Sculpt_Clamped_ClampsEachWeight()
    {
        var sculpt = new ViolationSculpt { Registral = 2.0, Dynamic = -1.0 }.Clamped();
        Assert.Equal(1.0, sculpt.Registral);
        Assert.Equal(0.0, sculpt.Dynamic);
    }

    [Fact]
    public void Profile_Clamped_ClampsRateAndSculpt()
    {
        var p = new ThesisViolationProfile
        {
            Rate = 2.0,
            Sculpt = ViolationSculpt.Neutral.With(ObligationDimension.Syntactic, 3.0)
        }.Clamped();

        Assert.Equal(1.0, p.Rate);
        Assert.Equal(1.0, p.Sculpt.Syntactic);
    }

    [Fact]
    public void ValueEquality_Holds()
    {
        var a = new ThesisViolationProfile { Rate = 0.3, Sculpt = ViolationSculpt.Neutral.With(ObligationDimension.Dynamic, 0.5) };
        var b = new ThesisViolationProfile { Rate = 0.3, Sculpt = ViolationSculpt.Neutral.With(ObligationDimension.Dynamic, 0.5) };
        var c = new ThesisViolationProfile { Rate = 0.3, Sculpt = ViolationSculpt.Neutral.With(ObligationDimension.Dynamic, 0.6) };

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void Resolve_UnitOverrideWins_NullInheritsSuite()
    {
        var suite = new ThesisViolationProfile { Rate = 0.2 };
        var unit = new ThesisViolationProfile { Rate = 0.7, Sculpt = ViolationSculpt.Neutral.With(ObligationDimension.Dynamic, 0.5) };

        Assert.Equal(unit, ThesisViolationProfile.Resolve(suite, unit));
        Assert.Equal(suite, ThesisViolationProfile.Resolve(suite, null));
    }

    [Fact]
    public void SuiteDefaultAndUnitOverride_RoundTripAndRestore()
    {
        var suiteProfile = new ThesisViolationProfile
        {
            Rate = 0.3,
            Sculpt = ViolationSculpt.Neutral.With(ObligationDimension.Registral, 0.4)
        };
        var unitProfile = new ThesisViolationProfile
        {
            Rate = 0.8,
            Sculpt = ViolationSculpt.Neutral
                .With(ObligationDimension.Dynamic, 0.6)
                .With(ObligationDimension.Rhythmic, 0.2)
        };

        var suite = new ChantSuiteNode { ThesisViolation = suiteProfile };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { ThesisViolationOverride = unitProfile };
        suite.Children.Add(unit);

        var recipe = BuildRecipe(suite);
        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);

        var fresh = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(fresh, reloaded!);

        Assert.Equal(suiteProfile, fresh.ThesisViolation);
        var restoredUnit = Assert.IsType<ChantUnitNode>(fresh.Children[0]);
        Assert.Equal(unitProfile, restoredUnit.ThesisViolationOverride);
    }

    [Fact]
    public void LegacyRecipeWithoutProfile_DeserializesToNull()
    {
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"Seed\":5}");

        Assert.NotNull(reloaded);
        Assert.Null(reloaded!.Suite.ThesisViolation);
    }
}

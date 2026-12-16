using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// Verifies the conjunct-dominance dial (ISS-040) participates in the
/// seed-reproducibility contract the same way the rhythm-allocator snapshots do:
/// <see cref="ChantGenerationRecipe"/> captures the SUITE-level
/// <see cref="ChantSuiteNode.ConjunctDominanceDial"/> (the source of truth since the
/// dial moved off the process-global static) at generation and round-trips it through
/// JSON, so restoring a recipe reproduces the same melodic surface.
/// </summary>
public class ConjunctDominanceDialRecipeTests
{
    [Fact]
    public void Build_CapturesSuiteDial()
    {
        var suite = new ChantSuiteNode { ConjunctDominanceDial = 0.35 };

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 42, RhythmApproach.PseudoMetric,
            "System", "Test", null, null);

        Assert.Equal(0.35, recipe.ConjunctDominanceDial);
    }

    [Fact]
    public void Dial_SurvivesJsonRoundTrip()
    {
        var suite = new ChantSuiteNode { ConjunctDominanceDial = 0.6 };

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 7, RhythmApproach.PseudoMetric,
            "System", "Test", null, null);

        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);

        Assert.NotNull(reloaded);
        Assert.Equal(0.6, reloaded!.ConjunctDominanceDial);
    }

    [Fact]
    public void LegacyRecipeWithoutDial_DeserializesToNull()
    {
        // A recipe saved before the dial existed has no ConjunctDominanceDial
        // property; reload must yield null (→ keep the current dial), not 0
        // (which would silently flip generation to the unconstrained extreme).
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"Seed\":5}");

        Assert.NotNull(reloaded);
        Assert.Null(reloaded!.ConjunctDominanceDial);
    }
}

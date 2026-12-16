using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// Verifies the repercussion dial participates in the seed-reproducibility contract:
/// <see cref="ChantGenerationRecipe"/> captures the SUITE-level
/// <see cref="ChantSuiteNode.RepercussionDial"/> (the source of truth since the dial
/// moved off the process-global static) at generation and round-trips it through JSON,
/// so restoring a recipe reproduces the same melodic surface.
/// </summary>
public class RepercussionDialRecipeTests
{
    [Fact]
    public void Build_CapturesSuiteDial()
    {
        var suite = new ChantSuiteNode { RepercussionDial = 0.85 };

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 42, RhythmApproach.PseudoMetric,
            "System", "Test", null, null);

        Assert.Equal(0.85, recipe.RepercussionDial);
    }

    [Fact]
    public void Dial_SurvivesJsonRoundTrip()
    {
        var suite = new ChantSuiteNode { RepercussionDial = 0.25 };

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 7, RhythmApproach.PseudoMetric,
            "System", "Test", null, null);

        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);

        Assert.NotNull(reloaded);
        Assert.Equal(0.25, reloaded!.RepercussionDial);
    }

    [Fact]
    public void LegacyRecipeWithoutDial_DeserializesToNull()
    {
        // A recipe saved before the dial existed has no RepercussionDial
        // property; reload must yield null (→ keep the current dial), not 0
        // (which would silently flip generation to no-repercussion).
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"Seed\":5}");

        Assert.NotNull(reloaded);
        Assert.Null(reloaded!.RepercussionDial);
    }
}

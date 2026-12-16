using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// Verifies the per-repeat contrafactum flag (the replacement for the old suite-wide
/// contrafactum slider) participates in the seed-reproducibility / persistence contract:
/// <see cref="ChantUnitNode.ContrafactumRepeat"/> is captured on the unit snapshot,
/// round-trips through JSON, and is restored by
/// <see cref="ChantGenerationRecipeService.ApplyToSuite"/>.
/// </summary>
public class ContrafactumRepeatRecipeTests
{
    private static ChantUnitNode Unit() =>
        new(MorphologyPresetRegistry.Get(MorphologyPresetKind.CompactModal));

    [Fact]
    public void ContrafactumRepeat_SurvivesRoundTripAndApply()
    {
        var suite = new ChantSuiteNode();
        suite.Children.Add(Unit());                       // slot 0: the source
        var repeat = Unit();
        repeat.IsReprise = true;
        repeat.RepriseSourceIndex = 0;
        repeat.ContrafactumRepeat = true;                 // slot 1: a contrafactum repeat
        suite.Children.Add(repeat);

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 11, RhythmApproach.PseudoMetric, "System", "Test", null, null);

        // Captured on the unit snapshot.
        Assert.True(recipe.Suite.Children[1].ContrafactumRepeat);

        // Survives JSON.
        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);
        Assert.NotNull(reloaded);
        Assert.True(reloaded!.Suite.Children[1].ContrafactumRepeat);

        // Restored onto a fresh suite.
        var restored = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(restored, reloaded);
        var restoredRepeat = restored.Children.OfType<ChantUnitNode>().ElementAt(1);
        Assert.True(restoredRepeat.IsReprise);
        Assert.True(restoredRepeat.ContrafactumRepeat);
    }

    [Fact]
    public void LiteralRepeat_StaysLiteralAcrossRoundTrip()
    {
        // A repeat left as a literal (the default) must never silently flip to a
        // contrafactum across save/reload.
        var suite = new ChantSuiteNode();
        suite.Children.Add(Unit());
        var repeat = Unit();
        repeat.IsReprise = true;
        repeat.RepriseSourceIndex = 0;
        suite.Children.Add(repeat);                        // ContrafactumRepeat defaults to false

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 3, RhythmApproach.PseudoMetric, "System", "Test", null, null);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(
            JsonSerializer.Serialize(recipe));

        var restored = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(restored, reloaded!);
        var restoredRepeat = restored.Children.OfType<ChantUnitNode>().ElementAt(1);
        Assert.True(restoredRepeat.IsReprise);
        Assert.False(restoredRepeat.ContrafactumRepeat);
    }
}

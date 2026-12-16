using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Stage-2 persistence tests for the ISS-073 graded rest lengths: the suite-default
/// <see cref="RestLengthControls"/> and the per-unit <see cref="RestLengthOverrides"/> bag are
/// captured into <see cref="ChantGenerationRecipe"/>, survive a JSON round-trip, and restore
/// onto a fresh suite. Also covers the <c>InterChantRestChronons</c> absorb alias.
/// </summary>
public class RestLengthRecipeTests
{
    private const ulong Whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const ulong Half = ChrononTime.CHRONONS_PER_HALF_NOTE;
    private const ulong Quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static ChantGenerationRecipe BuildRecipe(ChantSuiteNode suite) =>
        ChantGenerationRecipeService.Build(
            suite, seed: 99, RhythmApproach.Solesmes,
            "System", "Test", null, null);

    [Fact]
    public void InterChantRest_IsAnAliasForRestLengthsChantUnit()
    {
        var suite = new ChantSuiteNode();
        suite.InterChantRestChronons = Whole;
        Assert.Equal(Whole, suite.RestLengths.ChantUnit);

        suite.RestLengths = suite.RestLengths.With(RestLevel.ChantUnit, Half);
        Assert.Equal(Half, suite.InterChantRestChronons);
    }

    [Fact]
    public void SuiteRestLengths_SurviveJsonRoundTrip()
    {
        var lengths = new RestLengthControls(Whole, Half, Quarter, ChrononTime.CHRONONS_PER_EIGHTH_NOTE);
        var suite = new ChantSuiteNode { RestLengths = lengths };

        var recipe = BuildRecipe(suite);
        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);

        Assert.NotNull(reloaded);
        Assert.Equal(lengths, reloaded!.Suite.RestLengths);
    }

    [Fact]
    public void UnitOverride_RoundTripsAndRestores()
    {
        var suite = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon)
        {
            RestLengthOverrides = new RestLengthOverrides { ChantUnit = Whole, PhraseFinalCadence = Half }
        };
        suite.Children.Add(unit);

        var recipe = BuildRecipe(suite);
        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);

        var fresh = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(fresh, reloaded!);

        var restoredUnit = Assert.IsType<ChantUnitNode>(fresh.Children[0]);
        Assert.Equal(Whole, restoredUnit.RestLengthOverrides!.ChantUnit);
        Assert.Equal(Half, restoredUnit.RestLengthOverrides!.PhraseFinalCadence);
        Assert.Null(restoredUnit.RestLengthOverrides!.PhraseMedialCadence);
    }

    [Fact]
    public void Cascade_FromRestoredTree_UnitWins()
    {
        var suite = new ChantSuiteNode
        {
            RestLengths = new RestLengthControls(Quarter, Half, Quarter, Quarter)
        };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon)
        {
            RestLengthOverrides = new RestLengthOverrides { ChantUnit = Whole }
        };

        var resolved = RestLengthControls.Cascade(suite.RestLengths, unit.RestLengthOverrides);

        Assert.Equal(Whole, resolved.ChantUnit);          // unit override wins
        Assert.Equal(Half, resolved.PhraseFinalCadence);  // inherited from suite
    }

    [Fact]
    public void LegacyRecipeWithoutRestLengths_DeserializesToNull()
    {
        // A recipe saved before the feature existed has no RestLengths property;
        // reload must yield null (→ keep the node's byte-identical default), not zeros.
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"Seed\":5}");

        Assert.NotNull(reloaded);
        Assert.Null(reloaded!.Suite.RestLengths);
    }
}

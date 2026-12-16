using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Stage-2 persistence tests for the arsis/thesis dials (ArsisThesis_DimensionalDials.md
/// §9): the suite-default <see cref="ArsisThesisControls"/> and the per-unit / per-phrase
/// <see cref="ArsisThesisOverrides"/> bags are captured into
/// <see cref="ChantGenerationRecipe"/>, survive a JSON round-trip, and restore onto a
/// fresh suite.
/// </summary>
public class ArsisThesisRecipeTests
{
    private static ChantGenerationRecipe BuildRecipe(ChantSuiteNode suite) =>
        ChantGenerationRecipeService.Build(
            suite, seed: 99, RhythmApproach.PseudoMetric,
            "System", "Test", null, null);

    [Fact]
    public void Build_CapturesSuiteDials()
    {
        var dials = ArsisThesisControls.Neutral
            .With(ObligationDimension.Dynamic, new Dial(0.5, 0.4));
        var suite = new ChantSuiteNode { ArsisThesisDials = dials };

        var recipe = BuildRecipe(suite);

        Assert.Equal(dials, recipe.Suite.ArsisThesisDials);
    }

    [Fact]
    public void SuiteDials_SurviveJsonRoundTrip()
    {
        var dials = ArsisThesisControls.Neutral
            .With(ObligationDimension.ModalCentric, new Dial(0.7, -0.5));
        var suite = new ChantSuiteNode { ArsisThesisDials = dials };

        var recipe = BuildRecipe(suite);
        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);

        Assert.NotNull(reloaded);
        Assert.Equal(dials, reloaded!.Suite.ArsisThesisDials);
    }

    [Fact]
    public void UnitAndPhraseOverrides_RoundTripAndRestore()
    {
        var suite = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon)
        {
            ArsisThesisDialOverrides = new ArsisThesisOverrides { Dynamic = new Dial(0.9, 0.6) }
        };
        var phrase = new PhraseNode(PhraseComponentKind.Cadential)
        {
            ArsisThesisDialOverrides = new ArsisThesisOverrides { Syntactic = new Dial(0.4, -0.2) }
        };
        unit.Children.Add(phrase);
        suite.Children.Add(unit);

        var recipe = BuildRecipe(suite);
        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);

        var fresh = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(fresh, reloaded!);

        var restoredUnit = Assert.IsType<ChantUnitNode>(fresh.Children[0]);
        var restoredPhrase = Assert.IsType<PhraseNode>(restoredUnit.Children[0]);

        Assert.Equal(new Dial(0.9, 0.6), restoredUnit.ArsisThesisDialOverrides!.Dynamic);
        Assert.Equal(new Dial(0.4, -0.2), restoredPhrase.ArsisThesisDialOverrides!.Syntactic);
    }

    [Fact]
    public void Cascade_FromRestoredTree_NearestAncestorWins()
    {
        // Suite sets Dynamic bias +0.2; unit overrides it to +0.5; phrase leaves it null.
        var suite = new ChantSuiteNode
        {
            ArsisThesisDials = ArsisThesisControls.Neutral
                .With(ObligationDimension.Dynamic, new Dial(0.5, 0.2))
        };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon)
        {
            ArsisThesisDialOverrides = new ArsisThesisOverrides { Dynamic = new Dial(0.5, 0.5) }
        };
        var phrase = new PhraseNode(PhraseComponentKind.Cadential); // no override → inherits unit

        var resolved = ArsisThesisControls.Cascade(
            suite.ArsisThesisDials,
            unit.ArsisThesisDialOverrides,
            phrase.ArsisThesisDialOverrides);

        Assert.Equal(0.5, resolved.Dynamic.Bias);
    }

    [Fact]
    public void PhaseAndApex_SurviveJsonRoundTrip()
    {
        // Stage 4 added Dial.Phase and ArsisThesisControls.ApexPosition; both must persist
        // through the recipe's full serialize → deserialize cycle.
        var dials = (ArsisThesisControls.Neutral with { ApexPosition = 0.65 })
            .With(ObligationDimension.Registral, new Dial(0.5, 0.2, Phase: -0.3));
        var suite = new ChantSuiteNode { ArsisThesisDials = dials };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon)
        {
            ArsisThesisDialOverrides = new ArsisThesisOverrides { ApexPosition = 0.8 }
        };
        suite.Children.Add(unit);

        var recipe = BuildRecipe(suite);
        string json = JsonSerializer.Serialize(recipe);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);

        Assert.NotNull(reloaded);
        Assert.Equal(dials, reloaded!.Suite.ArsisThesisDials);
        Assert.Equal(0.65, reloaded.Suite.ArsisThesisDials!.ApexPosition);
        Assert.Equal(-0.3, reloaded.Suite.ArsisThesisDials!.Registral.Phase);

        var fresh = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(fresh, reloaded);
        var restoredUnit = Assert.IsType<ChantUnitNode>(fresh.Children[0]);
        Assert.Equal(0.8, restoredUnit.ArsisThesisDialOverrides!.ApexPosition);
    }

    [Fact]
    public void LegacyRecipeWithoutDials_DeserializesToNull()
    {
        // A recipe saved before the dials existed has no ArsisThesisDials property;
        // reload must yield null (→ keep the node's current default), not a zeroed set.
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"Seed\":5}");

        Assert.NotNull(reloaded);
        Assert.Null(reloaded!.Suite.ArsisThesisDials);
    }
}

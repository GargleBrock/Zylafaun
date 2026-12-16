using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The word-morphology profile in the recipe (D294 eighty-seventh amendment): the suite's
/// setting and the unit's and the phrase's sparse overrides are captured, survive the JSON
/// the asset is saved in, and are restored; an older recipe reads as "as counted". Every
/// piece, a saved one too, reads the newest shipped library (D466, replacing the eighty-
/// eighth amendment's version in the recipe).
/// </summary>
public class WordMorphologyRecipeTests
{
    private static ChantGenerationRecipe Build(ChantSuiteNode suite)
        => ChantGenerationRecipeService.Build(suite, seed: 42, RhythmApproach.PseudoMetric, "System", "Test", null, null);

    [Fact]
    public void ARecipeNamingAnOlderLibraryVersion_RegeneratesWithTheNewest()
    {
        // D466 (his words 2026-11-07: "at this point, we don't care about saved pieces"):
        // a version named by a recipe saved before it is not read.
        var restored = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"Seed\":5,\"WordMorphologyLibraryVersion\":1}")!;
        var root = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(root, restored);
        root.WordMaker = ChantWordMaker.Profile;
        var source = ProfileWordSource.For(root, default);
        Assert.NotNull(source);
        Assert.Equal(WordMorphologyLibraryStore.NewestVersion(), source!.Library.Version);
        Assert.DoesNotContain("WordMorphologyLibraryVersion", JsonSerializer.Serialize(Build(new ChantSuiteNode())));
    }

    [Fact]
    public void TheSuiteSetting_AndTheUnitAndPhraseOverrides_SurviveTheRoundTrip()
    {
        var suite = new ChantSuiteNode
        {
            NodeSeed = 1000,
            WordMorphology = new WordMorphologySettings
            {
                AllKinds = new WordKindKnobs
                {
                    NoteCount = new CountedFieldKnobs { High = 14 },
                    MoveLeapWidth = -0.5,
                    MoveCells = [new MoveCellSetting(2, -1, 1.5)],
                },
                ByKind = ImmutableDictionary<string, WordKindKnobs>.Empty
                    .Add("Termination", new WordKindKnobs { ContourRisingFalling = -1, InnerDegrees = [new InnerDegreeSetting(4, 0.5)] }),
                InnerNotesStrength = 0.7,
            },
        };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon, PhraseComponentKind.Intonation, 1.0)
        {
            WordMorphologyOverride = new WordMorphologySettings { AllKinds = new WordKindKnobs { ApexEarlyLate = 0.25 } },
        };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation, 1.0)
        {
            ContourOverrides = new PhraseContourOverrides
            {
                WordMorphology = new WordMorphologySettings
                {
                    ByKind = ImmutableDictionary<string, WordKindKnobs>.Empty.Add("Body", new WordKindKnobs { InnerTowardFinal = 2 }),
                },
            },
        };
        unit.Children.Add(phrase);
        suite.Children.Add(unit);

        string json = JsonSerializer.Serialize(Build(suite));
        var restored = JsonSerializer.Deserialize<ChantGenerationRecipe>(json)!;
        var root = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(root, restored);

        var s = root.WordMorphology;
        Assert.Equal(14, s.AllKinds!.NoteCount!.High);
        Assert.Equal(-0.5, s.AllKinds.MoveLeapWidth);
        Assert.Equal(new MoveCellSetting(2, -1, 1.5), Assert.Single(s.AllKinds.MoveCells!.Value));
        Assert.Equal(-1, s.ByKind!["Termination"].ContourRisingFalling);
        Assert.Equal(new InnerDegreeSetting(4, 0.5), Assert.Single(s.ByKind["Termination"].InnerDegrees!.Value));
        Assert.Equal(0.7, s.InnerNotesStrength);

        var rUnit = Assert.IsType<ChantUnitNode>(root.Children.Single());
        Assert.Equal(0.25, rUnit.WordMorphologyOverride!.AllKinds!.ApexEarlyLate);
        var rPhrase = Assert.IsType<PhraseNode>(rUnit.Children.Single());
        Assert.Equal(2, rPhrase.ContourOverrides!.WordMorphology!.ByKind!["Body"].InnerTowardFinal);

        // The three levels resolve as ruled: the phrase's Body over the unit over the suite.
        var body = WordMorphologySettingsResolver.Resolve("Body",
            rPhrase.ContourOverrides.WordMorphology, rUnit.WordMorphologyOverride, root.WordMorphology);
        Assert.Equal(2, body.InnerTowardFinal);
        Assert.Equal(0.25, body.ApexEarlyLate);
        Assert.Equal(-0.5, body.MoveLeapWidth);
    }

    [Fact]
    public void AnOlderRecipe_ReadsAsCounted()
    {
        var restored = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"Seed\":5}")!;
        Assert.Null(restored.WordMorphology);

        var root = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(root, restored);
        Assert.True(root.WordMorphology.IsEmpty);
    }

    [Fact]
    public void APhraseCarryingOnlyAProfileOverride_CountsAsOverridden()
    {
        var withProfile = new PhraseContourOverrides
        {
            WordMorphology = new WordMorphologySettings { AllKinds = new WordKindKnobs { MoveRepeat = 1 } },
        };
        Assert.False(withProfile.IsEmpty);
        Assert.True(new PhraseContourOverrides { WordMorphology = new WordMorphologySettings() }.IsEmpty);
    }
}

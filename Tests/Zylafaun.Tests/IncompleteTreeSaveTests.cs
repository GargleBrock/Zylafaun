using System;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Pins the incomplete-tree contract (user ruling 2026-06-16, RULINGS.md A1): a
/// tree with holes must save and reload without losing the holes — a hole keeps its
/// place and duration through capture → JSON → restore — and generation over a tree
/// with a hole word must not fail: the hole sounds as a rest of its own duration.
/// </summary>
public class IncompleteTreeSaveTests
{
    /// <summary>
    /// Three antiphon units (three, so bookend-reprise detection leaves every unit
    /// generating), each one Intonation phrase of two words.
    /// </summary>
    private static ChantSuiteNode BuildSuite(int rootSeed)
    {
        var root = new ChantSuiteNode { NodeSeed = rootSeed };
        for (int i = 0; i < 3; i++)
        {
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
            var phrase = new PhraseNode(PhraseComponentKind.Intonation);
            phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));
            phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));
            unit.Children.Add(phrase);
            root.Children.Add(unit);
        }
        return root;
    }

    private static WordNode WordAt(ChantSuiteNode root, int unitIndex, int wordIndex)
        => root.Children.OfType<ChantUnitNode>().ElementAt(unitIndex)
            .Children.OfType<PhraseNode>().First()
            .Children.OfType<WordNode>().ElementAt(wordIndex);

    [Fact]
    public void HoleWord_SurvivesRecipeJsonRoundTrip()
    {
        var root = BuildSuite(rootSeed: 31);
        var hole = WordAt(root, unitIndex: 1, wordIndex: 1);
        hole.IsHole = true;
        hole.LastSchematic = null;
        hole.Duration = 2.5;

        var recipe = ChantGenerationRecipeService.Build(
            root, seed: 31, RhythmApproach.PseudoMetric, "System", "IncompleteTree", null, null);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(recipe));
        Assert.NotNull(reloaded);

        var restored = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(restored, reloaded!);

        // The tree keeps its full shape — the hole is a place-holding node, not a
        // missing one — and the hole itself keeps its flag and duration.
        Assert.Equal(3, restored.Children.OfType<ChantUnitNode>().Count());
        var restoredHole = WordAt(restored, unitIndex: 1, wordIndex: 1);
        Assert.True(restoredHole.IsHole, "The hole flag must survive save and reload.");
        Assert.Equal(2.5, restoredHole.Duration, precision: 9);

        // Its intact sibling stayed a normal word.
        Assert.False(WordAt(restored, unitIndex: 1, wordIndex: 0).IsHole);
    }

    [Fact]
    public void HoleWord_GeneratesAsRest_NotAFailure()
    {
        var root = BuildSuite(rootSeed: 47);
        var hole = WordAt(root, unitIndex: 1, wordIndex: 1);
        hole.IsHole = true;
        hole.LastSchematic = null;
        hole.Duration = 2.0;

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        // All three units produced results; the unit containing the hole carries
        // exactly one rest word (empty degrees, positive duration) in the hole's
        // place, and generation did not fill the hole in the tree.
        Assert.Equal(3, results.Count);
        var holeUnitRests = results[1].Words.Where(w => w.IsRest).ToList();
        Assert.Single(holeUnitRests);
        Assert.Empty(holeUnitRests[0].Schematic.Degrees);
        Assert.True(holeUnitRests[0].Schematic.EstimatedChronons > 0,
            "A hole's rest must hold the hole's own duration, not zero time.");
        Assert.True(hole.IsHole, "Generation must not fill or clear a hole.");
        Assert.Null(hole.LastSchematic);

        // Units without holes carry no rest words.
        Assert.DoesNotContain(results[0].Words, w => w.IsRest);
        Assert.DoesNotContain(results[2].Words, w => w.IsRest);
    }
}

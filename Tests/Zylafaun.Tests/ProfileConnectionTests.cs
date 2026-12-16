using System;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The profile connected (D294 ninety-fifth amendment, his "2c"): a choice on the suite,
/// kept in the recipe — the walker or the profile. On the profile, every word with a
/// profile row is made from it; the closing kinds and the kinds with no row stay the
/// walker's; a seed gives the same piece; a recipe that names no word maker is the walker's.
/// </summary>
public class ProfileConnectionTests
{
    private static ChantSuiteNode Suite(ChantWordMaker maker, int mode = 1)
    {
        var root = new ChantSuiteNode { WordMaker = maker, NodeSeed = 2026 };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
        var first = new PhraseNode(PhraseComponentKind.Intonation);
        foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Body, MelodicSegmentKind.Tenor, MelodicSegmentKind.Mediatio })
            first.Children.Add(new WordNode(k));
        var second = new PhraseNode(PhraseComponentKind.Intonation);
        foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Body, MelodicSegmentKind.Preparatio, MelodicSegmentKind.Termination })
            second.Children.Add(new WordNode(k));
        unit.Children.Add(first);
        unit.Children.Add(second);
        root.Children.Add(unit);
        return root;
    }

    [Fact]
    public void OnTheProfile_TheWordsWithARow_AreTheProfiles_AndTheRestTheWalkers()
    {
        var results = ChantMelodyGenerator.GenerateMelodies(Suite(ChantWordMaker.Profile), rng: new Random(5));
        var words = Assert.Single(results).Words;
        Assert.Equal(8, words.Count);
        foreach (var w in words)
        {
            Assert.False(w.Schematic.Degrees.IsDefaultOrEmpty, $"{w.Segment} made no notes");
            bool profileKind = w.Segment != MelodicSegmentKind.Preparatio;
            Assert.Equal(profileKind, w.Schematic.SupplyRoute == ChantNoteOrigin.WordProfile);
        }

        // The cadence words end on their landings: the Termination ending the unit on the
        // final, the Mediatio on the mode's reciting tone (mode 1: degree 4).
        Assert.Equal(0, words[^1].Schematic.Degrees[^1]);
        Assert.Equal(ModalContract.Get(1).TenorDegree, words[3].Schematic.Degrees[^1]);

        // The hard rules hold over the profile's words and their joins.
        var contract = ModalContract.Get(1);
        var line = words.SelectMany(w => w.Schematic.Degrees).ToArray();
        foreach (var w in words.Where(w => w.Schematic.SupplyRoute == ChantNoteOrigin.WordProfile))
        {
            Assert.False(HeldWordFill.BreaksNeighbourRule(w.Schematic.Degrees, contract), $"{w.Segment}: {string.Join(",", w.Schematic.Degrees)}");
            Assert.False(MelodicGrammarAnalyzer.ContainsFramedTritone(w.Schematic.Degrees, contract));
        }
        for (int i = 1; i < words.Count; i++)
        {
            if (words[i].Schematic.SupplyRoute != ChantNoteOrigin.WordProfile) continue;
            int prev = words[i - 1].Schematic.Degrees[^1], first = words[i].Schematic.Degrees[0];
            Assert.True(Math.Abs(first - prev) <= HeldWordFill.MaxMove && !contract.IsTritone(prev, first),
                $"join {prev} -> {first} into {words[i].Segment}");
        }
    }

    [Fact]
    public void OnTheProfile_TheSameSeed_GivesTheSamePiece()
    {
        var a = ChantMelodyGenerator.GenerateMelodies(Suite(ChantWordMaker.Profile), rng: new Random(9));
        var b = ChantMelodyGenerator.GenerateMelodies(Suite(ChantWordMaker.Profile), rng: new Random(9));
        Assert.Equal(
            a[0].Words.SelectMany(w => w.Schematic.Degrees).ToArray(),
            b[0].Words.SelectMany(w => w.Schematic.Degrees).ToArray());
    }

    [Fact]
    public void OnTheWalker_NoWordIsTheProfiles()
    {
        var results = ChantMelodyGenerator.GenerateMelodies(Suite(ChantWordMaker.Walker), rng: new Random(5));
        Assert.All(results[0].Words, w => Assert.NotEqual(ChantNoteOrigin.WordProfile, w.Schematic.SupplyRoute));
    }

    [Fact]
    public void TheClosingKinds_StayTheWalkers()
    {
        var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.ConjunctiveClosure));
        unit.Children.Add(phrase);
        root.Children.Add(unit);
        var words = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(3))[0].Words;
        Assert.Equal(ChantNoteOrigin.WordProfile, words[0].Schematic.SupplyRoute);
        Assert.NotEqual(ChantNoteOrigin.WordProfile, words[1].Schematic.SupplyRoute);
    }

    [Fact]
    public void TheWordMaker_IsKeptInTheRecipe_AndAnOlderRecipeIsTheWalkers()
    {
        var recipe = ChantGenerationRecipeService.Build(Suite(ChantWordMaker.Profile), seed: 1,
            RhythmApproach.PseudoMetric, "System", "Test", null, null);
        Assert.Equal(ChantWordMaker.Profile, recipe.WordMaker);
        var restored = JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(recipe))!;
        var root = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(root, restored);
        Assert.Equal(ChantWordMaker.Profile, root.WordMaker);

        var older = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"Seed\":5}")!;
        Assert.Null(older.WordMaker);
        var reopened = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile };
        ChantGenerationRecipeService.ApplyToSuite(reopened, older);
        Assert.Equal(ChantWordMaker.Walker, reopened.WordMaker);
    }

    [Fact]
    public void ASuiteBuiltInCode_StartsOnTheWalker()
        => Assert.Equal(ChantWordMaker.Walker, new ChantSuiteNode().WordMaker);
}

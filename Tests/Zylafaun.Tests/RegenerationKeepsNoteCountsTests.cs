using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D294 hundred-and-sixth amendment (2026-12-09, ISS-111): the walker makes a word with as
/// many notes as the word already has - the tree's draft's, the last generation's or a hand edit's -
/// and reads the word's timeline length as its note count only when it has no notes. A generation
/// writes the length back as the rhythm's length in crotchets, so reading it made every further
/// generation of the same tree shorter (mode 1: 54.7, 51.0, 50.0 notes an antiphon).</summary>
[Collection("WalkerGolden")] // the studio path sets the ambient Walker record: run apart from parallel tests
public class RegenerationKeepsNoteCountsTests
{
    [Fact]
    public void A_word_with_notes_is_made_with_as_many_notes_as_it_has()
    {
        var word = new WordNode(MelodicSegmentKind.Body, duration: 4.3)
        {
            LastSchematic = new ChantSchematic { Degrees = [0, 1, 2, 1, 0, -1, 0], Mode = 1, FinalisMidi = 62 },
        };
        Assert.Equal(7, ProjectorPipelineUnitStrategy.NoteCountToMake(word));
    }

    [Fact]
    public void A_word_with_no_notes_is_made_with_its_timeline_length()
    {
        var word = new WordNode(MelodicSegmentKind.Body, duration: 4.6);
        Assert.Equal(5, ProjectorPipelineUnitStrategy.NoteCountToMake(word));
    }

    /// <summary>A default antiphon laid out by the tree's draft, generated three times in a row.</summary>
    private static List<int>[] ThreePasses(int mode, int seed, ChantWordMaker maker, bool sameSeed)
    {
        var vm = new StructuralTimelineViewModel();
        var root = vm.ChantSuiteRoot;
        root.WordMaker = maker;
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
        root.Children.Add(unit);
        vm.FinishTree(unit, new Random(seed * 31 + mode));
        var passes = new List<int>[3];
        for (int pass = 0; pass < 3; pass++)
        {
            int p = sameSeed ? 0 : pass;
            root.NodeSeed = seed * 7919 + mode + p * 104729;
            var result = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009 + p))
                .First(u => u.Genre == ChantLevelKind.Antiphon && !u.IsReprise);
            var sounding = result.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty).ToList();
            // With the same seed every note is compared. With a new seed each word's note count,
            // the cadence words left out: the closing word and the medial cadence word draw a new
            // cadence figure, of its own length, at each generation (measured 2026-12-09: their
            // counts change in eight of ten; the antiphon's total does not drift).
            passes[pass] = sameSeed
                ? sounding.SelectMany(w => w.Schematic.Degrees).ToList()
                : sounding.Where(w => w.Segment is not (MelodicSegmentKind.Termination or MelodicSegmentKind.Mediatio))
                    .Select(w => w.Schematic.Degrees.Length).ToList();
        }
        return passes;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(8)]
    public void A_walker_antiphon_generated_again_keeps_the_note_count_of_every_word_but_its_cadences(int mode)
    {
        // Before the amendment, 34-37% of the ordinary words and most opening words changed their
        // count, and the antiphon lost about four notes a generation in mode 1.
        for (int seed = 1; seed <= 12; seed++)
        {
            var passes = ThreePasses(mode, seed, ChantWordMaker.Walker, sameSeed: false);
            Assert.NotEmpty(passes[0]);
            Assert.Equal(passes[0], passes[1]);
            Assert.Equal(passes[0], passes[2]);
        }
    }

    [Theory]
    [InlineData(ChantWordMaker.Walker)]
    [InlineData(ChantWordMaker.Profile)]
    public void A_recipe_saved_after_a_generation_gives_back_that_generations_notes(ChantWordMaker maker)
    {
        // ISS-111's title: a recipe captured after a generation reproduced the NEXT run, not the
        // piece just heard. The tree is laid out by the draft, as in the studio.
        static List<List<int>> Notes(IReadOnlyList<ChantMelodyGenerator.ChantUnitResult> results)
            => results.Select(u => u.Words.SelectMany(w => w.Schematic.Degrees).ToList()).ToList();
        for (int seed = 1; seed <= 6; seed++)
        {
            var vm = new StructuralTimelineViewModel();
            var root = vm.ChantSuiteRoot;
            root.WordMaker = maker;
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
            root.Children.Add(unit);
            vm.FinishTree(unit, new Random(seed * 31 + 1));
            root.NodeSeed = 5000 + seed;
            var heard = Notes(ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0)));

            var recipe = Zylafaun.Services.ChantStudio.ChantGenerationRecipeService.Build(
                root, seed: 5000 + seed, RhythmApproach.PseudoMetric, "System", "Regeneration", null, null);
            var reloaded = System.Text.Json.JsonSerializer.Deserialize<Zylafaun.Models.Resources.Melodies.ChantGenerationRecipe>(
                System.Text.Json.JsonSerializer.Serialize(recipe))!;
            var restored = new ChantSuiteNode();
            Zylafaun.Services.ChantStudio.ChantGenerationRecipeService.ApplyToSuite(restored, reloaded);

            Assert.NotEmpty(heard);
            Assert.Equal(heard, Notes(ChantMelodyGenerator.GenerateMelodies(restored, rng: new Random(0))));
        }
    }

    [Theory]
    [InlineData(ChantWordMaker.Walker)]
    [InlineData(ChantWordMaker.Profile)]
    public void The_same_tree_generated_again_with_the_same_seed_gives_the_same_notes(ChantWordMaker maker)
    {
        // ISS-111's finding: a second run of the same tree with the same seed differed from the first.
        for (int seed = 1; seed <= 8; seed++)
        {
            var passes = ThreePasses(1, seed, maker, sameSeed: true);
            Assert.Equal(passes[0], passes[1]);
            Assert.Equal(passes[0], passes[2]);
        }
    }
}

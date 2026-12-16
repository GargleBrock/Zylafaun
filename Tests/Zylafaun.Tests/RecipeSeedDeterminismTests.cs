using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// End-to-end pins for the seed-reproducibility invariant at the RECIPE seam — the
/// workflow the user relies on: an auditioned melody must be reproducible later from
/// its stored recipe + seed alone (GlobalMelodyAssets.json stores exactly that).
/// Capture → JSON → restore onto a fresh tree → regenerate must be identical, first
/// at the schematic level (the walk), then at the emitted surface (the rhythm).
/// </summary>
public class RecipeSeedDeterminismTests
{
    /// <summary>
    /// Three antiphon units (three, so bookend-reprise detection leaves every unit
    /// generating its own content), each one Intonation phrase of two words.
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

    private static List<List<int>> WordDegrees(IReadOnlyList<ChantMelodyGenerator.ChantUnitResult> results)
        => results.Select(u => u.Words.SelectMany(w => w.Schematic.Degrees).ToList()).ToList();

    /// <summary>
    /// A surface note reduced to what reproducibility promises: onset, duration,
    /// pitch. Rendered as strings so the comparison is type-agnostic and failures
    /// print readably.
    /// </summary>
    private static List<string> NoteShapes(IEnumerable<SurfaceEmission> emissions)
        => emissions
            .SelectMany(e => e.Events.OfType<ZyNote>())
            .OrderBy(n => n.AbsoluteStartTime)
            .ThenBy(n => n.MidiNoteNum)
            .Select(n => $"{n.AbsoluteStartTime}:{n.MetricChronons}:{n.MidiNoteNum}")
            .ToList();

    // THE CONTRACT THESE TESTS PIN: the recipe captures the COMPLETE generative state,
    // so a recipe-restored tree and the original tree, regenerated from the same state
    // with the same seed, produce identical output. Until 2026-12-09 (ISS-111) a
    // post-generation recipe reproduced the NEXT run, not the one just heard, because
    // the walker read a word's written-back timeline length as its note count; D294
    // hundred-and-sixth amendment ended that (the walker takes the count of the word's
    // own notes), and RegenerationKeepsNoteCountsTests pins that a recipe saved after a
    // generation gives back that generation's notes. These tests pin the state+seed
    // invariant, which holds either way.

    [Fact]
    public void RecipeJsonRoundTrip_SameStateAndSeed_RegeneratesIdenticalSchematics()
    {
        var original = BuildSuite(rootSeed: 4242);
        // Advance the tree to a definite post-generation state; the recipe captures it.
        ChantMelodyGenerator.GenerateMelodies(original, rng: new Random(0));

        var recipe = ChantGenerationRecipeService.Build(
            original, seed: 4242, RhythmApproach.PseudoMetric, "System", "Determinism", null, null);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(recipe));
        Assert.NotNull(reloaded);

        var restored = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(restored, reloaded!);

        // Both trees now hold the same captured state; same seed → same output.
        var originalRerun = ChantMelodyGenerator.GenerateMelodies(original, rng: new Random(0));
        var restoredRun = ChantMelodyGenerator.GenerateMelodies(restored, rng: new Random(0));

        Assert.NotEmpty(originalRerun);
        Assert.Equal(WordDegrees(originalRerun), WordDegrees(restoredRun));
    }

    [Fact]
    public void RecipeJsonRoundTrip_SameStateAndSeed_EmitsIdenticalSurface()
    {
        // One level deeper than schematics: the emitted surface (onsets, durations,
        // pitches) must also reproduce — rhythm allocation is part of the contract,
        // not just the pitch walk.
        var original = BuildSuite(rootSeed: 777);
        ChantMelodyGenerator.GenerateMelodies(original, rng: new Random(0));

        var recipe = ChantGenerationRecipeService.Build(
            original, seed: 777, RhythmApproach.PseudoMetric, "System", "Determinism", null, null);
        var restored = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(restored,
            JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(recipe))!);

        var originalRerun = ChantMelodyGenerator.GenerateMelodies(original, rng: new Random(0));
        var originalEmissions = ChantMelodyGenerator.ProcessAndEmitAll(
            originalRerun, RhythmApproach.PseudoMetric, "recipe-determinism", new Random(123));
        Assert.NotEmpty(originalEmissions);

        var restoredResults = ChantMelodyGenerator.GenerateMelodies(restored, rng: new Random(0));
        var restoredEmissions = ChantMelodyGenerator.ProcessAndEmitAll(
            restoredResults, RhythmApproach.PseudoMetric, "recipe-determinism", new Random(123));

        var first = NoteShapes(originalEmissions);
        Assert.NotEmpty(first);
        Assert.Equal(first, NoteShapes(restoredEmissions));
    }
}

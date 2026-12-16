using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Verifies the "regenerate from seed reproduces identical rhythm" contract:
/// a <see cref="ChantGenerationRecipe"/> snapshots the rhythm-allocator tuning
/// active at generation, so restoring it before regeneration reproduces the same
/// durations even if the global tuning has since changed. The allocator is a
/// deterministic function of (flags, pitches, budget, parameters), so the
/// parameters are a required input to seed reproducibility.
///
/// These tests mutate the process-global allocator statics; each restores them in
/// a finally block, and assembly-wide test parallelization is disabled (see
/// AssemblyTestConfig), so they don't disturb other classes.
/// </summary>
public class SolesmesRhythmReproducibilityTests
{
    [Fact]
    public void Build_CapturesActiveAllocatorTuning()
    {
        var priorSol = SolesmesRhythmAllocator.Parameters;
        var priorMen = PseudoMetricRhythmAllocator.Parameters;
        try
        {
            var tunedSol = SolesmesParameters.Default with { IctusGroupingStrength = 0.81, EpisemaFactor = 1.47 };
            var tunedMen = RhythmRealizationParameters.PlaygroundDefault with { LongToNormalRatio = 3.1 };
            SolesmesRhythmAllocator.Parameters = tunedSol;
            PseudoMetricRhythmAllocator.Parameters = tunedMen;

            var recipe = ChantGenerationRecipeService.Build(
                new ChantSuiteNode(), seed: 42, RhythmApproach.Solesmes,
                "System", "Test", null, null);

            Assert.Equal(tunedSol, recipe.SolesmesRhythm);
            Assert.Equal(tunedMen, recipe.PseudoMetricRhythm);
        }
        finally
        {
            SolesmesRhythmAllocator.Parameters = priorSol;
            PseudoMetricRhythmAllocator.Parameters = priorMen;
        }
    }

    [Fact]
    public void Recipe_RoundTripsRhythmTuningThroughJson()
    {
        var priorSol = SolesmesRhythmAllocator.Parameters;
        var priorMen = PseudoMetricRhythmAllocator.Parameters;
        try
        {
            SolesmesRhythmAllocator.Parameters =
                SolesmesParameters.Default with { BinaryTernaryBias = 0.63, IctusTouchWeight = 1.17 };
            PseudoMetricRhythmAllocator.Parameters =
                RhythmRealizationParameters.PlaygroundDefault with { ShortToNormalRatio = 0.55 };

            var recipe = ChantGenerationRecipeService.Build(
                new ChantSuiteNode(), seed: 7, RhythmApproach.Solesmes,
                "System", "Test", null, null);

            var json = JsonSerializer.Serialize(recipe);
            var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(json);

            Assert.NotNull(reloaded);
            Assert.Equal(recipe.SolesmesRhythm, reloaded!.SolesmesRhythm);
            Assert.Equal(recipe.PseudoMetricRhythm, reloaded.PseudoMetricRhythm);
        }
        finally
        {
            SolesmesRhythmAllocator.Parameters = priorSol;
            PseudoMetricRhythmAllocator.Parameters = priorMen;
        }
    }

    [Fact]
    public void RestoringRecipeTuning_ReproducesIdenticalSolesmesDurations()
    {
        var prior = SolesmesRhythmAllocator.Parameters;
        try
        {
            var flags = Enumerable.Range(0, 12)
                .Select(i => i == 0 ? ChantNoteFlags.StartOfPhrase
                           : i == 11 ? ChantNoteFlags.CadenceFinal
                           : ChantNoteFlags.StartOfNeume)
                .ToImmutableArray();
            var pitches = Enumerable.Range(0, 12).Select(i => i % 5).ToImmutableArray();
            ulong budget = ChrononTime.CHRONONS_PER_WHOLE_NOTE * 6;

            // 1. Generate with a tuned parameter set.
            var tuned = SolesmesParameters.Default with
            {
                EnableIctusGrouping = true,
                IctusGroupingStrength = 0.9,
                EpisemaFactor = 1.6,
                CadenceFinalWeight = 2.1
            };
            SolesmesRhythmAllocator.Parameters = tuned;
            var d1 = SolesmesRhythmAllocator.Allocate(flags, 12, TextureState.SemiOrnate, budget, pitches);

            // 2. Snapshot into a recipe (what Save Asset does).
            var recipe = ChantGenerationRecipeService.Build(
                new ChantSuiteNode(), seed: 1, RhythmApproach.Solesmes,
                "System", "Test", null, null);

            // 3. The global tuning drifts (user re-tunes a later chant).
            SolesmesRhythmAllocator.Parameters = SolesmesParameters.Default;
            var d2 = SolesmesRhythmAllocator.Allocate(flags, 12, TextureState.SemiOrnate, budget, pitches);
            Assert.NotEqual(d1, d2); // tuning genuinely affects the durations

            // 4. Regenerate after restoring the recipe's tuning (what ApplyRecipe does).
            Assert.NotNull(recipe.SolesmesRhythm);
            SolesmesRhythmAllocator.Parameters = recipe.SolesmesRhythm!;
            var d3 = SolesmesRhythmAllocator.Allocate(flags, 12, TextureState.SemiOrnate, budget, pitches);

            Assert.Equal(d1, d3); // identical rhythm reproduced from the recipe
        }
        finally
        {
            SolesmesRhythmAllocator.Parameters = prior;
        }
    }
}

using System;
using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// The crotchet reference (D479): how long a crotchet lasts, 200 to 800 ms, 400 at start; the
/// tempo written on every chant melody and the tempo the breath time is reckoned at; kept in
/// the recipe. Each test puts the value back, since it is process-global.
/// </summary>
public class ChantTempoTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static void WithCrotchet(double milliseconds, Action body)
    {
        double prior = ChantTempo.CrotchetMilliseconds;
        try
        {
            ChantTempo.CrotchetMilliseconds = milliseconds;
            body();
        }
        finally
        {
            ChantTempo.CrotchetMilliseconds = prior;
        }
    }

    [Fact]
    public void AtStart_ACrotchetLasts400Milliseconds_150AMinute()
    {
        Assert.Equal(400.0, ChantTempo.DefaultCrotchetMilliseconds);
        WithCrotchet(ChantTempo.DefaultCrotchetMilliseconds, () =>
        {
            Assert.Equal(150.0, ChantTempo.QuartersPerMinute, 9);
            Assert.Equal(150, ChantTempo.WrittenTempoBpm);
        });
    }

    [Fact]
    public void TheReference_IsHeldBetween200And800()
    {
        WithCrotchet(100, () => Assert.Equal(200.0, ChantTempo.CrotchetMilliseconds));
        WithCrotchet(900, () => Assert.Equal(800.0, ChantTempo.CrotchetMilliseconds));
        WithCrotchet(double.NaN, () => Assert.Equal(400.0, ChantTempo.CrotchetMilliseconds));
        WithCrotchet(200, () => Assert.Equal(300, ChantTempo.WrittenTempoBpm));
        WithCrotchet(800, () => Assert.Equal(75, ChantTempo.WrittenTempoBpm));
        // The melody's tempo field holds whole numbers: 430 ms is written 140 a minute.
        WithCrotchet(430, () => Assert.Equal(140, ChantTempo.WrittenTempoBpm));
    }

    [Fact]
    public void TheBreathTime_IsReckonedAtTheReference()
    {
        WithCrotchet(400, () =>
        {
            Assert.Equal(0.4, BreathPlacement.Seconds(Q), 9);
            Assert.Equal(30.0, BreathPlacement.Chronons(12.0) / (double)Q, 6);
        });
        WithCrotchet(800, () =>
        {
            Assert.Equal(0.8, BreathPlacement.Seconds(Q), 9);
            Assert.Equal(15.0, BreathPlacement.Chronons(12.0) / (double)Q, 6);
            Assert.Equal(12.0, BreathPlacement.Seconds(BreathPlacement.Chronons(12.0)), 6);
        });
    }

    [Fact]
    public void TheRecipe_KeepsTheReference_AndAnOlderRecipeHasNone()
    {
        WithCrotchet(320, () =>
        {
            var recipe = ChantGenerationRecipeService.Build(
                new ChantSuiteNode(), seed: 5, RhythmApproach.PseudoMetric, "System", "Test", null, null);
            var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(recipe));
            Assert.Equal(320.0, reloaded!.CrotchetMilliseconds);
        });
        var older = JsonSerializer.Deserialize<ChantGenerationRecipe>("{\"SchemaVersion\":1}");
        Assert.Null(older!.CrotchetMilliseconds);
    }

    [Fact]
    public void AHeadlessMelody_IsWrittenAtItsRecipesReference_AndTheReferenceInForceIsPutBack()
    {
        WithCrotchet(400, () =>
        {
            var suite = new ChantSuiteNode();
            suite.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));
            double before = ChantTempo.CrotchetMilliseconds;
            ChantTempo.CrotchetMilliseconds = 300;
            var recipe = ChantGenerationRecipeService.Build(
                suite, seed: 11, RhythmApproach.PseudoMetric, "System", "Tempo", null, null);
            ChantTempo.CrotchetMilliseconds = before;

            var asset = HeadlessChantAssetPipeline.Generate(recipe, 11, "Tempo");

            Assert.NotNull(asset);
            // D519 second amendment: Pseudo-metric is written at the reference's own tempo, the
            // written crotchet lasting 300 ms (before, twice it, held at the Tempo lane's 208).
            Assert.Equal(200, asset!.DefaultTempoBpm);
            Assert.Equal(300.0, asset.Recipe!.CrotchetMilliseconds);
            Assert.Equal(400.0, ChantTempo.CrotchetMilliseconds);
        });
    }
}

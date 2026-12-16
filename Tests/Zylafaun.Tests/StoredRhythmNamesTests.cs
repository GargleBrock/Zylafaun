using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Serialization.Dtos;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests;

/// <summary>
/// D441 (2026-11-04): "mensural" was renamed "quasi-metric" (and Free Mensural "Free Metric")
/// throughout the code, and D485 (2026-11-10) renamed that "pseudo-metric", but saved files keep the names they were written with — the melody
/// store and the settings file are shared by every copy of the program, and a copy built
/// before the rename would drop a key it did not know. These tests hold the stored names.
/// </summary>
public class StoredRhythmNamesTests
{
    private static readonly JsonSerializerOptions Pascal = new();
    private static readonly JsonSerializerOptions Camel = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public void A_recipe_written_before_the_rename_reads_and_writes_back_the_same_keys()
    {
        const string old = "{\"RhythmApproach\":0,\"MensuralistRhythm\":{\"StrictMensural\":false,\"GradientRealization\":1.0}}";
        var recipe = JsonSerializer.Deserialize<ChantGenerationRecipe>(old, Pascal)!;
        Assert.Equal(RhythmApproach.PseudoMetric, recipe.RhythmApproach);
        Assert.NotNull(recipe.PseudoMetricRhythm);
        Assert.False(recipe.PseudoMetricRhythm!.PseudoMetric);

        string written = JsonSerializer.Serialize(recipe, Pascal);
        Assert.Contains("\"MensuralistRhythm\"", written);
        Assert.Contains("\"StrictMensural\":false", written);
        Assert.DoesNotContain("PseudoMetric", written);
    }

    [Fact]
    public void The_same_keys_hold_under_the_composition_files_camel_case()
    {
        string written = JsonSerializer.Serialize(new RhythmTuningDto { PseudoMetric = false }, Camel);
        Assert.Contains("\"strictMensural\":false", written);
        var back = JsonSerializer.Deserialize<RhythmTuningDto>("{\"strictMensural\":false}", Camel)!;
        Assert.False(back.PseudoMetric);

        var recipe = new ChantGenerationRecipe { PseudoMetricRhythm = RhythmRealizationParameters.Neutral };
        Assert.Contains("\"mensuralistRhythm\"", JsonSerializer.Serialize(recipe, Camel));
    }

    [Fact]
    public void The_approach_keeps_its_stored_name_as_text()
    {
        Assert.Equal("\"Mensuralist\"", JsonSerializer.Serialize(RhythmApproach.PseudoMetric, Camel));
        Assert.Equal(RhythmApproach.PseudoMetric, JsonSerializer.Deserialize<RhythmApproach>("\"Mensuralist\"", Camel));

        Assert.Equal("Mensuralist", RhythmApproachNames.ToStored(RhythmApproach.PseudoMetric));
        Assert.Equal("Solesmes", RhythmApproachNames.ToStored(RhythmApproach.Solesmes));
        Assert.True(RhythmApproachNames.TryParseStored("Mensuralist", out var a) && a == RhythmApproach.PseudoMetric);
        Assert.True(RhythmApproachNames.TryParseStored("PseudoMetric", out var b) && b == RhythmApproach.PseudoMetric);
        Assert.True(RhythmApproachNames.TryParseStored("Semiological", out var c) && c == RhythmApproach.Semiological);
        Assert.False(RhythmApproachNames.TryParseStored("Nonsense", out _));
    }

    [Fact]
    public void The_shared_settings_keep_their_stored_key()
    {
        // As the settings store writes them (it allows the NaN its window positions start at).
        var store = new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
        string written = JsonSerializer.Serialize(new SharedSettings { RhythmPseudoMetric = true }, store);
        Assert.Contains("\"RhythmStrictMensural\":true", written);
        Assert.DoesNotContain("RhythmPseudoMetric", written);
        var back = JsonSerializer.Deserialize<SharedSettings>("{\"RhythmStrictMensural\":false}", store)!;
        Assert.False(back.RhythmPseudoMetric);
    }
}

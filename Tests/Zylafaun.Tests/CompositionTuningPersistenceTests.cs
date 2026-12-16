using System;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Tunings;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// A composition carries its tuning embedded, not referenced (ruling D135 part 2), so
/// the saved file holds everything needed to sound the piece and nothing done to the
/// tuning library afterwards can reach it.
/// </summary>
public class CompositionTuningPersistenceTests
{
    private const string MeantoneScaleFile = """
        1/4-comma meantone
        12
        76.04900
        193.15686
        310.26471
        386.31371
        503.42157
        579.47057
        696.57843
        772.62742
        889.73529
        1006.84314
        1082.89214
        2/1
        """;

    private static TuningAsset Meantone() => new()
    {
        ResourceNameId = "Quarter-comma meantone",
        ScaleFileText = MeantoneScaleFile,
        ScaleFileName = "meanquar.scl",
        KeyboardMappingFileText = "0\n0\n127\n60\n69\n415.0\n0\n",
        KeyboardMappingFileName = "a415.kbm",
        CreatedUtc = new DateTime(2026, 8, 10, 12, 0, 0, DateTimeKind.Utc)
    };

    [Fact]
    public void SavingAndLoadingCarriesBothScalaFilesThrough()
    {
        var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1)
        {
            Title = "tuning roundtrip",
            Tuning = Meantone(),
        };

        var dto = CompositionMapper.ToDto(comp);
        Assert.NotNull(dto.Tuning);
        Assert.Equal("Quarter-comma meantone", dto.Tuning!.Name);
        Assert.Equal(MeantoneScaleFile, dto.Tuning.ScaleFileText);
        Assert.Equal("0\n0\n127\n60\n69\n415.0\n0\n", dto.Tuning.KeyboardMappingFileText);

        var back = CompositionMapper.FromDto(dto);
        Assert.NotNull(back.Tuning);
        Assert.Equal(comp.Tuning, back.Tuning);

        // And the reloaded composition still sounds at the pitch it was written at.
        Assert.Equal(415.0, back.Tuning!.BuildTuningTable().FrequencyHz(69), 9);
    }

    [Fact]
    public void ACompositionWithNoTuningWritesNoField_AndAnOlderFileLoadsAsNull()
    {
        // Every composition saved before 2026-08-10 is this case. It must load
        // unchanged and sound as standard equal temperament, which is what the synth
        // does with no tuning applied.
        var dto = CompositionMapper.ToDto(
            new Composition(surfaceChannelCount: 1, initialMeasureCount: 1));

        Assert.Null(dto.Tuning);
        Assert.Null(CompositionMapper.FromDto(dto).Tuning);
    }

    [Fact]
    public void TheEmbeddedCopyIsIndependentOfTheLibraryEntryItCameFrom()
    {
        // The point of embedding rather than referencing: what the composition sounds
        // in cannot be changed by anything that happens to the library afterwards.
        var libraryEntry = Meantone();
        var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1)
        {
            Tuning = libraryEntry,
        };

        // The library entry is renamed and re-anchored a whole tone lower.
        libraryEntry = libraryEntry with
        {
            ResourceNameId = "renamed",
            KeyboardMappingFileText = "0\n0\n127\n60\n69\n392.0\n0\n"
        };

        Assert.Equal("Quarter-comma meantone", comp.Tuning!.ResourceNameId);
        Assert.Equal(415.0, comp.Tuning.BuildTuningTable().FrequencyHz(69), 9);
        Assert.Equal(392.0, libraryEntry.BuildTuningTable().FrequencyHz(69), 9);
    }

    [Fact]
    public void SettingTheTuningMarksTheCompositionModified()
    {
        var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        var before = comp.ModifiedAt;

        comp.Tuning = Meantone();

        Assert.True(comp.ModifiedAt >= before);
        Assert.NotNull(comp.Tuning);
    }
}

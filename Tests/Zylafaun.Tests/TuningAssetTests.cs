using System;
using System.Linq;
using Xunit;
using Zylafaun.Models.Resources.Tunings;
using Zylafaun.Services;
using Zylafaun.Services.Tuning;

namespace Zylafaun.Tests;

/// <summary>
/// The tuning asset (ruling D135): one thing holding both Scala files, stored as their
/// text so both parts stay editable, and copied into a composition rather than pointed
/// at from one.
/// </summary>
public class TuningAssetTests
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

    private static TuningAsset Meantone(string name = "Quarter-comma meantone") => new()
    {
        ResourceNameId = name,
        ScaleFileText = MeantoneScaleFile,
        ScaleFileName = "meanquar.scl"
    };

    [Fact]
    public void BothScalaFilesLiveInTheOneAsset()
    {
        var asset = Meantone() with
        {
            KeyboardMappingFileText = "12\n0\n127\n60\n69\n415.0\n12\n0\n1\n2\n3\n4\n5\n6\n7\n8\n9\n10\n11\n",
            KeyboardMappingFileName = "meanquar.kbm"
        };

        Assert.True(asset.HasKeyboardMapping);

        // The mapping inside the asset is what sets the pitch: 415, not 440.
        var table = asset.BuildTuningTable();
        Assert.Equal(415.0, table.FrequencyHz(69), 9);

        // And the scale inside it is still the one that gives a pure major third.
        Assert.Equal(1.25, table.FrequencyHz(64) / table.FrequencyHz(60), 6);
    }

    [Fact]
    public void NoKeyboardMappingMeansTheLinearOneAt440()
    {
        var asset = Meantone();

        Assert.False(asset.HasKeyboardMapping);
        Assert.Equal(440.0, asset.BuildTuningTable().FrequencyHz(69), 9);
    }

    [Fact]
    public void ThePitchesAreDerivedFromTheStoredText_SoAnEditChangesTheSound()
    {
        // This is the consequence of storing the file text rather than a computed
        // table: editing the text is editing the tuning. A stored table would have
        // gone on sounding the old pitches.
        var asset = Meantone();
        Assert.Equal(440.0, asset.BuildTuningTable().FrequencyHz(69), 9);

        var edited = asset with
        {
            KeyboardMappingFileText = "0\n0\n127\n60\n69\n392.0\n0\n"
        };

        Assert.Equal(392.0, edited.BuildTuningTable().FrequencyHz(69), 9);
        Assert.Equal(440.0, asset.BuildTuningTable().FrequencyHz(69), 9); // the original is untouched
    }

    [Fact]
    public void AMalformedAssetReportsWhyRatherThanThrowing()
    {
        var broken = Meantone() with { ScaleFileText = "a description\nnot a number\n" };

        Assert.False(broken.TryBuildTuningTable(out var table, out var error));
        Assert.Null(table);
        Assert.Contains("note count", error, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cannot be read", broken.DescribeBriefly());
    }

    [Fact]
    public void TheDescriptionNamesTheDegreeCountThePeriodAndTheAnchor()
    {
        var description = Meantone().DescribeBriefly();

        Assert.Contains("12 degrees", description);
        Assert.Contains("1200", description);
        Assert.Contains("440", description);
        Assert.Contains("linear mapping", description);
    }

    [Fact]
    public void EqualTemperamentIsAnOrdinaryAssetReadByTheOrdinaryPath()
    {
        // The built-in library entry is a real Scala scale file, not a special case,
        // so it goes through exactly the reader every other entry does.
        var table = TuningAsset.EqualTemperament().BuildTuningTable();

        Assert.True(table.MatchesWithin(TuningTable.EqualTemperament(), 1e-6));
        Assert.Equal(440.0, table.FrequencyHz(69), 9);
    }

    [Fact]
    public void AnAssetSurvivesTheStoreRoundTripWithBothFilesIntact()
    {
        var asset = Meantone() with
        {
            KeyboardMappingFileText = "0\n0\n127\n60\n69\n415.0\n0\n",
            KeyboardMappingFileName = "low.kbm",
            CreatedUtc = new DateTime(2026, 8, 10, 12, 0, 0, DateTimeKind.Utc)
        };

        var restored = TuningAssetRegistry.DeserializeAssets(
            TuningAssetRegistry.SerializeAssets(new[] { asset })).Single();

        Assert.Equal(asset.ResourceNameId, restored.ResourceNameId);
        Assert.Equal(asset.ScaleFileText, restored.ScaleFileText);
        Assert.Equal(asset.KeyboardMappingFileText, restored.KeyboardMappingFileText);
        Assert.Equal(asset.ScaleFileName, restored.ScaleFileName);
        Assert.Equal(asset.KeyboardMappingFileName, restored.KeyboardMappingFileName);
        Assert.Equal(asset.CreatedUtc, restored.CreatedUtc);
        Assert.Equal(415.0, restored.BuildTuningTable().FrequencyHz(69), 9);
    }

    [Fact]
    public void AStoreEntryWithNoNameOrNoScaleTextIsDroppedRatherThanBreakingTheLibrary()
    {
        var good = TuningAssetDto.From(Meantone());
        var nameless = TuningAssetDto.From(Meantone()) ;
        nameless.Name = "  ";
        var scaleless = TuningAssetDto.From(Meantone("Other"));
        scaleless.ScaleFileText = null;

        Assert.NotNull(good.ToAsset());
        Assert.Null(nameless.ToAsset());
        Assert.Null(scaleless.ToAsset());
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Colors;

namespace Zylafaun.Tests;

/// <summary>
/// D252 seventh amendment (2026-10-23): the distinct-color algorithm — OKLab
/// distance, the maximin (farthest-point) choice over a candidate grid, the colors
/// already in use counted in the set — and the table it fills, one color per
/// AttributeType, drawn as the outline of every palette button of that type.
/// </summary>
public class DistinctColorPickerTests
{
    private readonly ITestOutputHelper _output;

    public DistinctColorPickerTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void OkLabMatchesThePublishedReferenceValues()
    {
        // Björn Ottosson's reference: white is L=1 with no chroma, black is 0, and
        // the three sRGB primaries land where his tables put them.
        var white = OkLab.FromSrgb(new RgbColor(255, 255, 255));
        Assert.Equal(1.0, white.L, 3);
        Assert.Equal(0.0, white.A, 3);
        Assert.Equal(0.0, white.B, 3);

        var black = OkLab.FromSrgb(new RgbColor(0, 0, 0));
        Assert.Equal(0.0, black.L, 6);

        var red = OkLab.FromSrgb(new RgbColor(255, 0, 0));
        Assert.Equal(0.628, red.L, 2);
        Assert.Equal(0.225, red.A, 2);
        Assert.Equal(0.126, red.B, 2);

        var green = OkLab.FromSrgb(new RgbColor(0, 255, 0));
        Assert.Equal(0.866, green.L, 2);
        Assert.Equal(-0.234, green.A, 2);
        Assert.Equal(0.179, green.B, 2);

        var blue = OkLab.FromSrgb(new RgbColor(0, 0, 255));
        Assert.Equal(0.452, blue.L, 2);
        Assert.Equal(-0.032, blue.A, 2);
        Assert.Equal(-0.312, blue.B, 2);
    }

    [Fact]
    public void TheGridKeepsOnlyColorsLightAndVividEnough()
    {
        var grid = DistinctColorPicker.CandidateGrid(15, 0.6, 0.1);

        Assert.NotEmpty(grid);
        Assert.All(grid, color =>
        {
            var lab = OkLab.FromSrgb(color);
            Assert.True(lab.L >= 0.6, $"{color} is too dark (L = {lab.L:0.000})");
            Assert.True(lab.Chroma >= 0.1, $"{color} is too gray (chroma = {lab.Chroma:0.000})");
        });

        // Black, the grays and white are not candidates; a vivid light color is.
        Assert.DoesNotContain(new RgbColor(0, 0, 0), grid);
        Assert.DoesNotContain(new RgbColor(150, 150, 150), grid);
        Assert.DoesNotContain(new RgbColor(255, 255, 255), grid);
        Assert.Contains(new RgbColor(255, 0, 0), grid);
    }

    [Fact]
    public void ThePicksDifferFromOneAnotherAndFromWhatWasTaken()
    {
        var taken = new[] { new RgbColor(0, 0, 0), new RgbColor(255, 255, 255), new RgbColor(0x02, 0xD1, 0xD4) };
        var grid = DistinctColorPicker.CandidateGrid(15, 0.6, 0.1);

        var picks = DistinctColorPicker.Pick(6, taken, grid);

        Assert.Equal(6, picks.Count);
        Assert.Equal(6, picks.Distinct().Count());
        Assert.All(picks, pick => Assert.DoesNotContain(pick, taken));

        // Each pick is the farthest from the set standing before it, so the distance
        // each one adds never rises from one pick to the next.
        var set = new List<RgbColor>(taken);
        double previous = double.PositiveInfinity;
        foreach (var pick in picks)
        {
            double nearest = set.Min(s => OkLab.Distance(s, pick));
            Assert.True(nearest <= previous + 1e-9, $"{pick} stands farther from the set than the pick before it");
            previous = nearest;
            set.Add(pick);
        }
    }

    [Fact]
    public void AnEarlierPickNeverChangesWhenMoreAreAskedFor()
    {
        // The property the AttributeType table relies on: a type appended to the enum
        // later takes a new color and every existing type keeps its own.
        var taken = new[] { new RgbColor(0x2D, 0x2D, 0x30) };
        var grid = DistinctColorPicker.CandidateGrid(15, 0.6, 0.1);

        var five = DistinctColorPicker.Pick(5, taken, grid);
        var eight = DistinctColorPicker.Pick(8, taken, grid);

        Assert.Equal(five, eight.Take(5));
    }

    [Fact]
    public void ThePickerAnswersTheEdgesPlainly()
    {
        var grid = DistinctColorPicker.CandidateGrid(51, 0.6, 0.1);

        Assert.Empty(DistinctColorPicker.Pick(0, Array.Empty<RgbColor>(), grid));
        Assert.Empty(DistinctColorPicker.Pick(3, Array.Empty<RgbColor>(), Array.Empty<RgbColor>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => DistinctColorPicker.Pick(-1, Array.Empty<RgbColor>(), grid));

        // With nothing taken the first pick is the first candidate.
        Assert.Equal(grid[0], DistinctColorPicker.Pick(1, Array.Empty<RgbColor>(), grid)[0]);

        // Asking for more colors than differ stops at what there is.
        var two = new[] { new RgbColor(255, 0, 0), new RgbColor(255, 0, 0), new RgbColor(0, 255, 0) };
        Assert.Equal(2, DistinctColorPicker.Pick(5, Array.Empty<RgbColor>(), two).Count);
    }

    [Fact]
    public void EveryNamedAttributeTypeHasItsOwnColorAndUndefinedKeepsTheGray()
    {
        var all = AttributeTypeColors.All();
        var named = Enum.GetValues<AttributeType>().Where(t => t != AttributeType.Undefined).ToList();

        Assert.Equal(named.Count, all.Count);
        Assert.Equal(named, all.Select(pair => pair.Key));
        Assert.Equal(all.Count, all.Select(pair => pair.Value).Distinct().Count());
        Assert.Equal(AttributeTypeColors.PassiveOutline, AttributeTypeColors.Of(AttributeType.Undefined));

        // White is the selection outline (D252 ninth amendment) and is never a type color.
        var white = new RgbColor(255, 255, 255);
        Assert.Equal(white, AttributeTypeColors.SelectionOutline);
        Assert.Contains(white, AttributeTypeColors.Taken);
        Assert.DoesNotContain(white, all.Select(pair => pair.Value));

        foreach (var (type, color) in all)
        {
            var lab = OkLab.FromSrgb(color);
            _output.WriteLine($"{type,-20} {color}  L={lab.L:0.000} chroma={lab.Chroma:0.000}");
            Assert.DoesNotContain(color, AttributeTypeColors.Taken);
            Assert.True(lab.L >= AttributeTypeColors.MinLightness);
            Assert.True(lab.Chroma >= AttributeTypeColors.MinChroma);
        }

        // The nearest two colors in the whole set — the types, the background, the
        // plate, the gray and the selection teal — still stand clearly apart.
        var whole = all.Select(pair => pair.Value).Concat(AttributeTypeColors.Taken).ToList();
        double nearest = double.PositiveInfinity;
        for (int i = 0; i < whole.Count; i++)
            for (int j = i + 1; j < whole.Count; j++)
                nearest = Math.Min(nearest, OkLab.Distance(whole[i], whole[j]));
        _output.WriteLine($"nearest pair in the whole set: {nearest:0.000}");

        // The background and the black plate stand 0.3 apart; the type colors must
        // not come closer to one another or to the taken set than a tenth of OKLab's
        // whole lightness range.
        var types = all.Select(pair => pair.Value).ToList();
        double nearestType = double.PositiveInfinity;
        for (int i = 0; i < types.Count; i++)
        {
            for (int j = i + 1; j < types.Count; j++)
                nearestType = Math.Min(nearestType, OkLab.Distance(types[i], types[j]));
            foreach (var taken in AttributeTypeColors.Taken)
                nearestType = Math.Min(nearestType, OkLab.Distance(types[i], taken));
        }
        _output.WriteLine($"nearest pair involving a type color: {nearestType:0.000}");
        Assert.True(nearestType >= 0.1, $"two colors stand only {nearestType:0.000} apart");
    }

    [Fact]
    public void TheTypeOfAnAssetKeyIsReadByNameOnly()
    {
        Assert.Equal(AttributeType.Rhythms, AttributeTypeColors.TypeOfKey("Rhythms"));
        Assert.Equal(AttributeType.RhythmicCells, AttributeTypeColors.TypeOfKey("RhythmicCells"));
        Assert.Equal(AttributeType.Meters, AttributeTypeColors.TypeOfKey("Meters"));

        Assert.Equal(AttributeType.Undefined, AttributeTypeColors.TypeOfKey("Attribute"));
        Assert.Equal(AttributeType.Undefined, AttributeTypeColors.TypeOfKey("rhythms"));
        Assert.Equal(AttributeType.Undefined, AttributeTypeColors.TypeOfKey("Palettes"));
        Assert.Equal(AttributeType.Undefined, AttributeTypeColors.TypeOfKey("3"));
        Assert.Equal(AttributeType.Undefined, AttributeTypeColors.TypeOfKey(""));
        Assert.Equal(AttributeType.Undefined, AttributeTypeColors.TypeOfKey(null));
    }

    [Fact]
    public void AColorReadsBackFromItsText()
    {
        var color = new RgbColor(0x02, 0xD1, 0xD4);
        Assert.Equal("#02D1D4", color.ToString());
        Assert.Equal(color, RgbColor.Parse("#02D1D4"));
        Assert.Equal(color, RgbColor.Parse("02d1d4"));
        Assert.Throws<FormatException>(() => RgbColor.Parse("#02D1"));
    }
}

using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Colors;

namespace Zylafaun.Tests;

/// <summary>
/// D252 fifteenth amendment (his answer 2026-12-06): an attribute button's outline
/// color is its Sememe's standing — the symbol group holding the Sememe, or the
/// Sememe itself when it is in no group — picked after the asset types' colors,
/// which stay as they were.
/// </summary>
public class SememeColorsTests
{
    [Fact]
    public void TheSymbolsOfOneGroupShareAColor_TheLooseSememesEachHaveTheirOwn()
    {
        Assert.Equal(SememeColors.Of(ZySymbol.Dorian), SememeColors.Of(ZySymbol.Hypodorian));
        Assert.Equal(SememeColors.Of(ZySymbol.Major), SememeColors.Of(ZySymbol.Chromatic));
        Assert.NotEqual(SememeColors.Of(ZySymbol.Dorian), SememeColors.Of(ZySymbol.Major));
        Assert.NotEqual(SememeColors.Of(ZySymbol.Cadence), SememeColors.Of(ZySymbol.Tempo));
        Assert.NotEqual(SememeColors.Of(ZySymbol.Tempo), SememeColors.Of(ZySymbol.Allegro));
    }

    [Fact]
    public void NoSememeIsThePassiveGray()
    {
        Assert.Equal(AttributeTypeColors.PassiveOutline, SememeColors.Of(ZySymbol.Undefined));
        Assert.Null(SememeColors.StandingOf(ZySymbol.Undefined));
        Assert.Null(SememeColors.StandingOf(ZySymbol.MODES));
    }

    [Fact]
    public void EveryStandingHasAColorOfItsOwn_KeptApartFromTheAssetTypesAndTheTakenColors()
    {
        var standings = SememeColors.All();
        var typeColors = AttributeTypeColors.All().Select(p => p.Value).ToList();

        Assert.Equal(ZySymbolGroups.TopLevel.Count, standings.Count(s => s.Key.Group != null));
        Assert.Equal(standings.Count, standings.Select(s => s.Value).Distinct().Count());
        foreach (var (standing, color) in standings)
        {
            // Rhythm and RhythmicCells take the two asset types' own colors (D252 sixteenth
            // amendment), and so does every asset class's Sememe since (D252 seventeenth).
            if (standing.Symbol is not (ZySymbol.Rhythm or ZySymbol.RhythmicCells or ZySymbol.Meter or ZySymbol.Melody
                    or ZySymbol.CounterpointAgent or ZySymbol.Motif or ZySymbol.Row or ZySymbol.IdeeFixe
                    or ZySymbol.Leitmotif or ZySymbol.Tuning))
                Assert.DoesNotContain(color, typeColors);
            Assert.DoesNotContain(color, AttributeTypeColors.Taken);
        }
    }

    [Fact]
    public void TheRhythmAndRhythmicCellButtonsKeepTheirColors()
    {
        Assert.Equal(new RgbColor(0x28, 0xB4, 0xFF), SememeColors.Of(ZySymbol.Rhythm));
        Assert.Equal(new RgbColor(0x87, 0x5A, 0xFA), SememeColors.Of(ZySymbol.RhythmicCells));

        // The table the Rhythm and Rhythmic Cell buttons have shown since D252 ninth amendment.
        Assert.Equal(new RgbColor(0x28, 0xB4, 0xFF), AttributeTypeColors.Of(AttributeType.Rhythms));
        Assert.Equal(new RgbColor(0x87, 0x5A, 0xFA), AttributeTypeColors.Of(AttributeType.RhythmicCells));
    }

    /// <summary>
    /// A probe: with SEMEME_COLORS_REPORT naming a file, writes every standing, its
    /// color and the OKLab distance to its nearest neighbour among all the outline
    /// colors (the asset types', the standings' and the taken ones).
    /// </summary>
    [Fact]
    public void Report()
    {
        string? path = Environment.GetEnvironmentVariable("SEMEME_COLORS_REPORT");
        if (string.IsNullOrWhiteSpace(path)) return;

        var all = AttributeTypeColors.All().Select(p => (Name: "type " + p.Key, Color: p.Value))
            .Concat(SememeColors.All().Select(p => (Name: p.Key.Key, Color: p.Value)))
            .ToList();
        var taken = AttributeTypeColors.Taken.Select(c => (Name: "taken", Color: c)).ToList();
        var report = new StringBuilder();
        double least = double.MaxValue;
        foreach (var (name, color) in all)
        {
            var lab = OkLab.FromSrgb(color);
            double nearest = all.Concat(taken).Where(o => o.Name != name)
                .Min(o => OkLab.Distance(lab, OkLab.FromSrgb(o.Color)));
            least = Math.Min(least, nearest);
            report.AppendLine($"{name,-32} #{color.R:X2}{color.G:X2}{color.B:X2}  nearest {nearest:0.000}");
        }
        report.AppendLine($"least distance {least:0.000}");
        File.WriteAllText(path, report.ToString());
    }
}

using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Palettes;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D252 fifteenth amendment (his answer 2026-12-06): an attribute button
/// stands with the symbol group of its attribute's Sememe, or, for a Sememe in no
/// group, with the attributes of the same Sememe; the buttons that stand with one
/// another stand together (D252 eleventh amendment, where it was the attribute's
/// Type until the Type left the editor). Every attribute here is Local, held by a
/// composition made in the test, so the system attribute library is never read.
/// </summary>
public class PaletteButtonTypesTests
{
    private static Composition CompositionWith(params (string Name, ZySymbol Sememe)[] attributes)
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        foreach (var (name, sememe) in attributes)
            Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = name, PrimarySymbol = sememe }));
        return composition;
    }

    private static PaletteReference Attribute(string name) => new()
    {
        Scope = PaletteScope.Local,
        TargetId = name,
    };

    private static string[] Order(PaletteDefinition palette) =>
        palette.Buttons.Select(button => button.TargetId).ToArray();

    [Fact]
    public void AnAttributeButtonStandsWithItsSememesGroup_OrWithItsSememeWhenThatIsInNoGroup()
    {
        var composition = CompositionWith(
            ("Dorian_1", ZySymbol.Dorian), ("Hypodorian_1", ZySymbol.Hypodorian),
            ("Major_1", ZySymbol.Major), ("Allegro_1", ZySymbol.Allegro),
            ("Cadence_1", ZySymbol.Cadence), ("Tempo_1", ZySymbol.Tempo),
            ("Plain", ZySymbol.Undefined));

        string KeyOf(string name) => PaletteButtonTypes.KeyOf(Attribute(name), composition);

        // A mode and its plagal mode: one group.
        Assert.Equal("Group:MODES", KeyOf("Dorian_1"));
        Assert.Equal("Group:MODES", KeyOf("Hypodorian_1"));
        // A tonal scale stands with the scales: the top-level group, not the nested one.
        Assert.Equal("Group:SCALES", KeyOf("Major_1"));
        Assert.Equal("Group:TEMPO_MARKINGS", KeyOf("Allegro_1"));
        // Cadence and Tempo are in no group: each stands by itself.
        Assert.Equal("Sememe:Cadence", KeyOf("Cadence_1"));
        Assert.Equal("Sememe:Tempo", KeyOf("Tempo_1"));

        // No Sememe, and an attribute that cannot be found, stand together, gray.
        Assert.Equal(PaletteButtonTypes.NoSememeKey, KeyOf("Plain"));
        Assert.Equal(PaletteButtonTypes.NoSememeKey, KeyOf("No such attribute"));
        Assert.Equal(PaletteButtonTypes.NoSememeKey, PaletteButtonTypes.KeyOf(Attribute("Cadence_1"), null));
    }

    [Fact]
    public void AttributeButtonsOfOneSememeStandTogether()
    {
        // A Cadence attribute, then a Tempo attribute, then a second Cadence attribute:
        // the second Cadence button goes beside the first.
        var composition = CompositionWith(
            ("Cadence_1", ZySymbol.Cadence),
            ("Tempo_1", ZySymbol.Tempo),
            ("Cadence_2", ZySymbol.Cadence));
        var standing = PaletteButtonTypes.In(composition);
        var palette = new PaletteDefinition { Scope = PaletteScope.Local };

        Assert.True(palette.TryAdd(Attribute("Cadence_1"), standing));
        Assert.True(palette.TryAdd(Attribute("Tempo_1"), standing));
        Assert.True(palette.TryAdd(Attribute("Cadence_2"), standing));

        Assert.Equal(new[] { "Cadence_1", "Cadence_2", "Tempo_1" }, Order(palette));
    }

    [Fact]
    public void AttributeButtonsWhoseSememesShareAGroupStandTogether()
    {
        var composition = CompositionWith(
            ("Dorian_1", ZySymbol.Dorian),
            ("Tempo_1", ZySymbol.Tempo),
            ("Phrygian_1", ZySymbol.Phrygian));
        var standing = PaletteButtonTypes.In(composition);
        var palette = new PaletteDefinition { Scope = PaletteScope.Local };

        palette.TryAdd(Attribute("Dorian_1"), standing);
        palette.TryAdd(Attribute("Tempo_1"), standing);
        palette.TryAdd(Attribute("Phrygian_1"), standing);

        Assert.Equal(new[] { "Dorian_1", "Phrygian_1", "Tempo_1" }, Order(palette));
    }

    [Fact]
    public void RhythmsStandTogether_AndCellsStandTogether_ByTheirSememes()
    {
        // D252 sixteenth amendment: a rhythm or a cell on a palette is an attribute, and
        // no rule of its own places it. One of Sememe Rhythm made by hand stands with them.
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        var cell = AssetAttributes.Make(SystemRhythmCells.All[0]);
        Assert.True(composition.Attributes.TryAdd(cell));
        Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Rhythm note", PrimarySymbol = ZySymbol.Rhythm }));

        Assert.Equal("Sememe:RhythmicCells", PaletteButtonTypes.KeyOf(Attribute(cell.Name), composition));
        Assert.Equal("Sememe:Rhythm", PaletteButtonTypes.KeyOf(Attribute("Rhythm note"), composition));
    }

    [Fact]
    public void TheArrowsMoveAnAttributeButtonAmongTheButtonsItStandsWithOnly()
    {
        var composition = CompositionWith(
            ("Cadence_1", ZySymbol.Cadence),
            ("Cadence_2", ZySymbol.Cadence),
            ("Tempo_1", ZySymbol.Tempo));
        var standing = PaletteButtonTypes.In(composition);
        var palette = new PaletteDefinition { Scope = PaletteScope.Local };
        palette.TryAdd(Attribute("Cadence_1"), standing);
        palette.TryAdd(Attribute("Cadence_2"), standing);
        palette.TryAdd(Attribute("Tempo_1"), standing);

        Assert.True(palette.CanMove(0, 1, standing));
        Assert.False(palette.CanMove(1, 2, standing));   // past the last Cadence button
        Assert.False(palette.Move(2, 1, standing));      // the Tempo button stays out of the Cadence buttons
        Assert.True(palette.Move(1, 0, standing));
        Assert.Equal(new[] { "Cadence_2", "Cadence_1", "Tempo_1" }, Order(palette));
    }

    [Fact]
    public void AButtonWhoseAttributesSememeChangedIsGatheredWithItsNewStanding()
    {
        var composition = CompositionWith(
            ("Cadence_1", ZySymbol.Cadence),
            ("Cadence_2", ZySymbol.Cadence),
            ("Cadence_3", ZySymbol.Cadence),
            ("Tempo_1", ZySymbol.Tempo));
        var standing = PaletteButtonTypes.In(composition);
        var palette = new PaletteDefinition { Scope = PaletteScope.Local };
        foreach (string name in new[] { "Cadence_1", "Cadence_2", "Cadence_3", "Tempo_1" })
            palette.TryAdd(Attribute(name), standing);

        // Nothing to gather while every standing is together.
        Assert.False(palette.GatherByType(standing));

        composition.Attributes["Cadence_2"]!.PrimarySymbol = ZySymbol.Tempo;

        Assert.True(palette.GatherByType(standing));
        Assert.Equal(new[] { "Cadence_1", "Cadence_3", "Cadence_2", "Tempo_1" }, Order(palette));
        Assert.False(palette.GatherByType(standing));
    }

    [Fact]
    public void APaletteSavedInAnotherOrderIsGatheredByStanding()
    {
        var composition = CompositionWith(
            ("Cadence_1", ZySymbol.Cadence),
            ("Tempo_1", ZySymbol.Tempo),
            ("Cadence_2", ZySymbol.Cadence));
        var palette = new PaletteDefinition
        {
            Scope = PaletteScope.Local,
            Buttons = { Attribute("Cadence_1"), Attribute("Tempo_1"), Attribute("Cadence_2") },
        };

        Assert.True(palette.GatherByType(PaletteButtonTypes.In(composition)));
        Assert.Equal(new[] { "Cadence_1", "Cadence_2", "Tempo_1" }, Order(palette));
    }
}

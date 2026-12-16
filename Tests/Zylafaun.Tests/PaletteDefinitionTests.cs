using System.Linq;
using Xunit;
using Zylafaun.Models.Palettes;
using Zylafaun.Services;

namespace Zylafaun.Tests;

/// <summary>
/// Tests for ruling D252 — the palette as stored: reference-only buttons, one
/// reference each, and the scope rule that a System palette may hold no local
/// reference while a Local palette may hold either.
/// </summary>
public class PaletteDefinitionTests
{
    private static PaletteReference System(string id) => new()
    {
        Scope = PaletteScope.System,
        TargetId = id,
    };

    private static PaletteReference LocalAttribute(string name) => new()
    {
        Scope = PaletteScope.Local,
        TargetId = name,
    };

    [Fact]
    public void AReferenceNeedsItsAttributesName()
    {
        Assert.True(LocalAttribute("Cadence_1").IsComplete);
        Assert.False(new PaletteReference().IsComplete);
    }

    [Fact]
    public void ASystemPaletteRefusesALocalReference()
    {
        var palette = new PaletteDefinition { Name = "Cells", Scope = PaletteScope.System };

        Assert.True(palette.TryAdd(System("Son Clave 3-2")));
        Assert.False(palette.TryAdd(LocalAttribute("Cadence_1")));
        Assert.Single(palette.Buttons);
    }

    [Fact]
    public void ALocalPaletteTakesBothScopes()
    {
        var palette = new PaletteDefinition { Name = "This piece", Scope = PaletteScope.Local };

        Assert.True(palette.TryAdd(System("Son Clave 3-2")));
        Assert.True(palette.TryAdd(LocalAttribute("Cadence_1")));
        Assert.Equal(2, palette.Buttons.Count);
    }

    [Fact]
    public void TheSameReferenceIsNotTakenTwice()
    {
        var palette = new PaletteDefinition { Scope = PaletteScope.Local };

        Assert.True(palette.TryAdd(System("Son Clave 3-2")));
        Assert.False(palette.TryAdd(System("Son Clave 3-2")));
        Assert.Single(palette.Buttons);
    }

    [Fact]
    public void TheSameIdInTwoTreesIsTwoDifferentButtons()
    {
        var palette = new PaletteDefinition { Scope = PaletteScope.Local };
        var local = System("Son Clave 3-2");
        local.Scope = PaletteScope.Local;

        Assert.True(palette.TryAdd(System("Son Clave 3-2")));
        Assert.True(palette.TryAdd(local));
        Assert.Equal(2, palette.Buttons.Count);
    }

    [Fact]
    public void MoveReordersTheFlow()
    {
        var palette = new PaletteDefinition { Scope = PaletteScope.System };
        palette.TryAdd(System("A"));
        palette.TryAdd(System("B"));
        palette.TryAdd(System("C"));

        Assert.True(palette.Move(0, 2));
        Assert.Equal(new[] { "B", "C", "A" }, palette.Buttons.Select(b => b.TargetId));

        Assert.False(palette.Move(1, 1));
        Assert.False(palette.Move(-1, 0));
        Assert.False(palette.Move(0, 3));
    }

    [Fact]
    public void ANewButtonJoinsTheEndOfTheButtonsOfItsType()
    {
        var palette = new PaletteDefinition { Scope = PaletteScope.Local };
        palette.TryAdd(System("A"));
        palette.TryAdd(LocalAttribute("Cadence_1"));
        palette.TryAdd(System("B"));
        palette.TryAdd(LocalAttribute("Cadence_2"));

        Assert.Equal(new[] { "A", "B", "Cadence_1", "Cadence_2" }, palette.Buttons.Select(b => b.TargetId));
    }

    [Fact]
    public void AButtonMovesAmongTheButtonsOfItsTypeOnly()
    {
        var palette = new PaletteDefinition { Scope = PaletteScope.Local };
        palette.TryAdd(System("A"));
        palette.TryAdd(System("B"));
        palette.TryAdd(LocalAttribute("Cadence_1"));

        Assert.False(palette.CanMove(1, 2));
        Assert.False(palette.Move(1, 2));
        Assert.False(palette.Move(2, 0));
        Assert.True(palette.Move(1, 0));
        Assert.Equal(new[] { "B", "A", "Cadence_1" }, palette.Buttons.Select(b => b.TargetId));
    }

    [Fact]
    public void CloneIsIndependent()
    {
        var palette = new PaletteDefinition { Name = "Cells", Scope = PaletteScope.System, ButtonHeight = 24 };
        palette.TryAdd(System("A"));

        var copy = palette.Clone();
        copy.Buttons[0].TargetId = "B";
        copy.Name = "Other";

        Assert.Equal("A", palette.Buttons[0].TargetId);
        Assert.Equal("Cells", palette.Name);
        Assert.Equal(24, copy.ButtonHeight);
    }

    [Fact]
    public void ForbiddenReferencesReportsWhatASystemPaletteMayNotHold()
    {
        // Only a hand-edited file could produce this; the model reports it rather
        // than dropping the button silently.
        var palette = new PaletteDefinition { Scope = PaletteScope.System };
        palette.Buttons.Add(System("A"));
        palette.Buttons.Add(LocalAttribute("Cadence_1"));

        var forbidden = palette.ForbiddenReferences();
        Assert.Single(forbidden);
        Assert.Equal("Cadence_1", forbidden[0].TargetId);
    }

    [Fact]
    public void TheSystemStoreRoundTripsAPalette()
    {
        var palette = new PaletteDefinition
        {
            Name = "Cells",
            Scope = PaletteScope.System,
            ButtonHeight = 26,
            IsUserExtensible = true,
        };
        palette.TryAdd(System("Son Clave 3-2"));
        palette.TryAdd(new PaletteReference
        {
            Scope = PaletteScope.System,
            TargetId = "Cadence_1",
        });

        string json = PaletteAssetRegistry.Serialize(new[] { palette });
        var read = PaletteAssetRegistry.Deserialize(json);

        var back = Assert.Single(read);
        Assert.Equal("Cells", back.Name);
        Assert.Equal(26, back.ButtonHeight);
        Assert.True(back.IsUserExtensible);
        Assert.Equal(2, back.Buttons.Count);
        Assert.Equal(new[] { "Son Clave 3-2", "Cadence_1" }, back.Buttons.Select(b => b.TargetId));
    }

    [Fact]
    public void TheSystemStoreWritesTheTreeByName_AndNoKindOfButton()
    {
        var palette = new PaletteDefinition { Name = "Cells", Scope = PaletteScope.System };
        palette.TryAdd(System("A"));

        string json = PaletteAssetRegistry.Serialize(new[] { palette });

        Assert.Contains("\"System\"", json);
        // D252 sixteenth amendment: a button is an attribute's and says nothing else.
        Assert.DoesNotContain("Kind", json);
        Assert.DoesNotContain("TypeKey", json);
    }

    [Fact]
    public void TheCandidateCatalogOffersTheLibraryAttributesFirst_AndTheRhythmicCells()
    {
        var types = Zylafaun.Services.Palettes.PaletteCandidateCatalog.Types;

        // D258 point 3: Library Attribute stands first in the catalog — the studio
        // puts its own New Attribute entry right under it (D258 twelfth amendment), so
        // the two attribute entries sit together at the top of the drop list.
        Assert.Equal("Attribute", types[0].Key);
        Assert.Equal("Library Attribute", types[0].DisplayName);
        var cells = Zylafaun.Services.Palettes.PaletteCandidateCatalog.ByKey("RhythmicCells")!;

        // Every compiled cell is offered, as the attribute it would become (D252
        // sixteenth amendment), which no library holds yet: it has no reference.
        var candidates = cells.Enumerate(null);
        Assert.Equal(SystemRhythmCells.All.Count, candidates.Count);
        Assert.All(candidates, c =>
        {
            Assert.Null(c.Reference);
            Assert.Equal(Zylafaun.Models.ZySymbol.RhythmicCells, c.Attribute.PrimarySymbol);
            Assert.NotNull(SystemRhythmCells.ByName(c.Attribute.Name));
        });
    }

    [Fact]
    public void TheAttributeTypeHoldsTheSystemLibraryAndTheAssetsWithNoCompositionOpen()
    {
        var attributeType = Zylafaun.Services.Palettes.PaletteCandidateCatalog.ByKey("Attribute");
        Assert.NotNull(attributeType);

        // D260: with no composition open the type offers the system attribute
        // library's entries — every one a System reference — and (D252 eighteenth
        // amendment) the assets, as the attributes they would become, with none.
        var candidates = attributeType!.Enumerate(null);
        var stored = candidates.Where(c => c.Reference is not null).ToList();
        Assert.Equal(Zylafaun.Services.SystemAttributeLibrary.Instance.GetAll().Count, stored.Count);
        Assert.All(stored, c =>
        {
            Assert.True(c.Reference!.IsComplete);
            Assert.Equal(PaletteScope.System, c.Reference.Scope);
            Assert.Same(c.Attribute, SystemAttributeLibrary.Instance.Get(c.Reference.TargetId));
        });
        Assert.All(candidates.Where(c => c.Reference is null),
            c => Assert.NotNull(AssetAttributes.AssetAtomOf(c.Attribute)));
    }

    [Fact]
    public void APaletteReopensThroughThePaletteEditor()
    {
        // The Assets panel's Edit button and double-click route a listed palette to
        // the editor registered under this key — the Palette Creation Studio.
        Assert.Equal("Palette", PaletteDefinition.PaletteEditorKey);
        Assert.Equal(PaletteDefinition.PaletteEditorKey, new PaletteDefinition().EditorKey);
    }

    [Fact]
    public void TheBriefDescriptionReadsCountHeightAndExtensibility()
    {
        var one = new PaletteDefinition { ButtonHeight = 28 };
        one.TryAdd(System("Son Clave 3-2"));
        Assert.Equal("1 button  ·  height 28", one.DescribeBriefly());

        var two = new PaletteDefinition { IsUserExtensible = true };
        two.TryAdd(System("Son Clave 3-2"));
        two.TryAdd(System("Tresillo"));
        Assert.Equal("2 buttons  ·  height 21  ·  user extensible", two.DescribeBriefly());
    }

    /// <summary>
    /// D252 thirteenth amendment (his words 2026-11-30): "Local palettes are always
    /// extensible. System palettes may or may not be extensible."
    /// </summary>
    [Fact]
    public void ALocalPaletteIsAlwaysExtensible_AndASystemPaletteKeepsItsChoice()
    {
        // Whichever is set first, as a file may give them in either order.
        Assert.True(new PaletteDefinition { Scope = PaletteScope.Local, IsUserExtensible = false }.IsUserExtensible);
        Assert.True(new PaletteDefinition { IsUserExtensible = false, Scope = PaletteScope.Local }.IsUserExtensible);

        var palette = new PaletteDefinition { Scope = PaletteScope.System };
        Assert.False(palette.IsUserExtensible);

        // Made Local: extensible, whatever is set, and its copy too.
        palette.Scope = PaletteScope.Local;
        Assert.True(palette.IsUserExtensible);
        palette.IsUserExtensible = false;
        Assert.True(palette.IsUserExtensible);
        Assert.EndsWith("user extensible", palette.DescribeBriefly());
        Assert.True(palette.Clone().IsUserExtensible);

        // Back to System: the choice it has as a System palette, here "fixed"; the
        // copy of the Local palette, made System, reads the same choice.
        var copyMadeSystem = palette.Clone();
        copyMadeSystem.Scope = PaletteScope.System;
        Assert.False(copyMadeSystem.IsUserExtensible);
        palette.Scope = PaletteScope.System;
        Assert.False(palette.IsUserExtensible);

        palette.IsUserExtensible = true;
        Assert.True(palette.IsUserExtensible);
        Assert.True(palette.Clone().IsUserExtensible);
    }
}

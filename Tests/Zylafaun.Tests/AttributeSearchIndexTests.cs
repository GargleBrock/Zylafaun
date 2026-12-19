using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Palettes;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D538 second amendment (his design 2026-12-13): the attributes are indexed by their
/// search tags — name, Sememe, atoms, and a rhythm's meter and number of bars. D538 third
/// amendment (his order 2026-12-14): the Search box of the Palette Creation Studio takes
/// up to three entries with spaces between them, the name's, the Sememe's and the atoms',
/// "?" standing for any; one entry alone is read against all three kinds; and three lists
/// show the nearest names, Sememe tags and atom tags.
/// </summary>
public class AttributeSearchIndexTests
{
    private static Atom Bare(ZySymbol symbol) => new() { Symbol = symbol };

    private static Atom Valued(ZySymbol symbol, string type, string value) =>
        new() { Symbol = symbol, ValueType = type, Value = value };

    private static ZyAttribute Attr(string name, ZySymbol primary, params Atom[] atoms) =>
        new() { Name = name, PrimarySymbol = primary, Atoms = atoms.ToList() };

    private static ZyAttribute Rhythm(string name, int numerator, int denominator, int bars) =>
        AssetAttributes.Make(new RhythmAsset
        {
            ResourceNameId = name,
            Signature = new TimeSignature(numerator, denominator),
            BarCount = bars,
            GridResolution = numerator,
            Onsets = [new RhythmOnset(0, 1)],
        });

    private static ZyAttribute Cell(string name) => AssetAttributes.Make(SystemRhythmCells.ByName(name)!);

    private static AttributeSearchResult Search(string typed, params ZyAttribute[] attributes) =>
        new AttributeSearchIndex(attributes).Search(typed);

    /// <summary>The names of the attributes found, in the order found.</summary>
    private static string[] Names(string typed, params ZyAttribute[] attributes) =>
        Search(typed, attributes).Attributes.Select(place => attributes[place].Name).ToArray();

    // ── The table of symbol names ───────────────────────────────────────────

    [Fact]
    public void TheTable_GivesEverySymbolAnAttributeCanCarry_OnceAndByItsOwnName()
    {
        var expected = Enum.GetValues<ZySymbol>().Distinct()
            .Where(s => s != ZySymbol.Undefined && !ZySymbolGroups.IsSentinel(s)).ToArray();
        Assert.Equal(expected, SymbolTextTable.Rows.Select(r => r.Symbol));
        Assert.All(SymbolTextTable.Rows, r => Assert.Equal(r.Symbol, Enum.Parse<ZySymbol>(r.Name)));

        var half = SymbolTextTable.Rows.Single(r => r.Symbol == ZySymbol.PhrygianHalfCadence);
        Assert.Equal("Phrygian Half Cadence", half.Words);
        Assert.Equal("Modes", SymbolTextTable.Rows.Single(r => r.Symbol == ZySymbol.Dorian).GroupName);
        Assert.Equal("", SymbolTextTable.Rows.Single(r => r.Symbol == ZySymbol.Mode).GroupName);
    }

    [Theory]
    [InlineData("Dorian", "dorian", TextNearness.Whole)]
    [InlineData("Dorian", "dor", TextNearness.Begins)]
    [InlineData("Phrygian Half Cadence", "cad", TextNearness.WordBegins)]
    [InlineData("Decade cadence", "cad", TextNearness.WordBegins)]
    [InlineData("Decade", "cad", TextNearness.Contains)]
    [InlineData("Dorian", "lyd", TextNearness.None)]
    [InlineData("", "a", TextNearness.None)]
    public void ANearness_IsWhole_ThenBegins_ThenWordBegins_ThenContains(string text, string typed, int nearness)
        => Assert.Equal(nearness, TextNearness.Of(text, typed));

    // ── The entries of the Search box (D538 third amendment) ────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("?")]
    [InlineData("? ")]
    [InlineData("? ?")]
    public void NothingTyped_OrWildcardsOnly_AsksNothing(string typed)
    {
        var entries = AttributeSearchEntries.Read(typed);
        Assert.False(entries.IsError);
        Assert.True(entries.AsksNothing);
    }

    [Fact]
    public void OneEntryWithNoSpaceAfterIt_IsReadAgainstAllThreeKinds()
    {
        Assert.Equal(new AttributeSearchEntries("cad", "cad", "cad", IsOneEntryForAll: true, IsError: false),
            AttributeSearchEntries.Read("cad"));
        Assert.Equal(new AttributeSearchEntries("cad", "cad", "cad", IsOneEntryForAll: true, IsError: false),
            AttributeSearchEntries.Read("  cad"));
    }

    [Fact]
    public void FromTheFirstSpaceOn_TheEntriesAreTheNames_TheSememes_AndTheAtoms()
    {
        static AttributeSearchEntries Places(string? name, string? sememe, string? atom) =>
            new(name, sememe, atom, IsOneEntryForAll: false, IsError: false);

        Assert.Equal(Places("cad", null, null), AttributeSearchEntries.Read("cad "));
        Assert.Equal(Places("cad", "dor", null), AttributeSearchEntries.Read("cad dor"));
        Assert.Equal(Places("cad", "dor", "3/4"), AttributeSearchEntries.Read("cad dor 3/4"));
        Assert.Equal(Places("cad", "dor", "3/4"), AttributeSearchEntries.Read(" cad   dor  3/4  "));
        Assert.Equal(Places(null, "dor", null), AttributeSearchEntries.Read("? dor"));
        Assert.Equal(Places(null, null, "3/4"), AttributeSearchEntries.Read("? ? 3/4"));
        Assert.Equal(Places("cad", null, "3/4"), AttributeSearchEntries.Read("cad ? 3/4"));
    }

    [Theory]
    [InlineData("a b c d")]
    [InlineData("? b c d")]
    [InlineData("? ? ?")]
    [InlineData("? ? ? ")]
    public void MoreThanThreeEntries_OrThreeWildcards_IsAnError(string typed)
    {
        Assert.True(AttributeSearchEntries.Read(typed).IsError);

        var found = Search(typed, Attr("a", ZySymbol.Mode, Bare(ZySymbol.Dorian)));
        Assert.True(found.IsError);
        Assert.Empty(found.Attributes);
        Assert.Empty(found.SememeTags);
        Assert.Empty(found.AtomTags);
    }

    // ── The three lists ─────────────────────────────────────────────────────

    private static readonly ZyAttribute Density = Attr("Thick", ZySymbol.TextureDensity, Valued(ZySymbol.TextureDensity, "double", "0.8"));
    private static readonly ZyAttribute ModeA = new() { Name = "mode A", Atoms = { Valued(ZySymbol.Mode, "Symbol", "Dorian") } };
    private static readonly ZyAttribute Plain = Attr("Plain", ZySymbol.Dorian);

    [Fact]
    public void NothingTyped_ListsEveryAttributeInTheListsOrder_AndEveryTagAlphabetically()
    {
        foreach (string typed in new[] { "", "  ", "?" })
        {
            var found = Search(typed, Density, ModeA, Plain);
            Assert.False(found.IsError);
            Assert.Equal(new[] { 0, 1, 2 }, found.Attributes);
            Assert.Equal(new[] { "Dorian", "TextureDensity" }, found.SememeTags);
            Assert.Equal(new[] { "Dorian", "Mode", "TextureDensity" }, found.AtomTags);
        }
    }

    [Fact]
    public void OneEntryAlone_FindsNamesInTheNames_SememesInTheSememes_AtomsInTheAtoms()
    {
        var found = Search("dor", Density, ModeA, Plain);
        Assert.Empty(found.Attributes);                         // no NAME holds "dor"
        Assert.Equal(new[] { "Dorian" }, found.SememeTags);
        Assert.Equal(new[] { "Dorian" }, found.AtomTags);

        found = Search("mode", Density, ModeA, Plain);
        Assert.Equal(new[] { 1 }, found.Attributes);            // "mode A", by its name
        Assert.Equal(new[] { "Dorian" }, found.SememeTags);     // by its group, Modes
        Assert.Equal(new[] { "Mode" }, found.AtomTags);

        found = Search("THICK", Density, ModeA, Plain);
        Assert.Equal(new[] { 0 }, found.Attributes);
        Assert.Empty(found.SememeTags);
        Assert.Empty(found.AtomTags);
    }

    [Fact]
    public void WithSpaces_TheFirstEntryReadsTheName_TheSecondTheSememe_TheThirdTheAtoms()
    {
        Assert.Equal(new[] { "Plain" }, Names("? dorian", Density, ModeA, Plain));
        Assert.Equal(new[] { "Plain" }, Names("? modes", Density, ModeA, Plain));
        Assert.Equal(new[] { "mode A" }, Names("? ? dorian", Density, ModeA, Plain));
        Assert.Equal(new[] { "mode A" }, Names("? ? mode", Density, ModeA, Plain));
        Assert.Equal(new[] { "mode A" }, Names("mode ? dorian", Density, ModeA, Plain));
        Assert.Equal(new[] { "Thick" }, Names("thick texturedensity", Density, ModeA, Plain));
        Assert.Equal(new[] { "Thick" }, Names("? dens dens", Density, ModeA, Plain));
        Assert.Equal(new[] { "Thick" }, Names("thick ", Density, ModeA, Plain));

        Assert.Empty(Names("thick dorian", Density, ModeA, Plain));
        Assert.Empty(Names("plain ? dorian", Density, ModeA, Plain));
        Assert.Empty(Names("dorian ", Density, ModeA, Plain));   // a Sememe, typed in the name's place
        Assert.Empty(Names("? ? lydian", Density, ModeA, Plain));
    }

    [Fact]
    public void EachTagList_ReadsItsOwnEntryOnly()
    {
        var found = Search("thick dor", Density, ModeA, Plain);
        Assert.Empty(found.Attributes);
        Assert.Equal(new[] { "Dorian" }, found.SememeTags);
        Assert.Equal(new[] { "Dorian", "Mode", "TextureDensity" }, found.AtomTags);

        found = Search("? ? tex", Density, ModeA, Plain);
        Assert.Equal(new[] { "Dorian", "TextureDensity" }, found.SememeTags);
        Assert.Equal(new[] { "TextureDensity" }, found.AtomTags);
    }

    [Fact]
    public void EveryAtomIsRead_HoweverMany()
    {
        var many = Attr("Plan", ZySymbol.Mode, Bare(ZySymbol.Dorian), Bare(ZySymbol.Lydian), Valued(ZySymbol.Mode, "Symbol", "Phrygian"));
        foreach (string atom in new[] { "dorian", "lydian", "phrygian", "mode" })
            Assert.Equal(new[] { "Plan" }, Names("? ? " + atom, many));
        Assert.Empty(Names("? ? aeolian", many));
        Assert.Equal(new[] { "Dorian", "Lydian", "Mode", "Phrygian" }, Search("", many).AtomTags);
    }

    [Fact]
    public void AnAssetInAnAtom_IsReadByItsName_AndARhythmByItsMeterAndBars()
    {
        var rhythm = Rhythm("Sway", 3, 4, 2);
        var holder = Attr("Under the tune", ZySymbol.Mode, Bare(ZySymbol.Dorian), rhythm.Atoms[0]);
        foreach (string atom in new[] { "sway", "3/4", "2bars", "dorian", "rhythm" })
            Assert.Equal(new[] { "Under the tune" }, Names("? ? " + atom, holder));
        Assert.Equal(new[] { "2bars", "3/4", "Dorian", "Rhythm", "Sway" },
            Search("", holder).AtomTags.OrderBy(tag => tag, StringComparer.Ordinal));

        // The rhythm's own attribute carries the rhythm's name as its own: no second tag of it.
        Assert.DoesNotContain("Sway", Search("", rhythm).AtomTags);
    }

    // ── The meter and the number of bars ────────────────────────────────────

    [Fact]
    public void ARhythm_IsFoundByItsMeter()
    {
        var all = new[] { Rhythm("One", 3, 4, 1), Rhythm("Two", 3, 8, 2), Rhythm("Three", 13, 4, 1), Rhythm("Four", 4, 4, 2), Cell("Gallop") };
        Assert.Equal(new[] { "One" }, Names("? ? 3/4", all));       // not 13/4
        Assert.Equal(new[] { "One", "Two" }, Names("? ? 3/", all));
        Assert.Equal(new[] { "Three" }, Names("? ? 13/4", all));
        Assert.Empty(Names("? ? 3", all));                          // a figure alone asks for no meter
        Assert.Equal(new[] { "One" }, Names("? rhythm 3/4", all));
        Assert.Equal(new[] { "One" }, Names("one rhythm 3/4", all));
        Assert.Empty(Names("? rhythmiccells 3/4", all));

        // A number in a tag is read as a number: 3/4 before 13/4.
        Assert.Equal(new[] { "3/4", "3/8", "4/4", "13/4" }, Search("", all).AtomTags.Where(tag => tag.Contains('/')));
        Assert.Equal(new[] { "3/4", "3/8" }, Search("3/", all).AtomTags);
    }

    [Fact]
    public void ARhythm_IsFoundByItsNumberOfBars()
    {
        var all = new[] { Rhythm("One", 3, 4, 1), Rhythm("Two", 3, 4, 2), Rhythm("Twelve", 4, 4, 12), Cell("Gallop") };
        Assert.Equal(new[] { "One" }, Names("? ? 1bar", all));
        Assert.Equal(new[] { "One" }, Names("? ? 1bars", all));
        Assert.Equal(new[] { "Two" }, Names("? ? 2bars", all));     // not 12 bars
        Assert.Equal(new[] { "Two" }, Names("? ? 2BAR", all));
        Assert.Equal(new[] { "Two" }, Names("? ? 2b", all));
        Assert.Equal(new[] { "Twelve" }, Names("? ? 12bars", all));
        Assert.Empty(Names("? ? 2", all));                          // a figure alone asks for no number of bars
        Assert.Empty(Names("? ? 2barsx", all));

        Assert.Equal(new[] { "1bar", "2bars", "12bars" }, Search("", all).AtomTags.Where(tag => tag.Contains("bar")));
        Assert.Equal(new[] { "2bars" }, Search("2b", all).AtomTags);
    }

    [Fact]
    public void ARhythmThatCannotBeRead_IsStillFoundByItsName()
    {
        var broken = Rhythm("Torn", 3, 4, 1);
        broken.Atoms[0].Value = "not json";
        Assert.Equal(new[] { "Torn" }, Names("torn", broken));
        Assert.Empty(Names("? ? 3/4", broken));
    }

    // ── The nearest first ───────────────────────────────────────────────────

    [Fact]
    public void TheNearestNamesComeFirst_AndEquallyNearOnesAlphabetically()
    {
        var contains = Attr("Decade", ZySymbol.Mode);
        var later = Attr("My cadence", ZySymbol.Mode);
        var begins = Attr("Cadential", ZySymbol.Mode);
        var whole = Attr("cad", ZySymbol.Mode);
        Assert.Equal(new[] { "cad", "Cadential", "My cadence", "Decade" }, Names("cad", contains, later, begins, whole));

        Assert.Equal(new[] { "alpha cadence", "Beta cadence", "Zeta cadence" },
            Names("cad", Attr("Zeta cadence", ZySymbol.Mode), Attr("alpha cadence", ZySymbol.Mode), Attr("Beta cadence", ZySymbol.Mode)));
    }

    [Fact]
    public void ASememeFoundByItsOwnName_ComesBeforeOneFoundByItsGroup()
    {
        var found = Search("? mode", Attr("B", ZySymbol.Dorian), Attr("A", ZySymbol.Mode));
        Assert.Equal(new[] { "Mode", "Dorian" }, found.SememeTags);
        Assert.Equal(new[] { 1, 0 }, found.Attributes);
    }

    [Fact]
    public void TheAttributesNearestInEveryEntry_ComeFirst()
    {
        var far = Attr("Recado", ZySymbol.Dorian);        // contains "cad"
        var near = Attr("Cadenza", ZySymbol.Dorian);      // begins with it
        var other = Attr("Cadence", ZySymbol.Lydian);
        Assert.Equal(new[] { "Cadenza", "Recado" }, Names("cad dorian", far, near, other));
    }

    // ── A Sememe tag or an atom tag picked in its list (D538 fourth amendment) ──

    private static string[] Picked(ZyAttribute[] all, string typed, string? sememe, string? atom) =>
        new AttributeSearchIndex(all).Search(typed, sememe, atom).Attributes.Select(place => all[place].Name).ToArray();

    private static readonly ZyAttribute[] Mixed =
    {
        Rhythm("Waltz", 3, 4, 1), Rhythm("March", 4, 4, 2), Rhythm("Bolero", 3, 4, 2),
        Cell("Gallop"),
        Attr("Final", ZySymbol.Cadence, Bare(ZySymbol.PhrygianHalfCadence)),
        Attr("Row of cadences", ZySymbol.Mode, Bare(ZySymbol.PhrygianHalfCadence), Bare(ZySymbol.Dorian)),
    };

    [Fact]
    public void APickedSememe_ListsOnlyItsAttributes_AndOnlyTheirAtomTags()
    {
        // "r" typed: Rhythm stands in the Sememes list; it is then clicked.
        var found = new AttributeSearchIndex(Mixed).Search("r", "Rhythm", null);
        Assert.Equal(new[] { "Bolero", "March", "Waltz" }, found.Attributes.Select(place => Mixed[place].Name));
        Assert.Equal(new[] { "1bar", "2bars", "3/4", "4/4", "Rhythm" }, found.AtomTags.OrderBy(tag => tag, StringComparer.Ordinal));

        // The exact Sememe: not the cells, whose Sememe begins with the same letters.
        Assert.DoesNotContain("Gallop", Picked(Mixed, "r", "Rhythm", null));
        Assert.Equal(new[] { "Gallop" }, Picked(Mixed, "r", "RhythmicCells", null));

        // The Sememes list is what it was before the click, so the picked tag stays in it.
        Assert.Equal(new AttributeSearchIndex(Mixed).Search("r").SememeTags, found.SememeTags);

        // With nothing typed too.
        Assert.Equal(new[] { "Final" }, Picked(Mixed, "", "Cadence", null));
        Assert.Equal(new[] { "PhrygianHalfCadence" }, new AttributeSearchIndex(Mixed).Search("", "Cadence", null).AtomTags);
    }

    [Fact]
    public void APickedAtomTag_ListsOnlyTheAttributesThatHoldIt()
    {
        Assert.Equal(new[] { "Final", "Row of cadences" }, Picked(Mixed, "", null, "PhrygianHalfCadence"));
        Assert.Equal(new[] { "Bolero", "Waltz" }, Picked(Mixed, "", null, "3/4"));
        Assert.Equal(new[] { "Bolero", "March" }, Picked(Mixed, "3", null, "2bars"));

        // The atom tags are not narrowed by a picked atom tag: the others stay to be clicked.
        Assert.Equal(new AttributeSearchIndex(Mixed).Search("").AtomTags, new AttributeSearchIndex(Mixed).Search("", null, "3/4").AtomTags);
    }

    [Fact]
    public void APickedSememeAndAPickedAtomTag_NarrowTogether()
    {
        Assert.Equal(new[] { "Final" }, Picked(Mixed, "", "Cadence", "PhrygianHalfCadence"));
        Assert.Equal(new[] { "Bolero", "Waltz" }, Picked(Mixed, "", "Rhythm", "3/4"));
        Assert.Equal(new[] { "Bolero", "March" }, Picked(Mixed, "? ? 2bars", "Rhythm", null));
        Assert.Empty(Picked(Mixed, "", "Cadence", "3/4"));
    }

    [Fact]
    public void WithSpacesTyped_TheEntriesOfTheOtherKindsStillNarrow_AndAPickStandsInPlaceOfItsOwnEntry()
    {
        // The name's entry still narrows; the Sememe's entry "r" found the tag and is replaced by the pick.
        Assert.Equal(new[] { "March" }, Picked(Mixed, "ma r", "Rhythm", null));
        Assert.Empty(Picked(Mixed, "ma r", "Cadence", null));

        // The atoms' entry narrows the Atoms list inside the picked Sememe.
        Assert.Equal(new[] { "3/4" }, new AttributeSearchIndex(Mixed).Search("? r 3/", "Rhythm", null).AtomTags);
        Assert.Equal(new[] { "Bolero", "Waltz" }, Picked(Mixed, "? r 3/", "Rhythm", null));
    }

    [Fact]
    public void APickedTagThatNoAttributeCarries_FindsNothing_AndAnErrorStaysAnError()
    {
        Assert.Empty(Picked(Mixed, "", "Lydian", null));
        Assert.Empty(Picked(Mixed, "", "not a symbol", null));
        Assert.Empty(Picked(Mixed, "", null, "7/8"));
        Assert.True(new AttributeSearchIndex(Mixed).Search("? ? ?", "Rhythm", null).IsError);
    }

    // ── The tags of a name clicked in the Names list (D538 fifth amendment) ──

    [Fact]
    public void TheTagsOfAnAttribute_AreItsSememeAndItsAtomTags_AndNoOthers()
    {
        var index = new AttributeSearchIndex(Mixed);

        var bolero = index.TagsOf(new[] { 2 });
        Assert.Equal(new[] { "Rhythm" }, bolero.SememeTags);
        Assert.Equal(new[] { "2bars", "3/4", "Rhythm" }, bolero.AtomTags.OrderBy(tag => tag, StringComparer.Ordinal));
        Assert.Equal(new[] { 2 }, bolero.Attributes);

        var row = index.TagsOf(new[] { 5 });
        Assert.Equal(new[] { "Mode" }, row.SememeTags);
        Assert.Equal(new[] { "Dorian", "PhrygianHalfCadence" }, row.AtomTags);

        // Several names highlighted: the tags of all of them.
        var two = index.TagsOf(new[] { 3, 4 });
        Assert.Equal(new[] { "Cadence", "RhythmicCells" }, two.SememeTags);
        Assert.Equal(new[] { "PhrygianHalfCadence", "RhythmicCells" }, two.AtomTags);

        Assert.Empty(index.TagsOf(Array.Empty<int>()).SememeTags);
    }

    // ── A list that does not follow the Search box (D538 sixth and seventh amendments) ────

    [Fact]
    public void AListThatDoesNotFollowTheSearchBox_HoldsNothing_AndTheOthersAnswer()
    {
        var index = new AttributeSearchIndex(Mixed);

        foreach (string typed in new[] { "r", "rhy", "? cadence", "? ? 3/4", "wal rhythm 3/4" })
        {
            var all = index.Search(typed);
            var namesOff = index.Search(typed, following: new ListsFollowingSearch(false, true, true));
            Assert.Empty(namesOff.Attributes);
            Assert.Equal(all.SememeTags, namesOff.SememeTags);
            Assert.Equal(all.AtomTags, namesOff.AtomTags);

            var sememesOff = index.Search(typed, following: new ListsFollowingSearch(true, false, true));
            Assert.Equal(all.Attributes, sememesOff.Attributes);
            Assert.Empty(sememesOff.SememeTags);
            Assert.Equal(all.AtomTags, sememesOff.AtomTags);

            var atomsOff = index.Search(typed, following: new ListsFollowingSearch(true, true, false));
            Assert.Equal(all.Attributes, atomsOff.Attributes);
            Assert.Equal(all.SememeTags, atomsOff.SememeTags);
            Assert.Empty(atomsOff.AtomTags);
        }
    }

    /// <summary>D538 seventh amendment, his words 2026-12-19: "It should display nothing
    /// until an element is clicked in an unchecked box, and then it should display
    /// matches."</summary>
    [Fact]
    public void AListThatDoesNotFollowTheSearchBox_HoldsWhatMatchesATagPickedInAnother_WhateverIsTyped()
    {
        ZyAttribute waltz = Rhythm("Waltz", 3, 4, 1), march = Rhythm("March", 4, 4, 2), gallop = Cell("Gallop"),
            final = Attr("Final", ZySymbol.Cadence, new Atom { Symbol = ZySymbol.Rhythm });
        var attributes = new[] { waltz, march, gallop, final };
        var index = new AttributeSearchIndex(attributes);
        string[] NamesOf(AttributeSearchResult found) => found.Attributes.Select(place => attributes[place].Name).ToArray();

        foreach (string typed in new[] { "", "rhy", "cad", "? ? 3/4", "a b c d" })
        {
            // Names: the attributes of the Sememe, those that hold the atom, or both.
            var namesOff = new ListsFollowingSearch(false, true, true);
            Assert.Equal(new[] { "March", "Waltz" }, NamesOf(index.Search(typed, "Rhythm", following: namesOff)));
            Assert.Equal(new[] { "Final", "March", "Waltz" }, NamesOf(index.Search(typed, null, "Rhythm", namesOff)));
            Assert.Equal(new[] { "Final" }, NamesOf(index.Search(typed, "Cadence", "Rhythm", namesOff)));

            // Sememes: those of the attributes that hold the atom.
            var sememesOff = new ListsFollowingSearch(true, false, true);
            Assert.Equal(new[] { "Cadence", "Rhythm" }, index.Search(typed, null, "Rhythm", sememesOff).SememeTags);
            Assert.Equal(new[] { "Rhythm" }, index.Search(typed, null, "3/4", sememesOff).SememeTags);

            // Atoms: those of the attributes of the Sememe.
            var atomsOff = new ListsFollowingSearch(true, true, false);
            Assert.Equal(index.Search("", "Rhythm").AtomTags, index.Search(typed, "Rhythm", following: atomsOff).AtomTags);

            // A tag picked in the list itself stays in it.
            Assert.Equal(new[] { "Rhythm" }, index.Search(typed, "Rhythm", following: sememesOff).SememeTags);
            Assert.Equal(new[] { "3/4" }, index.Search(typed, null, "3/4", atomsOff).AtomTags);
        }
    }

    [Fact]
    public void OneEntryNarrowsTheNamesInsideASememePickedInAListThatDoesNotFollow()
    {
        var index = new AttributeSearchIndex(Mixed);
        string one = Mixed[index.Search("", "Rhythm").Attributes[0]].Name;

        // The list follows: the entry may have been typed to find the Sememe, and narrows no more.
        Assert.Equal(index.Search("", "Rhythm").Attributes, index.Search(one, "Rhythm").Attributes);

        // It does not follow: the entry was typed for the names.
        var inside = index.Search(one, "Rhythm", following: new ListsFollowingSearch(true, false, true));
        Assert.Equal(new[] { one }, inside.Attributes.Select(place => Mixed[place].Name));
    }

    // ── The studio's Search box ─────────────────────────────────────────────

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static readonly MethodInfo TypePicked = typeof(PaletteCreationStudioDialog).GetMethod(
        "CandidateTypeList_SelectedItemChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>Picks a type in the drop list, as a pick by hand would.</summary>
    private static void PickType(PaletteCreationStudioDialog studio, string key)
    {
        studio.CandidateTypeList.SelectedItem = PaletteCandidateCatalog.ByKey(key);
        TypePicked.Invoke(studio, new object?[] { studio.CandidateTypeList, EventArgs.Empty });
        Pump();
    }

    private static string[] Listed(System.Windows.Controls.ListBox list) =>
        list.Items.Cast<object>().Select(row => row.ToString()!).ToArray();

    /// <summary>
    /// Tells a box that the typing cursor is in it, or is not. A test window stands off
    /// screen and never takes the keyboard from the window he is working in, so the
    /// property is set through its private key.
    /// </summary>
    private static void SetFocused(UIElement box, bool focused)
    {
        var key = (DependencyPropertyKey)typeof(UIElement)
            .GetField("IsKeyboardFocusedPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        if (focused) box.SetValue(key, true);
        else box.ClearValue(key);
    }

    /// <summary>The color of the frame as it is drawn, read from the frame itself, not from the box's property.</summary>
    private static Color OutlineOf(System.Windows.Controls.TextBox box)
    {
        box.ApplyTemplate();
        var frame = (System.Windows.Controls.Border)VisualTreeHelper.GetChild(box, 0);
        return ((SolidColorBrush)frame.BorderBrush).Color;
    }

    [Fact]
    public void InTheStudio_TheThreeListsShowTheMatchesAsTheBoxIsTyped_AndAnAttributeAddedMeanwhileIsFound() =>
        TestApplication.RunOnApplicationThread(() =>
        {
            using var library = SystemAttributeLibrary.UseStandIn(
                Rhythm("Waltz", 3, 4, 1), Rhythm("March", 4, 4, 2), Cell("Gallop"), Attr("Final", ZySymbol.Cadence));
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => null,
            };
            studio.CloseAskOverride = _ => true;
            studio.StartOverAskOverride = _ => true;
            studio.Show();
            try
            {
                Pump();

                // Another type: no Search box, no tag lists, no headings.
                PickType(studio, PaletteCandidateCatalog.RhythmicCellsKey);
                Assert.Equal(Visibility.Collapsed, studio.AttributeSearchBox.Visibility);
                Assert.Equal(Visibility.Collapsed, studio.SememeTagList.Visibility);
                Assert.Equal(Visibility.Collapsed, studio.AtomTagList.Visibility);
                Assert.Equal(Visibility.Collapsed, studio.NameListHeading.Visibility);
                double areaHeight = studio.AvailableArea.ActualHeight;
                Assert.Equal(areaHeight, studio.AvailableList.ActualHeight);

                PickType(studio, PaletteCandidateCatalog.AttributesKey);
                Assert.Equal(Visibility.Visible, studio.AttributeSearchBox.Visibility);
                Assert.Equal(Visibility.Visible, studio.SememeTagList.Visibility);
                Assert.Equal(Visibility.Visible, studio.AtomTagList.Visibility);
                Assert.Equal(Visibility.Visible, studio.NameListHeading.Visibility);

                // Nothing else in the window moves: the three lists and their headings
                // stand in the height the one list had.
                Assert.Equal(areaHeight, studio.AvailableArea.ActualHeight);
                Assert.Equal(studio.AvailableList.ActualHeight, studio.SememeTagList.ActualHeight);
                Assert.Equal(studio.AvailableList.ActualHeight, studio.AtomTagList.ActualHeight);

                // The Search box runs from where the label began to where the drop list above ends.
                Assert.Equal(studio.CandidateTypeLane.ActualWidth, studio.AttributeSearchBox.ActualWidth);
                Assert.Equal(
                    studio.CandidateTypeLane.TranslatePoint(new Point(0, 0), studio).X,
                    studio.AttributeSearchBox.TranslatePoint(new Point(0, 0), studio).X, 3);
                Assert.Equal(
                    studio.AttributeSearchLabel.TranslatePoint(new Point(0, 0), studio).X,
                    studio.AttributeSearchBox.TranslatePoint(new Point(0, 0), studio).X, 3);
                Assert.True(studio.AttributeSearchLabel.TranslatePoint(new Point(0, 0), studio).Y
                            < studio.AttributeSearchBox.TranslatePoint(new Point(0, 0), studio).Y);

                Assert.Equal(4, Listed(studio.AvailableList).Length);
                Assert.Equal(new[] { "Cadence", "Rhythm", "RhythmicCells" }, Listed(studio.SememeTagList));
                Assert.Equal(new[] { "1bar", "2bars", "3/4", "4/4", "Rhythm", "RhythmicCells" },
                    Listed(studio.AtomTagList).OrderBy(tag => tag, StringComparer.Ordinal));

                studio.AttributeSearchBox.Text = "? rhythm 3/4";
                Assert.Equal(new[] { "Waltz" }, Listed(studio.AvailableList));
                Assert.Equal(new[] { "Rhythm", "RhythmicCells" }, Listed(studio.SememeTagList));
                Assert.Equal(new[] { "3/4" }, Listed(studio.AtomTagList));

                studio.AttributeSearchBox.Text = "? ? 2bars";
                Assert.Equal(new[] { "March" }, Listed(studio.AvailableList));

                // One entry alone: each list shows what it holds of it.
                studio.AttributeSearchBox.Text = "cad";
                Assert.Empty(Listed(studio.AvailableList));
                Assert.Equal(new[] { "Cadence" }, Listed(studio.SememeTagList));
                Assert.Empty(Listed(studio.AtomTagList));
                studio.AttributeSearchBox.Text = "rhy";
                Assert.Equal(new[] { "Rhythm", "RhythmicCells" }, Listed(studio.AtomTagList));
                studio.AttributeSearchBox.Text = "? cad";
                Assert.Equal(new[] { "Final" }, Listed(studio.AvailableList));

                // More than three entries, or three wildcards: nothing listed, the box outlined in the warning color.
                var passive = OutlineOf(studio.AttributeSearchBox);
                studio.AttributeSearchBox.Text = "? ? ?";
                Assert.Empty(Listed(studio.AvailableList));
                Assert.Empty(Listed(studio.SememeTagList));
                Assert.Empty(Listed(studio.AtomTagList));
                Assert.Equal(Colors.Magenta, OutlineOf(studio.AttributeSearchBox));
                studio.AttributeSearchBox.Text = "a b c d";
                Assert.Equal(Colors.Magenta, OutlineOf(studio.AttributeSearchBox));

                // His report of step 86: with the typing cursor in the box, the blue of a
                // box being typed in covered the magenta. The cursor is put there as it is
                // for a window in use, and the blue is seen to show before the error.
                studio.AttributeSearchBox.Text = "a";
                SetFocused(studio.AttributeSearchBox, true);
                Assert.Equal(Color.FromRgb(0x56, 0x9D, 0xE5), OutlineOf(studio.AttributeSearchBox));
                studio.AttributeSearchBox.Text = "? ? ?";
                Assert.Equal(Colors.Magenta, OutlineOf(studio.AttributeSearchBox));
                studio.AttributeSearchBox.Text = "";
                Assert.Equal(Color.FromRgb(0x56, 0x9D, 0xE5), OutlineOf(studio.AttributeSearchBox));
                SetFocused(studio.AttributeSearchBox, false);

                studio.AttributeSearchBox.Text = "";
                Assert.Equal(passive, OutlineOf(studio.AttributeSearchBox));
                Assert.Equal(4, Listed(studio.AvailableList).Length);

                // A click on a name selects the attribute: Add is ready for it.
                studio.AttributeSearchBox.Text = "wal";
                Assert.False(studio.AddButton.IsEnabled);
                studio.AvailableList.SelectedIndex = 0;
                Assert.True(studio.AddButton.IsEnabled);

                // A click on a Sememe (D538 fourth amendment): only its attributes in
                // Names, only their atom tags in Atoms; the Sememes list stands as it was.
                studio.AttributeSearchBox.Text = "r";
                Assert.Equal(new[] { "Rhythm", "RhythmicCells" }, Listed(studio.SememeTagList));
                studio.SememeTagList.SelectedItem = "Rhythm";
                Assert.Equal(new[] { "March", "Waltz" }, Listed(studio.AvailableList));
                Assert.Equal(new[] { "1bar", "2bars", "3/4", "4/4", "Rhythm" },
                    Listed(studio.AtomTagList).OrderBy(tag => tag, StringComparer.Ordinal));
                Assert.Equal(new[] { "Rhythm", "RhythmicCells" }, Listed(studio.SememeTagList));
                Assert.Equal("Rhythm", studio.SememeTagList.SelectedItem);

                // A click on an atom tag: only the attributes that hold it.
                studio.AtomTagList.SelectedItem = "3/4";
                Assert.Equal(new[] { "Waltz" }, Listed(studio.AvailableList));
                Assert.Equal("Rhythm", studio.SememeTagList.SelectedItem);
                Assert.Equal("3/4", studio.AtomTagList.SelectedItem);

                // Another Sememe clicked, whose attributes do not hold that atom tag: it is no longer picked.
                studio.SememeTagList.SelectedItem = "RhythmicCells";
                Assert.Equal(new[] { "Gallop" }, Listed(studio.AvailableList));
                Assert.Null(studio.AtomTagList.SelectedItem);
                Assert.Equal(new[] { "RhythmicCells" }, Listed(studio.AtomTagList));

                // The highlight taken off: the lists as the Search box alone gives them.
                studio.SememeTagList.SelectedItem = null;
                Assert.Equal(new[] { "March" }, Listed(studio.AvailableList));     // the names that hold "r"
                Assert.Equal(new[] { "Rhythm", "RhythmicCells" }, Listed(studio.AtomTagList));

                // A change in the Search box starts again with nothing highlighted.
                studio.SememeTagList.SelectedItem = "Rhythm";
                studio.AttributeSearchBox.Text = "";
                Assert.Null(studio.SememeTagList.SelectedItem);
                Assert.Equal(4, Listed(studio.AvailableList).Length);
                studio.AtomTagList.SelectedItem = "2bars";
                Assert.Equal(new[] { "March" }, Listed(studio.AvailableList));
                studio.AtomTagList.SelectedItem = null;

                // A click on a name (D538 fifth amendment): its Sememe and its atom tags
                // show, and nothing else; the Names list stands as it was.
                Assert.Equal(4, Listed(studio.AvailableList).Length);
                studio.AvailableList.SelectedItem = studio.AvailableList.Items.Cast<object>().Single(row => row.ToString() == "Waltz");
                Assert.Equal(new[] { "Rhythm" }, Listed(studio.SememeTagList));
                Assert.Equal(new[] { "1bar", "3/4", "Rhythm" }, Listed(studio.AtomTagList).OrderBy(tag => tag, StringComparer.Ordinal));
                Assert.Equal(4, Listed(studio.AvailableList).Length);
                Assert.Null(studio.SememeTagList.SelectedItem);

                // Another name clicked: its tags instead. Final has a Sememe and no atom.
                studio.AvailableList.SelectedItem = studio.AvailableList.Items.Cast<object>().Single(row => row.ToString() == "Final");
                Assert.Equal(new[] { "Cadence" }, Listed(studio.SememeTagList));
                Assert.Empty(Listed(studio.AtomTagList));

                // The highlight gone from the Names list: every tag again.
                studio.AvailableList.UnselectAll();
                Assert.Equal(new[] { "Cadence", "Rhythm", "RhythmicCells" }, Listed(studio.SememeTagList));
                Assert.Equal(6, Listed(studio.AtomTagList).Length);

                // A name clicked, then its Sememe clicked in the Sememes list: every
                // attribute of that Sememe in Names, as a click there always gives.
                studio.AvailableList.SelectedItem = studio.AvailableList.Items.Cast<object>().Single(row => row.ToString() == "Waltz");
                studio.SememeTagList.SelectedItem = "Rhythm";
                Assert.Equal(new[] { "March", "Waltz" }, Listed(studio.AvailableList));
                Assert.Equal("Rhythm", studio.SememeTagList.SelectedItem);
                Assert.Equal(new[] { "Rhythm", "RhythmicCells", "Cadence" }.OrderBy(t => t), Listed(studio.SememeTagList).OrderBy(t => t));

                // With a Sememe picked, a name clicked keeps the pick highlighted among its tags.
                studio.AvailableList.SelectedItem = studio.AvailableList.Items.Cast<object>().Single(row => row.ToString() == "March");
                Assert.Equal(new[] { "Rhythm" }, Listed(studio.SememeTagList));
                Assert.Equal("Rhythm", studio.SememeTagList.SelectedItem);
                Assert.Equal(new[] { "2bars", "4/4", "Rhythm" }, Listed(studio.AtomTagList).OrderBy(tag => tag, StringComparer.Ordinal));
                studio.AttributeSearchBox.Text = "x";
                studio.AttributeSearchBox.Text = "";
                Assert.Null(studio.SememeTagList.SelectedItem);

                // Another window adds an attribute; this one comes to the front again.
                SystemAttributeLibrary.Instance.TryAdd(Rhythm("Minuet", 3, 4, 2));
                studio.NoteCameToFront();
                studio.AttributeSearchBox.Text = "? ? 3/4";
                Assert.Equal(new[] { "Minuet", "Waltz" }, Listed(studio.AvailableList));

                // Another type: the box is hidden and what it holds does not shorten the list.
                PickType(studio, PaletteCandidateCatalog.RhythmicCellsKey);
                Assert.Equal(Visibility.Collapsed, studio.AttributeSearchBox.Visibility);
                Assert.Equal(SystemRhythmCells.All.Count, Listed(studio.AvailableList).Length);
            }
            finally
            {
                try { studio.Close(); } catch (InvalidOperationException) { }
            }
        });

    /// <summary>A click on one of the check / X buttons, as by hand.</summary>
    private static void ClickToggle(System.Windows.Controls.Primitives.ToggleButton button)
    {
        button.IsChecked = button.IsChecked != true;
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));
        Pump();
    }

    /// <summary>The color the button's check mark or X is drawn in.</summary>
    private static Color GlyphOf(System.Windows.Controls.Primitives.ToggleButton button)
    {
        button.ApplyTemplate();
        var glyph = (System.Windows.Shapes.Path)button.Template.FindName("Glyph", button);
        return ((SolidColorBrush)glyph.Stroke).Color;
    }

    [Fact]
    public void InTheStudio_AListUnderAnX_IsEmptyUntilAClickInAnother_AndLeftAloneByTheSearchBox() =>
        TestApplication.RunOnApplicationThread(() =>
        {
            using var library = SystemAttributeLibrary.UseStandIn(
                Rhythm("Waltz", 3, 4, 1), Rhythm("March", 4, 4, 2), Cell("Gallop"), Attr("Final", ZySymbol.Cadence));
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => null,
            };
            studio.CloseAskOverride = _ => true;
            studio.StartOverAskOverride = _ => true;
            studio.Show();
            try
            {
                Pump();
                var pairs = new (System.Windows.Controls.Primitives.ToggleButton Button, FrameworkElement Heading, System.Windows.Controls.ListBox List)[]
                {
                    (studio.NamesFollowSearch, studio.NameListHeading, studio.AvailableList),
                    (studio.SememesFollowSearch, studio.SememeTagListHeading, studio.SememeTagList),
                    (studio.AtomsFollowSearch, studio.AtomTagListHeading, studio.AtomTagList),
                };

                // On opening every one is a green check mark, in its heading's lane, at its list's right edge.
                foreach (var (button, heading, list) in pairs)
                {
                    Assert.Equal(Visibility.Visible, button.Visibility);
                    Assert.True(button.IsChecked);
                    Assert.Equal(Color.FromRgb(0, 0xFF, 0), GlyphOf(button));
                    var at = button.TranslatePoint(new Point(0, 0), studio);
                    var listAt = list.TranslatePoint(new Point(0, 0), studio);
                    Assert.Equal(listAt.X + list.ActualWidth, at.X + button.ActualWidth, 3);
                    Assert.True(at.Y + button.ActualHeight <= listAt.Y);
                    double headingMiddle = heading.TranslatePoint(new Point(0, heading.ActualHeight / 2), studio).Y;
                    Assert.Equal(headingMiddle, at.Y + button.ActualHeight / 2, 0);
                }

                // Another type has one list and no Search box: no buttons.
                PickType(studio, PaletteCandidateCatalog.RhythmicCellsKey);
                Assert.All(pairs, pair => Assert.Equal(Visibility.Collapsed, pair.Button.Visibility));
                PickType(studio, PaletteCandidateCatalog.AttributesKey);

                void ClickName(string name) => studio.AvailableList.SelectedItem =
                    studio.AvailableList.Items.Cast<object>().Single(row => row.ToString() == name);

                // X on Names: white, and the list is empty, whatever is typed.
                ClickToggle(studio.NamesFollowSearch);
                Assert.Equal(Colors.White, GlyphOf(studio.NamesFollowSearch));
                Assert.Empty(Listed(studio.AvailableList));
                studio.AttributeSearchBox.Text = "rhy";
                Assert.Empty(Listed(studio.AvailableList));
                Assert.Equal(new[] { "Rhythm", "RhythmicCells" }, Listed(studio.SememeTagList));

                // A Sememe clicked: Names shows its attributes. Clicked again, its highlight
                // gone, Names is empty again.
                studio.SememeTagList.SelectedItem = "Rhythm";
                Assert.Equal(new[] { "March", "Waltz" }, Listed(studio.AvailableList));
                studio.SememeTagList.SelectedItem = null;
                Assert.Empty(Listed(studio.AvailableList));
                studio.SememeTagList.SelectedItem = "Rhythm";

                // Typing changes nothing in Names: its entries, its highlight, its place.
                ClickName("Waltz");
                object standing = studio.AvailableList.ItemsSource;
                studio.AttributeSearchBox.Text = "cad";
                Assert.Same(standing, studio.AvailableList.ItemsSource);
                Assert.Equal("Waltz", studio.AvailableList.SelectedItem?.ToString());
                Assert.True(studio.AddButton.IsEnabled);
                Assert.Equal(new[] { "Cadence" }, Listed(studio.SememeTagList));
                Assert.Empty(Listed(studio.AtomTagList));

                // The same after another window has come between: the rows are read again,
                // and the name stays highlighted. Nor does text that cannot be read empty it.
                studio.NoteCameToFront();
                studio.AttributeSearchBox.Text = "cade";
                Assert.Equal(new[] { "March", "Waltz" }, Listed(studio.AvailableList));
                Assert.Equal("Waltz", studio.AvailableList.SelectedItem?.ToString());
                studio.AttributeSearchBox.Text = "a b c d";
                Assert.Equal(new[] { "March", "Waltz" }, Listed(studio.AvailableList));
                Assert.Empty(Listed(studio.SememeTagList));

                // Another click, another set of matches: by a Sememe, then by an atom.
                studio.AttributeSearchBox.Text = "";
                studio.SememeTagList.SelectedItem = "Cadence";
                Assert.Equal(new[] { "Final" }, Listed(studio.AvailableList));
                studio.SememeTagList.SelectedItem = null;
                studio.AtomTagList.SelectedItem = "3/4";
                Assert.Equal(new[] { "Waltz" }, Listed(studio.AvailableList));

                // The check mark back: the list answers at once to what stands in the box.
                studio.AttributeSearchBox.Text = "mar";
                ClickToggle(studio.NamesFollowSearch);
                Assert.Equal(Color.FromRgb(0, 0xFF, 0), GlyphOf(studio.NamesFollowSearch));
                Assert.Equal(new[] { "March" }, Listed(studio.AvailableList));
                studio.AttributeSearchBox.Text = "";

                // The X given while a Sememe is highlighted: its matches show at once. Given to
                // the list the highlight is in, that list is empty and the highlight gone.
                studio.SememeTagList.SelectedItem = "Rhythm";
                ClickToggle(studio.NamesFollowSearch);
                Assert.Equal(new[] { "March", "Waltz" }, Listed(studio.AvailableList));
                ClickToggle(studio.NamesFollowSearch);
                ClickToggle(studio.SememesFollowSearch);
                Assert.Empty(Listed(studio.SememeTagList));
                Assert.Equal(4, Listed(studio.AvailableList).Length);

                // X on Sememes: a name clicked shows its Sememe; that Sememe clicked lists its
                // names, stays highlighted while a name is typed, and the names are searched
                // inside it.
                ClickName("Waltz");
                Assert.Equal(new[] { "Rhythm" }, Listed(studio.SememeTagList));
                studio.SememeTagList.SelectedItem = "Rhythm";
                Assert.Equal(new[] { "Rhythm" }, Listed(studio.SememeTagList));
                Assert.Equal(new[] { "March", "Waltz" }, Listed(studio.AvailableList));
                studio.AttributeSearchBox.Text = "mar";
                Assert.Equal("Rhythm", studio.SememeTagList.SelectedItem);
                Assert.Equal(new[] { "March" }, Listed(studio.AvailableList));

                // The check mark back, with a text that does not find the Sememe: it is no longer picked.
                ClickToggle(studio.SememesFollowSearch);
                Assert.Empty(Listed(studio.SememeTagList));
                Assert.Null(studio.SememeTagList.SelectedItem);
                Assert.Equal(new[] { "March" }, Listed(studio.AvailableList));
                studio.AttributeSearchBox.Text = "";

                // X on Atoms: empty, then the atoms of the name or the Sememe clicked; the next
                // text typed leaves them.
                ClickToggle(studio.AtomsFollowSearch);
                studio.AttributeSearchBox.Text = "? rhythm 3/4";
                Assert.Empty(Listed(studio.AtomTagList));
                Assert.Equal(new[] { "Waltz" }, Listed(studio.AvailableList));
                ClickName("Waltz");
                var ofWaltz = new[] { "1bar", "3/4", "Rhythm" };
                Assert.Equal(ofWaltz, Listed(studio.AtomTagList).OrderBy(tag => tag, StringComparer.Ordinal));
                studio.AttributeSearchBox.Text = "cad";
                Assert.Equal(ofWaltz, Listed(studio.AtomTagList).OrderBy(tag => tag, StringComparer.Ordinal));
                studio.SememeTagList.SelectedItem = "Cadence";
                Assert.Empty(Listed(studio.AtomTagList));

                // All three on the X: all empty. Another type and back: empty still.
                ClickToggle(studio.NamesFollowSearch);
                ClickToggle(studio.SememesFollowSearch);
                Assert.All(pairs, pair => Assert.Empty(Listed(pair.List)));
                PickType(studio, PaletteCandidateCatalog.RhythmicCellsKey);
                Assert.Equal(SystemRhythmCells.All.Count, Listed(studio.AvailableList).Length);
                PickType(studio, PaletteCandidateCatalog.AttributesKey);
                Assert.All(pairs, pair => Assert.Empty(Listed(pair.List)));
            }
            finally
            {
                try { studio.Close(); } catch (InvalidOperationException) { }
            }
        });

    /// <summary>A tag shown for a highlighted name, clicked, while the letters typed do not
    /// find the tag itself (D538 fifth amendment (d)): the click was lost until 2026-12-19,
    /// the Sememe not being among those the letters find.</summary>
    [Fact]
    public void InTheStudio_ATagShownForANameFoundByTyping_CanBeClicked() =>
        TestApplication.RunOnApplicationThread(() =>
        {
            using var library = SystemAttributeLibrary.UseStandIn(
                Rhythm("Waltz", 3, 4, 1), Rhythm("March", 4, 4, 2), Attr("Final", ZySymbol.Cadence));
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => null,
            };
            studio.CloseAskOverride = _ => true;
            studio.Show();
            try
            {
                Pump();
                void ClickName(string name) => studio.AvailableList.SelectedItem =
                    studio.AvailableList.Items.Cast<object>().Single(row => row.ToString() == name);

                studio.AttributeSearchBox.Text = "wal";
                ClickName("Waltz");
                Assert.Equal(new[] { "Rhythm" }, Listed(studio.SememeTagList));
                studio.SememeTagList.SelectedItem = "Rhythm";
                Assert.Equal(new[] { "March", "Waltz" }, Listed(studio.AvailableList));
                Assert.Equal("Rhythm", studio.SememeTagList.SelectedItem);

                // An atom of one of them clicked after it: both highlighted.
                studio.AtomTagList.SelectedItem = "4/4";
                Assert.Equal(new[] { "March" }, Listed(studio.AvailableList));
                Assert.Equal("Rhythm", studio.SememeTagList.SelectedItem);
                Assert.Equal("4/4", studio.AtomTagList.SelectedItem);
            }
            finally
            {
                try { studio.Close(); } catch (InvalidOperationException) { }
            }
        });

    // ── The top lane (D258 tenth amendment) ─────────────────────────────────

    [Fact]
    public void InTheStudio_TheAvailableDropListStandsInTheTopLane_AboveTheColumnBesideTheLists() =>
        TestApplication.RunOnApplicationThread(() =>
        {
            using var library = SystemAttributeLibrary.UseStandIn(Attr("Final", ZySymbol.Cadence));
            var studio = new PaletteCreationStudioDialog
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000, Top = -4000, ShowActivated = false,
                CompositionProvider = () => null,
            };
            studio.CloseAskOverride = _ => true;
            studio.StartOverAskOverride = _ => true;
            studio.Show();
            try
            {
                Pump();
                static Point At(FrameworkElement element, Window window) => element.TranslatePoint(new Point(0, 0), window);

                // The Available label and its drop list: level with the Name box, and
                // beginning where the column beside the lists (Add's column) begins.
                Assert.Equal(At(studio.AddButton, studio).X, At(studio.CandidateTypeLane, studio).X, 3);
                double laneMiddle = At(studio.CandidateTypeLane, studio).Y + studio.CandidateTypeLane.ActualHeight / 2;
                double nameMiddle = At(studio.NameBox, studio).Y + studio.NameBox.ActualHeight / 2;
                Assert.Equal(nameMiddle, laneMiddle, 3);
                Assert.True(laneMiddle < At(studio.AvailableArea, studio).Y);

                // The palette's own properties end against that column: the standard 8 before it.
                double propertiesEnd = At(studio.ExtensibleToggle, studio).X + studio.ExtensibleToggle.ActualWidth;
                Assert.Equal(At(studio.CandidateTypeLane, studio).X - 8, propertiesEnd, 3);
                Assert.True(At(studio.NameBox, studio).X > At(studio.AvailableList, studio).X);
            }
            finally
            {
                try { studio.Close(); } catch (InvalidOperationException) { }
            }
        });
}

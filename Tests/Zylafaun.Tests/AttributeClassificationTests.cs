using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D538 (2026-11-21): an attribute is classified by its own symbol and that
/// symbol's group, and described by its name; lists sort by the symbols and the name (the
/// search is in <see cref="AttributeSearchIndexTests"/>). D538 first amendment (2026-12-07, his note on the Name help card: "A symbol
/// should not be placed as a name. Generally they should be be distinct, and a message
/// box warning given if the user makes them identical"): the program writes no name;
/// a name that is the Sememe over again is asked about at the submit.
/// </summary>
public class AttributeClassificationTests
{
    private static Atom Bare(ZySymbol symbol) => new() { Symbol = symbol };

    private static Atom Valued(ZySymbol symbol, string type, string value) =>
        new() { Symbol = symbol, ValueType = type, Value = value };

    private static ZyAttribute Attr(string name, ZySymbol primary, params Atom[] atoms) =>
        new() { Name = name, PrimarySymbol = primary, Atoms = atoms.ToList() };

    // ── The symbol in words ─────────────────────────────────────────────────

    [Theory]
    [InlineData(ZySymbol.TextureDensity, "Texture Density")]
    [InlineData(ZySymbol.PhrygianHalfCadence, "Phrygian Half Cadence")]
    [InlineData(ZySymbol.Polyphonic_V, "Polyphonic V")]
    [InlineData(ZySymbol.Homophonic_1, "Homophonic 1")]
    [InlineData(ZySymbol.Bass8veClef, "Bass8ve Clef")]
    [InlineData(ZySymbol.Dorian, "Dorian")]
    public void ASymbolIsWrittenInSeparateWords(ZySymbol symbol, string words)
        => Assert.Equal(words, SymbolWording.SymbolWords(symbol));

    [Fact]
    public void ARunOfCapitals_EndsWhereASmallLetterFollowsItsLastCapital()
        => Assert.Equal("ABC Def", SymbolWording.Words("ABCDef"));

    // ── The name against the Sememe (D538 first amendment) ──────────────────

    [Theory]
    [InlineData("Texture Density", ZySymbol.TextureDensity, true)]
    [InlineData("texturedensity", ZySymbol.TextureDensity, true)]
    [InlineData("  TEXTURE  density ", ZySymbol.TextureDensity, true)]
    [InlineData("Polyphonic V", ZySymbol.Polyphonic_V, true)]
    [InlineData("Texture", ZySymbol.TextureDensity, false)]
    [InlineData("Texture Density 0.5", ZySymbol.TextureDensity, false)]
    [InlineData("Mode", ZySymbol.Undefined, false)]
    public void TheNameIsTheSememe_WhenItIsTheSymbolInAnyLetterCaseAndSpacing(string name, ZySymbol sememe, bool same)
        => Assert.Equal(same, AttributeDefinitionControl.NameIsTheSememe(name, sememe));

    // ── The order of a list (D538 (1)) ──────────────────────────────────────

    [Fact]
    public void TheList_RunsByGroupedSymbols_ThenSymbolsOfNoGroup_ThenNoSymbol()
    {
        var noSymbol = new ZyAttribute { Name = "Voice density", Atoms = { Bare(ZySymbol.TextureDensity) } };
        var tempo = Attr("Quick", ZySymbol.Allegro);
        var clef = Attr("Top staff", ZySymbol.TrebleClef);
        var dorian = Attr("Plain", ZySymbol.Dorian);
        var cadence = Attr("End", ZySymbol.Cadence);
        var mode = Attr("Colour", ZySymbol.Mode);

        var ordered = AttributeClassification.InListOrder(new[] { noSymbol, mode, tempo, cadence, dorian, clef });

        // Clefs, Modes, Tempo Markings in alphabetic order of the group names; then the
        // symbols in no group by their words (Cadence before Mode); the one saved before
        // it had a symbol of its own last, even though its atom's symbol has a group.
        Assert.Equal(new[] { clef, dorian, tempo, cadence, mode, noSymbol }, ordered);
    }

    [Fact]
    public void WithinOneSymbol_TheNamesDecide()
    {
        var b = Attr("b dorian", ZySymbol.Dorian);
        var a = Attr("A dorian", ZySymbol.Dorian);
        Assert.Equal(new[] { a, b }, AttributeClassification.InListOrder(new[] { b, a }));
    }

    [Fact]
    public void TheSymbolGroup_IsTheTopLevelGroupOfTheAttributesOwnSymbol()
    {
        Assert.Equal("Modes", AttributeClassification.SymbolGroupOf(Attr("x", ZySymbol.Dorian))?.DisplayName);
        // Major lies in Tonal Scales, nested in Scales: the top-level group is given.
        Assert.Equal("Scales", AttributeClassification.SymbolGroupOf(Attr("x", ZySymbol.Major))?.DisplayName);
        Assert.Null(AttributeClassification.SymbolGroupOf(Attr("x", ZySymbol.Mode)));
        Assert.Null(AttributeClassification.SymbolGroupOf(new ZyAttribute { Name = "old", Atoms = { Bare(ZySymbol.Dorian) } }));
    }

    // ── The Name box of the attribute create bar ────────────────────────────

    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
    }

    private static void Pump()
    {
        for (int i = 0; i < 3; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    /// <summary>Runs <paramref name="act"/> on a hosted control whose library holds no
    /// name, and returns what it handed over.</summary>
    private static List<ZyAttribute> Run(Action<AttributeDefinitionControl> act)
    {
        var defined = new List<ZyAttribute>();
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                EnsureApplicationResources();
                var c = new AttributeDefinitionControl
                {
                    ErrorSink = m => throw new Xunit.Sdk.XunitException("Unexpected message: " + m),
                    SystemLibraryHolds = _ => false,
                };
                c.AttributeDefined += (_, e) => defined.Add(e.Attribute);
                var window = new Window
                {
                    Content = c,
                    Left = -20000, Top = -20000, Width = 1200, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                };
                window.Show();
                try { Pump(); act(c); }
                finally { window.Close(); }
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        return defined;
    }

    private static void AddAtom(AttributeDefinitionControl c, string symbol)
    {
        c.AtomSymbolBox.Text = symbol;
        Pump();
        Click(c.AddAtomToAttributeButton);
        Pump();
    }

    [Fact]
    public void NothingIsWrittenIntoTheNameBox_WhenTheSememeIsChosenOrAnAtomAdded()
    {
        var defined = Run(c =>
        {
            c.SymbolFilterBox.Text = "Mode";
            Pump();
            Assert.Equal("", c.AttributeNameBox.Text);
            AddAtom(c, "Dorian");
            Assert.Equal("", c.AttributeNameBox.Text);

            c.AttributeNameBox.Text = "Plain mode";
            AddAtom(c, "Phrygian");
            Assert.Equal("Plain mode", c.AttributeNameBox.Text);

            Click(c.AddAttributeToButton);
            Pump();

            // The next attribute starts with no name either.
            c.SymbolFilterBox.Text = "Cadence";
            Pump();
            Assert.Equal("", c.AttributeNameBox.Text);
        });
        Assert.Equal("Plain mode", Assert.Single(defined).Name);
    }

    [Fact]
    public void ANameThatIsTheSememe_IsAskedAbout_AndChangeTheNameKeepsTheEntry()
    {
        var asked = new List<string>();
        var defined = Run(c =>
        {
            c.NameIsSememeAskOverride = text => { asked.Add(text); return false; };
            c.SymbolFilterBox.Text = "TextureDensity";
            Pump();
            c.AttributeNameBox.Text = "texture density";
            Click(c.AddAttributeToButton);
            Pump();
            // Nothing handed over; the entry stands as it was, to be corrected.
            Assert.Equal("texture density", c.AttributeNameBox.Text);
            Assert.Equal("TextureDensity", c.SymbolFilterBox.Text);
        });
        Assert.Contains("is the same as the Sememe", Assert.Single(asked));
        Assert.Empty(defined);
    }

    [Fact]
    public void UseItAnyway_AddsTheAttributeUnderThatName()
    {
        var defined = Run(c =>
        {
            c.NameIsSememeAskOverride = _ => true;
            c.SymbolFilterBox.Text = "Mode";
            Pump();
            c.AttributeNameBox.Text = "Mode";
            Click(c.AddAttributeToButton);
            Pump();
        });
        Assert.Equal("Mode", Assert.Single(defined).Name);
    }

    [Fact]
    public void ANameThatDiffersFromTheSememe_IsNotAskedAbout()
    {
        var defined = Run(c =>
        {
            c.NameIsSememeAskOverride = _ => throw new Xunit.Sdk.XunitException("Asked, though the name differs.");
            c.SymbolFilterBox.Text = "Mode";
            Pump();
            c.AttributeNameBox.Text = "Mode Dorian";
            Click(c.AddAttributeToButton);
            Pump();
        });
        Assert.Equal("Mode Dorian", Assert.Single(defined).Name);
    }

    [Fact]
    public void AnAttributeThatArrivedWithItsSememeAsItsName_IsNotAskedAbout_UntilTheUserMakesThemIdenticalAgain()
    {
        var asked = new List<string>();
        var defined = Run(c =>
        {
            c.NameIsSememeAskOverride = text => { asked.Add(text); return true; };
            c.LoadAttribute(new ZyAttribute
            {
                Name = "Cadence",
                PrimarySymbol = ZySymbol.Cadence,
                // None: an attribute with no shape given opens as a Curve, whose atoms
                // must carry a range, and this test adds a bare atom.
                TimeShape = BasicCurveShape.None,
                Atoms = { Bare(ZySymbol.Plagal) },
            });
            Pump();
            Assert.Equal("Cadence", c.AttributeNameBox.Text);
            AddAtom(c, "Dorian");
            Assert.Equal("Cadence", c.AttributeNameBox.Text);

            // Name and Sememe as they arrived: the user did not make them identical.
            Click(c.AddAttributeToButton);
            Pump();
            Assert.Empty(asked);

            // A new attribute given its Sememe as its name: asked.
            c.SymbolFilterBox.Text = "Tempo";
            Pump();
            c.AttributeNameBox.Text = "Tempo";
            Click(c.AddAttributeToButton);
            Pump();
            Assert.Single(asked);
        });
        Assert.Equal(new[] { "Cadence", "Tempo" }, defined.Select(a => a.Name).ToArray());
    }
}

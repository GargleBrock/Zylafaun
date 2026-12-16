using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D533 and its first amendment (his words 2026-11-19): "An attribute can simply be its
/// name and its symbol. The symbol may be its entire semantic content." — and of the
/// atoms: "It may be a modifier, a parameter or contextualization of the primary semantic
/// which is the attribute symbol." The symbol chosen under Attribute Primary Semantic is
/// the attribute's own (<see cref="ZyAttribute.PrimarySymbol"/>), required; the atoms, none
/// or many, are entered with the Atom section's own Symbol box and go with it.
/// </summary>
public class AttributeSymbolAloneTests
{
    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
    }

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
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

    private static Window Host(FrameworkElement content) => new()
    {
        Content = content,
        Left = -20000, Top = -20000, Width = 1200, Height = 500,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    /// <summary>Runs <paramref name="act"/> on a hosted control and returns what it handed
    /// over and every error it showed.</summary>
    private static (List<ZyAttribute> Defined, List<string> Errors) Run(Action<AttributeDefinitionControl> act)
    {
        var defined = new List<ZyAttribute>();
        var errors = new List<string>();
        RunOnStaThread(() =>
        {
            var c = new AttributeDefinitionControl { ErrorSink = errors.Add };
            c.AttributeDefined += (_, e) => defined.Add(e.Attribute);
            var window = Host(c);
            window.Show();
            try
            {
                Pump();
                act(c);
            }
            finally { window.Close(); }
        });
        return (defined, errors);
    }

    /// <summary>An atom entered through the Atom section's own Symbol box and Add Atom.</summary>
    private static void AddAtom(AttributeDefinitionControl c, string symbol)
    {
        c.AtomSymbolBox.Text = symbol;
        Pump();
        Click(c.AddAtomToAttributeButton);
        Pump();
    }

    [Fact]
    public void ANameAndASymbol_WithNoAtoms_IsAnAttributeWhoseSymbolIsItsWholeContent()
    {
        var (defined, errors) = Run(c =>
        {
            c.AttributeNameBox.Text = "Chant idiom";
            c.SymbolFilterBox.Text = "DiatonicModal";
            Pump();
            Click(c.AddAttributeToButton);
            Pump();
            // The entry empties for the next attribute.
            Assert.Equal("", c.SymbolFilterBox.Text);
            Assert.Equal("", c.AttributeNameBox.Text);
        });
        Assert.Empty(errors);
        var attribute = Assert.Single(defined);
        Assert.Equal("Chant idiom", attribute.Name);
        Assert.Equal(ZySymbol.DiatonicModal, attribute.PrimarySymbol);
        Assert.Empty(attribute.Atoms);
    }

    [Fact]
    public void TheAtomsGoWithTheAttributesSymbol_AndAnAtomEnteredButNotAddedIsLeftOut()
    {
        var (defined, errors) = Run(c =>
        {
            c.AttributeNameBox.Text = "Modal colour";
            c.SymbolFilterBox.Text = "Mode";
            Pump();
            AddAtom(c, "Dorian");
            AddAtom(c, "Phrygian");
            // The attribute's own symbol stands while atoms are added.
            Assert.Equal("Mode", c.SymbolFilterBox.Text);
            Assert.Equal("", c.AtomSymbolBox.Text);
            c.AtomSymbolBox.Text = "Lydian";
            Pump();
            Click(c.OkButton);
            Pump();
        });
        Assert.Empty(errors);
        var attribute = Assert.Single(defined);
        Assert.Equal(ZySymbol.Mode, attribute.PrimarySymbol);
        Assert.Equal(new[] { ZySymbol.Dorian, ZySymbol.Phrygian }, attribute.Atoms.Select(a => a.Symbol));
    }

    [Fact]
    public void AnAtomCarriesItsValue_TheAttributesSymbolNone()
    {
        var (defined, errors) = Run(c =>
        {
            c.AttributeNameBox.Text = "Speed";
            c.SymbolFilterBox.Text = "Tempo";
            Pump();
            c.AtomSymbolBox.Text = "Tempo";
            Pump();
            c.HasValueCheck.IsChecked = true;
            c.ValueTypeCombo.SelectedItem = c.ValueTypeCombo.Items
                .OfType<ComboBoxItem>().First(i => Equals(i.Content, "int64"));
            Pump();
            c.ValueBox.Text = "96";
            Pump();
            Click(c.AddAtomToAttributeButton);
            Pump();
            Click(c.AddAttributeToButton);
            Pump();
        });
        Assert.Empty(errors);
        var attribute = Assert.Single(defined);
        Assert.Equal(ZySymbol.Tempo, attribute.PrimarySymbol);
        var atom = Assert.Single(attribute.Atoms);
        Assert.Equal(ZySymbol.Tempo, atom.Symbol);
        Assert.Equal("int64", atom.ValueType);
        Assert.Equal("96", atom.Value);
    }

    [Fact]
    public void WithoutTheAttributesSymbol_TheSubmitAsksForIt_EvenWithAtoms()
    {
        var (defined, errors) = Run(c =>
        {
            c.AttributeNameBox.Text = "Nothing yet";
            AddAtom(c, "Dorian");
            Click(c.AddAttributeToButton);
            Pump();
            Assert.Equal("Nothing yet", c.AttributeNameBox.Text);
            Assert.Single(c.PendingList.Items);
        });
        Assert.Empty(defined);
        Assert.Contains(errors, e => e.Contains("Sememe", StringComparison.Ordinal));
    }

    [Fact]
    public void AnAttributeOpenedAgain_ShowsItsOwnSymbol()
    {
        var (defined, errors) = Run(c =>
        {
            c.LoadAttribute(new ZyAttribute
            {
                Name = "Reopened",
                PrimarySymbol = ZySymbol.Cadence,
                Atoms = { new Atom { Symbol = ZySymbol.Plagal } },
            });
            Pump();
            Assert.Equal("Cadence", c.SymbolFilterBox.Text);
            Click(c.AddAttributeToButton);
            Pump();
        });
        Assert.Empty(errors);
        var attribute = Assert.Single(defined);
        Assert.Equal(ZySymbol.Cadence, attribute.PrimarySymbol);
        Assert.Equal(ZySymbol.Plagal, Assert.Single(attribute.Atoms).Symbol);
    }

    [Fact]
    public void TheAttributesSymbol_IsKeptByCopyAndBySaving_AndIsPartOfItsIdentity()
    {
        var attribute = new ZyAttribute
        {
            Name = "Saved",
            PrimarySymbol = ZySymbol.Cadence,
            Atoms = { new Atom { Symbol = ZySymbol.Plagal } },
        };
        Assert.Equal(ZySymbol.Cadence, attribute.Clone().PrimarySymbol);
        var target = new ZyAttribute();
        target.CopyFrom(attribute);
        Assert.Equal(ZySymbol.Cadence, target.PrimarySymbol);

        // The composition file's record, by name.
        var dto = CompositionMapper.ToDto(attribute);
        Assert.Equal("Cadence", dto.PrimarySymbol);
        Assert.Equal(ZySymbol.Cadence, CompositionMapper.FromDto(dto).PrimarySymbol);

        // The whole-attribute stores (sketch, palettes, library), by name.
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        options.Converters.Add(new ZyAttributeJsonConverter());
        string json = JsonSerializer.Serialize(attribute, options);
        Assert.Contains("\"primarySymbol\":\"Cadence\"", json);
        Assert.Equal(ZySymbol.Cadence, JsonSerializer.Deserialize<ZyAttribute>(json, options)!.PrimarySymbol);

        // An attribute saved before the symbol existed reads back with none.
        var old = JsonSerializer.Deserialize<ZyAttribute>("{\"name\":\"Old\",\"atoms\":[]}", options)!;
        Assert.Equal(ZySymbol.Undefined, old.PrimarySymbol);
        Assert.Equal(ZySymbol.Undefined, CompositionMapper.FromDto(new Zylafaun.Services.Serialization.Dtos.ZyAttributeDto { Name = "Old" }).PrimarySymbol);

        // Part of identity and of recognition: another symbol is another attribute.
        var other = attribute.Clone();
        other.PrimarySymbol = ZySymbol.Phrase;
        Assert.NotEqual(attribute.ComputeContentHash(), other.ComputeContentHash());
        Assert.NotEqual(attribute.ComputeRecognitionHash(), other.ComputeRecognitionHash());
    }
}

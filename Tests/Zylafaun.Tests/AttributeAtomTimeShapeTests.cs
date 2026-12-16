using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D456 first amendment (his words 2026-11-29): "An attribute either has no time shapes at
/// all, or a global time shape or one or more of its atoms have time shapes. The 3 are
/// mutually exclusive. Options for applying time shapes are None, Attribute, Atoms." And
/// the second: the atoms in the list can be changed — their time shape and value — by a
/// double-click that opens one in the Atom section. The control is hosted in an off-screen
/// window; no question waits for a click (the overrides answer).
/// </summary>
public class AttributeAtomTimeShapeTests
{
    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                if (Application.Current == null)
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
                        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
                }
                body();
            }
            catch (Exception ex) { error = ex; }
        });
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

    private static void WithEditor(Action<AttributeDefinitionControl, Func<string?>> body) =>
        RunOnStaThread(() =>
        {
            string? error = null;
            var c = new AttributeDefinitionControl { ErrorSink = text => error = text };
            var window = new Window
            {
                Content = c,
                Left = -20000, Top = -20000, Width = 1200, Height = 600,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                Pump();
                body(c, () => { var e = error; error = null; return e; });
            }
            finally { window.Close(); }
        });

    private static void Click(Button button) =>
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));

    private static void Pick(ComboBox list, object tag) =>
        list.SelectedItem = list.Items.OfType<ComboBoxItem>().Single(i => Equals(i.Tag, tag));

    private static void PickValueType(AttributeDefinitionControl c, string type) =>
        c.ValueTypeCombo.SelectedItem = c.ValueTypeCombo.Items.OfType<ComboBoxItem>().Single(i => (string)i.Content == type);

    private static void ChooseAtomSymbol(AttributeDefinitionControl c, string symbol) =>
        typeof(AttributeDefinitionControl).GetMethod("ChooseSymbol", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(c, new object[] { symbol, true });

    private static bool AtomEntryDiffers(AttributeDefinitionControl c) =>
        (bool)typeof(AttributeDefinitionControl).GetMethod("AtomEntryDiffers", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(c, null)!;

    private static ZyAttribute? Take(AttributeDefinitionControl c)
    {
        var method = typeof(AttributeDefinitionControl).GetMethod("TryTakeAttribute", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var args = new object?[] { null };
        return (bool)method.Invoke(c, args)! ? (ZyAttribute?)args[0] : null;
    }

    /// <summary>The attribute's own symbol and a name, so it can be taken.</summary>
    private static void NameIt(AttributeDefinitionControl c)
    {
        c.SymbolFilterBox.Text = "Tempo";
        Pump();
        c.AttributeNameBox.Text = "Swell";
        Pump();
    }

    /// <summary>Enters a Tempo atom carrying 60 to 120, with the given time shape, and adds it.</summary>
    private static void AddTempoAtom(AttributeDefinitionControl c, BasicCurveShape shape)
    {
        ChooseAtomSymbol(c, "Tempo");
        Pump();
        Pick(c.AtomShapeCombo, shape);
        c.HasValueCheck.IsChecked = true;
        PickValueType(c, "int64Range");
        c.RangeLowBox.Text = "60";
        c.RangeHighBox.Text = "120";
        Click(c.AddAtomToAttributeButton);
        Pump();
    }

    [Fact]
    public void UnderAtoms_AnAtomCarriesItsOwnShape_AndTheAttributeHasNone()
    {
        WithEditor((c, error) =>
        {
            NameIt(c);
            Pick(c.TimeShapeTargetList, TimeShapeTarget.Atoms);
            AddTempoAtom(c, BasicCurveShape.Curve);
            Assert.Null(error());
            Assert.Equal("Tempo: [60, 120] — Curve", c.PendingList.Items.Cast<Atom>().Single().DisplayText);

            var taken = Take(c)!;
            Assert.Equal(BasicCurveShape.None, taken.TimeShape);
            Assert.Equal(BasicCurveShape.Curve, taken.Atoms.Single().TimeShape);
            Assert.Equal(TimeShapeTarget.Atoms, taken.TimeShapeTarget);
            Assert.False(taken.HasCurve);   // no lane for the attribute itself in the sketch
        });
    }

    [Fact]
    public void UnderAtoms_AnAttributeWithNoShapedAtom_IsRefused()
    {
        WithEditor((c, error) =>
        {
            NameIt(c);
            Pick(c.TimeShapeTargetList, TimeShapeTarget.Atoms);
            AddTempoAtom(c, BasicCurveShape.None);
            Assert.Null(Take(c));
            Assert.Contains("no atom in the list has a time shape", error());
        });
    }

    [Fact]
    public void AnAtomCurve_CarriesARange()
    {
        WithEditor((c, error) =>
        {
            NameIt(c);
            Pick(c.TimeShapeTargetList, TimeShapeTarget.Atoms);
            ChooseAtomSymbol(c, "Tempo");
            Pump();
            Pick(c.AtomShapeCombo, BasicCurveShape.Curve);
            // Curve ticks Carries a value and narrows the types to the ranges (D456).
            Assert.True(c.HasValueCheck.IsChecked);
            c.HasValueCheck.IsChecked = false;
            Click(c.AddAtomToAttributeButton);
            Pump();
            Assert.Contains("carries a range", error());
            Assert.Empty(c.PendingList.Items);
        });
    }

    [Fact]
    public void LeavingAtoms_AsksBeforeTheAtomsShapesGo_AndKeepItKeepsThem()
    {
        WithEditor((c, error) =>
        {
            NameIt(c);
            Pick(c.TimeShapeTargetList, TimeShapeTarget.Atoms);
            AddTempoAtom(c, BasicCurveShape.Constant);

            string? asked = null;
            c.ConfirmAskOverride = text => { asked = text; return false; };
            Pick(c.TimeShapeTargetList, TimeShapeTarget.Attribute);
            Pump();
            Assert.Contains("would be removed", asked);
            Assert.Equal(TimeShapeTarget.Atoms, (c.TimeShapeTargetList.SelectedItem as ComboBoxItem)?.Tag);
            Assert.Equal(BasicCurveShape.Constant, c.PendingList.Items.Cast<Atom>().Single().TimeShape);

            c.ConfirmAskOverride = _ => true;
            Pick(c.TimeShapeTargetList, TimeShapeTarget.Attribute);
            Pump();
            Assert.Equal(BasicCurveShape.None, c.PendingList.Items.Cast<Atom>().Single().TimeShape);
            // The attribute's Constant ticked its own Carries a value (D456 fifth and
            // seventh amendments); untick it: this attribute carries none.
            Assert.True(c.AttributeHasValueCheck.IsChecked);
            c.AttributeHasValueCheck.IsChecked = false;
            var taken = Take(c)!;
            Assert.Equal(TimeShapeTarget.Attribute, taken.TimeShapeTarget);
            Assert.Equal(BasicCurveShape.Constant, taken.TimeShape);
        });
    }

    /// <summary>D456 second amendment: an atom of the list is changed in place — its value and time shape.</summary>
    [Fact]
    public void ADoubleClickedAtom_OpensInTheAtomSection_AndApplyPutsTheChangeInItsPlace()
    {
        WithEditor((c, error) =>
        {
            NameIt(c);
            Pick(c.TimeShapeTargetList, TimeShapeTarget.Atoms);
            AddTempoAtom(c, BasicCurveShape.Constant);
            var first = c.PendingList.Items.Cast<Atom>().Single();

            Assert.Equal("Atom", c.AtomSectionTitle.Text);
            Assert.True(c.OpenAtomForEditing(first));
            Pump();
            Assert.Equal("Tempo", c.AtomSymbolBox.Text);
            Assert.False(c.AtomSymbolBox.IsEnabled);   // the symbol stays

            // D456 third amendment (his words 2026-11-30): the heading reads "Edit
            // Atom:" and the atom's name, the name highlighted; the two buttons read
            // "Apply Edits" and "Discard Edits".
            var heading = c.AtomSectionTitle.Inlines.OfType<System.Windows.Documents.Run>().ToList();
            Assert.Equal(new[] { "Edit Atom: ", "Tempo" }, heading.Select(run => run.Text));
            var highlight = Assert.IsAssignableFrom<System.Windows.Media.SolidColorBrush>(heading[1].Foreground);
            Assert.Equal(System.Windows.Media.Color.FromRgb(0x02, 0xD1, 0xD4), highlight.Color);
            Assert.NotEqual(highlight.Color, (heading[0].Foreground as System.Windows.Media.SolidColorBrush)?.Color);
            Assert.Equal("Apply Edits", c.AddAtomToAttributeButton.Content);
            Assert.Equal("Discard Edits", c.DiscardEditsButton.Content);
            Assert.Equal(Visibility.Visible, c.DiscardEditsButton.Visibility);
            Assert.Equal("60", c.RangeLowBox.Text);
            Assert.Equal("120", c.RangeHighBox.Text);
            Assert.Equal(BasicCurveShape.Constant, (c.AtomShapeCombo.SelectedItem as ComboBoxItem)?.Tag);
            // Opened and not changed: the section holds the atom as it is.
            Assert.False(AtomEntryDiffers(c));

            // The value and the time shape changed, then applied.
            c.RangeHighBox.Text = "144";
            Pick(c.AtomShapeCombo, BasicCurveShape.Curve);
            Assert.True(AtomEntryDiffers(c));
            Click(c.AddAtomToAttributeButton);
            Pump();
            Assert.Null(error());
            var changed = c.PendingList.Items.Cast<Atom>().Single();
            Assert.Equal("[60, 144]", changed.Value);
            Assert.Equal(BasicCurveShape.Curve, changed.TimeShape);
            Assert.Null(c.EditedAtom);
            Assert.Equal("Add Atom to Attribute", c.AddAtomToAttributeButton.Content);
            Assert.Equal(Visibility.Collapsed, c.DiscardEditsButton.Visibility);
            Assert.Equal("Atom", c.AtomSectionTitle.Text);
            Assert.True(c.AtomSymbolBox.IsEnabled);

            // Opened again and the edits discarded: the atom is as it was.
            Assert.True(c.OpenAtomForEditing(changed));
            c.RangeHighBox.Text = "200";
            Click(c.DiscardEditsButton);
            Pump();
            Assert.Same(changed, c.PendingList.Items.Cast<Atom>().Single());
            Assert.Equal("[60, 144]", changed.Value);
            Assert.Null(c.EditedAtom);
            Assert.Equal("Atom", c.AtomSectionTitle.Text);
        });
    }

    [Fact]
    public void AnAttributeWithShapedAtoms_OpensUnderAtoms()
    {
        WithEditor((c, error) =>
        {
            c.LoadAttribute(new ZyAttribute
            {
                Name = "Swell",
                PrimarySymbol = ZySymbol.Tempo,
                TimeShape = BasicCurveShape.None,
                Atoms = { new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64Range", Value = "[60, 120]", TimeShape = BasicCurveShape.Curve } },
            });
            Pump();
            Assert.Equal(TimeShapeTarget.Atoms, (c.TimeShapeTargetList.SelectedItem as ComboBoxItem)?.Tag);
            Assert.False(c.ShapeCombo.IsEnabled);
            Assert.False(c.HoldsEntryWork);

            // Its atom, opened to be changed, shows its Curve in the lit atom Time shape list.
            Assert.True(c.OpenAtomForEditing(c.PendingList.Items.Cast<Atom>().Single()));
            Pump();
            Assert.True(c.AtomShapeCombo.IsEnabled);
            Assert.Equal(BasicCurveShape.Curve, (c.AtomShapeCombo.SelectedItem as ComboBoxItem)?.Tag);
            Assert.Equal("60", c.RangeLowBox.Text);
        });
    }

    [Fact]
    public void AnAtomsShape_IsSavedInTheCompositionFile_AndCountsInTheAttributesContent()
    {
        var curve = new TimeCurve { Points = { new TimeCurvePoint { X = 0, Y = 0.2 }, new TimeCurvePoint { X = 1, Y = 0.8 } } };
        var attribute = new ZyAttribute
        {
            Name = "Swell",
            PrimarySymbol = ZySymbol.Tempo,
            TimeShape = BasicCurveShape.None,
            Atoms =
            {
                new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64Range", Value = "[60, 120]", TimeShape = BasicCurveShape.Curve, TimeCurve = curve },
                new Atom { Symbol = ZySymbol.Mode },
            },
        };

        var back = CompositionMapper.FromDto(CompositionMapper.ToDto(attribute));
        Assert.Equal(BasicCurveShape.Curve, back.Atoms[0].TimeShape);
        Assert.Equal(curve.Points.Select(p => (p.X, p.Y)), back.Atoms[0].TimeCurve!.Points.Select(p => (p.X, p.Y)));
        Assert.Equal(BasicCurveShape.None, back.Atoms[1].TimeShape);
        Assert.Equal(attribute.ComputeContentHash(), back.ComputeContentHash());

        // The sketch's own form (the attribute whole, by System.Text.Json) keeps it too.
        var json = System.Text.Json.JsonSerializer.Serialize(attribute);
        Assert.Contains("\"TimeShape\":\"Curve\"", json);
        var fromJson = System.Text.Json.JsonSerializer.Deserialize<ZyAttribute>(json)!;
        Assert.Equal(BasicCurveShape.Curve, fromJson.Atoms[0].TimeShape);

        var plain = attribute.Clone();
        plain.Atoms[0].TimeShape = BasicCurveShape.None;
        plain.Atoms[0].TimeCurve = null;
        Assert.NotEqual(attribute.ComputeContentHash(), plain.ComputeContentHash());
        Assert.Equal(TimeShapeTarget.None, plain.TimeShapeTarget);
    }
}

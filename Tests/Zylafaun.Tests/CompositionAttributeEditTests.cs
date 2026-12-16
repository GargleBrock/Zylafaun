using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D545 (his words 2026-11-24): "Once a global attribute is added to a composition, it
/// appears in a list box in the upper right of the composition initialization dialog.
/// Clicking on an entry there should open it in the control drop bar where it was created
/// so it can be edited."
/// </summary>
public class CompositionAttributeEditTests
{
    private static ZyAttribute Sample(string name, string value = "90") => new()
    {
        Name = name,
        PrimarySymbol = ZySymbol.Tempo,
        TimeShape = BasicCurveShape.Constant,
        Atoms = { new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64", Value = value } },
    };

    [Fact]
    public void A_click_opens_the_attribute_to_change_and_Apply_writes_it_in_place()
    {
        RunOnStaThread(() =>
        {
            var dialog = new CompositionDialog
            {
                Left = -20000, Top = -20000,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            var definer = dialog.AttributeDefiner;
            var errors = new List<string>();
            definer.SystemLibraryHolds = _ => false;
            definer.SystemLibraryAdd = _ => true;
            definer.ErrorSink = errors.Add;
            var messages = new List<string>();
            dialog.MessageSink = messages.Add;
            int answer = -1;
            var asked = new List<string>();
            dialog.LeaveEntryAskOverride = text => { asked.Add(text); return answer; };
            dialog.Show();
            try
            {
                Pump();
                var attributes = (IList<ZyAttribute>)dialog.GetAttributes();

                // Two attributes added through the create bar.
                definer.LoadAttribute(Sample("Pulse"));
                Assert.True(definer.Submit());
                definer.LoadAttribute(Sample("Other", "60"));
                Assert.True(definer.Submit());
                Assert.Equal(2, attributes.Count);
                var pulse = attributes.Single(a => a.Name == "Pulse");
                var other = attributes.Single(a => a.Name == "Other");

                // Opened: the Edit title, the Apply caption, no Global / Local, selected in the list.
                Assert.True(dialog.OpenCompositionAttributeForEditing(pulse));
                Assert.Same(pulse, dialog.EditingAttribute);
                Assert.True(dialog.AttributesBar.IsOpen);
                Assert.Equal("Composition Attributes Edit", dialog.AttributesBar.Title);
                Assert.Equal("Apply the changes", definer.AddAttributeToButton.Content);
                Assert.Equal(Visibility.Collapsed, definer.ScopeLane.Visibility);
                Assert.Same(pulse, dialog.CompositionAttributesList.SelectedItem);
                Assert.Equal("Pulse", definer.AttributeNameBox.Text);
                Assert.False(definer.HoldsUnsavedWork(pulse));

                // A new name another attribute holds is refused; nothing changes.
                definer.AttributeNameBox.Text = "Other";
                Assert.True(definer.HoldsUnsavedWork(pulse));
                Assert.False(definer.Submit());
                Assert.Contains("already has an attribute named \"Other\"", Assert.Single(messages));
                Assert.Equal("Pulse", pulse.Name);
                Assert.Same(pulse, dialog.EditingAttribute);

                // Apply: the same object takes the changes, in its place; the bar goes back to Create.
                definer.AttributeNameBox.Text = "Pulse Renamed";
                Assert.True(definer.Submit());
                Assert.Equal("Pulse Renamed", pulse.Name);
                Assert.Same(pulse, attributes.Single(a => a.Name == "Pulse Renamed"));
                Assert.Equal(2, attributes.Count);
                Assert.Null(dialog.EditingAttribute);
                Assert.Equal("Composition Attributes Create", dialog.AttributesBar.Title);
                Assert.Equal("Add attribute to Composition", definer.AddAttributeToButton.Content);
                Assert.Equal(Visibility.Visible, definer.ScopeLane.Visibility);
                Assert.Null(dialog.CompositionAttributesList.SelectedItem);
                Assert.Equal("", definer.AttributeNameBox.Text);

                // Changes not applied, another attribute clicked: asked first. Cancel stays.
                Assert.True(dialog.OpenCompositionAttributeForEditing(pulse));
                definer.AttributeNameBox.Text = "Pulse Again";
                answer = -1;
                Assert.False(dialog.OpenCompositionAttributeForEditing(other));
                Assert.Contains("have not been applied", Assert.Single(asked));
                Assert.Same(pulse, dialog.EditingAttribute);
                Assert.Same(pulse, dialog.CompositionAttributesList.SelectedItem);
                Assert.Equal("Pulse Again", definer.AttributeNameBox.Text);

                // Discard: the other opens, the first is as it was.
                answer = 1;
                Assert.True(dialog.OpenCompositionAttributeForEditing(other));
                Assert.Same(other, dialog.EditingAttribute);
                Assert.Equal("Pulse Renamed", pulse.Name);
                Assert.Equal("Other", definer.AttributeNameBox.Text);

                // An unchanged attribute is left with nothing asked.
                asked.Clear();
                Assert.True(dialog.OpenCompositionAttributeForEditing(pulse));
                Assert.Empty(asked);
                Assert.Same(pulse, dialog.EditingAttribute);

                // Cancel in the bar: the attribute stays as it was, the change ends.
                // Cancel asks first when a change would be lost (D444 third amendment,
                // 2026-11-28); the answer here is Discard.
                definer.AttributeNameBox.Text = "Never";
                definer.LeaveEntryAskOverride = _ => 1;
                definer.CancelButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                definer.LeaveEntryAskOverride = null;
                Assert.Null(dialog.EditingAttribute);
                Assert.Equal("Pulse Renamed", pulse.Name);
                Assert.False(dialog.AttributesBar.IsOpen);

                // A new attribute being entered, an attribute clicked: "Add it" adds it first.
                definer.LoadAttribute(Sample("Third", "70"));
                answer = 0;
                Assert.True(dialog.OpenCompositionAttributeForEditing(other));
                Assert.Contains("has not been added", asked.Last());
                Assert.Equal(3, attributes.Count);
                Assert.Same(other, dialog.EditingAttribute);

                // Applied with OK: written in and the bar rolls shut.
                definer.AttributeNameBox.Text = "Other Changed";
                definer.OkButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal("Other Changed", other.Name);
                Assert.Null(dialog.EditingAttribute);
                Assert.False(dialog.AttributesBar.IsOpen);
                Assert.Empty(errors);

                // A composition already initialized: the list is only to be read.
                typeof(CompositionDialog).GetMethod("FreezeInitializedValues", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(dialog, null);
                Assert.False(dialog.OpenCompositionAttributeForEditing(pulse));
                Assert.Null(dialog.EditingAttribute);
                Assert.Null(dialog.CompositionAttributesList.SelectedItem);
            }
            finally { dialog.Close(); }
        });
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

    private static void Pump(int rounds = 8)
    {
        for (int i = 0; i < rounds; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static void EnsureApplicationResources()
    {
        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox", "MenuStyles" })
        {
            var source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute);
            if (app.Resources.MergedDictionaries.Any(d => d.Source == source)) continue;
            try { app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = source }); } catch { }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-265, under his rule of 2026-11-11 (D212 fifth amendment: "Nothing should ever be
/// deleted without asking"): the idiom editor's Clear asks first whenever something would
/// be lost, and kept, nothing goes. With nothing entered it asks nothing.
/// </summary>
public class IdiomClearAsksFirstTests
{
    private static Idiom Diatonic() => new(
        System.Collections.Immutable.ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
        IdiomOrigin.UserSpecified("C"), Syntax.DiatonicModalTempered);

    private static void PressClear(IdiomSpecControl editor) =>
        editor.ClearAttributesButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    [Fact]
    public void A_new_idiom_with_nothing_entered_clears_without_a_question()
    {
        RunOnStaThread(() =>
        {
            var editor = new IdiomSpecControl();
            var window = Host(editor);
            window.Show();
            try
            {
                Pump();
                editor.Open();
                Pump();
                var asked = new List<string>();
                editor.ClearAskOverride = q => { asked.Add(q); return true; };

                Assert.False(editor.ClearWouldLoseWork);
                PressClear(editor);
                Assert.Empty(asked);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void A_new_idiom_with_work_asks_and_kept_loses_nothing()
    {
        RunOnStaThread(() =>
        {
            var editor = new IdiomSpecControl();
            var window = Host(editor);
            window.Show();
            try
            {
                Pump();
                editor.Open();
                Pump();
                editor.DefinitionNameTextBox.Text = "Mass";
                editor.IdiomComboBox.SelectedIndex = 0;
                Assert.True(editor.TryAddAttribute(new ZyAttribute { Name = "Cadence plan" }));
                Pump();

                var asked = new List<string>();
                editor.ClearAskOverride = q => { asked.Add(q); return false; };
                PressClear(editor);
                Assert.Single(asked);
                Assert.Contains("the 1 attribute in the list", asked[0]);
                Assert.Equal("Mass", editor.DefinitionNameTextBox.Text);
                Assert.Equal(0, editor.IdiomComboBox.SelectedIndex);
                Assert.Equal(1, editor.AttributesCount);

                editor.ClearAskOverride = q => { asked.Add(q); return true; };
                PressClear(editor);
                Assert.Equal(2, asked.Count);
                Assert.Equal(string.Empty, editor.DefinitionNameTextBox.Text);
                Assert.Equal(-1, editor.IdiomComboBox.SelectedIndex);
                Assert.Equal(0, editor.AttributesCount);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void An_idiom_opened_for_changing_asks_and_names_the_attributes_that_leave_the_composition()
    {
        RunOnStaThread(() =>
        {
            var editor = new IdiomSpecControl();
            var window = Host(editor);
            window.Show();
            try
            {
                Pump();
                var store = new AttributeIndex();
                Assert.True(store.TryAdd(new ZyAttribute { Name = "Cadence plan" }));
                Assert.True(store.TryAdd(new ZyAttribute { Name = "Texture" }));
                editor.Open(initial: Diatonic(), existingName: "Palestrina", editSlot: 0,
                    attributes: store, existingDefinitionName: "Mass");
                Pump();

                var asked = new List<string>();
                editor.ClearAskOverride = q => { asked.Add(q); return false; };
                PressClear(editor);
                Assert.Single(asked);
                Assert.Contains("removes the 2 attributes of the idiom \"Mass\" from the composition now", asked[0]);
                Assert.Equal(2, store.Count);
                Assert.Equal("Mass", editor.DefinitionNameTextBox.Text);

                editor.ClearAskOverride = q => { asked.Add(q); return true; };
                PressClear(editor);
                Assert.Empty(store);
                Assert.Equal(string.Empty, editor.DefinitionNameTextBox.Text);
            }
            finally { window.Close(); }
        });
    }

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
}

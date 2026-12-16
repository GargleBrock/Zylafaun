using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D444 first amendment: the symbol list is tied to one box at a time — the Symbol box,
/// or the Value box while the value type is Symbol — by typing in it (or a click in it);
/// while tied the box and the list are framed in bright blue and the list shows the
/// matching symbols. A click in the list chooses; the first button pressed after the
/// choice ends the tie. D444 fifth amendment (his order 2026-12-03): untied, the list is
/// not empty, as it was until then: it shows the whole of what the Search by setting
/// offers, every symbol in alphabetic order on Alphabetic. The control is hosted in an
/// off-screen window; a press is raised as the routed preview event a real press tunnels as.
/// </summary>
public class AttributeSymbolListTieTests
{
    private static readonly string[] EverySymbol = AttributeDefinitionControl.AllSymbolNames;

    private static string[] Listed(AttributeDefinitionControl control) =>
        control.SymbolList.Items.Cast<string>().ToArray();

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

    /// <summary>A left press on <paramref name="target"/>, tunnelling from the root as a real one does.</summary>
    private static void Press(UIElement target)
    {
        var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = UIElement.PreviewMouseDownEvent,
        };
        target.RaiseEvent(args);
    }

    private static Color BorderColor(Border b) => ((SolidColorBrush)b.BorderBrush).Color;

    [Fact]
    public void List_IsTiedToOneBoxAtATime_AndUntiedAtTheFirstButtonAfterAChoice()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl();
            var window = new Window
            {
                Content = control,
                Left = -20000, Top = -20000, Width = 900, Height = 400,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                Pump();
                var blue = Color.FromRgb(0x1E, 0x90, 0xFF);

                // At rest: untied, nothing framed, the list holding every symbol in
                // alphabetic order (D444 fifth amendment).
                Assert.Equal(EverySymbol, Listed(control));
                Assert.Equal(Visibility.Collapsed, control.SymbolBoxHighlight.Visibility);
                Assert.NotEqual(blue, BorderColor(control.SymbolListBorder));

                // Typing in the Symbol box ties the list to it.
                control.SymbolFilterBox.Text = "Ton";
                Pump();
                Assert.Equal(Visibility.Visible, control.SymbolBoxHighlight.Visibility);
                Assert.Equal(Visibility.Collapsed, control.ValueBoxHighlight.Visibility);
                Assert.Equal(blue, BorderColor(control.SymbolListBorder));
                var shown = control.SymbolList.Items.Cast<string>().ToList();
                Assert.NotEmpty(shown);
                Assert.All(shown, n => Assert.Contains("ton", n, StringComparison.OrdinalIgnoreCase));

                // A click in the list chooses the ATTRIBUTE's own symbol; the tie stays.
                // The atom entry does not wake: the attribute's symbol is not an atom's
                // (D533 first amendment).
                control.SymbolList.SelectedItem = shown.First();
                Pump();
                Assert.Equal(shown.First(), control.SymbolFilterBox.Text);
                Assert.False(control.AddAtomToAttributeButton.IsEnabled);
                Assert.Equal(Visibility.Visible, control.SymbolBoxHighlight.Visibility);

                // A press inside the list does not end it; the first button press does.
                Press(control.SymbolList);
                Pump();
                Assert.Equal(Visibility.Visible, control.SymbolBoxHighlight.Visibility);
                Press(control.GlobalAttributeCheck);
                Pump();
                Assert.Equal(Visibility.Collapsed, control.SymbolBoxHighlight.Visibility);
                Assert.NotEqual(blue, BorderColor(control.SymbolListBorder));
                Assert.Equal(EverySymbol, Listed(control));

                // Typing in the Atom section's Symbol box ties the list there; a whole
                // name typed chooses the atom's symbol and wakes the atom entry, and the
                // attribute's own symbol stands.
                control.AtomSymbolBox.Text = "Tempo";
                Pump();
                Assert.Equal(Visibility.Visible, control.AtomSymbolBoxHighlight.Visibility);
                Assert.Equal(Visibility.Collapsed, control.SymbolBoxHighlight.Visibility);
                Assert.True(control.AddAtomToAttributeButton.IsEnabled);
                Assert.Equal(shown.First(), control.SymbolFilterBox.Text);
                Press(control.HasValueCheck);
                Pump();
                Assert.Equal(Visibility.Collapsed, control.AtomSymbolBoxHighlight.Visibility);
                Assert.Equal(EverySymbol, Listed(control));

                // With the value type Symbol, typing in the Value box ties the list there.
                control.HasValueCheck.IsChecked = true;
                control.ValueTypeCombo.SelectedItem = control.ValueTypeCombo.Items
                    .OfType<ComboBoxItem>().First(i => Equals(i.Content, "Symbol"));
                Pump();
                control.ValueBox.Text = "Mod";
                Pump();
                Assert.Equal(Visibility.Visible, control.ValueBoxHighlight.Visibility);
                Assert.Equal(Visibility.Collapsed, control.SymbolBoxHighlight.Visibility);
                var forValue = control.SymbolList.Items.Cast<string>().ToList();
                Assert.NotEmpty(forValue);
                control.SymbolList.SelectedItem = forValue.First();
                Pump();
                Assert.Equal(forValue.First(), control.ValueBox.Text);

                // The first button after that choice ends the Value box's tie.
                Press(control.GlobalAttributeCheck);
                Pump();
                Assert.Equal(Visibility.Collapsed, control.ValueBoxHighlight.Visibility);
                Assert.Equal(EverySymbol, Listed(control));
            }
            finally { window.Close(); }
        });
    }

    /// <summary>D531 eighth amendment (his order 2026-12-07: "When the user is using the
    /// search, that vertical line should disappear. And the same should happen on the atom
    /// side."): while the list serves the Sememe box, the line between the Attribute
    /// column and Symbol Search is hidden; while it serves the atom's Symbol box or the
    /// Value box, the line between Symbol Search and the Atom column is; untied, both
    /// show.</summary>
    [Fact]
    public void TheLineBesideTheColumnTheListServes_IsHiddenWhileTheTieLasts()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl();
            var window = new Window
            {
                Content = control,
                Left = -20000, Top = -20000, Width = 900, Height = 400,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                Pump();
                Assert.Equal(Visibility.Visible, control.AttributeSearchLine.Visibility);
                Assert.Equal(Visibility.Visible, control.SearchAtomLine.Visibility);

                // The Sememe box: the left line goes.
                control.SymbolFilterBox.Text = "Ton";
                Pump();
                Assert.Equal(Visibility.Hidden, control.AttributeSearchLine.Visibility);
                Assert.Equal(Visibility.Visible, control.SearchAtomLine.Visibility);
                control.SymbolList.SelectedItem = control.SymbolList.Items.Cast<string>().First();
                Pump();
                Assert.Equal(Visibility.Hidden, control.AttributeSearchLine.Visibility);
                Press(control.GlobalAttributeCheck);
                Pump();
                Assert.Equal(Visibility.Visible, control.AttributeSearchLine.Visibility);

                // The atom's Symbol box: the right line goes.
                control.AtomSymbolBox.Text = "Temp";
                Pump();
                Assert.Equal(Visibility.Visible, control.AttributeSearchLine.Visibility);
                Assert.Equal(Visibility.Hidden, control.SearchAtomLine.Visibility);
                control.AtomSymbolBox.Text = "Tempo";
                Pump();
                Press(control.HasValueCheck);
                Pump();
                Assert.Equal(Visibility.Visible, control.SearchAtomLine.Visibility);

                // The Value box, value type Symbol: the right line goes too.
                control.HasValueCheck.IsChecked = true;
                control.ValueTypeCombo.SelectedItem = control.ValueTypeCombo.Items
                    .OfType<ComboBoxItem>().First(i => Equals(i.Content, "Symbol"));
                Pump();
                control.ValueBox.Text = "Mod";
                Pump();
                Assert.Equal(Visibility.Hidden, control.SearchAtomLine.Visibility);
                Assert.Equal(Visibility.Visible, control.AttributeSearchLine.Visibility);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>D444 fifth amendment (his words 2026-12-03: "Whenever the Search by toggle
    /// is set to Alphabetic, it should show all the elements in the list in alphabetic
    /// order"): with no box tied the list is full; a click on an entry ties the list to
    /// the attribute's Symbol box and chooses there; on Groups the untied list holds the
    /// group names.</summary>
    [Fact]
    public void Untied_TheListIsFull_AndAClickInItGoesToTheAttributesSymbolBox()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl();
            var window = new Window
            {
                Content = control,
                Left = -20000, Top = -20000, Width = 900, Height = 400,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                Pump();
                // As it opens: Alphabetic, every symbol, in alphabetic order, nothing
                // framed and nothing greyed out.
                Assert.Equal(ZySymbolSearchMode.Alphabetic, control.SymbolSearchMode);
                Assert.Equal(EverySymbol, Listed(control));
                Assert.Equal(EverySymbol.OrderBy(n => n, StringComparer.OrdinalIgnoreCase), Listed(control));
                Assert.Equal(Visibility.Collapsed, control.SymbolBoxHighlight.Visibility);
                Assert.True(control.AtomSymbolBox.IsEnabled);
                Assert.True(control.OkButton.IsEnabled);

                // A click on an entry: the list is tied to the attribute's Symbol box,
                // the symbol is chosen there, and the list keeps every symbol.
                control.SymbolList.SelectedItem = "Tempo";
                Pump();
                Assert.Equal("Tempo", control.SymbolFilterBox.Text);
                Assert.Equal("", control.AtomSymbolBox.Text);
                Assert.Equal(Visibility.Visible, control.SymbolBoxHighlight.Visibility);
                Assert.Equal(EverySymbol, Listed(control));
                Assert.True(control.OkButton.IsEnabled);

                // The first button after the choice ends the tie; the list is still full.
                Press(control.GlobalAttributeCheck);
                Pump();
                Assert.Equal(Visibility.Collapsed, control.SymbolBoxHighlight.Visibility);
                Assert.Equal("Tempo", control.SymbolFilterBox.Text);
                Assert.Equal(EverySymbol, Listed(control));

                // On Groups, still untied: the names of the symbol groups.
                control.SymbolSearchMode = ZySymbolSearchMode.Groups;
                Pump();
                Assert.Equal(Visibility.Collapsed, control.SymbolBoxHighlight.Visibility);
                Assert.Equal(ZySymbolSearch.Find("", ZySymbolSearchMode.Groups, EverySymbol).Names, Listed(control));
                Assert.Contains("Modes", Listed(control));

                // Back on Alphabetic: every symbol again.
                control.SymbolSearchMode = ZySymbolSearchMode.Alphabetic;
                Pump();
                Assert.Equal(EverySymbol, Listed(control));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void ButtonPress_BeforeAnyChoice_KeepsTheTie()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl();
            var window = new Window
            {
                Content = control,
                Left = -20000, Top = -20000, Width = 900, Height = 400,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                Pump();
                // "e" is in many names, so it resolves to none: no choice is made.
                control.SymbolFilterBox.Text = "e";
                Pump();
                Press(control.OkButton);
                Pump();
                Assert.Equal(Visibility.Visible, control.SymbolBoxHighlight.Visibility);
                Assert.NotEmpty(control.SymbolList.Items);
            }
            finally { window.Close(); }
        });
    }
}

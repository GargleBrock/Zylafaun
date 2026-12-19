using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D444 second amendment (his order 2026-11-18): while the symbol list is tied to a box
/// and nothing has been chosen in it yet, every other control of the attribute bar is
/// greyed out — only the tied box, the list and the Alphabetic / Types button stay live.
/// A choice wakes the rest; Escape ends the tie with no choice. The control is hosted in
/// an off-screen window.
/// </summary>
public class AttributeTieLockTests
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

    /// <summary>The Escape key pressed with the keyboard in <paramref name="target"/>,
    /// tunnelling from the root as a real press does.</summary>
    private static void PressEscape(Window window, UIElement target)
    {
        var source = PresentationSource.FromVisual(window)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Escape)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
        });
    }

    /// <summary>Every control of the bar a user acts on, with the ones a lock leaves live
    /// named apart.</summary>
    private static UIElement[] Controls(AttributeDefinitionControl c) => new UIElement[]
    {
        c.AttributeNameBox, c.SymbolFilterBox, c.SearchModeToggle, c.SymbolList,
        c.TimeShapeTargetList, c.AtomSymbolBox, c.HasValueCheck, c.ValueTypeCombo, c.ValueBox,
        c.AddAtomToAttributeButton, c.GlobalAttributeCheck, c.LocalAttributeCheck,
        c.AddAttributeToButton, c.MoveAtomUpButton, c.MoveAtomDownButton,
        c.DeleteAtomButton, c.PendingList, c.OkButton, c.CancelButton, c.ClearEntryButton,
    };

    /// <summary>The controls named live, and Clear and Cancel, which no lock greys
    /// (D444 third amendment, 2026-11-28: the entry can always be abandoned), and the
    /// attribute's own lane across the top — Name, Domain(s), Global / Local (the Type list until D394 fifth amendment) —
    /// which no lock greys either (D444 fourth amendment, his words 2026-11-29: "The
    /// controls in the top lane become disabled inappropriately").</summary>
    private static void AssertOnlyLive(AttributeDefinitionControl c, params UIElement[] named)
    {
        var live = named.Concat(new UIElement[]
        {
            c.CancelButton, c.ClearEntryButton,
            c.AttributeNameBox, c.TimeShapeTargetList, c.GlobalAttributeCheck, c.LocalAttributeCheck,
        }).ToArray();
        foreach (var element in Controls(c))
        {
            string name = (element as FrameworkElement)?.Name ?? element.ToString()!;
            if (live.Contains(element)) Assert.True(element.IsEnabled, $"{name} should be live");
            else Assert.False(element.IsEnabled, $"{name} should be greyed out");
        }
    }

    [Fact]
    public void TiedToTheSymbolBox_OnlyTheBoxTheListAndTheTypesButtonAreLive_UntilAChoice()
    {
        RunOnStaThread(() =>
        {
            var c = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(c);
            window.Show();
            try
            {
                Pump();
                // At rest nothing is locked: the name box, the Domain(s) list and OK are live.
                Assert.True(c.AttributeNameBox.IsEnabled);
                Assert.True(c.TimeShapeTargetList.IsEnabled);
                Assert.True(c.OkButton.IsEnabled);

                c.SymbolFilterBox.Text = "Ton";
                Pump();
                AssertOnlyLive(c, c.SymbolFilterBox, c.SearchModeToggle, c.SymbolList);

                // The Types button keeps the lock: it is part of the search.
                c.SearchModeToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                AssertOnlyLive(c, c.SymbolFilterBox, c.SearchModeToggle, c.SymbolList);
                c.SearchModeToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();

                // A choice wakes the rest of the bar; the frames stay until the next button.
                // The attribute's own symbol does not wake the atom entry: that waits for
                // the atom's symbol, in the Atom section's box (D533 first amendment).
                c.SymbolList.SelectedItem = c.SymbolList.Items.Cast<string>().First();
                Pump();
                Assert.Equal(Visibility.Visible, c.SymbolBoxHighlight.Visibility);
                Assert.True(c.AttributeNameBox.IsEnabled);
                Assert.True(c.TimeShapeTargetList.IsEnabled);
                Assert.True(c.AtomSymbolBox.IsEnabled);
                Assert.False(c.HasValueCheck.IsEnabled);
                Assert.False(c.AddAtomToAttributeButton.IsEnabled);
                Assert.True(c.OkButton.IsEnabled);

                // Typing away from the chosen name drops the choice and locks again.
                c.SymbolFilterBox.Text = "Tonx";
                Pump();
                AssertOnlyLive(c, c.SymbolFilterBox, c.SearchModeToggle, c.SymbolList);

                // Escape ends the tie with no choice; the text stays and the bar wakes,
                // each control back in its own state (no symbol chosen: Add Atom inactive).
                PressEscape(window, c.SymbolFilterBox);
                Pump();
                Assert.Equal(Visibility.Collapsed, c.SymbolBoxHighlight.Visibility);
                // Untied, the list holds every symbol again (D444 fifth amendment).
                Assert.Equal(AttributeDefinitionControl.AllSymbolNames, c.SymbolList.Items.Cast<string>());
                Assert.Equal("Tonx", c.SymbolFilterBox.Text);
                Assert.True(c.AttributeNameBox.IsEnabled);
                Assert.True(c.TimeShapeTargetList.IsEnabled);
                Assert.True(c.OkButton.IsEnabled);
                Assert.False(c.HasValueCheck.IsEnabled);
                Assert.False(c.AddAtomToAttributeButton.IsEnabled);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>D533 first amendment: the Atom section's own Symbol box ties the list the
    /// same way, and its choice is what wakes the atom entry.</summary>
    [Fact]
    public void TiedToTheAtomsSymbolBox_OnlyThatBoxTheListAndTheTypesButtonAreLive_UntilAChoice()
    {
        RunOnStaThread(() =>
        {
            var c = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(c);
            window.Show();
            try
            {
                Pump();
                c.AtomSymbolBox.Text = "Tem";
                Pump();
                Assert.Equal(Visibility.Visible, c.AtomSymbolBoxHighlight.Visibility);
                AssertOnlyLive(c, c.AtomSymbolBox, c.SearchModeToggle, c.SymbolList);

                c.SymbolList.SelectedItem = "Tempo";
                Pump();
                Assert.Equal("Tempo", c.AtomSymbolBox.Text);
                Assert.Equal("", c.SymbolFilterBox.Text);
                Assert.True(c.SymbolFilterBox.IsEnabled);
                Assert.True(c.HasValueCheck.IsEnabled);
                Assert.True(c.AddAtomToAttributeButton.IsEnabled);
                Assert.True(c.OkButton.IsEnabled);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>A left press in a box, as a click in it raises it.</summary>
    private static void PressIn(UIElement box) =>
        box.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent,
        });

    /// <summary>D444 seventh amendment (his "Yes", 2026-12-19): a click in a box that holds
    /// a symbol already frames the box and the list and greys nothing. Met in an attribute
    /// opened again: a click in its Sememe box greyed its Value box and the submits.</summary>
    [Fact]
    public void AClickInABoxThatHoldsASymbol_FramesIt_AndGreysNothing()
    {
        RunOnStaThread(() =>
        {
            var c = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(c);
            window.Show();
            try
            {
                Pump();
                c.LoadAttribute(new Zylafaun.Models.Sketch.ZyAttribute
                    { Name = "Cadence_1", PrimarySymbol = Zylafaun.Models.ZySymbol.Cadence });
                c.AttributeHasValueCheck.IsChecked = true;
                c.AttributeValueTypeCombo.SelectedItem = c.AttributeValueTypeCombo.Items
                    .OfType<ComboBoxItem>().First(i => Equals(i.Content, "int64"));
                Pump();

                void NothingGreyed()
                {
                    foreach (var element in new UIElement[]
                    {
                        c.AttributeNameBox, c.SymbolFilterBox, c.AttributeValueBox, c.AtomSymbolBox,
                        c.SymbolList, c.PendingList, c.AddAttributeToButton, c.OkButton, c.CancelButton,
                    })
                        Assert.True(element.IsEnabled, $"{((FrameworkElement)element).Name} should be live");
                }
                NothingGreyed();

                // The Sememe box, holding Cadence.
                PressIn(c.SymbolFilterBox);
                Pump();
                Assert.Equal(Visibility.Visible, c.SymbolBoxHighlight.Visibility);
                Assert.Equal("Cadence", c.SymbolFilterBox.Text);
                NothingGreyed();

                // The symbol typed away from: nothing is chosen, and the rest is greyed as
                // before; the whole name typed again chooses it.
                c.SymbolFilterBox.Text = "Caden";
                Pump();
                Assert.False(c.AttributeValueBox.IsEnabled);
                Assert.False(c.AddAttributeToButton.IsEnabled);
                Assert.False(c.AtomSymbolBox.IsEnabled);
                c.SymbolFilterBox.Text = "Cadence";
                Pump();
                NothingGreyed();

                // The atom's Symbol box is empty: a click there greys the rest, as before.
                PressIn(c.AtomSymbolBox);
                Pump();
                Assert.Equal(Visibility.Visible, c.AtomSymbolBoxHighlight.Visibility);
                Assert.False(c.SymbolFilterBox.IsEnabled);
                Assert.False(c.AddAttributeToButton.IsEnabled);
                c.AtomSymbolBox.Text = "Tempo";
                Pump();
                NothingGreyed();

                // From one filled box to the other and back: the frame moves, nothing greyed.
                PressIn(c.SymbolFilterBox);
                Pump();
                Assert.Equal(Visibility.Visible, c.SymbolBoxHighlight.Visibility);
                Assert.Equal(Visibility.Collapsed, c.AtomSymbolBoxHighlight.Visibility);
                NothingGreyed();
                PressIn(c.AtomSymbolBox);
                Pump();
                Assert.Equal(Visibility.Visible, c.AtomSymbolBoxHighlight.Visibility);
                NothingGreyed();

                // The attribute's own Value box, its value a Symbol: empty it greys the rest,
                // holding a symbol it greys nothing.
                c.AttributeValueTypeCombo.SelectedItem = c.AttributeValueTypeCombo.Items
                    .OfType<ComboBoxItem>().First(i => Equals(i.Content, "Symbol"));
                Pump();
                c.AttributeValueBox.Text = "Dorian";
                Pump();
                NothingGreyed();
                PressIn(c.SymbolFilterBox);
                Pump();
                PressIn(c.AttributeValueBox);
                Pump();
                Assert.Equal(Visibility.Visible, c.AttributeValueBoxHighlight.Visibility);
                NothingGreyed();
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void TiedToTheValueBox_TheSymbolBoxAndTheOtherLanesAreGreyedOut_UntilAChoice()
    {
        RunOnStaThread(() =>
        {
            var c = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(c);
            window.Show();
            try
            {
                Pump();
                // An atom's symbol chosen, then the value type Symbol; Escape ends the
                // Atom section's Symbol box's tie.
                c.AtomSymbolBox.Text = "Mode";
                Pump();
                c.HasValueCheck.IsChecked = true;
                c.ValueTypeCombo.SelectedItem = c.ValueTypeCombo.Items
                    .OfType<ComboBoxItem>().First(i => Equals(i.Content, "Symbol"));
                Pump();
                c.AtomSymbolBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,
                    PresentationSource.FromVisual(window)!, Environment.TickCount, Key.Escape)
                    { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Pump();

                c.ValueBox.Text = "Dor";
                Pump();
                Assert.Equal(Visibility.Visible, c.ValueBoxHighlight.Visibility);
                AssertOnlyLive(c, c.ValueBox, c.SearchModeToggle, c.SymbolList);

                c.SymbolList.SelectedItem = c.SymbolList.Items.Cast<string>().First();
                Pump();
                Assert.True(c.SymbolFilterBox.IsEnabled);
                Assert.True(c.AtomSymbolBox.IsEnabled);
                Assert.True(c.ValueTypeCombo.IsEnabled);
                Assert.True(c.AddAtomToAttributeButton.IsEnabled);
                Assert.True(c.AddAttributeToButton.IsEnabled);
                Assert.True(c.OkButton.IsEnabled);
            }
            finally { window.Close(); }
        });
    }
}

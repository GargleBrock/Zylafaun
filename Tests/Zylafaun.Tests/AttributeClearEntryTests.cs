using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models.Sketch;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D444 third amendment (his words 2026-11-28: "The process cannot be abandoned once
/// you get beyond a certain point ... there's no way to reset and clear the data you've
/// entered to start over"): the attribute editor has a Clear button; Clear and Cancel
/// are live at every point, the symbol list's tie included; both ask first when
/// something entered would be lost.
/// </summary>
public class AttributeClearEntryTests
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

    private static Window Host(FrameworkElement content) => new()
    {
        Content = content,
        Left = -20000, Top = -20000, Width = 1200, Height = 500,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    private static void Click(System.Windows.Controls.Button button) =>
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));

    [Fact]
    public void ClearAndCancel_StayLive_WhileTheListWaitsForAChoice()
    {
        RunOnStaThread(() =>
        {
            var c = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(c);
            window.Show();
            try
            {
                Pump();
                Assert.Equal(Visibility.Visible, c.ClearEntryButton.Visibility);
                c.SymbolFilterBox.Text = "m";
                Pump();
                // The lane across the top stays live through the lock (D444 fourth amendment).
                Assert.True(c.AttributeNameBox.IsEnabled);
                Assert.False(c.AtomSymbolBox.IsEnabled);
                Assert.False(c.OkButton.IsEnabled);
                Assert.False(c.AddAttributeToButton.IsEnabled);
                Assert.True(c.ClearEntryButton.IsEnabled);
                Assert.True(c.CancelButton.IsEnabled);

                // Nothing chosen yet, so nothing is lost: Clear asks nothing, empties the
                // boxes and ends the tie; the editor is all live again.
                c.LeaveEntryAskOverride = _ => throw new InvalidOperationException("asked with nothing to lose");
                Click(c.ClearEntryButton);
                Pump();
                Assert.Equal("", c.SymbolFilterBox.Text);
                Assert.Equal(Visibility.Collapsed, c.SymbolBoxHighlight.Visibility);
                Assert.True(c.AttributeNameBox.IsEnabled);
                Assert.True(c.OkButton.IsEnabled);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void Clear_AsksFirst_WhenSomethingEnteredWouldBeLost_AndKeepItKeepsIt()
    {
        RunOnStaThread(() =>
        {
            var c = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(c);
            window.Show();
            try
            {
                Pump();
                // The attribute's symbol chosen: there is work to lose.
                c.SymbolFilterBox.Text = "Mode";
                Pump();
                c.AtomSymbolBox.Text = "Dorian";
                Pump();
                Assert.True(c.HoldsUnsavedWork(null));

                string? asked = null;
                c.LeaveEntryAskOverride = text => { asked = text; return -1; };
                Click(c.ClearEntryButton);
                Pump();
                Assert.NotNull(asked);
                Assert.Equal("Mode", c.SymbolFilterBox.Text);
                Assert.Equal("Dorian", c.AtomSymbolBox.Text);

                // Discard: everything goes, and the editor stays.
                int closes = 0;
                c.CloseRequested += (_, _) => closes++;
                c.LeaveEntryAskOverride = _ => 1;
                Click(c.ClearEntryButton);
                Pump();
                Assert.Equal("", c.SymbolFilterBox.Text);
                Assert.Equal("", c.AtomSymbolBox.Text);
                Assert.False(c.HoldsUnsavedWork(null));
                Assert.Equal(0, closes);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void Cancel_AsksFirst_AndCloses_OnlyWhenTheWorkIsDiscarded()
    {
        RunOnStaThread(() =>
        {
            var c = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(c);
            window.Show();
            try
            {
                Pump();
                int closes = 0;
                c.CloseRequested += (_, _) => closes++;
                c.SymbolFilterBox.Text = "Mode";
                Pump();

                c.LeaveEntryAskOverride = _ => -1;
                Click(c.CancelButton);
                Pump();
                Assert.Equal(0, closes);
                Assert.Equal("Mode", c.SymbolFilterBox.Text);

                c.LeaveEntryAskOverride = _ => 1;
                Click(c.CancelButton);
                Pump();
                Assert.Equal(1, closes);
                Assert.Equal("", c.SymbolFilterBox.Text);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void Clear_IsNotOffered_WhileAnExistingAttributeIsOpen()
    {
        RunOnStaThread(() =>
        {
            var c = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(c);
            window.Show();
            try
            {
                Pump();
                c.LoadAttribute(new ZyAttribute { Name = "Opened", PrimarySymbol = Zylafaun.Models.ZySymbol.Mode });
                Pump();
                Assert.Equal(Visibility.Collapsed, c.ClearEntryButton.Visibility);

                // Unchanged: Cancel asks nothing.
                int closes = 0;
                c.CloseRequested += (_, _) => closes++;
                c.LeaveEntryAskOverride = _ => throw new InvalidOperationException("asked with nothing changed");
                Click(c.CancelButton);
                Pump();
                Assert.Equal(1, closes);
                Assert.Equal(Visibility.Visible, c.ClearEntryButton.Visibility);
            }
            finally { window.Close(); }
        });
    }
}

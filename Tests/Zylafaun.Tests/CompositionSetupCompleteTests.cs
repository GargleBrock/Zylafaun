using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;
using TimeSpan = System.TimeSpan;

namespace Zylafaun.Tests;

/// <summary>
/// D586 (his order 2026-12-16): "One should not be able to use the Continue button until an
/// idiom + style is fully specified (and installed if not pre-existing) by the user. That's
/// the minimum. It did that in a previous run to bad results."
/// </summary>
public class CompositionSetupCompleteTests
{
    [Fact]
    public void Save_and_Continue_is_greyed_until_an_idiom_with_its_style_is_installed()
    {
        RunOnStaThread(() =>
        {
            string name = UniqueName("Gate");
            var dialog = OffScreen();
            int saveRequests = 0;
            dialog.SaveAndContinueRequested += (_, _) => saveRequests++;
            dialog.ReplaceIdiomAssetAskOverride = _ => true;
            dialog.Show();
            try
            {
                Pump();

                // Nothing installed: Save and Continue and the corner check button greyed.
                Assert.False(dialog.SetupIsComplete);
                Assert.False(dialog.SaveAndContinueButton.IsEnabled);
                Assert.False(DialogLiteWindow.AcceptCommand.CanExecute(null, dialog));

                // An idiom with no style picked is not installed: Install says so and the bar
                // stays open.
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                var editor = dialog.IdiomSpecPanel;
                var notices = new List<string>();
                editor.NoticeSink = notices.Add;
                editor.DefinitionName = name;
                editor.IdiomComboBox.SelectedIndex = 0;   // Diatonic Modal
                Pump();
                Press(editor.PlaceButton);
                Wait(TimeSpan.FromMilliseconds(300));
                Assert.Single(notices);
                Assert.Contains("pick a style", notices[0]);
                Assert.True(dialog.IdiomBar.IsOpen);
                Assert.False(dialog.IdiomSet.IsAssigned(0));
                Requery();
                Assert.False(dialog.SaveAndContinueButton.IsEnabled);

                // With its style: installed, and Save and Continue enabled.
                PickPalestrina(editor);
                Press(editor.PlaceButton);
                Wait(TimeSpan.FromMilliseconds(900));
                Assert.Single(notices);
                Assert.True(dialog.IdiomSet.IsAssigned(0));
                Assert.Equal("Palestrina", dialog.IdiomSet[0].StyleName);
                Requery();
                Assert.True(dialog.SetupIsComplete);
                Assert.True(dialog.SaveAndContinueButton.IsEnabled);
                Assert.True(DialogLiteWindow.AcceptCommand.CanExecute(null, dialog));

                // An idiom installed before this rule with no style (its style reads as the
                // base idiom's name) does not count.
                dialog.IdiomSet[0].StyleName = "Diatonic Modal";
                Requery();
                Assert.False(dialog.SaveAndContinueButton.IsEnabled);
                dialog.IdiomSet[0].StyleName = "Palestrina";
                Requery();

                Press(dialog.SaveAndContinueButton);
                Assert.True(dialog.WasAccepted);
                Assert.Equal(1, saveRequests);
            }
            finally
            {
                if (dialog.IsVisible) dialog.Close();
                IdiomAssetRegistry.Instance.Delete(name);
            }
        });
    }

    /// <summary>"For now, the idiom, free chromaticism can also be its singular style" (D599 first
    /// amendment, 2026-12-23): the Style list holds it alone, picked by itself, and the idiom is complete.</summary>
    [Fact]
    public void Free_Chromaticism_has_itself_for_its_one_style_and_is_complete_with_it()
    {
        RunOnStaThread(() =>
        {
            string name = UniqueName("Free");
            var dialog = OffScreen();
            dialog.ReplaceIdiomAssetAskOverride = _ => true;
            dialog.Show();
            try
            {
                Pump();
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                var editor = dialog.IdiomSpecPanel;
                var notices = new List<string>();
                editor.NoticeSink = notices.Add;
                editor.DefinitionName = name;
                editor.IdiomComboBox.SelectedIndex = 2;   // Free Chromaticism
                Pump();
                Assert.Equal("Free Chromaticism", editor.IdiomName);
                Assert.Equal("Free Chromaticism", Assert.Single(editor.StyleComboBox.Items.Cast<object>()) is ContentControl only ? only.Content?.ToString() : null);
                Assert.Equal("Free Chromaticism", editor.StyleComboBox.PickedEntry as string);
                Press(editor.PlaceButton);
                Wait(TimeSpan.FromMilliseconds(900));
                Assert.Empty(notices);
                Assert.True(dialog.IdiomSet.IsAssigned(0));
                Assert.Equal("Free Chromaticism", IdiomSpecControl.StyleOf(dialog.IdiomSet[0]));
                Requery();
                Assert.True(dialog.SaveAndContinueButton.IsEnabled);
            }
            finally
            {
                if (dialog.IsVisible) dialog.Close();
                IdiomAssetRegistry.Instance.Delete(name);
            }
        });
    }

    /// <summary>
    /// "and installed if not pre-existing": an installed idiom loaded from System Assets and
    /// not changed needs no Install; Save and Continue installs it. Changed, it does.
    /// </summary>
    [Fact]
    public void An_installed_idiom_loaded_unchanged_is_installed_by_Save_and_Continue()
    {
        RunOnStaThread(() =>
        {
            string name = UniqueName("Loaded");
            var first = OffScreen();
            first.ReplaceIdiomAssetAskOverride = _ => true;
            first.Show();
            try
            {
                Pump();
                Click(first.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                first.IdiomSpecPanel.DefinitionName = name;
                first.IdiomSpecPanel.IdiomComboBox.SelectedIndex = 0;
                Pump();
                PickPalestrina(first.IdiomSpecPanel);
                first.IdiomSpecPanel.WeightSlider.Value = 0.7;
                Press(first.IdiomSpecPanel.PlaceButton);
                Wait(TimeSpan.FromMilliseconds(900));
            }
            finally { first.Close(); }
            var asset = IdiomAssetRegistry.Instance.Get(name);
            Assert.NotNull(asset);

            var dialog = OffScreen();
            int saveRequests = 0;
            dialog.SaveAndContinueRequested += (_, _) => saveRequests++;
            dialog.BeforeAccept = () => true;
            dialog.Show();
            try
            {
                Pump();
                Click(dialog.IdiomButton);
                Pump();
                Wait(TimeSpan.FromMilliseconds(700));
                var editor = dialog.IdiomSpecPanel;
                editor.FillAskOverride = _ => true;
                editor.NoticeSink = _ => { };

                // Loaded and not changed: Save and Continue enabled with nothing installed.
                Assert.True(editor.TryFillFromAsset(asset!));
                Requery();
                Assert.False(dialog.IdiomSet.IsAssigned(0));
                Assert.True(dialog.SetupIsComplete);
                Assert.True(dialog.SaveAndContinueButton.IsEnabled);

                // Changed in the bar: it is a new definition and needs Install.
                editor.WeightSlider.Value = 0.4;
                Requery();
                Assert.False(dialog.SaveAndContinueButton.IsEnabled);

                // Loaded again: Save and Continue installs it and goes on.
                Assert.True(editor.TryFillFromAsset(asset!));
                Requery();
                Assert.True(dialog.SaveAndContinueButton.IsEnabled);
                Press(dialog.SaveAndContinueButton);
                Assert.True(dialog.WasAccepted);
                Assert.Equal(1, saveRequests);
                var record = dialog.IdiomSet[0];
                Assert.True(record.IsAssigned);
                Assert.Equal(name, record.Name);
                Assert.Equal("Palestrina", record.StyleName);
                Assert.Equal(0.7, record.Weight, 3);
            }
            finally
            {
                if (dialog.IsVisible) dialog.Close();
                IdiomAssetRegistry.Instance.Delete(name);
            }
        });
    }

    private static string UniqueName(string stem) => stem + " " + Guid.NewGuid().ToString("N")[..8];

    private static void Requery()
    {
        CommandManager.InvalidateRequerySuggested();
        Pump();
    }

    private static void PickPalestrina(IdiomSpecControl editor)
    {
        var category = editor.StyleComboBox.Items.OfType<DropListSubmenu>().Single();
        typeof(DropList).GetMethod("PickSubmenuEntry", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(editor.StyleComboBox, new object[] { category, "Palestrina" });
        Pump();
    }

    private static CompositionDialog OffScreen() => new()
    {
        Left = -20000, Top = -20000,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    /// <summary>A click raised on the button; it does not run a command.</summary>
    private static void Click(ButtonBase button) =>
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

    /// <summary>A press as the user makes it: refused when the button is greyed, and runs
    /// its command when it has one.</summary>
    private static void Press(Button button)
    {
        var peer = new ButtonAutomationPeer(button);
        ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        Pump();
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

    private static void Wait(TimeSpan time)
    {
        var frame = new DispatcherFrame();
        var stop = new DispatcherTimer { Interval = time };
        stop.Tick += (_, _) => { stop.Stop(); frame.Continue = false; };
        stop.Start();
        Dispatcher.PushFrame(frame);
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

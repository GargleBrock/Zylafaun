using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// A9 first amendment (his note of 2026-12-04 at the head of the idiom help page: "This
/// needs to be a modeless dialog"): the main window is no longer locked while Composition
/// Initialization is open. So the composition File ▸ New answered for can be changed
/// while the dialog stands open, and Accept asks again before replacing it, only then.
/// </summary>
public class CompositionDialogModelessTests
{
    [Fact]
    public void The_composition_answered_for_is_asked_about_again_only_when_changed_since_and_unsaved()
    {
        var saved = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);
        saved.MarkSaved();
        var stamp = saved.ModifiedAt;

        // Nothing loaded, or the same composition untouched: no question.
        Assert.False(MainWindow.CompositionChangedMeanwhile(null, saved, stamp));
        Assert.False(MainWindow.CompositionChangedMeanwhile(saved, saved, stamp));

        // Changed while the dialog stood open: asked.
        Thread.Sleep(5);
        saved.Creator = "changed meanwhile";
        Assert.True(saved.HasUnsavedChanges);
        Assert.True(MainWindow.CompositionChangedMeanwhile(saved, saved, stamp));

        // Saved again after the change: nothing would be lost, no question.
        saved.MarkSaved();
        Assert.False(MainWindow.CompositionChangedMeanwhile(saved, saved, stamp));

        // "Terminate" answered for unsaved work at File ▸ New: not asked again while untouched.
        var unsaved = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);
        Assert.True(unsaved.HasUnsavedChanges);
        Assert.False(MainWindow.CompositionChangedMeanwhile(unsaved, unsaved, unsaved.ModifiedAt));

        // Another composition loaded meanwhile: asked when it holds unsaved work only.
        Assert.True(MainWindow.CompositionChangedMeanwhile(unsaved, saved, stamp));
        var fromFile = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);
        fromFile.MarkSaved();
        Assert.False(MainWindow.CompositionChangedMeanwhile(fromFile, saved, stamp));
        Assert.True(MainWindow.CompositionChangedMeanwhile(unsaved, null, null));
    }

    [Fact]
    public void Save_and_Continue_waits_on_the_question_and_a_no_keeps_the_dialog_open()
    {
        RunOnStaThread(() =>
        {
            var dialog = new CompositionDialog
            {
                Left = -20000, Top = -20000,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            int asked = 0;
            bool answer = false;
            dialog.BeforeAccept = () => { asked++; return answer; };
            int saveRequests = 0;
            dialog.SaveAndContinueRequested += (_, _) => saveRequests++;
            dialog.Show();
            try
            {
                Pump();

                // D586: an idiom with its style must be installed first.
                var record = dialog.IdiomSet[0];
                record.Name = "Mass";
                record.Idiom = new Zylafaun.Models.Pitch.Idiom(
                    System.Collections.Immutable.ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
                    Zylafaun.Models.Pitch.IdiomOrigin.UserSpecified("D"),
                    Zylafaun.Models.Pitch.Syntax.DiatonicModalTempered);
                record.StyleName = "Palestrina";
                System.Windows.Input.CommandManager.InvalidateRequerySuggested();
                Pump();
                Assert.True(dialog.SaveAndContinueButton.IsEnabled);

                // Cancel in the box: the dialog stays open, nothing accepted, nothing saved.
                Click(dialog.SaveAndContinueButton);
                Assert.Equal(1, asked);
                Assert.True(dialog.IsVisible);
                Assert.False(dialog.WasAccepted);
                Assert.Equal(0, saveRequests);

                // Save & Close or Terminate in the box: accepted, closed, the save asked for.
                answer = true;
                Click(dialog.SaveAndContinueButton);
                Assert.Equal(2, asked);
                Assert.True(dialog.WasAccepted);
                Assert.False(dialog.IsVisible);
                Assert.Equal(1, saveRequests);
            }
            finally
            {
                if (dialog.IsVisible) dialog.Close();
            }
        });
    }

    private static void Click(Button button)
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

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Editing;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D199 fourth amendment: the sketch's undo and redo take in the composition's local
/// palette — a palette button added or deleted is one sketch edit — beside the form and
/// the channel pool. The real SketchView in an off-screen window, its undo and redo
/// called as the keys call them.
/// </summary>
public class SketchUndoPaletteTests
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

    private static void Pump(int rounds = 8)
    {
        for (int i = 0; i < rounds; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static ZyAttribute Sample(string name) =>
        new() { Name = name, Atoms = { new Atom { Symbol = ZySymbol.Tempo } } };

    private static void Call(SketchView view, string method, params object[] arguments) =>
        typeof(SketchView).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(view, arguments);

    [Fact]
    public void The_snapshot_carries_the_palette_and_puts_it_back()
    {
        var form = new FormDefinition();
        var pool = new ChannelResourcePool();
        var palette = new List<ZyAttribute> { Sample("Pulse") };

        string withOne = SketchFormSnapshot.Capture(form, pool, palette);
        palette.Add(Sample("Swell"));
        string withTwo = SketchFormSnapshot.Capture(form, pool, palette);
        Assert.NotEqual(withOne, withTwo);

        Assert.True(SketchFormSnapshot.RestoreInto(form, pool, withOne, palette));
        Assert.Equal("Pulse", Assert.Single(palette).Name);
        Assert.True(SketchFormSnapshot.RestoreInto(form, pool, withTwo, palette));
        Assert.Equal(new[] { "Pulse", "Swell" }, palette.Select(a => a.Name));

        // A capture taken without a palette leaves a palette list it is not given alone.
        string bare = SketchFormSnapshot.Capture(form, pool);
        Assert.True(SketchFormSnapshot.RestoreInto(form, pool, bare));
        Assert.Equal(2, palette.Count);
    }

    [Fact]
    public void A_palette_button_added_or_deleted_is_undone_and_redone()
    {
        RunOnStaThread(() =>
        {
            var composition = new Composition { Title = "Undo" };
            var view = new SketchView();
            var window = new Window
            {
                Content = view,
                Left = -20000, Top = -20000, Width = 1400, Height = 900,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                view.SetComposition(composition);
                Pump();
                var strip = (ObservableCollection<PaletteButtonDefinition>)typeof(SketchView)
                    .GetField("_paletteButtons", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

                // Added, then taken back, then put back.
                Call(view, "AddToLocalPalette", Sample("Pulse"));
                Assert.Equal("Pulse", Assert.Single(strip).Attribute.Name);
                Call(view, "UndoSketchEdit");
                Assert.Empty(strip);
                Assert.Empty(composition.SketchPalette);
                Call(view, "RedoSketchEdit");
                Assert.Equal("Pulse", Assert.Single(strip).Attribute.Name);
                Assert.Same(strip[0].Attribute, Assert.Single(composition.SketchPalette));

                // Deleted, then brought back.
                Call(view, "CommitPendingSketchEdit");
                Call(view, "RemoveFromLocalPalette", strip[0]);
                Assert.Empty(strip);
                Call(view, "UndoSketchEdit");
                Assert.Equal("Pulse", Assert.Single(strip).Attribute.Name);
                Assert.Equal("Pulse", Assert.Single(composition.SketchPalette).Name);

                // A division added after the button: one undo takes the division alone.
                Call(view, "CommitPendingSketchEdit");
                ((Button)view.FindName("AddDivisionButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                var form = (FormDefinition)typeof(SketchView)
                    .GetField("_customForm", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                Assert.Single(form.Members);
                Call(view, "UndoSketchEdit");
                Assert.Empty(form.Members);
                Assert.Single(strip);
            }
            finally { window.Close(); }
        });
    }
}

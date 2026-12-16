using System;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D447 second amendment: the sketch's button palette — the row of name plates where an
/// asset made by Add Asset lands — shows in BOTH palettes, Form Templates (the one the
/// sketch opens in) and Inventio; only New Button…'s definition control is Inventio's.
/// His report 2026-11-07: "I add it to a palette ... and there's nothing there." The real
/// SketchView in an off-screen window.
/// </summary>
public class SketchPaletteStripTests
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

    [Fact]
    public void AnAssetsButton_IsSeenInFormTemplates_AndInInventio()
    {
        RunOnStaThread(() =>
        {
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
                view.SetComposition(new Composition { Title = "Palette" });
                Pump();

                var toggle = (Button)view.FindName("PaletteModeToggle");
                var strip = (ItemsControl)view.FindName("ButtonPaletteStrip");
                var definerHost = (FrameworkElement)view.FindName("NewButtonDefinerHost");

                // The sketch opens in Form Templates, and an empty palette takes no height.
                Assert.Equal("Form Templates", toggle.Content);
                Assert.Equal(0, strip.ActualHeight);
                Assert.False(definerHost.IsVisible);

                // What Add Asset's submit does: a button onto the palette.
                var buttons = (ObservableCollection<PaletteButtonDefinition>)typeof(SketchView)
                    .GetField("_paletteButtons", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                buttons.Add(new PaletteButtonDefinition
                {
                    Attribute = new ZyAttribute { Name = "Pulse", Atoms = { new Atom { Symbol = ZySymbol.Tempo } } },
                });
                Pump();

                Assert.True(strip.IsVisible);
                Assert.True(strip.ActualHeight > 0);

                // Inventio: the strip stays, and New Button…'s control may show.
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                Assert.Equal("Inventio", toggle.Content);
                Assert.True(strip.IsVisible);
                Assert.True(definerHost.IsVisible);

                // Back to Form Templates: the strip stays, the definer goes.
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                Assert.Equal("Form Templates", toggle.Content);
                Assert.True(strip.IsVisible);
                Assert.False(definerHost.IsVisible);
            }
            finally
            {
                window.Close();
            }
        });
    }
}

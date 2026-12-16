using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// The symbol list of the attribute control and a Diatonic Modal idiom's mode.
/// D476 (2026-11-09) kept: the tied list's border is 2 wide, as the boxes' frames are,
/// and the symbol list is in alphabetic order. D476 first amendment (his word
/// 2026-11-18): a Diatonic Modal idiom is defined without its mode — picking its style
/// asks for nothing and Install takes it with no Mode attribute; the mode is given in
/// the Sketch, where channels and their key-mode signatures are assigned. D477 first
/// amendment: the modes go by their full names. Controls are hosted off screen.
/// </summary>
public class SymbolListAndIdiomModeTests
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

    private static readonly Color Blue = Color.FromRgb(0x1E, 0x90, 0xFF);

    [Fact]
    public void TheSymbolList_IsInAlphabeticOrder()
    {
        var names = AttributeDefinitionControl.AllSymbolNames;
        Assert.Equal(names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase), names);
        // Spot check: Aeolian (a mode, declared late) now stands before Mode (declared early).
        Assert.True(Array.IndexOf(names, nameof(ZySymbol.Aeolian)) < Array.IndexOf(names, nameof(ZySymbol.Mode)));
    }

    /// <summary>D477 first amendment: each authentic mode and its plagal "Hypo" mode a
    /// symbol by full name, numbered 2100 + the twelve-mode count; no suffixed names;
    /// Aeolian alone, with no Hypoaeolian; all inside the modes range.</summary>
    [Fact]
    public void TheModes_AreFullNames_EachAuthenticWithItsHypoMode_AeolianAlone()
    {
        var names = Enum.GetNames<ZySymbol>();
        var expected = new (string Name, int Number)[]
        {
            ("Dorian", 2101), ("Hypodorian", 2102), ("Phrygian", 2103), ("Hypophrygian", 2104),
            ("Lydian", 2105), ("Hypolydian", 2106), ("Mixolydian", 2107), ("Hypomixolydian", 2108),
            ("Ionian", 2111), ("Hypoionian", 2112), ("Locrian", 2113), ("Hypolocrian", 2114),
        };
        foreach (var (name, number) in expected)
        {
            var symbol = Enum.Parse<ZySymbol>(name);
            Assert.Equal(number, (int)symbol);
            Assert.InRange(symbol, ZySymbol.MODES,ZySymbol.ModesRangeEnd);
        }
        Assert.DoesNotContain(names, n => n.EndsWith("_Authentic", StringComparison.Ordinal)
                                       || n.EndsWith("_Plagal", StringComparison.Ordinal));
        Assert.Contains("Aeolian", names);
        Assert.DoesNotContain("Hypoaeolian", names);
    }

    /// <summary>D476 (3): while tied, the list's border is 2 wide and its padding gone, so
    /// the entries keep their place; at rest the border is 1 and the padding 1.</summary>
    [Fact]
    public void TheTiedList_HasABorderTwoWide_AndTheEntriesKeepTheirPlace()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                Assert.Equal(new Thickness(1), control.SymbolListBorder.BorderThickness);
                Assert.Equal(new Thickness(1), control.SymbolListBorder.Padding);

                control.SymbolFilterBox.Text = "Ton";
                Pump();

                Assert.Equal(Blue, ((SolidColorBrush)control.SymbolListBorder.BorderBrush).Color);
                Assert.Equal(new Thickness(2), control.SymbolListBorder.BorderThickness);
                Assert.Equal(new Thickness(0), control.SymbolListBorder.Padding);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>D476 first amendment: picking a Diatonic Modal style opens nothing, and
    /// Install takes the idiom with no Mode attribute.</summary>
    [Fact]
    public void ADiatonicModalIdiom_IsInstalledWithoutAMode()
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

                editor.IdiomComboBox.SelectedIndex = 0;
                editor.StyleComboBox.SelectedIndex = 0;
                Pump();

                int committed = 0;
                editor.Committed += (_, _) => committed++;
                editor.PlaceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();

                Assert.Equal(1, committed);
                Assert.NotNull(editor.Result);
                Assert.Equal(Syntax.DiatonicModalTempered, editor.Result!.SystemKind);
            }
            finally { window.Close(); }
        });
    }
}

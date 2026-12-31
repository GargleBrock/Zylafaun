using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Services.Composing;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>Ruling D608: the window Lully's Style asks for what it shows.</summary>
public class LullyStyleWindowTests
{
    [Fact]
    public void TheWindow_AsksForWhatItShows() => OnStaThread(() =>
    {
        var window = new LullyStyleWindow();
        try
        {
            T Part<T>(string name) where T : class => (T)window.FindName(name);
            var dance = Part<DropList>("KindList");
            var tempo = Part<TextBox>("TempoBox");
            var seed = Part<TextBox>("SeedBox");
            void Pick(string list, string entry)
            {
                var box = Part<DropList>(list);
                Assert.Contains(entry, box.Items.Cast<string>());
                box.SelectedItem = entry;
                typeof(LullyStyleWindow).GetMethod(list + "_SelectedItemChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.Invoke(window, new object?[] { box, EventArgs.Empty });
            }

            // As it opens: a menuet in any key and any form, all five parts, each strain twice, no trills.
            Assert.Equal(LullyStyleComposer.Kinds, dance.Items.Cast<string>());
            seed.Text = "42";
            Assert.Equal(new LullyStyleRequest("Menuet", 42, QuartersPerMinute: 150), window.Gather());
            Picture(window, "menuet");

            // Another dance brings its own forms and tempo.
            Pick("StrainsList", "8 and 12");
            Assert.Equal(new[] { 8, 12 }, window.Gather()!.Strains);
            Pick("KindList", "Sarabande");
            Assert.Null(window.Gather()!.Strains);
            Assert.Equal("58", tempo.Text);

            Pick("KeyList", "Any minor key");
            Assert.Equal(((bool?)true, (int?)null), (window.Gather()!.Minor, window.Gather()!.Tonic));
            Pick("KeyList", "G minor");
            Pick("RepeatsList", "Each strain once");
            Pick("PartsList", "Dessus and basse");
            Pick("InstrumentsList", "Strings alone");
            Pick("TrillsList", "Written in notes");
            tempo.Text = "63";
            Assert.Equal(new LullyStyleRequest("Sarabande", 42, true, 1, null, LullyParts.DessusAndBasse, false, LullyTrillWriting.WrittenInNotes, 63, LullyInstruments.StringsAlone), window.Gather());
            foreach (string entry in LullyStyleComposer.Kinds) { Pick("KindList", entry); Picture(window, entry); }

            // A tempo that is no number, or out of reach, composes nothing; an empty Seed box is given a seed.
            foreach (string wrong in new[] { "", "quick", "5", "4000" }) { tempo.Text = wrong; Assert.Null(window.Gather()); }
            tempo.Text = "90";
            seed.Text = "";
            Assert.True(window.Gather()!.Seed > 0);
            Assert.NotEqual("", seed.Text);
        }
        finally { window.Close(); }
    });

    /// <summary>With LULLY_PICTURES a folder, the window as it stands is drawn there.</summary>
    private static void Picture(Window window, string name)
    {
        new WindowInteropHelper(window).EnsureHandle();
        window.ApplyTemplate();
        var frame = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        frame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        frame.Arrange(new Rect(frame.DesiredSize));
        frame.UpdateLayout();
        // Every list shows its longest entry whole.
        foreach (var list in Lists(frame))
            foreach (string entry in list.Items.Cast<string>())
            {
                var text = new TextBlock { Text = entry, FontFamily = list.FontFamily, FontSize = list.FontSize };
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.True(text.DesiredSize.Width + 8 <= list.ActualWidth, $"'{entry}' in {list.Name}, {list.ActualWidth} wide");
            }
        if (Environment.GetEnvironmentVariable("LULLY_PICTURES") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        var picture = new RenderTargetBitmap((int)(frame.ActualWidth * 2), (int)(frame.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        picture.Render(frame);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
    }

    private static IEnumerable<DropList> Lists(DependencyObject under)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
        {
            var child = VisualTreeHelper.GetChild(under, i);
            if (child is DropList list) yield return list;
            else foreach (var inner in Lists(child)) yield return inner;
        }
    }

    private static void OnStaThread(Action body)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null)
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    foreach (string name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
                        app.Resources.MergedDictionaries.Add(new ResourceDictionary
                        {
                            Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute),
                        });
                }
                body();
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw new Xunit.Sdk.XunitException(error.ToString());
    }
}

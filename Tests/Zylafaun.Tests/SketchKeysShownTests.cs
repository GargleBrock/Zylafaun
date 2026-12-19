using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D487 fourth amendment (his words 2026-12-19): "In the first bar, show the key in gold; when the
/// keys carry over from the previous section, just show those in white rather than in gray, and show
/// ones where there's a change in gold." Every block of the Sketch shows its key.
/// </summary>
public class SketchKeysShownTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static SketchKeyShown Gold(string name) => new(name, Begins: true);
    private static SketchKeyShown White(string name) => new(name, Begins: false);

    private static SketchKeySignature Key(int letter, string mode) => new() { TonicLetter = letter, Mode = mode };

    /// <summary>File 01 with both sections divided: "Dorian section" (D Dorian) holding a first part
    /// that follows it (bars 1-3) and a G Mixolydian part (4-6); "Phrygian section" (E Phrygian)
    /// holding two parts that follow it (7-9, 10-12). Two voices.</summary>
    private static (Composition Score, FormSection Dorian, FormSection Phrygian) Divided()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 12) { Title = "Two sections" };
        var dorian = new FormSection
        {
            Label = "Dorian section", KeySignature = Key(1, "Dorian"),
            Subsections = { new FormSection { Label = "a" }, new FormSection { Label = "b", KeySignature = Key(4, "Mixolydian") } },
        };
        var phrygian = new FormSection
        {
            Label = "Phrygian section", KeySignature = Key(2, "Phrygian"),
            Subsections = { new FormSection { Label = "c" }, new FormSection { Label = "d" } },
        };
        score.SketchForm.Members.Add(dorian);
        score.SketchForm.Members.Add(phrygian);
        var leaves = dorian.Subsections.Concat(phrygian.Subsections).ToList();
        for (int i = 0; i < 12; i++) score.Measures[i].SketchLeafId = leaves[i / 3].Id;
        SketchKeyMirror.Reconcile(score);   // as at a composition's install
        return (score, dorian, phrygian);
    }

    private static int[] Voices(Composition score) =>
        score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToArray();

    private static void KeyInScore(Composition score, int channel, int atBar, int letter, string mode) =>
        Assert.NotNull(MarkerPlacement.PlaceMarker(score.Measures, (ulong)(atBar - 1) * W,
            new ZyKeySignature(IdiomSignature.FromKey(new KeySignature(letter, 0, mode), ModeAmbitus.Authentic)), channel));

    [Fact]
    public void TheFirstBarAndAChangeAreGold_AKeyCarriedOverIsWhite()
    {
        var (score, dorian, phrygian) = Divided();
        var shown = SketchKeyMirror.KeysShown(score, score.SketchForm);

        Assert.Equal(Gold("D Dorian"), shown.Composition);
        Assert.Equal(Gold("D Dorian"), shown.Members[dorian]);
        Assert.Equal(Gold("D Dorian"), shown.Members[dorian.Subsections[0]]);      // his report: this one showed none
        Assert.Equal(Gold("G Mixolydian"), shown.Members[dorian.Subsections[1]]);
        Assert.Equal(Gold("E Phrygian"), shown.Members[phrygian]);
        Assert.Equal(Gold("E Phrygian"), shown.Members[phrygian.Subsections[0]]);
        Assert.Equal(White("E Phrygian"), shown.Members[phrygian.Subsections[1]]);
    }

    [Fact]
    public void AKeyThatASectionSetsItself_IsWhiteWhenItWasAlreadyInForce()
    {
        var (score, _, phrygian) = Divided();
        phrygian.Subsections[1].KeySignature = Key(2, "Phrygian");   // set there, and no change
        Assert.Equal(White("E Phrygian"), SketchKeyMirror.KeysShown(score, score.SketchForm).Members[phrygian.Subsections[1]]);
    }

    [Fact]
    public void AKeyChangedInTheMiddleOfASection_DecidesTheNextSectionsColor()
    {
        // At bar 8, in the middle of part c (bars 7 to 9), the score
        // turns to A Aeolian on both voices; part d (bar 10) is then in A Aeolian, carried over.
        var (score, _, phrygian) = Divided();
        foreach (int v in Voices(score)) KeyInScore(score, v, 8, 5, "Aeolian");
        SketchKeyMirror.FromScore(score, out _);
        var shown = SketchKeyMirror.KeysShown(score, score.SketchForm);
        Assert.Equal(Gold("E Phrygian"), shown.Members[phrygian.Subsections[0]]);
        Assert.Equal(White("A Aeolian"), shown.Members[phrygian.Subsections[1]]);

        // Back to E Phrygian at bar 10: the same name as part c's, but it begins there.
        foreach (int v in Voices(score)) KeyInScore(score, v, 10, 2, "Phrygian");
        SketchKeyMirror.FromScore(score, out _);
        Assert.Equal(Gold("E Phrygian"), SketchKeyMirror.KeysShown(score, score.SketchForm).Members[phrygian.Subsections[1]]);
    }

    [Fact]
    public void VoicesThatDisagree_ShowNoKey_AndTheNextAgreedKeyBegins()
    {
        var (score, dorian, phrygian) = Divided();
        KeyInScore(score, Voices(score)[0], 4, 5, "Aeolian");   // the other voice stays in G Mixolydian
        SketchKeyMirror.FromScore(score, out _);
        var shown = SketchKeyMirror.KeysShown(score, score.SketchForm);
        Assert.False(shown.Members.ContainsKey(dorian.Subsections[1]));
        Assert.Equal(Gold("E Phrygian"), shown.Members[phrygian]);
    }

    [Fact]
    public void ASketchWithNoScore_ComparesEachPartWithTheOneBeforeIt()
    {
        var (score, dorian, phrygian) = Divided();
        var shown = SketchKeyMirror.KeysShown(null, score.SketchForm);
        Assert.Equal(Gold("D Dorian"), shown.Members[dorian.Subsections[0]]);
        Assert.Equal(Gold("G Mixolydian"), shown.Members[dorian.Subsections[1]]);
        Assert.Equal(Gold("E Phrygian"), shown.Members[phrygian]);
        Assert.Equal(White("E Phrygian"), shown.Members[phrygian.Subsections[1]]);
    }

    [Fact]
    public void APieceWithNoKeySet_ShowsCMajor_GoldOnce()
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
        var a = new FormSection { Label = "A" };
        var b = new FormSection { Label = "B" };
        score.SketchForm.Members.Add(a);
        score.SketchForm.Members.Add(b);
        score.Measures[0].SketchLeafId = a.Id;
        score.Measures[1].SketchLeafId = b.Id;
        SketchKeyMirror.Reconcile(score);
        var shown = SketchKeyMirror.KeysShown(score, score.SketchForm);
        Assert.Equal(Gold("C major"), shown.Members[a]);
        Assert.Equal(White("C major"), shown.Members[b]);
    }

    // ------------------------------------------------------------------ the blocks on the strip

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

    private static void Pump(int rounds = 12)
    {
        for (int i = 0; i < rounds; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static object? Call(object target, string method, params object?[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .Invoke(target, args);

    private static IEnumerable<DependencyObject> Inside(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var deeper in Inside(child)) yield return deeper;
        }
    }

    /// <summary>The key line drawn on a member's block, "E Phrygian white"; "none" when it has none.</summary>
    private static string Drawn(SketchView view, FormTimelineMember member)
    {
        var block = Inside(view).OfType<Border>().Single(b => ReferenceEquals(b.Tag, member));
        var run = Inside(block).OfType<TextBlock>().SelectMany(t => t.Inlines.OfType<Run>())
            .SingleOrDefault(r => SketchSignatures.KeyModes.Any(m => r.Text.EndsWith(" " + m.Display, StringComparison.OrdinalIgnoreCase)));
        if (run == null) return "none";
        var color = ((SolidColorBrush)run.Foreground).Color;
        return run.Text + (color == Colors.White ? " white" : color == Color.FromRgb(0xE0, 0xC8, 0x7A) ? " gold" : $" {color}");
    }

    [Fact]
    public void TheBlocksAreDrawnGoldAndWhite_AndFollowTheScore()
    {
        RunOnStaThread(() =>
        {
            var (score, dorian, phrygian) = Divided();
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
                view.SetComposition(score);
                Pump();
                Call(view, "OpenComposition");
                Pump();
                Assert.Equal("D Dorian gold", Drawn(view, dorian));
                Assert.Equal("E Phrygian gold", Drawn(view, phrygian));

                Call(view, "OpenContainer", dorian);
                Pump();
                Assert.Equal("D Dorian gold", Drawn(view, dorian.Subsections[0]));
                Assert.Equal("G Mixolydian gold", Drawn(view, dorian.Subsections[1]));

                Call(view, "CloseOpenedContainer");
                Pump();
                Call(view, "OpenContainer", phrygian);
                Pump();
                var (c, d) = (phrygian.Subsections[0], phrygian.Subsections[1]);
                Assert.Equal("E Phrygian gold", Drawn(view, c));
                Assert.Equal("E Phrygian white", Drawn(view, d));
                if (Environment.GetEnvironmentVariable("SKETCH_KEYS_PNG") is { Length: > 0 } png)
                    Save(window, png);

                // In the score, E Phrygian is left at bar 9 and comes back at bar 10. No section's own
                // key changes, so nothing but the comparison of what is shown can redraw part d.
                foreach (int v in Voices(score))
                {
                    KeyInScore(score, v, 9, 5, "Aeolian");
                    KeyInScore(score, v, 10, 2, "Phrygian");
                }
                Assert.False(SketchKeyMirror.FromScore(score, out _));
                view.RedrawIfKeysShownDiffer();
                Pump();
                Assert.Equal("E Phrygian gold", Drawn(view, c));
                Assert.Equal("E Phrygian gold", Drawn(view, d));
            }
            finally { window.Close(); }
        });
    }

    private static void Save(Window window, string png)
    {
        var image = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)window.ActualWidth * 2, (int)window.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
        image.Render((Visual)window.Content);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using var file = System.IO.File.Create(png);
        encoder.Save(file);
    }
}

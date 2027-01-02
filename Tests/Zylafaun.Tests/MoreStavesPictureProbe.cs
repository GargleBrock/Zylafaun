using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// Pictures of the windows with more than four staves, for a session to look at (ruling C209).
/// Nothing is written, and nothing checked, unless MORE_STAVES_PICTURES names a folder;
/// MORE_STAVES_FILE names the composition file shown (VoiceStaffNamesTests writes such files).
/// </summary>
[Collection(PianoRollWindowAloneCollection.Name)]
public class MoreStavesPictureProbe
{
    private static string? Folder => Environment.GetEnvironmentVariable("MORE_STAVES_PICTURES") is { Length: > 0 } f ? f : null;
    private static Composition Score() => CompositionFileService.Load(Environment.GetEnvironmentVariable("MORE_STAVES_FILE")!).Composition;

    private static void Save(FrameworkElement view, string name, double scale = 1.3)
    {
        Directory.CreateDirectory(Folder!);
        var picture = new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth * scale), (int)Math.Ceiling(view.ActualHeight * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            var whole = new Rect(0, 0, view.ActualWidth, view.ActualHeight);
            context.DrawRectangle(Brushes.Black, null, whole);
            context.DrawRectangle(new VisualBrush(view) { Stretch = Stretch.None }, null, whole);
        }
        picture.Render(drawing);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(Path.Combine(Folder!, name + ".png"));
        png.Save(file);
    }

    private static Window OffScreen(object content, double width, double height) => new()
    {
        Content = content, Left = -20000, Top = -20000, Width = width, Height = height,
        ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
    };

    [Fact]
    public void Notation()
    {
        if (Folder is null) return;
        NotationSpanLaneTests.RunOnStaThread(() =>
        {
            var vm = new PianoRollViewModel { Composition = Score() };
            var view = new NotationView();
            var host = (AlphaTabEngineHost)view.FindName("NotationHost");
            void Layout() { view.Measure(new Size(1200, 1150)); view.Arrange(new Rect(0, 0, 1200, 1150)); view.UpdateLayout(); }
            Layout();
            view.LoadFromPianoRoll(vm);
            NotationSpanLaneTests.PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000);
            NotationSpanLaneTests.PumpUntil(() => { Layout(); return false; }, 1500);
            Save(view, "notation");
            view.Shutdown();
        });
    }

    [Fact]
    public void Sketch()
    {
        if (Folder is null) return;
        NotationSpanLaneTests.RunOnStaThread(() =>
        {
            int count = Score().GetSurfaceChannelsByScoreOrder().Count();
            var score = new Composition(surfaceChannelCount: 0, initialMeasureCount: 12) { Title = $"{count} staves" };
            int midi = 1;
            foreach (string name in VoiceStaffNames.For(count))
            {
                var entry = score.ChannelResources.Add(new ChannelResource { Name = name, ClefType = Zylafaun.Models.Theory.ClefType.TrebleG, MidiChannel = midi++ });
                score.SketchForm.ChannelInstantiations.Add(entry.Id);
            }
            score.SyncSurfaceChannelsToInstantiations();
            var view = new SketchView();
            var window = OffScreen(view, 1400, 900);
            window.Show();
            try
            {
                view.SetComposition(score);
                NotationSpanLaneTests.PumpUntil(() => false, 700);
                Save(view, "sketch-composition");
                typeof(SketchView).GetMethod("OpenComposition", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(view, null);
                NotationSpanLaneTests.PumpUntil(() => false, 700);
                Save(view, "sketch-sections");
                if (view.FindName("ChannelBar") is Zylafaun.Views.Controls.DropdownBar bar)
                {
                    bar.IsOpen = true;
                    NotationSpanLaneTests.PumpUntil(() => false, 900);
                    Save(view, "sketch-channels");
                }
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void StyleLibraryWithFiguresForFiveAndSixVoices()
    {
        if (Folder is null) return;
        NotationSpanLaneTests.RunOnStaThread(() =>
        {
            var window = new Zylafaun.Views.Dialogs.StyleLibraryWindow(new Zylafaun.Services.Styles.StyleLibrary())
            {
                Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                window.ShowStyle(Zylafaun.Services.Styles.StyleLibrary.Palestrina);
                NotationSpanLaneTests.PumpUntil(() => false, 400);
                // Ruling C224: a value's figures for five and for six voices stand directly under it.
                window.OpenGroup("CadenceProfile");
                NotationSpanLaneTests.PumpUntil(() => false, 400);
                window.OpenSection("CadenceProfile", "Full cadences inside a piece");
                NotationSpanLaneTests.PumpUntil(() => false, 700);
                Save((FrameworkElement)window.Content, "style-library", 1.6);
                window.OpenGroup("VoiceRangeProfile");
                NotationSpanLaneTests.PumpUntil(() => false, 400);
                window.OpenSection("VoiceRangeProfile", "Each voice by its place from the top");
                NotationSpanLaneTests.PumpUntil(() => false, 700);
                Save((FrameworkElement)window.Content, "style-library-ranges", 1.6);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void ChordAtCursor()
    {
        if (Folder is null) return;
        NotationSpanLaneTests.RunOnStaThread(() =>
        {
            var score = Score();
            var window = new CursorChordWindow { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
            window.Show();
            try
            {
                window.ShowChordAt(score, score.Measures[Math.Min(5, score.Measures.Count - 1)].StartTime);
                NotationSpanLaneTests.PumpUntil(() => false, 500);
                Save((FrameworkElement)window.Content, "chord", 2);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void Navigator()
    {
        if (Folder is null) return;
        NotationSpanLaneTests.RunOnStaThread(() =>
        {
            var score = Score();
            if (score.GenerativeTree is not { } root) return;
            var navigator = new DeepStructureControl();
            var window = OffScreen(navigator, 1500, 1000);
            window.Show();
            try
            {
                NotationSpanLaneTests.PumpUntil(() => false, 300);
                navigator.ScoreOfTree = shown => ReferenceEquals(shown, score.GenerativeTree) ? score : null;
                navigator.TreeRoot = new CompositionFormTreeRoot(score.Title, root);
                NotationSpanLaneTests.PumpUntil(() => false, 2500);
                Save(navigator, "navigator");
                File.WriteAllLines(Path.Combine(Folder!, "navigator.txt"), Names(root, 0));
            }
            finally { window.Close(); }
        });
        static System.Collections.Generic.IEnumerable<string> Names(DeepStructureNode node, int depth) =>
            depth > 3 ? Array.Empty<string>() : new[] { new string(' ', 2 * depth) + node.Name }.Concat(node.Children.SelectMany(c => Names(c, depth + 1)));
    }
}

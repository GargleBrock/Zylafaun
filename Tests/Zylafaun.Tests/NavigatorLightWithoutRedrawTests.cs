using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D509 second amendment (2026-12-23, after "The scrolling has gotten jerky"): the highlight that
/// follows the notes changes the drawn tree's colours and does not draw the tree again. Each test
/// lights a node that way, writes down everything drawn, has the tree drawn again in full, and
/// holds the two against each other.
/// </summary>
public class NavigatorLightWithoutRedrawTests
{
    private static long W => (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static IReadOnlyList<VoiceEvent> Notes(long start, params int[] pitches)
        => pitches.Select((p, i) => new VoiceEvent(start + i * W, W, p)).ToList();

    /// <summary>12 bars in three sections; the Alto is silent in the second and enters late in the
    /// others, so following it leads to the Soprano and back.</summary>
    private static DeepStructureNode CutPiece() => TwoSidedTreeBuilder.Build(
        new MelodyAsset { Bars = ImmutableArray<ChannelBar>.Empty, BarKind = SurfaceBarKind.Metric, ChannelKey = 0, ResourceNameId = "A chant", TotalChronons = (ulong)(12 * W) },
        new List<(string, IReadOnlyList<IReadOnlyList<VoiceEvent>>)>
        {
            ("Soprano", new[] { Notes(0, 72, 74, 76, 74), Notes(4 * W, 72, 71), Notes(6 * W, 72, 74, 76, 77, 76, 74) }),
            ("Alto", new[] { Notes(W, 65, 67, 69), Notes(7 * W, 65, 67, 69, 67, 65) }),
        },
        (ulong)(12 * W),
        cantusSections: new List<(ulong Start, ulong End)> { (0, (ulong)(4 * W)), ((ulong)(4 * W), (ulong)(6 * W)), ((ulong)(6 * W), (ulong)(12 * W)) });

    private static void WithNavigator(INavigableTreeRoot tree, Action<DeepStructureControl> check) => RunOnStaThread(() =>
    {
        EnsureApplicationResources();
        var navigator = new DeepStructureControl();
        var window = new Window
        {
            Left = -4000, Top = -4000, Width = 1100, Height = 650,
            ShowActivated = false, ShowInTaskbar = false, Content = navigator
        };
        window.Show();
        try { Pump(); navigator.TreeRoot = tree; Pump(); check(navigator); }
        finally { window.Close(); }
    });

    /// <summary>What is drawn now, against what a full drawing of the same selection draws.</summary>
    private static void AssertLooksAsDrawnAgain(DeepStructureControl navigator, string when)
    {
        var lit = navigator.DescribeDrawing().ToList();
        int before = navigator.FullDrawings;
        navigator.SelectNode(navigator.HighlightedNode!, moveCamera: false);
        Assert.Equal(before + 1, navigator.FullDrawings);
        var drawn = navigator.DescribeDrawing().ToList();
        Assert.True(lit.SequenceEqual(drawn), when + ":\nonly by colours:\n" + string.Join("\n", lit.Except(drawn).Take(12))
            + "\nonly drawn again:\n" + string.Join("\n", drawn.Except(lit).Take(12)) + $"\n{lit.Count} and {drawn.Count} lines");
    }

    [Theory]
    [InlineData(0.6)]
    [InlineData(0.0)]
    public void Following_the_notes_looks_as_the_tree_drawn_again_and_draws_nothing_again(double transparency)
    {
        WithNavigator(new CompositionFormTreeRoot("Cut piece", CutPiece()), navigator =>
        {
            typeof(DeepStructureControl).GetField("_transparencyLevel", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(navigator, transparency);
            Assert.True(navigator.SelectLeafAtTime(0, "Soprano"));
            navigator.SelectNode(navigator.HighlightedNode!, moveCamera: false);
            var voices = new HashSet<int>();
            var sections = new HashSet<DeepStructureNode>();

            // In the Soprano, then in the Alto, forward and back again: within a phrase, to a
            // phrase on another section, and from voice to voice where the Alto rests.
            foreach (string voice in new[] { "Soprano", "Alto" })
                foreach (long bar in Enumerable.Range(0, 12).Concat(Enumerable.Range(0, 12).Reverse()))
                {
                    int drawings = navigator.FullDrawings;
                    Assert.True(navigator.SelectLeafAtTime((ulong)(bar * W), voice));
                    Pump();
                    Assert.Equal(drawings, navigator.FullDrawings);
                    voices.Add(navigator.HighlightedNode!.BranchIndex);
                    sections.UnionWith(navigator.PathToRootNodes);
                    AssertLooksAsDrawnAgain(navigator, $"{voice}, bar {bar + 1}");
                }
            Assert.Equal(2, voices.Count);
            Assert.True(sections.Count >= 8);   // the root, the Cantus, three sections, phrases of both voices
        });
    }

    /// <summary>Many moves in a row, with no full drawing between them to put a slip right.</summary>
    [Fact]
    public void Many_moves_in_a_row_leave_the_tree_as_a_full_drawing_would()
    {
        WithNavigator(new CompositionFormTreeRoot("Cut piece", CutPiece()), navigator =>
        {
            Assert.True(navigator.SelectLeafAtTime(0, "Soprano"));
            var random = new Random(269);
            int drawings = navigator.FullDrawings;
            for (int i = 0; i < 300; i++)
                navigator.SelectLeafAtTime((ulong)(random.Next(0, 12) * W), random.Next(2) == 0 ? "Soprano" : "Alto");
            Assert.Equal(drawings, navigator.FullDrawings);
            AssertLooksAsDrawnAgain(navigator, "after 300 moves");
        });
    }

    [Fact]
    public void After_a_cleared_selection_and_inside_an_isolated_branch_the_highlight_looks_as_drawn_again()
    {
        WithNavigator(new CompositionFormTreeRoot("Cut piece", CutPiece()), navigator =>
        {
            Assert.True(navigator.SelectLeafAtTime(0, "Soprano"));
            navigator.ClearSelection();     // a drag of the cursor does this
            Assert.True(navigator.SelectLeafAtTime((ulong)(5 * W), "Soprano"));
            AssertLooksAsDrawnAgain(navigator, "after a cleared selection");

            navigator.IsolateNode(navigator.HighlightedNode!.Parent);
            foreach (long bar in new long[] { 4, 5, 8, 1, 5 })
                foreach (string voice in new[] { "Soprano", "Alto" })
                {
                    Assert.True(navigator.SelectLeafAtTime((ulong)(bar * W), voice));
                    AssertLooksAsDrawnAgain(navigator, $"isolated, {voice}, bar {bar + 1}");
                }
        });
    }

    // A chant's words: boxes, not spheres, and in a long chant narrower than the ten pixels a
    // selected node is widened to, the narrowest under one pixel.
    private sealed class LongChant : INavigableTreeRoot
    {
        public readonly List<DeepStructureNode> Words = new();
        public LongChant(int phrases, int wordsInPhrase)
        {
            RootNode = new DeepStructureNode { Name = "Chant", Length = (ulong)(phrases * wordsInPhrase * 100), DepthFromRoot = 0 };
            for (int p = 0; p < phrases; p++)
            {
                var phrase = new DeepStructureNode { Name = $"Phrase {p + 1}", Offset = (ulong)(p * wordsInPhrase * 100), Length = (ulong)(wordsInPhrase * 100), DepthFromRoot = 1 };
                for (int w = 0; w < wordsInPhrase; w++)
                {
                    var word = new DeepStructureNode { Name = $"w{p + 1}.{w + 1}", Offset = (ulong)(w * 100), Length = 100, DepthFromRoot = 2, IsSurface = true };
                    phrase.Children.Add(word);
                    Words.Add(word);
                }
                RootNode.Children.Add(phrase);
            }
            RootNode.BuildNavigationLinks();
        }
        public string DisplayName => "Long chant";
        public DeepStructureNode RootNode { get; }
        public NavigableRootKind RootKind => default;
        public void RecalculateDeepStructureDistances() { }
    }

    [Theory]
    [InlineData(4, 6)]       // wide words
    [InlineData(10, 25)]     // narrower than ten pixels
    [InlineData(20, 80)]     // narrower than one
    public void A_chants_words_are_followed_without_a_full_drawing_however_narrow(int phrases, int wordsInPhrase)
    {
        var chant = new LongChant(phrases, wordsInPhrase);
        WithNavigator(chant, navigator =>
        {
            // The first word squares the view up to the tree; the glide ends before anything is compared.
            navigator.SelectNode(chant.Words[0]);
            UntilTheCameraRests(navigator);
            navigator.SelectNode(chant.Words[0], moveCamera: false);
            int drawings = navigator.FullDrawings;
            foreach (int i in new[] { 1, 2, 3, wordsInPhrase, wordsInPhrase + 1, chant.Words.Count - 1, 0 })
            {
                navigator.SelectNode(chant.Words[i]);
                Assert.Equal(drawings, navigator.FullDrawings);
            }
            AssertLooksAsDrawnAgain(navigator, $"{phrases} phrases of {wordsInPhrase} words");
        });
    }

    [Fact]
    public void A_tree_changed_since_it_was_drawn_or_seen_from_another_distance_is_drawn_again()
    {
        var chant = new LongChant(4, 6);
        WithNavigator(chant, navigator =>
        {
            navigator.SelectNode(chant.Words[0]);
            UntilTheCameraRests(navigator);
            int drawings = navigator.FullDrawings;
            chant.Words[3].Name = "renamed";
            navigator.SelectNode(chant.Words[1]);
            Assert.Equal(drawings + 1, navigator.FullDrawings);

            var camera = (System.Windows.Media.Media3D.PerspectiveCamera)navigator.viewport.Camera;
            camera.Position += camera.LookDirection * 0.3;
            navigator.SelectNode(chant.Words[2]);
            Assert.Equal(drawings + 2, navigator.FullDrawings);
            navigator.SelectNode(chant.Words[3]);
            Assert.Equal(drawings + 2, navigator.FullDrawings);
            AssertLooksAsDrawnAgain(navigator, "after the camera came nearer");
        });
    }

    // ── the window's surroundings, as in the other Navigator tests ──
    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
            });
    }

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            try { body(); }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void UntilTheCameraRests(DeepStructureControl navigator)
    {
        System.Windows.Media.Media3D.Point3D Eye() => ((System.Windows.Media.Media3D.PerspectiveCamera)navigator.viewport.Camera).Position;
        var limit = DateTime.UtcNow.AddSeconds(20);
        var since = DateTime.UtcNow;
        var last = Eye();
        while (DateTime.UtcNow - since < System.TimeSpan.FromMilliseconds(700))
        {
            Assert.True(DateTime.UtcNow < limit, "the camera never came to rest");
            Pump();
            Thread.Sleep(5);
            if ((Eye() - last).Length > 1e-9) { last = Eye(); since = DateTime.UtcNow; }
        }
    }

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }
}

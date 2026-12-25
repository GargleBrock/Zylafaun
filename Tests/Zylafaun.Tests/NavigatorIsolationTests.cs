using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D492: Alt+click on a Navigator node isolates it and every node above it in its
    /// branch; the rest of the tree goes partly transparent and takes no clicks.
    /// </summary>
    public class NavigatorIsolationTests
    {
        // root ── A ── A1, A2
        //      └─ B ── B1, B2      (children drawn ABOVE their parent)
        private sealed class SmallTree : INavigableTreeRoot
        {
            public DeepStructureNode Root, A, A1, A2, B, B1, B2;

            public SmallTree()
            {
                static DeepStructureNode Node(string name, ulong offset, ulong length, int depth, params DeepStructureNode[] children)
                {
                    var n = new DeepStructureNode { Name = name, Offset = offset, Length = length, DepthFromRoot = depth, IsSurface = children.Length == 0 };
                    n.Children.AddRange(children);
                    return n;
                }
                A1 = Node("A1", 0, 960, 2); A2 = Node("A2", 960, 960, 2);
                B1 = Node("B1", 0, 960, 2); B2 = Node("B2", 960, 960, 2);
                A = Node("A", 0, 1920, 1, A1, A2);
                B = Node("B", 1920, 1920, 1, B1, B2);
                Root = Node("Root", 0, 3840, 0, A, B);
                Root.BuildNavigationLinks();
            }

            public string DisplayName => "Small tree";
            public DeepStructureNode RootNode => Root;
            public NavigableRootKind RootKind => default;
            public void RecalculateDeepStructureDistances() { }
        }

        // Two voices as lateral branches, as in a counterpoint tree:
        // root ─┬─ given side (branch −1) ── phrase G ── G1, G2
        //       └─ free voice (branch +1) ── phrase F ── F1, F2
        private sealed class TwoVoiceTree : INavigableTreeRoot
        {
            public DeepStructureNode Root, Given, PhraseG, G1, G2, Free, PhraseF, F1, F2;

            public TwoVoiceTree()
            {
                static DeepStructureNode Node(string name, ulong offset, ulong length, int depth, int branch, params DeepStructureNode[] children)
                {
                    var n = new DeepStructureNode { Name = name, Offset = offset, Length = length, DepthFromRoot = depth, BranchIndex = branch, IsSurface = children.Length == 0 };
                    n.Children.AddRange(children);
                    return n;
                }
                G1 = Node("G1", 0, 1920, 3, -1); G2 = Node("G2", 1920, 1920, 3, -1);
                F1 = Node("F1", 0, 1920, 3, 1); F2 = Node("F2", 1920, 1920, 3, 1);
                PhraseG = Node("Phrase G", 0, 3840, 2, -1, G1, G2);
                PhraseF = Node("Phrase F", 0, 3840, 2, 1, F1, F2);
                Given = Node("Given", 0, 3840, 1, -1, PhraseG);
                Free = Node("Free", 0, 3840, 1, 1, PhraseF);
                Root = Node("Root", 0, 3840, 0, 0, Given, Free);
                Root.BuildNavigationLinks();
            }

            public string DisplayName => "Two voices";
            public DeepStructureNode RootNode => Root;
            public NavigableRootKind RootKind => default;
            public void RecalculateDeepStructureDistances() { }
        }

        /// <summary>
        /// His trial of 2026-11-11: with a node of one voice selected, Alt+click on a phrase
        /// of the other voice left the phrase yellow with no label and its notes above it
        /// as one dark grey bar with no labels — the redraw ran before the selection moved,
        /// so it drew the clicked voice as the unfocused one (D492 first amendment).
        /// </summary>
        [Fact]
        public void Alt_click_in_the_other_voice_keeps_the_labels_of_the_node_and_the_notes_above_it()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var tree = new TwoVoiceTree();
                var navigator = new DeepStructureControl();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.TreeRoot = tree;
                    Pump();

                    navigator.ClickNode(tree.PhraseG, multi: false, isolate: false);
                    Pump();
                    navigator.ClickNode(tree.PhraseF, multi: false, isolate: true);
                    Pump();

                    Assert.Same(tree.PhraseF, navigator.IsolatedNode);
                    var boxes = navigator.RenderedBoxes().ToDictionary(b => b.Node);
                    foreach (var shown in new[] { tree.PhraseF, tree.F1, tree.F2 })
                    {
                        Assert.Equal(255, boxes[shown].Color.A);
                        Assert.True(boxes[shown].LabelOpacity == 1.0, $"{shown.Name} label: {boxes[shown].LabelOpacity?.ToString() ?? "none"}");
                    }
                    Assert.Equal(DeepStructureControl.HighlightColor, boxes[tree.PhraseF].Color);
                    WritePictureWhenAsked(navigator, "two-voices");
                }
                finally
                {
                    window.Close();
                }
            });
        }

        [Fact]
        public void A_branch_is_the_node_and_everything_above_it()
        {
            var tree = new SmallTree();
            Assert.Equal(new[] { tree.A, tree.A1, tree.A2 }, tree.A.SelfAndDescendants());
            Assert.Equal(new[] { tree.B2 }, tree.B2.SelfAndDescendants());
            Assert.Equal(7, tree.Root.SelfAndDescendants().Count());
        }

        [Fact]
        public void Isolating_a_node_fades_the_rest_and_lets_no_click_reach_it()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var tree = new SmallTree();
                var navigator = new DeepStructureControl();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.TreeRoot = tree;
                    Pump();

                    // Before: every box solid, and clicks reach both branches.
                    Assert.All(navigator.RenderedBoxes(), b => Assert.Equal(255, b.Color.A));
                    var reachable = ReachableNodes(navigator);
                    Assert.Contains(tree.A, reachable);
                    Assert.Contains(tree.B, reachable);

                    navigator.IsolateNode(tree.A);
                    Pump();

                    var isolated = new HashSet<DeepStructureNode> { tree.A, tree.A1, tree.A2 };
                    byte faded = (byte)Math.Round(255 * DeepStructureControl.IsolationFadeOpacity);
                    foreach (var box in navigator.RenderedBoxes())
                    {
                        if (isolated.Contains(box.Node))
                        {
                            Assert.Equal(255, box.Color.A);
                            Assert.False(box.InTranslucentLayer, box.Node.Name);
                        }
                        else
                        {
                            Assert.Equal(faded, box.Color.A);
                            Assert.True(box.InTranslucentLayer, box.Node.Name);
                        }
                    }

                    reachable = ReachableNodes(navigator);
                    Assert.Contains(tree.A, reachable);
                    Assert.True(reachable.IsSubsetOf(isolated), string.Join(", ", reachable.Select(n => n.Name)));
                    WritePictureWhenAsked(navigator, "isolated");

                    // The second Alt+click on the isolated node shows the whole tree again.
                    navigator.ApplyIsolationClick(tree.A);
                    Pump();
                    Assert.Null(navigator.IsolatedNode);
                    Assert.All(navigator.RenderedBoxes(), b => Assert.Equal(255, b.Color.A));
                    Assert.Contains(tree.B, ReachableNodes(navigator));
                }
                finally
                {
                    window.Close();
                }
            });
        }

        [Fact]
        public void Alt_click_on_empty_space_ends_isolation_and_on_another_shown_node_moves_it()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var tree = new SmallTree();
                var navigator = new DeepStructureControl();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.TreeRoot = tree;
                    Pump();

                    navigator.ApplyIsolationClick(tree.A);
                    Assert.Same(tree.A, navigator.IsolatedNode);
                    navigator.ApplyIsolationClick(tree.A2);
                    Assert.Same(tree.A2, navigator.IsolatedNode);
                    navigator.ApplyIsolationClick(null);
                    Assert.Null(navigator.IsolatedNode);

                    // Another tree in the Navigator ends it as well.
                    navigator.ApplyIsolationClick(tree.B);
                    navigator.TreeRoot = new SmallTree();
                    Pump();
                    Assert.Null(navigator.IsolatedNode);
                }
                finally
                {
                    window.Close();
                }
            });
        }

        // Not a check: with ZZ_NAVIGATOR_PNG set to a folder, writes what the Navigator shows.
        private static void WritePictureWhenAsked(FrameworkElement view, string name)
        {
            if (Environment.GetEnvironmentVariable("ZZ_NAVIGATOR_PNG") is not { Length: > 0 } folder) return;
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)view.ActualWidth, (int)view.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(view);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var file = System.IO.File.Create(System.IO.Path.Combine(folder, $"navigator-{name}.png"));
            encoder.Save(file);
        }

        /// <summary>
        /// D492 second and third amendments: Escape, or the face-on view (the ⌖ button),
        /// shows the WHOLE tree again — every voice at full strength with its labels — which
        /// means ending the branch focus a selection gives as well as the isolation. His
        /// trial of the second amendment, on a counterpoint tree, ended the isolation but
        /// kept the Alt+clicked node selected, so the other voices stayed faded and
        /// unlabelled: "neither action restores the tree".
        /// </summary>
        [Theory]
        [InlineData("Escape")]
        [InlineData("FaceOnView")]
        public void Escape_and_the_face_on_view_show_the_whole_tree_again(string action)
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var tree = new TwoVoiceTree();
                var navigator = new DeepStructureControl();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.TreeRoot = tree;
                    Pump();

                    navigator.ClickNode(tree.PhraseF, multi: false, isolate: true);
                    Pump();
                    Assert.Same(tree.PhraseF, navigator.IsolatedNode);

                    if (action == "Escape")
                    {
                        var escape = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                            PresentationSource.FromVisual(navigator), 0, System.Windows.Input.Key.Escape)
                        { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent };
                        navigator.RaiseEvent(escape);
                        Assert.True(escape.Handled);
                    }
                    else
                    {
                        navigator.btnFaceOrtho.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    }
                    Pump();

                    Assert.Null(navigator.IsolatedNode);
                    foreach (var box in navigator.RenderedBoxes())
                    {
                        Assert.True(box.Color.A == 255, $"{box.Node.Name} alpha {box.Color.A}");
                        Assert.NotEqual(DeepStructureControl.HighlightColor, box.Color);
                        Assert.True(box.LabelOpacity == 1.0, $"{box.Node.Name} label: {box.LabelOpacity?.ToString() ?? "none"}");
                    }
                }
                finally
                {
                    window.Close();
                }
            });
        }

        // Every node a click lands on, sampled every 6 px across the viewport.
        private static HashSet<DeepStructureNode> ReachableNodes(DeepStructureControl navigator)
        {
            var hit = new HashSet<DeepStructureNode>();
            for (double x = 0; x < navigator.viewport.ActualWidth; x += 6)
                for (double y = 0; y < navigator.viewport.ActualHeight; y += 6)
                    if (navigator.HitTestNodeOrLabel(new Point(x, y)) is { } node)
                        hit.Add(node);
            return hit;
        }

        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
        }

        /// <summary>
        /// D509: on a composition's own generative tree the highlighted leaf is found by time
        /// and voice — the leaf whose span holds the time, in the branch that carries the
        /// voice's name; with no voice named, in the voice last followed.
        /// </summary>
        [Fact]
        public void On_a_compositions_own_tree_the_highlight_goes_to_the_leaf_at_a_time_in_the_named_voice()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var tree = new TwoVoiceTree();
                var navigator = new DeepStructureControl();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.TreeRoot = new CompositionFormTreeRoot("Two voices", tree.Root);
                    Pump();

                    Assert.True(navigator.SelectLeafAtTime(2000, "Free"));
                    Assert.Same(tree.F2, navigator.HighlightedNode);
                    // No voice named: it stays in the voice last followed.
                    Assert.True(navigator.SelectLeafAtTime(100, null));
                    Assert.Same(tree.F1, navigator.HighlightedNode);
                    Assert.True(navigator.SelectLeafAtTime(100, "Given"));
                    Assert.Same(tree.G1, navigator.HighlightedNode);
                    // Past the end of the piece no leaf holds the time; the highlight stays.
                    Assert.False(navigator.SelectLeafAtTime(9000, "Given"));
                    Assert.Same(tree.G1, navigator.HighlightedNode);

                    // A tree of another kind is not followed this way.
                    navigator.TreeRoot = tree;
                    Pump();
                    Assert.False(navigator.SelectLeafAtTime(100, "Given"));
                }
                finally { window.Close(); }
            });
        }

        /// <summary>
        /// D507 first amendment: a lateral branch of the root stands two levels above the
        /// root, the level between them empty, so the root's edges are long enough to see.
        /// </summary>
        [Fact]
        public void The_roots_lateral_branches_stand_two_levels_above_it()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var tree = new TwoVoiceTree();
                var navigator = new DeepStructureControl();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.TreeRoot = tree;
                    Pump();

                    var boxes = navigator.RenderedBoxes().ToDictionary(b => b.Node, b => b.Bounds);
                    double rootToVoice = boxes[tree.Given].Y - boxes[tree.Root].Y;
                    double voiceToPhrase = boxes[tree.PhraseG].Y - boxes[tree.Given].Y;
                    Assert.True(voiceToPhrase > 0);
                    Assert.True(rootToVoice >= 1.9 * voiceToPhrase, $"root to voice {rootToVoice}, voice to phrase {voiceToPhrase}");
                    // The two voices stand on one level.
                    Assert.Equal(boxes[tree.Given].Y, boxes[tree.Free].Y, 6);

                    // D507 second amendment: the rule is the root's — ordinary children of
                    // the root (as the Sketch's divisions are) stand two levels above it too.
                    var small = new SmallTree();
                    navigator.TreeRoot = small;
                    Pump();
                    var smallBoxes = navigator.RenderedBoxes().ToDictionary(b => b.Node, b => b.Bounds);
                    double rootToA = smallBoxes[small.A].Y - smallBoxes[small.Root].Y;
                    double aToA1 = smallBoxes[small.A1].Y - smallBoxes[small.A].Y;
                    Assert.True(aToA1 > 0);
                    Assert.True(rootToA >= 1.9 * aToA1, $"root to A {rootToA}, A to A1 {aToA1}");
                }
                finally { window.Close(); }
            });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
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
}

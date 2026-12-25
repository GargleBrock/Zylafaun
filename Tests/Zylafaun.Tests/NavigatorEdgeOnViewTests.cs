using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D19 third amendment (his report 2026-12-20: "When I put it in edge mode ... And then
    /// rotate that view, the scroll wheel no longer zooms"): the wheel does nothing in the
    /// edge-on view itself (second amendment), and works again once the view is rotated.
    /// </summary>
    public class NavigatorEdgeOnViewTests
    {
        // root ─┬─ given side (branch −1) ── phrases G1, G2 …
        //       └─ free voice (branch +1) ── phrases F1, F2 …
        private sealed class TwoVoiceTree : INavigableTreeRoot
        {
            public DeepStructureNode Root;

            public TwoVoiceTree(int phrasesInAVoice)
            {
                static DeepStructureNode Node(string name, ulong offset, ulong length, int depth, int branch, params DeepStructureNode[] children)
                {
                    var n = new DeepStructureNode { Name = name, Offset = offset, Length = length, DepthFromRoot = depth, BranchIndex = branch, IsSurface = children.Length == 0 };
                    n.Children.AddRange(children);
                    return n;
                }
                const ulong length = 3840;
                ulong phrase = length / (ulong)phrasesInAVoice;
                DeepStructureNode[] Phrases(string letter, int branch) => Enumerable.Range(0, phrasesInAVoice)
                    .Select(i => Node($"{letter}{i + 1}", (ulong)i * phrase, phrase, 2, branch)).ToArray();
                var given = Node("Given", 0, length, 1, -1, Phrases("G", -1));
                var free = Node("Free", 0, length, 1, 1, Phrases("F", 1));
                Root = Node("Root", 0, length, 0, 0, given, free);
                Root.BuildNavigationLinks();
            }

            public string DisplayName => "Two voices";
            public DeepStructureNode RootNode => Root;
            public NavigableRootKind RootKind => default;
            public void RecalculateDeepStructureDistances() { }
        }

        [Fact]
        public void The_wheel_works_again_once_the_edge_on_view_is_rotated()
        {
            InNavigator(navigator =>
            {
                GoEdgeOn(navigator);

                // In the edge-on view itself the wheel moves nothing.
                var edgeOn = (OrthographicCamera)navigator.viewport.Camera;
                var (restingPlace, restingLook) = (edgeOn.Position, edgeOn.LookDirection);
                var emptyCorner = new Point(5, 5);
                navigator.TurnWheelAt(emptyCorner, 120);
                Assert.Same(edgeOn, navigator.viewport.Camera);
                Assert.Equal(restingPlace, edgeOn.Position);
                WritePictureWhenAsked(navigator, "edge-on");

                // Rotating leaves it without moving the camera: a drag of no length shows that.
                navigator.RotateViewBy(0, 0);
                var rotated = Assert.IsType<PerspectiveCamera>(navigator.viewport.Camera);
                Assert.True((rotated.Position - restingPlace).Length < 1e-9);
                Assert.True(Vector3D.AngleBetween(restingLook, rotated.LookDirection) < 1e-9);
                WritePictureWhenAsked(navigator, "left-edge-on");

                navigator.RotateViewBy(120, 40);
                Assert.Same(rotated, navigator.viewport.Camera);
                WritePictureWhenAsked(navigator, "rotated");

                // The wheel now carries the camera along the way it looks, in and out.
                foreach (int notch in new[] { 120, -120 })
                {
                    var before = rotated.Position;
                    var look = rotated.LookDirection; look.Normalize();
                    navigator.TurnWheelAt(emptyCorner, notch);
                    double travelled = Vector3D.DotProduct(rotated.Position - before, look);
                    Assert.True(Math.Sign(travelled) == Math.Sign(notch) && Math.Abs(travelled) > 0.1, $"notch {notch}: {travelled}");
                }
                for (int i = 0; i < 5; i++) navigator.TurnWheelAt(emptyCorner, 120);
                WritePictureWhenAsked(navigator, "rotated-and-nearer");

                // The edge-on view's button brings the edge-on view back, the wheel still again.
                GoEdgeOn(navigator);
                var again = (OrthographicCamera)navigator.viewport.Camera;
                Assert.True((again.Position - restingPlace).Length < 1e-6, $"{again.Position} against {restingPlace}");
                navigator.TurnWheelAt(emptyCorner, 120);
                Assert.True((again.Position - restingPlace).Length < 1e-6);
            });
        }

        /// <summary>
        /// D19 fourth amendment (his report 2026-12-21: a click on a section only opened its menu,
        /// which "should only show up on a right-click", and a double-click "should focus it in the
        /// center of the screen"): the mouse buttons do the same in every view.
        /// </summary>
        [Theory]
        [InlineData("face-on")]
        [InlineData("edge-on")]
        [InlineData("turned out of edge-on")]
        public void Clicks_do_the_same_in_every_view(string view)
        {
            InNavigator(navigator =>
            {
                if (view != "face-on") GoEdgeOn(navigator);
                if (view == "turned out of edge-on") navigator.RotateViewBy(160, 40);
                Pump();
                WritePictureWhenAsked(navigator, "clicks " + view);

                // A node away from the middle of the view with nothing in front of it.
                var node = navigator.RenderedBoxes().Select(b => b.Node).First(n =>
                    ReferenceEquals(navigator.HitTestNodeOrLabel(OnScreen(navigator, n)), n) && FromTheMiddle(navigator, n) > 40);
                var place = OnScreen(navigator, node);
                var before = (ProjectionCamera)navigator.viewport.Camera.Clone();

                navigator.LeftClickAt(place);
                Assert.Same(node, navigator.HighlightedNode);
                Assert.Equal(DeepStructureControl.HighlightColor, navigator.RenderedBoxes().Single(b => ReferenceEquals(b.Node, node)).Color);
                Assert.Null(navigator.LastNodeMenu);

                var arrival = navigator.DoubleClickNode(node);
                PumpUntil(() => arrival.IsCompleted);
                arrival.GetAwaiter().GetResult();
                Assert.Null(navigator.LastNodeMenu);
                Assert.True(FromTheMiddle(navigator, node) < 1.0, $"{FromTheMiddle(navigator, node)} pixels from the middle");
                Assert.Equal(view == "edge-on", navigator.viewport.Camera is OrthographicCamera);
                WritePictureWhenAsked(navigator, "double-clicked " + view);

                // A click on empty space goes back: to the same view, or, from a turned one, to
                // where the first click was turning it, facing the tree from as far away.
                if (view != "edge-on")
                {
                    Point3D Middle() { var b = navigator.RenderedBoxes().Single(x => ReferenceEquals(x.Node, node)).Bounds; return new Point3D(b.X + b.SizeX / 2, b.Y + b.SizeY / 2, b.Z + b.SizeZ / 2); }
                    double distance = (before.Position - Middle()).Length;
                    var emptyCorner = new Point(5, 5);
                    Assert.Null(navigator.HitTestNodeOrLabel(emptyCorner));
                    navigator.LeftClickAt(emptyCorner);
                    Assert.Null(navigator.HighlightedNode);
                    var camera = (PerspectiveCamera)navigator.viewport.Camera;
                    PumpUntil(() => Math.Abs((camera.Position - Middle()).Length - distance) < 1e-6);
                    if (view == "face-on") Assert.True((camera.Position - before.Position).Length < 1e-6);
                    else Assert.True(Vector3D.AngleBetween(camera.LookDirection, new Vector3D(0, 0, -1)) < 1e-6);
                    WritePictureWhenAsked(navigator, "gone back " + view);
                }

                // Last, and never waited for: the menu would open on the screen.
                Assert.True(navigator.RightClickAt(OnScreen(navigator, node)));
                Assert.NotNull(navigator.LastNodeMenu);
            });
        }

        /// <summary>
        /// D19 fifth amendment (his report 2026-12-23: "Double Clicking on a node, it no longer
        /// brings it forward"): a box wider than the view (the root, a voice) comes near too, its
        /// ends out of view.
        /// </summary>
        [Fact]
        public void A_double_click_brings_a_wide_box_near()
        {
            InNavigator(navigator =>
            {
                foreach (var name in new[] { "Root", "Free" })
                {
                    var node = navigator.RenderedBoxes().Select(b => b.Node).Single(n => n.Name == name);
                    double farAway = FromTheCamera(navigator, node);
                    Assert.True(farAway > 5 * DeepStructureControl.FarthestDoubleClickDistance, $"{name} stood only {farAway} away before");

                    var arrival = navigator.DoubleClickNode(node);
                    PumpUntil(() => arrival.IsCompleted);
                    arrival.GetAwaiter().GetResult();

                    Assert.Equal(DeepStructureControl.FarthestDoubleClickDistance, FromTheCamera(navigator, node), 6);
                    Assert.True(FromTheMiddle(navigator, node) < 1.0);
                    WritePictureWhenAsked(navigator, "double-clicked wide " + name);

                    // Back to the whole tree.
                    navigator.LeftClickAt(new Point(5, 5));
                    PumpUntil(() => Math.Abs(FromTheCamera(navigator, node) - farAway) < 1e-6);
                }
            });
        }

        /// <summary>D19 fourth amendment: a box that is near enough when it is seen whole is seen whole.</summary>
        [Fact]
        public void A_double_click_shows_a_narrow_box_whole()
        {
            InNavigator(navigator =>
            {
                var node = navigator.RenderedBoxes().Select(b => b.Node).Single(n => n.Name == "F7");
                var arrival = navigator.DoubleClickNode(node);
                PumpUntil(() => arrival.IsCompleted);
                arrival.GetAwaiter().GetResult();

                Assert.True(FromTheMiddle(navigator, node) < 1.0);
                Assert.InRange(FromTheCamera(navigator, node), 3.0, DeepStructureControl.FarthestDoubleClickDistance);
                var box = navigator.RenderedBoxes().Single(b => ReferenceEquals(b.Node, node)).Bounds;
                foreach (double x in new[] { box.X, box.X + box.SizeX })
                {
                    var end = navigator.modelContainer.TransformToAncestor(navigator.viewport)
                        .Transform(new Point3D(x, box.Y + box.SizeY / 2, box.Z + box.SizeZ));
                    Assert.InRange(end.X, 0, navigator.viewport.ActualWidth);
                }
                WritePictureWhenAsked(navigator, "double-clicked narrow");
            }, phrasesInAVoice: 18);
        }

        /// <summary>
        /// D19 fifth amendment: in a turned view the first click of a double-click begins to turn
        /// the tree to face the camera, and by the second click the node can have left the pointer.
        /// The double-click is still on the node the first click fell on.
        /// </summary>
        [Fact]
        public void A_double_click_is_on_the_node_its_first_click_fell_on()
        {
            InNavigator(navigator =>
            {
                navigator.RotateViewBy(160, 50);
                Pump();
                navigator.UpdateLayout();
                var node = navigator.RenderedBoxes().Select(b => b.Node).Single(n => n.Name == "Root");
                var box = navigator.RenderedBoxes().Single(b => ReferenceEquals(b.Node, node)).Bounds;
                var place = navigator.modelContainer.TransformToAncestor(navigator.viewport)
                    .Transform(new Point3D(box.X + box.SizeX * 0.25, box.Y + box.SizeY / 2, box.Z + box.SizeZ / 2));
                Assert.Same(node, navigator.HitTestNodeOrLabel(place));

                navigator.LeftClickAt(place);
                PumpUntil(() => !ReferenceEquals(node, navigator.HitTestNodeOrLabel(place)));
                Assert.Same(node, navigator.NodeOfDoubleClickAt(place));

                // A first click on empty space chooses nothing for the second.
                var emptyCorner = new Point(5, 5);
                navigator.LeftClickAt(emptyCorner);
                Assert.Null(navigator.NodeOfDoubleClickAt(emptyCorner));
            });
        }

        private static double FromTheCamera(DeepStructureControl navigator, DeepStructureNode node)
        {
            var b = navigator.RenderedBoxes().Single(x => ReferenceEquals(x.Node, node)).Bounds;
            var middle = new Point3D(b.X + b.SizeX / 2, b.Y + b.SizeY / 2, b.Z + b.SizeZ / 2);
            return (((ProjectionCamera)navigator.viewport.Camera).Position - middle).Length;
        }

        private static Point OnScreen(DeepStructureControl navigator, DeepStructureNode node)
        {
            navigator.UpdateLayout();
            var box = navigator.RenderedBoxes().Single(b => ReferenceEquals(b.Node, node)).Bounds;
            var center = new Point3D(box.X + box.SizeX / 2, box.Y + box.SizeY / 2, box.Z + box.SizeZ / 2);
            return navigator.modelContainer.TransformToAncestor(navigator.viewport).Transform(center);
        }

        private static double FromTheMiddle(DeepStructureControl navigator, DeepStructureNode node) =>
            (OnScreen(navigator, node) - new Point(navigator.viewport.ActualWidth / 2, navigator.viewport.ActualHeight / 2)).Length;

        private static void GoEdgeOn(DeepStructureControl navigator)
        {
            navigator.btnEdgeOrtho.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            PumpUntil(() => navigator.viewport.Camera is OrthographicCamera);
        }

        private static void InNavigator(Action<DeepStructureControl> body, int phrasesInAVoice = 2)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    // The view button's glide is awaited: it must come back to this thread.
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                    EnsureApplicationResources();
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
                        navigator.TreeRoot = new TwoVoiceTree(phrasesInAVoice);
                        Pump();
                        body(navigator);
                    }
                    finally { window.Close(); }
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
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

        // Not a check: with ZZ_NAVIGATOR_PNG set to a folder, writes what the Navigator shows.
        private static void WritePictureWhenAsked(FrameworkElement view, string name)
        {
            if (Environment.GetEnvironmentVariable("ZZ_NAVIGATOR_PNG") is not { Length: > 0 } folder) return;
            Pump();
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)view.ActualWidth, (int)view.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(view);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var file = System.IO.File.Create(System.IO.Path.Combine(folder, $"navigator-{name}.png"));
            encoder.Save(file);
        }

        private static void PumpUntil(Func<bool> done)
        {
            var limit = DateTime.UtcNow.AddSeconds(20);
            while (!done())
            {
                Assert.True(DateTime.UtcNow < limit, "the camera did not arrive");
                Pump();
                Thread.Sleep(5);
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

        /// <summary>Every help card is editable (his order 2026-12-19): the card of the root's
        /// "Initializing Values" entry takes its words from the help page of the Navigator's
        /// menus, and an edit of them can be written back there.</summary>
        [Fact]
        public void The_root_menus_card_is_written_in_a_help_page()
        {
            var part = Zylafaun.Views.Help.HelpPageCardWords.Part(DeepStructureControl.NavigatorMenuPage, "InitializingValues");
            Assert.StartsWith("Opens the Composition Initialization window", part.Words);
            Assert.NotNull(part.Save);
        }
    }
}

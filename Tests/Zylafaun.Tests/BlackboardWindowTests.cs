using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Xml.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D482: the Blackboard is no longer a tab of the main window's right-hand tabbed window;
    /// View ▸ Blackboard opens it in a window of its own, which holds the one Blackboard view
    /// the main window keeps for the whole run.
    /// </summary>
    public class BlackboardWindowTests
    {
        [Fact]
        public void The_right_hand_window_holds_Assets_Inspector_and_Navigator_and_no_Blackboard()
        {
            var xaml = XDocument.Load(Path.Combine(RepoRoot(), "Views", "MainWindow.xaml"));
            var titles = xaml.Descendants()
                .Where(e => e.Name.LocalName == "LayoutAnchorable")
                .Select(e => (string?)e.Attribute("Title"))
                .ToList();

            Assert.Equal(new[] { "Assets", "Inspector", "Navigator" }, titles);
            Assert.DoesNotContain(xaml.Descendants(), e => e.Name.LocalName == "BlackboardInspector");
        }

        [Fact]
        public void A_layout_saved_with_the_Blackboard_tab_is_read_without_it()
        {
            // The shape of every layout written at exit before D482.
            const string saved = """
                <?xml version="1.0" encoding="utf-8"?>
                <LayoutRoot>
                  <RootPanel Orientation="Horizontal">
                    <LayoutDocumentPane>
                      <LayoutDocument Title="Piano Roll" ContentId="PianoRollRoot" />
                    </LayoutDocumentPane>
                    <LayoutAnchorablePane DockWidth="375">
                      <LayoutAnchorable Title="Assets" ContentId="assetExplorerControl" />
                      <LayoutAnchorable Title="Inspector" ContentId="inspectorControl" />
                      <LayoutAnchorable Title="Navigator" ContentId="deepStructureControl" />
                      <LayoutAnchorable Title="Blackboard" ContentId="inspector" />
                    </LayoutAnchorablePane>
                  </RootPanel>
                  <FloatingWindows>
                    <LayoutAnchorableFloatingWindow>
                      <LayoutAnchorablePaneGroup>
                        <LayoutAnchorablePane>
                          <LayoutAnchorable Title="Blackboard" ContentId="inspector" />
                        </LayoutAnchorablePane>
                      </LayoutAnchorablePaneGroup>
                    </LayoutAnchorableFloatingWindow>
                  </FloatingWindows>
                  <Hidden />
                </LayoutRoot>
                """;
            var file = Path.Combine(Path.GetTempPath(), $"blackboard-layout-{Guid.NewGuid():N}.xml");
            File.WriteAllText(file, saved);
            try
            {
                string read;
                using (var reader = MainWindow.ReadLayoutWithoutOnDemandDocuments(file))
                    read = reader.ReadToEnd();
                var xml = XDocument.Parse(read);

                var ids = xml.Descendants()
                    .Where(e => e.Name.LocalName == "LayoutAnchorable")
                    .Select(e => (string?)e.Attribute("ContentId"))
                    .ToList();
                Assert.Equal(new[] { "assetExplorerControl", "inspectorControl", "deepStructureControl" }, ids);
                // A Blackboard left floating at exit leaves no empty floating window behind.
                Assert.DoesNotContain(xml.Descendants(), e => e.Name.LocalName.EndsWith("FloatingWindow", StringComparison.Ordinal));
            }
            finally
            {
                File.Delete(file);
            }
        }

        [Fact]
        public void A_layout_saved_with_the_docking_Blackboard_is_read_without_it_wherever_it_stood()
        {
            // D482 first amendment: the docking Blackboard, saved at exit floating, among the side
            // panels, or alone in a pane at the main window's edge.
            var saved = $"""
                <?xml version="1.0" encoding="utf-8"?>
                <LayoutRoot>
                  <RootPanel Orientation="Horizontal">
                    <LayoutAnchorablePane DockWidth="200">
                      <LayoutAnchorable Title="Blackboard" ContentId="{MainWindow.BlackboardDockingContentId}" />
                    </LayoutAnchorablePane>
                    <LayoutDocumentPane>
                      <LayoutDocument Title="Piano Roll" ContentId="PianoRollRoot" />
                    </LayoutDocumentPane>
                    <LayoutAnchorablePane DockWidth="375">
                      <LayoutAnchorable Title="Assets" ContentId="assetExplorerControl" />
                      <LayoutAnchorable Title="Blackboard" ContentId="{MainWindow.BlackboardDockingContentId}" />
                    </LayoutAnchorablePane>
                  </RootPanel>
                  <FloatingWindows>
                    <LayoutAnchorableFloatingWindow>
                      <LayoutAnchorablePaneGroup>
                        <LayoutAnchorablePane>
                          <LayoutAnchorable Title="Blackboard" ContentId="{MainWindow.BlackboardDockingContentId}" />
                        </LayoutAnchorablePane>
                      </LayoutAnchorablePaneGroup>
                    </LayoutAnchorableFloatingWindow>
                  </FloatingWindows>
                  <Hidden />
                </LayoutRoot>
                """;
            var file = Path.Combine(Path.GetTempPath(), $"blackboard-layout-{Guid.NewGuid():N}.xml");
            File.WriteAllText(file, saved);
            try
            {
                string read;
                using (var reader = MainWindow.ReadLayoutWithoutOnDemandDocuments(file))
                    read = reader.ReadToEnd();
                var xml = XDocument.Parse(read);

                var ids = xml.Descendants()
                    .Where(e => e.Name.LocalName == "LayoutAnchorable")
                    .Select(e => (string?)e.Attribute("ContentId"))
                    .ToList();
                Assert.Equal(new[] { "assetExplorerControl" }, ids);
                Assert.DoesNotContain(xml.Descendants(), e => e.Name.LocalName.EndsWith("FloatingWindow", StringComparison.Ordinal));
            }
            finally
            {
                File.Delete(file);
            }
        }

        [Fact]
        public void The_Blackboard_window_lets_go_of_the_view_so_the_next_window_can_take_it()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var view = new BlackboardInspector();

                // Released for the docking system (the dock button's way).
                var first = new BlackboardWindow(view);
                Assert.Same(first.View, view);
                Assert.Same(view, first.ReleaseView());
                Assert.Null(System.Windows.Media.VisualTreeHelper.GetParent(view));
                Assert.Null(LogicalTreeHelper.GetParent(view));
                first.Close();

                // Coming back from the docking system, then closed by its X.
                var second = new BlackboardWindow(view) { AppearsAtOnce = true };
                Assert.Same(second.View, view);
                Assert.NotNull(LogicalTreeHelper.GetParent(view));
                // Not shown: a house window is pulled onto the screen (D293), over his work.
                // A window closed before it is shown still runs its Closed handlers.
                second.Close();
                Assert.Null(LogicalTreeHelper.GetParent(view));

                // View ▸ Blackboard's next window takes it.
                var third = new BlackboardWindow(view);
                Assert.Same(third.View, view);
                third.Close();
            });
        }

        [Fact]
        public void The_Blackboard_window_carries_the_dock_button_beside_its_X()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var window = new BlackboardWindow(new BlackboardInspector());
                try
                {
                    var button = Assert.IsType<System.Windows.Controls.Button>(window.TitleBarButtons);
                    Assert.Equal("MakeDockableButton", button.Name);
                    bool asked = false;
                    window.MakeDockableRequested += (_, _) => asked = true;
                    button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Assert.True(asked);
                }
                finally
                {
                    window.Close();
                }
            });
        }

        /// <summary>
        /// No button of the Blackboard is cut off: every button and check box lies inside the
        /// group it belongs to (the top row inside the view), at the width the Blackboard window
        /// first opens to on his screen (2688 screen pixels at 225 percent, less its border) and
        /// docked beside the side panels (375). Narrower than the columns' least width, the
        /// columns scroll sideways instead of being cut off. Found cut off 2026-11-10: the Goal
        /// Stack Audit's replay buttons, in its header, past the column's right edge.
        /// Set ZZ_BLACKBOARD_PNG to a folder to have a picture of each layout written there.
        /// </summary>
        [Theory]
        [InlineData(1190, 520, false)]
        [InlineData(375, 600, true)]
        public void No_button_of_the_Blackboard_is_cut_off(double width, double height, bool scrolls)
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var view = new BlackboardInspector();
                var window = OffScreenWindowHolding(view);
                window.Width = width + 40;
                window.Height = height + 60;
                view.Width = width;
                view.Height = height;
                window.Show();
                try
                {
                    Pump();
                    view.UpdateLayout();

                    var cut = new System.Collections.Generic.List<string>();
                    foreach (var button in DescendantsOf<System.Windows.Controls.Primitives.ButtonBase>(view))
                    {
                        if (!button.IsVisible) continue;
                        // A list's own column headings scroll sideways inside the list, by design.
                        if (AncestorOf<System.Windows.Controls.GridViewHeaderRowPresenter>(button) != null) continue;
                        FrameworkElement holder = AncestorOf<System.Windows.Controls.GroupBox>(button) ?? (FrameworkElement)view;
                        var r = button.TransformToAncestor(holder).TransformBounds(new Rect(button.RenderSize));
                        if (r.Left < -0.5 || r.Right > holder.ActualWidth + 0.5 || r.Top < -0.5 || r.Bottom > holder.ActualHeight + 0.5)
                            cut.Add($"'{(button as System.Windows.Controls.ContentControl)?.Content}' at {r} in {holder.GetType().Name} {holder.ActualWidth:0}x{holder.ActualHeight:0}");
                    }
                    Assert.True(cut.Count == 0, "cut off: " + string.Join("; ", cut));

                    if (scrolls) Assert.True(view.ColumnsScroller.ScrollableWidth > 0);
                    else Assert.Equal(0, view.ColumnsScroller.ScrollableWidth, 1);

                    if (Environment.GetEnvironmentVariable("ZZ_BLACKBOARD_PNG") is { Length: > 0 } folder)
                    {
                        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(
                            (int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                        bmp.Render(view);
                        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                        using var file = File.Create(Path.Combine(folder, $"blackboard-{width:0}.png"));
                        png.Save(file);
                    }
                }
                finally
                {
                    window.Close();
                }
            });
        }

        private static System.Collections.Generic.IEnumerable<T> DescendantsOf<T>(DependencyObject root) where T : DependencyObject
        {
            int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
                if (child is T hit) yield return hit;
                foreach (var d in DescendantsOf<T>(child)) yield return d;
            }
        }

        private static T? AncestorOf<T>(DependencyObject start) where T : DependencyObject
        {
            for (var cur = System.Windows.Media.VisualTreeHelper.GetParent(start); cur != null; cur = System.Windows.Media.VisualTreeHelper.GetParent(cur))
                if (cur is T hit) return hit;
            return null;
        }

        [Fact]
        public void ToolTipDismissal_FindsTheTooltipServicesDismissal()
        {
            Assert.True(ToolTipDismissal.IsAvailable);
        }

        /// <summary>
        /// The crash met in a test copy the first time the Blackboard was made dockable: WPF's
        /// tooltip service, holding the "safe area" of a tooltip the mouse had opened, asked a
        /// window that had closed where the pointer was. The fault is produced here as WPF
        /// produces it — the service's safe area built on a window, the window closed, the
        /// area asked whether it holds the pointer — and the program's last-chance handler must
        /// recognise it (and nothing else) to carry on.
        /// </summary>
        [Fact]
        public void The_tooltip_fault_of_a_closed_window_is_recognised_and_nothing_else_is()
        {
            RunOnStaThread(() =>
            {
                const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance
                    | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                var hullType = typeof(FrameworkElement).Assembly
                    .GetType("System.Windows.Controls.PopupControlService+ConvexHull")!;
                var ctor = hullType.GetConstructors(any).Single();
                var rectsType = ctor.GetParameters()[1].ParameterType;

                var window = OffScreenWindowHolding(new System.Windows.Controls.Border());
                window.Show();
                Pump();
                var source = PresentationSource.FromVisual(window)!;
                var rects = Activator.CreateInstance(rectsType)!;
                var hull = ctor.Invoke(new[] { (object)source, rects });
                window.Close();
                Pump();

                Exception? fault = null;
                try { hullType.GetMethod("ContainsMousePoint", any)!.Invoke(hull, null); }
                catch (System.Reflection.TargetInvocationException ex) { fault = ex.InnerException; }

                Assert.IsType<System.ComponentModel.Win32Exception>(fault);
                Assert.True(ToolTipDismissal.IsStaleSafeAreaFault(fault), fault?.ToString());

                Assert.False(ToolTipDismissal.IsStaleSafeAreaFault(new System.ComponentModel.Win32Exception(1400)));
                Assert.False(ToolTipDismissal.IsStaleSafeAreaFault(new InvalidOperationException("Invalid window handle")));
                Assert.False(ToolTipDismissal.IsStaleSafeAreaFault(null));
            });
        }

        // The one Application of the test run carries the house styles whichever window
        // test creates it: the others skip their own setup once one exists.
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

        [Fact]
        public void The_Blackboard_view_shown_again_after_its_window_closed_still_refreshes()
        {
            RunOnStaThread(() =>
            {
                var board = new InMemoryBlackboard();
                var view = new BlackboardInspector { BlkBoard = board };

                // First window: shown, then closed, as the Blackboard window's X does.
                var first = OffScreenWindowHolding(view);
                first.Show();
                Pump();
                first.Content = null;
                first.Close();
                Pump();

                // Second window round the same view, as the next View ▸ Blackboard builds.
                var second = OffScreenWindowHolding(view);
                second.Show();
                try
                {
                    Pump();
                    board.PublishConstraint(new Constraint("Cadence", new Span(0, 960), null, Provenance.Generated("test")));
                    WaitPumping(System.TimeSpan.FromMilliseconds(1200));

                    // The view's own half-second refresh picked the constraint up.
                    Assert.Single(view.lstConstraints.Items);
                }
                finally
                {
                    second.Close();
                }
            });
        }

        [Fact]
        public void Live_Update_unticked_stays_off_when_the_window_is_opened_again()
        {
            RunOnStaThread(() =>
            {
                var board = new InMemoryBlackboard();
                var view = new BlackboardInspector { BlkBoard = board };

                var first = OffScreenWindowHolding(view);
                first.Show();
                Pump();
                view.chkLiveUpdate.IsChecked = false;
                first.Content = null;
                first.Close();
                Pump();

                var second = OffScreenWindowHolding(view);
                second.Show();
                try
                {
                    Pump();
                    board.PublishConstraint(new Constraint("Cadence", new Span(0, 960), null, Provenance.Generated("test")));
                    WaitPumping(System.TimeSpan.FromMilliseconds(1200));

                    Assert.False(view.chkLiveUpdate.IsChecked);
                    Assert.Empty(view.lstConstraints.Items);
                }
                finally
                {
                    second.Close();
                }
            });
        }

        private static Window OffScreenWindowHolding(FrameworkElement view) => new()
        {
            Left = -4000, Top = -4000, Width = 900, Height = 400,
            ShowActivated = false, ShowInTaskbar = false, Content = view
        };

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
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

        private static void WaitPumping(System.TimeSpan time)
        {
            var frame = new DispatcherFrame();
            var stop = new DispatcherTimer { Interval = time };
            stop.Tick += (_, _) => { stop.Stop(); frame.Continue = false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }
    }
}

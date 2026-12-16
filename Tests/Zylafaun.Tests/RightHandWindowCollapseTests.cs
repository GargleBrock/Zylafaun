using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Layout.Serialization;
using Xunit;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D474: the main window's right-hand tabbed window has no title bar, and the button at the
    /// right end of the tab row collapses it to a 10-pixel band with a highlighted left edge and
    /// restores it. These tests host a docking manager set up as the main window's is — the
    /// VS2013 theme, Styles/AvalonDockThemeOverride.xaml, a tab row left and a tool pane right —
    /// off screen, and press the button through its command.
    /// </summary>
    public class RightHandWindowCollapseTests
    {
        private sealed class Host
        {
            public DockingManager Manager = null!;
            public Window Window = null!;
            public LayoutAnchorablePane RightHand = null!;
            public LayoutAnchorable Assets = null!;
            public LayoutDocument PianoRoll = null!;
            public RightHandWindowCollapse Collapse = null!;

            public LayoutAnchorablePaneControl PaneControl =>
                Descendants<LayoutAnchorablePaneControl>(Manager).First(c => ReferenceEquals(c.Model, RightHand));

            public LayoutDocumentPaneControl TabRowControl =>
                Descendants<LayoutDocumentPaneControl>(Manager).First();

            public LayoutGridResizerControl DividingLine =>
                Descendants<LayoutGridResizerControl>(Manager).Single();

            public Button CollapseButton =>
                (Button)TabRowControl.Template.FindName("RightHandWindowCollapseButton", TabRowControl);

            public FrameworkElement PanePart(string name) =>
                (FrameworkElement)PaneControl.Template.FindName(name, PaneControl);

            public void PressButton()
            {
                RightHandWindowChrome.ToggleCollapseCommand.Execute(null, CollapseButton);
                Pump();
            }
        }

        [Fact]
        public void The_right_hand_window_has_no_title_bar_and_the_tab_row_carries_the_button()
        {
            WithHost(host =>
            {
                Assert.True(RightHandWindowChrome.GetIsRightHandWindow(host.PaneControl));
                Assert.Equal(Visibility.Collapsed, host.PanePart("PaneTitle").Visibility);
                Assert.Equal(Visibility.Visible, host.PanePart("HeaderPanel").Visibility);
                Assert.Equal(Visibility.Visible, host.CollapseButton.Visibility);

                // The tabs stand level: the right-hand window's tab strip begins at the top of
                // the docking area, as the tab row does.
                var strip = host.PanePart("HeaderPanel");
                var top = strip.TranslatePoint(new Point(0, 0), host.Manager).Y;
                var tabRowTop = host.TabRowControl.TranslatePoint(new Point(0, 0), host.Manager).Y;
                Assert.Equal(tabRowTop, top, 1);

                // The dividing line: one 1-pixel line at the splitter's right edge (drawn
                // to whole screen pixels, so its measured width follows the display scale).
                var line = (Border)host.DividingLine.Template.FindName("Line", host.DividingLine);
                Assert.Equal(1.0, line.Width);
                Assert.True(line.ActualWidth > 0);
                Assert.Equal(HorizontalAlignment.Right, line.HorizontalAlignment);
                Assert.Equal(Color.FromRgb(0x5A, 0x5A, 0x5A), ((SolidColorBrush)line.Background).Color);
            });
        }

        [Fact]
        public void The_button_collapses_the_window_to_a_band_and_restores_it_at_its_width()
        {
            WithHost(host =>
            {
                host.PressButton();

                // Collapsed, all that shows is the grab border: the dividing line's splitter,
                // 10 pixels wide, its line moved to its left edge, 2 pixels wide and lit; the
                // window itself has no width.
                Assert.True(host.Collapse.IsCollapsed);
                Assert.InRange(host.PaneControl.ActualWidth, 0.0, 0.5);
                Assert.InRange(host.DividingLine.ActualWidth, RightHandWindowCollapse.BandWidth - 0.5, RightHandWindowCollapse.BandWidth + 0.5);
                // ...standing against the docking area's right edge: the empty strip kept
                // there for pinned panels gives up its 6 pixels while collapsed.
                var right = host.DividingLine.TranslatePoint(new Point(host.DividingLine.ActualWidth, 0), host.Manager).X;
                Assert.InRange(host.Manager.ActualWidth - right, 0.0, 0.5);
                Assert.Equal(Visibility.Collapsed, host.PanePart("HeaderPanel").Visibility);
                Assert.Equal(Visibility.Collapsed, host.PanePart("ContentPanel").Visibility);
                var line = (Border)host.DividingLine.Template.FindName("Line", host.DividingLine);
                Assert.Equal(2.0, line.Width);
                Assert.Equal(HorizontalAlignment.Left, line.HorizontalAlignment);
                Assert.Equal(Color.FromRgb(0x02, 0xD1, 0xD4), ((SolidColorBrush)line.Background).Color);

                // The button stays, drawn in white on no plate, its glyph turned to «.
                Assert.Equal(Visibility.Visible, host.CollapseButton.Visibility);
                Assert.True(host.CollapseButton.ActualWidth > 0);
                Assert.True(RightHandWindowChrome.GetIsCollapsed(host.TabRowControl));
                var glyph = (System.Windows.Shapes.Path)host.TabRowControl.Template.FindName("RightHandWindowCollapseGlyph", host.TabRowControl);
                Assert.Equal("M6,1L1,6 6,11 M11,1L6,6 11,11", glyph.Data.ToString()); // the left-pointing double chevron
                Assert.Equal(Colors.White, ((SolidColorBrush)glyph.Stroke).Color);
                var buttonRight = host.CollapseButton.TranslatePoint(new Point(host.CollapseButton.ActualWidth, 0), host.Manager).X;
                Assert.True(buttonRight <= host.DividingLine.TranslatePoint(new Point(0, 0), host.Manager).X);

                host.PressButton();

                Assert.False(host.Collapse.IsCollapsed);
                Assert.Equal(375.0, host.PaneControl.ActualWidth, 1);
                Assert.InRange(host.DividingLine.ActualWidth, host.Manager.GridSplitterWidth - 0.5, host.Manager.GridSplitterWidth + 0.5);
                Assert.Equal(Visibility.Visible, host.PanePart("HeaderPanel").Visibility);
                Assert.Equal(1.0, line.Width);
                Assert.Equal(HorizontalAlignment.Right, line.HorizontalAlignment);
                Assert.Equal(25.0, host.RightHand.DockMinWidth);
                Assert.Equal("M1,1L6,6 1,11 M6,1L11,6 6,11", glyph.Data.ToString()); // »
                // Open again, the edge strip is back: the window stands 6 pixels in from the edge.
                var paneRight = host.PaneControl.TranslatePoint(new Point(host.PaneControl.ActualWidth, 0), host.Manager).X;
                Assert.InRange(host.Manager.ActualWidth - paneRight, 5.5, 6.5);
            });
        }

        [Fact]
        public void Control_B_is_the_key_that_collapses_and_restores_the_window()
        {
            // D557 (his order 2026-11-30): Ctrl+B in the main window does what the button does.
            Assert.True(RightHandWindowChrome.IsToggleCollapseKey(System.Windows.Input.Key.B, System.Windows.Input.ModifierKeys.Control));
            Assert.False(RightHandWindowChrome.IsToggleCollapseKey(System.Windows.Input.Key.B, System.Windows.Input.ModifierKeys.None));
            Assert.False(RightHandWindowChrome.IsToggleCollapseKey(System.Windows.Input.Key.B,
                System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift));
            Assert.False(RightHandWindowChrome.IsToggleCollapseKey(System.Windows.Input.Key.B,
                System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt));
            Assert.False(RightHandWindowChrome.IsToggleCollapseKey(System.Windows.Input.Key.V, System.Windows.Input.ModifierKeys.Control));

            // What the key runs: the window narrowed by hand to 300, collapsed, then restored
            // at 300, "its previous open position".
            WithHost(host =>
            {
                host.RightHand.DockWidth = new GridLength(300, GridUnitType.Pixel);
                Pump();
                host.Collapse.Toggle();
                Pump();
                Assert.True(host.Collapse.IsCollapsed);
                host.Collapse.Toggle();
                Pump();
                Assert.False(host.Collapse.IsCollapsed);
                Assert.Equal(300.0, host.PaneControl.ActualWidth, 1);
            });
        }

        [Fact]
        public void Dragging_the_bands_edge_leftward_reopens_it_at_the_dragged_width_and_a_short_drag_does_not()
        {
            WithHost(host =>
            {
                host.PressButton();

                // The docking splitter writes the new width when the drag ends; a short drag
                // puts the band back.
                host.RightHand.DockWidth = new GridLength(30, GridUnitType.Pixel);
                Pump();
                Assert.True(host.Collapse.IsCollapsed);
                Assert.InRange(host.PaneControl.ActualWidth, 0.0, 0.5);
                Assert.InRange(host.DividingLine.ActualWidth, RightHandWindowCollapse.BandWidth - 0.5, RightHandWindowCollapse.BandWidth + 0.5);

                host.RightHand.DockWidth = new GridLength(300, GridUnitType.Pixel);
                Pump();
                Assert.False(host.Collapse.IsCollapsed);
                Assert.Equal(300.0, host.PaneControl.ActualWidth, 1);
                Assert.Equal(Visibility.Visible, host.PanePart("HeaderPanel").Visibility);
            });
        }

        [Fact]
        public void Dragging_the_line_all_the_way_right_collapses_the_window_and_the_button_restores_its_width_from_before_the_drag()
        {
            WithHost(host =>
            {
                // A drag that leaves the window wide enough only narrows it.
                DragDividingLine(host, 100);
                Assert.False(host.Collapse.IsCollapsed);
                Assert.Equal(275.0, host.PaneControl.ActualWidth, 1);

                // A drag all the way to the right: the library stops it at the window's
                // minimum width, and the window collapses to the band.
                DragDividingLine(host, 2000);
                Assert.True(host.Collapse.IsCollapsed);
                Assert.InRange(host.PaneControl.ActualWidth, 0.0, 0.5);
                Assert.InRange(host.DividingLine.ActualWidth, RightHandWindowCollapse.BandWidth - 0.5, RightHandWindowCollapse.BandWidth + 0.5);

                // « restores the width the window had when that drag began.
                host.PressButton();
                Assert.False(host.Collapse.IsCollapsed);
                Assert.Equal(275.0, host.PaneControl.ActualWidth, 1);
            });
        }

        /// <summary>Drags the dividing line <paramref name="rightward"/> pixels to the right
        /// through the docking library's own drag: start, move, release.</summary>
        private static void DragDividingLine(Host host, double rightward)
        {
            var line = host.DividingLine;
            line.RaiseEvent(new System.Windows.Controls.Primitives.DragStartedEventArgs(0, 0));
            line.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(rightward, 0));
            line.RaiseEvent(new System.Windows.Controls.Primitives.DragCompletedEventArgs(rightward, 0, false));
            Pump();
        }

        [Fact]
        public void A_panel_of_the_collapsed_window_brought_forward_reopens_it()
        {
            WithHost(host =>
            {
                host.Assets.IsActive = true;
                Pump();
                host.PressButton();
                Assert.True(host.Collapse.IsCollapsed);
                // The band shows no panel: the tab row's selected tab took the keyboard.
                Assert.True(host.PianoRoll.IsActive);

                host.Assets.IsSelected = true;
                host.Assets.IsActive = true;
                Pump();
                Assert.False(host.Collapse.IsCollapsed);
                Assert.Equal(375.0, host.PaneControl.ActualWidth, 1);
            });
        }

        [Fact]
        public void A_saved_layout_records_the_window_open_and_the_band_stays()
        {
            WithHost(host =>
            {
                host.PressButton();

                string saved = "";
                host.Collapse.WithWindowOpenForSaving(() =>
                {
                    using var writer = new StringWriter();
                    new XmlLayoutSerializer(host.Manager).Serialize(writer);
                    saved = writer.ToString();
                });
                Pump();

                Assert.Contains("DockWidth=\"375\"", saved);
                Assert.DoesNotContain("DockMinWidth=\"0\"", saved);
                Assert.True(host.Collapse.IsCollapsed);
                Assert.InRange(host.PaneControl.ActualWidth, 0.0, 0.5);
            });
        }

        private static void WithHost(Action<Host> body)
        {
            RunOnStaThread(() =>
            {
                var host = new Host();
                var manager = new DockingManager { Theme = new AvalonDock.Themes.Vs2013DarkTheme() };
                var overrides = new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/Zylafaun;component/Styles/AvalonDockThemeOverride.xaml", UriKind.Absolute)
                };
                manager.Resources.MergedDictionaries.Add(overrides);
                manager.AnchorablePaneControlStyle = (Style)overrides["ZyAnchorablePaneControlStyle"];
                manager.DocumentPaneControlStyle = (Style)overrides["ZyDocumentPaneControlStyle"];
                manager.GridSplitterVerticalStyle = (Style)overrides["ZyDividingLineStyle"];
                manager.AnchorSideTemplate = (ControlTemplate)overrides["ZyAnchorSideTemplate"];

                host.PianoRoll = new LayoutDocument { Title = "Piano Roll", Content = new Border() };
                var tabRow = new LayoutDocumentPane(host.PianoRoll);
                host.Assets = new LayoutAnchorable { Title = "Assets", Content = new Border() };
                host.RightHand = new LayoutAnchorablePane { DockWidth = new GridLength(375, GridUnitType.Pixel) };
                host.RightHand.Children.Add(host.Assets);
                host.RightHand.Children.Add(new LayoutAnchorable { Title = "Inspector", Content = new Border() });
                var panel = new LayoutPanel { Orientation = Orientation.Horizontal };
                panel.Children.Add(tabRow);
                panel.Children.Add(host.RightHand);
                manager.Layout = new LayoutRoot { RootPanel = panel };

                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 1200, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false, Content = manager
                };
                host.Manager = manager;
                host.Window = window;
                window.Show();
                try
                {
                    Pump();
                    host.PianoRoll.IsSelected = true;
                    host.Collapse = new RightHandWindowCollapse(manager);
                    window.CommandBindings.Add(new CommandBinding(RightHandWindowChrome.ToggleCollapseCommand,
                        (_, __) => host.Collapse.Toggle()));
                    Pump();
                    body(host);
                }
                finally
                {
                    window.Close();
                }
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

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    EnsureApplicationResources();
                    body();
                }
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

        private static System.Collections.Generic.IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
        {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T hit) yield return hit;
                foreach (var d in Descendants<T>(child)) yield return d;
            }
        }
    }
}

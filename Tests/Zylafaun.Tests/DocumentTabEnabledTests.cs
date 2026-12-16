using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Layout;
using Xunit;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D425: the Sketch tab is disabled until a composition with sketch data is loaded or
    /// File ▸ New makes one. Measured 2026-11-02: AvalonDock's LayoutContent.IsEnabled alone
    /// leaves the VS2013 theme's tab drawn and enabled. These tests host a docking manager
    /// with the main window's theme and a header template carrying
    /// <see cref="Zylafaun.Views.Controls.DocumentTabEnabled"/>, off screen.
    /// </summary>
    public class DocumentTabEnabledTests
    {
        private const string HeaderTemplate =
            "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
            " xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'" +
            " xmlns:controls='clr-namespace:Zylafaun.Views.Controls;assembly=Zylafaun'>" +
            "<TextBlock x:Name='TabTitle' Text='{Binding Title}' controls:DocumentTabEnabled.FollowsContent='True'/>" +
            "<DataTemplate.Triggers><DataTrigger Binding='{Binding IsEnabled}' Value='False'>" +
            "<Setter TargetName='TabTitle' Property='Foreground' Value='{DynamicResource {x:Static SystemColors.GrayTextBrushKey}}'/>" +
            "</DataTrigger></DataTemplate.Triggers></DataTemplate>";

        [Fact]
        public void A_disabled_documents_tab_is_disabled_and_grey_and_comes_back_when_enabled()
        {
            RunOnStaThread(() =>
            {
                var dm = new DockingManager
                {
                    Theme = new AvalonDock.Themes.Vs2013DarkTheme(),
                    DocumentHeaderTemplate = (DataTemplate)XamlReader.Parse(HeaderTemplate)
                };
                var sketch = new LayoutDocument { Title = "Sketch", Content = new Border() };
                var piano = new LayoutDocument { Title = "Piano Roll", Content = new Border() };
                var pane = new LayoutDocumentPane();
                pane.Children.Add(sketch);
                pane.Children.Add(piano);
                dm.Layout = new LayoutRoot { RootPanel = new LayoutPanel(pane) };
                var window = new Window { Left = -3000, Top = -3000, Width = 500, Height = 200, ShowActivated = false, ShowInTaskbar = false, Content = dm };
                window.Show();
                try
                {
                    piano.IsSelected = true;
                    Pump();
                    Assert.True(TabOf(dm, "Sketch").IsEnabled);

                    sketch.IsEnabled = false;
                    Pump();
                    var tab = TabOf(dm, "Sketch");
                    Assert.False(tab.IsEnabled);
                    var title = Descendants<TextBlock>(tab).First(t => t.Text == "Sketch");
                    Assert.Equal(SystemColors.GrayTextColor, ((SolidColorBrush)title.Foreground).Color);
                    Assert.True(TabOf(dm, "Piano Roll").IsEnabled);

                    sketch.IsEnabled = true;
                    Pump();
                    Assert.True(TabOf(dm, "Sketch").IsEnabled);
                }
                finally
                {
                    window.Close();
                }
            });
        }

        private static TabItem TabOf(DockingManager dm, string title)
            => Descendants<TabItem>(dm).First(t => (t.DataContext as LayoutContent)?.Title == title);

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
            for (int i = 0; i < 5; i++)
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

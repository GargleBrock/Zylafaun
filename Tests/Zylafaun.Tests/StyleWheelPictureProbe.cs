using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A probe, not a test of anything: with the environment variable
    /// STYLE_WHEEL_PICTURE set to a file path, it opens a Counterpoint Agent Studio
    /// off screen, opens its second bar "Idiom/Style", chooses the idiom Diatonic
    /// Modality, turns the style-period wheel to the year in STYLE_WHEEL_YEAR
    /// (1575 when unset), picks the style named in STYLE_WHEEL_STYLE when the Style
    /// list offers it, and writes a picture of the drawer to that path, so that a
    /// session can see the wheel and the Style list as they are drawn. Without the
    /// variable it does nothing.
    /// </summary>
    public class StyleWheelPictureProbe
    {
        [Fact]
        public void Writes_a_picture_of_the_Idiom_Style_drawer()
        {
            string? path = Environment.GetEnvironmentVariable("STYLE_WHEEL_PICTURE");
            if (string.IsNullOrWhiteSpace(path)) return;
            double year = double.TryParse(Environment.GetEnvironmentVariable("STYLE_WHEEL_YEAR"),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var y) ? y : 1575;
            string? style = Environment.GetEnvironmentVariable("STYLE_WHEEL_STYLE");

            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var studio = new ContrapuntalStylesWindow { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
                studio.Show();
                try
                {
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(600));
                    studio.IdiomBar.IsOpen = true;
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(600));
                    studio.BaseIdiomCombo.SelectedItem = "Diatonic Modality";
                    Pump();
                    studio.StyleTimeline.CurrentYear = year;
                    Pump();
                    // A style of the list, a style category, or a style of a category
                    // (C155 ninth amendment); a name the list does not hold changes nothing.
                    if (style is not null) studio.SelectStyle(style);
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(300));

                    FrameworkElement drawer = studio.IdiomContent;
                    const double scale = 2;
                    var picture = new RenderTargetBitmap(
                        (int)Math.Ceiling(drawer.ActualWidth * scale), (int)Math.Ceiling(drawer.ActualHeight * scale),
                        96 * scale, 96 * scale, PixelFormats.Pbgra32);
                    var drawing = new DrawingVisual();
                    using (var context = drawing.RenderOpen())
                    {
                        context.DrawRectangle(Brushes.Black, null, new Rect(0, 0, drawer.ActualWidth, drawer.ActualHeight));
                        context.DrawRectangle(new VisualBrush(drawer) { Stretch = Stretch.None }, null,
                            new Rect(0, 0, drawer.ActualWidth, drawer.ActualHeight));
                    }
                    picture.Render(drawing);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(picture));
                    using (var file = File.Create(path))
                        encoder.Save(file);
                    File.WriteAllText(path + ".txt",
                        $"wheel width {studio.StyleTimeline.ActualWidth:0.0}, years in view {studio.StyleTimeline.VisibleYears}, "
                        + $"year {studio.StyleTimeline.CurrentYear:0}, style list holds: {string.Join(" | ", studio.StyleCombo.Items.Cast<object>())}, "
                        + $"the box shows: {studio.StyleShown}; composed as: {studio.StyleLabel}");
                }
                finally
                {
                    studio.Close();
                }
            });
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

        // Every test that opens a Studio runs on the test run's one Application
        // thread: two Studios on two threads do not go together (TestApplication).
        private static void RunOnStaThread(ThreadStart body) =>
            TestApplication.RunOnApplicationThread(() => body());

        private static void Pump()
        {
            for (int i = 0; i < 6; i++)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }

        private static void Wait(TimeSpan time)
        {
            var frame = new DispatcherFrame();
            var stop = new DispatcherTimer { Interval = time };
            stop.Tick += (_, _) => { stop.Stop(); frame.Continue = false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }
    }
}

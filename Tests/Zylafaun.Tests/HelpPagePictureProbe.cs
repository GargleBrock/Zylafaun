using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A probe, not a test of anything: with the environment variable
    /// HELP_PAGE_PICTURE set to a PNG path and HELP_PAGE_FILE to a help page's
    /// markdown file, it draws that page off screen as the help window's renderer
    /// draws it (the topic text only, without the control list a drop bar's "?"
    /// adds after it) and writes the picture. HELP_PAGE_WIDTH sets the page's width
    /// in WPF units (600 when not given). Without the variables it does nothing.
    /// </summary>
    public class HelpPagePictureProbe
    {
        [Fact]
        public void Writes_a_picture_of_a_help_page()
        {
            string? picture = Environment.GetEnvironmentVariable("HELP_PAGE_PICTURE");
            string? page = Environment.GetEnvironmentVariable("HELP_PAGE_FILE");
            if (string.IsNullOrWhiteSpace(picture) || string.IsNullOrWhiteSpace(page)) return;
            double width = double.TryParse(Environment.GetEnvironmentVariable("HELP_PAGE_WIDTH"), out double w) ? w : 600;

            TestApplication.RunOnApplicationThread(() =>
            {
                var rendered = HelpMarkdownRenderer.Render(File.ReadAllText(page), Path.GetDirectoryName(page));
                var host = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30)),
                    Padding = new Thickness(16),
                    Child = rendered,
                };
                var window = new Window
                {
                    Content = host,
                    Width = width, SizeToContent = SizeToContent.Height,
                    Left = -20000, Top = -20000,
                    ShowActivated = false, ShowInTaskbar = false,
                    WindowStyle = WindowStyle.None,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                };
                window.Show();
                try
                {
                    for (int i = 0; i < 6; i++)
                    {
                        var frame = new DispatcherFrame();
                        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                        Dispatcher.PushFrame(frame);
                    }

                    const double scale = 1.5;
                    var bitmap = new RenderTargetBitmap(
                        (int)Math.Ceiling(host.ActualWidth * scale), (int)Math.Ceiling(host.ActualHeight * scale),
                        96 * scale, 96 * scale, PixelFormats.Pbgra32);
                    var drawing = new DrawingVisual();
                    using (var context = drawing.RenderOpen())
                        context.DrawRectangle(new VisualBrush(host) { Stretch = Stretch.None }, null,
                            new Rect(0, 0, host.ActualWidth, host.ActualHeight));
                    bitmap.Render(drawing);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var file = File.Create(picture);
                    encoder.Save(file);
                }
                finally { window.Close(); }
            });
        }
    }
}

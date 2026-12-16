using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// Probe (2026-11-18): draws the priority list control to a picture with no window, so a
/// session can look at it. Runs only when PRIORITY_LIST_RENDER names the picture's path.
/// </summary>
public class PriorityOrderListRenderProbe
{
    [Fact]
    public void RenderTheListToAPicture()
    {
        string? path = Environment.GetEnvironmentVariable("PRIORITY_LIST_RENDER");
        if (string.IsNullOrEmpty(path)) return;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var list = new PriorityOrderList
                {
                    Labels = FigureMisfitPriority.Options.ToDictionary(o => o.Option.ToString(), o => o.Label),
                    Order = FigureMisfitPriority.Fresh
                        .Move(FigureMisfitOption.OtherVoicePair.ToString(), -1)
                        .SetUsed(FigureMisfitOption.SubstituteFigure.ToString(), false),
                };
                var host = new System.Windows.Controls.Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x34, 0x34, 0x3B)),
                    Padding = new Thickness(16, 8, 16, 8), Child = list,
                };
                host.Measure(new Size(560, 400));
                host.Arrange(new Rect(host.DesiredSize));
                host.UpdateLayout();
                var bitmap = new RenderTargetBitmap((int)Math.Ceiling(host.ActualWidth * 2), (int)Math.Ceiling(host.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
                bitmap.Render(host);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file = File.Create(path);
                encoder.Save(file);
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }
}

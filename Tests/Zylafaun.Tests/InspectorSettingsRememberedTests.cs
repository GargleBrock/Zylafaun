using System;
using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Services.Infrastructure;
using Zylafaun.Services.Settings;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D619 (2026-12-31, his "Settings in the Inspector should be remembered from run to run"):
/// what is set in one Inspector stands in the next one opened. The settings are a test's own files.
/// </summary>
public sealed class InspectorSettingsRememberedTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Zylafaun.Inspector." + Guid.NewGuid().ToString("N"));

    public InspectorSettingsRememberedTests()
    {
        Directory.CreateDirectory(_folder);
        SharedSettingsStore.PathOverride = Path.Combine(_folder, "settings.json");
        CoresSetAside.PathOverride = Path.Combine(_folder, "cores-set-aside.txt");
    }

    public void Dispose()
    {
        SharedSettingsStore.PathOverride = null;
        CoresSetAside.PathOverride = null;
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Every_setting_in_the_Inspector_stands_in_the_next_run() => TestApplication.RunOnApplicationThread(() =>
    {
        // A window opened before the Inspector's settings are changed, and saved after.
        var windowStore = new SharedSettingsStore();
        SharedSettings heldByAWindow = windowStore.Load();

        var first = new Inspector();
        ToggleButton annotations = Annotations(first);
        Assert.False(annotations.IsChecked);
        annotations.IsChecked = true;
        DropList cores = Cores(first);
        int picked = CoresSetAside.AtFirst == 0 ? CoresSetAside.Most : 0;
        cores.SelectedItem = picked;
        CoresSetAside.Write(picked);   // a pick by the mouse writes it; setting the list from code does not

        heldByAWindow.DefaultVelocity = 91;
        windowStore.Save(heldByAWindow);

        var nextRun = new Inspector();
        Assert.True(Annotations(nextRun).IsChecked);
        Assert.Equal(picked, Cores(nextRun).SelectedItem);

        // INSPECTOR_PICTURE=<png>: the Inspector as it is drawn, for a session to look at.
        if (Environment.GetEnvironmentVariable("INSPECTOR_PICTURE") is { Length: > 0 } picture) Draw(nextRun, picture);
    });

    private static ToggleButton Annotations(Inspector inspector) => (ToggleButton)inspector.FindName("StoreDerivedAnnotationsToggle");

    private static DropList Cores(Inspector inspector) => (DropList)inspector.FindName("CoresSetAsideList");

    private static void Draw(Inspector inspector, string picture)
    {
        const double scale = 1.5;
        var size = new Size(420, 700);
        inspector.Measure(size);
        inspector.Arrange(new Rect(size));
        inspector.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)(size.Width * scale), (int)(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(inspector);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(picture);
        encoder.Save(file);
    }
}

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Services.Infrastructure;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>D607: the cores that test runs leave alone, and the turn a test process waits for.</summary>
public sealed class CoresSetAsideTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), "Zylafaun.CoresSetAside." + Guid.NewGuid().ToString("N") + ".txt");

    public CoresSetAsideTests() => CoresSetAside.PathOverride = _file;

    public void Dispose()
    {
        CoresSetAside.PathOverride = null;
        File.Delete(_file);
    }

    [Fact]
    public void ThisTestRun_HasATurn_AndKeepsOffTheCoresSetAside()
    {
        int turn = TestRunLimit.Turn;
        Assert.InRange(turn, 0, TestRunLimit.ProcessesAtOnce - 1);
        // Asked again, as every window test asks: no second turn is taken, or a long run would use them all up.
        for (int i = 0; i < 2 * TestRunLimit.ProcessesAtOnce; i++) TestRunLimit.Take();
        Assert.Equal(turn, TestRunLimit.Turn);
        using var self = Process.GetCurrentProcess();
        Assert.NotEqual(ProcessPriorityClass.Normal, self.PriorityClass);
        ulong mine = unchecked((ulong)self.ProcessorAffinity);
        Assert.Contains(Enumerable.Range(0, CoresSetAside.Most + 1), n => CoresSetAside.ProcessorsLeft(n) == mine);
    }

    [Fact]
    public void TheFirstCoresAreSetAside_WithBothOfTheirProcessors()
    {
        var four = new ulong[] { 0b11_00_00_00, 0b00_00_00_11, 0b00_00_11_00, 0b00_11_00_00 };
        Assert.Equal(0b11_11_11_11ul, CoresSetAside.Left(four, 0));
        Assert.Equal(0b11_11_11_00ul, CoresSetAside.Left(four, 1));
        Assert.Equal(0b11_00_00_00ul, CoresSetAside.Left(four, 3));

        // On this computer: a test run always has cores left, however high the number.
        Assert.NotEqual(0ul, CoresSetAside.ProcessorsLeft(int.MaxValue));
        Assert.True(BitOperations.PopCount(CoresSetAside.ProcessorsLeft(CoresSetAside.AtFirst))
            < BitOperations.PopCount(CoresSetAside.ProcessorsLeft(0)) || CoresSetAside.InComputer < 3);
    }

    [Fact]
    public void EightCoresAreSetAside_UntilANumberIsPicked_AndHalfOfASmallComputersCores()
    {
        Assert.Equal(8, CoresSetAside.DefaultFor(32));
        Assert.Equal(8, CoresSetAside.DefaultFor(16));
        Assert.Equal(4, CoresSetAside.DefaultFor(8));
        Assert.Equal(0, CoresSetAside.DefaultFor(2));
    }

    [Fact]
    public void TheNumberIsKept_TheDefaultUntilOneIsSet_AndAFileBeingWrittenIsNoNumber()
    {
        Assert.Equal(CoresSetAside.AtFirst, CoresSetAside.Read());
        CoresSetAside.Write(1);
        Assert.Equal(Math.Min(1, CoresSetAside.Most), CoresSetAside.Read());
        CoresSetAside.Write(int.MaxValue);
        Assert.Equal(CoresSetAside.Most, CoresSetAside.Read());
        File.WriteAllText(_file, "");
        Assert.Null(CoresSetAside.Read());
    }

    [Fact]
    public void ANumberPickedInTheInspector_IsKept()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            CoresSetAside.Write(2);
            var inspector = new Inspector();
            var list = (DropList)inspector.FindName("CoresSetAsideList");
            Assert.Equal(CoresSetAside.Read(), list.SelectedItem);
            Assert.Equal(0, list.Items[0]);
            Assert.Contains(CoresSetAside.AtFirst, list.Items.Cast<object>());

            list.SelectedItem = list.Items[0];
            typeof(Inspector).GetMethod("CoresSetAsideList_Picked", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(inspector, new object?[] { list, EventArgs.Empty });
            Assert.Equal(0, CoresSetAside.Read());

            if (Environment.GetEnvironmentVariable("INSPECTOR_PICTURE") is { Length: > 0 } file)
            {
                inspector.Measure(new Size(420, 900));
                inspector.Arrange(new Rect(0, 0, 420, 900));
                inspector.UpdateLayout();
                var picture = new RenderTargetBitmap(840, 1800, 192, 192, PixelFormats.Pbgra32);
                picture.Render(inspector);
                var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
                using var to = File.Create(file);
                png.Save(to);
            }
        });
    }
}

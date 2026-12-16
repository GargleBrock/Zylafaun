using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;
using Zylafaun.Services.Composing;

namespace Zylafaun.Tests;

/// <summary>
/// Tests for the dialog → store wire (rulings A20/A21): a composition's global
/// attributes are published into a fresh Shared Attribute Store before a pass
/// and judged after it. With no recognizing processes built, every published
/// attribute reports as an orphan.
/// </summary>
public class CompositionAttributePassTests
{
    private static ZyAttribute Make(string name)
    {
        var attr = new ZyAttribute
        {
            Name = name,
            TimeShape = BasicCurveShape.Constant,
            Atoms = { new Atom { Symbol = ZySymbol.Cadence } },
        };
        return attr;
    }

    [Fact]
    public void NoCompositionOrNoAttributes_PublishesNothing()
    {
        Assert.Null(CompositionAttributePass.PublishFrom(null));
        Assert.Null(CompositionAttributePass.PublishFrom(
            new Composition(surfaceChannelCount: 1, initialMeasureCount: 1)));
        Assert.Null(CompositionAttributePass.Report(null));
    }

    [Fact]
    public void PublishesEveryCompositionAttributeAsUserSource()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        composition.Attributes.TryAdd(Make("A"));
        composition.Attributes.TryAdd(Make("B"));

        var store = CompositionAttributePass.PublishFrom(composition);
        Assert.NotNull(store);
        Assert.Equal(2, store!.All.Count);
        Assert.Equal(SymbolSource.User, store.LocateByName("A")!.Source);
        Assert.Equal(SymbolSource.User, store.LocateByName("B")!.Source);
    }

    [Fact]
    public void UnrecognizedAttributesReportAsOrphans()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        composition.Attributes.TryAdd(Make("A"));
        composition.Attributes.TryAdd(Make("B"));

        var store = CompositionAttributePass.PublishFrom(composition);
        var report = CompositionAttributePass.Report(store);

        Assert.NotNull(report);
        Assert.Equal(new[] { "A", "B" }, report!.OrphanNames);
        Assert.Empty(report.RejectedByAllNames);
    }
}

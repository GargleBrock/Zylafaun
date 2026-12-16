using Xunit;
using Zylafaun.Models.Attributes;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;

namespace Zylafaun.Tests;

/// <summary>
/// Tests for the Shared Attribute Store (rulings A20/A21): whole attributes
/// only; location by Name; category-predicate and hash queries; Eat withdraws
/// the whole attribute; examination without eating changes nothing; the
/// end-of-pass report separates orphans (recognized by none) from
/// recognized-but-rejected-by-all.
/// </summary>
public class SharedAttributeStoreTests
{
    private static ZyAttribute Make(string name, string tempoValue = "96")
    {
        var attr = new ZyAttribute
        {
            Name = name,
            TimeShape = BasicCurveShape.Constant,
            Atoms =
            {
                new Atom { Symbol = ZySymbol.Cadence },
                new Atom { Symbol = ZySymbol.Tempo, ValueType = "Integer", Value = tempoValue },
            },
        };
        attr.AttributeType = AttributeType.RhythmicCells;
        return attr;
    }

    [Fact]
    public void PublishAndLocateByName()
    {
        var store = new SharedAttributeStore();
        Assert.True(store.Publish(Make("A"), SymbolSource.User));
        Assert.Equal("A", store.LocateByName("A")!.Attribute.Name);
        Assert.Equal(SymbolSource.User, store.LocateByName("A")!.Source);
        Assert.Null(store.LocateByName("Absent"));
    }

    [Fact]
    public void DuplicateNameIsRefused()
    {
        var store = new SharedAttributeStore();
        Assert.True(store.Publish(Make("A"), SymbolSource.User));
        Assert.False(store.Publish(Make("A", tempoValue: "120"), SymbolSource.Generator));
        Assert.Equal("96", store.LocateByName("A")!.Attribute.Atoms[1].Value);
        Assert.Single(store.All);
    }

    [Fact]
    public void TypeQueryReadsTheOneType()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("A"), SymbolSource.User);           // RhythmicCells
        var other = Make("B");
        other.AttributeType = AttributeType.Melodies;
        store.Publish(other, SymbolSource.User);

        Assert.Equal("A", Assert.Single(store.OfAttributeType(AttributeType.RhythmicCells)).Attribute.Name);
        Assert.Equal("B", Assert.Single(store.OfAttributeType(AttributeType.Melodies)).Attribute.Name);
        Assert.Empty(store.OfAttributeType(AttributeType.Tunings));
    }

    [Fact]
    public void RecognitionHashQueryFindsValueVariants_ContentHashDoesNot()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("A", tempoValue: "96"), SymbolSource.User);

        // Same structure, different value: same recognition hash, different content.
        var probe = Make("A", tempoValue: "120");
        Assert.Single(store.WithRecognitionHash(probe.ComputeRecognitionHash()));
        Assert.Empty(store.WithContentHash(probe.ComputeContentHash()));
        Assert.Single(store.WithContentHash(Make("A", tempoValue: "96").ComputeContentHash()));
    }

    [Fact]
    public void EatWithdrawsTheWholeAttribute()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("A"), SymbolSource.User);

        var eaten = store.Eat("A", "ProcessOne");
        Assert.NotNull(eaten);
        Assert.Equal(2, eaten!.Atoms.Count);     // everything it carries goes with it
        Assert.Null(store.LocateByName("A"));
        Assert.Empty(store.All);
        Assert.Null(store.Eat("A", "ProcessTwo")); // already gone
    }

    [Fact]
    public void ExaminationWithoutEatingChangesNothing()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("A"), SymbolSource.User);

        store.RecordRecognition("A", "ProcessOne", valuesAccepted: false); // examined, rejected, passed on
        Assert.NotNull(store.LocateByName("A"));   // still in the store, unchanged
        Assert.Single(store.All);
    }

    [Fact]
    public void EndOfPassReportSeparatesOrphansFromRejected()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("Orphaned"), SymbolSource.User);
        store.Publish(Make("Rejected"), SymbolSource.User);
        store.Publish(Make("Accepted"), SymbolSource.User);
        store.Publish(Make("Consumed"), SymbolSource.User);

        store.BeginPass();
        store.RecordRecognition("Rejected", "ProcessOne", valuesAccepted: false);
        store.RecordRecognition("Rejected", "ProcessTwo", valuesAccepted: false);
        store.RecordRecognition("Accepted", "ProcessOne", valuesAccepted: false);
        store.RecordRecognition("Accepted", "ProcessTwo", valuesAccepted: true);
        store.Eat("Consumed", "ProcessOne");

        var report = store.EndOfPassReport();
        Assert.Equal(new[] { "Orphaned" }, report.OrphanNames);
        Assert.Equal(new[] { "Rejected" }, report.RejectedByAllNames);
        // "Accepted" (one accepter suffices) and "Consumed" (eaten) are in neither.
    }

    [Fact]
    public void BeginPassResetsTalliesButNotContents()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("A"), SymbolSource.User);
        store.RecordRecognition("A", "ProcessOne", valuesAccepted: true);

        store.BeginPass();
        var report = store.EndOfPassReport();
        Assert.Equal(new[] { "A" }, report.OrphanNames); // tally gone, attribute not
        Assert.Single(store.All);
    }
}

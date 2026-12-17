using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Attributes;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;

namespace Zylafaun.Tests;

/// <summary>
/// The Shared Attribute Store (rulings A20/A21, D534 and its first amendment): whole attributes
/// only, one entry for each place an attribute was put on, found by their own symbol over a span;
/// nothing is withdrawn; uses and declines are recorded, a decline with its reason.
/// </summary>
public class SharedAttributeStoreTests
{
    private static readonly AttributePlace SectionA = new("a", "section 'A'", 2);
    private static readonly AttributePlace SectionB = new("b", "section 'B'", 2);

    private static ZyAttribute Make(string name, string tempoValue = "96", ZySymbol own = ZySymbol.Undefined) => new()
    {
        Name = name,
        PrimarySymbol = own,
        AttributeType = AttributeType.RhythmicCells,
        TimeShape = BasicCurveShape.Constant,
        Atoms =
        {
            new Atom { Symbol = ZySymbol.Cadence },
            new Atom { Symbol = ZySymbol.Tempo, ValueType = "Integer", Value = tempoValue },
        },
    };

    [Fact]
    public void WithNoPlaceGiven_AnAttributeIsTheCompositions_OverAllOfIt()
    {
        var store = new SharedAttributeStore();
        Assert.True(store.Publish(Make("A"), SymbolSource.User));
        var entry = Assert.Single(store.WithName("A"));
        Assert.Equal(SymbolSource.User, entry.Source);
        Assert.Equal(AttributePlace.Composition, entry.Place);
        Assert.Null(entry.Span);
        Assert.Empty(store.WithName("Absent"));
    }

    [Fact]
    public void TheSameAttributeOnTwoSections_IsTwoEntries_AndTwiceOnOneIsRefused()
    {
        var store = new SharedAttributeStore();
        var attribute = Make("A");
        Assert.True(store.Publish(attribute, SymbolSource.User, SectionA, new ChrononSpan(0, 10)));
        Assert.True(store.Publish(attribute, SymbolSource.User, SectionB, new ChrononSpan(10, 10)));
        Assert.False(store.Publish(Make("A", "120"), SymbolSource.User, SectionB, new ChrononSpan(10, 10)));
        Assert.Equal(new[] { "section 'A'", "section 'B'" }, store.WithName("A").Select(e => e.Place.Name));
    }

    [Fact]
    public void AnAttributeIsFoundByItsOwnSymbol_OverItsSpan()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("Mode", own: ZySymbol.Mode), SymbolSource.User, SectionA, new ChrononSpan(0, 10));
        var mode = new HashSet<ZySymbol> { ZySymbol.Mode };

        Assert.Single(store.Carrying(mode, new ChrononSpan(9, 5)));
        Assert.Empty(store.Carrying(mode, new ChrononSpan(10, 5)));       // the span ends where this begins
        // Its atoms modify it; they are not what it is recognized by (D533 first amendment).
        Assert.Empty(store.Carrying(new HashSet<ZySymbol> { ZySymbol.Cadence }, new ChrononSpan(0, 10)));
    }

    [Fact]
    public void AnAttributeWithNoSymbolOfItsOwn_IsFoundByItsAtoms()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("Old"), SymbolSource.User);
        Assert.Single(store.Carrying(new HashSet<ZySymbol> { ZySymbol.Cadence }, new ChrononSpan(0, 1)));
    }

    [Fact]
    public void TypeAndHashQueries()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("A"), SymbolSource.User);
        Assert.Single(store.OfAttributeType(AttributeType.RhythmicCells));
        Assert.Empty(store.OfAttributeType(AttributeType.Tunings));
        // Same structure, different value: same recognition hash, different content.
        var probe = Make("A", tempoValue: "120");
        Assert.Single(store.WithRecognitionHash(probe.ComputeRecognitionHash()));
        Assert.Empty(store.WithContentHash(probe.ComputeContentHash()));
        Assert.Single(store.WithContentHash(Make("A").ComputeContentHash()));
    }

    [Fact]
    public void ADeclineCarriesItsReason()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("A"), SymbolSource.User);
        Assert.Throws<ArgumentException>(() => store.RecordDecline(store.All[0], "One", " "));
    }

    [Fact]
    public void TheReportTellsUsedDeclinedAndUnrecognizedApart_AndNothingLeavesTheStore()
    {
        var store = new SharedAttributeStore();
        foreach (var name in new[] { "Used", "Declined", "Both", "Unseen" }) store.Publish(Make(name), SymbolSource.User);
        store.RecordUse(store.WithName("Used")[0], "One");
        store.RecordUse(store.WithName("Used")[0], "Two");
        store.RecordDecline(store.WithName("Declined")[0], "One", "it has no value");
        store.RecordDecline(store.WithName("Both")[0], "One", "not this span");
        store.RecordUse(store.WithName("Both")[0], "Two");

        var report = store.EndOfPassReport();
        Assert.Equal(4, store.All.Count);
        Assert.Equal(new[] { "One", "Two" }, report.Accounts[0].Users);
        Assert.Equal(new AttributeDecline("One", "it has no value"), Assert.Single(report.Accounts[1].Declines));
        Assert.Equal(new[] { "Declined", "Unseen" }, report.Unused.Select(a => a.Entry.Attribute.Name));
    }

    [Fact]
    public void TheBlackboardHoldsThePassesStore()
    {
        IBlackboard board = new InMemoryBlackboard();
        Assert.Empty(board.AttributeStore.All);
        var store = new SharedAttributeStore();
        board.BeginAttributePass(store);
        Assert.Same(store, board.AttributeStore);
    }
}

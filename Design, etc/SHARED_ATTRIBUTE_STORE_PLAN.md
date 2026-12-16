# Shared Attribute Store — build plan (prepared 2026-07-19)

**Status: READY TO EXECUTE — waiting for the user's go-ahead (a parallel process was
running when this was prepared). Execute verbatim; the code drafts below are the
implementation.**

## What this builds

The store class of the ratified attribute-processing model, per rulings **A20** and
**A21** (RULINGS.md, both 2026-07-19): a store of **whole ZyAttributes** with

- location by **Name** (A21.2),
- query by **category index** (A21.3 — category-predicate recognition),
- query by **recognition hash** and by **content hash** (A20),
- **Eat** (withdraw the whole attribute so peers/successors never see it) and
  non-destructive examination — passing is simply not eating (A21.4),
- recognition recording per pass, producing the ratified **orphan report**
  (recognized-by-none, judged at end of pass) plus a separate
  **recognized-but-rejected-by-all** list.

NOT built here: the realization coordinator (ISS-098), bindings, category slot
meanings (undefined — his), any UI, any serialization (the store is runtime state;
hashes are never stored, per A20).

## Decisions made in this plan (flag at review)

1. **Class name `SharedAttributeStore`** — direct use of the ratified term
   "shared attribute store"; maps to function per the naming rule.
2. **Location** — new folder `Models\Attributes\`, namespace
   `Zylafaun.Models.Attributes`. (ZyAttribute stays in `Models\Sketch\` for now;
   moving it is a separate rename-refactor, not this build.)
3. **Provenance** — reuse the existing `SymbolSource` enum
   (`Models\Symbols\SymbolSet.cs`): User / Generator / Imported / Blackboard.
4. **Duplicate names refused** — Name is the attribute's identity; `Publish` returns
   false on a name already present. (Micro-question for the user if it ever bites:
   refuse vs replace. Default: refuse.)
5. **Hash queries are linear scans computing hashes on the fly** — A20 says hashes
   are never stored; a store of tens of attributes needs no index. Revisit only if
   stores grow large.
6. **The store computes reports; the CALLER logs them** — whoever drives a
   realization pass sends one concise Inspector line per orphan (TraceLogger),
   keeping the model class free of logging policy. The recognized-but-rejected list
   is carried in the report data; whether the Inspector prints it as its own line
   awaits the user's acceptance of that suggestion (offered 2026-07-19, not yet
   answered).
7. **Eat records recognition + acceptance implicitly** — eating is the strongest
   form of acting on an attribute.
8. **`BeginPass()` clears recognition records** — eaten attributes stay gone;
   recognition/acceptance tallies are per-pass state.
9. **Not thread-safe** — the coordinator that would introduce concurrency is
   unbuilt; single-threaded use for now, noted in the class comment.

## File 1 — `Models\Attributes\SharedAttributeStore.cs` (new)

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;

namespace Zylafaun.Models.Attributes
{
    /// <summary>
    /// One entry in the shared attribute store: the attribute itself plus its provenance —
    /// what kind of source put it there and when. The store holds whole attributes
    /// only (ruling A21): atoms never appear here on their own.
    /// </summary>
    public sealed record StoredAttribute(
        ZyAttribute Attribute,
        SymbolSource Source,
        DateTimeOffset PublishedAt);

    /// <summary>
    /// The end-of-pass report (ratified model + ruling A21): OrphanNames lists
    /// attributes no process recognized during the pass; RejectedByAllNames lists
    /// attributes at least one process recognized but every recognizer rejected
    /// the values of. The caller logs these to the Inspector — one concise line
    /// per attribute.
    /// </summary>
    public sealed record StorePassReport(
        IReadOnlyList<string> OrphanNames,
        IReadOnlyList<string> RejectedByAllNames);

    /// <summary>
    /// The shared attribute store of the ratified attribute-processing model (rulings A20
    /// and A21, 2026-07-19). It stores WHOLE ZyAttributes — never loose atoms,
    /// never symbol-keyed values — and offers the store operations: publish,
    /// locate by Name, query by category index / recognition hash / content hash,
    /// record a recognition, and Eat (withdraw the attribute with everything it
    /// carries, so peers and successors never see it). Passing an attribute on is
    /// simply not eating it — examination never changes the store.
    ///
    /// Meaning stays PRIVATE to each recognizing process; this class coordinates
    /// and matches, it never interprets. Not thread-safe: the coordinator that
    /// would introduce concurrency is not built yet.
    /// </summary>
    public class SharedAttributeStore
    {
        private readonly Dictionary<string, StoredAttribute> _byName = new();
        private readonly Dictionary<string, HashSet<string>> _recognizedBy = new();
        private readonly Dictionary<string, HashSet<string>> _acceptedBy = new();

        /// <summary>
        /// Put an attribute into the store. Name is the attribute's identity, so a
        /// name already present is refused (returns false); the caller decides
        /// what to tell the user.
        /// </summary>
        public bool Publish(ZyAttribute attribute, SymbolSource source,
            DateTimeOffset? publishedAt = null)
        {
            if (_byName.ContainsKey(attribute.Name)) return false;
            _byName[attribute.Name] =
                new StoredAttribute(attribute, source, publishedAt ?? DateTimeOffset.Now);
            return true;
        }

        /// <summary>Every attribute currently in the store (eaten ones are gone).</summary>
        public IReadOnlyList<StoredAttribute> All => _byName.Values.ToList();

        /// <summary>Locate an attribute by its Name (ruling A21); null when absent.</summary>
        public StoredAttribute? LocateByName(string name) =>
            _byName.TryGetValue(name, out var entry) ? entry : null;

        /// <summary>
        /// Every attribute belonging to the category at this index — the
        /// category-predicate recognition path (ruling A21).
        /// </summary>
        public IReadOnlyList<StoredAttribute> InCategory(int categoryIndex) =>
            _byName.Values
                .Where(e => e.Attribute.CategoryMembership.IsMember(categoryIndex))
                .ToList();

        /// <summary>
        /// Every attribute whose recognition hash matches — the exact-identity
        /// recognition path (ruling A20). Hashes are computed on the fly, never
        /// stored.
        /// </summary>
        public IReadOnlyList<StoredAttribute> WithRecognitionHash(string recognitionHash) =>
            _byName.Values
                .Where(e => e.Attribute.ComputeRecognitionHash() == recognitionHash)
                .ToList();

        /// <summary>
        /// Every attribute whose full-content hash matches — equality/duplicate
        /// detection (ruling A20). Hashes are computed on the fly, never stored.
        /// </summary>
        public IReadOnlyList<StoredAttribute> WithContentHash(string contentHash) =>
            _byName.Values
                .Where(e => e.Attribute.ComputeContentHash() == contentHash)
                .ToList();

        /// <summary>
        /// Record that a process recognized the named attribute and either accepted
        /// or rejected its values (ruling A21: recognition does not oblige
        /// consumption — a process may examine values, reject them, and pass the
        /// attribute on unchanged). Feeds the end-of-pass report.
        /// </summary>
        public void RecordRecognition(string name, string processName, bool valuesAccepted)
        {
            if (!_byName.ContainsKey(name)) return;
            Recognizers(name).Add(processName);
            if (valuesAccepted) Accepters(name).Add(processName);
        }

        /// <summary>
        /// Withdraw the attribute from the store with everything it carries, so
        /// peers and successors never see it. Eating is the strongest act of
        /// recognition, so it records recognition + acceptance implicitly.
        /// Returns the eaten attribute, or null when the name is absent.
        /// </summary>
        public ZyAttribute? Eat(string name, string processName)
        {
            if (!_byName.TryGetValue(name, out var entry)) return null;
            RecordRecognition(name, processName, valuesAccepted: true);
            _byName.Remove(name);
            return entry.Attribute;
        }

        /// <summary>
        /// Start a new realization pass: recognition and acceptance tallies reset;
        /// eaten attributes stay gone.
        /// </summary>
        public void BeginPass()
        {
            _recognizedBy.Clear();
            _acceptedBy.Clear();
        }

        /// <summary>
        /// Judge the pass (ratified model: orphan = recognized by NO process,
        /// judged at end of pass). RejectedByAllNames = recognized by at least one
        /// process, values accepted by none. Eaten attributes appear in neither
        /// list — they were consumed.
        /// </summary>
        public StorePassReport EndOfPassReport()
        {
            var orphans = new List<string>();
            var rejectedByAll = new List<string>();
            foreach (var name in _byName.Keys)
            {
                var recognized = _recognizedBy.TryGetValue(name, out var r) && r.Count > 0;
                if (!recognized) { orphans.Add(name); continue; }
                var accepted = _acceptedBy.TryGetValue(name, out var a) && a.Count > 0;
                if (!accepted) rejectedByAll.Add(name);
            }
            return new StorePassReport(orphans, rejectedByAll);
        }

        private HashSet<string> Recognizers(string name) =>
            _recognizedBy.TryGetValue(name, out var set)
                ? set : _recognizedBy[name] = new HashSet<string>();

        private HashSet<string> Accepters(string name) =>
            _acceptedBy.TryGetValue(name, out var set)
                ? set : _acceptedBy[name] = new HashSet<string>();
    }
}
```

## File 2 — `Tests\Zylafaun.Tests\SharedAttributeStoreTests.cs` (new)

```csharp
using Xunit;
using Zylafaun.Models.Attributes;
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
            TimeShape = BasicCurveShape.Flat,
            Atoms =
            {
                new Atom { Symbol = "Cadence" },
                new Atom { Symbol = "Tempo", ValueType = "Integer", Value = tempoValue },
            },
        };
        attr.CategoryMembership.SetMember(7, true);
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
    public void CategoryQueryReadsTheMembershipWord()
    {
        var store = new SharedAttributeStore();
        store.Publish(Make("A"), SymbolSource.User);           // category 7
        var other = Make("B");
        other.CategoryMembership.SetMember(7, false);
        other.CategoryMembership.SetMember(3, true);
        store.Publish(other, SymbolSource.User);

        Assert.Equal("A", Assert.Single(store.InCategory(7)).Attribute.Name);
        Assert.Equal("B", Assert.Single(store.InCategory(3)).Attribute.Name);
        Assert.Empty(store.InCategory(60));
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
```

## Execution checklist (when the user clears the build)

1. `Get-Process Zylafaun -ErrorAction SilentlyContinue | Stop-Process -Force -Confirm:$false`
2. Re-read `Models\Sketch\ZyAttribute.cs` and `Models\Symbols\SymbolSet.cs` first —
   a parallel session may have moved them since this plan was written. Adjust only
   if a signature this plan uses has changed.
3. Create the two files above verbatim (new folder `Models\Attributes\` — the csproj
   globs `**\*.cs`, no project edit needed; verify that assumption).
4. `dotnet test Tests\Zylafaun.Tests\Zylafaun.Tests.csproj --filter "FullyQualifiedName~SharedAttributeStore"`
   — expect 8/8 green; then run the ZyAttributeHash filter too (regression).
5. LOOSE_ENDS §3: update the "Attribute hash codes built, consumed by nobody" row —
   the store is now their first consumer, but the store itself has no caller; reword
   the row to say so (same-commit rule).
6. Commit (message: store class per A20/A21, plan reference), push. Update the
   per-machine memory `symbolic-attribute-processing-model.md` addendum: store BUILT,
   caller = the unbuilt coordinator.

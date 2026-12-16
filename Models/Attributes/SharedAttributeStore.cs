using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;

namespace Zylafaun.Models.Attributes
{
    /// <summary>
    /// One entry in the shared attribute store: the attribute itself plus its
    /// provenance — what kind of source put it there and when. The store holds
    /// whole attributes only (ruling A21): atoms never appear here on their own.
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
    /// The Shared Attribute Store of the ratified attribute-processing model
    /// (rulings A20 and A21, 2026-07-19). It stores WHOLE ZyAttributes — never
    /// loose atoms, never symbol-keyed values — and offers the store operations:
    /// publish, locate by Name, query by attribute type / recognition hash /
    /// content hash, record a recognition, and Eat (withdraw the attribute with
    /// everything it carries, so peers and successors never see it). Passing an
    /// attribute on is simply not eating it — examination never changes the store.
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
        /// Every attribute of this type — the category-predicate recognition
        /// path (ruling A21; one type per attribute since 2026-10-22).
        /// </summary>
        public IReadOnlyList<StoredAttribute> OfAttributeType(AttributeType attributeType) =>
            _byName.Values
                .Where(e => e.Attribute.AttributeType == attributeType)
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

using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;

namespace Zylafaun.Models.Attributes
{
    /// <summary>
    /// Where an attribute was put: an idiom, the composition, or a member of its sketch (a
    /// division or a section). <paramref name="Id"/> tells two places apart;
    /// <paramref name="Name"/> is the place in words ("section 'A'"), for the Inspector and the
    /// messages. <paramref name="Level"/> counts from the root toward the surface: an idiom 0,
    /// the composition 1, a member of the sketch one more for each member holding it, and the
    /// score itself, the surface, <see cref="ScoreLevel"/> (D589 first amendment).
    /// </summary>
    public sealed record AttributePlace(string Id, string Name, int Level)
    {
        public const int IdiomLevel = 0;
        public const int CompositionLevel = 1;

        /// <summary>The score's own events: nearer the surface than any member of the sketch.</summary>
        public const int ScoreLevel = 1000;

        /// <summary>The composition as a whole.</summary>
        public static AttributePlace Composition { get; } = new("composition", "the composition", CompositionLevel);
    }

    /// <summary>
    /// One entry in the shared attribute store: one PLACEMENT of an attribute (D534). The store
    /// holds whole attributes only (ruling A21): atoms never appear here on their own.
    /// </summary>
    /// <param name="Attribute">The attribute itself.</param>
    /// <param name="Source">What kind of source put it there.</param>
    /// <param name="Place">Where it was put. The same attribute on two sections is two entries.</param>
    /// <param name="Span">The stretch of the score it holds over, in chronons; null = all of it.</param>
    /// <param name="IsKeySignature">True for a key signature set in the Sketch, which the store
    /// carries as a Mode attribute (D476 first amendment: the mode is given there).</param>
    /// <param name="Channels">The voices it holds for, by channel index; null = all of them. An
    /// idiom assigned in the Sketch to some voices only reaches those (D599).</param>
    public sealed record StoredAttribute(
        ZyAttribute Attribute,
        SymbolSource Source,
        AttributePlace Place,
        ChrononSpan? Span,
        bool IsKeySignature,
        DateTimeOffset PublishedAt,
        IReadOnlyList<int>? Channels = null)
    {
        /// <summary>The entry in words: "'Mode' on section 'A'", "D Dorian, the key signature of section 'A'".</summary>
        public string InWords => IsKeySignature
            ? $"{Attribute.Name}, the key signature of {Place.Name}"
            : $"'{Attribute.Name}' on {Place.Name}";

        /// <summary>True when the entry holds over some part of <paramref name="span"/>.</summary>
        public bool HoldsOverPartOf(ChrononSpan span) =>
            Span is not { } own || (own.Start < span.Start + span.Duration && span.Start < own.Start + own.Duration);

        /// <summary>True when the entry holds for at least one of <paramref name="channels"/>
        /// (null = every voice).</summary>
        public bool HoldsForAnyOf(IReadOnlyCollection<int>? channels) =>
            Channels is null || channels is null || Channels.Any(channels.Contains);
    }

    /// <summary>A process that recognized an attribute and did not use it, and why.</summary>
    public sealed record AttributeDecline(string Process, string Reason);

    /// <summary>What became of one entry in the pass: who used it, and who declined it with what reason.</summary>
    public sealed record AttributeAccount(
        StoredAttribute Entry,
        IReadOnlyList<string> Users,
        IReadOnlyList<AttributeDecline> Declines)
    {
        public bool IsUsed => Users.Count > 0;
    }

    /// <summary>
    /// The end-of-pass report (D534 first amendment): an account of every entry, in the order
    /// published. An entry no process used is unused, whether or not one declined it.
    /// </summary>
    public sealed record StorePassReport(IReadOnlyList<AttributeAccount> Accounts)
    {
        public IReadOnlyList<AttributeAccount> Unused => Accounts.Where(a => !a.IsUsed).ToList();
    }

    /// <summary>
    /// The Shared Attribute Store (rulings A20 and A21, amended by D534 and its first
    /// amendment): the attributes in force over one pass of the blackboard, each with the place
    /// and the span it was put on. A process finds the attributes carrying the symbols it
    /// declares in its own code, and records which it used and which it declined, with the
    /// reason. Nothing is ever withdrawn: every process sees every attribute.
    ///
    /// Meaning stays PRIVATE to each recognizing process; this class matches and never
    /// interprets. One store serves one pass. Not thread-safe: a process reads it on the
    /// thread that began the pass.
    /// </summary>
    public class SharedAttributeStore
    {
        private readonly List<StoredAttribute> _entries = new();
        private readonly HashSet<(string Place, string Name, bool IsKeySignature)> _taken = new();
        private readonly Dictionary<StoredAttribute, List<string>> _users = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<StoredAttribute, List<AttributeDecline>> _declines = new(ReferenceEqualityComparer.Instance);

        private readonly List<string> _refusals = new();

        /// <summary>
        /// Put an attribute into the store. Its name and its place together are the entry's
        /// identity: the same name twice on one place is refused (returns false). So is a
        /// second attribute of the same sememe (its own symbol) at one place over the same
        /// stretch (D592, his rule 2026-12-17: "two attributes with the same sememes cannot
        /// exist in the same place at the same time"); the first published stands, and
        /// <see cref="Refusals"/> says what was refused and why.
        /// </summary>
        /// <param name="place">Null = the composition.</param>
        /// <param name="span">Null = the whole composition.</param>
        /// <param name="channels">Null = every voice.</param>
        public bool Publish(ZyAttribute attribute, SymbolSource source, AttributePlace? place = null,
            ChrononSpan? span = null, bool isKeySignature = false, DateTimeOffset? publishedAt = null,
            IReadOnlyList<int>? channels = null)
        {
            ArgumentNullException.ThrowIfNull(attribute);
            place ??= AttributePlace.Composition;
            var entry = new StoredAttribute(attribute, source, place, span, isKeySignature, publishedAt ?? DateTimeOffset.Now, channels);
            if (attribute.PrimarySymbol != ZySymbol.Undefined)
            {
                var standing = _entries.FirstOrDefault(e => e.Place.Id == place.Id
                    && e.Attribute.PrimarySymbol == attribute.PrimarySymbol
                    && (e.Span is not { } s || entry.HoldsOverPartOf(s))
                    && entry.HoldsForAnyOf(e.Channels));
                if (standing is not null)
                {
                    _refusals.Add($"{entry.InWords} is not on the blackboard: {standing.InWords} has the same sememe "
                        + $"({attribute.PrimarySymbol}) at that place, and two cannot stand there at once (D592).");
                    return false;
                }
            }
            if (!_taken.Add((place.Id, attribute.Name, isKeySignature))) return false;
            _entries.Add(entry);
            return true;
        }

        /// <summary>What <see cref="Publish"/> refused for a second sememe at one place, in words.</summary>
        public IReadOnlyList<string> Refusals => _refusals.ToList();

        /// <summary>Every entry, in the order published.</summary>
        public IReadOnlyList<StoredAttribute> All => _entries.ToList();

        /// <summary>The entries of this name, one for each place it was put on.</summary>
        public IReadOnlyList<StoredAttribute> WithName(string name) =>
            _entries.Where(e => e.Attribute.Name == name).ToList();

        /// <summary>
        /// The recognition path (D534): the entries over <paramref name="span"/> whose own symbol
        /// is one of <paramref name="symbols"/>. An attribute with no symbol of its own (saved
        /// before 2026-11-19, D533 first amendment) is its atoms alone, and is found by theirs.
        /// </summary>
        public IReadOnlyList<StoredAttribute> Carrying(IReadOnlySet<ZySymbol> symbols, ChrononSpan span) =>
            _entries
                .Where(e => e.HoldsOverPartOf(span))
                .Where(e => e.Attribute.PrimarySymbol != ZySymbol.Undefined
                    ? symbols.Contains(e.Attribute.PrimarySymbol)
                    : e.Attribute.Atoms.Any(a => symbols.Contains(a.Symbol)))
                .ToList();

        /// <summary>Every entry of this attribute type (ruling A21; one type per attribute since 2026-10-22).</summary>
        public IReadOnlyList<StoredAttribute> OfAttributeType(AttributeType attributeType) =>
            _entries.Where(e => e.Attribute.AttributeType == attributeType).ToList();

        /// <summary>
        /// Every entry whose recognition hash matches (ruling A20). Hashes are computed on the
        /// fly, never stored.
        /// </summary>
        public IReadOnlyList<StoredAttribute> WithRecognitionHash(string recognitionHash) =>
            _entries.Where(e => e.Attribute.ComputeRecognitionHash() == recognitionHash).ToList();

        /// <summary>Every entry whose full-content hash matches (ruling A20).</summary>
        public IReadOnlyList<StoredAttribute> WithContentHash(string contentHash) =>
            _entries.Where(e => e.Attribute.ComputeContentHash() == contentHash).ToList();

        /// <summary>Record that <paramref name="process"/> used the entry.</summary>
        public void RecordUse(StoredAttribute entry, string process)
        {
            var users = ListOf(_users, entry);
            if (!users.Contains(process)) users.Add(process);
        }

        /// <summary>
        /// Record that <paramref name="process"/> recognized the entry and did not use it. The
        /// reason is required (D534 first amendment); it is shown to the user.
        /// </summary>
        public void RecordDecline(StoredAttribute entry, string process, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("A decline carries its reason (D534 first amendment).", nameof(reason));
            var declines = ListOf(_declines, entry);
            var decline = new AttributeDecline(process, reason);
            if (!declines.Contains(decline)) declines.Add(decline);
        }

        /// <summary>The account of every entry as the pass stands.</summary>
        public StorePassReport EndOfPassReport() => new(_entries
            .Select(e => new AttributeAccount(
                e,
                _users.TryGetValue(e, out var users) ? users.ToList() : Array.Empty<string>(),
                _declines.TryGetValue(e, out var declines) ? declines.ToList() : Array.Empty<AttributeDecline>()))
            .ToList());

        private List<T> ListOf<T>(Dictionary<StoredAttribute, List<T>> lists, StoredAttribute entry)
        {
            if (!_entries.Any(e => ReferenceEquals(e, entry)))
                throw new ArgumentException("The entry is not in this store.", nameof(entry));
            return lists.TryGetValue(entry, out var list) ? list : lists[entry] = new List<T>();
        }
    }
}

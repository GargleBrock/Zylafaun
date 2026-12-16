using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Models
{
    /// <summary>
    /// One idiom ID's record: everything the ID stands for in this composition.
    /// <para>
    /// His statement of 2026-08-12: "The ID identifies the collection of data objects
    /// that includes the name, the idiom, the style, and weight." So the ID — α, β or
    /// γ — is the identifier of THIS RECORD, and <see cref="Name"/>,
    /// <see cref="Idiom"/>, <see cref="StyleName"/> and <see cref="Weight"/> are four
    /// fields inside it, peers of one another. No one of them identifies the record;
    /// the ID does. <see cref="Name"/> is simply the readable, explanatory one.
    /// </para>
    /// <para>
    /// The record carries NO scope, extent, or "applies to" field, deliberately (his
    /// statement of 2026-08-12). An idiom reaches a portion of the score by an
    /// attribute placed over that portion, and WHERE it applies is decided at the
    /// sketch level, not in the Composition Initialization dialog. This record says
    /// only what the ID IS.
    /// </para>
    /// </summary>
    public sealed class IdiomIdRecord
    {
        /// <summary>
        /// Which ID this record belongs to: 0 = α, 1 = β, 2 = γ. Fixed at
        /// construction — a record does not move between IDs.
        /// </summary>
        public int Id { get; }

        /// <summary>The ID as the user sees it: α, β or γ.</summary>
        public string IdLetter => CompositionIdiomSet.IdLetterFor(Id);

        /// <summary>
        /// The user's own readable name for this ID in this composition, typed into
        /// the Name box at the top of the idiom editor's lanes, and the IDENTIFIER of
        /// this record (his ruling 2026-08-12): "the typed Name becomes the identifier
        /// that must be distinct, otherwise, we can't distinguish among styles that
        /// have been given distinct attributes some of which can alter a style."
        /// <para>
        /// Required and distinct across the set. The Composition Initialization window
        /// enforces both at the commit, refusing an empty name and one another ID
        /// already carries. Nothing enforces it on this class — a record can be built
        /// in code with any name — so a second writer of these records enforces it
        /// too, or asks the window to.
        /// </para>
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// The base idiom this ID is built on — the pitch organization underneath it.
        /// Null means the ID is free: nothing has been installed into it.
        /// </summary>
        public Idiom? Idiom { get; set; }

        /// <summary>
        /// The style this ID's idiom is built as, picked from the base idiom's
        /// registered style list. Free to repeat across IDs: two IDs may carry the
        /// same base idiom and the same style and differ in name, weight and
        /// attributes, which is exactly the case the Name field was added for.
        /// </summary>
        /// <remarks>A style picked in the list a style category opens is the style itself
        /// (D546 first and second amendments): "Palestrina", reached through the category
        /// Late Renaissance polyphony. A category's name is never stored here.</remarks>
        public string StyleName { get; set; } = string.Empty;

        /// <summary>
        /// The user-set weight, 0.0–1.0. <see cref="Order"/> is computed from it —
        /// the weight is what the user sets, the order is never set by hand.
        /// </summary>
        public double Weight { get; set; } = IdiomOrdering.DefaultWeight;

        /// <summary>
        /// When this ID was first installed, used only to break a weight tie when
        /// <see cref="CompositionIdiomSet.RecalculateOrders"/> runs (earlier wins).
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// The computed precedence among the installed IDs: 1 = highest weight,
        /// then 2, then 3; 0 while the ID is free. Computed by
        /// <see cref="CompositionIdiomSet.RecalculateOrders"/>, never set by hand.
        /// </summary>
        public int Order { get; set; }

        /// <summary>
        /// This ID's own attributes. The idiom editor is handed this very store and
        /// adds straight into it, so what was put on an ID is still here when the ID
        /// is opened again.
        /// </summary>
        public AttributeIndex Attributes { get; } = new();

        /// <summary>True when an idiom has been installed into this ID.</summary>
        public bool IsAssigned => Idiom is not null;

        // ── Fields carried forward but read by nothing ────────────────────────────
        // These four were written at every commit in the dialog's old parallel arrays
        // and never read back by anything. The panel properties behind them are hard
        // -wired to constants (IsOriginConstant is always false, IsSequenceLocked
        // always false, SequenceText always empty, OriginText derived from the idiom)
        // because their UI was removed earlier. They are carried here unchanged
        // rather than dropped: dropping them would simplify the model, and a
        // simplification of the model is HIS decision to make, not a session's. See
        // LOOSE_ENDS §3 for the standing question.
        public bool OriginLocked { get; set; }
        public bool SequenceLocked { get; set; }
        public int AttributesCount { get; set; }
        public string SequenceText { get; set; } = string.Empty;
        public string OriginText { get; set; } = string.Empty;

        public IdiomIdRecord(int id)
        {
            if (id is < 0 or >= CompositionIdiomSet.Capacity)
                throw new ArgumentOutOfRangeException(nameof(id), id, "An idiom ID is 0 (α), 1 (β) or 2 (γ).");

            Id = id;
        }

        /// <summary>
        /// Empties this record back to a free ID, keeping its identity. The attribute
        /// store is cleared in place rather than replaced, because the idiom editor
        /// may be holding a reference to it.
        /// </summary>
        public void Clear()
        {
            Name = string.Empty;
            Idiom = null;
            StyleName = string.Empty;
            Weight = IdiomOrdering.DefaultWeight;
            CreatedAt = default;
            Order = 0;
            Attributes.Clear();
            OriginLocked = false;
            SequenceLocked = false;
            AttributesCount = 0;
            SequenceText = string.Empty;
            OriginText = string.Empty;
        }

        /// <summary>
        /// Copies every field of <paramref name="other"/> into this record, keeping
        /// this record's own <see cref="Id"/> and its own attribute store instance
        /// (the contents are replaced, the store is not).
        /// </summary>
        public void CopyFrom(IdiomIdRecord other)
        {
            if (other is null) throw new ArgumentNullException(nameof(other));

            Name = other.Name;
            Idiom = other.Idiom;
            StyleName = other.StyleName;
            Weight = other.Weight;
            CreatedAt = other.CreatedAt;
            Order = other.Order;
            OriginLocked = other.OriginLocked;
            SequenceLocked = other.SequenceLocked;
            AttributesCount = other.AttributesCount;
            SequenceText = other.SequenceText;
            OriginText = other.OriginText;

            Attributes.Clear();
            foreach (var attribute in other.Attributes) Attributes.Add(attribute);
        }
    }

    /// <summary>
    /// The three idiom IDs of ONE composition, and their associated data, collected in
    /// one place — his order of 2026-08-12: "What we should have is a single class for
    /// each composition that manages and collects those three IDs and their associated
    /// data in one place for that composition."
    /// <para>
    /// A composition allows three idioms, identified α, β and γ. Each ID owns one
    /// <see cref="IdiomIdRecord"/>, which holds that ID's name, idiom, style, weight
    /// and attributes. All three records exist from construction; a record with no
    /// idiom installed is a FREE ID rather than a missing one, so an ID's identity
    /// never depends on whether it is filled.
    /// </para>
    /// <para>
    /// This class replaced eleven parallel arrays of length three that had been living
    /// in <c>CompositionDialog</c>, where the fields of one ID were spread across
    /// eleven places and nothing carried them out of the dialog.
    /// </para>
    /// </summary>
    public sealed class CompositionIdiomSet
    {
        /// <summary>A composition allows three idioms: α, β and γ.</summary>
        public const int Capacity = 3;

        private readonly IdiomIdRecord[] _records =
            [new IdiomIdRecord(0), new IdiomIdRecord(1), new IdiomIdRecord(2)];

        /// <summary>The ID letter shown to the user: 0 = α, 1 = β, 2 = γ.</summary>
        public static string IdLetterFor(int id) => id switch
        {
            0 => "α",
            1 => "β",
            2 => "γ",
            _ => "?"
        };

        /// <summary>
        /// The record for one ID. Always present — a free ID has a record whose
        /// <see cref="IdiomIdRecord.Idiom"/> is null.
        /// </summary>
        public IdiomIdRecord this[int id] =>
            id is >= 0 and < Capacity
                ? _records[id]
                : throw new ArgumentOutOfRangeException(nameof(id), id, "An idiom ID is 0 (α), 1 (β) or 2 (γ).");

        /// <summary>All three records, free ones included, in ID order α β γ.</summary>
        public IReadOnlyList<IdiomIdRecord> Records => _records;

        /// <summary>The records that have an idiom installed, in ID order α β γ.</summary>
        public IEnumerable<IdiomIdRecord> Assigned => _records.Where(r => r.IsAssigned);

        /// <summary>How many of the three IDs have an idiom installed.</summary>
        public int AssignedCount => _records.Count(r => r.IsAssigned);

        /// <summary>True when at least one ID has an idiom installed.</summary>
        public bool AnyAssigned => _records.Any(r => r.IsAssigned);

        /// <summary>True when that ID has an idiom installed.</summary>
        public bool IsAssigned(int id) => this[id].IsAssigned;

        /// <summary>
        /// The first ID with no idiom installed, in α β γ order, or -1 when all three
        /// are in use.
        /// </summary>
        public int FirstFreeId => Array.FindIndex(_records, r => !r.IsAssigned);

        /// <summary>
        /// One flag per ID, true where an idiom is installed. The idiom editor takes
        /// this to disable the ID buttons of IDs already in use.
        /// </summary>
        public bool[] AssignmentFlags() => [.. _records.Select(r => r.IsAssigned)];

        /// <summary>Empties every ID back to free.</summary>
        public void Clear()
        {
            foreach (var record in _records) record.Clear();
        }

        /// <summary>
        /// Replaces this set's contents with <paramref name="other"/>'s, record by
        /// record. This set keeps its own record and attribute-store instances, so
        /// anything holding a reference to one of them stays valid.
        /// </summary>
        public void CopyFrom(CompositionIdiomSet other)
        {
            if (other is null) throw new ArgumentNullException(nameof(other));

            for (int id = 0; id < Capacity; id++) _records[id].CopyFrom(other[id]);
        }

        /// <summary>
        /// Recomputes <see cref="IdiomIdRecord.Order"/> across the installed IDs:
        /// highest weight takes order 1, then 2, then 3, a tie broken by the earlier
        /// <see cref="IdiomIdRecord.CreatedAt"/>. A free ID's order is 0.
        /// </summary>
        public void RecalculateOrders()
        {
            var ranked = _records
                .Where(r => r.IsAssigned)
                .OrderByDescending(r => r.Weight)
                .ThenBy(r => r.CreatedAt)
                .ToList();

            for (int position = 0; position < ranked.Count; position++)
                ranked[position].Order = position + 1;

            foreach (var record in _records)
                if (!record.IsAssigned) record.Order = 0;
        }

        // ── The mediators between the IDs ─────────────────────────────────────────
        // His order of 2026-08-12: this class "is also where the mediators between the
        // ID slots will be assigned and referenced from when those mediators are
        // built." They are NOT built, and nothing in any tree defines what a mediator
        // is, so no field is declared here — a guessed shape would be an invented
        // semantic, and inventing one is against the house rule. This comment marks
        // the place they belong. Two things are undecided and are his: whether a
        // mediator is directional (three unordered pairs α-β, α-γ, β-γ, or six ordered
        // ones), and whether one pair may hold more than one mediator.
    }
}

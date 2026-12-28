using System;

namespace Zylafaun.Models
{
    // ─────────────────────────────────────────────────────────────────────────
    // The per-note role record and provenance pair (ruling D124 + amendments,
    // 2026-08-09; layout A chosen by the user 2026-08-09, "A-definitely").
    //
    // The role record persists decision-time INTENT — what the process that
    // wrote the note meant it as — never derived appearance (appearance is
    // recomputed by analysis when wanted; disagreement between the two is
    // itself signal). One fixed-size 8-byte readonly record struct held
    // directly on the note: no side table, no dictionary, no Nullable<T> —
    // vocabulary 0 IS the untagged state every user-drawn or legacy note
    // carries. Whole-value replacement only, never field mutation; view-models
    // unwrap it at any WPF binding boundary (D124 first amendment).
    //
    // The payload bytes B3–B7 are PLAIN BYTES here. Their meaning belongs to
    // the vocabulary named by the discriminator, read through that
    // vocabulary's typed accessor view (the counterpoint view lives in
    // Services/Generators/Counterpoint/NoteRoles/; the chant view is the
    // piano-roll thread's to draft, D124 §5). This file knows no vocabulary's
    // enums — that is the one-writer rule at the type level.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Which describing vocabulary wrote a note's role tag. This
    /// names a VOCABULARY, not an idiom — chant and the counterpoint texture
    /// are two styles of one idiom, diatonic modality (D124.7). Values are
    /// persisted in saved compositions: append-only, never renumber.</summary>
    public enum RoleVocabulary : byte
    {
        /// <summary>No tag. The state of every user-drawn, imported, or
        /// pre-D124 note.</summary>
        Untagged = 0,
        /// <summary>The chant melodic grammar (cells, ornaments, recitation
        /// tones). Payload registry: <c>ChantNoteRole</c>
        /// (Services/Generators/GregorianChant/NoteRoles), drafted 2026-08-26.</summary>
        Chant = 1,
        /// <summary>The polyphonic counterpoint texture (dissonance devices,
        /// cadence roles, figure statements).</summary>
        Counterpoint = 2,
    }

    /// <summary>
    /// The 8-byte per-note role record (D124). <see cref="Vocabulary"/> is the
    /// discriminator; <see cref="CoarseRole"/> is reserved at 0 (D124 second
    /// amendment — defined only when a vocabulary-blind consumer exists);
    /// <see cref="Flags"/> is reserved at 0 (candidate bits tag-suspect and
    /// guessed are unruled); <see cref="B3"/>–<see cref="B7"/> are the
    /// vocabulary's payload, read through its typed accessor view.
    /// </summary>
    public readonly record struct NoteRoleRecord(
        RoleVocabulary Vocabulary, byte CoarseRole, byte Flags,
        byte B3, byte B4, byte B5, byte B6, byte B7)
    {
        /// <summary>The untagged record — all zero, the default.</summary>
        public static readonly NoteRoleRecord Untagged = default;

        /// <summary>True when no vocabulary has tagged this note.</summary>
        public bool IsUntagged => Vocabulary == RoleVocabulary.Untagged;

        /// <summary>The record as one number, little-endian byte order
        /// (byte 0 = the discriminator in the lowest 8 bits). The saved-file
        /// form: numeric per the user's enums-not-strings direction, omitted
        /// entirely when untagged.</summary>
        public ulong Packed =>
            (ulong)(byte)Vocabulary
            | ((ulong)CoarseRole << 8)
            | ((ulong)Flags << 16)
            | ((ulong)B3 << 24)
            | ((ulong)B4 << 32)
            | ((ulong)B5 << 40)
            | ((ulong)B6 << 48)
            | ((ulong)B7 << 56);

        /// <summary>The record read back from its packed form.</summary>
        public static NoteRoleRecord FromPacked(ulong packed) => new(
            (RoleVocabulary)(byte)packed,
            (byte)(packed >> 8),
            (byte)(packed >> 16),
            (byte)(packed >> 24),
            (byte)(packed >> 32),
            (byte)(packed >> 40),
            (byte)(packed >> 48),
            (byte)(packed >> 56));
    }

    /// <summary>The intended relation between a derived note and its source
    /// tone (D124 first amendment: five members ratified, append-only;
    /// <see cref="Merged"/> ratified by ruling C36, 2026-08-09 — "The word
    /// is 'do it'"). Values are persisted: never renumber.</summary>
    public enum SourceRelationKind : byte
    {
        /// <summary>No provenance — the note derives from no source tone. The
        /// default; the weaker "written against given note X" relation every
        /// free note has stays in the engine grids (D124, his answer 3).</summary>
        None = 0,
        /// <summary>The source tone as it stands (pitch preserved at pitch,
        /// duration role preserved).</summary>
        Identical = 1,
        /// <summary>The source tone with its duration proportionally scaled
        /// (the C12 normalizer's operation).</summary>
        Rescaled = 2,
        /// <summary>The source tone transposed (imitation statements, degree
        /// transposition).</summary>
        Transposed = 3,
        /// <summary>The source tone ornamented or decorated — extra tones
        /// stand around it and this note carries its identity.</summary>
        Elaborated = 4,
        /// <summary>The source tone the C23 dead-end loop replaced with the
        /// nearest workable scale tone.</summary>
        ModifiedAtDeadEnd = 5,
        /// <summary>One cantus tone standing for a fused run of same-pitch
        /// source tones (a sub-floor repercussion strike fused into its own
        /// run by the C12 normalizer). The index names the run's FIRST
        /// participating source tone. Ratified by ruling C36 (2026-08-09).</summary>
        Merged = 6,
        /// <summary>The source tone at its pitch, held longer: the chant's note before
        /// its last at a close inside the piece, lengthened to a semibreve so that the
        /// cadence's suspension can be staged against it (ruling C156 ninth amendment).</summary>
        LengthenedForCadence = 7,
        /// <summary>The source tone at its pitch, held longer: the chant's note before the
        /// one of <see cref="LengthenedForCadence"/>, lengthened to a minim or a semibreve
        /// so that the note the cadence's suspension is sung against begins a semibreve
        /// (ruling C156 tenth amendment; an experiment on a switch).</summary>
        LengthenedBeforeCadence = 8,
        /// <summary>The source tone at its pitch, held longer: the chant's last note before a
        /// breath, lengthened to stand out from the notes before it (ruling C212).</summary>
        LengthenedAtABreath = 9,
    }

    /// <summary>
    /// The provenance pair (D124): present only on a note that IS or derives
    /// from a source tone. <see cref="SourceIndex"/> is a plain index into the
    /// composition's FROZEN embedded source (D124.2) — it can be a bare index
    /// because the source is frozen by construction. The default (relation
    /// <see cref="SourceRelationKind.None"/>) is the no-provenance state.
    /// </summary>
    public readonly record struct NoteProvenance(int SourceIndex, SourceRelationKind Relation)
    {
        /// <summary>The no-provenance pair — the default.</summary>
        public static readonly NoteProvenance None = default;

        /// <summary>True when this note carries a source pointer.</summary>
        public bool HasSource => Relation != SourceRelationKind.None;
    }
}

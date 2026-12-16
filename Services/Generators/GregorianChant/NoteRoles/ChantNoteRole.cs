using System;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Cadence;

namespace Zylafaun.Services.Generators.GregorianChant.NoteRoles
{
    // ─────────────────────────────────────────────────────────────────────────
    // The chant vocabulary's typed accessor view over the D124 role record's
    // payload bytes — the chant half of the registry, drafted 2026-08-26 at his
    // order ("wire up the annotations"; fields approved as 1c–4c that day).
    // Mirrors the counterpoint vocabulary's discipline (CounterpointNoteRole):
    // plain bytes, no memory overlay; the view is how a payload is ever read
    // or written; records are written whole at emission.
    //
    // LAYOUT:
    //   B3..B4    The note's ChantNoteFlags (16-bit little-endian) — the
    //             per-note structural knowledge the projection engine built
    //             (boundaries, accents, cadence points, neume attributes,
    //             contour markers). Stored verbatim; the display regenerates
    //             wording from the enum.
    //   B5 bit 0-3  ChantNoteOrigin — which supply route produced this note's
    //             pitch material.
    //   B5 bit 4-5  CadentialEventRole + 1 (0 = the note carries no cadence
    //             role) — the word's cadential standing, recorded only on
    //             notes that carry a cadence flag in B3..B4.
    //   B5 bit 6  This sounding is a repercussion REPETITION (a bistropha/
    //             tristropha tail attack), not a new skeleton pitch.
    //   B5 bit 7  This tone takes the QUICK ornament delivery (D280 second
    //             amendment): an elaboration-inserted tone held at the short
    //             value, its surplus time given to the tone it decorates.
    //   B6        1-based position within the authored cadence-formula region
    //             of the word (the cell spliced after the approach), clamped
    //             to 255. 0 = the note is not inside an authored formula.
    //   B7        ChantMelodicFunction — the note's melodic function summary.
    //
    // The encodings here are part of the SAVED-FILE format from this build on:
    // append-only enums, never renumber, never re-pack.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Which supply route produced a note's pitch material. Values
    /// are persisted: append-only, never renumber.</summary>
    public enum ChantNoteOrigin : byte
    {
        /// <summary>No origin recorded (pre-registry notes, or a path that
        /// does not know its route).</summary>
        Unknown = 0,
        /// <summary>The stochastic walker generated the pitch.</summary>
        StochasticWalker = 1,
        /// <summary>An authored syllable cell supplied the pitch.</summary>
        AuthoredCell = 2,
        /// <summary>A centonization fragment (corpus-derived) supplied the
        /// pitch — single fragment, concatenated cento, or syllabic cento.</summary>
        CorpusFragment = 3,
        /// <summary>The corpus word-query path supplied the pitch: since D374 a whole
        /// word drawn from the WORD STORE (the Realization Vector's Centonization end);
        /// before it, behind the retired quotation switch, a corpus word drawn by shape query.</summary>
        CorpusWordQuery = 4,
        /// <summary>The per-run formula memory replayed a stored motive.</summary>
        FormulaMemoryReplay = 5,
        /// <summary>The engine's deterministic direct-cadence descent built
        /// the pitch (the canonical conjunct tenor-to-cell approach; no
        /// walker draw).</summary>
        CanonicalCadenceDescent = 6,
        /// <summary>The cell elaborator inserted the pitch as an ornament tone
        /// between two authored cell tones (D280 dials; D282 — an inserted
        /// ornament is not an authored tone and must never read as one).</summary>
        ElaborationInserted = 7,
        /// <summary>The word-morphology profile made the word (D294 ninety-fifth
        /// amendment): its shape, its fill and, for a cadence word, its closing figure
        /// drawn from the real chants' figures or the user's cells.</summary>
        WordProfile = 8,
        /// <summary>The note was ADDED after the word's own notes to step it to the mode's
        /// final, because the word must end there and did not (the ForceFinalis closing rule,
        /// <c>SchematicProcessor.ApplyClosurePolicy</c>). D483, 2026-11-10: before it these
        /// notes read as the word's own supply, or as authored cell notes after a cell.</summary>
        FinalisBridge = 9,
        /// <summary>D529 first amendment (2026-11-21): a closing word of one to three notes
        /// taken as a real antiphon wrote it, drawn from the corpus's closing words that follow
        /// the same note the word before ends on (<c>Grammar.ClosingWordsByNoteBefore</c>).</summary>
        CorpusClosingWord = 10,
    }

    /// <summary>A note's melodic-function summary, derived at emission from
    /// the schematic's per-note flags and word context. Values are persisted:
    /// append-only, never renumber.</summary>
    public enum ChantMelodicFunction : byte
    {
        /// <summary>No special function — a free melodic tone.</summary>
        FreeTone = 0,
        /// <summary>The note belongs to a recitation (Sustained) word — a
        /// reciting-tone context.</summary>
        RecitationTone = 1,
        /// <summary>The note belongs to an Opening-category word — intonation
        /// material establishing the modal framework.</summary>
        OpeningTone = 2,
        /// <summary>The note carries a cadence flag — it is the arrival note
        /// of a cadential gesture.</summary>
        CadenceTone = 3,
    }

    /// <summary>
    /// The chant view of a <see cref="NoteRoleRecord"/>: typed reads over the
    /// payload bytes, and the builder that writes a record whole (whole-value
    /// replacement only — D124 first amendment).
    /// </summary>
    public readonly struct ChantNoteRole
    {
        private readonly NoteRoleRecord _record;

        private ChantNoteRole(NoteRoleRecord record) => _record = record;

        /// <summary>The view over <paramref name="record"/>, or null when the
        /// record was not written by the chant vocabulary — reading another
        /// vocabulary's payload through this view is meaningless and refused
        /// at the boundary.</summary>
        public static ChantNoteRole? Read(NoteRoleRecord record)
            => record.Vocabulary == RoleVocabulary.Chant
                ? new ChantNoteRole(record)
                : null;

        /// <summary>The note's structural flags as the projection engine built
        /// them (boundaries, accents, cadence points, neume attributes,
        /// contour markers).</summary>
        public ChantNoteFlags NoteFlags
            => (ChantNoteFlags)(_record.B3 | (_record.B4 << 8));

        /// <summary>Which supply route produced this note's pitch material.</summary>
        public ChantNoteOrigin Origin => (ChantNoteOrigin)(_record.B5 & 0x0F);

        /// <summary>The word's cadential standing, or null when this note
        /// carries no cadence role.</summary>
        public CadentialEventRole? CadentialRole
        {
            get
            {
                int bits = (_record.B5 >> 4) & 0x03;
                return bits == 0 ? null : (CadentialEventRole)(bits - 1);
            }
        }

        /// <summary>True when this sounding is a repercussion repetition (a
        /// bistropha/tristropha tail attack), not a new skeleton pitch.</summary>
        public bool IsRepercussionRepetition => (_record.B5 & 0x40) != 0;

        /// <summary>True when this tone takes the QUICK ornament delivery (D280
        /// second amendment): an elaboration-inserted tone held at the short
        /// value, its surplus time given to the tone it decorates. Always false
        /// on records written before 2026-09-04 (the bit was reserved 0).</summary>
        public bool IsQuickDeliveryOrnament => (_record.B5 & 0x80) != 0;

        /// <summary>1-based position within the word's authored cadence-formula
        /// region, or 0 when the note is not inside an authored formula.</summary>
        public int FormulaPosition => _record.B6;

        /// <summary>The note's melodic-function summary.</summary>
        public ChantMelodicFunction Function => (ChantMelodicFunction)_record.B7;

        /// <summary>Builds the whole chant role record in one value. Every
        /// argument defaults to its none state, so a caller names only what it
        /// means. <paramref name="formulaPosition"/> is clamped to 255 (the
        /// byte's range; positions are informative, not structural).</summary>
        public static NoteRoleRecord Make(
            ChantNoteFlags noteFlags = ChantNoteFlags.None,
            ChantNoteOrigin origin = ChantNoteOrigin.Unknown,
            CadentialEventRole? cadentialRole = null,
            bool isRepercussionRepetition = false,
            int formulaPosition = 0,
            ChantMelodicFunction function = ChantMelodicFunction.FreeTone,
            bool isQuickDeliveryOrnament = false)
        {
            ushort flags = (ushort)noteFlags;
            byte b5 = (byte)(((int)origin & 0x0F)
                             | (((cadentialRole is CadentialEventRole r ? (int)r + 1 : 0) & 0x03) << 4)
                             | (isRepercussionRepetition ? 0x40 : 0)
                             | (isQuickDeliveryOrnament ? 0x80 : 0));
            byte b6 = (byte)Math.Clamp(formulaPosition, 0, byte.MaxValue);
            return new NoteRoleRecord(
                RoleVocabulary.Chant, CoarseRole: 0, Flags: 0,
                B3: (byte)(flags & 0xFF), B4: (byte)(flags >> 8),
                B5: b5, B6: b6, B7: (byte)function);
        }
    }
}

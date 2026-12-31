using System;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;

namespace Zylafaun.Services.Generators.Counterpoint.NoteRoles
{
    // ─────────────────────────────────────────────────────────────────────────
    // The counterpoint vocabulary's typed accessor view over the D124 role
    // record's payload bytes (D124 first amendment: plain bytes, no memory
    // overlay; the view is how a payload is ever read or written).
    //
    // LAYOUT A (his pick, 2026-08-09, "A-definitely"):
    //   B3        DissonanceRole, raw byte value.
    //   B4 low    CadenceRole + 1 (0 = no cadence role) — the +1 keeps the
    //             existing enum untouched while giving the nibble a none state.
    //   B4 bit 4-6 CadenceDevice, raw value (meaningful only with a cadence role).
    //   B4 bit 7  ClosesTheCadence (his ruling 2026-08-21): this tone is the one
    //             the plan CLOSES ON, not a tone performing the role's approach.
    //             The cantizans plan pins two tones — the rising subsemitonium
    //             and the closing tone above it — and both once carried the bare
    //             role name, so an arrival read as though it were the leading
    //             tone. Saved records written before this bit exists read it as
    //             0, so their arrivals still read as approach tones; nothing
    //             re-tags an old audit file.
    //   B5        FigureKind + 1 (0 = no figure membership).
    //   B6..B7    FigureVocabularyIndex, 16-bit little-endian (meaningful only
    //             with a figure kind) — an index into the piece's own figure
    //             vocabulary list, no practical ceiling.
    //
    // LAYOUT B (ruling C106 first amendment, 2026-11-02, his order "all the
    // data, including the rule and fill the record"): the identity of the point
    // of imitation an emitted note belongs to, written into the bits layout A
    // left free. For this vocabulary CoarseRole and Flags are payload from this
    // build on; old records hold zeros there and read as "no entry".
    //   B1 bit 0-4 the point's number (1-based; 0 = no point recorded).
    //   B1 bit 5-7 the entry's ordinal in the point (0 = the first entry).
    //   B2 bit 0-1 ImitationEntryState (0 = the note belongs to no entry).
    //   B2 bit 2   the soggetto's first appearance in the piece.
    //   B2 bit 3   the pre-statement in the breath before the point.
    //   B2 bit 4-7 the entry's distance after the point's start, in given
    //              notes (15 = fifteen or more).
    //   B3 bit 4-6 the point's entry count (7 = seven or more).
    //   B3 bit 7   the refusal code's high bit (bit 5).
    //   B5 bit 3-7 the refusal code's low five bits.
    // The record is full.
    //
    // The encodings here are part of the SAVED-FILE format from this build on:
    // append-only enums, never renumber, never re-pack.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>What became of the planned statement a note belongs to (C106
    /// first amendment). Values are persisted: append-only, never renumber.</summary>
    public enum ImitationEntryState : byte
    {
        /// <summary>The note belongs to no planned entry.</summary>
        None = 0,
        /// <summary>The statement was realized as planned: every planned tone
        /// committed at its planned pitch.</summary>
        Realized = 1,
        /// <summary>The entry was abandoned and the voice sings freely here.</summary>
        Abandoned = 2,
        /// <summary>The entry stands, but its statement was not realized as
        /// planned: some planned tone's pitch differs.</summary>
        Unrealized = 3,
    }

    /// <summary>The identity of the point of imitation a note belongs to, as the
    /// role record carries it (C106 first amendment). <paramref name="Point"/> is
    /// the point's 1-based number; <paramref name="Ordinal"/> the entry's place in
    /// the point's entry order (0 = the first); <paramref name="Count"/> the point's
    /// entry count; <paramref name="Distance"/> the entry's distance after the
    /// point's start in given notes.</summary>
    public readonly record struct ImitationEntryTag(
        int Point, int Ordinal, int Count, int Distance,
        ImitationEntryState State, bool FirstAppearance, bool PreStatement,
        RefusalCode Refusal);

    /// <summary>The dissonance-device identity a note was written as (the
    /// drafted D124 counterpoint registry). <see cref="Unlicensed"/> is a
    /// legal output value — the search sometimes places the least-bad
    /// candidate, and an audit display must be able to say so. Values are
    /// persisted: append-only, never renumber.</summary>
    public enum DissonanceRole : byte
    {
        /// <summary>Consonant, or no dissonance judgment recorded.</summary>
        None = 0,
        PassingTone = 1,
        NeighborTone = 2,
        Cambiata = 3,
        EscapeTone = 4,
        Anticipation = 5,
        Suspension76 = 6,
        Suspension43 = 7,
        Suspension23 = 8,
        Suspension98 = 9,
        /// <summary>A dissonance no rule licensed — the search's recorded
        /// concession, placed as the least-bad candidate.</summary>
        Unlicensed = 10,
        /// <summary>Ruling C153 first amendment (2026-11-22): the consonant
        /// fourth — a long note struck on the weak minim a fourth above the
        /// held lowest voice, held across the strong minim and left by the
        /// step down.</summary>
        ConsonantFourth = 11,
        /// <summary>Ruling C156 eighth amendment (2026-11-26, his "make sure it's in
        /// the annotation data on the notes of the tritone in the cadence"): the
        /// note is one of the two notes of a cadence's tritone — the cadence's
        /// leading note, or the note of another voice that sounds a tritone from it
        /// while it sounds. It stands in place of a passing tone, a neighbor tone or an
        /// unlicensed dissonance read on the same note; a suspension or a consonant
        /// fourth keeps its own name.</summary>
        CadentialTritone = 12,
        /// <summary>Ruling C204 twenty-eighth amendment (2026-12-31): a dissonance the voice
        /// reached by a leap, or struck after a rest, as Gesualdo's voices do
        /// (<c>LeaptDissonanceWriting</c>).</summary>
        LeaptOrAfterRest = 13,
    }

    /// <summary>Maps the treatment grammar's charge rule ids to the persisted
    /// <see cref="DissonanceRole"/> values, and regenerates display wording
    /// from the enum (the charge's Detail sentence is NEVER stored — D124).</summary>
    public static class DissonanceRoleMap
    {
        /// <summary>The device identity a charge rule id names, or
        /// <see cref="DissonanceRole.None"/> for charges that are obligations,
        /// prices, or modifiers rather than device identities.</summary>
        public static DissonanceRole FromRuleId(string ruleId) => ruleId switch
        {
            ModalRuleKeys.PassingTone => DissonanceRole.PassingTone,
            ModalRuleKeys.NeighborTone => DissonanceRole.NeighborTone,
            ModalRuleKeys.Cambiata => DissonanceRole.Cambiata,
            ModalRuleKeys.EscapeTone => DissonanceRole.EscapeTone,
            ModalRuleKeys.Anticipation => DissonanceRole.Anticipation,
            ModalRuleKeys.Suspension76 => DissonanceRole.Suspension76,
            ModalRuleKeys.Suspension43 => DissonanceRole.Suspension43,
            ModalRuleKeys.Suspension23 => DissonanceRole.Suspension23,
            ModalRuleKeys.Suspension98 => DissonanceRole.Suspension98,
            ModalRuleKeys.UnlicensedDissonance => DissonanceRole.Unlicensed,
            // C153 first amendment: the consonant fourth is its own device; the
            // passing crotchet and the ascending passing minim on the weak minim
            // are passing tones.
            ModalRuleKeys.ConsonantFourth => DissonanceRole.ConsonantFourth,
            ModalRuleKeys.PassingCrotchetOnWeakMinim => DissonanceRole.PassingTone,
            ModalRuleKeys.AscendingPassingMinim => DissonanceRole.PassingTone,
            _ => DissonanceRole.None,
        };

        /// <summary>Display wording, regenerated from the enum at read time.</summary>
        public static string DisplayName(DissonanceRole role) => role switch
        {
            DissonanceRole.PassingTone => "passing tone",
            DissonanceRole.NeighborTone => "neighbor tone",
            DissonanceRole.Cambiata => "cambiata",
            DissonanceRole.EscapeTone => "escape tone",
            DissonanceRole.Anticipation => "anticipation",
            DissonanceRole.Suspension76 => "suspension 7-6",
            DissonanceRole.Suspension43 => "suspension 4-3",
            DissonanceRole.Suspension23 => "suspension 2-3",
            DissonanceRole.Suspension98 => "suspension 9-8",
            DissonanceRole.Unlicensed => "unlicensed dissonance",
            DissonanceRole.ConsonantFourth => "consonant fourth",
            DissonanceRole.CadentialTritone => "tritone of the cadence",
            DissonanceRole.LeaptOrAfterRest => "dissonance entered by a leap or after a rest",
            _ => "consonant",
        };
    }

    /// <summary>
    /// The counterpoint view of a <see cref="NoteRoleRecord"/>: typed reads
    /// over the payload bytes, and the builder that writes a record whole
    /// (whole-value replacement only — D124 first amendment).
    /// </summary>
    public readonly struct CounterpointNoteRole
    {
        private readonly NoteRoleRecord _record;

        private CounterpointNoteRole(NoteRoleRecord record) => _record = record;

        /// <summary>The view over <paramref name="record"/>, or null when the
        /// record was not written by the counterpoint vocabulary — reading
        /// another vocabulary's payload through this view is meaningless and
        /// refused at the boundary.</summary>
        public static CounterpointNoteRole? Read(NoteRoleRecord record)
            => record.Vocabulary == RoleVocabulary.Counterpoint
                ? new CounterpointNoteRole(record)
                : null;

        /// <summary>The dissonance-device identity, <see cref="DissonanceRole.None"/>
        /// when consonant or unjudged.</summary>
        public DissonanceRole Dissonance => (DissonanceRole)(_record.B3 & 0x0F);

        /// <summary>The cadence role this note carries under an active cadence
        /// plan, or null when it carries none.</summary>
        public CadenceRole? Cadence
        {
            get
            {
                int nibble = _record.B4 & 0x0F;
                return nibble == 0 ? null : (CadenceRole)(nibble - 1);
            }
        }

        /// <summary>The cadence device (meaningful only when <see cref="Cadence"/>
        /// is non-null).</summary>
        public CadenceDevice Device => (CadenceDevice)((_record.B4 >> 4) & 0x07);

        /// <summary>True when this tone is the one its cadence plan CLOSES ON
        /// — the target the approach moves to, not a tone performing the
        /// role's own motion (meaningful only when <see cref="Cadence"/> is
        /// non-null).</summary>
        public bool ClosesTheCadence => (_record.B4 & 0x80) != 0;

        /// <summary>The figure-vocabulary membership kind, or null when this
        /// note belongs to no planned figure statement.</summary>
        public FigureKind? Figure
            => (_record.B5 & 0x07) == 0 ? null : (FigureKind)((_record.B5 & 0x07) - 1);

        /// <summary>The index into the piece's own figure vocabulary list
        /// (meaningful only when <see cref="Figure"/> is non-null).</summary>
        public int FigureIndex => _record.B6 | (_record.B7 << 8);

        /// <summary>The point of imitation this note belongs to (layout B), or
        /// null when it belongs to no planned entry — every record written
        /// before the C106 first amendment reads null here.</summary>
        public ImitationEntryTag? Entry
        {
            get
            {
                var state = (ImitationEntryState)(_record.Flags & 0x03);
                if (state == ImitationEntryState.None) return null;
                int refusal = ((_record.B3 >> 7) & 0x01) << 5 | (_record.B5 >> 3);
                return new ImitationEntryTag(
                    Point: _record.CoarseRole & 0x1F,
                    Ordinal: _record.CoarseRole >> 5,
                    Count: (_record.B3 >> 4) & 0x07,
                    Distance: _record.Flags >> 4,
                    State: state,
                    FirstAppearance: (_record.Flags & 0x04) != 0,
                    PreStatement: (_record.Flags & 0x08) != 0,
                    Refusal: (RefusalCode)refusal);
            }
        }

        /// <summary>Builds the whole counterpoint role record in one value.
        /// Every argument defaults to its none state, so a caller names only
        /// what it means. <paramref name="figureIndex"/> is ignored without a
        /// <paramref name="figure"/> kind and must fit 16 bits with one.
        /// <paramref name="entry"/> (layout B) writes the point-of-imitation
        /// identity; its point is clamped to 31, its distance to 15 and its
        /// count to 7, the layout's widths.</summary>
        public static NoteRoleRecord Make(
            DissonanceRole dissonance = DissonanceRole.None,
            CadenceRole? cadence = null,
            CadenceDevice device = CadenceDevice.None,
            FigureKind? figure = null,
            int figureIndex = 0,
            bool closesTheCadence = false,
            ImitationEntryTag? entry = null)
        {
            byte b4 = (byte)(((cadence is CadenceRole c ? (int)c + 1 : 0) & 0x0F)
                             | (((int)device & 0x07) << 4)
                             | (closesTheCadence && cadence is not null ? 0x80 : 0));
            byte b5 = (byte)(figure is FigureKind f ? (int)f + 1 : 0);
            int index = figure is null ? 0 : figureIndex;
            if (index < 0 || index > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(figureIndex), index,
                    "the figure vocabulary index must fit 16 bits");
            byte coarse = 0, flags = 0, b3 = (byte)((int)dissonance & 0x0F);
            if (entry is { State: not ImitationEntryState.None } e)
            {
                int point = Math.Clamp(e.Point, 0, 31);
                int ordinal = Math.Clamp(e.Ordinal, 0, 7);
                int count = Math.Clamp(e.Count, 0, 7);
                int distance = Math.Clamp(e.Distance, 0, 15);
                int refusal = (int)e.Refusal & 0x3F;
                coarse = (byte)(point | (ordinal << 5));
                flags = (byte)((int)e.State
                               | (e.FirstAppearance ? 0x04 : 0)
                               | (e.PreStatement ? 0x08 : 0)
                               | (distance << 4));
                b3 |= (byte)((count << 4) | ((refusal >> 5) << 7));
                b5 |= (byte)((refusal & 0x1F) << 3);
            }
            return new NoteRoleRecord(
                RoleVocabulary.Counterpoint, CoarseRole: coarse, Flags: flags,
                B3: b3, B4: b4, B5: b5,
                B6: (byte)(index & 0xFF), B7: (byte)(index >> 8));
        }
    }
}

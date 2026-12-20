using System.Collections.Generic;

namespace Zylafaun.Models
{
    // ─────────────────────────────────────────────────────────────────────────
    // D508 third and fourth amendments (2026-11-15). What the counterpoint engine
    // used in writing a piece, recorded on the nodes of the piece's generative tree
    // as named fields (his choice over text lines: "named fields on the node"), each
    // on the PARENT of what it was used to make (his principle: "if the information
    // is used in constructing a child node, it belongs in the parent node"):
    //   - the CANTUS, which every voice's branch grows from (D597; the root until then),
    //     holds the plan every voice was written from, one PlanSectionRecord per section;
    //   - each voice's PHRASE node holds what governed that voice's notes in that
    //     phrase, one VoicePhraseRecord.
    // Plain data: written once when the piece is composed, saved with the tree,
    // read by the Navigator's contents box. Times are chronons from the piece's
    // start; pitches are MIDI numbers.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One section of the plan (a point of imitation), common to every voice.</summary>
    public sealed class PlanSectionRecord
    {
        /// <summary>The section's number in the piece, from 1.</summary>
        public int Number { get; set; }
        /// <summary>Where the section begins, and how long it is — the place the given
        /// melody was cut to make it.</summary>
        public ulong Start { get; set; }
        public ulong Length { get; set; }
        /// <summary>The subject's notes, as first stated.</summary>
        public List<int> SubjectPitches { get; set; } = new();
        /// <summary>Where the subject came from, in words the engine supplies (for
        /// example "the given melody's notes at the head of the section").</summary>
        public string SubjectSource { get; set; } = string.Empty;
        /// <summary>The tone the section closes on.</summary>
        public int ClosingTone { get; set; }
        /// <summary>True where the given melody itself states the subject first.</summary>
        public bool GivenMelodyStatesSubjectFirst { get; set; }
    }

    /// <summary>What governed one voice's notes in one phrase.</summary>
    public sealed class VoicePhraseRecord
    {
        /// <summary>The number of the section of the Cantus this phrase was made from, from 1.</summary>
        public int Section { get; set; }
        /// <summary>True where the voice enters with the section's subject; false where
        /// it is free in this phrase.</summary>
        public bool EntersWithSubject { get; set; }
        /// <summary>Where its statement of the subject begins; null when it is free.</summary>
        public ulong? EntryStart { get; set; }
        /// <summary>Its first subject note against the subject's first note as first
        /// stated, in semitones (0 = the same pitch, 7 = a fifth above, −12 = an octave
        /// below); null when it is free.</summary>
        public int? EntryIntervalSemitones { get; set; }
        /// <summary>Its part in the close, in the engine's own name for it; null when
        /// it has none planned.</summary>
        public string? PartInClose { get; set; }
        /// <summary>True where the search could not write the planned entry and wrote
        /// the voice freely.</summary>
        public bool EntryDropped { get; set; }
        /// <summary>True where the search could not write the planned close and wrote
        /// the voice's close freely.</summary>
        public bool CloseDropped { get; set; }
    }
}

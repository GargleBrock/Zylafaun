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
    // D508 ninth and tenth amendments (2026-12-22, his "If it's information that all
    // voices share, it should be in a node whose time domain is the entire composition",
    // and his "Yes, build it with that placement"):
    //   - the ROOT holds the mode, one PieceModeRecord: the Cantus itself was composed in it;
    //   - the CANTUS also holds the three sets of preferences the voices' notes were chosen
    //     by, one VoicePreferencesRecord each, and the order the voices were composed in.
    // D597 first amendment (2026-12-23): each phrase stands on the SECTION it was made from,
    // and no voice made from the Cantus has a node of its own:
    //   - the CANTUS holds, for each voice, what it keeps for the whole piece, one VoiceRecord:
    //     its name, its role, and its range and place among the voices (one
    //     VoiceRangeAndPlaceRecord); its place says which of the three sets is its.
    // Plain data: written once when the piece is composed, saved with the tree,
    // read by the Navigator's contents box. Times are chronons from the piece's
    // start; pitches are MIDI numbers.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The mode a piece was composed in, held by the root of its tree.</summary>
    public sealed class PieceModeRecord
    {
        /// <summary>The mode's name, a plagal mode under its Hypo- name: "Aeolian", "Hypodorian".</summary>
        public string Mode { get; set; } = string.Empty;
        /// <summary>The mode's final, by its note name: "A", "Bb".</summary>
        public string Final { get; set; } = string.Empty;
    }

    /// <summary>A voice's place among the voices that sound, by the height of its range: the
    /// highest, the lowest, or one between them.</summary>
    public enum VoicePlace
    {
        Top,
        Inner,
        Bottom,
    }

    /// <summary>
    /// What the notes of the voices standing in one place were chosen by: how much each note
    /// length was favoured, and the price of each kind of move from note to note. The Cantus
    /// holds three, for the top voice, the inner voices and the bottom voice.
    /// </summary>
    public sealed class VoicePreferencesRecord
    {
        /// <summary>The voices these are the preferences of.</summary>
        public VoicePlace Place { get; set; }

        /// <summary>The factor on the weight each note length has for every voice alike: above 1
        /// the length comes more often in these voices, below 1 more rarely.</summary>
        public double CrotchetFactor { get; set; }
        public double MinimFactor { get; set; }
        public double DottedMinimFactor { get; set; }
        public double SemibreveFactor { get; set; }
        public double DottedSemibreveFactor { get; set; }
        public double BreveFactor { get; set; }

        /// <summary>The price of each kind of move from the note before: the lower the price,
        /// the more the move is preferred. The style's price for every voice and its price for
        /// these voices, added, as the search adds them.</summary>
        public double SameNotePrice { get; set; }
        public double StepPrice { get; set; }
        public double ThirdPrice { get; set; }
        public double LargerLeapPrice { get; set; }
    }

    /// <summary>
    /// D597 first amendment (2026-12-23): what one voice made from the Cantus keeps for the whole
    /// piece. The Cantus holds one for each such voice; the voice's phrases stand on the sections
    /// they were made from, and carry its name and its <see cref="BranchIndex"/>.
    /// </summary>
    public sealed class VoiceRecord
    {
        /// <summary>The voice's number, the branch number of every one of its nodes.</summary>
        public int BranchIndex { get; set; }
        /// <summary>The voice's name: its staff's, once the voice stands on one.</summary>
        public string Name { get; set; } = string.Empty;
        /// <summary>What the voice is in the structure: "Free voice 1 (above)", "Cantus voice".</summary>
        public string Role { get; set; } = string.Empty;
        /// <summary>Its range and its place among the voices; null where none was recorded.</summary>
        public VoiceRangeAndPlaceRecord? RangeAndPlace { get; set; }
    }

    /// <summary>One voice's range and its place among the voices.</summary>
    public sealed class VoiceRangeAndPlaceRecord
    {
        /// <summary>The lowest and the highest note of the range drawn for the voice.</summary>
        public int LowestPitch { get; set; }
        public int HighestPitch { get; set; }
        /// <summary>The voice's number counted from the highest, 1; every voice that sounds is
        /// counted, those that stood in the score too.</summary>
        public int NumberFromTheTop { get; set; }
        /// <summary>Which of the Cantus's three sets of preferences the voice was composed by.</summary>
        public VoicePlace Place { get; set; }
    }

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
        /// <summary>True where the search gave up the planned entry and wrote the voice
        /// freely there (D508 seventh amendment).</summary>
        public bool EntryDropped { get; set; }
        /// <summary>True where the entry stands but some of its planned notes were not
        /// written at their planned pitch (D508 eighth amendment).</summary>
        public bool EntryNotAllAtPlannedPitch { get; set; }
        /// <summary>How many notes were planned for the voice's part in the close; 0 when it
        /// has none, or was planned silent there (D508 eighth amendment).</summary>
        public int CloseNotesPlanned { get; set; }
        /// <summary>How many of them were written at their planned pitch (D508 eighth
        /// amendment). None, with some planned, where the search gave the close up or wrote
        /// none of its notes at its planned pitch (the seventh amendment's "none of its notes
        /// was written").</summary>
        public int CloseNotesAtPlannedPitch { get; set; }
    }
}

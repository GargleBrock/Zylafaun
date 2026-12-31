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

    /// <summary>
    /// D583 sixth amendment (2026-12-25, his words: "A generated piece should store its agent's
    /// style. A generated piece should store all the parameters necessary to reproduce the style
    /// it generated so that the user can go back and apply the same generator over the same
    /// passage with different seeds"): the generator a piece was composed by, held by the ROOT
    /// of its tree beside the mode. The agent whole, as the agents' file writes it (so it stays
    /// true after the stored agent is changed or deleted); the style; every value of the style
    /// that stood changed from the value the program ships; the seed; and, where the agent was
    /// applied over a passage of a score, the passage and its staves.
    /// </summary>
    public sealed class GeneratorRecord
    {
        /// <summary>The kind of generator: "Counterpoint agent".</summary>
        public string Kind { get; set; } = string.Empty;
        /// <summary>The agent's name when it composed the piece.</summary>
        public string AgentName { get; set; } = string.Empty;
        /// <summary>The style the agent writes in, never a collection's name: "Palestrina".
        /// Empty where the agent was saved with none.</summary>
        public string Style { get; set; } = string.Empty;
        /// <summary>The seed the piece was composed from.</summary>
        public long Seed { get; set; }
        /// <summary>The agent itself, every setting of it.</summary>
        public Zylafaun.Services.Generators.Counterpoint.CounterpointStyleAgentDto? Agent { get; set; }
        /// <summary>The values of the style that stood changed from those the program ships when
        /// the piece was composed (the user's changes in the Style Library, and those the style
        /// follows from the style it began as a copy of), by the Style Library's own names.</summary>
        public List<StyleValueRecord> StyleValuesChanged { get; set; } = new();
        /// <summary>How many values the style holds in all, the changed ones among them.</summary>
        public int StyleValueCount { get; set; }
        /// <summary>D583 seventh amendment (2026-12-25, his "Stored values should be used"): EVERY
        /// value of the style as it stood in force when the piece was composed, by the Style
        /// Library's names, each as text; so the style can be put in force again as it was, whatever
        /// the Style Library holds by then and whatever the program has come to ship. Null in a
        /// piece generated on the morning of 2026-12-25, which holds the changed values only.</summary>
        public Dictionary<string, string>? StyleValues { get; set; }
        /// <summary>The user's own figures the style used when the piece was composed (ruling C204 twenty-second amendment), copied from
        /// the list of figures; so the piece can be composed again whatever has become of them there. Null where it used none.</summary>
        public List<Zylafaun.Services.Generators.Counterpoint.Figures.EnteredFigure>? EnteredFigures { get; set; }
        /// <summary>The melody the voices were composed on: its name, and whether the generator
        /// commissioned it from the seed or it was given.</summary>
        public string GivenMelody { get; set; } = string.Empty;
        public bool GivenMelodyCommissionedFromTheSeed { get; set; }
        /// <summary>The program that composed it, by its build time, and when.</summary>
        public string ProgramBuilt { get; set; } = string.Empty;
        public string ComposedUtc { get; set; } = string.Empty;
        /// <summary>Where the agent was applied over a passage of a score: the passage's start and
        /// length in the score's time, the staves the voices were written on and the staff of the
        /// melody, by channel. Null for a piece composed whole (the Studio's Audit).</summary>
        public ulong? PassageStart { get; set; }
        public ulong? PassageLength { get; set; }
        public List<int>? StavesWritten { get; set; }
        public int? MelodyStaff { get; set; }
    }

    /// <summary>One value of a style by its name in the Style Library, and the value as text.</summary>
    public sealed class StyleValueRecord
    {
        public string Path { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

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
        /// <summary>The soggetto's notes, as first stated.</summary>
        public List<int> SoggettoPitches { get; set; } = new();
        /// <summary>Where the soggetto came from, in words the engine supplies (for
        /// example "the given melody's notes at the head of the section").</summary>
        public string SoggettoSource { get; set; } = string.Empty;
        /// <summary>D508 eleventh amendment (2026-12-25): the phrase of the Cantus the soggetto was
        /// taken from; null where no soggetto was planned.</summary>
        public SoggettoPhraseRecord? SoggettoPhrase { get; set; }
        /// <summary>True where the section has a soggetto and no voice was planned to enter with
        /// it: every voice is free there.</summary>
        public bool NoVoiceEntersWithSoggetto { get; set; }
        /// <summary>The tone the section closes on.</summary>
        public int ClosingTone { get; set; }
        /// <summary>True where the given melody itself states the soggetto first.</summary>
        public bool GivenMelodyStatesSoggettoFirst { get; set; }
    }

    /// <summary>
    /// D508 eleventh amendment (2026-12-25, his "Yes, and it should display the phrase in notation
    /// on the surface of the node when it is brought forward"): the phrase of the Cantus a
    /// section's soggetto was taken from, with its notes, and which of them are the soggetto.
    /// </summary>
    public sealed class SoggettoPhraseRecord : INotatedPhrase
    {
        /// <summary>The phrase's number in the Cantus, from 1.</summary>
        public int Phrase { get; set; }
        /// <summary>The number of the phrase the soggetto ends in: <see cref="Phrase"/> itself,
        /// or a later one where the soggetto runs on past the phrase's end.</summary>
        public int LastPhrase { get; set; }
        /// <summary>Every note of the phrase (of both, where there are two), in time order.</summary>
        public List<CantusNoteRecord> Notes { get; set; } = new();
        /// <summary>The number, among <see cref="Notes"/>, of the soggetto's first note, from 1.</summary>
        public int SoggettoFirstNote { get; set; }
        /// <summary>How many notes the soggetto has.</summary>
        public int SoggettoNoteCount { get; set; }

        string INotatedPhrase.Title => $"Phrase {Phrase} of the Cantus";
        IReadOnlyList<NotatedNote> INotatedPhrase.Notes => Notes.ConvertAll(n => new NotatedNote(n.Start, n.Length, n.Pitch));
        bool INotatedPhrase.IsOfTheSoggetto(int note) => note >= SoggettoFirstNote - 1 && note < SoggettoFirstNote - 1 + SoggettoNoteCount;
    }

    /// <summary>One note of the Cantus, at its place in the Cantus as the composer read it.</summary>
    public sealed class CantusNoteRecord
    {
        public ulong Start { get; set; }
        public ulong Length { get; set; }
        public int Pitch { get; set; }
    }

    /// <summary>What governed one voice's notes in one phrase.</summary>
    public sealed class VoicePhraseRecord
    {
        /// <summary>The number of the section of the Cantus this phrase was made from, from 1.</summary>
        public int Section { get; set; }
        /// <summary>True where an entry with the section's soggetto was planned for the voice; false
        /// where it was planned free. What its notes hold is read from the score (D508 sixteenth
        /// amendment, <c>VoicePhraseNotes.EntriesIn</c>).</summary>
        public bool EntersWithSoggetto { get; set; }
        /// <summary>Where its statement of the soggetto begins; null when it is free.</summary>
        public ulong? EntryStart { get; set; }
        /// <summary>Its first soggetto note against the soggetto's first note as first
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

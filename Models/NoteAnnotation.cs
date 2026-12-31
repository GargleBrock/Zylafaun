using System;
using System.Collections.Generic;

namespace Zylafaun.Models
{
    // ─────────────────────────────────────────────────────────────────────────
    // The FULL per-note annotation record (ruling C50, 2026-08-16, and its
    // amendments): the complete decision context of one generator-emitted
    // note, captured at emission against the committed texture and persisted
    // in the composition file.
    //
    // Two regimes share this ONE record (C50 second amendment): the
    // pedagogical fields are a proper subset of the whole, and leaving the
    // debugging regime hides the debugging fields in DISPLAY — it never
    // changes the store. The field classification lives at the display site
    // (EventPropertiesDialog), not here.
    //
    // The record is written ONCE at generation and never rewritten (C50 third
    // amendment): in asset/audit mode user edits are transient, so an edited
    // note simply disagrees with its record — GeneratedPitch and
    // GeneratedStartChronons make that disagreement detectable by comparison
    // (C50 item 6b). The deployed-composition case is ISS-168.
    //
    // Unlike the 8-byte NoteRoleRecord this is a reference-typed record held
    // by the note (null = no record): the user ruled size is no concern and
    // capture is a switch ("I don't care if it reaches many megabytes, so
    // that's a choice the user has to make" — C50 second amendment, item 4a).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>What bound the emitted pitch at its placement: a plan pin, or
    /// nothing (the search's own free draw). Values are persisted: append-only,
    /// never renumber.</summary>
    public enum NoteBindingKind : byte
    {
        /// <summary>No plan pinned this pitch — the search chose it freely
        /// under the rules and weights.</summary>
        FreeDraw = 0,
        /// <summary>The cadence plan pinned this pitch (an approach, close,
        /// or suspension-chain tone).</summary>
        CadencePin = 1,
        /// <summary>The imitation plan pinned this pitch (a statement tone,
        /// breath tone, or interior adherence pin).</summary>
        ImitationPin = 2,
        /// <summary>Ruling C50 fifth amendment (2026-12-15): a note of the cadence's formula
        /// (ruling C188): the plan named the note, and the search chose its octave or its
        /// rhythm.</summary>
        CadenceFormula = 3,
        /// <summary>C50 eleventh amendment: the style's own rule gives the note (Early organum);
        /// nothing was searched for.</summary>
        StylesRule = 4,
        /// <summary>C50 eleventh amendment: a note of the chant itself.</summary>
        Chant = 5,
        /// <summary>D608 third amendment: drawn with the chances counted in the style's own pieces (Lully's style).</summary>
        StylesChances = 6,
    }

    // Ruling C50 fifth amendment (2026-12-15; his "The attributes should say something about
    // the function of the notes"): what a note does in a cadence, and which kind of cadence it
    // is. Read from the finished music (CadenceNoteReader), not from the plan, so a cadence the
    // search did not complete is never called complete.

    /// <summary>Where in its cadence a note stands. Persisted: append-only.</summary>
    public enum NoteCadencePlace : byte
    {
        /// <summary>Before the last note that leads to the arrival.</summary>
        Approach = 1,
        /// <summary>The voice's last note before the arrival.</summary>
        LastBeforeArrival = 2,
        /// <summary>Struck at the arrival: the cadence's final event.</summary>
        Arrival = 3,
        /// <summary>Struck before the arrival and still sounding at it.</summary>
        HeldOverArrival = 4,
        /// <summary>Struck after the arrival, before the cadence's last given note ends.</summary>
        AfterArrival = 5,
    }

    /// <summary>The kind of cadence, by how the lowest voice comes to the arrival; the last two
    /// by whether an added voice meets the chant there.
    /// Persisted: append-only.</summary>
    public enum NoteCadenceKind : byte
    {
        /// <summary>No voice comes to the goal note in any of the ways below.</summary>
        NotCompleted = 0,
        /// <summary>The lowest voice falls a fifth or rises a fourth onto the goal note.</summary>
        LowestFromTheFifth = 1,
        /// <summary>The lowest voice falls a fourth or rises a fifth onto the goal note.</summary>
        LowestFromTheFourth = 2,
        /// <summary>The lowest voice steps down a whole tone onto the goal note.</summary>
        LowestStepsDownAWholeTone = 3,
        /// <summary>The lowest voice steps down a semitone onto the goal note.</summary>
        LowestStepsDownASemitone = 4,
        /// <summary>The lowest voice is the one that rises by step onto the goal note.</summary>
        LowestRisesByStep = 5,
        /// <summary>Another voice steps onto the goal note; the lowest goes to another note.</summary>
        LowestGoesElsewhere = 6,
        /// <summary>The lowest voice comes to the goal note in some other way.</summary>
        LowestByAnotherWay = 7,
        /// <summary>Early organum: an added voice and the chant come together in unison (C50
        /// eleventh amendment).</summary>
        Occursus = 8,
        /// <summary>The chant alone comes to its close, over a drone or over an added voice that
        /// does not meet it (C50 eleventh amendment).</summary>
        Clausula = 9,
        /// <summary>Tonal music: the phrase ends on the dominant of its key, with the dominant's root in the lowest
        /// voice (D608 third amendment).</summary>
        HalfCadence = 10,
    }

    /// <summary>The key a cadence of tonal music stands in (D608 third amendment): its tonic on the line of fifths, C = 0,
    /// G = 1, F = -1, and its mode.</summary>
    public sealed record CadenceKey(int TonicFifths, bool Minor)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public int TonicPitchClass => ((TonicFifths * 7 % 12) + 12) % 12;

        /// <summary>"G minor".</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string Name => $"{NameOf(TonicPitchClass)} {(Minor ? "minor" : "major")}";

        /// <summary>The name of a note as it is spelled in or near the key: "F sharp", "B flat".</summary>
        public string NameOf(int pitchClass)
        {
            for (int fifths = TonicFifths - 5; fifths <= TonicFifths + 6; fifths++)
                if (((fifths * 7 - pitchClass) % 12 + 12) % 12 == 0)
                {
                    int place = fifths + 1, sharps = (int)Math.Floor(place / 7.0);
                    return "FCGDAEB"[place - (7 * sharps)] + (sharps switch { 0 => "", 1 => " sharp", -1 => " flat", > 1 => " double sharp", _ => " double flat" });
                }
            throw new ArgumentOutOfRangeException(nameof(pitchClass));
        }
    }

    /// <summary>What the note's voice does at the arrival. Persisted: append-only.</summary>
    public enum NoteCadenceVoicePart : byte
    {
        /// <summary>The voice is silent at the arrival.</summary>
        Rests = 0,
        /// <summary>It rises by step onto the goal note.</summary>
        RisesByStep = 1,
        /// <summary>It falls by step onto the goal note.</summary>
        FallsByStep = 2,
        /// <summary>It comes to the goal note in another way.</summary>
        ReachesTheGoal = 3,
        /// <summary>It strikes another note of the arrival's chord.</summary>
        StrikesAnotherNote = 4,
        /// <summary>It holds a note over the arrival.</summary>
        HoldsOver = 5,
    }

    /// <summary>One note's place in a cadence (C50 fifth amendment).</summary>
    public sealed record NoteCadenceRecord(
        /// <summary>The cadence's number in the piece, from 1, in order of arrival.</summary>
        int Number,
        NoteCadencePlace Place,
        NoteCadenceKind Kind,
        /// <summary>Whether a voice of the cadence rises by step onto the goal note.</summary>
        bool AVoiceRisesByStep,
        /// <summary>Whether the rising voice's goal note was first held as a suspension.</summary>
        bool Suspension,
        /// <summary>Whether the cadence was planned as a full one; of an occursus and a clausula,
        /// whether it ends a phrase and does not stand inside one.</summary>
        bool Full,
        /// <summary>Whether the cadence is turned away from its goal.</summary>
        bool Evaded,
        /// <summary>Whether it is the piece's last cadence.</summary>
        bool EndsThePiece,
        /// <summary>Whether it stands where a voice's line ends, not at a phrase's end.</summary>
        bool AtALineEnding,
        /// <summary>The goal note's pitch class, 0 = C.</summary>
        int GoalPitchClass,
        /// <summary>The goal note's height above the mode's final, 0 to 11 semitones; in tonal music above
        /// the piece's tonic.</summary>
        int GoalAboveFinal,
        NoteCadenceVoicePart VoicePart,
        /// <summary>What the voice sounds at the arrival, 0 to 11 semitones above the goal
        /// note's name; -1 = it rests.</summary>
        int ArrivalAboveGoal,
        /// <summary>Whether the voice was planned to sing on through this cadence.</summary>
        bool SingsThrough,
        /// <summary>How many of its voice's notes the note stands before the arrival; 0 from
        /// the arrival on.</summary>
        int NotesBeforeArrival,
        /// <summary>The key the cadence stands in, in tonal music; null in modal music.</summary>
        CadenceKey? Key = null);

    /// <summary>One treatment-grammar charge as it stood at emission: the
    /// rule id (a key from the closed ModalRuleKeys set, stored as its string
    /// — C50 item 5b) and the base penalty the grammar attached. The
    /// free-text Detail sentence is never stored (D124); display wording is
    /// regenerated from the rule id.
    /// <para><paramref name="AgainstHeldTone"/> (ruling C117, 2026-11-05):
    /// the charge is a suspension's price levied on this note's STRIKE
    /// against another voice's held tone — the dissonance is that held
    /// tone's, not this note's (C101), so the entry names the figure this
    /// note is the agent of and confers no device on it. Appended to the
    /// record; files written before it read false.</para></summary>
    public sealed record NoteChargeEntry(string RuleId, double Penalty, bool AgainstHeldTone = false);

    /// <summary>
    /// The full annotation record of one generator-emitted note (C50). All
    /// fields describe the note AS GENERATED, judged against the whole
    /// committed texture at emission.
    /// </summary>
    public sealed record NoteAnnotationRecord(
        /// <summary>The pitch as generated — an edit is detected by
        /// comparison with the note's current pitch.</summary>
        int GeneratedPitch,
        /// <summary>The absolute start as generated, in chronons.</summary>
        long GeneratedStartChronons,
        /// <summary>The length as generated, in chronons.</summary>
        long GeneratedLengthChronons,
        /// <summary>What bound the pitch (pedagogical field).</summary>
        NoteBindingKind Binding,
        /// <summary>The rhythm shape governing the given note this attack
        /// sits in, as the engine's GivenNoteRhythm enum value; 255 = none
        /// decided (a static species voice, or no shape). Stored as a plain
        /// byte so the model layer needs no engine reference; the display
        /// site maps it to its name (pedagogical field).</summary>
        byte ShapeDrawn,
        /// <summary>The index of the given (rhythm-bearing) voice's note this
        /// note's attack sits inside, or −1 (pedagogical field). In free
        /// fabric the given is the form-plan scaffold.</summary>
        int WrittenAgainstGiven,
        /// <summary>The sonority oracle's tension for the whole committed
        /// vertical at this note's attack (debugging field).</summary>
        double TensionAtAdmission,
        /// <summary>The tension ceiling the run was judged under (debugging
        /// field).</summary>
        double TensionCeiling,
        /// <summary>Every treatment-grammar charge naming THIS note: its own
        /// strike charges, then the exit-revealed charges collected at its
        /// next attack (the same attribution split as the emitted device
        /// role). Empty = judged clean (debugging field).</summary>
        IReadOnlyList<NoteChargeEntry> Charges,
        /// <summary>The note's place in a cadence; null = it stands in none (C50 fifth
        /// amendment).</summary>
        NoteCadenceRecord? Cadence = null,
        /// <summary>The phrase the note lies in, from 1; 0 = not recorded.</summary>
        int Phrase = 0,
        /// <summary>The note's height above the mode's final, 0 to 11 semitones; -1 = not
        /// recorded.</summary>
        int AboveFinal = -1,
        /// <summary>Semitones from the lowest voice sounding when the note is struck up to the
        /// note; 0 = a unison with it; -1 = the note is the lowest; -2 = not recorded; -3 = no
        /// other voice sounds.</summary>
        int AboveLowestVoice = -2)
    {
        /// <summary>Whether the note now differs from its generated state —
        /// the C50 item-6b comparison, callable wherever the current values
        /// are at hand.</summary>
        public bool DisagreesWith(int currentPitch, long currentStartChronons)
            => currentPitch != GeneratedPitch
               || currentStartChronons != GeneratedStartChronons;

        /// <summary>Value equality including the charge list ELEMENT-WISE.
        /// The compiler-written record equality compares the list by
        /// reference, which made two identical solves' emitted events compare
        /// unequal and broke every determinism pin that compares VoiceEvents
        /// (found 2026-08-16, thirteen pins red on the first build). Two
        /// records with the same fields and the same charges are the same
        /// record.</summary>
        public bool Equals(NoteAnnotationRecord? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            if (GeneratedPitch != other.GeneratedPitch
                || GeneratedStartChronons != other.GeneratedStartChronons
                || GeneratedLengthChronons != other.GeneratedLengthChronons
                || Binding != other.Binding
                || ShapeDrawn != other.ShapeDrawn
                || WrittenAgainstGiven != other.WrittenAgainstGiven
                || TensionAtAdmission != other.TensionAtAdmission
                || TensionCeiling != other.TensionCeiling
                || Cadence != other.Cadence
                || Phrase != other.Phrase
                || AboveFinal != other.AboveFinal
                || AboveLowestVoice != other.AboveLowestVoice
                || Charges.Count != other.Charges.Count)
                return false;
            for (int i = 0; i < Charges.Count; i++)
                if (Charges[i] != other.Charges[i]) return false;
            return true;
        }

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(GeneratedPitch);
            hash.Add(GeneratedStartChronons);
            hash.Add(GeneratedLengthChronons);
            hash.Add(Binding);
            hash.Add(ShapeDrawn);
            hash.Add(WrittenAgainstGiven);
            hash.Add(TensionAtAdmission);
            hash.Add(TensionCeiling);
            hash.Add(Cadence);
            hash.Add(Phrase);
            hash.Add(AboveFinal);
            hash.Add(AboveLowestVoice);
            foreach (var charge in Charges) hash.Add(charge);
            return hash.ToHashCode();
        }
    }
}

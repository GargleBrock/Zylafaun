using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Axis 1 — Idiom: the grammar of legal sound, as a swappable ruleset.
    //
    // The engine knows nothing about which rules exist or how hard each is; it
    // only asks the idiom to SCORE a candidate placement and to supply register
    // defaults and cadence shapes. All musical theory lives behind this seam
    // (MANDATORY_READING §7: no hardcoded theory in the engine).
    //
    // Every assessment is a GRADED PENALTY (0 = free … large = effectively
    // forbidden), never a hard boolean, so per-rule hardness sliders can scale it
    // (decision #5, soft-CSP). The idiom itself applies the RuleWeights — the
    // engine just minimises the returned total.
    //
    // Pure: no UI, no blackboard. Timing is carried in chronons by the note types
    // the engine operates on; this interface deals only in pitch + position.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// A pluggable idiom (modal, tonal, twelve-tone, …). Scores a candidate
    /// free-voice pitch against the rules and supplies register / cadence data.
    /// </summary>
    public interface IIdiomRuleset
    {
        /// <summary>Stable identifier for this idiom (maps onto Models.Pitch.Syntax).</summary>
        string IdiomId { get; }

        /// <summary>Human-readable name.</summary>
        string Name { get; }

        /// <summary>
        /// Score placing a candidate free-voice pitch at one onset, given the
        /// surrounding context and the per-rule hardness. Returns the total
        /// weighted penalty plus the individual rule violations that made it up.
        /// Lower is better; the engine picks the minimum.
        /// </summary>
        RuleAssessment Score(in CandidateContext context, RuleWeights weights);

        /// <summary>
        /// Ruling C93 (2026-10-26): the PAIR's rules alone — the vertical and the
        /// relational rules, nothing about the candidate's own line — plus the
        /// judge's consonance class of the vertical. A multi-voice caller charges
        /// this once per sounding partner and the line once per note with
        /// <see cref="ScoreLine"/>; <see cref="Score"/> is the two together, for
        /// a two-voice caller.
        /// </summary>
        RuleAssessment ScorePair(in CandidateContext context, RuleWeights weights,
            out ConsonanceClass vertical);

        /// <summary>
        /// Ruling C93 (2026-10-26): the rules about the candidate's OWN line alone
        /// — the repeated note, the leap, successive leaps, the melodic tritone,
        /// the stepwise preference, leap recovery, the cadence approach, the mode
        /// membership — charged ONCE per note by a multi-voice caller, whether or
        /// not any other voice sounds and however many do.
        /// </summary>
        RuleAssessment ScoreLine(in LineContext context, RuleWeights weights);

        /// <summary>
        /// The total of <see cref="ScorePair"/> alone, for a caller that ranks and
        /// reads nothing else (2026-11-04): an idiom may answer without building
        /// the violations or their text. The default builds the full assessment.
        /// </summary>
        double ScorePairPenalty(in CandidateContext context, RuleWeights weights,
            out ConsonanceClass vertical)
            => ScorePair(in context, weights, out vertical).TotalPenalty;

        /// <summary>The total of <see cref="ScoreLine"/> alone, likewise.</summary>
        double ScoreLinePenalty(in LineContext context, RuleWeights weights)
            => ScoreLine(in context, weights).TotalPenalty;

        /// <summary>Cadence shapes available for closing a span in the given mode context.</summary>
        IReadOnlyList<CadenceShape> Cadences(ModeContext mode);

        /// <summary>Ambitus / register defaults for a voice role in the given mode context.</summary>
        Ambitus AmbitusFor(VoiceKind voiceRole, ModeContext mode);
    }

    /// <summary>
    /// Everything a 1:1 two-voice rule needs to judge one candidate placement.
    /// Pitches are MIDI numbers; the engine fills this per candidate per onset.
    /// </summary>
    public readonly record struct CandidateContext(
        int CfPitch,            // the given-voice pitch at this onset
        int CandidatePitch,     // the free-voice pitch under consideration
        int? PrevCfPitch,       // given-voice pitch at the previous onset (null at first)
        int? PrevFreePitch,     // chosen free-voice pitch at the previous onset (null at first)
        bool FreeIsUpper,       // true when the free voice sits above the given line
        bool IsFirst,           // first onset of the span
        bool IsLast,            // last onset of the span
        bool IsPenultimate,     // second-to-last onset (cadence approach)
        ModeContext Mode,
        // ── Treatment-grammar context (ISS-100). Defaults keep 1:1 callers valid:
        // in note-against-note writing every onset is metrically strong.
        bool IsStrongPosition = true,  // metric strength of this onset
        int? PrevPrevFreePitch = null, // free-voice pitch two onsets back (device identification)
        int? NextCfPitch = null,       // given-voice pitch at the NEXT onset (null when unknown);
                                       // the suspension license's resolution lookahead (ISS-119)
        bool IsFirstSpecies = false,   // true when the WRITING is note-against-note (1:1):
                                       // every vertical must be consonant — no dissonance
                                       // device is expressible without rhythmic
                                       // differentiation, so the treatment grammar refuses
                                       // every license (ISS-127 fix (a), ruling D70)
        // ── Florid grammar fields (2026-08-02, the Jeppesen condition wiring).
        // Supplied only by callers with a per-voice rhythm grid (the joint
        // voice search engine). The conditions that read them charge nothing
        // when they are null, so the technician, florid-organum and 1:1 paths
        // are byte-identical by construction.
        int? SubdivisionCount = null,  // notes this voice writes inside the current given note
        int? SubdivisionIndex = null,  // which of them this candidate is (0 = the given-note start)
        long? CandidateDurationChronons = null, // this note's sounding length
        long? PrevOwnDurationChronons = null,   // this voice's previous note's sounding length
        // ── Cadence-role fields (2026-08-03, rulings C18.1/C18.2). Defaults
        // keep every older caller byte-identical: a false bottom-register flag
        // only WIDENS the ficta forgiveness and never licenses the bass leap;
        // a null phrase final falls back to the mode's final.
        bool FreeIsBottomRegister = false, // true when the free voice is the texture's bottom register
        int? PhraseFinalPitch = null,      // the tone the current phrase closes on (local cadence tone)
        // C19/C20: true when a cadence plan pinned this candidate — the
        // arrival-shape charges stand down (the plan answers for the close).
        bool CadencePlanned = false,
        // C25 Phase 2 (2026-08-06): the style's melodic-line profile — the
        // bass's separate interval budget and ornament scarcity, corpus-
        // grounded. Null (every caller whose style carries no profile) keeps
        // the shared tables and every older output byte-identical.
        MelodicProfile? MelodicStyle = null,
        // Ruling C26 (2026-08-07): SILENCE BREAKS THE LINE. Whether a note
        // begins exactly where the voice's previous note ended — no rest
        // between. Where false, the treatment grammar reads no entry relation
        // across the gap: a step relation after a rest defers nothing, and a
        // restruck pitch after a rest prepares no suspension. Defaults true,
        // so every caller without rest-bearing grids is byte-identical.
        bool PrevIsContiguous = true,       // the candidate's note abuts the voice's previous note
        bool PrevPrevIsContiguous = true,   // the previous note abuts the one before it
        // Ruling C101 (2026-11-02): the candidate strikes against the PARTNER's
        // held tone and the strike is that tone's suspension — the dissonance
        // the held voice's, licensed by the caller (prepared, in the
        // vocabulary, resolving down by step). The strike is then charged the
        // suspension's price, not an unprepared strike's. Defaults false, so
        // every caller is byte-identical until it sets it.
        bool PartnerHeldSuspension = false,
        // Ruling C153 first amendment (2026-11-22): what the caller knows and
        // the grammar cannot see for itself, for the three rules of the weak
        // minim (the consonant fourth, the descending passing crotchet, the
        // ascending passing minim). The defaults keep every caller that does
        // not set them byte-identical: with WeakMinimRules.None the grammar
        // reads none of these.
        int? StrikePlace = null,      // the crotchet place (0 to 3) of this attack in its semibreve; null = unknown or off the crotchets
        int? PrevStrikePlace = null,  // the same for this voice's previous attack
        bool PartnerHeld = false,     // the partner's sounding note began before this onset
        bool PartnerIsLowest = false, // the partner is the lowest sounding voice at this onset
        bool PartnerHoldsPastTheLine = false, // the partner's sounding note goes on past the next semibreve line
        bool CandidateTiedOver = false, // this note is tied over the next semibreve line (a tie the search must hold, C100),
                                        // whatever length it reads at while the next given note is undecided
        WeakMinimRules WeakMinimRules = WeakMinimRules.None, // which of the three rules the style's weights name
        // The rule's weight is the share of weak minims at which its device is
        // withheld (the ascending passing minim: refused). The caller, which
        // knows the place, says which are withheld at this attack and at this
        // voice's previous attack.
        WeakMinimRules WeakMinimWithheld = WeakMinimRules.None,
        WeakMinimRules PrevWeakMinimWithheld = WeakMinimRules.None)
    {
        /// <summary>This context's own-line facts, for the line rules (C93):
        /// the same readings, with no partner.</summary>
        public LineContext ToLine(bool dissonantWithASoundingVoice) => new(
            CandidatePitch, PrevFreePitch, PrevPrevFreePitch, Mode, IsLast, IsPenultimate,
            IsStrongPosition, IsFirstSpecies, SubdivisionCount, CandidateDurationChronons,
            PrevOwnDurationChronons, FreeIsBottomRegister, PhraseFinalPitch, CadencePlanned,
            MelodicStyle, dissonantWithASoundingVoice);
    }

    /// <summary>
    /// Everything the rules about a voice's OWN line need to judge one candidate
    /// (ruling C93, 2026-10-26): the candidate, the voice's previous one or two
    /// pitches, its metric and duration facts, its register role, the phrase
    /// position and the mode. It carries no partner, so the line is charged once
    /// per note whether or not any other voice sounds. The one fact of the
    /// sonority it holds is whether the candidate is dissonant against a sounding
    /// voice: a tone repeated into a dissonance on a strong position is a
    /// suspension's preparation, and the repetition charge stands down for it.
    /// </summary>
    public readonly record struct LineContext(
        int CandidatePitch,                     // the pitch under consideration
        int? PrevPitch,                         // this voice's previous pitch (null at its first note)
        int? PrevPrevPitch,                     // this voice's pitch two notes back
        ModeContext Mode,
        bool IsLast,                            // last onset of the phrase
        bool IsPenultimate,                     // second-to-last onset (cadence approach)
        bool IsStrongPosition = true,           // metric strength of this onset
        bool IsFirstSpecies = false,            // the voice writes note-against-note
        int? SubdivisionCount = null,           // notes this voice writes inside the current given note
        long? CandidateDurationChronons = null, // this note's sounding length
        long? PrevOwnDurationChronons = null,   // the previous note's sounding length
        bool IsBottomRegister = false,          // the voice is the texture's bottom register
        int? PhraseFinalPitch = null,           // the tone the current phrase closes on
        bool CadencePlanned = false,            // a cadence plan pinned this candidate
        MelodicProfile? MelodicStyle = null,    // the style's melodic-line profile
        bool DissonantWithASoundingVoice = false); // dissonant against some sounding voice

    /// <summary>
    /// The idiom's verdict on one candidate: the total weighted penalty and the
    /// per-rule violations that produced it (for the report and the UI's "why").
    /// </summary>
    public readonly record struct RuleAssessment(
        double TotalPenalty,
        IReadOnlyList<RuleViolation> Violations);

    /// <summary>Coarse consonance classification of a vertical interval.</summary>
    public enum ConsonanceClass
    {
        PerfectConsonance,
        ImperfectConsonance,
        Dissonance
    }

    /// <summary>
    /// A named cadence shape an idiom can close a span with. Stage 1 carries the
    /// name plus the two scale steps (in semitones, relative to the final) that
    /// each voice takes into the final, so a test can recognise the shape.
    /// </summary>
    public readonly record struct CadenceShape(string Name);

    /// <summary>
    /// Register limits for a voice, as MIDI pitch numbers (lowest / highest
    /// permitted). Pitch is the engine's neutral currency; chronons carry timing.
    /// </summary>
    public readonly record struct Ambitus(int Lowest, int Highest);
}

using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// Stable string ids for the modal rules wired in Stage 1. The ruleset, the
    /// RuleWeights bag, and the tests all reference these so a slider key never
    /// drifts from the rule it scales. This is the Stage-1 SUBSET of the full §6A
    /// catalogue — the rest of the catalogue is added as later stages exercise it.
    /// </summary>
    public static class ModalRuleKeys
    {
        // Vertical / boundary
        public const string ConsonantDownbeat = "consonant-downbeat";       // §6A.1
        public const string NoParallelFifths = "no-parallel-fifths";        // §6A.3
        public const string NoParallelOctaves = "no-parallel-octaves";      // §6A.4
        public const string BeginPerfect = "begin-perfect";                 // §6A.27
        public const string EndPerfect = "end-perfect";                     // §6A.28
        public const string SpacingLimit = "spacing-limit";                 // §6A.9 (wired for Phase 4 pairwise judging)

        // Melodic (per voice)
        public const string MaxLeap = "max-leap";                           // §6A.14
        public const string NoMelodicTritone = "no-melodic-tritone";        // §6A.15
        public const string AvoidImmediateRepetition = "avoid-immediate-repetition"; // wired 2026-08-02, florid contexts only
        // Ruling C53 (2026-08-18, ISS-170): melodic interval conditioned on
        // note value — the corpus's own shape (§16.5/§16.8): at the fusa
        // class a leap is inadmissible except the ornamental rising entry
        // into a long goal tone; at the semiminim class 5ths/octaves are
        // priced, cheaper when the longer flank falls onto the semiminim.
        // Charges only when both flanking durations are known (grid-supplied
        // florid contexts), so duration-less callers keep their output.
        public const string IntervalByValue = "interval-by-value";
        // Ruling C53 wired the catalogue's standing row (was Wired: false):
        // consecutive same-direction leaps priced by value class (§16.7's
        // 13× gradient). Charges only when the flanking durations are known.
        public const string SuccessiveLeapLimit = "successive-leap-limit";

        // Relational / motion
        public const string PreferContraryMotion = "prefer-contrary-motion"; // §6A.23

        // ── The C85 Phase 3a run disciplines (2026-09-04): SOFT costs at
        // corpus-fitted weights (his C85.3b), priced only when the engine
        // request carries a RunProfile and the attack sits inside — or
        // arrives directly after — a run of three or more short notes.
        public const string RunLeap = "run-leap";                 // a leap inside a run (corpus: 93-95% of intra-run intervals are steps)
        public const string RunArrivalLeap = "run-arrival-leap";  // a leap onto the run's arrival tone (corpus: 94-95% arrive by step)
        public const string RunTurn = "run-turn";                 // a direction change inside a run (corpus: ~13% of intra-run intervals turn)

        // Cadence
        public const string StepwiseCadenceApproach = "stepwise-cadence-approach"; // §6A.29/31

        // Modal identity
        public const string ModeMembership = "mode-membership";             // §6A.32

        // ── Dissonance treatment (ISS-100, four-slot model §5). Two kinds share
        // the 0-100 scale: LICENSES charge the cost of USING a device (0 = freely
        // licensed, 100 = effectively banned) and only bite when the
        // GrammarParser is the agent's configured method; CONSTRAINTS
        // are ordinary violation penalties.

        // Licenses (cost of use; suspension subtypes are individual sliders — no parent row)
        public const string PassingTone = "passing-tone";
        public const string NeighborTone = "neighbor-tone";
        public const string Suspension76 = "suspension-7-6";
        public const string Suspension43 = "suspension-4-3";
        public const string Suspension23 = "suspension-2-3";
        // The 9-8 suspension (wired 2026-08-03, rulings C18/C20: the held tone
        // a ninth over the reference resolving to the octave — the cadential
        // syncope the planned closes stage; before this row the figure had no
        // license and the shapes produced rest-holes instead of ties).
        public const string Suspension98 = "suspension-9-8";
        public const string Cambiata = "cambiata";
        public const string Anticipation = "anticipation";
        // The escape figure (wired 2026-08-03, the historical-rules-corpus
        // audit): a dissonance entered by step and left by step in the OPPOSITE
        // direction without returning to its origin. The corpus (II.13.C, "other
        // diminutions") licenses it only under a source-attested profile and
        // dearer than ordinary passing; before this row such exits rode the
        // passing-tone license at passing prices.
        public const string EscapeTone = "escape-tone";

        // Constraints
        public const string UnlicensedDissonance = "unlicensed-dissonance";   // master rule; supersedes ConsonantDownbeat under the treatment judge
        public const string SuspensionPreparation = "suspension-preparation"; // v1: preparation must be consonant (duration form waits on florid rhythm)
        public const string ResolutionDownByStep = "resolution-down-by-step";
        public const string ResolutionImmediacy = "resolution-immediacy";
        // Florid conditions (wired 2026-08-02, the Jeppesen condition wiring;
        // both charge ONLY on grid-supplied florid contexts — every older
        // caller and stored output is byte-identical by construction):
        public const string DissonanceDuration = "dissonance-duration";       // preparation at least the strike's length
        public const string SuspensionChains = "suspension-chains";           // consecutive dissonant onsets in one voice

        // ── Style-valued rules (DIATONIC_MODALITY_STYLE_SETTINGS wiring debt,
        // built 2026-07-27 on the user's integration order). These rows are
        // WIRED in ModalRuleset but charge ONLY when a weight bag names them
        // explicitly (a style preset or a hand-set value): they are NOT part of
        // the all-hard baseline (`All`/`AllMax`), so every agent, test golden,
        // and stored audit that predates them deploys byte-identically.

        public const string StepwisePreference = "stepwise-preference";
        public const string LeapRecovery = "leap-recovery";
        public const string AvoidHarmonicTritone = "avoid-harmonic-tritone";
        public const string MiContraFa = "mi-contra-fa";
        public const string LimitParallelImperfects = "limit-parallel-imperfects";
        // Hidden (direct) perfects (wired 2026-08-03, the historical-rules-
        // corpus audit, II.13.A.6 [T/R]): similar motion arriving on a perfect
        // consonance the pair did not already hold; the classic allowance —
        // the pair's UPPER voice moving by step — is not charged.
        public const string HiddenPerfects = "hidden-perfects";
        // Close on the final (wired 2026-08-03, ruling C14.2, ENGINE-side —
        // the whole sonority is known only there): at a phrase-final onset a
        // voice's closing tone answers for its pitch class — the phrase-final
        // tone's class or the fifth above it; the bottom-register voice for
        // the final's class itself.
        public const string CloseOnFinal = "close-on-final";
        // Cadential semitone supply (wired 2026-08-03, ruling C18.2's priced
        // companion, ENGINE-side — the whole closing sonority is known only
        // there): a phrase close should contain, in SOME voice, the
        // rising-semitone arrival onto the closing tone; a close with none
        // charges once, on the voice completing the sonority.
        public const string CadenceSemitoneArrival = "cadence-semitone-arrival";
        // Cross-relation (wired 2026-08-03, rulings C16/C18.4, ENGINE-side):
        // one form of a re-inflected tone (B-flat beside B; C beside the
        // cadential C#) sounding against the other form in another voice, or
        // entering just after it. The same-voice chromatic STEP is an engine
        // REFUSAL ("chromatic-step"), not this row.
        public const string CrossRelation = "cross-relation";
        // Struck dissonance on the weak minim (wired 2026-08-06, ruling C25.5
        // — the one genuinely NEW grammar rule the measured Palestrina corpus
        // discovered): dissonance may be STRUCK off the minim grid (the
        // passing regime) or HELD into a strong minim (the suspension
        // regime); striking it ON the weak minim — the mid-given-note half
        // position — is the grammar's near-empty cell (7% of struck
        // dissonance corpus-wide). A priced row near the top of the scale by
        // his explicit choice, never a refusal.
        public const string WeakBeatStruckDissonance = "weak-beat-struck-dissonance";
        // ── Ruling C153 first amendment (2026-11-22): three rules of the weak
        // minim (the bar's middle), each shaped on the measured corpus
        // (ParallelFourthNinthProbe, "on the bar's start or middle: place,
        // length, reached, left"; four-voice movements, per 1,000 notes).
        // Style-valued like the rows above: in force only where a bag names them.
        // THE WEIGHT OF EACH IS A SHARE, NOT A PRICE: the percentage of weak
        // minims at which the row's device is not offered (the third row: at
        // which the ascending passing minim is refused). 0 = offered at every
        // place, 100 = at none. A price was measured first and could not reach
        // his rates (GrammarParser, where the constants stand).
        //
        // The consonant fourth (Jeppesen; the reading grammar has it since
        // C99): a note longer than a minim struck on the weak minim a perfect
        // fourth above the HELD lowest voice, reached by step, sounding across
        // the next strong minim and left by the step down. A LICENCE: the
        // slider is the cost of using the device. (His 1.26 per 1,000 notes;
        // ours wrote 0.54 by accident and the engine none on purpose.)
        public const string ConsonantFourth = "consonant-fourth";
        // The descending passing crotchet on the weak minim: a crotchet
        // struck there dissonant with a held note, reached by a step down and
        // left by a step down. A LICENCE. (His 2.49 per 1,000 over the held
        // lowest note, 621 of 623 of his dissonant crotchets there; no other
        // dissonant crotchet stands on the weak minim.)
        public const string PassingCrotchetOnWeakMinim = "passing-crotchet-on-weak-minim";
        // A passing minim on the weak minim that goes UP (reached by a step
        // up, left by a step up) is refused at this row's share of places and
        // is a passing tone at the others. (His 0.23 per 1,000 against 0.99
        // going down; ours 0.79 against 1.11.)
        public const string AscendingPassingMinim = "ascending-passing-minim";

        /// <summary>The style-valued rule ids: wired, but charged only on an
        /// explicit bag value — never members of <see cref="All"/>.</summary>
        public static IReadOnlyList<string> ExplicitlyValuedOnly { get; } = new[]
        {
            StepwisePreference,
            LeapRecovery,
            AvoidHarmonicTritone,
            MiContraFa,
            LimitParallelImperfects,
            HiddenPerfects,
            CloseOnFinal,
            CadenceSemitoneArrival,
            CrossRelation,
            WeakBeatStruckDissonance,
            ConsonantFourth,
            PassingCrotchetOnWeakMinim,
            AscendingPassingMinim,
        };

        /// <summary>All Stage-1 rule ids, for building an "all hard" weight set.</summary>
        public static IReadOnlyList<string> All { get; } = new[]
        {
            ConsonantDownbeat,
            NoParallelFifths,
            NoParallelOctaves,
            BeginPerfect,
            EndPerfect,
            SpacingLimit,
            MaxLeap,
            NoMelodicTritone,
            AvoidImmediateRepetition,
            IntervalByValue,
            SuccessiveLeapLimit,
            PreferContraryMotion,
            StepwiseCadenceApproach,
            ModeMembership,
            PassingTone,
            NeighborTone,
            Suspension76,
            Suspension43,
            Suspension23,
            Suspension98,
            Cambiata,
            Anticipation,
            EscapeTone,
            UnlicensedDissonance,
            SuspensionPreparation,
            ResolutionDownByStep,
            ResolutionImmediacy,
            DissonanceDuration,
            SuspensionChains,
        };
    }
}

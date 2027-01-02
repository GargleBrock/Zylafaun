using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Style-owned corpus profile blocks (ruling C25.3, 2026-08-06): six typed
    // records a StyleSettingsPreset may carry beside its rule-weight bag,
    // following the FloridProfile pattern. A null block means "the style
    // states nothing" and every consumer keeps its current behavior — styles
    // without a block are byte-identical by construction.
    //
    // Field provenance tags (the C25.1 labeling rule):
    //   [CORPUS] — the value is the measured rate/figure itself
    //     (Design, etc/PALESTRINA_CORPUS_HEURISTICS.md; 35,448 notes).
    //   [DESIGNER-FROM-CORPUS] — the RATE is measured; its translation into a
    //     cost or scale is hand-set.
    //
    // UNITS AND SAMPLE (2026-08-16): every value and §-citation below was
    // fitted against the OLD 37-movement corpus document (git 5dd4ab9 and
    // before), whose duration unit was the 4/4-transcription quarter. The
    // 2026-08-15 enlargement rewrote that document on 1,319 movements in
    // ORIGINAL mensural values — its section numbers moved, its durations are
    // twice the old figures for the same musical fact (heuristics §1.1), and
    // some rates moved with the 35× sample. Do NOT patch individual fields
    // against the new document piecemeal: refitting these blocks is a single
    // decision that belongs to the user (the C25 values were auditioned as
    // built). The parameterization plan §2 carries both unit mappings.
    // 2026-08-16, on his word: the four duration-typed fields (cadence
    // spacing, dissonant-vertical cap, block median, opening-first-triad)
    // are UNIT-RESTATED to original values — numbers doubled, meanings
    // unchanged, values still the old-sample fits. Everything else here is
    // a rate or a count and is unit-free.
    // Consumer status is stated per field. Fields marked "no consumer yet"
    // are declared so the measured numbers have ONE home (plan §5); their
    // machinery arrives with the plan's later phases (texture planner
    // ISS-132(b), sonority layer C25.6, form-level work).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Melodic-line numbers a style owns: the bass's separate
    /// interval budget, ornament scarcity, and (future) contour targets.</summary>
    public sealed record MelodicProfile(
        // Bass interval budget (corpus §3.1: bass 4ths 11.2% + 5ths 11.0% of
        // its motion vs 6–9% combined in upper voices; octaves 1.74% vs
        // 0.34%). Consumed by ModalRuleset's florid leap table when the
        // candidate voice is the texture's bottom register.
        double BassFourthLeapCost = 0.1,    // [DESIGNER-FROM-CORPUS] (upper voices pay 0.2)
        double BassFifthLeapCost = 0.12,    // [DESIGNER-FROM-CORPUS] (upper voices pay 0.25)
        double BassOctaveLeapCost = 0.3,    // [DESIGNER-FROM-CORPUS] (upper voices pay 0.4)
        // Octave direction (corpus §3.1: ascending octaves outnumber
        // descending 3.4:1). Consumed by the same leap table for NON-bass
        // voices: a descending octave pays this instead of the flat 0.4.
        double OctaveDescentCost = 0.55,    // [DESIGNER-FROM-CORPUS]
        // Ornament scarcity (corpus §4: ornamental dissonance per 100 notes —
        // upper voices ~7.4, bass 2.4). Consumed by the treatment grammar:
        // the bottom-register voice's passing/neighbor/cambiata/escape
        // license costs are multiplied by this.
        double BassOrnamentCostScale = 3.0, // [CORPUS] rate ratio 7.4 : 2.4
        // Phrase contour targets (corpus §3.3) — no consumer yet (the engine
        // has no phrase-contour judge; the inert single-climax row waits on
        // the same machinery). Peak touched once 58%, EARLY (median position
        // 0.28 — rise fast, descend slowly), left by step 77%.
        double PeakUniqueShare = 0.58,      // [CORPUS] no consumer yet
        double PeakMedianPosition = 0.28,   // [CORPUS] no consumer yet
        double PeakLeftByStepShare = 0.77,  // [CORPUS] no consumer yet
        // Ruling C103 (2026-11-02): the note after a HELD-OVER note — struck
        // off the semibreve and held over its line — steps down in the
        // four-voice corpus 82.0% of the time in the top voice, 76.2% in the
        // inner voices, 65.2% in the bottom voice (GeneratedConsonantFourthProbe,
        // its by-position table), dissonant or not; a suspension needs that step.
        // The amount subtracted from a candidate's ranking cost when it takes
        // the step (a semitone or a whole tone down), per voice position, fitted
        // by measurement to those rates. Measured 2026-11-02, 40 four-voice
        // pieces each, all three positions alike: step down top/inner/bottom
        // 33/10/23% at 0, 36/11/27% at 10, 52/13/34% at 30, 53/14/48% at 100;
        // no value reaches the corpus: the step lands on the weak half of the
        // bar against notes the voices composed earlier already hold there (the
        // inner voice's step pays weak-beat-struck-dissonance, parallel fifths,
        // unisons). 100 is where every position's gain has levelled off.
        double HeldStepDownPreferenceTop = 100.0,    // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine)
        double HeldStepDownPreferenceInner = 100.0,  // [CORPUS-FITTED] consumer: the candidate ranking
        double HeldStepDownPreferenceBottom = 100.0,  // [CORPUS-FITTED] consumer: the candidate ranking
        // Ruling C115 (2026-11-04, CROTCHET_DISSONANCE_FIT_PLAN C5): of two
        // consecutive crotchets where the first is entered by step, the
        // second CONTINUES by step in the same direction (a run) in the
        // four-voice corpus 73.7% of the time (reverses by step 16.3%, leaps
        // 5.0%, repeats 5.0%; where the first is struck dissonant 82.6% /
        // 15.3% / 1.7% / 0.4%); ours before the preference 39.8 / 32.6 / 11.1
        // / 16.5. His crotchet dissonances are passing tones because his
        // crotchets run. The amount subtracted from a candidate's ranking cost
        // when it continues such a run, fitted by measurement to his rate:
        // with the cambiata and the anticipation refused (C115), runs 42.6% at
        // 0, 54.4% at 300, 55.1% at 1000 and the same at 3000 — the plateau,
        // where the run continuation is open at all, begins by 300; what
        // remains is a continuation no gate allows. OFF (0) by the plan's
        // guard: on the app's path (96 seeds at 60 s) it costs solves at
        // every value that moves the share — 67 of 96 at 0, 61 at 30 (where
        // the share does not move), 58 at 100, 57 at 300 — and the bound is
        // 67. Whether 300's gain (passing 53 → 62%, runs 43 → 54%) is worth
        // ten pieces in ninety-six is his to say.
        double CrotchetRunPreference = 0.0,          // [CORPUS-FITTED] consumer: the candidate ranking; 300 fitted, off by the guard
        // 2026-11-05 (his order on the top voice's contour, measured against the
        // corpus's phrase rows — VoiceExtremaProbe, PALESTRINA_ANALYSIS §4): a
        // voice LEAVES its phrase's maximum by step in Palestrina's top voice
        // 71.7% of phrases (ours 40.4), his inner voices 60 (ours 27), his
        // bottom 48 (ours 29); and his top voice touches its maximum once
        // 57.6% (ours 47.8), three times or more 17.3% (ours 25.5). The amount
        // subtracted from a candidate's ranking cost when the voice's previous
        // note is the phrase's maximum so far and the candidate steps down
        // from it; and the amount added, per earlier touch, when the candidate
        // touches the phrase's maximum again. FITTED 2026-11-05 (ruling C116,
        // VoiceExtremaProbe, 96 seeds, 2 above + 1 below the Cantus line, one
        // minute each): the retouch price at 30 puts the top voice's touches at
        // 60.4 / 23.6 / 16.0 (his 57.6 / 25.1 / 17.3), moves the peak off the
        // phrase's last note 28.3 → 18.2% (his 8.1) and the departure by step
        // 40.4 → 45.6 (his 71.7), solves 69 → 72; at 50 and 100 the touches
        // overshoot (64 / 22 / 13, 68 / 20 / 12) and solves fall (63, 64); on
        // the app's path (his agent, six points) 72 → 69 of 96, within the
        // hour's noise. The departure preference moved its row 40 → 44 (100) →
        // 47 (300) alone and nothing beside the price (41–44), at 61–65 solves;
        // on the lone soprano 66 → 74% of free departures: the step down is
        // often refused or outweighed, not unpreferred — OFF until that is
        // diagnosed. 0 = none.
        double PeakDepartureStepPreference = 0.0,    // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine); measured, off
        double PeakRetouchPrice = 30.0,              // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine)
        // 2026-11-05: the third-skip. Inside phrases Palestrina's top voice moves
        // by a third 9.9% of its melodic intervals (step 84.8, leap 5.3), his inner
        // voices 11.0 (81.3 / 7.7), his bottom 11.0 (73.4 / 15.6); ours 19.2 /
        // 17.4 / 19.0 — twice his. The florid grammar's stepwise preference
        // prices leaps of a fourth and more only; this is the third's own price,
        // added to a candidate a third from the voice's previous note. Being
        // fitted; 0 = none.
        double ThirdSkipPrice = 0.0,                 // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine)
        // Ruling C207 (2026-12-26): the high points of the top voice, chosen before the cadences and
        // the soggetto's statements (TopVoiceHighPoints). The first is how firmly the search keeps to
        // them (0 = none are planned); the second the share of pieces in which one phrase reaches the
        // highest note, the others two, one early and one near the end. Fitted on 96 pieces before and
        // 132 with them: one phrase alone reaches it in 28 and 30% (Palestrina's 454 four-voice
        // movements 31, planned at 0.2); it stands in the first and in the last third of the phrases
        // in 35 and 47%, where chance would have 36 and 27; struck once only in 19 and 23% (his 24).
        // Read under the technique By length pitch together, where the melody given does not sound.
        // Ruling C121 first amendment (2026-11-07): the voices' drawn edges stay hard limits; the
        // bass takes no plan, only a price on touching its drawn floor again, each touch dearer.
        // Being fitted; 0 = off.
        double TopVoiceCeilingStrength = 100.0,      // [CORPUS-FITTED] consumer: MultiVoiceComposer (the plan) and the candidate ranking
        double TopVoiceCeilingOnceShare = 0.2,       // [CORPUS-FITTED] consumer: TopVoiceHighPoints
        // C207 first amendment (2026-12-26): Lassus's and Gesualdo's habits differ from the order he
        // gave for Palestrina's style. Yes = of the phrases that reach the highest note one stands in
        // the first third of the piece and one in the last; no = they stand wherever they fall, as in
        // Lassus's and Gesualdo's pieces, which have it early and late as often as chance gives.
        bool HighestNoteEarlyAndLate = true,         // [HIS ORDER for Palestrina's style] consumers: TopVoiceHighPoints, JointVoiceSearchEngine.HighPoints
        // The price of each semitone past a whole tone that the voice falls from its highest note, in a
        // phrase that is to reach it (in every phrase where HighestNoteWithoutAStepDownPrice is above 0).
        // Palestrina leaves it by leap at 5% of its strikes, Lassus 12, Gesualdo 22.
        double HighestNoteLeftByLeapPrice = 25.0,    // [CORPUS-FITTED] consumer: JointVoiceSearchEngine (Designs, HighPoints)
        // C207 third amendment (2026-12-31): the price of the highest note itself where, by what is
        // known of the other voices, no step down could follow it. 0 = it is not looked for.
        double HighestNoteWithoutAStepDownPrice = 0.0, // [CORPUS-FITTED for Lassus] consumer: JointVoiceSearchEngine.HighPoints
        // C203 second amendment (2027-01-01): the share of the phrases in which HighestNoteLeftByLeapPrice is
        // in force. Any price above 0 has the top voice written again until no such leap is left, so the
        // price alone gives two rates only (Lassus's style: 6 leaps in 100 strikes with a price, 17 with
        // none; he has 12); the share gives those between. 1 = in every phrase, as before.
        double HighestNoteLeftByLeapPricedShare = 1.0, // [CORPUS-FITTED for Lassus] consumer: JointVoiceSearchEngine (Designs, HighPoints)
        // The share of the phrases that are to begin on their high point, where the voice comes in
        // after a rest. 0 = none is asked to; without it the program's do at 18% of them (Palestrina
        // 22, Lassus 21, Gesualdo 33).
        double PhraseBeginsOnItsHighPointShare = 0.0, // [CORPUS-FITTED] consumer: JointVoiceSearchEngine.Designs
        double BassFloorRetouchPrice = 0.0,          // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine)
        // The first sweep (strength 30 / 100 / 300) moved the soprano's touches
        // only from 4.5 to 3-4 and its one-touch pieces from 14% to 13-18%: the
        // plan chooses the reaching phrases, but inside one the voice touches
        // the ceiling several times. So the soprano's ceiling takes the bass's
        // kind of price too: a top-voice candidate at or above its drawn ceiling
        // pays this times its earlier attacks there, over the whole piece.
        // Ruling C206 (2026-12-26): in force under the technique By length pitch together,
        // which alone reads it, with the planned notes still to come there counted too,
        // beside the cadence rule of CadenceProfile (TopVoiceClosesOnItsHighestNoteShare,
        // read by both techniques). Fitted on 48 pieces a value: the median strikes of the highest note, and the pieces that
        // strike it once: before 6 and 6%; the cadence rule alone 4 and 8%; with 50 3 and 15%,
        // 100 3 and 17%, 400 3 and 21% (Palestrina's 454 four-voice movements 3 and 24%).
        double TopCeilingRetouchPrice = 300.0,       // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine)
        // Ruling C192 (2026-12-19), the same finding: a bar of two crotchets and a minim comes after
        // a crotchet or a shorter note in 1,236 of Palestrina's 1,271 such bars; after a minim, a
        // longer note or a rest in 35. Consumer: JointVoiceSearchEngine.ReturnsAndCrotchetPairs.cs,
        // where the rhythm is chosen bar by bar or note by note.
        bool CrotchetPairAtBarStartBetweenMinimsRefused = true) // [CORPUS]
    {
        // ── Ruling C202 (2026-12-24): figures that stood typed into the design planner ──
        // Read while TopVoiceCeilingStrength is above 0. Consumers: TopVoiceHighPoints and
        // JointVoiceSearchEngine.Designs (ruling C207).

        /// <summary>Where the top voice's highest note stands in a phrase: a weight for each
        /// tenth of the phrase's time (PALESTRINA_ANALYSIS.md §4, 9,121 phrases of four notes
        /// or more; median 0.29).</summary>
        public IReadOnlyList<double> PeakPositionShares { get; init; } = PalestrinasPeakPositions;

        /// <summary>Where the phrase that first reaches the top voice's highest note stands
        /// in the movement: a weight for each tenth of the phrases (§25b, 1,244 movements;
        /// median 0.17, the first phrase 40.5%).</summary>
        public IReadOnlyList<double> HighestPhraseFirstShares { get; init; } = PalestrinasHighestPhraseFirst;

        /// <summary>The same for the phrase that reaches it last (§25b; median 1.00, the last
        /// phrase 51.4%).</summary>
        public IReadOnlyList<double> HighestPhraseLastShares { get; init; } = PalestrinasHighestPhraseLast;

        /// <summary>How many steps of the scale below the top voice's highest note the other phrases
        /// stop: a weight for each number of steps, one step first (ruling C207; 2,401 phrases of
        /// Palestrina's four-voice movements).</summary>
        public IReadOnlyList<double> OtherPhrasesStepsBelowTheHighestShares { get; init; } = PalestrinasStepsBelow;

        /// <summary>In the pieces where more than one phrase reaches the top voice's highest note, how
        /// many do: a weight for two phrases, three and so on to eight (C207 first amendment). Two
        /// always in Palestrina's style, by his order of 2026-12-26; in Palestrina's own movements
        /// two 22%, three 15%, four or more 32%.</summary>
        public IReadOnlyList<double> HighestNoteInMorePhrasesShares { get; init; } = TwoPhrases;

        private static readonly double[] TwoPhrases = { 100, 0, 0, 0, 0, 0, 0 };
        private static readonly double[] PalestrinasStepsBelow = { 44.8, 25.9, 20.1, 7.4, 1.5, 0.3 };
        private static readonly double[] PalestrinasPeakPositions = { 27.4, 11.3, 12.8, 9.9, 9.2, 9.0, 7.7, 5.7, 3.4, 3.6 };
        private static readonly double[] PalestrinasHighestPhraseFirst = { 43.7, 7.3, 8.7, 6.4, 3.5, 9.0, 4.7, 2.2, 2.7, 11.8 };
        private static readonly double[] PalestrinasHighestPhraseLast = { 7.1, 1.4, 3.1, 3.3, 2.1, 6.5, 7.1, 6.4, 8.4, 54.7 };
    }

    /// <summary>Rhythm-surface numbers a style owns beyond the shape table.</summary>
    public sealed record RhythmProfile(
        // Corpus §5: minim syncopes per 100 notes — soprano 7.0, countertenor
        // 7.8, tenor 6.4, BASS 4.4. Consumed at slot construction: the
        // deepest below voice's SuspensionAttack draw weight is scaled by
        // this.
        double BassSyncopeScale = 0.6,      // [DESIGNER-FROM-CORPUS] 4.4 / ~7.1
        // Corpus §5: mean note duration rises 1.36 → 1.54 quarters in a
        // movement's final tenth — motion slows into the close, with no
        // acceleration ramp before it. No consumer yet (the shape chooser
        // sees phrase position, not movement position).
        double ClosingSlowdownRatio = 1.13); // [CORPUS] no consumer yet

    /// <summary>Cadence-formula mixes a style owns. The draws are made per
    /// event from the seed tree (the ISS-093 categorical-policy agreement),
    /// so seed→output determinism holds.</summary>
    public sealed record CadenceProfile(
        // Corpus §2.4: resolution figure — plain step-down 84%, ornamented
        // with the lower-neighbor quaver pair 12%.
        double OrnamentedResolutionShare = 0.12, // [CORPUS] consumer: CadencePlanner (Phase 2b)
        // Corpus §2.5: motion of a FREE lowest voice into a suspension
        // cadence — bassizans (falls a 5th / rises a 4th) 63%, steps up to
        // the degree above the final 16%, enters from rest 11%.
        double BassizansShare = 0.63,       // [CORPUS] consumer: CadencePlanner (Phase 2b)
        double BassStepsUpShare = 0.16,     // [CORPUS] consumer: CadencePlanner (Phase 2b)
        double BassFromRestShare = 0.11,    // [CORPUS] consumer: CadencePlanner (Phase 2b)
        // Corpus §2.7: 63.0% of cadential preparations do not complete (16,727
        // evaded against 9,806 completed). Ruling C156 (2026-11-25): the seam
        // planner draws each join's evasion at this share; it held its own copy
        // of the old sample's 58% until then (SeamPlannerOptions.EvasionRate,
        // built 2026-08-10, C34). C156 second amendment: refitted 0.58 → 0.63.
        double EvasionRate = 0.63,          // [CORPUS] consumer: SeamPlanner (through MultiVoiceComposer)
        // Corpus §2.8, cadence degrees relative to the final, as measured in
        // "Movement finals and cadence degrees" (Tools/PalestrinaCorpus/Results/
        // PALESTRINA_ANALYSIS.md, 9,806 cadences over 102 mass lines): final
        // 42.4%, 5th above 23.2%, 4th above 15.8%, 2nd 4.8%, 3rd 6.0% (minor and
        // major summed: the corpus line counts semitones, the draw counts scale
        // steps), 6th 4.0%, 7th 3.9% (each minor and major summed). His ruling
        // 2026-08-21: every degree carries its own measured share. Ruling C156
        // (2026-11-25): the form planner draws each point's close at these shares
        // (and the composer's fitting of inner cadences weighs them); until then
        // it held its own copy as whole-number weights 42/23/16/5/6/4/4
        // (FormPlannerOptions, built 2026-08-10), while these three fields stood
        // unread at the old 37-movement sample's 44/21/15.
        double DegreeFinalShare = 0.424,    // [CORPUS] consumer: FormPlanner (through MultiVoiceComposer)
        double DegreeFifthShare = 0.232,    // [CORPUS]
        double DegreeFourthShare = 0.158,   // [CORPUS]
        double DegreeSecondShare = 0.048,   // [CORPUS]
        double DegreeThirdShare = 0.060,    // [CORPUS]
        double DegreeSixthShare = 0.040,    // [CORPUS]
        double DegreeSeventhShare = 0.039,  // [CORPUS]
        // Corpus §2.9: suspension-cadence spacing, median four 4/2 bars =
        // 32 quarters in original values (unit restated 2026-08-16; the
        // value is still the old-sample fit). No consumer yet (form-level).
        double SpacingQuartersMedian = 32,  // [CORPUS] no consumer yet
        // ── Ruling C143 (2026-11-19, the Harmonic Flow thread; C142's first use) ──
        // A piece ends on its final. The form planner drew the last point's close
        // on the final 28 times in 37 (C37.1: his last SUSPENSION cadence is on the
        // final in 28 of 37 movements), but the agent ends the piece AT that
        // cadence, where he goes on after it to the final; so 28 to 36% of our
        // pieces ended with another tone in the lowest voice (Dorian, Mixolydian,
        // Lydian, Phrygian: 28, 32, 32, 36%). The mode of each of his movements is
        // named from the lowest tone of its last sonority, so by that naming every
        // one of his ends on its final.
        double LastPointOnFinalRate = 1.0,            // [CORPUS] consumer: FormPlanner (through MultiVoiceComposer)
        // C143: the share of his four-voice movements whose last sonority holds a
        // MAJOR third over its lowest tone, by mode (the rest hold the final and
        // the fifth only; a minor third in 1 to 2% of Dorian and Aeolian movements
        // and in no other mode's). Drawn once per piece: where it falls, one
        // completing voice of the last close takes the major third, raised where
        // the mode's own third is minor; where it does not, no completing voice
        // takes a third.
        double LastSonorityMajorThirdDorian = 0.74,     // [CORPUS] 136 movements; consumer: CadencePlanner
        double LastSonorityMajorThirdPhrygian = 1.00,   // [CORPUS] 35 movements
        double LastSonorityMajorThirdLydian = 0.75,     // [CORPUS] 56 movements
        double LastSonorityMajorThirdMixolydian = 0.80, // [CORPUS] 129 movements
        double LastSonorityMajorThirdAeolian = 0.82,    // [CORPUS] 98 movements
        double LastSonorityMajorThirdIonian = 0.85,     // [CORPUS] 41 movements
        // ── Ruling C146 (2026-11-19, the Harmonic Flow thread; under C142) ──
        // The lowest voice's way into the piece's last sonority, by mode: from the
        // fifth, from the fourth (the plagal close), or by step from above, drawn
        // once per piece among the three in his proportions; and the direction of
        // the leap within the first two. Null = his figure for the mode
        // (PalestrinaLastBassWays below). Consumer: CadencePlanner, at the
        // piece's last close only.
        Cadences.LastBassWays? LastBassWaysDorian = null,
        Cadences.LastBassWays? LastBassWaysPhrygian = null,
        Cadences.LastBassWays? LastBassWaysLydian = null,
        Cadences.LastBassWays? LastBassWaysMixolydian = null,
        Cadences.LastBassWays? LastBassWaysAeolian = null,
        Cadences.LastBassWays? LastBassWaysIonian = null,
        // ── Ruling C150 (2026-11-21, the counterpoint thread; under C142) ──
        // Which procedure writes the piece's last close, mode by mode: a table,
        // one line a mode. Null = his table (PalestrinaLastCloseProcedures.ByMode,
        // below). A mode no line names takes LowestVoiceFirst, the procedure of
        // C143 and C146. Consumer: MultiVoiceComposer, which hands the procedure
        // to CadencePlanner and reads it for its own writings of the close.
        IReadOnlyList<Cadences.LastCloseProcedureLine>? LastCloseProcedures = null,
        // ── Ruling C156 eighth amendment (2026-11-26, the counterpoint thread) ──
        // His "our defaults must bring us to Palestrina's cadential use of the
        // tritone". In his four-voice movements the leading note stands a tritone
        // from another voice just before the arrival in 25.1% of the suspension
        // cadences (1.9 a movement), and in 81.9% of those the lowest sounding voice
        // is the one that steps down to the final (CadentialTritoneProbe; tables in
        // Design, etc\CADENTIAL_TRITONE_MEASUREMENT_2026-11-26.md). The share of the
        // closes inside the piece that qualify (the sounding chant steps down a tone,
        // the leading note lies a semitone under the close and can be struck on the
        // weak minim for a minim, the close is not evaded) at which the cadence plan
        // silences the free voices below the chant through the chant's last two
        // notes of the phrase and gives a voice above it the fourth degree. 0 =
        // never. FITTED, not his share: the closes that qualify are far fewer than
        // his suspension cadences (the program stages a cadence suspension at
        // almost no close), so at 1 the program's diminished triads still stand
        // below his count, and the manner's distance from his is smallest at 1.
        // Consumer: MultiVoiceComposer, through CadencePlanner.PlanLeadingNoteTritones.
        double LeadingNoteTritoneShare = 1.0,
        // ── Ruling C156 ninth amendment (2026-11-27, the counterpoint thread) ──
        // His "yes, lengthen it and stage the suspension if that's consistent with
        // practice". In his four-voice movements the voice that steps down to the final
        // holds its note before the final a semibreve or longer in 99.8% of the
        // suspension cadences, the dissonance begins at the start of a semibreve in
        // 98.1%, and the suspended note is prepared for more than a crotchet in 99.8%
        // (CadentialTritoneProbe, section 8 of the measurement document). Where the
        // sounding chant moves in shorter notes, yes = at a close inside the piece
        // where the cadence's suspension would be staged, the chant's note before its
        // last is held a semibreve (the later notes move later, the piece grows), and
        // the suspension is staged against it with a preparation of a minim or more.
        // Only where that note already begins a semibreve and the note before it is a
        // whole number of minims; elsewhere nothing changes. Consumer:
        // CounterpointAgentDeployment (ChantCloseLengthening) and CadencePlanner.
        bool ChantLengthenedForTheSuspension = true,
        // ── Ruling C156 tenth amendment (2026-11-27), AN EXPERIMENT ON ITS OWN SWITCH ──
        // His "yes, build it on its own switch and measure". The ninth amendment's rule
        // reaches 0.72 of the 5.95 closes a piece where the pitches allow the suspension,
        // because the chant's note before its last begins on any crotchet of the
        // semibreve. Yes = where that note does not begin a semibreve, the chant's note
        // BEFORE it is lengthened as well, by the one to three crotchets that bring the
        // next note to the start of a semibreve, but only where it thereby becomes a
        // minim or a semibreve (Palestrina's stepping voice: a minim 54.1%, a semibreve
        // 21.1%; a dotted minim 0.6%); then the note before the last is held a semibreve
        // as under the ninth amendment. Read only while "Chant lengthened for the
        // suspension" is yes. Off as shipped. Consumer: ChantCloseLengthening.
        bool ChantNoteBeforeAlsoLengthenedForTheSuspension = false,
        // ── Ruling C156 eleventh amendment (2026-11-27), TWO EXPERIMENTS ON THEIR OWN SWITCHES ──
        // His "Can we get any closer to Palestrina's numbers, where they're so far off?"
        // Measured: his 7.56 suspension cadences a movement are 3.11 on the final and 4.45
        // on another degree; the program (tenth amendment's experiment on) writes 2.14 and
        // 0.03, and almost none in the two Phrygian modes.
        // Yes = the cadence's suspension is staged where the chant comes down a SEMITONE
        // onto its last note of the phrase too, the voice above rising a whole tone (his:
        // 16.8% of the suspension cadences with a stepping voice, 1.04 a movement). Off as
        // shipped. Consumers: CadencePlanner (PlanCantizans), ChantCloseLengthening.
        bool SuspensionAtThePhrygianClose = false,
        // Yes = the suspension is staged at a close inside the piece where the chant's
        // phrase ends on a degree OTHER than the mode's final, and that close then takes
        // the Full grade; every other close off the final stays as ruling C139 has it. YES
        // AS SHIPPED since ruling C222 (2026-12-31, the fitting of all the values together);
        // off before. Consumers: CadencePlanner (Plan), ChantCloseLengthening.
        bool SuspensionCadencesOnOtherDegrees = true,
        // ── Ruling C156 twelfth amendment (2026-11-28), AN EXPERIMENT ON ITS OWN SWITCH ──
        // His "yes, build it on its own switch and measure". Measured first (Design,
        // etc\CADENCES_BETWEEN_TWO_WRITTEN_VOICES_DESIGN_2026-11-28.md): in his four-voice
        // movements another voice sings on through the arrival in 81.7% of the suspension
        // cadences, and a voice that is neither of the two cadencing voices holds one note
        // through the semibreve before the arrival in 56.0% (the fifth above the arrival
        // tone 64.3%, the fourth 21.1%, the stepping voice's own tone 13.2%); the program
        // stages a suspension only with the chant as the stepping voice, at 3.5 of the
        // chant's 17 phrase ends inside a piece, and at 4.0 more the chant's last three
        // notes fit a cadence two written voices make while the chant holds another tone.
        // Yes = at a close inside the piece where no suspension is staged against the
        // chant as the stepping voice, two written voices make the suspension cadence and
        // the chant holds the fifth above the arrival tone, the fourth above it, or the
        // stepping voice's own tone, through its note before the last, held a semibreve
        // (with "Chant lengthened for the suspension" on, the chant is lengthened at these
        // closes too); the close is then full and is not evaded. Off as shipped.
        // Consumers: CadencePlanner (Plan, through CadenceBetweenWrittenVoices) and
        // ChantCloseLengthening.
        bool SuspensionCadencesBetweenTwoWrittenVoices = false,
        // The share of the closes that fit at which that cadence is planned (0 to 1).
        // 1 as built; to be fitted by mode where the count passes his.
        double BetweenTwoWrittenVoicesShare = 1.0,
        // ── Ruling C156 thirteenth amendment (2026-11-28), AN EXPERIMENT ON ITS OWN SWITCH ──
        // His "yes, build it on its own switch and measure". The tenth amendment's rule
        // lengthens the chant's one note before the held note, and only where that makes
        // it a minim or a semibreve, which leaves more than half of the closes whose
        // pitches allow the suspension as they were: the older cadence fits by pitch at
        // 6.90 phrase ends a piece and by pitch and timing at 3.46, and the search keeps
        // 3.22 of those. Yes = where the one note does not serve, the chant's TWO notes
        // before the held note are lengthened, each to a minim or a semibreve, by the
        // least time that brings the held note to the start of a semibreve with a minim
        // or a semibreve before it. Read only while "Chant note before also lengthened for
        // the suspension" is yes. Off as shipped. Consumer: ChantCloseLengthening.
        bool ChantTwoNotesBeforeLengthenedForTheSuspension = false,
        // ── Ruling C180 first amendment (2026-12-08), AN EXPERIMENT ON ITS OWN SWITCH ──
        // His finding "these pieces have no full cadence". Measured: where the frame is
        // silent (a composed cantus voice), the planner gave the rising voice the tone an
        // octave above the frame's closing tone and no part at all where that tone lies
        // outside its range: 39 in 100 of the planned cadences held no rising voice, and
        // so no suspension. Yes = the voice then closes on the highest tone of the same
        // name its range holds. Nothing changes where the frame is sung, or where the
        // octave above the frame's tone lies inside the range. YES AS SHIPPED since ruling
        // C222 (2026-12-31); off before. Consumer: CadencePlanner (Plan, PlanCantizans).
        bool RisingVoiceClosesInItsOwnRange = true,
        // (The amendment's second value, "Lowest voice holds under the suspension", is no
        // value of the style since the eighth amendment, 2026-12-29: it is the planner's
        // rule in every style.)
        // ── Ruling C180 second amendment (2026-12-08): THE SHARE OF THE PLAN'S CLOSES THAT
        // ARE FULL CADENCES, BY DEGREE ──
        // Where the frame is silent, the share of the closes inside the piece that are
        // carried out as full cadences: on the mode's final, on its fifth, on the other
        // degrees (the last two are read only while "Suspension cadences on other degrees"
        // is yes). The others are weak closes with no suspension. 1 as shipped: every close
        // the rules make full, as before. Measured with the experiments above on and these
        // at 1: full cadences in 100 semibreves 9.76 against Palestrina's 5.84 (the final
        // 5.84 against 2.48, the fifth 1.76 against 1.35, the others 2.16 against 2.01),
        // which gives 0.42, 0.77 and 0.93. Ruling C222 (2026-12-31): fitted again with the
        // sections lengthened for their soggetti (C208 first amendment), which are fewer:
        // 1, 0.9 and 1 (three samples: full cadences 5.59 in 100 semibreves against his
        // 5.84, on the final 2.26 against 2.48, on the fifth 1.42 against 1.35).
        // Consumer: CadencePlanner (Plan).
        double FullCadenceShareOnTheFinal = 1.0,
        double FullCadenceShareOnTheFifth = 0.9,
        double FullCadenceShareOnOtherDegrees = 1.0,
        // ── Ruling C204 twenty-third amendment (2026-12-29): THE SUSPENSION AT A FULL STOP ──
        // Where the frame is silent and the technique writes full stops ("Full stop at
        // section end share" above 0), the share of them whose cadence is made with a
        // suspension. The three shares above pass over the full stops. 1 as shipped: every
        // one that admits it, as before. Gesualdo has a suspension cadence before 19 of 100
        // silences of every voice; the program had one at 85. Consumer: CadencePlanner (Plan).
        double SuspensionAtAFullStopShare = 1.0,
        // ── Ruling C180 third amendment (2026-12-08); 0.78 AS SHIPPED since its ninth
        // amendment (2026-12-29, his "ship the two values now") ──
        // Where the frame is silent, the share of the full cadences inside the piece at
        // which the lowest voice comes to its closing tone by a step from above, the held
        // tone a seventh over it and resolving to a sixth, in place of leaping from the
        // fifth above or the fourth below. Palestrina's lowest voice is the stepping voice
        // at the larger part of his full cadences (64 in 100); 0.78 gives that share, the
        // piece's last cadence and the parts the search gives up being left to leap. At 0
        // the lowest voice steps only where neither leap fits. Measured on 96 pieces with
        // the value at 0.78 and at 0, in 100 semibreves: suspension cadences with a fourth
        // resolving to a third 0.8 and 2.9 (Palestrina 1.4), with a seventh resolving to a
        // sixth 2.0 and 0.3 (Palestrina 4.6). Lassus (0.25) and Gesualdo (0.4) have their own.
        // Ruling C222 (2026-12-31): 0.95, since the share below is drawn first and takes a
        // quarter of the cadences (three samples at 0.95 with 0.26 below: a seventh resolving
        // to a sixth 3.73 in 100 semibreves, a fourth to a third 1.03).
        // Consumer: CadencePlanner (Plan, PlanBass).
        double LowestVoiceStepsDownUnderTheSuspensionShare = 0.95,
        // ── Ruling C180 tenth amendment (2026-12-31, his finding "One suspension is almost
        // missing. The second resolving to a third comes about a tenth as often as in
        // Palestrina, in every trial") ──
        // Where the frame is silent, the share of the full cadences inside the piece at which
        // the HIGHEST voice is the one that steps down onto the closing tone, and the voice
        // that holds the note and rises is a voice under it: the held note a second (or a
        // ninth) under the stepping voice's, resolving to a third. The lowest voice then
        // leaps from the fifth above or the fourth below. Drawn before the share above, which
        // is read at the cadences this one leaves. The planner had the held note always
        // ABOVE the stepping voice: 0.17 such cadences in 100 semibreves against Palestrina's
        // 1.52, a fifth of his suspension cadences (in 62 of 100 of them his highest voice
        // steps down; the voice next under it holds the note in 42). 0 = never, as before.
        // 0.26 AS SHIPPED since ruling C222 (2026-12-31): three samples gave 1.40 in 100
        // semibreves (1.25 at 0.23). Lassus and Gesualdo: 0.
        // Consumer: CadencePlanner (Plan).
        double VoiceAboveStepsDownOverTheSuspensionShare = 0.26,
        // Ruling C222 (2026-12-31): No = the share above is read as 0 in a piece written around
        // a melody that stands in the score (or any notes on the page); Yes = there too. No as
        // shipped: measured on 96 such pieces, the typical time to write one was 4.6 seconds
        // with the form and 2.7 without it. Consumer: CadencePlanner (Plan).
        bool VoiceAboveStepsDownAlsoAroundAGivenMelody = false,
        // ── Ruling C188 (2026-12-13, his "one whole formula from a library"), ON A SWITCH,
        // 0 AS SHIPPED ──
        // The share of the cadences of the first kind (a voice rises a semitone from a
        // sharpened note, the lowest voice arriving on the goal's note) at which ONE
        // FORMULA with its arrangement is drawn for the three lower voices and their notes
        // are fixed at its moments (Cadences.CadenceFormulaPlanner). At those cadences the
        // voice that rises is drawn by its place among the three upper voices at
        // Palestrina's shares (39.8% the highest, 33.2% between the two others, 27.0% below
        // them). Read where the frame is silent and four voices are generated.
        // Consumers: CadencePlanner.Plan (the rising voice), MultiVoiceComposer through
        // CadenceFormulaPlanner.
        double CadenceFormulaShare = 0.0,
        // Ruling C188 third amendment: where the scale's own third above the goal is minor,
        // the share of those cadences at which the formula's third is the major one
        // (Palestrina, inside a movement: 25%). Read only while CadenceFormulaShare is
        // above 0.
        double CadenceFormulaThirdRaisedShare = 0.25,
        // Ruling C188 sixth amendment: the style's libraries of formulas. Null = Palestrina's
        // (Cadences.PalestrinaCadenceFormulas.Libraries). While it is null the Style Library
        // lists nothing of it (the rows for the formulas are the build's later part).
        IReadOnlyList<Cadences.CadenceFormulaLibrary>? FormulaLibraries = null,
        // C204 thirtieth amendment (2026-12-31): the figures a style's own formulas are drawn and
        // held by; read only where the style has libraries of its own. Not in the Style Library,
        // like the libraries.
        Cadences.CadenceFormulaFitting? FormulaFitting = null,
        // ── Ruling C204 thirtieth amendment (2026-12-31, his "yes, count Gesualdo's own cadence
        // formulas and give them to his style") ──
        // Where the frame is silent, the share of the cadences at which an INNER voice, and not
        // the highest, rises by step onto the goal; the highest voice then closes on the goal,
        // its third or its fifth by the weights of ruling C206 below. 0 = the highest voice, as
        // before, but where it cannot (C206, C207). Gesualdo: an inner voice at 73 of 100 suspension
        // cadences inside a madrigal, the highest at 25. Consumer: CadencePlanner.Plan.
        double InnerVoiceRisesToTheGoalShare = 0.0,
        // Of those, the share at which it is the lower of the inner voices. Read only while the
        // share above is above 0. Consumer: CadencePlanner.Plan.
        double LowerInnerVoiceRisesShare = 0.0,
        // ── Ruling C200 (2026-12-23) ──
        // The share of the pieces whose closing passage is sung again, note for note, in the
        // same voices. Lassus repeats a passage in the second half of 8 of his 21 four-voice
        // motets and songs. 0 = never. Only for a piece composed from its own plan, not over
        // a span of a score. Consumer: MultiVoiceComposer (ClosingRepetition).
        double ClosingRepetitionShare = 0.0,
        // The share of the suspension cadences at which the voice leaves the dissonance
        // after a crotchet and touches the resolution and the note below it in quavers
        // before the resolution is struck in its own place. Lassus's four-voice Masses and
        // motets: 21 of 91 suspension cadences; Palestrina's four-voice Masses: 6 of 220.
        // 0 = never. Consumer: MultiVoiceComposer (ResolutionQuavers).
        double QuaversAtTheResolutionShare = 0.0,
        // ── Ruling C200 first amendment (2026-12-23), from Pfisterer's study of Lassus ──
        // The share of the full cadences inside the piece at which, the lowest voice coming
        // from the fifth above the goal, a voice between it and the rising voice steps down
        // onto the goal from the tone above it, which it strikes with the dissonance; the
        // fourth voice then takes the goal's third at most of them. Lassus: at 56 of 100
        // suspension cadences some voice steps down so, the tenor under the soprano at 32;
        // Palestrina: at 81, mostly the lowest voice sounding. Read where the frame is
        // silent. 0 = never planned (it comes about only by the search's own choice).
        // Consumer: CadencePlanner.Plan.
        double InnerVoiceStepsDownUnderTheSuspensionShare = 0.0,
        // The share of the pieces that go on after the last cadence: one voice keeps the
        // final and the others move through sonorities that hold it, the lowest voice rising
        // a fifth to the final at the very end. Lassus: 8 of 17 four-voice motets and songs.
        // 0 = never. Only for a piece composed from its own plan, not over a span of a
        // score. Consumer: MultiVoiceComposer (Supplementum).
        double SupplementumShare = 0.0,
        // ── Ruling C202 (2026-12-24): figures that stood typed into the planners ──
        // How a cadence is evaded, as weights (Palestrina's counts in the 1,319 movements;
        // the fifth kind, the lower voice leaping away, 3,867, is not built): the rising voice
        // leaves the expected note; the lower voice rests; the lower voice steps up; the
        // arrival is struck again as the next entry. Consumer: SeamPlanner.
        int EvadedByTheRisingVoiceWeight = 5125,     // [CORPUS]
        int EvadedByTheLowerVoiceRestingWeight = 3867, // [CORPUS]
        int EvadedByTheLowerVoiceSteppingUpWeight = 2442, // [CORPUS]
        int EvadedByStrikingAgainWeight = 1168,      // [CORPUS]
        // The note an inner voice closes on where the frame is silent, as weights: the goal
        // in some octave (unison 5.6, octave above 11.5, octave below 4.7), its fifth, its
        // third (major 8.3, minor 5.7), in percent of 48,958 arrivals of his inner voices
        // (PALESTRINA_ANALYSIS.md §24a, ruling C97). Consumer: CadencePlanner.
        double InnerVoiceClosesOnTheGoalWeight = 21.8, // [CORPUS]
        double InnerVoiceClosesOnTheFifthWeight = 17.7, // [CORPUS]
        double InnerVoiceClosesOnTheThirdWeight = 14.0, // [CORPUS]
        // At a close with the leading note's tritone (LeadingNoteTritoneShare), the share at
        // which the voice that holds the tritone goes to the third above the goal; at the
        // others it goes to the fifth. In his four-voice movements it goes down a semitone in
        // 38.9% and down a tone in 15.3% of such cadences (to the third), up a tone in 13.1%:
        // 54.2 / (54.2 + 13.1). Consumer: CadencePlanner.PlanLeadingNoteTritones.
        double TritonePartnerClosesOnTheThirdShare = 0.805, // [CORPUS]
        // Read only while InnerVoiceStepsDownUnderTheSuspensionShare is above 0 (0 in
        // Palestrina), and measured on Lassus's 119 suspension cadences of four voices
        // (C200 first amendment). Consumer: CadencePlanner.Plan.
        // Where the lowest inner voice cannot step down onto the goal, the share at which a
        // higher one does (his soprano and alto make the two parts at 1 cadence in 100).
        double HigherInnerVoiceStepsDownShare = 0.25,
        // [DESIGNER] The share of the inner steps that come down from the fourth above the
        // goal, two minims before the step (at 27 of 100 of his the falling voice comes down
        // three steps or more). The search keeps about one in three of them.
        double InnerStepComesDownFromTheFourthShare = 0.5,
        // The share at which the voice beside the inner step closes on the goal's third (at
        // 70 of 100 of his the third sounds there; the program without it: 47).
        double ThirdBesideTheInnerStepShare = 0.8,
        // ── Ruling C206 (2026-12-26): the top voice where the goal is its highest note ──
        // Where the frame is silent and the goal of a cadence stands on the highest note of
        // the top voice's range, the share at which that voice closes there. Palestrina: at
        // 79 of the 969 such cadences of his four-voice movements (8.2%); the program did so
        // at nearly all of them. 1 = always, as before. Consumer: CadencePlanner.Plan.
        double TopVoiceClosesOnItsHighestNoteShare = 0.08, // [CORPUS]
        // At the others: the share at which it rises by step to the goal an octave lower,
        // where its range holds that (132 of the other 890); elsewhere an inner voice takes
        // the rising step and the top voice closes on the goal in a lower octave, its third
        // or its fifth, by these weights (percent of the 969).
        double TopVoiceRisesToTheLowerOctaveShare = 0.15, // [CORPUS]
        double TopVoiceClosesOnTheLowerGoalWeight = 22.1, // [CORPUS]
        double TopVoiceClosesOnTheThirdWeight = 32.5,     // [CORPUS]
        double TopVoiceClosesOnTheFifthWeight = 11.5)     // [CORPUS]
    {
        /// <summary>C156 eleventh and twelfth amendments: the experiments as the planner
        /// and the chant's lengthening read them (a method, so that the Style Library,
        /// which lists the record's values, does not list it).</summary>
        public Cadences.CadenceExperiments ExperimentSwitches()
            => new(SuspensionAtThePhrygianClose, SuspensionCadencesOnOtherDegrees,
                SuspensionCadencesBetweenTwoWrittenVoices, BetweenTwoWrittenVoicesShare,
                LeadingNoteTritoneShare, DegreeShares(),
                RisingVoiceClosesInItsOwnRange: RisingVoiceClosesInItsOwnRange,
                FullCadenceShareOnTheFinal: FullCadenceShareOnTheFinal,
                FullCadenceShareOnTheFifth: FullCadenceShareOnTheFifth,
                FullCadenceShareOnOtherDegrees: FullCadenceShareOnOtherDegrees,
                SuspensionAtAFullStopShare: SuspensionAtAFullStopShare,
                LowestVoiceStepsDownUnderTheSuspensionShare: LowestVoiceStepsDownUnderTheSuspensionShare,
                InnerVoiceStepsDownUnderTheSuspensionShare: InnerVoiceStepsDownUnderTheSuspensionShare,
                CadenceFormulaShare: CadenceFormulaShare,
                CadenceFormulaThirdRaisedShare: CadenceFormulaThirdRaisedShare,
                CadenceFormulaLibraries: FormulaLibraries ?? Cadences.PalestrinaCadenceFormulas.Libraries,
                CadenceFormulaFitting: FormulaFitting,
                InnerVoiceRisesToTheGoalShare: InnerVoiceRisesToTheGoalShare,
                LowerInnerVoiceRisesShare: LowerInnerVoiceRisesShare,
                VoiceAboveStepsDownOverTheSuspensionShare: VoiceAboveStepsDownOverTheSuspensionShare,
                VoiceAboveStepsDownAlsoAroundAGivenMelody: VoiceAboveStepsDownAlsoAroundAGivenMelody);

        /// <summary>C150: the line of the style's table of last-close procedures for
        /// the named mode; null where no line names it.</summary>
        public Cadences.LastCloseProcedureLine? LastCloseLineFor(string? modeName)
        {
            foreach (var line in LastCloseProcedures ?? PalestrinaValueReads.Of(PalestrinaLastCloseProcedures.ByMode, "last-close procedures"))
                if (string.Equals(line.Mode, modeName, System.StringComparison.Ordinal)) return line;
            return null;
        }

        /// <summary>C150: the procedure that writes the piece's last close in the
        /// named mode; LowestVoiceFirst for a mode no line names.</summary>
        public Cadences.LastCloseProcedure LastCloseProcedureFor(string? modeName)
            => LastCloseLineFor(modeName)?.Procedure ?? Cadences.LastCloseProcedure.LowestVoiceFirst;

        /// <summary>C146: the lowest voice's ways into the last sonority for the named
        /// mode; his figure over all his four-voice movements for a mode that carries
        /// no name.</summary>
        public Cadences.LastBassWays LastBassWaysFor(string? modeName) => modeName switch
        {
            "Dorian" => LastBassWaysDorian ?? PalestrinaValueReads.Of(PalestrinaLastBassWays.Dorian, "last-bass ways"),
            "Phrygian" => LastBassWaysPhrygian ?? PalestrinaValueReads.Of(PalestrinaLastBassWays.Phrygian, "last-bass ways"),
            "Lydian" => LastBassWaysLydian ?? PalestrinaValueReads.Of(PalestrinaLastBassWays.Lydian, "last-bass ways"),
            "Mixolydian" => LastBassWaysMixolydian ?? PalestrinaValueReads.Of(PalestrinaLastBassWays.Mixolydian, "last-bass ways"),
            "Aeolian" => LastBassWaysAeolian ?? PalestrinaValueReads.Of(PalestrinaLastBassWays.Aeolian, "last-bass ways"),
            "Ionian" => LastBassWaysIonian ?? PalestrinaValueReads.Of(PalestrinaLastBassWays.Ionian, "last-bass ways"),
            _ => PalestrinaValueReads.Of(PalestrinaLastBassWays.AllModes, "last-bass ways of all modes"),
        };

        /// <summary>C143: his share for the named mode; the share over all six modes
        /// (0.80) for a mode that carries no name.</summary>
        public double LastSonorityMajorThirdShare(string? modeName) => modeName switch
        {
            "Dorian" => LastSonorityMajorThirdDorian,
            "Phrygian" => LastSonorityMajorThirdPhrygian,
            "Lydian" => LastSonorityMajorThirdLydian,
            "Mixolydian" => LastSonorityMajorThirdMixolydian,
            "Aeolian" => LastSonorityMajorThirdAeolian,
            "Ionian" => LastSonorityMajorThirdIonian,
            _ => 0.80,
        };

        /// <summary>C156: the cadence degrees a close is drawn among, each as scale
        /// steps above the final with its share: the final itself, the 5th (+4
        /// steps), the 4th (+3), the 2nd (+1), the 3rd (+2), the 6th (+5) and the
        /// 7th (+6). The shares are relative weights; they need not sum to 1.</summary>
        public (int Steps, double Share)[] DegreeShares() => new[]
        {
            (0, DegreeFinalShare),
            (4, DegreeFifthShare),
            (3, DegreeFourthShare),
            (1, DegreeSecondShare),
            (2, DegreeThirdShare),
            (5, DegreeSixthShare),
            (6, DegreeSeventhShare),
        };
    }

    /// <summary>Ruling C146: Palestrina's ways of bringing the lowest voice to a
    /// movement's last sonority, counted on his four-voice movements by mode
    /// (Tests\Zylafaun.Tests\HarmonicFlowComparisonProbe.DumpFinalCloseVoices; the
    /// mode named from the lowest tone of the last sonority). Each line: movements
    /// from the fifth, from the fourth, by step from above, of all the mode's
    /// movements; then of those from the fifth, the ones falling a fifth; of those
    /// from the fourth, the ones rising a fifth. The rest come another way (from
    /// the tone below, the final itself held or struck again, rarer leaps): Dorian
    /// 8 of 136, Mixolydian 18 of 129, Lydian 2 of 56, Phrygian 5 of 35 (four from
    /// the tone below), Aeolian 9 of 98, Ionian 4 of 41. Last, of the closes of each
    /// way, the ones whose last sonority holds a major third: every close from the
    /// fourth does, in every mode (158 of 158); a Phrygian movement never comes from
    /// the fifth, so its share there is taken as the mode's own, 1.</summary>
    public static class PalestrinaLastBassWays
    {
        public static Cadences.LastBassWays Dorian { get; } =          // [CORPUS] 136 movements
            new(54 / 136.0, 35 / 136.0, 39 / 136.0, 41 / 54.0, 27 / 35.0, 46 / 54.0, 35 / 35.0, 12 / 39.0,
                ThirdAfterTheFifth: A(35, 0, 11, 0), ThirdAfterTheFourth: A(1, 31, 0, 3), ThirdAfterAStep: A(0, 3, 9, 0));
        public static Cadences.LastBassWays Phrygian { get; } =        // [CORPUS] 35 movements; the step is the semitone
            new(0 / 35.0, 24 / 35.0, 6 / 35.0, 0.5, 20 / 24.0, 1.0, 24 / 24.0, 6 / 6.0,
                ThirdAfterTheFifth: null, ThirdAfterTheFourth: A(0, 23, 0, 1), ThirdAfterAStep: A(0, 6, 0, 0));
        public static Cadences.LastBassWays Lydian { get; } =          // [CORPUS] 56 movements
            new(23 / 56.0, 12 / 56.0, 19 / 56.0, 13 / 23.0, 8 / 12.0, 19 / 23.0, 12 / 12.0, 9 / 19.0,
                ThirdAfterTheFifth: A(9, 0, 8, 4), ThirdAfterTheFourth: A(2, 11, 0, 0), ThirdAfterAStep: A(0, 4, 4, 1));
        public static Cadences.LastBassWays Mixolydian { get; } =      // [CORPUS] 129 movements
            new(35 / 129.0, 38 / 129.0, 38 / 129.0, 23 / 35.0, 21 / 38.0, 29 / 35.0, 38 / 38.0, 18 / 38.0,
                ThirdAfterTheFifth: A(25, 0, 4, 0), ThirdAfterTheFourth: A(0, 34, 0, 4), ThirdAfterAStep: A(0, 10, 6, 2));
        public static Cadences.LastBassWays Aeolian { get; } =         // [CORPUS] 98 movements
            new(28 / 98.0, 42 / 98.0, 19 / 98.0, 14 / 28.0, 26 / 42.0, 21 / 28.0, 42 / 42.0, 9 / 19.0,
                ThirdAfterTheFifth: A(18, 0, 3, 0), ThirdAfterTheFourth: A(1, 38, 0, 3), ThirdAfterAStep: A(1, 6, 2, 0));
        public static Cadences.LastBassWays Ionian { get; } =          // [CORPUS] 41 movements
            new(24 / 41.0, 6 / 41.0, 7 / 41.0, 23 / 24.0, 3 / 6.0, 18 / 24.0, 6 / 6.0, 7 / 7.0,
                ThirdAfterTheFifth: A(5, 0, 13, 0), ThirdAfterTheFourth: A(0, 6, 0, 0), ThirdAfterAStep: A(0, 5, 1, 1));
        public static Cadences.LastBassWays AllModes { get; } =        // [CORPUS] all 499 four-voice movements
            new(165 / 499.0, 158 / 499.0, 129 / 499.0, 115 / 165.0, 106 / 158.0, 134 / 165.0, 158 / 158.0, 62 / 129.0,
                ThirdAfterTheFifth: A(92, 0, 39, 4), ThirdAfterTheFourth: A(4, 143, 0, 11), ThirdAfterAStep: A(1, 34, 22, 4));

        /// <summary>C146 first amendment (2026-11-19 night): his voices on the last
        /// sonority's major third after one way of the lowest voice, counted — from the
        /// second, from the fourth, from the fifth, from the third itself (held over or
        /// struck again) — as shares of their sum. Counted on the same movements
        /// (DumpFinalCloseVoices, the table "How the voice on the last sonority's major
        /// third reaches it"); no voice of his comes another way. A Phrygian movement
        /// never comes from the fifth, so none is stated there.</summary>
        private static Cadences.ThirdApproachShares A(int second, int fourth, int fifth, int itself)
        {
            double sum = second + fourth + fifth + itself;
            return new(second / sum, fourth / sum, fifth / sum, itself / sum);
        }
    }

    /// <summary>Ruling C150 (2026-11-21): the Late Renaissance polyphony style's table of
    /// last-close procedures, one line a mode, with his figure for which voice
    /// holds the last sonority's major third (counted on his four-voice movements
    /// whose last sonority holds one, the voices above the lowest counted from the
    /// top by their closing pitch: the top voice, the second from the top, the
    /// third from the top; <c>HarmonicFlowComparisonProbe.DumpFinalCloseVoices</c>,
    /// the table "Which voice holds the last sonority's major third").
    /// <para>Phrygian takes MajorThirdFirst because his Phrygian close differs in
    /// kind from the other modes', not in degree: all 35 of his four-voice Phrygian
    /// movements end with the major third (the other modes 68 to 85%), and his
    /// lowest voice never comes to the last sonority from the fifth there (the
    /// other modes 27 to 59%). Under LowestVoiceFirst the third is the part given
    /// up when the close cannot be fitted, which he does in about one Dorian piece
    /// in four and in no Phrygian piece; our Phrygian pieces lost it in 16 of 150
    /// (seeds 1 to 216).</para></summary>
    public static class PalestrinaLastCloseProcedures
    {
        public static IReadOnlyList<Cadences.LastCloseProcedureLine> ByMode { get; } = new Cadences.LastCloseProcedureLine[]
        {
            new("Dorian", Cadences.LastCloseProcedure.LowestVoiceFirst, new(25, 32, 43)),      // [CORPUS] 100 voices
            new("Phrygian", Cadences.LastCloseProcedure.MajorThirdFirst, new(15, 1, 19)),      // [CORPUS] 35 voices
            new("Lydian", Cadences.LastCloseProcedure.LowestVoiceFirst, new(16, 11, 20)),      // [CORPUS] 47 voices
            new("Mixolydian", Cadences.LastCloseProcedure.LowestVoiceFirst, new(32, 28, 43)),  // [CORPUS] 103 voices
            new("Aeolian", Cadences.LastCloseProcedure.LowestVoiceFirst, new(15, 20, 45)),     // [CORPUS] 80 voices
            new("Ionian", Cadences.LastCloseProcedure.LowestVoiceFirst, new(5, 21, 9)),        // [CORPUS] 35 voices
        };
    }

    /// <summary>Vertical-sonority numbers a style owns — the C25.6 sonority
    /// layer's data (mechanism ruling presented when Phase 4 is reached).</summary>
    public sealed record SonorityProfile(
        // Ruling C156 second amendment (2026-11-25): these five are refitted from the old
        // 37-movement sample (0.608, 0.793, 0.743, 0.528, 0.851) to the 1,319-movement
        // corpus (PALESTRINA_CORPUS_HEURISTICS.md §6; TextureAndTriadMeasureProbe gives
        // them back). Measured by sonority slices of sounding time.
        double TriadTimeShare = 0.582,          // [CORPUS] complete triad share of sounding time; 64.2% when 3+ voices sound; no consumer yet
        double RootPositionShare = 0.772,       // [CORPUS] of triad time; first inversion 19.9%, 6-4 2.9% (tissue); no consumer yet
        double RootDoubledShare = 0.728,        // [CORPUS] 4+ voices; fifth 30.1%, third 24.4% — third-doubling ordinary; no consumer yet
        double RootMotionFifthClassShare = 0.488, // [CORPUS] triad-to-triad, contiguous slices; steps 17.2%, thirds 26.3%; no consumer yet
        double DissonanceResolvesToTriadShare = 0.831, // [CORPUS] X → complete triad; no consumer yet
        // Corpus §4 rule 2: every dissonant vertical lasts ≤ ONE MINIM =
        // 2 quarters in original values, an engine half note (77% ≤ half
        // that; unit restated 2026-08-16, old-sample value). Re-measured
        // per tone 2026-08-29 (the dissonance-factors battery): 99.1% of
        // 223,184 dissonant tone events fit it; held tones p90 at half.
        // CONSUMER (ruling C75, 2026-08-29): the engine's C75 refusal — a
        // candidate tone whose contiguous interval-class-dissonant stretch
        // exceeds this many quarters is refused ("dissonance-overlong").
        double DissonantVerticalCapQuarters = 2.0, // [CORPUS] consumer: C75 duration cap (JointVoiceSearchEngine)
        // ── The D109 metric gate on the stable ceiling ──────────────────
        // Ruling D109 (2026-08-06) answers ISS-135(a): the stable ceiling
        // stays a REFUSAL, but where it refuses is gated by the attack's
        // metric position. Each scale multiplies SonorityPolicy.Limit for
        // one metric class; 1.0 is the flat ceiling exactly, so a style
        // with no SonorityProfile — and every class left at 1.0 — is
        // byte-identical.
        //
        // The three classes are the corpus's own grid (tension heuristics
        // §2.2). Since the 2026-08-15 enlargement the corpus states its
        // grid in original values, so its minim IS the engine's minim —
        // no translation (heuristics §1.1). Measured share of
        // time above the 11.5 ceiling, by class:
        //   strong minim   47.6% of time, mean 8.52, 13.4% above
        //   weak minim     34.5% of time, mean 8.65,  7.9% above
        //   off the grid   17.9% of time, mean 16.57, 58.4% above
        // 53.4% of ALL above-ceiling time is off the minim grid. On the
        // grid the flat ceiling is defensible and is left alone; off it the
        // flat ceiling would refuse the majority of what the style does.
        double OffGridCeilingScale = 2.5,      // [DESIGNER-FROM-CORPUS] off-grid p90 is 30.70 = 2.67× the ceiling; 2.5 admits most of that band and still refuses its extremes
        double StrongMinimCeilingScale = 1.0,  // [CORPUS] unchanged: 13.4% above is what the existing resolution-obligation path already models (T4's "prepared suspension")
        double WeakMinimCeilingScale = 1.0,    // [CORPUS] unchanged: the strictest class at 7.9% above; its extra strictness is FIGURAL, not magnitude (T5), so it belongs to the treatment grammar, not the ceiling
        // ── The C69 outlier refusal ─────────────────────────────────────
        // Ruling C69 (2026-08-27): the tension analysis is a general fault
        // detector. A vertical whose tension stands above its own metric
        // class's ceiling by MORE than this factor is refused outright — no
        // preparation, no resolution obligation, no door — and the search
        // tries other tones. The factor multiplies the class-scaled ceiling
        // (11.5 on the minim grid, 28.75 off it) — and, per the C69 first
        // amendment (2026-08-29), NEVER the spanned transitional allowance:
        // the 1.5 governs only the door threshold, so the fault line is the
        // same whichever voice's perspective tests the column. Everything a
        // class admits FREELY today is untouched; only the escape above
        // the ceiling is bounded. The
        // filed case: the seed-12345 m4 false-relation chord (C natural
        // struck against a plan-pinned C#) stood at 25.7 against the
        // strong-minim 11.5 and passed through the resolution-obligation
        // door; at 2.0 the door ends at 23.0 and that chord is refused.
        double OutlierTensionScale = 2.0,      // [DESIGNER] knob candidate — no corpus measurement backs the 2.0 yet
        // ── The C75 first amendment: the held-tone discipline (2026-08-29) ──
        // The factors battery's per-kind refinement, his order ("make that
        // first contextually conditioned refinement"): a tone that becomes
        // dissonant WHILE HELD, with the stretch beginning off the semibreve
        // onset (not suspension-shaped), follows the holds' own tighter
        // discipline — corpus passive/irregular holds sit 98% within one
        // quarter (p90 = 1.0). This deliberately targets the practice's
        // CENTER, clipping its own 2–10% tail — a generation target, not a
        // validation bound; relax the knob to re-admit the tail. Struck
        // dissonance and semibreve-aligned held stretches (the suspension
        // form) keep DissonantVerticalCapQuarters.
        double DissonantHoldCapQuarters = 1.0, // [CORPUS] holds p90; consumer: C75 duration cap (JointVoiceSearchEngine)
        // ── Ruling C102: the preference for the held tone's suspension ──────
        // C101 licensed a strike against a held tone as that tone's
        // suspension; the search was then indifferent between it and a
        // consonance, and Palestrina is not: 43.8% of the four-voice corpus's
        // held-over notes are graded a suspension. The amount subtracted from
        // a candidate's ranking cost when its strike forms one, fitted by
        // measurement (GeneratedConsonantFourthProbe, GENERATED_FOURTH_PREFERENCE).
        // Measured 2026-11-02, 40 four-voice pieces each: the share of held-over
        // notes graded a suspension 6.6% at 0, 7.1% at 10, 8.9% at 30, 9.3% at
        // 100, 9.9% at 300, solves 40/40/39/39/37 — the corpus's 43.8% is out of
        // its reach (the held note's next note steps down 10-32% of the time,
        // the corpus's 65-82%); 30 is where the gain levels off.
        double HeldSuspensionPreference = 30.0, // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine)
        // ── Ruling C113: the striking voice at a suspension's resolution ────
        // Palestrina's agent of a suspension (the voice that struck against
        // the held note) lands on the resolution tone in unison 0.15% of the
        // time and at an octave 0.66%; holds through the resolution 64.8%,
        // moves by step 30.0%, leaps 5.2% (26,964 agents, every movement;
        // Design, etc\AGENT_AT_RESOLUTION_PLAN.md §2). The unison is REFUSED
        // (the engine's agent-on-resolution-tone gate); these three are
        // priced, added to a candidate's ranking cost, fitted by measurement
        // (GeneratedConsonantFourthProbe, GENERATED_FOURTH_OCTAVE_PRICE,
        // _MOVE_PRICE, _LEAP_PRICE). 0 = indifferent.
        double AgentOctaveAtResolutionPrice = 300.0,  // [CORPUS-FITTED] the agent landing on the resolution tone at an octave
        double AgentMovesAtResolutionPrice = 30.0,    // [CORPUS-FITTED] forming a suspension whose agent attacks at the resolution
        double AgentLeapAtResolutionPrice = 30.0,     // [CORPUS-FITTED] the agent leaping from its strike note at the resolution
        // ── Ruling C120: a voice on the wrong side of a sounding cantus firmus ──
        // Where the side rule is lifted (the voices in their parts' compasses
        // around a given chant, C119), the amount added to a candidate's ranking
        // cost when it sounds on the other side of the cantus from its place —
        // a voice placed above sounding below it, a voice below above it — per
        // the voice's position (top, inner, bottom). Palestrina's voices against
        // a tenor (crossing_prevalence.csv, the 411 four-voice movements with one
        // voice named tenor, share of the time the two sound together): the
        // altus below it 11.5%, the cantus 0.6%, the bassus above it 2.8%.
        // FITTED 2026-11-06 (ruling C120; SoloStretchProbe, his agent, 2 above +
        // 1 below the Cantus line, six points, 96 seeds, the chant given exactly):
        // with no price the top voice crosses 0.5% and the voice next above
        // 10.7% — his rates already — and the bottom voice 10.3%; the bottom
        // price at 30 / 100 / 200 / 250 / 300 / 1000 puts it at 6.2 / 4.5 / 3.6
        // / 3.5 / 2.5 / 1.6%, 94 of 96 solved at every value. REFITTED by C120's
        // second amendment, the ranges centred against the chant (the voice next
        // above now singing at his altus's distance): unpriced the voice next
        // above crosses 17.9% and the bottom voice 1.4% (top 0.3); inner 30 / 100
        // / 300 → 14.8 / 11.9-12.2 / 8.0%; bottom 0 / 100 → 4.9 / 2.3% (with an
        // inner price); 96 of 96 solved at every value. 0 = indifferent.
        double CantusCrossingPriceTop = 0.0,          // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine)
        double CantusCrossingPriceInner = 100.0,      // [CORPUS-FITTED] consumer: the candidate ranking
        double CantusCrossingPriceBottom = 100.0,     // [CORPUS-FITTED] consumer: the candidate ranking
        // C120 first amendment (2026-11-06, his "yes"): the unison with the
        // sounding cantus firmus, refused by the side rule and free once it is
        // lifted, priced the same way, per position. Palestrina's voices in
        // unison with a tenor (the same reading): the altus 4.6%, the cantus
        // 1.0%, the bassus 5.3%; ours unpriced 0.3 / 8.9 / 4.4% — the top and
        // bottom voices UNDER his rate, which a price cannot raise, so theirs are
        // 0. FITTED 2026-11-06 (the C120 probe): the inner price at 30 / 100 /
        // 300 / 1000 puts the voice next above at 8.0 / 7.3 / 6.9 / 6.9%, 94 of
        // 96 solved at every value — the plateau: the price only orders the
        // candidates, and at 300 the unison is already tried last, so what is
        // left is taken where every other tone failed (not the cantus moving onto
        // a held note, 0.1%; not a phrase's closing note, 0.2%; not the imitation
        // plan — refusing a planned unison left 7.0%). 0 = indifferent.
        double CantusUnisonPriceTop = 0.0,            // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine)
        double CantusUnisonPriceInner = 300.0,        // [CORPUS-FITTED] consumer: the candidate ranking
        double CantusUnisonPriceBottom = 0.0,         // [CORPUS-FITTED] consumer: the candidate ranking
        // ── Rulings C142 to C145 (2026-11-19, the Harmonic Flow thread) ─────────
        // C142, his words: "for the classical polyphony idiom style, we want
        // everything tuned to weights and heuristics that meet that end" — that
        // the agent's measured figure meets Palestrina's, mode by mode. Measured
        // by Tests\Zylafaun.Tests\HarmonicFlowComparisonProbe.cs: fifty four-voice
        // pieces in each of Dorian on D, Mixolydian on G, Lydian on F and Phrygian
        // on E, against his four-voice movements of the same mode (136, 129, 56,
        // 35); Design, etc\HARMONIC_FLOW_OURS_AGAINST_PALESTRINA.md.
        //
        // C143: a voice closes the piece on the tone the piece closes on, its
        // fifth or its major third; the MINOR third and every other tone are
        // refused there. His last sonority holds a minor third in 1% of Dorian
        // and 2% of Aeolian movements and in none of the other modes', and some
        // other tone in 0 to 2% (7% of Lydian); ours unruled holds a minor third
        // in 66% (Dorian), 16%, 16% and 72% (Phrygian). Where this is on, the
        // major third of the piece's close is admitted to a voice above the
        // bottom even where it lies outside the mode (raised by ficta), and is
        // refused unless reached as he reaches it
        // (LineRefusalRules.RefusesPieceEndMajorThirdApproach).
        bool LastSonorityOtherTonesRefused = true,    // [CORPUS] consumer: the candidate refusals (JointVoiceSearchEngine)
        // C143: a piece the search cannot finish in its LAST phrase under that
        // refusal is written once more with the refusal lifted (MultiVoiceComposer):
        // the other tones then pay this price, so that such a close is tried last.
        // His 1 to 2% of minor thirds in Dorian and Aeolian are of this kind: the
        // exception, not a choice. 0 = no second writing.
        double LastSonorityOtherTonePrice = 1000.0,   // [DESIGNER] consumer: the candidate ranking, second writing only
        // C143: the amount added to a candidate's ranking cost when it closes the
        // piece on that major third and the cadence plan did not put it there, so
        // that the final and the fifth are tried first and the plan's draw (his
        // share of last sonorities with a major third, CadenceProfile) still
        // governs how often it is heard. MEASURED on the way to this value, the
        // Audit's path, 32 seeds, pieces written by the stored agent "Friday the
        // 13th, #1": 31 before the ruling; 29 with the minor third refused and
        // the raised third open only to the planned voice (two pieces left with
        // no close at all in their last phrase); 32 with the other tones priced
        // at 1000 in place of the refusal, but then 6% of pieces ended on a
        // minor third again (his 1%), the search taking that way out too
        // readily. 0 = indifferent.
        double LastSonorityUnplannedMajorThirdPrice = 300.0, // [CORPUS-FITTED] consumer: the candidate ranking
        // C144: the amount added to a candidate's ranking cost when it puts the
        // THIRD of the sonority in the lowest sounding voice (the sonority, as far
        // as it stands at the candidate's attack, holds a sixth and no fifth over
        // its lowest tone, and the candidate is that lowest tone or that sixth).
        // His lowest voice carries the third in 20.5, 20.3, 21.6 and 22.2% of root
        // events (Dorian, Mixolydian, Lydian, Phrygian); ours unpriced 34.8, 36.5,
        // 35.4 and 36.8%. FITTED in Dorian, seeds 1 to 72: 0 / 100 / 200 / 300 →
        // 35.4 / 21.2 / 19.2 / 18.4%; at 100, on pieces it was not fitted on:
        // 20.7, 23.0, 21.9, 23.7%. 0 = indifferent.
        double ThirdInLowestVoicePrice = 100.0,       // [CORPUS-FITTED] consumer: the candidate ranking
        // C145: the amount, per bit, added to a candidate's ranking cost when it
        // sings either form of the one degree the mode holds in two forms (B flat
        // beside B natural, or their transposed equals; the chant's flat form is
        // admitted to the mode by C14.5). A form is charged the bits of its share
        // among the two in his movements of the piece's mode (minus log2), so the
        // commoner form costs little and the rarer much. The shares are the flat
        // form's part of the two forms' note time: Dorian 2.1% of all note time
        // against 6.3%, Mixolydian 0.6 against 8.4, Lydian 8.5 against 1.1,
        // Phrygian 0.2 against 9.1 — in Lydian he sings the flat form and all but
        // never the natural, the reverse of the other three. Ours unpriced: 5.2
        // against 7.4, 6.6 against 10.8, 6.7 against 7.3, 4.5 against 10.7; at 25
        // per bit: 1.8 against 6.8, 2.2 against 11.3, 6.4 against 2.9, 1.4 against
        // 11.6. (Mixolydian and Phrygian stay above his: nearly every commissioned
        // chant sings B flat, and its tones reach the piece through the soggetti.)
        // 25 keeps the difference of 40 between the two forms that was fitted in
        // Dorian. 0 = indifferent.
        double TwoFormDegreePricePerBit = 25.0,       // [CORPUS-FITTED] consumer: the candidate ranking
        double TwoFormFlatShareDorian = 0.25,         // [CORPUS] the flat form stands 8 semitones above the final
        double TwoFormFlatShareMixolydian = 0.067,    // [CORPUS] 3 semitones above the final
        double TwoFormFlatShareLydian = 0.885,        // [CORPUS] 5 semitones above the final
        double TwoFormFlatSharePhrygian = 0.022,      // [CORPUS] 6 semitones above the final
        // C147 (2026-11-20, the Harmonic Flow thread): where the style rules the
        // last sonority (C143), a voice the cadence plan did not give the major
        // third may not close the piece on it — the plan's draw (his share of last
        // sonorities with a major third, by mode) is then the whole of how often
        // the third is heard. The price above did not hold it: with only the
        // price, the last sonority held a major third in 94% of our Mixolydian and
        // 92% of our Lydian pieces against his 80 and 75, a voice the plan left on
        // the final or the fifth taking the mode's own major third. A piece the
        // search cannot finish in its last phrase under this refusal is written
        // once more with it lifted to the price (MultiVoiceComposer), and the user
        // may be asked whether to keep such a piece (Settings ▸ Other, under Notifications).
        bool LastSonorityUnplannedMajorThirdRefused = true, // [CORPUS] consumer: the candidate refusals (JointVoiceSearchEngine)
        // Ruling C156 fifth amendment (2026-11-25), his "Try this. rule: neither member of
        // the tritone may leave the tritone by leap. Neither may they move in parallel":
        // an experiment on a switch, off as shipped until the seventh amendment (below)
        // fitted it and shipped it on. On: a complete diminished triad with
        // its third lowest is let through the consonance ceiling; a tritone between two
        // notes that both stand above the lowest note is not judged a dissonance; and every
        // tritone between two voices is bound by his rule (no note leaves it by more than a
        // tone; the two do not leave it together in the same direction). Palestrina's
        // four-voice movements break the first part at 4.8% of the tritones in a complete
        // diminished triad and the second at 24.9% (TritoneExitProbe).
        // Sixth amendment (the same evening, his "yes, bind the B"): on, the root of a
        // diminished triad is bound too. Its voice's next note lies a semitone above it or a
        // tone below it, and while it sounds on no voice strikes a note outside the triad
        // (JointVoiceSearchEngine.DiminishedRootLeftBadly). Palestrina's root goes up a
        // semitone in 78.5% and down a tone in 16.2% (DiminishedTriadFollowProbe).
        bool DiminishedTriadsAdmitted = true, // [CORPUS-FITTED] shipped on by the seventh amendment; consumer: JointVoiceSearchEngine (the ceiling, the pair gate, TritoneLeftBadly)
        // ── Ruling C156 seventh amendment (2026-11-26), his "the rule I proposed was strictly
        // an experiment ... go through what we have in terms of preference-weights and
        // algorithms (rules, that is), and figure out the best way to get close to Palestrina
        // in our defaults". Six values, read only while the diminished triad is admitted,
        // fitted over the same 480 seeds in eight modes and both writing techniques
        // (Design, etc\DIMINISHED_TRIAD_FIT_2026-11-26.md; the corpus's own description of
        // his diminished triad is PALESTRINA_CORPUS_HEURISTICS.md section 14).
        // The two notes of a tritone may leave it together in the same direction where they
        // arrive a fourth apart (the F below the B, F up to G with B up to C). Palestrina's
        // four-voice movements do it at 42.1% of the tritones of a diminished triad with the
        // F below the B, and leave together otherwise at 3.2%. No = the second part of his
        // trial rule as he spoke it.
        bool TritoneLeftTogetherOntoAFourth = true,          // [CORPUS] consumer: JointVoiceSearchEngine.TritoneLeftBadly
        // No diminished triad BEGINS on a strong minim (the bar's start, the bar a
        // semibreve). His begin there in 12.1% (the third lowest), on the weak minim in 65.7%.
        bool DiminishedTriadsOffTheStrongMinim = true,       // [CORPUS] consumer: the candidate refusals (JointVoiceSearchEngine.DiminishedFormedRefusal)
        // No diminished triad stands longer than a minim. 97.1% of his last a minim or less.
        bool DiminishedTriadsAMinimAtMost = true,            // [CORPUS] consumer: the candidate refusals (the same)
        // Taken from the ranking cost of a note a semitone above its voice's note before,
        // where that note was the root of a diminished triad sounding to its end. His root
        // rises a semitone in 78.5% and falls a tone in 16.2%.
        double DiminishedRootRisesPreference = 200.0,        // [CORPUS-FITTED] consumer: the candidate ranking (JointVoiceSearchEngine)
        // Taken from the ranking cost of a note that completes a diminished triad over a
        // lowest note whose voice is already written to step down a tone no later than that
        // note's end; and added where the lowest note is written to do anything else. His
        // lowest note steps down a tone in 73.5% of his diminished triads with the third
        // lowest and stays in 11.2%. A note that completes one does not pay
        // ThirdInLowestVoicePrice (C144): the third lowest is this triad's own position.
        double DiminishedOverDescendingLowestPreference = 400.0, // [CORPUS-FITTED] consumer: the candidate ranking
        double DiminishedOverStandingLowestPrice = 400.0,        // [CORPUS-FITTED] consumer: the candidate ranking
        // ── Ruling C157 (2026-11-28, ISS-264; his "yes, repair the parallel octaves,
        // unisons and fifths first"). Two voices that strike new notes together, both
        // moving the same way, a perfect fifth apart before and after, or an octave or a
        // unison apart before and after: in his four-voice movements 0.23 in 1,000
        // moments where two voices both move; the program's, priced only (weight 100),
        // 181. With this on, a note that would move so stands BEHIND every other note
        // the voice may sing there, and a tone that a cadence plan or an entry fixes is
        // refused when it would move so. It is not refused outright: measured, refused
        // outright the search wrote 6 pieces of 240 (JointVoiceSearchEngine,
        // ParallelPerfectPolicy). Off = a price only, as before the ruling.
        bool ParallelFifthsAndOctavesOnlyAsTheLastChoice = true, // consumer: the candidate ranking and refusals (JointVoiceSearchEngine)
        // ── Ruling C158 (2026-11-28, his "yes, forbid them outright when there are fewer
        // than 7 voices and allow parallel octaves and unisons in the two bass voices the
        // eight-voice cases if that solves problems in the other voices"). Read only while
        // the value above is yes. Under the writing technique Note by note such a note is
        // REFUSED outright, not put last: measured, 233 of 240 pieces written (238 with the
        // last choice) and none left (Design, etc\PARALLELS_AND_HELD_NOTES_MEASUREMENT_2026-11-28.md
        // section 3). Under Rhythm figures it stays the last choice (refused outright there,
        // 6 of 240 are written). His own rate, in 1,000 moments where two voices both move:
        // 0.23 in four voices, 0.49 in six, 2.01 in seven, 1.31 in eight (section 9).
        bool ParallelFifthsAndOctavesRefusedUnderNoteByNote = true, // [CORPUS] consumer: the candidate refusals (JointVoiceSearchEngine, through MultiVoiceComposer)
        // In a piece of this many voices or more, the two lowest voices may move in parallel
        // octaves or unisons, as the last choice, where the refusal above stands; their
        // fifths, and every other pair's, stay refused. 0 = never. The program writes five
        // voices at most at present, so the licence does not act yet.
        int LowestTwoVoicesMayMoveInOctavesFromVoices = 7, // his word; consumer: the same
        // ── Ruling C190 (2026-12-16), his three findings in one piece: "it's just awful", a
        // diminished triad "that isn't resolved properly", and "a general rule against weak
        // openings". Consumer of all nine: JointVoiceSearchEngine.OpeningAndForms.cs. A note
        // a plan or the user fixed is not judged.
        // B natural and B flat straight after one another in two voices: 0.40 in 1,000 of his
        // semibreves, the program's 4.35 with the cross relation priced only.
        bool OtherFormStraightAfterRefused = true,           // [CORPUS]
        // The fifth of a diminished triad (the F of B, D and F) falls silent while its root
        // sounds on: 1 of his 3,449 triads.
        bool DiminishedFifthSilentUnderItsRootRefused = true, // [CORPUS]
        // The opening, where three or more voices begin together (101 of his 499 four-voice
        // movements). The first chord has a third or a fifth over its lowest note and no
        // fourth or sixth: 100 of his 101.
        bool OpeningChordOnItsRoot = true,                   // [CORPUS]
        // No minim in this many crotchets from the start begins with a dissonance: 99 of 101
        // for two measures.
        int OpeningConsonantMinimsForCrotchets = 8,          // [CORPUS]
        // The share of the pieces with no chord with a sixth over its lowest note in the first
        // two measures: 91 of 101.
        double OpeningSixthRefusedShare = 0.81,              // [CORPUS-FITTED]
        // The share of the pieces with no dissonance between the minims there either: 94 of 101.
        double OpeningPassingDissonanceRefusedShare = 0.91,  // [CORPUS-FITTED]
        // What the lowest voice's first note pays in the ranking where it is not the mode's
        // final, and the parts of it the fifth and the fourth pay. His lowest voice begins on
        // the final in 41 of 101, the fifth 24, the fourth 13.
        double OpeningLowestVoiceOtherDegreePrice = 1000.0,  // [CORPUS-FITTED]
        double OpeningLowestVoiceFifthPriceShare = 0.0,      // [CORPUS-FITTED]
        double OpeningLowestVoiceFourthPriceShare = 0.8,     // [CORPUS-FITTED]
        // ── Ruling C191 (2026-12-19), his finding in one piece: "its approach and resolution do
        // not feel right". A held dissonance = a note held over a semibreve's beginning that is
        // dissonant there with a note struck there and then falls a step; 5,426 of his with four
        // voices sounding. Consumer of all seven: JointVoiceSearchEngine.HeldDissonances.cs.
        // A note a plan or the user fixed is not judged.
        // The other voices, those on the held note's own name left out, are all on one note
        // name: 7 of Palestrina's 5,426.
        bool HeldDissonanceAgainstOneNoteNameRefused = true, // [CORPUS]
        // The share of the bars at which no two of the other voices may stand on one pitch
        // under it: they do at 87 of his 5,426.
        double HeldDissonanceOthersOnOnePitchRefusedShare = 0.95, // [CORPUS-FITTED]
        // The note fallen to lasts a crotchet or less and goes back to the held note's pitch:
        // 1 of his 5,426.
        bool HeldDissonanceStraightBackRefused = true,       // [CORPUS]
        // First amendment, the same day: another voice sounds the held note's own note name, in
        // any octave, where the held note is dissonant with the lowest voice: 3 of Palestrina's
        // 5,087. Where it is consonant with the lowest voice he writes it at 17 of 307: free.
        bool HeldDissonanceDoubledRefused = true,            // [CORPUS]
        // Second amendment, the same day. A restruck dissonance = a note on a semibreve's beginning
        // that repeats the voice's note before it, is dissonant there with the lowest voice or with a
        // note struck there, and then falls a step; 368 of Palestrina's with three or four voices
        // sounding. Another voice already sounds the note fallen to, in any octave: 2 of the 368. It
        // lasts less than a minim: 4. Third amendment, the same evening: on the semibreve's second
        // minim as well; there 3 and 17 of Palestrina's 476.
        bool RestruckDissonanceResolutionSoundingRefused = true, // [CORPUS]
        bool RestruckDissonanceUnderAMinimRefused = true,    // [CORPUS]
        // From the third bar on, a semibreve begins with all the voices, four or more, on one
        // note name: 3 in his 499 movements. The piece's last chord is not judged.
        bool EveryVoiceOnOneNoteNameRefused = true,          // [CORPUS]
        // ── Ruling C192 (2026-12-19), his finding in one piece: "Seems odd, but it may not be". A
        // crotchet on the second or fourth beat a step below the notes before and after it, while
        // another voice holds the very pitch the voice leaves and goes back to: 56 of Palestrina's
        // 3,063 dissonant lower neighbours there with three or four voices sounding (6 of 795 on
        // the second beat). Consumer: JointVoiceSearchEngine.ReturnsAndCrotchetPairs.cs. A note a
        // plan or the user fixed is not judged.
        bool ReturnToAPitchAnotherVoiceHoldsRefused = true,  // [CORPUS]
        // ── Ruling C193 (2026-12-20), his finding in one piece: "tone cluster: G, A, B, C. That
        // cannot be right." Four pitches that lie step by step, each a second from the next, sound
        // together at a crotchet 21 times in Palestrina's 499 four-voice movements; two voices
        // strike there every time, and at 14 of the 21 the two come the same way and leave the same
        // way. Yes: such a place stands only in that form. Consumer:
        // JointVoiceSearchEngine.CloseClusters.cs. A note a plan or the user fixed is not judged.
        bool FourPitchesStepByStepNotStruckInParallelRefused = true,  // [CORPUS]
        // ── Ruling C196 (2026-12-21), his finding in pieces with a given melody: "a number of these
        // pieces have parallel triads, several in close proximity." A complete root-position triad
        // followed a crotchet later by another, every sounding pitch one step away in one direction
        // as heard (two voices exchange pitches, so no pair makes parallel fifths): per 1,000 bars
        // Palestrina 4.0, the program 8.4, pieces on a given melody 21.1. Yes: refused where four
        // voices sound at both chords, and where fewer sound and another such move arrived within the
        // two bars before. Consumer: JointVoiceSearchEngine.TriadsByStep.cs. A note a plan or the
        // user fixed is not judged.
        bool RootPositionTriadsByStepAsHeardRefused = true,  // [CORPUS]
        // ── Ruling C197 (2026-12-21), his finding in one piece: an E minor triad, a D minor seventh
        // chord on beat 4, the E minor triad again, every one of the four voices moving at once.
        // "Never heard that in Palestrina." With four voices sounding, every voice moves to a new
        // pitch at once on beat 2 or 4 at 17 places in his 49,599 bars (0.34 per 1,000; the program
        // 4.4, pieces on a given melody 32.9). Yes: refused where four or more voices sound.
        // Consumer: JointVoiceSearchEngine.MovingAtOnce.cs. A note a plan or the user fixed is not judged.
        bool EveryVoiceMovingAtOnceOnBeatTwoOrFourRefused = true,  // [CORPUS]
        // ── Ruling C193 first amendment (2026-12-22), his order to look into one place: the note
        // names C, D, E, F together (C5, a held E4, F4, D4), three voices striking, the C in
        // another octave so that the rule on four pitches saw nothing. Four note names step by
        // step, three of the pitches next to each other and the fourth in another octave, stand at
        // 84 crotchets of his 49,599 bars (1.69 per 1,000; pieces on a given melody 5.26); exactly
        // two voices strike at 81 of them, three at 2. Yes: at such a place no more than two
        // voices strike. Consumer: JointVoiceSearchEngine.CloseClusters.cs. A note a plan or the
        // user fixed is not judged.
        bool FourNoteNamesStepByStepStruckByThreeVoicesRefused = true)  // [CORPUS]
    {
        /// <summary>The same style without its rules for a piece's opening (ruling C190), for a
        /// passage that follows other music.</summary>
        public SonorityProfile WithoutTheOpeningRules() => this with
        {
            OpeningChordOnItsRoot = false, OpeningConsonantMinimsForCrotchets = 0, OpeningSixthRefusedShare = 0,
            OpeningPassingDissonanceRefusedShare = 0, OpeningLowestVoiceOtherDegreePrice = 0,
        };

        /// <summary>C145: the flat form's share of the two forms' note time in his
        /// movements of the mode whose flat form stands
        /// <paramref name="flatFormAboveFinal"/> semitones above the final (8 Dorian,
        /// 3 Mixolydian, 5 Lydian, 6 Phrygian); NaN for a mode not measured, which
        /// then takes no price.</summary>
        public double TwoFormFlatShare(int flatFormAboveFinal) => flatFormAboveFinal switch
        {
            8 => TwoFormFlatShareDorian,
            3 => TwoFormFlatShareMixolydian,
            5 => TwoFormFlatShareLydian,
            6 => TwoFormFlatSharePhrygian,
            _ => double.NaN,
        };
    }
        // C113 first amendment (2026-11-05): the striker that HOLDS its note
        // through the resolution and is thereby in unison with the resolution
        // tone — the case the three above never saw (they read a striker that
        // attacks at the resolution) — is REFUSED like the attacked unison,
        // not priced. Palestrina: 1.97% of 34,238 strikers, every movement
        // (1.95% of 12,899 in four voices), half of them resolved a crotchet
        // after the strike, a form the engine's suspension shapes do not
        // write; ours unrefused 7.6% (19 of 249 over 40 four-voice pieces,
        // seed 5433's bar 51 the found case: the Alto struck D a second below
        // the Tenor's held E and held it while the E resolved onto it). A
        // price was measured first and stalled — 100/300/1000 gave
        // 5.4/4.8/4.0%, the remaining cases having no other candidate — so
        // only the refusal, which backtracks, reaches the corpus's order
        // (0 of 255, solves 34 against 33). GeneratedConsonantFourthProbe
        // counts it ("holding through, in unison with the resolution tone").

    /// <summary>Texture-machine numbers a style owns — the numeric
    /// requirements spec of the texture planner (ISS-132(b)).</summary>
    // Ruling C156 second amendment (2026-11-25): refitted from the old 37-movement sample
    // (0.256, 0.50, 11, 0.729, 0.73, 24) to the 1,319-movement corpus, in original note
    // values (PALESTRINA_CORPUS_HEURISTICS.md §7-§8; TextureAndTriadMeasureProbe gives them
    // back). A block is a run of complete triads of at least a BREVE.
    public sealed record TextureProfile(
        double StrictBlockTimeShare = 0.255,    // [CORPUS] chordal blocks of at least a breve; no consumer yet
        double TolerantBlockTimeShare = 0.466,  // [CORPUS] interruptions of up to a crotchet bridged; no consumer yet
        double BlockMedianQuarters = 11,        // [CORPUS] crotchets; about 7 strict blocks per movement, median 3 chord changes; no consumer yet
        double FullEnsembleTimeShare = 0.808,   // [CORPUS] §8.3, a voice active if it sounds within one bar either side (moment by moment, all four voices of his four-voice movements sound 49% of the time); consumer (C202): SeamPlanner, which plans a resting voice at the remaining share of the joins, under the technique Rhythm figures
        double SubsetRotationShare = 0.838,     // [CORPUS] consecutive reduced sections use different subsets; consumer (C202): SeamPlanner, the share of the planned rests that go to another voice than the one before
        double OpeningFirstTriadQuarters = 16,  // [CORPUS] crotchets, median; 72.9% of movements open on one pitch class; no consumer yet
        // ── Ruling C156 fourth amendment (2026-11-25): CHORDAL BLOCKS, AN EXPERIMENT ON
        // A SWITCH (his "this is a playground ... put it on a switch. So build the
        // blocks, and we'll work with them"). With the switch on, the block planner
        // (Texture\ChordalBlockPlanning.cs) draws blocks to StrictBlockTimeShare of
        // the piece at lengths around BlockMedianQuarters (both read from then on),
        // every voice sings one rhythm inside a block, and a tone that keeps a block's
        // sonority from being a complete major or minor triad pays BlockTriadPrice in
        // the candidate ranking. Off = no block is drawn; every piece composes as before.
        bool ChordalBlocksPlanned = false,      // the switch; consumer: ChordalBlockPlanner (through MultiVoiceComposer)
        double BlockTriadPrice = 300,           // [DESIGNER] on the scale of the unison price (300); consumer: the candidate ranking (JointVoiceSearchEngine)
        double BlockTwoMinimShare = 0.4,        // [DESIGNER-FROM-CORPUS] a chord every 2.86 crotchets inside his blocks; consumer: ChordalBlockPlanner
        // ── Ruling C169 (2026-12-04), AN EXPERIMENT ON A SWITCH (his "build it on a
        // switch"). Read only while ChordalBlocksPlanned is on and a given melody SOUNDS
        // (a melody standing in a span of a score, the notes on the span's other staves,
        // a chant sounding under By length pitch together). On: a given note of the plan
        // is open to a block only where every sounding given note struck inside it is
        // struck at its start or at its middle, and the block's voices take that rhythm
        // there (one note, or two halves), so the melody declaims WITH the voices; the
        // sounding given voices count among the block's voices when a triad is judged
        // complete. Off = the blocks are placed by the room the other plans leave, the
        // sounding melody not read; every piece composes as before.
        bool ChordalBlocksPlacedByTheSoundingMelody = false, // the switch; consumer: ChordalBlockPlanner and JointVoiceSearchEngine (through MultiVoiceComposer)
        // ── 2026-11-28, AN EXPERIMENT ON A SWITCH (his "try them at random points and
        // retract them if they did not work, without significant computational expense").
        // On: against a chant note shorter than a minim a written voice may HOLD the note
        // it sounds there instead of striking a new one, where that note was struck on the
        // bar's start or middle. The search tries the hold in its random order beside the
        // single note, as often as Palestrina's notes struck at that place last longer
        // (BarRhythmCensusProbe), and gives it up at once where the held note does not fit
        // a chant note struck under it (consonant, or the chant passing or turning by step
        // on a weak crotchet) or the other voices. Off = never offered; every piece
        // composes as before.
        bool WrittenVoicesHoldThroughChantNotes = false, // the switch; consumer: JointVoiceSearchEngine (through MultiVoiceComposer)
        // ── Ruling C159 (2026-11-29), AN EXPERIMENT ON A SWITCH (his "all the voices move
        // whenever the chant moves ... that's the problem that must be corrected"). On:
        // under the writing technique Note by note, for an agent whose Soggetto source is
        // Cantus firmus, the melody SOUNDS in its own rhythm (as the technique reads it) in
        // the place of the voice the technique writes in the chant's register, heard and
        // judged by every written voice; the written voices keep the bar's clock, so they
        // no longer strike with every chant note. Off = the melody is not heard under Note
        // by note, as C154 built it; every piece composes as before.
        bool ChantSoundsUnderNoteByNote = false, // the switch; consumer: ByLengthPitchTogetherWriting and MultiVoiceComposer
        // ── Ruling C160 (2026-11-30), AN EXPERIMENT ON A SWITCH (his "A good soprano line is
        // paramount ... we should try beginning with the two outer voices found together",
        // then "yes, build it on its own switch and measure"). On: under the writing
        // technique Note by note the two outer voices are written together from the first
        // attempt, the upper voice choosing first where both are due; and before a phase of
        // one or two voices is written, one exhaustive pass makes a table of completable
        // notes for it (CompletableNoteTable), from which a voice is offered only the notes
        // that leave the fewest crotchets where a voice could have no note. Off = the top
        // voice whole, then the bottom voice whole, no table; every piece composes as before.
        bool OuterVoicesFoundTogetherUnderNoteByNote = false, // the switch; consumer: JointVoiceSearchEngine (through MultiVoiceComposer)
        // ── Ruling C164 (2026-12-01), AN EXPERIMENT ON A SWITCH (his "We need to be able to
        // lengthen the notes in the generated lines to accomplish the same ends as long notes
        // in the Cantus", and "1, the voices the agent itself writes"). A whole number, 1 as
        // shipped. Acts where the melody sounds under Note by note ("Chant sounds under note
        // by note" on). At 2 or more the melody keeps its own note lengths and every note the
        // agent writes is that many times as long as the technique's own lengths (at 2 its
        // shortest note is a minim, at 4 a semibreve), and the written voices' bar is that
        // many semibreves: the counterpoint is the technique's own, in augmentation against
        // the melody. 1 = the written voices' lengths as the technique has them; every piece
        // composes as before.
        int WrittenVoicesLengthenedByUnderNoteByNote = 1, // the amount; consumer: ByLengthPitchTogetherWriting and CounterpointAgentDeployment
        // Ruling C202 (2026-12-24): how far a voice's planned rest at a join between phrases
        // runs into the next phrase, in notes of the plan's line, under the technique Rhythm figures (By
        // length pitch together has its own, SeamRestExtensionGivenNotes). [DESIGNER] within
        // the measured band: reduced sections have a median of 12 crotchets, 3 semibreves.
        int RestIntoTheNextPhraseGivenNotes = 3);  // consumer: SeamPlanner

    /// <summary>Imitation-structure mixes a style owns. Draws are per event
    /// from the seed tree.</summary>
    public sealed record ImitationProfile(
        // Corpus §9: 59% of phrase entries participate in a point of
        // imitation — the "Palestrina alternation dial" the plan-settings
        // comment anticipates (today EveryPhrase = true).
        double ImitativeEntryShare = 0.59,  // [CORPUS] no consumer yet
        // Corpus §9: the head's rhythm is preserved between paired entries
        // 67.3% of the time. No consumer yet.
        double RhythmPreservationShare = 0.673, // [CORPUS] no consumer yet
        // Corpus §9: 24/37 movements open with a point of imitation. No
        // consumer yet (form-level).
        double OpensImitativelyShare = 0.65,   // [CORPUS] no consumer yet
        // Ruling C201 (2026-12-23): the share of the four-voice pieces that open in two
        // pairs: a duo of the upper voices to a cadence, taken up whole by the lower voices
        // an octave lower while the upper ones go on. Lassus: 18 of 34 four-voice Offertories,
        // 27 or 28 of 71 works counted by Pfisterer. 0 = never. Under the technique By length
        // pitch together, only for a piece composed from its own plan, not over a span of a
        // score. Consumer: MultiVoiceComposer (PairedOpening).
        double PairedOpeningShare = 0.0)
    {
        // ── Ruling C202 (2026-12-24): the figures the imitation planner composes from ──
        // They stood typed into ImitationPlanning.cs, while this profile held shares of the
        // old 37-movement sample (entry lags 133/110/91/107/82/78; octave 0.404, fourth
        // 0.245, fifth 0.213) that nothing read. Those are gone; these are the counts in use,
        // whole numbers, of which only the proportions matter. Consumer: ImitationPlanner
        // (and FormPlanner, where it draws the points itself).

        /// <summary>How far after the entry before it a voice enters: a weight for each
        /// distance of 1 to 6 semibreves. [CORPUS] 26,497 imitative entries over 7,330 points
        /// (median 3).</summary>
        public IReadOnlyList<int> EntryLagWeights { get; init; } = PalestrinasEntryLags;

        /// <summary>The interval at which the soggetto is answered: a unison or an octave, a
        /// fourth, a fifth. [CORPUS] the same entries: 37.3%, 24.7%, 23.7%; the other
        /// intervals (14.3%) are not built.</summary>
        public int EntryOctaveWeight { get; init; } = 373;
        public int EntryFourthWeight { get; init; } = 247;
        public int EntryFifthWeight { get; init; } = 237;

        /// <summary>The rhythm of a soggetto's first four notes, where its first voice enters with
        /// the bar; where <see cref="HeadRhythmWeightsFromBarMiddle"/> is all 0, wherever it enters.</summary>
        public SoggettoHeadRhythmWeights HeadRhythmWeights { get; init; } = PalestrinasHeadRhythms;

        /// <summary>The same where the first voice enters at the middle of a bar. All 0 = the
        /// rhythms of <see cref="HeadRhythmWeights"/> are used there too, and no note of a soggetto
        /// is held over a bar line; otherwise each place has the rhythms of its own, and a note is
        /// held over wherever the rhythm has it (Palestrina: one of the first four notes is, in 35
        /// of 100 phrases in imitation). Read where <see cref="PointEntersAtBarMiddleShare"/> is
        /// above 0. Consumer: ImitationPlanner.</summary>
        public SoggettoHeadRhythmWeights HeadRhythmWeightsFromBarMiddle { get; init; } = PalestrinasHeadRhythmsFromBarMiddle;

        /// <summary>How many voices state the soggetto in one point, by the number of voices of
        /// the piece: the first weight for two voices, the next for three, and so on; the last
        /// is for every voice. [CORPUS] points where at least two voices state the soggetto,
        /// voices counted as parts (rulings C108, C109). Four voices, 2,666 points: two state
        /// it at 47.5%, three at 25.2%, all four at 27.3%. A point the detector splits, or an
        /// entry whose head it misses, counts short. FITTED for four voices (ruling C203, first
        /// amendment): the search gives up about a fifth of the statements planned, so more voices are
        /// planned than are to be heard; with 0, 500, 1500 two state the soggetto in 44% of the
        /// points of the finished pieces, three in 33%, all four in 23%. The other numbers of
        /// voices hold his counts.</summary>
        public WeightsByVoices VoicesStatingWeights { get; init; } = PalestrinasVoicesStating;

        /// <summary>How long a voice rests before it enters with the soggetto, by the number of
        /// voices of the piece: a weight for each rest of 1 to 24 minims (the last: 24 or
        /// more). [CORPUS] the rests before his imitative entries that do not open the movement,
        /// rounded up to whole minims (rulings C107, C109): three voices 912 rests, four 8,605
        /// (a minim or less 40%), five 6,953, six 4,500. No movement of his has two voices; a
        /// piece of two voices reads the weights for three.</summary>
        public WeightsByVoices RestBeforeEntryWeights { get; init; } = PalestrinasRestsBeforeEntries;

        // Ruling C203 built the values below for Lassus; its first amendment (the same evening)
        // gives them Palestrina's figures, [CORPUS] counted in the same 1,319 movements, 26,494
        // imitative entries in 7,330 points, by the same rules.

        /// <summary>Ruling C203 (2026-12-24): the voices generated before a voice that is to state the
        /// soggetto keep clear of its notes: no second, seventh, tritone or fourth against any of
        /// them while it sounds, but for a crotchet that passes by step inside the soggetto's
        /// note and a note held over the bar line, which the pair rules judge as a suspension;
        /// no fifths or octaves in parallel with its steps. The planner judges every note
        /// of a statement against the other statements in the same way, and carries the soggetto
        /// to another pitch on a scale with one form of a note the mode has in two. False: such
        /// notes are only made less likely against most of its notes. Consumers:
        /// JointVoiceSearchEngine and ImitationPlanner.</summary>
        public bool SoggettoNotesKeptClear { get; init; } = true;

        /// <summary>Ruling C203 first amendment (2026-12-25, his "it's extremely important that we
        /// match Palestrina's rate of phrases that open with imitations"): a statement of the
        /// soggetto that clashes with the voices generated before it, or that the search has tried in
        /// vain, begins on another note, at another of the style's answering intervals; it is
        /// given up only where none serves. False: it is given up where it cannot stand as
        /// planned. Read where no given melody sounds. Consumers: ImitationPlanner and
        /// JointVoiceSearchEngine.</summary>
        public bool StatementsMovedToAnotherPitch { get; init; } = true;

        /// <summary>Ruling C204 nineteenth amendment (2026-12-29): the share of the statements that may
        /// begin at another interval than a fourth, a fifth or an octave from the statement before; the
        /// others wait for one of those three as long as there is hope of it. Until then 0.15 for every
        /// style, near Palestrina's 14.3 in 100. Read where <see cref="StatementsMovedToAnotherPitch"/>
        /// is true. Consumer: JointVoiceSearchEngine.</summary>
        public double StatementsAtOtherIntervalsShare { get; init; } = 0.15;

        /// <summary>Ruling C203: a voice that enters late in a section states its soggetto on
        /// through the section's cadence and into the next; the cadence is made by the
        /// others. False: a statement must end before the cadence, and where it has no room
        /// the voice enters without the soggetto. Under the technique By length pitch
        /// together. Consumer: MultiVoiceComposer and ImitationPlanner.</summary>
        public bool StatementsRunPastTheCadence { get; init; } = true;

        /// <summary>Ruling C203: the soggetto's rhythm and the distance between the entries are
        /// drawn among those that leave room for a second statement before the section's
        /// cadence, where there are any. Consumer: ImitationPlanner.</summary>
        public bool RoomForASecondStatement { get; init; } = true;

        /// <summary>Ruling C203: the share of the sections that take no soggetto of their own:
        /// their voices state the soggetto of the section before. 0 = every section its own.
        /// Palestrina's points have 3.6 entries, and a section with its own soggetto has room for
        /// about two: 0.4, fitted. Consumer: ImitationPlanner.</summary>
        public double SoggettoCarriedOnShare { get; init; } = 0.4;

        /// <summary>Ruling C203: the share of the points of imitation inside a piece whose
        /// voices enter at the middle of a bar, each after a rest, the soggetto's first note a
        /// minim. 0 = an entry begins with its bar, but for the voice that enters over the
        /// cadence before. Palestrina: 73.2% of the 14,314 phrases of his four-voice movements
        /// begin there. Consumer: ImitationPlanner.</summary>
        public double PointEntersAtBarMiddleShare { get; init; } = 0.75;

        /// <summary>Ruling C203 first amendment: the share of the statements that have a rest before
        /// them wherever there is room for one, reaching back into the section before, and so begin
        /// a phrase. 0 = the voice that enters first in a point mostly sings straight on into its
        /// statement, and the others rest no longer than their delay. Read where the plan's line
        /// is not sung. Consumer: ImitationPlanner.</summary>
        public double StatementsAfterARestShare { get; init; } = 1;

        /// <summary>Ruling C203 second amendment (2027-01-01): the share of the sections after the
        /// piece's first that are a point of imitation; in the others the voices rest and enter
        /// where a point would have them, each with notes of its own, and no soggetto is stated.
        /// 1 = every section that has room for a point is one (Palestrina, Gesualdo). Lassus has
        /// fewer points than the program plans: 3.0 in 100 measures of his sacred four-voice pieces
        /// and 4.3 in his Masses, against 5.4 where every section is one and the statements are
        /// moved. Read where no given melody sounds. Consumer: ImitationPlanner.</summary>
        public double SectionsWithAPointShare { get; init; } = 1;

        /// <summary>Ruling C203 second amendment (2027-01-01): where the search has tried a place a
        /// few times and a voice has nothing planned there, that voice rests until its next
        /// statement, as Palestrina's voices do. False: it rests so only when the place has been
        /// tried as often as would have a statement given up; the other ways past the place come
        /// first. With true Lassus's pieces had all four voices sounding 67% of the time, with
        /// false 71%; his four-voice pieces 76%. (Never resting gave 71% too, but a piece whose
        /// ranges are narrow then lost every statement.) Read where
        /// <see cref="StatementsMovedToAnotherPitch"/> is true. Consumer: JointVoiceSearchEngine.</summary>
        public bool StuckVoiceRestsEarly { get; init; } = true;

        /// <summary>Ruling C203: weights of the distances of half a semibreve, of one and a half
        /// and so on to five and a half, beside <see cref="EntryLagWeights"/> (the whole ones);
        /// all 0 = entries stand whole semibreves apart. Read where
        /// <see cref="PointEntersAtBarMiddleShare"/> is above 0. Consumer:
        /// SoggettoImitationDesign.</summary>
        public IReadOnlyList<int> EntryHalfLagWeights { get; init; } = PalestrinasEntryHalfLags;

        /// <summary>Ruling C204 nineteenth amendment (2026-12-29): the distance of each answer is
        /// drawn for itself from the weights of the distances; where the answer cannot stand there,
        /// at another drawn from those left. False: the distance is drawn once with the soggetto, and
        /// an answer that cannot stand at it is tried up to a semibreve before it and two after it.
        /// Read where <see cref="PointEntersAtBarMiddleShare"/> is above 0. Consumer: ImitationPlanner.</summary>
        public bool EntryDistanceDrawnForEachAnswer { get; init; }

        /// <summary>Ruling C204 nineteenth amendment (2026-12-29): with how many designs (a rhythm, a
        /// distance, an interval, and the voice that begins) a point's soggetto is tried until as many
        /// voices can state it as the point is to have; where none serves, the one with the most. 1: only
        /// the design drawn first, and the point has the voices that can answer in it. Read where
        /// <see cref="PointEntersAtBarMiddleShare"/> is above 0. Consumer: ImitationPlanner.</summary>
        public int SoggettoDesignsTried { get; init; } = 1;

        /// <summary>Ruling C203: the weight of an answer at any other interval than the unison
        /// or octave, the fourth and the fifth (a second, a third, a sixth, a seventh), beside
        /// the three weights above (Palestrina 14.3% of his entries); 0 = none is planned. Read
        /// where <see cref="PointEntersAtBarMiddleShare"/> is above 0. Consumer: ImitationPlanner.</summary>
        public int EntryOtherIntervalWeight { get; init; } = 143;

        /// <summary>Ruling C203: the share of the answers whose first note alone is made longer
        /// or shorter than the soggetto's (Palestrina: 3,121 of 19,164 answers). 0 = every answer
        /// in the soggetto's rhythm. Read where <see cref="PointEntersAtBarMiddleShare"/> is
        /// above 0. Consumer: ImitationPlanner.</summary>
        public double AnswerFirstNoteChangedShare { get; init; } = 0.16;

        // Ruling C204 thirty-first amendment (2027-01-01): how many voices begin a piece. All 0 = it opens
        // as its first point of imitation is planned. Under the technique By length pitch together, for a
        // whole piece composed from its own plan. Consumer: PieceOpening (through MultiVoiceComposer).

        /// <summary>The share of the pieces one voice begins alone; the others are silent until they
        /// come in, at distances drawn from <see cref="OpeningDistances"/>.</summary>
        public double OneVoiceBeginsThePieceShare { get; init; }

        /// <summary>The share of the pieces two voices begin together.</summary>
        public double TwoVoicesBeginThePieceShare { get; init; }

        /// <summary>The share of the pieces three voices begin together.</summary>
        public double ThreeVoicesBeginThePieceShare { get; init; }

        /// <summary>The share of the pieces every voice begins at once; their first section has no point
        /// of imitation.</summary>
        public double AllVoicesBeginThePieceShare { get; init; }

        /// <summary>How long after the voice before it each voice comes in that does not begin the piece,
        /// in steps of two crotchets as the piece sounds. Where every weight is 0: two crotchets.</summary>
        public OpeningDistanceWeights OpeningDistances { get; init; } = NoOpeningDistances;

        /// <summary>Which voice begins alone: the one drawn states the first soggetto, where it can; where it
        /// cannot, another does. The inner voices share their weight. Where all three are 0: the voice the
        /// planner of the points finds first.</summary>
        public VoicePlaceWeights VoiceThatBeginsAloneWeights { get; init; } = new(0, 0, 0);

        /// <summary>C204 thirty-second amendment: the degree of the mode each voice's first note stands on, in
        /// a piece whose opening is drawn by the shares above. All 0 = no degree is sought.</summary>
        public FirstNoteWeights VoicesFirstNoteWeights { get; init; } = NoFirstNoteWeights;

        private static readonly FirstNoteWeights NoFirstNoteWeights = new(new int[7], new int[7], new int[7], new int[7]);
        private static readonly OpeningDistanceWeights NoOpeningDistances = new(new int[13], new int[13], new int[13], new int[13]);
        private static readonly int[] PalestrinasEntryLags = { 2826, 2330, 2195, 2053, 1301, 1256 };
        private static readonly int[] PalestrinasEntryHalfLags = { 492, 675, 610, 607, 523, 375 };
        private static readonly SoggettoHeadRhythmWeights PalestrinasHeadRhythms = new();
        private static readonly SoggettoHeadRhythmWeights PalestrinasHeadRhythmsFromBarMiddle = new(
            SemibreveThreeMinims: 1054, FourMinims: 975, SemibreveTwoMinimsSemibreve: 145, TwoSemibrevesTwoMinims: 37,
            FourSemibreves: 8, TwoMinimsSemibreveMinim: 161, ThreeSemibrevesMinim: 12, TwoMinimsTwoSemibreves: 14,
            DottedMinimCrotchetTwoMinims: 234, DottedMinimThreeCrotchets: 108, MinimDottedMinimCrotchetMinim: 362,
            ThreeMinimsSemibreve: 690, MinimSemibreveTwoMinims: 215, MinimTwoCrotchetsMinim: 2, TwoMinimsTwoCrotchets: 60,
            ThreeMinimsDottedMinim: 604, SemibreveMinimSemibreveMinim: 207, SemibreveTwoMinimsDottedMinim: 87,
            SemibreveMinimDottedMinimCrotchet: 188, SemibreveMinimTwoSemibreves: 195, DottedSemibreveThreeMinims: 0);
        private static readonly WeightsByVoices PalestrinasVoicesStating = new(
            ThreeVoices: new[] { 94, 188 },
            FourVoices: new[] { 0, 500, 1500 },   // counted: 1267, 671, 728
            FiveVoices: new[] { 1037, 530, 373, 345 },
            SixVoices: new[] { 754, 289, 156, 127, 103 });
        private static readonly WeightsByVoices PalestrinasRestsBeforeEntries = new(
            ThreeVoices: new[] { 522, 85, 103, 38, 68, 22, 37, 6, 11, 9, 2, 3, 5, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
            FourVoices: new[] { 3403, 621, 1074, 385, 865, 264, 571, 211, 361, 140, 223, 93, 132, 51, 72, 30, 26, 15, 11, 14, 7, 8, 6, 22 },
            FiveVoices: new[] { 2194, 490, 771, 329, 625, 299, 523, 280, 404, 166, 252, 130, 158, 59, 80, 32, 42, 29, 10, 17, 6, 11, 5, 41 },
            SixVoices: new[] { 1382, 283, 433, 157, 358, 141, 355, 125, 268, 102, 208, 98, 192, 64, 129, 38, 51, 23, 21, 12, 6, 8, 13, 33 });
    }

    /// <summary>Ruling C202: weights that differ with the number of voices of the piece. A
    /// piece of two voices reads those for three, a piece of more than six those for six.</summary>
    public sealed record WeightsByVoices(
        IReadOnlyList<int> ThreeVoices, IReadOnlyList<int> FourVoices,
        IReadOnlyList<int> FiveVoices, IReadOnlyList<int> SixVoices)
    {
        /// <summary>The weights for a piece of that many voices; a weight below 0 counts as 0.</summary>
        public int[] For(int voiceCount) =>
            (voiceCount <= 3 ? ThreeVoices : voiceCount == 4 ? FourVoices : voiceCount == 5 ? FiveVoices : SixVoices)
            .Select(w => Math.Max(0, w)).ToArray();

        /// <summary>The same weights in lists of their own.</summary>
        public WeightsByVoices Copy() =>
            new(ThreeVoices.ToArray(), FourVoices.ToArray(), FiveVoices.ToArray(), SixVoices.ToArray());
    }

    /// <summary>Ruling C204 thirty-first amendment: how long after the voice before it a voice comes in that
    /// does not begin the piece: the second voice, the third and each later one; and the first to come in
    /// where two or three voices begin together. The first weight is for no time at all (together with the
    /// voice before it), then two crotchets, and so on to twenty-four or more.</summary>
    public sealed record OpeningDistanceWeights(IReadOnlyList<int> SecondVoice, IReadOnlyList<int> ThirdVoice, IReadOnlyList<int> LaterVoices,
        IReadOnlyList<int> AfterSeveralTogether)
    {
        /// <summary>The same weights in lists of their own.</summary>
        public OpeningDistanceWeights Copy() => new(SecondVoice.ToArray(), ThirdVoice.ToArray(), LaterVoices.ToArray(), AfterSeveralTogether.ToArray());
    }

    /// <summary>Ruling C204 thirty-second amendment: on which degree of the mode a voice's first note stands:
    /// seven weights each, from the final to the seventh above it.</summary>
    public sealed record FirstNoteWeights(IReadOnlyList<int> HighestVoice, IReadOnlyList<int> InnerVoice,
        IReadOnlyList<int> LowestVoiceBeginningThePiece, IReadOnlyList<int> LowestVoiceComingInLater)
    {
        /// <summary>The same weights in lists of their own.</summary>
        public FirstNoteWeights Copy() => new(HighestVoice.ToArray(), InnerVoice.ToArray(), LowestVoiceBeginningThePiece.ToArray(), LowestVoiceComingInLater.ToArray());
    }

    /// <summary>Ruling C204 thirty-first amendment: which voice begins a piece alone. The inner voices
    /// share their weight.</summary>
    public sealed record VoicePlaceWeights(int HighestVoice, int InnerVoice, int LowestVoice);

    /// <summary>Ruling C202: the rhythms a soggetto's first four notes may have, each with its
    /// weight. [CORPUS] The 9,998 phrases of his 497 four-voice movements that are in imitation (a
    /// phrase of five notes or more, its first four intervals those of another voice's phrase begun
    /// at most eight breves before), counted 2026-12-25 by the place of their first note in the
    /// bar: the shipped weights are those of the phrases that begin with the bar
    /// (<see cref="ImitationProfile.HeadRhythmWeightsFromBarMiddle"/> holds the others). The
    /// twenty-one rhythms are 70% of them; the others are not built.</summary>
    public sealed record SoggettoHeadRhythmWeights(
        int SemibreveThreeMinims = 302,
        int FourMinims = 16,
        int SemibreveTwoMinimsSemibreve = 276,
        int TwoSemibrevesTwoMinims = 176,
        int FourSemibreves = 187,
        int TwoMinimsSemibreveMinim = 2,
        int ThreeSemibrevesMinim = 88,
        int TwoMinimsTwoSemibreves = 1,
        // Ruling C203: the rhythms with a dotted minim or crotchets.
        int DottedMinimCrotchetTwoMinims = 76,
        int DottedMinimThreeCrotchets = 13,
        int MinimDottedMinimCrotchetMinim = 11,
        int ThreeMinimsSemibreve = 40,
        int MinimSemibreveTwoMinims = 1,
        int MinimTwoCrotchetsMinim = 0,
        int TwoMinimsTwoCrotchets = 0,
        // Ruling C205: the commonest of the others; the note after a last dotted minim is a crotchet.
        int ThreeMinimsDottedMinim = 43,
        int SemibreveMinimSemibreveMinim = 85,
        int SemibreveTwoMinimsDottedMinim = 152,
        int SemibreveMinimDottedMinimCrotchet = 23,
        int SemibreveMinimTwoSemibreves = 2,
        int DottedSemibreveThreeMinims = 184)
    {
        /// <summary>Every rhythm with the weight 0.</summary>
        public static SoggettoHeadRhythmWeights None { get; } = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }

    /// <summary>Ruling C202 (2026-12-24): how a piece composed from its own plan is laid out
    /// under the technique Rhythm figures: the lengths of its points of imitation, how one runs
    /// into the next, when an earlier soggetto comes back, and the runs handed from voice to
    /// voice that are drawn onto the plan. The figures stood typed into FormPlanner.cs. (By
    /// length pitch together cuts its sections from the melody: SectionLengthAimedAtMeasures
    /// and the two values beside it.) Consumer: FormPlanner.</summary>
    public sealed record FormProfile(
        // Ruling C72: the share of the joins between points at which the next point's first
        // entry sounds against the closing semibreve. [CORPUS] §13.6: an entry sounds within
        // one breve of the cadence 72.0% of the time.
        double ElisionRate = 0.72,
        // [DESIGNER] A soggetto that comes back is one of this many most recent ones: the
        // census showed the end's returns echoing nearby material, the opening's soggetto
        // coming back in 1 movement of 37.
        int RepeatRecentWindow = 2,
        // Ruling C89: runs handed from voice to voice, in 100 semibreves of music
        // (CHAIN_LENGTHS.md §1). 0 = none planned.
        double HandedChainsPer100Semibreves = 2.02,   // [CORPUS]
        // C89: the first and the last point carry fewer runs (RUN_CONTEXT.md §3: 0.81 of the
        // expected share in a movement's first tenth, 0.77 in its last).
        double FirstPointRunRateScale = 0.81,         // [CORPUS]
        double LastPointRunRateScale = 0.77)          // [CORPUS]
    {
        /// <summary>The length of a point, in semibreves, each length with its weight.
        /// [CORPUS] Ruling C112: the distances between his structural cadences in the four-part
        /// movements, 3,024 distances: one row a semibreve to 30, then three at the mean
        /// lengths of the longer ones; 10th percentile 3, median 7, 90th 19.</summary>
        public IReadOnlyList<(int Semibreves, int Weight)> PointLengthWeights { get; init; } = PalestrinasPointLengths;

        /// <summary>The share of the points that take up a soggetto already heard, in the
        /// first, second and last third of the piece. [CORPUS] §9.1: 2.0%, 10.9%, 22.5%.</summary>
        public IReadOnlyList<double> RepeatRateByTercile { get; init; } = PalestrinasRepeatRates;

        /// <summary>How many voices a handed run passes through, each number with its weight.
        /// [CORPUS] CHAIN_LENGTHS.md §2.</summary>
        public IReadOnlyList<(int Segments, int Weight)> ChainSegmentWeights { get; init; } = PalestrinasChainSegments;

        private static readonly (int Semibreves, int Weight)[] PalestrinasPointLengths =
        {
            (1, 140), (2, 152), (3, 216), (4, 308), (5, 263), (6, 323), (7, 256),
            (8, 210), (9, 140), (10, 131), (11, 93), (12, 107), (13, 80), (14, 74),
            (15, 61), (16, 55), (17, 41), (18, 52), (19, 31), (20, 31), (21, 19),
            (22, 30), (23, 32), (24, 23), (25, 13), (26, 20), (27, 8), (28, 19),
            (29, 6), (30, 10), (34, 57), (47, 17), (62, 6),
        };
        private static readonly double[] PalestrinasRepeatRates = { 0.020, 0.109, 0.225 };
        private static readonly (int Segments, int Weight)[] PalestrinasChainSegments =
            { (2, 1979), (3, 319), (4, 72), (5, 29), (6, 21) };
    }

    /// <summary>Quick-motion numbers a style owns: runs of short notes — their
    /// rate, lengths, contours, arrivals, placement, voice-to-voice passing and
    /// total coverage. The C84 measurement arc (MOTET_VELOCITY.md,
    /// MASS_VELOCITY.md, PASSED_RUNS.md), wired per the C85 plan. A "short"
    /// note is at most half the walking value and a run is three or more
    /// chained short notes, per C84's stated knobs.
    ///
    /// PROVENANCE AND THE MASTER CONTROL (his ruling C85.2b, corrected by the
    /// C85 first amendment): ONE master control, named for the characteristic
    /// it controls — SMOOTHNESS, the share of runs that are entirely stepwise
    /// — movable over 0.30..1.00 and defaulting to 0.818, halfway between the
    /// two measured calibration points (0.840 and 0.796, the two columns of
    /// MASS_VELOCITY.md §4 / PASSED_RUNS.md). <see cref="AtSmoothness"/>
    /// derives a whole profile from the one knob; no public name carries a
    /// corpus label (his order). Every field remains an independently movable
    /// knob on top of that (his standing order, C84.4) via `with`.
    ///
    /// Consumers are the C85 phases: 2a = the run-aware shape chooser,
    /// 3a = pitch-side run costs (SOFT costs at these fitted weights — his
    /// C85.3b), 4a = cross-voice passing in the joint search, 5a = the
    /// coverage governor.</summary>
    public sealed record RunProfile(
        // How often quick motion begins: runs begun per 100 notes. The one
        // number the two corpora agree on to the second decimal.
        double RunsPer100Notes = 3.13,          // [CORPUS] identical at both calibrations, 3.13; consumer: Phase 2a

        // Run length in short notes: shares at 3,4,5,6,7,8,9,10-or-more.
        // The even-count preference lives here (the bendier calibration prefers 4>3, the smoother barely 3>4).
        IReadOnlyList<double>? LengthShares = null, // [CORPUS-MIDPOINT] consumer: Phase 2a (the ladder's extend/end odds)

        // Smoothness. AllStepShare is THE 30-100% KNOB of his ruling C85.2b:
        // movable over 0.30..1.00, default halfway between the fits.
        double AllStepShare = 0.818,            // [CORPUS-MIDPOINT] calibrations 0.840 / 0.796; range 0.30..1.00 (C85.2b); consumer: Phase 3a
        double OneLeapShare = 0.172,            // [CORPUS-MIDPOINT] calibrations 0.154 / 0.189; consumer: Phase 3a
        double IntraRunStepShare = 0.940,       // [CORPUS-MIDPOINT] calibrations 0.948 / 0.931; consumer: Phase 3a

        // Contour: shares of the C84 shape classes. Level runs are the
        // remainder (calibrations 0.000 / 0.009).
        double DescentShare = 0.337,            // [CORPUS-MIDPOINT] calibrations 0.362 / 0.311; consumer: Phase 3a
        double AscentShare = 0.330,             // [CORPUS-MIDPOINT] calibrations 0.351 / 0.308; consumer: Phase 3a
        double BowlShare = 0.135,               // [CORPUS-MIDPOINT] calibrations 0.112 / 0.158 (the dip-and-return grows as smoothness falls); consumer: Phase 3a
        double ArchShare = 0.112,               // [CORPUS-MIDPOINT] calibrations 0.103 / 0.121; consumer: Phase 3a
        double DoubleBendShare = 0.068,         // [CORPUS-MIDPOINT] calibrations 0.060 / 0.076; consumer: Phase 3a
        double WindingShare = 0.014,            // [CORPUS-MIDPOINT] calibrations 0.012 / 0.016; consumer: Phase 3a

        // Longest unidirectional sweep inside a run, shares at 1..8-or-more
        // notes — direction turns about every third or fourth note.
        IReadOnlyList<double>? LongestSweepShares = null, // [CORPUS-MIDPOINT] consumer: Phase 3a

        // The arrival: reached by step, discharging onto a longer tone.
        double ArrivalByStepShare = 0.944,      // [CORPUS-MIDPOINT] calibrations 0.952 / 0.935; SOFT cost (C85.3b); consumer: Phase 3a
        double ArrivalDurationRatioMedian = 3.0, // [CORPUS] identical in both fits; consumer: Phase 3a

        // Placement within the rest-bounded segment: runs belong to openings
        // and middles and drain away before the close. SOFT cost (C85.3b).
        double OpeningThirdShare = 0.428,       // [CORPUS-MIDPOINT] calibrations 0.411 / 0.444; consumer: Phase 2a
        double MiddleThirdShare = 0.426,        // [CORPUS-MIDPOINT] calibrations 0.442 / 0.409; consumer: Phase 2a
        double ClosingThirdShare = 0.148,       // [CORPUS-MIDPOINT] calibrations 0.147 / 0.148; consumer: Phase 2a

        // The bottom voice runs less: its run rate over the mean of the other
        // registers' rates (calibrations 3.7 vs 4.75 per 100sb; 5.4 vs 7.65).
        double BottomVoiceRunRateScale = 0.74,  // [CORPUS-MIDPOINT] calibrations 0.78 / 0.71; consumer: Phase 2a

        // Passing (C84.2/C84.3: run-to-run only, his two tranches). The seam
        // carries momentum, not the line — SeamWithinStepShare is a FINDING
        // kept as data; Phase 4a imposes no pitch coupling at the seam.
        double PassedRunShare = 0.137,          // [CORPUS-MIDPOINT] calibrations 0.135 / 0.138; Phase 4a's verification target — Phase 6a measures the engine's passed share against it to tune HandoffInitiationScale
        double SeamlessSeamShare = 0.370,       // [CORPUS-MIDPOINT] calibrations 0.341 / 0.398; consumer: Phase 4a
        double OneSlotDelayShare = 0.676,       // [CORPUS-MIDPOINT] of delayed seams, gap = one short-note slot; calibrations 0.702 / 0.649; consumer: Phase 4a
        double TwoSlotDelayShare = 0.283,       // [CORPUS-MIDPOINT] of delayed seams, gap = two slots; calibrations 0.280 / 0.285; consumer: Phase 4a
        double SeamWithinStepShare = 0.149,     // [CORPUS-MIDPOINT] calibrations 0.138 / 0.159; no consumer (the momentum finding, kept measurable)

        // The Phase 4a translation of a handoff opportunity into initiation
        // odds: at a figure decision whose given note starts within two
        // short-note slots of ANOTHER voice's decided run end, the chooser
        // scales quick initiation up. This value is the multiplier at the
        // most-favored gap class; the other classes scale in proportion to
        // their fitted share of seams (SeamlessSeamShare split against
        // OneSlotDelayShare / TwoSlotDelayShare). The mix is corpus-fitted;
        // this peak is the hand-set translation, 1 = the bias off. Tuned
        // against PassedRunShare when the Phase 6a battery measures output.
        double HandoffInitiationScale = 4.0,    // [DESIGNER] consumer: Phase 4a

        // Ruling C89: the realization strength of a PLANNED run-chain intent
        // — the multiplier on quick initiation at a given note the plan's
        // chain names (times the intent's own per-retry scale). Stronger
        // than the handoff tendency by design: a planned chain should
        // nearly always realize, while staying SOFT — the search can still
        // refuse it on pitch grounds, and D285 then negotiates the failure.
        // 1 = intents inert.
        double IntentInitiationScale = 12.0,    // [DESIGNER] consumer: C89 run planner

        // The ladder's continue-odds once a run outgrows the length table
        // (10 or more short notes) — the table cannot say, so this is a
        // stated design value, not a measurement.
        double ContinuationBeyondTableShare = 0.25, // [DESIGNER] consumer: Phase 2a

        // The share of intra-run intervals that CHANGE DIRECTION, derived
        // from the measured shape mix and mean lengths (turns per run ÷
        // intervals per run: 0.37/3.16 and 0.48/3.29 at the calibrations) —
        // roughly one turn every third or fourth note, the sweep table's
        // regularity restated per interval.
        double TurnPerIntervalShare = 0.132,    // [CORPUS-DERIVED] calibrations 0.118 / 0.146; consumer: Phase 3a

        // The translation of a fitted share into an engine cost: each run
        // discipline charges ln(p/(1-p)) x this scale, putting the charges
        // in the same 0.2-0.5 band the house leap costs occupy (steps 94% ->
        // 0.41 at 0.15). The share is corpus-fitted; the scale is the
        // hand-set translation.
        double DisciplineCostScale = 0.15,      // [DESIGNER] consumer: Phase 3a; measured 2026-09-04: 0.15 and 0.08 give IDENTICAL seed-2002 outcomes (the hard 1+2 configs re-tip at both), so the fitted band stands

        // Coverage: the union of run spans over the movement's span, mean
        // across works (per-work spread p10 ~0.06, p90 ~0.28).
        double WorkCoverageShare = 0.163)       // [CORPUS-MIDPOINT] calibrations 0.164 / 0.162; consumer: Phase 5a (soft bias, pending his 4b word)
    {
        /// <summary>The master control's range and default (C85.2b): the share
        /// of runs entirely stepwise, 0.30..1.00, default halfway between the
        /// two calibration points.</summary>
        public const double SmoothnessMin = 0.30;
        public const double SmoothnessMax = 1.00;
        public const double SmoothnessDefault = 0.818;

        // The two measured calibration points on the smoothness axis — the two
        // columns of MASS_VELOCITY.md §4 and PASSED_RUNS.md, named here for
        // the characteristic that separates them (his order: no public name
        // carries a corpus label). The SMOOTHER calibration sits at 0.840, the
        // BENDIER at 0.796.
        static readonly RunProfile SmootherCalibration = new(
            LengthShares: new[] { 0.386, 0.379, 0.069, 0.096, 0.020, 0.034, 0.005, 0.010 },
            AllStepShare: 0.840, OneLeapShare: 0.154, IntraRunStepShare: 0.948,
            DescentShare: 0.362, AscentShare: 0.351, BowlShare: 0.112, ArchShare: 0.103,
            DoubleBendShare: 0.060, WindingShare: 0.012,
            LongestSweepShares: new[] { 0.000, 0.095, 0.473, 0.305, 0.059, 0.048, 0.013, 0.007 },
            ArrivalByStepShare: 0.952,
            OpeningThirdShare: 0.411, MiddleThirdShare: 0.442, ClosingThirdShare: 0.147,
            BottomVoiceRunRateScale: 0.78,
            PassedRunShare: 0.135, SeamlessSeamShare: 0.341,
            OneSlotDelayShare: 0.702, TwoSlotDelayShare: 0.280,
            SeamWithinStepShare: 0.138, TurnPerIntervalShare: 0.118,
            WorkCoverageShare: 0.164);

        static readonly RunProfile BendierCalibration = new(
            LengthShares: new[] { 0.342, 0.400, 0.074, 0.096, 0.017, 0.054, 0.010, 0.007 },
            AllStepShare: 0.796, OneLeapShare: 0.189, IntraRunStepShare: 0.931,
            DescentShare: 0.311, AscentShare: 0.308, BowlShare: 0.158, ArchShare: 0.121,
            DoubleBendShare: 0.076, WindingShare: 0.016,
            LongestSweepShares: new[] { 0.009, 0.160, 0.423, 0.276, 0.070, 0.045, 0.009, 0.008 },
            ArrivalByStepShare: 0.935,
            OpeningThirdShare: 0.444, MiddleThirdShare: 0.409, ClosingThirdShare: 0.148,
            BottomVoiceRunRateScale: 0.71,
            PassedRunShare: 0.138, SeamlessSeamShare: 0.398,
            OneSlotDelayShare: 0.649, TwoSlotDelayShare: 0.285,
            SeamWithinStepShare: 0.159, TurnPerIntervalShare: 0.146,
            WorkCoverageShare: 0.162);

        /// <summary>THE MASTER CONTROL (C85 first amendment): one knob, named
        /// for the characteristic it controls. The requested smoothness is
        /// clamped to 0.30..1.00 and becomes AllStepShare directly. Every
        /// correlated parameter interpolates linearly between its two
        /// calibrated values WITHIN the calibrated span (0.796..0.840) and
        /// HOLDS at the nearer calibration outside it — the corpus warrants
        /// no extrapolation of the correlations. Two exceptions follow the
        /// knob the whole way, because they state the same characteristic:
        /// OneLeapShare is derived as the calibrated leap fraction of the
        /// non-stepwise remainder (so it reaches 0 as smoothness reaches 1),
        /// and IntraRunStepShare extrapolates on the calibrated slope, capped
        /// at 1. Any field remains individually overridable with `with`
        /// afterward (C84.4).</summary>
        public static RunProfile AtSmoothness(double smoothness)
        {
            double s = Math.Clamp(smoothness, SmoothnessMin, SmoothnessMax);
            var hi = SmootherCalibration; var lo = BendierCalibration;
            double t = Math.Clamp((s - lo.AllStepShare) / (hi.AllStepShare - lo.AllStepShare), 0.0, 1.0);
            double Lerp(double a, double b) => b + (a - b) * t;   // a = smoother, b = bendier
            IReadOnlyList<double> LerpList(IReadOnlyList<double> a, IReadOnlyList<double> b)
            {
                var r = new double[a.Count];
                for (int i = 0; i < a.Count; i++) r[i] = Lerp(a[i], b[i]);
                return r;
            }
            // the leap fraction of the non-stepwise remainder, interpolated
            double leapOfRemainder = Lerp(
                hi.OneLeapShare / (1.0 - hi.AllStepShare),
                lo.OneLeapShare / (1.0 - lo.AllStepShare));
            // the per-interval step share, extrapolated on the calibrated slope
            double slope = (hi.IntraRunStepShare - lo.IntraRunStepShare)
                         / (hi.AllStepShare - lo.AllStepShare);
            double intraStep = Math.Clamp(
                lo.IntraRunStepShare + slope * (s - lo.AllStepShare), 0.0, 1.0);
            return new RunProfile(
                RunsPer100Notes: Lerp(hi.RunsPer100Notes, lo.RunsPer100Notes),
                LengthShares: LerpList(hi.LengthShares!, lo.LengthShares!),
                AllStepShare: s,
                OneLeapShare: (1.0 - s) * leapOfRemainder,
                IntraRunStepShare: intraStep,
                DescentShare: Lerp(hi.DescentShare, lo.DescentShare),
                AscentShare: Lerp(hi.AscentShare, lo.AscentShare),
                BowlShare: Lerp(hi.BowlShare, lo.BowlShare),
                ArchShare: Lerp(hi.ArchShare, lo.ArchShare),
                DoubleBendShare: Lerp(hi.DoubleBendShare, lo.DoubleBendShare),
                WindingShare: Lerp(hi.WindingShare, lo.WindingShare),
                LongestSweepShares: LerpList(hi.LongestSweepShares!, lo.LongestSweepShares!),
                ArrivalByStepShare: Lerp(hi.ArrivalByStepShare, lo.ArrivalByStepShare),
                ArrivalDurationRatioMedian: Lerp(hi.ArrivalDurationRatioMedian, lo.ArrivalDurationRatioMedian),
                OpeningThirdShare: Lerp(hi.OpeningThirdShare, lo.OpeningThirdShare),
                MiddleThirdShare: Lerp(hi.MiddleThirdShare, lo.MiddleThirdShare),
                ClosingThirdShare: Lerp(hi.ClosingThirdShare, lo.ClosingThirdShare),
                BottomVoiceRunRateScale: Lerp(hi.BottomVoiceRunRateScale, lo.BottomVoiceRunRateScale),
                PassedRunShare: Lerp(hi.PassedRunShare, lo.PassedRunShare),
                SeamlessSeamShare: Lerp(hi.SeamlessSeamShare, lo.SeamlessSeamShare),
                OneSlotDelayShare: Lerp(hi.OneSlotDelayShare, lo.OneSlotDelayShare),
                TwoSlotDelayShare: Lerp(hi.TwoSlotDelayShare, lo.TwoSlotDelayShare),
                SeamWithinStepShare: Lerp(hi.SeamWithinStepShare, lo.SeamWithinStepShare),
                HandoffInitiationScale: Lerp(hi.HandoffInitiationScale, lo.HandoffInitiationScale),
                IntentInitiationScale: Lerp(hi.IntentInitiationScale, lo.IntentInitiationScale),
                ContinuationBeyondTableShare: Lerp(hi.ContinuationBeyondTableShare, lo.ContinuationBeyondTableShare),
                TurnPerIntervalShare: Lerp(hi.TurnPerIntervalShare, lo.TurnPerIntervalShare),
                DisciplineCostScale: Lerp(hi.DisciplineCostScale, lo.DisciplineCostScale),
                WorkCoverageShare: Lerp(hi.WorkCoverageShare, lo.WorkCoverageShare));
        }
    }

    /// <summary>The measured Palestrina corner's profile instances (C25.1),
    /// shared by Late Renaissance polyphony and Roman school the same way both share
    /// Baseline R — one object each, never forked. Each reading is told to
    /// <see cref="PalestrinaValueReads"/> (C155 tenth amendment).</summary>
    public static class PalestrinaCorpusProfiles
    {
        private static readonly MelodicProfile _melodic = new();
        private static readonly RhythmProfile _rhythm = new();
        private static readonly CadenceProfile _cadence = new();
        private static readonly SonorityProfile _sonority = new();
        private static readonly TextureProfile _texture = new();
        private static readonly ImitationProfile _imitation = new();
        private static readonly FormProfile _form = new();
        private static readonly VoiceRangeProfile _voiceRanges = new();
        private static readonly RunProfile _run =
            RunProfile.AtSmoothness(RunProfile.SmoothnessDefault);

        public static MelodicProfile Melodic => PalestrinaValueReads.Of(_melodic, "melodic profile");
        public static RhythmProfile Rhythm => PalestrinaValueReads.Of(_rhythm, "rhythm profile");
        public static CadenceProfile Cadence => PalestrinaValueReads.Of(_cadence, "cadence profile");
        public static SonorityProfile Sonority => PalestrinaValueReads.Of(_sonority, "sonority profile");
        public static TextureProfile Texture => PalestrinaValueReads.Of(_texture, "texture profile");
        public static ImitationProfile Imitation => PalestrinaValueReads.Of(_imitation, "imitation profile");
        public static FormProfile Form => PalestrinaValueReads.Of(_form, "form profile");
        public static VoiceRangeProfile VoiceRanges => PalestrinaValueReads.Of(_voiceRanges, "voice range profile");

        /// <summary>The default profile: the master control at its default
        /// position, halfway between the calibrations (C85.2b, first
        /// amendment).</summary>
        public static RunProfile Run => PalestrinaValueReads.Of(_run, "run profile");
    }
}

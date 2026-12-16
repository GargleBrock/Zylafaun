using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Modal idiom (Fux-style species-counterpoint grammar), Stage 1 subset.
    //
    // Every rule is a graded penalty scaled by its RuleWeights slider, so a rule
    // is "hard" when its weight is high and "off" when its weight is 0 (decision
    // #5, soft-CSP). The ruleset owns all the theory; the engine only minimises
    // the total this returns (MANDATORY_READING §7: no hardcoded theory in the
    // engine, and nothing here returns a hard boolean).
    //
    // Scope: two voices, 1:1, note-against-note. The §6A rules not needed by the
    // §6 first-cut tests are added in later stages.
    //
    // Ruling C93 (2026-10-26): the rules are in two groups. The PAIR rules —
    // vertical and relational — judge the candidate against ONE other voice;
    // the LINE rules judge the candidate against the voice's OWN previous
    // notes and nothing else. A two-voice caller takes both at once (Score);
    // a multi-voice caller charges the pair once per sounding partner
    // (ScorePair) and the line once per note (ScoreLine). Before C93 the line
    // rules lived inside the pair judgment, so a note judged against no other
    // voice paid nothing for its leaps and a note judged against three paid
    // three times — measured, 2026-10-26, as the cause of the generator's
    // missing stepwise motion (Design, etc\PARALLEL_THIRDS_PLAN.md §3.8).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The modal counterpoint idiom (maps onto Syntax.ModalCounterpoint).</summary>
    public sealed class ModalRuleset : IIdiomRuleset
    {
        public const string Id = "modal-counterpoint";

        public string IdiomId => Id;
        public string Name => "Modal Counterpoint";

        // A "hard" rule contributes this much per violation before its slider
        // weight is applied; the slider then scales it up (harder) or to 0 (off).
        private const double BasePenalty = 1.0;

        // Adjacent voices should stay within a tenth (species spacing guidance).
        private const int SpacingLimitSemitones = 16;

        // The method of judging dissonance is a swappable module chosen by the
        // style-agent configuration; the default is the instantaneous species
        // table. The consonance-class rules below consult the judge, never a
        // hardcoded table.
        private readonly IDissonanceMethod _dissonanceMethod;

        // The treatment grammar's charges for one candidate are analysed into
        // this list, reused call after call (2026-11-04): the joint engine
        // scores every candidate pitch against every sounding partner, and a
        // fresh list per call was a tenth of the search's garbage.
        [ThreadStatic] private static List<TreatmentCharge>? _chargeScratch;
        private static List<TreatmentCharge> ChargeScratch => _chargeScratch ??= new List<TreatmentCharge>(8);

        public ModalRuleset(IDissonanceMethod? dissonanceMethod = null)
            => _dissonanceMethod = dissonanceMethod ?? DissonanceMethods.Default;

        /// <summary>The dissonance-judgment method this ruleset is configured with.</summary>
        public IDissonanceMethod DissonanceMethod => _dissonanceMethod;

        /// <summary>The whole judgment of one candidate against ONE partner: the
        /// pair's rules and the candidate's own line's rules together. The
        /// two-voice callers (the 1:1 engine, the technician, the blackboard's
        /// pairwise judging) keep this entry, and its total is what it was
        /// before C93: the line rules run only where BOTH voices have a
        /// previous note, as the old single block did.</summary>
        public RuleAssessment Score(in CandidateContext ctx, RuleWeights weights)
        {
            var violations = new List<RuleViolation>();
            double total = PairRules(in ctx, weights, violations, out var cclass);
            var line = ctx.ToLine(dissonantWithASoundingVoice: cclass == ConsonanceClass.Dissonance);
            total += ModeMembership(in line, weights, violations);
            if (ctx.PrevCfPitch is not null && ctx.PrevFreePitch is not null)
                total += LineRules(in line, weights, violations);
            return new RuleAssessment(total, violations);
        }

        /// <inheritdoc/>
        public RuleAssessment ScorePair(in CandidateContext ctx, RuleWeights weights,
            out ConsonanceClass vertical)
        {
            var violations = new List<RuleViolation>();
            double total = PairRules(in ctx, weights, violations, out vertical);
            return new RuleAssessment(total, violations);
        }

        /// <inheritdoc/>
        public RuleAssessment ScoreLine(in LineContext ctx, RuleWeights weights)
        {
            var violations = new List<RuleViolation>();
            double total = ModeMembership(in ctx, weights, violations);
            total += LineRules(in ctx, weights, violations);
            return new RuleAssessment(total, violations);
        }

        /// <inheritdoc/>
        public double ScorePairPenalty(in CandidateContext ctx, RuleWeights weights,
            out ConsonanceClass vertical)
            => PairRules(in ctx, weights, violations: null, out vertical);

        /// <inheritdoc/>
        public double ScoreLinePenalty(in LineContext ctx, RuleWeights weights)
            => ModeMembership(in ctx, weights, null) + LineRules(in ctx, weights, null);

        // ── The pair rules: the candidate against ONE other voice ─────────────

        private double PairRules(in CandidateContext ctx, RuleWeights weights,
            List<RuleViolation>? violations, out ConsonanceClass cclass)
        {
            double total = 0;

            int interval = Math.Abs(ctx.CandidatePitch - ctx.CfPitch);
            cclass = _dissonanceMethod.Classify(in ctx);
            // Florid grammar contexts (2026-08-02): grid-supplied fields on a
            // voice writing finer than 1:1. The florid-only rules below key on
            // this; every caller without the fields is byte-identical.
            bool floridGrammar = !ctx.IsFirstSpecies && ctx.SubdivisionCount is not null;

            // ── Vertical: dissonance legality. With the GrammarParser
            //    configured (ISS-100), the device licenses and their constraints
            //    govern — the unlicensed-dissonance master rule supersedes the
            //    blunt downbeat rule. With the species table, the legacy rule
            //    stands: consonance on the downbeat (every 1:1 onset is a
            //    downbeat). Either way the boundaries (first/last) are governed
            //    by the stronger begin/end-perfect rules, not double-charged here.
            if (_dissonanceMethod is GrammarParser treatmentGrammar)
            {
                // Into the reused list, with each charge's detail text only
                // when a caller records violations (2026-11-04).
                var charges = treatmentGrammar.AnalyzeCharges(in ctx, ChargeScratch, details: violations is not null);
                foreach (var charge in charges)
                {
                    // The weak-minim row (C25.5) follows the style-valued
                    // discipline: it charges only when a bag names it
                    // explicitly, so every bag predating it keeps its exact
                    // output.
                    if (charge.RuleId == ModalRuleKeys.WeakBeatStruckDissonance
                        && !weights.HasExplicitWeight(ModalRuleKeys.WeakBeatStruckDissonance))
                        continue;
                    total += Add(violations, charge.RuleId, weights, charge.Detail,
                        basePenalty: charge.BasePenalty);
                }
            }
            else if (!ctx.IsFirst && !ctx.IsLast && cclass == ConsonanceClass.Dissonance)
            {
                total += Add(violations, ModalRuleKeys.ConsonantDownbeat, weights,
                    $"dissonant interval {interval} on downbeat");
            }

            // ── Boundary: begin / end on a perfect consonance.
            if (ctx.IsFirst && cclass != ConsonanceClass.PerfectConsonance)
                total += Add(violations, ModalRuleKeys.BeginPerfect, weights,
                    $"opening interval {interval} is not a perfect consonance");
            if (ctx.IsLast && cclass != ConsonanceClass.PerfectConsonance)
                total += Add(violations, ModalRuleKeys.EndPerfect, weights,
                    $"closing interval {interval} is not a perfect consonance");

            // ── Vertical spacing: adjacent voices should stay within a tenth
            //    (16 semitones). Charged progressively past the limit, weight-scaled
            //    like every rule. Applies to whichever pair this context describes —
            //    free-vs-given in an engine run, or two realized voices in the
            //    blackboard's pairwise judging pass (Phase 4).
            //    FLORID CONTEXTS (2026-08-02): skipped here — this pair-blind
            //    form cannot tell a wide-but-filled gap from an empty one, and
            //    it charged the outer pair even with a voice standing between.
            //    The joint engine charges the CLASSIC form itself (adjacency-
            //    aware, width free toward the lowest voice) where the whole
            //    sonority is known.
            if (!floridGrammar && interval > SpacingLimitSemitones)
                total += Add(violations, ModalRuleKeys.SpacingLimit, weights,
                    $"voices {interval} semitones apart (limit {SpacingLimitSemitones})",
                    basePenalty: 0.3 * (interval - SpacingLimitSemitones));

            // ── Style-valued vertical rule (2026-07-27 wiring): the harmonic
            //    tritone as its own row, beside whatever the dissonance charge
            //    already says — a style may price the tritone sonority above
            //    other dissonances. Charges only when a bag values the rule,
            //    so pre-existing bags keep their exact output.
            if (Ic(interval) == 6 && weights.HasExplicitWeight(ModalRuleKeys.AvoidHarmonicTritone))
                total += Add(violations, ModalRuleKeys.AvoidHarmonicTritone, weights,
                    "harmonic tritone sonority");

            // ── Relational rules need the previous pair.
            if (ctx.PrevCfPitch is int prevCf && ctx.PrevFreePitch is int prevFree)
            {
                int lowerPrev = ctx.FreeIsUpper ? prevCf : prevFree;
                int upperPrev = ctx.FreeIsUpper ? prevFree : prevCf;

                int prevInterval = Math.Abs(upperPrev - lowerPrev);
                int cfMotion = ctx.CfPitch - prevCf;       // given-voice direction
                int freeMotion = ctx.CandidatePitch - prevFree; // free-voice direction

                bool similar = Math.Sign(cfMotion) == Math.Sign(freeMotion)
                               && cfMotion != 0 && freeMotion != 0;

                // Parallel perfect fifths: a 5th reached by similar motion from a 5th.
                if (similar && IsPerfectFifth(prevInterval) && IsPerfectFifth(interval))
                    total += Add(violations, ModalRuleKeys.NoParallelFifths, weights,
                        "parallel perfect fifth");

                // Parallel perfect octaves / unisons.
                if (similar && IsPerfectOctaveOrUnison(prevInterval) && IsPerfectOctaveOrUnison(interval))
                    total += Add(violations, ModalRuleKeys.NoParallelOctaves, weights,
                        "parallel perfect octave");

                // Hidden (direct) perfects (2026-08-03, the historical-rules-
                // corpus audit, II.13.A.6 [T/R]): similar motion arriving on a
                // perfect consonance the pair did not already hold — the
                // parallel rules above bill the already-held case. The classic
                // allowance stands: no charge when the pair's UPPER voice moves
                // by step. Style-valued row — charges only when a bag names it,
                // so every bag predating it keeps its exact output. [DESIGNER]
                // base; pair-blind, so inner pairs pay the same as outer ones.
                if (similar && weights.HasExplicitWeight(ModalRuleKeys.HiddenPerfects)
                    && (Ic(interval) == 0 || Ic(interval) == 7)
                    && Ic(prevInterval) != Ic(interval))
                {
                    int upperMotion = ctx.FreeIsUpper ? freeMotion : cfMotion;
                    if (Math.Abs(upperMotion) > 2)
                        total += Add(violations, ModalRuleKeys.HiddenPerfects, weights,
                            $"similar motion into a perfect {(Ic(interval) == 7 ? "fifth" : "octave/unison")} with the upper voice leaping (hidden perfects)",
                            basePenalty: 0.5);
                }

                // Prefer contrary / oblique: charge a small penalty for similar
                // motion so the solver leans away from it without forbidding it.
                if (similar)
                    total += Add(violations, ModalRuleKeys.PreferContraryMotion, weights,
                        "similar motion", basePenalty: 0.25);

                // ── Style-valued rules (DIATONIC_MODALITY_STYLE_SETTINGS wiring,
                //    2026-07-27). Each charges ONLY when the weight bag names it
                //    explicitly (a style preset or a hand-set value), so every
                //    bag that predates these rules keeps its exact output. Base
                //    penalties are [DESIGNER] drafts awaiting the user's tuning.

                // Mi-contra-fa: the CROSS (successive) tritone relation between
                // the voices — this voice against the other's previous note, or
                // the other's current against this voice's previous. The
                // simultaneous form is avoid-harmonic-tritone, above.
                if (weights.HasExplicitWeight(ModalRuleKeys.MiContraFa)
                    && (Ic(ctx.CandidatePitch - prevCf) == 6 || Ic(ctx.CfPitch - prevFree) == 6))
                    total += Add(violations, ModalRuleKeys.MiContraFa, weights,
                        "mi contra fa (cross tritone relation with the previous sonority)",
                        basePenalty: 0.6);

                // Limit consecutive parallel imperfects: each successive pair of
                // same-family imperfect consonances (thirds after thirds, sixths
                // after sixths, compounds included) in similar motion charges a
                // small cost — 0 keeps the chains free (Trecento, the English
                // sound), high values discourage long chains. Classified by the
                // configured judge's own table, so a table with dissonant sixths
                // never counts sixths here.
                if (similar && weights.HasExplicitWeight(ModalRuleKeys.LimitParallelImperfects)
                    && ClassifyByMethod(prevInterval) == ConsonanceClass.ImperfectConsonance
                    && cclass == ConsonanceClass.ImperfectConsonance
                    && SameImperfectFamily(prevInterval, interval))
                    total += Add(violations, ModalRuleKeys.LimitParallelImperfects, weights,
                        "consecutive parallel imperfect consonances", basePenalty: 0.05);
            }

            return total;
        }

        // ── The line rules: the candidate against the voice's OWN previous notes ──

        /// <summary>Modal identity: penalise pitch classes outside the mode. At
        /// a cadential onset, ficta (the raised leading tone) is forgiven when
        /// the mode allows it. A fact of the note alone, so charged with the
        /// line (C93), once per note.</summary>
        private static double ModeMembership(in LineContext ctx, RuleWeights weights,
            List<RuleViolation>? violations)
        {
            if (ctx.Mode.IsInMode(ctx.CandidatePitch)) return 0;
            // C18.1 amendment (2026-08-03): the subsemitonium is an
            // APPROACH tone to the LOCAL cadence tone — forgiven at the
            // penultimate onset only, never as the tone of arrival
            // (IsLast), and never in the bottom-register voice, whose
            // cadential role carries no leading tone. The local closing
            // tone is the phrase final when the caller supplies it; the
            // mode's final otherwise.
            bool fictaForgiven = ctx.IsPenultimate && !ctx.IsBottomRegister
                                 && ctx.Mode.AllowFicta
                                 && IsLeadingToneTo(ctx.CandidatePitch,
                                        ctx.PhraseFinalPitch ?? ctx.Mode.Finalis);
            if (fictaForgiven) return 0;
            return Add(violations, ModalRuleKeys.ModeMembership, weights,
                $"pitch {ctx.CandidatePitch} is outside the mode");
        }

        /// <summary>The rules about the voice's own line. Nothing here reads a
        /// partner; the one sonority fact is the context's
        /// <see cref="LineContext.DissonantWithASoundingVoice"/>. Charges
        /// nothing at the voice's first note (no previous pitch).</summary>
        private static double LineRules(in LineContext ctx, RuleWeights weights,
            List<RuleViolation>? violations)
        {
            if (ctx.PrevPitch is not int prevFree) return 0;
            double total = 0;
            bool floridGrammar = !ctx.IsFirstSpecies && ctx.SubdivisionCount is not null;
            int freeMotion = ctx.CandidatePitch - prevFree; // the voice's own direction

            // Melodic: prefer stepwise motion. Any motion wider than a whole
            // step (2 semitones) costs, growing with size, so the free line
            // moves smoothly and only leaps when verticality forces it
            // (§6A.13 stepwise preference + §6A.14 maximum leap, one family
            // scaled by the MaxLeap slider). A step (≤2) is free.
            //
            // FLORID CONTEXTS (2026-08-02, the melodic-discipline wiring;
            // grid-supplied fields only, so every older caller and 1:1
            // output is byte-identical): the per-semitone scaling made a
            // consonant third (0.4) dearer than a passing dissonance (0.05)
            // — the measured product was step-and-repeat lines that spray
            // dissonance. Florid writing instead prices the CLASSICAL
            // interval vocabulary: thirds are ordinary currency, the
            // upward minor sixth is the one licensed sixth, sevenths and
            // anything beyond the octave are effectively banned, and
            // immediate repetition — free before, a third of the above
            // voice's motion in the measured audit — carries its own charge.
            // Base values are [DESIGNER] drafts for the user's tuning.
            int leap = Math.Abs(freeMotion);
            // Ruling C53 (2026-08-18, ISS-170): the interval's value class —
            // the SHORTER of the two flanking notes' durations (§16.5's
            // canonical conditioning). Unknown whenever either duration is
            // missing, and every C53 condition below charges nothing at
            // Unknown, so duration-less callers keep their exact output.
            var flankClass = MelodicValueClasses.ShorterFlank(
                ctx.CandidateDurationChronons, ctx.PrevOwnDurationChronons);
            if (floridGrammar)
            {
                // A tone repeated into a dissonance on a strong position is a
                // suspension's preparation — the tie — and is not charged as
                // a repetition.
                if (freeMotion == 0
                    && !(ctx.DissonantWithASoundingVoice && ctx.IsStrongPosition))
                    // C53: repetition priced by value class (§16.5 repeat
                    // column: 0.4% fusa / 7.9% semiminim / 14.0% minim /
                    // 24.3% breve+ — the flat 1.0 was too dear at the minim
                    // and too cheap at the fusa). [DESIGNER-FROM-CORPUS]
                    // drafts; Unknown keeps the pre-C53 flat price.
                    total += Add(violations, ModalRuleKeys.AvoidImmediateRepetition, weights,
                        "immediate note repetition", basePenalty: flankClass switch
                        {
                            MelodicValueClass.Fusa => 2.0,
                            MelodicValueClass.Semiminim => 1.0,
                            MelodicValueClass.Minim => 0.3,
                            MelodicValueClass.Semibreve => 0.15,
                            MelodicValueClass.BrevePlus => 0.1,
                            _ => 1.0,
                        });
                if (leap > 2)
                {
                    double leapBase = leap switch
                    {
                        3 or 4 => 0.1,               // thirds: ordinary melodic currency
                        5 => 0.2,                    // perfect fourth
                        7 => 0.25,                   // perfect fifth
                        8 => freeMotion > 0 ? 0.35 : 1.0, // minor sixth: licensed ascending only
                        9 => 1.0,                    // major sixth: outside the vocabulary
                        12 => 0.4,                   // octave
                        6 => 1.0,                    // tritone: no-melodic-tritone bills it too
                        _ => 2.0,                    // sevenths and beyond the octave: banned
                    };
                    // The per-role interval budget (C25 Phase 2, corpus
                    // §3.1): the bass trades step for 4ths/5ths — 22% of
                    // its motion against 6–9% in the upper voices — and
                    // takes the octave more freely; ascending octaves
                    // outnumber descending 3.4:1 in every voice. Only a
                    // style carrying a MelodicProfile prices this;
                    // without one the table above stands unchanged.
                    if (ctx.MelodicStyle is MelodicProfile melodic)
                    {
                        if (ctx.IsBottomRegister)
                            leapBase = leap switch
                            {
                                5 => melodic.BassFourthLeapCost,
                                7 => melodic.BassFifthLeapCost,
                                12 => melodic.BassOctaveLeapCost,
                                _ => leapBase,
                            };
                        else if (leap == 12 && freeMotion < 0)
                            leapBase = melodic.OctaveDescentCost;
                    }
                    total += Add(violations, ModalRuleKeys.MaxLeap, weights,
                        $"melodic leap of {leap} semitones", basePenalty: leapBase);

                    // ── Ruling C53 (2026-08-18, ISS-170): interval by value,
                    // the corpus's own shape (§16.5/§16.8). Charges beside
                    // max-leap, only when both flanking durations are known.
                    if (flankClass == MelodicValueClass.Fusa)
                    {
                        // At the fusa class the corpus behaves as an
                        // ADMISSION rule: 49 leaps in 624,804 intervals, 43
                        // of them one ornamental figure — a rising 4th, 5th
                        // or octave INTO a goal tone of minim class or
                        // longer. That figure is priced; everything else at
                        // the fusa class is effectively refused (a base so
                        // large the search takes it only when nothing else
                        // can be written). m6/7th on a fusa are measured
                        // ZEROES. [DESIGNER-FROM-CORPUS]
                        bool ornamentalEntry = freeMotion > 0
                            && (leap == 5 || leap == 7 || leap == 12)
                            && MelodicValueClasses.ClassOf(ctx.CandidateDurationChronons)
                                >= MelodicValueClass.Minim;
                        total += Add(violations, ModalRuleKeys.IntervalByValue, weights,
                            ornamentalEntry
                                ? $"fusa-class leap of {leap} semitones (licensed ornamental rising entry)"
                                : $"leap of {leap} semitones inside fusa-class values (the corpus writes none)",
                            basePenalty: ornamentalEntry ? 0.5 : 50.0);
                    }
                    else if (flankClass == MelodicValueClass.Semiminim && leap >= 7)
                    {
                        // At the semiminim class the corpus behaves as a
                        // PRICED condition: 5ths/octaves at 0.38%, and
                        // 1,403 of 2,363 are the LONGER note falling onto
                        // the semiminim — direction and flank order carry
                        // the licence (§16.8). Sixths and sevenths are
                        // near-zero (9 m6 + 1 seventh in 197,221).
                        // [DESIGNER-FROM-CORPUS]
                        double byValueBase;
                        if (leap is 8 or 9 or 10 or 11)
                            byValueBase = 2.5;                     // 6ths/7ths: near-ban
                        else if (freeMotion < 0
                            && MelodicValueClasses.ClassOf(ctx.PrevOwnDurationChronons)
                                > MelodicValueClass.Semiminim)
                            byValueBase = 0.3;                     // the longer note falls onto the semiminim
                        else if (freeMotion > 0
                            && MelodicValueClasses.ClassOf(ctx.CandidateDurationChronons)
                                > MelodicValueClass.Semiminim)
                            byValueBase = 0.5;                     // rising fast-into-long entry
                        else
                            byValueBase = 0.8;                     // fast-to-fast: the rare remainder
                        total += Add(violations, ModalRuleKeys.IntervalByValue, weights,
                            $"leap of {leap} semitones against a semiminim-class value",
                            basePenalty: byValueBase);
                    }
                    // Minim class and up: the florid interval table above
                    // already prices this regime (leap share 12.4–25.1%).
                }
            }
            else if (leap > 2)
                total += Add(violations, ModalRuleKeys.MaxLeap, weights,
                    $"melodic leap of {leap} semitones", basePenalty: 0.4 * (leap - 2));

            // Ruling C53: successive same-direction leaps priced by value
            // class — the catalogue's standing successive-leap-limit row,
            // wired (was Wired: false, charging nothing). §16.7: the rate
            // gradient is 13× (per 1,000 triples: 0.00 fusa / 1.46
            // semiminim / 9.81 minim / 19.42 semibreve); the outline
            // vocabulary is the same at every value, so the rule is a
            // per-class RATE, not a shape list. The class is the shorter
            // of the two flanks this context can see (the third note's
            // duration is not carried — a named approximation). Charges
            // nothing at Unknown, so duration-less callers keep the row's
            // old silence. [DESIGNER-FROM-CORPUS] drafts.
            if (floridGrammar
                && flankClass != MelodicValueClass.Unknown
                && leap > 2
                && ctx.PrevPrevPitch is int prevPrev2
                && Math.Abs(prevFree - prevPrev2) > 2
                && Math.Sign(freeMotion) == Math.Sign(prevFree - prevPrev2))
                total += Add(violations, ModalRuleKeys.SuccessiveLeapLimit, weights,
                    $"successive same-direction leaps ({Math.Abs(prevFree - prevPrev2)} then {leap} semitones)",
                    basePenalty: flankClass switch
                    {
                        MelodicValueClass.Fusa => 3.0,
                        MelodicValueClass.Semiminim => 1.5,
                        MelodicValueClass.Minim => 0.5,
                        _ => 0.25,
                    });

            // Melodic tritone (6 semitones) is forbidden as a direct step.
            if (leap == 6)
                total += Add(violations, ModalRuleKeys.NoMelodicTritone, weights,
                    "melodic tritone");

            // Cadence (clausula): the THREE-note figure closes the phrase
            // (his ruling C14.3, 2026-08-03: "the cadence calculation should
            // involve the two previous notes for a total of three involved").
            // The final must be reached BY STEP — a leap charges, and so does
            // a repetition (23 of 64 measured voice-cadences arrived by
            // re-striking the tone: no directed approach at all). The note
            // before the penultimate must reach the penultimate by step or by
            // PREPARATION (repetition — the suspension's tie); a leap into
            // the penultimate charges at half base. Charged at the last
            // onset, where all three notes are known.
            if (ctx.IsLast && !ctx.CadencePlanned)
            {
                // C18.2 (2026-08-03): the cadence roles split. The
                // bottom-register voice's arrival by falling fifth or
                // rising fourth is the style's normative bass close and
                // charges nothing; every other leap arrival still charges
                // (and the joint engine REFUSES it outright for the upper
                // voices at the closing attack). A plan-pinned close
                // (C19/C20) is the plan's responsibility and charges none
                // of these.
                bool licensedBassClose = ctx.IsBottomRegister
                    && (freeMotion == -7 || freeMotion == 5);
                if (leap > 2 && !licensedBassClose)
                    total += Add(violations, ModalRuleKeys.StepwiseCadenceApproach, weights,
                        $"final approached by leap of {leap} semitones, not by step");
                else if (leap == 0)
                    total += Add(violations, ModalRuleKeys.StepwiseCadenceApproach, weights,
                        "final approached by repetition, not by step");

                if (ctx.PrevPrevPitch is int antepenult)
                {
                    int prepMove = Math.Abs(prevFree - antepenult);
                    if (prepMove > 2)
                        total += Add(violations, ModalRuleKeys.StepwiseCadenceApproach, weights,
                            $"penultimate reached by leap of {prepMove} semitones, not by step or preparation",
                            basePenalty: 0.5);
                }
            }

            // ── Style-valued rules (DIATONIC_MODALITY_STYLE_SETTINGS wiring,
            //    2026-07-27). Each charges ONLY when the weight bag names it
            //    explicitly (a style preset or a hand-set value), so every
            //    bag that predates these rules keeps its exact output. Base
            //    penalties are [DESIGNER] drafts awaiting the user's tuning.

            // Prefer stepwise motion: a flat, mild charge on ANY leap — its
            // own row beside max-leap, whose penalty grows with leap size.
            // FLORID CONTEXTS (2026-08-02): a THIRD is exempt. Under the
            // preset bags (0–100 domain) this row at 70 made a consonant
            // third cost 10.5 against a licensed passing dissonance's 0.5 —
            // the measured product was step-mush spraying dissonance, with
            // almost no thirds. Palestrina's stepwise preference never
            // priced the third-skip as a leap; it is the line's ordinary
            // small change, billed only by the florid leap table above.
            if (leap > (floridGrammar ? 4 : 2)
                && weights.HasExplicitWeight(ModalRuleKeys.StepwisePreference))
                total += Add(violations, ModalRuleKeys.StepwisePreference, weights,
                    $"non-stepwise motion ({leap} semitones)", basePenalty: 0.15);

            // Leap recovery: after a leap of a fourth or more, the line
            // should turn back by step (or hold); continuing in the leap's
            // direction, or leaping again, is charged.
            if (ctx.PrevPrevPitch is int prevPrev
                && weights.HasExplicitWeight(ModalRuleKeys.LeapRecovery))
            {
                int prevLeap = prevFree - prevPrev;
                bool unrecovered = Math.Abs(prevLeap) >= 5 && freeMotion != 0
                    && (Math.Sign(freeMotion) == Math.Sign(prevLeap) || leap > 2);
                if (unrecovered)
                    // Ruling C53 (2026-08-18): recovery pressure conditioned
                    // on value class (§16.6: a semiminim-class leap heals by
                    // opposite step 75.8% — fast leaps are healed at once —
                    // a breve-class leap only 19.7%). The leaping pair's
                    // class is approximated by the previous note's duration
                    // (its other flank is not carried). Unknown keeps the
                    // pre-C53 flat 0.5. [DESIGNER-FROM-CORPUS] drafts.
                    total += Add(violations, ModalRuleKeys.LeapRecovery, weights,
                        $"leap of {Math.Abs(prevLeap)} not recovered by step in the other direction",
                        basePenalty: MelodicValueClasses.ClassOf(ctx.PrevOwnDurationChronons) switch
                        {
                            MelodicValueClass.Fusa or MelodicValueClass.Semiminim => 0.8,
                            MelodicValueClass.Semibreve or MelodicValueClass.BrevePlus => 0.3,
                            _ => 0.5,
                        });
            }

            return total;
        }

        public IReadOnlyList<CadenceShape> Cadences(ModeContext mode) => new[]
        {
            // The classic clausula: both voices step into the final by contrary
            // motion (e.g. 7→8 over 2→1, or 6→8 over 3→1).
            new CadenceShape("clausula-vera"),
        };

        public Ambitus AmbitusFor(VoiceKind voiceRole, ModeContext mode)
        {
            // A roughly one-and-a-bit-octave window centred near the final. The
            // blackboard/topology supplies a placement-specific ambitus in real
            // use (Stage 4); this is the bare default.
            int final = mode.Finalis == 0 ? 60 : mode.Finalis;
            return new Ambitus(final - 2, final + 14);
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        /// <summary>Add a weighted penalty and record a violation; returns the weighted amount.
        /// With <paramref name="violations"/> null nothing is recorded: the joint engine's
        /// ranking reads only the total (2026-11-04).</summary>
        private static double Add(List<RuleViolation>? violations, string ruleId,
            RuleWeights weights, string detail, double basePenalty = BasePenalty)
        {
            double weighted = basePenalty * weights.WeightFor(ruleId);
            if (weighted > 0 && violations is not null)
                violations.Add(new RuleViolation(ruleId, AtIndex: 0, detail));
            return weighted;
        }

        /// <summary>The same for an interpolated detail: the compiler routes a
        /// <c>$"…"</c> argument here, and with <paramref name="violations"/> null the
        /// handler tells it to skip the interpolation, so no detail text is built.
        /// With violations present the text is built exactly as a string
        /// argument would have been.</summary>
        private static double Add(List<RuleViolation>? violations, string ruleId,
            RuleWeights weights,
            [System.Runtime.CompilerServices.InterpolatedStringHandlerArgument("violations")] ref ViolationDetail detail,
            double basePenalty = BasePenalty)
        {
            double weighted = basePenalty * weights.WeightFor(ruleId);
            if (weighted > 0 && violations is not null)
                violations.Add(new RuleViolation(ruleId, AtIndex: 0, detail.ToStringAndClear()));
            return weighted;
        }

        /// <summary>The interpolated-string handler behind <see cref="Add"/>: builds
        /// the text through the runtime's own handler when a violation list is
        /// present, and reports itself disabled when none is, so the compiler
        /// skips the interpolation entirely (2026-11-04).</summary>
        [System.Runtime.CompilerServices.InterpolatedStringHandler]
        private ref struct ViolationDetail
        {
            private System.Runtime.CompilerServices.DefaultInterpolatedStringHandler _inner;
            private readonly bool _enabled;

            public ViolationDetail(int literalLength, int formattedCount,
                List<RuleViolation>? violations, out bool isEnabled)
            {
                _enabled = isEnabled = violations is not null;
                _inner = _enabled ? new(literalLength, formattedCount) : default;
            }

            public void AppendLiteral(string s) => _inner.AppendLiteral(s);
            public void AppendFormatted(string? value) => _inner.AppendFormatted(value);
            public void AppendFormatted<T>(T value) => _inner.AppendFormatted(value);
            public void AppendFormatted<T>(T value, string? format) => _inner.AppendFormatted(value, format);
            public void AppendFormatted<T>(T value, int alignment, string? format = null)
                => _inner.AppendFormatted(value, alignment, format);
            public string ToStringAndClear() => _enabled ? _inner.ToStringAndClear() : "";
        }

        /// <summary>Classify a vertical interval by the species table. Kept as the
        /// historical entry point; the table itself lives in
        /// <see cref="SimpleLookup"/>.</summary>
        public static ConsonanceClass ClassifyInterval(int semitones)
            => IntervalTables.Renaissance.Classify(semitones);

        private static bool IsPerfectFifth(int semitones) => Ic(semitones) == 7;

        private static bool IsPerfectOctaveOrUnison(int semitones) => Ic(semitones) == 0;

        /// <summary>Interval class 0..11 of a (possibly negative) semitone count.</summary>
        private static int Ic(int semitones) => ((semitones % 12) + 12) % 12;

        /// <summary>Classify a bare vertical by the CONFIGURED judge's table —
        /// the treatment grammar's own variant table when one is set, else the
        /// species table (the same table <c>Judge</c> uses either way).</summary>
        private ConsonanceClass ClassifyByMethod(int semitones) =>
            _dissonanceMethod is GrammarParser tg
                ? tg.ClassifyVertical(semitones)
                : IntervalTables.Renaissance.Classify(semitones);

        /// <summary>Whether two intervals are the SAME imperfect family — both
        /// thirds (ic 3/4) or both sixths (ic 8/9), compounds reduced — so a
        /// diatonic chain of alternating major/minor thirds still counts as
        /// parallel motion in one family.</summary>
        private static bool SameImperfectFamily(int a, int b)
        {
            static int Family(int semitones) => Ic(semitones) switch
            {
                3 or 4 => 3,
                8 or 9 => 8,
                _ => -1,
            };
            int fa = Family(a);
            return fa != -1 && fa == Family(b);
        }

        private static bool IsLeadingToneTo(int midiPitch, int closingTone)
        {
            // A semitone below the closing tone (mod 12) is the raised leading
            // tone. Generalized from the mode-final form by C18.1: each
            // cadence's subsemitonium belongs to ITS closing tone.
            int below = MinPcDistance(midiPitch, closingTone - 1);
            return below == 0;
        }

        /// <summary>Shortest pitch-class distance (0..6) between two MIDI pitches.</summary>
        private static int MinPcDistance(int a, int b)
        {
            int d = Math.Abs((((a - b) % 12) + 12) % 12);
            return Math.Min(d, 12 - d);
        }
    }
}

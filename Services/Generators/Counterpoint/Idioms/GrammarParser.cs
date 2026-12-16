using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The GrammarParser: the treatment grammar (ISS-100, four-slot model §5).
    // Named so by ruling C149's third amendment (2026-11-20): it PARSES, giving
    // each dissonance its device. Until then the class was the
    // "TreatmentGrammarDissonanceJudge".
    //
    // The style's interval table answers "does this sound dissonant?"; the
    // parser adds the temporal question the modal idiom actually turns on: "is
    // this dissonance LICENSED — and if so, by which device, at what cost?"
    // Devices (suspension subtypes, passing/neighbor tones, cambiata,
    // anticipation) are LICENSES charged at the cost-of-use scale (weight 0 =
    // freely licensed … 100 = effectively banned); everything a device does not
    // cover falls to the UnlicensedDissonance master rule, which supersedes the
    // blunt ConsonantDownbeat when this judge is the agent's configured one.
    //
    // Sources: Fux (Gradus ad Parnassum) for the species frame; Jeppesen (The
    // Style of Palestrina and the Dissonance) for the treatment defaults.
    //
    // v1 scope notes (deliberate, documented in the design doc):
    // - The engine writes 1:1 today, so IsStrongPosition is always true there.
    //   Since ISS-127 fix (a) (ruling D70, 2026-07-31), 1:1 callers set
    //   CandidateContext.IsFirstSpecies and the grammar refuses EVERY license
    //   there — first species has no rhythmic differentiation, so no device is
    //   expressible and every vertical must be consonant. The device vocabulary
    //   below serves the florid callers, and bites fully as florid rhythm grows.
    // - Passing/neighbor/cambiata/anticipation identity is only knowable at the
    //   EXIT from the dissonance, so those licenses are charged one onset later,
    //   when the exit reveals which device it was.
    // - "Preparation ≥ strike duration" (Jeppesen) needs durations the context
    //   does not carry yet; v1's SuspensionPreparation requires the preparation
    //   to be CONSONANT. [SUPERSEDED 2026-08-02: the duration form is BUILT —
    //   dissonance-duration charges a strike longer than its preparation, and
    //   suspension-chains charges consecutive dissonant onsets. Both read the
    //   florid grammar fields (SubdivisionCount, the two durations) that only
    //   the joint engine's per-voice grids supply, so every older caller is
    //   byte-identical by construction.]
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// One weighted charge the treatment grammar wants applied: the rule id to
    /// scale it by, the base penalty before the slider, and the human "why".
    /// </summary>
    public readonly record struct TreatmentCharge(string RuleId, double BasePenalty, string Detail);

    /// <summary>Which parts of the treatment analysis run (ISS-136) — see
    /// <see cref="GrammarParser.AnalyzeCharges"/>.</summary>
    public enum TreatmentAnalysisScope
    {
        /// <summary>Parts A, B and C — every existing caller.</summary>
        Full,
        /// <summary>Part B alone: the strike's own entry legality (the pair
        /// gate's sustained-tone reconstruction).</summary>
        EntryTreatment,
        /// <summary>Part A alone: the exit owed by a previous dissonance
        /// (C29.2). Used for co-attack pairs above the lowest tone: their
        /// STRIKES stay the sonority judge's domain (C9-12/16), but a pair
        /// whose previous onsets were dissonant still owes its exit judgment.
        /// A consonant previous pair charges nothing under this scope.</summary>
        ExitTreatment,
    }

    /// <summary>Ruling C153 first amendment (2026-11-22): which of the three
    /// rules of the weak minim (the bar's middle) a style's weights name. A
    /// caller holding the weights sets them on the <see cref="CandidateContext"/>
    /// (<see cref="GrammarParser.WeakMinimRulesOf"/>); None, the default, leaves
    /// the grammar exactly as it was.</summary>
    [Flags]
    public enum WeakMinimRules
    {
        None = 0,
        /// <summary><see cref="ModalRuleKeys.ConsonantFourth"/>.</summary>
        ConsonantFourth = 1,
        /// <summary><see cref="ModalRuleKeys.PassingCrotchetOnWeakMinim"/>.</summary>
        PassingCrotchet = 2,
        /// <summary><see cref="ModalRuleKeys.AscendingPassingMinim"/>.</summary>
        AscendingPassingMinim = 4,
    }

    /// <summary>
    /// The GrammarParser: the class of an interval is the style's interval
    /// table's (the SOUND of an interval is the table's to say; its legality is
    /// the grammar's); the parsing lives in <see cref="AnalyzeCharges"/>, which
    /// <see cref="ModalRuleset"/> consults when this method is the configured one.
    /// The parser names no interval's class itself: the table is a value it is
    /// given (ruling C149, 2026-11-20). The medieval table admits the fourth
    /// (ruling 2026-07-08, FLORID_ORGANUM_CALLER_DESIGN §3.3), and the same
    /// grammar then never finds a 4-3 suspension.
    /// </summary>
    public sealed class GrammarParser : IDissonanceMethod
    {
        public const string Id = "grammar-parser";

        public GrammarParser(IntervalTable table) =>
            Table = table ?? throw new ArgumentNullException(nameof(table));

        /// <summary>The style's interval table this parser reads.</summary>
        public IntervalTable Table { get; }

        public string MethodId => Id;
        public string Name => "GrammarParser";

        /// <summary>The class of a bare interval by the style's table.</summary>
        private ConsonanceClass ClassifySonority(int semitones) => Table.Classify(semitones);

        public ConsonanceClass Classify(in CandidateContext context) =>
            ClassifySonority(Math.Abs(context.CandidatePitch - context.CfPitch));

        /// <summary>The style's table applied to a bare interval — public so
        /// interval-pair rules (e.g. limit-parallel-imperfects) can classify a
        /// PREVIOUS vertical by the same table that classifies the current one,
        /// keeping every rule on one consonance vocabulary.</summary>
        public ConsonanceClass ClassifyVertical(int semitones) => ClassifySonority(semitones);

        // Base costs before the slider scales them. Licenses are cheap where the
        // style grants the device freely (suspensions are the crown of the
        // style), dearer where the license is narrow (anticipation).
        private const double SuspensionUseCost = 0.05;
        private const double PassingUseCost = 0.05;
        private const double NeighborUseCost = 0.1;
        private const double CambiataUseCost = 0.2;
        private const double AnticipationUseCost = 0.5;
        // C29.1 (2026-08-07): the anticipation license fires only in the corpus
        // device's own shape — the dissonant tone a crotchet at most, approached
        // by descending step. Longer or ascending repetition-exits are
        // unfinished passing motion wearing the wrong name (the seed-12345
        // audit: an ascending-entered MINIM tritone exited by repetition,
        // bought as an anticipation for 0.5).
        private const long AnticipationMaxChronons =
            (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
        // The escape figure (2026-08-03, the historical-rules-corpus audit,
        // II.13.C "other diminutions"): dearer than passing by the corpus's own
        // instruction; the per-profile price lives in the style bags
        // (Palestrina near-banned, the medieval melisma freer). [DESIGNER].
        private const double EscapeUseCost = 0.4;

        // ── Ruling C153 first amendment (2026-11-22): the rules of the weak minim ──
        // THE WEIGHT OF EACH OF THE THREE ROWS IS A SHARE, NOT A PRICE: the
        // percentage of weak minims at which the device is NOT offered (the
        // consonant fourth, the descending passing crotchet) or at which the
        // ascending passing minim is refused. 0 = at every place, 100 = at none.
        // Measured 2026-11-22 before this form was taken: as a price the
        // dearest slider (a base just under the violation class, 90 on the
        // ranking's scale) left the consonant fourth at three times his rate
        // and the ascending minim untouched, the search's other prices being
        // larger; and a price below the violation class cannot go higher (C115
        // met the same wall and refused its two devices outright). A share
        // reaches any rate, and reads the same whatever the other prices are.
        // The caller, which knows the place, says where a device is withheld
        // (CandidateContext.WeakMinimWithheld / PrevWeakMinimWithheld).
        //
        // The consonant fourth's and the passing crotchet's licences carry a
        // nominal base only (a hundredth of a violation at the dearest slider),
        // so the row's weight is not felt a second time as a price.
        private const double ConsonantFourthUseCost = 0.0001;
        private const double PassingCrotchetOnWeakMinimCost = 0.0001;
        private const long MinimChronons = (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2);
        private const long CrotchetChronons = (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
        /// <summary>The crotchet place of the weak minim in its semibreve.</summary>
        public const int WeakMinimPlace = 2;

        /// <summary>The rules of the weak minim a weight bag names (and does
        /// not refuse outright): style-valued rows, in force only on an explicit
        /// value.</summary>
        public static WeakMinimRules WeakMinimRulesOf(RuleWeights weights)
        {
            var rules = WeakMinimRules.None;
            if (ProbeWeakMinimRulesOff) return rules;
            if (Named(ModalRuleKeys.ConsonantFourth)) rules |= WeakMinimRules.ConsonantFourth;
            if (Named(ModalRuleKeys.PassingCrotchetOnWeakMinim)) rules |= WeakMinimRules.PassingCrotchet;
            if (Named(ModalRuleKeys.AscendingPassingMinim)) rules |= WeakMinimRules.AscendingPassingMinim;
            return rules;
            bool Named(string ruleId) => weights.HasExplicitWeight(ruleId) && !weights.Refuses(ruleId);
        }

        /// <summary>Probe (C153 first amendment's measurement): true = no style
        /// names the rules of the weak minim, so a piece is composed as before
        /// them, for a before-and-after count. False in production.</summary>
        internal static bool ProbeWeakMinimRulesOff;

        /// <summary>The share of weak minims (0 to 1) at which a rule of the weak
        /// minim withholds its device: the row's weight, a percentage.</summary>
        public static double WithheldShare(RuleWeights weights, string ruleId)
            => Math.Clamp(weights.WeightFor(ruleId) / 100.0, 0.0, 1.0);

        /// <summary>The consonant fourth's STRIKE (ruling C153 first
        /// amendment): the style licenses the device; the candidate is struck
        /// on the weak minim a perfect fourth (in any octave) above the partner,
        /// which is the lowest sounding voice and was struck before; the
        /// candidate is reached by step from its voice's previous note, with no
        /// rest between; and its note is longer than a minim, so it sounds
        /// across the next strong minim. The step down it owes is judged at its
        /// exit.</summary>
        public static bool IsConsonantFourthStrike(in CandidateContext ctx)
            => (ctx.WeakMinimRules & WeakMinimRules.ConsonantFourth) != 0
               && (ctx.WeakMinimWithheld & WeakMinimRules.ConsonantFourth) == 0
               && ctx.StrikePlace == WeakMinimPlace
               && ctx.PartnerHeld && ctx.PartnerIsLowest
               // The lowest voice holds on past the strong minim, so the fourth
               // is still a fourth there — the suspension the figure is (C99:
               // "held dissonant across the strong one"). Found 2026-11-22:
               // without this the pieces the app composes wrote the entry over a
               // lowest voice that moved at the line, 1.3 per 1,000 notes, and
               // the reading grammar found a consonant fourth in almost none.
               && ctx.PartnerHoldsPastTheLine
               && ctx.CandidatePitch > ctx.CfPitch && (ctx.CandidatePitch - ctx.CfPitch) % 12 == 5
               // Longer than a minim, or tied over the line: in the search a tied
               // note reads only to its given note's end while the next given
               // note is undecided (found 2026-11-22: composing as the app
               // composes, no consonant fourth was written until this was read).
               && (ctx.CandidateTiedOver || (ctx.CandidateDurationChronons is long length && length > MinimChronons))
               && ctx.PrevIsContiguous && ctx.PrevFreePitch is int from
               && Math.Abs(ctx.CandidatePitch - from) is 1 or 2;

        /// <summary>The descending passing crotchet's STRIKE on the weak
        /// minim (ruling C153 first amendment): the style licenses it; the
        /// candidate is a crotchet struck on the weak minim against a note the
        /// partner holds, reached by a step DOWN with no rest between. The step
        /// down it owes is judged at its exit, where the licence is charged.</summary>
        public static bool IsPassingCrotchetOnWeakMinimStrike(in CandidateContext ctx)
            => (ctx.WeakMinimRules & WeakMinimRules.PassingCrotchet) != 0
               && (ctx.WeakMinimWithheld & WeakMinimRules.PassingCrotchet) == 0
               && ctx.StrikePlace == WeakMinimPlace
               && ctx.PartnerHeld
               && ctx.CandidateDurationChronons == CrotchetChronons
               && ctx.PrevIsContiguous && ctx.PrevFreePitch is int from
               && from - ctx.CandidatePitch is 1 or 2;

        /// <summary>Probe (the off-the-line strike measurement, 2026-11-04):
        /// multiplies the four ornamental licence bases — passing, neighbour,
        /// cambiata, escape — to see whether the 0–100 sliders can reach the
        /// corpus's figure mix at these bases. 1.0 in production.</summary>
        internal static double ProbeOrnamentLicenceScale = 1.0;

        /// <summary>Probe (C114's fitting): multiplies the cambiata's base
        /// alone, to fit the figure's share to the corpus. 1.0 in production.</summary>
        internal static double ProbeCambiataLicenceScale = 1.0;

        /// <summary>Probe (C114's fitting): multiplies the escape figure's base
        /// alone, to fit the figure's share to the corpus. 1.0 in production.</summary>
        internal static double ProbeEscapeLicenceScale = 1.0;

        /// <summary>Ruling C114 (2026-11-04): the licence a struck dissonance's
        /// EXIT earns, judged on the striker's own motion alone — the branches
        /// part A applies at the striker's next attack, taken out so the engine
        /// can apply them where that attack was never judged: a note held
        /// against a WRITTEN striker whose exit falls at the very moment the
        /// held note changes. <paramref name="entry"/> is the striker's motion
        /// into the dissonance (null = unknown or across a rest),
        /// <paramref name="exit"/> its motion out, <paramref name="strikeChronons"/>
        /// the dissonant note's length (null = unknown). A leap entry is read as
        /// unlicensed here (part A leaves it to the onset's own judgment, which
        /// in the engine's spanned-pair reconstruction refuses it). Null = no
        /// device licenses that exit — an unlicensed dissonance.</summary>
        /// <param name="strikePlace">Ruling C153 first amendment: the crotchet
        /// place (0 to 3) of the dissonant strike in its semibreve; −1 = not
        /// given, and the rules of the weak minim are not read.</param>
        /// <param name="weakMinimRules">Which of those rules the style names.</param>
        /// <param name="weakMinimWithheld">Which of them withhold their device
        /// at the strike's place (the rule's weight is that share of places).</param>
        public static TreatmentCharge? ExitLicence(int? entry, int exit, long? strikeChronons,
            bool bottomRegister, MelodicProfile? style,
            int strikePlace = -1, WeakMinimRules weakMinimRules = WeakMinimRules.None,
            WeakMinimRules weakMinimWithheld = WeakMinimRules.None)
        {
            double scale = (bottomRegister && style is not null ? style.BassOrnamentCostScale : 1.0)
                           * ProbeOrnamentLicenceScale;
            bool entryKnown = entry is not null;
            bool enteredByStep = entry is int e && Math.Abs(e) is 1 or 2;
            if (entryKnown && !enteredByStep) return null;
            // Ruling C153 first amendment: a dissonance struck on the weak minim.
            if (strikePlace == WeakMinimPlace && strikeChronons is long weakLength)
            {
                // A crotchet there is licensed only as the descending passing
                // note, and not at the places where the rule withholds it.
                if ((weakMinimRules & WeakMinimRules.PassingCrotchet) != 0 && weakLength == CrotchetChronons)
                    return entry is -1 or -2 && exit is -1 or -2
                           && (weakMinimWithheld & WeakMinimRules.PassingCrotchet) == 0
                        ? new TreatmentCharge(ModalRuleKeys.PassingCrotchetOnWeakMinim, PassingCrotchetOnWeakMinimCost * scale,
                            "descending passing crotchet on the weak minim")
                        : null;
                // A passing minim there that goes up has no licence at the
                // places where its rule refuses it; elsewhere it is the passing
                // tone it always was.
                if ((weakMinimRules & WeakMinimRules.AscendingPassingMinim) != 0 && weakLength == MinimChronons
                    && entry is 1 or 2 && exit is 1 or 2
                    && (weakMinimWithheld & WeakMinimRules.AscendingPassingMinim) != 0)
                    return null;
            }
            if (exit == 0)
            {
                bool descending = !entryKnown || entry < 0;
                bool shortEnough = strikeChronons is not long len || len <= AnticipationMaxChronons;
                return descending && shortEnough
                    ? new TreatmentCharge(ModalRuleKeys.Anticipation, AnticipationUseCost,
                        "anticipation (dissonance held into its consonance)")
                    : null;
            }
            if (enteredByStep && entry < 0 && exit is -3 or -4)
                return new TreatmentCharge(ModalRuleKeys.Cambiata, CambiataUseCost * scale * ProbeCambiataLicenceScale,
                    "cambiata (third down from a stepwise dissonance)");
            if (Math.Abs(exit) is 1 or 2)
            {
                if (entry is int e2 && exit == -e2 && UpperNeighbourRefused(e2, strikeChronons)) return null;
                // Probe: the same refusal on this side alone — a voice written LATER may not
                // hold a note that turns an earlier voice's step up and back into a
                // dissonant upper neighbour. The later voice takes another pitch.
                if (ProbeLowerNeighbourExitRefused && (!ProbeLowerNeighbourExitFourthOnly || JudgedStrikePlace == 3) && entry is int e4 && e4 < 0 && exit == -e4
                    && (strikeChronons is not long l4 || l4 <= (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2)))
                    return null;
                if (ProbeUpperNeighbourExitRefused && entry is int e3 && e3 > 0 && exit == -e3
                    && (strikeChronons is not long l3 || l3 <= (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2)))
                    return null;
                if (entry is int e2b && exit == -e2b)
                    return new TreatmentCharge(ModalRuleKeys.NeighborTone, NeighborUseCost * scale,
                        "neighbor tone (stepwise return to origin)");
                if (entryKnown && Math.Sign(exit) != Math.Sign(entry!.Value))
                    return new TreatmentCharge(ModalRuleKeys.EscapeTone, EscapeUseCost * scale * ProbeEscapeLicenceScale,
                        "escape figure (stepwise exit against the entry's direction)");
                return new TreatmentCharge(ModalRuleKeys.PassingTone, PassingUseCost * scale,
                    "passing tone (stepwise through)");
            }
            return null;
        }
        /// <summary>Probe (2026-11-15, his "deltas ... held within 10%"; test program only):
        /// true = a dissonant note of a minim or less, stepped UP into and stepped back
        /// down from (the upper neighbour), has no licence. Palestrina's dissonant
        /// crotchets are upper neighbours 0.5% of the time and his dissonant minims
        /// 1.6%; ours were one in five. Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeUpperNeighbourRefused;

        /// <summary>Probe: see ExitLicence. Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeUpperNeighbourExitRefused;
        /// <summary>Probe: the same for the lower neighbour — a later voice may not hold a
        /// note that makes an earlier voice's step down and back dissonant.</summary>
        [ThreadStatic] internal static bool ProbeLowerNeighbourExitRefused;
        /// <summary>Probe: the lower-neighbour bar applies only where the crotchet stands on the fourth crotchet.</summary>
        [ThreadStatic] internal static bool ProbeLowerNeighbourExitFourthOnly;
        /// <summary>Set by the engine: the crotchet place (0 to 3) of the written strike being judged; -1 unknown.</summary>
        [ThreadStatic] internal static int JudgedStrikePlace;

        /// <summary>Set by the engine while it judges a note already written against a
        /// tone a later voice would hold. Per thread.</summary>
        [ThreadStatic] internal static bool JudgingWrittenStriker;

        private static bool UpperNeighbourRefused(int entry, long? dissonantChronons)
            => ((ProbeUpperNeighbourRefused || (ProbeUpperNeighbourExitRefused && JudgingWrittenStriker)) && entry > 0
                || (ProbeLowerNeighbourExitRefused && (!ProbeLowerNeighbourExitFourthOnly || JudgedStrikePlace == 3) && JudgingWrittenStriker && entry < 0))
               && (dissonantChronons is not long len
                   || len <= (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2));

        private const double ViolationCost = 1.0;
        // A second dissonant onset in a row in one voice (2026-08-02, the
        // Jeppesen condition wiring). Soft, not a violation: the descending
        // double-passing fill is genuine Palestrina, so the chain is priced,
        // not banned — but at ten times the passing license, so the search
        // stops treating stepwise dissonance runs as the cheapest music
        // available. [DESIGNER] value.
        private const double ChainLinkCost = 0.5;
        // Struck dissonance on the weak minim (ruling C25.5, 2026-08-06): the
        // measured corpus's near-empty cell — 7% of struck dissonance. Priced
        // below the violation class (never a categorical refusal, his
        // explicit choice); the row's slider carries the style's severity.
        // [DESIGNER-FROM-CORPUS] base.
        private const double WeakMinimStrikeCost = 0.5;

        /// <summary>Adds a charge whose detail is interpolated: with
        /// <paramref name="details"/> false the handler reports itself disabled and
        /// the compiler skips the interpolation, so the text is never built; with
        /// it true the text is built exactly as a string argument would be.</summary>
        private static void AddCharge(List<TreatmentCharge> charges, bool details, string ruleId, double penalty,
            [System.Runtime.CompilerServices.InterpolatedStringHandlerArgument("details")] ref ChargeDetail detail)
            => charges.Add(new TreatmentCharge(ruleId, penalty, detail.ToStringAndClear()));

        /// <summary>The interpolated-string handler behind <see cref="AddCharge"/> (2026-11-04).</summary>
        [System.Runtime.CompilerServices.InterpolatedStringHandler]
        private ref struct ChargeDetail
        {
            private System.Runtime.CompilerServices.DefaultInterpolatedStringHandler _inner;
            private readonly bool _enabled;

            public ChargeDetail(int literalLength, int formattedCount, bool details, out bool isEnabled)
            {
                _enabled = isEnabled = details;
                _inner = details ? new(literalLength, formattedCount) : default;
            }

            public void AppendLiteral(string s) => _inner.AppendLiteral(s);
            public void AppendFormatted(string? value) => _inner.AppendFormatted(value);
            public void AppendFormatted<T>(T value) => _inner.AppendFormatted(value);
            public void AppendFormatted<T>(T value, string? format) => _inner.AppendFormatted(value, format);
            public void AppendFormatted<T>(T value, int alignment, string? format = null)
                => _inner.AppendFormatted(value, alignment, format);
            public string ToStringAndClear() => _enabled ? _inner.ToStringAndClear() : "";
        }

        /// <summary>
        /// The full treatment analysis for one candidate placement: charges for
        /// the devices it uses, the obligations it discharges (or violates) from
        /// a previous dissonance, and the master unlicensed-dissonance rule for
        /// everything the vocabulary does not cover. Pure; caller applies weights.
        /// Instance method so a variant's sonority table governs which verticals
        /// count as dissonant in the first place.
        /// <para><paramref name="scope"/> (ISS-136, 2026-08-07) limits which
        /// parts run, for the joint engine's struck-against-sustained pair
        /// gate, which reconstructs the judgment of a voice placed EARLIER
        /// against a tone placed later. <see cref="TreatmentAnalysisScope.EntryTreatment"/>
        /// runs part B alone — the strike's own entry legality, the ruled
        /// defect's shape (a bass syncope entering a struck second by leap
        /// from a rest). Full (the default) is the whole analysis,
        /// byte-identical for every existing caller. Wider reconstructions
        /// were measured 2026-08-07 and strangled the four-voice paraphrase
        /// (full analysis, or part A at co-onset columns: 0 of the 4 measured
        /// solving seeds; part B at sustained columns alone: 2) — the scope
        /// is the measured working boundary, not a doctrine claim; the
        /// unenforced remainder is recorded at the gate.</para>
        /// </summary>
        public IReadOnlyList<TreatmentCharge> AnalyzeCharges(
            in CandidateContext ctx,
            TreatmentAnalysisScope scope = TreatmentAnalysisScope.Full)
            => AnalyzeCharges(in ctx, new List<TreatmentCharge>(), details: true, scope);

        /// <summary>The same analysis into <paramref name="charges"/>, cleared first
        /// and returned, so a caller judging many candidates reuses one list. With
        /// <paramref name="details"/> false each charge's detail text is left empty
        /// and never built (2026-11-04: the joint engine's ranking and its pair gate
        /// read only the rule and the penalty, and the text was being built for
        /// every candidate pitch against every partner). With details true the
        /// charges are byte-identical to the list-returning form's.</summary>
        public List<TreatmentCharge> AnalyzeCharges(
            in CandidateContext ctx, List<TreatmentCharge> charges, bool details,
            TreatmentAnalysisScope scope = TreatmentAnalysisScope.Full)
        {
            charges.Clear();

            int interval = Math.Abs(ctx.CandidatePitch - ctx.CfPitch);
            bool curDissonant = ClassifySonority(interval) == ConsonanceClass.Dissonance;

            // ── A. Obligations left by a PREVIOUS dissonance ──────────────────
            // First species carries no exit obligations: a dissonant vertical was
            // already billed unlicensed at its own onset (part B below), and no
            // device vocabulary exists for the exit to identify — billing the
            // exit too would charge the same vertical twice (ISS-127 fix (a)).
            if (scope != TreatmentAnalysisScope.EntryTreatment
                && !ctx.IsFirstSpecies
                && ctx.PrevCfPitch is int prevCf && ctx.PrevFreePitch is int prevFree)
            {
                int prevInterval = Math.Abs(prevFree - prevCf);
                bool prevDissonant = ClassifySonority(prevInterval) == ConsonanceClass.Dissonance;

                if (prevDissonant)
                {
                    // C26: a "held" preparation across a rest is no
                    // preparation — silence breaks the line.
                    bool prevWasHeld = ctx.PrevPrevIsContiguous
                        && ctx.PrevPrevFreePitch is int pp && pp == prevFree;
                    int exit = ctx.CandidatePitch - prevFree; // signed exit motion

                    if (prevWasHeld)
                    {
                        // Previous onset was a suspension STRIKE: it owes a
                        // stepwise DOWNWARD resolution now.
                        if (exit == 0)
                            charges.Add(new TreatmentCharge(ModalRuleKeys.ResolutionImmediacy, ViolationCost,
                                "suspension resolution delayed (dissonance still held)"));
                        else if (exit > 0 || exit < -2)
                            AddCharge(charges, details, ModalRuleKeys.ResolutionDownByStep, ViolationCost,
                                $"suspension resolved by {DescribeMotion(exit)}, not down by step");
                        // exit of -1/-2: the classic resolution — no charge.
                    }
                    else
                    {
                        // Previous dissonance was entered in motion; the exit
                        // reveals which device it was, and its license is charged here.
                        int entry = ctx.PrevPrevFreePitch is int p2 ? prevFree - p2 : 0;
                        bool entryKnown = ctx.PrevPrevFreePitch is int;
                        // C26: an entry across a rest is not stepwise — it was
                        // billed unlicensed at its own onset (part B), so it
                        // takes the known-leap branch here and charges nothing.
                        bool enteredByStep = entryKnown && ctx.PrevPrevIsContiguous
                                             && Math.Abs(entry) is 1 or 2;
                        int exitAbs = Math.Abs(exit);
                        // Bass ornament scarcity (C25 Phase 2, corpus §4: the
                        // bottom voice carries 2.4 ornamental dissonances per
                        // 100 notes against the upper voices' ~7.4). A style
                        // carrying a MelodicProfile scales the ornamental
                        // license costs — passing, neighbor, cambiata, escape
                        // — for the texture's bottom-register voice; without a
                        // profile the scale is 1 and nothing changes.
                        double ornamentScale =
                            (ctx.FreeIsBottomRegister && ctx.MelodicStyle is MelodicProfile bassStyle
                                ? bassStyle.BassOrnamentCostScale : 1.0) * ProbeOrnamentLicenceScale;

                        // ── Ruling C153 first amendment: the rules of the weak minim ──
                        bool prevOnWeakMinim = ctx.PrevStrikePlace == WeakMinimPlace;
                        if (prevOnWeakMinim && (ctx.WeakMinimRules & WeakMinimRules.ConsonantFourth) != 0
                            && (ctx.PrevWeakMinimWithheld & WeakMinimRules.ConsonantFourth) == 0
                            && enteredByStep && prevFree > prevCf && (prevFree - prevCf) % 12 == 5
                            && ctx.PrevOwnDurationChronons is long fourthLength && fourthLength > MinimChronons)
                        {
                            // The previous note was a consonant fourth, its licence
                            // charged at its strike: it owes the step down, and
                            // the step down is charged nothing more.
                            if (exit is not (-1 or -2))
                                AddCharge(charges, details, ModalRuleKeys.ResolutionDownByStep, ViolationCost,
                                    $"consonant fourth left by {DescribeMotion(exit)}, not down by step");
                        }
                        else if (prevOnWeakMinim && (ctx.WeakMinimRules & WeakMinimRules.PassingCrotchet) != 0
                                 && ctx.PrevOwnDurationChronons == CrotchetChronons)
                        {
                            // A dissonant crotchet on the weak minim is the
                            // descending passing note or nothing — and nothing at
                            // the places where the rule withholds the device.
                            if (enteredByStep && entry < 0 && exit is -1 or -2
                                && (ctx.PrevWeakMinimWithheld & WeakMinimRules.PassingCrotchet) == 0)
                                charges.Add(new TreatmentCharge(ModalRuleKeys.PassingCrotchetOnWeakMinim,
                                    PassingCrotchetOnWeakMinimCost * ornamentScale,
                                    "descending passing crotchet on the weak minim"));
                            else
                                charges.Add(new TreatmentCharge(ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                                    "dissonant crotchet on the weak minim that is not a licensed descending passing note"));
                        }
                        else if (entryKnown && !enteredByStep)
                        {
                            // A LEAP entry was already billed unlicensed at its
                            // own onset (part B, weak-position leap entry).
                            // Classifying its exit as a cheap license would
                            // misprice the figure, and billing it unlicensed
                            // again would charge the same vertical twice
                            // (2026-08-03, the historical-rules-corpus audit) —
                            // so a known leap entry charges nothing here.
                        }
                        else if (exit == 0 && !curDissonant)
                        {
                            // Held into a consonance: the anticipation device —
                            // in the corpus's own shape only (C29.1): approached
                            // by DESCENDING step, the dissonant tone a crotchet
                            // at most. Outside that shape the repetition is an
                            // unlicensed exit. Unknown entry or duration keeps
                            // the benefit of the doubt, as elsewhere here.
                            bool descending = !entryKnown || entry < 0;
                            bool shortEnough = ctx.PrevOwnDurationChronons is not long prevLen
                                               || prevLen <= AnticipationMaxChronons;
                            if (descending && shortEnough)
                                charges.Add(new TreatmentCharge(ModalRuleKeys.Anticipation, AnticipationUseCost,
                                    "anticipation (dissonance held into its consonance)"));
                            else
                                charges.Add(new TreatmentCharge(ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                                    "dissonance left by repetition outside the anticipation's shape (ascending entry or longer than a crotchet) — no device licenses that exit"));
                        }
                        else if (enteredByStep && entry < 0 && exit is -3 or -4)
                        {
                            // Step down into the dissonance, leap a third down out:
                            // the cambiata figure's signature moment.
                            charges.Add(new TreatmentCharge(ModalRuleKeys.Cambiata,
                                CambiataUseCost * ornamentScale * ProbeCambiataLicenceScale,
                                "cambiata (third down from a stepwise dissonance)"));
                        }
                        else if (exitAbs is 1 or 2)
                        {
                            // The corpus's passing tone continues BY STEP IN THE
                            // SAME DIRECTION as its entry (II.13.C); a stepwise
                            // direction change that is not a return to origin is
                            // the ESCAPE figure, licensed separately and dearer.
                            // An unknown entry (the voice's second onset) keeps
                            // the passing benefit of the doubt, as before.
                            if (ctx.PrevPrevFreePitch is int upperOrigin && ctx.CandidatePitch == upperOrigin
                                && UpperNeighbourRefused(entry, ctx.PrevOwnDurationChronons))
                                charges.Add(new TreatmentCharge(ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                                    "upper neighbour (a step up into a dissonance, a step back down)"));
                            else if (ctx.PrevPrevFreePitch is int origin && ctx.CandidatePitch == origin)
                                charges.Add(new TreatmentCharge(ModalRuleKeys.NeighborTone,
                                    NeighborUseCost * ornamentScale,
                                    "neighbor tone (stepwise return to origin)"));
                            else if (entryKnown && Math.Sign(exit) != Math.Sign(entry))
                                charges.Add(new TreatmentCharge(ModalRuleKeys.EscapeTone,
                                    EscapeUseCost * ornamentScale * ProbeEscapeLicenceScale,
                                    "escape figure (stepwise exit against the entry's direction)"));
                            else if (prevOnWeakMinim
                                     && (ctx.WeakMinimRules & WeakMinimRules.AscendingPassingMinim) != 0
                                     && (ctx.PrevWeakMinimWithheld & WeakMinimRules.AscendingPassingMinim) != 0
                                     && ctx.PrevOwnDurationChronons == MinimChronons
                                     && entryKnown && entry > 0 && exit > 0)
                                // C153 first amendment: a passing minim on the weak
                                // minim that goes up has no licence at the places
                                // where its rule refuses it (the row's weight is that
                                // share of places); elsewhere it is a passing tone.
                                charges.Add(new TreatmentCharge(ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                                    "passing minim on the weak minim going up, refused at this place by the style's rule"));
                            else
                                charges.Add(new TreatmentCharge(ModalRuleKeys.PassingTone,
                                    PassingUseCost * ornamentScale,
                                    "passing tone (stepwise through)"));
                        }
                        else
                        {
                            AddCharge(charges, details, ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                                $"dissonance left by {DescribeMotion(exit)} — no device licenses that exit");
                        }
                    }
                }
            }

            // ── B. The CURRENT candidate's dissonance ─────────────────────────
            // A boundary dissonance is unlicensable: an opening has no
            // preparation, and a strike on the last onset has no onset left to
            // resolve into. Begin/end-perfect alone grades every non-perfect
            // arrival alike (a tritone costs the same as a third), so the master
            // rule bills the dissonance on top; consonances stay solely under
            // begin/end-perfect (no double-billing).
            // ExitTreatment scope (C29.2) skips the strike judgment: the pair's
            // current co-attack is the sonority judge's domain.
            bool strikeJudged = curDissonant && scope != TreatmentAnalysisScope.ExitTreatment;
            if (strikeJudged && (ctx.IsFirst || ctx.IsLast))
            {
                charges.Add(new TreatmentCharge(ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                    ctx.IsFirst
                        ? "dissonant opening — no device licenses an unprepared boundary dissonance"
                        : "dissonant phrase close — a suspension here could never resolve"));
            }
            else if (strikeJudged && ctx.IsFirstSpecies)
            {
                // First species: every vertical must be consonant (Fux). The
                // suspension needs rhythmic differentiation to prepare and
                // resolve; a held pitch re-struck dissonant in 1:1 is just a
                // dissonant vertical, so no license is for sale here at any
                // price (ISS-127 fix (a), ruling D70).
                AddCharge(charges, details, ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                    $"first-species dissonance ({interval} semitones) — every 1:1 vertical must be consonant");
            }
            else if (strikeJudged)
            {
                // C26: a restruck pitch AFTER A REST prepares no suspension —
                // the syncope is one sustained line, and silence breaks it.
                bool held = ctx.PrevIsContiguous
                    && ctx.PrevFreePitch is int pf && pf == ctx.CandidatePitch;

                // The weak-minim cell (ruling C25.5): a dissonance STRUCK at
                // the mid-given-note minim position — where the corpus strikes
                // almost none (dissonance is struck off the minim grid, or
                // held into a strong minim; the weak minim is the empty cell).
                // Charged on top of whatever the device analysis below says.
                // ModalRuleset forwards this charge only when the bag names
                // the row (the ExplicitlyValuedOnly discipline), so every bag
                // predating it is byte-identical.
                // ── Ruling C153 first amendment: the devices of the weak minim ──
                // A strike that is the consonant fourth is charged its licence
                // here; one that is the descending passing crotchet is judged
                // at its exit, where its licence is charged. Neither pays the
                // weak-minim strike's price nor is read as an unprepared
                // strike: each is the grammar's own account of the dissonance.
                bool weakMinimDevice = false;
                if (IsConsonantFourthStrike(in ctx))
                {
                    charges.Add(new TreatmentCharge(ModalRuleKeys.ConsonantFourth, ConsonantFourthUseCost,
                        "consonant fourth (a fourth above the held lowest voice, struck on the weak minim and held across the strong one)"));
                    weakMinimDevice = true;
                }
                else if (!held && IsPassingCrotchetOnWeakMinimStrike(in ctx))
                    weakMinimDevice = true;

                if (!weakMinimDevice && IsMidGivenNoteAttack(in ctx))
                    charges.Add(new TreatmentCharge(ModalRuleKeys.WeakBeatStruckDissonance,
                        WeakMinimStrikeCost,
                        "struck dissonance on the weak minim (mid-given-note position)"));

                if (weakMinimDevice)
                {
                    // Licensed above.
                }
                else if (ctx.IsStrongPosition)
                {
                    if (held && ctx.PrevCfPitch is int pcf)
                    {
                        // A held pitch struck dissonant on the strong position:
                        // the suspension. Subtype by strike interval and side.
                        bool prepConsonant = ClassifySonority(
                            Math.Abs(ctx.PrevFreePitch!.Value - pcf)) != ConsonanceClass.Dissonance;
                        string? subtype = SuspensionSubtype(interval, ctx.FreeIsUpper);

                        if (subtype != null && !ResolutionCanBeConsonant(ctx))
                        {
                            // Next-CF lookahead (ISS-119, ruled 2026-07-26): the
                            // strike's down-by-step resolution (−1 or −2) will be
                            // dissonant against the KNOWN next given note either
                            // way — the license is refused, not sold at 0.05.
                            charges.Add(new TreatmentCharge(ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                                "suspension strike refused — no consonant down-by-step resolution exists against the next given note"));
                        }
                        else if (subtype != null)
                        {
                            AddCharge(charges, details, subtype, SuspensionUseCost,
                                $"suspension strike ({SubtypeName(subtype)})");
                            if (!prepConsonant)
                                charges.Add(new TreatmentCharge(ModalRuleKeys.SuspensionPreparation, ViolationCost,
                                    "suspension prepared by a dissonance"));
                            // Jeppesen's duration form (2026-08-02, florid
                            // fields only): the preparation must be at least as
                            // long as the strike — a quarter may not prepare a
                            // minim's dissonance.
                            if (ctx.CandidateDurationChronons is long strikeLen
                                && ctx.PrevOwnDurationChronons is long prepLen
                                && prepLen < strikeLen)
                                charges.Add(new TreatmentCharge(ModalRuleKeys.DissonanceDuration, ViolationCost,
                                    "suspension strike longer than its preparation"));
                        }
                        else
                        {
                            AddCharge(charges, details, ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                                $"strong-position dissonance ({interval} semitones) outside the suspension vocabulary");
                        }
                    }
                    else if (ctx.PartnerHeldSuspension
                             && HeldSuspensionSubtype(ctx.CfPitch, ctx.CandidatePitch) is string heldSubtype)
                    {
                        // C101: the strike is the PARTNER's held-tone suspension —
                        // the dissonance is the held voice's, licensed by the
                        // caller; the strike carries the suspension's price.
                        AddCharge(charges, details, heldSubtype, SuspensionUseCost,
                            $"strike against a held tone: its suspension ({SubtypeName(heldSubtype)})");
                    }
                    else
                    {
                        charges.Add(new TreatmentCharge(ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                            "unprepared dissonance on a strong position"));
                    }
                }
                else
                {
                    // Weak position: a stepwise entry defers judgment to the exit
                    // (the license is charged at the next onset, when the exit
                    // identifies the device); anything else is unlicensed.
                    // C26 (his ruling, 2026-08-07): the step must be IN MOTION —
                    // a step-sized pitch relation ACROSS A REST is no entry at
                    // all, so a strike after silence is unlicensed regardless.
                    bool stepRelation = ctx.PrevFreePitch is int prev
                                        && Math.Abs(ctx.CandidatePitch - prev) is 1 or 2;
                    bool enteredByStep = ctx.PrevIsContiguous && stepRelation;
                    if (!enteredByStep)
                        charges.Add(new TreatmentCharge(ModalRuleKeys.UnlicensedDissonance, ViolationCost,
                            stepRelation
                                ? "weak-position dissonance struck after a rest — silence breaks the stepwise entry (C26)"
                                : "weak-position dissonance entered by leap"));
                }
            }

            // ── C. Florid chain condition (2026-08-02, the Jeppesen wiring) ───
            // A dissonant onset whose own previous onset was ALSO dissonant
            // against the same reference: the pile-up the style rations. A
            // proper suspension chain never trips this (strike → consonant
            // resolution → strike). The ONE licensed figure — the stepwise
            // DESCENDING fill (consecutive descending passing quarters) — pays
            // a soft price; every other chain is a violation-class charge, so
            // the categorical gate refuses it against the lowest voice.
            // Grid-supplied contexts only — every caller without the florid
            // fields is byte-identical.
            if (scope == TreatmentAnalysisScope.Full
                && curDissonant && !ctx.IsFirstSpecies && ctx.SubdivisionCount is not null
                && ctx.PrevCfPitch is int chainCf && ctx.PrevFreePitch is int chainFree
                && ClassifySonority(Math.Abs(chainFree - chainCf)) == ConsonanceClass.Dissonance)
            {
                bool descendingFill =
                    ctx.CandidatePitch - chainFree is -1 or -2
                    && ctx.PrevPrevFreePitch is int chainOrigin
                    && chainFree - chainOrigin is -1 or -2;
                charges.Add(descendingFill
                    ? new TreatmentCharge(ModalRuleKeys.SuspensionChains, ChainLinkCost,
                        "consecutive dissonant onsets (descending fill)")
                    : new TreatmentCharge(ModalRuleKeys.SuspensionChains, ViolationCost,
                        "consecutive dissonant onsets outside the descending fill"));
            }

            return charges;
        }

        /// <summary>
        /// The resolution lookahead (ISS-119, ruled 2026-07-26): a strike may only
        /// take its license when at least one down-by-step resolution pitch
        /// (candidate −1 or −2 semitones — the down-by-step exits the treatment
        /// grammar accepts) would be
        /// consonant against the next given-voice note. An unknown next note
        /// (<see cref="CandidateContext.NextCfPitch"/> null) grants the license as
        /// before, so callers that cannot look ahead keep the prior behavior.
        /// </summary>
        private bool ResolutionCanBeConsonant(in CandidateContext ctx)
        {
            if (ctx.NextCfPitch is not int nextCf) return true;
            for (int step = 1; step <= 2; step++)
            {
                int resolution = ctx.CandidatePitch - step;
                if (ClassifySonority(Math.Abs(resolution - nextCf)) != ConsonanceClass.Dissonance)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// The suspension-subtype rule id for a strike interval, or null when the
        /// interval is outside the licensed vocabulary. Upper-voice strikes: the
        /// 7th (7-6) and the 4th (4-3); free voice below: the 2nd against the
        /// upper voice (the bass suspension, 2-3).
        /// </summary>
        /// <summary>Whether this candidate's ATTACK sits at the mid-given-note
        /// minim position — the corpus's "weak quarter" (ruling C25.5). Read
        /// from the grid-supplied florid fields: the two-minim shape's second
        /// attack, the four-crotchet shape's third (which the binary
        /// IsStrongPosition flag calls strong — the crotchet-level alternation
        /// — while at the MINIM metric level it is the weak minim), and the
        /// suspension shape's single mid-note strike. Callers without a grid
        /// (1:1, technician, organum) never satisfy it.</summary>
        private static bool IsMidGivenNoteAttack(in CandidateContext ctx) =>
            ctx.SubdivisionCount is int n && ctx.SubdivisionIndex is int i
            && ((n == 2 && i == 1)
                || (n == 4 && i == 2)
                || (n == 1 && i == 0 && !ctx.IsStrongPosition));

        /// <summary>Ruling C101: the suspension vocabulary read from the HELD
        /// voice's side — a held tone made dissonant by another voice's strike:
        /// the same subtypes the strike analysis licenses for a held candidate
        /// (7-6, 4-3, 9-8 with the held tone above; 2-3 with it below), the rule
        /// id, or null outside it.</summary>
        public static string? HeldSuspensionSubtype(int heldPitch, int strikePitch)
            => SuspensionSubtype(Math.Abs(heldPitch - strikePitch), heldPitch > strikePitch);

        private static string? SuspensionSubtype(int interval, bool freeIsUpper)
        {
            int ic = ((interval % 12) + 12) % 12;
            if (freeIsUpper)
            {
                return ic switch
                {
                    10 or 11 => ModalRuleKeys.Suspension76,
                    5 => ModalRuleKeys.Suspension43,
                    // The ninth resolving to the octave (wired 2026-08-03,
                    // rulings C18/C20 — the cadential syncope's third form).
                    2 => ModalRuleKeys.Suspension98,
                    _ => null,
                };
            }
            return ic is 1 or 2 ? ModalRuleKeys.Suspension23 : null;
        }

        private static string SubtypeName(string ruleId) => ruleId switch
        {
            ModalRuleKeys.Suspension76 => "7-6",
            ModalRuleKeys.Suspension43 => "4-3",
            ModalRuleKeys.Suspension98 => "9-8",
            ModalRuleKeys.Suspension23 => "2-3 against the lowest voice",
            _ => ruleId,
        };

        private static string DescribeMotion(int signed) => signed switch
        {
            0 => "holding",
            > 0 and <= 2 => "step up",
            > 2 => $"leap up ({signed})",
            >= -2 => "step down",
            _ => $"leap down ({-signed})",
        };
    }
}

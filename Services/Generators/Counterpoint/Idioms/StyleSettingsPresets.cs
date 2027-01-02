using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The per-style settings presets of DIATONIC_MODALITY_STYLE_SETTINGS.md,
    // integrated 2026-07-27 on the user's order ("integrate that data into the
    // settings and, if necessary, rules ... medieval to Palestrina").
    //
    // This file IS the style-seeded preset data (N2): selecting a style in the
    // studio seeds the refinement drawer with its baseline here, and an agent
    // saved under preset semantics stores only its DEVIATIONS from this data
    // (CounterpointStyleAgentDefinition.UsesStylePresets).
    //
    // Every value is a draft for the user's correction, flagged as the source
    // document flags it:
    //   [TREATISE] — restates a rule a period treatise states categorically.
    //   [DESIGNER] — hand-set default informed by the sources' contrasts.
    //   [CORPUS] — confirmed by the measured Palestrina corpus (ISS-093,
    //     Design, etc/PALESTRINA_CORPUS_HEURISTICS.md) at the stated figure.
    //   [DESIGNER-FROM-CORPUS] — the RATE is corpus-measured; its translation
    //     into a slider cost is a hand-set scale (never claim the cost itself
    //     is measured).
    // The source document's tables (Design, etc/DIATONIC_MODALITY_STYLE_SETTINGS.md
    // §2–§3) remain the review copy; correct values THERE and HERE together.
    //
    // Scope: the medieval-through-Palestrina labels (the user's 2026-07-27
    // order). English Tudor polyphony, Venetian school and Stile antico have
    // researched profiles in the source document but are NOT seeded here —
    // outside the ordered range. Plainchant has no counterpoint profile;
    // Ars subtilior is the standing deliberate skip (ISS-094).
    //
    // ISS-093 boundary: Palestrina is a corner of the triangle; it and Roman
    // school both read BASELINE R — one shared dictionary object (the §6 Q5
    // one-source rule), never forked. The awaited research LANDED 2026-08-06
    // (ruling C25.1): Baseline R now carries the measured Palestrina-corner
    // values, updated IN PLACE per the recorded rule below. Styles derived
    // from Baseline R inherit the retunes wherever they do not override.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// One style's baseline settings: the dissonance method its practice wants
    /// (the SimpleLookup or the GrammarParser), the interval table that method
    /// reads (ruling C149, 2026-11-20: the table is a value of the style),
    /// the rule-weight bag (0–100 slider domain) seeded into the refinement
    /// drawer, default free-voice counts for variable-voice textures, and — for
    /// the florid styles — the florid caller's parameter profile.
    /// </summary>
    public sealed record StyleSettingsPreset(
        string StyleLabel,
        string DissonanceMethodId,
        string IntervalTableId,
        IReadOnlyDictionary<string, double> RuleWeightSettings,
        int? FreeVoicesAbove = null,
        int? FreeVoicesBelow = null,
        FloridProfile? FloridProfile = null,
        // The C25.3 corpus profile blocks (2026-08-06; StyleProfiles.cs) —
        // optional typed records following the FloridProfile pattern. Null =
        // the style states nothing there; consumers keep current behavior.
        MelodicProfile? MelodicProfile = null,
        RhythmProfile? RhythmProfile = null,
        CadenceProfile? CadenceProfile = null,
        SonorityProfile? SonorityProfile = null,
        TextureProfile? TextureProfile = null,
        ImitationProfile? ImitationProfile = null,
        // Ruling C202 (2026-12-24): the ranges of the voices, and the layout of a piece
        // composed from its own plan. Null = Palestrina's (what every style read before).
        VoiceRangeProfile? VoiceRangeProfile = null,
        FormProfile? FormProfile = null,
        // C85 Phase 1a/2a: the quick-motion run profile. Null = the style
        // states nothing and the run ladder stays off.
        RunProfile? RunProfile = null,
        // Ruling C115 (2026-11-04): the licence rule ids this style REFUSES
        // outright — devices whose measured share lies below what any price
        // reaches (a licence's price has a ceiling: the grammar refuses any
        // charge whose base reaches 1.0 before the slider). A property of the
        // preset, never of a shared baseline bag, so a derived preset inherits
        // none. Null = nothing refused.
        IReadOnlySet<string>? RefusedDevices = null,
        // Ruling C210 (2026-12-27): how early organum's added voices follow the chant.
        // Null = the style writes no such organum.
        OrganumProfile? OrganumProfile = null,
        // Ruling C211 (2026-12-28): the style is the chant over a drone, and how the drone is
        // sung. Null = the style is not that.
        DroneProfile? DroneProfile = null)
    {
        /// <summary>Ruling C224 (2027-01-01, one style for every number of voices): the number of
        /// voices whose figures these values hold, where the style has figures for that number;
        /// null in the style's own values, which are read for every other number of voices. Not a
        /// value of the style, and not public, so the Style Library does not list it.</summary>
        internal int? FiguresForVoices { get; init; }
    }

    /// <summary>
    /// The style-preset registry over the diatonic-modality timeline labels.
    /// Keys are the EXACT wheel label strings (DiatonicModalityStyleCatalog);
    /// a test pins that every preset label exists in the catalog.
    /// </summary>
    public static class StyleSettingsPresets
    {
        // Wheel labels (must match DiatonicModalityStyleCatalog literally; the
        // Gombert–Willaert dash is an EN DASH, written escaped so no encoding
        // accident can corrupt it).
        /// <summary>The chant over the mode's final (ruling C211). That it was sung before organum
        /// is contended, and by his order the style says so: in its name, everywhere the name
        /// stands.</summary>
        public const string Drone = "Drone (contended)";
        public const string EarlyOrganum = "Early organum";
        public const string Aquitanian = "Aquitanian polyphony";
        public const string NotreDame = "Notre Dame polyphony";
        public const string ArsAntiqua = "Ars antiqua";
        public const string ArsNova = "Ars nova";
        public const string Trecento = "Trecento polyphony";
        public const string ContenanceAngloise = "Contenance angloise";
        public const string Burgundian = "Burgundian (Du Fay)";
        public const string FrancoFlemishUmbrella = "Franco-Flemish polyphony";
        public const string Ockeghem = "Ockeghem";
        public const string Josquin = "Josquin";
        // The dash is the EN DASH (U+2013), matching the catalog literally; a
        // pin test compares this constant against the catalog label, so any
        // encoding corruption of either file fails the suite immediately.
        public const string GombertWillaert = "Gombert–Willaert";

        /// <summary>The name of a COLLECTION of styles, no style: "The collection name is just a
        /// convenience for the user for locating a particular style" (his words 2026-12-26). It is a
        /// label of the wheel and of the style lists; no preset has it, no agent is saved under it
        /// and nothing is composed in it. The styles found through it are Palestrina, Lassus and
        /// Gesualdo (and Byrd, who has no values yet).</summary>
        public const string LateRenaissancePolyphony = "Late Renaissance polyphony";

        /// <summary>Palestrina: a style with a preset of its own, found in the lists through
        /// <see cref="LateRenaissancePolyphony"/>. An agent written in it is saved under this name
        /// (D599 third amendment, 2026-12-26; under the collection's name until then).</summary>
        public const string Palestrina = "Palestrina";
        public const string RomanSchool = "Roman school";

        /// <summary>Lassus (C155 tenth amendment, 2026-12-22): a style of the category
        /// Late Renaissance polyphony, with a preset of its own. It is no label of the
        /// wheel: it is reached through its category, and an agent written in it is saved
        /// under this name.</summary>
        public const string Lassus = "Lassus";

        /// <summary>Gesualdo (ruling C204, 2026-12-24): a style of the category Late
        /// Renaissance polyphony, with a preset of its own, begun as a copy of Lassus's.
        /// Like Lassus it is no label of the wheel.</summary>
        public const string Gesualdo = "Gesualdo";

        /// <summary>
        /// The preset for a style label, or null when the label carries none
        /// (Plainchant, Ars subtilior, the post-Palestrina labels, unknown).
        /// The Franco-Flemish umbrella label carries no bag of its own: it
        /// resolves to the GENERATION under the given year (source doc §3.11
        /// proposal, provisional pending the user's §6 Q2 answer) —
        /// year ≤ 1484 → Ockeghem, 1485–1519 → Josquin, ≥ 1520 →
        /// Gombert–Willaert; unknown year → Josquin (mid-family) [DESIGNER].
        /// <para>Ruling C155 (2026-11-24, the style library): the preset given
        /// holds the values IN FORCE, the shipped values with the values he
        /// changed in the style library put in their places
        /// (<see cref="Styles.StyleLibrary.Effective(StyleSettingsPreset)"/>).
        /// Where he changed nothing of the style it is the shipped preset itself
        /// (<see cref="ShippedFor"/>).</para>
        /// </summary>
        public static StyleSettingsPreset? For(string? styleLabel, int? styleYear = null)
        {
            var shipped = ShippedFor(styleLabel, styleYear);
            return shipped is null ? null : Styles.StyleLibrary.Current.Effective(shipped);
        }

        /// <summary>The values in force for a passage of <paramref name="voices"/> voices in that
        /// style (ruling C224, 2027-01-01): the style's own, with the figures it holds for that
        /// number of voices in their places.</summary>
        public static StyleSettingsPreset? For(string? styleLabel, int? styleYear, int voices)
        {
            var shipped = ShippedFor(styleLabel, styleYear, voices);
            return shipped is null ? null : Styles.StyleLibrary.Current.Effective(shipped);
        }

        /// <summary>The numbers of voices for which the style of that name holds figures of its
        /// own beside the figure read for every number: five and six in Palestrina's, none in any
        /// other yet. <paramref name="owner"/> is the style that holds the values (Roman school
        /// reads Palestrina's).</summary>
        public static IReadOnlyList<int> VoicesWithFiguresOf(string? owner) =>
            owner == Palestrina ? PalestrinaByNumberOfVoices.Voices : Array.Empty<int>();

        /// <summary>The style's values as the program ships them for a passage of that many
        /// voices: its own preset, or, where the style holds figures for that number, the preset
        /// with those figures in their places. It keeps the style's name.</summary>
        public static StyleSettingsPreset? ShippedFor(string? styleLabel, int? styleYear, int voices)
        {
            var shipped = ShippedFor(styleLabel, styleYear);
            if (shipped is null) return null;
            string owner = shipped.StyleLabel == RomanSchool ? Palestrina : shipped.StyleLabel;
            return FiguresByVoices.Value.TryGetValue((owner, voices), out var figures)
                ? PalestrinaValueReads.Of(figures, "style preset") : shipped;
        }

        // Made on first use: the registry below is built by a static initializer.
        private static readonly Lazy<IReadOnlyDictionary<(string Style, int Voices), StyleSettingsPreset>> FiguresByVoices = new(() =>
            System.Linq.Enumerable.ToDictionary(PalestrinaByNumberOfVoices.Voices,
                voices => (Palestrina, voices),
                voices => PalestrinaByNumberOfVoices.Preset(ByLabel[Palestrina], voices)));

        /// <summary>
        /// The preset as the program ships it, whatever he changed in the style
        /// library: the library's defaults (ruling C155 second amendment, "the
        /// ones that are shipped are the default values").
        /// </summary>
        public static StyleSettingsPreset? ShippedFor(string? styleLabel, int? styleYear = null)
        {
            if (styleLabel is null) return null;
            if (string.Equals(styleLabel, FrancoFlemishUmbrella, StringComparison.Ordinal))
            {
                return styleYear switch
                {
                    <= 1484 => ByLabel[Ockeghem],
                    >= 1520 => ByLabel[GombertWillaert],
                    _ => ByLabel[Josquin],
                };
            }
            if (!ByLabel.TryGetValue(styleLabel, out var preset)) return null;
            return styleLabel is Palestrina or RomanSchool
                ? PalestrinaValueReads.Of(preset, "style preset") : preset;
        }

        // ── Baseline M — "medieval florid" (source doc §2, judge medieval).
        // Suspension syntax is anachronistic before the 14th century, stepwise
        // ornamental dissonance cheap, the perfect-consonance frame hard.
        private static readonly IReadOnlyDictionary<string, double> BaselineM =
            new Dictionary<string, double>(StringComparer.Ordinal)
            {
                [ModalRuleKeys.PassingTone] = 10,            // [TREATISE] florid vocabulary
                [ModalRuleKeys.NeighborTone] = 15,           // [DESIGNER]
                [ModalRuleKeys.EscapeTone] = 25,             // [DESIGNER] ornamental freedom (corpus II.2.2: no 16th-c. categories here)
                [ModalRuleKeys.CloseOnFinal] = 70,           // [DESIGNER] C14.2: the occursus converges on the final here too
                [ModalRuleKeys.CadenceSemitoneArrival] = 40, // [DESIGNER] C18.2 companion: the medieval close often carries the semitone too
                [ModalRuleKeys.CrossRelation] = 30,          // [DESIGNER] C16/C18.4: the earlier styles tolerate more false relation
                [ModalRuleKeys.Suspension76] = 85,           // [TREATISE] not yet a device
                [ModalRuleKeys.Suspension43] = 85,           // [TREATISE] (cannot fire under the medieval table anyway)
                [ModalRuleKeys.Suspension23] = 85,           // [TREATISE]
                [ModalRuleKeys.Suspension98] = 85,           // [DESIGNER] C18/C20: not yet a device here either
                [ModalRuleKeys.Cambiata] = 70,               // [DESIGNER] the codified figure is later
                [ModalRuleKeys.Anticipation] = 40,           // [DESIGNER]
                [ModalRuleKeys.UnlicensedDissonance] = 65,   // [DESIGNER] freer surface than Palestrina
                [ModalRuleKeys.SuspensionPreparation] = 40,  // [DESIGNER] moot while suspensions priced out
                [ModalRuleKeys.ResolutionDownByStep] = 45,   // [DESIGNER] direction not yet doctrinal
                [ModalRuleKeys.ResolutionImmediacy] = 50,    // [DESIGNER]
                [ModalRuleKeys.NoParallelFifths] = 30,       // [TREATISE] parallel perfects are the older aesthetic
                [ModalRuleKeys.NoParallelOctaves] = 50,      // [DESIGNER]
                [ModalRuleKeys.PreferContraryMotion] = 30,   // [DESIGNER]
                [ModalRuleKeys.BeginPerfect] = 95,           // [TREATISE]
                [ModalRuleKeys.EndPerfect] = 95,             // [TREATISE]
                [ModalRuleKeys.StepwiseCadenceApproach] = 70, // [DESIGNER]
                [ModalRuleKeys.ModeMembership] = 90,         // [TREATISE]
                // consonant-downbeat: superseded by the treatment grammar.
                // max-leap / no-melodic-tritone / spacing-limit: engine defaults.
            };

        // ── Baseline R — "Renaissance strict" (source doc §2, judge
        // treatment-grammar; the Jeppesen reading of Palestrina). This IS the
        // ISS-093 Palestrina-corner data: the awaited corpus research landed
        // 2026-08-06 (PALESTRINA_CORPUS_HEURISTICS.md; 35,448 notes, 5 masses
        // + Sicut cervus) and ruling C25.1 updated the rows below IN PLACE.
        // The tail rows (stepwise-preference on) were the document's "once
        // wired" values: stepwise-preference, leap-recovery, avoid-harmonic-
        // tritone and mi-contra-fa are wired now (2026-07-27); single-climax,
        // no-outlined-dissonance, dissonance-density and suspension-chains ride
        // along INERT until their machinery exists (florid caller parameters /
        // melodic history / phrase aggregation) — their corpus target figures
        // are noted so the wiring day starts from measurements.
        private static readonly IReadOnlyDictionary<string, double> BaselineR =
            new Dictionary<string, double>(StringComparer.Ordinal)
            {
                [ModalRuleKeys.PassingTone] = 10,            // [CORPUS] the commonest ornamental figure: 1,790 events
                [ModalRuleKeys.NeighborTone] = 20,           // [CORPUS] ordinary but scarcer than passing: 408 events
                [ModalRuleKeys.Suspension76] = 10,           // [CORPUS] the workhorse clausula: 277 of 490 suspension cadences
                [ModalRuleKeys.Suspension43] = 10,           // [CORPUS] 93 of 490 (the bassizans form)
                [ModalRuleKeys.Suspension23] = 15,           // [CORPUS] 120 of 490
                [ModalRuleKeys.Suspension98] = 15,           // [DESIGNER] C18/C20: the 9-8 syncope; the corpus does not count it apart
                [ModalRuleKeys.Cambiata] = 60,               // [DESIGNER-FROM-CORPUS] C25.1 (was 25): 42 events corpus-wide — rare in the late style; the classroom figure overstates it
                [ModalRuleKeys.Anticipation] = 85,           // [DESIGNER-FROM-CORPUS] C25.1 (was 40): 25 events corpus-wide, and held arrivals are near-absent
                [ModalRuleKeys.EscapeTone] = 85,             // [CORPUS] 58 events corpus-wide — Jeppesen's near-ban confirmed (corpus II.13.C)
                [ModalRuleKeys.UnlicensedDissonance] = 95,   // [TREATISE] the master claim of the style
                [ModalRuleKeys.SuspensionPreparation] = 90,  // [TREATISE] preparation ≥ strike duration
                [ModalRuleKeys.ResolutionDownByStep] = 90,   // [CORPUS] the suspension regime: strong-minim strike, one minim, down by step (93.5%)
                [ModalRuleKeys.ResolutionImmediacy] = 85,    // [TREATISE]
                [ModalRuleKeys.NoParallelFifths] = 100,      // [CORPUS] 3 events in 22,140 both-moved motions — effectively absolute
                [ModalRuleKeys.NoParallelOctaves] = 100,     // [CORPUS] 3 events in 22,140 (unison doubling counted apart as a texture device)
                [ModalRuleKeys.PreferContraryMotion] = 60,   // [DESIGNER] corpus: contrary is 55.4% of both-moved motion
                [ModalRuleKeys.BeginPerfect] = 80,           // [TREATISE]
                [ModalRuleKeys.EndPerfect] = 95,             // [TREATISE]
                [ModalRuleKeys.StepwiseCadenceApproach] = 85, // [CORPUS] phrase-final approach by step 62.7%, repetition 9.1%
                [ModalRuleKeys.ModeMembership] = 90,         // [TREATISE]
                [ModalRuleKeys.StepwisePreference] = 70,     // [CORPUS] upper voices ~65% step (the bass exception is a Phase-2 per-role channel, not this row)
                [ModalRuleKeys.LeapRecovery] = 80,           // [DESIGNER-FROM-CORPUS] C25.1 (was 90): opposite-direction recovery measured 78% — the P-corner 0.90 was the estimate, 0.78 is the measurement
                [ModalRuleKeys.AvoidHarmonicTritone] = 70,   // [CORPUS] tritone against the bass = 6.8% of dissonant time only
                [ModalRuleKeys.MiContraFa] = 70,             // [DESIGNER]
                [ModalRuleKeys.HiddenPerfects] = 60,         // [DESIGNER] corpus II.13.A.6 [T/R]: approach exposed perfects by contrary/oblique; upper-voice step allowed
                [ModalRuleKeys.CloseOnFinal] = 85,           // [DESIGNER] C14.2: the phrase closes on the final (bottom voice) or its fifth; the CadencePlanner steers, this row is the backstop
                [ModalRuleKeys.CadenceSemitoneArrival] = 50, // [DESIGNER] C18.2 companion; corpus: semitone rise at 76% of suspension cadences — the CadencePlanner steers it
                [ModalRuleKeys.CrossRelation] = 85,          // [DESIGNER-FROM-CORPUS] C25.1 (was 70): non-cadential chromaticism essentially absent from the corpus
                [ModalRuleKeys.WeakBeatStruckDissonance] = 90, // [DESIGNER-FROM-CORPUS] C25.5: the corpus's near-empty cell (7% of struck dissonance) — priced near the top, never a refusal, his explicit choice
                [ModalRuleKeys.IntervalByValue] = 100,       // [DESIGNER-FROM-CORPUS] C53 (§16.5/§16.8): fusa leaps a measured near-zero (49 in 624,804, one ornamental figure) — the admission rule at full weight
                [ModalRuleKeys.SuccessiveLeapLimit] = 80,    // [DESIGNER-FROM-CORPUS] C53 (§16.7): per-value rate, 13× gradient fusa→semibreve
                ["single-climax"] = 70,                      // [DESIGNER] inert; corpus targets when wired: peak unique 58%, EARLY (median position 0.28), left by step 77%
                ["no-outlined-dissonance"] = 80,             // [DESIGNER] inert: needs melodic turn history
                ["dissonance-density"] = 70,                 // [DESIGNER] inert; corpus targets when wired: ornaments per 100 notes — upper voices ~7.4, bass 2.4
                ["suspension-chains"] = 40,                  // [DESIGNER] inert: needs florid rhythm
            };

        // ── The Palestrina bag (ruling C153 first amendment, 2026-11-22):
        // Baseline R with the three rules of the weak minim, each measured on
        // the corpus (ParallelFourthNinthProbe's table "on the bar's start or
        // middle: place, length, reached, left"). The one bag object of the two
        // Palestrina presets, Palestrina and Roman school; the presets
        // derived from Baseline R do not carry the three rows.
        private static readonly IReadOnlyDictionary<string, double> PalestrinaBag =
            Derive(BaselineR,
                (ModalRuleKeys.ConsonantFourth, 0),             // [CORPUS-FITTED] the share of weak minims, in percent, where the device is not offered: none; the pieces the app composes write it below his rate (1.26 per 1,000 notes in four voices) even so
                (ModalRuleKeys.PassingCrotchetOnWeakMinim, 0),  // [CORPUS-FITTED] the share where it is not offered: none; offered everywhere the app writes it at about his rate (2.49 per 1,000 notes over the held lowest voice)
                (ModalRuleKeys.AscendingPassingMinim, 60));     // [CORPUS-FITTED] the share where it is refused; his going up 0.23 per 1,000 against 0.99 going down

        /// <summary>Baseline copy with the named rows overridden (the source
        /// document states every profile as deltas from a baseline).</summary>
        private static IReadOnlyDictionary<string, double> Derive(
            IReadOnlyDictionary<string, double> baseline,
            params (string RuleId, double Value)[] deltas)
        {
            var bag = new Dictionary<string, double>(baseline, StringComparer.Ordinal);
            foreach (var (ruleId, value) in deltas) bag[ruleId] = value;
            return bag;
        }

        private static readonly IReadOnlyDictionary<string, StyleSettingsPreset> ByLabel = Build();

        private static IReadOnlyDictionary<string, StyleSettingsPreset> Build()
        {
            var presets = new Dictionary<string, StyleSettingsPreset>(StringComparer.Ordinal);
            void Add(StyleSettingsPreset p) => presets[p.StyleLabel] = p;

            // §3.1a Drone (contended): the chant over the mode's final, sung by DroneWriter
            // (ruling C211). No interval over a drone is judged and nothing is searched for,
            // so the style has no rule weights, and its interval table is read by nothing.
            Add(new StyleSettingsPreset(Drone,
                GrammarParser.Id, IntervalTables.Enchiriadis.Id,
                new Dictionary<string, double>(StringComparer.Ordinal),
                FreeVoicesAbove: 0, FreeVoicesBelow: 1,
                DroneProfile: new DroneProfile(DroneSounding.Held)));   // [DESIGNER] one long note, the plainest reading of a drone on the final

            // §3.2 Early organum: the vox organalis BELOW the chant [TREATISE], written
            // by EarlyOrganumWriter as Musica enchiriadis teaches it (ruling C210,
            // 2026-12-27): a perfect fifth below every note, strictly parallel (ruling C213,
            // 2026-12-28); at the fourth, with the boundary tone and the meeting in unison.
            // The table and the weights below are read only when the agent's manner is
            // Fux, which goes before the organum.
            Add(new StyleSettingsPreset(EarlyOrganum,
                GrammarParser.Id, IntervalTables.Enchiriadis.Id,
                Derive(BaselineM,
                    (ModalRuleKeys.Suspension76, 95), (ModalRuleKeys.Suspension43, 95),
                    (ModalRuleKeys.Suspension23, 95),
                    (ModalRuleKeys.PassingTone, 50),     // ornamental dissonance minimal in the written sources
                    (ModalRuleKeys.UnlicensedDissonance, 90),
                    (ModalRuleKeys.NoParallelFifths, 0),
                    // Composite organum doubles either voice at the octave
                    // (audit §2.1 [T], the one correction affecting generative
                    // output) — parallel octaves ARE the doubled texture.
                    (ModalRuleKeys.NoParallelOctaves, 0)),
                FreeVoicesAbove: 0, FreeVoicesBelow: 1,
                OrganumProfile: new OrganumProfile(OrganumInterval.Fifth)));   // [TREATISE] chapter 15: the fifth alone can be kept throughout

            // §3.3 Aquitanian polyphony — the style the global florid draft was
            // written from: Baseline M with the parallel-perfect rows FREED
            // (2026-08-03, the historical-rules-corpus audit): the corpus rules
            // a ban on consecutive fifths/octaves a later norm that falsifies
            // the early profiles (II.1 "do not encode"; II.2 imposes none), and
            // the baseline's 30/50 in the raw slider economy was an effective
            // ban at exactly the historically-parallel moments (span changes).
            Add(new StyleSettingsPreset(Aquitanian,
                GrammarParser.Id, IntervalTables.Medieval.Id,
                Derive(BaselineM,
                    (ModalRuleKeys.NoParallelFifths, 0),
                    (ModalRuleKeys.NoParallelOctaves, 0)),
                FreeVoicesAbove: 1, FreeVoicesBelow: 0,
                FloridProfile: new FloridProfile()));   // identical to FloridProfile.Default, deliberately

            // §3.4 Notre Dame polyphony: upper-voice pairs move in parallel
            // perfects freely [TREATISE, the repertory]; organum purum denser
            // than Aquitanian — interior 3–5 [DESIGNER]. The rhythmic modes
            // (N8a) remain the future differentiator.
            Add(new StyleSettingsPreset(NotreDame,
                GrammarParser.Id, IntervalTables.Medieval.Id,
                // Parallel perfects FREED 2026-08-03 (was fifths 20): this row's
                // own comment said "freely [TREATISE, the repertory]", but 20 in
                // the raw slider economy still out-priced every license — the
                // same scale mismatch C11 measured. 0 is the stated intent.
                Derive(BaselineM,
                    (ModalRuleKeys.NoParallelFifths, 0),
                    (ModalRuleKeys.NoParallelOctaves, 0),
                    (ModalRuleKeys.PreferContraryMotion, 25)),
                FreeVoicesAbove: 1, FreeVoicesBelow: 0,
                FloridProfile: new FloridProfile(OpeningDensity: 3, PeakDensity: 5)));

            // §3.5 Ars antiqua: the Franconian table (N1) — sixths discords
            // [TREATISE, Franco c. 1280]; Petronian surfaces busy. Mensural
            // rhythm (N8b) gates the real generator; this is the 1:1 preset.
            Add(new StyleSettingsPreset(ArsAntiqua,
                GrammarParser.Id, IntervalTables.Franconian.Id,
                Derive(BaselineM,
                    (ModalRuleKeys.Suspension76, 90), (ModalRuleKeys.Suspension43, 90),
                    (ModalRuleKeys.Suspension23, 90),
                    (ModalRuleKeys.UnlicensedDissonance, 70),
                    (ModalRuleKeys.NoParallelFifths, 40)),
                FreeVoicesAbove: 2, FreeVoicesBelow: 0));

            // §3.6 Ars nova: the contextual fourth — dissonant against the
            // lowest voice, consonant above [TREATISE trend]. At this engine's
            // three-class resolution that IS the Renaissance classification
            // plus the C9-12 pair-role structure, so the base treatment grammar
            // is the honest judge; syncopated dissonance entering the language.
            // Isorhythm/mensuration (N8b/N8c) and the contratenor's shared
            // register (N6) stay future.
            Add(new StyleSettingsPreset(ArsNova,
                GrammarParser.Id, IntervalTables.Renaissance.Id,
                Derive(BaselineM,
                    (ModalRuleKeys.Suspension76, 60), (ModalRuleKeys.Suspension43, 60),
                    (ModalRuleKeys.Suspension23, 60),
                    (ModalRuleKeys.ResolutionDownByStep, 70),
                    (ModalRuleKeys.UnlicensedDissonance, 75),
                    (ModalRuleKeys.PreferContraryMotion, 45)),
                FreeVoicesAbove: 2, FreeVoicesBelow: 0));

            // §3.8 Trecento: parallel-imperfect chains idiomatic (the row is
            // wired now — 5 keeps them nearly free); the under-third (Landini)
            // cadence needs the N3 escape-tone license, unbuilt. Stays 1:1
            // pending the user's §6 Q3 answer on joining FloridStylePolicy.
            Add(new StyleSettingsPreset(Trecento,
                GrammarParser.Id, IntervalTables.Medieval.Id,
                Derive(BaselineM,
                    (ModalRuleKeys.LimitParallelImperfects, 5),
                    (ModalRuleKeys.Suspension76, 70), (ModalRuleKeys.Suspension43, 70),
                    (ModalRuleKeys.Suspension23, 70),
                    (ModalRuleKeys.UnlicensedDissonance, 70),
                    // The under-third (Landini) cadence's decorated descent is
                    // the escape shape; the row prices its dissonant form
                    // cheaply here (the cadence FORM machinery stays N3,
                    // unbuilt). [DESIGNER]
                    (ModalRuleKeys.EscapeTone, 20)),
                FreeVoicesAbove: 1, FreeVoicesBelow: 0));

            // §3.9 Contenance angloise: dissonance SCARCITY is the Dunstaple
            // sound [DESIGNER]; every license ≥ 40 except passing-tone 30;
            // 6-3 chains idiomatic (limit row 0 = free). The panconsonant table
            // collapses to the Renaissance classification at three classes; the
            // chained-sixths texture itself is the N10 fauxbourdon transform.
            Add(new StyleSettingsPreset(ContenanceAngloise,
                GrammarParser.Id, IntervalTables.Renaissance.Id,
                Derive(BaselineR,
                    (ModalRuleKeys.UnlicensedDissonance, 98),
                    (ModalRuleKeys.PassingTone, 30),
                    (ModalRuleKeys.NeighborTone, 40),
                    (ModalRuleKeys.Suspension76, 40), (ModalRuleKeys.Suspension43, 40),
                    (ModalRuleKeys.Suspension23, 40),
                    (ModalRuleKeys.Cambiata, 40),
                    (ModalRuleKeys.NoParallelFifths, 90),
                    (ModalRuleKeys.LimitParallelImperfects, 0)),
                FreeVoicesAbove: 1, FreeVoicesBelow: 1));

            // §3.10 Burgundian (Du Fay): the 4-3 cadential suspension becomes
            // the cadence's motor [TREATISE]; cadence forms (octave-leap,
            // Landini) and cadential ficta are N3/N4, unbuilt; fauxbourdon is
            // the N10 transform.
            Add(new StyleSettingsPreset(Burgundian,
                GrammarParser.Id, IntervalTables.Renaissance.Id,
                Derive(BaselineR,
                    (ModalRuleKeys.Suspension76, 20),
                    (ModalRuleKeys.Suspension43, 15),   // the freest — the cadence's motor
                    (ModalRuleKeys.Suspension23, 20),
                    (ModalRuleKeys.UnlicensedDissonance, 85),
                    (ModalRuleKeys.Cambiata, 40),
                    (ModalRuleKeys.Anticipation, 30)),
                FreeVoicesAbove: 1, FreeVoicesBelow: 1));

            // §3.12 Ockeghem: long non-arched lines (single-climax LOW — inert
            // until the caller consumes it), cadence evasion and the bass
            // register extension are N3/N6, unbuilt.
            Add(new StyleSettingsPreset(Ockeghem,
                GrammarParser.Id, IntervalTables.Renaissance.Id,
                Derive(BaselineR,
                    (ModalRuleKeys.Suspension76, 20), (ModalRuleKeys.Suspension43, 20),
                    (ModalRuleKeys.Suspension23, 20),
                    (ModalRuleKeys.ResolutionImmediacy, 70),
                    (ModalRuleKeys.UnlicensedDissonance, 85),
                    (ModalRuleKeys.StepwisePreference, 60),
                    ("single-climax", 30),               // [DESIGNER] inert (caller parameter)
                    ("anti-stasis", 30)),                // [DESIGNER] inert (caller parameter)
                FreeVoicesAbove: 2, FreeVoicesBelow: 1));

            // §3.13 Josquin: near-R; the STYLE is gated on the N9 imitation
            // planner (the largest single absence) — this is the honest bag.
            Add(new StyleSettingsPreset(Josquin,
                GrammarParser.Id, IntervalTables.Renaissance.Id,
                Derive(BaselineR,
                    (ModalRuleKeys.UnlicensedDissonance, 90),
                    (ModalRuleKeys.Suspension76, 12), (ModalRuleKeys.Suspension43, 12),
                    (ModalRuleKeys.Suspension23, 12),
                    (ModalRuleKeys.Anticipation, 30)),
                FreeVoicesAbove: 2, FreeVoicesBelow: 1));

            // §3.14 Gombert–Willaert — ISS-094's "pre-Palestrina preset":
            // Baseline R with density fuller; suspension-chains/dissonance-
            // density ride inert until florid rhythm / phrase aggregation.
            Add(new StyleSettingsPreset(GombertWillaert,
                GrammarParser.Id, IntervalTables.Renaissance.Id,
                Derive(BaselineR,
                    (ModalRuleKeys.Suspension76, 10), (ModalRuleKeys.Suspension43, 10),
                    (ModalRuleKeys.Suspension23, 10),
                    ("suspension-chains", 20),           // [DESIGNER] inert
                    ("dissonance-density", 60),          // [DESIGNER] inert
                    (ModalRuleKeys.UnlicensedDissonance, 92)),
                FreeVoicesAbove: 3, FreeVoicesBelow: 1));

            // §3.15 Palestrina — a corner of the ISS-093 triangle; the P corner
            // (= Baseline R) is the default while the triangle is untuned, and
            // since 2026-08-06 (C25.1) Baseline R carries the measured corpus
            // values. §3.16 Roman school — Baseline R verbatim.
            // ONE bag object for both and for Baseline R itself (§6 Q5): the
            // three can never drift apart.
            // Both carry the C25.3 corpus profile blocks — the SAME instances
            // (PalestrinaCorpusProfiles), shared like the bag itself.
            // Ruling C153 first amendment (2026-11-22): the two Palestrina
            // presets carry the three rules of the weak minim, which Baseline R
            // and the presets derived from it do not. They share ONE bag still —
            // PalestrinaBag, Baseline R with exactly those three rows added.
            Add(new StyleSettingsPreset(Palestrina,
                GrammarParser.Id, IntervalTables.Renaissance.Id, PalestrinaBag,
                FreeVoicesAbove: 2, FreeVoicesBelow: 1,     // [DESIGNER] 4-voice standard
                MelodicProfile: PalestrinaCorpusProfiles.Melodic,
                RhythmProfile: PalestrinaCorpusProfiles.Rhythm,
                CadenceProfile: PalestrinaCorpusProfiles.Cadence,
                SonorityProfile: PalestrinaCorpusProfiles.Sonority,
                TextureProfile: PalestrinaCorpusProfiles.Texture,
                ImitationProfile: PalestrinaCorpusProfiles.Imitation,
                VoiceRangeProfile: PalestrinaCorpusProfiles.VoiceRanges,
                FormProfile: PalestrinaCorpusProfiles.Form,
                RunProfile: PalestrinaCorpusProfiles.Run,
                RefusedDevices: PalestrinaRefusedDevices));
            Add(new StyleSettingsPreset(RomanSchool,
                GrammarParser.Id, IntervalTables.Renaissance.Id, PalestrinaBag,
                FreeVoicesAbove: 2, FreeVoicesBelow: 1,     // [DESIGNER]
                MelodicProfile: PalestrinaCorpusProfiles.Melodic,
                RhythmProfile: PalestrinaCorpusProfiles.Rhythm,
                CadenceProfile: PalestrinaCorpusProfiles.Cadence,
                SonorityProfile: PalestrinaCorpusProfiles.Sonority,
                TextureProfile: PalestrinaCorpusProfiles.Texture,
                ImitationProfile: PalestrinaCorpusProfiles.Imitation,
                VoiceRangeProfile: PalestrinaCorpusProfiles.VoiceRanges,
                FormProfile: PalestrinaCorpusProfiles.Form,
                RunProfile: PalestrinaCorpusProfiles.Run,
                RefusedDevices: PalestrinaRefusedDevices));

            // Lassus (C155 tenth amendment, 2026-12-22): every value stated, in objects
            // of his own (LassusProfiles): copies of Palestrina's, with the values
            // fitted to Lassus so far. A value measured on Lassus replaces its copy
            // there or here; Palestrina's stands.
            Add(new StyleSettingsPreset(Lassus,
                GrammarParser.Id, IntervalTables.Renaissance.Id,
                new Dictionary<string, double>(PalestrinaBag, StringComparer.Ordinal),
                FreeVoicesAbove: 2, FreeVoicesBelow: 1,
                MelodicProfile: LassusProfiles.Melodic,
                RhythmProfile: LassusProfiles.Rhythm,
                CadenceProfile: LassusProfiles.Cadence,
                SonorityProfile: LassusProfiles.Sonority,
                TextureProfile: LassusProfiles.Texture,
                ImitationProfile: LassusProfiles.Imitation,
                VoiceRangeProfile: LassusProfiles.VoiceRanges,
                FormProfile: LassusProfiles.Form,
                RunProfile: LassusProfiles.Run,
                RefusedDevices: new HashSet<string>(PalestrinaRefusedDevices, StringComparer.Ordinal)));

            // Gesualdo (ruling C204, 2026-12-24): every value stated, in objects of his
            // own (GesualdoProfiles): copies of Lassus's, with the values fitted to
            // Gesualdo's five-voice madrigals so far. The bag is Palestrina's with one
            // row of his own: a cross relation costs him far less (1.5 in 100 crotchets
            // of his music against Lassus's 0.3 and Palestrina's 0.1).
            Add(new StyleSettingsPreset(Gesualdo,
                GrammarParser.Id, IntervalTables.Renaissance.Id,
                new Dictionary<string, double>(PalestrinaBag, StringComparer.Ordinal)
                {
                    [ModalRuleKeys.CrossRelation] = 25,
                },
                FreeVoicesAbove: 2, FreeVoicesBelow: 1,
                MelodicProfile: GesualdoProfiles.Melodic,
                RhythmProfile: GesualdoProfiles.Rhythm,
                CadenceProfile: GesualdoProfiles.Cadence,
                SonorityProfile: GesualdoProfiles.Sonority,
                TextureProfile: GesualdoProfiles.Texture,
                ImitationProfile: GesualdoProfiles.Imitation,
                VoiceRangeProfile: GesualdoProfiles.VoiceRanges,
                FormProfile: GesualdoProfiles.Form,
                RunProfile: GesualdoProfiles.Run,
                RefusedDevices: new HashSet<string>(PalestrinaRefusedDevices, StringComparer.Ordinal)));

            return presets;
        }

        /// <summary>Ruling C115 (2026-11-04): the devices the two Palestrina
        /// presets (Palestrina, Roman school) REFUSE outright. Fitted
        /// by measurement (CROTCHET_DISSONANCE_FIT_PLAN §3, C3 and C4) against
        /// the four-voice corpus: a licence's price cannot rise past the
        /// grammar's violation threshold, and these devices' measured shares
        /// lie below what the dearest price reaches. A property of the two
        /// presets only — the derived presets keep their prices.</summary>
        public static IReadOnlySet<string> PalestrinaRefusedDevices =>
            // Created on first use, not in a field initializer: the preset
            // registry is built by a static initializer that runs BEFORE a
            // field declared below it would be set, and the presets captured
            // null the first time (measured 2026-11-04: the refusals absent).
            _palestrinaRefusedDevices ??= new HashSet<string>(StringComparer.Ordinal)
            {
                // C3: the repetition exit (the anticipation licence) — 13.6% of our
                // crotchet dissonances against held notes, his 0.4%; refused → 1.3%.
                ModalRuleKeys.Anticipation,
                // C4: the cambiata — 8.5%, his 1.4%; refused → 0.9% (alone, the ban
                // moved the figure into repetitions; with C3 that door is shut).
                ModalRuleKeys.Cambiata,
            };
        private static IReadOnlySet<string>? _palestrinaRefusedDevices;

        /// <summary>The two reference baselines, exposed for tests and for the
        /// one-source pin (Roman school and Palestrina must BE this
        /// object, not copies).</summary>
        public static IReadOnlyDictionary<string, double> ReferenceBaselineM => BaselineM;
        public static IReadOnlyDictionary<string, double> ReferenceBaselineR => BaselineR;
        /// <summary>The one bag of the two Palestrina presets (C153 first
        /// amendment): Baseline R with the three rules of the weak minim.</summary>
        public static IReadOnlyDictionary<string, double> ReferencePalestrinaBag => PalestrinaBag;

        /// <summary>Every label of the wheel that is a style with a preset (umbrella excluded — it
        /// resolves to a generation rather than carrying its own; Palestrina, Lassus and Gesualdo
        /// excluded — they are reached through their category, not labels of the wheel).</summary>
        public static IReadOnlyCollection<string> PresetLabels { get; } =
            new List<string>(System.Linq.Enumerable.Where(ByLabel.Keys, label => label is not
                (Palestrina or Lassus or Gesualdo)));
    }
}

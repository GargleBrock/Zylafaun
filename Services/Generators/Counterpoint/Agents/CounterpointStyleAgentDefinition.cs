using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The counterpoint STYLE AGENT as a first-class object (ISS-088 vision):
    // a named, saved configuration — idiom + dissonance judgment + rule-weight
    // defaults + a texture section — that a library holds and the blackboard
    // later selects and deploys over a span, overriding parameters when the
    // defaults don't suit.
    //
    // Pure data: no UI references, no blackboard references, no file I/O. The
    // texture units are referenced by their stable catalog KEY (a plain string),
    // never by a UI type, so the definition stays engine-side.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// One texture unit in an agent's configured texture section: which texture (by
    /// its stable catalog key, e.g. "organum-a") and its relative share of the
    /// texture section's duration. Shares are relative weights, normalized over the
    /// whole texture section — the same currency the configuration timeline uses. At
    /// call time the caller's duration (and optional per-unit seconds list) resolves
    /// them to real lengths.
    ///
    /// A unit may carry its own parameters set in its parameter dialog
    /// (double-click on the timeline). Null means "not set here — inherit the
    /// agent's value"; the definition's <c>Resolve…For(unit)</c> helpers apply
    /// that fallback. A non-null weight bag REPLACES the agent's bag outright
    /// (no per-key merging), so what the dialog showed is exactly what runs.
    ///
    /// Free-voice counts (ISS-089, DECIDED 2026-07-03): the count authority is
    /// the USER (this dialog value) or the COMPOSITION SYSTEM (a deployment
    /// override) — never the generator's contract; the generator stays sealed
    /// and two-voice, and the blackboard assembles one run per free voice. The
    /// hard ceiling is five voices total — the CF plus up to four free voices
    /// (<see cref="FreeVoiceLimits.TotalFreeMax"/>), split any way across the sides.
    /// Null counts mean the defaults (1 above, 0 below).
    /// </summary>
    public sealed record TextureUnitEntry(
        string TextureKey,
        double Weight,
        string? IdiomId = null,
        string? DissonanceMethodId = null,
        IReadOnlyDictionary<string, double>? RuleWeightValues = null,
        int? FreeVoicesAbove = null,
        int? FreeVoicesBelow = null,
        string? DroneExtent = null,
        int? DronePercent = null,
        int? DroneOctave = null,
        bool? DroneRestsAtStructuralBreaks = null,
        ulong? DroneHeadStartChronons = null,
        ulong? DroneInternalRestChronons = null,
        string? DroneSegmentBreakLevel = null,
        int? DroneSegmentBreakCount = null,
        int? DroneSegmentBreakPercent = null,
        string? DroneSoloBreakLevel = null,
        int? DroneSoloBreakCount = null,
        int? DroneSoloBreakPercent = null,
        ulong? DroneReintroChronons = null,
        double? DroneReintroPercent = null,
        bool? DroneEndWithDrone = null,
        // The Fux species each free voice writes (RULINGS C10-11/13,
        // 2026-08-01): per VOICE, picked in the texture unit detail. Index =
        // stack index − 1 on the voice's side; each element a SpeciesLevel enum
        // name, or null for a voice whose pick was never touched — that voice
        // deploys the style's own assignment (the picker's starting value).
        // Read only under the Fux realization manner. Null list = no voice on
        // that side was ever picked.
        IReadOnlyList<string?>? FuxSpeciesAbove = null,
        IReadOnlyList<string?>? FuxSpeciesBelow = null)
    {
        // DroneRestsAtStructuralBreaks (user, 2026-07-08): a KIND OF CONTINUOUS
        // drone — it holds through ordinary breaths but RESTS during the C.F.'s
        // LONGEST structural rests (rest lengths are assigned by structural
        // level, so the longest class marks the deepest boundaries present).
        // Null/false = the plain continuous drone. This is NOT an intermittency.
        //
        // DroneHeadStartChronons (user, 2026-07-09): the drone enters ALONE and
        // sounds this long BEFORE the chant begins (the chant is displaced by
        // this amount). Null = none — drone and chant start together.
        //
        // DroneInternalRestChronons (user, 2026-07-09): at each structural
        // break the drone releases WITH the chant at the seam, rests exactly
        // this long, then retakes — re-entering before the chant when this is
        // shorter than the chant's own rest. Null = rest the whole gap (retake
        // with the chant).
        //
        // DroneSegment*/DroneSolo* (user, 2026-07-10) — the INTERMITTENT-drone
        // texture only. The intermittent drone alternates drone SEGMENTS
        // (drone sounding) and SOLOS (drone silent). Each is bounded at a
        // structural break of a chosen level (the ISS-073 breathing hierarchy;
        // the BreakLevel* constants below), reached one of two ways:
        //   • COUNT — run through this many breaks of the level, ending at
        //     the last one (…BreakCount; 1 = the first such break);
        //   • PERCENT — end at the level's break NEAREST this percent point,
        //     before or after it, whichever is nearer (…BreakPercent).
        // A non-null …BreakPercent IS the percent-mode flag (the
        // DroneExtent/DronePercent pattern); null percent = count mode with
        // …BreakCount (null count = 1). Null level = the default,
        // BreakLevelPhraseFinal.
        //
        // DroneReintro* (user, 2026-07-10) — the INTERMITTENT texture only.
        // At each drone re-entry after a solo, the drone sounds ALONE this
        // long before the melody resumes; the time is INSERTED at the seam
        // (user ruling 2026-07-10), so the piece and every other voice
        // lengthen by it — the same displacement idea as the DroneIntro.
        // Either a fixed length (…Chronons) or a floating-point percent of
        // the actual rest at the re-entry's structural seam (…Percent; a
        // non-null percent IS the percent-mode flag; values over 100 allowed).
        // Both null = no re-intro (the drone re-enters with the melody).
        //
        // DroneEndWithDrone (user, 2026-07-10) — the INTERMITTENT texture only.
        // Unchecked (null/false): the piece ends however the alternation lands —
        // with or without a drone. Checked: when the alternation would end the
        // piece WITHOUT a drone (the final stretch is a solo), the drone segment
        // that released into that final stretch is instead EXTENDED to the end
        // of the cantus firmus, uninterrupted.
        //
        // TIMING REALIZATION (2026-07-10): IntermittentDronePlanner +
        // MultiVoiceComposer now PERFORM the segment/solo/intro/re-intro
        // timing. Pitch is still the held modal final — the user's
        // re-pitch-to-mode-at-occurrence rule awaits his full definition.

        /// <summary>How many octaves below the modal final's own register the
        /// drone sounds (user, 2026-07-08: place the drone relative to the
        /// melody's tessitura, down to a low organ pedal). 0 = at the final,
        /// inside the chant's register (the sustained-tenor placement); null =
        /// the default (<see cref="DefaultDroneOctave"/>).</summary>
        public const int DefaultDroneOctave = 1;

        /// <summary>Lowest and highest allowed octave offsets for the drone.</summary>
        public const int DroneOctaveMin = 0;
        public const int DroneOctaveMax = 4;

        /// <summary>Drone runs the whole span (the default; stored as null).</summary>
        public const string DroneExtentEntire = "entire";

        /// <summary>Drone sounds for the first phrase only (user, 2026-07-06:
        /// drones always start with or before the music — the open question is
        /// only how far they run; realization consumes this later).</summary>
        public const string DroneExtentFirstPhrase = "first-phrase";

        /// <summary>Drone sounds for <see cref="DronePercent"/> % of the texture
        /// segment's length (user, 2026-07-06).</summary>
        public const string DroneExtentPercent = "percent";

        // The structural break levels an intermittent drone's segments/solos
        // can end on (user, 2026-07-10), deepest first. These mirror the chant
        // breathing hierarchy RestLevel (ISS-073): ChantUnit /
        // PhraseFinalCadence / PhraseMedialCadence / PhraseSubordinate. The
        // strings are pinned — they are the on-disk values.

        /// <summary>Break at a chant-unit boundary (verse end / major stop).</summary>
        public const string BreakLevelChantUnit = "chant-unit";

        /// <summary>Break at a phrase's final cadence — the default level
        /// (stored as null).</summary>
        public const string BreakLevelPhraseFinal = "phrase-final";

        /// <summary>Break at a medial cadence (mediatio comma) mid-phrase.</summary>
        public const string BreakLevelPhraseMedial = "phrase-medial";

        /// <summary>Break at a subordinate pause (light incisio breath /
        /// forced phrase-length break).</summary>
        public const string BreakLevelPhraseSubordinate = "phrase-subordinate";

        /// <summary>The default break count (stored as null): the segment or
        /// solo ends at the FIRST break of its chosen level.</summary>
        public const int DefaultBreakCount = 1;

        /// <summary>The above-count with its default and the five-voice-total cap applied.</summary>
        public int EffectiveFreeVoicesAbove => EffectiveCounts.Above;

        /// <summary>The below-count with its default and the five-voice-total cap applied.</summary>
        public int EffectiveFreeVoicesBelow => EffectiveCounts.Below;

        /// <summary>
        /// Both counts, defaults filled in and the per-side + total caps applied
        /// together. Null counts fall back to the TEXTURE'S OWN nature (a bare
        /// cf-drone is 0 above / 1 below — the drone; 2026-07-08 fix: the generic
        /// 1/0 fallback made drone textures realize as a free voice above), then
        /// to the generic defaults for unknown keys.
        /// </summary>
        private (int Above, int Below) EffectiveCounts
        {
            get
            {
                var nature = TextureNatures.ByTextureKey(TextureKey);
                return FreeVoiceLimits.Clamp(
                    FreeVoicesAbove ?? nature?.NaturalAbove ?? FreeVoiceLimits.DefaultAbove,
                    FreeVoicesBelow ?? nature?.NaturalBelow ?? FreeVoiceLimits.DefaultBelow);
            }
        }
    }

    /// <summary>
    /// The free-voice count bounds (ISS-089 decision, 2026-07-03; total cap
    /// clarified by the user 2026-07-03). Counts are set by the user or the
    /// composition system. The hard ceiling is FIVE VOICES TOTAL: the cantus
    /// firmus plus up to four free voices, split any way across the two sides
    /// (<see cref="TotalFreeMax"/>). A single side may hold all four (4/0), so
    /// the per-side max (<see cref="AbsoluteMax"/>) equals the total. Defaults
    /// match the first two-voice realization.
    /// </summary>
    public static class FreeVoiceLimits
    {
        /// <summary>Most free voices on one side. A side may hold the whole budget.</summary>
        public const int AbsoluteMax = 4;

        /// <summary>Most free voices across both sides — five voices including the
        /// cantus firmus. Any split summing to ≤ 4 is valid (4/0, 0/4, 2/2, 1/3…).</summary>
        public const int TotalFreeMax = 4;

        public const int DefaultAbove = 1;
        public const int DefaultBelow = 0;

        /// <summary>
        /// Applies the count caps together: each side to [0, <see cref="AbsoluteMax"/>],
        /// then the sum to <see cref="TotalFreeMax"/> by trimming the below-count (the
        /// above-count keeps priority). The result always satisfies above + below ≤ 4.
        /// </summary>
        public static (int Above, int Below) Clamp(int above, int below)
        {
            above = Math.Clamp(above, 0, AbsoluteMax);
            below = Math.Clamp(below, 0, AbsoluteMax);
            if (above + below > TotalFreeMax)
                below = TotalFreeMax - above; // above ≤ TotalFreeMax ⇒ below ≥ 0
            return (above, below);
        }
    }

    /// <summary>
    /// A named counterpoint style agent: the configured, parameterized unit the
    /// blackboard picks from the library and deploys. Fully determines an engine
    /// run given (cantus firmus, span, seed).
    ///
    /// The three nullable style-selection members persist what the studio's
    /// Idiom/Style drawer shows (user, 2026-07-08): the BASE idiom combo, the
    /// style combo's label, and the year wheel's position (needed to restore the
    /// style — the combo only lists styles under the reticle year). They are
    /// display/selection state today; relating them to the RULE idiom
    /// (<see cref="IdiomId"/>) is ISS-100.
    /// </summary>
    public sealed record CounterpointStyleAgentDefinition(
        Guid AgentId,
        string Name,
        string IdiomId,
        string DissonanceMethodId,
        // Ruling C149 (2026-11-20): the interval table is a value of the
        // style. The name of the table the agent's dissonance method reads
        // (IntervalTables).
        string IntervalTableId,
        IReadOnlyDictionary<string, double> RuleWeightValues,
        IReadOnlyList<TextureUnitEntry> TextureSection,
        string? BaseIdiomName = null,
        string? StyleLabel = null,
        int? StyleYear = null,
        // The SeamBacktrackingLimit lived here (C9-24/29) until ruling C43's
        // first amendment (2026-08-12) removed the count mechanism entirely.
        // Agent files saved before that date still carry a "SeamCrossings"
        // number; it is not read.
        // Style-preset semantics (2026-07-27 integration order). TRUE: this
        // agent was saved under the style-seeded preset model — its
        // RuleWeightValues are DEVIATIONS from StyleSettingsPresets.For(
        // StyleLabel, StyleYear), and deployment applies the preset's
        // deploy-time effects (per-style florid profile; style free-voice
        // defaults for variable-voice units left unset). NULL/FALSE: the
        // legacy reading — the bag is absolute and no preset effect applies —
        // so every agent and stored audit predating this flag deploys
        // byte-identically forever.
        bool? UsesStylePresets = null,
        // The realization manner (RULINGS C10-5/9/10/11, 2026-08-01): how the
        // free voices realize rhythm against the given voice. Stored as the
        // RealizationManner enum NAME ("Fux" | "StyleApproximation"); null =
        // every agent predating the field = the pre-C10 realization, so old
        // agents and stored audits deploy byte-identically forever. The Fux
        // manner's SPECIES is per voice on each texture unit (C10-13):
        // TextureUnitEntry.FuxSpeciesAbove/Below.
        string? RealizationManner = null,
        // Ruling C67 (2026-08-26): the Cadence & Imitation Plans drawer's
        // values are part of the agent — "they have to be persisted with the
        // agent. They are part of the agent." The whole plan record rides
        // here: cadence options, imitation options, the C24 adherence value,
        // window reach, form points. Null = every agent predating the field =
        // deployment reads the live session record
        // (CounterpointPlanSettings.Current) exactly as before.
        CounterpointPlanSettings.Values? PlanSettings = null,
        // D583 third amendment (2026-12-15): the seed of the last finished
        // audit made before the agent was saved. Loading the agent puts it in
        // the Studio's Seed box. It is a starting value only: a run takes its
        // seed from its request, never from here. Null = no audit had been
        // finished when the agent was saved.
        long? Seed = null,
        // Ruling C218 (2026-12-29): what an agent in the style Early organum or
        // Drone asks for in the place of its style's values. Null = the
        // style's values and the agent's texture; other styles do not read it.
        DroneAndOrganumSettings? DroneAndOrganum = null,
        // Ruling D605 (2026-12-29), AUDAX: this agent may use musical features
        // outside its style. Read so far in Early organum only, where it
        // permits intervals the style does not have.
        bool Audax = false)
    {
        /// <summary>
        /// D583 seventh amendment (2026-12-25, his "Stored values should be used"): on the agent
        /// a generated piece holds (the Apply box's entry "as stored in this piece"), the values
        /// of its style as the piece keeps them, by the Style Library's paths. Whatever such an
        /// agent composes is composed with these in force in the place of the Style Library's
        /// values of the day (<see cref="Services.Composing.StoredStyleValues"/>). Null on every
        /// other agent. Not saved with an agent: the piece's generator record holds them.
        /// </summary>
        public IReadOnlyDictionary<string, string>? StoredStyleValues { get; init; }

        /// <summary>The user's own figures those values name, as the piece holds them (ruling C204 twenty-second amendment). Read only
        /// together with <see cref="StoredStyleValues"/>.</summary>
        public IReadOnlyList<Figures.EnteredFigure>? StoredEnteredFigures { get; init; }

        /// <summary>
        /// A fresh definition with a new identity and today's default modules:
        /// the one built idiom, the default dissonance method reading the default
        /// interval table, and an empty weight bag (every rule at its default
        /// hardness).
        /// </summary>
        public static CounterpointStyleAgentDefinition CreateNew(
            string name, IReadOnlyList<TextureUnitEntry> textureSection) =>
            new(
                AgentId: Guid.NewGuid(),
                Name: name,
                IdiomId: IdiomRulesets.Default.IdiomId,
                DissonanceMethodId: DissonanceMethods.Default.MethodId,
                IntervalTableId: IntervalTables.Default.Id,
                RuleWeightValues: new Dictionary<string, double>(),
                TextureSection: textureSection);

        /// <summary>
        /// The dissonance method this agent names, reading the interval table
        /// this agent names; the default method or table when a name is unknown
        /// (a library written by a newer build stays loadable).
        /// </summary>
        public IDissonanceMethod ResolveDissonanceMethod() =>
            DissonanceMethods.Resolve(DissonanceMethodId, IntervalTableId);

        /// <summary>The interval table this agent's dissonance method reads.</summary>
        public IntervalTable ResolveIntervalTable() =>
            IntervalTables.ById(IntervalTableId) ?? IntervalTables.Default;

        /// <summary>
        /// The idiom this agent names, constructed with the agent's dissonance
        /// method; the default idiom (with that method) when the id is unknown.
        /// </summary>
        public IIdiomRuleset ResolveIdiom()
        {
            var method = ResolveDissonanceMethod();
            return IdiomRulesets.Create(IdiomId, method)
                ?? IdiomRulesets.Create(IdiomRulesets.Default.IdiomId, method)!;
        }

        /// <summary>
        /// The style preset this agent reads its baseline from, or null: only
        /// agents saved under preset semantics (<see cref="UsesStylePresets"/>)
        /// resolve one — a legacy agent never does, whatever its label says.
        /// </summary>
        /// <remarks>Ruling C209 first amendment (2026-12-27): of a style that has values for the
        /// number of voices the agent composes (<see cref="NumberOfVoices"/>), those.</remarks>
        public StyleSettingsPreset? ResolvedStylePreset =>
            UsesStylePresets == true ? StyleSettingsPresets.For(StyleLabel, StyleYear, NumberOfVoices) : null;

        /// <summary>The preset of the style the agent names, whatever the number of voices: the
        /// one that says how many voices the style has where the agent does not.</summary>
        internal StyleSettingsPreset? PresetOfTheNamedStyle =>
            UsesStylePresets == true ? StyleSettingsPresets.For(StyleLabel, StyleYear) : null;

        /// <summary>
        /// How many voices the agent's piece has (ruling C209 first amendment): the voices it
        /// composes and the melody they are composed on, or the voice composed in the melody's
        /// place. A voice that merely stands in the score and is heard is not counted.
        /// </summary>
        public int NumberOfVoices =>
            VoicesGivenByTheSystem
            ?? Services.Composing.CounterpointAgentApplication.GeneratedVoicesOf(this).Count(v => !v.IsCantusVoice) + 1;

        /// <summary>The number of voices where the composition system has set how many are
        /// composed, over the agent's own counts (ISS-089); null otherwise. Not saved with an
        /// agent.</summary>
        internal int? VoicesGivenByTheSystem { get; init; }

        /// <summary>
        /// Ruling C210 (2026-12-27): how the added voices follow the chant, where this agent's
        /// style writes early organum; null for every other style, and where the agent's manner is
        /// Fux, which goes before the style's organum. Read from the style by its name alone,
        /// whatever the number of voices: the number of voices itself asks for the plan in force, and
        /// so for this.
        /// </summary>
        public OrganumProfile? OrganumInForce =>
            RealizationMannerPolicy.ParseManner(RealizationManner) == Counterpoint.RealizationManner.Fux
                ? null
                : PresetOfTheNamedStyle?.OrganumProfile is { } profile && DroneAndOrganum is { } asked
                    ? profile with { Alternation = asked.Alternation }
                    : PresetOfTheNamedStyle?.OrganumProfile;

        /// <summary>Ruling C218: the interval of each added voice of early organum, where the agent names
        /// them; null where the style's interval and the agent's texture say what is sung.</summary>
        public IReadOnlyList<ParallelInterval>? ParallelIntervalsInForce =>
            OrganumInForce is null ? null : DroneAndOrganum?.Intervals;

        /// <summary>
        /// Ruling C211 (2026-12-28): how the drone is sung, where this agent's style is the chant
        /// over a drone; null for every other style, whatever its texture. Read by the style's name
        /// alone, as <see cref="OrganumInForce"/> is and for the same reason. The realization manner
        /// is not asked: there is no voice to compose in it.
        /// </summary>
        public DroneProfile? DroneInForce =>
            PresetOfTheNamedStyle?.DroneProfile is { } profile && DroneAndOrganum is { } asked
                ? profile with { Sounding = asked.Sounding }
                : PresetOfTheNamedStyle?.DroneProfile;

        /// <summary>Rulings C216 and C218: where in the chant the added voices of early organum, or the
        /// style's drone, are heard.</summary>
        public ChoirAlternation AlternationInForce =>
            OrganumInForce?.Alternation ?? (DroneInForce is null ? null : DroneAndOrganum?.Alternation) ?? ChoirAlternation.Throughout;

        /// <summary>Ruling C219: who sings the piece, where an agent in early organum or in the drone's style
        /// says so; null = the chant stands in the octave it was made in.</summary>
        public SungBy? SungByInForce => AddedVoicesFollowTheStylesRule ? DroneAndOrganum?.SungBy : null;

        /// <summary>
        /// Where the piece's drone sounds; null where it has none. The texture's own drone; in the
        /// style that is the chant over a drone (<see cref="DroneInForce"/>) there always is one, a
        /// continuous one where the texture names none.
        /// </summary>
        public DronePlan? DronePlanInForce
        {
            get
            {
                var unit = TextureSection.Count > 0 ? TextureSection[0] : null;
                return (unit is null ? null : TextureNatures.DronePlanFor(unit))
                    ?? (DroneInForce is null ? null : new DronePlan(Intermittent: false, Extent: null, Percent: null));
            }
        }

        /// <summary>True where the style's own rule gives the added voices (early organum, C210; the
        /// drone, C211): the melody always sounds as the chant, and nothing is searched for.</summary>
        public bool AddedVoicesFollowTheStylesRule => OrganumInForce is not null || DroneInForce is not null;

        /// <summary>
        /// The plan settings as deployment reads them: the agent's own, except where the style's own
        /// rule gives the added voices (<see cref="AddedVoicesFollowTheStylesRule"/>), so that the
        /// writing technique and the Soggetto source the agent carries are not read.
        /// </summary>
        public CounterpointPlanSettings.Values? PlanInForce => !AddedVoicesFollowTheStylesRule
            ? PlanSettings
            : (PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault) with
            {
                WritingTechnique = WritingTechnique.ByRhythmFigureFirst,
                SoggettoSource = SoggettoSourceApproach.CantusFirmus,
            };

        /// <summary>
        /// The weight bag as deployment reads it. Legacy agents: the stored bag,
        /// verbatim. Preset agents (<see cref="UsesStylePresets"/>): the style's
        /// baseline bag overlaid by the stored DEVIATIONS — so a corrected
        /// preset value reaches every agent that never deviated from it.
        /// </summary>
        public IReadOnlyDictionary<string, double> ResolvedRuleWeightValues
        {
            get
            {
                var preset = ResolvedStylePreset;
                if (preset is null) return RuleWeightValues;
                var merged = new Dictionary<string, double>(preset.RuleWeightSettings, StringComparer.Ordinal);
                foreach (var kv in RuleWeightValues) merged[kv.Key] = kv.Value;
                return merged;
            }
        }

        /// <summary>The agent's rule-weight bag as the engine's weights
        /// (preset baseline + deviations for preset agents; the stored bag
        /// verbatim for legacy agents).</summary>
        public RuleWeights ResolveRuleWeights() => new(ResolvedRuleWeightValues, ResolvedRefusedDevices);

        /// <summary>Ruling C115: the devices the agent's style preset refuses
        /// outright (<see cref="StyleSettingsPreset.RefusedDevices"/>); null for
        /// a legacy agent or a preset that refuses nothing. The probe override
        /// (<see cref="ProbeRefusedDevices"/>, per thread) replaces it for the
        /// fitting measurements.</summary>
        public IReadOnlySet<string>? ResolvedRefusedDevices =>
            ProbeRefusedDevices ?? ResolvedStylePreset?.RefusedDevices;

        /// <summary>Probe (CROTCHET_DISSONANCE_FIT_PLAN C3/C4): when set, the
        /// refused-device set every preset agent resolves to, in place of its
        /// preset's. Per thread; null in production.</summary>
        [ThreadStatic] internal static IReadOnlySet<string>? ProbeRefusedDevices;

        // ── Per-unit resolution: the unit's own parameters win; null inherits ──

        /// <summary>The dissonance method for one texture unit: its own if set,
        /// else the agent's. Either reads the agent's interval table: the table
        /// is the style's, and a unit names no table of its own.</summary>
        public IDissonanceMethod ResolveDissonanceMethodFor(TextureUnitEntry unit) =>
            DissonanceMethods.Resolve(unit.DissonanceMethodId ?? DissonanceMethodId, IntervalTableId);

        /// <summary>
        /// The idiom for one texture unit (its own if set, else the agent's),
        /// constructed with that unit's resolved dissonance method.
        /// </summary>
        public IIdiomRuleset ResolveIdiomFor(TextureUnitEntry unit)
        {
            var method = ResolveDissonanceMethodFor(unit);
            string idiomId = unit.IdiomId ?? IdiomId;
            return IdiomRulesets.Create(idiomId, method)
                ?? IdiomRulesets.Create(IdiomRulesets.Default.IdiomId, method)!;
        }

        /// <summary>
        /// The weight bag for one texture unit: its own bag if set (replacing the
        /// agent's outright), else the agent's.
        /// </summary>
        public RuleWeights ResolveRuleWeightsFor(TextureUnitEntry unit) =>
            unit.RuleWeightValues is null ? ResolveRuleWeights() : new(unit.RuleWeightValues, ResolvedRefusedDevices);
    }

    /// <summary>
    /// The one place the parameter dialog's edited values become a unit's stored
    /// parameters, normalized so entries stay minimal: slider values equal to the
    /// engine default (<see cref="RuleWeights.DefaultWeight"/>) are omitted (an
    /// absent key already means that value), and an empty bag stores as null
    /// ("nothing set here"). Pure, so the round-trip is unit-testable without UI.
    /// </summary>
    public static class TextureUnitParameterEdit
    {
        public static TextureUnitEntry Apply(
            TextureUnitEntry entry,
            string? idiomId,
            string? dissonanceMethodId,
            IReadOnlyDictionary<string, double> editedWeights,
            int freeVoicesAbove = FreeVoiceLimits.DefaultAbove,
            int freeVoicesBelow = FreeVoiceLimits.DefaultBelow,
            string? droneExtent = null,
            int? dronePercent = null)
        {
            var kept = editedWeights
                .Where(kv => kv.Value != RuleWeights.DefaultWeight)
                .ToDictionary(kv => kv.Key, kv => kv.Value);

            var (above, below) = FreeVoiceLimits.Clamp(freeVoicesAbove, freeVoicesBelow);

            // The default extent (entire span) stores as null; the percent value
            // is kept only when the percent extent is chosen.
            bool isPercent = droneExtent == TextureUnitEntry.DroneExtentPercent;
            string? extent = droneExtent == TextureUnitEntry.DroneExtentEntire ? null : droneExtent;

            return entry with
            {
                IdiomId = idiomId,
                DissonanceMethodId = dissonanceMethodId,
                RuleWeightValues = kept.Count == 0 ? null : kept,
                FreeVoicesAbove = above == FreeVoiceLimits.DefaultAbove ? null : above,
                FreeVoicesBelow = below == FreeVoiceLimits.DefaultBelow ? null : below,
                DroneExtent = extent,
                DronePercent = isPercent && dronePercent is int p ? Math.Clamp(p, 1, 100) : null,
            };
        }
    }
}

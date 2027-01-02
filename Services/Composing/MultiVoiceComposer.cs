using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // Phase 4 — multi-voice realization under the ISS-089 DECISION (2026-07-03):
    // the free-voice count is set by the USER (the texture unit's dialog) or the
    // COMPOSITION SYSTEM (a deployment override), never by the generator's
    // contract. The generator stays sealed and TWO-VOICE; this blackboard-side
    // assembler commissions ONE two-voice run per free voice against the same
    // cantus firmus (Option B), stacks their registers, and reports inter-voice
    // obligation strains via the idiom (rules stay in the idiom; this is only
    // the venue). Hard ceiling: five voices total — the CF plus up to four free
    // voices, split any way across the two sides (above + below ≤ 4).
    //
    // Voice independence: the runs are INDEPENDENT of each other (each solves
    // against the CF alone, in its own register, under its own derived seed).
    // Making each prior voice a given for the next needs a joint-voice-search engine —
    // deliberately NOT built here; the judging pass reports what that discipline
    // would have enforced, so the strains are visible rather than silently
    // accumulated.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One realized free voice: its events, its own phrase division, and placement.</summary>
    public sealed record ComposedVoice(
        string Name,
        bool Above,
        int StackIndex, // 1-based distance from the CF on its side
        IReadOnlyList<VoiceEvent> Events,
        IReadOnlyList<IReadOnlyList<VoiceEvent>> Phrases,
        IReadOnlyList<RuleViolation> Violations);

    /// <summary>
    /// The realized multi-voice piece: the cantus firmus, every composed voice,
    /// the two-sided structure tree, and the inter-voice strains the judging
    /// pass reported.
    /// </summary>
    public sealed record MultiVoicePiece(
        IReadOnlyList<VoiceEvent> CantusFirmus,
        IReadOnlyList<ComposedVoice> Voices,
        ModeContext Mode,
        DeepStructureNode StructureTree,
        IReadOnlyList<InterVoiceStrain> InterVoiceStrains,
        // Ruling C32 Phase B (2026-08-09): the measured body saturation of
        // this piece against its own figure vocabulary — the Phase B gate's
        // number, attached so callers (the gate sweep, the studio) read the
        // SAME measurement the Inspector line reports. Null for non-florid
        // paths and pieces composed without a vocabulary.
        Zylafaun.Services.Generators.Counterpoint.Figures.BodySaturationReport? FigureSaturation = null,
        // D124.2 (Stage C): the ORIGINAL pre-normalization cantus-firmus
        // tones the C12 normalizer captured — the piece's frozen source
        // layer, which the assembler embeds on the composition and every
        // per-note provenance index points into. Null when the cantus was
        // not a normalized chant (no distinct source exists).
        IReadOnlyList<CantusSourceTone>? CantusSource = null,
        // D141: the piece's frozen theme table — the figure vocabulary in
        // admission order, one row per piece of thematic material, so a
        // member note's 16-bit figure index IS its theme's row index. The
        // assembler embeds it on the composition. Null for non-florid
        // paths and pieces composed without a vocabulary.
        IReadOnlyList<ThemeTableEntry>? ThemeTable = null,
        // Ruling C124 (2026-11-08, the amanuensis writes in stretches): where
        // the free voices STOP when the search wrote only a stretch for the
        // user's approval — the start of the first given note not written;
        // null = the whole piece. The voices carry no notes from there on.
        long? WrittenUntilChronons = null,
        // C124: the free voices with their rhythm figures, what a continuation
        // after the user's approval keeps (null when they could not be
        // emitted), and the relief step the run stood on (its seam plans
        // dropped or not), which the continuation keeps.
        IReadOnlyList<Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.KeptVoice?>? KeptVoices = null,
        bool SeamPlansDropped = false,
        // Ruling C124 fourth amendment (2026-11-08): the notes the user changed by
        // hand (and the cantus tones changed at the user's word), each judged by the
        // style's rules in the piece as it now stands. Null = none changed.
        IReadOnlyList<Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.UserNoteVerdict>? UserNoteVerdicts = null,
        // Ruling C147 (2026-11-20): what the last chord holds that the style's rules
        // for it refuse (a minor third, another tone, or a major third in a voice the
        // plan did not give it), in words; null = nothing. Only a piece written once
        // more with one of those rules lifted can carry one.
        string? LastChordLapse = null)
    {
        /// <summary>Total technique strains across all voices' engine runs.</summary>
        public int TotalRunViolations => Voices.Sum(v => v.Violations.Count);
    }

    /// <summary>Composes N free voices against one cantus firmus (Option B assembly).</summary>
    public static class MultiVoiceComposer
    {
        /// <summary>
        /// Compose <paramref name="aboveCount"/> voices above and
        /// <paramref name="belowCount"/> below the CF. The counts are capped
        /// together at five voices total (the CF plus up to four free voices,
        /// above + below ≤ 4); zero of both is treated as the two-voice default,
        /// one above. Voice 1 above reproduces the single-voice pipeline exactly
        /// (same seed derivation), so the two-voice case is unchanged.
        /// </summary>
        /// <param name="dronePlan">Non-null when the texture carries a DRONE
        /// (TextureNatures.DronePlanFor): the first below voice is then realized
        /// as a pedal — placed on the modal final, never composed through the
        /// technician (the pedal exemption, ISS-103) — instead of being solved.</param>
        /// <param name="sonorityAnalyzer">Ruling C9-15: a specific harmonic
        /// analyzer for the whole-sonority arbiter; null = the system's
        /// Default analyzer asset.</param>
        /// <param name="floridProfile">Per-style florid caller parameters
        /// (StyleSettingsPresets, N7): density curve, tolerance, climax range.
        /// Null = <see cref="FloridProfile.Default"/> — every pre-preset path
        /// unchanged. Ignored unless <paramref name="species"/> is Florid.</param>
        /// <param name="traceRecorder">Search Replay: records the joint-voice-search
        /// engine's search when non-null (pure observation — results are
        /// identical either way). Only the joint-voice-search path records; the
        /// Option B single-voice and florid paths are outside Search Replay v1.</param>
        public static MultiVoicePiece Compose(
            MelodyAsset cfAsset,
            long baseSeed,
            int aboveCount,
            int belowCount,
            IIdiomRuleset? idiom = null,
            RuleWeights? weights = null,
            SpeciesLevel species = SpeciesLevel.OneToOne,
            DronePlan? dronePlan = null,
            DissonanceProfile? sonorityAnalyzer = null,
            FloridProfile? floridProfile = null,
            // C25 Phase 2 (2026-08-06): the style's corpus profile blocks.
            // The melodic profile prices the bass's separate interval budget
            // and ornament scarcity (handed through the engine request to
            // every CandidateContext); the rhythm profile scales the deepest
            // below voice's syncope draw. Null = no profile — every caller
            // and every style without one is byte-identical.
            MelodicProfile? melodicProfile = null,
            RhythmProfile? rhythmProfile = null,
            // C85 Phase 2a: the style's quick-motion run profile — activates
            // the run ladder in the style shape chooser. Null = ladder off;
            // every caller and style without one is byte-identical.
            RunProfile? runProfile = null,
            // Ruling D109 (2026-08-06): the sonority profile's metric-class
            // ceiling scales gate the engine's stable-ceiling refusal by the
            // attack's metric position. Null = the flat ceiling.
            SonorityProfile? sonorityProfile = null,
            // Ruling C143 (2026-11-19): the style's cadence profile — how the
            // piece ends: the last point's close on the final, and the share of
            // last sonorities that hold a major third in the piece's mode. Null =
            // no profile; every caller and style without one composes as before.
            CadenceProfile? cadenceProfile = null,
            // Ruling C201 (2026-12-23): the style's imitation profile, read for the share of
            // pieces that open in two pairs. Null, or a share of 0 = none.
            // Ruling C202: and for the figures its points of imitation are planned from.
            ImitationProfile? imitationProfile = null,
            // Ruling C202 (2026-12-24): the ranges of the voices in the style, and how a piece
            // composed from its own plan is laid out. Null = Palestrina's, which every style
            // without a profile of its own reads, as before the ruling.
            VoiceRangeProfile? voiceRangeProfile = null,
            FormProfile? formProfile = null,
            // Ruling C156 fourth amendment (2026-11-25): the style's texture profile,
            // whose switch "Chordal blocks planned" turns the experimental chordal
            // blocks on. Null, or the switch off = no blocks; composes as before.
            TextureProfile? textureProfile = null,
            SearchTraceRecorder? traceRecorder = null,
            // The realization manner's resolved plan (RULINGS C10-5/10/11,
            // stage 5 of the D61 build): when non-null, the free voices write
            // its species — per-voice rhythm grids through the joint engine —
            // instead of the legacy realization. Null (every caller predating
            // the manner, and every agent whose manner resolves to none) keeps
            // the paths below byte-identical.
            RealizationPlan? realization = null,
            // Ruling C43 (2026-08-12): the run's wall-clock allotment — when
            // spent, the owner is asked for more, and a declined grant ends
            // the run as a TimeAllotmentDeclined dead end. Null = ungoverned
            // (tests, sweeps, every headless caller).
            SearchTimeGovernor? timeGovernor = null,
            // Ruling C50 (2026-08-16): whether the joint engine's emission
            // builds the full per-note annotation record. Emission-only:
            // both values solve identically. The user's switch at the
            // deployment seam; true — the debugging regime — is the default.
            bool captureAnnotations = true,
            // The hot-spot advisor (RULINGS C118, 2026-11-06): the changes to
            // the given line the user has ACCEPTED at earlier dead ends of this
            // seed, applied to the working line before the search, each tone
            // marked ModifiedAtDeadEnd. Null or empty = the line as given.
            IReadOnlyList<Generators.Counterpoint.CantusToneSuggestion>? givenToneChanges = null,
            // Ruling C123 (2026-11-07): the music to keep from the dead end
            // where the last change was accepted — the search backs up one bar
            // before the changed note and works only from there. Null = the
            // whole piece is written.
            ContinueAfterChange? continueAfterChange = null,
            // C126 step 3 (2026-11-09), the agent shape: the phrases of a melody
            // read from the score, which carries no recipe (null = the recipe's
            // phrases); the material standing in the span, heard and judged by
            // every voice and never written (null = none); and the span's length,
            // which in the free-fabric mode the form planner fits its points
            // inside (C37.2; null = the point count as set).
            IReadOnlyList<ChrononSpan>? phraseSpans = null,
            IReadOnlyList<FixedVoiceSpec>? standingMaterial = null,
            ulong? spanChronons = null,
            // Early organum (ruling C210, 2026-12-27): the style's own rule for its added
            // voices, written by EarlyOrganumWriter and not searched for. Null = no organum;
            // every style without one composes as before. A realization plan (the Fux manner)
            // goes before it.
            OrganumProfile? organumProfile = null,
            // The style Drone (ruling C211, 2026-12-28): how the drone is sung. Null = as one
            // long note, as in every other style.
            DroneProfile? droneProfile = null,
            // Rulings C216 and C218: for each note of the melody, in the order of time, whether the
            // voices of early organum, or the style's drone, are heard with it. Null = with all.
            IReadOnlyList<bool>? notesWithAddedVoices = null,
            // Early organum (ruling C218): the interval of each added voice; the counts of voices
            // above and below are theirs. Null = the style's interval, doubled at the octave.
            IReadOnlyList<ParallelInterval>? parallelIntervals = null,
            // Ruling C224 stage 2 (2027-01-01): the stretches in which a free voice stays silent,
            // because the user set rests there in its staff; times as the melody's. Null = none.
            IReadOnlyList<VoiceSilence>? voicesSilent = null)
        {
            if (cfAsset is null) throw new ArgumentNullException(nameof(cfAsset));

            // ISS-281: the crotchet place the search keeps for each thread is cleared before a piece, so
            // that the same seed gives the same piece whatever was composed before it.
            GrammarParser.JudgedStrikePlace = 0;
            // C222: no notes on the page are left over from a piece composed before on this thread.
            Generators.Counterpoint.Cadences.CadencePlanner.NotesOnThePage = null;
            // C224 stage 2: nor a voice held silent.
            EngagedVoices.SilentGivens = null;

            // Ruling C12: an imported modal chant CF is normalized to semibreves.
            // Idempotent — a deployment seam that already normalized costs nothing.
            cfAsset = CantusFirmusSemibreveNormalizer.Normalize(cfAsset);

            // Five voices total, hard ceiling: the CF plus up to four free voices,
            // split any way across the sides (above + below ≤ 4).
            (aboveCount, belowCount) = FreeVoiceLimits.Clamp(aboveCount, belowCount);
            if (dronePlan is not null && belowCount == 0)
                belowCount = 1; // the texture demands its drone voice
            if (aboveCount + belowCount == 0)
                aboveCount = 1; // a counterpoint agent realizes at least one free voice

            idiom ??= new ModalRuleset();
            weights ??= RuleWeights.AllMax();

            // The drone's head start (user, 2026-07-09): the drone enters ALONE
            // and sounds this long before the chant begins. Realized by
            // DISPLACING the whole chant timeline (phrase runs + CF events) by
            // the head start; the drone then starts at zero as always, so its
            // first note naturally covers the solo opening. The form-tree's
            // gap-absorption folds the displaced opening into the first leaf's
            // leading edge, exactly like an ordinary leading breath.
            ulong headStart = dronePlan?.HeadStartChronons ?? 0;

            // The phrase form and mode are read once from the CF (same as the
            // single-voice pipeline). C126 step 3: a melody read from the score
            // brings its phrases with it (by its rests), having no recipe.
            IReadOnlyList<PhraseLeaf> rawLeaves = phraseSpans is not null
                ? phraseSpans.Select((s, i) => new PhraseLeaf(
                    Guid.NewGuid(), s, i,
                    cfAsset.Bars.OfType<ChannelBar_Voice>().SelectMany(b => b.Notes)
                        .Count(n => n.AbsoluteStartTime >= s.Start && n.AbsoluteStartTime < s.Start + s.Duration)))
                    .ToList()
                : PhraseSpanExtractor.Extract(cfAsset);

            // An INTERMITTENT drone's whole timing (user spec, 2026-07-10):
            // segments/solos bounded at classified structural breaks, plus the
            // inserted re-intro lead at each re-entry. Re-intros displace the
            // chant NON-uniformly (everything after each seam moves later, so
            // the piece and every voice lengthen), so the planner's map
            // replaces the flat head-start shift.
            var intermittentPlan = dronePlan is { Intermittent: true }
                ? IntermittentDronePlanner.Plan(cfAsset, rawLeaves, dronePlan)
                : null;

            ulong totalSpan = cfAsset.TotalChronons + headStart
                + (intermittentPlan?.TotalInserted ?? 0);

            Func<ulong, ulong> mapTime = intermittentPlan is not null
                ? intermittentPlan.Map
                : t => t + headStart;
            bool displaced = headStart > 0 || (intermittentPlan?.TotalInserted ?? 0) > 0;

            var leaves = !displaced
                ? rawLeaves
                : rawLeaves
                    .Select(l => l with { Span = new ChrononSpan(
                        mapTime(l.Span.Start), mapTime(l.Span.End) - mapTime(l.Span.Start)) })
                    .ToList();
            var form = FormTreeBuilder.Build(leaves, totalSpan);
            var fallbackMode = new ModeContext(
                Finalis: cfAsset.FinalisMidi ?? 0,
                PitchClasses: System.Collections.Immutable.ImmutableArray<int>.Empty,
                AllowFicta: true);
            var mode = CounterpointAssetAdapter.ReadModeContext(cfAsset, fallbackMode);
            // Ruling C143: Palestrina's share of last sonorities holding a major
            // third, for the mode the melody stands in (null = the style states none).
            string? modeName = CounterpointAssetAdapter.ReadModeName(cfAsset, fallbackMode)?.ModeName;
            double? lastSonorityMajorThirdShare = cadenceProfile?.LastSonorityMajorThirdShare(modeName);
            // Ruling C146: his ways of bringing the lowest voice to the last
            // sonority, for the same mode (null = the style states none).
            var lastBassWays = cadenceProfile?.LastBassWaysFor(modeName);
            // Ruling C150 (2026-11-21): the procedure the style's table names for the
            // mode's last close, and his figure for which voice holds the major third
            // there. The mode's name is read HERE, from the style's data, and nowhere
            // further on: the planner and the search are handed the procedure.
            var lastCloseLine = cadenceProfile?.LastCloseLineFor(modeName);
            var lastCloseProcedure = lastCloseLine?.Procedure
                ?? Generators.Counterpoint.Cadences.LastCloseProcedure.LowestVoiceFirst;
            if (Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastCloseLowestVoiceFirst)
                lastCloseProcedure = Generators.Counterpoint.Cadences.LastCloseProcedure.LowestVoiceFirst;
            var lastThirdVoice = lastCloseLine?.ThirdVoice;
            // Ruling C156 eleventh amendment (2026-11-27): the style's two cadence
            // experiments (the suspension at the Phrygian close; suspension cadences on
            // other degrees), both off as shipped; null = no profile, nothing changes.
            var cadenceExperiments = cadenceProfile?.ExperimentSwitches();
            var ranges = voiceRangeProfile ?? PalestrinaCorpusProfiles.VoiceRanges;

            var cfEvents = ReadCfEvents(cfAsset);
            if (displaced)
                cfEvents = cfEvents
                    .Select(ev => ev with { StartChronons = checked((long)mapTime((ulong)ev.StartChronons)) })
                    .ToList();
            var cfPhraseSpans = form.Leaves
                .Select(l => new FreeVoicePhrasePlanner.PhraseBoundary(
                    l.Sheaf.Offset, l.Sheaf.Offset + l.Sheaf.Length))
                .ToList();

            // ── The joint-voice-search path (RULINGS C9, ISS-119 cause 1) ─────────────
            // Two or more COMPOSED voices in 1:1 writing are solved JOINTLY by
            // the backtracking engine: every note judged against the fixed
            // voices plus every previously composed voice, with the whole-
            // sonority arbiter. Single-composed-voice and florid textures keep
            // the Option B path below unchanged (C9-23).
            //
            // A REALIZATION PLAN (C10, 2026-08-01) also takes this path, at any
            // composed-voice count from one up: its species machinery lives in
            // the engine's per-voice rhythm grids, and a plan is only ever
            // non-null when its species is finer than 1:1 (the resolver returns
            // null for first species precisely so this dispatch cannot move a
            // legacy run onto a different path).
            int composedCount = aboveCount + belowCount - (dronePlan is not null ? 1 : 0);
            if (realization is not null) organumProfile = null;
            bool jointPath = realization is not null
                ? composedCount >= 1
                : organumProfile is null && species == SpeciesLevel.OneToOne && composedCount >= 2;
            if (jointPath)
            {
                // Ruling C119 (2026-11-06, his "without that, it's a rather bizarre
                // variant of Palestrina"): a chant given EXACTLY as a cantus firmus
                // sounds in the octave of the part it takes. The extractor places the
                // chant's final at the chant generator's default pitch for the mode
                // (D4 for Dorian, so it climbs to D5–E5), and nothing moved it to the
                // register of its place in the texture; with two voices above it the
                // top voice was pushed to C6. Here, before any window, plan or drone
                // is built on it, the chant is moved by whole octaves so it best fits
                // its part's compass against the final (PALESTRINA_ANALYSIS.md §21d,
                // the C62 table, its final's octave anchored on the corpus tenor);
                // its part is its place in the texture (C62 seventh amendment: the
                // voice second from the bottom is the tenor). The mode's final moves
                // with it, so the drone keeps its distance below the chant.
                if (!ProbeCantusFirmusOctaveOff
                    && realization is not null
                    && Generators.Counterpoint.CounterpointPlanSettings.Current.SoggettoSource
                        == Generators.Counterpoint.SoggettoSourceApproach.CantusFirmus
                    && cfEvents.Count > 0)
                {
                    int firstBelowSlot = dronePlan is not null ? 2 : 1;
                    bool anyFlorid =
                        Enumerable.Range(1, aboveCount).Any(s => realization.SpeciesFor(true, s) == SpeciesLevel.Florid)
                        || Enumerable.Range(firstBelowSlot, Math.Max(0, belowCount - firstBelowSlot + 1))
                            .Any(s => realization.SpeciesFor(false, s) == SpeciesLevel.Florid);
                    if (anyFlorid)
                    {
                        int shift = CantusFirmusOctaveShift(cfEvents, mode, aboveCount, belowCount, out string why, ranges);
                        if (shift != 0)
                        {
                            cfEvents = cfEvents.Select(e => e with { Pitch = e.Pitch + shift }).ToList();
                            if (mode.Finalis != 0) mode = mode with { Finalis = mode.Finalis + shift };
                        }
                        TraceLogger.LogInspectorEvent("CounterpointAgents", why);
                    }
                }

                var drone = dronePlan is not null ? RealizeDrone(dronePlan) : null;

                // Each voice writes ITS OWN species (C10-13); the chooser is
                // shared — the engine salts the grid seed per voice, and a slot
                // whose species is not florid never consults it.
                var slotChooser = realization?.FloridChooser;
                SpeciesLevel SlotSpecies(bool above, int stack) =>
                    realization?.SpeciesFor(above, stack) ?? SpeciesLevel.OneToOne;
                // A florid voice's register window reaches a SIXTH beyond the
                // cantus's extremes, not the octave the 1:1 window offers
                // (2026-08-02, the classic-spacing build): free stepwise motion
                // drifts to the window's rim, and the measured product was a
                // soprano living a tenth and more over the cantus. 1:1 keeps
                // the octave window untouched — its outputs are pinned.
                // Ruling C22: the florid window reach is a user-set value with
                // a style-proper default (the plans drawer; session-scoped).
                int windowReach = Generators.Counterpoint.CounterpointPlanSettings
                    .Current.VoiceWindowReachSemitones;
                Ambitus WindowFor(bool above, int stack) =>
                    ProbeCorpusTopWindow != CorpusTopWindowKind.Off && above && stack == aboveCount
                        ? CorpusTopVoiceWindow(cfEvents, ProbeCorpusTopWindow)
                        : SlotSpecies(above, stack) == SpeciesLevel.OneToOne
                        ? SideAnchoredWindow(cfEvents, above, stack)
                        : FloridSideAnchoredWindow(cfEvents, above, stack, windowReach);
                int firstBelow = drone is not null ? 2 : 1;
                // Bass syncope scale (C25 Phase 2, corpus §5: the bass
                // syncopates at roughly 0.6× the upper voices' rate — minim
                // syncopes 4.4 vs ~7.1 per 100 notes). Applied to the DEEPEST
                // below slot's chooser — the texture's bottom register
                // whenever a composed below voice exists at all; with none,
                // the bottom is the cantus line itself and nothing scales.
                // C85 Phase 2a: the run ladder rides the style chooser — the
                // shared chooser is rebuilt with the style's run profile, and
                // the deepest below voice's variant additionally carries the
                // bottom-register flag (the measured run restraint) beside
                // the C25 syncope scale it already had.
                IFloridShapeChooser? bassChooser = slotChooser;
                if (slotChooser is StyleFloridShapeChooser styleChooser
                    && (rhythmProfile is not null || runProfile is not null))
                {
                    var w = styleChooser.Weights;
                    if (runProfile is not null)
                        slotChooser = new StyleFloridShapeChooser(
                            w, styleChooser.CloseWeights, runProfile);
                    if (belowCount >= firstBelow)
                    {
                        var bassWeights = rhythmProfile is not null
                            ? w with
                            {
                                SuspensionAttack = Math.Max(0, (int)Math.Round(
                                    w.SuspensionAttack * rhythmProfile.BassSyncopeScale)),
                            }
                            : w;
                        bassChooser = new StyleFloridShapeChooser(
                            bassWeights, styleChooser.CloseWeights, runProfile,
                            bottomRegister: runProfile is not null);
                    }
                    else bassChooser = slotChooser;
                }
                var freeSlots = new List<FreeVoiceSlotSpec>();
                for (int i = 1; i <= aboveCount; i++)
                    freeSlots.Add(new FreeVoiceSlotSpec(
                        $"Free voice {i} (above)", Above: true, StackIndex: i,
                        WindowFor(true, i),
                        SlotSpecies(true, i), slotChooser));
                for (int j = firstBelow; j <= belowCount; j++)
                    freeSlots.Add(new FreeVoiceSlotSpec(
                        $"Free voice {j} (below)", Above: false, StackIndex: j,
                        WindowFor(false, j),
                        SlotSpecies(false, j),
                        j == belowCount ? bassChooser : slotChooser));

                // Rulings C23/C24/C73/C125: the cantus firmus voice ALWAYS
                // SOUNDS — the composition is built as a standard piece for
                // the requested number of voices, the cantus among them, in
                // either mode (voices rest and re-enter as musically
                // appropriate; the C21 silent-scaffold output returns in no
                // mode). The Soggetto source (C73) says how the cantus voice's
                // line is composed:
                // - Cantus firmus: the chant sounds as it stands; where the
                //   search fails to progress, a change to a single chant tone
                //   is suggested to the user (never a phrase's two closing
                //   tones) and the solve is retried on acceptance.
                // - every other approach (Chant paraphrase is the one built):
                //   the free-fabric mode — the chant enters the engine as the
                //   silent scaffold (it still carries the rhythm grid, the
                //   phrases, the finals and the soggetti) and a COMPOSED
                //   florid voice anchored on the chant's register occupies
                //   the cantus channel, an ordinary free voice.
                // C125 (2026-11-09) retired the C24 adherence scale's middle
                // (interior chant-tone pins, prime-only statements, standing
                // leadership and the relaxation ladder that loosened them).
                // Florid textures only; species realizations keep the chant
                // as given, and the 1:1 outputs are pinned.
                bool floridTexture = realization is not null
                    && freeSlots.Any(s => s.Species == SpeciesLevel.Florid);
                bool chantAsGiven = floridTexture
                    && Generators.Counterpoint.CounterpointPlanSettings.Current.SoggettoSource
                        == Generators.Counterpoint.SoggettoSourceApproach.CantusFirmus;
                bool composedCantus = floridTexture && !chantAsGiven;
                // Ruling C159 (2026-11-29, an experiment, off as shipped): under the writing
                // technique Note by note with the style value "Chant sounds under note by note"
                // on, the melody as the technique reads it SOUNDS in the place of the voice
                // written in the chant's register: no voice is written there, the melody is
                // standing material heard and judged by every written voice, and it is the
                // piece's cantus. The scaffold stays the silent clock and the plans' source.
                IReadOnlyList<VoiceEvent>? soundingChant = composedCantus ? ByLengthPitchTogetherWriting.SoundingChant : null;
                // Ruling C222: the notes on the page as far as they are known here, for the plans made
                // while the piece's layout is fitted (set again, with the user's own notes, before
                // the piece's cadences are planned).
                {
                    var onThePage = new List<IReadOnlyList<VoiceEvent>>();
                    if (standingMaterial is not null)
                        onThePage.AddRange(standingMaterial.Where(v => v.Sounding && v.JudgePairwise && v.Events.Count > 0).Select(v => v.Events));
                    if (soundingChant is { Count: > 0 }) onThePage.Add(soundingChant);
                    Generators.Counterpoint.Cadences.CadencePlanner.NotesOnThePage = onThePage;
                }
                // Ruling C203 first amendment (2026-12-25): around a melody that stands in the score the
                // statements stay where they are planned, with the rests planned before. Measured over
                // the tests' spans, 64 seeds each: with the statements moved as many are written over
                // a melody alone, fewer where a second staff sounds too.
                var pointsStyle = imitationProfile ?? Generators.Counterpoint.PalestrinaCorpusProfiles.Imitation;
                if (soundingChant is not null)
                    pointsStyle = pointsStyle with { StatementsMovedToAnotherPitch = false, StatementsAfterARestShare = 0 };
                // Ruling C120: set below where the voices take their parts'
                // compasses around the given chant — the side rule lifted there.
                bool cantusSideFree = false;

                // Rulings C41/C42 (2026-08-11): in the free-fabric mode the
                // chant is a DERIVATION SOURCE, not a cantus
                // firmus — the planner owns the clock (C34.2). The form
                // planner draws the whole form from the corpus tables at the
                // ruled interim length authority, a point count (C37.2/C42.2);
                // the points abut (C42.3, gaps are a later design); the chant
                // contributes only the soggetto stock, admitted down to
                // five-given-note phrases with four admitted occasionally
                // (C42.4). The emitted scaffold replaces the chant as the
                // silent given voice (C21) and the composed cantus voice
                // sounds in its place. With no soggetto to build from, the
                // chant-clocked frame runs instead and the Inspector says so.
                Generators.Counterpoint.Figures.FigureVocabulary? freeFabricVocabulary = null;
                ulong? freeFabricTotal = null;
                // C86: the form plan's drawn closes, carried out of the block
                // so the reconciliation below can check them against the
                // windows AFTER the clearance shift makes those final.
                List<int>? planCloseTones = null;
                // Ruling C89: the drawn form plan, kept for the run-chain
                // intent mapping below (the plan and the texture meet there,
                // the C86 pattern).
                Generators.Counterpoint.Form.FormPlan? intentFormPlan = null;
                // Ruling C109: the form's grouping of phrases into points.
                Generators.Counterpoint.Imitation.ImitationPointLayout? pointLayout = null;
                // Ruling C208: each phrase's soggetto as the plan names it, note for note; null
                // where the piece follows the Cantus's own phrases (each phrase's first notes).
                IReadOnlyList<IReadOnlyList<int>?>? soggetti = null;
                int soggettoTones = Generators.Counterpoint.CounterpointPlanSettings.Current.Imitation.SoggettoToneCount;
                // D508 eleventh amendment: the Cantus before the plan's line takes its place, for
                // the tree: each section records the phrase its soggetto was taken from.
                // (C164: a Cantus heard at a fraction of its lengths has its rests at that fraction.)
                var soggettoSource = new SoggettoSourceLine(cfEvents,
                    (long)ChrononTime.CHRONONS_PER_QUARTER_NOTE / ByLengthPitchTogetherWriting.WrittenVoicesLengthenedBy,
                    ChantLedPlanBuilder.SecondPartFrom);
                if (composedCantus)
                {
                    var sourceTuples = cfPhraseSpans.Select(p => (p.Start, p.End)).ToList();
                    var sourceVocabulary = Generators.Counterpoint.Figures.FigureVocabularyPlanner.Plan(
                        cfEvents, sourceTuples, mode,
                        Generators.Counterpoint.Figures.FigureVocabularyOptions.PracticeDefault with
                        {
                            SoggettoToneCount = soggettoTones,   // C208: one number for every plan of the piece
                            MinPhraseGivenNotes = 5,    // C42.4
                            DipMinPhraseGivenNotes = 4, // "occasionally dipping to four"
                            // [DESIGNER]: the ruling gives no rate for
                            // "occasionally"; one four-given phrase in four is
                            // the draft standing for his tuning.
                            DipAdmissionRate = 0.25,
                        },
                        baseSeed);
                    // Ruling C109: the form draws each point's voices stating
                    // and a length to hold them, so it needs the texture's
                    // voice count — the free slots plus the cantus voice the
                    // paraphrase adds below — and the soggetto's tone count.
                    // Ruling C143: the style's cadence profile says how often the
                    // last point closes on the final (Palestrina's style: always).
                    // Ruling C156: and the shares of the cadence degrees each
                    // point's close is drawn among.
                    var formOptions = ProbeFormOptions
                        ?? (cadenceProfile is { } endings
                            ? Generators.Counterpoint.Form.FormPlannerOptions.PracticeDefault
                                with { LastPointOnFinalRate = endings.LastPointOnFinalRate, Cadence = endings }
                            : Generators.Counterpoint.Form.FormPlannerOptions.PracticeDefault)
                        // Ruling C202: the points' lengths and the rest of the layout, the style's.
                        with { Form = formProfile, Imitation = imitationProfile };
                    Generators.Counterpoint.Form.FormPlan? PlanPoints(int count) =>
                        Generators.Counterpoint.Form.FormPlanner.Plan(
                            count, cfEvents, sourceVocabulary, mode, formOptions, baseSeed,
                            // C159: a sounding melody states no soggetto, so it is not counted.
                            voiceCount: freeSlots.Count + (soundingChant is null ? 1 : 0), soggettoToneCount: soggettoTones);
                    int pointCount = Generators.Counterpoint.CounterpointPlanSettings.Current.FormPointCount;
                    // C126 step 3 / C37.2: over a span of the score the form FITS its
                    // points to the span — the most points whose scaffold ends inside
                    // it, one point at the least (then the piece runs past the span
                    // and the Inspector says so). The plan is deterministic in the
                    // seed, so the count found is the count every time.
                    // Probe (2026-11-14, the chant-led plan; test program only): a plan
                    // made from the sounding melody itself replaces the drawn one.
                    // The measuring switch of 2026-12-31: the beginnings of the Cantus's phrases, for the cuts.
                    if (ChantLedPlanBuilder.ProbeSectionsBeginOnlyWithCantusPhrases)
                        ChantLedPlanBuilder.ProbeCantusPhraseStarts = cfPhraseSpans.Select(p => (long)p.Start).ToList();
                    var chantLed = ProbeChantLedPlan?.Invoke(cfEvents, mode, spanChronons);
                    ChantLedPlanBuilder.ProbeCantusPhraseStarts = null;
                    if (chantLed is { } ledPlan) sourceVocabulary = ledPlan.Source;
                    if (chantLed is null && spanChronons is ulong spanLength && spanLength > 0)
                    {
                        const int MaxPointsTried = 40;
                        int fitted = 0;
                        for (int count = 1; count <= MaxPointsTried; count++)
                        {
                            var trial = PlanPoints(count);
                            if (trial is null) break;
                            ulong end = Generators.Counterpoint.Form.FormPlanScaffoldEmitter
                                .Emit(trial, mode).Phrases[^1].End;
                            if (end > spanLength) break;
                            fitted = count;
                        }
                        pointCount = Math.Max(1, fitted);
                        TraceLogger.LogInspectorEvent("FreeFabric",
                            fitted > 0
                                ? $"C126: {fitted} point(s) fit the span of {spanLength / ChrononTime.CHRONONS_PER_WHOLE_NOTE} semibreves."
                                : $"C126: even one point runs past the span of {spanLength / ChrononTime.CHRONONS_PER_WHOLE_NOTE} semibreves; one point is written.");
                    }
                    var formPlan = chantLed is { } led ? led.Plan : PlanPoints(pointCount);
                    // C126 seventh amendment (2026-11-11, his "yes"): the last point is
                    // STRETCHED to reach the span's end, by whole semibreves (its last
                    // stretch when it has several), so the music does not stop bars before
                    // the span does. Less than a semibreve may remain.
                    if (chantLed is null && formPlan is not null && spanChronons is ulong reach && reach > 0)
                    {
                        long wn = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                        long endNow = (long)Generators.Counterpoint.Form.FormPlanScaffoldEmitter
                            .Emit(formPlan, mode).Phrases[^1].End;
                        long more = ((long)reach - endNow) / wn;
                        if (more > 0)
                        {
                            var pts = formPlan.Points.ToList();
                            var last = pts[^1];
                            pts[^1] = last with
                            {
                                LengthChronons = last.LengthChronons + more * wn,
                                Spans = last.Spans is { Count: > 1 } sp
                                    ? sp.Take(sp.Count - 1)
                                        .Append(sp[^1] with { Semibreves = sp[^1].Semibreves + (int)more })
                                        .ToList()
                                    : last.Spans,
                            };
                            formPlan = new Generators.Counterpoint.Form.FormPlan(pts);
                            TraceLogger.LogInspectorEvent("FreeFabric",
                                $"C126: the last point stretched by {more} semibreve(s) to reach the span's end.");
                        }
                    }
                    if (formPlan is null)
                    {
                        TraceLogger.LogInspectorEvent("FreeFabric",
                            "Free fabric unavailable: the chant yields no soggetto (no phrase "
                            + "of four or more given notes survives derivation) — the "
                            + "chant-clocked frame runs instead.");
                    }
                    else
                    {
                        ProbeFormPlanBuilt?.Invoke(formPlan);
                        // Probe (2026-11-14): the test's own frame for its plan, in
                        // place of the emitter's.
                        var scaffold = ProbeScaffoldReplace?.Invoke(formPlan)
                            ?? Generators.Counterpoint.Form.FormPlanScaffoldEmitter.Emit(formPlan, mode);
                        long w = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                        long scaffoldEnd = (long)scaffold.Phrases[^1].End;
                        int elidedBoundaries = formPlan.Points.Count < 2 ? 0
                            : formPlan.Points.Take(formPlan.Points.Count - 1)
                                .Count(pt => pt.ElidesIntoNext);
                        TraceLogger.LogInspectorEvent("FreeFabric",
                            $"Form plan (C42): {formPlan.Points.Count} point(s), "
                            + $"{formPlan.TotalChronons / w} semibreves of material in "
                            + $"{scaffoldEnd / w} (C72: {elidedBoundaries} of the "
                            + $"{formPlan.Points.Count - 1} point boundaries elide; "
                            + "the rest carry the C46 one-semibreve breath) — "
                            + string.Join(" · ", formPlan.Points.Select((pt, i) =>
                                $"{i + 1}: {pt.Soggetto.Name}, {pt.LengthChronons / w}sb"
                                + (pt.VoicesStating > 0 ? $", {pt.VoicesStating} voices" : "")
                                + (pt.EntryGaps is { Count: > 0 } eg ? $" {string.Join("+", eg)}sb apart" : "")
                                + (pt.Spans is { Count: > 1 } sp
                                    ? $", cadences {string.Join("+", sp.Select(s => s.Semibreves))}sb on "
                                      + string.Join("/", sp.Select(s => s.CloseTone))
                                    : $", close {pt.CadenceTone}")
                                + (pt.ElidesIntoNext && i < formPlan.Points.Count - 1 ? ", elides" : ""))));
                        // C109: one close per phrase — a point of several
                        // stretches closes each of them.
                        planCloseTones = formPlan.Points
                            .SelectMany(pt => pt.Spans is { Count: > 1 } sp
                                ? sp.Select(s => s.CloseTone)
                                : new[] { pt.CadenceTone })
                            .ToList();
                        var pointOfPhrase = Generators.Counterpoint.Form.FormPlanScaffoldEmitter
                            .PointOfPhrase(formPlan);
                        if (formPlan.Points.Any(pt => pt.VoicesStating > 0 || pt.Spans is { Count: > 1 }))
                            pointLayout = new Generators.Counterpoint.Imitation.ImitationPointLayout(
                                pointOfPhrase,
                                formPlan.Points.Select(pt => pt.VoicesStating).ToList(),
                                formPlan.Points.Select(pt => pt.Design).ToList(),
                                formPlan.Points.Select(pt => pt.EntryGaps).ToList());
                        intentFormPlan = formPlan;
                        // C208: a plan cut from the melody names the melody's own notes; a drawn one
                        // has its soggetto's tones at the head of the scaffold's phrase.
                        var melodyNotes = cfEvents.OrderBy(e => e.StartChronons).ToList();
                        soggetti = pointOfPhrase.Select((point, phrase) =>
                        {
                            var named = formPlan.Points[point].Soggetto;
                            var from = chantLed is not null ? melodyNotes.Skip(named.FirstGivenIndex)
                                : scaffold.Events.Where(e => (ulong)e.StartChronons >= scaffold.Phrases[phrase].Start);
                            return (IReadOnlyList<int>?)from.Take(named.ToneCount).Select(e => e.Pitch).ToList();
                        }).ToList();
                        cfEvents = scaffold.Events.ToList();
                        if (ProbeScaffoldRewrite is { } rewriteScaffold) cfEvents = rewriteScaffold(cfEvents).ToList();
                        ProbeScaffoldEmitted?.Invoke(cfEvents);
                        cfPhraseSpans = scaffold.Phrases
                            .Select(p => new FreeVoicePhrasePlanner.PhraseBoundary(p.Start, p.End))
                            .ToList();
                        freeFabricVocabulary = Generators.Counterpoint.Form.FormPlanner
                            .BuildPointVocabulary(formPlan, sourceVocabulary);
                        // The piece's extent, NOT the plan's material total —
                        // the C46 breaths lie between the points.
                        freeFabricTotal = (ulong)scaffoldEnd;
                    }
                }

                int paraphraseSlotIndex = -1;
                if (composedCantus)
                {
                    // The chant's register is OCCUPIED by the paraphrase
                    // voice, so the free florid voices BELOW stand aside: the
                    // below-side windows shift a minor third downward. Under
                    // the dissolved texture a voice was WANTED in the chant's
                    // register; with a sounding voice there the below voices
                    // crowd the band under the chant — measured 2026-08-05:
                    // one above + two below solved 1/14 with the unshifted
                    // windows, the deaths in the inner phase where the below
                    // voice and the paraphrase share that band. Shifting BOTH
                    // sides was measured too and regressed two-above-one-below
                    // 7/14 → 3/14 — the above voices interlock properly as
                    // they stand. [DESIGNER]
                    const int ParaphraseClearance = 3;
                    for (int s = 0; s < freeSlots.Count; s++)
                    {
                        if (freeSlots[s].Species != SpeciesLevel.Florid) continue;
                        if (freeSlots[s].Above) continue;
                        freeSlots[s] = freeSlots[s] with
                        {
                            Window = new Ambitus(
                                freeSlots[s].Window.Lowest - ParaphraseClearance,
                                freeSlots[s].Window.Highest - ParaphraseClearance),
                        };
                    }
                    // The cantus voice's window: the chant's ambitus plus an
                    // ordinary free-voice margin of 6 semitones each way (the
                    // C24 scale's free-end value, the only one left by C125),
                    // floored at an octave. The first build used the
                    // bare ambitus widened only to an octave, and the
                    // four-voice measurement showed the mid-register squeeze
                    // killing the inner phase (1/14 against the dissolved
                    // 8/14). [DESIGNER]
                    const int extra = 6;
                    int cfLo = cfEvents.Min(e => e.Pitch) - extra,
                        cfHi = cfEvents.Max(e => e.Pitch) + extra;
                    while (cfHi - cfLo < 12) { cfLo--; cfHi++; }
                    // C159: where the melody sounds, it takes this place and no voice is written here.
                    if (soundingChant is null)
                    {
                        freeSlots.Add(new FreeVoiceSlotSpec(
                            "Cantus voice", Above: true, StackIndex: 0,
                            new Ambitus(cfLo, cfHi), SpeciesLevel.Florid, slotChooser));
                        paraphraseSlotIndex = freeSlots.Count - 1;
                    }
                }

                // RULINGS C62 third to seventh amendments (2026-10-29/30):
                // where the chant does not sound, every florid voice's window
                // is its part's compass against the mode's final (the corpus's
                // §21d), replacing the windows stacked on the chant and the
                // below voices' clearance shift above. Each voice's part is
                // its place in the texture, the tenor the voice second from
                // the bottom (seventh amendment), whichever voice carries the
                // Cantus line. In production each piece DRAWS its tenor's
                // compass against the final, then each other voice's against
                // that tenor, from a random stream of its own off the seed.
                if (PartWindows != PartWindowKind.Standing && composedCantus)
                {
                    string partMode = CorpusModeName(mode);
                    int partFinal = PartFinal(mode, ranges);
                    var partDraw = IsDrawn(PartWindows)
                        ? new Random(unchecked((int)(baseSeed ^ (baseSeed >> 32)) ^ 0x2C62))
                        : null;
                    var drawnTenor = partDraw is null ? default : DrawTenorCompass(partMode, partFinal, partDraw, PartWindows, ranges);
                    // C62 eighth amendment: each drawn window's edges on
                    // pitches of the mode, the tenor's before the others are
                    // drawn against its lowest note.
                    if (partDraw is not null && PartWindowEdgesOnMode)
                        drawnTenor = EdgesOnMode(drawnTenor, mode, partDraw);
                    var positions = ProbeCantusLineIsTenor
                        ? Enumerable.Range(0, freeSlots.Count).Select(s => s == paraphraseSlotIndex ? PartPosition.Tenor
                            : freeSlots[s].Above
                                ? freeSlots[s].StackIndex == aboveCount ? PartPosition.OuterTop : PartPosition.InternalAbove
                                : freeSlots[s].StackIndex == belowCount ? PartPosition.OuterBottom : PartPosition.InternalBelow).ToArray()
                        : soundingChant is null
                            ? PartPositionsByPlace(freeSlots.Select(f => (f.Above, f.StackIndex)).ToList())
                            // C159: the sounding melody stands where the voice written in its
                            // register stood (above, at distance 0) and takes that place's
                            // part; the written voices take the other parts.
                            : PartPositionsByPlace(freeSlots.Select(f => (f.Above, f.StackIndex))
                                .Append((true, 0)).ToList()).Take(freeSlots.Count).ToArray();
                    // C159: where the sounding melody is the tenor, the other parts are placed
                    // against its own lowest and highest tone at Palestrina's distances from his
                    // tenor, as against a given chant (C119, C120 second amendment).
                    bool soundingChantIsTenor = soundingChant is { Count: > 0 } && partDraw is not null
                        && !positions.Contains(PartPosition.Tenor);
                    if (soundingChantIsTenor)
                        drawnTenor = (soundingChant!.Min(e => e.Pitch), soundingChant!.Max(e => e.Pitch));
                    for (int s = 0; s < freeSlots.Count; s++)
                    {
                        if (freeSlots[s].Species != SpeciesLevel.Florid) continue;
                        var position = positions[s];
                        var ofPlace = RangeOfPlace(ranges, freeSlots, soundingChant is not null, s);
                        Ambitus DrawOne()
                        {
                            var drawn = partDraw is null
                                ? PartWindow(partMode, position, partFinal, PartWindows, ranges)
                                : soundingChantIsTenor && (ofPlace is not null || FiguresOf(ranges.MiddleAgainstTheTenorsHalfSemitones, position) is not null)
                                    ? MiddlePlacedWindow(position, drawnTenor, partDraw, ranges, ofPlace)
                                : DrawnPartWindow(position, drawnTenor, partDraw, PartWindows, ranges, ofPlace);
                            if (partDraw is not null && PartWindowEdgesOnMode && position != PartPosition.Tenor)
                            {
                                var (low, high) = EdgesOnMode((drawn.Lowest, drawn.Highest), mode, partDraw);
                                drawn = new Ambitus(low, high);
                            }
                            return drawn;
                        }
                        // C183: no drawn range reaches under the lowest note of the style's
                        // music or above its highest.
                        var window = partDraw is null || position == PartPosition.Tenor
                            ? DrawOne() : WithinTheStylesLimits(DrawOne, mode, ranges);
                        freeSlots[s] = freeSlots[s] with { Window = window };
                    }
                    if (partDraw is not null)
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            "Voice ranges drawn for the piece: "
                            + string.Join("; ", freeSlots.Select((f, i) => $"{f.Name} the {positions[i]} "
                                + $"{Generators.Counterpoint.JointVoiceSearch.HotSpotAccount.PitchName(f.Window.Lowest)}–"
                                + $"{Generators.Counterpoint.JointVoiceSearch.HotSpotAccount.PitchName(f.Window.Highest)}")) + ".");
                    // Probe (2026-11-18, his listening to the "Rests test" pieces): where a
                    // given melody sounds in the span, the top voice's range lies that many
                    // semitones above the melody's lowest and highest notes (Palestrina's
                    // highest voice against the second: a fifth at the median), edges on
                    // pitches of the mode.
                    if (ProbeTopRangeAboveGiven != 0 && partDraw is not null && standingMaterial is { Count: > 0 })
                    {
                        var givenNotes = standingMaterial.Where(f => f.Sounding).SelectMany(f => f.Events).ToList();
                        int topSlot = Array.IndexOf(positions, PartPosition.OuterTop);
                        if (givenNotes.Count > 0 && topSlot >= 0 && freeSlots[topSlot].Species == SpeciesLevel.Florid)
                        {
                            int highGap = ProbeTopRangeAboveGiven, lowGap = ProbeTopRangeAboveGiven;
                            if (ProbeTopRangeAboveGiven < 0)
                            {
                                // Drawn for the piece from Palestrina's own pairs.
                                int at = partDraw.Next(TopAboveSecondPairs.Sum(p => p.Pieces));
                                foreach (var p in TopAboveSecondPairs)
                                {
                                    if (at < p.Pieces) { highGap = p.High; lowGap = p.Low; break; }
                                    at -= p.Pieces;
                                }
                            }
                            var (low, high) = EdgesOnMode((givenNotes.Min(e => e.Pitch) + lowGap,
                                givenNotes.Max(e => e.Pitch) + highGap), mode, partDraw);
                            freeSlots[topSlot] = freeSlots[topSlot] with { Window = new Ambitus(low, high) };
                        }
                    }
                }
                // Ruling C119, its second part (measured the same day): with the chant
                // given exactly and moved into its part's octave, the free voices' windows
                // stacked on it came down with it — the top voice's median ceiling B4
                // against Palestrina's D5–E5 — because those windows are built from the
                // chant, not from the parts. So the free voices take their PARTS'
                // compasses against the final here too, drawn exactly as above: the
                // tenor's compass drawn against the final, each other part's against that
                // tenor. The parts are the places in the texture with the Cantus line
                // among them (above, at distance 0); the Cantus line keeps its own notes.
                else if (PartWindows != PartWindowKind.Standing && chantAsGiven && !ProbeGivenChantPartWindowsOff)
                {
                    string partMode = CorpusModeName(mode);
                    int partFinal = PartFinal(mode, ranges);
                    var partDraw = IsDrawn(PartWindows)
                        ? new Random(unchecked((int)(baseSeed ^ (baseSeed >> 32)) ^ 0x2C62))
                        : null;
                    var drawnTenor = partDraw is null ? default : DrawTenorCompass(partMode, partFinal, partDraw, PartWindows, ranges);
                    if (partDraw is not null && PartWindowEdgesOnMode)
                        drawnTenor = EdgesOnMode(drawnTenor, mode, partDraw);
                    var places = new List<(bool Above, int StackIndex)> { (true, 0) };
                    places.AddRange(freeSlots.Select(f => (f.Above, f.StackIndex)));
                    var positions = PartPositionsByPlace(places);
                    // Where the given chant IS the tenor (the default since 2026-11-06,
                    // 74 of 96 solved), the other parts are drawn against the chant's own
                    // lowest and highest tone, not against a tenor compass drawn from the final.
                    bool chantIsTenor = !ProbeGivenChantTenorFromFinal && positions[0] == PartPosition.Tenor && cfEvents.Count > 0;
                    if (chantIsTenor)
                        drawnTenor = (cfEvents.Min(e => e.Pitch), cfEvents.Max(e => e.Pitch));
                    for (int s = 0; s < freeSlots.Count; s++)
                    {
                        if (freeSlots[s].Species != SpeciesLevel.Florid) continue;
                        var position = positions[s + 1];
                        var ofPlace = RangeOfPlace(ranges, freeSlots, true, s);
                        Ambitus DrawOne()
                        {
                            var drawn = partDraw is null
                                ? PartWindow(partMode, position, partFinal, PartWindows, ranges)
                                : chantIsTenor && ProbeGivenChantPlacement == "edges"
                                    ? DrawnPartWindow(position, drawnTenor, partDraw, PartWindowKind.Drawn, ranges)
                                // C120 second amendment: each part's range centred against
                                // the chant's, at Palestrina's distances from his tenor.
                                : chantIsTenor && ProbeGivenChantPlacement != "lowest"
                                    && (ofPlace is not null || FiguresOf(ranges.MiddleAgainstTheTenorsHalfSemitones, position) is not null)
                                    ? MiddlePlacedWindow(position, drawnTenor, partDraw, ranges, ofPlace)
                                : DrawnPartWindow(position, drawnTenor, partDraw, PartWindows, ranges, ofPlace);
                            if (partDraw is not null && PartWindowEdgesOnMode && position != PartPosition.Tenor)
                            {
                                var (low, high) = EdgesOnMode((drawn.Lowest, drawn.Highest), mode, partDraw);
                                drawn = new Ambitus(low, high);
                            }
                            return drawn;
                        }
                        // C183: no drawn range reaches under the lowest note of the style's
                        // music or above its highest.
                        var window = partDraw is null || position == PartPosition.Tenor
                            ? DrawOne() : WithinTheStylesLimits(DrawOne, mode, ranges);
                        freeSlots[s] = freeSlots[s] with { Window = window };
                    }
                    // Ruling C120 (2026-11-06): with each voice in its part's
                    // compass, a voice crosses the cantus as Palestrina's cross a
                    // tenor — the side rule lifted, the crossed state priced.
                    cantusSideFree = true;
                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"C119 part windows with the chant given: the Cantus line is the {positions[0]}; "
                        + string.Join("; ", freeSlots.Select((f, i) => $"{f.Name} the {positions[i + 1]} "
                            + $"{Generators.Counterpoint.JointVoiceSearch.HotSpotAccount.PitchName(f.Window.Lowest)}–"
                            + $"{Generators.Counterpoint.JointVoiceSearch.HotSpotAccount.PitchName(f.Window.Highest)}")) + ".");
                }

                // ─── Ruling C86 (2026-09-04, his choice among the ISS-220
                // remedies): the plan/register reconciliation. The form plan
                // draws its closes knowing nothing of the register scheme and
                // the windows are derived knowing nothing of the plan; here,
                // where both finally exist, each drawn close is checked
                // against the deepest below voice's window — CloseOnFinal
                // pins that voice to the close's own pitch class — and a
                // close with no comfortably-placed candidate gets that
                // phrase's floor relieved DOWNWARD, never upward (upward
                // re-enters the paraphrase band the clearance shift vacated).
                // The draw table stays untouched, per the issue's finding
                // that constraining it would hide the engine's inability.
                // The reconciliation engages only with TWO OR MORE below
                // voices: the probe measured every close solvable at one
                // below voice (whose D closes show the identical edge-bound
                // window geometry and never fail), so the geometry kills only
                // where a second below voice occupies the approach band — the
                // documented crowding mode. One below voice: no relief, and
                // those deploys stay byte-identical.
                Dictionary<int, int>? bottomFloorRelief = null;
                int belowFloridCount = freeSlots.Count(s =>
                    !s.Above && s.Species == SpeciesLevel.Florid);
                if (planCloseTones is not null && belowFloridCount >= 2)
                {
                    int bottomIdx = -1;
                    for (int s = 0; s < freeSlots.Count; s++)
                        if (!freeSlots[s].Above
                            && freeSlots[s].Species == SpeciesLevel.Florid
                            && (bottomIdx < 0
                                || freeSlots[s].Window.Lowest < freeSlots[bottomIdx].Window.Lowest))
                            bottomIdx = s;
                    if (bottomIdx >= 0)
                    {
                        // The C86 knobs, promoted to plan settings on his
                        // word (2026-09-04): comfort margin and relief room.
                        int EdgeComfortSemitones = Generators.Counterpoint.CounterpointPlanSettings
                            .Current.ReconciliationEdgeComfortSemitones;
                        int CloseApproachRoomSemitones = Generators.Counterpoint.CounterpointPlanSettings
                            .Current.ReconciliationApproachRoomSemitones;
                        var bw = freeSlots[bottomIdx].Window;
                        for (int p = 0; p < planCloseTones.Count; p++)
                        {
                            int closePc = ((planCloseTones[p] % 12) + 12) % 12;
                            int deepest = int.MinValue; bool comfortable = false;
                            for (int c = bw.Lowest; c <= bw.Highest; c++)
                            {
                                if (((c % 12) + 12) % 12 != closePc) continue;
                                if (deepest == int.MinValue) deepest = c;
                                if (c - bw.Lowest >= EdgeComfortSemitones
                                    && bw.Highest - c >= EdgeComfortSemitones)
                                { comfortable = true; break; }
                            }
                            if (comfortable) continue;
                            // No comfortable candidate: with none in the
                            // window at all (a narrow band can miss a pitch
                            // class), the first occurrence below the floor
                            // serves as the deep candidate.
                            if (deepest == int.MinValue)
                            {
                                deepest = bw.Lowest - 1;
                                while (((deepest % 12) + 12) % 12 != closePc) deepest--;
                            }
                            bottomFloorRelief ??= new Dictionary<int, int>();
                            bottomFloorRelief[p] = deepest - CloseApproachRoomSemitones;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"C86 reconciliation: phrase {p + 1} close {planCloseTones[p]} "
                                + $"is edge-bound in the bottom window [{bw.Lowest},{bw.Highest}] "
                                + $"— floor relieved to {deepest - CloseApproachRoomSemitones} "
                                + "for that phrase.");
                        }
                    }
                }

                var sonorityOracle = new SonorityTensionOracle(mode, sonorityAnalyzer);
                var policy = sonorityOracle.CreatePolicy();
                var phraseTuples = cfPhraseSpans.Select(p => (p.Start, p.End)).ToList();

                // ─── Ruling C89 (2026-09-05): the plan's run chains meet the
                // texture — each planned segment becomes one (slot, given)
                // intent. The chain alternates between TWO drawn florid slots
                // (85.2% of corpus chains use exactly two voices); the
                // composed cantus slot takes no intents (it carries the
                // scaffold's register and the C106 tags). Fewer than two eligible slots = no
                // chains (a cross-voice technique needs two voices) — said
                // in the Inspector, never silent. Given indices mirror the
                // scaffold emitter's event arithmetic exactly (soggetto tones,
                // then whole-semibreve fillers, then one close per point).
                List<Generators.Counterpoint.JointVoiceSearch.RunIntentSpec>? plannedRunIntents = null;
                List<(int PointIndex, string VoiceName)>? plannedRunIntentInfo = null;
                if (intentFormPlan is not null && runProfile is not null)
                {
                    var floridSlots = new List<int>();
                    for (int s = 0; s < freeSlots.Count; s++)
                        if (freeSlots[s].Species == SpeciesLevel.Florid && s != paraphraseSlotIndex)
                            floridSlots.Add(s);
                    int planned = intentFormPlan.Points
                        .Sum(pt => pt.PlannedRunChains?.Count ?? 0);
                    if (planned > 0 && floridSlots.Count < 2)
                    {
                        TraceLogger.LogInspectorEvent("FreeFabric",
                            $"C89 run chains: {planned} chain(s) planned but only "
                            + $"{floridSlots.Count} eligible florid voice(s) — a handed chain "
                            + "needs two; the planned chains are not deployed this piece.");
                    }
                    else if (planned > 0)
                    {
                        plannedRunIntents = new();
                        plannedRunIntentInfo = new();
                        long w = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                        int givenBase = 0, chainId = 0;
                        var chainLines = new List<string>();
                        for (int p = 0; p < intentFormPlan.Points.Count; p++)
                        {
                            var pt = intentFormPlan.Points[p];
                            int tones = pt.Soggetto.ToneCount;
                            long soggettoDur = pt.Soggetto.CanonicalDurations.Sum();
                            long remaining = pt.LengthChronons - soggettoDur;
                            long closeLength = w + remaining % w;
                            int fillers = (int)((remaining - closeLength) / w);
                            foreach (var chain in pt.PlannedRunChains
                                     ?? (IReadOnlyList<Generators.Counterpoint.Form.PlannedRunChain>)
                                        Array.Empty<Generators.Counterpoint.Form.PlannedRunChain>())
                            {
                                // the two alternating voices, a seeded draw
                                ulong h = (ulong)baseSeed
                                    + 0xA0761D6478BD642FUL * (ulong)(chainId + 1);
                                h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL;
                                h ^= h >> 27;
                                int a = (int)(h % (ulong)floridSlots.Count);
                                int b = (int)((h >> 16) % (ulong)(floridSlots.Count - 1));
                                if (b >= a) b++;
                                int slotA = floridSlots[a], slotB = floridSlots[b];
                                var segNames = new List<string>();
                                for (int k = 0; k < chain.Segments; k++)
                                {
                                    int given = givenBase + tones + chain.StartFillerOrdinal + k;
                                    int slot = k % 2 == 0 ? slotA : slotB;
                                    plannedRunIntents.Add(new(
                                        slot, given, chainId, k, chain.Segments));
                                    plannedRunIntentInfo.Add((p, freeSlots[slot].Name));
                                    segNames.Add(freeSlots[slot].Name);
                                }
                                chainLines.Add(
                                    $"point {p + 1}, fillers {chain.StartFillerOrdinal + 1}-"
                                    + $"{chain.StartFillerOrdinal + chain.Segments} of {fillers}: "
                                    + string.Join(" > ", segNames));
                                chainId++;
                            }
                            givenBase += tones + fillers + 1;
                        }
                        TraceLogger.LogInspectorEvent("FreeFabric",
                            $"C89 run chains planned: {chainLines.Count} chain(s), "
                            + $"{plannedRunIntents.Count} segment(s) — "
                            + string.Join(" · ", chainLines) + ".");
                    }
                }

                // The per-piece figure vocabulary (ruling C32): the piece's
                // melodic stock, extracted from the ORIGINAL chant once per
                // composition and logged so the user can see what a piece is
                // built from. Planned from cfEvents, not workingCf: a C23
                // last-resort tone modification below must not silently shift
                // the vocabulary the user was shown. Florid path only —
                // species voices carry no figures (plan LIMITATION 6). Phase B
                // (2026-08-09): the vocabulary now rides the request — the
                // engine discounts body candidates that continue or complete
                // a statement — and the solved piece carries its measured
                // body saturation.
                Generators.Counterpoint.Figures.FigureVocabulary? figureVocabulary = null;
                if (realization is not null)
                {
                    // Free fabric: the vocabulary is the form plan's own —
                    // each point's source-phrase figures under the POINT index
                    // (FormPlanner.BuildPointVocabulary) — never re-derived
                    // from the scaffold, whose filler is not material.
                    figureVocabulary = freeFabricVocabulary
                        ?? Generators.Counterpoint.Figures.FigureVocabularyPlanner.Plan(
                        cfEvents, phraseTuples, mode,
                        Generators.Counterpoint.Figures.FigureVocabularyOptions.PracticeDefault with { SoggettoToneCount = soggettoTones },
                        baseSeed);
                    foreach (string line in Generators.Counterpoint.Figures
                        .FigureVocabularyPlanner.DescribeByPhrase(figureVocabulary))
                    {
                        TraceLogger.LogInspectorEvent("FigureVocabulary", line);
                    }
                }

                // The solve — a bounded retry sequence, each attempt a full
                // deterministic solve under the same seed: in Cantus firmus
                // mode, the C23 tone-modification loop ([DESIGNER] bound: at
                // most 8 re-solves). (The C24 relaxation ladder of the
                // retired middle station went with it, C125.)
                const int MaxCantusModificationAttempts = 8;
                // C34 item 1: the seam-plan relief rung. The bridges and
                // planned rests are the newest and least essential
                // constraints, so a dead end drops them FIRST and re-solves
                // once under the same seed — the worst case is always the
                // pre-item-1 silent seam, never a lost piece (his priority
                // order: not breaking things, then best results).
                bool seamPlansDropped = continueAfterChange?.SeamPlansDropped ?? false;
                // Ruling C123 (2026-11-07): the kept music of a continuation —
                // how many bars before the changed note the search starts, one
                // at first, one more each time the kept bars cannot be written
                // again against the changed line, at most MaxKeepBarsBack; past
                // that the whole piece is written, as before C123.
                const int MaxKeepBarsBack = 4;
                // Ruling C124 (2026-11-08): an APPROVAL continuation starts exactly
                // where the approved stretch ended (no back-up); the back-up ladder
                // of a change never reaches before the approved music, unless the
                // change itself lies inside it (then the approval is void from the
                // changed note's bar on).
                bool backUp = continueAfterChange?.BackUp ?? true;
                int keepBarsBack = backUp ? 1 : 0;
                long approvedFloor = continueAfterChange is { ApprovedUntilChronons: > 0 } approvedCa
                    && approvedCa.ChangedNoteStart >= approvedCa.ApprovedUntilChronons
                    ? approvedCa.ApprovedUntilChronons : 0;
                bool keepActive = continueAfterChange is { Voices.Count: > 0 };
                // Ruling D285 (first instance, C89): one renegotiated re-solve
                // at most — the strengthened retry doubles every intent's
                // scale; the withdrawal drops the planned chains entirely.
                double runIntentBoost = 1.0;
                bool runIntentRenegotiated = false;
                bool runIntentsWithdrawn = false;
                // Ruling C111 (2026-11-04): the cadences inside a point are
                // fitted clear of the soggetto tones stated at their arrivals
                // — moved to the nearest place where the soggetto sounds well
                // with them, as far as the stretches allow — ONCE, before the
                // search, against the first attempt's plans; the scaffold,
                // its phrases and the form plan
                // are replaced by the fitted ones. The point's length, every
                // scaffold note's number and every close's tone stay, so the
                // windows, the run chains, the vocabulary and the register
                // check of the closes above need no revision.
                // Ruling C224 stage 2 (2027-01-01): the given notes at which each free voice is held
                // silent by rests the user set in its staff, for the planners of this piece
                // (EngagedVoices). Null where no voice is held silent: everything plans as before.
                if (voicesSilent is { Count: > 0 })
                {
                    var silentBySlot = freeSlots.Select(slot => SilentGivens(voicesSilent, slot.Above, slot.StackIndex, cfEvents))
                        .Select(silent => silent.Count > 0 ? (IReadOnlySet<int>)new HashSet<int>(silent) : null).ToList();
                    EngagedVoices.SilentGivens = silentBySlot.Any(s => s is not null) ? silentBySlot : null;
                }
                bool clearInnerCadences = intentFormPlan is not null && pointLayout is not null
                    && (ProbeFormOptions ?? Generators.Counterpoint.Form.FormPlannerOptions.PracticeDefault)
                        .ClearInnerCadencesOfSoggetto
                    && intentFormPlan.Points.Any(pt => pt.Spans is { Count: > 1 });
                if (clearInnerCadences)
                {
                    var fitSettings = Generators.Counterpoint.CounterpointPlanSettings.Current;
                    var fitRole = composedCantus && paraphraseSlotIndex >= 0
                        ? new Generators.Counterpoint.Imitation.CantusVoiceRole(paraphraseSlotIndex)
                        : null;
                    var fitLayout = pointLayout!;
                    var fitSlots = freeSlots.ToList();
                    bool fitSounds = !composedCantus;
                    var fitted = Generators.Counterpoint.Form.InnerCadenceFitting.Fit(
                        intentFormPlan!, mode, baseSeed, cfEvents, phraseTuples,
                        (c, ph) =>
                        {
                            var cad = Generators.Counterpoint.Cadences.CadencePlanner.Plan(
                                c, ph, fitSlots, mode, fitSettings.Cadence, baseSeed, cantusSounds: fitSounds,
                                lastSonorityMajorThirdShare: lastSonorityMajorThirdShare, lastBassWays: lastBassWays,
                                lastCloseProcedure: lastCloseProcedure, lastThirdVoice: lastThirdVoice, experiments: cadenceExperiments, style: cadenceProfile, lowestNoteOfTheStyle: ranges.LowestNote, fullStopPhrases: FullStopsOf(c, ph));
                            var imi = Generators.Counterpoint.Imitation.ImitationPlanner.Plan(
                                c, ph, fitSlots, mode, fitSettings.Imitation, baseSeed,
                                cantusSounds: fitSounds, cantusVoice: fitRole,
                                cadencePlans: cad, pointLayout: fitLayout, cantusSideFree: cantusSideFree, style: pointsStyle, soggetti: soggetti);
                            var rel = Generators.Counterpoint.Imitation.InteriorCadenceRelease.Release(
                                cad, imi, c, ph, fitLayout, fitSlots.Count, out _, out _);
                            return (rel, imi);
                        });
                    ProbeInnerCadencesFitted?.Invoke(fitted.Summary);
                    if (fitted.Summary.Clashing > 0)
                        TraceLogger.LogInspectorEvent("FreeFabric",
                            $"C111 cadences inside points: {fitted.Summary.Interior}, "
                            + $"{fitted.Summary.Clashing} clashing with a soggetto tone at the arrival — "
                            + $"moved one semibreve {fitted.Summary.MovedOne}, two {fitted.Summary.MovedTwo}, "
                            + $"three or more {fitted.Summary.MovedThreeOrMore}; no place {fitted.Summary.Unmoved} "
                            + "(the clashing voice ends its statement before the arrival instead).");
                    if (!ReferenceEquals(fitted.Plan, intentFormPlan))
                    {
                        intentFormPlan = fitted.Plan;
                        cfEvents = fitted.Events.ToList();
                        phraseTuples = fitted.Phrases.Select(p => (p.Start, p.End)).ToList();
                        cfPhraseSpans = fitted.Phrases
                            .Select(p => new FreeVoicePhrasePlanner.PhraseBoundary(p.Start, p.End))
                            .ToList();
                    }
                }
                // Ruling C201 (2026-12-23): the opening in two pairs, at the style's share
                // (Lassus's; 0 in every other style). The upper pair's duo is written first, its
                // copy an octave lower follows for the lower pair, the upper pair is written on
                // over the copy, and all of it stands as music already composed; the opening
                // takes the place of the plan's first section.
                // Only a whole piece composed at one go from its own plan, as C200's additions.
                Generators.Counterpoint.Imitation.PairedOpening.Written? opening = null;
                var beforeTheOpening = (Line: cfEvents, Phrases: phraseTuples, Spans: cfPhraseSpans, Total: freeFabricTotal);
                if (realization is not null && imitationProfile is { PairedOpeningShare: > 0 } openings
                    && ByLengthPitchTogetherWriting.InForce is not null && composedCantus && soundingChant is null && drone is null
                    && standingMaterial is not { Count: > 0 } && continueAfterChange is null && freeFabricTotal is not null
                    && pointLayout is null && plannedRunIntents is null && freeSlots.Count == 4 && phraseTuples.Count > 1
                    && Generators.Counterpoint.Imitation.PairedOpening.DrawnFor(baseSeed, openings.PairedOpeningShare))
                {
                    long firstSectionEnds = (long)phraseTuples[1].Start;
                    var firstSection = cfEvents.Where(e => e.StartChronons < firstSectionEnds).ToList();
                    var soggetto = soggetti is { Count: > 0 } && soggetti[0] is { } named ? named
                        : firstSection.Take(Math.Min(firstSection.Count - 1, soggettoTones)).Select(e => e.Pitch).ToList();
                    int duosAsked = 0, goingOnAsked = 0;
                    Generators.Counterpoint.Imitation.PairedOpening.ProbeTold = ProbePairedOpeningTold;
                    opening = firstSection.Count < 4 ? null : Generators.Counterpoint.Imitation.PairedOpening.Write(
                        soggetto, firstSection[^1].Pitch, freeSlots, mode,
                        baseSeed,
                        task =>
                        {
                            bool duo = task.Entries is not null;
                            if (duo) duosAsked++; else goingOnAsked++;
                            var standingVoices = new List<FixedVoiceSpec> { new("Cantus", task.Line, JudgePairwise: true, Sounding: false) };
                            standingVoices.AddRange(task.Standing.Select((events, i) => new FixedVoiceSpec($"Lower pair {i + 1}", events, JudgePairwise: true)));
                            var outcome = new JointVoiceSearchEngine(policy, new EngineLimits(MaxSteps: 60_000L, MaxPlacementsPerPhrase: 200),
                                timeGovernor: timeGovernor).Solve(new JointVoiceSearchRequest(
                                    standingVoices, task.Voices, new List<(ulong Start, ulong End)> { task.Span }, mode, weights, baseSeed,
                                    CadencePlans: task.Cadences, ImitationPlans: task.Entries is null ? null : new[] { task.Entries },
                                    MelodicProfile: melodicProfile,
                                    // Neither close is a close of the piece: what the style asks of the last sonority is not asked here.
                                    SonorityProfile: sonorityProfile is null ? null : sonorityProfile with
                                    { LastSonorityOtherTonesRefused = false, LastSonorityUnplannedMajorThirdRefused = false },
                                    FigureVocabulary: figureVocabulary,
                                    CantusSideFree: cantusSideFree,
                                    SeedIncrement: task.Writing,
                                    Kept: task.Kept,
                                    ParallelPerfectRefusedOutright: sonorityProfile?.ParallelFifthsAndOctavesRefusedUnderNoteByNote ?? false));
                            ProbePairedOpeningTold?.Invoke(outcome is JointVoiceSearchDeadEnd lost
                                ? $"{(duo ? $"duo {duosAsked}" : $"going on {goingOnAsked}")} lost at {lost.VoiceName}, onset {lost.OnsetIndex + 1} ({lost.Cause}{(duo ? "" : "; " + lost.HotSpot?.Describe())})"
                                : duo ? $"duo {duosAsked} written" : $"going on {goingOnAsked} written");
                            return outcome as JointVoiceSearchSuccess;
                        });
                    if (opening is { } laid)
                    {
                        var (line, spans) = Generators.Counterpoint.Imitation.PairedOpening.InPlaceOfTheFirstSection(cfEvents, phraseTuples, laid);
                        freeFabricTotal = (ulong)((long)freeFabricTotal.Value + (long)spans[1].Start - firstSectionEnds);
                        cfEvents = line;
                        phraseTuples = spans;
                        cfPhraseSpans = spans.Select(p => new FreeVoicePhrasePlanner.PhraseBoundary(p.Start, p.End)).ToList();
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Opening in two pairs: {freeSlots[laid.Upper[0]].Name} begins and {freeSlots[laid.Upper[1]].Name} answers "
                            + $"{laid.EntryBars} bar(s) later, {Math.Abs(laid.Interval)} semitones {(laid.Interval < 0 ? "lower" : "higher")}; their duo closes at bar {laid.DuoBars}, "
                            + $"where {freeSlots[laid.Lower[0]].Name} and {freeSlots[laid.Lower[1]].Name} take it up an octave lower, to bar {laid.Bars} "
                            + $"({duosAsked} duo(s) and {goingOnAsked} way(s) of going on over the lower pair tried; the plan's first section had {firstSectionEnds / checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE)} bars).");
                    }
                    else
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"The piece was to open in two pairs, and none could be written ({duosAsked} duo(s) and {goingOnAsked} way(s) of going on over the lower pair tried); it opens as planned.");
                    ProbePairedOpening?.Invoke(opening);
                    ProbePairedOpeningTold?.Invoke(opening is { } o
                        ? $"laid: duo {o.DuoBars} bars, entries {o.EntryBars} apart, interval {o.Interval}, close {o.CloseTone}, leader {freeSlots[o.Upper[0]].Name}" : $"none laid; soggetto {string.Join(" ", soggetto)}, close {firstSection[^1].Pitch}, ranges {string.Join(" ", freeSlots.Select(f => f.Window.Lowest + "-" + f.Window.Highest))}");
                }
                // C204 thirty-first amendment (Gesualdo's; 0 in every other style): how many voices begin
                // the piece, drawn once for it; only a whole piece composed at one go from its own plan.
                // The distances are those of the piece as it sounds: a section sung at half the note values has twice as many bars for them.
                var openingPlaces = opening is null && realization is not null && ByLengthPitchTogetherWriting.InForce is not null && composedCantus
                    && soundingChant is null && drone is null && standingMaterial is not { Count: > 0 } && continueAfterChange is null
                    && freeFabricTotal is not null && pointLayout is null && plannedRunIntents is null && phraseTuples.Count > 1
                    ? Generators.Counterpoint.Imitation.PieceOpening.Drawn(baseSeed, pointsStyle, freeSlots,
                        slow: Generators.Counterpoint.Figures.SectionPaces.BeginsSlow(ByLengthPitchTogetherWriting.SectionPaceShares, baseSeed), mode: mode)
                    : null;
                IReadOnlyList<int?>? voicesFirstNotes = null;   // C204 thirty-second amendment: the degrees drawn for the voices' first notes
                // Ruling C207: the top voice's high points, chosen before the cadences and the
                // statements of the soggetto, which are laid under them.
                // C207 second amendment (2026-12-27): the voice they were chosen for, the plan as first
                // chosen, how often they have been chosen again, and where the search was first stuck.
                int highPointVoice = -1, highPointChoices = 0;
                IReadOnlyList<int>? highPointsAsFirstChosen = null;
                JointVoiceSearchDeadEnd? firstStuck = null;
                if (composedCantus && soundingChant is null && ByLengthPitchTogetherWriting.InForce is not null
                    && melodicProfile is { TopVoiceCeilingStrength: > 0 } && freeSlots.Count > 1)
                {
                    int top = Enumerable.Range(0, freeSlots.Count)
                        .OrderByDescending(i => freeSlots[i].Window.Lowest + freeSlots[i].Window.Highest).First();
                    if (freeSlots[top].Above)
                    {
                        var range = freeSlots[top].Window with { Highest = Generators.Counterpoint.Designs.TopVoiceHighPoints.HighestNote(freeSlots[top].Window, mode) };
                        highPointVoice = top;
                        highPointsAsFirstChosen = Generators.Counterpoint.Designs.TopVoiceHighPoints.Draw(
                            baseSeed, phraseTuples.Select(p => p.End - p.Start).ToArray(), range, mode, melodicProfile);
                        freeSlots[top] = freeSlots[top] with { Window = range, HighestByPhrase = highPointsAsFirstChosen };
                        TraceLogger.LogInspectorEvent("CounterpointAgents", $"High points of {freeSlots[top].Name}, phrase by phrase: {HighPointsTold(freeSlots[top])}.");
                    }
                }
                ProbeHighPoints?.Invoke(freeSlots, phraseTuples);
                IReadOnlyList<VoiceEvent> workingCf = cfEvents;
                bool closesRetuned = false;
                var cantusModifications = new List<string>();
                var modificationState = new Dictionary<int, (int Original, HashSet<int> Tried)>();
                bool cantusSuggestionDeclined = false;
                Generators.Counterpoint.CantusToneSuggestion? pendingSuggestion = null;
                // The hot-spot advisor (C118): the changes the user accepted at
                // earlier dead ends of this seed, applied before the search. A
                // changed tone remembers its pitch as given and the pitch it
                // took, so no later suggestion offers either again.
                if (chantAsGiven && givenToneChanges is { Count: > 0 })
                {
                    var changed = workingCf.ToList();
                    foreach (var change in givenToneChanges)
                    {
                        int gi = change.NoteNumber - 1;
                        if (gi < 0 || gi >= changed.Count) continue;
                        int asGiven = modificationState.TryGetValue(gi, out var prior) ? prior.Original : changed[gi].Pitch;
                        var tone = changed[gi] with { Pitch = change.ToPitch };
                        if (tone.Provenance.HasSource)
                            tone = tone with { Provenance = tone.Provenance with { Relation = SourceRelationKind.ModifiedAtDeadEnd } };
                        changed[gi] = tone;
                        modificationState[gi] = (asGiven, new HashSet<int>(
                            (prior.Tried ?? new HashSet<int>()).Append(asGiven).Append(change.ToPitch)));
                        string line = $"Cantus tone changed at the user's word (accepted at an earlier dead end): "
                            + $"note {change.NoteNumber} {change.FromPitch}→{change.ToPitch}.";
                        cantusModifications.Add(line);
                        TraceLogger.LogInspectorEvent("CounterpointAgents", line);
                    }
                    workingCf = changed;
                }
                JointVoiceSearchSuccess success;
                // D508 fourth amendment: the plans of the attempt that succeeded, kept for the tree.
                IReadOnlyList<Generators.Counterpoint.Cadences.CadencePlanEntry>? recordedCadences = null;
                IReadOnlyList<Generators.Counterpoint.Imitation.ImitationPlanEntry>? recordedImitation = null;
                // C124 second amendment: the user's own notes per free slot, put back
                // into the voice's events when the piece (or the incomplete one) is
                // assembled.
                Dictionary<int, List<VoiceEvent>> userEventsBySlot = new();
                // C146 first amendment (2026-11-19 night): the close written again with
                // another way of the lowest voice when the planned last major third was
                // lost — the first writing, kept to stand if every way loses it, the
                // style's ways as drawn, the ways tried, the order asked of the planner.
                JointVoiceSearchSuccess? closeFirstWriting = null;
                IReadOnlyList<Generators.Counterpoint.Cadences.CadencePlanEntry>? closeFirstCadences = null;
                IReadOnlyList<Generators.Counterpoint.Imitation.ImitationPlanEntry>? closeFirstImitation = null;
                Generators.Counterpoint.Cadences.LastBassWays? lastBassWaysAsDrawn = null;
                var closeWaysTried = new List<int>();
                IReadOnlyList<int>? closeWayOrderAsked = null;
                bool closeWritingsDone = false;
                // Ruling C151 (the seed's increments from the failure point): the music kept
                // before the failing phrase, the phrase it ends before, the increments the seed
                // has taken, and whether they are spent.
                KeptMusic? incrementKept = null;
                int keptBeforePhrase = -1;
                int seedIncrements = 0;
                // C204 thirtieth amendment: the phrases the search could not go on from with a formula of
                // the style's own at their cadence: written again without one.
                var phrasesWithoutAFormula = new HashSet<int>();
                bool seedIncrementsSpent = false;
                var incrementManner = ProbeSeedIncrementManner ?? SeedIncrementManner.NotesThenPlans;
                int incrementLimit = ProbeSeedIncrementLimit > 0 ? ProbeSeedIncrementLimit : SeedIncrementLimit;
                for (int attempt = 0; ; attempt++)
                {
                    // Ruling C151: the seed the plans and the search draw from — the originating
                    // seed, or that seed incremented where this increment draws the plans anew
                    // (the second half of the increments). An increment of the notes alone leaves
                    // the seed as given and enters the search beside it (the request's
                    // SeedIncrement). No increment: the seed, byte-identical.
                    bool plansDrawnAnew = seedIncrements > 0 && !seedIncrementsSpent
                        && (incrementManner == SeedIncrementManner.PlansAsWell
                            || (incrementManner == SeedIncrementManner.NotesThenPlans && seedIncrements > incrementLimit / 2));
                    long drawSeed = plansDrawnAnew
                        ? unchecked(baseSeed + (long)0x9E3779B97F4A7C15UL * seedIncrements)
                        : baseSeed;
                    var fixedVoices = new List<FixedVoiceSpec>
                    {
                        // The cantus is the rhythm-bearer and — when it sounds —
                        // a full pair-judging participant; with a composed
                        // cantus voice it is the C21 scaffold, heard by nothing
                        // (the cantus voice sounds in its place). The drone
                        // sounds only in the sonority measurement (C9-27).
                        new("Cantus", workingCf, JudgePairwise: true, Sounding: !composedCantus),
                    };
                    if (drone is not null)
                        fixedVoices.Add(new FixedVoiceSpec("Drone", drone.Events, JudgePairwise: false));

                    // Ruling C124 second amendment (2026-11-08): the voices the user
                    // changed by hand. Each given note a change touches is the
                    // user's for that voice: its notes there sound as a given voice
                    // (heard and judged by every other voice, taking no rank) and the
                    // free voice rests there; they go back into the voice's own
                    // channel when the piece is assembled.
                    var userOwned = new IReadOnlyCollection<int>?[freeSlots.Count];
                    userEventsBySlot = new Dictionary<int, List<VoiceEvent>>();
                    if (continueAfterChange?.UserNotes is { Count: > 0 } userNotes)
                        foreach (var un in userNotes)
                        {
                            if (un.Slot < 0 || un.Slot >= freeSlots.Count) continue;
                            var (owned, events) = UserOwnedGivens(un, workingCf);
                            if (owned.Count == 0) continue;
                            userOwned[un.Slot] = owned;
                            userEventsBySlot[un.Slot] = events;
                            if (events.Count > 0)
                                fixedVoices.Add(new FixedVoiceSpec($"{freeSlots[un.Slot].Name} (yours)", events,
                                    JudgePairwise: true, Sounding: true, UserNotes: true));
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"C124: {freeSlots[un.Slot].Name} stands as the user left it at cantus note(s) "
                                + string.Join(", ", owned.OrderBy(g => g).Select(g => g + 1))
                                + $" ({events.Count} note(s)); the other voices are written around it.");
                        }
                    // Ruling C224 stage 2 (2027-01-01): where the user set rests in a voice's
                    // staff the voice is silent. Each given note that lies wholly inside such
                    // a stretch is a rest of that voice, as a given note the user owns is,
                    // with no notes of his there.
                    if (voicesSilent is { Count: > 0 })
                        for (int slot = 0; slot < freeSlots.Count; slot++)
                        {
                            var silent = SilentGivens(voicesSilent, freeSlots[slot].Above, freeSlots[slot].StackIndex, workingCf);
                            if (silent.Count == 0) continue;
                            userOwned[slot] = userOwned[slot] is { } already ? already.Union(silent).ToList() : silent;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"C224: {freeSlots[slot].Name} is silent at given note(s) "
                                + string.Join(", ", silent.OrderBy(g => g).Select(g => g + 1)) + ", where rests are set in its staff.");
                        }
                    // C126 step 3: the material standing in the span of the score the
                    // agent is applied to — heard and judged by every voice, taking no
                    // register rank (as the user's own notes are), never written.
                    if (standingMaterial is { Count: > 0 })
                        fixedVoices.AddRange(standingMaterial);
                    // C159: the sounding melody, heard and judged by every written voice, every
                    // attack of it a column, taking no register rank (as standing material does).
                    if (soundingChant is { Count: > 0 })
                        fixedVoices.Add(new FixedVoiceSpec("Chant", soundingChant,
                            JudgePairwise: true, Sounding: true, UserNotes: true));

                    // Rulings C19/C20: the cadence plans — the FLORID path only
                    // (1:1 outputs are pinned by tests and keep their rule-governed
                    // closes). Practice defaults; the values are user-settable data
                    // per the playground philosophy (C20.6). Plans are recomputed
                    // from the working chant so they always match what sounds.
                    Generators.Counterpoint.Cadences.CadencePlanner.SuspensionsTooShort = 0;
                    // Ruling C222 (2026-12-31): the notes that stand on the page (a melody in the
                    // score, other standing voices, the user's own notes), for the cadence form of
                    // C180's tenth amendment, which is laid only where its fixed tones agree with them.
                    Generators.Counterpoint.Cadences.CadencePlanner.NotesOnThePage = fixedVoices.Skip(1)
                        .Where(v => v.Sounding && v.JudgePairwise && v.Events.Count > 0).Select(v => v.Events).ToList();
                    var cadencePlans = realization is not null
                        ? Generators.Counterpoint.Cadences.CadencePlanner.Plan(
                            workingCf, phraseTuples, freeSlots, mode,
                            Generators.Counterpoint.CounterpointPlanSettings.Current.Cadence,
                            drawSeed, cantusSounds: !composedCantus,
                            lastSonorityMajorThirdShare: lastSonorityMajorThirdShare, lastBassWays: lastBassWays,
                                lastCloseProcedure: lastCloseProcedure, lastThirdVoice: lastThirdVoice, experiments: cadenceExperiments, style: cadenceProfile, lowestNoteOfTheStyle: ranges.LowestNote, fullStopPhrases: FullStopsOf(workingCf, phraseTuples))
                        : null;
                    // C201: the opening's cadence stands already, in the first section's place.
                    if (opening is not null && cadencePlans is not null) cadencePlans = opening.Cadences(cadencePlans);
                    // Ruling C139 third amendment: cadence suspensions not staged
                    // because the melody's notes before the close are shorter than
                    // a semibreve — a figure that does not fit, reported (C140).
                    int tooShort = Generators.Counterpoint.Cadences.CadencePlanner.SuspensionsTooShort;
                    if (attempt == 0 && tooShort > 0)
                    {
                        var listOrder = FigureMisfitOrder();
                        int askAt = IndexOfOption(listOrder, Generators.Counterpoint.FigureMisfitOption.AskInAmanuensisMode);
                        int forgoAt = IndexOfOption(listOrder, Generators.Counterpoint.FigureMisfitOption.ForgoFigure);
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"When a Figure Does Not Fit: {tooShort} cadence suspension(s) are left out because the "
                            + "given melody's two notes before the close are shorter than a semibreve (the close "
                            + "keeps its grade)"
                            + (askAt >= 0 && (forgoAt < 0 || askAt < forgoAt)
                                ? "; the agent's list says to stop and ask you there, but the amanuensis mode is not built yet."
                                : "."));
                    }
                    // Ruling C139 second amendment: a staged suspension stands
                    // only where its tones fit the standing notes the planner
                    // does not read (every given voice but the cantus itself,
                    // which the planner tests where it sounds).
                    if (cadencePlans is { Count: > 0 } && !ProbeSuspensionsUntested)
                    {
                        var standingNotes = fixedVoices.Skip(ProbeCadenceMelodyTested ? 0 : 1)
                            .Where(v => v.Sounding && v.JudgePairwise && v.Events.Count > 0)
                            .Select(v => v.Events).ToList();
                        if (standingNotes.Count > 0)
                        {
                            var cadenceOptions = Generators.Counterpoint.CounterpointPlanSettings.Current.Cadence;
                            var plainPlans = Generators.Counterpoint.Cadences.CadencePlanner.Plan(
                                workingCf, phraseTuples, freeSlots, mode,
                                cadenceOptions with { SuspensionsAtFullGrades = false },
                                drawSeed, cantusSounds: !composedCantus,
                                lastSonorityMajorThirdShare: lastSonorityMajorThirdShare, lastBassWays: lastBassWays,
                                lastCloseProcedure: lastCloseProcedure, lastThirdVoice: lastThirdVoice, experiments: cadenceExperiments, style: cadenceProfile, lowestNoteOfTheStyle: ranges.LowestNote, fullStopPhrases: FullStopsOf(workingCf, phraseTuples));
                            cadencePlans = Generators.Counterpoint.Cadences.CadencePlanner
                                .FitSuspensionsToSoundingVoices(cadencePlans, plainPlans, workingCf,
                                    standingNotes, out int suspensionsKept, out int suspensionsDropped);
                            if (attempt == 0)
                            {
                                ProbeSuspensionsFitted?.Invoke(suspensionsKept, suspensionsDropped);
                                // C140 sixth amendment: at a cadence only two of the
                                // list's options apply (its place is the chant's; the
                                // other three are not built for cadences): leave the
                                // suspension out, or stop and ask, whichever stands
                                // first in the agent's list.
                                var order = FigureMisfitOrder();
                                int ask = IndexOfOption(order, Generators.Counterpoint.FigureMisfitOption.AskInAmanuensisMode);
                                int forgo = IndexOfOption(order, Generators.Counterpoint.FigureMisfitOption.ForgoFigure);
                                bool asks = ask >= 0 && (forgo < 0 || ask < forgo);
                                if (suspensionsKept + suspensionsDropped > 0)
                                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                                        $"Cadence suspensions: {suspensionsKept} fit the notes standing there and stand; "
                                        + $"{suspensionsDropped} do not fit and are left out (the close keeps its grade)"
                                        + (asks && suspensionsDropped > 0
                                            ? "; the agent's list says to stop and ask you there, but the amanuensis "
                                              + "mode is not built yet."
                                            : "."));
                            }
                        }
                    }
                    // Rulings C20/C23: the points of imitation — the FLORID
                    // path only, like the cadence plans. The chant is the
                    // soggetto source in both modes; the cantus voice's role
                    // names the composed cantus slot.
                    var cantusRole = composedCantus && paraphraseSlotIndex >= 0
                        ? new Generators.Counterpoint.Imitation.CantusVoiceRole(paraphraseSlotIndex)
                        : null;
                    // Ruling C203: under By length pitch together every section is a point of its own;
                    // where the style's late statements run on through its cadence, the voices
                    // stating there leave the cadence to the others, as inside a point (C109).
                    var ownLayout = pointLayout is null && composedCantus && ByLengthPitchTogetherWriting.InForce is not null
                        && imitationProfile?.StatementsRunPastTheCadence == true
                        ? new Generators.Counterpoint.Imitation.ImitationPointLayout(
                            Enumerable.Range(0, phraseTuples.Count).ToList(), Array.Empty<int>(),
                            Array.Empty<Generators.Counterpoint.Imitation.SoggettoImitationDesign?>())
                        : null;
                    var imitationPlans = realization is not null
                        ? Generators.Counterpoint.Imitation.ImitationPlanner.Plan(
                            workingCf, phraseTuples, freeSlots, mode,
                            Generators.Counterpoint.CounterpointPlanSettings.Current.Imitation,
                            drawSeed, cantusSounds: !composedCantus,
                            cantusVoice: cantusRole,
                            // C72: at an elided boundary the eliding voice
                            // must avoid the previous cadence plan's roles.
                            cadencePlans: cadencePlans,
                            pointLayout: pointLayout, cantusSideFree: cantusSideFree,
                            style: pointsStyle,
                            statementsRunPastTheCadence: ownLayout is not null, soggetti: soggetti,
                            openingPlaces: openingPlaces)
                        : null;
                    // Ruling C169 first amendment (2026-12-05, his "the use of blocks should be
                    // at the discretion of the user"): where he chose a chordal block at a phrase
                    // the sounding melody opens in long even notes, the block takes the place of
                    // the point of imitation there; the point is taken out before every plan that
                    // reads the points is drawn.
                    // C201: and so do its entries.
                    if (opening is not null && imitationPlans is not null) imitationPlans = opening.Points(imitationPlans);
                    // C204 thirty-first amendment: a piece every voice begins has no first point.
                    if (openingPlaces is not null && imitationPlans is not null)
                        imitationPlans = Generators.Counterpoint.Imitation.PieceOpening.PointsFor(openingPlaces, imitationPlans);
                    var blockOpenings = realization is not null ? ChosenBlockOpenings(workingCf, phraseTuples) : null;
                    if (imitationPlans is { Count: > 0 } && blockOpenings is { Count: > 0 })
                        imitationPlans = imitationPlans.Where(pt => blockOpenings.All(o => o.Phrase != pt.Phrase)).ToList();
                    // Ruling C109: a cadence inside a point is made by the
                    // voices free to make it — the voices stating the soggetto
                    // or resting before an entry there lose their roles.
                    IReadOnlyList<IReadOnlyCollection<int>>? singingThrough = null;
                    if ((pointLayout ?? ownLayout) is { } releaseLayout && cadencePlans is { Count: > 0 }
                        && imitationPlans is { Count: > 0 })
                    {
                        cadencePlans = Generators.Counterpoint.Imitation.InteriorCadenceRelease
                            .Release(cadencePlans, imitationPlans, workingCf, phraseTuples,
                                releaseLayout, freeSlots.Count, out var released, out singingThrough);
                        if (attempt == 0 && released.InteriorCadences + released.PointEndsCrossed > 0)
                            TraceLogger.LogInspectorEvent("FreeFabric",
                                $"C109 cadences inside points: {released.InteriorCadences} — "
                                + $"{released.Untouched} made by every voice, {released.Thinned} by "
                                + "fewer (the voices stating the soggetto or resting before an entry "
                                + $"sing on), {released.Dropped} with no close (under two voices "
                                + $"free); points whose last entry sings on past their close: "
                                + $"{released.PointEndsCrossed}.");
                        // Probe (2026-11-04, how far a cadence inside a point
                        // must move to clear the soggetto): the first attempt's
                        // form plan, and a way to plan the cadences, the
                        // entries and the release for a moved scaffold exactly
                        // as this attempt does. Null in production.
                        if (attempt == 0 && ProbeCadenceMoveContext is not null && intentFormPlan is not null)
                        {
                            var probeSettings = Generators.Counterpoint.CounterpointPlanSettings.Current;
                            var probeRole = cantusRole;
                            var probeLayout = releaseLayout;
                            var probeSlots = freeSlots.ToList();
                            bool probeSounds = !composedCantus;
                            ProbeCadenceMoveContext(new CadenceMoveProbeContext(
                                intentFormPlan, mode, drawSeed, workingCf, phraseTuples,
                                (c, ph) =>
                                {
                                    var cad = Generators.Counterpoint.Cadences.CadencePlanner.Plan(
                                        c, ph, probeSlots, mode, probeSettings.Cadence, drawSeed, cantusSounds: probeSounds,
                                        lastSonorityMajorThirdShare: lastSonorityMajorThirdShare, lastBassWays: lastBassWays,
                                lastCloseProcedure: lastCloseProcedure, lastThirdVoice: lastThirdVoice, experiments: cadenceExperiments, style: cadenceProfile, lowestNoteOfTheStyle: ranges.LowestNote, fullStopPhrases: FullStopsOf(c, ph));
                                    var imi = Generators.Counterpoint.Imitation.ImitationPlanner.Plan(
                                        c, ph, probeSlots, mode, probeSettings.Imitation, drawSeed,
                                        cantusSounds: probeSounds, cantusVoice: probeRole,
                                        cadencePlans: cad, pointLayout: probeLayout, cantusSideFree: cantusSideFree, style: pointsStyle, soggetti: soggetti);
                                    var rel = Generators.Counterpoint.Imitation.InteriorCadenceRelease.Release(
                                        cad, imi, c, ph, probeLayout, probeSlots.Count, out _, out _);
                                    return (rel, imi);
                                }));
                        }
                        // Probe (the C109 slowdown): a close whose closing
                        // tones would sound a dissonance against a soggetto
                        // tone pinned at its arrival takes another degree,
                        // and the plans are made again from the new scaffold.
                        if (ProbeConsonantCloses && !closesRetuned)
                        {
                            closesRetuned = true;
                            var retunedCf = RetuneDissonantCloses(workingCf, phraseTuples, freeSlots, mode,
                                drawSeed, !composedCantus, imitationPlans, releaseLayout, cadenceProfile,
                                out int retunedCount, out int unresolvedCount);
                            ProbeClosesRetuned?.Invoke(retunedCount, unresolvedCount);
                            if (retunedCf is not null)
                            {
                                workingCf = retunedCf;
                                attempt = -1;
                                continue;
                            }
                        }
                    }
                    // Probe (2026-11-15 night, his "yes, build it and measure
                    // again"): at every close but the piece's last, each voice
                    // that is neither the cantizans nor the basizans sings
                    // through the close with this probability (Palestrina: a
                    // voice outside the cadence holds through the arrival's
                    // semibreve 30.3% of the time at a phrase's end). It loses
                    // its planned closing tone and no close rule binds it.
                    // Ruling C154: the ByLengthPitchTogether technique carries its own share
                    // and its own word on the bar's middle (ByLengthPitchTogetherWriting.InForce);
                    // the first technique's are the test switches' values, 0 and false.
                    // Ruling C180 sixth amendment (an experiment, 0 as shipped): a voice whose
                    // statement in the next point begins before this close's last bar (its
                    // head over the last bar but one) takes no part in the close: it loses
                    // its planned closing tone there and sings through.
                    if ((ByLengthPitchTogetherWriting.InForce?.LeadingEntryBeginsBeforeTheArrivalShare ?? 0.0) > 0
                        && cadencePlans is { Count: > 0 } && imitationPlans is { Count: > 0 })
                    {
                        var enteringEarly = new Dictionary<int, HashSet<int>>();
                        foreach (var point in imitationPlans)
                            foreach (var e in point.Entries)
                                if (e.Pins.Any(pin => pin.GivenIndex < point.FirstGivenIndex - 1))
                                {
                                    if (!enteringEarly.TryGetValue(point.Phrase - 1, out var slots))
                                        enteringEarly[point.Phrase - 1] = slots = new HashSet<int>();
                                    slots.Add(e.Slot);
                                }
                        if (enteringEarly.Count > 0)
                        {
                            cadencePlans = cadencePlans.Select(entry => enteringEarly.TryGetValue(entry.Phrase, out var slots)
                                ? entry with { Voices = entry.Voices.Where(v => !slots.Contains(v.Slot)).ToList() }
                                : entry).ToList();
                            var throughEarly = new List<IReadOnlyCollection<int>>();
                            for (int q = 0; q < phraseTuples.Count; q++)
                            {
                                IReadOnlyCollection<int> through = singingThrough is not null && q < singingThrough.Count
                                    ? singingThrough[q] : Array.Empty<int>();
                                throughEarly.Add(enteringEarly.TryGetValue(q, out var slots)
                                    ? through.Concat(slots).Distinct().ToArray() : through);
                            }
                            singingThrough = throughEarly;
                        }
                    }
                    double closeSingThroughShare = ByLengthPitchTogetherWriting.InForce?.CloseSingThroughShare
                        ?? ProbeCloseSingThroughShare;
                    bool closeOpensAtBarMiddle = ByLengthPitchTogetherWriting.InForce?.CloseOpensAtBarMiddle
                        ?? ProbeCloseOpensKernel;
                    // C156 eighth amendment: the voices that sing through a close because
                    // they state a soggetto there, before the draw below frees others.
                    var singingThroughWithASoggetto = singingThrough;
                    if (closeSingThroughShare > 0 && cadencePlans is { Count: > 0 })
                    {
                        var throughLists = new List<IReadOnlyCollection<int>>();
                        for (int q = 0; q < phraseTuples.Count; q++)
                            throughLists.Add(singingThrough is not null && q < singingThrough.Count
                                ? singingThrough[q] : Array.Empty<int>());
                        var thinnedPlans = new List<Generators.Counterpoint.Cadences.CadencePlanEntry>();
                        foreach (var entry in cadencePlans)
                        {
                            int q = entry.Phrase;
                            if (q < 0 || q >= phraseTuples.Count - 1) { thinnedPlans.Add(entry); continue; }
                            var draw = new Random(unchecked((int)drawSeed * 7919 + q * 104729 + 17));
                            // C180 third amendment: while the lowest voice may be planned as
                            // the voice stepping down under the held tone, that voice is one
                            // of the two that make the cadence and keeps its part too.
                            bool steppingLowestKept = (cadenceProfile?.LowestVoiceStepsDownUnderTheSuspensionShare ?? 0) > 0;
                            // C200 first amendment (Lassus's): the inner voice planned to step down
                            // and the voice on the third beside it keep theirs too.
                            bool innerStepKept = (cadenceProfile?.InnerVoiceStepsDownUnderTheSuspensionShare ?? 0) > 0;
                            var kernel = entry.Voices
                                .Where(v => v.Role == Generators.Counterpoint.Cadences.CadenceRole.Cantizans
                                    || v.Role == Generators.Counterpoint.Cadences.CadenceRole.Basizans
                                    || (steppingLowestKept && v.Role == Generators.Counterpoint.Cadences.CadenceRole.StepClose)
                                    || (innerStepKept && v.Yielding))
                                .Select(v => v.Slot).ToHashSet();
                            var freed = new HashSet<int>(throughLists[q]);
                            for (int s = 0; s < freeSlots.Count; s++)
                                if ((ProbeCloseSingThroughKernelToo || !kernel.Contains(s)) && draw.NextDouble() < closeSingThroughShare)
                                    freed.Add(s);
                            throughLists[q] = freed.ToArray();
                            thinnedPlans.Add(entry with { Voices = entry.Voices.Where(v => !freed.Contains(v.Slot)).ToList() });
                            // Probe (his "yes, build number 1", 2026-11-16): a voice that keeps
                            // its part in the close arrives on its closing tone at the bar's
                            // start but may leave it at the bar's middle (SingleNote -> TwoNotes,
                            // the closing pin staying on the first minim, as C72 opens an
                            // elided close).
                            if (closeOpensAtBarMiddle)
                                thinnedPlans[^1] = thinnedPlans[^1] with
                                {
                                    Voices = thinnedPlans[^1].Voices.Select(v =>
                                    {
                                        if (v.Shapes.Count == 0) return v;
                                        int lastGiven = v.Shapes.Max(sh => sh.GivenIndex);
                                        return v with
                                        {
                                            Shapes = v.Shapes.Select(sh => sh.GivenIndex == lastGiven
                                                && sh.Shape == Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.SingleNote
                                                ? sh with { Shape = Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.TwoNotes } : sh).ToList(),
                                        };
                                    }).ToList(),
                                };
                        }
                        cadencePlans = thinnedPlans;
                        singingThrough = throughLists;
                    }
                    // Ruling C111, the fallback: a cadence inside a point that
                    // still clashes with a stated soggetto tone at its arrival
                    // (no place to move to) frees the clashing voice there —
                    // it ends its statement just before the arrival.
                    if (clearInnerCadences && cadencePlans is { Count: > 0 } && imitationPlans is { Count: > 0 })
                    {
                        imitationPlans = Generators.Counterpoint.Form.InnerCadenceFitting
                            .EndStatementsAtClashingCloses(cadencePlans, imitationPlans, workingCf, phraseTuples,
                                pointLayout!, out int ended, out int leftFirstTone);
                        if (attempt == 0)
                        {
                            ProbeStatementsEnded?.Invoke(ended, leftFirstTone);
                            if (ended + leftFirstTone > 0)
                                TraceLogger.LogInspectorEvent("FreeFabric",
                                    $"C111 statements ended before a cadence's arrival: {ended}"
                                    + (leftFirstTone > 0
                                        ? $"; left clashing, the statement's own first tone: {leftFirstTone}" : "")
                                    + ".");
                        }
                    }
                    // C203 first amendment: a voice that only fills a cadence's chord and rests
                    // there before its next statement has no part in it.
                    if (cadencePlans is { Count: > 0 } && imitationPlans is { Count: > 0 })
                        cadencePlans = Generators.Counterpoint.Imitation.ImitationPlanner
                            .WithoutThePartsOfRestingVoices(cadencePlans, imitationPlans);
                    // Ruling C72: an eliding voice RE-STRIKES its own close —
                    // its cadence plan's closing note opens (SingleNote →
                    // TwoNotes, the closing pin staying on the first minim)
                    // so the arrival still sounds and the soggetto head takes
                    // the second. Runs BEFORE the seam planner reads the
                    // cadence plans.
                    if (cadencePlans is { Count: > 0 } && imitationPlans is { Count: > 0 })
                    {
                        var firstGivenOf = new int[phraseTuples.Count];
                        for (int fp = 0; fp < firstGivenOf.Length; fp++) firstGivenOf[fp] = -1;
                        for (int g = workingCf.Count - 1; g >= 0; g--)
                        {
                            int ph = 0;
                            for (int fp = 0; fp < phraseTuples.Count; fp++)
                                if (phraseTuples[fp].Item1 <= (ulong)workingCf[g].StartChronons)
                                    ph = fp;
                                else break;
                            firstGivenOf[ph] = g;
                        }
                        cadencePlans = Generators.Counterpoint.Imitation.ElidedCloseRewriter
                            .OpenElidedCloses(cadencePlans, imitationPlans,
                                fp => fp >= 0 && fp < firstGivenOf.Length ? firstGivenOf[fp] : -1);
                    }
                    // What the imitation planner actually produced — one line,
                    // first attempt only, so a run where points plan thin (or
                    // not at all) says so in the Inspector instead of being
                    // discovered by a trace autopsy (added 2026-08-28, during
                    // the seed-1987 where-do-statements-die diagnosis).
                    if (realization is not null && attempt == 0)
                    {
                        var givenCountOf = new int[phraseTuples.Count];
                        var firstGivenIdx = new int[phraseTuples.Count];
                        for (int pi = 0; pi < firstGivenIdx.Length; pi++) firstGivenIdx[pi] = -1;
                        for (int gi = 0; gi < workingCf.Count; gi++)
                            for (int pi = phraseTuples.Count - 1; pi >= 0; pi--)
                                if ((ulong)workingCf[gi].StartChronons >= phraseTuples[pi].Start)
                                {
                                    givenCountOf[pi]++;
                                    if (firstGivenIdx[pi] < 0) firstGivenIdx[pi] = gi;
                                    break;
                                }
                        // C72: "el" marks a point whose first voice ELIDES —
                        // it holds a pin inside the previous phrase (at the
                        // close, given index gFirst − 1).
                        bool Elides(Generators.Counterpoint.Imitation.ImitationPlanEntry p) =>
                            p.Phrase > 0 && firstGivenIdx[p.Phrase] > 0
                            && p.Entries.Any(e => e.Pins.Any(
                                x => x.GivenIndex == firstGivenIdx[p.Phrase] - 1));
                        string detail = imitationPlans is { Count: > 0 }
                            ? string.Join(" · ", imitationPlans.Select(p =>
                                $"P{p.Phrase + 1}: g{givenCountOf[p.Phrase]} "
                                + $"e{p.Entries.Count} (" + string.Join("; ", p.Entries.Select(e =>
                                    $"+{e.EntryGivenIndex - firstGivenIdx[p.Phrase]} {freeSlots[e.Slot].Name}")) + ") "
                                + $"s{p.Entries.Sum(e => e.Pins.Count(x => x.StatementTone))} "
                                + $"b{p.Entries.Sum(e => e.BreathTones.Count)}"
                                + (Elides(p) ? " el" : "")))
                            : "NONE";
                        int elidingPoints = imitationPlans?.Count(Elides) ?? 0;
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Imitation plans: {imitationPlans?.Count ?? 0} point(s) of "
                            + $"{phraseTuples.Count} phrase(s), {elidingPoints} eliding "
                            + $"[g = the phrase's given notes, e = entries, each voice at its entry in given notes after the phrase's first, s = pinned statement tones, b = breath tones, el = the first voice elides into the previous close] — {detail}.");
                    }
                    // Ruling C34 item 1: the seam plans — bridges, planned
                    // rests, and the evasion draws — computed from the same
                    // working chant beside the other plans, so a C23 retry
                    // re-plans all three together. Florid path only; null
                    // once the relief rung has dropped them.
                    // Ruling C154: the ByLengthPitchTogether technique's rests at the seams lie
                    // over the options (unchanged under the first technique).
                    var seamOptions = ByLengthPitchTogetherWriting.SeamOptionsOver(
                        ProbeSeamOptions
                            // Rulings C156 and C202: the evasions and the rests are the style's.
                            ?? Generators.Counterpoint.Texture.SeamPlannerOptions.Of(textureProfile, cadenceProfile));
                    if (composedCantus)
                        seamOptions = seamOptions with
                        {
                            RestsStandBeforeStatementsShare = pointsStyle.StatementsAfterARestShare,
                        };
                    var seamPlans = realization is not null && !seamPlansDropped
                        ? Generators.Counterpoint.Texture.SeamPlanner.Plan(
                            workingCf, phraseTuples, freeSlots,
                            cadencePlans, imitationPlans,
                            seamOptions,
                            drawSeed)
                        : null;
                    // Piece C: realize the drawn evasions as cadence-pin
                    // rewrites, then RE-PLAN the seams from the evaded plans
                    // so a bridge always carries the pitch its voice actually
                    // closes on (same seed → the identical draws; only the
                    // bridge material changes).
                    if (opening is not null) seamPlans = opening.Seams(seamPlans);
                    if (seamPlans is { Count: > 0 } && cadencePlans is not null)
                    {
                        cadencePlans = Generators.Counterpoint.Cadences.CadencePlanner
                            .ApplyEvasions(cadencePlans, seamPlans, mode);
                        seamPlans = Generators.Counterpoint.Texture.SeamPlanner.Plan(
                            workingCf, phraseTuples, freeSlots,
                            cadencePlans, imitationPlans,
                            seamOptions,
                            drawSeed);
                    }
                    // Ruling C156 eighth amendment (2026-11-26): the leading note's
                    // tritone at the closes inside the piece that complete, at the
                    // style's share; the seams are planned again so that a bridge
                    // carries the tone its voice now closes on.
                    if (opening is not null) seamPlans = opening.Seams(seamPlans);
                    double leadingNoteTritoneShare = ProbeLeadingNoteTritoneShare
                        ?? cadenceProfile?.LeadingNoteTritoneShare ?? 0.0;
                    if (realization is not null && cadencePlans is { Count: > 0 } && leadingNoteTritoneShare > 0)
                    {
                        var evaded = seamPlans?.Where(s => s.Evasion is not null).Select(s => s.Boundary).ToHashSet();
                        var withTritones = Generators.Counterpoint.Cadences.CadencePlanner.PlanLeadingNoteTritones(
                            cadencePlans, workingCf, freeSlots, mode, leadingNoteTritoneShare, drawSeed,
                            cantusSounds: !composedCantus, phraseCount: phraseTuples.Count, evadedPhrases: evaded,
                            busySlotsByPhrase: singingThroughWithASoggetto, style: cadenceProfile);
                        if (!ReferenceEquals(withTritones, cadencePlans))
                        {
                            cadencePlans = withTritones;
                            // The partner keeps its part in the close: it does not sing through.
                            if (singingThrough is not null)
                            {
                                var kept = singingThrough.ToList();
                                foreach (var entry in cadencePlans)
                                    foreach (var voicePlan in entry.Voices)
                                        if (voicePlan.LeadingNoteTritonePartner && entry.Phrase >= 0 && entry.Phrase < kept.Count)
                                            kept[entry.Phrase] = kept[entry.Phrase].Where(s => s != voicePlan.Slot).ToArray();
                                singingThrough = kept;
                            }
                            if (seamPlans is { Count: > 0 })
                                seamPlans = Generators.Counterpoint.Texture.SeamPlanner.Plan(
                                    workingCf, phraseTuples, freeSlots,
                                    cadencePlans, imitationPlans,
                                    seamOptions,
                                    drawSeed);
                        }
                    }
                    // C169 first amendment: at a phrase opened by a chosen block every voice
                    // strikes with the melody, so no voice rests through the seam into it.
                    if (blockOpenings is { Count: > 0 } && seamPlans is { Count: > 0 })
                        seamPlans = seamPlans.Select(s => s.RestingSlots.Count > 0 && blockOpenings.Any(o => o.Phrase == s.Boundary + 1)
                            ? s with { RestingSlots = Array.Empty<int>() } : s).ToList();
                    // Test tap (2026-12-27): the seam plans of this attempt as they stand, with the joins drawn as evaded.
                    ProbeSeamPlans?.Invoke(seamPlans);
                    // Ruling C105: the planned suspension figures — the FLORID
                    // path only, planned last so they keep clear of every
                    // other plan's voices and given notes. C140 sixth
                    // amendment: a drawn figure that does not fit the standing
                    // notes goes down the agent's list "When a Figure Does Not
                    // Fit", and what became of each is reported.
                    var misfitTally = new Generators.Counterpoint.Suspensions.FigureMisfitTally();
                    // Ruling C154: the ByLengthPitchTogether technique plans no suspension
                    // figures (its suspensions come from its own settings).
                    bool figuresPlanned = ByLengthPitchTogetherWriting.InForce?.SuspensionFiguresPlanned
                        ?? !ProbeNoSuspensionFigures;
                    var suspensionFigures = realization is not null && figuresPlanned
                        ? Generators.Counterpoint.Suspensions.SuspensionFigurePlanner.Plan(
                            workingCf, phraseTuples, freeSlots,
                            composedCantus || workingCf.Count == 0
                                ? Array.Empty<double>()
                                : new[] { workingCf.Average(e => (double)e.Pitch) },
                            cadencePlans, imitationPlans, seamPlans,
                            Generators.Counterpoint.CounterpointPlanSettings.Current.SuspensionFigures
                                ?? Generators.Counterpoint.Suspensions.SuspensionFigurePlannerOptions.PracticeDefault,
                            drawSeed,
                            // C105 first amendment: a figure is planned only where
                            // some pitches can carry it against the standing notes.
                            // Third amendment (2026-11-18, his "yes, test against the
                            // given melody too"): the given melody counts among them
                            // whenever it sounds, so the agent's list "When a Figure
                            // Does Not Fit" comes into play in an ordinary Audit.
                            standingVoices: ProbeFiguresUntested ? null : fixedVoices
                                .Where(v => v.Sounding && v.JudgePairwise && v.Events.Count > 0)
                                .Where(v => !ProbeFiguresMelodyUntested || !ReferenceEquals(v, fixedVoices[0]))
                                .Select(v => v.Events).ToList(),
                            scalePitchClasses: mode.PitchClasses.IsDefaultOrEmpty ? null : mode.PitchClasses,
                            misfitOrder: ProbeMisfitListIgnored ? null : FigureMisfitOrder(),
                            tally: misfitTally)
                        : null;
                    if (realization is not null && attempt == 0)
                    {
                        ProbeMisfitTally?.Invoke(misfitTally);
                        if (misfitTally.Misfits > 0)
                            TraceLogger.LogInspectorEvent("CounterpointAgents", FigureMisfitReport(misfitTally, workingCf));
                    }
                    if (realization is not null && attempt == 0)
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Suspension figures planned: {suspensionFigures?.Count ?? 0} over {workingCf.Count} given notes"
                            + (suspensionFigures is { Count: > 0 }
                                ? " — " + string.Join(" · ", suspensionFigures.Take(12).Select(f =>
                                    $"g{f.GivenIndex} {freeSlots[f.HeldSlot].Name} held, {freeSlots[f.StrikerSlot].Name} strikes, {f.Interval}"))
                                  + (suspensionFigures.Count > 12 ? " …" : "")
                                : "")
                            + ".");
                    // Ruling C156 fourth amendment (2026-11-25, an experiment on a
                    // switch): the chordal blocks, planned last of all so they keep
                    // clear of every other plan, the suspension figures included.
                    // Florid path only; the style's texture profile carries the
                    // switch ("Chordal blocks planned") and the values. Dropped with
                    // the seam plans at the first relief after a dead end.
                    var blockOptions = ProbeChordalBlockOptions
                        ?? Generators.Counterpoint.Texture.ChordalBlockPlannerOptions.Of(textureProfile);
                    // Ruling C169 (2026-12-04, an experiment on its own switch, the style value
                    // "Chordal blocks placed by the sounding melody"): the moments at which
                    // the given notes that sound with the piece are struck. Under By length
                    // pitch together they are the melody's and the other staves' notes as
                    // they stand (every one, also those the search does not hear and those
                    // it joins); otherwise the standing material's.
                    List<long>? soundingAttacks = null;
                    int soundingGivenVoices = 0;
                    bool blocksAtOpenings = blockOpenings is { Count: > 0 };
                    if (blockOptions.PlanBlocks && blockOptions.BySoundingMelody || blocksAtOpenings)
                    {
                        soundingAttacks = new List<long>();
                        if (ByLengthPitchTogetherWriting.SoundingGivenAttacks is { } asStruck)
                            soundingAttacks.AddRange(asStruck);
                        else
                        {
                            if (soundingChant is not null) soundingAttacks.AddRange(soundingChant.Select(e => e.StartChronons));
                            if (standingMaterial is not null)
                                soundingAttacks.AddRange(standingMaterial.Where(f => f.Sounding)
                                    .SelectMany(f => f.Events).Select(e => e.StartChronons));
                        }
                        soundingGivenVoices = (soundingChant is { Count: > 0 } ? 1 : 0)
                            + (standingMaterial?.Count(f => f.Sounding && f.JudgePairwise && f.UserNotes) ?? 0);
                    }
                    // C169 first amendment: the blocks he chose at a phrase's opening are kept
                    // through the first relief, which gives up only the style's own blocks.
                    var chordalBlocks = realization is not null && (blockOptions.PlanBlocks && !seamPlansDropped || blocksAtOpenings)
                        ? Generators.Counterpoint.Texture.ChordalBlockPlanner.Plan(
                            workingCf, phraseTuples, freeSlots,
                            cadencePlans, imitationPlans, seamPlans, suspensionFigures,
                            seamPlansDropped ? blockOptions with { PlanBlocks = false } : blockOptions,
                            drawSeed, soundingAttacks, blockOpenings)
                        : null;
                    if (realization is not null && attempt == 0 && blocksAtOpenings
                        && Generators.Counterpoint.Texture.ChordalBlockPlanner.LastOpenings is { } openingOutcomes)
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"C169 first amendment, chordal blocks you chose at a phrase's opening: "
                            + string.Join("; ", openingOutcomes.Select(o =>
                                $"phrase {o.Phrase + 1} (given note {o.FirstGivenIndex + 1}): "
                                + (o.Placed > 0
                                    ? $"placed over {o.Placed} measure(s) in the place of the point of imitation"
                                      + (o.NotPlaced is { } shorter ? $", shorter than the melody's long notes because {shorter}" : "")
                                    : $"not placed, because {o.NotPlaced}; the point of imitation was taken out all the same")))
                            + ".");
                    if (realization is not null && attempt == 0 && blockOptions.PlanBlocks)
                    {
                        long blockLength = chordalBlocks?.Sum(b => Enumerable.Range(b.FirstGivenIndex, b.Shapes.Count)
                            .Sum(g => workingCf[g].LengthChronons)) ?? 0;
                        long pieceLength = Math.Max(1, workingCf.Sum(e => e.LengthChronons));
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Chordal blocks planned: {chordalBlocks?.Count ?? 0} over {workingCf.Count} given notes, "
                            + $"{100.0 * blockLength / pieceLength:0.#}% of the piece's length (the style asks {100 * blockOptions.TimeShare:0.#}%)"
                            + (soundingAttacks is { Count: > 0 }
                                ? ", placed by the sounding melody"
                                  + (chordalBlocks is not null && Generators.Counterpoint.Texture.ChordalBlockPlanner.LastRoom is { } room
                                      ? $" (of {room.GivenNotes} measures, in {room.ClosedByTheMelody} a sounding given note is struck off a block's attacks; "
                                        + $"of the rest {room.HeldOtherwise} are held by another plan or are a phrase's first or last measure; {room.Open} are open to a block)"
                                      : "")
                                : blockOptions.BySoundingMelody ? ", nothing sounding to place them by" : "")
                            + (chordalBlocks is { Count: > 0 }
                                ? " — " + string.Join(" · ", chordalBlocks.Take(12).Select(b =>
                                    $"given notes {b.FirstGivenIndex + 1} to {b.EndGivenIndex}"))
                                  + (chordalBlocks.Count > 12 ? " …" : "")
                                : "")
                            + ".");
                    }
                    // The engine's step and per-phrase-placement budgets were
                    // sized and measured on two-composed-voice material; the
                    // florid space multiplies per additional composed voice,
                    // so both bounds scale with the composed-voice count —
                    // the same reasoning as the engine's own rebuild-ladder
                    // scaling (2026-08-04). Two composed voices keep the
                    // measured defaults, byte-identical. Measured 2026-08-05:
                    // the C23 five-voice paraphrase texture solved 0/14 seeds
                    // at the flat budgets (PhraseWorkBudgetExhausted), so the
                    // flat budgets starve it by size, not by musical
                    // impossibility. [DESIGNER]
                    int budgetScale = Math.Max(1, freeSlots.Count - 1);
                    var limits = new EngineLimits(
                        MaxSteps: 250_000L * budgetScale,
                        // 2026-11-16, his "yes, make it the standing value in the app": a
                        // tenth of the earlier 2,000 (measured: the same pieces finish, each
                        // attempt abandoned sooner, about 8 times less work per piece).
                        // C135 first amendment (2026-11-21, his "yes, make it the standing
                        // behaviour"): this is the allowance of a phrase of up to 10 bars,
                        // a longer phrase allowed it times its length over 10
                        // (EngineLimits.PlacementsPerPhraseUpToBars, its default).
                        MaxPlacementsPerPhrase: 200 * budgetScale);
                    // Search Replay records the first attempt only — a
                    // modification retry re-solves unrecorded.
                    var engine = new JointVoiceSearchEngine(policy, limits,
                        recorder: attempt == 0 ? traceRecorder : null,
                        timeGovernor: timeGovernor);
                    // Ruling C123: the given note a continuation starts at — the
                    // one sounding keepBarsBack bars before the changed note;
                    // every voice's music before it is kept.
                    KeptMusic? keptMusic = null;
                    int keepFromGiven = -1;
                    if (keepActive && continueAfterChange is { } keepFrom)
                    {
                        long wholeNote = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                        long backTo = keepFrom.ChangedNoteStart - keepBarsBack * wholeNote;
                        for (int gi = 0; gi < workingCf.Count && workingCf[gi].StartChronons <= backTo; gi++)
                            keepFromGiven = gi;
                        if (keepFromGiven > 0)
                        {
                            // C124: an approval's kept music is FIXED — placed
                            // without judgment, its rhythm over the plans'.
                            keptMusic = new KeptMusic(StripUserOwned(keepFrom.Voices, userOwned, workingCf), keepFromGiven,
                                FixedBeforeChronons: backUp ? approvedFloor : keepFrom.ChangedNoteStart);
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"C123 continuation: the music before bar {workingCf[keepFromGiven].StartChronons / wholeNote + 1} "
                                + $"(cantus note {keepFromGiven + 1}, {keepBarsBack} bar(s) before the changed note) kept; "
                                + "the search works from there.");
                        }
                        else
                        {
                            keepActive = false;
                            keepFromGiven = -1;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                "C123 continuation: the changed note stands too near the start to keep anything; "
                                + "the whole piece is written again.");
                        }
                    }
                    // Ruling C124: after a change the search writes the changed
                    // note's bar and PreviewBars more, then stops at the first
                    // given note from there for the user's approval. The stop
                    // holds whether or not anything could be kept.
                    int writeUntilGiven = -1;
                    if (continueAfterChange is { PreviewBars: > 0 } preview)
                    {
                        long wholeNote = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                        long previewEnd = (preview.ChangedNoteStart / wholeNote + 1 + preview.PreviewBars) * wholeNote;
                        for (int gi = Math.Max(0, keepFromGiven + 1); gi < workingCf.Count; gi++)
                            if (workingCf[gi].StartChronons >= previewEnd) { writeUntilGiven = gi; break; }
                        if (writeUntilGiven >= 0)
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"C124 stretch: the search writes to the end of bar {workingCf[writeUntilGiven].StartChronons / wholeNote} "
                                + $"(cantus note {writeUntilGiven + 1}) and stops there for the user's approval.");
                    }
                    // Ruling C151: the music kept before the failing phrase.
                    if (keptMusic is null && incrementKept is not null && !seedIncrementsSpent)
                        keptMusic = incrementKept;
                    // C201: the opening stands, whatever is written again after it (the music an
                    // increment keeps holds it too).
                    keptMusic ??= opening?.Kept;
                    long writeUntilChronons = writeUntilGiven >= 0 ? workingCf[writeUntilGiven].StartChronons : long.MaxValue;
                    recordedCadences = cadencePlans; recordedImitation = imitationPlans;
                    // Ruling C179 (2026-12-07, an experiment on its own switch, the technique's
                    // value "Close planned at a line ending share"; his "Yes, implement that"):
                    // a close planned at the voices' line endings, a second voice given the
                    // opposite step. Planned last of all, so that it keeps clear of every other
                    // plan; handed to the search beside the phrases' cadence plans. Dropped with
                    // the seam plans at the first relief after a dead end.
                    // Ruling C180 second amendment (an experiment, off as shipped): at a share of
                    // the full cadences the voice whose entry begins the next point rests
                    // through the last bar or two before that entry. The rests are handed on
                    // with the cadence plans, each an entry of its own holding only the rest.
                    // C180 fifth amendment (an experiment, 0 as shipped): at a share of those
                    // entries the voice enters at the middle of a bar; the entries so changed
                    // stand in imitationPlansForSearch, the plans themselves are left as drawn.
                    var cadencePlansWithRests = cadencePlans;
                    var imitationPlansForSearch = imitationPlans;
                    double entryRestShare = ByLengthPitchTogetherWriting.InForce?.LeadingEntryRestsThroughTheCadenceShare ?? 0.0;
                    // C180 sixth amendment: an entry laid over the bar before a cadence's
                    // arrival rests before it at every such cadence.
                    bool entriesBeforeTheArrival = (ByLengthPitchTogetherWriting.InForce?.LeadingEntryBeginsBeforeTheArrivalShare ?? 0.0) > 0;
                    // C180 seventh amendment (an experiment, 0 as shipped): at a share of the
                    // cadence's own voices, the voice rests a minim after the arrival's note.
                    double restAfterTheArrivalShare = ByLengthPitchTogetherWriting.InForce?.CadenceVoiceRestsAMinimAfterTheArrivalShare ?? 0.0;
                    if (realization is not null && (entryRestShare > 0 || entriesBeforeTheArrival || restAfterTheArrivalShare > 0)
                        && !seamPlansDropped && cadencePlans is { Count: > 0 })
                    {
                        var entryRests = Generators.Counterpoint.Cadences.EntryAfterCadencePlanner.Plan(
                            workingCf, phraseTuples, freeSlots.Count,
                            cadencePlans, imitationPlans, seamPlans, suspensionFigures, chordalBlocks, userOwned,
                            entryRestShare, drawSeed,
                            ByLengthPitchTogetherWriting.InForce?.LeadingEntryBeginsAtBarMiddleShare ?? 0.0,
                            entriesBeforeTheArrival, restAfterTheArrivalShare,
                            composedCantus && pointsStyle.StatementsAfterARestShare > 0
                                ? (source, slot, bar) => Generators.Counterpoint.Imitation.ImitationPlanner.StatementFromTheMiddleOf(
                                    bar, slot, source, freeSlots[slot].Window)
                                : null);
                        if (entryRests.Rests.Count > 0)
                            cadencePlansWithRests = cadencePlans.Concat(entryRests.Rests).ToList();
                        if (entryRests.ImitationPlans is { } movedEntries)
                        {
                            imitationPlansForSearch = movedEntries;
                            recordedImitation = movedEntries;
                        }
                        if (attempt == 0)
                        {
                            var r = entryRests.Tally;
                            ProbeEntryRests?.Invoke(r);
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Leading entries resting through a full cadence: {r.Planned} of {r.FullCadences} full cadence(s) inside the piece"
                                + $" ({r.TwoBars} with two bars of rest; {r.AtBarMiddle} entering at the middle of the arrival's bar, {r.AfterTheArrivalsNote} after the arrival's note and a minim of rest, {r.BeforeTheArrival} over the bar before the arrival); not planned: {r.NotDrawn} not drawn at the style's share,"
                                + $" {r.NoPointAfter} with no entry after them, {r.LeaderInTheCadence} where that voice sings in the cadence,"
                                + $" {r.LeaderHeldOrResting} where another plan holds it or it rests already, {r.NoRoom} with no room."
                                + (restAfterTheArrivalShare > 0
                                    ? $" Voices of those cadences given a minim of rest after the arrival's note: {r.RestAfterTheArrival} of {r.CadenceVoices}"
                                      + $" ({r.RestAfterTheArrivalThenAnEntry} followed by the voice's own entry)."
                                    : ""));
                        }
                    }
                    // C204 thirty-first amendment: the voices that do not begin the piece are silent until their places.
                    if (openingPlaces is not null)
                    {
                        var opens = Generators.Counterpoint.Imitation.PieceOpening.WithItsSilences(
                            workingCf, phraseTuples, freeSlots, cadencePlansWithRests, imitationPlansForSearch, suspensionFigures, chordalBlocks,
                            openingPlaces, baseSeed);
                        cadencePlansWithRests = opens.CadencePlans;
                        imitationPlansForSearch = opens.ImitationPlans;
                        recordedImitation = opens.ImitationPlans;
                        suspensionFigures = opens.SuspensionFigures;
                        voicesFirstNotes = opens.Tally.FirstNotes;
                        if (attempt == 0)
                        {
                            ProbePieceOpening?.Invoke(opens.Tally);
                            TraceLogger.LogInspectorEvent("CounterpointAgents", "Minims each voice is silent at the piece's beginning: "
                                + string.Join(", ", freeSlots.Select((f, i) => $"{f.Name} {opens.Tally.Waits[i]}")) + ".");
                        }
                    }
                    // Ruling C184 (2026-12-13): the plans that silence a voice do not read one
                    // another; where two rests of a voice leave fewer than five minims to sing
                    // between them, they are made one rest, or one of them is taken away.
                    var seamPlansForSearch = seamPlans;
                    if (realization is not null && ByLengthPitchTogetherWriting.InForce is not null)
                    {
                        var rests = Generators.Counterpoint.Texture.RestJoiningPlanner.Plan(
                            workingCf, phraseTuples, freeSlots.Count,
                            cadencePlansWithRests, imitationPlansForSearch, seamPlans, suspensionFigures, chordalBlocks, userOwned,
                            drawSeed);
                        if (rests.Tally.TooClose > 0)
                        {
                            cadencePlansWithRests = rests.CadencePlans;
                            imitationPlansForSearch = rests.ImitationPlans;
                            seamPlansForSearch = rests.SeamPlans;
                            recordedImitation = rests.ImitationPlans;
                        }
                        if (attempt == 0)
                        {
                            ProbeRestsJoined?.Invoke(rests.Tally);
                            var j = rests.Tally;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Planned rests of one voice with fewer than {Generators.Counterpoint.Texture.RestJoiningPlanner.LeastPhraseMinims} minims to sing between them: {j.TooClose};"
                                + $" {j.Joined} made one longer rest, {j.TakenAway} with one of the two rests taken away, {j.LeftStanding} left as planned.");
                        }
                    }
                    var cadencePlansForSearch = cadencePlansWithRests;
                    double lineCloseShare = ProbeLineEndingCloseShare
                        ?? ByLengthPitchTogetherWriting.InForce?.ClosePlannedAtALineEndingShare ?? 0.0;
                    if (realization is not null && lineCloseShare > 0 && !seamPlansDropped)
                    {
                        var inForce = ByLengthPitchTogetherWriting.InForce;
                        var lineCloses = Generators.Counterpoint.Cadences.LineEndingClosePlanner.Plan(
                            workingCf, phraseTuples, freeSlots, mode,
                            cadencePlansWithRests, imitationPlansForSearch, seamPlansForSearch, suspensionFigures, chordalBlocks, userOwned,
                            new Generators.Counterpoint.Cadences.LineEndingCloseOptions(
                                lineCloseShare,
                                inForce?.ClosePlannedAtALineEndingSuspendedShare
                                    ?? Generators.Counterpoint.Cadences.LineEndingCloseShares.Suspended,
                                LineEndingCloseFit.DegreesFor(inForce?.FittedMode ?? "")),
                            drawSeed);
                        if (lineCloses.Closes.Count > 0)
                            cadencePlansForSearch = (cadencePlansWithRests ?? Array.Empty<Generators.Counterpoint.Cadences.CadencePlanEntry>())
                                .Concat(lineCloses.Closes).ToList();
                        if (attempt == 0)
                        {
                            ProbeLineEndingCloses?.Invoke(lineCloses.Tally);
                            var t = lineCloses.Tally;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Closes planned at line endings: {t.Planned} of {t.LineEndings} line ending(s)"
                                + $" ({t.Suspended} with the rising voice suspended, {t.TwoLinesEndTogether} close two lines that end together, {t.AnsweringThePhrasesClose} give one voice the step that answers the phrase's own cadence plan);"
                                + $" {t.AlreadyClosed} where that plan holds both steps already;"
                                + $" not planned: {t.NotDrawn} not drawn at the style's share, {t.VoiceHeldByAnotherPlan} where another plan holds the ending voice's bars,"
                                + $" {t.NoPartnerFree} with no second voice free, {t.NoToneFits} where no arrival tone fits.");
                        }
                    }
                    // Ruling C181 (an experiment, 0 as shipped): the bar of a cadence's
                    // sharpened note planned as two minims, the note before it the note a
                    // semitone above or the whole tone below. Read over every plan handed to
                    // the search, the closes at line endings among them; it adds tones and
                    // rhythms to plans and takes none away.
                    double sharpApproachShare = ByLengthPitchTogetherWriting.InForce?.SharpenedNoteApproachedByStepShare ?? 0.0;
                    if (realization is not null && sharpApproachShare > 0 && cadencePlansForSearch is { Count: > 0 })
                    {
                        var approached = Generators.Counterpoint.Cadences.SharpenedNoteApproachPlanner.Plan(
                            cadencePlansForSearch, workingCf, freeSlots, mode,
                            new Generators.Counterpoint.Cadences.SharpenedNoteApproachPlanner.Options(sharpApproachShare,
                                ByLengthPitchTogetherWriting.InForce?.SharpenedNoteFromTheToneBelowShare ?? 1.0,
                                ByLengthPitchTogetherWriting.InForce?.SharpenedNoteFillsTheBarShare ?? 0.0),
                            drawSeed);
                        cadencePlansForSearch = approached.Plans;
                        if (attempt == 0)
                        {
                            ProbeSharpenedNoteApproaches?.Invoke(approached.Tally);
                            var a = approached.Tally;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Sharpened notes of cadences approached by step: {a.Planned} of {a.SharpenedNotes} sharpened note(s) planned"
                                + $" ({a.FromBelowFirst} trying the whole tone below first, {a.OneApproachOnly} with one approach only in the voice's range;"
                                + $" {a.FillingTheBar} with the sharpened note the whole bar long, {a.BarBeforeNotFree} drawn so and given two minims because a plan holds the bar before;"
                                + $" {a.OtherVoicesSplit} other voice(s) of those cadences given two minims in that bar, {a.OtherVoicesHeld} one note the whole bar);"
                                + $" not planned: {a.WithASuspension} with a suspension (already approached from above), {a.NotDrawn} not drawn at the style's share,"
                                + $" {a.BarHeldByAnotherPlan} where another plan holds the bar, {a.BarTooShort} in a bar shorter than a semibreve,"
                                + $" {a.NoApproachInRange} with neither approach in the voice's range, {a.OtherForm} planned in another form.");
                        }
                    }
                    // Ruling C188 (on a switch, 0 as shipped): one formula for the three lower
                    // voices of a cadence, drawn from the style's library with its arrangement,
                    // and each voice's notes fixed at the formula's moments. Read over the plans
                    // as the passes above left them; it changes the lowest voice's note under
                    // the sharpened note and gives the two other voices a part.
                    var formulaFitting = cadenceExperiments is { OwnCadenceFormulas: true, CadenceFormulaShare: > 0 }
                        ? Generators.Counterpoint.Cadences.CadenceFormulaPlanner.ProbeFitting
                            ?? cadenceExperiments.CadenceFormulaFitting ?? new Generators.Counterpoint.Cadences.CadenceFormulaFitting()
                        : null;
                    if (realization is not null && cadenceExperiments is { CadenceFormulaShare: > 0 } formulaValues
                        && composedCantus && !seamPlansDropped && cadencePlansForSearch is { Count: > 0 })
                    {
                        var formulas = Generators.Counterpoint.Cadences.CadenceFormulaPlanner.Plan(
                            cadencePlansForSearch, workingCf, phraseTuples, freeSlots, mode,
                            new Generators.Counterpoint.Cadences.CadenceFormulaPlanner.Options(
                                formulaValues.CadenceFormulaShare,
                                formulaValues.CadenceFormulaLibraries
                                    ?? Generators.Counterpoint.Cadences.PalestrinaCadenceFormulas.Libraries,
                                formulaValues.CadenceFormulaThirdRaisedShare,
                                // C204 thirtieth amendment: a style with formulas of its own says in its
                                // cadence values which voice rises, at every cadence; Palestrina's shares and
                                // the figures fitted to him act on his own formulas alone.
                                RisingVoicePlaceShares: formulaValues.OwnCadenceFormulas ? null
                                    : Generators.Counterpoint.Cadences.PalestrinaCadenceFormulas.RisingVoicePlaceShares,
                                RisingVoicePlaceSharesThreeVoices: formulaValues.OwnCadenceFormulas ? null
                                    : Generators.Counterpoint.Cadences.PalestrinaCadenceFormulas.RisingVoicePlaceSharesThreeVoices,
                                Fitting: formulaFitting,
                                PhrasesWithoutAFormula: phrasesWithoutAFormula),
                            imitationPlansForSearch, seamPlansForSearch, drawSeed);
                        cadencePlansForSearch = formulas.Plans;
                        if (attempt == 0)
                        {
                            ProbeCadenceFormulas?.Invoke(formulas.Tally);
                            var c = formulas.Tally;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Cadence formulas: {c.Planned} of {c.Cadences} cadence plan(s) with a rising voice given one formula for the other voices ({c.PlannedWithThreeVoices} of them for three voices, one voice resting)"
                                + $" ({c.ThirdsRaised} with the third raised to major, {c.RisingVoiceMoved} with the rising voice's notes given to another voice than the plan named; the rising voice the highest at {(c.ByPlace.Count > 0 ? c.ByPlace[0] : 0)}, between the two others at {(c.ByPlace.Count > 1 ? c.ByPlace[1] : 0)}, below them at {(c.ByPlace.Count > 2 ? c.ByPlace[2] : 0)});"
                                + $" not planned: {c.OtherKind} of another kind (no rise of a semitone from a sharpened note), {c.PieceEnd} the piece's last cadence,"
                                + $" {c.LowestVoiceNotOnTheGoal} where the lowest voice has no arrival on the goal's note, {c.NotDrawn} not drawn at the style's share,"
                                + $" {c.AVoiceHeld} where another plan holds a voice's measures or it rests, {c.NoFormulaFits} where no formula lies in the voices' ranges.");
                        }
                    }
                    // Ruling C182 (an experiment, 0 as shipped): at a full stop of the plan's
                    // line every voice sings the closing note's two bars as one note. The last
                    // pass over the plans, so that it reads every one of them.
                    if (realization is not null && ByLengthPitchTogetherWriting.FullStopsPlanned)
                    {
                        var stopped = Generators.Counterpoint.Cadences.FullStopPlanner.Plan(
                            cadencePlansForSearch, workingCf, phraseTuples, freeSlots, imitationPlansForSearch, seamPlansForSearch, drawSeed);
                        cadencePlansForSearch = stopped.Plans;
                        if (attempt == 0)
                        {
                            ProbeFullStops?.Invoke(stopped.Tally);
                            var f = stopped.Tally;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Full stops inside the piece: {f.FullStops} planned (the closing note two bars long, then a bar of rest);"
                                + $" {f.CadenceVoices} voice(s) of their cadences given the arrival's tone as one note, {f.OtherVoices} other voice(s) one note ({f.OtherVoicesGivenATone} of them a tone of the arrival's triad to try first, the major third, the fifth or the arrival tone);"
                                + $" {f.TonesTakenAway} other planned tone(s) in that place taken away, {f.VoicesResting} voice(s) left resting through it,"
                                + $" {f.NoCadencePlan} with no cadence plan; after {f.OneVoiceBeginsAlone} of them one voice begins the next section alone ({f.VoicesHeldBackAfter} voice(s) held back a bar or two).");
                        }
                    }
                    // Ruling C204 first amendment (Gesualdo's; 0 in every other style): the
                    // chromatic turn at the style's share of the full stops. After the full
                    // stops' pass, whose one planned tone a voice it reads.
                    if (realization is not null && ByLengthPitchTogetherWriting.FullStopsPlanned
                        && ByLengthPitchTogetherWriting.ChromaticTurnAtFullStopShare > 0)
                    {
                        var turns = Generators.Counterpoint.Cadences.ChromaticTurnPlanner.Plan(
                            cadencePlansForSearch, workingCf, phraseTuples, freeSlots, ByLengthPitchTogetherWriting.ChromaticTurnAtFullStopShare,
                            imitationPlansForSearch, seamPlansForSearch, drawSeed);
                        cadencePlansForSearch = turns.Plans;
                        if (attempt == 0)
                        {
                            ProbeChromaticTurns?.Invoke(turns.Tally);
                            var t = turns.Tally;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Chromatic turns: {t.Turned} of {t.FullStops} full stop(s) given the turn (the arrival's triad a measure, then the major triad a major third below it; in {t.LowestVoiceFalls} the lowest voice falls to its root);"
                                + $" not given: {t.NotDrawn} not drawn at the style's share, {t.ChantNotOnTheArrivalTone} where the chant's note is not the arrival tone, {t.NoMajorThird} with no voice planned on the major third,"
                                + $" {t.AVoiceIsFree} where a voice sings with no planned tone, {t.SecondTriadTooFar} whose second triad would stand on A flat or further,"
                                + $" {t.NoVoiceForTheSecondRoot} where no voice would come to the second triad's root.");
                        }
                    }
                    // C201: nothing is planned over the opening.
                    if (opening is { } standing)
                    {
                        cadencePlansForSearch = standing.CadencesToWrite(cadencePlansForSearch);
                        imitationPlansForSearch = standing.PointsToWrite(imitationPlansForSearch);
                        suspensionFigures = suspensionFigures?.Where(f => f.GivenIndex >= standing.Bars).ToList();
                        chordalBlocks = chordalBlocks?.Where(b => b.FirstGivenIndex >= standing.Bars).ToList();
                        recordedCadences = recordedCadences is null ? null : standing.Cadences(recordedCadences);
                    }
                    var request = new JointVoiceSearchRequest(
                        fixedVoices, freeSlots, phraseTuples,
                        mode, weights, drawSeed,
                        CadencePlans: cadencePlansForSearch,
                        ImitationPlans: imitationPlansForSearch,
                        MelodicProfile: melodicProfile,
                        SonorityProfile: sonorityProfile,
                        FigureVocabulary: figureVocabulary,
                        SeamPlans: seamPlansForSearch,
                        CaptureAnnotations: captureAnnotations,
                        // Ruling C68: the fill-leap license bound, a diatonic
                        // interval ordinal read from the plan settings the
                        // same way the planners read their options.
                        FillLeapLimitInterval: Generators.Counterpoint
                            .CounterpointPlanSettings.Current.Cadence.FillLeapLimitInterval,
                        // Ruling C86: the plan/register reconciliation's
                        // per-phrase relieved floors; null = none flagged.
                        BottomFloorReliefByPhrase: bottomFloorRelief,
                        // C85 Phase 3a: the run disciplines' data.
                        RunProfile: runProfile,
                        // Ruling C89: the plan's run-chain intents; the D285
                        // strengthened retry doubles their scale, the
                        // withdrawal sends none.
                        RunIntents: runIntentsWithdrawn || plannedRunIntents is null
                            ? null
                            : runIntentBoost == 1.0
                                ? plannedRunIntents
                                : plannedRunIntents
                                    .Select(x => x with { Scale = runIntentBoost }).ToList(),
                        SuspensionFigures: suspensionFigures,
                        // C109: per phrase, the voices singing straight
                        // through its close.
                        VoicesSingingThroughClose: singingThrough,
                        CantusSideFree: cantusSideFree,
                        Kept: keptMusic,
                        WriteUntilGivenIndex: writeUntilGiven,
                        UserRestGiven: userOwned.Any(o => o is not null) ? userOwned : null,
                        // Ruling C151: an increment of the notes alone (the plans as first drawn).
                        SeedIncrement: !plansDrawnAnew && !seedIncrementsSpent ? seedIncrements : 0,
                        // C156 fourth amendment: the planned chordal blocks and their price.
                        ChordalBlocks: chordalBlocks,
                        ChordalBlockTriadPrice: chordalBlocks is { Count: > 0 }
                            ? ProbeChordalBlockTriadPrice ?? textureProfile?.BlockTriadPrice ?? 0.0
                            : 0.0,
                        // C169: the sounding given voices counted among a block's voices.
                        ChordalBlockGivenVoices: chordalBlocks is { Count: > 0 } ? soundingGivenVoices : 0,
                        // 2026-11-28 experiment: written voices may hold through chant notes.
                        HoldsThroughChantNotes: textureProfile?.WrittenVoicesHoldThroughChantNotes ?? false,
                        // Ruling C158: under Note by note parallel perfect motion is refused
                        // outright; the two lowest voices' octaves licensed in large textures.
                        ParallelPerfectRefusedOutright: ByLengthPitchTogetherWriting.InForce is not null
                            && (sonorityProfile?.ParallelFifthsAndOctavesRefusedUnderNoteByNote ?? false),
                        LowestTwoOctavesLicensedFromVoices: sonorityProfile?.LowestTwoVoicesMayMoveInOctavesFromVoices ?? 0,
                        // Ruling C160 (an experiment on a switch): under Note by note the two
                        // outer voices found together, with the table of completable notes.
                        OuterVoicesFoundTogether: ByLengthPitchTogetherWriting.InForce is not null
                            && (textureProfile?.OuterVoicesFoundTogetherUnderNoteByNote ?? false),
                        // Ruling C203: the notes of a soggetto still to be stated kept clear of.
                        SoggettoNotesKeptClear: imitationProfile?.SoggettoNotesKeptClear ?? false,
                        StatementsAtOtherIntervalsShare: imitationProfile?.StatementsAtOtherIntervalsShare ?? 0.15,
                        StuckVoiceRestsEarly: imitationProfile?.StuckVoiceRestsEarly ?? true,
                        FirstNotes: voicesFirstNotes,
                        // C204 thirtieth amendment: what was fitted to Palestrina's formula cadences is in
                        // force at his formulas alone.
                        FormulaFitting: formulaFitting);
                    ProbeRequestBuilt?.Invoke(request);
                    var outcome = engine.Solve(request);
                    // Ruling C175 (2026-12-06): the bar before a voice's rest is fixed as one
                    // note held to its end. A piece the search cannot finish under that is
                    // written once more with the held note only preferred in the free bars
                    // (it gives way where no such note is admitted), so no piece is lost to
                    // the rule. (Measured: fixed alone, 364 of 384 pieces finished against
                    // 380 without the rule; preferred alone, 381.)
                    if (JointVoiceSearchEngine.ProbeLastNoteBeforeRestWhole
                        && !JointVoiceSearchEngine.ProbeLastNoteBeforeRestPreferredOnly
                        && outcome is JointVoiceSearchDeadEnd { Cause: not DeadEndCause.TimeAllotmentDeclined } notHeld)
                    {
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            "The piece could not be finished with every voice's last note before a rest held the whole bar "
                            + $"(the search ended at {notHeld.VoiceName}); it is written once more with that note only preferred.");
                        JointVoiceSearchEngine.ProbeLastNoteBeforeRestPreferredOnly = true;
                        try { outcome = engine.Solve(request); }
                        finally { JointVoiceSearchEngine.ProbeLastNoteBeforeRestPreferredOnly = false; }
                    }
                    // Ruling C147 (2026-11-20): the style refuses the major third at the piece's
                    // close to a voice the cadence plan did not give it. A piece the search
                    // cannot finish in its LAST phrase under that refusal is written once more
                    // with it lifted to the style's price (C143's), the minor third still
                    // refused — an unplanned major third is nearer his practice than a minor
                    // one. Whether the user keeps such a piece is asked after it is written
                    // (Settings ▸ Other, under Notifications; CounterpointAgentDeployment).
                    if (!ProbeNoSecondWritingOfTheClose
                        && outcome is JointVoiceSearchDeadEnd { Cause: not DeadEndCause.TimeAllotmentDeclined } unclosedThird
                        && unclosedThird.PhraseIndex == phraseTuples.Count - 1
                        && sonorityProfile is { LastSonorityUnplannedMajorThirdRefused: true }
                        && (sonorityProfile.LastSonorityOtherTonesRefused || sonorityProfile.LastSonorityOtherTonePrice > 0))
                    {
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            "The piece could not be closed with the major third only in the voice the plan gave it "
                            + $"(the search ended in the last phrase, at {unclosedThird.VoiceName}); it is written once more "
                            + "with the major third open to any voice above the lowest, priced where the plan did not put it.");
                        request = request with
                        {
                            SonorityProfile = sonorityProfile with { LastSonorityUnplannedMajorThirdRefused = false },
                        };
                        ProbeCloseWrittenAgain?.Invoke($"again: the unplanned major third open (ended at {unclosedThird.VoiceName})");
                        outcome = engine.Solve(request);
                    }
                    // Ruling C143 (2026-11-19): the style refuses, at the piece's close, the
                    // minor third and every tone but the final, the fifth and the major
                    // third. A piece the search cannot finish in its LAST phrase under that
                    // refusal is written once more with the refusal lifted to the style's
                    // price, so such a close is taken only there, where nothing else
                    // closes — never a piece lost to the rule. (Measured on the Audit's
                    // path: without this, 2 of 32 pieces of one stored agent were lost.)
                    if (!ProbeNoSecondWritingOfTheClose
                        && outcome is JointVoiceSearchDeadEnd { Cause: not DeadEndCause.TimeAllotmentDeclined } unclosed
                        && unclosed.PhraseIndex == phraseTuples.Count - 1
                        && sonorityProfile is { LastSonorityOtherTonesRefused: true, LastSonorityOtherTonePrice: > 0 })
                    {
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            "The piece could not be closed on the final, its fifth and its major third alone "
                            + $"(the search ended in the last phrase, at {unclosed.VoiceName}); it is written once more "
                            + "with another tone allowed in the last sonority where nothing else closes.");
                        request = request with
                        {
                            // C147: the unplanned major third is lifted too, so that it is
                            // still preferred to the minor third (the price of 300 against
                            // 1000), never refused where the minor third is admitted.
                            SonorityProfile = sonorityProfile with
                            {
                                LastSonorityOtherTonesRefused = false,
                                LastSonorityUnplannedMajorThirdRefused = false,
                            },
                        };
                        ProbeCloseWrittenAgain?.Invoke($"again: the minor third and other tones open (ended at {unclosed.VoiceName})");
                        outcome = engine.Solve(request);
                    }
                    // C146 first amendment (2026-11-19 night), the fourth of the fallbacks of
                    // the piece's last close. The search's own (the third's approach moved to
                    // his other tones, then left free) did not keep the major third the plan
                    // put in the last sonority: the close is written again with the lowest
                    // voice coming his next most common way, the third kept; a way that
                    // loses it too gives place to the next; when every way has lost it, or a
                    // writing does not finish, the first writing stands — the third given
                    // up, as before the amendment.
                    if (!closeWritingsDone && lastBassWays is not null
                        && !Generators.Counterpoint.Cadences.CadencePlanner.ProbeNoLastCloseFallbacks)
                    {
                        int lastPhrase = phraseTuples.Count - 1;
                        var asked = Generators.Counterpoint.Cadences.CadencePlanner.LastCloseAsked(cadencePlans, lastPhrase);
                        bool thirdKept = outcome is JointVoiceSearchSuccess written
                            && LastSonorityHoldsMajorThird(written, composedCantus ? soundingChant : workingCf);
                        string WayName(int w) => w switch
                        {
                            0 => "from the fifth", 1 => "from the fourth", 2 => "by step from above", _ => "another way",
                        };
                        if (closeFirstWriting is null)
                        {
                            List<int> next = asked is { ThirdPlanned: true, Way: >= 0 } firstAsked && !thirdKept
                                ? NextLastBassWays(lastBassWays, new[] { firstAsked.Way })
                                : new List<int>();
                            if (outcome is JointVoiceSearchSuccess first && next.Count > 0)
                            {
                                closeFirstWriting = first;
                                closeFirstCadences = cadencePlans;
                                closeFirstImitation = imitationPlans;
                                lastBassWaysAsDrawn = lastBassWays;
                                closeWaysTried.Add(asked!.Value.Way);
                                closeWayOrderAsked = next;
                                lastBassWays = lastBassWays with { WayOrder = next, ThirdKept = true };
                                TraceLogger.LogInspectorEvent("CounterpointAgents",
                                    $"The major third planned for the last sonority was lost with the lowest voice coming {WayName(asked.Value.Way)}; "
                                    + $"the close is written again with it coming {WayName(next[0])}, the third kept.");
                                ProbeLastCloseWritings?.Invoke($"lost {asked.Value.Way}, again {next[0]}");
                                continue;
                            }
                            // A dead end leaves the matter to the reliefs below; the
                            // first piece that finishes is the one judged.
                            if (outcome is JointVoiceSearchSuccess) closeWritingsDone = true;
                        }
                        else
                        {
                            bool wayAsAsked = asked is { Way: >= 0 } nowAsked && closeWayOrderAsked!.Contains(nowAsked.Way);
                            if (wayAsAsked) closeWaysTried.Add(asked!.Value.Way);
                            if (wayAsAsked && thirdKept)
                            {
                                TraceLogger.LogInspectorEvent("CounterpointAgents",
                                    $"Written again with the lowest voice coming {WayName(asked!.Value.Way)}, the last sonority keeps its major third.");
                                ProbeLastCloseWritings?.Invoke($"kept {asked!.Value.Way}");
                                closeWritingsDone = true;
                            }
                            else
                            {
                                var next = NextLastBassWays(lastBassWaysAsDrawn!, closeWaysTried);
                                if (wayAsAsked && outcome is JointVoiceSearchSuccess && next.Count > 0)
                                {
                                    closeWayOrderAsked = next;
                                    lastBassWays = lastBassWaysAsDrawn! with { WayOrder = next, ThirdKept = true };
                                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                                        $"Coming {WayName(asked!.Value.Way)} lost the third too; the close is written again with the lowest voice coming {WayName(next[0])}.");
                                    ProbeLastCloseWritings?.Invoke($"lost {asked!.Value.Way}, again {next[0]}");
                                    continue;
                                }
                                // Every way lost the third, no other way fitted, or the
                                // writing did not finish: the first writing stands.
                                outcome = closeFirstWriting;
                                recordedCadences = closeFirstCadences;
                                recordedImitation = closeFirstImitation;
                                TraceLogger.LogInspectorEvent("CounterpointAgents",
                                    "No other way of the lowest voice kept the last sonority's major third; the first writing stands, without it.");
                                ProbeLastCloseWritings?.Invoke("first stands");
                                closeWritingsDone = true;
                                lastBassWays = lastBassWaysAsDrawn;
                            }
                        }
                    }
                    ProbeSearchOutcome?.Invoke(outcome);

                    if (outcome is JointVoiceSearchSuccess ok)
                    {
                        // ─── Ruling C89 verification + D285 negotiation: an
                        // intent is REALIZED when its given note carries at
                        // least three attacks of a crotchet or shorter in its
                        // slot (a stated knob). An unrealized intent is
                        // brought before the user with its full context; a
                        // caller with no window gets the default — accept as
                        // composed — with the same context in the Inspector,
                        // never a silent absorption.
                        if (plannedRunIntents is { Count: > 0 } && !runIntentsWithdrawn)
                        {
                            var unrealized =
                                new List<Generators.Counterpoint.UnrealizedRunIntent>();
                            long crotchet =
                                checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE) / 4;
                            for (int ii = 0; ii < plannedRunIntents.Count; ii++)
                            {
                                var spec = plannedRunIntents[ii];
                                var ev = ok.Voices[spec.Slot].Events;
                                long g0 = workingCf[spec.GivenIndex].StartChronons;
                                // C124: an intent past a stretch's stop is not
                                // written yet, so it is not unrealized.
                                if (g0 >= writeUntilChronons) continue;
                                long g1 = g0 + workingCf[spec.GivenIndex].LengthChronons;
                                int quick = ev.Count(e =>
                                    e.StartChronons >= g0 && e.StartChronons < g1
                                    && e.LengthChronons <= crotchet);
                                if (quick >= 3) continue;
                                var inside = ev.Where(e =>
                                    e.StartChronons >= g0 && e.StartChronons < g1).ToList();
                                string instead = inside.Count == 0
                                    ? "no attack in the semibreve (a tone held from earlier, or a rest)"
                                    : $"{inside.Count} attack(s), shortest "
                                      + $"{inside.Min(e => e.LengthChronons)} chronons";
                                var (ptIdx, vName) = plannedRunIntentInfo![ii];
                                unrealized.Add(new(
                                    spec.ChainId, spec.ChainLength, spec.Ordinal,
                                    ptIdx, vName, g0, instead));
                            }
                            if (unrealized.Count > 0)
                            {
                                var ctx = new Generators.Counterpoint.RunIntentFailureContext(
                                    unrealized, plannedRunIntents.Count,
                                    plannedRunIntents.Count - unrealized.Count,
                                    RetryAvailable: !runIntentRenegotiated);
                                TraceLogger.LogInspectorEvent("FreeFabric",
                                    $"C89/D285 run-intent check: {ctx.RealizedSegments} of "
                                    + $"{ctx.PlannedSegments} planned segment(s) realized; unrealized — "
                                    + string.Join(" · ", unrealized.Select(u =>
                                        $"chain {u.ChainId + 1} segment {u.Ordinal + 1}/{u.ChainLength}, "
                                        + $"point {u.PointIndex + 1}, {u.VoiceName} at chronon "
                                        + $"{u.StartChronons}: {u.ComposedInstead}")) + ".");
                                var res = Generators.Counterpoint.RunIntentNegotiation
                                        .Handler?.Invoke(ctx)
                                    ?? Generators.Counterpoint.RunIntentResolution.AcceptAsComposed;
                                if (ctx.RetryAvailable && res == Generators.Counterpoint
                                        .RunIntentResolution.RetryStronger)
                                {
                                    runIntentRenegotiated = true;
                                    runIntentBoost = 2.0;
                                    TraceLogger.LogInspectorEvent("FreeFabric",
                                        "D285 negotiation: re-solving once with the intent bias "
                                        + "strengthened (every intent's scale doubled).");
                                    continue;
                                }
                                if (ctx.RetryAvailable && res == Generators.Counterpoint
                                        .RunIntentResolution.WithdrawPlannedChains)
                                {
                                    runIntentRenegotiated = true;
                                    runIntentsWithdrawn = true;
                                    TraceLogger.LogInspectorEvent("FreeFabric",
                                        "D285 negotiation: re-solving once with the planned "
                                        + "chains withdrawn.");
                                    continue;
                                }
                                TraceLogger.LogInspectorEvent("FreeFabric",
                                    "D285 negotiation: the piece stands as composed.");
                            }
                            else
                                TraceLogger.LogInspectorEvent("FreeFabric",
                                    $"C89 run-intent check: all {plannedRunIntents.Count} "
                                    + "planned segment(s) realized.");
                        }
                        if (seedIncrements > 0)
                        {
                            // The bar where the kept music ends (the app's 4/4 semibreve bars from 1).
                            long keptBar = keptBeforePhrase > 0
                                ? (long)phraseTuples[keptBeforePhrase].Start / checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE) + 1 : 0;
                            ProbeSeedIncrementTrace?.Invoke(seedIncrementsSpent
                                ? "finished by the older relief"
                                : $"finished after {seedIncrements} increment(s)"
                                  + (keptBeforePhrase > 0 ? $", the music before phrase {keptBeforePhrase} (bar {keptBar}) kept" : ", nothing kept"));
                            if (!seedIncrementsSpent)
                                TraceLogger.LogInspectorEvent("CounterpointAgents",
                                    $"The piece is finished after {seedIncrements} increment(s) of its seed"
                                    + (keptBeforePhrase > 0
                                        ? $"; the music before bar {keptBar} (the start of phrase {keptBeforePhrase + 1}) stands as first written."
                                        : "; the whole piece was written again."));
                        }
                        success = ok;
                        break;
                    }

                    var dead = (JointVoiceSearchDeadEnd)outcome;
                    // C207 (first amendment 2026-12-26, second 2026-12-27): no piece is lost to the plan of
                    // the top voice's high points. Where the search cannot go on, the seed's increments
                    // below choose anew those still to come; where these choices are spent, the piece goes
                    // on from the place it was first stuck at, without a plan; and so it does at once
                    // where no increment follows.
                    bool planInForce = highPointVoice >= 0 && freeSlots[highPointVoice].HighestByPhrase is not null
                        && dead.Cause != DeadEndCause.TimeAllotmentDeclined;
                    void WithoutHighPoints()
                    {
                        freeSlots[highPointVoice] = freeSlots[highPointVoice] with { HighestByPhrase = null };
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"The search could not go on at {dead.VoiceName} (phrase {dead.PhraseIndex + 1}); what is written from here on has no planned high points.");
                    }
                    if (planInForce && (incrementManner == SeedIncrementManner.None || seedIncrementsSpent || continueAfterChange is not null))
                        WithoutHighPoints();
                    // Ruling C123: a continuation that dies near the changed note
                    // — before the end of the bar after it — backs up one more
                    // bar (the kept bars, or what follows them, could not be
                    // written against the changed line); after MaxKeepBarsBack
                    // bars the whole piece is written. A death further on is a
                    // new place and takes the usual relief below.
                    if (keepActive && keepFromGiven > 0 && backUp && continueAfterChange is { } keptFrom
                        && dead.Cause != DeadEndCause.TimeAllotmentDeclined
                        && (dead.HotSpot?.StartChronons ?? dead.OnsetChronons)
                            < keptFrom.ChangedNoteStart + 2 * checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE))
                    {
                        long wholeNote = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                        bool roomAboveFloor = keptFrom.ChangedNoteStart - (keepBarsBack + 1) * wholeNote >= approvedFloor;
                        if (keepBarsBack < MaxKeepBarsBack && roomAboveFloor)
                        {
                            keepBarsBack++;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"C123 continuation: {dead.VoiceName} could not go on near the changed note "
                                + $"({dead.Cause}); backing up one more bar ({keepBarsBack} before it).");
                            continue;
                        }
                        if (approvedFloor == 0)
                        {
                            keepActive = false;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"C123 continuation: still stuck {MaxKeepBarsBack} bars back; the whole piece is written again.");
                            continue;
                        }
                        // C124: the approved music is never written again; the
                        // dead end takes the usual relief and, failing that, goes
                        // to the user as a hot spot.
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"C124: {dead.VoiceName} could not go on near the changed note and the back-up has reached "
                            + $"the approved music (bar {approvedFloor / wholeNote + 1}); the approved bars stand.");
                    }
                    // Ruling C151 (2026-11-21, his "mark where a failure is, try new seeds until
                    // it succeeds at that point"): the music before the phrase where the search
                    // laboured is kept as it stood, placed without judgment, and the rest is
                    // written with the seed incremented. A failure further on than the kept
                    // music's end keeps the music before its own phrase; one at the same place
                    // increments the seed again from the same place. With the increments spent,
                    // the piece takes the older relief below from its first state. A dead end
                    // made by the clock never increments the seed (the same seed must give the
                    // same piece on any machine), and a continuation after the user's change
                    // keeps the user's own kept music (C123, C124).
                    if (incrementManner != SeedIncrementManner.None && !seedIncrementsSpent && continueAfterChange is null
                        && dead.Cause != DeadEndCause.TimeAllotmentDeclined)
                    {
                        int labouredIn = dead.HotSpot?.Phrase ?? dead.PhraseIndex;
                        bool stuckInTheOpening = opening is not null && labouredIn <= 1;
                        // C207 second amendment: the high points of the music that is kept stay; those to come
                        // are chosen again, each highest note in a phrase beside its own. Stuck in the opening,
                        // where few of them fall, once only.
                        string highPointsTold = "";
                        bool chosenAgain = false;
                        if (planInForce)
                        {
                            firstStuck ??= dead;
                            IReadOnlyList<int>? otherHeights = null;
                            if (highPointChoices < (stuckInTheOpening ? 1 : HighPointsChosenAgainAtMost))
                            {
                                KeepTheMusicBefore(labouredIn);
                                otherHeights = Generators.Counterpoint.Designs.TopVoiceHighPoints.ChosenAgain(highPointsAsFirstChosen!, freeSlots[highPointVoice].HighestByPhrase!,
                                    Math.Max(0, keptBeforePhrase), labouredIn, highPointChoices + 1, baseSeed, phraseTuples.Select(p => p.End - p.Start).ToArray(), freeSlots[highPointVoice].Window, melodicProfile!);
                            }
                            chosenAgain = otherHeights is not null;
                            if (chosenAgain)
                            {
                                highPointChoices++;
                                freeSlots[highPointVoice] = freeSlots[highPointVoice] with { HighestByPhrase = otherHeights };
                                highPointsTold = $"; high points chosen again, {highPointChoices}";
                                TraceLogger.LogInspectorEvent("CounterpointAgents",
                                    $"High points of {freeSlots[highPointVoice].Name} chosen again ({highPointChoices} of {HighPointsChosenAgainAtMost}): {HighPointsTold(freeSlots[highPointVoice])}.");
                            }
                            else
                            {
                                // From where it was first stuck, as though no other choice had been tried.
                                dead = firstStuck;
                                labouredIn = dead.HotSpot?.Phrase ?? dead.PhraseIndex;
                                stuckInTheOpening = opening is not null && labouredIn <= 1;
                                incrementKept = null; keptBeforePhrase = -1; seedIncrements = 0;
                                WithoutHighPoints();
                                highPointsTold = "; no high points from here";
                            }
                            ProbeHighPoints?.Invoke(freeSlots, phraseTuples);
                        }
                        // Ruling C203 first amendment: a search that goes back by itself has tried
                        // every way on from there; the music is kept from a phrase further back
                        // at each increment.
                        void KeepTheMusicBefore(int laboured)
                        {
                            bool wentBack = composedCantus && pointsStyle.StatementsMovedToAnotherPitch && imitationPlans is { Count: > 0 };
                            int keepBefore = Math.Clamp(laboured - ProbeSeedIncrementBackPhrases - (wentBack ? 1 + seedIncrements : 0), 0, phraseTuples.Count - 1);
                            if (wentBack && keepBefore == 0) { incrementKept = null; keptBeforePhrase = -1; }
                            else if ((keepBefore > keptBeforePhrase || wentBack) && dead.KeptVoices is { } stood)
                            {
                                long boundary = (long)phraseTuples[keepBefore].Start;
                                int firstAfter = 0;
                                while (firstAfter < workingCf.Count && workingCf[firstAfter].StartChronons < boundary) firstAfter++;
                                if (firstAfter > 0 && firstAfter < workingCf.Count)
                                {
                                    incrementKept = new KeptMusic(stood, firstAfter, FixedBeforeChronons: boundary);
                                    keptBeforePhrase = keepBefore;
                                }
                            }
                        }
                        // C201: the piece cannot go on from its opening: it opens as it otherwise
                        // would, from its plan as first cut.
                        if (stuckInTheOpening && seedIncrements >= PairedOpeningIncrements)
                        {
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"The opening in two pairs could not be continued ({dead.VoiceName}, {dead.Cause}); the piece opens as planned.");
                            opening = null;
                            ProbePairedOpening?.Invoke(null);
                            ProbePairedOpeningTold?.Invoke($"given up: {dead.VoiceName}, onset {dead.OnsetIndex + 1}, {dead.Cause}; {dead.HotSpot?.Describe()}");
                            (cfEvents, phraseTuples, cfPhraseSpans, freeFabricTotal) = beforeTheOpening;
                            workingCf = cfEvents;
                            incrementKept = null; keptBeforePhrase = -1; seedIncrements = 0;
                            attempt = -1;
                            continue;
                        }
                        if (chosenAgain || seedIncrements < incrementLimit)
                        {
                            if (!chosenAgain) KeepTheMusicBefore(labouredIn);
                            // No piece is lost, or long in the making, for a formula: the cadence of the phrase
                            // the search laboured in goes without one from here on, and where that did not
                            // serve, the cadence before it too.
                            if (cadenceExperiments is { CadenceFormulaShare: > 0, OwnCadenceFormulas: true }
                                && !phrasesWithoutAFormula.Add(labouredIn) && labouredIn > 0)
                                phrasesWithoutAFormula.Add(labouredIn - 1);
                            seedIncrements++;
                            bool nextDrawsPlans = incrementManner == SeedIncrementManner.PlansAsWell
                                || (incrementManner == SeedIncrementManner.NotesThenPlans && seedIncrements > incrementLimit / 2);
                            // The bars are the app's 4/4 semibreve bars from 1, as the hot spot's.
                            long keptBeforeBar = keptBeforePhrase > 0
                                ? (long)phraseTuples[keptBeforePhrase].Start / checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE) + 1 : 0;
                            string keptTold = keptBeforePhrase > 0
                                ? $"the music before bar {keptBeforeBar} (the start of phrase {keptBeforePhrase + 1}) kept" : "nothing kept";
                            string labouredTold = dead.HotSpot is { } laboured
                                ? $"bar {laboured.Bar}, phrase {labouredIn + 1} of {phraseTuples.Count}"
                                : $"phrase {labouredIn + 1} of {phraseTuples.Count}";
                            ProbeSeedIncrementTrace?.Invoke(
                                $"increment {seedIncrements}: ended at {dead.VoiceName} in phrase {dead.PhraseIndex} ({dead.Cause}), "
                                + $"laboured in phrase {labouredIn}; "
                                + (keptBeforePhrase > 0 ? $"the music before phrase {keptBeforePhrase} (bar {keptBeforeBar}) kept" : "nothing kept") + highPointsTold);
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Seed increment {seedIncrements} of {incrementLimit}: the search could not go on at {dead.VoiceName} "
                                + $"(it laboured at {labouredTold}); {keptTold}, the rest is written again with "
                                + (nextDrawsPlans ? "the notes and the plans drawn anew." : "the notes drawn anew."));
                            continue;
                        }
                        seedIncrementsSpent = true;
                        ProbeSeedIncrementTrace?.Invoke(
                            $"spent after {seedIncrements} increment(s): ended at {dead.VoiceName} in phrase {dead.PhraseIndex} ({dead.Cause}), "
                            + $"laboured in phrase {labouredIn}; the older relief follows");
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"The seed's {seedIncrements} increments are spent (the search last laboured in phrase {labouredIn + 1} of "
                            + $"{phraseTuples.Count}); the piece takes the older relief from its first state.");
                    }
                    // Ruling C146 (2026-11-19): a piece whose search reached its last
                    // phrase and died is written once more with the lowest voice coming
                    // to the last sonority from the fifth, as before the ruling — never
                    // a piece lost to his other ways of closing. (Measured on the
                    // Audit's path: one of 32 pieces of a stored agent, whose chant
                    // sounds and closes low, could not be closed from the fourth.)
                    if (lastBassWays is not null && !ProbeNoSecondWritingOfTheClose
                        && dead.Cause != DeadEndCause.TimeAllotmentDeclined
                        && Math.Max(dead.PhraseIndex, dead.DeepestPhraseReached) == phraseTuples.Count - 1)
                    {
                        lastBassWays = null;
                        // (C150: under MajorThirdFirst this writing still plans the major third
                        // in the voice drawn, its closing tone binding; with no ways stated
                        // its approach is the search's.)
                        ProbeLastCloseWritings?.Invoke($"ended ({dead.VoiceName}, {dead.Cause}; {HotSpotTold(dead, phraseTuples.Count - 1)}), again with the lowest voice from the fifth");
                        ProbeCloseWrittenAgain?.Invoke($"again: the whole piece, the lowest voice from the fifth (ended at {dead.VoiceName})");
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"The piece could not be closed with its lowest voice coming to the last sonority as drawn "
                            + $"(the search reached the last phrase and ended at {dead.VoiceName}); it is written once more "
                            + "with the lowest voice coming from the fifth.");
                        continue;
                    }
                    // C34 item 1: drop the seam plans first — the newest,
                    // least essential constraint — and re-solve once under
                    // the same seed before any other relief.
                    if (!seamPlansDropped && seamPlans is { Count: > 0 })
                    {
                        seamPlansDropped = true;
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"C34 seam relief: seam plans dropped after {dead.VoiceName} "
                            + $"dead-ended at onset {dead.OnsetIndex + 1} "
                            + $"(phrase {dead.PhraseIndex + 1}) — re-solving without bridges.");
                        continue;
                    }
                    // Then, in Cantus firmus mode, the C23 tone modification — since
                    // 2026-11-06 (the hot-spot advisor, S1) a SUGGESTION put to
                    // the user, never an act: a declined suggestion ends the
                    // offers for this run and the dead end stands.
                    if (chantAsGiven
                        && !cantusSuggestionDeclined
                        && cantusModifications.Count < MaxCantusModificationAttempts
                        && TryModifyCantusTone(ref workingCf, dead, mode, phraseTuples,
                            modificationState, cantusModifications, ref cantusSuggestionDeclined, ref pendingSuggestion))
                        continue;

                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"Joint voice search DEAD END: {dead.VoiceName} at onset {dead.OnsetIndex + 1} "
                        + $"(phrase {dead.PhraseIndex + 1}), "
                        + $"{dead.Cause}; {RefusalSummary(dead.Diagnostics)}; "
                        + PhraseRefusalSummary(dead.Diagnostics)
                        + (cantusModifications.Count > 0
                            ? $"; {cantusModifications.Count} cantus modification(s) did not rescue it"
                            : "") + "."
                        // The hot-spot advisor, S0 (2026-11-06): where the dying
                        // phase labored and what refused there, against whom.
                        + (dead.HotSpot is { } hotSpot ? " Hot spot: " + hotSpot.Describe() : ""));
                    // His ruling of 2026-08-30 ("2b"): the run is over, but what
                    // WAS composed goes with the dead end so the studio can put
                    // it in the piano roll for him to look at. Built from the
                    // same wrapping the solved path uses; every step is guarded,
                    // because a partial state can defeat the phrase planner or
                    // the tree builder and NOTHING here may change what the dead
                    // end does. On any fault the dead end travels alone, exactly
                    // as before.
                    MultiVoicePiece? partialPiece = null;
                    if (dead.PartialVoices is { Count: > 0 } partialVoices)
                    {
                        try
                        {
                            var pv = new List<ComposedVoice>();
                            int pIdx = 0;
                            // C124 second amendment: the user's own notes back in their voice.
                            SolvedVoice WithUser(int slot) => WithUserNotes(partialVoices[slot], userEventsBySlot, slot);
                            for (int i = 1; i <= aboveCount && pIdx < partialVoices.Count; i++)
                                pv.Add(WrapSolved(WithUser(pIdx++)));
                            if (drone is not null) pv.Add(drone);
                            for (int j = firstBelow; j <= belowCount && pIdx < partialVoices.Count; j++)
                                pv.Add(WrapSolved(WithUser(pIdx++)));
                            // C159: the sounding melody is the piece's cantus as it stands.
                            ComposedVoice? pCantus = soundingChant is not null ? SoundingChantVoice()
                                : composedCantus && pIdx < partialVoices.Count
                                ? WrapSolved(partialVoices[pIdx++])
                                : null;
                            var pTree = TwoSidedTreeBuilder.Build(
                                cfAsset,
                                TreeVoicesWithCantus(pv, pCantus ?? CantusSounding(workingCf), aboveCount,
                                    cantusWasComposed: pCantus is not null && soundingChant is null),
                                freeFabricTotal ?? cfAsset.TotalChronons,
                                cfPhrases: phraseSpans,
                                cantusSections: SectionsCutFromTheCantus());
                            partialPiece = new MultiVoicePiece(
                                pCantus is not null ? pCantus.Events : workingCf,
                                pv, mode, pTree,
                                new List<InterVoiceStrain>(),
                                CantusSource: freeFabricVocabulary is null
                                    ? CantusSourceOf(cfAsset) : null,
                                ThemeTable: ThemeTableOf(figureVocabulary),
                                // C124 fourth amendment: the user's own notes judged by the style.
                                UserNoteVerdicts: JudgeUserNotes(workingCf, !composedCantus,
                                    partialVoices.Select((sv, slot) => WithUserNotes(sv, userEventsBySlot, slot)).ToList(),
                                    continueAfterChange?.UserNotes, givenToneChanges,
                                    phraseTuples.Select(p => ((long)p.Start, (long)p.End)).ToList(), mode,
                                    new RuleCheckStyle(new GrammarParser(IntervalTables.Renaissance), policy, sonorityProfile, melodicProfile, weights.Refused, GrammarParser.WeakMinimRulesOf(weights))));
                        }
                        catch (Exception ex)
                        {
                            partialPiece = null;
                            TraceLogger.LogInspectorEvent("SearchFailure",
                                $"The incomplete piece could not be assembled: {ex.Message}");
                        }
                    }
                    throw new CounterpointDeadEndException(
                        dead with { SeamPlansDropped = seamPlansDropped }, partialPiece) { Suggestion = pendingSuggestion };
                }

                // Ruling C200 (2026-12-23): two quavers at the resolution of a cadence's suspension,
                // at the style's share (Lassus's; 0 in every other style). Not after a change of the
                // user's: the music then stands as the user left it.
                if (cadenceProfile is { QuaversAtTheResolutionShare: > 0 } resolutions && continueAfterChange is null)
                {
                    var alsoSounding = new List<IReadOnlyList<VoiceEvent>>();
                    if (soundingChant is not null) alsoSounding.Add(soundingChant);
                    else if (!composedCantus) alsoSounding.Add(workingCf);
                    if (drone is not null) alsoSounding.Add(drone.Events);
                    if (standingMaterial is not null) alsoSounding.AddRange(standingMaterial.Select(s => s.Events));
                    var (ornamented, quavers) = Generators.Counterpoint.Cadences.ResolutionQuavers.Write(
                        success.Voices.Select(v => v.Events).ToList(), alsoSounding,
                        mode.PitchClasses.IsDefaultOrEmpty ? Array.Empty<int>() : mode.PitchClasses.ToArray(),
                        resolutions.QuaversAtTheResolutionShare, baseSeed, checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE));
                    if (quavers > 0)
                    {
                        success = success with { Voices = success.Voices.Select((v, i) => v with { Events = ornamented[i] }).ToList() };
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"{quavers} suspension(s) at a cadence leave the dissonance after a crotchet, with two quavers before the resolution.");
                    }
                }

                // Ruling C205 second amendment (2026-12-30): the first note of a voice that enters and the
                // last note of a voice that ends are lengthened at the technique's shares (0 as shipped).
                // Not after a change of the user's: the music then stands as the user left it.
                if (ByLengthPitchTogetherWriting.EntryAndEndingShares is { Any: true } entryShares && continueAfterChange is null)
                {
                    var alsoSounding = new List<IReadOnlyList<VoiceEvent>>();
                    if (soundingChant is not null) alsoSounding.Add(soundingChant);
                    else if (!composedCantus) alsoSounding.Add(workingCf);
                    if (drone is not null) alsoSounding.Add(drone.Events);
                    if (standingMaterial is not null) alsoSounding.AddRange(standingMaterial.Select(s => s.Events));
                    var (lengthened, firstNotes, lastNotes) = Generators.Counterpoint.Texture.EntryAndEndingLengths.Write(
                        success.Voices.Select(v => v.Events).ToList(), alsoSounding, entryShares, baseSeed,
                        checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE));
                    if (firstNotes + lastNotes > 0)
                    {
                        success = success with { Voices = success.Voices.Select((v, i) => v with { Events = lengthened[i] }).ToList() };
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"{firstNotes} entering voice(s) begin a minim earlier, on a semibreve; {lastNotes} ending voice(s) hold the last note a bar longer.");
                    }
                }

                // Ruling C204 second amendment (2026-12-24): quavers written into the finished
                // piece at the technique's shares (Gesualdo's; 0 in every other style). Not after
                // a change of the user's: the music then stands as the user left it.
                //
                // Ruling C204 fifteenth amendment (2026-12-27): first the pace of every section is chosen
                // (Gesualdo's; in every other style the piece stays as composed): slow, in crotchets, or
                // with quavers. The last two are sung at half the note values (third amendment) where the
                // section admits it; the halving itself comes last, below, when the piece has its last
                // note. Only a whole piece composed at one go from its own plan, every voice composed, is halved.
                //
                // Ruling C204 sixteenth amendment (2026-12-27): the held chord and the rest of every full stop are
                // given the technique's own lengths (Gesualdo's: a semibreve and a minim), in the same step
                // as the halving and under the same conditions.
                bool lengthsMayChange = continueAfterChange is null && freeFabricTotal is not null && soundingChant is null && composedCantus && drone is null
                    && standingMaterial is null && success.WrittenUntilGivenIndex < 0;
                var fullStops = lengthsMayChange && ByLengthPitchTogetherWriting.FullStopWeights is not null
                    ? Generators.Counterpoint.Figures.FullStopLengths.Find(success.Voices.Select(v => v.Events).ToList(),
                        phraseTuples.Select(p => ((long)p.Start, (long)p.End)).ToList(), checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE)).ToList()
                    : new();
                List<Generators.Counterpoint.Figures.SoundingPart> FullStopParts(IReadOnlyList<(long Start, long End)> halved)
                    => fullStops.Count > 0 && ByLengthPitchTogetherWriting.FullStopWeights is { } stopWeights
                        ? Generators.Counterpoint.Figures.FullStopLengths.Choose(success.Voices.Select(v => v.Events).ToList(), fullStops, halved,
                            stopWeights.ChordLengths, stopWeights.RestLengths, baseSeed, checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE))
                        : new();
                var paces = new List<Generators.Counterpoint.Figures.PacedSection>();
                if (ByLengthPitchTogetherWriting.SectionPaceShares is { Any: true } paceShares && continueAfterChange is null)
                    paces = Generators.Counterpoint.Figures.SectionPaces.Choose(
                        success.Voices.Select(v => v.Events).ToList(),
                        phraseTuples.Select(p => ((long)p.Start, (long)p.End)).ToList(),
                        mode.PitchClasses.IsDefaultOrEmpty ? Array.Empty<int>() : mode.PitchClasses.ToArray(),
                        paceShares, baseSeed, checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE),
                        checked((long)(freeFabricTotal ?? phraseTuples.Max(p => p.End))),
                        mayBeHalved: lengthsMayChange, fullStops: FullStopParts(Array.Empty<(long, long)>()));
                var halvedSections = paces.Where(p => p.Halved is not null).Select(p => p.Halved!.Value).ToList();
                var quickSections = paces.Where(p => p.Pace == Generators.Counterpoint.Figures.SectionPace.WithQuavers && p.Halved is null).Select(p => (p.Start, p.End)).ToList();
                var quickHalved = paces.Where(p => p.Pace == Generators.Counterpoint.Figures.SectionPace.WithQuavers && p.Halved is not null).Select(p => p.Halved!.Value).ToList();
                bool withQuavers = quickSections.Count > 0 || quickHalved.Count > 0;
                if (paces.Count > 0)
                    TraceLogger.LogInspectorEvent("CounterpointAgents", "Pace of the sections: " + string.Join(", ", paces.Select(p => p.Pace switch
                    {
                        Generators.Counterpoint.Figures.SectionPace.Slow => "slow",
                        Generators.Counterpoint.Figures.SectionPace.InCrotchets => "in crotchets",
                        _ => "with quavers",
                    })) + ".");
                ProbeSectionPaces?.Invoke(paces);
                List<Generators.Counterpoint.Figures.SoundingPart> SoundingParts()
                    => Generators.Counterpoint.Figures.SoundingTime.AtHalf(halvedSections).Concat(FullStopParts(halvedSections)).OrderBy(p => p.Start).ToList();
                var chromaticShares = ByLengthPitchTogetherWriting.ChromaticShares is { Any: true } chromatic ? chromatic : null;
                // Ruling C204 twenty-second amendment (2026-12-30): the user's own figures, where the style gives one a weight.
                var enteredShares = ByLengthPitchTogetherWriting.EnteredFigureShares;
                // Ruling C204 twenty-eighth amendment (2026-12-31): the dissonances that voices leap into, or strike after a rest (Gesualdo's).
                var leaptShares = ByLengthPitchTogetherWriting.LeaptDissonanceShares;
                if (ByLengthPitchTogetherWriting.QuaverShares is var quaverShares && (withQuavers || halvedSections.Count > 0 || chromaticShares is not null || enteredShares is not null || leaptShares is not null)
                    && continueAfterChange is null)
                {
                    long whole = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                    var pieceSections = phraseTuples.Select(p => ((long)p.Start, (long)p.End)).ToList();
                    var alsoSounding = new List<IReadOnlyList<VoiceEvent>>();
                    if (soundingChant is not null) alsoSounding.Add(soundingChant);
                    else if (!composedCantus) alsoSounding.Add(workingCf);
                    if (drone is not null) alsoSounding.Add(drone.Events);
                    if (standingMaterial is not null) alsoSounding.AddRange(standingMaterial.Select(s => s.Events));
                    var modePitches = mode.PitchClasses.IsDefaultOrEmpty ? Array.Empty<int>() : mode.PitchClasses.ToArray();
                    IReadOnlyList<IReadOnlyList<VoiceEvent>> composedLines = success.Voices.Select(v => v.Events).ToList();
                    ProbeBeforeQuavers?.Invoke(composedLines, alsoSounding, modePitches, pieceSections, halvedSections, baseSeed);

                    // Ruling C204 fifteenth amendment: the passing notes of the sections in crotchets.
                    if (paces.Any(p => p.Pace == Generators.Counterpoint.Figures.SectionPace.InCrotchets))
                    {
                        (var joinedLines, int joined) = Generators.Counterpoint.Figures.PassingNotesJoined.Write(composedLines, alsoSounding,
                            paces.Where(p => p.Pace == Generators.Counterpoint.Figures.SectionPace.InCrotchets && p.Halved is not null).Select(p => p.Halved!.Value).ToList(), whole);
                        if (joined > 0)
                        {
                            composedLines = joinedLines;
                            success = success with { Voices = success.Voices.Select((v, i) => v with { Events = joinedLines[i] }).ToList() };
                        }
                    }

                    // Ruling C204 twenty-second amendment: then the user's own figures taken up from voice to voice. They stand in the sections
                    // with quavers; in a style that asks for none, in every section at its own pace. Thirty-seventh amendment (2027-01-01): where the
                    // sections with quavers have no more places, in the other sections too, until the piece has as many as the user asks for.
                    double SoundingCrotchets() => Generators.Counterpoint.Figures.SoundingTime.Mapped(composedLines.SelectMany(l => l).Max(e => e.StartChronons + e.LengthChronons), SoundingParts()) / (whole / 4.0);
                    var enteredFigures = new List<Generators.Counterpoint.Figures.WrittenRun>();
                    var enteredStretches = enteredShares is null ? new() : ByLengthPitchTogetherWriting.SectionPaceShares.WithQuavers > 0
                        ? Generators.Counterpoint.Figures.QuaverRunWriting.Stretches(quickHalved, quickSections, whole, halvedSections.Concat(fullStops.Select(f => (f.Chord, f.Next))).ToList())
                        : Generators.Counterpoint.Figures.QuaverRunWriting.Stretches(halvedSections, pieceSections, whole, halvedSections.Concat(fullStops.Select(f => (f.Chord, f.Next))).ToList());
                    var enteredThen = enteredShares is null || ByLengthPitchTogetherWriting.SectionPaceShares.WithQuavers <= 0 ? new()
                        : Generators.Counterpoint.Figures.QuaverRunWriting.Stretches(halvedSections.Except(quickHalved).ToList(), pieceSections, whole,
                            halvedSections.Concat(quickSections).Concat(fullStops.Select(f => (f.Chord, f.Next))).ToList());
                    if (enteredShares is { AnyTakenUp: true } && ByLengthPitchTogetherWriting.ImitationOfEnteredFigures(enteredShares) is { } imitationShares)
                    {
                        (var withEntered, enteredFigures) = Generators.Counterpoint.Figures.QuickFigureWriting.Write(composedLines, alsoSounding, modePitches,
                            imitationShares, unchecked(baseSeed + 0x0E47), enteredStretches, SoundingCrotchets(), then: enteredThen);
                        if (enteredFigures.Count > 0)
                        {
                            composedLines = withEntered;
                            success = success with { Voices = success.Voices.Select((v, i) => v with { Events = withEntered[i] }).ToList() };
                        }
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Entered figures taken up from voice to voice: {enteredFigures.Select(s => s.Passing).Distinct().Count()} time(s), {enteredFigures.Count} statement(s).");
                    }

                    // Ruling C204 twentieth amendment (2026-12-29): then the points of imitation on a quick figure (Gesualdo's;
                    // none in every other style). The runs and the smaller groups leave their statements alone.
                    var quickFigures = new List<Generators.Counterpoint.Figures.WrittenRun>();
                    if (withQuavers && ByLengthPitchTogetherWriting.QuickFigureShares is { Any: true } figureShares)
                    {
                        (var withFigures, quickFigures) = Generators.Counterpoint.Figures.QuickFigureWriting.Write(composedLines, alsoSounding, modePitches,
                            figureShares, baseSeed, Generators.Counterpoint.Figures.QuaverRunWriting.Stretches(quickHalved, quickSections, whole,
                                halvedSections.Concat(fullStops.Select(f => (f.Chord, f.Next))).ToList()),
                            SoundingCrotchets(), enteredFigures);
                        if (quickFigures.Count > 0)
                        {
                            composedLines = withFigures;
                            success = success with { Voices = success.Voices.Select((v, i) => v with { Events = withFigures[i] }).ToList() };
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"{quickFigures.Select(s => s.Passing).Distinct().Count()} point(s) of imitation on a quick figure composed, {quickFigures.Count} statement(s).");
                        }
                    }
                    ProbeQuickFigures?.Invoke(quickFigures);
                    quickFigures.AddRange(enteredFigures.Select(s => s with { Passing = -1 - s.Passing }));   // from here on alike: they stay as they are

                    // Ruling C204 ninth amendment (2026-12-25): then the chromatic successions of
                    // triads (Gesualdo's; none in every other style). The notes altered are left alone by
                    // the quick notes written after them, as every note outside the mode is.
                    if (chromaticShares is not null)
                    {
                        var (withChromatic, triads) = Generators.Counterpoint.Figures.ChromaticTriadWriting.Write(
                            composedLines, alsoSounding, modePitches, chromaticShares, baseSeed, whole, SoundingParts(), quickFigures);
                        if (triads.Count > 0)
                        {
                            composedLines = withChromatic;
                            success = success with { Voices = success.Voices.Select((v, i) => v with { Events = withChromatic[i] }).ToList() };
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"{triads.Count} triad(s) altered outside the mode, {triads.Sum(t => t.NotesAltered)} note(s), for chromatic successions of triads.");
                        }
                        ProbeChromaticTriads?.Invoke(triads);
                    }

                    // Ruling C204 twenty-second amendment: then the user's own figures as ornaments, each in one voice.
                    if (enteredShares is { AnyOrnament: true })
                    {
                        var (withOrnaments, ornaments) = Generators.Counterpoint.Figures.QuaverRunWriting.WriteOrnaments(composedLines, alsoSounding, modePitches,
                            enteredShares.Ornaments, enteredShares.OrnamentsPer100Crotchets, baseSeed, enteredStretches, SoundingCrotchets(), quickFigures, enteredThen);
                        if (ornaments.Count > 0)
                        {
                            composedLines = withOrnaments;
                            success = success with { Voices = success.Voices.Select((v, i) => v with { Events = withOrnaments[i] }).ToList() };
                            quickFigures.AddRange(ornaments.Select(o => o with { Passing = -100000 - o.Passing }));
                        }
                        TraceLogger.LogInspectorEvent("CounterpointAgents", ornaments.Count == 0 ? "Entered figures as ornaments: none found a place."
                            : $"Entered figures as ornaments: {ornaments.Count} written: {string.Join(", ", ornaments.GroupBy(o => o.Shape.Name).Select(g => $"{g.Key} {g.Count()}"))}.");
                        ProbeOrnaments?.Invoke(ornaments);
                    }
                    ProbeEnteredFigures?.Invoke(enteredFigures);

                    // Ruling C204 fourth amendment (2026-12-25): then the runs of three and more quick
                    // notes, in the style's own shapes and answered by other voices (Gesualdo's; none
                    // in every other style). They leave the smaller groups their places.
                    List<Generators.Counterpoint.Figures.WrittenRun>? runs = null;
                    if (withQuavers && ByLengthPitchTogetherWriting.QuaverRunShares is { Any: true } runShares)
                    {
                        (var withRuns, runs) = Generators.Counterpoint.Figures.QuaverRunWriting.Write(composedLines, alsoSounding, modePitches,
                            runShares, baseSeed, Generators.Counterpoint.Figures.QuaverRunWriting.Stretches(quickHalved, quickSections, whole),
                            Generators.Counterpoint.Figures.SoundingTime.Mapped(composedLines.SelectMany(l => l).Max(e => e.StartChronons + e.LengthChronons), SoundingParts())
                                / (whole / 4.0), quickFigures);
                        composedLines = withRuns;
                        if (runs.Count > 0)
                        {
                            success = success with { Voices = success.Voices.Select((v, i) => v with { Events = withRuns[i] }).ToList() };
                            var passings = runs.GroupBy(r => r.Passing).ToList();
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"{runs.Count} run(s) of quick notes written, {passings.Count(p => p.Count() == 1)} of them single, the others "
                                + $"{passings.Count(p => p.Count() > 1)} shape(s) that pass from voice to voice.");
                        }
                    }
                    ProbeQuaverRuns?.Invoke(runs ?? new());
                    if (withQuavers && (quaverShares.Any || runs is not null))
                    {
                        var (divided, tally) = Generators.Counterpoint.Figures.QuaverWriting.WriteAsItSounds(
                            composedLines, alsoSounding, modePitches, quaverShares, baseSeed, whole, pieceSections,
                            quickHalved, ByLengthPitchTogetherWriting.SemiquaverShare, runs is null && quickFigures.Count == 0 ? null : (runs ?? new()).Concat(quickFigures).ToList(), quickSections);
                        if (tally.Groups > 0)
                        {
                            success = success with { Voices = success.Voices.Select((v, i) => v with { Events = divided[i] }).ToList() };
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Quavers written into {tally.QuickSections} of the piece's {tally.Sections} section(s): {tally.One} single quaver(s), {tally.Two} group(s) of two, "
                                + $"{tally.Four} group(s) of four, {tally.Repeated} crotchet(s) sung as two quavers on one pitch.");
                        }
                        ProbeQuavers?.Invoke(tally);
                    }

                    // Ruling C204 twenty-eighth amendment: last of all, when every other note stands, the dissonances that voices leap into.
                    if (leaptShares is not null)
                    {
                        var (withLeaps, leapt) = Generators.Counterpoint.Figures.LeaptDissonanceWriting.Write(
                            success.Voices.Select(v => v.Events).ToList(), alsoSounding, modePitches, leaptShares, baseSeed, whole, SoundingParts(),
                            (runs ?? new()).Concat(quickFigures).ToList(), fullStops.Select(f => (f.Chord, f.Next)).ToList());
                        if (leapt.Count > 0)
                            success = success with { Voices = success.Voices.Select((v, i) => v with { Events = withLeaps[i] }).ToList() };
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Dissonances written that a voice leaps into: {leapt.Count(l => !l.AfterRest)}; struck after a rest: {leapt.Count(l => l.AfterRest)}.");
                        ProbeLeaptDissonances?.Invoke(leapt);
                    }
                }

                // Ruling C200 (2026-12-23): the closing passage sung again, at the style's share
                // (Lassus's; 0 in every other style). Only a whole piece composed at one go from
                // its own plan: over a span of a score the length is the user's, and after a
                // change of the user's the music stands as the user left it.
                if (cadenceProfile is { ClosingRepetitionShare: > 0 } closings
                    && freeFabricTotal is ulong plannedEnd && soundingChant is null && continueAfterChange is null
                    && success.WrittenUntilGivenIndex < 0
                    && (spanChronons is null || ByLengthPitchTogetherWriting.InForce is not null)
                    && Generators.Counterpoint.Form.ClosingRepetition.DrawnFor(baseSeed, closings.ClosingRepetitionShare))
                {
                    long bar = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                    var passage = Generators.Counterpoint.Form.ClosingRepetition.Find(
                        success.Voices.Select(v => v.Events).ToList(),
                        phraseTuples.Select(p => (long)p.Start).ToList(),
                        mode.PitchClasses.IsDefaultOrEmpty ? Array.Empty<int>() : mode.PitchClasses.ToArray(), bar);
                    if (passage is { } again)
                    {
                        ulong from = (ulong)again.From, second = (ulong)again.Again, later = (ulong)again.Later;
                        // The plan's phrases: the second statement is a phrase of its own.
                        var spans = phraseTuples.Where(p => p.Start < second)
                            .Select(p => (p.Start, End: Math.Min(p.End, second))).ToList();
                        spans[^1] = (spans[^1].Start, second);
                        spans.Add((second, plannedEnd + later));
                        int closed = phraseTuples.Count - 1;
                        phraseTuples = spans;
                        cfPhraseSpans = spans.Select(p => new FreeVoicePhrasePlanner.PhraseBoundary(p.Start, p.End)).ToList();
                        freeFabricTotal = plannedEnd + later;
                        workingCf = Generators.Counterpoint.Form.ClosingRepetition.Repeat(workingCf, again, spans.Count);
                        recordedCadences = recordedCadences?
                            .Concat(recordedCadences.Where(c => c.Phrase == closed).Select(c => c with { Phrase = spans.Count - 1 })).ToList();
                        success = success with
                        {
                            Voices = success.Voices.Select(v => v with
                            {
                                Events = Generators.Counterpoint.Form.ClosingRepetition.Repeat(v.Events, again, spans.Count),
                            }).ToList(),
                        };
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"The closing passage is sung again: bars {again.From / bar + 1} to {again.Again / bar} stand once more from bar {again.Again / bar + 1}.");
                    }
                    else
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            "The closing passage was to be sung again, and no place in the last twelve bars lets it begin without a fault; the piece ends as composed.");
                }

                // Ruling C200 first amendment (2026-12-23): the extension after the last cadence, at
                // the style's share (Lassus's; 0 in every other style), under the same conditions
                // as the closing passage sung again, and after it.
                if (cadenceProfile is { SupplementumShare: > 0 } afterTheClose
                    && freeFabricTotal is ulong cadenceEnd && soundingChant is null && continueAfterChange is null
                    && success.WrittenUntilGivenIndex < 0 && drone is null
                    && (spanChronons is null || ByLengthPitchTogetherWriting.InForce is not null)
                    && Generators.Counterpoint.Form.Supplementum.DrawnFor(baseSeed, afterTheClose.SupplementumShare))
                {
                    long bar = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                    var extended = Generators.Counterpoint.Form.Supplementum.Write(
                        success.Voices.Select(v => v.Events).ToList(),
                        success.Voices.Select(v => (v.Slot.Window.Lowest, v.Slot.Window.Highest)).ToList(),
                        mode.PitchClasses.IsDefaultOrEmpty ? Array.Empty<int>() : mode.PitchClasses.ToArray(), bar, baseSeed);
                    if (extended is not null && (ulong)extended.End > cadenceEnd)
                    {
                        // The plan's last phrase lasts to the new end, and its line keeps its last note.
                        ulong pieceEnds = (ulong)extended.End;
                        phraseTuples = phraseTuples.Select((p, i) => (p.Start, End: i == phraseTuples.Count - 1 ? pieceEnds : p.End)).ToList();
                        cfPhraseSpans = phraseTuples.Select(p => new FreeVoicePhrasePlanner.PhraseBoundary(p.Start, p.End)).ToList();
                        freeFabricTotal = pieceEnds;
                        workingCf = workingCf.Select((e, i) => i == workingCf.Count - 1
                            ? e with { LengthChronons = extended.End - e.StartChronons } : e).ToList();
                        success = success with { Voices = success.Voices.Select((v, i) => v with { Events = extended.Voices[i] }).ToList() };
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Supplementum: after the last cadence {success.Voices[extended.Holder].Slot.Name} keeps the final and the lowest voice "
                            + $"stands on the degrees {extended.Degrees}; the piece ends at bar {(extended.End + bar - 1) / bar}.");
                    }
                    else
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            "The piece was to go on after its last cadence with one voice keeping the final, and no extension fits its last sonority; it ends as composed.");
                }

                // Ruling C204 third amendment (2026-12-24): the chosen sections are sung at half the
                // note values. Every time of the piece is mapped: the voices, the given melody's
                // notes, the sections and the piece's end. With them the full stops (sixteenth amendment).
                var soundingParts = SoundingParts();
                if (lengthsMayChange && ByLengthPitchTogetherWriting.LastChordWeights is { } endWeights
                    && Generators.Counterpoint.Figures.FullStopLengths.LastChord(success.Voices.Select(v => v.Events).ToList(), soundingParts,
                        endWeights, baseSeed, checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE)) is { } lastChord)
                    soundingParts.Add(lastChord);
                if (soundingParts.Count > 0)
                {
                    long bar = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                    ulong At(ulong time) => (ulong)Generators.Counterpoint.Figures.SoundingTime.Mapped(checked((long)time), soundingParts);
                    int sectionsBefore = phraseTuples.Count;
                    string where = string.Join(", ", halvedSections.Select(h => $"{h.Start / bar + 1} to {h.End / bar}"));
                    phraseTuples = phraseTuples.Select(p => (Start: At(p.Start), End: At(p.End))).ToList();
                    cfPhraseSpans = phraseTuples.Select(p => new FreeVoicePhrasePlanner.PhraseBoundary(p.Start, p.End)).ToList();
                    if (freeFabricTotal is ulong endAsComposed) freeFabricTotal = At(endAsComposed);
                    workingCf = Generators.Counterpoint.Figures.SoundingTime.Mapped(workingCf, soundingParts);
                    success = success with
                    {
                        Voices = success.Voices.Select(v => v with
                        {
                            Events = Generators.Counterpoint.Figures.SoundingTime.Mapped(v.Events, soundingParts),
                        }).ToList(),
                    };
                    if (halvedSections.Count > 0) TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"{halvedSections.Count} of the piece's {sectionsBefore} section(s) sung at half the note values: bars {where} as composed.");
                    if (fullStops.Count > 0)
                    {
                        string Crotchets(long from, long to) => ((At((ulong)to) - At((ulong)from)) / (bar / 4.0)).ToString("0.##");
                        TraceLogger.LogInspectorEvent("CounterpointAgents", "The piece's full stops, chord and rest in crotchets: "
                            + string.Join(", ", fullStops.Select(s => $"{Crotchets(s.Chord, s.Silence)} and {Crotchets(s.Silence, s.Next)}")) + ".");
                    }
                }
                ProbeHalvedSections?.Invoke(halvedSections.Count);

                var jointVoices = new List<ComposedVoice>();
                int solvedIdx = 0;
                // C124 second amendment: the user's own notes back in their voice.
                for (int i = 1; i <= aboveCount; i++, solvedIdx++)
                    jointVoices.Add(WrapSolved(WithUserNotes(success.Voices[solvedIdx], userEventsBySlot, solvedIdx)));
                if (drone is not null) jointVoices.Add(drone);
                for (int j = firstBelow; j <= belowCount; j++, solvedIdx++)
                    jointVoices.Add(WrapSolved(WithUserNotes(success.Voices[solvedIdx], userEventsBySlot, solvedIdx)));
                // C23/C24: the composed cantus voice is the piece's CANTUS —
                // it fills MultiVoicePiece.CantusFirmus (the Cantus channel
                // and staff lane), not a lateral free-voice branch.
                // C159: where the melody sounds in that place, it is the piece's cantus as
                // it stands, and no written voice is taken for it.
                ComposedVoice? cantusVoiceComposed = soundingChant is not null ? SoundingChantVoice()
                    : composedCantus
                    ? WrapSolved(success.Voices[solvedIdx++])
                    : null;

                // The judging pass stays as the audit of what the engine already
                // enforced — a loud strain count here is a defect signal now.
                // The composed cantus voice is judged with the others.
                var judgedVoices = cantusVoiceComposed is null
                    ? jointVoices
                    : jointVoices.Append(cantusVoiceComposed).ToList();
                var jointStrains = InterVoiceJudge.Judge(judgedVoices, idiom, weights, mode);
                // Free fabric: the tree spans the PLANNED form's total — the
                // piece no longer ends where the chant does. The chant asset
                // stays the deep material (it is the derivation source).
                // His report 2026-11-15 ("a composition that has four voices, and it
                // only shows three"): every voice that SOUNDS is in the tree. The voice in the
                // Cantus's place fills the Cantus channel (C23/C24); it stands between the
                // voices above it and the voices below it, composed there or, where the
                // Cantus sounds, the Cantus itself. The Cantus as the SOURCE of them all is
                // the trunk, cut into the plan's sections, and each voice's phrases stand on
                // the sections they were made from (D597 and its first amendment).
                var jointTree = TwoSidedTreeBuilder.Build(
                    cfAsset,
                    TreeVoicesWithCantus(jointVoices, cantusVoiceComposed ?? CantusSounding(workingCf), aboveCount,
                        cantusWasComposed: cantusVoiceComposed is not null && soundingChant is null),
                    freeFabricTotal ?? cfAsset.TotalChronons,
                    cfPhrases: phraseSpans,
                    cantusSections: SectionsCutFromTheCantus());
                // D508 third and fourth amendments (2026-11-15): what the engine used is
                // recorded on the tree — the plan on the Cantus, each voice's own part on
                // its phrase nodes.
                {
                    var slotOfVoice = new Dictionary<string, int>(StringComparer.Ordinal);
                    int planSlot = 0;
                    foreach (var v in jointVoices)
                    {
                        if (ReferenceEquals(v, drone)) continue;
                        slotOfVoice[v.Name] = planSlot++;
                    }
                    if (cantusVoiceComposed is not null && soundingChant is null)
                        slotOfVoice[VoiceBranchNames.FreeVoiceInTheCantusPlace] = planSlot;
                    // Ruling C203 first amendment: the statements on the pitches they were sung on.
                    recordedImitation = Generators.Counterpoint.Imitation.ImitationPlanner.AsSung(recordedImitation, success.ImitationPlans);
                    GenerationRecordWriter.Record(jointTree,
                        phraseTuples.Select(p => ((ulong)p.Start, (ulong)p.End)).ToList(),
                        workingCf, recordedImitation, recordedCadences, slotOfVoice,
                        givenStatesSoggettoFirst: !composedCantus
                            || Generators.Counterpoint.Imitation.ImitationPlanner.ProbeChantIsAnEntry,
                        // Without a plan the sections are the Cantus's own phrases, its notes as
                        // they stand now (a tone may have been changed at a dead end).
                        source: intentFormPlan is null ? soggettoSource with { Notes = workingCf } : soggettoSource with { Plan = intentFormPlan });
                    ProbeImitationRecorded?.Invoke(recordedImitation, workingCf, slotOfVoice);
                    // D508 tenth amendment: what the voices share on the Cantus; D597 first
                    // amendment: each voice's range and place there too, in the voice's record.
                    GenerationRecordWriter.RecordVoices(jointTree, slotOfVoice,
                        success.Voices.Select(v => v.Slot.Window).ToList(),
                        success.Diagnostics.Voices, ByLengthPitchTogetherWriting.InForce);
                }

                var diag = success.Diagnostics;
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Joint voice search engine{(realization is null ? "" : $" ({realization.Description})")}"
                    + (floridTexture
                        ? (chantAsGiven ? " [cantus firmus as given, C73" : " [free fabric, composed cantus voice, C73")
                          + (cantusModifications.Count > 0
                              ? $", {cantusModifications.Count} cantus tone(s) modified"
                              : "")
                          + "]"
                        : "") + ": "
                    + $"{success.Voices.Count} voice(s) solved — "
                    + $"{diag.StepsUsed} steps, {diag.OracleCalls} oracle calls "
                    + $"({sonorityOracle.AnalyzerComputations} computed, {sonorityOracle.CacheHits} from the multiset cache), "
                    + $"max seams crossed {diag.MaxSeamsCrossed}; {RefusalSummary(diag)}; "
                    + $"{PhraseRefusalSummary(diag)}; "
                    + $"per-phrase summed tension {string.Join(" ", diag.PhraseCosts.Select(c => c.ToString("F1")))}.");

                // C32 Phase B: measure the solved piece's body saturation
                // against its vocabulary — the same matcher the pricing used,
                // so the reward and the measurement can never drift apart.
                Generators.Counterpoint.Figures.BodySaturationReport? figureSaturation = null;
                if (figureVocabulary is not null)
                {
                    var floridEvents = success.Voices
                        .Where(v => v.Slot.Species == SpeciesLevel.Florid)
                        .Select(v => v.Events)
                        .ToList();
                    figureSaturation = Generators.Counterpoint.Figures.FigureStatementAnalyzer
                        .Measure(floridEvents, figureVocabulary, workingCf, phraseTuples, mode);
                    TraceLogger.LogInspectorEvent("FigureVocabulary",
                        $"Body saturation: {figureSaturation.Share:P1} "
                        + $"({figureSaturation.CoveredBodyTones}/{figureSaturation.BodyTones} body tones "
                        + $"inside {figureSaturation.CompletedStatements} completed statement(s)).");
                }

                // C23/C24: the piece's cantus line ALWAYS sounds — the
                // composed cantus voice's events below the exact end, the
                // (possibly modified) chant at it. The structure tree keeps
                // the original chant asset as the deep material either way
                // (its nodes carry names and time spans only — the C23
                // second addendum).
                // D141: the LEADER's statement tones are marked too ("every
                // note that is part of a soggetto"). The followers are tagged
                // at engine emission; the followed-closely sounding chant is
                // a fixed voice the engine never emits, so its statement
                // tones — the vocabulary figures' own derivation spans — are
                // stamped here. Paraphrase mode needs nothing: its leader is
                // a free slot whose statements the engine already tags.
                var cantusLine = composedCantus
                    ? cantusVoiceComposed!.Events
                    : figureVocabulary is { Figures.Count: > 0 }
                        ? TagLeaderStatements(workingCf, figureVocabulary)
                        : workingCf;
                // Ruling C147: what the last chord holds that the style's rules for it
                // refuse — only a writing with a rule lifted can leave one — stated for the
                // Inspector and for the question put to the user after the piece is written.
                string? lastChordLapse = null;
                if (success.WrittenUntilGivenIndex < 0
                    && sonorityProfile is { } lapseProfile
                    && (lapseProfile.LastSonorityOtherTonesRefused || lapseProfile.LastSonorityOtherTonePrice > 0))
                {
                    // C150: where the style's table names MajorThirdFirst for the mode (and
                    // the chant does not sound, the only texture the procedure plans), a
                    // last chord with no major third is a lapse too.
                    lastChordLapse = LastChordLapse(success, composedCantus ? soundingChant : workingCf,
                        recordedCadences, phraseTuples.Count - 1,
                        majorThirdAlways: composedCantus && lastCloseProcedure
                            == Generators.Counterpoint.Cadences.LastCloseProcedure.MajorThirdFirst);
                    if (lastChordLapse is not null)
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Seed {baseSeed}: {lastChordLapse}.");
                }
                return new MultiVoicePiece(
                    cantusLine,
                    jointVoices, mode, jointTree, jointStrains,
                    FigureSaturation: figureSaturation,
                    // Free fabric carries NO frozen source and no per-note
                    // chant provenance yet: the engine's SourceGiven indices
                    // point into the scaffold, not the chant, so freezing the
                    // chant would mislabel every note. A named limitation of
                    // the C42 wiring; the chant-threading phase revisits it.
                    CantusSource: freeFabricVocabulary is null ? CantusSourceOf(cfAsset) : null,
                    ThemeTable: ThemeTableOf(figureVocabulary),
                    // C124: a stretch names where it stopped and carries what a
                    // continuation after the user's approval keeps.
                    WrittenUntilChronons: success.WrittenUntilGivenIndex >= 0
                        && success.WrittenUntilGivenIndex < workingCf.Count
                        ? workingCf[success.WrittenUntilGivenIndex].StartChronons : null,
                    KeptVoices: success.KeptVoices,
                    SeamPlansDropped: seamPlansDropped,
                    // C124 fourth amendment: the user's own notes judged by the style.
                    UserNoteVerdicts: JudgeUserNotes(workingCf, !composedCantus,
                        success.Voices.Select((sv, slot) => WithUserNotes(sv, userEventsBySlot, slot)).ToList(),
                        continueAfterChange?.UserNotes, givenToneChanges,
                        phraseTuples.Select(p => ((long)p.Start, (long)p.End)).ToList(), mode,
                        new RuleCheckStyle(new GrammarParser(IntervalTables.Renaissance), policy, sonorityProfile, melodicProfile, weights.Refused, GrammarParser.WeakMinimRulesOf(weights))),
                    LastChordLapse: lastChordLapse);

                // C23 followed-closely: modify ONE chant tone after a dead
                // end — the tone sounding at the stuck onset — to the nearest
                // untried scale tone that keeps the chant line melodically
                // legal. Never a phrase's last two given notes: the close is
                // doctrine and the cadence plans pin around it. Candidates
                // stay within a major third of the tone as first given and
                // inside the chant's ambitus plus a tone. [DESIGNER] bounds.
                // Every modification is reported to the Inspector log; false
                // means nothing modifiable remains and the dead end stands.
                // The hot-spot advisor, S1 (2026-11-06, his ruling: a change to
                // the given line is a suggestion put to the user, never an act):
                // the change found is OFFERED through CantusToneNegotiation and
                // made only at his word; a decline sets `declined` and nothing
                // more is offered this run. The tone is the one sounding at the
                // HOT SPOT where the search recorded one (where it labored), else
                // at the onset where backtracking ran out, as before.
                static bool TryModifyCantusTone(
                    ref IReadOnlyList<VoiceEvent> cf, JointVoiceSearchDeadEnd dead,
                    ModeContext mode, List<(ulong Start, ulong End)> phrases,
                    Dictionary<int, (int Original, HashSet<int> Tried)> state,
                    List<string> report, ref bool declined,
                    ref Generators.Counterpoint.CantusToneSuggestion? deferred)
                {
                    var events = cf;
                    if (mode.PitchClasses.IsDefaultOrEmpty) return false;
                    var scale = mode.PitchClasses
                        .Select(pc => ((pc % 12) + 12) % 12).Distinct().ToHashSet();

                    // The chant note sounding at the hot spot (else the stuck
                    // onset) — or the next note, when it falls in a breath.
                    long at = dead.HotSpot?.StartChronons ?? dead.OnsetChronons;
                    int g = -1;
                    for (int i = 0; i < events.Count; i++)
                    {
                        if (events[i].StartChronons <= at
                            && at < events[i].StartChronons + events[i].LengthChronons)
                        { g = i; break; }
                        if (events[i].StartChronons > at) { g = i; break; }
                    }
                    if (g < 0) return false;

                    int PhraseOf(int note)
                    {
                        int q = 0;
                        for (int p = 0; p < phrases.Count; p++)
                            if (phrases[p].Start <= (ulong)events[note].StartChronons) q = p;
                        return q;
                    }
                    int phrase = PhraseOf(g);
                    int lastInPhrase = g;
                    for (int i = g; i < events.Count && PhraseOf(i) == phrase; i++)
                        lastInPhrase = i;
                    if (g > lastInPhrase - 2) return false;

                    if (!state.TryGetValue(g, out var noteState))
                        state[g] = noteState = (events[g].Pitch, new HashSet<int> { events[g].Pitch });

                    int ambitusLo = events.Min(e => e.Pitch) - 2, ambitusHi = events.Max(e => e.Pitch) + 2;
                    int? prev = g > 0 ? events[g - 1].Pitch : null;
                    int? next = g + 1 < events.Count ? events[g + 1].Pitch : null;
                    foreach (int d in new[] { 1, -1, 2, -2, 3, -3, 4, -4 })
                    {
                        int cand = noteState.Original + d;
                        if (noteState.Tried.Contains(cand)) continue;
                        if (cand < ambitusLo || cand > ambitusHi) continue;
                        if (!scale.Contains(((cand % 12) + 12) % 12)) continue;
                        if (prev is int pp
                            && Generators.Counterpoint.Imitation.FloridMelodicBan.Bans(cand - pp)) continue;
                        if (next is int np
                            && Generators.Counterpoint.Imitation.FloridMelodicBan.Bans(np - cand)) continue;

                        noteState.Tried.Add(cand);
                        int from = events[g].Pitch;
                        var suggestion = new Generators.Counterpoint.CantusToneSuggestion(
                            g + 1, from, cand, events[g].StartChronons, dead.VoiceName,
                            dead.HotSpot?.Describe());
                        // With no handler to ask during the run, the suggestion
                        // goes out WITH the dead end (the Notation window's
                        // advisor pane puts it to the user; a headless caller
                        // ignores it, which leaves the line as given). The
                        // probes install a handler to answer at once.
                        var handler = Generators.Counterpoint.CantusToneNegotiation.Handler;
                        if (handler is null)
                        {
                            deferred = suggestion;
                            declined = true;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Cantus tone suggestion, to be put to the user (the given line is changed only at the user's word): "
                                + $"note {g + 1} {from}→{cand}, after {dead.VoiceName} dead-ended.");
                            return false;
                        }
                        bool accepted = handler(suggestion);
                        if (!accepted)
                        {
                            declined = true;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Cantus tone suggestion NOT taken (the given line is changed only at the user's word): "
                                + $"note {g + 1} {from}→{cand}, after {dead.VoiceName} dead-ended (declined).");
                            return false;
                        }
                        var modified = events.ToList();
                        // D124 Stage C: the modified tone keeps its source
                        // index but its relation becomes ModifiedAtDeadEnd —
                        // every later reader (the assembled cantus, the
                        // imitation pins' lookups) sees the true derivation.
                        var replaced = modified[g] with { Pitch = cand };
                        if (replaced.Provenance.HasSource)
                            replaced = replaced with
                            {
                                Provenance = replaced.Provenance with
                                { Relation = SourceRelationKind.ModifiedAtDeadEnd },
                            };
                        modified[g] = replaced;
                        cf = modified;
                        string line = $"Cantus tone modified at the user's word (the C23 suggestion, accepted): note {g + 1} "
                            + $"{from}→{cand}, after {dead.VoiceName} dead-ended at onset "
                            + $"{dead.OnsetIndex + 1} (phrase {dead.PhraseIndex + 1}).";
                        report.Add(line);
                        TraceLogger.LogInspectorEvent("CounterpointAgents", line);
                        return true;
                    }
                    return false;
                }

                ComposedVoice WrapSolved(SolvedVoice sv) => new(
                    sv.Slot.Name, sv.Slot.Above, sv.Slot.StackIndex, sv.Events,
                    FreeVoicePhrasePlanner.Plan(
                        sv.Events, FreeVoicePhrasePlanner.MirrorBoundaries(cfPhraseSpans)),
                    sv.Violations);

                // Ruling C159: the sounding melody as the piece's cantus voice, its notes
                // as they stand, in the place of the voice written in the chant's register.
                ComposedVoice SoundingChantVoice() => CantusSounding(soundingChant!);

                // D597: the sections the plan cut the Cantus into, which stand on it in the
                // tree; null where the piece follows the Cantus's own phrases, which then
                // stand there themselves.
                IReadOnlyList<(ulong Start, ulong End)>? SectionsCutFromTheCantus() =>
                    freeFabricTotal is null ? null : phraseTuples.Select(p => ((ulong)p.Start, (ulong)p.End)).ToList();

                static string RefusalSummary(SearchDiagnostics d) =>
                    d.RefusalCounts.Count == 0
                        ? "no refusals"
                        : "refusals " + string.Join(", ",
                            d.RefusalCounts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}"));

                // The per-phrase refusal census (ISS-220, his word 2026-09-04):
                // phrases holding at least 5% of all refusals, hottest first,
                // each with its top two refusal classes — where the search
                // LABORED, beside RefusalSummary's what.
                static string PhraseRefusalSummary(SearchDiagnostics d)
                {
                    var byPhrase = d.RefusalsByPhrase;
                    if (byPhrase is not { Count: > 0 }) return "no per-phrase census";
                    long total = byPhrase.Sum(p => p.Value.Sum(r => r.Value));
                    if (total == 0) return "no per-phrase census";
                    var rows = byPhrase
                        .Select(p => (Phrase: p.Key, Total: p.Value.Sum(r => r.Value), ByReason: p.Value))
                        .Where(p => p.Total * 20 >= total)
                        .OrderByDescending(p => p.Total)
                        .Select(p => $"phrase {p.Phrase + 1} {100 * p.Total / total}% ("
                            + string.Join(", ", p.ByReason.OrderByDescending(r => r.Value)
                                .Take(2).Select(r => $"{r.Key} {r.Value:N0}")) + ")");
                    return "census by phrase: " + string.Join(", ", rows);
                }
            }

            // The caller is the composer; the technician only meters. Florid
            // species (the sustained-tenor styles) get the taste-bearing florid
            // organum caller; everything else keeps the 1:1 baseline walker.
            var technician = new CounterpointTechnician(idiom);
            var idiotCaller = new IdiotCaller(technician);
            var floridCaller = species == SpeciesLevel.Florid
                ? new FloridOrganumCaller(technician, floridProfile)
                : null;


            var voices = new List<ComposedVoice>();
            int voiceOrdinal = 0; // 0-based across both sides; drives seed derivation

            for (int i = 1; i <= aboveCount; i++)
                voices.Add(ComposeOne(above: true, stackIndex: i, voiceOrdinal++));

            // A drone texture's drone IS its first below voice: a pedal, placed
            // (not composed), so it consumes no seed ordinal — the other voices'
            // seeds are identical with or without the drone.
            int belowFrom = 1;
            if (dronePlan is not null)
            {
                voices.Add(RealizeDrone(dronePlan));
                belowFrom = 2;
            }
            for (int j = belowFrom; j <= belowCount; j++)
                voices.Add(ComposeOne(above: false, stackIndex: j, voiceOrdinal++));

            // C50 eleventh amendment: where the style's own rule gives the voices, their
            // cadences are the chant's.
            if (captureAnnotations && (organumProfile is not null || droneProfile is not null))
            {
                (cfEvents, voices) = Generators.Counterpoint.NoteRoles.ChantCadenceRecords.Write(cfEvents, voices, mode.Finalis);
                voices = voices.Select(v => v with
                {
                    Phrases = FreeVoicePhrasePlanner.Plan(v.Events, FreeVoicePhrasePlanner.MirrorBoundaries(cfPhraseSpans)),
                }).ToList();
            }

            // The judging pass: inter-voice obligations between the FREE voices,
            // idiom-supplied, reported blackboard-side (never enforced inside a run).
            var strains = InterVoiceJudge.Judge(voices, idiom, weights, mode);

            // The tree (D597 and its first amendment): the Cantus the trunk, each voice's
            // phrases on the sections they were made from, every voice in its own plane
            // (+1, +2, …), in composition order, the sounding Cantus between the voices above
            // it and the voices below it.
            var structureTree = TwoSidedTreeBuilder.Build(
                cfAsset,
                TreeVoicesWithCantus(voices, CantusSounding(cfEvents), aboveCount, cantusWasComposed: false),
                cfAsset.TotalChronons,
                cfPhrases: phraseSpans);

            return new MultiVoicePiece(cfEvents, voices, mode, structureTree, strains,
                CantusSource: CantusSourceOf(cfAsset));

            // The Cantus as a voice that sounds, in its own place in the texture (D597), its
            // notes as they stand.
            ComposedVoice CantusSounding(IReadOnlyList<VoiceEvent> events) => new(
                VoiceBranchNames.CantusVoice, Above: true, StackIndex: 0, events,
                FreeVoicePhrasePlanner.Plan(events, FreeVoicePhrasePlanner.MirrorBoundaries(cfPhraseSpans)),
                Array.Empty<RuleViolation>());

            // The pedal exemption made real (ISS-103, FLORID_ORGANUM_CALLER_DESIGN
            // §6): a drone is PLACED, not composed — its only parameter is modal.
            // Pitch: the modal final, the unit's chosen number of octaves below
            // its own register (user, 2026-07-08: 0 = at the final, up to 4 =
            // deep organ pedal; default 1). Extent: the unit's setting — entire
            // span / first phrase / approximate percent, released at the nearest
            // PHRASE END (the leaves end at cadences, so the release lands on a
            // cadence, per the ISS-103 pin). An INTERMITTENT drone alternates
            // segments and solos per the unit's bounds, resolved by
            // IntermittentDronePlanner (user spec, 2026-07-10). No technician, no
            // violations: incidental clashes over a pedal are not judged.
            ComposedVoice RealizeDrone(DronePlan plan)
            {
                var withDrone = StartsWithAddedVoices();
                int final = mode.Finalis == 0 ? 60 : mode.Finalis;
                int octaves = Math.Clamp(
                    plan.Octave ?? TextureUnitEntry.DefaultDroneOctave,
                    TextureUnitEntry.DroneOctaveMin, TextureUnitEntry.DroneOctaveMax);
                int pitch = Math.Max(0, final - 12 * octaves);

                var events = new List<VoiceEvent>();
                if (plan.Intermittent)
                {
                    // The planner resolved segments, solos, intro and re-intro
                    // into sounding spans already in displaced time (user spec,
                    // 2026-07-10). The extent parameters do not apply — the
                    // segment/solo bounds govern instead.
                    foreach (var span in intermittentPlan!.DroneSpans)
                    {
                        events.Add(new VoiceEvent(
                            checked((long)span.Start), checked((long)(span.End - span.Start)), pitch));
                    }

                    var intermittent = AsSung(events);
                    var intermittentPhrases = FreeVoicePhrasePlanner.Plan(
                        intermittent, FreeVoicePhrasePlanner.MirrorBoundaries(cfPhraseSpans));
                    return new ComposedVoice(
                        "Drone", Above: false, StackIndex: 1, intermittent, intermittentPhrases,
                        Array.Empty<RuleViolation>());
                }

                ulong total = totalSpan;
                ulong extentEnd = plan.Extent switch
                {
                    TextureUnitEntry.DroneExtentFirstPhrase => form.Leaves[0].Leaf.Span.End,
                    TextureUnitEntry.DroneExtentPercent => NearestPhraseEnd(plan.Percent ?? 50, total),
                    _ => total,
                };

                if (plan.StructuralRests)
                {
                    // A KIND OF CONTINUOUS drone (user ruling, 2026-07-08): it
                    // holds through ordinary breaths but RESTS during the C.F.'s
                    // LONGEST structural rests — the maximal-length gaps between
                    // phrase runs. Rest lengths are assigned by structural level
                    // (chant unit > phrase final > medial > subordinate), so the
                    // longest class present marks the deepest boundaries. The
                    // drone releases into each such rest and retakes with the
                    // music after it.
                    var breaks = LongestStructuralGaps(extentEnd);
                    ulong sectionStart = 0;
                    foreach (var (gapStart, gapEnd) in breaks)
                    {
                        ulong end = Math.Min(gapStart, extentEnd);
                        if (end > sectionStart)
                            events.Add(new VoiceEvent(
                                checked((long)sectionStart), checked((long)(end - sectionStart)), pitch));

                        // The internal rest value (user, 2026-07-09): the drone
                        // releases WITH the chant at the seam, rests exactly the
                        // set length, then retakes — before the chant when the
                        // set rest is shorter than the chant's own. Unset = rest
                        // the whole gap (retake with the chant).
                        sectionStart = plan.InternalRestChronons is ulong restLen
                            ? gapStart + restLen
                            : gapEnd;
                        if (sectionStart >= extentEnd) break;
                    }
                    if (sectionStart < extentEnd)
                        events.Add(new VoiceEvent(
                            checked((long)sectionStart), checked((long)(extentEnd - sectionStart)), pitch));
                }
                else
                {
                    events.Add(new VoiceEvent(0, checked((long)extentEnd), pitch));
                }

                var sung = AsSung(events);
                var phrases = FreeVoicePhrasePlanner.Plan(
                    sung, FreeVoicePhrasePlanner.MirrorBoundaries(cfPhraseSpans));
                return new ComposedVoice(
                    "Drone", Above: false, StackIndex: 1, sung, phrases,
                    Array.Empty<RuleViolation>());

                IReadOnlyList<VoiceEvent> AsSung(IReadOnlyList<VoiceEvent> held) =>
                    droneProfile is null ? held : DroneWriter.Sung(
                        withDrone is null ? held : DroneWriter.InPassages(held, cfEvents, withDrone),
                        cfEvents, droneProfile.Sounding);
            }

            // The STRUCTURAL gaps between consecutive phrase runs whose start
            // falls inside the extent, in time order. Measured across seeds
            // (2026-07-09): every commissioned chant shows a rock-stable
            // ordinary breath (490 G-chronons, the large majority of gaps) and a
            // few structural breaks of VARYING length (1226–2697) at the form's
            // group boundaries — so classifying against the longest gap is
            // fragile (a 2207 + 3×1226 chant broke only once), while classifying
            // against the TYPICAL BREATH is robust: structural = at least twice
            // the median gap ("substantially longer than the others", the user's
            // own criterion). All-equal gaps → none qualify (no break is longer
            // than the others). No gaps → empty (single-run CF).
            List<(ulong Start, ulong End)> LongestStructuralGaps(ulong extentEnd)
            {
                var gaps = new List<(ulong Start, ulong End)>();
                for (int i = 1; i < form.Leaves.Count; i++)
                {
                    ulong prevEnd = form.Leaves[i - 1].Leaf.Span.End;
                    ulong nextStart = form.Leaves[i].Leaf.Span.Start;
                    if (nextStart > prevEnd && prevEnd < extentEnd)
                        gaps.Add((prevEnd, nextStart));
                }
                if (gaps.Count == 0) return gaps;

                var lengths = gaps.Select(g => g.End - g.Start).OrderBy(x => x).ToList();
                ulong median = lengths[(lengths.Count - 1) / 2];
                return gaps.Where(g => g.End - g.Start >= 2 * median).ToList();
            }

            // The phrase-run end (a cadence point) nearest the percent target,
            // never earlier than the first phrase's end — a drone shorter than
            // one phrase is no drone at all.
            ulong NearestPhraseEnd(int percent, ulong total)
            {
                ulong target = (ulong)((double)total * Math.Clamp(percent, 1, 100) / 100.0);
                ulong best = form.Leaves[0].Leaf.Span.End;
                double bestDistance = Distance(best);
                foreach (var leaf in form.Leaves)
                {
                    double d = Distance(leaf.Leaf.Span.End);
                    if (d < bestDistance) { bestDistance = d; best = leaf.Leaf.Span.End; }
                }
                return best;

                double Distance(ulong end) =>
                    Math.Abs((double)end - (double)target);
            }

            // C216, C218: the starts of the chant's notes the added voices, or the drone, are heard
            // with; null = all of them.
            IReadOnlySet<long>? StartsWithAddedVoices() =>
                notesWithAddedVoices is null ? null
                : notesWithAddedVoices.Count != cfEvents.Count
                    ? throw new ArgumentException(
                        $"{notesWithAddedVoices.Count} notes were divided between the choirs; the chant has {cfEvents.Count}.",
                        nameof(notesWithAddedVoices))
                    : cfEvents.OrderBy(n => n.StartChronons).Where((_, i) => notesWithAddedVoices[i]).Select(n => n.StartChronons).ToHashSet();

            ComposedVoice ComposeOne(bool above, int stackIndex, int ordinal)
            {
                // Voice 0 uses baseSeed exactly → identical to the single-voice
                // pipeline; later voices derive deterministically from their ordinal.
                long voiceSeed = ordinal == 0
                    ? baseSeed
                    : unchecked(baseSeed + 1_000_003L * ordinal);

                var events = new List<VoiceEvent>(cfEvents.Count);
                var violations = new List<RuleViolation>();
                var withAddedVoices = StartsWithAddedVoices();

                for (int leafIndex = 0; leafIndex < form.Leaves.Count; leafIndex++)
                {
                    var sheaf = form.Leaves[leafIndex].Sheaf;
                    ulong leafStart = sheaf.Offset;
                    ulong leafEnd = sheaf.Offset + sheaf.Length;

                    var slice = cfEvents
                        .Where(ev => (ulong)ev.StartChronons >= leafStart
                                     && (ulong)ev.StartChronons < leafEnd)
                        .ToList();
                    if (slice.Count == 0) continue;

                    if (organumProfile is not null)
                    {
                        // The drone, where there is one, holds the first place below.
                        int place = !above && dronePlan is not null ? stackIndex - 1 : stackIndex;
                        int finalis = mode.Finalis != 0 ? mode.Finalis : cfEvents[^1].Pitch;
                        int aboveTheTreatise = EarlyOrganumWriter.SemitonesAboveTheTreatise(finalis, mode);
                        foreach (var part in EarlyOrganumWriter.Parts(slice).SelectMany(p => EarlyOrganumWriter.Sung(p, withAddedVoices)))
                        {
                            if (parallelIntervals is not null)
                            {
                                events.AddRange(EarlyOrganumWriter.Voice(part,
                                    ParallelIntervals.OnSide(parallelIntervals, above)[place - 1], organumProfile, aboveTheTreatise));
                                continue;
                            }
                            var organal = EarlyOrganumWriter.Write(part.Select(n => n.Pitch).ToList(),
                                organumProfile.Interval, aboveTheTreatise,
                                lengths: part.Select(n => n.LengthChronons).ToList(),
                                whereRejected: organumProfile.WhereAnIntervalIsRejected, perfectOnly: organumProfile.PerfectIntervalsOnly);
                            events.AddRange(EarlyOrganumWriter.Voice(part, organal, above, place));
                        }
                        continue;
                    }

                    var topology = PlacementTopology(idiom, mode, slice, above, stackIndex, species);
                    long leafSeed = unchecked(voiceSeed * 31 + leafIndex);
                    var outcome = floridCaller is not null
                        ? floridCaller.Generate(new GivenVoice(slice), topology, weights, mode, leafSeed)
                        : idiotCaller.Generate(new GivenVoice(slice), topology, weights, mode, leafSeed);

                    events.AddRange(outcome.FreeVoice);
                    violations.AddRange(outcome.Violations);
                }

                var phrases = FreeVoicePhrasePlanner.Plan(
                    events, FreeVoicePhrasePlanner.MirrorBoundaries(cfPhraseSpans));

                string name = aboveCount + belowCount == 1
                    ? "Free voice"
                    : $"Free voice {stackIndex} ({(above ? "above" : "below")})";
                return new ComposedVoice(name, above, stackIndex, events, phrases, violations);
            }
        }

        /// <summary>
        /// The joint-voice-search engine's register window (C9-28): anchored to the CANTUS
        /// AMBITUS on the voice's designated side, because the engine refuses every
        /// pitch on the wrong side of the cantus per onset — a window derived from
        /// the idiom baseline (below) leaves no consonant room above the cantus at
        /// its peak notes and dead-ends the search. Stack 1 spans the cantus range
        /// plus an octave outward; each further stack shifts an octave further.
        /// </summary>
        internal static Ambitus SideAnchoredWindow(
            IReadOnlyList<VoiceEvent> cfEvents, bool above, int stackIndex)
        {
            int lo = cfEvents.Min(e => e.Pitch);
            int hi = cfEvents.Max(e => e.Pitch);
            int shift = 12 * (stackIndex - 1);
            return above
                ? new Ambitus(lo + 1 + shift, hi + 12 + shift)
                : new Ambitus(lo - 12 - shift, hi - 1 - shift);
        }

        /// <summary>The florid voice's window (2026-08-02): a reach beyond the
        /// cantus's extremes instead of the octave, per additional stack the
        /// same reach further. The reach was a fixed sixth (9) until ruling
        /// C22 (2026-08-04) made it a user-set value with a style-proper
        /// default — the classic texture keeps its voices close enough to
        /// interlock, and the four-voice build showed the fixed 9 stacking the
        /// soprano two octaves over the chant.</summary>
        internal static Ambitus FloridSideAnchoredWindow(
            IReadOnlyList<VoiceEvent> cfEvents, bool above, int stackIndex,
            int reachSemitones = 9)
        {
            int lo = cfEvents.Min(e => e.Pitch);
            int hi = cfEvents.Max(e => e.Pitch);
            int shift = reachSemitones * (stackIndex - 1);
            return above
                ? new Ambitus(lo + 1 + shift, hi + reachSemitones + shift)
                : new Ambitus(lo - reachSemitones - shift, hi - 1 - shift);
        }

        /// <summary>Probe (2026-11-03, the solo-passage question): handed each
        /// joint-search request just before it is solved, so a probe can read
        /// the plans a piece was written with. Per thread, so a probe can
        /// compose several seeds at once. Null in production.</summary>
        [ThreadStatic] internal static Action<JointVoiceSearchRequest>? ProbeRequestBuilt;

        /// <summary>Test switch (ruling C179): stands in place of the technique's value
        /// "Close planned at a line ending share" where set. Per thread; null in
        /// production.</summary>
        [ThreadStatic] internal static double? ProbeLineEndingCloseShare;

        /// <summary>Test tap (ruling C179): handed what the planner made of the piece's line
        /// endings, on the first attempt. Per thread; null in production.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Cadences.LineEndingClosePlanner.Tally>? ProbeLineEndingCloses;
        /// <summary>Test tap (ruling C181): what the sharpened-note pass did, first attempt only.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Cadences.SharpenedNoteApproachPlanner.Tally>? ProbeSharpenedNoteApproaches;

        /// <summary>Test tap (C180 second amendment), normally null: the first attempt's account of the
        /// leading entries given a rest through a full cadence.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Cadences.EntryAfterCadencePlanner.Tally>? ProbeEntryRests;

        /// <summary>Test tap (ruling C201), normally null: the opening in two pairs a piece was
        /// given, null where it was to have one and none could be written or continued.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Imitation.PairedOpening.Written?>? ProbePairedOpening;
        /// <summary>Test tap, normally null: the points of imitation as the finished piece's search was given
        /// them, the line their entries are placed on, and each voice's number.</summary>
        [ThreadStatic] internal static Action<IReadOnlyList<Generators.Counterpoint.Imitation.ImitationPlanEntry>?,
            IReadOnlyList<VoiceEvent>, IReadOnlyDictionary<string, int>>? ProbeImitationRecorded;
        /// <summary>Test tap (ruling C201), normally null: the same in words, each duo tried among them.</summary>
        [ThreadStatic] internal static Action<string>? ProbePairedOpeningTold;

        /// <summary>Test tap (C204 thirty-first amendment), normally null: how the piece was drawn to open.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Imitation.PieceOpening.Tally>? ProbePieceOpening;

        /// <summary>Test tap (ruling C184), normally null: the first attempt's account of the
        /// rests of one voice that stood too close together.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Texture.RestJoiningPlanner.Tally>? ProbeRestsJoined;

        /// <summary>Test switch (C139 trace, 2026-11-17): true = no suspension figures are
        /// planned inside the phrases (C105), so a change in the cadence plans cannot move them.</summary>
        internal static bool ProbeNoSuspensionFigures;

        /// <summary>Test switch (C105 first amendment): true = the suspension figures are
        /// not tested against the standing notes, as before the amendment.</summary>
        internal static bool ProbeFiguresUntested;

        /// <summary>Test switch (C140 sixth amendment): true = the agent's list "When a
        /// Figure Does Not Fit" is not read; a misfit takes the next voice pair, then the
        /// next place, as before the amendment.</summary>
        internal static bool ProbeMisfitListIgnored;

        /// <summary>Test switch (C105 third amendment): true = the suspension figures are
        /// not tested against the given melody where it sounds, as before the amendment.</summary>
        internal static bool ProbeFiguresMelodyUntested;

        /// <summary>Test switch (C139 trace, 2026-11-18): true = the staged cadence
        /// suspensions are tested against the given melody too where it sounds.</summary>
        internal static bool ProbeCadenceMelodyTested;

        /// <summary>Test switch (C140 sixth amendment): an order of the list's options to
        /// use in place of the agent's; null = the agent's.</summary>
        internal static IReadOnlyList<Generators.Counterpoint.FigureMisfitOption>? ProbeMisfitOrder;

        /// <summary>Test tap (C140 sixth amendment): each solve's misfit tally, first attempt. Per thread.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Suspensions.FigureMisfitTally>? ProbeMisfitTally;

        /// <summary>Ruling C140 sixth amendment: the order of the agent's list "When a
        /// Figure Does Not Fit" in force — the agent's own, or a new agent's.</summary>
        private static IReadOnlyList<Generators.Counterpoint.FigureMisfitOption> FigureMisfitOrder() =>
            ProbeMisfitOrder ?? Generators.Counterpoint.FigureMisfitPriority.InOrder(
                Generators.Counterpoint.CounterpointPlanSettings.Current.FigureMisfit
                ?? Generators.Counterpoint.FigureMisfitPriority.Fresh);

        private static int IndexOfOption(
            IReadOnlyList<Generators.Counterpoint.FigureMisfitOption> order,
            Generators.Counterpoint.FigureMisfitOption option)
        {
            for (int i = 0; i < order.Count; i++) if (order[i] == option) return i;
            return -1;
        }

        /// <summary>Ruling C140 (the agent reports, it does not decide silently): what
        /// became of the drawn suspension figures that did not fit the standing notes, in
        /// plain words for the Inspector. Bars are counted from 1 by given note.</summary>
        private static string FigureMisfitReport(
            Generators.Counterpoint.Suspensions.FigureMisfitTally tally, IReadOnlyList<VoiceEvent> given)
        {
            var parts = new List<string>();
            if (tally.Moved > 0) parts.Add($"{tally.Moved} moved a bar earlier or later");
            if (tally.OtherPair > 0) parts.Add($"{tally.OtherPair} given to a different pair of voices");
            if (tally.Shortened > 0) parts.Add($"{tally.Shortened} with the striking note shortened to a minim");
            if (tally.Substituted > 0) parts.Add($"{tally.Substituted} with a different dissonance");
            if (tally.LeftOut > 0) parts.Add($"{tally.LeftOut} left out");
            string text = $"When a Figure Does Not Fit: of {tally.FitAsDrawn + tally.Misfits} suspension figures drawn, "
                + $"{tally.FitAsDrawn} fit as drawn; {tally.Misfits} did not fit the notes standing there"
                + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "") + ".";
            if (tally.AwaitingUser.Count > 0)
                text += $" {tally.AwaitingUser.Count} are marked for you to decide (amanuensis mode), at the given notes "
                    + string.Join(", ", tally.AwaitingUser.Select(g => (g + 1).ToString()))
                    + "; the amanuensis mode is not built yet, so the figure is left out there.";
            return text;
        }

        /// <summary>Test switch (C139 second amendment): true = the staged suspensions are
        /// not tested against the standing notes, as before the amendment.</summary>
        internal static bool ProbeSuspensionsUntested;

        /// <summary>Test tap (C139 second amendment): the first attempt's count of staged
        /// suspensions that fit the standing notes, and of those that did not. Per thread.</summary>
        [ThreadStatic] internal static Action<int, int>? ProbeSuspensionsFitted;

        /// <summary>Probe (2026-11-03, C107): seam-planner options in place of
        /// the practice default — the before side of the bridge measurement.
        /// Null in production.</summary>
        internal static Generators.Counterpoint.Texture.SeamPlannerOptions? ProbeSeamOptions;

        /// <summary>Probe (2026-11-25, C156 fourth amendment): the chordal-block
        /// planner's options, and the block's price, in place of the style's texture
        /// profile — for measurements with the switch on. Null in production.</summary>
        internal static Generators.Counterpoint.Texture.ChordalBlockPlannerOptions? ProbeChordalBlockOptions;
        internal static double? ProbeChordalBlockTriadPrice;

        /// <summary>Probe (2026-11-03, C109): form-planner options in place of
        /// the practice default — the before side of the point-span
        /// measurement. Null in production.</summary>
        internal static Generators.Counterpoint.Form.FormPlannerOptions? ProbeFormOptions;
        /// <summary>Test switch (ruling C143): true = a piece that cannot be finished in its
        /// last phrase is NOT written once more with the last sonority's refusal lifted.</summary>
        internal static bool ProbeNoSecondWritingOfTheClose;
        /// <summary>Ruling C151 (2026-11-21, his "mark where a failure is, try new seeds until it
        /// succeeds at that point"): how many times one piece's seed may be incremented. A piece
        /// the search cannot finish keeps its music before the phrase where the search laboured,
        /// as it stood, and the rest is written with the seed incremented. A later failure further
        /// on keeps the music before ITS phrase. Every increment is a pure function of the
        /// originating seed and of counted work (never of the clock), so the same seed gives the
        /// same piece and nothing needs recording. With the increments spent the piece takes the
        /// older relief from its first state. [DESIGNER] 8, measured: of 49 pieces the increments
        /// finished in his four modes, one needed more than five.</summary>
        internal const int SeedIncrementLimit = 8;
        /// <summary>Ruling C201: the increments of the seed after an opening in two pairs that the
        /// next section cannot be written after, before the piece opens as planned instead.</summary>
        internal const int PairedOpeningIncrements = 3;

        /// <summary>Ruling C207 second amendment: how often, where the search cannot go on, the top voice's
        /// high points still to come are chosen again before the rest is written without a plan.</summary>
        internal static int HighPointsChosenAgainAtMost = 3;

        /// <summary>The highest pitch planned for each phrase, as the Inspector tells it.</summary>
        private static string HighPointsTold(FreeVoiceSlotSpec voice)
            => string.Join(", ", voice.HighestByPhrase!.Select(h => h == voice.Window.Highest ? $"{h} (its highest)" : $"{h}"));

        /// <summary>Ruling C151: the manner of the seed's increments. NotesThenPlans is the
        /// ruling's (measured best: 274 of 288 pieces finished against 250 before it).</summary>
        internal enum SeedIncrementManner
        {
            /// <summary>No increments: the behaviour before the ruling (a test's before side).</summary>
            None = 0,
            /// <summary>Every increment draws the notes anew; the plans stand as first drawn.</summary>
            NotesAlone = 1,
            /// <summary>Every increment draws the cadence, imitation and seam plans anew as well.</summary>
            PlansAsWell = 2,
            /// <summary>The notes alone for the first half of the increments, the plans as well
            /// for the rest.</summary>
            NotesThenPlans = 3,
        }
        /// <summary>Test switch (ruling C151): another manner of the seed's increments in place of
        /// the ruling's. Null in production.</summary>
        internal static SeedIncrementManner? ProbeSeedIncrementManner;
        /// <summary>Test switch: how many increments one piece's seed may take (0 = the ruling's).</summary>
        internal static int ProbeSeedIncrementLimit;
        /// <summary>Test switch: how many phrases before the one where the search laboured the
        /// kept music ends (0 = at that phrase's start, the ruling's).</summary>
        internal static int ProbeSeedIncrementBackPhrases;
        /// <summary>Test tap: one line per increment of the seed, and one when a piece is finished
        /// after increments or its increments are spent. Per thread.</summary>
        [ThreadStatic] internal static Action<string>? ProbeSeedIncrementTrace;
        /// <summary>Test tap (2026-12-27, the cadences beside Palestrina's), per thread; null in the app: the seam
        /// plans of each attempt, among them the joins whose cadence was drawn as evaded.</summary>
        [ThreadStatic] internal static Action<IReadOnlyList<Generators.Counterpoint.Texture.SeamPlanEntry>?>? ProbeSeamPlans;
        /// <summary>Test tap (ruling C182): what the full-stop pass made of the plans of a
        /// piece's first attempt. Per thread.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Cadences.FullStopPlanner.Tally>? ProbeFullStops;
        /// <summary>Test hook, per thread; null in the app: told the chromatic turns planned (ruling C204 first amendment).</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Cadences.ChromaticTurnPlanner.Tally>? ProbeChromaticTurns;
        /// <summary>Ruling C204 second amendment: what the quaver writing wrote into the piece, for a probe.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Figures.QuaverTally>? ProbeQuavers;
        /// <summary>C204 ninth amendment: the triads altered for chromatic successions.</summary>
        [ThreadStatic] internal static Action<List<Generators.Counterpoint.Figures.AlteredTriad>>? ProbeChromaticTriads;
        [ThreadStatic] internal static Action<IReadOnlyList<Generators.Counterpoint.Figures.LeaptDissonance>>? ProbeLeaptDissonances;
        /// <summary>C204 fourth amendment: the runs of quick notes written into the piece.</summary>
        [ThreadStatic] internal static Action<List<Generators.Counterpoint.Figures.WrittenRun>>? ProbeQuaverRuns;
        [ThreadStatic] internal static Action<List<Generators.Counterpoint.Figures.WrittenRun>>? ProbeQuickFigures;
        /// <summary>C204 fourth amendment: the finished piece as it stands before any quaver is written:
        /// the voices, the lines that sound with them, the mode, the sections, the sections to be
        /// sung at half the note values, the seed. A probe keeps it to write the quavers again.</summary>
        [ThreadStatic] internal static Action<IReadOnlyList<IReadOnlyList<VoiceEvent>>, IReadOnlyList<IReadOnlyList<VoiceEvent>>, IReadOnlyCollection<int>,
            IReadOnlyList<(long Start, long End)>, IReadOnlyList<(long Start, long End)>, long>? ProbeBeforeQuavers;
        /// <summary>Ruling C204 twenty-second amendment: the user's own figures as written, taken up from voice to voice and as ornaments, for a test.</summary>
        [ThreadStatic] internal static Action<IReadOnlyList<Generators.Counterpoint.Figures.WrittenRun>>? ProbeEnteredFigures, ProbeOrnaments;
        /// <summary>Ruling C204 third amendment: how many sections of the piece are sung at half the note values, for a probe.</summary>
        [ThreadStatic] internal static Action<int>? ProbeHalvedSections;
        /// <summary>Ruling C204 fifteenth amendment: the pace of every section of the piece, for a probe.</summary>
        [ThreadStatic] internal static Action<IReadOnlyList<Generators.Counterpoint.Figures.PacedSection>>? ProbeSectionPaces;
        /// <summary>Test tap (ruling C188): what the cadence-formula pass made of the plans of
        /// a piece's first attempt. Per thread.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Cadences.CadenceFormulaPlanner.Tally>? ProbeCadenceFormulas;

        /// <summary>Ruling C182: the phrases of the plan's line that end in a full stop, where
        /// the technique in force plans full stops; null otherwise (no planner then reads
        /// the line for them).</summary>
        private static IReadOnlySet<int>? FullStopsOf(
            IReadOnlyList<VoiceEvent> line, IReadOnlyList<(ulong Start, ulong End)> phrases)
            => ByLengthPitchTogetherWriting.FullStopsPlanned
                ? Generators.Counterpoint.Cadences.ChantDivisions.FullStopPhrases(line, phrases) : null;
        /// <summary>Test tap (C146 first amendment): one line per decision of the composer's
        /// writing the close again with another way of the lowest voice ("lost 1, again 2",
        /// "kept 2", "first stands"; ways 0 from the fifth, 1 from the fourth, 2 by step).
        /// Null in production.</summary>
        [ThreadStatic] internal static Action<string>? ProbeLastCloseWritings;
        /// <summary>For the test tap above (ruling C150): where an ended search laboured,
        /// in one line: the voice, the bar and beat, and its commonest refusals there; then
        /// the commonest refusals of the whole search inside the last phrase.</summary>
        private static string HotSpotTold(JointVoiceSearchDeadEnd ended, int lastPhrase)
        {
            string laboured = ended.HotSpot is not { } hot
                ? "no place of labour recorded"
                : $"laboured at {hot.VoiceName} bar {hot.Bar} beat {hot.Beat:0.#}, phrase {hot.Phrase} of {lastPhrase}: "
                  + string.Join(", ", hot.Refusals.OrderByDescending(r => r.Count).Take(5)
                      .Select(r => $"{r.Reason}{(r.PartnerName is null ? "" : " against " + r.PartnerName)} x{r.Count}"));
            string inLast = ended.Diagnostics.RefusalsByPhrase is { } byPhrase && byPhrase.TryGetValue(lastPhrase, out var counts)
                ? string.Join(", ", counts.OrderByDescending(c => c.Value).Take(10).Select(c => $"{c.Key} x{c.Value}"))
                : "nothing counted";
            return $"{laboured}; in the last phrase: {inLast}; ended at phrase {ended.PhraseIndex}, deepest {ended.DeepestPhraseReached}";
        }
        /// <summary>Test tap (C147 trace): one line each time the piece is written once more
        /// with one of the last chord's rules lifted. Per thread; null in production.</summary>
        [ThreadStatic] internal static Action<string>? ProbeCloseWrittenAgain;

        /// <summary>C146 first amendment: the ways of the lowest voice not yet tried, his
        /// most common first (0 from the fifth, 1 from the fourth, 2 by step from above);
        /// a way he never takes in the mode (share nothing) is never tried.</summary>
        internal static List<int> NextLastBassWays(
            Generators.Counterpoint.Cadences.LastBassWays ways, IReadOnlyCollection<int> tried)
            => new[] { (Way: 0, Share: ways.FromTheFifth), (Way: 1, Share: ways.FromTheFourth), (Way: 2, Share: ways.ByStepFromAbove) }
                .Where(w => w.Share > 0 && !tried.Contains(w.Way))
                .OrderByDescending(w => w.Share).Select(w => w.Way).ToList();

        /// <summary>C146 first amendment: whether the piece's last sonority — every note
        /// sounding at the last onset of any voice, the chant's among them where it sounds
        /// (<paramref name="soundingCantus"/>, null where it does not) — holds a major third
        /// above its lowest tone.</summary>
        internal static bool LastSonorityHoldsMajorThird(
            JointVoiceSearchSuccess written, IReadOnlyList<VoiceEvent>? soundingCantus)
        {
            var notes = written.Voices.SelectMany(v => v.Events)
                .Concat(soundingCantus ?? Array.Empty<VoiceEvent>()).ToList();
            if (notes.Count == 0) return false;
            long lastOn = notes.Max(e => e.StartChronons);
            var sounding = notes.Where(e => e.StartChronons <= lastOn && e.StartChronons + e.LengthChronons > lastOn)
                .Select(e => e.Pitch).ToList();
            int lowest = sounding.Min();
            return sounding.Any(p => ((p - lowest) % 12 + 12) % 12 == 4);
        }

        /// <summary>Ruling C147: what the piece's last sonority — every note sounding at the
        /// last onset of any voice, the chant's among them where it sounds — holds that the
        /// style's rules for it refuse, in words for the user: a minor third or another tone
        /// over the lowest (C143), or a major third in a voice the plan of the last close
        /// (<paramref name="plans"/>, the entry for <paramref name="lastPhrase"/>) did not give
        /// it (C147). With <paramref name="majorThirdAlways"/> (ruling C150: the style's
        /// table names MajorThirdFirst for the piece's mode), a last sonority holding no
        /// major third is stated too. Null when it holds nothing of the kind.</summary>
        internal static string? LastChordLapse(
            JointVoiceSearchSuccess written, IReadOnlyList<VoiceEvent>? soundingCantus,
            IReadOnlyList<Generators.Counterpoint.Cadences.CadencePlanEntry>? plans, int lastPhrase,
            bool majorThirdAlways = false)
        {
            static int Pc(int x) => ((x % 12) + 12) % 12;
            var all = written.Voices.SelectMany(v => v.Events)
                .Concat(soundingCantus ?? Array.Empty<VoiceEvent>()).ToList();
            if (all.Count == 0) return null;
            long lastOn = all.Max(e => e.StartChronons);
            bool Sounds(VoiceEvent e) => e.StartChronons <= lastOn && e.StartChronons + e.LengthChronons > lastOn;
            var sounding = all.Where(Sounds).Select(e => e.Pitch).ToList();
            if (sounding.Count == 0) return null;
            int lowest = sounding.Min();
            string Over(int p) => $"{ToneName(p)} over {ToneName(lowest)}";

            var other = sounding.Where(p => Pc(p - lowest) is not (0 or 4 or 7)).ToList();
            if (other.Count > 0)
            {
                int p = other[0];
                string what = Pc(p - lowest) == 3 ? "a minor third" : "a tone other than the final, its fifth and its major third";
                return $"the last chord holds {what} ({Over(p)}), which the style refuses there; "
                       + "it could not be closed without it";
            }

            // Ruling C150: the style's close in this mode always holds the major third.
            if (majorThirdAlways && !sounding.Any(p => Pc(p - lowest) == 4))
                return $"the last chord holds no major third over {ToneName(lowest)}, which the style's close "
                       + "in this mode always holds; it could not be closed with one";

            var entry = plans?.FirstOrDefault(e => e.Phrase == lastPhrase);
            for (int slot = 0; slot < written.Voices.Count; slot++)
            {
                var third = written.Voices[slot].Events.Where(Sounds).Select(e => (int?)e.Pitch)
                    .FirstOrDefault(p => p is int q && Pc(q - lowest) == 4);
                if (third is not int t) continue;
                bool planned = entry?.Voices.Any(v => v.Slot == slot
                    && v.Pins.Any(pin => pin.ClosingTone && Pc(pin.Pitch - t) == 0)) ?? false;
                if (!planned)
                    return $"the last chord holds a major third ({Over(t)}) in a voice the plan did not give it to; "
                           + "it could not be closed without it";
            }
            return null;
        }

        /// <summary>A tone's letter name in words, for the user ("F sharp", "B flat").</summary>
        private static string ToneName(int midi) => Pc12(midi) switch
        {
            0 => "C", 1 => "C sharp", 2 => "D", 3 => "E flat", 4 => "E", 5 => "F",
            6 => "F sharp", 7 => "G", 8 => "G sharp", 9 => "A", 10 => "B flat", _ => "B",
        };

        private static int Pc12(int x) => ((x % 12) + 12) % 12;

        /// <summary>Probe (2026-11-03, C109): handed each drawn form plan, per
        /// thread. Null in production.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Form.FormPlan>? ProbeFormPlanBuilt;

        /// <summary>Probe (2026-11-14, the chant-led plan): given the melody's notes, the
        /// mode and the span, returns the plan to use in place of the drawn one and the
        /// vocabulary its soggetti stand in; null = the drawn plan. Per thread; null in
        /// production.</summary>
        [ThreadStatic] internal static Func<IReadOnlyList<VoiceEvent>, Generators.Counterpoint.ModeContext, ulong?,
            (Generators.Counterpoint.Form.FormPlan Plan, Generators.Counterpoint.Figures.FigureVocabulary Source)?>? ProbeChantLedPlan;

        /// <summary>Probe (2026-11-14): the frame (notes and phrase spans) for a plan, in
        /// place of the emitter's; null = the emitter's. Per thread; null in production.</summary>
        [ThreadStatic] internal static Func<Generators.Counterpoint.Form.FormPlan,
            (IReadOnlyList<VoiceEvent> Events, IReadOnlyList<(ulong Start, ulong End)> Phrases)?>? ProbeScaffoldReplace;

        /// <summary>Probe (2026-11-14): the silent frame's notes may be replaced (same
        /// starts and lengths expected, pitches changed). Per thread; null in production.</summary>
        [ThreadStatic] internal static Func<IReadOnlyList<VoiceEvent>, IReadOnlyList<VoiceEvent>>? ProbeScaffoldRewrite;

        /// <summary>Probe (2026-11-14): handed the silent frame's notes as the form
        /// plan emits them, per thread. Null in production.</summary>
        [ThreadStatic] internal static Action<IReadOnlyList<VoiceEvent>>? ProbeScaffoldEmitted;

        /// <summary>Probe (2026-11-03, the C109 slowdown): handed each joint-search
        /// attempt's outcome, success or dead end, per thread. Null in production.</summary>
        [ThreadStatic] internal static Action<JointVoiceSearchResult>? ProbeSearchOutcome;

        /// <summary>Probe (2026-11-03, the C109 slowdown): a close whose closing
        /// tones would sound a dissonance against a soggetto tone pinned at its
        /// arrival takes another degree from the corpus's cadence-degree mix,
        /// among those that sound well there. False in production.</summary>
        internal static bool ProbeConsonantCloses;
        /// <summary>Probe, off (0) in production: the probability that a voice outside a
        /// close's cantizans and basizans sings through that close (every close but the
        /// piece's last). Test switch SILENT_FRAME_CLOSE_THROUGH.</summary>
        internal static double ProbeCloseSingThroughShare;
        /// <summary>Test switch, null in production: stands in place of the style's
        /// <c>CadenceProfile.LeadingNoteTritoneShare</c> (C156 eighth amendment).</summary>
        [ThreadStatic] internal static double? ProbeLeadingNoteTritoneShare;
        /// <summary>Probe: the cantizans and basizans are freed by the same draw (a ceiling test).</summary>
        internal static bool ProbeCloseSingThroughKernelToo;
        /// <summary>Probe: a voice keeping its part in a close may leave its closing tone at the bar middle.</summary>
        internal static bool ProbeCloseOpensKernel;

        /// <summary>Probe: per thread, how many closes were re-chosen and how
        /// many found no degree that sounds well. Null in production.</summary>
        [ThreadStatic] internal static Action<int, int>? ProbeClosesRetuned;

        /// <summary>Probe (2026-11-04): what the first solve attempt planned
        /// from, and <paramref name="PlanAll"/>, which plans the cadences, the
        /// entries and the release from a scaffold and its phrases exactly as
        /// that attempt does.</summary>
        internal sealed record CadenceMoveProbeContext(
            Generators.Counterpoint.Form.FormPlan Plan,
            ModeContext Mode,
            long Seed,
            IReadOnlyList<VoiceEvent> Scaffold,
            IReadOnlyList<(ulong Start, ulong End)> Phrases,
            Func<IReadOnlyList<VoiceEvent>, IReadOnlyList<(ulong Start, ulong End)>,
                (IReadOnlyList<Generators.Counterpoint.Cadences.CadencePlanEntry> Cadences,
                 IReadOnlyList<Generators.Counterpoint.Imitation.ImitationPlanEntry> Imitation)> PlanAll);

        /// <summary>Probe (2026-11-04, how far a cadence inside a point must
        /// move to clear the soggetto): handed the first attempt's context, per
        /// thread. Null in production.</summary>
        [ThreadStatic] internal static Action<CadenceMoveProbeContext>? ProbeCadenceMoveContext;

        /// <summary>Probe (C111): handed the move pass's counts, per thread.
        /// Null in production.</summary>
        [ThreadStatic] internal static Action<Generators.Counterpoint.Form.InnerCadenceFitting.Summary>? ProbeInnerCadencesFitted;

        /// <summary>Probe (C111): handed the first attempt's fallback counts —
        /// statements ended before an arrival, and clashes left because the
        /// clashing tone is the statement's first — per thread. Null in
        /// production.</summary>
        [ThreadStatic] internal static Action<int, int>? ProbeStatementsEnded;

        /// <summary>
        /// Ruling C224 stage 2: the given notes at which the free voice on that side and at that
        /// place is silent: those that lie wholly inside one of its silences. A given note is the
        /// time from its start (the first: from the piece's start) to the next given note's start
        /// (the last: to its own end).
        /// </summary>
        internal static IReadOnlyCollection<int> SilentGivens(
            IReadOnlyList<VoiceSilence> silences, bool above, int stackIndex, IReadOnlyList<VoiceEvent> given)
        {
            var silent = new SortedSet<int>();
            var mine = silences.Where(s => s.Above == above && s.StackIndex == stackIndex).ToList();
            if (mine.Count == 0) return silent;
            for (int g = 0; g < given.Count; g++)
            {
                long from = g == 0 ? Math.Min(0, given[0].StartChronons) : given[g].StartChronons;
                long to = g + 1 < given.Count ? given[g + 1].StartChronons : given[g].StartChronons + Math.Max(1, given[g].LengthChronons);
                if (mine.Any(s => s.Start <= from && to <= s.End)) silent.Add(g);
            }
            return silent;
        }

        /// <summary>
        /// Ruling C124 second amendment (2026-11-08): the given notes a user's changes
        /// to one voice make the user's, and the voice's notes there. A given note is
        /// the time from its start to the next given note's start (the last one to the
        /// end); it is the user's when a changed span overlaps it, and then also every
        /// given note one of the voice's notes there reaches into, so no note of the
        /// user's is cut and no note of the engine's overlaps one.
        /// </summary>
        internal static (IReadOnlyCollection<int> Owned, List<VoiceEvent> Events) UserOwnedGivens(
            UserVoiceNotes notes, IReadOnlyList<VoiceEvent> given)
        {
            var owned = new SortedSet<int>();
            if (given.Count == 0) return (owned, new List<VoiceEvent>());
            long From(int g) => g == 0 ? long.MinValue : given[g].StartChronons;
            long To(int g) => g + 1 < given.Count ? given[g + 1].StartChronons : long.MaxValue;
            static bool Overlaps(long a0, long a1, long b0, long b1) => a0 < b1 && b0 < a1;
            for (int g = 0; g < given.Count; g++)
                foreach (var (s, e) in notes.ChangedSpans)
                    if (Overlaps(s, Math.Max(e, s + 1), From(g), To(g))) { owned.Add(g); break; }
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var ev in notes.ScoreEvents)
                {
                    long e0 = ev.StartChronons, e1 = ev.StartChronons + Math.Max(1, ev.LengthChronons);
                    if (!owned.Any(g => Overlaps(e0, e1, From(g), To(g)))) continue;
                    for (int g = 0; g < given.Count; g++)
                        if (!owned.Contains(g) && Overlaps(e0, e1, From(g), To(g))) { owned.Add(g); grew = true; }
                }
            }
            var events = notes.ScoreEvents
                .Where(ev => owned.Any(g => Overlaps(ev.StartChronons, ev.StartChronons + Math.Max(1, ev.LengthChronons), From(g), To(g))))
                .OrderBy(ev => ev.StartChronons)
                .ToList();
            return (owned, events);
        }

        /// <summary>
        /// Ruling C124 fourth amendment (2026-11-08, his "Have the analysis sidebar give me
        /// an analysis of my correction in terms of its deviations from the selected
        /// style"): every note the user changed by hand — in a composed voice (the notes
        /// a changed span touches) or a cantus tone changed at the user's word — judged by
        /// the style's own rules (<see cref="FinishedScoreRuleCheck"/>, the search's
        /// refusals asked of a written note) in the piece as it now stands: the voices top
        /// to bottom by their middle pitch, the phrases arriving on the cantus's last note
        /// of each. Null when nothing was changed or the check could not be made.
        /// </summary>
        private static IReadOnlyList<UserNoteVerdict>? JudgeUserNotes(
            IReadOnlyList<VoiceEvent> cantus, bool cantusSounds,
            IReadOnlyList<SolvedVoice> voices,
            IReadOnlyList<UserVoiceNotes>? userNotes,
            IReadOnlyList<Generators.Counterpoint.CantusToneSuggestion>? cantusChanges,
            IReadOnlyList<(long Start, long End)> phrases,
            ModeContext mode, RuleCheckStyle style)
        {
            bool anyVoice = userNotes is { Count: > 0 };
            bool anyCantus = cantusSounds && cantusChanges is { Count: > 0 };
            if (!anyVoice && !anyCantus) return null;
            try
            {
                // The voices top to bottom (the check reads score order): each free voice
                // as written (the user's notes in it), and the cantus when it sounds.
                var lines = new List<(string Name, IReadOnlyList<VoiceEvent> Events, int Slot)>();
                for (int s = 0; s < voices.Count; s++)
                    if (voices[s].Events.Count > 0) lines.Add((voices[s].Slot.Name, voices[s].Events, s));
                if (cantusSounds && cantus.Count > 0) lines.Add(("Cantus", cantus, -1));
                static double Middle(IReadOnlyList<VoiceEvent> ev)
                {
                    var p = ev.Select(e => e.Pitch).OrderBy(x => x).ToList();
                    return p.Count == 0 ? 0 : p[p.Count / 2];
                }
                lines = lines.OrderByDescending(l => Middle(l.Events)).ToList();
                var arrivals = new List<(long, int)>();
                foreach (var (_, end) in phrases)
                {
                    var last = cantus.Where(e => e.StartChronons < end).OrderBy(e => e.StartChronons).LastOrDefault();
                    if (last.LengthChronons > 0 && (arrivals.Count == 0 || arrivals[^1].Item1 < last.StartChronons))
                        arrivals.Add((last.StartChronons, last.Pitch));
                }
                var score = new FinishedScore(
                    lines.Select(l => (IReadOnlyList<ScoreNote>)l.Events
                        .Select(e => new ScoreNote(e.StartChronons, e.LengthChronons, e.Pitch)).ToList()).ToList(),
                    mode, arrivals);

                var verdicts = new List<UserNoteVerdict>();
                void Judge(int line, VoiceEvent note)
                {
                    var events = lines[line].Events;
                    int index = -1;
                    for (int i = 0; i < events.Count; i++)
                        if (events[i].StartChronons == note.StartChronons) { index = i; break; }
                    if (index < 0) return;
                    var refusals = FinishedScoreRuleCheck.Refusals(score, style, line, index, events[index].Pitch);
                    verdicts.Add(new UserNoteVerdict(lines[line].Name, note.StartChronons, events[index].Pitch, refusals));
                }
                if (anyVoice)
                    foreach (var un in userNotes!)
                    {
                        int line = lines.FindIndex(l => l.Slot == un.Slot);
                        if (line < 0) continue;
                        foreach (var e in lines[line].Events)
                            if (un.ChangedSpans.Any(sp => e.StartChronons < Math.Max(sp.End, sp.Start + 1)
                                                          && sp.Start < e.StartChronons + e.LengthChronons))
                                Judge(line, e);
                    }
                if (anyCantus)
                {
                    int line = lines.FindIndex(l => l.Slot == -1);
                    if (line >= 0)
                        foreach (var change in cantusChanges!)
                            if (lines[line].Events.FirstOrDefault(e => e.StartChronons == change.StartChronons) is { LengthChronons: > 0 } note)
                                Judge(line, note);
                }
                return verdicts.OrderBy(v => v.Start).ThenBy(v => v.VoiceName).ToList();
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents", "C124: the user's notes could not be judged: " + ex.Message);
                return null;
            }
        }

        /// <summary>C124 second amendment: the kept voices with the user's given notes
        /// taken out (no figure, no notes there) — the user's notes stand there instead.</summary>
        private static IReadOnlyList<KeptVoice?> StripUserOwned(
            IReadOnlyList<KeptVoice?> kept, IReadOnlyCollection<int>?[] owned, IReadOnlyList<VoiceEvent> given)
        {
            if (owned.All(o => o is null)) return kept;
            var result = new KeptVoice?[kept.Count];
            for (int v = 0; v < kept.Count; v++)
            {
                result[v] = kept[v];
                if (kept[v] is not { } voice || v >= owned.Length || owned[v] is not { Count: > 0 } mine) continue;
                long From(int g) => g == 0 ? long.MinValue : given[g].StartChronons;
                long To(int g) => g + 1 < given.Count ? given[g + 1].StartChronons : long.MaxValue;
                bool InMine(VoiceEvent e) => mine.Any(g => e.StartChronons < To(g) && From(g) < e.StartChronons + Math.Max(1, e.LengthChronons));
                var figures = voice.Figures.ToArray();
                foreach (int g in mine) if (g >= 0 && g < figures.Length) figures[g] = null;
                result[v] = voice with
                {
                    Events = voice.Events.Where(e => !InMine(e)).ToList(),
                    Figures = figures,
                    FixedStarts = voice.FixedStarts?.Where(s => !mine.Any(g => s >= From(g) && s < To(g))).ToList(),
                };
            }
            return result;
        }

        /// <summary>C124 second amendment: a solved (or partial) voice with the user's
        /// own notes put back in place, in time order.</summary>
        private static SolvedVoice WithUserNotes(SolvedVoice voice, Dictionary<int, List<VoiceEvent>> userEventsBySlot, int slot)
        {
            if (!userEventsBySlot.TryGetValue(slot, out var mine) || mine.Count == 0) return voice;
            bool Overlapped(VoiceEvent e) => mine.Any(u =>
                e.StartChronons < u.StartChronons + u.LengthChronons && u.StartChronons < e.StartChronons + e.LengthChronons);
            var merged = voice.Events.Where(e => !Overlapped(e)).Concat(mine).OrderBy(e => e.StartChronons).ToList();
            return voice with { Events = merged };
        }

        /// <summary>Probe (the C109 slowdown): the scaffold with each dissonant
        /// close re-chosen (see <see cref="ProbeConsonantCloses"/>), or null
        /// when none was. Each candidate degree is judged by planning the
        /// cadences and releasing the busy voices exactly as the solve does.</summary>
        private static IReadOnlyList<VoiceEvent>? RetuneDissonantCloses(
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            ModeContext mode, long seed, bool cantusSounds,
            IReadOnlyList<Generators.Counterpoint.Imitation.ImitationPlanEntry>? imitationPlans,
            Generators.Counterpoint.Imitation.ImitationPointLayout layout,
            CadenceProfile? cadenceProfile,
            out int retuned, out int unresolved)
        {
            retuned = 0;
            unresolved = 0;
            if (imitationPlans is null || imitationPlans.Count == 0) return null;
            var cadenceOptions = Generators.Counterpoint.CounterpointPlanSettings.Current.Cadence;
            // C156: the style's cadence-degree shares, as the form planner draws them.
            var degrees = ((ProbeFormOptions?.Cadence) ?? cadenceProfile ?? PalestrinaCorpusProfiles.Cadence).DegreeShares();
            int NearestOfDegree(int steps)
            {
                if (steps == 0) return mode.Finalis;
                int walked = Generators.Counterpoint.Form.FormPlanScaffoldEmitter.StepDegrees(mode.Finalis, steps, mode);
                int offset = ((walked - mode.Finalis) % 12 + 12) % 12;
                return offset <= 6 ? mode.Finalis + offset : mode.Finalis + offset - 12;
            }
            var lastOf = new int[phrases.Count];
            for (int q = 0; q < phrases.Count; q++) lastOf[q] = -1;
            for (int g = 0; g < cf.Count; g++)
                for (int q = phrases.Count - 1; q >= 0; q--)
                    if ((ulong)cf[g].StartChronons >= phrases[q].Start) { lastOf[q] = g; break; }
            var entries = imitationPlans.SelectMany(p => p.Entries).ToList();

            // −1 = nothing to judge (no soggetto tone at the arrival, or no
            // cadence plan left); 0 = every closing tone sounds well against
            // every soggetto tone there; 1 = a second, seventh or tritone, or a
            // fourth over the lowest of them.
            int Judge(IReadOnlyList<VoiceEvent> c, int q)
            {
                int last = lastOf[q];
                var stated = entries.SelectMany(e => e.Pins
                        .Where(p => p.GivenIndex == last && p.AttackOrdinal == 0 && p.StatementTone)
                        .Select(p => (e.Slot, p.Pitch)))
                    .ToList();
                if (stated.Count == 0) return -1;
                var plans = Generators.Counterpoint.Cadences.CadencePlanner.Plan(
                    c, phrases, freeSlots, mode, cadenceOptions, seed, cantusSounds);
                var releasedPlans = Generators.Counterpoint.Imitation.InteriorCadenceRelease.Release(
                    plans, imitationPlans, c, phrases, layout, freeSlots.Count, out _, out _);
                var cad = releasedPlans.FirstOrDefault(x => x.Phrase == q);
                if (cad is null) return -1;
                var busy = stated.Select(s => s.Slot).ToHashSet();
                if (!cad.Voices.Any(v => !busy.Contains(v.Slot) && v.Pins.Any(p => p.ClosingTone))) return -1;
                // The test is C111's (InnerCadenceFitting.ClashingStatements).
                return Generators.Counterpoint.Form.InnerCadenceFitting
                    .ClashingStatements(cad, imitationPlans, last).Count > 0 ? 1 : 0;
            }

            var current = cf.ToList();
            bool changed = false;
            for (int q = 0; q < phrases.Count - 1; q++)
            {
                if (lastOf[q] < 0 || Judge(current, q) != 1) continue;
                int original = current[lastOf[q]].Pitch;
                var fits = new List<(int Pitch, double Weight)>();
                foreach (var (steps, weight) in degrees)
                {
                    if (weight <= 0) continue;
                    int pitch = NearestOfDegree(steps);
                    if (pitch == original) continue;
                    var trial = current.ToList();
                    trial[lastOf[q]] = trial[lastOf[q]] with { Pitch = pitch };
                    if (Judge(trial, q) == 0) fits.Add((pitch, weight));
                }
                if (fits.Count == 0) { unresolved++; continue; }
                ulong z = (ulong)seed + 0xC109C0DE5A5A5A5AUL * (ulong)(q + 1);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                double mark = (z >> 11) * (1.0 / (1UL << 53)) * fits.Sum(f => f.Weight);
                int chosen = fits[^1].Pitch;
                foreach (var (pitch, weight) in fits)
                {
                    mark -= weight;
                    if (mark < 0) { chosen = pitch; break; }
                }
                current[lastOf[q]] = current[lastOf[q]] with { Pitch = chosen };
                retuned++;
                changed = true;
            }
            return changed ? current : null;
        }

        /// <summary>Which corpus window the top voice takes on the probe path.</summary>
        internal enum CorpusTopWindowKind { Off, Median, Envelope }

        /// <summary>Probe (2026-10-29, the work list's first correction, C95):
        /// the top voice above the chant takes its window from the corpus's
        /// register instead of the chant's compass plus the reach per stack.
        /// Off (production) = the standing windows; every production run is
        /// byte-identical.</summary>
        internal static CorpusTopWindowKind ProbeCorpusTopWindow;

        /// <summary>The top voice's window from the corpus's register, the chant
        /// standing as the tenor (the corpus's tenor is the cantus-bearing voice):
        /// PALESTRINA_ANALYSIS.md §21a, the outer-top voice's lowest and highest
        /// note against the tenor's, 1,318 movements. Median = the medians (low
        /// = tenor's low + 12, high = tenor's high + 10); Envelope = the 10th
        /// percentile of the low edge and the 90th of the high edge (+7, +12),
        /// the window holding eight in ten of Palestrina's top voices.</summary>
        internal static Ambitus CorpusTopVoiceWindow(
            IReadOnlyList<VoiceEvent> cfEvents, CorpusTopWindowKind kind)
        {
            int lo = cfEvents.Min(e => e.Pitch);
            int hi = cfEvents.Max(e => e.Pitch);
            var (below, above) = kind == CorpusTopWindowKind.Envelope ? (7, 12) : (12, 10);
            int top = hi + above;
            return new Ambitus(Math.Min(lo + below, top), top);
        }

        /// <summary>Which windows the voices take where the chant does not sound.</summary>
        internal enum PartWindowKind { Standing, Median, Envelope, Drawn, DrawnEdgesSeparately, DrawnLowestThenSpan }

        /// <summary>RULINGS C62 third to sixth amendments: where the chant does
        /// not sound, each florid voice takes its part's compass against the
        /// mode's final, drawn per piece: the tenor's against the final, then
        /// each other voice's against that tenor. DrawnLowestThenSpan
        /// (production, the sixth amendment) draws each lowest note, then the
        /// span from the corpus's spans. For the probe: Drawn = one rank shared
        /// by both edges (the fifth amendment's); DrawnEdgesSeparately = a rank
        /// for each edge; Median = the medians of the lowest and highest note;
        /// Envelope = the lowest note's 10th percentile to the highest note's
        /// 90th; Standing = the windows stacked on the chant, as before
        /// 2026-10-30.</summary>
        internal static PartWindowKind PartWindows = PartWindowKind.DrawnLowestThenSpan;

        /// <summary>The corpus's voice positions (PALESTRINA_ANALYSIS.md §21).</summary>
        internal enum PartPosition { OuterTop, InternalAbove, Tenor, InternalBelow, OuterBottom }

        // Ruling C202 (2026-12-24): the ranges are the STYLE's (VoiceRangeProfile, where
        // Palestrina's figures stand with their sources). The two tables below are his and
        // are read by test switches only (PartWindowKind.Drawn, DrawnEdgesSeparately).

        /// <summary>§21d: his tenor's highest note against the final at the 10th percentile,
        /// by mode. Read by a test switch only.</summary>
        private static readonly Dictionary<string, int> ProbeTenorHighestAt10th = new()
        {
            ["Dorian"] = 10, ["Mixolydian"] = 9, ["Aeolian"] = 5, ["Lydian"] = 12, ["Phrygian"] = 8, ["Ionian"] = 9,
        };

        /// <summary>§21a: each position's highest note against the tenor's highest, at the
        /// 10th, 20th … 90th percentile. Read by a test switch only.</summary>
        private static readonly Dictionary<PartPosition, int[]> ProbeHighestAgainstTenorDeciles = new()
        {
            [PartPosition.OuterTop] = new[] { 7, 8, 10, 10, 10, 10, 10, 12, 12 },
            [PartPosition.InternalAbove] = new[] { 0, 0, 2, 3, 3, 4, 5, 5, 8 },
            [PartPosition.InternalBelow] = new[] { -7, -7, -7, -7, -5, -5, -5, -4, -3 },
            [PartPosition.OuterBottom] = new[] { -9, -7, -7, -7, -7, -6, -5, -5, -4 },
        };

        /// <summary>One part's nine figures in a style's table; null where the table holds
        /// none for it.</summary>
        private static IReadOnlyList<int>? FiguresOf(FiguresByPart table, PartPosition position) => position switch
        {
            PartPosition.OuterTop => table.HighestVoice,
            PartPosition.InternalAbove => table.InnerVoiceAboveTheTenor,
            PartPosition.Tenor => table.Tenor,
            PartPosition.InternalBelow => table.InnerVoiceBelowTheTenor,
            _ => table.LowestVoice,
        };

        /// <summary>One part's nine figures as they are read: the style's, or Palestrina's where
        /// the style's table leaves the part out (the styles for five and six voices, whose
        /// voices take their ranges by place).</summary>
        private static IReadOnlyList<int> FiguresRead(VoiceRangeProfile ranges, Func<VoiceRangeProfile, FiguresByPart> table, PartPosition position) =>
            FiguresOf(table(ranges), position) ?? FiguresOf(table(PalestrinaCorpusProfiles.VoiceRanges), position)!;

        /// <summary>One part's range in the named mode; null where the style's table holds no
        /// line for the mode.</summary>
        private static PartRange? RangeOf(VoiceRangeProfile ranges, string corpusMode, PartPosition position) =>
            ranges.RangesOf(corpusMode) is not { } line ? null : position switch
            {
                PartPosition.OuterTop => line.HighestVoice,
                PartPosition.InternalAbove => line.InnerVoiceAboveTheTenor,
                PartPosition.Tenor => line.Tenor,
                PartPosition.InternalBelow => line.InnerVoiceBelowTheTenor,
                _ => line.LowestVoice,
            };

        /// <summary>Each voice's corpus position from its place in the
        /// texture (RULINGS C62 seventh amendment), the voices given as their
        /// side of the Cantus line and their stack distance from it (the
        /// Cantus line itself above, at distance 0). The top voice is the
        /// outer top and the lowest the outer bottom; the voice second from
        /// the bottom is the tenor, as the corpus picks the tenor where no
        /// voice is named one (with two voices, the lower; with one, that
        /// one); every voice between the top and the tenor is internal above
        /// it. The result is indexed as the input.</summary>
        internal static PartPosition[] PartPositionsByPlace(IReadOnlyList<(bool Above, int StackIndex)> voices)
        {
            var topDown = Enumerable.Range(0, voices.Count)
                .OrderByDescending(i => voices[i].Above ? voices[i].StackIndex : -voices[i].StackIndex)
                .ToList();
            int tenorPlace = voices.Count >= 3 ? voices.Count - 2 : voices.Count - 1;
            var positions = new PartPosition[voices.Count];
            for (int place = 0; place < topDown.Count; place++)
                positions[topDown[place]] =
                    place == tenorPlace ? PartPosition.Tenor
                    : place == 0 ? PartPosition.OuterTop
                    : place == topDown.Count - 1 ? PartPosition.OuterBottom
                    : place < tenorPlace ? PartPosition.InternalAbove
                    : PartPosition.InternalBelow;
            return positions;
        }

        /// <summary>Each voice's place from the top of the texture (0 = the highest), the
        /// voices given as for <see cref="PartPositionsByPlace"/>.</summary>
        internal static int[] PlacesFromTheTop(IReadOnlyList<(bool Above, int StackIndex)> voices)
        {
            var places = new int[voices.Count];
            int place = 0;
            foreach (int i in Enumerable.Range(0, voices.Count)
                .OrderByDescending(i => voices[i].Above ? voices[i].StackIndex : -voices[i].StackIndex))
                places[i] = place++;
            return places;
        }

        /// <summary>Ruling C209, stage 2: the figures of a generated voice's place where the
        /// texture is of five or six voices, the sounding melody (above, at distance 0) counted
        /// among them; null in other textures, where the part's figures are read. A style with no
        /// ranges by place of its own (Lassus, Gesualdo) reads Palestrina's.</summary>
        private static PlaceRange? RangeOfPlace(VoiceRangeProfile ranges, IReadOnlyList<FreeVoiceSlotSpec> freeSlots, bool withAMelody, int slot)
        {
            var voices = freeSlots.Select(f => (f.Above, f.StackIndex)).ToList();
            if (withAMelody) voices.Add((true, 0));
            var byPlace = ranges.RangesByPlace ?? PalestrinaByNumberOfVoices.RangesByPlaceFor(voices.Count);
            return byPlace?.Of(voices.Count, PlacesFromTheTop(voices)[slot]);
        }

        /// <summary>Probe: true = the Cantus line is the tenor whatever its
        /// place, the voices above and below it placed by their stacks (the
        /// assignment before the C62 seventh amendment, kept for measuring).
        /// False in production.</summary>
        internal static bool ProbeCantusLineIsTenor;

        /// <summary>Whether a window kind is drawn per piece.</summary>
        internal static bool IsDrawn(PartWindowKind kind) =>
            kind is PartWindowKind.Drawn or PartWindowKind.DrawnEdgesSeparately or PartWindowKind.DrawnLowestThenSpan;

        /// <summary>The tenor's compass for one piece against the mode's §21d
        /// row, each rank placed between the 10th and 90th percentile and
        /// linear through the median. Drawn (C62 fourth amendment (a)): one
        /// rank shared by the lowest and highest note. DrawnEdgesSeparately:
        /// a rank for each. DrawnLowestThenSpan: the lowest note's rank, then
        /// the span from the style's spans. Null <paramref name="style"/> = Palestrina's.</summary>
        internal static (int Low, int High) DrawTenorCompass(
            string corpusMode, int final, Random draw, PartWindowKind kind = PartWindowKind.Drawn, VoiceRangeProfile? style = null)
        {
            var ranges = style ?? PalestrinaCorpusProfiles.VoiceRanges;
            var line = ranges.RangesOf(corpusMode) ?? throw new KeyNotFoundException($"The style's ranges hold no line for {corpusMode}.");
            var t = line.Tenor;
            double lowRank = draw.NextDouble();
            int low = final + ThroughMedian(t.LowestNoteAt10th, t.LowestNote, line.TenorLowestNoteAt90th, lowRank);
            // Ruling C183 (2026-12-12): the final stood in one octave for the mode, so
            // a lowest note drawn far from the median came out where his tenor never
            // sings (Ionian down to G2, Aeolian up to E4). His table states the lowest
            // note against the final in whichever octave of it lies nearest, so the
            // drawn note is moved by whole octaves into the octave his tenor's lowest
            // note keeps (C3 to B3), and the compass with it.
            int octaves = 0;
            if (!ProbePartRangesAsBefore)
            {
                while (low + octaves < ranges.TenorLowestNoteOctaveFrom) octaves += 12;
                while (low + octaves >= ranges.TenorLowestNoteOctaveFrom + 12) octaves -= 12;
            }
            low += octaves;
            int high = kind switch
            {
                PartWindowKind.DrawnLowestThenSpan => low + BetweenDeciles(ranges.Spans.Tenor!, draw.NextDouble()),
                PartWindowKind.DrawnEdgesSeparately => final + octaves + ThroughMedian(ProbeTenorHighestAt10th[corpusMode], t.HighestNote, t.HighestNoteAt90th, draw.NextDouble()),
                _ => final + octaves + ThroughMedian(ProbeTenorHighestAt10th[corpusMode], t.HighestNote, t.HighestNoteAt90th, lowRank),
            };
            return (Math.Min(low, high), Math.Max(low, high));
        }

        /// <summary>Test switch (ruling C183): true = the voices' ranges are drawn as before
        /// the ruling, the tenor's lowest note against the final in the mode's one octave and
        /// no range held inside Palestrina's lowest and highest note. Per thread.</summary>
        [ThreadStatic] internal static bool ProbePartRangesAsBefore;

        /// <summary>Ruling C183: one voice's range drawn for a piece, held inside the
        /// lowest and the highest note of the style's music (Palestrina: E2 and G5). A range that reaches outside them is
        /// drawn again from the same stream (the first draw is the one made before the
        /// ruling, so a range that lay inside is unchanged); where twenty-four draws all
        /// reach outside (the tenor's own range, or a given melody's, lies too far to one
        /// side), the last range drawn is moved, keeping its width, by the fewest
        /// semitones that bring it inside, its edges onto pitches of the mode.</summary>
        internal static Ambitus WithinTheStylesLimits(Func<Ambitus> drawOne, ModeContext mode, VoiceRangeProfile? style = null)
        {
            var ranges = style ?? PalestrinaCorpusProfiles.VoiceRanges;
            int lowest = ranges.LowestNote, highest = ranges.HighestNote;
            var window = drawOne();
            if (ProbePartRangesAsBefore) return window;
            bool Inside(Ambitus w) => w.Lowest >= lowest && w.Highest <= highest;
            for (int again = 0; again < 24 && !Inside(window); again++) window = drawOne();
            if (Inside(window)) return window;
            int move = window.Lowest < lowest
                ? lowest - window.Lowest : highest - window.Highest;
            int low = OntoMode(window.Lowest + move, move > 0), high = OntoMode(window.Highest + move, move > 0);
            if (low < lowest) low = OntoMode(lowest, true);
            if (high > highest) high = OntoMode(highest, false);
            return high > low ? new Ambitus(low, high) : window;

            int OntoMode(int pitch, bool upward)
            {
                if (mode.PitchClasses.IsDefaultOrEmpty) return pitch;
                for (int d = 0; d < 12; d++)
                    if (mode.IsInMode(pitch + (upward ? d : -d))) return pitch + (upward ? d : -d);
                return pitch;
            }
        }

        /// <summary>One voice's window for one piece: the tenor takes the
        /// drawn tenor compass; every other position draws its lowest note
        /// from §21a's deciles against the tenor's lowest. Drawn (C62 fourth
        /// amendment (b)): its highest note shares that rank, against the
        /// tenor's highest. DrawnEdgesSeparately: the highest note draws a
        /// rank of its own. DrawnLowestThenSpan: the highest note is the
        /// lowest plus a span drawn from the style's spans.</summary>
        internal static Ambitus DrawnPartWindow(
            PartPosition position, (int Low, int High) tenor, Random draw, PartWindowKind kind = PartWindowKind.Drawn, VoiceRangeProfile? style = null,
            PlaceRange? ofPlace = null)
        {
            if (position == PartPosition.Tenor) return new Ambitus(tenor.Low, tenor.High);
            var ranges = style ?? PalestrinaCorpusProfiles.VoiceRanges;
            double lowRank = draw.NextDouble();
            int low = tenor.Low + BetweenDeciles(ofPlace?.LowestNoteAgainstTheTenors ?? FiguresRead(ranges, r => r.LowestNoteAgainstTheTenors, position), lowRank);
            int high = kind switch
            {
                PartWindowKind.DrawnLowestThenSpan => low + BetweenDeciles(ofPlace?.Span ?? FiguresRead(ranges, r => r.Spans, position), draw.NextDouble()),
                PartWindowKind.DrawnEdgesSeparately => tenor.High + BetweenDeciles(ProbeHighestAgainstTenorDeciles[position], draw.NextDouble()),
                _ => tenor.High + BetweenDeciles(ProbeHighestAgainstTenorDeciles[position], lowRank),
            };
            return new Ambitus(Math.Min(low, high), Math.Max(low, high));
        }

        /// <summary>RULINGS C62 eighth amendment: a drawn window's edges are
        /// placed on pitches of the mode, as the corpus's lowest and highest
        /// notes always are. False = the edges stay where the draw put them,
        /// in semitones (before 2026-10-30 evening), kept for measuring.</summary>
        internal static bool PartWindowEdgesOnMode = true;

        /// <summary>A drawn window's edges placed on pitches of the mode
        /// (RULINGS C62 eighth amendment). The lowest note moves to the
        /// nearest pitch of the mode; the highest is then the pitch of the
        /// mode whose distance above that lowest note is nearest the drawn
        /// span. A pitch outside a diatonic mode lies a semitone from a pitch
        /// of the mode on either side, so each tie is broken by the draw.
        /// An unconstrained mode leaves the window as drawn.</summary>
        internal static (int Low, int High) EdgesOnMode((int Low, int High) drawn, ModeContext mode, Random draw)
        {
            if (mode.PitchClasses.IsDefaultOrEmpty) return drawn;
            int span = drawn.High - drawn.Low;
            int low = NearestInMode(drawn.Low, mode, draw);
            int high = NearestInMode(low + span, mode, draw);
            if (high <= low) high = NearestInMode(low + 1, mode, draw, upwardOnly: true);
            return (low, high);
        }

        private static int NearestInMode(int pitch, ModeContext mode, Random draw, bool upwardOnly = false)
        {
            for (int d = 0; d < 12; d++)
            {
                bool below = !upwardOnly && mode.IsInMode(pitch - d), above = mode.IsInMode(pitch + d);
                if (below && above) return d == 0 || draw.Next(2) == 0 ? pitch - d : pitch + d;
                if (below) return pitch - d;
                if (above) return pitch + d;
            }
            return pitch;
        }

        private static int ThroughMedian(int p10, int median, int p90, double rank) =>
            (int)Math.Round(rank < 0.5
                ? p10 + (median - p10) * (rank / 0.5)
                : median + (p90 - median) * ((rank - 0.5) / 0.5), MidpointRounding.AwayFromZero);

        private static int BetweenDeciles(IReadOnlyList<int> deciles, double rank)
        {
            double x = rank * (deciles.Count - 1);
            int i = Math.Min((int)x, deciles.Count - 2);
            return (int)Math.Round(deciles[i] + (deciles[i + 1] - deciles[i]) * (x - i), MidpointRounding.AwayFromZero);
        }

        /// <summary>The mode named as the corpus names it, from the final and
        /// the signature (the analysis tool's <c>CorpusModel.Mode</c>; F with
        /// one flat is Lydian, his 2026-08-16 ruling). A B-flat without a B
        /// counts as one flat. A pair the practice does not use falls back to
        /// Dorian.</summary>
        internal static string CorpusModeName(ModeContext mode)
        {
            int finalPc = ((mode.Finalis % 12) + 12) % 12;
            bool oneFlat = !mode.PitchClasses.IsDefaultOrEmpty
                && mode.PitchClasses.Contains(10) && !mode.PitchClasses.Contains(11);
            return (oneFlat ? 1 : 0, finalPc) switch
            {
                (0, 2) => "Dorian",
                (0, 4) => "Phrygian",
                (0, 5) => "Lydian",
                (0, 7) => "Mixolydian",
                (0, 9) => "Aeolian",
                (0, 0) => "Ionian",
                (1, 7) => "Dorian",
                (1, 9) => "Phrygian",
                (1, 10) => "Lydian",
                (1, 0) => "Mixolydian",
                (1, 2) => "Aeolian",
                (1, 5) => "Lydian",
                _ => "Dorian",
            };
        }

        /// <summary>The final as a pitch for the part windows: the mode's
        /// final in the octave that puts the tenor's median lowest note
        /// nearest the corpus's, F3 (the session's choice, C62 third
        /// amendment (a)). Dorian on D gives D3.</summary>
        /// <summary>Probe (C119): true = the given cantus firmus stays at the
        /// extractor's pitch, for the before side of the measurement.</summary>
        internal static bool ProbeCantusFirmusOctaveOff;

        /// <summary>Probe (C119 second part): true = with the chant given, the free
        /// voices keep the windows stacked on the chant, for the before side.</summary>
        internal static bool ProbeGivenChantPartWindowsOff;

        /// <summary>Test program only: the free voices with the top voice's planned high points
        /// (ruling C207), before the cadences are planned.</summary>
        [ThreadStatic] internal static Action<IReadOnlyList<FreeVoiceSlotSpec>, IReadOnlyList<(ulong Start, ulong End)>>? ProbeHighPoints;

        /// <summary>Probe: where a given melody sounds in the span, the top voice's
        /// range lies this many semitones above the melody's lowest and highest
        /// notes; 0 = the range drawn against the tenor as always. Per thread.</summary>
        [ThreadStatic] internal static int ProbeTopRangeAboveGiven;

        /// <summary>Palestrina's four-voice movements (498; EffectiveSopranoProbe,
        /// 2026-11-18): how many semitones the highest voice's highest note lies above
        /// the second-highest voice's highest note, and its lowest above that voice's
        /// lowest, with the number of movements showing the pair. Pairs found in one
        /// movement only are left out (27 movements). A negative
        /// <see cref="ProbeTopRangeAboveGiven"/> draws a pair from these.</summary>
        private static readonly (int High, int Low, int Pieces)[] TopAboveSecondPairs =
        {
            (7, 7, 73), (5, 5, 46), (7, 5, 44), (5, 7, 33), (0, 0, 31), (7, 10, 31), (7, 9, 28), (7, 8, 21), (5, 8, 13),
            (0, -2, 9), (0, 2, 9), (5, 10, 8), (7, 12, 7), (3, 5, 7), (7, 4, 7), (7, 6, 7), (5, 9, 6), (5, 12, 6), (0, 1, 6),
            (2, 0, 5), (7, 3, 5), (9, 7, 5), (7, 11, 4), (5, 6, 4), (5, 3, 4), (3, 2, 4), (3, 0, 4), (8, 7, 3), (3, 7, 3),
            (5, 2, 3), (5, 4, 3), (0, 5, 3), (7, 2, 3), (1, 7, 2), (-2, 0, 2), (4, 12, 2), (2, -1, 2), (6, 9, 2), (2, 2, 2),
            (0, 4, 2), (4, 7, 2), (8, 9, 2), (3, 3, 2), (2, 3, 2), (1, 4, 2), (3, 4, 2),
        };

        /// <summary>Probe (C119 second part): true = the other parts are drawn against a
        /// tenor compass drawn from the final even where the given chant is the tenor
        /// (53 of 96 solved, 2026-11-06), not against the chant's own compass.</summary>
        internal static bool ProbeGivenChantTenorFromFinal;

        /// <summary>Probe (the measurement behind C120's second amendment): how each
        /// other part's window is placed against the given chant where the chant is
        /// the tenor. Null = production since that amendment, the window's MIDDLE
        /// against the chant's middle (the style's MiddleAgainstTheTenorsHalfSemitones),
        /// the span from the part's spans (a part the table lacks, a voice inside
        /// below the tenor, keeps <see cref="PartWindows"/>' draw); "lowest" = the
        /// placement before it (<see cref="PartWindows"/>: the lowest note against
        /// the chant's lowest, the span from the part's spans); "edges" = the lowest
        /// against the chant's lowest and the highest against the chant's highest,
        /// at one drawn rank (§21a's deciles).</summary>
        internal static string? ProbeGivenChantPlacement;

        /// <summary>The "middle" placement (<see cref="ProbeGivenChantPlacement"/>).</summary>
        private static Ambitus MiddlePlacedWindow(PartPosition position, (int Low, int High) tenor, Random draw, VoiceRangeProfile ranges,
            PlaceRange? ofPlace = null)
        {
            double middle = (tenor.Low + tenor.High) / 2.0
                + BetweenDeciles(ofPlace?.MiddleAgainstTheTenorsHalfSemitones
                    ?? FiguresOf(ranges.MiddleAgainstTheTenorsHalfSemitones, position)!, draw.NextDouble()) / 2.0;
            int span = BetweenDeciles(ofPlace?.Span ?? FiguresRead(ranges, r => r.Spans, position), draw.NextDouble());
            int low = (int)Math.Round(middle - span / 2.0, MidpointRounding.AwayFromZero);
            return new Ambitus(low, low + span);
        }

        /// <summary>Ruling C119: the whole-octave shift that best fits a given
        /// cantus firmus into its part's compass — the part being the Cantus
        /// line's place in the texture (it stands above the below voices and
        /// under the above voices; <see cref="PartPositionsByPlace"/>), the
        /// compass that part's §21d median lowest and highest note against the
        /// final, the final's octave <see cref="PartFinal"/>'s. The shift
        /// minimizes the semitones of the chant lying outside the compass; ties
        /// go to the shift lying least outside the part's envelope (10th to 90th
        /// percentile), then to the one putting the chant's middle nearest the compass's.
        /// Zero where the mode has no §21d row. <paramref name="why"/> is the
        /// Inspector line.</summary>
        internal static int CantusFirmusOctaveShift(IReadOnlyList<VoiceEvent> chant, ModeContext mode,
            int aboveCount, int belowCount, out string why, VoiceRangeProfile? style = null)
        {
            var ranges = style ?? PalestrinaCorpusProfiles.VoiceRanges;
            int lo = chant.Min(e => e.Pitch), hi = chant.Max(e => e.Pitch);
            var places = new List<(bool Above, int StackIndex)> { (true, 0) };
            for (int s = 1; s <= aboveCount; s++) places.Add((true, s));
            for (int s = 1; s <= belowCount; s++) places.Add((false, s));
            var position = PartPositionsByPlace(places)[0];
            string partMode = CorpusModeName(mode);
            if (RangeOf(ranges, partMode, position) is not { } compass)
            {
                why = $"C119 cantus firmus octave: no corpus compass for {partMode} {position}; "
                    + $"the chant stays at {Name(lo)}–{Name(hi)}.";
                return 0;
            }
            int partFinal = PartFinal(mode, ranges);
            int targetLo = partFinal + compass.LowestNote, targetHi = partFinal + compass.HighestNote;
            // The envelope: the part's lowest note at its 10th percentile, its
            // highest at its 90th — where the part goes at all. It breaks the ties
            // the median compass leaves (a plagal chant an octave around its final
            // overhangs an authentic compass equally in either octave; measured on
            // seed 2, A3–A4 against D3–E4, where the first build's tie-break chose
            // A2–A3 and stood the bass window on D2).
            int envLo = partFinal + compass.LowestNoteAt10th, envHi = partFinal + compass.HighestNoteAt90th;
            int best = 0, bestOutside = int.MaxValue, bestEnvelope = int.MaxValue;
            double bestCentre = double.MaxValue;
            for (int k = -36; k <= 36; k += 12)
            {
                int outside = Math.Max(0, targetLo - (lo + k)) + Math.Max(0, (hi + k) - targetHi);
                int envelope = Math.Max(0, envLo - (lo + k)) + Math.Max(0, (hi + k) - envHi);
                double centre = Math.Abs((lo + hi) / 2.0 + k - (targetLo + targetHi) / 2.0);
                bool better = outside < bestOutside
                    || (outside == bestOutside && (envelope < bestEnvelope
                        || (envelope == bestEnvelope && centre < bestCentre)));
                if (better) { best = k; bestOutside = outside; bestEnvelope = envelope; bestCentre = centre; }
            }
            why = $"C119 cantus firmus octave: the given chant ({Name(lo)}–{Name(hi)}) takes the "
                + $"{position} part's place; its compass in {partMode} is {Name(targetLo)}–{Name(targetHi)}; "
                + (best == 0 ? "the chant stays where it is." : $"moved {(best < 0 ? "down" : "up")} {Math.Abs(best) / 12} octave(s), "
                    + $"to {Name(lo + best)}–{Name(hi + best)}.");
            return best;

            static string Name(int p) => Generators.Counterpoint.JointVoiceSearch.HotSpotAccount.PitchName(p);
        }

        /// <summary>Ruling C169 first amendment (2026-12-05): the chordal blocks the user chose at
        /// a phrase the sounding melody opens in long even notes
        /// (<see cref="ByLengthPitchTogetherWriting.BlockOpenings"/>), on this plan: the phrase
        /// that begins on the block's first measure and the given note struck there. An opening
        /// whose measure begins no phrase of the plan is left out. Null where none was chosen.</summary>
        private static IReadOnlyList<Generators.Counterpoint.Texture.ChordalBlockAtOpening>? ChosenBlockOpenings(
            IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong Start, ulong End)> phrases)
        {
            if (ByLengthPitchTogetherWriting.BlockOpenings is not { Count: > 0 } chosen) return null;
            var openings = new List<Generators.Counterpoint.Texture.ChordalBlockAtOpening>();
            foreach (var o in chosen)
            {
                int phrase = -1;
                for (int p = 0; p < phrases.Count && phrase < 0; p++)
                    if ((long)phrases[p].Start == o.BlockStart) phrase = p;
                int given = -1;
                for (int g = 0; g < cf.Count && given < 0; g++)
                    if (cf[g].StartChronons == o.BlockStart) given = g;
                if (phrase < 0 || given < 0) continue;
                openings.Add(new Generators.Counterpoint.Texture.ChordalBlockAtOpening(phrase, given, o.Measures));
            }
            return openings.Count > 0 ? openings : null;
        }

        internal static int PartFinal(ModeContext mode, VoiceRangeProfile? style = null)
        {
            var ranges = style ?? PalestrinaCorpusProfiles.VoiceRanges;
            int tenorLow = RangeOf(ranges, CorpusModeName(mode), PartPosition.Tenor)!.LowestNote;
            int finalPc = ((mode.Finalis % 12) + 12) % 12;
            int best = finalPc, bestDistance = int.MaxValue;
            for (int f = finalPc; f < 128; f += 12)
            {
                int distance = Math.Abs(f + tenorLow - ranges.TenorMedianLowestNote);
                if (distance < bestDistance) { best = f; bestDistance = distance; }
            }
            return best;
        }

        /// <summary>One position's §21d row, for the probe's report.</summary>
        internal static (int Low, int High, int LowP10, int HighP90) FinalRelativeCompassOf(
            string corpusMode, PartPosition position)
        {
            var c = RangeOf(PalestrinaCorpusProfiles.VoiceRanges, corpusMode, position)!;
            return (c.LowestNote, c.HighestNote, c.LowestNoteAt10th, c.HighestNoteAt90th);
        }

        /// <summary>One part's window against the placed final.</summary>
        internal static Ambitus PartWindow(string corpusMode, PartPosition position, int final, PartWindowKind kind, VoiceRangeProfile? style = null)
        {
            var c = RangeOf(style ?? PalestrinaCorpusProfiles.VoiceRanges, corpusMode, position)!;
            return kind == PartWindowKind.Envelope
                ? new Ambitus(final + c.LowestNoteAt10th, final + c.HighestNoteAt90th)
                : new Ambitus(final + c.LowestNote, final + c.HighestNote);
        }

        /// <summary>
        /// A Case-1 topology placing one free voice on the requested side of the CF
        /// at the requested stack distance. Register policy for the OPTION B paths
        /// (single composed voice and florid — unchanged by C9-28, their goldens
        /// are pinned): the idiom's default free ambitus serves stack 1 above; each
        /// further stack shifts an octave outward; below-voices mirror the default
        /// window under the final.
        /// </summary>
        internal static TextureTopology PlacementTopology(
            IIdiomRuleset idiom, ModeContext mode,
            IReadOnlyList<VoiceEvent> cfSlice, bool above, int stackIndex,
            SpeciesLevel species = SpeciesLevel.OneToOne)
        {
            var cfAmbitus = new Ambitus(
                Lowest: cfSlice.Min(e => e.Pitch),
                Highest: cfSlice.Max(e => e.Pitch));

            var baseline = idiom.AmbitusFor(VoiceKind.Free, mode);
            int shift = 12 * (stackIndex - 1);

            Ambitus freeAmbitus;
            if (above)
            {
                freeAmbitus = new Ambitus(baseline.Lowest + shift, baseline.Highest + shift);
            }
            else
            {
                // Mirror the default window under the final: where the baseline sits
                // (final−2 … final+14), the below window sits (final−14 … final+2),
                // stacked a further octave down per stack index.
                int final = mode.Finalis == 0 ? 60 : mode.Finalis;
                int span = baseline.Highest - baseline.Lowest;
                int top = final + 2 - shift;
                freeAmbitus = new Ambitus(top - span, top);
            }

            var voices = new List<LateralTreeNode>
            {
                new(ChannelIndex: 0, Kind: VoiceKind.Given, MelodicSalience: 1.0,
                    Range: cfAmbitus, Species: SpeciesLevel.OneToOne),
                new(ChannelIndex: 1, Kind: VoiceKind.Free, MelodicSalience: 1.0,
                    Range: freeAmbitus, Species: species),
            };
            var edges = new List<InterTreeObligation> { new(FromVoice: 1, ToVoice: 0, Directional: true) };
            return new TextureTopology(voices, edges);
        }

        /// <summary>The voices the tree holds: the free voices, and the voice in the
        /// Cantus's place, between the voices above it and the voices below it, so that every
        /// sounding voice is in the tree (his report 2026-11-15): the Cantus itself where it
        /// sounds, else the voice composed there, a free voice like the others and named so
        /// (D597).</summary>
        internal static List<(string Name, IReadOnlyList<IReadOnlyList<VoiceEvent>> Phrases)> TreeVoicesWithCantus(
            IReadOnlyList<ComposedVoice> freeVoices, ComposedVoice? inTheCantusPlace, int aboveCount, bool cantusWasComposed)
        {
            var list = freeVoices.Select(v => (v.Name, v.Phrases)).ToList();
            if (inTheCantusPlace is { Events.Count: > 0 })
                list.Insert(Math.Clamp(aboveCount, 0, list.Count),
                    (cantusWasComposed ? VoiceBranchNames.FreeVoiceInTheCantusPlace : VoiceBranchNames.CantusVoice,
                     inTheCantusPlace.Phrases));
            return list;
        }

        /// <summary>The asset's captured pre-normalization source layer as the
        /// piece-level value (D124.2), or null when the cantus was never a
        /// normalizer-rewritten chant — a hand-shaped or already-cantus-shaped
        /// asset has no distinct source to embed.</summary>
        internal static IReadOnlyList<CantusSourceTone>? CantusSourceOf(MelodyAsset cfAsset)
            => cfAsset.CantusSourceTones.IsDefaultOrEmpty
                ? null
                : cfAsset.CantusSourceTones;

        // D141: the piece's thematic material as frozen table rows — the
        // vocabulary in admission order, so a member note's 16-bit figure
        // index IS its theme's row index, with no remapping. The two-byte
        // ID space holds 64k; a vocabulary is dozens at most, and the role
        // record's writer already refuses an index over 16 bits.
        internal static IReadOnlyList<ThemeTableEntry>? ThemeTableOf(
            Generators.Counterpoint.Figures.FigureVocabulary? vocabulary)
            => vocabulary is not { Figures.Count: > 0 }
                ? null
                : vocabulary.Figures
                    .Select(f => new ThemeTableEntry(
                        f.Name, (byte)f.Kind, f.Phrase,
                        f.DegreeContour, f.CanonicalDurations, f.FirstGivenIndex))
                    .ToList();

        // D141: stamp the followed-closely sounding chant's statement tones
        // — for each admitted soggetto, the given notes its tones derive
        // from carry FigureKind.Soggetto plus the theme's row index, exactly
        // the tag a follower's realized statement tones carry at emission.
        // Provenance is untouched (it already records the chant derivation).
        // Chant notes carry no role today (the chant payload registry is
        // undrafted, D124 §5); the untagged guard means a future chant-
        // vocabulary record is never silently overwritten — if that registry
        // ever claims these notes, the two vocabularies' claim on the leader
        // is the user's question.
        internal static IReadOnlyList<VoiceEvent> TagLeaderStatements(
            IReadOnlyList<VoiceEvent> cf,
            Generators.Counterpoint.Figures.FigureVocabulary vocabulary)
        {
            var tagged = cf.ToList();
            bool any = false;
            for (int i = 0; i < vocabulary.Figures.Count; i++)
            {
                var fig = vocabulary.Figures[i];
                if (fig.Kind != Generators.Counterpoint.Figures.FigureKind.Soggetto)
                    continue;
                for (int k = 0; k < fig.ToneCount; k++)
                {
                    int g = fig.FirstGivenIndex + k;
                    if (g < 0 || g >= tagged.Count) break;
                    if (!tagged[g].Role.IsUntagged) continue;
                    tagged[g] = tagged[g] with
                    {
                        Role = Generators.Counterpoint.NoteRoles.CounterpointNoteRole.Make(
                            figure: Generators.Counterpoint.Figures.FigureKind.Soggetto,
                            figureIndex: i),
                    };
                    any = true;
                }
            }
            return any ? tagged : cf;
        }

        // Tied chains MERGE into single events here (ISS-105): the asset stores an
        // extension value as its struck base + tied tail (and a barline-split sustain
        // as tied segments), but a tie means no re-attack — analytically ONE event.
        // This reader once copied notes 1:1, so the tie died at this boundary and the
        // tails re-attacked on the assembled surface; the shared adapter merge is now
        // the single implementation. PieceAssembler re-derives the notation-legal
        // tied pair when the piece is written out.
        internal static List<VoiceEvent> ReadCfEvents(MelodyAsset cfAsset) =>
            CounterpointAssetAdapter.MergeTiedChains(
                cfAsset.Bars
                    .OfType<ChannelBar_Voice>()
                    .SelectMany(b => b.Notes)
                    .Where(n => (n.MetricChronons ?? 0UL) > 0UL)
                    .Select(n => (
                        Start: checked((long)n.AbsoluteStartTime),
                        Length: checked((long)(n.MetricChronons ?? 0UL)),
                        Pitch: n.MidiNoteNum,
                        Tie: n.Tie & TieFlags.Both,
                        // D124 Stage C: the normalizer's per-tone provenance
                        // (source index + relation) rides the given events
                        // into the engine request and the assembled cantus.
                        Role: n.Role,
                        Provenance: n.Provenance))
                    .ToList());
    }
}

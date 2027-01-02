using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // The live deployment host for a NAMED counterpoint style agent (plan Phase 3).
    //
    // Where ContrapuntalAbstraction wraps the raw single-span engine, this host
    // wraps the PIECE pipeline (CantusFirmusPieceComposer): phrase form read from
    // the CF's generator provenance, each phrase leaf filled under the agent's
    // idiom + weights, the two-sided structural tree built. That pipeline is the
    // path that actually plays and renders, so it is what a deployed agent runs.
    //
    // Sealed-generator discipline unchanged: the host holds no reference to any
    // melody generator — a missing CF is commissioned through the board-side
    // ICantusFirmusCommissioner or the build defers.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Resource Type string under which a deployed agent's piece is published.</summary>
    public static class CounterpointPieceResourceTypes
    {
        public const string CounterpointPiece = "CounterpointPiece";
    }

    /// <summary>
    /// Payload published by <see cref="CounterpointPieceAbstraction"/>: the composed
    /// piece (one or more free voices), the cantus firmus it was composed against,
    /// and the identity of the style agent that produced it.
    /// </summary>
    public sealed record CounterpointPiecePayload(
        MultiVoicePiece Piece,
        MelodyAsset CantusFirmusUsed,
        Guid AgentId,
        string AgentName,
        long Seed);

    /// <summary>
    /// Blackboard knowledge source deploying one configured
    /// <see cref="CounterpointStyleAgentDefinition"/> over a span.
    /// </summary>
    public sealed class CounterpointPieceAbstraction : Abstraction
    {
        private readonly CounterpointStyleAgentDefinition _agent;
        private readonly long _seed;
        private readonly ModeContext _fallbackMode;
        private readonly bool _captureAnnotations;
        private readonly IReadOnlyList<Generators.Counterpoint.CantusToneSuggestion>? _givenToneChanges;
        private readonly Generators.Counterpoint.JointVoiceSearch.ContinueAfterChange? _continueAfterChange;
        private readonly MelodyAsset? _suppliedCantusFirmus;
        private readonly ICantusFirmusCommissioner? _commissioner;
        private readonly (int Above, int Below)? _countsOverride;
        private readonly Analysis.Harmony.DissonanceProfile? _sonorityAnalyzer;
        private readonly Generators.Counterpoint.JointVoiceSearch.SearchTraceRecorder? _traceRecorder;
        private readonly Generators.Counterpoint.JointVoiceSearch.SearchTimeGovernor? _timeGovernor;
        private readonly IReadOnlyList<ChrononSpan>? _melodyPhrases;
        private readonly IReadOnlyList<Generators.Counterpoint.JointVoiceSearch.FixedVoiceSpec>? _standingMaterial;
        private readonly ulong? _spanChronons;
        private readonly bool _followsOtherMusic;
        private readonly IReadOnlyList<bool>? _notesWithAddedVoices;
        private readonly IReadOnlyList<VoiceSilence>? _voicesSilent;

        /// <param name="countsOverride">The COMPOSITION SYSTEM's free-voice count
        /// authority (ISS-089): when set, it overrides the texture unit's user-set
        /// counts. Null lets the unit's counts (the USER's authority) govern.</param>
        /// <param name="sonorityAnalyzer">Ruling C9-15: a specific harmonic
        /// analyzer for the whole-sonority arbiter; null = the system's Default
        /// analyzer asset.</param>
        public CounterpointPieceAbstraction(
            string id,
            CounterpointStyleAgentDefinition agent,
            long seed,
            ModeContext fallbackMode,
            MelodyAsset? suppliedCantusFirmus = null,
            ICantusFirmusCommissioner? commissioner = null,
            (int Above, int Below)? countsOverride = null,
            string dimension = "Counterpoint",
            string treeId = "default",
            Analysis.Harmony.DissonanceProfile? sonorityAnalyzer = null,
            Generators.Counterpoint.JointVoiceSearch.SearchTraceRecorder? traceRecorder = null,
            Generators.Counterpoint.JointVoiceSearch.SearchTimeGovernor? timeGovernor = null,
            // Ruling C50 (2026-08-16): whether emission builds the full
            // per-note annotation record. Emission-only; the user's switch.
            bool captureAnnotations = true,
            // The hot-spot advisor (C118): the changes to the given line the
            // user accepted at earlier dead ends of this seed.
            IReadOnlyList<Generators.Counterpoint.CantusToneSuggestion>? givenToneChanges = null,
            // Ruling C123: the music kept from the dead end where the last
            // change was accepted; null = the whole piece is written.
            Generators.Counterpoint.JointVoiceSearch.ContinueAfterChange? continueAfterChange = null,
            // C126 step 3, the agent shape: the phrases of a melody read from the
            // score (no recipe), the material standing in the span (fixed), and
            // the span's length as the piece's extent. All null in the test shape.
            IReadOnlyList<ChrononSpan>? melodyPhrases = null,
            IReadOnlyList<Generators.Counterpoint.JointVoiceSearch.FixedVoiceSpec>? standingMaterial = null,
            ulong? spanChronons = null,
            // Ruling C190: the span follows other music, so the style's opening rules are off.
            bool followsOtherMusic = false,
            // Rulings C216 and C218: for each note of the chant, whether the added voices are
            // heard with it (ChoirPassages). Null = with all.
            IReadOnlyList<bool>? notesWithAddedVoices = null,
            // Ruling C224 stage 2: the stretches in which a generated voice stays silent.
            IReadOnlyList<VoiceSilence>? voicesSilent = null)
            : base(id, dimension, treeId)
        {
            _voicesSilent = voicesSilent;
            _notesWithAddedVoices = notesWithAddedVoices;
            _melodyPhrases = melodyPhrases;
            _standingMaterial = standingMaterial;
            _spanChronons = spanChronons;
            _followsOtherMusic = followsOtherMusic;
            _agent = agent ?? throw new ArgumentNullException(nameof(agent));
            _seed = seed;
            _fallbackMode = fallbackMode;
            _suppliedCantusFirmus = suppliedCantusFirmus;
            _commissioner = commissioner;
            _countsOverride = countsOverride;
            _sonorityAnalyzer = sonorityAnalyzer;
            _traceRecorder = traceRecorder;
            _timeGovernor = timeGovernor;
            _captureAnnotations = captureAnnotations;
            _givenToneChanges = givenToneChanges;
            _continueAfterChange = continueAfterChange;
        }

        /// <summary>
        /// The free-voice counts a deployment of <paramref name="agent"/> asks the composer for
        /// (ISS-089): the system's override wins, else the first texture unit's user-set
        /// counts, else, for a preset agent on a variable-voice texture the unit never picked
        /// counts for, the STYLE's default counts, else the TEXTURE'S natural counts
        /// (EffectiveCounts is nature-aware since 2026-07-08: a bare cf-drone is 0/1, not 1/0).
        /// Clamping to the limit of four happens inside the composer. Ruling D560 (2026-12-04,
        /// his "1"): the Apply box reads the same counts to list one staff for each voice.
        /// </summary>
        public static (int Above, int Below) FreeVoiceCountsOf(
            CounterpointStyleAgentDefinition agent, (int Above, int Below)? countsOverride = null)
        {
            if (agent is null) throw new ArgumentNullException(nameof(agent));
            // Ruling C211: the style Drone is the chant and its drone, whatever is asked for.
            if (agent.DroneInForce is not null) return (0, 1);
            // Ruling C218: where the added voices of early organum have intervals of their own, one each.
            if (agent.ParallelIntervalsInForce is { } intervals)
                return (ParallelIntervals.OnSide(intervals, above: true).Count, ParallelIntervals.OnSide(intervals, above: false).Count);
            var unit = agent.TextureSection.FirstOrDefault();
            var stylePreset = agent.PresetOfTheNamedStyle;
            var nature = unit is null ? null : TextureNatures.ByTextureKey(unit.TextureKey);
            int? styleAbove = nature?.VariableVoices == true ? stylePreset?.FreeVoicesAbove : null;
            int? styleBelow = nature?.VariableVoices == true ? stylePreset?.FreeVoicesBelow : null;
            int above = countsOverride?.Above
                ?? unit?.FreeVoicesAbove ?? styleAbove
                ?? unit?.EffectiveFreeVoicesAbove ?? FreeVoiceLimits.DefaultAbove;
            int below = countsOverride?.Below
                ?? unit?.FreeVoicesBelow ?? styleBelow
                ?? unit?.EffectiveFreeVoicesBelow ?? FreeVoiceLimits.DefaultBelow;
            return (above, below);
        }

        public override bool CanActivate(IBlackboard board, Span span)
            => ValidateDependencies(board, span, out _);

        public override bool ValidateDependencies(
            IBlackboard board, Span span, [NotNullWhen(false)] out string? reason)
        {
            reason = null;
            if (_suppliedCantusFirmus is not null) return true;
            if (_commissioner is not null) return true;
            reason = "cantus firmus required but neither supplied nor commissionable";
            return false;
        }

        protected override BuildResult BuildInternal(IBlackboard board, Span span, CancellationToken ct)
        {
            // Resolve the cantus firmus: supplied wins; else commission one (the
            // board's role). The host never invokes a melody generator directly.
            MelodyAsset? cf = _suppliedCantusFirmus
                ?? _commissioner?.Commission(
                    _fallbackMode, ContrapuntalCapabilities.ModalTwoVoice, _seed);
            if (cf is null)
                return BuildResult.Defer("cantus firmus could not be commissioned");

            // Ruling C12: an imported modal chant CF is normalized to semibreves.
            // Idempotent — a caller that already normalized costs nothing.
            cf = CantusFirmusSemibreveNormalizer.Normalize(cf);

            // C126 step 3: a melody read from the score has no recipe; its phrases
            // come with the request instead.
            if (cf.Recipe is null && _melodyPhrases is null)
                return BuildResult.Fail("cantus firmus carries no recipe — the piece pipeline reads phrase form from generator provenance");
            if (cf.BarKind == SurfaceBarKind.Ametric)
                return BuildResult.Fail("cantus firmus is a-metric — the piece pipeline reads metric assets only");

            // The agent's parameters for this deployment. The FIRST unit's parameters
            // govern (single-unit is the designed common case — a multi-unit texture
            // section realizes per-unit once multi-texture realization exists).
            var unit = _agent.TextureSection.FirstOrDefault();
            var idiom = unit is null ? _agent.ResolveIdiom() : _agent.ResolveIdiomFor(unit);
            var weights = unit is null ? _agent.ResolveRuleWeights() : _agent.ResolveRuleWeightsFor(unit);

            // Species from the agent's persisted style (FLORID_ORGANUM_CALLER_DESIGN
            // §3.4): the sustained-tenor styles realize florid, judged by the medieval
            // sonority table (the consonant fourth is those styles' VOCABULARY — the
            // idiom layer — so it travels with the species, not the weight sliders).
            var species = FloridStylePolicy.SpeciesFor(_agent.StyleLabel);
            if (species == SpeciesLevel.Florid)
            {
                idiom = IdiomRulesets.Create(
                    unit?.IdiomId ?? _agent.IdiomId,
                    new GrammarParser(IntervalTables.Medieval)) ?? idiom;
            }

            // The style preset's deploy-time effects (2026-07-27 integration):
            // ONLY for agents saved under preset semantics — a null here keeps
            // every legacy agent and stored audit byte-identical.
            var stylePreset = _agent.ResolvedStylePreset;

            // Free-voice counts (ISS-089): system override wins, else the unit's
            // user-set counts, else — for a preset agent on a variable-voice
            // texture the unit never picked counts for — the STYLE's default
            // counts, else the TEXTURE'S natural counts (EffectiveCounts is
            // nature-aware since 2026-07-08 — a bare cf-drone is 0/1, not 1/0).
            // Clamping to the absolute limit of four happens inside the composer.
            var (above, below) = FreeVoiceCountsOf(_agent, _countsOverride);

            // A drone texture's drone is realized as a pedal, never composed
            // ("the texture produced must match the texture given" — user,
            // 2026-07-08). Null for the non-drone textures.
            var dronePlan = _agent.DronePlanInForce;

            // The realization manner (RULINGS C10-5/10/11/13, 2026-08-01): the
            // agent's manner + style + the unit's PER-VOICE species picks +
            // the resolved counts → the plan the composer executes, or null —
            // the pre-C10 realization — for a legacy agent, Fux at first
            // species throughout, or a style with no researched fabric. The
            // Inspector says which, so an audit that realizes as before under
            // a chosen manner explains itself. Composed-below counting matches
            // the composer: a drone occupies below stack 1 without being
            // composed, so the first composed below stack is then 2.
            var realization = RealizationMannerPolicy.Resolve(
                _agent.RealizationManner, _agent.StyleLabel,
                unit?.FuxSpeciesAbove, unit?.FuxSpeciesBelow,
                aboveCount: above,
                belowCount: below - (dronePlan is not null ? 1 : 0),
                firstBelowStack: dronePlan is not null ? 2 : 1);
            if (realization is not null)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Realization manner: {realization.Description}.");
            }
            else if (RealizationMannerPolicy.ParseManner(_agent.RealizationManner)
                     == RealizationManner.StyleApproximation
                     && _agent.StyleLabel is not null
                     && !_agent.AddedVoicesFollowTheStylesRule
                     && species != SpeciesLevel.Florid)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Style approximation: '{_agent.StyleLabel}' has no researched rhythm "
                    + "fabric yet — the style realizes as before (note against note).");
            }

            // Ruling C67 (2026-08-26): the plan settings are part of the agent.
            // An agent that carries them governs the solve with them (the
            // composer reads the live record at every planning site); a legacy
            // agent (null) leaves the live record as the caller set it —
            // byte-identical to every pre-C67 deployment.
            if (_agent.PlanInForce is { } plan)
                CounterpointPlanSettings.Current = plan;

            MultiVoicePiece piece;
            try
            {
                piece = MultiVoiceComposer.Compose(
                    cf, _seed, above, below, idiom, weights, species, dronePlan,
                    sonorityAnalyzer: _sonorityAnalyzer,
                    traceRecorder: _traceRecorder,
                    timeGovernor: _timeGovernor,
                    // Per-style florid caller parameters (N7): only preset
                    // agents carry one; null keeps FloridProfile.Default.
                    floridProfile: stylePreset?.FloridProfile,
                    // The C25.3 corpus profile blocks: the bass's interval
                    // budget / ornament scarcity and the bass syncope scale.
                    // Null for every style without them — byte-identical.
                    melodicProfile: stylePreset?.MelodicProfile,
                    rhythmProfile: stylePreset?.RhythmProfile,
                    // C85 Phase 2a: the run ladder's data; null = ladder off.
                    runProfile: stylePreset?.RunProfile,
                    // D109: the metric gate on the stable-ceiling refusal.
                    sonorityProfile: _followsOtherMusic ? stylePreset?.SonorityProfile?.WithoutTheOpeningRules() : stylePreset?.SonorityProfile,
                    // C143: how the piece ends, from the style's cadence profile.
                    cadenceProfile: stylePreset?.CadenceProfile,
                    // C201: the share of pieces that open in two pairs.
                    // C202: and the figures the points of imitation are planned from.
                    imitationProfile: stylePreset?.ImitationProfile,
                    // C202: the ranges of the voices, and the piece's layout.
                    voiceRangeProfile: stylePreset?.VoiceRangeProfile,
                    formProfile: stylePreset?.FormProfile,
                    // C156 fourth amendment: the switch and values of the chordal blocks.
                    textureProfile: stylePreset?.TextureProfile,
                    realization: realization,
                    // C50: the full-record capture switch rides through.
                    captureAnnotations: _captureAnnotations,
                    givenToneChanges: _givenToneChanges,
                    continueAfterChange: _continueAfterChange,
                    phraseSpans: _melodyPhrases,
                    standingMaterial: _standingMaterial,
                    spanChronons: _spanChronons,
                    // C210: early organum's rule for its added voices.
                    organumProfile: _agent.OrganumInForce,
                    // C211: how the drone is sung in the style Drone.
                    droneProfile: _agent.DroneInForce,
                    // C216 and C218: where the added voices are heard, and at what intervals.
                    notesWithAddedVoices: _notesWithAddedVoices,
                    parallelIntervals: _agent.ParallelIntervalsInForce,
                    voicesSilent: _voicesSilent);
            }
            catch (Generators.Counterpoint.JointVoiceSearch.CounterpointDeadEndException)
            {
                // The ruled reject (C9-14/26): the dead end travels to the
                // deployment seam, where the message dialog and the new-seed
                // retry path live. Never swallowed into a generic failure.
                throw;
            }
            catch (Exception ex)
            {
                // The short message travels to the failure dialog; the full
                // exception with its stack goes to the Inspector log, so a
                // swallowed composition crash is never invisible (found
                // 2026-08-05, when an analyzer IndexOutOfRange surfaced as a
                // bare one-line message).
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Piece composition failed: {ex}");
                return BuildResult.Fail($"piece composition failed: {ex.Message}");
            }

            var payload = new CounterpointPiecePayload(piece, cf, _agent.AgentId, _agent.Name, _seed);
            var resource = new Resource(
                Type: CounterpointPieceResourceTypes.CounterpointPiece,
                Time: new Span(0, Math.Max(1UL, cf.TotalChronons)),
                Provenance: Provenance.Generated(Id),
                Payload: payload);

            return BuildResult.Ok(resource);
        }
    }
}

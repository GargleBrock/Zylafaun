using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// The board-side deployment coordinator (plan Phase 3): pick a named style
    /// agent, resolve its cantus firmus (supplied asset wins, else the production
    /// commissioner makes one in-mode), run the piece pipeline as a registered
    /// blackboard knowledge source, and hand back the assembled, playable result.
    /// This is the "one action" behind the Compose button; the goal audit trail
    /// (Push/Completed/Deferred/Failed) lands on the live board for the inspector.
    /// </summary>
    public static class CounterpointAgentDeployment
    {
        /// <summary>Test program only (2026-11-29): where the chant sounds as the cantus firmus
        /// in its written rhythm and the piece takes the melody's own length, every note of it
        /// is this many times as long (2 = its ordinary crotchet read as a minim). 1 = as
        /// written, the app's value; set once for a run, not per thread.</summary>
        public static long ProbeCantusLengthFactor = 1;

        /// <summary>The deployment's outcome: the assembled piece on success, else the reason.</summary>
        public sealed record DeploymentResult(
            bool Success,
            string Message,
            MultiVoicePiece? Piece = null,
            AssembledMultiPiece? Assembled = null,
            MelodyAsset? CantusFirmusUsed = null,
            bool CantusFirmusWasCommissioned = false,
            // Non-null = the joint-voice-search engine exhausted its search (rulings
            // C9-14/26): the caller raises the message dialog; a new seed is
            // the retry path.
            Generators.Counterpoint.JointVoiceSearch.JointVoiceSearchDeadEnd? DeadEnd = null,
            // The hot-spot advisor (C118): the change to the given line the
            // engine suggests at this dead end, for the caller to put to the
            // user; accepting it means deploying again with it among the
            // givenToneChanges. Null = none.
            Generators.Counterpoint.CantusToneSuggestion? GivenToneSuggestion = null,
            // Ruling C124 (2026-11-08): a SUCCESS that is only a stretch — the
            // free voices end at this chronon (the start of the first given note
            // not written) and wait for the user's approval. Null = whole.
            long? WrittenUntilChronons = null,
            // C124: what a continuation after the approval keeps (the piece's
            // kept voices) and the relief step it stays on.
            IReadOnlyList<Generators.Counterpoint.JointVoiceSearch.KeptVoice?>? KeptVoices = null,
            bool SeamPlansDropped = false,
            // Ruling C147 (2026-11-20): the seed wrote a piece whose last chord breaks one
            // of the style's rules for it, and the user rejected the seed when asked;
            // nothing is written from it (no piece, no dead end). The retry is a new seed.
            bool LastChordRejected = false);

        /// <summary>
        /// The test-shaped entry (every headless caller: tests, probes, the bench and sweep
        /// tools): builds a <see cref="CounterpointRequest"/> from the old parameter list and
        /// deploys it. The Studio and the score build their requests themselves (C126).
        /// </summary>
        /// <param name="countsOverride">The composition system's free-voice count
        /// authority (ISS-089); null lets the texture unit's user-set counts govern.</param>
        public static DeploymentResult Deploy(
            InMemoryBlackboard board,
            CounterpointStyleAgentDefinition agent,
            long seed,
            MelodyAsset? suppliedCantusFirmus,
            ICantusFirmusCommissioner commissioner,
            (int Above, int Below)? countsOverride = null,
            Analysis.Harmony.DissonanceProfile? sonorityAnalyzer = null,
            Generators.Counterpoint.JointVoiceSearch.SearchTraceRecorder? traceRecorder = null,
            Generators.Counterpoint.JointVoiceSearch.SearchTimeGovernor? timeGovernor = null,
            bool captureAnnotations = true,
            IReadOnlyList<Generators.Counterpoint.CantusToneSuggestion>? givenToneChanges = null,
            Generators.Counterpoint.JointVoiceSearch.ContinueAfterChange? continueAfterChange = null)
        {
            if (agent is null) throw new ArgumentNullException(nameof(agent));
            if (commissioner is null) throw new ArgumentNullException(nameof(commissioner));
            return Deploy(board, new CounterpointRequest(
                agent, seed,
                GivenMelody: suppliedCantusFirmus,
                Commissioner: commissioner,
                CountsOverride: countsOverride,
                SonorityAnalyzer: sonorityAnalyzer,
                TraceRecorder: traceRecorder,
                TimeGovernor: timeGovernor,
                CaptureAnnotations: captureAnnotations,
                GivenToneChanges: givenToneChanges,
                ContinueAfterChange: continueAfterChange));
        }

        /// <summary>
        /// Deploy one <see cref="CounterpointRequest"/> (ruling C126, 2026-11-09): the one
        /// entry for both callers, the Studio's Audit (the test shape) and the score (the agent
        /// shape). The mode is the request's (D473), the default modal home when it names none;
        /// a melody given is used, else one is commissioned in that mode.
        /// </summary>
        public static DeploymentResult Deploy(InMemoryBlackboard board, CounterpointRequest request)
        {
            if (board is null) throw new ArgumentNullException(nameof(board));
            if (request is null) throw new ArgumentNullException(nameof(request));

            // Ruling C154 (2026-11-23): the agent's writing technique (C122). ByLengthPitchTogether
            // reads the melody in its own way, cuts the plan from it and composes under its
            // own settings (ByLengthPitchTogetherWriting); the first technique goes on below.
            // C209 first amendment: the style's values go by the number of voices, so an agent whose
            // counts the composition system overrides is told how many there are.
            if (request.CountsOverride is { } given)
                request = request with { Agent = request.Agent with { VoicesGivenByTheSystem = given.Above + given.Below + 1 } };

            // D583 seventh amendment: the agent a piece holds composes with the style values the
            // piece holds; any other agent with the Style Library's.
            using var asStored = StoredStyleValues.Scope(request.Agent);

            var result = ByLengthPitchTogetherWriting.IsAskedFor(request)
                ? ByLengthPitchTogetherWriting.Deploy(board, request)
                : DeployAsRequested(board, request);

            // D583 sixth amendment (2026-12-25): the piece keeps its generator on its tree's
            // root, the agent as the caller gave it (not as a writing technique reshaped it),
            // and a piece composed whole takes the agent's style as its own.
            if (result.Success && result.Piece is { } composed)
            {
                GenerationRecordWriter.RecordGenerator(composed.StructureTree, request.Agent, request.Seed,
                    result.CantusFirmusUsed, result.CantusFirmusWasCommissioned);
                GenerationRecordWriter.GiveTheAgentsStyle(result.Assembled?.Composition, request.Agent,
                    request.ModeContextOrDefault.PitchClasses);
            }
            return result;
        }

        /// <summary>The deployment itself, the request taken as it stands (whichever
        /// writing technique built it).</summary>
        internal static DeploymentResult DeployAsRequested(InMemoryBlackboard board, CounterpointRequest request)
        {
            var agent = request.Agent;
            long seed = request.Seed;
            var commissioner = request.Commissioner;
            var countsOverride = request.CountsOverride;
            var sonorityAnalyzer = request.SonorityAnalyzer;
            var traceRecorder = request.TraceRecorder;
            var timeGovernor = request.TimeGovernor;
            bool captureAnnotations = request.CaptureAnnotations;
            var givenToneChanges = request.GivenToneChanges;
            var continueAfterChange = request.ContinueAfterChange;
            var fallbackMode = request.ModeContextOrDefault;

            // Resolve the CF at the coordinator (the blackboard's commissioning role)
            // so the goal span is exact before Construct runs. The abstraction keeps
            // its own commission fallback for goal-driven runs.
            MelodyAsset? cf = request.GivenMelody;
            bool commissioned = false;
            if (cf is null)
            {
                if (commissioner is null)
                    return new DeploymentResult(false,
                        "No melody was given to the agent and no commissioner can supply one.");
                // D473 second amendment, C152 (2026-11-22): the chant of exactly the mode asked
                // for. Until C152 a plagal mode drew the authentic chant here (the mode
                // context carries the final and the collection only).
                var ambitus = request.Mode?.Ambitus ?? Zylafaun.Models.ModeAmbitus.Authentic;
                // Ruling C217 (2026-12-29): Early organum and the Drone take their chant in Pseudo-metric.
                cf = agent.AddedVoicesFollowTheStylesRule
                    ? commissioner.CommissionPseudoMetric(fallbackMode, ambitus, ContrapuntalCapabilities.ModalTwoVoice, seed)
                    : commissioner.Commission(fallbackMode, ambitus, ContrapuntalCapabilities.ModalTwoVoice, seed);
                commissioned = cf is not null;
                if (cf is null)
                {
                    // The reason is the commissioner's to state (it writes one Inspector
                    // line under "CantusFirmus"); this message stays commissioner-neutral.
                    return new DeploymentResult(false,
                        "No cantus firmus could be commissioned — the commissioner supplied none (its reason is in the Inspector under CantusFirmus).");
                }
            }

            // Ruling C12: an imported modal chant CF is normalized to semibreves
            // BEFORE the goal span is computed, so the span and every resource
            // published under it carry the normalized length.
            // C12 fifth amendment (2026-11-13, his "Yes I do" to the whole-note rule going
            // entirely): a chant, commissioned or given, keeps its rhythm as written. No
            // question can be asked here, so where it holds notes shorter than a quaver the
            // whole melody is lengthened until its shortest note is a quaver (no note is
            // lost); a window that wants to offer the other three treatments applies one
            // before it deploys (the Studio's Audit does, for a picked melody).
            // Where the chant is not the cantus firmus but the source the soggetti are
            // drawn from (Soggetto source other than Cantus firmus), it is still read in
            // semibreves, as the soggetto derivation was built and measured on.
            IReadOnlyList<ChrononSpan>? probeLengthenedPhrases = null;
            // Keeping the chant as written takes its recipe off, so what it is is read first.
            bool generatedChant = cf.Recipe is not null || cf.GeneratorProvenance == MelodyAsset.GeneratorGregorian;
            // Rulings C216 and C218: and so are the passages the added voices, or the drone, are heard in.
            // Lengthening adds and loses no note.
            if (agent.ParallelIntervalsInForce is { } intervals && ParallelIntervals.Refusal(intervals, agent.Audax) is { } outsideTheStyle)
                return new DeploymentResult(false, outsideTheStyle);
            var passages = ChoirPassages.Of(cf, agent.AlternationInForce, request.MelodyPhrases);
            if (passages.Refusal is { } undivided) return new DeploymentResult(false, undivided);
            bool soundsAsCantus = (agent.PlanInForce ?? CounterpointPlanSettings.Values.PracticeDefault).SoggettoSource
                == SoggettoSourceApproach.CantusFirmus;
            if (!soundsAsCantus)
                cf = CantusFirmusSemibreveNormalizer.Normalize(cf);
            else if (cf.BarKind != Generators.GregorianChant.SurfaceBarKind.Ametric
                && (cf.Recipe is not null || cf.GeneratorProvenance == MelodyAsset.GeneratorGregorian))
            {
                cf = CantusFirmusAsWritten.Keep(cf,
                    CantusFirmusAsWritten.ShortNoteCount(cf) > 0
                        ? ShortCantusNoteTreatment.LengthenWholeMelody : null).Melody;
                // Test program only (2026-11-29): the chant at ProbeCantusLengthFactor times its
                // written lengths. Its phrases are told from the chant as written and lengthened
                // with it, so a crotchet rest that becomes a minim does not make a new phrase.
                if (ProbeCantusLengthFactor > 1 && request.Span is not { Duration: > 0 })
                {
                    long factor = ProbeCantusLengthFactor;
                    var asWritten = ReadDrawnMelody(cf, request.MelodyPhrases).Phrases;
                    cf = CantusFirmusAsWritten.LengthenedBy(cf, factor);
                    probeLengthenedPhrases = asWritten?.Select(p =>
                        new ChrononSpan(p.Start * (ulong)factor, p.Duration * (ulong)factor)).ToList();
                }
            }

            // 2026-11-13 (his report: a melody he drew in the piano roll and saved to the
            // melodies never reached the Studio's Cantus firmus list): a melody drawn by hand
            // carries no generator recipe and no final. Its phrases are told by its rests (the
            // rule the span's own melody follows, C126 step 3), and its final is its last note,
            // so the mode is the white-key collection on that final with every tone it sings.
            IReadOnlyList<ChrononSpan>? melodyPhrases = request.MelodyPhrases ?? probeLengthenedPhrases;
            if (cf.Recipe is null && MultiVoiceComposer.ReadCfEvents(cf).Count == 0)
                return new DeploymentResult(false, $"The melody '{cf.ResourceNameId}' holds no notes.");
            (cf, melodyPhrases) = ReadDrawnMelody(cf, melodyPhrases);

            // Ruling C219 (2026-12-30): in early organum and the drone the chant stands in the octave of
            // those who sing it. A span in a score is not moved: its melody stands in the score.
            if (agent.SungByInForce is { } singers && request.Span is not { Duration: > 0 } && cf.FinalisMidi is { } final)
                cf = CantusFirmusAsWritten.Transposed(cf, ChantRegister.Shift(final, singers));

            // Ruling C156 ninth amendment (2026-11-27), his "yes, lengthen it and stage the
            // suspension if that's consistent with practice": where the chant sounds as the
            // cantus firmus and the piece takes the melody's own length (the test shape; a
            // span in a score is fixed, so nothing may grow there), the chant's note before
            // its last is held a semibreve at each close inside the piece where the cadence's
            // suspension is staged in Palestrina's form, before the span is computed, so the
            // span and every plan carry the longer chant. The style's switch "Chant
            // lengthened for the suspension" (group Cadence profile) turns it off.
            if (soundsAsCantus
                && request.Span is not { Duration: > 0 }
                && melodyPhrases is { Count: > 1 }
                && agent.ResolvedStylePreset?.CadenceProfile is { ChantLengthenedForTheSuspension: true } closeProfile)
            {
                var chantMode = CounterpointAssetAdapter.ReadModeContext(cf, fallbackMode);
                // C156 tenth amendment (an experiment on its own switch, off as shipped):
                // the chant's note before that one is lengthened as well where that brings
                // the note before the last to the start of a semibreve.
                var lengthening = Generators.Counterpoint.Cadences.ChantCloseLengthening.Apply(
                    cf, melodyPhrases, chantMode.Finalis,
                    (agent.PlanInForce ?? CounterpointPlanSettings.Values.PracticeDefault).Cadence,
                    lengthenNoteBefore: closeProfile.ChantNoteBeforeAlsoLengthenedForTheSuspension,
                    experiments: closeProfile.ExperimentSwitches(),
                    // C156 twelfth amendment: the mode's tones, for the closes two written
                    // voices make while the chant holds another tone of the cadence.
                    mode: chantMode,
                    // C156 thirteenth amendment (an experiment on its own switch, off as
                    // shipped): where the one note before does not serve, the chant's two
                    // notes before the held note are lengthened.
                    lengthenTwoNotesBefore: closeProfile.ChantTwoNotesBeforeLengthenedForTheSuspension);
                if (lengthening.LengthenedAt.Count > 0)
                {
                    cf = lengthening.Melody;
                    melodyPhrases = lengthening.Phrases;
                    Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"C156 ninth amendment: the chant's note before its last is held a semibreve at "
                        + $"{lengthening.LengthenedAt.Count} close(s) inside the piece, so that the cadence's "
                        + "suspension is sung against it"
                        + (lengthening.NoteBeforeLengthenedAt.Count > 0
                            ? closeProfile.ChantTwoNotesBeforeLengthenedForTheSuspension
                                ? $" ({lengthening.NoteBeforeLengthenedAt.Count} earlier note(s) of the chant, one or two before a "
                                  + "held note, are lengthened as well, each to a minim or a semibreve, so that the held note begins a bar)"
                                : $" (at {lengthening.NoteBeforeLengthenedAt.Count} of them the chant's note before that one is "
                                  + "lengthened as well, to a minim or a semibreve, so that the next note begins a bar)"
                            : "")
                        + $"; the piece is {lengthening.AddedChronons / (double)ChrononTime.CHRONONS_PER_WHOLE_NOTE:0.##} "
                        + "semibreve(s) longer.");
                }
            }

            // Ruling C212 (2026-12-28): in Early organum and the Drone a generated chant's last
            // note before a breath is long enough to be heard as its close. A melody he drew
            // keeps his lengths, and a span in a score is fixed, so nothing may grow there.
            if (agent.AddedVoicesFollowTheStylesRule && generatedChant
                && request.Span is not { Duration: > 0 } && melodyPhrases is not null)
            {
                var closes = Generators.Counterpoint.Cadences.ChantLastNoteLengthening.Apply(
                    cf, melodyPhrases, Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters);
                if (closes.LengthenedAt.Count > 0)
                {
                    Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"C212: {closes.LengthenedAt.Count} last notes of the chant lengthened, in measures "
                        + string.Join(", ", closes.LengthenedAt.Select(at => at / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1))
                        + $"; the chant is {(closes.Melody.TotalChronons - cf.TotalChronons) / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE:0.##} crotchets longer.");
                    (cf, melodyPhrases) = (closes.Melody, closes.Phrases);
                }
            }

            // C126 step 3: the agent shape's span sets the piece's extent; the test
            // shape's is the melody's own length.
            ulong extent = request.Span is { } reqSpan && reqSpan.Duration > 0
                ? reqSpan.Duration
                : cf.TotalChronons;
            var span = new Span(0, Math.Max(1UL, extent));
            string hostId = $"counterpoint-agent:{agent.AgentId:N}:{seed}";

            var host = new CounterpointPieceAbstraction(
                hostId, agent, seed, fallbackMode,
                suppliedCantusFirmus: cf,
                commissioner: commissioner,
                countsOverride: countsOverride,
                sonorityAnalyzer: sonorityAnalyzer,
                traceRecorder: traceRecorder,
                timeGovernor: timeGovernor,
                captureAnnotations: captureAnnotations,
                givenToneChanges: givenToneChanges,
                continueAfterChange: continueAfterChange,
                melodyPhrases: melodyPhrases,
                standingMaterial: request.StandingMaterial,
                spanChronons: request.Span is { } sp && sp.Duration > 0 ? sp.Duration : null,
                followsOtherMusic: request.FollowsOtherMusic,
                notesWithAddedVoices: passages.Notes,
                voicesSilent: request.VoicesSilent);

            board.RegisterAbstraction(host);
            try
            {
                BuildResult result;
                try
                {
                    result = host.Construct(board, span);
                }
                catch (Generators.Counterpoint.JointVoiceSearch.CounterpointDeadEndException dead)
                {
                    // His ruling of 2026-08-30 ("2b"): a dead end still hands
                    // back what was composed, assembled like any piece, so the
                    // studio can show it. Success stays FALSE - this is not a
                    // composition, it is the wreck of one, and every caller that
                    // tests Success behaves exactly as before.
                    MultiVoicePiece? partial = dead.PartialPiece as MultiVoicePiece;
                    // Ruling C164: where the written voices are lengthened, the wreck stands at
                    // the melody's own lengths too, and its marker with it.
                    if (partial is not null) partial = ByLengthPitchTogetherWriting.AtTheMelodysOwnLengths(partial);
                    AssembledMultiPiece? partialAssembled = null;
                    if (partial is not null)
                    {
                        try
                        {
                            partialAssembled = PieceAssembler.Assemble(
                                partial, $"Counterpoint — {agent.Name} (incomplete)",
                                sonorityAnalyzer);
                            // C124 fifth amendment: the Notation leaves its end open.
                            partialAssembled.Composition.IsUnfinished = true;
                            partialAssembled.Composition.Tempo = ByLengthPitchTogetherWriting.Tempo;
                        }
                        catch (Exception ex)
                        {
                            partial = null;
                            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                                "SearchFailure",
                                $"The incomplete piece could not be assembled for display: {ex.Message}");
                        }
                    }
                    // The failure point marked where he is looking: one
                    // metadata-channel marker at the onset the failing voice
                    // could not get past (his ruling in the same turn).
                    if (partialAssembled is not null)
                    {
                        try
                        {
                            partialAssembled.Composition.EnsureAnnotationChannel();
                            partialAssembled.Composition.PlaceAnnotation(
                                (ulong)Math.Max(0L, ByLengthPitchTogetherWriting.OnThePage(dead.DeadEnd.OnsetChronons)),
                                new ZySearchDeadEnd
                                {
                                    VoiceName = dead.DeadEnd.VoiceName,
                                    Cause = dead.DeadEnd.Cause.ToString(),
                                    OnsetNumber = dead.DeadEnd.OnsetIndex + 1,
                                    PhraseNumber = dead.DeadEnd.PhraseIndex + 1,
                                });
                        }
                        catch (Exception ex)
                        {
                            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                                "SearchFailure",
                                $"The dead-end marker could not be placed: {ex.Message}");
                        }
                    }
                    return new DeploymentResult(false,
                        $"Deployment failed: {dead.Message}",
                        partial, partialAssembled, cf, commissioned,
                        DeadEnd: dead.DeadEnd,
                        GivenToneSuggestion: dead.Suggestion);
                }
                if (result.Deferred)
                    return new DeploymentResult(false, $"Deployment deferred: {result.Message}");
                if (!result.Success)
                    return new DeploymentResult(false, $"Deployment failed: {result.Message}");

                var payload = board
                    .QueryResources(CounterpointPieceResourceTypes.CounterpointPiece, span)
                    .Select(r => r.Payload)
                    .OfType<CounterpointPiecePayload>()
                    .LastOrDefault(p => p.AgentId == agent.AgentId && p.Seed == seed);
                if (payload is null)
                    return new DeploymentResult(false,
                        "Deployment reported success but published no piece resource.");

                // Ruling C147 (2026-11-20, his order "put a switch in settings so that the
                // user can select whether or not they want to be notified as to whether they
                // want to accept ... when unavoidable or reject the seed that led there"): a
                // piece whose last chord could only be closed with one of the style's rules
                // for it lifted is put to the user, when the switch in Settings asks it and a
                // window can ask; rejected, nothing is written from this seed. A continuation
                // of music the user has approved or changed (amanuensis) is never put: a
                // rejection there would throw his work away.
                if (payload.Piece.LastChordLapse is { } lapse && request.AskAboutLastChord
                    && request.ContinueAfterChange is null
                    && !LastChordNegotiation.Keeps(seed, lapse))
                {
                    return new DeploymentResult(false,
                        $"Seed {seed} rejected at your word: {lapse}.",
                        CantusFirmusUsed: cf, CantusFirmusWasCommissioned: commissioned,
                        LastChordRejected: true);
                }

                // Ruling C164 (an experiment, 1 as shipped): where the written voices are
                // lengthened under Note by note, the piece is put on the page at the melody's
                // own lengths, every written note that many times as long. Otherwise the
                // piece as composed.
                var piece = ByLengthPitchTogetherWriting.AtTheMelodysOwnLengths(payload.Piece);

                // C124: a stretch is titled by where it stopped.
                string title = piece.WrittenUntilChronons is long until
                    ? $"Counterpoint — {agent.Name} (written to bar {until / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE})"
                    : $"Counterpoint — {agent.Name}";
                var assembled = PieceAssembler.Assemble(piece, title, sonorityAnalyzer);
                // C124 fifth amendment: a stretch is unfinished; the Notation leaves its end open.
                assembled.Composition.IsUnfinished = piece.WrittenUntilChronons is not null;
                // Ruling C204 sixteenth amendment: the tempo of the style (Gesualdo's 90).
                assembled.Composition.Tempo = ByLengthPitchTogetherWriting.Tempo;
                // His "yes." of 2026-11-19 (Harmonic Flow thread): the piece carries the
                // mode it was composed in, so the Harmonic Flow Analysis window reads it
                // from the piece. Without it the window worked the mode out from the last
                // sonority's lowest tone and the count of B flats, and named 30 of 50
                // Dorian pieces something else.
                if (CounterpointAssetAdapter.ReadModeName(cf, fallbackMode) is { } declared)
                {
                    assembled.Composition.DeclareKey(declared.KeyNote, declared.ModeName);
                    // D408 ninth amendment (his "yes, put it on every staff", 2026-12-12): the
                    // mode stands on every staff at bar 1, so the Notation draws its letter.
                    var signature = GeneratedPieceMode.SignatureFor(request.Mode, cf, declared);
                    GeneratedPieceMode.PutOnEveryStaff(assembled.Composition, signature);
                    // D508 tenth amendment: the piece's tree holds its mode too, on the root.
                    GenerationRecordWriter.RecordMode(piece.StructureTree,
                        signature?.FullName ?? declared.ModeName, signature?.Key.TonicName ?? declared.KeyNote);
                }

                // Name the realization so the log shows WHICH caller ran (florid
                // organum for the sustained-tenor styles, 1:1 otherwise).
                string realization =
                    FloridStylePolicy.SpeciesFor(agent.StyleLabel) == SpeciesLevel.Florid
                        ? "florid organum (medieval sonority), "
                        // The Fux manner goes before the style's organum (C210).
                        : agent.OrganumInForce is { } organum
                        ? agent.ParallelIntervalsInForce is { } sung
                            ? $"organum at the {string.Join(", the ", sung.Select(i => ParallelIntervals.NameOf(i).ToLowerInvariant()))}, "
                                + (ParallelIntervals.Refusal(sung, audax: false) is null ? string.Empty : "Audax, ")
                            : $"organum at the {organum.Interval.ToString().ToLowerInvariant()}, "
                        : agent.DroneInForce is { } drone
                        ? $"the chant over a {drone.Sounding.ToString().ToLowerInvariant()} drone, "
                        : string.Empty;
                if (passages.Where.Length > 0) realization += passages.Where + ", ";

                return new DeploymentResult(
                    true,
                    $"Composed {piece.Voices.Count} free voice(s) "
                    + $"({string.Join(", ", piece.Voices.Select(v => v.Name))}) against "
                    + $"{piece.CantusFirmus.Count} CF notes "
                    + $"({realization}{piece.TotalRunViolations} technique strains in the runs, "
                    + $"{piece.InterVoiceStrains.Count} inter-voice strains judged).",
                    piece, assembled, cf, commissioned,
                    WrittenUntilChronons: piece.WrittenUntilChronons,
                    KeptVoices: payload.Piece.KeptVoices,
                    SeamPlansDropped: payload.Piece.SeamPlansDropped);
            }
            finally
            {
                board.UnregisterAbstraction(hostId);
            }
        }

        /// <summary>
        /// A melody drawn by hand (no generator recipe) as the pipeline reads it: when no
        /// phrases come with the request, its phrases are told by its rests
        /// (<see cref="CounterpointAgentApplication.PhrasesByRests"/>); when it names no final,
        /// its last note is the final. A melody with a recipe, or with nothing in it, comes
        /// back unchanged.
        /// </summary>
        internal static (MelodyAsset Melody, IReadOnlyList<ChrononSpan>? Phrases) ReadDrawnMelody(
            MelodyAsset melody, IReadOnlyList<ChrononSpan>? phrases)
        {
            if (melody.Recipe is not null) return (melody, phrases);
            var events = MultiVoiceComposer.ReadCfEvents(melody);
            if (events.Count == 0) return (melody, phrases);
            // A drawn melody's stored length can fall short of its notes (one named and then
            // filled in the piano roll was stored with length 0): the notes' end counts.
            ulong end = (ulong)events.Max(e => e.StartChronons + e.LengthChronons);
            if (melody.TotalChronons < end) melody = melody with { TotalChronons = end };
            phrases ??= CounterpointAgentApplication.PhrasesByRests(events, melody.TotalChronons);
            if (melody.FinalisMidi is null)
                melody = melody with { FinalisMidi = events[^1].Pitch };
            return (melody, phrases);
        }

        /// <summary>D Dorian — the default modal home for commissioned CFs.</summary>
    }
}

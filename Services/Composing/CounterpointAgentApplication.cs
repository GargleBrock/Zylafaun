using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// The counterpoint agent applied to a SPAN of a score (D473; C126 step 3, 2026-11-09): the
    /// AGENT shape of the request. The score supplies everything the Studio's Audit supplies by
    /// hand in the test shape — the mode, from the score's idiom (its Mode attribute, D476, and
    /// its Tonic); the melody, the notes standing in the span on one channel (under Cantus firmus
    /// the chant that sounds as it stands, under Chant paraphrase the source of the soggetti),
    /// its phrases read from its rests; the material standing in the span on every other
    /// channel, heard and judged by every voice and never changed; and the span's length as the
    /// piece's extent. The composed voices are written into NEW channels of the score over the
    /// span (<see cref="PieceAssembler.PlaceInto"/>); the score's own channels are not touched.
    /// The deployment entry is the same one the Audit uses; the engine never learns which.
    /// </summary>
    public static class CounterpointAgentApplication
    {
        /// <summary>The outcome: the channels written, or the reason nothing was.</summary>
        public sealed record Outcome(
            bool Success,
            string Message,
            CounterpointAgentDeployment.DeploymentResult? Deployment = null,
            IReadOnlyList<int>? ChannelsWritten = null,
            PolyphonyModeSignature? Mode = null,
            // Ruling C172: what PlaceRecorded kept of the application, so that the Apply box,
            // kept open, can take it out before the agent is applied again; null where the
            // application was not recorded.
            RecordedApplication? Recorded = null,
            // C172: the choices he made at the phrases the melody opens in long even notes
            // (C169 first amendment), set by the caller from the preparation, so that the
            // agent applied again from the open box asks nothing again.
            IReadOnlyList<ChordalBlockOpeningChoice>? BlockOpeningAnswers = null);

        /// <summary>
        /// Ruling C172 (2026-12-05, his "The Apply counterpoint agent should remain visible"):
        /// one application as <see cref="PlaceRecorded"/> recorded it: the score, its staves
        /// as they stood before the voices were generated into them and after, and the step
        /// of the undo history. <see cref="TakeOut"/> and <see cref="PutBack"/> work on it.
        /// </summary>
        public sealed class RecordedApplication
        {
            internal RecordedApplication(
                Composition score, IReadOnlyList<Measure> measures,
                Editing.ChannelEditSnapshot before, DeepStructureNode? treeBefore,
                Editing.ChannelEditSnapshot after, DeepStructureNode? treeAfter,
                string description, Action? redraw)
            {
                Score = score;
                Measures = measures;
                Before = before;
                TreeBefore = treeBefore;
                After = after;
                TreeAfter = treeAfter;
                AfterReading = after.Reading();
                Description = description;
                Redraw = redraw;
            }

            /// <summary>The score the voices were generated into.</summary>
            public Composition Score { get; }

            /// <summary>What the undo history calls the application.</summary>
            public string Description { get; }

            /// <summary>
            /// Set by the caller when the application went through amanuensis mode: its music
            /// may hold notes he changed or entered himself, which no seed generates again, so
            /// <see cref="TakeOut"/> leaves it standing (D212 fifth amendment: nothing of his
            /// is taken away without asking).
            /// </summary>
            public bool HoldsHandWork { get; set; }

            internal IReadOnlyList<Measure> Measures { get; }
            internal Editing.ChannelEditSnapshot Before { get; }
            internal DeepStructureNode? TreeBefore { get; }
            internal Editing.ChannelEditSnapshot After { get; }
            internal DeepStructureNode? TreeAfter { get; }
            internal string AfterReading { get; }
            internal Action? Redraw { get; }
            internal IUndoableAction? Step { get; set; }

            /// <summary>Puts one of the two states back, as the step of the undo history does.</summary>
            internal void Restore(bool generated, string verb)
            {
                if (!Editing.EditHistory.IsCurrentDocument(Score))
                {
                    TraceLogger.LogInspectorEvent("EditHistory",
                        $"'{Description}' was not {verb.ToLowerInvariant()}: it belongs to material that is no longer open.");
                    return;
                }
                try
                {
                    (generated ? After : Before).RestoreInto(Measures);
                    Score.GenerativeTree = generated ? TreeAfter : TreeBefore;
                    Redraw?.Invoke();
                    TraceLogger.LogInspectorEvent("EditHistory", $"{verb}: {Description}.");
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("EditHistory",
                        $"'{Description}' could not be {verb.ToLowerInvariant()} ({ex.GetType().Name}).");
                }
            }
        }

        /// <summary>
        /// C172: true when every staff of the score stands exactly as
        /// <paramref name="recorded"/> left it: nothing was entered, changed or taken out
        /// since the voices were generated, and the application was not undone.
        /// </summary>
        public static bool StandsAsGenerated(RecordedApplication recorded)
        {
            if (recorded is null) throw new ArgumentNullException(nameof(recorded));
            var measures = recorded.Score.Measures;
            if (measures.Count != recorded.Measures.Count) return false;
            for (int i = 0; i < measures.Count; i++)
                if (!ReferenceEquals(measures[i], recorded.Measures[i])) return false;
            var staves = recorded.Score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
            if (!staves.SequenceEqual(recorded.After.Channels)) return false;
            try
            {
                return Editing.ChannelEditSnapshot.Capture(recorded.Measures, staves).Reading() == recorded.AfterReading;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// C172: takes the application out of the score before the agent is applied again
        /// from the Apply box kept open (another seed, or another agent, in place of a result
        /// he does not want): every staff stands again as before the voices were generated.
        /// True when it was taken out. False, with nothing changed, when the score no longer
        /// stands as the application left it (he changed something since, or undid it) or
        /// when the application went through amanuensis mode
        /// (<see cref="RecordedApplication.HoldsHandWork"/>); the caller then applies over
        /// what stands and asks first, as for any staff with notes in the span.
        /// Where the application is the history's next undo, it is undone there, so that the
        /// new application takes its place in the history and one undo takes it out.
        /// </summary>
        public static bool TakeOut(RecordedApplication recorded)
        {
            if (recorded is null) throw new ArgumentNullException(nameof(recorded));
            string? why = recorded.HoldsHandWork ? "they came from amanuensis mode"
                : !Editing.EditHistory.IsCurrentDocument(recorded.Score) ? "the undo history has moved to other material"
                : !StandsAsGenerated(recorded) ? "the score no longer stands as they left it"
                : null;
            if (why is not null)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"C172: the voices generated last were not taken out before the agent is applied again: {why}.");
                return false;
            }
            if (recorded.Step is { } step && ReferenceEquals(UndoRedoManager.Instance.NextUndo, step))
                UndoRedoManager.Instance.Undo();
            else
                recorded.Restore(generated: false, "Taken out");
            return true;
        }

        /// <summary>
        /// C172: puts back an application <see cref="TakeOut"/> took out, when the agent
        /// applied in its place generated nothing (no way through, a stop, a refusal, a
        /// cancelled question): the score stands again as the application left it and one
        /// undo still takes it out. Amanuensis mode's working piece empties the undo history;
        /// the application is then recorded in it again.
        /// </summary>
        public static void PutBack(RecordedApplication recorded)
        {
            if (recorded is null) throw new ArgumentNullException(nameof(recorded));
            if (recorded.Step is { } step && ReferenceEquals(UndoRedoManager.Instance.NextRedo, step))
            {
                UndoRedoManager.Instance.Redo();
                return;
            }
            Editing.EditHistory.EnterDocument(recorded.Score);
            recorded.Restore(generated: true, "Put back");
            if (recorded.Step is null || !UndoRedoManager.Instance.Holds(recorded.Step))
                recorded.Step = UndoRedoManager.Instance.Push(recorded.Description,
                    undo: () => recorded.Restore(generated: false, "Undone"),
                    redo: () => recorded.Restore(generated: true, "Redone"));
        }

        /// <summary>A rest at least this long between two notes of the span's melody ends a
        /// phrase [DESIGNER: the minim, the shortest breath the cantus rule writes (C15)].</summary>
        public static readonly ulong PhraseBreath = ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;

        /// <summary>
        /// Apply <paramref name="agent"/> over <paramref name="span"/> of <paramref name="score"/>.
        /// <paramref name="melodyChannel"/> names the channel whose notes in the span are the
        /// melody given to the agent; null = the first surface channel, in score order, with a
        /// note in the span. Nothing is written when no mode the agent writes is given over the
        /// span (<see cref="CounterpointModeReader"/>), when the span holds no melody, or when the
        /// search fails; the outcome says which.
        /// </summary>
        public static Outcome Apply(
            Composition score,
            ChrononSpan span,
            CounterpointStyleAgentDefinition agent,
            long seed,
            int? melodyChannel = null,
            InMemoryBlackboard? board = null,
            SearchTimeGovernor? timeGovernor = null,
            bool captureAnnotations = true,
            MelodyAsset? soggettoAsset = null,
            IReadOnlyList<VoiceStaff>? voiceStaves = null)
        {
            board ??= new InMemoryBlackboard();
            var prepared = Prepare(score, span, agent, seed, melodyChannel, soggettoAsset, timeGovernor, captureAnnotations,
                voiceStaves, board: board);
            if (prepared.Request is null)
                return new Outcome(false, prepared.Message, Mode: prepared.Mode);
            var result = CounterpointAgentDeployment.Deploy(board, prepared.Request);
            return Place(score, span, prepared, result);
        }

        /// <summary>
        /// D583 eighth amendment (2026-12-25, his "yes, build that command"): the passage the
        /// piece's generator was applied over, as its record on the tree's root holds it; for a
        /// piece composed whole (the Studio's Audit), the whole piece. Null where the piece
        /// holds no generator, or the stored passage no longer lies inside the score.
        /// </summary>
        public static ChrononSpan? StoredPassageOf(Composition? score)
        {
            if (score?.GenerativeTree?.Generator is not { Agent: not null } generator || score.Measures.Count == 0) return null;
            ulong end = score.Measures[^1].EndTime;
            if (generator.PassageLength is not > 0) return new ChrononSpan(0, end);
            ulong start = generator.PassageStart ?? 0;
            return start + generator.PassageLength.Value <= end ? new ChrononSpan(start, generator.PassageLength.Value) : null;
        }

        /// <summary>
        /// The span a marked span stands for (D480; the agent is applied over the EditSpan,
        /// C126): null, with the reason, until both its ends are marked.
        /// </summary>
        public static ChrononSpan? SpanOf(Zylafaun.Models.Spans.MarkedSpan marked, out string why)
        {
            if (marked is null) throw new ArgumentNullException(nameof(marked));
            if (!marked.IsSet)
            {
                why = marked.HasStart || marked.HasEnd
                    ? "A span with both ends marked. Only one end of the edit span is marked in the piano roll's cursor lane; mark where it ends."
                    : "A span. No span is marked in the piano roll's cursor lane; mark its two ends there.";
                return null;
            }
            why = "";
            return new ChrononSpan(marked.Start!.Value, marked.Length);
        }

        /// <summary>
        /// The surface channels holding a note that starts inside the span, in score order
        /// (C126 first amendment): one is the melody without asking; with more than one, the
        /// caller asks which is the melody and passes it to <see cref="Prepare"/>.
        /// </summary>
        public static IReadOnlyList<int> ChannelsWithNotesIn(Composition score, ChrononSpan span)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (span.Duration == 0) return Array.Empty<int>();
            return score.GetSurfaceChannelsByScoreOrder()
                .Select(c => c.ChannelIndex)
                .Where(c => EventsIn(score, c, span).Count > 0)
                .ToList();
        }

        /// <summary>
        /// Ruling D560 (2026-12-01, the agent writes the voices it composes into given staves
        /// chosen for them and makes no channel) and its first point, answered 2026-12-04 (his
        /// "1"): HE chooses, in the Apply box, one staff for each voice the agent generates.
        /// One such voice: its name as the composer gives it, its side of the melody and its
        /// place on that side (1 = next to the melody), or the voice composed in the melody's
        /// place (the "Cantus voice", under a Soggetto source other than Cantus firmus).
        /// </summary>
        public sealed record GeneratedVoice(string Name, bool Above, int StackIndex, bool IsCantusVoice = false)
        {
            /// <summary>True when <paramref name="voice"/> of a finished piece is this one.</summary>
            public bool Is(ComposedVoice voice)
                => !IsCantusVoice && voice.Above == Above && voice.StackIndex == StackIndex;
        }

        /// <summary>D560: a generated voice and the staff (surface channel) chosen for it.</summary>
        public sealed record VoiceStaff(GeneratedVoice Voice, int Channel);

        /// <summary>D560: a staff of the score as the Apply box offers it: its channel, its
        /// name, its place from the top of the score (1 = the top), and whether a note of it
        /// sounds inside the span (then writing a voice there takes those notes out, and the
        /// box asks first, D212 fifth amendment).</summary>
        public sealed record StaffOffer(int Channel, string Name, int Position, bool HoldsNotesInSpan)
        {
            /// <summary>The entry the Apply box's list shows.</summary>
            public string Label => $"{Position}. {Name}" + (HoldsNotesInSpan ? " (notes in the span)" : "");
        }

        /// <summary>
        /// D560: the voices <paramref name="agent"/> generates, HIGHEST FIRST as the composer
        /// stacks them: the voices above the melody from the farthest to the nearest, the
        /// voice composed in the melody's place (only under a Soggetto source other than
        /// Cantus firmus, and never under By length pitch together, where the melody sounds
        /// as it stands, C168), then the voices below from the nearest to the farthest (a
        /// drone texture's drone is the nearest below). The counts are the deployment's own
        /// (<see cref="CounterpointPieceAbstraction.FreeVoiceCountsOf"/>), capped as the
        /// composer caps them (<see cref="MultiVoiceComposer"/>), and the names are
        /// the composer's.
        /// </summary>
        public static IReadOnlyList<GeneratedVoice> GeneratedVoicesOf(CounterpointStyleAgentDefinition agent)
        {
            if (agent is null) throw new ArgumentNullException(nameof(agent));
            var (asked, askedBelow) = CounterpointPieceAbstraction.FreeVoiceCountsOf(agent);
            var (above, below) = FreeVoiceLimits.Clamp(asked, askedBelow);
            bool drone = agent.DronePlanInForce is not null;
            if (drone && below == 0) below = 1;
            if (above + below == 0) above = 1;
            var plan = agent.PlanInForce ?? CounterpointPlanSettings.Values.PracticeDefault;
            bool cantusVoice = plan.WritingTechnique != WritingTechnique.ByLengthPitchTogether
                && plan.SoggettoSource != SoggettoSourceApproach.CantusFirmus;

            var voices = new List<GeneratedVoice>();
            for (int i = above; i >= 1; i--)
                voices.Add(new GeneratedVoice($"Free voice {i} (above)", true, i));
            if (cantusVoice)
                voices.Add(new GeneratedVoice("Cantus voice", false, 0, IsCantusVoice: true));
            for (int j = 1; j <= below; j++)
                voices.Add(new GeneratedVoice(drone && j == 1 ? "Drone" : $"Free voice {j} (below)", false, j));
            return voices;
        }

        /// <summary>
        /// Ruling C172 first amendment (his words 2026-12-05: "Place the Melody in its proper
        /// place and just have its drop list say that it's the fixed melody"): true when the
        /// melody standing in the span sounds as it stands among the agent's voices (the
        /// Soggetto source Cantus firmus, or the writing technique By length pitch together,
        /// C168). The Apply box then lists it, between the voices generated above it and
        /// those generated below it. False where a voice is generated in the melody's place
        /// (the "Cantus voice" of <see cref="GeneratedVoicesOf"/>), which stands there instead.
        /// </summary>
        public static bool MelodyStandsAmongTheVoices(CounterpointStyleAgentDefinition agent)
            => !GeneratedVoicesOf(agent).Any(v => v.IsCantusVoice);

        /// <summary>
        /// C172 first amendment: the staves that can hold the fixed melody as the Apply box
        /// stands: those with notes in the span that are not chosen for a generated voice
        /// (a staff chosen for a voice is generated over, and is neither the melody nor
        /// heard). One such staff: it is the melody. Several: Apply asks which one is, and
        /// the others are kept and heard (C126 first amendment). None: the span holds no
        /// melody, and the agent says so at Apply.
        /// </summary>
        public static IReadOnlyList<StaffOffer> MelodyStaffCandidates(
            IReadOnlyList<StaffOffer> staves, IEnumerable<int> chosenForVoices)
        {
            if (staves is null) throw new ArgumentNullException(nameof(staves));
            var taken = (chosenForVoices ?? Array.Empty<int>()).ToHashSet();
            return staves.Where(s => s.HoldsNotesInSpan && !taken.Contains(s.Channel)).ToList();
        }

        /// <summary>D560: the score's staves in score order, top first, as the Apply box offers
        /// them. A staff holds notes in the span when one of its notes sounds there (begun
        /// inside it or held into it).</summary>
        public static IReadOnlyList<StaffOffer> StavesOf(Composition score, ChrononSpan span)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            ulong end = span.Start + span.Duration;
            return score.GetSurfaceChannelsByScoreOrder()
                .Select((c, i) => new StaffOffer(
                    c.ChannelIndex,
                    score.GetChannelMetadata(c.ChannelIndex)?.Name is { Length: > 0 } n ? n : $"Channel {c.ChannelIndex}",
                    i + 1,
                    span.Duration > 0 && NoteSoundsIn(score, c.ChannelIndex, span.Start, end)))
                .ToList();
        }

        private static bool NoteSoundsIn(Composition score, int channel, ulong start, ulong end)
            => score.Measures.Any(m => m.GetChannelBar(channel) is { } bar
                && bar.Events.OfType<ZyNote>().Any(n =>
                {
                    ulong from = m.StartTime + n.StartTime;
                    return from < end && from + (n.MetricChronons ?? 0UL) > start;
                }));

        /// <summary>
        /// D560: the staff each list of the Apply box starts on, the session's choice (his to
        /// change; he changes any list before Apply): the staves holding no note in the span,
        /// from the top of the score down, the highest voice on the highest of them. A voice
        /// left without one (fewer such staves than voices) gets null, and the box asks him to
        /// choose. With <paramref name="inAgentsStyle"/> (D599 first amendment) the staves standing
        /// in another style than the agent's are passed over, where enough others are empty.
        /// </summary>
        public static IReadOnlyList<int?> DefaultStaves(
            IReadOnlyList<GeneratedVoice> voices, IReadOnlyList<StaffOffer> staves, Func<int, bool>? inAgentsStyle = null)
        {
            var empty = staves.Where(s => !s.HoldsNotesInSpan).Select(s => s.Channel).ToList();
            if (inAgentsStyle is not null && empty.Where(inAgentsStyle).ToList() is { } fitting && fitting.Count >= voices.Count)
                empty = fitting;
            return voices.Select((_, i) => i < empty.Count ? (int?)empty[i] : null).ToList();
        }

        /// <summary>What <see cref="Prepare"/> read from the score: the request ready to deploy,
        /// or null with the reason nothing can be written.</summary>
        public sealed record Preparation(
            CounterpointRequest? Request,
            string Message,
            PolyphonyModeSignature? Mode = null,
            int? MelodyChannel = null,
            // The score channel of each voice of the request's standing material, in order.
            IReadOnlyList<int>? StandingChannels = null,
            // D560: the staff chosen for each generated voice; null = the tests' and the test
            // program's shape, which names none, and then each voice gets a new staff.
            IReadOnlyList<VoiceStaff>? VoiceStaves = null,
            // C172: the choice at every phrase the melody opens in long even notes, as asked
            // or as it stood from before; null where the technique asks none.
            IReadOnlyList<ChordalBlockOpeningChoice>? BlockOpeningAnswers = null,
            // D592 third amendment: a style's mode in the way of the sections' is why nothing can be
            // written, and the composer can let the sections give it. Null for any other reason.
            Editing.StyleModeCollision? StyleModeCollision = null);

        /// <summary>
        /// The first third of <see cref="Apply"/>: read the mode, the melody and the standing
        /// material from the score and build the agent-shaped request. It reads the score and
        /// changes nothing, so a window calls it on its own thread, deploys the request on a
        /// worker, and comes back to its thread for <see cref="Place"/> (C126, the Studio's
        /// Apply to Span).
        /// </summary>
        public static Preparation Prepare(
            Composition score,
            ChrononSpan span,
            CounterpointStyleAgentDefinition agent,
            long seed,
            int? melodyChannel = null,
            MelodyAsset? soggettoAsset = null,
            SearchTimeGovernor? timeGovernor = null,
            bool captureAnnotations = true,
            IReadOnlyList<VoiceStaff>? voiceStaves = null,
            IReadOnlyList<ChordalBlockOpeningChoice>? blockOpeningsAnswered = null,
            IBlackboard? board = null)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (agent is null) throw new ArgumentNullException(nameof(agent));
            // D583 seventh amendment: the passage is read under the style values the agent holds.
            using var asStored = StoredStyleValues.Scope(agent);
            if (span.Duration == 0)
                return new Preparation(null, "The span is empty.");
            // Ruling D560 (his "1", 2026-12-04): the staves he chose in the Apply box, one for
            // each generated voice, each its own; they must still be staves of the score.
            if (voiceStaves is not null)
            {
                string? wrong = StavesProblem(score, agent, voiceStaves);
                if (wrong is not null) return new Preparation(null, wrong);
            }
            // D599 first amendment (his rule 2026-12-23): the agent writes only where the staves
            // it is given stand in its own style.
            if (AgentStyleRule.Refusal(score, span, agent, voiceStaves?.Select(v => v.Channel).ToList()) is { } otherStyle)
                return new Preparation(null, otherStyle);
            // The staves chosen for the generated voices are written over inside the span
            // (he was asked first when one held notes there): their notes are neither the
            // melody nor heard.
            var givenTo = voiceStaves?.Select(v => v.Channel).ToHashSet() ?? new HashSet<int>();
            // Ruling C168 (2026-12-04, his "apply an agent to a span that has a melody"): under
            // the writing technique By length pitch together the melody standing in the span
            // is the given melody and SOUNDS, whatever the agent's Soggetto source says; the
            // notes on the span's other staves stand and are heard; a melody asset named as
            // the source of the soggetti is not read (the plan and the soggetti are cut from
            // the span's melody). Until this ruling the technique wrote nothing over a span
            // (C154 item (3)(e)).
            bool byLengthPitchTogether = (agent.PlanInForce ?? CounterpointPlanSettings.Values.PracticeDefault)
                .WritingTechnique == WritingTechnique.ByLengthPitchTogether;
            if (byLengthPitchTogether) soggettoAsset = null;

            // The mode comes from the attributes on the blackboard (D534, D589), or nothing is
            // written. It is the one thing a process reads there as yet, so the pass's account
            // is written here; the searches that follow, on other threads, do not touch the store.
            var attributes = CompositionAttributePass.PublishFrom(score) ?? new Models.Attributes.SharedAttributeStore();
            board?.BeginAttributePass(attributes);
            var mode = CounterpointModeReader.Read(attributes, span, out string modeWhy, out var styleModeCollision,
                voiceStaves?.Select(v => v.Channel).ToList());
            CompositionAttributePass.Report(attributes);
            if (mode is null)
                return new Preparation(null, modeWhy, StyleModeCollision: styleModeCollision);

            // The melody and the standing material, both relative to the span's start.
            var surface = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex)
                .Where(c => !givenTo.Contains(c)).ToList();
            var inSpan = surface
                .Select(c => (Channel: c, Events: EventsIn(score, c, span)))
                .Where(x => x.Events.Count > 0)
                .ToList();
            // His rule (2026-11-11, C126 third amendment): the notes standing in the span
            // stay as they are, and naming one channel the source of the soggetti does not
            // change that. Under Cantus firmus the melody sounds as the cantus; under any
            // other Soggetto source it is ALSO standing material, heard and judged by every
            // new voice, so the new voices are written against it.
            bool melodyIsCantus = byLengthPitchTogether
                || (agent.PlanInForce ?? CounterpointPlanSettings.Values.PracticeDefault)
                    .SoggettoSource == SoggettoSourceApproach.CantusFirmus;
            // C126 second amendment (his "we want to be able to specify a melody asset to be
            // used as the source of soggetti, as an alternative"): with a melody asset named
            // and the Soggetto source not Cantus firmus, the soggetti come from the asset;
            // every channel with notes in the span stands, none is the melody, and the span
            // may hold no note at all.
            bool fromAsset = soggettoAsset is not null && !melodyIsCantus;

            int? melodyOn = fromAsset ? null
                : melodyChannel ?? inSpan.Select(x => (int?)x.Channel).FirstOrDefault();
            var melody = melodyOn is int mc ? inSpan.FirstOrDefault(x => x.Channel == mc).Events : null;
            if (!fromAsset && (melody is null || melody.Count == 0))
                return new Preparation(null,
                    melodyChannel is int named
                        ? $"Channel {named} holds no note in the span; the agent was given no melody."
                        : "No channel holds a note in the span; the agent was given no melody.", mode);

            var standingOn = inSpan.Where(x => !melodyIsCantus || x.Channel != melodyOn).ToList();
            var standing = standingOn
                .Select(x => new FixedVoiceSpec(
                    score.GetChannelMetadata(x.Channel)?.Name ?? $"Channel {x.Channel}",
                    x.Events, JudgePairwise: true, Sounding: true, UserNotes: true))
                .ToList();

            // The melody asset ends where the melody's last note ends, not at the span's
            // end: a span longer than its melody left the phrases short of the asset's
            // length and the form tree refused it (measured 2026-11-10). The span's own
            // length still travels with the request.
            IReadOnlyList<ChrononSpan> phrases;
            MelodyAsset asset;
            string sourceLine;
            if (fromAsset)
            {
                IReadOnlyList<VoiceEvent> events;
                IReadOnlyList<ChrononSpan> assetPhrases;
                int moved;
                try
                {
                    (events, assetPhrases, moved) = SoggettoSourceOf(soggettoAsset!, mode);
                }
                catch (InvalidOperationException ex)
                {
                    // An asset whose notes cannot be told into phrases (found 2026-11-12 with
                    // the stored asset "ytrewq"): said plainly, not thrown past the caller.
                    return new Preparation(null,
                        $"The melody asset '{soggettoAsset!.ResourceNameId}' cannot be used as the source of "
                        + $"the soggetti: its phrases could not be read.\n\n{ex.Message}", mode);
                }
                if (events.Count == 0 || assetPhrases.Count == 0)
                    return new Preparation(null,
                        $"The melody asset '{soggettoAsset!.ResourceNameId}' holds no notes to draw soggetti from.", mode);
                phrases = assetPhrases;
                asset = MelodyAssetOf(events, phrases[^1].End, mode, soggettoAsset!.ResourceNameId);
                sourceLine = $"soggetti from the melody asset '{soggettoAsset.ResourceNameId}' ({events.Count} note(s), "
                    + $"{phrases.Count} phrase(s){(moved != 0 ? $", moved {moved:+#;-#} semitone(s) to the mode's final" : "")}); ";
            }
            else
            {
                phrases = PhrasesByRests(melody!, span.Duration);
                // C168: under By length pitch together the melody carries its staff's name,
                // which the question about a rest shows to the user.
                asset = byLengthPitchTogether
                        && score.GetChannelMetadata(melodyOn!.Value)?.Name is { Length: > 0 } staffName
                    ? MelodyAssetOf(melody!, phrases[^1].End, mode, staffName)
                    : MelodyAssetOf(melody!, phrases[^1].End, mode);
                sourceLine = $"melody of {melody!.Count} note(s) on channel {melodyOn}, {phrases.Count} phrase(s); ";
            }

            // C168, with C165 ("The agent must begin by analyzing the passage over which it is
            // applied"): the passage is scouted here, once, on the caller's thread, and the
            // scouting travels with the request, so that another seed, or many seeds tried at
            // once, put no question about a rest a second time. The question names the rest's
            // place in the score.
            PassageScouting? scouting = null;
            if (byLengthPitchTogether)
            {
                var asGiven = MultiVoiceComposer.ReadCfEvents(asset).OrderBy(e => e.StartChronons).ToList();
                var ask = ByLengthPitchTogetherWriting.AskAboutRest;
                scouting = ByLengthPitchTogetherWriting.ScoutThePassage(asset, asGiven, standing,
                    ask is null ? null
                        : rest => ask(rest with { PlaceInTheScore = PlaceInTheScore(score, span.Start + (ulong)rest.Start) }));
                sourceLine += $"the passage scouted ({(scouting.AsNow ? "chant note lengths, the limit a crotchet" : scouting.Report())}); ";
            }

            var request = new CounterpointRequest(
                agent, seed,
                Mode: mode,
                GivenMelody: asset,
                Span: span,
                MelodyPhrases: phrases,
                StandingMaterial: standing.Count > 0 ? standing : null,
                TimeGovernor: timeGovernor,
                CaptureAnnotations: captureAnnotations,
                GivenMelodyStandsInTheScore: byLengthPitchTogether,
                Scouting: scouting,
                FollowsOtherMusic: span.Start > 0 && score.GetSurfaceChannelsByScoreOrder().Any(c => NoteSoundsIn(score, c.ChannelIndex,
                    span.Start - Math.Min(span.Start, (ulong)ChrononTime.CHRONONS_PER_WHOLE_NOTE), span.Start)),
                VoicesSilent: voiceStaves is null ? null : SilencesMarkedIn(score, span, voiceStaves) is { Count: > 0 } silences ? silences : null);
            if (request.VoicesSilent is { } marked)
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    "C224: the rests you set hold these staves silent, and nothing is written there: "
                    + string.Join("; ", marked.Select(s => SilenceInWords(score, span, voiceStaves!, s))) + ".");
            // Ruling C169 first amendment (2026-12-05, his "the use of blocks should be at the
            // discretion of the user"): where the melody opens a phrase in long even notes, he is
            // asked here, once, on the caller's thread, phrase by phrase, whether a chordal block
            // with the melody takes the place of the point of imitation there; his choices travel
            // with the request, so another seed or many seeds at once ask nothing again.
            // Ruling C172: the choices made when the agent was applied from the open Apply box
            // before stand while the melody's openings are the same; then nothing is asked.
            IReadOnlyList<ChordalBlockOpeningChoice>? blockOpeningAnswers = null;
            if (byLengthPitchTogether)
            {
                var blockOpenings = ChordalBlockOpeningOffer.Ask(
                    request, t => PlaceInTheScore(score, span.Start + (ulong)Math.Max(0, t)),
                    blockOpeningsAnswered, out blockOpeningAnswers);
                if (blockOpenings.Count > 0) request = request with { ChordalBlockOpenings = blockOpenings };
            }
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"C126: agent '{agent.Name}' applied over bars {span.Start / ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1}"
                + $"–{(span.Start + span.Duration) / ChrononTime.CHRONONS_PER_WHOLE_NOTE} in {mode.LaneName}: "
                + sourceLine
                + $"{standing.Count} channel(s) of standing material.");
            return new Preparation(request, "", mode, melodyOn, standingOn.Select(x => x.Channel).ToList(),
                voiceStaves, blockOpeningAnswers);
        }

        // ── Ruling C224 stage 2 (2027-01-01): the staves say where each voice is engaged ──
        //
        // His words: the user holds a voice silent "by placing rests in the voices they want to
        // hold silent and artifacts in the voices they want written over a given passage
        // assigned to the agent", and "an agent may be applied over a long span. That span might
        // include areas where different numbers of voices are engaged at different times within
        // the span, so it must be able to adapt on the fly." So inside the span each staff chosen
        // for a generated voice says for itself where its voice is written and where it is silent.
        // THE SESSION'S CHOICES, named to him: (a) a REST HE SET marks silence; undefined time
        // (an artifact), and a rest the program itself wrote (its own filler, or the rests of a
        // voice generated there before), mean "write here", so that an agent applied a second
        // time over its own music writes all of it again; (b) silence is counted in WHOLE
        // MEASURES: a measure is silent where his rests fill it; a shorter rest of his is written
        // over as before; (c) notes standing in a chosen staff are written over as before (the
        // Apply box asks first).

        /// <summary>
        /// The stretches of the span in which the staves chosen for the generated voices are to
        /// stay silent: for each staff, the whole measures inside the span that rests set by the
        /// user fill, neighbouring measures joined. The voice generated in the melody's place
        /// has none.
        /// </summary>
        public static IReadOnlyList<VoiceSilence> SilencesMarkedIn(
            Composition score, ChrononSpan span, IReadOnlyList<VoiceStaff> voiceStaves)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            var found = new List<VoiceSilence>();
            if (voiceStaves is null || span.Duration == 0) return found;
            ulong end = span.Start + span.Duration;
            foreach (var staff in voiceStaves.Where(v => !v.Voice.IsCantusVoice))
            {
                ulong? from = null;
                ulong to = 0;
                void Close()
                {
                    if (from is ulong f)
                        found.Add(new VoiceSilence(staff.Voice.Above, staff.Voice.StackIndex, (long)(f - span.Start), (long)(to - span.Start)));
                    from = null;
                }
                foreach (var measure in score.Measures.OrderBy(m => m.StartTime))
                {
                    ulong m0 = measure.StartTime, m1 = m0 + measure.Duration;
                    bool silent = m0 >= span.Start && m1 <= end && measure.Duration > 0
                        && measure.GetChannelBar(staff.Channel) is { } bar && FilledByRestsTheUserSet(bar, measure.Duration);
                    if (!silent) { Close(); continue; }
                    if (from is not null && to != m0) Close();
                    from ??= m0;
                    to = m1;
                }
                Close();
            }
            return found;
        }

        /// <summary>True where the bar holds nothing but rests the user set, and they fill it.</summary>
        internal static bool FilledByRestsTheUserSet(ChannelBar bar, ulong duration)
        {
            ulong covered = 0;
            foreach (var e in bar.Events)
            {
                if (e is ZyNote or ZyArtifact or ZyAMArtifact) return false;
                if (e is not ZyRest rest) continue;
                if (!Editing.UserSetMark.IsSetByUser(rest)) return false;
                covered += rest.MetricChronons ?? 0UL;
            }
            return covered >= duration;
        }

        /// <summary>One silence in words, for the Inspector: the staff's name and its measures.</summary>
        private static string SilenceInWords(Composition score, ChrononSpan span, IReadOnlyList<VoiceStaff> voiceStaves, VoiceSilence silence)
        {
            int channel = voiceStaves.First(v => !v.Voice.IsCantusVoice && v.Voice.Above == silence.Above && v.Voice.StackIndex == silence.StackIndex).Channel;
            string name = score.GetChannelMetadata(channel)?.Name is { Length: > 0 } n ? n : $"Channel {channel}";
            int first = score.Measures.Last(m => m.StartTime <= span.Start + (ulong)silence.Start).MeasureNumber;
            int last = score.Measures.Last(m => m.StartTime < span.Start + (ulong)silence.End).MeasureNumber;
            return first == last ? $"{name} in measure {first}" : $"{name} in measures {first} to {last}";
        }

        /// <summary>
        /// The stretches of [<paramref name="start"/>, <paramref name="end"/>) (the score's time)
        /// in which the voice on <paramref name="staff"/> is written: all of it but the silences
        /// marked for that voice.
        /// </summary>
        internal static IReadOnlyList<(ulong Start, ulong End)> WrittenStretches(
            VoiceStaff staff, IReadOnlyList<VoiceSilence>? silences, ChrononSpan span, ulong start, ulong end)
        {
            var written = new List<(ulong Start, ulong End)>();
            ulong at = start;
            if (silences is not null && !staff.Voice.IsCantusVoice)
                foreach (var s in silences.Where(s => s.Above == staff.Voice.Above && s.StackIndex == staff.Voice.StackIndex).OrderBy(s => s.Start))
                {
                    ulong s0 = span.Start + (ulong)Math.Max(0L, s.Start), s1 = span.Start + (ulong)Math.Max(0L, s.End);
                    if (s1 <= at || s0 >= end) continue;
                    if (s0 > at) written.Add((at, s0));
                    at = Math.Max(at, s1);
                }
            if (at < end) written.Add((at, end));
            return written;
        }

        /// <summary>
        /// D560: what is wrong with the staves chosen for <paramref name="agent"/>'s voices,
        /// or null: every voice the agent generates has a staff, each its own, and each a
        /// staff of the score.
        /// </summary>
        public static string? StavesProblem(
            Composition score, CounterpointStyleAgentDefinition agent, IReadOnlyList<VoiceStaff> voiceStaves)
        {
            var staves = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToHashSet();
            var voices = GeneratedVoicesOf(agent);
            foreach (var voice in voices)
            {
                var chosen = voiceStaves.Where(v => v.Voice == voice).ToList();
                if (chosen.Count == 0)
                    return $"No staff was chosen for the voice '{voice.Name}'.";
                if (!staves.Contains(chosen[0].Channel))
                    return $"The staff chosen for the voice '{voice.Name}' is no longer in the score.";
            }
            var twice = voiceStaves.GroupBy(v => v.Channel).FirstOrDefault(g => g.Count() > 1);
            if (twice is not null)
                return $"The voices {string.Join(" and ", twice.Select(v => $"'{v.Voice.Name}'"))} were given the same "
                    + $"staff, '{score.GetChannelMetadata(twice.Key)?.Name ?? $"Channel {twice.Key}"}'. Each voice needs a staff of its own.";
            return null;
        }

        /// <summary>What <see cref="TryOtherSeeds"/> found: the first deployment that found a
        /// way and its seed, or null with the highest seed started; and how many seeds were
        /// started in all.</summary>
        public sealed record SeedTrial(
            CounterpointAgentDeployment.DeploymentResult? Result, long Seed, int SeedsStarted, int Workers);

        /// <summary>The longest one seed is worked on in <see cref="TryOtherSeeds"/> before its
        /// worker gives it up and takes the next seed [DESIGNER: the search's own first
        /// allotment, C43].</summary>
        public static readonly System.TimeSpan SeedTrialTimePerSeed = SearchTimeGovernor.DefaultAllotment;

        /// <summary>
        /// C126 tenth amendment (2026-11-13, his "absolutely" to trying seeds on many cores at
        /// once): the seeds after <paramref name="afterSeed"/>, tried at the same time, one
        /// search per worker thread, each on a blackboard of its own, for <paramref name="limit"/>
        /// of wall-clock time. A worker whose seed dead-ends, or has been worked on for
        /// <see cref="SeedTrialTimePerSeed"/>, takes the next seed not yet started. The FIRST
        /// search to find a way is the result; the others stop within a quarter second.
        /// One seed's search is unchanged and still runs on one thread, so the piece a seed
        /// produces is the piece it produces alone. Which seed is first to finish can differ
        /// from one run to the next; the seed is reported, and applying that seed again
        /// writes the same piece. Blocks until done: a window calls it on a worker.
        /// </summary>
        /// <param name="workers">How many searches run at once; 0 = half the machine's logical
        /// processors (one per physical core where each core carries two), at least one.</param>
        public static SeedTrial TryOtherSeeds(
            CounterpointRequest request, long afterSeed, System.TimeSpan limit, int workers = 0)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            if (workers <= 0) workers = Math.Max(1, Environment.ProcessorCount / 2);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            long nextSeed = afterSeed;
            int started = 0;
            CounterpointAgentDeployment.DeploymentResult? found = null;
            long foundSeed = 0;
            var gate = new object();

            void Work()
            {
                while (System.Threading.Volatile.Read(ref found) is null && clock.Elapsed < limit)
                {
                    long seed = System.Threading.Interlocked.Increment(ref nextSeed);
                    System.Threading.Interlocked.Increment(ref started);
                    var seedClock = System.Diagnostics.Stopwatch.StartNew();
                    // Asked every quarter second: go on while no other seed has found a way,
                    // the trial's time is not spent, and this seed's own time is not spent.
                    var governor = new SearchTimeGovernor(
                        System.TimeSpan.FromMilliseconds(250),
                        _ => System.Threading.Volatile.Read(ref found) is null
                             && clock.Elapsed < limit
                             && seedClock.Elapsed < SeedTrialTimePerSeed);
                    CounterpointAgentDeployment.DeploymentResult result;
                    try
                    {
                        // C147: the workers do not ask about the last chord themselves; the
                        // one seed that would be written is put below, one at a time.
                        result = CounterpointAgentDeployment.Deploy(
                            new InMemoryBlackboard(),
                            request with { Seed = seed, TimeGovernor = governor, TraceRecorder = null, AskAboutLastChord = false });
                    }
                    catch (Exception ex)
                    {
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Seed trial: seed {seed} failed with {ex.GetType().Name}: {ex.Message}");
                        continue;
                    }
                    if (!result.Success) continue;
                    lock (gate)
                    {
                        if (found is not null) return;
                        // Ruling C147: a piece whose last chord breaks the style's rule is put
                        // to the user before it is taken; a rejected seed lets this worker go
                        // on to the next. The other workers keep searching meanwhile, and one
                        // that finds a piece waits here for the answer.
                        if (result.Piece?.LastChordLapse is { } lapse
                            && request.AskAboutLastChord && request.ContinueAfterChange is null
                            && !LastChordNegotiation.Keeps(seed, lapse))
                            continue;
                        foundSeed = seed;
                        System.Threading.Volatile.Write(ref found, result);
                    }
                    return;
                }
            }

            var threads = Enumerable.Range(0, workers)
                .Select(i => new System.Threading.Thread(Work)
                {
                    IsBackground = true,
                    Priority = System.Threading.ThreadPriority.BelowNormal,   // the window keeps painting
                    Name = $"Counterpoint seed trial {i + 1}",
                })
                .ToList();
            foreach (var t in threads) t.Start();
            foreach (var t in threads) t.Join();
            return new SeedTrial(found, found is null ? System.Threading.Interlocked.Read(ref nextSeed) : foundSeed,
                started, workers);
        }

        /// <summary>
        /// C126 second amendment: a melody asset read as a source of soggetti — its notes
        /// after the semibreve rule (C12), its phrases by its own recipe (by its rests when it
        /// was drawn by hand and has none), the whole moved by
        /// the fewest semitones that put its final on the final of the score's mode, and then
        /// RECAST INTO THAT MODE degree for degree (C126 eighth amendment, 2026-11-12, his
        /// report of F against F sharp in the first bar: an asset in another mode, moved by
        /// semitones alone, kept its own mode's intervals and stated soggetti outside the
        /// piece's mode, since an imitation tone is pinned past the mode's refusal). A note
        /// on the asset's n-th degree above its final becomes the n-th degree of the score's
        /// mode above its final; an asset already in the mode comes through unchanged.
        /// </summary>
        public static (IReadOnlyList<VoiceEvent> Events, IReadOnlyList<ChrononSpan> Phrases, int MovedSemitones)
            SoggettoSourceOf(MelodyAsset source, PolyphonyModeSignature mode)
        {
            var normalized = CantusFirmusSemibreveNormalizer.Normalize(source);
            var events = MultiVoiceComposer.ReadCfEvents(normalized);
            // A melody drawn by hand has no recipe: its phrases are told by its rests (2026-11-13).
            var phrases = normalized.Recipe is null
                ? PhrasesByRests(events, events.Count == 0 ? normalized.TotalChronons
                    : Math.Max(normalized.TotalChronons, (ulong)events.Max(e => e.StartChronons + e.LengthChronons))).ToList()
                : PhraseSpanExtractor.Extract(normalized).Select(l => l.Span).ToList();
            if (events.Count == 0)
                return (Array.Empty<VoiceEvent>(), phrases, 0);

            int final = normalized.FinalisMidi ?? events[^1].Pitch;
            var context = CounterpointRequest.ModeContextOf(mode);
            int move = (((context.Finalis - final) % 12) + 12) % 12;
            if (move > 6) move -= 12;
            int movedFinal = final + move;

            // The seven steps of the score's mode above its final, in semitones.
            var steps = Enumerable.Range(0, 12).Where(s => context.IsInMode(movedFinal + s)).ToArray();
            int Recast(int pitch)
            {
                if (steps.Length != 7) return pitch + move;                       // no seven-note mode: moved only
                int above = pitch - final;
                int octave = (int)Math.Floor(above / 12.0);
                int degree = DegreeOfSemitones[above - 12 * octave];
                return movedFinal + 12 * octave + steps[degree];
            }
            return (events.Select(e => new VoiceEvent(e.StartChronons, e.LengthChronons, Recast(e.Pitch))).ToList(),
                phrases, move);
        }

        /// <summary>The scale degree (0 = the final) a note stands on, by its semitones above
        /// the final within the octave: a second is one or two semitones, a third three or
        /// four, the fourth five or six (the raised fourth counts as the fourth), the fifth
        /// seven, a sixth eight or nine, a seventh ten or eleven.</summary>
        private static readonly int[] DegreeOfSemitones = { 0, 1, 1, 2, 2, 3, 3, 4, 5, 5, 6, 6 };

        /// <summary>
        /// The last third of <see cref="Apply"/>: write a finished deployment's composed voices
        /// into the score over the span, in new channels. Called on the thread that owns the
        /// score. A failed deployment writes nothing and passes its message on.
        /// </summary>
        public static Outcome Place(
            Composition score,
            ChrononSpan span,
            Preparation prepared,
            CounterpointAgentDeployment.DeploymentResult result)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (prepared is null) throw new ArgumentNullException(nameof(prepared));
            if (result is null) throw new ArgumentNullException(nameof(result));
            var mode = prepared.Mode;
            if (!result.Success || result.Piece is null)
                return new Outcome(false, result.Message, result, Mode: mode);
            using var asStored = StoredStyleValues.Scope(prepared.Request?.Agent);
            // D503: the score keeps the generative tree the piece was composed by (the
            // composer's own: the root, the given line's side, each voice a lateral branch).
            // Its times are counted from the span's start.
            score.GenerativeTree = result.Piece.StructureTree;
            // D583 sixth amendment: the generator's record on the tree's root names the passage
            // and its staves too, so the same generator can be applied over it again.
            GenerationRecordWriter.RecordPassage(result.Piece.StructureTree, span,
                prepared.VoiceStaves?.Select(s => s.Channel).ToList(), prepared.MelodyChannel);
            return WithTheModeOnEveryStaff(score, span, prepared, Write(score, span, prepared, result));
        }

        /// <summary>D408 ninth amendment (his "yes, put it on every staff", 2026-12-12): where
        /// the voices were written, the mode they were generated in stands on every pitched
        /// staff of the score, so the Notation draws its letter: from bar 1 where no pitched
        /// staff stands in any key at the span's start (the mode is the score's own, named by
        /// its idiom, and the letter then opens every staff), else from the span's start.
        /// Where the Sketch gives the idiom only a part of the piece, the letter opens where the
        /// idiom begins, not at bar 1 (D599): the bars before it stand in another idiom.
        /// Nothing is written on a staff the mode already governs.</summary>
        private static Outcome WithTheModeOnEveryStaff(Composition score, ChrononSpan span, Preparation prepared, Outcome outcome)
        {
            if (outcome.Success && outcome.Mode is { } mode)
            {
                int writtenOn = prepared.VoiceStaves is { Count: > 0 } staves ? staves[0].Channel : prepared.MelodyChannel ?? -1;
                GeneratedPieceMode.PutOnEveryStaff(score, mode.AsMarker(),
                    GeneratedPieceMode.StandsInNoKeyAt(score, span.Start)
                        ? Editing.ScoreStyles.BeganAt(score, writtenOn, span.Start) : span.Start);
            }
            return outcome;
        }

        /// <summary>
        /// C126 fourth amendment (2026-11-11), the amanuensis choice at a dead end: write what
        /// the search composed BEFORE it stopped into the score over the span, in new channels,
        /// for the user to carry on by hand. Nothing is written when the dead end kept no music.
        /// </summary>
        public static Outcome PlaceIncomplete(
            Composition score,
            ChrononSpan span,
            Preparation prepared,
            CounterpointAgentDeployment.DeploymentResult result)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (prepared is null) throw new ArgumentNullException(nameof(prepared));
            if (result is null) throw new ArgumentNullException(nameof(result));
            if (result.Piece is null || result.Piece.Voices.All(v => v.Events.Count == 0))
                return new Outcome(false, "The search kept no music before it stopped; nothing was written.",
                    result, Mode: prepared.Mode);
            using var asStored = StoredStyleValues.Scope(prepared.Request?.Agent);
            return WithTheModeOnEveryStaff(score, span, prepared, Write(score, span, prepared, result));
        }

        /// <summary>
        /// <see cref="Place"/> (or, with <paramref name="incomplete"/>, <see cref="PlaceIncomplete"/>)
        /// recorded as ONE step of the score's undo history (his report 2026-12-05: "undo does
        /// not work to remove the agent application's changes to the score"; until then the
        /// write was no step at all, and Ctrl+Z took back the edit span's last mark instead).
        /// An undo puts back every staff's events and the generative tree as they stood before
        /// the voices were generated into the score; a redo puts the generated state back.
        /// <paramref name="afterUndoOrRedo"/> is the caller's redraw. Recorded only where the
        /// voices went into staves he chose (D560 first amendment, the Apply box's path): voices
        /// written into NEW channels (no staves chosen: the tests' path) are not recorded, since
        /// the snapshot holds events and could not take the channels away. Where nothing is
        /// written, the tree <see cref="Place"/> had already set is put back too.
        /// </summary>
        public static Outcome PlaceRecorded(
            Composition score,
            ChrononSpan span,
            Preparation prepared,
            CounterpointAgentDeployment.DeploymentResult result,
            bool incomplete,
            string description,
            Action? afterUndoOrRedo)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (prepared is null) throw new ArgumentNullException(nameof(prepared));
            if (result is null) throw new ArgumentNullException(nameof(result));
            Outcome Do() => incomplete
                ? PlaceIncomplete(score, span, prepared, result)
                : Place(score, span, prepared, result);
            if (prepared.VoiceStaves is null) return Do();

            var measures = score.Measures.ToList();
            var staves = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
            var treeBefore = score.GenerativeTree;
            Editing.ChannelEditSnapshot before;
            try { before = Editing.ChannelEditSnapshot.Capture(measures, staves); }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' will not be undoable: capturing the score before it failed ({ex.GetType().Name}).");
                return Do();
            }

            var outcome = Do();
            if (!outcome.Success)
            {
                score.GenerativeTree = treeBefore;
                return outcome;
            }

            try
            {
                var after = Editing.ChannelEditSnapshot.Capture(measures, staves);
                var recorded = new RecordedApplication(
                    score, measures, before, treeBefore, after, score.GenerativeTree, description, afterUndoOrRedo);
                Editing.EditHistory.EnterDocument(score);
                recorded.Step = UndoRedoManager.Instance.Push(description,
                    undo: () => recorded.Restore(generated: false, "Undone"),
                    redo: () => recorded.Restore(generated: true, "Redone"));
                outcome = outcome with { Recorded = recorded };
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' was not recorded for undo ({ex.GetType().Name}).");
            }
            return outcome;
        }

        /// <summary>
        /// C126 fifth amendment (2026-11-11), amanuensis over a span: the working piece the
        /// Notation shows at a stop holds only what the agent wrote, so the material standing
        /// in the span (which every new voice is judged against) is added to it for the eye
        /// and ear — one channel per standing voice, cut at the working piece's end. The
        /// engine's own channels are not touched; a piece already carrying them is left alone.
        /// </summary>
        public static void ShowStandingMaterialIn(AssembledMultiPiece assembled, Preparation prepared)
        {
            if (assembled is null) throw new ArgumentNullException(nameof(assembled));
            var standing = prepared?.Request?.StandingMaterial;
            if (standing is null || standing.Count == 0) return;
            var composition = assembled.Composition;
            if (composition.Measures.Count == 0) return;
            long end = EndOf(composition);
            var existing = composition.GetSurfaceChannelsByScoreOrder()
                .Select(c => composition.GetChannelMetadata(c.ChannelIndex)?.Name)
                .ToHashSet();
            var voices = standing
                .Select((s, i) => (Name: StandingName(s.Name, i), Events: CutAt(s.Events, end)))
                .Where(v => !existing.Contains(v.Name) && v.Events.Count > 0)
                .ToList();
            if (voices.Count == 0) return;
            try { PieceAssembler.PlaceInto(composition, voices, 0UL); }
            catch (InvalidOperationException) { /* shown without the standing material */ }
            // D408 ninth amendment: the standing staves take the mode letter of the generated ones.
            GeneratedPieceMode.ShareTheModeStandingAtTheStart(composition);
        }

        private static string StandingName(string name, int index) => $"{name} (standing {index + 1})";

        private static long EndOf(Composition composition)
            => (long)composition.Measures.Sum(m => (decimal)m.Duration);

        private static IReadOnlyList<VoiceEvent> CutAt(IReadOnlyList<VoiceEvent> events, long end)
            => events
                .Where(e => e.StartChronons < end)
                .Select(e => e.StartChronons + e.LengthChronons > end
                    ? e with { LengthChronons = end - e.StartChronons } : e)
                .ToList();

        /// <summary>
        /// C126 sixth amendment (2026-11-11, his "The user should be free to change the notes
        /// of a composition being created anywhere … the system could not change them"): the
        /// standing notes HE changed on the working piece's standing staves. Each changed
        /// voice's new notes are carried into his score (its own channel, over the changed
        /// range only) and into the request, so the search hears them from now on. Returns
        /// the preparation to go on with and the earliest changed start (span-relative), null
        /// when he changed nothing there.
        /// </summary>
        public static (Preparation Prepared, long? Earliest, IReadOnlyList<string> Lines) TakeStandingEdits(
            Composition score, ChrononSpan span, AssembledMultiPiece assembled, Preparation prepared)
        {
            var lines = new List<string>();
            var standing = prepared?.Request?.StandingMaterial;
            var channels = prepared?.StandingChannels;
            if (assembled is null || standing is null || channels is null || standing.Count != channels.Count)
                return (prepared!, null, lines);
            var working = assembled.Composition;
            long end = EndOf(working);
            var byName = working.GetSurfaceChannelsByScoreOrder()
                .Select(c => c.ChannelIndex)
                .GroupBy(c => working.GetChannelMetadata(c)?.Name ?? "")
                .ToDictionary(g => g.Key, g => g.First());
            long? earliest = null;
            var updated = standing.ToList();
            for (int i = 0; i < standing.Count; i++)
            {
                if (!byName.TryGetValue(StandingName(standing[i].Name, i), out int shown)) continue;
                var before = CutAt(standing[i].Events, end);
                var now = EventsIn(working, shown, new ChrononSpan(0, (ulong)end));
                var gone = before.Except(now).ToList();
                var come = now.Except(before).ToList();
                if (gone.Count == 0 && come.Count == 0) continue;
                long from = gone.Concat(come).Min(e => e.StartChronons);
                long to = gone.Concat(come).Max(e => e.StartChronons + e.LengthChronons);
                var whole = now.Concat(standing[i].Events.Where(e => e.StartChronons >= end))
                    .OrderBy(e => e.StartChronons).ToList();
                PieceAssembler.ReplaceRange(score, channels[i],
                    whole.Select(e => e with { StartChronons = e.StartChronons + (long)span.Start }).ToList(),
                    span.Start + (ulong)from, span.Start + (ulong)to);
                updated[i] = standing[i] with { Events = whole };
                earliest = earliest is long e0 ? Math.Min(e0, from) : from;
                lines.Add($"{standing[i].Name} (standing): {Math.Max(gone.Count, come.Count)} note(s) changed from bar "
                    + $"{from / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1} of the span");
            }
            if (earliest is null) return (prepared!, null, lines);
            return (prepared! with { Request = prepared.Request! with { StandingMaterial = updated } }, earliest, lines);
        }

        /// <summary>
        /// C126 sixth amendment: a tone of the span's melody he changed (or a suggested change
        /// he accepted) while it sounds as the cantus is carried into his score — the note
        /// starting there on the melody's channel, with the segments tied to it, moved by the
        /// same interval.
        /// </summary>
        public static void CarryMelodyChange(
            Composition score, ChrononSpan span, int melodyChannel, CantusToneSuggestion change)
        {
            ulong at = span.Start + (ulong)change.StartChronons;
            int by = change.ToPitch - change.FromPitch;
            var notes = score.Measures
                .Select(m => m.GetChannelBar(melodyChannel))
                .Where(b => b is not null)
                .SelectMany(b => b!.Events.OfType<ZyNote>())
                .Where(n => n.AbsoluteStartTime >= at)
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();
            if (notes.Count == 0 || notes[0].AbsoluteStartTime != at) return;
            int pitch = notes[0].MidiNoteNum;
            ulong next = at;
            foreach (var n in notes)
            {
                if (n.AbsoluteStartTime != next || n.MidiNoteNum != pitch) break;
                bool tiedOn = (n.Tie & TieFlags.Right) != 0;
                n.MidiNoteNum = Math.Clamp(pitch + by, 0, 127);
                if (!tiedOn) break;
                next = n.AbsoluteStartTime + (n.MetricChronons ?? 0UL);
            }
        }

        /// <summary>
        /// Ruling C171 (2026-12-05), amanuensis mode under By length pitch together: a tone of
        /// the span's melody the user changed on the working piece, taken into the request's
        /// own melody (the one read from the score), so that the plan and the soggetti are cut
        /// again from the melody as it now stands and every voice is judged against it. The
        /// note starting at the change's start takes the new pitch; the melody's rhythm, its
        /// phrases and the scouting of the passage stand as they were. The preparation itself
        /// where no note of the melody starts there. (Under the first technique such a change
        /// travels as one of the request's given-tone changes instead.)
        /// </summary>
        public static Preparation WithMelodyChange(Preparation prepared, CantusToneSuggestion change)
        {
            if (prepared is null) throw new ArgumentNullException(nameof(prepared));
            if (change is null) throw new ArgumentNullException(nameof(change));
            if (prepared.Request is not { GivenMelody: { } melody } request || prepared.Mode is not { } mode)
                return prepared;
            var notes = MultiVoiceComposer.ReadCfEvents(melody).OrderBy(e => e.StartChronons).ToList();
            int at = notes.FindIndex(e => e.StartChronons == change.StartChronons);
            if (at < 0) return prepared;
            notes[at] = notes[at] with { Pitch = change.ToPitch };
            var changed = MelodyAssetOf(notes, melody.TotalChronons, mode, melody.ResourceNameId ?? "Melody of the span");
            return prepared with { Request = request with { GivenMelody = changed } };
        }

        private static Outcome Write(
            Composition score,
            ChrononSpan span,
            Preparation prepared,
            CounterpointAgentDeployment.DeploymentResult result)
        {
            // Prepare hands on a request only with the mode the score's idiom names, so a
            // preparation without one never reaches here from the Apply box; a caller that
            // builds its own is told so and nothing is written.
            if (prepared.Mode is not { } mode)
                return new Outcome(false, "The preparation names no mode; nothing was written.", result);
            if (result.Piece is null)
                return new Outcome(false, "The agent generated no piece; nothing was written.", result, Mode: mode);

            // The composed voices into the score; the melody stands where it was.
            // Under Chant paraphrase the piece's cantus line is a COMPOSED voice sounding in
            // the cantus's place (C73), not the given melody: it is written with the others
            // (C126 second amendment; it was left out, measured 2026-11-10).
            var voices = result.Piece.Voices.Select(v => (v.Name, v.Events)).ToList();
            var source = (prepared.Request?.Agent.PlanSettings
                ?? CounterpointPlanSettings.Values.PracticeDefault).SoggettoSource;
            // C126 seventh amendment (his words 2026-11-11: "fill in any artifacts in the
            // channel that carry the melody. If it can't fill them appropriately with notes,
            // it should then replace the artifacts with rests"): where the melody's channel
            // holds only undefined time inside the span, the notes of the voice composed in
            // the cantus's place that lie wholly there go INTO the melody's channel (the
            // melody's own part carried on) and leave the Cantus voice's channel; what
            // undefined time is left becomes rests. Under Cantus firmus there is no such
            // voice, so the artifacts become rests.
            // Ruling C168: under By length pitch together the piece's cantus line IS the melody
            // standing in the span (it sounds there), whatever the agent's Soggetto source; it
            // is not written a second time.
            IReadOnlyList<VoiceEvent> cantusVoice = source != SoggettoSourceApproach.CantusFirmus
                    && prepared.Request?.GivenMelodyStandsInTheScore != true
                ? result.Piece!.CantusFirmus : Array.Empty<VoiceEvent>();
            // Ruling D560 (his "1", 2026-12-04): with the staves he chose, each voice goes into
            // its own chosen staff over the span and no staff is made. Every voice is matched
            // to its staff before anything is written, so a voice the Apply box did not list
            // writes nothing at all.
            if (prepared.VoiceStaves is { } chosen)
            {
                var into = new List<(int Channel, IReadOnlyList<VoiceEvent> Events)>();
                foreach (var v in result.Piece!.Voices)
                {
                    var staff = chosen.FirstOrDefault(s => s.Voice.Is(v));
                    if (staff is null)
                        return new Outcome(false,
                            $"The agent generated the voice '{v.Name}', which the Apply box did not list, so no staff "
                            + "was chosen for it; nothing was written.", result, Mode: mode);
                    into.Add((staff.Channel, v.Events));
                }
                var cantusStaff = chosen.FirstOrDefault(s => s.Voice.IsCantusVoice);
                if (cantusVoice.Count > 0 && cantusStaff is null)
                    return new Outcome(false,
                        "The agent generated a voice in the melody's place, which the Apply box did not list, so no "
                        + "staff was chosen for it; nothing was written.", result, Mode: mode);
                ulong musicEnd = span.Start + into.Select(x => x.Events).Append(cantusVoice)
                    .Select(PieceAssembler.LastEndOf).DefaultIfEmpty(0UL).Max();
                ulong writeEnd = Math.Max(span.Start + span.Duration, musicEnd);
                if (PieceAssembler.WritingProblem(score, writeEnd) is { } problem)
                    return new Outcome(false, problem, result, Mode: mode);

                int filledHere = 0;
                if (cantusStaff is not null)
                {
                    if (prepared.MelodyChannel is int melodyStaff)
                    {
                        var intoMelody = PieceAssembler.FillArtifacts(score, melodyStaff,
                            cantusVoice.Select(e => e with { StartChronons = e.StartChronons + (long)span.Start }).ToList(),
                            span.Start, span.Start + span.Duration);
                        filledHere = intoMelody.Count;
                        var moved = intoMelody.Select(e => e.StartChronons - (long)span.Start).ToHashSet();
                        cantusVoice = cantusVoice.Where(e => !moved.Contains(e.StartChronons)).ToList();
                    }
                    into.Insert(0, (cantusStaff.Channel, cantusVoice));
                }
                // A chosen staff whose voice the piece left silent is written over too: the
                // voice rests there.
                foreach (var s in chosen.Where(s => into.All(x => x.Channel != s.Channel)))
                    into.Add((s.Channel, Array.Empty<VoiceEvent>()));
                // C224 stage 2: where the user's rests hold a staff silent, nothing is written, and
                // his rests stand as he set them.
                var silences = prepared.Request?.VoicesSilent;
                foreach (var (channel, events) in into)
                {
                    var inTheScore = events.Select(e => e with { StartChronons = e.StartChronons + (long)span.Start }).ToList();
                    foreach (var (from, to) in WrittenStretches(chosen.First(s => s.Channel == channel), silences, span, span.Start, writeEnd))
                        PieceAssembler.WriteOverSpan(score, channel, inTheScore, from, to);
                }
                var writtenHere = into.Select(x => x.Channel).ToList();
                // D581: each branch of the tree takes the name of the staff its voice went to.
                var branchStaves = result.Piece!.Voices
                    .Select(v => (Voice: v.Name, Channel: chosen.First(s => s.Voice.Is(v)).Channel))
                    .ToList();
                if (cantusStaff is not null) branchStaves.Add((VoiceBranchNames.CantusVoice, cantusStaff.Channel));
                NameTheBranchesAsTheStaves(score, span, prepared, result, branchStaves);
                var spelledHere = writtenHere.ToList();
                if (filledHere > 0 && prepared.MelodyChannel is int filledOn) spelledHere.Add(filledOn);
                SpellAlteredNotes(score, spelledHere, span, mode);
                return new Outcome(true,
                    $"{writtenHere.Count} voice(s) written over the span into the staves chosen for them."
                    + (filledHere > 0 ? $" {filledHere} note(s) filled the empty stretches of the melody's channel." : ""),
                    result, writtenHere, mode);
            }
            int filled = 0;
            if (prepared.MelodyChannel is int melodyChannel)
            {
                var into = PieceAssembler.FillArtifacts(score, melodyChannel,
                    cantusVoice.Select(e => e with { StartChronons = e.StartChronons + (long)span.Start }).ToList(),
                    span.Start, span.Start + span.Duration);
                filled = into.Count;
                var moved = into.Select(e => e.StartChronons - (long)span.Start).ToHashSet();
                cantusVoice = cantusVoice.Where(e => !moved.Contains(e.StartChronons)).ToList();
            }
            if (cantusVoice.Count > 0)
                voices.Insert(0, ("Cantus voice", cantusVoice));
            IReadOnlyList<int> written;
            try
            {
                written = PieceAssembler.PlaceInto(score, voices, span.Start);
            }
            catch (InvalidOperationException ex)
            {
                return new Outcome(false, ex.Message, result, Mode: mode);
            }
            // D581: each branch of the tree takes the name of the staff its voice went to (here a
            // new staff named after the voice).
            NameTheBranchesAsTheStaves(score, span, prepared, result,
                voices.Select((v, i) => (Voice: v.Name, Channel: written[i])).ToList());
            var spelled = written.ToList();
            if (filled > 0 && prepared.MelodyChannel is int filledChannel) spelled.Add(filledChannel);
            SpellAlteredNotes(score, spelled, span, mode);
            return new Outcome(true,
                $"{written.Count} voice(s) written into the score over the span."
                + (filled > 0 ? $" {filled} note(s) filled the empty stretches of the melody's channel." : ""),
                result, written, mode);
        }

        /// <summary>
        /// D581 (2026-12-15, his "name the branches as the staves but they should carry the
        /// structural information, such as free voice, cantus voice; or fixed voice, when the
        /// agent is applied and has to work around existing material"): after the voices are
        /// written, each generated voice's branch takes the name of its staff in the score and
        /// keeps the composer's name for it as its role; the melody standing in the span, where
        /// it is the Cantus, has a branch of its own named after its staff, "Fixed voice, the
        /// given melody", growing from the Cantus; and every other staff whose notes stood in
        /// the span gets a branch of its own, named after the staff, the role "Fixed voice",
        /// growing from the root, since it was not generated from the Cantus (D597).
        /// </summary>
        private static void NameTheBranchesAsTheStaves(
            Composition score, ChrononSpan span, Preparation prepared,
            CounterpointAgentDeployment.DeploymentResult result,
            IReadOnlyList<(string Voice, int Channel)> written)
        {
            var tree = result.Piece?.StructureTree;
            if (tree is null) return;
            // The deployment assembled the piece on staves of its own first, and named the
            // branches after them; here each has its composer's name again, until its staff in
            // the score names it.
            foreach (var branch in CantusTrunk.VoicesOf(tree))
                if (branch.Role is { Length: > 0 } role && role != VoiceBranchNames.FixedVoice
                    && role != VoiceBranchNames.GivenMelodyStanding)
                    branch.Name = role;
            VoiceBranchNames.NameComposedVoices(tree, score, written);
            var standingChannels = prepared.StandingChannels ?? Array.Empty<int>();
            if (prepared.MelodyChannel is int melody && !standingChannels.Contains(melody))
                VoiceBranchNames.NameStandingMelody(tree, score, melody,
                    prepared.Request?.GivenMelody is { } given
                        ? MultiVoiceComposer.ReadCfEvents(given) : Array.Empty<VoiceEvent>());
            if (prepared.Request?.StandingMaterial is { } standing)
                for (int i = 0; i < standing.Count && i < standingChannels.Count; i++)
                    VoiceBranchNames.AddFixedVoice(tree,
                        VoiceBranchNames.StaffName(score, standingChannels[i]) ?? standing[i].Name,
                        standing[i].Events, span.Duration);
        }

        /// <summary>
        /// C126 ninth amendment (2026-11-12, his report of F rising to G flat and then leaping
        /// to B natural: "a half-step upward isn't notated as a flat on the note at the top of
        /// the rise. It's a sharpening of the note you're on … It's clearly a perfect fourth,
        /// F# to B"): the notes the agent writes over a span that stand outside the mode are
        /// spelled as the style's altered tones are — the raised first, fourth and fifth of
        /// the mode's diatonic collection as sharps (C sharp, F sharp, G sharp where the
        /// collection is the white keys), the lowered third and seventh as flats (E flat,
        /// B flat). Before, a span's notes took no spelling and every one of them was a flat.
        /// A note spelled by hand is left alone. Since ruling C186 the rule itself stands in
        /// <see cref="AlteredNoteSpelling"/>, which the Audit's whole piece is spelled by too.
        /// </summary>
        internal static int SpellAlteredNotes(
            Composition score, IReadOnlyList<int> channels, ChrononSpan span, PolyphonyModeSignature mode)
            => AlteredNoteSpelling.Spell(score, channels, CounterpointRequest.ModeContextOf(mode),
                span.Start, span.Start + span.Duration);

        /// <summary>The mode signature of <paramref name="mode"/> in
        /// <paramref name="ambitus"/> with its final on the pitch class
        /// <paramref name="finalPitchClass"/> (0 = C … 11 = B).</summary>
        public static PolyphonyModeSignature ModeSignatureOf(PolyphonyMode mode, ModeAmbitus ambitus, int finalPitchClass)
        {
            var key = new KeySignature(finalPitchClass, mode.ToString());
            return new PolyphonyModeSignature(key.TonicLetter, key.TonicAlteration, mode, ambitus);
        }

        /// <summary>The same for one of the chant idiom's four modes.</summary>
        public static PolyphonyModeSignature ModeSignatureOf(ChantMode chantMode, ModeAmbitus ambitus, int finalPitchClass)
            => ModeSignatureOf(PolyphonyModeSignature.Of(chantMode), ambitus, finalPitchClass);

        /// <summary>A time of the score in words: its measure and the beat in it, counted in
        /// quarter notes from 1 ("measure 5, beat 3").</summary>
        internal static string PlaceInTheScore(Composition score, ulong at)
        {
            var measure = score.Measures.LastOrDefault(m => m.StartTime <= at) ?? score.Measures.FirstOrDefault();
            if (measure is null) return $"{at / (double)ChrononTime.CHRONONS_PER_WHOLE_NOTE:0.##} whole note(s) from the start";
            double beat = (at - Math.Min(at, measure.StartTime)) / (double)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4) + 1;
            return string.Create(CultureInfo.InvariantCulture, $"measure {measure.MeasureNumber}, beat {beat:0.##}");
        }

        /// <summary>The notes of <paramref name="channel"/> that start inside the span, tied
        /// chains merged into one event each, times relative to the span's start; a note that
        /// runs past the span's end is cut at it.</summary>
        public static IReadOnlyList<VoiceEvent> EventsIn(Composition score, int channel, ChrononSpan span)
        {
            ulong end = span.Start + span.Duration;
            var notes = score.Measures
                .Select(m => m.GetChannelBar(channel))
                .Where(b => b is not null)
                .SelectMany(b => b!.Events.OfType<ZyNote>())
                .Where(n => (n.MetricChronons ?? 0UL) > 0UL
                            && n.AbsoluteStartTime >= span.Start && n.AbsoluteStartTime < end)
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();
            var events = new List<VoiceEvent>(notes.Count);
            int i = 0;
            while (i < notes.Count)
            {
                var head = notes[i];
                ulong start = head.AbsoluteStartTime;
                ulong length = head.MetricChronons ?? 0UL;
                bool open = (head.Tie & TieFlags.Right) != 0;
                int j = i + 1;
                while (open && j < notes.Count)
                {
                    var next = notes[j];
                    if (next.MidiNoteNum != head.MidiNoteNum
                        || (next.Tie & TieFlags.Left) == 0
                        || next.AbsoluteStartTime != start + length)
                        break;
                    length += next.MetricChronons ?? 0UL;
                    open = (next.Tie & TieFlags.Right) != 0;
                    j++;
                }
                if (start + length > end) length = end - start;
                if (length > 0)
                    events.Add(new VoiceEvent((long)(start - span.Start), (long)length, head.MidiNoteNum));
                i = j;
            }
            return events;
        }

        /// <summary>The melody's phrases by its rests: a gap of <see cref="PhraseBreath"/> or more
        /// between two notes ends one; no such gap, one phrase. Each phrase runs from its first
        /// note's start to its last note's end.</summary>
        public static IReadOnlyList<ChrononSpan> PhrasesByRests(IReadOnlyList<VoiceEvent> melody, ulong extent)
        {
            var phrases = new List<ChrononSpan>();
            if (melody.Count == 0) return phrases;
            long phraseStart = melody[0].StartChronons;
            long lastEnd = melody[0].StartChronons + melody[0].LengthChronons;
            for (int i = 1; i < melody.Count; i++)
            {
                var e = melody[i];
                if (e.StartChronons - lastEnd >= (long)PhraseBreath)
                {
                    phrases.Add(new ChrononSpan((ulong)phraseStart, (ulong)(lastEnd - phraseStart)));
                    phraseStart = e.StartChronons;
                }
                lastEnd = Math.Max(lastEnd, e.StartChronons + e.LengthChronons);
            }
            phrases.Add(new ChrononSpan((ulong)phraseStart, (ulong)(Math.Min(lastEnd, (long)extent) - phraseStart)));
            return phrases;
        }

        /// <summary>The span's melody as the melody asset the pipeline reads: one bar holding the
        /// notes at their span-relative times, metric, no recipe (its phrases travel with the
        /// request), the mode's church number and final so the adapter reads the requested
        /// collection. Not a chant, so the semibreve rule leaves its rhythm as written.</summary>
        public static MelodyAsset MelodyAssetOf(IReadOnlyList<VoiceEvent> melody, ulong extent, PolyphonyModeSignature mode,
            string name = "Melody of the span")
        {
            var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
            foreach (var e in melody)
            {
                var note = new ZyNote((ulong)e.StartChronons, (ulong)e.LengthChronons, e.Pitch,
                    velocity: 90, channel: 0, sourceKind: EventSourceKind.Generated)
                {
                    AbsoluteStartTime = (ulong)e.StartChronons,
                    MetricChronons = (ulong)e.LengthChronons,
                };
                bar.AddEventDirect(note);
            }
            // The eight church modes 1 to 8; by ruling C170 Aeolian 9, Hypoaeolian 10, Ionian 11,
            // Hypoionian 12 (Glarean's count), which only the counterpoint pipeline reads.
            int church = mode.Number;
            return new MelodyAsset
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = RhythmApproach.PseudoMetric,
                ChannelKey = 0,
                ResourceNameId = name,
                Mode = church,
                FinalisMidi = CounterpointRequest.ModeContextOf(mode).Finalis,
                TotalChronons = extent,
            };
        }
    }
}

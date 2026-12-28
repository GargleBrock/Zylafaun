using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // Step 6 of the first two-voice cantus-firmus piece (FIRST_COMPOSITION_PLAN.md):
    // turn the pure two-voice piece (CantusFirmusPiece) into a real, playable AND
    // READABLE object — a two-surface-channel Composition with both voices actually
    // spliced onto its channels/measures, so it opens in the piano roll as a score.
    //
    // The gap between "generated" and "audible/visible" was the deferred recon
    // question. Answered:
    //   • VISIBLE: notes are placed onto the composition's measure grid (which is in
    //     CHRONONS — Measure.CalculateDuration uses CHRONONS_PER_WHOLE_NOTE, the same
    //     base as our voices, so no time-base conversion is needed). A note that
    //     crosses a barline is SPLIT into per-measure segments joined by tie flags, so
    //     it reads as one sustained note and the playback merge re-fuses it.
    //   • AUDIBLE: chronon-timed notes still play through the WORKSPACE path
    //     (ScheduledPlaybackService.PlayWorkspaceNotesAsync → FromZyNoteChronon), which
    //     divides by CHRONONS_PER_QUARTER_NOTE and honours each note's Channel. The
    //     composition-mode converter (FromZyNote) treats the duration as PPQ ticks,
    //     which is wrong for our chronon base, so it is NOT used here.
    //
    // Pure assembly: builds Models types only. Playback is triggered by the caller
    // (the Inspector button), not here.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The assembled, playable + readable form of a <see cref="CantusFirmusPiece"/>:
    /// a real two-surface-channel <see cref="Composition"/> with both voices spliced
    /// onto its channels/measures (CF on the first surface channel, free voice on the
    /// second), plus the flat, channel-tagged <see cref="ZyNote"/> list to sound.
    /// </summary>
    public sealed record AssembledPiece(
        Composition Composition,
        IReadOnlyList<ZyNote> PlaybackNotes,
        int CfChannelIndex,
        int FreeChannelIndex);

    /// <summary>
    /// The assembled N-voice form (Phase 4): CF on the first surface channel, each
    /// composed voice on its own following channel, in composition order.
    /// <para><paramref name="CfChannelIndex"/> is −1 for a DISSOLVED-cantus piece
    /// (ruling C21): the chant was material, the piece carries no cantus events,
    /// and no channel is created for it — an all-rest lane would be a blank-lane
    /// defect, not a voice.</para>
    /// </summary>
    public sealed record AssembledMultiPiece(
        Composition Composition,
        IReadOnlyList<ZyNote> PlaybackNotes,
        int CfChannelIndex,
        IReadOnlyList<int> VoiceChannelIndices);

    /// <summary>Assembles a composed piece into a playable, readable multi-channel object.</summary>
    public static class PieceAssembler
    {
        /// <summary>
        /// Build the two-channel composition, splice both voices onto its channels
        /// (CF on the first surface channel, free voice on the second), and return the
        /// flat playback note list. Note timing is in chronons throughout.
        /// </summary>
        public static AssembledPiece Assemble(CantusFirmusPiece piece)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));

            var multi = AssembleVoices(
                piece.CantusFirmus,
                new (string, IReadOnlyList<VoiceEvent>)[] { ("Free voice", piece.FreeVoice) },
                title: "First cantus-firmus piece");

            // D503 first amendment: the composition carries its tree, as the multi-voice one does.
            multi.Composition.GenerativeTree = piece.StructureTree;
            NameTheBranchesAsTheStaves(piece.StructureTree, multi, new[] { "Free voice" });

            return new AssembledPiece(
                multi.Composition, multi.PlaybackNotes,
                multi.CfChannelIndex,
                multi.VoiceChannelIndices.Count > 0 ? multi.VoiceChannelIndices[0] : multi.CfChannelIndex);
        }

        /// <summary>Assemble a multi-voice piece: CF + one channel per composed voice.</summary>
        public static AssembledMultiPiece Assemble(
            MultiVoicePiece piece, string title,
            Analysis.Harmony.DissonanceProfile? sonorityAnalyzer = null)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            var assembled = AssembleVoices(
                piece.CantusFirmus,
                piece.Voices.Select(v => (v.Name, v.Events)).ToList(),
                title);
            // D124.2: embed the frozen source layer the notes' provenance
            // indices point into. Set once here; nothing edits it after.
            assembled.Composition.CantusSource = piece.CantusSource;
            // D141: embed the frozen theme table the notes' figure indices
            // point into. Same freeze: set once here, nothing edits it after.
            assembled.Composition.ThemeTable = piece.ThemeTable;
            // D503 first amendment (2026-12-15, his report "trees built through the
            // counterpoint agent only show a root"): the composition carries the tree the
            // piece was built in, so every save stores it. Before, only the main window's
            // hand-over attached it, and a piece saved anywhere else held no tree.
            assembled.Composition.GenerativeTree = piece.StructureTree;
            NameTheBranchesAsTheStaves(piece.StructureTree, assembled, piece.Voices.Select(v => v.Name).ToList());
            PlaceHarmonicTensionTags(assembled.Composition, piece, sonorityAnalyzer);
            SpellNotesByAnalysis(assembled, piece, sonorityAnalyzer);
            // Ruling C186 (2026-12-13): the notes outside the mode are named by their place in
            // it, after the chord has named them: the root of a chord (the F sharp of F sharp, A,
            // C) and a note the analysis does not name had come out as flats.
            AlteredNoteSpelling.Spell(assembled.Composition, ChannelsOf(assembled), piece.Mode);
            return assembled;
        }

        /// <summary>
        /// D581 (2026-12-15): each voice's branch of the piece's tree takes the name of the staff
        /// the voice was put on (Soprano, Alto, Tenor, Bass), and keeps what it is as its role.
        /// The cantus's staff goes to the branch of the voice in the Cantus's place: the Cantus
        /// itself where it sounds, else the voice composed there.
        /// </summary>
        private static void NameTheBranchesAsTheStaves(
            DeepStructureNode? tree, AssembledMultiPiece assembled, IReadOnlyList<string> voiceNames)
        {
            if (tree is null) return;
            var written = voiceNames
                .Select((name, i) => (Voice: name, Channel: i < assembled.VoiceChannelIndices.Count ? assembled.VoiceChannelIndices[i] : -1))
                .Where(x => x.Channel >= 0)
                .ToList();
            if (assembled.CfChannelIndex >= 0)
            {
                if (VoiceBranchNames.BranchOfTheGivenMelody(tree) is not null)
                    VoiceBranchNames.NameGivenMelody(tree, assembled.Composition, assembled.CfChannelIndex,
                        VoiceBranchNames.GivenMelodyAsCantus);
                else
                    written.Add((VoiceBranchNames.CantusVoice, assembled.CfChannelIndex));
            }
            VoiceBranchNames.NameComposedVoices(tree, assembled.Composition, written);
        }

        /// <summary>
        /// Ruling D205 (2026-08-20, his order): THE ANALYZER'S IDENTIFICATION GOVERNS
        /// THE SPELLING, and the spelling is STAMPED onto the notes at assembly so it
        /// lives in the composition file the way <c>Role</c>, <c>Provenance</c> and
        /// <c>Annotation</c> already do. At every distinct onset the sounding
        /// aggregation is named by the same oracle that measures its tension; each note
        /// ATTACKING there takes the accidental its pitch class was given. A sonority
        /// read as an E major triad therefore writes G#, not Ab -- "since this is equal
        /// temperament, there is no excuse for E, B, A flat" (his words, measure 12 of
        /// the 2026-08-20 audit).
        /// <para>Barline-split segments (one note to the ear, several events in the
        /// stream) take the spelling their FIRST segment was given, so a tie never
        /// changes accidental across a barline. A note the user has spelled by hand
        /// (<see cref="ZyNote.IsSpellingManual"/>) is never touched -- the hand
        /// correction is the authority, which is the whole reason the spelling is
        /// stored rather than recomputed at draw time.</para>
        /// </summary>
        private static void SpellNotesByAnalysis(
            AssembledMultiPiece assembled, MultiVoicePiece piece,
            Analysis.Harmony.DissonanceProfile? sonorityAnalyzer)
        {
            var oracle = new SonorityTensionOracle(piece.Mode, sonorityAnalyzer);

            var allVoices = new List<IReadOnlyList<VoiceEvent>> { piece.CantusFirmus };
            foreach (var v in piece.Voices) allVoices.Add(v.Events);

            var onsets = allVoices
                .SelectMany(v => v.Select(e => e.StartChronons))
                .Distinct()
                .OrderBy(t => t)
                .ToList();
            if (onsets.Count == 0) return;

            // The spelling each distinct onset implies: pitch class to accidental.
            var byOnset = new Dictionary<long, IReadOnlyDictionary<int, Accidental>>();
            foreach (long t in onsets)
            {
                var sounding = new List<int>();
                foreach (var voice in allVoices)
                {
                    foreach (var e in voice)
                    {
                        if (e.StartChronons <= t && t < e.StartChronons + e.LengthChronons)
                        { sounding.Add(e.Pitch); break; }
                        if (e.StartChronons > t) break;
                    }
                }
                byOnset[t] = oracle.SpelledAccidentals(sounding.ToArray());
            }

            int stamped = 0;
            foreach (int channelIndex in ChannelsOf(assembled))
            {
                // Per channel, in time order: an attack takes its own onset's spelling;
                // a barline continuation keeps the spelling its chain began with.
                var notes = assembled.Composition.Measures
                    .Select(m => m.GetChannelBar(channelIndex))
                    .Where(b => b != null)
                    .SelectMany(b => b!.Events.OfType<ZyNote>())
                    .OrderBy(n => n.AbsoluteStartTime)
                    .ToList();

                Accidental? carried = null;
                int carriedPitch = int.MinValue;
                foreach (ZyNote n in notes)
                {
                    if (n.IsSpellingManual) { carried = null; carriedPitch = int.MinValue; continue; }

                    bool continues = carried.HasValue && carriedPitch == n.MidiNoteNum
                        && (n.Tie & TieFlags.Left) == TieFlags.Left;
                    if (continues)
                    {
                        n.Accidental = carried!.Value;
                        stamped++;
                        continue;
                    }

                    long start = (long)n.AbsoluteStartTime;
                    int idx = onsets.BinarySearch(start);
                    if (idx < 0) idx = ~idx - 1;
                    if (idx < 0) { carried = null; carriedPitch = int.MinValue; continue; }

                    if (byOnset[onsets[idx]].TryGetValue(((n.MidiNoteNum % 12) + 12) % 12,
                            out Accidental acc))
                    {
                        n.Accidental = acc;
                        stamped++;
                        carried = acc;
                        carriedPitch = n.MidiNoteNum;
                    }
                    else
                    {
                        carried = null;
                        carriedPitch = int.MinValue;
                    }
                }
            }

            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "CounterpointAgents",
                $"Functional spelling: {stamped} notes named from the analysis (analyzer '{oracle.AnalyzerName}').");
        }

        /// <summary>Every surface channel the assembly wrote notes onto: the cantus
        /// channel when the piece has one (ruling C21 dissolves it, leaving -1), then
        /// each composed voice's channel in composition order.</summary>
        private static IEnumerable<int> ChannelsOf(AssembledMultiPiece assembled)
        {
            if (assembled.CfChannelIndex >= 0) yield return assembled.CfChannelIndex;
            foreach (int c in assembled.VoiceChannelIndices) yield return c;
        }

        /// <summary>
        /// The harmonic-tension annotation channel (user order 2026-07-27): one
        /// <see cref="ZyHarmonicTension"/> tag at every distinct onset, carrying the
        /// total tension of the complete sounding aggregation there — the C9-23
        /// aggregation, measured by the same oracle the engine used (the passed
        /// analyzer, else the system's Default). Tags are derived, never persisted;
        /// reassembly recomputes them.
        /// </summary>
        private static void PlaceHarmonicTensionTags(
            Composition composition, MultiVoicePiece piece,
            Analysis.Harmony.DissonanceProfile? sonorityAnalyzer)
        {
            var oracle = new SonorityTensionOracle(piece.Mode, sonorityAnalyzer);

            var allVoices = new List<IReadOnlyList<VoiceEvent>> { piece.CantusFirmus };
            foreach (var v in piece.Voices) allVoices.Add(v.Events);

            var onsets = allVoices
                .SelectMany(v => v.Select(e => e.StartChronons))
                .Distinct()
                .OrderBy(t => t)
                .ToList();
            if (onsets.Count == 0) return;

            composition.EnsureAnnotationChannel();
            int placed = 0;
            foreach (long t in onsets)
            {
                var sounding = new List<int>();
                foreach (var voice in allVoices)
                {
                    foreach (var e in voice)
                    {
                        if (e.StartChronons <= t && t < e.StartChronons + e.LengthChronons)
                        { sounding.Add(e.Pitch); break; }
                        if (e.StartChronons > t) break;
                    }
                }

                var tag = new ZyHarmonicTension { Tension = oracle.Tension(sounding.ToArray()) };
                if (composition.PlaceAnnotation((ulong)t, tag) != null) placed++;
            }

            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "CounterpointAgents",
                $"Harmonic-tension channel: {placed} onsets tagged (analyzer '{oracle.AnalyzerName}').");
        }

        /// <summary>
        /// Assemble bare, EQUAL voices: no cantus channel, one surface channel per
        /// voice in the given order, every voice at the same velocity — the
        /// dissolved-cantus construction applied deliberately. For material that has
        /// no cantus/free distinction at all, such as a corpus excerpt written out as
        /// a listening exhibit (the harmonic-cogency nominations, 2026-09-06).
        /// </summary>
        public static AssembledMultiPiece AssembleBareVoices(
            IReadOnlyList<(string Name, IReadOnlyList<VoiceEvent> Events)> voices, string title)
        {
            if (voices is null) throw new ArgumentNullException(nameof(voices));
            return AssembleVoices(Array.Empty<VoiceEvent>(), voices, title);
        }

        /// <summary>
        /// Rebuild the playable, readable composition from a retained snapshot (an
        /// Asset Testing record, or the single-slot retained composition). The
        /// snapshot's first voice is the cantus firmus — the Audit writer stores it
        /// first — and every later voice gets its own surface channel, exactly as
        /// the original assembly did. Returns null when the snapshot holds no voices.
        /// </summary>
        public static AssembledMultiPiece? AssembleSnapshot(LastCompositionSnapshot snapshot, string title)
        {
            if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));
            if (snapshot.Voices.Count == 0) return null;

            static IReadOnlyList<VoiceEvent> ToEvents(RetainedVoice voice) => voice.Events
                .Select(ev => new VoiceEvent(ev.Start, ev.Length, ev.Pitch))
                .ToList();

            return AssembleVoices(
                ToEvents(snapshot.Voices[0]),
                snapshot.Voices.Skip(1).Select(v => (v.Name, ToEvents(v))).ToList(),
                title);
        }

        /// <summary>Ruling C44 (2026-08-12): audit playback follows CONTEMPORARY performance practice for this
        /// repertoire: minim 60 to 80 a minute, centre 66, so 132 crotchets. His choice over the
        /// period-tactus calculation (a semibreve about one second, which would be 240 to 320).
        /// Presentation only: the generation itself is measured in note values and unchanged. A style can have
        /// its own (<see cref="ByLengthPitchTogetherWritingSettings.Tempo"/>: Gesualdo's 90).</summary>
        internal const int Tempo = 132;

        internal static AssembledMultiPiece AssembleVoices(
            IReadOnlyList<VoiceEvent> cantusFirmus,
            IReadOnlyList<(string Name, IReadOnlyList<VoiceEvent> Events)> voices,
            string title)
        {
            // Enough 4/4 measures to hold the whole piece.
            ulong measureLen = ChrononTime.CHRONONS_PER_WHOLE_NOTE; // 4/4 in the chronon base
            ulong total = Math.Max(
                LastEnd(cantusFirmus),
                voices.Count == 0 ? 0UL : voices.Max(v => LastEnd(v.Events)));
            if (total == 0) total = measureLen;
            int measureCount = (int)Math.Max(1UL, (total + measureLen - 1) / measureLen);

            // A dissolved-cantus piece (C21) has no cantus events and gets no
            // cantus channel: an all-rest first lane would be a blank-lane
            // defect, not a voice.
            bool hasCantus = cantusFirmus.Count > 0;
            var composition = new Composition(
                surfaceChannelCount: (hasCantus ? 1 : 0) + voices.Count,
                initialMeasureCount: measureCount)
            {
                Title = title,
                Tempo = Tempo,
            };

            var surface = composition.GetSurfaceChannelsByScoreOrder().ToList();
            // His order 2026-11-07 ("the soprano in the bass clef. That's just crazy"):
            // the parts take the staves by their PLACE, the highest part on the first
            // staff (Soprano) down to the lowest on the last (Bass). The cantus is one of
            // the parts and takes the staff its register gives it — a chant sung as the
            // tenor sits on the Tenor staff. Until then the cantus always took the first
            // staff and the composed voices followed in the order the engine wrote them.
            // The place is each part's median pitch; equal medians keep the given order.
            var parts = new List<(int Part, IReadOnlyList<VoiceEvent> Events)>();
            if (hasCantus) parts.Add((-1, cantusFirmus));
            for (int v = 0; v < voices.Count; v++) parts.Add((v, voices[v].Events));
            // 2026-11-13 (his report: the cantus on the Soprano staff of an unfinished piece
            // whose composed voices held no note yet): a part with no note has no register
            // of its own, so it takes its place from its NAME, above or below the cantus,
            // an octave per stack. Before, every empty part sorted under the cantus.
            double cantusMedian = hasCantus ? MedianPitch(cantusFirmus) : 60;
            // 2026-12-05 (his report from amanuensis mode: the top staff, named Soprano, stood
            // empty at a dead end in the bass, and the soprano's music stood on the staff named
            // Alto: the inner voice above the melody, not yet begun, had been placed an octave
            // over the melody by its name, and the soprano's own notes lay lower than that).
            // A part with no note now takes its place BETWEEN its neighbours on its side of the
            // cantus: over the part next nearer the cantus (the cantus itself for stack 1) and
            // under the nearest part farther out that has notes, half way between the two;
            // with no such part farther out, an octave beyond the nearer one, as before.
            (int Side, int Stack) SideAndStackOf(int part)
            {
                string name = voices[part].Name ?? "";
                int stack = name.FirstOrDefault(char.IsDigit) is char d && d != '\0' ? Math.Max(1, d - '0') : 1;
                return (name.Contains("(below)", StringComparison.OrdinalIgnoreCase) ? -1 : 1, stack);
            }
            var placeOfVoice = new double?[voices.Count];
            for (int v = 0; v < voices.Count; v++)
                if (voices[v].Events.Count > 0) placeOfVoice[v] = MedianPitch(voices[v].Events);
            foreach (int side in new[] { 1, -1 })
            {
                var onSide = Enumerable.Range(0, voices.Count)
                    .Where(v => SideAndStackOf(v).Side == side)
                    .OrderBy(v => SideAndStackOf(v).Stack)
                    .ToList();
                foreach (int empty in onSide.Where(v => voices[v].Events.Count == 0))
                {
                    int stack = SideAndStackOf(empty).Stack;
                    double nearer = onSide
                        .Where(v => SideAndStackOf(v).Stack < stack && placeOfVoice[v] is not null)
                        .Select(v => placeOfVoice[v]!.Value)
                        .DefaultIfEmpty(cantusMedian)
                        .Last();
                    double? farther = onSide
                        .Where(v => SideAndStackOf(v).Stack > stack && voices[v].Events.Count > 0)
                        .Select(v => placeOfVoice[v])
                        .FirstOrDefault();
                    placeOfVoice[empty] = farther is double f && side * (f - nearer) > 0
                        ? (nearer + f) / 2
                        : nearer + side * 12;
                }
            }
            double PlaceOf(int part, IReadOnlyList<VoiceEvent> events)
                => part < 0 ? MedianPitch(events) : placeOfVoice[part] ?? MedianPitch(events);
            var byPlace = parts
                .Select((p, order) => (p.Part, Median: PlaceOf(p.Part, p.Events), Order: order))
                .OrderByDescending(x => x.Median).ThenBy(x => x.Order)
                .Select(x => x.Part)
                .ToList();
            int cfChannel = -1;
            var voiceChannelOf = new int[voices.Count];
            for (int s = 0; s < byPlace.Count; s++)
            {
                int channel = surface.Count > s ? surface[s].ChannelIndex
                    : surface.Count > 0 ? surface[^1].ChannelIndex : 0;
                if (byPlace[s] < 0) cfChannel = channel;
                else voiceChannelOf[byPlace[s]] = channel;
            }
            var voiceChannels = new List<int>(voiceChannelOf);

            var playback = new List<ZyNote>(
                cantusFirmus.Count + voices.Sum(v => v.Events.Count));
            if (hasCantus)
                PlaceVoice(composition, cantusFirmus, cfChannel, velocity: 90, measureLen, playback);
            for (int v = 0; v < voices.Count; v++)
                PlaceVoice(composition, voices[v].Events, voiceChannels[v], velocity: 80, measureLen, playback);

            // A bar may not allow undefined time: fill every gap between notes (and the
            // inter-phrase breaths, and any wholly-silent measure) with a ZyRest, so each
            // measure on each surface channel is completely tiled by events. Without this
            // the piano roll shows blank space where a rest belongs.
            if (hasCantus) FillRests(composition, cfChannel, measureLen);
            foreach (var channel in voiceChannels.Distinct())
                FillRests(composition, channel, measureLen);

            playback.Sort((a, b) => a.AbsoluteStartTime.CompareTo(b.AbsoluteStartTime));

            return new AssembledMultiPiece(composition, playback, cfChannel, voiceChannels);
        }

        /// <summary>A part's place for staff order: the median pitch of its notes
        /// (an empty part sorts last).</summary>
        private static double MedianPitch(IReadOnlyList<VoiceEvent> voice)
        {
            if (voice.Count == 0) return double.MinValue;
            var pitches = voice.Select(e => e.Pitch).OrderBy(p => p).ToList();
            int mid = pitches.Count / 2;
            return pitches.Count % 2 == 1 ? pitches[mid] : (pitches[mid - 1] + pitches[mid]) / 2.0;
        }

        private static ulong LastEnd(IReadOnlyList<VoiceEvent> voice)
            => voice.Count == 0 ? 0UL
             : voice.Max(ev => (ulong)Math.Max(0L, ev.StartChronons) + (ulong)Math.Max(1L, ev.LengthChronons));

        /// <summary>
        /// Splice one voice onto <paramref name="channelIndex"/>: place each event into
        /// the measure(s) it occupies, splitting at barlines with tie flags so a note
        /// crossing a measure boundary reads and plays as one. Each placed segment is
        /// also added to <paramref name="playback"/> (channel-tagged, chronon-timed).
        /// </summary>
        /// <summary>
        /// C126 step 3 (2026-11-09): the agent applied to a SPAN of a score writes its composed
        /// voices into that score — one NEW surface channel per voice, named after it, the notes
        /// placed from <paramref name="offsetChronons"/> on (the span's start) and the rest of each
        /// new channel filled with rests, so every bar stays tiled. The score's own channels are
        /// not touched. Requires bars of one length (the placement walks a fixed bar length) and
        /// enough bars to hold the music; returns the channel indices created, in voice order.
        /// </summary>
        public static IReadOnlyList<int> PlaceInto(
            Composition score,
            IReadOnlyList<(string Name, IReadOnlyList<VoiceEvent> Events)> voices,
            ulong offsetChronons,
            int velocity = 80)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (voices is null) throw new ArgumentNullException(nameof(voices));
            if (score.Measures.Count == 0)
                throw new InvalidOperationException("The score has no bars to write into.");
            ulong measureLen = score.Measures[0].Duration;
            if (measureLen == 0 || score.Measures.Any(m => m.Duration != measureLen))
                throw new InvalidOperationException("The agent writes into a score whose bars are all of one length; this score's are not.");
            ulong scoreEnd = (ulong)score.Measures.Count * measureLen;
            ulong musicEnd = voices.Count == 0 ? 0UL
                : offsetChronons + voices.Max(v => LastEnd(v.Events));
            if (musicEnd > scoreEnd)
                throw new InvalidOperationException(
                    $"The music runs to bar {(musicEnd + measureLen - 1) / measureLen} but the score has {score.Measures.Count} bars.");

            int order = score.GetSurfaceChannelsByScoreOrder().Count();
            var created = new List<int>(voices.Count);
            var playback = new List<ZyNote>();
            foreach (var (name, events) in voices)
            {
                int channel = score.CreateSurfaceChannel(name, order++);
                created.Add(channel);
                var shifted = events
                    .Select(e => e with { StartChronons = e.StartChronons + (long)offsetChronons })
                    .ToList();
                PlaceVoice(score, shifted, channel, velocity, measureLen, playback);
                FillRests(score, channel, measureLen);
            }
            return created;
        }

        /// <summary>Where a voice's last note ends (0 for a voice with none), its own times.</summary>
        public static ulong LastEndOf(IReadOnlyList<VoiceEvent> voice) => LastEnd(voice);

        /// <summary>
        /// Why music running to <paramref name="end"/> cannot be written into the score's own
        /// staves, or null: the placement walks one bar length, so the bars must all be of one
        /// length, and the score must have bars up to the music's end.
        /// </summary>
        public static string? WritingProblem(Composition score, ulong end)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (score.Measures.Count == 0) return "The score has no bars to write into.";
            ulong measureLen = score.Measures[0].Duration;
            if (measureLen == 0 || score.Measures.Any(m => m.Duration != measureLen))
                return "The agent writes into a score whose bars are all of one length; this score's are not.";
            ulong scoreEnd = (ulong)score.Measures.Count * measureLen;
            return end > scoreEnd
                ? $"The music runs to bar {(end + measureLen - 1) / measureLen} but the score has {score.Measures.Count} bars."
                : null;
        }

        /// <summary>
        /// Ruling D560 (2026-12-04, his "1": he chooses the staff for each generated voice):
        /// write one voice into a staff the score already has, over [<paramref name="start"/>,
        /// <paramref name="end"/>) only. Everything the staff held there goes (the Apply box
        /// asked him first when notes stood there): a rest is laid over the stretch and the
        /// bar's own rule takes out what it covers, trimming a note, rest or undefined stretch
        /// that crosses either end so that its part outside stays as it was; then the voice's
        /// notes (absolute times) are placed and the time they leave inside the stretch stays
        /// rest. Nothing outside the stretch changes but a tie that pointed into it, which is
        /// taken off (it would tie to nothing). Requires <see cref="WritingProblem"/> null.
        /// </summary>
        public static void WriteOverSpan(
            Composition score, int channel, IReadOnlyList<VoiceEvent> events,
            ulong start, ulong end, int velocity = 80)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (events is null) throw new ArgumentNullException(nameof(events));
            if (WritingProblem(score, end) is { } problem) throw new InvalidOperationException(problem);
            if (end <= start) return;
            ulong measureLen = score.Measures[0].Duration;
            foreach (var measure in score.Measures)
            {
                ulong from = Math.Max(start, measure.StartTime);
                ulong to = Math.Min(end, measure.StartTime + measure.Duration);
                if (to <= from) continue;
                var bar = measure.GetChannelBar(channel);
                if (bar is null) continue;
                AddRest(score, bar, measure, channel, from - measure.StartTime, to - from);
            }
            var inside = events
                .Where(e => (ulong)Math.Max(0L, e.StartChronons) >= start && (ulong)Math.Max(0L, e.StartChronons) < end)
                .ToList();
            PlaceVoice(score, inside, channel, velocity, measureLen, new List<ZyNote>());
            UntieAtTheEdges(score, channel, start, end);
        }

        /// <summary>
        /// D560: after <see cref="WriteOverSpan"/>, the ties of the staff's notes OUTSIDE the
        /// stretch are made to agree with what is left. A note tied on to the right with no
        /// note of its pitch outside the stretch starting where it ends (its continuation was
        /// inside and is gone) is untied there, and so on the left. A note trimmed at an edge
        /// of the stretch kept no tie of its own (the bar's trimming makes a fresh note); where
        /// its neighbour outside is still tied to it, its tie on that side is put back. The
        /// generated notes inside the stretch are never tied to his. Only the bars touching
        /// the stretch and their neighbours are looked at.
        /// </summary>
        private static void UntieAtTheEdges(Composition score, int channel, ulong start, ulong end)
        {
            var touching = score.Measures
                .Where(m => m.StartTime + m.Duration >= start && m.StartTime <= end)
                .Select(m => m.MeasureNumber)
                .ToList();
            if (touching.Count == 0) return;
            int first = touching.Min(), last = touching.Max();
            List<(ZyNote Note, ulong From, ulong To, int Bar)> NotesOutside(int from, int to) => score.Measures
                .Where(m => m.MeasureNumber >= from && m.MeasureNumber <= to)
                .SelectMany(m => m.GetChannelBar(channel) is { } bar
                    ? bar.Events.OfType<ZyNote>().Select(n => (Note: n, From: m.StartTime + n.StartTime,
                        To: m.StartTime + n.StartTime + (n.MetricChronons ?? 0UL), Bar: m.MeasureNumber))
                    : Enumerable.Empty<(ZyNote Note, ulong From, ulong To, int Bar)>())
                .Where(x => x.From < start || x.From >= end)
                .ToList();
            var pool = NotesOutside(first - 2, last + 2);
            foreach (var (note, from, to, bar) in pool.Where(x => x.Bar >= first - 1 && x.Bar <= last + 1).ToList())
            {
                if ((note.Tie & TieFlags.Right) != 0)
                {
                    var next = pool.FirstOrDefault(o => o.From == to && o.Note.MidiNoteNum == note.MidiNoteNum).Note;
                    if (next is null) note.Tie &= ~TieFlags.Right;
                    else next.Tie |= TieFlags.Left;
                }
                if ((note.Tie & TieFlags.Left) != 0)
                {
                    var before = pool.FirstOrDefault(o => o.To == from && o.Note.MidiNoteNum == note.MidiNoteNum).Note;
                    if (before is null) note.Tie &= ~TieFlags.Left;
                    else before.Tie |= TieFlags.Right;
                }
            }
        }

        /// <summary>
        /// C126 sixth amendment (2026-11-11): the user changed standing notes of the span in
        /// the amanuensis's working piece; the change is carried into his score. On
        /// <paramref name="channel"/> every note and rest starting inside
        /// [<paramref name="rangeStart"/>, <paramref name="rangeEnd"/>) is removed, the
        /// <paramref name="events"/> (absolute times, those starting in the range) are placed,
        /// and the gaps are filled with rests. Requires bars of one length.
        /// </summary>
        public static void ReplaceRange(
            Composition score, int channel, IReadOnlyList<VoiceEvent> events,
            ulong rangeStart, ulong rangeEnd, int velocity = 90)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (score.Measures.Count == 0) return;
            ulong measureLen = score.Measures[0].Duration;
            if (measureLen == 0 || score.Measures.Any(m => m.Duration != measureLen))
                throw new InvalidOperationException("The score's bars are not all of one length; the changed notes were not carried into it.");
            foreach (var measure in score.Measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar is null) continue;
                foreach (var e in bar.Events
                             .Where(e => e is ZyNote or ZyRest)
                             .Where(e => measure.StartTime + e.StartTime >= rangeStart
                                         && measure.StartTime + e.StartTime < rangeEnd)
                             .ToList())
                    bar.RemoveEvent(e);
            }
            var inRange = events
                .Where(e => (ulong)e.StartChronons >= rangeStart && (ulong)e.StartChronons < rangeEnd)
                .ToList();
            PlaceVoice(score, inRange, channel, velocity, measureLen, new List<ZyNote>());
            FillRests(score, channel, measureLen);
        }

        /// <summary>
        /// C126 seventh amendment (2026-11-11): the stretches of <paramref name="channel"/>
        /// inside [<paramref name="start"/>, <paramref name="end"/>) that hold only ARTIFACTS
        /// (undefined time: neither note nor rest), neighbouring ones joined, in order.
        /// </summary>
        public static IReadOnlyList<(ulong Start, ulong End)> ArtifactGaps(
            Composition score, int channel, ulong start, ulong end)
        {
            var gaps = new List<(ulong Start, ulong End)>();
            foreach (var measure in score.Measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar is null) continue;
                foreach (var a in bar.Events.OfType<ZyArtifact>().OrderBy(e => e.StartTime))
                {
                    ulong from = Math.Max(start, measure.StartTime + a.StartTime);
                    ulong to = Math.Min(end, measure.StartTime + a.StartTime + (a.MetricChronons ?? 0UL));
                    if (to <= from) continue;
                    if (gaps.Count > 0 && gaps[^1].End == from) gaps[^1] = (gaps[^1].Start, to);
                    else gaps.Add((from, to));
                }
            }
            return gaps;
        }

        /// <summary>
        /// C126 seventh amendment: fill the artifacts of <paramref name="channel"/> inside
        /// [<paramref name="start"/>, <paramref name="end"/>): each of <paramref name="events"/>
        /// (absolute times) lying wholly inside one artifact gap is placed there as a note;
        /// whatever artifact remains in the range becomes a rest. Notes and rests already
        /// standing are not touched. Returns the events placed.
        /// </summary>
        public static IReadOnlyList<VoiceEvent> FillArtifacts(
            Composition score, int channel, IReadOnlyList<VoiceEvent> events,
            ulong start, ulong end, int velocity = 80)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            var placed = new List<VoiceEvent>();
            if (score.Measures.Count == 0) return placed;
            ulong measureLen = score.Measures[0].Duration;
            if (measureLen == 0 || score.Measures.Any(m => m.Duration != measureLen)) return placed;
            var gaps = ArtifactGaps(score, channel, start, end);
            if (gaps.Count == 0) return placed;
            placed = events
                .Where(e => gaps.Any(g => (ulong)e.StartChronons >= g.Start
                                          && (ulong)(e.StartChronons + e.LengthChronons) <= g.End))
                .ToList();
            if (placed.Count > 0)
                PlaceVoice(score, placed, channel, velocity, measureLen, new List<ZyNote>());
            foreach (var measure in score.Measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar is null) continue;
                foreach (var a in bar.Events.OfType<ZyArtifact>().ToList())
                {
                    ulong from = Math.Max(start, measure.StartTime + a.StartTime);
                    ulong to = Math.Min(end, measure.StartTime + a.StartTime + (a.MetricChronons ?? 0UL));
                    if (to > from)
                        AddRest(score, bar, measure, channel, from - measure.StartTime, to - from);
                }
            }
            return placed;
        }

        /// <summary>
        /// C12 fourth amendment (2026-11-13): the stretches of <paramref name="channel"/> left
        /// empty for the user are marked as ARTIFACTS (undefined time). Every rest of the
        /// channel that overlaps a stretch is replaced: the part inside the stretch by an
        /// artifact, any part outside it by a rest. Notes are not touched. Returns how many
        /// artifacts were written.
        /// </summary>
        public static int MarkEmptyStretches(
            Composition score, int channel, IReadOnlyList<(long Start, long End)> stretches)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            int marked = 0;
            if (stretches is null || stretches.Count == 0) return marked;
            foreach (var measure in score.Measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar is null) continue;
                foreach (var rest in bar.Events.OfType<ZyRest>().ToList())
                {
                    ulong restStart = measure.StartTime + rest.StartTime;
                    ulong restEnd = restStart + (rest.MetricChronons ?? 0UL);
                    var inside = stretches
                        .Select(s => (From: Math.Max(restStart, (ulong)Math.Max(0L, s.Start)),
                                      To: Math.Min(restEnd, (ulong)Math.Max(0L, s.End))))
                        .Where(x => x.To > x.From)
                        .OrderBy(x => x.From)
                        .ToList();
                    if (inside.Count == 0) continue;
                    bar.RemoveEvent(rest);
                    ulong at = restStart;
                    foreach (var (from, to) in inside)
                    {
                        if (from > at) AddRest(score, bar, measure, channel, at - measure.StartTime, from - at);
                        bar.AddEvent(new ZyArtifact(from - measure.StartTime, to - from, channel)
                        {
                            MeasureNumber = measure.MeasureNumber,
                            AbsoluteStartTime = from,
                        }, score);
                        marked++;
                        at = to;
                    }
                    if (restEnd > at) AddRest(score, bar, measure, channel, at - measure.StartTime, restEnd - at);
                }
            }
            return marked;
        }

        private static void PlaceVoice(
            Composition composition,
            IReadOnlyList<VoiceEvent> voice,
            int channelIndex,
            int velocity,
            ulong measureLen,
            List<ZyNote> playback)
        {
            foreach (var ev in voice)
            {
                ulong absStart = (ulong)Math.Max(0L, ev.StartChronons);
                ulong totalLen = (ulong)Math.Max(1L, ev.LengthChronons);

                // ISS-105: a free-metric extension value (quarter+16th, eighth+32nd,
                // …) is notationally TWO distinct notes — a struck base TIED to its
                // sustaining tail (the tie suppresses the re-attack; one event to the
                // ear). The engine's VoiceEvent carries the merged single event (the
                // adapter fuses tied chains on read), so the notation-legal pair is
                // re-derived HERE, where the composition's notes are minted. Each
                // piece then splits at barlines as usual, its value tie composed with
                // the barline ties (first segment inherits the piece's Left, last its
                // Right).
                (ulong Start, ulong Len, TieFlags Outer, bool IsExt)[] pieces =
                    SchematicSurfaceEmitter.TrySplitExtensionValue(totalLen, out ulong baseDur, out ulong extDur)
                        ? new[]
                          {
                              (absStart, baseDur, TieFlags.Right, true),
                              (absStart + baseDur, extDur, TieFlags.Left, true),
                          }
                        : new[] { (absStart, totalLen, TieFlags.None, false) };

                foreach (var piece in pieces)
                {
                    ulong remaining = piece.Len;
                    ulong cursor = piece.Start;
                    bool firstSegment = true;

                    while (remaining > 0)
                    {
                        int measureIndex = (int)(cursor / measureLen);          // 0-based
                        ulong measureStart = (ulong)measureIndex * measureLen;
                        ulong measureEnd = measureStart + measureLen;
                        ulong segLen = Math.Min(remaining, measureEnd - cursor);
                        bool lastSegment = segLen == remaining;

                        var measure = composition.GetMeasure(measureIndex + 1); // 1-based
                        var bar = measure?.GetChannelBar(channelIndex);
                        if (bar is null)
                            break; // no measure/bar (shouldn't happen — we sized the grid) — stop this note

                        var tie = (firstSegment, lastSegment) switch
                        {
                            (true, true) => TieFlags.None,   // fits in one measure
                            (true, false) => TieFlags.Right, // opens a tie chain
                            (false, true) => TieFlags.Left,  // closes it
                            _ => TieFlags.Both,              // middle segment
                        };
                        // Compose the piece's outer (extension-value) tie onto the
                        // barline ties: base→tail junction stays tied wherever the
                        // barlines fall.
                        if (firstSegment) tie |= piece.Outer & TieFlags.Left;
                        if (lastSegment) tie |= piece.Outer & TieFlags.Right;

                        var note = new ZyNote(
                            startTime: cursor - measureStart, // bar-relative
                            duration: segLen,
                            pitch: ev.Pitch,
                            velocity: velocity,
                            channel: channelIndex,
                            sourceKind: EventSourceKind.Generated)
                        {
                            AbsoluteStartTime = cursor,
                            MetricChronons = segLen,
                            MeasureNumber = measureIndex + 1,
                            IsExtensionValue = piece.IsExt,
                            // D124: the engine's decision-time role and
                            // provenance ride every segment of the note (a
                            // barline split is one note to the ear; each
                            // segment carries the identity). C50: the full
                            // annotation record rides the same way.
                            Role = ev.Role,
                            Provenance = ev.Provenance,
                            Annotation = ev.Annotation,
                        };
                        // Every barline-split segment carries its tie, or it re-strikes in
                        // playback (the drone repercussed once per measure; user report
                        // 2026-07-08). Since 2026-11-05 the tie is two marks on the note.
                        note.Tie = tie;

                        bar.AddEvent(note, composition);
                        playback.Add(note);

                        cursor += segLen;
                        remaining -= segLen;
                        firstSegment = false;
                    }
                }
            }
        }

        /// <summary>
        /// After notes are placed, walk each measure on <paramref name="channelIndex"/>
        /// chronologically and insert a <see cref="ZyRest"/> in every gap (before the
        /// first note, between notes, and after the last note to the barline). An empty
        /// measure gets one full-measure rest. Ensures no undefined time in any bar.
        /// </summary>
        private static void FillRests(Composition composition, int channelIndex, ulong measureLen)
        {
            foreach (var measure in composition.Measures)
            {
                var bar = measure.GetChannelBar(channelIndex);
                if (bar is null) continue;

                // Snapshot existing notes (bar-relative), sorted; we add rests into the gaps.
                // An ARTIFACT is a gap, not an occupant (his order 2026-11-07: "these
                // processes should never leave an artifact"): since D265 every new bar
                // starts as one whole-bar artifact, the placed notes carve it, and the
                // pieces left over had been read here as filled, so no generated piece
                // carried a single rest. A rest added over an artifact replaces it (the
                // bar's temporal-exclusivity rule).
                var occupied = bar.Events
                    .Where(e => e is not ZyArtifact && (e.MetricChronons ?? 0UL) > 0UL)
                    .OrderBy(e => e.StartTime)
                    .Select(e => (Start: e.StartTime, End: e.StartTime + (e.MetricChronons ?? 0UL)))
                    .ToList();

                ulong cursor = 0;
                foreach (var (start, end) in occupied)
                {
                    if (start > cursor)
                        AddRest(composition, bar, measure, channelIndex, relStart: cursor, len: start - cursor);
                    if (end > cursor) cursor = end;
                }
                if (cursor < measure.Duration)
                    AddRest(composition, bar, measure, channelIndex, relStart: cursor, len: measure.Duration - cursor);
            }
        }

        private static void AddRest(
            Composition composition, ChannelBar bar, Measure measure, int channelIndex,
            ulong relStart, ulong len)
        {
            if (len == 0) return;
            var rest = new ZyRest
            {
                StartTime = relStart,
                MetricChronons = len,
                Channel = channelIndex,
                MeasureNumber = measure.MeasureNumber,
                AbsoluteStartTime = measure.StartTime + relStart,
                SourceKind = EventSourceKind.Generated,
            };
            // The composition backreference must ride along (2026-08-16): without
            // it NextEvent()/PreviousEvent() return null AT the rest, so the
            // Event Data dialog's Left/Right cursor froze on the first rest it
            // reached. Notes already passed it (line ~339); rests did not.
            bar.AddEvent(rest, composition);
        }
    }
}

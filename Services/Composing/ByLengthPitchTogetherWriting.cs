using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// The ByLengthPitchTogether writing technique (ruling C154, 2026-11-23, his "yes, carry the test
    /// program's writing into the app"): the melody-as-source writing of the test program
    /// (<c>SilentFrameProbe</c>, 2026-11-14 to 2026-11-22), carried into the app as the second
    /// writing technique of ruling C122. What it does, in the order it does it:
    /// <list type="number">
    /// <item>The given melody (the one the request gives, else a chant commissioned in the
    /// mode asked for) keeps its rhythm as written; its shortest note is read as a crotchet
    /// and its repeated notes are joined.</item>
    /// <item>The piece's plan is CUT FROM THAT MELODY (<see cref="ChantLedPlanBuilder.BuildBars"/>):
    /// its sections are the melody's own, each a point of imitation whose soggetto is the
    /// section's first notes and whose cadence falls on the melody's note at the section's
    /// close. The plan's line is an even line of whole bars.</item>
    /// <item>THE MELODY IS NOT HEARD: it is the source of the soggetti and of the plan only,
    /// it judges no voice, and it is no voice of the finished piece.</item>
    /// <item>The voices are written in the first technique's order (the top voice whole, the
    /// bottom voice whole, then the inner voices together). In the freely written bars each
    /// note takes its LENGTH AND ITS PITCH TOGETHER, the lengths at Palestrina's rates by
    /// place in the bar and by voice; the other bars take Palestrina's bar rhythms.</item>
    /// <item>The settings are the mode's own (<see cref="ByLengthPitchTogetherWritingSettings.For"/>).</item>
    /// </list>
    /// <para>OVER A SPAN OF A SCORE (ruling C168, 2026-12-04, his "apply an agent to a span that
    /// has a melody"): the melody standing in the span is the given melody. There it SOUNDS,
    /// as every note standing in a span does (C126 third amendment): the plan and the
    /// soggetti are cut from it as above, and every generated voice is judged against it and
    /// against the notes on the span's other staves. The passage is scouted first (C165) and
    /// nothing standing in it is changed.</para>
    /// <para>HOW THE SETTINGS REACH THE COMPOSER (the session's choice, named in C154): the
    /// composer and the search read most of these values through the per-thread switches the
    /// fit was made with, which still carry their test names (<c>Probe…</c>).
    /// <see cref="PutInForce"/> sets them from the settings for one composition on the thread
    /// that composes it and puts every one back when the composition ends, so nothing of the
    /// technique outlasts the piece or reaches another thread. Five values whose switches are
    /// not per thread are read from <see cref="InForce"/> where the composer needs them.
    /// Moving each switch into the search's own settings is a later change that moves no
    /// note.</para>
    /// </summary>
    public static class ByLengthPitchTogetherWriting
    {
        [ThreadStatic] private static ByLengthPitchTogetherWritingSettings? _inForce;

        /// <summary>The settings of the piece this thread is composing under the technique;
        /// null while it composes under the first technique or nothing.</summary>
        internal static ByLengthPitchTogetherWritingSettings? InForce => _inForce;

        [ThreadStatic] private static IReadOnlyList<VoiceEvent>? _soundingChant;

        /// <summary>Ruling C159 (2026-11-29, an experiment on the style value "Chant sounds
        /// under note by note", off as shipped): the melody as the technique reads it, where it
        /// SOUNDS in the place of the voice the technique writes in the chant's register; null
        /// where the melody is not heard (C154) or nothing is composed under the technique.
        /// Set for one composition on the thread that composes it, like <see cref="InForce"/>.</summary>
        internal static IReadOnlyList<VoiceEvent>? SoundingChant => _soundingChant;

        [ThreadStatic] private static IReadOnlyList<long>? _soundingGivenAttacks;

        /// <summary>Ruling C169 (2026-12-04, an experiment on the style value "Chordal blocks
        /// placed by the sounding melody"): the moments, in the search's time, at which the
        /// given notes that SOUND with the piece are struck: every note of the melody as it
        /// stands (also the notes between the search's beats, which the search does not
        /// hear, and each of a run of repeated notes, which the search hears as one), and
        /// every note on the span's other staves. Null where no melody sounds or nothing is
        /// composed under the technique. Set for one composition on the thread that composes
        /// it, like <see cref="SoundingChant"/>.</summary>
        internal static IReadOnlyList<long>? SoundingGivenAttacks => _soundingGivenAttacks;

        [ThreadStatic] private static IReadOnlyList<PhraseOpeningInLongEvenNotes>? _blockOpenings;

        /// <summary>Ruling C169 first amendment (2026-12-05): the phrases the melody opens in
        /// long even notes at which the user chose a chordal block in the place of the point of
        /// imitation (the request's <see cref="CounterpointRequest.ChordalBlockOpenings"/>, found
        /// again from the same reading). Null where none was chosen or nothing is composed under
        /// the technique. Set for one composition on the thread that composes it, like
        /// <see cref="SoundingGivenAttacks"/>.</summary>
        internal static IReadOnlyList<PhraseOpeningInLongEvenNotes>? BlockOpenings => _blockOpenings;

        /// <summary>
        /// Ruling C169 first amendment (2026-12-05): the phrases the melody standing in the span
        /// of a score opens in long even notes (<see cref="PhraseOpeningsInLongEvenNotes"/>), read
        /// exactly as the technique reads the request when it deploys, each with the time its
        /// melody's first note and the block's first measure stand at on the page, counted from
        /// the span's start. Empty where the request's agent does not use the technique, the
        /// melody does not stand in the score, or the melody cannot be read.
        /// </summary>
        public static IReadOnlyList<(PhraseOpeningInLongEvenNotes Opening, long MelodyOnThePage, long BlockOnThePage)>
            PhraseOpeningsOf(CounterpointRequest request)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            if (!IsAskedFor(request) || !request.GivenMelodyStandsInTheScore || request.GivenMelody is not { } melody)
                return Array.Empty<(PhraseOpeningInLongEvenNotes, long, long)>();
            var standing = request.StandingMaterial is { Count: > 0 } ? request.StandingMaterial : null;
            var reading = ReadForTheSearch(request, melody, overASpan: true, standing);
            if (reading.Failure is not null) return Array.Empty<(PhraseOpeningInLongEvenNotes, long, long)>();
            long Page(long search) => reading.PageMap?.ToPage(search * reading.LengthenedBy) ?? search * reading.LengthenedBy;
            return OpeningsOf(reading, SoggettoTonesOf(request, reading.Settings), aMelodyInTheScore: true, VoicesComeInAt(request, reading)).Select(o => (o, Page(o.MelodyStart), Page(o.BlockStart))).ToList();
        }

        /// <summary>Ruling C224 stage 2: the moments, in the search's time and in order, at which a
        /// voice that rests set by the user held silent comes in again; null where there is none.
        /// A section of the plan begins at each (<see cref="ChantLedPlanBuilder.SectionsAlsoBeginAt"/>).
        /// (Where a voice LEAVES no section begins: tried 2027-01-01, it cut sections of four
        /// measures, too short for any entry; a voice leaves inside a section as it does for a
        /// rest of the plan's own.)</summary>
        private static IReadOnlyList<long>? VoicesComeInAt(CounterpointRequest request, SearchReading reading)
        {
            if (request.VoicesSilent is not { Count: > 0 } silent) return null;
            long ToSearch(long page) => (reading.NewRoute && reading.PageMap is not null ? reading.PageMap.ToSearch(page) : page) / reading.LengthenedBy;
            long end = ToSearch((long)(request.Span?.Duration ?? 0UL));
            var moments = silent.Select(s => ToSearch(s.End)).Where(t => t > 0 && (end <= 0 || t < end)).Distinct().OrderBy(t => t).ToList();
            return moments.Count > 0 ? moments : null;
        }

        /// <summary>C169 first amendment: the openings in long even notes of a reading, with the
        /// mode and the plan's line the composer itself reads from the reading's melody.</summary>
        private static IReadOnlyList<PhraseOpeningInLongEvenNotes> OpeningsOf(SearchReading reading, ChantLedPlanBuilder.SoggettoLengths soggettoTones, bool aMelodyInTheScore,
            IReadOnlyList<long>? voicesComeInAt = null)
        {
            var fallback = new ModeContext(
                Finalis: reading.Source.FinalisMidi ?? 0,
                PitchClasses: System.Collections.Immutable.ImmutableArray<int>.Empty,
                AllowFicta: true);
            var context = CounterpointAssetAdapter.ReadModeContext(reading.Source, fallback);
            var heard = MultiVoiceComposer.ReadCfEvents(reading.Source);
            // C194: the plan cut as the composer cuts it, the melody and what follows it apart.
            var secondPartBefore = ChantLedPlanBuilder.SecondPartFrom;
            ChantLedPlanBuilder.SecondPartFrom = reading.SecondPartFrom;
            var sectionStartsBefore = ChantLedPlanBuilder.SectionsAlsoBeginAt;
            ChantLedPlanBuilder.SectionsAlsoBeginAt = voicesComeInAt;
            try
            {
                return PhraseOpeningsInLongEvenNotes.Find(heard, reading.Struck, reading.StruckAt, context,
                    reading.Settings.StrictCadenceTest, soggettoTones, reading.Settings.FullStopAtSectionEndShare, reading.Settings.SectionLengthsAround(aMelodyInTheScore));
            }
            finally
            {
                ChantLedPlanBuilder.SecondPartFrom = secondPartBefore;
                ChantLedPlanBuilder.SectionsAlsoBeginAt = sectionStartsBefore;
            }
        }

        /// <summary>Ruling C208 and its first amendment: how many notes each section's soggetto has
        /// under the request's agent and the technique's values.</summary>
        private static ChantLedPlanBuilder.SoggettoLengths SoggettoTonesOf(CounterpointRequest request, ByLengthPitchTogetherWritingSettings settings)
            => settings.SoggettoLengthsUnder((request.Agent.PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault).Imitation);

        [ThreadStatic] private static int _writtenVoicesLengthenedBy;

        /// <summary>The largest amount the style value "Written voices lengthened by under note
        /// by note" is read at; a larger value is read as this.</summary>
        internal const int LargestLengthening = 8;

        /// <summary>Ruling C164 (2026-12-01, an experiment on the style value "Written voices
        /// lengthened by under note by note", 1 as shipped): the piece as it stands on the page.
        /// While a piece is composed with that value at 2 or more, the search hears the melody
        /// at that fraction of its lengths and writes the technique's own lengths against it;
        /// here every note of the finished piece is multiplied back by the same amount, so the
        /// melody stands at its own lengths and each written note is that many times as long.
        /// At 1, and outside such a composition, the piece is returned as it is.</summary>
        internal static MultiVoicePiece AtTheMelodysOwnLengths(MultiVoicePiece piece)
            => OnThePage(MultipliedBy(piece, _writtenVoicesLengthenedBy));

        // ── Ruling C165 (2026-12-02/03): the agent scouts the passage before it runs. ──

        /// <summary>C165 sixth amendment: the least number of given notes a stretch needs for
        /// a limit of its own. NOT DECIDED: he chooses between 12, 16 and 24 by ear, from the
        /// temporary drop-down list of the Counterpoint Agent Studio window, which sets this.
        /// Not saved with anything; one value for the whole program while it runs.</summary>
        public static int LeastGivenNotesOfAStretch { get; set; } = 16;

        /// <summary>C165 seventh to ninth amendments: how a rest of a whole note's equivalent
        /// or longer in a given melody is put to the user. Null where no one can be asked (a
        /// test program, or no window): the melody then sounds through. Called on the thread
        /// that composes; the window that sets it shows its dialog on its own thread.</summary>
        public static Func<GivenMelodyRest, GivenMelodyRestAnswer>? AskAboutRest { get; set; }

        /// <summary>Test program only: true = the passage is not scouted and the melody is read
        /// as before 2026-12-03 (its shortest note a crotchet, the whole melody lengthened).
        /// Set once for a run; false in the app.</summary>
        internal static bool ProbeScoutingOff;

        [ThreadStatic] private static PassageTimeMap? _pageMap;
        [ThreadStatic] private static IReadOnlyList<VoiceEvent>? _givenOnThePage;
        [ThreadStatic] private static PassageScouting? _lastScouting;

        /// <summary>Test program only: what the scouting pass found for the piece this thread
        /// composed last under the technique; null where the passage was not scouted.</summary>
        internal static PassageScouting? LastScouting => _lastScouting;

        /// <summary>A time of the search as it stands on the page: multiplied by C164's amount,
        /// then carried through the passage's time map where the scouting pass made one.</summary>
        internal static long OnThePage(long searchChronons)
        {
            long lengthened = checked(searchChronons * WrittenVoicesLengthenedBy);
            return _pageMap is { } map ? map.ToPage(lengthened) : lengthened;
        }

        /// <summary>C165: the piece as it stands on the page where the scouting pass sent the
        /// melody down the new route. Every generated note is carried through the passage's
        /// time map (so in a stretch whose limit is a quaver it is half as long as the search
        /// made it), and where the melody sounds, the melody's own notes stand as they were
        /// given, every one of them, in the place of what the search heard. The piece itself
        /// where the passage went on as before.</summary>
        private static MultiVoicePiece OnThePage(MultiVoicePiece piece)
        {
            if (_givenOnThePage is not { } given) return piece;
            var map = _pageMap;
            VoiceEvent Placed(VoiceEvent e)
            {
                if (map is null) return e;
                long start = map.ToPage(e.StartChronons);
                return e with { StartChronons = start, LengthChronons = Math.Max(1, map.ToPage(e.StartChronons + e.LengthChronons) - start) };
            }
            if (map is not null && piece.StructureTree is not null)
            {
                // A node's offset is counted from its parent's start: carry the absolute times.
                var pending = new Stack<(DeepStructureNode Node, long ParentSearch, long ParentPage)>();
                pending.Push((piece.StructureTree, 0, 0));
                while (pending.Count > 0)
                {
                    var (node, parentSearch, parentPage) = pending.Pop();
                    long startSearch = parentSearch + (long)node.Offset;
                    long startPage = map.ToPage(startSearch);
                    long endPage = map.ToPage(startSearch + (long)node.Length);
                    node.Offset = (ulong)Math.Max(0, startPage - parentPage);
                    node.Length = (ulong)Math.Max(0, endPage - startPage);
                    MoveThePlansTimes(node, t => (ulong)Math.Max(0, map.ToPage((long)t)));
                    foreach (var child in node.Children) pending.Push((child, startSearch, startPage));
                }
            }
            return piece with
            {
                CantusFirmus = _soundingChant is not null ? given : piece.CantusFirmus.Select(Placed).ToList(),
                Voices = piece.Voices.Select(v => v with
                {
                    Events = v.Events.Select(Placed).ToList(),
                    Phrases = v.Phrases.Select(p => (IReadOnlyList<VoiceEvent>)p.Select(Placed).ToList()).ToList(),
                }).ToList(),
                WrittenUntilChronons = piece.WrittenUntilChronons is long until && map is not null ? map.ToPage(until) : piece.WrittenUntilChronons,
            };
        }

        /// <summary>The times recorded on a node of the tree (the plan's sections, a phrase's
        /// entry) moved with the node, so that its contents say where the section and the entry
        /// stand on the page (D597).</summary>
        private static void MoveThePlansTimes(DeepStructureNode node, Func<ulong, ulong> toPage)
        {
            foreach (var section in node.PlanSections ?? new List<PlanSectionRecord>())
            {
                ulong start = toPage(section.Start), end = toPage(section.Start + section.Length);
                section.Start = start;
                section.Length = end - start;
                // The Cantus's notes go back to the lengths they have on the page.
                foreach (var note in section.SoggettoPhrase?.Notes ?? new List<CantusNoteRecord>())
                {
                    ulong from = toPage(note.Start), to = toPage(note.Start + note.Length);
                    note.Start = from;
                    note.Length = to - from;
                }
            }
            if (node.PhraseRecord is { EntryStart: ulong entry } record) record.EntryStart = toPage(entry);
        }

        /// <summary>The melody as the search hears it where the written voices are lengthened
        /// by <paramref name="times"/>: every start and length divided by it. Null where a
        /// start or a length cannot be divided.</summary>
        internal static IReadOnlyList<VoiceEvent>? DividedBy(IReadOnlyList<VoiceEvent> melody, int times)
        {
            if (times <= 1) return melody;
            if (melody.Any(e => e.StartChronons % times != 0 || e.LengthChronons % times != 0)) return null;
            return melody.Select(e => e with
            {
                StartChronons = e.StartChronons / times,
                LengthChronons = e.LengthChronons / times,
            }).ToList();
        }

        /// <summary>The piece with every start and length, and its structure tree's, multiplied
        /// by <paramref name="times"/>; the piece itself at 1 or less.</summary>
        internal static MultiVoicePiece MultipliedBy(MultiVoicePiece piece, int times)
        {
            if (times <= 1) return piece;
            VoiceEvent Long(VoiceEvent e) => e with
            {
                StartChronons = checked(e.StartChronons * times),
                LengthChronons = checked(e.LengthChronons * times),
            };
            var pending = new Stack<DeepStructureNode>();
            if (piece.StructureTree is not null) pending.Push(piece.StructureTree);
            while (pending.Count > 0)
            {
                var node = pending.Pop();
                node.Offset = checked(node.Offset * (ulong)times);
                node.Length = checked(node.Length * (ulong)times);
                MoveThePlansTimes(node, t => checked(t * (ulong)times));
                foreach (var child in node.Children) pending.Push(child);
            }
            return piece with
            {
                CantusFirmus = piece.CantusFirmus.Select(Long).ToList(),
                Voices = piece.Voices.Select(v => v with
                {
                    Events = v.Events.Select(Long).ToList(),
                    Phrases = v.Phrases.Select(p => (IReadOnlyList<VoiceEvent>)p.Select(Long).ToList()).ToList(),
                }).ToList(),
                WrittenUntilChronons = piece.WrittenUntilChronons is long until ? checked(until * times) : null,
            };
        }

        /// <summary>The amount by which a time of the search is multiplied to stand on the
        /// page (see <see cref="AtTheMelodysOwnLengths"/>); 1 outside such a composition.</summary>
        internal static int WrittenVoicesLengthenedBy => Math.Max(1, _writtenVoicesLengthenedBy);

        /// <summary>Test program only (C159's measurement): true = the chant-passing rule is not
        /// put in force where the chant sounds. Set once for a run; false in the app.</summary>
        internal static bool ProbeSoundingChantPassingRuleOff;

        /// <summary>Whether the request's agent asks for this technique.</summary>
        public static bool IsAskedFor(CounterpointRequest request)
            => (request.Agent.PlanInForce ?? CounterpointPlanSettings.Values.PracticeDefault).WritingTechnique
                == WritingTechnique.ByLengthPitchTogether;

        /// <summary>What is said to a request that carries a span or standing material and does
        /// not say that its given melody stands in the score (ruling C168: over a span of a
        /// score the technique writes against the melody standing there, and
        /// <see cref="CounterpointAgentApplication.Prepare"/> builds that request).</summary>
        public const string SpanWithoutAStandingMelody =
            "The writing technique 'By length pitch together' writes over a span of a score only against a melody "
            + "standing in that span. This request names a span and no such melody. Nothing was written.";

        /// <summary>
        /// Ruling C168: the scouting pass (C165) over the given melody and, over a span of a
        /// score, the notes standing on the span's other staves, each of them a given melody
        /// of the passage (C165 fourth and fifth amendments). The given melody is the first.
        /// </summary>
        internal static PassageScouting ScoutThePassage(
            MelodyAsset melody, IReadOnlyList<VoiceEvent> asGiven, IReadOnlyList<FixedVoiceSpec>? standing,
            Func<GivenMelodyRest, GivenMelodyRestAnswer>? ask)
        {
            var given = new List<GivenMelodyOfThePassage>
            {
                new(melody.ResourceNameId ?? "Melody", asGiven.Select(e => (e.StartChronons, e.LengthChronons)).ToList()),
            };
            if (standing is not null)
                given.AddRange(standing.Where(s => s.Events.Count > 0).Select(s => new GivenMelodyOfThePassage(
                    s.Name, s.Events.Select(e => (e.StartChronons, e.LengthChronons)).ToList())));
            return PassageScout.Scout(given, GivenExtent(melody, asGiven), LeastGivenNotesOfAStretch, ask);
        }

        private static long GivenExtent(MelodyAsset melody, IReadOnlyList<VoiceEvent> asGiven)
            => Math.Max((long)melody.TotalChronons, asGiven.Max(e => e.StartChronons + e.LengthChronons));

        /// <summary>MEASUREMENT SWITCH, normally false: the measures of a span after the melody's
        /// last note are left empty, as before ruling C194.</summary>
        [ThreadStatic] internal static bool ProbeMeasuresAfterTheMelodyLeftEmpty;

        /// <summary>MEASUREMENT SWITCH, normally false: over a span of a score an entry states its
        /// soggetto in a rhythm drawn from the table of half and whole notes, as before ruling C194's
        /// second part, not in the melody's own note lengths.</summary>
        [ThreadStatic] internal static bool ProbeSoggettiNotInTheMelodysRhythm;

        /// <summary>MEASUREMENT SWITCH, normally false: the bars before a given melody are written as
        /// before ruling C195 (two entries in the melody's own rhythm, a voice singing freely from the
        /// first bar), not as an opening.</summary>
        internal static bool ProbeOpeningBeforeTheMelodyAsBefore;

        /// <summary>MEASUREMENT SWITCH, normally false: a piece whose opening before the melody
        /// cannot be finished is lost, as before ruling C208; it is not composed again with a
        /// simpler opening.</summary>
        [ThreadStatic] internal static bool ProbeOpeningNotTriedAgain;

        /// <summary>MEASUREMENT SWITCH, normally false: where the program sets the soggetti's numbers of
        /// notes, the first section's soggetto is not shortened to give an opening before the melody room
        /// (as before ruling C222); with no room no opening is made.</summary>
        internal static bool ProbeFirstSoggettoNotShortenedForTheOpening;

        // Ruling C208: how the opening before a given melody is made in the composition this thread
        // runs, and whether the plan last made for it holds one.
        private enum OpeningWay { EveryVoiceStates, FirstVoiceAloneStates, NoOpening }
        [ThreadStatic] private static OpeningWay _openingWay;
        [ThreadStatic] private static bool _openingMade;

        [ThreadStatic] private static bool _soggettiInTheMelodysRhythm;
        // Ruling C222: the given melody stands in a span of a score (the sections' lengths for a longer soggetto are its own there).
        [ThreadStatic] private static bool _melodyStandsInTheScore;

        /// <summary>The fewest whole bars after the melody's last note for which the plan's line
        /// is carried on (ruling C194): fewer are left as they were.</summary>
        internal const int LeastBarsAfterTheMelody = 3;

        /// <summary>
        /// Ruling C194: the line the plan is cut from where the span runs on after the melody.
        /// The melody's notes as they stand, then, from the first bar line at or after its last
        /// note's end, the same notes again from the melody's beginning (each at its own place
        /// in the bar; from the beginning once more if there is room), as far as they end before
        /// the span's last whole bar; then one note on the mode's final, in the melody's
        /// register, to the span's last bar line. <paramref name="melody"/> itself where fewer
        /// than <see cref="LeastBarsAfterTheMelody"/> whole bars follow it.
        /// </summary>
        internal static IReadOnlyList<VoiceEvent> WithTheMeasuresAfter(
            IReadOnlyList<VoiceEvent> melody, long spanLength, int finalis)
        {
            long w = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            var notes = melody.OrderBy(e => e.StartChronons).ToList();
            if (notes.Count == 0) return melody;
            long melodyEnd = notes.Max(e => e.StartChronons + e.LengthChronons);
            long from = (melodyEnd + w - 1) / w * w;
            long to = spanLength / w * w;
            if (to - from < LeastBarsAfterTheMelody * w) return melody;
            long closeFrom = to - w;
            int final = finalis;
            while (final - notes[^1].Pitch > 6) final -= 12;
            while (notes[^1].Pitch - final > 6) final += 12;

            var line = new List<VoiceEvent>(notes);
            long firstBar = notes[0].StartChronons / w * w;
            long filledTo = from;
            bool room = true;
            while (room)
            {
                long shift = (filledTo + w - 1) / w * w - firstBar;
                int taken = 0;
                foreach (var n in notes)
                {
                    long start = n.StartChronons + shift;
                    if (start + n.LengthChronons > closeFrom) { room = false; break; }
                    line.Add(n with { StartChronons = start });
                    filledTo = start + n.LengthChronons;
                    taken++;
                }
                if (taken == 0) room = false;
            }
            line.Add(new VoiceEvent(filledTo, to - filledTo, final));
            return line;
        }

        /// <summary>
        /// Compose one piece under the technique. The request is the Audit's shape (a seed,
        /// the mode asked for, a melody given or a commissioner), or, by ruling C168, the
        /// score's: the melody standing in a span of a score, which sounds, with the notes on
        /// the span's other staves as standing material heard the same way. The result is the
        /// deployment's own, the piece assembled as any other.
        /// </summary>
        internal static CounterpointAgentDeployment.DeploymentResult Deploy(
            InMemoryBlackboard board, CounterpointRequest request)
        {
            // Ruling C168 (2026-12-04, his "apply an agent to a span that has a melody"): the
            // melody standing in the span is the given melody. It sounds, as every note
            // standing in a span does (C126 third amendment).
            bool overASpan = request.GivenMelodyStandsInTheScore;
            if (!overASpan && (request.Span is not null || request.StandingMaterial is { Count: > 0 }))
                return new CounterpointAgentDeployment.DeploymentResult(false, SpanWithoutAStandingMelody);
            if (overASpan && request.GivenMelody is null)
                return new CounterpointAgentDeployment.DeploymentResult(false,
                    "No channel holds a note in the span; the agent was given no melody.");
            var standing = overASpan && request.StandingMaterial is { Count: > 0 } ? request.StandingMaterial : null;

            // The melody: the one given, else a chant commissioned in exactly the mode asked for.
            MelodyAsset? melody = request.GivenMelody;
            bool commissioned = false;
            if (melody is null)
            {
                if (request.Commissioner is null)
                    return new CounterpointAgentDeployment.DeploymentResult(false,
                        "No melody was given to the agent and no commissioner can supply one.");
                melody = request.Commissioner.Commission(request.ModeContextOrDefault,
                    request.Mode?.Ambitus ?? ModeAmbitus.Authentic,
                    ContrapuntalCapabilities.ModalTwoVoice, request.Seed);
                commissioned = melody is not null;
                if (melody is null)
                    return new CounterpointAgentDeployment.DeploymentResult(false,
                        "No cantus firmus could be commissioned — the commissioner supplied none (its reason is in the Inspector under CantusFirmus).");
            }
            if (melody.BarKind == Generators.GregorianChant.SurfaceBarKind.Ametric)
                return new CounterpointAgentDeployment.DeploymentResult(false,
                    $"The melody '{melody.ResourceNameId}' is a-metric; the writing technique 'By length pitch together' reads metric melodies only.");

            // The melody, and over a span the other staves, as the search reads them. Ruling C169
            // first amendment: read by the same method before the agent runs, for the question
            // about a phrase opened in long even notes (PhraseOpeningsInLongEvenNotes).
            var reading = ReadForTheSearch(request, melody, overASpan, standing);
            if (reading.Failure is { } failure) return failure;
            var asGiven = reading.AsGiven;
            var scouting = reading.Scouting;
            _lastScouting = scouting;
            bool newRoute = reading.NewRoute;
            var events = reading.Events;
            var mode = reading.Mode;
            var settings = reading.Settings;
            var pageMap = reading.PageMap;
            int notHeard = reading.NotHeard;
            var struckAt = reading.StruckAt;
            bool chantSounds = reading.ChantSounds;
            int lengthenedBy = reading.LengthenedBy;
            var span = reading.Span;
            var phrases = reading.Phrases;
            var source = reading.Source;
            var standingHeard = reading.StandingHeard;
            int standingNotHeard = reading.StandingNotHeard;
            // C169 first amendment: the openings at which the user chose a chordal block, found
            // again from this reading (the question was put from the same reading).
            var blockOpenings = chantSounds && request.ChordalBlockOpenings is { Count: > 0 } chosenOpenings
                ? OpeningsOf(reading, SoggettoTonesOf(request, reading.Settings), overASpan, VoicesComeInAt(request, reading)).Where(o => chosenOpenings.Contains(o.MelodyStart)).ToList()
                : null;

            // Ruling C171 (2026-12-05, amanuensis mode under the technique): what a caller hands
            // back after the user changed a note or approved a stretch is counted on the PAGE
            // (the changed note's start, the end of the approved music, the user's own notes),
            // and the search counts its own time. Where the two differ (the passage's time map
            // of C165, the lengthening of C164) those times are carried into the search's time
            // here; the kept voices are the search's own and are handed back as they came.
            bool timesDiffer = (newRoute && pageMap is not null) || lengthenedBy > 1;
            long ToSearch(long page)
                => (newRoute && pageMap is not null ? pageMap.ToSearch(page) : page) / lengthenedBy;
            long ToPage(long search)
            {
                long lengthened = checked(search * lengthenedBy);
                return newRoute && pageMap is not null ? pageMap.ToPage(lengthened) : lengthened;
            }
            VoiceEvent InTheSearchsTime(VoiceEvent e)
            {
                long start = ToSearch(e.StartChronons);
                return e with { StartChronons = start, LengthChronons = Math.Max(1, ToSearch(e.StartChronons + e.LengthChronons) - start) };
            }
            var continuation = request.ContinueAfterChange is { } handedBack && timesDiffer
                ? handedBack with
                {
                    ChangedNoteStart = ToSearch(handedBack.ChangedNoteStart),
                    ApprovedUntilChronons = ToSearch(handedBack.ApprovedUntilChronons),
                    UserNotes = handedBack.UserNotes?.Select(n => new UserVoiceNotes(
                        n.Slot,
                        n.ScoreEvents.Select(InTheSearchsTime).ToList(),
                        n.ChangedSpans.Select(s => (ToSearch(s.Start), ToSearch(s.End))).ToList())).ToList(),
                }
                : request.ContinueAfterChange;

            var techniqueRequest = request with
            {
                Agent = AgentUnder(request.Agent, settings),
                Mode = mode,
                GivenMelody = source,
                Commissioner = null,
                Span = span,
                MelodyPhrases = phrases,
                StandingMaterial = standingHeard is { Count: > 0 } ? standingHeard : null,
                GivenMelodyStandsInTheScore = false,
                Scouting = null,
                ContinueAfterChange = continuation,
                // C224 stage 2: the silences the user's rests mark, in the search's time.
                VoicesSilent = request.VoicesSilent is { } silent && timesDiffer
                    ? silent.Select(s => s with { Start = ToSearch(s.Start), End = ToSearch(s.End) }).ToList()
                    : request.VoicesSilent,
            };
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"C154: agent '{request.Agent.Name}' writes note by note in "
                + $"{ByLengthPitchTogetherWritingSettings.ModeName(mode.Mode, mode.Ambitus)}: the melody "
                + $"'{melody.ResourceNameId}' ({events.Count} note(s), {phrases.Count} phrase(s), {span.Duration / ChrononTime.CHRONONS_PER_WHOLE_NOTE - 1} bar(s)) "
                + (overASpan
                    ? "stands in the span of the score and sounds; it is the source of the plan and the soggetti (C168)"
                      + (standingHeard is { Count: > 0 }
                          ? $"; the notes on {standingHeard.Count} other staff/staves of the span are heard too"
                            + (standingNotHeard > 0 ? $" ({standingNotHeard} of them fall between the search's beats and are not heard)" : "")
                          : "")
                      + "."
                    : chantSounds
                    ? "is the source of the plan and the soggetti and sounds as the cantus firmus (C159)."
                    : "is the source of the plan and the soggetti and is not heard.")
                + (lengthenedBy > 1
                    ? $" C164: every written note is {lengthenedBy} times as long as the technique's own lengths; the melody keeps its lengths."
                    : "")
                + (scouting is null ? ""
                    : newRoute
                        ? $" C165, the passage scouted: the new route ({(pageMap is null ? "the limit a crotchet throughout" : $"the time map in {pageMap.Pieces} piece(s)")}; "
                          + $"{notHeard} of the melody's {asGiven.Count} note(s) fall between the search's beats and are not heard). {scouting.Report()}."
                        : " C165, the passage scouted: the melody is in chant note lengths with a crotchet as its limit; as before."));

            CounterpointAgentDeployment.DeploymentResult result;
            var soundingBefore = _soundingChant;
            bool passingRuleBefore = JointVoiceSearchEngine.ProbeChantPassingRule;
            int lengthenedBefore = _writtenVoicesLengthenedBy;
            var pageMapBefore = _pageMap;
            var givenBefore = _givenOnThePage;
            var attacksBefore = _soundingGivenAttacks;
            var openingsBefore = _blockOpenings;
            var secondPartBefore = ChantLedPlanBuilder.SecondPartFrom;
            ChantLedPlanBuilder.SecondPartFrom = reading.SecondPartFrom;
            // C224 stage 2: a section of the plan begins wherever a voice that was held silent comes
            // in, so that it can come in with the section's soggetto.
            var sectionStartsBefore = ChantLedPlanBuilder.SectionsAlsoBeginAt;
            ChantLedPlanBuilder.SectionsAlsoBeginAt = VoicesComeInAt(request, reading);
            // C224 stage 2: where rests of the user's hold voices silent, the number of voices
            // engaged changes along the span, and a value that holds a figure for a number of
            // voices is read with the figure for the number engaged at the place: each cadence's
            // values by the voices at the cadence, and the values the search reads while it writes
            // by the given note it is at. Only where the style's values do differ with the number.
            int voicesOfThePieceBefore = Generators.Counterpoint.EngagedVoices.VoicesOfThePiece;
            var cadenceValuesBefore = Generators.Counterpoint.EngagedVoices.CadenceProfileFor;
            var valuesForVoicesBefore = Generators.Counterpoint.EngagedVoices.ValuesForVoices;
            Generators.Counterpoint.EngagedVoices.VoicesOfThePiece = request.Agent.NumberOfVoices;
            Generators.Counterpoint.EngagedVoices.CadenceProfileFor = null;
            Generators.Counterpoint.EngagedVoices.ValuesForVoices = null;
            if (request.VoicesSilent is { Count: > 0 })
            {
                var agent = request.Agent;
                int all = agent.NumberOfVoices;
                if (agent.UsesStylePresets == true)
                    Generators.Counterpoint.EngagedVoices.CadenceProfileFor = voices =>
                        voices == all ? null : StyleSettingsPresets.For(agent.StyleLabel, agent.StyleYear, voices)?.CadenceProfile;
                string techniqueStyle = StoredStyleValues.TechniqueStyleOf(agent);
                var byVoices = new Dictionary<int, ByLengthPitchTogetherWritingSettings> { [all] = settings };
                ByLengthPitchTogetherWritingSettings ValuesFor(int voices) => byVoices.TryGetValue(voices, out var known) ? known
                    : byVoices[voices] = ByLengthPitchTogetherWritingSettings.For(mode.Mode, mode.Ambitus, techniqueStyle, voices);
                // The fewest voices engaged anywhere: the piece's, less the voices that can be silent.
                int fewest = Math.Max(1, all - request.VoicesSilent.Select(s => (s.Above, s.StackIndex)).Distinct().Count());
                if (Enumerable.Range(fewest, all - fewest).Any(voices => !ReferenceEquals(ValuesFor(voices), settings) && !ValuesFor(voices).Equals(settings)))
                    Generators.Counterpoint.EngagedVoices.ValuesForVoices = voices =>
                    {
                        HandTheSearchItsValues(ValuesFor(voices));
                        Generators.Counterpoint.EngagedVoices.ProbeTrace?.Invoke($"the search reads the values for {voices} voices");
                    };
            }
            // C194 second part: over a span of a score, entries state the soggetto in the melody's own rhythm.
            bool ownRhythmBefore = _soggettiInTheMelodysRhythm;
            _soggettiInTheMelodysRhythm = overASpan && !ProbeSoggettiNotInTheMelodysRhythm;
            bool inTheScoreBefore = _melodyStandsInTheScore;
            _melodyStandsInTheScore = overASpan;
            var openingWayBefore = _openingWay;
            _openingWay = OpeningWay.EveryVoiceStates;
            _openingMade = false;
            _writtenVoicesLengthenedBy = lengthenedBy;
            _soundingChant = chantSounds ? events : null;
            _soundingGivenAttacks = chantSounds ? struckAt : null;
            _blockOpenings = blockOpenings is { Count: > 0 } ? blockOpenings : null;
            _pageMap = newRoute ? pageMap : null;
            _givenOnThePage = newRoute ? asGiven : null;
            // C159: a chant note struck dissonant under a written voice's held note must be a
            // crotchet or shorter off the bar's start and middle that comes and goes by step
            // (a passing note or a lower neighbour), or make the held note a suspension; any
            // other refuses the held note (the chant-passing rule, his "yes" of 2026-11-14).
            if (chantSounds) JointVoiceSearchEngine.ProbeChantPassingRule = !ProbeSoundingChantPassingRuleOff;
            try
            {
                using (PutInForce(settings))
                    result = CounterpointAgentDeployment.DeployAsRequested(board, techniqueRequest);
                // Ruling C200 (2026-12-23): where each cadence's degree is drawn at the composer's
                // shares for the mode, a drawn degree now and then asks for a cadence the voices
                // cannot reach. Such a piece is composed once more with the cadences on the degrees
                // the melody itself gives: no piece is lost to the draw. A search ended by the
                // clock is not repeated (the same seed gives the same piece on every machine).
                if (!result.Success && settings.CadenceDegreeDrawnByMode
                    && result.DeadEnd is { } lost && lost.Cause != DeadEndCause.TimeAllotmentDeclined)
                {
                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        "The piece could not be finished with its cadences on the degrees drawn for the mode "
                        + $"(the search ended at {lost.VoiceName} in measure {lost.OnsetChronons / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1}, phrase {lost.PhraseIndex + 1}, {lost.Cause}); it is composed once "
                        + "more with the cadences on the degrees the melody gives.");
                    using (PutInForce(settings with { CadenceDegreeDrawnByMode = false }))
                        result = CounterpointAgentDeployment.DeployAsRequested(board, techniqueRequest);
                }
                // Ruling C208: the opening before a given melody (C195) now and then asks for
                // statements that cannot stand together, the more often the longer the soggetto.
                // Such a piece is composed again with a simpler opening: first the first voice
                // alone states the soggetto slowly and the others come in with notes of their own;
                // where that cannot be finished either, no opening is made.
                foreach (var way in new[] { OpeningWay.FirstVoiceAloneStates, OpeningWay.NoOpening })
                {
                    if (result.Success || !_openingMade || ProbeOpeningNotTriedAgain
                        || result.DeadEnd is not { } stopped || stopped.Cause == DeadEndCause.TimeAllotmentDeclined) break;
                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        "The piece could not be finished with its opening before the melody "
                        + $"(the search ended at {stopped.VoiceName} in measure {stopped.OnsetChronons / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1}, phrase {stopped.PhraseIndex + 1}, {stopped.Cause}); it is composed again "
                        + (way == OpeningWay.NoOpening ? "without an opening."
                            : "with the first voice alone stating the soggetto slowly."));
                    _openingWay = way;
                    using (PutInForce(settings))
                        result = CounterpointAgentDeployment.DeployAsRequested(board, techniqueRequest);
                }
            }
            finally
            {
                _soundingChant = soundingBefore;
                JointVoiceSearchEngine.ProbeChantPassingRule = passingRuleBefore;
                _writtenVoicesLengthenedBy = lengthenedBefore;
                _pageMap = pageMapBefore;
                _givenOnThePage = givenBefore;
                _soundingGivenAttacks = attacksBefore;
                _blockOpenings = openingsBefore;
                ChantLedPlanBuilder.SecondPartFrom = secondPartBefore;
                ChantLedPlanBuilder.SectionsAlsoBeginAt = sectionStartsBefore;
                Generators.Counterpoint.EngagedVoices.VoicesOfThePiece = voicesOfThePieceBefore;
                Generators.Counterpoint.EngagedVoices.CadenceProfileFor = cadenceValuesBefore;
                Generators.Counterpoint.EngagedVoices.ValuesForVoices = valuesForVoicesBefore;
                _soggettiInTheMelodysRhythm = ownRhythmBefore;
                _melodyStandsInTheScore = inTheScoreBefore;
                _openingWay = openingWayBefore;
            }
            // Ruling C171: what the caller shows on the page comes back in the page's time: the
            // place where the search laboured (the hot spot) and the verdicts on the user's own
            // notes. (The piece, the stretch's end and the dead end's marker are put on the page
            // where the piece is assembled; the kept voices stay in the search's time.)
            if (timesDiffer)
            {
                var deadEnd = result.DeadEnd;
                if (deadEnd is { HotSpot: { } hot })
                {
                    long hotStart = ToPage(hot.StartChronons);
                    deadEnd = deadEnd with
                    {
                        HotSpot = hot with
                        {
                            StartChronons = hotStart,
                            LengthChronons = Math.Max(1, ToPage(hot.StartChronons + hot.LengthChronons) - hotStart),
                            ExhaustionPeakChronons = ToPage(hot.ExhaustionPeakChronons),
                            DeepestChronons = ToPage(hot.DeepestChronons),
                        },
                    };
                }
                var onThePage = result.Piece;
                if (onThePage is { UserNoteVerdicts: { Count: > 0 } verdicts })
                    onThePage = onThePage with { UserNoteVerdicts = verdicts.Select(v => v with { Start = ToPage(v.Start) }).ToList() };
                result = result with { DeadEnd = deadEnd, Piece = onThePage };
            }
            // C171: over a span of a score no change to the melody is suggested (the search
            // numbers the melody's notes as it hears them, joined and on its beat, not as
            // they stand in the score); the user's own changes to the melody are read.
            if (overASpan && result.GivenToneSuggestion is not null)
                result = result with { GivenToneSuggestion = null };
            // The melody the caller knows (as given or commissioned), not the technique's reading of it.
            return result with { CantusFirmusUsed = melody, CantusFirmusWasCommissioned = commissioned };
        }

        /// <summary>The melody, and over a span of a score the notes on the span's other staves,
        /// as the technique's search reads them (<see cref="ReadForTheSearch"/>). Where
        /// <paramref name="Failure"/> is set nothing else is.</summary>
        private sealed record SearchReading(
            CounterpointAgentDeployment.DeploymentResult? Failure,
            IReadOnlyList<VoiceEvent> AsGiven = null!,
            PassageScouting? Scouting = null,
            bool NewRoute = false,
            IReadOnlyList<VoiceEvent> Events = null!,
            PolyphonyModeSignature Mode = null!,
            ByLengthPitchTogetherWritingSettings Settings = null!,
            PassageTimeMap? PageMap = null,
            int NotHeard = 0,
            // C169: every note of the melody and of the other staves struck, in the search's time.
            List<long> StruckAt = null!,
            // C169 first amendment: every note of the melody as it is struck (repeated notes not
            // joined, the notes between the search's beats too), with its length, in the search's time.
            IReadOnlyList<VoiceEvent> Struck = null!,
            bool ChantSounds = false,
            int LengthenedBy = 1,
            ChrononSpan Span = default,
            IReadOnlyList<ChrononSpan> Phrases = null!,
            MelodyAsset Source = null!,
            List<FixedVoiceSpec>? StandingHeard = null,
            int StandingNotHeard = 0,
            // C194: the moment from which the plan's line is no longer the melody but what follows it in the span; null where it is the melody alone.
            long? SecondPartFrom = null);

        /// <summary>
        /// Reads the melody, and over a span of a score the notes on the span's other staves, as
        /// the technique's search hears them: scouted (C165), in the search's time, the mode and
        /// the settings of the mode, the plan's line and phrases, and the moments every given
        /// note is struck (C169). Moved out of <see cref="Deploy"/> unchanged by ruling C169
        /// first amendment, so that the question about a phrase opened in long even notes is
        /// put from the same reading before the agent runs.
        /// </summary>
        private static SearchReading ReadForTheSearch(
            CounterpointRequest request, MelodyAsset melody, bool overASpan, IReadOnlyList<FixedVoiceSpec>? standing)
        {
            static SearchReading Failed(string message)
                => new(new CounterpointAgentDeployment.DeploymentResult(false, message));

            // Ruling C165 (2026-12-02, "The agent must begin by analyzing the passage over which
            // it is applied"): the melody's notes as they were given are scouted first. Where
            // every given melody is in chant note lengths and the limit is a crotchet, the
            // agent proceeds as it did before; otherwise it takes the new route below.
            var asGiven = MultiVoiceComposer.ReadCfEvents(melody).OrderBy(e => e.StartChronons).ToList();
            if (asGiven.Count == 0)
                return Failed(
                    $"The melody '{melody.ResourceNameId}' holds no notes.");
            long givenExtent = GivenExtent(melody, asGiven);
            // C168: a passage scouted by whoever built the request is not scouted again. Over a
            // span of a score the passage is always scouted (the two test switches are the
            // Audit shape's).
            PassageScouting? scouting = request.Scouting
                ?? (!overASpan && (ProbeScoutingOff || CounterpointAgentDeployment.ProbeCantusLengthFactor > 1)
                    ? null
                    : ScoutThePassage(melody, asGiven, standing, AskAboutRest));
            // C168: the search counts its beats from the span's start. A note standing in the
            // span that begins or ends between two crotchets of that count goes down the new
            // route too, where it is heard on the beat (PassageScout.HeardOnTheBeat), also
            // where every given melody is in chant note lengths counted from its own first note.
            bool offTheSpansBeat = overASpan
                && asGiven.Concat(standing?.SelectMany(s => s.Events) ?? Enumerable.Empty<VoiceEvent>())
                    .Any(e => e.StartChronons % PassageScout.Crotchet != 0 || e.LengthChronons % PassageScout.Crotchet != 0);
            bool newRoute = scouting is { AsNow: false } || offTheSpansBeat;

            ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            MelodyAsset kept;
            IReadOnlyList<VoiceEvent> events;
            PolyphonyModeSignature mode;
            ByLengthPitchTogetherWritingSettings settings;
            ulong total;
            PassageTimeMap? pageMap = null;
            int notHeard = 0;
            // Ruling C169: the moments at which the melody's notes are struck, every note as
            // it stands, in the search's time (the block planner's, where the style places
            // the chordal blocks by the sounding melody).
            List<long> struckAt;
            IReadOnlyList<VoiceEvent> struck;
            if (!newRoute)
            {
                // Its rhythm as written (no note shorter than a quaver), then the technique's own reading.
                kept = CantusFirmusAsWritten.Keep(melody,
                    CantusFirmusAsWritten.ShortNoteCount(melody) > 0 ? ShortCantusNoteTreatment.LengthenWholeMelody : null).Melody;
                events = MultiVoiceComposer.ReadCfEvents(kept);
                if (events.Count == 0)
                    return Failed(
                        $"The melody '{melody.ResourceNameId}' holds no notes.");

                // The mode: the melody's own church mode and final, else the mode asked for.
                mode = ModeOf(kept, events, request.Mode);
                settings = ByLengthPitchTogetherWritingSettings.For(mode.Mode, mode.Ambitus, StoredStyleValues.TechniqueStyleOf(request.Agent), request.Agent.NumberOfVoices);
                total = kept.TotalChronons;
                // (Its repeated notes not joined: each of them is struck.)
                struck = ReadMelody(events, total, settings with { RepeatedMelodyNotesJoined = false }).Events;
                struckAt = struck.Select(e => e.StartChronons).ToList();
                (events, total) = ReadMelody(events, total, settings);
            }
            else
            {
                // THE NEW ROUTE (C164 second amendment, C165 and its amendments). The melody is
                // not changed. In each stretch the search takes the stretch's limit as its
                // crotchet: the melody is heard through the passage's time map (a stretch whose
                // limit is a quaver at twice its lengths), on the search's beat; the finished
                // piece is carried back through the same map (OnThePage), where the melody's
                // own notes stand again and the generated notes are that much shorter. The
                // melody's notes that fall between the search's beats are not heard: the
                // generated voices hold through them (the session's choice, named in the build).
                kept = melody;
                mode = ModeOf(melody, asGiven, request.Mode);
                settings = ByLengthPitchTogetherWritingSettings.For(mode.Mode, mode.Ambitus, StoredStyleValues.TechniqueStyleOf(request.Agent), request.Agent.NumberOfVoices);
                pageMap = PassageTimeMap.From(scouting!.Stretches);
                var givenInSearchTime = InSearchTime(asGiven, pageMap);
                struck = givenInSearchTime;
                struckAt = givenInSearchTime.Select(e => e.StartChronons).ToList();
                events = PassageScout.HeardOnTheBeat(givenInSearchTime, out notHeard);
                if (events.Count == 0)
                    return Failed(
                        $"No note of the melody '{melody.ResourceNameId}' sounds on a beat of its own ordinary note. Nothing was written.");
                if (settings.RepeatedMelodyNotesJoined) events = JoinedWhereRepeated(events);
                long searchExtent = pageMap?.ToSearch(givenExtent) ?? givenExtent;
                total = (ulong)Math.Max(searchExtent, events.Max(e => e.StartChronons + e.LengthChronons));
            }
            // Test program only (2026-11-29): the melody at ProbeCantusLengthFactor times its
            // lengths (1 in the app), as the first technique's path reads the same switch.
            // Never over a span of a score: nothing standing there is lengthened (C163).
            if (CounterpointAgentDeployment.ProbeCantusLengthFactor > 1 && !overASpan)
            {
                long factor = CounterpointAgentDeployment.ProbeCantusLengthFactor;
                events = events.Select(e => e with
                {
                    StartChronons = e.StartChronons * factor,
                    LengthChronons = e.LengthChronons * factor,
                }).ToList();
                total *= (ulong)factor;
                struckAt = struckAt.Select(t => t * factor).ToList();
                struck = struck.Select(e => e with
                {
                    StartChronons = e.StartChronons * factor,
                    LengthChronons = e.LengthChronons * factor,
                }).ToList();
            }

            // Ruling C159 (an experiment, off as shipped): with the style value "Chant sounds under
            // note by note" on and the agent's Soggetto source Cantus firmus, the melody as read
            // above SOUNDS in the place of the voice written in the chant's register.
            // Ruling C168: a melody standing in the span of a score always sounds, whatever those
            // two values say.
            bool chantSounds = overASpan
                || (request.Agent.ResolvedStylePreset?.TextureProfile?.ChantSoundsUnderNoteByNote == true
                    && (request.Agent.PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault).SoggettoSource
                        == SoggettoSourceApproach.CantusFirmus);

            // Ruling C164 (an experiment, 1 as shipped): where the melody sounds and the style
            // value "Written voices lengthened by under note by note" is 2 or more, the search
            // hears the melody at that fraction of its lengths and writes the technique's own
            // lengths against it; the finished piece is multiplied back by the same amount
            // (AtTheMelodysOwnLengths), so the melody keeps its lengths and every written note
            // is that many times as long. The melody's phrases are told from its own lengths
            // (a rest of a minim ends one), not from the shortened reading. Over a span of a
            // score the value is not read (C168): the generated voices are lengthened only as
            // the scouting pass finds needed (C164 first amendment).
            int lengthenedBy = chantSounds && !overASpan
                ? Math.Clamp(request.Agent.ResolvedStylePreset?.TextureProfile?.WrittenVoicesLengthenedByUnderNoteByNote ?? 1,
                    1, LargestLengthening)
                : 1;
            IReadOnlyList<ChrononSpan>? ownPhrases = null;
            if (lengthenedBy > 1)
            {
                if (DividedBy(events, lengthenedBy) is not { } heard)
                    return Failed(
                        $"The melody '{melody.ResourceNameId}' holds a note whose start or length cannot be divided by "
                        + $"{lengthenedBy}, the amount of 'Written voices lengthened by under note by note'. Nothing was written.");
                ownPhrases = CounterpointAgentApplication.PhrasesByRests(events, ((total + whole - 1) / whole + 1) * whole);
                events = heard;
                total = (total + (ulong)lengthenedBy - 1) / (ulong)lengthenedBy;
                struckAt = struckAt.Select(t => t / lengthenedBy).ToList();
                struck = struck.Select(e => e with
                {
                    StartChronons = e.StartChronons / lengthenedBy,
                    LengthChronons = Math.Max(1, e.LengthChronons / lengthenedBy),
                }).ToList();
            }

            // Ruling C194 (2026-12-20, his "when it's applied over empty sections before and after
            // the given material, those sections need to be filled in using the given melody as
            // source material for imitation"): where the span of the score runs on after the
            // melody's last note, the line the plan is cut from goes on to the span's end with the
            // melody's own notes again from its beginning, closed on the mode's final. The melody
            // that SOUNDS is the melody as it stands (events); only the plan's line is longer, so
            // the measures after the melody get sections, soggetti and a last close of their own.
            // Not where the passage has a time map (a stretch whose limit is not a crotchet).
            IReadOnlyList<VoiceEvent> planLine = events;
            if (overASpan && !ProbeMeasuresAfterTheMelodyLeftEmpty && pageMap is null && lengthenedBy == 1
                && request.Span is { Duration: > 0 } marked)
            {
                planLine = WithTheMeasuresAfter(events, (long)marked.Duration,
                    CounterpointRequest.ModeContextOf(mode).Finalis);
                if (planLine.Count > events.Count)
                    total = Math.Max(total, (ulong)planLine.Max(e => e.StartChronons + e.LengthChronons));
            }

            // The piece's extent: the melody's bars and one more (the last close's room).
            ulong bars = (total + whole - 1) / whole + 1;
            var span = new ChrononSpan(0, bars * whole);
            var phrases = ownPhrases is null
                ? CounterpointAgentApplication.PhrasesByRests(planLine, span.Duration)
                : ownPhrases.Select(p => new ChrononSpan(p.Start / (ulong)lengthenedBy, p.Duration / (ulong)lengthenedBy)).ToList();
            var source = CounterpointAgentApplication.MelodyAssetOf(planLine, phrases[^1].End, mode,
                melody.ResourceNameId ?? "Melody");

            // Ruling C168: the notes standing on the span's other staves, as the search hears
            // them: in the search's time and on its beat where the passage went down the new
            // route, and no further than the piece runs (the generated voices end with the
            // melody). They are heard and judged by every generated voice and never changed.
            int standingNotHeard = 0;
            List<FixedVoiceSpec>? standingHeard = null;
            if (standing is not null)
            {
                long pieceEnd = (long)span.Duration;
                standingHeard = new List<FixedVoiceSpec>();
                foreach (var voice in standing)
                {
                    IReadOnlyList<VoiceEvent> heard = voice.Events.OrderBy(e => e.StartChronons).ToList();
                    if (newRoute)
                    {
                        heard = InSearchTime(heard, pageMap);
                        // C169: every note of the other staves as it stands, too.
                        struckAt.AddRange(heard.Where(e => e.StartChronons < pieceEnd).Select(e => e.StartChronons));
                        heard = PassageScout.HeardOnTheBeat(heard, out int between);
                        standingNotHeard += between;
                    }
                    else
                        struckAt.AddRange(heard.Where(e => e.StartChronons < pieceEnd).Select(e => e.StartChronons));
                    heard = heard.Where(e => e.StartChronons < pieceEnd)
                        .Select(e => e.StartChronons + e.LengthChronons > pieceEnd
                            ? e with { LengthChronons = pieceEnd - e.StartChronons } : e)
                        .ToList();
                    if (heard.Count > 0) standingHeard.Add(voice with { Events = heard });
                }
            }
            return new SearchReading(null, asGiven, scouting, newRoute, events, mode, settings, pageMap, notHeard,
                struckAt, struck, chantSounds, lengthenedBy, span, phrases, source, standingHeard, standingNotHeard,
                // C194: where the plan's line goes on after the melody, the moment its second part begins.
                planLine.Count > events.Count ? planLine[events.Count].StartChronons : null);
        }

        /// <summary>Notes of the passage in the search's time: carried through the passage's
        /// time map where the scouting pass made one, as they are where it made none.</summary>
        private static IReadOnlyList<VoiceEvent> InSearchTime(IReadOnlyList<VoiceEvent> notes, PassageTimeMap? map)
            => map is null
                ? notes
                : notes.Select(e =>
                {
                    long start = map.ToSearch(e.StartChronons);
                    return e with
                    {
                        StartChronons = start,
                        LengthChronons = Math.Max(1, map.ToSearch(e.StartChronons + e.LengthChronons) - start),
                    };
                }).ToList();

        /// <summary>The melody's notes as the technique reads them: the shortest note a
        /// crotchet (every note lengthened by the same whole-number factor, the piece longer),
        /// and each run of repeated notes with no rest between joined into one note.</summary>
        internal static (IReadOnlyList<VoiceEvent> Events, ulong TotalChronons) ReadMelody(
            IReadOnlyList<VoiceEvent> events, ulong totalChronons, ByLengthPitchTogetherWritingSettings settings)
        {
            var notes = events.ToList();
            if (settings.ShortestMelodyNoteReadAsCrotchet && notes.Count > 0)
            {
                long crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
                long shortest = notes.Min(e => e.LengthChronons);
                long factor = Math.Max(1, (crotchet + shortest - 1) / shortest);
                notes = notes.Select(e => e with
                {
                    StartChronons = e.StartChronons * factor,
                    LengthChronons = e.LengthChronons * factor,
                }).ToList();
                totalChronons *= (ulong)factor;
            }
            if (settings.RepeatedMelodyNotesJoined) notes = JoinedWhereRepeated(notes);
            return (notes, totalChronons);
        }

        /// <summary>The notes with each run of repeated notes that has no rest between joined
        /// into one note.</summary>
        internal static List<VoiceEvent> JoinedWhereRepeated(IReadOnlyList<VoiceEvent> notes)
        {
            var joined = new List<VoiceEvent>();
            foreach (var e in notes.OrderBy(e => e.StartChronons))
            {
                if (joined.Count > 0 && joined[^1].Pitch == e.Pitch
                    && joined[^1].StartChronons + joined[^1].LengthChronons == e.StartChronons)
                    joined[^1] = joined[^1] with { LengthChronons = joined[^1].LengthChronons + e.LengthChronons };
                else joined.Add(e);
            }
            return joined;
        }

        /// <summary>The mode the piece is written in: the melody's mode number (the church
        /// modes 1 to 8; by ruling C170 Aeolian 9, Hypoaeolian 10, Ionian 11, Hypoionian 12)
        /// and its final where it names them; else the mode asked for; else, for a melody that
        /// names no mode (one drawn by hand), the first of Dorian, Phrygian, Lydian,
        /// Mixolydian, Aeolian and Ionian on the melody's final (its last note where it names
        /// none) whose collection holds every note the melody sings, authentic; Dorian where
        /// none does. (Aeolian and Ionian stand after the four, so a melody that took one of
        /// the four before C170 takes it still.)</summary>
        internal static PolyphonyModeSignature ModeOf(
            MelodyAsset melody, IReadOnlyList<VoiceEvent> events, PolyphonyModeSignature? asked)
        {
            if (melody.Mode is not int church)
            {
                if (asked is not null) return asked;
                int finalPc = (((melody.FinalisMidi ?? events[^1].Pitch) % 12) + 12) % 12;
                foreach (var candidate in new[] { PolyphonyMode.Dorian, PolyphonyMode.Phrygian, PolyphonyMode.Lydian,
                             PolyphonyMode.Mixolydian, PolyphonyMode.Aeolian, PolyphonyMode.Ionian })
                {
                    var signature = CounterpointAgentApplication.ModeSignatureOf(candidate, ModeAmbitus.Authentic, finalPc);
                    var collection = CounterpointRequest.ModeContextOf(signature);
                    if (events.All(e => collection.IsInMode(e.Pitch))) return signature;
                }
                church = 1;
            }
            // A number outside the twelve is read as before C170: Mixolydian, by its parity.
            var (mode, ambitus) = PolyphonyModeSignature.OfNumber(church)
                ?? (PolyphonyMode.Mixolydian, church % 2 == 0 ? ModeAmbitus.Plagal : ModeAmbitus.Authentic);
            int final = melody.FinalisMidi ?? events[^1].Pitch;
            return CounterpointAgentApplication.ModeSignatureOf(mode, ambitus, ((final % 12) + 12) % 12);
        }

        /// <summary>The agent as the technique deploys it: the melody a source of soggetti
        /// (never a sounding cantus firmus), the voices resting until they enter, and the
        /// technique's own weights for the three rules of the weak minim over the agent's.
        /// Everything else is the agent's own.</summary>
        internal static CounterpointStyleAgentDefinition AgentUnder(
            CounterpointStyleAgentDefinition agent, ByLengthPitchTogetherWritingSettings settings)
        {
            var plan = agent.PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault;
            plan = plan with { SoggettoSource = SoggettoSourceApproach.ChantParaphrase };
            if (settings.VoicesRestUntilTheirEntry)
                plan = plan with { Imitation = plan.Imitation with { SingThroughEntryDelay = false } };
            else
                plan = plan with
                {
                    Imitation = plan.Imitation with
                    {
                        EntryRestsOfWholeBars = settings.EntryRestsOfWholeBars,
                        EntryRestEndsAtBarMiddleShare = settings.EntryRestEndsAtBarMiddleShare,
                        OpeningVoicesSilentUntilTheyEnter = settings.OpeningVoicesSilentUntilTheyEnter,
                    },
                };
            // C182 (0 as shipped): the points after full stops.
            if (settings.FullStopAtSectionEndShare > 0)
                plan = plan with { Imitation = plan.Imitation with { PointsAfterFullStops = true } };
            if (settings.LeadingEntryBeginsBeforeTheArrivalShare > 0)
                plan = plan with
                {
                    Imitation = plan.Imitation with
                    {
                        ElidingEntryBeginsBeforeTheArrivalShare = settings.LeadingEntryBeginsBeforeTheArrivalShare,
                    },
                };
            var weights = new Dictionary<string, double>(agent.RuleWeightValues, StringComparer.Ordinal)
            {
                [ModalRuleKeys.ConsonantFourth] = settings.ConsonantFourthWeight,
                [ModalRuleKeys.PassingCrotchetOnWeakMinim] = settings.PassingCrotchetOnWeakMinimWeight,
                [ModalRuleKeys.AscendingPassingMinim] = settings.AscendingPassingMinimWeight,
            };
            return agent with { PlanSettings = plan, RuleWeightValues = weights };
        }

        /// <summary>
        /// Puts <paramref name="settings"/> in force for the composition this thread is about
        /// to run; disposing the result puts every value back to the first technique's (the
        /// switches' own defaults). One composition at a time per thread.
        /// </summary>
        internal static IDisposable PutInForce(ByLengthPitchTogetherWritingSettings settings)
        {
            if (settings is null) throw new ArgumentNullException(nameof(settings));
            _inForce = settings;

            // The plan: cut from the melody itself, on an even clock of whole bars.
            MultiVoiceComposer.ProbeChantLedPlan = (melody, modeContext, _) =>
            {
                // C180 fourth amendment (off as shipped): each cadence's degree drawn at
                // Palestrina's shares for the mode.
                // C182 (0 as shipped): full stops at a share of the section ends.
                var soggettoLengths = settings.SoggettoLengthsUnder(Generators.Counterpoint.CounterpointPlanSettings.Current.Imitation);
                var cut = (ChantLedPlanBuilder.SoggettoLengths tones) => ChantLedPlanBuilder.BuildBars(melody, modeContext, settings.StrictCadenceTest,
                    soggettoTones: tones,
                    cadenceDegreeShares: settings.CadenceDegreeDrawnByMode
                        ? CadenceDegreeDraw.DegreesFor(settings.FittedMode, settings.FittedStyle) : null,
                    fullStopShare: settings.FullStopAtSectionEndShare, lengths: settings.SectionLengthsAround(_melodyStandsInTheScore));
                var even = cut(soggettoLengths);
                // Ruling C194 second part: over a span of a score each section's soggetto is stated in the
                // melody's own note lengths (in quarter notes; 0 where a length is no whole number of them).
                long quarter = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
                List<int[]?>? OwnRhythmsOf(Generators.Counterpoint.Form.FormPlan plan) => _soggettiInTheMelodysRhythm
                    ? plan.Points.Select(pt => (int[]?)pt.Soggetto.CanonicalDurations
                        .Select(d => d % quarter == 0 ? (int)(d / quarter) : 0).ToArray()).ToList()
                    : null;
                var ownRhythms = OwnRhythmsOf(even.Plan);
                // Ruling C195: where whole bars stand empty before the melody's first note, the
                // piece's first point is an opening: the voices state the soggetto in its slow
                // form, one after another, and the melody's own entry follows.
                int barsBefore = ownRhythms is { Count: > 0 } && !ProbeOpeningBeforeTheMelodyAsBefore
                    && _openingWay != OpeningWay.NoOpening
                    && _soundingChant is { Count: > 0 } sounding && even.Phrases.Count > 0 && even.Phrases[0].Start == 0
                    ? (int)(sounding.Min(e => e.StartChronons) / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE)
                    : 0;
                if (barsBefore < Generators.Counterpoint.Imitation.ImitationPlanner.LeastBarsOfAnOpening) barsBefore = 0;
                // Ruling C195 third amendment: an opening is made only where the measures before the
                // melody hold the slow statement and two measures more; with fewer the pieces were not
                // written (three measures: 0 of 16; four: 8 of 16; five and more: 16 of 16).
                if (barsBefore > 0 && ownRhythms![0] is { } first)
                {
                    int[] slow = Generators.Counterpoint.Imitation.ImitationPlanner.SlowFormOf(first);
                    bool Fits(int[] statement) => barsBefore >= Generators.Counterpoint.Imitation.ImitationPlanner.BarsAnOpeningNeeds(statement);
                    // Ruling C222: where the program sets the soggetti's numbers of notes and the
                    // measures before the melody have no room for the slow statement of the number
                    // drawn for the first section, that section's soggetto is shortened by a note at
                    // a time (to four at the fewest) until the statement has room. The number the
                    // user sets is never changed: there no opening is made, as before.
                    while (!Fits(slow) && !ProbeFirstSoggettoNotShortenedForTheOpening
                        && soggettoLengths.Drawn && first.Length > ChantLedPlanBuilder.SoggettoLengths.FewestDrawn)
                    {
                        var shorter = soggettoLengths with { FirstSectionAtMost = first.Length - 1 };
                        var again = cut(shorter);
                        if (again.Phrases.Count == 0 || again.Phrases[0].Start != 0
                            || OwnRhythmsOf(again.Plan) is not { Count: > 0 } rhythmsAgain || rhythmsAgain[0] is not { } firstAgain
                            || firstAgain.Length >= first.Length) break;
                        (soggettoLengths, even, ownRhythms, first) = (shorter, again, rhythmsAgain, firstAgain);
                        slow = Generators.Counterpoint.Imitation.ImitationPlanner.SlowFormOf(first);
                    }
                    if (!Fits(slow)) barsBefore = 0;
                    else ownRhythms[0] = slow;
                }
                {
                    var plan = even;
                    MultiVoiceComposer.ProbeScaffoldReplace = _ => (plan.Events, plan.Phrases);
                }
                _openingMade = barsBefore > 0;
                Generators.Counterpoint.Imitation.ImitationPlanner.OpeningStatedByTheFirstVoiceAlone = _openingWay == OpeningWay.FirstVoiceAloneStates;
                Generators.Counterpoint.Imitation.ImitationPlanner.BarsBeforeTheGivenMelody = barsBefore;
                Generators.Counterpoint.Imitation.ImitationPlanner.OwnSoggettoRhythms = ownRhythms;
                TraceLogger.LogInspectorEvent("FreeFabric", "C154, the plan cut from the melody: " + even.Report);
                return (even.Plan, even.Source);
            };

            HandTheSearchItsValues(settings);
            return new Scope();
        }

        /// <summary>
        /// The values of <paramref name="settings"/> that the search reads while it writes, handed
        /// to it on this thread. Called when the settings are put in force, and (ruling C224
        /// stage 2) by the search itself through <see cref="Generators.Counterpoint.EngagedVoices.ValuesForVoices"/>
        /// when it comes to a place where another number of voices is engaged: the values then are
        /// the style's as a passage of that many voices reads them. The plan's own values (how the
        /// sections are cut, the shares applied to the finished piece) stay the piece's.
        /// </summary>
        private static void HandTheSearchItsValues(ByLengthPitchTogetherWritingSettings settings)
        {
            // Rhythm: the style's bar rhythms, and the notes' lengths note by note.
            JointVoiceSearchEngine.ProbeBarRhythms = ByLengthPitchTogetherWritingSettings.BarRhythmsOf(settings.FittedStyle);
            var lengths = settings.NoteLengthWeightsByPlace;
            JointVoiceSearchEngine.ProbeNoteLengths = place => lengths[place];
            JointVoiceSearchEngine.ProbeNoteRhythmScale = settings.NoteLengthScale;
            JointVoiceSearchEngine.ProbeNotePassingAhead = settings.LengthWithPassingNoteAheadPreference;
            JointVoiceSearchEngine.ProbeNoteNoPassPrice = settings.LengthWithNoPassingNoteAheadPrice;
            JointVoiceSearchEngine.ProbeNoteLengthFactorByVoice = settings.NoteLengthFactorsByVoice;
            JointVoiceSearchEngine.ProbeCrossingLengthFactorLowest = settings.LengthOverBarLineFactorLowest;
            JointVoiceSearchEngine.ProbeCrossingLengthFactorUpper = settings.LengthOverBarLineFactorUpper;
            JointVoiceSearchEngine.ProbeAllStrikeLengthFactor = settings.LengthEndingWhereAllVoicesStrikeFactor;
            JointVoiceSearchEngine.ProbeCrotchetAfterCrotchetFactor = settings.CrotchetAfterCrotchetFactor;
            JointVoiceSearchEngine.ProbeCrotchetRunsAlsoAroundAGivenMelody = settings.CrotchetRunsAlsoAroundAGivenMelody;
            JointVoiceSearchEngine.ProbeFigureShapeStatementDiscount = settings.SoggettoRhythmStatementDiscount;

            // Moves.
            JointVoiceSearchEngine.ProbeMovePrices = settings.MovePrices;
            JointVoiceSearchEngine.ProbeMovePriceByVoice = settings.MovePricesByVoice;
            JointVoiceSearchEngine.ProbeWeakCrotchetMovePrices = settings.WeakCrotchetMovePrices;
            JointVoiceSearchEngine.ProbeRockingPrice = settings.RockingPrice;
            JointVoiceSearchEngine.ProbeRockingWithheldShare = settings.RockingFourthNoteWithheldShare;
            JointVoiceSearchEngine.ProbeStepsOnlyShare = settings.StepsOnlyShare;
            JointVoiceSearchEngine.ProbeStepsOnlySameShare = settings.StepsOnlySameNoteWithheldShare;
            JointVoiceSearchEngine.ProbeStepsOnlyConsonantOverHeld = settings.StepsOnlyCountsConsonantStepsOverHeldLowest;
            JointVoiceSearchEngine.ProbeInflectedReturnRefused = settings.InflectedReturnRefused;

            // Crotchets and their dissonances.
            JointVoiceSearchEngine.ProbeOffCrotchetPassingPreference = settings.PassingCrotchetPreference;
            JointVoiceSearchEngine.ProbeHeldPassingPreference = settings.HeldUnderPassingCrotchetPreference;
            JointVoiceSearchEngine.ProbePassingCrotchetPassesChordTest = settings.PassingCrotchetSkipsChordTest;
            JointVoiceSearchEngine.ProbePassingOnlyShare = settings.PassingOnlyShare;
            JointVoiceSearchEngine.ProbeNeighbourWithheldShare = settings.TurningStepWithheldShare;
            JointVoiceSearchEngine.ProbeLowestFallingCrotchetDissonantWithAllWithheld =
                (settings.LowestFallingCrotchetDissonantWithAllOnTheSecondWithheldShare, settings.LowestFallingCrotchetDissonantWithAllOnTheFourthWithheldShare);
            JointVoiceSearchEngine.ProbeLowestStepIntoUnisonWithheld =
                (settings.LowestStepIntoUnisonAfterTheSecondCrotchetWithheldShare, settings.LowestStepIntoUnisonAfterTheFourthCrotchetWithheldShare);
            JointVoiceSearchEngine.ProbeMiddleCrotchetWeakShare = settings.MiddleCrotchetJudgedWeakShare;
            JointVoiceSearchEngine.ProbeStrongCrotchetWithheldShare = settings.StrongCrotchetWithheldShare;
            GrammarParser.ProbeUpperNeighbourRefused = settings.UpperNeighbourRefused;
            GrammarParser.ProbeUpperNeighbourExitRefused = settings.UpperNeighbourUnderHeldNoteRefused;
            JointVoiceSearchEngine.ProbeLowerNeighbourPrice = settings.LowerNeighbourPrice;
            GrammarParser.ProbeLowerNeighbourExitFourthOnly = settings.LowerNeighbourUnderHeldNoteOverFourthOnly;
            GrammarParser.ProbeLowerNeighbourExitRefused = settings.LowerNeighbourUnderHeldNoteOverFourthOnly;
            JointVoiceSearchEngine.ProbeHeldLowerNeighbourPrice = settings.HeldOverLowerNeighbourPrice;
            JointVoiceSearchEngine.ProbeDissonanceBeforeRestRefused = settings.DissonanceBeforeRestRefused;
            JointVoiceSearchEngine.ProbeClosingOnHeldToneRefused = settings.ClosingOnAHeldToneRefused;
            JointVoiceSearchEngine.ProbeLastNoteBeforeRestWhole = settings.LastNoteBeforeARestHeldTheWholeBar;
            JointVoiceSearchEngine.ProbeIncompleteTriadPrice = settings.IncompleteTriadPrice;
            JointVoiceSearchEngine.ProbeCompleteTriadStrength = settings.CompleteTriadStrength;
            JointVoiceSearchEngine.ProbeVoiceCrossingPrice = settings.VoiceCrossingPrice;
            JointVoiceSearchEngine.ProbeMinorTriadPrice = settings.MinorTriadPrice;
            JointVoiceSearchEngine.ProbeRootMovePrices = JointVoiceSearchEngine.RootMovePricesOf(settings.RootMovePrices);
            JointVoiceSearchEngine.ProbeLastNotePricePerBit = settings.LastNoteBeforeARestPricePerBit;
            JointVoiceSearchEngine.ProbeLastNoteTable = settings.LastNoteBeforeARestPricePerBit > 0 ? LastNoteBeforeRestFit.For(settings.FittedMode) : null;

            // The rules between two voices.
            JointVoiceSearchEngine.ProbeOpeningIsFirstNoteOnly = settings.OpeningIsFirstNoteOnly;
            JointVoiceSearchEngine.ProbePrevReferenceAtNoteEnd = settings.PreviousNoteJudgedAtItsEnd;
            JointVoiceSearchEngine.ProbeInflectionClashRefused = settings.InflectionClashRefused;
            JointVoiceSearchEngine.ProbeLowPairRefused = settings.LowPairRefused;
            JointVoiceSearchEngine.ProbeNaturalBeforeSharpenedWithheldShare = settings.NaturalFormBeforeASharpenedNoteWithheldShare;

            // Held notes, suspensions, dissonance over the held lowest note.
            JointVoiceSearchEngine.ProbeNoteModeHeldSideSuspends = settings.HeldSideSeesComingSuspension;
            JointVoiceSearchEngine.ProbeHeldStepDownOnlyShare = settings.HeldStepDownOnlyShare;
            JointVoiceSearchEngine.ProbeHeldStepDownOnlyShareLowest = settings.HeldStepDownOnlyShareLowest;
            JointVoiceSearchEngine.ProbeSuspenderOnlyShare = settings.SuspenderOnlyShare;
            JointVoiceSearchEngine.ProbeSuspenderOnlyMinimShare = settings.SuspenderOnlyMinimShare;
            JointVoiceSearchEngine.ProbeSuspenderUpperOnly = settings.SuspenderCountsHeldUpperVoiceOnly;
            JointVoiceSearchEngine.ProbeOverHeldLowestWithheldStart = settings.DissonantOverHeldLowestWithheldAtBarStart;
            JointVoiceSearchEngine.ProbeOverHeldLowestWithheldMiddle = settings.DissonantOverHeldLowestWithheldAtBarMiddle;
            JointVoiceSearchEngine.ProbeMiddleLongDissonantWithheldShare = settings.LongDissonantAtBarMiddleWithheldShare;
            JointVoiceSearchEngine.ProbeHeldLowestUnderStrikeWithheldShare = settings.HeldLowestUnderDissonanceWithheldShare;
            JointVoiceSearchEngine.ProbeHeldThroughMiddleStrikeWithheldShare = settings.HeldThroughBarMiddleUnderDissonanceWithheldShare;
            JointVoiceSearchEngine.ProbeStruckOverHeldStepDownOnlyShare = settings.StruckOverHeldLowestStepDownOnlyShare;
            JointVoiceSearchEngine.ProbeHeldUnderStrikeNotDownWithheldShare = settings.HeldUnderDissonanceNotLeftDownWithheldShare;
            // By the interval over the held lowest note, in semitones within the octave: a
            // semitone, a whole tone, a fourth, a tritone, a minor seventh, a major seventh.
            var notDown = new double[12];
            int[] dissonances = { 1, 2, 5, 6, 10, 11 };
            for (int k = 0; k < dissonances.Length && k < settings.StruckOverHeldLowestNotLeftDownPrices.Count; k++)
                notDown[dissonances[k]] = settings.StruckOverHeldLowestNotLeftDownPrices[k];
            JointVoiceSearchEngine.ProbeStruckOverHeldNotDownPrice = notDown;
        }

        /// <summary>The seam planner's options under the technique in force on this thread
        /// (its rests), over <paramref name="otherwise"/>; <paramref name="otherwise"/>
        /// itself when none is in force.</summary>
        internal static SeamPlannerOptions SeamOptionsOver(SeamPlannerOptions otherwise)
            => _inForce is { } s
                ? otherwise with
                {
                    RestRate = s.SeamRestRate,
                    RestExtensionGivenNotes = s.SeamRestExtensionGivenNotes,
                    RestEndsAtBarMiddleShare = s.SeamRestEndsAtBarMiddleShare,
                    FullStops = s.FullStopAtSectionEndShare > 0,
                }
                : otherwise;

        /// <summary>Ruling C182: true while the technique in force on this thread plans full
        /// stops (its share is above 0); the planners read the plan's line for them only
        /// then.</summary>
        internal static bool FullStopsPlanned => _inForce is { FullStopAtSectionEndShare: > 0 };

        /// <summary>Ruling C204 first amendment: the share of the full stops given the
        /// chromatic turn under the technique in force on this thread; 0 where none is.</summary>
        internal static double ChromaticTurnAtFullStopShare => _inForce?.ChromaticTurnAtFullStopShare ?? 0;

        /// <summary>Ruling C205 second amendment: the shares at which an entering voice's first note and an
        /// ending voice's last note are lengthened, under the technique in force on this thread; none where none is.</summary>
        internal static Generators.Counterpoint.Texture.EntryAndEndingShares EntryAndEndingShares => _inForce is { } s
            ? new(s.EntryOnAMinimAtBarStartBeginsAMinimEarlierShare, s.EntryOnAMinimAtBarMiddleBeginsAMinimEarlierShare,
                s.ShortLastNoteBeforeARestHeldABarLongerShare)
            : default;

        /// <summary>Ruling C204 second amendment: the shares of the quavers written into the
        /// finished piece under the technique in force on this thread; none where none is.</summary>
        internal static Generators.Counterpoint.Figures.QuaverShares QuaverShares => _inForce is { } s
            ? new(s.OneQuaverShare, s.TwoQuaversShare, s.FourQuaversShare, s.RepeatedQuaverShare, s.DissonantQuaverShare)
            : default;

        /// <summary>Ruling C204 fifteenth amendment: the paces the piece's sections are to have under the technique
        /// in force on this thread; none (the piece as composed) where none is.</summary>
        internal static Generators.Counterpoint.Figures.SectionPaceShares SectionPaceShares => _inForce is { } s
            ? new(PaceOf(s, 0), PaceOf(s, 1), PaceOf(s, 2), s.PaceChangeShare, s.PieceBeginsSlowShare, s.SlowMeasuresAtTheEnd)
            {
                QuickFromMeasures = s.SectionLengthsAround(_melodyStandsInTheScore) is { SomeCutLonger: true } lengths ? lengths.LongFromMeasures : 0,
            }
            : default;

        private static double PaceOf(ByLengthPitchTogetherWritingSettings s, int pace)
            => s.SectionPaceWeights.TryGetValue(Generators.Counterpoint.Figures.SectionPaces.Names[pace], out double share) ? share : 0;

        /// <summary>Ruling C204 sixteenth amendment: how long the held chord and the rest of a full stop last under the
        /// technique in force on this thread; null where they stay as composed.</summary>
        internal static (IReadOnlyDictionary<string, double> ChordLengths, IReadOnlyDictionary<string, double> RestLengths)? FullStopWeights
            => _inForce is { FullStopAtSectionEndShare: > 0 } s ? (s.FullStopLengthWeights, s.RestAfterFullStopWeights) : null;

        /// <summary>Ruling C204 sixteenth amendment: the weights of the held chord's lengths, read for the piece's last chord
        /// too; null where no technique is in force on this thread.</summary>
        internal static IReadOnlyDictionary<string, double>? LastChordWeights => _inForce?.FullStopLengthWeights;

        /// <summary>Ruling C204 sixteenth amendment: the tempo a finished piece is given, in crotchets a minute: the
        /// technique's own where one is in force on this thread, otherwise the program's (ruling C44).</summary>
        internal static int Tempo => _inForce?.Tempo ?? PieceAssembler.Tempo;

        /// <summary>Ruling C204 third amendment: the part of the quaver shares at which groups
        /// are written in a section sung at half the note values.</summary>
        internal static double SemiquaverShare => _inForce?.SemiquaverShare ?? 0;

        /// <summary>Ruling C204 fourth amendment: the runs of quick notes written into the finished
        /// piece under the technique in force on this thread; null where none are.</summary>
        internal static Generators.Counterpoint.Figures.QuaverRunShares? QuaverRunShares
            => _inForce is { QuaverRunsPerHundredCrotchets: > 0 } s
                ? new(s.QuaverRunsPerHundredCrotchets, s.AnsweredRunShare, s.RunAnswersTogetherShare,
                    s.RunAnswerCountWeights, s.RunAnswerDelayWeights, s.QuaverRunShapeWeights, s.BackAndForthBesideRunWeight)
                : null;

        /// <summary>Ruling C204 twentieth amendment: the points of imitation on a quick figure composed into the finished piece
        /// under the technique in force on this thread; null where none are.</summary>
        internal static Generators.Counterpoint.Figures.QuickFigureShares? QuickFigureShares => _inForce is { QuickFigurePointsPerHundredCrotchets: > 0 } s ? QuickFiguresOf(s) : null;

        internal static Generators.Counterpoint.Figures.QuickFigureShares QuickFiguresOf(ByLengthPitchTogetherWritingSettings s)
            => new(s.QuickFigurePointsPerHundredCrotchets, s.QuickFigureStatementCountWeights, s.QuickFigureDelayWeights, s.QuickFigureTogetherShare,
                s.QuickFigureAfterRestShare, s.QuickFigureReturnShare, s.QuickFigureRhythmWeights, s.QuickFigureNoteCountWeights,
                s.QuickFigureMelodyWeights, s.QuickFigureEntryIntervalWeights);

        /// <summary>Ruling C204 twenty-second amendment: the user's own figures with the weights the technique in force on this thread gives them; null where
        /// it uses none.</summary>
        internal static Generators.Counterpoint.Figures.EnteredFigureShares? EnteredFigureShares
            => _inForce is { } s && EnteredFiguresOf(s, Styles.EnteredFigureLibrary.Current.InForce) is { Any: true } entered ? entered : null;

        internal static Generators.Counterpoint.Figures.EnteredFigureShares EnteredFiguresOf(ByLengthPitchTogetherWritingSettings s,
            IReadOnlyList<Generators.Counterpoint.Figures.EnteredFigure> figures)
        {
            List<(Generators.Counterpoint.Figures.EnteredFigure, double)> By(IReadOnlyDictionary<string, double> weights)
                => figures.Where(f => weights.TryGetValue(f.Name, out double w) && w > 0).Select(f => (f, weights[f.Name])).ToList();
            return new(s.EnteredOrnamentsPerHundredCrotchets, By(s.EnteredOrnamentWeights).Where(f => f.Item1.CanBeAnOrnament).ToList(),
                s.EnteredVoiceToVoicePassagesPerHundredCrotchets, By(s.EnteredVoiceToVoiceWeights));
        }

        /// <summary>The way of imitating of the technique in force on this thread, for the user's own figures.</summary>
        internal static Generators.Counterpoint.Figures.QuickFigureShares? ImitationOfEnteredFigures(Generators.Counterpoint.Figures.EnteredFigureShares entered)
            => _inForce is { } s ? QuickFiguresOf(s).With(entered.TakenUp.Select(f => (f.Figure.AsQuickFigure(), f.Weight)).ToList(), entered.PointsPer100Crotchets) : null;

        /// <summary>Ruling C204 ninth amendment: the chromatic successions of triads written into the
        /// finished piece under the technique in force on this thread; null where none are.</summary>
        internal static Generators.Counterpoint.Figures.ChromaticShares? ChromaticShares
            => _inForce is { ChromaticSuccessionsPerHundredCrotchets: > 0 } s ? new(s.ChromaticSuccessionsPerHundredCrotchets, s.ChromaticSuccessionWeights,
                s.AlteredTriadWeights, s.FirstTriadLengthWeights, s.SecondTriadLengthWeights, s.ChromaticWritingByPaceWeights,
                s.HalfStepSlidesPerHundredCrotchets, s.HalfStepSlideWeights, s.ChromaticWritingNearCadenceShares) : null;

        /// <summary>Ruling C204 twenty-eighth amendment: the dissonances that voices leap into, or strike after a rest, written into the finished piece
        /// under the technique in force on this thread; null where none are.</summary>
        internal static Generators.Counterpoint.Figures.LeaptDissonanceShares? LeaptDissonanceShares
            => _inForce is { } s && LeaptDissonancesOf(s) is { Any: true } leapt ? leapt : null;

        internal static Generators.Counterpoint.Figures.LeaptDissonanceShares LeaptDissonancesOf(ByLengthPitchTogetherWritingSettings s)
            => new(s.LeapsIntoDissonancePerHundredNotes, s.DissonancesAfterARestPerHundredNotes, s.LeapIntoDissonanceWeights,
                s.LeaptDissonanceWayOutWeights, s.LeaptDissonanceLengthWeights, s.LeaptDissonanceChordWeights);

        private sealed class Scope : IDisposable
        {
            private bool _done;

            public void Dispose()
            {
                if (_done) return;
                _done = true;
                _inForce = null;
                MultiVoiceComposer.ProbeChantLedPlan = null;
                Generators.Counterpoint.Imitation.ImitationPlanner.OwnSoggettoRhythms = null;
                Generators.Counterpoint.Imitation.ImitationPlanner.BarsBeforeTheGivenMelody = 0;
                Generators.Counterpoint.Imitation.ImitationPlanner.OpeningStatedByTheFirstVoiceAlone = false;
                MultiVoiceComposer.ProbeScaffoldReplace = null;
                JointVoiceSearchEngine.ProbeBarRhythms = null;
                JointVoiceSearchEngine.ProbeNoteLengths = null;
                JointVoiceSearchEngine.ProbeNoteRhythmScale = 0;
                JointVoiceSearchEngine.ProbeNotePassingAhead = 0;
                JointVoiceSearchEngine.ProbeNoteNoPassPrice = 0;
                JointVoiceSearchEngine.ProbeNoteLengthFactorByVoice = null;
                JointVoiceSearchEngine.ProbeCrossingLengthFactorLowest = 0;
                JointVoiceSearchEngine.ProbeCrossingLengthFactorUpper = 0;
                JointVoiceSearchEngine.ProbeAllStrikeLengthFactor = 0;
                JointVoiceSearchEngine.ProbeCrotchetAfterCrotchetFactor = 0;
                JointVoiceSearchEngine.ProbeCrotchetRunsAlsoAroundAGivenMelody = false;
                JointVoiceSearchEngine.ProbeFigureShapeStatementDiscount = null;
                JointVoiceSearchEngine.ProbeMovePrices = null;
                JointVoiceSearchEngine.ProbeMovePriceByVoice = null;
                JointVoiceSearchEngine.ProbeWeakCrotchetMovePrices = null;
                JointVoiceSearchEngine.ProbeRockingPrice = 0;
                JointVoiceSearchEngine.ProbeRockingWithheldShare = 0;
                JointVoiceSearchEngine.ProbeStepsOnlyShare = 0;
                JointVoiceSearchEngine.ProbeStepsOnlySameShare = 0;
                JointVoiceSearchEngine.ProbeStepsOnlyConsonantOverHeld = false;
                JointVoiceSearchEngine.ProbeInflectedReturnRefused = false;
                JointVoiceSearchEngine.ProbeOffCrotchetPassingPreference = null;
                JointVoiceSearchEngine.ProbeHeldPassingPreference = 0;
                JointVoiceSearchEngine.ProbePassingCrotchetPassesChordTest = false;
                JointVoiceSearchEngine.ProbePassingOnlyShare = 0;
                JointVoiceSearchEngine.ProbeNeighbourWithheldShare = 0;
                JointVoiceSearchEngine.ProbeLowestFallingCrotchetDissonantWithAllWithheld = default;
                JointVoiceSearchEngine.ProbeLowestStepIntoUnisonWithheld = default;
                JointVoiceSearchEngine.ProbeMiddleCrotchetWeakShare = 0;
                JointVoiceSearchEngine.ProbeStrongCrotchetWithheldShare = 0;
                GrammarParser.ProbeUpperNeighbourRefused = false;
                GrammarParser.ProbeUpperNeighbourExitRefused = false;
                JointVoiceSearchEngine.ProbeLowerNeighbourPrice = 0;
                GrammarParser.ProbeLowerNeighbourExitFourthOnly = false;
                GrammarParser.ProbeLowerNeighbourExitRefused = false;
                JointVoiceSearchEngine.ProbeHeldLowerNeighbourPrice = 0;
                JointVoiceSearchEngine.ProbeDissonanceBeforeRestRefused = false;
                JointVoiceSearchEngine.ProbeClosingOnHeldToneRefused = false;
                JointVoiceSearchEngine.ProbeLastNoteBeforeRestWhole = false;
                JointVoiceSearchEngine.ProbeIncompleteTriadPrice = 0;
                JointVoiceSearchEngine.ProbeCompleteTriadStrength = 0;
                JointVoiceSearchEngine.ProbeVoiceCrossingPrice = 0;
                JointVoiceSearchEngine.ProbeMinorTriadPrice = 0;
                JointVoiceSearchEngine.ProbeRootMovePrices = null;
                JointVoiceSearchEngine.ProbeLastNotePricePerBit = 0;
                JointVoiceSearchEngine.ProbeLastNoteTable = null;
                JointVoiceSearchEngine.ProbeOpeningIsFirstNoteOnly = false;
                JointVoiceSearchEngine.ProbePrevReferenceAtNoteEnd = false;
                JointVoiceSearchEngine.ProbeInflectionClashRefused = false;
                JointVoiceSearchEngine.ProbeLowPairRefused = false;
                JointVoiceSearchEngine.ProbeNaturalBeforeSharpenedWithheldShare = 0;
                JointVoiceSearchEngine.ProbeNoteModeHeldSideSuspends = false;
                JointVoiceSearchEngine.ProbeHeldStepDownOnlyShare = 0;
                JointVoiceSearchEngine.ProbeHeldStepDownOnlyShareLowest = null;
                JointVoiceSearchEngine.ProbeSuspenderOnlyShare = 0;
                JointVoiceSearchEngine.ProbeSuspenderOnlyMinimShare = null;
                JointVoiceSearchEngine.ProbeSuspenderUpperOnly = false;
                JointVoiceSearchEngine.ProbeOverHeldLowestWithheldStart = 0;
                JointVoiceSearchEngine.ProbeOverHeldLowestWithheldMiddle = 0;
                JointVoiceSearchEngine.ProbeMiddleLongDissonantWithheldShare = 0;
                JointVoiceSearchEngine.ProbeHeldLowestUnderStrikeWithheldShare = 0;
                JointVoiceSearchEngine.ProbeHeldThroughMiddleStrikeWithheldShare = 0;
                JointVoiceSearchEngine.ProbeStruckOverHeldStepDownOnlyShare = 0;
                JointVoiceSearchEngine.ProbeHeldUnderStrikeNotDownWithheldShare = 0;
                JointVoiceSearchEngine.ProbeStruckOverHeldNotDownPrice = null;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>
    /// Ruling C156 ninth amendment (2026-11-27), his "yes, lengthen it and stage the
    /// suspension if that's consistent with practice": at a close inside the piece where
    /// the cadence planner would stage the cantizans suspension against the sounding
    /// chant, the chant's note before its last is held a semibreve, so that the
    /// suspension is sung against a semibreve as Palestrina's always is. Every later note
    /// moves later by the time added; the pitches and every earlier note stand as they
    /// were; the piece grows. The lengthened note carries the source relation
    /// <see cref="SourceRelationKind.LengthenedForCadence"/>, which the planner reads.
    /// <para>Palestrina's four-voice movements (CadentialTritoneProbe, section 8 of
    /// Design, etc\CADENTIAL_TRITONE_MEASUREMENT_2026-11-26.md): the voice that steps down
    /// to the final holds its note before the final a semibreve or longer in 99.8% of his
    /// 3,096 suspension cadences; the dissonance begins at the start of a semibreve in
    /// 98.1%; the suspended note is prepared for more than a crotchet in 99.8%. So the
    /// note is lengthened only where that practice follows: it already begins a semibreve
    /// (the dissonance on the strong minim), and the note before it, which carries the
    /// preparation, is a whole number of minims and runs into it with no rest.</para>
    /// </summary>
    public static class ChantCloseLengthening
    {
        private const long Semibreve = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const long Minim = Semibreve / 2;

        /// <summary>The melody to compose against, its phrases in the new times, the start
        /// of each note before a last note that was held a semibreve, the time added in
        /// all, and the start of each note before those that was lengthened as well (the
        /// tenth amendment's experiment); starts in the new times.</summary>
        public sealed record Result(
            MelodyAsset Melody, IReadOnlyList<ChrononSpan> Phrases, IReadOnlyList<long> LengthenedAt, long AddedChronons,
            IReadOnlyList<long> NoteBeforeLengthenedAt);

        /// <summary>
        /// Lengthens the chant's note before its last at every close inside the piece that
        /// qualifies (<see cref="Qualifies"/>). <paramref name="phrases"/> are the melody's
        /// phrases (the last is the piece's own close and is left alone). A melody with a
        /// generator recipe is returned as it is: its phrases are read from the recipe's
        /// words, and only the as-written melody (no recipe) reaches this step.
        /// Idempotent: a lengthened note is a semibreve and is not lengthened again.
        /// <para><paramref name="lengthenNoteBefore"/> (ruling C156 tenth amendment, an
        /// experiment on its own switch): where the pitches allow the suspension but the
        /// note before the last does not begin a semibreve, the chant's note before it is
        /// lengthened too, by the time that brings the next note to the start of a
        /// semibreve, where it thereby becomes a minim or a semibreve
        /// (<see cref="NoteBeforeNeeds"/>); it carries the source relation
        /// <see cref="SourceRelationKind.LengthenedBeforeCadence"/>.</para>
        /// <para><paramref name="lengthenTwoNotesBefore"/> (ruling C156 thirteenth amendment,
        /// an experiment on its own switch, read only while
        /// <paramref name="lengthenNoteBefore"/> is on): where lengthening the one note
        /// before does not serve, the chant's TWO notes before the held note are lengthened
        /// (<see cref="TwoNotesBeforeNeed"/>), each to a minim or a semibreve, so that
        /// every close whose pitches allow the suspension can take it; both carry
        /// <see cref="SourceRelationKind.LengthenedBeforeCadence"/>.</para>
        /// </summary>
        public static Result Apply(
            MelodyAsset melody, IReadOnlyList<ChrononSpan> phrases, int finalisMidi, CadencePlannerOptions options,
            bool lengthenNoteBefore = false, CadenceExperiments? experiments = null, ModeContext? mode = null,
            bool lengthenTwoNotesBefore = false)
        {
            // C156 eleventh amendment (experiments, off as shipped): the closes the planner
            // then stages the suspension at are prepared here as well.
            bool phrygianToo = experiments is { SuspensionAtThePhrygianClose: true };
            bool otherDegreesToo = experiments is { SuspensionCadencesOnOtherDegrees: true };
            // C156 twelfth amendment (an experiment, off as shipped): so are the closes
            // where two written voices make the cadence while the chant holds another tone
            // of it (<paramref name="mode"/> gives the arrival tones the mode holds).
            bool betweenWrittenToo = experiments is { SuspensionCadencesBetweenTwoWrittenVoices: true } && mode is not null;
            if (melody is null) throw new ArgumentNullException(nameof(melody));
            if (phrases is null) throw new ArgumentNullException(nameof(phrases));
            var unchanged = new Result(melody, phrases, Array.Empty<long>(), 0, Array.Empty<long>());
            if (melody.Recipe is not null || phrases.Count < 2) return unchanged;
            if (!options.PlanCadences || !options.SuspensionsAtFullGrades || !options.FullWhereChantLandsOnFinal)
                return unchanged;

            var events = MultiVoiceComposer.ReadCfEvents(melody).OrderBy(e => e.StartChronons).ToList();
            if (events.Count < 3) return unchanged;

            // Phrase membership by start, the planner's own arithmetic.
            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }
            var members = new List<int>[phrases.Count];
            for (int p = 0; p < phrases.Count; p++) members[p] = new List<int>();
            for (int i = 0; i < events.Count; i++) members[PhraseOf(events[i].StartChronons)].Add(i);

            // Where to add time: the end of each qualifying note, and how much. The phrases
            // are taken in order, and each close is judged WHERE IT THEN STANDS: every
            // lengthening before it has moved it later (by a minim where a minim became a
            // semibreve), which changes where in the semibreve its notes begin.
            var adds = new List<(int Index, long At, long Add, SourceRelationKind Relation)>();
            long movedSoFar = 0;
            for (int p = 0; p < phrases.Count - 1; p++)
            {
                var m = members[p];
                if (m.Count < 3) continue;
                VoiceEvent Moved(VoiceEvent e) => e with { StartChronons = e.StartChronons + movedSoFar };
                var ante = Moved(events[m[^3]]); var penult = Moved(events[m[^2]]); var last = Moved(events[m[^1]]);
                if (penult.LengthChronons >= Semibreve) continue;           // nothing to lengthen
                if (!PitchesAllow(ante, penult, last, finalisMidi, phrygianToo, otherDegreesToo)
                    && !(betweenWrittenToo && CadenceBetweenWrittenVoices.AdmitsByPitch(
                        m[^2], ante.Pitch, penult.Pitch, last.Pitch, mode!.Value, experiments!)))
                    continue;
                // The tenth amendment's experiment: time added to the note before, so that
                // the note before the last begins a semibreve.
                long before = 0, beforeThat = 0;
                if (!PreparesForSuspension(ante, penult))
                {
                    if (!lengthenNoteBefore) continue;
                    before = NoteBeforeNeeds(ante, penult);
                    if (before == 0)
                    {
                        // The thirteenth amendment's experiment: where the one note does
                        // not serve, the two notes before the held note are lengthened.
                        if (!lengthenTwoNotesBefore) continue;
                        VoiceEvent? anteAnte = m.Count >= 4 ? Moved(events[m[^4]]) : null;
                        (before, beforeThat) = TwoNotesBeforeNeed(anteAnte, ante, penult);
                        if (before == 0 && beforeThat == 0) continue;
                    }
                    if (beforeThat > 0)
                        adds.Add((m[^4], events[m[^4]].StartChronons + events[m[^4]].LengthChronons, beforeThat,
                            SourceRelationKind.LengthenedBeforeCadence));
                    if (before > 0)
                        adds.Add((m[^3], events[m[^3]].StartChronons + ante.LengthChronons, before,
                            SourceRelationKind.LengthenedBeforeCadence));
                }
                long add = Semibreve - penult.LengthChronons;
                adds.Add((m[^2], events[m[^2]].StartChronons + penult.LengthChronons, add,
                    SourceRelationKind.LengthenedForCadence));
                movedSoFar += beforeThat + before + add;
            }
            if (adds.Count == 0) return unchanged;

            var (result, newPhrases, startsOf) = WithNotesLengthened(melody, phrases, events,
                adds.Select(a => (a.Index, a.Add, a.Add, a.Relation)).ToList());
            return new Result(result, newPhrases, startsOf(SourceRelationKind.LengthenedForCadence), adds.Sum(a => a.Add),
                startsOf(SourceRelationKind.LengthenedBeforeCadence));
        }

        /// <summary>
        /// The melody with some of its notes held longer and every later note moved later, its
        /// phrases in the new times, and the new starts of the notes lengthened under a relation.
        /// </summary>
        /// <param name="events">The melody's notes in order of time.</param>
        /// <param name="adds">For each lengthened note, in order: its index, the time added to it,
        /// and the time by which the notes after it move. Where the two differ, the rest after the
        /// note takes the difference.</param>
        internal static (MelodyAsset Melody, IReadOnlyList<ChrononSpan> Phrases, Func<SourceRelationKind, List<long>> StartsOf)
            WithNotesLengthened(MelodyAsset melody, IReadOnlyList<ChrononSpan> phrases, IReadOnlyList<VoiceEvent> events,
                IReadOnlyList<(int Index, long Add, long Shift, SourceRelationKind Relation)> adds)
        {
            // A moment moves with every lengthened note that ends at it or before it.
            long EndOf(int index) => events[index].StartChronons + events[index].LengthChronons;
            long Map(long x) => x + adds.Where(a => EndOf(a.Index) <= x).Sum(a => a.Shift);
            // Where a phrase ends with a lengthened note, it ends with it still.
            long MapEnd(long x) => x + adds.Where(a => EndOf(a.Index) <= x).Sum(a => EndOf(a.Index) == x ? a.Add : a.Shift);
            var lengthened = adds.ToDictionary(a => a.Index);
            var moved = new List<VoiceEvent>(events.Count);
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                long start = Map(e.StartChronons);
                if (lengthened.TryGetValue(i, out var a))
                    moved.Add(e with
                    {
                        StartChronons = start,
                        LengthChronons = e.LengthChronons + a.Add,
                        Provenance = new NoteProvenance(e.Provenance.HasSource ? e.Provenance.SourceIndex : i, a.Relation),
                    });
                else
                    moved.Add(e with { StartChronons = start });
            }
            var newPhrases = phrases
                .Select(s => { long a = Map((long)s.Start), b = MapEnd((long)s.End); return new ChrononSpan((ulong)a, (ulong)(b - a)); })
                .ToList();
            long added = MapEnd((long)melody.TotalChronons) - (long)melody.TotalChronons;

            // One bar holds the whole line, as CantusFirmusAsWritten.Keep writes it.
            var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
            foreach (var e in moved)
                bar.AddEventDirect(new ZyNote((ulong)e.StartChronons, (ulong)e.LengthChronons, e.Pitch,
                    velocity: 90, channel: 0, sourceKind: EventSourceKind.Generated)
                {
                    AbsoluteStartTime = (ulong)e.StartChronons,
                    MetricChronons = (ulong)e.LengthChronons,
                    Role = e.Role,
                    Provenance = e.Provenance,
                });
            var result = melody with
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar),
                BarKind = SurfaceBarKind.Metric,
                TotalChronons = checked(melody.TotalChronons + (ulong)added),
                // Timeline-bound extras do not survive retiming (the normalizer's rule).
                FunctionCurves = ImmutableArray<MelodyFunctionCurve>.Empty,
                VelocityEnvelope = null,
                HoleSpans = ImmutableArray<ChrononSpan>.Empty,
                ResponsorialSections = ImmutableArray<ResponsorialSectionSpan>.Empty,
            };
            List<long> StartsOf(SourceRelationKind relation) => adds.Where(a => a.Relation == relation)
                .Select(a => Map(events[a.Index].StartChronons)).ToList();
            return (result, newPhrases, StartsOf);
        }

        /// <summary>
        /// Whether the planner would stage the cantizans suspension at this close once the
        /// chant's note before its last is held a semibreve: the chant lands on the mode's
        /// final (the Full grade inside the piece, ruling C139); it does not come down a
        /// semitone onto it (the Phrygian close, where no suspension is staged); the
        /// suspended final is consonant against the chant's note before the two and
        /// dissonant against its note before the last (the planner's own test, against the
        /// final an octave above the chant's last note); and Palestrina's practice follows
        /// (<see cref="PreparesForSuspension"/>).
        /// </summary>
        public static bool Qualifies(VoiceEvent ante, VoiceEvent penult, VoiceEvent last, int finalisMidi)
            => PitchesAllow(ante, penult, last, finalisMidi) && PreparesForSuspension(ante, penult);

        /// <summary>The pitch half of <see cref="Qualifies"/>: the chant lands on the mode's
        /// final, not from a semitone above, and the suspended final is consonant against
        /// the chant's note before the two and dissonant against its note before the last.
        /// <para>C156 eleventh amendment (experiments, off as shipped):
        /// <paramref name="phrygianToo"/> admits the close the chant comes down a semitone
        /// onto, <paramref name="otherDegreesToo"/> the close on a degree other than the
        /// mode's final.</para></summary>
        public static bool PitchesAllow(VoiceEvent ante, VoiceEvent penult, VoiceEvent last, int finalisMidi,
            bool phrygianToo = false, bool otherDegreesToo = false)
        {
            int t = last.Pitch;
            if (!otherDegreesToo && (((t - finalisMidi) % 12) + 12) % 12 != 0) return false;
            if (!phrygianToo && penult.Pitch == t + 1) return false;
            int close = t + 12;
            if (!CadencePlanner.ConsonantWithChant(close, ante.Pitch)) return false;
            return !CadencePlanner.ConsonantWithChant(close, penult.Pitch);
        }

        /// <summary>
        /// Ruling C156 tenth amendment (an experiment on its own switch): the time to add
        /// to the chant's note before (<paramref name="ante"/>) so that the note before the
        /// last (<paramref name="penult"/>) begins a semibreve; 0 where none serves. It
        /// serves only where the two run together with no rest, the note before the last
        /// does not begin a semibreve already, and the lengthened note comes out a minim or
        /// a semibreve (Palestrina's stepping voice sings a minim there in 54.1% of his
        /// suspension cadences and a semibreve in 21.1%; a dotted minim in 0.6%). After
        /// it, <see cref="PreparesForSuspension"/> holds.
        /// </summary>
        public static long NoteBeforeNeeds(VoiceEvent ante, VoiceEvent penult)
        {
            if (ante.StartChronons + ante.LengthChronons != penult.StartChronons) return 0;
            long shift = (Semibreve - penult.StartChronons % Semibreve) % Semibreve;
            if (shift == 0) return 0;
            long length = ante.LengthChronons + shift;
            return length == Minim || length == Semibreve ? shift : 0;
        }

        /// <summary>
        /// Ruling C156 thirteenth amendment (an experiment on its own switch, his "yes,
        /// build it on its own switch and measure" of 2026-11-28): the time to add to the
        /// chant's note before the held note (<paramref name="ante"/>) and to the note
        /// before that (<paramref name="anteAnte"/>; null where the phrase has none), so
        /// that the held note (<paramref name="penult"/>) begins a semibreve and the note
        /// before it is one minim or one semibreve (or already a whole number of minims);
        /// (0, 0) where nothing serves. A lengthened note comes out a minim or a
        /// semibreve, as under the tenth amendment (Palestrina's stepping voice sings a
        /// minim before its semibreve in 54.1% of his suspension cadences and a semibreve
        /// in 21.1%). Of the ways that serve, the one adding the least time is taken, and
        /// among equals the one adding less to the earlier note, which keeps every
        /// lengthened note on a minim of the bar: a crotchet before a held note on the
        /// bar's third crotchet becomes a minim with the crotchet before it (one crotchet
        /// added to each); a crotchet before a held note that already begins a bar
        /// becomes a semibreve and the crotchet before it a minim (four crotchets added).
        /// The notes run into each other with no rest. After it,
        /// <see cref="PreparesForSuspension"/> holds.
        /// </summary>
        public static (long Before, long BeforeThat) TwoNotesBeforeNeed(VoiceEvent? anteAnte, VoiceEvent ante, VoiceEvent penult)
        {
            if (ante.StartChronons + ante.LengthChronons != penult.StartChronons) return (0, 0);
            long shift = (Semibreve - penult.StartChronons % Semibreve) % Semibreve;
            bool earlier = anteAnte is { } e && e.StartChronons + e.LengthChronons == ante.StartChronons;
            long earlierNow = earlier ? anteAnte!.Value.LengthChronons : 0;

            // What each note may become: itself where it is already fit, a minim, a semibreve.
            var anteLengths = new List<long>(3);
            if (ante.LengthChronons >= Minim && ante.LengthChronons % Minim == 0) anteLengths.Add(ante.LengthChronons);
            if (ante.LengthChronons < Minim) anteLengths.Add(Minim);
            if (ante.LengthChronons < Semibreve) anteLengths.Add(Semibreve);
            var earlierLengths = new List<long>(3) { earlierNow };
            if (earlier && earlierNow < Minim) earlierLengths.Add(Minim);
            if (earlier && earlierNow < Semibreve) earlierLengths.Add(Semibreve);

            (long Before, long BeforeThat) best = (0, 0);
            long bestTotal = long.MaxValue;
            foreach (long anteLength in anteLengths)
                foreach (long earlierLength in earlierLengths)
                {
                    long a = anteLength - ante.LengthChronons;
                    long b = earlierLength - earlierNow;
                    if (a + b == 0 || ((a + b - shift) % Semibreve + Semibreve) % Semibreve != 0) continue;
                    if (a + b < bestTotal || (a + b == bestTotal && b < best.BeforeThat))
                    {
                        best = (a, b);
                        bestTotal = a + b;
                    }
                }
            return best;
        }

        /// <summary>
        /// Palestrina's form of the suspension against the chant: the chant's note before
        /// its last begins at the start of a semibreve (where his dissonance falls in 98.1%
        /// of his suspension cadences), and the note before it runs into it with no rest
        /// and is a whole number of minims (one minim or more), so that the voice above can
        /// hold its preparation for a minim or more (his: more than a crotchet in 99.8%).
        /// </summary>
        public static bool PreparesForSuspension(VoiceEvent ante, VoiceEvent penult)
            => penult.StartChronons % Semibreve == 0
               && ante.StartChronons + ante.LengthChronons == penult.StartChronons
               && ante.LengthChronons >= Minim
               && ante.LengthChronons % Minim == 0;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.Form;

namespace Zylafaun.Services.Composing;

/// <summary>
/// A piece plan CUT FROM THE GIVEN MELODY (2026-11-14, his design, stage one; built in the
/// test program, and since ruling C154, 2026-11-23, the plan of the ByLengthPitchTogether writing
/// technique in the app: <see cref="ByLengthPitchTogetherWriting"/> calls <see cref="BuildBars"/>).
/// The melody is cut at bar lines
/// into sections of 5 to 10 bars; each section is one point of imitation whose soggetto is the
/// section's own first notes and whose cadence falls on the melody's note at the section's
/// close. A cut is taken only where that note passes the cadence test: STRICT (a note the mode
/// closes on: its final, fifth or third, reached by step) or LOOSE (a note of the chord on one
/// of those degrees; the cadence then closes on that chord's root). Where no cut of a section
/// passes, the note nearest seven bars on is taken and counted as failed, its cadence on the
/// mode's final (ruling C154 second amendment, 2026-12-12: until then such a section ran to
/// the melody's last note). The transposed forms and the scoring
/// of cuts against Palestrina's soggetti are later stages.
/// </summary>
public static class ChantLedPlanBuilder
{
    /// <summary>False = the soggetto keeps the melody's own length, as before the bar-line
    /// correction; for comparison only (the test program's SILENT_FRAME_SOGGETTO_END=asis
    /// sets <see cref="ProbeSoggettoKeepsMelodyLength"/>).</summary>
    public static bool SoggettoEndsOnBarLine => !ProbeSoggettoKeepsMelodyLength;

    /// <summary>Test switch, per thread; false in the app.</summary>
    [ThreadStatic] internal static bool ProbeSoggettoKeepsMelodyLength;

    /// <summary>Ruling C202 (2026-12-24): the lengths, in whole measures, a section of the plan
    /// is cut to: the length aimed at, the shortest and the longest. A cut that would leave
    /// less than the shortest before the melody's end is not made. The writing technique hands
    /// over its own values; the defaults are the figures that stood in the code before.</summary>
    public readonly record struct SectionLengths(int AimedAtMeasures, int ShortestMeasures, int LongestMeasures,
        double MeasuresMoreForEachSoggettoTone = 0)
    {
        public SectionLengths() : this(7, 4, 12) { }

        /// <summary>Ruling C204, thirty-seventh amendment (2027-01-01, his "The phrases seem too short"): the sections that
        /// are to be sung at half the note values are cut this many times as long. 1 or less: no section is told from
        /// another.</summary>
        public double QuickFactor { get; init; } = 1;

        /// <summary>The part of the piece's time, as it sounds, those sections are to have.</summary>
        public double QuickShare { get; init; }

        internal bool SomeCutLonger => QuickFactor > 1 && QuickShare > 0;

        /// <summary>The three lengths for a section that is to be sung at half the note values.</summary>
        internal SectionLengths ForAQuickSection => this with
        {
            AimedAtMeasures = Math.Max(1, (int)Math.Round(AimedAtMeasures * QuickFactor, MidpointRounding.AwayFromZero)),
            ShortestMeasures = Math.Max(1, (int)Math.Round(ShortestMeasures * QuickFactor, MidpointRounding.AwayFromZero)),
            LongestMeasures = Math.Max(1, (int)Math.Round(LongestMeasures * QuickFactor, MidpointRounding.AwayFromZero)),
        };

        /// <summary>The composed length, in measures, from which a section counts as one cut longer.</summary>
        internal double LongFromMeasures => AimedAtMeasures * Math.Sqrt(QuickFactor);

        /// <summary>Ruling C208 first amendment (2026-12-31): the number of soggetto notes the three
        /// lengths are for. A section whose soggetto has more is longer.</summary>
        public const int SoggettoTonesTheLengthsAreFor = 5;

        /// <summary>C208 first amendment: the three lengths for a section whose soggetto has
        /// <paramref name="tones"/> notes: each longer by <see cref="MeasuresMoreForEachSoggettoTone"/>
        /// for every note beyond five, in whole measures. A soggetto of five notes or fewer has the
        /// lengths as they stand.</summary>
        public SectionLengths For(int tones)
        {
            int more = (int)Math.Round(Math.Max(0, MeasuresMoreForEachSoggettoTone) * Math.Max(0, tones - SoggettoTonesTheLengthsAreFor),
                MidpointRounding.AwayFromZero);
            return more == 0 ? this : this with
            {
                AimedAtMeasures = AimedAtMeasures + more, ShortestMeasures = ShortestMeasures + more, LongestMeasures = LongestMeasures + more,
            };
        }
    }

    /// <summary>Ruling C208 first amendment (2026-12-31, his "If the user does not set a number, the
    /// system should set a number between 4 and 9"): how many notes each section's soggetto has.
    /// <paramref name="Tones"/> is the user's number, the same for every section.
    /// <paramref name="DrawnWeights"/>, where given, are the weights of 4, 5, 6 ... notes: each
    /// section then draws its own number among them, from the melody and the section's place in
    /// it, so the same melody gives the same plan. The draw is of the weights alone, never of what
    /// the section before had.</summary>
    /// <remarks><paramref name="FirstSectionAtMost"/> (ruling C222; 0 = no limit): where the sections draw
    /// their numbers, the first section's soggetto has no more notes than this. Set where an
    /// opening before a given melody has no room for the slow statement of the number drawn.</remarks>
    public readonly record struct SoggettoLengths(int Tones, IReadOnlyList<double>? DrawnWeights = null, int FirstSectionAtMost = 0)
    {
        /// <summary>The number of notes the first of <see cref="DrawnWeights"/> stands for.</summary>
        public const int FewestDrawn = 4;

        public static implicit operator SoggettoLengths(int tones) => new(tones);

        /// <summary>True where each section draws its own number.</summary>
        public bool Drawn => DrawnWeights is { Count: > 0 } weights && weights.Any(w => w > 0);

        /// <summary>The number of notes of the soggetto of section <paramref name="section"/> (from 0).</summary>
        public int Of(long melodySeed, int section)
        {
            if (!Drawn) return Tones;
            int drawn = DrawnFor(melodySeed, section);
            return section == 0 && FirstSectionAtMost >= FewestDrawn ? Math.Min(drawn, FirstSectionAtMost) : drawn;
        }

        private int DrawnFor(long melodySeed, int section)
        {
            double total = DrawnWeights!.Sum(w => Math.Max(0, w));
            double at = Roll(melodySeed, section, 0x2C7) * total;
            for (int i = 0; i < DrawnWeights!.Count; i++)
            {
                at -= Math.Max(0, DrawnWeights[i]);
                if (at < 0) return FewestDrawn + i;
            }
            return FewestDrawn + DrawnWeights.Count - 1;
        }
    }

    /// <summary>Test switch, per thread; false in the app (the test program's
    /// SILENT_FRAME_FRAME_PITCH=final): in <see cref="BuildFree"/> the frame's notes after
    /// the soggetto all stand on the mode's final.</summary>
    [ThreadStatic] internal static bool ProbeFrameStepsOnFinal;

    /// <summary>Test switch, per thread; false in the app (the test program's
    /// SILENT_FRAME_SECTION_TO_END=on): the cuts as before ruling C154's second amendment
    /// (2026-12-12), where a section in which no note of 4 to 12 bars on passed the cadence
    /// test ran to the melody's last note. For comparison only.</summary>
    [ThreadStatic] internal static bool ProbeSectionMayRunToTheMelodysEnd;

    /// <summary>Measuring switch, per thread; false in the app (2026-12-31, the measurement open
    /// since 2026-12-26): a section of the plan begins only where a phrase of the Cantus begins,
    /// as long as a phrase begins within the section's lengths; where none does, the cut is made
    /// as before. The composer hands over the phrases' beginnings (<see cref="ProbeCantusPhraseStarts"/>).</summary>
    [ThreadStatic] internal static bool ProbeSectionsBeginOnlyWithCantusPhrases;

    /// <summary>The moments at which the phrases of the Cantus begin, for
    /// <see cref="ProbeSectionsBeginOnlyWithCantusPhrases"/>; null in the app.</summary>
    [ThreadStatic] internal static IReadOnlyList<long>? ProbeCantusPhraseStarts;

    /// <summary>
    /// Stage two (2026-11-14, his "Yes, solve the difficulty"): cuts at ANY note of the melody,
    /// and a frame written here in place of the emitter's. A section ends at a note usable as a
    /// cadence (strict or loose) that lasts a minim or longer; the closing frame note is that
    /// note, exactly as long as it lasts; the next section begins on the melody's very next
    /// note, wherever in the bar. No pause bar is added: where the melody rests the frame is
    /// empty, where it does not the sections abut. The frame under a section: the soggetto's
    /// tones (the melody's own first notes), then steps on the bar lines; a part-bar at either
    /// end is cut at the half-bar line as well, so no step is three crotchets long.
    /// </summary>
    public static (FormPlan Plan, FigureVocabulary Source, IReadOnlyList<VoiceEvent> Events,
        IReadOnlyList<(ulong Start, ulong End)> Phrases, string Report) BuildFree(
        IReadOnlyList<VoiceEvent> melody, ModeContext mode, bool strict, SoggettoLengths? soggetto = null,
        IReadOnlyList<double>? cadenceDegreeShares = null, SectionLengths? lengths = null)
    {
        var sections = lengths ?? new SectionLengths();
        var soggettoTones = soggetto ?? new SoggettoLengths(4);
        if (cadenceDegreeShares is not { Count: 7 })
            return BuildFreeCuts(melody, mode, strict, soggettoTones, null, null, sections);
        // Ruling C180 fourth amendment (an experiment, off as shipped): the cuts as they
        // stand, then each cadence's tone drawn among the tones whose chord holds the
        // melody's note at the cut (CadenceDegreeDraw). The piece's last cadence, and a cut
        // that found no usable cadence note, are left as they are.
        var cutNotes = new List<int>();
        BuildFreeCuts(melody, mode, strict, soggettoTones, cutNotes, null, sections);
        long drawSeed = 17;
        foreach (var e in melody.OrderBy(e => e.StartChronons))
            drawSeed = unchecked(drawSeed * 31 + e.Pitch + e.StartChronons / ((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4));
        var drawn = CadenceDegreeDraw.Draw(cutNotes, mode, cadenceDegreeShares, drawSeed);
        return BuildFreeCuts(melody, mode, strict, soggettoTones, null, drawn, sections);
    }

    /// <summary>Ruling C194 (2026-12-20), per thread; null in every other case: the moment from
    /// which the line the plan is cut from is no longer the given melody but what follows it in
    /// the span (<c>ByLengthPitchTogetherWriting.WithTheMeasuresAfter</c>). A section of the
    /// plan ends with the melody's last note and the next begins with the first note after it.</summary>
    [ThreadStatic] internal static long? SecondPartFrom;

    /// <summary>Ruling C224 stage 2 (2027-01-01), per thread; null in every other case: the
    /// moments, in order, at which a voice that the user's rests held silent comes in again. No
    /// section of the plan runs across such a moment: a section ends with the last note of the
    /// line before it and the next begins with the first note at or after it, so that a voice
    /// that comes in does so where a section begins, with its soggetto.</summary>
    [ThreadStatic] internal static IReadOnlyList<long>? SectionsAlsoBeginAt;

    /// <summary><see cref="BuildFree"/>'s work. <paramref name="cutNotes"/>, where given,
    /// takes for each section the pitch of the melody's note it closes on (-1 for the
    /// piece's last section and for a section with no usable cadence note);
    /// <paramref name="drawnCloses"/>, where given, names each section's cadence tone in place
    /// of the test's (a negative entry leaves the test's).</summary>
    private static (FormPlan Plan, FigureVocabulary Source, IReadOnlyList<VoiceEvent> Events,
        IReadOnlyList<(ulong Start, ulong End)> Phrases, string Report) BuildFreeCuts(
        IReadOnlyList<VoiceEvent> melody, ModeContext mode, bool strict, SoggettoLengths soggettoLengths,
        List<int>? cutNotes, IReadOnlyList<int>? drawnCloses, SectionLengths lengths)
    {
        long w = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE, half = w / 2;
        var notes = melody.OrderBy(e => e.StartChronons).ToList();
        // C208 first amendment: the seed of the sections' own numbers of soggetto notes, the melody's.
        long lengthSeed = 29;
        if (soggettoLengths.Drawn)
            foreach (var e in notes) lengthSeed = unchecked(lengthSeed * 41 + e.Pitch + e.StartChronons / (w / 4));
        long paceSeed = 31;
        double quickTime = 0, slowTime = 0;
        if (lengths.SomeCutLonger)
            foreach (var e in notes) paceSeed = unchecked(paceSeed * 43 + e.Pitch + e.StartChronons / (w / 4));
        long End(int i) => notes[i].StartChronons + notes[i].LengthChronons;
        int Pc(int p) => ((p % 12) + 12) % 12;
        int final = Pc(mode.Finalis);
        int third = mode.IsInMode(mode.Finalis + 4) ? (final + 4) % 12 : (final + 3) % 12;
        int[] closes = { final, (final + 7) % 12, third };
        int DegreesBetween(int a, int b)
        {
            int steps = 0, p = a, dir = Math.Sign(b - a);
            while (dir != 0 && (dir > 0 ? p < b : p > b)) { do p += dir; while (!mode.IsInMode(p)); steps += dir; }
            return steps;
        }
        (bool Passes, int Close) Test(int j)
        {
            int note = notes[j].Pitch;
            if (strict)
            {
                bool byStep = j > 0 && End(j - 1) == notes[j].StartChronons
                    && Math.Abs(note - notes[j - 1].Pitch) is 1 or 2;
                return (closes.Contains(Pc(note)) && byStep, note);
            }
            foreach (int root in closes.OrderBy(c => c == Pc(note) ? 0 : 1))
            {
                int above = (Pc(note) - root + 12) % 12;
                if (above is (0 or 3 or 4 or 7) && mode.IsInMode(note - above)) return (true, note - above);
            }
            return (false, note);
        }

        var points = new List<FormPointPlan>();
        var figures = new List<MelodicFigure>();
        var events = new List<VoiceEvent>();
        var phrases = new List<(ulong Start, ulong End)>();
        var report = new List<string>();
        int failed = 0, first = 0;
        while (first < notes.Count)
        {
            long s = notes[first].StartChronons;
            // Ruling C194: the line's part this section lies in. Where the line goes on after
            // the given melody (SecondPartFrom), no section runs from the melody into what
            // follows it: the melody's own last note ends a section as the line's last does.
            int partEnd = notes.Count;
            if (SecondPartFrom is long secondFrom && s < secondFrom)
            {
                int k = notes.FindIndex(first, n => n.StartChronons >= secondFrom);
                if (k > first) partEnd = k;
            }
            // Ruling C224 stage 2: nor across a moment at which a voice held silent comes in again.
            if (SectionsAlsoBeginAt is { Count: > 0 } changes)
                foreach (long change in changes)
                {
                    if (change <= s) continue;
                    int k = notes.FindIndex(first, n => n.StartChronons >= change);
                    if (k > first && k < partEnd) partEnd = k;
                    break;
                }
            // C208 first amendment: this section's number of soggetto notes, and the lengths a
            // section with so many is cut to (ruling C202: the technique's values).
            int soggettoTones = soggettoLengths.Of(lengthSeed, points.Count);
            var own = lengths.For(soggettoTones);
            // C204 thirty-seventh amendment: the sections that are to be sung at half the note values are longer. Which
            // ones is drawn section by section, so that they have their part of the piece's time as it sounds; the first
            // section is cut as the lengths say.
            if (lengths.SomeCutLonger)
            {
                double slowLasts = own.AimedAtMeasures, quickLasts = own.ForAQuickSection.AimedAtMeasures / 2.0, share = lengths.QuickShare;
                double ofSections = share / quickLasts / (share / quickLasts + (1 - share) / slowLasts);
                bool quick = points.Count > 0 && Roll(paceSeed, points.Count, 0x204) < ofSections + (share * (quickTime + slowTime) - quickTime) / slowLasts;
                if (quick) { own = own.ForAQuickSection; quickTime += quickLasts; } else slowTime += slowLasts;
            }
            long aimedAt = own.AimedAtMeasures * w;
            long shortest = Math.Max(1, own.ShortestMeasures) * w, longest = Math.Max(own.ShortestMeasures, own.LongestMeasures) * w;
            int tones = Math.Min(soggettoTones, partEnd - first);
            // The last note a section may close on: the melody's own last note when what
            // would be left after a cut is under the shortest length (four bars).
            int? chosen = null, fallback = null, shortFallback = null;
            bool chosenPasses = false;
            // The measuring switch: the notes after which a phrase of the Cantus begins, where one
            // of them lies within the section's lengths.
            var phraseStarts = ProbeSectionsBeginOnlyWithCantusPhrases ? ProbeCantusPhraseStarts : null;
            bool EndsACantusPhrase(int j) => j + 1 < notes.Count
                && phraseStarts!.Any(t => t > notes[j].StartChronons && t <= notes[j + 1].StartChronons);
            bool onlyWithPhrases = phraseStarts is { Count: > 0 }
                && Enumerable.Range(first + tones, Math.Max(0, partEnd - first - tones)).Any(j => j != partEnd - 1
                    && End(j) - s >= shortest && End(j) - s <= longest && End(partEnd - 1) - End(j) >= shortest
                    && notes[j].LengthChronons >= half && EndsACantusPhrase(j));
            foreach (int j in Enumerable.Range(first + tones, Math.Max(0, partEnd - first - tones))
                         .OrderBy(j => Math.Abs(End(j) - s - aimedAt)))
            {
                long length = End(j) - s;
                bool isLast = j == partEnd - 1;
                if (!isLast && End(partEnd - 1) - End(j) < shortest) continue;
                if (!isLast && (length < shortest || length > longest)) continue;
                if (onlyWithPhrases && !isLast && !EndsACantusPhrase(j)) continue;
                // Ruling C154 second amendment (2026-12-12, a correction): the melody's last
                // note, more than 12 bars on, is no cut while a note of 4 to 12 bars on can be
                // one. It was a candidate at any distance, and it nearly always passes the
                // test (the melody closes on its final by step), so a section in which no note
                // of 4 to 12 bars passed did not take the nearest note, counted as failed: it
                // ran to the melody's end (measured: 10 of 93 pieces held one section of 40 to
                // 109 bars, with no cadence, no entry and no rest in it). The notes of 4 to
                // 12 bars on stand before it in this order, so they have all been seen here.
                if (isLast && length > longest && !ProbeSectionMayRunToTheMelodysEnd
                    && (fallback is not null || shortFallback is not null)) continue;
                if (notes[j].LengthChronons < half)
                {
                    // A note under a minim is the cut only where the 4 to 12 bars hold no
                    // longer one.
                    if (!isLast) shortFallback ??= j;
                    continue;
                }
                fallback ??= j;
                if (Test(j).Passes) { chosen = j; chosenPasses = true; break; }
            }
            int last = chosen ?? fallback
                ?? (ProbeSectionMayRunToTheMelodysEnd ? null : shortFallback) ?? partEnd - 1;
            if (!chosenPasses && last == partEnd - 1 && Test(last).Passes) chosenPasses = true;
            tones = Math.Max(2, Math.Min(tones, last - first));
            if (last - first < 2) { tones = Math.Max(1, last - first); }
            int close = chosenPasses ? Test(last).Close : mode.Finalis;
            if (!chosenPasses) failed++;
            // The piece's first section keeps its cadence too (measured: with it drawn, 12 of
            // 96 pieces found no way through their first section; see the fourth amendment).
            cutNotes?.Add(chosenPasses && last != notes.Count - 1 && points.Count > 0 ? notes[last].Pitch : -1);
            if (drawnCloses is not null && points.Count < drawnCloses.Count && drawnCloses[points.Count] >= 0
                && chosenPasses && last != notes.Count - 1)
                close = drawnCloses[points.Count];

            // The soggetto: the section's first notes with their own lengths (a rest inside
            // goes to the note before it).
            var durations = Enumerable.Range(0, tones)
                .Select(i => (i == tones - 1 ? End(first + i) : notes[first + i + 1].StartChronons) - notes[first + i].StartChronons)
                .ToList();
            var contour = Enumerable.Range(0, tones - 1)
                .Select(i => DegreesBetween(notes[first + i].Pitch, notes[first + i + 1].Pitch)).ToList();
            var figure = new MelodicFigure($"cut {points.Count + 1}", FigureKind.Soggetto, points.Count, contour, durations, first);
            figures.Add(figure);
            long sectionEnd = End(last);
            points.Add(new FormPointPlan(sectionEnd - s, figure, notes[first].Pitch, close));

            // The frame: soggetto tones, then steps to the close, then the close.
            long t = s;
            for (int i = 0; i < tones; i++) { events.Add(new VoiceEvent(t, durations[i], notes[first + i].Pitch)); t += durations[i]; }
            long closeStart = Math.Max(t, notes[last].StartChronons);
            while (t < closeStart)
            {
                long barEnd = (t / w + 1) * w;
                long next = Math.Min(barEnd, closeStart);
                // A part-bar is cut at the half-bar line too.
                if ((t % w != 0 || next != barEnd) && t % w < half && next - t > half - t % w && (t / w) * w + half < next)
                    next = (t / w) * w + half;
                int at = notes.FindLastIndex(n => n.StartChronons <= t);
                // SILENT_FRAME_FRAME_PITCH=final (2026-11-15, the crotchet trace): the steps
                // after the soggetto all on the final, as the engine's own frame has them.
                events.Add(new VoiceEvent(t, next - t,
                    ProbeFrameStepsOnFinal ? mode.Finalis : notes[Math.Max(at, first)].Pitch));
                t = next;
            }
            events.Add(new VoiceEvent(closeStart, sectionEnd - closeStart, close));
            long phraseEnd = last + 1 < notes.Count ? notes[last + 1].StartChronons : sectionEnd;
            phrases.Add(((ulong)s, (ulong)phraseEnd));
            report.Add($"bar {s / w + 1} beat {(s % w) / (double)(w / 4) + 1:0.#} to bar {sectionEnd / w + (sectionEnd % w == 0 ? 0 : 1)}: "
                + $"close {close} for {(sectionEnd - closeStart) / (double)(w / 4):0.#} cr{(chosenPasses ? "" : " (NO usable cadence note)")}"
                + (phraseEnd > sectionEnd ? $", melody rests {(phraseEnd - sectionEnd) / (double)(w / 4):0.#} cr" : ""));
            first = last + 1;
        }
        return (new FormPlan(points), new FigureVocabulary(figures, 0), events, phrases,
            $"{points.Count} cuts, {failed} without a usable cadence note ({(strict ? "strict" : "loose")}, free cuts): " + string.Join("; ", report));
    }

    /// <summary>
    /// Ruling C130, first stage (2026-11-15, his "yes, build that first stage in the test
    /// program"): the clock is an EVEN line of whole bars with no rhythm of its own. The
    /// sections are the free cuts' (<see cref="BuildFree"/>), each taking the bars that
    /// BEGIN inside it. A bar's note says nothing but what the planners read from it: the
    /// first bars of a section carry the soggetto's notes, one to a bar (the notes the
    /// voices imitate; the engine's imitation planner reads a point's soggetto from there),
    /// the last bar carries the cadence note, the rest the mode's final. The melody itself
    /// sounds beside this, in its own rhythm.
    /// </summary>
    public static (FormPlan Plan, FigureVocabulary Source, IReadOnlyList<VoiceEvent> Events,
        IReadOnlyList<(ulong Start, ulong End)> Phrases, string Report) BuildBars(
        IReadOnlyList<VoiceEvent> melody, ModeContext mode, bool strict, SoggettoLengths? soggettoTones = null,
        IReadOnlyList<double>? cadenceDegreeShares = null, double fullStopShare = 0, SectionLengths? lengths = null)
    {
        long w = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var free = BuildFree(melody, mode, strict, soggettoTones, cadenceDegreeShares, lengths);
        long melodyEnd = melody.Max(e => e.StartChronons + e.LengthChronons);
        long totalBars = (melodyEnd + w - 1) / w;
        var frameNotes = free.Events.OrderBy(e => e.StartChronons).ToList();

        // Each section's first bar: the first bar that begins at or after the section's start
        // (the piece's first section begins with bar 1).
        var firstBar = new List<long>();
        for (int k = 0; k < free.Phrases.Count; k++)
            firstBar.Add(k == 0 ? 0 : ((long)free.Phrases[k].Start + w - 1) / w);
        // Ruling C224 stage 2: where a voice held silent comes in at a bar line and the melody
        // holds a note across it, the melody's next note begins the section a little later; the
        // section's bars begin with the bar the voice comes in at.
        if (SectionsAlsoBeginAt is { Count: > 0 } comeIn)
            for (int k = 1; k < firstBar.Count; k++)
            {
                long start = (long)free.Phrases[k].Start;
                foreach (long at in comeIn)
                    if (at % w == 0 && at <= start && start - at < w && at / w > firstBar[k - 1]) { firstBar[k] = at / w; break; }
            }
        // The sections that have bars of their own, in order.
        var own = new List<(int K, long From, long To)>();
        for (int k = 0; k < free.Phrases.Count; k++)
        {
            long barFrom = firstBar[k], barTo = k + 1 < firstBar.Count ? firstBar[k + 1] : totalBars;
            if (barTo > barFrom) own.Add((k, barFrom, barTo));   // a section with no bar of its own joins the one before
        }

        // Ruling C182 (2026-12-12, his "yes, build it on a switch", an experiment, 0 as
        // shipped): a FULL STOP at this share of the section ends inside the piece. The
        // section's closing note in the plan is two bars long (a breve: every voice comes to
        // one sonority and holds it), the bar after it carries no note of the plan (every
        // voice rests), and the next section begins a bar later than it would. Only where
        // the section has five bars or more and the next six or more, and the close stands
        // on the mode's final, its fifth or its fourth (Palestrina's full stops: 87 in 100).
        // The draw is of the melody and the section, so the same melody gives the same plan.
        var stopAfter = new HashSet<int>();
        if (fullStopShare > 0)
        {
            long drawSeed = 23;
            foreach (var e in melody.OrderBy(e => e.StartChronons))
                drawSeed = unchecked(drawSeed * 37 + e.Pitch + e.StartChronons / (w / 4));
            for (int i = 0; i + 1 < own.Count; i++)
            {
                if (own[i].To - own[i].From < 5 || own[i + 1].To - own[i + 1].From < 6) continue;
                int over = ((free.Plan.Points[own[i].K].CadenceTone - mode.Finalis) % 12 + 12) % 12;
                if (over is not (0 or 7 or 5)) continue;
                // Never two in a row: the section after a full stop is a bar shorter.
                if (stopAfter.Contains(i - 1)) continue;
                if (FullStopRoll(drawSeed, i) < fullStopShare) stopAfter.Add(i);
            }
        }

        var points = new List<FormPointPlan>();
        var events = new List<VoiceEvent>();
        var phrases = new List<(ulong Start, ulong End)>();
        var report = new List<string>();
        for (int i = 0; i < own.Count; i++)
        {
            var (k, barFrom, barTo) = own[i];
            bool stops = stopAfter.Contains(i), afterAStop = i > 0 && stopAfter.Contains(i - 1);
            // After a full stop the section's first bar is the silent one.
            long sungFrom = afterAStop ? barFrom + 1 : barFrom;
            var point = free.Plan.Points[k];
            long sectionStart = (long)free.Phrases[k].Start;
            var soggetto = frameNotes.Where(e => e.StartChronons >= sectionStart)
                .Take(point.Soggetto.ToneCount).Select(e => e.Pitch).ToList();
            long bars = barTo - sungFrom;
            // The close: the last bar, or the last two as one note at a full stop.
            long closeBars = stops ? 2 : 1;
            int tones = (int)Math.Min(soggetto.Count, Math.Max(1, bars - closeBars));
            for (long b = 0; b < bars - closeBars; b++)
                events.Add(new VoiceEvent((sungFrom + b) * w, w, b < tones ? soggetto[(int)b] : mode.Finalis));
            events.Add(new VoiceEvent((barTo - closeBars) * w, closeBars * w, point.CadenceTone));
            // The silent bar after a full stop lies in the span of the section it closes.
            long spanFrom = sungFrom, spanTo = stops ? barTo + 1 : barTo;
            points.Add(point with { LengthChronons = (spanTo - spanFrom) * w });
            phrases.Add(((ulong)(spanFrom * w), (ulong)(spanTo * w)));
            report.Add($"bars {sungFrom + 1} to {barTo}: soggetto {string.Join(" ", soggetto.Take(tones))}, close {point.CadenceTone}"
                + (stops ? $", FULL STOP (the close fills bars {barTo - 1} and {barTo}, bar {barTo + 1} is silent)" : ""));
        }
        return (new FormPlan(points), free.Source, events, phrases,
            $"{points.Count} sections on an even bar clock ({(strict ? "strict" : "loose")}){(stopAfter.Count > 0 ? $", {stopAfter.Count} full stop(s)" : "")}: " + string.Join("; ", report));
    }

    /// <summary>A draw in [0, 1) of the melody's seed and the section (SplitMix64).</summary>
    private static double FullStopRoll(long seed, int section) => Roll(seed, section, 0x182);

    /// <summary>A draw in [0, 1) of a seed, a section and the draw's own number (SplitMix64).</summary>
    private static double Roll(long seed, int section, int draw)
    {
        ulong z = (ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(section * 4 + draw);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>Ruling C182: true where the plan's line holds a full stop between two
    /// sections: the last note of the one is two bars long and one bar of silence stands
    /// before the first note of the next. Told from the line itself, so nothing travels
    /// beside it; the planners read it only where the technique says full stops are
    /// planned.</summary>
    public static bool IsFullStop(VoiceEvent lastOfSection, VoiceEvent firstOfNext)
        => Zylafaun.Services.Generators.Counterpoint.Cadences.ChantDivisions.EndsWithAFullStop(lastOfSection, firstOfNext);

    /// <summary>Ruling C182: the sections (phrases) of the plan's line that end in a full
    /// stop (<see cref="IsFullStop"/>), by phrase index.</summary>
    public static IReadOnlySet<int> FullStopPhrases(IReadOnlyList<VoiceEvent> line, IReadOnlyList<(ulong Start, ulong End)> phrases)
        => Zylafaun.Services.Generators.Counterpoint.Cadences.ChantDivisions.FullStopPhrases(line, phrases);

    /// <summary>D503: the plan as a generative tree for the Navigator — the composition the
    /// root, each section a branch from it, and from each section its soggetto and its
    /// cadence. Offsets are from the parent's start.</summary>
    public static DeepStructureNode Tree(string title, FormPlan plan,
        IReadOnlyList<(ulong Start, ulong End)> phrases, bool strict, IReadOnlyList<VoiceEvent> frame)
    {
        // The Navigator's contract: every Offset counted from the PARENT's start (it adds
        // the parent's own start when it places a node), and the branches of one node
        // abutting and filling it. The sections' parent is the root, which starts at 0;
        // the branches of a section are counted from that section's start. (Until
        // 2026-11-15 they were counted from the piece's start and were drawn to the
        // right of their section by the section's own start.)
        {
            ulong bar = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            string[] pitchNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
            string NoteName(int p) => pitchNames[((p % 12) + 12) % 12] + (p / 12 - 1);
            string At(ulong t) => $"bar {t / bar + 1}" + (t % bar == 0 ? "" : $" beat {(t % bar) / (double)(bar / 4) + 1:0.#}");
            var top = new DeepStructureNode
            {
                Name = title, Role = $"Composition; plan cut from the given melody, {(strict ? "strict" : "loose")} cadence test",
                Offset = 0, Length = phrases[^1].End,
            };
            for (int k = 0; k < plan.Points.Count; k++)
            {
                var point = plan.Points[k];
                ulong start = k == 0 ? 0 : phrases[k].Start, end = phrases[k].End;
                var close = frame.Last(e => (ulong)e.StartChronons < end);
                ulong closeStart = (ulong)close.StartChronons, materialEnd = (ulong)(close.StartChronons + close.LengthChronons);
                ulong soggettoEnd = Math.Min(closeStart, phrases[k].Start + (ulong)point.Soggetto.CanonicalDurations.Sum());
                var section = new DeepStructureNode
                {
                    Name = $"Section {k + 1}: {At(phrases[k].Start)} to {At(materialEnd)}",
                    Role = "Point of imitation", Offset = start, Length = end - start,
                };
                void Branch(string name, string role, ulong from, ulong to)
                {
                    if (to <= from) return;
                    section.Children.Add(new DeepStructureNode
                    { Name = name, Role = role, Offset = from - start, Length = to - from });
                }
                Branch($"Soggetto: {point.Soggetto.ToneCount} notes from {NoteName(point.SoggettoStartTone)}, steps {point.Soggetto.ContourText}",
                    "Soggetto, the melody's own notes here; the melody sings it first", start, soggettoEnd);
                Branch("Continuation", "The voices answer and continue to the cadence", soggettoEnd, closeStart);
                Branch($"Cadence on {NoteName(point.CadenceTone)}", "Cadence; closes with the melody's note there", closeStart, materialEnd);
                Branch("Melody rests", "The melody rests before the next section", materialEnd, end);
                top.Children.Add(section);
            }
            return top;
        }
    }

    public static (FormPlan Plan, FigureVocabulary Source, string Report) Build(
        IReadOnlyList<VoiceEvent> melody, ModeContext mode, ulong? span, bool strict, int soggettoTones = 4)
    {
        long w = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var notes = melody.OrderBy(e => e.StartChronons).ToList();
        long last = notes[^1].StartChronons + notes[^1].LengthChronons;
        long end = span is ulong sp && sp > 0 ? (long)sp : (last + w - 1) / w * w;
        int Pc(int p) => ((p % 12) + 12) % 12;
        int final = Pc(mode.Finalis);
        int third = mode.IsInMode(mode.Finalis + 4) ? (final + 4) % 12 : (final + 3) % 12;
        int[] closes = { final, (final + 7) % 12, third };

        int IndexAt(long t) => notes.FindIndex(e => e.StartChronons <= t && t < e.StartChronons + e.LengthChronons);
        int DegreesBetween(int a, int b)
        {
            int steps = 0, p = a, dir = Math.Sign(b - a);
            while (dir != 0 && (dir > 0 ? p < b : p > b)) { do p += dir; while (!mode.IsInMode(p)); steps += dir; }
            return steps;
        }

        var points = new List<FormPointPlan>();
        var figures = new List<MelodicFigure>();
        var report = new List<string>();
        int failed = 0;
        long s = 0;
        while (s < end)
        {
            int first = notes.FindIndex(e => e.StartChronons >= s);
            (long E, long Len, MelodicFigure Fig, int Close, bool Passes)? chosen = null, fallback = null;
            foreach (int bars in new[] { 7, 6, 8, 5, 9, 10, 11, 12, 4 })
            {
                long e = s + bars * w;
                if (end - e < 5 * w) e = end;                       // no short tail: the last point runs to the end
                bool isLast = e == end;
                if (e > end || (!isLast && !notes.Any(n => n.StartChronons == e))) continue;
                long length = isLast ? e - s : e - s - w;           // the breath bar follows every point but the last
                if (first < 0) break;
                int tones = Math.Min(soggettoTones, notes.Count - first);
                // The soggetto's LAST tone is held to the next bar line: the frame's
                // whole-bar notes follow the soggetto at once, and a soggetto ending inside
                // a bar set every one of them (and every voice's notes with them) on that
                // beat, tied over each bar line (his report 2026-11-14: bar 1 of seed 1,
                // a 7-crotchet soggetto, the rest of the section struck on beat 4).
                int tonesForRounding = Math.Min(soggettoTones, notes.Count - first);
                long SoggettoLength(int count)
                {
                    long raw = (count < notes.Count - first ? notes[first + count].StartChronons : last)
                        - notes[first].StartChronons;
                    return count == tonesForRounding && SoggettoEndsOnBarLine ? (raw + w - 1) / w * w : raw;
                }
                while (tones > 2 && length - SoggettoLength(tones) < w) { tones--; tonesForRounding = tones; }
                if (tones < 2 || length - SoggettoLength(tones) < w || notes[first].StartChronons != s) continue;
                var durations = Enumerable.Range(0, tones)
                    .Select(i => SoggettoLength(i + 1) - SoggettoLength(i)).ToList();
                var contour = Enumerable.Range(0, tones - 1)
                    .Select(i => DegreesBetween(notes[first + i].Pitch, notes[first + i + 1].Pitch)).ToList();
                var figure = new MelodicFigure($"cut {points.Count + 1}", FigureKind.Soggetto, points.Count,
                    contour, durations, first);
                long closeLength = w + (length - SoggettoLength(tones)) % w;
                long closeStart = s + length - closeLength;
                int at = IndexAt(closeStart);
                if (at < 0) at = notes.FindLastIndex(n => n.StartChronons <= closeStart);
                int note = notes[at].Pitch;
                bool byStep = at > 0 && Math.Abs(note - notes[at - 1].Pitch) is 1 or 2;
                int close = note; bool passes;
                if (strict) passes = closes.Contains(Pc(note)) && byStep;
                else
                {
                    passes = false;
                    foreach (int root in closes.OrderBy(c => c == Pc(note) ? 0 : 1))
                    {
                        int above = (Pc(note) - root + 12) % 12;
                        if (above is not (0 or 3 or 4 or 7) || !mode.IsInMode(note - above)) continue;
                        close = note - above; passes = true; break;
                    }
                }
                var candidate = (e, length, figure, close, passes);
                fallback ??= candidate;
                if (passes) { chosen = candidate; break; }
                if (isLast) break;
            }
            if (chosen is null && fallback is null)
            {
                // No cut can start here (no note on this bar line): the previous point takes the rest.
                if (points.Count == 0) throw new InvalidOperationException("The melody has no note on its first bar line.");
                points[^1] = points[^1] with { LengthChronons = points[^1].LengthChronons + (end - s) + w };
                report.Add($"rest of the piece joined to cut {points.Count}");
                break;
            }
            var c = chosen ?? fallback!.Value;
            if (!c.Passes) { failed++; c = (c.E, c.Len, c.Fig, mode.Finalis, false); }
            figures.Add(c.Fig);
            points.Add(new FormPointPlan(c.Len, c.Fig, notes[c.Fig.FirstGivenIndex].Pitch, c.Close));
            report.Add($"bars {s / w + 1}-{c.E / w}: soggetto {c.Fig.ToneCount} notes [{c.Fig.ContourText}], close {c.Close}{(c.Passes ? "" : " (NO usable cadence note)")}");
            s = c.E;
        }
        return (new FormPlan(points), new FigureVocabulary(figures, 0),
            $"{points.Count} cuts, {failed} without a usable cadence note ({(strict ? "strict" : "loose")}): " + string.Join("; ", report));
    }
}

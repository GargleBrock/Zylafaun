using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Form;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Imitation;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C201 (2026-12-23, his "yes, build the paired openings next"): THE OPENING IN PAIRED IMITATION.
//
// Scholars: a duo of the two upper voices in close imitation, mostly at the fifth, comes to a cadence, and into
// that cadence the two lower voices enter with the whole duo an octave lower; the upper voices then rest or add
// new voices to it (Pfisterer, Studien zur Kompositionstechnik bei Orlando di Lasso, 2008, on the "paarige
// Imitation"; 18 of 34 four-voice Offertories open so, 1 or 2 of the first 4 motets, 8 of 33 chansons).
//
// The model in the measured scores (a four-voice motet): the highest voice begins alone, the second follows a
// fifth lower one semibreve later, both sing seven semibreves to a cadence; on its arrival the third voice begins,
// a semibreve later the lowest, and the two sing the same seven semibreves exactly an octave lower while the
// upper voices go on.
//
// How it is made here: the duo is written first, by the search that writes every piece, with two voices whose
// ranges are those of the upper pair and, an octave higher, of the lower pair together, so that the copy fits.
// The same search then writes the upper pair on over the copy, which stands there as given voices. The whole
// opening stands as music already composed, and the piece's own search goes on after it. It takes the place of the
// plan's first section.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Plans and writes a four-voice piece's opening in two pairs.</summary>
public static class PairedOpening
{
    /// <summary>What the search is asked to write: the upper pair's duo, or the upper pair on over the lower one.</summary>
    /// <param name="Line">The plan's line under it, one note a bar.</param>
    /// <param name="Voices">The two voices to write.</param>
    /// <param name="Cadences">The duo's cadence, or the rests of the upper voices after it.</param>
    /// <param name="Entries">The duo's two entries; null for the second task.</param>
    /// <param name="Standing">The voices that stand already: the lower pair, in the second task.</param>
    /// <param name="Kept">The duo, which stands already in the second task.</param>
    /// <param name="Writing">The number of this writing, for its draws.</param>
    public sealed record WritingTask(
        IReadOnlyList<VoiceEvent> Line, (ulong Start, ulong End) Span, IReadOnlyList<FreeVoiceSlotSpec> Voices,
        IReadOnlyList<CadencePlanEntry> Cadences, ImitationPlanEntry? Entries,
        IReadOnlyList<IReadOnlyList<VoiceEvent>> Standing, KeptMusic? Kept, int Writing);

    /// <summary>A written opening.</summary>
    /// <param name="DuoBars">The bars of the upper pair's duo, its arrival's bar the last; the lower pair begins there.</param>
    /// <param name="Bars">The bars of the whole opening, to the arrival of the lower pair.</param>
    /// <param name="Upper">The upper pair's voices (slots), the one that begins first.</param>
    /// <param name="Lower">The lower pair's, in the same order.</param>
    /// <param name="CloseTone">The tone both cadences stand on, in the plan line's own octave.</param>
    /// <param name="Line">The plan's line under the opening: the soggetto's tones, one a bar, the final, the close.</param>
    /// <param name="Kept">The whole opening as music already composed.</param>
    /// <param name="Cadence">The lower pair's cadence, for the plans that read the section before.</param>
    /// <param name="Entries">The four entries, for the same and for the piece's record.</param>
    /// <param name="EntryBars">The bars between the two voices of a pair.</param>
    /// <param name="Interval">The second voice's first tone under (negative) or over the first's, in semitones.</param>
    public sealed record Written(
        int DuoBars, int Bars, IReadOnlyList<int> Upper, IReadOnlyList<int> Lower, int CloseTone,
        IReadOnlyList<VoiceEvent> Line, KeptMusic Kept, CadencePlanEntry Cadence, ImitationPlanEntry Entries,
        int EntryBars, int Interval)
    {
        /// <summary>The seam before the plan's second section, the only one the opening touches: no evasion of its
        /// cadence, which is written already.</summary>
        public IReadOnlyList<Texture.SeamPlanEntry>? Seams(IReadOnlyList<Texture.SeamPlanEntry>? seams)
            => seams?.Select(s => s.Boundary == 0 && s.Evasion is not null ? s with { Evasion = null } : s).ToList();

        /// <summary>The cadence plans with the opening's own in the first section's place.</summary>
        public IReadOnlyList<CadencePlanEntry> Cadences(IReadOnlyList<CadencePlanEntry> plans)
            => plans.Where(c => c.Phrase != 0).Prepend(Cadence).ToList();

        /// <summary>The points of imitation with the opening's entries in the first section's place.</summary>
        public IReadOnlyList<ImitationPlanEntry> Points(IReadOnlyList<ImitationPlanEntry> plans)
            => plans.Where(p => p.Phrase != 0).Prepend(Entries).ToList();

        /// <summary>The cadence plans the search is handed: nothing over the opening, which stands already.</summary>
        public IReadOnlyList<CadencePlanEntry>? CadencesToWrite(IReadOnlyList<CadencePlanEntry>? plans)
            => plans?.Select(c => c with { Voices = c.Voices.Where(v => !OverTheOpening(v)).ToList() })
                .Where(c => c.Voices.Count > 0).ToList();

        /// <summary>The points the search is handed: all but the opening's.</summary>
        public IReadOnlyList<ImitationPlanEntry>? PointsToWrite(IReadOnlyList<ImitationPlanEntry>? plans)
            => plans?.Where(p => p.Phrase != 0).ToList();

        private bool OverTheOpening(CadenceVoicePlan voice)
        {
            if (voice.Shapes.Any(s => s.GivenIndex < Bars) || voice.Pins.Any(p => p.GivenIndex < Bars)
                || voice.RequiredTones is { Count: > 0 } tones && tones.Any(t => t.StartChronons < Bars * Semibreve)) return true;
            return voice.RestGiven is { Count: > 0 } rests && rests.Min() < Bars;
        }
    }

    private static readonly long Semibreve = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    // [DESIGNER] The duo's length in bars with its arrival, and the weight of each: seven or eight in the two motets
    // measured that open so by the book, nine and ten nearer the Offertories' mean.
    private static readonly (int Bars, double Weight)[] DuoLengths = { (7, 0.7), (8, 1.0), (9, 0.6) };

    // The soggetto's head as his openings begin it, in quarter notes: the first voice's lengths in the 36 pieces measured
    // that begin with one voice alone (6 2 2 2 and 6 2 4 2 the commonest, then 3 1 1 1 and 4 2 2 2), each with its count.
    private static readonly (int[] Quarters, double Count)[] Heads =
    {
        (new[] { 6, 2, 2, 2 }, 7), (new[] { 6, 2, 4, 2 }, 7), (new[] { 4, 2, 2, 2 }, 5), (new[] { 4, 2, 2, 4 }, 1),
        (new[] { 3, 1, 1, 1 }, 6), (new[] { 3, 1, 2, 2 }, 2), (new[] { 4, 6, 2, 4 }, 3), (new[] { 4, 4, 4, 2 }, 1),
    };

    /// <summary>The share of the heads that strike their first tone twice: 13 of those 36.</summary>
    private const double FirstToneTwiceShare = 0.36;

    /// <summary>The duos tried before the piece opens as it otherwise would, and the written ones the liveliest is taken from.</summary>
    private const int DuosTried = 16, DuosCompared = 4;

    /// <summary>The range the two voices that sing one line an octave apart are given in common, in semitones, and how far
    /// it may reach past the range drawn for either to come to it.</summary>
    private const int CommonRange = 10, RangePassedBy = 2;

    // His two duos strike 1.1 and 1.5 notes a bar and voice, a fifth and a third of them whole notes or longer; 5 and 14
    // in a hundred repeat the tone before them, and no voice stays longer than two bars on one tone.
    private const double LeastNotesABar = 1.3, MostWholeNotes = 0.35, MostRepeated = 0.15;
    private const int LongestStay = 8;

    // What the upper voices do after their duo's close: both sing on, as in his two motets, or one of them rests for two
    // bars, or both do; each with its weight.
    private static readonly (bool First, bool Second, double Weight)[] RestsAfterTheDuo =
        { (false, false, 1.0), (false, true, 0.6), (true, false, 0.4), (true, true, 0.3) };
    private const int RestBars = 2;

    /// <summary>Test tap, normally null: what becomes of each duo tried.</summary>
    [ThreadStatic] internal static Action<string>? ProbeTold;

    /// <summary>Whether this seed's piece opens so, at the style's share.</summary>
    public static bool DrawnFor(long seed, double share)
        => share > 0 && (share >= 1 || LineEndingClosePlanner.Roll(seed, 0, 0, 0x201) < share);

    /// <summary>The opening for these four voices on this soggetto; null where no duo fits both pairs or none could be
    /// written.</summary>
    /// <param name="soggetto">The soggetto's tones: the first notes of the plan's line.</param>
    /// <param name="sectionClose">The tone the plan's first section closes on.</param>
    /// <param name="voices">The piece's four voices, in the search's order.</param>
    /// <param name="write">The search: writes what it is asked for, or gives null where it cannot.</param>
    public static Written? Write(
        IReadOnlyList<int> soggetto, int sectionClose, IReadOnlyList<FreeVoiceSlotSpec> voices, ModeContext mode,
        long seed, Func<WritingTask, JointVoiceSearchSuccess?> write)
    {
        if (voices.Count != 4 || voices.Any(v => v.Species != SpeciesLevel.Florid) || soggetto.Count < 3
            || mode.PitchClasses.IsDefaultOrEmpty) return null;
        // A mode that holds one letter in two forms (B flat beside B) has no steps to carry a soggetto along on: the
        // soggetto is carried on the seven tones with the one form or with the other.
        var scales = new List<int[]> { mode.PitchClasses.Select(Mod12).Distinct().OrderBy(x => x).ToArray() };
        if (!mode.InflectionPairLows.IsDefaultOrEmpty)
            foreach (int lower in mode.InflectionPairLows.Select(Mod12))
                scales = scales.SelectMany(s => new[] { s.Where(t => t != (lower + 1) % 12).ToArray(), s.Where(t => t != lower).ToArray() }).ToList();
        scales = scales.Where(s => s.Length == 7).ToList();
        if (scales.Count == 0) return null;

        // From the highest voice to the lowest; the first and the third sing one line, and the second and the fourth.
        var order = Enumerable.Range(0, 4)
            .OrderByDescending(i => (voices[i].Window.Lowest + voices[i].Window.Highest) / 2.0).ToList();
        Ambitus Common(int upper, int lower)
        {
            int low = Math.Max(voices[upper].Window.Lowest, voices[lower].Window.Lowest + 12);
            int high = Math.Min(voices[upper].Window.Highest, voices[lower].Window.Highest + 12);
            for (int past = 0; past < RangePassedBy && high - low < CommonRange; past++) { high++; if (high - low < CommonRange) low--; }
            return new Ambitus(low, high);
        }
        var high = voices[order[0]] with { Above = true, StackIndex = 1, Window = Common(order[0], order[2]) };
        var low = voices[order[1]] with { Above = false, StackIndex = 1, Window = Common(order[1], order[3]) };
        if (high.Window.Highest - high.Window.Lowest < 7 || low.Window.Highest - low.Window.Lowest < 7) return null;
        var duo = new[] { high, low };

        // The whole head of the soggetto; where no two voices can state it against each other, its first three tones.
        var plans = Plans(soggetto, sectionClose, duo, mode, scales, seed);
        if (plans.Count == 0 && soggetto.Count > 3) plans = Plans(soggetto.Take(3).ToList(), sectionClose, duo, mode, scales, seed);
        // The liveliest of a few written duos that the upper pair can go on from over its copy; then the next few.
        int next = 0, last = Math.Min(plans.Count, DuosTried);
        while (next < last)
        {
            var duos = new List<(Plan Plan, KeptVoice High, KeptVoice Low, int Number, double Dull)>();
            for (; next < last && duos.Count < DuosCompared; next++)
            {
                var plan = plans[next];
                if (write(new WritingTask(plan.Line, (0UL, (ulong)(plan.Bars * Semibreve)), duo, new[] { plan.Cadence }, plan.Entries,
                        Array.Empty<IReadOnlyList<VoiceEvent>>(), null, next)) is not { } duoWritten) continue;
                if (WhyNot(duoWritten, plan) is { } why) { ProbeTold?.Invoke($"duo {next + 1} not taken: {why} planned {string.Join(" | ", plan.Entries.Entries.Select(e => "b" + e.EntryGivenIndex + " " + string.Join(" ", e.Pins.Select(p => p.Pitch))))}, close {string.Join("/", plan.Cadence.Voices.Select(v => string.Join(" ", v.Pins.Select(p => p.Pitch))))}; sung {string.Join(" | ", duoWritten.Voices.Select(v => string.Join(" ", v.Events.Select(x => x.Pitch + ":" + x.LengthChronons * 4 / Semibreve))))}"); continue; }
                duos.Add((plan, duoWritten.KeptVoices![0]!, duoWritten.KeptVoices[1]!, next, Dullness(duoWritten, plan) + 0.05 * next));
            }
            // An opening whose last chord has its third twice is taken only where these duos give no other.
            Written? thirdTwice = null;
            foreach (var taken in duos.OrderBy(d => d.Dull))
                foreach (var opening in Continued(taken.Plan, taken.High, taken.Low, taken.Number, order, voices, seed, write))
                {
                    if (!ClosesWithItsThirdTwice(opening)) return opening;
                    thirdTwice ??= opening;
                }
            if (thirdTwice is not null) return thirdTwice;
        }
        return null;
    }

    /// <summary>The plan's line and sections with the opening in the first section's place; everything after it stands
    /// as much later, or earlier, as the opening is longer or shorter than that section.</summary>
    public static (List<VoiceEvent> Line, List<(ulong Start, ulong End)> Phrases) InPlaceOfTheFirstSection(
        IReadOnlyList<VoiceEvent> line, IReadOnlyList<(ulong Start, ulong End)> phrases, Written opening)
    {
        long from = (long)phrases[1].Start, to = opening.Bars * Semibreve, by = to - from;
        var newLine = opening.Line.Concat(line.Where(e => e.StartChronons >= from)
            .Select(e => e with { StartChronons = e.StartChronons + by })).ToList();
        var newPhrases = phrases.Skip(1).Select(p => ((ulong)((long)p.Start + by), (ulong)((long)p.End + by)))
            .Prepend((0UL, (ulong)to)).ToList();
        return (newLine, newPhrases);
    }

    // ── The duo's plan ──────────────────────────────────────────────────────

    private sealed record Plan(int Bars, int Leader, int EntryBars, int Interval, int CloseTone,
        IReadOnlyList<VoiceEvent> Line, CadencePlanEntry Cadence, ImitationPlanEntry Entries, double Fitness);

    /// <summary>The duos that can be planned on the soggetto, the fittest first: which voice begins, on which tone, how
    /// far after it and how far from it the other answers, in which rhythm, how long the duo is and where it closes.</summary>
    private static List<Plan> Plans(
        IReadOnlyList<int> soggetto, int sectionClose, FreeVoiceSlotSpec[] duo, ModeContext mode, IReadOnlyList<int[]> scales, long seed)
    {
        double Chance(int a, int b, int c) => LineEndingClosePlanner.Roll(seed, a, b, 0x20100 + c);
        bool twice = Chance(0, 0, 99) < FirstToneTwiceShare;
        var found = new List<(Plan Plan, int Head)>();
        foreach (var (bars, lengthWeight) in DuoLengths)
        foreach (var scale in scales.Where(s => soggetto.All(p => Array.IndexOf(s, Mod12(p)) >= 0)))
        for (int head = 0; head < Heads.Length; head++)
        foreach (int leader in new[] { 0, 1 })
        foreach (int from in FirstTones(soggetto[0], duo[leader].Window, scale))
        {
            if (Statement(soggetto, from, duo[leader].Window, leader, Heads[head].Quarters, twice, scale, bars, 0, null) is not { } first) continue;
            foreach (int entryBars in new[] { 1, 2 })
            foreach (int degrees in leader == 0 ? new[] { -4, -3 } : new[] { 4, 3 })
            {
                int answer = ImitationPlanner.PitchOfDegree(ImitationPlanner.DegreeOf(from, scale) + degrees, scale);
                int interval = answer - from;
                if (Math.Abs(interval) != (Math.Abs(degrees) == 4 ? 7 : 5)) continue;
                if (Statement(soggetto, answer, duo[1 - leader].Window, 1 - leader, Heads[head].Quarters, twice, scale, bars, entryBars, first.Sung)
                    is not { } second) continue;
                foreach (int closeClass in scale)
                {
                    // The first voice's opening bar, sung an octave lower on the arrival of the duo's cadence, stands
                    // well under the closing tones held there.
                    if (first.Sung.Any(t => t.At < 4 && t.At % 2 == 0 && !Consonant(closeClass + 120 - t.Pitch))) continue;
                    foreach (var (cadence, upperRises) in CadencesOn(closeClass, duo, mode, bars))
                    {
                        int over = Mod12(closeClass - mode.Finalis);
                        double fitness =
                            (Math.Abs(interval) == 7 ? 1.6 : 0.8)
                            + (leader == 0 ? 1.2 : 0)
                            + (Mod12(from - soggetto[0]) == 0 ? 0.6 : 0)
                            + (closeClass == Mod12(sectionClose) ? 2.0 : over == 0 ? 1.4 : over == 7 ? 1.0 : 0)
                            + (upperRises ? 0.6 : 0)
                            // Of his 14 pieces that one voice begins alone, 7 let the second enter a bar later and 1 two bars.
                            + (entryBars == 1 ? 2.0 : 0)
                            + lengthWeight
                            + Heads[head].Count / 3.5
                            + 2.5 * Chance(found.Count, bars, leader * 8 + entryBars);
                        int close = NearestOf(closeClass, sectionClose);
                        found.Add((new Plan(bars, leader, entryBars, interval, close,
                            LineOf(soggetto, mode.Finalis, close, bars), cadence,
                            new ImitationPlanEntry(0, 0, new[] { first.Entry, second.Entry }), fitness), head));
                    }
                }
            }
        }
        // The fittest first, but not one plan's near doubles one after another.
        var ordered = new List<Plan>();
        var ofHead = new Dictionary<(int, int, int, int), int>();
        foreach (var (plan, head) in found.OrderByDescending(p => p.Plan.Fitness))
        {
            var key = (head, plan.Leader, plan.EntryBars, plan.Entries.Entries[0].Pins[0].Pitch);
            int already = ofHead.GetValueOrDefault(key);
            if (already >= 2) continue;
            ofHead[key] = already + 1;
            ordered.Add(plan);
        }
        return ordered;
    }

    /// <summary>The plan's line under so many bars: the soggetto's tones one to a bar, then the final, then the close.</summary>
    private static List<VoiceEvent> LineOf(IReadOnlyList<int> soggetto, int final, int close, int bars)
    {
        int tones = Math.Min(soggetto.Count, bars - 1);
        return Enumerable.Range(0, bars).Select(b => new VoiceEvent(b * Semibreve, Semibreve,
            b == bars - 1 ? close : b < tones ? soggetto[b] : final)).ToList();
    }

    /// <summary>The tones the first voice may begin on: the soggetto's own first tone, or the one a fifth over or under
    /// it, in every octave of the voice's range.</summary>
    private static IEnumerable<int> FirstTones(int soggettoFirst, Ambitus range, int[] scale)
    {
        for (int p = range.Lowest; p <= range.Highest; p++)
            if (Array.IndexOf(scale, Mod12(p)) >= 0 && Mod12(p - soggettoFirst) is 0 or 5 or 7) yield return p;
    }

    /// <summary>One tone of a statement: where it begins from the duo's start and how long it is, in quarter notes.</summary>
    private readonly record struct Tone(int At, int Length, int Pitch);

    private sealed record Stated(ImitationEntry Entry, IReadOnlyList<Tone> Sung);

    /// <summary>One statement of the soggetto's head from this tone, entering after so many bars; null where a tone lies
    /// outside the voice's range, where a move is one the style does not make, where the head's rhythm fills no bars the
    /// search can write, where it reaches into the cadence, or where a tone clashes with what the other voice states.</summary>
    private static Stated? Statement(
        IReadOnlyList<int> soggetto, int from, Ambitus range, int slot, int[] head, bool firstToneTwice, int[] scale,
        int bars, int entryBar, IReadOnlyList<Tone>? against)
    {
        int by = ImitationPlanner.DegreeOf(from, scale) - ImitationPlanner.DegreeOf(soggetto[0], scale);
        var pitches = soggetto.Select(p => ImitationPlanner.PitchOfDegree(ImitationPlanner.DegreeOf(p, scale) + by, scale)).ToList();
        if (pitches.Min() < range.Lowest || pitches.Max() > range.Highest) return null;
        if (firstToneTwice) pitches.Insert(0, pitches[0]);
        for (int i = 1; i < pitches.Count; i++)
        {
            if (FloridMelodicBan.Bans(pitches[i] - pitches[i - 1])) return null;
            if (i > 1 && !LineRefusalRules.ProbeTwoLeapsOneWayAllowed
                && FloridMelodicBan.BansTwoLeaps(pitches[i - 1] - pitches[i - 2], pitches[i] - pitches[i - 1])) return null;
        }
        var sung = new List<Tone>();
        int at = entryBar * 4;
        for (int i = 0; i < pitches.Count; i++)
        {
            int length = i < head.Length ? head[i] : head[^1];
            sung.Add(new Tone(at, length, pitches[i]));
            at += length;
        }
        // The bar before the cadence's last two holds the suspension's preparation; the statement ends before it.
        if (at > (bars - 3) * 4) return null;
        for (int i = 0; i < sung.Count; i++)
        {
            // A quarter note off the beat is come to by step and left by step.
            bool passes = sung[i].Length == 1 && sung[i].At % 2 == 1;
            if (passes && (Math.Abs(sung[i].Pitch - sung[i - 1].Pitch) > 2
                || i + 1 < sung.Count && Math.Abs(sung[i + 1].Pitch - sung[i].Pitch) > 2)) return null;
            if (against is null) continue;
            foreach (var other in against)
            {
                if (other.At >= sung[i].At + sung[i].Length || other.At + other.Length <= sung[i].At
                    || Consonant(Math.Abs(sung[i].Pitch - other.Pitch))) continue;
                bool otherPasses = other.Length == 1 && other.At % 2 == 1;
                if (!(passes && other.At < sung[i].At) && !(otherPasses && sung[i].At < other.At)) return null;
            }
        }
        var shapes = new List<PlannedShape>();
        var pins = new List<PlannedPitch>();
        for (int bar = entryBar; bar * 4 < at; bar++)
        {
            int start = bar * 4, held = sung.Any(t => t.At < start && t.At + t.Length > start)
                ? sung.First(t => t.At < start && t.At + t.Length > start) is var h ? h.At + h.Length - start : 0 : 0;
            var here = sung.Where(t => t.At >= start && t.At < start + 4).ToList();
            bool whole = at >= start + 4;
            if (ShapeOf(held, here.Select(t => (t.At - start, t.Length)).ToList(), whole) is not { } shape) return null;
            shapes.Add(new PlannedShape(bar, shape));
            for (int k = 0; k < here.Count; k++)
            {
                int tone = sung.IndexOf(here[k]);
                pins.Add(new PlannedPitch(bar, k, here[k].Pitch, SourceGiven: Math.Max(0, firstToneTwice ? tone - 1 : tone), StatementTone: true));
            }
        }
        return new Stated(new ImitationEntry(slot, PreStatement: false, Array.Empty<BreathTone>(), entryBar, shapes, pins), sung);
    }

    // The bar rhythms a head is written with: how long the bar begins with a held note, then its notes, a length past
    // the bar's end being a note held on. In quarter notes.
    private static readonly (GivenNoteRhythm Shape, int Held, (int At, int Length)[] Notes)[] BarShapes =
    {
        (GivenNoteRhythm.SingleNote, 0, new[] { (0, 4) }),
        (GivenNoteRhythm.SingleNoteTied, 0, new[] { (0, 6) }),
        (GivenNoteRhythm.TwoNotes, 0, new[] { (0, 2), (2, 2) }),
        (GivenNoteRhythm.TwoNotesTied, 0, new[] { (0, 2), (2, 4) }),
        (GivenNoteRhythm.DottedMinimCrotchet, 0, new[] { (0, 3), (3, 1) }),
        (GivenNoteRhythm.TwoCrotchetsMinim, 0, new[] { (0, 1), (1, 1), (2, 2) }),
        (GivenNoteRhythm.MinimTwoCrotchets, 0, new[] { (0, 2), (2, 1), (3, 1) }),
        (GivenNoteRhythm.FourNotes, 0, new[] { (0, 1), (1, 1), (2, 1), (3, 1) }),
        (GivenNoteRhythm.SuspensionAttack, 2, new[] { (2, 2) }),
        (GivenNoteRhythm.HeldThenTwoCrotchets, 2, new[] { (2, 1), (3, 1) }),
    };

    /// <summary>The bar rhythm with these notes: all of them, or, in a head's last bar, its first ones.</summary>
    private static GivenNoteRhythm? ShapeOf(int held, IReadOnlyList<(int At, int Length)> notes, bool whole)
    {
        foreach (var (shape, heldIn, its) in BarShapes)
        {
            if (heldIn != held || (whole ? its.Length != notes.Count : its.Length <= notes.Count)) continue;
            bool same = true;
            for (int i = 0; i < notes.Count && same; i++) same = its[i] == notes[i];
            if (same) return shape;
        }
        return null;
    }

    private static bool Consonant(int semitones) => Mod12(semitones) is 0 or 3 or 4 or 7 or 8 or 9;

    /// <summary>The cadences two voices can make on this tone: one holds it over the bar line and steps down and up again,
    /// the other steps down onto it; the higher voice rises, or the lower.</summary>
    private static IEnumerable<(CadencePlanEntry Plan, bool UpperRises)> CadencesOn(
        int closeClass, FreeVoiceSlotSpec[] duo, ModeContext mode, int bars)
    {
        int last = bars - 1, before = last - 1, preparation = last - 2;
        foreach (bool upperRises in new[] { true, false })
        {
            int rising = upperRises ? 0 : 1, falling = 1 - rising;
            (int Rising, int Falling, double Off)? best = null;
            for (int r = duo[rising].Window.Lowest; r <= duo[rising].Window.Highest; r++)
            {
                if (Mod12(r - closeClass) != 0) continue;
                // An octave apart at the arrival, or, the lower voice rising, on one tone.
                foreach (int f in upperRises ? new[] { r - 12 } : new[] { r, r + 12 })
                {
                    if (f < duo[falling].Window.Lowest || f + 2 > duo[falling].Window.Highest || r - 2 < duo[rising].Window.Lowest) continue;
                    double off = Math.Abs(r - Middle(duo[rising])) + Math.Abs(f - Middle(duo[falling]));
                    if (best is null || off < best.Value.Off) best = (r, f, off);
                }
            }
            if (best is not { } at) continue;
            bool wholeToneAbove = mode.IsInMode(at.Falling + 2);
            if (!wholeToneAbove && !mode.IsInMode(at.Falling + 1)) continue;
            int above = wholeToneAbove ? at.Falling + 2 : at.Falling + 1;
            // Under a semitone from above the rising voice comes from the whole tone below (F to E with D to E).
            int below = wholeToneAbove && !mode.TakesNoRaisedLeadingTone(at.Rising) ? at.Rising - 1 : at.Rising - 2;
            if (!mode.IsInMode(below) && !mode.AllowFicta) continue;
            var rises = new CadenceVoicePlan(rising, CadenceRole.Cantizans, CadenceDevice.Suspension,
                new[]
                {
                    new PlannedShape(preparation, GivenNoteRhythm.TwoNotesTied),
                    new PlannedShape(before, GivenNoteRhythm.SuspensionAttack),
                    new PlannedShape(last, GivenNoteRhythm.SingleNote),
                },
                new[]
                {
                    new PlannedPitch(preparation, 1, at.Rising),
                    new PlannedPitch(before, 0, below),
                    new PlannedPitch(last, 0, at.Rising, ClosingTone: true),
                });
            var falls = new CadenceVoicePlan(falling, CadenceRole.StepClose, CadenceDevice.None,
                new[] { new PlannedShape(before, GivenNoteRhythm.SingleNote), new PlannedShape(last, GivenNoteRhythm.SingleNote) },
                new[] { new PlannedPitch(before, 0, above), new PlannedPitch(last, 0, at.Falling, ClosingTone: true) });
            yield return (new CadencePlanEntry(0, CadenceGrade.Full, at.Falling, new[] { rises, falls }), upperRises);
        }
    }

    /// <summary>What is wanting in a written duo; null where it stands as planned: both voices to the last bar's end on the
    /// cadence's tones, the suspension with its resolution, the second voice in its bar, the soggetto's head in both, and no
    /// dissonance that both strike together (a fourth is one where two voices sing alone).</summary>
    private static string? WhyNot(JointVoiceSearchSuccess duo, Plan plan)
    {
        if (duo.KeptVoices is not { Count: 2 } kept || kept[0] is null || kept[1] is null) return "no record of the voices";
        long end = plan.Bars * Semibreve;
        foreach (var part in plan.Cadence.Voices)
        {
            var sung = duo.Voices[part.Slot].Events;
            if (sung.Count < 4 || sung[^1].StartChronons != end - Semibreve || sung[^1].LengthChronons != Semibreve
                || sung[^1].Pitch != part.Pins[^1].Pitch || sung[^2].Pitch != part.Pins[^2].Pitch) return "the cadence's tones";
            if (part.Device == CadenceDevice.Suspension
                && (sung[^3].Pitch != sung[^1].Pitch || sung[^3].StartChronons >= end - 2 * Semibreve)) return "the suspension";
        }
        // Every tone of the head stands in both voices, in order from the voice's first note.
        foreach (var entry in plan.Entries.Entries)
        {
            var sung = duo.Voices[entry.Slot].Events;
            if (sung[0].StartChronons != entry.EntryGivenIndex * Semibreve || sung.Count < entry.Pins.Count) return "an entry's place";
            for (int i = 0; i < entry.Pins.Count; i++)
                if (sung[i].Pitch != entry.Pins[i].Pitch) return $"tone {i + 1} of a statement";
        }
        foreach (var struck in duo.Voices[0].Events)
            foreach (var with in duo.Voices[1].Events.Where(e => e.StartChronons == struck.StartChronons))
                if (!Consonant(Math.Abs(struck.Pitch - with.Pitch))) return "a dissonance struck by both";
        return null;
    }

    /// <summary>How far a duo falls short of the movement of Lassus's own: too few notes a bar, too many whole ones, too
    /// many tones struck again, too long a stay on one tone.</summary>
    private static double Dullness(JointVoiceSearchSuccess duo, Plan plan)
    {
        int notes = duo.Voices.Sum(v => v.Events.Count);
        double whole = duo.Voices.Sum(v => v.Events.Count(e => e.LengthChronons >= Semibreve)) / (double)notes;
        int again = 0;
        double longest = 0;
        foreach (var voice in duo.Voices)
        {
            double stay = 0;
            for (int i = 0; i < voice.Events.Count; i++)
            {
                bool same = i > 0 && voice.Events[i].Pitch == voice.Events[i - 1].Pitch;
                if (same) again++;
                stay = (same ? stay : 0) + voice.Events[i].LengthChronons * 4.0 / Semibreve;
                longest = Math.Max(longest, stay);
            }
        }
        return 2 * Math.Max(0, LeastNotesABar - notes / (double)(2 * plan.Bars - plan.EntryBars)) + 3 * Math.Max(0, whole - MostWholeNotes)
            + 3 * Math.Max(0, again / (double)notes - MostRepeated) + 0.2 * Math.Max(0, longest - LongestStay);
    }

    // ── The opening from the duo ────────────────────────────────────────────

    /// <summary>The duo, its copy an octave lower from the arrival of its cadence on, and the upper pair written on over
    /// the copy to the arrival of the same cadence there: one opening for each way of going on that can be written.</summary>
    private static IEnumerable<Written> Continued(Plan plan, KeptVoice high, KeptVoice low, int number, List<int> order,
        IReadOnlyList<FreeVoiceSlotSpec> voices, long seed, Func<WritingTask, JointVoiceSearchSuccess?> write)
    {
        int duo = plan.Bars, later = duo - 1, bars = duo + later;
        var soggetto = plan.Line.Take(duo - 1).Select(e => e.Pitch).ToList();
        int final = plan.Line[^2].Pitch;
        var line = Enumerable.Range(0, bars).Select(b => new VoiceEvent(b * Semibreve, Semibreve,
            b == bars - 1 ? plan.CloseTone : b < soggetto.Count ? soggetto[b] : final)).ToList();
        var lower = new[] { Moved(high, later, -12, bars), Moved(low, later, -12, bars) };
        var duoStands = new KeptMusic(new[] { Moved(high, 0, 0, bars), Moved(low, 0, 0, bars) }, duo, duo * Semibreve);
        var upper = new[] { voices[order[0]], voices[order[1]] };
        // The ways of going on, each at its weight's chance of being the first tried.
        var ways = RestsAfterTheDuo.Select((way, i) => (Way: way, Index: i,
                Key: Math.Log(Math.Max(1e-9, LineEndingClosePlanner.Roll(seed, number, i, 0x20202))) / way.Weight))
            .OrderByDescending(w => w.Key).ToList();
        foreach (var (way, index, _) in ways)
        {
            var rests = new[] { (Voice: plan.Leader, Rests: way.First), (Voice: 1 - plan.Leader, Rests: way.Second) }.Where(v => v.Rests)
                .Select(v => new CadenceVoicePlan(v.Voice, CadenceRole.StepClose, CadenceDevice.None, Array.Empty<PlannedShape>(),
                    Array.Empty<PlannedPitch>(), RestGiven: Enumerable.Range(duo, RestBars).ToList())).ToList();
            var plans = rests.Count == 0 ? Array.Empty<CadencePlanEntry>()
                : new[] { new CadencePlanEntry(0, CadenceGrade.Full, plan.CloseTone, rests) };
            if (write(new WritingTask(line, (0UL, (ulong)(bars * Semibreve)), upper, plans, null, lower.Select(v => v.Events).ToList(),
                    duoStands, number * 4 + index)) is not { KeptVoices: { Count: 2 } wrote } || wrote[0] is not { } first || wrote[1] is not { } second)
                continue;
            yield return Lay(plan, new[] { first, second, lower[0], lower[1] }, line, order);
        }
    }

    /// <summary>Whether two voices or more sing the third over the lowest on the arrival of the opening's last cadence.</summary>
    private static bool ClosesWithItsThirdTwice(Written opening)
    {
        long at = (opening.Bars - 1) * Semibreve;
        var chord = opening.Kept.Voices.SelectMany(v => v!.Events)
            .Where(e => e.StartChronons <= at && e.StartChronons + e.LengthChronons > at).Select(e => e.Pitch).ToList();
        return chord.Count > 0 && chord.Count(p => Mod12(p - chord.Min()) is 3 or 4) > 1;
    }

    private static Written Lay(Plan plan, KeptVoice[] fromTheHighest, IReadOnlyList<VoiceEvent> line, List<int> order)
    {
        int duo = plan.Bars, later = duo - 1, bars = duo + later;
        var kept = new KeptVoice?[order.Count];
        for (int v = 0; v < order.Count; v++) kept[order[v]] = fromTheHighest[v];
        int Slot(int duoVoice, int octaves) => order[duoVoice + 2 * octaves];
        var cadence = plan.Cadence with
        {
            ClosingTone = plan.Cadence.ClosingTone - 12,
            Voices = plan.Cadence.Voices.Select(v => v with
            {
                Slot = Slot(v.Slot, 1),
                Shapes = v.Shapes.Select(s => s with { GivenIndex = s.GivenIndex + later }).ToList(),
                Pins = v.Pins.Select(p => p with { GivenIndex = p.GivenIndex + later, Pitch = p.Pitch - 12 }).ToList(),
            }).ToList(),
        };
        var entries = new[] { 0, 1 }.SelectMany(octave => plan.Entries.Entries.Select(e => e with
        {
            Slot = Slot(e.Slot, octave),
            EntryGivenIndex = e.EntryGivenIndex + octave * later,
            Shapes = e.Shapes.Select(s => s with { GivenIndex = s.GivenIndex + octave * later }).ToList(),
            Pins = e.Pins.Select(p => p with { GivenIndex = p.GivenIndex + octave * later, Pitch = p.Pitch - 12 * octave }).ToList(),
        })).ToList();
        int first = plan.Leader, second = 1 - plan.Leader;
        return new Written(duo, bars, new[] { order[first], order[second] }, new[] { order[first + 2], order[second + 2] },
            plan.CloseTone, line, new KeptMusic(kept, bars, bars * Semibreve), cadence, new ImitationPlanEntry(0, 0, entries),
            plan.EntryBars, plan.Interval);
    }

    /// <summary>A voice of the duo so many bars later and so many semitones away, in an opening of so many bars.</summary>
    private static KeptVoice Moved(KeptVoice voice, int bars, int semitones, int of)
    {
        var figures = new GivenNoteRhythm?[of];
        var byNote = new bool[of];
        for (int g = 0; g < voice.Figures.Count && g + bars < of; g++)
        {
            byNote[g + bars] = voice.NoteMode is { } wrote && g < wrote.Count && wrote[g];
            // A bar written note by note names no rhythm; its entry only says that the voice sings there.
            figures[g + bars] = voice.Figures[g] ?? (byNote[g + bars] ? GivenNoteRhythm.SingleNote : null);
        }
        return new KeptVoice(
            voice.Events.Select(e => e with { StartChronons = e.StartChronons + bars * Semibreve, Pitch = e.Pitch + semitones }).ToList(),
            figures, NoteMode: byNote.Contains(true) ? byNote : null);
    }

    private static double Middle(FreeVoiceSlotSpec voice) => (voice.Window.Lowest + voice.Window.Highest) / 2.0;

    /// <summary>The tone of this class nearest to a pitch.</summary>
    private static int NearestOf(int pitchClass, int to)
    {
        int over = Mod12(pitchClass - to);
        return over <= 6 ? to + over : to + over - 12;
    }

    private static int Mod12(int p) => ((p % 12) + 12) % 12;
}

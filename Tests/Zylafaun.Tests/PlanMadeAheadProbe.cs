using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (2026-11-30, counterpoint thread; the question standing with him:
/// shall a plan made ahead from the known cantus firmus be designed). WHETHER A PLAN CAN BE MADE:
/// against one given line, three other voices are planned one after another, each found by an
/// exhaustive search (every plan of that voice is weighed; none is missed).
/// HeldAgainstGivenLineProbe counted what one held note is allowed by the given line; this probe
/// adds what that count left out: each voice's own line and range, the voices against each
/// other, and no parallel fifths, octaves or unisons.
/// <para>TWO KINDS OF PLAN are measured. THE MINIM PLAN: every planned note is a minim or longer,
/// struck on the bar's start (a semibreve bar) for 1 to 4 minims or on the bar's middle for 1 or
/// 2 minims. THE CROTCHET PLAN: the note lengths the app's second writing technique has, by the
/// crotchet of the bar where the note is struck (first: 1, 2, 3, 4, 6 or 8 crotchets; third: 1,
/// 2, 3 or 4; second and fourth: 1), a note on the second or fourth crotchet reached by step
/// from the voice's note before.</para>
/// <para>THE RULES OF BOTH (far fewer than the app's; a plan is no finished piece): (1) a planned
/// note's pitch lies within the range the voice has in the piece itself and belongs to a pitch
/// class that makes at least 3% of the piece's notes; (2) at its strike and for as long as it
/// sounds it makes no second, seventh or tritone with any note of the given line or of a voice
/// planned before it, and no fourth with the lowest note sounding, except against a note of the
/// given line that the chant-passing rule licenses (a crotchet or shorter struck off the minim
/// grid, reached and left by step, as a passing note or a lower neighbour); (3) where it and
/// another voice both move at the same moment they do not go from a fifth to a fifth or from an
/// octave or unison to an octave or unison; (4) from the voice's note before, it repeats, steps,
/// or leaps a third, a fourth, a fifth, an octave, or a minor sixth upward; (5) where no note can
/// stand the voice is left unplanned for that minim or crotchet. Each voice takes the plan with
/// the least time unplanned and, among those, the fewest notes (the longest notes). The
/// suspension licence is not counted, and no planned note is dissonant (no passing note is
/// planned). Every plan is checked again by separate code (<see cref="Faults"/>); the plans that
/// fail are a row of the report.</para>
/// PLAN_AHEAD_OUT = the report (the probe runs only when it is set); PLAN_AHEAD_CORPUS = the
/// corpus folder (four-voice movements; every voice the given line in turn); PLAN_AHEAD_SETS =
/// label=path;label=path, pieces as SilentFrameProbe's SILENT_FRAME_DUMP writes them (the given
/// line is the voice named "Cantus voice"); PLAN_AHEAD_ORDER = "bottom" plans the bottom voice
/// first, then the top, then the inner (else top, bottom, inner: the order the app writes in);
/// PLAN_AHEAD_DUMP = a file that receives the crotchet plans of the first three pieces of each
/// set, place by place.
/// </summary>
public class PlanMadeAheadProbe
{
    private const long S = NoteValue.Semibreve;
    private const long M = NoteValue.Minim;
    private const long C = NoteValue.Semiminim;
    private const string Chant = "Cantus voice";
    private const long UnplannedCost = 1_000_000;
    private const long StrikeCost = 1_000;
    private const long NoTriadCost = 100_000;

    private static readonly int[] MinimsAtBarStart = { 1, 2, 3, 4 };
    private static readonly int[] MinimsAtBarMiddle = { 1, 2 };
    private static readonly int[] CrotchetsAtFirst = { 1, 2, 3, 4, 6, 8 };
    private static readonly int[] CrotchetsAtThird = { 1, 2, 3, 4 };
    private static readonly int[] CrotchetOnly = { 1 };

    private static int Pc(int v) => ((v % 12) + 12) % 12;
    private static bool Clash(int a, int b) => Pc(a - b) is 1 or 2 or 6 or 10 or 11;
    /// <summary>1 = an octave or unison, 2 = a fifth, 0 = neither.</summary>
    private static int Perfect(int a, int b)
    {
        int d = (Math.Max(a, b) - Math.Min(a, b)) % 12;
        return d == 0 ? 1 : d == 7 ? 2 : 0;
    }
    private static bool LineMoveAllowed(int from, int to)
        => Math.Abs(to - from) is 0 or 1 or 2 or 3 or 4 or 5 or 7 or 12 || to - from == 8;
    private static bool IsStep(int from, int to) => Math.Abs(to - from) is 1 or 2;

    /// <summary>The lengths, in units, a note struck at <paramref name="tick"/> may take.</summary>
    private static int[] LengthsAt(long tick, long unit)
    {
        long into = tick % S;
        if (unit == M) return into == 0 ? MinimsAtBarStart : MinimsAtBarMiddle;
        return into == 0 ? CrotchetsAtFirst : into == M ? CrotchetsAtThird : CrotchetOnly;
    }

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("PLAN_AHEAD_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("PLAN_AHEAD_CORPUS") ?? "";
        string sets = Environment.GetEnvironmentVariable("PLAN_AHEAD_SETS") ?? "";
        string dumpPath = Environment.GetEnvironmentVariable("PLAN_AHEAD_DUMP") ?? "";
        bool bottomFirst = (Environment.GetEnvironmentVariable("PLAN_AHEAD_ORDER") ?? "") == "bottom";
        var dump = dumpPath.Length > 0 ? new StringBuilder() : null;

        var columns = new List<(string Label, CadentialTritoneProbe.Column Figures)>();
        if (corpus.Length > 0)
        {
            var his = MeasuredCorpusByMode.Load(corpus)
                .Where(m => m.Voices.Count(v => v.Notes.Count > 0) == 4).ToList();
            columns.Add(("Palestrina, each voice in turn", Figures(his, everyVoice: true, bottomFirst, null, "")));
        }
        foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            string label = part[..eq].Trim();
            columns.Add((label, Figures(TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim()), everyVoice: false, bottomFirst, dump, label)));
        }
        string heading =
            "# Whether a plan can be made ahead against a given line: Palestrina's voices and the program's chants\n\n"
            + "Written by `PlanMadeAheadProbe`. One voice is the given line (in Palestrina's movements every\n"
            + "voice in turn; in the program's pieces the cantus firmus). The other three voices are planned\n"
            + "one after another (" + (bottomFirst ? "bottom, top, inner" : "top, bottom, inner") + "), each by an exhaustive search under the plan's rules (the\n"
            + "probe's summary lists them). Each voice takes the plan with the least time unplanned, then\n"
            + "the fewest notes. Each deviation is the column's figure against the first column's, in\n"
            + "percent of the first column's.";
        File.WriteAllText(outPath, CadentialTritoneProbe.Report(columns, heading));
        if (dump is not null) File.WriteAllText(dumpPath, dump.ToString());
    }

    private sealed class Tally
    {
        public int Lines, FullyPlanned, Faults, PairWorse;
        public readonly int[] VoiceFullyPlanned = new int[3];
        public long Places, TriadFewestNotes, TriadMostTriads, GivenStrikes, VoicesStrikingWithGiven, AllStrikeWithGiven, NoneStrikeWithGiven;
        public readonly long[] VoiceTime = new long[3], Unplanned = new long[3], Notes = new long[3], PlannedTime = new long[3];
        public readonly long[] LengthCount = new long[9];   // by crotchets, 1 to 8

        public void Add(Tally o)
        {
            Lines += o.Lines; FullyPlanned += o.FullyPlanned; Faults += o.Faults; PairWorse += o.PairWorse;
            for (int i = 0; i < 3; i++) VoiceFullyPlanned[i] += o.VoiceFullyPlanned[i];
            Places += o.Places; TriadFewestNotes += o.TriadFewestNotes; TriadMostTriads += o.TriadMostTriads;
            GivenStrikes += o.GivenStrikes; VoicesStrikingWithGiven += o.VoicesStrikingWithGiven;
            AllStrikeWithGiven += o.AllStrikeWithGiven; NoneStrikeWithGiven += o.NoneStrikeWithGiven;
            for (int i = 0; i < 3; i++)
            {
                VoiceTime[i] += o.VoiceTime[i]; Unplanned[i] += o.Unplanned[i];
                Notes[i] += o.Notes[i]; PlannedTime[i] += o.PlannedTime[i];
            }
            for (int i = 0; i < LengthCount.Length; i++) LengthCount[i] += o.LengthCount[i];
        }
    }

    private static CadentialTritoneProbe.Column Figures(
        List<Movement> movements, bool everyVoice, bool bottomFirst, StringBuilder? dump, string label)
    {
        var minimPlan = new Tally();
        var crotchetPlan = new Tally();
        var pairPlan = new Tally();
        bool pair = (Environment.GetEnvironmentVariable("PLAN_AHEAD_PAIR") ?? "") == "on";
        var gate = new object();
        int dumped = 0;
        System.Threading.Tasks.Parallel.ForEach(movements,
            new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = pair ? 24 : 32 },
            mov =>
            {
                var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
                if (voices.Count != 4) return;
                var byPc = new int[12];
                int all = 0;
                foreach (var v in voices) foreach (var n in v.Notes) { byPc[Pc(n.Pitch)]++; all++; }
                var tried = new bool[12];
                for (int pc = 0; pc < 12; pc++) tried[pc] = byPc[pc] * 100 >= all * 3;

                var localMinim = new Tally();
                var localCrotchet = new Tally();
                var localPair = new Tally();
                foreach (var line in voices)
                {
                    if (!everyVoice && line.Name != Chant) continue;
                    // The other three, the highest first: [0] top, [1] inner, [2] bottom.
                    var others = voices.Where(v => !ReferenceEquals(v, line))
                        .OrderByDescending(v => v.Notes.Average(n => (double)n.Pitch)).ToArray();
                    int[] order = bottomFirst ? new[] { 2, 0, 1 } : new[] { 0, 2, 1 };
                    foreach (long unit in pair ? Array.Empty<long>() : new[] { M, C })
                    {
                        var plan = PlanAgainst(line.Notes, others, order, tried, unit, mostTriadsLast: false);
                        var planTriads = PlanAgainst(line.Notes, others, order, tried, unit, mostTriadsLast: true);
                        Count(unit == M ? localMinim : localCrotchet, line.Notes, plan, planTriads, unit);
                        if (unit == C && dump is not null && !everyVoice && !pair)
                            lock (gate)
                                if (dumped < 3) { dumped++; Write(dump, label + ", " + mov.Name, line.Notes, plan); }
                    }
                    if (!pair) continue;
                    // The two outer voices found together (every pair of lines weighed), then the
                    // inner voice against them.
                    var (t0, minims) = GridOf(line.Notes);
                    int places = minims * 2;
                    if (places == 0) continue;
                    var (top, bottom, pairCost) = PlanPair(line.Notes, PitchesOf(others[0], tried), PitchesOf(others[2], tried), t0, places);
                    var standing = new List<List<CorpusNote>> { line.Notes, top, bottom };
                    var innerPitches = PitchesOf(others[1], tried);
                    var together = new[] { top, PlanVoice(standing, t0, places, innerPitches, C, mostTriads: false), bottom };
                    var togetherTriads = new[] { top, PlanVoice(standing, t0, places, innerPitches, C, mostTriads: true), bottom };
                    Count(localPair, line.Notes, together, togetherTriads, C);
                    // The search's own check: a pair found together is never worse than the
                    // same two voices found one after another, in either order.
                    long oneAfterAnother = long.MaxValue;
                    foreach (var o in new[] { new[] { 0, 2 }, new[] { 2, 0 } })
                    {
                        var seq = PlanAgainst(line.Notes, others, o, tried, C, mostTriadsLast: false);
                        oneAfterAnother = Math.Min(oneAfterAnother, OuterCost(seq[0], places) + OuterCost(seq[2], places));
                    }
                    if (pairCost > oneAfterAnother) localPair.PairWorse++;
                    if (dump is not null && !everyVoice)
                        lock (gate)
                            if (dumped < 3) { dumped++; Write(dump, label + ", " + mov.Name, line.Notes, together); }
                }
                lock (gate) { minimPlan.Add(localMinim); crotchetPlan.Add(localCrotchet); pairPlan.Add(localPair); }
            });

        var c = new CadentialTritoneProbe.Column();
        if (pair)
        {
            Rows(c, "THE TWO OUTER VOICES FOUND TOGETHER, then the inner voice (the note lengths of the second writing technique)", pairPlan, pairRow: true);
            return c;
        }
        Rows(c, "THE MINIM PLAN: three voices planned against the given line, every note a minim or longer on the minim grid", minimPlan);
        Rows(c, "THE CROTCHET PLAN: the same, with the note lengths of the second writing technique (crotchets allowed)", crotchetPlan);
        return c;
    }

    private static int[] PitchesOf(VoicePart voice, bool[] tried)
    {
        int low = voice.Notes.Min(n => n.Pitch), high = voice.Notes.Max(n => n.Pitch);
        return Enumerable.Range(low, high - low + 1).Where(p => tried[Pc(p)]).ToArray();
    }

    /// <summary>The cost the search gives one voice's line: its crotchets without a note and
    /// its notes.</summary>
    private static long OuterCost(List<CorpusNote> notes, int places)
        => (places - notes.Sum(n => n.Dur / C)) * UnplannedCost + notes.Count * StrikeCost;

    private static void Rows(CadentialTritoneProbe.Column c, string s, Tally t, bool pairRow = false)
    {
        static double Share(long part, long whole) => whole == 0 ? double.NaN : 100.0 * part / whole;
        c.Set(s, "Given lines read", t.Lines, "");
        if (pairRow)
            c.Set(s, "Given lines where the two voices found together came out worse than found one after another (the search's own check: must be 0)", t.PairWorse, "");
        c.Set(s, "Given lines against which all three voices are planned with no time left unplanned", Share(t.FullyPlanned, t.Lines), "%");
        string[] names = { "top voice", "inner voice", "bottom voice" };
        for (int i = 0; i < 3; i++)
            c.Set(s, $"Given lines against which the {names[i]} is planned with no time left unplanned", Share(t.VoiceFullyPlanned[i], t.Lines), "%");
        for (int i = 0; i < 3; i++)
            c.Set(s, $"Time left unplanned, {names[i]}", Share(t.Unplanned[i], t.VoiceTime[i]), "%");
        c.Set(s, "Time left unplanned, the three voices together", Share(t.Unplanned.Sum(), t.VoiceTime.Sum()), "%");
        c.Set(s, "Crotchets left unplanned for each given line, the three voices together (mean)",
            t.Lines == 0 ? double.NaN : t.Unplanned.Sum() / (double)C / t.Lines, "");
        c.Set(s, "Length of a given line in minims (mean)", t.Lines == 0 ? double.NaN : t.Places / (double)t.Lines, "");
        c.Set(s, "Plans that fail the separate check of the rules", t.Faults, "");
        long notes = t.Notes.Sum();
        c.Set(s, "Mean length of a planned note in minims", notes == 0 ? double.NaN : t.PlannedTime.Sum() / (double)notes / M, "");
        (int Crotchets, string Name)[] lengths =
        {
            (1, "a crotchet"), (2, "a minim"), (3, "a dotted minim"), (4, "a semibreve"), (6, "a dotted semibreve"), (8, "a breve"),
        };
        foreach (var (crotchets, name) in lengths)
            c.Set(s, $"Planned notes that last {name}", Share(t.LengthCount[crotchets], notes), "%");
        c.Set(s, "Notes the given line strikes for each minim of its length (how fast it moves)",
            t.Places == 0 ? double.NaN : t.GivenStrikes / (double)t.Places, "");
        c.Set(s, "At a strike of the given line: planned voices that strike with it, share of the three", Share(t.VoicesStrikingWithGiven, t.GivenStrikes * 3), "%");
        c.Set(s, "At a strike of the given line: all three planned voices strike with it", Share(t.AllStrikeWithGiven, t.GivenStrikes), "%");
        c.Set(s, "At a strike of the given line: no planned voice strikes with it", Share(t.NoneStrikeWithGiven, t.GivenStrikes), "%");
        c.Set(s, "Minim-grid places where a complete major or minor triad sounds (the plans with the fewest notes)", Share(t.TriadFewestNotes, t.Places), "%");
        c.Set(s, "Minim-grid places where a complete major or minor triad sounds (the voice planned last planned for the most triads instead)", Share(t.TriadMostTriads, t.Places), "%");
    }

    // ── One voice's plan ──────────────────────────────────────────────────────────────────

    /// <summary>The first place of the minim grid at or after the line's first note, and the
    /// number of minims from there to the line's end.</summary>
    private static (long First, int Minims) GridOf(List<CorpusNote> line)
    {
        long first = line[0].OnTick, last = line[^1].OffTick;
        long t0 = first % M == 0 ? first : first - first % M + M;
        return (t0, (int)Math.Max(0, (last - t0 + M - 1) / M));
    }

    private static int IndexAt(List<CorpusNote> notes, long tick)
    {
        int lo = 0, hi = notes.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var n = notes[mid];
            if (tick < n.OnTick) hi = mid - 1;
            else if (tick >= n.OffTick) lo = mid + 1;
            else return mid;
        }
        return -1;
    }

    /// <summary>The chant-passing rule's licence for the given line's note <paramref name="i"/>
    /// struck dissonant under a held note (as in HeldAgainstGivenLineProbe).</summary>
    private static bool Licensable(List<CorpusNote> ln, int i)
    {
        var n = ln[i];
        if (n.Dur > C || n.OnTick % M == 0) return false;
        if (i == 0 || ln[i - 1].OffTick != n.OnTick) return false;
        if (i + 1 >= ln.Count || ln[i + 1].OnTick != n.OffTick) return false;
        int entry = n.Pitch - ln[i - 1].Pitch, exit = ln[i + 1].Pitch - n.Pitch;
        if (Math.Abs(entry) is not (1 or 2) || Math.Abs(exit) is not (1 or 2)) return false;
        return Math.Sign(entry) == Math.Sign(exit) || (entry < 0 && exit > 0);
    }

    /// <summary>The lowest pitch sounding at <paramref name="tick"/> among the fixed voices
    /// and <paramref name="own"/>.</summary>
    private static int LowestAt(List<List<CorpusNote>> fixedVoices, long tick, int own)
    {
        int lowest = own;
        foreach (var f in fixedVoices)
        {
            int i = IndexAt(f, tick);
            if (i >= 0 && f[i].Pitch < lowest) lowest = f[i].Pitch;
        }
        return lowest;
    }

    /// <summary>Whether <paramref name="pitch"/> and <paramref name="other"/> may sound together
    /// at <paramref name="tick"/>: no second, seventh or tritone, and no fourth whose lower note
    /// is the lowest note sounding.</summary>
    private static bool Consonant(List<List<CorpusNote>> fixedVoices, long tick, int pitch, int other)
    {
        if (Clash(pitch, other)) return false;
        int hi = Math.Max(pitch, other), lo = Math.Min(pitch, other);
        return (hi - lo) % 12 != 5 || LowestAt(fixedVoices, tick, pitch) != lo;
    }

    /// <summary>How many units (0 to <paramref name="most"/>) a note of this pitch struck at
    /// <paramref name="tick"/> may last against the fixed voices; the first of them is the
    /// given line.</summary>
    private static int LongestAllowed(List<List<CorpusNote>> fixedVoices, long tick, int pitch, int most, long unit)
    {
        long allowedEnd = tick + most * unit;
        for (int v = 0; v < fixedVoices.Count; v++)
        {
            var f = fixedVoices[v];
            int at = IndexAt(f, tick);
            if (at >= 0 && !Consonant(fixedVoices, tick, pitch, f[at].Pitch)) return 0;
            int j = at >= 0 ? at + 1 : FirstFrom(f, tick);
            for (; j < f.Count && f[j].OnTick < allowedEnd; j++)
            {
                if (Consonant(fixedVoices, f[j].OnTick, pitch, f[j].Pitch)) continue;
                if (v == 0 && Licensable(f, j)) continue;
                allowedEnd = f[j].OnTick;   // the note must end where this one is struck
                break;
            }
        }
        return (int)((allowedEnd - tick) / unit);
    }

    private static int FirstFrom(List<CorpusNote> notes, long tick)
    {
        int lo = 0, hi = notes.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (notes[mid].OnTick < tick) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    /// <summary>Whether the planned voice, going from <paramref name="from"/> to
    /// <paramref name="to"/> at <paramref name="tick"/>, moves in parallel fifths, octaves or
    /// unisons with a fixed voice that moves at the same moment.</summary>
    private static bool ParallelWithAFixedVoice(List<List<CorpusNote>> fixedVoices, long tick, int from, int to)
    {
        if (from == to) return false;
        foreach (var f in fixedVoices)
        {
            int at = IndexAt(f, tick);
            if (at <= 0 || f[at].OnTick != tick || f[at - 1].OffTick != tick || f[at - 1].Pitch == f[at].Pitch) continue;
            int before = Perfect(from, f[at - 1].Pitch);
            if (before != 0 && before == Perfect(to, f[at].Pitch)) return true;
        }
        return false;
    }

    /// <summary>The three voices (<paramref name="others"/>: top, inner, bottom) planned in
    /// <paramref name="order"/> against the given line; result [i] is the plan of others[i]
    /// (unplanned time is no note).</summary>
    private static List<CorpusNote>[] PlanAgainst(
        List<CorpusNote> given, VoicePart[] others, int[] order, bool[] tried, long unit, bool mostTriadsLast)
    {
        var fixedVoices = new List<List<CorpusNote>> { given };
        var planned = new List<CorpusNote>[others.Length];
        var (t0, minims) = GridOf(given);
        int places = (int)(minims * (M / unit));
        for (int k = 0; k < order.Length; k++)
        {
            var voice = others[order[k]];
            int low = voice.Notes.Min(n => n.Pitch), high = voice.Notes.Max(n => n.Pitch);
            var pitches = Enumerable.Range(low, high - low + 1).Where(p => tried[Pc(p)]).ToArray();
            var notes = PlanVoice(fixedVoices, t0, places, pitches, unit, mostTriadsLast && k == order.Length - 1);
            planned[order[k]] = notes;
            fixedVoices.Add(notes);
        }
        return planned;
    }

    /// <summary>One voice's best plan by an exhaustive search over the places: cost[k][s] is the
    /// least cost of a plan of the places before k whose last note, of pitch index s (or none:
    /// the index one past the pitches), ends at place k.</summary>
    private static List<CorpusNote> PlanVoice(
        List<List<CorpusNote>> fixedVoices, long t0, int places, int[] pitches, long unit, bool mostTriads)
    {
        int none = pitches.Length, states = pitches.Length + 1;
        var cost = new long[places + 1][];
        var from = new (int Place, int State)[places + 1][];
        for (int k = 0; k <= places; k++)
        {
            cost[k] = new long[states];
            from[k] = new (int, int)[states];
            Array.Fill(cost[k], long.MaxValue);
        }
        cost[0][none] = 0;
        var longest = new int[pitches.Length];
        var triadCost = new long[pitches.Length * 9];
        for (int k = 0; k < places; k++)
        {
            long tick = t0 + k * unit;
            int[] lengths = LengthsAt(tick, unit);
            bool weakCrotchet = unit == C && tick % M != 0;
            int most = Math.Min(lengths[^1], places - k);
            bool prepared = false;
            for (int s = 0; s < states; s++)
            {
                long here = cost[k][s];
                if (here == long.MaxValue) continue;
                if (here + UnplannedCost < cost[k + 1][none]) { cost[k + 1][none] = here + UnplannedCost; from[k + 1][none] = (k, s); }
                if (!prepared)
                {
                    prepared = true;
                    for (int q = 0; q < pitches.Length; q++) longest[q] = LongestAllowed(fixedVoices, tick, pitches[q], most, unit);
                    if (mostTriads) Array.Clear(triadCost);
                }
                // A note on the bar's second or fourth crotchet is reached by step.
                if (weakCrotchet && s == none) continue;
                for (int q = 0; q < pitches.Length; q++)
                {
                    if (longest[q] == 0) continue;
                    if (s != none)
                    {
                        if (!LineMoveAllowed(pitches[s], pitches[q])) continue;
                        if (weakCrotchet && !IsStep(pitches[s], pitches[q])) continue;
                        if (ParallelWithAFixedVoice(fixedVoices, tick, pitches[s], pitches[q])) continue;
                    }
                    foreach (int len in lengths)
                    {
                        if (len > longest[q]) break;
                        long c = here + StrikeCost;
                        if (mostTriads)
                        {
                            // The voice planned for the most triads: each unit of the note
                            // where no complete triad sounds costs as much as a hundred notes.
                            if (triadCost[q * 9 + len] == 0)
                            {
                                long lacking = 0;
                                for (int p = 0; p < len; p++)
                                    if (!TriadAt(fixedVoices, tick + p * unit, pitches[q])) lacking++;
                                triadCost[q * 9 + len] = 1 + lacking * NoTriadCost * unit / M;
                            }
                            c += triadCost[q * 9 + len] - 1;
                        }
                        if (c < cost[k + len][q]) { cost[k + len][q] = c; from[k + len][q] = (k, s); }
                    }
                }
            }
        }
        int best = none;
        for (int s = 0; s < states; s++) if (cost[places][s] < cost[places][best]) best = s;
        var notes = new List<CorpusNote>();
        for (int k = places, s = best; k > 0;)
        {
            var (pk, ps) = from[k][s];
            if (s != none) notes.Add(new CorpusNote(0, pitches[s], t0 + pk * unit, t0 + k * unit));
            k = pk; s = ps;
        }
        notes.Reverse();
        return notes;
    }

    /// <summary>Whether the pitch classes sounding at <paramref name="tick"/> (the voices and,
    /// where it is not negative, <paramref name="own"/>) are exactly a major or minor triad.</summary>
    private static bool TriadAt(List<List<CorpusNote>> voices, long tick, int own)
    {
        int set = own >= 0 ? 1 << Pc(own) : 0;
        foreach (var f in voices)
        {
            int i = IndexAt(f, tick);
            if (i >= 0) set |= 1 << Pc(f[i].Pitch);
        }
        for (int root = 0; root < 12; root++)
        {
            int fifth = 1 << ((root + 7) % 12);
            if (set == ((1 << root) | (1 << ((root + 4) % 12)) | fifth)
                || set == ((1 << root) | (1 << ((root + 3) % 12)) | fifth)) return true;
        }
        return false;
    }

    // ── The two outer voices found together ───────────────────────────────────────────────

    /// <summary>What one voice may do in one crotchet: the state it is left in (pitch index
    /// times 8 plus the crotchets its note still has to sound after this one), the pitch that
    /// sounds (-1: none), the pitch of the note before where a note is struck after one with no
    /// rest between (-1: none), whether a note is struck, and the cost.</summary>
    private readonly record struct Option(int State, int Pitch, int Before, bool Struck, long Cost);

    private static bool Dissonant(int a, int b, int lowest)
        => Clash(a, b) || ((Math.Max(a, b) - Math.Min(a, b)) % 12 == 5 && Math.Min(a, b) == lowest);

    /// <summary>How many crotchets (0 to <paramref name="most"/>) a note of this pitch struck
    /// at <paramref name="tick"/> may last against the given line by seconds, sevenths and
    /// tritones alone (the fourth is judged where the lowest note is known).</summary>
    private static int LongestWithoutClash(List<CorpusNote> given, long tick, int pitch, int most)
    {
        long allowedEnd = tick + most * C;
        int at = IndexAt(given, tick);
        if (at >= 0 && Clash(pitch, given[at].Pitch)) return 0;
        for (int j = at >= 0 ? at + 1 : FirstFrom(given, tick); j < given.Count && given[j].OnTick < allowedEnd; j++)
        {
            if (!Clash(pitch, given[j].Pitch) || Licensable(given, j)) continue;
            allowedEnd = given[j].OnTick;
            break;
        }
        return (int)((allowedEnd - tick) / C);
    }

    /// <summary>For every state of one voice (pitch index times 8 plus crotchets still to
    /// sound; the index one past the pitches = no note), what it may do in the crotchet at
    /// <paramref name="tick"/>.</summary>
    private static void BuildOptions(List<Option>[] options, int[] pitches, List<CorpusNote> given, long tick, int placesLeft)
    {
        int none = pitches.Length;
        int[] lengths = LengthsAt(tick, C);
        bool weakCrotchet = tick % M != 0;
        int most = Math.Min(lengths[^1], placesLeft);
        var longest = new int[pitches.Length];
        for (int q = 0; q < pitches.Length; q++) longest[q] = LongestWithoutClash(given, tick, pitches[q], most);
        for (int p = 0; p <= none; p++)
            for (int r = 0; r < 8; r++)
            {
                var list = options[p * 8 + r];
                list.Clear();
                if (p == none && r > 0) continue;
                if (r > 0) { list.Add(new Option(p * 8 + r - 1, pitches[p], -1, false, 0)); continue; }
                list.Add(new Option(none * 8, -1, -1, false, UnplannedCost));
                if (weakCrotchet && p == none) continue;
                for (int q = 0; q < pitches.Length; q++)
                {
                    if (longest[q] == 0) continue;
                    if (p != none && (!LineMoveAllowed(pitches[p], pitches[q]) || (weakCrotchet && !IsStep(pitches[p], pitches[q])))) continue;
                    foreach (int len in lengths)
                    {
                        if (len > longest[q]) break;
                        list.Add(new Option(q * 8 + len - 1, pitches[q], p != none ? pitches[p] : -1, true, StrikeCost));
                    }
                }
            }
    }

    /// <summary>The top and the bottom voice found together against the given line by an
    /// exhaustive search over the crotchets: every pair of lines is weighed. The state is what
    /// each of the two voices sounds and for how much longer. The rules are those of the
    /// crotchet lines; the two voices are judged against each other as against the given line.
    /// The pair with the least time without a note is taken and, among those, the fewest notes.</summary>
    private static (List<CorpusNote> Top, List<CorpusNote> Bottom, long Cost) PlanPair(
        List<CorpusNote> given, int[] top, int[] bottom, long t0, int places)
    {
        int nT = top.Length, nB = bottom.Length;
        int sT = (nT + 1) * 8, sB = (nB + 1) * 8, states = sT * sB;
        var cur = new long[states];
        var next = new long[states];
        Array.Fill(cur, long.MaxValue);
        cur[nT * 8 * sB + nB * 8] = 0;
        var back = new int[places + 1][];
        var optionsT = new List<Option>[sT];
        var optionsB = new List<Option>[sB];
        for (int i = 0; i < sT; i++) optionsT[i] = new List<Option>();
        for (int i = 0; i < sB; i++) optionsB[i] = new List<Option>();
        var later = new List<(int Pitch, bool Licensed)>();

        for (int k = 0; k < places; k++)
        {
            long tick = t0 + k * C;
            int gAt = IndexAt(given, tick);
            int gPitch = gAt >= 0 ? given[gAt].Pitch : -1;
            bool gStruck = gAt >= 0 && given[gAt].OnTick == tick;
            int gBefore = gStruck && gAt > 0 && given[gAt - 1].OffTick == tick ? given[gAt - 1].Pitch : -1;
            bool gLicensed = gStruck && Licensable(given, gAt);
            later.Clear();
            for (int j = gAt >= 0 ? gAt + 1 : FirstFrom(given, tick); j < given.Count && given[j].OnTick < tick + C; j++)
                if (given[j].OnTick > tick) later.Add((given[j].Pitch, Licensable(given, j)));
            BuildOptions(optionsT, top, given, tick, places - k);
            BuildOptions(optionsB, bottom, given, tick, places - k);
            Array.Fill(next, long.MaxValue);
            var backHere = new int[states];
            for (int a = 0; a < sT; a++)
            {
                var listT = optionsT[a];
                if (listT.Count == 0) continue;
                for (int b = 0; b < sB; b++)
                {
                    long here = cur[a * sB + b];
                    if (here == long.MaxValue) continue;
                    var listB = optionsB[b];
                    foreach (var ot in listT)
                        foreach (var ob in listB)
                        {
                            if (!MaySoundTogether(ot, ob, gPitch, gStruck, gBefore, gLicensed, later)) continue;
                            long c = here + ot.Cost + ob.Cost;
                            int to = ot.State * sB + ob.State;
                            if (c < next[to]) { next[to] = c; backHere[to] = a * sB + b; }
                        }
                }
            }
            back[k + 1] = backHere;
            (cur, next) = (next, cur);
        }

        // The best end: both voices' last notes end with the piece.
        int best = -1;
        for (int p = 0; p <= nT; p++)
            for (int q = 0; q <= nB; q++)
            {
                int s = p * 8 * sB + q * 8;
                if (cur[s] != long.MaxValue && (best < 0 || cur[s] < cur[best])) best = s;
            }
        var topNotes = new List<CorpusNote>();
        var bottomNotes = new List<CorpusNote>();
        if (best < 0) return (topNotes, bottomNotes, long.MaxValue);
        long cost = cur[best];
        var sequence = new int[places + 1];
        sequence[places] = best;
        for (int k = places; k > 0; k--) sequence[k - 1] = back[k][sequence[k]];
        for (int k = 0; k < places; k++)
        {
            int beforeT = sequence[k] / sB, afterT = sequence[k + 1] / sB;
            int beforeB = sequence[k] % sB, afterB = sequence[k + 1] % sB;
            if (beforeT % 8 == 0 && afterT / 8 != nT)
                topNotes.Add(new CorpusNote(0, top[afterT / 8], t0 + k * C, t0 + (k + afterT % 8 + 1) * C));
            if (beforeB % 8 == 0 && afterB / 8 != nB)
                bottomNotes.Add(new CorpusNote(0, bottom[afterB / 8], t0 + k * C, t0 + (k + afterB % 8 + 1) * C));
        }
        return (topNotes, bottomNotes, cost);
    }

    /// <summary>Whether the two voices' options may stand in one crotchet: against each other
    /// and against the given line, at the crotchet's start and at each note the given line
    /// strikes later within it. A pair of notes is judged where one of the two is struck.</summary>
    private static bool MaySoundTogether(Option ot, Option ob, int gPitch, bool gStruck, int gBefore, bool gLicensed,
        List<(int Pitch, bool Licensed)> later)
    {
        int tp = ot.Pitch, bp = ob.Pitch;
        int lowest = int.MaxValue;
        if (tp >= 0) lowest = tp;
        if (bp >= 0 && bp < lowest) lowest = bp;
        if (gPitch >= 0 && gPitch < lowest) lowest = gPitch;
        if (tp >= 0 && bp >= 0 && (ot.Struck || ob.Struck))
        {
            if (Dissonant(tp, bp, lowest)) return false;
            if (ot.Struck && ob.Struck && ot.Before >= 0 && ob.Before >= 0 && ot.Before != tp && ob.Before != bp)
            {
                int before = Perfect(ot.Before, ob.Before);
                if (before != 0 && before == Perfect(tp, bp)) return false;
            }
        }
        if (gPitch >= 0)
        {
            if (!WithTheGivenLine(ot, gPitch, gStruck, gBefore, gLicensed, lowest)) return false;
            if (!WithTheGivenLine(ob, gPitch, gStruck, gBefore, gLicensed, lowest)) return false;
        }
        foreach (var (pitch, licensed) in later)
        {
            if (licensed) continue;
            int low = pitch;
            if (tp >= 0 && tp < low) low = tp;
            if (bp >= 0 && bp < low) low = bp;
            if (tp >= 0 && Dissonant(tp, pitch, low)) return false;
            if (bp >= 0 && Dissonant(bp, pitch, low)) return false;
        }
        return true;
    }

    private static bool WithTheGivenLine(Option o, int gPitch, bool gStruck, int gBefore, bool gLicensed, int lowest)
    {
        if (o.Pitch < 0 || !(o.Struck || gStruck)) return true;
        if (Dissonant(o.Pitch, gPitch, lowest) && !(gStruck && !o.Struck && gLicensed)) return false;
        if (o.Struck && gStruck && o.Before >= 0 && gBefore >= 0 && o.Before != o.Pitch && gBefore != gPitch)
        {
            int before = Perfect(o.Before, gBefore);
            if (before != 0 && before == Perfect(o.Pitch, gPitch)) return false;
        }
        return true;
    }

    // ── Counting and the separate check ───────────────────────────────────────────────────

    private static void Count(Tally t, List<CorpusNote> given, List<CorpusNote>[] plan, List<CorpusNote>[] planTriads, long unit)
    {
        var (t0, minims) = GridOf(given);
        if (minims == 0) return;
        long span = minims * M;
        t.Lines++;
        t.Places += minims;
        bool full = true;
        for (int v = 0; v < 3; v++)
        {
            long plannedTime = plan[v].Sum(n => n.Dur);
            t.VoiceTime[v] += span;
            t.Unplanned[v] += span - plannedTime;
            t.PlannedTime[v] += plannedTime;
            t.Notes[v] += plan[v].Count;
            foreach (var n in plan[v]) t.LengthCount[(int)(n.Dur / C)]++;
            if (plannedTime != span) full = false; else t.VoiceFullyPlanned[v]++;
        }
        if (full) t.FullyPlanned++;
        foreach (var g in given)
        {
            if (g.OnTick < t0 || g.OnTick >= t0 + span) continue;
            t.GivenStrikes++;
            int with = 0;
            for (int v = 0; v < 3; v++)
            {
                int i = IndexAt(plan[v], g.OnTick);
                if (i >= 0 && plan[v][i].OnTick == g.OnTick) with++;
            }
            t.VoicesStrikingWithGiven += with;
            if (with == 3) t.AllStrikeWithGiven++;
            if (with == 0) t.NoneStrikeWithGiven++;
        }
        var allVoices = new List<List<CorpusNote>> { given, plan[0], plan[1], plan[2] };
        var allTriads = new List<List<CorpusNote>> { given, planTriads[0], planTriads[1], planTriads[2] };
        for (int k = 0; k < minims; k++)
        {
            long tick = t0 + k * M;
            if (TriadAt(allVoices, tick, -1)) t.TriadFewestNotes++;
            if (TriadAt(allTriads, tick, -1)) t.TriadMostTriads++;
        }
        if (Faults(given, plan, unit) > 0 || Faults(given, planTriads, unit) > 0) t.Faults++;
    }

    /// <summary>The separate check: every moment at which any voice strikes is read from the
    /// finished plan, and every pair of notes of which one is struck there is judged again
    /// (rules 2 and 3 of the summary); then each planned voice's lengths and line (rule 4 and
    /// the lengths of its kind of plan). It shares nothing with the search but the small tests
    /// of an interval and of a length. The number of faults.</summary>
    private static int Faults(List<CorpusNote> given, List<CorpusNote>[] plan, long unit)
    {
        var voices = new List<List<CorpusNote>> { given, plan[0], plan[1], plan[2] };
        var moments = new SortedSet<long>();
        foreach (var v in voices) foreach (var n in v) moments.Add(n.OnTick);
        int faults = 0;
        var at = new int[4];
        foreach (long tick in moments)
        {
            int lowest = int.MaxValue;
            for (int v = 0; v < 4; v++)
            {
                at[v] = IndexAt(voices[v], tick);
                if (at[v] >= 0) lowest = Math.Min(lowest, voices[v][at[v]].Pitch);
            }
            for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                {
                    if (at[a] < 0 || at[b] < 0) continue;
                    var na = voices[a][at[a]];
                    var nb = voices[b][at[b]];
                    bool aStruck = na.OnTick == tick, bStruck = nb.OnTick == tick;
                    if (!aStruck && !bStruck) continue;
                    int hi = Math.Max(na.Pitch, nb.Pitch), lo = Math.Min(na.Pitch, nb.Pitch);
                    bool dissonant = Clash(na.Pitch, nb.Pitch) || ((hi - lo) % 12 == 5 && lo == lowest);
                    // The one licence: the given line's note struck under a planned note that holds.
                    if (dissonant && !(a == 0 && aStruck && !bStruck && Licensable(given, at[0]))) faults++;
                    if (aStruck && bStruck && at[a] > 0 && at[b] > 0)
                    {
                        var pa = voices[a][at[a] - 1];
                        var pb = voices[b][at[b] - 1];
                        if (pa.OffTick == tick && pb.OffTick == tick && pa.Pitch != na.Pitch && pb.Pitch != nb.Pitch)
                        {
                            int before = Perfect(pa.Pitch, pb.Pitch);
                            if (before != 0 && before == Perfect(na.Pitch, nb.Pitch)) faults++;
                        }
                    }
                }
        }
        foreach (var v in plan)
            for (int i = 0; i < v.Count; i++)
            {
                long units = v[i].Dur / unit;
                if (v[i].OnTick % unit != 0 || v[i].Dur % unit != 0 || !LengthsAt(v[i].OnTick, unit).Contains((int)units)) faults++;
                bool abuts = i > 0 && v[i - 1].OffTick == v[i].OnTick;
                if (abuts && !LineMoveAllowed(v[i - 1].Pitch, v[i].Pitch)) faults++;
                if (i > 0 && v[i - 1].OffTick > v[i].OnTick) faults++;
                if (unit == C && v[i].OnTick % M != 0 && !(abuts && IsStep(v[i - 1].Pitch, v[i].Pitch))) faults++;
            }
        return faults;
    }

    private static readonly string[] PitchNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "G#", "A", "Bb", "B" };
    private static string NameOf(int pitch) => PitchNames[Pc(pitch)] + (pitch / 12 - 1);

    private static void Write(StringBuilder sb, string title, List<CorpusNote> given, List<CorpusNote>[] plan)
    {
        var (t0, minims) = GridOf(given);
        sb.AppendLine("## " + title);
        sb.AppendLine();
        sb.AppendLine("Each row is a crotchet. A name is a note struck there, \"-\" a note that sounds on, \".\" time left");
        sb.AppendLine("unplanned (in the given line: a rest).");
        sb.AppendLine();
        sb.AppendLine("| bar | top | inner | bottom | given line |");
        sb.AppendLine("|---|---|---|---|---|");
        for (int k = 0; k < minims * 2; k++)
        {
            long tick = t0 + k * C;
            string Cell(List<CorpusNote> v)
            {
                int i = IndexAt(v, tick);
                return i < 0 ? "." : v[i].OnTick == tick ? NameOf(v[i].Pitch) : "-";
            }
            string bar = tick % S == 0 ? (tick / S + 1).ToString() : "";
            sb.AppendLine($"| {bar} | {Cell(plan[0])} | {Cell(plan[1])} | {Cell(plan[2])} | {Cell(given)} |");
        }
        sb.AppendLine();
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand, 2026-11-15, his "tons of repetition of up, down, up, down"
/// and "also measure the gamut of each voice over 16-note stretches". Reads note files
/// written by MelodyLineDumpProbe (MELODY_MEASURE_SETS = "label=path;label=path") and the
/// Palestrina corpus (MELODY_MEASURE_CORPUS a corpus root), and puts the same counts for
/// each beside one another in MELODY_MEASURE_OUT: how a line moves, how often it turns
/// back on itself, the gamut of every 16 notes in a row, and the notes going into a
/// phrase's last note.
/// </summary>
public class MelodyLineMeasureProbe
{
    private sealed record Line(string Group, List<(long On, long Off, int Pitch)> Notes, long Crotchet);

    private sealed class Tally
    {
        public int Pieces, Lines;
        public long Notes;
        public readonly Dictionary<string, long> Length = new(), Motion = new(), IntoLast = new(), LastLength = new(), BeforeLastLength = new();
        public readonly Dictionary<string, long> MotionAt = new(), StepAt = new(), SameAt = new();
        public readonly Dictionary<string, Dictionary<string, long>> Hold = new();
        public long RestTime, SpanTime, Rests;
        public readonly List<int> StretchNotes = new();
        public long TurnPairs, Turns;                 // two moving steps in a row: the second turns back
        public long ReturnTriples, Returns;           // three notes in a row: the third is the first again
        public long ZigNotes3, ZigNotes4, ZigRuns4;   // notes inside up-down runs of 3+ / 4+ moves; runs of 4+
        public long TwoPitchNotes;                    // notes inside A B A B (two pitches only, 4+ notes)
        public readonly List<int> Gamut16 = new(), Distinct16 = new(), WholeGamut = new(), ApproachGamut = new();
        public long Phrases, ApproachSteps, ApproachMoves, ApproachZig, ApproachQuick, ApproachNotes;
        public static void Add(Dictionary<string, long> d, string k) => d[k] = d.GetValueOrDefault(k) + 1;
    }

    [Fact]
    public void Measure()
    {
        string? sets = Environment.GetEnvironmentVariable("MELODY_MEASURE_SETS");
        string? corpus = Environment.GetEnvironmentVariable("MELODY_MEASURE_CORPUS");
        if (string.IsNullOrEmpty(sets) && string.IsNullOrEmpty(corpus)) return;
        string outPath = Environment.GetEnvironmentVariable("MELODY_MEASURE_OUT") ?? "melody-measure.md";

        var columns = new List<(string Label, Dictionary<string, Tally> Groups)>();
        if (!string.IsNullOrEmpty(corpus))
        {
            var groups = new Dictionary<string, Tally>();
            foreach (var mov in MeasuredCorpusByMode.Load(corpus))
            {
                var lines = mov.Voices.Where(v => v.Notes.Count > 0)
                    .Select(v => v.Notes.Select(n => (n.OnTick, n.OffTick, n.Pitch)).ToList()).ToList();
                AddPiece(groups, lines.Select(l => new Line("", l, NoteValue.Tpq)).ToList(), given: -1);
            }
            columns.Add(("Palestrina", groups));
        }
        foreach (string part in (sets ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            string label = part[..eq], path = part[(eq + 1)..];
            var groups = new Dictionary<string, Tally>();
            List<Line>? piece = null; int given = -1; long crotchet = 1;
            void Close() { if (piece is { Count: > 0 }) AddPiece(groups, piece, given); }
            foreach (string raw in File.ReadLines(path))
            {
                string[] f = raw.Split('|');
                if (f[0] == "P") { Close(); piece = new List<Line>(); given = -1; crotchet = long.Parse(f[2]); }
                else if (f[0] == "V" && piece is not null)
                {
                    if (f[1] == "given") given = piece.Count;
                    piece.Add(new Line(f[1], new List<(long, long, int)>(), crotchet));
                }
                else if (f[0] == "N" && piece is { Count: > 0 })
                {
                    long on = long.Parse(f[1]);
                    piece[^1].Notes.Add((on, on + long.Parse(f[2]), int.Parse(f[3])));
                }
            }
            Close();
            columns.Add((label, groups));
        }

        var sb = new StringBuilder();
        string[] order = { "all written voices", "top voice", "inner voices", "bottom voice", "the given line (chant)" };
        foreach (string g in order)
        {
            var cols = columns.Where(c => c.Groups.ContainsKey(g)).Select(c => (c.Label, T: c.Groups[g])).ToList();
            if (cols.Count == 0) continue;
            sb.AppendLine($"## {g}");
            sb.AppendLine();
            sb.AppendLine("| | " + string.Join(" | ", cols.Select(c => c.Label)) + " |");
            sb.AppendLine("|---|" + string.Concat(cols.Select(_ => "---|")));
            void Row(string name, Func<Tally, string> f) => sb.AppendLine($"| {name} | " + string.Join(" | ", cols.Select(c => f(c.T))) + " |");
            string Pct(long a, long b) => b == 0 ? "-" : $"{100.0 * a / b:0.0}%";
            string Share(Dictionary<string, long> d, string k) => Pct(d.GetValueOrDefault(k), d.Values.Sum());
            Row("pieces / lines / notes", t => $"{t.Pieces} / {t.Lines} / {t.Notes:N0}");
            foreach (string k in new[] { "quaver or shorter", "crotchet", "dotted crotchet", "minim", "dotted minim", "semibreve", "longer" })
                Row($"note length: {k}", t => Share(t.Length, k));
            foreach (string k in new[] { "same note again", "step", "third", "larger leap" })
                Row($"move to the next note: {k}", t => Share(t.Motion, k));
            foreach (string place in new[] { "onto the bar start or middle", "onto a weak crotchet" })
                foreach (string left in new[] { "a crotchet or shorter", "a minim", "a longer note" })
                {
                    string ctx = place + ", from " + left;
                    Row($"moves {ctx}: share of all moves / by step / same note", t => $"{Pct(t.MotionAt.GetValueOrDefault(ctx), t.Motion.Values.Sum())} / {Pct(t.StepAt.GetValueOrDefault(ctx), t.MotionAt.GetValueOrDefault(ctx))} / {Pct(t.SameAt.GetValueOrDefault(ctx), t.MotionAt.GetValueOrDefault(ctx))}");
                }
            foreach (string table in cols.SelectMany(c => c.T.Hold.Keys).Distinct().OrderBy(x => x))
                foreach (string key in cols.SelectMany(c => c.T.Hold.TryGetValue(table, out var d) ? d.Keys : Enumerable.Empty<string>()).Distinct().OrderBy(x => x))
                    Row($"{table}: {key}", t => t.Hold.TryGetValue(table, out var d) ? Share(d, key) : "-");
            Row("rests: share of the line's time spent resting (first note to last)", t => Pct(t.RestTime, t.SpanTime));
            Row("rests: rests per 100 notes", t => t.Notes == 0 ? "-" : $"{100.0 * t.Rests / t.Notes:0.0}");
            Row("rests: notes sung between two rests: 10th / median / 90th", t => Deciles(t.StretchNotes));
            Row("of two moves in a row, the second turns back", t => Pct(t.Turns, t.TurnPairs));
            Row("of three notes in a row, the third is the first again (A B A)", t => Pct(t.Returns, t.ReturnTriples));
            Row("notes inside an up-down-up run (3 or more turning moves)", t => Pct(t.ZigNotes3, t.Notes));
            Row("notes inside an up-down-up-down run (4 or more turning moves)", t => Pct(t.ZigNotes4, t.Notes));
            Row("up-down-up-down runs per 100 notes", t => t.Notes == 0 ? "-" : $"{100.0 * t.ZigRuns4 / t.Notes:0.00}");
            Row("notes inside a two-pitch oscillation (A B A B or longer)", t => Pct(t.TwoPitchNotes, t.Notes));
            Row("gamut of 16 notes in a row, semitones: 10th / median / 90th", t => Deciles(t.Gamut16));
            Row("gamut of 16 notes in a row: mean", t => t.Gamut16.Count == 0 ? "-" : $"{t.Gamut16.Average():0.0}");
            Row("different pitches in 16 notes in a row: 10th / median / 90th", t => Deciles(t.Distinct16));
            Row("gamut of the whole line, semitones: 10th / median / 90th", t => Deciles(t.WholeGamut));
            Row("phrase ends counted", t => $"{t.Phrases:N0}");
            foreach (string k in new[] { "step down", "step up", "same note again", "third", "larger leap" })
                Row($"into the phrase's last note: {k}", t => Share(t.IntoLast, k));
            foreach (string k in new[] { "crotchet or shorter", "minim", "semibreve", "longer" })
                Row($"the phrase's last note is a: {k}", t => Share(t.LastLength, k));
            foreach (string k in new[] { "crotchet or shorter", "minim", "semibreve", "longer" })
                Row($"the note before it is a: {k}", t => Share(t.BeforeLastLength, k));
            Row("the four moves before the last note: by step", t => Pct(t.ApproachSteps, t.ApproachMoves));
            Row("the five notes before the last note: crotchets or shorter", t => Pct(t.ApproachQuick, t.ApproachNotes));
            Row("phrase ends reached by an up-down-up-down run", t => Pct(t.ApproachZig, t.Phrases));
            Row("gamut of the last six notes of a phrase: 10th / median / 90th", t => Deciles(t.ApproachGamut));
            sb.AppendLine();
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    private static string Deciles(List<int> values)
    {
        if (values.Count == 0) return "-";
        var s = values.OrderBy(x => x).ToList();
        int At(double p) => s[(int)Math.Min(s.Count - 1, Math.Floor(p * s.Count))];
        return $"{At(0.10)} / {At(0.50)} / {At(0.90)}";
    }

    /// <summary>One piece: each line goes to its group (top, inner, bottom by average pitch
    /// among the lines that are not the given one) and to "all written voices".</summary>
    private static void AddPiece(Dictionary<string, Tally> groups, List<Line> lines, int given)
    {
        Tally Group(string name) { if (!groups.TryGetValue(name, out var t)) groups[name] = t = new Tally(); return t; }
        var written = Enumerable.Range(0, lines.Count).Where(i => i != given && lines[i].Notes.Count >= 2)
            .OrderByDescending(i => lines[i].Notes.Average(n => (double)n.Pitch)).ToList();
        var seen = new HashSet<Tally>();
        void Count(Tally t, Line l) { if (seen.Add(t)) t.Pieces++; t.Lines++; AddLine(t, l); }
        for (int r = 0; r < written.Count; r++)
        {
            var l = lines[written[r]];
            Count(Group("all written voices"), l);
            Count(Group(r == 0 ? "top voice" : r == written.Count - 1 ? "bottom voice" : "inner voices"), l);
        }
        if (given >= 0 && lines[given].Notes.Count >= 2) Count(Group("the given line (chant)"), lines[given]);
    }

    private static void AddLine(Tally t, Line line)
    {
        var n = line.Notes;
        long c = line.Crotchet;
        t.Notes += n.Count;
        foreach (var x in n)
        {
            long len = x.Off - x.On;
            Tally.Add(t.Length, len <= c / 2 ? "quaver or shorter" : len <= c ? "crotchet" : len <= 3 * c / 2 ? "dotted crotchet"
                : len <= 2 * c ? "minim" : len <= 3 * c ? "dotted minim" : len <= 4 * c ? "semibreve" : "longer");
        }
        t.WholeGamut.Add(n.Max(x => x.Pitch) - n.Min(x => x.Pitch));
        // Rests (2026-11-16, his "yes, measure the rests and bring them to his rate"): inside the
        // line, from its first note to its last — the time spent resting, how many rests, how
        // long each is, where in the bar it begins and ends, and how long the voice sings
        // between two rests.
        {
            long bar = 4 * c;
            void R(string table, string key) { string full = "rests: " + table; if (!t.Hold.TryGetValue(full, out var d)) t.Hold[full] = d = new(); Tally.Add(d, key); }
            string Place(long at) { long into = at % bar; return into == 0 ? "the bar's start" : into == 2 * c ? "the bar's middle" : into == c ? "the second crotchet" : into == 3 * c ? "the fourth crotchet" : "off the crotchets"; }
            string Span(long x) => x <= c ? "1 crotchet or less" : x <= 2 * c ? "2 crotchets" : x <= 3 * c ? "3 crotchets" : x <= 4 * c ? "4 crotchets (a bar)"
                : x <= 8 * c ? "over 1 bar to 2 bars" : x <= 16 * c ? "over 2 to 4 bars" : x <= 32 * c ? "over 4 to 8 bars" : "over 8 bars";
            t.SpanTime += n[^1].Off - n[0].On;
            long stretchStart = n[0].On; int stretchNotes = 1;
            for (int i = 1; i < n.Count; i++)
            {
                long gap = n[i].On - n[i - 1].Off;
                if (gap <= 0) { stretchNotes++; continue; }
                t.RestTime += gap; t.Rests++;
                R("length of a rest", Span(gap));
                R("a rest begins on", Place(n[i - 1].Off));
                R("a rest ends (the voice re-enters) on", Place(n[i].On));
                R("the stretch sung before a rest lasts", Span(n[i - 1].Off - stretchStart));
                t.StretchNotes.Add(stretchNotes);
                stretchStart = n[i].On; stretchNotes = 1;
            }
        }
        // Holding over the bar line (2026-11-16, his "a, but measure the corpus first"): at each
        // bar's start inside the line, whether the voice strikes, holds a note struck earlier,
        // or rests; and of the held notes, where they were struck, how long they are, how far
        // they run past the line and how the voice leaves them. The same at the bar's middle.
        {
            long bar = 4 * c, half = 2 * c;
            long first = n[0].On, last = n[^1].Off;
            int k = 0;
            for (long at = (first / half + 1) * half; at < last; at += half)
            {
                while (k < n.Count && n[k].Off <= at) k++;
                string where = at % bar == 0 ? "bar start" : "bar middle";
                void H(string table, string key) { string full = where + ": " + table; if (!t.Hold.TryGetValue(full, out var d)) t.Hold[full] = d = new(); Tally.Add(d, key); }
                if (k >= n.Count || n[k].On > at) { H("the voice", "rests"); continue; }
                if (n[k].On == at) { H("the voice", "strikes a note"); continue; }
                H("the voice", "holds a note struck earlier");
                long len = n[k].Off - n[k].On, before = at - n[k].On, past = n[k].Off - at;
                string Crotchets(long x) => x <= c / 2 ? "a quaver or less" : x <= c ? "1 crotchet" : x <= 2 * c ? "2 crotchets" : x <= 3 * c ? "3 crotchets" : x <= 4 * c ? "4 crotchets" : "more than 4 crotchets";
                H("the held note was struck before the line by", Crotchets(before));
                H("the held note runs past the line by", Crotchets(past));
                H("the held note's whole length", Crotchets(len));
                string leaves = k + 1 >= n.Count || n[k + 1].On != n[k].Off ? "a rest follows"
                    : n[k].Pitch - n[k + 1].Pitch is 1 or 2 ? "step down" : n[k + 1].Pitch - n[k].Pitch is 1 or 2 ? "step up"
                    : n[k + 1].Pitch == n[k].Pitch ? "same note again" : "third or leap";
                H("the held note is left by", leaves);
            }
        }
        for (int i = 0; i + 16 <= n.Count; i++)
        {
            int lo = int.MaxValue, hi = int.MinValue;
            var distinct = new HashSet<int>();
            for (int k = i; k < i + 16; k++) { lo = Math.Min(lo, n[k].Pitch); hi = Math.Max(hi, n[k].Pitch); distinct.Add(n[k].Pitch); }
            t.Gamut16.Add(hi - lo);
            t.Distinct16.Add(distinct.Count);
        }

        // Moves between notes that follow one another with no rest between; a rest breaks the chain.
        var move = new int?[n.Count];   // move[i] = n[i] - n[i-1] when they abut
        for (int i = 1; i < n.Count; i++)
        {
            if (n[i - 1].Off != n[i].On) continue;
            int d = n[i].Pitch - n[i - 1].Pitch;
            move[i] = d;
            int a = Math.Abs(d);
            Tally.Add(t.Motion, a == 0 ? "same note again" : a <= 2 ? "step" : a <= 4 ? "third" : "larger leap");
            {
                // By place and the length of the note left (2026-11-16, where the step share is lost).
                long into = n[i].On % (4 * c), from = n[i - 1].Off - n[i - 1].On;
                string place = into % (2 * c) == 0 ? "onto the bar start or middle" : into % c == 0 ? "onto a weak crotchet" : "off the crotchets";
                string left = from <= c ? "a crotchet or shorter" : from <= 2 * c ? "a minim" : "a longer note";
                string ctx = place + ", from " + left;
                t.MotionAt[ctx] = t.MotionAt.GetValueOrDefault(ctx) + 1;
                if (a is 1 or 2) t.StepAt[ctx] = t.StepAt.GetValueOrDefault(ctx) + 1;
                if (a == 0) t.SameAt[ctx] = t.SameAt.GetValueOrDefault(ctx) + 1;
            }
        }
        for (int i = 2; i < n.Count; i++)
        {
            if (move[i] is not int d2 || move[i - 1] is not int d1) continue;
            t.ReturnTriples++;
            if (d1 != 0 && n[i].Pitch == n[i - 2].Pitch) t.Returns++;
            if (d1 == 0 || d2 == 0) continue;
            t.TurnPairs++;
            if (Math.Sign(d1) != Math.Sign(d2)) t.Turns++;
        }
        // Up-down runs: the longest stretches of moves each of which turns back on the one before.
        int start = -1;   // index of the first move of the current run
        void EndRun(int lastMove)
        {
            if (start < 0) return;
            int moves = lastMove - start + 1;
            if (moves >= 3) t.ZigNotes3 += moves + 1;
            if (moves >= 4) { t.ZigNotes4 += moves + 1; t.ZigRuns4++; }
            start = -1;
        }
        for (int i = 1; i < n.Count; i++)
        {
            bool moving = move[i] is int d && d != 0;
            bool turns = moving && start >= 0 && move[i - 1] is int p && p != 0 && Math.Sign(p) != Math.Sign(move[i]!.Value);
            if (turns) continue;
            EndRun(i - 1);
            if (moving) start = i;
        }
        EndRun(n.Count - 1);
        // Two-pitch oscillation: A B A B ..., four notes or more.
        for (int i = 0; i < n.Count;)
        {
            int j = i + 1;
            while (j < n.Count && move[j] is int d && d != 0 && (j < i + 2 || n[j].Pitch == n[j - 2].Pitch)) j++;
            int count = j - i;
            if (count >= 4) { t.TwoPitchNotes += count; i = j; } else i++;
        }

        // Phrase ends: a note followed by a rest of a minim or more, or the line's last note,
        // with at least five notes before it in an unbroken chain.
        for (int i = 5; i < n.Count; i++)
        {
            bool ends = i == n.Count - 1 || n[i + 1].On - n[i].Off >= 2 * c;
            if (!ends) continue;
            bool chain = true;
            for (int k = i - 4; k <= i; k++) if (move[k] is null) chain = false;
            if (!chain) continue;
            t.Phrases++;
            int into = move[i]!.Value;
            Tally.Add(t.IntoLast, into == 0 ? "same note again" : into is -1 or -2 ? "step down" : into is 1 or 2 ? "step up"
                : Math.Abs(into) <= 4 ? "third" : "larger leap");
            string Len(long len) => len <= c ? "crotchet or shorter" : len <= 2 * c ? "minim" : len <= 4 * c ? "semibreve" : "longer";
            Tally.Add(t.LastLength, Len(n[i].Off - n[i].On));
            Tally.Add(t.BeforeLastLength, Len(n[i - 1].Off - n[i - 1].On));
            bool zig = true;
            for (int k = i - 4; k < i; k++)
            {
                t.ApproachMoves++;
                if (Math.Abs(move[k]!.Value) is 1 or 2) t.ApproachSteps++;
            }
            for (int k = i - 3; k <= i; k++)
            {
                int d1 = move[k - 1]!.Value, d2 = move[k]!.Value;
                if (d1 == 0 || d2 == 0 || Math.Sign(d1) == Math.Sign(d2)) zig = false;
            }
            if (zig) t.ApproachZig++;
            int lo = int.MaxValue, hi = int.MinValue;
            for (int k = i - 5; k <= i; k++) { lo = Math.Min(lo, n[k].Pitch); hi = Math.Max(hi, n[k].Pitch); }
            t.ApproachGamut.Add(hi - lo);
            for (int k = i - 5; k < i; k++)
            {
                t.ApproachNotes++;
                if (n[k].Off - n[k].On <= c) t.ApproachQuick++;
            }
        }
    }
}

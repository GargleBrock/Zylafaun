using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand, 2026-11-19, his "Top range test seed 4, measure 77 to 78: I
/// think it's the combination of the parallel fourths in the two upper voices and the
/// unpleasant inversion of the seventh chord. How often does that combination come up?"
/// Counts, in Palestrina (PF_NINTH_CORPUS) and in note files of the test program
/// (PF_NINTH_SETS = "label=path;label=path"): two voices above the lowest sounding note
/// arriving together a perfect fourth apart from a perfect fourth apart (parallel fourths);
/// a voice striking a semitone, minor ninth or wider octave of it above the lowest sounding
/// note; and the two together. Written to PF_NINTH_OUT.
/// </summary>
public class ParallelFourthNinthProbe
{
    private sealed class Tally
    {
        public long Notes, Pieces;
        public long Fourths, FourthsOverHeld;
        public long Semi, SemiHeld;
        public long ComboTopHeld, ComboEitherHeld, ComboTopAny, ComboEitherAny;
        public readonly List<string> Examples = new(), Examples2 = new();
        public readonly SortedDictionary<string, SortedDictionary<string, long>> Tables = new(StringComparer.Ordinal);
        public void Add2(string kind, string table, string key)
        {
            Add(kind + ": " + table, key);
            Add("G all six intervals: " + table, key);
        }
        public void Add(string table, string key)
        {
            if (!Tables.TryGetValue(table, out var d)) Tables[table] = d = new(StringComparer.Ordinal);
            d[key] = d.GetValueOrDefault(key) + 1;
        }
    }

    private static readonly string[] Names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
    private static string Name(int p) => Names[p % 12] + (p / 12 - 1);

    [Fact]
    public void Measure()
    {
        string? sets = Environment.GetEnvironmentVariable("PF_NINTH_SETS");
        string? corpus = Environment.GetEnvironmentVariable("PF_NINTH_CORPUS");
        if (string.IsNullOrEmpty(sets) && string.IsNullOrEmpty(corpus)) return;
        string outPath = Environment.GetEnvironmentVariable("PF_NINTH_OUT") ?? "pf-ninth.md";

        var columns = new List<(string Label, Tally T)>();
        if (!string.IsNullOrEmpty(corpus))
        {
            var all = new Tally(); var four = new Tally();
            foreach (var mov in MeasuredCorpusByMode.Load(corpus))
            {
                var lines = mov.Voices.Where(v => v.Notes.Count > 0)
                    .Select(v => v.Notes.Select(n => ((long)n.OnTick, (long)n.OffTick, (int)n.Pitch)).ToList()).ToList();
                AddPiece(all, mov.RelPath, lines, NoteValue.Tpq);
                if (lines.Count == 4) AddPiece(four, mov.RelPath, lines, NoteValue.Tpq);
            }
            columns.Add(("Palestrina, all movements", all));
            columns.Add(("Palestrina, four voices", four));
        }
        foreach (string part in (sets ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            var t = new Tally();
            List<List<(long, long, int)>>? piece = null; long crotchet = 1; string title = "";
            var given = new List<bool>();
            void Close() { if (piece is { Count: > 0 }) { _given = given; AddPiece(t, title, piece, crotchet); _given = null; } }
            foreach (string raw in File.ReadLines(part[(eq + 1)..]))
            {
                string[] f = raw.Split('|');
                if (f[0] == "P") { Close(); piece = new(); given = new List<bool>(); title = f[1]; crotchet = long.Parse(f[2]); }
                else if (f[0] == "V" && piece is not null) { piece.Add(new List<(long, long, int)>()); given.Add(f.Length > 1 && f[1] == "given"); }
                else if (f[0] == "N" && piece is { Count: > 0 })
                {
                    long on = long.Parse(f[1]);
                    piece[^1].Add((on, on + long.Parse(f[2]), int.Parse(f[3])));
                }
            }
            Close();
            columns.Add((part[..eq], t));
        }

        var sb = new StringBuilder();
        sb.AppendLine("## parallel fourths in two upper voices arriving on a semitone or minor ninth over the lowest voice");
        sb.AppendLine();
        sb.AppendLine("| | " + string.Join(" | ", columns.Select(c => c.Label)) + " |");
        sb.AppendLine("|---|" + string.Concat(columns.Select(_ => "---|")));
        void Row(string name, Func<Tally, long> f) => sb.AppendLine($"| {name} | "
            + string.Join(" | ", columns.Select(c => $"{f(c.T):N0} ({1000.0 * f(c.T) / Math.Max(1, c.T.Notes):0.000} per 1,000 notes)")) + " |");
        sb.AppendLine("| pieces / notes | " + string.Join(" | ", columns.Select(c => $"{c.T.Pieces:N0} / {c.T.Notes:N0}")) + " |");
        Row("parallel fourths between two voices above the lowest note", t => t.Fourths);
        Row("the same, the lowest note held over the arrival", t => t.FourthsOverHeld);
        Row("a voice strikes a semitone or minor ninth above the lowest note", t => t.Semi);
        Row("the same, the lowest note held", t => t.SemiHeld);
        Row("BOTH: the top of the parallel fourths is that striker, the lowest note held (his case)", t => t.ComboTopHeld);
        Row("BOTH: either note of the parallel fourths is that striker, the lowest note held", t => t.ComboEitherHeld);
        Row("BOTH: the top of the parallel fourths is that striker, lowest note held or struck", t => t.ComboTopAny);
        Row("BOTH: either note, lowest note held or struck", t => t.ComboEitherAny);
        sb.AppendLine();
        foreach (var c in columns.Where(c => c.T.Examples.Count > 0))
        {
            sb.AppendLine($"## {c.Label}: the places (either note, lowest held or struck)");
            sb.AppendLine();
            foreach (string e in c.T.Examples.Take(80)) sb.AppendLine("- " + e);
            sb.AppendLine();
        }
        sb.AppendLine("## a voice strikes a semitone or minor ninth above the HELD lowest note: where, how long, what follows");
        sb.AppendLine();
        sb.AppendLine("Each cell: share of that column's strikes in the table (count); the last figure is per 1,000 notes.");
        sb.AppendLine();
        foreach (string table in columns.SelectMany(c => c.T.Tables.Keys).Distinct().OrderBy(k => k, StringComparer.Ordinal))
        {
            sb.AppendLine($"### {table}");
            sb.AppendLine();
            sb.AppendLine("| | " + string.Join(" | ", columns.Select(c => c.Label)) + " |");
            sb.AppendLine("|---|" + string.Concat(columns.Select(_ => "---|")));
            foreach (string key in columns.SelectMany(c => c.T.Tables.GetValueOrDefault(table)?.Keys ?? Enumerable.Empty<string>()).Distinct().OrderBy(k => k, StringComparer.Ordinal))
                sb.AppendLine($"| {key} | " + string.Join(" | ", columns.Select(c =>
                {
                    var d = c.T.Tables.GetValueOrDefault(table);
                    long n = d?.GetValueOrDefault(key) ?? 0, sum = d?.Values.Sum() ?? 0;
                    return sum == 0 ? "-" : $"{100.0 * n / sum:0.0}% ({n:N0}); {1000.0 * n / Math.Max(1, c.T.Notes):0.000}";
                })) + " |");
            sb.AppendLine();
        }
        foreach (var c in columns.Where(c => c.T.Examples2.Count > 0))
        {
            sb.AppendLine($"## {c.Label}: on the bar's start or middle, a crotchet or shorter, gone before the low note moves");
            sb.AppendLine();
            foreach (string e in c.T.Examples2.Take(40)) sb.AppendLine("- " + e);
            sb.AppendLine();
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    private static List<bool>? _given;

    private static void AddPiece(Tally t, string title, List<List<(long On, long Off, int Pitch)>> lines, long crotchet)
    {
        t.Pieces++;
        t.Notes += lines.Sum(l => l.Count);
        // Every arrival: a note struck at the moment the voice's previous note ends, on another pitch.
        var arrivals = new Dictionary<long, List<(int Voice, int Pitch, int Prev)>>();
        var strikes = new SortedSet<long>();
        for (int v = 0; v < lines.Count; v++)
            for (int i = 0; i < lines[v].Count; i++)
            {
                var n = lines[v][i];
                strikes.Add(n.On);
                if (i == 0 || lines[v][i - 1].Off != n.On || lines[v][i - 1].Pitch == n.Pitch) continue;
                if (!arrivals.TryGetValue(n.On, out var list)) arrivals[n.On] = list = new();
                list.Add((v, n.Pitch, lines[v][i - 1].Pitch));
            }
        // 2026-11-19, his "yes, measure it": where the lowest sounding voice holds its
        // note over the bar's start (and, apart, the bar's middle), what each other
        // voice does there, and what a voice that strikes lands on.
        {
            long minimLen = 2 * crotchet, endAll = lines.Max(l => l.Count > 0 ? l[^1].Off : 0);
            var ix = new int[lines.Count];
            for (long time = minimLen; time < endAll; time += minimLen)
            {
                string where = time % (4 * crotchet) == 0 ? "H lowest voice holds over the bar's start" : "I lowest voice holds over the bar's middle";
                int low = int.MaxValue, lowV = -1;
                for (int v = 0; v < lines.Count; v++)
                {
                    while (ix[v] < lines[v].Count && lines[v][ix[v]].Off <= time) ix[v]++;
                    if (ix[v] < lines[v].Count && lines[v][ix[v]].On <= time && lines[v][ix[v]].Pitch < low) { low = lines[v][ix[v]].Pitch; lowV = v; }
                }
                if (lowV < 0 || lines[lowV][ix[lowV]].On >= time) continue;
                bool anyDissonant = false, anyStrike = false;
                for (int v = 0; v < lines.Count; v++)
                {
                    if (v == lowV) continue;
                    if (ix[v] >= lines[v].Count || lines[v][ix[v]].On > time) { t.Add(where + ": each other voice", "5 rests"); continue; }
                    var n = lines[v][ix[v]];
                    bool dissonant = ((n.Pitch - low) % 12) is 1 or 2 or 5 or 6 or 10 or 11;
                    if (n.On < time) { t.Add(where + ": each other voice", dissonant ? "4 holds its note, dissonant with the lowest" : "3 holds its note, consonant with the lowest"); continue; }
                    anyStrike = true; if (dissonant) anyDissonant = true;
                    int? from = ix[v] > 0 && lines[v][ix[v] - 1].Off == time ? lines[v][ix[v] - 1].Pitch : null;
                    string move = from is not int f ? "6 after a rest" : n.Pitch == f ? "5 repeats its note"
                        : n.Pitch - f is 1 or 2 ? "1 steps up" : f - n.Pitch is 1 or 2 ? "2 steps down" : n.Pitch > f ? "3 leaps up" : "4 leaps down";
                    t.Add(where + ": each other voice", dissonant ? "2 strikes a dissonance over the lowest" : "1 strikes a consonance over the lowest");
                    t.Add(where + ": a voice that strikes, how it comes", move);
                    t.Add(where + ": a voice that strikes, how it comes and what it lands on", move + (dissonant ? ", dissonance" : ", consonance"));
                    t.Add(where + ": dissonant share by how it comes, " + move[2..], dissonant ? "dissonance" : "consonance");
                }
                t.Add(where + ": such places", !anyStrike ? "3 no other voice strikes" : anyDissonant ? "1 a dissonance is struck" : "2 only consonances are struck");
            }
        }
        // 2026-11-19 (what to do next): the suspensions by WHICH voice is held. At each
        // bar's start, every voice that holds its note over it; whether that note then
        // steps down; whether another voice strikes a dissonance against it there; and
        // whether the held voice is the lowest sounding or stands above the struck note.
        {
            long bar = 4 * crotchet, endAll = lines.Max(l => l.Count > 0 ? l[^1].Off : 0);
            var ix = new int[lines.Count];
            for (long time = bar; time < endAll; time += bar)
            {
                int low = int.MaxValue;
                for (int v = 0; v < lines.Count; v++)
                {
                    while (ix[v] < lines[v].Count && lines[v][ix[v]].Off <= time) ix[v]++;
                    if (ix[v] < lines[v].Count && lines[v][ix[v]].On <= time && lines[v][ix[v]].Pitch < low) low = lines[v][ix[v]].Pitch;
                }
                if (low == int.MaxValue) continue;
                t.Add("J bar starts", "all bar starts with a voice sounding");
                for (int v = 0; v < lines.Count; v++)
                {
                    if (ix[v] >= lines[v].Count || lines[v][ix[v]].On >= time) continue;
                    var held = lines[v][ix[v]];
                    bool isLowest = held.Pitch == low;
                    bool stepsDown = ix[v] + 1 < lines[v].Count && lines[v][ix[v] + 1].On == held.Off && held.Pitch - lines[v][ix[v] + 1].Pitch is 1 or 2;
                    string who = isLowest ? "the lowest voice" : "an upper voice";
                    t.Add("J a note held over the bar's start", who + (stepsDown ? ", then steps down" : ", then does something else"));
                    bool struckAgainst = false, struckBelow = false;
                    for (int s = 0; s < lines.Count; s++)
                    {
                        if (s == v || ix[s] >= lines[s].Count || lines[s][ix[s]].On != time) continue;
                        int sp = lines[s][ix[s]].Pitch, d = Math.Abs(sp - held.Pitch) % 12;
                        bool dissonant = d is 1 or 2 or 6 or 10 or 11 || (d == 5 && Math.Min(sp, held.Pitch) == low);
                        if (!dissonant) continue;
                        struckAgainst = true; if (sp < held.Pitch) struckBelow = true;
                    }
                    if (!struckAgainst) continue;
                    t.Add("J a held note struck dissonant on the bar's start", who + (stepsDown ? ", then steps down (a suspension)" : ", then does something else"));
                    if (stepsDown)
                        t.Add("J suspensions on the bar's start, by the held voice", isLowest ? "1 the lowest voice is held, struck from above"
                            : struckBelow ? "2 an upper voice is held, struck from below" : "3 an upper voice is held, struck only from above");
                }
            }
        }
        var at = new int[lines.Count];
        foreach (long time in strikes)
        {
            int lowest = int.MaxValue; bool lowestHeld = false;
            var struck = new List<int>();
            for (int v = 0; v < lines.Count; v++)
            {
                while (at[v] < lines[v].Count && lines[v][at[v]].Off <= time) at[v]++;
                if (at[v] >= lines[v].Count || lines[v][at[v]].On > time) continue;
                var n = lines[v][at[v]];
                if (n.On == time) struck.Add(n.Pitch);
                if (n.Pitch < lowest) { lowest = n.Pitch; lowestHeld = n.On < time; }
                else if (n.Pitch == lowest && n.On < time) lowestHeld = true;
            }
            if (lowest == int.MaxValue) continue;
            foreach (int s in struck)
                if (s > lowest && (s - lowest) % 12 == 1) { t.Semi++; if (lowestHeld) t.SemiHeld++; }
            if (lowestHeld)
            {
                // The held lowest note (the one struck earliest, if two voices hold it).
                int hv = -1;
                for (int v = 0; v < lines.Count; v++)
                    if (at[v] < lines[v].Count && lines[v][at[v]].On < time && lines[v][at[v]].Pitch == lowest
                        && (hv < 0 || lines[v][at[v]].On < lines[hv][at[hv]].On)) hv = v;
                var held = lines[hv][at[hv]];
                int heldNext = at[hv] + 1 < lines[hv].Count && lines[hv][at[hv] + 1].On == held.Off ? lines[hv][at[hv] + 1].Pitch - held.Pitch : int.MinValue;
                for (int v = 0; v < lines.Count; v++)
                {
                    if (at[v] >= lines[v].Count) continue;
                    var n = lines[v][at[v]];
                    if (n.On != time || n.Pitch <= lowest) continue;
                    string? kind = ((n.Pitch - lowest) % 12) switch { 1 => "A semitone", 2 => "B whole tone", 5 => "C fourth", 6 => "D tritone", 10 => "E minor seventh", 11 => "F major seventh", _ => null };
                    if (kind is null) continue;
                    long len = n.Off - n.On, inBar = time % (4 * crotchet);
                    string place = inBar == 0 ? "1 the bar's start" : inBar == 2 * crotchet ? "2 the bar's middle"
                        : inBar % crotchet == 0 ? "3 the second or fourth crotchet" : "4 between crotchets";
                    string length = len < crotchet ? "1 shorter than a crotchet" : len == crotchet ? "2 a crotchet"
                        : len <= 2 * crotchet ? "3 up to a minim" : "4 longer than a minim";
                    int next = at[v] + 1 < lines[v].Count && lines[v][at[v] + 1].On == n.Off ? lines[v][at[v] + 1].Pitch - n.Pitch : int.MinValue;
                    string move = next == int.MinValue ? "5 a rest or the end" : next == 0 ? "4 repeats"
                        : next is -1 or -2 ? "1 steps down" : next is 1 or 2 ? "2 steps up" : "3 leaps";
                    string first = n.Off < held.Off ? "1 the struck note leaves while the low note still holds"
                        : n.Off == held.Off ? "2 both move together" : "3 the low note moves first";
                    string low = heldNext is -1 or -2 ? "1 steps down" : heldNext is 1 or 2 ? "2 steps up"
                        : heldNext == int.MinValue ? "4 a rest or the end" : "3 leaps or repeats";
                    string heldFor = time - held.On < crotchet ? "1 less than a crotchet" : time - held.On < 2 * crotchet ? "2 a crotchet to a minim"
                        : "3 a minim or more";
                    bool strong = inBar % (2 * crotchet) == 0;
                    t.Add2(kind, "place", place); t.Add2(kind, "length", length); t.Add2(kind, "place and length", place[2..] + ", " + length[2..]);
                    t.Add2(kind, "struck note then", move); t.Add2(kind, "who moves first", first); t.Add2(kind, "low note then", low);
                    t.Add2(kind, "low note already held for", heldFor);
                    if (strong)
                    {
                        t.Add2(kind, "on the bar's start or middle: length", length); t.Add2(kind, "on the bar's start or middle: struck note then", move);
                        t.Add2(kind, "on the bar's start or middle: who moves first", first); t.Add2(kind, "on the bar's start or middle: low note then", low);
                        // Ruling C153 (2026-11-22): the same notes by place, length, how the
                        // struck note was reached and how it is left, so a grammar rule for
                        // them is shaped on what Palestrina writes.
                        int entry = at[v] > 0 && lines[v][at[v] - 1].Off == n.On ? n.Pitch - lines[v][at[v] - 1].Pitch : int.MinValue;
                        string reached = entry == int.MinValue ? "after a rest" : entry == 0 ? "repeated" : entry is -1 or -2 ? "by step down"
                            : entry is 1 or 2 ? "by step up" : "by leap";
                        t.Add2(kind, "on the bar's start or middle: place, length, reached, left",
                            place[2..] + ", " + length[2..] + ": reached " + reached + ", then " + move[2..]);
                        t.Add2(kind, "on the bar's start or middle: place and length, then", place[2..] + ", " + length[2..] + ": then " + move[2..]);
                        if (_given is not null && move[0] != (char)49)
                            t.Add2(kind, "on the bar's start or middle, not left by the step down: who", (_given[v] ? "the given melody strikes" : "a written voice strikes") + ", " + (_given[hv] ? "the given melody holds" : "a written voice holds") + ", then the struck note " + move[2..]);
                        if (kind[0] == (char)65 && len <= crotchet && n.Off < held.Off)
                        {
                            t.Add("his case", "on the bar's start or middle, a crotchet or shorter, gone before the low note moves");
                            if (title.Length > 0 && !title.Contains(".krn") && !title.Contains(".mid"))
                                t.Examples2.Add($"{title}: bar {time / (4 * crotchet) + 1}, crotchet {inBar / crotchet + 1}: {Name(n.Pitch)} over {Name(lowest)}");
                            else t.Examples2.Add($"{title}: bar {time / (4 * crotchet) + 1}, crotchet {inBar / crotchet + 1}: {Name(n.Pitch)} over {Name(lowest)}, then {move[2..]}");
                        }
                    }
                }
            }
            if (!arrivals.TryGetValue(time, out var arr)) continue;
            bool top = false, either = false; string shown = "";
            for (int a = 0; a < arr.Count; a++)
                for (int b = 0; b < arr.Count; b++)
                {
                    var hi = arr[a]; var lo = arr[b];
                    if (hi.Pitch <= lo.Pitch || lo.Pitch <= lowest) continue;
                    if ((hi.Pitch - lo.Pitch) % 12 != 5 || hi.Prev - lo.Prev != hi.Pitch - lo.Pitch) continue;
                    t.Fourths++; if (lowestHeld) t.FourthsOverHeld++;
                    bool hiSemi = (hi.Pitch - lowest) % 12 == 1, loSemi = (lo.Pitch - lowest) % 12 == 1;
                    if (hiSemi) top = true;
                    if (hiSemi || loSemi)
                    {
                        either = true;
                        shown = $"{Name(lo.Prev)}-{Name(hi.Prev)} to {Name(lo.Pitch)}-{Name(hi.Pitch)} over {Name(lowest)} {(lowestHeld ? "held" : "struck")}";
                    }
                }
            if (top) { t.ComboTopAny++; if (lowestHeld) t.ComboTopHeld++; }
            if (either)
            {
                t.ComboEitherAny++; if (lowestHeld) t.ComboEitherHeld++;
                t.Examples.Add($"{title}: bar {time / (4 * crotchet) + 1}, crotchet {time % (4 * crotchet) / crotchet + 1}: {shown}");
            }
        }
    }
}

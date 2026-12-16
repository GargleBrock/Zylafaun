using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand, 2026-11-18, his listening to the "Rests test 2026-11-17"
/// pieces: "the amount of time the effective soprano (whichever voice is singing the
/// highest line) spends on a single note" and "many repetitions of the figure shorter G to
/// longer A". The effective soprano is the highest pitch sounding at each moment, over
/// every line of the piece, the given one included. Reads the note files written by the
/// test program (EFFECTIVE_SOPRANO_SETS = "label=path;label=path") and the Palestrina
/// corpus (EFFECTIVE_SOPRANO_CORPUS a corpus root) and writes the same counts for each
/// beside one another to EFFECTIVE_SOPRANO_OUT.
/// </summary>
public class EffectiveSopranoProbe
{
    private sealed record Seg(long On, long Off, int Pitch, int Voice);

    private sealed class Tally
    {
        public int Pieces;
        public readonly List<double> TopShare = new(), TopTwoShare = new(), WindowShare = new(), FigurePer100 = new(), SamePairPer100 = new();
        public readonly List<int> SamePairCount = new(), WindowDistinct = new();
        public long Notes, RisingShortLong, Rising, Moves;
        public readonly Dictionary<string, long> Holder = new();
        public long HolderTime;
        // The highest voice = the line with the highest average pitch; the second = the next.
        public long Sounding, HighestOnTop, SecondOnTop, LowerOnTop, HighestRests, HighestBelow, HighestShares;
        public long BothSound, SecondAbove, SameNote;
        public readonly List<double> PieceNotHighest = new(), AverageGap = new(), TopGap = new(), LowGap = new();
        public readonly List<string> PieceLines = new();
    }

    private static readonly string[] Names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
    private static string Name(int p) => Names[p % 12] + (p / 12 - 1);

    [Fact]
    public void Measure()
    {
        string? sets = Environment.GetEnvironmentVariable("EFFECTIVE_SOPRANO_SETS");
        string? corpus = Environment.GetEnvironmentVariable("EFFECTIVE_SOPRANO_CORPUS");
        if (string.IsNullOrEmpty(sets) && string.IsNullOrEmpty(corpus)) return;
        string outPath = Environment.GetEnvironmentVariable("EFFECTIVE_SOPRANO_OUT") ?? "effective-soprano.md";

        var columns = new List<(string Label, Tally T)>();
        if (!string.IsNullOrEmpty(corpus))
        {
            var t = new Tally(); var four = new Tally();
            foreach (var mov in CorpusLoader.LoadAll(corpus))
            {
                var lines = mov.Voices.Where(v => v.Notes.Count > 0)
                    .Select((v, i) => ($"voice {i}", v.Notes.Select(n => ((long)n.OnTick, (long)n.OffTick, (int)n.Pitch)).ToList())).ToList();
                AddPiece(t, "", lines, NoteValue.Tpq, perPiece: false);
                if (lines.Count == 4) AddPiece(four, "", lines, NoteValue.Tpq, perPiece: false);
            }
            columns.Add(("Palestrina", t));
            columns.Add(("Palestrina, four voices", four));
        }
        foreach (string part in (sets ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            string label = part[..eq], path = part[(eq + 1)..];
            var t = new Tally();
            List<(string, List<(long, long, int)>)>? piece = null; long crotchet = 1; string title = "";
            void Close() { if (piece is { Count: > 0 }) AddPiece(t, title, piece, crotchet, perPiece: true); }
            foreach (string raw in File.ReadLines(path))
            {
                string[] f = raw.Split('|');
                if (f[0] == "P") { Close(); piece = new(); title = f[1]; crotchet = long.Parse(f[2]); }
                else if (f[0] == "V" && piece is not null) piece.Add((f.Length > 2 ? f[2] : f[1], new List<(long, long, int)>()));
                else if (f[0] == "N" && piece is { Count: > 0 })
                {
                    long on = long.Parse(f[1]);
                    piece[^1].Item2.Add((on, on + long.Parse(f[2]), int.Parse(f[3])));
                }
            }
            Close();
            columns.Add((label, t));
        }

        var sb = new StringBuilder();
        sb.AppendLine("## the effective soprano (the highest pitch sounding at each moment)");
        sb.AppendLine();
        sb.AppendLine("| | " + string.Join(" | ", columns.Select(c => c.Label)) + " |");
        sb.AppendLine("|---|" + string.Concat(columns.Select(_ => "---|")));
        void Row(string name, Func<Tally, string> f) => sb.AppendLine($"| {name} | " + string.Join(" | ", columns.Select(c => f(c.T))) + " |");
        Row("pieces / notes of the top line", t => $"{t.Pieces} / {t.Notes:N0}");
        Row("whole piece: share of the time on its most-sung pitch: 10th / median / 90th / mean", t => Spread(t.TopShare));
        Row("whole piece: share of the time on its two most-sung pitches: 10th / median / 90th / mean", t => Spread(t.TopTwoShare));
        Row("any 8 bars: share of the time on the most-sung pitch: 10th / median / 90th / mean", t => Spread(t.WindowShare));
        Row("any 8 bars: different pitches in the top line: 10th / median / 90th / mean", t => Spread(t.WindowDistinct.Select(x => (double)x).ToList(), "0.0", ""));
        Row("the highest voice (by average pitch) sings the top line", t => Pct(t.HighestOnTop, t.Sounding));
        Row("another voice sings the top line", t => Pct(t.Sounding - t.HighestOnTop, t.Sounding));
        Row("... because the highest voice rests", t => Pct(t.HighestRests, t.Sounding));
        Row("... because the highest voice sings below it", t => Pct(t.HighestBelow, t.Sounding));
        Row("... and it is the second-highest voice", t => Pct(t.SecondOnTop, t.Sounding));
        Row("... and it is a still lower voice", t => Pct(t.LowerOnTop, t.Sounding));
        Row("by piece: another voice sings the top line: 10th / median / 90th / mean", t => Spread(t.PieceNotHighest));
        Row("while the two highest voices both sing: the second is above the highest", t => Pct(t.SecondAbove, t.BothSound));
        Row("while the two highest voices both sing: they sing the same note", t => Pct(t.SameNote, t.BothSound));
        Row("highest voice above the second, semitones: average pitch: 10th / median / 90th / mean", t => Spread(t.AverageGap, "0.0", ""));
        Row("highest voice above the second, semitones: highest note: 10th / median / 90th / mean", t => Spread(t.TopGap, "0.0", ""));
        Row("highest voice above the second, semitones: lowest note: 10th / median / 90th / mean", t => Spread(t.LowGap, "0.0", ""));
        Row("moves of the top line that are a step up", t => Pct(t.Rising, t.Moves));
        Row("moves that are a step up from a shorter note to a longer one", t => Pct(t.RisingShortLong, t.Moves));
        Row("step up, shorter to longer, per 100 notes of the top line: 10th / median / 90th / mean", t => Spread(t.FigurePer100, "0.0", ""));
        Row("the same such figure on the same two pitches, most repeated in a piece: times: 10th / median / 90th / mean", t => Spread(t.SamePairCount.Select(x => (double)x).ToList(), "0.0", ""));
        Row("the same, per 100 notes of the top line: 10th / median / 90th / mean", t => Spread(t.SamePairPer100, "0.0", ""));
        sb.AppendLine();
        foreach (var c in columns.Where(c => c.T.PieceLines.Count > 0))
        {
            sb.AppendLine($"## {c.Label}: who sings the top, and each piece");
            sb.AppendLine();
            foreach (var kv in c.T.Holder.OrderByDescending(k => k.Value))
                sb.AppendLine($"- {kv.Key}: {100.0 * kv.Value / c.T.HolderTime:0.0}% of the time");
            sb.AppendLine();
            foreach (string l in c.T.PieceLines) sb.AppendLine("- " + l);
            sb.AppendLine();
        }
        // The highest voice's highest and lowest notes above the second's, pair by pair (for a draw).
        foreach (var c in columns.Where(c => c.Label.StartsWith("Palestrina")))
        {
            sb.AppendLine($"## {c.Label}: (highest note gap, lowest note gap) x pieces");
            sb.AppendLine();
            sb.AppendLine(string.Join(" ", c.T.TopGap.Zip(c.T.LowGap, (a, b) => ((int)a, (int)b)).GroupBy(p => p)
                .OrderByDescending(g => g.Count()).Select(g => $"({g.Key.Item1},{g.Key.Item2})x{g.Count()}")));
            sb.AppendLine();
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    private static string Pct(long a, long b) => b == 0 ? "-" : $"{100.0 * a / b:0.0}%";

    private static string Spread(List<double> v, string fmt = "0.0", string unit = "%")
    {
        if (v.Count == 0) return "-";
        var s = v.OrderBy(x => x).ToList();
        double At(double p) => s[(int)Math.Min(s.Count - 1, Math.Floor(p * s.Count))];
        return $"{At(0.10).ToString(fmt)}{unit} / {At(0.50).ToString(fmt)}{unit} / {At(0.90).ToString(fmt)}{unit} / {s.Average().ToString(fmt)}{unit}";
    }

    private static void AddPiece(Tally t, string title, List<(string Name, List<(long On, long Off, int Pitch)> Notes)> lines, long crotchet, bool perPiece)
    {
        // The highest sounding pitch between every two neighbouring note starts and ends.
        var cuts = lines.SelectMany(l => l.Notes.SelectMany(n => new[] { n.On, n.Off })).Distinct().OrderBy(x => x).ToList();
        if (cuts.Count < 2) return;
        var all = lines.SelectMany((l, i) => l.Notes.Select(n => (n.On, n.Off, n.Pitch, Voice: i))).OrderBy(n => n.On).ToList();
        var raw = new List<Seg>();
        var byHeight = Enumerable.Range(0, lines.Count).Where(i => lines[i].Notes.Count >= 2)
            .OrderByDescending(i => lines[i].Notes.Average(n => (double)n.Pitch)).ToList();
        long pieceSounding = 0, pieceNotHighest = 0, both0 = t.BothSound, above0 = t.SecondAbove;
        var live = new List<(long On, long Off, int Pitch, int Voice)>();
        int next = 0;
        for (int c = 0; c + 1 < cuts.Count; c++)
        {
            long a = cuts[c], b = cuts[c + 1];
            live.RemoveAll(n => n.Off <= a);
            while (next < all.Count && all[next].On <= a) { if (all[next].Off > a) live.Add(all[next]); next++; }
            if (live.Count == 0) { raw.Add(new Seg(a, b, -1, -1)); continue; }
            var top = live.OrderByDescending(n => n.Pitch).First();
            raw.Add(new Seg(a, b, top.Pitch, top.Voice));
            if (byHeight.Count >= 2)
            {
                long len = b - a; int h = byHeight[0], s2 = byHeight[1];
                int hi = live.FindIndex(n => n.Voice == h), si = live.FindIndex(n => n.Voice == s2);
                t.Sounding += len; pieceSounding += len;
                if (hi >= 0 && live[hi].Pitch == top.Pitch) t.HighestOnTop += len;
                else
                {
                    pieceNotHighest += len;
                    if (si >= 0 && live[si].Pitch == top.Pitch) t.SecondOnTop += len; else t.LowerOnTop += len;
                    if (hi < 0) t.HighestRests += len; else t.HighestBelow += len;
                }
                if (hi >= 0 && si >= 0)
                {
                    t.BothSound += len;
                    if (live[si].Pitch > live[hi].Pitch) t.SecondAbove += len;
                    else if (live[si].Pitch == live[hi].Pitch) t.SameNote += len;
                }
            }
        }
        if (pieceSounding > 0) t.PieceNotHighest.Add(100.0 * pieceNotHighest / pieceSounding);
        if (byHeight.Count >= 2)
        {
            t.AverageGap.Add(lines[byHeight[0]].Notes.Average(n => (double)n.Pitch) - lines[byHeight[1]].Notes.Average(n => (double)n.Pitch));
            t.TopGap.Add(lines[byHeight[0]].Notes.Max(n => n.Pitch) - lines[byHeight[1]].Notes.Max(n => n.Pitch));
            t.LowGap.Add(lines[byHeight[0]].Notes.Min(n => n.Pitch) - lines[byHeight[1]].Notes.Min(n => n.Pitch));
        }
        // Who holds the top.
        foreach (var s in raw.Where(s => s.Pitch >= 0))
        {
            t.Holder[lines[s.Voice].Name] = t.Holder.GetValueOrDefault(lines[s.Voice].Name) + (s.Off - s.On);
            t.HolderTime += s.Off - s.On;
        }
        // The top line's notes: one note for as long as the highest pitch stays the same.
        var notes = new List<Seg>();
        foreach (var s in raw)
        {
            if (s.Pitch < 0) continue;
            if (notes.Count > 0 && notes[^1].Pitch == s.Pitch && notes[^1].Off == s.On) notes[^1] = notes[^1] with { Off = s.Off };
            else notes.Add(s);
        }
        if (notes.Count < 8) return;
        t.Pieces++; t.Notes += notes.Count;

        var time = notes.GroupBy(n => n.Pitch).ToDictionary(g => g.Key, g => g.Sum(n => n.Off - n.On));
        double total = time.Values.Sum();
        var ranked = time.OrderByDescending(k => k.Value).ToList();
        t.TopShare.Add(100.0 * ranked[0].Value / total);
        t.TopTwoShare.Add(100.0 * (ranked[0].Value + (ranked.Count > 1 ? ranked[1].Value : 0)) / total);

        long window = 32 * crotchet, step = 16 * crotchet, start = cuts[0], end = cuts[^1];
        for (long w = start; w + window <= end; w += step)
        {
            var inside = new Dictionary<int, long>();
            foreach (var n in notes)
            {
                long a = Math.Max(n.On, w), b = Math.Min(n.Off, w + window);
                if (b > a) inside[n.Pitch] = inside.GetValueOrDefault(n.Pitch) + (b - a);
            }
            if (inside.Count == 0) continue;
            t.WindowShare.Add(100.0 * inside.Values.Max() / inside.Values.Sum());
            t.WindowDistinct.Add(inside.Count);
        }

        var pairs = new Dictionary<(int, int), int>();
        int figures = 0;
        for (int i = 0; i + 1 < notes.Count; i++)
        {
            if (notes[i].Off != notes[i + 1].On) continue;
            t.Moves++;
            int d = notes[i + 1].Pitch - notes[i].Pitch;
            if (d is not (1 or 2)) continue;
            t.Rising++;
            if (notes[i + 1].Off - notes[i + 1].On <= notes[i].Off - notes[i].On) continue;
            t.RisingShortLong++; figures++;
            var key = (notes[i].Pitch, notes[i + 1].Pitch);
            pairs[key] = pairs.GetValueOrDefault(key) + 1;
        }
        t.FigurePer100.Add(100.0 * figures / notes.Count);
        var best = pairs.OrderByDescending(k => k.Value).FirstOrDefault();
        t.SamePairCount.Add(best.Value);
        t.SamePairPer100.Add(100.0 * best.Value / notes.Count);
        if (perPiece && byHeight.Count >= 2)
            t.PieceLines.Add($"CROSS {title}: highest by average pitch {lines[byHeight[0]].Name} ({lines[byHeight[0]].Notes.Average(n => (double)n.Pitch):0.0}), second {lines[byHeight[1]].Name} ({lines[byHeight[1]].Notes.Average(n => (double)n.Pitch):0.0}); second above highest {(t.BothSound == both0 ? 0 : 100.0 * (t.SecondAbove - above0) / (t.BothSound - both0)):0.0}% of {(t.BothSound - both0) / crotchet} crotchets");
        if (perPiece)
            t.PieceLines.Add($"{title}: {notes.Count} notes in the top line; most-sung pitch {Name(ranked[0].Key)} {100.0 * ranked[0].Value / total:0.0}% of the time"
                + (ranked.Count > 1 ? $", then {Name(ranked[1].Key)} {100.0 * ranked[1].Value / total:0.0}%" : "")
                + (best.Value > 0 ? $"; most repeated shorter-to-longer step up: {Name(best.Key.Item1)} to {Name(best.Key.Item2)}, {best.Value} times" : "")
                + $"; all such figures {figures}"
                + $"; of the time on {Name(ranked[0].Key)}: " + string.Join(", ", raw.Where(s => s.Pitch == ranked[0].Key).GroupBy(s => lines[s.Voice].Name).OrderByDescending(g => g.Sum(s => s.Off - s.On)).Select(g => $"{g.Key} {100.0 * g.Sum(s => s.Off - s.On) / ranked[0].Value:0}%"))
                + (best.Value > 0 ? "; the longer note of that figure sung by: " + string.Join(", ", Enumerable.Range(0, notes.Count - 1).Where(i => notes[i].Off == notes[i + 1].On && notes[i].Pitch == best.Key.Item1 && notes[i + 1].Pitch == best.Key.Item2 && notes[i + 1].Off - notes[i + 1].On > notes[i].Off - notes[i].On).GroupBy(i => lines[notes[i + 1].Voice].Name).Select(g => $"{g.Key} {g.Count()}")) : ""));
    }
}

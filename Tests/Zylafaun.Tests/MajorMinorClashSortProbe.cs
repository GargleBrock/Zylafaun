using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (MAJOR_MINOR_SORT_CORPUS a corpus root, MAJOR_MINOR_SORT_OUT the
/// output), 2026-11-12, his "I would have to suspect that Palestrinas have some special
/// context/preparation-resolution in which they occur" and "yes" to sorting them: every
/// stretch of the corpus where a sounding tone carries both its minor and its major third,
/// sorted by length, by metric place, by which of the three tones stands outside the
/// movement's own seven tones, and by how each of the two clashing thirds enters and leaves.
/// </summary>
public class MajorMinorClashSortProbe
{
    [Fact]
    public void SortTheClashes()
    {
        string? root = Environment.GetEnvironmentVariable("MAJOR_MINOR_SORT_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("MAJOR_MINOR_SORT_OUT") ?? "major-minor-sort.md";

        var tables = new Dictionary<string, Dictionary<string, int>>();
        void Add(string table, string key)
        {
            if (!tables.TryGetValue(table, out var t)) tables[table] = t = new Dictionary<string, int>();
            t[key] = t.GetValueOrDefault(key) + 1;
        }
        var lines = new List<(double Minims, string Line)>();
        long semibreve = 4 * NoteValue.Tpq, minim = 2 * NoteValue.Tpq;
        int total = 0;
        string[] names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "G#", "A", "Bb", "B" };
        static int Pc(int p) => ((p % 12) + 12) % 12;

        foreach (var mov in CorpusLoader.LoadAll(root))
        {
            // The movement's own seven tones: the seven pitch classes that sound longest.
            var weight = new double[12];
            foreach (var v in mov.Voices) foreach (var n in v.Notes) weight[Pc(n.Pitch)] += n.OffTick - n.OnTick;
            var own = Enumerable.Range(0, 12).OrderByDescending(pc => weight[pc]).Take(7).ToHashSet();

            var ticks = mov.Voices.SelectMany(v => v.Notes.SelectMany(n => new[] { n.OnTick, n.OffTick }))
                .Distinct().OrderBy(t => t).ToList();
            long start = -1; int rootPc = -1;
            for (int k = 0; k < ticks.Count; k++)
            {
                long t = ticks[k];
                var pcs = new HashSet<int>();
                if (k + 1 < ticks.Count)
                    foreach (var v in mov.Voices) if (v.NoteAt(t) is { } s) pcs.Add(Pc(s.Pitch));
                int r = pcs.Where(x => pcs.Contains((x + 3) % 12) && pcs.Contains((x + 4) % 12)).DefaultIfEmpty(-1).First();
                if (r >= 0 && start < 0) { start = t; rootPc = r; }
                else if ((r < 0 || r != rootPc) && start >= 0)
                {
                    Record(mov, own, start, t, rootPc);
                    start = r >= 0 ? t : -1; rootPc = r;
                }
            }
        }

        void Record(Movement mov, HashSet<int> own, long from, long to, int r)
        {
            total++;
            double minims = (to - from) / (double)minim;
            string length = minims <= 0.25 ? "1 a quaver or less" : minims <= 0.5 ? "2 a crotchet" : minims < 2 ? "3 over a crotchet, under a semibreve" : "4 a semibreve or more";
            Add("length", length);
            Add("metric place of its start", from % semibreve == 0 ? "a semibreve onset" : from % minim == 0 ? "the weak minim" : from % NoteValue.Tpq == 0 ? "a weak crotchet" : "off the crotchet");
            int minorPc = (r + 3) % 12, majorPc = (r + 4) % 12;
            var outside = new[] { (r, "the root"), (minorPc, "the minor third"), (majorPc, "the major third") }
                .Where(x => !own.Contains(x.Item1)).Select(x => x.Item2).ToList();
            string which = outside.Count == 0 ? "none: all three are the movement's own tones"
                : outside.Count == 1 ? outside[0] + " is the altered tone" : "two or more are altered";
            Add("which tone stands outside the movement's seven", which);

            string Way(int pc)
            {
                foreach (var v in mov.Voices)
                {
                    if (v.NoteAt(from) is not { } n || Pc(n.Pitch) != pc) continue;
                    int i = v.Notes.IndexOf(n);
                    int? before = i > 0 && v.Notes[i - 1].OffTick == n.OnTick ? n.Pitch - v.Notes[i - 1].Pitch : null;
                    int? after = i + 1 < v.Notes.Count && v.Notes[i + 1].OnTick == n.OffTick ? v.Notes[i + 1].Pitch - n.Pitch : null;
                    static string Step(int? d, string none) => d is not int x ? none : x == 0 ? "repeat" : Math.Abs(x) <= 2 ? (x > 0 ? "step up" : "step down") : (x > 0 ? "leap up" : "leap down");
                    double len = (n.OffTick - n.OnTick) / (double)(2 * NoteValue.Tpq);
                    string held = n.OnTick < from ? "held from before" : "struck here";
                    return $"{held}, {(len <= 0.5 ? "a crotchet or less" : len <= 1 ? "a minim" : "longer")}, enters by {Step(before, "rest")}, leaves by {Step(after, "rest")}";
                }
                return "not found";
            }
            string minorWay = Way(minorPc), majorWay = Way(majorPc), rootWay = Way(r);
            Add("the MINOR third's note", minorWay);
            Add("the MAJOR third's note", majorWay);
            bool majorLeading = majorWay.EndsWith("leaves by step up");
            bool minorPassing = minorWay.Contains("a crotchet or less") && minorWay.Contains("step") && !minorWay.Contains("leap");
            bool majorPassing = majorWay.Contains("a crotchet or less") && majorWay.Contains("step") && !majorWay.Contains("leap");
            Add("figure", majorLeading && minorWay.EndsWith("leaves by step down") ? "the major third steps UP while the minor third steps DOWN (a leading note against the natural form descending)"
                : minorPassing || majorPassing ? "one of the two is a short note moving by step (passing or neighbour)"
                : "neither");
            lines.Add((minims, $"{mov.Name} at {from / (double)semibreve + 1:0.00} semibreves, {minims:0.##} minim(s), over {names[r]}: "
                + string.Join(" ", mov.Voices.Select(v => v.NoteAt(from)?.Pitch.ToString() ?? "-"))
                + $" | altered: {which} | minor third: {minorWay} | major third: {majorWay} | root: {rootWay}"));
        }

        var sb = new StringBuilder();
        sb.AppendLine($"{total} stretches where a sounding tone carries both its minor and its major third");
        sb.AppendLine();
        foreach (var (table, counts) in tables)
        {
            sb.AppendLine($"{table}:");
            foreach (var kv in counts.OrderByDescending(kv => kv.Value).Take(12))
                sb.AppendLine($"  {kv.Key}: {kv.Value} ({100.0 * kv.Value / total:0}%)");
            sb.AppendLine();
        }
        sb.AppendLine("the longest twenty:");
        foreach (var (_, line) in lines.OrderByDescending(l => l.Minims).Take(20)) sb.AppendLine("  " + line);
        File.WriteAllText(outPath, sb.ToString());
    }
}

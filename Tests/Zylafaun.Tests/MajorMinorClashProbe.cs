using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (MAJOR_MINOR_CORPUS a corpus root, MAJOR_MINOR_OUT the output),
/// 2026-11-12, his report of bar 7 of a Span Test run (C sharp, E and F sounding together):
/// "the clash between simultaneous major and minor sonorities". How often does a sounding
/// tone carry BOTH its minor and its major third above it (any octave) at one moment, in the
/// Palestrina corpus? Counted at every attack, and by how long the clash sounds.
/// </summary>
public class MajorMinorClashProbe
{
    [Fact]
    public void CountTheSimultaneousMajorAndMinorThirds()
    {
        string? root = Environment.GetEnvironmentVariable("MAJOR_MINOR_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("MAJOR_MINOR_OUT") ?? "major-minor.md";
        File.WriteAllText(outPath, Measure(CorpusLoader.LoadAll(root)));
    }

    internal static string Measure(IEnumerable<Movement> source)
    {
        int movements = 0, withClash = 0;
        long moments = 0, clashes = 0;
        double semibreves = 0, clashSemibreves = 0;
        var byLength = new Dictionary<string, int>();
        var examples = new List<string>();
        long semibreve = 4 * NoteValue.Tpq;

        foreach (var mov in source)
        {
            movements++;
            semibreves += mov.LastOffTick / (double)semibreve;
            var ticks = mov.Voices.SelectMany(v => v.Notes.SelectMany(n => new[] { n.OnTick, n.OffTick }))
                .Distinct().OrderBy(t => t).ToList();
            bool any = false, inClash = false;
            long clashStart = 0;
            for (int k = 0; k + 1 < ticks.Count; k++)
            {
                long t = ticks[k];
                var pcs = new HashSet<int>();
                foreach (var v in mov.Voices) if (v.NoteAt(t) is { } s) pcs.Add(((s.Pitch % 12) + 12) % 12);
                if (pcs.Count < 2) { Close(t); continue; }
                moments++;
                bool clash = pcs.Any(r => pcs.Contains((r + 3) % 12) && pcs.Contains((r + 4) % 12));
                if (clash)
                {
                    clashes++;
                    clashSemibreves += (ticks[k + 1] - t) / (double)semibreve;
                    if (!inClash) { inClash = true; clashStart = t; }
                    if (!any && examples.Count < 12)
                        examples.Add($"{mov.Name} at {t / (double)semibreve + 1:0.00} semibreves: "
                            + string.Join(" ", mov.Voices.Select(v => v.NoteAt(t)?.Pitch.ToString() ?? "-")));
                    any = true;
                }
                else Close(t);
            }
            if (any) withClash++;

            void Close(long at)
            {
                if (!inClash) return;
                inClash = false;
                double minims = (at - clashStart) / (double)(2 * NoteValue.Tpq);
                string key = minims <= 0.25 ? "a quaver or less" : minims <= 0.5 ? "a crotchet" : minims <= 1 ? "to a minim" : "longer than a minim";
                byLength[key] = byLength.GetValueOrDefault(key) + 1;
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine($"{movements} movements, {semibreves:0} semibreves; {withClash} movements hold at least one moment where a sounding tone carries both its minor and its major third");
        sb.AppendLine($"moments (stretches between successive attacks or releases, two or more voices sounding): {moments}; with the clash: {clashes} ({100.0 * clashes / Math.Max(1, moments):0.000}%)");
        sb.AppendLine($"time in the clash: {clashSemibreves:0.0} semibreves ({100.0 * clashSemibreves / Math.Max(1, semibreves):0.000}% of the music); {100.0 * byLength.Values.Sum() / Math.Max(1, semibreves):0.000} clashes per 100 semibreves");
        foreach (var kv in byLength.OrderByDescending(kv => kv.Value))
            sb.AppendLine($"  lasting {kv.Key}: {kv.Value}");
        sb.AppendLine("examples (the first of a movement), pitches top voice first:");
        foreach (var x in examples) sb.AppendLine("  " + x);
        return sb.ToString();
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand, 2026-11-15, his "trace why they move mostly in crotchets".
/// Reads note files written by SilentFrameProbe's SILENT_FRAME_DUMP (with the frame's F
/// lines; CROTCHET_CAUSE_SETS = "label=path;label=path") and puts out, for each set
/// (CROTCHET_CAUSE_OUT): the written voices' note lengths by the length of the frame note
/// they begin in, and, for every quick note (a crotchet or shorter) that follows another
/// with no rest, whether HOLDING the note before in its place would have clashed with the
/// chant or with another written voice.
/// </summary>
public class CrotchetCauseProbe
{
    private sealed class Piece
    {
        public long Crotchet;
        public readonly List<(long On, long Off, int Pitch)> Frame = new(), Chant = new();
        public readonly List<List<(long On, long Off, int Pitch)>> Written = new();
    }

    [Fact]
    public void Measure()
    {
        string? sets = Environment.GetEnvironmentVariable("CROTCHET_CAUSE_SETS");
        if (string.IsNullOrEmpty(sets)) return;
        string outPath = Environment.GetEnvironmentVariable("CROTCHET_CAUSE_OUT") ?? "crotchet-cause.md";
        var sb = new StringBuilder();
        foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            string label = part[..eq];
            var pieces = new List<Piece>();
            List<(long, long, int)>? target = null;
            foreach (string raw in File.ReadLines(part[(eq + 1)..]))
            {
                string[] f = raw.Split('|');
                if (f[0] == "P") { pieces.Add(new Piece { Crotchet = long.Parse(f[2]) }); target = null; }
                else if (pieces.Count == 0) continue;
                else if (f[0] == "F") { long on = long.Parse(f[1]); pieces[^1].Frame.Add((on, on + long.Parse(f[2]), int.Parse(f[3]))); }
                else if (f[0] == "V")
                {
                    if (f[1] == "given") target = pieces[^1].Chant;
                    else { pieces[^1].Written.Add(new List<(long, long, int)>()); target = pieces[^1].Written[^1]; }
                }
                else if (f[0] == "N" && target is not null) { long on = long.Parse(f[1]); target.Add((on, on + long.Parse(f[2]), int.Parse(f[3]))); }
            }
            Report(sb, label, pieces);
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    private static void Report(StringBuilder sb, string label, List<Piece> pieces)
    {
        var byStep = new SortedDictionary<string, Dictionary<string, long>>(StringComparer.Ordinal);
        var stepTime = new Dictionary<string, long>();
        var cause = new Dictionary<string, long>();
        var chantMoves = new Dictionary<string, long>();
        long notes = 0, quick = 0, quickTime = 0, allTime = 0;
        void Add(Dictionary<string, long> d, string k, long by = 1) => d[k] = d.GetValueOrDefault(k) + by;
        foreach (var p in pieces)
        {
            long c = p.Crotchet;
            string StepClass(long len) => len < 2 * c ? "1 a frame note under a minim" : len < 4 * c ? "2 a frame note of a minim to a dotted minim"
                : len == 4 * c ? "3 a frame note of one whole bar" : "4 a frame note longer than a bar";
            string LenClass(long len) => len <= c ? "crotchet or shorter" : len <= 2 * c ? "to a minim" : len <= 4 * c ? "to a semibreve" : "longer";
            foreach (var fnote in p.Frame) Add(stepTime, StepClass(fnote.Off - fnote.On), (fnote.Off - fnote.On) / (c / 4));
            static bool Clash(int a, int b, int lowest)
            {
                int iv = Math.Abs(a - b) % 12;
                return iv is 1 or 2 or 6 or 10 or 11 || (iv == 5 && Math.Min(a, b) <= lowest);
            }
            for (int v = 0; v < p.Written.Count; v++)
            {
                var n = p.Written[v];
                for (int i = 0; i < n.Count; i++)
                {
                    var x = n[i];
                    notes++;
                    allTime += x.Off - x.On;
                    int fi = p.Frame.FindIndex(fn => fn.On <= x.On && x.On < fn.Off);
                    string step = fi < 0 ? "5 where the frame is silent" : StepClass(p.Frame[fi].Off - p.Frame[fi].On);
                    if (!byStep.TryGetValue(step, out var d)) byStep[step] = d = new Dictionary<string, long>();
                    Add(d, LenClass(x.Off - x.On));
                    if (x.Off - x.On > c) continue;
                    quick++;
                    quickTime += x.Off - x.On;
                    if (i == 0 || n[i - 1].Off != x.On) { Add(cause, "0 it follows a rest or begins the line"); continue; }
                    int held = n[i - 1].Pitch;
                    if (held == x.Pitch) { Add(cause, "1 it is the same note struck again"); continue; }
                    // Everything sounding at any moment of this note, had the note before been held through it.
                    var chantNow = p.Chant.Where(e => e.On < x.Off && x.On < e.Off).ToList();
                    var othersNow = new List<(long On, long Off, int Pitch)>();
                    for (int o = 0; o < p.Written.Count; o++)
                        if (o != v) othersNow.AddRange(p.Written[o].Where(e => e.On < x.Off && x.On < e.Off));
                    int lowest = chantNow.Concat(othersNow).Select(e => e.Pitch).Append(held).Min();
                    bool chantStrikes = chantNow.Any(e => e.On >= x.On);
                    bool clashChantStruck = chantNow.Any(e => e.On >= x.On && Clash(held, e.Pitch, lowest));
                    bool clashChantHeld = chantNow.Any(e => e.On < x.On && Clash(held, e.Pitch, lowest));
                    bool clashOther = othersNow.Any(e => Clash(held, e.Pitch, lowest));
                    Add(cause, clashChantStruck ? "2 holding would clash with a chant note struck then"
                        : clashChantHeld ? "3 the note before was already a dissonance against the chant's held note"
                        : clashOther ? "4 holding would clash with another written voice only"
                        : chantStrikes ? "5 holding would be consonant, and the chant strikes a note then"
                        : "6 holding would be consonant, and the chant does not move");
                }
            }
            foreach (var e in p.Chant) Add(chantMoves, LenClass(e.Off - e.On));
        }
        sb.AppendLine($"## {label}: {pieces.Count} pieces, {notes:N0} written notes");
        sb.AppendLine();
        sb.AppendLine($"Quick notes (a crotchet or shorter): {100.0 * quick / Math.Max(1, notes):0.0}% of the notes, {100.0 * quickTime / Math.Max(1, allTime):0.0}% of the sounding time.");
        sb.AppendLine("Chant notes: " + string.Join(", ", chantMoves.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {100.0 * kv.Value / chantMoves.Values.Sum():0}%")));
        sb.AppendLine("Frame time: " + string.Join(", ", stepTime.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key[2..]} {100.0 * kv.Value / stepTime.Values.Sum():0}%")));
        sb.AppendLine();
        sb.AppendLine("Written notes by the frame note they begin in:");
        foreach (var (step, d) in byStep)
        {
            long total = d.Values.Sum();
            sb.AppendLine($"- {step[2..]} ({total:N0} notes, {100.0 * total / notes:0}% of all): "
                + string.Join(", ", new[] { "crotchet or shorter", "to a minim", "to a semibreve", "longer" }
                    .Select(k => $"{k} {100.0 * d.GetValueOrDefault(k) / total:0}%")));
        }
        sb.AppendLine();
        sb.AppendLine($"Each quick note ({quick:N0}): had the note before been held in its place");
        foreach (var kv in cause.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            sb.AppendLine($"- {kv.Key[2..]}: {kv.Value:N0} ({100.0 * kv.Value / Math.Max(1, quick):0.0}%)");
        sb.AppendLine();
    }
}

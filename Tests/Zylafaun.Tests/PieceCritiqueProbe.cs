using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (PIECE_CRITIQUE_FILE a saved composition, PIECE_CRITIQUE_OUT the
/// report), 2026-11-13, his "can you look for problems beyond these ones": reads a whole
/// finished piece and lists, by bar, the places a counterpoint teacher would mark — parallel
/// and direct perfect intervals, crossings, awkward leaps, rocking and stuck lines, dissonances
/// by beat and length, stretches where every voice moves together or nothing changes — and
/// prints the piece bar by bar for reading. It judges nothing by the engine's own rules.
/// </summary>
public class PieceCritiqueProbe
{
    private sealed record N(long Start, long Len, int Pitch);

    private static readonly string[] Names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "G#", "A", "Bb", "B" };
    private static string P(int p) => p < 0 ? "-" : $"{Names[p % 12]}{p / 12 - 1}";

    [Fact]
    public void Critique()
    {
        string? file = Environment.GetEnvironmentVariable("PIECE_CRITIQUE_FILE");
        if (string.IsNullOrEmpty(file)) return;
        string outPath = Environment.GetEnvironmentVariable("PIECE_CRITIQUE_OUT") ?? "piece-critique.md";
        long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE, Q = W / 8;   // Q = one quaver

        var score = CompositionFileService.Load(file).Composition;
        var channels = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
        var names = channels.Select(c => score.GetChannelMetadata(c)?.Name ?? $"ch{c}").ToList();
        var voices = new List<List<N>>();
        foreach (int ch in channels)
        {
            var raw = score.Measures.Select(m => m.GetChannelBar(ch)).Where(b => b is not null)
                .SelectMany(b => b!.Events.OfType<ZyNote>())
                .Where(n => (n.MetricChronons ?? 0UL) > 0UL).OrderBy(n => n.AbsoluteStartTime).ToList();
            var merged = new List<N>();
            for (int i = 0; i < raw.Count; i++)
            {
                long start = (long)raw[i].AbsoluteStartTime, len = (long)raw[i].MetricChronons!.Value;
                int pitch = raw[i].MidiNoteNum;
                bool open = (raw[i].Tie & TieFlags.Right) != 0;
                while (open && i + 1 < raw.Count && raw[i + 1].MidiNoteNum == pitch
                       && (long)raw[i + 1].AbsoluteStartTime == start + len)
                {
                    i++;
                    len += (long)raw[i].MetricChronons!.Value;
                    open = (raw[i].Tie & TieFlags.Right) != 0;
                }
                merged.Add(new N(start, len, pitch));
            }
            voices.Add(merged);
        }
        int V = voices.Count;
        int slots = (int)(score.Measures.Count * W / Q);
        var at = new int[V][];        // sounding pitch per quaver slot, -1 = silent
        var struck = new bool[V][];   // a note begins at this slot
        for (int v = 0; v < V; v++)
        {
            at[v] = Enumerable.Repeat(-1, slots).ToArray();
            struck[v] = new bool[slots];
            foreach (var n in voices[v])
            {
                int s = (int)(n.Start / Q), e = (int)((n.Start + n.Len + Q - 1) / Q);
                if (s < slots) struck[v][s] = true;
                for (int t = s; t < Math.Min(e, slots); t++) at[v][t] = n.Pitch;
            }
        }
        string Where(int slot) => $"bar {slot / 8 + 1} beat {1 + (slot % 8) / 2.0:0.#}";
        var sb = new StringBuilder();
        sb.AppendLine($"{Path.GetFileName(file)}: {score.Measures.Count} bars, {V} voices: {string.Join(", ", names)}");
        void Section(string title, List<string> lines)
        {
            sb.AppendLine();
            sb.AppendLine($"## {title}: {lines.Count}");
            foreach (var l in lines.Take(60)) sb.AppendLine("  " + l);
            if (lines.Count > 60) sb.AppendLine($"  … and {lines.Count - 60} more");
        }

        // Ranges and note counts.
        sb.AppendLine();
        for (int v = 0; v < V; v++)
            sb.AppendLine(voices[v].Count == 0 ? $"{names[v]}: no notes"
                : $"{names[v]}: {voices[v].Count} notes, {P(voices[v].Min(n => n.Pitch))} to {P(voices[v].Max(n => n.Pitch))}; "
                  + "lengths in quavers: " + string.Join(" ", voices[v].GroupBy(n => n.Len / Q).OrderBy(g => g.Key).Select(g => $"{g.Key}×{g.Count()}")));

        // A. Parallel perfect intervals; B. direct (similar motion into a perfect interval, upper voice leaping).
        var parallels = new List<string>();
        var direct = new List<string>();
        for (int a = 0; a < V; a++)
            for (int b = a + 1; b < V; b++)
                for (int t = 1; t < slots; t++)
                {
                    int a0 = at[a][t - 1], a1 = at[a][t], b0 = at[b][t - 1], b1 = at[b][t];
                    if (a0 < 0 || a1 < 0 || b0 < 0 || b1 < 0 || a0 == a1 || b0 == b1) continue;
                    if (Math.Sign(a1 - a0) != Math.Sign(b1 - b0)) continue;
                    int before = Math.Abs(a0 - b0) % 12, after = Math.Abs(a1 - b1) % 12;
                    if ((after == 0 || after == 7) && before == after)
                        parallels.Add($"{Where(t)}: {names[a]} {P(a0)}→{P(a1)} with {names[b]} {P(b0)}→{P(b1)}: parallel {(after == 0 ? "octaves/unisons" : "fifths")}");
                    else if ((after == 0 || after == 7) && a == 0 && b == V - 1 && Math.Abs(a1 - a0) > 2)
                        direct.Add($"{Where(t)}: {names[a]} leaps {P(a0)}→{P(a1)}, {names[b]} {P(b0)}→{P(b1)}: direct {(after == 0 ? "octave" : "fifth")} in the outer voices");
                }
        Section("Parallel fifths and octaves (both voices move the same way, perfect interval to the same perfect interval)", parallels);
        Section("Direct fifths and octaves in the outer voices with the top voice leaping", direct);

        // C. Crossings and unisons between neighbours.
        var crossings = new List<string>();
        for (int a = 0; a < V; a++)
            for (int b = a + 1; b < V; b++)
            {
                int run = 0;
                for (int t = 0; t <= slots; t++)
                {
                    bool crossed = t < slots && at[a][t] >= 0 && at[b][t] >= 0 && at[a][t] < at[b][t];
                    if (crossed) run++;
                    else { if (run > 0) crossings.Add($"{Where(t - run)}: {names[a]} lies under {names[b]} for {run / 2.0:0.#} beat(s)"); run = 0; }
                }
            }
        Section("Voice crossings (a higher staff sounding below a lower staff)", crossings);

        // D. Melodic faults in one line.
        var leaps = new List<string>();
        var unrecovered = new List<string>();
        var outlines = new List<string>();
        var rocking = new List<string>();
        var stuck = new List<string>();
        for (int v = 0; v < V; v++)
        {
            var n = voices[v];
            for (int i = 1; i < n.Count; i++)
            {
                if (n[i].Start != n[i - 1].Start + n[i - 1].Len) continue;     // across a rest: not a melodic interval
                int step = n[i].Pitch - n[i - 1].Pitch, size = Math.Abs(step);
                int slot = (int)(n[i].Start / Q);
                if (size == 6 || size == 10 || size == 11 || size > 12 || (size == 9 && step < 0) || (size == 8 && step < 0) || size == 9)
                    leaps.Add($"{Where(slot)}: {names[v]} {P(n[i - 1].Pitch)}→{P(n[i].Pitch)} ({size} semitones {(step > 0 ? "up" : "down")})");
                if (size >= 5 && i + 1 < n.Count && n[i + 1].Start == n[i].Start + n[i].Len)
                {
                    int next = n[i + 1].Pitch - n[i].Pitch;
                    if (Math.Sign(next) == Math.Sign(step) && Math.Abs(next) > 2)
                    {
                        int total = Math.Abs(n[i + 1].Pitch - n[i - 1].Pitch);
                        outlines.Add($"{Where(slot)}: {names[v]} {P(n[i - 1].Pitch)}→{P(n[i].Pitch)}→{P(n[i + 1].Pitch)}: two leaps the same way, {total} semitones in all");
                    }
                    else if (size >= 7 && Math.Sign(next) == Math.Sign(step))
                        unrecovered.Add($"{Where(slot)}: {names[v]} leaps {P(n[i - 1].Pitch)}→{P(n[i].Pitch)} and goes on the same way to {P(n[i + 1].Pitch)}");
                }
            }
            // Rocking between two notes: x y x y x (five notes or more).
            for (int i = 0; i + 4 < n.Count; i++)
            {
                if (n[i].Pitch == n[i + 1].Pitch) continue;
                int j = i + 2;
                while (j < n.Count && n[j].Pitch == n[j - 2].Pitch) j++;
                if (j - i >= 5)
                {
                    rocking.Add($"{Where((int)(n[i].Start / Q))}: {names[v]} rocks {P(n[i].Pitch)}–{P(n[i + 1].Pitch)} for {j - i} notes, to {Where((int)(n[j - 1].Start / Q))}");
                    i = j - 2;
                }
            }
            // The same pitch struck four times or more in a row.
            for (int i = 0; i < n.Count; i++)
            {
                int j = i;
                while (j + 1 < n.Count && n[j + 1].Pitch == n[i].Pitch) j++;
                if (j - i >= 3) stuck.Add($"{Where((int)(n[i].Start / Q))}: {names[v]} strikes {P(n[i].Pitch)} {j - i + 1} times in a row");
                i = j;
            }
            // A span of 3 bars or more inside a third.
            for (int bar = 0; bar + 4 <= score.Measures.Count; bar++)
            {
                var inside = n.Where(x => x.Start >= bar * W && x.Start < (bar + 4) * W).ToList();
                if (inside.Count >= 8 && inside.Max(x => x.Pitch) - inside.Min(x => x.Pitch) <= 4)
                {
                    stuck.Add($"bars {bar + 1}–{bar + 4}: {names[v]} stays within {P(inside.Min(x => x.Pitch))}–{P(inside.Max(x => x.Pitch))} for {inside.Count} notes");
                    bar += 3;
                }
            }
        }
        Section("Leaps the style avoids (tritone, sevenths, sixths other than the minor sixth up, more than an octave)", leaps);
        Section("Two leaps the same way", outlines);
        Section("A leap of a fifth or more that goes on the same way by step", unrecovered);
        Section("A voice rocking between two notes", rocking);
        Section("A voice stuck on one note or inside a third", stuck);

        // G. Dissonant sonorities on the minim beats, by who struck the dissonant note and how long it lasts.
        var struckDiss = new List<string>();
        var heldUnresolved = new List<string>();
        int minimBeats = 0, dissonantBeats = 0;
        for (int t = 0; t < slots; t += 4)
        {
            var sounding = Enumerable.Range(0, V).Where(v => at[v][t] >= 0).ToList();
            if (sounding.Count < 2) continue;
            minimBeats++;
            int bass = sounding.OrderBy(v => at[v][t]).First();
            bool any = false;
            foreach (int v in sounding)
            {
                bool dissonant = false;
                foreach (int u in sounding)
                {
                    if (u == v) continue;
                    int iv = Math.Abs(at[v][t] - at[u][t]) % 12;
                    if (iv is 1 or 2 or 10 or 11 or 6) dissonant = true;
                    if (iv == 5 && (u == bass || v == bass)) dissonant = true;
                }
                if (!dissonant) continue;
                any = true;
                var note = voices[v].First(x => x.Start <= t * Q && t * Q < x.Start + x.Len);
                var next = voices[v].FirstOrDefault(x => x.Start == note.Start + note.Len);
                string chord = string.Join(" ", sounding.OrderBy(x => at[x][t]).Select(x => P(at[x][t])));
                if (struck[v][t] && note.Len >= 4 * Q)
                    struckDiss.Add($"{Where(t)}: {names[v]} strikes {P(note.Pitch)}, {note.Len / (2.0 * Q):0.#} beat(s) long, dissonant in [{chord}]");
                else if (!struck[v][t] && (next is null || note.Pitch - next.Pitch is not (1 or 2)))
                    heldUnresolved.Add($"{Where(t)}: {names[v]} holds {P(note.Pitch)} dissonant in [{chord}] and then goes to {(next is null ? "silence" : P(next.Pitch))}, not down a step");
            }
            if (any) dissonantBeats++;
        }
        sb.AppendLine();
        sb.AppendLine($"Minim beats with a dissonance sounding: {dissonantBeats} of {minimBeats}");
        Section("A dissonant note of a minim or longer STRUCK on a minim beat", struckDiss);
        Section("A HELD note dissonant on a minim beat that does not then step down", heldUnresolved);

        // H. Every moving voice striking together; I. nothing changing.
        var together = new List<string>();
        var still = new List<string>();
        {
            int run = 0;
            for (int bar = 0; bar <= score.Measures.Count; bar++)
            {
                bool same = false;
                if (bar < score.Measures.Count)
                {
                    var patterns = Enumerable.Range(0, V)
                        .Select(v => string.Concat(Enumerable.Range(bar * 8, 8).Select(t => struck[v][t] ? '1' : '0')))
                        .Where(p => p.Contains('1')).ToList();
                    same = patterns.Count >= 3 && patterns.Distinct().Count() == 1;
                }
                if (same) run++;
                else { if (run >= 3) together.Add($"bars {bar - run + 1}–{bar}: every sounding voice has the same rhythm"); run = 0; }
            }
            int stillRun = 0;
            string last = "";
            for (int t = 0; t <= slots; t += 4)
            {
                string set = t < slots ? string.Join(",", Enumerable.Range(0, V).Where(v => at[v][t] >= 0).Select(v => at[v][t] % 12).Distinct().OrderBy(x => x)) : "";
                if (set == last && set.Length > 0) stillRun++;
                else { if (stillRun >= 5) still.Add($"{Where(t - (stillRun + 1) * 4)}: the same pitch classes sound for {(stillRun + 1) * 2} beats"); stillRun = 0; }
                last = set;
            }
        }
        Section("Three bars or more where every voice has the same rhythm", together);
        Section("The same harmony standing for 12 beats or more", still);

        // K. Bare sonorities at bar starts.
        var bare = new List<string>();
        for (int t = 0; t < slots; t += 8)
        {
            var pcs = Enumerable.Range(0, V).Where(v => at[v][t] >= 0).Select(v => at[v][t]).ToList();
            if (pcs.Count < 3) continue;
            int low = pcs.Min();
            var above = pcs.Select(p => (p - low) % 12).Distinct().ToList();
            if (above.All(x => x is 0 or 7)) bare.Add($"bar {t / 8 + 1}: {string.Join(" ", pcs.OrderBy(p => p).Select(P))} has no third");
        }
        Section("Bar starts with three or more voices and no third", bare);

        // The piece, bar by bar.
        sb.AppendLine();
        sb.AppendLine("## The piece (each note: pitch and length in quavers; '~' = held from the bar before)");
        for (int bar = 0; bar < score.Measures.Count; bar++)
        {
            sb.Append($"{bar + 1,3} |");
            for (int v = 0; v < V; v++)
            {
                var cells = new List<string>();
                if (at[v][bar * 8] >= 0 && !struck[v][bar * 8]) cells.Add("~" + P(at[v][bar * 8]));
                foreach (var n in voices[v].Where(x => x.Start >= bar * W && x.Start < (bar + 1) * W))
                    cells.Add($"{((n.Start - bar * W) % (2 * Q) == 0 ? "" : "'")}{P(n.Pitch)}{n.Len / Q}");
                sb.Append($" {string.Join(" ", cells),-34}|");
            }
            sb.AppendLine();
        }
        File.WriteAllText(outPath, sb.ToString());
    }
}

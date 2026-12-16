using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (MOVING_HELD_CORPUS a corpus root, MOVING_HELD_OUT the output),
/// 2026-11-14, for the rule a quick chant needs: when one voice strikes a note while another
/// voice HOLDS a note struck earlier, how often is the struck note dissonant with the held one,
/// by the struck note's length and beat, and how is it approached and left?
/// </summary>
public class MovingAgainstHeldProbe
{
    [Fact]
    public void Profile()
    {
        string? root = Environment.GetEnvironmentVariable("MOVING_HELD_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("MOVING_HELD_OUT") ?? "moving-held.md";

        var tables = new Dictionary<string, Dictionary<string, int>>();
        void Add(string table, string key)
        {
            if (!tables.TryGetValue(table, out var t)) tables[table] = t = new Dictionary<string, int>();
            t[key] = t.GetValueOrDefault(key) + 1;
        }
        int movements = 0;
        long tpq = NoteValue.Tpq;
        foreach (var mov in CorpusLoader.LoadAll(root))
        {
            movements++;
            for (int a = 0; a < mov.Voices.Count; a++)
            {
                var notes = mov.Voices[a].Notes;
                for (int i = 0; i < notes.Count; i++)
                {
                    var n = notes[i];
                    long len = n.OffTick - n.OnTick;
                    string length = len <= tpq / 2 ? "1 quaver or shorter" : len <= tpq ? "2 crotchet"
                        : len <= 2 * tpq ? "3 minim" : "4 longer than a minim";
                    string beat = n.OnTick % (4 * tpq) == 0 ? "1 on the semibreve"
                        : n.OnTick % (2 * tpq) == 0 ? "2 on the weak minim"
                        : n.OnTick % tpq == 0 ? "3 on an off crotchet" : "4 off the crotchet";

                    // The notes other voices HOLD at this strike (struck earlier, still sounding).
                    int lowest = int.MaxValue;
                    foreach (var ov in mov.Voices) if (ov.NoteAt(n.OnTick) is { } x && x.Pitch < lowest) lowest = x.Pitch;
                    bool anyHeld = false, dissonant = false;
                    for (int b = 0; b < mov.Voices.Count; b++)
                    {
                        if (b == a) continue;
                        if (mov.Voices[b].NoteAt(n.OnTick) is not { } held || held.OnTick >= n.OnTick) continue;
                        anyHeld = true;
                        int iv = Math.Abs(n.Pitch - held.Pitch) % 12;
                        if (iv is 1 or 2 or 6 or 10 or 11) dissonant = true;
                        if (iv == 5 && Math.Min(n.Pitch, held.Pitch) == lowest) dissonant = true;
                    }
                    if (!anyHeld) continue;
                    Add($"A. struck against a held note, by length: {length}", dissonant ? "dissonant" : "consonant");
                    Add($"B. struck against a held note, {length}, by beat: {beat}", dissonant ? "dissonant" : "consonant");
                    if (!dissonant) continue;

                    int? inBy = i > 0 && notes[i - 1].OffTick == n.OnTick ? n.Pitch - notes[i - 1].Pitch : null;
                    int? outBy = i + 1 < notes.Count && notes[i + 1].OnTick == n.OffTick ? notes[i + 1].Pitch - n.Pitch : null;
                    bool stepIn = inBy is int x1 && Math.Abs(x1) is 1 or 2;
                    bool stepOut = outBy is int x2 && Math.Abs(x2) is 1 or 2;
                    string figure =
                        stepIn && stepOut && Math.Sign(inBy!.Value) == Math.Sign(outBy!.Value)
                            ? (inBy.Value < 0 ? "passing, descending" : "passing, ascending")
                        : stepIn && stepOut ? (inBy!.Value < 0 ? "neighbour, lower" : "neighbour, upper")
                        : stepIn && outBy is int o && Math.Abs(o) is 3 or 4 && Math.Sign(o) == Math.Sign(inBy!.Value) && inBy.Value < 0
                            ? "step down in, third down out (cambiata shape)"
                        : !stepIn && stepOut ? (inBy is null ? "after a rest, step out" : inBy == 0 ? "repeated note in, step out" : "leap in, step out")
                        : stepIn ? (outBy is null ? "step in, then a rest" : outBy == 0 ? "step in, repeated out" : "step in, leap out")
                        : "neither by step";
                    Add($"C. the dissonant ones, {length}: figure", figure);
                    Add($"D. the dissonant ones, {length}, {beat}: figure", figure);
                }
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine($"{movements} movements. A note STRUCK while another voice HOLDS a note struck earlier.");
        sb.AppendLine();
        foreach (var (table, counts) in tables.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            int total = counts.Values.Sum();
            sb.AppendLine($"{table} ({total}):");
            foreach (var kv in counts.OrderByDescending(kv => kv.Value))
                sb.AppendLine($"  {kv.Key}: {kv.Value} ({100.0 * kv.Value / total:0.0}%)");
        }
        File.WriteAllText(outPath, sb.ToString());
    }
}

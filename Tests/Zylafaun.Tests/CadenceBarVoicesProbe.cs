using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (CADENCE_BAR_CORPUS set to a corpus root; output
/// CADENCE_BAR_OUT): measured 2026-11-15 night at his "yes, measure that in the corpus",
/// before letting the voices that are not part of a cadence sing through a section's
/// closing bar. At each arriving cadence of the four-voice movements (the movement's
/// last excluded), for each voice: what it does in the semibreve that begins at the
/// arrival — holds one note through it, strikes a new note inside it, stops and rests,
/// rests throughout, or enters inside it — by the voice's part in the cadence.
/// </summary>
public class CadenceBarVoicesProbe
{
    [Fact]
    public void WhatEachVoiceDoesInTheArrivalSemibreve()
    {
        string? root = Environment.GetEnvironmentVariable("CADENCE_BAR_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("CADENCE_BAR_OUT") ?? "cadence-bar.md";
        long semibreve = NoteValue.Semibreve;
        var tables = new SortedDictionary<string, Dictionary<string, int>>();
        void Add(string table, string key)
        {
            if (!tables.TryGetValue(table, out var t)) tables[table] = t = new Dictionary<string, int>();
            t[key] = t.GetValueOrDefault(key) + 1;
        }
        int movements = 0, cadences = 0;
        foreach (var mov in CorpusLoader.LoadAll(root))
        {
            if (mov.Voices.Count != 4) continue;
            movements++;
            foreach (var v in mov.Voices) if (v.Phrases.Count == 0) v.BuildPhrases(NoteValue.Semiminim);
            foreach (var c in CadenceAnalyzer.Analyze(mov))
            {
                if (c.Evaded || c.MovementFinal) continue;
                cadences++;
                string place = c.PhraseFinal ? "at a phrase's end" : "inside a phrase";
                long t0 = c.T, t1 = c.T + semibreve;
                int holding = 0, moving = 0;
                foreach (var v in mov.Voices)
                {
                    string part = ReferenceEquals(v, c.Cantizans) || ReferenceEquals(v, c.Tenorizans)
                        ? "a voice of the cadence" : "another voice";
                    var at = v.NoteAt(t0);
                    bool strikesInside = v.Notes.Any(n => n.OnTick > t0 && n.OnTick < t1);
                    string does =
                        at is not null && at.OffTick >= t1 ? "holds one note through it"
                        : strikesInside ? (at is null ? "rests at the arrival, enters inside it" : "strikes a new note inside it")
                        : at is null ? "rests throughout" : "stops and rests";
                    if (does.StartsWith("holds")) holding++;
                    if (strikesInside) moving++;
                    foreach (string p in new[] { place, "all" })
                    {
                        Add($"{part}, {p}", does);
                        if (at is not null && at.OffTick >= t1)
                            Add($"{part}, {p}: the held note", at.OnTick == t0 ? "struck at the arrival" : "held in from before");
                    }
                }
                foreach (string p in new[] { place, "all" })
                {
                    Add($"voices holding one note through the semibreve, {p}", $"{holding} of 4");
                    Add($"voices striking a new note inside the semibreve, {p}", $"{moving} of 4");
                }
            }
        }
        var sb = new StringBuilder();
        sb.AppendLine($"# The semibreve that begins at a cadence's arrival: {movements} four-voice movements, {cadences} arriving cadences (the movement's last excluded)");
        foreach (var (name, t) in tables)
        {
            int total = t.Values.Sum();
            sb.AppendLine().AppendLine($"## {name} ({total})").AppendLine().AppendLine("| | count | share |").AppendLine("|---|---|---|");
            foreach (var (k, n) in t.OrderByDescending(e => e.Value))
                sb.AppendLine($"| {k} | {n} | {100.0 * n / total:0.0}% |");
        }
        File.WriteAllText(outPath, sb.ToString());
    }
}

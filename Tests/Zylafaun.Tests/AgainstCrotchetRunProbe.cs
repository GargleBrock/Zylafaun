using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (CROTCHET_RUN_CORPUS a corpus root, CROTCHET_RUN_OUT the output),
/// 2026-11-14, his "yes": while one voice MOVES IN CROTCHETS (a run of abutting crotchets), how
/// long are the notes the other voices sing, where in the bar do they begin, and how many of
/// the other voices strike with each crotchet of the run rather than hold through it? Gives the
/// free voices their note lengths against a chant read in crotchets.
/// </summary>
public class AgainstCrotchetRunProbe
{
    [Fact]
    public void Profile()
    {
        string? root = Environment.GetEnvironmentVariable("CROTCHET_RUN_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("CROTCHET_RUN_OUT") ?? "crotchet-run.md";

        var tables = new Dictionary<string, Dictionary<string, long>>();
        void Add(string table, string key, long by = 1)
        {
            if (!tables.TryGetValue(table, out var t)) tables[table] = t = new Dictionary<string, long>();
            t[key] = t.GetValueOrDefault(key) + by;
        }
        long tpq = NoteValue.Tpq;
        string LengthName(long len) =>
            len < tpq ? "1 shorter than a crotchet" : len == tpq ? "2 crotchet" : len < 2 * tpq ? "3 dotted crotchet"
            : len == 2 * tpq ? "4 minim" : len < 4 * tpq ? "5 dotted minim" : len == 4 * tpq ? "6 semibreve"
            : len < 8 * tpq ? "7 dotted semibreve" : "8 breve or longer";
        string BeatName(long tick) =>
            tick % (4 * tpq) == 0 ? "1 the bar's start" : tick % (2 * tpq) == 0 ? "2 the bar's middle"
            : tick % tpq == 0 ? "3 the second or fourth crotchet" : "4 off the crotchet";

        int movements = 0;
        foreach (var mov in CorpusLoader.LoadAll(root))
        {
            movements++;
            foreach (var v in mov.Voices) foreach (var n in v.Notes) Add("0. every note of the corpus, by length", LengthName(n.OffTick - n.OnTick));
            for (int a = 0; a < mov.Voices.Count; a++)
            {
                var notes = mov.Voices[a].Notes;
                int i = 0;
                while (i < notes.Count)
                {
                    if (notes[i].OffTick - notes[i].OnTick != tpq) { i++; continue; }
                    int j = i;
                    while (j + 1 < notes.Count && notes[j + 1].OnTick == notes[j].OffTick
                           && notes[j + 1].OffTick - notes[j + 1].OnTick == tpq) j++;
                    int runLength = j - i + 1;
                    long from = notes[i].OnTick, to = notes[j].OffTick;
                    if (runLength >= 4)
                    {
                        string run = runLength >= 8 ? "8 or more crotchets" : "4 to 7 crotchets";
                        Add("1. runs of crotchets in one voice", run);
                        for (int b = 0; b < mov.Voices.Count; b++)
                        {
                            if (b == a) continue;
                            long sounding = 0;
                            foreach (var o in mov.Voices[b].Notes)
                            {
                                if (o.OffTick <= from) continue;
                                if (o.OnTick >= to) break;
                                long len = o.OffTick - o.OnTick;
                                sounding += Math.Min(o.OffTick, to) - Math.Max(o.OnTick, from);
                                Add("2. the other voices' notes sounding during a run, by length", LengthName(len));
                                Add($"2{(runLength >= 8 ? "b" : "a")}. the same, runs of {run}", LengthName(len));
                                // By time: how much of the run each length fills.
                                Add("3. the same by TIME (share of the other voices' sounding time)", LengthName(len),
                                    Math.Min(o.OffTick, to) - Math.Max(o.OnTick, from));
                                if (o.OnTick >= from)
                                {
                                    Add("4. where the other voices' notes BEGIN during a run", BeatName(o.OnTick));
                                    if (len >= 2 * tpq) Add("4a. the same, notes of a minim or longer", BeatName(o.OnTick));
                                }
                            }
                            Add("5. another voice's time during a run", "sounding", sounding);
                            Add("5. another voice's time during a run", "resting", (to - from) - sounding);
                        }
                        // Each crotchet of the run: how many of the other SOUNDING voices strike with it.
                        for (int k = i; k <= j; k++)
                        {
                            if (k > 0 && notes[k - 1].OffTick == notes[k].OnTick)
                            {
                                int by = Math.Abs(notes[k].Pitch - notes[k - 1].Pitch);
                                Add($"8. how a crotchet of a run is reached, {(notes[k].OnTick % (2 * tpq) == 0 ? "strong" : "weak")}",
                                    by == 0 ? "repeat" : by <= 2 ? "step" : "leap");
                            }
                            int soundingVoices = 0, striking = 0;
                            for (int b = 0; b < mov.Voices.Count; b++)
                            {
                                if (b == a || mov.Voices[b].NoteAt(notes[k].OnTick) is not { } o) continue;
                                soundingVoices++;
                                if (o.OnTick == notes[k].OnTick) striking++;
                            }
                            if (soundingVoices == 0) { Add("6. at each crotchet of a run", "no other voice sounding"); continue; }
                            string beat = BeatName(notes[k].OnTick);
                            Add($"6. at each crotchet of a run, {beat}",
                                striking == 0 ? "every other voice holds" : striking == soundingVoices ? "every other voice strikes" : "some strike, some hold");
                            Add($"7. other voices at each crotchet of a run, {beat}", "holding", soundingVoices - striking);
                            Add($"7. other voices at each crotchet of a run, {beat}", "striking", striking);
                        }
                    }
                    i = j + 1;
                }
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine($"{movements} movements. One voice moving in crotchets (4 or more abutting crotchets); what the OTHER voices do meanwhile.");
        sb.AppendLine();
        foreach (var (table, counts) in tables.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            long total = counts.Values.Sum();
            sb.AppendLine($"{table} ({total}):");
            foreach (var kv in counts.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                sb.AppendLine($"  {kv.Key}: {kv.Value} ({100.0 * kv.Value / total:0.0}%)");
        }
        File.WriteAllText(outPath, sb.ToString());
    }
}

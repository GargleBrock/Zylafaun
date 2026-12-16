using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (RESOLUTION_TONE_CORPUS a corpus root, RESOLUTION_TONE_OUT the
/// output), 2026-11-12, his report of the cluster C4 D4 E4 at bar 8 of the Span Test run: how
/// often does Palestrina sound a suspension's note of resolution in another voice while the
/// suspension is still held, and where (the same pitch, an octave below in the lowest voice,
/// an octave below in another voice, above)?
/// </summary>
public class ResolutionToneProbe
{
    [Fact]
    public void ProfileTheResolutionToneAgainstTheSuspension()
    {
        string? root = Environment.GetEnvironmentVariable("RESOLUTION_TONE_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("RESOLUTION_TONE_OUT") ?? "resolution-tone.md";

        File.WriteAllText(outPath, Measure(CorpusLoader.LoadAll(root)));
    }

    internal static string Measure(IEnumerable<Movement> source)
    {
        var tables = new Dictionary<string, Dictionary<string, int>>();
        void Add(string table, string key)
        {
            if (!tables.TryGetValue(table, out var t)) tables[table] = t = new Dictionary<string, int>();
            t[key] = t.GetValueOrDefault(key) + 1;
        }
        int suspensions = 0, movements = 0;
        var examples = new List<string>();

        foreach (var mov in source)
        {
            movements++;
            var events = DissonanceAnalyzer.Analyze(mov);
            foreach (var e in events.Where(e => !e.Struck && e.Kind == "suspension" && e.VoiceIndex >= 0 && e.NoteIndex >= 0))
            {
                var voice = mov.Voices[e.VoiceIndex];
                var n = voice.Notes[e.NoteIndex];
                if (e.NoteIndex + 1 >= voice.Notes.Count) continue;
                var res = voice.Notes[e.NoteIndex + 1];
                if (res.OnTick != n.OffTick) continue;
                int step = n.Pitch - res.Pitch;
                if (step is not (1 or 2)) continue;       // resolved down by step only
                suspensions++;
                long t = e.Tick;

                foreach (string when in new[] { "at the strike", "any time while held" })
                {
                    // The worst case among the other voices: same pitch > octave below not lowest > above > octave below lowest.
                    string worst = "the resolution note sounds in no other voice";
                    int rank = 0;
                    for (int vi = 0; vi < mov.Voices.Count; vi++)
                    {
                        if (vi == e.VoiceIndex) continue;
                        foreach (var s in mov.Voices[vi].Notes)
                        {
                            if (s.OffTick <= t) continue;
                            if (s.OnTick >= n.OffTick) break;
                            if (when == "at the strike" && !(s.OnTick <= t && s.OffTick > t)) continue;
                            if ((s.Pitch - res.Pitch) % 12 != 0) continue;
                            long at = Math.Max(s.OnTick, t);
                            int lowest = int.MaxValue;
                            foreach (var ov in mov.Voices) if (ov.NoteAt(at) is { } x && x.Pitch < lowest) lowest = x.Pitch;
                            (string name, int r) = s.Pitch == res.Pitch ? ("at the SAME pitch (a second from the held note)", 4)
                                : s.Pitch < res.Pitch && s.Pitch == lowest ? ("an octave or more below, in the lowest voice (9-8)", 1)
                                : s.Pitch < res.Pitch ? ("an octave or more below, not the lowest voice", 3)
                                : ("an octave or more above", 2);
                            if (r > rank) { rank = r; worst = name; }
                            if (r == 4 && when == "at the strike" && examples.Count < 12)
                                examples.Add($"{mov.Name} tick {t} ({t / (4.0 * NoteValue.Tpq) + 1:0.00} semibreves): held {n.Pitch}, resolves to {res.Pitch}, voice {vi} sounds {s.Pitch}");
                        }
                    }
                    Add($"{when}: all movements", worst);
                    Add($"{when}: {mov.Voices.Count} voices", worst);
                }
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine($"{movements} movements, {suspensions} suspensions resolved down by step");
        sb.AppendLine();
        foreach (var (table, counts) in tables.OrderBy(kv => kv.Key))
        {
            int total = counts.Values.Sum();
            sb.AppendLine($"{table} ({total}):");
            foreach (var kv in counts.OrderByDescending(kv => kv.Value))
                sb.AppendLine($"  {kv.Key}: {kv.Value} ({100.0 * kv.Value / total:0.00}%)");
            sb.AppendLine();
        }
        sb.AppendLine("examples, same pitch at the strike:");
        foreach (var x in examples) sb.AppendLine("  " + x);
        return sb.ToString();
    }
}

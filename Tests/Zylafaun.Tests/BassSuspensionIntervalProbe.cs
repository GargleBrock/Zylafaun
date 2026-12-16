using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand, 2026-11-18, his "Top range test seed 4, measure 78, beat 1:
/// a major seventh chord in its most unflattering position" (the lowest voice holds A, the
/// top voice strikes B flat a minor ninth above, the A steps down). Counts, in Palestrina
/// (BASS_SUSPENSION_CORPUS) and in note files of the test program (BASS_SUSPENSION_SETS =
/// "label=path;label=path"), the places where the LOWEST sounding voice holds a note over
/// a minim's start, another voice strikes a dissonance above it there, and the held note
/// then steps down: by the interval struck. Written to BASS_SUSPENSION_OUT.
/// </summary>
public class BassSuspensionIntervalProbe
{
    private sealed class Tally
    {
        public long Notes, Places;
        public readonly Dictionary<string, long> ByInterval = new(), ByIntervalNear = new(), FlatStriker = new();
        public readonly List<string> Examples = new();
    }

    private static readonly string[] Names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
    private static string Name(int p) => Names[p % 12] + (p / 12 - 1);

    private static string? Kind(int above) => (above % 12) switch
    {
        1 => "semitone (minor second or minor ninth)",
        2 => "whole tone (major second or major ninth)",
        5 => "fourth",
        6 => "tritone",
        10 => "minor seventh",
        11 => "major seventh",
        _ => null,
    };

    [Fact]
    public void Measure()
    {
        string? sets = Environment.GetEnvironmentVariable("BASS_SUSPENSION_SETS");
        string? corpus = Environment.GetEnvironmentVariable("BASS_SUSPENSION_CORPUS");
        if (string.IsNullOrEmpty(sets) && string.IsNullOrEmpty(corpus)) return;
        string outPath = Environment.GetEnvironmentVariable("BASS_SUSPENSION_OUT") ?? "bass-suspension.md";

        var columns = new List<(string Label, Tally T)>();
        if (!string.IsNullOrEmpty(corpus))
        {
            var t = new Tally();
            foreach (var mov in CorpusLoader.LoadAll(corpus))
                AddPiece(t, "", mov.Voices.Where(v => v.Notes.Count > 0)
                    .Select(v => v.Notes.Select(n => ((long)n.OnTick, (long)n.OffTick, (int)n.Pitch)).ToList()).ToList(), NoteValue.Tpq);
            columns.Add(("Palestrina", t));
        }
        foreach (string part in (sets ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            var t = new Tally();
            List<List<(long, long, int)>>? piece = null; long crotchet = 1; string title = "";
            void Close() { if (piece is { Count: > 0 }) AddPiece(t, title, piece, crotchet); }
            foreach (string raw in File.ReadLines(part[(eq + 1)..]))
            {
                string[] f = raw.Split('|');
                if (f[0] == "P") { Close(); piece = new(); title = f[1]; crotchet = long.Parse(f[2]); }
                else if (f[0] == "V" && piece is not null) piece.Add(new List<(long, long, int)>());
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
        sb.AppendLine("## the lowest voice holds over a minim's start, a voice strikes a dissonance above it, the held note steps down");
        sb.AppendLine();
        sb.AppendLine("| | " + string.Join(" | ", columns.Select(c => c.Label)) + " |");
        sb.AppendLine("|---|" + string.Concat(columns.Select(_ => "---|")));
        void Row(string name, Func<Tally, string> f) => sb.AppendLine($"| {name} | " + string.Join(" | ", columns.Select(c => f(c.T))) + " |");
        string Share(Dictionary<string, long> d, string k) => d.Values.Sum() == 0 ? "-" : $"{100.0 * d.GetValueOrDefault(k) / d.Values.Sum():0.0}% ({d.GetValueOrDefault(k):N0})";
        Row("notes / such places / per 1,000 notes", t => $"{t.Notes:N0} / {t.Places:N0} / {1000.0 * t.Places / Math.Max(1, t.Notes):0.00}");
        foreach (string k in new[] { "semitone (minor second or minor ninth)", "whole tone (major second or major ninth)", "fourth", "tritone", "minor seventh", "major seventh" })
            Row($"struck interval above the held note: {k}", t => Share(t.ByInterval, k));
        foreach (string k in new[] { "semitone, within the octave", "semitone, a ninth or wider", "whole tone, within the octave", "whole tone, a ninth or wider" })
            Row($"of the seconds and ninths: {k}", t => Share(t.ByIntervalNear, k));
        foreach (string k in new[] { "striker is B flat", "striker is another note" })
            Row($"of the semitones: {k}", t => Share(t.FlatStriker, k));
        sb.AppendLine();
        foreach (var c in columns.Where(c => c.T.Examples.Count > 0))
        {
            sb.AppendLine($"## {c.Label}: the semitone places");
            sb.AppendLine();
            foreach (string e in c.T.Examples.Take(60)) sb.AppendLine("- " + e);
            sb.AppendLine();
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    private static void AddPiece(Tally t, string title, List<List<(long On, long Off, int Pitch)>> lines, long crotchet)
    {
        long minim = 2 * crotchet;
        t.Notes += lines.Sum(l => l.Count);
        for (int h = 0; h < lines.Count; h++)
        {
            var held = lines[h];
            for (int i = 0; i + 1 < held.Count; i++)
            {
                var n = held[i];
                // The held note steps down into the note that follows it at once.
                if (held[i + 1].On != n.Off || n.Pitch - held[i + 1].Pitch is not (1 or 2)) continue;
                for (long at = (n.On / minim + 1) * minim; at < n.Off; at += minim)
                {
                    // Prepared: struck a minim or more before; resolves within a semibreve.
                    if (at - n.On < minim || n.Off - at > 2 * minim) continue;
                    bool lowest = true;
                    var strikers = new List<int>();
                    for (int o = 0; o < lines.Count && lowest; o++)
                    {
                        if (o == h) continue;
                        foreach (var m in lines[o])
                        {
                            if (m.On > at) break;
                            if (m.Off <= at) continue;
                            if (m.Pitch < n.Pitch) { lowest = false; break; }
                            if (m.On == at) strikers.Add(m.Pitch);
                        }
                    }
                    if (!lowest) continue;
                    foreach (int s in strikers)
                    {
                        if (Kind(s - n.Pitch) is not string kind || s == n.Pitch) continue;
                        t.Places++;
                        t.ByInterval[kind] = t.ByInterval.GetValueOrDefault(kind) + 1;
                        int semis = (s - n.Pitch) % 12;
                        if (semis is 1 or 2)
                        {
                            string near = (semis == 1 ? "semitone, " : "whole tone, ") + (s - n.Pitch < 12 ? "within the octave" : "a ninth or wider");
                            t.ByIntervalNear[near] = t.ByIntervalNear.GetValueOrDefault(near) + 1;
                        }
                        if (semis == 1)
                        {
                            string flat = s % 12 == 10 ? "striker is B flat" : "striker is another note";
                            t.FlatStriker[flat] = t.FlatStriker.GetValueOrDefault(flat) + 1;
                            if (title.Length > 0)
                                t.Examples.Add($"{title}: bar {at / (4 * crotchet) + 1}, crotchet {at % (4 * crotchet) / crotchet + 1}: {Name(n.Pitch)} held, {Name(s)} struck, then {Name(held[i + 1].Pitch)}");
                        }
                    }
                }
            }
        }
    }
}

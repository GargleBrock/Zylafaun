using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (BAR_RHYTHM_CORPUS a corpus root, BAR_RHYTHM_OUT the report),
/// 2026-11-15, for ruling C130 (the clock is the bar and its beats alone): what one voice
/// does inside one semibreve bar in Palestrina. A bar's pattern is written as: H when a note
/// struck earlier is still held at the bar's start, r when the voice is silent there; then
/// the quaver places (0 to 7) where notes are struck in the bar; then > when the note
/// sounding at the bar's end is held on into the next bar. Counts how many different
/// patterns there are, how many cover most bars, and how much the engine's present rhythm
/// choices on a whole-bar frame note cover.
/// </summary>
public class BarRhythmCensusProbe
{
    [Fact]
    public void Census()
    {
        string? root = Environment.GetEnvironmentVariable("BAR_RHYTHM_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("BAR_RHYTHM_OUT") ?? "bar-rhythm.md";
        long bar = NoteValue.Semibreve, quaver = NoteValue.Tpq / 2;
        var counts = new Dictionary<string, long>();
        long silent = 0, sounding = 0;
        int movements = 0;
        foreach (var mov in CorpusLoader.LoadAll(root))
        {
            movements++;
            foreach (var voice in mov.Voices)
            {
                var notes = voice.Notes;
                if (notes.Count == 0) continue;
                long first = notes[0].OnTick / bar, last = (notes[^1].OffTick - 1) / bar;
                int i = 0;   // first note that could touch the bar
                for (long b = first; b <= last; b++)
                {
                    long start = b * bar, end = start + bar;
                    while (i < notes.Count && notes[i].OffTick <= start) i++;
                    var sb = new StringBuilder();
                    bool any = false, offLattice = false, sawOnset = false;
                    long soundingUntil = start;
                    for (int k = i; k < notes.Count && notes[k].OnTick < end; k++)
                    {
                        any = true;
                        var n = notes[k];
                        if (n.OnTick < start) sb.Append('H');
                        else
                        {
                            if (!sawOnset && sb.Length == 0 && n.OnTick > start) sb.Append('r');
                            long off = n.OnTick - start;
                            if (off % quaver != 0) offLattice = true;
                            if (sawOnset) sb.Append(',');
                            sb.Append(off / quaver);
                            sawOnset = true;
                        }
                        soundingUntil = Math.Max(soundingUntil, n.OffTick);
                    }
                    if (!any) { silent++; continue; }
                    sounding++;
                    if (soundingUntil > end) sb.Append('>');
                    string key = offLattice ? "(a note struck off the quaver places)" : sb.ToString();
                    counts[key] = counts.GetValueOrDefault(key) + 1;
                }
            }
        }

        // What the engine's choices on a whole-bar frame note can write today: one note;
        // two equal; four equal; a rest then a note tied over; two notes, the second tied
        // over; a rest then a note; a held note, then a note at the half bar tied over.
        var today = new HashSet<string> { "0", "0,4", "0,2,4,6", "r4>", "0,4>", "r4", "H4>" };
        var ordered = counts.OrderByDescending(kv => kv.Value).ToList();
        var o = new StringBuilder();
        o.AppendLine($"{movements} movements; {sounding:N0} bars of one voice with sound in them ({silent:N0} silent bars between a voice's first and last note left out).");
        o.AppendLine($"{ordered.Count:N0} different patterns.");
        long run = 0; int n90 = 0, n95 = 0, n99 = 0;
        for (int k = 0; k < ordered.Count; k++)
        {
            run += ordered[k].Value;
            if (n90 == 0 && run >= 0.90 * sounding) n90 = k + 1;
            if (n95 == 0 && run >= 0.95 * sounding) n95 = k + 1;
            if (n99 == 0 && run >= 0.99 * sounding) n99 = k + 1;
        }
        o.AppendLine($"The commonest {n90} patterns cover 90% of the bars, {n95} cover 95%, {n99} cover 99%.");
        long covered = ordered.Where(kv => today.Contains(kv.Key)).Sum(kv => kv.Value);
        o.AppendLine($"The engine's present choices on a whole-bar frame note ({string.Join("  ", today)}) cover {100.0 * covered / sounding:0.0}% of the bars.");
        o.AppendLine();
        o.AppendLine("| pattern | bars | share | running total | engine can write it today |");
        o.AppendLine("|---|---|---|---|---|");
        run = 0;
        foreach (var kv in ordered.Take(60))
        {
            run += kv.Value;
            o.AppendLine($"| {kv.Key} | {kv.Value:N0} | {100.0 * kv.Value / sounding:0.0}% | {100.0 * run / sounding:0.0}% | {(today.Contains(kv.Key) ? "yes" : "")} |");
        }
        File.WriteAllText(outPath, o.ToString());
    }

    /// <summary>
    /// 2026-11-15, his "rhythm ... needs to be as plastic as the choice of pitches. The two must
    /// work together": the table a note-by-note choice would draw from. For every note of the
    /// corpus, by the place in the semibreve bar where it is struck: how long it is, and (for
    /// a note struck while another voice holds) how often it is dissonant with a held note at
    /// that place and length. BAR_RHYTHM_CORPUS, NOTE_BY_PLACE_OUT.
    /// </summary>
    [Fact]
    public void NoteLengthByPlace()
    {
        string? root = Environment.GetEnvironmentVariable("BAR_RHYTHM_CORPUS");
        string? outPath = Environment.GetEnvironmentVariable("NOTE_BY_PLACE_OUT");
        if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(outPath)) return;
        long q = NoteValue.Tpq;
        string[] places = { "the bar's start", "the second crotchet", "the bar's middle", "the fourth crotchet", "off the crotchet" };
        string[] lengths = { "quaver or shorter", "crotchet", "dotted crotchet", "minim", "dotted minim", "semibreve", "dotted semibreve", "breve or longer" };
        var count = new long[places.Length, lengths.Length];
        var struckAgainstHeld = new long[places.Length, lengths.Length];
        var dissonant = new long[places.Length, lengths.Length];
        foreach (var mov in CorpusLoader.LoadAll(root))
            for (int a = 0; a < mov.Voices.Count; a++)
                foreach (var n in mov.Voices[a].Notes)
                {
                    long at = n.OnTick % (4 * q);
                    int place = at == 0 ? 0 : at == q ? 1 : at == 2 * q ? 2 : at == 3 * q ? 3 : 4;
                    long len = n.OffTick - n.OnTick;
                    int length = len <= q / 2 ? 0 : len <= q ? 1 : len <= 3 * q / 2 ? 2 : len <= 2 * q ? 3 : len <= 3 * q ? 4
                        : len <= 4 * q ? 5 : len <= 6 * q ? 6 : 7;
                    count[place, length]++;
                    int lowest = n.Pitch;
                    foreach (var ov in mov.Voices) if (ov.NoteAt(n.OnTick) is { } x && x.Pitch < lowest) lowest = x.Pitch;
                    bool anyHeld = false, clash = false;
                    for (int b = 0; b < mov.Voices.Count; b++)
                    {
                        if (b == a || mov.Voices[b].NoteAt(n.OnTick) is not { } held || held.OnTick >= n.OnTick) continue;
                        anyHeld = true;
                        int iv = Math.Abs(n.Pitch - held.Pitch) % 12;
                        if (iv is 1 or 2 or 6 or 10 or 11 || (iv == 5 && Math.Min(n.Pitch, held.Pitch) == lowest)) clash = true;
                    }
                    if (anyHeld) { struckAgainstHeld[place, length]++; if (clash) dissonant[place, length]++; }
                }
        var o = new StringBuilder();
        o.AppendLine("How long a note is, by the place in the bar where it is struck (share of the notes struck at that place):");
        o.AppendLine();
        o.AppendLine("| struck on | notes | " + string.Join(" | ", lengths) + " |");
        o.AppendLine("|---|---|" + string.Concat(lengths.Select(_ => "---|")));
        for (int p = 0; p < places.Length; p++)
        {
            long total = 0;
            for (int l = 0; l < lengths.Length; l++) total += count[p, l];
            o.AppendLine($"| {places[p]} | {total:N0} | " + string.Join(" | ", Enumerable.Range(0, lengths.Length)
                .Select(l => total == 0 ? "-" : $"{100.0 * count[p, l] / total:0.0}%")) + " |");
        }
        o.AppendLine();
        o.AppendLine("Of the notes struck while another voice holds: the share dissonant with a held note, by place and length (blank under 200 notes):");
        o.AppendLine();
        o.AppendLine("| struck on | " + string.Join(" | ", lengths) + " |");
        o.AppendLine("|---|" + string.Concat(lengths.Select(_ => "---|")));
        for (int p = 0; p < places.Length; p++)
            o.AppendLine($"| {places[p]} | " + string.Join(" | ", Enumerable.Range(0, lengths.Length)
                .Select(l => struckAgainstHeld[p, l] < 200 ? "" : $"{100.0 * dissonant[p, l] / struckAgainstHeld[p, l]:0}%")) + " |");
        File.WriteAllText(outPath, o.ToString());
    }
}

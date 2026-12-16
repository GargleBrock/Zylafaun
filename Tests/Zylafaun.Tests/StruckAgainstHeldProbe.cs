using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (STRUCK_HELD_SETS = "label=path;label=path" note files of
/// MelodyLineDumpProbe's form, STRUCK_HELD_CORPUS a corpus root, STRUCK_HELD_OUT), 2026-11-15,
/// his "measure it and fit that price to his figure": a note STRUCK while another voice HOLDS
/// a note struck earlier — how often it is dissonant with the held note, by the struck note's
/// length and its place in the semibreve bar, and how the dissonant ones are reached and
/// left. The same counts as MovingAgainstHeldProbe makes for the corpus, here for written
/// pieces beside it. In a written piece only the WRITTEN voices' strikes are counted (the
/// given line's are not the engine's choice); what they strike against may be any voice.
/// </summary>
public class StruckAgainstHeldProbe
{
    private sealed class Tally
    {
        public readonly Dictionary<string, (long Dissonant, long All)> Cells = new();
        public readonly Dictionary<string, Dictionary<string, long>> Figures = new();
        public void Add(string cell, bool dissonant)
        {
            var c = Cells.GetValueOrDefault(cell);
            Cells[cell] = (c.Dissonant + (dissonant ? 1 : 0), c.All + 1);
        }
        public void AddFigure(string cell, string figure)
        {
            if (!Figures.TryGetValue(cell, out var d)) Figures[cell] = d = new Dictionary<string, long>();
            d[figure] = d.GetValueOrDefault(figure) + 1;
        }
    }

    [Fact]
    public void Measure()
    {
        string? sets = Environment.GetEnvironmentVariable("STRUCK_HELD_SETS");
        string? corpus = Environment.GetEnvironmentVariable("STRUCK_HELD_CORPUS");
        if (string.IsNullOrEmpty(sets) && string.IsNullOrEmpty(corpus)) return;
        string outPath = Environment.GetEnvironmentVariable("STRUCK_HELD_OUT") ?? "struck-held.md";
        var columns = new List<(string Label, Tally T)>();

        if (!string.IsNullOrEmpty(corpus))
        {
            var t = new Tally();
            foreach (var mov in MeasuredCorpusByMode.Load(corpus))
                AddPiece(t, mov.Voices.Select(v => v.Notes.Select(n => (n.OnTick, n.OffTick, n.Pitch)).ToList()).ToList(),
                    counted: null, NoteValue.Tpq);
            columns.Add(("Palestrina", t));
        }
        foreach (string part in (sets ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            var t = new Tally();
            List<List<(long, long, int)>>? piece = null; List<bool>? written = null; long crotchet = 1;
            void Close() { if (piece is { Count: > 0 }) AddPiece(t, piece, written, crotchet); }
            foreach (string raw in File.ReadLines(part[(eq + 1)..]))
            {
                string[] f = raw.Split('|');
                if (f[0] == "P") { Close(); piece = new(); written = new(); crotchet = long.Parse(f[2]); }
                else if (f[0] == "V" && piece is not null) { piece.Add(new()); written!.Add(f[1] != "given"); }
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
        sb.AppendLine("A note STRUCK while another voice HOLDS a note struck earlier: how often it is dissonant with a held note.");
        sb.AppendLine();
        sb.AppendLine("| struck note | " + string.Join(" | ", columns.Select(c => c.Label)) + " |");
        sb.AppendLine("|---|" + string.Concat(columns.Select(_ => "---|")));
        foreach (string cell in columns.SelectMany(c => c.T.Cells.Keys).Distinct().OrderBy(k => k, StringComparer.Ordinal))
            sb.AppendLine($"| {cell} | " + string.Join(" | ", columns.Select(c =>
                c.T.Cells.TryGetValue(cell, out var v) && v.All > 0 ? $"{100.0 * v.Dissonant / v.All:0.0}% of {v.All:N0}" : "-")) + " |");
        sb.AppendLine();
        sb.AppendLine("How the dissonant ones are reached and left:");
        sb.AppendLine();
        foreach (string cell in columns.SelectMany(c => c.T.Figures.Keys).Distinct().OrderBy(k => k, StringComparer.Ordinal))
        {
            sb.AppendLine($"| {cell} | " + string.Join(" | ", columns.Select(c => c.Label)) + " |");
            sb.AppendLine("|---|" + string.Concat(columns.Select(_ => "---|")));
            foreach (string figure in columns.Where(c => c.T.Figures.ContainsKey(cell)).SelectMany(c => c.T.Figures[cell].Keys).Distinct()
                         .OrderByDescending(fg => columns[0].T.Figures.TryGetValue(cell, out var d0) ? d0.GetValueOrDefault(fg) : 0))
                sb.AppendLine($"| {figure} | " + string.Join(" | ", columns.Select(c =>
                    c.T.Figures.TryGetValue(cell, out var d) && d.Values.Sum() > 0
                        ? $"{100.0 * d.GetValueOrDefault(figure) / d.Values.Sum():0.0}%" : "-")) + " |");
            sb.AppendLine();
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>
    /// 2026-11-15, his audit of the "Ten percent test" pieces (B natural sounding against B
    /// flat; a dissonant crotchet struck by two voices at once). Counted in the corpus
    /// (AUDIT_CORPUS a corpus root, AUDIT_OUT the report): of the notes struck on pitch class
    /// B or B flat, how many are struck while another voice sounds the other of the two; and
    /// of the dissonant crotchets on the second or fourth crotchet, how many are struck
    /// together with another voice on the same pitch class.
    /// </summary>
    [Fact]
    public void AuditCounts()
    {
        string? corpus = Environment.GetEnvironmentVariable("AUDIT_CORPUS");
        string? outPath = Environment.GetEnvironmentVariable("AUDIT_OUT");
        if (string.IsNullOrEmpty(corpus) || string.IsNullOrEmpty(outPath)) return;
        long tpq = NoteValue.Tpq;
        long bNotes = 0, bClash = 0, bClashStruckTogether = 0, weakDissonant = 0, weakDoubled = 0;
        // His ruling 2026-11-15 ("refuse seconds or tritones between the bottom two voices"):
        // at every moment a note is struck, the interval between the two lowest sounding
        // notes — a second (1 or 2 semitones), a tritone (any octave), by how it arose.
        long moments = 0, lowSecond = 0, lowTritone = 0, lowSecondStruckTogether = 0, lowSecondHeldLower = 0, lowSecondHeldUpper = 0;
        foreach (var mov in MeasuredCorpusByMode.Load(corpus))
        {
            var ticks = new SortedSet<long>();
            foreach (var v in mov.Voices) foreach (var n in v.Notes) ticks.Add(n.OnTick);
            foreach (long tick in ticks)
            {
                (int Pitch, long On)? lo = null, next = null;
                foreach (var v in mov.Voices)
                {
                    if (v.NoteAt(tick) is not { } x) continue;
                    var cur = (x.Pitch, x.OnTick);
                    if (lo is null || cur.Pitch < lo.Value.Pitch) { next = lo; lo = cur; }
                    else if (next is null || cur.Pitch < next.Value.Pitch) next = cur;
                }
                if (lo is null || next is null) continue;
                moments++;
                int d = next.Value.Pitch - lo.Value.Pitch;
                if (d % 12 == 6) lowTritone++;
                if (d is 1 or 2)
                {
                    lowSecond++;
                    if (lo.Value.On == tick && next.Value.On == tick) lowSecondStruckTogether++;
                    else if (lo.Value.On < tick && next.Value.On == tick) lowSecondHeldLower++;
                    else if (next.Value.On < tick && lo.Value.On == tick) lowSecondHeldUpper++;
                }
            }
        }
        string lowLine = $"Moments a note is struck with two or more voices sounding: {moments:N0}; the two lowest a second apart: {lowSecond:N0} ({100.0 * lowSecond / Math.Max(1, moments):0.00}%) — both struck together {lowSecondStruckTogether:N0}, the lower held and the upper struck {lowSecondHeldLower:N0}, the upper held and the lower struck {lowSecondHeldUpper:N0}; the two lowest a tritone apart (any octave): {lowTritone:N0} ({100.0 * lowTritone / Math.Max(1, moments):0.00}%).\n";
        foreach (var mov in MeasuredCorpusByMode.Load(corpus))
            for (int a = 0; a < mov.Voices.Count; a++)
                foreach (var n in mov.Voices[a].Notes)
                {
                    int pc = ((n.Pitch % 12) + 12) % 12;
                    if (pc is 10 or 11)
                    {
                        bNotes++;
                        bool clash = false, together = false;
                        for (int b = 0; b < mov.Voices.Count; b++)
                            if (b != a && mov.Voices[b].NoteAt(n.OnTick) is { } o && ((o.Pitch % 12) + 12) % 12 == (pc == 10 ? 11 : 10))
                            { clash = true; if (o.OnTick == n.OnTick) together = true; }
                        if (clash) bClash++;
                        if (together) bClashStruckTogether++;
                    }
                    if (n.OffTick - n.OnTick > tpq || n.OnTick % (2 * tpq) != tpq) continue;
                    int lowest = n.Pitch;
                    foreach (var ov in mov.Voices) if (ov.NoteAt(n.OnTick) is { } x && x.Pitch < lowest) lowest = x.Pitch;
                    bool dissonant = false, doubled = false;
                    for (int b = 0; b < mov.Voices.Count; b++)
                    {
                        if (b == a || mov.Voices[b].NoteAt(n.OnTick) is not { } o) continue;
                        int iv = Math.Abs(n.Pitch - o.Pitch) % 12;
                        if (o.OnTick < n.OnTick && (iv is 1 or 2 or 6 or 10 or 11 || (iv == 5 && Math.Min(n.Pitch, o.Pitch) == lowest))) dissonant = true;
                        if (o.OnTick == n.OnTick && iv == 0) doubled = true;
                    }
                    if (dissonant) { weakDissonant++; if (doubled) weakDoubled++; }
                }
        File.WriteAllText(outPath, lowLine +
            $"Notes struck on B or B flat: {bNotes:N0}; struck while another voice sounds the other of the two: {bClash:N0} ({100.0 * bClash / Math.Max(1, bNotes):0.000}%); of those, both struck at the same moment: {bClashStruckTogether:N0}.\n"
            + $"Dissonant crotchets on the second or fourth crotchet (dissonant with a held note): {weakDissonant:N0}; struck together with another voice on the same pitch class: {weakDoubled:N0} ({100.0 * weakDoubled / Math.Max(1, weakDissonant):0.00}%).\n");
    }

    private static void AddPiece(Tally t, List<List<(long On, long Off, int Pitch)>> voices, List<bool>? counted, long tpq)
    {
        (long On, long Off, int Pitch)? At(List<(long On, long Off, int Pitch)> v, long tick)
        {
            int lo = 0, hi = v.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (v[mid].Off <= tick) lo = mid + 1; else if (v[mid].On > tick) hi = mid - 1; else return v[mid];
            }
            return null;
        }
        for (int a = 0; a < voices.Count; a++)
        {
            if (counted is not null && !counted[a]) continue;
            var notes = voices[a];
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                long len = n.Off - n.On;
                string length = len <= tpq / 2 ? "1 quaver or shorter" : len <= tpq ? "2 crotchet"
                    : len <= 2 * tpq ? "3 minim" : "4 longer than a minim";
                string beat = n.On % (4 * tpq) == 0 ? "1 on the bar's start"
                    : n.On % (2 * tpq) == 0 ? "2 on the bar's middle"
                    : n.On % tpq == 0 ? "3 on the second or fourth crotchet" : "4 off the crotchet";
                int lowest = n.Pitch;
                foreach (var ov in voices) if (At(ov, n.On) is { } x && x.Pitch < lowest) lowest = x.Pitch;
                bool anyHeld = false, dissonant = false, givenHolds = false, writtenHolds = false;
                int struckWith = 0;
                for (int b = 0; b < voices.Count; b++)
                    if (b != a && At(voices[b], n.On) is { } together && together.On == n.On) struckWith++;
                for (int b = 0; b < voices.Count; b++)
                {
                    if (b == a || At(voices[b], n.On) is not { } held || held.On >= n.On) continue;
                    anyHeld = true;
                    if (counted is not null && !counted[b]) givenHolds = true; else writtenHolds = true;
                    int iv = Math.Abs(n.Pitch - held.Pitch) % 12;
                    if (iv is 1 or 2 or 6 or 10 or 11) dissonant = true;
                    if (iv == 5 && Math.Min(n.Pitch, held.Pitch) == lowest) dissonant = true;
                }
                if (!anyHeld) continue;
                // 2026-11-17 (the long dissonant note on the bar's start): who holds under a
                // long note struck there, and whether a holder steps down while it sounds.
                if (length.StartsWith("4") && beat.StartsWith("1"))
                {
                    if (counted is not null)
                        t.Add($"8 long note on the bar's start, held by {(givenHolds && writtenHolds ? "the given line and a written voice" : givenHolds ? "the given line only" : "a written voice only")}", dissonant);
                    bool holderStepsDown = false;
                    for (int b = 0; b < voices.Count && !holderStepsDown; b++)
                    {
                        if (b == a || At(voices[b], n.On) is not { } held || held.On >= n.On || held.Off >= n.Off) continue;
                        if (At(voices[b], held.Off) is { } after && after.On == held.Off && held.Pitch - after.Pitch is 1 or 2)
                            holderStepsDown = true;
                    }
                    t.Add($"9 long note on the bar's start, {(holderStepsDown ? "a holder steps down while it sounds" : "no holder steps down while it sounds")}", dissonant);
                }
                t.Add($"{length}, all places", dissonant);
                t.Add($"{length}, {beat}", dissonant);
                if (length == "2 crotchet" && beat.StartsWith("3"))
                {
                    if (counted is not null) t.Add($"5 weak crotchet, held by {(givenHolds && writtenHolds ? "the given line and a written voice" : givenHolds ? "the given line only" : "a written voice only")}", dissonant);
                    t.Add($"6 weak crotchet, {struckWith} other voice(s) strike with it", dissonant);
                    int? stepBy = i > 0 && notes[i - 1].Off == n.On ? n.Pitch - notes[i - 1].Pitch : null;
                    t.Add($"7 weak crotchet, {(stepBy is int sb && Math.Abs(sb) is 1 or 2 ? "reached by step" : stepBy == 0 ? "the same note again" : stepBy is null ? "after a rest" : "reached by leap")}", dissonant);
                }
                if (!dissonant) continue;
                int? inBy = i > 0 && notes[i - 1].Off == n.On ? n.Pitch - notes[i - 1].Pitch : null;
                int? outBy = i + 1 < notes.Count && notes[i + 1].On == n.Off ? notes[i + 1].Pitch - n.Pitch : null;
                bool stepIn = inBy is int x1 && Math.Abs(x1) is 1 or 2;
                bool stepOut = outBy is int x2 && Math.Abs(x2) is 1 or 2;
                string figure =
                    stepIn && stepOut && Math.Sign(inBy!.Value) == Math.Sign(outBy!.Value) ? "passing note"
                    : stepIn && stepOut ? (inBy!.Value < 0 ? "lower neighbour" : "upper neighbour")
                    : stepIn && outBy is null ? "step in, not left by step: a rest follows"
                    : stepIn && outBy == 0 ? "step in, not left by step: the same note again"
                    : stepIn && inBy < 0 && outBy is -3 or -4 ? "step in, not left by step: step down in, third down out"
                    : stepIn ? "step in, not left by step: another leap out"
                    : stepOut ? "not reached by step, step out"
                    : "neither by step";
                t.AddFigure($"dissonant {length[2..]}s", figure);
                if (length == "2 crotchet" && figure == "lower neighbour")
                    t.AddFigure("lower neighbour crotchets, struck on", n.On % (4 * tpq) == tpq ? "the second crotchet"
                        : n.On % (4 * tpq) == 3 * tpq ? "the fourth crotchet" : "another place");
                if (counted is not null && length == "2 crotchet" && figure.Contains("neighbour"))
                {
                    // Which voice the neighbour is dissonant with: the given line, a written
                    // voice above the striker in the file's order, or one below it.
                    bool vsGiven = false, vsWritten = false;
                    for (int b = 0; b < voices.Count; b++)
                    {
                        if (b == a || At(voices[b], n.On) is not { } h2 || h2.On >= n.On) continue;
                        int iv2 = Math.Abs(n.Pitch - h2.Pitch) % 12;
                        if (!(iv2 is 1 or 2 or 6 or 10 or 11 || (iv2 == 5 && Math.Min(n.Pitch, h2.Pitch) == lowest))) continue;
                        if (!counted[b]) vsGiven = true; else vsWritten = true;
                    }
                    t.AddFigure("neighbour crotchets, dissonant with", vsGiven && vsWritten ? "both" : vsGiven ? "the given line" : "a written voice");
                    t.AddFigure("neighbour crotchets, struck on", n.On % (4 * tpq) == tpq ? "the second crotchet" : "the fourth crotchet");
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C152 (2026-11-22, his "never run tests on one mode only. Every mode, both
/// authentic and plagal"): the measuring programs compare our pieces of one mode with
/// Palestrina's movements of that mode, never with his whole corpus.
///
/// MEASURE_CORPUS_MODE = Dorian, Phrygian, Lydian, Mixolydian, Aeolian or Ionian keeps his
/// movements of that mode only (the mode by the final and the signature, the corpus
/// model's own mapping). Unset = the whole corpus.
///
/// MEASURE_CORPUS_AMBITUS = authentic or plagal keeps, of those, the movements whose TENOR
/// lies that way against the final (the session's reading, to be ruled by him): the
/// tenor is the voice the corpus tool's compass battery takes (the voice the source names
/// tenor; else the internal voice nearest the bottom); the measure is the count of
/// semitones from the tenor's lowest note up to the first note of the final's pitch name
/// at or above it. 0 = the final is the tenor's lowest note; 2 = the tenor goes one whole
/// tone below its final; 5 = a fourth below. A movement counts as authentic when that
/// count is below MEASURE_CORPUS_PLAGAL_FROM (default 3: the final or at most a whole tone
/// below it), as plagal from there up to a fifth below (3 to 7), and as neither from
/// MEASURE_CORPUS_NEITHER_FROM (default 8: the tenor never reaches the final below it).
/// Measured 2026-11-22 (CorpusTenorAgainstFinalProbe), authentic / plagal / neither:
/// Dorian 216 / 122 / 22, Phrygian 57 / 52 / 8, Lydian 97 / 70 / 7, Mixolydian 244 / 85 / 17.
/// MEASURE_CORPUS_TENOR_LOW = p10 reads the tenor's duration-weighted 10th percentile
/// pitch instead of its lowest note.
/// </summary>
internal static class MeasuredCorpusByMode
{
    /// <summary>Ruling C152: the agent's mode by one of its eight names — Dorian,
    /// Hypodorian, Phrygian, Hypophrygian, Lydian, Hypolydian, Mixolydian, Hypomixolydian —
    /// on its untransposed final. Null or empty = no mode named (the agent's default,
    /// Dorian on D); any other name stops the run.</summary>
    internal static Zylafaun.Models.ChantModeSignature? AgentMode(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        bool plagal = name.StartsWith("Hypo", StringComparison.OrdinalIgnoreCase);
        var ambitus = plagal ? Zylafaun.Models.ModeAmbitus.Plagal : Zylafaun.Models.ModeAmbitus.Authentic;
        return (plagal ? name[4..] : name).ToLowerInvariant() switch
        {
            "dorian" => new(1, 0, Zylafaun.Models.ChantMode.Dorian, ambitus),
            "phrygian" => new(2, 0, Zylafaun.Models.ChantMode.Phrygian, ambitus),
            "lydian" => new(3, 0, Zylafaun.Models.ChantMode.Lydian, ambitus),
            "mixolydian" => new(4, 0, Zylafaun.Models.ChantMode.Mixolydian, ambitus),
            _ => throw new InvalidOperationException($"'{name}' is not one of the agent's eight modes."),
        };
    }

    /// <summary>The tenor against the final: the semitones from the tenor's lowest note
    /// (and from its 10th percentile pitch) up to the first note of the final's pitch name
    /// at or above it, and the tenor's whole span. Null where the movement has no tenor.</summary>
    internal static (int UpFromLowest, int UpFromP10, int Span)? TenorAgainstFinal(Movement mov)
    {
        // The corpus tool's own reading of the tenor (VoiceCompass.Analyze, which this test
        // project does not compile): the voice the source names tenor, the lowest sounding
        // of several; where none is named, the internal voice nearest the bottom.
        var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
        int n = voices.Count;
        static string Plain(string name) => new string(name.Where(char.IsLetter).ToArray()).ToLowerInvariant();
        var named = Enumerable.Range(0, n).Where(i => Plain(voices[i].Name) == "tenor").ToList();
        int t;
        if (named.Count > 0) t = named.Max();
        else if (n >= 3) t = n - 2;
        else return null;

        long lastOn = voices.SelectMany(v => v.Notes).Max(x => x.OnTick);
        var closing = voices.Select(v => v.NoteAt(lastOn + 1)).Where(x => x != null).Select(x => x!.Pitch).ToList();
        if (closing.Count == 0) return null;
        int final = closing.Min();

        var notes = voices[t].Notes;
        int low = notes.Min(x => x.Pitch), high = notes.Max(x => x.Pitch);
        long total = notes.Sum(x => x.OffTick - x.OnTick), run = 0;
        int p10 = low;
        foreach (var note in notes.OrderBy(x => x.Pitch))
        {
            run += note.OffTick - note.OnTick;
            if (run * 10 >= total) { p10 = note.Pitch; break; }
        }
        int Up(int from) => (((final - from) % 12) + 12) % 12;
        return (Up(low), Up(p10), high - low);
    }

    /// <summary>The final's pitch class as the corpus tool reads it: the lowest note of the
    /// concluding sonority, sampled at the last attack anywhere. The loader leaves it unset.</summary>
    internal static void SetFinal(Movement mov)
    {
        if (mov.FinalPc >= 0) return;
        var notes = mov.Voices.SelectMany(v => v.Notes).ToList();
        if (notes.Count == 0) return;
        long lastOn = notes.Max(n => n.OnTick);
        var closing = mov.Voices.Select(v => v.NoteAt(lastOn + 1)).Where(n => n != null)
            .Select(n => n!.Pitch).OrderBy(p => p).ToList();
        mov.FinalPc = closing.Count > 0 ? ((closing[0] % 12) + 12) % 12 : 0;
    }

    internal static bool? IsPlagal(Movement mov)
    {
        if (TenorAgainstFinal(mov) is not { } tenor) return null;
        int from = int.TryParse(Environment.GetEnvironmentVariable("MEASURE_CORPUS_PLAGAL_FROM"), out int f) ? f : 3;
        int neitherFrom = int.TryParse(Environment.GetEnvironmentVariable("MEASURE_CORPUS_NEITHER_FROM"), out int nf) ? nf : 8;
        int up = Environment.GetEnvironmentVariable("MEASURE_CORPUS_TENOR_LOW") == "p10" ? tenor.UpFromP10 : tenor.UpFromLowest;
        // 8 to 11: the tenor's lowest note lies a tone to a third ABOVE the final below it,
        // so the tenor never reaches that final; counted as neither (about 4% of his movements).
        if (up >= neitherFrom) return null;
        return up >= from;
    }

    /// <summary>His movements, the whole corpus or the part the two switches name.</summary>
    public static List<Movement> Load(string corpus)
    {
        var all = CorpusLoader.LoadAll(corpus);
        string? mode = Environment.GetEnvironmentVariable("MEASURE_CORPUS_MODE");
        string? ambitus = Environment.GetEnvironmentVariable("MEASURE_CORPUS_AMBITUS");
        if (string.IsNullOrEmpty(mode) && string.IsNullOrEmpty(ambitus)) return all;
        foreach (var mov in all) SetFinal(mov);
        IEnumerable<Movement> kept = all;
        if (!string.IsNullOrEmpty(mode))
            kept = kept.Where(m => string.Equals(m.Mode, mode, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(ambitus))
        {
            bool wantPlagal = ambitus.Equals("plagal", StringComparison.OrdinalIgnoreCase);
            if (!wantPlagal && !ambitus.Equals("authentic", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"MEASURE_CORPUS_AMBITUS '{ambitus}' is neither authentic nor plagal.");
            kept = kept.Where(m => IsPlagal(m) == wantPlagal);
        }
        var list = kept.ToList();
        if (list.Count == 0)
            throw new InvalidOperationException($"No movement of Palestrina's is of mode '{mode}' {ambitus}.");
        return list;
    }
}

/// <summary>
/// Measures, mode by mode, where Palestrina's tenor lies against the final, so that his
/// authentic movements can be told from his plagal ones (ruling C152). Run with
/// TENOR_FINAL_CORPUS = the corpus folder and TENOR_FINAL_OUT = the report file.
/// </summary>
public class CorpusTenorAgainstFinalProbe
{
    [Fact]
    public void Measure()
    {
        string? corpus = Environment.GetEnvironmentVariable("TENOR_FINAL_CORPUS");
        string? outPath = Environment.GetEnvironmentVariable("TENOR_FINAL_OUT");
        if (string.IsNullOrEmpty(corpus) || string.IsNullOrEmpty(outPath)) return;

        var all = CorpusLoader.LoadAll(corpus);
        var byMode = new SortedDictionary<string, (int[] Lowest, int[] P10, List<int> Spans, int NoTenor, int Count)>();
        foreach (var mov in all)
        {
            MeasuredCorpusByMode.SetFinal(mov);
            if (!byMode.TryGetValue(mov.Mode, out var t)) t = (new int[12], new int[12], new List<int>(), 0, 0);
            t.Count++;
            if (MeasuredCorpusByMode.TenorAgainstFinal(mov) is { } tenor)
            {
                t.Lowest[tenor.UpFromLowest]++;
                t.P10[tenor.UpFromP10]++;
                t.Spans.Add(tenor.Span);
            }
            else t.NoTenor++;
            byMode[mov.Mode] = t;
        }

        var sb = new StringBuilder();
        sb.AppendLine("# Palestrina's tenor against the final, by mode");
        sb.AppendLine();
        sb.AppendLine("Each cell: the number of movements whose tenor's lowest note lies that many semitones BELOW the first note of the final's pitch name at or above it (0 = the final is the tenor's lowest note; 2 = a whole tone below; 5 = a fourth below; 7 = a fifth below).");
        foreach (var (label, pick) in new (string, Func<(int[] Lowest, int[] P10, List<int> Spans, int NoTenor, int Count), int[]>)[]
                 { ("by the tenor's lowest note", t => t.Lowest), ("by the tenor's 10th percentile pitch, weighted by duration", t => t.P10) })
        {
            sb.AppendLine();
            sb.AppendLine($"## {label}");
            sb.AppendLine();
            sb.AppendLine("| mode | movements | no tenor | " + string.Join(" | ", Enumerable.Range(0, 12)) + " | median span of the tenor |");
            sb.AppendLine("|---|---|---|" + string.Concat(Enumerable.Repeat("---|", 12)) + "---|");
            foreach (var (mode, t) in byMode)
            {
                var spans = t.Spans.OrderBy(x => x).ToList();
                sb.AppendLine($"| {mode} | {t.Count} | {t.NoTenor} | " + string.Join(" | ", pick(t)) + $" | {(spans.Count > 0 ? spans[spans.Count / 2] : 0)} |");
            }
        }
        File.WriteAllText(outPath, sb.ToString());
    }
}

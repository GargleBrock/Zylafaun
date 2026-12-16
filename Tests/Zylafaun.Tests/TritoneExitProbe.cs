using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// His rule of 2026-11-25 (C156 fifth amendment), put over the diminished triad: "neither
/// member of the tritone may leave the tritone by leap. Neither may they move in parallel.
/// How far off is that rule from his? Build and measure that." This measures how every tritone
/// standing between two voices is left, on Palestrina's movements and on the program's pieces,
/// with one piece of code.
///
/// A TRITONE = two voices sounding notes six semitones apart in any octave, from the moment both
/// sound until the first of the two notes ends (a note struck again on the same pitch with no
/// rest between continues it). At that moment each of the two voices either STAYS (its note
/// sounds on), RESTS (no note within a crotchet), or MOVES to its next note. The rule's two
/// parts: (1) no voice that moves there moves by more than a tone; (2) the two do not move
/// there together in the same direction.
///
/// TRITONE_EXIT_OUT = the report file (the probe runs only when it is set);
/// TRITONE_EXIT_CORPUS = the corpus folder (MEASURE_CORPUS_MODE and MEASURE_CORPUS_AMBITUS keep
/// one mode, as for every C152 measurement); TRITONE_EXIT_HIS_VOICES = 4 (default) keeps his
/// four-voice movements, "all" keeps every movement; TRITONE_EXIT_SETS = label=path;label=path,
/// the program's pieces as SilentFrameProbe's SILENT_FRAME_DUMP writes them.
/// </summary>
public class TritoneExitProbe
{
    private sealed record Segment(int Pitch, long Start, long End);

    private sealed record Tritone(string Context, string Voicing, int LowerMove, int UpperMove, bool LowerMoves, bool UpperMoves,
        bool LowerRests, bool UpperRests, long Length);

    private const string InDiminished = "in a complete diminished triad";
    private const string OverLowest = "its lower note is the lowest note sounding";
    private const string AboveLowest = "both notes above the lowest note, no complete diminished triad";

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("TRITONE_EXIT_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("TRITONE_EXIT_CORPUS") ?? "";
        string sets = Environment.GetEnvironmentVariable("TRITONE_EXIT_SETS") ?? "";
        bool allVoiceCounts = Environment.GetEnvironmentVariable("TRITONE_EXIT_HIS_VOICES") == "all";

        var columns = new List<(string Label, Dictionary<string, double> Values)>();
        if (corpus.Length > 0)
        {
            var his = MeasuredCorpusByMode.Load(corpus)
                .Where(m => allVoiceCounts || m.Voices.Count(v => v.Notes.Count > 0) == 4).ToList();
            columns.Add(("Palestrina", Figures(his)));
        }
        foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            columns.Add((part[..eq].Trim(), Figures(TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim()))));
        }
        File.WriteAllText(outPath, Report(columns));
    }

    private static Dictionary<string, double> Figures(List<Movement> movements)
    {
        var all = new List<Tritone>();
        int diminishedRuns = 0;
        long triadTime = 0, diminishedTime = 0;
        foreach (var mov in movements)
        {
            mov.AssignVoicePositions();
            var slices = SonorityAnalyzer.BuildSlices(mov);
            if (slices.Count == 0) continue;
            triadTime += slices.Where(s => s.IsTriad).Sum(s => s.Dur);
            diminishedTime += slices.Where(s => s.IsTriad && s.Quality == "dim").Sum(s => s.Dur);
            for (int i = 0; i < slices.Count; i++)
            {
                if (!(slices[i].IsTriad && slices[i].Quality == "dim")) continue;
                bool continues = i > 0 && slices[i - 1].ContiguousWith(slices[i]) && slices[i - 1].IsTriad
                    && slices[i - 1].Quality == "dim" && slices[i - 1].RootPc == slices[i].RootPc;
                if (!continues) diminishedRuns++;
            }
            var voices = mov.Voices.Where(v => v.Notes.Count > 0).Select(Segments).ToList();
            for (int a = 0; a < voices.Count; a++)
                for (int b = a + 1; b < voices.Count; b++)
                    Pair(voices[a], voices[b], slices, all);
        }

        var f = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["movements"] = movements.Count,
            ["diminished-share"] = triadTime == 0 ? double.NaN : 100.0 * diminishedTime / triadTime,
            ["diminished-per-movement"] = movements.Count == 0 ? double.NaN : (double)diminishedRuns / movements.Count,
            ["tritones-per-movement"] = movements.Count == 0 ? double.NaN : (double)all.Count / movements.Count,
        };
        foreach (string context in new[] { "", InDiminished, OverLowest, AboveLowest })
        {
            var part = context.Length == 0 ? all : all.Where(t => t.Context == context).ToList();
            string k = context.Length == 0 ? "all" : context;
            f[k + "|share"] = Share(part.Count, all.Count);
            f[k + "|count"] = part.Count;
            bool Third(Tritone t) => (t.LowerMoves && Math.Abs(t.LowerMove) is 3 or 4) || (t.UpperMoves && Math.Abs(t.UpperMove) is 3 or 4);
            bool Wide(Tritone t) => (t.LowerMoves && Math.Abs(t.LowerMove) >= 5) || (t.UpperMoves && Math.Abs(t.UpperMove) >= 5);
            bool Together(Tritone t) => t.LowerMoves && t.UpperMoves;
            bool Same(Tritone t) => Together(t) && Math.Sign(t.LowerMove) == Math.Sign(t.UpperMove);
            bool Steps(Tritone t) => Math.Abs(t.LowerMove) <= 2 && Math.Abs(t.UpperMove) <= 2;
            f[k + "|third"] = Share(part.Count(Third), part.Count);
            f[k + "|wide"] = Share(part.Count(Wide), part.Count);
            f[k + "|rule1"] = Share(part.Count(t => Third(t) || Wide(t)), part.Count);
            f[k + "|same"] = Share(part.Count(Same), part.Count);
            f[k + "|same-steps"] = Share(part.Count(t => Same(t) && Steps(t)), part.Count);
            f[k + "|same-up"] = Share(part.Count(t => Same(t) && t.LowerMove > 0), part.Count);
            f[k + "|same-down"] = Share(part.Count(t => Same(t) && t.LowerMove < 0), part.Count);
            f[k + "|either"] = Share(part.Count(t => Third(t) || Wide(t) || Same(t)), part.Count);
            f[k + "|inward"] = Share(part.Count(t => Together(t) && t.LowerMove > 0 && t.UpperMove < 0), part.Count);
            f[k + "|outward"] = Share(part.Count(t => Together(t) && t.LowerMove < 0 && t.UpperMove > 0), part.Count);
            f[k + "|one-stays"] = Share(part.Count(t => (t.LowerMoves ^ t.UpperMoves) && !t.LowerRests && !t.UpperRests), part.Count);
            f[k + "|rest"] = Share(part.Count(t => t.LowerRests || t.UpperRests), part.Count);
            var lengths = part.Select(t => t.Length / (double)NoteValue.Tpq).OrderBy(x => x).ToList();
            f[k + "|median-length"] = lengths.Count == 0 ? double.NaN : lengths[lengths.Count / 2];
        }
        foreach (string voicing in new[] { "F below B", "B below F" })
        {
            var part = all.Where(t => t.Context == InDiminished && t.Voicing == voicing).ToList();
            var dim = all.Where(t => t.Context == InDiminished).ToList();
            bool Same(Tritone t) => t.LowerMoves && t.UpperMoves && Math.Sign(t.LowerMove) == Math.Sign(t.UpperMove);
            f[voicing + "|share"] = Share(part.Count, dim.Count);
            f[voicing + "|same"] = Share(part.Count(Same), part.Count);
            f[voicing + "|same-up"] = Share(part.Count(t => Same(t) && t.LowerMove > 0), part.Count);
        }
        return f;
    }

    private static double Share(int part, int whole) => whole == 0 ? double.NaN : 100.0 * part / whole;

    /// <summary>A voice's notes, one segment for each stretch of one pitch with no rest inside.</summary>
    private static List<Segment> Segments(VoicePart voice)
    {
        var segments = new List<Segment>();
        foreach (var n in voice.Notes)
        {
            if (segments.Count > 0 && segments[^1].Pitch == n.Pitch && n.OnTick - segments[^1].End < NoteValue.Fusa)
                segments[^1] = segments[^1] with { End = n.OffTick };
            else segments.Add(new Segment(n.Pitch, n.OnTick, n.OffTick));
        }
        return segments;
    }

    private static void Pair(List<Segment> a, List<Segment> b, List<Slice> slices, List<Tritone> into)
    {
        int i = 0, j = 0;
        while (i < a.Count && j < b.Count)
        {
            long start = Math.Max(a[i].Start, b[j].Start), end = Math.Min(a[i].End, b[j].End);
            if (start < end && a[i].Pitch != b[j].Pitch && Math.Abs(a[i].Pitch - b[j].Pitch) % 12 == 6)
            {
                bool aLower = a[i].Pitch < b[j].Pitch;
                var (low, lowList, lowIndex) = aLower ? (a[i], a, i) : (b[j], b, j);
                var (high, highList, highIndex) = aLower ? (b[j], b, j) : (a[i], a, i);
                var (lowMoves, lowRests, lowMove) = Leaves(lowList, lowIndex, end);
                var (highMoves, highRests, highMove) = Leaves(highList, highIndex, end);
                var slice = SliceAt(slices, end - 1);
                string context = AboveLowest, voicing = "";
                if (slice is { IsTriad: true, Quality: "dim" })
                {
                    context = InDiminished;
                    voicing = ((low.Pitch % 12) + 12) % 12 == slice.RootPc ? "B below F" : "F below B";
                }
                else if (slice is not null && slice.Pitches[0] == low.Pitch) context = OverLowest;
                into.Add(new Tritone(context, voicing, lowMove, highMove, lowMoves, highMoves, lowRests, highRests, end - start));
            }
            if (a[i].End <= b[j].End) i++; else j++;
        }
    }

    /// <summary>What the voice does at the moment the tritone ends: moves (and by how many
    /// semitones), rests, or neither (its note sounds on).</summary>
    private static (bool Moves, bool Rests, int Move) Leaves(List<Segment> voice, int index, long end)
    {
        if (voice[index].End > end) return (false, false, 0);
        if (index + 1 >= voice.Count || voice[index + 1].Start - voice[index].End > NoteValue.Semiminim) return (false, true, 0);
        int move = voice[index + 1].Pitch - voice[index].Pitch;
        return move == 0 ? (false, false, 0) : (true, false, move);
    }

    private static Slice? SliceAt(List<Slice> slices, long tick)
    {
        int lo = 0, hi = slices.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (slices[mid].Start > tick) hi = mid - 1;
            else if (slices[mid].End <= tick) lo = mid + 1;
            else return slices[mid];
        }
        return null;
    }

    private static readonly (string Key, string Label, bool Percent)[] Rows =
    {
        ("|share", "Share of all tritones", true),
        ("|median-length", "Median length in crotchets", false),
        ("|third", "A note leaves it by a third", true),
        ("|wide", "A note leaves it by a fourth or more", true),
        ("|rule1", "RULE PART 1 BROKEN: a note leaves it by more than a tone", true),
        ("|same", "RULE PART 2 BROKEN: both notes leave it together in the same direction", true),
        ("|same-steps", "- of which both by step", true),
        ("|same-up", "- of which both rise", true),
        ("|same-down", "- of which both fall", true),
        ("|either", "EITHER PART BROKEN", true),
        ("|inward", "Both leave together, the lower rising and the upper falling", true),
        ("|outward", "Both leave together, the lower falling and the upper rising", true),
        ("|one-stays", "One note moves while the other sounds on", true),
        ("|rest", "A note ends in a rest", true),
    };

    private static string Report(List<(string Label, Dictionary<string, double> Values)> columns)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# How a tritone between two voices is left (his rule of 2026-11-25)");
        sb.AppendLine();
        sb.AppendLine("The rule: neither note of the tritone leaves it by leap (here: by more than a tone), and the two do not");
        sb.AppendLine("leave it together in the same direction. A deviation is the program's figure against Palestrina's.");
        sb.AppendLine();
        void Table(string heading, IEnumerable<(string Key, string Label, bool Percent)> rows)
        {
            sb.AppendLine($"## {heading}");
            sb.AppendLine();
            sb.Append("| Figure |");
            for (int c = 0; c < columns.Count; c++) sb.Append(c == 0 ? $" {columns[c].Label} |" : $" {columns[c].Label} | deviation |");
            sb.AppendLine();
            sb.Append("|---|");
            for (int c = 0; c < columns.Count; c++) sb.Append(c == 0 ? "---|" : "---|---|");
            sb.AppendLine();
            foreach (var (key, label, percent) in rows)
            {
                sb.Append($"| {label} |");
                double first = columns[0].Values.TryGetValue(key, out double v0) ? v0 : double.NaN;
                for (int c = 0; c < columns.Count; c++)
                {
                    double v = columns[c].Values.TryGetValue(key, out double x) ? x : double.NaN;
                    string text = double.IsNaN(v) ? "n/a" : percent ? $"{v:0.0}%" : $"{v:0.##}";
                    sb.Append($" {text} |");
                    if (c > 0) sb.Append(double.IsNaN(v) || double.IsNaN(first) || first == 0 ? " n/a |" : $" {100.0 * (v - first) / first:+0;-0;0}% |");
                }
                sb.AppendLine();
            }
            sb.AppendLine();
        }
        Table("The pieces", new[]
        {
            ("movements", "Movements or pieces", false),
            ("diminished-share", "Diminished triads, share of complete-triad time", true),
            ("diminished-per-movement", "Diminished triads in a movement", false),
            ("tritones-per-movement", "Tritones between two voices in a movement", false),
        });
        Table("Every tritone between two voices", Rows.Select(r => ("all" + r.Key, r.Label, r.Percent)));
        Table("Tritones " + InDiminished, Rows.Select(r => (InDiminished + r.Key, r.Label, r.Percent)));
        Table("In a complete diminished triad, by which note is lower", new[]
        {
            ("F below B|share", "F below B (an augmented fourth): share", true),
            ("F below B|same", "F below B: both leave together in the same direction", true),
            ("F below B|same-up", "F below B: both rise", true),
            ("B below F|share", "B below F (a diminished fifth): share", true),
            ("B below F|same", "B below F: both leave together in the same direction", true),
            ("B below F|same-up", "B below F: both rise", true),
        });
        Table("Tritones where " + OverLowest, Rows.Select(r => (OverLowest + r.Key, r.Label, r.Percent)));
        Table("Tritones with " + AboveLowest, Rows.Select(r => (AboveLowest + r.Key, r.Label, r.Percent)));
        return sb.ToString();
    }
}

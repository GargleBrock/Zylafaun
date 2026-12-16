using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (2026-11-30, later evening, counterpoint thread; his question
/// "how many of our Palestrina corpus use Cantus Firmus"). For every movement of the corpus:
/// whether one voice moves in long notes the way a cantus firmus does, read from the notes
/// alone. A voice's LONG SHARE is the share of its notes that are a semibreve or longer; its
/// SHORT SHARE the share shorter than a minim. CF_VOICE_OUT = the report (the probe runs only
/// when it is set); CF_VOICE_CORPUS = the corpus folder.
/// </summary>
public class CantusFirmusVoiceProbe
{
    private const long S = NoteValue.Semibreve;
    private const long M = NoteValue.Minim;

    private static readonly double[] Thresholds = { 0.95, 0.90, 0.80, 0.70 };

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("CF_VOICE_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("CF_VOICE_CORPUS") ?? "";
        var movements = MeasuredCorpusByMode.Load(corpus);

        var rows = new List<(string Mass, string Name, int Voices, double Long, double Short, int Notes, string Voice, double OthersLong)>();
        foreach (var mov in movements)
        {
            var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
            if (voices.Count < 2) continue;
            var shares = voices.Select(v => (
                Voice: v,
                Long: v.Notes.Count(n => n.Dur >= S) / (double)v.Notes.Count,
                Short: v.Notes.Count(n => n.Dur < M) / (double)v.Notes.Count)).ToList();
            var top = shares.Where(x => x.Voice.Notes.Count >= 6).OrderByDescending(x => x.Long).FirstOrDefault();
            if (top.Voice is null) continue;
            var others = shares.Where(x => !ReferenceEquals(x.Voice, top.Voice)).Select(x => x.Long).OrderBy(x => x).ToList();
            double othersMedian = others.Count == 0 ? double.NaN : others[others.Count / 2];
            rows.Add((mov.Mass, mov.Name, voices.Count, top.Long, top.Short, top.Voice.Notes.Count, top.Voice.Name, othersMedian));
        }

        var sb = new StringBuilder();
        sb.AppendLine("# Movements with a voice in long notes, as a cantus firmus moves: Palestrina's corpus");
        sb.AppendLine();
        sb.AppendLine("Written by `CantusFirmusVoiceProbe`. For each movement, the voice with the largest share of");
        sb.AppendLine("notes a semibreve or longer (at least 6 notes). Read from the notes alone, not from titles.");
        sb.AppendLine();
        sb.AppendLine("| That voice's notes a semibreve or longer | Movements, all | Movements of four voices | Masses with one or more |");
        sb.AppendLine("|---|---|---|---|");
        foreach (double t in Thresholds)
        {
            var hit = rows.Where(r => r.Long >= t).ToList();
            sb.AppendLine($"| {t:P0} or more | {hit.Count} of {rows.Count} | {hit.Count(r => r.Voices == 4)} of {rows.Count(r => r.Voices == 4)} | {hit.Select(r => r.Mass).Distinct().Count()} of {rows.Select(r => r.Mass).Distinct().Count()} |");
        }
        sb.AppendLine();
        sb.AppendLine("For comparison, the median share of notes a semibreve or longer in the OTHER voices of all movements: "
            + $"{Median(rows.Select(r => r.OthersLong).Where(x => !double.IsNaN(x))):P1}.");
        sb.AppendLine();
        sb.AppendLine("## By mass, movements where that voice has 90% or more of its notes a semibreve or longer");
        sb.AppendLine();
        sb.AppendLine("| Mass | Such movements | Of its movements | Of those, four voices | The voice (as the source names it) |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => r.Mass).Select(g => (Mass: g.Key, All: g.Count(), Hit: g.Where(r => r.Long >= 0.90).ToList()))
                     .Where(g => g.Hit.Count > 0).OrderByDescending(g => g.Hit.Count))
            sb.AppendLine($"| {g.Mass} | {g.Hit.Count} | {g.All} | {g.Hit.Count(r => r.Voices == 4)} | {string.Join(", ", g.Hit.Select(r => r.Voice).Distinct())} |");
        sb.AppendLine();
        sb.AppendLine("## Every such movement (90% or more)");
        sb.AppendLine();
        sb.AppendLine("| Mass | Movement | Voices | Voice | Notes | Semibreve or longer | Shorter than a minim | Other voices' median |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var r in rows.Where(r => r.Long >= 0.90).OrderBy(r => r.Mass).ThenBy(r => r.Name))
            sb.AppendLine($"| {r.Mass} | {r.Name} | {r.Voices} | {r.Voice} | {r.Notes} | {r.Long:P0} | {r.Short:P0} | {r.OthersLong:P0} |");
        // 2026-12-01 (the question put to him: shall the sounding chant move in long notes as
        // Palestrina's given lines do): the given lines themselves and the voices written
        // against them.
        foreach (bool fourOnly in new[] { true, false })
        {
            var withLine = movements.Select(m => (Mov: m, Line: GivenLineOf(m))).Where(x => x.Line is not null)
                .Where(x => !fourOnly || x.Mov.Voices.Count(v => v.Notes.Count > 0) == 4).ToList();
            var lines = withLine.Select(x => x.Line!).ToList();
            var against = withLine.SelectMany(x => x.Mov.Voices.Where(v => v.Notes.Count > 0 && !ReferenceEquals(v, x.Line))).ToList();
            var free = movements.Where(m => GivenLineOf(m) is null)
                .Where(m => !fourOnly || m.Voices.Count(v => v.Notes.Count > 0) == 4)
                .SelectMany(m => m.Voices.Where(v => v.Notes.Count > 0)).ToList();
            string which = fourOnly ? "four-voice movements" : "movements of any number of voices";
            sb.AppendLine();
            sb.AppendLine($"## The given lines themselves, {which} ({lines.Count} movements; the two chordal passages left out)");
            sb.AppendLine();
            sb.AppendLine("A given line: the voice with 90% or more of its notes a semibreve or longer, where the other voices' median share is under 60%.");
            sb.AppendLine();
            sb.AppendLine("| Note length of the given line | Share of its notes |");
            sb.AppendLine("|---|---|");
            var lineNotes = lines.SelectMany(v => v.Notes).ToList();
            foreach (var (label, test) in LongBuckets)
                sb.AppendLine($"| {label} | {lineNotes.Count(n => test(n.Dur)) / (double)Math.Max(1, lineNotes.Count):P1} |");
            sb.AppendLine();
            sb.AppendLine("| From one note of the given line to the next | Share |");
            sb.AppendLine("|---|---|");
            var moves = new Dictionary<string, int>();
            int moveCount = 0;
            foreach (var v in lines)
                for (int i = 0; i + 1 < v.Notes.Count; i++)
                {
                    string kind = v.Notes[i + 1].OnTick != v.Notes[i].OffTick ? "after a rest"
                        : Math.Abs(v.Notes[i + 1].Pitch - v.Notes[i].Pitch) switch
                        {
                            0 => "the same note again",
                            1 or 2 => "by step",
                            3 or 4 => "by a third",
                            <= 7 => "by a fourth or fifth",
                            _ => "by more",
                        };
                    moves[kind] = moves.GetValueOrDefault(kind) + 1;
                    moveCount++;
                }
            foreach (var kv in moves.OrderByDescending(kv => kv.Value))
                sb.AppendLine($"| {kv.Key} | {kv.Value / (double)Math.Max(1, moveCount):P1} |");
            sb.AppendLine();
            double silent = withLine.Average(x =>
            {
                long end = x.Mov.Voices.SelectMany(v => v.Notes).Max(n => n.OffTick);
                return 1.0 - x.Line!.Notes.Sum(n => n.Dur) / (double)Math.Max(1, end);
            });
            sb.AppendLine($"The given line is silent for {silent:P1} of the movement, on average.");
            sb.AppendLine();
            sb.AppendLine($"| Note length of the voices written against a given line | Against a given line | Voices of his movements with no given line | Deviation |");
            sb.AppendLine("|---|---|---|---|");
            var againstNotes = against.SelectMany(v => v.Notes).ToList();
            var freeNotes = free.SelectMany(v => v.Notes).ToList();
            foreach (var (label, test) in FreeBuckets)
            {
                double a = againstNotes.Count(n => test(n.Dur)) / (double)Math.Max(1, againstNotes.Count);
                double f = freeNotes.Count(n => test(n.Dur)) / (double)Math.Max(1, freeNotes.Count);
                sb.AppendLine($"| {label} | {a:P1} | {f:P1} | {(f == 0 ? double.NaN : (a - f) / f):+0.0%;-0.0%} |");
            }
        }
        // CF_VOICE_SETS = label=path;label=path (2026-12-01), pieces as SilentFrameProbe's
        // SILENT_FRAME_DUMP writes them: the chant (the voice named "Cantus voice") and the
        // voices written against it, beside Palestrina's four-voice movements with a given line.
        string sets = Environment.GetEnvironmentVariable("CF_VOICE_SETS") ?? "";
        if (sets.Length > 0)
        {
            var hisWith = movements.Where(m => m.Voices.Count(v => v.Notes.Count > 0) == 4)
                .Select(m => (Mov: m, Line: GivenLineOf(m))).Where(x => x.Line is not null).ToList();
            var cols = new List<(string Label, List<CorpusNote> Line, List<CorpusNote> Against)>
            {
                ("Palestrina, given-line movements",
                    hisWith.SelectMany(x => x.Line!.Notes).ToList(),
                    hisWith.SelectMany(x => x.Mov.Voices.Where(v => !ReferenceEquals(v, x.Line)).SelectMany(v => v.Notes)).ToList()),
            };
            foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                var pieces = TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim())
                    .Where(m => m.Voices.Any(v => v.Name == "Cantus voice" && v.Notes.Count > 0)).ToList();
                cols.Add(($"{part[..eq].Trim()} ({pieces.Count} pieces)",
                    pieces.SelectMany(m => m.Voices.Where(v => v.Name == "Cantus voice").SelectMany(v => v.Notes)).ToList(),
                    pieces.SelectMany(m => m.Voices.Where(v => v.Name != "Cantus voice").SelectMany(v => v.Notes)).ToList()));
            }
            static double Share(List<CorpusNote> notes, Func<long, bool> test) =>
                notes.Count == 0 ? double.NaN : notes.Count(n => test(n.Dur)) / (double)notes.Count;
            static string Dev(double x, double his) =>
                double.IsNaN(x) || double.IsNaN(his) || his == 0 ? "" : $" ({(x - his) / his:+0%;-0%})";
            foreach (var (title, buckets, pick) in new (string, (string Label, Func<long, bool> Test)[], Func<(string Label, List<CorpusNote> Line, List<CorpusNote> Against), List<CorpusNote>>)[]
                     {
                         ("The given line's note lengths", LongBuckets, c => c.Line),
                         ("The note lengths of the voices written against it", FreeBuckets, c => c.Against),
                     })
            {
                sb.AppendLine();
                sb.AppendLine($"## {title}: the program's pieces beside Palestrina's (deviation from his figure in brackets)");
                sb.AppendLine();
                sb.AppendLine("| Note length | " + string.Join(" | ", cols.Select(c => c.Label)) + " |");
                sb.AppendLine("|---|" + string.Concat(cols.Select(_ => "---|")));
                foreach (var (label, test) in buckets)
                {
                    double his = Share(pick(cols[0]), test);
                    sb.AppendLine($"| {label} | {his:P1} | " + string.Join(" | ",
                        cols.Skip(1).Select(c => $"{Share(pick(c), test):P1}{Dev(Share(pick(c), test), his)}")) + " |");
                }
            }
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    private static readonly (string Label, Func<long, bool> Test)[] LongBuckets =
    {
        ("Shorter than a minim", d => d < M),
        ("A minim or dotted minim", d => d >= M && d < S),
        ("A semibreve", d => d == S),
        ("Between a semibreve and a breve (dotted semibreve)", d => d > S && d < 2 * S),
        ("A breve", d => d == 2 * S),
        ("Between a breve and a long", d => d > 2 * S && d < 4 * S),
        ("A long or more", d => d >= 4 * S),
    };

    private static readonly (string Label, Func<long, bool> Test)[] FreeBuckets =
    {
        ("Shorter than a crotchet", d => d < NoteValue.Semiminim),
        ("A crotchet or dotted crotchet", d => d >= NoteValue.Semiminim && d < M),
        ("A minim or dotted minim", d => d >= M && d < S),
        ("A semibreve or longer", d => d >= S),
    };

    /// <summary>
    /// The movement's given line: the voice (six notes or more) with the largest share of notes
    /// a semibreve or longer, where that share is 90% or more and the other voices' median
    /// share is under 60% (so a chordal passage, every voice in long notes, has none).
    /// </summary>
    internal static VoicePart? GivenLineOf(Movement mov)
    {
        var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
        if (voices.Count < 2) return null;
        var shares = voices.Select(v => (Voice: v, Long: v.Notes.Count(n => n.Dur >= S) / (double)v.Notes.Count)).ToList();
        var top = shares.Where(x => x.Voice.Notes.Count >= 6).OrderByDescending(x => x.Long).FirstOrDefault();
        if (top.Voice is null || top.Long < 0.90) return null;
        var others = shares.Where(x => !ReferenceEquals(x.Voice, top.Voice)).Select(x => x.Long).OrderBy(x => x).ToList();
        if (others.Count > 0 && others[others.Count / 2] >= 0.60) return null;
        return top.Voice;
    }

    private static double Median(IEnumerable<double> xs)
    {
        var l = xs.OrderBy(x => x).ToList();
        return l.Count == 0 ? double.NaN : l[l.Count / 2];
    }
}

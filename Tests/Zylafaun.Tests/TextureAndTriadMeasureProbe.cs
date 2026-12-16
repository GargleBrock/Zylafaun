using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C156 (2026-11-25), the first stage of the plan for the texture planner and the
/// triad layer (`Design, etc\TEXTURE_PLANNER_AND_TRIAD_LAYER_PLAN.md` §3), his "yes, measure
/// first": every texture and triad figure of that plan, measured on Palestrina's movements
/// and on the program's pieces with ONE piece of code, the corpus tool's own (`SonorityAnalyzer` for the
/// sonority slices, triad runs and doubling; `SectionAnalyzer` for the voice-subset sections),
/// with the definitions of the corpus tool's report (Program.cs §5 and §11) repeated here
/// where the report computes inline. Runs only when TT_MEASURE_OUT names the report file.
///
/// TT_MEASURE_CORPUS = his corpus folder (MEASURE_CORPUS_MODE and MEASURE_CORPUS_AMBITUS
/// keep one mode and its authentic or plagal movements, as for every C152 measurement);
/// TT_MEASURE_HIS_VOICES = 4 (default) keeps his four-voice movements, the voice count of
/// the program's; "all" keeps every movement. TT_MEASURE_SETS = label=path;label=path: the program's pieces as
/// written by SilentFrameProbe's SILENT_FRAME_DUMP (lines P|seed|crotchet, V|written|name,
/// N|start|length|pitch; F lines, the silent frame, are not voices and are skipped).
/// </summary>
public class TextureAndTriadMeasureProbe
{
    private const long Q = NoteValue.Tpq;

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("TT_MEASURE_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("TT_MEASURE_CORPUS") ?? "";
        string sets = Environment.GetEnvironmentVariable("TT_MEASURE_SETS") ?? "";
        bool allVoiceCounts = Environment.GetEnvironmentVariable("TT_MEASURE_HIS_VOICES") == "all";

        var columns = new List<(string Label, Figures F)>();
        if (corpus.Length > 0)
        {
            var his = MeasuredCorpusByMode.Load(corpus)
                .Where(m => allVoiceCounts || m.Voices.Count(v => v.Notes.Count > 0) == 4).ToList();
            columns.Add(("Palestrina", Figures.Of(his)));
        }
        foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            columns.Add((part[..eq].Trim(), Figures.Of(ReadSet(part[(eq + 1)..].Trim()))));
        }
        File.WriteAllText(outPath, Report(columns));
    }

    // ── Our pieces, read into the corpus tool's model ──────────────────────────────

    internal static List<Movement> ReadSet(string path)
    {
        var movements = new List<Movement>();
        string? name = null;
        long crotchet = 1;
        List<(string Name, List<CorpusNote> Notes)>? voices = null;
        void Close()
        {
            if (name is not null && voices is { Count: > 0 }) movements.Add(ToMovement(name, voices));
            voices = null;
        }
        foreach (string raw in File.ReadLines(path))
        {
            string[] f = raw.Split('|');
            switch (f[0])
            {
                case "P":
                    Close();
                    name = Path.GetFileNameWithoutExtension(path) + " " + f[1];
                    crotchet = long.Parse(f[2], CultureInfo.InvariantCulture);
                    voices = new();
                    break;
                case "V" when voices is not null:
                    voices.Add((f.Length > 2 ? f[2] : f[1], new List<CorpusNote>()));
                    break;
                case "N" when voices is { Count: > 0 }:
                {
                    long on = long.Parse(f[1], CultureInfo.InvariantCulture);
                    long len = long.Parse(f[2], CultureInfo.InvariantCulture);
                    int ci = voices.Count - 1;
                    // The app's chronons are fine enough that chronons × 192 can pass a long's
                    // range in a long piece; the product is taken in 128 bits.
                    long Tick(long chronons) => (long)((Int128)chronons * Q / crotchet);
                    voices[ci].Notes.Add(new CorpusNote(ci, int.Parse(f[3], CultureInfo.InvariantCulture),
                        Tick(on), Tick(on + len)));
                    break;
                }
            }
        }
        Close();
        return movements;
    }

    private static Movement ToMovement(string name, List<(string Name, List<CorpusNote> Notes)> raw)
    {
        var voices = new List<VoicePart>();
        foreach (var (voiceName, notes) in raw.Where(v => v.Notes.Count > 0))
        {
            // One voice sounds one note at a time: a note is cut at the next one's start.
            var sorted = notes.OrderBy(n => n.OnTick).ToList();
            var clean = new List<CorpusNote>();
            for (int i = 0; i < sorted.Count; i++)
            {
                long off = i + 1 < sorted.Count ? Math.Min(sorted[i].OffTick, sorted[i + 1].OnTick) : sorted[i].OffTick;
                if (off > sorted[i].OnTick) clean.Add(sorted[i] with { OffTick = off });
            }
            voices.Add(new VoicePart { Name = voiceName, Channel = voices.Count, Rank = 0, Notes = clean });
        }
        voices = voices.OrderByDescending(v => v.Notes.Average(n => (double)n.Pitch)).ToList();
        for (int i = 0; i < voices.Count; i++) { voices[i].Rank = i; voices[i].ScoreIndex = i; }
        var mov = new Movement
        {
            RelPath = name, Mass = "", Name = name, Division = (int)Q, Voices = voices,
            // As HarmonicCogencyService reads the app's pieces (C99): the 4/4 bar is one
            // semibreve tactus, read as 2/2.
            TimeSigs = new List<TimeSigEvent> { new(0, 2, 2) },
            LastOffTick = voices.SelectMany(v => v.Notes).Max(n => n.OffTick),
        };
        mov.AssignVoicePositions();
        return mov;
    }

    // ── The figures ────────────────────────────────────────────────────────────────

    private sealed class Figures
    {
        public int Movements;
        public readonly Dictionary<string, double> Values = new(StringComparer.Ordinal);
        public readonly Dictionary<string, string> Notes = new(StringComparer.Ordinal);

        public static Figures Of(List<Movement> movements)
        {
            var f = new Figures { Movements = movements.Count };
            if (movements.Count == 0) return f;
            foreach (var m in movements) m.AssignVoicePositions();

            // Sonority slices and triad runs (Program.cs §5).
            var perMov = movements.Select(m =>
            {
                var slices = SonorityAnalyzer.BuildSlices(m);
                return (Mov: m, Slices: slices, Runs: SonorityAnalyzer.BuildRuns(m, slices));
            }).Where(t => t.Slices.Count > 0).ToList();
            var all = perMov.SelectMany(t => t.Slices).ToList();
            long sound = all.Sum(s => s.Dur);
            long sound3 = all.Where(s => s.VoicesSounding >= 3).Sum(s => s.Dur);
            var tri = all.Where(s => s.IsTriad).ToList();
            long triT = tri.Sum(s => s.Dur);
            f.Values["triad-time"] = Share(triT, sound);
            foreach (string c in new[] { "X", "D-imperfect", "D-open", "D-dissonant", "U" })
                f.Values["class-" + c] = Share(all.Where(s => s.Class == c).Sum(s => s.Dur), sound);
            f.Values["triad-time-3v"] = Share(tri.Where(s => s.VoicesSounding >= 3).Sum(s => s.Dur), sound3);
            f.Values["root-position"] = Share(tri.Where(s => s.Inversion == "root").Sum(s => s.Dur), triT);
            f.Values["first-inversion"] = Share(tri.Where(s => s.Inversion == "first").Sum(s => s.Dur), triT);
            f.Values["six-four"] = Share(tri.Where(s => s.Inversion == "second").Sum(s => s.Dur), triT);
            f.Values["major"] = Share(tri.Where(s => s.Quality == "maj").Sum(s => s.Dur), triT);
            f.Values["diminished"] = Share(tri.Where(s => s.Quality == "dim").Sum(s => s.Dur), triT);

            var tri4 = tri.Where(s => s.VoicesSounding >= 4).ToList();
            long t4 = tri4.Sum(s => s.Dur), dR = 0, dF = 0, dT = 0;
            foreach (var s in tri4)
            {
                var (r, t, fi) = SonorityAnalyzer.MemberCounts(s);
                if (r >= 2) dR += s.Dur;
                if (fi >= 2) dF += s.Dur;
                if (t >= 2) dT += s.Dur;
            }
            f.Values["doubled-root"] = Share(dR, t4);
            f.Values["doubled-fifth"] = Share(dF, t4);
            f.Values["doubled-third"] = Share(dT, t4);

            int moves = 0, byFifth = 0, byStep = 0, byThird = 0;
            long xExits = 0, xToT = 0;
            foreach (var (_, slices, _) in perMov)
                for (int i = 0; i + 1 < slices.Count; i++)
                {
                    var a = slices[i]; var b = slices[i + 1];
                    if (a.IsTriad && b.IsTriad && a.ContiguousWith(b) && a.RootPc != b.RootPc)
                    {
                        moves++;
                        int iv = ((b.RootPc - a.RootPc) % 12 + 12) % 12;
                        if (iv is 5 or 7) byFifth++;
                        else if (iv is 2 or 10) byStep++;
                        else if (iv is 3 or 4 or 8 or 9) byThird++;
                    }
                    // Where a dissonant sonority goes next: the class it changes to, or a silence.
                    if (a.Class == "X" && (!a.ContiguousWith(b) || b.Class != "X"))
                    {
                        xExits++;
                        if (a.ContiguousWith(b) && b.IsTriad) xToT++;
                    }
                }
            f.Values["root-moves-fifth"] = Share(byFifth, moves);
            f.Values["root-moves-step"] = Share(byStep, moves);
            f.Values["root-moves-third"] = Share(byThird, moves);
            f.Values["x-to-triad"] = Share(xToT, xExits);
            f.Notes["root-moves-fifth"] = $"n = {moves:N0}";

            // Blocks: triad runs of at least a breve; tolerant runs bridge a crotchet.
            var runs = perMov.SelectMany(t => t.Runs).ToList();
            var blocks = runs.Where(r => r.Dur >= NoteValue.Breve).ToList();
            f.Values["strict-blocks"] = Share(blocks.Sum(r => r.Dur), sound);
            f.Values["blocks-per-movement"] = (double)blocks.Count / perMov.Count;
            f.Values["block-median-q"] = blocks.Count == 0 ? double.NaN : Median(blocks.Select(r => r.Dur / (double)Q));
            var tolerant = perMov.SelectMany(t => SonorityAnalyzer.BuildTolerantRuns(t.Slices))
                .Where(r => r.End - r.Start >= NoteValue.Breve).ToList();
            f.Values["tolerant-blocks"] = Share(tolerant.Sum(r => r.End - r.Start), sound);

            // The opening and the movement profile.
            f.Values["opening-first-triad-q"] = Median(perMov
                .Select(t => t.Slices.FirstOrDefault(s => s.IsTriad) is { } first ? (first.Start - t.Slices[0].Start) / (double)Q : double.NaN)
                .Where(x => !double.IsNaN(x)));
            f.Values["opens-on-one-pitch-class"] = Share(perMov.Count(t => t.Slices[0].Pcs.Length == 1), perMov.Count);
            var decAll = new double[10]; var decTri = new double[10];
            foreach (var (_, slices, _) in perMov)
            {
                long t0 = slices[0].Start, t1 = slices[^1].End;
                foreach (var s in slices)
                {
                    int d = Math.Min(9, (int)(10.0 * (s.Start - t0) / Math.Max(1, t1 - t0)));
                    decAll[d] += s.Dur;
                    if (s.IsTriad) decTri[d] += s.Dur;
                }
            }
            f.Values["triad-first-tenth"] = decTri[0] / Math.Max(1, decAll[0]);
            f.Values["triad-last-tenth"] = decTri[9] / Math.Max(1, decAll[9]);

            // Voice-subset sections (Program.cs §11): a voice active within one bar either side.
            double wFull = 0, wM1 = 0, wSmall = 0, wTot = 0;
            var spans = new List<(VoiceSubsetSpan Span, Movement Mov)>();
            int rotations = 0, pairs = 0;
            foreach (var m in movements)
            {
                var (sp, full, m1, small) = SectionAnalyzer.Analyze(m);
                long len = m.LastOffTick;
                wFull += full * len; wM1 += m1 * len; wSmall += small * len; wTot += len;
                spans.AddRange(sp.Select(s => (s, m)));
                for (int i = 1; i < sp.Count; i++) { pairs++; if (sp[i].ActiveRanks != sp[i - 1].ActiveRanks) rotations++; }
            }
            f.Values["full-ensemble-bar"] = wFull / wTot;
            f.Values["one-resting-bar"] = wM1 / wTot;
            f.Values["two-resting-bar"] = wSmall / wTot;
            f.Values["sections-per-movement"] = (double)spans.Count / movements.Count;
            f.Values["section-median-q"] = spans.Count == 0 ? double.NaN : Median(spans.Select(s => s.Span.Dur / (double)Q));
            f.Values["rotation"] = Share(rotations, pairs);
            var resting = spans.SelectMany(s => s.Span.RestingVoices.Split(", ").Where(n => n.Length > 0)
                .Select(n => s.Mov.Voices.FirstOrDefault(v => v.Name == n)?.Position ?? "")).ToList();
            f.Values["rests-top"] = Share(resting.Count(p => p == "outer-top"), resting.Count);
            f.Values["rests-inner"] = Share(resting.Count(p => p == "internal"), resting.Count);
            f.Values["rests-bottom"] = Share(resting.Count(p => p == "outer-bottom"), resting.Count);

            // Moment by moment (C107's count): how many voices sound at once, and (C138) the
            // share of each line's time spent resting, from the movement's first note to its end.
            var sounding = new long[6];
            long momentTot = 0;
            double restTop = 0, restInner = 0, restBottom = 0, spanTop = 0, spanInner = 0, spanBottom = 0;
            foreach (var m in movements)
            {
                long t0 = m.Voices.Where(v => v.Notes.Count > 0).Min(v => v.Notes[0].OnTick), t1 = m.LastOffTick;
                var edges = m.Voices.SelectMany(v => v.Notes.SelectMany(n => new[] { (T: n.OnTick, D: +1), (T: n.OffTick, D: -1) }))
                    .GroupBy(e => e.T).Select(g => (T: g.Key, D: g.Sum(e => e.D))).OrderBy(e => e.T).ToList();
                int k = 0; long at = t0;
                foreach (var (t, d) in edges)
                {
                    if (t > at) { sounding[Math.Min(5, k)] += t - at; momentTot += t - at; at = t; }
                    k += d;
                }
                foreach (var v in m.Voices.Where(v => v.Notes.Count > 0))
                {
                    double rest = (t1 - t0) - v.Notes.Sum(n => n.OffTick - n.OnTick);
                    switch (v.Position)
                    {
                        case "outer-top": restTop += rest; spanTop += t1 - t0; break;
                        case "outer-bottom": restBottom += rest; spanBottom += t1 - t0; break;
                        default: restInner += rest; spanInner += t1 - t0; break;
                    }
                }
            }
            for (int k = 0; k <= 4; k++) f.Values[$"sounding-{k}"] = Share(sounding[k], momentTot);
            f.Values["resting-top"] = restTop / Math.Max(1, spanTop);
            f.Values["resting-inner"] = restInner / Math.Max(1, spanInner);
            f.Values["resting-bottom"] = restBottom / Math.Max(1, spanBottom);
            f.Values["resting-all"] = (restTop + restInner + restBottom) / Math.Max(1, spanTop + spanInner + spanBottom);
            return f;
        }
    }

    // ── The report ─────────────────────────────────────────────────────────────────

    private static readonly (string Heading, (string Key, string Label, bool Percent)[] Rows)[] Layout =
    {
        ("Triads (sonority slices of sounding time)", new[]
        {
            ("triad-time", "Complete triad, share of sounding time", true),
            ("class-X", "Dissonant sonority (or four or more pitch classes)", true),
            ("class-D-imperfect", "Bare third or sixth", true),
            ("class-D-open", "Bare fifth or fourth", true),
            ("class-D-dissonant", "Two pitch classes, dissonant", true),
            ("class-U", "One pitch class (unison or octaves)", true),
            ("triad-time-3v", "Complete triad, share of the time 3 or more voices sound", true),
            ("root-position", "Root position, share of triad time", true),
            ("first-inversion", "First inversion, share of triad time", true),
            ("six-four", "Six-four, share of triad time", true),
            ("major", "Major, share of triad time", true),
            ("diminished", "Diminished, share of triad time", true),
            ("doubled-root", "Root doubled (4 or more voices, share of triad time)", true),
            ("doubled-fifth", "Fifth doubled", true),
            ("doubled-third", "Third doubled", true),
            ("root-moves-fifth", "Root moves by a fifth or fourth (share of root changes)", true),
            ("root-moves-step", "Root moves by a step", true),
            ("root-moves-third", "Root moves by a third", true),
            ("x-to-triad", "A dissonant sonority goes next to a complete triad", true),
        }),
        ("Chordal blocks (runs of complete triads of at least a breve)", new[]
        {
            ("strict-blocks", "Strict blocks, share of sounding time", true),
            ("tolerant-blocks", "Tolerant blocks (a crotchet's interruption bridged), share of sounding time", true),
            ("blocks-per-movement", "Strict blocks per movement", false),
            ("block-median-q", "Strict block, median length in crotchets", false),
        }),
        ("The opening and the close", new[]
        {
            ("opening-first-triad-q", "First complete triad, crotchets from the first note (median)", false),
            ("opens-on-one-pitch-class", "The first sonority holds one pitch class", true),
            ("triad-first-tenth", "Complete triad, share of sounding time in the first tenth", true),
            ("triad-last-tenth", "Complete triad, share of sounding time in the last tenth", true),
        }),
        ("Sections (a voice active if it sounds within one bar either side)", new[]
        {
            ("full-ensemble-bar", "Full ensemble, share of time", true),
            ("one-resting-bar", "One voice resting", true),
            ("two-resting-bar", "Two or more voices resting", true),
            ("sections-per-movement", "Reduced sections of 2 bars or more, per movement", false),
            ("section-median-q", "Reduced section, median length in crotchets", false),
            ("rotation", "Consecutive reduced sections with a different set of voices", true),
            ("rests-top", "Who rests: the top voice, share of resting appearances", true),
            ("rests-inner", "Who rests: an inner voice", true),
            ("rests-bottom", "Who rests: the bottom voice", true),
        }),
        ("Moment by moment", new[]
        {
            ("sounding-4", "Four voices sounding, share of time", true),
            ("sounding-3", "Three voices sounding", true),
            ("sounding-2", "Two voices sounding", true),
            ("sounding-1", "One voice sounding", true),
            ("sounding-0", "No voice sounding", true),
            ("resting-all", "Share of a line's time spent resting, all lines", true),
            ("resting-top", "The top voice", true),
            ("resting-inner", "The inner voices", true),
            ("resting-bottom", "The bottom voice", true),
        }),
    };

    private static string Report(List<(string Label, Figures F)> columns)
    {
        var sb = new StringBuilder();
        string mode = Environment.GetEnvironmentVariable("MEASURE_CORPUS_MODE") ?? "";
        string ambitus = Environment.GetEnvironmentVariable("MEASURE_CORPUS_AMBITUS") ?? "";
        sb.AppendLine($"# Texture and triads: the program's pieces against Palestrina's{(mode.Length > 0 ? $", {mode} {ambitus}".TrimEnd() : "")}");
        sb.AppendLine();
        sb.AppendLine("Movements: " + string.Join("; ", columns.Select(c => $"{c.Label} {c.F.Movements}")) + ".");
        sb.AppendLine("Deviation: each column of the program's against Palestrina's figure, (the program's - Palestrina's) / Palestrina's.");
        sb.AppendLine();
        bool hasHis = columns.Count > 0 && columns[0].Label == "Palestrina";
        foreach (var (heading, rows) in Layout)
        {
            sb.AppendLine($"## {heading}");
            sb.AppendLine();
            var header = new StringBuilder("| Figure |");
            var rule = new StringBuilder("|---|");
            for (int c = 0; c < columns.Count; c++)
            {
                header.Append($" {columns[c].Label} |");
                rule.Append("---|");
                if (hasHis && c > 0) { header.Append(" deviation |"); rule.Append("---|"); }
            }
            sb.AppendLine(header.ToString());
            sb.AppendLine(rule.ToString());
            foreach (var (key, label, percent) in rows)
            {
                var line = new StringBuilder($"| {label} |");
                double his = hasHis ? columns[0].F.Values.GetValueOrDefault(key, double.NaN) : double.NaN;
                for (int c = 0; c < columns.Count; c++)
                {
                    double v = columns[c].F.Values.GetValueOrDefault(key, double.NaN);
                    line.Append($" {Shown(v, percent)} |");
                    if (hasHis && c > 0) line.Append($" {Deviation(v, his)} |");
                }
                sb.AppendLine(line.ToString());
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static string Shown(double v, bool percent) =>
        double.IsNaN(v) ? "–" : percent ? (100 * v).ToString("0.0", CultureInfo.InvariantCulture) + "%" : v.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Deviation(double ours, double his) =>
        double.IsNaN(ours) || double.IsNaN(his) || his == 0 ? "–"
        : ((ours - his) / his).ToString("+0.0%;-0.0%;0.0%", CultureInfo.InvariantCulture);

    private static double Share(double part, double whole) => whole <= 0 ? double.NaN : part / whole;

    private static double Median(IEnumerable<double> values)
    {
        var s = values.OrderBy(x => x).ToList();
        if (s.Count == 0) return double.NaN;
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }
}

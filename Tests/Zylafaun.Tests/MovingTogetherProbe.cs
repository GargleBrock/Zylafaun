using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// 2026-11-28, for the design that follows ruling C157 (written voices holding longer notes while
/// the chant moves): how far the voices move together, in Palestrina's four-voice movements and
/// in the program's pieces. At every moment where some voice strikes a note: how many voices
/// strike, and how many of the voices sounding there hold instead; how often two voices both
/// move, and how often those two move in parallel octaves, unisons or fifths; the lengths of the
/// notes; and, while one voice moves in crotchets, what the other voices do at each of its
/// crotchets (the chant's runs apart, in the program's pieces). MOVING_TOGETHER_OUT = the report
/// (the probe runs only when it is set); MOVING_TOGETHER_CORPUS = the corpus folder
/// (MEASURE_CORPUS_MODE and MEASURE_CORPUS_AMBITUS keep one mode; four-voice movements only);
/// MOVING_TOGETHER_SETS = label=path;label=path, pieces as SilentFrameProbe's SILENT_FRAME_DUMP
/// writes them.
/// </summary>
public class MovingTogetherProbe
{
    private const long S = NoteValue.Semibreve;
    private const long M = NoteValue.Minim;
    private const long C = NoteValue.Semiminim;
    private const string Chant = "Cantus voice";

    private static int Mod12(int v) => ((v % 12) + 12) % 12;

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("MOVING_TOGETHER_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("MOVING_TOGETHER_CORPUS") ?? "";
        string sets = Environment.GetEnvironmentVariable("MOVING_TOGETHER_SETS") ?? "";

        var columns = new List<(string Label, CadentialTritoneProbe.Column Figures)>();
        if (corpus.Length > 0)
        {
            var his = MeasuredCorpusByMode.Load(corpus)
                .Where(m => m.Voices.Count(v => v.Notes.Count > 0) == 4).ToList();
            columns.Add(("Palestrina", Figures(his)));
        }
        foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            columns.Add((part[..eq].Trim(), Figures(TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim()))));
        }
        const string heading =
            "# How far the voices move together: Palestrina's and the program's\n\n"
            + "Written by `MovingTogetherProbe`. A moment is a time at which at least one voice strikes a\n"
            + "note. A voice HOLDS at a moment when it sounds there a note struck earlier. Two voices BOTH\n"
            + "MOVE when both strike a new pitch there, each coming from another pitch that sounded up to that\n"
            + "moment. A run of crotchets is four or more crotchets in a row in one voice. In the program's\n"
            + "pieces \"the chant\" is the cantus firmus as sung; the written voices are the others. Each\n"
            + "deviation is the column's figure against the first column's, in percent of the first column's.";
        File.WriteAllText(outPath, CadentialTritoneProbe.Report(columns, heading));
    }

    private static string LengthName(long len) =>
        len < C ? "shorter than a crotchet" : len == C ? "a crotchet" : len < M ? "a dotted crotchet"
        : len == M ? "a minim" : len < S ? "a dotted minim" : len == S ? "a semibreve" : "longer than a semibreve";

    private static CadentialTritoneProbe.Column Figures(List<Movement> movements)
    {
        static void Count(Dictionary<string, int> d, string k) => CadentialTritoneProbe.Count(d, k);
        Dictionary<string, int> New() => new(StringComparer.Ordinal);
        int pieces = 0;
        double semibreves = 0;
        long moments = 0, soundingAtMoments = 0, holdingAtMoments = 0, bothMoved = 0, parallels = 0;
        long bothMovedWithChant = 0, parallelsWithChant = 0, parallelOctaves = 0;
        var striking = New();
        var lengths = New(); var lengthTime = new Dictionary<string, long>(StringComparer.Ordinal);
        int writtenNotes = 0; long writtenTime = 0;
        // While one voice moves in crotchets: at each of its crotchets, the other sounding voices.
        int runCrotchets = 0, runOthersSounding = 0, runOthersHolding = 0, runAllHold = 0, runAllStrike = 0, runSome = 0;
        int chantCrotchets = 0, chantOthersSounding = 0, chantOthersHolding = 0, chantAllHold = 0, chantAllStrike = 0;
        // At every note the chant strikes (any length): the written voices sounding there.
        int chantNotes = 0, chantNoteOthers = 0, chantNoteHolding = 0;

        foreach (var mov in movements)
        {
            var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
            if (voices.Count == 0) continue;
            pieces++;
            long start = voices.Min(v => v.Notes[0].OnTick), end = voices.Max(v => v.Notes[^1].OffTick);
            semibreves += (end - start) / (double)S;

            var onsets = new SortedSet<long>();
            foreach (var v in voices) foreach (var n in v.Notes) onsets.Add(n.OnTick);
            foreach (long t in onsets)
            {
                int strike = 0, sound = 0;
                foreach (var v in voices)
                {
                    int i = CadentialTritoneProbe.IndexAt(v, t);
                    if (i < 0) continue;
                    sound++;
                    if (v.Notes[i].OnTick == t) strike++;
                }
                moments++;
                soundingAtMoments += sound;
                holdingAtMoments += sound - strike;
                Count(striking, strike >= 4 ? "four voices strike" : strike == 3 ? "three voices strike" : strike == 2 ? "two voices strike" : "one voice strikes");
            }

            for (int a = 0; a < voices.Count; a++)
                for (int b = a + 1; b < voices.Count; b++)
                    foreach (var n in voices[a].Notes)
                    {
                        int kind = ParallelPerfectAt(voices[a], voices[b], n.OnTick, out bool moved);
                        if (moved) bothMoved++;
                        if (kind >= 0) parallels++;
                        // 2026-12-01: the same, split by whether one of the two is the chant.
                        bool withChant = voices[a].Name == Chant || voices[b].Name == Chant;
                        if (moved && withChant) bothMovedWithChant++;
                        if (kind >= 0 && withChant) parallelsWithChant++;
                        if (kind == 0) parallelOctaves++;
                    }

            foreach (var v in voices)
            {
                bool isChant = v.Name == Chant;
                if (!isChant)
                    foreach (var n in v.Notes)
                    {
                        long len = n.OffTick - n.OnTick;
                        string k = LengthName(len);
                        Count(lengths, k);
                        lengthTime[k] = lengthTime.GetValueOrDefault(k) + len;
                        writtenNotes++; writtenTime += len;
                    }
                var notes = v.Notes;
                int i = 0;
                while (i < notes.Count)
                {
                    if (notes[i].OffTick - notes[i].OnTick != C) { i++; continue; }
                    int j = i;
                    while (j + 1 < notes.Count && notes[j + 1].OnTick == notes[j].OffTick
                           && notes[j + 1].OffTick - notes[j + 1].OnTick == C) j++;
                    if (j - i + 1 >= 4)
                        for (int k = i; k <= j; k++)
                        {
                            int sound = 0, strike = 0;
                            foreach (var o in voices)
                            {
                                if (ReferenceEquals(o, v)) continue;
                                int x = CadentialTritoneProbe.IndexAt(o, notes[k].OnTick);
                                if (x < 0) continue;
                                sound++;
                                if (o.Notes[x].OnTick == notes[k].OnTick) strike++;
                            }
                            if (sound == 0) continue;
                            if (isChant)
                            {
                                chantCrotchets++; chantOthersSounding += sound; chantOthersHolding += sound - strike;
                                if (strike == 0) chantAllHold++; else if (strike == sound) chantAllStrike++;
                            }
                            else
                            {
                                runCrotchets++; runOthersSounding += sound; runOthersHolding += sound - strike;
                                if (strike == 0) runAllHold++; else if (strike == sound) runAllStrike++; else runSome++;
                            }
                        }
                    i = j + 1;
                }
                if (isChant)
                    foreach (var n in notes)
                    {
                        int sound = 0, strike = 0;
                        foreach (var o in voices)
                        {
                            if (ReferenceEquals(o, v)) continue;
                            int x = CadentialTritoneProbe.IndexAt(o, n.OnTick);
                            if (x < 0) continue;
                            sound++;
                            if (o.Notes[x].OnTick == n.OnTick) strike++;
                        }
                        if (sound == 0) continue;
                        chantNotes++; chantNoteOthers += sound; chantNoteHolding += sound - strike;
                    }
            }
        }

        var c = new CadentialTritoneProbe.Column();
        double Share(long part, long of) => of == 0 ? double.NaN : 100.0 * part / of;
        const string s1 = "The pieces";
        c.Set(s1, "Movements (the program: pieces)", pieces, "");
        c.Set(s1, "Semibreves a movement (the program: a piece)", pieces == 0 ? double.NaN : semibreves / pieces, "");
        c.Set(s1, "Moments a semibreve", semibreves == 0 ? double.NaN : moments / semibreves, "");
        const string s2 = "At each moment, how many voices strike (share of the moments)";
        foreach (string k in new[] { "one voice strikes", "two voices strike", "three voices strike", "four voices strike" })
            c.Set(s2, k, Share(striking.GetValueOrDefault(k), moments), "%");
        c.Set(s2, "Of the voices sounding at a moment, the share that hold", Share(holdingAtMoments, soundingAtMoments), "%");
        const string s3 = "Two voices both move";
        c.Set(s3, "Moments where two voices both move, a semibreve (each pair counted)", semibreves == 0 ? double.NaN : bothMoved / semibreves, "");
        c.Set(s3, "Of these, in parallel octaves, unisons or fifths, in 1,000", bothMoved == 0 ? double.NaN : 1000.0 * parallels / bothMoved, "");
        c.Set(s3, "Parallel octaves, unisons or fifths in 100 semibreves", semibreves == 0 ? double.NaN : 100.0 * parallels / semibreves, "");
        c.Set(s3, "Of the parallels, the share that are octaves or unisons", Share(parallelOctaves, parallels), "%");
        c.Set(s3, "Of the parallels, the share where one of the two voices is the chant (the program only)", Share(parallelsWithChant, parallels), "%");
        c.Set(s3, "Where the chant and a written voice both move: in parallel octaves, unisons or fifths, in 1,000 (the program only)",
            bothMovedWithChant == 0 ? double.NaN : 1000.0 * parallelsWithChant / bothMovedWithChant, "");
        c.Set(s3, "Where two written voices both move: the same, in 1,000 (Palestrina: any two voices)",
            bothMoved - bothMovedWithChant == 0 ? double.NaN : 1000.0 * (parallels - parallelsWithChant) / (bothMoved - bothMovedWithChant), "");
        const string s4 = "The written voices' notes by length (the program: the chant left out; share of the notes)";
        foreach (string k in new[] { "shorter than a crotchet", "a crotchet", "a dotted crotchet", "a minim", "a dotted minim", "a semibreve", "longer than a semibreve" })
            c.Set(s4, k, Share(lengths.GetValueOrDefault(k), writtenNotes), "%");
        const string s5 = "The same by time (share of the written voices' sounding time)";
        foreach (string k in new[] { "shorter than a crotchet", "a crotchet", "a dotted crotchet", "a minim", "a dotted minim", "a semibreve", "longer than a semibreve" })
            c.Set(s5, k, Share(lengthTime.GetValueOrDefault(k), writtenTime), "%");
        const string s6 = "While a written voice moves in crotchets: at each of its crotchets, the other voices sounding there";
        c.Set(s6, "Crotchets of runs read", runCrotchets, "");
        c.Set(s6, "Share of the other voices that hold", Share(runOthersHolding, runOthersSounding), "%");
        c.Set(s6, "Every other voice holds (share of the crotchets)", Share(runAllHold, runCrotchets), "%");
        c.Set(s6, "Some hold, some strike", Share(runSome, runCrotchets), "%");
        c.Set(s6, "Every other voice strikes", Share(runAllStrike, runCrotchets), "%");
        const string s7 = "While the chant moves in crotchets (the program only): at each of its crotchets, the written voices sounding there";
        c.Set(s7, "Crotchets of the chant's runs read", chantCrotchets, "");
        c.Set(s7, "Share of the written voices that hold", Share(chantOthersHolding, chantOthersSounding), "%");
        c.Set(s7, "Every written voice holds (share of the crotchets)", Share(chantAllHold, chantCrotchets), "%");
        c.Set(s7, "Every written voice strikes", Share(chantAllStrike, chantCrotchets), "%");
        const string s8 = "At every note the chant strikes, whatever its length (the program only)";
        c.Set(s8, "Chant notes read", chantNotes, "");
        c.Set(s8, "Share of the written voices sounding there that hold", Share(chantNoteHolding, chantNoteOthers), "%");
        return c;
    }

    /// <summary>
    /// 2026-11-28, his question "do Palestrina's parallel octaves occur in any particular part of
    /// the piece, such as only at openings or only at cadences?": every parallel octave, unison
    /// and fifth in his movements, one line each, with where it stands (how far through the
    /// movement, the nearest cadence, a voice's entry just before, the bar place, the note
    /// lengths), then the same places counted for ALL the moments where two voices both move, so
    /// a share among the parallels can be read against the share among all such moments.
    /// PARALLEL_LIST_OUT = the report; PARALLEL_LIST_CORPUS = the corpus folder;
    /// PARALLEL_LIST_VOICES = "all" for every movement (default: four-voice movements only).
    /// </summary>
    [Fact]
    public void ListPalestrinasParallels()
    {
        string outPath = Environment.GetEnvironmentVariable("PARALLEL_LIST_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("PARALLEL_LIST_CORPUS") ?? "";
        bool all = Environment.GetEnvironmentVariable("PARALLEL_LIST_VOICES") == "all";
        // PARALLEL_LIST_EXCLUDE: movements whose file path contains this text are left out
        // (Agnus_II_39, Missa Repleatur os meum laude: two bass parts sing the same notes).
        string exclude = Environment.GetEnvironmentVariable("PARALLEL_LIST_EXCLUDE") ?? "";
        var movements = MeasuredCorpusByMode.Load(corpus)
            .Where(m => all || m.Voices.Count(v => v.Notes.Count > 0) == 4)
            .Where(m => exclude.Length == 0 || !m.RelPath.Contains(exclude, StringComparison.OrdinalIgnoreCase)).ToList();

        string[] names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "G#", "A", "Bb", "B" };
        string Name(int p) => names[Mod12(p)] + (p / 12 - 1);
        string Len(long l) => l == C ? "crotchet" : l == M ? "minim" : l == S ? "semibreve" : l == 3 * C ? "dotted minim"
            : l == 2 * S ? "breve" : l < C ? "quaver" : $"{l / (double)C:0.##} crotchets";
        string Place(long t) => (t % S) switch { 0 => "semibreve's start", M => "semibreve's middle", C or 3 * C => "weak crotchet", _ => "off the crotchet" };

        var lines = new List<string>();
        var tallyAll = new Dictionary<string, int>(StringComparer.Ordinal);
        var tallyPar = new Dictionary<string, int>(StringComparer.Ordinal);
        // His question the same evening ("should they be allowed in compositions of six or
        // more voices?"): by the movement's number of voices.
        var byCount = new SortedDictionary<int, (int Movements, long Moved, int Octaves, int Fifths)>();
        int moved = 0, found = 0;
        foreach (var mov in movements)
        {
            var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
            int vc = voices.Count;
            var bc = byCount.GetValueOrDefault(vc);
            byCount[vc] = (bc.Movements + 1, bc.Moved, bc.Octaves, bc.Fifths);
            long start = voices.Min(v => v.Notes[0].OnTick), end = voices.Max(v => v.Notes[^1].OffTick);
            var cadenceEvents = CadenceAnalyzer.Analyze(mov).ToList();
            var cadences = cadenceEvents.Select(e => e.T).Distinct().OrderBy(t => t).ToList();
            var suspensionCadences = cadenceEvents.Where(e => !e.Evaded && e.Susp != SuspensionKind.None)
                .Select(e => e.T).Distinct().OrderBy(t => t).ToList();
            for (int a = 0; a < voices.Count; a++)
                for (int b = a + 1; b < voices.Count; b++)
                    foreach (var n in voices[a].Notes)
                    {
                        long t = n.OnTick;
                        int kind = ParallelPerfectAt(voices[a], voices[b], t, out bool both);
                        if (!both) continue;
                        moved++;
                        var cnt = byCount[vc];
                        byCount[vc] = (cnt.Movements, cnt.Moved + 1, cnt.Octaves + (kind == 0 ? 1 : 0), cnt.Fifths + (kind == 7 ? 1 : 0));
                        // Where the moment stands.
                        double through = (t - start) / (double)Math.Max(1, end - start);
                        int tenthIx = Math.Min(9, (int)(through * 10));
                        string tenth = $"{tenthIx:00} tenth {tenthIx + 1} of the movement";
                        long? nextCad = cadences.Where(c => c >= t).Select(c => (long?)c).FirstOrDefault();
                        long? prevCad = cadences.Where(c => c < t).Select(c => (long?)c).LastOrDefault();
                        string cad = nextCad is long nc && nc - t < S ? "into a cadence's arrival or in the semibreve before it"
                            : nextCad is long nc2 && nc2 - t < 2 * S ? "one to two semibreves before a cadence's arrival"
                            : prevCad is long pc && t - pc <= S ? "within a semibreve after a cadence's arrival"
                            : "away from the cadences";
                        string susp = suspensionCadences.Any(c => c >= t && c - t < S)
                            ? "into a suspension cadence's arrival or in the semibreve before it"
                            : "not at a suspension cadence";
                        int da = CadentialTritoneProbe.IndexAt(voices[a], t - 1), db = CadentialTritoneProbe.IndexAt(voices[b], t - 1);
                        long la = voices[a].Notes[da].OffTick - voices[a].Notes[da].OnTick, lb = voices[b].Notes[db].OffTick - voices[b].Notes[db].OnTick;
                        string departing = Math.Max(la, lb) >= 2 * S ? "a departing note a breve or longer (a held sonority)"
                            : Math.Min(la, lb) < M ? "a departing note shorter than a minim (a quaver or crotchet)"
                            : "both departing notes a minim to a dotted semibreve";
                        bool opening = t - start < 4 * S;
                        bool closing = end - t <= 4 * S;
                        // A voice of the two, or any voice, entered after a rest of a minim or more within two semibreves before.
                        bool EnteredJustBefore(VoicePart v)
                        {
                            for (int i = 0; i < v.Notes.Count && v.Notes[i].OnTick <= t; i++)
                            {
                                bool afterRest = i == 0 || v.Notes[i].OnTick - v.Notes[i - 1].OffTick >= M;
                                if (afterRest && t - v.Notes[i].OnTick <= 2 * S) return true;
                            }
                            return false;
                        }
                        bool pairEntered = EnteredJustBefore(voices[a]) || EnteredJustBefore(voices[b]);
                        string where = opening ? "the movement's first four semibreves"
                            : closing ? "the movement's last four semibreves" : "between";
                        var keys = new[]
                        {
                            "A" + tenth + " ",
                            "B00 " + where,
                            "C00 " + cad,
                            "D00 " + (pairEntered ? "one of the two voices entered after a rest within two semibreves before" : "neither of the two voices entered just before"),
                            "E00 at the " + Place(t),
                            "F00 " + susp,
                            "G00 " + departing,
                        };
                        foreach (var k in keys) tallyAll[k] = tallyAll.GetValueOrDefault(k) + 1;
                        if (kind < 0) continue;
                        found++;
                        foreach (var k in keys) tallyPar[k] = tallyPar.GetValueOrDefault(k) + 1;
                        var va = voices[a]; var vb = voices[b];
                        int ia = CadentialTritoneProbe.IndexAt(va, t), ib = CadentialTritoneProbe.IndexAt(vb, t);
                        int pa = CadentialTritoneProbe.IndexAt(va, t - 1), pb = CadentialTritoneProbe.IndexAt(vb, t - 1);
                        string what = kind == 7 ? "fifths" : Math.Abs(va.Notes[ia].Pitch - vb.Notes[ib].Pitch) == 0 ? "unisons" : "octaves";
                        lines.Add($"{mov.Mass} / {mov.Name} ({mov.RelPath}): {what}, semibreve {(t - start) / S + 1} of {(end - start + S - 1) / S} "
                            + $"({through * 100:0}% through), {Place(t)}; {va.Name} {Name(va.Notes[pa].Pitch)} {Len(va.Notes[pa].OffTick - va.Notes[pa].OnTick)} to {Name(va.Notes[ia].Pitch)} {Len(va.Notes[ia].OffTick - va.Notes[ia].OnTick)}, "
                            + $"{vb.Name} {Name(vb.Notes[pb].Pitch)} {Len(vb.Notes[pb].OffTick - vb.Notes[pb].OnTick)} to {Name(vb.Notes[ib].Pitch)} {Len(vb.Notes[ib].OffTick - vb.Notes[ib].OnTick)}; "
                            + $"{cad}; {susp}; {(pairEntered ? "a voice of the two entered just before" : "no entry just before")}");
                    }
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"# Palestrina's parallel octaves, unisons and fifths ({movements.Count} {(all ? "movements" : "four-voice movements")})");
        sb.AppendLine();
        sb.AppendLine($"Written by `MovingTogetherProbe.ListPalestrinasParallels`. Moments where two voices both move: {moved}; of them in parallel octaves, unisons or fifths: {found}.");
        sb.AppendLine();
        sb.AppendLine("## By the movement's number of voices");
        sb.AppendLine();
        sb.AppendLine("| Voices | movements | moments where two voices both move | octaves or unisons | fifths | either, in 1,000 such moments |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var (vcount, t) in byCount)
            sb.AppendLine($"| {vcount} | {t.Movements} | {t.Moved} | {t.Octaves} | {t.Fifths} | {(t.Moved == 0 ? 0 : 1000.0 * (t.Octaves + t.Fifths) / t.Moved):0.00} |");
        sb.AppendLine();
        sb.AppendLine("## Each one");
        sb.AppendLine();
        foreach (var l in lines) sb.AppendLine("* " + l);
        sb.AppendLine();
        sb.AppendLine("## Where they stand, against all the moments where two voices both move");
        sb.AppendLine();
        sb.AppendLine("| Place | parallels | share | all such moments | share |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var k in tallyAll.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            int p = tallyPar.GetValueOrDefault(k), q = tallyAll[k];
            sb.AppendLine($"| {k[4..].Trim()} | {p} | {(found == 0 ? 0 : 100.0 * p / found):0.0}% | {q} | {100.0 * q / moved:0.0}% |");
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>The same test as <c>CadenceOtherVoicesProbe</c>'s: two voices that both strike a
    /// new note at <paramref name="t"/>, each having sounded another pitch just before
    /// (<paramref name="moved"/>); 0 where they move the same way an octave or a unison apart
    /// before and after, 7 where a perfect fifth apart before and after, -1 otherwise.</summary>
    private static int ParallelPerfectAt(VoicePart a, VoicePart b, long t, out bool moved)
    {
        moved = false;
        int pa = CadentialTritoneProbe.IndexAt(a, t - 1), qa = CadentialTritoneProbe.IndexAt(a, t);
        int pb = CadentialTritoneProbe.IndexAt(b, t - 1), qb = CadentialTritoneProbe.IndexAt(b, t);
        if (pa < 0 || qa < 0 || pb < 0 || qb < 0 || a.Notes[qa].OnTick != t || b.Notes[qb].OnTick != t) return -1;
        int a0 = a.Notes[pa].Pitch, a1 = a.Notes[qa].Pitch, b0 = b.Notes[pb].Pitch, b1 = b.Notes[qb].Pitch;
        if (a1 == a0 || b1 == b0) return -1;
        moved = true;
        if (Math.Sign(a1 - a0) != Math.Sign(b1 - b0)) return -1;
        int before = Mod12(Math.Abs(a0 - b0)), after = Mod12(Math.Abs(a1 - b1));
        return (before == 0 || before == 7) && before == after ? before : -1;
    }
}

using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// CHAIN LENGTHS (mode "chain-lengths", 2026-09-05, his commission: "I see
// many runs in the corpus that are long, though they are long by being
// handed from one voice to the other. Look through the corpus for such runs
// and see if you can do a quantitative analysis of that technique and the
// length of such runs and their frequency by length.")
//
// The measured object is EXACTLY the composite run of PASSED_RUNS.md — a
// chain of per-voice segments linked by his two seam tranches under the
// ruled run-to-run floor (C84.2/C84.3) — built by PassedRuns.Measure
// unchanged, so no second definition of a run, a seam, or a chain exists.
// This battery measures the CHAINS THEMSELVES as objects:
//   - frequency by length in SEGMENTS (how many voices' stretches the
//     motion passes through);
//   - frequency by length in SHORT NOTES (the total quick notes carried);
//   - frequency by TIME SPAN in semibreves (768 ticks at the house Tpq 192,
//     first quick onset to last quick release, delays included);
//   - the voices involved (distinct count; whether a chain of three or more
//     segments RETURNS to a voice it already used);
//   - rates per movement and per 100 semibreves of music, by length class.
// Masses and motets side by side where the motet set is present, through
// the identical code in one process.
//
// Stated reading notes (knobs unchanged, C84.4 standing): a chain of ONE
// segment is exactly a per-voice run — the single-segment column is the
// baseline the handed chains are read against; the linking takes at most
// one continuation per segment (the PASSED_RUNS policy), so these are
// paths in time, never branching sets, and a fork chooses seamless first,
// then the earlier start. Measure only; the reading is his.
// Results: Results/CHAIN_LENGTHS.md + chain_lengths.csv (one row per chain).
// ─────────────────────────────────────────────────────────────────────────────
static class ChainLengths
{
    const long SemibreveTicks = 768;    // knob: a semibreve (whole note) at Tpq 192

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"mass corpus: {movs.Count} movements");
        var massWorks = movs.Select(MassVelocity.Adapt).Where(m => m.Voices.Count > 0).ToList();
        var masses = massWorks.Select(m => (m, PassedRuns.Measure(m))).ToList();

        List<(MotetVelocity.Motet, PassedRuns.WorkResult)>? motets = null;
        if (Directory.Exists(MotetVelocity.MotetCorpusRoot))
        {
            motets = Directory.GetFiles(MotetVelocity.MotetCorpusRoot, "*.mid")
                .OrderBy(p => p).Select(MotetVelocity.Load)
                .Select(m => (m, PassedRuns.Measure(m))).ToList();
            Console.WriteLine($"motet corpus: {motets.Count} core files (comparison columns)");
        }
        else
            Console.Error.WriteLine(
                $"motet corpus not found at {MotetVelocity.MotetCorpusRoot} — mass columns only");

        string md = Report(masses, motets);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "CHAIN_LENGTHS.md"), md);
        WriteCsv(masses);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    static double MovementSemibreves(MotetVelocity.Motet m)
    {
        long a = m.Voices.Min(v => v.Notes[0].On);
        long b = m.Voices.Max(v => v.Notes[^1].Off);
        return Math.Max(1, b - a) / (double)SemibreveTicks;
    }

    static double SpanSb(PassedRuns.Chain c) => (c.SpanEnd - c.SpanStart) / (double)SemibreveTicks;

    static int DistinctVoices(PassedRuns.Chain c) => c.Segs.Select(s => s.Voice).Distinct().Count();

    static bool ReturnsToAVoice(PassedRuns.Chain c)
    {
        var seen = new HashSet<MotetVelocity.MVoice>();
        MotetVelocity.MVoice? prev = null;
        foreach (var s in c.Segs)
        {
            if (seen.Contains(s.Voice) && s.Voice != prev) return true;
            seen.Add(s.Voice); prev = s.Voice;
        }
        return false;
    }

    static string Report(
        List<(MotetVelocity.Motet M, PassedRuns.WorkResult W)> masses,
        List<(MotetVelocity.Motet M, PassedRuns.WorkResult W)>? motets)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);
        string Pct(double n, double d) => d > 0 ? $"{100.0 * n / d:0.0}%" : "—";

        var sides = motets is null
            ? new[] { ("masses", masses) }
            : new[] { ("masses", masses), ("motets", motets) };

        L("# Chain lengths — runs handed from voice to voice, measured as whole objects (C88 continued)");
        L();
        L("Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run chain-lengths`), " +
          "2026-09-05, at his commission: many corpus runs are long BY BEING HANDED from one " +
          "voice to another — quantify the technique, the length of such runs, and their " +
          "frequency by length. The object is PASSED_RUNS.md's composite run, built by the " +
          "identical code (a chain of per-voice segments linked by the two seam tranches, " +
          "run-to-run only, at most one continuation per segment); a chain of one segment is " +
          "exactly a per-voice run and serves as the baseline column. Time spans count from " +
          "the first quick onset to the last quick release, delays included, in semibreves " +
          "(768 ticks). Measure only; the reading is his.");
        L();

        L("## 1. Census");
        L();
        foreach (var (label, works) in sides)
        {
            var chains = works.SelectMany(w => w.W.Chains).ToList();
            int passed = chains.Count(c => c.Segs.Count >= 2);
            double sbTotal = works.Sum(w => MovementSemibreves(w.M));
            L($"- {label}: {works.Count} movements, {sbTotal:N0} semibreves of music; " +
              $"{chains.Count:N0} chains, of which {passed:N0} handed (two or more segments, " +
              $"{Pct(passed, chains.Count)}); handed chains per movement {(double)passed / works.Count:0.00}, " +
              $"per 100 semibreves {100.0 * passed / sbTotal:0.00}.");
        }
        L();

        L("## 2. Frequency by length in SEGMENTS — how many voices' stretches the motion passes through");
        L();
        L("Count of chains, share of all chains, and share of ALL quick notes carried, per corpus.");
        L();
        L("| segments | " + string.Join(" | ", sides.Select(s => $"{s.Item1}: chains / share / note share")) + " |");
        L("|---|" + string.Concat(Enumerable.Repeat("---|", sides.Length)));
        foreach (var cls in new[] { "1", "2", "3", "4", "5", "6+" })
        {
            var cellsTxt = new List<string>();
            foreach (var (_, works) in sides)
            {
                var chains = works.SelectMany(w => w.W.Chains).ToList();
                long allNotes = chains.Sum(c => (long)c.TotalNotes);
                var inCls = chains.Where(c => InClass(c.Segs.Count, cls)).ToList();
                cellsTxt.Add($"{inCls.Count:N0} / {Pct(inCls.Count, chains.Count)} / " +
                             $"{Pct(inCls.Sum(c => (long)c.TotalNotes), allNotes)}");
            }
            L($"| {cls} | " + string.Join(" | ", cellsTxt) + " |");
        }
        L();

        L("## 3. Frequency by length in SHORT NOTES — single-voice runs against handed chains");
        L();
        L("| total quick notes | " + string.Join(" | ", sides.Select(s =>
            $"{s.Item1}: single-segment / handed")) + " |");
        L("|---|" + string.Concat(Enumerable.Repeat("---|", sides.Length)));
        foreach (var (lo, hi, name) in new[]
                 { (3, 5, "3-5"), (6, 9, "6-9"), (10, 14, "10-14"),
                   (15, 19, "15-19"), (20, 29, "20-29"), (30, int.MaxValue, "30+") })
        {
            var cellsTxt = new List<string>();
            foreach (var (_, works) in sides)
            {
                var chains = works.SelectMany(w => w.W.Chains).ToList();
                var single = chains.Where(c => c.Segs.Count == 1).ToList();
                var handed = chains.Where(c => c.Segs.Count >= 2).ToList();
                int s1 = single.Count(c => c.TotalNotes >= lo && c.TotalNotes <= hi);
                int h1 = handed.Count(c => c.TotalNotes >= lo && c.TotalNotes <= hi);
                cellsTxt.Add($"{s1:N0} ({Pct(s1, single.Count)}) / {h1:N0} ({Pct(h1, handed.Count)})");
            }
            L($"| {name} | " + string.Join(" | ", cellsTxt) + " |");
        }
        L();
        foreach (var (label, works) in sides)
        {
            var chains = works.SelectMany(w => w.W.Chains).ToList();
            var single = chains.Where(c => c.Segs.Count == 1).Select(c => c.TotalNotes)
                .OrderBy(x => x).ToList();
            var handed = chains.Where(c => c.Segs.Count >= 2).Select(c => c.TotalNotes)
                .OrderBy(x => x).ToList();
            L($"- {label}: median quick notes {Med(single)} single-segment vs {Med(handed)} handed; " +
              $"p90 {P(single, 0.9)} vs {P(handed, 0.9)}; longest {(single.Count > 0 ? single[^1] : 0)} " +
              $"vs {(handed.Count > 0 ? handed[^1] : 0)}.");
        }
        L();

        L("## 4. Frequency by TIME SPAN in semibreves — handed chains only");
        L();
        L("| span (sb) | " + string.Join(" | ", sides.Select(s => $"{s.Item1}: chains / share")) + " |");
        L("|---|" + string.Concat(Enumerable.Repeat("---|", sides.Length)));
        foreach (var (lo, hi, name) in new[]
                 { (0.0, 1.0, "under 1"), (1.0, 2.0, "1-2"), (2.0, 4.0, "2-4"),
                   (4.0, 8.0, "4-8"), (8.0, double.MaxValue, "8+") })
        {
            var cellsTxt = new List<string>();
            foreach (var (_, works) in sides)
            {
                var handed = works.SelectMany(w => w.W.Chains)
                    .Where(c => c.Segs.Count >= 2).ToList();
                int n = handed.Count(c => SpanSb(c) >= lo && SpanSb(c) < hi);
                cellsTxt.Add($"{n:N0} / {Pct(n, handed.Count)}");
            }
            L($"| {name} | " + string.Join(" | ", cellsTxt) + " |");
        }
        L();

        L("## 5. The voices a handed chain passes through");
        L();
        foreach (var (label, works) in sides)
        {
            var handed = works.SelectMany(w => w.W.Chains).Where(c => c.Segs.Count >= 2).ToList();
            var byVoices = handed.GroupBy(DistinctVoices).OrderBy(g => g.Key)
                .Select(g => $"{g.Key} voices {Pct(g.Count(), handed.Count)}");
            var threePlus = handed.Where(c => c.Segs.Count >= 3).ToList();
            L($"- {label}: {string.Join(", ", byVoices)}; of chains with three or more " +
              $"segments ({threePlus.Count:N0}), {Pct(threePlus.Count(ReturnsToAVoice), threePlus.Count)} " +
              "RETURN to a voice already used (the alternating exchange).");
        }
        L();

        L("## 6. The longest handed chains — masses");
        L();
        var top = masses.SelectMany(w => w.W.Chains.Where(c => c.Segs.Count >= 2)
                .Select(c => (w.M.File, C: c)))
            .OrderByDescending(x => x.C.TotalNotes).Take(8).ToList();
        L("| file | segments | quick notes | span (sb) | distinct voices |");
        L("|---|---|---|---|---|");
        foreach (var (file, c) in top)
            L($"| {file} | {c.Segs.Count} | {c.TotalNotes} | {SpanSb(c):0.0} | {DistinctVoices(c)} |");
        L();
        L("## 7. Per-chain rows");
        L();
        L("`chain_lengths.csv`: one row per mass chain — file, segments, quick notes, span in " +
          "semibreves, distinct voices, returns-to-a-voice, seamless and delayed seam counts.");
        return sb.ToString();

        static bool InClass(int segs, string cls) => cls switch
        {
            "6+" => segs >= 6,
            _ => segs == int.Parse(cls),
        };
        static string Med(List<int> xs) => xs.Count == 0 ? "—" : xs[xs.Count / 2].ToString();
        static string P(List<int> xs, double p) => xs.Count == 0 ? "—"
            : xs[Math.Min(xs.Count - 1, (int)(xs.Count * p))].ToString();
    }

    static void WriteCsv(List<(MotetVelocity.Motet M, PassedRuns.WorkResult W)> masses)
    {
        var sb = new StringBuilder();
        sb.AppendLine("file,segments,quick_notes,span_sb,distinct_voices,returns_to_a_voice," +
                      "seamless_seams,delayed_seams");
        foreach (var (m, w) in masses)
            foreach (var c in w.Chains)
                sb.AppendLine(string.Join(",",
                    m.File.Contains(',') ? $"\"{m.File}\"" : m.File,
                    c.Segs.Count, c.TotalNotes, SpanSb(c).ToString("0.000"),
                    DistinctVoices(c), ReturnsToAVoice(c) ? 1 : 0,
                    c.Seams.Count(s => s.Seamless), c.Seams.Count(s => !s.Seamless)));
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "chain_lengths.csv"), sb.ToString());
    }
}

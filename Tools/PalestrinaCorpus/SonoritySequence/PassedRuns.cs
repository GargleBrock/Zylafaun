using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// PASSED RUNS (mode "passed-runs", 2026-09-04, his commission: runs are
// sometimes passed from one voice to another; the handoff divides into those
// that start EXACTLY at the end of the prior segment — no interruption — and
// those that start with a delay of at most TWICE the duration of the run's
// notes ("If the run were eighths, the maximum delay here would be a quarter").
// And: what percent of a work is covered by such runs.)
//
// The composite reading. A SEGMENT is a maximal chain of short notes in ONE
// voice (the same short/chaining definitions as MotetVelocity, any length).
// A segment may be CONTINUED by a segment in ANOTHER voice, per his ruling:
//   - SEAMLESS: the continuation's first note starts at the prior segment's
//     end (within the standing gap tolerance of Tpq/8, which is what "exactly"
//     can mean in the motets' transcriptions; kern ticks are exact).
//   - DELAYED: the continuation starts after that, by at most 2x the prior
//     segment's mean short-note duration.
// A COMPOSITE RUN is a chain of linked segments totaling at least three short
// notes — the same three-note floor the per-voice battery uses. A composite
// of one segment is exactly a per-voice run.
//
// The seam's PITCH interval is NOT a condition — it is measured. Whether the
// new voice takes up near the old voice's last pitch (a line passed) or
// elsewhere (momentum passed, each line its own) is what the seam-interval
// table answers; filtering on it would assume the answer.
//
// Linking knobs, stated before the run: only segments of at least
// CanonicalMinSegLen short notes link (his ruling 2026-09-04, "I accept 1b" —
// passing means run-to-run; §6 re-runs the linking at the unruled settings);
// a segment continues at most one prior and is continued by at most one
// successor; when several segments could take up the same run, seamless beats
// delayed, then the earlier start, then the smaller seam interval.
// Continuation is cross-voice only (a same-voice gap is a rest in the line,
// as before). Every knob is his to move.
//
// COVERAGE: the union of composite runs' time spans (first short note's onset
// to last short note's release) over the movement's own span (first onset to
// last release), one percentage per work — reported for ALL composite runs
// and for PASSED runs (two or more segments) separately, since "such runs"
// can mean either.
//
// Measure only; nothing is wired anywhere. Both corpora run through the
// identical code in one process, masses beside motets.
// ─────────────────────────────────────────────────────────────────────────────
static class PassedRuns
{
    internal sealed record Seg(MotetVelocity.MVoice Voice, int I0, int J,
        long On, long End, double MeanDur, int FirstPitch, int LastPitch, int Len);

    internal sealed record Seam(Seg From, Seg To, long Gap, bool Seamless, int PitchInterval);

    internal sealed class Chain
    {
        public required List<Seg> Segs;
        public required List<Seam> Seams;
        public int TotalNotes => Segs.Sum(s => s.Len);
        public long SpanStart => Segs[0].On;
        public long SpanEnd => Segs[^1].End;
    }

    internal sealed class WorkResult
    {
        public required string File;
        public required List<Chain> Chains;          // qualifying: >= 3 short notes
        public required double CoverageAll;          // 0..1 of the movement's span
        public required double CoveragePassed;
        public int Segments;                         // all segments, any length
    }

    sealed class CorpusResult
    {
        public required string Label;
        public required List<WorkResult> Works;
        public List<Chain> Chains => Works.SelectMany(w => w.Chains).ToList();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"mass corpus: {movs.Count} movements");
        var massWorks = movs.Select(MassVelocity.Adapt)
            .Where(m => m.Voices.Count > 0).ToList();
        CorpusResult MkMasses(int ms) => new()
            { Label = "masses", Works = massWorks.Select(m => Measure(m, ms)).ToList() };
        var masses = MkMasses(CanonicalMinSegLen);

        List<MotetVelocity.Motet>? motetWorks = null;
        CorpusResult? motets = null;
        if (Directory.Exists(MotetVelocity.MotetCorpusRoot))
        {
            motetWorks = Directory.GetFiles(MotetVelocity.MotetCorpusRoot, "*.mid")
                .OrderBy(p => p).Select(MotetVelocity.Load).ToList();
            motets = new CorpusResult
            {
                Label = "motets",
                Works = motetWorks.Select(m => Measure(m, CanonicalMinSegLen)).ToList(),
            };
            Console.WriteLine($"motet corpus: {motets.Works.Count} core files");
        }
        else
            Console.Error.WriteLine(
                $"motet corpus not found at {MotetVelocity.MotetCorpusRoot} — mass columns only");

        // the sensitivity rows: the same linking at the settings NOT ruled canonical
        var sens = new List<(int MinSeg, CorpusResult M, CorpusResult? T)>();
        foreach (int ms in new[] { 1, 2 })
            sens.Add((ms, MkMasses(ms), motetWorks is null ? null : new CorpusResult
                { Label = "motets", Works = motetWorks.Select(m => Measure(m, ms)).ToList() }));

        string md = Report(masses, motets, sens);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "PASSED_RUNS.md"), md);
        WriteCsvs(masses, motets);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    // ── one work: segments, links, chains, coverage ─────────────────────────
    // His ruling 2026-09-04 ("I accept 1b"): passing means run-to-run — a
    // segment shorter than MinSegLen neither continues a run nor is continued
    // by one. The canonical report runs at 3 (a run's own floor); the
    // sensitivity table shows 1 and 2 so the ruling's weight stays visible.
    const int CanonicalMinSegLen = 3;

    internal static WorkResult Measure(MotetVelocity.Motet m) => Measure(m, CanonicalMinSegLen);

    static WorkResult Measure(MotetVelocity.Motet m, int minSegLen)
    {
        long shortMax = m.WalkingValue / 2;

        // 1. every voice's maximal short chains, any length
        var segs = new List<Seg>();
        foreach (var v in m.Voices)
        {
            var notes = v.Notes;
            int i0 = 0;
            while (i0 < notes.Count)
            {
                if (notes[i0].Dur > shortMax) { i0++; continue; }
                int j = i0;
                while (j + 1 < notes.Count
                       && notes[j + 1].Dur <= shortMax
                       && notes[j + 1].On - notes[j].Off <= MotetVelocity.GapTolerance) j++;
                int len = j - i0 + 1;
                segs.Add(new Seg(v, i0, j, notes[i0].On, notes[j].Off,
                    Enumerable.Range(i0, len).Average(k => (double)notes[k].Dur),
                    notes[i0].Pitch, notes[j].Pitch, len));
                i0 = j + 1;
            }
        }
        segs.Sort((a, b) => a.On.CompareTo(b.On));

        // 2. links: each segment claims at most one cross-voice continuation
        var next = new Dictionary<Seg, Seam>();
        var claimed = new HashSet<Seg>();
        foreach (var s in segs.OrderBy(s => s.End))
        {
            if (s.Len < minSegLen) continue;
            long window = Math.Max(MotetVelocity.GapTolerance, (long)(2 * s.MeanDur));
            Seam? best = null;
            foreach (var t in segs)
            {
                if (t.Voice == s.Voice || claimed.Contains(t) || t == s) continue;
                if (t.Len < minSegLen) continue;
                long gap = t.On - s.End;
                if (gap < -MotetVelocity.GapTolerance || gap > window) continue;
                bool seamless = Math.Abs(gap) <= MotetVelocity.GapTolerance;
                var cand = new Seam(s, t, Math.Max(0, gap), seamless,
                    t.FirstPitch - s.LastPitch);
                if (best is null
                    || (cand.Seamless && !best.Seamless)
                    || (cand.Seamless == best.Seamless
                        && (cand.To.On < best.To.On
                            || (cand.To.On == best.To.On
                                && Math.Abs(cand.PitchInterval) < Math.Abs(best.PitchInterval)))))
                    best = cand;
            }
            if (best is not null) { next[s] = best; claimed.Add(best.To); }
        }

        // 3. chains from unclaimed heads; qualifying = three short notes total
        var chains = new List<Chain>();
        foreach (var head in segs)
        {
            if (claimed.Contains(head)) continue;
            var cSegs = new List<Seg> { head };
            var cSeams = new List<Seam>();
            var s = head;
            while (next.TryGetValue(s, out var seam))
            { cSeams.Add(seam); cSegs.Add(seam.To); s = seam.To; }
            if (cSegs.Sum(x => x.Len) >= 3)
                chains.Add(new Chain { Segs = cSegs, Seams = cSeams });
        }

        // 4. coverage of the movement's span
        long spanStart = m.Voices.Min(v => v.Notes[0].On);
        long spanEnd = m.Voices.Max(v => v.Notes[^1].Off);
        double span = Math.Max(1, spanEnd - spanStart);
        double Union(IEnumerable<Chain> cs)
        {
            var iv = cs.Select(c => (c.SpanStart, c.SpanEnd)).OrderBy(x => x.SpanStart).ToList();
            long total = 0;
            long curA = long.MinValue, curB = long.MinValue;
            foreach (var (a, b) in iv)
            {
                if (a > curB)
                {
                    if (curB > curA) total += curB - curA;
                    curA = a; curB = b;
                }
                else curB = Math.Max(curB, b);
            }
            if (curB > curA) total += curB - curA;
            return total / span;
        }

        return new WorkResult
        {
            File = m.File,
            Chains = chains,
            CoverageAll = Union(chains),
            CoveragePassed = Union(chains.Where(c => c.Segs.Count >= 2)),
            Segments = segs.Count,
        };
    }

    // ── the report ──────────────────────────────────────────────────────────
    static string Report(CorpusResult masses, CorpusResult? motets,
        List<(int MinSeg, CorpusResult M, CorpusResult? T)> sens)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);
        string Pct(double n, double d) => d > 0 ? $"{100.0 * n / d:0.0}%" : "—";
        var sides = motets is null ? new[] { masses } : new[] { masses, motets };

        L("# Passed runs — quick motion handed from voice to voice, and its coverage of the work");
        L();
        L("Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run passed-runs`), " +
          "2026-09-04, at his commission: the per-voice velocity battery does not see a run " +
          "passed between voices, so this composite reading links a voice's chain of short " +
          "notes to another voice's chain per his two tranches — SEAMLESS (the continuation " +
          "starts exactly at the prior segment's end) and DELAYED (a gap of at most twice the " +
          "prior segment's mean short-note duration: eighths allow at most a quarter's delay) " +
          "— and asks what percent of a work such runs cover. The seam's pitch interval is " +
          "measured, never filtered: whether a LINE is passed or only the momentum is what " +
          "the seam-interval table answers. Passing is RUN-TO-RUN: only segments of at " +
          "least " + CanonicalMinSegLen + " short notes link (his ruling 2026-09-04, " +
          "accepting 1b; §6 shows the unruled settings). " +
          "Definitions and linking knobs are in the source " +
          "header, stated before the run; short/chaining definitions are MotetVelocity's, " +
          "unchanged.");
        L();

        L("## 1. Census");
        L();
        L("| | works | segments (any length) | composite runs (>= 3 short notes) | passed runs (>= 2 segments) | share of runs passed |");
        L("|---|---|---|---|---|---|");
        foreach (var c in sides)
        {
            var chains = c.Chains;
            int passed = chains.Count(ch => ch.Segs.Count >= 2);
            L($"| {c.Label} | {c.Works.Count:N0} | {c.Works.Sum(w => w.Segments):N0} | " +
              $"{chains.Count:N0} | {passed:N0} | {Pct(passed, chains.Count)} |");
        }
        L();
        L("Segments per passed run:");
        L();
        L("| segments | " + string.Join(" | ", sides.Select(c => c.Label)) + " |");
        L("|---|" + string.Concat(sides.Select(_ => "---|")));
        for (int k = 2; k <= 6; k++)
        {
            int kk = k;
            L($"| {(kk == 6 ? "6 or more" : kk.ToString())} | " + string.Join(" | ", sides.Select(c =>
            {
                var passed = c.Chains.Where(ch => ch.Segs.Count >= 2).ToList();
                return Pct(passed.Count(ch => Math.Min(ch.Segs.Count, 6) == kk), passed.Count);
            })) + " |");
        }
        L();

        L("## 2. The seams: his two tranches");
        L();
        L("| | seams | seamless (no interruption) | delayed (within 2x the note duration) |");
        L("|---|---|---|---|");
        foreach (var c in sides)
        {
            var seams = c.Chains.SelectMany(ch => ch.Seams).ToList();
            L($"| {c.Label} | {seams.Count:N0} | {Pct(seams.Count(s => s.Seamless), seams.Count)} | " +
              $"{Pct(seams.Count(s => !s.Seamless), seams.Count)} |");
        }
        L();
        L("What sizes of segment meet at a seam (the single-note-segment knob's actual weight):");
        L();
        L("| | both sides >= 3 short notes (run passed to run) | both sides >= 2 | a single-note segment on one side |");
        L("|---|---|---|---|");
        foreach (var c in sides)
        {
            var seams = c.Chains.SelectMany(ch => ch.Seams).ToList();
            L($"| {c.Label} | {Pct(seams.Count(s => s.From.Len >= 3 && s.To.Len >= 3), seams.Count)} | " +
              $"{Pct(seams.Count(s => s.From.Len >= 2 && s.To.Len >= 2), seams.Count)} | " +
              $"{Pct(seams.Count(s => s.From.Len == 1 || s.To.Len == 1), seams.Count)} |");
        }
        L();
        L("Delayed seams' gap, in units of the prior segment's short-note duration:");
        L();
        L("| gap | " + string.Join(" | ", sides.Select(c => c.Label)) + " |");
        L("|---|" + string.Concat(sides.Select(_ => "---|")));
        foreach (var (lo, hi, name) in new[]
                 { (0.0, 0.5, "up to half"), (0.5, 1.0, "half to one"),
                   (1.0, 1.5, "one to one-and-a-half"), (1.5, 2.01, "one-and-a-half to two") })
            L($"| {name} | " + string.Join(" | ", sides.Select(c =>
            {
                var del = c.Chains.SelectMany(ch => ch.Seams).Where(s => !s.Seamless).ToList();
                return Pct(del.Count(s => s.Gap / s.From.MeanDur > lo && s.Gap / s.From.MeanDur <= hi),
                           del.Count);
            })) + " |");
        L();

        L("## 3. What crosses the seam: the line, or only the momentum");
        L();
        L("The interval from the prior segment's last note to the continuation's first note:");
        L();
        L("| seam interval | " + string.Join(" | ", sides.Select(c => c.Label)) + " |");
        L("|---|" + string.Concat(sides.Select(_ => "---|")));
        foreach (var (test, name) in new (Func<int, bool>, string)[]
                 {
                     (iv => iv == 0, "same pitch"),
                     (iv => Math.Abs(iv) is 1 or 2, "step"),
                     (iv => Math.Abs(iv) is 3 or 4, "third"),
                     (iv => Math.Abs(iv) is >= 5 and <= 7, "fourth or fifth"),
                     (iv => Math.Abs(iv) > 7, "larger"),
                 })
            L($"| {name} | " + string.Join(" | ", sides.Select(c =>
            {
                var seams = c.Chains.SelectMany(ch => ch.Seams).ToList();
                return Pct(seams.Count(s => test(s.PitchInterval)), seams.Count);
            })) + " |");
        L();
        L("| | continuation takes up BELOW the prior voice's last note | above | same pitch |");
        L("|---|---|---|---|");
        foreach (var c in sides)
        {
            var seams = c.Chains.SelectMany(ch => ch.Seams).ToList();
            L($"| {c.Label} | {Pct(seams.Count(s => s.PitchInterval < 0), seams.Count)} | " +
              $"{Pct(seams.Count(s => s.PitchInterval > 0), seams.Count)} | " +
              $"{Pct(seams.Count(s => s.PitchInterval == 0), seams.Count)} |");
        }
        L();

        L("## 4. What the composite reading adds to the per-voice picture");
        L();
        L("| | composite run length, short notes (mean) | passed runs' length (mean) | longest passed run (short notes) |");
        L("|---|---|---|---|");
        foreach (var c in sides)
        {
            var chains = c.Chains;
            var passed = chains.Where(ch => ch.Segs.Count >= 2).ToList();
            L($"| {c.Label} | {chains.Average(ch => (double)ch.TotalNotes):0.0} | " +
              $"{(passed.Count > 0 ? passed.Average(ch => (double)ch.TotalNotes).ToString("0.0") : "—")} | " +
              $"{(passed.Count > 0 ? passed.Max(ch => ch.TotalNotes).ToString() : "—")} |");
        }
        L();

        L("## 5. Coverage: what percent of a work such runs occupy");
        L();
        L("The union of composite runs' time spans over the movement's own span, one " +
          "percentage per work; the distribution across works:");
        L();
        L("| | mean | median | p10 | p90 |");
        L("|---|---|---|---|---|");
        foreach (var c in sides)
        {
            string Row(Func<WorkResult, double> f)
            {
                var xs = c.Works.Select(f).OrderBy(x => x).ToList();
                return $"{xs.Average():P1} | {xs[xs.Count / 2]:P1} | " +
                       $"{xs[(int)(xs.Count * 0.1)]:P1} | {xs[(int)(xs.Count * 0.9)]:P1}";
            }
            L($"| {c.Label}, ALL composite runs | {Row(w => w.CoverageAll)} |");
            L($"| {c.Label}, PASSED runs only | {Row(w => w.CoveragePassed)} |");
        }
        L();

        L("## 6. The minimum-segment ruling's weight: the same linking at the unruled settings");
        L();
        L("His ruling 2026-09-04 (\"I accept 1b\"): passing means run-to-run, so the canonical " +
          "battery above links only segments of at least " + CanonicalMinSegLen + " short " +
          "notes. The rows below re-run the identical linking at the settings not ruled, so " +
          "the ruling's weight is visible and the knob stays movable:");
        L();
        L("| min segment | corpus | composite runs | share passed | seams | seamless share | coverage, all runs (mean) | coverage, passed only (mean) |");
        L("|---|---|---|---|---|---|---|---|");
        void SensRow(int ms, CorpusResult c)
        {
            var chains = c.Chains;
            var seams = chains.SelectMany(ch => ch.Seams).ToList();
            int passed = chains.Count(ch => ch.Segs.Count >= 2);
            L($"| {ms} | {c.Label} | {chains.Count:N0} | {Pct(passed, chains.Count)} | " +
              $"{seams.Count:N0} | {Pct(seams.Count(s => s.Seamless), seams.Count)} | " +
              $"{c.Works.Average(w => w.CoverageAll):P1} | " +
              $"{c.Works.Average(w => w.CoveragePassed):P1} |");
        }
        foreach (var (ms, mm, tt) in sens.OrderBy(x => x.MinSeg))
        {
            SensRow(ms, mm);
            if (tt is not null) SensRow(ms, tt);
        }
        SensRow(CanonicalMinSegLen, masses);
        if (motets is not null) SensRow(CanonicalMinSegLen, motets);
        L();

        L("## Limitations");
        L("- The minimum segment length is ruled at " + CanonicalMinSegLen + " (run-to-run " +
          "only, his 2026-09-04 acceptance); §6 carries the other settings so the ruling " +
          "can be revisited on numbers, not memory.");
        L("- Each segment continues at most one prior and takes at most one successor; where " +
          "two voices both take up a run, the linking priority (seamless, then earlier, then " +
          "nearer in pitch) picks one and the other starts its own chain. Branching is not " +
          "represented.");
        L("- 'Exactly at the end' is read with the standing gap tolerance (Tpq/8), which the " +
          "motets' transcriptions need; kern ticks are exact.");
        L("- Coverage counts the runs' own short-note spans; the arrival tone is not " +
          "included in a run's span.");
        L("- The per-voice battery's caveats carry over: modern motet transcriptions, " +
          "per-file walking-value normalization, no metric placement on either side.");
        return sb.ToString();
    }

    static void WriteCsvs(CorpusResult masses, CorpusResult? motets)
    {
        using (var w = new StreamWriter(Path.Combine(CorpusPaths.ResultsDir, "passed_runs_coverage.csv")))
        {
            w.WriteLine("Corpus,File,Segments,CompositeRuns,PassedRuns,CoverageAllPct,CoveragePassedPct");
            foreach (var c in motets is null ? new[] { masses } : new[] { masses, motets })
                foreach (var wk in c.Works)
                    w.WriteLine($"{c.Label},\"{wk.File}\",{wk.Segments},{wk.Chains.Count}," +
                                $"{wk.Chains.Count(ch => ch.Segs.Count >= 2)}," +
                                $"{100 * wk.CoverageAll:0.00},{100 * wk.CoveragePassed:0.00}");
        }
        using (var w = new StreamWriter(Path.Combine(CorpusPaths.ResultsDir, "passed_runs_seams.csv")))
        {
            w.WriteLine("Corpus,File,FromVoice,ToVoice,Tranche,GapTicks,GapOverNoteDur,PitchInterval," +
                        "FromSegNotes,ToSegNotes");
            foreach (var c in motets is null ? new[] { masses } : new[] { masses, motets })
                foreach (var wk in c.Works)
                    foreach (var s in wk.Chains.SelectMany(ch => ch.Seams))
                        w.WriteLine($"{c.Label},\"{wk.File}\",\"{s.From.Voice.Name}\"," +
                                    $"\"{s.To.Voice.Name}\",{(s.Seamless ? "seamless" : "delayed")}," +
                                    $"{s.Gap},{s.Gap / s.From.MeanDur:0.###},{s.PitchInterval}," +
                                    $"{s.From.Len},{s.To.Len}");
        }
    }
}

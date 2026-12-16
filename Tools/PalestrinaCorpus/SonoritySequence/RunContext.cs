using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// RUN CONTEXT (mode "run-context", 2026-09-05, C88 continued — his widening
// of the run-causes battery: "We need to look at the previous 2-4 measures
// and the following 2-4 measures, not just of one voice but of all the
// voices. We need to understand why they occur, where they occur, if we
// can.")
//
// RUN_CAUSES.md read the moment of the run. This battery reads its
// NEIGHBORHOOD: for every run, a profile of the whole texture over the
// source's own bars at offsets -4..+4 around the run's start bar, plus two
// structure-level views (placement across the movement's length; whether
// runs cluster in time beyond chance). Kern masses only — the bar grid is
// the source's own.
//
// PER-BAR METRICS, each expressed as a RATIO to the same movement's own
// average bar (the control: 1.00 = an ordinary bar of that movement;
// register uses a DIFFERENCE in semitones instead of a ratio):
//   - attack density, all voices, and the same EXCLUDING the run's voice
//     (so bar 0 is not inflated by the run being measured);
//   - run coverage: the share of the bar's ticks covered by ANY voice's
//     collected run span;
//   - sounding thickness: sounding voice-time over voice-time;
//   - joint attacks: onset moments where two or more voices strike within
//     the chain tolerance, per bar;
//   - breaths: a voice's note ending into a rest of at least one walking
//     value (the segment boundary of CollectRuns), counted at the bar of
//     the note's end;
//   - register: time-weighted mean sounding pitch, minus the movement's.
//
// STRUCTURE VIEWS: run starts per movement DECILE (bars normalized to
// tenths of the movement) against the decile's share of bars; CLUSTERING =
// the share of runs with another run (any voice) starting within one bar,
// against the mean of 50 SHUFFLES that redraw each run's start bar
// uniformly (seed 88, fixed — determinism), plus the variance-to-mean
// ratio of per-bar run-start counts, observed vs shuffled.
//
// DEFINITIONS ARE STATED KNOBS (C84.1's pattern, C84.4 standing): window =
// 4 source bars each side, every offset reported separately so 2-bar and
// 4-bar readings coexist; runs/short/segments from CollectRuns unchanged;
// co-attack tolerance = GapTolerance; shuffle count 50, seed 88. The
// profile shows correlation in time, never causation, and nothing here
// reads text or liturgy. Measure only; the reading and the ruling are HIS.
// Results: Results/RUN_CONTEXT.md + run_context.csv (one row per run).
// ─────────────────────────────────────────────────────────────────────────────
static class RunContext
{
    const long Tol = MotetVelocity.GapTolerance;
    const int Window = 4;           // knob: bars each side
    const int Shuffles = 50;        // knob
    const int ShuffleSeed = 88;     // knob: fixed for reproducibility

    // per-movement, per-bar texture readings (absolute; ratios taken later)
    sealed class BarGrid
    {
        public required long[] BarStart;        // ascending; BarStart[i+1]-BarStart[i] = bar length
        public required double[] AttacksAll;
        public required double[][] AttacksByVoice;
        public required double[] RunCoverage;   // 0..1 share of bar ticks under any run span
        public required double[] Sounding;      // 0..1 sounding voice-time share
        public required double[] JointAttacks;  // onset clusters with >= 2 voices
        public required double[] Breaths;
        public required double[] MeanPitch;     // time-weighted; NaN where nothing sounds
        public int Bars => BarStart.Length - 1; // last entry = movement end sentinel
        public int BarOf(long t)
        {
            int lo = 0, hi = Bars - 1, ans = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (BarStart[mid] <= t) { ans = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return ans >= 0 && t < BarStart[ans + 1] ? ans : -1;
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"mass corpus: {movs.Count} movements");
        var masses = movs.Select(MassVelocity.Adapt).Where(m => m.Voices.Count > 0).ToList();

        // profile accumulators: [offset+Window] -> (sum of ratios, n)
        int cells = 2 * Window + 1;
        var attAll = new double[cells]; var attOther = new double[cells];
        var cov = new double[cells]; var snd = new double[cells];
        var joint = new double[cells]; var breath = new double[cells];
        var pitch = new double[cells]; var nCell = new long[cells]; var nPitch = new long[cells];

        // structure accumulators
        var decileRunStarts = new long[10]; var decileBars = new long[10];
        long clustered = 0, clusterable = 0;
        double shuffledClusteredSum = 0, shuffledClusterableSum = 0;
        double fanoObsSum = 0, fanoShufSum = 0; int fanoMovs = 0;
        var rng = new Random(ShuffleSeed);

        var csv = new StringBuilder();
        csv.AppendLine("file,bucket,start_bar,bars_in_movement,decile,nearest_other_run_bars");

        int totalRuns = 0, gridlessMovs = 0;
        foreach (var m in masses)
        {
            var runsByVoice = new Dictionary<MotetVelocity.MVoice, List<MotetVelocity.VelocityRun>>();
            foreach (var v in m.Voices)
            {
                var lst = new List<MotetVelocity.VelocityRun>();
                MotetVelocity.CollectRuns(m, v, lst);
                runsByVoice[v] = lst;
            }
            var grid = BuildGrid(m, runsByVoice);
            if (grid is null || grid.Bars < 2) { gridlessMovs++; continue; }

            // movement means (the control): mean over the movement's bars
            double mAttAll = grid.AttacksAll.Average();
            double mCov = grid.RunCoverage.Average();
            double mSnd = grid.Sounding.Average();
            double mJoint = grid.JointAttacks.Average();
            double mBreath = grid.Breaths.Average();
            var pitched = grid.MeanPitch.Where(p => !double.IsNaN(p)).ToList();
            double mPitch = pitched.Count > 0 ? pitched.Average() : double.NaN;

            // every run's start bar, movement-wide (for clustering + deciles)
            var startBars = new List<(int Bar, MotetVelocity.VelocityRun R)>();
            foreach (var v in m.Voices)
                foreach (var r in runsByVoice[v])
                {
                    int b = grid.BarOf(v.Notes[r.Start].On);
                    if (b >= 0) startBars.Add((b, r));
                }

            foreach (var v in m.Voices)
            {
                double mAttOther = m.Voices.Count > 1
                    ? Enumerable.Range(0, grid.Bars).Average(b =>
                        grid.AttacksAll[b] - grid.AttacksByVoice[m.Voices.IndexOf(v)][b])
                    : 0;
                int vi = m.Voices.IndexOf(v);
                foreach (var r in runsByVoice[v])
                {
                    long t0 = v.Notes[r.Start].On;
                    int b0 = grid.BarOf(t0);
                    if (b0 < 0) continue;
                    totalRuns++;

                    for (int d = -Window; d <= Window; d++)
                    {
                        int b = b0 + d;
                        if (b < 0 || b >= grid.Bars) continue;
                        int c = d + Window;
                        nCell[c]++;
                        if (mAttAll > 0) attAll[c] += grid.AttacksAll[b] / mAttAll;
                        if (mAttOther > 0)
                            attOther[c] += (grid.AttacksAll[b] - grid.AttacksByVoice[vi][b]) / mAttOther;
                        if (mCov > 0) cov[c] += grid.RunCoverage[b] / mCov;
                        if (mSnd > 0) snd[c] += grid.Sounding[b] / mSnd;
                        if (mJoint > 0) joint[c] += grid.JointAttacks[b] / mJoint;
                        if (mBreath > 0) breath[c] += grid.Breaths[b] / mBreath;
                        if (!double.IsNaN(mPitch) && !double.IsNaN(grid.MeanPitch[b]))
                        { pitch[c] += grid.MeanPitch[b] - mPitch; nPitch[c]++; }
                    }

                    // structure rows
                    int dec = Math.Min(9, 10 * b0 / grid.Bars);
                    decileRunStarts[dec]++;
                    int nearest = int.MaxValue;
                    foreach (var (ob, or) in startBars)
                        if (!ReferenceEquals(or, r) && Math.Abs(ob - b0) < nearest)
                            nearest = Math.Abs(ob - b0);
                    if (startBars.Count > 1)
                    {
                        clusterable++;
                        if (nearest <= 1) clustered++;
                    }
                    csv.AppendLine(string.Join(",",
                        m.File.Contains(',') ? $"\"{m.File}\"" : m.File, v.Bucket,
                        b0, grid.Bars, dec, nearest == int.MaxValue ? "" : nearest.ToString()));
                }
            }

            for (int b = 0; b < grid.Bars; b++)
                decileBars[Math.Min(9, 10 * b / grid.Bars)]++;

            // clustering shuffles + variance-to-mean, this movement
            if (startBars.Count > 1)
            {
                var perBar = new int[grid.Bars];
                foreach (var (b, _) in startBars) perBar[b]++;
                double mean = (double)startBars.Count / grid.Bars;
                double var0 = perBar.Average(x => (x - mean) * (x - mean));
                fanoObsSum += var0 / mean; fanoMovs++;

                double shufFano = 0;
                for (int s = 0; s < Shuffles; s++)
                {
                    var bars = new int[startBars.Count];
                    var counts = new int[grid.Bars];
                    for (int i = 0; i < bars.Length; i++)
                    { bars[i] = rng.Next(grid.Bars); counts[bars[i]]++; }
                    long cl = 0;
                    for (int i = 0; i < bars.Length; i++)
                    {
                        int self = bars[i];
                        bool near = counts[self] > 1
                            || (self > 0 && counts[self - 1] > 0)
                            || (self + 1 < grid.Bars && counts[self + 1] > 0);
                        if (near) cl++;
                    }
                    shuffledClusteredSum += (double)cl / Shuffles;
                    shuffledClusterableSum += (double)bars.Length / Shuffles;
                    double svar = counts.Average(x => (x - mean) * (x - mean));
                    shufFano += svar / mean / Shuffles;
                }
                fanoShufSum += shufFano;
            }
        }

        string md = Report(masses.Count, gridlessMovs, totalRuns, cells,
            attAll, attOther, cov, snd, joint, breath, pitch, nCell, nPitch,
            decileRunStarts, decileBars,
            clustered, clusterable, shuffledClusteredSum, shuffledClusterableSum,
            fanoObsSum, fanoShufSum, fanoMovs);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "RUN_CONTEXT.md"), md);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "run_context.csv"), csv.ToString());
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    static BarGrid? BuildGrid(MotetVelocity.Motet m,
        Dictionary<MotetVelocity.MVoice, List<MotetVelocity.VelocityRun>> runsByVoice)
    {
        if (m.TimeSigs is null || m.TimeSigs.Count == 0) return null;
        long movEnd = m.Voices.Max(v => v.Notes[^1].Off);

        // bar starts from each signature until the next (or the movement end)
        var starts = new List<long>();
        var sigs = m.TimeSigs.Where(ts => ts.BarTicks > 0).OrderBy(ts => ts.Tick).ToList();
        if (sigs.Count == 0) return null;
        for (int i = 0; i < sigs.Count; i++)
        {
            long until = i + 1 < sigs.Count ? sigs[i + 1].Tick : movEnd;
            for (long t = sigs[i].Tick; t < until; t += sigs[i].BarTicks)
                if (starts.Count == 0 || t > starts[^1]) starts.Add(t);
        }
        if (starts.Count < 2) return null;
        starts.Add(Math.Max(movEnd, starts[^1] + 1));    // end sentinel
        int bars = starts.Count - 1;

        var g = new BarGrid
        {
            BarStart = starts.ToArray(),
            AttacksAll = new double[bars],
            AttacksByVoice = m.Voices.Select(_ => new double[bars]).ToArray(),
            RunCoverage = new double[bars],
            Sounding = new double[bars],
            JointAttacks = new double[bars],
            Breaths = new double[bars],
            MeanPitch = new double[bars],
        };

        var soundTicks = new double[bars];
        var voiceTicks = new double[bars];
        var pitchTickSum = new double[bars];
        var coverTicks = new double[bars];
        var onsetsPerBar = new List<long>[bars];
        for (int b = 0; b < bars; b++) onsetsPerBar[b] = new List<long>();

        for (int vi = 0; vi < m.Voices.Count; vi++)
        {
            var v = m.Voices[vi];
            foreach (var n in v.Notes)
            {
                int b = g.BarOf(n.On);
                if (b >= 0)
                {
                    g.AttacksAll[b]++; g.AttacksByVoice[vi][b]++;
                    onsetsPerBar[b].Add(n.On);
                }
                // spread the note's sounding time over the bars it crosses
                for (int bb = Math.Max(0, g.BarOf(n.On)); bb < bars && g.BarStart[bb] < n.Off; bb++)
                {
                    long lo = Math.Max(n.On, g.BarStart[bb]);
                    long hi = Math.Min(n.Off, g.BarStart[bb + 1]);
                    if (hi > lo)
                    { soundTicks[bb] += hi - lo; pitchTickSum[bb] += (double)(hi - lo) * n.Pitch; }
                }
            }
            // breaths: a note ending into a rest of at least one walking value
            for (int i = 0; i + 1 < v.Notes.Count; i++)
                if (v.Notes[i + 1].On - v.Notes[i].Off >= m.WalkingValue)
                {
                    int b = g.BarOf(Math.Max(0, v.Notes[i].Off - 1));
                    if (b >= 0) g.Breaths[b]++;
                }
            // run coverage (per voice; union across voices approximated by sum
            // capped at bar length — same-voice spans never overlap, and
            // cross-voice overlap is itself texture, so the CAP is stated)
            foreach (var r in runsByVoice[v])
            {
                long rs = v.Notes[r.Start].On;
                long re = v.Notes[r.Start + r.Length - 1].Off;
                for (int bb = Math.Max(0, g.BarOf(rs)); bb < bars && g.BarStart[bb] < re; bb++)
                {
                    long lo = Math.Max(rs, g.BarStart[bb]);
                    long hi = Math.Min(re, g.BarStart[bb + 1]);
                    if (hi > lo) coverTicks[bb] += hi - lo;
                }
            }
        }

        for (int b = 0; b < bars; b++)
        {
            long len = g.BarStart[b + 1] - g.BarStart[b];
            voiceTicks[b] = (double)len * m.Voices.Count;
            g.Sounding[b] = voiceTicks[b] > 0 ? soundTicks[b] / voiceTicks[b] : 0;
            g.MeanPitch[b] = soundTicks[b] > 0 ? pitchTickSum[b] / soundTicks[b] : double.NaN;
            g.RunCoverage[b] = len > 0 ? Math.Min(1.0, coverTicks[b] / len) : 0;

            // joint attacks: cluster the bar's onsets by the chain tolerance
            var on = onsetsPerBar[b]; on.Sort();
            int i0 = 0;
            while (i0 < on.Count)
            {
                int j = i0;
                while (j + 1 < on.Count && on[j + 1] - on[i0] <= Tol) j++;
                if (j > i0) g.JointAttacks[b]++;
                i0 = j + 1;
            }
        }
        return g;
    }

    static string Report(int movements, int gridless, int runs, int cells,
        double[] attAll, double[] attOther, double[] cov, double[] snd,
        double[] joint, double[] breath, double[] pitch, long[] nCell, long[] nPitch,
        long[] decileRunStarts, long[] decileBars,
        long clustered, long clusterable, double shufClustered, double shufClusterable,
        double fanoObs, double fanoShuf, int fanoMovs)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);

        L("# Run context — the texture around a run, bars -4..+4, all voices (C88 continued)");
        L();
        L("Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run run-causes` companion, " +
          "mode `run-context`), 2026-09-05, at his widening of the run-causes battery: the previous " +
          "and following 2-4 measures, all voices, \"to understand why they occur, where they " +
          "occur, if we can.\" Every cell is a RATIO to the movement's own average bar (1.00 = an " +
          "ordinary bar of that movement) except register, a difference in semitones. Kern masses " +
          "only (the bar grid is the source's). The profile shows correlation in time, never " +
          "causation, and nothing here reads text or liturgy. The reading is his.");
        L();
        L("## 1. Census");
        L();
        L($"- Movements: {movements} ({gridless} without a usable bar grid excluded); " +
          $"runs profiled: {runs:N0}.");
        L();
        L("## 2. The windowed profile — offsets in source bars from the run's start bar");
        L();
        L("| offset | n | attacks (all) | attacks (other voices) | run coverage | sounding | joint attacks | breaths | register (st) |");
        L("|---|---|---|---|---|---|---|---|---|");
        for (int c = 0; c < cells; c++)
        {
            long n = nCell[c];
            if (n == 0) continue;
            L($"| {c - (cells - 1) / 2:+0;-0;0} | {n:N0} | {attAll[c] / n:0.00} | {attOther[c] / n:0.00} " +
              $"| {cov[c] / n:0.00} | {snd[c] / n:0.00} | {joint[c] / n:0.00} | {breath[c] / n:0.00} " +
              $"| {(nPitch[c] > 0 ? (pitch[c] / nPitch[c]).ToString("+0.00;-0.00;0.00") : "—")} |");
        }
        L();
        L("Reading aid, literal: a run-coverage cell of 2.00 at offset -1 would say the bar " +
          "before a run start carries twice that movement's ordinary share of run material; " +
          "an attacks-(other-voices) cell of 1.00 at offset 0 would say the other voices " +
          "attack at their ordinary rate in the run's own bar.");
        L();
        L("## 3. The movement's length — run starts by decile");
        L();
        L("| decile | share of bars | share of run starts | ratio |");
        L("|---|---|---|---|");
        long totBars = decileBars.Sum(), totStarts = decileRunStarts.Sum();
        for (int d = 0; d < 10; d++)
        {
            double bs = totBars > 0 ? (double)decileBars[d] / totBars : 0;
            double rs = totStarts > 0 ? (double)decileRunStarts[d] / totStarts : 0;
            L($"| {d + 1} | {bs * 100:0.0}% | {rs * 100:0.0}% | {(bs > 0 ? rs / bs : 0):0.00} |");
        }
        L();
        L("## 4. Clustering — do runs come in waves?");
        L();
        L($"- A run has another run (any voice) STARTING within one bar: " +
          $"{100.0 * clustered / Math.Max(1, clusterable):0.0}% observed, against " +
          $"{100.0 * shufClustered / Math.Max(1, shufClusterable):0.0}% under {Shuffles} seeded " +
          $"shuffles of the same per-movement run counts (seed {ShuffleSeed}).");
        L($"- Variance-to-mean of per-bar run-start counts (1.00 = placement indistinguishable " +
          $"from independent scatter): {fanoObs / Math.Max(1, fanoMovs):0.00} observed vs " +
          $"{fanoShuf / Math.Max(1, fanoMovs):0.00} shuffled, mean over {fanoMovs} movements.");
        L();
        L("## 5. Per-run rows");
        L();
        L("`run_context.csv`: one row per run — file, voice bucket, start bar, bars in the " +
          "movement, decile, distance in bars to the nearest other run start.");
        return sb.ToString();
    }
}

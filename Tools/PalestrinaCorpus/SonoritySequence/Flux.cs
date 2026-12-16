using System.Text;
using Zylafaun.Services.Analysis.Harmony;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// The harmonic-flux exploration (mode "flux", ruling C79, 2026-08-31).
//
// His premise, which this battery operates from: harmonic flux is the
// neurophysiological experience of the FLOW OF SUCCESSIVE SONORITIES (a
// sonority = the simultaneous sounding of two or more pitch classes); every
// style has its own flux language; the concept does not preexist, and the job
// is to examine the corpus to suss out what meaningfully quantifiable
// information is in there. The data object is unknown — certainly not a
// scalar; a vector is the obvious candidate; a tensor may be worth looking at.
//
// Method: every TRANSITION between successive sonorities is measured on many
// candidate components at once, and the STRUCTURE among the components is then
// reported — their distributions, their correlation matrix and its eigenvalue
// spectrum (how many independent dimensions the flow actually has), their
// signatures by musical context, and a coarse class-transition array. Nothing
// here decides what flux IS; it maps what is measurable so that decision can
// be made on evidence. Measure only; nothing touches engine code.
//
// A transition is the boundary between two CONTIGUOUS slices (constant pitch
// content spans) where at least one voice attacks and BOTH sides hold >= 2
// distinct pitch classes (his sonority definition). Boundaries after a general
// pause, release-only boundaries, and one-pc sides are counted but excluded
// from the component tables.
// ─────────────────────────────────────────────────────────────────────────────
static class Flux
{
    // The candidate component vector, one value per transition. Order fixed;
    // names are the report's vocabulary.
    static readonly string[] Comp =
    {
        "attacks",        //  0 voices attacking at the boundary
        "dDensity",       //  1 change in voices sounding
        "pcRetained",     //  2 pitch classes present on both sides
        "pcAdded",        //  3 pitch classes new on the right side
        "pcRemoved",      //  4 pitch classes dropped from the left side
        "dIc1",           //  5 interval-class-vector delta, ic1 (semitone/M7)
        "dIc2",           //  6 ic2 (whole tone/m7)
        "dIc3",           //  7 ic3 (minor third/M6)
        "dIc4",           //  8 ic4 (major third/m6)
        "dIc5",           //  9 ic5 (fourth/fifth)
        "dIc6",           // 10 ic6 (tritone)
        "dIcvL1",         // 11 sum of |ic deltas| — total interval-content change
        "dTension",       // 12 pair-sum tension delta (the OLD flux reading, one component here)
        "dDissFrame",     // 13 C75 interval-dissonance predicate, right minus left (-1/0/+1)
        "vlWork",         // 14 sum over voices sounding both sides of |semitone move|
        "voicesMoving",   // 15 voices sounding both sides whose pitch changed
        "voicesHolding",  // 16 voices whose tone simply continues across the boundary
        "maxMove",        // 17 largest single-voice |move|
        "bassDelta",      // 18 signed change of the lowest sounding pitch
        "topDelta",       // 19 signed change of the highest sounding pitch
        "meanDelta",      // 20 signed change of the mean sounding pitch
        "dSpan",          // 21 change of (highest - lowest)
        "durPrevQ",       // 22 how long the left sonority stood, in quarters
        "durNextQ",       // 23 how long the right sonority stands, in quarters
        "strongBeat",     // 24 1 when the boundary falls on a strong position
    };
    const int K = 25;

    sealed record Transition(string File, long Tick, string Context, bool Halt,
        string QualFrom, string QualTo, int RootMotion, double[] V);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Classing.Configure();
        var profile = DissonanceProfile.CreateDefault();
        var key = HarmonicAnalysisService.CreateKeyFromPitchClass(0, "Major")!;
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var anchors = LoadAnchorTicks();
        Console.WriteLine($"anchors: {anchors.Sum(kv => kv.Value.Count):N0} completed suspension cadences");

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"corpus: {movs.Count} movements");

        var tensionMemo = new Dictionary<string, double>();
        double Tension(int[] pitches)
        {
            var distinct = pitches.Distinct().OrderBy(p => p).ToArray();
            if (distinct.Length < 2) return double.NaN;
            string mk = string.Join(",", distinct);
            if (!tensionMemo.TryGetValue(mk, out double t))
            {
                try { t = HarmonicAnalysisService.TotalTension(profile, distinct, key); }
                catch { t = double.NaN; }
                tensionMemo[mk] = t;
            }
            return t;
        }

        var trans = new List<Transition>();
        long boundTotal = 0, afterPause = 0, releaseOnly = 0, underTwoPc = 0, tensionNaN = 0;
        // pooled lag-1 accumulators for vlWork and dIcvL1 over consecutive transitions
        double l1n = 0, l1sx = 0, l1sy = 0, l1sxx = 0, l1syy = 0, l1sxy = 0;
        double l2n = 0, l2sx = 0, l2sy = 0, l2sxx = 0, l2syy = 0, l2sxy = 0;

        int done = 0;
        foreach (var mov in movs)
        {
            var slices = SonorityAnalyzer.BuildSlices(mov);
            var aticks = anchors.TryGetValue(mov.RelPath, out var al) ? al : new List<long>();
            double prevVlWork = double.NaN, prevDIcv = double.NaN;

            for (int j = 1; j < slices.Count; j++)
            {
                var a = slices[j - 1];
                var b = slices[j];
                boundTotal++;
                if (!a.ContiguousWith(b)) { afterPause++; prevVlWork = prevDIcv = double.NaN; continue; }
                if (b.Attacks == 0) { releaseOnly++; continue; }
                if (a.Pcs.Length < 2 || b.Pcs.Length < 2) { underTwoPc++; prevVlWork = prevDIcv = double.NaN; continue; }

                var v = new double[K];
                v[0] = b.Attacks;
                v[1] = b.VoicesSounding - a.VoicesSounding;
                var setA = a.Pcs.ToHashSet();
                var setB = b.Pcs.ToHashSet();
                v[2] = a.Pcs.Count(setB.Contains);
                v[3] = b.Pcs.Count(pc => !setA.Contains(pc));
                v[4] = a.Pcs.Count(pc => !setB.Contains(pc));
                var icvA = Icv(a.Pcs); var icvB = Icv(b.Pcs);
                double l1 = 0;
                for (int ic = 0; ic < 6; ic++) { v[5 + ic] = icvB[ic] - icvA[ic]; l1 += Math.Abs(v[5 + ic]); }
                v[11] = l1;
                double tA = Tension(a.Pitches), tB = Tension(b.Pitches);
                v[12] = tB - tA;                              // NaN when either side refused
                v[13] = (Dissonant(b.Pitches) ? 1 : 0) - (Dissonant(a.Pitches) ? 1 : 0);
                double vlWork = 0; int moving = 0, holding = 0, maxMove = 0;
                foreach (var vp in mov.Voices)
                {
                    var nA = vp.NoteAt(a.Start);
                    var nB = vp.NoteAt(b.Start);
                    if (nA == null || nB == null) continue;
                    if (ReferenceEquals(nA, nB) || nB.OnTick < b.Start) { holding++; continue; }
                    int d = Math.Abs(nB.Pitch - nA.Pitch);
                    if (d > 0) { moving++; vlWork += d; if (d > maxMove) maxMove = d; }
                    else holding++;                           // restruck same pitch: content unchanged
                }
                v[14] = vlWork; v[15] = moving; v[16] = holding; v[17] = maxMove;
                v[18] = b.Pitches[0] - a.Pitches[0];
                v[19] = b.Pitches[^1] - a.Pitches[^1];
                v[20] = b.Pitches.Average() - a.Pitches.Average();
                v[21] = (b.Pitches[^1] - b.Pitches[0]) - (a.Pitches[^1] - a.Pitches[0]);
                v[22] = a.Dur / 192.0;
                v[23] = b.Dur / 192.0;
                v[24] = mov.BeatStrengthAt(b.Start) == "strong-quarter" ? 1 : 0;

                // context relative to the cadence anchors
                long distToAnchor = long.MaxValue;
                bool atAnchor = false;
                foreach (long at in aticks)
                {
                    if (at == b.Start) { atAnchor = true; break; }
                    if (at > b.Start) { distToAnchor = at - b.Start; break; }
                }
                string ctx = atAnchor ? "arrival"
                           : distToAnchor <= NoteValue.Breve ? "approach" : "ordinary";
                bool halt = b.Attacks == b.VoicesSounding && b.VoicesSounding >= 3
                            && b.Dur >= NoteValue.Semibreve;

                var ca = Classing.Get(a.Pcs); var cb = Classing.Get(b.Pcs);
                int rm = ca.StrongRoot && cb.StrongRoot && ca.RootPc >= 0 && cb.RootPc >= 0
                    ? Fold(cb.RootPc - ca.RootPc) : int.MinValue;

                if (double.IsNaN(v[12])) tensionNaN++;
                trans.Add(new Transition(mov.RelPath, b.Start, ctx, halt,
                    Qual(a.Pitches), Qual(b.Pitches), rm, v));

                if (!double.IsNaN(prevVlWork))
                {
                    l1n++; l1sx += prevVlWork; l1sy += vlWork; l1sxx += prevVlWork * prevVlWork;
                    l1syy += vlWork * vlWork; l1sxy += prevVlWork * vlWork;
                    l2n++; l2sx += prevDIcv; l2sy += l1; l2sxx += prevDIcv * prevDIcv;
                    l2syy += l1 * l1; l2sxy += prevDIcv * l1;
                }
                prevVlWork = vlWork; prevDIcv = l1;
            }
            if (++done % 200 == 0) Console.WriteLine($"  {done}/{movs.Count}");
        }

        Console.WriteLine($"{boundTotal:N0} boundaries: {trans.Count:N0} measured transitions, " +
                          $"{afterPause:N0} after-pause, {releaseOnly:N0} release-only, " +
                          $"{underTwoPc:N0} under-2-pc, {tensionNaN:N0} tension-NaN");

        double lagVl = Corr(l1n, l1sx, l1sy, l1sxx, l1syy, l1sxy);
        double lagIcv = Corr(l2n, l2sx, l2sy, l2sxx, l2syy, l2sxy);

        WriteSampleCsv(trans);
        string md = BuildReport(trans, boundTotal, afterPause, releaseOnly, underTwoPc,
                                tensionNaN, lagVl, lagIcv);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "HARMONIC_FLUX_EXPLORATION.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    static int[] Icv(int[] pcs)
    {
        var icv = new int[6];
        for (int i = 0; i < pcs.Length; i++)
            for (int j = i + 1; j < pcs.Length; j++)
            {
                int d = (pcs[j] - pcs[i]) % 12;
                if (d > 6) d = 12 - d;
                if (d > 0) icv[d - 1]++;
            }
        return icv;
    }

    /// <summary>The C75 interval predicate over sounding pitches (same as Trajectory's).</summary>
    static bool Dissonant(int[] pitches)
    {
        var d = pitches.Distinct().OrderBy(p => p).ToArray();
        if (d.Length < 2) return false;
        for (int i = 0; i < d.Length; i++)
            for (int j = i + 1; j < d.Length; j++)
            {
                int ic = (d[j] - d[i]) % 12;
                if (ic > 6) ic = 12 - ic;
                if (ic is 1 or 2) return true;
            }
        for (int i = 1; i < d.Length; i++)
            if ((d[i] - d[0]) % 12 is 5 or 6) return true;
        return false;
    }

    /// <summary>The coarse quality alphabet (the Held battery's frame classes, applied to a
    /// sounding vertical): intervals of the upper voices above the lowest pitch, mod 12.</summary>
    static string Qual(int[] pitches)
    {
        if (pitches.Length < 2) return "single";
        bool anyPerfect = false, anyDiss = false;
        for (int i = 1; i < pitches.Length; i++)
        {
            int d = (pitches[i] - pitches[0]) % 12;
            if (d is 0 or 7) anyPerfect = true;
            else if (d is not (3 or 4 or 8 or 9)) anyDiss = true;
        }
        return anyPerfect ? "perfect-frame" : anyDiss ? "dissonant" : "imperfect-only";
    }

    /// <summary>Directed pitch-class interval folded to -5..+6 (+ = up).</summary>
    static int Fold(int d)
    {
        d = ((d % 12) + 12) % 12;
        return d > 6 ? d - 12 : d;
    }

    static double Corr(double n, double sx, double sy, double sxx, double syy, double sxy)
    {
        if (n < 2) return double.NaN;
        double cov = sxy / n - sx / n * (sy / n);
        double vx = sxx / n - sx / n * (sx / n), vy = syy / n - sy / n * (sy / n);
        return vx > 0 && vy > 0 ? cov / Math.Sqrt(vx * vy) : double.NaN;
    }

    static void WriteSampleCsv(List<Transition> trans)
    {
        string path = Path.Combine(CorpusPaths.ResultsDir, "flux_transitions_sample.csv");
        using var w = new StreamWriter(path);
        w.WriteLine("File,Tick,Context,Halt,QualFrom,QualTo,RootMotion," + string.Join(",", Comp));
        int written = 0;
        for (int i = 0; i < trans.Count; i += 16)          // deterministic 1-in-16 sample
        {
            var t = trans[i];
            w.WriteLine($"\"{t.File}\",{t.Tick},{t.Context},{t.Halt},{t.QualFrom},{t.QualTo}," +
                        (t.RootMotion == int.MinValue ? "" : t.RootMotion.ToString()) + "," +
                        string.Join(",", t.V.Select(x => double.IsNaN(x) ? "" : x.ToString("0.###"))));
            written++;
        }
        Console.WriteLine($"  wrote flux_transitions_sample.csv ({written:N0} rows; aggregates in the report use ALL transitions)");
    }

    // ------------------------------------------------------------------ report

    static string BuildReport(List<Transition> trans, long boundTotal, long afterPause,
        long releaseOnly, long underTwoPc, long tensionNaN, double lagVl, double lagIcv)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);

        L("# Harmonic flux — a corpus exploration of the flow of successive sonorities");
        L();
        L($"Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run flux`), " +
          $"{DateTime.Now:yyyy-MM-dd}. Ruling C79: harmonic flux is the neurophysiological " +
          "experience of the flow of successive sonorities; every style has its own flux " +
          "language; the concept does not preexist, and the data object is unknown — not a " +
          "scalar, perhaps a vector, perhaps a tensor. This battery measures every sonority " +
          "transition on " + K + " candidate components at once and reports the STRUCTURE " +
          "among them, so the choice of object can be made on evidence. Measure only; " +
          "nothing wired into the engine; the object choice is a design decision made with " +
          "the user.");
        L();
        L("A transition = the boundary between two contiguous constant-content spans where at " +
          "least one voice attacks and both sides hold two or more distinct pitch classes. " +
          "1-in-16 sample of the raw vectors: `flux_transitions_sample.csv`; every number " +
          "below is computed from ALL transitions.");
        L();

        L("## 1. Census");
        L();
        L($"- Slice boundaries: {boundTotal:N0}. Measured transitions: **{trans.Count:N0}**.");
        L($"- Excluded: {afterPause:N0} after a general pause, {releaseOnly:N0} release-only " +
          $"(no attack), {underTwoPc:N0} with fewer than two pitch classes on a side.");
        L($"- Transitions with an undefined tension delta (analyzer refusal on a side): {tensionNaN:N0}.");
        L();

        L("## 2. The candidate components, corpus-wide");
        L();
        L("| component | mean | sd | p50 | p90 |");
        L("|---|---|---|---|---|");
        for (int k = 0; k < K; k++)
        {
            var vals = trans.Select(t => t.V[k]).Where(x => !double.IsNaN(x)).OrderBy(x => x).ToArray();
            double mean = vals.Average();
            double sd = Math.Sqrt(vals.Average(x => (x - mean) * (x - mean)));
            L($"| {Comp[k]} | {mean:0.00} | {sd:0.00} | {vals[vals.Length / 2]:0.##} | {vals[(int)(vals.Length * 0.9)]:0.##} |");
        }
        L();

        // ---- correlation matrix + eigen spectrum (complete cases)
        L("## 3. How many dimensions does the flow have?");
        L();
        var cc = trans.Where(t => !t.V.Any(double.IsNaN)).ToList();
        var corr = Correlation(cc);
        var (eig, vec) = Jacobi(corr);
        var order = Enumerable.Range(0, K).OrderByDescending(i => eig[i]).ToArray();
        double evSum = eig.Sum();
        L($"Pearson correlations over the {cc.Count:N0} complete-case transitions; the " +
          "eigenvalue spectrum of the correlation matrix says how many independent dimensions " +
          "the component set actually varies in (an eigenvalue above 1 carries more variance " +
          "than one raw component).");
        L();
        L("| rank | eigenvalue | variance share | cumulative |");
        L("|---|---|---|---|");
        double cum = 0;
        for (int r = 0; r < K; r++)
        {
            double ev = eig[order[r]];
            cum += ev / evSum;
            if (r < 10 || ev >= 0.95)
                L($"| {r + 1} | {ev:0.00} | {100 * ev / evSum:0.0}% | {100 * cum:0.0}% |");
        }
        L();
        L("The leading dimensions, by their strongest component loadings:");
        L();
        for (int r = 0; r < 5; r++)
        {
            int e = order[r];
            var loads = Enumerable.Range(0, K)
                .Select(i => (Name: Comp[i], W: vec[i, e]))
                .OrderByDescending(x => Math.Abs(x.W)).Take(6);
            L($"- **Dimension {r + 1}** (eigenvalue {eig[e]:0.00}): " +
              string.Join(", ", loads.Select(x => $"{x.Name} {x.W:+0.00;-0.00}")));
        }
        L();
        L("Strongest pairwise correlations (|r| >= 0.5, redundancy candidates):");
        L();
        for (int i = 0; i < K; i++)
            for (int j = i + 1; j < K; j++)
                if (Math.Abs(corr[i, j]) >= 0.5)
                    L($"- {Comp[i]} / {Comp[j]}: {corr[i, j]:+0.00;-0.00}");
        L();

        // ---- context signatures
        L("## 4. The flux signature by context — the style's flux language");
        L();
        L("Mean of each component per context. Contexts: ORDINARY flow; APPROACH = within one " +
          "breve before a completed suspension-cadence arrival; ARRIVAL = the arrival attack " +
          "itself; HALT-FREE = an all-voice attack into a held sonority (>= 1 semibreve, >= 3 " +
          "voices) NOT at an arrival — the seed-12345 m3 shape; HALT-ARRIVAL = the same shape " +
          "at an arrival.");
        L();
        var groups = new (string Name, Func<Transition, bool> P)[]
        {
            ("ordinary", t => t.Context == "ordinary" && !t.Halt),
            ("approach", t => t.Context == "approach" && !t.Halt),
            ("arrival", t => t.Context == "arrival" && !t.Halt),
            ("halt-free", t => t.Halt && t.Context != "arrival"),
            ("halt-arrival", t => t.Halt && t.Context == "arrival"),
        };
        L("| component | " + string.Join(" | ", groups.Select(g => g.Name)) + " |");
        L("|---|" + string.Concat(Enumerable.Repeat("---|", groups.Length)));
        var byGroup = groups.Select(g => trans.Where(g.P).ToList()).ToArray();
        L("| transitions | " + string.Join(" | ", byGroup.Select(g => g.Count.ToString("N0"))) + " |");
        for (int k = 0; k < K; k++)
            L($"| {Comp[k]} | " + string.Join(" | ", byGroup.Select(g =>
            {
                var vals = g.Select(t => t.V[k]).Where(x => !double.IsNaN(x)).ToList();
                return vals.Count > 0 ? vals.Average().ToString("0.00") : "—";
            })) + " |");
        L();

        // ---- root motion by context
        L("## 5. Root motion by context (strong-rooted sides only)");
        L();
        L("Directed pitch-class interval of the Hindemith root, folded to -5..+6 (+ = up; " +
          "-5 = down a fourth = up a fifth class).");
        L();
        var rmGroups = byGroup.Select(g => g.Where(t => t.RootMotion != int.MinValue && t.RootMotion != 0).ToList()).ToArray();
        L("| root motion | " + string.Join(" | ", groups.Select(g => g.Name)) + " |");
        L("|---|" + string.Concat(Enumerable.Repeat("---|", groups.Length)));
        foreach (int rm in new[] { 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6 })
            L($"| {rm:+0;-0} | " + string.Join(" | ", rmGroups.Select(g =>
                g.Count > 0 ? $"{100.0 * g.Count(t => t.RootMotion == rm) / g.Count:0.0}%" : "—")) + " |");
        L();

        // ---- quality-alphabet transition array
        L("## 6. The class-transition array (the tensor candidate, one slice per context)");
        L();
        L("Each sonority classed on the coarse quality alphabet (perfect-frame / " +
          "imperfect-only / dissonant, the held-sonority battery's frame classes); each cell = " +
          "share of the context's transitions moving from the row class to the column class. " +
          "Stacked over contexts this is literally a 3-way array: from-class x to-class x context.");
        L();
        string[] quals = { "perfect-frame", "imperfect-only", "dissonant" };
        for (int gi = 0; gi < groups.Length; gi++)
        {
            var g = byGroup[gi].Where(t => t.QualFrom != "single" && t.QualTo != "single").ToList();
            if (g.Count == 0) continue;
            L($"### {groups[gi].Name} ({g.Count:N0} transitions)");
            L();
            L("| from \\ to | " + string.Join(" | ", quals) + " |");
            L("|---|---|---|---|");
            foreach (var qf in quals)
                L($"| {qf} | " + string.Join(" | ", quals.Select(qt =>
                    $"{100.0 * g.Count(t => t.QualFrom == qf && t.QualTo == qt) / g.Count:0.0}%")) + " |");
            L();
        }

        // ---- pulse
        L("## 7. The pulse of the flow");
        L();
        var strong = trans.Where(t => t.V[24] > 0).ToList();
        var weak = trans.Where(t => t.V[24] == 0).ToList();
        L($"- Voice-leading work per transition: strong positions {strong.Average(t => t.V[14]):0.00}, " +
          $"other positions {weak.Average(t => t.V[14]):0.00}.");
        L($"- Interval-content change (dIcvL1): strong {strong.Average(t => t.V[11]):0.00}, " +
          $"other {weak.Average(t => t.V[11]):0.00}.");
        L($"- Lag-1 autocorrelation, transition to next transition: vlWork {lagVl:0.00}, " +
          $"dIcvL1 {lagIcv:0.00} — negative = the flow alternates (a big change is followed " +
          "by a small one), positive = changes come in waves.");
        L();

        L("## Limitations");
        L("- The components are CANDIDATES chosen for measurability, not a claim about what");
        L("  the experience is made of; anything not measured here (spelling, mode context,");
        L("  registral spacing detail, timbre) is invisible to this pass.");
        L("- Transitions are slice-based: a boundary exists at every attack, so fast ornament");
        L("  tissue contributes many small transitions. No dissonance reduction is applied.");
        L("- The tension component is the shipped pair-sum analyzer (ISS-126): it grows with");
        L("  voice count, and dDensity co-moves with it mechanically.");
        L("- Cadence contexts use the detected completed suspension cadences only.");
        L("- Correlation and eigen-structure are LINEAR readings; a nonlinear organization of");
        L("  the same components would not show here.");
        return sb.ToString();
    }

    static double[,] Correlation(List<Transition> cc)
    {
        int n = cc.Count;
        var mean = new double[K];
        foreach (var t in cc) for (int k = 0; k < K; k++) mean[k] += t.V[k];
        for (int k = 0; k < K; k++) mean[k] /= n;
        var cov = new double[K, K];
        foreach (var t in cc)
            for (int i = 0; i < K; i++)
            {
                double di = t.V[i] - mean[i];
                for (int j = i; j < K; j++) cov[i, j] += di * (t.V[j] - mean[j]);
            }
        var corr = new double[K, K];
        for (int i = 0; i < K; i++)
            for (int j = i; j < K; j++)
            {
                double d = Math.Sqrt(cov[i, i] * cov[j, j]);
                corr[i, j] = corr[j, i] = d > 0 ? cov[i, j] / d : 0;
            }
        return corr;
    }

    /// <summary>Jacobi eigen-decomposition of a symmetric matrix: eigenvalues and a matrix
    /// whose COLUMNS are the eigenvectors (row = component, column = dimension).</summary>
    static (double[] Values, double[,] Vectors) Jacobi(double[,] m)
    {
        var a = (double[,])m.Clone();
        var v = new double[K, K];
        for (int i = 0; i < K; i++) v[i, i] = 1;
        for (int sweep = 0; sweep < 100; sweep++)
        {
            double off = 0;
            for (int p = 0; p < K; p++) for (int q = p + 1; q < K; q++) off += a[p, q] * a[p, q];
            if (off < 1e-18) break;
            for (int p = 0; p < K; p++)
                for (int q = p + 1; q < K; q++)
                {
                    if (Math.Abs(a[p, q]) < 1e-12) continue;
                    double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                    if (theta == 0) t = 1;
                    double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                    for (int i = 0; i < K; i++)
                    {
                        double aip = a[i, p], aiq = a[i, q];
                        a[i, p] = c * aip - s * aiq;
                        a[i, q] = s * aip + c * aiq;
                    }
                    for (int i = 0; i < K; i++)
                    {
                        double api = a[p, i], aqi = a[q, i];
                        a[p, i] = c * api - s * aqi;
                        a[q, i] = s * api + c * aqi;
                    }
                    for (int i = 0; i < K; i++)
                    {
                        double vip = v[i, p], viq = v[i, q];
                        v[i, p] = c * vip - s * viq;
                        v[i, q] = s * vip + c * viq;
                    }
                }
        }
        var eig = new double[K];
        for (int i = 0; i < K; i++) eig[i] = a[i, i];
        return (eig, v);
    }

    static Dictionary<string, List<long>> LoadAnchorTicks()
    {
        var map = new Dictionary<string, List<long>>();
        string path = Path.Combine(CorpusPaths.ResultsDir, "cadences.csv");
        var lines = File.ReadAllLines(path);
        var head = SplitCsv(lines[0].TrimStart('\uFEFF'));
        int iFile = Array.IndexOf(head, "File"), iTick = Array.IndexOf(head, "Tick");
        int iSusp = Array.IndexOf(head, "Susp"), iEvaded = Array.IndexOf(head, "Evaded");
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            var f = SplitCsv(lines[i]);
            if (f[iSusp] == "None" || f[iEvaded] == "True") continue;
            if (!map.TryGetValue(f[iFile], out var l)) map[f[iFile]] = l = new List<long>();
            l.Add(long.Parse(f[iTick]));
        }
        foreach (var l in map.Values) l.Sort();
        return map;
    }

    static string[] SplitCsv(string line)
    {
        var outp = new List<string>(); bool q = false; var sb = new StringBuilder();
        foreach (char c in line)
        {
            if (c == '"') q = !q;
            else if (c == ',' && !q) { outp.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        outp.Add(sb.ToString());
        return outp.ToArray();
    }
}

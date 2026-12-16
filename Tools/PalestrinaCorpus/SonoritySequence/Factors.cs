using System.Globalization;
using System.Text;
using Zylafaun.Services.Analysis.Harmony;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// The dissonance-factors battery (commissioned 2026-08-29 in the counterpoint
// thread, run from that tab at the user's direct order; the palestrina thread
// owns the canonical recording of the numbers).
//
// The question under test, his words: "harshness, root strength, duration,
// and contrapuntal type of resolution are all at work in determining what is
// musical... but in reality that's a guess. Analyze it critically."
//
// The pass joins, per dissonant tone event (the §4 dissonance grammar's own
// classification), the four proposed factors plus metric position:
//   - contrapuntal figure  = DissonanceEvent.Kind (passing/neighbor/cambiata/
//     escape/appoggiatura/anticipation/agent-of-suspension/suspension/
//     passive-hold/irregular-hold/entered-from-rest/other-struck)
//   - duration             = the tone's dissonant stretch in ticks (192/quarter)
//   - metric position      = BeatClass at the tick the clash begins
//   - harshness            = the shipped analyzer's TotalTension over the
//     sounding aggregate at that tick (C-major spelling substrate — spelling
//     invariance verified by TensionAnalysis's probe)
//   - root strength        = the Classing root-basis of the aggregate's
//     pitch-class set (triad-or-larger / fifth-dyad / ... / StrongRoot)
// and emits the conditioned tables that decide which factors carry
// independent weight. Measure only; nothing here touches engine code.
// ─────────────────────────────────────────────────────────────────────────────
static class Factors
{
    sealed record Row(
        string File, string Voice, string Position, int Measure, double Beat,
        string BeatClass, string Kind, bool Struck, long DurTicks, int Voices,
        double Tension, string RootBasis, bool StrongRoot, int RootPc, bool DissPcIsRoot);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Classing.Configure();
        var profile = DissonanceProfile.CreateDefault();
        var key = HarmonicAnalysisService.CreateKeyFromPitchClass(0, "Major")!;
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"corpus: {movs.Count} movements");

        var rows = new List<Row>();
        var tensionMemo = new Dictionary<string, double>();
        int refusals = 0;

        foreach (var mov in movs)
        {
            foreach (var ev in DissonanceAnalyzer.Analyze(mov))
            {
                long t = ev.Tick;
                var sounding = new List<int>();
                foreach (var v in mov.Voices)
                {
                    var n = v.NoteAt(t);
                    if (n != null) sounding.Add(n.Pitch);
                }
                var distinct = sounding.Distinct().OrderBy(p => p).ToArray();
                if (distinct.Length < 2) continue;

                string memoKey = string.Join(",", distinct);
                if (!tensionMemo.TryGetValue(memoKey, out double tension))
                {
                    try { tension = HarmonicAnalysisService.TotalTension(profile, distinct, key); }
                    catch { tension = double.NaN; refusals++; }
                    tensionMemo[memoKey] = tension;
                }

                int[] pcs = distinct.Select(p => ((p % 12) + 12) % 12).Distinct().OrderBy(x => x).ToArray();
                var cls = Classing.Get(pcs);

                rows.Add(new Row(
                    mov.RelPath, ev.Voice, ev.Position, ev.Measure, ev.Beat,
                    ev.BeatClass, ev.Kind, ev.Struck, ev.DurTicks, sounding.Count,
                    tension, cls.RootBasis, cls.StrongRoot, cls.RootPc,
                    cls.RootPc >= 0 && ((ev.Pitch % 12) + 12) % 12 == cls.RootPc));
            }
        }

        Console.WriteLine($"{rows.Count:N0} dissonant tone events, {refusals} analyzer refusal(s), " +
                          $"{tensionMemo.Count:N0} distinct aggregates");

        WriteCsv(rows, Path.Combine(CorpusPaths.ResultsDir, "dissonance_factors.csv"));
        string md = BuildReport(rows);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "DISSONANCE_FACTORS_ANALYSIS.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    static void WriteCsv(List<Row> rows, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("File,Voice,Position,Measure,Beat,BeatClass,Kind,Struck,DurTicks,DurQuarters," +
                      "Voices,Tension,RootBasis,StrongRoot,RootPc,DissPcIsRoot");
        foreach (var r in rows)
            sb.AppendLine(string.Join(",",
                r.File, r.Voice, r.Position, r.Measure,
                r.Beat.ToString("F3", CultureInfo.InvariantCulture), r.BeatClass, r.Kind, r.Struck,
                r.DurTicks, (r.DurTicks / 192.0).ToString("F3", CultureInfo.InvariantCulture),
                r.Voices,
                double.IsNaN(r.Tension) ? "" : r.Tension.ToString("F3", CultureInfo.InvariantCulture),
                r.RootBasis, r.StrongRoot, r.RootPc, r.DissPcIsRoot));
        File.WriteAllText(path, sb.ToString());
    }

    static double Pct(List<double> sorted, double q)
    {
        if (sorted.Count == 0) return double.NaN;
        int i = (int)Math.Ceiling(q * sorted.Count) - 1;
        return sorted[Math.Clamp(i, 0, sorted.Count - 1)];
    }

    static string DurBin(long ticks) => ticks <= 192 ? "<=1q" : ticks <= 384 ? "1-2q" : ">2q";
    static string TenBin(double t) => double.IsNaN(t) ? "n/a" : t <= 11.5 ? "<=11.5" : t <= 23.0 ? "11.5-23" : ">23";

    static string BuildReport(List<Row> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Dissonance factors — the four-factor question measured");
        sb.AppendLine();
        sb.AppendLine($"Per dissonant tone event (the §4 grammar's classification): duration of the tone's");
        sb.AppendLine($"dissonant stretch, metric class at the clash tick, aggregate tension (shipped analyzer,");
        sb.AppendLine($"C-major substrate), and the aggregate's Hindemith root basis. {rows.Count:N0} events.");
        sb.AppendLine($"Units: 192 ticks per transcription quarter; the corpus minim (the tactus) is 2 quarters.");
        sb.AppendLine();

        // ── Table 1: per figure kind ──
        sb.AppendLine("## 1. By contrapuntal kind (the trunk): duration and tension per figure");
        sb.AppendLine();
        sb.AppendLine("kind                 |      n | share  | durQ p50 | p90 | p99 |  max | <=1q  | <=2q  | ten p50 |  p90 |  p99 |   max");
        sb.AppendLine("---------------------|--------|--------|----------|-----|-----|------|-------|-------|---------|------|------|------");
        foreach (var g in rows.GroupBy(r => r.Kind).OrderByDescending(g => g.Count()))
        {
            var dur = g.Select(r => r.DurTicks / 192.0).OrderBy(x => x).ToList();
            var ten = g.Where(r => !double.IsNaN(r.Tension)).Select(r => r.Tension).OrderBy(x => x).ToList();
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-21}| {1,6} | {2,5:P1} | {3,8:F2} | {4,3:F2} | {5,3:F2} | {6,4:F1} | {7,5:P0} | {8,5:P0} | {9,7:F1} | {10,4:F1} | {11,4:F1} | {12,5:F1}",
                g.Key, g.Count(), g.Count() / (double)rows.Count,
                Pct(dur, 0.5), Pct(dur, 0.9), Pct(dur, 0.99), dur.Count > 0 ? dur[^1] : double.NaN,
                g.Count(r => r.DurTicks <= 192) / (double)g.Count(),
                g.Count(r => r.DurTicks <= 384) / (double)g.Count(),
                Pct(ten, 0.5), Pct(ten, 0.9), Pct(ten, 0.99), ten.Count > 0 ? ten[^1] : double.NaN));
        }
        sb.AppendLine();

        // ── Table 2: kind × metric class ──
        sb.AppendLine("## 2. Kind × metric position (the licence table): event counts");
        sb.AppendLine();
        var classes = new[] { "strong-quarter", "weak-quarter", "off-quarter" };
        sb.AppendLine("kind                 | strong | weak   | off    ");
        sb.AppendLine("---------------------|--------|--------|--------");
        foreach (var g in rows.GroupBy(r => r.Kind).OrderByDescending(g => g.Count()))
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-21}| {1,6} | {2,6} | {3,6}",
                g.Key,
                g.Count(r => r.BeatClass == "strong-quarter"),
                g.Count(r => r.BeatClass == "weak-quarter"),
                g.Count(r => r.BeatClass == "off-quarter")));
        sb.AppendLine();

        // ── Table 3: tension by root basis, and the independence check ──
        sb.AppendLine("## 3. Root strength: tension by root basis, whole population then within-kind");
        sb.AppendLine();
        sb.AppendLine("root basis            |      n | ten p50 |  p90 |  p99 | durQ p50 | p90");
        sb.AppendLine("----------------------|--------|---------|------|------|----------|-----");
        foreach (var g in rows.GroupBy(r => r.RootBasis).OrderByDescending(g => g.Count()))
        {
            var ten = g.Where(r => !double.IsNaN(r.Tension)).Select(r => r.Tension).OrderBy(x => x).ToList();
            var dur = g.Select(r => r.DurTicks / 192.0).OrderBy(x => x).ToList();
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-22}| {1,6} | {2,7:F1} | {3,4:F1} | {4,4:F1} | {5,8:F2} | {6,3:F2}",
                g.Key, g.Count(), Pct(ten, 0.5), Pct(ten, 0.9), Pct(ten, 0.99), Pct(dur, 0.5), Pct(dur, 0.9)));
        }
        sb.AppendLine();
        sb.AppendLine("Within-kind split (does root clarity carry weight the figure does not already fix?):");
        sb.AppendLine();
        sb.AppendLine("kind                 | strong-root n | ten p50/p90   | weak-root n | ten p50/p90   | durQ p90 strong/weak");
        sb.AppendLine("---------------------|---------------|---------------|-------------|---------------|---------------------");
        foreach (var g in rows.GroupBy(r => r.Kind).OrderByDescending(g => g.Count()).Take(8))
        {
            var s = g.Where(r => r.StrongRoot).ToList();
            var w = g.Where(r => !r.StrongRoot).ToList();
            var st = s.Where(r => !double.IsNaN(r.Tension)).Select(r => r.Tension).OrderBy(x => x).ToList();
            var wt = w.Where(r => !double.IsNaN(r.Tension)).Select(r => r.Tension).OrderBy(x => x).ToList();
            var sd = s.Select(r => r.DurTicks / 192.0).OrderBy(x => x).ToList();
            var wd = w.Select(r => r.DurTicks / 192.0).OrderBy(x => x).ToList();
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-21}| {1,13} | {2,6:F1}/{3,-6:F1}| {4,11} | {5,6:F1}/{6,-6:F1}| {7,9:F2}/{8,-9:F2}",
                g.Key, s.Count, Pct(st, 0.5), Pct(st, 0.9), w.Count, Pct(wt, 0.5), Pct(wt, 0.9),
                Pct(sd, 0.9), Pct(wd, 0.9)));
        }
        sb.AppendLine();

        // ── Table 3c: the voices-conditioned root cut (his order 2026-08-29,
        // item 4): the ISS-126 pair-sum tension grows with voice count, and
        // root basis correlates with set size, so the whole-population
        // root/tension comparison is confounded. Here the comparison is made
        // WITHIN each sounding-voice count, where the pair-sum bias is
        // constant — the residual difference is root strength's own weight. ──
        sb.AppendLine("### 3c. Root strength conditioned on voice count (the confound controlled)");
        sb.AppendLine();
        sb.AppendLine("voices | root   |      n | ten p50 |  p90 |  p99 | durQ p50 | p90  | share >23");
        sb.AppendLine("-------|--------|--------|---------|------|------|----------|------|----------");
        foreach (var vc in new[] { 2, 3, 4, 5 })
            foreach (var strong in new[] { true, false })
            {
                var g = rows.Where(r => (vc < 5 ? r.Voices == vc : r.Voices >= 5)
                                     && r.StrongRoot == strong).ToList();
                if (g.Count == 0)
                {
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "{0,-7}| {1,-7}| {2,6} |       — |    — |    — |        — |    — |        —",
                        vc < 5 ? vc.ToString() : "5+", strong ? "strong" : "weak", 0));
                    continue;
                }
                var ten = g.Where(r => !double.IsNaN(r.Tension)).Select(r => r.Tension).OrderBy(x => x).ToList();
                var dur = g.Select(r => r.DurTicks / 192.0).OrderBy(x => x).ToList();
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0,-7}| {1,-7}| {2,6} | {3,7:F1} | {4,4:F1} | {5,4:F1} | {6,8:F2} | {7,4:F2} | {8,8:P1}",
                    vc < 5 ? vc.ToString() : "5+", strong ? "strong" : "weak", g.Count,
                    Pct(ten, 0.5), Pct(ten, 0.9), Pct(ten, 0.99), Pct(dur, 0.5), Pct(dur, 0.9),
                    ten.Count > 0 ? ten.Count(x => x > 23.0) / (double)ten.Count : 0));
            }
        sb.AppendLine();
        sb.AppendLine("Same cut by root BASIS at four sounding voices (the texture the agent writes):");
        sb.AppendLine();
        sb.AppendLine("root basis (4 voices) |      n | ten p50 |  p90 |  p99 | share >23");
        sb.AppendLine("----------------------|--------|---------|------|------|----------");
        foreach (var g in rows.Where(r => r.Voices == 4).GroupBy(r => r.RootBasis)
                     .OrderByDescending(g => g.Count()))
        {
            var ten = g.Where(r => !double.IsNaN(r.Tension)).Select(r => r.Tension).OrderBy(x => x).ToList();
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-22}| {1,6} | {2,7:F1} | {3,4:F1} | {4,4:F1} | {5,8:P1}",
                g.Key, g.Count(), Pct(ten, 0.5), Pct(ten, 0.9), Pct(ten, 0.99),
                ten.Count > 0 ? ten.Count(x => x > 23.0) / (double)ten.Count : 0));
        }
        sb.AppendLine();

        // ── Table 4: the harshness/duration trade ──
        sb.AppendLine("## 4. The time-harshness trade: tension distribution by duration bin");
        sb.AppendLine();
        sb.AppendLine("duration bin | n      | ten p50 | p90  | p99  | share of all events");
        sb.AppendLine("-------------|--------|---------|------|------|--------------------");
        foreach (var bin in new[] { "<=1q", "1-2q", ">2q" })
        {
            var g = rows.Where(r => DurBin(r.DurTicks) == bin).ToList();
            var ten = g.Where(r => !double.IsNaN(r.Tension)).Select(r => r.Tension).OrderBy(x => x).ToList();
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-13}| {1,6} | {2,7:F1} | {3,4:F1} | {4,4:F1} | {5:P1}",
                bin, g.Count, Pct(ten, 0.5), Pct(ten, 0.9), Pct(ten, 0.99), g.Count / (double)rows.Count));
        }
        sb.AppendLine();

        // ── Table 5: joint occupancy — the “never writes” region ──
        sb.AppendLine("## 5. Joint occupancy: duration × tension × metric class × root strength");
        sb.AppendLine();
        sb.AppendLine("Every combination, with its event count and share. Empty and near-empty cells at the");
        sb.AppendLine("harsh/long/strong end are the corpus's own statement of what Palestrina does not write.");
        sb.AppendLine();
        sb.AppendLine("dur   | tension | metric | root   |      n | share");
        sb.AppendLine("------|---------|--------|--------|--------|-------");
        foreach (var dur in new[] { "<=1q", "1-2q", ">2q" })
            foreach (var ten in new[] { "<=11.5", "11.5-23", ">23" })
                foreach (var bc in classes)
                    foreach (var strong in new[] { true, false })
                    {
                        int n = rows.Count(r => DurBin(r.DurTicks) == dur && TenBin(r.Tension) == ten
                                             && r.BeatClass == bc && r.StrongRoot == strong);
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "{0,-6}| {1,-8}| {2,-7}| {3,-7}| {4,6} | {5:P2}",
                            dur, ten, bc == "strong-quarter" ? "strong" : bc == "weak-quarter" ? "weak" : "off",
                            strong ? "strong" : "weak", n, n / (double)rows.Count));
                    }
        sb.AppendLine();

        // ── Table 6: dissonant tone identity vs the aggregate's root ──
        sb.AppendLine("## 6. Is the dissonant tone the root? (share per kind)");
        sb.AppendLine();
        sb.AppendLine("kind                 |      n | diss tone IS analyzer root");
        sb.AppendLine("---------------------|--------|---------------------------");
        foreach (var g in rows.GroupBy(r => r.Kind).OrderByDescending(g => g.Count()).Take(8))
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-21}| {1,6} | {2:P1}",
                g.Key, g.Count(), g.Count(r => r.DissPcIsRoot) / (double)g.Count()));
        sb.AppendLine();

        sb.AppendLine("## Limitations");
        sb.AppendLine("- Duration here is the TONE's dissonant stretch, not the aggregate's whole dissonant");
        sb.AppendLine("  span across voices; the practice's own rule is stated per tone value, so this is the");
        sb.AppendLine("  matching quantity, but aggregate-span maxima are a separate (unmeasured) statistic.");
        sb.AppendLine("- Tension is the shipped analyzer's pair-sum (ISS-126): it grows with voice count.");
        sb.AppendLine("  Condition on the Voices column before comparing across textures.");
        sb.AppendLine("- The root basis is computed on the pitch-class set with doubling erased; doubling-");
        sb.AppendLine("  weighted root strength is not measured.");
        sb.AppendLine("- Corpus side only: the separating power against engine-refused configurations needs");
        sb.AppendLine("  the generated-side extract (Phase B, unbuilt).");
        return sb.ToString();
    }
}

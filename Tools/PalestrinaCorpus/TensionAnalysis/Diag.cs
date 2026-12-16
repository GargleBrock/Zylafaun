using Zylafaun.Services.Analysis.Harmony;

namespace TensionAnalysis;

/// <summary>Checks that would change how the report is read: does the stored Default asset
/// measure the same as the pristine one, does the cardinality-aware ceiling actually rise,
/// and what are the corpus's extreme sonorities.</summary>
public static class Diag
{
    public static void Run()
    {
        HarmonicAnalysisService.EnsureInitialized();
        var pristine = DissonanceProfile.CreateDefault();
        var stored = DissonanceProfileManager.Instance.GetProfile(DissonanceProfile.DefaultName);
        var key = HarmonicAnalysisService.CreateKeyFromPitchClass(0, "Major")!;

        Console.WriteLine("── stored 'Default' asset vs pristine CreateDefault() ──");
        if (stored == null) { Console.WriteLine("no stored Default asset"); }
        else
        {
            Console.WriteLine($"stored:   reading={stored.PairReading} floor={stored.DissonantDyadFloor} " +
                              $"slope={stored.DissonantDyadSlope} root={stored.PreferredRootMethod} " +
                              $"bias={stored.AnalyticBias} thirds={stored.ForceEnharmonicThirds} " +
                              $"turbSlope={stored.TurbulenceScalingSlope}");
            Console.WriteLine($"pristine: reading={pristine.PairReading} floor={pristine.DissonantDyadFloor} " +
                              $"slope={pristine.DissonantDyadSlope} root={pristine.PreferredRootMethod} " +
                              $"bias={pristine.AnalyticBias} thirds={pristine.ForceEnharmonicThirds} " +
                              $"turbSlope={pristine.TurbulenceScalingSlope}");
            Console.WriteLine($"turbulence table equal: {stored.IntervalTurbulence.SequenceEqual(pristine.IntervalTurbulence)}; " +
                              $"spread equal: {stored.OctaveSpreadScalingFactors.SequenceEqual(pristine.OctaveSpreadScalingFactors)}; " +
                              $"resonance equal: {stored.RootResonance.SequenceEqual(pristine.RootResonance)}");
        }

        // Same question, answered on real corpus aggregations rather than by field comparison.
        Corpus.Configure();
        var movs = CorpusLoader.LoadAll(Corpus.Root);
        var sets = new List<(string file, Slice s)>();
        foreach (var mov in movs)
            foreach (var s in SonorityAnalyzer.BuildSlices(mov))
                sets.Add((mov.RelPath, s));
        if (stored != null)
        {
            int n = 0, diff = 0; double maxDiff = 0;
            int step = Math.Max(1, sets.Count / 1500);
            for (int i = 0; i < sets.Count; i += step)
            {
                int[] p = sets[i].s.Pitches.Distinct().OrderBy(x => x).ToArray();
                if (p.Length < 2) continue;
                double a = Safe(pristine, p, key), b = Safe(stored, p, key);
                if (double.IsNaN(a) || double.IsNaN(b)) continue;
                n++;
                if (Math.Abs(a - b) > 1e-9) { diff++; maxDiff = Math.Max(maxDiff, Math.Abs(a - b)); }
            }
            Console.WriteLine($"measured over {n} corpus aggregations: {diff} differ (max {maxDiff:F3})");
        }

        Console.WriteLine("\n── cardinality-aware ceiling: what the oracle's construction actually measures ──");
        int[][] triads = { new[]{0,4,7}, new[]{0,3,8}, new[]{0,5,9}, new[]{0,3,7}, new[]{0,4,9}, new[]{0,5,8} };
        string[] names = { "maj root", "maj 1st", "maj 2nd", "min root", "min 1st", "min 2nd" };
        foreach (int doublings in new[] { 0, 1, 2 })
        {
            double worst = 0; string worstWhat = "";
            for (int t = 0; t < triads.Length; t++)
                foreach (int bass in new[] { 48, 50, 53, 55 })
                    for (int a = 0; a < 3; a++)
                    {
                        var members = doublings == 0 ? Array.Empty<int>()
                                    : doublings == 1 ? new[] { a } : null;
                        if (doublings == 2)
                            for (int b = a + 1; b < 3; b++) Consider(new[] { a, b });
                        else if (members != null) Consider(members);

                        void Consider(int[] doubled)
                        {
                            var tones = new List<int> { bass + triads[t][0], bass + triads[t][1], bass + triads[t][2] };
                            foreach (int m in doubled) tones.Add(bass + triads[t][m] + 12);
                            double v = Corpus.Tension(tones.Distinct().ToArray());
                            if (v > worst) { worst = v; worstWhat = $"{names[t]} bass{bass} +[{string.Join(",", doubled)}]"; }
                        }
                    }
            Console.WriteLine($"  {3 + doublings} tones: worst consonant-triad voicing = {worst:F3}  ({worstWhat})");
        }

        Console.WriteLine("\n── the real SonorityTensionOracle, asked directly ──");
        var dorian = new Zylafaun.Services.Generators.Counterpoint.ModeContext(
            62, System.Collections.Immutable.ImmutableArray.Create(2, 4, 5, 7, 9, 11, 0));
        var oracle = new Zylafaun.Services.Composing.SonorityTensionOracle(dorian);
        Console.WriteLine($"  analyzer in use: {oracle.AnalyzerName}");
        // D108 removed the oracle's per-cardinality LimitFor: it could never differ from the
        // flat ceiling. The local re-derivation stays, printed per tone count, because its
        // agreeing at every count IS the measurement that ruling rests on.
        Console.WriteLine($"  StableLimit = {Zylafaun.Services.Composing.SonorityTensionOracle.StableLimit:F3}");
        for (int n = 3; n <= 6; n++)
            Console.WriteLine($"  re-derived ceiling at {n} tones = {Corpus.LimitFor(n):F3}");
        int[][] checks = { new[] { 60, 64, 67 }, new[] { 55, 60, 64, 67 }, new[] { 59, 60 }, new[] { 48, 55, 64, 72 } };
        foreach (var c in checks)
            Console.WriteLine($"  oracle.Tension([{string.Join(" ", c)}]) = {oracle.Tension(c):F3}   (mine {Corpus.Tension(c):F3})");

        Console.WriteLine("\n── the corpus's most tense sonorities ──");
        var scored = sets.Select(x => (x.file, x.s, t: Corpus.Tension(x.s.Pitches)))
                         .Where(x => !double.IsNaN(x.t))
                         .OrderByDescending(x => x.t).Take(10);
        foreach (var (file, s, t) in scored)
            Console.WriteLine($"  {t,7:F2}  {file}  tick {s.Start} dur {s.Dur / 192.0:F2}q  [{string.Join(" ", s.Pitches)}]  {s.Class}");

        Console.WriteLine("\n── excursions above 11.5 lasting more than one quarter ──");
        var mt = Corpus.Measure();
        int longRuns = 0, totalRuns = 0;
        var examples = new List<string>();
        foreach (var m in mt)
        {
            double acc = 0; long start = 0; TensionSlice? prev = null;
            foreach (var s in m.Slices)
            {
                bool above = !double.IsNaN(s.Tension) && s.Tension > 11.5;
                bool cont = prev != null && prev.S.ContiguousWith(s.S);
                if (above && acc > 0 && cont) acc += s.Quarters;
                else if (above) { Close(); acc = s.Quarters; start = s.Start; }
                else Close();
                prev = s;
                void Close()
                {
                    if (acc <= 0) return;
                    totalRuns++;
                    if (acc > 1.001)
                    {
                        longRuns++;
                        if (examples.Count < 8)
                            examples.Add($"  {acc:F2}q  {m.Mov.RelPath} tick {start} (m.{m.Mov.Locate(start).Measure})");
                    }
                    acc = 0;
                }
            }
        }
        Console.WriteLine($"  {longRuns} of {totalRuns} excursions exceed one quarter ({100.0 * longRuns / totalRuns:F1}%)");
        foreach (var e in examples) Console.WriteLine(e);
    }

    static double Safe(DissonanceProfile p, int[] midi, KeyDiatonic key)
    {
        try { return HarmonicAnalysisService.TotalTension(p, midi, key); } catch { return double.NaN; }
    }
}

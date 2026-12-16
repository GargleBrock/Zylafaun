namespace TensionAnalysis;

/// <summary>Exhaustive scan of consonant-triad VOICINGS: every set of 3 to 5 distinct pitches in
/// a three-octave register whose pitch-class set is a complete major or minor triad. Answers
/// "which triad positions measure above 11.5" without relying on the close-position table.</summary>
public static class TriadScan
{
    public static void Run()
    {
        Corpus.Configure();
        Console.WriteLine("── every major/minor triad voicing, 3–5 tones, pitches 48..84 ──");
        Console.WriteLine("{0,-6} {1,-8} {2,-6} {3,7} {4,7} {5,7} {6,8} {7,10}",
            "root", "quality", "tones", "n", "min", "max", "above", "worst voicing");

        foreach (int rootPc in new[] { 0, 2, 6 })
            foreach (var (qual, pat) in new[] { ("major", new[] { 0, 4, 7 }), ("minor", new[] { 0, 3, 7 }) })
            {
                var pcs = pat.Select(i => (rootPc + i) % 12).ToArray();
                var pool = Enumerable.Range(48, 37).Where(p => pcs.Contains(((p % 12) + 12) % 12)).ToArray();
                for (int size = 3; size <= 6; size++)
                {
                    double min = double.MaxValue, max = double.MinValue;
                    int n = 0, above = 0; int[] worst = Array.Empty<int>();
                    foreach (var combo in Combinations(pool, size))
                    {
                        // must sound the complete triad
                        if (combo.Select(p => ((p % 12) + 12) % 12).Distinct().Count() != 3) continue;
                        double t = Corpus.Tension(combo);
                        if (double.IsNaN(t)) continue;
                        n++;
                        if (t < min) min = t;
                        if (t > max) { max = t; worst = (int[])combo.Clone(); }
                        if (t > 11.5) above++;
                    }
                    Console.WriteLine("{0,-6} {1,-8} {2,-6} {3,7} {4,7:F2} {5,7:F2} {6,8} {7,10}",
                        rootPc, qual, size, n, min, max, above, string.Join(" ", worst));
                }
            }

        Console.WriteLine("\n── the six close positions, for reference ──");
        foreach (var (name, set) in new (string, int[])[]
        {
            ("major root  C4 E4 G4", new[]{60,64,67}), ("major 1st   E4 G4 C5", new[]{64,67,72}),
            ("major 2nd   G4 C5 E5", new[]{67,72,76}), ("minor root  C4 Eb4 G4", new[]{60,63,67}),
            ("minor 1st   Eb4 G4 C5", new[]{63,67,72}), ("minor 2nd   G4 C5 Eb5", new[]{67,72,75}),
            ("dim root    B3 D4 F4", new[]{59,62,65}), ("dim 1st     D4 F4 B4", new[]{62,65,71}),
            ("dim 2nd     F4 B4 D5", new[]{65,71,74}),
        })
            Console.WriteLine($"  {name,-24} {Corpus.Tension(set),7:F2}");

        Console.WriteLine("\n── in the corpus: complete-triad slices measuring above 11.5 ──");
        var movs = Corpus.Measure();
        var tri = movs.SelectMany(m => m.Slices)
                      .Where(s => s.S.Class == "T" && !double.IsNaN(s.Tension)).ToList();
        double triTime = tri.Sum(s => (double)s.Dur);
        foreach (var g in tri.GroupBy(s => s.S.Quality + " " + s.S.Inversion)
                             .OrderByDescending(g => g.Sum(s => (double)s.Dur)))
        {
            double t = g.Sum(s => (double)s.Dur);
            double hot = g.Where(s => s.Tension > 11.5).Sum(s => (double)s.Dur);
            var vals = g.Select(s => s.Tension).Distinct().OrderBy(v => v).ToArray();
            Console.WriteLine($"  {g.Key,-14} {100 * t / triTime,5:F1}% of triad time   above 11.5: {100 * hot / t,5:F1}%   " +
                              $"values seen: {string.Join(" ", vals.Take(6).Select(v => v.ToString("F2")))}" +
                              (vals.Length > 6 ? $" … {vals[^1]:F2}" : ""));
        }
        double allHot = tri.Where(s => s.Tension > 11.5).Sum(s => (double)s.Dur);
        Console.WriteLine($"  ALL TRIADS: {100 * allHot / triTime:F1}% of triad time above 11.5");
    }

    static IEnumerable<int[]> Combinations(int[] pool, int k)
    {
        var idx = Enumerable.Range(0, k).ToArray();
        while (true)
        {
            yield return idx.Select(i => pool[i]).ToArray();
            int p = k - 1;
            while (p >= 0 && idx[p] == pool.Length - k + p) p--;
            if (p < 0) yield break;
            idx[p]++;
            for (int j = p + 1; j < k; j++) idx[j] = idx[j - 1] + 1;
        }
    }
}

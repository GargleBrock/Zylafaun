using Zylafaun.Services.Analysis.Harmony;

namespace TensionAnalysis;

/// <summary>A vertical slice carrying the tension the app's own analyzer measures for it.</summary>
public sealed class TensionSlice
{
    public required string File;
    public required Slice S;
    public double Tension;                 // NaN when the analyzer refused the aggregation
    public bool Measurable;                // at least two distinct sounding pitches
    public int Measure;
    public double Beat;                    // 1-based quarter within the bar, fractional off-grid
    public string BeatClass = "";          // strong | weak | off
    public double MovementPos;             // 0..1 across the movement
    public bool InStrictBlock;             // inside a triad run of at least one whole note
    public int DistinctPitches => S.Pitches.Distinct().Count();
    public long Start => S.Start;
    public long Dur => S.Dur;
    public double Quarters => S.Dur / 192.0;
    public Weighted W => new(Tension, S.Dur);
}

public sealed class MovementTension
{
    public required Movement Mov;
    public required List<TensionSlice> Slices;
    public required List<double> QuarterSeries;      // duration-weighted mean tension per quarter
    public required List<long> CadenceTicks;         // completed suspension-cadence arrivals
}

public static class Corpus
{
    static string? _root;
    public static string Root => _root ??= CorpusPaths.ResolveCorpusRoot(Array.Empty<string>());
    public static string OutDir => CorpusPaths.ResultsDir;
    public const int Ticks = 192;                    // per quarter, every file in the corpus

    static readonly Dictionary<string, double> Cache = new();
    static DissonanceProfile _profile = null!;
    static KeyDiatonic _key = null!;
    public static int AnalyzerRefusals;

    /// <summary>How many movements the last Measure() actually read, AFTER the merge resolves
    /// overlap between corpus sources. Reported rather than hard-coded: this file said "the
    /// 37-movement curated corpus" in its own output until 2026-08-15.</summary>
    public static int MovementCount;

    public static void Configure()
    {
        HarmonicAnalysisService.EnsureInitialized();
        _profile = DissonanceProfile.CreateDefault();
        _key = HarmonicAnalysisService.CreateKeyFromPitchClass(0, "Major")!;
    }

    public static DissonanceProfile Profile => _profile;

    /// <summary>Total tension of one sounding aggregation, by the D25 saved-asset call —
    /// exactly what SonorityTensionOracle.Tension does for the composing engine.</summary>
    public static double Tension(int[] pitches)
    {
        int[] canonical = pitches.Distinct().OrderBy(p => p).ToArray();
        if (canonical.Length < 2) return 0.0;
        string k = string.Join(",", canonical);
        if (Cache.TryGetValue(k, out double cached)) return cached;
        double v;
        try { v = HarmonicAnalysisService.TotalTension(_profile, canonical, _key); }
        catch (Exception) { v = double.NaN; AnalyzerRefusals++; }
        Cache[k] = v;
        return v;
    }

    /// <summary>The oracle's cardinality-aware stable ceiling, re-derived here by the same
    /// construction SonorityTensionOracle.LimitFor uses (D50.1 applied per tone count).</summary>
    public static double LimitFor(int distinctToneCount)
    {
        const double stable = 11.5;
        if (distinctToneCount <= 3) return stable;
        if (_limits.TryGetValue(distinctToneCount, out double c)) return c;
        int[][] triads =
        {
            new[] { 0, 4, 7 }, new[] { 0, 3, 8 }, new[] { 0, 5, 9 },
            new[] { 0, 3, 7 }, new[] { 0, 4, 9 }, new[] { 0, 5, 8 },
        };
        int doublings = distinctToneCount - 3;
        double worst = stable;
        foreach (int bass in new[] { 48, 50, 53, 55 })
            foreach (var tri in triads)
                for (int a = 0; a < 3; a++)
                {
                    if (doublings == 1) worst = Math.Max(worst, Measure(bass, tri, new[] { a }));
                    else if (doublings == 2)
                        for (int b = a + 1; b < 3; b++) worst = Math.Max(worst, Measure(bass, tri, new[] { a, b }));
                    else return double.PositiveInfinity;   // beyond the oracle's construction
                }
        _limits[distinctToneCount] = worst;
        return worst;

        double Measure(int bass, int[] tri, int[] doubled)
        {
            var tones = new List<int> { bass + tri[0], bass + tri[1], bass + tri[2] };
            foreach (int m in doubled) tones.Add(bass + tri[m] + 12);
            return Tension(tones.Distinct().ToArray());
        }
    }
    static readonly Dictionary<int, double> _limits = new();

    public static List<MovementTension> Measure()
    {
        var cadences = LoadCadenceArrivals();
        var result = new List<MovementTension>();
        // LoadAll resolves overlap between sources. Calling the raw loader here measured the
        // five contested Masses twice — 312,850 slices against the merged corpus's 297,565.
        var loaded = CorpusLoader.LoadAll(Root);
        MovementCount = loaded.Count;
        foreach (var mov in loaded)
        {
            var raw = SonorityAnalyzer.BuildSlices(mov);
            var runs = SonorityAnalyzer.BuildRuns(mov, raw)
                // A block is a triad run of at least a BREVE — the threshold the corpus analyzer
                // settled on under ISS-164, named rather than written in ticks so the two tools
                // cannot drift apart on it. It was `4 * Ticks` here, which was a breve in the old
                // transcription and became a semibreve with the corpus, halving the requirement.
                .Where(r => r.Dur >= NoteValue.Breve).ToList();

            var list = new List<TensionSlice>(raw.Count);
            foreach (var s in raw)
            {
                var (m, beat) = mov.Locate(s.Start);
                var ts = new TensionSlice
                {
                    File = mov.RelPath,
                    S = s,
                    Measure = m,
                    Beat = beat,
                    // The movement's own meter-aware classifier, shared with the corpus analyzer.
                    // This line read `q % 2 == 1 ? "strong" : "weak"` until 2026-08-15 — a 4/4
                    // assumption (ISS-163). In the corpus's original 4/2 the strong minims fall on
                    // quarters 1 and 5, not 1 and 3, so that form called every minim onset "strong".
                    BeatClass = mov.BeatStrengthAt(s.Start).Replace("-quarter", ""),
                    MovementPos = mov.LastOffTick > 0 ? s.Start / (double)mov.LastOffTick : 0,
                    InStrictBlock = runs.Any(r => s.Start >= r.Start && s.End <= r.End),
                };
                ts.Measurable = s.Pitches.Distinct().Count() >= 2;
                ts.Tension = Tension(s.Pitches);
                list.Add(ts);
            }

            result.Add(new MovementTension
            {
                Mov = mov,
                Slices = list,
                QuarterSeries = QuarterGrid(list, mov.LastOffTick),
                CadenceTicks = cadences.TryGetValue(mov.RelPath, out var cs) ? cs : new List<long>(),
            });
        }
        return result;
    }

    /// <summary>Duration-weighted mean tension in each quarter-note cell of the movement.
    /// Cells with nothing sounding come out as 0 (silence carries no tension).</summary>
    static List<double> QuarterGrid(List<TensionSlice> slices, long lastOff)
    {
        int cells = (int)(lastOff / Ticks) + 1;
        var num = new double[cells];
        var den = new double[cells];
        foreach (var ts in slices)
        {
            if (double.IsNaN(ts.Tension)) continue;
            long a = ts.Start, b = ts.Start + ts.Dur;
            for (long t = a; t < b;)
            {
                int cell = (int)(t / Ticks);
                long cellEnd = (cell + 1L) * Ticks;
                long seg = Math.Min(b, cellEnd) - t;
                if (cell < cells) { num[cell] += ts.Tension * seg; den[cell] += seg; }
                t += seg;
            }
        }
        var series = new List<double>(cells);
        for (int i = 0; i < cells; i++) series.Add(den[i] > 0 ? num[i] / den[i] : 0.0);
        return series;
    }

    /// <summary>Arrival ticks of the 490 COMPLETED suspension cadences, from the corpus
    /// analyzer's own cadences.csv (a suspension kernel that is not evaded).</summary>
    static Dictionary<string, List<long>> LoadCadenceArrivals()
    {
        var map = new Dictionary<string, List<long>>();
        string path = Path.Combine(OutDir, "cadences.csv");
        var lines = File.ReadAllLines(path);
        var head = SplitCsv(lines[0].TrimStart('\uFEFF'));
        int iFile = Array.IndexOf(head, "File"), iTick = Array.IndexOf(head, "Tick");
        int iSusp = Array.IndexOf(head, "Susp"), iEvaded = Array.IndexOf(head, "Evaded");
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            var f = SplitCsv(lines[i]);
            if (f[iSusp] == "None" || f[iEvaded] == "True") continue;
            string file = f[iFile];
            if (!map.TryGetValue(file, out var l)) map[file] = l = new List<long>();
            l.Add(long.Parse(f[iTick]));
        }
        foreach (var l in map.Values) { l.Sort(); }
        return map;
    }

    public static string[] SplitCsv(string line)
    {
        var outp = new List<string>();
        bool q = false; var sb = new System.Text.StringBuilder();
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

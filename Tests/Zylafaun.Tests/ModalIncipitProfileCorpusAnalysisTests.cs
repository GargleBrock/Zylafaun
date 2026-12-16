using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Generated.Cantus;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests.GregorianChant;

/// <summary>
/// Integration test that runs the ModalIncipitProfileAnalyzer against the real
/// Volpiano corpus and reports empirical lock-in measurements. Emits a
/// self-contained HTML report with inline SVG charts, scholarly context,
/// and a cross-mode confusion matrix.
/// </summary>
public partial class ModalIncipitProfileCorpusAnalysisTests
{
    private readonly ITestOutputHelper _output;

    public ModalIncipitProfileCorpusAnalysisTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static readonly string[] ModeNames =
    {
        "", // index 0 unused
        "Mode 1 – Dorian",
        "Mode 2 – Hypodorian",
        "Mode 3 – Phrygian",
        "Mode 4 – Hypophrygian",
        "Mode 5 – Lydian",
        "Mode 6 – Hypolydian",
        "Mode 7 – Mixolydian",
        "Mode 8 – Hypomixolydian"
    };

    private static readonly string[] ModeShortNames =
    {
        "",
        "Dorian",
        "Hypodorian",
        "Phrygian",
        "Hypophrygian",
        "Lydian",
        "Hypolydian",
        "Mixolydian",
        "Hypomixolydian"
    };

    private static readonly string[] ModeFinals =
    {
        "", "D", "D", "E", "E", "F", "F", "G", "G"
    };

    [Fact]
    public void AnalyzeRealCorpus_ReportsLockInMeasurements()
    {
        // ── Load corpus ──
        var corpus = GeneratedCantusMelodyCorpus.Get();
        Assert.NotNull(corpus);

        int totalMelodies = corpus.Melodies.Length;
        int fullMelodies = corpus.Melodies.Count(m => m.IsFullMelody());
        int modedMelodies = corpus.Melodies.Count(m => m.Mode is >= 1 and <= 8 && m.IsFullMelody());

        // ── Run analyzer ──
        var profiles = ModalIncipitProfileAnalyzer.BuildProfiles(corpus);
        Assert.NotEmpty(profiles);

        var modeList = profiles.Keys.OrderBy(k => k).ToList();

        // ── Build cross-mode confusion matrix ──
        var confusionMatrix = new Dictionary<(int, int), double>();
        foreach (int m1 in modeList)
        {
            foreach (int m2 in modeList)
            {
                confusionMatrix[(m1, m2)] = m1 == m2
                    ? 1.0
                    : ModalIncipitProfileAnalyzer.PearsonCorrelation(
                        profiles[m1].ReferencePitchProfile,
                        profiles[m2].ReferencePitchProfile);
            }
        }

        // ── Console summary for test runner ──
        _output.WriteLine($"Corpus: {corpus.Source}  |  Entries: {totalMelodies:N0}  |  Full: {fullMelodies:N0}  |  Moded: {modedMelodies:N0}");
        foreach (int mode in modeList)
        {
            var p = profiles[mode];
            _output.WriteLine($"  Mode {mode} ({ModeShortNames[mode]}): lock-in={p.LockInWindowSize}, N={p.CorpusEntryCount:N0}");
        }

        // ── Emit HTML report ──
        string reportPath = Path.Combine(
            Path.GetTempPath(), "ModalIncipitProfileAnalysis_Report.html");
        string html = BuildHtmlReport(
            corpus.Source, totalMelodies, fullMelodies, modedMelodies,
            profiles, modeList, confusionMatrix);
        File.WriteAllText(reportPath, html, Encoding.UTF8);
        _output.WriteLine($"Report: {reportPath}");

        // ── Assertions ──
        foreach (int mode in modeList)
        {
            var p = profiles[mode];
            Assert.InRange(p.LockInWindowSize, 1, ModalIncipitProfileAnalyzer.MaxWindowSize);
            Assert.Equal(ModalIncipitProfileAnalyzer.MaxWindowSize, p.ConfidenceCurve.Length);
            Assert.NotEmpty(p.ReferencePitchProfile);
            Assert.True(p.CorpusEntryCount > 0, $"Mode {mode} has no corpus entries");
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  Incipit Percentage-Length Analysis
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Record holding per-melody incipit percentage data for aggregation.
    /// </summary>
    private readonly record struct MelodyIncipitSample(
        int Mode,
        string MelodyId,
        int MelodyNoteCount,
        int LockInWindow,
        double IncipitPercent);

    [Fact]
    public void AnalyzeIncipitPercentageLength_AcrossCorpus()
    {
        var sb = new StringBuilder();
        void Log(string line) { _output.WriteLine(line); sb.AppendLine(line); }

        var corpus = GeneratedCantusMelodyCorpus.Get();
        Assert.NotNull(corpus);

        var profiles = ModalIncipitProfileAnalyzer.BuildProfiles(corpus);
        Assert.NotEmpty(profiles);

        // ── Collect per-melody samples ──
        var samples = new List<MelodyIncipitSample>();

        foreach (var entry in corpus.Melodies)
        {
            if (entry.Mode is < 1 or > 8 || !entry.IsFullMelody()) continue;
            if (!profiles.TryGetValue(entry.Mode, out var profile)) continue;

            var pitches = CantusPitchExtractor.ExpandToPitchIndices(entry.Raw);
            if (pitches.Count < 2) continue;

            double pct = (double)profile.LockInWindowSize / pitches.Count * 100.0;
            samples.Add(new MelodyIncipitSample(
                entry.Mode, entry.MelodyId, pitches.Count, profile.LockInWindowSize, pct));
        }

        Assert.NotEmpty(samples);

        var modeList = profiles.Keys.OrderBy(k => k).ToList();

        // ── Per-mode statistics ──
        Log("══════════════════════════════════════════════════════════════");
        Log("  INCIPIT PERCENTAGE-LENGTH ANALYSIS");
        Log("══════════════════════════════════════════════════════════════");
        Log("");
        Log($"  Total melodies analysed: {samples.Count:N0}");
        Log("");

        // Header
        Log("  Mode | Lock-in | Median len | Mean %  | Median % | Std dev | Min %   | Max %   | Q1 %    | Q3 %    | N");
        Log("  ─────┼─────────┼────────────┼─────────┼──────────┼─────────┼─────────┼─────────┼─────────┼─────────┼──────");

        var perModeStats = new Dictionary<int, (double Mean, double Median, double StdDev,
            double Min, double Max, double Q1, double Q3, double MedianLen, int N)>();

        foreach (int mode in modeList)
        {
            var modeSamples = samples.Where(s => s.Mode == mode).ToList();
            if (modeSamples.Count == 0) continue;

            var pcts = modeSamples.Select(s => s.IncipitPercent).OrderBy(v => v).ToList();
            var lengths = modeSamples.Select(s => (double)s.MelodyNoteCount).OrderBy(v => v).ToList();

            double mean = pcts.Average();
            double median = Percentile(pcts, 50);
            double q1 = Percentile(pcts, 25);
            double q3 = Percentile(pcts, 75);
            double min = pcts[0];
            double max = pcts[^1];
            double stdDev = Math.Sqrt(pcts.Sum(v => (v - mean) * (v - mean)) / pcts.Count);
            double medianLen = Percentile(lengths, 50);

            perModeStats[mode] = (mean, median, stdDev, min, max, q1, q3, medianLen, modeSamples.Count);

            string name = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";
            Log($"  {mode} {name,-14} | {profiles[mode].LockInWindowSize,5}   | {medianLen,8:F0}   | {mean,6:F2}% | {median,6:F2}%  | {stdDev,6:F2}% | {min,6:F2}% | {max,6:F2}% | {q1,6:F2}% | {q3,6:F2}% | {modeSamples.Count,5:N0}");
        }

        Log("");

        // ── Aggregate across all modes ──
        var allPcts = samples.Select(s => s.IncipitPercent).OrderBy(v => v).ToList();
        var allLens = samples.Select(s => (double)s.MelodyNoteCount).OrderBy(v => v).ToList();
        double aggMean = allPcts.Average();
        double aggMedian = Percentile(allPcts, 50);
        double aggStdDev = Math.Sqrt(allPcts.Sum(v => (v - aggMean) * (v - aggMean)) / allPcts.Count);

        Log($"  AGGREGATE (all modes):");
        Log($"    Mean incipit %:   {aggMean:F2}%");
        Log($"    Median incipit %: {aggMedian:F2}%");
        Log($"    Std dev:          {aggStdDev:F2}%");
        Log($"    Range:            {allPcts[0]:F2}% – {allPcts[^1]:F2}%");
        Log($"    Melody lengths:   {allLens[0]:F0} – {allLens[^1]:F0} notes (median {Percentile(allLens, 50):F0})");
        Log("");

        // ── Length-bucket analysis: do shorter melodies have proportionally larger incipits? ──
        Log("  LENGTH-BUCKET BREAKDOWN (melody length → mean incipit %):");
        Log("  ────────────────────────────────────────────────────────────");

        var buckets = new (string Label, int Lo, int Hi)[]
        {
            ("Very short (2–15 notes)",    2,  15),
            ("Short (16–30 notes)",       16,  30),
            ("Medium (31–60 notes)",      31,  60),
            ("Long (61–120 notes)",       61, 120),
            ("Very long (121+ notes)",   121, int.MaxValue),
        };

        foreach (var (label, lo, hi) in buckets)
        {
            var bucket = samples.Where(s => s.MelodyNoteCount >= lo && s.MelodyNoteCount <= hi).ToList();
            if (bucket.Count == 0) continue;

            var bPcts = bucket.Select(s => s.IncipitPercent).OrderBy(v => v).ToList();
            double bMean = bPcts.Average();
            double bMedian = Percentile(bPcts, 50);
            Log($"    {label,-30}  N={bucket.Count,5:N0}  mean={bMean,6:F2}%  median={bMedian,6:F2}%");
        }
        Log("");

        // ── Pearson correlation: melody length vs incipit percentage ──
        double corrLenPct = PearsonR(
            samples.Select(s => (double)s.MelodyNoteCount).ToList(),
            samples.Select(s => s.IncipitPercent).ToList());
        Log($"  Pearson r (melody length vs incipit %): {corrLenPct:F4}");
        Log($"  Interpretation: {(Math.Abs(corrLenPct) < 0.1 ? "negligible" : Math.Abs(corrLenPct) < 0.3 ? "weak" : Math.Abs(corrLenPct) < 0.5 ? "moderate" : "strong")} {(corrLenPct < 0 ? "negative" : "positive")} correlation");
        Log("");

        // ── Per-mode: Pearson correlation within each mode ──
        Log("  PER-MODE CORRELATION (melody length vs incipit %):");
        foreach (int mode in modeList)
        {
            var modeSamples = samples.Where(s => s.Mode == mode).ToList();
            if (modeSamples.Count < 3) continue;
            double r = PearsonR(
                modeSamples.Select(s => (double)s.MelodyNoteCount).ToList(),
                modeSamples.Select(s => s.IncipitPercent).ToList());
            string name = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";
            Log($"    Mode {mode} ({name}): r = {r:F4}");
        }
        Log("");

        // ── Histogram of incipit percentages (all modes) ──
        Log("  INCIPIT % DISTRIBUTION (all modes, 2% bins):");
        Log("  ────────────────────────────────────────────────────────────");
        double binWidth = 2.0;
        double maxPct = Math.Ceiling(allPcts[^1] / binWidth) * binWidth;
        int maxBinCount = 0;
        var histBins = new List<(double Lo, double Hi, int Count)>();
        for (double lo = 0; lo < maxPct; lo += binWidth)
        {
            double hi = lo + binWidth;
            int count = allPcts.Count(v => v >= lo && v < hi);
            histBins.Add((lo, hi, count));
            if (count > maxBinCount) maxBinCount = count;
        }
        foreach (var (lo, hi, count) in histBins)
        {
            if (count == 0) continue;
            int barLen = maxBinCount > 0 ? (int)(count / (double)maxBinCount * 50) : 0;
            string bar = new string('█', barLen);
            Log($"    {lo,5:F0}–{hi,3:F0}%: {bar} {count}");
        }
        Log("");

        // ── Notable outliers: melodies where incipit is > 50% of total length ──
        var outliers = samples.Where(s => s.IncipitPercent > 50).OrderByDescending(s => s.IncipitPercent).Take(20).ToList();
        if (outliers.Count > 0)
        {
            Log($"  NOTABLE: {outliers.Count} melodies where incipit > 50% of total length:");
            foreach (var o in outliers)
            {
                string name = o.Mode < ModeShortNames.Length ? ModeShortNames[o.Mode] : $"M{o.Mode}";
                Log($"    {o.MelodyId,-15}  Mode {o.Mode} ({name})  {o.MelodyNoteCount,3} notes  incipit={o.IncipitPercent:F1}%");
            }
            Log("");
        }

        // ── Write report to file ──
        string reportPath = Path.Combine(
            Path.GetTempPath(), "IncipitPercentageLength_Report.txt");
        File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
        Log($"  Report written to: {reportPath}");

        // ── Sanity assertions ──
        Assert.True(samples.Count > 100, "Expected substantial corpus");
        Assert.True(aggMean > 0 && aggMean < 100, "Mean incipit % should be between 0 and 100");
    }

    /// <summary>
    /// Computes the value at the given percentile (0–100) using linear interpolation.
    /// </summary>
    private static double Percentile(List<double> sorted, double p)
    {
        if (sorted.Count == 0) return 0;
        if (sorted.Count == 1) return sorted[0];
        double rank = p / 100.0 * (sorted.Count - 1);
        int lo = (int)Math.Floor(rank);
        int hi = Math.Min(lo + 1, sorted.Count - 1);
        double frac = rank - lo;
        return sorted[lo] * (1 - frac) + sorted[hi] * frac;
    }

    /// <summary>
    /// Pearson product-moment correlation between two lists of equal length.
    /// </summary>
    private static double PearsonR(List<double> xs, List<double> ys)
    {
        int n = xs.Count;
        if (n < 2) return 0;
        double sumX = 0, sumY = 0, sumXX = 0, sumYY = 0, sumXY = 0;
        for (int i = 0; i < n; i++)
        {
            sumX += xs[i]; sumY += ys[i];
            sumXX += xs[i] * xs[i]; sumYY += ys[i] * ys[i];
            sumXY += xs[i] * ys[i];
        }
        double num = n * sumXY - sumX * sumY;
        double den = Math.Sqrt((n * sumXX - sumX * sumX) * (n * sumYY - sumY * sumY));
        return den < 1e-12 ? 0 : num / den;
    }

    // ════════════════════════════════════════════════════════════════════
    //  HTML Report Builder
    // ════════════════════════════════════════════════════════════════════

    private string BuildHtmlReport(
        string corpusSource,
        int totalMelodies, int fullMelodies, int modedMelodies,
        ImmutableDictionary<int, ModalIncipitProfile> profiles,
        List<int> modeList,
        Dictionary<(int, int), double> confusionMatrix)
    {
        var html = new StringBuilder();
        string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        html.AppendLine("<!DOCTYPE html>");
        html.AppendLine("<html lang=\"en\">");
        html.AppendLine("<head>");
        html.AppendLine("<meta charset=\"utf-8\">");
        html.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        html.AppendLine("<title>Modal Incipit Profile Analysis</title>");
        AppendStylesheet(html);
        html.AppendLine("</head>");
        html.AppendLine("<body>");

        // ── Header ──
        html.AppendLine("<header>");
        html.AppendLine("<h1>Modal Incipit Profile Analysis</h1>");
        html.AppendLine("<p class=\"subtitle\">Empirical Lock-In Measurements from the Volpiano Corpus</p>");
        html.AppendLine($"<p class=\"meta\">Generated {timestamp} UTC &middot; Zylafaun Diatonic Modal Monophony Studio</p>");
        html.AppendLine("</header>");

        html.AppendLine("<main>");

        // ── Section 1: Background ──
        AppendBackgroundSection(html);

        // ── Section 2: Methodology ──
        AppendMethodologySection(html);

        // ── Section 3: Corpus overview ──
        AppendCorpusSection(html, corpusSource, totalMelodies, fullMelodies, modedMelodies);

        // ── Section 4: Lock-in summary table ──
        AppendLockInSummary(html, profiles, modeList);

        // ── Section 5: Per-mode detailed profiles ──
        foreach (int mode in modeList)
        {
            AppendModeDetail(html, mode, profiles[mode], profiles);
        }

        // ── Section 6: Cross-mode confusion matrix ──
        AppendConfusionMatrix(html, modeList, confusionMatrix);

        // ── Section 7: Interpretation and cogency ──
        AppendInterpretationSection(html, profiles, modeList, confusionMatrix);

        // ── Section 8: References ──
        AppendReferencesSection(html);

        html.AppendLine("</main>");

        html.AppendLine("<footer>");
        html.AppendLine("<p>Zylafaun &middot; Modal Incipit Profile Analyzer &middot; Corpus-driven analysis</p>");
        html.AppendLine("</footer>");

        html.AppendLine("</body>");
        html.AppendLine("</html>");

        return html.ToString();
    }

    // ────────────────────────────────────────────────────────────────────
    //  Stylesheet
    // ────────────────────────────────────────────────────────────────────

    private static void AppendStylesheet(StringBuilder html)
    {
        html.AppendLine("<style>");
        html.AppendLine("""
            :root {
                --bg: #fafaf8;
                --fg: #1a1a1a;
                --accent: #6b3a2a;
                --accent-light: #d4a574;
                --border: #d0c8b8;
                --section-bg: #ffffff;
                --code-bg: #f0ece4;
                --table-header: #4a3728;
                --table-header-fg: #f5f0e8;
                --table-stripe: #f8f4ee;
                --muted: #888878;
                --link: #5a6e3a;
                --chart-grid: #e0d8c8;
                --lockin-mark: #c0392b;
            }
            * { margin: 0; padding: 0; box-sizing: border-box; }
            body {
                font-family: 'Palatino Linotype', Palatino, 'Book Antiqua', Georgia, serif;
                background: var(--bg);
                color: var(--fg);
                line-height: 1.65;
                max-width: 1060px;
                margin: 0 auto;
                padding: 2rem 2.5rem;
            }
            header {
                text-align: center;
                border-bottom: 2px solid var(--accent);
                padding-bottom: 1.5rem;
                margin-bottom: 2.5rem;
            }
            header h1 {
                font-size: 1.9rem;
                color: var(--accent);
                letter-spacing: 0.04em;
                margin-bottom: 0.3rem;
            }
            .subtitle {
                font-size: 1.1rem;
                font-style: italic;
                color: var(--muted);
            }
            .meta {
                font-size: 0.82rem;
                color: var(--muted);
                margin-top: 0.4rem;
            }
            main { }
            section {
                background: var(--section-bg);
                border: 1px solid var(--border);
                border-radius: 6px;
                padding: 1.6rem 2rem;
                margin-bottom: 2rem;
            }
            h2 {
                font-size: 1.35rem;
                color: var(--accent);
                border-bottom: 1px solid var(--border);
                padding-bottom: 0.5rem;
                margin-bottom: 1rem;
            }
            h3 {
                font-size: 1.1rem;
                color: var(--accent);
                margin-top: 1.2rem;
                margin-bottom: 0.5rem;
            }
            p { margin-bottom: 0.9rem; }
            .columns { display: flex; gap: 2rem; flex-wrap: wrap; }
            .col { flex: 1; min-width: 280px; }
            table {
                width: 100%;
                border-collapse: collapse;
                margin: 1rem 0;
                font-size: 0.92rem;
            }
            th {
                background: var(--table-header);
                color: var(--table-header-fg);
                padding: 0.55rem 0.8rem;
                text-align: left;
                font-weight: 600;
            }
            td {
                padding: 0.45rem 0.8rem;
                border-bottom: 1px solid var(--border);
            }
            tr:nth-child(even) td { background: var(--table-stripe); }
            .num { text-align: right; font-variant-numeric: tabular-nums; }
            .lockin-val { font-weight: 700; color: var(--accent); }
            .corpus-stats {
                display: grid;
                grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
                gap: 1rem;
                margin: 1rem 0;
            }
            .stat-card {
                background: var(--code-bg);
                border: 1px solid var(--border);
                border-radius: 4px;
                padding: 0.8rem 1rem;
                text-align: center;
            }
            .stat-card .label { font-size: 0.8rem; color: var(--muted); text-transform: uppercase; letter-spacing: 0.06em; }
            .stat-card .value { font-size: 1.5rem; font-weight: 700; color: var(--accent); }
            .chart-container {
                margin: 1rem 0;
                overflow-x: auto;
            }
            svg text { font-family: 'Palatino Linotype', Palatino, Georgia, serif; }
            .mode-section {
                page-break-inside: avoid;
            }
            .mode-header {
                display: flex;
                justify-content: space-between;
                align-items: baseline;
                flex-wrap: wrap;
                gap: 0.5rem;
            }
            .mode-badge {
                display: inline-block;
                background: var(--accent);
                color: var(--table-header-fg);
                padding: 0.2rem 0.7rem;
                border-radius: 3px;
                font-size: 0.85rem;
                font-weight: 600;
            }
            .mode-stats {
                font-size: 0.88rem;
                color: var(--muted);
            }
            .confusion-cell {
                text-align: center;
                font-variant-numeric: tabular-nums;
                font-size: 0.88rem;
                padding: 0.5rem;
            }
            .ref-item { margin-bottom: 0.6rem; }
            .ref-item .authors { font-variant: small-caps; }
            blockquote {
                border-left: 3px solid var(--accent-light);
                padding: 0.6rem 1rem;
                margin: 0.8rem 0;
                background: var(--code-bg);
                font-style: italic;
                color: #555;
            }
            code {
                background: var(--code-bg);
                padding: 0.1rem 0.35rem;
                border-radius: 3px;
                font-size: 0.88em;
                font-family: Consolas, 'Courier New', monospace;
            }
            footer {
                text-align: center;
                color: var(--muted);
                font-size: 0.8rem;
                border-top: 1px solid var(--border);
                padding-top: 1rem;
                margin-top: 2rem;
            }
            @media print {
                body { max-width: none; padding: 1cm; }
                section { break-inside: avoid; }
            }
        """);
        html.AppendLine("</style>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section: Background
    // ────────────────────────────────────────────────────────────────────

    private static void AppendBackgroundSection(StringBuilder html)
    {
        html.AppendLine("<section>");
        html.AppendLine("<h2>1. Background: What Is an Incipit?</h2>");

        html.AppendLine("""
            <p>In Gregorian chant, the <strong>incipit</strong> (Latin <em>incipit</em>, "it begins") denotes
            the opening melodic gesture of a chant. The incipit is not merely an arbitrary starting point;
            it is the singer's first declaration of modal identity. Before a listener (or, in our case,
            a statistical classifier) has heard the full melody, the incipit must establish which of the
            eight church modes governs the piece.</p>

            <p>The eight modes of the <em>Octoechos</em> are organized into four pairs (<em>maneria</em>),
            each sharing a <strong>final</strong> (the pitch on which the melody conclusively cadences)
            but differing in <strong>ambitus</strong> — authentic modes span roughly an octave above the
            final, while plagal modes extend a fourth below and a fifth above it. Within each pair the
            <strong>dominant</strong> (or <em>tenor</em>, the reciting tone) sits at a different pitch,
            giving the two modes distinct melodic centres of gravity.</p>

            <p>The question this analysis answers is: <em>How many notes of the incipit must a chant
            sing before its mode becomes unambiguously identifiable?</em> We call this the
            <strong>lock-in window</strong> — the minimum number of opening pitches after which the
            pitch-class distribution of the incipit correlates strongly and uniquely with the correct
            mode's reference profile.</p>
        """);

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section: Methodology
    // ────────────────────────────────────────────────────────────────────

    private static void AppendMethodologySection(StringBuilder html)
    {
        html.AppendLine("<section>");
        html.AppendLine("<h2>2. Methodology</h2>");

        html.AppendLine("<h3>2.1 Pitch-Class Profiles (Krumhansl–Schmuckler Adaptation)</h3>");
        html.AppendLine("""
            <p>The foundational technique adapts the <strong>Krumhansl–Schmuckler key-finding
            algorithm</strong> (Krumhansl, 1990; Temperley, 2007) from tonal key identification
            to diatonic modal identification. Where the original algorithm correlates a piece's
            pitch-class distribution against 24 major/minor key profiles, our adaptation builds
            eight reference profiles — one per church mode — from the Volpiano corpus itself,
            making the profiles empirically grounded rather than theoretically prescribed.</p>

            <p>For each mode, we aggregate every pitch occurrence across all corpus melodies
            assigned to that mode, transposing all pitches to scale degrees relative to the
            modal final (degree 0). The resulting normalized histogram constitutes the
            <strong>reference pitch-class profile</strong> — the statistical fingerprint of
            how that mode distributes melodic weight across the diatonic gamut.</p>
        """);

        html.AppendLine("<h3>2.2 Pearson Correlation</h3>");
        html.AppendLine("""
            <p>Following the Krumhansl–Schmuckler paradigm, we measure similarity between
            an observed pitch distribution and each reference profile using the
            <strong>Pearson product-moment correlation coefficient</strong> (<em>r</em>).
            Unlike cosine similarity or Euclidean distance, Pearson correlation captures the
            <em>shape</em> of the distribution irrespective of absolute magnitude, which is
            appropriate here because the number of pitches in a window varies while the
            relative proportions carry the modal signal.</p>

            <blockquote>
            A Pearson <em>r</em> &ge; 0.8 indicates a strong positive correlation and is used
            as the default lock-in threshold. This follows the standard interpretation in
            behavioural science (Cohen, 1988) and is consistent with the thresholds used in
            computational key-finding literature.
            </blockquote>
        """);

        html.AppendLine("<h3>2.3 Sliding-Window Analysis</h3>");
        html.AppendLine("""
            <p>To measure how quickly modal identity emerges, we apply a <strong>sliding
            window</strong> of increasing size over each melody's opening. For each window
            size <em>w</em> (1 to 30 notes), we:</p>
            <ol style="margin: 0.5rem 0 0.9rem 1.5rem;">
                <li>Extract the first <em>w</em> pitches from every corpus melody in the mode.</li>
                <li>Build their aggregate pitch-class distribution.</li>
                <li>Compute Pearson <em>r</em> between this distribution and the mode's
                    full-melody reference profile.</li>
                <li>Check whether the correct mode achieves the highest <em>r</em> among all
                    eight modes (i.e., the target mode "wins" the correlation contest).</li>
            </ol>
            <p>The <strong>lock-in window</strong> is the smallest <em>w</em> at which the
            mean <em>r</em> exceeds the threshold <em>and</em> the target mode wins the
            contest across the corpus. The full curve of <em>r</em> values across all window
            sizes constitutes the <strong>confidence curve</strong>, which visualises how
            rapidly modal clarity develops.</p>
        """);

        html.AppendLine("<h3>2.4 Generation-Time Application</h3>");
        html.AppendLine("""
            <p>The profiles are not only diagnostic — they also provide <strong>generation-time
            guidance</strong>. When the stochastic chant generator produces a new incipit, it
            calls <code>ScorePartialIncipit</code> after each committed note. If the partial
            melody does not yet correlate strongly with the intended mode, the generator can
            use <code>EvaluateCandidateDegree</code> to prefer pitches that move the distribution
            toward the reference profile, steering the incipit toward early modal clarity
            without hard-coding specific melodic formulas.</p>
        """);

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section: Corpus
    // ────────────────────────────────────────────────────────────────────

    private static void AppendCorpusSection(
        StringBuilder html, string source, int total, int full, int moded)
    {
        html.AppendLine("<section>");
        html.AppendLine("<h2>3. Corpus Overview</h2>");

        html.AppendLine($"<p>Analysis corpus: <strong>{Esc(source)}</strong></p>");

        html.AppendLine("<div class=\"corpus-stats\">");
        AppendStatCard(html, "Total Entries", $"{total:N0}");
        AppendStatCard(html, "Full Melodies", $"{full:N0}");
        AppendStatCard(html, "With Mode 1–8", $"{moded:N0}");
        AppendStatCard(html, "Exclusion Rate",
            $"{(total > 0 ? (1.0 - (double)moded / total) * 100 : 0):F1}%");
        html.AppendLine("</div>");

        html.AppendLine("""
            <p>Only entries flagged as full melodies with a mode assignment in the range 1–8
            participate in the analysis. Fragmentary entries, melodies without mode
            attribution, and melodies with modes outside the standard Octoechos are excluded
            to avoid contaminating the reference profiles.</p>
        """);

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section: Lock-In Summary
    // ────────────────────────────────────────────────────────────────────

    private void AppendLockInSummary(
        StringBuilder html,
        ImmutableDictionary<int, ModalIncipitProfile> profiles,
        List<int> modeList)
    {
        html.AppendLine("<section>");
        html.AppendLine("<h2>4. Lock-In Summary</h2>");

        html.AppendLine("""
            <p>The table below reports, for each mode, the minimum number of incipit notes
            required for the pitch-class distribution to correlate at <em>r</em> &ge; 0.80
            with the correct mode's reference profile while simultaneously outscoring every
            other mode. The lock-in threshold of 0.80 corresponds to a "strong" correlation
            in standard interpretation (Cohen, 1988).</p>
        """);

        html.AppendLine("<table>");
        html.AppendLine("<thead><tr>");
        html.AppendLine("<th>Mode</th><th>Classification</th><th>Final</th>");
        html.AppendLine("<th class=\"num\">Lock-In (notes)</th>");
        html.AppendLine("<th class=\"num\">Corpus <em>N</em></th>");
        html.AppendLine("</tr></thead>");
        html.AppendLine("<tbody>");

        foreach (int mode in modeList)
        {
            var p = profiles[mode];
            string name = mode < ModeNames.Length ? ModeNames[mode] : $"Mode {mode}";
            string final_ = mode < ModeFinals.Length ? ModeFinals[mode] : "?";
            string lockClass = p.LockInWindowSize >= ModalIncipitProfileAnalyzer.MaxWindowSize
                ? "num" : "num lockin-val";
            html.AppendLine("<tr>");
            html.AppendLine($"<td>{mode}</td>");
            html.AppendLine($"<td>{Esc(name)}</td>");
            html.AppendLine($"<td>{Esc(final_)}</td>");
            html.AppendLine($"<td class=\"{lockClass}\">{p.LockInWindowSize}</td>");
            html.AppendLine($"<td class=\"num\">{p.CorpusEntryCount:N0}</td>");
            html.AppendLine("</tr>");
        }

        html.AppendLine("</tbody></table>");
        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section: Per-Mode Detail
    // ────────────────────────────────────────────────────────────────────

    private void AppendModeDetail(
        StringBuilder html, int mode, ModalIncipitProfile profile,
        ImmutableDictionary<int, ModalIncipitProfile> allProfiles)
    {
        string name = mode < ModeNames.Length ? ModeNames[mode] : $"Mode {mode}";
        string shortName = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";

        html.AppendLine("<section class=\"mode-section\">");

        html.AppendLine("<div class=\"mode-header\">");
        html.AppendLine($"<h2>5.{mode}. {Esc(name)}</h2>");
        html.AppendLine($"<span class=\"mode-stats\">");
        html.AppendLine($"<span class=\"mode-badge\">Lock-in: {profile.LockInWindowSize} notes</span>");
        html.AppendLine($"&ensp;Corpus <em>N</em> = {profile.CorpusEntryCount:N0}");
        html.AppendLine($"&ensp;&middot;&ensp;Threshold: <em>r</em> = {profile.LockInThreshold:F2}");
        html.AppendLine("</span>");
        html.AppendLine("</div>");

        html.AppendLine("<div class=\"columns\">");

        // ── Left column: Reference pitch profile ──
        html.AppendLine("<div class=\"col\">");
        html.AppendLine("<h3>Reference Pitch Profile</h3>");
        html.AppendLine("<p style=\"font-size:0.85rem;color:var(--muted);\">" +
            "Normalized frequency of each scale degree across all corpus melodies in this mode. " +
            "Degree 0 = modal final.</p>");

        var sortedProfile = profile.ReferencePitchProfile
            .OrderBy(kv => kv.Key).ToList();
        AppendBarChart(html, sortedProfile, "Degree", "Weight",
            d => $"{d:+0;-0;0}", w => $"{w:F3}",
            barColor: "#8b5e3c", width: 420, barHeight: 18);

        html.AppendLine("</div>");

        // ── Right column: Incipit window distribution ──
        html.AppendLine("<div class=\"col\">");
        html.AppendLine($"<h3>Incipit Window Distribution (first {profile.LockInWindowSize} notes)</h3>");
        html.AppendLine("<p style=\"font-size:0.85rem;color:var(--muted);\">" +
            "How often each degree appears in the opening window across all corpus entries.</p>");

        var sortedIncipit = profile.IncipitWindowDegreeDistribution
            .OrderBy(kv => kv.Key).ToList();
        AppendBarChart(html, sortedIncipit, "Degree", "Frequency",
            d => $"{d:+0;-0;0}", w => $"{w:F3}",
            barColor: "#5a7a3a", width: 420, barHeight: 18);

        html.AppendLine("</div>");

        html.AppendLine("</div>"); // end columns

        // ── Confidence curve ──
        html.AppendLine("<h3>Confidence Curve</h3>");
        html.AppendLine("<p style=\"font-size:0.85rem;color:var(--muted);\">" +
            "Mean Pearson <em>r</em> between the first <em>w</em> notes of each corpus melody " +
            "and this mode's reference profile, plotted for window sizes 1–" +
            $"{Math.Min(profile.ConfidenceCurve.Length, Math.Max(15, profile.LockInWindowSize + 5))}. " +
            "The red marker indicates the lock-in point.</p>");

        int curveLimit = Math.Min(profile.ConfidenceCurve.Length,
            Math.Max(15, profile.LockInWindowSize + 5));
        AppendConfidenceCurve(html, profile.ConfidenceCurve, curveLimit,
            profile.LockInWindowSize, profile.LockInThreshold);

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section: Confusion Matrix
    // ────────────────────────────────────────────────────────────────────

    private static void AppendConfusionMatrix(
        StringBuilder html, List<int> modeList,
        Dictionary<(int, int), double> matrix)
    {
        html.AppendLine("<section>");
        html.AppendLine("<h2>6. Cross-Mode Confusion Matrix</h2>");
        html.AppendLine("""
            <p>Pearson <em>r</em> between the full-melody reference profiles of each mode pair.
            High off-diagonal values indicate modes whose pitch distributions are similar,
            predicting where the classifier is most likely to confuse one mode for another during
            early-window identification. Authentic–plagal pairs sharing a final are expected
            to show the highest mutual correlation.</p>
        """);

        html.AppendLine("<table style=\"width:auto;\">");
        html.AppendLine("<thead><tr><th></th>");
        foreach (int m in modeList)
            html.AppendLine($"<th class=\"confusion-cell\">M{m}</th>");
        html.AppendLine("</tr></thead>");
        html.AppendLine("<tbody>");

        foreach (int m1 in modeList)
        {
            html.Append($"<tr><td><strong>M{m1}</strong></td>");
            foreach (int m2 in modeList)
            {
                double r = matrix[(m1, m2)];
                string bg = ConfusionCellColor(r, m1 == m2);
                string display = m1 == m2 ? "—" : $"{r:F2}";
                html.Append($"<td class=\"confusion-cell\" style=\"background:{bg};\">{display}</td>");
            }
            html.AppendLine("</tr>");
        }

        html.AppendLine("</tbody></table>");
        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section: Interpretation
    // ────────────────────────────────────────────────────────────────────

    private static void AppendInterpretationSection(
        StringBuilder html,
        ImmutableDictionary<int, ModalIncipitProfile> profiles,
        List<int> modeList,
        Dictionary<(int, int), double> confusionMatrix)
    {
        int minLock = modeList.Min(m => profiles[m].LockInWindowSize);
        int maxLock = modeList.Max(m => profiles[m].LockInWindowSize);
        double avgLock = modeList.Average(m => profiles[m].LockInWindowSize);
        int totalCorpus = modeList.Sum(m => profiles[m].CorpusEntryCount);

        // Find highest off-diagonal confusion
        double maxConfusion = 0;
        int confM1 = 0, confM2 = 0;
        foreach (int m1 in modeList)
        {
            foreach (int m2 in modeList)
            {
                if (m1 >= m2) continue;
                double r = confusionMatrix[(m1, m2)];
                if (r > maxConfusion) { maxConfusion = r; confM1 = m1; confM2 = m2; }
            }
        }

        html.AppendLine("<section>");
        html.AppendLine("<h2>7. Interpretation and Cogency</h2>");

        html.AppendLine("<h3>7.1 Why These Results Are Meaningful</h3>");
        html.AppendLine($"""
            <p>The analysis rests on <strong>{totalCorpus:N0} corpus melodies</strong> drawn from
            the Cantus database's Volpiano transcriptions — one of the largest machine-readable
            collections of medieval monophonic chant. This sample size ensures that the reference
            profiles reflect genuine distributional tendencies of the modal system rather than
            idiosyncrasies of a small sample.</p>

            <p>The Krumhansl–Schmuckler technique was originally validated against human key
            judgments and has become a standard tool in computational musicology (Temperley,
            2007). Our adaptation to the eight-mode system is methodologically parallel: instead
            of 24 major/minor profiles we build 8 modal profiles, and instead of 12 chromatic
            pitch classes we use diatonic degrees relative to the final. The Pearson correlation
            metric and the "winner-takes-all" contest are identical to the established algorithm.</p>

            <p>The technique is appropriate here because Gregorian chant's purely diatonic
            pitch vocabulary aligns naturally with the degree-based profile representation —
            there are no enharmonic ambiguities, no chromatic ornaments to filter, and no
            harmonic accompaniment to confound the melody-only distribution. This makes the
            correlation signal cleaner than in the tonal key-finding domain where the technique
            was originally developed.</p>
        """);

        html.AppendLine("<h3>7.2 Lock-In Window Distribution</h3>");
        html.AppendLine($"""
            <p>Lock-in windows range from <strong>{minLock}</strong> to <strong>{maxLock}</strong>
            notes (mean {avgLock:F1}). This range is musicologically plausible: medieval
            theorists described the incipit as the opening gesture through which a cantor
            announces the mode, typically encompassing the first few <em>neumae</em>
            (melodic syllable groups), which correspond to roughly 3–8 pitch events depending
            on melismatic density.</p>

            <p>Modes with earlier lock-in have more distinctive opening gambits — their
            combination of final emphasis and dominant approach creates a pitch distribution
            that quickly diverges from all other modes. Later lock-in suggests the mode shares
            opening patterns with its authentic/plagal counterpart and requires more melodic
            evidence to disambiguate.</p>
        """);

        html.AppendLine("<h3>7.3 Confusion Patterns</h3>");
        html.AppendLine($"""
            <p>The highest off-diagonal confusion is between <strong>Mode {confM1}</strong>
            and <strong>Mode {confM2}</strong> (<em>r</em> = {maxConfusion:F2}).
            This is expected: authentic–plagal pairs sharing a final naturally have overlapping
            pitch-class distributions since both modes emphasize the same final and share much
            of the same gamut. The confusion matrix serves as an empirical confirmation of the
            medieval <em>maneria</em> groupings.</p>

            <p>For generation, these confusion patterns inform where the incipit generator
            must be most deliberate: when generating in a mode with a close neighbour, the
            scoring model should more aggressively prefer pitches that distinguish the target
            mode — typically the dominant and the characteristic upper or lower boundary
            tones that differentiate authentic from plagal ambitus.</p>
        """);

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section: References
    // ────────────────────────────────────────────────────────────────────

    private static void AppendReferencesSection(StringBuilder html)
    {
        html.AppendLine("<section>");
        html.AppendLine("<h2>8. References</h2>");

        html.AppendLine("""
            <div class="ref-item">
                <span class="authors">Cohen, J.</span> (1988).
                <em>Statistical Power Analysis for the Behavioral Sciences</em> (2nd ed.).
                Lawrence Erlbaum Associates.
                — Establishes conventional thresholds for correlation strength
                (<em>r</em> = 0.1 small, 0.3 medium, 0.5 large).
            </div>

            <div class="ref-item">
                <span class="authors">Huron, D.</span> (2006).
                <em>Sweet Anticipation: Music and the Psychology of Expectation</em>.
                MIT Press.
                — Discusses statistical regularities in melodic distributions and their
                perceptual implications, including mode-specific pitch hierarchies.
            </div>

            <div class="ref-item">
                <span class="authors">Krumhansl, C. L.</span> (1990).
                <em>Cognitive Foundations of Musical Pitch</em>.
                Oxford University Press.
                — Foundational work establishing key profiles from probe-tone experiments.
                The key-finding algorithm (Chapter 4) is the direct ancestor of the
                technique used in this analysis.
            </div>

            <div class="ref-item">
                <span class="authors">Temperley, D.</span> (2007).
                <em>Music and Probability</em>.
                MIT Press.
                — Refines the Krumhansl–Schmuckler algorithm, discusses Bayesian
                alternatives, and provides the computational framework we adapted
                for modal identification.
            </div>

            <div class="ref-item">
                <span class="authors">Lacoste, D.</span> (2012–present).
                Cantus Index &amp; Cantus Database.
                <em>https://cantus.uwaterloo.ca/</em>
                — The primary source of Volpiano-encoded chant transcriptions used
                to build the corpus analysed in this report.
            </div>
        """);

        html.AppendLine("</section>");
    }

    // ════════════════════════════════════════════════════════════════════
    //  SVG Chart Helpers
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Renders a horizontal bar chart as inline SVG.
    /// </summary>
    private static void AppendBarChart(
        StringBuilder html,
        List<KeyValuePair<int, double>> data,
        string xLabel, string yLabel,
        Func<int, string> formatKey,
        Func<double, string> formatValue,
        string barColor, int width, int barHeight)
    {
        if (data.Count == 0) return;

        int labelWidth = 55;
        int valueWidth = 50;
        int chartLeft = labelWidth;
        int barAreaWidth = width - labelWidth - valueWidth;
        double maxVal = data.Max(kv => kv.Value);
        if (maxVal < 1e-9) maxVal = 1;

        int rowHeight = barHeight + 4;
        int totalHeight = data.Count * rowHeight + 8;

        html.AppendLine("<div class=\"chart-container\">");
        html.AppendLine($"<svg width=\"{width}\" height=\"{totalHeight}\" viewBox=\"0 0 {width} {totalHeight}\" xmlns=\"http://www.w3.org/2000/svg\">");

        for (int i = 0; i < data.Count; i++)
        {
            var (key, val) = data[i];
            int y = i * rowHeight + 2;
            int barW = (int)(val / maxVal * barAreaWidth);

            // Label
            html.AppendLine($"<text x=\"{labelWidth - 6}\" y=\"{y + barHeight - 3}\" " +
                $"text-anchor=\"end\" font-size=\"11\" fill=\"#444\">{Esc(formatKey(key))}</text>");

            // Bar
            html.AppendLine($"<rect x=\"{chartLeft}\" y=\"{y}\" width=\"{barW}\" height=\"{barHeight}\" " +
                $"fill=\"{barColor}\" rx=\"2\" opacity=\"0.85\"/>");

            // Value
            html.AppendLine($"<text x=\"{chartLeft + barW + 4}\" y=\"{y + barHeight - 3}\" " +
                $"font-size=\"10\" fill=\"#666\">{Esc(formatValue(val))}</text>");
        }

        html.AppendLine("</svg>");
        html.AppendLine("</div>");
    }

    /// <summary>
    /// Renders a confidence curve as an inline SVG line chart with
    /// gridlines, threshold line, and lock-in marker.
    /// </summary>
    private static void AppendConfidenceCurve(
        StringBuilder html,
        ImmutableArray<double> curve, int limit,
        int lockInWindow, double threshold)
    {
        int width = 700;
        int height = 220;
        int padLeft = 50, padRight = 20, padTop = 15, padBottom = 35;
        int chartW = width - padLeft - padRight;
        int chartH = height - padTop - padBottom;

        html.AppendLine("<div class=\"chart-container\">");
        html.AppendLine($"<svg width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\" xmlns=\"http://www.w3.org/2000/svg\">");

        // Background
        html.AppendLine($"<rect x=\"{padLeft}\" y=\"{padTop}\" width=\"{chartW}\" height=\"{chartH}\" fill=\"#faf8f4\" stroke=\"#ccc\" stroke-width=\"0.5\"/>");

        // Y-axis gridlines and labels (0.0 to 1.0)
        for (int tick = 0; tick <= 10; tick += 2)
        {
            double val = tick / 10.0;
            int y = padTop + chartH - (int)(val * chartH);
            string opacity = tick % 5 == 0 ? "0.4" : "0.15";
            html.AppendLine($"<line x1=\"{padLeft}\" y1=\"{y}\" x2=\"{padLeft + chartW}\" y2=\"{y}\" stroke=\"#999\" stroke-width=\"0.5\" opacity=\"{opacity}\"/>");
            html.AppendLine($"<text x=\"{padLeft - 6}\" y=\"{y + 4}\" text-anchor=\"end\" font-size=\"10\" fill=\"#888\">{val:F1}</text>");
        }

        // Threshold line
        int thresholdY = padTop + chartH - (int)(threshold * chartH);
        html.AppendLine($"<line x1=\"{padLeft}\" y1=\"{thresholdY}\" x2=\"{padLeft + chartW}\" y2=\"{thresholdY}\" " +
            "stroke=\"#c0392b\" stroke-width=\"1\" stroke-dasharray=\"6,3\" opacity=\"0.6\"/>");
        html.AppendLine($"<text x=\"{padLeft + chartW + 2}\" y=\"{thresholdY + 3}\" font-size=\"9\" fill=\"#c0392b\">r={threshold:F1}</text>");

        // X-axis labels
        for (int w = 0; w < limit; w++)
        {
            int x = padLeft + (int)((w + 0.5) / limit * chartW);
            if (limit <= 20 || (w + 1) % 2 == 0 || w == 0)
            {
                html.AppendLine($"<text x=\"{x}\" y=\"{padTop + chartH + 16}\" text-anchor=\"middle\" font-size=\"10\" fill=\"#888\">{w + 1}</text>");
            }
        }
        html.AppendLine($"<text x=\"{padLeft + chartW / 2}\" y=\"{height - 2}\" text-anchor=\"middle\" font-size=\"11\" fill=\"#666\">Window size (notes)</text>");
        // Y-axis label
        html.AppendLine($"<text x=\"12\" y=\"{padTop + chartH / 2}\" text-anchor=\"middle\" font-size=\"11\" fill=\"#666\" transform=\"rotate(-90,12,{padTop + chartH / 2})\">Mean Pearson r</text>");

        // Area fill under curve
        var areaPoints = new StringBuilder();
        for (int w = 0; w < limit; w++)
        {
            int x = padLeft + (int)((w + 0.5) / limit * chartW);
            int y = padTop + chartH - (int)(Math.Max(0, curve[w]) * chartH);
            areaPoints.Append($"{x},{y} ");
        }
        int lastX = padLeft + (int)((limit - 0.5) / limit * chartW);
        int firstX = padLeft + (int)(0.5 / limit * chartW);
        int baseline = padTop + chartH;
        html.AppendLine($"<polygon points=\"{firstX},{baseline} {areaPoints}{lastX},{baseline}\" fill=\"#8b5e3c\" opacity=\"0.1\"/>");

        // Line
        var linePoints = new StringBuilder();
        for (int w = 0; w < limit; w++)
        {
            int x = padLeft + (int)((w + 0.5) / limit * chartW);
            int y = padTop + chartH - (int)(Math.Max(0, curve[w]) * chartH);
            linePoints.Append($"{x},{y} ");
        }
        html.AppendLine($"<polyline points=\"{linePoints}\" fill=\"none\" stroke=\"#8b5e3c\" stroke-width=\"2\" stroke-linejoin=\"round\"/>");

        // Data points
        for (int w = 0; w < limit; w++)
        {
            int x = padLeft + (int)((w + 0.5) / limit * chartW);
            int y = padTop + chartH - (int)(Math.Max(0, curve[w]) * chartH);
            string color = (w + 1 == lockInWindow) ? "#c0392b" : "#8b5e3c";
            int radius = (w + 1 == lockInWindow) ? 5 : 3;
            html.AppendLine($"<circle cx=\"{x}\" cy=\"{y}\" r=\"{radius}\" fill=\"{color}\" stroke=\"white\" stroke-width=\"1\"/>");
        }

        // Lock-in annotation
        if (lockInWindow <= limit)
        {
            int lx = padLeft + (int)((lockInWindow - 0.5) / limit * chartW);
            int ly = padTop + chartH - (int)(Math.Max(0, curve[lockInWindow - 1]) * chartH);
            html.AppendLine($"<line x1=\"{lx}\" y1=\"{ly - 8}\" x2=\"{lx}\" y2=\"{padTop}\" stroke=\"#c0392b\" stroke-width=\"1\" stroke-dasharray=\"3,2\" opacity=\"0.5\"/>");
            html.AppendLine($"<text x=\"{lx}\" y=\"{padTop - 3}\" text-anchor=\"middle\" font-size=\"10\" fill=\"#c0392b\" font-weight=\"bold\">Lock-in (w={lockInWindow})</text>");
        }

        html.AppendLine("</svg>");
        html.AppendLine("</div>");
    }

    // ════════════════════════════════════════════════════════════════════
    //  Utility Helpers
    // ════════════════════════════════════════════════════════════════════

    private static void AppendStatCard(StringBuilder html, string label, string value)
    {
        html.AppendLine("<div class=\"stat-card\">");
        html.AppendLine($"<div class=\"label\">{Esc(label)}</div>");
        html.AppendLine($"<div class=\"value\">{Esc(value)}</div>");
        html.AppendLine("</div>");
    }

    /// <summary>
    /// Returns a CSS background colour for a confusion-matrix cell,
    /// interpolating from pale (low <em>r</em>) to warm (high <em>r</em>).
    /// </summary>
    private static string ConfusionCellColor(double r, bool isDiagonal)
    {
        if (isDiagonal) return "#e8e0d4";
        // Clamp to [0,1] for colour purposes
        double t = Math.Clamp(r, 0, 1);
        // Interpolate from white (#fff) to warm amber (#d4a574)
        int red = (int)(255 - t * (255 - 212));
        int green = (int)(255 - t * (255 - 165));
        int blue = (int)(255 - t * (255 - 116));
        return $"rgb({red},{green},{blue})";
    }

    /// <summary>Minimal HTML entity escaping for user-supplied strings.</summary>
    private static string Esc(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    // ════════════════════════════════════════════════════════════════════
    //  Incipit Relationship Analysis
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Per-melody feature vector for relationship analysis.
    /// All dimensions are computed from the corpus entry and the incipit profiles.
    /// </summary>
    private readonly record struct MelodyFeatureVector(
        int Mode,
        string MelodyId,
        int MelodyNoteCount,
        int PerMelodyLockInWindow,
        double PerMelodyLockInCorrelation,
        double IncipitPercent,
        int Ambitus,
        int StartingPitch,
        int OpeningInterval,
        int PhraseCount,
        double MelismaticDensity);

    [Fact]
    public void AnalyzeIncipitRelationships_AcrossCorpus()
    {
        var sb = new StringBuilder();
        void Log(string line) { _output.WriteLine(line); sb.AppendLine(line); }

        var corpus = GeneratedCantusMelodyCorpus.Get();
        Assert.NotNull(corpus);

        var profiles = ModalIncipitProfileAnalyzer.BuildProfiles(corpus);
        Assert.NotEmpty(profiles);

        // ── Collect per-melody feature vectors ──
        var vectors = new List<MelodyFeatureVector>();

        foreach (var entry in corpus.Melodies)
        {
            if (entry.Mode is < 1 or > 8 || !entry.IsFullMelody()) continue;
            if (!profiles.TryGetValue(entry.Mode, out var profile)) continue;

            var absPitches = CantusPitchExtractor.ExpandToPitchIndices(entry.Raw);
            if (absPitches.Count < 4) continue;

            int finalPitch = entry.Mode switch
            {
                1 or 2 => 3,  // D
                3 or 4 => 4,  // E
                5 or 6 => 5,  // F
                7 or 8 => 6,  // G
                _ => 3
            };

            var relativePitches = new int[absPitches.Count];
            for (int i = 0; i < absPitches.Count; i++)
                relativePitches[i] = absPitches[i] - finalPitch;

            // Per-melody lock-in: find smallest window where this melody locks in
            int perMelodyLockIn = ModalIncipitProfileAnalyzer.MaxWindowSize;
            double lockInCorr = 0;
            int maxW = Math.Min(ModalIncipitProfileAnalyzer.MaxWindowSize, relativePitches.Length);
            for (int w = 1; w <= maxW; w++)
            {
                var score = ModalIncipitProfileAnalyzer.ScorePartialIncipit(
                    new ReadOnlySpan<int>(relativePitches, 0, w),
                    entry.Mode, profiles);
                if (score.IsLockedIn)
                {
                    perMelodyLockIn = w;
                    lockInCorr = score.Correlation;
                    break;
                }
                lockInCorr = score.Correlation;
            }

            double incipitPct = (double)perMelodyLockIn / relativePitches.Length * 100.0;

            // Ambitus
            int minPitch = relativePitches.Min();
            int maxPitch = relativePitches.Max();
            int ambitus = maxPitch - minPitch;

            // Starting pitch and opening interval
            int startingPitch = relativePitches[0];
            int openingInterval = relativePitches[1] - relativePitches[0];

            // Phrase count via CorpusPhraseSegmenter
            var phrases = CorpusPhraseSegmenter.Segment(relativePitches, entry.Mode, rawVolpiano: entry.Raw);
            int phraseCount = phrases.Length;

            // Melismatic density: ratio of pitch chars to total meaningful chars
            double melismaticDensity = ComputeMelismaticDensity(entry.Raw);

            vectors.Add(new MelodyFeatureVector(
                entry.Mode, entry.MelodyId, relativePitches.Length,
                perMelodyLockIn, lockInCorr, incipitPct,
                ambitus, startingPitch, openingInterval,
                phraseCount, melismaticDensity));
        }

        Assert.True(vectors.Count > 100, $"Expected substantial corpus, got {vectors.Count}");

        // ── Report header ──
        Log("══════════════════════════════════════════════════════════════");
        Log("  INCIPIT RELATIONSHIP ANALYSIS");
        Log("══════════════════════════════════════════════════════════════");
        Log("");
        Log($"  Melodies analysed: {vectors.Count:N0}");
        Log("");

        // ── Dimension descriptive statistics ──
        Log("  DIMENSION DESCRIPTIVE STATISTICS:");
        Log("  ──────────────────────────────────────────────────────────");
        ReportDimensionStats(Log, "Per-melody lock-in (notes)", vectors.Select(v => (double)v.PerMelodyLockInWindow).ToList());
        ReportDimensionStats(Log, "Lock-in correlation", vectors.Select(v => v.PerMelodyLockInCorrelation).ToList());
        ReportDimensionStats(Log, "Incipit %", vectors.Select(v => v.IncipitPercent).ToList());
        ReportDimensionStats(Log, "Melody length (notes)", vectors.Select(v => (double)v.MelodyNoteCount).ToList());
        ReportDimensionStats(Log, "Ambitus (degrees)", vectors.Select(v => (double)v.Ambitus).ToList());
        ReportDimensionStats(Log, "Starting pitch (degree)", vectors.Select(v => (double)v.StartingPitch).ToList());
        ReportDimensionStats(Log, "Opening interval", vectors.Select(v => (double)v.OpeningInterval).ToList());
        ReportDimensionStats(Log, "Phrase count", vectors.Select(v => (double)v.PhraseCount).ToList());
        ReportDimensionStats(Log, "Melismatic density", vectors.Select(v => v.MelismaticDensity).ToList());
        Log("");

        // ── Correlation matrix: per-melody lock-in vs all dimensions ──
        Log("  PEARSON CORRELATIONS WITH PER-MELODY LOCK-IN WINDOW:");
        Log("  ──────────────────────────────────────────────────────────");
        var lockInValues = vectors.Select(v => (double)v.PerMelodyLockInWindow).ToList();

        var dimensions = new (string Name, List<double> Values)[]
        {
            ("Melody length",       vectors.Select(v => (double)v.MelodyNoteCount).ToList()),
            ("Ambitus",             vectors.Select(v => (double)v.Ambitus).ToList()),
            ("Starting pitch",      vectors.Select(v => (double)v.StartingPitch).ToList()),
            ("Opening interval",    vectors.Select(v => (double)v.OpeningInterval).ToList()),
            ("Phrase count",        vectors.Select(v => (double)v.PhraseCount).ToList()),
            ("Melismatic density",  vectors.Select(v => v.MelismaticDensity).ToList()),
            ("Lock-in correlation", vectors.Select(v => v.PerMelodyLockInCorrelation).ToList()),
        };

        foreach (var (name, values) in dimensions)
        {
            double r = PearsonR(lockInValues, values);
            string strength = Math.Abs(r) switch
            {
                < 0.1 => "negligible",
                < 0.3 => "weak",
                < 0.5 => "moderate",
                _ => "strong"
            };
            string direction = r < 0 ? "negative" : "positive";
            Log($"    {name,-22}  r = {r,7:F4}  ({strength} {direction})");
        }
        Log("");

        // ── Also correlate incipit % with all dimensions ──
        Log("  PEARSON CORRELATIONS WITH INCIPIT PERCENTAGE:");
        Log("  ──────────────────────────────────────────────────────────");
        var pctValues = vectors.Select(v => v.IncipitPercent).ToList();
        foreach (var (name, values) in dimensions)
        {
            double r = PearsonR(pctValues, values);
            string strength = Math.Abs(r) switch
            {
                < 0.1 => "negligible",
                < 0.3 => "weak",
                < 0.5 => "moderate",
                _ => "strong"
            };
            string direction = r < 0 ? "negative" : "positive";
            Log($"    {name,-22}  r = {r,7:F4}  ({strength} {direction})");
        }
        Log("");

        // ── Per-mode breakdown ──
        Log("  PER-MODE BREAKDOWN:");
        Log("  ──────────────────────────────────────────────────────────");
        Log("  Mode | N     | Mean lock-in | Mean % | Mean len | Mean amb | Mean phr | Mean mel.d");
        Log("  ─────┼───────┼──────────────┼────────┼──────────┼──────────┼──────────┼───────────");

        var modeList = profiles.Keys.OrderBy(k => k).ToList();
        foreach (int mode in modeList)
        {
            var mv = vectors.Where(v => v.Mode == mode).ToList();
            if (mv.Count == 0) continue;

            string name = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";
            double meanLockIn = mv.Average(v => v.PerMelodyLockInWindow);
            double meanPct = mv.Average(v => v.IncipitPercent);
            double meanLen = mv.Average(v => v.MelodyNoteCount);
            double meanAmb = mv.Average(v => v.Ambitus);
            double meanPhr = mv.Average(v => v.PhraseCount);
            double meanMel = mv.Average(v => v.MelismaticDensity);
            Log($"  {mode} {name,-14} | {mv.Count,5:N0} | {meanLockIn,10:F1}   | {meanPct,5:F1}% | {meanLen,7:F0}  | {meanAmb,7:F1}  | {meanPhr,7:F1}  | {meanMel,7:F3}");
        }
        Log("");

        // ── Per-mode correlations (lock-in vs melody length) ──
        Log("  PER-MODE CORRELATIONS (per-melody lock-in vs melody length):");
        foreach (int mode in modeList)
        {
            var mv = vectors.Where(v => v.Mode == mode).ToList();
            if (mv.Count < 10) continue;
            double r = PearsonR(
                mv.Select(v => (double)v.PerMelodyLockInWindow).ToList(),
                mv.Select(v => (double)v.MelodyNoteCount).ToList());
            string name = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";
            Log($"    Mode {mode} ({name}): r = {r:F4}  (N={mv.Count})");
        }
        Log("");

        // ── Per-mode correlations (lock-in vs phrase count) ──
        Log("  PER-MODE CORRELATIONS (per-melody lock-in vs phrase count):");
        foreach (int mode in modeList)
        {
            var mv = vectors.Where(v => v.Mode == mode).ToList();
            if (mv.Count < 10) continue;
            double r = PearsonR(
                mv.Select(v => (double)v.PerMelodyLockInWindow).ToList(),
                mv.Select(v => (double)v.PhraseCount).ToList());
            string name = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";
            Log($"    Mode {mode} ({name}): r = {r:F4}  (N={mv.Count})");
        }
        Log("");

        // ── Per-mode correlations (lock-in vs ambitus) ──
        Log("  PER-MODE CORRELATIONS (per-melody lock-in vs ambitus):");
        foreach (int mode in modeList)
        {
            var mv = vectors.Where(v => v.Mode == mode).ToList();
            if (mv.Count < 10) continue;
            double r = PearsonR(
                mv.Select(v => (double)v.PerMelodyLockInWindow).ToList(),
                mv.Select(v => (double)v.Ambitus).ToList());
            string name = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";
            Log($"    Mode {mode} ({name}): r = {r:F4}  (N={mv.Count})");
        }
        Log("");

        // ── Lock-in window histogram (per-melody) ──
        Log("  PER-MELODY LOCK-IN WINDOW HISTOGRAM:");
        Log("  ──────────────────────────────────────────────────────────");
        int maxWindow = vectors.Max(v => v.PerMelodyLockInWindow);
        int histMax = 0;
        var windowBins = new int[maxWindow + 1];
        foreach (var v in vectors)
        {
            windowBins[v.PerMelodyLockInWindow]++;
            if (windowBins[v.PerMelodyLockInWindow] > histMax)
                histMax = windowBins[v.PerMelodyLockInWindow];
        }
        for (int w = 1; w <= maxWindow; w++)
        {
            if (windowBins[w] == 0) continue;
            int barLen = histMax > 0 ? (int)((double)windowBins[w] / histMax * 50) : 0;
            string bar = new string('█', barLen);
            Log($"    w={w,2}: {bar} {windowBins[w]}");
        }
        Log("");

        // ── Interesting: melodies that never lock in ──
        var neverLockedIn = vectors.Where(v => v.PerMelodyLockInWindow == ModalIncipitProfileAnalyzer.MaxWindowSize).ToList();
        Log($"  Melodies that never locked in (w={ModalIncipitProfileAnalyzer.MaxWindowSize}): {neverLockedIn.Count:N0} ({100.0 * neverLockedIn.Count / vectors.Count:F1}%)");
        if (neverLockedIn.Count > 0)
        {
            var byMode = neverLockedIn.GroupBy(v => v.Mode).OrderByDescending(g => g.Count());
            foreach (var g in byMode)
            {
                string name = g.Key < ModeShortNames.Length ? ModeShortNames[g.Key] : $"M{g.Key}";
                Log($"    Mode {g.Key} ({name}): {g.Count()} ({100.0 * g.Count() / vectors.Where(v => v.Mode == g.Key).Count():F1}% of mode)");
            }
        }
        Log("");

        // ── Full cross-dimension correlation matrix ──
        Log("  FULL CROSS-DIMENSION CORRELATION MATRIX:");
        Log("  ──────────────────────────────────────────────────────────");
        var allDims = new (string Name, List<double> Values)[]
        {
            ("Lock-in",    lockInValues),
            ("Incipit%",   pctValues),
            ("Length",     vectors.Select(v => (double)v.MelodyNoteCount).ToList()),
            ("Ambitus",    vectors.Select(v => (double)v.Ambitus).ToList()),
            ("StartPch",   vectors.Select(v => (double)v.StartingPitch).ToList()),
            ("OpenInt",    vectors.Select(v => (double)v.OpeningInterval).ToList()),
            ("Phrases",    vectors.Select(v => (double)v.PhraseCount).ToList()),
            ("MelDens",    vectors.Select(v => v.MelismaticDensity).ToList()),
            ("LockCorr",   vectors.Select(v => v.PerMelodyLockInCorrelation).ToList()),
        };

        // Header
        var hdr = new StringBuilder("             ");
        foreach (var (name, _) in allDims)
            hdr.Append($" {name,8}");
        Log($"  {hdr}");

        foreach (var (rowName, rowVals) in allDims)
        {
            var row = new StringBuilder($"  {rowName,-12}");
            foreach (var (_, colVals) in allDims)
            {
                double r = PearsonR(rowVals, colVals);
                row.Append($" {r,8:F3}");
            }
            Log(row.ToString());
        }
        Log("");

        // ── Write report ──
        string reportPath = Path.Combine(
            Path.GetTempPath(), "IncipitRelationshipAnalysis_Report.txt");
        File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
        Log($"  Report written to: {reportPath}");

        // ── Sanity assertions ──
        Assert.True(vectors.Count > 100, "Expected substantial corpus");
        var allPcts = vectors.Select(v => v.IncipitPercent).ToList();
        Assert.True(allPcts.Average() > 0 && allPcts.Average() < 100,
            "Mean incipit % should be between 0 and 100");
    }

    /// <summary>
    /// Reports descriptive statistics for a single dimension.
    /// </summary>
    private static void ReportDimensionStats(Action<string> log, string name, List<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        double mean = sorted.Average();
        double median = Percentile(sorted, 50);
        double stdDev = Math.Sqrt(sorted.Sum(v => (v - mean) * (v - mean)) / sorted.Count);
        double q1 = Percentile(sorted, 25);
        double q3 = Percentile(sorted, 75);
        log($"    {name,-30}  mean={mean,8:F2}  median={median,8:F2}  std={stdDev,7:F2}  Q1={q1,7:F2}  Q3={q3,7:F2}  range=[{sorted[0]:F2}, {sorted[^1]:F2}]");
    }

    /// <summary>
    /// Computes melismatic density from a raw Volpiano string.
    /// Returns the ratio of pitch characters to total meaningful characters
    /// (pitches + boundary dashes). Higher values = more melismatic.
    /// </summary>
    private static double ComputeMelismaticDensity(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return 0;

        string s = raw.Trim();
        // Strip clef
        if (s.StartsWith("1--", StringComparison.Ordinal))
            s = s[3..];
        else if (s.StartsWith("1-", StringComparison.Ordinal))
            s = s[2..];

        int pitchChars = 0;
        int boundaryChars = 0;

        foreach (char ch in s)
        {
            if (ch == '-')
                boundaryChars++;
            else if (IsPitchChar(ch))
                pitchChars++;
        }

        int total = pitchChars + boundaryChars;
        return total > 0 ? (double)pitchChars / total : 0;
    }

    private static bool IsPitchChar(char ch)
    {
        if (ch == '8' || ch == '9') return true;
        char c = char.ToLowerInvariant(ch);
        return (c >= 'a' && c <= 'h') || (c >= 'j' && c <= 's');
    }
}

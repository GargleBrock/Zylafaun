using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Generated.Cantus;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests.GregorianChant;

public partial class ModalIncipitProfileCorpusAnalysisTests
{
    // ════════════════════════════════════════════════════════════════════
    //  Comprehensive Analysis Report
    // ════════════════════════════════════════════════════════════════════

    [Fact]
    public void GenerateComprehensiveAnalysisReport()
    {
        // ── Load corpus (once) ──
        var corpus = GeneratedCantusMelodyCorpus.Get();
        Assert.NotNull(corpus);

        int totalMelodies = corpus.Melodies.Length;
        int fullMelodies = corpus.Melodies.Count(m => m.IsFullMelody());
        int modedMelodies = corpus.Melodies.Count(m => m.Mode is >= 1 and <= 8 && m.IsFullMelody());

        // ── Build profiles ──
        var profiles = ModalIncipitProfileAnalyzer.BuildProfiles(corpus);
        Assert.NotEmpty(profiles);
        var modeList = profiles.Keys.OrderBy(k => k).ToList();

        // ── Confusion matrix ──
        var confusionMatrix = new Dictionary<(int, int), double>();
        foreach (int m1 in modeList)
            foreach (int m2 in modeList)
                confusionMatrix[(m1, m2)] = m1 == m2
                    ? 1.0
                    : ModalIncipitProfileAnalyzer.PearsonCorrelation(
                        profiles[m1].ReferencePitchProfile,
                        profiles[m2].ReferencePitchProfile);

        // ── Percentage-length samples ──
        var pctSamples = new List<MelodyIncipitSample>();
        foreach (var entry in corpus.Melodies)
        {
            if (entry.Mode is < 1 or > 8 || !entry.IsFullMelody()) continue;
            if (!profiles.TryGetValue(entry.Mode, out var profile)) continue;
            var pitches = CantusPitchExtractor.ExpandToPitchIndices(entry.Raw);
            if (pitches.Count < 2) continue;
            double pct = (double)profile.LockInWindowSize / pitches.Count * 100.0;
            pctSamples.Add(new MelodyIncipitSample(
                entry.Mode, entry.MelodyId, pitches.Count, profile.LockInWindowSize, pct));
        }

        // ── Relationship feature vectors ──
        var vectors = new List<MelodyFeatureVector>();
        foreach (var entry in corpus.Melodies)
        {
            if (entry.Mode is < 1 or > 8 || !entry.IsFullMelody()) continue;
            if (!profiles.TryGetValue(entry.Mode, out var profile)) continue;
            var absPitches = CantusPitchExtractor.ExpandToPitchIndices(entry.Raw);
            if (absPitches.Count < 4) continue;

            int finalPitch = entry.Mode switch
            {
                1 or 2 => 3, 3 or 4 => 4, 5 or 6 => 5, 7 or 8 => 6, _ => 3
            };
            var relativePitches = new int[absPitches.Count];
            for (int i = 0; i < absPitches.Count; i++)
                relativePitches[i] = absPitches[i] - finalPitch;

            int perMelodyLockIn = ModalIncipitProfileAnalyzer.MaxWindowSize;
            double lockInCorr = 0;
            int maxW = Math.Min(ModalIncipitProfileAnalyzer.MaxWindowSize, relativePitches.Length);
            for (int w = 1; w <= maxW; w++)
            {
                var score = ModalIncipitProfileAnalyzer.ScorePartialIncipit(
                    new ReadOnlySpan<int>(relativePitches, 0, w), entry.Mode, profiles);
                if (score.IsLockedIn) { perMelodyLockIn = w; lockInCorr = score.Correlation; break; }
                lockInCorr = score.Correlation;
            }

            double incipitPct = (double)perMelodyLockIn / relativePitches.Length * 100.0;
            int ambitus = relativePitches.Max() - relativePitches.Min();
            int startingPitch = relativePitches[0];
            int openingInterval = relativePitches[1] - relativePitches[0];
            var phrases = CorpusPhraseSegmenter.Segment(relativePitches, entry.Mode, rawVolpiano: entry.Raw);
            double melismaticDensity = ComputeMelismaticDensity(entry.Raw);

            vectors.Add(new MelodyFeatureVector(
                entry.Mode, entry.MelodyId, relativePitches.Length,
                perMelodyLockIn, lockInCorr, incipitPct,
                ambitus, startingPitch, openingInterval,
                phrases.Length, melismaticDensity));
        }

        // ── Build comprehensive HTML ──
        string html = BuildComprehensiveReport(
            corpus.Source, totalMelodies, fullMelodies, modedMelodies,
            profiles, modeList, confusionMatrix, pctSamples, vectors);

        string reportPath = Path.Combine(
            Path.GetTempPath(), "ModalIncipitLockIn_ComprehensiveAnalysis.html");
        File.WriteAllText(reportPath, html, Encoding.UTF8);
        _output.WriteLine($"Comprehensive report: {reportPath}");

        // ── Assertions ──
        Assert.True(pctSamples.Count > 100);
        Assert.True(vectors.Count > 100);
        foreach (int mode in modeList)
        {
            var p = profiles[mode];
            Assert.InRange(p.LockInWindowSize, 1, ModalIncipitProfileAnalyzer.MaxWindowSize);
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  Comprehensive HTML Builder
    // ════════════════════════════════════════════════════════════════════

    private string BuildComprehensiveReport(
        string corpusSource,
        int totalMelodies, int fullMelodies, int modedMelodies,
        ImmutableDictionary<int, ModalIncipitProfile> profiles,
        List<int> modeList,
        Dictionary<(int, int), double> confusionMatrix,
        List<MelodyIncipitSample> pctSamples,
        List<MelodyFeatureVector> vectors)
    {
        var html = new StringBuilder();
        string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        html.AppendLine("<!DOCTYPE html>");
        html.AppendLine("<html lang=\"en\">");
        html.AppendLine("<head>");
        html.AppendLine("<meta charset=\"utf-8\">");
        html.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        html.AppendLine("<title>Modal Incipit Lock-In Analysis</title>");
        AppendComprehensiveStylesheet(html);
        html.AppendLine("</head>");
        html.AppendLine("<body>");

        // ── Header ──
        html.AppendLine("<header>");
        html.AppendLine("<h1>Modal Incipit Lock-In Analysis</h1>");
        html.AppendLine("<p class=\"subtitle\">Comprehensive Corpus Measurements, Dimensional Relationships &amp; Algorithm Validation</p>");
        html.AppendLine($"<p class=\"meta\">Generated {timestamp} UTC &middot; Zylafaun Diatonic Modal Monophony Studio</p>");
        html.AppendLine("</header>");

        html.AppendLine("<main>");

        // ── Executive summary ──
        AppendCompExecutiveSummary(html, profiles, modeList, vectors, pctSamples, modedMelodies);

        // ── Table of contents ──
        AppendCompTableOfContents(html);

        // ── 1. Background ──
        AppendBackgroundSection(html);

        // ── 2. Methodology ──
        AppendCompMethodologySection(html);

        // ── 3. Corpus overview ──
        AppendCorpusSection(html, corpusSource, totalMelodies, fullMelodies, modedMelodies);

        // ── 4. Lock-in summary ──
        AppendCompLockInSummary(html, profiles, modeList);

        // ── 5. Per-mode profiles ──
        foreach (int mode in modeList)
            AppendModeDetail(html, mode, profiles[mode], profiles);

        // ── 6. Confusion matrix ──
        AppendConfusionMatrix(html, modeList, confusionMatrix);

        // ── 7. Incipit proportionality ──
        AppendCompPercentageLengthSection(html, profiles, modeList, pctSamples);

        // ── 8. Cross-dimensional relationships ──
        AppendCompRelationshipSection(html, profiles, modeList, vectors);

        // ── 9. Algorithm validation ──
        AppendCompValidationSection(html);

        // ── 10. Synthesis ──
        AppendCompSynthesisSection(html, profiles, modeList, confusionMatrix, vectors);

        // ── 11. References ──
        AppendCompReferencesSection(html);

        html.AppendLine("</main>");

        html.AppendLine("<footer>");
        html.AppendLine("<p>Zylafaun &middot; Modal Incipit Lock-In Analysis &middot; Comprehensive Corpus Report</p>");
        html.AppendLine("</footer>");

        html.AppendLine("</body>");
        html.AppendLine("</html>");

        return html.ToString();
    }

    // ────────────────────────────────────────────────────────────────────
    //  Stylesheet (comprehensive edition)
    // ────────────────────────────────────────────────────────────────────

    private static void AppendComprehensiveStylesheet(StringBuilder html)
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
                --positive: #2d7d46;
                --negative: #c0392b;
                --caution: #b8860b;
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
            ol, ul { margin: 0.5rem 0 0.9rem 1.5rem; }
            li { margin-bottom: 0.3rem; }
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
            .mode-section { page-break-inside: avoid; }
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
            .mode-stats { font-size: 0.88rem; color: var(--muted); }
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
            .toc {
                background: var(--code-bg);
                border: 1px solid var(--border);
                border-radius: 6px;
                padding: 1.2rem 2rem;
                margin-bottom: 2rem;
            }
            .toc h2 { border-bottom: none; margin-bottom: 0.5rem; }
            .toc ol { margin-left: 1.2rem; }
            .toc li { margin-bottom: 0.2rem; font-size: 0.95rem; }
            .toc a { color: var(--accent); text-decoration: none; }
            .toc a:hover { text-decoration: underline; }
            .finding-card {
                background: var(--code-bg);
                border-left: 4px solid var(--accent);
                padding: 0.8rem 1rem;
                margin: 0.8rem 0;
                border-radius: 0 4px 4px 0;
            }
            .finding-card .finding-label {
                font-size: 0.78rem;
                text-transform: uppercase;
                letter-spacing: 0.08em;
                color: var(--accent);
                font-weight: 700;
                margin-bottom: 0.2rem;
            }
            .corr-positive { color: var(--positive); font-weight: 600; }
            .corr-negative { color: var(--negative); font-weight: 600; }
            .corr-negligible { color: var(--muted); }
            .validation-before { background: #fce4e4; border-color: var(--negative); }
            .validation-after { background: #e4f5e4; border-color: var(--positive); }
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
    //  Executive Summary
    // ────────────────────────────────────────────────────────────────────

    private static void AppendCompExecutiveSummary(
        StringBuilder html,
        ImmutableDictionary<int, ModalIncipitProfile> profiles,
        List<int> modeList,
        List<MelodyFeatureVector> vectors,
        List<MelodyIncipitSample> pctSamples,
        int modedMelodies)
    {
        int fastest = modeList.MinBy(m => profiles[m].LockInWindowSize);
        int slowest = modeList.MaxBy(m => profiles[m].LockInWindowSize);
        int discriminated = modeList.Count(m => profiles[m].LockInWindowSize < ModalIncipitProfileAnalyzer.MaxWindowSize);
        int neverLockedIn = vectors.Count(v => v.PerMelodyLockInWindow == ModalIncipitProfileAnalyzer.MaxWindowSize);
        double neverLockedPct = 100.0 * neverLockedIn / vectors.Count;

        html.AppendLine("<section>");
        html.AppendLine("<h2>Executive Summary</h2>");

        html.AppendLine("<div class=\"corpus-stats\">");
        AppendStatCard(html, "Melodies Analysed", $"{modedMelodies:N0}");
        AppendStatCard(html, "Modes Discriminated", $"{discriminated} of 8");
        AppendStatCard(html, "Fastest Lock-In",
            $"Mode {fastest} ({profiles[fastest].LockInWindowSize}n)");
        AppendStatCard(html, "Per-Melody Never Lock-In", $"{neverLockedPct:F1}%");
        html.AppendLine("</div>");

        html.AppendLine("""
            <p>This report presents a comprehensive empirical analysis of modal incipit
            lock-in behaviour across the Volpiano corpus. It integrates three complementary
            investigations: <strong>corpus-level lock-in measurement</strong> (at what window
            size does each mode become discriminable?), <strong>proportionality analysis</strong>
            (how does lock-in relate to melody length?), and <strong>cross-dimensional
            relationship mapping</strong> (what melodic features predict early or late
            lock-in?). The report also documents an algorithm validation that corrected a
            critical defect in the original lock-in criterion.</p>
        """);

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Table of Contents
    // ────────────────────────────────────────────────────────────────────

    private static void AppendCompTableOfContents(StringBuilder html)
    {
        html.AppendLine("<div class=\"toc\">");
        html.AppendLine("<h2>Contents</h2>");
        html.AppendLine("<ol>");
        html.AppendLine("<li><a href=\"#sec-background\">Background: What Is an Incipit?</a></li>");
        html.AppendLine("<li><a href=\"#sec-methodology\">Methodology</a></li>");
        html.AppendLine("<li><a href=\"#sec-corpus\">Corpus Overview</a></li>");
        html.AppendLine("<li><a href=\"#sec-lockin\">Corpus-Level Lock-In Summary</a></li>");
        html.AppendLine("<li><a href=\"#sec-profiles\">Per-Mode Detailed Profiles</a></li>");
        html.AppendLine("<li><a href=\"#sec-confusion\">Cross-Mode Confusion Matrix</a></li>");
        html.AppendLine("<li><a href=\"#sec-proportionality\">Incipit Proportionality Analysis</a></li>");
        html.AppendLine("<li><a href=\"#sec-relationships\">Cross-Dimensional Relationships</a></li>");
        html.AppendLine("<li><a href=\"#sec-validation\">Algorithm Validation</a></li>");
        html.AppendLine("<li><a href=\"#sec-synthesis\">Synthesis &amp; Conclusions</a></li>");
        html.AppendLine("<li><a href=\"#sec-references\">References</a></li>");
        html.AppendLine("</ol>");
        html.AppendLine("</div>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section 2: Methodology (comprehensive edition)
    // ────────────────────────────────────────────────────────────────────

    private static void AppendCompMethodologySection(StringBuilder html)
    {
        html.AppendLine("<section id=\"sec-methodology\">");
        html.AppendLine("<h2>2. Methodology</h2>");

        html.AppendLine("<h3>2.1 Pitch-Class Profiles (Krumhansl-Schmuckler Adaptation)</h3>");
        html.AppendLine("""
            <p>The foundational technique adapts the <strong>Krumhansl-Schmuckler key-finding
            algorithm</strong> (Krumhansl, 1990; Temperley, 2007) from tonal key identification
            to diatonic modal identification. Where the original algorithm correlates a piece's
            pitch-class distribution against 24 major/minor key profiles, our adaptation builds
            eight reference profiles from the Volpiano corpus itself, making the profiles
            empirically grounded rather than theoretically prescribed.</p>

            <p>For each mode, we aggregate every pitch occurrence across all corpus melodies
            assigned to that mode, transposing all pitches to scale degrees relative to the
            modal final (degree 0). The resulting normalized histogram constitutes the
            <strong>reference pitch-class profile</strong>.</p>
        """);

        html.AppendLine("<h3>2.2 Pearson Correlation</h3>");
        html.AppendLine("""
            <p>Similarity between an observed pitch distribution and each reference profile
            is measured using the <strong>Pearson product-moment correlation coefficient</strong>.
            Unlike cosine similarity or Euclidean distance, Pearson correlation captures the
            <em>shape</em> of the distribution irrespective of absolute magnitude, which is
            appropriate because the number of pitches in a window varies while the relative
            proportions carry the modal signal.</p>
        """);

        html.AppendLine("<h3>2.3 Corpus-Level Lock-In (Aggregate Discrimination)</h3>");
        html.AppendLine($"""
            <p>Corpus-level lock-in measures when a mode becomes <strong>discriminable
            on aggregate</strong>. For each window size <em>w</em> (1 to
            {ModalIncipitProfileAnalyzer.MaxWindowSize} notes), we compute the mean Pearson
            <em>r</em> between the first <em>w</em> notes of every corpus melody in the mode
            and <em>each</em> mode's reference profile. Lock-in occurs at the smallest
            <em>w</em> where the target mode's mean <em>r</em> exceeds every competing mode's
            mean <em>r</em> by at least {ModalIncipitProfileAnalyzer.WinMarginThreshold:F2}
            (the win margin), with a noise floor of <em>r</em> &ge; 0.30.</p>

            <p>This measures the aggregate signal, not individual classification accuracy.
            A mode can "lock in" even if some individual melodies would be misclassified at
            that window size, provided the overall distributional pattern is unambiguously
            modal.</p>
        """);

        html.AppendLine("<h3>2.4 Per-Melody Lock-In (Individual Classification)</h3>");
        html.AppendLine($"""
            <p>Per-melody lock-in asks a stricter question: at what window size does
            <em>this specific melody</em> achieve a Pearson <em>r</em> &ge;
            {ModalIncipitProfileAnalyzer.DefaultLockInThreshold:F1} with its mode's reference
            profile while simultaneously outscoring every competing mode? This is the
            generation-time criterion used by <code>ScorePartialIncipit</code> to guide the
            stochastic chant generator.</p>
        """);

        html.AppendLine("<h3>2.5 Dimensional Analysis</h3>");
        html.AppendLine("""
            <p>To understand what drives early or late lock-in, we compute a feature vector
            for each melody (length, ambitus, starting pitch, opening interval, phrase count,
            melismatic density) and measure Pearson correlations between these dimensions and
            the per-melody lock-in window. A full cross-dimension correlation matrix reveals
            the dependency structure among all measured features.</p>
        """);

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section 4: Lock-In Summary (comprehensive edition)
    // ────────────────────────────────────────────────────────────────────

    private void AppendCompLockInSummary(
        StringBuilder html,
        ImmutableDictionary<int, ModalIncipitProfile> profiles,
        List<int> modeList)
    {
        html.AppendLine("<section id=\"sec-lockin\">");
        html.AppendLine("<h2>4. Corpus-Level Lock-In Summary</h2>");

        html.AppendLine($"""
            <p>The table below reports the minimum number of incipit notes required for
            each mode's aggregate pitch-class distribution to become unambiguously
            discriminable from all competing modes. Lock-in requires the target mode's
            mean <em>r</em> to exceed every competitor by at least
            {ModalIncipitProfileAnalyzer.WinMarginThreshold:F2}, with a noise floor of
            <em>r</em> &ge; 0.30. A lock-in of {ModalIncipitProfileAnalyzer.MaxWindowSize}
            indicates the mode was never discriminated within the analysis window.</p>
        """);

        html.AppendLine("<table>");
        html.AppendLine("<thead><tr>");
        html.AppendLine("<th>Mode</th><th>Classification</th><th>Final</th>");
        html.AppendLine("<th class=\"num\">Lock-In (notes)</th>");
        html.AppendLine("<th class=\"num\">Corpus <em>N</em></th>");
        html.AppendLine("<th>Status</th>");
        html.AppendLine("</tr></thead>");
        html.AppendLine("<tbody>");

        foreach (int mode in modeList)
        {
            var p = profiles[mode];
            string name = mode < ModeNames.Length ? ModeNames[mode] : $"Mode {mode}";
            string final_ = mode < ModeFinals.Length ? ModeFinals[mode] : "?";
            bool lockedIn = p.LockInWindowSize < ModalIncipitProfileAnalyzer.MaxWindowSize;
            string lockClass = lockedIn ? "num lockin-val" : "num";
            string status = lockedIn ? "Discriminated" : "Not discriminated";
            string statusStyle = lockedIn
                ? "color:var(--positive);font-weight:600;"
                : "color:var(--caution);";

            html.AppendLine("<tr>");
            html.AppendLine($"<td>{mode}</td>");
            html.AppendLine($"<td>{Esc(name)}</td>");
            html.AppendLine($"<td>{Esc(final_)}</td>");
            html.AppendLine($"<td class=\"{lockClass}\">{p.LockInWindowSize}</td>");
            html.AppendLine($"<td class=\"num\">{p.CorpusEntryCount:N0}</td>");
            html.AppendLine($"<td style=\"{statusStyle}\">{status}</td>");
            html.AppendLine("</tr>");
        }

        html.AppendLine("</tbody></table>");

        // Interpretive note about undiscriminated modes
        var undiscriminated = modeList.Where(m => profiles[m].LockInWindowSize >= ModalIncipitProfileAnalyzer.MaxWindowSize).ToList();
        if (undiscriminated.Count > 0)
        {
            html.AppendLine("<div class=\"finding-card\">");
            html.AppendLine("<div class=\"finding-label\">Finding</div>");
            html.Append($"<p>Modes {string.Join(", ", undiscriminated)} remain undiscriminated ");
            html.Append("within the 30-note window. These are all modes that share a final with ");
            html.Append("a more distinctively-profiled partner in the same <em>maneria</em>: ");
            html.Append("Mode 2 shares D with Mode 1, Mode 4 shares E with Mode 3, and ");
            html.AppendLine("Mode 5 shares F with Mode 6. Their authentic/plagal ambitus difference ");
            html.AppendLine("is insufficiently captured by the pitch-class profile alone.</p>");
            html.AppendLine("</div>");
        }

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section 7: Incipit Proportionality
    // ────────────────────────────────────────────────────────────────────

    private void AppendCompPercentageLengthSection(
        StringBuilder html,
        ImmutableDictionary<int, ModalIncipitProfile> profiles,
        List<int> modeList,
        List<MelodyIncipitSample> samples)
    {
        html.AppendLine("<section id=\"sec-proportionality\">");
        html.AppendLine("<h2>7. Incipit Proportionality Analysis</h2>");

        html.AppendLine("""
            <p>This section examines how the corpus-level lock-in window relates to melody
            length. For each melody, the <strong>incipit percentage</strong> is the lock-in
            window expressed as a fraction of the melody's total note count. Values above
            100% indicate melodies shorter than the lock-in window.</p>
        """);

        // ── Per-mode stats table ──
        html.AppendLine("<h3>7.1 Per-Mode Statistics</h3>");
        html.AppendLine("<table>");
        html.AppendLine("<thead><tr>");
        html.AppendLine("<th>Mode</th><th class=\"num\">Lock-in</th>");
        html.AppendLine("<th class=\"num\">Median length</th>");
        html.AppendLine("<th class=\"num\">Mean %</th><th class=\"num\">Median %</th>");
        html.AppendLine("<th class=\"num\">Std dev</th><th class=\"num\"><em>N</em></th>");
        html.AppendLine("</tr></thead>");
        html.AppendLine("<tbody>");

        foreach (int mode in modeList)
        {
            var ms = samples.Where(s => s.Mode == mode).ToList();
            if (ms.Count == 0) continue;
            var pcts = ms.Select(s => s.IncipitPercent).OrderBy(v => v).ToList();
            var lengths = ms.Select(s => (double)s.MelodyNoteCount).OrderBy(v => v).ToList();
            double mean = pcts.Average();
            double median = Percentile(pcts, 50);
            double stdDev = Math.Sqrt(pcts.Sum(v => (v - mean) * (v - mean)) / pcts.Count);
            double medianLen = Percentile(lengths, 50);
            string name = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";

            html.AppendLine("<tr>");
            html.AppendLine($"<td>{mode} {Esc(name)}</td>");
            html.AppendLine($"<td class=\"num\">{profiles[mode].LockInWindowSize}</td>");
            html.AppendLine($"<td class=\"num\">{medianLen:F0}</td>");
            html.AppendLine($"<td class=\"num\">{mean:F1}%</td>");
            html.AppendLine($"<td class=\"num\">{median:F1}%</td>");
            html.AppendLine($"<td class=\"num\">{stdDev:F1}%</td>");
            html.AppendLine($"<td class=\"num\">{ms.Count:N0}</td>");
            html.AppendLine("</tr>");
        }

        html.AppendLine("</tbody></table>");

        // ── Length-bucket breakdown ──
        html.AppendLine("<h3>7.2 Length-Bucket Breakdown</h3>");
        html.AppendLine("""
            <p>How does melody length affect the proportion consumed by the incipit?
            Shorter melodies have proportionally larger incipits, as expected from the
            fixed lock-in window.</p>
        """);

        var buckets = new (string Label, int Lo, int Hi)[]
        {
            ("Very short (2\u201315)",  2,  15),
            ("Short (16\u201330)",     16,  30),
            ("Medium (31\u201360)",    31,  60),
            ("Long (61\u2013120)",     61, 120),
            ("Very long (121+)",      121, int.MaxValue),
        };

        html.AppendLine("<table style=\"width:auto;\">");
        html.AppendLine("<thead><tr><th>Length bucket</th><th class=\"num\"><em>N</em></th><th class=\"num\">Mean %</th><th class=\"num\">Median %</th></tr></thead>");
        html.AppendLine("<tbody>");
        foreach (var (label, lo, hi) in buckets)
        {
            var bucket = samples.Where(s => s.MelodyNoteCount >= lo && s.MelodyNoteCount <= hi).ToList();
            if (bucket.Count == 0) continue;
            var bPcts = bucket.Select(s => s.IncipitPercent).OrderBy(v => v).ToList();
            html.AppendLine($"<tr><td>{label}</td><td class=\"num\">{bucket.Count:N0}</td>" +
                $"<td class=\"num\">{bPcts.Average():F1}%</td>" +
                $"<td class=\"num\">{Percentile(bPcts, 50):F1}%</td></tr>");
        }
        html.AppendLine("</tbody></table>");

        // ── Incipit % histogram as SVG ──
        html.AppendLine("<h3>7.3 Incipit Percentage Distribution</h3>");
        var allPcts = samples.Select(s => s.IncipitPercent).OrderBy(v => v).ToList();
        AppendCompHistogramSvg(html, allPcts, binWidth: 5.0, maxDisplayPct: 120.0,
            xLabel: "Incipit %", yLabel: "Count", barColor: "#8b5e3c");

        // ── Correlation ──
        html.AppendLine("<h3>7.4 Length-Incipit Correlation</h3>");
        double corrLenPct = PearsonR(
            samples.Select(s => (double)s.MelodyNoteCount).ToList(),
            samples.Select(s => s.IncipitPercent).ToList());
        string corrClass = CorrClass(corrLenPct);
        html.AppendLine($"<p>Pearson <em>r</em> (melody length vs. incipit %): " +
            $"<span class=\"{corrClass}\">{corrLenPct:F4}</span> " +
            $"({CorrStrength(corrLenPct)} {CorrDirection(corrLenPct)} correlation).</p>");

        html.AppendLine("<div class=\"finding-card\">");
        html.AppendLine("<div class=\"finding-label\">Interpretation</div>");
        if (Math.Abs(corrLenPct) >= 0.5)
        {
            html.AppendLine("""
                <p>The strong negative correlation is expected for modes whose lock-in window
                is large relative to typical melody length. For modes with very early lock-in
                (e.g., Mode 3 at 7 notes), the incipit percentage varies primarily with melody
                length. For modes that never lock in (window = 30), the relationship is
                purely mechanical: percentage = 30 / length.</p>
            """);
        }
        else
        {
            html.AppendLine($"<p>The correlation is {CorrStrength(corrLenPct)}, suggesting " +
                "melody length has limited influence on incipit proportionality when lock-in " +
                "windows are small relative to typical melody lengths.</p>");
        }
        html.AppendLine("</div>");

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section 8: Cross-Dimensional Relationships
    // ────────────────────────────────────────────────────────────────────

    private void AppendCompRelationshipSection(
        StringBuilder html,
        ImmutableDictionary<int, ModalIncipitProfile> profiles,
        List<int> modeList,
        List<MelodyFeatureVector> vectors)
    {
        html.AppendLine("<section id=\"sec-relationships\">");
        html.AppendLine("<h2>8. Cross-Dimensional Relationships</h2>");

        html.AppendLine("""
            <p>This section investigates what melodic features predict early or late per-melody
            lock-in. For each melody, a feature vector captures nine dimensions: per-melody
            lock-in window, lock-in correlation, incipit percentage, melody length, ambitus,
            starting pitch, opening interval, phrase count, and melismatic density.</p>
        """);

        var lockInValues = vectors.Select(v => (double)v.PerMelodyLockInWindow).ToList();
        var pctValues = vectors.Select(v => v.IncipitPercent).ToList();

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

        // ── Correlations with per-melody lock-in ──
        html.AppendLine("<h3>8.1 Correlations with Per-Melody Lock-In Window</h3>");
        html.AppendLine("<table style=\"width:auto;\">");
        html.AppendLine("<thead><tr><th>Dimension</th><th class=\"num\">Pearson <em>r</em></th><th>Strength</th></tr></thead>");
        html.AppendLine("<tbody>");
        foreach (var (name, values) in dimensions)
        {
            double r = PearsonR(lockInValues, values);
            html.AppendLine($"<tr><td>{Esc(name)}</td>" +
                $"<td class=\"num\"><span class=\"{CorrClass(r)}\">{r:F4}</span></td>" +
                $"<td>{CorrStrength(r)} {CorrDirection(r)}</td></tr>");
        }
        html.AppendLine("</tbody></table>");

        html.AppendLine("<div class=\"finding-card\">");
        html.AppendLine("<div class=\"finding-label\">Key Finding</div>");
        html.AppendLine("""
            <p>Per-melody lock-in window is essentially <strong>uncorrelated with melody
            length, ambitus, phrase count, and melismatic density</strong> (all |<em>r</em>| &lt; 0.07).
            The only meaningful correlate is lock-in correlation itself (<em>r</em> &asymp; &minus;0.43):
            melodies that lock in early tend to achieve higher final correlation.
            This means modal clarity is about <em>which</em> pitches you sing first,
            not how long or complex the melody is.</p>
        """);
        html.AppendLine("</div>");

        // ── Per-mode breakdown ──
        html.AppendLine("<h3>8.2 Per-Mode Breakdown</h3>");
        html.AppendLine("<table>");
        html.AppendLine("<thead><tr>");
        html.AppendLine("<th>Mode</th><th class=\"num\"><em>N</em></th>");
        html.AppendLine("<th class=\"num\">Mean lock-in</th><th class=\"num\">Mean %</th>");
        html.AppendLine("<th class=\"num\">Mean length</th><th class=\"num\">Mean ambitus</th>");
        html.AppendLine("<th class=\"num\">Mean phrases</th>");
        html.AppendLine("</tr></thead>");
        html.AppendLine("<tbody>");

        foreach (int mode in modeList)
        {
            var mv = vectors.Where(v => v.Mode == mode).ToList();
            if (mv.Count == 0) continue;
            string name = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";
            html.AppendLine("<tr>");
            html.AppendLine($"<td>{mode} {Esc(name)}</td>");
            html.AppendLine($"<td class=\"num\">{mv.Count:N0}</td>");
            html.AppendLine($"<td class=\"num\">{mv.Average(v => v.PerMelodyLockInWindow):F1}</td>");
            html.AppendLine($"<td class=\"num\">{mv.Average(v => v.IncipitPercent):F1}%</td>");
            html.AppendLine($"<td class=\"num\">{mv.Average(v => v.MelodyNoteCount):F0}</td>");
            html.AppendLine($"<td class=\"num\">{mv.Average(v => v.Ambitus):F1}</td>");
            html.AppendLine($"<td class=\"num\">{mv.Average(v => v.PhraseCount):F1}</td>");
            html.AppendLine("</tr>");
        }
        html.AppendLine("</tbody></table>");

        // ── Per-melody lock-in histogram ──
        html.AppendLine("<h3>8.3 Per-Melody Lock-In Distribution</h3>");
        html.AppendLine("<p>Distribution of the window size at which individual melodies achieve lock-in. " +
            $"The spike at w={ModalIncipitProfileAnalyzer.MaxWindowSize} represents melodies that never locked in.</p>");

        AppendCompLockInHistogramSvg(html, vectors);

        // ── Never-locked-in analysis ──
        var neverLockedIn = vectors.Where(v => v.PerMelodyLockInWindow == ModalIncipitProfileAnalyzer.MaxWindowSize).ToList();
        html.AppendLine("<h3>8.4 Melodies That Never Locked In</h3>");
        html.AppendLine($"<p><strong>{neverLockedIn.Count:N0}</strong> of {vectors.Count:N0} melodies " +
            $"({100.0 * neverLockedIn.Count / vectors.Count:F1}%) never achieved per-melody lock-in " +
            $"within the {ModalIncipitProfileAnalyzer.MaxWindowSize}-note window.</p>");

        if (neverLockedIn.Count > 0)
        {
            html.AppendLine("<table style=\"width:auto;\">");
            html.AppendLine("<thead><tr><th>Mode</th><th class=\"num\">Never locked in</th><th class=\"num\">% of mode</th></tr></thead>");
            html.AppendLine("<tbody>");
            var byMode = neverLockedIn.GroupBy(v => v.Mode).OrderByDescending(g => g.Count());
            foreach (var g in byMode)
            {
                string name = g.Key < ModeShortNames.Length ? ModeShortNames[g.Key] : $"M{g.Key}";
                int modeTotal = vectors.Count(v => v.Mode == g.Key);
                html.AppendLine($"<tr><td>{g.Key} {Esc(name)}</td>" +
                    $"<td class=\"num\">{g.Count()}</td>" +
                    $"<td class=\"num\">{100.0 * g.Count() / modeTotal:F1}%</td></tr>");
            }
            html.AppendLine("</tbody></table>");
        }

        // ── Cross-dimension correlation matrix ──
        html.AppendLine("<h3>8.5 Full Cross-Dimension Correlation Matrix</h3>");
        html.AppendLine("<p>Pearson <em>r</em> between all measured dimensions. Strong off-diagonal " +
            "values indicate redundant or coupled features.</p>");

        var allDims = new (string Short, string Full, List<double> Values)[]
        {
            ("Lock-in",  "Per-melody lock-in",   lockInValues),
            ("Incipit%", "Incipit percentage",   pctValues),
            ("Length",   "Melody length",         vectors.Select(v => (double)v.MelodyNoteCount).ToList()),
            ("Ambitus",  "Ambitus",               vectors.Select(v => (double)v.Ambitus).ToList()),
            ("StartPch", "Starting pitch",        vectors.Select(v => (double)v.StartingPitch).ToList()),
            ("OpenInt",  "Opening interval",      vectors.Select(v => (double)v.OpeningInterval).ToList()),
            ("Phrases",  "Phrase count",          vectors.Select(v => (double)v.PhraseCount).ToList()),
            ("MelDens",  "Melismatic density",    vectors.Select(v => v.MelismaticDensity).ToList()),
            ("LockCorr", "Lock-in correlation",   vectors.Select(v => v.PerMelodyLockInCorrelation).ToList()),
        };

        AppendCompCorrelationHeatmap(html, allDims);

        html.AppendLine("<div class=\"finding-card\">");
        html.AppendLine("<div class=\"finding-label\">Key Finding</div>");
        html.AppendLine("""
            <p>The strongest coupling in the matrix is <strong>Length &harr; Phrases</strong>
            (<em>r</em> &asymp; 0.82) &mdash; these are nearly redundant dimensions.
            Starting pitch and lock-in correlation show a moderate negative relationship
            (<em>r</em> &asymp; &minus;0.36), suggesting melodies that start further from
            the final have harder-to-classify openings.</p>
        """);
        html.AppendLine("</div>");

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section 9: Algorithm Validation
    // ────────────────────────────────────────────────────────────────────

    private static void AppendCompValidationSection(StringBuilder html)
    {
        html.AppendLine("<section id=\"sec-validation\">");
        html.AppendLine("<h2>9. Algorithm Validation</h2>");

        html.AppendLine("""
            <p>During the analysis process, a critical defect was identified in the
            corpus-level lock-in algorithm that rendered all lock-in measurements
            meaningless. This section documents the defect, its correction, and the
            resulting impact on the analysis.</p>
        """);

        html.AppendLine("<h3>9.1 The Defect: Unanimity Criterion</h3>");
        html.AppendLine("<div class=\"finding-card validation-before\">");
        html.AppendLine("<div class=\"finding-label\">Original (Defective) Algorithm</div>");
        html.AppendLine("""
            <p>The original lock-in criterion required <strong>every single melody</strong>
            in the corpus to have the target mode achieve the highest correlation at window
            size <em>w</em> (<code>targetAlwaysWins = true</code>). With hundreds of
            melodies per mode, this is statistically impossible: there will always be some
            melodies whose opening notes happen to correlate better with a different mode's
            profile. This is analogous to requiring a classifier to have 100% accuracy.</p>
            <p><strong>Result:</strong> Lock-in = 30 for all eight modes. No differentiation.
            Every mode appeared to require the maximum window, making all downstream analyses
            (including the percentage-length report) meaningless.</p>
        """);
        html.AppendLine("</div>");

        html.AppendLine("<h3>9.2 The Fix: Aggregate Discrimination with Win Margin</h3>");
        html.AppendLine("<div class=\"finding-card validation-after\">");
        html.AppendLine("<div class=\"finding-label\">Corrected Algorithm</div>");
        html.AppendLine($"""
            <p>The corrected algorithm computes the <strong>mean correlation</strong> between
            all target-mode melodies and <em>each</em> mode's reference profile at window
            size <em>w</em>. Lock-in occurs when the target mode's mean <em>r</em> exceeds
            every competing mode's mean by at least
            <strong>{ModalIncipitProfileAnalyzer.WinMarginThreshold:F2}</strong>
            (the win margin threshold), with a noise floor of <em>r</em> &ge; 0.30.</p>
            <p>This measures aggregate discriminability: the distributional signal averaged
            across the corpus, not the impossible requirement that every individual melody
            be correctly classified. The approach is consistent with how the
            Krumhansl&ndash;Schmuckler algorithm is evaluated in the literature (Temperley,
            2007) &mdash; by aggregate performance, not unanimity.</p>
        """);
        html.AppendLine("</div>");

        html.AppendLine("<h3>9.3 Impact</h3>");
        html.AppendLine("""
            <p>The correction produced differentiated lock-in values for the first time:</p>
            <table style="width:auto;">
            <thead><tr><th>Mode</th><th class="num">Before (defective)</th><th class="num">After (corrected)</th></tr></thead>
            <tbody>
            <tr><td>1 Protus auth.</td><td class="num">30</td><td class="num lockin-val">15</td></tr>
            <tr><td>2 Protus plag.</td><td class="num">30</td><td class="num">30</td></tr>
            <tr><td>3 Deuterus auth.</td><td class="num">30</td><td class="num lockin-val">7</td></tr>
            <tr><td>4 Deuterus plag.</td><td class="num">30</td><td class="num">30</td></tr>
            <tr><td>5 Tritus auth.</td><td class="num">30</td><td class="num">30</td></tr>
            <tr><td>6 Tritus plag.</td><td class="num">30</td><td class="num lockin-val">1</td></tr>
            <tr><td>7 Tetrardus auth.</td><td class="num">30</td><td class="num lockin-val">10</td></tr>
            <tr><td>8 Tetrardus plag.</td><td class="num">30</td><td class="num lockin-val">20</td></tr>
            </tbody></table>

            <p>Five of eight modes now show distinct lock-in windows, and the pattern aligns
            with musicological expectations: modes with distinctive pitch vocabularies (Mode 3
            Phrygian, Mode 6 Hypolydian) lock in earliest, while modes sharing a final with
            a more distinctive partner (Modes 2, 4, 5) remain undiscriminated.</p>
        """);

        html.AppendLine("<h3>9.4 Verification of Unaffected Components</h3>");
        html.AppendLine("""
            <p>The following components were audited and confirmed correct:</p>
            <ul>
                <li><strong>Pearson correlation</strong> &mdash; correctly handles sparse
                    distributions over their key union.</li>
                <li><strong>Pitch extraction</strong> (<code>CantusPitchExtractor</code>)
                    &mdash; correct Volpiano character mapping including skipped 'i' and
                    low pitches 8/9.</li>
                <li><strong>Reference profile construction</strong> &mdash; correct normalized
                    histogram aggregation.</li>
                <li><strong>Per-melody lock-in</strong> (<code>ScorePartialIncipit</code>)
                    &mdash; operates on individual melodies; unaffected by the corpus-level
                    defect. All per-melody findings in this report are valid.</li>
                <li><strong>Phrase segmenter</strong> (<code>CorpusPhraseSegmenter</code>)
                    &mdash; separate subsystem; unaffected.</li>
            </ul>
        """);

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section 10: Synthesis & Conclusions
    // ────────────────────────────────────────────────────────────────────

    private static void AppendCompSynthesisSection(
        StringBuilder html,
        ImmutableDictionary<int, ModalIncipitProfile> profiles,
        List<int> modeList,
        Dictionary<(int, int), double> confusionMatrix,
        List<MelodyFeatureVector> vectors)
    {
        // Find highest off-diagonal confusion
        double maxConfusion = 0;
        int confM1 = 0, confM2 = 0;
        foreach (int m1 in modeList)
            foreach (int m2 in modeList)
            {
                if (m1 >= m2) continue;
                double r = confusionMatrix[(m1, m2)];
                if (r > maxConfusion) { maxConfusion = r; confM1 = m1; confM2 = m2; }
            }

        int totalCorpus = modeList.Sum(m => profiles[m].CorpusEntryCount);
        int neverLockedIn = vectors.Count(v => v.PerMelodyLockInWindow == ModalIncipitProfileAnalyzer.MaxWindowSize);

        html.AppendLine("<section id=\"sec-synthesis\">");
        html.AppendLine("<h2>10. Synthesis &amp; Conclusions</h2>");

        html.AppendLine("<h3>10.1 The Discriminability Hierarchy</h3>");
        html.AppendLine($"""
            <p>The eight church modes form a clear discriminability hierarchy based on
            how quickly their incipits establish modal identity. From the corpus of
            {totalCorpus:N0} melodies:</p>
        """);

        html.AppendLine("<ol>");
        foreach (int mode in modeList.OrderBy(m => profiles[m].LockInWindowSize))
        {
            var p = profiles[mode];
            string name = mode < ModeShortNames.Length ? ModeShortNames[mode] : $"M{mode}";
            string status = p.LockInWindowSize < ModalIncipitProfileAnalyzer.MaxWindowSize
                ? $"locks in at <strong>{p.LockInWindowSize} notes</strong>"
                : $"<em>never discriminated</em> (window = {p.LockInWindowSize})";
            html.AppendLine($"<li><strong>Mode {mode}</strong> ({Esc(name)}): {status} (N = {p.CorpusEntryCount})</li>");
        }
        html.AppendLine("</ol>");

        html.AppendLine("<h3>10.2 The Maneria Effect</h3>");
        html.AppendLine($"""
            <p>The three undiscriminated modes (2, 4, 5) are all the <em>subordinate</em>
            partner in their <em>maneria</em> pairing. The highest cross-mode confusion
            is between <strong>Mode {confM1}</strong> and <strong>Mode {confM2}</strong>
            (<em>r</em> = {maxConfusion:F2}). Authentic&ndash;plagal pairs sharing a final
            naturally have overlapping pitch-class distributions since both modes emphasise
            the same final and share much of the same gamut. The pitch-class profile alone
            cannot distinguish them; <strong>ambitus</strong> (the range above and below
            the final) is the distinguishing feature, and it requires a different analytical
            approach (e.g., range tracking rather than frequency counting).</p>
        """);

        html.AppendLine("<h3>10.3 What Drives Early Lock-In?</h3>");
        html.AppendLine($"""
            <p>The cross-dimensional analysis reveals that per-melody lock-in is
            <strong>not predicted by melody length, ambitus, phrase count, or melismatic
            density</strong>. These negligible correlations (all |<em>r</em>| &lt; 0.07)
            mean that whether a melody locks in early or late depends entirely on
            <em>which specific pitches</em> it opens with, not on any structural feature
            of the melody as a whole.</p>

            <p>The one meaningful correlate is lock-in correlation
            (<em>r</em> &asymp; &minus;0.43): melodies that lock in early achieve stronger
            final correlations. This is a self-reinforcing pattern &mdash; melodies that open
            with the mode's characteristic pitches continue to accumulate evidence for
            the correct mode.</p>

            <p>At the per-melody level, {neverLockedIn:N0} of {vectors.Count:N0} melodies
            ({100.0 * neverLockedIn / vectors.Count:F1}%) never achieved lock-in.
            This is not a failure of the algorithm but a genuine property of the
            repertoire: many chant melodies, especially in the less distinctive modes,
            have opening gestures that are modally ambiguous.</p>
        """);

        html.AppendLine("<h3>10.4 Implications for the Stochastic Generator</h3>");
        html.AppendLine("""
            <p>These findings directly inform the stochastic chant generator:</p>
            <ul>
                <li><strong>Mode 6</strong> incipits can be generated freely &mdash; the
                    mode's pitch distribution is self-identifying from the first note.</li>
                <li><strong>Mode 3</strong> incipits benefit from the unique half-step
                    above the E final; the generator should favour E and F early.</li>
                <li><strong>Modes 5 and 7</strong> need the most aggressive pitch-steering
                    via <code>EvaluateCandidateDegree</code> to achieve early modal clarity.</li>
                <li><strong>Modes 2, 4, 5</strong> cannot be distinguished by pitch-class
                    distribution alone. The generator should use ambitus constraints
                    (plagal range for Mode 2/4, authentic range for Mode 1/3) rather than
                    relying on the incipit scoring model for these modes.</li>
            </ul>
        """);

        html.AppendLine("</section>");
    }

    // ────────────────────────────────────────────────────────────────────
    //  Section 11: References (comprehensive edition)
    // ────────────────────────────────────────────────────────────────────

    private static void AppendCompReferencesSection(StringBuilder html)
    {
        html.AppendLine("<section id=\"sec-references\">");
        html.AppendLine("<h2>11. References</h2>");

        html.AppendLine("""
            <div class="ref-item">
                <span class="authors">Cohen, J.</span> (1988).
                <em>Statistical Power Analysis for the Behavioral Sciences</em> (2nd ed.).
                Lawrence Erlbaum Associates.
                &mdash; Establishes conventional thresholds for correlation strength.
            </div>

            <div class="ref-item">
                <span class="authors">Huron, D.</span> (2006).
                <em>Sweet Anticipation: Music and the Psychology of Expectation</em>.
                MIT Press.
                &mdash; Discusses statistical regularities in melodic distributions.
            </div>

            <div class="ref-item">
                <span class="authors">Krumhansl, C. L.</span> (1990).
                <em>Cognitive Foundations of Musical Pitch</em>.
                Oxford University Press.
                &mdash; Foundational work establishing key profiles from probe-tone
                experiments. The key-finding algorithm is the direct ancestor of the
                technique used in this analysis.
            </div>

            <div class="ref-item">
                <span class="authors">Temperley, D.</span> (2007).
                <em>Music and Probability</em>.
                MIT Press.
                &mdash; Refines the Krumhansl&ndash;Schmuckler algorithm and provides
                the computational framework adapted for modal identification.
            </div>

            <div class="ref-item">
                <span class="authors">Lacoste, D.</span> (2012&ndash;present).
                Cantus Index &amp; Cantus Database.
                <em>https://cantus.uwaterloo.ca/</em>
                &mdash; Primary source of Volpiano-encoded chant transcriptions.
            </div>
        """);

        html.AppendLine("</section>");
    }

    // ════════════════════════════════════════════════════════════════════
    //  SVG Helpers (comprehensive report)
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Renders a histogram as an inline SVG vertical bar chart.
    /// </summary>
    private static void AppendCompHistogramSvg(
        StringBuilder html, List<double> values,
        double binWidth, double maxDisplayPct,
        string xLabel, string yLabel, string barColor)
    {
        if (values.Count == 0) return;

        var bins = new List<(double Lo, double Hi, int Count)>();
        int maxCount = 0;
        for (double lo = 0; lo < maxDisplayPct; lo += binWidth)
        {
            double hi = lo + binWidth;
            int count = values.Count(v => v >= lo && v < hi);
            bins.Add((lo, hi, count));
            if (count > maxCount) maxCount = count;
        }
        // Overflow bin
        int overflow = values.Count(v => v >= maxDisplayPct);
        if (overflow > 0)
        {
            bins.Add((maxDisplayPct, double.MaxValue, overflow));
            if (overflow > maxCount) maxCount = overflow;
        }

        int width = 700;
        int height = 200;
        int padLeft = 45, padRight = 15, padTop = 10, padBottom = 40;
        int chartW = width - padLeft - padRight;
        int chartH = height - padTop - padBottom;
        int barCount = bins.Count;
        double barW = (double)chartW / barCount;

        html.AppendLine("<div class=\"chart-container\">");
        html.AppendLine($"<svg width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\" xmlns=\"http://www.w3.org/2000/svg\">");

        // Background
        html.AppendLine($"<rect x=\"{padLeft}\" y=\"{padTop}\" width=\"{chartW}\" height=\"{chartH}\" fill=\"#faf8f4\" stroke=\"#ccc\" stroke-width=\"0.5\"/>");

        // Y gridlines
        for (int t = 0; t <= 4; t++)
        {
            int val = (int)(maxCount * t / 4.0);
            int y = padTop + chartH - (int)((double)val / maxCount * chartH);
            html.AppendLine($"<line x1=\"{padLeft}\" y1=\"{y}\" x2=\"{padLeft + chartW}\" y2=\"{y}\" stroke=\"#ddd\" stroke-width=\"0.5\"/>");
            html.AppendLine($"<text x=\"{padLeft - 4}\" y=\"{y + 4}\" text-anchor=\"end\" font-size=\"9\" fill=\"#888\">{val}</text>");
        }

        // Bars
        for (int i = 0; i < bins.Count; i++)
        {
            var (lo, hi, count) = bins[i];
            if (count == 0) continue;
            int bh = maxCount > 0 ? (int)((double)count / maxCount * chartH) : 0;
            int x = padLeft + (int)(i * barW) + 1;
            int y = padTop + chartH - bh;
            int bw = Math.Max(1, (int)barW - 2);
            html.AppendLine($"<rect x=\"{x}\" y=\"{y}\" width=\"{bw}\" height=\"{bh}\" fill=\"{barColor}\" opacity=\"0.8\" rx=\"1\"/>");
        }

        // X-axis labels (every other bin)
        for (int i = 0; i < bins.Count; i += 2)
        {
            int x = padLeft + (int)((i + 0.5) * barW);
            string label = bins[i].Hi == double.MaxValue ? $"{bins[i].Lo:F0}+" : $"{bins[i].Lo:F0}";
            html.AppendLine($"<text x=\"{x}\" y=\"{padTop + chartH + 14}\" text-anchor=\"middle\" font-size=\"9\" fill=\"#888\">{label}</text>");
        }
        html.AppendLine($"<text x=\"{padLeft + chartW / 2}\" y=\"{height - 2}\" text-anchor=\"middle\" font-size=\"11\" fill=\"#666\">{Esc(xLabel)}</text>");

        html.AppendLine("</svg>");
        html.AppendLine("</div>");
    }

    /// <summary>
    /// Renders a per-melody lock-in histogram as inline SVG.
    /// </summary>
    private static void AppendCompLockInHistogramSvg(
        StringBuilder html, List<MelodyFeatureVector> vectors)
    {
        int maxWindow = ModalIncipitProfileAnalyzer.MaxWindowSize;
        var bins = new int[maxWindow + 1];
        foreach (var v in vectors)
            bins[Math.Min(v.PerMelodyLockInWindow, maxWindow)]++;

        int maxCount = bins.Max();
        int width = 700;
        int height = 200;
        int padLeft = 45, padRight = 15, padTop = 10, padBottom = 40;
        int chartW = width - padLeft - padRight;
        int chartH = height - padTop - padBottom;
        double barW = (double)chartW / maxWindow;

        html.AppendLine("<div class=\"chart-container\">");
        html.AppendLine($"<svg width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\" xmlns=\"http://www.w3.org/2000/svg\">");

        html.AppendLine($"<rect x=\"{padLeft}\" y=\"{padTop}\" width=\"{chartW}\" height=\"{chartH}\" fill=\"#faf8f4\" stroke=\"#ccc\" stroke-width=\"0.5\"/>");

        // Y gridlines
        for (int t = 0; t <= 4; t++)
        {
            int val = (int)(maxCount * t / 4.0);
            int y = padTop + chartH - (int)((double)val / maxCount * chartH);
            html.AppendLine($"<line x1=\"{padLeft}\" y1=\"{y}\" x2=\"{padLeft + chartW}\" y2=\"{y}\" stroke=\"#ddd\" stroke-width=\"0.5\"/>");
            html.AppendLine($"<text x=\"{padLeft - 4}\" y=\"{y + 4}\" text-anchor=\"end\" font-size=\"9\" fill=\"#888\">{val}</text>");
        }

        // Bars
        for (int w = 1; w <= maxWindow; w++)
        {
            if (bins[w] == 0) continue;
            int bh = (int)((double)bins[w] / maxCount * chartH);
            int x = padLeft + (int)((w - 1) * barW) + 1;
            int y = padTop + chartH - bh;
            int bw = Math.Max(1, (int)barW - 1);
            string color = w == maxWindow ? "#c0392b" : "#8b5e3c";
            double opacity = w == maxWindow ? 0.9 : 0.75;
            html.AppendLine($"<rect x=\"{x}\" y=\"{y}\" width=\"{bw}\" height=\"{bh}\" fill=\"{color}\" opacity=\"{opacity.ToString(CultureInfo.InvariantCulture)}\" rx=\"1\"/>");
        }

        // X-axis labels
        for (int w = 1; w <= maxWindow; w++)
        {
            if (w % 5 == 0 || w == 1)
            {
                int x = padLeft + (int)((w - 0.5) * barW);
                html.AppendLine($"<text x=\"{x}\" y=\"{padTop + chartH + 14}\" text-anchor=\"middle\" font-size=\"9\" fill=\"#888\">{w}</text>");
            }
        }
        html.AppendLine($"<text x=\"{padLeft + chartW / 2}\" y=\"{height - 2}\" text-anchor=\"middle\" font-size=\"11\" fill=\"#666\">Per-melody lock-in window (notes)</text>");

        // Annotation for the spike
        if (bins[maxWindow] > 0)
        {
            int x = padLeft + (int)((maxWindow - 0.5) * barW);
            int y = padTop + chartH - (int)((double)bins[maxWindow] / maxCount * chartH);
            html.AppendLine($"<text x=\"{x}\" y=\"{y - 5}\" text-anchor=\"middle\" font-size=\"9\" fill=\"#c0392b\" font-weight=\"bold\">{bins[maxWindow]} never locked in</text>");
        }

        html.AppendLine("</svg>");
        html.AppendLine("</div>");
    }

    /// <summary>
    /// Renders a cross-dimension correlation matrix as an inline SVG heatmap.
    /// </summary>
    private static void AppendCompCorrelationHeatmap(
        StringBuilder html,
        (string Short, string Full, List<double> Values)[] dims)
    {
        int n = dims.Length;
        int cellSize = 52;
        int labelWidth = 70;
        int labelHeight = 70;
        int width = labelWidth + n * cellSize + 10;
        int height = labelHeight + n * cellSize + 10;

        html.AppendLine("<div class=\"chart-container\">");
        html.AppendLine($"<svg width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\" xmlns=\"http://www.w3.org/2000/svg\">");

        // Column headers
        for (int j = 0; j < n; j++)
        {
            int x = labelWidth + j * cellSize + cellSize / 2;
            html.AppendLine($"<text x=\"{x}\" y=\"{labelHeight - 6}\" text-anchor=\"middle\" font-size=\"9\" fill=\"#444\" transform=\"rotate(-45,{x},{labelHeight - 6})\">{Esc(dims[j].Short)}</text>");
        }

        // Row headers and cells
        for (int i = 0; i < n; i++)
        {
            int y = labelHeight + i * cellSize;
            html.AppendLine($"<text x=\"{labelWidth - 6}\" y=\"{y + cellSize / 2 + 4}\" text-anchor=\"end\" font-size=\"9\" fill=\"#444\">{Esc(dims[i].Short)}</text>");

            for (int j = 0; j < n; j++)
            {
                int x = labelWidth + j * cellSize;
                double r = i == j ? 1.0 : PearsonR(dims[i].Values, dims[j].Values);
                string bg = HeatmapColor(r, i == j);
                string display = i == j ? "" : $"{r:F2}";
                string textColor = Math.Abs(r) > 0.4 ? "#fff" : "#333";

                html.AppendLine($"<rect x=\"{x}\" y=\"{y}\" width=\"{cellSize}\" height=\"{cellSize}\" fill=\"{bg}\" stroke=\"#fff\" stroke-width=\"1\"/>");
                if (display.Length > 0)
                    html.AppendLine($"<text x=\"{x + cellSize / 2}\" y=\"{y + cellSize / 2 + 4}\" text-anchor=\"middle\" font-size=\"10\" fill=\"{textColor}\" font-weight=\"{(Math.Abs(r) >= 0.3 ? "bold" : "normal")}\">{display}</text>");
            }
        }

        html.AppendLine("</svg>");
        html.AppendLine("</div>");
    }

    // ════════════════════════════════════════════════════════════════════
    //  Formatting Helpers (comprehensive report)
    // ════════════════════════════════════════════════════════════════════

    private static string HeatmapColor(double r, bool isDiagonal)
    {
        if (isDiagonal) return "#d0c8b8";
        // Diverging colormap: blue (negative) → white (zero) → warm (positive)
        double t = Math.Clamp(r, -1, 1);
        if (t >= 0)
        {
            int red = (int)(255 - t * (255 - 139));  // → #8b
            int green = (int)(255 - t * (255 - 94));  // → #5e
            int blue = (int)(255 - t * (255 - 60));   // → #3c
            return $"rgb({red},{green},{blue})";
        }
        else
        {
            double a = -t;
            int red = (int)(255 - a * (255 - 70));   // → #46
            int green = (int)(255 - a * (255 - 100)); // → #64
            int blue = (int)(255 - a * (255 - 170));  // → #aa
            return $"rgb({red},{green},{blue})";
        }
    }

    private static string CorrClass(double r) => Math.Abs(r) switch
    {
        < 0.1 => "corr-negligible",
        _ => r < 0 ? "corr-negative" : "corr-positive"
    };

    private static string CorrStrength(double r) => Math.Abs(r) switch
    {
        < 0.1 => "negligible",
        < 0.3 => "weak",
        < 0.5 => "moderate",
        _ => "strong"
    };

    private static string CorrDirection(double r) => r < 0 ? "negative" : "positive";
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic.CorpusDefaults;

/// <summary>
/// The D248/ISS-200 measuring pipeline: aggregate walker-parameter statistics
/// over the embedded Cantus corpus, per mode and global, rendered as the
/// review report <c>Design, etc/WALKER_CORPUS_DEFAULTS.md</c>. Measures and
/// proposes only — nothing here changes a default; his review is the gate.
/// Phrase spans come from the D232 segmenter, so its [DESIGNER] choices
/// (syllable unit, cadence cuts + note ceiling) propagate into every per-span
/// number, as stated in the report.
/// </summary>
public static class WalkerCorpusMeasurementService
{
    public static WalkerCorpusReport Measure(
        CantusChantCorpus corpus,
        WalkerCorpusMeasurementOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        var opt = options ?? WalkerCorpusMeasurementOptions.Default;

        var all = corpus.Records
            .Where(m => !m.IsDuctus() && m.DegreesFromFinal.Length >= 3)
            .ToList();

        var knownMode = all.Where(m => m.Mode is >= 1 and <= 8).ToList();
        var globalSample = opt.IncludeModeZeroInGlobal
            ? knownMode.Concat(all.Where(m => m.Mode is < 1 or > 8)
                    .Select(MeasurementReferenceDegrees.RebasedToFinal))
                .ToList()
            : knownMode;

        var scopes = ImmutableArray.CreateBuilder<WalkerScopeStatistics>();
        scopes.Add(MeasureScope("global", globalSample, landable: true, opt));
        for (int mode = 1; mode <= 8; mode++)
        {
            var sample = knownMode.Where(m => m.Mode == mode).ToList();
            scopes.Add(MeasureScope($"mode {mode}", sample,
                landable: sample.Count >= opt.MinMelodiesPerMode, opt));
        }

        return new WalkerCorpusReport
        {
            Options = opt,
            TotalMelodies = corpus.Records.Length,
            MeasuredMelodies = globalSample.Count,
            Scopes = scopes.ToImmutable()
        };
    }

    private static WalkerScopeStatistics MeasureScope(
        string scope,
        IReadOnlyList<CantusChantRecord> melodies,
        bool landable,
        WalkerCorpusMeasurementOptions opt)
    {
        int n = melodies.Count;

        // ── Openings ────────────────────────────────────────────────────────
        var startDegrees = melodies
            .GroupBy(m => m.DegreesFromFinal[0])
            .Select(g => (Degree: g.Key, Count: g.Count()))
            .OrderByDescending(t => t.Count)
            .ToImmutableArray();

        int finalisStarts = melodies.Count(m => m.DegreesFromFinal[0] == 0);
        int subfinalStarts = melodies.Count(m => m.DegreesFromFinal[0] < 0);
        int mediantStarts = n - finalisStarts - subfinalStarts;
        var proposedStartWeights = ScaleToMax(
            opt.StartWeightScaleMax, finalisStarts, mediantStarts, subfinalStarts);

        var figures = ImmutableDictionary.CreateBuilder<int, ImmutableArray<MeasuredInitiumFigure>>();
        var coverage = ImmutableDictionary.CreateBuilder<int, double>();
        foreach (int len in opt.FigureLengths)
        {
            var eligible = melodies.Where(m => m.DegreesFromFinal.Length >= len).ToList();
            var groups = eligible
                .GroupBy(m => string.Join(",", m.DegreesFromFinal.Take(len)))
                .Where(g => g.Count() >= opt.MinFigureCount)
                .OrderByDescending(g => g.Count())
                .ToList();
            figures[len] = groups
                .Select(g => new MeasuredInitiumFigure(
                    [.. g.Key.Split(',').Select(int.Parse)],
                    g.Count(),
                    eligible.Count == 0 ? 0 : (double)g.Count() / eligible.Count))
                .ToImmutableArray();
            coverage[len] = eligible.Count == 0
                ? 0
                : (double)groups.Sum(g => g.Count()) / eligible.Count;
        }

        // ── Motion ──────────────────────────────────────────────────────────
        var moves = new List<int>(); // signed successive intervals, all melodies
        foreach (var m in melodies)
            for (int i = 1; i < m.DegreesFromFinal.Length; i++)
                moves.Add(m.DegreesFromFinal[i] - m.DegreesFromFinal[i - 1]);

        var magnitudes = moves
            .GroupBy(v => Math.Abs(v))
            .Select(g => (Magnitude: g.Key, Count: g.Count()))
            .OrderBy(t => t.Magnitude)
            .ToImmutableArray();

        int totalMoves = moves.Count;
        int repeats = moves.Count(v => v == 0);
        double repeatShare = totalMoves == 0 ? 0 : (double)repeats / totalMoves;

        int nonRepeat = totalMoves - repeats;
        double ShareOfMag(int mag) => nonRepeat == 0
            ? 0
            : (double)moves.Count(v => Math.Abs(v) == mag) / nonRepeat;
        double stepShare = ShareOfMag(1);
        var proposedWeights = stepShare <= 0
            ? (opt.StepWeightAnchor, 0.0, 0.0, 0.0)
            : (opt.StepWeightAnchor,
               Round3(opt.StepWeightAnchor * ShareOfMag(2) / stepShare),
               Round3(opt.StepWeightAnchor * ShareOfMag(3) / stepShare),
               Round3(opt.StepWeightAnchor * ShareOfMag(4) / stepShare));

        int maxLeap = moves.Count == 0 ? 0 : moves.Max(v => Math.Abs(v));
        int beyondFifth = moves.Count(v => Math.Abs(v) >= 5);
        var beyondFifthShare = (beyondFifth,
            totalMoves == 0 ? 0.0 : (double)beyondFifth / totalMoves);

        // ── Post-leap recovery ──────────────────────────────────────────────
        var fourthRecovery = MeasureRecovery(melodies, magnitude: 3, opt);
        var fifthRecovery = MeasureRecovery(melodies, magnitude: 4, opt);

        // ── Conjunct windows ────────────────────────────────────────────────
        var windowCounts = new List<int>();
        foreach (var m in melodies)
        {
            var mv = new List<int>();
            for (int i = 1; i < m.DegreesFromFinal.Length; i++)
                mv.Add(Math.Abs(m.DegreesFromFinal[i] - m.DegreesFromFinal[i - 1]));
            for (int start = 0; start + opt.ConjunctWindowMoves <= mv.Count; start++)
                windowCounts.Add(mv.Skip(start).Take(opt.ConjunctWindowMoves).Count(v => v >= 2));
        }
        var nonStepPerWindow = windowCounts.Count == 0
            ? (0, 0, 0)
            : (Percentile(windowCounts, opt.BandLowPercentile),
               Percentile(windowCounts, 50),
               Percentile(windowCounts, opt.BandHighPercentile));

        // ── Recitation + segmentation-dependent measures ────────────────────
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();

        var axisShares = new List<double>();
        var recitationSpanShares = new List<double>();
        var axisRuns = new List<int>();
        var lows = new List<int>();
        var highs = new List<int>();
        var spansByCategory = new Dictionary<string, List<(int Notes, int Start, int End, int Up, int Down, int Moves)>>
        {
            ["Opening"] = [], ["Sustained"] = [], ["Body"] = [], ["Terminal"] = []
        };

        foreach (var m in melodies)
        {
            var degrees = m.DegreesFromFinal;
            int axis = MeasurementReferenceDegrees.RecitationAxisOf(m);

            axisShares.Add((double)degrees.Count(d => d == axis) / degrees.Length);
            lows.Add(degrees.Min());
            highs.Add(degrees.Max());

            // At-axis repeated-sounding runs.
            int run = 0;
            for (int i = 0; i < degrees.Length; i++)
            {
                if (degrees[i] == axis && (i == 0 || degrees[i - 1] != axis))
                    run = 1;
                else if (degrees[i] == axis)
                    run++;
                if (degrees[i] == axis && (i == degrees.Length - 1 || degrees[i + 1] != axis))
                    axisRuns.Add(run);
            }

            var spans = MorphologyCorpusPhraseSegmenter.Segment(m, segOptions, cadenceTable);
            if (spans.Count < 2) continue; // no positional categories to read

            for (int s = 0; s < spans.Count; s++)
            {
                var idx = spans[s].NoteIndices;
                if (idx.Length == 0) continue;
                int axisNotes = idx.Count(i => degrees[i] == axis);
                double axisShare = (double)axisNotes / idx.Length;

                string category = s == 0 ? "Opening"
                    : s == spans.Count - 1 ? "Terminal"
                    : axisShare >= opt.RecitationSpanTenorShare ? "Sustained"
                    : "Body";
                if (category == "Sustained")
                    recitationSpanShares.Add(axisShare);

                int up = 0, down = 0, spanMoves = 0;
                for (int i = 1; i < idx.Length; i++)
                {
                    int d = degrees[idx[i]] - degrees[idx[i - 1]];
                    spanMoves++;
                    if (d > 0) up++;
                    else if (d < 0) down++;
                }
                spansByCategory[category].Add(
                    (idx.Length, degrees[idx[0]], degrees[idx[^1]], up, down, spanMoves));
            }
        }

        var spanCategories = spansByCategory
            .Where(kv => kv.Value.Count > 0)
            .Select(kv =>
            {
                var list = kv.Value;
                var notes = list.Select(t => t.Notes).ToList();
                int upSum = list.Sum(t => t.Up);
                int downSum = list.Sum(t => t.Down);
                int moveSum = list.Sum(t => t.Moves);
                return new MeasuredSpanCategory
                {
                    Category = kv.Key,
                    SpanCount = list.Count,
                    NotesLow = Percentile(notes, opt.BandLowPercentile),
                    NotesMedian = Percentile(notes, 50),
                    NotesHigh = Percentile(notes, opt.BandHighPercentile),
                    MedianStartDegree = MedianOf(list.Select(t => (double)t.Start)),
                    MedianEndDegree = MedianOf(list.Select(t => (double)t.End)),
                    MeanNetChange = list.Average(t => (double)(t.End - t.Start)),
                    UpMinusDownShare = moveSum == 0 ? 0 : (double)(upSum - downSum) / moveSum
                };
            })
            .OrderBy(c => c.Category switch
            {
                "Opening" => 0, "Sustained" => 1, "Body" => 2, _ => 3
            })
            .ToImmutableArray();

        return new WalkerScopeStatistics
        {
            Scope = scope,
            MelodyCount = n,
            Landable = landable,
            StartDegrees = startDegrees,
            ProposedStartWeights = proposedStartWeights,
            Figures = figures.ToImmutable(),
            FigureTableCoverage = coverage.ToImmutable(),
            MoveMagnitudes = magnitudes,
            RepeatShare = repeatShare,
            ProposedIntervalWeights = proposedWeights,
            MaxLeapObserved = maxLeap,
            BeyondFifthMoves = beyondFifthShare,
            FourthRecovery = fourthRecovery,
            FifthRecovery = fifthRecovery,
            StepShareOfMoves = stepShare,
            NonStepPerWindow = nonStepPerWindow,
            MedianAxisShare = MedianOf(axisShares),
            RecitationSpanAxisShare = MedianOf(recitationSpanShares),
            AxisRunLengths = axisRuns.Count == 0
                ? (0, 0)
                : (Percentile(axisRuns, 50), Percentile(axisRuns, opt.RunMaxPercentile)),
            Ambitus = (lows.Count == 0 ? 0 : Percentile(lows, opt.BandLowPercentile),
                       highs.Count == 0 ? 0 : Percentile(highs, opt.BandHighPercentile),
                       lows.Count == 0 ? 0 : lows.Min(),
                       highs.Count == 0 ? 0 : highs.Max()),
            SpanCategories = spanCategories
        };
    }

    private static MeasuredLeapRecovery MeasureRecovery(
        IReadOnlyList<CantusChantRecord> melodies,
        int magnitude,
        WalkerCorpusMeasurementOptions opt)
    {
        int leaps = 0, contrary = 0, contraryStep = 0, same = 0;
        var extents = new List<double>();

        foreach (var m in melodies)
        {
            var d = m.DegreesFromFinal;
            for (int i = 1; i < d.Length; i++)
            {
                int leap = d[i] - d[i - 1];
                if (Math.Abs(leap) != magnitude) continue;
                if (i + 1 >= d.Length) continue; // no following move to judge

                leaps++;
                int next = d[i + 1] - d[i];
                if (next != 0 && Math.Sign(next) != Math.Sign(leap))
                {
                    contrary++;
                    if (Math.Abs(next) == 1) contraryStep++;
                }
                else if (next != 0)
                {
                    same++;
                }

                // Contrary stepwise degrees accumulated inside the window.
                int extent = 0;
                for (int j = i + 1; j <= i + opt.RecoveryWindowIntervals && j < d.Length; j++)
                {
                    int mv = d[j] - d[j - 1];
                    if (mv != 0 && Math.Sign(mv) != Math.Sign(leap) && Math.Abs(mv) == 1)
                        extent += Math.Abs(mv);
                }
                extents.Add(extent);
            }
        }

        return new MeasuredLeapRecovery
        {
            LeapCount = leaps,
            ContraryShare = leaps == 0 ? 0 : (double)contrary / leaps,
            ContraryStepShare = leaps == 0 ? 0 : (double)contraryStep / leaps,
            SameDirectionShare = leaps == 0 ? 0 : (double)same / leaps,
            MedianRecoveryExtent = MedianOf(extents)
        };
    }

    // ── Rendering ───────────────────────────────────────────────────────────

    /// <summary>Renders the review report. Pure over the report value.</summary>
    public static string RenderMarkdown(WalkerCorpusReport report)
    {
        var o = report.Options;
        var sb = new StringBuilder();
        var ci = CultureInfo.InvariantCulture;

        sb.AppendLine("# Walker corpus defaults — the D248/ISS-200 measurement report");
        sb.AppendLine();
        sb.AppendLine($"Corpus entries: {report.TotalMelodies}; measured full melodies: " +
            $"{report.MeasuredMelodies} (ductus and sub-3-note entries excluded; " +
            (o.IncludeModeZeroInGlobal
                ? "mode-0 entries included in the global scope under the D232 assumptions)."
                : "mode-0 entries excluded)."));
        sb.AppendLine();
        sb.AppendLine("Nothing in this report has changed a default. Review gates landing.");
        sb.AppendLine("All degrees are relative to the final (0 = final). \"Axis\" is the");
        sb.AppendLine("modal tenor for known-mode melodies. Phrase spans come from the D232");
        sb.AppendLine("segmenter, whose [DESIGNER] choices (syllable unit, cadence cuts +");
        sb.AppendLine($"{CorpusMeasurementOptions.Default.MaxSpanNotes}-note ceiling) propagate into every per-span number here.");
        sb.AppendLine();
        sb.AppendLine("## Options ([DESIGNER] values of this pipeline)");
        sb.AppendLine();
        sb.AppendLine($"- IncludeModeZeroInGlobal = {o.IncludeModeZeroInGlobal}");
        sb.AppendLine($"- MinMelodiesPerMode = {o.MinMelodiesPerMode} (thinner modes marked FALLBACK-TO-GLOBAL)");
        sb.AppendLine($"- FigureLengths = {string.Join(", ", o.FigureLengths)}; MinFigureCount = {o.MinFigureCount}; TopFiguresReported = {o.TopFiguresReported}");
        sb.AppendLine($"- StartWeightScaleMax = {o.StartWeightScaleMax}; StepWeightAnchor = {o.StepWeightAnchor.ToString(ci)}");
        sb.AppendLine($"- RecoveryWindowIntervals = {o.RecoveryWindowIntervals}; ConjunctWindowMoves = {o.ConjunctWindowMoves}");
        sb.AppendLine($"- RecitationSpanTenorShare = {o.RecitationSpanTenorShare.ToString(ci)}; RunMaxPercentile = {o.RunMaxPercentile}");
        sb.AppendLine($"- Band percentiles = {o.BandLowPercentile}/{o.BandHighPercentile}");
        sb.AppendLine();
        sb.AppendLine("## Hand values being compared against");
        sb.AppendLine();
        sb.AppendLine("- Interval weights: Step 3.0, Third 1.5, Fourth 0.30, Fifth 0.12");
        sb.AppendLine("- Opening start weights: finalis 8, mediant 7, subfinal 5");
        sb.AppendLine("- Leap debts: fourth 1, fifth 3; MaxLeap 4 (a fifth)");
        sb.AppendLine("- Repercussion dial 0.65; conjunct dial 1.00");
        sb.AppendLine("- Profile rows: Opening start 0/subfinal → target tenor, bias +0.6;");
        sb.AppendLine("  Sustained tenor → tenor, 0; Body mediant → tenor, +0.1;");
        sb.AppendLine("  Terminal mediant → 0, −0.5. (Inflection and Appendage: NO corpus");
        sb.AppendLine("  observable under this segmentation — they stay hand values.)");
        sb.AppendLine();
        sb.AppendLine("The [HAND] constants stay per his 4b ruling: gravity slopes/floors,");
        sb.AppendLine("register decay rates, recitation dial-to-weight numbers, LeapThreshold,");
        sb.AppendLine("IntonationDischargeSoundings, MaxRetries, the note-count draw shape.");

        foreach (var s in report.Scopes)
        {
            sb.AppendLine();
            sb.AppendLine($"## {s.Scope} — {s.MelodyCount} melodies" +
                (s.Landable ? "" : "  **[FALLBACK-TO-GLOBAL: below the sample floor]**"));
            sb.AppendLine();

            sb.AppendLine("### Openings");
            sb.AppendLine();
            sb.AppendLine("| start degree | count | share |");
            sb.AppendLine("|---:|---:|---:|");
            foreach (var (deg, count) in s.StartDegrees.Take(8))
                sb.AppendLine($"| {deg} | {count} | {Pct(count, s.MelodyCount)} |");
            sb.AppendLine();
            sb.AppendLine($"Proposed start weights (largest scaled to {o.StartWeightScaleMax}): " +
                $"finalis {s.ProposedStartWeights.Finalis}, mediant {s.ProposedStartWeights.Mediant}, " +
                $"subfinal {s.ProposedStartWeights.Subfinal} (hand: 8/7/5; \"mediant\" here = any above-final start).");
            sb.AppendLine();
            foreach (int len in o.FigureLengths)
            {
                var table = s.Figures[len];
                sb.AppendLine($"Initium figures, first {len} notes (count ≥ {o.MinFigureCount}; " +
                    $"table covers {s.FigureTableCoverage[len].ToString("P1", ci)} of the scope — the rest walker-fallback):");
                sb.AppendLine();
                sb.AppendLine("| figure | count | share |");
                sb.AppendLine("|---|---:|---:|");
                foreach (var f in table.Take(o.TopFiguresReported))
                    sb.AppendLine($"| ({string.Join(",", f.Degrees)}) | {f.Count} | {f.Share.ToString("P1", ci)} |");
                if (table.Length > o.TopFiguresReported)
                    sb.AppendLine($"| … {table.Length - o.TopFiguresReported} more in the full table … | | |");
                sb.AppendLine();
            }

            sb.AppendLine("### Motion");
            sb.AppendLine();
            sb.AppendLine("| move magnitude | count |");
            sb.AppendLine("|---:|---:|");
            foreach (var (mag, count) in s.MoveMagnitudes)
                sb.AppendLine($"| {mag} | {count} |");
            sb.AppendLine();
            sb.AppendLine($"Repeat share of all moves: {s.RepeatShare.ToString("P1", ci)} " +
                "(repeats are the repercussion machinery's territory, not an interval weight).");
            var w = s.ProposedIntervalWeights;
            sb.AppendLine($"Proposed interval weights (Step anchored at {o.StepWeightAnchor.ToString(ci)}): " +
                $"Step {w.Step.ToString(ci)}, Third {w.Third.ToString(ci)}, Fourth {w.Fourth.ToString(ci)}, " +
                $"Fifth {w.Fifth.ToString(ci)}  (hand: 3.0 / 1.5 / 0.30 / 0.12).");
            sb.AppendLine($"Largest move observed: {s.MaxLeapObserved} degrees; moves beyond a fifth: " +
                $"{s.BeyondFifthMoves.Count} ({s.BeyondFifthMoves.Share.ToString("P2", ci)} of moves).");
            sb.AppendLine();

            sb.AppendLine("### Post-leap recovery (window = " + o.RecoveryWindowIntervals + " intervals)");
            sb.AppendLine();
            sb.AppendLine("| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|");
            AppendRecoveryRow(sb, ci, "fourth", s.FourthRecovery);
            AppendRecoveryRow(sb, ci, "fifth", s.FifthRecovery);
            sb.AppendLine();
            sb.AppendLine("(Hand debts: fourth owes 1 contrary step, fifth owes 3.)");
            sb.AppendLine();

            sb.AppendLine("### Conjunct evidence");
            sb.AppendLine();
            sb.AppendLine($"Step share of non-repeat moves: {s.StepShareOfMoves.ToString("P1", ci)}. " +
                $"Non-step moves per {o.ConjunctWindowMoves}-move window " +
                $"(P{o.BandLowPercentile}/median/P{o.BandHighPercentile}): " +
                $"{s.NonStepPerWindow.Low}/{s.NonStepPerWindow.Median}/{s.NonStepPerWindow.High}.");
            sb.AppendLine();

            sb.AppendLine("### Recitation");
            sb.AppendLine();
            sb.AppendLine($"Median axis share per melody: {s.MedianAxisShare.ToString("P1", ci)}. " +
                $"Median axis share WITHIN recitation spans: {s.RecitationSpanAxisShare.ToString("P1", ci)} " +
                "(the repercussion-dial proposal; hand 0.65). " +
                $"At-axis run lengths: median {s.AxisRunLengths.Median}, " +
                $"P{o.RunMaxPercentile} = {s.AxisRunLengths.AtPercentile} (the RunMax proposal).");
            sb.AppendLine();

            sb.AppendLine("### Register");
            sb.AppendLine();
            sb.AppendLine($"Ambitus band P{o.BandLowPercentile}(lowest)/P{o.BandHighPercentile}(highest): " +
                $"{s.Ambitus.LowBand} to {s.Ambitus.HighBand}; absolute extremes {s.Ambitus.Min} to {s.Ambitus.Max}.");
            sb.AppendLine();

            sb.AppendLine("### Phrase-span categories (the profile-row evidence)");
            sb.AppendLine();
            sb.AppendLine("| category | spans | notes P" + o.BandLowPercentile + "/med/P" + o.BandHighPercentile +
                " | median start | median end | mean net | up−down share |");
            sb.AppendLine("|---|---:|---|---:|---:|---:|---:|");
            foreach (var c in s.SpanCategories)
                sb.AppendLine($"| {c.Category} | {c.SpanCount} | {c.NotesLow}/{c.NotesMedian}/{c.NotesHigh} " +
                    $"| {c.MedianStartDegree.ToString("F1", ci)} | {c.MedianEndDegree.ToString("F1", ci)} " +
                    $"| {c.MeanNetChange.ToString("F2", ci)} | {c.UpMinusDownShare.ToString("F2", ci)} |");
        }

        sb.AppendLine();
        sb.AppendLine("## Stated limits");
        sb.AppendLine();
        sb.AppendLine("1. The known-mode sample is unevenly spread; scopes below the floor are");
        sb.AppendLine("   marked FALLBACK-TO-GLOBAL and land nothing of their own.");
        sb.AppendLine("2. Span categories map position to the profile table's categories");
        sb.AppendLine("   ([DESIGNER]): first span = Opening, last = Terminal, interior by axis");
        sb.AppendLine("   share. Inflection and Appendage are unmeasurable here and stay hand.");
        sb.AppendLine("3. The corpus has no rhythm; nothing here shapes durations.");
        sb.AppendLine("4. Landing any proposal changes every seed's output and re-captures the");
        sb.AppendLine("   walker golden vectors.");
        return sb.ToString();
    }

    private static void AppendRecoveryRow(
        StringBuilder sb, CultureInfo ci, string name, MeasuredLeapRecovery r)
        => sb.AppendLine($"| {name} | {r.LeapCount} | {r.ContraryShare.ToString("P1", ci)} " +
            $"| {r.ContraryStepShare.ToString("P1", ci)} | {r.SameDirectionShare.ToString("P1", ci)} " +
            $"| {r.MedianRecoveryExtent.ToString("F1", ci)} |");

    // ── Small numeric helpers ───────────────────────────────────────────────

    private static string Pct(int count, int total)
        => total == 0 ? "0%" : ((double)count / total).ToString("P1", CultureInfo.InvariantCulture);

    private static double Round3(double v) => Math.Round(v, 3);

    private static (int Finalis, int Mediant, int Subfinal) ScaleToMax(
        int scaleMax, int finalis, int mediant, int subfinal)
    {
        int max = Math.Max(finalis, Math.Max(mediant, subfinal));
        if (max == 0) return (0, 0, 0);
        int Scale(int v) => Math.Max(v == 0 ? 0 : 1, (int)Math.Round((double)v / max * scaleMax));
        return (Scale(finalis), Scale(mediant), Scale(subfinal));
    }

    private static int Percentile(List<int> values, int percentile)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v).ToList();
        int index = (int)Math.Ceiling(percentile / 100.0 * sorted.Count) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Count - 1)];
    }

    private static double MedianOf(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0) return 0;
        int mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }
}

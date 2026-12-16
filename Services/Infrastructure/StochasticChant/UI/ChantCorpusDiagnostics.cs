using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Infrastructure.StochasticChant.UI
{
    internal static class ChantCorpusDiagnostics
    {
        public static string DescribeLeapDefaultsForAllModes()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return "Cantus corpus not available.";

            var stats = CantusLeapStatisticsExtractor.Compute(corpus);
            if (stats.Count == 0)
                return "Cantus corpus available, but no mode stats computed.";

            var lines = new System.Collections.Generic.List<string>();
            for (int mode = 1; mode <= 8; mode++)
            {
                stats.TryGetValue(mode, out var s);
                var p = CorpusDerivedLeapPolicyProvider.GetForModeOrFallback(mode);

                if (s == null)
                {
                    lines.Add($"Mode {mode}: (no corpus stats) MaxLeap={p.MaxAllowedLeapSize} Small={p.SmallLeapPenalty:0.00} Med={p.MediumLeapPenalty:0.00} Large={p.LargeLeapPenalty:0.00} Unhealed={p.UnhealedLeapPenalty:0.00} ConsAllowed={p.ConsecutiveLeapAllowed} ConsBase={p.ConsecutiveLeapBasePenalty:0.00}");
                    continue;
                }

                lines.Add(
                    $"Mode {mode}: leaps={s.LeapRate:P1} cons={s.ConsecutiveLeapRate:P1} healed={s.HealedLeapRate:P1} p95={s.P95AbsStep} maxObs={s.MaxAbsStepObserved} | " +
                    $"MaxLeap={p.MaxAllowedLeapSize} Small={p.SmallLeapPenalty:0.00} Med={p.MediumLeapPenalty:0.00} Large={p.LargeLeapPenalty:0.00} Unhealed={p.UnhealedLeapPenalty:0.00} HealedBonus={p.HealedLeapBonus:0.00} ConsAllowed={p.ConsecutiveLeapAllowed} ConsBase={p.ConsecutiveLeapBasePenalty:0.00} RelaxedHeal={p.RelaxedHealingAllowed}");
            }

            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>
        /// For each mode, computes distance-from-final distributions at offsets -6..0 (0 is final=0).
        /// </summary>
        public static string DescribeTailDistanceFromFinalPerMode()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return "Cantus corpus not available.";

            var melodies = corpus.Melodies;
            if (melodies.IsDefaultOrEmpty)
                return "Cantus corpus available, but no melodies present.";

            int[] offsets = { -6, -5, -4, -3, -2, -1, 0 };

            var lines = new List<string>
            {
                "Tail distance-from-final distributions per mode (RelativeSteps)",
                "Offsets from end: 0=final, -1=last note before final, etc.",
                string.Empty
            };

            for (int mode = 1; mode <= 8; mode++)
            {
                var modeMelodies = melodies.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty && m.RelativeSteps.Length >= offsets.Length).ToArray();
                if (modeMelodies.Length == 0)
                {
                    lines.Add($"Mode {mode}: (no melodies long enough)");
                    lines.Add(string.Empty);
                    continue;
                }

                lines.Add($"Mode {mode}: melodies={modeMelodies.Length}");

                foreach (int offset in offsets)
                {
                    var hist = new Dictionary<int, int>();
                    int total = 0;

                    foreach (var m in modeMelodies)
                    {
                        var steps = m.RelativeSteps;
                        int idx = steps.Length + offset;
                        if (offset == 0)
                        {
                            const int degValFinal = 0;
                            hist[degValFinal] = hist.TryGetValue(degValFinal, out var c0) ? c0 + 1 : 1;
                            total++;
                            continue;
                        }

                        if (idx < 0 || idx >= steps.Length) continue;
                        int degVal = steps[idx]; // distance from final
                        if (!hist.TryGetValue(degVal, out var c)) c = 0;
                        hist[degVal] = c + 1;
                        total++;
                    }

                    lines.Add($"  Offset {offset}: samples={total}");
                    if (total == 0)
                    {
                        lines.Add("    (no data)");
                        continue;
                    }

                    var top = hist
                        .OrderByDescending(kvp => kvp.Value)
                        .ThenBy(kvp => kvp.Key)
                        .Take(6)
                        .ToArray();

                    lines.Add("    Top distances (probability):");
                    foreach (var kvp in top)
                    {
                        double p = (double)kvp.Value / total;
                        lines.Add($"      {kvp.Key,3}: {kvp.Value,6} ({p:P2})");
                    }

                    var allParts = hist.OrderBy(kvp => kvp.Key).Select(kvp =>
                    {
                        double p = (double)kvp.Value / total;
                        return $"{kvp.Key}={kvp.Value}({p:P2})";
                    });
                    lines.Add("    Full histogram: " + string.Join(", ", allParts));
                }

                lines.Add(string.Empty);
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static Dictionary<int, int> BuildOffsetHistogramForMode(CantusMelodyCorpus corpus, int mode, int offset)
        {
            var hist = new Dictionary<int, int>();
            var melodies = corpus.Melodies.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty && m.RelativeSteps.Length > Math.Abs(offset)).ToArray();
            foreach (var m in melodies)
            {
                var steps = m.RelativeSteps;
                int idx = steps.Length + offset;
                if (idx < 0 || idx >= steps.Length) continue;
                int deg = steps[idx];
                if (!hist.TryGetValue(deg, out var c)) c = 0;
                hist[deg] = c + 1;
            }
            return hist;
        }

        private static int SampleDegree(Dictionary<int, int> hist, Random rng)
        {
            if (hist.Count == 0) return 0;
            int total = hist.Values.Sum();
            int ticket = rng.Next(1, total + 1);
            int acc = 0;
            foreach (var kvp in hist.OrderByDescending(kvp => kvp.Value))
            {
                acc += kvp.Value;
                if (ticket <= acc) return kvp.Key;
            }
            return hist.First().Key;
        }

        private static int StepTowardFinal(int current, int prevIntervalAbs, Random rng)
        {
            // Allowed deltas; prefer small steps; forbid consecutive leaps
            int[] deltas = prevIntervalAbs >= 2 ? new[] { -1, 0, 1 } : new[] { -1, 0, 1, -2, 2 };
            // Bias toward moving toward 0
            var weighted = new List<int>();
            foreach (int d in deltas)
            {
                int next = current + d;
                // Always force last note handled by caller
                int weight = d == 0 ? 2 : (Math.Sign(-current) == Math.Sign(d) ? 3 : 1);
                for (int i = 0; i < weight; i++) weighted.Add(d);
            }
            int chosenDelta = weighted.Count == 0 ? 0 : weighted[rng.Next(weighted.Count)];
            return current + chosenDelta;
        }

        /// <summary>
        /// Samples a 4-note cadential ending for the given mode using the offset -4 histogram and simple step constraints.
        /// </summary>
        public static int[] SampleProbabilisticCadenceForMode(int mode, int seed = 12345)
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return Array.Empty<int>();

            var hist = BuildOffsetHistogramForMode(corpus, mode, offset: -4);
            var rng = new Random(seed + mode);

            int dMinus4 = SampleDegree(hist, rng);
            var result = new int[4];
            result[0] = dMinus4;

            int prev = dMinus4;
            int prevIntervalAbs = 0;
            // positions: -3, -2, -1 (last forced to 0)
            for (int i = 1; i < 3; i++)
            {
                int next = StepTowardFinal(prev, prevIntervalAbs, rng);
                int interval = next - prev;
                // Enforce max third
                if (Math.Abs(interval) > 2)
                {
                    next = prev + Math.Sign(interval) * 2;
                    interval = next - prev;
                }
                result[i] = next;
                prevIntervalAbs = Math.Abs(interval);
                prev = next;
            }

            // last note is the final (0)
            result[3] = 0;
            return result;
        }

        public static string DescribeProbabilisticCadenceSamples(int seed = 12345)
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return "Cantus corpus not available.";

            var lines = new List<string> { "Sampled cadential endings per mode (len=4, tail-prob driven)" };
            for (int mode = 1; mode <= 8; mode++)
            {
                var seq = SampleProbabilisticCadenceForMode(mode, seed);
                if (seq.Length == 0)
                {
                    lines.Add($"Mode {mode}: (no data)");
                    continue;
                }
                lines.Add($"Mode {mode}: {string.Join(",", seq)}");
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static Dictionary<int, Dictionary<int, int>> BuildDistanceTablesPerMode(CantusMelodyCorpus corpus, int[] offsets)
        {
            var perMode = new Dictionary<int, Dictionary<int, int>>();
            for (int mode = 1; mode <= 8; mode++)
            {
                var table = new Dictionary<int, int>(); // key: (offset<<16)|degree
                var melodies = corpus.Melodies.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty && m.RelativeSteps.Length >= offsets.Length).ToArray();
                foreach (var m in melodies)
                {
                    var steps = m.RelativeSteps;
                    foreach (var off in offsets)
                    {
                        int idx = steps.Length + off;
                        int degVal = off == 0 ? 0 : (idx >= 0 && idx < steps.Length ? steps[idx] : 0);
                        int key = (off << 16) ^ (degVal & 0xFFFF);
                        table[key] = table.TryGetValue(key, out var c) ? c + 1 : 1;
                    }
                }
                perMode[mode] = table;
            }
            return perMode;
        }

        private static int SampleFromDistanceTable(Dictionary<int, int> table, int offset, Random rng)
        {
            var filtered = table.Where(kvp => (kvp.Key >> 16) == offset).ToArray();
            if (filtered.Length == 0) return 0;
            int total = filtered.Sum(kvp => kvp.Value);
            int ticket = rng.Next(1, total + 1);
            int acc = 0;
            foreach (var kvp in filtered.OrderByDescending(k => k.Value))
            {
                acc += kvp.Value;
                if (ticket <= acc)
                    return (short)(kvp.Key & 0xFFFF);
            }
            return (short)(filtered[0].Key & 0xFFFF);
        }

        private static int[] SampleBackwardCadenceFromDistanceTables(int mode, int seed)
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return Array.Empty<int>();

            int[] offsets = { -6, -5, -4, -3, -2, -1, 0 };
            var perModeTables = BuildDistanceTablesPerMode(corpus, offsets);
            if (!perModeTables.TryGetValue(mode, out var table) || table.Count == 0)
                return Array.Empty<int>();

            var rng = new Random(seed + mode * 31);
            var degrees = new int[offsets.Length];
            degrees[^1] = 0; // final

            int prev = 0;
            int prevIntervalAbs = 0;
            for (int i = offsets.Length - 2; i >= 0; i--)
            {
                int off = offsets[i];
                int sampled = SampleFromDistanceTable(table, off, rng);
                // constrain relative to prev (working backward but evaluate interval magnitude)
                int interval = sampled - prev;
                if (Math.Abs(interval) > 2)
                {
                    sampled = prev + Math.Sign(interval) * 2;
                    interval = sampled - prev;
                }
                if (prevIntervalAbs >= 2 && Math.Abs(interval) >= 2)
                {
                    sampled = prev; // force non-leap if prior was leap
                    interval = 0;
                }
                degrees[i] = sampled;
                prevIntervalAbs = Math.Abs(interval);
                prev = sampled;
            }

            return degrees.Skip(offsets.Length - 4).ToArray(); // return last 4 notes (closest to final)
        }

        public static string DescribeBackwardDistanceCadenceSamples(int seed = 54321)
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return "Cantus corpus not available.";

            var lines = new List<string> { "Sampled cadences via distance-from-final tables (4-note endings)" };
            for (int mode = 1; mode <= 8; mode++)
            {
                var seq = SampleBackwardCadenceFromDistanceTables(mode, seed);
                if (seq.Length == 0)
                {
                    lines.Add($"Mode {mode}: (no data)");
                    continue;
                }
                lines.Add($"Mode {mode}: {string.Join(",", seq)}");
            }
            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>
        /// For each mode, computes degree occurrence probabilities at tail offsets (-5, -4, -3, -1).
        /// Offsets are indexed from the end (last note = -1).
        /// </summary>
        public static string DescribeTailDegreeProbabilitiesPerMode()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return "Cantus corpus not available.";

            var melodies = corpus.Melodies;
            if (melodies.IsDefaultOrEmpty)
                return "Cantus corpus available, but no melodies present.";

            int[] offsets = { -5, -4, -3, -1 };

            var lines = new List<string>
            {
                "Tail degree probabilities per mode (RelativeSteps)",
                "Offsets are from the end: -1 = last note, -3 = third from end, etc.",
                string.Empty
            };

            for (int mode = 1; mode <= 8; mode++)
            {
                var modeMelodies = melodies.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty && m.RelativeSteps.Length >= offsets.Max(Math.Abs)).ToArray();
                if (modeMelodies.Length == 0)
                {
                    lines.Add($"Mode {mode}: (no melodies long enough)");
                    lines.Add(string.Empty);
                    continue;
                }

                lines.Add($"Mode {mode}: melodies={modeMelodies.Length}");

                foreach (int offset in offsets)
                {
                    var hist = new Dictionary<int, int>();
                    int total = 0;

                    foreach (var m in modeMelodies)
                    {
                        var steps = m.RelativeSteps;
                        int idx = steps.Length + offset; // offset is negative
                        if (idx < 0 || idx >= steps.Length) continue;
                        int deg = steps[idx];
                        if (!hist.TryGetValue(deg, out var c)) c = 0;
                        hist[deg] = c + 1;
                        total++;
                    }

                    lines.Add($"  Offset {offset}: samples={total}");
                    if (total == 0)
                    {
                        lines.Add("    (no data)");
                        continue;
                    }

                    var top = hist
                        .OrderByDescending(kvp => kvp.Value)
                        .ThenBy(kvp => kvp.Key)
                        .Take(6)
                        .ToArray();

                    lines.Add("    Top degrees (probability):");
                    foreach (var kvp in top)
                    {
                        double p = (double)kvp.Value / total;
                        lines.Add($"      {kvp.Key,3}: {kvp.Value,6} ({p:P2})");
                    }

                    var allParts = hist.OrderBy(kvp => kvp.Key).Select(kvp =>
                    {
                        double p = (double)kvp.Value / total;
                        return $"{kvp.Key}={kvp.Value}({p:P2})";
                    });
                    lines.Add("    Full histogram: " + string.Join(", ", allParts));
                }

                lines.Add(string.Empty);
            }

            return string.Join(Environment.NewLine, lines);
        }

        public static string DescribeTopFinalFourNotePatternsPerMode(int topN = 6)
        {
            if (topN < 1)
                return "Top N must be >= 1.";

            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return "Cantus corpus not available.";

            var melodies = corpus.Melodies;
            if (melodies.IsDefaultOrEmpty)
                return "Cantus corpus available, but no melodies present.";

            var lines = new List<string>
            {
                $"Top {topN} final 4-note patterns per mode (RelativeSteps)"
            };

            for (int mode = 1; mode <= 8; mode++)
            {
                var modeMelodies = melodies.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty && m.RelativeSteps.Length >= 4).ToArray();
                if (modeMelodies.Length == 0)
                {
                    lines.Add($"Mode {mode}: (no melodies with >=4 notes)");
                    lines.Add(string.Empty);
                    continue;
                }

                var counts = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var melody in modeMelodies)
                {
                    var steps = melody.RelativeSteps;
                    var last4 = steps[^4..];
                    string key = string.Join(',', last4);
                    if (!counts.TryGetValue(key, out var c)) c = 0;
                    counts[key] = c + 1;
                }

                var ordered = counts
                    .OrderByDescending(kvp => kvp.Value)
                    .ThenBy(kvp => kvp.Key)
                    .Take(topN)
                    .ToArray();

                lines.Add($"Mode {mode}: melodies={modeMelodies.Length}");
                foreach (var kvp in ordered)
                {
                    lines.Add($"  {kvp.Key}  (count={kvp.Value})");
                }
                lines.Add(string.Empty);
            }

            return string.Join(Environment.NewLine, lines);
        }

        public static string DescribeAmbitusStatisticsPerMode(int histogramClamp = 24)
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return "Cantus corpus not available.";

            var melodies = corpus.Melodies;
            if (melodies.IsDefaultOrEmpty)
                return "Cantus corpus available, but no melodies present.";

            var lines = new System.Collections.Generic.List<string>
            {
                "Cantus ambitus analysis (RelativeSteps), per mode"
            };

            for (int mode = 1; mode <= 8; mode++)
            {
                var modeMelodies = melodies.Where(m => m.Mode == mode).ToArray();
                if (modeMelodies.Length == 0)
                {
                    lines.Add($"Mode {mode}: (no melodies)");
                    lines.Add(string.Empty);
                    continue;
                }

                int total = 0;
                int skippedTooShort = 0;

                var minHist = new System.Collections.Generic.Dictionary<int, int>();
                var maxHist = new System.Collections.Generic.Dictionary<int, int>();
                var spanHist = new System.Collections.Generic.Dictionary<int, int>();

                var mins = new System.Collections.Generic.List<int>(modeMelodies.Length);
                var maxs = new System.Collections.Generic.List<int>(modeMelodies.Length);
                var spans = new System.Collections.Generic.List<int>(modeMelodies.Length);

                foreach (var m in modeMelodies)
                {
                    var steps = m.RelativeSteps;
                    if (steps.IsDefaultOrEmpty)
                    {
                        skippedTooShort++;
                        continue;
                    }

                    total++;

                    int min = steps[0];
                    int max = steps[0];
                    for (int i = 1; i < steps.Length; i++)
                    {
                        int v = steps[i];
                        if (v < min) min = v;
                        if (v > max) max = v;
                    }

                    int span = max - min;

                    mins.Add(min);
                    maxs.Add(max);
                    spans.Add(span);

                    AddToHistogram(minHist, ClampHist(min, histogramClamp));
                    AddToHistogram(maxHist, ClampHist(max, histogramClamp));
                    AddToHistogram(spanHist, ClampHist(span, histogramClamp));
                }

                if (total == 0)
                {
                    lines.Add($"Mode {mode}: no valid melodies (skipped={skippedTooShort})");
                    lines.Add(string.Empty);
                    continue;
                }

                lines.Add($"Mode {mode}: melodies={total} (skipped empty: {skippedTooShort})");
                lines.Add($"  Min(RelativeSteps): p05={Percentile(mins, 0.05):0}, p50={Percentile(mins, 0.50):0}, p95={Percentile(mins, 0.95):0}");
                lines.Add($"  Max(RelativeSteps): p05={Percentile(maxs, 0.05):0}, p50={Percentile(maxs, 0.50):0}, p95={Percentile(maxs, 0.95):0}");
                lines.Add($"  Ambitus span (max-min): p05={Percentile(spans, 0.05):0}, p50={Percentile(spans, 0.50):0}, p95={Percentile(spans, 0.95):0}");
                lines.Add("  Min histogram (clamped):");
                lines.Add("  " + Histogram(minHist));
                lines.Add("  Max histogram (clamped):");
                lines.Add("  " + Histogram(maxHist));
                lines.Add("  Span histogram (clamped):");
                lines.Add("  " + Histogram(spanHist));
                lines.Add(string.Empty);
            }

            return string.Join(Environment.NewLine, lines);
        }

        public static string DescribeEndingLast12Statistics(int windowSize = 12)
        {
            if (windowSize < 2)
                return "Window size must be >= 2.";

            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return "Cantus corpus not available.";

            var melodies = corpus.Melodies;
            if (melodies.IsDefaultOrEmpty)
                return "Cantus corpus available, but no melodies present.";

            int total = 0;
            int skippedTooShort = 0;

            int endsOnFinal = 0;
            int last12MaxAtLastIndex = 0;
            int last12MaxAtFirstIndex = 0;
            int last12MostlyDescending = 0;
            int last12HasHighAtOrAbove7 = 0;
            int last12HasHighAtOrAbove8 = 0;

            var maxDegreeHistogram = new System.Collections.Generic.Dictionary<int, int>();
            var argmaxIndexHistogram = new System.Collections.Generic.Dictionary<int, int>();

            foreach (var m in melodies)
            {
                var steps = m.RelativeSteps;
                if (steps.IsDefaultOrEmpty || steps.Length < windowSize)
                {
                    skippedTooShort++;
                    continue;
                }

                total++;

                int start = steps.Length - windowSize;
                var last = steps[start..];

                if (steps[^1] == 0)
                    endsOnFinal++;

                int max = last[0];
                int argmax = 0;
                for (int i = 1; i < last.Length; i++)
                {
                    if (last[i] > max)
                    {
                        max = last[i];
                        argmax = i;
                    }
                }

                if (max >= 7) last12HasHighAtOrAbove7++;
                if (max >= 8) last12HasHighAtOrAbove8++;

                if (argmax == 0) last12MaxAtFirstIndex++;
                if (argmax == last.Length - 1) last12MaxAtLastIndex++;

                if (!maxDegreeHistogram.TryGetValue(max, out var mc)) mc = 0;
                maxDegreeHistogram[max] = mc + 1;

                if (!argmaxIndexHistogram.TryGetValue(argmax, out var ac)) ac = 0;
                argmaxIndexHistogram[argmax] = ac + 1;

                int downSteps = 0;
                int nonDownSteps = 0;
                for (int i = 1; i < last.Length; i++)
                {
                    if (last[i] < last[i - 1]) downSteps++;
                    else nonDownSteps++;
                }

                if (downSteps >= nonDownSteps)
                    last12MostlyDescending++;
            }

            if (total == 0)
                return $"No melodies long enough for windowSize={windowSize}. Skipped={skippedTooShort}.";

            string RateLine(string label, int k)
            {
                var (lo, hi) = Wilson95(k, total);
                double p = (double)k / total;
                return $"{label}: {k}/{total} = {p:P1} (95% CI {lo:P1}..{hi:P1})";
            }

            var lines = new System.Collections.Generic.List<string>
            {
                $"Cantus ending analysis (RelativeSteps), windowSize={windowSize}",
                $"Total melodies analyzed: {total} (skipped too short: {skippedTooShort})",
                RateLine("Ends on final (last degree == 0)", endsOnFinal),
                RateLine($"Max(last {windowSize}) >= 7", last12HasHighAtOrAbove7),
                RateLine($"Max(last {windowSize}) >= 8", last12HasHighAtOrAbove8),
                RateLine("Argmax at first position in window", last12MaxAtFirstIndex),
                RateLine("Argmax at last position in window", last12MaxAtLastIndex),
                RateLine("Mostly descending steps in window (down >= non-down)", last12MostlyDescending),
                "",
                "Max degree histogram (within window):",
                Histogram(maxDegreeHistogram),
                "",
                "Argmax index histogram (0=start of window):",
                Histogram(argmaxIndexHistogram)
            };

            return string.Join(Environment.NewLine, lines);
        }

        private static (double lo, double hi) Wilson95(int k, int n)
        {
            if (n <= 0) return (0, 0);
            const double z = 1.959963984540054; // 95%
            double phat = (double)k / n;
            double denom = 1.0 + (z * z) / n;
            double center = (phat + (z * z) / (2.0 * n)) / denom;
            double half = (z * Math.Sqrt((phat * (1.0 - phat) / n) + (z * z) / (4.0 * n * n))) / denom;
            double lo = Math.Max(0.0, center - half);
            double hi = Math.Min(1.0, center + half);
            return (lo, hi);
        }

        private static string Histogram(System.Collections.Generic.Dictionary<int, int> hist)
        {
            if (hist.Count == 0) return "(none)";
            var keys = hist.Keys.OrderBy(k => k).ToArray();
            var parts = keys.Select(k => $"{k}={hist[k]}");
            return string.Join(", ", parts);
        }

        private static int ClampHist(int value, int clamp)
        {
            if (clamp <= 0)
                return value;
            if (value < -clamp)
                return -clamp;
            if (value > clamp)
                return clamp;
            return value;
        }

        private static void AddToHistogram(System.Collections.Generic.Dictionary<int, int> hist, int key)
        {
            if (!hist.TryGetValue(key, out var c)) c = 0;
            hist[key] = c + 1;
        }

        private static double Percentile(System.Collections.Generic.List<int> values, double p)
        {
            if (values == null || values.Count == 0)
                return 0;

            if (p <= 0) return values.Min();
            if (p >= 1) return values.Max();

            values.Sort();
            double idx = (values.Count - 1) * p;
            int lo = (int)Math.Floor(idx);
            int hi = (int)Math.Ceiling(idx);
            if (lo == hi) return values[lo];

            double t = idx - lo;
            return (values[lo] * (1.0 - t)) + (values[hi] * t);
        }

        /// <summary>
        /// Computes degree frequency statistics from the corpus, per mode.
        /// This reveals how often the dominant (and other degrees) appear statistically.
        /// </summary>
        public static string DescribeDegreeFrequencyStatistics()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null)
                return "Cantus corpus not available.";

            var melodies = corpus.Melodies;
            if (melodies.IsDefaultOrEmpty)
                return "Cantus corpus available, but no melodies present.";

            var lines = new System.Collections.Generic.List<string>
            {
                "Cantus degree frequency analysis (RelativeSteps), per mode",
                "Degrees are relative to Final (0). Dominant typically = 5 for auth. modes.",
                ""
            };

            // Expected dominant by mode (from Gregorian theory):
            // Mode 1 (Dorian auth): dom=5   Mode 2 (Hypodorian): dom=5
            // Mode 3 (Phrygian auth): dom=-3 or -2  Mode 4: dom=-3
            // Mode 5 (Lydian auth): dom=5   Mode 6: dom=5
            // Mode 7 (Mixolydian auth): dom=5   Mode 8: dom=5
            var expectedDominant = new System.Collections.Generic.Dictionary<int, int>
            {
                { 1, 5 }, { 2, 5 }, { 3, -3 }, { 4, -3 },
                { 5, 5 }, { 6, 5 }, { 7, 5 }, { 8, 5 }
            };

            for (int mode = 1; mode <= 8; mode++)
            {
                var modeMelodies = melodies.Where(m => m.Mode == mode).ToArray();
                if (modeMelodies.Length == 0)
                {
                    lines.Add($"Mode {mode}: (no melodies)");
                    lines.Add(string.Empty);
                    continue;
                }

                int totalNotes = 0;
                var degreeFreq = new System.Collections.Generic.Dictionary<int, int>();

                foreach (var m in modeMelodies)
                {
                    var steps = m.RelativeSteps;
                    if (steps.IsDefaultOrEmpty)
                        continue;

                    foreach (int deg in steps)
                    {
                        totalNotes++;
                        if (!degreeFreq.TryGetValue(deg, out var cnt)) cnt = 0;
                        degreeFreq[deg] = cnt + 1;
                    }
                }

                if (totalNotes == 0)
                {
                    lines.Add($"Mode {mode}: (no notes)");
                    lines.Add(string.Empty);
                    continue;
                }

                int dominant = expectedDominant.GetValueOrDefault(mode, 5);

                // Sort by degree and show frequency
                var sorted = degreeFreq.OrderBy(kvp => kvp.Key).ToArray();

                lines.Add($"Mode {mode}: melodies={modeMelodies.Length}, totalNotes={totalNotes}");
                lines.Add($"  Expected Dominant (reciting tone): degree {dominant}");

                // Show top 5 most frequent degrees
                var topDegrees = degreeFreq.OrderByDescending(kvp => kvp.Value).Take(5).ToArray();
                lines.Add("  Top 5 most frequent degrees:");
                foreach (var kvp in topDegrees)
                {
                    double pct = 100.0 * kvp.Value / totalNotes;
                    string marker = kvp.Key == dominant ? " <-- DOMINANT" : (kvp.Key == 0 ? " <-- FINAL" : "");
                    lines.Add($"    degree {kvp.Key,3}: {kvp.Value,6} ({pct:F1}%){marker}");
                }

                // Specifically show the dominant
                int domCount = degreeFreq.GetValueOrDefault(dominant, 0);
                double domPct = 100.0 * domCount / totalNotes;
                lines.Add($"  Dominant (degree {dominant}) appearance: {domCount}/{totalNotes} = {domPct:F1}%");

                // Full histogram (sorted by degree)
                lines.Add("  Full degree histogram:");
                var histParts = sorted.Select(kvp =>
                {
                    double pct = 100.0 * kvp.Value / totalNotes;
                    return $"{kvp.Key}={kvp.Value}({pct:F1}%)";
                });
                lines.Add("  " + string.Join(", ", histParts));
                lines.Add(string.Empty);
            }

            return string.Join(Environment.NewLine, lines);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed record CantusConstraintStatistics(
        int Mode,
        int MelodyCount,
        double SiteOscillationRate,
        double RepeatedPatternRate3To5,
        int SmoothHillP95Length,
        int DirectionalRunP95Length)
    {
        public bool IsAuthentic => Mode % 2 == 1;
    }

    public static class CantusConstraintStatisticsExtractor
    {
        public static IReadOnlyDictionary<int, CantusConstraintStatistics> Compute(CantusMelodyCorpus corpus)
        {
            if (corpus == null) throw new ArgumentNullException(nameof(corpus));

            return corpus.Melodies
                .Where(m => m.Mode is >= 1 and <= 8)
                .GroupBy(m => m.Mode)
                .ToDictionary(g => g.Key, g => ComputeForMode(g.Key, g));
        }

        private static CantusConstraintStatistics ComputeForMode(int mode, IEnumerable<CantusMelodyEntry> melodies)
        {
            int melodyCount = 0;

            long noteCount = 0;
            long siteOscCount = 0;
            long repeatedPatternCount = 0;

            var hillLengths = new List<int>();
            var runLengths = new List<int>();

            foreach (var m in melodies)
            {
                // Build degree sequence relative to final, then map to MIDI pitches for generalized metrics.
                // Use raw pitch indices for compatibility with existing corpus parsing.
                var rawSeq = CantusPitchExtractor.ExpandToPitchIndices(m.Raw);
                if (rawSeq.Count < 8) continue;

                melodyCount++;

                int final = rawSeq[^1];
                var deg = rawSeq.Select(p => p - final).ToArray();

                // Map degrees to MIDI pitches (final anchored at MIDI 60 for consistency across melodies).
                var midi = ModalPitchMapper.DegreesToMidiPitches(mode, deg, finalMidiPitch: 60).ToArray();

                noteCount += midi.Length;

                siteOscCount += CountSiteOscillations(midi);
                repeatedPatternCount += CountRepeatedTailPatterns(midi, minN: 3, maxN: 5);

                hillLengths.AddRange(ExtractSmoothHillLengths(midi));
                runLengths.AddRange(ExtractDirectionalRunLengths(midi));
            }

            double siteRate = noteCount > 0 ? (double)siteOscCount / noteCount : 0.0;
            double pattRate = noteCount > 0 ? (double)repeatedPatternCount / noteCount : 0.0;

            int hillP95 = PercentileInt(hillLengths, 0.95, fallback: 0);
            int runP95 = PercentileInt(runLengths, 0.95, fallback: 0);

            return new CantusConstraintStatistics(
                Mode: mode,
                MelodyCount: melodyCount,
                SiteOscillationRate: siteRate,
                RepeatedPatternRate3To5: pattRate,
                SmoothHillP95Length: hillP95,
                DirectionalRunP95Length: runP95);
        }

        private static long CountSiteOscillations(int[] deg)
        {
            long count = 0;

            // Count occurrences where a potential candidate would be rejected by WouldCreateOrContinueSiteOscillation.
            // That corresponds roughly to ABAB (A,B,A -> B) and A,B,A,C,A -> B/C.
            for (int i = 3; i < deg.Length; i++)
            {
                // ABAB detection: i-3,i-2,i-1 -> i
                int a = deg[i - 3];
                int b = deg[i - 2];
                int a2 = deg[i - 1];
                int cand = deg[i];
                if (a == a2 && cand == b && a != b)
                    count++;

                if (i >= 5)
                {
                    int a0 = deg[i - 5];
                    int b0 = deg[i - 4];
                    int a1 = deg[i - 3];
                    int c0 = deg[i - 2];
                    int a3 = deg[i - 1];
                    if (a0 == a1 && a0 == a3 && b0 != a0 && c0 != a0 && b0 != c0)
                    {
                        if (cand == b0 || cand == c0)
                            count++;
                    }
                }
            }

            return count;
        }

        private static long CountRepeatedTailPatterns(int[] deg, int minN, int maxN)
        {
            long count = 0;
            for (int i = 0; i < deg.Length; i++)
            {
                int tailEnd = i;
                for (int n = minN; n <= maxN; n++)
                {
                    int tailStart = tailEnd - n + 1;
                    if (tailStart < 0) continue;

                    // Only look one block back (immediately preceding, non-overlapping)
                    int prevStart = tailStart - n;
                    if (prevStart < 0) continue;

                    bool match = true;
                    for (int k = 0; k < n; k++)
                    {
                        if (deg[prevStart + k] != deg[tailStart + k])
                        {
                            match = false;
                            break;
                        }
                    }

                    if (match)
                    {
                        count++;
                        goto NextI;
                    }
                }

            NextI:
                ;
            }

            return count;
        }

        private static IEnumerable<int> ExtractDirectionalRunLengths(int[] melody)
        {
            if (melody.Length < 2) yield break;

            int currentLen = 1;
            int lastDir = 0;

            for (int i = 1; i < melody.Length; i++)
            {
                int dir = Math.Sign(melody[i] - melody[i - 1]);
                if (dir == 0)
                    continue;

                if (lastDir == 0)
                {
                    lastDir = dir;
                    currentLen = 2;
                    continue;
                }

                if (dir == lastDir)
                {
                    currentLen++;
                }
                else
                {
                    yield return currentLen;
                    lastDir = dir;
                    currentLen = 2;
                }
            }

            if (currentLen >= 2)
                yield return currentLen;
        }

        private static IEnumerable<int> ExtractSmoothHillLengths(int[] melody)
        {
            // Approximate: detect strict symmetric hills up then down in a constant step size returning to start.
            // Match the constraint filter definition.
            for (int end = 0; end < melody.Length; end++)
            {
                if (TryGetHillSpanEndingAt(melody, end, out int start, out int endIdx))
                    yield return endIdx - start + 1;
            }
        }

        private static bool TryGetHillSpanEndingAt(int[] seq, int endAtIndex, out int startIndex, out int endIndex)
        {
            startIndex = -1;
            endIndex = -1;

            if (endAtIndex < 6)
                return false;

            endIndex = endAtIndex;

            int stepDown = seq[endIndex] - seq[endIndex - 1];
            if (stepDown >= 0)
                return false;

            int stepSize = -stepDown;

            int peakIndex = endIndex - 1;
            while (peakIndex > 0 && (seq[peakIndex] - seq[peakIndex - 1]) == -stepSize)
                peakIndex--;

            int firstDescentIndex = peakIndex + 1;
            if (firstDescentIndex >= endIndex - 1)
                return false;

            int start = peakIndex;
            while (start > 0 && (seq[start] - seq[start - 1]) == stepSize)
                start--;

            startIndex = start;

            int ascendSteps = peakIndex - startIndex;
            int descentSteps = endIndex - peakIndex;
            if (ascendSteps < 3 || descentSteps < 3)
                return false;

            if (seq[endIndex] != seq[startIndex])
                return false;

            if (ascendSteps != descentSteps)
                return false;

            return true;
        }

        private static int PercentileInt(List<int> values, double percentile, int fallback)
        {
            if (values.Count == 0) return fallback;
            values.Sort();
            int idx = (int)Math.Round((values.Count - 1) * percentile);
            idx = Math.Clamp(idx, 0, values.Count - 1);
            return values[idx];
        }
    }
}

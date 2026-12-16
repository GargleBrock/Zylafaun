using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public static class CantusFunctionalSegmenter
    {
        public static bool TryAnalyze(int mode, IReadOnlyList<int> pitches, out ImmutableArray<CantusFunctionalSegment> segments)
        {
            try
            {
                segments = Analyze(mode, pitches);
                return true;
            }
            catch
            {
                segments = ImmutableArray<CantusFunctionalSegment>.Empty;
                return false;
            }
        }

        public static ImmutableArray<CantusFunctionalSegment> Analyze(int mode, IReadOnlyList<int> pitches)
        {
            if (mode < 1 || mode > 8) throw new ArgumentOutOfRangeException(nameof(mode));
            if (pitches == null) throw new ArgumentNullException(nameof(pitches));
            if (pitches.Count == 0) return ImmutableArray<CantusFunctionalSegment>.Empty;

            // Guard: avoid index math in cadence detection for extremely short melodies.
            if (pitches.Count < 2)
            {
                return ImmutableArray.Create(new CantusFunctionalSegment(
                    CantusFunctionalKind.Termination,
                    new PitchIndexRange(0, pitches.Count),
                    Confidence: 0.2));
            }

            int finalPitch = pitches[^1];

            // Identify a final cadence boundary near the end by finding the last strong "final" landing.
            int terminationStart = FindTerminationStart(pitches, finalPitch);

            // Identify one medial cadence boundary before the termination.
            int mediationEnd = FindMediationEnd(pitches, terminationStart, finalPitch);

            // Incipit is the opening up to the medial boundary.
            var segments = new List<CantusFunctionalSegment>(4);

            if (mediationEnd > 0)
            {
                segments.Add(new CantusFunctionalSegment(
                    CantusFunctionalKind.Incipit,
                    new PitchIndexRange(0, mediationEnd),
                    Confidence: 0.7));

                segments.Add(new CantusFunctionalSegment(
                    CantusFunctionalKind.Mediation,
                    new PitchIndexRange(mediationEnd, terminationStart),
                    Confidence: 0.6));
            }
            else
            {
                segments.Add(new CantusFunctionalSegment(
                    CantusFunctionalKind.Incipit,
                    new PitchIndexRange(0, terminationStart),
                    Confidence: 0.4));
            }

            segments.Add(new CantusFunctionalSegment(
                CantusFunctionalKind.Termination,
                new PitchIndexRange(terminationStart, pitches.Count),
                Confidence: 0.8));

            // Add melisma candidates as additional segments.
            foreach (var m in FindMelismaCandidates(mode, pitches, terminationStart))
                segments.Add(m);

            return segments
                .Where(s => s.Range.IsValid && s.Range.EndIndex <= pitches.Count && s.Range.Length > 0)
                .OrderBy(s => s.Range.StartIndex)
                .ThenBy(s => (int)s.Kind)
                .ToImmutableArray();
        }

        private static int FindTerminationStart(IReadOnlyList<int> pitches, int finalPitch)
        {
            int n = pitches.Count;
            if (n < 2) return 0;

            // Search backwards for a "final landing" (arrival on the final pitch preceded by small motion)
            int searchStart = Math.Max(1, n - 1);
            for (int i = searchStart; i >= 1; i--)
            {
                if (pitches[i] != finalPitch) continue;

                int interval = Math.Abs(pitches[i] - pitches[i - 1]);
                if (interval <= 2)
                {
                    // Start a little earlier to include the approach.
                    return Math.Max(0, i - 6);
                }
            }

            // Fallback: last quarter of the melody.
            return Math.Max(0, (int)Math.Floor(n * 0.75));
        }

        private static int FindMediationEnd(IReadOnlyList<int> pitches, int terminationStart, int finalPitch)
        {
            if (terminationStart <= 8)
                return 0;

            int n = pitches.Count;
            int windowEnd = Math.Max(0, terminationStart - 1);
            int windowStart = Math.Max(4, (int)Math.Floor(n * 0.2));

            // Score candidate cadence ends between windowStart and windowEnd.
            int bestIdx = 0;
            double bestScore = 0;

            for (int i = windowStart; i <= windowEnd; i++)
            {
                // Candidate must be a locally stable landing (repeat or stepwise settling).
                double score = CadenceScoreAt(pitches, i);

                // Penalize landing on the final itself for mediation (usually the final cadence).
                if (pitches[i] == finalPitch)
                    score *= 0.4;

                // Prefer later candidates (closer to termination) if scores are close.
                score += i * 1e-6;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            // Require some minimum separation.
            if (bestIdx <= 0) return 0;
            if (terminationStart - bestIdx < 6) return 0;

            // Return an end index (exclusive); push a bit forward to include the cadence pitch.
            return Math.Min(bestIdx + 1, terminationStart);
        }

        private static double CadenceScoreAt(IReadOnlyList<int> pitches, int idx)
        {
            // Heuristic cadence score:
            // - favors repeated pitch at idx
            // - favors stepwise approach into idx
            // - favors local minimum motion after idx (settling)
            int n = pitches.Count;
            if (idx <= 0 || idx >= n) return 0;

            double score = 0;

            if (idx + 1 < n && pitches[idx + 1] == pitches[idx])
                score += 1.0;

            int prevInt = Math.Abs(pitches[idx] - pitches[idx - 1]);
            if (prevInt <= 2) score += 0.8;
            if (prevInt == 0) score += 0.4;

            if (idx + 2 < n)
            {
                int nextInt1 = Math.Abs(pitches[idx + 1] - pitches[idx]);
                int nextInt2 = Math.Abs(pitches[idx + 2] - pitches[idx + 1]);
                if (nextInt1 <= 2 && nextInt2 <= 2) score += 0.5;
            }

            // Local range suppression in a short window (stable plateau)
            int w0 = Math.Max(0, idx - 3);
            int w1 = Math.Min(n - 1, idx + 3);
            int min = int.MaxValue;
            int max = int.MinValue;
            for (int i = w0; i <= w1; i++)
            {
                min = Math.Min(min, pitches[i]);
                max = Math.Max(max, pitches[i]);
            }
            int range = max - min;
            if (range <= 2) score += 0.6;
            else if (range <= 4) score += 0.2;

            return score;
        }

        private static IEnumerable<CantusFunctionalSegment> FindMelismaCandidates(int mode, IReadOnlyList<int> pitches, int terminationStart)
        {
            // High-level: find high-motion windows; mode-aware by lowering threshold for certain modes
            // (kept deliberately light-touch).
            int n = pitches.Count;
            if (n < 12) yield break;

            int window = 10;
            double motionThreshold = mode switch
            {
                1 or 2 => 7.0,
                3 or 4 => 6.5,
                _ => 6.0
            };

            for (int start = 0; start + window < n; start++)
            {
                int end = start + window;

                // Avoid labeling the termination itself as melisma; you can relax this later.
                if (start >= terminationStart) break;

                double motion = 0;
                int repeats = 0;
                for (int i = start + 1; i <= end; i++)
                {
                    int d = pitches[i] - pitches[i - 1];
                    motion += Math.Min(3, Math.Abs(d));
                    if (d == 0) repeats++;
                }

                motion += repeats * 0.25;

                if (motion >= motionThreshold)
                {
                    yield return new CantusFunctionalSegment(
                        CantusFunctionalKind.Melisma,
                        new PitchIndexRange(start, end + 1),
                        Confidence: Math.Min(1.0, 0.4 + (motion - motionThreshold) / 8.0));

                    // Skip ahead to avoid heavy overlap.
                    start += window / 2;
                }
            }
        }
    }
}

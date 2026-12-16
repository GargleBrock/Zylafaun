using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed class CantusHeuristicModeInferenceService : ICantusModeInferenceService
    {
        private readonly IReadOnlyDictionary<int, CantusModeFeatureModel> _models;

        public CantusHeuristicModeInferenceService(IReadOnlyDictionary<int, CantusModeStatistics> stats)
            : this(stats?.ToDictionary(k => k.Key, v => new CantusModeFeatureModel(
                Mode: v.Key,
                SampleCount: v.Value.MelodyCount,
                AmbitusLowRelative: v.Value.AmbitusLowRelative,
                AmbitusHighRelative: v.Value.AmbitusHighRelative,
                DominantRelative: v.Value.DominantRelative,
                DominantPresenceRate: 0.0,
                FinalRepeatRate: 0.0,
                DegreeFrequency: v.Value.DegreeFrequency))!)
        {
        }

        public CantusHeuristicModeInferenceService(IReadOnlyDictionary<int, CantusModeFeatureModel> models)
        {
            _models = models ?? throw new ArgumentNullException(nameof(models));
        }

        public CantusInferredMode? TryInferMode(string melodyId, string rawVolpiano)
        {
            if (string.IsNullOrWhiteSpace(rawVolpiano))
                return null;

            var pitches = CantusPitchExtractor.ExpandToPitchIndices(rawVolpiano);
            if (pitches.Count == 0)
                return null;

            int finalPitch = pitches[^1];
            int minPitch = pitches.Min();
            int maxPitch = pitches.Max();

            // Relative degrees around the final.
            var rel = pitches.Select(p => p - finalPitch).ToArray();
            var relDistinct = new HashSet<int>(rel);

            int ambLow = minPitch - finalPitch;
            int ambHigh = maxPitch - finalPitch;
            bool finalRepeat = pitches.Count >= 2 && pitches[^2] == finalPitch;

            // Incipit features (soft cues)
            var incipit = GetIncipitFeatures(rel, take: 10);

            // Local histogram over relative degrees (smoothed).
            var localCounts = new Dictionary<int, int>();
            foreach (var r in rel)
            {
                if (localCounts.TryGetValue(r, out var c)) localCounts[r] = c + 1;
                else localCounts[r] = 1;
            }

            var scores = new double[9];
            for (int mode = 1; mode <= 8; mode++)
            {
                if (!_models.TryGetValue(mode, out var m) || !m.IsUsable)
                {
                    scores[mode] = double.NegativeInfinity;
                    continue;
                }

                double score = 0;

                // Ambitus fit: penalize being outside learned bounds.
                if (ambLow < m.AmbitusLowRelative) score -= (m.AmbitusLowRelative - ambLow) * 0.8;
                else score += 0.3;

                if (ambHigh > m.AmbitusHighRelative) score -= (ambHigh - m.AmbitusHighRelative) * 0.8;
                else score += 0.3;

                // Dominant presence: if expected dominant degree present, reward.
                if (m.DominantRelative != 0 && relDistinct.Contains(m.DominantRelative))
                    score += 1.2;

                // Final repeat: weak cue.
                if (finalRepeat)
                    score += 0.2 + 0.6 * m.FinalRepeatRate;

                // Incipit cues derived from Modes other Properties.txt
                score += ScoreIncipit(mode, incipit);

                // Distribution similarity: compare local degree distribution to corpus model.
                double distScore = 0;
                int totalLocal = rel.Length;
                if (totalLocal > 0)
                {
                    const double alpha = 0.5;
                    int vocab = Math.Max(1, m.DegreeFrequency.Count);

                    foreach (var (deg, count) in localCounts)
                    {
                        double pLocal = count / (double)totalLocal;

                        double pModel = m.DegreeFrequency.TryGetValue(deg, out var p) ? p : 0.0;
                        pModel = (pModel + alpha * (1.0 / vocab)) / (1.0 + alpha);

                        distScore += pLocal * Math.Log(Math.Max(1e-9, pModel));
                    }
                }
                score += distScore * 3.0;

                scores[mode] = score;
            }

            int bestMode = 0;
            double bestScore = double.NegativeInfinity;
            for (int mode = 1; mode <= 8; mode++)
            {
                if (scores[mode] > bestScore)
                {
                    bestScore = scores[mode];
                    bestMode = mode;
                }
            }

            if (bestMode == 0 || double.IsNegativeInfinity(bestScore))
                return null;

            const double temperature = 1.25;
            double max = scores.Where(s => !double.IsNegativeInfinity(s)).Max();
            double sum = 0;
            for (int mode = 1; mode <= 8; mode++)
            {
                var s = scores[mode];
                if (double.IsNegativeInfinity(s)) continue;
                sum += Math.Exp((s - max) / temperature);
            }

            double bestProb = Math.Exp((bestScore - max) / temperature) / Math.Max(1e-12, sum);
            double confidence = Math.Clamp(bestProb, 0.0, 1.0);

            return new CantusInferredMode(bestMode, confidence);
        }

        private static IncipitFeatures GetIncipitFeatures(int[] rel, int take)
        {
            if (rel.Length == 0) return new IncipitFeatures(Array.Empty<int>(), 0, 0, 0.0, Array.Empty<int>());

            int n = Math.Min(rel.Length, Math.Max(2, take));
            var first = rel.Take(n).ToArray();

            var intervals = new HashSet<int>();
            int upMoves = 0;
            int downMoves = 0;

            var earlyDegrees = new HashSet<int>(first);

            for (int i = 1; i < first.Length; i++)
            {
                int d = first[i] - first[i - 1];
                if (d > 0) upMoves++;
                else if (d < 0) downMoves++;
                intervals.Add(Math.Abs(d));
            }

            int start = first[0];
            int min = first.Min();
            int max = first.Max();
            int crossesFinal = (min < 0 && max >= 0) ? 1 : 0;

            double upwardFromBelow = 0.0;
            if (start < 0)
                upwardFromBelow = 0.6 + 0.4 * crossesFinal;

            return new IncipitFeatures(intervals.ToArray(), upMoves, downMoves, upwardFromBelow, earlyDegrees.ToArray());
        }

        private static double ScoreIncipit(int mode, IncipitFeatures incipit)
        {
            double score = 0;

            bool has2 = incipit.IntervalSet.Contains(2);
            bool has3 = incipit.IntervalSet.Contains(3);
            bool has4 = incipit.IntervalSet.Contains(4);
            bool has5 = incipit.IntervalSet.Contains(5);

            // Opening interval cues (very light), per Modes other Properties.txt
            switch (mode)
            {
                // Mode I (Dorian): D-F (m3) or D-A (5); emphasize sixth degree (B) and reciting tone A
                case 1:
                    if (has3) score += 0.35;
                    if (has5) score += 0.25;
                    score += RewardEarlyDegreePresence(incipit, expected: 5, weight: 0.25); // A (reciting)
                    score += RewardEarlyDegreePresence(incipit, expected: 6, weight: 0.10); // B (6th)
                    break;

                // Mode II (Hypodorian): A-D (4th below -> final) or D-F; cofinal A; reciting tone F
                case 2:
                    if (has4) score += 0.25;
                    if (has3) score += 0.20;
                    score += RewardEarlyDegreePresence(incipit, expected: -4, weight: 0.20); // cofinal A below final
                    score += RewardEarlyDegreePresence(incipit, expected: 3, weight: 0.25);  // F (reciting)
                    break;

                // Mode III (Phrygian): E-G (m3) or E-C (m6); semitone E-F; reciting tone C
                case 3:
                    if (has1OrStep(incipit)) score += 0.60;
                    if (has3) score += 0.20;
                    score += RewardEarlyDegreePresence(incipit, expected: -3, weight: 0.25); // C (reciting, per doc)
                    break;

                // Mode IV (Hypophrygian): C-E (3rd to final) or E-G; semitone E-F; reciting tone A
                case 4:
                    if (has1OrStep(incipit)) score += 0.55;
                    if (has3) score += 0.15;
                    score += RewardEarlyDegreePresence(incipit, expected: -3, weight: 0.15); // C below final
                    score += RewardEarlyDegreePresence(incipit, expected: 5, weight: 0.20);  // A (reciting)
                    break;

                // Mode V (Lydian): F-A (M3) or F-C (5); reciting tone C
                case 5:
                    if (has3) score += 0.30;
                    if (has5) score += 0.25;
                    score += RewardEarlyDegreePresence(incipit, expected: 5, weight: 0.25); // C (reciting)
                    break;

                // Mode VI (Hypolydian): C-F (4th to final) or F-A; cofinal C; reciting tone A
                case 6:
                    if (has4) score += 0.25;
                    if (has3) score += 0.20;
                    score += RewardEarlyDegreePresence(incipit, expected: -5, weight: 0.15); // cofinal C below final
                    score += RewardEarlyDegreePresence(incipit, expected: 3, weight: 0.20);  // A (reciting)
                    break;

                // Mode VII (Mixolydian): G-B (M3) or G-D (5); reciting tone D
                case 7:
                    if (has3) score += 0.30;
                    if (has5) score += 0.25;
                    score += RewardEarlyDegreePresence(incipit, expected: 4, weight: 0.25); // D (reciting)
                    break;

                // Mode VIII (Hypomixolydian): D-G (4th to final) or G-B; lower tessitura; reciting tone C
                case 8:
                    if (has4) score += 0.25;
                    if (has3) score += 0.15;
                    score += RewardEarlyDegreePresence(incipit, expected: -4, weight: 0.15); // D below final
                    score += RewardEarlyDegreePresence(incipit, expected: 3, weight: 0.20);  // C (reciting)
                    break;
            }

            // Plagal vs authentic cue: plagal modes often ascend from cofinal below final.
            if (mode % 2 == 0)
            {
                score += incipit.UpwardFromBelowFinal * 0.9;
            }
            else
            {
                score -= incipit.UpwardFromBelowFinal * 0.35;
            }

            if (incipit.UpMoves > incipit.DownMoves)
                score += 0.10;

            return score;

            static bool has1OrStep(IncipitFeatures f)
                => f.IntervalSet.Contains(1);

            static double RewardEarlyDegreePresence(IncipitFeatures f, int expected, double weight)
                => f.EarlyDegrees.Contains(expected) ? weight : 0.0;
        }

        private readonly record struct IncipitFeatures(int[] IntervalSet, int UpMoves, int DownMoves, double UpwardFromBelowFinal, int[] EarlyDegrees)
        {
        }
    }
}

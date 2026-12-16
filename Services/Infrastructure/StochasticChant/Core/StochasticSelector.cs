using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Converts scores to probabilities and performs stochastic selection.
    /// Uses explicit RNG with injectable seed for deterministic replay.
    /// </summary>
    public class StochasticSelector
    {
        private readonly Random _random;
        private readonly SelectionMode _mode;
        private readonly float _selectionSpread;

        /// <summary>
        /// Creates a stochastic selector with specified seed.
        /// </summary>
        /// <param name="seed">RNG seed for deterministic replay</param>
        /// <param name="mode">Probability mapping mode</param>
        /// <param name="selectionSpread">Controls probability distribution spread.
        /// Higher values (e.g., 3.0) make selection more uniform/random.
        /// Lower values (e.g., 0.5) make selection more deterministic (highest score wins).
        /// At 1.0, score differences map directly to exponential probability ratios.</param>
        public StochasticSelector(int seed, SelectionMode mode = SelectionMode.Softmax, float selectionSpread = 1.0f)
        {
            _random = new Random(seed);
            _mode = mode;
            _selectionSpread = selectionSpread;
        }

        /// <summary>
        /// Selects a candidate from scored candidates using stochastic selection.
        /// </summary>
        public SelectionResult Select(List<ScoredCandidate> candidates)
        {
            if (candidates == null || candidates.Count == 0)
                throw new ArgumentException("Candidate list cannot be empty", nameof(candidates));

            if (candidates.Count == 1)
            {
                TraceLogger.LogInspectorEvent(
                    "Selector.SingleCandidate",
                    $"Deterministic selection: only candidate degree={candidates[0].Degree}");

                return new SelectionResult
                {
                    Selected = candidates[0],
                    Probabilities = new Dictionary<int, float> { { candidates[0].Degree, 1.0f } },
                    RngValue = 0.0
                };
            }

            float topScore = candidates.Max(c => c.TotalScore);
            var topTied = candidates.Where(c => Math.Abs(c.TotalScore - topScore) < 1e-6f).ToList();
            if (topTied.Count > 1)
            {
                TraceLogger.LogInspectorEvent(
                    "Selector.TopScoreTie",
                    $"Top-score tie among {topTied.Count} candidates at score={topScore:F4}; degrees=[{string.Join(",", topTied.Select(c => c.Degree))}]");
            }

            // Convert scores to probabilities
            var probabilities = MapScoresToProbabilities(candidates);

            // Generate random value
            double rngValue = _random.NextDouble();

            // Select based on cumulative probability
            double cumulative = 0;
            ScoredCandidate? selected = null;

            foreach (var candidate in candidates)
            {
                if (!probabilities.TryGetValue(candidate.Degree, out float prob))
                    continue;

                cumulative += prob;
                if (rngValue <= cumulative)
                {
                    selected = candidate;
                    break;
                }
            }

            // Fallback to last candidate if rounding error
            if (selected == null)
            {
                selected = candidates[^1];
                TraceLogger.LogInspectorEvent(
                    "Selector.RoundingFallback",
                    $"Cumulative-probability rounding fallback selected last candidate degree={selected.Degree}; rng={rngValue:F6}");
            }

            return new SelectionResult
            {
                Selected = selected,
                Probabilities = probabilities,
                RngValue = rngValue
            };
        }

        /// <summary>
        /// Maps scores to probabilities using configured mapping mode.
        /// </summary>
        private Dictionary<int, float> MapScoresToProbabilities(List<ScoredCandidate> candidates)
        {
            return _mode switch
            {
                SelectionMode.Softmax => MapUsingSoftmax(candidates),
                SelectionMode.LinearNormalization => MapUsingLinearNormalization(candidates),
                _ => throw new NotImplementedException($"Selection mode {_mode} not implemented")
            };
        }

        /// <summary>
        /// Softmax probability mapping with selection spread control.
        /// P(candidate) = exp(score / spread) / Σ exp(scores / spread)
        /// </summary>
        private Dictionary<int, float> MapUsingSoftmax(List<ScoredCandidate> candidates)
        {
            var probabilities = new Dictionary<int, float>();

            // Find max score for numerical stability
            float maxScore = candidates.Max(c => c.TotalScore);

            // Compute exp(score/spread) for each candidate
            // Higher spread → more uniform probabilities (more random selection)
            // Lower spread → probability concentrates on highest-scoring candidate
            var expScores = new Dictionary<int, float>();
            float sumExp = 0;

            foreach (var candidate in candidates)
            {
                float adjustedScore = (candidate.TotalScore - maxScore) / _selectionSpread;
                float expScore = (float)Math.Exp(adjustedScore);
                expScores[candidate.Degree] = expScore;
                sumExp += expScore;
            }

            // Normalize to probabilities
            foreach (var kvp in expScores)
            {
                probabilities[kvp.Key] = kvp.Value / sumExp;
            }

            return probabilities;
        }

        /// <summary>
        /// Linear normalization probability mapping.
        /// Shifts scores to be non-negative, then normalizes.
        /// </summary>
        private Dictionary<int, float> MapUsingLinearNormalization(List<ScoredCandidate> candidates)
        {
            var probabilities = new Dictionary<int, float>();

            float minScore = candidates.Min(c => c.TotalScore);
            float maxScore = candidates.Max(c => c.TotalScore);

            // Shift scores to be non-negative
            float shift = minScore < 0 ? -minScore : 0;
            float sum = 0;

            var shiftedScores = new Dictionary<int, float>();
            foreach (var candidate in candidates)
            {
                float shifted = candidate.TotalScore + shift;
                shiftedScores[candidate.Degree] = shifted;
                sum += shifted;
            }

            // Normalize
            if (sum > 0)
            {
                foreach (var kvp in shiftedScores)
                {
                    probabilities[kvp.Key] = kvp.Value / sum;
                }
            }
            else
            {
                // All scores equal - uniform distribution
                float uniformProb = 1.0f / candidates.Count;
                foreach (var candidate in candidates)
                {
                    probabilities[candidate.Degree] = uniformProb;
                }
            }

            return probabilities;
        }

        /// <summary>
        /// Gets the next random value (for testing/debugging).
        /// </summary>
        public double GetNextRandom()
        {
            return _random.NextDouble();
        }
    }

    /// <summary>
    /// Result of stochastic selection.
    /// </summary>
    public class SelectionResult
    {
        /// <summary>
        /// The selected candidate.
        /// </summary>
        public ScoredCandidate Selected { get; set; } = null!;

        /// <summary>
        /// Probability distribution over all candidates.
        /// Key: pitch degree, Value: probability.
        /// </summary>
        public Dictionary<int, float> Probabilities { get; set; } = new();

        /// <summary>
        /// The RNG value used for selection (for provenance).
        /// </summary>
        public double RngValue { get; set; }
    }

    /// <summary>
    /// Probability mapping mode.
    /// </summary>
    public enum SelectionMode
    {
        /// <summary>
        /// Softmax with temperature parameter.
        /// </summary>
        Softmax,

        /// <summary>
        /// Linear normalization (shift and scale).
        /// </summary>
        LinearNormalization
    }
}

using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Evaluates the appropriateness of a candidate note given the preceding sequence.
    /// Returns a score from 0.0 (inappropriate) to 1.0 (highly appropriate).
    /// Used for real-time feedback and external note validation.
    /// </summary>
    public class StochasticChantEvaluator
    {
        private readonly StochasticChantConfig _config;
        private readonly ScoringModel _scorer;
        private readonly ConstraintFilter _filter;

        public StochasticChantEvaluator(StochasticChantConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));

            // Initialize pipeline components from config
            _scorer = new ScoringModel(config.Mode, config.LeapPolicy, config.Weights);
            _filter = new ConstraintFilter(
                config.Mode,
                config.LeapPolicy,
                maxRepeatRun: config.MaxRepeatRun,
                hardRejectSiteOscillation: config.HardRejectSiteOscillation,
                hardRejectAmbitusViolation: config.HardRejectAmbitusViolation,
                hardRejectMaxRepeatRunExceeded: config.HardRejectMaxRepeatRunExceeded,
                hardRejectMaxLeapSizeExceeded: config.HardRejectMaxLeapSizeExceeded,
                hardRejectForbiddenDegrees: config.HardRejectForbiddenDegrees,
                hardRejectSmoothHillContours: config.HardRejectSmoothHillContours,
                hardRejectRepeatedPatterns3To5: config.HardRejectRepeatedPatterns3To5,
                hardRejectConsecutiveLeapsInStrictMode: config.HardRejectConsecutiveLeapsInStrictMode,
                hardRejectUnhealedLeapsInStrictMode: config.HardRejectUnhealedLeapsInStrictMode,
                hardRejectUnreachableCadence: config.HardRejectUnreachableCadence);
        }

        /// <summary>
        /// Evaluates a candidate note given the preceding sequence.
        /// </summary>
        /// <param name="precedingDegrees">Sequence of pitch degrees leading up to this position</param>
        /// <param name="candidateDegree">The note to evaluate</param>
        /// <param name="context">Optional context (phrase position, zone, etc.)</param>
        /// <returns>Appropriateness score from 0.0 to 1.0</returns>
        public float Evaluate(
            List<int> precedingDegrees, 
            int candidateDegree, 
            EvaluationContext? context = null)
        {
            context ??= CreateDefaultContext(precedingDegrees);

            // Build generation context
            var genContext = new StochasticChantPitchContext
            {
                History = new List<int>(precedingDegrees),
                CurrentPhraseIndex = context.PhraseIndex,
                CurrentZone = context.Zone,
                PhrasePosition = context.PhrasePosition,
                StepsSinceLastLeap = CalculateStepsSinceLastLeap(precedingDegrees),
                RequiredStepwiseWindow = context.RequiredStepwiseWindow
            };

            // Check hard constraints
            if (!_filter.IsValidCandidate(candidateDegree, genContext, out string rejectionReason))
            {
                // Hard constraint violated - return 0
                return 0.0f;
            }

            // Score the candidate
            var scored = _scorer.ScoreCandidate(candidateDegree, genContext);

            // Normalize score to 0-1 range
            return NormalizeScore(scored.TotalScore, context);
        }

        /// <summary>
        /// Evaluates multiple candidates and returns ranked results.
        /// </summary>
        public List<EvaluationResult> EvaluateMultiple(
            List<int> precedingDegrees,
            List<int> candidates,
            EvaluationContext? context = null)
        {
            var results = new List<EvaluationResult>();

            foreach (var candidate in candidates)
            {
                float score = Evaluate(precedingDegrees, candidate, context);
                
                results.Add(new EvaluationResult
                {
                    Degree = candidate,
                    Score = score,
                    IsValid = score > 0.0f
                });
            }

            // Sort by score descending
            results.Sort((a, b) => b.Score.CompareTo(a.Score));

            return results;
        }

        /// <summary>
        /// Gets detailed evaluation breakdown (for UI feedback).
        /// </summary>
        public DetailedEvaluation EvaluateDetailed(
            List<int> precedingDegrees,
            int candidateDegree,
            EvaluationContext? context = null)
        {
            context ??= CreateDefaultContext(precedingDegrees);

            var genContext = new StochasticChantPitchContext
            {
                History = new List<int>(precedingDegrees),
                CurrentPhraseIndex = context.PhraseIndex,
                CurrentZone = context.Zone,
                PhrasePosition = context.PhrasePosition,
                StepsSinceLastLeap = CalculateStepsSinceLastLeap(precedingDegrees),
                RequiredStepwiseWindow = context.RequiredStepwiseWindow
            };

            bool isValid = _filter.IsValidCandidate(candidateDegree, genContext, out string rejectionReason);

            if (!isValid)
            {
                return new DetailedEvaluation
                {
                    Degree = candidateDegree,
                    Score = 0.0f,
                    IsValid = false,
                    RejectionReason = rejectionReason,
                    FeatureScores = new Dictionary<string, float>()
                };
            }

            var scored = _scorer.ScoreCandidate(candidateDegree, genContext);

            return new DetailedEvaluation
            {
                Degree = candidateDegree,
                Score = NormalizeScore(scored.TotalScore, context),
                IsValid = true,
                RejectionReason = string.Empty,
                FeatureScores = new Dictionary<string, float>(scored.Features),
                RawScore = scored.TotalScore
            };
        }

        private EvaluationContext CreateDefaultContext(List<int> precedingDegrees)
        {
            return new EvaluationContext
            {
                PhraseIndex = 0,
                Zone = PhraseZone.Recitation,
                PhrasePosition = 0.5f,
                RequiredStepwiseWindow = 0
            };
        }

        private int CalculateStepsSinceLastLeap(List<int> degrees)
        {
            if (degrees.Count < 2)
                return int.MaxValue;

            int steps = 0;
            for (int i = degrees.Count - 1; i > 0; i--)
            {
                if (CandidateProposer.IsLeap(degrees[i - 1], degrees[i]))
                    break;
                steps++;
            }

            return steps;
        }

        private float NormalizeScore(float rawScore, EvaluationContext context)
        {
            // Normalize score to 0-1 range using sigmoid-like function
            // This is a simple normalization - can be tuned based on typical score ranges
            
            // Typical score range is roughly -20 to +20
            // Map to 0-1 using: 1 / (1 + exp(-x/5))
            
            float normalized = 1.0f / (1.0f + (float)Math.Exp(-rawScore / 5.0f));
            
            return Math.Clamp(normalized, 0.0f, 1.0f);
        }
    }

    /// <summary>
    /// Context for evaluation (phrase position, zone, etc.).
    /// </summary>
    public class EvaluationContext
    {
        public int PhraseIndex { get; set; } = 0;
        public PhraseZone Zone { get; set; } = PhraseZone.Recitation;
        public float PhrasePosition { get; set; } = 0.5f;
        public int RequiredStepwiseWindow { get; set; } = 0;
        public CadencePattern? TargetCadencePattern { get; set; }
        public int? RemainingNotesBeforeCadence { get; set; }
    }

    /// <summary>
    /// Simple evaluation result (score + validity).
    /// </summary>
    public class EvaluationResult
    {
        public int Degree { get; set; }
        public float Score { get; set; }
        public bool IsValid { get; set; }
    }

    /// <summary>
    /// Detailed evaluation with feature breakdown.
    /// </summary>
    public class DetailedEvaluation
    {
        public int Degree { get; set; }
        public float Score { get; set; }
        public bool IsValid { get; set; }
        public string RejectionReason { get; set; } = string.Empty;
        public Dictionary<string, float> FeatureScores { get; set; } = new();
        public float RawScore { get; set; }

        /// <summary>
        /// Gets a human-readable summary of the evaluation.
        /// </summary>
        public string GetSummary()
        {
            if (!IsValid)
                return $"Invalid: {RejectionReason}";

            var topFeatures = new List<string>();
            foreach (var kvp in FeatureScores)
            {
                if (Math.Abs(kvp.Value) > 0.5f)
                {
                    topFeatures.Add($"{kvp.Key}: {kvp.Value:F1}");
                }
            }

            return $"Score: {Score:P0} | " + string.Join(", ", topFeatures);
        }
    }
}

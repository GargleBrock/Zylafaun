using System.Collections.Generic;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Defines leap behavior and constraint mode for Gregorian chant generation.
    /// Soft mode (default) uses penalties in scoring; strict mode uses hard constraints.
    /// </summary>
    public class LeapPolicy
    {
        /// <summary>
        /// If true, enforces leap constraints as hard rejections.
        /// If false, uses soft penalties in scoring model.
        /// Default: false (controlled by UI checkbox).
        /// </summary>
        public bool StrictMode { get; set; } = false;

        // ===== Interval Limits (Hard Constraints - Both Modes) =====
        
        /// <summary>
        /// Maximum allowed leap size (degree steps in generator degree-space).
        /// Leaps larger than this are ALWAYS forbidden (hard constraint).
        /// Default: 3 (i.e., |degreeDelta| == 3).
        /// </summary>
        public int MaxAllowedLeapSize { get; set; } = 3;

        // ===== Soft Mode Parameters (Default) =====

        /// <summary>
        /// If true, consecutive leaps are allowed (but penalized).
        /// Default: true in soft mode.
        /// </summary>
        public bool ConsecutiveLeapAllowed { get; set; } = true;

        /// <summary>
        /// Base penalty applied when a leap follows another leap.
        /// </summary>
        public float ConsecutiveLeapBasePenalty { get; set; } = -10.0f;

        /// <summary>
        /// Penalty for small leaps (|degreeDelta| == 2).
        /// </summary>
        public float SmallLeapPenalty { get; set; } = -2.0f;

        /// <summary>
        /// Penalty for medium leaps (|degreeDelta| == 3).
        /// </summary>
        public float MediumLeapPenalty { get; set; } = -5.0f;

        /// <summary>
        /// Penalty for larger leaps (|degreeDelta| == 4 or 5).
        /// </summary>
        public float LargeLeapPenalty { get; set; } = -10.0f;

        /// <summary>
        /// Penalty applied when a leap is not followed by proper healing motion.
        /// </summary>
        public float UnhealedLeapPenalty { get; set; } = -8.0f;

        /// <summary>
        /// Bonus reward for proper stepwise correction after a leap.
        /// </summary>
        public float HealedLeapBonus { get; set; } = 3.0f;

        /// <summary>
        /// If true, allows relaxed healing pattern:
        /// leap ? upward step ? two downward steps.
        /// Default: true in soft mode.
        /// </summary>
        public bool RelaxedHealingAllowed { get; set; } = true;

        /// <summary>
        /// Bonus applied when relaxed healing pattern is detected.
        /// </summary>
        public float RelaxedHealingBonus { get; set; } = 2.0f;

        /// <summary>
        /// Minimum number of stepwise notes required after a leap before another leap is allowed.
        /// </summary>
        public int PostLeapStepwiseWindowMin { get; set; } = 1;

        /// <summary>
        /// Maximum number of stepwise notes window after a leap.
        /// </summary>
        public int PostLeapStepwiseWindowMax { get; set; } = 4;

        /// <summary>
        /// Explicit probability distribution for number of stepwise notes required after leap.
        /// Key: number of stepwise notes, Value: probability weight.
        /// Example: {1: 0.2, 2: 0.4, 3: 0.3, 4: 0.1}
        /// </summary>
        public Dictionary<int, float> PostLeapStepwiseWindowProbabilityDistribution { get; set; } = new()
        {
            { 1, 0.2f },
            { 2, 0.4f },
            { 3, 0.3f },
            { 4, 0.1f }
        };

        /// <summary>
        /// Penalty applied when a leap occurs before required stepwise window has elapsed.
        /// </summary>
        public float PostLeapStepwisePenalty { get; set; } = -12.0f;

        // ===== Strict Mode Parameters =====

        /// <summary>
        /// If true, leap must be followed immediately by stepwise motion in opposite direction.
        /// Default: true in strict mode, false in soft mode.
        /// </summary>
        public bool RequireImmediateHealing { get; set; } = false;

        /// <summary>
        /// Creates a default soft-mode LeapPolicy.
        /// </summary>
        public static LeapPolicy CreateSoftMode()
        {
            return new LeapPolicy
            {
                StrictMode = false,
                ConsecutiveLeapAllowed = true,
                RelaxedHealingAllowed = true,
                RequireImmediateHealing = false
            };
        }

        /// <summary>
        /// Creates a strict-mode LeapPolicy with hard constraints.
        /// </summary>
        public static LeapPolicy CreateStrictMode()
        {
            return new LeapPolicy
            {
                StrictMode = true,
                ConsecutiveLeapAllowed = false,
                RelaxedHealingAllowed = false,
                RequireImmediateHealing = true
            };
        }

        /// <summary>
        /// Validates the policy configuration.
        /// </summary>
        public bool Validate(out string error)
        {
            if (MaxAllowedLeapSize < 2 || MaxAllowedLeapSize > 12)
            {
                error = "MaxAllowedLeapSize must be between 2 and 12";
                return false;
            }

            if (PostLeapStepwiseWindowMin < 1 || PostLeapStepwiseWindowMin > PostLeapStepwiseWindowMax)
            {
                error = "PostLeapStepwiseWindowMin must be >= 1 and <= PostLeapStepwiseWindowMax";
                return false;
            }

            if (PostLeapStepwiseWindowProbabilityDistribution.Count == 0)
            {
                error = "PostLeapStepwiseWindowProbabilityDistribution cannot be empty";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}

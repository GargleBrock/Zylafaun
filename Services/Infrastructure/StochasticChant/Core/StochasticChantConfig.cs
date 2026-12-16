using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Complete configuration data object for Stochastic chant generation.
    /// Can be stored as a resource (system/local/both) or used ephemerally.
    /// All parameters are explicit and tweakable.
    /// </summary>
    public class StochasticChantConfig
    {
        internal static bool UseCorpusFittedConstraintDefaults { get; set; } = true;

        /// <summary>
        /// Configuration identifier (for resource storage).
        /// </summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>
        /// Human-readable name for this configuration.
        /// </summary>
        public string Name { get; set; } = "Untitled Chant Config";

        /// <summary>
        /// Description of this configuration.
        /// </summary>
        public string Description { get; set; } = string.Empty;

        // ===== PIPELINE COMPONENTS =====

        /// <summary>
        /// Modal profile defining the mode (final, dominant, ambitus, etc.).
        /// </summary>
        public ModeProfile Mode { get; set; } = ModePresets.Dorian;

        /// <summary>
        /// Phrase plan defining structure (zones, lengths, apex).
        /// </summary>
        public PhrasePlan PhrasePlan { get; set; } = PhrasePlanPresets.SimpleChant;

        /// <summary>
        /// Leap policy (soft/strict constraints).
        /// </summary>
        public LeapPolicy LeapPolicy { get; set; } = LeapPolicy.CreateSoftMode();

        /// <summary>
        /// Scoring weights for all heuristic features.
        /// </summary>
        public ScoringWeights Weights { get; set; } = ScoringWeights.CreateDefault();

        // ===== CANDIDATE PROPOSER KNOBS =====

        /// <summary>
        /// Allow repeated notes (stay on same pitch).
        /// </summary>
        public bool AllowRepeat { get; set; } = true;

        /// <summary>
        /// Maximum consecutive repeat run (e.g., 2 means max 3 of same pitch).
        /// </summary>
        public int MaxRepeatRun { get; set; } = 2;

        /// <summary>
        /// Allowed interval sizes (in semitones). Default: {0, ±1, ±2, ±3}.
        /// </summary>
        public HashSet<int> AllowedIntervals { get; set; } = new() { 0, 1, -1, 2, -2, 3, -3 };

        /// <summary>
        /// Cost table for intervals. Key: interval size, Value: penalty.
        /// </summary>
        public Dictionary<int, float> IntervalCost { get; set; } = new()
        {
            { 0, -1.0f },   // Repeat penalty
            { 1, 0.0f },    // Step up (neutral)
            { -1, 0.0f },   // Step down (neutral)
            { 2, -2.0f },   // Small leap penalty
            { -2, -2.0f },
            { 3, -4.0f },   // Medium leap penalty
            { -3, -4.0f }
        };

        /// <summary>
        /// Require leap healing (opposite direction step after leap).
        /// </summary>
        public bool LeapHealRequired { get; set; } = false;  // Handled by soft mode

        // ===== MOTION/CONTOUR KNOBS =====

        /// <summary>
        /// Bonus for stepwise motion.
        /// </summary>
        public float StepBonus { get; set; } = 5.0f;

        /// <summary>
        /// Penalty per leap size. Key: interval abs size, Value: penalty.
        /// </summary>
        public Dictionary<int, float> LeapPenaltyBySize { get; set; } = new()
        {
            { 2, -3.0f },
            { 3, -6.0f },
            { 4, -12.0f }
        };

        /// <summary>
        /// Penalty for changing melodic direction.
        /// </summary>
        public float DirectionChangePenalty { get; set; } = -1.0f;

        /// <summary>
        /// Bonus for continuing in same direction.
        /// </summary>
        public float DirectionalRunBonus { get; set; } = 2.0f;

        /// <summary>
        /// Enforce single apex (hard/soft). If true, penalize new extremes.
        /// </summary>
        public bool SingleApexEnforcement { get; set; } = false;

        /// <summary>
        /// Penalty for creating new extreme (highest/lowest so far).
        /// </summary>
        public float NewExtremePenalty { get; set; } = -3.0f;

        /// <summary>
        /// Range compression bias (positive = prefer center, negative = explore extremes).
        /// </summary>
        public float RangeCompressionBias { get; set; } = 0.0f;

        /// <summary>
        /// Line smoothness weight (penalize interval variance).
        /// </summary>
        public float LineSmoothnessWeight { get; set; } = 1.0f;

        // ===== MODAL CENTERING KNOBS =====

        /// <summary>
        /// Dominant attractor strength during recitation zone.
        /// </summary>
        public float DominantAttractorStrength { get; set; } = 5.0f;

        /// <summary>
        /// Final attractor strength near phrase ends.
        /// </summary>
        public float FinalAttractorStrength { get; set; } = 6.0f;

        /// <summary>
        /// Global degree weights. Key: degree (relative to final), Value: weight.
        /// </summary>
        public Dictionary<int, float> DegreeWeights { get; set; } = new();

        /// <summary>
        /// Zone-specific degree weights. Key: zone, Value: degree ? weight map.
        /// </summary>
        public Dictionary<PhraseZone, Dictionary<int, float>> DegreeWeightsByZone { get; set; } = new();

        /// <summary>
        /// Avoid leading tone frequency (penalty for scale degree 7 in major-like modes).
        /// </summary>
        public float AvoidLeadingTonePenalty { get; set; } = 0.0f;

        // ===== CADENCE KNOBS =====

        /// <summary>
        /// Cadence window K: how many notes from end to lock into cadence behavior.
        /// </summary>
        public int CadenceWindowK { get; set; } = 3;

        /// <summary>
        /// Cadence must match exactly (hard constraint vs allow ornamental prefix).
        /// </summary>
        public bool CadenceMustMatchExactly { get; set; } = false;

        /// <summary>
        /// Cadential ornament budget (extra notes allowed before cadence).
        /// </summary>
        public int CadentialOrnamentBudget { get; set; } = 1;

        /// <summary>
        /// Cadence preference weights. Key: cadence ID, Value: weight multiplier.
        /// </summary>
        public Dictionary<string, float> CadencePreferenceWeights { get; set; } = new();

        // ===== NEUME GROUPING KNOBS (future) =====

        /// <summary>
        /// Notes per syllable distribution (for future syllable mapping).
        /// </summary>
        public Dictionary<int, float> NotesPerSyllableDistribution { get; set; } = new()
        {
            { 1, 0.6f },
            { 2, 0.3f },
            { 3, 0.1f }
        };

        /// <summary>
        /// Ornament templates (future: turns, neighbors, liquescent patterns).
        /// </summary>
        public List<string> OrnamentTemplates { get; set; } = new();

        /// <summary>
        /// Trigger ornament on stress level >= X.
        /// </summary>
        public int OrnamentStressThreshold { get; set; } = 2;

        /// <summary>
        /// Trigger ornament every Nth syllable.
        /// </summary>
        public int OrnamentEveryNthSyllable { get; set; } = 0;  // 0 = disabled

        // ===== DETERMINISTIC SELECTION =====

        /// <summary>
        /// Tie-break order when scores are equal.
        /// </summary>
        public List<string> TieBreakOrder { get; set; } = new()
        {
            "step-down",
            "step-up",
            "repeat",
            "leap-down",
            "leap-up"
        };

        /// <summary>
        /// RNG seed (for deterministic replay of stochastic choices).
        /// </summary>
        public int Seed { get; set; } = 42;

        /// <summary>
        /// Enable verbose logging (feature provenance per note).
        /// </summary>
        public bool VerboseLogging { get; set; } = false;

        // ===== RESOURCE METADATA =====

        /// <summary>
        /// Resource storage scope (system/local/both).
        /// </summary>
        public ResourceScope Scope { get; set; } = ResourceScope.Local;

        /// <summary>
        /// Composition ID this config is associated with (if local).
        /// </summary>
        public string? CompositionId { get; set; }

        /// <summary>
        /// Creation timestamp.
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Last modified timestamp.
        /// </summary>
        public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Validates this configuration.
        /// </summary>
        public bool Validate(out string error)
        {
            if (!Mode.Validate(out string modeError))
            {
                error = $"Mode: {modeError}";
                return false;
            }

            if (!PhrasePlan.Validate(out string planError))
            {
                error = $"PhrasePlan: {planError}";
                return false;
            }

            if (!LeapPolicy.Validate(out string leapError))
            {
                error = $"LeapPolicy: {leapError}";
                return false;
            }

            if (MaxRepeatRun < 1)
            {
                error = "MaxRepeatRun must be >= 1";
                return false;
            }

            if (CadenceWindowK < 0)
            {
                error = "CadenceWindowK cannot be negative";
                return false;
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Creates a deep clone of this configuration.
        /// </summary>
        public StochasticChantConfig Clone()
        {
            // For simplicity, using memberwise clone
            // In production, implement proper deep copy
            return (StochasticChantConfig)this.MemberwiseClone();
        }

        /// <summary>
        /// Creates a default configuration for quick start.
        /// </summary>
        public static StochasticChantConfig CreateDefault()
        {
            var cfg = new StochasticChantConfig
            {
                Name = "Default Dorian Chant",
                Description = "Simple Dorian mode chant with soft leap constraints"
            };

            if (UseCorpusFittedConstraintDefaults)
            {
                // Fit probability-based contour/pattern constraints to embedded Cantus corpus statistics.
                // This is code-embedded (no external JSON) and only affects default values.
                var derived = CorpusDerivedConstraintDefaultsProvider.GetForModeOrFallback(cfg.Mode.ModeNumber);
                cfg.OscillationAllowance = derived.OscillationAllowance;
                cfg.SmoothHillContourLimit = derived.SmoothHillContourLimit;
                cfg.RepeatedPatternAllowance = derived.RepeatedPatternAllowance;
                cfg.ConsecutiveLeapsAllowance = derived.ConsecutiveLeapsAllowance;
                cfg.UnhealedLeapsAllowance = derived.UnhealedLeapsAllowance;
                cfg.MaxDirectionalRun = derived.MaxDirectionalRun;
                cfg.ExceedUpperLimitProbability = derived.PercentAboveDominant;
            }

            return cfg;
        }

        // ===== HARD CONSTRAINT TOGGLES =====

        public bool HardRejectAmbitusViolation { get; set; } = true;
        public bool HardRejectMaxRepeatRunExceeded { get; set; } = true;
        public bool HardRejectMaxLeapSizeExceeded { get; set; } = true;
        public bool HardRejectForbiddenDegrees { get; set; } = true;

        // DEPRECATED: These are now replaced by probability-based sliders
        [Obsolete("Use OscillationAllowance instead")]
        public bool HardRejectSiteOscillation { get; set; } = false;
        
        [Obsolete("Use SmoothHillContourLimit instead")]
        public bool HardRejectSmoothHillContours { get; set; } = true;
        
        [Obsolete("Use RepeatedPatternAllowance instead")]
        public bool HardRejectRepeatedPatterns3To5 { get; set; } = true;

        [Obsolete("Use ConsecutiveLeapsAllowance instead")]
        public bool HardRejectConsecutiveLeapsInStrictMode { get; set; } = true;
        
        [Obsolete("Use UnhealedLeapsAllowance instead")]
        public bool HardRejectUnhealedLeapsInStrictMode { get; set; } = true;

        public bool HardRejectUnreachableCadence { get; set; } = true;

        // ===== PROBABILITY-BASED CONSTRAINT SLIDERS =====
        
        /// <summary>
        /// Oscillation pattern allowance: 0 = complete rejection, 10 = always allow.
        /// Value is used as probability threshold: random(0-10) must be less than this value to allow.
        /// </summary>
        public float OscillationAllowance { get; set; } = 0.0f;
        
        /// <summary>
        /// Smooth hill contour limit: Maximum number of notes allowed in a hill pattern (2-7).
        /// </summary>
        public int SmoothHillContourLimit { get; set; } = 7;
        
        /// <summary>
        /// Repeated pattern allowance: 0 = complete rejection, 10 = always allow.
        /// </summary>
        public float RepeatedPatternAllowance { get; set; } = 0.0f;
        
        /// <summary>
        /// Consecutive leaps allowance (strict mode only): 0 = complete rejection, 10 = always allow.
        /// </summary>
        public float ConsecutiveLeapsAllowance { get; set; } = 0.0f;
        
        /// <summary>
        /// Unhealed leaps allowance (strict mode only): 0 = complete rejection, 10 = always allow.
        /// </summary>
        public float UnhealedLeapsAllowance { get; set; } = 0.0f;
        
        /// <summary>
        /// Max directional run: Maximum consecutive notes moving in the same direction (3-10).
        /// Example: 3 would reject sequences like 0,+1,+2,+3 (4 notes ascending).
        /// </summary>
        public int MaxDirectionalRun { get; set; } = 10;

        // ===== UPPER PITCH LIMIT (RELATIVE TO DOMINANT) =====

        /// <summary>
        /// Maximum degrees above the mode's dominant that the melody may reach.
        /// Effective ceiling = ModeProfile.Dominant + DegreesAboveDominantLimit.
        /// Default of 2 means if dominant is degree 5, ceiling is degree 7.
        /// </summary>
        public int DegreesAboveDominantLimit { get; set; } = 2;

        /// <summary>
        /// Probability (0.0-0.2) that a note can exceed the upper limit.
        /// 0 = never exceed; 0.2 = up to 20% chance to allow exceeding.
        /// Default 0.05 (5%) allows rare excursions above the limit.
        /// </summary>
        public float ExceedUpperLimitProbability { get; set; } = 0.05f;

        /// <summary>
        /// If enabled, applies a short-lived bias that encourages returning back toward the mode's dominant
        /// after the melody exceeds the dominant-based upper pitch limit.
        /// </summary>
        public bool EnableReturnToDominantDecayBias { get; set; } = true;

        /// <summary>
        /// Strength of the return-to-dominant bias immediately after an above-ceiling note.
        /// </summary>
        public float ReturnToDominantDecayBiasStrength { get; set; } = 3.0f;

        /// <summary>
        /// Per-note decay multiplier applied to the return-to-dominant bias (0..1).
        /// 1.0 = no decay; 0.0 = immediate drop to zero.
        /// </summary>
        public float ReturnToDominantDecayRate { get; set; } = 0.6f;

        // ===== PHRASE STYLE =====

        /// <summary>
        /// Phrase style for melodic weighting.
        /// Melodic = corpus-derived frequency distribution (default)
        /// Recitative = theoretical dominant emphasis, psalm-tone style
        /// Mixed = generator alternates between styles per phrase
        /// </summary>
        public PhraseStyle PhraseStyle { get; set; } = PhraseStyle.Melodic;

        // ===== INCIPIT CONSTRAINTS =====

        /// <summary>
        /// If true, rejects degree -2 (subtonic, e.g., B natural in Dorian) during the incipit window.
        /// The subtonic creates tritone implications that are problematic in phrase openings across all modes.
        /// </summary>
        public bool AvoidSubtonicInIncipit { get; set; } = true;

        /// <summary>
        /// Number of notes at the start of each phrase considered part of the "incipit" for constraint purposes.
        /// Default is 5 notes.
        /// </summary>
        public int IncipitWindowSize { get; set; } = 5;
    }

    /// <summary>
    /// Phrase style controlling melodic weighting behavior.
    /// </summary>
    public enum PhraseStyle
    {
        /// <summary>
        /// Corpus-derived frequency distribution. Melodies wander through
        /// the pitches that appear most frequently in the historical corpus.
        /// This is the default, reflecting actual chant melodic behavior.
        /// </summary>
        Melodic = 0,

        /// <summary>
        /// Theoretical dominant emphasis. Phrases gravitate toward
        /// the reciting tone (dominant) in psalm-tone style. Good for
        /// creating extended recitation passages.
        /// </summary>
        Recitative = 1,

        /// <summary>
        /// Generator alternates between Melodic and Recitative styles
        /// per phrase, creating variety in an extended series.
        /// </summary>
        Mixed = 2
    }

    /// <summary>
    /// Resource storage scope for configuration.
    /// </summary>
    public enum ResourceScope
    {
        /// <summary>
        /// System-wide resource (available to all compositions).
        /// </summary>
        System,

        /// <summary>
        /// Local to specific composition.
        /// </summary>
        Local,

        /// <summary>
        /// Both system and local.
        /// </summary>
        Both
    }
}

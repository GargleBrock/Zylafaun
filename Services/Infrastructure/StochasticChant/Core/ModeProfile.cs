using System.Collections.Generic;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Defines modal behavior for Gregorian chant generation.
    /// All modal characteristics are explicitly encoded, never inferred.
    /// </summary>
    public class ModeProfile
    {
        /// <summary>
        /// The final (root) of the mode as a pitch degree relative to a reference.
        /// Typically 0 for the root degree (~~tonic~~).
        /// </summary>
        public int Final { get; set; } = 0;

        /// <summary>
        /// The dominant (modal-theoretic term) as a pitch degree.
        /// In practice, this usually serves as the tenor (reciting tone), but not always.
        /// The dominant is a scale degree; the tenor is the performance recitation pitch.
        /// </summary>
        public int Dominant { get; set; }

        /// <summary>
        /// Indicates whether this is an authentic (true) or plagal (false) mode.
        /// Authentic modes: Range centered ABOVE the final (e.g., D to d' for Dorian I)
        /// Plagal modes: Range centered AROUND the final (e.g., A to a for Hypodorian II)
        /// TODO: Currently all defined modes are authentic; plagal modes not yet implemented.
        /// </summary>
        public bool IsAuthentic { get; set; } = true;

        /// <summary>
        /// Participating tones — secondary modal degrees (relative to <see cref="Final"/>)
        /// that the generator is allowed to emphasize locally to support, prepare, connect,
        /// echo, or stabilize stronger modal functions.
        ///
        /// Hierarchy of strength (strongest first):
        ///   Final &gt; Tenor/Repercussa (Dominant) &gt; CadentialTarget &gt; ParticipatingTone &gt; ordinary passing tone.
        ///
        /// A participating tone:
        ///   - does NOT define the mode,
        ///   - does NOT replace the <see cref="Final"/>,
        ///   - does NOT replace the <see cref="Dominant"/> / Tenor / Repercussa (it is NOT an "alternative reciting tone"),
        ///   - does NOT replace a cadential target,
        ///   - participates in the LOCAL function of a generated span (phrase, segment, or formula).
        ///
        /// Empty set = the mode declares no participating tones.
        /// Multiple degrees are allowed; selection among them is a local generator decision.
        /// </summary>
        public HashSet<int> ParticipatingTones { get; set; } = new();

        /// <summary>
        /// Lowest pitch degree allowed (ambitus lower bound).
        /// Relative to Final.
        /// </summary>
        public int AmbitusLow { get; set; } = -5;

        /// <summary>
        /// Highest pitch degree allowed (ambitus upper bound).
        /// Relative to Final.
        /// </summary>
        public int AmbitusHigh { get; set; } = 8;

        /// <summary>
        /// Preferred degrees with positive weights.
        /// Key: pitch degree (relative to Final), Value: preference weight.
        /// Higher weight = more likely to be selected.
        /// </summary>
        public Dictionary<int, float> PreferredDegrees { get; set; } = new();


        /// <summary>
        /// Avoided degrees with negative penalties.
        /// Key: pitch degree (relative to Final), Value: penalty (negative weight).
        /// </summary>
        public Dictionary<int, float> AvoidedDegrees { get; set; } = new();

        /// <summary>
        /// Corpus-derived opening degree distribution for phrase incipits.
        /// Contains ALL observed opening degrees with their normalized frequency (0.0 to 1.0).
        /// Key: pitch degree (relative to Final)
        /// Value: proportion of corpus melodies opening on this degree (frequencies sum to ~1.0)
        /// 
        /// Outliers are included according to their actual corpus proportion.
        /// Example: { 0: 0.35, 2: 0.25, 4: 0.20, -1: 0.10, 1: 0.05, 3: 0.03, 5: 0.02 }
        /// 
        /// Empty dictionary means no corpus data available; fallback scoring is used.
        /// </summary>
        public Dictionary<int, float> IncipitPreferredDegrees { get; set; } = new();

        /// <summary>
        /// Corpus-measured minimum number of notes for confident modal identification.
        /// Derived from Krumhansl-Schmuckler-style sliding-window correlation analysis
        /// of the full incipit (not the initium, which is a shorter stereotyped opening
        /// formula of ~3-5 notes). Empirical values range from 1 (Mode 6) to 30 (Modes 2/4/5).
        /// 
        /// Must be explicitly set from corpus data via <see cref="ModalIncipitProfileAnalyzer.BuildProfiles"/>.
        /// Throws if read before being set — there is no meaningful default because the
        /// value varies dramatically per mode and a wrong default silently corrupts
        /// incipit-specific scoring duration.
        /// </summary>
        public int IncipitLockInWindowSize
        {
            get => _incipitLockInWindowSize ?? throw new InvalidOperationException(
                $"IncipitLockInWindowSize was never set for mode '{ModeName}' (Mode {ModeNumber}). " +
                "This value must come from corpus analysis (ModalIncipitProfileAnalyzer.BuildProfiles). " +
                "There is no valid default — empirical lock-in ranges from 1 note (Mode 6) to 30 notes (Modes 2/4/5).");
            set => _incipitLockInWindowSize = value;
        }
        private int? _incipitLockInWindowSize;

        /// <summary>
        /// Modes whose reference profiles are most easily confused with this mode during
        /// early incipit classification. Ordered from most to less confusable.
        /// Prefer corpus/codegen-populated values when available.
        /// </summary>
        public List<int> ConfusionPriorityModes { get; set; } = new();

        /// <summary>
        /// Per-mode probability (0.0–1.0) that the characteristic structural leap from
        /// <see cref="Final"/> to <see cref="Dominant"/> is exposed as the initium gesture
        /// when the phrase's first note lands on the Final. A P5 in authentic Modes 1/5/7,
        /// a P4 in Modes 3/4/8, a 3rd in Modes 2/6. Each mode keeps its own value; no
        /// cross-mode generalization applies.
        /// </summary>
        public float InitiumLeapFrequency { get; set; } = 0.0f;

        /// <summary>
        /// Per-mode probability (0.0–1.0) that a structural leap from <see cref="Final"/>
        /// to <see cref="Dominant"/> is allowed across a phrase boundary (i.e., as the
        /// first note of a non-first phrase relative to the previous phrase's ending).
        /// Spec notes this case is exceptionally rare; defaults are correspondingly low.
        /// </summary>
        public float BoundaryLeapFrequency { get; set; } = 0.0f;

        /// <summary>
        /// Per-mode strength multiplier on the leap direction bias applied during
        /// scoring. Ascending leaps are favored in opening zones (Intonation) and
        /// descending leaps in closing zones (Mediation/Termination); the strength of
        /// this asymmetry varies by mode. Authentic modes have stronger directional
        /// energy (defaults ≈ 1.0); plagal modes wrap around the Final and have weaker
        /// directional bias (defaults ≈ 0.5). The zone-by-direction table itself is
        /// fixed in code; only the per-mode magnitude is user-tunable.
        /// </summary>
        public float LeapDirectionBiasStrength { get; set; } = 1.0f;

        /// <summary>
        /// Final approach cadence patterns (termination cadences).
        /// Used at phrase endings.
        /// </summary>
        public List<CadencePattern> FinalApproachPatterns { get; set; } = new();

        /// <summary>
        /// Mediation cadence patterns (mid-phrase cadences).
        /// Used at internal phrase boundaries.
        /// </summary>
        public List<CadencePattern> MediationCadencePatterns { get; set; } = new();

        /// <summary>
        /// Policy for reciting tone usage.
        /// </summary>
        public RecitingTonePolicy RecitingTonePolicy { get; set; } = new();

        /// <summary>
        /// Mode name (for debugging/display).
        /// </summary>
        public string ModeName { get; set; } = "Unnamed Mode";

        /// <summary>
        /// Numeric mode (1-9). Modes 1-8 are the Gregorian octoechos; 9 is Aeolian
        /// (post-Gregorian, corpus-less). Used for corpus matching and display.
        /// </summary>
        public int ModeNumber { get; set; } = 1;

        /// <summary>
        /// Validates the mode profile configuration.
        /// </summary>
        public bool Validate(out string error)
        {
            if (ModeNumber < 1 || ModeNumber > 9)
            {
                error = "ModeNumber must be between 1 and 9";
                return false;
            }

            if (AmbitusLow >= AmbitusHigh)
            {
                error = "AmbitusLow must be less than AmbitusHigh";
                return false;
            }

            if (Dominant < AmbitusLow || Dominant > AmbitusHigh)
            {
                error = "Dominant must be within ambitus range";
                return false;
            }

            if (Final < AmbitusLow || Final > AmbitusHigh)
            {
                error = "Final must be within ambitus range";
                return false;
            }

            if (FinalApproachPatterns.Count == 0)
            {
                error = "FinalApproachPatterns cannot be empty - at least one termination cadence is required";
                return false;
            }

            // Mediation cadences are optional
            // CadenceLibrary is deprecated but kept for compatibility

            error = string.Empty;
            return true;
        }
    }

    /// <summary>
    /// Policy for reciting tone behavior within phrases.
    /// </summary>
    public class RecitingTonePolicy
    {
        /// <summary>
        /// Weight for attracting to tenor (reciting tone) during recitation zone.
        /// The tenor is the practical reciting pitch; usually but not always the modal dominant (~~dominant~~).
        /// </summary>
        public float DominantAttractionWeight { get; set; } = 5.0f;

        /// <summary>
        /// Allowed deviation from tenor during recitation (in degrees).
        /// </summary>
        public int AllowedRecitationDeviation { get; set; } = 2;

        /// <summary>
        /// Bonus for staying on tenor during recitation zone.
        /// </summary>
        public float RecitationStabilityBonus { get; set; } = 3.0f;

        /// <summary>
        /// Penalty for straying too far from tenor during recitation.
        /// </summary>
        public float RecitationDeviationPenalty { get; set; } = -4.0f;
    }

    /// <summary>
    /// Default values for a mode profile.
    /// Used for embedding default settings within saved configurations.
    /// </summary>
    public sealed class ModeProfileDefaults
    {
        public int ModeNumber { get; set; }
        public bool IsAuthentic { get; set; }

        public int Final { get; set; }
        public int Dominant { get; set; }
        public int AmbitusLow { get; set; }
        public int AmbitusHigh { get; set; }

        public Dictionary<int, float> PreferredDegrees { get; set; } = new();
        public Dictionary<int, float> AvoidedDegrees { get; set; } = new();
        public Dictionary<int, float> IncipitPreferredDegrees { get; set; } = new();

        /// <summary>
        /// Must be set from corpus data. Throws if read before being set.
        /// See <see cref="ModeProfile.IncipitLockInWindowSize"/> for rationale.
        /// </summary>
        public int IncipitLockInWindowSize
        {
            get => _incipitLockInWindowSize ?? throw new InvalidOperationException(
                $"IncipitLockInWindowSize was never set for ModeProfileDefaults (Mode {ModeNumber}). " +
                "This value must come from corpus analysis — there is no valid default.");
            set => _incipitLockInWindowSize = value;
        }
        private int? _incipitLockInWindowSize;

        public List<int> ConfusionPriorityModes { get; set; } = new();

        public RecitingTonePolicy RecitingTonePolicy { get; set; } = new();

        /// <summary>
        /// Per-mode default probability for the Final→Dominant initium gesture. See
        /// <see cref="ModeProfile.InitiumLeapFrequency"/>.
        /// </summary>
        public float InitiumLeapFrequency { get; set; } = 0.0f;

        /// <summary>
        /// Per-mode default probability for the Final→Dominant boundary gesture. See
        /// <see cref="ModeProfile.BoundaryLeapFrequency"/>.
        /// </summary>
        public float BoundaryLeapFrequency { get; set; } = 0.0f;

        /// <summary>
        /// Per-mode strength multiplier for the leap direction bias. See
        /// <see cref="ModeProfile.LeapDirectionBiasStrength"/>.
        /// </summary>
        public float LeapDirectionBiasStrength { get; set; } = 1.0f;
    }
}

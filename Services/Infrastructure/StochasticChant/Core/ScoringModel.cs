using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Scores candidates using explicit heuristic features.
    /// All feature weights must be configurable and transparent.
    /// </summary>
    public partial class ScoringModel
    {
        private readonly ModeProfile _mode;
        private readonly LeapPolicy _leapPolicy;
        private readonly ScoringWeights _weights;
        private readonly IReadOnlyDictionary<int, ModalIncipitProfile>? _incipitProfiles;
        private const int RelativeExtremaIntervalThreshold = 2;

        public ScoringModel(ModeProfile mode, LeapPolicy leapPolicy, ScoringWeights weights,
            IReadOnlyDictionary<int, ModalIncipitProfile>? incipitProfiles = null)
        {
            _mode = mode ?? throw new ArgumentNullException(nameof(mode));
            _leapPolicy = leapPolicy ?? throw new ArgumentNullException(nameof(leapPolicy));
            _weights = weights ?? throw new ArgumentNullException(nameof(weights));
            _incipitProfiles = incipitProfiles;
        }


        /// <summary>
        /// Scores a candidate pitch degree.
        /// </summary>
        public ScoredCandidate ScoreCandidate(int candidate, StochasticChantPitchContext context)
        {
            var scored = new ScoredCandidate { Degree = candidate };

            bool isPhraseFirstNote = context.History.Count == context.PhraseStartIndex;
            bool inIncipitPhase = IsInIncipitPhase(context);

            if (isPhraseFirstNote)
            {
                scored.AddFeature("InitialPlacement", ScoreInitialPlacement(candidate));
                scored.AddFeature("PhraseIncipit", ScorePhraseIncipit(candidate, context));
                scored.AddFeature("CharacteristicIncipit", ScoreCharacteristicIncipit(candidate, context));
                scored.AddFeature("AmbitusIdentity", ScoreAmbitusIdentity(candidate, context));
                scored.AddFeature("ConfusionAvoidance", ScoreConfusionAvoidance(candidate, context));

                // For non-first phrases, also apply inter-phrase transition scoring.
                // This models the custos (bridge note) behavior and energy reset pattern.
                if (context.CurrentPhraseIndex > 0)
                {
                    scored.AddFeature("PhraseTransition", ScorePhraseTransition(candidate, context));
                }
            }
            else
            {
                int currentDegree = context.History[^1];

                // Subsequent notes: use UI parameter settings only.
                // NO corpus-derived degree preferences - just motion, leaps, contour, cadence.

                // Motion features
                scored.AddFeature("Motion", ScoreMotion(currentDegree, candidate));
                scored.AddFeature("DirectionalRun", ScoreDirectionalRun(candidate, context));

                // Leap handling (soft mode only)
                if (!_leapPolicy.StrictMode)
                {
                    scored.AddFeature("LeapHandling", ScoreLeapHandling(currentDegree, candidate, context));
                }

                // Leap direction bias: favors ascending in opening zones, descending
                // in closing zones, scaled by the mode's per-mode strength multiplier.
                // Applies to leaps only; stepwise motion is shaped elsewhere.
                scored.AddFeature("LeapDirectionBias", ScoreLeapDirectionBias(currentDegree, candidate, context));

                // Contour features
                scored.AddFeature("Contour", ScoreContour(candidate, context));

                // Modal clarity scoring within the incipit window.
                // Uses Krumhansl-Schmuckler-style correlation to bias note selection
                // toward degrees that strengthen modal identification.
                int notesInPhrase = context.History.Count - context.PhraseStartIndex;
                int incipitWindow = _mode.IncipitLockInWindowSize;
                if (inIncipitPhase && _incipitProfiles != null && _incipitProfiles.Count > 0)
                {
                    scored.AddFeature("ModalClarity", ScoreModalClarity(candidate, context));
                    scored.AddFeature("AmbitusIdentity", ScoreAmbitusIdentity(candidate, context));
                    scored.AddFeature("CharacteristicIncipit", ScoreCharacteristicIncipit(candidate, context));
                    scored.AddFeature("ConfusionAvoidance", ScoreConfusionAvoidance(candidate, context));
                }

                // Cadential features
                if (context.TargetCadencePattern != null)
                {
                    scored.AddFeature("Cadential", ScoreCadential(candidate, context));
                }

                // Participating tones: small LOCAL emphasis for secondary modal degrees.
                // Per spec, the strength hierarchy is:
                //   Final > Dominant (Tenor/Repercussa) > CadentialTarget > ParticipatingTone > passing tone.
                // The bonus must remain subordinate to cadence/modal-clarity scores so it
                // never overrides those stronger functions. Applied to non-opening notes
                // only because openings already have their own incipit-specific scoring.
                scored.AddFeature("ParticipatingTone", ScoreParticipatingTone(candidate));
            }

            // Optional metrical salience (meter may or may not be primary; this is only a derived influence)
            scored.AddFeature("MetricalSalience", ScoreMetricalSalience(context));

            return scored;
        }

        /// <summary>
        /// Scores phrase-first notes based on corpus-derived incipit preferences.
        /// Uses the full statistical distribution of opening degrees from the corpus,
        /// weighting each degree proportionally to its observed frequency.
        /// Outliers are included according to their actual corpus proportion.
        /// </summary>
        private float ScorePhraseIncipit(int degree, StochasticChantPitchContext context)
        {
            float score = 0;

            // Apply corpus-derived incipit preferences if available
            // IncipitPreferredDegrees should contain ALL observed opening degrees
            // with their normalized frequency (0.0 to 1.0, summing to 1.0)
            if (_mode.IncipitPreferredDegrees.Count > 0)
            {
                if (_mode.IncipitPreferredDegrees.TryGetValue(degree, out float frequency))
                {
                    // Frequency is the proportion of corpus melodies that open on this degree.
                    // Scale by weight to get meaningful score impact.
                    // A degree with 30% frequency gets 30% of the max bonus.
                    score += frequency * _weights.IncipitPreferenceBonus;
                }
                // Degrees not in the dictionary were never observed in corpus openings.
                // No penalty applied - they simply get no incipit bonus.
            }
            else
            {
                // Fallback: If no corpus data, favor tonic and dominant as typical openings
                if (degree == _mode.Final)
                    score += _weights.IncipitPreferenceBonus * 0.5f;
                else if (degree == _mode.Dominant)
                    score += _weights.IncipitPreferenceBonus * 0.3f;
            }

            return score;
        }

        private bool IsInIncipitPhase(StochasticChantPitchContext context)
        {
            if (context == null || context.IncipitLockedIn)
                return false;

            int notesInPhrase = context.History.Count - context.PhraseStartIndex;
            return notesInPhrase < context.IncipitWindowSize;
        }

        private float GetModalClaritySteeringMultiplier()
        {
            int lockInWindow = _mode.IncipitLockInWindowSize;
            return lockInWindow switch
            {
                <= 1 => 0.35f,
                <= 7 => 0.75f,
                <= 10 => 1.0f,
                <= 15 => 1.15f,
                <= 20 => 1.35f,
                _ => 1.7f
            };
        }

        private float ScoreCharacteristicIncipit(int candidate, StochasticChantPitchContext context)
        {
            if (!IsInIncipitPhase(context))
                return 0;

            int notesInPhrase = context.History.Count - context.PhraseStartIndex;
            int characteristicWindow = Math.Min(3, context.IncipitWindowSize);
            if (notesInPhrase >= characteristicWindow)
                return 0;

            if (_mode.ModeNumber != 3)
                return 0;

            return candidate switch
            {
                0 => _weights.CharacteristicIncipitBonus,
                1 => _weights.CharacteristicIncipitBonus * 0.8f,
                _ => 0
            };
        }

        private float ScoreAmbitusIdentity(int candidate, StochasticChantPitchContext context)
        {
            if (!IsInIncipitPhase(context))
                return 0;

            if (_mode.ModeNumber is not (2 or 4 or 5))
                return 0;

            int minDegree = candidate;
            int maxDegree = candidate;
            for (int i = context.PhraseStartIndex; i < context.History.Count; i++)
            {
                int degree = context.History[i];
                if (degree < minDegree) minDegree = degree;
                if (degree > maxDegree) maxDegree = degree;
            }

            int notesInPhrase = context.History.Count - context.PhraseStartIndex;
            int midpoint = Math.Max(1, context.IncipitWindowSize / 2);
            bool hasBelowFinal = minDegree < _mode.Final;
            float score = 0;

            if (_mode.IsAuthentic)
            {
                if (candidate >= _mode.Final + RelativeExtremaIntervalThreshold)
                    score += _weights.AmbitusIdentityWeight;

                if (candidate < _mode.Final)
                    score -= _weights.AmbitusIdentityWeight * 1.1f;

                if (notesInPhrase >= midpoint && hasBelowFinal)
                    score -= _weights.AmbitusIdentityWeight * 0.9f;
            }
            else
            {
                if (candidate < _mode.Final)
                    score += _weights.AmbitusIdentityWeight;

                if (candidate > _mode.Dominant + RelativeExtremaIntervalThreshold)
                    score -= _weights.AmbitusIdentityWeight * 0.8f;

                if (notesInPhrase >= midpoint && !hasBelowFinal)
                    score -= _weights.AmbitusIdentityWeight * 1.1f;
            }

            return score;
        }

        /// <summary>
        /// Scores a candidate degree for modal clarity during the incipit window.
        /// Evaluates how much adding this degree would improve the Pearson correlation
        /// of the partial incipit against the target mode's reference profile.
        /// </summary>
        private float ScoreModalClarity(int candidate, StochasticChantPitchContext context)
        {
            if (_incipitProfiles == null || _incipitProfiles.Count == 0)
                return 0;

            // Extract the partial incipit from history (current phrase only)
            int phraseStart = context.PhraseStartIndex;
            int phraseLength = context.History.Count - phraseStart;
            var partialIncipit = new int[phraseLength];
            for (int i = 0; i < phraseLength; i++)
                partialIncipit[i] = context.History[phraseStart + i];

            double improvement = ModalIncipitProfileAnalyzer.EvaluateCandidateDegree(
                partialIncipit, candidate, _mode.ModeNumber, _incipitProfiles);

            return (float)(improvement * _weights.ModalClarityWeight * GetModalClaritySteeringMultiplier());
        }

        private float ScoreConfusionAvoidance(int candidate, StochasticChantPitchContext context)
        {
            if (!IsInIncipitPhase(context) || _incipitProfiles == null || _incipitProfiles.Count == 0)
                return 0;

            if (_mode.ConfusionPriorityModes == null || _mode.ConfusionPriorityModes.Count == 0)
                return 0;

            int phraseStart = context.PhraseStartIndex;
            int phraseLength = context.History.Count - phraseStart;
            var extended = new int[phraseLength + 1];
            for (int i = 0; i < phraseLength; i++)
                extended[i] = context.History[phraseStart + i];
            extended[^1] = candidate;

            var targetScore = ModalIncipitProfileAnalyzer.ScorePartialIncipit(extended, _mode.ModeNumber, _incipitProfiles);
            float penalty = 0;

            foreach (int rivalMode in _mode.ConfusionPriorityModes)
            {
                if (!_incipitProfiles.ContainsKey(rivalMode))
                    continue;

                var rivalScore = ModalIncipitProfileAnalyzer.ScorePartialIncipit(extended, rivalMode, _incipitProfiles);
                double separation = targetScore.Correlation - rivalScore.Correlation;
                double shortfall = ModalIncipitProfileAnalyzer.WinMarginThreshold - separation;

                if (shortfall > 0)
                {
                    penalty -= (float)(shortfall * _weights.ConfusionAvoidanceWeight);
                }
            }

            return penalty;
        }

        /// <summary>
        /// Scores phrase-transition candidates based on inter-phrase melodic continuity.
        /// Applied to the first note of non-first phrases to model custos/bridge-note behavior.
        /// Implements the PhraseTransitionModeling.md constraints:
        /// - Prefer conjunct motion (stepwise) from previous phrase ending
        /// - Penalize large leaps across phrase boundaries
        /// - Prefer ascending motion after a descending phrase ending (energy reset)
        /// </summary>
        private float ScorePhraseTransition(int candidate, StochasticChantPitchContext context)
        {
            float score = 0;

            // Only applies if we have previous phrase context
            if (!context.PreviousPhraseEndingDegree.HasValue)
                return score;

            int previousEnding = context.PreviousPhraseEndingDegree.Value;
            int intervalSize = CandidateProposer.GetIntervalSize(previousEnding, candidate);
            int direction = CandidateProposer.GetMotionDirection(previousEnding, candidate);

            // Inter-phrase interval constraints (per PhraseTransitionModeling.md section 3.3)
            // Preferred: Unison, second, third (intervals 0-2)
            // Acceptable: Fourth, fifth (intervals 3-4, especially to/from finalis or reciting tone)
            // Rare: Sixth or larger (requires strong modal justification)
            if (intervalSize <= 2)
            {
                // Conjunct motion (unison, second, or third) - melodically connected
                score += _weights.InterPhraseConjunctBonus;
            }
            else if (intervalSize >= 4)
            {
                // Large leap across phrase boundary - disrupts flow
                score += _weights.InterPhraseLeapPenalty;
            }
            // Intervals of 3 (fourth) are neutral - common in modal contexts

            // Directional reset: prefer ascending after descending phrase ending
            // Per PhraseTransitionModeling.md section 3.2: "Descending motion at end → ascending motion at start is preferred"
            if (context.PreviousPhraseEndingDirection == -1 && direction == 1)
            {
                // Previous phrase ended descending, this candidate ascends: energy renewal
                score += _weights.InterPhraseDirectionalResetBonus;
            }

            return score;
        }

        private float ScoreInitialPlacement(int degree)
        {
            float score = 0;

            // Slight penalty for extremes on first note
            int distanceFromFinal = Math.Abs(degree - _mode.Final);
            int ambitusRange = _mode.AmbitusHigh - _mode.AmbitusLow;
            if (distanceFromFinal > ambitusRange * 0.7f)
                score += _weights.NewExtremePenalty;

            return score;
        }

        private float ScoreMotion(int fromDegree, int toDegree)
        {
            float score = 0;

            if (CandidateProposer.IsRepeat(fromDegree, toDegree))
            {
                score += _weights.RepeatPenalty;
            }
            else if (CandidateProposer.IsStep(fromDegree, toDegree))
            {
                score += _weights.StepBonus;
            }
            else
            {
                // Leap
                int intervalSize = CandidateProposer.GetIntervalSize(fromDegree, toDegree);
                
                if (intervalSize == 2)
                    score += _leapPolicy.SmallLeapPenalty;
                else if (intervalSize == 3)
                    score += _leapPolicy.MediumLeapPenalty;
                else if (intervalSize == 4 || intervalSize == 5)
                    score += _leapPolicy.LargeLeapPenalty;
                else
                    score += _weights.LeapPenaltyBase * intervalSize;
            }

            return score;
        }

        private float ScoreDirectionalRun(int candidate, StochasticChantPitchContext context)
        {
            if (context.History.Count < 2)
                return 0;

            int currentDegree = context.History[^1];
            int previousDegree = context.History[^2];

            int previousDirection = CandidateProposer.GetMotionDirection(previousDegree, currentDegree);
            int currentDirection = CandidateProposer.GetMotionDirection(currentDegree, candidate);

            if (previousDirection != 0 && currentDirection == previousDirection)
            {
                // Continuation of directional run
                return _weights.DirectionalRunBonus;
            }
            else if (previousDirection != 0 && currentDirection == -previousDirection)
            {
                // Direction change
                return _weights.DirectionChangePenalty;
            }

            return 0;
        }

        private float ScoreLeapHandling(int fromDegree, int toDegree, StochasticChantPitchContext context)
        {
            float score = 0;

            bool currentIsLeap = CandidateProposer.IsLeap(fromDegree, toDegree);

            // Check for consecutive leaps
            if (context.History.Count >= 2 && currentIsLeap)
            {
                int previousDegree = context.History[^2];
                bool previousWasLeap = CandidateProposer.IsLeap(previousDegree, fromDegree);

                if (previousWasLeap)
                {
                    score += _leapPolicy.ConsecutiveLeapBasePenalty;
                }
            }

            // Check healing after leap
            if (context.History.Count >= 2)
            {
                int previousDegree = context.History[^2];
                bool previousWasLeap = CandidateProposer.IsLeap(previousDegree, fromDegree);

                if (previousWasLeap)
                {
                    int leapDirection = CandidateProposer.GetMotionDirection(previousDegree, fromDegree);
                    int healingDirection = CandidateProposer.GetMotionDirection(fromDegree, toDegree);
                    bool isHealingStep = CandidateProposer.IsStep(fromDegree, toDegree);

                    if (isHealingStep && healingDirection == -leapDirection)
                    {
                        // Proper healing
                        score += _leapPolicy.HealedLeapBonus;
                    }
                    else if (_leapPolicy.RelaxedHealingAllowed && CheckRelaxedHealing(context, toDegree))
                    {
                        // Relaxed healing pattern
                        score += _leapPolicy.RelaxedHealingBonus;
                    }
                    else
                    {
                        // Unhealed leap
                        score += _leapPolicy.UnhealedLeapPenalty;
                    }
                }
            }

            // Post-leap stepwise window enforcement
            if (currentIsLeap && context.StepsSinceLastLeap < context.RequiredStepwiseWindow)
            {
                score += _leapPolicy.PostLeapStepwisePenalty;
            }

            return score;
        }

        private bool CheckRelaxedHealing(StochasticChantPitchContext context, int candidate)
        {
            // Relaxed healing: leap ? upward step ? two downward steps
            // This is a forward-looking check, so we can't fully validate yet
            // For now, check if current move is an upward step after a leap
            if (context.History.Count < 2)
                return false;

            int currentDegree = context.History[^1];
            int direction = CandidateProposer.GetMotionDirection(currentDegree, candidate);

            return direction == 1 && CandidateProposer.IsStep(currentDegree, candidate);
        }

        /// <summary>
        /// Biases leap selection by direction × zone × mode class. Ascending leaps are
        /// favored in opening zones (Intonation) where the modal arc launches upward
        /// toward the Dominant; descending leaps are favored in closing zones
        /// (Mediation/Termination) where the line resolves back to the Final.
        /// Authentic modes have stronger directional energy than plagal modes.
        /// Step motion gets no bias here — that shaping lives in <see cref="ScoreDirectionalRun"/>.
        /// Magnitudes are deliberately small (the tuning-effects band) so the existing
        /// leap-size penalties remain the dominant influence on category-of-motion.
        /// </summary>
        private float ScoreLeapDirectionBias(int currentDegree, int candidate, StochasticChantPitchContext context)
        {
            // Apply only to leaps; steps are shaped elsewhere.
            if (!CandidateProposer.IsLeap(currentDegree, candidate))
                return 0f;

            int direction = CandidateProposer.GetMotionDirection(currentDegree, candidate);
            if (direction == 0)
                return 0f;

            float baseBias = LookupDirectionBias(_mode.IsAuthentic, context.CurrentZone, direction);
            return baseBias * _mode.LeapDirectionBiasStrength;
        }

        /// <summary>
        /// Internal zone × direction × mode-class table. The shape is corpus-driven
        /// and intentionally not user-exposed; only the per-mode magnitude multiplier
        /// (<see cref="ModeProfile.LeapDirectionBiasStrength"/>) is tunable.
        /// </summary>
        private static float LookupDirectionBias(bool isAuthentic, PhraseZone zone, int direction)
        {
            // direction: +1 = ascending, -1 = descending
            bool ascending = direction > 0;

            // Returns the bias for the given (mode class, zone, direction) cell.
            return (isAuthentic, zone, ascending) switch
            {
                // Authentic modes: stronger directional energy
                (true,  PhraseZone.Intonation,  true)  => +2f,
                (true,  PhraseZone.Intonation,  false) => -1f,
                (true,  PhraseZone.Recitation,  _)     =>  0f,
                (true,  PhraseZone.Mediation,   true)  => -1f,
                (true,  PhraseZone.Mediation,   false) => +1f,
                (true,  PhraseZone.Termination, true)  => -2f,
                (true,  PhraseZone.Termination, false) => +2f,

                // Plagal modes: weaker, since motion wraps around the Final
                (false, PhraseZone.Intonation,  true)  => +1f,
                (false, PhraseZone.Intonation,  false) => -1f,
                (false, PhraseZone.Recitation,  _)     =>  0f,
                (false, PhraseZone.Mediation,   true)  => -1f,
                (false, PhraseZone.Mediation,   false) => +1f,
                (false, PhraseZone.Termination, true)  => -1f,
                (false, PhraseZone.Termination, false) => +1f,

                _ => 0f,
            };
        }

        private float ScoreContour(int candidate, StochasticChantPitchContext context)
        {
            float score = 0;

            if (context.History.Count == 0)
                return 0;

            int currentMin = context.History[0];
            int currentMax = context.History[0];

            foreach (var degree in context.History)
            {
                if (degree < currentMin) currentMin = degree;
                if (degree > currentMax) currentMax = degree;
            }

            // Penalty for new extremes
            if (candidate < currentMin || candidate > currentMax)
            {
                score += _weights.NewExtremePenalty;
            }

            // Apex overshoot penalty (if we have apex info)
            // This would need more context from PhrasePlan
            
            return score;
        }

        private float ScoreDegreePreference(int degree)
        {
            float score = 0;

            if (_mode.PreferredDegrees.TryGetValue(degree, out float preference))
            {
                // Scale probability (0-1) to a meaningful weight range.
                // Uniform distribution (1/N) should have neutral effect;
                // values above baseline get bonus, below get penalty.
                int degreeCount = _mode.AmbitusHigh - _mode.AmbitusLow + 1;
                float baseline = degreeCount > 0 ? 1.0f / degreeCount : 0.08f;
                float deviation = preference - baseline;
                
                // Scale deviation to meaningful score impact
                // With 0.998 probability vs baseline ~0.08, deviation is ~0.92
                // Multiplier of 50 gives score impact of ~46 points
                float preferenceScore = deviation * _weights.DegreePreferenceWeight * 50.0f;
                score += preferenceScore;
                
                // Debug: log high-preference degrees
                if (preference > 0.15f)
                {
                    System.Diagnostics.Debug.WriteLine($"[ScoreDegreePreference] degree={degree}, pref={preference:F3}, baseline={baseline:F3}, deviation={deviation:F3}, score={preferenceScore:F1}");
                }
            }

            if (_mode.AvoidedDegrees.TryGetValue(degree, out float penalty))
            {
                score += penalty;
            }

            return score;
        }

        /// <summary>
        /// Local-emphasis score for participating tones. A participating tone is a
        /// secondary modal degree (relative to <see cref="ModeProfile.Final"/>) that
        /// the generator may emphasize locally to support, prepare, connect, echo,
        /// or stabilize stronger modal functions. It is weaker than the Final, the
        /// Dominant (Tenor/Repercussa), and any active cadential target, but stronger
        /// than an ordinary passing tone — so the bonus here is small by design.
        /// Returns 0 when the mode declares no participating tones.
        /// </summary>
        private float ScoreParticipatingTone(int degree)
        {
            if (_mode.ParticipatingTones == null || _mode.ParticipatingTones.Count == 0)
                return 0f;

            return _mode.ParticipatingTones.Contains(degree)
                ? _weights.ParticipatingToneBonus
                : 0f;
        }

        private float ScoreCadential(int candidate, StochasticChantPitchContext context)
        {
            var cadence = context.TargetCadencePattern;
            if (cadence == null)
                return 0;

            float score = 0;

            // Check if candidate aligns with cadence approach
            if (context.RemainingNotesBeforeCadence.HasValue &&
                context.RemainingNotesBeforeCadence.Value <= cadence.DegreeSequence.Count)
            {
                int cadenceIndex = cadence.DegreeSequence.Count - context.RemainingNotesBeforeCadence.Value;
                if (cadenceIndex >= 0 && cadenceIndex < cadence.DegreeSequence.Count)
                {
                    int expectedDegree = cadence.DegreeSequence[cadenceIndex];

                    if (candidate == expectedDegree)
                    {
                        score += _weights.CadenceLockBonus;
                    }
                    else
                    {
                        int deviation = Math.Abs(candidate - expectedDegree);
                        score += _weights.CadenceDeviationPenalty * deviation;
                    }
                }
            }

            return score;
        }

        private float ScoreMetricalSalience(StochasticChantPitchContext context)
        {
            if (_weights.MetricalSalienceWeight == 0.0f)
                return 0.0f;

            return context.MetricalSalienceAmount * _weights.MetricalSalienceWeight;
        }
    }

    /// <summary>
    /// Scored candidate with feature breakdown.
    /// </summary>
    public class ScoredCandidate
    {
        public int Degree { get; set; }
        public Dictionary<string, float> Features { get; set; } = new();
        public float TotalScore => CalculateTotalScore();

        public void AddFeature(string name, float value)
        {
            if (Features.ContainsKey(name))
                Features[name] += value;
            else
                Features[name] = value;
        }

        private float CalculateTotalScore()
        {
            float total = 0;
            foreach (var value in Features.Values)
            {
                total += value;
            }
            return total;
        }
    }

    /// <summary>
    /// Explicit scoring weights (all configurable).
    /// </summary>
    public class ScoringWeights
    {
        // Motion
        public float StepBonus { get; set; } = 5.0f;
        public float LeapPenaltyBase { get; set; } = -3.0f;
        public float RepeatPenalty { get; set; } = -2.0f;
        public float DirectionChangePenalty { get; set; } = -1.0f;
        public float DirectionalRunBonus { get; set; } = 2.0f;

        // Contour
        public float ApexOvershootPenalty { get; set; } = -5.0f;
        public float NewExtremePenalty { get; set; } = -3.0f;

        // Degree preference
        public float DegreePreferenceWeight { get; set; } = 1.0f;

        // Phrase incipit (first note of each phrase)
        // Bonus applied when the opening degree matches corpus-derived preferred degrees
        public float IncipitPreferenceBonus { get; set; } = 4.0f;

        // Modal clarity scoring within the incipit window (notes 2+ up to lock-in).
        // Biases note selection toward degrees that strengthen modal identification
        // per Krumhansl-Schmuckler-style correlation analysis.
        public float ModalClarityWeight { get; set; } = 3.0f;
        public float AmbitusIdentityWeight { get; set; } = 1.75f;
        public float CharacteristicIncipitBonus { get; set; } = 1.5f;
        public float ConfusionAvoidanceWeight { get; set; } = 4.0f;

        // Cadential
        public float CadenceLockBonus { get; set; } = 6.0f;
        public float CadenceDeviationPenalty { get; set; } = -2.5f;

        /// <summary>
        /// Local emphasis applied when a candidate degree appears in <see cref="ModeProfile.ParticipatingTones"/>.
        /// Per spec, this bonus is intentionally smaller than <see cref="CadenceLockBonus"/>,
        /// <see cref="ModalClarityWeight"/>, and <see cref="StepBonus"/> so participating tones
        /// remain subordinate to Final, Dominant (Tenor/Repercussa), and CadentialTarget while
        /// still rising above ordinary passing-tone weighting.
        /// </summary>
        public float ParticipatingToneBonus { get; set; } = 1.5f;

        // Metrical (or cycle) salience influence (organizational-principle dependent).
        public float MetricalSalienceWeight { get; set; } = 0.0f;

        // ===== PHRASE TRANSITION SCORING =====
        // Applied when scoring the first note of a non-first phrase to model
        // melodic continuity across phrase boundaries (custos/bridge note behavior).

        /// <summary>
        /// Bonus for stepwise motion (unison, second, or third) from previous phrase ending.
        /// Conjunct motion between phrases maintains melodic continuity.
        /// </summary>
        public float InterPhraseConjunctBonus { get; set; } = 4.0f;

        /// <summary>
        /// Penalty for large leaps (fourth or larger) from previous phrase ending.
        /// Large jumps across phrase boundaries disrupt melodic flow.
        /// </summary>
        public float InterPhraseLeapPenalty { get; set; } = -3.0f;

        /// <summary>
        /// Bonus for ascending motion when previous phrase ended with descending motion.
        /// Implements the "energy reset" pattern: descent → breath → renewal (ascent).
        /// </summary>
        public float InterPhraseDirectionalResetBonus { get; set; } = 2.0f;

        public static ScoringWeights CreateDefault()
        {
            return new ScoringWeights();
        }
    }
}

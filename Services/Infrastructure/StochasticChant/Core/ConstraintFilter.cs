using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Filters candidates based on hard (non-negotiable) constraints.
    /// Binary reject decisions only - no scoring.
    /// </summary>
    public class ConstraintFilter
    {
        private readonly ModeProfile _mode;
        private readonly LeapPolicy _leapPolicy;
        private readonly int _maxRepeatRun;
        private readonly Random _random;

        private sealed record CantusAmbitusProfile(int MinAllowed, int MaxAllowed, int MaxSpan);

        private static readonly IReadOnlyDictionary<int, CantusAmbitusProfile> CantusAmbitusByMode =
            new Dictionary<int, CantusAmbitusProfile>
            {
                // Corpus-derived bounds (based on actual max degrees found in melodies)
                // Mode 1: corpus shows degrees -2 to 8 (e.g., 001975m1)
                [1] = new CantusAmbitusProfile(MinAllowed: -2, MaxAllowed: 8, MaxSpan: 10),
                // Mode 2: corpus shows degrees -1 to 6
                [2] = new CantusAmbitusProfile(MinAllowed: -1, MaxAllowed: 6, MaxSpan: 7),
                // Mode 3: corpus shows degrees -2 to 7 (e.g., 001232m3, 002206m3)
                [3] = new CantusAmbitusProfile(MinAllowed: -2, MaxAllowed: 7, MaxSpan: 9),
                // Mode 4: corpus shows degrees -2 to 5
                [4] = new CantusAmbitusProfile(MinAllowed: -2, MaxAllowed: 5, MaxSpan: 7),
                // Mode 5: corpus shows degrees -2 to 7
                [5] = new CantusAmbitusProfile(MinAllowed: -2, MaxAllowed: 7, MaxSpan: 10),
                // Mode 6: corpus shows degrees -4 to 4 (e.g., 002475m8 shows -4)
                [6] = new CantusAmbitusProfile(MinAllowed: -4, MaxAllowed: 4, MaxSpan: 8),
                // Mode 7: corpus shows degrees -1 to 7 (e.g., 002012m7, 002282m7)
                [7] = new CantusAmbitusProfile(MinAllowed: -1, MaxAllowed: 7, MaxSpan: 9),
                // Mode 8: corpus shows degrees -4 to 5 (e.g., 002475m8)
                [8] = new CantusAmbitusProfile(MinAllowed: -4, MaxAllowed: 5, MaxSpan: 9)
            };

        private static bool TryGetEffectiveAmbitusBounds(
            int modeNumber,
            StochasticChantPitchContext context,
            out int minAllowed,
            out int maxAllowed,
            out int? maxSpan,
            out string source)
        {
            minAllowed = 0;
            maxAllowed = 0;
            maxSpan = null;
            source = string.Empty;

            if (context == null)
                return false;

            if (!context.UseCantusAmbitusProfile)
                return false;

            if (context.CantusAmbitusMinOverride.HasValue && context.CantusAmbitusMaxOverride.HasValue)
            {
                minAllowed = context.CantusAmbitusMinOverride.Value;
                maxAllowed = context.CantusAmbitusMaxOverride.Value;

                if (context.CantusAmbitusMaxSpanOverride.HasValue)
                    maxSpan = context.CantusAmbitusMaxSpanOverride.Value;

                source = "override";
                return true;
            }

            if (!CantusAmbitusByMode.TryGetValue(modeNumber, out var prof))
                return false;

            minAllowed = prof.MinAllowed;
            maxAllowed = prof.MaxAllowed;
            maxSpan = prof.MaxSpan;
            source = "cantus-p95";
            return true;
        }

        private static bool TryGetEffectiveInternalPhraseAmbitusBounds(
            int modeNumber,
            StochasticChantPitchContext context,
            out int minAllowed,
            out int maxAllowed,
            out int? maxSpan,
            out string source)
        {
            minAllowed = 0;
            maxAllowed = 0;
            maxSpan = null;
            source = string.Empty;

            if (context == null)
                return false;

            if (!context.UseCantusAmbitusProfileForInternalPhrases)
                return false;

            if (context.CantusInternalPhraseAmbitusMinOverride.HasValue && context.CantusInternalPhraseAmbitusMaxOverride.HasValue)
            {
                minAllowed = context.CantusInternalPhraseAmbitusMinOverride.Value;
                maxAllowed = context.CantusInternalPhraseAmbitusMaxOverride.Value;

                if (context.CantusInternalPhraseAmbitusMaxSpanOverride.HasValue)
                    maxSpan = context.CantusInternalPhraseAmbitusMaxSpanOverride.Value;

                source = "internal-override";
                return true;
            }

            if (!CantusAmbitusByMode.TryGetValue(modeNumber, out var prof))
                return false;

            minAllowed = prof.MinAllowed;
            maxAllowed = prof.MaxAllowed;
            maxSpan = prof.MaxSpan;
            source = "cantus-p95-internal";
            return true;
        }

        private readonly bool _hardRejectAmbitusViolation;
        private readonly bool _hardRejectMaxRepeatRunExceeded;
        private readonly bool _hardRejectMaxLeapSizeExceeded;
        private readonly bool _hardRejectForbiddenDegrees;
        private readonly bool _hardRejectUnreachableCadence;
        private readonly bool _hardRejectSmoothHillContours;
        private readonly bool _hardRejectRepeatedPatterns3To5;

        // Probability-based constraints (0-10 scale)
        private readonly float _oscillationAllowance;
        private readonly int _smoothHillContourLimit;
        private readonly float _repeatedPatternAllowance;
        private readonly float _consecutiveLeapsAllowance;
        private readonly float _unhealedLeapsAllowance;
        private readonly int _maxDirectionalRun;

        public ConstraintFilter(
            ModeProfile mode,
            LeapPolicy leapPolicy,
            int maxRepeatRun = 3,
            bool hardRejectSiteOscillation = false,
            bool hardRejectAmbitusViolation = true,
            bool hardRejectMaxRepeatRunExceeded = true,
            bool hardRejectMaxLeapSizeExceeded = true,
            bool hardRejectForbiddenDegrees = true,
            bool hardRejectSmoothHillContours = true,
            bool hardRejectRepeatedPatterns3To5 = true,
            bool hardRejectConsecutiveLeapsInStrictMode = true,
            bool hardRejectUnhealedLeapsInStrictMode = true,
            bool hardRejectUnreachableCadence = true,
            float oscillationAllowance = 0.0f,
            int smoothHillContourLimit = 7,
            float repeatedPatternAllowance = 0.0f,
            float consecutiveLeapsAllowance = 0.0f,
            float unhealedLeapsAllowance = 0.0f,
            int maxDirectionalRun = 10,
            int seed = 42)
        {
            _mode = mode ?? throw new ArgumentNullException(nameof(mode));
            _leapPolicy = leapPolicy ?? throw new ArgumentNullException(nameof(leapPolicy));
            _maxRepeatRun = maxRepeatRun;
            _random = new Random(seed);

            _hardRejectAmbitusViolation = hardRejectAmbitusViolation;
            _hardRejectMaxRepeatRunExceeded = hardRejectMaxRepeatRunExceeded;
            _hardRejectMaxLeapSizeExceeded = hardRejectMaxLeapSizeExceeded;
            _hardRejectForbiddenDegrees = hardRejectForbiddenDegrees;
            _hardRejectUnreachableCadence = hardRejectUnreachableCadence;

            _hardRejectSmoothHillContours = hardRejectSmoothHillContours;
            _hardRejectRepeatedPatterns3To5 = hardRejectRepeatedPatterns3To5;

            // Use probability-based values directly (no fallback needed - defaults are set at call site)
            _oscillationAllowance = oscillationAllowance;
            _smoothHillContourLimit = smoothHillContourLimit;
            _repeatedPatternAllowance = repeatedPatternAllowance;
            _consecutiveLeapsAllowance = consecutiveLeapsAllowance;
            _unhealedLeapsAllowance = unhealedLeapsAllowance;
            _maxDirectionalRun = maxDirectionalRun;
        }

        /// <summary>
        /// Filters candidates based on hard constraints.
        /// </summary>
        /// <param name="candidates">Candidate pitch degrees</param>
        /// <param name="context">Generation context with history</param>
        /// <returns>Filtered list of valid candidates</returns>
        public List<int> FilterCandidates(List<int> candidates, StochasticChantPitchContext context)
        {
            var valid = new List<int>();

            foreach (var candidate in candidates)
            {
                if (IsValidCandidate(candidate, context, out _))
                {
                    valid.Add(candidate);
                }
            }

            return valid;
        }

        /// <summary>
        /// Checks if a candidate satisfies all hard constraints.
        /// </summary>
        public bool IsValidCandidate(int candidate, StochasticChantPitchContext context, out string rejectionReason)
        {
            // Upper pitch limit (relative to dominant).
            // Policy:
            // - If exceed probability is 0, this ceiling is a *hard* constraint.
            // - If exceed probability is >0, the generator applies a per-step "unlock" that decides
            //   whether notes above the ceiling may be considered on that step.
            // Therefore, the filter only enforces the ceiling in the strict (0%) case.
            if (context.DegreesAboveDominantLimit.HasValue && context.ExceedUpperLimitProbability <= 0f)
            {
                int effectiveCeiling = context.ModeDominant + context.DegreesAboveDominantLimit.Value;
                if (candidate > effectiveCeiling)
                {
                    rejectionReason = $"Upper limit: {candidate} exceeds {context.ModeDominant}+{context.DegreesAboveDominantLimit.Value}={effectiveCeiling}";
                    return false;
                }
            }

            // Melody-wide ending-window constraint: keep the last window of the ENTIRE melody within a realistic upper range.
            // This applies regardless of phrase boundaries - if we're in the last N notes of the melody, enforce the max.
            if (context.RemainingNotesInMelody.HasValue &&
                context.RemainingNotesInMelody.Value <= context.EndingWindowSize)
            {
                if (candidate > context.FinalPhraseEndingWindowMaxAllowedDegree)
                {
                    rejectionReason = $"Melody ending-window max: {candidate} exceeds allowed max {context.FinalPhraseEndingWindowMaxAllowedDegree} in final {context.EndingWindowSize} notes";
                    return false;
                }
            }

            // Final-phrase ending-window constraint: keep the last window of the final phrase within a realistic upper range.
            // Apply it in the true terminal segment of the final phrase (within EndingWindowSize notes of phrase end,
            // including cadence degrees).
            if (context.IsFinalPhrase &&
                context.RemainingNotesInPhrase.HasValue &&
                context.RemainingNotesInPhrase.Value <= context.EndingWindowSize)
            {
                if (WouldExceedFinalPhraseEndingWindowMax(
                    context.History,
                    context.PhraseStartIndex,
                    candidate,
                    context.EndingWindowSize,
                    context.FinalPhraseEndingWindowMaxAllowedDegree))
                {
                    rejectionReason = $"Ending-window max too high: {candidate} exceeds allowed max {context.FinalPhraseEndingWindowMaxAllowedDegree} in final window";
                    return false;
                }
            }

            // Hard Constraint 1: Ambitus violation
            if (_hardRejectAmbitusViolation)
            {
                int low = _mode.AmbitusLow;
                int high = _mode.AmbitusHigh;
                int? maxSpan = null;
                string boundsSource = "mode";

                if (TryGetEffectiveAmbitusBounds(_mode.ModeNumber, context, out var profMin, out var profMax, out var profSpan, out var source))
                {
                    low = profMin;
                    high = profMax;
                    maxSpan = profSpan;
                    boundsSource = source;
                }

                if (candidate < low || candidate > high)
                {
                    rejectionReason = $"Ambitus violation ({boundsSource}): {candidate} outside [{low}, {high}]";
                    return false;
                }

                // Additionally enforce Cantus-derived ambitus bounds per internal phrase (non-final phrases).
                // This evaluates only the current phrase segment (History[PhraseStartIndex..] plus candidate),
                // not the full melody history.
                if (!context.IsFinalPhrase &&
                    context.PhraseStartIndex >= 0 &&
                    context.PhraseStartIndex <= context.History.Count &&
                    TryGetEffectiveInternalPhraseAmbitusBounds(_mode.ModeNumber, context, out var phrMin, out var phrMax, out var phrSpan, out var phrSource))
                {
                    if (candidate < phrMin || candidate > phrMax)
                    {
                        rejectionReason = $"Phrase ambitus violation ({phrSource}): {candidate} outside [{phrMin}, {phrMax}]";
                        return false;
                    }

                    if (phrSpan.HasValue && phrSpan.Value > 0)
                    {
                        int currentMin = candidate;
                        int currentMax = candidate;

                        for (int i = context.PhraseStartIndex; i < context.History.Count; i++)
                        {
                            int v = context.History[i];
                            if (v < currentMin) currentMin = v;
                            if (v > currentMax) currentMax = v;
                        }

                        int span = currentMax - currentMin;
                        if (span > phrSpan.Value)
                        {
                            rejectionReason = $"Phrase ambitus span violation ({phrSource}): span {span} > {phrSpan.Value}";
                            return false;
                        }
                    }
                }

                if (maxSpan.HasValue && maxSpan.Value > 0)
                {
                    int currentMin = candidate;
                    int currentMax = candidate;

                    for (int i = 0; i < context.History.Count; i++)
                    {
                        int v = context.History[i];
                        if (v < currentMin) currentMin = v;
                        if (v > currentMax) currentMax = v;
                    }

                    int span = currentMax - currentMin;
                    if (span > maxSpan.Value)
                    {
                        rejectionReason = $"Ambitus span violation ({boundsSource}): span {span} > {maxSpan.Value}";
                        return false;
                    }
                }
            }

            // Check if this candidate has very high preference (exempt from some constraints)
            bool isHighPreference = _mode.PreferredDegrees.TryGetValue(candidate, out float pref) && pref > 0.5f;

            // Hard Constraint 2: Max repeat run exceeded
            // EXEMPT high-preference degrees from this constraint - if user wants 98% on one degree, allow repeats
            if (_hardRejectMaxRepeatRunExceeded && context.History.Count > 0 && !isHighPreference)
            {
                int currentDegree = context.History[^1];
                if (candidate == currentDegree)
                {
                    int repeatCount = CountRecentRepeats(context.History, currentDegree);
                    if (repeatCount >= _maxRepeatRun)
                    {
                        rejectionReason = $"Max repeat run exceeded: {repeatCount} >= {_maxRepeatRun}";
                        return false;
                    }
                }
            }

            // Hard Constraint 3: Leap size > MaxAllowedLeapSize
            // EXEMPT high-preference degrees - allow larger leaps to reach preferred pitches.
            // SOLE-GATE exception for the Final↔Dominant pair: when the source/destination
            // are the mode's Final and Dominant (in either direction) and the interval would
            // exceed the standard cap, the per-mode InitiumLeapFrequency / BoundaryLeapFrequency
            // are the sole determinants. The high-preference exemption does not apply here —
            // a Final↔Dominant P5 must not slip through merely because the Dominant carries a
            // preference weight.
            int effectiveMaxLeap = isHighPreference ? Math.Max(6, _leapPolicy.MaxAllowedLeapSize) : _leapPolicy.MaxAllowedLeapSize;
            if (_hardRejectMaxLeapSizeExceeded && context.History.Count > 0)
            {
                int currentDegree = context.History[^1];
                int intervalSize = CandidateProposer.GetIntervalSize(currentDegree, candidate);

                bool isFinalDominantPair =
                    (currentDegree == _mode.Final && candidate == _mode.Dominant)
                    || (currentDegree == _mode.Dominant && candidate == _mode.Final);

                if (isFinalDominantPair && intervalSize > _leapPolicy.MaxAllowedLeapSize)
                {
                    if (!IsStructuralLeapGestureAllowed(currentDegree, candidate, context))
                    {
                        rejectionReason = $"Structural Final↔Dominant leap rejected (gesture probability did not fire)";
                        return false;
                    }
                }
                else if (intervalSize > effectiveMaxLeap)
                {
                    rejectionReason = $"Leap too large: {intervalSize} > {effectiveMaxLeap}";
                    return false;
                }
            }

            // Hard Constraint 4: Forbidden degree
            if (_hardRejectForbiddenDegrees)
            {
                if (_mode.AvoidedDegrees.TryGetValue(candidate, out float penalty) && penalty <= -1000)
                {
                    rejectionReason = $"Forbidden degree: {candidate}";
                    return false;
                }
            }

            // Hard Constraint 4.5: SITe oscillation patterns (probability-based)
            if (_oscillationAllowance < 10.0f && context.History.Count >= 3)
            {
                if (WouldCreateOrContinueSiteOscillation(context.History, candidate))
                {
                    // Apply probabilistic rejection: random(0-10) >= allowance means reject
                    // allowance=0 means always reject, allowance=10 means always allow
                    if (_random.NextDouble() * 10.0 >= _oscillationAllowance)
                    {
                        rejectionReason = "Oscillation forbidden (SITe): candidate would create/continue a short neighbor-toggle cycle";
                        return false;
                    }
                }
            }

            // Hard Constraint 4.55: Incipit subtonic avoidance
            // Reject degree -2 (B natural in Dorian, etc.) within the incipit window.
            // The subtonic creates tritone implications that are problematic in phrase openings.
            if (context.AvoidSubtonicInIncipit && !context.IncipitLockedIn && candidate == -2)
            {
                int notesInCurrentPhrase = context.History.Count - context.PhraseStartIndex;
                if (notesInCurrentPhrase < context.IncipitWindowSize)
                {
                    rejectionReason = $"Incipit constraint: degree -2 (subtonic) forbidden in first {context.IncipitWindowSize} notes";
                    return false;
                }
            }

            // Hard Constraint 4.6: Smooth-hill contours (length-based limit)
            // max limit is open-ended; callers choose values like 7.
            if (_hardRejectSmoothHillContours && _smoothHillContourLimit >= 2)
            {
                if (WouldCreateOrContinueSmoothHill(context.History, candidate, _smoothHillContourLimit, out string hillReason))
                {
                    rejectionReason = hillReason;
                    return false;
                }
            }

            // Hard Constraint 4.7: Reject short repeated patterns (probability-based)
            if (_hardRejectRepeatedPatterns3To5 && _repeatedPatternAllowance < 10.0f)
            {
                if (WouldCreateRepeatedPatternInHistory(context.History, candidate, minPatternLength: 3, maxPatternLength: 6, out string patternReason))
                {
                    // Apply probabilistic rejection
                    if (_random.NextDouble() * 10.0 >= _repeatedPatternAllowance)
                    {
                        rejectionReason = patternReason;
                        return false;
                    }
                }
            }

            // Hard Constraint 4.8: Max directional run exceeded
            if (_maxDirectionalRun >= 3 && _maxDirectionalRun <= 10 && context.History.Count >= _maxDirectionalRun - 1)
            {
                if (WouldExceedDirectionalRun(context.History, candidate, _maxDirectionalRun, out string directionReason))
                {
                    rejectionReason = directionReason;
                    return false;
                }
            }

            // Consecutive-leap and strict-mode healing constraints.
            // The consecutive-leap gate is the sole source of truth: the slider
            // (_consecutiveLeapsAllowance) governs the probability in both soft and
            // strict modes. Destination preference does NOT override — a leap landing
            // on a strongly preferred pitch is still rejected when stacked on a prior
            // leap, because two consecutive leaps to a preferred target (a third then
            // a fourth landing on the Dominant, say) are unmusical in the corpus
            // regardless of how desirable the target degree is in isolation.
            if (context.History.Count >= 2)
            {
                int currentDegree = context.History[^1];
                int previousDegree = context.History[^2];

                bool currentIsLeap = CandidateProposer.IsLeap(previousDegree, currentDegree);
                bool candidateIsLeap = CandidateProposer.IsLeap(currentDegree, candidate);

                if (_consecutiveLeapsAllowance < 10.0f
                    && currentIsLeap
                    && candidateIsLeap)
                {
                    if (_random.NextDouble() * 10.0 >= _consecutiveLeapsAllowance)
                    {
                        rejectionReason = _leapPolicy.StrictMode
                            ? "Strict mode: consecutive leaps forbidden"
                            : "Consecutive leaps forbidden";
                        System.Diagnostics.Debug.WriteLine($"[ConstraintFilter] Reject consecutive leaps: prev={previousDegree}, cur={currentDegree}, cand={candidate}, allowance={_consecutiveLeapsAllowance}, strict={_leapPolicy.StrictMode}");
                        return false;
                    }
                }

                // Strict Mode Constraints (only enforced if StrictMode == true).
                // Applies regardless of high-preference status: the healing contract
                // is structural, not a soft preference.
                if (_leapPolicy.StrictMode)
                {
                    // Strict Constraint 2: Leap without immediate opposite-direction healing (probability-based)
                    if (_unhealedLeapsAllowance < 10.0f && _leapPolicy.RequireImmediateHealing && currentIsLeap)
                    {
                        int leapDirection = CandidateProposer.GetMotionDirection(previousDegree, currentDegree);
                        int healingDirection = CandidateProposer.GetMotionDirection(currentDegree, candidate);

                        bool isHealingStep = CandidateProposer.IsStep(currentDegree, candidate);
                        bool isOppositeDirection = healingDirection == -leapDirection;

                        if (!(isHealingStep && isOppositeDirection))
                        {
                            if (_random.NextDouble() * 10.0 >= _unhealedLeapsAllowance)
                            {
                                rejectionReason = "Strict mode: leap must be healed immediately with opposite-direction step";
                                return false;
                            }
                        }
                    }
                }
            }

            // Hard Constraint 5: Cadence unreachable within remaining notes
            if (_hardRejectUnreachableCadence && context.RemainingNotesBeforeCadence.HasValue &&
                context.TargetCadencePattern != null)
            {
                if (!IsCadenceReachable(candidate, context))
                {
                    rejectionReason = "Cadence unreachable within remaining notes";
                    return false;
                }
            }

            rejectionReason = string.Empty;
            return true;
        }

        private static bool WouldExceedFinalPhraseEndingWindowMax(
            List<int> history,
            int phraseStartIndex,
            int candidate,
            int endingWindowSize,
            int maxAllowed)
        {
            if (endingWindowSize <= 0)
                return false;

            if (phraseStartIndex < 0)
                phraseStartIndex = 0;

            if (phraseStartIndex > history.Count)
                phraseStartIndex = history.Count;

            int phraseCount = (history.Count - phraseStartIndex) + 1;
            int phraseStart = Math.Max(0, phraseCount - endingWindowSize);
            int start = phraseStartIndex + phraseStart;
            int end = history.Count + 1;

            int max = int.MinValue;
            for (int i = start; i < end; i++)
            {
                int v = i < history.Count ? history[i] : candidate;
                if (v > max)
                    max = v;
            }

            return max > maxAllowed;
        }

        /// <summary>
        /// Counts how many consecutive repeats of a degree appear at end of history.
        /// </summary>
        private int CountRecentRepeats(List<int> history, int degree)
        {
            int count = 0;
            for (int i = history.Count - 1; i >= 0; i--)
            {
                if (history[i] == degree)
                    count++;
                else
                    break;
            }
            return count;
        }

        /// <summary>
        /// Determines whether an oversized leap from <paramref name="currentDegree"/> to
        /// <paramref name="candidate"/> qualifies as one of the two structural Final↔Dominant
        /// gestures (initium or boundary) and the mode's per-gesture probability fires.
        /// Ascending direction is preferred; descending direction is damped to one quarter.
        /// </summary>
        private bool IsStructuralLeapGestureAllowed(
            int currentDegree,
            int candidate,
            StochasticChantPitchContext context)
        {
            int final = _mode.Final;
            int dominant = _mode.Dominant;

            bool isFinalDominantEndpoints =
                (currentDegree == final && candidate == dominant)
                || (currentDegree == dominant && candidate == final);

            if (!isFinalDominantEndpoints)
                return false;

            bool ascending = candidate > currentDegree;

            bool isInitiumGesture =
                context.History.Count == context.PhraseStartIndex + 1
                && currentDegree == final
                && candidate == dominant;

            bool isBoundaryGesture =
                context.History.Count > 0
                && context.History.Count == context.PhraseStartIndex
                && context.PreviousPhraseEndingDegree.HasValue;

            float probability = 0f;
            if (isInitiumGesture)
                probability = Math.Clamp(_mode.InitiumLeapFrequency, 0f, 1f);
            else if (isBoundaryGesture)
                probability = Math.Clamp(_mode.BoundaryLeapFrequency, 0f, 1f);
            else
                return false;

            if (probability <= 0f)
                return false;

            if (_random.NextDouble() >= probability)
                return false;

            // Ascending preferred per spec; descending damped to 1/4.
            if (!ascending && _random.NextDouble() >= 0.25)
                return false;

            return true;
        }

        /// <summary>
        /// Checks if the target cadence can be reached from candidate within remaining notes.
        /// Simplified heuristic: checks if interval to first cadence degree is reachable.
        /// </summary>
        private bool IsCadenceReachable(int candidateDegree, StochasticChantPitchContext context)
        {
            var degreeSequence = context.TargetCadencePattern?.DegreeSequence;

            if (degreeSequence == null || degreeSequence.Count == 0)
                return true;

            int remaining = context.RemainingNotesBeforeCadence ?? int.MaxValue;
            if (remaining <= 0)
                return true;

            int firstCadenceDegree = degreeSequence[0];
            int distanceToCadence = Math.Abs(candidateDegree - firstCadenceDegree);

            int minNotesNeeded = (int)Math.Ceiling(distanceToCadence / 2.0);
            return minNotesNeeded <= remaining;
        }

        private static bool WouldCreateOrContinueSiteOscillation(List<int> history, int candidate)
        {
            // Detect ABAB toggles: A,B,A -> candidate=B
            if (history.Count >= 3)
            {
                int a = history[^3];
                int b = history[^2];
                int a2 = history[^1];
                if (a == a2 && candidate == b && a != b)
                    return true;
            }

            // Detect pivot oscillations: A,B,A,C,A -> candidate=B or C
            if (history.Count >= 5)
            {
                int a = history[^5];
                int b = history[^4];
                int a2 = history[^3];
                int c = history[^2];
                int a3 = history[^1];

                if (a == a2 && a == a3 && b != a && c != a && b != c)
                {
                    if (candidate == b || candidate == c)
                        return true;
                }
            }

            return false;
        }

        private static bool WouldCreateOrContinueSmoothHill(List<int> history, int candidate, int maxHillLength, out string rejectionReason)
        {
            rejectionReason = string.Empty;

            // Need enough history to evaluate a hill completion / repetition.
            // We treat a "hill" as: strictly monotone ascent in equal step sizes, then strictly monotone descent
            // of the same step size back to the start pitch.
            if (history.Count == 0)
                return false;

            var extended = new List<int>(history.Count + 1);
            extended.AddRange(history);
            extended.Add(candidate);

            // Try to detect a completed hill ending at the new candidate.
            if (TryGetHillSpanEndingAtEnd(extended, out int startIndex, out int endIndex))
            {
                int hillLength = endIndex - startIndex + 1;

                // Reject if hill length meets or exceeds the limit
                if (hillLength >= maxHillLength)
                {
                    rejectionReason = $"Smooth hill forbidden: length {hillLength} meets/exceeds limit {maxHillLength}";

                    // If there is an immediately preceding hill of identical contour length/shape, reject as repeated hill.
                    if (startIndex > 0)
                    {
                        int prevEnd = startIndex - 1;
                        if (TryGetHillSpanEndingAt(extended, prevEnd, out int prevStart, out int prevEnd2))
                        {
                            int prevLen = prevEnd2 - prevStart + 1;

                            if (hillLength == prevLen && AreHillsShapeEquivalent(extended, prevStart, prevEnd2, startIndex, endIndex))
                            {
                                rejectionReason = $"Smooth hill forbidden: repeated hill (length {hillLength})";
                            }
                        }
                    }

                    return true;
                }
            }

            // Also reject if the candidate would *extend* an in-progress smooth hill (more than maxHillLength)
            // and we are already clearly in the descent portion.
            if (WouldExtendHillInProgress(extended, maxHillLength))
            {
                rejectionReason = $"Smooth hill forbidden: continuing beyond limit {maxHillLength}";
                return true;
            }

            return false;
        }

        private static bool WouldExtendHillInProgress(List<int> seq, int maxHillLength)
        {
            // Look at the tail and see if it matches: ascending run (>=3) in equal steps, then started descending
            // in same step size, and candidate continues that descent.
            if (seq.Count < 6)
                return false;

            int n = seq.Count;
            int goalStep = seq[n - 1] - seq[n - 2];
            if (goalStep == 0)
                return false;

            // Require that last motion is descending.
            if (goalStep >= 0)
                return false;

            int stepSize = -goalStep;

            // Count descent run at end with same step size.
            int descentLen = 1;
            for (int i = n - 2; i >= 1; i--)
            {
                int d = seq[i] - seq[i - 1];
                if (d == -stepSize)
                    descentLen++;
                else
                    break;
            }

            // Need at least 2 descending steps to consider it a hill descent.
            if (descentLen < 2)
                return false;

            int descentStartIndex = (n - 1) - descentLen;

            // Now require an ascending run immediately before descentStartIndex with matching +stepSize.
            int ascendLen = 0;
            for (int i = descentStartIndex; i >= 1; i--)
            {
                int d = seq[i] - seq[i - 1];
                if (d == stepSize)
                    ascendLen++;
                else
                    break;
            }

            // Require at least 3 ascending steps (4 notes) to avoid rejecting normal small arches.
            if (ascendLen < 3)
                return false;

            // Check if total hill length exceeds the limit
            int totalHillLength = ascendLen + descentLen + 1; // +1 for the peak note
            return totalHillLength > maxHillLength;
        }

        private static bool TryGetHillSpanEndingAtEnd(List<int> seq, out int startIndex, out int endIndex)
        {
            return TryGetHillSpanEndingAt(seq, seq.Count - 1, out startIndex, out endIndex);
        }

        private static bool TryGetHillSpanEndingAt(List<int> seq, int endAtIndex, out int startIndex, out int endIndex)
        {
            startIndex = -1;
            endIndex = -1;

            if (endAtIndex < 6) // minimum 7 notes for 0,+1,+2,+3,+2,+1,0
                return false;

            endIndex = endAtIndex;

            // Determine descent step size (must be constant and negative).
            int stepDown = seq[endIndex] - seq[endIndex - 1];
            if (stepDown >= 0)
                return false;

            int stepSize = -stepDown;

            // Walk backwards over constant descent steps.
            int peakIndex = endIndex - 1;
            while (peakIndex > 0 && (seq[peakIndex] - seq[peakIndex - 1]) == -stepSize)
            {
                peakIndex--;
            }

            // peakIndex is now the first index of the descending segment (peak note).
            int firstDescentIndex = peakIndex + 1;
            if (firstDescentIndex >= endIndex - 1)
                return false;

            // Walk backwards over constant ascent steps with +stepSize.
            int start = peakIndex;
            while (start > 0 && (seq[start] - seq[start - 1]) == stepSize)
            {
                start--;
            }

            startIndex = start;

            // Require enough ascent and descent to match the user's examples.
            int ascendSteps = peakIndex - startIndex;
            int descentSteps = endIndex - peakIndex;
            if (ascendSteps < 3 || descentSteps < 3)
                return false;

            // Require that we return exactly to the starting pitch.
            if (seq[endIndex] != seq[startIndex])
                return false;

            // Require symmetry in step counts (strict hill).
            if (ascendSteps != descentSteps)
                return false;

            // Ensure strictness (no flats) is already implied by constant nonzero stepSize.
            return true;
        }

        private static bool AreHillsShapeEquivalent(List<int> seq, int startA, int endA, int startB, int endB)
        {
            // Compare by interval sequence (transposition-invariant).
            int lenA = endA - startA;
            int lenB = endB - startB;
            if (lenA != lenB)
                return false;

            for (int i = 0; i < lenA; i++)
            {
                int da = seq[startA + i + 1] - seq[startA + i];
                int db = seq[startB + i + 1] - seq[startB + i];
                if (da != db)
                    return false;
            }

            return true;
        }

        private static bool WouldCreateImmediateRepeatedPattern(
            List<int> history,
            int candidate,
            int minPatternLength,
            int maxPatternLength,
            out string rejectionReason)
        {
            rejectionReason = string.Empty;

            if (minPatternLength < 1 || maxPatternLength < minPatternLength)
                return false;

            // We check whether appending `candidate` causes the last N notes
            // to exactly repeat the previous N notes, for any N in [minPatternLength, maxPatternLength].
            // This bans direct repeated n-grams like ABCABC (N=3), ABCDABCD (N=4), etc.
            int totalCount = history.Count + 1;

            for (int n = minPatternLength; n <= maxPatternLength; n++)
            {
                if (totalCount < 2 * n)
                    continue;

                // Compare last n to the n before it.
                // Indices in the extended sequence (history + candidate): [0..history.Count-1] then candidate at [history.Count]
                for (int i = 0; i < n; i++)
                {
                    int leftIndex = totalCount - (2 * n) + i;
                    int rightIndex = totalCount - n + i;

                    int left = GetExtendedAt(history, candidate, leftIndex);
                    int right = GetExtendedAt(history, candidate, rightIndex);

                    if (left != right)
                        goto NextN;
                }

                rejectionReason = $"Contour forbidden: repeated {n}-note pattern";
                return true;

            NextN:
                ;
            }

            return false;
        }

        private static bool WouldCreateRepeatedPatternInHistory(
            List<int> history,
            int candidate,
            int minPatternLength,
            int maxPatternLength,
            out string rejectionReason)
        {
            rejectionReason = string.Empty;

            if (minPatternLength < 1 || maxPatternLength < minPatternLength)
                return false;

            int extendedCount = history.Count + 1;
            if (extendedCount < minPatternLength)
                return false;

            for (int n = minPatternLength; n <= maxPatternLength; n++)
            {
                if (extendedCount < n + 1)
                    continue;

                int tailStart = extendedCount - n;

                // Search any earlier occurrence that does not overlap the tail.
                for (int start = 0; start <= tailStart - n; start++)
                {
                    bool match = true;
                    for (int i = 0; i < n; i++)
                    {
                        int a = GetExtendedAt(history, candidate, start + i);
                        int b = GetExtendedAt(history, candidate, tailStart + i);
                        if (a != b)
                        {
                            match = false;
                            break;
                        }
                    }

                    if (match)
                    {
                        rejectionReason = $"Contour forbidden: repeated {n}-note pattern";
                        return true;
                    }
                }
            }

            return false;
        }

        private static int GetExtendedAt(List<int> history, int candidate, int index)
        {
            return index < history.Count ? history[index] : candidate;
        }

        /// <summary>
        /// Checks if adding the candidate would create a directional run exceeding the limit.
        /// A directional run is consecutive notes all ascending or all descending.
        /// </summary>
        private static bool WouldExceedDirectionalRun(List<int> history, int candidate, int maxRun, out string rejectionReason)
        {
            rejectionReason = string.Empty;

            if (history.Count < 2)
                return false;

            // Build extended history including candidate
            var extended = new List<int>(history.Count + 1);
            extended.AddRange(history);
            extended.Add(candidate);

            // Count current directional run ending at the candidate
            int runLength = 1;
            int lastDirection = 0;

            for (int i = extended.Count - 1; i > 0; i--)
            {
                int direction = Math.Sign(extended[i] - extended[i - 1]);

                // Skip repeats (direction = 0)
                if (direction == 0)
                    continue;

                if (lastDirection == 0)
                {
                    // First non-repeat interval
                    lastDirection = direction;
                    runLength = 2; // Two notes form the start of a run
                }
                else if (direction == lastDirection)
                {
                    // Continue in same direction
                    runLength++;
                }
                else
                {
                    // Direction changed - run ends
                    break;
                }
            }

            if (runLength > maxRun)
            {
                string directionName = lastDirection > 0 ? "ascending" : "descending";
                rejectionReason = $"Max directional run exceeded: {runLength} consecutive {directionName} notes (limit={maxRun})";
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Context for constraint checking during generation.
    /// </summary>
    public class StochasticChantPitchContext
    {
        /// <summary>
        /// History of generated pitch degrees (most recent last).
        /// </summary>
        public List<int> History { get; set; } = new();

        /// <summary>
        /// Start index (inclusive) of the current phrase within <see cref="History"/>.
        /// When set, phrase-local constraints should operate on History[PhraseStartIndex..].
        /// </summary>
        public int PhraseStartIndex { get; set; } = 0;

        /// <summary>
        /// Current phrase index (0-based).
        /// </summary>
        public int CurrentPhraseIndex { get; set; } = 0;

        /// <summary>
        /// True if the generator is currently producing the final phrase.
        /// </summary>
        public bool IsFinalPhrase { get; set; } = false;

        /// <summary>
        /// Size of the terminal window used for final phrase constraints.
        /// This is count-based (notes), not chronon time.
        /// </summary>
        public int EndingWindowSize { get; set; } = 12;

        /// <summary>
        /// Remaining notes in the current phrase including cadence degrees.
        /// When set, terminal-window constraints can be applied based on true phrase tail position.
        /// </summary>
        public int? RemainingNotesInPhrase { get; set; }

        /// <summary>
        /// Remaining notes in the ENTIRE melody (across all remaining phrases).
        /// Used to apply ending-window constraints across phrase boundaries.
        /// </summary>
        public int? RemainingNotesInMelody { get; set; }

        /// <summary>
        /// Maximum allowed degree within the final phrase ending window.
        /// Corpus default is 5.
        /// </summary>
        public int FinalPhraseEndingWindowMaxAllowedDegree { get; set; } = 5;

        /// <summary>
        /// Current zone within the phrase.
        /// </summary>
        public PhraseZone CurrentZone { get; set; } = PhraseZone.Intonation;

        /// <summary>
        /// Target cadence pattern for current phrase (if applicable).
        /// Preferred over <see cref="TargetCadence"/>.
        /// </summary>
        public CadencePattern? TargetCadencePattern { get; set; }

        /// <summary>
        /// Number of notes remaining before cadence must begin (if applicable).
        /// </summary>
        public int? RemainingNotesBeforeCadence { get; set; }

        /// <summary>
        /// Position within current phrase (0.0 to 1.0).
        /// </summary>
        public float PhrasePosition { get; set; } = 0.0f;

        /// <summary>
        /// Number of steps since last leap (for soft-mode enforcement).
        /// </summary>
        public int StepsSinceLastLeap { get; set; } = 0;

        /// <summary>
        /// Required stepwise window after last leap (probabilistically determined).
        /// </summary>
        public int RequiredStepwiseWindow { get; set; } = 0;

        /// <summary>
        /// Optional proxy position for metrical salience scoring.
        /// This is not chronon time; it is an index-like position within the current local plan.
        /// </summary>
        public long? MetricalProxyPosition { get; set; }

        /// <summary>
        /// Optional proxy period (in the same units as <see cref="MetricalProxyPosition"/>)
        /// for interpreting metrical cycles locally.
        /// </summary>
        public long? MetricalProxyPeriod { get; set; }

        /// <summary>
        /// Sampled metrical (or cycle) salience amount for the current position.
        /// Organizational principle determines its meaning/range.
        /// </summary>
        public float MetricalSalienceAmount { get; set; } = 0.0f;

        /// <summary>
        /// If true, applies corpus-derived Cantus ambitus bounds (per mode) in addition to ModeProfile ambitus.
        /// </summary>
        public bool UseCantusAmbitusProfile { get; set; } = false;

        /// <summary>
        /// If true, applies corpus-derived Cantus ambitus bounds (per mode) to the current phrase segment
        /// for non-final phrases.
        /// </summary>
        public bool UseCantusAmbitusProfileForInternalPhrases { get; set; } = false;

        /// <summary>
        /// Optional override for Cantus ambitus lower bound (RelativeSteps min).
        /// If set, <see cref="CantusAmbitusMaxOverride"/> must also be set.
        /// </summary>
        public int? CantusAmbitusMinOverride { get; set; }

        /// <summary>
        /// Optional override for Cantus ambitus upper bound (RelativeSteps max).
        /// If set, <see cref="CantusAmbitusMinOverride"/> must also be set.
        /// </summary>
        public int? CantusAmbitusMaxOverride { get; set; }

        /// <summary>
        /// Optional override for Cantus ambitus maximum span (max-min).
        /// </summary>
        public int? CantusAmbitusMaxSpanOverride { get; set; }

        /// <summary>
        /// Optional override for internal-phrase Cantus ambitus lower bound (RelativeSteps min).
        /// If set, <see cref="CantusInternalPhraseAmbitusMaxOverride"/> must also be set.
        /// </summary>
        public int? CantusInternalPhraseAmbitusMinOverride { get; set; }

        /// <summary>
        /// Optional override for internal-phrase Cantus ambitus upper bound (RelativeSteps max).
        /// If set, <see cref="CantusInternalPhraseAmbitusMinOverride"/> must also be set.
        /// </summary>
        public int? CantusInternalPhraseAmbitusMaxOverride { get; set; }

        /// <summary>
        /// Optional override for internal-phrase Cantus ambitus maximum span (max-min).
        /// </summary>
        public int? CantusInternalPhraseAmbitusMaxSpanOverride { get; set; }

        /// <summary>
        /// The mode's dominant degree. Used to compute the effective upper pitch limit.
        /// </summary>
        public int ModeDominant { get; set; } = 5;

        /// <summary>
        /// Maximum degrees above the mode's dominant that the melody may reach.
        /// Effective ceiling = ModeDominant + DegreesAboveDominantLimit.
        /// Set to null or int.MaxValue to disable.
        /// </summary>
        public int? DegreesAboveDominantLimit { get; set; }

        /// <summary>
        /// Probability (0.0-0.2) that a note can exceed the upper limit.
        /// 0 = never exceed; 0.2 = up to 20% chance to allow exceeding.
        /// </summary>
        public float ExceedUpperLimitProbability { get; set; } = 0.05f;

        /// <summary>
        /// If enabled, applies a short-lived bias that encourages returning toward the mode's dominant
        /// after the melody exceeds the dominant-based upper pitch limit.
        /// </summary>
        public bool EnableReturnToDominantDecayBias { get; set; } = true;

        /// <summary>
        /// Strength of the return-to-dominant bias immediately after an above-ceiling note.
        /// </summary>
        public float ReturnToDominantDecayBiasStrength { get; set; } = 3.0f;

        /// <summary>
        /// Per-note decay multiplier applied to the return-to-dominant bias (0..1).
        /// </summary>
        public float ReturnToDominantDecayRate { get; set; } = 0.6f;

        /// <summary>
        /// Current active intensity of the return-to-dominant bias.
        /// Updated by the generator; consumed by scoring.
        /// </summary>
        public float ReturnToDominantDecayCurrent { get; set; } = 0.0f;

        /// <summary>
        /// Count of how many times the melody has exceeded the dominant-based ceiling.
        /// Used to progressively halve the exceed probability for subsequent violations.
        /// </summary>
        public int UpperLimitExceedCount { get; set; } = 0;

        /// <summary>
        /// Phrase style for this phrase. Controls melodic weighting behavior.
        /// Melodic = corpus-derived frequency distribution (default)
        /// Recitative = theoretical dominant emphasis, psalm-tone style
        /// Mixed = generator alternates between styles per phrase
        /// </summary>
        public PhraseStyle PhraseStyle { get; set; } = PhraseStyle.Melodic;

        /// <summary>
        /// Effective phrase style for the current phrase. In Mixed mode, this is
        /// resolved to either Melodic or Recitative based on phrase index.
        /// </summary>
        public PhraseStyle EffectivePhraseStyle =>
            PhraseStyle == PhraseStyle.Mixed
                ? (CurrentPhraseIndex % 2 == 0 ? PhraseStyle.Melodic : PhraseStyle.Recitative)
                : PhraseStyle;

        /// <summary>
        /// True once the current phrase's incipit has already achieved modal lock-in.
        /// When set, incipit-specific constraints and steering should stop early.
        /// </summary>
        public bool IncipitLockedIn { get; set; } = false;

        // ===== INCIPIT CONSTRAINTS =====

        /// <summary>
        /// If true, rejects degree -2 (subtonic) during the incipit window.
        /// </summary>
        public bool AvoidSubtonicInIncipit { get; set; } = true;

        /// <summary>
        /// Number of notes at the start of each phrase considered part of the incipit lock-in span.
        /// </summary>
        public int IncipitWindowSize { get; set; } = 5;

        // ===== PHRASE TRANSITION CONSTRAINTS =====

        /// <summary>
        /// The final pitch degree of the previous phrase (null for first phrase).
        /// Used to score inter-phrase transitions for melodic continuity.
        /// </summary>
        public int? PreviousPhraseEndingDegree { get; set; }

        /// <summary>
        /// The melodic direction at the end of the previous phrase: 
        /// 1 = ascending, -1 = descending, 0 = repeat/unknown.
        /// Used for directional reset scoring (prefer ascending after descending endings).
        /// </summary>
        public int PreviousPhraseEndingDirection { get; set; } = 0;
    }
}

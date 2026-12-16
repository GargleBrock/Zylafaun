using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Proposes candidate next pitches from the current pitch.
    /// Must be independent of corpus statistics and respect ambitus bounds.
    /// </summary>
    public class CandidateProposer
    {
        private readonly ModeProfile _mode;
        private readonly LeapPolicy _leapPolicy;

        public CandidateProposer(ModeProfile mode, LeapPolicy leapPolicy)
        {
            _mode = mode ?? throw new ArgumentNullException(nameof(mode));
            _leapPolicy = leapPolicy ?? throw new ArgumentNullException(nameof(leapPolicy));
        }

        /// <summary>
        /// Proposes candidate pitches from the current pitch degree.
        /// </summary>
        /// <param name="currentDegree">Current pitch degree (relative to final)</param>
        /// <returns>List of candidate pitch degrees</returns>
        public List<int> ProposeCandidates(int currentDegree)
        {
            var candidates = new List<int>();

            // Always allow stepwise motion (�1)
            AddCandidateIfValid(candidates, currentDegree + 1);
            AddCandidateIfValid(candidates, currentDegree - 1);

            // Add small leaps (�2) - allowed in both modes but may be penalized
            AddCandidateIfValid(candidates, currentDegree + 2);
            AddCandidateIfValid(candidates, currentDegree - 2);

            // Add medium leaps (�3) - allowed up to MaxAllowedLeapSize
            if (_leapPolicy.MaxAllowedLeapSize >= 3)
            {
                AddCandidateIfValid(candidates, currentDegree + 3);
                AddCandidateIfValid(candidates, currentDegree - 3);
            }

            // Add larger leaps if allowed by leap policy
            if (_leapPolicy.MaxAllowedLeapSize >= 4)
            {
                AddCandidateIfValid(candidates, currentDegree + 4);
                AddCandidateIfValid(candidates, currentDegree - 4);
            }
            if (_leapPolicy.MaxAllowedLeapSize >= 5)
            {
                AddCandidateIfValid(candidates, currentDegree + 5);
                AddCandidateIfValid(candidates, currentDegree - 5);
            }

            // Structural Final↔Dominant gesture: when the gap between Final and Dominant
            // exceeds the standard cap (i.e., a P5 in authentic Modes 1/5/7), propose the
            // gesture target anyway so the ConstraintFilter can decide whether the per-mode
            // InitiumLeapFrequency / BoundaryLeapFrequency fires. Without this, the proposer
            // would silently filter the gesture out before the gate could see it.
            int final = _mode.Final;
            int dominant = _mode.Dominant;
            int finalDominantGap = Math.Abs(dominant - final);
            if (finalDominantGap > _leapPolicy.MaxAllowedLeapSize)
            {
                if (currentDegree == final && !candidates.Contains(dominant))
                    AddCandidateIfValid(candidates, dominant);
                else if (currentDegree == dominant && !candidates.Contains(final))
                    AddCandidateIfValid(candidates, final);
            }

            // Repeat (stay on same pitch) is always an option
            if (!candidates.Contains(currentDegree))
            {
                candidates.Add(currentDegree);
            }

            return candidates;
        }

        /// <summary>
        /// Proposes candidates with additional context for cadential approach.
        /// </summary>
        /// <param name="currentDegree">Current pitch degree</param>
        /// <param name="targetCadence">Target cadence pattern to reach</param>
        /// <param name="remainingNotes">Number of notes remaining before cadence</param>
        /// <returns>List of candidate pitch degrees prioritized for cadence approach</returns>
        public List<int> ProposeCandidatesForCadence(
            int currentDegree,
            CadencePattern targetCadence,
            int remainingNotes)
        {
            if (targetCadence == null) throw new ArgumentNullException(nameof(targetCadence));

            var candidates = ProposeCandidates(currentDegree);

            // If we're very close to cadence, bias toward the first cadence degree
            if (remainingNotes <= 2 && targetCadence.DegreeSequence.Count > 0)
            {
                int targetDegree = targetCadence.DegreeSequence[0];

                // Add direct approach to cadence start if within range
                if (IsWithinAmbitus(targetDegree) && !candidates.Contains(targetDegree))
                {
                    int interval = Math.Abs(targetDegree - currentDegree);
                    if (interval <= _leapPolicy.MaxAllowedLeapSize)
                    {
                        candidates.Add(targetDegree);
                    }
                }
            }

            return candidates;
        }

        /// <summary>
        /// Adds a candidate degree if it's within ambitus bounds.
        /// </summary>
        private void AddCandidateIfValid(List<int> candidates, int degree)
        {
            if (IsWithinAmbitus(degree))
            {
                candidates.Add(degree);
            }
        }

        /// <summary>
        /// Checks if a degree is within the mode's ambitus.
        /// </summary>
        private bool IsWithinAmbitus(int degree)
        {
            return degree >= _mode.AmbitusLow && degree <= _mode.AmbitusHigh;
        }

        /// <summary>
        /// Gets the interval size between two degrees (absolute value).
        /// </summary>
        public static int GetIntervalSize(int fromDegree, int toDegree)
        {
            int degreeDelta = toDegree - fromDegree;
            return Math.Abs(degreeDelta);
        }

        /// <summary>
        /// Gets the direction of motion between two degrees.
        /// Returns: 1 (ascending), -1 (descending), 0 (repeat).
        /// </summary>
        public static int GetMotionDirection(int fromDegree, int toDegree)
        {
            if (toDegree > fromDegree) return 1;
            if (toDegree < fromDegree) return -1;
            return 0;
        }

        /// <summary>
        /// Determines if an interval is a leap (> 1 degree).
        /// </summary>
        public static bool IsLeap(int fromDegree, int toDegree)
        {
            return GetIntervalSize(fromDegree, toDegree) > 1;
        }

        /// <summary>
        /// Determines if motion is stepwise (exactly 1 degree).
        /// </summary>
        public static bool IsStep(int fromDegree, int toDegree)
        {
            return GetIntervalSize(fromDegree, toDegree) == 1;
        }

        /// <summary>
        /// Determines if motion is a repeat (0 degrees).
        /// </summary>
        public static bool IsRepeat(int fromDegree, int toDegree)
        {
            return fromDegree == toDegree;
        }
    }
}

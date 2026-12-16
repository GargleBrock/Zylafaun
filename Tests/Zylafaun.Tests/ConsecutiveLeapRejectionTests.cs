using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Pins the consecutive-leap rejection behavior. With ConsecutiveLeapsAllowance=0
    /// (the chant-corpus default), the gate must fire regardless of whether the
    /// candidate is in the mode's PreferredDegrees. Previously a high-preference
    /// destination shadowed the gate and let two consecutive leaps slip through
    /// whenever the second leap landed on a strongly-preferred degree (which is
    /// essentially every modal-strong pitch).
    /// </summary>
    public class ConsecutiveLeapRejectionTests
    {
        private static ConstraintFilter CreateFilter(ModeProfile mode, float consecutiveLeapsAllowance, int seed = 1)
        {
            var leapPolicy = LeapPolicy.CreateSoftMode();
            return new ConstraintFilter(
                mode,
                leapPolicy,
                hardRejectAmbitusViolation: false,
                hardRejectForbiddenDegrees: false,
                hardRejectSmoothHillContours: false,
                hardRejectRepeatedPatterns3To5: false,
                hardRejectUnreachableCadence: false,
                consecutiveLeapsAllowance: consecutiveLeapsAllowance,
                seed: seed);
        }

        [Fact]
        public void ThirdFollowedByFourthLandingOnDominant_IsRejectedWhenAllowanceIsZero()
        {
            // The exact pattern the user observed: third (degree 0 → 2) followed by
            // fourth (degree 2 → 4=Dominant). Pre-fix, the high-preference exemption
            // let the second leap through because PreferredDegrees[Dominant]=2.0.
            // Post-fix, the slider alone governs.
            var mode = ModePresets.Dorian;                  // Dominant=4, pref 2.0
            var filter = CreateFilter(mode, consecutiveLeapsAllowance: 0.0f);

            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 2 },           // a third up
                PhraseStartIndex = 0,
                CurrentPhraseIndex = 0,
            };

            // Candidate = Dominant = 4. From current=2, that's a fourth up.
            bool valid = filter.IsValidCandidate(mode.Dominant, ctx, out string reason);

            Assert.False(valid);
            Assert.Contains("Consecutive leaps", reason);
        }

        [Fact]
        public void ThirdFollowedByThirdLandingOnPreferredDegree_IsRejectedWhenAllowanceIsZero()
        {
            // Same shape but with a third-then-third pair. The destination (degree 4
            // = Dominant) is still high-preference. Must reject.
            var mode = ModePresets.Dorian;
            var filter = CreateFilter(mode, consecutiveLeapsAllowance: 0.0f);

            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 2 },           // a third up
                PhraseStartIndex = 0,
                CurrentPhraseIndex = 0,
            };

            // Candidate = 4 = Dominant. From current=2, that's a third (delta=2 → leap).
            bool valid = filter.IsValidCandidate(4, ctx, out string reason);

            Assert.False(valid);
            Assert.Contains("Consecutive leaps", reason);
        }

        [Fact]
        public void StepFollowedByLeap_IsAllowed()
        {
            // Sanity check: a step then a leap is NOT a consecutive-leap pattern
            // and must remain allowed.
            var mode = ModePresets.Dorian;
            var filter = CreateFilter(mode, consecutiveLeapsAllowance: 0.0f);

            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 1 },           // a step up
                PhraseStartIndex = 0,
                CurrentPhraseIndex = 0,
            };

            // Candidate = 3 (a third from 1). Leap, but the prior move was a step.
            bool valid = filter.IsValidCandidate(3, ctx, out string reason);

            Assert.True(valid, $"Step-then-leap should be allowed. Reason: {reason}");
        }

        [Fact]
        public void ConsecutiveLeaps_AllowedWhenAllowanceIsTen()
        {
            // The slider at 10 is the explicit "experimental textures" opt-in.
            var mode = ModePresets.Dorian;
            var filter = CreateFilter(mode, consecutiveLeapsAllowance: 10.0f);

            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 2 },
                PhraseStartIndex = 0,
                CurrentPhraseIndex = 0,
            };

            bool valid = filter.IsValidCandidate(mode.Dominant, ctx, out _);

            Assert.True(valid);
        }
    }
}

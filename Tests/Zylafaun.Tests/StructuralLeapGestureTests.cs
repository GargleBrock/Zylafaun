using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Exercises <see cref="ConstraintFilter.IsValidCandidate"/> for the two new
    /// per-mode structural gestures: the initium Final→Dominant leap (within a
    /// phrase) and the boundary Final↔Dominant leap (across phrase boundaries).
    /// Both bypass the normal MaxAllowedLeapSize cap when their per-mode probability
    /// fires.
    /// </summary>
    public class StructuralLeapGestureTests
    {
        private static ConstraintFilter CreateFilter(ModeProfile mode, int seed = 1)
        {
            var leapPolicy = LeapPolicy.CreateSoftMode();
            return new ConstraintFilter(
                mode,
                leapPolicy,
                hardRejectAmbitusViolation: false,   // keep ambitus out of the picture
                hardRejectForbiddenDegrees: false,
                hardRejectSmoothHillContours: false,
                hardRejectRepeatedPatterns3To5: false,
                hardRejectUnreachableCadence: false,
                seed: seed);
        }

        private static StochasticChantPitchContext PhraseSecondNoteContext(int finalDegree)
        {
            return new StochasticChantPitchContext
            {
                History = new List<int> { finalDegree },
                PhraseStartIndex = 0,
                CurrentPhraseIndex = 0,
                ExceedUpperLimitProbability = 0f,
                DegreesAboveDominantLimit = null,
            };
        }

        [Fact]
        public void InitiumGesture_AllowedWhenProbabilityIsOne()
        {
            var mode = ModePresets.Dorian;
            mode.InitiumLeapFrequency = 1.0f;
            mode.BoundaryLeapFrequency = 0.0f;

            var filter = CreateFilter(mode);
            var ctx = PhraseSecondNoteContext(mode.Final);

            // History=[Final], candidate=Dominant → degreeDelta=4 (a fifth).
            // Normally rejected by Hard Constraint 3 (MaxAllowedLeapSize=3).
            // Initium probability=1.0 should expose the leap.
            bool valid = filter.IsValidCandidate(mode.Dominant, ctx, out string reason);

            Assert.True(valid, $"Initium leap should be allowed when probability=1.0. Reason: {reason}");
        }

        [Fact]
        public void InitiumGesture_RejectedWhenProbabilityIsZero()
        {
            var mode = ModePresets.Dorian;
            mode.InitiumLeapFrequency = 0.0f;
            mode.BoundaryLeapFrequency = 0.0f;

            var filter = CreateFilter(mode);
            var ctx = PhraseSecondNoteContext(mode.Final);

            bool valid = filter.IsValidCandidate(mode.Dominant, ctx, out string reason);

            Assert.False(valid);
            Assert.Contains("Structural", reason);
        }

        [Fact]
        public void Gesture_RejectedWhenSourceIsNotFinalOrDominant()
        {
            // Endpoint requirement: the gesture only opens for Final↔Dominant pairs.
            // A large leap from any other source must still be rejected, even with both
            // gesture probabilities at 1.0. Candidate chosen to be outside the mode's
            // PreferredDegrees so the pre-existing high-preference exemption stays out
            // of the way.
            var mode = ModePresets.Dorian;          // Preferred = {0, 2, 4, 6}
            mode.InitiumLeapFrequency = 1.0f;
            mode.BoundaryLeapFrequency = 1.0f;

            var filter = CreateFilter(mode);
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { -1 },     // not Final, not Dominant
                PhraseStartIndex = 0,
                CurrentPhraseIndex = 0,
            };

            const int nonPreferredFarTarget = 3;    // not in Preferred; delta from -1 is 4 (>3)
            bool valid = filter.IsValidCandidate(nonPreferredFarTarget, ctx, out string reason);

            Assert.False(valid);
            Assert.Contains("Leap too large", reason);
        }

        [Fact]
        public void InitiumGesture_RejectedOnLaterNotesInPhrase()
        {
            // Position requirement: even with prob=1.0 and the correct Final↔Dominant
            // endpoint pair, the initium variant only fires on the phrase-SECOND note.
            // A Final→Dominant leap deeper in the phrase falls through the gesture check
            // and is rejected as a structural leap whose probability did not fire.
            var mode = ModePresets.Dorian;
            mode.InitiumLeapFrequency = 1.0f;
            mode.BoundaryLeapFrequency = 0.0f;

            var filter = CreateFilter(mode);
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { mode.Final, mode.Final + 1, mode.Final + 2, mode.Final },
                PhraseStartIndex = 0,
                CurrentPhraseIndex = 0,
            };

            bool valid = filter.IsValidCandidate(mode.Dominant, ctx, out string reason);

            Assert.False(valid);
            Assert.Contains("Structural", reason);
        }

        [Fact]
        public void BoundaryGesture_AllowedAtPhraseFirstOfNonFirstPhrase()
        {
            var mode = ModePresets.Lydian;          // Mode 5: Final=0, Dominant=4 (a P5)
            mode.InitiumLeapFrequency = 0.0f;
            mode.BoundaryLeapFrequency = 1.0f;

            var filter = CreateFilter(mode);

            // Previous phrase ended on the Final; now we're scoring the first note of
            // the next phrase, leaping up to the Dominant.
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { mode.Final + 2, mode.Final + 1, mode.Final },
                PhraseStartIndex = 3,                // current phrase has no notes yet
                CurrentPhraseIndex = 1,
                PreviousPhraseEndingDegree = mode.Final,
            };

            bool valid = filter.IsValidCandidate(mode.Dominant, ctx, out string reason);

            Assert.True(valid, $"Boundary leap should be allowed when probability=1.0. Reason: {reason}");
        }

        [Fact]
        public void BoundaryGesture_RejectedWhenProbabilityIsZero()
        {
            var mode = ModePresets.Lydian;
            mode.InitiumLeapFrequency = 0.0f;
            mode.BoundaryLeapFrequency = 0.0f;

            var filter = CreateFilter(mode);
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { mode.Final + 2, mode.Final + 1, mode.Final },
                PhraseStartIndex = 3,
                CurrentPhraseIndex = 1,
                PreviousPhraseEndingDegree = mode.Final,
            };

            bool valid = filter.IsValidCandidate(mode.Dominant, ctx, out string reason);

            Assert.False(valid);
            Assert.Contains("Structural", reason);
        }

        [Fact]
        public void BoundaryGesture_RejectedWhenEndpointsAreNotFinalAndDominant()
        {
            // A large boundary leap to some other degree (not the Dominant) must still
            // be rejected — the exemption is targeted, not a free pass. Candidate chosen
            // outside the mode's PreferredDegrees so the pre-existing high-preference
            // exemption stays out of the way.
            var mode = ModePresets.Dorian;          // Preferred = {0, 2, 4, 6}
            mode.InitiumLeapFrequency = 0.0f;
            mode.BoundaryLeapFrequency = 1.0f;

            var filter = CreateFilter(mode);
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { mode.Final },
                PhraseStartIndex = 1,
                CurrentPhraseIndex = 1,
                PreviousPhraseEndingDegree = mode.Final,
            };

            const int nonPreferredFarTarget = 5;    // not in Preferred; delta from Final is 5 (>3)
            bool valid = filter.IsValidCandidate(nonPreferredFarTarget, ctx, out string reason);

            Assert.False(valid);
            Assert.Contains("Leap too large", reason);
        }

        [Fact]
        public void EachModeHasItsOwnIndependentFrequency()
        {
            // Spec: per-mode controls, no cross-mode generalization.
            // Setting Dorian's value should not bleed into Lydian's, and vice versa.
            var dorian = ModePresets.Dorian;
            var lydian = ModePresets.Lydian;

            dorian.InitiumLeapFrequency = 1.0f;
            lydian.InitiumLeapFrequency = 0.0f;

            var dorianFilter = CreateFilter(dorian, seed: 7);
            var lydianFilter = CreateFilter(lydian, seed: 7);

            var dorianCtx = PhraseSecondNoteContext(dorian.Final);
            var lydianCtx = PhraseSecondNoteContext(lydian.Final);

            bool dorianAllowed = dorianFilter.IsValidCandidate(dorian.Dominant, dorianCtx, out _);
            bool lydianAllowed = lydianFilter.IsValidCandidate(lydian.Dominant, lydianCtx, out _);

            Assert.True(dorianAllowed, "Dorian initium leap should fire at probability=1.0");
            Assert.False(lydianAllowed, "Lydian initium leap should not fire at probability=0.0");
        }

        [Fact]
        public void SpecDefaultFrequenciesArePresentOnPresets()
        {
            // Confirms the spec-derived default values land on the preset modes.
            Assert.Equal(0.30f, ModePresets.Dorian.InitiumLeapFrequency);
            Assert.Equal(0.05f, ModePresets.Hypodorian.InitiumLeapFrequency);
            Assert.Equal(0.15f, ModePresets.Phrygian.InitiumLeapFrequency);
            Assert.Equal(0.05f, ModePresets.Hypophrygian.InitiumLeapFrequency);
            Assert.Equal(0.45f, ModePresets.Lydian.InitiumLeapFrequency);
            Assert.Equal(0.05f, ModePresets.Hypolydian.InitiumLeapFrequency);
            Assert.Equal(0.40f, ModePresets.Mixolydian.InitiumLeapFrequency);
            Assert.Equal(0.10f, ModePresets.Hypomixolydian.InitiumLeapFrequency);
        }
    }
}

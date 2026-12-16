using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class StochasticChantConstraintSlidersTests
    {
        [Fact]
        public async System.Threading.Tasks.Task CompositionGenerator_ExceedProbZero_NeverOutputsAboveCeiling_IncludingCadenceAppend()
        {
            // Dominant=2, DegreesAboveDominantLimit=1 => ceiling=3.
            // ExceedProb=0 => no note (including cadence degrees) may be at or above ceiling.

            var mode = ModePresets.Dorian;
            mode.Dominant = 2;

            var phrasePlan = PhrasePlanPresets.SimpleChant;
            var leapPolicy = LeapPolicy.CreateSoftMode();
            var weights = ScoringWeights.CreateDefault();

            var gen = new StochasticChantCompositionGenerator(
                mode,
                phrasePlan,
                leapPolicy,
                weights,
                seed: 123,
                verboseLogging: false,
                degreesAboveDominantLimit: 1,
                exceedUpperLimitProbability: 0f);

            var ctx = new Zylafaun.Services.GenerationContext
            {
                StartMeasure = 1,
                EndMeasure = phrasePlan.NumPhrases,
                TargetChannels = new List<int> { 0 }
            };

            ctx.Parameters[StochasticChantCompositionGenerator.GenerationModeParameterKey] = "Exploratory";
            ctx.Parameters[StochasticChantCompositionGenerator.GenerationNonceParameterKey] = 1;

            var composition = new Zylafaun.Models.Composition { Title = "test" };
            var result = await gen.GenerateAsync(composition, ctx);

            Assert.True(result.Success, result.ErrorMessage ?? "Generation failed");

            Assert.True(result.AdditionalData.TryGetValue("MelodyDegrees", out var degreesObj));
            var degrees = Assert.IsType<List<int>>(degreesObj);

            Assert.All(degrees, d => Assert.True(d < 3, $"Found degree {d} at/above ceiling 3"));
        }

        [Fact]
        public async System.Threading.Tasks.Task CompositionGenerator_ExceedProbHigh_CanOutputAboveCeiling()
        {
            // This is probabilistic, so we run multiple short generations.
            // With exceedProb at the slider max (20%), we expect at least one run to reach the ceiling or above.

            var mode = ModePresets.Dorian;
            mode.Dominant = 2;

            var phrasePlan = PhrasePlanPresets.SimpleChant;
            var leapPolicy = LeapPolicy.CreateSoftMode();
            var weights = ScoringWeights.CreateDefault();

            var ctx = new Zylafaun.Services.GenerationContext
            {
                StartMeasure = 1,
                EndMeasure = phrasePlan.NumPhrases,
                TargetChannels = new List<int> { 0 }
            };
            ctx.Parameters[StochasticChantCompositionGenerator.GenerationModeParameterKey] = "Exploratory";

            bool sawExceed = false;
            for (int nonce = 1; nonce <= 40 && !sawExceed; nonce++)
            {
                ctx.Parameters[StochasticChantCompositionGenerator.GenerationNonceParameterKey] = nonce;
                var gen = new StochasticChantCompositionGenerator(
                    mode,
                    phrasePlan,
                    leapPolicy,
                    weights,
                    seed: 123,
                    verboseLogging: false,
                    degreesAboveDominantLimit: 1,
                    exceedUpperLimitProbability: 0.2f);

                var composition = new Zylafaun.Models.Composition { Title = $"test-{nonce}" };
                var result = await gen.GenerateAsync(composition, ctx);
                Assert.True(result.Success, result.ErrorMessage ?? "Generation failed");

                var degrees = Assert.IsType<List<int>>(result.AdditionalData["MelodyDegrees"]);
                sawExceed = degrees.Any(d => d >= 3);
            }

            Assert.True(sawExceed, "Expected at least one generation run to reach the ceiling or above when exceedProb=0.2");
        }

        [Fact]
        public async System.Threading.Tasks.Task CompositionGenerator_ReturnToDominantBias_ReducesTimeAboveCeilingAfterExceed()
        {
            // This is probabilistic/heuristic:
            // With exceed enabled, we expect at least one exceed event across multiple seeds.
            // Once an exceed occurs, a strong return-to-dominant bias should reduce how long the melody
            // stays above the ceiling compared to bias disabled.

            var mode = ModePresets.Dorian;
            mode.Dominant = 2;

            var phrasePlan = PhrasePlanPresets.SimpleChant;
            var leapPolicy = LeapPolicy.CreateSoftMode();
            var weights = ScoringWeights.CreateDefault();

            int degreesAboveDominantLimit = 1;
            int ceiling = mode.Dominant + degreesAboveDominantLimit;

            var ctx = new Zylafaun.Services.GenerationContext
            {
                StartMeasure = 1,
                EndMeasure = phrasePlan.NumPhrases,
                TargetChannels = new List<int> { 0 }
            };
            ctx.Parameters[StochasticChantCompositionGenerator.GenerationModeParameterKey] = "Exploratory";

            int? bestRunWithBias = null;
            int? bestRunWithoutBias = null;

            for (int nonce = 1; nonce <= 200; nonce++)
            {
                ctx.Parameters[StochasticChantCompositionGenerator.GenerationNonceParameterKey] = nonce;

                // With bias
                var genWithBias = new StochasticChantCompositionGenerator(
                    mode,
                    phrasePlan,
                    leapPolicy,
                    weights,
                    seed: 123,
                    verboseLogging: false,
                    degreesAboveDominantLimit: degreesAboveDominantLimit,
                    exceedUpperLimitProbability: 0.2f,
                    enableReturnToDominantDecayBias: true,
                    returnToDominantDecayBiasStrength: 8.0f,
                    returnToDominantDecayRate: 0.4f);

                var compositionA = new Zylafaun.Models.Composition { Title = $"with-bias-{nonce}" };
                var resultA = await genWithBias.GenerateAsync(compositionA, ctx);
                Assert.True(resultA.Success, resultA.ErrorMessage ?? "Generation failed");
                var degreesA = Assert.IsType<List<int>>(resultA.AdditionalData["MelodyDegrees"]);

                // Without bias (same seed/nonce)
                var genWithoutBias = new StochasticChantCompositionGenerator(
                    mode,
                    phrasePlan,
                    leapPolicy,
                    weights,
                    seed: 123,
                    verboseLogging: false,
                    degreesAboveDominantLimit: degreesAboveDominantLimit,
                    exceedUpperLimitProbability: 0.2f,
                    enableReturnToDominantDecayBias: false,
                    returnToDominantDecayBiasStrength: 0.0f,
                    returnToDominantDecayRate: 0.0f);

                var compositionB = new Zylafaun.Models.Composition { Title = $"without-bias-{nonce}" };
                var resultB = await genWithoutBias.GenerateAsync(compositionB, ctx);
                Assert.True(resultB.Success, resultB.ErrorMessage ?? "Generation failed");
                var degreesB = Assert.IsType<List<int>>(resultB.AdditionalData["MelodyDegrees"]);

                static int RunLengthAtOrAboveCeilingAfterFirstExceed(List<int> degrees, int ceiling)
                {
                    int first = degrees.FindIndex(d => d >= ceiling);
                    if (first < 0)
                        return -1;

                    int run = 0;
                    for (int i = first; i < degrees.Count; i++)
                    {
                        if (degrees[i] >= ceiling)
                            run++;
                        else
                            break;
                    }
                    return run;
                }

                int runA = RunLengthAtOrAboveCeilingAfterFirstExceed(degreesA, ceiling);
                int runB = RunLengthAtOrAboveCeilingAfterFirstExceed(degreesB, ceiling);

                if (runA >= 0)
                    bestRunWithBias = bestRunWithBias.HasValue ? Math.Min(bestRunWithBias.Value, runA) : runA;
                if (runB >= 0)
                    bestRunWithoutBias = bestRunWithoutBias.HasValue ? Math.Min(bestRunWithoutBias.Value, runB) : runB;

                // If we've observed exceed cases for both variants, early-exit.
                if (bestRunWithBias.HasValue && bestRunWithoutBias.HasValue)
                    break;
            }

            Assert.True(bestRunWithBias.HasValue, "Did not observe an exceed event in the biased runs; cannot evaluate return bias.");
            Assert.True(bestRunWithoutBias.HasValue, "Did not observe an exceed event in the unbiased runs; cannot evaluate return bias.");

            Assert.True(
                bestRunWithBias.Value <= bestRunWithoutBias.Value,
                $"Expected return-to-dominant bias to reduce (or equal) the immediate above-ceiling run length. WithBias={bestRunWithBias}, WithoutBias={bestRunWithoutBias}");
        }

        [Fact]
        public async System.Threading.Tasks.Task CadenceAppend_RespectsUpperLimitGating_InEndingWindow()
        {
            // Construct a mode whose cadence includes a high degree above the dominant ceiling.
            // With exceed probability near zero, the cadence append must still apply upper-limit gating
            // and reselect to a safe degree.

            var mode = ModePresets.Dorian;
            mode.Dominant = 2;
            mode.FinalApproachPatterns = new List<CadencePattern>
            {
                new CadencePattern
                {
                    Id = "hi",
                    Name = "High Cadence",
                    DegreeSequence = new List<int> { 6, 0 },
                    PreferredApproachDirection = 0,
                    Weight = 1.0f
                }
            };

            var phrasePlan = new PhrasePlan
            {
                NumPhrases = 1,
                Phrases = new List<PhraseDefinition>
                {
                    new PhraseDefinition
                    {
                        TargetNoteCount = 5,
                        EndingCadenceId = "hi",
                        ZoneRatios = new ZoneRatios { Intonation = 0.0f, Recitation = 0.0f, Mediation = 0.0f, Termination = 1.0f }
                    }
                }
            };

            var leapPolicy = LeapPolicy.CreateSoftMode();
            var weights = ScoringWeights.CreateDefault();

            var generator = new StochasticChantCompositionGenerator(
                mode,
                phrasePlan,
                leapPolicy,
                weights,
                seed: 123,
                verboseLogging: false,
                degreesAboveDominantLimit: 0,
                exceedUpperLimitProbability: 0.0001f);

            var ctx = new Zylafaun.Services.GenerationContext
            {
                StartMeasure = 1,
                EndMeasure = phrasePlan.NumPhrases,
                TargetChannels = new List<int> { 0 }
            };

            // Disable the default ending-window max cap so we can isolate dominant-ceiling behavior.
            ctx.Parameters[StochasticChantCompositionGenerator.FinalPhraseEndingWindowMaxAllowedDegreeParameterKey] = 12;

            var composition = new Zylafaun.Models.Composition { Title = "cadence-upper-limit" };
            var result = await generator.GenerateAsync(composition, ctx);

            Assert.True(result.Success, result.ErrorMessage ?? "Generation failed");
            var melody = Assert.IsType<List<int>>(result.AdditionalData["MelodyDegrees"]);

            int ceiling = mode.Dominant + 0; // degreesAboveDominantLimit = 0
            Assert.All(melody, d => Assert.True(d <= ceiling, $"Degree {d} exceeded ceiling {ceiling} during cadence append"));
        }

        [Fact]
        public void ConstraintFilter_OscillationAllowanceZero_RejectsAbabToggle()
        {
            var mode = ModePresets.Dorian;
            var leapPolicy = LeapPolicy.CreateSoftMode();

            // Oscillation allowance = 0 means always reject oscillation patterns.
            var filter = new ConstraintFilter(
                mode,
                leapPolicy,
                hardRejectSiteOscillation: true,
                oscillationAllowance: 0.0f,
                seed: 123);

            // History: 0, +1, 0. Candidate: +1 would create ABAB (0,1,0,1).
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 1, 0 }
            };

            Assert.False(filter.IsValidCandidate(1, ctx, out var reason));
            Assert.Contains("Oscillation", reason);
        }

        [Fact]
        public void ConstraintFilter_ConsecutiveLeapsAllowanceZero_RejectsSecondLeap_InSoftMode()
        {
            var mode = ModePresets.Dorian;
            var leapPolicy = LeapPolicy.CreateSoftMode();

            var filter = new ConstraintFilter(
                mode,
                leapPolicy,
                consecutiveLeapsAllowance: 0.0f,
                seed: 123);

            // History: 0 -> +2 is a leap.
            // Candidate: +4 would be a second leap (+2 -> +4).
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 2 }
            };

            Assert.False(filter.IsValidCandidate(4, ctx, out var reason));
            Assert.Contains("Consecutive leaps", reason);
        }

        [Fact]
        public void ConstraintFilter_FinalPhraseEndingWindowMax_IsPhraseLocal()
        {
            var mode = ModePresets.Dorian;
            var leapPolicy = LeapPolicy.CreateSoftMode();

            var filter = new ConstraintFilter(mode, leapPolicy, seed: 123);

            // Pretend earlier phrase contained a high degree (+7), but the final phrase starts later.
            // The ending-window check must only consider the final phrase segment.
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int>
                {
                    // phrase 1
                    0, 7, 0,
                    // phrase 2 (final phrase starts here)
                    0, 1, 2
                },
                PhraseStartIndex = 3,
                IsFinalPhrase = true,
                EndingWindowSize = 3,
                RemainingNotesInPhrase = 3,
                FinalPhraseEndingWindowMaxAllowedDegree = 5
            };

            // Candidate +6 in final-phrase tail must be rejected.
            Assert.False(filter.IsValidCandidate(6, ctx, out var rejectReason));
            Assert.Contains("Ending-window max", rejectReason);

            // Candidate +5 is allowed (upper bound inclusive).
            Assert.True(filter.IsValidCandidate(5, ctx, out _));
        }

        [Fact]
        public void ConstraintFilter_FinalPhraseEndingWindowMax_RejectsHighDegreesInLast12Notes()
        {
            var mode = ModePresets.Dorian;
            var leapPolicy = LeapPolicy.CreateSoftMode();

            var filter = new ConstraintFilter(mode, leapPolicy, seed: 123);

            // Simulate a final phrase where we're in the ending window (remaining = 10).
            // Current degree is +5 (at the boundary). Stepwise would be +4 or +6.
            // +6 and higher must be rejected.
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int>
                {
                    // First 30 notes (before ending window)
                    0, -1, -2, -1, 0, 1, 3, 5, 4, 3,
                    2, 1, 2, 3, 4, 3, 4, 3, 5, 5,
                    4, 3, 2, 1, 2, 3, 4, 3, 4, 3,
                    // Last 2 notes in window so far (staying within max of 5)
                    4, 5
                },
                PhraseStartIndex = 0,
                IsFinalPhrase = true,
                EndingWindowSize = 12,
                RemainingNotesInPhrase = 10,
                FinalPhraseEndingWindowMaxAllowedDegree = 5
            };

            // +6 must be rejected (exceeds max of 5).
            Assert.False(filter.IsValidCandidate(6, ctx, out var reason6));
            Assert.Contains("Ending-window max", reason6);

            // +7 must be rejected.
            Assert.False(filter.IsValidCandidate(7, ctx, out var reason7));
            Assert.Contains("Ending-window max", reason7);

            // +8 must also be rejected.
            Assert.False(filter.IsValidCandidate(8, ctx, out var reason8));
            Assert.Contains("Ending-window max", reason8);

            // +5 is allowed (at the boundary).
            Assert.True(filter.IsValidCandidate(5, ctx, out _));

            // +4 is allowed.
            Assert.True(filter.IsValidCandidate(4, ctx, out _));
        }

        [Fact]
        public void ConstraintFilter_MelodyWideEndingWindow_RejectsHighDegreesAcrossPhraseBoundaries()
        {
            var mode = ModePresets.Dorian;
            var leapPolicy = LeapPolicy.CreateSoftMode();

            // Disable pattern rejection to isolate the ending-window constraint test.
            var filter = new ConstraintFilter(
                mode,
                leapPolicy,
                hardRejectRepeatedPatterns3To5: false,
                seed: 123);

            // Simulate a multi-phrase melody where we're in an internal phrase but within
            // the last 12 notes of the ENTIRE melody. The melody-wide constraint must apply
            // even though IsFinalPhrase is false.
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int>
                {
                    // 31 notes of earlier content (avoiding repeated patterns)
                    0, -1, -2, -1, 0, 1, 3, 5, 4, 3,
                    2, 1, 2, 3, 4, 3, 4, 3, 5, 4,
                    3, 2, 1, 0, 1, 2, 3, 4, 5, 4,
                    3
                },
                PhraseStartIndex = 25, // Current phrase started at index 25
                IsFinalPhrase = false, // NOT the final phrase!
                EndingWindowSize = 12,
                RemainingNotesInPhrase = 8, // Still 8 notes in this phrase
                RemainingNotesInMelody = 11, // Only 11 notes left in ENTIRE melody
                FinalPhraseEndingWindowMaxAllowedDegree = 5
            };

            // +7 must be rejected because we're within the last 12 notes of the melody.
            Assert.False(filter.IsValidCandidate(7, ctx, out var reason7));
            Assert.Contains("ending-window max", reason7, StringComparison.OrdinalIgnoreCase);

            // +6 must also be rejected.
            Assert.False(filter.IsValidCandidate(6, ctx, out var reason6));
            Assert.Contains("ending-window max", reason6, StringComparison.OrdinalIgnoreCase);

            // +5 is allowed (at the boundary).
            bool isValid5 = filter.IsValidCandidate(5, ctx, out var reason5);
            Assert.True(isValid5, $"+5 should be allowed but was rejected: {reason5}");
        }
    }
}

using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Exercises <see cref="ScoringModel"/>'s LeapDirectionBias feature. Verifies that
    /// the zone × direction × mode-class table produces the expected asymmetry, scaled
    /// by each mode's per-mode <see cref="ModeProfile.LeapDirectionBiasStrength"/>.
    /// Step motion gets no bias here (that's <see cref="ScoringModel.ScoreCandidate"/>'s
    /// DirectionalRun feature); only leaps trigger the bias.
    /// </summary>
    public class LeapDirectionBiasTests
    {
        private static ScoringModel CreateScorer(ModeProfile mode)
        {
            var leapPolicy = LeapPolicy.CreateSoftMode();
            var weights = ScoringWeights.CreateDefault();
            return new ScoringModel(mode, leapPolicy, weights);
        }

        private static StochasticChantPitchContext SubsequentNoteContext(int currentDegree, PhraseZone zone)
        {
            // Force subsequent-note path: History has the current degree, PhraseStartIndex is
            // 0, so context.History.Count > context.PhraseStartIndex.
            return new StochasticChantPitchContext
            {
                History = new List<int> { 0, currentDegree },
                PhraseStartIndex = 0,
                CurrentPhraseIndex = 0,
                CurrentZone = zone,
                ExceedUpperLimitProbability = 0f,
                DegreesAboveDominantLimit = null,
            };
        }

        private static float GetDirectionBias(ScoringModel scorer, int candidate, StochasticChantPitchContext ctx)
        {
            var scored = scorer.ScoreCandidate(candidate, ctx);
            return scored.Features.TryGetValue("LeapDirectionBias", out var v) ? v : 0f;
        }

        [Fact]
        public void Authentic_Intonation_AscendingLeap_GetsPositiveBias()
        {
            var mode = ModePresets.Dorian;          // authentic, strength 1.0
            var scorer = CreateScorer(mode);
            var ctx = SubsequentNoteContext(currentDegree: 0, zone: PhraseZone.Intonation);

            // Candidate = 2 (a third up). Leap, ascending.
            float bias = GetDirectionBias(scorer, candidate: 2, ctx);

            Assert.True(bias > 0f, $"Expected positive bias for authentic ascending leap in Intonation, got {bias}");
            Assert.Equal(2.0f, bias);
        }

        [Fact]
        public void Authentic_Intonation_DescendingLeap_GetsNegativeBias()
        {
            var mode = ModePresets.Dorian;
            var scorer = CreateScorer(mode);
            var ctx = SubsequentNoteContext(currentDegree: 4, zone: PhraseZone.Intonation);

            // Candidate = 2 (a third down). Leap, descending.
            float bias = GetDirectionBias(scorer, candidate: 2, ctx);

            Assert.Equal(-1.0f, bias);
        }

        [Fact]
        public void Authentic_Termination_DescendingLeap_GetsPositiveBias()
        {
            var mode = ModePresets.Dorian;
            var scorer = CreateScorer(mode);
            var ctx = SubsequentNoteContext(currentDegree: 4, zone: PhraseZone.Termination);

            // Candidate = 2 (a third down). Leap, descending. Termination + descending = favored.
            float bias = GetDirectionBias(scorer, candidate: 2, ctx);

            Assert.Equal(2.0f, bias);
        }

        [Fact]
        public void Authentic_Termination_AscendingLeap_GetsNegativeBias()
        {
            var mode = ModePresets.Dorian;
            var scorer = CreateScorer(mode);
            var ctx = SubsequentNoteContext(currentDegree: 0, zone: PhraseZone.Termination);

            // Candidate = 2 (a third up). Leap, ascending. Termination + ascending = disfavored.
            float bias = GetDirectionBias(scorer, candidate: 2, ctx);

            Assert.Equal(-2.0f, bias);
        }

        [Fact]
        public void Recitation_AnyLeapDirection_GetsZeroBias()
        {
            var mode = ModePresets.Dorian;
            var scorer = CreateScorer(mode);
            var ctxAsc = SubsequentNoteContext(currentDegree: 0, zone: PhraseZone.Recitation);
            var ctxDesc = SubsequentNoteContext(currentDegree: 4, zone: PhraseZone.Recitation);

            float ascBias = GetDirectionBias(scorer, candidate: 2, ctxAsc);
            float descBias = GetDirectionBias(scorer, candidate: 2, ctxDesc);

            Assert.Equal(0.0f, ascBias);
            Assert.Equal(0.0f, descBias);
        }

        [Fact]
        public void StepMotion_GetsZeroBias_RegardlessOfZone()
        {
            var mode = ModePresets.Dorian;
            var scorer = CreateScorer(mode);

            foreach (var zone in new[] { PhraseZone.Intonation, PhraseZone.Recitation, PhraseZone.Mediation, PhraseZone.Termination })
            {
                var ctx = SubsequentNoteContext(currentDegree: 0, zone: zone);
                float bias = GetDirectionBias(scorer, candidate: 1, ctx);          // a step up
                Assert.Equal(0.0f, bias);
            }
        }

        [Fact]
        public void PlagalMode_Intonation_AscendingLeap_HasReducedMagnitudeVsAuthentic()
        {
            // Hypodorian (plagal) and Dorian (authentic) both have Final=0.
            // Same setup, but plagal magnitudes are halved in the table.
            var hypodorian = ModePresets.Hypodorian;
            hypodorian.LeapDirectionBiasStrength = 1.0f;                          // remove the per-mode 0.5 default
            var dorian = ModePresets.Dorian;

            var scorerPlagal = CreateScorer(hypodorian);
            var scorerAuthentic = CreateScorer(dorian);
            var ctx = SubsequentNoteContext(currentDegree: 0, zone: PhraseZone.Intonation);

            float plagalBias = GetDirectionBias(scorerPlagal, candidate: 2, ctx);
            float authenticBias = GetDirectionBias(scorerAuthentic, candidate: 2, ctx);

            // Plagal Intonation+ascending = +1, Authentic = +2. Both at strength 1.0.
            Assert.Equal(1.0f, plagalBias);
            Assert.Equal(2.0f, authenticBias);
            Assert.True(plagalBias < authenticBias);
        }

        [Fact]
        public void StrengthZero_ProducesNoBias()
        {
            var mode = ModePresets.Dorian;
            mode.LeapDirectionBiasStrength = 0.0f;
            var scorer = CreateScorer(mode);
            var ctx = SubsequentNoteContext(currentDegree: 0, zone: PhraseZone.Intonation);

            float bias = GetDirectionBias(scorer, candidate: 2, ctx);

            Assert.Equal(0.0f, bias);
        }

        [Fact]
        public void StrengthOne_GivesFullCorpusBias()
        {
            // Slider top-end (+1) → corpus-derived magnitude unchanged.
            var mode = ModePresets.Dorian;
            mode.LeapDirectionBiasStrength = 1.0f;
            var scorer = CreateScorer(mode);
            var ctx = SubsequentNoteContext(currentDegree: 0, zone: PhraseZone.Intonation);

            float bias = GetDirectionBias(scorer, candidate: 2, ctx);

            Assert.Equal(2.0f, bias);
        }

        [Fact]
        public void NegativeStrength_InvertsTheBiasDirection()
        {
            // Slider bottom-end (-1) → flipped preference. Ascending in Intonation
            // (normally favored, base +2) becomes disfavored (bias -2). This is the
            // "creative playground" inversion the user expects.
            var mode = ModePresets.Dorian;
            mode.LeapDirectionBiasStrength = -1.0f;
            var scorer = CreateScorer(mode);
            var ctx = SubsequentNoteContext(currentDegree: 0, zone: PhraseZone.Intonation);

            // Ascending leap, normally +2 in Authentic Intonation.
            float ascendingBias = GetDirectionBias(scorer, candidate: 2, ctx);

            Assert.Equal(-2.0f, ascendingBias);
        }

        [Fact]
        public void NegativeStrength_DescendingBecomesFavoredInIntonation()
        {
            // Companion to the previous test: with negative strength, a descending
            // leap in Intonation (normally -1 base) flips to +1 — the "inversion"
            // direction the user requested.
            var mode = ModePresets.Dorian;
            mode.LeapDirectionBiasStrength = -1.0f;
            var scorer = CreateScorer(mode);
            var ctx = SubsequentNoteContext(currentDegree: 4, zone: PhraseZone.Intonation);

            // Descending leap (candidate 2 from current 4): a third down.
            float descendingBias = GetDirectionBias(scorer, candidate: 2, ctx);

            Assert.Equal(1.0f, descendingBias);
        }

        [Fact]
        public void DefaultPlagalStrength_HalvesTheEffect()
        {
            // The Hypodorian preset has LeapDirectionBiasStrength = 0.5 by default.
            // Combined with the plagal table's +1 for Intonation+ascending, expect +0.5.
            var mode = ModePresets.Hypodorian;
            var scorer = CreateScorer(mode);
            var ctx = SubsequentNoteContext(currentDegree: 0, zone: PhraseZone.Intonation);

            float bias = GetDirectionBias(scorer, candidate: 2, ctx);

            Assert.Equal(0.5f, bias);
        }
    }
}

using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

namespace Zylafaun.Tests
{
    public class PhraseLengthClassifierTests
    {
        [Theory]
        // Short: 4..8
        [InlineData(0, PhraseLengthClass.Short)]
        [InlineData(4, PhraseLengthClass.Short)]
        [InlineData(8, PhraseLengthClass.Short)]
        // Normal: 9..15
        [InlineData(9, PhraseLengthClass.Normal)]
        [InlineData(15, PhraseLengthClass.Normal)]
        // Long: 16..25
        [InlineData(16, PhraseLengthClass.Long)]
        [InlineData(25, PhraseLengthClass.Long)]
        // VeryLong: 26..40
        [InlineData(26, PhraseLengthClass.VeryLong)]
        [InlineData(40, PhraseLengthClass.VeryLong)]
        // Exceptional: >= 41 (the 40/41 boundary the spec resolved)
        [InlineData(41, PhraseLengthClass.Exceptional)]
        [InlineData(120, PhraseLengthClass.Exceptional)]
        public void Classify_RawCount_LandsInExpectedClass(int soundedPitches, PhraseLengthClass expected)
        {
            Assert.Equal(expected, PhraseLengthClassifier.Classify(soundedPitches));
        }

        [Fact]
        public void Classify_SubtractsRecitedToneRepetitions_SoRecitationIsNotElaboration()
        {
            // 50 sounded pitches but 40 are tenor repetitions → effective length 10 → Normal,
            // not VeryLong. (§2: recitation duration is recovered separately in the estimator.)
            Assert.Equal(PhraseLengthClass.Normal, PhraseLengthClassifier.Classify(50, recitedToneRepetitions: 40));
        }

        [Fact]
        public void Classify_EffectiveLengthFlooredAtZero_WhenRepetitionsExceedCount()
        {
            Assert.Equal(PhraseLengthClass.Short, PhraseLengthClassifier.Classify(20, recitedToneRepetitions: 50));
        }

        [Fact]
        public void Estimate_SyllableAware_ChargesMelismaNotesLessThanSyllabic()
        {
            // 10 syllabic onsets → 10 × 0.50 = 5.0 core → 5.5 .. 7.0 s
            var (min, max) = PhraseDurationEstimator.Estimate(syllabicOnsets: 10, intraMelismaNotes: 0);
            Assert.Equal(5.5, min, 3);
            Assert.Equal(7.0, max, 3);
        }

        [Fact]
        public void Estimate_FortyNoteMelisma_IsCheaperThanFlatModel()
        {
            // A 40-note melisma: 1 syllable onset + 39 intra-melisma notes.
            // core = 0.5 + 39 × 0.25 = 10.25 → 10.75 .. 12.25 s (syllable-aware).
            var (synMin, synMax) = PhraseDurationEstimator.Estimate(syllabicOnsets: 1, intraMelismaNotes: 39);
            Assert.Equal(10.75, synMin, 3);
            Assert.Equal(12.25, synMax, 3);

            // The flat model over-estimates the same 40 notes (§3): 40 × 0.5 = 20 → 20.5 .. 22.0 s.
            var (flatMin, flatMax) = PhraseDurationEstimator.EstimateFlat(40);
            Assert.Equal(20.5, flatMin, 3);
            Assert.Equal(22.0, flatMax, 3);

            Assert.True(synMax < flatMin, "syllable-aware estimate should land well below the flat model for a melisma");
        }

        [Fact]
        public void EstimateFlat_MatchesSpecFallbackFormula()
        {
            // seconds ≈ soundedPitches × 0.5 + 0.5..2.0
            var (min, max) = PhraseDurationEstimator.EstimateFlat(soundedPitchCount: 12);
            Assert.Equal(6.5, min, 3);
            Assert.Equal(8.0, max, 3);
        }
    }
}

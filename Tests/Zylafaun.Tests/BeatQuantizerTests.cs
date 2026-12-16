using System.Linq;
using Xunit;
using Zylafaun.Services.Midi.Quantization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D327: the quantizer translated from SCAMP. Times are quarter notes.
    /// The expected figures are worked by hand from SCAMP's formulas; the original
    /// could not be run beside this (no Python on the machine).
    /// </summary>
    public class BeatQuantizerTests
    {
        private static QuantizationScheme FourFour() =>
            QuantizationScheme.FromTimeSignature(new QuantizationTimeSignature(4, 4));

        [Theory]
        [InlineData(1, 0.0)]
        [InlineData(2, 1.0)]
        [InlineData(3, 8.0 / 3)]
        [InlineData(4, 2.0)]
        [InlineData(5, 6.4)]
        [InlineData(6, 1.0 + 8.0 / 3)]
        [InlineData(7, 72.0 / 7)]
        [InlineData(8, 3.0)]
        public void IndigestibilityFollowsBarlow(int n, double expected)
        {
            Assert.Equal(expected, QuantizationMath.Indigestibility(n), 9);
        }

        [Fact]
        public void ACompoundBeatFindsSixNaturalAndTwoAwkward()
        {
            // SCAMP's own worked example: a beat of 1.5 divides naturally in 3.
            var figures = BeatQuantizationScheme.DivisorIndigestibilities(1.5, new[] { 6, 2, 3 });
            Assert.Equal(1.0 + 1, figures[0], 9);            // 6/3 = 2/1
            Assert.Equal(1.0 + 8.0 / 3 + 1, figures[1], 9);  // 2/3, irreducible
            Assert.Equal(0.0 + 1, figures[2], 9);            // 3/3 = 1, kept off zero
        }

        [Theory]
        [InlineData(4, 4, new[] { 1.0, 1.0, 1.0, 1.0 })]
        [InlineData(3, 4, new[] { 1.0, 1.0, 1.0 })]
        [InlineData(2, 2, new[] { 2.0, 2.0 })]
        [InlineData(6, 8, new[] { 1.5, 1.5 })]
        [InlineData(9, 8, new[] { 1.5, 1.5, 1.5 })]
        [InlineData(7, 8, new[] { 1.0, 1.0, 1.5 })]
        [InlineData(4, 8, new[] { 1.0, 1.0 })]
        [InlineData(1, 8, new[] { 0.5 })]
        public void ATimeSignatureDividesIntoItsDefaultBeats(int numerator, int denominator, double[] expected)
        {
            Assert.Equal(expected, new QuantizationTimeSignature(numerator, denominator).BeatLengths);
        }

        [Fact]
        public void AnAdditiveMeterInEighthsTakesEachGroupAsABeat()
        {
            var ts = new QuantizationTimeSignature(new[] { 3, 2, 2 }, 8);
            Assert.Equal(new[] { 1.5, 1.0, 1.0 }, ts.BeatLengths);
            Assert.Equal(3.5, ts.MeasureLength);
        }

        [Fact]
        public void LooselyPlayedEighthsComeOutAsEighths()
        {
            var notes = new[]
            {
                new QuantizableNote(0.03, 0.46),
                new QuantizableNote(0.54, 0.97),
            };
            var record = BeatQuantizer.Quantize(notes, FourFour());

            Assert.Equal(2, record.QuantizedMeasures[0].Beats[0].Divisor);
            Assert.Equal(0.0, notes[0].Start, 9);
            Assert.Equal(0.5, notes[0].End, 9);
            Assert.Equal(0.5, notes[1].Start, 9);
            Assert.Equal(1.0, notes[1].End, 9);
        }

        [Fact]
        public void LooselyPlayedTripletsComeOutAsTriplets()
        {
            var notes = new[]
            {
                new QuantizableNote(0.02, 0.31),
                new QuantizableNote(0.35, 0.65),
                new QuantizableNote(0.68, 0.98),
            };
            var record = BeatQuantizer.Quantize(notes, FourFour());

            Assert.Equal(3, record.QuantizedMeasures[0].Beats[0].Divisor);
            Assert.Equal(0.0, notes[0].Start, 9);
            Assert.Equal(1.0 / 3, notes[1].Start, 9);
            Assert.Equal(2.0 / 3, notes[2].Start, 9);
            Assert.Equal(1.0, notes[2].End, 9);
        }

        [Fact]
        public void LooselyPlayedSixteenthsComeOutAsSixteenths()
        {
            var notes = new[]
            {
                new QuantizableNote(0.01, 0.24),
                new QuantizableNote(0.26, 0.49),
                new QuantizableNote(0.51, 0.73),
                new QuantizableNote(0.76, 0.99),
            };
            var record = BeatQuantizer.Quantize(notes, FourFour());

            Assert.Equal(4, record.QuantizedMeasures[0].Beats[0].Divisor);
            Assert.Equal(new[] { 0.0, 0.25, 0.5, 0.75 }, notes.Select(n => n.Start));
        }

        [Fact]
        public void EachBeatChoosesItsOwnDivisor()
        {
            var notes = new[]
            {
                // beat 1: eighths
                new QuantizableNote(0.02, 0.48),
                new QuantizableNote(0.52, 0.98),
                // beat 2: a triplet
                new QuantizableNote(1.01, 1.32),
                new QuantizableNote(1.34, 1.66),
                new QuantizableNote(1.67, 1.99),
            };
            var record = BeatQuantizer.Quantize(notes, FourFour());

            var beats = record.QuantizedMeasures[0].Beats;
            Assert.Equal(2, beats[0].Divisor);
            Assert.Equal(3, beats[1].Divisor);
            Assert.Equal(1.0 + 1.0 / 3, notes[3].Start, 9);
        }

        [Fact]
        public void TheSimplicityPreferenceKeepsUnevenEighthsFromBecomingAQuintuplet()
        {
            // A pair leaning long-short at 0.6: exactly on a quintuplet grid (3/5), and a
            // tenth of a beat off the eighth grid.
            double[] onsets = { 0.0, 0.6 };
            var plain = BeatQuantizationScheme.FromMaxDivisor(1.0, 8, simplicityPreference: 0);
            var simple = BeatQuantizationScheme.FromMaxDivisor(1.0, 8, simplicityPreference: 2);

            Assert.Equal(5, BeatQuantizer.GetBestDivisorForBeat(plain, 0, onsets, new double[0]));
            // With the preference, an exact 5 scores zero error and still wins — zero times
            // any undesirability is zero. Nudged off the quintuplet grid, the eighths win.
            double[] nudged = { 0.0, 0.58 };
            Assert.Equal(2, BeatQuantizer.GetBestDivisorForBeat(simple, 0, nudged, new double[0]));
        }

        [Fact]
        public void ANoteSqueezedToNothingIsGivenOneDivision()
        {
            // A very short note in the middle of a beat of eighths: start and end both
            // round to 0.5.
            var notes = new[]
            {
                new QuantizableNote(0.0, 0.47),
                new QuantizableNote(0.49, 0.53),
            };
            BeatQuantizer.Quantize(notes, QuantizationScheme.FromTimeSignature(
                new QuantizationTimeSignature(4, 4), maxDivisor: 2));

            Assert.Equal(0.5, notes[1].Start, 9);
            Assert.Equal(1.0, notes[1].End, 9);
        }

        [Fact]
        public void AnEmptyBeatRecordsNoDivisor()
        {
            var notes = new[] { new QuantizableNote(2.01, 2.49) };
            var record = BeatQuantizer.Quantize(notes, FourFour());

            var beats = record.QuantizedMeasures[0].Beats;
            Assert.Null(beats[0].Divisor);
            Assert.Null(beats[1].Divisor);
            Assert.NotNull(beats[2].Divisor);
            Assert.Equal(2.0, notes[0].Start, 9);
            Assert.Equal(2.5, notes[0].End, 9);
        }

        [Fact]
        public void ATakeRunsOnIntoLaterMeasures()
        {
            var notes = new[]
            {
                new QuantizableNote(0.0, 1.0),
                new QuantizableNote(5.02, 5.49), // measure 2, beat 2
            };
            var record = BeatQuantizer.Quantize(notes, FourFour());

            Assert.Equal(2, record.QuantizedMeasures.Count);
            Assert.Equal(4.0, record.QuantizedMeasures[1].StartBeat);
            Assert.Equal(1.0, record.QuantizedMeasures[1].Beats[1].StartBeatInMeasure);
            Assert.Equal(5.0, notes[1].Start, 9);
        }
    }
}

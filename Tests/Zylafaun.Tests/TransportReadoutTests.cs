using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D500 first amendment (2026-11-13): the transport's right-hand read-out shows the measure
    /// and beat of the play position, the beat counted in the measure's own beat unit.
    /// </summary>
    public class TransportReadoutTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = Q / 2;

        // Measure 1 in 4/4, measure 2 in 6/8.
        private static Composition FourFourThenSixEight()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            Assert.NotNull(comp.ChangeMeter(2, new TimeSignature(6, 8), throughNextChange: true));
            return comp;
        }

        [Fact]
        public void Positions_in_four_four_read_as_quarter_beats()
        {
            var m = FourFourThenSixEight().Measures;
            Assert.Equal((1, 1), TransportReadout.MeasureAndBeatAt(m, 0));
            Assert.Equal((1, 1), TransportReadout.MeasureAndBeatAt(m, Q - 1));
            Assert.Equal((1, 2), TransportReadout.MeasureAndBeatAt(m, Q));
            Assert.Equal((1, 4), TransportReadout.MeasureAndBeatAt(m, 3 * Q + E));
        }

        [Fact]
        public void Positions_in_six_eight_read_as_eighth_beats()
        {
            var m = FourFourThenSixEight().Measures;
            ulong start = m[1].StartTime;
            Assert.Equal(4 * Q, start);
            Assert.Equal((2, 1), TransportReadout.MeasureAndBeatAt(m, start));
            Assert.Equal((2, 4), TransportReadout.MeasureAndBeatAt(m, start + 3 * E));
            Assert.Equal((2, 6), TransportReadout.MeasureAndBeatAt(m, start + 5 * E + 1));
        }

        [Fact]
        public void A_position_past_the_end_reads_as_the_last_beat_of_the_last_measure()
        {
            var m = FourFourThenSixEight().Measures;
            Assert.Equal((2, 6), TransportReadout.MeasureAndBeatAt(m, m[1].EndTime + 10 * Q));
        }

        [Fact]
        public void The_text_is_three_digits_a_colon_and_two()
        {
            Assert.Equal("001:01", TransportReadout.MeasureBeatText(1, 1));
            Assert.Equal("112:06", TransportReadout.MeasureBeatText(112, 6));
        }
    }
}

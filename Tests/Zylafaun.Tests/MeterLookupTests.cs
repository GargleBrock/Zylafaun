using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D549 (his order 2026-11-25, "build the lookup now"; ISS-257): the one place every
    /// "which time signature governs this bar" question goes, for one channel or for all
    /// channels together. Until a channel can have a meter of its own (D400) both ways
    /// answer with the bar's stored meter, whatever the channel.
    /// </summary>
    public class MeterLookupTests
    {
        private static Composition ThreeFourInBarTwo()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 3);
            string waltz = comp.RegisterMeter(new ZyMeter(new TimeSignature(3, 4)));
            comp.AssignMeterToMeasure(2, waltz);
            return comp;
        }

        [Fact]
        public void Every_channel_and_the_shared_way_read_the_bars_own_meter()
        {
            var comp = ThreeFourInBarTwo();
            var bar2 = comp.GetMeasure(2)!;

            Assert.Equal(new TimeSignature(3, 4), MeterLookup.SharedTime(bar2));
            Assert.Same(bar2.Meter, MeterLookup.SharedMeter(bar2));
            for (int channel = 0; channel < 3; channel++)
            {
                Assert.Equal(new TimeSignature(3, 4), MeterLookup.Time(bar2, channel));
                Assert.Same(bar2.Meter, MeterLookup.Meter(bar2, channel));
            }
        }

        [Fact]
        public void A_bar_with_no_meter_and_no_bar_read_as_common_time()
        {
            var lone = new Measure(1, 1, new ZyMeter(new TimeSignature(5, 8))) { MeterId = null };

            Assert.Null(MeterLookup.SharedMeter(lone));
            Assert.Null(MeterLookup.Meter(lone, 0));
            Assert.Equal(new TimeSignature(4, 4), MeterLookup.SharedTime(lone));
            Assert.Equal(new TimeSignature(4, 4), MeterLookup.Time(lone, 0));
            Assert.Equal(new TimeSignature(4, 4), MeterLookup.SharedTime(null));
            Assert.Equal(new TimeSignature(4, 4), MeterLookup.Time(null, 2));
        }

        [Fact]
        public void A_bar_outside_a_composition_answers_with_the_meter_it_was_made_in()
        {
            // The piano roll's asset workspace (D475): no composition to look the meter up in.
            var meter = new ZyMeter(new TimeSignature(6, 8));
            var bar = new Measure(1, 2, meter);

            Assert.Same(meter, MeterLookup.SharedMeter(bar));
            Assert.Equal(new TimeSignature(6, 8), MeterLookup.Time(bar, 1));
        }

        [Fact]
        public void The_bar_signatures_window_gives_each_row_its_own_channels_time()
        {
            var comp = ThreeFourInBarTwo();
            var lanes = Zylafaun.Services.Notation.BarSignatures.Build(comp, comp.GetMeasure(2)!);

            Assert.NotEmpty(lanes);
            Assert.All(lanes, lane =>
            {
                Assert.Equal(new TimeSignature(3, 4), lane.Time);
                Assert.True(lane.TimeIsNew);
            });
        }
    }
}

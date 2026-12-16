using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The bar starts a composition keeps between askings (2026-12-08; record under D183 in
    /// RULINGS.md, his report of the playback scroll jerking): the kept sums must follow every
    /// change of the bars and of their meters, and must equal the sums made bar by bar.
    /// </summary>
    public class BarStartQuartersTests
    {
        private static double[] SummedBarByBar(Composition c)
        {
            var starts = new double[c.Measures.Count + 1];
            double q = 0;
            for (int i = 0; i < c.Measures.Count; i++)
            {
                starts[i] = q;
                var sig = MeterLookup.SharedTime(c.Measures[i]);
                q += System.Math.Max(1, sig.BeatsPerMeasure) * (4.0 / System.Math.Max(1, sig.BeatUnit));
            }
            starts[c.Measures.Count] = q;
            return starts;
        }

        private static void AssertKeptStartsAreTheSums(Composition c)
        {
            Assert.Equal(SummedBarByBar(c), c.BarStartQuarters().ToArray());
            for (int bar = 1; bar <= c.Measures.Count + 1; bar++)
                Assert.Equal(SummedBarByBar(c)[bar - 1], c.QuarterNoteTimeOf(StartPositionEx.Create(bar, 1, 0, 1)));
        }

        [Fact]
        public void A_bar_given_another_meter_moves_every_later_start()
        {
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 6);
            Assert.Equal(16.0, c.QuarterNoteTimeOf(StartPositionEx.Create(5, 1, 0, 1)));   // asked once: kept
            string threeFour = c.RegisterMeter(new ZyMeter(new TimeSignature(3, 4)));
            Assert.True(c.AssignMeterToMeasure(2, threeFour));
            Assert.Equal(15.0, c.QuarterNoteTimeOf(StartPositionEx.Create(5, 1, 0, 1)));
            AssertKeptStartsAreTheSums(c);
        }

        [Fact]
        public void A_bar_added_or_taken_away_changes_the_end()
        {
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            Assert.Equal(16.0, c.BarStartQuarters()[^1]);
            c.AddMeasure();
            Assert.Equal(20.0, c.BarStartQuarters()[^1]);
            Assert.True(c.AssignMeterToMeasure(5, c.RegisterMeter(new ZyMeter(new TimeSignature(6, 8)))));
            Assert.Equal(19.0, c.BarStartQuarters()[^1]);
            AssertKeptStartsAreTheSums(c);
            c.Measures.RemoveAt(0);
            Assert.Equal(15.0, c.BarStartQuarters()[^1]);
            AssertKeptStartsAreTheSums(c);
        }

        [Fact]
        public void A_meter_registered_under_an_id_a_bar_already_names_is_counted()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 3);
            c.Measures[1].MeterId = "not yet registered";   // reads as common time for now
            Assert.Equal(12.0, c.BarStartQuarters()[^1]);
            c.RegisterMeter(new ZyMeter(new TimeSignature(2, 4), id: "not yet registered"));
            Assert.Equal(10.0, c.BarStartQuarters()[^1]);
            AssertKeptStartsAreTheSums(c);
        }

        [Fact]
        public void The_same_starts_are_given_while_nothing_changes()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 8);
            Assert.Same(c.BarStartQuarters(), c.BarStartQuarters());
        }
    }
}

using System.Collections.Generic;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D454 and its amendments (2026-11-06): every length standing outside a tuplet
    /// group has an exact written form, a series of plain and dotted values summing to it
    /// exactly — the fewest values, the longest first, in falling order — and the program
    /// never approximates a length outside MIDI import. Tuplets exist only as a braced
    /// group (second amendment), so no series holds a tuplet value, and a length only a
    /// tuplet value could complete has none. These are the model function's tests; the
    /// writers that store the series as tied notes come in later steps.
    /// </summary>
    public class WrittenSeriesTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        private const ulong S = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;

        private static ulong Triplet(int baseNote) => ChrononTime.GetNoteLength(baseNote, 0, 3, 2);

        private static ulong Sum(IReadOnlyList<MetricLength> series)
        {
            ulong total = 0;
            foreach (var m in series) total += m.GetDurationInChronons();
            return total;
        }

        private static void AssertFallingAndPlain(IReadOnlyList<MetricLength> series)
        {
            for (int i = 0; i < series.Count; i++)
            {
                Assert.Equal(1, series[i].TupletDivisor);
                if (i > 0)
                    Assert.True(series[i - 1].GetDurationInChronons() >= series[i].GetDurationInChronons(),
                        "the series is in falling order of length");
            }
        }

        [Fact]
        public void OneAllowedValue_IsASeriesOfOne_TheSharedObject()
        {
            var series = Duration.WrittenSeriesFor(Q);
            Assert.NotNull(series);
            Assert.Single(series!);
            Assert.Same(Duration.WrittenValueFor(Q), series[0]);
        }

        [Fact]
        public void EveryPlainValue_IsItsOwnSeries_AndNoTupletValueIsInAnySeries()
        {
            foreach (var metric in Duration.AllowedWrittenValues)
            {
                ulong length = metric.GetDurationInChronons();
                var series = Duration.WrittenSeriesFor(length);
                if (metric.TupletDivisor == 1)
                {
                    Assert.NotNull(series);
                    Assert.Single(series!);
                    Assert.Equal(length, Sum(series!));
                }
                else if (series is not null)
                {
                    // A tuplet value whose length is also a plain length (a dotted
                    // triplet quarter lasts a quarter) has that plain series; no other
                    // tuplet length has one.
                    Assert.Equal(length, Sum(series));
                    AssertFallingAndPlain(series);
                }
            }
        }

        [Fact]
        public void AQuarterAndASixteenth_IsQuarterTiedToSixteenth()
        {
            var series = Duration.WrittenSeriesFor(Q + S)!;
            Assert.Equal(2, series.Count);
            Assert.Equal((4, 0, 1), (series[0].BaseNote, series[0].Dots, series[0].TupletDivisor));
            Assert.Equal((16, 0, 1), (series[1].BaseNote, series[1].Dots, series[1].TupletDivisor));
        }

        [Fact]
        public void OneAndThreeEighthsQuarters_IsQuarterTiedToDottedSixteenth()
        {
            // The example the old tied-value decomposition documented: fewest values.
            var series = Duration.WrittenSeriesFor(Q + Q * 3 / 8)!;
            Assert.Equal(2, series.Count);
            Assert.Equal((4, 0), (series[0].BaseNote, series[0].Dots));
            Assert.Equal((16, 1), (series[1].BaseNote, series[1].Dots));
        }

        [Fact]
        public void ALengthOnlyATupletValueCouldComplete_HasNoSeries()
        {
            // Tuplets exist only as a braced group (his ruling, 2026-11-06): a quarter and
            // a triplet eighth, a lone triplet quarter, a lone triplet half or whole, and a
            // quarter and a triplet quarter are lengths the program may not make outside a
            // group, so none has a written series.
            Assert.Null(Duration.WrittenSeriesFor(Q + Triplet(8)));
            Assert.Null(Duration.WrittenSeriesFor(Triplet(4)));
            Assert.Null(Duration.WrittenSeriesFor(Triplet(2)));
            Assert.Null(Duration.WrittenSeriesFor(Triplet(1)));
            Assert.Null(Duration.WrittenSeriesFor(Q + Triplet(4)));
        }

        [Fact]
        public void ALengthOffTheGrid_HasNoSeries()
        {
            Assert.Null(Duration.WrittenSeriesFor(Q * 7 / 11));
            Assert.Null(Duration.WrittenSeriesFor(1));
            Assert.Null(Duration.WrittenSeriesFor(0));
            // A 512th of a whole note is the plain values' grain, but no plain value is
            // that short.
            Assert.Null(Duration.WrittenSeriesFor(W / 512));
        }

        [Fact]
        public void EveryMultipleOfA128th_UpToTwoWholes_SumsExactly_InPlainValues()
        {
            ulong oneTwentyEighth = W / 128;
            for (ulong n = 1; n * oneTwentyEighth <= 2 * W; n++)
            {
                var series = Duration.WrittenSeriesFor(n * oneTwentyEighth);
                Assert.NotNull(series);
                Assert.Equal(n * oneTwentyEighth, Sum(series!));
                AssertFallingAndPlain(series!);
            }
        }

        [Fact]
        public void AMultipleOfATripletSixteenth_HasASeries_OnlyWhenItIsAPlainLength()
        {
            // Three triplet sixteenths are an eighth; one or two are only a group's members.
            ulong tripletSixteenth = Triplet(16);
            for (ulong n = 1; n * tripletSixteenth <= 2 * W; n++)
            {
                var series = Duration.WrittenSeriesFor(n * tripletSixteenth);
                if (n % 3 == 0)
                {
                    Assert.NotNull(series);
                    Assert.Equal(n * tripletSixteenth, Sum(series!));
                    AssertFallingAndPlain(series!);
                }
                else Assert.Null(series);
            }
        }

        [Fact]
        public void ALongLength_IsExact_InFallingOrder_WithNoMoreValuesThanWholeNotesAndTheRest()
        {
            // Twenty whole notes and an eighth: exact, in falling order, and never more
            // values than whole notes plus one (fewer, since double-dotted wholes exist).
            ulong length = 20 * W + E;
            var series = Duration.WrittenSeriesFor(length)!;
            Assert.Equal(length, Sum(series));
            Assert.True(series.Count <= 21);
            AssertFallingAndPlain(series);
        }

        [Fact]
        public void TheSameLength_GivesTheSameSeriesObject()
        {
            Assert.Same(Duration.WrittenSeriesFor(Q + S), Duration.WrittenSeriesFor(Q + S));
        }
    }
}

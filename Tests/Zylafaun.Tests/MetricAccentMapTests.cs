using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Guards ruling D217: metric accent patterns are computed by
    /// <see cref="MetricAccentMap"/> and by nothing else, and each kind of meter comes out
    /// as its own kind. These assertions state the shape of the map, not exact numbers
    /// beyond the downbeat, so that a refinement of the level scale does not fail them while
    /// a regression to the old flat pattern does.
    /// </summary>
    public class MetricAccentMapTests
    {
        [Theory]
        [InlineData(4, 4, MeterType.Simple)]
        [InlineData(3, 4, MeterType.Simple)]
        [InlineData(2, 4, MeterType.Simple)]
        [InlineData(6, 8, MeterType.Compound)]
        [InlineData(9, 8, MeterType.Compound)]
        [InlineData(12, 8, MeterType.Compound)]
        [InlineData(5, 4, MeterType.Irregular)]
        [InlineData(7, 8, MeterType.Irregular)]
        public void ClassifiesEachMeterAsItsOwnKind(int numerator, int denominator, MeterType expected)
        {
            Assert.Equal(expected, MetricAccentMap.Classify(numerator));
            Assert.NotEmpty(MetricAccentMap.Build(numerator, denominator));
        }

        [Fact]
        public void DownbeatIsTheStrongestPositionInEveryMeter()
        {
            foreach (var (numerator, denominator) in new[]
                     { (2, 4), (3, 4), (4, 4), (6, 8), (9, 8), (12, 8), (5, 4), (7, 8) })
            {
                int[] levels = MetricAccentMap.Build(numerator, denominator);
                Assert.Equal(8, levels[0]);
                Assert.Equal(8, levels.Max());
                Assert.Equal(1, levels.Count(l => l == 8));
            }
        }

        [Fact]
        public void QuadrupleMeterRaisesTheThirdBeatAboveTheSecondAndFourth()
        {
            double[] beats = MetricAccentMap.Weights(4, 4, slots: 4);

            Assert.True(beats[2] > beats[1], "beat 3 should outweigh beat 2 in 4/4");
            Assert.True(beats[2] > beats[3], "beat 3 should outweigh beat 4 in 4/4");
            Assert.True(beats[0] > beats[2], "the downbeat should outweigh beat 3 in 4/4");
        }

        [Fact]
        public void CompoundDupleGroupsInThreesRatherThanSixEqualBeats()
        {
            // 6/8 read at its six eighths: the fourth eighth heads the second beat and must
            // stand above the eighths inside a beat. The old flat generator gave all five
            // non-downbeat positions the same weight, which this rejects.
            double[] eighths = MetricAccentMap.Weights(6, 8, slots: 6);

            Assert.True(eighths[3] > eighths[1], "the second beat's head should outweigh a within-beat eighth");
            Assert.True(eighths[3] > eighths[2], "the second beat's head should outweigh a within-beat eighth");
            Assert.True(eighths[3] > eighths[4], "the second beat's head should outweigh a within-beat eighth");
            Assert.True(eighths[0] > eighths[3], "the downbeat should outweigh the second beat's head");
        }

        [Fact]
        public void CompoundQuadrupleMirrorsSimpleQuadruple()
        {
            // 12/8 read at its four dotted beats should rank exactly as 4/4's four beats do —
            // the mirror the deleted hand-written table failed to keep.
            double[] simple = MetricAccentMap.Weights(4, 4, slots: 4);
            double[] compound = MetricAccentMap.Weights(12, 8, slots: 12);
            double[] compoundBeats = { compound[0], compound[3], compound[6], compound[9] };

            Assert.True(compoundBeats[2] > compoundBeats[1]);
            Assert.True(compoundBeats[2] > compoundBeats[3]);
            Assert.True(compoundBeats[0] > compoundBeats[2]);
            Assert.Equal(simple[0] > simple[1], compoundBeats[0] > compoundBeats[1]);
        }

        [Fact]
        public void IrregularMeterTakesTheGroupingItIsGiven()
        {
            double[] threeTwo = MetricAccentMap.Weights(5, 4, slots: 5, irregularGrouping: new[] { 3, 2 });
            double[] twoThree = MetricAccentMap.Weights(5, 4, slots: 5, irregularGrouping: new[] { 2, 3 });

            // 3+2 puts the second group's head on beat 4; 2+3 puts it on beat 3.
            Assert.True(threeTwo[3] > threeTwo[2], "3+2 should head its second group at beat 4");
            Assert.True(twoThree[2] > twoThree[3], "2+3 should head its second group at beat 3");
        }

        [Fact]
        public void AnUnsuppliedGroupingIsDeterministic()
        {
            Assert.Equal(MetricAccentMap.Build(7, 8), MetricAccentMap.Build(7, 8));
            Assert.NotEmpty(MetricAccentMap.Groupings(7));
            Assert.All(MetricAccentMap.Groupings(7), g => Assert.Equal(7, g.Sum()));
        }

        [Fact]
        public void BeatMapDefaultsCarryTheComputedPattern()
        {
            // The whole point of D217: what BeatMap hands out is the same map, not a table.
            var beatMap = BeatMap.CreateDefault(new TimeSignature(4, 4));
            double[] perBeat = beatMap.GetAccents(1);

            Assert.Equal(4, perBeat.Length);
            Assert.True(perBeat[2] > perBeat[1], "BeatMap must carry 4/4's raised third beat");
            Assert.True(perBeat[0] > perBeat[2]);
        }
    }
}

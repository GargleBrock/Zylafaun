using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// 2026-11-05, his "do all of them" (the slow written-value path): a written value is an
    /// immutable object shared wherever its length is read, so looking one up allocates
    /// nothing; a length matching no written value is worked out once and kept.
    /// </summary>
    public class WrittenValueSharingTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        [Fact]
        public void TheSameLength_ReadsTheSameObject()
        {
            Assert.Same(Duration.WrittenValueFor(Q), Duration.WrittenValueFor(Q));
            Assert.Same(Duration.WrittenValueFor(Q * 3 / 4), ChrononTime.ToMetricLength(Q * 3 / 4));
            Assert.Same(MetricLength.Quarter, MetricLength.Quarter);
            Assert.Equal(MetricLength.Quarter, Duration.WrittenValueFor(Q));   // the static value and the table's are two objects, equal
        }

        [Fact]
        public void WhereTwoValuesShareALength_ThePlainOneIsRead()
        {
            // A dotted quarter in a triplet lasts exactly a quarter; the quarter is read.
            Assert.Equal(Q, new MetricLength(4, 1, 3, 2).GetDurationInChronons());
            var read = Duration.WrittenValueFor(Q);
            Assert.Equal(4, read.BaseNote);
            Assert.Equal(0, read.Dots);
            Assert.Equal(1, read.TupletDivisor);
        }

        [Fact]
        public void ALengthWithNoWrittenValue_IsWorkedOutOnce_AndKept()
        {
            ulong odd = Q * 7 / 11;
            Assert.False(Duration.TryExactWrittenValue(odd, out _));
            var first = ChrononTime.ToMetricLength(odd);
            Assert.Same(first, ChrononTime.ToMetricLength(odd));
            Assert.Same(first, Duration.WrittenValueFor(odd));
        }

        [Fact]
        public void ADurationKeepsTheObjectItIsGiven_AndTheNotesWrittenValueIsShared()
        {
            var metric = MetricLength.DottedEighth;
            Assert.Same(metric, Duration.FromMetric(metric).Metric);

            var note = new ZyNote { MidiNoteNum = 60, MetricChronons = Q };
            note.MetricChronons = Q / 2;   // changed: the written value is worked out from the length
            Assert.Same(Duration.WrittenValueFor(Q / 2), note.WrittenValue);
        }
    }
}

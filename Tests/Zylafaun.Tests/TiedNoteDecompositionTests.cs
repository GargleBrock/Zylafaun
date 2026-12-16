using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    public class TiedNoteDecompositionTests
    {
        [Fact]
        public void Decompose_OneAndThreeEighthsQuarters_IsQuarterTiedToDottedSixteenth()
        {
            // 1 3/8 quarter-notes — the value that prompted this feature (cannot be a
            // single plain/dotted/double-dotted note).
            ulong chronons = ChrononTime.CHRONONS_PER_QUARTER_NOTE
                + ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3 / 8;

            var series = ChrononTime.DecomposeIntoTiedNotes(chronons);

            Assert.NotNull(series);
            Assert.Equal(2, series!.Count);

            Assert.Equal(4, series[0].BaseNote);   // quarter
            Assert.Equal(0, series[0].Dots);
            Assert.Equal(16, series[1].BaseNote);  // dotted sixteenth
            Assert.Equal(1, series[1].Dots);
        }

        [Fact]
        public void Decompose_SeriesSumsExactlyToInput()
        {
            ulong chronons = ChrononTime.CHRONONS_PER_QUARTER_NOTE
                + ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3 / 8;

            var series = ChrononTime.DecomposeIntoTiedNotes(chronons);

            Assert.NotNull(series);
            ulong sum = series!.Aggregate(0UL, (acc, m) => acc + m.GetDurationInChronons());
            Assert.Equal(chronons, sum);
        }

        [Fact]
        public void Decompose_LargestFirst_PicksFewestNotes()
        {
            // A half tied to an eighth (5/8 of a half-note-beat span): 0.5 + 0.125 wholes.
            ulong chronons = ChrononTime.CHRONONS_PER_HALF_NOTE + ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

            var series = ChrononTime.DecomposeIntoTiedNotes(chronons);

            Assert.NotNull(series);
            Assert.Equal(2, series!.Count);
            Assert.Equal(2, series[0].BaseNote);  // half first (largest)
            Assert.Equal(8, series[1].BaseNote);  // then eighth
        }

        [Fact]
        public void Decompose_TupletValue_ReturnsNull()
        {
            // An eighth-note triplet member is a non-binary (3-division) value and
            // cannot be written as a series of plain/dotted notes.
            ulong chronons = ChrononTime.CHRONONS_PER_EIGHTH_NOTE * 2 / 3;

            Assert.Null(ChrononTime.DecomposeIntoTiedNotes(chronons));
        }

        [Fact]
        public void Decompose_FinerThanSmallestNote_ReturnsNull()
        {
            // A 256th note is finer than the 128th-note floor, so it is not notatable.
            ulong chronons = ChrononTime.CHRONONS_PER_128TH_NOTE / 2;

            Assert.Null(ChrononTime.DecomposeIntoTiedNotes(chronons));
        }

        [Fact]
        public void Decompose_Zero_ReturnsNull()
        {
            Assert.Null(ChrononTime.DecomposeIntoTiedNotes(0));
        }
    }
}

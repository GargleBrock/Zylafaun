using System;
using System.Reflection;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D106: a stretched note quantizes only on release, and only when Snap is
    /// on, in which case its END lands on the toolbar's snap-to grid. These cover the
    /// arithmetic that decides where the end lands — the one part of the gesture whose
    /// errors are silent (a wrong length simply looks like a length).
    ///
    /// The method under test is private static on the lane control, so it is reached by
    /// reflection: no WPF element is constructed and no STA thread is needed.
    /// </summary>
    public class NoteStretchSnapTests
    {
        private static ulong Snap(ulong absolute, int division, ulong floorAbs)
        {
            var m = typeof(NoteChannelLane).GetMethod(
                "SnapChrononToGrid",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(m);
            return (ulong)m!.Invoke(null, new object[] { absolute, division, floorAbs })!;
        }

        /// <summary>The mirror for a stretch from the note's START (D106 fourth amendment).</summary>
        private static ulong SnapBelow(ulong absolute, int division, ulong ceilingAbs)
        {
            var m = typeof(NoteChannelLane).GetMethod(
                "SnapChrononToGridBelow",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(m);
            return (ulong)m!.Invoke(null, new object[] { absolute, division, ceilingAbs })!;
        }

        private const ulong Whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong Eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

        [Fact]
        public void DivisionZero_MeansSnapOff_AndLeavesThePositionUntouched()
        {
            // SnapToGridDivision is 0 whenever the toolbar's Snap is off. The end must
            // then stay exactly where the pointer released it.
            ulong odd = Quarter + 12345UL;
            Assert.Equal(odd, Snap(odd, division: 0, floorAbs: 0));
        }

        [Theory]
        [InlineData(1)]   // whole
        [InlineData(2)]   // half
        [InlineData(4)]   // quarter
        [InlineData(8)]   // eighth
        [InlineData(16)]  // sixteenth
        public void SnappedEnd_LandsOnAMultipleOfTheGridUnit(int division)
        {
            ulong unit = Whole / (ulong)division;
            ulong justPastTwoUnits = unit * 2 + unit / 10;

            ulong snapped = Snap(justPastTwoUnits, division, floorAbs: 0);

            Assert.Equal(0UL, snapped % unit);
            Assert.Equal(unit * 2, snapped);
        }

        [Fact]
        public void ItRoundsToTheNearestGridLine_NotAlwaysDown()
        {
            ulong unit = Quarter; // division 4
            ulong justBelowThreeUnits = unit * 3 - unit / 10;

            Assert.Equal(unit * 3, Snap(justBelowThreeUnits, division: 4, floorAbs: 0));
        }

        [Fact]
        public void ANoteNeverSnapsToZeroLength_ItTakesTheNextGridLine()
        {
            // A note starting just after a grid line, dragged shorter than half a grid
            // unit, would otherwise snap back to its own start and vanish.
            ulong start = Quarter + Eighth;          // deliberately off the quarter grid
            ulong barelyPastStart = start + Quarter / 100;

            ulong snapped = Snap(barelyPastStart, division: 4, floorAbs: start);

            Assert.True(snapped > start, "a snapped end must stay past the note's start");
            Assert.Equal(0UL, snapped % Quarter);
        }

        [Fact]
        public void TheGridIsMeasuredFromTheStartOfThePiece_NotFromTheNote()
        {
            // Same grid a Ctrl+Click note lands on: absolute, not relative to the note.
            ulong start = Eighth;                     // note starts off the quarter grid
            ulong end = Quarter * 3 + Eighth / 3;     // pointer near the third quarter line

            Assert.Equal(Quarter * 3, Snap(end, division: 4, floorAbs: start));
        }

        // ---- the START, stretched from the note's left edge (D106 fourth amendment) ----

        [Fact]
        public void Start_DivisionZero_MeansSnapOff_AndLeavesThePositionUntouched()
        {
            ulong odd = Quarter + 12345UL;
            Assert.Equal(odd, SnapBelow(odd, division: 0, ceilingAbs: Whole * 4));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(4)]
        [InlineData(8)]
        [InlineData(16)]
        public void SnappedStart_LandsOnAMultipleOfTheGridUnit(int division)
        {
            ulong unit = Whole / (ulong)division;
            ulong justPastTwoUnits = unit * 2 + unit / 10;

            ulong snapped = SnapBelow(justPastTwoUnits, division, ceilingAbs: Whole * 8);

            Assert.Equal(0UL, snapped % unit);
            Assert.Equal(unit * 2, snapped);
        }

        [Fact]
        public void Start_RoundsToTheNearestGridLine_NotAlwaysDown()
        {
            ulong unit = Quarter;
            ulong justBelowThreeUnits = unit * 3 - unit / 10;

            Assert.Equal(unit * 3, SnapBelow(justBelowThreeUnits, division: 4, ceilingAbs: Whole * 8));
        }

        [Fact]
        public void AStartNeverSnapsToTheNotesEnd_ItTakesThePreviousGridLine()
        {
            // The end is fixed; a start snapped onto it would leave no length, and a
            // start snapped past it is not a start at all.
            ulong end = Quarter * 3;
            ulong barelyBeforeEnd = end - Quarter / 100;

            ulong snapped = SnapBelow(barelyBeforeEnd, division: 4, ceilingAbs: end);

            Assert.True(snapped < end, "a snapped start must stay before the note's end");
            Assert.Equal(Quarter * 2, snapped);
        }

        [Fact]
        public void AStartNearTheBeginningOfThePiece_SnapsToZero_AndNoLower()
        {
            // Nothing lies before chronon 0; a start that rounds to the first grid
            // line stays there even when the note's end is within one unit of it.
            ulong end = Eighth;                       // a note shorter than the quarter grid
            Assert.Equal(0UL, SnapBelow(Quarter / 100, division: 4, ceilingAbs: end));
        }
    }
}

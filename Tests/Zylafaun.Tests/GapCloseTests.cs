using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D259: the Close the Gap delete choice removes the deleted spans from
    /// the timeline and shifts every later event leftward by the removed length.
    /// These cover the slice arithmetic — merging the deleted spans, the per-event
    /// shift distance, and the overlap test that finds blocking material — the
    /// parts whose errors are silent (a wrong shift simply looks like a position).
    /// </summary>
    public class GapCloseTests
    {
        private static List<(ulong Start, ulong End)> Slices(params (ulong, ulong)[] spans)
            => GapClose.MergeSlices(spans);

        // ── MergeSlices ──────────────────────────────────────────────────────

        [Fact]
        public void Merge_DisjointSpans_StaySeparate_AndSortAscending()
        {
            var slices = Slices((300UL, 400UL), (100UL, 200UL));
            Assert.Equal(new[] { (100UL, 200UL), (300UL, 400UL) }, slices);
        }

        [Fact]
        public void Merge_OverlappingSpans_JoinIntoOne()
        {
            var slices = Slices((100UL, 250UL), (200UL, 400UL));
            Assert.Equal(new[] { (100UL, 400UL) }, slices);
        }

        [Fact]
        public void Merge_AdjacentSpans_JoinIntoOne()
        {
            // Two deleted notes touching end-to-start close as one slice.
            var slices = Slices((100UL, 200UL), (200UL, 300UL));
            Assert.Equal(new[] { (100UL, 300UL) }, slices);
        }

        [Fact]
        public void Merge_ContainedSpan_IsAbsorbed()
        {
            var slices = Slices((100UL, 400UL), (150UL, 250UL));
            Assert.Equal(new[] { (100UL, 400UL) }, slices);
        }

        [Fact]
        public void Merge_EmptySpans_AreDropped()
        {
            var slices = Slices((100UL, 100UL), (200UL, 300UL));
            Assert.Equal(new[] { (200UL, 300UL) }, slices);
        }

        // ── ShiftAmountAt ────────────────────────────────────────────────────

        [Fact]
        public void Shift_BeforeTheFirstSlice_IsZero()
        {
            var slices = Slices((100UL, 200UL));
            Assert.Equal(0UL, GapClose.ShiftAmountAt(50UL, slices));
        }

        [Fact]
        public void Shift_AtASliceEnd_IsThatSliceLength()
        {
            // The event standing exactly at the slice's end moves onto its start.
            var slices = Slices((100UL, 200UL));
            Assert.Equal(100UL, GapClose.ShiftAmountAt(200UL, slices));
        }

        [Fact]
        public void Shift_AfterTwoSlices_SumsBothLengths()
        {
            var slices = Slices((100UL, 200UL), (300UL, 450UL));
            Assert.Equal(250UL, GapClose.ShiftAmountAt(500UL, slices));
        }

        [Fact]
        public void Shift_BetweenTwoSlices_CountsOnlyTheEarlier()
        {
            var slices = Slices((100UL, 200UL), (300UL, 450UL));
            Assert.Equal(100UL, GapClose.ShiftAmountAt(250UL, slices));
        }

        [Fact]
        public void Shift_AtASliceStart_CountsOnlyEarlierSlices()
        {
            // A zero-length event at the slice's own start does not move.
            var slices = Slices((100UL, 200UL));
            Assert.Equal(0UL, GapClose.ShiftAmountAt(100UL, slices));
        }

        // ── OverlapsAny ──────────────────────────────────────────────────────

        [Fact]
        public void Overlap_TouchingEndpoints_DoNotOverlap()
        {
            var slices = Slices((100UL, 200UL));
            Assert.False(GapClose.OverlapsAny(0UL, 100UL, slices));
            Assert.False(GapClose.OverlapsAny(200UL, 300UL, slices));
        }

        [Fact]
        public void Overlap_SpanCrossingASliceEdge_Overlaps()
        {
            var slices = Slices((100UL, 200UL));
            Assert.True(GapClose.OverlapsAny(50UL, 150UL, slices));
            Assert.True(GapClose.OverlapsAny(150UL, 250UL, slices));
        }

        [Fact]
        public void Overlap_SpanInsideASlice_Overlaps()
        {
            var slices = Slices((100UL, 400UL));
            Assert.True(GapClose.OverlapsAny(200UL, 300UL, slices));
        }

        [Fact]
        public void Overlap_SpanCoveringASliceWhole_Overlaps()
        {
            var slices = Slices((200UL, 300UL));
            Assert.True(GapClose.OverlapsAny(100UL, 400UL, slices));
        }

        [Fact]
        public void Overlap_ZeroLengthSpan_NeverOverlaps()
        {
            // A marker standing inside a deleted span is not an obstacle.
            var slices = Slices((100UL, 200UL));
            Assert.False(GapClose.OverlapsAny(150UL, 150UL, slices));
        }
    }
}

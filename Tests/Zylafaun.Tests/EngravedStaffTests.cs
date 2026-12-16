using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Notation;
using AtClef = AlphaTab.Model.Clef;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The engraved-staff trial's model-side pieces (2026-10-20): the point-to-pitch
    /// arithmetic over a staff's line-aligned bounds, and the split/merge edits that keep a
    /// bar's length while changing its rhythm — including that the builder then engraves
    /// what the edits wrote.
    /// </summary>
    public class EngravedStaffTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static ZyNote Note(ulong start, ulong dur, int pitch) =>
            new(start, dur, pitch, 80, 0, EventSourceKind.User) { MetricLength = ChrononTime.ToMetricLength(dur) };

        private static Measure FourQuarters(out ChannelBar_Voice bar)
        {
            var m = new Measure(1, 1);
            bar = new ChannelBar_Voice(0, 1);
            m.SetChannelBar(0, bar);
            for (int k = 0; k < 4; k++) bar.AddEventDirect(Note((ulong)k * Q, Q, 60 + k));
            return m;
        }

        // ---------------------------------------------------------------- geometry

        [Fact]
        public void Treble_BottomLineIsE4_TopLineIsF5()
        {
            // A staff 40 px high with its top line at y = 100: bottom line at 140.
            Assert.Equal(64, StaffPitchGeometry.MidiAt(140, 100, 40, AtClef.G2));
            Assert.Equal(77, StaffPitchGeometry.MidiAt(100, 100, 40, AtClef.G2));
            // Middle line B4; the first space above the bottom line is F4.
            Assert.Equal(71, StaffPitchGeometry.MidiAt(120, 100, 40, AtClef.G2));
            Assert.Equal(65, StaffPitchGeometry.MidiAt(135, 100, 40, AtClef.G2));
        }

        [Fact]
        public void Bass_BottomLineIsG2_AndLedgerPositionsExtend()
        {
            Assert.Equal(43, StaffPitchGeometry.MidiAt(140, 100, 40, AtClef.F4));
            // One space below the bottom line: F2; the ledger line below that: E2.
            Assert.Equal(41, StaffPitchGeometry.MidiAt(145, 100, 40, AtClef.F4));
            Assert.Equal(40, StaffPitchGeometry.MidiAt(150, 100, 40, AtClef.F4));
            // Middle C sits one ledger line above the bass staff.
            Assert.Equal(60, StaffPitchGeometry.MidiAt(90, 100, 40, AtClef.F4));
        }

        [Fact]
        public void HalfSpace_RoundsToTheNearestLineOrSpace()
        {
            // 5 px per half space; 2 px above the bottom line still reads as the line.
            Assert.Equal(0, StaffPitchGeometry.HalfSpaceAt(138, 100, 40));
            Assert.Equal(1, StaffPitchGeometry.HalfSpaceAt(134, 100, 40));
        }

        [Fact]
        public void YOfDiatonic_IsTheInverseOfMidiAt()
        {
            for (int d = 20; d <= 45; d++)
            {
                double y = StaffPitchGeometry.YOfDiatonic(d, 100, 40, AtClef.G2);
                Assert.Equal(StaffPitchGeometry.DiatonicToMidi(d), StaffPitchGeometry.MidiAt(y, 100, 40, AtClef.G2));
            }
        }

        [Fact]
        public void Names_AndSharpSpelling()
        {
            Assert.Equal("C4", StaffPitchGeometry.DiatonicName(28));
            Assert.Equal("C#4", StaffPitchGeometry.MidiName(61));
            Assert.Equal("B3", StaffPitchGeometry.MidiName(59));
            Assert.Equal(28, StaffPitchGeometry.MidiToDiatonicSharps(61)); // C#4 sits on C's line
            Assert.Equal(33, StaffPitchGeometry.MidiToDiatonicSharps(70)); // A#4 on A's line (4·7 + 5)
        }

        // ---------------------------------------------------------------- edits

        [Fact]
        public void Split_QuarterBecomesTwoEighths_SamePitch_BarLengthKept()
        {
            FourQuarters(out var bar);
            var first = bar.Notes.First();

            Assert.True(StaffEditOps.CanSplit(first));
            var second = StaffEditOps.Split(first);

            Assert.NotNull(second);
            Assert.Equal(Q / 2, first.MetricChronons);
            Assert.Equal(8, first.GetMetricLengthSynced()!.BaseNote);
            Assert.Equal(Q / 2, second!.StartTime);
            Assert.Equal(Q / 2, second.MetricChronons);
            Assert.Equal(first.MidiNoteNum, second.MidiNoteNum);
            Assert.Same(bar, second.OwningBar);
            Assert.Equal(5, bar.Notes.Count());
            Assert.Equal(4UL * Q, bar.Notes.Sum(n => (decimal)n.MetricChronons!.Value));
        }

        [Fact]
        public void Merge_TwoEighthsBecomeAQuarter_AndTheSecondLeavesTheBar()
        {
            FourQuarters(out var bar);
            var first = bar.Notes.First();
            var second = StaffEditOps.Split(first)!;

            Assert.True(StaffEditOps.CanMerge(first));
            Assert.True(StaffEditOps.Merge(first));

            Assert.Equal(Q, first.MetricChronons);
            Assert.Equal(4, first.GetMetricLengthSynced()!.BaseNote);
            Assert.Null(second.OwningBar);
            Assert.Equal(4, bar.Notes.Count());
        }

        [Fact]
        public void Merge_QuarterWithQuarter_IsAHalf_AndMergeAcrossAGapIsRefused()
        {
            FourQuarters(out var bar);
            var notes = bar.Notes.ToList();

            Assert.True(StaffEditOps.Merge(notes[0]));
            Assert.Equal(2, notes[0].GetMetricLengthSynced()!.BaseNote);

            // The last note has nothing after it in the bar.
            Assert.False(StaffEditOps.CanMerge(notes[3]));
            Assert.False(StaffEditOps.Merge(notes[3]));
        }

        [Fact]
        public void Merge_RefusedWhenTheSumIsNotOneWrittenValue()
        {
            // Quarter + quarter-triplet member: not a plain, dotted or triplet value.
            var m = new Measure(1, 1);
            var bar = new ChannelBar_Voice(0, 1);
            m.SetChannelBar(0, bar);
            var a = Note(0, Q, 60);
            ulong trip = ChrononTime.GetNoteLength(4, 0, 3, 2);
            var b = Note(Q, trip, 62);
            bar.AddEventDirect(a);
            bar.AddEventDirect(b);

            Assert.False(StaffEditOps.CanMerge(a));
            Assert.Equal(2, bar.Notes.Count());
        }

        [Fact]
        public void Split_RefusedOnATripletMember()
        {
            var m = new Measure(1, 1);
            var bar = new ChannelBar_Voice(0, 1);
            m.SetChannelBar(0, bar);
            var t = Note(0, ChrononTime.GetNoteLength(4, 0, 3, 2), 60);
            bar.AddEventDirect(t);
            Assert.False(StaffEditOps.CanSplit(t));
        }

        [Fact]
        public void Builder_EngravesTheSplitAsTwoEighthBeats()
        {
            var m = FourQuarters(out var bar);
            StaffEditOps.Split(bar.Notes.First());

            var map = new NotationBuildMap();
            var score = CompositionToAlphaTab.Build(new[] { m }, new[] { 0 }, map: map);
            var beats = score.Tracks[0].Staves[0].Bars[0].Voices[0].Beats;

            Assert.Equal(5, beats.Count);
            Assert.Equal(AlphaTab.Model.Duration.Eighth, beats[0].Duration);
            Assert.Equal(AlphaTab.Model.Duration.Eighth, beats[1].Duration);
            Assert.Equal(AlphaTab.Model.Duration.Quarter, beats[2].Duration);
            Assert.Equal(5, map.Count);
        }
    }
}

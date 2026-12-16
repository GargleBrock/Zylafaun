using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// 2026-11-05, his "do all of them, start with the redraw": a piano-roll draw gathers
    /// only the measures overlapping its draw window, plus one each side, instead of every
    /// event in the piece (152 ms a draw at 51,200 notes for 536 shapes). The rests at the
    /// window's start keep the lane of the note before the window.
    /// </summary>
    public class NoteLaneDrawWindowTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        private static (Composition Comp, int Channel) Piece(int bars)
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: bars);
            int ch = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).First().ChannelIndex;
            return (comp, ch);
        }

        [Fact]
        public void TheRange_IsTheOverlappingMeasures_PlusOneEachSide()
        {
            var (comp, _) = Piece(10);   // ten whole-note measures, one pixel a chronon
            // A window from the middle of measure 3 to the middle of measure 5 (0-based 2..4).
            var (first, last) = NoteChannelLane.DrawWindowMeasureRange(comp.Measures, 2.5 * W, 4.5 * W, 1.0);
            Assert.Equal((1, 5), (first, last));

            // Clamped at the piece's ends.
            Assert.Equal((0, 1), NoteChannelLane.DrawWindowMeasureRange(comp.Measures, 0, 0.5 * W, 1.0));
            Assert.Equal((8, 9), NoteChannelLane.DrawWindowMeasureRange(comp.Measures, 9.5 * W, 20 * W, 1.0));

            // No window: every measure.
            Assert.Equal((0, 9), NoteChannelLane.DrawWindowMeasureRange(comp.Measures, double.NegativeInfinity, double.PositiveInfinity, 1.0));
        }

        [Fact]
        public void TheGather_TakesOnlyTheRangesEvents_InTimeOrder()
        {
            var (comp, ch) = Piece(6);
            for (int bar = 1; bar <= 6; bar++)
                comp.GetMeasure(bar)!.GetChannelBar(ch)!.AddEvent(new ZyNote { MidiNoteNum = 60 + bar, StartTime = 0, MetricChronons = Q }, comp);

            var events = NoteChannelLane.GatherEventsForDraw(comp, new HashSet<int> { ch }, 2, 3, out _);
            var notes = events.OfType<ZyNote>().Select(n => n.MidiNoteNum).ToList();
            Assert.Equal(new[] { 63, 64 }, notes);   // measures 3 and 4 only
            Assert.Equal(events.OrderBy(e => e.AbsoluteStartTime).ThenBy(e => e.Channel).ToList(), events);
        }

        [Fact]
        public void ARestAtTheWindowsStart_SitsInTheLaneOfTheNoteBeforeTheWindow()
        {
            var (comp, ch) = Piece(4);
            comp.GetMeasure(1)!.GetChannelBar(ch)!.AddEvent(new ZyNote { MidiNoteNum = 67, StartTime = 0, MetricChronons = Q }, comp);
            comp.GetMeasure(3)!.GetChannelBar(ch)!.AddEvent(new ZyRest { StartTime = 0, MetricChronons = Q }, comp);

            // The window holds measures 3 and 4 (indices 2, 3); the note is in measure 1.
            var events = NoteChannelLane.GatherEventsForDraw(comp, new HashSet<int> { ch }, 2, 3, out var before);
            Assert.Equal(67, before[ch]);

            var (_, rests) = NoteChannelLane.BuildRestArtifactLayers(events, before);
            var rest = Assert.Single(rests, r => r.Event is ZyRest);
            Assert.Equal(67, rest.AnchorMidi);

            // Without the seed the same rest would wait for a note after it and take a fallback lane.
            var (_, unseeded) = NoteChannelLane.BuildRestArtifactLayers(events);
            Assert.NotEqual(67, Assert.Single(unseeded, r => r.Event is ZyRest).AnchorMidi);
        }
    }
}

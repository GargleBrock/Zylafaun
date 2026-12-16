using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The bars the Motivic Row Studio's rhythm staff starts from (slice 3, 2026-10-22):
    /// a run of pitches as even quarters in 4/4, the last bar padded to its meter.
    /// </summary>
    public class RowRhythmBarsTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        [Fact]
        public void FourteenPitches_AreFourBarsOfQuarters_TheLastPadded()
        {
            var pitches = Enumerable.Range(60, 14).ToList();
            var bars = RowRhythmBars.FromPitches(pitches);

            Assert.Equal(4, bars.Count);
            Assert.Equal(3 * W, bars[3].StartTime);
            var notes = bars.SelectMany(m => m.GetChannelBar(0)!.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
            Assert.Equal(pitches, notes.Select(n => n.MidiNoteNum));
            Assert.All(notes, n => Assert.Equal(Q, n.MetricChronons));
            Assert.Equal(13 * Q, notes[13].AbsoluteStartTime);
            // The last bar's remaining half is padding.
            Assert.Contains(bars[3].GetChannelBar(0)!.Events, e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime == 3 * W + 2 * Q && e.MetricChronons == 2 * Q);
            // The full bars carry none.
            Assert.DoesNotContain(bars[0].GetChannelBar(0)!.Events, StreamPush.IsArtifact);
        }

        [Fact]
        public void NoPitches_NoBars()
        {
            Assert.Empty(RowRhythmBars.FromPitches(System.Array.Empty<int>()));
        }
    }
}

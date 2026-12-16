using System.Collections.Generic;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.ChantStudio;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Covers the single TotalChronons authority for saved melody assets
    /// (ISS-112): full width for every bar before the last note-bearing bar,
    /// that bar's note-content span, and nothing for trailing note-less bars.
    /// </summary>
    public class MergedBarTotalsTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE; // bar width used throughout
        private const ulong Q = W / 4;

        private static ChannelBar_Voice Bar(int measureNumber, params (ulong start, ulong dur)[] notes)
        {
            var bar = new ChannelBar_Voice(0, measureNumber);
            foreach (var (start, dur) in notes)
                bar.AddEventDirect(new ZyNote(start, dur, 60, 80, 0, EventSourceKind.Generated));
            return bar;
        }

        [Fact]
        public void TrailingEmptyBar_DoesNotPromoteThePartialBarToFullWidth()
        {
            // The ISS-112 shape: a full bar, a bar whose notes stop a quarter short,
            // and a trailing bar with no notes. The total must end at the last note.
            var bars = new List<ChannelBar>
            {
                Bar(1, (0, W)),
                Bar(2, (0, W - Q)),
                Bar(3),
            };

            Assert.Equal(W + (W - Q), MergedBarTotals.TotalChronons(bars, W));
        }

        [Fact]
        public void FlushEnd_CountsEveryBarFully()
        {
            var bars = new List<ChannelBar>
            {
                Bar(1, (0, W)),
                Bar(2, (0, W)),
            };

            Assert.Equal(2 * W, MergedBarTotals.TotalChronons(bars, W));
        }

        [Fact]
        public void OverhangingNote_ReachesItsTrueEndAcrossEmptyBars()
        {
            // A note filed by its start bar can cross the barline; bars after it
            // hold nothing. The total must reach the note's actual end.
            var bars = new List<ChannelBar>
            {
                Bar(1, (0, W)),
                Bar(2, (W - Q, 2 * Q)), // starts late in bar 2, ends a quarter into bar 3
                Bar(3),
            };

            Assert.Equal(W + (W - Q) + 2 * Q, MergedBarTotals.TotalChronons(bars, W));
        }

        [Fact]
        public void RestsAndArtifacts_DoNotCountAsContent()
        {
            var trailing = new ChannelBar_Voice(0, 2);
            trailing.AddEventDirect(new ZyRest(0UL, W, 0));
            trailing.AddEventDirect(new ZyArtifact(0UL, W, 0));

            var bars = new List<ChannelBar>
            {
                Bar(1, (0, W - Q)),
                trailing,
            };

            Assert.Equal(W - Q, MergedBarTotals.TotalChronons(bars, W));
        }

        [Fact]
        public void NoNotesAnywhere_YieldsZero()
        {
            var bars = new List<ChannelBar> { Bar(1), Bar(2) };
            Assert.Equal(0UL, MergedBarTotals.TotalChronons(bars, W));
        }

        [Fact]
        public void NoteContentChronons_MeasuresNotesOnly()
        {
            var bar = new ChannelBar_Voice(0, 1);
            bar.AddEventDirect(new ZyNote(0UL, Q, 60, 80, 0, EventSourceKind.Generated));
            bar.AddEventDirect(new ZyRest(Q, W - Q, 0)); // rest continues past the note

            Assert.Equal(Q, MergedBarTotals.NoteContentChronons(bar));
        }
    }
}

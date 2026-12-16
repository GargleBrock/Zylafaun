using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D539 (his report and order 2026-11-21): with Viewing: All Channels, the Up and Down
    /// arrows did not change a selected tuplet note's pitch — they changed its channel number
    /// only, so the note turned the next voice's colour while it stayed stored in its own
    /// voice's bar, inside that voice's tuplet. His order: "always change pitch of selected
    /// note(s) by a semitone."
    /// </summary>
    public class NoteLaneArrowTransposeTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        [Fact]
        public void In_a_lane_of_several_channels_the_arrows_transpose_a_whole_tuplet_and_keep_its_voice()
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
                    var measures = c.Measures.ToList();
                    var first = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 100, Ch)!;
                    var tied = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 60, new MetricLength(4), 100, Ch)!;
                    var last = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 64, new MetricLength(4), 100, Ch)!;
                    first.Tie = TieFlags.Right;
                    tied.Tie = TieFlags.Left;

                    var measure = measures[0];
                    var bar = measure.GetChannelBar(Ch)!;
                    TupletGroups.Place(bar, measure.StartTime, measure.MeasureNumber, 0, 3 * Q, 3, 2, c);

                    // The lane shows both voices, as Viewing: All Channels does.
                    var otherBar = measure.GetChannelBar(Ch + 1);
                    Assert.NotNull(otherBar);
                    var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch, Ch + 1 } };
                    Assert.True(lane.SelectTupletGroupOf(first));

                    // Up: every member a semitone higher; the tied pair moved once, not twice.
                    // Two moved by the press; the tied partner was carried by its tie.
                    Assert.Equal(2, lane.TransposeSelectedNotes(+1));
                    Assert.Equal(new[] { 61, 61, 65 }, new[] { first.MidiNoteNum, tied.MidiNoteNum, last.MidiNoteNum });

                    // Down twice: back past where they began.
                    lane.TransposeSelectedNotes(-1);
                    lane.TransposeSelectedNotes(-1);
                    Assert.Equal(new[] { 59, 59, 63 }, new[] { first.MidiNoteNum, tied.MidiNoteNum, last.MidiNoteNum });

                    // Nothing changed voice: each note is still channel 1's, stored in channel 1's bar,
                    // still a member of its tuplet; the other voice holds none of them.
                    foreach (var n in new[] { first, tied, last })
                    {
                        Assert.Equal(Ch, n.Channel);
                        Assert.Contains(n, bar.Events);
                        Assert.DoesNotContain(n, otherBar!.Events);
                        Assert.NotNull(TupletGroups.GroupOf(n));
                    }
                    Assert.True(first.TiedRight);
                    Assert.True(tied.TiedLeft);
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

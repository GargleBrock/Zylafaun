using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D543 first amendment (his word 2026-11-22: "the Left / Right arrows should be silent
    /// there too"): the Left and Right arrow keys step the selection from event to event and
    /// sound each note they reach — but a note tied from the note before it has no attack of
    /// its own, so stepping onto it, from either side, sounds nothing.
    /// </summary>
    public class NoteLaneArrowStepTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        // Channel index 1 is the composition's first staff (index 0 is the tempo channel).
        // It holds MIDI number 1, so its notes are sent to the player on sounding channel 0
        // (D281 eighth amendment); the lane's list of sounding preview notes holds what was
        // sent.
        private const int Sounding = 0;

        [Fact]
        public void The_arrows_stepping_onto_a_note_tied_from_the_one_before_it_sound_nothing()
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                    var measures = c.Measures.ToList();
                    var first = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 100, Ch)!;
                    var tied = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 60, new MetricLength(4), 100, Ch)!;
                    var after = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 64, new MetricLength(4), 100, Ch)!;
                    first.Tie = TieFlags.Right;
                    tied.Tie = TieFlags.Left;
                    var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                    // Nothing selected: Right takes the first event, without sound.
                    Assert.True(lane.StepSelectionInTime(later: true));
                    Assert.Same(first, Assert.Single(lane.SelectedEvents));
                    Assert.Empty(lane.TimedPreviewNotes);

                    // Right onto the note tied from the first: selected, and silent.
                    Assert.True(lane.StepSelectionInTime(later: true));
                    Assert.Same(tied, Assert.Single(lane.SelectedEvents));
                    Assert.Empty(lane.TimedPreviewNotes);

                    // Right onto the next note, tied to nothing: it sounds.
                    Assert.True(lane.StepSelectionInTime(later: true));
                    Assert.Same(after, Assert.Single(lane.SelectedEvents));
                    Assert.Equal(new[] { (Sounding, 64) }, lane.TimedPreviewNotes.ToArray());

                    // Left, back onto the tied note from its other side: silent again, and
                    // the note before no longer sounding.
                    Assert.True(lane.StepSelectionInTime(later: false));
                    Assert.Same(tied, Assert.Single(lane.SelectedEvents));
                    Assert.Empty(lane.TimedPreviewNotes);

                    // Left onto the first note of the tied pair: it has the attack, it sounds.
                    Assert.True(lane.StepSelectionInTime(later: false));
                    Assert.Same(first, Assert.Single(lane.SelectedEvents));
                    Assert.Equal(new[] { (Sounding, 60) }, lane.TimedPreviewNotes.ToArray());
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

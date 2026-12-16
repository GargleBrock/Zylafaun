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
    /// His report 2026-11-12: moving a selected note with the Up and Down arrows sounded every
    /// pitch it passed and none stopped, so they piled into a cluster — the transposition sent
    /// a note-on for each press and never a note-off. Each press now goes through the timed
    /// preview, which stops what the last one left sounding before it sounds the new pitches.
    /// </summary>
    public class NoteLanePreviewTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        // Channel index 1 is the composition's first staff (index 0 is the tempo channel).
        // It holds MIDI number 1, so its notes are sent to the player on sounding channel 0
        // (D281 eighth amendment); the lane's list of sounding preview notes holds what was
        // sent.
        private const int Sounding = 0;

        [Fact]
        public void Each_preview_stops_the_last_ones_notes_so_nothing_piles_up()
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                    var note = NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, 0, 60, new MetricLength(4), 100, Ch)!;
                    var other = NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, Q, 64, new MetricLength(4), 100, Ch)!;
                    var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                    // Three arrow presses on one note: only the last pitch is held.
                    for (int step = 0; step < 3; step++)
                    {
                        note.MidiNoteNum = 61 + step;
                        lane.PreviewNotesTimed(new[] { note });
                        Assert.Equal(new[] { (Sounding, 61 + step) }, lane.TimedPreviewNotes.ToArray());
                    }

                    // A selection of two moved together: both sound, then both give way.
                    lane.PreviewNotesTimed(new[] { note, other });
                    Assert.Equal(new[] { (Sounding, 63), (Sounding, 64) }, lane.TimedPreviewNotes.ToArray());
                    other.MidiNoteNum = 65;
                    lane.PreviewNotesTimed(new[] { other });
                    Assert.Equal(new[] { (Sounding, 65) }, lane.TimedPreviewNotes.ToArray());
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

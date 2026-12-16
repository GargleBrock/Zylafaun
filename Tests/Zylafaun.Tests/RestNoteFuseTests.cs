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
    /// D548 (his order 2026-11-25): "within a channel, when a rest and a note that follows it
    /// immediately are selected together and the note of that pair is clicked, the rest becomes
    /// a note of that same pitch and those two notes are fused together as one. Not tied one note
    /// of the combined length, unless, of course, it crosses a barline."
    /// </summary>
    public class RestNoteFuseTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private static ZyRest AddRest(Composition c, int measureIndex, ulong absStart, ulong length)
        {
            var measure = c.Measures.ToList()[measureIndex];
            var rest = new ZyRest(absStart - measure.StartTime, length, Ch)
            {
                AbsoluteStartTime = absStart,
                MeasureNumber = measure.MeasureNumber,
                Composition = c,
            };
            measure.GetChannelBar(Ch)!.AddEvent(rest, c);
            return rest;
        }

        private static IEnumerable<ChannelEvent> Events(Composition c)
            => c.Measures.SelectMany(m => m.GetChannelBar(Ch)!.Events).Where(e => e is not ChronLine);

        private static SelectedEventSet SelectedOf(NoteChannelLane lane)
            => (SelectedEventSet)typeof(NoteChannelLane)
                .GetField("_selectedEvents", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(lane)!;

        [Fact]
        public void A_rest_and_the_note_after_it_become_one_note_of_the_two_lengths_and_one_undo_parts_them()
        {
            RunOnSta(() =>
            {
                var undo = Zylafaun.Services.UndoRedoManager.Instance;
                try
                {
                    var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                    var measures = c.Measures.ToList();
                    NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(2), 100, Ch);
                    var rest = AddRest(c, 0, 2 * Q, Q);
                    var e4 = NotePlacement.PlaceNote(measures, c.ChannelCount, 3 * Q, 64, new MetricLength(4), 90, Ch)!;
                    var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                    undo.Clear();

                    SelectedOf(lane).Add(rest);
                    SelectedOf(lane).Add(e4);
                    Assert.True(lane.TryFuseRestIntoNote(e4));

                    // One note, untied, from the rest's start for a half note; no rest left.
                    Assert.Empty(Events(c).OfType<ZyRest>());
                    var fused = Assert.Single(Events(c).OfType<ZyNote>(), n => n.MidiNoteNum == 64);
                    Assert.Same(e4, fused);
                    Assert.Equal(2 * Q, fused.AbsoluteStartTime);
                    Assert.Equal(2 * Q, fused.MetricChronons);
                    Assert.Equal(90, fused.Velocity);
                    Assert.Equal(TieFlags.None, fused.Tie);
                    Assert.Equal(2, fused.WrittenValue!.BaseNote);
                    // Selected alone.
                    Assert.Equal(new ChannelEvent[] { fused }, SelectedOf(lane).ToArray());

                    undo.Undo();
                    var restBack = Assert.Single(Events(c).OfType<ZyRest>());
                    Assert.Equal(2 * Q, restBack.AbsoluteStartTime);
                    Assert.Equal(Q, restBack.MetricChronons);
                    var noteBack = Events(c).OfType<ZyNote>().Single(n => n.MidiNoteNum == 64);
                    Assert.Equal(3 * Q, noteBack.AbsoluteStartTime);
                    Assert.Equal(Q, noteBack.MetricChronons);
                }
                finally { undo.Clear(); }
            });
        }

        [Fact]
        public void Across_a_bar_line_the_fused_note_is_tied_notes_one_per_bar_and_keeps_its_tie_on()
        {
            RunOnSta(() =>
            {
                try
                {
                    var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
                    var measures = c.Measures.ToList();
                    NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(2, 1), 100, Ch);
                    var rest = AddRest(c, 0, 3 * Q, Q);                       // the last beat of bar 1
                    var d = NotePlacement.PlaceNote(measures, c.ChannelCount, 4 * Q, 62, new MetricLength(4), 100, Ch)!;
                    var dNext = NotePlacement.PlaceNote(measures, c.ChannelCount, 5 * Q, 62, new MetricLength(4), 100, Ch)!;
                    d.Tie |= TieFlags.Right;
                    dNext.Tie |= TieFlags.Left;
                    var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                    SelectedOf(lane).Add(rest);
                    SelectedOf(lane).Add(d);
                    Assert.True(lane.TryFuseRestIntoNote(d));

                    var ds = Events(c).OfType<ZyNote>().Where(n => n.MidiNoteNum == 62).OrderBy(n => n.AbsoluteStartTime).ToList();
                    Assert.Equal(3, ds.Count);
                    // Bar 1's last beat, tied over the bar line to bar 2's first beat, which is
                    // still tied on to the D after it.
                    Assert.Equal((3 * Q, Q, TieFlags.Right), (ds[0].AbsoluteStartTime, ds[0].MetricChronons!.Value, ds[0].Tie));
                    Assert.Equal((4 * Q, Q, TieFlags.Both), (ds[1].AbsoluteStartTime, ds[1].MetricChronons!.Value, ds[1].Tie));
                    Assert.Same(dNext, ds[2]);
                    Assert.Equal(TieFlags.Left, dNext.Tie);
                    Assert.Empty(Events(c).OfType<ZyRest>());
                }
                finally { Zylafaun.Services.UndoRedoManager.Instance.Clear(); }
            });
        }

        [Fact]
        public void Anything_but_a_rest_with_the_note_right_after_it_is_left_to_the_ordinary_click()
        {
            RunOnSta(() =>
            {
                try
                {
                    var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                    var measures = c.Measures.ToList();
                    var c4 = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 100, Ch)!;
                    var rest = AddRest(c, 0, Q, Q);
                    var e4 = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 64, new MetricLength(4), 100, Ch)!;
                    var restLate = AddRest(c, 0, 3 * Q, Q);
                    var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                    var selected = SelectedOf(lane);

                    // A note with the rest AFTER it.
                    selected.Add(c4); selected.Add(rest);
                    Assert.False(lane.TryFuseRestIntoNote(c4));

                    // A rest not touching the note.
                    selected.Clear(); selected.Add(restLate); selected.Add(c4);
                    Assert.False(lane.TryFuseRestIntoNote(c4));

                    // Three selected.
                    selected.Clear(); selected.Add(c4); selected.Add(rest); selected.Add(e4);
                    Assert.False(lane.TryFuseRestIntoNote(e4));

                    // The note alone.
                    selected.Clear(); selected.Add(e4);
                    Assert.False(lane.TryFuseRestIntoNote(e4));

                    // Nothing changed.
                    Assert.Equal(2, Events(c).OfType<ZyRest>().Count());
                    Assert.Equal(2 * Q, e4.AbsoluteStartTime);
                }
                finally { Zylafaun.Services.UndoRedoManager.Instance.Clear(); }
            });
        }

        private static void RunOnSta(Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

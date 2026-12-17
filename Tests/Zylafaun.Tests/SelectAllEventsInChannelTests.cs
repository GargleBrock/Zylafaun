using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Controls;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D587 (his order 2026-12-16: "Include on that, below Mark as set by user, Select all events
    /// in channel"): the right-click menu on an event, which the roll and the Notation share,
    /// offers Select All Events in Channel just below Mark as Set by User, and it selects every
    /// note, chord, rest and artifact of the clicked event's channel in place of what was
    /// selected. Two voices, four bars of 4/4: C4 D4 in bar 1 on voice 1, G4 whole in bar 2 on voice 2.
    /// </summary>
    public class SelectAllEventsInChannelTests
    {
        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static Composition Piece()
        {
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            var measures = c.Measures.ToList();
            NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 90, 1);
            NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 62, new MetricLength(4), 90, 1);
            NotePlacement.PlaceNote(measures, c.ChannelCount, W, 67, new MetricLength(1), 90, 2);
            return c;
        }

        private static NoteChannelLane Lane(Composition c) => new() { Composition = c, ChannelIndices = new List<int> { 1, 2 } };

        private static SelectedEventSet Selection(NoteChannelLane lane)
            => (SelectedEventSet)typeof(NoteChannelLane).GetField("_selectedEvents", Priv)!.GetValue(lane)!;

        [Fact]
        public void The_entry_stands_just_below_Mark_as_Set_by_User()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                var note = c.Measures[0].GetChannelBar(1)!.Events.OfType<ZyNote>().First();
                var menu = new ContextMenu();
                typeof(NoteChannelLane).GetMethod("AddMarkAndEmptyItems", Priv)!.Invoke(lane, new object[] { menu, note });

                var headers = menu.Items.OfType<MenuItem>().Select(i => i.Header as string).ToList();
                int mark = headers.IndexOf("Mark as Set by User");
                Assert.True(mark >= 0);
                Assert.Equal("Select All Events in Channel", headers[mark + 1]);
                Assert.Equal("Empty the Channel", headers[mark + 2]);
            });
        }

        [Fact]
        public void It_selects_the_whole_channel_in_place_of_what_was_selected()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                var other = c.Measures[1].GetChannelBar(2)!.Events.OfType<ZyNote>().Single();
                Selection(lane).Add(other);

                int count = lane.SelectAllEventsInChannel(1);

                var expected = c.Measures.SelectMany(m => m.GetChannelBar(1)!.Events)
                    .Where(e => e.MetricChronons.HasValue && e is ZyNote or ZyChord or ZyRest or ZyArtifact)
                    .ToHashSet();
                var selected = Selection(lane).ToHashSet();
                Assert.Equal(expected.Count, count);
                Assert.True(expected.SetEquals(selected));
                Assert.Contains(selected, e => e is ZyNote { MidiNoteNum: 60 });
                Assert.Contains(selected, e => e is ZyRest or ZyArtifact);   // what fills the empty bars
                Assert.DoesNotContain(other, selected);
                Assert.False(UndoRedoManager.Instance.CanUndo);   // selecting changes nothing
            });
        }

        private static void OnUiThread(Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    typeof(StreamListTests).GetMethod("EnsureApplicationResources", BindingFlags.Static | BindingFlags.NonPublic)!
                        .Invoke(null, null);
                    UndoRedoManager.Instance.Clear();
                    body();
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

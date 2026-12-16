using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Shapes;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His two reports of 2026-12-07 on the piano roll. (1) "When I solo a line and then
    /// group select, the group select selects non-soloed lines as well. That should not be
    /// the case." (2) "Undo doesn't work on moving the group-selected note": a group dragged
    /// in pitch and in time onto other notes raised the Write / Shift Right menu AFTER its
    /// pitches had been written; the menu closed without a choice dropped the recording and
    /// left the new pitches standing. Two voices, four bars of 4/4: C4 D4 E4 F4 on voice 1
    /// and C5 D5 E5 F5 on voice 2 in bar 1, G4 whole on voice 1 in bar 2.
    /// </summary>
    public class GroupSelectSoloAndMoveTakeBackTests
    {
        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static Composition Piece()
        {
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            var measures = c.Measures.ToList();
            int[] low = { 60, 62, 64, 65 };
            int[] high = { 72, 74, 76, 77 };
            for (int i = 0; i < 4; i++)
            {
                NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)i * Q, low[i], new MetricLength(4), 90, 1);
                NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)i * Q, high[i], new MetricLength(4), 90, 2);
            }
            NotePlacement.PlaceNote(measures, c.ChannelCount, W, 67, new MetricLength(1), 90, 1);
            return c;
        }

        private static string Reading(Composition c)
            => string.Join(" ", c.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>()
                .OrderBy(n => n.Channel).ThenBy(n => n.AbsoluteStartTime)
                .Select(n => $"{n.Channel}:{n.AbsoluteStartTime / Q}q:{n.MidiNoteNum}"));

        private static NoteChannelLane Lane(Composition c)
            => new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { 1, 2 } };

        private static SelectedEventSet Selection(NoteChannelLane lane)
            => (SelectedEventSet)typeof(NoteChannelLane).GetField("_selectedEvents", Priv)!.GetValue(lane)!;

        private static void Set(NoteChannelLane lane, string field, object? value)
            => typeof(NoteChannelLane).GetField(field, Priv)!.SetValue(lane, value);

        private static object? Call(NoteChannelLane lane, string method, params object?[] args)
            => typeof(NoteChannelLane).GetMethod(method, Priv)!.Invoke(lane, args);

        /// <summary>Draws a selection box over the whole lane and lets go of it.</summary>
        private static void BoxSelectEverything(NoteChannelLane lane)
        {
            var box = new Rectangle { Width = 1e9, Height = 1e6 };
            Canvas.SetLeft(box, 0);
            Canvas.SetTop(box, 0);
            Set(lane, "_selectionBox", box);
            Call(lane, "CompleteBoxSelection");
        }

        /// <summary>The state a press on <paramref name="pressed"/> leaves, with <paramref name="group"/> selected.</summary>
        private static void ArmGroupDrag(NoteChannelLane lane, List<ChannelEvent> group, ZyNote pressed)
        {
            foreach (var e in group) Selection(lane).Add(e);
            var origins = (IDictionary)typeof(NoteChannelLane).GetField("_groupDragOrigins", Priv)!.GetValue(lane)!;
            foreach (var e in group)
                origins[e] = (e.AbsoluteStartTime, 0.0, 0.0, (Rectangle?)null);
            Set(lane, "_dragEvent", pressed);
            Set(lane, "_dragInitialPitch", pressed.MidiNoteNum);
            var contexts = (IDictionary)typeof(NoteChannelLane).GetField("_dragChannelContexts", Priv)!.GetValue(lane)!;
            var pitches = (IDictionary)typeof(NoteChannelLane).GetField("_dragChannelPitches", Priv)!.GetValue(lane)!;
            foreach (int ch in group.Select(e => e.Channel).Distinct())
            {
                contexts[ch] = PitchContextResolver.NeutralChromatic();
                pitches[ch] = group.Where(e => e.Channel == ch).OfType<ZyNote>().Select(n => n.MidiNoteNum).ToList();
            }
        }

        [Fact]
        public void With_no_solo_the_box_takes_both_voices()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                BoxSelectEverything(lane);
                Assert.Equal(new[] { 1, 2 }, Selection(lane).Select(e => e.Channel).Distinct().OrderBy(ch => ch));
            });
        }

        [Fact]
        public void With_a_voice_soloed_the_box_takes_that_voice_only()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                c.SetSoloedChannels(new[] { 1 });
                Assert.Equal(new[] { 1 }, c.SoloedChannelIndices());
                var lane = Lane(c);
                BoxSelectEverything(lane);

                Assert.NotEmpty(Selection(lane));
                Assert.All(Selection(lane), e => Assert.Equal(1, e.Channel));
                Assert.Equal(5, Selection(lane).OfType<ZyNote>().Count());   // C D E F and the G of bar 2
            });
        }

        [Fact]
        public void A_group_move_of_two_voices_is_one_undo_step()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                string before = Reading(c);
                var group = c.Measures[0].GetAllEvents().OfType<ZyNote>().Cast<ChannelEvent>().ToList();
                ArmGroupDrag(lane, group, (ZyNote)group.First(e => e.Channel == 2));

                var args = new object?[] { new List<int>(), (long)(2 * W), 72, null, null, null };
                Assert.True((bool)Call(lane, "CommitChannelTransfer", args)!);
                Call(lane, "CommitActiveEdit");

                Assert.NotEqual(before, Reading(c));
                Assert.True(UndoRedoManager.Instance.CanUndo);
                UndoRedoManager.Instance.Undo();
                Assert.Equal(before, Reading(c));
            });
        }

        [Fact]
        public void The_menu_closed_without_a_choice_puts_the_dragged_pitches_back()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                string before = Reading(c);
                var group = c.Measures[0].GetChannelBar(1)!.Events.OfType<ZyNote>().Cast<ChannelEvent>().ToList();
                var pressed = (ZyNote)group[0];
                ArmGroupDrag(lane, group, pressed);

                // The release: the recording opens, the pitches are written two rows up,
                // and the move in time (onto the G of bar 2) raises the menu.
                var begin = typeof(NoteChannelLane).GetMethod("BeginEdit", Priv, null, new[] { typeof(string), typeof(int) }, null)!;
                Set(lane, "_activeEdit", begin.Invoke(lane, new object[] { "Move 4 events", 1 }));
                Assert.True((bool)Call(lane, "CommitPitchMove", pressed.MidiNoteNum + 2)!);
                Assert.NotEqual(before, Reading(c));
                Set(lane, "_editAwaitingMenu", true);
                Selection(lane).Remove(pressed);   // the release lets go of the pressed note

                // The menu is closed without a choice.
                IList<(ChannelEvent evt, ulong newAbs)> moves =
                    group.Select(e => (evt: e, newAbs: e.AbsoluteStartTime + W)).ToList();
                Call(lane, "TakeBackMoveAwaitingMenu", moves);

                Assert.Equal(before, Reading(c));
                Assert.False(UndoRedoManager.Instance.CanUndo);
                Assert.Equal(4, Selection(lane).Count);
                Assert.All(Selection(lane), e => Assert.NotNull(e.OwningBar));
            });
        }

        [Fact]
        public void The_menu_closed_by_a_press_elsewhere_puts_the_pitches_back_and_leaves_that_presss_selection()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                string before = Reading(c);
                var group = c.Measures[0].GetChannelBar(1)!.Events.OfType<ZyNote>().Cast<ChannelEvent>().ToList();
                var pressed = (ZyNote)group[0];
                ArmGroupDrag(lane, group, pressed);

                var begin = typeof(NoteChannelLane).GetMethod("BeginEdit", Priv, null, new[] { typeof(string), typeof(int) }, null)!;
                Set(lane, "_activeEdit", begin.Invoke(lane, new object[] { "Move 4 events", 1 }));
                Assert.True((bool)Call(lane, "CommitPitchMove", pressed.MidiNoteNum + 2)!);
                Set(lane, "_editAwaitingMenu", true);

                // A press elsewhere closed the menu and selected the G of bar 2 alone.
                foreach (var e in group) Selection(lane).Remove(e);
                var g = c.Measures[1].GetChannelBar(1)!.Events.OfType<ZyNote>().Single();
                Selection(lane).Add(g);

                IList<(ChannelEvent evt, ulong newAbs)> moves =
                    group.Select(e => (evt: e, newAbs: e.AbsoluteStartTime + W)).ToList();
                Call(lane, "TakeBackMoveAwaitingMenu", moves);

                Assert.Equal(before, Reading(c));
                Assert.False(UndoRedoManager.Instance.CanUndo);
                var only = Assert.Single(Selection(lane));
                Assert.Equal(67, ((ZyNote)only).MidiNoteNum);
                Assert.NotNull(only.OwningBar);
            });
        }

        [Fact]
        public void The_menu_closed_over_a_move_in_time_alone_changes_nothing_and_keeps_the_group_selected()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                string before = Reading(c);
                var group = c.Measures[0].GetChannelBar(1)!.Events.OfType<ZyNote>().Cast<ChannelEvent>().ToList();
                var pressed = (ZyNote)group[0];
                ArmGroupDrag(lane, group, pressed);

                var begin = typeof(NoteChannelLane).GetMethod("BeginEdit", Priv, null, new[] { typeof(string), typeof(int) }, null)!;
                Set(lane, "_activeEdit", begin.Invoke(lane, new object[] { "Move 4 events", 1 }));
                Set(lane, "_editAwaitingMenu", true);
                Selection(lane).Remove(pressed);

                IList<(ChannelEvent evt, ulong newAbs)> moves =
                    group.Select(e => (evt: e, newAbs: e.AbsoluteStartTime + W)).ToList();
                Call(lane, "TakeBackMoveAwaitingMenu", moves);

                Assert.Equal(before, Reading(c));
                Assert.False(UndoRedoManager.Instance.CanUndo);
                Assert.Equal(4, Selection(lane).Count);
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

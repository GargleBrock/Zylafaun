using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D384 seventh amendment (his "all five", 2026-12-07; ISS-246, the copy box "a little
    /// awkward to use"): Ctrl+C raises the box; the pitches follow only how far the box is
    /// moved up or down; the roll scrolls near its edges during a drag (not testable without
    /// a screen); Overwrite / Push is a switch on the box; only Esc removes it, and Esc
    /// during a drag takes the drag back. Four bars of 4/4, one voice: C4 D4 E4 F4 in bar 1,
    /// G4 whole in bar 3.
    /// </summary>
    public class CopyBoxSeventhAmendmentTests
    {
        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private static Composition Piece()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            var measures = c.Measures.ToList();
            int[] pitches = { 60, 62, 64, 65 };
            for (int i = 0; i < 4; i++)
                NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)i * Q, pitches[i], new MetricLength(4), 90, Ch);
            NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * W, 67, new MetricLength(1), 90, Ch);
            return c;
        }

        private static List<(ulong At, int Pitch)> Notes(Composition c)
            => c.Measures.SelectMany(m => m.GetChannelBar(Ch)!.Events).OfType<ZyNote>()
                .OrderBy(n => n.AbsoluteStartTime).Select(n => (n.AbsoluteStartTime, n.MidiNoteNum)).ToList();

        private static NoteChannelLane Lane(Composition c) => new() { Composition = c, ChannelIndices = new List<int> { Ch } };

        private static SelectedEventSet Selection(NoteChannelLane lane)
            => (SelectedEventSet)typeof(NoteChannelLane).GetField("_selectedEvents", Priv)!.GetValue(lane)!;

        private static void SelectBarOne(NoteChannelLane lane, Composition c)
        {
            foreach (var n in c.Measures[0].GetChannelBar(Ch)!.Events.OfType<ZyNote>()) Selection(lane).Add(n);
        }

        private static object Box(NoteChannelLane lane) => typeof(NoteChannelLane).GetField("_copyBox", Priv)!.GetValue(lane)!;
        private static T Get<T>(object box, string name) => (T)box.GetType().GetField(name)!.GetValue(box)!;
        private static void Put(object box, string name, object value) => box.GetType().GetField(name)!.SetValue(box, value);
        private static void SetLane(NoteChannelLane lane, string name, object value) => typeof(NoteChannelLane).GetField(name, Priv)!.SetValue(lane, value);
        private static object? Call(NoteChannelLane lane, string name, params object[] args) => typeof(NoteChannelLane).GetMethod(name, Priv)!.Invoke(lane, args);

        /// <summary>Drops the box at <paramref name="at"/>, moved <paramref name="rows"/> rows from where it stood.</summary>
        private static void DropAt(NoteChannelLane lane, ulong at, int rows, bool push = false)
        {
            object box = Box(lane);
            Put(box, "Start", at);
            Put(box, "Offset", Get<int>(box, "Offset") + rows);
            Put(box, "ByDegrees", false);
            Call(lane, "FinishCopyBoxDrop", push);
        }

        [Fact]
        public void The_box_stands_above_the_group_but_carries_its_pitches_unmoved()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                SelectBarOne(lane, c);
                Assert.True(lane.CopySelectionByKey());   // Ctrl+C with a group selected

                object box = Box(lane);
                Assert.Equal(0, Get<int>(box, "Offset"));
                Assert.True(Get<int>(box, "Lift") > 0);    // drawn above the group
            });
        }

        [Fact]
        public void A_straight_sideways_drop_writes_the_same_pitches()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                SelectBarOne(lane, c);
                lane.CopySelectionByKey();
                DropAt(lane, W, rows: 0);

                Assert.Equal(new[] { (W, 60), (W + Q, 62), (W + 2 * Q, 64), (W + 3 * Q, 65) },
                    Notes(c).Where(n => n.At >= W && n.At < 2 * W));
            });
        }

        [Fact]
        public void After_a_drop_the_box_carries_what_it_wrote_and_a_sideways_drop_repeats_it()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                SelectBarOne(lane, c);
                lane.CopySelectionByKey();
                DropAt(lane, W, rows: 2);        // two rows up: D E F# G
                object box = Box(lane);
                Assert.Equal(2, Get<int>(box, "Offset"));
                Assert.True(Get<int>(box, "Lift") > 0);   // moved up above what it wrote
                DropAt(lane, 3 * W, rows: 0);    // straight sideways: the same again

                var expected = new[] { 62, 64, 66, 67 };
                Assert.Equal(expected, Notes(c).Where(n => n.At >= W && n.At < 2 * W).Select(n => n.Pitch));
                Assert.Equal(expected, Notes(c).Where(n => n.At >= 3 * W).Select(n => n.Pitch));
            });
        }

        [Fact]
        public void The_box_holds_its_own_copy_and_a_later_change_to_the_source_does_not_reach_it()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                SelectBarOne(lane, c);
                lane.CopySelectionByKey();
                c.Measures[0].GetChannelBar(Ch)!.Events.OfType<ZyNote>().First().MidiNoteNum = 48;
                DropAt(lane, W, rows: 0);

                Assert.Equal(60, Notes(c).First(n => n.At == W).Pitch);
            });
        }

        /// <summary>Lets go of the box at bar 3, moved there by a drag, set to Push.</summary>
        private static void ReleaseAtBarThree(NoteChannelLane lane)
        {
            object box = Box(lane);
            Put(box, "Push", true);
            Put(box, "ByDegrees", false);
            Put(box, "Start", 2 * W);
            SetLane(lane, "_copyBoxPointerDown", true);
            SetLane(lane, "_copyBoxDragging", true);
            SetLane(lane, "_copyBoxMoved", true);
            var release = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent };
            Call(lane, "CopyBox_MouseLeftButtonUp", lane, release);
        }

        // D384 eighth amendment (his order 2026-12-16): letting go asks before anything is written.
        [Fact]
        public void The_release_asks_and_writes_nothing_until_answered()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                SelectBarOne(lane, c);
                lane.CopySelectionByKey();
                var before = Notes(c);

                ReleaseAtBarThree(lane);

                Assert.True(lane.IsAskingCopyBoxDrop);
                Assert.Equal(before, Notes(c));
                Assert.False(UndoRedoManager.Instance.CanUndo);
            });
        }

        [Fact]
        public void The_answer_write_writes_by_the_switch_on_the_box()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                SelectBarOne(lane, c);
                lane.CopySelectionByKey();
                ReleaseAtBarThree(lane);

                Call(lane, "ApproveCopyBoxDrop");

                // Push: the G of bar 3 moved a bar later; the copy stands in bar 3.
                Assert.False(lane.IsAskingCopyBoxDrop);
                Assert.Equal(new[] { 60, 62, 64, 65 }, Notes(c).Where(n => n.At >= 2 * W && n.At < 3 * W).Select(n => n.Pitch));
                Assert.Contains((3 * W, 67), Notes(c));
                Assert.True(UndoRedoManager.Instance.CanUndo);
                Assert.True(lane.HasCopyBox);   // the box stays
            });
        }

        [Fact]
        public void Cancel_writes_nothing_and_leaves_the_box_where_it_was_let_go()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                SelectBarOne(lane, c);
                lane.CopySelectionByKey();
                var before = Notes(c);
                ReleaseAtBarThree(lane);

                Call(lane, "DeclineCopyBoxDrop");

                Assert.False(lane.IsAskingCopyBoxDrop);
                Assert.True(lane.HasCopyBox);
                Assert.Equal(2 * W, Get<ulong>(Box(lane), "Start"));
                Assert.Equal(before, Notes(c));
                Assert.False(UndoRedoManager.Instance.CanUndo);
            });
        }

        [Fact]
        public void Esc_during_a_drag_puts_the_box_back_and_writes_nothing()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                SelectBarOne(lane, c);
                lane.CopySelectionByKey();
                var before = Notes(c);
                object box = Box(lane);
                ulong start = Get<ulong>(box, "Start");
                SetLane(lane, "_copyBoxPressStart", start);
                SetLane(lane, "_copyBoxPressOffset", 0);
                SetLane(lane, "_copyBoxPointerDown", true);
                SetLane(lane, "_copyBoxDragging", true);
                Put(box, "Start", 2 * W);
                Put(box, "Offset", 3);
                Assert.True(lane.IsDraggingCopyBox);

                lane.CancelCopyBoxDrag();

                Assert.False(lane.IsDraggingCopyBox);
                Assert.True(lane.HasCopyBox);
                Assert.Equal(start, Get<ulong>(box, "Start"));
                Assert.Equal(0, Get<int>(box, "Offset"));
                Assert.Equal(before, Notes(c));
                Assert.False(UndoRedoManager.Instance.CanUndo);
            });
        }

        [Fact]
        public void While_dragged_an_outline_marks_each_row_a_note_would_land_on()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                SelectBarOne(lane, c);
                lane.CopySelectionByKey();
                object box = Box(lane);
                Put(box, "ByDegrees", false);
                Put(box, "Offset", 2);
                SetLane(lane, "_copyBoxDragging", true);
                Call(lane, "DrawCopyBox");

                var layer = (Canvas)typeof(NoteChannelLane).GetField("_copyBoxLayer", Priv)!.GetValue(lane)!;
                var outlines = layer.Children.OfType<Rectangle>().Where(r => r.Fill == null).OrderBy(Canvas.GetLeft).ToList();
                Assert.Equal(4, outlines.Count);
                // D4 E4 F#4 G4: rows 0, 2, 4, 5 above the first; the top of a higher row is smaller.
                double row = Canvas.GetTop(outlines[0]) - Canvas.GetTop(outlines[1]);
                Assert.True(row > 0);
                Assert.Equal(row, Canvas.GetTop(outlines[1]) - Canvas.GetTop(outlines[2]), 6);
                Assert.Equal(row / 2, Canvas.GetTop(outlines[2]) - Canvas.GetTop(outlines[3]), 6);
            });
        }

        [Fact]
        public void The_Overwrite_or_Push_setting_is_kept_for_the_next_box()
        {
            OnUiThread(() =>
            {
                var remembered = typeof(NoteChannelLane).GetField("_copyBoxPushRemembered", BindingFlags.Static | BindingFlags.NonPublic)!;
                object? was = remembered.GetValue(null);
                try
                {
                    remembered.SetValue(null, true);
                    var c = Piece();
                    var lane = Lane(c);
                    SelectBarOne(lane, c);
                    lane.CopySelectionByKey();
                    Assert.True(Get<bool>(Box(lane), "Push"));
                }
                finally { remembered.SetValue(null, was); }
            });
        }

        [Fact]
        public void Ctrl_C_with_nothing_selected_does_nothing()
        {
            OnUiThread(() =>
            {
                var lane = Lane(Piece());
                Assert.False(lane.CopySelectionByKey());
                Assert.False(lane.HasCopyBox);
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

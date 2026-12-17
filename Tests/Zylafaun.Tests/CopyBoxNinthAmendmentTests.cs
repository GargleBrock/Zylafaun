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
    /// D384 ninth amendment (his order 2026-12-16, "make Control-C copy and Control-V paste
    /// operate that way on box-selected notes"): Ctrl+V pastes the latest group copied, asking
    /// first as a drag's release does, and works again after Esc has removed the box. Where the
    /// keys keep their own meaning (typing, a list, a dialog to be answered) the roll leaves
    /// them. Four bars of 4/4, one voice: C4 D4 E4 F4 in bar 1, G4 whole in bar 3. The pointer
    /// cannot be placed without a screen, so these paste where the box stands.
    /// </summary>
    public class CopyBoxNinthAmendmentTests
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

        private static void CopyBarOne(NoteChannelLane lane, Composition c)
        {
            var selection = (SelectedEventSet)typeof(NoteChannelLane).GetField("_selectedEvents", Priv)!.GetValue(lane)!;
            foreach (var n in c.Measures[0].GetChannelBar(Ch)!.Events.OfType<ZyNote>()) selection.Add(n);
            Assert.True(lane.CopySelectionByKey());   // Ctrl+C
        }

        private static object Box(NoteChannelLane lane) => typeof(NoteChannelLane).GetField("_copyBox", Priv)!.GetValue(lane)!;
        private static void Put(object box, string name, object value) => box.GetType().GetField(name)!.SetValue(box, value);
        private static void Call(NoteChannelLane lane, string name) => typeof(NoteChannelLane).GetMethod(name, Priv)!.Invoke(lane, null);

        [Fact]
        public void Ctrl_V_with_nothing_copied_does_nothing()
        {
            OnUiThread(() =>
            {
                var lane = Lane(Piece());
                Assert.False(lane.HasCopyToPaste);
                Assert.False(lane.PasteCopyByKey(pointerOverLanes: false));
                Assert.False(lane.HasCopyBox);
            });
        }

        [Fact]
        public void Ctrl_V_asks_and_writes_nothing_until_answered()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                CopyBarOne(lane, c);
                Put(Box(lane), "Start", W);
                var before = Notes(c);

                Assert.True(lane.PasteCopyByKey(pointerOverLanes: false));

                Assert.True(lane.IsAskingCopyBoxDrop);
                Assert.Equal(before, Notes(c));
                Assert.False(UndoRedoManager.Instance.CanUndo);
            });
        }

        [Fact]
        public void Write_after_Ctrl_V_writes_the_copy_where_the_box_stands()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                CopyBarOne(lane, c);
                object box = Box(lane);
                Put(box, "Start", W);
                Put(box, "ByDegrees", false);
                lane.PasteCopyByKey(pointerOverLanes: false);

                Call(lane, "ApproveCopyBoxDrop");

                Assert.Equal(new[] { (W, 60), (W + Q, 62), (W + 2 * Q, 64), (W + 3 * Q, 65) },
                    Notes(c).Where(n => n.At >= W && n.At < 2 * W));
                Assert.True(UndoRedoManager.Instance.CanUndo);
                Assert.True(lane.HasCopyBox);
            });
        }

        [Fact]
        public void After_Esc_removed_the_box_Ctrl_V_raises_it_again_from_the_copy()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                CopyBarOne(lane, c);
                lane.RemoveCopyBox();   // Esc
                Assert.False(lane.HasCopyBox);
                Assert.True(lane.HasCopyToPaste);

                Assert.True(lane.PasteCopyByKey(pointerOverLanes: false));

                Assert.True(lane.HasCopyBox);
                Assert.True(lane.IsAskingCopyBoxDrop);
                Assert.Equal(0UL, (ulong)Box(lane).GetType().GetField("Start")!.GetValue(Box(lane))!);   // where the group was copied from
            });
        }

        [Fact]
        public void Cancel_after_Ctrl_V_writes_nothing_and_keeps_the_box()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var lane = Lane(c);
                CopyBarOne(lane, c);
                Put(Box(lane), "Start", 3 * W);
                var before = Notes(c);
                lane.PasteCopyByKey(pointerOverLanes: false);

                Call(lane, "DeclineCopyBoxDrop");

                Assert.False(lane.IsAskingCopyBoxDrop);
                Assert.True(lane.HasCopyBox);
                Assert.Equal(before, Notes(c));
                Assert.False(UndoRedoManager.Instance.CanUndo);
            });
        }

        [Fact]
        public void A_later_copy_is_the_one_pasted_when_no_lane_is_under_the_pointer()
        {
            OnUiThread(() =>
            {
                var c = Piece();
                var first = Lane(c);
                var second = Lane(c);
                CopyBarOne(first, c);
                CopyBarOne(second, c);
                Assert.True(second.CopyStamp > first.CopyStamp);
            });
        }

        [Fact]
        public void Typing_a_list_and_a_dialog_keep_the_keys()
        {
            OnUiThread(() =>
            {
                Assert.True(RollCopyKeys.KeepsTheKey(new TextBox(), modal: false));
                Assert.True(RollCopyKeys.KeepsTheKey(new PasswordBox(), modal: false));
                Assert.True(RollCopyKeys.KeepsTheKey(new ComboBox { IsEditable = true }, modal: false));
                var list = new ListBox();
                var row = new ListBoxItem();
                list.Items.Add(row);
                Assert.True(RollCopyKeys.KeepsTheKey(row, modal: false));
                Assert.True(RollCopyKeys.KeepsTheKey(new Button(), modal: true));

                Assert.False(RollCopyKeys.KeepsTheKey(new Button(), modal: false));
                Assert.False(RollCopyKeys.KeepsTheKey(null, modal: false));
                Assert.False(RollCopyKeys.KeepsTheKey(Lane(Piece()), modal: false));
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

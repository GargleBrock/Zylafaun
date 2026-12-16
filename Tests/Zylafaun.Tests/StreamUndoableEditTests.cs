using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Undo for the stream (D390, 2026-10-21): one step per edit, over the events AND the
    /// bars, since a lengthening adds a bar at the end and a shortening drops one. The
    /// suite runs serially (AssemblyTestConfig), so the one shared history is safe to use.
    /// </summary>
    public class StreamUndoableEditTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static List<Measure> Bars(int count)
        {
            var list = new List<Measure>();
            for (int i = 0; i < count; i++)
            {
                var m = new Measure(i + 1, 1) { StartTime = (ulong)i * W, Duration = W };
                m.SetChannelBar(0, new ChannelBar_Voice(0, i + 1));
                list.Add(m);
            }
            return list;
        }

        private static List<ZyNote> Quarters(List<Measure> bars)
        {
            var notes = new List<ZyNote>();
            for (int i = 0; i < bars.Count * 4; i++)
            {
                ulong abs = (ulong)i * Q;
                var m = bars.First(x => abs >= x.StartTime && abs < x.EndTime);
                var n = new ZyNote(abs - m.StartTime, Q, 60 + i, 80, 0, EventSourceKind.User);
                m.GetChannelBar(0)!.AddEventDirect(n);
                notes.Add(n);
            }
            return notes;
        }

        // The material alone: the padding that keeps the bars full is not counted.
        private static List<ChannelEvent> Stream(List<Measure> bars) =>
            bars.SelectMany(m => m.GetChannelBar(0)!.Events).Where(e => !StreamPush.IsArtifact(e)).OrderBy(e => e.AbsoluteStartTime).ToList();

        [Fact]
        public void Undo_PutsTheBarsBack_AndRedo_BringsTheTailAgain()
        {
            EditHistory.Reset();
            try
            {
                var bars = Bars(3);
                var notes = Quarters(bars);
                var document = new object();
                int restores = 0;

                var edit = StreamUndoableEdit.Begin("Change note length", document, bars, new[] { 0 }, () => restores++);
                Assert.NotNull(edit);
                StreamPush.SetNoteLength(bars, notes[3], 2 * Q, LengthenMode.PushAll);
                edit!.Commit();

                Assert.True(UndoRedoManager.Instance.CanUndo);
                Assert.Equal(4, bars.Count);

                UndoRedoManager.Instance.Undo();

                Assert.Equal(1, restores);
                Assert.Equal(3, bars.Count);
                var stream = Stream(bars);
                Assert.Equal(12, stream.Count);
                Assert.All(stream, e => Assert.Equal(Q, e.MetricChronons));
                Assert.Equal(3 * Q, stream[3].AbsoluteStartTime);
                Assert.Equal(TieFlags.None, ((ZyNote)stream[3]).Tie);
                Assert.Equal(11 * Q, stream[11].AbsoluteStartTime);

                UndoRedoManager.Instance.Redo();

                Assert.Equal(2, restores);
                Assert.Equal(4, bars.Count);
                stream = Stream(bars);
                Assert.Equal(13, stream.Count);
                Assert.Equal(TieFlags.Right, ((ZyNote)stream[3]).Tie);
                Assert.Equal(TieFlags.Left, ((ZyNote)stream[4]).Tie);
                Assert.Equal(12 * Q, stream[12].AbsoluteStartTime);
                Assert.Equal(4, stream[12].MeasureNumber);
            }
            finally
            {
                EditHistory.Reset();
            }
        }

        // D423 second amendment: the Motivic Row Studio's rhythm staff records on the tab's
        // own history; until then its first edit emptied the piano roll's history.
        [Fact]
        public void AnEditOnASurfacesOwnHistory_LeavesTheSharedHistoryAlone()
        {
            EditHistory.Reset();
            try
            {
                // The shared history holds an edit made against a composition.
                var composition = new object();
                var rollBars = Bars(1);
                var rollNotes = Quarters(rollBars);
                var rollEdit = StreamUndoableEdit.Begin("Change note length", composition, rollBars, new[] { 0 }, () => { });
                StreamPush.SetNoteLength(rollBars, rollNotes[0], 2 * Q, LengthenMode.PushAll);
                rollEdit!.Commit();
                Assert.True(UndoRedoManager.Instance.CanUndo);

                // An edit against other bars, on a surface's own history.
                var own = new UndoRedoManager();
                var bars = Bars(2);
                var notes = Quarters(bars);
                var edit = StreamUndoableEdit.Begin("Change note length", bars, bars, new[] { 0 }, () => { }, own);
                StreamPush.SetNoteLength(bars, notes[3], 2 * Q, LengthenMode.PushAll);
                edit!.Commit();

                Assert.True(UndoRedoManager.Instance.CanUndo);
                Assert.True(own.CanUndo);

                own.Undo();
                Assert.Equal(2, bars.Count);
                Assert.All(Stream(bars), e => Assert.Equal(Q, e.MetricChronons));
                Assert.True(UndoRedoManager.Instance.CanUndo);
            }
            finally
            {
                EditHistory.Reset();
            }
        }

        [Fact]
        public void AnEditThatChangedNothing_LeavesNoEntry()
        {
            EditHistory.Reset();
            try
            {
                var bars = Bars(1);
                var notes = Quarters(bars);
                var edit = StreamUndoableEdit.Begin("Change note length", new object(), bars, new[] { 0 }, () => { });
                StreamPush.SetNoteLength(bars, notes[1], Q, LengthenMode.PushAll);
                edit!.Commit();
                Assert.False(UndoRedoManager.Instance.CanUndo);
            }
            finally
            {
                EditHistory.Reset();
            }
        }

        [Fact]
        public void Undo_OfAPlacedRest_RemovesIt_AndTheBarItOpened()
        {
            EditHistory.Reset();
            try
            {
                var bars = Bars(1);
                var notes = Quarters(bars);
                var edit = StreamUndoableEdit.Begin("Place rest", new object(), bars, new[] { 0 }, () => { });
                StreamPush.PlaceRest(bars, 0, Q, Q, LengthenMode.PushAll);
                edit!.Commit();
                Assert.Equal(2, bars.Count);

                UndoRedoManager.Instance.Undo();

                Assert.Equal(1, bars.Count);
                var stream = Stream(bars);
                Assert.Equal(4, stream.Count);
                Assert.DoesNotContain(stream, e => e is ZyRest);
                Assert.Equal(Q, stream[1].AbsoluteStartTime);
            }
            finally
            {
                EditHistory.Reset();
            }
        }
    }
}

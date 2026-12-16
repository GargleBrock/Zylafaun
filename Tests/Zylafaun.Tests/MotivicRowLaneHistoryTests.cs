using System.Collections.Generic;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;

namespace Zylafaun.Tests
{
    /// <summary>The Motivic Row Studio's undo history (D423 and its second amendment).</summary>
    public class MotivicRowLaneHistoryTests
    {
        private static MotivicRowLaneState LaneWith(int spans, int selected = -1, string set = "")
        {
            var division = new MotivicRowDivision { SelectedSpanIndex = selected, NextSpanLetter = spans };
            for (int i = 0; i < spans; i++)
                division.Spans.Add(new MotivicRowSpanSequence { Letter = MotivicSpanRules.LetterFor(i) });
            return new MotivicRowLaneState { Division = division, SelectedComposition = set };
        }

        private static (UndoRedoManager Stack, MotivicRowLaneHistory History, List<MotivicRowLaneState> Applied) NewHistory()
        {
            var stack = new UndoRedoManager();
            var applied = new List<MotivicRowLaneState>();
            return (stack, new MotivicRowLaneHistory(stack, applied.Add), applied);
        }

        [Fact]
        public void AChangeIsAStepAndUndoPutsBackTheStateBeforeIt()
        {
            var (stack, history, applied) = NewHistory();
            history.Rebase(LaneWith(1));

            Assert.True(history.Record(LaneWith(2), "S 2 · B defined"));
            stack.Undo();
            Assert.Single(applied[^1].Division.Spans);
            Assert.False(stack.CanUndo);

            stack.Redo();
            Assert.Equal(2, applied[^1].Division.Spans.Count);
        }

        [Fact]
        public void SelectingIsNoStep()
        {
            var (stack, history, applied) = NewHistory();
            history.Rebase(LaneWith(2, selected: -1));

            Assert.False(history.Record(LaneWith(2, selected: 1, set: "4, 5, 3"), "selection"));
            Assert.False(stack.CanUndo);

            // The step after it starts from the selection as it then stood.
            Assert.True(history.Record(LaneWith(3, selected: 1, set: "4, 5, 3"), "S 3 · C defined"));
            stack.Undo();
            Assert.Equal(1, applied[^1].Division.SelectedSpanIndex);
        }

        [Fact]
        public void TheFirstStateRecordedWithNothingStandingIsNoStep()
        {
            var (stack, history, _) = NewHistory();
            Assert.False(history.Record(LaneWith(1), "first"));
            Assert.False(stack.CanUndo);
        }

        [Fact]
        public void AStateHandedBackSharesNothingWithTheOneRecorded()
        {
            var (stack, history, applied) = NewHistory();
            var before = LaneWith(1);
            history.Rebase(before);
            history.Record(LaneWith(2), "two");
            before.Division.Spans.Clear();

            stack.Undo();
            Assert.Single(applied[^1].Division.Spans);
        }

        // D423 second amendment: a gesture that also exchanges the rhythm staff's bars is
        // one step, and a lane step and the staff's own edits share one order.
        [Fact]
        public void AStepCarriesTheRhythmStaffsExchangeAndSharesOneOrderWithTheStaffsEdits()
        {
            var (stack, history, applied) = NewHistory();
            history.Rebase(LaneWith(1));
            var rhythm = new List<string>();

            // Give it a rhythm: the lane does not change, the bars do.
            Assert.True(history.Record(LaneWith(1), "written out",
                alsoUndo: () => rhythm.Add("bars before"), alsoRedo: () => rhythm.Add("bars after")));
            // An edit on the staff, recorded by the staff onto the same history.
            stack.Push("note lengthened", undo: () => rhythm.Add("note back"), redo: () => rhythm.Add("note again"));

            stack.Undo();
            stack.Undo();
            Assert.Equal(new[] { "note back", "bars before" }, rhythm);
            Assert.Empty(applied);
        }
    }
}

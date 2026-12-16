using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Services;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D378 (his report 2026-10-18, "Undo does not work in the function lanes"): the
    /// curve snapshot the function lanes record, its restore after every kind of edit,
    /// and the round trip through the shared <see cref="UndoRedoManager"/>. Pure model
    /// work — no WPF, no lane.
    /// </summary>
    public class CurveUndoableEditTests
    {
        private static StartPositionEx At(int measure, int beat = 1) => StartPositionEx.Create(measure, beat);

        /// <summary>Three control points over measures 1 to 5, a peak in measure 3.</summary>
        private static PiecewiseCurve NewCurve() => new PiecewiseCurve(
            new MeasureSpanEx(At(1), At(5)),
            new[] { new MeteredAnchor(At(1), 0.5), new MeteredAnchor(At(3), 0.8), new MeteredAnchor(At(5), 0.5) });

        [Fact]
        public void Snapshot_RestoresPointsSpansAndTangentsAfterEveryKindOfEdit()
        {
            var curve = NewCurve();
            curve.SetAnchor(1, curve.Anchors[1] with { In = new Tangent(1, 0.1), Out = new Tangent(1, -0.1) });
            curve.SetSegmentKindAfterAnchor(0, CurveSegmentKind.Linear, new LinearParams());
            var before = CurveSnapshot.Capture(curve);

            curve.SetAnchor(1, new MeteredAnchor(At(2), 0.2));                                   // a point moved
            curve.InsertAnchor(At(4), 0.9);                                                      // a point added
            curve.SetSegmentKindAfterAnchor(1, CurveSegmentKind.CubicBezier, new CubicBezierParams()); // a span's kind
            curve.RemoveAnchorAt(1);                                                             // a point removed
            Assert.NotEqual(before.Reading, CurveSnapshot.Capture(curve).Reading);

            before.RestoreInto(curve);

            Assert.Equal(before.Reading, CurveSnapshot.Capture(curve).Reading);
            Assert.Equal(3, curve.Anchors.Count);
            Assert.Equal(At(3), curve.Anchors[1].Position);
            Assert.Equal(0.8, curve.Anchors[1].Y);
            Assert.Equal(new Tangent(1, 0.1), curve.Anchors[1].In);
            Assert.Equal(CurveSegmentKind.Linear, curve.Segments[0].Kind);
            Assert.Equal(CurveSegmentKind.CubicBezier, curve.Segments[1].Kind);
        }

        [Fact]
        public void Edit_RecordsAChangeAndUndoesAndRedoesIt()
        {
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();
            var document = new object();
            var curve = NewCurve();
            string before = CurveSnapshot.Capture(curve).Reading;
            int restores = 0;

            var edit = CurveUndoableEdit.Begin("Move a control point", document, curve, () => restores++);
            Assert.NotNull(edit);
            curve.SetAnchor(1, new MeteredAnchor(At(2), 0.1));
            string after = CurveSnapshot.Capture(curve).Reading;
            edit!.Commit();

            Assert.True(UndoRedoManager.Instance.CanUndo);
            UndoRedoManager.Instance.Undo();
            Assert.Equal(before, CurveSnapshot.Capture(curve).Reading);
            Assert.Equal(1, restores);

            UndoRedoManager.Instance.Redo();
            Assert.Equal(after, CurveSnapshot.Capture(curve).Reading);
            Assert.Equal(2, restores);
        }

        [Fact]
        public void Edit_ThatChangesNothingRecordsNothing()
        {
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();
            var curve = NewCurve();

            var edit = CurveUndoableEdit.Begin("Move a control point", new object(), curve, () => { });
            edit!.Commit();

            Assert.False(UndoRedoManager.Instance.CanUndo);
        }
    }
}

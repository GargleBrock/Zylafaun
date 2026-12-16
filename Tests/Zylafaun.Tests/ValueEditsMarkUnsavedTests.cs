using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Services;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-11-17: after moving tempo points "the system is not detecting that the
    /// file had been changed ... so the save button remains grayed out". A value changed in
    /// place — a line's control point, a line's range scale, a note's velocity, a voice's
    /// velocity range scale — passes through none of the composition's own methods; the undo
    /// record of the change now tells the composition, when it is recorded and when it is
    /// undone or redone. Pure model work — no WPF.
    /// </summary>
    public class ValueEditsMarkUnsavedTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private static StartPositionEx At(int measure, int beat = 1) => StartPositionEx.Create(measure, beat);

        private static Composition SavedComposition()
        {
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            c.MarkSaved();
            return c;
        }

        [Fact]
        public void A_moved_control_point_and_its_undo_leave_the_composition_unsaved()
        {
            var c = SavedComposition();
            var curve = new PiecewiseCurve(new MeasureSpanEx(At(1), At(5)),
                new[] { new MeteredAnchor(At(1), 0.5), new MeteredAnchor(At(5), 0.5) });
            c.SetFunctionCurve(0, Composition.TempoCurveName, curve);
            c.MarkSaved();

            var edit = CurveUndoableEdit.Begin("Move a control point", c, curve, () => { });
            curve.SetAnchor(0, new MeteredAnchor(At(1), 0.9));
            Assert.False(c.HasUnsavedChanges, "the bare write is not seen: the record must tell the composition");
            edit!.Commit();
            Assert.True(c.HasUnsavedChanges);

            c.MarkSaved();
            UndoRedoManager.Instance.Undo();
            Assert.True(c.HasUnsavedChanges, "after a save, an undo makes the piece differ from its file");

            c.MarkSaved();
            UndoRedoManager.Instance.Redo();
            Assert.True(c.HasUnsavedChanges);
        }

        [Fact]
        public void A_range_scale_change_leaves_the_composition_unsaved()
        {
            var c = SavedComposition();
            var curve = new PiecewiseCurve(new MeasureSpanEx(At(1), At(5)),
                new[] { new MeteredAnchor(At(1), 0.3), new MeteredAnchor(At(5), 0.7) });
            c.SetFunctionCurve(0, Composition.TempoCurveName, curve);
            c.MarkSaved();

            var edit = CurveUndoableEdit.Begin("Change the lane's range scale", c, curve, () => { });
            curve.RangeScale = -0.5;
            edit!.Commit();
            Assert.True(c.HasUnsavedChanges);
        }

        [Fact]
        public void An_unchanged_curve_leaves_a_saved_composition_saved()
        {
            var c = SavedComposition();
            var curve = new PiecewiseCurve(new MeasureSpanEx(At(1), At(5)),
                new[] { new MeteredAnchor(At(1), 0.5), new MeteredAnchor(At(5), 0.5) });
            c.SetFunctionCurve(0, Composition.TempoCurveName, curve);
            c.MarkSaved();

            CurveUndoableEdit.Begin("Open and close the slider", c, curve, () => { })!.Commit();
            Assert.False(c.HasUnsavedChanges);
        }

        [Fact]
        public void A_changed_velocity_and_a_voice_velocity_change_leave_the_composition_unsaved()
        {
            var c = SavedComposition();
            var note = NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, 0, 60, new MetricLength(4), 100, 1)!;
            c.MarkSaved();

            var one = NoteValueUndoableEdit.Begin("Change a velocity", c, note, () => { });
            ((ZyNote)note).Velocity = 64;
            one!.Commit();
            Assert.True(c.HasUnsavedChanges);

            c.MarkSaved();
            var notes = new ChannelEvent[] { note };
            var voice = VoiceVelocityUndoableEdit.Begin("Change a voice's velocity range scale", c, notes, c.ChannelMetadata[1], () => { });
            VelocityRangeScale.Set(c.ChannelMetadata[1], notes, -1.0);
            voice!.Commit();
            Assert.True(c.HasUnsavedChanges);
        }
    }
}

using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D378 first amendment (his report 2026-10-18, undo "does not work at all in the
    /// velocity lane"): the record of one note's own values — velocity, aftertouch
    /// points and span kinds, the altered-by-user mark — restored into the same note
    /// object, and its round trip through the shared <see cref="UndoRedoManager"/>.
    /// Pure model work — no WPF, no lane.
    /// </summary>
    public class NoteValueUndoableEditTests
    {
        /// <summary>A quarter note at middle C, velocity 64, with two aftertouch points.</summary>
        private static ZyNote NewNote()
        {
            var note = new ZyNote(0UL, 480UL, 60, 64, 0);
            note.InsertAftertouchAnchor(100, 70);
            note.InsertAftertouchAnchor(300, 90);
            note.SetAftertouchSegmentKind(1, AftertouchSegmentKind.Curve);
            return note;
        }

        [Fact]
        public void Snapshot_RestoresVelocityAftertouchAndTheMarkIntoTheSameNote()
        {
            var note = NewNote();
            var before = NoteValueSnapshot.Capture(note);

            note.Velocity = 100;
            note.SetAftertouchAnchor(0, 150, 20);
            note.RemoveAftertouchAnchorAt(1);
            note.InsertAftertouchAnchor(400, 110);
            note.AlteredByUser = true;
            Assert.NotEqual(before.Reading, NoteValueSnapshot.Capture(note).Reading);

            before.RestoreInto(note);

            Assert.Equal(before.Reading, NoteValueSnapshot.Capture(note).Reading);
            Assert.Equal(64, note.Velocity);
            Assert.False(note.AlteredByUser);
            Assert.Equal(2, note.AftertouchAnchors.Count);
            Assert.Equal(new NoteAftertouchAnchor(100, 70), note.AftertouchAnchors[0]);
            Assert.Equal(new NoteAftertouchAnchor(300, 90), note.AftertouchAnchors[1]);
            Assert.Equal(AftertouchSegmentKind.Curve, note.GetAftertouchSegmentKinds()[1]);
        }

        [Fact]
        public void Edit_RecordsAChangeAndUndoesAndRedoesIt()
        {
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();
            var document = new object();
            var note = NewNote();
            string before = NoteValueSnapshot.Capture(note).Reading;
            int restores = 0;

            var edit = NoteValueUndoableEdit.Begin("Change a note's velocity", document, note, () => restores++);
            Assert.NotNull(edit);
            note.Velocity = 30;
            note.AlteredByUser = true;
            string after = NoteValueSnapshot.Capture(note).Reading;
            edit!.Commit();

            Assert.True(UndoRedoManager.Instance.CanUndo);
            UndoRedoManager.Instance.Undo();
            Assert.Equal(before, NoteValueSnapshot.Capture(note).Reading);
            Assert.Equal(64, note.Velocity);
            Assert.Equal(1, restores);

            UndoRedoManager.Instance.Redo();
            Assert.Equal(after, NoteValueSnapshot.Capture(note).Reading);
            Assert.Equal(30, note.Velocity);
            Assert.Equal(2, restores);
        }

        [Fact]
        public void Edit_ThatChangesNothingRecordsNothing_AndARestIsRefused()
        {
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();
            var note = NewNote();

            var edit = NoteValueUndoableEdit.Begin("Change a note's velocity", new object(), note, () => { });
            edit!.Commit();
            Assert.False(UndoRedoManager.Instance.CanUndo);

            Assert.Null(NoteValueUndoableEdit.Begin("Change a note's velocity", new object(), new ZyRest(0UL, 480UL, 0), () => { }));
        }
    }
}

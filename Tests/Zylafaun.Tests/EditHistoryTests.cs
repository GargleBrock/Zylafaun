using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The ISS-147 undo machinery: capturing a set of channels, restoring them,
    /// telling a gesture that changed something from one that did not, and the
    /// round trip through <see cref="UndoRedoManager"/>. Pure model work — no
    /// WPF, no lane.
    /// </summary>
    public class EditHistoryTests
    {
        /// <summary>A composition of four measures with two surface channels.</summary>
        private static Composition NewComposition() =>
            new(surfaceChannelCount: 2, initialMeasureCount: 4);

        /// <summary>
        /// A surface channel that has bars — deep-structure channels are not
        /// initialized eagerly, so their bars stay null until something needs them.
        /// </summary>
        private static int Ch(Composition composition) =>
            composition.Measures[0].ChannelBars
                .Select((bar, index) => (bar, index))
                .First(x => x.bar != null).index;

        private static int[] Channels(Composition composition) => new[] { Ch(composition) };

        private static ZyNote AddNote(Composition composition, int measureIndex, ulong offset, int midi, ulong dur = 480)
        {
            var measure = composition.Measures[measureIndex];
            var bar = measure.GetChannelBar(Ch(composition));
            Assert.NotNull(bar);
            var note = new ZyNote
            {
                MidiNoteNum = midi,
                Channel = Ch(composition),
                StartTime = offset,
                AbsoluteStartTime = measure.StartTime + offset,
                MetricChronons = dur,
                MeasureNumber = measure.MeasureNumber
            };
            bar!.AddEventDirect(note);
            return note;
        }

        private static List<ZyNote> NotesOn(Composition composition) =>
            composition.Measures
                .Select(m => m.GetChannelBar(Ch(composition)))
                .Where(b => b != null)
                .SelectMany(b => b!.Events.OfType<ZyNote>())
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();

        // ── Capture and restore ──────────────────────────────────────────────

        [Fact]
        public void Restore_BringsBackADeletedEvent()
        {
            var composition = NewComposition();
            var note = AddNote(composition, 0, 0, 60);
            var before = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition));

            composition.Measures[0].GetChannelBar(Ch(composition))!.RemoveEvent(note);
            Assert.Empty(NotesOn(composition));

            before.RestoreInto(composition.Measures);

            var restored = Assert.Single(NotesOn(composition));
            Assert.Equal(60, restored.MidiNoteNum);
            // The event keeps its durable identity even though the object is new.
            Assert.Equal(note.EventId, restored.EventId);
            Assert.NotSame(note, restored);
        }

        [Fact]
        public void Restore_RemovesAnAddedEvent()
        {
            var composition = NewComposition();
            AddNote(composition, 0, 0, 60);
            var before = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition));

            AddNote(composition, 1, 0, 67);
            Assert.Equal(2, NotesOn(composition).Count);

            before.RestoreInto(composition.Measures);
            Assert.Single(NotesOn(composition));
        }

        [Fact]
        public void Restore_PutsBackPitchDurationAndSpelling()
        {
            var composition = NewComposition();
            var note = AddNote(composition, 0, 0, 60);
            note.Accidental = Accidental.Natural;
            var before = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition));

            note.MidiNoteNum = 66;
            note.MetricChronons = 960;
            note.Accidental = Accidental.Sharp;
            note.IsSpellingManual = true;

            before.RestoreInto(composition.Measures);

            var restored = Assert.Single(NotesOn(composition));
            Assert.Equal(60, restored.MidiNoteNum);
            Assert.Equal(480UL, restored.MetricChronons);
            Assert.Equal(Accidental.Natural, restored.Accidental);
            Assert.False(restored.IsSpellingManual);
        }

        [Fact]
        public void Restore_PutsBackTheAlteredByUserMark()
        {
            // D141's mark travels through the clone; without that, an undo would
            // silently clear it.
            var composition = NewComposition();
            var note = AddNote(composition, 0, 0, 60);
            note.AlteredByUser = true;
            var before = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition));

            note.AlteredByUser = false;
            before.RestoreInto(composition.Measures);

            Assert.True(Assert.Single(NotesOn(composition)).AlteredByUser);
        }

        [Fact]
        public void Restore_IsRepeatable()
        {
            // One snapshot serves undo, redo, and undo again.
            var composition = NewComposition();
            AddNote(composition, 0, 0, 60);
            var before = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition));

            for (int i = 0; i < 3; i++)
            {
                composition.Measures[0].GetChannelBar(Ch(composition))!.ClearEvents();
                before.RestoreInto(composition.Measures);
                Assert.Single(NotesOn(composition));
            }
        }

        [Fact]
        public void Restore_AnnouncesEachBarOnceHoweverManyEventsItHolds()
        {
            // His report 2026-08-11: an undo took about a third of a second. The
            // cause was one change announcement PER EVENT — the Velocity /
            // Aftertouch lane answers every announcement by re-subscribing across
            // every measure and channel and redrawing itself, so a bar of a
            // hundred notes drove a hundred full passes. The restore now defers,
            // and this test fails if that deferral is ever lost.
            var composition = NewComposition();
            for (ulong i = 0; i < 40; i++)
                AddNote(composition, 0, i * 60, 60 + (int)(i % 12), 60);

            var snapshot = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition));

            int announcements = 0;
            foreach (var measure in composition.Measures)
            {
                var bar = measure.GetChannelBar(Ch(composition));
                if (bar != null) bar.EventsChanged += (_, _) => announcements++;
            }

            snapshot.RestoreInto(composition.Measures);

            // One per bar that holds anything — NOT one per event.
            Assert.True(announcements <= composition.Measures.Count,
                $"the restore announced {announcements} changes for 40 events; it should announce at most one per bar");
            Assert.Equal(40, NotesOn(composition).Count);
        }

        [Fact]
        public void Reading_TellsChangedFromUnchanged()
        {
            var composition = NewComposition();
            var note = AddNote(composition, 0, 0, 60);
            string before = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition)).Reading();

            // Touching nothing reads the same.
            Assert.Equal(before, ChannelEditSnapshot.Capture(composition.Measures, Channels(composition)).Reading());

            note.MidiNoteNum = 61;
            Assert.NotEqual(before, ChannelEditSnapshot.Capture(composition.Measures, Channels(composition)).Reading());
        }

        // ── The recorded gesture ─────────────────────────────────────────────

        /// <summary>A chord of the given pitches on the surface channel, in the bar given.</summary>
        private static ZyChord AddChord(Composition composition, int measureIndex, ulong offset, params int[] midis)
        {
            var measure = composition.Measures[measureIndex];
            var bar = measure.GetChannelBar(Ch(composition));
            Assert.NotNull(bar);
            var chord = new ZyChord
            {
                Channel = Ch(composition),
                StartTime = offset,
                AbsoluteStartTime = measure.StartTime + offset,
                MetricChronons = 480,
                MeasureNumber = measure.MeasureNumber,
                RootMidiNoteNum = midis[0],
                Inversion = 0
            };
            foreach (int midi in midis)
                chord.AddNote(new ZyNote { MidiNoteNum = midi, Velocity = 80, Channel = Ch(composition), MetricChronons = 480 });
            bar!.AddEventDirect(chord);
            return chord;
        }

        private static ZyChord ChordOn(Composition composition) =>
            composition.Measures
                .Select(m => m.GetChannelBar(Ch(composition)))
                .Where(b => b != null)
                .SelectMany(b => b!.Events.OfType<ZyChord>())
                .Single();

        // His report 2026-10-10: Ctrl+Z did nothing for a change to a chord. The
        // reading knew a chord only by its timing, so a tone's pitch change, a
        // doubling or a tone's deletion read as "nothing changed" and was never
        // pushed. A chord's tones are part of its reading now.
        [Fact]
        public void Reading_SeesAChordsTonesChange()
        {
            var composition = NewComposition();
            var chord = AddChord(composition, 0, 0, 60, 64, 67);
            string before = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition)).Reading();

            chord.Notes[1].MidiNoteNum = 63;
            string afterPitch = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition)).Reading();
            Assert.NotEqual(before, afterPitch);

            chord.AddNote(new ZyNote { MidiNoteNum = 72, Velocity = 80, Channel = chord.Channel, MetricChronons = 480 });
            string afterDoubling = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition)).Reading();
            Assert.NotEqual(afterPitch, afterDoubling);

            chord.RemoveNote(chord.Notes[0]);
            string afterDelete = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition)).Reading();
            Assert.NotEqual(afterDoubling, afterDelete);
        }

        [Fact]
        public void Restore_PutsBackAChordsTones()
        {
            var composition = NewComposition();
            var chord = AddChord(composition, 0, 0, 60, 64, 67);
            var snapshot = ChannelEditSnapshot.Capture(composition.Measures, Channels(composition));

            chord.Notes[1].MidiNoteNum = 63;
            chord.RemoveNote(chord.Notes[2]);
            snapshot.RestoreInto(composition.Measures);

            var restored = ChordOn(composition);
            Assert.Equal(new[] { 60, 64, 67 }, restored.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p));
            Assert.Equal(chord.EventId, restored.EventId);
        }

        [Fact]
        public void UndoThenRedo_WalksAChordToneChangeBackAndForward()
        {
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();
            var composition = NewComposition();
            var chord = AddChord(composition, 0, 0, 60, 64, 67);

            var edit = UndoableEdit.Begin("Change chord tone pitch", composition, composition.Measures, Channels(composition), () => { });
            Assert.NotNull(edit);
            chord.Notes[1].MidiNoteNum = 63;
            edit!.Commit();
            Assert.True(UndoRedoManager.Instance.CanUndo);

            UndoRedoManager.Instance.Undo();
            Assert.Equal(new[] { 60, 64, 67 }, ChordOn(composition).Notes.Select(n => n.MidiNoteNum).OrderBy(p => p));

            UndoRedoManager.Instance.Redo();
            Assert.Equal(new[] { 60, 63, 67 }, ChordOn(composition).Notes.Select(n => n.MidiNoteNum).OrderBy(p => p));
        }

        [Fact]
        public void Commit_PushesNothingWhenTheGestureChangedNothing()
        {
            var composition = NewComposition();
            AddNote(composition, 0, 0, 60);
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();

            var edit = UndoableEdit.Begin("Nothing", composition, composition.Measures, Channels(composition), () => { });
            Assert.NotNull(edit);
            edit!.Commit();

            Assert.False(UndoRedoManager.Instance.CanUndo);
        }

        [Fact]
        public void UndoThenRedo_WalksTheGestureBackAndForward()
        {
            var composition = NewComposition();
            AddNote(composition, 0, 0, 60);
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();

            int restoreCount = 0;
            var edit = UndoableEdit.Begin("Create note", composition, composition.Measures,
                Channels(composition), () => restoreCount++);
            AddNote(composition, 1, 0, 67);
            edit!.Commit();

            Assert.True(UndoRedoManager.Instance.CanUndo);
            Assert.Equal(2, NotesOn(composition).Count);

            UndoRedoManager.Instance.Undo();
            Assert.Single(NotesOn(composition));
            Assert.Equal(1, restoreCount);

            UndoRedoManager.Instance.Redo();
            Assert.Equal(2, NotesOn(composition).Count);
            Assert.Equal(2, restoreCount);

            UndoRedoManager.Instance.Undo();
            Assert.Single(NotesOn(composition));
        }

        [Fact]
        public void Abandon_RecordsNothing()
        {
            var composition = NewComposition();
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();

            var edit = UndoableEdit.Begin("Dropped", composition, composition.Measures, Channels(composition), () => { });
            AddNote(composition, 0, 0, 60);
            edit!.Abandon();
            edit.Commit(); // after Abandon, does nothing

            Assert.False(UndoRedoManager.Instance.CanUndo);
        }

        [Fact]
        public void OpeningOtherMaterial_EmptiesTheHistory()
        {
            var first = NewComposition();
            UndoRedoManager.Instance.Clear();
            EditHistory.Reset();

            var edit = UndoableEdit.Begin("Create note", first, first.Measures, Channels(first), () => { });
            AddNote(first, 0, 0, 60);
            edit!.Commit();
            Assert.True(UndoRedoManager.Instance.CanUndo);

            // A different composition: the recorded edit would restore into
            // measures nothing is showing, so it goes.
            var second = NewComposition();
            UndoableEdit.Begin("Create note", second, second.Measures, Channels(second), () => { });

            Assert.False(UndoRedoManager.Instance.CanUndo);
        }

        [Fact]
        public void Begin_ReturnsNullWithNothingToRecordAgainst()
        {
            var composition = NewComposition();
            Assert.Null(UndoableEdit.Begin("x", null, composition.Measures, Channels(composition), () => { }));
            Assert.Null(UndoableEdit.Begin("x", composition, null, Channels(composition), () => { }));
            Assert.Null(UndoableEdit.Begin("x", composition, composition.Measures, new int[0], () => { }));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D452 (his order 2026-11-06): "when I group-select notes and then open the Properties
    /// dialog, I should be able to change all the selected events from notes to rests or
    /// artifacts. Changing rests or artifacts to notes only works if there's a previous note
    /// in that channel, in which case the rests or artifacts are transformed to notes with
    /// the pitches of their previous note."
    ///
    /// Each piece is two bars of 4/4 on one voice. Most of the work is in bar 2, so that a
    /// replacement put at the wrong time inside its bar shows.
    /// </summary>
    public class EventKindChangeTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private static Composition Piece(params (ulong At, int Pitch)[] quarters)
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            foreach (var (at, pitch) in quarters)
                NotePlacement.PlaceNote(composition.Measures.ToList(), composition.ChannelCount, at, pitch,
                    new MetricLength(4), 90, Ch);
            return composition;
        }

        private static List<ChannelEvent> Events(Composition c)
            => c.Measures.SelectMany(m => m.GetChannelBar(Ch)!.Events).OrderBy(e => e.AbsoluteStartTime).ToList();

        private static ChannelEvent At(Composition c, ulong at) => Events(c).Single(e => e.AbsoluteStartTime == at);

        private static void Covered(Composition c)
        {
            string? fault = PianoRollLaneTilingTests.TilingFault(c);
            Assert.True(fault == null, fault);
        }

        [Fact]
        public void A_group_of_notes_becomes_rests_each_in_its_own_place()
        {
            var c = Piece((W, 60), (W + Q, 62), (W + 2 * Q, 64));
            var notes = Events(c).OfType<ZyNote>().ToList();
            Assert.Equal(3, notes.Count);

            var result = EventKindChange.Change(c.Measures.ToList(), notes, EventKind.Rest);

            Assert.Equal(3, result.Changed.Count);
            foreach (ulong at in new[] { W, W + Q, W + 2 * Q })
            {
                var rest = Assert.IsType<ZyRest>(At(c, at));
                Assert.Equal(Q, rest.MetricChronons);
                Assert.True(rest.AlteredByUser);
                Assert.Equal(2, rest.MeasureNumber);
            }
            Assert.Empty(Events(c).OfType<ZyNote>());
            Covered(c);
            Assert.Equal("3 notes changed to rests.", result.Describe(EventKind.Rest));
        }

        [Fact]
        public void A_group_of_notes_becomes_artifacts()
        {
            var c = Piece((W, 60), (W + Q, 62));
            var notes = Events(c).OfType<ZyNote>().ToList();

            EventKindChange.Change(c.Measures.ToList(), notes, EventKind.Artifact);

            Assert.IsType<ZyArtifact>(At(c, W));
            Assert.IsType<ZyArtifact>(At(c, W + Q));
            Assert.Empty(Events(c).OfType<ZyNote>());
            Covered(c);
        }

        [Fact]
        public void Rests_and_artifacts_become_notes_at_the_pitch_and_velocity_of_the_note_before_them()
        {
            // Bar 1: D4 at 0, then a rest made from the artifact at Q; bar 2: G4 at W, an artifact after it.
            var c = Piece((0, 62), (W, 67));
            var firstArtifact = At(c, Q);
            var restResult = EventKindChange.Change(c.Measures.ToList(), new[] { firstArtifact }, EventKind.Rest);
            var rest = Assert.IsType<ZyRest>(restResult.Changed.Single().New);
            var lateArtifact = Events(c).Single(e => e is ZyArtifact && e.AbsoluteStartTime > W);

            var result = EventKindChange.Change(c.Measures.ToList(), new[] { rest, lateArtifact }, EventKind.Note);

            Assert.Equal(2, result.Changed.Count);
            var fromRest = Assert.IsType<ZyNote>(At(c, Q));
            Assert.Equal(62, fromRest.MidiNoteNum);
            Assert.Equal(90, fromRest.Velocity);
            var fromArtifact = Assert.IsType<ZyNote>(At(c, W + Q));
            Assert.Equal(67, fromArtifact.MidiNoteNum);
            Assert.Equal(3 * Q, fromArtifact.MetricChronons);
            Assert.False(fromArtifact.TiedLeft);
            Covered(c);
        }

        /// <summary>D452 fourth amendment: with no note before it, the first note after it gives the pitch.</summary>
        [Fact]
        public void A_rest_with_no_note_before_it_takes_the_pitch_of_the_first_note_after_it()
        {
            var c = Piece((2 * Q, 65), (3 * Q, 67));
            var before = At(c, 0);      // what fills the bar before the first note

            var result = EventKindChange.Change(c.Measures.ToList(), new[] { before }, EventKind.Note);

            var made = Assert.IsType<ZyNote>(At(c, 0));
            Assert.Equal(65, made.MidiNoteNum);   // the first note after it, not the last
            Assert.Equal(90, made.Velocity);
            Assert.Equal(2 * Q, made.MetricChronons);
            Assert.Equal(1, result.FromNoteAfter);
            Assert.Equal("1 artifact changed to notes. 1 took the pitch of the note after it: no note before it on its channel.",
                result.Describe(EventKind.Note));
            Covered(c);
        }

        /// <summary>D452 fourth amendment: with no note on the channel at all, middle C.</summary>
        [Fact]
        public void A_rest_on_a_channel_with_no_note_becomes_middle_C()
        {
            var c = Piece();
            var whole = At(c, W);   // bar 2's one artifact

            var result = EventKindChange.Change(c.Measures.ToList(), new[] { whole }, EventKind.Note);

            var made = Assert.IsType<ZyNote>(At(c, W));
            Assert.Equal(60, made.MidiNoteNum);
            Assert.Equal(80, made.Velocity);
            Assert.Equal(1, result.AtMiddleC);
            Assert.Equal("1 artifact changed to notes. 1 took middle C: no note on its channel.",
                result.Describe(EventKind.Note));
            Covered(c);
        }

        [Fact]
        public void A_mixed_group_changed_to_notes_leaves_its_notes_alone()
        {
            var c = Piece((0, 60), (2 * Q, 64));
            var group = Events(c).Where(e => e.AbsoluteStartTime < W).ToList();   // note, artifact, note, artifact

            var result = EventKindChange.Change(c.Measures.ToList(), group, EventKind.Note);

            Assert.Equal(2, result.AlreadyOfKind);
            Assert.Equal(60, Assert.IsType<ZyNote>(At(c, Q)).MidiNoteNum);
            Assert.Equal(64, Assert.IsType<ZyNote>(At(c, 3 * Q)).MidiNoteNum);
            Covered(c);
        }

        [Fact]
        public void A_held_note_goes_whole_when_one_part_of_it_is_changed()
        {
            // C4 from the last quarter of bar 1, tied over the bar line into bar 2's first quarter.
            var c = Piece((3 * Q, 60), (W, 60));
            var front = (ZyNote)At(c, 3 * Q);
            var back = (ZyNote)At(c, W);
            front.TiedRight = true;
            back.TiedLeft = true;

            var result = EventKindChange.Change(c.Measures.ToList(), new ChannelEvent[] { back }, EventKind.Rest);

            Assert.Equal(2, result.Changed.Count);
            Assert.IsType<ZyRest>(At(c, 3 * Q));
            Assert.IsType<ZyRest>(At(c, W));
            Covered(c);
        }

        [Fact]
        public void A_chord_becomes_one_rest_of_its_span()
        {
            var c = Piece();
            var bar2 = c.Measures[1].GetChannelBar(Ch)!;
            var chord = new ZyChord { StartTime = Q, MetricChronons = 2 * Q };
            foreach (int p in new[] { 60, 64, 67 }) chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 80 });
            bar2.AddEvent(chord, c);
            Assert.Same(chord, At(c, W + Q));

            var result = EventKindChange.Change(c.Measures.ToList(), new ChannelEvent[] { chord }, EventKind.Rest);

            var rest = Assert.IsType<ZyRest>(At(c, W + Q));
            Assert.Equal(2 * Q, rest.MetricChronons);
            Assert.Empty(Events(c).OfType<ZyChord>());
            Assert.Equal("1 chord changed to rests.", result.Describe(EventKind.Rest));
            Covered(c);
        }

        [Fact]
        public void The_lane_changes_a_group_in_one_undo_step()
        {
            RunOnStaThread(() =>
            {
                var c = Piece((W, 60), (W + Q, 62), (W + 2 * Q, 64));
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                UndoRedoManager.Instance.Clear();
                var notes = Events(c).OfType<ZyNote>().Cast<ChannelEvent>().ToList();

                var result = lane.ChangeEventKinds(notes, EventKind.Rest);

                Assert.NotNull(result);
                Assert.Equal(3, result!.Changed.Count);
                Assert.Empty(Events(c).OfType<ZyNote>());
                Assert.True(UndoRedoManager.Instance.CanUndo);

                UndoRedoManager.Instance.Undo();
                Assert.Equal(new[] { 60, 62, 64 },
                    Events(c).OfType<ZyNote>().Select(n => n.MidiNoteNum).ToArray());
                Assert.False(UndoRedoManager.Instance.CanUndo);

                UndoRedoManager.Instance.Redo();
                Assert.Empty(Events(c).OfType<ZyNote>());
                // D497: the three quarter rests on beats 1 to 3 are one run, one dotted half rest.
                var merged = Assert.Single(Events(c).OfType<ZyRest>());
                Assert.Equal(W, merged.AbsoluteStartTime);
                Assert.Equal(3 * Q, merged.MetricChronons);
                Covered(c);
            });
        }

        [Fact]
        public void The_lane_records_nothing_when_nothing_can_change()
        {
            RunOnStaThread(() =>
            {
                var c = Piece((2 * Q, 65));
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                UndoRedoManager.Instance.Clear();

                var result = lane.ChangeEventKinds(new[] { At(c, 2 * Q) }, EventKind.Note);   // already a note

                Assert.Empty(result!.Changed);
                Assert.Equal(1, result.AlreadyOfKind);
                Assert.False(UndoRedoManager.Instance.CanUndo);
            });
        }

        /// <summary>
        /// The real window, never shown (so it stores no place in the settings): a group
        /// shows the Type list blank for mixed kinds, the counts, no pitch box, a grey
        /// Annotations tab; a kind picked asks for every member; one event asks for itself.
        /// </summary>
        [Fact]
        public void The_window_shows_a_group_and_asks_the_kind_of_every_member()
        {
            RunOnStaThread(() =>
            {
                var c = Piece((W, 60), (W + Q, 62));
                var group = Events(c).Where(e => e.AbsoluteStartTime >= W).ToList();   // note, note, artifact
                Assert.Equal(3, group.Count);
                int bar = group[0].MeasureNumber;

                c.RenameChannel(Ch, "Tenor");
                var dlg = new Zylafaun.Views.EventPropertiesDialog(group[0])
                {
                    ChannelNameOf = ch => c.GetChannelMetadata(ch)?.Name   // as the lane sets it (D553)
                };
                (IReadOnlyList<ChannelEvent> Events, EventKind Target)? asked = null;
                dlg.KindChangeRequested += (_, r) => asked = r;

                dlg.ShowGroup(group);
                var type = (System.Windows.Controls.ComboBox)dlg.FindName("TypeCombo");
                Assert.Null(type.SelectedItem);
                Assert.Null(dlg.CurrentEvent);
                Assert.Equal(3, dlg.CurrentGroup!.Count);
                Assert.Equal(System.Windows.Visibility.Collapsed,
                    ((System.Windows.Controls.TextBox)dlg.FindName("PitchBox")).Visibility);
                Assert.True(((System.Windows.Controls.TabItem)dlg.FindName("NoteAnnotationsTab")).IsEnabled);   // D138 second amendment
                string text = string.Join("|", ((System.Windows.Controls.TextBlock)dlg.FindName("ReadOnlyBlock"))
                    .Inlines.OfType<System.Windows.Documents.Run>().Select(r => r.Text));
                Assert.Equal($"Selected: 3 events|Notes: 2|Artifacts: 1|Channels: {Ch}, Tenor|Measure: {bar}", text);

                type.SelectedItem = "Rest";
                Assert.NotNull(asked);
                Assert.Equal(EventKind.Rest, asked!.Value.Target);
                Assert.Equal(3, asked.Value.Events.Count);

                asked = null;
                var artifact = group[2];
                dlg.UpdateEvent(artifact);
                Assert.Null(dlg.CurrentGroup);
                Assert.Equal("Artifact", type.SelectedItem);
                type.SelectedItem = "Note";
                Assert.Equal(EventKind.Note, asked!.Value.Target);
                Assert.Same(artifact, Assert.Single(asked.Value.Events));
            });
        }

        /// <summary>
        /// D452 first amendment: the window open on one note turns to the group when a group
        /// is selected. The window is put into the lane unshown, and the selection grown the
        /// way a Shift+click grows it.
        /// </summary>
        [Fact]
        public void An_open_window_on_one_note_turns_to_the_group_when_a_group_is_selected()
        {
            RunOnStaThread(() =>
            {
                var c = Piece((W, 60), (W + Q, 62), (W + 2 * Q, 64));
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                var notes = Events(c).OfType<ZyNote>().ToList();
                var dlg = new Zylafaun.Views.EventPropertiesDialog(notes[0]);
                const System.Reflection.BindingFlags Private =
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                typeof(NoteChannelLane).GetField("_openEventDialog", Private)!.SetValue(lane, dlg);
                var selected = (SelectedEventSet)typeof(NoteChannelLane).GetField("_selectedEvents", Private)!.GetValue(lane)!;
                var sync = typeof(NoteChannelLane).GetMethod("SyncEventDialogToSelection", Private)!;

                selected.Add(notes[0]);
                sync.Invoke(lane, new object?[] { notes[0] });
                Assert.Same(notes[0], dlg.CurrentEvent);

                selected.Add(notes[1]);
                sync.Invoke(lane, new object?[] { notes[1] });
                Assert.Null(dlg.CurrentEvent);
                Assert.Equal(new ChannelEvent[] { notes[0], notes[1] }, dlg.CurrentGroup!.ToArray());

                selected.Add(notes[2]);
                sync.Invoke(lane, new object?[] { null });   // a box drawn around one more
                Assert.Equal(3, dlg.CurrentGroup!.Count);
                Assert.Equal("Note", ((System.Windows.Controls.ComboBox)dlg.FindName("TypeCombo")).SelectedItem);
            });
        }

        private const System.Reflection.BindingFlags Private =
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        /// <summary>A lane holding an unshown window that shows <paramref name="group"/>, selected, as a Shift+click leaves it.</summary>
        private static (NoteChannelLane Lane, Zylafaun.Views.EventPropertiesDialog Dialog) LaneShowingGroup(
            Composition c, IReadOnlyList<ChannelEvent> group)
        {
            var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
            var dlg = new Zylafaun.Views.EventPropertiesDialog(group[0]);
            typeof(NoteChannelLane).GetField("_openEventDialog", Private)!.SetValue(lane, dlg);
            var selected = Selection(lane);
            foreach (var e in group) selected.Add(e);
            typeof(NoteChannelLane).GetMethod("SyncEventDialogToSelection", Private)!.Invoke(lane, new object?[] { null });
            Assert.Equal(group.Count, dlg.CurrentGroup!.Count);
            return (lane, dlg);
        }

        private static SelectedEventSet Selection(NoteChannelLane lane)
            => (SelectedEventSet)typeof(NoteChannelLane).GetField("_selectedEvents", Private)!.GetValue(lane)!;

        /// <summary>D452 second amendment: an edit that leaves the group selected leaves the window on it.</summary>
        [Fact]
        public void The_window_stays_on_the_group_through_an_edit_that_keeps_it_selected()
        {
            RunOnStaThread(() =>
            {
                var c = Piece((W, 60), (W + Q, 62), (W + 2 * Q, 64));
                var notes = Events(c).OfType<ZyNote>().Cast<ChannelEvent>().ToList();
                var (lane, dlg) = LaneShowingGroup(c, notes);

                foreach (ZyNote n in notes) n.MidiNoteNum += 1;   // what the Up key does in an asset
                typeof(NoteChannelLane).GetMethod("RenderNotes", Private)!.Invoke(lane, null);

                Assert.Null(dlg.CurrentEvent);
                Assert.Equal(3, dlg.CurrentGroup!.Count);
            });
        }

        /// <summary>D452 second amendment: deselected to nothing, the window shows nothing; then the next selection.</summary>
        [Fact]
        public void The_window_shows_nothing_once_the_group_is_deselected_then_what_is_selected_next()
        {
            RunOnStaThread(() =>
            {
                var c = Piece((W, 60), (W + Q, 62), (W + 2 * Q, 64));
                var notes = Events(c).OfType<ZyNote>().Cast<ChannelEvent>().ToList();
                var (lane, dlg) = LaneShowingGroup(c, notes);

                lane.ClearSelectionPublic();   // what Esc or a click on the empty grid does
                Assert.Null(dlg.CurrentEvent);
                Assert.Null(dlg.CurrentGroup);
                Assert.False(((System.Windows.Controls.ComboBox)dlg.FindName("TypeCombo")).IsEnabled);

                Selection(lane).Add(notes[1]);   // a plain click on one note
                typeof(NoteChannelLane).GetMethod("SyncEventDialogToSelection", Private)!.Invoke(lane, new object?[] { notes[1] });
                Assert.Same(notes[1], dlg.CurrentEvent);
                Assert.True(((System.Windows.Controls.ComboBox)dlg.FindName("TypeCombo")).IsEnabled);
            });
        }

        /// <summary>D452 second amendment: an undo and a redo of the group's kind change keep the group selected and shown.</summary>
        [Fact]
        public void An_undo_and_a_redo_keep_the_group_selected_and_shown()
        {
            RunOnStaThread(() =>
            {
                var c = Piece((W, 60), (W + Q, 62), (W + 2 * Q, 64));
                var notes = Events(c).OfType<ZyNote>().Cast<ChannelEvent>().ToList();
                var (lane, dlg) = LaneShowingGroup(c, notes);
                UndoRedoManager.Instance.Clear();

                var handler = typeof(NoteChannelLane).GetMethod("OnEventDialogKindChangeRequested", Private)!;
                handler.Invoke(lane, new object?[] { dlg, ((IReadOnlyList<ChannelEvent>)notes, EventKind.Rest) });
                Assert.All(dlg.CurrentGroup!, e => Assert.IsType<ZyRest>(e));

                UndoRedoManager.Instance.Undo();
                Assert.Equal(3, dlg.CurrentGroup!.Count);
                Assert.All(dlg.CurrentGroup!, e => Assert.IsType<ZyNote>(e));
                Assert.Equal(3, Selection(lane).Count);
                Assert.All(Selection(lane), e => Assert.Contains(e, Events(c)));

                // D497: redone, the three rests stand merged as one, and the window shows it.
                UndoRedoManager.Instance.Redo();
                var shown = dlg.CurrentGroup is { } g ? Assert.Single(g) : dlg.CurrentEvent;
                Assert.Equal(3 * Q, Assert.IsType<ZyRest>(shown).MetricChronons);
            });
        }

        /// <summary>A lane holding an unshown window pointed at <paramref name="evt"/> alone, selected.</summary>
        private static (NoteChannelLane Lane, Zylafaun.Views.EventPropertiesDialog Dialog) LaneShowingOne(Composition c, ChannelEvent evt)
        {
            var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
            var dlg = new Zylafaun.Views.EventPropertiesDialog(evt);
            typeof(NoteChannelLane).GetField("_openEventDialog", Private)!.SetValue(lane, dlg);
            Selection(lane).Add(evt);
            typeof(NoteChannelLane).GetMethod("PointEventDialogAt", Private)!.Invoke(lane, new object?[] { evt, null });
            Assert.Same(evt, dlg.CurrentEvent);
            return (lane, dlg);
        }

        /// <summary>D452 third amendment: "the event data dialog should clear when a selection is removed" — one event too.</summary>
        [Fact]
        public void A_window_on_one_note_clears_when_its_selection_is_removed()
        {
            RunOnStaThread(() =>
            {
                var c = Piece((W, 60), (W + Q, 62));
                var notes = Events(c).OfType<ZyNote>().Cast<ChannelEvent>().ToList();
                var (lane, dlg) = LaneShowingOne(c, notes[0]);

                lane.ClearSelectionPublic();   // Esc, or a click on the empty grid
                Assert.Null(dlg.CurrentEvent);
                Assert.Null(dlg.CurrentGroup);

                Selection(lane).Add(notes[1]);   // the next click on a note
                typeof(NoteChannelLane).GetMethod("SyncEventDialogToSelection", Private)!.Invoke(lane, new object?[] { notes[1] });
                Assert.Same(notes[1], dlg.CurrentEvent);
            });
        }

        /// <summary>D452 third amendment: an undo is not the user removing a selection; the one-event window follows its event.</summary>
        [Fact]
        public void An_undo_does_not_clear_a_window_on_one_event()
        {
            RunOnStaThread(() =>
            {
                var c = Piece((W, 60), (W + Q, 62));
                var note = Events(c).OfType<ZyNote>().First();
                var (lane, dlg) = LaneShowingOne(c, note);
                UndoRedoManager.Instance.Clear();

                var handler = typeof(NoteChannelLane).GetMethod("OnEventDialogKindChangeRequested", Private)!;
                handler.Invoke(lane, new object?[] { dlg, ((IReadOnlyList<ChannelEvent>)new ChannelEvent[] { note }, EventKind.Rest) });
                Assert.IsType<ZyRest>(dlg.CurrentEvent);

                UndoRedoManager.Instance.Undo();
                var shown = Assert.IsType<ZyNote>(dlg.CurrentEvent);
                Assert.Equal(60, shown.MidiNoteNum);
                Assert.Contains(shown, Events(c));
            });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    EnsureApplicationResources();
                    body();
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void EnsureApplicationResources()
        {
            if (System.Windows.Application.Current != null) return;
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
        }
    }
}

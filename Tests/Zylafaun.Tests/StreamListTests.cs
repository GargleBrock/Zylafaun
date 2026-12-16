using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;
using Target = Zylafaun.ViewModels.PianoRollViewModel.RestKeyTarget;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D439 (his order 2026-11-04): "What I want is that droplist to replace the one in the
    /// piano roll keypad" — the row pad's six stream terms (Insert, Insert all, Resize,
    /// Resize all, Overwrite, Decompose) in place of the three lane buttons, each meaning on
    /// the piano roll what it means on the row pad.
    ///
    /// The piece: two bars of 4/4 on voice 1 (and voice 2 when asked): an E4 quarter, a G4
    /// quarter, then the artifact a new bar is filled with.
    /// </summary>
    public class StreamListTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = Q / 2;
        private const int Ch = 1;

        private static (Composition C, NoteChannelLane Lane, ZyNote First, ZyNote Second) Piece(int voices = 1, int bars = 2)
        {
            var composition = new Composition(surfaceChannelCount: voices, initialMeasureCount: bars);
            var measures = composition.Measures.ToList();
            var first = NotePlacement.PlaceNote(measures, composition.ChannelCount, 0, 64, new MetricLength(4), 100, Ch)!;
            var second = NotePlacement.PlaceNote(measures, composition.ChannelCount, Q, 67, new MetricLength(4), 100, Ch)!;
            var lane = new NoteChannelLane { Composition = composition, ChannelIndices = new List<int> { Ch } };
            return (composition, lane, first, second);
        }

        private static List<ChannelEvent> Events(Composition c, int ch = Ch)
            => c.Measures.SelectMany(m => m.GetChannelBar(ch)!.Events).OrderBy(e => e.AbsoluteStartTime).ToList();

        private static ChannelEvent At(Composition c, ulong at, int ch = Ch) => Events(c, ch).Single(e => e.AbsoluteStartTime == at);

        private static void Covered(Composition c)
        {
            string? fault = PianoRollLaneTilingTests.TilingFault(c);
            Assert.True(fault == null, fault);
        }

        [Fact]
        public void Resize_a_shorter_length_closes_up_what_follows()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var (c, lane, first, second) = Piece();
                Assert.True(lane.TrySetLogicalNoteLength(first, new MetricLength(8)));

                Assert.Equal(E, first.MetricChronons);
                Assert.Equal(E, second.AbsoluteStartTime);   // moved an eighth earlier
                Assert.IsType<ZyArtifact>(At(c, E + Q));      // what follows it, moved too
                Covered(c);
            });
        }

        /// <summary>
        /// D440 (his order 2026-11-04): "when the user shortens a note, if it's followed by a
        /// rest, the rest extended to fills the gap; If it's followed by an artifact, the gap
        /// is filled by extending that artifact. If it is followed by a note, the gap is
        /// filled with a rest." Nothing moves under Overwrite.
        /// </summary>
        [Fact]
        public void Overwrite_a_shorter_note_before_a_note_leaves_a_rest_and_nothing_moves()
        {
            Run(RowStreamMode.Overwrite, () =>
            {
                var (c, lane, first, second) = Piece();
                Assert.True(lane.TrySetLogicalNoteLength(first, new MetricLength(8)));

                Assert.Equal(E, Assert.IsType<ZyRest>(At(c, E)).MetricChronons);
                Assert.Equal(Q, second.AbsoluteStartTime);
                Covered(c);
            });
        }

        [Fact]
        public void Overwrite_a_shorter_note_before_an_artifact_extends_the_artifact()
        {
            Run(RowStreamMode.Overwrite, () =>
            {
                var (c, lane, first, second) = Piece();
                // A note in bar 2, so the G4 does not end the piece (D440 first amendment).
                NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, W, 60, new MetricLength(4), 100, Ch);
                var artifact = At(c, 2 * Q);
                Assert.True(lane.TrySetLogicalNoteLength(second, new MetricLength(8)));

                Assert.Same(artifact, At(c, Q + E));          // the same artifact, reaching back
                // D497: its five eighths are written in the longest values that fit from the
                // off-beat: an eighth, then a half.
                Assert.Equal(E, artifact.MetricChronons);
                Assert.Equal(2 * Q, Assert.IsType<ZyArtifact>(At(c, 2 * Q)).MetricChronons);
                Covered(c);
            });
        }

        /// <summary>
        /// D440 second amendment (his word 2026-11-04, "only after I have saved it, which is
        /// the correct way for it to be done"): while editing, the last note shortened keeps
        /// the bars as they are; the rests to the bar's end and the bars after it are the
        /// save's business.
        /// </summary>
        [Fact]
        public void Shortening_the_last_note_while_editing_keeps_the_bars()
        {
            Run(RowStreamMode.Overwrite, () =>
            {
                var (c, lane, first, second) = Piece();
                var artifact = At(c, 2 * Q);
                Assert.True(lane.TrySetLogicalNoteLength(second, new MetricLength(8)));

                Assert.Equal(2, c.Measures.Count);
                Assert.Same(artifact, At(c, Q + E));
                Covered(c);
            });
        }

        /// <summary>
        /// The undo records the bar list (2026-11-04): a push past the last bar that grew the
        /// piece is undone with the bars it added.
        /// </summary>
        [Fact]
        public void Undo_of_a_push_past_the_end_takes_the_added_bars_away()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var (c, lane, first, second) = Piece();
                Zylafaun.Services.UndoRedoManager.Instance.Clear();
                Assert.True(lane.TrySetLogicalNoteLength(second, new MetricLength(1)));   // G4 a whole note
                Assert.Equal(3, c.Measures.Count);

                Zylafaun.Services.UndoRedoManager.Instance.Undo();
                Assert.Equal(2, c.Measures.Count);
                var g4 = Events(c).OfType<ZyNote>().Single(n => n.MidiNoteNum == 67);
                Assert.Equal(Q, g4.MetricChronons);
                Covered(c);

                Zylafaun.Services.UndoRedoManager.Instance.Redo();
                Assert.Equal(3, c.Measures.Count);
                Covered(c);
                Zylafaun.Services.UndoRedoManager.Instance.Clear();
            });
        }

        /// <summary>
        /// His "Yes, fix that" (2026-11-09), the fault found at D471: the bars a push past the
        /// last bar adds stand in the last bar's meter. Before, they were made from the last
        /// bar's numbers as a meter never registered, which reads as 4/4, so a 3/4 piece grew
        /// a 4/4 bar.
        /// </summary>
        [Fact]
        public void A_push_past_the_end_of_a_three_four_piece_adds_three_four_bars()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
                Assert.NotNull(composition.ChangeMeter(1, 2, new ZyMeter(new TimeSignature(3, 4))));
                var measures = composition.Measures.ToList();
                NotePlacement.PlaceNote(measures, composition.ChannelCount, 0, 64, new MetricLength(4), 100, Ch);
                var second = NotePlacement.PlaceNote(measures, composition.ChannelCount, Q, 67, new MetricLength(4), 100, Ch)!;
                var lane = new NoteChannelLane { Composition = composition, ChannelIndices = new List<int> { Ch } };

                Zylafaun.Services.UndoRedoManager.Instance.Clear();
                Assert.True(lane.TrySetLogicalNoteLength(second, new MetricLength(1)));   // G4 a whole note pushes 3 quarters on

                Assert.Equal(3, composition.Measures.Count);
                var added = composition.Measures[2];
                Assert.Equal(new TimeSignature(3, 4), added.Meter!.Signature);
                Assert.Equal(3 * Q, added.Duration);
                Assert.Equal(composition.Measures[1].EndTime, added.StartTime);
                Covered(composition);
                Zylafaun.Services.UndoRedoManager.Instance.Clear();
            });
        }

        [Fact]
        public void Overwrite_a_shorter_note_before_a_rest_extends_the_rest()
        {
            Run(RowStreamMode.Overwrite, () =>
            {
                var (c, lane, first, second) = Piece();
                lane.TrySetLogicalNoteLength(first, new MetricLength(8));    // E4 eighth, an eighth rest
                lane.TrySetLogicalNoteLength(first, new MetricLength(16));   // shorter again
                var rest = Assert.IsType<ZyRest>(At(c, E / 2));
                Assert.Equal(Q - E / 2, rest.MetricChronons);                 // one rest, extended
                Assert.Single(Events(c).Where(e => e is ZyRest));
                Covered(c);
            });
        }

        /// <summary>
        /// D439 fourth amendment (his choice 2026-11-24, "let Resize all go ahead"): another
        /// voice sounding in the time given up no longer refuses the edit. A note sounding across
        /// the whole of it keeps its head and tail, shortened by it; a note inside it goes; a note
        /// starting inside it keeps the part after it, moved up. One undo restores every voice.
        /// </summary>
        [Fact]
        public void Resize_all_takes_the_time_out_of_the_other_voices_notes_too()
        {
            Run(RowStreamMode.ResizeAll, () =>
            {
                // Voice 1: E4 quarter, G4 quarter. The first shortened to an eighth gives up [E, Q).
                var (c, lane, first, second) = Piece(voices: 3);
                var measures = c.Measures.ToList();
                var across = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 48, new MetricLength(2), 100, 2)!;          // 0..2Q
                var inside = NotePlacement.PlaceNote(measures, c.ChannelCount, E, 55, new MetricLength(16), 100, 3)!;         // E..E+S
                var fromInside = NotePlacement.PlaceNote(measures, c.ChannelCount, E + E / 2, 57, new MetricLength(8), 100, 3)!; // 3E/2..5E/2
                Zylafaun.Services.UndoRedoManager.Instance.Clear();

                Assert.True(lane.TrySetLogicalNoteLength(first, new MetricLength(8)));

                Assert.Equal(E, first.MetricChronons);
                Assert.Equal(E, second.AbsoluteStartTime);
                Assert.Equal(0UL, across.AbsoluteStartTime);              // head and tail kept
                Assert.Equal(2 * Q - E, across.MetricChronons);            // shortened by the eighth given up
                Assert.DoesNotContain(Events(c, 3), e => ReferenceEquals(e, inside));   // inside it: gone
                Assert.Equal(E, fromInside.AbsoluteStartTime);             // its part after Q, moved up to E
                Assert.Equal(E + E / 2 + E - Q, fromInside.MetricChronons);

                Zylafaun.Services.UndoRedoManager.Instance.Undo();
                Assert.Equal(new[] { 0UL }, Events(c, 2).OfType<ZyNote>().Select(n => n.AbsoluteStartTime));
                Assert.Equal(new[] { 2 * Q }, Events(c, 2).OfType<ZyNote>().Select(n => n.MetricChronons ?? 0));
                Assert.Equal(new[] { E, E + E / 2 }, Events(c, 3).OfType<ZyNote>().Select(n => n.AbsoluteStartTime));
            });
        }

        [Fact]
        public void Resize_all_moves_the_other_voice_too_when_only_rests_or_artifacts_stand_there()
        {
            Run(RowStreamMode.ResizeAll, () =>
            {
                var (c, lane, first, second) = Piece(voices: 2);
                var other = NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, Q, 48, new MetricLength(4), 100, 2)!;
                Zylafaun.Services.UndoRedoManager.Instance.Clear();

                Assert.True(lane.TrySetLogicalNoteLength(first, new MetricLength(8)));
                Assert.Equal(E, second.AbsoluteStartTime);
                Assert.Equal(E, other.AbsoluteStartTime);    // the other voice kept in line
                Covered(c);

                // 2026-11-24: one undo puts BOTH voices back (it put back only the edited one).
                Zylafaun.Services.UndoRedoManager.Instance.Undo();
                Assert.Equal(new[] { Q }, Events(c, 2).OfType<ZyNote>().Select(n => n.AbsoluteStartTime));
                Assert.Equal(new[] { 0UL, Q }, Events(c).OfType<ZyNote>().Select(n => n.AbsoluteStartTime));
            });
        }

        /// <summary>
        /// 2026-11-24, the same fault on the lengthening side: under Insert all a longer note
        /// pushes every voice later, and one undo puts every voice back.
        /// </summary>
        [Fact]
        public void Insert_all_lengthening_is_undone_on_every_voice()
        {
            Run(RowStreamMode.InsertAll, () =>
            {
                var (c, lane, first, second) = Piece(voices: 2);
                var other = NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, Q, 48, new MetricLength(4), 100, 2)!;
                int ann = c.EnsureAnnotationChannel();
                var mark = c.PlaceAnnotation(Q, new ZyResponsorialSection { StartTime = 0 })!;
                Zylafaun.Services.UndoRedoManager.Instance.Clear();

                Assert.True(lane.TrySetLogicalNoteLength(first, new MetricLength(2)));   // a quarter to a half
                Assert.Equal(2 * Q, second.AbsoluteStartTime);
                Assert.Equal(2 * Q, other.AbsoluteStartTime);
                Assert.Equal(2 * Q, mark.AbsoluteStartTime);
                Assert.All(c.Measures.SelectMany(m => m.GetChannelBar(ann)!.Events), e => Assert.IsAssignableFrom<ChronLine>(e));

                Zylafaun.Services.UndoRedoManager.Instance.Undo();
                Assert.Equal(new[] { Q }, Events(c, 2).OfType<ZyNote>().Select(n => n.AbsoluteStartTime));
                Assert.Equal(new[] { 0UL, Q }, Events(c).OfType<ZyNote>().Select(n => n.AbsoluteStartTime));
                Assert.Equal(new[] { Q }, c.Measures.SelectMany(m => m.GetChannelBar(ann)!.Events).Select(e => e.AbsoluteStartTime));
            });
        }

        /// <summary>
        /// His report 2026-11-24: the program closed at a dot key under Resize all. The piece had
        /// an annotation channel with a marker after the note; Resize all takes every channel in,
        /// and its hole pass put an artifact into the annotation bar, which refuses anything but
        /// a marker. Now the markers move with the music (one inside the time given up to where
        /// it began), the annotation channel takes no filler, and one undo restores it all.
        /// </summary>
        [Fact]
        public void Resize_all_with_annotation_markers_moves_them_and_puts_no_filler_there()
        {
            Run(RowStreamMode.ResizeAll, () =>
            {
                var (c, lane, first, second) = Piece();
                int ann = c.EnsureAnnotationChannel();
                var after = c.PlaceAnnotation(W, new ZyResponsorialSection { StartTime = 0 })!;
                var inside = c.PlaceAnnotation(Q - E / 2, new ZyResponsorialSection { StartTime = 0 })!;
                Zylafaun.Services.UndoRedoManager.Instance.Clear();

                Assert.True(lane.TrySetLogicalNoteLength(first, new MetricLength(8)));   // a quarter to an eighth

                Assert.Equal(E, first.MetricChronons);
                Assert.Equal(E, second.AbsoluteStartTime);
                Assert.Equal(W - E, after.AbsoluteStartTime);    // moved with the music
                Assert.Equal(E, inside.AbsoluteStartTime);       // kept, at where the given-up time began
                var annotationEvents = c.Measures.SelectMany(m => m.GetChannelBar(ann)!.Events).ToList();
                Assert.All(annotationEvents, e => Assert.IsAssignableFrom<ChronLine>(e));
                Assert.Equal(2, annotationEvents.Count);
                Covered(c);

                Zylafaun.Services.UndoRedoManager.Instance.Undo();
                var notes = Events(c).OfType<ZyNote>().ToList();
                Assert.Equal(new[] { Q, Q }, notes.Select(n => n.MetricChronons ?? 0));
                Assert.Equal(new[] { 0UL, Q }, notes.Select(n => n.AbsoluteStartTime));
                var marks = c.Measures.SelectMany(m => m.GetChannelBar(ann)!.Events).Select(e => e.AbsoluteStartTime).OrderBy(t => t);
                Assert.Equal(new[] { Q - E / 2, W }, marks);
                Covered(c);
            });
        }

        [Fact]
        public void Insert_puts_a_note_of_the_selected_pitch_before_it_and_moves_the_rest_later()
        {
            Run(RowStreamMode.Insert, () =>
            {
                var (c, lane, first, second) = Piece();
                Assert.True(lane.TryInsertBeforeNote(second, new MetricLength(8), Target.Note));

                var inserted = Assert.IsType<ZyNote>(At(c, Q));
                Assert.Equal(67, inserted.MidiNoteNum);
                Assert.Equal(E, inserted.MetricChronons);
                Assert.Equal(Q + E, second.AbsoluteStartTime);
                Assert.Equal(0UL, first.AbsoluteStartTime);
                Covered(c);
            });
        }

        [Fact]
        public void Under_resize_a_rest_key_puts_a_rest_before_the_selected_note()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var (c, lane, first, second) = Piece();
                Assert.True(lane.TryInsertBeforeNote(second, new MetricLength(4), Target.Rest));

                Assert.Equal(Q, Assert.IsType<ZyRest>(At(c, Q)).MetricChronons);
                Assert.Equal(2 * Q, second.AbsoluteStartTime);
                Covered(c);
            });
        }

        [Fact]
        public void Decompose_splits_the_note_into_notes_of_the_length_and_a_remainder()
        {
            Run(RowStreamMode.Decompose, () =>
            {
                var (c, lane, first, second) = Piece();
                lane.TrySetLogicalNoteLength(first, new MetricLength(2));   // a half, written over G4
                var half = (ZyNote)At(c, 0);

                Assert.True(lane.TryDecomposeNote(half, new MetricLength(4, 1)));   // dotted quarters
                var notes = Events(c).OfType<ZyNote>().Where(n => n.AbsoluteStartTime < 2 * Q).ToList();
                Assert.Equal(new[] { 3 * E, E }, notes.Select(n => n.MetricChronons ?? 0));
                Assert.All(notes, n => Assert.Equal(64, n.MidiNoteNum));
                Covered(c);

                // A length as long as the note does nothing.
                var before = Events(c);
                Assert.True(lane.TryDecomposeNote(notes[1], new MetricLength(8)));
                Assert.Equal(before, Events(c));
            });
        }

        /// <summary>
        /// D439 first amendment (his order 2026-11-13): with a GROUP selected, a length key under
        /// Decompose decomposes every selected note longer than the length and leaves the rest
        /// alone, in one undo step, the group staying selected.
        /// </summary>
        [Fact]
        public void Decompose_on_a_group_splits_every_longer_note_and_leaves_the_shorter_alone()
        {
            Run(RowStreamMode.Decompose, () =>
            {
                // Bar 1: E4 quarter, G4 quarter, then (bar 2) a half note and an eighth note.
                var (c, lane, first, second) = Piece();
                var measures = c.Measures.ToList();
                var half = NotePlacement.PlaceNote(measures, c.ChannelCount, W, 60, new MetricLength(2), 100, Ch)!;
                var eighth = NotePlacement.PlaceNote(measures, c.ChannelCount, W + 2 * Q, 62, new MetricLength(8), 100, Ch)!;
                var selection = (SelectedEventSet)typeof(NoteChannelLane)
                    .GetField("_selectedEvents", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                    .GetValue(lane)!;
                foreach (var n in new ChannelEvent[] { first, second, half, eighth }) selection.Add(n);
                Zylafaun.Services.UndoRedoManager.Instance.Clear();

                Assert.Equal(3, lane.TryDecomposeSelection(new MetricLength(8)));   // the two quarters and the half

                var notes = Events(c).OfType<ZyNote>().ToList();
                Assert.Equal(2 + 2 + 4 + 1, notes.Count);
                Assert.All(notes, n => Assert.Equal(E, n.MetricChronons));
                Assert.Contains(eighth, notes);                                       // left alone
                Assert.Equal(notes.Count, selection.OfType<ZyNote>().Count());        // the group stays selected
                Covered(c);

                Zylafaun.Services.UndoRedoManager.Instance.Undo();            // one step takes it all back
                Assert.Equal(new[] { Q, Q, 2 * Q, E }, Events(c).OfType<ZyNote>().Select(n => n.MetricChronons ?? 0));
            });
        }

        /// <summary>
        /// One view model for all of it: each one loads the soundfonts, and the synths left
        /// to the finalizer are what abort a test run (NFluidsynth Finalize).
        /// </summary>
        [Fact]
        public void The_list_stands_on_every_page_but_chords_and_routes_the_keys_by_its_entry()
        {
            Run(RowStreamMode.InsertAll, () =>
            {
                var vm = new PianoRollViewModel();
                var list = vm.KeypadMode!.LaneList;
                Assert.NotNull(list);
                Assert.Equal(new[] { "Insert", "Insert all", "Resize", "Resize all", "Overwrite", "Decompose" }, list!.Entries);
                Assert.Equal("Insert all", list.Selected);

                vm.KeypadMode.KeyDefinitions[KeypadKey.FuncH].Command.Execute(null);   // Chords
                Assert.Null(vm.KeypadMode.LaneList);
                vm.KeypadMode.KeyDefinitions[KeypadKey.FuncR].Command.Execute(null);   // Rests/Artifacts
                Assert.NotNull(vm.KeypadMode.LaneList);
                vm.KeypadMode.KeyDefinitions[KeypadKey.FuncN].Command.Execute(null);   // back to Notes

                var asked = new List<string>();
                vm.SelectedNoteInsertRequested += (_, r) => asked.Add("insert " + r.Kind);
                vm.SelectedNoteDecomposeRequested += (_, _) => asked.Add("decompose");
                vm.SelectedNoteLengthChangeRequested += (_, _) => asked.Add("length");
                vm.SelectedNoteRestRequested += (_, _) => asked.Add("front");
                vm.SelectedNote = new ZyNote { MidiNoteNum = 60, Channel = Ch, MetricChronons = Q };

                foreach (var (mode, expect) in new[]
                {
                    (RowStreamMode.Insert,    "insert Note|insert Rest|length"),
                    (RowStreamMode.InsertAll, "insert Note|insert Rest|length"),
                    (RowStreamMode.Resize,    "length|insert Rest|length"),
                    (RowStreamMode.ResizeAll, "length|insert Rest|length"),
                    (RowStreamMode.Overwrite, "length|front|length"),
                    (RowStreamMode.Decompose, "decompose|front"),
                })
                {
                    PianoRollStreamModeSetting.TestOverride = mode;
                    asked.Clear();
                    vm.ArmDuration(8);
                    vm.ArmRestDuration(4, artifact: false);
                    vm.KeypadMode!.KeyDefinitions[KeypadKey.Decimal].Command.Execute(null);   // a dot
                    Assert.True(expect == string.Join("|", asked), $"{mode}: {string.Join("|", asked)}");
                }
                PianoRollStreamModeSetting.TestOverride = null;
            });
        }

        [Fact]
        public void A_file_holding_only_the_three_buttons_answers_as_the_list()
        {
            Assert.Equal(RowStreamMode.Overwrite, PianoRollStreamModeSetting.FromScope(LengthenMode.Overwrite));
            Assert.Equal(RowStreamMode.Resize, PianoRollStreamModeSetting.FromScope(LengthenMode.Push));
            Assert.Equal(RowStreamMode.ResizeAll, PianoRollStreamModeSetting.FromScope(LengthenMode.PushAll));
        }

        private static void Run(RowStreamMode mode, Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    PianoRollStreamModeSetting.TestOverride = mode;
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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D555 (his order 2026-11-28): the keypad's Pitches page — the letters A to G on 8 9 / 4 5
    /// 6 / 2 3, flat on 1, sharp on 7, double flat on divide, double sharp on times, natural on
    /// minus. A letter key turns the selected notes, rests and artifacts into notes of that
    /// letter, each keeping its length; an accidental key writes the selected notes with that
    /// accidental on their own letters. And D539 first amendment: with no key signature, a
    /// note moved up a semitone is written sharp and one moved down flat; Shift with Up or Down
    /// moves the selection between channels.
    /// </summary>
    public class PitchKeysTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        // ── The rules, with no window ──

        [Theory]
        [InlineData(0, 3, 60, 65)]    // C major, F from C4: F4 (up a fourth, not down a fifth)
        [InlineData(0, 4, 60, 55)]    // C major, G from C4: G3 (down a fourth)
        [InlineData(0, 6, 60, 59)]    // C major, B from C4: B3
        [InlineData(1, 3, 64, 66)]    // G major, F from E4: F sharp 4
        [InlineData(-1, 6, 60, 58)]   // F major, B from C4: B flat 3
        [InlineData(1, 3, 60, 66)]    // G major, F sharp from C4: a tritone either way goes up
        [InlineData(0, 0, 127, 120)]  // C from the top key stays on the keyboard
        public void A_letter_key_gives_the_key_signatures_pitch_in_the_nearest_octave(int sharps, int letter, int reference, int expected)
            => Assert.Equal(expected, PitchLetterKeys.PitchForLetter(letter, StaffLetterMap.FromSignature(sharps), reference));

        [Fact]
        public void An_arrow_with_no_key_signature_spells_up_sharp_and_down_flat_and_under_a_key_leaves_it_to_the_key()
        {
            Assert.Equal(Accidental.Sharp, PitchLetterKeys.DirectionSpelling(keySignatureInForce: false, delta: 1));
            Assert.Equal(Accidental.Flat, PitchLetterKeys.DirectionSpelling(keySignatureInForce: false, delta: -1));
            Assert.Null(PitchLetterKeys.DirectionSpelling(keySignatureInForce: true, delta: 1));
            Assert.Null(PitchLetterKeys.DirectionSpelling(keySignatureInForce: true, delta: -1));
        }

        [Fact]
        public void An_accidental_key_writes_the_notes_own_letter_in_its_own_octave_by_hand()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var d = NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, 0, 62, new MetricLength(4), 90, Ch)!;
            var b = NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, Q, 59, new MetricLength(4), 90, Ch)!;

            Assert.True(PitchLetterKeys.TrySetAccidental(d, -1, StaffLetterMap.CMajor));
            Assert.Equal(61, d.MidiNoteNum);
            Assert.Equal((1, -1, 4), (d.Notated.Letter, d.Notated.AccidentalSemitones, d.Notated.Octave));   // D flat 4
            Assert.True(d.IsSpellingManual);

            Assert.True(PitchLetterKeys.TrySetAccidental(d, 0, StaffLetterMap.CMajor));
            Assert.Equal(62, d.MidiNoteNum);
            Assert.Equal((1, 0), (d.Notated.Letter, d.Notated.AccidentalSemitones));   // D natural

            Assert.True(PitchLetterKeys.TrySetAccidental(b, 2, StaffLetterMap.CMajor));
            Assert.Equal(61, b.MidiNoteNum);   // B double sharp 3 sounds as C sharp 4
            Assert.Equal((6, 2, 3), (b.Notated.Letter, b.Notated.AccidentalSemitones, b.Notated.Octave));
        }

        // ── In the lane ──

        [Fact]
        public void A_letter_key_turns_notes_rests_and_artifacts_into_notes_of_that_letter_lengths_kept_and_undoes()
        {
            RunOnStaThread(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                var measures = c.Measures.ToList();
                NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 90, Ch);
                NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 64, new MetricLength(4), 90, Ch);
                var before = Events(c);
                Assert.Contains(before, e => e is ZyRest or ZyArtifact);
                var lengths = before.Select(e => (e.AbsoluteStartTime, e.MetricChronons)).ToList();

                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                UndoRedoManager.Instance.Clear();
                lane.SelectEvents(before);
                Assert.True(lane.HasPitchLetterTargets);

                int changed = lane.ApplyPitchLetter(4);   // G
                Assert.Equal(before.Count, changed);
                var after = Events(c);
                Assert.All(after, e => Assert.IsType<ZyNote>(e));
                Assert.Equal(lengths, after.Select(e => (e.AbsoluteStartTime, e.MetricChronons)).ToList());
                // C4 goes to G3; the rest after it took C4's pitch first, so G3 too; E4 goes to G4.
                Assert.Equal(55, ((ZyNote)after.First(e => e.AbsoluteStartTime == 0)).MidiNoteNum);
                Assert.Equal(67, ((ZyNote)after.First(e => e.AbsoluteStartTime == 2 * Q)).MidiNoteNum);
                Assert.All(after.Cast<ZyNote>(), n => Assert.Equal(4, n.Notated.Letter));
                Assert.Equal(after.Count, lane.SelectedEvents.Count);   // the new notes stay selected

                Assert.True(UndoRedoManager.Instance.CanUndo);
                UndoRedoManager.Instance.Undo();
                var undone = Events(c);
                Assert.Equal(before.Select(e => e.GetType()), undone.Select(e => e.GetType()));
                Assert.Equal(60, ((ZyNote)undone.First(e => e.AbsoluteStartTime == 0)).MidiNoteNum);
            });
        }

        [Fact]
        public void An_accidental_key_acts_on_the_selected_notes_and_their_tied_partners_only()
        {
            RunOnStaThread(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                var measures = c.Measures.ToList();
                var first = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 62, new MetricLength(4), 90, Ch)!;
                var tied = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 62, new MetricLength(4), 90, Ch)!;
                first.Tie = TieFlags.Right;
                tied.Tie = TieFlags.Left;
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                var rest = Events(c).First(e => e is ZyRest or ZyArtifact);
                lane.SelectEvents(new[] { rest });
                Assert.False(lane.HasSelectedNotes);   // the accidental keys are grey
                Assert.Equal(0, lane.ApplyAccidental(1));

                lane.SelectEvents(new ChannelEvent[] { first, rest });
                Assert.True(lane.HasSelectedNotes);
                Assert.Equal(1, lane.ApplyAccidental(1));
                Assert.Equal(63, first.MidiNoteNum);
                Assert.Equal((1, 1), (first.Notated.Letter, first.Notated.AccidentalSemitones));   // D sharp
                Assert.Equal(63, tied.MidiNoteNum);
                Assert.Equal((1, 1), (tied.Notated.Letter, tied.Notated.AccidentalSemitones));
                Assert.Contains(rest, Events(c));   // the rest is left as it was
            });
        }

        [Fact]
        public void With_no_key_signature_an_arrow_up_writes_a_sharp_and_an_arrow_down_a_flat()
        {
            RunOnStaThread(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                var measures = c.Measures.ToList();
                Assert.Null(c.ChannelKeySignatureAt(Ch, 0) ?? c.RootKeySignatureAt(0));
                var cNote = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 90, Ch)!;
                var dNote = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 62, new MetricLength(4), 90, Ch)!;
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                lane.SelectEvents(new[] { cNote });
                Assert.Equal(1, lane.TransposeSelectedNotes(1));
                Assert.Equal(61, cNote.MidiNoteNum);
                Assert.Equal((0, 1), (cNote.Notated.Letter, cNote.Notated.AccidentalSemitones));   // C sharp, from below

                lane.SelectEvents(new[] { dNote });
                Assert.Equal(1, lane.TransposeSelectedNotes(-1));
                Assert.Equal(61, dNote.MidiNoteNum);
                Assert.Equal((1, -1), (dNote.Notated.Letter, dNote.Notated.AccidentalSemitones));   // D flat, from above
            });
        }

        [Fact]
        public void A_channel_step_finds_the_event_starting_nearest_the_first_notes_start()
        {
            RunOnStaThread(() =>
            {
                var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
                var measures = c.Measures.ToList();
                NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 72, new MetricLength(2), 90, 1);
                var upper = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 74, new MetricLength(2), 90, 1)!;
                var lower = NotePlacement.PlaceNote(measures, c.ChannelCount, 3 * Q, 60, new MetricLength(4), 90, 2)!;
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { 1, 2 } };

                // From channel 2's note at beat 4, channel 1's nearest start is the half note at beat 3.
                Assert.Same(upper, lane.NearestEventOnChannel(1, lower.AbsoluteStartTime));
                Assert.True(lane.SelectByChannelStep(upper));
                Assert.Same(upper, Assert.Single(lane.SelectedEvents));
                Assert.Null(lane.NearestEventOnChannel(3, 0));   // a channel the lane does not draw
            });
        }

        // ── The Notation follows (his report 2026-11-28, row 0pr82) ──

        [Fact]
        public void The_Notation_draws_a_hand_written_note_on_its_own_letter_and_others_by_the_key()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var measures = c.Measures.ToList();
            var b = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 59, new MetricLength(4), 90, Ch)!;
            var plain = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 61, new MetricLength(4), 90, Ch)!;
            Assert.True(PitchLetterKeys.TrySetAccidental(b, 2, StaffLetterMap.CMajor));   // B double sharp 3

            Assert.Equal((6, 3, 2), Zylafaun.Services.Notation.CompositionToAlphaTab.WrittenPitch(b, 61, StaffLetterMap.CMajor));
            // Not written by hand: the key spells it (C major, no preference: D flat).
            Assert.Equal(StaffLetterMap.CMajor.Place(61, plain.Accidental),
                Zylafaun.Services.Notation.CompositionToAlphaTab.WrittenPitch(plain, 61, StaffLetterMap.CMajor));
        }

        [Fact]
        public void A_pitch_changed_in_place_is_announced_so_the_Notation_redraws()
        {
            RunOnStaThread(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                var measures = c.Measures.ToList();
                var n = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 90, Ch)!;
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                var bar = c.Measures[0].GetChannelBar(Ch)!;
                int heard = 0;
                bar.EventsChanged += (_, _) => heard++;

                lane.SelectEvents(new[] { n });
                lane.TransposeSelectedNotes(1);
                Assert.True(heard > 0, "the arrow's semitone is announced");
                heard = 0;
                lane.ApplyAccidental(-1);
                Assert.True(heard > 0, "an accidental key is announced");
                heard = 0;
                lane.ApplyPitchLetter(1);
                Assert.True(heard > 0, "a letter key is announced");
            });
        }

        // ── The page on the keypad ──

        [Fact]
        public void The_Pitches_page_carries_the_letters_and_accidentals_on_his_keys_grey_with_nothing_selected()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var page = vm.KeypadMode!.KeyDefinitions[KeypadKey.FuncP];
                Assert.Equal("Pitches", page.Content);
                page.Command.Execute(null);
                var mode = vm.KeypadMode!;
                Assert.Equal("PITCHES", mode.Name);

                string Face(KeypadKey k) => ((System.Windows.Controls.TextBlock)mode.KeyDefinitions[k].Content).Text;
                Assert.Equal(("A", "B"), (Face(KeypadKey.Num8), Face(KeypadKey.Num9)));
                Assert.Equal(("C", "D", "E"), (Face(KeypadKey.Num4), Face(KeypadKey.Num5), Face(KeypadKey.Num6)));
                Assert.Equal(("F", "G"), (Face(KeypadKey.Num2), Face(KeypadKey.Num3)));
                Assert.Equal(("♭", "♯"), (Face(KeypadKey.Num1), Face(KeypadKey.Num7)));
                Assert.Equal(("𝄫", "𝄪", "♮"), (Face(KeypadKey.Divide), Face(KeypadKey.Multiply), Face(KeypadKey.Subtract)));
                Assert.False(mode.KeyDefinitions.ContainsKey(KeypadKey.Num0));

                // With nothing selected every key is grey; a note selected lights them all,
                // a rest alone the letters only.
                Assert.False(mode.KeyDefinitions[KeypadKey.Num8].Command.CanExecute(null));
                Assert.False(mode.KeyDefinitions[KeypadKey.Num1].Command.CanExecute(null));
                bool targets = false, notes = false;
                vm.SelectionHasPitchLetterTargets = () => targets;
                vm.SelectionHasNotes = () => notes;
                targets = true;
                Assert.True(mode.KeyDefinitions[KeypadKey.Num8].Command.CanExecute(null));
                Assert.False(mode.KeyDefinitions[KeypadKey.Num1].Command.CanExecute(null));
                notes = true;
                Assert.True(mode.KeyDefinitions[KeypadKey.Subtract].Command.CanExecute(null));

                int? letter = null, sign = null;
                vm.SelectionPitchLetterRequested = l => { letter = l; return true; };
                vm.SelectionAccidentalRequested = s => { sign = s; return true; };
                mode.KeyDefinitions[KeypadKey.Num9].Command.Execute(null);
                mode.KeyDefinitions[KeypadKey.Divide].Command.Execute(null);
                Assert.Equal((6, -2), (letter, sign));   // B, double flat

                // D555 first amendment: the letters are drawn smaller than the signs …
                double Size(KeypadKey k) => ((System.Windows.Controls.TextBlock)mode.KeyDefinitions[k].Content).FontSize;
                foreach (var k in new[] { KeypadKey.Num8, KeypadKey.Num9, KeypadKey.Num4, KeypadKey.Num5, KeypadKey.Num6, KeypadKey.Num2, KeypadKey.Num3 })
                    Assert.Equal(20.0, Size(k));
                Assert.Equal(28.0, Size(KeypadKey.Num1));

                // … and the selected note's letter key is lit: nothing with no note selected,
                // the key of the letter the note is written on with one.
                Assert.NotNull(mode.LitKeys);
                Assert.Empty(mode.LitKeys!());
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                var n = NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, 0, 69, new MetricLength(4), 90, Ch)!;
                (int Letter, int? Accidental) written = (5, null);
                vm.WrittenNameOfNote = _ => written;
                vm.SelectedNote = n;
                Assert.Equal(new[] { KeypadKey.Num8 }, mode.LitKeys!());   // A
                written = (3, null);
                Assert.Equal(new[] { KeypadKey.Num2 }, mode.LitKeys!());   // F
                Assert.Equal(new[] { KeypadKey.Num2 }, vm.ChordKeypadLitKeys);   // a palette change keeps it lit

                // D555 second amendment: the accidental applied to it lights its key too.
                KeypadKey[] Lit() => mode.LitKeys!().OrderBy(k => k).ToArray();
                KeypadKey[] Keys(params KeypadKey[] keys) => keys.OrderBy(k => k).ToArray();
                written = (3, 1);
                Assert.Equal(Keys(KeypadKey.Num2, KeypadKey.Num7), Lit());       // F sharp
                written = (6, -1);
                Assert.Equal(Keys(KeypadKey.Num9, KeypadKey.Num1), Lit());       // B flat
                written = (6, 2);
                Assert.Equal(Keys(KeypadKey.Num9, KeypadKey.Multiply), Lit());   // B double sharp
                written = (2, -2);
                Assert.Equal(Keys(KeypadKey.Num6, KeypadKey.Divide), Lit());     // E double flat
                written = (3, 0);
                Assert.Equal(Keys(KeypadKey.Num2, KeypadKey.Subtract), Lit());   // F natural

                vm.SelectedNote = null;
                Assert.Empty(mode.LitKeys!());
            });
        }

        [Fact]
        public void A_selected_notes_letter_and_accidental_are_the_ones_the_Notation_writes_it_with()
        {
            RunOnStaThread(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                var measures = c.Measures.ToList();
                var b = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 59, new MetricLength(4), 90, Ch)!;
                var plain = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 64, new MetricLength(4), 90, Ch)!;
                var d = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 62, new MetricLength(4), 90, Ch)!;
                var f = NotePlacement.PlaceNote(measures, c.ChannelCount, 3 * Q, 65, new MetricLength(4), 90, Ch)!;
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                lane.SelectEvents(new[] { b });
                lane.ApplyAccidental(2);    // B double sharp: sounds as C sharp, written on B
                lane.SelectEvents(new[] { d });
                lane.ApplyAccidental(-1);   // D flat
                lane.SelectEvents(new[] { f });
                lane.ApplyAccidental(0);    // a natural given by hand to an F that needed none

                Assert.Equal((6, (int?)2), lane.WrittenNameOf(b));        // B, double sharp
                Assert.Equal((1, (int?)-1), lane.WrittenNameOf(d));       // D, flat
                Assert.Equal((3, (int?)null), lane.WrittenNameOf(f));     // F: no natural sign is written, none applied (D555 third amendment)
                Assert.Equal((2, (int?)null), lane.WrittenNameOf(plain)); // E, no accidental (C major)
            });
        }

        [Fact]
        public void A_natural_is_applied_only_where_a_natural_sign_is_written()
        {
            // D555 third amendment (his report 2026-11-30): in B flat major an F given a sharp
            // and then a natural kept the natural key lit, though no natural sign is written.
            RunOnStaThread(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
                c.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(6, -1, "Major")));   // B flat major
                var measures = c.Measures.ToList();
                ulong bar2 = measures[1].StartTime;
                var f = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 65, new MetricLength(4), 90, Ch)!;
                var e = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 64, new MetricLength(4), 90, Ch)!;
                var bFlat = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 70, new MetricLength(4), 90, Ch)!;
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                Assert.Equal((6, (int?)-1), lane.WrittenNameOf(bFlat));   // the key's own flat is shown ("The keypad should show implicit accidentals")

                // His steps: sharp, then natural, on an F the key leaves unaltered.
                lane.SelectEvents(new[] { f });
                lane.ApplyAccidental(1);
                Assert.Equal((3, (int?)1), lane.WrittenNameOf(f));          // F sharp
                lane.ApplyAccidental(0);
                Assert.Equal(65, f.MidiNoteNum);
                Assert.Equal((3, (int?)null), lane.WrittenNameOf(f));       // F: the natural is implicit
                Assert.Equal((2, (int?)0), lane.WrittenNameOf(e));          // E natural against the key's E flat

                // A sharp written earlier in the bar on the same letter in the same octave:
                // the next F there is written with a natural sign, the one after it with none,
                // and an F an octave higher with none.
                var sharp = NotePlacement.PlaceNote(measures, c.ChannelCount, bar2, 65, new MetricLength(4), 90, Ch)!;
                var next = NotePlacement.PlaceNote(measures, c.ChannelCount, bar2 + Q, 65, new MetricLength(4), 90, Ch)!;
                var third = NotePlacement.PlaceNote(measures, c.ChannelCount, bar2 + 2 * Q, 65, new MetricLength(4), 90, Ch)!;
                var higher = NotePlacement.PlaceNote(measures, c.ChannelCount, bar2 + 3 * Q, 77, new MetricLength(4), 90, Ch)!;
                lane.SelectEvents(new[] { sharp });
                lane.ApplyAccidental(1);
                Assert.Equal((3, (int?)1), lane.WrittenNameOf(sharp));
                Assert.Equal((3, (int?)0), lane.WrittenNameOf(next));       // takes the sharp back
                Assert.Equal((3, (int?)null), lane.WrittenNameOf(third));   // the natural before it still holds
                Assert.Equal((3, (int?)null), lane.WrittenNameOf(higher));  // another octave: no sign

                // A second F sharp right after the first carries no sign in the score, and its
                // sharp is shown all the same; the F after the two then takes the sharp back.
                lane.SelectEvents(new[] { next });
                lane.ApplyAccidental(1);
                Assert.Equal(66, next.MidiNoteNum);
                Assert.Equal((3, (int?)1), lane.WrittenNameOf(next));
                Assert.Equal((3, (int?)0), lane.WrittenNameOf(third));

                // Both sharps taken off again, the second first: it then takes the first's
                // sharp back; with the first natural too, no F of the bar carries a sign.
                lane.ApplyAccidental(0);
                Assert.Equal((3, (int?)0), lane.WrittenNameOf(next));
                lane.SelectEvents(new[] { sharp });
                lane.ApplyAccidental(0);
                Assert.Equal((3, (int?)null), lane.WrittenNameOf(sharp));
                Assert.Equal((3, (int?)null), lane.WrittenNameOf(next));
                Assert.Equal((3, (int?)null), lane.WrittenNameOf(third));
            });
        }

        [Fact]
        public void The_key_lit_for_a_note_selected_alone_turns_its_accidental_off()
        {
            // D555 fourth amendment (his order 2026-11-30): "clicking the highlighted flat key
            // should turn the flat off; since we're in B-flat major, we will need a natural
            // sign there both in the score and notation and a highlighted natural".
            RunOnStaThread(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
                c.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(6, -1, "Major")));   // B flat major
                var measures = c.Measures.ToList();
                ulong bar2 = measures[1].StartTime;
                var b = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 70, new MetricLength(4), 90, Ch)!;
                var d = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 62, new MetricLength(4), 90, Ch)!;
                var b2 = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 70, new MetricLength(4), 90, Ch)!;
                var b3 = NotePlacement.PlaceNote(measures, c.ChannelCount, 3 * Q, 70, new MetricLength(4), 90, Ch)!;
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                // His example: the key signature's flat is lit; pressed, it leaves B natural,
                // which the Notation draws with a natural sign (the key alters B).
                lane.SelectEvents(new[] { b });
                Assert.Equal((6, (int?)-1), lane.WrittenNameOf(b));
                Assert.Equal(1, lane.ApplyAccidental(-1));
                Assert.Equal(71, b.MidiNoteNum);
                Assert.Equal((6, (int?)0), lane.WrittenNameOf(b));
                var letters = StaffLetterMap.Resolve(c, Ch, b.AbsoluteStartTime);
                var drawn = Zylafaun.Services.Notation.CompositionToAlphaTab.WrittenPitch(b, 71, letters);
                Assert.Equal((6, 0), (drawn.Letter, drawn.Offset));
                Assert.NotEqual(0, letters.AlterationOf(6));   // so the Notation forces the natural sign

                // The lit natural pressed: the natural is off, and B is the key's B flat again.
                Assert.Equal(1, lane.ApplyAccidental(0));
                Assert.Equal(70, b.MidiNoteNum);
                Assert.Equal((6, (int?)-1), lane.WrittenNameOf(b));

                // A flat written by hand on a letter the key leaves alone: on, then off.
                lane.SelectEvents(new[] { d });
                lane.ApplyAccidental(-1);
                Assert.Equal(61, d.MidiNoteNum);
                Assert.Equal((1, (int?)-1), lane.WrittenNameOf(d));
                lane.ApplyAccidental(-1);
                Assert.Equal(62, d.MidiNoteNum);
                Assert.Equal((1, (int?)null), lane.WrittenNameOf(d));

                // A group lights no key, so the flat key writes flats as before: nothing is turned off.
                lane.SelectEvents(new ChannelEvent[] { b2, b3 });
                lane.ApplyAccidental(-1);
                Assert.Equal(70, b2.MidiNoteNum);
                Assert.Equal(70, b3.MidiNoteNum);

                // Nor when another lane holds a selection too (the view passes that on).
                lane.SelectEvents(new[] { b2 });
                lane.ApplyAccidental(-1, selectedAlone: false);
                Assert.Equal(70, b2.MidiNoteNum);

                // A natural that takes back a sharp written earlier in the bar: pressed while
                // lit, it is off and the note is that F sharp again.
                var sharp = NotePlacement.PlaceNote(measures, c.ChannelCount, bar2, 65, new MetricLength(4), 90, Ch)!;
                var next = NotePlacement.PlaceNote(measures, c.ChannelCount, bar2 + Q, 65, new MetricLength(4), 90, Ch)!;
                lane.SelectEvents(new[] { sharp });
                lane.ApplyAccidental(1);
                lane.SelectEvents(new[] { next });
                Assert.Equal((3, (int?)0), lane.WrittenNameOf(next));
                lane.ApplyAccidental(0);
                Assert.Equal(66, next.MidiNoteNum);
                Assert.Equal((3, (int?)1), lane.WrittenNameOf(next));
            });
        }

        [Fact]
        public void Under_a_key_signature_the_keys_own_sharp_is_shown_and_a_natural_against_it()
        {
            RunOnStaThread(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                c.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(7, "Major")));   // G major
                var measures = c.Measures.ToList();
                var keysSharp = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 66, new MetricLength(4), 90, Ch)!;
                var fNatural = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 65, new MetricLength(4), 90, Ch)!;
                var fSharp = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 66, new MetricLength(4), 90, Ch)!;
                var g = NotePlacement.PlaceNote(measures, c.ChannelCount, 3 * Q, 67, new MetricLength(4), 90, Ch)!;
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                Assert.Equal((3, (int?)1), lane.WrittenNameOf(keysSharp));      // the key's own sharp is shown (implicit)
                Assert.Equal((3, (int?)0), lane.WrittenNameOf(fNatural));       // F, natural against the key
                Assert.Equal((3, (int?)1), lane.WrittenNameOf(fSharp));         // the sharp written again after the natural
                Assert.Equal((4, (int?)null), lane.WrittenNameOf(g));           // G, nothing written
            });
        }

        private static List<ChannelEvent> Events(Composition c)
            => c.Measures.SelectMany(m => m.GetChannelBar(Ch)!.Events)
                .Where(e => EventKindChange.KindOf(e) != null)
                .OrderBy(e => e.AbsoluteStartTime).ToList();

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

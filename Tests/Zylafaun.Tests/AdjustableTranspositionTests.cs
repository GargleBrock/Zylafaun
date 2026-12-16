using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D577 (his order 2026-12-12): the transposition behind the strip of numbers over the
    /// keyboard, with no window. "it transposes the selected notes. If no notes are selected, it
    /// transposes all notes", by scale degrees or by semitones. Every number counts from the
    /// pitches at 0, and 0 gives them back with their spelling and ties.
    /// </summary>
    public class AdjustableTranspositionTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static Composition Piece(params int[][] voices)
        {
            var c = new Composition(surfaceChannelCount: Math.Max(1, voices.Length), initialMeasureCount: 4);
            for (int v = 0; v < voices.Length; v++)
                for (int i = 0; i < voices[v].Length; i++)
                    NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, (ulong)i * Q, voices[v][i], new MetricLength(4), 90, v + 1);
            return c;
        }

        private static List<ZyNote> Notes(Composition c, int channel) => c.Measures
            .SelectMany(m => m.GetChannelBar(channel)!.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();

        private static int[] Pitches(Composition c, int channel) => Notes(c, channel).Select(n => n.MidiNoteNum).ToArray();

        private static AdjustableTransposition? Begin(Composition c, TranspositionUnit unit, params ChannelEvent[] selected)
            => AdjustableTransposition.Begin(c.Measures.ToList(), selected, unit,
                (channel, at) => AdjustableTransposition.PlaceIn(c, channel, at));

        private static void Declare(Composition c, int tonic, string mode)
            => c.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(tonic, mode)));

        [Fact]
        public void With_nothing_selected_every_note_of_every_voice_moves()
        {
            var c = Piece(new[] { 60, 64, 67 }, new[] { 48, 52 });
            var t = Begin(c, TranspositionUnit.Semitones)!;
            Assert.Equal(5, t.NoteCount);
            Assert.True(t.SetValue(3));
            Assert.Equal(new[] { 63, 67, 70 }, Pitches(c, 1));
            Assert.Equal(new[] { 51, 55 }, Pitches(c, 2));
            Assert.Equal(new[] { 1, 2 }, t.Channels.OrderBy(x => x));
        }

        [Fact]
        public void With_notes_selected_only_they_move_and_a_rest_alone_counts_as_none_selected()
        {
            var c = Piece(new[] { 60, 64, 67 }, new[] { 48, 52 });
            var e = Notes(c, 1)[1];
            var t = Begin(c, TranspositionUnit.Semitones, e)!;
            t.SetValue(-2);
            Assert.Equal(new[] { 60, 62, 67 }, Pitches(c, 1));
            Assert.Equal(new[] { 48, 52 }, Pitches(c, 2));
            Assert.True(e.AlteredByUser);
            Assert.False(Notes(c, 1)[0].AlteredByUser);

            var rest = c.Measures.SelectMany(m => m.GetChannelBar(1)!.Events).First(x => x is ZyRest or ZyArtifact);
            Assert.Equal(5, Begin(c, TranspositionUnit.Semitones, rest)!.NoteCount);
        }

        [Fact]
        public void Every_number_counts_from_the_pitches_at_0_and_0_gives_them_back()
        {
            var c = Piece(new[] { 60, 61, 66, 70, 59 });
            Declare(c, 0, "Major");
            var before = Notes(c, 1).Select(n => (n.MidiNoteNum, n.Notated, n.Accidental, n.IsSpellingManual, n.AlteredByUser)).ToList();
            foreach (var unit in new[] { TranspositionUnit.ScaleDegrees, TranspositionUnit.Semitones })
            {
                var straight = Begin(c, unit)!;
                straight.SetValue(5);
                var at5 = Pitches(c, 1);
                straight.SetValue(0);

                var t = Begin(c, unit)!;
                foreach (int n in new[] { 1, 2, 3, -4, 4, 5 }) t.SetValue(n);
                Assert.Equal(at5, Pitches(c, 1));
                t.SetValue(0);
                Assert.Equal(before, Notes(c, 1).Select(n => (n.MidiNoteNum, n.Notated, n.Accidental, n.IsSpellingManual, n.AlteredByUser)).ToList());
            }
        }

        [Fact]
        public void Degrees_are_counted_in_the_key_and_in_the_mode()
        {
            var c = Piece(new[] { 60, 64, 67, 71 });
            Declare(c, 0, "Major");
            Begin(c, TranspositionUnit.ScaleDegrees)!.SetValue(1);
            Assert.Equal(new[] { 62, 65, 69, 72 }, Pitches(c, 1));     // C E G B -> D F A C

            var phrygian = Piece(new[] { 64, 65, 69 });
            Declare(phrygian, 4, "Phrygian");
            Begin(phrygian, TranspositionUnit.ScaleDegrees)!.SetValue(2);
            Assert.Equal(new[] { 67, 69, 72 }, Pitches(phrygian, 1));  // E F A -> G A C
        }

        [Fact]
        public void Seven_degrees_are_an_octave_exactly_B_natural_and_F_sharp_in_Dorian_included()
        {
            var c = Piece(new[] { 62, 71, 69, 66, 70 });               // D B A F# Bb
            Declare(c, 2, "Dorian");
            var spelled = Notes(c, 1).Select(n => (n.Notated.Letter, n.Notated.AccidentalSemitones, n.Notated.Octave)).ToList();
            var t = Begin(c, TranspositionUnit.ScaleDegrees)!;
            t.SetValue(7);
            Assert.Equal(new[] { 74, 83, 81, 78, 82 }, Pitches(c, 1));
            Assert.Equal(spelled.Select(s => (s.Letter, s.AccidentalSemitones, s.Octave + 1)),
                Notes(c, 1).Select(n => (n.Notated.Letter, n.Notated.AccidentalSemitones, n.Notated.Octave)));
            t.SetValue(-7);
            Assert.Equal(new[] { 50, 59, 57, 54, 58 }, Pitches(c, 1));
        }

        [Fact]
        public void A_neighbour_the_mode_respells_gets_its_pitch_back()
        {
            // Dorian, G B A with only the G selected: down one degree it is F beside B, and the mode's
            // rule (D142) makes the B flat, though it was not selected. The next number undoes that.
            var c = Piece(new[] { 67, 71, 69 });
            Declare(c, 2, "Dorian");
            var before = Pitches(c, 1);
            var t = Begin(c, TranspositionUnit.ScaleDegrees, Notes(c, 1)[0])!;
            t.SetValue(-1);                                             // F beside B: the tritone the rule removes
            Assert.Equal(new[] { 65, 70, 69 }, Pitches(c, 1));
            Assert.False(Notes(c, 1)[1].AlteredByUser);                 // not the user's change
            t.SetValue(-2);                                             // E beside B: B is B natural again
            Assert.Equal(new[] { 64, 71, 69 }, Pitches(c, 1));
            t.SetValue(0);
            Assert.Equal(before, Pitches(c, 1));
        }

        [Fact]
        public void With_no_key_or_mode_declared_degrees_fall_to_semitones_and_say_so()
        {
            var c = Piece(new[] { 60, 64 });
            if (AdjustableTransposition.PlaceIn(c, 1, 0).Scale != null) Declare(c, 0, "WholeTone");
            var t = Begin(c, TranspositionUnit.ScaleDegrees)!;
            Assert.Equal(TranspositionUnit.Semitones, t.Unit);
            t.SetValue(1);
            Assert.Equal(new[] { 61, 65 }, Pitches(c, 1));
        }

        [Fact]
        public void Semitones_with_no_key_are_written_sharp_going_up_and_flat_going_down()
        {
            var c = Piece(new[] { 60 });
            Assert.False(AdjustableTransposition.PlaceIn(c, 1, 0).KeySignatureInForce);
            var t = Begin(c, TranspositionUnit.Semitones)!;
            t.SetValue(1);
            Assert.Equal((0, 1), (Notes(c, 1)[0].Notated.Letter, Notes(c, 1)[0].Notated.AccidentalSemitones));    // C sharp
            t.SetValue(-2);
            Assert.Equal((6, -1), (Notes(c, 1)[0].Notated.Letter, Notes(c, 1)[0].Notated.AccidentalSemitones));   // B flat
        }

        [Fact]
        public void The_numbers_stop_where_a_note_would_leave_the_piano()
        {
            var c = Piece(new[] { 30, 100 });
            var t = Begin(c, TranspositionUnit.Semitones)!;
            Assert.Equal((-9, 8), (t.Minimum, t.Maximum));
            t.SetValue(40);
            Assert.Equal(8, t.Value);
            Assert.Equal(new[] { 38, 108 }, Pitches(c, 1));
        }

        [Fact]
        public void A_tied_chain_moves_whole_from_any_of_its_notes_and_counts_as_one()
        {
            var c = Piece(new[] { 60, 60, 60, 64 });
            var n = Notes(c, 1);
            n[0].TiedRight = n[1].TiedLeft = n[1].TiedRight = n[2].TiedLeft = true;
            var t = Begin(c, TranspositionUnit.Semitones, n[1])!;
            Assert.Equal(1, t.NoteCount);
            t.SetValue(2);
            Assert.Equal(new[] { 62, 62, 62, 64 }, Pitches(c, 1));
            Assert.True(n[0].TiedRight && n[1].TiedLeft && n[1].TiedRight && n[2].TiedLeft);
        }

        private static ZyChord Chord(Composition c, ulong start, params int[] pitches)
        {
            var chord = new ZyChord { StartTime = start, MetricChronons = Q, Channel = 1, RootMidiNoteNum = pitches[0] };
            foreach (int p in pitches) chord.AddNote(new ZyNote(start, Q, p, channel: 1));
            c.Measures[0].GetChannelBar(1)!.AddEvent(chord, c);
            return chord;
        }

        [Fact]
        public void A_chord_moves_with_its_root_and_one_tone_selected_alone_moves_alone()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            Declare(c, 0, "Major");
            var chord = Chord(c, 0, 60, 64, 67);
            var t = Begin(c, TranspositionUnit.ScaleDegrees, chord)!;
            t.SetValue(1);
            Assert.Equal(new[] { 62, 65, 69 }, chord.Notes.Select(n => n.MidiNoteNum));   // C major -> D minor
            Assert.Equal(62, chord.RootMidiNoteNum);
            t.SetValue(0);
            Assert.Equal(new[] { 60, 64, 67 }, chord.Notes.Select(n => n.MidiNoteNum));
            Assert.Equal(60, chord.RootMidiNoteNum);

            var alone = Begin(c, TranspositionUnit.Semitones, chord.Notes[1])!;
            Assert.Equal(1, alone.NoteCount);
            alone.SetValue(-1);
            Assert.Equal(new[] { 60, 63, 67 }, chord.Notes.Select(n => n.MidiNoteNum));
            Assert.Equal(60, chord.RootMidiNoteNum);
        }

        [Fact]
        public void A_note_tied_to_one_tone_of_a_chord_is_untied_when_they_part_and_tied_again_when_they_meet()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var chord = Chord(c, 0, 60, 64, 67);
            var after = new ZyNote(Q, Q, 64, channel: 1);
            c.Measures[0].GetChannelBar(1)!.AddEvent(after, c);
            chord.Notes[1].TiedRight = true;
            after.TiedLeft = true;

            var t = Begin(c, TranspositionUnit.Semitones, after)!;
            t.SetValue(1);
            Assert.False(chord.Notes[1].TiedRight || after.TiedLeft);
            t.SetValue(0);
            Assert.True(chord.Notes[1].TiedRight && after.TiedLeft);

            var all = Begin(c, TranspositionUnit.Semitones)!;
            all.SetValue(4);
            Assert.True(chord.Notes[1].TiedRight && after.TiedLeft);
        }

        [Fact]
        public void A_channel_that_is_not_taken_stands_still_and_an_empty_piece_gives_null()
        {
            var c = Piece(new[] { 60 }, new[] { 38 });
            var t = AdjustableTransposition.Begin(c.Measures.ToList(), null, TranspositionUnit.Semitones,
                (channel, at) => AdjustableTransposition.PlaceIn(c, channel, at), channel => channel != 2)!;
            t.SetValue(5);
            Assert.Equal(new[] { 65 }, Pitches(c, 1));
            Assert.Equal(new[] { 38 }, Pitches(c, 2));
            Assert.Null(Begin(Piece(Array.Empty<int>()), TranspositionUnit.Semitones));
        }

        [Fact]
        public void It_knows_whether_the_selection_is_still_the_one_it_was_begun_on()
        {
            var c = Piece(new[] { 60, 64 });
            var n = Notes(c, 1);
            var one = Begin(c, TranspositionUnit.Semitones, n[0])!;
            Assert.True(one.WasBegunOn(new ChannelEvent[] { n[0] }));
            Assert.False(one.WasBegunOn(new ChannelEvent[] { n[1] }));
            Assert.False(one.WasBegunOn(null));
            Assert.True(Begin(c, TranspositionUnit.Semitones)!.WasBegunOn(Array.Empty<ChannelEvent>()));
        }

        /// <summary>The key signature written in an asset's own bars governs there.</summary>
        [Fact]
        public void In_an_asset_the_key_written_in_its_bars_gives_the_degrees()
        {
            var w = new InputWorkspace(2);
            w.Measures[0].GetChannelBar(0)!.AddEvent(new ZyNote(0UL, Q, 64, channel: 0));
            MarkerPlacement.PlaceMarker(w.Measures.ToList(), 0, new ZyKeySignature(new KeySignature(0, "Major")), 0);
            var measures = w.Measures.ToList();
            var t = AdjustableTransposition.Begin(measures, null, TranspositionUnit.ScaleDegrees,
                (channel, at) => AdjustableTransposition.PlaceInAsset(measures, PitchContextResolver.NeutralChromatic(), channel, at))!;
            Assert.Equal(TranspositionUnit.ScaleDegrees, t.Unit);
            t.SetValue(1);
            Assert.Equal(65, w.Measures[0].GetChannelBar(0)!.Events.OfType<ZyNote>().Single().MidiNoteNum);
        }
    }
}

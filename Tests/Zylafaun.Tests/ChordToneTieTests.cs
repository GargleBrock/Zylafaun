using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Playback;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D445 second amendment (his "chord note tying", 2026-11-08): with ONE note of a chord
    /// selected by itself (a double-click, D460 first amendment), the keypad's tie keys tie
    /// it to, or untie it from, the same-pitch note touching the chord — a plain note, or
    /// one note of the chord before or after it. Neither chord's own marks change.
    ///
    /// One channel:  chord A (C4 E4 G4), two quarters | chord B (C4 F4 A4), two quarters ||
    /// a plain A4 quarter in the next bar. A and B share C4; B's A4 touches the plain A4.
    /// </summary>
    public class ChordToneTieTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private static (Composition C, ZyChord A, ZyChord B, ZyNote After) Piece(TieFlags chordTie = TieFlags.None)
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            var bar = composition.Measures.First().GetChannelBar(Ch)!;
            ZyChord Put(ulong at, params int[] pitches)
            {
                var chord = new ZyChord { StartTime = at, AbsoluteStartTime = at, MetricChronons = 2 * Q, Channel = Ch };
                foreach (int p in pitches) chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 80 });
                bar.AddEvent(chord, composition);
                return chord;
            }
            var a = Put(0, 60, 64, 67);
            var b = Put(2 * Q, 60, 65, 69);
            var after = NotePlacement.PlaceNote(composition.Measures.ToList(), composition.ChannelCount,
                W, 69, new MetricLength(4), 100, Ch)!;
            return (composition, a, b, after);
        }

        private static ZyNote Tone(ZyChord chord, int midi) => chord.Notes.Single(n => n.MidiNoteNum == midi);

        private static (List<ZyNote> Ordered, List<ZyChord> Chords) Lists(Composition c)
            => (NoteTies.OrderedNotesOnChannel(c.Measures, Ch), NoteTies.OrderedChordsOnChannel(c.Measures, Ch));

        [Fact]
        public void A_chord_tone_is_tied_into_the_same_pitch_tone_of_the_next_chord_and_untied_again()
        {
            var (c, a, b, _) = Piece();
            var (ordered, chords) = Lists(c);
            var aC = Tone(a, 60);
            var bC = Tone(b, 60);

            Assert.True(NoteTies.CanToggleChordTone(a, aC, ordered, TieFlags.Right, chords));
            Assert.False(NoteTies.CanToggleChordTone(a, Tone(a, 64), ordered, TieFlags.Right, chords));   // B holds no E
            Assert.False(NoteTies.CanToggleChordTone(a, aC, ordered, TieFlags.Left, chords));             // nothing before A

            Assert.Equal(NoteTies.TieChange.Tied, NoteTies.ToggleChordTone(a, aC, ordered, TieFlags.Right, chords));
            Assert.True(aC.TiedRight);
            Assert.True(bC.TiedLeft);
            Assert.Equal(TieFlags.None, a.Tie);   // the chords themselves are struck as before
            Assert.Equal(TieFlags.None, b.Tie);
            Assert.All(a.Notes.Concat(b.Notes).Where(n => n.MidiNoteNum != 60), n => Assert.Equal(TieFlags.None, n.Tie));

            // From the later chord's side, the same key on its own edge unties them.
            Assert.True(NoteTies.CanToggleChordTone(b, bC, ordered, TieFlags.Left, chords));
            Assert.Equal(NoteTies.TieChange.Untied, NoteTies.ToggleChordTone(b, bC, ordered, TieFlags.Left, chords));
            Assert.False(aC.TiedRight);
            Assert.False(bC.TiedLeft);
        }

        [Fact]
        public void A_chord_tone_is_tied_into_the_plain_note_after_the_chord()
        {
            var (c, _, b, after) = Piece();
            var (ordered, chords) = Lists(c);
            var bA = Tone(b, 69);

            Assert.Equal(NoteTies.TieChange.Tied, NoteTies.ToggleChordTone(b, bA, ordered, TieFlags.Right, chords));
            Assert.True(bA.TiedRight);
            Assert.True(after.TiedLeft);
            Assert.Equal(TieFlags.None, b.Tie);
        }

        [Fact]
        public void One_voice_carried_from_chord_to_chord_sounds_once_and_the_others_are_struck_again()
        {
            var (c, a, b, _) = Piece();
            var (ordered, chords) = Lists(c);
            NoteTies.ToggleChordTone(a, Tone(a, 60), ordered, TieFlags.Right, chords);

            var sounding = ScheduledPlaybackService.MergeTiedSegments(
                new ChannelEvent[] { a, b }.SoundingNotes());

            var held = Assert.Single(sounding, n => n.MidiNoteNum == 60);
            Assert.Equal(0UL, held.AbsoluteStartTime);
            Assert.Equal(4 * Q, held.MetricChronons);
            Assert.Equal(5, sounding.Count);   // C held, E G then F A struck
        }

        [Fact]
        public void A_chord_held_over_on_that_side_leaves_the_keys_grayed_for_its_tones()
        {
            var (c, a, b, _) = Piece();
            a.Tie = TieFlags.Right;   // the whole chord carries its tie (D386's held chord)
            b.Tie = TieFlags.Left;
            var (ordered, chords) = Lists(c);
            Assert.False(NoteTies.CanToggleChordTone(a, Tone(a, 60), ordered, TieFlags.Right, chords));
            Assert.Equal(NoteTies.TieChange.None, NoteTies.ToggleChordTone(a, Tone(a, 60), ordered, TieFlags.Right, chords));
            Assert.True(Tone(a, 60).TiedRight);   // untouched
        }

        [Fact]
        public void Tying_a_chord_tone_tells_the_notation_tab_to_redraw()
        {
            var (c, a, _, _) = Piece();
            var (ordered, chords) = Lists(c);
            using var relay = new Zylafaun.Services.Notation.CompositionChangeRelay(c.Measures);
            int told = 0;
            relay.ContentChanged += (_, _) => told++;
            NoteTies.ToggleChordTone(a, Tone(a, 60), ordered, TieFlags.Right, chords);
            Assert.True(told > 0, "a tie raised no change");
            told = 0;
            NoteTies.ToggleChordTone(a, Tone(a, 60), ordered, TieFlags.Right, chords);
            Assert.True(told > 0, "an untie raised no change");
        }

        [Fact]
        public void The_keypad_tie_keys_are_live_for_a_chord_tone_selected_by_itself()
        {
            RunOnStaThread(() =>
            {
                var (c, a, b, _) = Piece();
                var vm = new PianoRollViewModel { Composition = c };
                var tieLeft = vm.KeypadMode!.KeyDefinitions[KeypadKey.NumLock].Command;
                var tieRight = vm.KeypadMode.KeyDefinitions[KeypadKey.Num7].Command;

                vm.SelectedChord = a;   // the whole chord: the keys stay grayed
                Assert.False(tieLeft.CanExecute(null));
                Assert.False(tieRight.CanExecute(null));

                vm.SelectedChordTone = (a, Tone(a, 60));
                Assert.True(tieRight.CanExecute(null));
                Assert.False(tieLeft.CanExecute(null));

                vm.SelectedChordTone = (a, Tone(a, 64));
                Assert.False(tieRight.CanExecute(null));

                vm.SelectedChordTone = (b, Tone(b, 60));
                Assert.True(tieLeft.CanExecute(null));

                TieFlags? asked = null;
                vm.SelectedNoteTieRequested += (_, side) => asked = side;
                tieLeft.Execute(null);
                Assert.Equal(TieFlags.Left, asked);

                // Selecting a whole chord or a note lets the tone go.
                vm.SelectedChord = b;
                Assert.Null(vm.SelectedChordTone);
            });
        }

        [Fact]
        public void The_lane_ties_a_chord_tone_and_unties_its_partner_when_the_next_chord_goes()
        {
            RunOnStaThread(() =>
            {
                var (c, a, b, _) = Piece();
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                var aC = Tone(a, 60);
                var bC = Tone(b, 60);

                Assert.True(lane.TryTieChordTone(a, aC, TieFlags.Right));
                Assert.True(aC.TiedRight);
                Assert.True(bC.TiedLeft);

                var other = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { 0 } };
                Assert.False(other.TryTieChordTone(a, aC, TieFlags.Right));   // not its channel

                // B changed to a rest: A's C is no longer tied to anything.
                lane.ChangeEventKinds(new ChannelEvent[] { b }, EventKind.Rest);
                Assert.False(aC.TiedRight);
            });
        }

        [Fact]
        public void A_chord_changed_to_a_rest_unties_the_plain_note_its_tone_was_tied_to()
        {
            // Before 2026-11-08 the change read the tone's own timing, which a chord does not
            // keep, and left the plain note tied to nothing.
            var (c, _, b, after) = Piece();
            var (ordered, chords) = Lists(c);
            NoteTies.ToggleChordTone(b, Tone(b, 69), ordered, TieFlags.Right, chords);
            Assert.True(after.TiedLeft);

            EventKindChange.Change(c.Measures.ToList(), new ChannelEvent[] { b }, EventKind.Rest);
            Assert.False(after.TiedLeft);
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

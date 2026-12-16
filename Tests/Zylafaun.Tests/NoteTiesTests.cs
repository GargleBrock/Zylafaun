using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D431 second amendment (his order 2026-11-03): "If there is a note of the same pitch
    /// immediately to the left of a selected note, the TieLeft button should become enabled.
    /// When clicked, it should tie the selected note to that note that was immediately before
    /// it", and the same to the right with TieRight.
    ///
    /// One bar of quarters on one channel, then the next bar:
    ///   a C4 | b C4 | c E4 | d D4 || e D4 | rest | f D4 | rest
    /// a-b and d-e touch at one pitch (d-e across the bar line); b-c differ in pitch; e-f
    /// have a rest between them.
    /// </summary>
    public class NoteTiesTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private static (Composition C, ZyNote A, ZyNote B, ZyNote Cn, ZyNote D, ZyNote E, ZyNote F) Piece()
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            var measures = composition.Measures.ToList();
            ZyNote Put(ulong at, int midi)
                => NotePlacement.PlaceNote(measures, composition.ChannelCount, at, midi, new MetricLength(4), 100, Ch)!;
            var a = Put(0, 60);
            var b = Put(Q, 60);
            var c = Put(2 * Q, 64);
            var d = Put(3 * Q, 62);
            var e = Put(W, 62);
            var f = Put(W + 2 * Q, 62);
            return (composition, a, b, c, d, e, f);
        }

        private static List<ZyNote> Ordered(Composition c) => NoteTies.OrderedNotesOnChannel(c.Measures, Ch);

        private static TieFlags TieOf(ZyNote n) => n.Tie & TieFlags.Both;

        [Fact]
        public void The_neighbor_is_the_same_pitch_note_touching_on_that_side_and_nothing_else()
        {
            var (c, a, b, cn, d, e, f) = Piece();
            var ordered = Ordered(c);

            Assert.Same(a, NoteTies.Neighbor(b, ordered, TieFlags.Left));
            Assert.Same(b, NoteTies.Neighbor(a, ordered, TieFlags.Right));
            Assert.Null(NoteTies.Neighbor(a, ordered, TieFlags.Left));    // nothing before it
            Assert.Null(NoteTies.Neighbor(b, ordered, TieFlags.Right));   // c is another pitch
            Assert.Null(NoteTies.Neighbor(cn, ordered, TieFlags.Left));
            Assert.Same(d, NoteTies.Neighbor(e, ordered, TieFlags.Left)); // across the bar line
            Assert.Same(e, NoteTies.Neighbor(d, ordered, TieFlags.Right));
            Assert.Null(NoteTies.Neighbor(e, ordered, TieFlags.Right));   // a rest between e and f
            Assert.Null(NoteTies.Neighbor(f, ordered, TieFlags.Left));
        }

        [Fact]
        public void Tying_marks_the_earlier_note_right_and_the_later_left_and_joins_the_chain()
        {
            var (c, a, b, cn, d, e, _) = Piece();
            var ordered = Ordered(c);

            Assert.Equal(NoteTies.TieChange.Tied, NoteTies.Toggle(b, ordered, TieFlags.Left));
            Assert.Equal(TieFlags.Right, TieOf(a));
            Assert.Equal(TieFlags.Left, TieOf(b));
            Assert.Equal(new[] { a, b }, NoteTies.Chain(b, ordered));

            Assert.Equal(NoteTies.TieChange.Tied, NoteTies.Toggle(d, ordered, TieFlags.Right));
            Assert.Equal(TieFlags.Right, TieOf(d));
            Assert.Equal(TieFlags.Left, TieOf(e));

            Assert.Equal(NoteTies.TieChange.None, NoteTies.Toggle(cn, ordered, TieFlags.Left));
            Assert.Equal(TieFlags.None, TieOf(cn));
        }

        /// <summary>His word 2026-11-03: "let's have the keys untie when they're applied to an already tied note".</summary>
        [Fact]
        public void The_same_key_on_a_note_tied_on_that_side_unties_it_from_both_notes()
        {
            var (c, a, b, _, d, e, _) = Piece();
            var ordered = Ordered(c);

            NoteTies.Toggle(b, ordered, TieFlags.Left);
            Assert.True(NoteTies.CanToggle(b, ordered, TieFlags.Left));
            Assert.Equal(NoteTies.TieChange.Untied, NoteTies.Toggle(b, ordered, TieFlags.Left));
            Assert.Equal(TieFlags.None, TieOf(a));
            Assert.Equal(TieFlags.None, TieOf(b));
            Assert.Equal(new[] { b }, NoteTies.Chain(b, ordered));

            // From the other note's side, with the other key: tied, then untied again.
            Assert.Equal(NoteTies.TieChange.Tied, NoteTies.Toggle(a, ordered, TieFlags.Right));
            Assert.Equal(NoteTies.TieChange.Untied, NoteTies.Toggle(a, ordered, TieFlags.Right));
            Assert.Equal(TieFlags.None, TieOf(a));
            Assert.Equal(TieFlags.None, TieOf(b));

            // A tie across the bar line comes off the same way.
            NoteTies.Toggle(e, ordered, TieFlags.Left);
            Assert.Equal(NoteTies.TieChange.Untied, NoteTies.Toggle(d, ordered, TieFlags.Right));
            Assert.Equal(TieFlags.None, TieOf(d));
            Assert.Equal(TieFlags.None, TieOf(e));
        }

        /// <summary>
        /// His report 2026-11-03: the tie changes "do not appear in the notation window. Or
        /// at least they certainly don't appear reliably." The notation tab redraws on its
        /// change relay; a tie, a change in place, must raise it as an added note does.
        /// </summary>
        [Fact]
        public void Tying_and_untying_tell_the_notation_tab_to_redraw()
        {
            var (c, a, b, _, d, e, _) = Piece();
            var ordered = Ordered(c);
            using var relay = new Zylafaun.Services.Notation.CompositionChangeRelay(c.Measures);
            int told = 0;
            relay.ContentChanged += (_, _) => told++;

            NoteTies.Toggle(b, ordered, TieFlags.Left);
            Assert.True(told > 0, "a tie raised no change");

            told = 0;
            NoteTies.Toggle(b, ordered, TieFlags.Left);
            Assert.True(told > 0, "an untie raised no change");

            // Across the bar line both bars are told (and, since D556, the two notes' own
            // tie notices are heard as well, so the count is at least the two bars').
            told = 0;
            NoteTies.Toggle(d, ordered, TieFlags.Right);
            Assert.True(told >= 2, $"both bars should be told, told {told}");

            // A key that can do nothing tells nothing.
            told = 0;
            Assert.Equal(NoteTies.TieChange.None, NoteTies.Toggle(a, ordered, TieFlags.Left));
            Assert.Equal(0, told);
        }

        [Fact]
        public void The_keypad_tie_keys_are_live_only_where_a_tie_can_be_made()
        {
            RunOnStaThread(() =>
            {
                var (c, a, b, cn, _, e, _) = Piece();
                var vm = new PianoRollViewModel { Composition = c };
                var tieLeft = vm.KeypadMode!.KeyDefinitions[KeypadKey.NumLock].Command;
                var tieRight = vm.KeypadMode.KeyDefinitions[KeypadKey.Num7].Command;

                Assert.False(tieLeft.CanExecute(null));   // nothing selected
                Assert.False(tieRight.CanExecute(null));

                vm.SelectedNote = b;
                Assert.True(tieLeft.CanExecute(null));
                Assert.False(tieRight.CanExecute(null));

                vm.SelectedNote = cn;
                Assert.False(tieLeft.CanExecute(null));
                Assert.False(tieRight.CanExecute(null));

                vm.SelectedNote = e;
                Assert.True(tieLeft.CanExecute(null));
                Assert.False(tieRight.CanExecute(null));

                // A press raises the request the view hands to the lane.
                TieFlags? asked = null;
                vm.SelectedNoteTieRequested += (_, side) => asked = side;
                tieLeft.Execute(null);
                Assert.Equal(TieFlags.Left, asked);

                // Tied on a side, the key there stays live, to untie it.
                NoteTies.Toggle(b, NoteTies.OrderedNotesOnChannel(c.Measures, Ch), TieFlags.Left);
                vm.SelectedNote = a;
                Assert.True(tieRight.CanExecute(null));
                Assert.False(tieLeft.CanExecute(null));
            });
        }

        [Fact]
        public void The_lane_ties_the_selected_note_when_the_key_is_pressed()
        {
            RunOnStaThread(() =>
            {
                var (c, a, b, _, _, _, _) = Piece();
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                Assert.True(lane.TryTieNote(b, TieFlags.Left));            // the lane holds b
                Assert.Equal(TieFlags.Right, TieOf(a));
                Assert.Equal(TieFlags.Left, TieOf(b));

                Assert.True(lane.TryTieNote(b, TieFlags.Left));            // again: untied
                Assert.Equal(TieFlags.None, TieOf(a));
                Assert.Equal(TieFlags.None, TieOf(b));

                var other = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { 0 } };
                Assert.False(other.TryTieNote(b, TieFlags.Left));          // not its channel
            });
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

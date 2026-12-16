using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Notation;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D561 (his order 2026-12-01: "Group selection has not been implemented in the notation
    /// window yet. Do that"): the parts that need no window — the selection set that says when
    /// it changes, the view-model's group, a lane taking a group from another window, and a
    /// chord's drawn tones known as the chord.
    /// </summary>
    public class GroupSelectionTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        // One channel, one bar: C4 D4 quarters, then the chord E4 G4 C5 for a half.
        private static (Composition C, ZyNote First, ZyNote Second, ZyChord Chord) Piece()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var measures = c.Measures.ToList();
            var first = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 90, Ch)!;
            var second = NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 62, new MetricLength(4), 90, Ch)!;
            var bar = c.Measures[0].GetChannelBar(Ch)!;
            foreach (var leftover in bar.Events.Where(e => e.StartTime >= 2 * Q).ToList()) bar.RemoveEvent(leftover);
            var chord = new ZyChord { StartTime = 2 * Q, AbsoluteStartTime = 2 * Q, MetricChronons = 2 * Q, Channel = Ch };
            foreach (int p in new[] { 64, 67, 72 }) chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 80 });
            bar.AddEvent(chord, c);
            return (c, first, second, chord);
        }

        [Fact]
        public void The_selection_set_says_when_it_changes_and_only_then()
        {
            var set = new SelectedEventSet();
            int told = 0;
            set.Changed += () => told++;
            var a = new ZyNote { MidiNoteNum = 60 };
            var b = new ZyRest();

            Assert.True(set.Add(a));
            Assert.False(set.Add(a));
            Assert.True(set.Add(b));
            Assert.Equal(2, told);
            Assert.Equal(2, set.Count);
            Assert.True(set.Remove(a));
            Assert.False(set.Remove(a));
            Assert.Equal(3, told);
            set.Clear();
            set.Clear();
            Assert.Equal(4, told);
            Assert.Empty(set);
        }

        [Fact]
        public void With_no_piano_roll_the_view_model_holds_the_group_itself() => RunOnStaThread(() =>
        {
            var (c, first, second, chord) = Piece();
            var vm = new PianoRollViewModel { Composition = c };

            vm.SelectEvents(new ChannelEvent[] { first }, additive: false);
            Assert.Same(first, vm.SelectedNote);
            Assert.Same(first, Assert.Single(vm.SelectedEvents));

            vm.SelectEvents(new ChannelEvent[] { second, chord }, additive: true);
            Assert.Equal(3, vm.SelectedEvents.Count);
            Assert.Contains(chord, vm.SelectedEvents);

            // A selection made another way (a note set alone) takes the group's place.
            vm.SelectedNote = second;
            Assert.Same(second, Assert.Single(vm.SelectedEvents));

            vm.SelectEvents(new ChannelEvent[] { chord }, additive: false);
            Assert.Same(chord, Assert.Single(vm.SelectedEvents));
            Assert.Null(vm.SelectedNote);

            vm.SelectEvents(Array.Empty<ChannelEvent>(), additive: false);
            Assert.Empty(vm.SelectedEvents);
            Assert.Null(vm.SelectedNote);
            Assert.Null(vm.SelectedRest);
        });

        [Fact]
        public void With_a_piano_roll_the_group_is_the_rolls_and_is_asked_of_it() => RunOnStaThread(() =>
        {
            var (c, first, second, _) = Piece();
            var vm = new PianoRollViewModel { Composition = c };
            var held = new List<ChannelEvent>();
            (IReadOnlyList<ChannelEvent> Events, bool Additive)? asked = null;
            vm.SelectedEventsSource = () => held;
            vm.SelectEventsRequested = (events, additive) => { asked = (events, additive); held.AddRange(events); return true; };
            var notices = new List<string?>();
            vm.PropertyChanged += (_, e) => notices.Add(e.PropertyName);

            vm.SelectEvents(new ChannelEvent[] { first, second }, additive: true);
            Assert.True(asked?.Additive);
            Assert.Equal(2, asked!.Value.Events.Count);
            Assert.Equal(new ChannelEvent[] { first, second }, vm.SelectedEvents);
            Assert.Contains(nameof(PianoRollViewModel.SelectedEvents), notices);
        });

        [Fact]
        public void A_lane_takes_a_group_from_another_window_on_its_own_channels_only()
        {
            RunOnStaThread(() =>
            {
                var (c, first, second, chord) = Piece();
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                var elsewhere = new ZyNote { MidiNoteNum = 70, Channel = Ch + 5 };

                Assert.Equal(2, lane.SelectFromAnotherSurface(new ChannelEvent[] { first, elsewhere, chord }, additive: false));
                Assert.Equal(2, lane.SelectedEvents.Count);
                Assert.Contains(first, lane.SelectedEvents);
                Assert.Contains(chord, lane.SelectedEvents);

                Assert.Equal(1, lane.SelectFromAnotherSurface(new ChannelEvent[] { second }, additive: true));
                Assert.Equal(3, lane.SelectedEvents.Count);

                lane.SelectFromAnotherSurface(new ChannelEvent[] { second }, additive: false);
                Assert.Same(second, Assert.Single(lane.SelectedEvents));

                lane.SelectFromAnotherSurface(Array.Empty<ChannelEvent>(), additive: false);
                Assert.Empty(lane.SelectedEvents);
            });
        }

        [Fact]
        public void Every_drawn_tone_of_a_chord_stands_for_the_chord()
        {
            var (c, first, _, chord) = Piece();
            var map = new NotationBuildMap();
            CompositionToAlphaTab.Build(c.Measures.ToList(), new[] { Ch }, "", null, map);

            var tones = map.NotesForEvent(chord);
            Assert.Equal(3, tones.Count);
            Assert.All(tones, t => Assert.Same(chord, map.SelectableEventOf(t)));
            Assert.Equal(new[] { 64, 67, 72 }, tones.Select(t => (int)t.RealValue).OrderBy(v => v).ToArray());

            var drawnFirst = Assert.Single(map.NotesForEvent(first));
            Assert.Same(first, map.SelectableEventOf(drawnFirst));
        }
    }
}

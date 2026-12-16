using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His reports 2026-11-22: "Tuplet members cannot be converted to rests or artifacts" (D542)
    /// and "Decompose isn't working on rests" (D439 second amendment). Measured first: the quarter
    /// rest key on a quarter-note-triplet member wrote a plain quarter rest, half again the
    /// member's length, which ate into the next member and stripped its tuplet marking; the Event
    /// Data window's conversion left the new rest with no written value; under Decompose a key
    /// on a selected rest retyped it, and every edit's rest merge (D497) would have joined the
    /// pieces again.
    /// </summary>
    public class TupletRestKeysAndRestDecomposeTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        /// <summary>A 4/4 bar: a quarter-note triplet on beats 1-2 (C, D, E), then a half note F.</summary>
        private static (Composition c, ChannelBar bar, ZyNote[] members, NoteChannelLane lane) TripletBar()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var measures = c.Measures.ToList();
            var trip = new MetricLength(4, 0, 3, 2);
            var a = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, trip, 100, Ch)!;
            var b = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q / 3, 62, trip, 100, Ch)!;
            var d = NotePlacement.PlaceNote(measures, c.ChannelCount, 4 * Q / 3, 64, trip, 100, Ch)!;
            NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 65, new MetricLength(2), 100, Ch);
            var measure = measures[0];
            var bar = measure.GetChannelBar(Ch)!;
            TupletGroups.Place(bar, measure.StartTime, measure.MeasureNumber, 0, 2 * Q, 3, 2, c);
            TupletGroups.NotateMembers(bar);
            var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
            return (c, bar, new[] { a, b, d }, lane);
        }

        private static ChannelEvent At(ChannelBar bar, ulong start)
            => bar.Events.Single(e => TupletGroups.IsMemberKind(e) && e.AbsoluteStartTime == start);

        [Theory]
        [InlineData(RowStreamMode.Overwrite)]
        [InlineData(RowStreamMode.Decompose)]
        [InlineData(RowStreamMode.Resize)]
        [InlineData(RowStreamMode.Insert)]
        public void The_quarter_rest_key_turns_a_quarter_triplet_member_into_a_rest_of_its_own_length(RowStreamMode mode)
        {
            RunOnSta(() =>
            {
                PianoRollStreamModeSetting.TestOverride = mode;
                try
                {
                    var (_, bar, m, lane) = TripletBar();
                    // The lane's own route (the view sends a member's rest key here under every entry).
                    Assert.True(lane.TryReplaceNoteFrontWithRest(m[1], new MetricLength(4), artifact: false));

                    var rest = Assert.IsType<ZyRest>(At(bar, 2 * Q / 3));
                    Assert.Equal(2 * Q / 3, rest.MetricChronons);
                    Assert.Equal(4, rest.Notated.BaseNote);
                    Assert.Equal(3, rest.Notated.Tuplet);
                    // The group stands, three members in the time of two; the last member untouched.
                    var group = Assert.Single(TupletGroups.GroupsIn(bar));
                    Assert.Equal(3, group.Members.Count);
                    Assert.Same(m[2], At(bar, 4 * Q / 3));
                    Assert.Equal(2 * Q / 3, m[2].MetricChronons);
                    Assert.Equal(3, m[2].Notated.Tuplet);
                    Assert.Equal(2 * Q, group.Close.AbsoluteStartTime - group.Open.AbsoluteStartTime);
                }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
            });
        }

        [Fact]
        public void A_shorter_artifact_key_takes_the_members_front_and_the_rest_of_it_stays_a_note()
        {
            RunOnSta(() =>
            {
                PianoRollStreamModeSetting.TestOverride = RowStreamMode.Overwrite;
                try
                {
                    var (_, bar, m, lane) = TripletBar();
                    // The eighth key inside the triplet: a third of a quarter.
                    Assert.True(lane.TryReplaceNoteFrontWithRest(m[0], new MetricLength(8), artifact: true));
                    var artifact = Assert.IsType<ZyArtifact>(At(bar, 0));
                    Assert.Equal(Q / 3, artifact.MetricChronons);
                    var remainder = Assert.IsType<ZyNote>(At(bar, Q / 3));
                    Assert.Equal(60, remainder.MidiNoteNum);
                    Assert.Equal(Q / 3, remainder.MetricChronons);
                    Assert.Equal(8, remainder.Notated.BaseNote);
                    Assert.Equal(3, remainder.Notated.Tuplet);
                    Assert.Equal(4, Assert.Single(TupletGroups.GroupsIn(bar)).Members.Count);
                }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
            });
        }

        [Fact]
        public void A_rest_that_would_run_past_the_end_of_its_tuplet_is_refused()
        {
            RunOnSta(() =>
            {
                PianoRollStreamModeSetting.TestOverride = RowStreamMode.Overwrite;
                try
                {
                    var (_, bar, m, lane) = TripletBar();
                    int before = bar.Events.Count;
                    // A dotted quarter inside the triplet is one quarter: from the last member it
                    // would run a third of a quarter past the group's end.
                    var dottedQuarter = new MetricLength(4, 1);
                    Assert.True(lane.TryReplaceNoteFrontWithRest(m[2], dottedQuarter, artifact: false));
                    Assert.Same(m[2], At(bar, 4 * Q / 3));
                    Assert.Equal(before, bar.Events.Count);

                    // From the first member it fits: the rest covers the first member and the front
                    // of the second, whose tail stays a note.
                    Assert.True(lane.TryReplaceNoteFrontWithRest(m[0], dottedQuarter, artifact: false));
                    var rest = Assert.IsType<ZyRest>(At(bar, 0));
                    Assert.Equal(Q, rest.MetricChronons);
                    Assert.Equal(4, rest.Notated.BaseNote);
                    Assert.Equal(1, rest.Notated.Dots);
                    Assert.Equal(3, rest.Notated.Tuplet);
                    var tail = Assert.IsType<ZyNote>(At(bar, Q));
                    Assert.Equal(Q / 3, tail.MetricChronons);
                }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
            });
        }

        /// <summary>A 4/4 bar: an eighth-note triplet on beat 1 (three in the time of one quarter), then a quarter and a half.</summary>
        private static (ChannelBar bar, ZyNote[] members, NoteChannelLane lane) EighthTripletBar()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var measures = c.Measures.ToList();
            var trip = new MetricLength(8, 0, 3, 2);
            var a = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, trip, 100, Ch)!;
            var b = NotePlacement.PlaceNote(measures, c.ChannelCount, Q / 3, 62, trip, 100, Ch)!;
            var d = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q / 3, 64, trip, 100, Ch)!;
            NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 65, new MetricLength(4), 100, Ch);
            NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 67, new MetricLength(2), 100, Ch);
            var measure = measures[0];
            var bar = measure.GetChannelBar(Ch)!;
            TupletGroups.Place(bar, measure.StartTime, measure.MeasureNumber, 0, Q, 3, 2, c);
            TupletGroups.NotateMembers(bar);
            var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
            return (bar, new[] { a, b, d }, lane);
        }

        // ── D542 second amendment (his words 2026-11-22): "The replacement should only happen if
        // all the notes in [the] tuplet are selected and the selected note length, or rest length,
        // or artifact length, matches the total tuplet length. The other way of removing a tuplet
        // should be by selecting all the notes in the tuplet and then selecting the brace." ──

        [Fact]
        public void With_one_member_selected_the_quarter_rest_key_does_not_replace_the_tuplet()
        {
            RunOnSta(() =>
            {
                PianoRollStreamModeSetting.TestOverride = RowStreamMode.Overwrite;
                try
                {
                    var (bar, m, lane) = EighthTripletBar();
                    // One member selected is no whole tuplet: the whole-tuplet route declines.
                    SelectedOf(lane).Add(m[1]);
                    Assert.Null(lane.SelectedWholeTuplet());
                    Assert.False(lane.TryReplaceSelectedTuplet(new MetricLength(4), PianoRollViewModel.RestKeyTarget.Rest));

                    // The one-note route reads the key inside the triplet (D542): from the middle
                    // member it runs to the group's end, and the triplet's brace stands.
                    Assert.True(lane.TryReplaceNoteFrontWithRest(m[1], new MetricLength(4), artifact: false));
                    Assert.Equal(2, bar.Events.OfType<ZyTuplet>().Count());
                    var rest = Assert.IsType<ZyRest>(At(bar, Q / 3));
                    Assert.Equal(2 * Q / 3, rest.MetricChronons);
                }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
            });
        }

        [Theory]
        [InlineData(PianoRollViewModel.RestKeyTarget.Rest)]
        [InlineData(PianoRollViewModel.RestKeyTarget.Artifact)]
        [InlineData(PianoRollViewModel.RestKeyTarget.Note)]
        public void With_the_whole_tuplet_selected_a_key_as_long_as_it_replaces_it(PianoRollViewModel.RestKeyTarget target)
        {
            RunOnSta(() =>
            {
                var (bar, m, lane) = EighthTripletBar();
                Assert.True(lane.SelectTupletGroupOf(m[1]));
                Assert.True(lane.TryReplaceSelectedTuplet(new MetricLength(4), target));

                var made = At(bar, 0);
                Assert.Equal(Q, made.MetricChronons);
                switch (target)
                {
                    case PianoRollViewModel.RestKeyTarget.Rest: Assert.IsType<ZyRest>(made); break;
                    case PianoRollViewModel.RestKeyTarget.Artifact: Assert.IsType<ZyArtifact>(made); break;
                    default: Assert.Equal(60, Assert.IsType<ZyNote>(made).MidiNoteNum); break;   // the first note's pitch
                }
                Assert.Equal(0, made.Notated.Tuplet);
                Assert.Empty(bar.Events.OfType<ZyTuplet>());
                foreach (var member in m) Assert.DoesNotContain(bar.Events, e => ReferenceEquals(e, member));
                // Nothing moved: the quarter on beat 2 is where it was.
                Assert.Equal(65, Assert.IsType<ZyNote>(At(bar, Q)).MidiNoteNum);
            });
        }

        [Fact]
        public void With_the_whole_tuplet_selected_a_key_of_another_length_is_left_to_its_other_ways()
        {
            RunOnSta(() =>
            {
                var (bar, m, lane) = EighthTripletBar();
                Assert.True(lane.SelectTupletGroupOf(m[1]));
                Assert.False(lane.TryReplaceSelectedTuplet(new MetricLength(8), PianoRollViewModel.RestKeyTarget.Rest));
                Assert.False(lane.TryReplaceSelectedTuplet(new MetricLength(2), PianoRollViewModel.RestKeyTarget.Rest));
                Assert.Equal(2, bar.Events.OfType<ZyTuplet>().Count());
                foreach (var member in m) Assert.Contains(bar.Events, e => ReferenceEquals(e, member));
            });
        }

        [Fact]
        public void A_selection_holding_more_than_the_tuplet_is_no_whole_tuplet()
        {
            RunOnSta(() =>
            {
                var (bar, m, lane) = EighthTripletBar();
                Assert.True(lane.SelectTupletGroupOf(m[1]));
                SelectedOf(lane).Add(At(bar, Q));   // the quarter after the triplet as well
                Assert.Null(lane.SelectedWholeTuplet());
                Assert.False(lane.TryReplaceSelectedTuplet(new MetricLength(4), PianoRollViewModel.RestKeyTarget.Rest));
                Assert.Equal(2, bar.Events.OfType<ZyTuplet>().Count());
            });
        }

        [Fact]
        public void Removing_a_tuplet_by_its_brace_leaves_one_rest_of_its_length()
        {
            RunOnSta(() =>
            {
                var (_, bar, m, lane) = TripletBar();   // three quarters in the time of two: a half's span
                Assert.True(lane.SelectTupletGroupOf(m[0]));
                var group = lane.SelectedWholeTuplet();
                Assert.NotNull(group);
                lane.RemoveTuplet(group!);

                var rest = Assert.IsType<ZyRest>(At(bar, 0));
                Assert.Equal(2 * Q, rest.MetricChronons);
                Assert.Empty(bar.Events.OfType<ZyTuplet>());
                Assert.Empty(TupletGroups.GroupsIn(bar));
                Assert.Equal(65, Assert.IsType<ZyNote>(At(bar, 2 * Q)).MidiNoteNum);
            });
        }

        [Fact]
        public void A_rest_in_a_tuplet_retyped_by_a_length_key_becomes_a_note_of_the_members_length()
        {
            RunOnSta(() =>
            {
                PianoRollStreamModeSetting.TestOverride = RowStreamMode.Resize;
                try
                {
                    var (_, bar, m, lane) = TripletBar();
                    Assert.True(lane.TryReplaceNoteFrontWithRest(m[1], new MetricLength(4), artifact: false));
                    var rest = At(bar, 2 * Q / 3);
                    Assert.True(lane.TryRetypeRest(rest, new MetricLength(4), PianoRollViewModel.RestKeyTarget.Note));
                    var note = Assert.IsType<ZyNote>(At(bar, 2 * Q / 3));
                    Assert.Equal(2 * Q / 3, note.MetricChronons);
                    Assert.Equal(3, note.Notated.Tuplet);
                    // Under Resize nothing moved: the group still ends where it did.
                    var group = Assert.Single(TupletGroups.GroupsIn(bar));
                    Assert.Equal(2 * Q, group.Close.AbsoluteStartTime);
                    Assert.Same(m[2], At(bar, 4 * Q / 3));
                }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
            });
        }

        [Fact]
        public void The_Event_Data_windows_change_to_a_rest_writes_the_members_tuplet_value()
        {
            RunOnSta(() =>
            {
                var (_, bar, m, lane) = TripletBar();
                var result = lane.ChangeEventKinds(new List<ChannelEvent> { m[1] }, EventKind.Rest);
                Assert.NotNull(result);
                var rest = Assert.IsType<ZyRest>(At(bar, 2 * Q / 3));
                Assert.Equal(4, rest.Notated.BaseNote);
                Assert.Equal(3, rest.Notated.Tuplet);
            });
        }

        [Fact]
        public void Under_Decompose_a_half_rest_becomes_two_quarter_rests_and_they_are_not_merged_back()
        {
            RunOnSta(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                var measures = c.Measures.ToList();
                NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(2), 100, Ch);
                var bar = measures[0].GetChannelBar(Ch)!;
                var half = new ZyRest(2 * Q, 2 * Q, Ch) { AbsoluteStartTime = 2 * Q, MeasureNumber = measures[0].MeasureNumber, Composition = c };
                bar.AddEvent(half, c);
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                Assert.True(lane.TryDecomposeRest(half, new MetricLength(4)));
                var rests = bar.Events.OfType<ZyRest>().OrderBy(r => r.AbsoluteStartTime).ToList();
                Assert.Equal(new[] { 2 * Q, 3 * Q }, rests.Select(r => r.AbsoluteStartTime));
                Assert.All(rests, r => Assert.Equal(Q, r.MetricChronons));

                // A key as long as the rest changes nothing.
                Assert.True(lane.TryDecomposeRest(rests[0], new MetricLength(4)));
                Assert.Equal(2, bar.Events.OfType<ZyRest>().Count());
            });
        }

        [Fact]
        public void Under_Decompose_an_artifact_stays_artifacts_with_a_remainder()
        {
            RunOnSta(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                var bar = c.Measures[0].GetChannelBar(Ch)!;
                // A dotted half's span of artifact, decomposed by the half key: a half and a quarter.
                var art = new ZyArtifact(0, 3 * Q, Ch) { AbsoluteStartTime = 0, MeasureNumber = c.Measures[0].MeasureNumber, Composition = c };
                bar.AddEvent(art, c);
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                Assert.True(lane.TryDecomposeRest(art, new MetricLength(2)));
                // Within the artifact's old span (the bar fills its last beat with an artifact of its own).
                var pieces = bar.Events.OfType<ZyArtifact>().Where(a => a.AbsoluteStartTime < 3 * Q)
                    .OrderBy(a => a.AbsoluteStartTime).ToList();
                Assert.Equal(new[] { 2 * Q, Q }, pieces.Select(a => a.MetricChronons!.Value));
                Assert.Equal(new[] { 0UL, 2 * Q }, pieces.Select(a => a.AbsoluteStartTime));
                Assert.Empty(bar.Events.OfType<ZyRest>());
            });
        }

        // ── D439 third amendment (his report 2026-11-23, the keypad's list standing on Decompose:
        // "I can't replace either a rest or an artifact with a note using the keypad"): under
        // Decompose only a key of the event's own kind splits it; any other changes its kind. ──

        [Fact]
        public void Under_Decompose_only_a_key_of_its_own_kind_splits_a_rest_or_an_artifact()
        {
            RunOnSta(() =>
            {
                PianoRollStreamModeSetting.TestOverride = RowStreamMode.Decompose;
                try
                {
                    var vm = new PianoRollViewModel();
                    var asked = new List<string>();
                    vm.SelectedRestRetypeRequested += (_, r) => asked.Add("change to " + r.Target);
                    vm.SelectedRestDecomposeRequested += (_, _) => asked.Add("split");

                    vm.SelectedRest = new ZyRest(0, 2 * Q, Ch);
                    vm.ArmDuration(4);                        // a length key of the Notes page
                    vm.ArmRestDuration(4, artifact: false);   // a rest key: its own kind
                    vm.ArmRestDuration(4, artifact: true);    // an artifact key
                    Assert.Equal(new[] { "change to Note", "split", "change to Artifact" }, asked);

                    asked.Clear();
                    vm.SelectedRest = new ZyArtifact(0, 2 * Q, Ch);
                    vm.ArmDuration(4);
                    vm.ArmRestDuration(4, artifact: false);
                    vm.ArmRestDuration(4, artifact: true);    // its own kind
                    Assert.Equal(new[] { "change to Note", "change to Rest", "split" }, asked);
                }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
            });
        }

        [Fact]
        public void Under_Decompose_a_length_key_makes_a_rests_front_a_note_and_the_rest_of_it_stays_a_rest()
        {
            RunOnSta(() =>
            {
                PianoRollStreamModeSetting.TestOverride = RowStreamMode.Decompose;
                try
                {
                    var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                    var measures = c.Measures.ToList();
                    NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(2), 100, Ch);
                    var bar = measures[0].GetChannelBar(Ch)!;
                    var half = new ZyRest(2 * Q, 2 * Q, Ch) { AbsoluteStartTime = 2 * Q, MeasureNumber = measures[0].MeasureNumber, Composition = c };
                    bar.AddEvent(half, c);
                    var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                    Assert.True(lane.TryRetypeRest(half, new MetricLength(4), PianoRollViewModel.RestKeyTarget.Note));

                    // A quarter note where the rest began, on the row of the note before it; the
                    // rest's second quarter still a rest; nothing moved.
                    var note = bar.Events.OfType<ZyNote>().Single(n => n.AbsoluteStartTime == 2 * Q);
                    Assert.Equal(Q, note.MetricChronons);
                    Assert.Equal(60, note.MidiNoteNum);
                    var tail = Assert.Single(bar.Events.OfType<ZyRest>());
                    Assert.Equal(3 * Q, tail.AbsoluteStartTime);
                    Assert.Equal(Q, tail.MetricChronons);
                    Assert.Equal(2 * Q, bar.Events.OfType<ZyNote>().Single(n => n.AbsoluteStartTime == 0).MetricChronons);
                }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
            });
        }

        /// <summary>The lane's selection, for a test to set as a click would.</summary>
        private static SelectedEventSet SelectedOf(NoteChannelLane lane)
            => (SelectedEventSet)typeof(NoteChannelLane)
                .GetField("_selectedEvents", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(lane)!;

        private static void RunOnSta(Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

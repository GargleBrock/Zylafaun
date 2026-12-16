using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;
using Target = Zylafaun.ViewModels.PianoRollViewModel.RestKeyTarget;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D433 (his report 2026-11-04): "I cannot change an artifact from the keypad. I can't
    /// convert it into a rest or a note." A key pressed with a rest or an artifact selected
    /// alone turns it into what the key names, of the key's length.
    ///
    /// Each piece is two bars of 4/4 on one voice: an E4 quarter, then the artifact a new
    /// bar is filled with standing over the rest of bar 1; bar 2 one whole artifact.
    /// </summary>
    public class RestRetypeTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = Q / 2;
        private const int Ch = 1;

        private static (Composition C, NoteChannelLane Lane, ChannelEvent Artifact) Piece()
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            NotePlacement.PlaceNote(composition.Measures.ToList(), composition.ChannelCount, 0, 64,
                new MetricLength(4), 100, Ch);
            var lane = new NoteChannelLane { Composition = composition, ChannelIndices = new List<int> { Ch } };
            var artifact = Events(composition).Single(e => e is ZyArtifact && e.AbsoluteStartTime == Q);
            return (composition, lane, artifact);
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
        public void A_rest_key_on_an_artifact_makes_its_front_a_rest_and_the_rest_of_it_stays_an_artifact()
        {
            RunOnStaThread(() =>
            {
                var (c, lane, artifact) = Piece();
                Assert.True(lane.TryRetypeRest(artifact, new MetricLength(4), Target.Rest));

                var rest = Assert.IsType<ZyRest>(At(c, Q));
                Assert.Equal(Q, rest.MetricChronons);
                var tail = Assert.IsType<ZyArtifact>(At(c, 2 * Q));
                Assert.Equal(2 * Q, tail.MetricChronons);
                Covered(c);
            });
        }

        [Fact]
        public void A_note_key_on_an_artifact_makes_a_note_on_the_row_it_was_drawn_on()
        {
            RunOnStaThread(() =>
            {
                var (c, lane, artifact) = Piece();
                Assert.True(lane.TryRetypeRest(artifact, new MetricLength(4), Target.Note));

                var note = Assert.IsType<ZyNote>(At(c, Q));
                Assert.Equal(64, note.MidiNoteNum);   // the E4 before it: the row the artifact sat on
                Assert.Equal(Q, note.MetricChronons);
                Assert.IsType<ZyArtifact>(At(c, 2 * Q));
                Covered(c);
            });
        }

        [Fact]
        public void A_note_key_on_a_rest_makes_a_note_and_the_rest_of_the_rest_stays_a_rest()
        {
            RunOnStaThread(() =>
            {
                var (c, lane, artifact) = Piece();
                lane.TryRetypeRest(artifact, new MetricLength(2), Target.Rest);   // a half rest at beat 2
                var rest = At(c, Q);

                Assert.True(lane.TryRetypeRest(rest, new MetricLength(8), Target.Note));
                Assert.IsType<ZyNote>(At(c, Q));
                var left = Assert.IsType<ZyRest>(At(c, Q + E));
                Assert.Equal(2 * Q - E, left.MetricChronons);
                Covered(c);
            });
        }

        [Fact]
        public void A_shorter_key_of_the_same_kind_is_a_length_change_and_leaves_artifacts()
        {
            RunOnStaThread(() =>
            {
                var (c, lane, artifact) = Piece();
                lane.TryRetypeRest(artifact, new MetricLength(2), Target.Rest);
                var rest = At(c, Q);

                Assert.True(lane.TryRetypeRest(rest, new MetricLength(4), Target.Rest));
                Assert.Equal(Q, Assert.IsType<ZyRest>(At(c, Q)).MetricChronons);
                Assert.IsType<ZyArtifact>(At(c, 2 * Q));   // the quarter given up (D107)
                Covered(c);
            });
        }

        [Fact]
        public void A_key_of_the_same_kind_and_length_changes_nothing()
        {
            RunOnStaThread(() =>
            {
                var (c, lane, artifact) = Piece();
                var before = Events(c);
                Assert.True(lane.TryRetypeRest(artifact, new MetricLength(2, 1), Target.Artifact));   // dotted half
                Assert.Equal(before, Events(c));
            });
        }

        [Fact]
        public void A_longer_note_writes_over_what_follows_and_is_tied_across_the_bar_line()
        {
            RunOnStaThread(() =>
            {
                var (c, lane, artifact) = Piece();
                Assert.True(lane.TryRetypeRest(artifact, new MetricLength(1), Target.Note));   // a whole note at beat 2

                var notes = Events(c).OfType<ZyNote>().Where(n => n.AbsoluteStartTime >= Q).ToList();
                Assert.Equal(2, notes.Count);   // split at the bar line
                Assert.Equal(W, (ulong)notes.Sum(n => (long)(n.MetricChronons ?? 0)));
                Assert.All(notes, n => Assert.Equal(64, n.MidiNoteNum));
                Assert.Equal(TieFlags.Right, notes[0].Tie & TieFlags.Both);
                Assert.IsType<ZyArtifact>(At(c, W + Q));   // the rest of bar 2
                Covered(c);
            });
        }

        [Fact]
        public void An_artifact_key_on_a_rest_makes_it_an_artifact()
        {
            RunOnStaThread(() =>
            {
                var (c, lane, artifact) = Piece();
                lane.TryRetypeRest(artifact, new MetricLength(2), Target.Rest);
                Assert.True(lane.TryRetypeRest(At(c, Q), new MetricLength(2), Target.Artifact));
                // D497: the new half artifact and the quarter artifact after it are one run,
                // written as one dotted half from beat 2.
                Assert.Equal(3 * Q, Assert.IsType<ZyArtifact>(At(c, Q)).MetricChronons);
                Covered(c);
            });
        }

        [Fact]
        public void The_keys_reach_the_lane_only_with_a_rest_or_artifact_selected_alone()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var asked = new List<(MetricLength Length, Target Target)>();
                vm.SelectedRestRetypeRequested += (_, r) => asked.Add(r);

                vm.ArmDuration(4);
                vm.ArmRestDuration(4, artifact: false);
                Assert.Empty(asked);   // nothing selected: the keys only set the next length

                vm.SelectedRest = new ZyArtifact(0, Q, Ch);
                vm.ArmDuration(8);
                vm.ArmRestDuration(4, artifact: false);
                vm.ArmRestDuration(2, artifact: true);
                Assert.Equal(new[] { Target.Note, Target.Rest, Target.Artifact }, asked.Select(a => a.Target));
                Assert.Equal(E, asked[0].Length.GetDurationInChronons());

                // Selecting a note takes the place of the rest.
                vm.SelectedNote = new ZyNote { MidiNoteNum = 60, Channel = Ch, MetricChronons = Q };
                Assert.Null(vm.SelectedRest);

                // A note is not a rest.
                vm.SelectedNote = null;
                vm.SelectedRest = new ZyNote { MidiNoteNum = 60, Channel = Ch, MetricChronons = Q };
                Assert.Null(vm.SelectedRest);
            });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    // The remainder rules above are Overwrite's (D439: under Insert and
                    // Resize a shorter key closes up instead — StreamListTests).
                    Services.Settings.PianoRollStreamModeSetting.TestOverride = Services.Settings.RowStreamMode.Overwrite;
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

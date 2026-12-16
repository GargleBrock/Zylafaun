using System;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D471 (his order 2026-11-08): a right-click on the measure-number lane opens a window
    /// with four lines — "Add X new bar(s) before this bar", "after this bar", "at the
    /// beginning", "at the end" — X a three-digit box, positive numbers only, 0 by default
    /// ("meaning leave it as it is"). <see cref="BarInsertion"/> adds them.
    /// </summary>
    public class BarInsertionTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        /// <summary>Four 4/4 bars on one voice; a quarter note at the start of each bar, C4, D4, E4, F4.</summary>
        private static (Composition C, ZyNote[] Notes) Piece()
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            var measures = composition.Measures.ToList();
            var notes = new ZyNote[4];
            for (int i = 0; i < 4; i++)
                notes[i] = NotePlacement.PlaceNote(measures, composition.ChannelCount, (ulong)i * W, 60 + 2 * i, new MetricLength(4), 100, Ch)!;
            return (composition, notes);
        }

        [Fact]
        public void All_four_counts_are_applied_at_once_and_the_music_moves_with_its_bars()
        {
            var (c, notes) = Piece();
            var clicked = c.Measures[1];   // bar 2

            int added = BarInsertion.Apply(c, 1, new BarInsertion.Counts(Before: 2, After: 1, AtBeginning: 3, AtEnd: 4));

            Assert.Equal(10, added);
            Assert.Equal(14, c.Measures.Count);
            // Bar 1's note after the 3 at the beginning; bar 2's after those and the 2 before it;
            // bar 3's after the 1 after bar 2; bar 4's moves the same; the 4 at the end follow.
            Assert.Equal(3 * W, notes[0].AbsoluteStartTime);
            Assert.Equal(6 * W, notes[1].AbsoluteStartTime);
            Assert.Same(clicked, c.Measures[6]);
            Assert.Equal(8 * W, notes[2].AbsoluteStartTime);
            Assert.Equal(9 * W, notes[3].AbsoluteStartTime);
            Assert.Equal(Enumerable.Range(1, 14), c.Measures.Select(m => m.MeasureNumber));
        }

        [Fact]
        public void Every_new_bar_is_empty_as_a_new_pieces_bars_are()
        {
            var (c, _) = Piece();
            BarInsertion.Apply(c, 0, new BarInsertion.Counts(0, 2, 0, 0));
            foreach (var m in new[] { c.Measures[1], c.Measures[2] })
            {
                var bar = m.GetChannelBar(Ch)!;
                var blank = Assert.IsType<ZyArtifact>(Assert.Single(bar.Events));
                Assert.Equal(0UL, blank.StartTime);
                Assert.Equal(m.Duration, blank.MetricChronons);
            }
            // The same as a bar File ▸ New makes.
            var fresh = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            Assert.IsType<ZyArtifact>(Assert.Single(fresh.Measures[0].GetChannelBar(Ch)!.Events));
        }

        [Fact]
        public void All_zero_changes_nothing()
        {
            var (c, _) = Piece();
            Assert.Equal(0, BarInsertion.Apply(c, 2, new BarInsertion.Counts(0, 0, 0, 0)));
            Assert.Equal(4, c.Measures.Count);
            Assert.Equal(0, BarInsertion.Apply(c, 9, new BarInsertion.Counts(1, 0, 0, 0)));   // no such bar
            Assert.Equal(4, c.Measures.Count);
        }

        [Fact]
        public void A_count_is_held_to_three_digits()
        {
            Assert.Equal(999, BarInsertion.Clamp(5000));
            Assert.Equal(0, BarInsertion.Clamp(-3));
        }

        [Fact]
        public void New_bars_take_the_meter_in_force_where_they_go()
        {
            var (c, _) = Piece();
            string threeFour = c.RegisterMeter(new ZyMeter(new TimeSignature(3, 4)));
            Assert.True(c.AssignMeterToMeasure(3, threeFour));   // bar 3 in 3/4, bar 4 too
            Assert.True(c.AssignMeterToMeasure(4, threeFour));
            var bar3 = c.Measures[2];

            // Before bar 3 (where 3/4 begins): the new bar is in bar 2's 4/4.
            BarInsertion.Apply(c, 2, new BarInsertion.Counts(Before: 1, After: 1, AtBeginning: 0, AtEnd: 1));

            Assert.Equal(W, c.Measures[2].Duration);            // the bar before bar 3
            Assert.Same(bar3, c.Measures[3]);
            Assert.Equal(3 * Q, c.Measures[4].Duration);        // the bar after bar 3
            Assert.Equal(3 * Q, c.Measures[^1].Duration);       // the bar at the end, after a 3/4 bar
            Assert.Equal(new TimeSignature(3, 4), c.Measures[^1].Meter!.Signature);
            Assert.Equal(c.Measures[^2].EndTime, c.Measures[^1].StartTime);
        }

        [Fact]
        public void A_note_tied_over_the_bar_line_where_bars_go_in_is_struck_again_after_them()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            var measures = c.Measures.ToList();
            var first = NotePlacement.PlaceNote(measures, c.ChannelCount, 3 * Q, 62, new MetricLength(4), 100, Ch)!;
            var second = NotePlacement.PlaceNote(measures, c.ChannelCount, W, 62, new MetricLength(4), 100, Ch)!;
            NoteTies.Toggle(first, NoteTies.OrderedNotesOnChannel(c.Measures, Ch), TieFlags.Right);
            Assert.True(first.TiedRight && second.TiedLeft);

            BarInsertion.Apply(c, 0, new BarInsertion.Counts(0, 1, 0, 0));   // after bar 1

            Assert.False(first.TiedRight);
            Assert.False(second.TiedLeft);
            Assert.Equal(2 * W, second.AbsoluteStartTime);
        }

        [Fact]
        public void Bars_at_the_beginning_take_over_the_opening_key_signature()
        {
            var (c, notes) = Piece();
            var key = new ZyKeySignature(new KeySignature(2, "Major"));
            Assert.NotNull(MarkerPlacement.PlaceMarker(c.Measures, 0, key, Ch));
            var oldFirst = c.Measures[0];

            BarInsertion.Apply(c, 2, new BarInsertion.Counts(0, 0, AtBeginning: 2, AtEnd: 0));

            Assert.DoesNotContain(oldFirst.GetChannelBar(Ch)!.Events, e => ReferenceEquals(e, key));
            Assert.Contains(c.Measures[0].GetChannelBar(Ch)!.Events, e => ReferenceEquals(e, key));
            Assert.Equal(0UL, key.AbsoluteStartTime);
            Assert.Same(key, c.ChannelKeySignatureAt(Ch, 0));
            Assert.Same(key, c.ChannelKeySignatureAt(Ch, notes[0].AbsoluteStartTime));
            // The new first bar still holds its whole-bar artifact beside the marker.
            Assert.Single(c.Measures[0].GetChannelBar(Ch)!.Events.OfType<ZyArtifact>(), r => r.MetricChronons == W);
        }

        /// <summary>
        /// D471 first amendment (his report 2026-11-09, "it's not working in asset mode"):
        /// the Add bars window adds bars to the asset workspace too — in the asset's one
        /// meter, rest-filled as its bars are, the key marker kept at the start.
        /// </summary>
        [Fact]
        public void The_asset_workspace_takes_bars_too_and_its_key_marker_stays_at_the_start()
        {
            RunOnStaThread(() =>
            {
                var vm = new Zylafaun.ViewModels.PianoRollViewModel();
                var dMinor = new KeySignature(1, 0, "Minor");
                vm.BeginAssetCreation(Zylafaun.Views.Dialogs.AssetKind.Motif, "bars", new ZyMeter(new TimeSignature(3, 4)), dMinor);
                var ws = vm.AssetWorkspace!;
                int bars = ws.Measures.Count;
                ulong bar = 3 * Q;
                var first = ws.AddNote(0UL, 62, MetricLength.Quarter)!;
                var third = ws.AddNote(2 * bar, 65, MetricLength.Quarter)!;
                string saved = ws.ContentFingerprint();

                int added = BarInsertion.Apply(ws, 1, new BarInsertion.Counts(Before: 1, After: 0, AtBeginning: 2, AtEnd: 1));

                Assert.Equal(4, added);
                Assert.Equal(bars + 4, ws.Measures.Count);
                for (int i = 0; i < ws.Measures.Count; i++)
                {
                    Assert.Equal(i + 1, ws.Measures[i].MeasureNumber);
                    Assert.Equal((ulong)i * bar, ws.Measures[i].StartTime);
                    Assert.Equal(bar, ws.Measures[i].Duration);
                    Assert.Equal(new TimeSignature(3, 4), ws.Measures[i].Meter!.Signature);
                }
                // The note in bar 1 stands two bars later; the note in bar 3 three bars later.
                Assert.Equal(2 * bar, first.AbsoluteStartTime);
                Assert.Equal(5 * bar, third.AbsoluteStartTime);
                // A new bar is rest-filled as the asset's bars are.
                var newBar = ws.Measures[0].GetChannelBar(0)!;
                Assert.Single(newBar.Events.OfType<ZyRest>());
                Assert.Equal(bar, newBar.Events.OfType<ZyRest>().Single().MetricChronons);
                // The key marker is still at the asset's start.
                Assert.Equal(dMinor, Zylafaun.ViewModels.PianoRollViewModel.AssetStartKey(ws));
                // Moved notes are unsaved work (the Save edge lights, D478).
                Assert.NotEqual(saved, ws.ContentFingerprint());
                Assert.True(vm.HasUnsavedAssetWork);
            });
        }

        [Fact]
        public void The_window_takes_whole_numbers_and_add_is_greyed_while_every_box_reads_0()
        {
            RunOnStaThread(() =>
            {
                var dialog = new AddBarsDialog(5);
                Assert.Equal(new BarInsertion.Counts(0, 0, 0, 0), dialog.Read());
                Assert.False(dialog.AddEnabled);
                Assert.False(dialog.TryAccept());

                dialog.SetTexts("2", "", "007", "0");
                Assert.True(dialog.AddEnabled);
                Assert.True(dialog.TryAccept());
                Assert.Equal(new BarInsertion.Counts(2, 0, 7, 0), dialog.Result);
                dialog.Close();
            });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { body(); } catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}

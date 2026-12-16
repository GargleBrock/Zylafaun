using System;
using System.IO;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D454 second amendment ("a tuplet exists only as a braced group"), built as part one of
    /// D458 stage 3 (his order 2026-11-11): the tuplet key places a brace — a tuplet span's open
    /// and close marks — around the notes it makes, each written as its plain value holding the
    /// group's number; a group inside a group; no third level; the brace saved and read back.
    /// </summary>
    public class TupletBraceTests : IDisposable
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private readonly string _dir = Path.Combine(Path.GetTempPath(), "ZylafaunTuplet_" + Guid.NewGuid().ToString("N"));

        public TupletBraceTests()
        {
            Directory.CreateDirectory(_dir);
            PianoRollViewModel.RefusalBeep = false;   // no beeps on his speakers from a test run
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch { }
        }

        [Theory]
        [InlineData(4, 0, 3, 8, 2, true)]     // a quarter in three: eighths, 3 in the time of 2
        [InlineData(4, 0, 5, 16, 4, true)]    // quintuplet sixteenths
        [InlineData(4, 0, 7, 16, 4, true)]
        [InlineData(4, 0, 11, 32, 8, true)]
        [InlineData(4, 0, 13, 32, 8, true)]
        [InlineData(4, 0, 17, 64, 16, true)]
        [InlineData(4, 0, 23, 64, 16, true)]
        [InlineData(2, 0, 3, 4, 2, true)]     // a half in three: triplet quarters
        [InlineData(1, 0, 3, 2, 2, true)]     // a whole in three: triplet halves
        [InlineData(4, 1, 3, 8, 3, false)]    // a dotted quarter in three: three plain eighths
        [InlineData(4, 1, 2, 8, 3, true)]     // a dotted quarter in two: 2 eighths in the time of 3
        [InlineData(4, 1, 5, 8, 3, true)]     // a dotted quarter in five: 5 eighths in the time of 3
        public void A_split_is_planned_as_plain_values_in_the_time_of_a_count(
            int baseNote, int dots, int count, int memberBase, int normal, bool braced)
        {
            ulong span = NotatedValue.None.WithLength(baseNote, dots).WrittenChronons!.Value;
            Assert.True(TupletGroups.TryPlan(span, count, out int b, out int m, out bool needsBrace));
            Assert.Equal((memberBase, normal, braced), (b, m, needsBrace));
        }

        private static (PianoRollViewModel Vm, Composition Piece, ZyNote[] Quarters) FourQuarters()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            var measures = c.Measures.ToList();
            var quarters = Enumerable.Range(0, 4)
                .Select(i => NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)i * Q, 60 + 2 * i, new MetricLength(4), 100, Ch)!)
                .ToArray();
            var vm = new PianoRollViewModel { Composition = c };
            return (vm, c, quarters);
        }

        private static ChannelBar Bar(Composition c, int index = 0) => c.Measures[index].GetChannelBar(Ch)!;

        private static ZyNote[] NotesIn(ChannelBar bar) => bar.Events.OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToArray();

        private static void OnSta(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        [Fact]
        public void The_tuplet_key_braces_its_notes_and_writes_each_as_its_plain_value() => OnSta(() =>
        {
            var (vm, c, quarters) = FourQuarters();
            vm.ApplyTuplet(3, quarters[1]);

            var marks = Bar(c).Events.OfType<ZyTuplet>().OrderBy(t => t.AbsoluteStartTime).ToList();
            Assert.Equal(2, marks.Count);
            Assert.Equal((SpanBoundary.Open, Q, 3, 2), (marks[0].Boundary, marks[0].AbsoluteStartTime, marks[0].ActualCount, marks[0].NormalCount));
            Assert.Equal((SpanBoundary.Close, 2 * Q), (marks[1].Boundary, marks[1].AbsoluteStartTime));
            Assert.Equal(marks[0].SpanId, marks[1].SpanId);

            var members = NotesIn(Bar(c)).Where(n => n.AbsoluteStartTime >= Q && n.AbsoluteStartTime < 2 * Q).ToArray();
            Assert.Equal(3, members.Length);
            Assert.All(members, n =>
            {
                Assert.Equal(Q / 3, n.MetricChronons);
                Assert.Equal((8, 0, 3, 0), (n.Notated.BaseNote, n.Notated.Dots, n.Notated.Tuplet, n.Notated.InnerTuplet));
                Assert.Equal("D4", n.Notated.ToString().Split(' ')[0]);   // spelled where placed (stage 2)
            });

            var group = TupletGroups.GroupOf(members[2])!;
            Assert.Equal(members, group.Members);
            Assert.Equal("3 in the time of 2", group.Ratio);
            Assert.Null(TupletGroups.GroupOf(quarters[0]));
            Assert.Contains("3 eighths in the time of 2", vm.StatusText);
        });

        [Fact]
        public void A_member_split_again_makes_a_group_inside_its_group_and_a_third_level_is_refused() => OnSta(() =>
        {
            var (vm, c, quarters) = FourQuarters();
            vm.ApplyTuplet(3, quarters[0]);
            var outer = NotesIn(Bar(c)).Take(3).ToArray();

            vm.ApplyTuplet(5, outer[1]);                 // an eighth of the triplet in five: 32nds, 5 in the time of 4
            var inner = NotesIn(Bar(c)).Where(n => n.Notated.InnerTuplet != 0).ToArray();
            Assert.Equal(5, inner.Length);
            Assert.All(inner, n => Assert.Equal((32, 3, 5), (n.Notated.BaseNote, n.Notated.Tuplet, n.Notated.InnerTuplet)));
            Assert.All(inner, n => Assert.Equal(Q / 15, n.MetricChronons));

            var innerGroup = TupletGroups.GroupOf(inner[0])!;
            Assert.Equal("5 in the time of 4", innerGroup.Ratio);
            Assert.Equal(5, innerGroup.Members.Count);
            var outerGroup = TupletGroups.GroupOf(outer[0])!;
            Assert.Equal("3 in the time of 2", outerGroup.Ratio);
            Assert.Equal(7, outerGroup.Members.Count);   // its two own notes and the inner group's five

            int before = Bar(c).EventCount;
            vm.ApplyTuplet(3, inner[0]);
            Assert.Equal(before, Bar(c).EventCount);
            Assert.Contains("third level", vm.StatusText);
        });

        [Fact]
        public void A_members_written_value_is_read_inside_its_brace() => OnSta(() =>
        {
            var (vm, c, quarters) = FourQuarters();
            vm.ApplyTuplet(5, quarters[0]);
            var quintuplet = NotesIn(Bar(c)).Take(5).ToArray();
            Assert.All(quintuplet, n =>
            {
                var written = n.WrittenValue!;
                Assert.Equal((16, 0, 5, 4), (written.BaseNote, written.Dots, written.TupletDivisor, written.TupletNotes));
            });

            vm.ApplyTuplet(3, quarters[2]);
            var triplet = NotesIn(Bar(c)).Where(n => n.AbsoluteStartTime >= 2 * Q && n.AbsoluteStartTime < 3 * Q).ToArray();
            vm.ApplyTuplet(5, triplet[0]);
            var nested = NotesIn(Bar(c)).Where(n => n.Notated.InnerTuplet != 0).ToArray();
            Assert.All(nested, n =>
            {
                var written = n.WrittenValue!;
                Assert.Equal((32, 15, 8), (written.BaseNote, written.TupletDivisor, written.TupletNotes));
                Assert.Equal(n.MetricChronons, written.GetDurationInChronons());
            });
            Assert.Equal((4, 1), (quarters[1].WrittenValue!.BaseNote, quarters[1].WrittenValue!.TupletDivisor));
        });

        /// <summary>
        /// His report 2026-11-11, in Asset mode: no tuplet marks showed in the marker lane, and
        /// after a save and a reopen the group no longer selected. The tuplet key now tells the
        /// lane to redraw; the asset saves its braces and puts them back when it is opened, its
        /// members written inside them again; a refusal beeps (silenced here).
        /// </summary>
        [Fact]
        public void An_assets_tuplet_groups_show_are_saved_and_come_back_when_it_is_opened() => OnSta(() =>
        {
            PianoRollViewModel.RefusalBeep = false;
            var bar = new ChannelBar_Voice(0, 1);
            for (int i = 0; i < 4; i++)
                bar.AddEventDirect(new ZyNote((ulong)i * Q, Q, 60 + 2 * i, 80, 0) { AbsoluteStartTime = (ulong)i * Q });
            var asset = new Zylafaun.Models.Resources.Melodies.MelodyAsset
            {
                Bars = System.Collections.Immutable.ImmutableArray.Create<ChannelBar>(bar),
                BarKind = Zylafaun.Services.Generators.GregorianChant.SurfaceBarKind.Metric,
                ChannelKey = 0,
                ResourceNameId = "tuplet round trip",
                TotalChronons = W,
            };

            var vm = new PianoRollViewModel();
            vm.LoadMelodyAsset(asset);
            int redraws = 0;
            vm.MarkersChanged += (_, __) => redraws++;
            var quarters = vm.AssetWorkspace!.Measures[0].GetChannelBar(0)!.Events.OfType<ZyNote>().OrderBy(n => n.StartTime).ToArray();
            vm.ApplyTuplet(5, quarters[1]);
            Assert.Equal(1, redraws);                     // the lane redraws and shows the marks

            // Saved: the bars the asset keeps, through the asset file's own form.
            var saved = asset with
            {
                Bars = vm.AssetWorkspace!.Measures.Select(m => (ChannelBar)PianoRollViewModel.SnapshotAssetBar(m)).ToImmutableArray()
            };
            Assert.Equal(2, saved.Bars[0].Events.OfType<ZyTuplet>().Count());
            var reread = CompositionMapper.FromDto(CompositionMapper.ToDto(saved));

            var reopened = new PianoRollViewModel();
            reopened.LoadMelodyAsset(reread);
            var reopenedBar = reopened.AssetWorkspace!.Measures[0].GetChannelBar(0)!;
            Assert.Equal(2, reopenedBar.Events.OfType<ZyTuplet>().Count());
            var members = reopenedBar.Events.OfType<ZyNote>()
                .Where(n => n.AbsoluteStartTime >= Q && n.AbsoluteStartTime < 2 * Q).ToArray();
            var group = TupletGroups.GroupOf(members[3])!;
            Assert.Equal("5 in the time of 4", group.Ratio);
            Assert.Equal(5, group.Members.Count);
            Assert.All(members, n =>
            {
                Assert.Equal((16, 5), (n.Notated.BaseNote, n.Notated.Tuplet));
                Assert.Equal((16, 5, 4), (n.WrittenValue!.BaseNote, n.WrittenValue.TupletDivisor, n.WrittenValue.TupletNotes));
            });

            // A third level is refused (with the beep silenced here).
            reopened.ApplyTuplet(3, members[0]);
            reopened.ApplyTuplet(3, reopenedBar.Events.OfType<ZyNote>().First(n => n.Notated.InnerTuplet != 0));
            Assert.Contains("third level", reopened.StatusText);
        });

        /// <summary>
        /// His report 2026-11-12: Ctrl+Z after a tuplet left its marks standing. The tuplet is
        /// one undo step now: its undo takes the marks and the notes out and puts the note back,
        /// its redo puts the group back, and each tells the marker lane and the note lanes to
        /// redraw. In Asset mode, where he found it.
        /// </summary>
        [Fact]
        public void A_tuplet_is_one_undo_step_and_its_undo_takes_the_marks_away() => OnSta(() =>
        {
            var bar = new ChannelBar_Voice(0, 1);
            for (int i = 0; i < 4; i++)
                bar.AddEventDirect(new ZyNote((ulong)i * Q, Q, 60 + 2 * i, 80, 0) { AbsoluteStartTime = (ulong)i * Q });
            var asset = new Zylafaun.Models.Resources.Melodies.MelodyAsset
            {
                Bars = System.Collections.Immutable.ImmutableArray.Create<ChannelBar>(bar),
                BarKind = Zylafaun.Services.Generators.GregorianChant.SurfaceBarKind.Metric,
                ChannelKey = 0,
                ResourceNameId = "tuplet undo",
                TotalChronons = W,
            };
            var vm = new PianoRollViewModel();
            vm.LoadMelodyAsset(asset);
            int markRedraws = 0, laneRedraws = 0;
            vm.MarkersChanged += (_, __) => markRedraws++;
            vm.TupletEditRestored += (_, __) => laneRedraws++;
            ChannelBar Live() => vm.AssetWorkspace!.Measures[0].GetChannelBar(0)!;
            var quarters = Live().Events.OfType<ZyNote>().OrderBy(n => n.StartTime).ToArray();

            Zylafaun.Services.UndoRedoManager.Instance.Clear();
            vm.ApplyTuplet(5, quarters[1]);
            Assert.Equal(2, Live().Events.OfType<ZyTuplet>().Count());
            Assert.Equal(8, Live().Events.OfType<ZyNote>().Count());
            Assert.True(Zylafaun.Services.UndoRedoManager.Instance.CanUndo);

            Zylafaun.Services.UndoRedoManager.Instance.Undo();
            Assert.Empty(Live().Events.OfType<ZyTuplet>());
            var back = Live().Events.OfType<ZyNote>().OrderBy(n => n.StartTime).ToArray();
            Assert.Equal(4, back.Length);
            Assert.Equal((Q, Q, 62), (back[1].StartTime, back[1].MetricChronons!.Value, back[1].MidiNoteNum));
            Assert.Equal((2, 1), (markRedraws, laneRedraws));   // the key's own redraw, then the undo's

            Zylafaun.Services.UndoRedoManager.Instance.Redo();
            Assert.Equal(2, Live().Events.OfType<ZyTuplet>().Count());
            var group = TupletGroups.GroupOf(Live().Events.OfType<ZyNote>().First(n => n.Notated.Tuplet == 5))!;
            Assert.Equal(("5 in the time of 4", 5), (group.Ratio, group.Members.Count));
            Assert.Equal((3, 2), (markRedraws, laneRedraws));
        });

        [Fact]
        public void A_split_that_fills_with_plain_values_places_no_brace() => OnSta(() =>
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var dotted = NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, 0, 67, new MetricLength(4, 1), 100, Ch)!;
            var vm = new PianoRollViewModel { Composition = c };
            vm.ApplyTuplet(3, dotted);
            Assert.Empty(Bar(c).Events.OfType<ZyTuplet>());
            Assert.All(NotesIn(Bar(c)).Take(3), n => Assert.Equal((8, 0), (n.Notated.BaseNote, n.Notated.Tuplet)));
        });

        [Fact]
        public void A_group_ending_at_the_bar_line_keeps_both_marks_in_its_bar_and_is_saved_whole() => OnSta(() =>
        {
            var (vm, c, quarters) = FourQuarters();
            vm.ApplyTuplet(5, quarters[3]);
            var close = Bar(c).Events.OfType<ZyTuplet>().Single(t => t.Boundary == SpanBoundary.Close);
            Assert.Equal(W, close.AbsoluteStartTime);
            Assert.Empty(Bar(c, 1).Events.OfType<ZyTuplet>());

            string path = Path.Combine(_dir, "quintuplet.zycomp");
            CompositionFileService.Save(c, path, storeDerivedAnnotations: false);
            var (back, _) = CompositionFileService.Load(path);
            var notes = NotesIn(Bar(back));
            var group = TupletGroups.GroupOf(notes[^1])!;
            Assert.Equal("5 in the time of 4", group.Ratio);
            Assert.Equal(5, group.Members.Count);
            Assert.All(group.Members.Cast<ZyNote>(), n => Assert.Equal((16, 5), (n.Notated.BaseNote, n.Notated.Tuplet)));
            Assert.Equal(notes.Select(n => n.MetricChronons), NotesIn(Bar(c)).Select(n => n.MetricChronons));
        });
    }
}

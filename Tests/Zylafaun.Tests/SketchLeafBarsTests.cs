using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D544 (2026-11-23): every leaf of the sketch holds at least one bar of all channels, the bar
    /// made with the leaf; a leaf's bars stand together, in the sketch's order; a divided leaf
    /// passes its bars to its first new leaf; a moved leaf's bars move with it; a deleted leaf's
    /// bars go (the plan says which hold notes, for the caution box); the Add bars window's
    /// beginning and end are those of the leaf.
    /// </summary>
    public class SketchLeafBarsTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        private static FormSection S(string label) => new() { Label = label };

        private static Composition Comp(int bars) => new(surfaceChannelCount: 1, initialMeasureCount: bars);

        private static ZyNote Note(Composition c, int bar, int pitch) =>
            NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, (ulong)(bar - 1) * W, pitch, new MetricLength(1), 100, 1)!;

        private static int? PitchIn(Measure m) =>
            m.GetChannelBar(1)!.Events.OfType<ZyNote>().SingleOrDefault()?.MidiNoteNum;

        private static string?[] LeafIds(Composition c) => c.Measures.Select(m => m.SketchLeafId).ToArray();

        [Fact]
        public void An_undivided_composition_needs_nothing()
        {
            var c = Comp(3);
            var plan = SketchLeafBars.Plan(c, new FormDefinition());
            Assert.False(plan.ChangesAnything);
            Assert.False(SketchLeafBars.Apply(c, new FormDefinition()).Changed);
            Assert.All(c.Measures, m => Assert.Null(m.SketchLeafId));
        }

        [Fact]
        public void Dividing_the_composition_gives_its_bars_to_the_first_leaf_and_one_new_bar_to_each_other()
        {
            var c = Comp(2);
            Note(c, 2, 64);
            var (a, b, d) = (S("A"), S("B"), S("C"));
            var form = new FormDefinition { Members = { a, b, d } };

            var result = SketchLeafBars.Apply(c, form);

            Assert.Equal(2, result.Added);
            Assert.Equal(0, result.Removed);
            Assert.Equal(new[] { a.Id, a.Id, b.Id, d.Id }, LeafIds(c));
            Assert.Equal(64, PitchIn(c.Measures[1]));
            Assert.Null(PitchIn(c.Measures[2]));
            Assert.Equal(new[] { 1, 2, 3, 4 }, c.Measures.Select(m => m.MeasureNumber));

            // Done once: a second pass finds the bars standing as the sketch says.
            Assert.False(SketchLeafBars.Plan(c, form).ChangesAnything);
        }

        [Fact]
        public void A_leaf_given_members_passes_its_bars_to_its_first_new_leaf()
        {
            var (a, b) = (S("A"), S("B"));
            var form = new FormDefinition { Members = { a, b } };
            var c = Comp(1);
            SketchLeafBars.Apply(c, form);
            Note(c, 2, 62);

            var (b1, b2) = (S("B1"), S("B2"));
            b.Subsections.Add(b1);
            b.Subsections.Add(b2);
            SketchLeafBars.Apply(c, form);

            Assert.Equal(new[] { a.Id, b1.Id, b2.Id }, LeafIds(c));
            Assert.Equal(62, PitchIn(c.Measures[1]));
            Assert.Null(PitchIn(c.Measures[2]));
        }

        [Fact]
        public void A_moved_section_takes_its_bars_and_music_with_it_and_unties_at_the_new_bar_lines()
        {
            var (a, b, d) = (S("A"), S("B"), S("C"));
            var form = new FormDefinition { Members = { a, b, d } };
            var c = Comp(1);
            SketchLeafBars.Apply(c, form);
            Note(c, 1, 60);
            var tiedFrom = Note(c, 2, 62);
            var tiedTo = Note(c, 3, 62);
            tiedFrom.Tie |= TieFlags.Right;
            tiedTo.Tie |= TieFlags.Left;

            // C carried to the front.
            form.Members.Remove(d);
            form.Members.Insert(0, d);
            var result = SketchLeafBars.Apply(c, form);

            Assert.True(result.Reordered);
            Assert.Equal(new[] { d.Id, a.Id, b.Id }, LeafIds(c));
            Assert.Equal(new int?[] { 62, 60, 62 }, c.Measures.Select(PitchIn));
            // B and C no longer meet: the tie between them is undone on both sides.
            Assert.False(tiedFrom.Tie.HasFlag(TieFlags.Right));
            Assert.False(tiedTo.Tie.HasFlag(TieFlags.Left));
            // The music stands at its new bars' times.
            Assert.Equal(0UL, c.Measures[0].GetChannelBar(1)!.Events.OfType<ZyNote>().Single().AbsoluteStartTime);
        }

        [Fact]
        public void Deleting_a_section_takes_its_bars_and_says_when_they_hold_notes()
        {
            var (a, b, d) = (S("A"), S("B"), S("C"));
            var form = new FormDefinition { Members = { a, b, d } };
            var c = Comp(1);
            SketchLeafBars.Apply(c, form);
            Note(c, 2, 62);

            form.Members.Remove(b);
            var plan = SketchLeafBars.Plan(c, form);
            Assert.True(plan.GoneHoldNotes);
            Assert.Equal(new[] { b.Id }, plan.GoneLeafIds);
            Assert.Equal(new[] { 2 }, plan.GoneBarNumbersWithNotes);

            var result = SketchLeafBars.Apply(c, form, plan);
            Assert.Equal(1, result.Removed);
            Assert.Equal(new[] { a.Id, d.Id }, LeafIds(c));
            Assert.All(c.Measures, m => Assert.Null(PitchIn(m)));

            // A section whose bars hold no note goes without a question.
            form.Members.Remove(d);
            Assert.False(SketchLeafBars.Plan(c, form).GoneHoldNotes);
        }

        [Fact]
        public void A_deleted_section_coming_back_gets_its_own_bars_and_the_lost_ties_are_named()
        {
            // D544 first amendment: Ctrl+Z bringing B back brings B's own bars, notes and all;
            // the tie from A into B, undone at the deletion, is named and not brought back.
            var (a, b, d) = (S("A"), S("B"), S("C"));
            var form = new FormDefinition { Members = { a, b, d } };
            var c = Comp(1);
            var kept = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<Measure>>();
            SketchLeafBars.Apply(c, form, kept: kept);
            var tiedFrom = Note(c, 1, 62);
            var tiedTo = Note(c, 2, 62);
            tiedFrom.Tie |= TieFlags.Right;
            tiedTo.Tie |= TieFlags.Left;
            var bBar = c.Measures[1];

            form.Members.Remove(b);
            SketchLeafBars.Apply(c, form, kept: kept);
            Assert.Equal(new[] { a.Id, d.Id }, LeafIds(c));
            Assert.Same(bBar, Assert.Single(kept[b.Id]));
            Assert.False(tiedFrom.Tie.HasFlag(TieFlags.Right));   // undone at the deletion

            // B back, as the Sketch's undo makes it: a new object with B's id.
            form.Members.Insert(1, new FormSection { Id = b.Id, Label = "B" });
            var result = SketchLeafBars.Apply(c, form, kept: kept);

            Assert.Equal(1, result.Restored);
            Assert.Equal(0, result.Added);
            Assert.Same(bBar, c.Measures[1]);
            Assert.Equal(new[] { a.Id, b.Id, d.Id }, LeafIds(c));
            Assert.Equal(62, PitchIn(c.Measures[1]));
            Assert.True(result.LostTies);
            Assert.Equal(new[] { 2 }, result.TiesLostInto);
            Assert.Empty(result.TiesLostOutOf!);
            Assert.False(tiedTo.Tie.HasFlag(TieFlags.Left));      // not left dangling
            Assert.Equal("B", ((FormSection)Assert.Single(result.RestoredLeaves!)).Label);
            Assert.Empty(kept);
            Assert.False(SketchLeafBars.Plan(c, form, kept).ChangesAnything);
        }

        [Fact]
        public void Reset_taken_back_brings_every_sections_bars_back_and_the_bar_made_meanwhile_goes_unless_written_in()
        {
            var (a, b) = (S("A"), S("B"));
            var form = new FormDefinition { Members = { a, b } };
            var c = Comp(1);
            var kept = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<Measure>>();
            SketchLeafBars.Apply(c, form, kept: kept);
            Note(c, 1, 60);
            Note(c, 2, 64);

            // Reset: the composition is left one bar of its own.
            var members = form.Members.ToList();
            form.Members.Clear();
            SketchLeafBars.Apply(c, form, kept: kept);
            Assert.Equal(new string?[] { null }, LeafIds(c));

            // Taken back: A's and B's bars return; the composition's empty bar goes.
            form.Members.AddRange(members);
            var result = SketchLeafBars.Apply(c, form, kept: kept);
            Assert.Equal(2, result.Restored);
            Assert.Equal(1, result.Removed);
            Assert.Equal(new[] { a.Id, b.Id }, LeafIds(c));
            Assert.Equal(new int?[] { 60, 64 }, c.Measures.Select(PitchIn));
            Assert.False(result.LostTies);

            // Again, with a note written in the composition's bar meanwhile: it stays, after A's.
            form.Members.Clear();
            SketchLeafBars.Apply(c, form, kept: kept);
            Note(c, 1, 67);
            form.Members.AddRange(members);
            SketchLeafBars.Apply(c, form, kept: kept);
            Assert.Equal(new[] { a.Id, a.Id, b.Id }, LeafIds(c));
            Assert.Equal(new int?[] { 60, 67, 64 }, c.Measures.Select(PitchIn));
        }

        /// <summary>
        /// Found 2026-12-18 at his check of D592 first amendment: Ctrl+Z of a division took the
        /// section's bars away (asking whether to delete its notes) and left it one empty bar.
        /// Going back, the section gets back the bars it passed to its first part, notes and all;
        /// the other part's new bar goes and is kept for Ctrl+Shift+Z.
        /// </summary>
        [Fact]
        public void Going_back_over_a_division_gives_the_section_back_the_bars_it_passed_down()
        {
            var (a, b) = (S("A"), S("B"));
            var form = new FormDefinition { Members = { a, b } };
            var c = Comp(1);
            var kept = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<Measure>>();
            var passedFrom = new System.Collections.Generic.Dictionary<string, string>();
            SketchLeafBars.Apply(c, form, kept: kept, passedFrom: passedFrom);
            c.InsertMeasureLike(1, c.Measures[0]);
            SketchLeafBars.Apply(c, form, kept: kept, passedFrom: passedFrom);   // A: bars 1 and 2
            Note(c, 1, 60);
            Note(c, 2, 62);
            Note(c, 3, 64);
            Assert.Equal(new[] { a.Id, a.Id, b.Id }, LeafIds(c));
            var aBars = c.Measures.Take(2).ToList();

            // A divided: its bars go to A1; A2 gets a new bar.
            var (a1, a2) = (S("A1"), S("A2"));
            a.Subsections.Add(a1);
            a.Subsections.Add(a2);
            SketchLeafBars.Apply(c, form, kept: kept, passedFrom: passedFrom);
            Assert.Equal(new[] { a1.Id, a1.Id, a2.Id, b.Id }, LeafIds(c));

            // Ctrl+Z: A a leaf again, as the Sketch's undo makes it (new objects, the same ids).
            form.Members[0] = new FormSection { Id = a.Id, Label = "A" };
            var plan = SketchLeafBars.Plan(c, form, kept, passedFrom);
            Assert.False(plan.GoneHoldNotes);
            var result = SketchLeafBars.Apply(c, form, plan, kept, passedFrom);
            Assert.Equal(0, result.Added);
            Assert.Equal(1, result.Removed);                          // A2's new bar
            Assert.Equal(new[] { a.Id, a.Id, b.Id }, LeafIds(c));
            Assert.Same(aBars[0], c.Measures[0]);
            Assert.Same(aBars[1], c.Measures[1]);
            Assert.Equal(new int?[] { 60, 62, 64 }, c.Measures.Select(PitchIn));
            Assert.True(kept.ContainsKey(a2.Id));

            // Ctrl+Shift+Z: the division again, A1 with A's bars, A2 with its own bar back.
            form.Members[0] = a;
            SketchLeafBars.Apply(c, form, kept: kept, passedFrom: passedFrom);
            Assert.Equal(new[] { a1.Id, a1.Id, a2.Id, b.Id }, LeafIds(c));
            Assert.Equal(new int?[] { 60, 62, null, 64 }, c.Measures.Select(PitchIn));
        }

        [Fact]
        public void Going_back_over_the_first_division_gives_the_composition_its_bars_back()
        {
            var c = Comp(2);
            Note(c, 1, 60);
            Note(c, 2, 62);
            var bars = c.Measures.ToList();
            var (a, b) = (S("A"), S("B"));
            var form = new FormDefinition { Members = { a, b } };
            var kept = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<Measure>>();
            var passedFrom = new System.Collections.Generic.Dictionary<string, string>();
            SketchLeafBars.Apply(c, form, kept: kept, passedFrom: passedFrom);
            Assert.Equal(new[] { a.Id, a.Id, b.Id }, LeafIds(c));

            form.Members.Clear();   // Ctrl+Z
            var plan = SketchLeafBars.Plan(c, form, kept, passedFrom);
            Assert.False(plan.GoneHoldNotes);
            SketchLeafBars.Apply(c, form, plan, kept, passedFrom);
            Assert.Equal(new string?[] { null, null }, LeafIds(c));
            Assert.Equal(bars, c.Measures);
            Assert.Equal(new int?[] { 60, 62 }, c.Measures.Select(PitchIn));
        }

        [Fact]
        public void Taking_a_sections_parts_away_by_hand_still_takes_their_bars()
        {
            // Not going back (no record given to the plan): the parts' bars go, as before.
            var a = S("A");
            var form = new FormDefinition { Members = { a, S("B") } };
            var c = Comp(1);
            var passedFrom = new System.Collections.Generic.Dictionary<string, string>();
            SketchLeafBars.Apply(c, form, passedFrom: passedFrom);
            Note(c, 1, 60);
            a.Subsections.Add(S("A1"));
            a.Subsections.Add(S("A2"));
            SketchLeafBars.Apply(c, form, passedFrom: passedFrom);

            a.Subsections.Clear();
            var plan = SketchLeafBars.Plan(c, form);
            Assert.True(plan.GoneHoldNotes);
            Assert.Equal(new FormTimelineMember?[] { a }, plan.LeavesWithoutBars);
        }

        [Fact]
        public void Bars_made_in_the_score_join_the_bar_before_them()
        {
            var (a, b) = (S("A"), S("B"));
            var form = new FormDefinition { Members = { a, b } };
            var c = Comp(1);
            SketchLeafBars.Apply(c, form);

            c.InsertMeasureLike(1, c.Measures[0]);   // after A's bar, naming no leaf
            c.InsertMeasureLike(0, c.Measures[0]);   // before everything
            var plan = SketchLeafBars.Plan(c, form);
            Assert.Empty(plan.Gone);
            Assert.Empty(plan.LeavesWithoutBars);

            SketchLeafBars.Apply(c, form, plan);
            Assert.Equal(new[] { a.Id, a.Id, a.Id, b.Id }, LeafIds(c));
        }

        [Fact]
        public void An_emptied_division_is_a_leaf_again_with_one_new_bar()
        {
            var (s1, s2) = (S("S1"), S("S2"));
            var division = new FormDivision { Label = "D", Sections = { s1, s2 } };
            var form = new FormDefinition { Members = { division } };
            var c = Comp(1);
            SketchLeafBars.Apply(c, form);
            Assert.Equal(new[] { s1.Id, s2.Id }, LeafIds(c));

            division.Sections.Clear();
            SketchLeafBars.Apply(c, form);
            Assert.Equal(new[] { division.Id }, LeafIds(c));
        }

        [Fact]
        public void A_sketch_emptied_leaves_the_composition_one_bar_of_its_own()
        {
            var (a, b) = (S("A"), S("B"));
            var form = new FormDefinition { Members = { a, b } };
            var c = Comp(1);
            SketchLeafBars.Apply(c, form);

            form.Members.Clear();
            var result = SketchLeafBars.Apply(c, form);
            Assert.Equal(2, result.Removed);
            Assert.Equal(1, result.Added);
            Assert.Equal(new string?[] { null }, LeafIds(c));
        }

        [Fact]
        public void The_Add_bars_window_adds_at_the_beginning_and_the_end_of_the_clicked_bars_leaf()
        {
            var (a, b, d) = (S("A"), S("B"), S("C"));
            var form = new FormDefinition { Members = { a, b, d } };
            var c = Comp(1);
            SketchLeafBars.Apply(c, form);
            Note(c, 1, 60);
            Note(c, 3, 64);
            var bOld = c.Measures[1];
            var marker = new ZyKeySignature(IdiomSignature.FromKey(new KeySignature(4, 0, "Major")));
            Assert.NotNull(MarkerPlacement.PlaceMarker(c.Measures, bOld.StartTime, marker, 1));

            int added = BarInsertion.Apply(c, 1, new BarInsertion.Counts(0, 0, 2, 3));

            Assert.Equal(5, added);
            Assert.Equal(new[] { a.Id, b.Id, b.Id, b.Id, b.Id, b.Id, b.Id, d.Id }, LeafIds(c));
            Assert.Same(bOld, c.Measures[3]);
            Assert.Equal(60, PitchIn(c.Measures[0]));   // A untouched
            Assert.Equal(64, PitchIn(c.Measures[7]));   // C after B's new bars
            // B still opens with its key: the marker moved to B's new first bar.
            Assert.Empty(bOld.GetChannelBar(1)!.Events.OfType<ZyKeySignature>());
            Assert.Single(c.Measures[1].GetChannelBar(1)!.Events.OfType<ZyKeySignature>());
            Assert.False(SketchLeafBars.Plan(c, form).ChangesAnything);

            // In an undivided piece the beginning and the end are the piece's, as before D544.
            var whole = Comp(2);
            Assert.Equal(2, BarInsertion.Apply(whole, 1, new BarInsertion.Counts(0, 0, 1, 1)));
            Assert.Equal(4, whole.Measures.Count);
        }

        [Fact]
        public void A_form_put_on_the_timeline_twice_gets_ids_of_its_own()
        {
            var form = new FormDefinition();
            var first = new FormDefinition { Members = { S("A"), S("B") } };
            var second = new FormDefinition { Members = { S("A"), S("B") } };
            // The second copy carries the ids the first was saved with.
            second.Members[0].Id = first.Members[0].Id;
            second.Members[1].Id = first.Members[1].Id;

            SketchFormOperations.AppendForm(form, first);
            SketchFormOperations.AppendForm(form, second);
            Assert.Equal(4, form.Members.Select(m => m.Id).Distinct().Count());

            // Two members sharing an id: the later is given a new one.
            var shared = new FormDefinition { Members = { S("X"), S("Y") } };
            shared.Members[1].Id = shared.Members[0].Id;
            Assert.Equal(1, SketchLeaves.MakeIdsUnique(shared));
            Assert.NotEqual(shared.Members[0].Id, shared.Members[1].Id);
        }

        [Fact]
        public void The_leaves_and_their_bars_are_saved_and_read_back()
        {
            var c = Comp(1);
            c.SketchForm.Members.Add(S("A"));
            c.SketchForm.Members.Add(new FormDivision { Label = "D", Sections = { S("D1"), S("D2") } });
            SketchLeafBars.Apply(c, c.SketchForm);
            var ids = LeafIds(c);

            string folder = Path.Combine(Path.GetTempPath(), "ZylafaunLeafBars-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, "leaves.zycomp");
                CompositionFileService.Save(c, path);
                var loaded = CompositionFileService.Load(path).Composition;

                Assert.Equal(ids, LeafIds(loaded));
                Assert.Equal(SketchLeaves.Of(c.SketchForm).Select(l => l!.Id), SketchLeaves.Of(loaded.SketchForm).Select(l => l!.Id));
                Assert.False(SketchLeafBars.Plan(loaded, loaded.SketchForm).ChangesAnything);
            }
            finally
            {
                try { Directory.Delete(folder, recursive: true); } catch { }
            }
        }
    }
}

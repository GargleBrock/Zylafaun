using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Settings;
using Fixture = Zylafaun.Tests.GroupLengthKeyTests.Fixture;
using Kind = Zylafaun.ViewModels.PianoRollViewModel.RestKeyTarget;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D439 sixth amendment (his order 2026-12-24, "yes, rest and artifact keys too"): a rest key
    /// or an artifact key with several notes selected does to every one of them what it does to
    /// one, under every entry of the piano roll keypad's list. Readings are written
    /// start:length:pitch in quarters, "r" a rest, "a" an artifact, "t" a tie to the next.
    /// </summary>
    public class GroupRestKeyTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private static readonly MetricLength Quarter = new(4), Eighth = new(8), Half = new(2);

        private static void Run(RowStreamMode entry, Action body) => GroupLengthKeyTests.Run(entry, body);

        private static string Start(Fixture p, int ch, int words) => string.Join(" ", p.Line(ch).Split(' ').Take(words));

        // ── One voice ───────────────────────────────────────────────────

        [Theory]
        [InlineData(RowStreamMode.Insert)]
        [InlineData(RowStreamMode.Resize)]
        public void A_rest_goes_before_every_selected_note_and_one_undo_takes_them_back(RowStreamMode entry)
        {
            Run(entry, () =>
            {
                var p = new Fixture(1, "0:1:72 1:1:74 2:1:76 3:1:77");
                p.Select((1, 0), (1, 2));
                Assert.Equal(2, p.Lane.TryGiveSelectionRests(Eighth, artifact: false));
                Assert.Equal("0:0.5:r .5:1:72 1.5:1:74 2.5:0.5:r 3:1:76 4:1:77", Start(p, 1, 6));
                Assert.Equal(new[] { 72, 76 }, p.SelectedPitches());   // a second key inserts again
                p.Covered();
                UndoRedoManager.Instance.Undo();
                Assert.Equal("0:1:72 1:1:74 2:1:76 3:1:77", Start(p, 1, 4));
                p.Covered();
            });
        }

        [Theory]
        [InlineData(RowStreamMode.Overwrite)]
        [InlineData(RowStreamMode.Decompose)]
        public void The_front_of_every_selected_note_becomes_the_rest(RowStreamMode entry)
        {
            Run(entry, () =>
            {
                var p = new Fixture(1, "0:1:72 1:1:74 2:2:76 4:1:77");
                p.Select((1, 0), (1, 2));
                Assert.Equal(2, p.Lane.TryGiveSelectionRests(Eighth, artifact: true));
                Assert.Equal("0:0.5:a .5:.5:72 1:1:74 2:0.5:a 2.5:1.5:76 4:1:77", Start(p, 1, 6));
                Assert.All(p.Selection(), e => Assert.IsType<ZyArtifact>(e));   // the new events, as with one note
                Assert.Equal(2, p.Selection().Count);
                p.Covered();
            });
        }

        [Fact]
        public void Where_nothing_moves_a_longer_rest_stops_at_the_next_selected_note()
        {
            Run(RowStreamMode.Overwrite, () =>
            {
                var p = new Fixture(1, "0:1:72 1:1:74 2:1:76 3:1:77 4:2:79");
                p.Select((1, 0), (1, 1), (1, 3));
                p.Lane.TryGiveSelectionRests(Half, artifact: false);
                // 0-1 stops at the 74; 1-3 goes over the 76; 3-5 over the bar line and the 79's front.
                Assert.Equal("0:4:r 4:1:r 5:1:79", Start(p, 1, 3));
                p.Covered();
            });
        }

        [Fact]
        public void Selected_rests_are_left_alone_with_a_note_among_them()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var p = new Fixture(1, "0:1:72 2:1:76 3:1:77");
                p.SelectEvents(p.Events(1).Take(3).ToList());   // 72, the artifact after it, 76
                p.Lane.TryGiveSelectionRests(Eighth, artifact: false);
                Assert.Equal("0:0.5:r .5:1:72 1.5:1:a 2.5:0.5:r 3:1:76 4:1:77", Start(p, 1, 6));
                p.Covered();
            });
        }

        // ── Rests and artifacts alone ───────────────────────────────────

        [Fact]
        public void With_only_rests_and_artifacts_selected_each_becomes_what_the_key_names()
        {
            Run(RowStreamMode.Overwrite, () =>
            {
                var p = new Fixture(1, "1:1:72 3:1:74 4:4:76");
                p.SelectEvents(p.Events(1).Take(4).Where(e => e is ZyArtifact).ToList());
                Assert.Equal(2, p.Lane.TryGiveSelectionRests(Quarter, artifact: false));
                Assert.Equal("0:1:r 1:1:72 2:1:r 3:1:74", Start(p, 1, 4));
                p.Covered();
            });
        }

        [Fact]
        public void Under_Decompose_a_key_of_their_own_kind_splits_them_and_the_other_kind_changes_them()
        {
            Run(RowStreamMode.Decompose, () =>
            {
                var p = new Fixture(1, "1:1:72 3:1:74 4:4:76");
                p.SelectEvents(p.Events(1).Take(4).Where(e => e is ZyArtifact).ToList());
                Assert.Equal(2, p.Lane.TryGiveSelectionRests(Eighth, artifact: true));
                Assert.Equal("0:0.5:a 0.5:0.5:a 1:1:72 2:0.5:a 2.5:0.5:a 3:1:74", Start(p, 1, 6));
                Assert.Equal(4, p.Selection().Count);
                Assert.Equal(4, p.Lane.TryGiveSelectionRests(Eighth, artifact: false));
                Assert.Equal("0:1:r 1:1:72 2:1:r 3:1:74", Start(p, 1, 4));
                p.Covered();
            });
        }

        // ── A length key on rests and artifacts alone (D439 seventh amendment) ──

        /// <summary>
        /// His order 2026-12-25, "yes, every one of them": each becomes a note of the key's length on
        /// the row it is drawn on, the row of the note before it. The rests are halves at 1 and 4.
        /// </summary>
        [Theory]
        [InlineData(RowStreamMode.Overwrite, "0:1:72 1:1:72 2:1:r 3:1:74 4:1:74 5:1:r 6:1:76")]
        [InlineData(RowStreamMode.Decompose, "0:1:72 1:1:72 2:1:r 3:1:74 4:1:74 5:1:r 6:1:76")]
        [InlineData(RowStreamMode.Resize, "0:1:72 1:1:72 2:1:74 3:1:74 4:1:76")]
        [InlineData(RowStreamMode.ResizeAll, "0:1:72 1:1:72 2:1:74 3:1:74 4:1:76")]
        [InlineData(RowStreamMode.Insert, "0:1:72 1:1:72 2:1:74 3:1:74 4:1:76")]
        [InlineData(RowStreamMode.InsertAll, "0:1:72 1:1:72 2:1:74 3:1:74 4:1:76")]
        public void A_length_key_turns_every_selected_rest_into_a_note(RowStreamMode entry, string expected)
        {
            Run(entry, () =>
            {
                var p = new Fixture(1, "0:1:72 3:1:74 6:1:76");
                p.SelectEvents(p.Events(1).Where(e => e is ZyArtifact && e.MetricChronons == 2 * Q).Take(2).ToList());
                PianoRollStreamModeSetting.TestOverride = RowStreamMode.Overwrite;
                Assert.Equal(2, p.Lane.TryGiveSelectionRests(Half, artifact: false));
                PianoRollStreamModeSetting.TestOverride = entry;
                string before = p.Line(1);
                Assert.Equal(2, LengthKey(p, entry, Quarter));
                Assert.Equal(expected, Start(p, 1, expected.Split(' ').Length));
                Assert.Equal(new[] { 72, 74 }, p.SelectedPitches());   // the new notes, so a second key acts on them
                Assert.Equal(2, p.Selection().Count);
                p.Covered();
                UndoRedoManager.Instance.Undo();
                Assert.Equal(before, p.Line(1));
            });
        }

        [Fact]
        public void Where_nothing_moves_a_longer_note_stops_at_the_next_selected_rest()
        {
            Run(RowStreamMode.Overwrite, () =>
            {
                var p = new Fixture(1, "0:1:72 2:1:74 3:.5:76 4:4:77");
                p.SelectEvents(p.Events(1).Where(e => e is ZyArtifact).Take(2).ToList());   // 1-2 and 3.5-4
                p.Lane.TrySetSelectionLength(new MetricLength(1));
                // The first stops at the second; the second goes over the bar line, in tied parts, and over the 77's front.
                Assert.Equal("0:1:72 1:2.5:72 3.5:.5:76t 4:3.5:76 7.5:.5:77", Start(p, 1, 5));
                p.Covered();
            });
        }

        [Fact]
        public void Rests_of_a_triplet_become_notes_inside_it()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var p = new Fixture(1, "0:1:72 2:1:76 3:1:77");
                p.SelectEvents(p.Triplet(1, 1).Take(2));
                p.Lane.TryGiveSelectionRests(Eighth, artifact: false);
                Assert.Equal(2, p.Lane.TrySetSelectionLength(Eighth));
                var group = Assert.Single(TupletGroups.GroupsIn(p.Piece.Measures[0].GetChannelBar(1)!));
                Assert.All(group.Members, m => { Assert.IsType<ZyNote>(m); Assert.Equal(Q / 3, m.MetricChronons); });
                Assert.Equal("2:1:76 3:1:77", string.Join(" ", p.Reading(1).Split(' ').TakeLast(2)));   // nothing moved
                p.Covered();
            });
        }

        /// <summary>The notes alone, a tied note whole: notes moved one key at a time are cut at bar lines they cross on the way.</summary>
        private static string Sounding(Fixture p) => string.Join(" ", p.LogicalNotes().Select(c => $"{c[0].Channel}:{c[0].AbsoluteStartTime}:{p.LogicalLength(c[0])}:{c[0].MidiNoteNum}"));

        private static int LengthKey(Fixture p, RowStreamMode entry, MetricLength length)
            => entry == RowStreamMode.Decompose ? p.Lane.TryDecomposeSelection(length) : p.Lane.TrySetSelectionLength(length);

        /// <summary>
        /// Random pieces of three voices: every selected rest or artifact becomes a note, every bar
        /// stays covered once, one undo restores all; and in one voice the key does to several what it
        /// does to each alone, the last first.
        /// </summary>
        [Theory]
        [InlineData(RowStreamMode.Insert)]
        [InlineData(RowStreamMode.InsertAll)]
        [InlineData(RowStreamMode.Resize)]
        [InlineData(RowStreamMode.ResizeAll)]
        [InlineData(RowStreamMode.Overwrite)]
        [InlineData(RowStreamMode.Decompose)]
        public void Random_rests_all_become_notes_as_each_does_alone(RowStreamMode entry)
        {
            var faults = new List<string>();
            int changed = 0, compared = 0;
            bool moves = entry is not (RowStreamMode.Overwrite or RowStreamMode.Decompose);
            Run(entry, () =>
            {
                var lengths = new[] { new MetricLength(1), Half, Quarter, Eighth, new MetricLength(16), new MetricLength(4, 1) };
                for (int seed = 1; seed <= 150 && faults.Count < 3; seed++)
                {
                    var rng = new Random(seed);
                    var length = lengths[rng.Next(lengths.Length)];
                    ulong asked = length.GetDurationInChronons();

                    var p = Fixture.Random(new Random(seed), voices: 3);
                    var picked = p.AllEvents().Where(e => e is ZyRest or ZyArtifact).Where(_ => rng.Next(2) == 0).Take(6).ToList();
                    if (picked.Count >= 2)
                    {
                        UndoRedoManager.Instance.Clear();
                        string before = p.Describe();
                        p.SelectEvents(picked);
                        var starts = picked.Select(e => (e.Channel, e.AbsoluteStartTime)).ToHashSet();
                        int count = LengthKey(p, entry, length);
                        string after = p.Describe();
                        string? fault = p.Fault() ?? (count != picked.Count ? $"{count} of {picked.Count} changed" : null);
                        if (moves && picked.Any(e => e.OwningBar != null)) fault ??= "a selected rest still stands";
                        if (!moves && !starts.SetEquals(p.Selection().Select(e => (e.Channel, e.AbsoluteStartTime)))) fault ??= "a note is not where its rest began";
                        var made = p.Selection();
                        if (made.Count != picked.Count || made.Any(e => e is not ZyNote || e.OwningBar == null)) fault ??= "the notes made are not what is selected";
                        if (fault == null && moves && made.Cast<ZyNote>().Any(n => p.LogicalLength(n) != asked)) fault = "a note of another length";
                        UndoRedoManager.Instance.Undo();
                        if (p.Describe() != before) fault ??= "one undo did not restore it";
                        if (fault != null) faults.Add($"seed {seed}, {length.GetDescription()}: {fault}\nBEFORE\n{before}\nAFTER\n{after}");
                        changed++;
                    }

                    // One voice, after its first note, no rest shorter than the key where nothing moves.
                    var a = Fixture.Random(new Random(seed), voices: 1);
                    var b = Fixture.Random(new Random(seed), voices: 1);
                    List<ChannelEvent> Rests(Fixture f)
                    {
                        ulong first = f.Events(1).OfType<ZyNote>().First().AbsoluteStartTime;
                        return f.Events(1).Where(e => e is ZyRest or ZyArtifact && e.AbsoluteStartTime > first && e.AbsoluteStartTime < 16 * Q
                                                      && (moves || e.MetricChronons >= asked)).Take(3).ToList();
                    }
                    var alone = Rests(a);
                    var group = Rests(b);
                    if (alone.Count < 2) continue;
                    string was = a.Describe();
                    foreach (var rest in Enumerable.Reverse(alone)) a.Lane.TryRetypeRest(rest, length, Kind.Note);
                    b.SelectEvents(group);
                    LengthKey(b, entry, length);
                    compared++;
                    if (Sounding(a) != Sounding(b))
                        faults.Add($"seed {seed}, {length.GetDescription()} on {string.Join(" ", group.Select(e => e.AbsoluteStartTime / (double)Q))}\nBEFORE\n{was}\nALONE\n{a.Describe()}\nGROUP\n{b.Describe()}");
                }
            });
            Assert.True(faults.Count == 0, faults.Count + " faults\n" + faults.FirstOrDefault());
            Assert.True(changed > 80 && compared > 15, $"{changed} pieces changed, {compared} compared");
        }

        // ── Several voices, chords, tuplets ─────────────────────────────

        [Fact]
        public void Insert_all_opens_the_time_once_for_the_notes_that_begin_together()
        {
            Run(RowStreamMode.InsertAll, () =>
            {
                var p = new Fixture(3, "0:1:72 1:1:74", "0:1:64 1:1:65", "0:1:48 1:1:50");
                p.Select((1, 1), (2, 1));
                p.Lane.TryGiveSelectionRests(Quarter, artifact: false);
                Assert.Equal("0:1:72 1:1:r 2:1:74", Start(p, 1, 3));
                Assert.Equal("0:1:64 1:1:r 2:1:65", Start(p, 2, 3));
                Assert.Equal("0:1:48 1:1:a 2:1:50", Start(p, 3, 3));
                p.Covered();
            });
        }

        [Theory]
        [InlineData(RowStreamMode.Resize)]
        [InlineData(RowStreamMode.ResizeAll)]
        [InlineData(RowStreamMode.Insert)]
        [InlineData(RowStreamMode.Overwrite)]
        [InlineData(RowStreamMode.Decompose)]
        public void A_chord_in_the_group_becomes_one_rest_as_a_chord_alone_does(RowStreamMode entry)
        {
            Run(entry, () =>
            {
                foreach (var length in new[] { Eighth, Quarter, Half, new MetricLength(1) })
                {
                    Fixture Piece() { var p = new Fixture(2, "0:1:72 1:1:74 4:1:76 5:2:77", "0:2:60 2:2:62 4:4:64"); p.Chord(1, 2, 1, 60, 64, 67); return p; }
                    var alone = Piece();
                    var group = Piece();
                    alone.Lane.TryReplaceChordWithRest(alone.Events(1).OfType<ZyChord>().Single(), length, artifact: false);
                    var chord = group.Events(1).OfType<ZyChord>().Single();
                    // An artifact far from it, which the key leaves alone.
                    group.SelectEvents(new[] { chord, group.Events(2).Last(e => e is ZyArtifact) });
                    Assert.Equal(1, group.Lane.TryGiveSelectionRests(length, artifact: false));
                    Assert.Equal(alone.Describe(), group.Describe());
                    group.Covered();
                }
            });
        }

        [Theory]
        [InlineData(RowStreamMode.Resize)]
        [InlineData(RowStreamMode.Overwrite)]
        public void In_a_tuplet_the_key_is_the_written_value_and_the_brace_stands(RowStreamMode entry)
        {
            Run(entry, () =>
            {
                var p = new Fixture(1, "0:1:72 2:1:76 3:1:77");
                var members = p.Triplet(1, 1);
                p.SelectEvents(members.Take(2));
                p.Lane.TryGiveSelectionRests(Eighth, artifact: false);   // a written eighth: a third of the quarter
                var group = Assert.Single(TupletGroups.GroupsIn(p.Piece.Measures[0].GetChannelBar(1)!));
                Assert.Equal(new[] { typeof(ZyRest), typeof(ZyRest), typeof(ZyNote) }, group.Members.Select(m => m.GetType()));
                Assert.All(group.Members, m => Assert.Equal(Q / 3, m.MetricChronons));
                Assert.Equal("2:1:76 3:1:77", string.Join(" ", p.Reading(1).Split(' ').TakeLast(2)));   // nothing moved
                p.Covered();
            });
        }

        [Fact]
        public void A_triplet_and_a_note_outside_it_each_follow_their_own_rule()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var p = new Fixture(1, "0:1:72 2:1:76 3:1:77");
                var members = p.Triplet(1, 1);
                p.SelectEvents(new[] { p.Events(1).First(), members[0], p.Events(1).OfType<ZyNote>().Single(n => n.MidiNoteNum == 76 && n.AbsoluteStartTime == 2 * Q) });
                p.Lane.TryGiveSelectionRests(Eighth, artifact: false);
                var bar = p.Piece.Measures[0].GetChannelBar(1)!;
                var group = Assert.Single(TupletGroups.GroupsIn(bar));
                Assert.Equal(3 * Q / 2, group.Open.AbsoluteStartTime);   // the eighth before the 72 moved it, whole
                Assert.Equal(5 * Q / 2, group.Close.AbsoluteStartTime);
                Assert.IsType<ZyRest>(group.Members[0]);
                Assert.Equal("0:0.5:r .5:1:72", Start(p, 1, 2));
                Assert.Equal("3:1:76 4:1:77", string.Join(" ", p.Reading(1).Split(' ').TakeLast(2)));
                p.Covered();
            });
        }

        // ── Random pieces ───────────────────────────────────────────────

        /// <summary>
        /// Three voices of random notes, some tied: under every entry every bar stays covered once,
        /// no tie points at nothing, no selected note is lost where the music moves, the rest stands
        /// before it or in its place, and one undo restores all.
        /// </summary>
        [Theory]
        [InlineData(RowStreamMode.Insert)]
        [InlineData(RowStreamMode.InsertAll)]
        [InlineData(RowStreamMode.Resize)]
        [InlineData(RowStreamMode.ResizeAll)]
        [InlineData(RowStreamMode.Overwrite)]
        [InlineData(RowStreamMode.Decompose)]
        public void Random_groups_leave_every_bar_covered_and_every_selected_note_given_its_rest(RowStreamMode entry)
        {
            var faults = new List<string>();
            bool moves = entry is not (RowStreamMode.Overwrite or RowStreamMode.Decompose);
            Run(entry, () =>
            {
                var lengths = new[] { new MetricLength(1), Half, Quarter, Eighth, new MetricLength(16), new MetricLength(4, 1) };
                for (int seed = 1; seed <= 100 && faults.Count < 5; seed++)
                {
                    var rng = new Random(seed);
                    var p = Fixture.Random(rng, voices: 3);
                    for (int step = 0; step < 4; step++)
                    {
                        UndoRedoManager.Instance.Clear();
                        // Notes, or the rests and artifacts alone.
                        bool rests = rng.Next(3) == 0, artifact = rng.Next(2) == 0;
                        var picked = rests ? p.AllEvents().Where(e => e is ZyRest or ZyArtifact && rng.Next(4) == 0).Take(6).ToList()
                            : p.LogicalNotes().Where(_ => rng.Next(4) == 0).Take(9).Select(c => (ChannelEvent)c[0]).ToList();
                        if (picked.Count < 2) continue;
                        var length = lengths[rng.Next(lengths.Length)];
                        ulong asked = length.GetDurationInChronons();
                        string before = p.Describe();
                        var starts = picked.Select(e => (e.Channel, e.AbsoluteStartTime)).ToList();
                        p.SelectEvents(picked);
                        int count = p.Lane.TryGiveSelectionRests(length, artifact);
                        string after = p.Describe();
                        string? fault = p.Fault();
                        if (count < 0) fault ??= "no group found";
                        bool Right(ChannelEvent e) => artifact ? e is ZyArtifact : e is ZyRest;
                        if (fault == null && !rests && moves)
                            foreach (var note in picked.Cast<ZyNote>())
                                if (note.OwningBar == null) fault = $"selected {note.GetNoteName()} lost";
                                else if (!p.Events(note.Channel).Any(e => Right(e) && e.AbsoluteStartTime + (e.MetricChronons ?? 0) == note.AbsoluteStartTime))
                                    fault = $"nothing before {note.GetNoteName()} ch{note.Channel}";
                        if (fault == null && !moves && !(rests && entry == RowStreamMode.Decompose))
                            foreach (var (ch, at) in starts)
                                if (!p.Events(ch).Any(e => Right(e) && e.AbsoluteStartTime <= at && at < e.AbsoluteStartTime + (e.MetricChronons ?? 0)))
                                    fault = $"no {(artifact ? "artifact" : "rest")} at {at / (double)Q} ch{ch}";
                        if (p.Selection().Any(e => e.OwningBar == null)) fault ??= "something selected no longer stands";
                        if (fault == null && count > 0)
                        {
                            UndoRedoManager.Instance.Undo();
                            if (p.Describe() != before) fault = "one undo did not restore it";
                            else UndoRedoManager.Instance.Redo();
                        }
                        if (fault != null)
                        {
                            faults.Add($"seed {seed} step {step}, {length.GetDescription()} {(artifact ? "artifact" : "rest")} on {string.Join(" ", starts.Select(s => $"{s.AbsoluteStartTime / (double)Q}ch{s.Channel}"))}: {fault}\nBEFORE\n{before}\nAFTER\n{after}");
                            break;
                        }
                    }
                }
            });
            Assert.True(faults.Count == 0, faults.Count + " faults\n" + faults.FirstOrDefault());
        }

        /// <summary>
        /// A group that holds one note, and rests the key leaves alone, does what the key does to
        /// that note alone; and two rests, one already what the key names, what it does to the other.
        /// </summary>
        [Theory]
        [InlineData(RowStreamMode.Insert)]
        [InlineData(RowStreamMode.InsertAll)]
        [InlineData(RowStreamMode.Resize)]
        [InlineData(RowStreamMode.ResizeAll)]
        [InlineData(RowStreamMode.Overwrite)]
        [InlineData(RowStreamMode.Decompose)]
        public void A_group_does_to_one_what_the_key_does_to_it_alone(RowStreamMode entry)
        {
            var faults = new List<string>();
            int notes = 0, rests = 0;
            bool moves = entry is not (RowStreamMode.Overwrite or RowStreamMode.Decompose);
            Run(entry, () =>
            {
                var lengths = new[] { new MetricLength(1), Half, Quarter, Eighth, new MetricLength(4, 1) };
                for (int seed = 1; seed <= 150 && faults.Count < 3; seed++)
                {
                    var rng = new Random(seed);
                    bool artifact = rng.Next(2) == 0;
                    var length = lengths[rng.Next(lengths.Length)];
                    ulong asked = length.GetDurationInChronons();
                    var kind = artifact ? Kind.Artifact : Kind.Rest;

                    var a = Fixture.Random(new Random(seed), voices: 3);
                    var b = Fixture.Random(new Random(seed), voices: 3);
                    var notesA = a.LogicalNotes();
                    int pick = rng.Next(notesA.Count);
                    var note = notesA[pick][0];
                    var twin = b.LogicalNotes()[pick][0];
                    if (b.AllEvents().FirstOrDefault(e => e is ZyRest or ZyArtifact) is { } filler)
                    {
                        string before = a.Describe();
                        if (moves) a.Lane.TryInsertBeforeNote(note, length, kind);
                        else a.Lane.TryReplaceNoteFrontWithRest(note, length, artifact);
                        b.SelectEvents(new[] { twin, filler });
                        b.Lane.TryGiveSelectionRests(length, artifact);
                        notes++;
                        if (a.Fault() is { } hole) faults.Add($"seed {seed}, the note alone: {hole}\nBEFORE\n{before}\nALONE\n{a.Describe()}");
                        if (a.Describe() != b.Describe())
                            faults.Add($"seed {seed}, {length.GetDescription()} {kind} on {note.GetNoteName()} ch{note.Channel}\nBEFORE\n{before}\nALONE\n{a.Describe()}\nGROUP\n{b.Describe()}");
                    }

                    // Two rests: the second, on another channel, already what the key names.
                    a = Fixture.Random(new Random(seed), voices: 3);
                    b = Fixture.Random(new Random(seed), voices: 3);
                    var fill = a.AllEvents().Where(e => e is ZyRest or ZyArtifact).ToList();
                    int one = rng.Next(Math.Max(1, fill.Count));
                    int other = fill.FindIndex(e => e.Channel != fill[one].Channel && e is ZyArtifact == artifact && e.MetricChronons == asked);
                    // Under the "all" entries the second would keep its own time from being taken out.
                    if (other < 0 || entry is RowStreamMode.InsertAll or RowStreamMode.ResizeAll) continue;
                    string was = a.Describe();
                    if (entry == RowStreamMode.Decompose && fill[one] is ZyArtifact == artifact) a.Lane.TryDecomposeRest(fill[one], length);
                    else a.Lane.TryRetypeRest(fill[one], length, kind);
                    var twins = b.AllEvents().Where(e => e is ZyRest or ZyArtifact).ToList();
                    b.SelectEvents(new[] { twins[one], twins[other] });
                    b.Lane.TryGiveSelectionRests(length, artifact);
                    rests++;
                    if (a.Fault() is { } gap) faults.Add($"seed {seed}, the rest alone: {gap}\nBEFORE\n{was}\nALONE\n{a.Describe()}");
                    if (a.Describe() != b.Describe())
                        faults.Add($"seed {seed}, {length.GetDescription()} {kind} on the {fill[one].GetType().Name} ch{fill[one].Channel}\nBEFORE\n{was}\nALONE\n{a.Describe()}\nGROUP\n{b.Describe()}");
                }
            });
            Assert.True(faults.Count == 0, faults.Count + " faults\n" + faults.FirstOrDefault());
            Assert.True(notes > 100 && (rests > 5 || entry is RowStreamMode.InsertAll or RowStreamMode.ResizeAll), $"{notes} notes, {rests} rests compared");
        }
    }
}

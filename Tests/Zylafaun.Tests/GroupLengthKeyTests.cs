using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D439 fifth amendment (his order 2026-12-24, "yes, all selected notes"): a length key or a
    /// dot key with several notes selected acts on every one of them, under every entry of the
    /// piano roll keypad's list. Readings are written start:length:pitch in quarters, notes only.
    /// </summary>
    public class GroupLengthKeyTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        // ── The plan alone ──────────────────────────────────────────────

        [Fact]
        public void Two_voices_lengthened_together_open_the_time_once()
        {
            var plan = new GroupLengthPlan(new[] { Item(1, 0, 1, 2), Item(2, 0, 1, 2) });
            Assert.Equal(2 * Q, plan.StartAt(Q));
            Assert.Equal(6 * Q, plan.StartAt(5 * Q));
        }

        [Fact]
        public void Two_voices_lengthened_out_of_step_keep_their_distance()
        {
            // Voice 1 sounds 0-2, voice 2 sounds 1-3; both become four quarters.
            var plan = new GroupLengthPlan(new[] { Item(1, 0, 2, 4), Item(2, 1, 2, 4) });
            Assert.Equal(1 * Q, plan.StartAt(1 * Q));
            Assert.Equal(4 * Q, plan.StartAt(2 * Q));
            Assert.Equal(5 * Q, plan.StartAt(3 * Q));
        }

        [Fact]
        public void Time_another_selected_note_needs_is_not_taken_out()
        {
            // A half over two quarters, the quarter key: the quarters keep the time.
            var plan = new GroupLengthPlan(new[] { Item(1, 0, 2, 1), Item(2, 0, 1, 1), Item(2, 1, 1, 1) });
            Assert.Equal(0UL, plan.TakenFrom(0, 8 * Q));
            Assert.Equal(2 * Q, plan.StartAt(2 * Q));
        }

        [Fact]
        public void Time_two_shortened_notes_share_is_taken_out_once()
        {
            var plan = new GroupLengthPlan(new[] { Item(1, 0, 2, 1), Item(2, 1, 2, 1) });
            Assert.Equal(1 * Q, plan.TakenFrom(0, 8 * Q));
            Assert.Equal(1 * Q, plan.StartAt(2 * Q));
            Assert.Equal(2 * Q, plan.StartAt(3 * Q));
        }

        [Fact]
        public void What_ends_at_an_insertion_stays_before_it()
        {
            var plan = new GroupLengthPlan(new[] { Item(1, 2, 1, 1, inserted: 1), Item(2, 2, 2, 2, inserted: 1) });
            Assert.Equal(2 * Q, plan.StartAt(2 * Q, beforeInserted: true));
            Assert.Equal(3 * Q, plan.StartAt(2 * Q));
            Assert.Equal(1 * Q, plan.StartAt(1 * Q));
        }

        private static GroupLengthPlan.Item Item(int ch, int start, int length, int newLength, int inserted = 0)
            => new(ch, (ulong)start * Q, (ulong)length * Q, (ulong)newLength * Q, (ulong)inserted * Q);

        // ── One voice ───────────────────────────────────────────────────

        [Fact]
        public void Resize_gives_every_selected_note_the_length_and_one_undo_takes_it_back()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var p = new Fixture(1, "0:1:72 1:1:74 2:1:76 3:1:77 4:2:79");
                p.Select((1, 0), (1, 2), (1, 4));
                Assert.Equal(3, p.Lane.TrySetSelectionLength(new MetricLength(8)));
                Assert.Equal("0:.5:72 .5:1:74 1.5:.5:76 2:1:77 3:.5:79", p.Reading(1));
                Assert.Equal(new[] { 72, 76, 79 }, p.SelectedPitches());
                p.Covered();
                UndoRedoManager.Instance.Undo();
                Assert.Equal("0:1:72 1:1:74 2:1:76 3:1:77 4:2:79", p.Reading(1));
                p.Covered();
            });
        }

        [Fact]
        public void Insert_puts_a_note_before_every_selected_note()
        {
            Run(RowStreamMode.Insert, () =>
            {
                var p = new Fixture(1, "0:1:72 1:1:74 2:1:76");
                p.Select((1, 0), (1, 1));
                p.Lane.TrySetSelectionLength(new MetricLength(8));
                Assert.Equal("0:.5:72 .5:1:72 1.5:.5:74 2:1:74 3:1:76", p.Reading(1));
                Assert.Equal(new[] { 72, 74 }, p.SelectedPitches());
                p.Covered();
            });
        }

        [Fact]
        public void Overwrite_moves_nothing_and_a_longer_note_stops_at_the_next_selected_one()
        {
            Run(RowStreamMode.Overwrite, () =>
            {
                var p = new Fixture(1, "0:1:72 1:1:74 2:1:76 3:1:77 4:2:79");
                p.Select((1, 0), (1, 2), (1, 3));
                p.Lane.TrySetSelectionLength(new MetricLength(2));
                Assert.Equal("0:2:72 2:1:76 3:1:77t 4:1:77 5:1:79", p.Reading(1));   // the 77 over the bar line
                p.Covered();
            });
        }

        [Fact]
        public void A_note_tied_over_a_bar_line_is_one_note()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var p = new Fixture(1, "3:1:72t 4:1:72 5:1:74 6:1:76");
                p.Select((1, 3), (1, 4), (1, 5));
                Assert.Equal(2, p.Lane.TrySetSelectionLength(new MetricLength(2, 1)));   // both dotted halves
                Assert.Equal("3:1:72t 4:2:72 6:2:74t 8:1:74 9:1:76", p.Reading(1));
                p.Covered();
            });
        }

        [Fact]
        public void A_dot_key_gives_every_selected_note_its_dot_and_takes_them_off_again()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var p = new Fixture(1, "0:1:72 1:2:74 3:1:76");
                p.Select((1, 0), (1, 1));
                p.Lane.TryToggleSelectionDots(1);
                Assert.Equal("0:1.5:72 1.5:2.5:74t 4:.5:74 4.5:1:76", p.Reading(1));
                p.Lane.TryToggleSelectionDots(1);
                Assert.Equal("0:1:72 1:2:74 3:1:76", p.Reading(1).Replace("t 4:", "+"));
                p.Covered();
            });
        }

        // ── Several voices ──────────────────────────────────────────────

        [Fact]
        public void Resize_all_moves_every_voice_once_when_notes_of_two_voices_change_together()
        {
            Run(RowStreamMode.ResizeAll, () =>
            {
                var p = new Fixture(3, "0:1:72 1:1:74 2:1:76", "0:1:64 1:1:65 2:1:67", "0:2:48 2:1:50");
                p.Select((1, 0), (2, 0));
                p.Lane.TrySetSelectionLength(new MetricLength(2));
                Assert.Equal("0:2:72 2:1:74 3:1:76", p.Reading(1));
                Assert.Equal("0:2:64 2:1:65 3:1:67", p.Reading(2));
                Assert.Equal("0:2:48 3:1:50", p.Reading(3));   // sounding across the opened time, it stands
                p.Covered();
            });
        }

        [Fact]
        public void Resize_all_loses_no_selected_note()
        {
            Run(RowStreamMode.ResizeAll, () =>
            {
                var p = new Fixture(2, "0:2:72 2:2:74 4:2:76", "0:1:60 1:1:62 2:1:64 3:1:65 4:2:67");
                p.Select((1, 0), (1, 2), (2, 0), (2, 1), (2, 2), (2, 3));
                p.Lane.TrySetSelectionLength(new MetricLength(4));
                Assert.Equal("0:1:72 2:1:74 4:2:76", p.Reading(1));
                Assert.Equal("0:1:60 1:1:62 2:1:64 3:1:65 4:2:67", p.Reading(2));
                p.Covered();
            });
        }

        [Fact]
        public void Resize_all_closes_up_once_when_both_voices_can()
        {
            Run(RowStreamMode.ResizeAll, () =>
            {
                var p = new Fixture(2, "0:2:72 2:2:74 4:2:76", "0:2:60 2:2:64 4:2:67");
                p.Select((1, 0), (1, 2), (2, 0), (2, 2));
                p.Lane.TrySetSelectionLength(new MetricLength(4));
                Assert.Equal("0:1:72 1:1:74 2:2:76", p.Reading(1));
                Assert.Equal("0:1:60 1:1:64 2:2:67", p.Reading(2));
                p.Covered();
            });
        }

        [Fact]
        public void Insert_all_opens_the_time_once_for_the_notes_that_begin_together()
        {
            Run(RowStreamMode.InsertAll, () =>
            {
                var p = new Fixture(3, "0:1:72 1:1:74", "0:1:64 1:1:65", "0:1:48 1:1:50");
                p.Select((1, 1), (2, 1));
                p.Lane.TrySetSelectionLength(new MetricLength(4));
                Assert.Equal("0:1:72 1:1:74 2:1:74", p.Reading(1));
                Assert.Equal("0:1:64 1:1:65 2:1:65", p.Reading(2));
                Assert.Equal("0:1:48 2:1:50", p.Reading(3));
                p.Covered();
            });
        }

        [Fact]
        public void A_selected_chord_takes_the_length_with_the_notes()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var p = new Fixture(1, "0:1:72 1:1:74 2:1:76");
                var chord = p.Chord(1, 3, 1, 60, 64, 67);
                p.Select((1, 0), (1, 3));
                Assert.Contains(chord, p.Selection());
                p.Lane.TrySetSelectionLength(new MetricLength(2));
                Assert.Equal("0:2:72 2:1:74 3:1:76", p.Reading(1));
                Assert.Equal(4 * Q, chord.AbsoluteStartTime);
                Assert.Equal(2 * Q, chord.MetricChronons);
                p.Covered();
            });
        }

        // ── Tuplets ─────────────────────────────────────────────────────

        [Fact]
        public void A_selected_triplet_takes_the_key_as_its_written_value_and_keeps_its_brace()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var p = new Fixture(1, "0:1:72 2:1:76 3:1:77");
                var members = p.Triplet(1, 1);
                p.SelectEvents(members.Append(p.Events(1).First()));
                p.Lane.TrySetSelectionLength(new MetricLength(4));   // written eighths become written quarters
                var group = Assert.Single(TupletGroups.GroupsIn(p.Piece.Measures[0].GetChannelBar(1)!));
                Assert.Equal(members, group.Members);
                Assert.All(members, n => Assert.Equal(2 * Q / 3, n.MetricChronons));
                Assert.Equal(Q, group.Open.AbsoluteStartTime);
                Assert.Equal(3 * Q, group.Close.AbsoluteStartTime);
                Assert.Equal("3:1:76 4:1:77", string.Join(" ", p.Reading(1).Split(' ').TakeLast(2)));
                p.Covered();
            });
        }

        [Fact]
        public void A_triplet_that_only_moves_goes_whole_also_to_the_end_of_a_bar()
        {
            Run(RowStreamMode.Resize, () =>
            {
                var p = new Fixture(1, "0:1:72 1:1:74 3:1:77");
                var members = p.Triplet(1, 2);
                p.Select((1, 0), (1, 1));
                p.Lane.TrySetSelectionLength(new MetricLength(4, 1));   // a quarter later in all: the last beat of bar 1
                var group = Assert.Single(TupletGroups.GroupsIn(p.Piece.Measures[0].GetChannelBar(1)!));
                Assert.Equal(members, group.Members);
                Assert.Equal(4 * Q, group.Close.AbsoluteStartTime);
                p.Covered();
            });
        }

        // ── Random pieces ───────────────────────────────────────────────

        /// <summary>
        /// Three voices of random notes, some tied, some rests: under every entry each selected note
        /// has the length asked for (or, under Insert, a note before it), none is lost, every bar of
        /// every voice is covered exactly once, no tie points at nothing, and one undo restores all.
        /// </summary>
        [Theory]
        [InlineData(RowStreamMode.Insert)]
        [InlineData(RowStreamMode.InsertAll)]
        [InlineData(RowStreamMode.Resize)]
        [InlineData(RowStreamMode.ResizeAll)]
        [InlineData(RowStreamMode.Overwrite)]
        public void Random_groups_leave_every_bar_covered_and_every_selected_note_changed(RowStreamMode entry)
        {
            var faults = new List<string>();
            Run(entry, () =>
            {
                var lengths = new[] { new MetricLength(1), new MetricLength(2), new MetricLength(4), new MetricLength(8), new MetricLength(16), new MetricLength(4, 1) };
                for (int seed = 1; seed <= 120 && faults.Count < 5; seed++)
                {
                    var rng = new Random(seed);
                    var p = Fixture.Random(rng, voices: 3);
                    for (int step = 0; step < 4; step++)
                    {
                        UndoRedoManager.Instance.Clear();
                        var notes = p.LogicalNotes();
                        var picked = notes.Where(_ => rng.Next(4) == 0).Take(9).ToList();
                        if (picked.Count < 2) continue;
                        var length = lengths[rng.Next(lengths.Length)];
                        string before = p.Describe();
                        p.SelectEvents(picked.Select(c => (ChannelEvent)c[0]));
                        int count = p.Lane.TrySetSelectionLength(length);
                        string after = p.Describe();
                        string? fault = p.Fault();
                        ulong asked = length.GetDurationInChronons();
                        foreach (var chain in picked)
                        {
                            if (fault != null) break;
                            var head = chain[0];
                            if (head.OwningBar == null) { fault = $"selected {head.GetNoteName()} lost"; break; }
                            ulong now = p.LogicalLength(head);
                            if (entry is RowStreamMode.Resize or RowStreamMode.ResizeAll && now != asked) fault = $"{head.GetNoteName()} ch{head.Channel} is {now / (double)Q} quarters";
                            if (entry is RowStreamMode.Insert or RowStreamMode.InsertAll && !p.HasNoteBefore(head, asked)) fault = $"no note before {head.GetNoteName()} ch{head.Channel}";
                        }
                        if (fault == null && count > 0)
                        {
                            UndoRedoManager.Instance.Undo();
                            if (p.Describe() != before) fault = "one undo did not restore it";
                            else UndoRedoManager.Instance.Redo();
                        }
                        if (fault != null)
                        {
                            faults.Add($"seed {seed} step {step}, {length.GetDescription()} on {string.Join(" ", picked.Select(c => $"{c[0].GetNoteName()}ch{c[0].Channel}"))}: {fault}\nBEFORE\n{before}\nAFTER\n{after}");
                            break;
                        }
                    }
                }
            });
            Assert.True(faults.Count == 0, faults.FirstOrDefault());
        }

        /// <summary>
        /// A group holding one note (and a rest) does what the key does to that note alone: the
        /// same music, rests and artifacts in every voice, no blank time, and no tied note torn in
        /// two (the one-note push did both in the other voices until 2026-12-24).
        /// </summary>
        [Theory]
        [InlineData(RowStreamMode.Insert)]
        [InlineData(RowStreamMode.InsertAll)]
        [InlineData(RowStreamMode.Resize)]
        [InlineData(RowStreamMode.ResizeAll)]
        [InlineData(RowStreamMode.Overwrite)]
        public void One_note_with_a_rest_does_what_the_note_does_alone(RowStreamMode entry)
        {
            var faults = new List<string>();
            Run(entry, () =>
            {
                var lengths = new[] { new MetricLength(1), new MetricLength(2), new MetricLength(4), new MetricLength(8), new MetricLength(4, 1) };
                for (int seed = 1; seed <= 150 && faults.Count < 3; seed++)
                {
                    var rng = new Random(seed);
                    var a = Fixture.Random(new Random(seed), voices: 3);
                    var b = Fixture.Random(new Random(seed), voices: 3);
                    var notesA = a.LogicalNotes();
                    int pick = rng.Next(notesA.Count);
                    var note = notesA[pick][0];
                    var twin = b.LogicalNotes()[pick][0];
                    var rest = b.AllEvents().FirstOrDefault(e => e is ZyRest or ZyArtifact);
                    if (rest == null) continue;
                    var length = lengths[rng.Next(lengths.Length)];
                    string before = a.Describe();
                    if (entry is RowStreamMode.Insert or RowStreamMode.InsertAll)
                        a.Lane.TryInsertBeforeNote(note, length, Zylafaun.ViewModels.PianoRollViewModel.RestKeyTarget.Note);
                    else
                        a.Lane.TrySetLogicalNoteLength(note, length);
                    b.SelectEvents(new[] { (ChannelEvent)twin, rest });
                    b.Lane.TrySetSelectionLength(length);
                    if (a.Fault() is { } hole)
                        faults.Add($"seed {seed}, the note alone: {hole}\nBEFORE\n{before}\nALONE\n{a.Describe()}");
                    if (a.Describe() != b.Describe())
                        faults.Add($"seed {seed}, {length.GetDescription()} on {note.GetNoteName()} ch{note.Channel}\nBEFORE\n{before}\nALONE\n{a.Describe()}\nGROUP\n{b.Describe()}");
                }
            });
            Assert.True(faults.Count == 0, faults.FirstOrDefault());
        }

        // ── The piece ───────────────────────────────────────────────────

        internal sealed class Fixture
        {
            public readonly Composition Piece;
            public readonly NoteChannelLane Lane;
            private readonly int _voices;

            /// <summary>Each voice as start:length:pitch in quarters, "t" tying a note to the next.</summary>
            public Fixture(int voices, params string[] lines) : this(voices, lines, 6) { }

            private Fixture(int voices, string[] lines, int bars)
            {
                _voices = voices;
                Piece = new Composition(surfaceChannelCount: voices, initialMeasureCount: bars);
                var measures = Piece.Measures.ToList();
                for (int v = 0; v < lines.Length; v++)
                {
                    ZyNote? open = null;
                    foreach (var word in lines[v].Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = word.TrimEnd('t').Split(':');
                        double start = double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                        double length = double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                        Duration.TryExactWrittenValue((ulong)(length * Q), out var written);
                        var note = NotePlacement.PlaceNote(measures, Piece.ChannelCount, (ulong)(start * Q), int.Parse(parts[2]), written, 90, v + 1)!;
                        if (open != null) { open.TiedRight = true; note.TiedLeft = true; }
                        open = word.EndsWith("t") ? note : null;
                    }
                }
                Lane = new NoteChannelLane { Composition = Piece, ChannelIndices = Enumerable.Range(1, voices).ToList() };
                UndoRedoManager.Instance.Clear();
            }

            public static Fixture Random(Random rng, int voices)
            {
                var lines = new string[voices];
                for (int v = 0; v < voices; v++)
                {
                    var words = new List<string>();
                    double at = 0;
                    int pitch = 40 + 12 * v;
                    while (at < 14)
                    {
                        double left = 4 - at % 4;
                        double length = new[] { .5, 1, 1, 2, 2, 3, 4 }[rng.Next(7)];
                        if (length > left) length = left is .5 or 1 or 2 or 3 ? left : .5;
                        if (rng.Next(6) == 0) { at += length; continue; }   // left as filler
                        bool tied = at + length < 14 && rng.Next(4) == 0;
                        words.Add(FormattableString.Invariant($"{at}:{length}:{pitch}{(tied ? "t" : "")}"));
                        at += length;
                        if (!tied) { pitch = 40 + 12 * v + rng.Next(12); continue; }
                        double next = Math.Min(4 - at % 4, rng.Next(2) == 0 ? 1 : .5);
                        words.Add(FormattableString.Invariant($"{at}:{next}:{pitch}"));
                        at += next;
                        pitch = 40 + 12 * v + rng.Next(12);
                    }
                    lines[v] = string.Join(" ", words);
                }
                return new Fixture(voices, lines, 5);
            }

            public ZyChord Chord(int channel, int quarter, int quarters, params int[] pitches)
            {
                var measure = Piece.Measures[quarter / 4];
                var chord = new ZyChord
                {
                    Channel = channel, MetricChronons = (ulong)quarters * Q, RootMidiNoteNum = pitches[0],
                    StartTime = (ulong)(quarter % 4) * Q, AbsoluteStartTime = (ulong)quarter * Q, MeasureNumber = measure.MeasureNumber
                };
                foreach (int p in pitches)
                    chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 90, Channel = channel, MetricChronons = (ulong)quarters * Q });
                measure.GetChannelBar(channel)!.AddEvent(chord);
                return chord;
            }

            /// <summary>Three written eighths in the time of the quarter given, with their brace.</summary>
            public List<ChannelEvent> Triplet(int channel, int quarter)
            {
                var measure = Piece.Measures[quarter / 4];
                var made = Enumerable.Range(0, 3).Select(i => (ChannelEvent)NotePlacement.PlaceNote(Piece.Measures.ToList(), Piece.ChannelCount,
                    (ulong)quarter * Q + (ulong)i * Q / 3, 74 + i, new MetricLength(8, 0, 3, 2), 90, channel)!).ToList();
                var bar = measure.GetChannelBar(channel)!;
                ulong start = (ulong)(quarter % 4) * Q;
                TupletGroups.Place(bar, measure.StartTime, measure.MeasureNumber, start, start + Q, 3, 2, Piece);
                TupletGroups.NotateMembers(bar);
                return made;
            }

            public IEnumerable<ChannelEvent> Events(int ch) => Piece.Measures.SelectMany(m => m.GetChannelBar(ch)!.Events).OrderBy(e => e.AbsoluteStartTime);
            public IEnumerable<ChannelEvent> AllEvents() => Enumerable.Range(1, _voices).SelectMany(Events);

            private SelectedEventSet Set => (SelectedEventSet)typeof(NoteChannelLane).GetField("_selectedEvents", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Lane)!;
            public List<ChannelEvent> Selection() => Set.ToList();
            public int[] SelectedPitches() => Selection().OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).Select(n => n.MidiNoteNum).ToArray();

            public void Select(params (int Channel, int Quarter)[] at)
                => SelectEvents(at.Select(a => Events(a.Channel).Single(e => e.AbsoluteStartTime == (ulong)a.Quarter * Q)));

            public void SelectEvents(IEnumerable<ChannelEvent> events)
            {
                Set.Clear();
                foreach (var e in events.ToList()) Set.Add(e);
            }

            public string Reading(int ch) => string.Join(" ", Events(ch).OfType<ZyNote>().Select(Word));

            private static string Word(ZyNote n) => FormattableString.Invariant(
                $"{n.AbsoluteStartTime / (double)Q:#.###}:{(n.MetricChronons ?? 0) / (double)Q:#.###}:{n.MidiNoteNum}{(n.TiedRight ? "t" : "")}").Replace(":", ":") is var w && w.StartsWith(":") ? "0" + w : w;


            public string Describe() => string.Concat(Enumerable.Range(1, _voices).Select(ch => $"ch{ch}: {Line(ch)} \n"));

            /// <summary>One voice with its rests ("r") and artifacts ("a").</summary>
            public string Line(int ch) => string.Join(" ", Events(ch).Select(e => e is ZyNote n ? Word(n)
                : FormattableString.Invariant($"{e.AbsoluteStartTime / (double)Q:0.###}:{(e.MetricChronons ?? 0) / (double)Q:0.###}:{(e is ZyArtifact ? "a" : e is ZyRest ? "r" : e.GetType().Name)}")));

            private List<ZyNote> Ordered(int ch) => NoteTies.OrderedNotesOnChannel(Piece.Measures, ch);
            public List<List<ZyNote>> LogicalNotes() => Enumerable.Range(1, _voices).SelectMany(ch =>
            {
                var ordered = Ordered(ch);
                return ordered.Select(n => NoteTies.Chain(n, ordered)).Where(c => c.Count > 0).GroupBy(c => c[0]).Select(g => g.First());
            }).ToList();
            public ulong LogicalLength(ZyNote head) => NoteTies.Chain(head, Ordered(head.Channel)).Aggregate(0UL, (sum, n) => sum + (n.MetricChronons ?? 0UL));

            public bool HasNoteBefore(ZyNote head, ulong length)
            {
                var ordered = Ordered(head.Channel);
                return ordered.Any(n => n.MidiNoteNum == head.MidiNoteNum && n.AbsoluteStartTime == head.AbsoluteStartTime - length
                                        && LogicalLength(n) == length && ReferenceEquals(NoteTies.Chain(n, ordered)[0], n));
            }

            public void Covered() { var fault = Fault(); Assert.True(fault == null, fault + "\n" + Describe()); }

            /// <summary>What is wrong with the bars: a hole, an overlap, or a tie to nothing.</summary>
            public string? Fault()
            {
                for (int ch = 1; ch <= _voices; ch++)
                {
                    foreach (var m in Piece.Measures)
                    {
                        ulong cursor = 0;
                        foreach (var e in m.GetChannelBar(ch)!.Events.Where(e => e is not ZyTuplet).OrderBy(e => e.StartTime))
                        {
                            if (e.AbsoluteStartTime != m.StartTime + e.StartTime) return $"ch{ch} bar {m.MeasureNumber}: wrong place";
                            if (e.StartTime != cursor) return $"ch{ch} bar {m.MeasureNumber}: {(e.StartTime > cursor ? "hole" : "overlap")} at {e.StartTime / (double)Q}";
                            cursor += e.MetricChronons ?? 0;
                        }
                        if (cursor != m.Duration) return $"ch{ch} bar {m.MeasureNumber}: ends at {cursor / (double)Q}";
                    }
                    var ordered = Ordered(ch);
                    for (int i = 0; i < ordered.Count; i++)
                    {
                        var next = i + 1 < ordered.Count ? ordered[i + 1] : null;
                        bool joined = next != null && next.MidiNoteNum == ordered[i].MidiNoteNum && next.TiedLeft
                                      && ordered[i].AbsoluteStartTime + (ordered[i].MetricChronons ?? 0) == next.AbsoluteStartTime;
                        if (ordered[i].TiedRight && !joined) return $"ch{ch}: tie to nothing after {ordered[i].AbsoluteStartTime / (double)Q}";
                    }
                }
                return null;
            }
        }

        internal static void Run(RowStreamMode entry, Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    PianoRollStreamModeSetting.TestOverride = entry;
                    EnsureApplicationResources();
                    body();
                }
                catch (Exception ex) { error = ex; }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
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
                app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
        }
    }
}

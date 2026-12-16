using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The stream of ruling D388 (first and second amendments, 2026-10-20), built
    /// 2026-10-21 for the row staff: a length change moves everything after the note,
    /// across every staff by default, re-barred by the meter with ties across the bar
    /// lines; a placed rest pushes; and the selection arithmetic the piano roll's push
    /// shares with it.
    /// </summary>
    public class StreamPushTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

        // Bars of 4/4 with a voice bar on each channel and their absolute times set.
        private static List<Measure> Bars(int count, int channels = 1)
        {
            var list = new List<Measure>();
            for (int i = 0; i < count; i++)
            {
                var m = new Measure(i + 1, channels) { StartTime = (ulong)i * W, Duration = W };
                for (int ch = 0; ch < channels; ch++) m.SetChannelBar(ch, new ChannelBar_Voice(ch, i + 1));
                list.Add(m);
            }
            return list;
        }

        private static ZyNote Put(List<Measure> bars, int ch, ulong abs, ulong len, int pitch)
        {
            var m = bars.First(x => abs >= x.StartTime && abs < x.EndTime);
            var n = new ZyNote(abs - m.StartTime, len, pitch, 80, ch, EventSourceKind.User);
            m.GetChannelBar(ch)!.AddEventDirect(n);
            return n;
        }

        // Four quarters a bar, pitches rising from 60.
        private static List<ZyNote> Quarters(List<Measure> bars, int ch)
        {
            var notes = new List<ZyNote>();
            for (int i = 0; i < bars.Count * 4; i++) notes.Add(Put(bars, ch, (ulong)i * Q, Q, 60 + i));
            return notes;
        }

        private static List<ChannelEvent> Stream(List<Measure> bars, int ch) =>
            bars.SelectMany(m => m.GetChannelBar(ch)?.Events ?? (IReadOnlyList<ChannelEvent>)Array.Empty<ChannelEvent>())
                .OrderBy(e => e.AbsoluteStartTime).ToList();

        private static TieFlags TieOf(ZyNote n) => n.Tie;

        // ---------------------------------------------------------------- lengths

        [Fact]
        public void Longer_PushesWhatFollows_AndTiesTheNoteAcrossTheBarLine()
        {
            var bars = Bars(3);
            var notes = Quarters(bars, 0);

            var head = StreamPush.SetNoteLength(bars, notes[3], 2 * Q, LengthenMode.PushAll);

            Assert.Same(notes[3], head);
            var chain = StreamPush.TiedChain(bars, notes[3]);
            Assert.Equal(2, chain.Count);
            Assert.Equal(3 * Q, chain[0].AbsoluteStartTime);
            Assert.Equal(Q, chain[0].MetricChronons);
            Assert.Equal(TieFlags.Right, TieOf(chain[0]));
            Assert.Equal(4 * Q, chain[1].AbsoluteStartTime);
            Assert.Equal(Q, chain[1].MetricChronons);
            Assert.Equal(TieFlags.Left, TieOf(chain[1]));
            Assert.Equal(notes[3].MidiNoteNum, chain[1].MidiNoteNum);

            // Everything after moved a quarter later; the last note opened a fourth bar.
            Assert.Equal(5 * Q, notes[4].AbsoluteStartTime);
            Assert.Equal(12 * Q, notes[11].AbsoluteStartTime);
            Assert.Equal(4, bars.Count);
            Assert.Equal(4, notes[11].MeasureNumber);

            // The material: the padding that fills the fourth bar is not counted.
            var stream = Stream(bars, 0).Where(e => !StreamPush.IsArtifact(e)).ToList();
            Assert.Equal(13, stream.Count);
            Assert.DoesNotContain(stream, e => e is ZyRest);
        }

        [Fact]
        public void Shorter_PullsWhatFollowsBack_AndDropsTheEmptiedBar()
        {
            var bars = Bars(3);
            var notes = Quarters(bars, 0);
            StreamPush.SetNoteLength(bars, notes[3], 2 * Q, LengthenMode.PushAll);

            var head = StreamPush.SetNoteLength(bars, notes[3], Q, LengthenMode.PushAll);

            Assert.Same(notes[3], head);
            Assert.Single(StreamPush.TiedChain(bars, notes[3]));
            Assert.Equal(TieFlags.None, TieOf(notes[3]));
            Assert.Equal(Q, notes[3].MetricChronons);
            Assert.Equal(4 * Q, notes[4].AbsoluteStartTime);
            Assert.Equal(11 * Q, notes[11].AbsoluteStartTime);
            Assert.Equal(3, bars.Count);
            Assert.Equal(12, Stream(bars, 0).Count);
        }

        [Fact]
        public void SameLength_DoesNothing()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);
            Assert.Null(StreamPush.SetNoteLength(bars, notes[1], Q, LengthenMode.PushAll));
            Assert.Equal(2 * Q, notes[2].AbsoluteStartTime);
        }

        [Fact]
        public void PushAll_MovesTheOtherChannel_AndWritesItsOpenedTimeAsAnArtifact()
        {
            var bars = Bars(2, channels: 2);
            var voice = Quarters(bars, 0);
            var other = Quarters(bars, 1);

            StreamPush.SetNoteLength(bars, voice[1], 2 * Q, LengthenMode.PushAll);

            Assert.Equal(3 * Q, voice[2].AbsoluteStartTime);
            Assert.Equal(3 * Q, other[2].AbsoluteStartTime);
            Assert.Equal(8 * Q, other[7].AbsoluteStartTime);
            Assert.Equal(3, bars.Count);

            // A1 amendment (2026-11-03): the opened time is an artifact, not a rest — nobody
            // wrote it — and it stays where it was opened, before the moved notes.
            Assert.DoesNotContain(Stream(bars, 1), e => e is ZyRest && !StreamPush.IsArtifact(e));
            var opened = Stream(bars, 1).Where(StreamPush.IsArtifact).OrderBy(e => e.AbsoluteStartTime).First();
            Assert.Equal(2 * Q, opened.AbsoluteStartTime);
            Assert.Equal(Q, opened.MetricChronons);
            // The lengthened staff gets nothing of its own; only the padding that fills bar 3.
            Assert.DoesNotContain(Stream(bars, 0), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime < 9 * Q);

            // A later edit keeps the opened artifact: it is not padding, standing before notes.
            StreamPush.SetNoteLength(bars, voice[0], 2 * Q, LengthenMode.PushAll);
            Assert.Contains(Stream(bars, 1), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime == 3 * Q && e.MetricChronons == Q);
            Assert.Equal(4 * Q, other[2].AbsoluteStartTime);
        }

        [Fact]
        public void Push_MovesTheOwnChannelAlone()
        {
            var bars = Bars(2, channels: 2);
            var voice = Quarters(bars, 0);
            var other = Quarters(bars, 1);

            StreamPush.SetNoteLength(bars, voice[1], 2 * Q, LengthenMode.Push);

            Assert.Equal(3 * Q, voice[2].AbsoluteStartTime);
            Assert.Equal(2 * Q, other[2].AbsoluteStartTime);
            Assert.Equal(8, Stream(bars, 1).Count(e => !StreamPush.IsArtifact(e)));
        }

        [Fact]
        public void TheHeadOfAChain_IsReturnedAndKept_WhenASegmentIsNamed()
        {
            var bars = Bars(3);
            var notes = Quarters(bars, 0);
            StreamPush.SetNoteLength(bars, notes[3], 2 * Q, LengthenMode.PushAll);
            var tail = StreamPush.TiedChain(bars, notes[3])[1];

            var head = StreamPush.SetNoteLength(bars, tail, 3 * Q, LengthenMode.PushAll);

            Assert.Same(notes[3], head);
            Assert.True(StreamPush.TryChainSpan(bars, notes[3], out ulong start, out ulong length));
            Assert.Equal(3 * Q, start);
            Assert.Equal(3 * Q, length);
            Assert.Equal(6 * Q, notes[4].AbsoluteStartTime);
        }

        // ---------------------------------------------------------------- the stream itself

        [Fact]
        public void PushLater_ANoteSoundingAcrossThePointStays_TheArtifactComesAfterIt()
        {
            var bars = Bars(2);
            var whole = Put(bars, 0, 0, W, 60);
            var second = new List<ZyNote>();
            for (int i = 0; i < 4; i++) second.Add(Put(bars, 0, W + (ulong)i * Q, Q, 62 + i));

            StreamPush.PushLater(bars, new[] { 0 }, 2 * Q, Q);

            Assert.Equal(0UL, whole.AbsoluteStartTime);
            Assert.Equal(W, whole.MetricChronons);
            Assert.Equal(5 * Q, second[0].AbsoluteStartTime);
            var opened = Stream(bars, 0).OfType<ZyRest>().Single();
            Assert.True(StreamPush.IsArtifact(opened));
            Assert.Equal(4 * Q, opened.AbsoluteStartTime);
            Assert.Equal(Q, opened.MetricChronons);
            Assert.Equal(3, bars.Count);
        }

        [Fact]
        public void PushLater_LeavesTheOwnChannelsOpenedTimeToTheCaller()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            StreamPush.PushLater(bars, new[] { 0 }, Q, Q, ownChannel: 0);

            Assert.Equal(2 * Q, notes[1].AbsoluteStartTime);
            Assert.DoesNotContain(Stream(bars, 0), e => e is ZyRest);
        }

        [Fact]
        public void PullEarlier_RemovesTheSpan_ShortensTheStraddler_AndPullsWhatFollows()
        {
            var bars = Bars(2);
            var whole = Put(bars, 0, 0, W, 60);
            var second = new List<ZyNote>();
            for (int i = 0; i < 4; i++) second.Add(Put(bars, 0, W + (ulong)i * Q, Q, 62 + i));

            // Remove the quarter ending at beat 4: the whole note gives it up.
            StreamPush.PullEarlier(bars, new[] { 0 }, 3 * Q, Q);

            Assert.Equal(3 * Q, whole.MetricChronons);
            Assert.Equal(2, whole.GetMetricLengthSynced()!.BaseNote);
            Assert.Equal(1, whole.GetMetricLengthSynced()!.Dots);
            Assert.Equal(3 * Q, second[0].AbsoluteStartTime);
            Assert.Equal(1, second[0].MeasureNumber);
            Assert.Equal(6 * Q, second[3].AbsoluteStartTime);
            Assert.Equal(2, bars.Count);
        }

        [Fact]
        public void PullEarlier_ANoteInsideTheSpanGoes()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            StreamPush.PullEarlier(bars, new[] { 0 }, 2 * Q, Q);

            Assert.Null(notes[1].OwningBar);
            Assert.Equal(Q, notes[2].AbsoluteStartTime);
            Assert.Equal(2 * Q, notes[3].AbsoluteStartTime);
            Assert.Equal(3, Stream(bars, 0).Count);
        }

        // ---------------------------------------------------------------- rests

        // ---------------------------------------------------------------- insert and delete (D390 fourth and fifth amendments)

        [Fact]
        public void InsertNote_BeforeTheSelected_SamePitch_PushesItAndWhatFollows()
        {
            var bars = Bars(1, channels: 2);
            var notes = Quarters(bars, 0);
            var other = Put(bars, 1, 2 * Q, Q, 48);

            // His example: a quarter inserted in front of the selected quarter (bar 1, beat 2).
            var inserted = StreamPush.InsertNote(bars, notes[1], Q, LengthenMode.PushAll);

            Assert.NotNull(inserted);
            Assert.Equal(Q, inserted!.AbsoluteStartTime);
            Assert.Equal(Q, inserted.MetricChronons);
            Assert.Equal(notes[1].MidiNoteNum, inserted.MidiNoteNum);
            Assert.Equal(2 * Q, notes[1].AbsoluteStartTime);
            Assert.Equal(4 * Q, notes[3].AbsoluteStartTime);
            Assert.Equal(2, bars.Count);
            Assert.Equal(5, Stream(bars, 0).OfType<ZyNote>().Count());
            // Push All: the other staff moved too, an artifact (A1 amendment, 2026-11-03; a
            // rest before it) standing in the opened time where its first moved note stood.
            Assert.Equal(3 * Q, other.AbsoluteStartTime);
            Assert.Contains(Stream(bars, 1), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime == 2 * Q && e.MetricChronons == Q);
        }

        [Fact]
        public void InsertNote_Push_MovesThisStaffAlone()
        {
            var bars = Bars(1, channels: 2);
            var notes = Quarters(bars, 0);
            var other = Put(bars, 1, 2 * Q, Q, 48);

            StreamPush.InsertNote(bars, notes[1], E, LengthenMode.Push);

            Assert.Equal(Q + E, notes[1].AbsoluteStartTime);
            Assert.Equal(2 * Q, other.AbsoluteStartTime);
        }

        [Fact]
        public void DeleteNote_ClosesUpWhatFollows_OrLeavesAnArtifactUnderOverwrite()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);
            // Only a repercussion may go (D390 eighth amendment): the second quarter repeats
            // the first, the third repeats the fourth.
            notes[1].MidiNoteNum = notes[0].MidiNoteNum;
            notes[2].MidiNoteNum = notes[3].MidiNoteNum;

            Assert.True(StreamPush.DeleteNote(bars, notes[1], LengthenMode.PushAll));
            Assert.Null(notes[1].OwningBar);
            Assert.Equal(Q, notes[2].AbsoluteStartTime);
            Assert.Equal(2 * Q, notes[3].AbsoluteStartTime);
            Assert.Equal(3, Stream(bars, 0).Count(e => !StreamPush.IsArtifact(e)));

            // A1 amendment (2026-11-03): the deleted note's time is an artifact, not a rest.
            Assert.True(StreamPush.DeleteNote(bars, notes[2], LengthenMode.Overwrite));
            Assert.Null(notes[2].OwningBar);
            Assert.Equal(2 * Q, notes[3].AbsoluteStartTime);
            var left = Assert.IsType<ZyRest>(Stream(bars, 0)[1]);
            Assert.True(StreamPush.IsArtifact(left));
            Assert.Equal(Q, left.AbsoluteStartTime);
            Assert.Equal(Q, left.MetricChronons);

            // It stands before a note, so it is not padding: the next edit keeps it, and
            // lengthening the note before it under Overwrite writes over it, asking nothing.
            Assert.NotNull(StreamPush.SetNoteLength(bars, notes[0], 2 * Q, LengthenMode.Overwrite));
            Assert.DoesNotContain(Stream(bars, 0), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime < 3 * Q);
            Assert.Equal(2 * Q, notes[3].AbsoluteStartTime);
        }

        [Fact]
        public void DeleteNote_Overwrite_TheLastNotesArtifactIsPadding_AndAnEmptiedEndBarGoes()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);
            notes[3].MidiNoteNum = notes[2].MidiNoteNum;
            // The last quarter made a half, so bar 2 holds only its tail.
            StreamPush.SetNoteLength(bars, notes[3], 2 * Q, LengthenMode.Push);
            Assert.Equal(2, bars.Count);

            // Deleted under Overwrite: the artifact it leaves stands after the last note, so
            // it is the padding, and bar 2, holding nothing else, goes.
            Assert.True(StreamPush.DeleteNote(bars, notes[3], LengthenMode.Overwrite));
            Assert.Single(bars);
            Assert.Contains(Stream(bars, 0), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime == 3 * Q && e.MetricChronons == Q);
        }

        [Fact]
        public void DeleteNote_RefusesAPitchClassesOnlyNote_AndTakesARepercussion_RestsPassedOver()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            // His words: "Delete should refuse to remove a pitch's only note. Sequential
            // repercussions (only) of a pitch class can be deleted and added freely."
            Assert.False(StreamPush.IsRepercussion(bars, notes[1]));
            Assert.False(StreamPush.DeleteNote(bars, notes[1], LengthenMode.PushAll));
            Assert.NotNull(notes[1].OwningBar);
            Assert.Equal(4, Stream(bars, 0).Count);

            // The same pitch class an octave up, a rest between: still a repercussion.
            notes[2].MidiNoteNum = notes[1].MidiNoteNum + 12;
            StreamPush.PlaceRest(bars, 0, 2 * Q, E, LengthenMode.PushAll);
            Assert.True(StreamPush.IsRepercussion(bars, notes[2]));
            Assert.True(StreamPush.IsRepercussion(bars, notes[1]));
            Assert.True(StreamPush.DeleteNote(bars, notes[2], LengthenMode.PushAll));
            Assert.Null(notes[2].OwningBar);
            // Its partner is now alone again.
            Assert.False(StreamPush.IsRepercussion(bars, notes[1]));

            // The rule box's Override Rule (D390 eleventh amendment): the lone note goes.
            Assert.True(StreamPush.DeleteNote(bars, notes[1], LengthenMode.PushAll, null, overrideRules: true));
            Assert.Null(notes[1].OwningBar);
        }

        [Fact]
        public void TheBarsStayFull_PaddedWithRests_AndEmptiedEndBarsGo()
        {
            // His order 2026-10-22: every bar holds the beats its meter says.
            var bars = Bars(1, channels: 2);
            var notes = Quarters(bars, 0);
            Put(bars, 1, 0, W, 48);

            // The last quarter made a half, this staff alone: bar 2 opens for its tail, and
            // the rest of bar 2 is padding on this staff, the whole of it on the other.
            StreamPush.SetNoteLength(bars, notes[3], 2 * Q, LengthenMode.Push);
            Assert.Equal(2, bars.Count);
            Assert.Contains(Stream(bars, 0), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime == W + Q && e.MetricChronons == 3 * Q);
            Assert.Contains(Stream(bars, 1), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime == W && e.MetricChronons == W);

            // Back to a quarter: bar 2 empties and goes, and bar 1 needs no padding.
            StreamPush.SetNoteLength(bars, notes[3], Q, LengthenMode.Push);
            Assert.Single(bars);
            Assert.DoesNotContain(Stream(bars, 0), StreamPush.IsArtifact);
            Assert.DoesNotContain(Stream(bars, 1), StreamPush.IsArtifact);

            // The last quarter, a repercussion of the third, deleted: bar 1 is padded to its meter.
            notes[3].MidiNoteNum = notes[2].MidiNoteNum;
            Assert.True(StreamPush.DeleteNote(bars, notes[3], LengthenMode.Push));
            Assert.Single(bars);
            Assert.Contains(Stream(bars, 0), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime == 3 * Q && e.MetricChronons == Q);
        }

        [Fact]
        public void PlaceRest_AfterANote_PushesWhatFollows()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            var rest = StreamPush.PlaceRest(bars, 0, Q, Q, LengthenMode.PushAll)!;

            var stream = Stream(bars, 0);
            Assert.Same(rest, stream[1]);
            Assert.Equal(Q, rest.AbsoluteStartTime);
            Assert.Equal(Q, rest.MetricChronons);
            Assert.Equal(2 * Q, notes[1].AbsoluteStartTime);
            Assert.Equal(4 * Q, notes[3].AbsoluteStartTime);
            Assert.Equal(2, bars.Count);
        }

        [Fact]
        public void PlaceRest_BeforeTheFirstNote()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            var rest = StreamPush.PlaceRest(bars, 0, 0, E, LengthenMode.PushAll)!;

            Assert.Same(rest, Stream(bars, 0)[0]);
            Assert.Equal(E, notes[0].AbsoluteStartTime);
        }

        [Fact]
        public void ARestAcrossTheBarLine_IsWrittenAsTwoRests_Untied()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            StreamPush.PlaceRest(bars, 0, 3 * Q, 2 * Q, LengthenMode.PushAll);

            var rests = Stream(bars, 0).OfType<ZyRest>().Where(r => !StreamPush.IsArtifact(r)).ToList();
            Assert.Equal(2, rests.Count);
            Assert.Equal(3 * Q, rests[0].AbsoluteStartTime);
            Assert.Equal(Q, rests[0].MetricChronons);
            Assert.Equal(4 * Q, rests[1].AbsoluteStartTime);
            Assert.Equal(Q, rests[1].MetricChronons);
            Assert.Equal(5 * Q, notes[3].AbsoluteStartTime);
        }

        // ---------------------------------------------------------------- how a span is written

        [Fact]
        public void Pieces_FiveEighthsFromTheBeat_AreAHalfAndAnEighth()
        {
            Assert.Equal(new[] { 2 * Q, E }, StreamPush.GlyphPieces(0, 5 * E));
        }

        // ---------------------------------------------------------------- overwrite (D390 first amendment)

        [Fact]
        public void Overwrite_Shorter_TheNoteBecomesTheValueAndAnArtifactTheRemainder_NothingMoves()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            // D390 twenty-first amendment, his example: a quarter given an eighth is a single
            // eighth note, the remainder an artifact — not two eighths.
            var head = StreamPush.SetNoteLength(bars, notes[1], E, LengthenMode.Overwrite);

            Assert.Same(notes[1], head);
            var stream = Stream(bars, 0);
            Assert.Equal(5, stream.Count);
            Assert.Equal(4, stream.OfType<ZyNote>().Count());
            Assert.Equal(E, notes[1].MetricChronons);
            Assert.Equal(TieFlags.None, TieOf(notes[1]));
            var remainder = stream[2];
            Assert.True(StreamPush.IsArtifact(remainder));
            Assert.Equal(Q + E, remainder.AbsoluteStartTime);
            Assert.Equal(E, remainder.MetricChronons);
            Assert.Equal(2 * Q, notes[2].AbsoluteStartTime);
            Assert.Single(bars);

            // A tied chain shortened from its head: the tail's time is an artifact too, and a
            // last bar left holding nothing else goes (the nineteenth amendment's choice (c)).
            StreamPush.SetNoteLength(bars, notes[3], 2 * Q, LengthenMode.Push);
            Assert.Equal(2, bars.Count);
            StreamPush.SetNoteLength(bars, notes[3], Q, LengthenMode.Overwrite);
            Assert.Single(bars);
            Assert.Equal(TieFlags.None, TieOf(notes[3]));
        }

        [Fact]
        public void Overwrite_Longer_WritesOverWhatFollows_NothingMoves()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            // A dotted quarter: the next note loses its front.
            StreamPush.SetNoteLength(bars, notes[1], 3 * E, LengthenMode.Overwrite);
            Assert.Equal(2 * Q + E, notes[2].AbsoluteStartTime);
            Assert.Equal(E, notes[2].MetricChronons);
            Assert.Equal(3 * Q, notes[3].AbsoluteStartTime);

            // A half: the next note is consumed, the one after stands where it stood — once
            // it is a repercussion of a note that stays (D390 ninth amendment).
            notes[2].MidiNoteNum = notes[3].MidiNoteNum;
            Assert.NotNull(StreamPush.SetNoteLength(bars, notes[1], 2 * Q, LengthenMode.Overwrite));
            Assert.Null(notes[2].OwningBar);
            Assert.Equal(3 * Q, notes[3].AbsoluteStartTime);
            Assert.Equal(3, Stream(bars, 0).Count);
            Assert.Single(bars);
        }

        [Fact]
        public void Decompose_SplitsTheNoteIntoAsManyAsFit_WithARemainder_NothingMoves()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);
            ulong sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;

            // His order: "the note is decomposed into as many notes of the selected length
            // as it can." A quarter into sixteenths: four of its pitch, nothing else moved.
            var head = StreamPush.Decompose(bars, notes[1], sixteenth);
            Assert.Same(notes[1], head);
            var pieces = Stream(bars, 0).OfType<ZyNote>().Where(n => n.AbsoluteStartTime >= Q && n.AbsoluteStartTime < 2 * Q).ToList();
            Assert.Equal(4, pieces.Count);
            Assert.All(pieces, p => { Assert.Equal(sixteenth, p.MetricChronons); Assert.Equal(notes[1].MidiNoteNum, p.MidiNoteNum); Assert.Equal(TieFlags.None, TieOf(p)); });
            Assert.Equal(2 * Q, notes[2].AbsoluteStartTime);
            Assert.Single(bars);

            // A quarter into dotted eighths: one, and a sixteenth of the remainder.
            StreamPush.Decompose(bars, notes[2], 3 * sixteenth);
            var pieces2 = Stream(bars, 0).OfType<ZyNote>().Where(n => n.AbsoluteStartTime >= 2 * Q && n.AbsoluteStartTime < 3 * Q).ToList();
            Assert.Equal(new ulong[] { 3 * sixteenth, sixteenth }, pieces2.Select(p => p.MetricChronons!.Value));
            Assert.Equal(3 * Q, notes[3].AbsoluteStartTime);

            // Not shorter than the note: nothing is done.
            Assert.Null(StreamPush.Decompose(bars, notes[3], Q));
            Assert.Null(StreamPush.Decompose(bars, notes[3], 2 * Q));
            Assert.Equal(Q, notes[3].MetricChronons);
        }

        [Fact]
        public void Overwrite_RefusesToConsumeAPitchClassesOnlyNote()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            // His words: "Overwrite must refuse that." A half on the first quarter would
            // consume the second, the only note of its class: refused, nothing changed.
            Assert.Same(notes[1], StreamPush.OverwriteLengthWouldLose(bars, notes[0], 2 * Q));
            Assert.Null(StreamPush.SetNoteLength(bars, notes[0], 2 * Q, LengthenMode.Overwrite));
            Assert.Equal(Q, notes[0].MetricChronons);
            Assert.NotNull(notes[1].OwningBar);
            Assert.Equal(4, Stream(bars, 0).Count);

            // A dotted quarter only shortens the second: allowed.
            Assert.Null(StreamPush.OverwriteLengthWouldLose(bars, notes[0], 3 * E));

            // A quarter rest over the third, the only note of its class: refused.
            Assert.Same(notes[2], StreamPush.OverwriteRestWouldLose(bars, 0, 2 * Q, Q));
            Assert.Null(StreamPush.PlaceRest(bars, 0, 2 * Q, Q, LengthenMode.Overwrite));
            Assert.NotNull(notes[2].OwningBar);

            // A quarter inserted over the third under Overwrite consumes it, but the new note
            // repeats its class: allowed.
            Assert.Null(StreamPush.OverwriteInsertWouldLose(bars, notes[2], Q));
            var inserted = StreamPush.InsertNote(bars, notes[2], Q, LengthenMode.Overwrite);
            Assert.NotNull(inserted);
            Assert.Null(notes[2].OwningBar);
            Assert.Equal(notes[2].MidiNoteNum, inserted!.MidiNoteNum);
            Assert.Equal(2 * Q, inserted.AbsoluteStartTime);

            // Two repercussions consumed together lose their class: refused.
            notes[1].MidiNoteNum = notes[0].MidiNoteNum;
            Assert.Null(StreamPush.OverwriteLengthWouldLose(bars, notes[0], 2 * Q));
            inserted.MidiNoteNum = notes[3].MidiNoteNum;
            Assert.Same(inserted, StreamPush.OverwriteLengthWouldLose(bars, notes[1], 3 * Q));
            Assert.Null(StreamPush.SetNoteLength(bars, notes[1], 3 * Q, LengthenMode.Overwrite));

            // Override Rule (D390 eleventh amendment): written over after all.
            Assert.NotNull(StreamPush.SetNoteLength(bars, notes[1], 3 * Q, LengthenMode.Overwrite, null, overrideRules: true));
            Assert.Null(inserted.OwningBar);
            Assert.Equal(3 * Q, notes[1].MetricChronons);
        }

        [Fact]
        public void Overwrite_UsesDeletesTest_APitchClassStatedElsewhereDoesNotLicenseIt()
        {
            // D390 thirteenth amendment: his Span Sequence 10 holds every class twice, and a
            // rest under Overwrite took a B whose neighbours were F and C#. The class stated
            // again later in the stream, an octave up, does not license writing over it.
            var bars = Bars(2);
            var notes = Quarters(bars, 0);
            notes[5].MidiNoteNum = notes[1].MidiNoteNum + 12;
            Assert.False(StreamPush.IsRepercussion(bars, notes[1]));
            Assert.Same(notes[1], StreamPush.OverwriteRestWouldLose(bars, 0, Q, Q));
            Assert.Null(StreamPush.PlaceRest(bars, 0, Q, Q, LengthenMode.Overwrite));
            Assert.NotNull(notes[1].OwningBar);

            // Beside a repeat of its class it may go, as under Delete.
            notes[2].MidiNoteNum = notes[1].MidiNoteNum;
            Assert.True(StreamPush.IsRepercussion(bars, notes[1]));
            Assert.Null(StreamPush.OverwriteRestWouldLose(bars, 0, Q, Q));
        }

        [Fact]
        public void Overwrite_Rest_IsWrittenOverWhatStandsThere()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            // D390 third amendment: the staff places it at the note's start; the quarter at
            // Q becomes an eighth rest and the eighth that remains of it; nothing else moves.
            int pitch = notes[1].MidiNoteNum;
            var rest = StreamPush.PlaceRest(bars, 0, Q, E, LengthenMode.Overwrite)!;

            Assert.Equal(Q, rest.AbsoluteStartTime);
            var remainder = Stream(bars, 0).OfType<ZyNote>().Single(n => n.AbsoluteStartTime == Q + E);
            Assert.Equal(E, remainder.MetricChronons);
            Assert.Equal(pitch, remainder.MidiNoteNum);
            Assert.Equal(2 * Q, notes[2].AbsoluteStartTime);
            Assert.Equal(5, Stream(bars, 0).Count);

            // A rest longer than the note, from its start: the note and the next go — once
            // they are repercussions of a note that stays beside them (D390 ninth amendment;
            // thirteenth: beside, not merely elsewhere in the stream).
            notes[2].MidiNoteNum = notes[1].MidiNoteNum;
            notes[3].MidiNoteNum = notes[1].MidiNoteNum;
            Assert.NotNull(StreamPush.PlaceRest(bars, 0, 2 * Q, 2 * Q, LengthenMode.Overwrite));
            Assert.Null(notes[2].OwningBar);
            Assert.Null(notes[3].OwningBar);
            Assert.Equal(2, Stream(bars, 0).OfType<ZyRest>().Count());
            Assert.Single(bars);
        }

        [Fact]
        public void Pieces_FiveEighthsFromTheOffBeat_AreAnEighthAndAHalf()
        {
            // The eighth reaches the beat; the half, a plain value, stands whole there.
            Assert.Equal(new[] { E, 2 * Q }, StreamPush.GlyphPieces(E, 5 * E));
        }

        [Fact]
        public void Pieces_DottedValues_StandWholeWhereTheirDotFalls()
        {
            Assert.Equal(new[] { 3 * Q }, StreamPush.GlyphPieces(0, 3 * Q));
            Assert.Equal(new[] { 3 * Q }, StreamPush.GlyphPieces(Q, 3 * Q));
            Assert.Equal(new[] { 3 * E }, StreamPush.GlyphPieces(E, 3 * E));
            // A dotted half from the off-beat eighth is not one glyph.
            Assert.Equal(new[] { E, Q, 3 * E }, StreamPush.GlyphPieces(E, 3 * Q));
        }

        [Fact]
        public void Pieces_ATupletMember_StandsWhole()
        {
            ulong triplet = ChrononTime.GetNoteLength(4, 0, 3, 2);
            Assert.Equal(new[] { triplet }, StreamPush.GlyphPieces(0, triplet));
            Assert.Equal(new[] { triplet }, StreamPush.GlyphPieces(triplet, triplet));
        }

        [Fact]
        public void Builder_EngravesThePushedNoteTiedAcrossTheBarLine()
        {
            var bars = Bars(3);
            var notes = Quarters(bars, 0);
            StreamPush.SetNoteLength(bars, notes[3], 2 * Q, LengthenMode.PushAll);

            var map = new NotationBuildMap();
            var score = CompositionToAlphaTab.Build(bars, new[] { 0 }, map: map);
            var staffBars = score.Tracks[0].Staves[0].Bars;

            Assert.Equal(4, staffBars.Count);
            var origin = staffBars[0].Voices[0].Beats[3].Notes[0];
            var destination = staffBars[1].Voices[0].Beats[0].Notes[0];
            Assert.True(destination.IsTieDestination);
            Assert.Same(origin, destination.TieOrigin);
            Assert.Equal(13, map.Count);
        }

        // D390 twenty-second amendment (2026-11-03), his report: "I can select neither rests nor
        // artifacts." A selected rest or artifact takes a rest key's length as a rest, and Delete.
        [Fact]
        public void ASelectedRest_TakesALength_ByTheMode()
        {
            var bars = Bars(2);
            var notes = Quarters(bars, 0);
            var rest = StreamPush.PlaceRest(bars, 0, Q, Q, LengthenMode.PushAll)!;   // notes[1] now at 2Q

            // Resize all: a half, what follows a quarter later.
            Assert.Same(rest, StreamPush.SetRestLength(bars, rest, 2 * Q, LengthenMode.PushAll));
            Assert.Equal(2 * Q, rest.MetricChronons);
            Assert.Equal(3 * Q, notes[1].AbsoluteStartTime);
            Assert.False(StreamPush.IsArtifact(rest));

            // Overwrite, shorter: an eighth rest and an eighth artifact, nothing moving.
            Assert.NotNull(StreamPush.SetRestLength(bars, rest, E, LengthenMode.Overwrite));
            Assert.Equal(E, rest.MetricChronons);
            Assert.Contains(Stream(bars, 0), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime == Q + E);
            Assert.Equal(3 * Q, notes[1].AbsoluteStartTime);

            // Overwrite, longer over a lone note: refused unless the rule is overridden.
            Assert.Null(StreamPush.SetRestLength(bars, rest, 3 * Q, LengthenMode.Overwrite));
            Assert.NotNull(notes[1].OwningBar);
            Assert.Same(notes[1], StreamPush.OverwriteLengthWouldLose(bars, rest, 3 * Q));
            Assert.NotNull(StreamPush.SetRestLength(bars, rest, 3 * Q, LengthenMode.Overwrite, null, overrideRules: true));
            Assert.Null(notes[1].OwningBar);
        }

        [Fact]
        public void ASelectedArtifact_GivenARestKey_BecomesARest_TheEndOfBarFillerToo()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);
            StreamPush.SetNoteLength(bars, notes[1], E, LengthenMode.Overwrite);
            var artifact = (ZyRest)Stream(bars, 0).Single(StreamPush.IsArtifact);

            // The same length: it is filled on purpose, a rest now; nothing moves.
            Assert.Same(artifact, StreamPush.SetRestLength(bars, artifact, E, LengthenMode.Overwrite));
            Assert.False(StreamPush.IsArtifact(artifact));
            Assert.Equal(Q + E, artifact.AbsoluteStartTime);
            Assert.Equal(2 * Q, notes[2].AbsoluteStartTime);

            // The filler at the end of the last bar is selectable and fillable too.
            notes[3].MidiNoteNum = notes[2].MidiNoteNum;
            Assert.True(StreamPush.DeleteNote(bars, notes[3], LengthenMode.Overwrite));
            var filler = (ZyRest)Stream(bars, 0).Single(StreamPush.IsArtifact);
            Assert.Equal(3 * Q, filler.AbsoluteStartTime);
            Assert.NotNull(StreamPush.SetRestLength(bars, filler, Q, LengthenMode.Overwrite));
            Assert.False(StreamPush.IsArtifact(filler));
            Assert.Equal(3 * Q, filler.AbsoluteStartTime);
            Assert.Single(bars);
        }

        // D390 twenty-third amendment (2026-11-04): "we need artifacts on the rest page also.
        // The user can insert an artifact to indicate to the system that can fill the artifact."
        [Fact]
        public void AnArtifactKey_PlacesAnArtifact_OrMakesTheSelectedRestOne()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            // Placed before the second note under Resize all: what follows moves later, and
            // the artifact, standing before notes, stays an artifact through the next edit.
            var placed = StreamPush.PlaceRest(bars, 0, Q, Q, LengthenMode.PushAll, null, false, artifact: true)!;
            Assert.True(StreamPush.IsArtifact(placed));
            Assert.Equal(2 * Q, notes[1].AbsoluteStartTime);
            StreamPush.SetNoteLength(bars, notes[0], E, LengthenMode.Overwrite);
            Assert.Contains(Stream(bars, 0), e => ReferenceEquals(e, placed) && StreamPush.IsArtifact(e));

            // A rest given an artifact key becomes an artifact of that length.
            var rest = StreamPush.PlaceRest(bars, 0, 2 * Q, E, LengthenMode.PushAll)!;
            Assert.False(StreamPush.IsArtifact(rest));
            Assert.Same(rest, StreamPush.SetRestLength(bars, rest, Q, LengthenMode.PushAll, null, false, asArtifact: true));
            Assert.True(StreamPush.IsArtifact(rest));
            Assert.Equal(Q, rest.MetricChronons);

            // The same artifact key again changes nothing.
            Assert.Null(StreamPush.SetRestLength(bars, rest, Q, LengthenMode.PushAll, null, false, asArtifact: true));
        }

        // D390 twenty-fourth amendment (2026-11-04): "once a rest or artifact has been placed,
        // and it is selected. It cannot now be converted back to a note from a keypad, which
        // should be possible."
        [Fact]
        public void ASelectedRestOrArtifact_BecomesANote_RepeatingThePitchBeforeIt()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);
            var rest = StreamPush.PlaceRest(bars, 0, Q, Q, LengthenMode.PushAll)!;   // between notes[0] and notes[1]

            // The same length: the rest's place becomes a quarter of notes[0]'s pitch.
            var note = StreamPush.RestToNote(bars, rest, Q, LengthenMode.Overwrite)!;
            Assert.NotNull(note);
            Assert.Null(rest.OwningBar);
            Assert.Equal(Q, note.AbsoluteStartTime);
            Assert.Equal(Q, note.MetricChronons);
            Assert.Equal(notes[0].MidiNoteNum, note.MidiNoteNum);
            Assert.True(StreamPush.IsRepercussion(bars, note));
            Assert.Equal(2 * Q, notes[1].AbsoluteStartTime);

            // An artifact, shorter under Overwrite: an eighth note, the rest of the time an artifact.
            StreamPush.SetNoteLength(bars, notes[1], E, LengthenMode.Overwrite);
            var artifact = (ZyRest)Stream(bars, 0).First(StreamPush.IsArtifact);
            Assert.Equal(2 * Q + E, artifact.AbsoluteStartTime);
            var eighth = StreamPush.RestToNote(bars, artifact, E / 2, LengthenMode.Overwrite)!;
            Assert.Equal(notes[1].MidiNoteNum, eighth.MidiNoteNum);
            Assert.Equal(E / 2, eighth.MetricChronons);
            Assert.Contains(Stream(bars, 0), e => StreamPush.IsArtifact(e) && e.AbsoluteStartTime == 2 * Q + E + E / 2);

            // A rest before the first note repeats the note after it.
            var first = StreamPush.PlaceRest(bars, 0, 0, Q, LengthenMode.PushAll)!;
            Assert.Equal(notes[0].MidiNoteNum, StreamPush.RestToNote(bars, first, Q, LengthenMode.PushAll)!.MidiNoteNum);
        }

        [Fact]
        public void DeleteRest_ClosesUp_OrUnderOverwriteLeavesAnArtifact()
        {
            var bars = Bars(2);
            var notes = Quarters(bars, 0);
            var rest = StreamPush.PlaceRest(bars, 0, Q, Q, LengthenMode.PushAll)!;

            // Overwrite: the rest becomes an artifact, nothing moving; deleting the artifact
            // under Overwrite again does nothing.
            Assert.True(StreamPush.DeleteRest(bars, rest, LengthenMode.Overwrite));
            Assert.True(StreamPush.IsArtifact(rest));
            Assert.Equal(2 * Q, notes[1].AbsoluteStartTime);
            Assert.False(StreamPush.DeleteRest(bars, rest, LengthenMode.Overwrite));

            // Resize: the artifact's time goes and what follows closes up.
            Assert.True(StreamPush.DeleteRest(bars, rest, LengthenMode.Push));
            Assert.Null(rest.OwningBar);
            Assert.Equal(Q, notes[1].AbsoluteStartTime);

            // The filler at the end of the last bar has nothing after it to close up.
            notes[7].MidiNoteNum = notes[6].MidiNoteNum;
            Assert.True(StreamPush.DeleteNote(bars, notes[7], LengthenMode.Overwrite));
            var filler = (ZyRest)Stream(bars, 0).Last(StreamPush.IsArtifact);
            Assert.False(StreamPush.DeleteRest(bars, filler, LengthenMode.Push));
        }

        // D390 twentieth amendment (2026-11-03): "Can we indicate the artifacts in the notation
        // by setting them purple in color?"
        [Fact]
        public void Builder_DrawsAnArtifactInTheGivenColor_ARestBlack()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);
            StreamPush.SetNoteLength(bars, notes[1], E, LengthenMode.Overwrite);   // an eighth artifact after it
            StreamPush.PlaceRest(bars, 0, 3 * Q, E, LengthenMode.Overwrite, null, overrideRules: true); // a rest
            var purple = new AlphaTab.Model.Color(0xCC, 0x4D, 0xFF, 0xFF);

            var beats = CompositionToAlphaTab.Build(bars, new[] { 0 }, artifactColor: purple)
                .Tracks[0].Staves[0].Bars[0].Voices[0].Beats;
            var restBeats = beats.Where(b => b.Notes.Count == 0).ToList();
            Assert.Equal(2, restBeats.Count);
            Assert.Equal(purple.Raw, restBeats[0].Style!.Colors.Get(AlphaTab.Model.BeatSubElement.StandardNotationRests)!.Raw);
            Assert.Null(restBeats[1].Style);

            // Without a color, as the Notation tab builds, an artifact is drawn black.
            var plain = CompositionToAlphaTab.Build(bars, new[] { 0 }).Tracks[0].Staves[0].Bars[0].Voices[0].Beats;
            Assert.All(plain.Where(b => b.Notes.Count == 0), b => Assert.Null(b.Style));
        }

        // ---------------------------------------------------------------- the piano roll's selection

        [Fact]
        public void EventsAtOrAfter_LatestFirst()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            var later = StreamPush.EventsAtOrAfter(bars, new[] { 0 }, Q);

            Assert.Equal(3, later.Count);
            Assert.Same(notes[3], later[0]);
            Assert.Same(notes[1], later[2]);
        }

        [Fact]
        public void EventsEndingAtOrBefore_EarliestFirst_AndTheRoomBeforeThem()
        {
            var bars = Bars(1);
            var notes = Quarters(bars, 0);

            var earlier = StreamPush.EventsEndingAtOrBefore(bars, new[] { 0 }, 2 * Q);

            Assert.Equal(2, earlier.Count);
            Assert.Same(notes[0], earlier[0]);
            Assert.Same(notes[1], earlier[1]);
            Assert.Equal(0UL, StreamPush.RoomBefore(earlier, Q));
            Assert.Equal(E, StreamPush.RoomBefore(new[] { notes[1] }, E));
            Assert.Equal(Q, StreamPush.RoomBefore(new[] { notes[1] }, 3 * Q));
            Assert.Equal(5 * Q, StreamPush.RoomBefore(Array.Empty<ChannelEvent>(), 5 * Q));
        }
    }
}

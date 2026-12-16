using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Midi.Recording;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Rulings D326, D317: a played take is quantized after the playing and written
    /// into one voice channel, adding to or replacing what stands there.
    /// </summary>
    public class MidiTakeRecordingTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static TakeMeasure[] FourFour(int count) =>
            Enumerable.Range(0, count).Select(i => new TakeMeasure((ulong)i * 4 * Q, 4 * Q, 4, 4)).ToArray();

        private static CapturedNoteEvent On(int pitch, double quarters, int velocity = 90) =>
            new(true, pitch, velocity, quarters * Q);

        private static CapturedNoteEvent Off(int pitch, double quarters) =>
            new(false, pitch, 0, quarters * Q);

        // ── assembling ───────────────────────────────────────────────────────

        [Fact]
        public void LooselyPlayedQuartersLandOnTheBeats()
        {
            var take = TakeAssembler.Assemble(new[]
            {
                On(60, 0.03), Off(60, 0.95),
                On(62, 1.04), Off(62, 1.97),
            }, FourFour(1), 4.0 * Q);

            Assert.Equal(2, take.Count);
            Assert.Equal(0UL, take[0].Start);
            Assert.Equal(Q, take[0].End);
            Assert.Equal(Q, take[1].Start);
            Assert.Equal(2 * Q, take[1].End);
            Assert.Equal(60, take[0].Tones.Single().Pitch);
            Assert.Equal(90, take[0].Tones.Single().Velocity);
        }

        [Fact]
        public void APlayedTripletIsWrittenInExactThirdsOfTheBeat()
        {
            var take = TakeAssembler.Assemble(new[]
            {
                On(60, 0.02), Off(60, 0.31),
                On(62, 0.35), Off(62, 0.65),
                On(64, 0.68), Off(64, 0.98),
            }, FourFour(1), 4.0 * Q);

            Assert.Equal(new[] { 0UL, Q / 3, 2 * Q / 3 }, take.Select(n => n.Start));
            Assert.All(take, n => Assert.Equal(Q / 3, n.Duration));
        }

        [Fact]
        public void NotesStruckTogetherBecomeOneChord()
        {
            var take = TakeAssembler.Assemble(new[]
            {
                On(60, 0.01), On(64, 0.02), On(67, 0.03),
                Off(60, 0.97), Off(64, 0.98), Off(67, 0.96),
            }, FourFour(1), 4.0 * Q);

            var chord = Assert.Single(take);
            Assert.Equal(new[] { 60, 64, 67 }, chord.Tones.Select(t => t.Pitch));
            Assert.Equal(0UL, chord.Start);
            Assert.Equal(Q, chord.End);
        }

        [Fact]
        public void ANoteHeldIntoTheNextIsTrimmedWhereTheNextBegins()
        {
            var take = TakeAssembler.Assemble(new[]
            {
                On(60, 0.0), On(62, 1.0), Off(60, 1.5), Off(62, 2.0),
            }, FourFour(1), 4.0 * Q);

            Assert.Equal(2, take.Count);
            Assert.Equal(Q, take[0].End);
            Assert.Equal(Q, take[1].Start);
        }

        [Fact]
        public void AKeyStillHeldWhenTheTakeEndsStopsThere()
        {
            var take = TakeAssembler.Assemble(new[] { On(60, 0.0) }, FourFour(1), 2.0 * Q);

            var note = Assert.Single(take);
            Assert.Equal(0UL, note.Start);
            Assert.Equal(2 * Q, note.End);
        }

        [Fact]
        public void ALoneNoteJustPastTheHalfBeatIsNotReadAsASeptuplet()
        {
            // 0.57 of a beat lies almost exactly on 4/7. The default divisions leave 7 out.
            var take = TakeAssembler.Assemble(new[] { On(60, 0.57), Off(60, 1.0) }, FourFour(1), 4.0 * Q);

            Assert.Equal(Q / 2, Assert.Single(take).Start);
        }

        [Fact]
        public void NothingPlayedGivesNothing()
        {
            Assert.Empty(TakeAssembler.Assemble(new CapturedNoteEvent[0], FourFour(1), 4.0 * Q));
        }

        [Fact]
        public void TheTakeAsPlayedShowsEachNoteUnquantizedAndAHeldKeyRunningToNow()
        {
            // Ruling D333: the notes are shown while they are played.
            var shown = TakeAssembler.AsPlayed(new[]
            {
                On(60, 0.03), Off(60, 0.95),
                On(62, 1.04),
            }, nowChronons: 1.5 * Q);

            Assert.Equal(2, shown.Count);
            Assert.Equal((0.03 * Q, 0.95 * Q, 60), shown[0]);
            Assert.Equal((1.04 * Q, 1.5 * Q, 62), shown[1]);
        }

        // ── capturing ────────────────────────────────────────────────────────

        [Fact]
        public void ASnapshotGivesWhatHasBeenPlayedSoFarWithoutEndingTheTake()
        {
            var capture = new MidiTakeCapture();
            Assert.Empty(capture.Snapshot());

            capture.Begin(() => 10);
            capture.OnNoteReceived(null, new MidiNoteReceived(true, 0, 60, 80, 0));

            Assert.Single(capture.Snapshot());
            Assert.True(capture.IsCapturing);
            Assert.Single(capture.End());
        }

        [Fact]
        public void TheCaptureStampsEachNoteWithTheClockPositionAndIgnoresNotesOutsideATake()
        {
            var capture = new MidiTakeCapture();
            double clock = 100;

            capture.OnNoteReceived(null, new MidiNoteReceived(true, 0, 60, 80, 0)); // before the take
            capture.Begin(() => clock);
            capture.OnNoteReceived(null, new MidiNoteReceived(true, 0, 60, 80, 0));
            clock = 250;
            capture.OnNoteReceived(null, new MidiNoteReceived(false, 0, 60, 0, 0));
            var played = capture.End();
            capture.OnNoteReceived(null, new MidiNoteReceived(true, 0, 62, 80, 0)); // after it

            Assert.False(capture.IsCapturing);
            Assert.Equal(2, played.Count);
            Assert.Equal(new CapturedNoteEvent(true, 60, 80, 100), played[0]);
            Assert.Equal(new CapturedNoteEvent(false, 60, 0, 250), played[1]);
        }

        [Fact]
        public void ATakeBeginsWithItsFirstNoteOnAndAnnouncesItOnce()
        {
            // Ruling D329: nothing is recorded until the first note arrives.
            var capture = new MidiTakeCapture();
            var announced = new List<long>();

            capture.Begin(() => 500, announced.Add);
            capture.OnNoteReceived(null, new MidiNoteReceived(false, 0, 48, 0, 11)); // a key already down, let go
            Assert.Empty(announced);
            capture.OnNoteReceived(null, new MidiNoteReceived(true, 0, 60, 80, 22));
            capture.OnNoteReceived(null, new MidiNoteReceived(true, 0, 64, 80, 33));
            var played = capture.End();

            Assert.Equal(new long[] { 22 }, announced);
            Assert.Equal(new[] { 60, 64 }, played.Select(e => e.Pitch));
        }

        // ── writing ──────────────────────────────────────────────────────────

        private static (Composition Comp, List<Measure> Measures) NewComposition(int measures = 2)
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: measures);
            return (comp, comp.Measures.ToList());
        }

        private static int VoiceChannel(Composition comp) =>
            comp.Measures[0].ChannelBars.First(b => b is ChannelBar_Voice).ChannelIndex;

        private static List<(ulong Start, ulong End, ChannelEvent Event)> Sounding(List<Measure> measures, int channel) =>
            measures.SelectMany(m => m.GetChannelBar(channel)!.Events
                    .Where(e => e is ZyNote or ZyChord)
                    .Select(e => (m.StartTime + e.StartTime, m.StartTime + e.StartTime + (e.MetricChronons ?? 0), e)))
                .OrderBy(x => x.Item1)
                .ToList();

        private static void AssertNoHoles(List<Measure> measures, int channel)
        {
            foreach (var m in measures)
            {
                ulong cursor = 0;
                foreach (var e in m.GetChannelBar(channel)!.Events.Where(e => e.MetricChronons is > 0))
                {
                    Assert.Equal(cursor, e.StartTime);
                    cursor = e.StartTime + e.MetricChronons!.Value;
                }
                Assert.Equal(m.Duration, cursor);
            }
        }

        private static TakeNote Note(ulong start, ulong end, params int[] pitches) =>
            new(start, end, pitches.Select(p => new TakeTone(p, 90)).ToArray());

        [Fact]
        public void AnAddedTakeIsWrittenAndLeavesNoHole()
        {
            var (comp, measures) = NewComposition();
            int channel = VoiceChannel(comp);

            int written = TakeWriter.Write(measures, channel, new[] { Note(0, Q, 60), Note(Q, 2 * Q, 62) }, TakeWriteMode.Add);

            Assert.Equal(2, written);
            var sounding = Sounding(measures, channel);
            Assert.Equal(new[] { 60, 62 }, sounding.Select(s => ((ZyNote)s.Event).MidiNoteNum));
            Assert.Equal(90, ((ZyNote)sounding[0].Event).Velocity);
            AssertNoHoles(measures, channel);
        }

        [Fact]
        public void AddCutsOnlyWhereThePlayedNotesFall()
        {
            var (comp, measures) = NewComposition();
            int channel = VoiceChannel(comp);
            TakeWriter.Write(measures, channel, new[] { Note(0, 4 * Q, 48) }, TakeWriteMode.Add); // a whole note standing there

            TakeWriter.Write(measures, channel, new[] { Note(Q, 2 * Q, 72) }, TakeWriteMode.Add);

            var sounding = Sounding(measures, channel);
            Assert.Equal(new[] { 48, 72, 48 }, sounding.Select(s => ((ZyNote)s.Event).MidiNoteNum));
            Assert.Equal(new[] { 0UL, Q, 2 * Q }, sounding.Select(s => s.Start));
            Assert.Equal(4 * Q, sounding[2].End);
            AssertNoHoles(measures, channel);
        }

        [Fact]
        public void ReplaceClearsTheWholeStretchPlayedSilencesIncluded()
        {
            var (comp, measures) = NewComposition();
            int channel = VoiceChannel(comp);
            TakeWriter.Write(measures, channel, new[] { Note(0, 4 * Q, 48) }, TakeWriteMode.Add);

            // Two short notes with a silence between them, inside the old whole note.
            TakeWriter.Write(measures, channel, new[] { Note(Q, Q + Q / 2, 72), Note(2 * Q, 2 * Q + Q / 2, 74) }, TakeWriteMode.Replace);

            var sounding = Sounding(measures, channel);
            Assert.Equal(new[] { 48, 72, 74, 48 }, sounding.Select(s => ((ZyNote)s.Event).MidiNoteNum));
            Assert.Equal(Q, sounding[0].End);                 // old note kept up to the stretch
            Assert.Equal(2 * Q + Q / 2, sounding[3].Start);   // and from its end on
            AssertNoHoles(measures, channel);
        }

        // ── push (ruling D331) ───────────────────────────────────────────────

        [Fact]
        public void PushMovesWhatFollowsLaterByTheLengthOfTheTake()
        {
            var (comp, measures) = NewComposition();
            int channel = VoiceChannel(comp);
            TakeWriter.Write(measures, channel,
                new[] { Note(0, Q, 48), Note(Q, 2 * Q, 50), Note(2 * Q, 3 * Q, 52) }, TakeWriteMode.Add);

            int written = TakeWriter.Write(measures, channel, new[] { Note(Q, 2 * Q, 72) }, TakeWriteMode.Push, out int dropped);

            Assert.Equal(1, written);
            Assert.Equal(0, dropped);
            var sounding = Sounding(measures, channel);
            Assert.Equal(new[] { 48, 72, 50, 52 }, sounding.Select(s => ((ZyNote)s.Event).MidiNoteNum));
            Assert.Equal(new[] { 0UL, Q, 2 * Q, 3 * Q }, sounding.Select(s => s.Start));
            AssertNoHoles(measures, channel);
        }

        [Fact]
        public void PushCutsANoteStraddlingTheTakeAndMovesItsLaterPart()
        {
            var (comp, measures) = NewComposition();
            int channel = VoiceChannel(comp);
            TakeWriter.Write(measures, channel, new[] { Note(0, 4 * Q, 48) }, TakeWriteMode.Add);

            TakeWriter.Write(measures, channel, new[] { Note(Q, 2 * Q, 72) }, TakeWriteMode.Push);

            // 48 keeps its first beat; its other three beats now run from beat 3 across
            // the bar line into the next bar, as two tied segments.
            var sounding = Sounding(measures, channel);
            Assert.Equal(new[] { 48, 72, 48, 48 }, sounding.Select(s => ((ZyNote)s.Event).MidiNoteNum));
            Assert.Equal(new[] { 0UL, Q, 2 * Q, 4 * Q }, sounding.Select(s => s.Start));
            Assert.Equal(new[] { Q, 2 * Q, 4 * Q, 5 * Q }, sounding.Select(s => s.End));
            Assert.Equal(TieFlags.Right, ((ZyNote)sounding[2].Event).Tie);
            Assert.Equal(TieFlags.Left, ((ZyNote)sounding[3].Event).Tie);
            AssertNoHoles(measures, channel);
        }

        [Fact]
        public void PushReportsWhatFallsPastTheEnd()
        {
            var (comp, measures) = NewComposition(measures: 2);
            int channel = VoiceChannel(comp);
            TakeWriter.Write(measures, channel, new[] { Note(7 * Q, 8 * Q, 48) }, TakeWriteMode.Add);

            TakeWriter.Write(measures, channel, new[] { Note(0, 2 * Q, 72) }, TakeWriteMode.Push, out int dropped);

            Assert.Equal(1, dropped);
            Assert.Equal(new[] { 72 }, Sounding(measures, channel).Select(s => ((ZyNote)s.Event).MidiNoteNum));
            AssertNoHoles(measures, channel);
        }

        [Fact]
        public void ANoteAcrossABarLineIsWrittenAsTiedSegments()
        {
            var (comp, measures) = NewComposition();
            int channel = VoiceChannel(comp);

            TakeWriter.Write(measures, channel, new[] { Note(3 * Q, 5 * Q, 60) }, TakeWriteMode.Add);

            var sounding = Sounding(measures, channel);
            Assert.Equal(2, sounding.Count);
            Assert.Equal(4 * Q, sounding[0].End);
            Assert.Equal(4 * Q, sounding[1].Start);
            Assert.Equal(TieFlags.Right, ((ZyNote)sounding[0].Event).Tie);
            Assert.Equal(TieFlags.Left, ((ZyNote)sounding[1].Event).Tie);
            AssertNoHoles(measures, channel);
        }

        [Fact]
        public void SeveralTonesAreWrittenAsOneChord()
        {
            var (comp, measures) = NewComposition();
            int channel = VoiceChannel(comp);

            TakeWriter.Write(measures, channel, new[] { Note(0, Q, 60, 64, 67) }, TakeWriteMode.Add);

            var chord = Assert.IsType<ZyChord>(Assert.Single(Sounding(measures, channel)).Event);
            Assert.Equal(new[] { 60, 64, 67 }, chord.Notes.Select(n => n.MidiNoteNum));
            Assert.Equal(Q, chord.MetricChronons);
        }
    }
}

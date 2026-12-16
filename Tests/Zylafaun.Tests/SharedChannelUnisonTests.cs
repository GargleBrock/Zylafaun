using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D281 ninth amendment: staves holding the same MIDI number sound on one
    /// channel. A MIDI note-off ends every note of its key on its channel, so when
    /// two such staves sound the same pitch at once the playback scheduler sends
    /// the note-off only when the last of them ends.
    /// </summary>
    public class SharedChannelUnisonTests
    {
        private sealed class RecordingSink : IPlaybackNoteSink
        {
            private readonly object _gate = new();
            private readonly List<string> _events = new();
            public void NoteOn(int channel, int pitch, int velocity) { lock (_gate) _events.Add($"on {channel} {pitch}"); }
            public void NoteOff(int channel, int pitch) { lock (_gate) _events.Add($"off {channel} {pitch}"); }
            public void KeyPressure(int channel, int pitch, int pressure) { }
            public List<string> Events { get { lock (_gate) return _events.ToList(); } }
        }

        // Plays the notes through a real scheduler at half a millisecond a tick and
        // returns what reached the sink.
        private static List<string> Play(params PlaybackNoteScheduler.NoteEvent[] notes)
        {
            var sink = new RecordingSink();
            var sorted = notes.OrderBy(n => n.Start).ToArray();
            long end = sorted.Max(n => n.End) + 20;
            var scheduler = new PlaybackNoteScheduler(
                new IPlaybackNoteSink[] { sink }, sorted, startNoteIndex: 0, startTicks: 0,
                endTick: end, baseMsPerTick: 0.5, baseTempoBpm: 120, ticksPerQuarter: 480,
                tempoMap: null, tempoMapStepTicks: 1);
            scheduler.Start();
            var watch = Stopwatch.StartNew();
            while (!scheduler.Finished && watch.ElapsedMilliseconds < 10_000) Thread.Sleep(5);
            scheduler.Stop();
            Assert.True(scheduler.Finished);
            return sink.Events;
        }

        private static PlaybackNoteScheduler.NoteEvent Note(int channel, int pitch, long start, long end)
            => new(pitch, channel, 90, start, end);

        [Fact]
        public void AShorterNoteInsideAUnisonOnOneChannel_DoesNotEndTheLongerOne()
        {
            var events = Play(Note(0, 60, 0, 120), Note(0, 60, 30, 60));

            Assert.Equal(new[] { "on 0 60", "on 0 60", "off 0 60" }, events);
        }

        [Fact]
        public void TheEarlierEndingNoteOfAnOverlappingUnison_SendsNoNoteOff()
        {
            var events = Play(Note(0, 60, 0, 60), Note(0, 60, 30, 120));

            Assert.Equal(new[] { "on 0 60", "on 0 60", "off 0 60" }, events);
        }

        [Fact]
        public void TheSamePitchOnTwoChannels_EndsOnEachChannelByItself()
        {
            var events = Play(Note(0, 60, 0, 120), Note(1, 60, 30, 60));

            Assert.Equal(new[] { "on 0 60", "on 1 60", "off 1 60", "off 0 60" }, events);
        }

        [Fact]
        public void NotesThatFollowOneAnother_OnOneKey_EachEnd()
        {
            var events = Play(Note(0, 60, 0, 40), Note(0, 60, 60, 100));

            Assert.Equal(new[] { "on 0 60", "off 0 60", "on 0 60", "off 0 60" }, events);
        }
    }
}

using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D386 (2026-10-20): a chord is tied exactly as a note is — stored per bar,
    /// played once, saved with its tie.
    /// </summary>
    public class TiedChordTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static ZyChord Chord(ulong start, ulong length, TieFlags tie, params int[] pitches)
        {
            var chord = new ZyChord
            {
                StartTime = start, AbsoluteStartTime = start, MetricChronons = length,
                Channel = 0, Tie = tie,
            };
            foreach (int p in pitches) chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 80 });
            return chord;
        }

        [Fact]
        public void ChordTones_CarryTheChordsTie()
        {
            var chord = Chord(0, Q, TieFlags.Right, 60, 64, 67);
            Assert.All(chord.SoundingNotes(), t => Assert.Equal(TieFlags.Right, t.Tie));
        }

        [Fact]
        public void TiedChord_PlaysEachToneOnce_AcrossTheBarLine()
        {
            var first = Chord(3 * Q, Q, TieFlags.Right, 60, 64, 67);
            var second = Chord(4 * Q, 2 * Q, TieFlags.Left, 60, 64, 67);

            var merged = ScheduledPlaybackService.MergeTiedSegments(
                new[] { first, second }.SoundingNotes());

            Assert.Equal(3, merged.Count);
            Assert.All(merged, n =>
            {
                Assert.Equal(3 * Q, n.AbsoluteStartTime);
                Assert.Equal(3 * Q, n.MetricChronons);
            });
        }

        [Fact]
        public void UntiedChord_StruckAgain_IsNotMerged()
        {
            var first = Chord(3 * Q, Q, TieFlags.None, 60, 64);
            var second = Chord(4 * Q, Q, TieFlags.None, 60, 64);

            var merged = ScheduledPlaybackService.MergeTiedSegments(
                new[] { first, second }.SoundingNotes());

            Assert.Equal(4, merged.Count);
        }

        [Fact]
        public void ChordClone_KeepsItsTie()
        {
            var chord = Chord(0, Q, TieFlags.Both, 60, 64);
            var copy = Assert.IsType<ZyChord>(chord.Clone());
            Assert.Equal(TieFlags.Both, copy.Tie);
        }

        [Fact]
        public void FileRoundTrip_KeepsAChordsTie()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            int ch = comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                .OrderBy(c => c.ChannelIndex).First().ChannelIndex;

            var chord = new ZyChord { StartTime = 0UL, MetricChronons = 960UL, Channel = ch, Tie = TieFlags.Right };
            chord.AddNote(new ZyNote { MidiNoteNum = 60, Velocity = 90 });
            chord.AddNote(new ZyNote { MidiNoteNum = 64, Velocity = 90 });
            comp.GetMeasure(1)!.GetChannelBar(ch)!.AddEvent(chord, comp);

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));
            var back = Assert.Single(restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyChord>());
            Assert.Equal(TieFlags.Right, back.Tie);
        }
    }
}

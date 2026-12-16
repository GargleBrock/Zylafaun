using System;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A note's beat strength (<see cref="ChannelEvent.AccentLevel"/>, 0..8) is read from the
    /// meter's accent map at the note's own start within its bar (2026-11-03,
    /// wip/note-length-lookup). Before, it was read at a stored beat decimal that was set only
    /// when the piano roll first opened a composition, so a note added or moved afterwards took
    /// beat 1's strength wherever it stood. That decimal and the bar-and-beat object it was
    /// copied from are gone; the start time is the only position the note keeps.
    /// </summary>
    public class AccentLevelPositionTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        private const ulong S = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;

        private static ChannelBar_Voice OneBar(int numerator, int denominator, out ZyMeter meter, out Composition composition)
        {
            composition = new Composition();
            meter = new ZyMeter(new TimeSignature(numerator, denominator));
            composition.RegisterMeter(meter);
            var measure = new Measure(1, 1, meter, composition);
            measure.StartTime = 0;
            measure.Duration = W * (ulong)numerator / (ulong)denominator;
            measure.SetChannelBar(0, new ChannelBar_Voice(0, 1));
            composition.Measures.Add(measure);
            return (ChannelBar_Voice)measure.GetChannelBar(0)!;
        }

        /// <summary>The level the accent map gives the slot a start falls on: four slots per beat.</summary>
        private static int Expected(ZyMeter meter, ulong start)
        {
            var accents = meter.BeatMap.GetAccents(4);
            ulong slot = start / (W / (ulong)meter.Signature.BeatUnit / 4);
            double w = accents[Math.Min((int)slot, accents.Length - 1)];
            return (int)Math.Round(Math.Clamp(w, 0.0, 1.0) * 8.0, MidpointRounding.AwayFromZero);
        }

        [Theory]
        [InlineData(4, 4)]
        [InlineData(3, 4)]
        [InlineData(6, 8)]
        [InlineData(2, 2)]
        public void EachNote_TakesTheStrengthOfItsOwnPosition(int numerator, int denominator)
        {
            var bar = OneBar(numerator, denominator, out var meter, out var composition);
            ulong slot = W / (ulong)denominator / 4;
            int slots = numerator * 4;
            for (int i = 0; i < slots; i++)
            {
                var note = new ZyNote(startTime: (ulong)i * slot, duration: slot, pitch: 60 + i % 12, velocity: 80);
                bar.AddEvent(note, composition);
                Assert.Equal(Expected(meter, note.StartTime), note.AccentLevel);
            }
        }

        [Fact]
        public void TheDownbeat_IsStrongerThanTheSecondBeat_In44()
        {
            // Guards the test above against a map where every slot weighs the same.
            var bar = OneBar(4, 4, out _, out var composition);
            var one = new ZyNote(startTime: 0UL, duration: Q, pitch: 60, velocity: 80);
            var two = new ZyNote(startTime: Q, duration: Q, pitch: 62, velocity: 80);
            bar.AddEvent(one, composition);
            bar.AddEvent(two, composition);
            Assert.True(one.AccentLevel > two.AccentLevel, $"beat 1 {one.AccentLevel}, beat 2 {two.AccentLevel}");
        }

        [Fact]
        public void AMovedNote_TakesItsNewPositionsStrength()
        {
            var bar = OneBar(4, 4, out var meter, out var composition);
            var note = new ZyNote(startTime: 0UL, duration: S, pitch: 60, velocity: 80);
            bar.AddEvent(note, composition);
            Assert.Equal(Expected(meter, 0), note.AccentLevel);
            note.StartTime = Q + E + S;
            Assert.Equal(Expected(meter, Q + E + S), note.AccentLevel);
            Assert.NotEqual(Expected(meter, 0), note.AccentLevel);
        }

        [Fact]
        public void ANoteWithNoMeter_HasStrengthZero()
        {
            var note = new ZyNote(startTime: Q, duration: Q, pitch: 60, velocity: 80);
            Assert.Equal(0, note.AccentLevel);
        }
    }
}

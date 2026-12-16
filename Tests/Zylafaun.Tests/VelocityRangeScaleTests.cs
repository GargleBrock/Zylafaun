using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D520 second amendment (his choice 2026-11-16): the range scale of a voice's velocities.
    /// Each note keeps its set velocity beside the velocity played while the scale is away
    /// from 0. D520 fourth amendment (2026-11-17): the scale works about the AVERAGE of the
    /// voice's set velocities and keeps the notes' order — −1 plays every note at the average,
    /// 0 at its set velocity, +1 spreads them about the average until the first reaches 0 or
    /// 127. Pure model work.
    /// </summary>
    public class VelocityRangeScaleTests
    {
        private static List<ZyNote> Voice(params int[] velocities)
            => velocities.Select(v => new ZyNote { MidiNoteNum = 60, Velocity = v }).ToList();

        private static int[] Played(List<ZyNote> notes) => notes.Select(n => n.EffectiveVelocity).ToArray();

        [Fact]
        public void AtMinusOne_EveryNotePlaysAtTheAverage_AndKeepsItsSetVelocity()
        {
            var notes = Voice(40, 80, 60);
            VelocityRangeScale.Apply(notes, -1.0);
            Assert.Equal(new[] { 60, 60, 60 }, Played(notes));
            Assert.Equal(new int?[] { 40, 80, 60 }, notes.Select(n => n.SetVelocity).ToArray());
        }

        [Fact]
        public void BetweenMinusOneAndZero_EachNoteStandsThatFractionOfItsDistanceFromTheAverage()
        {
            var notes = Voice(40, 80, 60);
            VelocityRangeScale.Apply(notes, -0.5);
            Assert.Equal(new[] { 50, 70, 60 }, Played(notes));
        }

        [Fact]
        public void AtPlusOne_TheNotesSpreadAboutTheAverageUntilTheFirstReachesAnEdge()
        {
            // Average 60; the softest (40) reaches 0 before the loudest (80) reaches 127.
            var notes = Voice(40, 80, 60);
            VelocityRangeScale.Apply(notes, 1.0);
            Assert.Equal(new[] { 0, 120, 60 }, Played(notes));
            // Average 100; the loudest (120) reaches 127 first.
            var loud = Voice(80, 120, 100);
            VelocityRangeScale.Apply(loud, 1.0);
            Assert.Equal(new[] { 73, 127, 100 }, Played(loud));
        }

        [Fact]
        public void TheNotesOrderNeverChanges()
        {
            var sets = new[] { 12, 97, 55, 31, 120, 64, 8, 77 };
            foreach (double scale in new[] { -0.9, -0.5, -0.1, 0.1, 0.5, 0.9, 1.0 })
            {
                var notes = Voice(sets);
                VelocityRangeScale.Apply(notes, scale);
                var played = Played(notes);
                for (int i = 0; i < sets.Length; i++)
                    for (int j = 0; j < sets.Length; j++)
                        if (sets[i] < sets[j]) Assert.True(played[i] <= played[j], $"scale {scale}: {sets[i]} played above {sets[j]}");
                Assert.All(played, v => Assert.InRange(v, 0, 127));
            }
        }

        [Fact]
        public void BackAtZero_EveryNotePlaysAtItsSetVelocity_AndTheSecondNumberIsDropped()
        {
            var notes = Voice(40, 80, 60);
            VelocityRangeScale.Apply(notes, -1.0);
            VelocityRangeScale.Apply(notes, 0.7);
            VelocityRangeScale.Apply(notes, 0.0);
            Assert.Equal(new[] { 40, 80, 60 }, Played(notes));
            Assert.All(notes, n => Assert.Null(n.SetVelocity));
        }

        [Fact]
        public void OneSetVelocityThroughout_HasNothingToScale()
        {
            var notes = Voice(70, 70);
            VelocityRangeScale.Apply(notes, 1.0);
            Assert.Equal(new[] { 70, 70 }, Played(notes));
            VelocityRangeScale.Apply(notes, -1.0);
            Assert.Equal(new[] { 70, 70 }, Played(notes));
        }

        [Fact]
        public void TheSemiologicalOffsetStaysTheNotesOwn()
        {
            var notes = new List<ZyNote>
            {
                new() { MidiNoteNum = 60, Velocity = 50, SemiologicalOffset = 10 }, // sounds at 60
                new() { MidiNoteNum = 62, Velocity = 80 },
            };
            VelocityRangeScale.Apply(notes, -0.5);      // average 70
            Assert.Equal(new[] { 65, 75 }, Played(notes));
            Assert.Equal(55, notes[0].Velocity); // 65 less its offset of 10
            Assert.Equal(60, notes[0].SetVelocity);
        }

        [Fact]
        public void Reconcile_TakesAVelocityChangedSinceAsTheNotesSetVelocity()
        {
            var notes = Voice(40, 80, 60);
            VelocityRangeScale.Apply(notes, -0.5);      // average 60: plays 50, 70, 60
            notes[2].Velocity = 65;                     // changed by hand: 70 at half its distance from 60
            notes.Add(new ZyNote { MidiNoteNum = 64, Velocity = 55 }); // added since: 50 at half its distance
            VelocityRangeScale.Reconcile(notes, -0.5);
            Assert.Equal(new int?[] { 40, 80, 70, 50 }, notes.Select(n => n.SetVelocity).ToArray());
            VelocityRangeScale.Apply(notes, 0.0);
            Assert.Equal(new[] { 40, 80, 70, 50 }, Played(notes));
        }

        [Fact]
        public void ChantNotesWithoutMeter_AreScaledWithTheMetricNotes()
        {
            // Third amendment: both note types keep a set velocity.
            var notes = new List<ChannelEvent>
            {
                new ZyAMNote(0UL, 1UL, 60, 40),
                new ZyNote { MidiNoteNum = 62, Velocity = 80 },
            };
            VelocityRangeScale.Apply(notes, 1.0);       // average 60: 40 reaches 0 first
            Assert.Equal(0, ((ZyAMNote)notes[0]).Velocity);
            Assert.Equal(40, ((ZyAMNote)notes[0]).SetVelocity);
            Assert.Equal(120, ((ZyNote)notes[1]).EffectiveVelocity);
            VelocityRangeScale.Apply(notes, 0.0);
            Assert.Equal(40, ((ZyAMNote)notes[0]).Velocity);
            Assert.Null(((ZyAMNote)notes[0]).SetVelocity);
        }

        [Fact]
        public void ASlidersStay_IsOneUndoStep_NotesAndTheVoicesNumberTogether()
        {
            // Third amendment: Ctrl+Z for the velocity sliders.
            Zylafaun.Services.UndoRedoManager.Instance.Clear();
            EditHistory.Reset();
            var document = new object();
            var channel = new ChannelMetadata(1, "Voice", 0);
            var notes = Voice(40, 80, 60);
            int restores = 0;

            var edit = VoiceVelocityUndoableEdit.Begin("Change a voice's velocity range scale", document, notes, channel, () => restores++);
            Assert.NotNull(edit);
            VelocityRangeScale.Reconcile(notes, VelocityRangeScale.Of(channel));
            VelocityRangeScale.Set(channel, notes, -0.5);
            VelocityRangeScale.Set(channel, notes, 1.0);
            edit!.Commit();
            Assert.Equal(new[] { 0, 120, 60 }, Played(notes));

            Zylafaun.Services.UndoRedoManager.Instance.Undo();
            Assert.Equal(new[] { 40, 80, 60 }, Played(notes));
            Assert.All(notes, n => Assert.Null(n.SetVelocity));
            Assert.Equal(0.0, VelocityRangeScale.Of(channel));
            Assert.Equal(1, restores);

            Zylafaun.Services.UndoRedoManager.Instance.Redo();
            Assert.Equal(new[] { 0, 120, 60 }, Played(notes));
            Assert.Equal(1.0, VelocityRangeScale.Of(channel));
            Assert.Equal(40, notes[0].SetVelocity);
        }

        [Fact]
        public void Set_KeepsTheNumberOnTheChannel_AndDropsItAtZero()
        {
            var channel = new ChannelMetadata(1, "Voice", 0);
            var notes = Voice(40, 80);
            Assert.Equal(0.0, VelocityRangeScale.Of(channel));
            VelocityRangeScale.Set(channel, notes, -0.25);  // average 60
            Assert.Equal(-0.25, VelocityRangeScale.Of(channel));
            Assert.Equal(new[] { 45, 75 }, Played(notes));
            VelocityRangeScale.Set(channel, notes, 0.0);
            Assert.False(channel.HasParameter(VelocityRangeScale.ParameterKey));
            Assert.Equal(new[] { 40, 80 }, Played(notes));
        }
    }
}

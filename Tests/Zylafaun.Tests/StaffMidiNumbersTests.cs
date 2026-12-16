using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Midi;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D281, fourth to seventh amendments: every staff of a composition sounds on
    /// its own MIDI number, 1 to 48, kept on its channel resource; the sounding channel is
    /// the number less one.
    /// </summary>
    public class StaffMidiNumbersTests
    {
        private static Composition EmptyComposition()
            => new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);

        /// <summary>A staff made the Sketch's way: a channel resource, taken up by the
        /// whole composition, and its channel made from it.</summary>
        private static int AddStaff(Composition comp, string name, int midiNumber, ClefType clef = ClefType.TrebleG)
        {
            var resource = comp.ChannelResources.Add(new ChannelResource
            {
                Name = name, ClefType = clef, MidiChannel = midiNumber,
            });
            comp.SketchForm.ChannelInstantiations.Add(resource.Id);
            comp.SyncSurfaceChannelsToInstantiations();
            return comp.ChannelMetadata.Values.Single(md =>
                md.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int id && id == resource.Id)
                .ChannelIndex;
        }

        [Fact]
        public void AStaffSoundsOnTheNumberItsChannelResourceHolds()
        {
            var comp = EmptyComposition();
            int a = AddStaff(comp, "Cantus", 3);
            int b = AddStaff(comp, "Altus", 17);
            int c = AddStaff(comp, "Bassus", 48);

            var sounding = StaffMidiNumbers.SoundingChannels(comp);

            Assert.Equal(2, sounding[a]);
            Assert.Equal(16, sounding[b]);
            Assert.Equal(47, sounding[c]);
            Assert.Equal(3, sounding.Count);
        }

        [Fact]
        public void TheTempoChannelIsNotAVoiceAndTakesNoNumber()
        {
            var comp = EmptyComposition();
            int staff = AddStaff(comp, "Cantus", 1);

            var sounding = StaffMidiNumbers.SoundingChannels(comp);

            // Channel index 0 is the Foundation (tempo) channel of every composition.
            Assert.False(sounding.ContainsKey(0));
            Assert.Equal(0, sounding[staff]);
            Assert.Equal(-1, StaffMidiNumbers.SoundingChannelOf(comp, 0));
        }

        /// <summary>D281 ninth amendment, his ruling: "both should sound on the one channel".</summary>
        [Fact]
        public void StavesHoldingTheSameNumber_AllSoundOnThatOneChannel()
        {
            var comp = EmptyComposition();
            int a = AddStaff(comp, "Cantus", 2);
            int b = AddStaff(comp, "Altus", 2);
            int c = AddStaff(comp, "Tenor", 1);

            var sounding = StaffMidiNumbers.SoundingChannels(comp);

            Assert.Equal(1, sounding[a]);
            Assert.Equal(1, sounding[b]);
            Assert.Equal(0, sounding[c]);
            Assert.Empty(StaffMidiNumbers.VoicesWithoutANumber(comp));
        }

        [Fact]
        public void StavesOfAPieceSavedBeforeTheNumbersActed_AllHoldingOne_SoundTogetherOnChannelOne()
        {
            var comp = EmptyComposition();
            int a = AddStaff(comp, "Cantus", 1);
            int b = AddStaff(comp, "Altus", 1);
            int c = AddStaff(comp, "Tenor", 1);
            int d = AddStaff(comp, "Bassus", 1);

            var sounding = StaffMidiNumbers.SoundingChannels(comp);

            Assert.Equal(new[] { 0, 0, 0, 0 }, new[] { sounding[a], sounding[b], sounding[c], sounding[d] });
            Assert.All(comp.ChannelResources.Resources, r => Assert.Equal(1, r.MidiChannel));
        }

        [Fact]
        public void AVoiceWithNoChannelResource_PassesOverEveryNumberAStaffHolds_ShareOrNot()
        {
            var comp = EmptyComposition();
            int flute = comp.CreateSurfaceChannel("Flute", 0);
            int a = AddStaff(comp, "Cantus", 1);
            int b = AddStaff(comp, "Altus", 1);
            int c = AddStaff(comp, "Tenor", 3);

            var sounding = StaffMidiNumbers.SoundingChannels(comp);

            Assert.Equal(0, sounding[a]);
            Assert.Equal(0, sounding[b]);
            Assert.Equal(2, sounding[c]);
            Assert.Equal(1, sounding[flute]);   // 1 and 3 are held: number 2
        }

        [Fact]
        public void VoicesWithNoChannelResource_TakeTheLowestFreeNumbersInScoreOrder()
        {
            var comp = EmptyComposition();
            int first = comp.CreateSurfaceChannel("Flute", 0);
            int second = comp.CreateSurfaceChannel("Oboe", 1);
            int staff = AddStaff(comp, "Organ", 1);

            var sounding = StaffMidiNumbers.SoundingChannels(comp);

            Assert.Equal(0, sounding[staff]);   // the stored number comes first
            Assert.Equal(1, sounding[first]);
            Assert.Equal(2, sounding[second]);
        }

        [Fact]
        public void APitchedStaffPassesOverThePercussionNumbers_AndAPercussionStaffTakesThem()
        {
            Assert.True(StaffMidiNumbers.IsPercussionNumber(10));
            Assert.True(StaffMidiNumbers.IsPercussionNumber(26));
            Assert.True(StaffMidiNumbers.IsPercussionNumber(42));
            Assert.False(StaffMidiNumbers.IsPercussionNumber(9));
            Assert.False(StaffMidiNumbers.IsPercussionNumber(58));

            var comp = EmptyComposition();
            var pitched = new List<int>();
            for (int i = 0; i < 12; i++) pitched.Add(comp.CreateSurfaceChannel($"Voice {i + 1}", i));
            int drums = AddStaff(comp, "Drums", 10, ClefType.Percussion);
            int moreDrums = AddStaff(comp, "More drums", 10, ClefType.Percussion);

            var sounding = StaffMidiNumbers.SoundingChannels(comp);

            // Twelve pitched voices: numbers 1 to 9, then 11, 12, 13.
            Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 10, 11, 12 }, pitched.Select(ch => sounding[ch]).ToArray());
            Assert.Equal(9, sounding[drums]);        // number 10
            Assert.Equal(9, sounding[moreDrums]);    // holds 10 as well: the two share it (ninth amendment)
        }

        [Fact]
        public void AStaffPastTheNumbersThereAre_HasNoneAndIsNamed()
        {
            var comp = EmptyComposition();
            var voices = new List<int>();
            for (int i = 0; i < 46; i++) voices.Add(comp.CreateSurfaceChannel($"Voice {i + 1}", i));

            var sounding = StaffMidiNumbers.SoundingChannels(comp);

            // Forty-five numbers are open to pitched staves (48 less 10, 26 and 42).
            Assert.Equal(45, sounding.Count);
            Assert.Equal(47, sounding[voices[44]]);
            Assert.False(sounding.ContainsKey(voices[45]));
            Assert.Equal(-1, StaffMidiNumbers.SoundingChannelOf(comp, voices[45]));
            var unnumbered = Assert.Single(StaffMidiNumbers.VoicesWithoutANumber(comp));
            Assert.Equal("Voice 46", unnumbered.Name);
        }

        [Fact]
        public void WithNoComposition_AnAssetsChannelStandsHeldWithinSixteen()
        {
            Assert.Equal(0, StaffMidiNumbers.SoundingChannelOf(null, 0));
            Assert.Equal(7, StaffMidiNumbers.SoundingChannelOf(null, 7));
            Assert.Equal(15, StaffMidiNumbers.SoundingChannelOf(null, 20));
        }

        [Fact]
        public void ANewStaffTakesTheLowestNumberNoStaffHolds()
        {
            Assert.Equal(1, StaffMidiNumbers.NextFor(new int[0], percussion: false));
            Assert.Equal(11, StaffMidiNumbers.NextFor(Enumerable.Range(1, 9), percussion: false));
            Assert.Equal(17, StaffMidiNumbers.NextFor(Enumerable.Range(1, 16), percussion: false));
            Assert.Equal(10, StaffMidiNumbers.NextFor(new[] { 1, 2 }, percussion: true));
            Assert.Equal(42, StaffMidiNumbers.NextFor(new[] { 10, 26 }, percussion: true));
        }
    }
}

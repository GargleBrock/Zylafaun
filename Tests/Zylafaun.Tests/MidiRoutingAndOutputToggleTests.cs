using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D281: the MIDI routing rule and the two per-composition output
    /// toggles, including what a pre-D281 file loads as. Since the fourth and
    /// seventh amendments the rule spreads 48 sounding channels across three
    /// ports of 16, the port following from the channel.
    /// </summary>
    public class MidiRoutingAndOutputToggleTests
    {
        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(9, 0, 9)]
        [InlineData(15, 0, 15)]
        [InlineData(16, 1, 0)]
        [InlineData(31, 1, 15)]
        [InlineData(32, 2, 0)]
        [InlineData(47, 2, 15)]
        public void ASoundingChannelGoesToThePortItsNumberNames(int soundingChannel, int port, int midiChannel)
        {
            var dest = MidiChannelRouting.DestinationOf(soundingChannel);
            Assert.NotNull(dest);
            Assert.Equal(port, dest!.Value.PortIndex);
            Assert.Equal(midiChannel, dest.Value.MidiChannel);
        }

        [Theory]
        [InlineData(48)]
        [InlineData(64)]
        [InlineData(-1)]
        public void NothingIsCarriedOutsideTheFortyEight(int soundingChannel)
        {
            Assert.Null(MidiChannelRouting.DestinationOf(soundingChannel));
        }

        [Fact]
        public void ThereAreThreePortsOfSixteen()
        {
            Assert.Equal(3, MidiChannelRouting.PortCount);
            Assert.Equal(16, MidiChannelRouting.ChannelsPerPort);
            Assert.Equal(48, MidiChannelRouting.SoundingChannelCount);
            Assert.Equal(3, MidiOutputService.PortCount);
        }

        [Fact]
        public void APortWithNoDeviceIsClosedAndWantsNothing()
        {
            // No device is opened here: the service is asked only about ports nothing was
            // picked for, and about ports that do not exist.
            var output = MidiOutputService.Instance;
            Assert.False(output.IsPortOpen(-1));
            Assert.False(output.IsPortOpen(3));
            Assert.Null(output.WantedDeviceNameOf(3));
            Assert.Null(output.OpenDeviceNameOf(-1));
            Assert.False(output.Open(3, "no such port"));
            Assert.Equal(-1, output.PortWanting(null, 0));
        }

        [Fact]
        public void ANewCompositionSoundsTheSoundfontAndNotMidi()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            Assert.True(comp.SoundfontOutputEnabled);
            Assert.False(comp.MidiOutputEnabled);
        }

        [Fact]
        public void TheTogglePairSurvivesTheDtoRoundTrip()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1)
            {
                SoundfontOutputEnabled = false,
                MidiOutputEnabled = true
            };

            var restored = CompositionMapper.FromDto(CompositionMapper.ToDto(comp));

            Assert.False(restored.SoundfontOutputEnabled);
            Assert.True(restored.MidiOutputEnabled);
        }

        [Fact]
        public void AFileWrittenBeforeD281LoadsWithSoundfontOnAndMidiOff()
        {
            // A pre-D281 file has neither key; the DTO's nullable pair is null.
            var dto = CompositionMapper.ToDto(new Composition(surfaceChannelCount: 1, initialMeasureCount: 1));
            dto.SoundfontOutputEnabled = null;
            dto.MidiOutputEnabled = null;

            var restored = CompositionMapper.FromDto(dto);

            Assert.True(restored.SoundfontOutputEnabled);
            Assert.False(restored.MidiOutputEnabled);
        }

        [Fact]
        public void TogglingAnOutputMarksTheCompositionUnsaved()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            comp.MarkSaved();

            comp.MidiOutputEnabled = true;

            Assert.True(comp.HasUnsavedChanges);
        }

        [Fact]
        public void ReassigningTheSameToggleValueDoesNotMarkUnsaved()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            comp.MarkSaved();

            comp.SoundfontOutputEnabled = comp.SoundfontOutputEnabled;

            Assert.False(comp.HasUnsavedChanges);
        }
    }
}

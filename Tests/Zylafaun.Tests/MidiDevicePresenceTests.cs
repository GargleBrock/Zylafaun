using Xunit;
using Zylafaun.Services.Midi;

namespace Zylafaun.Tests
{
    /// <summary>
    /// What a MIDI service does when a device is switched on or off while the
    /// program runs: the wanted device is opened when it arrives and closed when
    /// it goes, and nothing else is touched.
    /// </summary>
    public class MidiDevicePresenceTests
    {
        private static readonly string[] PianoPresent = { "Microsoft GS Wavetable Synth", "Roland Digital Piano" };
        private static readonly string[] PianoAbsent = { "Microsoft GS Wavetable Synth" };

        [Fact]
        public void WantedDeviceThatArrivesIsOpened() =>
            Assert.Equal(MidiDevicePresenceAction.Open,
                MidiDevicePresence.Decide("Roland Digital Piano", isOpen: false, PianoPresent));

        [Fact]
        public void WantedDeviceStillAbsentIsLeftClosed() =>
            Assert.Equal(MidiDevicePresenceAction.None,
                MidiDevicePresence.Decide("Roland Digital Piano", isOpen: false, PianoAbsent));

        [Fact]
        public void OpenDeviceThatIsGoneIsClosed() =>
            Assert.Equal(MidiDevicePresenceAction.Close,
                MidiDevicePresence.Decide("Roland Digital Piano", isOpen: true, PianoAbsent));

        [Fact]
        public void OpenDeviceStillPresentIsLeftOpen() =>
            Assert.Equal(MidiDevicePresenceAction.None,
                MidiDevicePresence.Decide("Roland Digital Piano", isOpen: true, PianoPresent));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void NoWantedDeviceOpensNothing(string? wanted) =>
            Assert.Equal(MidiDevicePresenceAction.None,
                MidiDevicePresence.Decide(wanted, isOpen: false, PianoPresent));
    }
}

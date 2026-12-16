using System;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A measurement, not a rule: the 128 General MIDI sound names, as the MIDI import names
    /// a voice the file leaves unnamed, and the instrument the clef choice (D552) reads in each.
    /// Does nothing unless GM_NAMES_PROBE is set.
    /// </summary>
    public class GeneralMidiSoundNamesProbe
    {
        private readonly ITestOutputHelper _out;
        public GeneralMidiSoundNamesProbe(ITestOutputHelper output) => _out = output;

        [Fact]
        public void Lists_what_each_sound_name_is_read_as()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GM_NAMES_PROBE"))) return;
            for (int p = 0; p < 128; p++)
            {
                string name = Zylafaun.Services.Midi.GeneralMidiSounds.Name(p)!;
                var practice = ClefPractice.For(null, name);
                _out.WriteLine($"{p + 1,3} {name,-28} {practice.Family,-28} {string.Join(" ", practice.Clefs)}");
            }
        }
    }
}

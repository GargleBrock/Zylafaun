using System;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A measurement, not a rule: what names the MIDI files of the symphony corpus give
    /// their tracks, the name the import makes of them, and the instrument the clef choice
    /// (D552) recognises in that name. Does nothing unless MIDI_NAMES_PROBE names a folder
    /// of .mid files (searched with its sub-folders).
    /// </summary>
    public class MidiTrackNamesProbe
    {
        private readonly ITestOutputHelper _out;
        public MidiTrackNamesProbe(ITestOutputHelper output) => _out = output;

        [Fact]
        public void Lists_the_names_the_files_give()
        {
            string? folder = Environment.GetEnvironmentVariable("MIDI_NAMES_PROBE");
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            int voices = 0, named = 0, withInstrument = 0, withProgram = 0, recognised = 0;
            foreach (var path in Directory.GetFiles(folder, "*.mid", SearchOption.AllDirectories).OrderBy(p => p))
            {
                if (path.Contains("_how-these-were-made")) continue;
                var result = MidiFileImporter.Import(path);
                _out.WriteLine($"== {Path.GetRelativePath(folder, path)}");
                foreach (var v in result.Voices)
                {
                    var md = result.Composition.GetChannelMetadata(v.ChannelIndex);
                    var practice = ClefPractice.For(md?.Instrument?.Name, v.Name);
                    bool known = !ReferenceEquals(practice, ClefPractice.Unknown);
                    voices++;
                    if (v.FileNamesTheStaff) named++;
                    if (!string.IsNullOrWhiteSpace(v.InstrumentName)) withInstrument++;
                    if (v.Program != null) withProgram++;
                    if (known) recognised++;
                    _out.WriteLine($"   track '{v.TrackName}' | instrument '{v.InstrumentName}' | sound '{v.ProgramName}' | named '{v.Name}' | clef practice {(known ? practice.Family : "not known")}");
                }
            }
            _out.WriteLine($"TOTAL voices {voices}: named by the file {named}, with an instrument name {withInstrument}, with a sound number {withProgram}, instrument recognised {recognised}");
        }
    }
}

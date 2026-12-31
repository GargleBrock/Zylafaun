using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests;

/// <summary>Measures SynfulOrchestra's vibrato as its state's records are written, and with the mod wheel. Runs only when SYNFUL_VIBRATO is set.</summary>
public sealed class SynfulVibratoProbe(Xunit.Abstractions.ITestOutputHelper report)
{
    [Fact]
    public void Measure()
    {
        if (Environment.GetEnvironmentVariable("SYNFUL_VIBRATO") is not { Length: > 0 }) return;
        var plugin = PluginInstrumentOutput.Instance;
        TestApplication.RunOnApplicationThread(() =>
        {
            plugin.Want(new SynfulOrchestraInstaller().FindPlugin());
            Assert.True(plugin.EnsureLoaded(), plugin.LoadError);
            var instruments = new (SynfulInstrument Of, int Pitch)[]
            {
                (new("Violin", 40), 76),
                (new("Violins", 0, 128), 64), (new("Violins", 0, 128), 69), (new("Violins", 0, 128), 72), (new("Violins", 0, 128), 76), (new("Violins", 0, 128), 81),
                (new("Second violins", 1, 128), 64), (new("Second violins", 1, 128), 69), (new("Second violins", 1, 128), 72), (new("Second violins", 1, 128), 76), (new("Second violins", 1, 128), 81), (new("Second violins", 1, 128), 84), (new("Second violins", 1, 128), 88),
                (new("Violas", 2, 128), 57), (new("Violas", 2, 128), 64), (new("Cellos", 3, 128), 45), (new("Cellos", 3, 128), 52), (new("Oboe", 68), 76), (new("Flute", 73), 76), (new("Bassoon", 70), 52),
            };
            foreach (var (of, pitch) in instruments)
            {
                var line = new StringBuilder($"{of.Name,-16}{pitch,3}  ");
                foreach (string how in new[] { "with", "without", "with", "without" })
                {
                    Assert.True(plugin.GiveSynfulOrchestra(new Dictionary<int, SynfulInstrument> { [0] = of }, lookAhead: false, anew: true, vibrato: how == "with"));
                    var sound = Sound(plugin, pitch);
                    line.Append(string.Create(CultureInfo.InvariantCulture, $"{how}: {Movement(sound, pitch, false),5:0.0} ({Movement(sound, pitch, true),4:0.0})   "));
                }
                report.WriteLine(line.ToString());
            }
            plugin.Want(null);
        });
    }

    /// <summary>SYNFUL_NAMES a folder: the instrument each staff of its MIDI files is given, staff by staff.</summary>
    [Fact]
    public void Names()
    {
        if (Environment.GetEnvironmentVariable("SYNFUL_NAMES") is not { Length: > 0 } folder) return;
        var seen = new SortedDictionary<string, int>();
        foreach (string file in System.IO.Directory.GetFiles(folder, "*.mid", System.IO.SearchOption.AllDirectories))
        {
            var piece = Zylafaun.Services.Midi.MidiFileImporter.Import(file).Composition;
            var staves = Zylafaun.Services.Midi.StaffMidiNumbers.SoundingChannels(piece);
            var (given, channelOf) = SynfulOrchestraPlayback.ChannelsOf(piece, Array.Empty<(int, int)>());
            foreach (var (staff, channel) in staves)
            {
                string line = $"{piece.GetChannelMetadata(staff)!.Name} -> "
                    + (!channelOf.TryGetValue(channel, out int plays) ? "silent" : given[plays].Name + (channelOf.Values.Count(c => c == plays) > 1 ? ", shared" : ""));
                seen[line] = seen.GetValueOrDefault(line) + 1;
            }
        }
        foreach (var (line, times) in seen) report.WriteLine($"{times,3} {line}");
    }

    private static double[] Sound(PluginInstrumentOutput plugin, int pitch)
    {
        const int Frames = PluginInstrumentOutput.BlockFrames;
        var heard = new List<double>();
        plugin.NoteOn(0, pitch, 90);
        for (int block = 0; block < 3 * PluginInstrumentOutput.SampleRate / Frames; block++)
        {
            var left = new float[Frames];
            var right = new float[Frames];
            ((IAddedMixSource)plugin).AddInto(left, right, Frames);
            heard.AddRange(left.Select(s => (double)s));
        }
        plugin.NoteOff(0, pitch);
        return heard.ToArray();
    }

    /// <summary>How far the note's pitch moves about its middle, in cents (the standard deviation), from one second in to two and a half: read
    /// from the turning of the fundamental's phase, over windows of whole periods. At vibrato's speed: only what turns 4 to 8 times a second.</summary>
    private static double Movement(double[] sound, int pitch, bool atVibratosSpeed)
    {
        double rate = PluginInstrumentOutput.SampleRate, hz = 440 * Math.Pow(2, (pitch - 69) / 12.0);
        int window = (int)Math.Round(rate / hz * Math.Round(hz * 0.03)), hop = (int)(rate / 100);
        var phases = new List<double>();
        for (int at = (int)rate; at + window < 2.5 * rate; at += hop)
        {
            double re = 0, im = 0;
            for (int i = 0; i < window; i++)
            {
                double angle = 2 * Math.PI * hz * (at + i) / rate, weight = 0.5 - (0.5 * Math.Cos(2 * Math.PI * i / window));
                re += sound[at + i] * weight * Math.Cos(angle);
                im -= sound[at + i] * weight * Math.Sin(angle);
            }
            phases.Add(Math.Atan2(im, re));
        }
        var cents = new List<double>();
        for (int i = 1; i < phases.Count; i++)
        {
            double turn = Math.IEEERemainder(phases[i] - phases[i - 1], 2 * Math.PI);
            cents.Add(1200 * Math.Log2(1 + (turn / (2 * Math.PI) * 100 / hz)));
        }
        double mean = cents.Average();
        if (atVibratosSpeed)
        {
            double power = 0;
            for (int k = 1; k < cents.Count / 2; k++)
            {
                if (k * 100.0 / cents.Count is < 4 or > 8) continue;
                double re = 0, im = 0;
                for (int i = 0; i < cents.Count; i++) { re += (cents[i] - mean) * Math.Cos(2 * Math.PI * k * i / cents.Count); im += (cents[i] - mean) * Math.Sin(2 * Math.PI * k * i / cents.Count); }
                power += 2 * ((re * re) + (im * im)) / ((double)cents.Count * cents.Count);
            }
            return Math.Sqrt(power);
        }
        return Math.Sqrt(cents.Average(c => (c - mean) * (c - mean)));
    }
}

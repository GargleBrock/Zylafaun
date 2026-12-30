using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Xunit;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Plays a plugin of this computer through the plugin playback output (ruling D611) and
    /// measures what comes out. It runs only when the environment variable
    /// PLUGIN_OUTPUT_PROBE holds the full path of a VST3 instrument plugin, so the suite
    /// loads no plugin and names none. PLUGIN_OUTPUT_PROBE_OUT, when set, is a text file the
    /// measurements are written to.
    ///
    /// <para>What it asserts holds for any instrument that sounds when it starts: a note
    /// gives sound, and the sound ends after the note. What it only reports depends on the
    /// instrument: the level of a note on each of four MIDI channels at three mod wheel
    /// positions and two Expression values.</para>
    /// </summary>
    public sealed class PluginOutputProbe
    {
        private const int Block = PluginInstrumentOutput.BlockFrames;

        [Fact]
        public void APluginOfThisComputerSoundsThroughTheOutput()
        {
            if (Environment.GetEnvironmentVariable("PLUGIN_OUTPUT_PROBE") is not { Length: > 0 } path) return;

            var lines = new List<string>();
            Exception? failure = null;
            // A plugin expects its host to load it on a thread of the kind a window has.
            var thread = new Thread(() =>
            {
                try { Run(path, lines); }
                catch (Exception ex) { failure = ex; }
                finally { PluginInstrumentOutput.Instance.Want(null); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (Environment.GetEnvironmentVariable("PLUGIN_OUTPUT_PROBE_OUT") is { Length: > 0 } report)
                File.WriteAllLines(report, lines);
            if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        /// <summary>
        /// A listening piece made by hand plays through the plugin alone: its file opens and
        /// holds Plugin on, the other two outputs off. It runs only when the environment
        /// variable PLUGIN_OUTPUT_PROBE_PIECE holds the full path of the piece.
        /// </summary>
        [Fact]
        public void AListeningPieceOpensWithThePluginOnAndTheOtherOutputsOff()
        {
            if (Environment.GetEnvironmentVariable("PLUGIN_OUTPUT_PROBE_PIECE") is not { Length: > 0 } piece) return;

            var composition = Zylafaun.Services.Serialization.CompositionFileService.Load(piece).Composition;

            Assert.Equal(
                new PlaybackOutputs(Soundfont: false, MidiOut: false, Plugin: true),
                new PlaybackOutputs(composition.SoundfontOutputEnabled, composition.MidiOutputEnabled, composition.PluginOutputEnabled));
        }

        private static void Run(string path, List<string> lines)
        {
            var output = PluginInstrumentOutput.Instance;
            output.Want(path);
            Assert.True(output.EnsureLoaded(), $"not loaded: {output.LoadError}");
            lines.Add($"loaded: {output.LoadedName}");

            // Time for an instrument that reads its sounds from disk after it starts.
            Render(output, 5.0, realTime: true);
            double before = Render(output, 0.5);
            lines.Add($"before any note: {Decibels(before)}");

            foreach (int channel in new[] { 0, 1, 2, 3 })
            {
                foreach (int wheel in new[] { 13, 51, 127 })
                {
                    output.ModWheel(channel, wheel);
                    Render(output, 0.3);
                    lines.Add($"MIDI channel {channel + 1}, mod wheel {wheel}: {Decibels(NoteLevel(output, channel))}");
                }
            }

            output.ModWheel(1, 51);
            foreach (int expression in new[] { 127, 32 })
            {
                output.Expression(1, expression);
                Render(output, 0.3);
                lines.Add($"MIDI channel 2, Expression {expression}: {Decibels(NoteLevel(output, 1))}");
            }

            output.Expression(0, 127);
            output.ModWheel(0, 127);
            Render(output, 0.3);
            output.NoteOn(0, 62, 100);
            double sounding = Render(output, 2.0);
            output.NoteOff(0, 62);
            Render(output, 6.0);
            double after = Render(output, 1.0);
            lines.Add($"a note on MIDI channel 1: {Decibels(sounding)}; from 6 s after its end: {Decibels(after)}");

            // A staff numbered 17 or more has no channel of the plugin, and gives no sound.
            output.NoteOn(16, 62, 100);
            double seventeenth = Render(output, 1.0);
            output.NoteOff(16, 62);
            lines.Add($"a note for MIDI number 17: {Decibels(seventeenth)}");

            // The live path, with no note sounding: a soundfont player's running sound output
            // reads the plugin, 44,100 frames a second.
            long readLive = -1;
            if (FindSoundfont() is { } soundfont)
            {
                LoadTheSoundfontEngineOfTheProgramsOwnBuild();
                using var player = new Zylafaun.Services.SoundfontPlayer();
                if (player.Initialize(soundfont))
                {
                    long readBefore = output.FramesRead;
                    Assert.True(output.SoundThrough(player), "the plugin was not given to the player");
                    Thread.Sleep(1000);
                    readLive = output.FramesRead - readBefore;
                    player.AddedSource = null;
                    lines.Add($"through a running sound output, in one second: {readLive} frames read");
                }
                else lines.Add("through a running sound output: not tried, the soundfont engine did not start");
            }
            else lines.Add("through a running sound output: not tried, no soundfont found");

            output.Unload();
            Assert.False(output.IsLoaded);
            lines.Add("closed");

            if (readLive >= 0)
                Assert.InRange(readLive, PluginInstrumentOutput.SampleRate / 2, PluginInstrumentOutput.SampleRate * 2);

            Assert.True(sounding > 1e-4, $"the note gave no sound ({Decibels(sounding)})");
            Assert.True(after < sounding / 4, $"the sound did not end with the note ({Decibels(after)} after {Decibels(sounding)})");
            Assert.True(seventeenth < sounding / 4, $"a note for MIDI number 17 sounded ({Decibels(seventeenth)})");
        }

        // The test folder has no copy of the soundfont engine's own library; the program's
        // build beside it has. Loaded from there by its full path, it is found by name after.
        private static void LoadTheSoundfontEngineOfTheProgramsOwnBuild()
        {
            for (var at = new DirectoryInfo(AppContext.BaseDirectory); at != null; at = at.Parent)
            {
                if (!File.Exists(Path.Combine(at.FullName, "Zylafaun.csproj"))) continue;
                string build = Path.Combine(at.FullName, "bin", "Debug", "net10.0-windows");
                foreach (string library in new[] { Path.Combine("lib", "FluidSynth", "libfluidsynth-3.dll"), "fluidsynth.dll" })
                {
                    string path = Path.Combine(build, library);
                    if (File.Exists(path)) System.Runtime.InteropServices.NativeLibrary.TryLoad(path, out _);
                }
                return;
            }
        }

        private static string? FindSoundfont()
        {
            for (var at = new DirectoryInfo(AppContext.BaseDirectory); at != null; at = at.Parent)
            {
                string folder = Path.Combine(at.FullName, "SoundFonts");
                if (!Directory.Exists(folder)) continue;
                foreach (string found in Directory.EnumerateFiles(folder, "*.sf2")) return found;
            }
            return null;
        }

        private static double NoteLevel(PluginInstrumentOutput output, int channel)
        {
            output.NoteOn(channel, 60, 90);
            double level = Render(output, 2.5);
            output.NoteOff(channel, 60);
            Render(output, 1.5);
            return level;
        }

        // Reads the output as the mixer does and returns the level of what was read.
        private static double Render(PluginInstrumentOutput output, double seconds, bool realTime = false)
        {
            var left = new float[Block];
            var right = new float[Block];
            double sum = 0;
            long count = 0;
            int blocks = (int)(seconds * PluginInstrumentOutput.SampleRate / Block);
            for (int b = 0; b < blocks; b++)
            {
                Array.Clear(left);
                Array.Clear(right);
                ((IAddedMixSource)output).AddInto(left, right, Block);
                for (int i = 0; i < Block; i++)
                {
                    sum += left[i] * (double)left[i] + right[i] * (double)right[i];
                    count += 2;
                }
                if (realTime) Thread.Sleep(10);
            }
            return count == 0 ? 0 : Math.Sqrt(sum / count);
        }

        private static string Decibels(double level)
            => level < 1e-9 ? "silent" : $"{20 * Math.Log10(level):0.0} dB";
    }
}

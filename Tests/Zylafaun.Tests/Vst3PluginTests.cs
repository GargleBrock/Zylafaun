using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests;

/// <summary>
/// The VST3 half of the plug-in host (ruling D610), through the same functions the CLAP half
/// is reached by. The tests that make sound need SynfulOrchestra, which each user installs
/// (D609); on a machine without it they pass without checking anything, as the Surge XT tests do.
/// </summary>
public sealed class Vst3PluginTests : IDisposable
{
    private const int Rate = 48000;
    private readonly string _wav = Path.Combine(Path.GetTempPath(), $"zylafaun-vst3-test-{Guid.NewGuid():N}.wav");
    private readonly string? _synful = new SynfulOrchestraInstaller().FindPlugin();

    public void Dispose() => File.Delete(_wav);

    [Theory]
    [InlineData(60)]
    [InlineData(67)]
    [InlineData(79)]
    public void SynfulOrchestra_sounds_a_note_at_its_written_pitch_and_time(int pitch)
    {
        if (_synful == null) return;
        ClapPluginRenderer.RenderToWav(_synful, new[] { new ClapRenderNote(0.5, 1.5, pitch, 0, 0.7) }, Rate, _wav);
        double[] sound = LeftChannel();

        int first = Array.FindIndex(sound, sample => Math.Abs(sample) > 0.001);
        Assert.InRange(first / (double)Rate, 0.49, 0.65);

        int from = (int)(1.0 * Rate), length = Rate / 2;
        var levels = Enumerable.Range(pitch - 2, 5).ToDictionary(p => p, p => LevelAt(sound, from, length, p));
        Assert.Equal(pitch, levels.MaxBy(level => level.Value).Key);
    }

    [Fact]
    public void SynfulOrchestra_is_silent_when_no_note_is_sent()
    {
        if (_synful == null) return;
        Assert.True(ClapPluginRenderer.RenderToWav(_synful, Array.Empty<ClapRenderNote>(), Rate, _wav) < 0.0001f);
    }

    /// <summary>It is loaded, played and let go again and again in one run of the program.</summary>
    [Fact]
    public void SynfulOrchestra_can_be_loaded_more_than_once()
    {
        if (_synful == null) return;
        var note = new[] { new ClapRenderNote(0.1, 0.5, 67, 0, 0.7) };
        for (int time = 0; time < 3; time++)
            Assert.True(ClapPluginRenderer.RenderToWav(_synful, note, Rate, _wav) > 0.001f);
    }

    [Fact]
    public void A_VST3_file_that_is_no_plugin_is_refused_with_an_error()
    {
        string file = Path.ChangeExtension(_wav, ".vst3");
        File.WriteAllText(file, "not a plug-in");
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
                ClapPluginRenderer.RenderToWav(file, Array.Empty<ClapRenderNote>(), Rate, _wav));
        }
        finally { File.Delete(file); }
    }

    /// <summary>The left channel of the 32-bit stereo file just written.</summary>
    private double[] LeftChannel()
    {
        byte[] bytes = File.ReadAllBytes(_wav);
        const int Head = 44, Frame = 8; // two samples of four bytes
        return Enumerable.Range(0, (bytes.Length - Head) / Frame)
            .Select(frame => (double)BitConverter.ToSingle(bytes, Head + frame * Frame)).ToArray();
    }

    /// <summary>How much of a pitch and of its octave the sound holds, vibrato allowed for.</summary>
    private static double LevelAt(double[] sound, int from, int length, int pitch)
    {
        double sum = 0;
        for (int partial = 1; partial <= 2; partial++)
        {
            double best = 0;
            for (double bend = -0.006; bend <= 0.006; bend += 0.003)
            {
                double step = 2 * Math.PI * 440 * Math.Pow(2, (pitch - 69) / 12.0) * partial * (1 + bend) / Rate;
                double re = 0, im = 0;
                for (int i = 0; i < length; i++)
                {
                    double sample = sound[from + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / length));
                    re += sample * Math.Cos(step * i);
                    im += sample * Math.Sin(step * i);
                }
                best = Math.Max(best, re * re + im * im);
            }
            sum += best;
        }
        return sum;
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using Xunit;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests
{
    /// <summary>
    /// ISS-077 numeric verification (the D238 first slice). These tests need two
    /// machine-local things: ZyClapHost.dll beside the test binary and the Surge XT
    /// CLAP plugin installed at its standard path. When either is missing the tests
    /// pass vacuously (early return) rather than failing a machine that simply
    /// lacks the plugin — the render path is exercised on the machines that have it.
    /// </summary>
    public class ClapPluginRendererTests
    {
        private const string SurgePath =
            @"C:\Program Files\Common Files\CLAP\Surge Synth Team\Surge XT.clap";

        private static bool Runnable =>
            File.Exists(SurgePath) &&
            File.Exists(Path.Combine(AppContext.BaseDirectory, "ZyClapHost.dll"));

        private static string TempWav() =>
            Path.Combine(Path.GetTempPath(), $"zylafaun-clap-test-{Guid.NewGuid():N}.wav");

        [Fact]
        public void RenderingNotesProducesNonSilentWav()
        {
            if (!Runnable) return;
            string path = TempWav();
            try
            {
                float peak = ClapPluginRenderer.RenderToWav(
                    SurgePath,
                    new[]
                    {
                        new ClapRenderNote(0.25, 1.0, 60, 0, 0.8),
                        new ClapRenderNote(0.75, 1.0, 64, 0, 0.8),
                    },
                    48000, path);

                Assert.True(File.Exists(path), "no WAV file was written");
                Assert.True(new FileInfo(path).Length > 44, "WAV holds no sample data");
                Assert.True(peak > 0.001f, $"rendered audio is silent (peak {peak})");
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void RenderingNoNotesProducesSilence()
        {
            if (!Runnable) return;
            string path = TempWav();
            try
            {
                float peak = ClapPluginRenderer.RenderToWav(
                    SurgePath, Array.Empty<ClapRenderNote>(), 48000, path, tailSeconds: 0.5);
                Assert.True(peak < 0.0001f, $"silence in, but audio out (peak {peak})");
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void SameInputRendersIdenticallyTwice()
        {
            if (!Runnable) return;
            string pathA = TempWav();
            string pathB = TempWav();
            try
            {
                var notes = new[] { new ClapRenderNote(0.1, 0.8, 67, 0, 0.7) };
                ClapPluginRenderer.RenderToWav(SurgePath, notes, 48000, pathA);
                ClapPluginRenderer.RenderToWav(SurgePath, notes, 48000, pathB);

                // Byte identity is not guaranteed for a synth with free-running
                // internals (oscillator drift, analog modeling noise), so compare
                // energy: the two renders must be the same length and within 5 %
                // total RMS of each other.
                float[] a = ReadWavSamples(pathA);
                float[] b = ReadWavSamples(pathB);
                Assert.Equal(a.Length, b.Length);
                double rmsA = Rms(a), rmsB = Rms(b);
                Assert.True(rmsA > 0, "first render is silent");
                Assert.True(Math.Abs(rmsA - rmsB) / rmsA < 0.05,
                    $"same input, differing energy: {rmsA:F6} vs {rmsB:F6}");
            }
            finally { File.Delete(pathA); File.Delete(pathB); }
        }

        // A Surge factory patch measured 2026-08-25 to route per-note pressure to
        // something audible: a 0->1 pressure ramp on one 2 s note changed its RMS
        // by 40.7% against a flat-pressure render. The startup patch routes
        // pressure to nothing, so the audibility assertion needs this file.
        private const string PressurePatch =
            @"C:\ProgramData\Surge XT\patches_factory\MPE\The Elephant Told You.fxp";

        [Fact]
        public void PressureRampRenderCompletesOnTheStartupPatch()
        {
            if (!Runnable) return;
            string flat = TempWav();
            string ramp = TempWav();
            try
            {
                // The startup patch routes pressure to nothing, so the binding
                // assertion is only that the pressure event path completes.
                var still = new[]
                {
                    new ClapRenderNote(0.1, 2.0, 60, 0, 0.8,
                        new List<(double, double)> { (0.0, 0.0), (2.0, 0.0) }),
                };
                var ramped = new[]
                {
                    new ClapRenderNote(0.1, 2.0, 60, 0, 0.8,
                        new List<(double, double)> { (0.0, 0.0), (2.0, 1.0) }),
                };
                float peakStill = ClapPluginRenderer.RenderToWav(SurgePath, still, 48000, flat);
                float peakRamp = ClapPluginRenderer.RenderToWav(SurgePath, ramped, 48000, ramp);
                Assert.True(peakStill > 0.001f, "flat-pressure render is silent");
                Assert.True(peakRamp > 0.001f, "ramped-pressure render is silent");
            }
            finally { File.Delete(flat); File.Delete(ramp); }
        }

        [Fact]
        public void PressureRampIsAudibleWithAPressureRoutedPreset()
        {
            if (!Runnable || !File.Exists(PressurePatch)) return;
            string flat = TempWav();
            string ramp = TempWav();
            try
            {
                var still = new[]
                {
                    new ClapRenderNote(0.1, 2.0, 60, 0, 0.8,
                        new List<(double, double)> { (0.0, 0.0), (2.0, 0.0) }),
                };
                var ramped = new[]
                {
                    new ClapRenderNote(0.1, 2.0, 60, 0, 0.8,
                        new List<(double, double)> { (0.0, 0.0), (2.0, 1.0) }),
                };
                ClapPluginRenderer.RenderToWav(SurgePath, still, 48000, flat,
                                               presetPath: PressurePatch);
                ClapPluginRenderer.RenderToWav(SurgePath, ramped, 48000, ramp,
                                               presetPath: PressurePatch);

                double rmsStill = Rms(ReadWavSamples(flat));
                double rmsRamp = Rms(ReadWavSamples(ramp));
                Assert.True(rmsStill > 0, "flat-pressure render is silent");
                // Measured 40.7% on 2026-08-25; 5% is the floor that still proves
                // pressure reaches the sound while tolerating patch-library drift.
                Assert.True(Math.Abs(rmsRamp - rmsStill) / rmsStill > 0.05,
                    $"pressure ramp made no audible difference: {rmsStill:F6} vs {rmsRamp:F6}");
            }
            finally { File.Delete(flat); File.Delete(ramp); }
        }

        [Fact]
        public void LoadingAPresetChangesTheRenderedSound()
        {
            if (!Runnable || !File.Exists(PressurePatch)) return;
            string defaultWav = TempWav();
            string presetWav = TempWav();
            try
            {
                var notes = new[] { new ClapRenderNote(0.1, 1.0, 60, 0, 0.8) };
                ClapPluginRenderer.RenderToWav(SurgePath, notes, 48000, defaultWav);
                ClapPluginRenderer.RenderToWav(SurgePath, notes, 48000, presetWav,
                                               presetPath: PressurePatch);

                double rmsDefault = Rms(ReadWavSamples(defaultWav));
                double rmsPreset = Rms(ReadWavSamples(presetWav));
                Assert.True(rmsPreset > 0, "preset render is silent");
                Assert.True(Math.Abs(rmsPreset - rmsDefault) / rmsDefault > 0.01,
                    $"preset render is indistinguishable from the startup patch: " +
                    $"{rmsDefault:F6} vs {rmsPreset:F6}");
            }
            finally { File.Delete(defaultWav); File.Delete(presetWav); }
        }

        private static float[] ReadWavSamples(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            const int headerBytes = 44; // RIFF + fmt(16) + data header, as written
            var samples = new float[(bytes.Length - headerBytes) / sizeof(float)];
            Buffer.BlockCopy(bytes, headerBytes, samples, 0, samples.Length * sizeof(float));
            return samples;
        }

        private static double Rms(float[] samples)
        {
            double sum = 0;
            foreach (float sample in samples) sum += (double)sample * sample;
            return Math.Sqrt(sum / samples.Length);
        }
    }
}

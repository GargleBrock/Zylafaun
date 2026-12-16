using System;
using System.IO;
using System.Linq;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Zylafaun.Services.Playback.Convolution
{
    /// <summary>
    /// A stereo impulse response held as two float channels at the engine sample
    /// rate (44.1 kHz). The <i>base</i> IR is resolved once (a WAV from an
    /// <c>ImpulseResponses</c> folder if present, otherwise a synthetic stone-room
    /// response); the perceptual Size/Damping axes then derive a <i>processed</i>
    /// IR from it on demand — see <see cref="Process"/>.
    /// </summary>
    internal sealed class ImpulseResponse
    {
        public const int SampleRate = 44100;

        public float[] Left { get; }
        public float[] Right { get; }
        public string Source { get; }

        private ImpulseResponse(float[] left, float[] right, string source)
        {
            Left = left;
            Right = right;
            Source = source;
        }

        /// <summary>
        /// Resolve the base impulse response: the first <c>*.wav</c> found in an
        /// <c>ImpulseResponses</c> folder (resolved like the SoundFonts folders),
        /// or a synthetic cathedral-ish response if none is present. Never throws —
        /// a bad WAV falls back to the synthetic IR.
        /// </summary>
        public static ImpulseResponse ResolveBase()
        {
            foreach (var dir in CandidateDirectories())
            {
                string? wav = null;
                try
                {
                    if (Directory.Exists(dir))
                        wav = Directory.EnumerateFiles(dir, "*.wav", SearchOption.TopDirectoryOnly)
                            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                            .FirstOrDefault();
                }
                catch { /* unreadable dir — keep looking */ }

                if (string.IsNullOrEmpty(wav))
                    continue;

                var loaded = TryLoadWav(wav);
                if (loaded != null)
                    return loaded;
            }

            return Synthetic();
        }

        /// <summary>The literal selection value meaning "use the built-in synthetic room".</summary>
        public const string SyntheticSelector = "synthetic";

        /// <summary>
        /// Load the impulse response named by a selection value: a WAV path, the
        /// <see cref="SyntheticSelector"/> literal, or null/empty to auto-pick the
        /// first available IR (<see cref="ResolveBase"/>). Never throws — anything
        /// that can't be loaded falls back to the synthetic room.
        /// </summary>
        public static ImpulseResponse Load(string? selection)
        {
            if (string.IsNullOrWhiteSpace(selection))
                return ResolveBase();
            if (selection.Equals(SyntheticSelector, StringComparison.OrdinalIgnoreCase))
                return Synthetic();
            if (File.Exists(selection))
            {
                var loaded = TryLoadWav(selection);
                if (loaded != null)
                    return loaded;
            }
            return ResolveBase();
        }

        /// <summary>
        /// All impulse-response WAVs discoverable in the ImpulseResponses folder(s),
        /// de-duplicated by full path and sorted by display name. Used to populate
        /// the room picker in the audio settings dialog.
        /// </summary>
        public static System.Collections.Generic.IReadOnlyList<(string Name, string Path)> ListAvailable()
        {
            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var items = new System.Collections.Generic.List<(string Name, string Path)>();
            foreach (var dir in CandidateDirectories())
            {
                try
                {
                    if (!Directory.Exists(dir))
                        continue;
                    foreach (var file in Directory.EnumerateFiles(dir, "*.wav", SearchOption.TopDirectoryOnly))
                    {
                        var full = Path.GetFullPath(file);
                        if (seen.Add(full))
                            items.Add((Path.GetFileNameWithoutExtension(file), full));
                    }
                }
                catch { /* unreadable dir — skip */ }
            }
            items.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return items;
        }

        private static System.Collections.Generic.IEnumerable<string> CandidateDirectories()
        {
            var baseDir = AppContext.BaseDirectory;
            yield return Path.Combine(baseDir, "ImpulseResponses");

            var cursor = new DirectoryInfo(baseDir);
            for (int i = 0; i < 6 && cursor != null; i++)
            {
                yield return Path.Combine(cursor.FullName, "ImpulseResponses");
                cursor = cursor.Parent;
            }

            yield return Path.Combine(Environment.CurrentDirectory, "ImpulseResponses");
        }

        private static ImpulseResponse? TryLoadWav(string path)
        {
            try
            {
                // NAudio's AudioFileReader is annotated windows7.0-only; this is a
                // Windows-only WPF app (net10.0-windows), so the platform check is moot.
#pragma warning disable CA1416
                using var reader = new AudioFileReader(path);
                ISampleProvider samples = reader;

                if (reader.WaveFormat.SampleRate != SampleRate)
                    samples = new WdlResamplingSampleProvider(samples, SampleRate);

                int ch = samples.WaveFormat.Channels;
                if (ch < 1) return null;

                var interleaved = ReadAll(samples);
                int frames = interleaved.Length / ch;
                if (frames == 0) return null;

                var left = new float[frames];
                var right = new float[frames];
                for (int i = 0; i < frames; i++)
                {
                    left[i] = interleaved[i * ch];
                    right[i] = ch > 1 ? interleaved[i * ch + 1] : interleaved[i * ch];
                }

                return new ImpulseResponse(left, right, Path.GetFileName(path));
#pragma warning restore CA1416
            }
            catch
            {
                return null;
            }
        }

        private static float[] ReadAll(ISampleProvider provider)
        {
            // Cap at ~20 s so an accidental huge file can't stall the audio path,
            // while still admitting long real-space tails (e.g. Hamilton Mausoleum ~15 s).
            int max = SampleRate * provider.WaveFormat.Channels * 20;
            var buffer = new float[SampleRate * provider.WaveFormat.Channels]; // 1 s chunks
            var acc = new System.Collections.Generic.List<float>(SampleRate);
            int read;
            while ((read = provider.Read(buffer)) > 0)
            {
                for (int i = 0; i < read; i++)
                    acc.Add(buffer[i]);
                if (acc.Count >= max)
                    break;
            }
            return acc.ToArray();
        }

        /// <summary>
        /// A synthetic "stone church" impulse response: a few early reflections
        /// followed by an exponentially-decaying, slightly-decorrelated noise tail.
        /// Generated with a fixed seed so the dry default is reproducible.
        /// </summary>
        public static ImpulseResponse Synthetic()
        {
            int length = (int)(SampleRate * 3.2); // generous tail; Size truncates it later
            var left = new float[length];
            var right = new float[length];

            // Independent (decorrelated) noise per channel for a wide tail; the
            // provider's Width control later collapses this toward mono as needed.
            var rngL = new Random(0x5EED);
            var rngR = new Random(0x1CE9);

            double t60 = 2.4 * SampleRate;                  // ~2.4 s decay
            double k = Math.Log(1000.0) / t60;              // -60 dB time constant
            for (int n = 0; n < length; n++)
            {
                float env = (float)Math.Exp(-k * n);
                left[n] = (float)(rngL.NextDouble() * 2.0 - 1.0) * env;
                right[n] = (float)(rngR.NextDouble() * 2.0 - 1.0) * env;
            }

            // Early reflections (ms, gain) — gives the tail a sense of a real room
            // ahead of the diffuse part. Slightly different per channel.
            (double ms, float gain)[] tapsL = { (0, 1.0f), (11, 0.5f), (19, 0.38f), (29, 0.28f), (41, 0.2f) };
            (double ms, float gain)[] tapsR = { (1, 1.0f), (13, 0.48f), (23, 0.36f), (31, 0.26f), (43, 0.19f) };
            AddTaps(left, tapsL);
            AddTaps(right, tapsR);

            return new ImpulseResponse(left, right, "synthetic stone-room");
        }

        private static void AddTaps(float[] ir, (double ms, float gain)[] taps)
        {
            foreach (var (ms, gain) in taps)
            {
                int idx = (int)(ms * 0.001 * SampleRate);
                if (idx >= 0 && idx < ir.Length)
                    ir[idx] += gain;
            }
        }

        /// <summary>
        /// Derive a processed stereo IR from this base one for the given perceptual
        /// axes: <paramref name="size"/> (0..1) sets tail length, <paramref name="damping"/>
        /// (0..1) darkens the tail with a progressive one-pole low-pass. The result
        /// is energy-normalised so wet level is comparable across settings.
        /// Returns interleaved-free parallel channels via out params.
        /// </summary>
        public void Process(double size, double damping, out float[] left, out float[] right)
        {
            size = Math.Clamp(size, 0.0, 1.0);
            damping = Math.Clamp(damping, 0.0, 1.0);

            int baseLen = Math.Max(Left.Length, Right.Length);
            int target = Math.Max(2048, (int)(baseLen * (0.25 + 0.75 * size)));
            target = Math.Min(target, baseLen);

            left = ProcessChannel(Left, target, damping);
            right = ProcessChannel(Right, target, damping);

            // 2026-12-03 (his "Try 2." in the counterpoint thread, after his report "with
            // reverb on the volume level is raised by more than 6dB ... distortion in the reverb
            // audio line"): scaled by ENERGY, as this method's summary always said. Until
            // today the response was scaled so that its largest single sample was 0.5; a held
            // tone adds up over the whole tail, so at size 1 it came out 16.5 times as strong
            // (+24.3 dB, measured by ReverbLineProbe) and the output passed full scale.
            NormalizeEnergy(left, right);
        }

        /// <summary>
        /// Scales both channels by one factor so that the response's energy (the sum of its
        /// squared samples, the mean of the two channels) is 1. A held tone then comes out of
        /// the convolution as strong as it went in, taken over all pitches (a single pitch
        /// lies a few decibels above or below, as in any room). One factor for both channels
        /// keeps the balance between left and right.
        /// </summary>
        private static void NormalizeEnergy(float[] left, float[] right)
        {
            double sum = 0;
            for (int i = 0; i < left.Length; i++) sum += (double)left[i] * left[i];
            for (int i = 0; i < right.Length; i++) sum += (double)right[i] * right[i];
            double energy = sum / 2.0;
            if (energy <= 1e-18) return;
            float g = (float)(1.0 / Math.Sqrt(energy));
            for (int i = 0; i < left.Length; i++) left[i] *= g;
            for (int i = 0; i < right.Length; i++) right[i] *= g;
        }

        private static float[] ProcessChannel(float[] src, int target, double damping)
        {
            var dst = new float[target];
            int copy = Math.Min(target, src.Length);
            Array.Copy(src, dst, copy);

            // Fade the truncation tail so cutting the IR short doesn't click.
            int fade = Math.Min(2048, target / 8);
            for (int i = 0; i < fade; i++)
            {
                float g = 1f - (float)i / fade;
                dst[target - 1 - i] *= g;
            }

            if (damping > 0.0)
            {
                // One-pole low-pass; smaller a = darker. damping=1 -> heavy roll-off.
                float a = (float)(1.0 - 0.92 * damping);
                float y = 0f;
                for (int i = 0; i < dst.Length; i++)
                {
                    y += a * (dst[i] - y);
                    dst[i] = y;
                }
            }

            return dst;
        }

    }
}

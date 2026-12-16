using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using NAudio.Wave;
using Xunit;
using Zylafaun.Services;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The sound thread in Windows' "Pro Audio" class, and the fourth block of sound kept
    /// ready (D253 first amendment, 2026-12-12).
    /// </summary>
    public class ProAudioThreadWaveProviderTests
    {
        private sealed class CountingSource : IWaveProvider
        {
            public int Reads;
            public WaveFormat WaveFormat { get; } = new WaveFormat(44100, 16, 2);
            public int Read(Span<byte> buffer)
            {
                buffer.Fill((byte)(++Reads));
                return buffer.Length - 4;
            }
        }

        private static void OnNewThread(Action work)
        {
            Exception? failure = null;
            var thread = new Thread(() => { try { work(); } catch (Exception ex) { failure = ex; } });
            thread.Start();
            thread.Join();
            if (failure != null) throw new InvalidOperationException("The thread failed.", failure);
        }

        [Fact]
        public void EachThreadAskingForSoundIsRegisteredOnce()
        {
            var threads = new List<int>();
            var provider = new ProAudioThreadWaveProvider(new CountingSource(),
                () => { threads.Add(Environment.CurrentManagedThreadId); return true; }, _ => { });

            for (int t = 0; t < 2; t++)
                OnNewThread(() => { for (int i = 0; i < 5; i++) provider.Read(new byte[16]); });

            Assert.Equal(2, threads.Count);
        }

        [Fact]
        public void TheSoundPassesThroughUnchangedEvenWhenWindowsRefuses()
        {
            var source = new CountingSource();
            var outcomes = new List<bool>();
            var provider = new ProAudioThreadWaveProvider(source, () => false, outcomes.Add);
            var block = new byte[16];
            int read = 0;

            OnNewThread(() => read = provider.Read(block));

            Assert.Equal(12, read);
            Assert.All(block, b => Assert.Equal(1, b));
            Assert.Same(source.WaveFormat, provider.WaveFormat);
            Assert.Equal(new[] { false }, outcomes);
        }

        [Fact]
        public void AWindowsOwnThreadIsNeverRegistered()
        {
            int registered = 0;
            var provider = new ProAudioThreadWaveProvider(new CountingSource(), () => { registered++; return true; }, _ => { });

            OnNewThread(() => { _ = Dispatcher.CurrentDispatcher; provider.Read(new byte[16]); });

            Assert.Equal(0, registered);
        }

        [Fact]
        public void TheDelayAllowedForIsTheLengthOfAllTheBlocksKeptReady()
        {
            Assert.Equal(4, SoundfontPlayer.OutputBlockCount);
            Assert.Equal(80.0, SoundfontPlayer.OutputLatencyMs);
        }

        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

        /// <summary>
        /// Opens the computer's real sound output on silence and writes which thread asks for
        /// sound, its priority before and after, and whether Windows accepted it. Runs only
        /// with PRO_AUDIO_PROBE_OUT set to a file.
        /// </summary>
        [Fact]
        public void ProbeTheRealOutput()
        {
            string? outFile = Environment.GetEnvironmentVariable("PRO_AUDIO_PROBE_OUT");
            if (string.IsNullOrEmpty(outFile)) return;

            static int BasePriority(uint id)
            {
                using var process = Process.GetCurrentProcess();
                return process.Threads.Cast<ProcessThread>().First(t => t.Id == id).BasePriority;
            }

            var lines = new List<string> { $"opened from thread {GetCurrentThreadId()}" };
            bool accepted = false;
            int before = 0, after = 0;
            var provider = new ProAudioThreadWaveProvider(
                new SilenceProvider(WaveFormat.CreateIeeeFloatWaveFormat(44100, 2)),
                () =>
                {
                    uint id = GetCurrentThreadId();
                    before = BasePriority(id);
                    accepted = ProAudioThreadWaveProvider.RegisterCurrentThread();
                    after = BasePriority(id);
                    lock (lines) lines.Add($"thread {id}: accepted {accepted}, priority {before} -> {after}");
                    return accepted;
                },
                _ => { });

            using (var output = new WaveOut
            {
                BufferMilliseconds = SoundfontPlayer.OutputBlockMs,
                NumberOfBuffers = SoundfontPlayer.OutputBlockCount
            })
            {
                output.Init(provider);
                output.Play();
                Thread.Sleep(600);
                lock (lines) lines.Add($"state after 600 ms: {output.PlaybackState}");
                output.Stop();
            }
            File.WriteAllLines(outFile, lines);

            Assert.True(accepted);
            Assert.True(after > before);
        }
    }
}

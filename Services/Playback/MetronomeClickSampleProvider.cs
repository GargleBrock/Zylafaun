using System;
using System.Threading;
using NAudio.Wave;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// The metronome click (ruling D315): a short synthesized tick added to the audio
    /// AFTER the reverb, so it stays dry and sharp whatever room the music is in, and
    /// after the master level, so it does not fade when the music is turned down.
    ///
    /// <para>It is mixed into the same output stream the notes go through, which is the
    /// point: the click and the music reach the ear with the same delay, so playing in
    /// time with one is playing in time with the other.</para>
    ///
    /// <para><see cref="Click"/> may be called from any thread. A click asked for while
    /// one is still sounding replaces it.</para>
    /// </summary>
    public sealed class MetronomeClickSampleProvider : ISampleProvider
    {
        private const double PlainHz = 1000.0;
        private const double AccentHz = 1600.0;
        private const float PlainGain = 0.30f;
        private const float AccentGain = 0.45f;
        private const double LengthSeconds = 0.030;
        private const double DecayPerSecond = 160.0;   // falls to about 1% over the click's length

        private readonly ISampleProvider _source;
        private int _request;          // 0 none, 1 plain, 2 accented — written by Click, taken by Read
        private volatile float _level = 1f;

        /// <summary>The number of steps the click's loudness is set in: 0 is silent, <see cref="DefaultLevelStep"/> the level it was built at, <see cref="LevelSteps"/> twice that.</summary>
        public const int LevelSteps = 10;
        public const int DefaultLevelStep = 5;

        /// <summary>The loudness multiplier for a step of 0 to <see cref="LevelSteps"/>.</summary>
        public static float LevelOfStep(int step) =>
            Math.Clamp(step, 0, LevelSteps) / (float)DefaultLevelStep;

        /// <summary>How loud the click is, as a multiplier: 1 is the level it was built at, 0 silent.</summary>
        public float Level
        {
            get => _level;
            set => _level = Math.Clamp(value, 0f, 2f);
        }

        // The click now sounding. Touched only on the audio thread.
        private int _remaining;
        private int _position;
        private double _hz;
        private float _gain;

        public MetronomeClickSampleProvider(ISampleProvider source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
        }

        public WaveFormat WaveFormat => _source.WaveFormat;

        /// <summary>Sounds one click at the next audio block; accented for a measure's first beat.</summary>
        public void Click(bool accented) => Interlocked.Exchange(ref _request, accented ? 2 : 1);

        private long _lastReadTimestamp;

        /// <summary>
        /// When the output device last asked for a block of sound, as a
        /// <see cref="System.Diagnostics.Stopwatch"/> timestamp; 0 before the first
        /// request. A running output asks every 20 ms, so a stamp far in the past means
        /// the output has stopped asking: <see cref="SoundfontPlayer.Start"/> reads it to
        /// find an output Windows has cut off. Read from any thread.
        /// </summary>
        public long LastReadTimestamp => Volatile.Read(ref _lastReadTimestamp);

        public int Read(Span<float> buffer)
        {
            Volatile.Write(ref _lastReadTimestamp, System.Diagnostics.Stopwatch.GetTimestamp());

            // This is the last stage before the output device, so one call here is one
            // block of sound: its timing goes to the playback summary in the Inspector log.
            Diagnostics.AudioBlockTiming.BlockStarted();
            try
            {
                return ReadAndClick(buffer);
            }
            finally
            {
                Diagnostics.AudioBlockTiming.BlockEnded();
            }
        }

        private int ReadAndClick(Span<float> buffer)
        {
            int read = _source.Read(buffer);

            int request = Interlocked.Exchange(ref _request, 0);
            if (request != 0)
            {
                _hz = request == 2 ? AccentHz : PlainHz;
                _gain = (request == 2 ? AccentGain : PlainGain) * _level;
                _remaining = (int)(WaveFormat.SampleRate * LengthSeconds);
                _position = 0;
            }

            if (_remaining <= 0) return read;

            int channels = Math.Max(1, WaveFormat.Channels);
            int frames = read / channels;
            double rate = WaveFormat.SampleRate;
            for (int f = 0; f < frames && _remaining > 0; f++, _position++, _remaining--)
            {
                double t = _position / rate;
                float sample = _gain * (float)(Math.Sin(2 * Math.PI * _hz * t) * Math.Exp(-DecayPerSecond * t));
                for (int c = 0; c < channels; c++)
                {
                    int i = f * channels + c;
                    buffer[i] = Math.Clamp(buffer[i] + sample, -1f, 1f);
                }
            }
            return read;
        }
    }
}

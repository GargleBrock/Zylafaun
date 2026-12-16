using System;
using NAudio.Effects;
using NAudio.Wave;

namespace Zylafaun.Services.Playback.Convolution
{
    /// <summary>
    /// The post-synth convolution-reverb node. Wraps the synth's stereo float
    /// sample stream, runs it through NAudio's <see cref="ConvolutionReverbEffect"/>
    /// (partitioned FFT convolution, one impulse-response kernel per channel), and
    /// mixes the wet result back with the dry signal. This is the NAudio effect
    /// node the <see cref="IReverbController"/> contract anticipated.
    ///
    /// <para>The effect runs fully wet (Mix = 1); the dry/wet blend and the
    /// stereo-width shaping of the wet image happen in this class, where the
    /// perceptual <see cref="ReverbSettings"/> axes live.</para>
    ///
    /// <para>Audio-thread reads and control-thread parameter changes are
    /// serialised on <see cref="_lock"/>. Rebuilding the impulse response (a
    /// Size/Damping/room change) happens off the lock and is published by
    /// swapping the effect reference — the only work done under the lock is the
    /// swap.</para>
    /// </summary>
    public sealed class ConvolutionReverbSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider _source;
        private ImpulseResponse _baseIr;
        private string _irSelection = "";   // last-applied room selector ("" = auto)
        private readonly object _lock = new();

        private ConvolutionReverbEffect _effect;

        // Mix parameters.
        private bool _enabled;
        private float _wet = 0.7f;
        private float _dry = 1f;
        private float _spread = 0.5f;   // 0 = mono wet, 1 = full stereo wet

        // Tracks the IR-shaping axes so we only rebuild kernels when they move.
        private int _sizeQ = int.MinValue;
        private int _dampQ = int.MinValue;

        // Dry copy of the current read, kept for the dry/wet blend.
        private float[] _dryScratch = Array.Empty<float>();

        public ConvolutionReverbSampleProvider(ISampleProvider source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            if (source.WaveFormat.Channels != 2)
                throw new ArgumentException("Convolution reverb requires a stereo source.", nameof(source));

            _baseIr = ImpulseResponse.ResolveBase();

            // Seed with a default kernel so audio can flow before the first Apply().
            _baseIr.Process(0.6, 0.3, out var l, out var r);
            _effect = BuildEffect(l, r);
        }

        public WaveFormat WaveFormat => _source.WaveFormat;

        /// <summary>The base impulse response in use (file name or "synthetic …").</summary>
        public string ImpulseResponseName => _baseIr.Source;

        /// <summary>
        /// Apply reverb state. Cheap mix changes happen under the lock; an
        /// IR-shape change (Size/Damping) or a room change rebuilds the effect
        /// off-lock first, then swaps it in.
        /// </summary>
        public void Apply(ReverbSettings settings)
        {
            float wet = (float)Math.Clamp(settings.Level, 0.0, 1.0);
            // Crossfade a little dry out as wet rises so dry+wet can't pile up to clipping.
            float dry = 1f - 0.4f * wet;
            float spread = (float)Math.Clamp(settings.Width / 5.0, 0.0, 1.0);

            // Quantise the shaping axes so a continuous slider drag rebuilds the
            // (relatively expensive) kernels in ~50 discrete steps, not every tick.
            int sizeQ = (int)Math.Round(Math.Clamp(settings.Size, 0.0, 1.0) * 50.0);
            int dampQ = (int)Math.Round(Math.Clamp(settings.Damping, 0.0, 1.0) * 50.0);

            // A new room means loading a different impulse response (file I/O, done
            // here off the audio lock) and rebuilding the kernels from it.
            string sel = settings.ImpulseResponse ?? "";
            bool irChanged = !string.Equals(sel, _irSelection, StringComparison.OrdinalIgnoreCase);
            ImpulseResponse newBase = irChanged ? ImpulseResponse.Load(sel) : _baseIr;

            ConvolutionReverbEffect? newEffect = null;
            if (irChanged || sizeQ != _sizeQ || dampQ != _dampQ)
            {
                newBase.Process(sizeQ / 50.0, dampQ / 50.0, out var l, out var r);
                newEffect = BuildEffect(l, r);
            }

            lock (_lock)
            {
                _enabled = settings.Enabled;
                _wet = wet;
                _dry = dry;
                _spread = spread;
                if (irChanged)
                {
                    _baseIr = newBase;
                    _irSelection = sel;
                }
                if (newEffect != null)
                {
                    _effect = newEffect;
                    _sizeQ = sizeQ;
                    _dampQ = dampQ;
                }
            }
        }

        public int Read(Span<float> buffer)
        {
            lock (_lock)
            {
                if (!_enabled)
                {
                    // True bypass — no added latency, no coloration.
                    return _source.Read(buffer);
                }

                int read = _source.Read(buffer);
                if (read == 0)
                    return 0;

                var block = buffer.Slice(0, read);
                if (_dryScratch.Length < read)
                    _dryScratch = new float[read];
                var dry = _dryScratch.AsSpan(0, read);
                block.CopyTo(dry);

                // In-place convolution: block becomes the fully-wet signal.
                _effect.Process(block);

                float wet = _wet, dryGain = _dry, spread = _spread;
                for (int i = 0; i + 1 < read; i += 2)
                {
                    float wl = block[i];
                    float wr = block[i + 1];
                    // Width: collapse the wet image toward mono as spread -> 0.
                    float mono = 0.5f * (wl + wr);
                    float wetL = mono + (wl - mono) * spread;
                    float wetR = mono + (wr - mono) * spread;

                    block[i] = dry[i] * dryGain + wetL * wet;
                    block[i + 1] = dry[i + 1] * dryGain + wetR * wet;
                }
                return read;
            }
        }

        /// <summary>
        /// Builds a fully-wet convolution effect over the given per-channel
        /// kernels, configured for the source's format. Done off the audio lock;
        /// the caller swaps the reference in under it.
        /// </summary>
        private ConvolutionReverbEffect BuildEffect(float[] left, float[] right)
        {
            var effect = new ConvolutionReverbEffect { Mix = 1f };
            effect.Configure(_source.WaveFormat);
            effect.SetImpulseResponse(new[] { left, right });
            return effect;
        }
    }
}

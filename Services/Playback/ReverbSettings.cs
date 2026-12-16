using Zylafaun.Services.Settings;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Backend-agnostic reverb controls. The four axes are deliberately
    /// <i>perceptual</i> rather than engine-specific so the same UI and
    /// persisted settings drive whatever engine stands behind
    /// <see cref="IReverbController"/> (today: the post-synth convolution
    /// node) without changing the dialog or the settings schema.
    ///
    /// <list type="bullet">
    ///   <item><see cref="Size"/> — perceived room size / decay length (0..1)</item>
    ///   <item><see cref="Damping"/> — high-frequency absorption of the tail (0..1)</item>
    ///   <item><see cref="Width"/> — stereo spread of the reverb (0..~10)</item>
    ///   <item><see cref="Level"/> — wet amount mixed in (0..1)</item>
    /// </list>
    /// </summary>
    public sealed class ReverbSettings
    {
        public bool Enabled { get; init; } = true;
        public double Size { get; init; }
        public double Damping { get; init; }
        public double Width { get; init; }
        public double Level { get; init; }

        /// <summary>
        /// Convolution-reverb room selector: a path to an impulse-response WAV,
        /// the literal "synthetic" for the built-in room, or null/empty to
        /// auto-pick. Backends that aren't convolution-based ignore it.
        /// </summary>
        public string? ImpulseResponse { get; init; }

        /// <summary>A roomy "stone church" default, fitting for organ/chant.</summary>
        public static ReverbSettings Cathedral => new()
        {
            Enabled = true,
            Size = 0.6,
            Damping = 0.3,
            Width = 1.0,
            Level = 0.7,
        };

        /// <summary>Maps the persisted settings fields onto the perceptual model.</summary>
        public static ReverbSettings FromSharedSettings(SharedSettings s) => new()
        {
            Enabled = s.ReverbEnabled,
            Size = s.ReverbSize,
            Damping = s.ReverbDamping,
            Width = s.ReverbWidth,
            Level = s.ReverbLevel,
            ImpulseResponse = s.ReverbImpulseResponse,
        };
    }
}

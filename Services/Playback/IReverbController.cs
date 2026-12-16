namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// The seam between the reverb UI/settings and whatever actually produces
    /// the reverb. Today the only implementation is
    /// <see cref="ConvolutionReverbController"/>, driving the post-synth
    /// convolution node in the NAudio chain. The seam stands so that swapping
    /// the engine touches only the player's controller construction, not the
    /// dialog, the <see cref="ReverbSettings"/> model, or the persisted
    /// settings. (An earlier implementation drove FluidSynth's built-in reverb
    /// inside the synth; it was removed 2026-09-04 at the user's order.)
    /// </summary>
    public interface IReverbController
    {
        /// <summary>Apply the given reverb state (enable/disable + parameters).</summary>
        void Apply(ReverbSettings settings);
    }
}

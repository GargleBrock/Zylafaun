using Zylafaun.Services.Playback.Convolution;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Drives the post-synth <see cref="ConvolutionReverbSampleProvider"/> node.
    /// The perceptual <see cref="ReverbSettings"/> axes map onto the convolution
    /// engine here: Size/Damping shape the impulse response, Width sets the wet
    /// stereo spread, Level sets the dry/wet mix.
    ///
    /// <para>This backend lives <i>after</i> the synth in the NAudio chain rather
    /// than inside it — so it needs no synth lock; the provider serialises its
    /// own audio/control access.</para>
    /// </summary>
    public sealed class ConvolutionReverbController : IReverbController
    {
        private readonly ConvolutionReverbSampleProvider _node;

        public ConvolutionReverbController(ConvolutionReverbSampleProvider node)
        {
            _node = node;
        }

        public void Apply(ReverbSettings settings) => _node.Apply(settings);
    }
}

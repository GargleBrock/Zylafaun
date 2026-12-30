namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// A source of sound that a <see cref="SoundfontPlayer"/> adds to its own before the
    /// reverb (ruling D611): the plugin playback output is the one there is. One source
    /// sounds through one player at a time, because each reading moves the source on by the
    /// frames read.
    /// </summary>
    public interface IAddedMixSource
    {
        /// <summary>
        /// Adds the source's next <paramref name="frames"/> frames of sound (44,100 a
        /// second) to what <paramref name="left"/> and <paramref name="right"/> already
        /// hold. Called on the audio thread: it must not wait for anything, and what it
        /// throws is discarded with the block's added sound.
        /// </summary>
        void AddInto(float[] left, float[] right, int frames);
    }
}

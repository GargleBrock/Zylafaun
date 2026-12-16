using Zylafaun.Services.Tuning;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// The seam between a tuning table and whatever makes the sound, matching the
    /// shape of <see cref="IReverbController"/>. Today the only implementation drives
    /// FluidSynth's MIDI Tuning Standard interface
    /// (<see cref="FluidSynthTuningController"/>). A different synthesis backend would
    /// implement the same two calls, so swapping the engine touches only the player's
    /// controller construction, not the Scala readers, the
    /// <see cref="TuningTable"/> model, or any caller.
    /// </summary>
    public interface ITuningController
    {
        /// <summary>
        /// Put the given tuning on every channel. Notes already sounding are retuned
        /// where the backend can do it, rather than waiting for the next note.
        /// </summary>
        void Apply(TuningTable table);

        /// <summary>
        /// Return every channel to standard equal temperament. Notes already sounding
        /// come back with it.
        /// </summary>
        void Clear();
    }
}

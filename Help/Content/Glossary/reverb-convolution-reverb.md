# Reverb / Convolution Reverb

**Kind:** Technical term (MIDI/audio)

- **Reverb** (reverberation): the persistence of sound in a space after the source stops, produced by many overlapping reflections. An artificial reverb adds this to a dry signal, typically controlled by parameters for room size or decay length, high-frequency damping of the tail, stereo width, and the wet level mixed in.
- **Convolution reverb**: reverberation produced by convolving the signal with a recorded impulse response of a real space, so the output carries that space's actual reflection pattern rather than a synthesized one.

**In Zylafaun:** Playback reverb is controlled by four perceptual settings in the Audio / SoundFont settings — size, damping, width, and level — kept independent of any one engine. The engine is a convolution reverb applied to the summed playback mix: it takes an impulse-response WAV as its room selector, with a built-in synthetic room as an alternative, and the shipped default is a large stone-church setting suited to organ and chant.

**See also:** Impulse Response, FluidSynth / SoundFont / General MIDI

**Sources:** FluidSynth project documentation, fluidsynth.org

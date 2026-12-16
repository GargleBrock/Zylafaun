# FluidSynth / SoundFont / General MIDI

**Kind:** Technical term (MIDI/audio)

- **FluidSynth** is an open-source software synthesizer that renders MIDI events to
  audio using SoundFont instrument banks.
- **SoundFont** (file extension .sf2) is a file format holding sampled instruments:
  recorded waveforms plus the envelope, loop, and key/velocity mapping data a
  synthesizer needs to play them.
- **General MIDI** is the standardized MIDI instrument map: 128 numbered program names
  (and a fixed percussion key map on channel 10) so that a program number selects the
  same kind of instrument on any conforming synthesizer.

**In Zylafaun:** FluidSynth is the program's playback synthesizer; it loads the shipped
SoundFont (the Aeolus Open Diapason 8 organ stop used as the chant voice proxy), and its
reverb is controlled from the Audio / SoundFont settings. The rhythm player uses the General MIDI
percussion key map for drum sounds, and the channel initialization help page describes
instrument selection in General MIDI terms.

**See also:** MIDI, Percussion, Reverb / Convolution Reverb

**Sources:** FluidSynth project documentation, fluidsynth.org; MIDI 1.0 Detailed Specification, MIDI Manufacturers Association

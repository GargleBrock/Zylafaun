# Impulse Response

**Kind:** Technical term (audio)

An impulse response is the recording of how an acoustic space or audio system answers a single, instantaneous impulse of sound: it captures the room's whole pattern of reflections and decay as one waveform. Convolving a dry signal with a room's impulse response applies that room's reverberation to the signal — the technique called convolution reverb.

**In Zylafaun:** Playback's convolution reverb holds a stereo impulse response as two float channels at the engine sample rate: a WAV file from the ImpulseResponses folder when one is present, otherwise a synthetic stone-room response. The perceptual Size and Damping settings in the shared settings derive a processed impulse response from that base on demand.

**See also:** Reverb / Convolution Reverb

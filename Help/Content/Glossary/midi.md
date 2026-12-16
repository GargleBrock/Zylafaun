# MIDI

**Kind:** Technical term (MIDI/audio)

MIDI (Musical Instrument Digital Interface) is the industry-standard protocol, published in 1983, by which electronic instruments, computers, and software exchange musical performance data: note-on and note-off messages with velocity, controllers, program changes, and more, carried on sixteen channels. It also fixes the standard note numbering (60 = middle C) and the velocity range 0–127 that software uses even away from any cable.

**In Zylafaun:** The channel-initialization and main-window help pages describe the program's MIDI channels, and the piano roll help describes its note grid in MIDI pitch terms. Internally the score is addressed by chronons — exact integer metric positions, not MIDI ticks — so MIDI serves as the playback layer and the pitch- and velocity-numbering convention (drum-map note numbers in the Rhythm Studio, velocity values in the dynamics machinery).

**See also:** General MIDI percussion vocabulary (Conga, Bongo, Timbale, Agogo, Cabasa, Maracas, Guiro, Claves, Cuica, Vibraslap, Tambourine), FluidSynth / SoundFont / General MIDI, Chronon / ChronLine / ChronLevel / ChronOrigin / ChrononSpan, Aftertouch

**Sources:** MIDI 1.0 Detailed Specification, MIDI Manufacturers Association

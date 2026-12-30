# Audio

The Audio drop bar of the **Settings → Audio/MIDI** dialog holds everything
that shapes how the soundfont engine sounds: the playback backend, the
soundfont files, the reverb, the stops, and the aftertouch ceiling a new
composition starts from. Its neighbor, the MIDI bar, holds the MIDI devices
and the per-composition output toggles; opening either bar closes the other,
and the dialog reopens with whichever bar you last left open.

Everything in this drawer is an application setting, saved when you press
OK — none of it is stored in any composition. The one
exception in spirit is the **New composition ceiling**, which is still an
application setting: it names the value a composition created later starts from, and
each composition then carries its own.

## Soundfonts and defaults

The **Default .sf2 path** names the file the Diapason 8' stop plays; empty
means the shipped Aeolus Open Diapason 8. The **Installed** list is a
convenience that fills that box from the SoundFonts folders beside the
application. **Default program** and **Default velocity** are the values used
where nothing more specific applies.

## Reverb

Perceptual reverb controls — enabled, room, room size, damping, width, and
wet level. Edits are heard immediately on the playing synth while the dialog
is open; Cancel puts the sound back as it was.

The **Room** drop list chooses which recorded space the reverb places
playback in. Each entry is an impulse response — a recording of how a real
space answers a single sharp sound — held as a .wav file in the
ImpulseResponses folder beside the application; the last entry, Synthetic
stone room, is a room built into the program and needs no file. The four
sliders below reshape whichever room is picked: **Room size** trims its tail,
**Damping** darkens it, **Width** sets the wet stereo spread, and **Level
(wet)** sets how loud the reverberated sound is against the dry sound. A .wav
dropped into the ImpulseResponses folder appears in the list the next time
the dialog opens.

No recorded rooms are shipped with the program: the reverb uses its built-in
synthetic stone room until you add a recording of your own.

A composition that plays through a plugin instrument (the **Plugin** button of
the MIDI bar) has the same reverb on the plugin's sound.

## Stops

The three sample sets that sound together: the 8' Diapason (the reference,
with no level of its own), the 4' Diapason, and the piano. Each switches on
and off independently; the two non-reference stops carry level sliders
balancing them against the 8'. **Master volume** governs the whole mix after
the stops are added together and exists to keep dense music from distorting.
It does not change the sound of a plugin instrument, which has level controls
of its own.

## Aftertouch

**New composition ceiling** sets the velocity ceiling a newly created
composition starts with — the level an aftertouch-curved note is struck at,
and therefore the room its curve has to rise. It does not reach any
composition that already exists.

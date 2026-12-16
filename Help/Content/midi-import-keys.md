# Key signatures from the MIDI file

This window appears while a MIDI file is being opened, before the piece opens, when
the track of one or more voices names keys that differ from the keys the file gives the
whole piece. It lists each such voice, so you can see which keys the import gave it and
choose the other keys if you know better.

The usual cause is a transposing instrument whose track holds its WRITTEN key while its
notes are stored at sounding pitch: a horn track with no sharps or flats in a piece in
G minor, or a B-flat clarinet track in F major in a piece in E-flat major. Zylafaun shows
every voice at sounding pitch, so the written key does not fit the notes.

## What each row shows

**Voice**
  The voice's name, as the import gave it from its track: the track's name, with the file's instrument name for the track in parentheses when the file gives a different one.

**Its track's keys**
  The keys the voice's own track names, each change with the measure it falls in.

**Notes fitting** (the first)
  How many of the voice's notes belong to the seven notes of the key signature of its track's key in force at each note, out of all its notes.

**The file's keys**
  The keys the file gives the whole piece: those of the tracks that hold no notes, or, when no such track names a key, the keys most tracks name.

**Notes fitting** (the second)
  The same count under the file's keys.

**Keys to use**
  Which keys the voice is given: **The file's keys** or **Its track's keys**. It starts at the import's choice: the keys more of the voice's notes fit. When the two counts are equal the notes cannot tell, and the import gives the file's keys, since Zylafaun shows every voice at sounding pitch.

## Finishing

The green check at the top right gives each voice the keys chosen in its **Keys to use**
list, as key-signature markers in the voice's own channel, and the piece opens. The red X
keeps the import's choice for every voice, and the piece opens.

Either way the Inspector log gets one line per voice listed here, saying which keys it was
given and whether you or the import chose them.

A key other than these two is set after the piece opens: select the voice's key-signature
marker on the roll and edit it.

The count treats a minor key as the seven notes of its signature, so a raised sixth or
seventh counts as not fitting under either reading. Notes are counted one by one, not by
their length.

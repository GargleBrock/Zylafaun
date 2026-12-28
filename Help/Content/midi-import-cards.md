# The MIDI import windows' cards

The cards on the lists and boxes of the two windows that open as a MIDI file is read: the
voices' instruments and keys, and the key signatures. The line under each heading, in a code
font, is the name the card finds its words by; leave it as it is when editing this page. A word
in braces, such as {voice}, stands for what the window shows; the program puts it in.

# The key signatures

## Keys to use
`KeysToUse`

Which keys the voice {voice} is given, as key-signature markers in its own channel, when the green check at the top right is clicked.

{file keys}: the keys in the column The file's keys on this row. {track keys}: the keys in the column Its track's keys on this row.

The list starts at the import's choice: the keys more of this voice's notes fit ({chosen} here). The red X keeps the import's choice on every row. A key other than these two is set after the piece opens, by editing the voice's key-signature marker.

# The voices

## Instrument
`Instrument`

The instrument this voice is written for, for example Corno 1. It becomes the voice's name — on the roll, in the Notation tab, and as its track's name when the piece is exported — and is kept with the voice as its instrument, together with the key in the Key list on this row.

## Instrument: the file gives no name
`Instrument/StartsEmpty`

It starts empty: the file gives this track no name, or only a number.

## Instrument: the file names the track
`Instrument/StartsAsTheTrackName`

It starts as the file's track name, “{track name}”.

## Instrument: the file gives only a sound
`Instrument/StartsAsTheSound`

It starts as the name of the General MIDI sound the file selects for it, “{sound}”: the file gives this track no name.

## Instrument: when it is written
`Instrument/WhenWritten`

It is written when the green check at the top right is clicked; the red X keeps the names the import made and gives no voice an instrument. A box left empty keeps the name the import made, {voice}, and gives the instrument no name.

## Key
`Key`

The key this voice's instrument is in: the note it sounds when it plays a written C. B♭ for a clarinet in B♭, G for a horn in G, C for an instrument that sounds as written.

## Key: the track's name says it
`Key/FromTheTrackName`

It starts at {key}, read from the track's name in the file, “{track name}”.

## Key: the track's name says none
`Key/StartsAtC`

It starts at C: the track's name in the file says no key.

## Key: when it is kept
`Key/WhenKept`

It is kept with the voice when the green check at the top right is clicked; the red X gives no voice an instrument. The voice's notes are not changed by it: they stay at the pitch the file gives.

# Voices from the MIDI file

This window appears while a MIDI file is being opened, before the piece opens. Its title
ends with the name of the file being opened. It lists every voice the file holds. For each
one you can enter the instrument it is written for and the key that instrument is in.

A MIDI file stores no instrument key as data. Some track names state one in words, such as
"Corno 2 in Eb" or "Clarinetto 1 in Bb", and the Key list starts at that key. Otherwise it
starts at C.

## What each row shows

**MIDI channel**
  The MIDI channel the voice's notes are on in the file, 1 to 16.

**Gen MIDI**
  The General MIDI sound number the file selects for the voice, 1 to 128 as the General MIDI list counts them (Flute is 74). Hover the number to see the sound's name. Blank when the file selects no sound, and on channel 10, which General MIDI keeps for drums. The sound is not read from the track's name, and the piece does not play with it; where the file gives the voice no name, the voice is named for it.

**Instrument**
  The instrument the voice is written for, for example Corno 1. What you type here becomes the voice's name — on the roll, in the Notation tab, and as its track's name when the piece is exported — and is kept with the voice as its instrument. It starts as the file's track name. Where the file gives the track no name, or only a number or a placeholder such as "Track 3", and no instrument name either, it starts as the name of the General MIDI sound the file selects for the voice, for example Bassoon; two or more voices of one sound are numbered in the order they come, French Horn 1 and French Horn 2, with the number in brackets where the sound's name already ends in a figure, String Ensemble 1 (2). It starts empty when the file gives neither a name nor a sound. Files engraved with LilyPond name their tracks by staff number ("two") and put the sound in the instrument name, so theirs start empty. Two tracks of the same name start with a number after the second.

**Key**
  The key the instrument is in: the note it sounds when it plays a written C. B♭ for a clarinet in B♭, G for a horn in G, C for an instrument that sounds as written. The key is kept with the voice; the voice's notes are not changed by it and stay at the pitch the file gives.

## How a key is read from a track's name

The key is read from "in" or "en" followed by a note name:

**English**
  A letter, with b, ♭, #, ♯, flat or sharp after it: in Bb, in F#, in E flat.

**German**
  B is B♭ and H is B; Es, As, Des, Ges lower a note and Fis, Cis raise it.

**Italian and French**
  Do or ut, re or ré, mi, fa, sol, la, si, with b, bemolle, bémol, diesis or dièse: in Mib, en si bémol.

A bare B is read as B♭, as "Corni in B." means in the classical scores. A timpani track's
"in C, G" names the drums' tuning and is not read. Alto and basso are not read: the key
does not hold the octave, so a horn in B♭ alto and a horn in B♭ basso are both in B♭.

## Finishing

The green check at the top right writes every row: the text in each Instrument box becomes
that voice's name and its instrument's name, and the voice gets the key on its row. A voice
whose box is empty keeps the name the import made (the track's name; the sound's name when
the file gives no name; or "MIDI channel 3" when it gives neither). A row whose Instrument
box is empty and whose key is C gives its voice no instrument.

The Notation chooses each staff's clefs from the instrument its name says, so a voice named
for its sound, such as Bassoon, is written in the bassoon's clefs. A sound shared by several
kinds of instrument, such as String Ensemble 1, says no instrument: type the instrument in
the box to have its clefs.

The red X keeps the import's names and gives no voice an instrument, and the import goes on.

The name is used on the roll, in the Notation tab, in the window **Key signatures from the
MIDI file** when that window follows, and as the voice's track name when the piece is
exported. The instrument and key are saved with the piece. The Inspector log gets one line
for each voice you renamed, and one line for each voice given an instrument.

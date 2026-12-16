# A note is its notated value — the plan (ruling D458), before any build

Written 2026-11-07 for him. Note-length-lookup thread. Nothing here is built.

## Today

A note holds its length as a count of chronons, and its pitch as a MIDI key number
plus an accidental. Its written value (quarter, dotted eighth) is looked up from the
length; its letter is worked out from the key number and the accidental. The file
saves the chronon length, the key number and the accidental's name.

## After

A note holds its notated value in four bytes:

- note value, whole to 128th (3 bits)
- dots, 0 to 2 (2 bits)
- letter A to G (3 bits); accidental, double flat to double sharp (3 bits); octave (4 bits)
- tuplet number, outer level (1 byte) and inner level (1 byte); 0 means none

This is what is saved and what is true. The chronon length and the key number are
worked out from it, never the other way round.

## The choice named: the "in the time of" count on the brace only

The tuplet brace (the open and close marks around a group) already holds both
numbers, such as 5 in the time of 4. The note holds only its tuplet number. So a
member's exact length needs its brace. So that no reader has to search for the
brace, the note keeps its worked-out chronon length as a copy, which is set only
when its notated value or its brace changes. Nothing else may write it. The 340 or
so places that read a length go on reading it unchanged.

The other way: the count on the note too, which costs two more bytes, or two 4-bit
counts per byte, which loses the 17- and 23-tuplets.

## Stages (each one tested, committed and merged before the next)

1. **The four-byte value.** Add it to notes and rests. Save it in the file (the
   file's version moves from 2 to 3). An older file's notes get theirs worked out
   from their saved length and key number. That is exact for every written value; an
   odd length is split into tied notes, as D454 rules (such a length is stored as
   tied notes). Nothing else changes yet.
   **BUILT 2026-11-08** (D458 fourth amendment, row 0jc), with one change: an odd
   length is left without a notated length instead of being split, because splitting
   goes through the piano roll's tie handling; it moves to stage 3. None exists in
   your 119 files. Until stages 2 and 3, each part of the value is kept only while it
   is known to be right, and is filled again at save and load.
2. **Pitch.** The letter, accidental and octave become the truth, and the key number
   is worked out from them. The 47 places in 19 files that set a key number
   (transposition, the generators, the piano roll's drag, MIDI recording) go through
   one method. It spells the note by the key at that point, using the spelling
   context the harmonic analyzer already uses. A note the user spelled by hand keeps
   its spelling.
   **BUILT 2026-11-11** (D458 fifth amendment, row 0jj), with three changes. The one
   method is reached from the note itself (its key-number and spelling setters, and
   its placement in a bar), so the 41 writes in 17 files were not edited one by one.
   It spells by the key in force at the note's bar, not by the analyzer's spelling
   context: that context is a key for analysis and does not follow key changes along a
   piece. A save also spells every note again by its key, so a key signature put in
   after the notes is saved in its letters. Measured on your 65 saved pieces: no letter
   and no key number changed.
3. **Length.** One writer turns a sounding length at a position into tied notes of
   notated values (D454's step 2). Every place that sets a chronon length goes
   through it: 109 places in 33 files, plus about 85 places that make notes. The
   tuplet key places a brace around its group (today it changes lengths only).
   Every walk over a bar's events is made to pass over the brace's two marks (several
   in the piano roll would take one for a note today). Once the brace exists, your
   Shift-click (D460: a Shift-click on any tuplet member selects the whole tuplet) is
   built on it by the piano roll thread, which owns that ruling since 2026-11-08.
   **Split in three, 2026-11-11** (D458 sixth amendment). PART ONE BUILT that day, row
   0jl: the tuplet key places the brace, each member written as its plain value, a
   member's written value read inside its brace (the Notation draws a quintuplet
   right), and your Shift-click selects the whole group. PART TWO: the one length
   writer, every length writer through it, a group kept whole. PART THREE: older
   files' triplets given their brace, odd lengths split.
4. **Readers.** Notation, Event Properties, the explorers and the staff controls
   read the notated value directly. The lookup from length, and its rounding
   fallback, are removed.
5. **Measure.** The note's size, the speed of making, reading and deleting notes,
   and the counterpoint bench's fingerprints, which must stay identical. Expected:
   the note about 24 to 32 bytes smaller than today's 296, from dropping the
   looked-up value, its two freshness fields and the separate accidental.

## Limitations

- **(a) Other threads' files.** Most writers are in other threads' files: the piano
  roll lane (34 of the 109), the counterpoint and chant generators, the notation
  tab, MIDI. Stages 2 and 3 are best built straight after a full merge and merged
  the same day, so that conflicts stay small.
- **(b) Generators keep their arithmetic.** The counterpoint search and the other
  generators go on working in chronons and key numbers inside themselves. Only the
  notes they hand back are turned into notated values, by position and key.
- **(c) Played length stays in chronons.** The performance timing is not notation.
- **(d) Artifacts carry no notated value** (a named choice). They are the program's
  own filling of empty time, and they already carry no ID.
- **(e) Starts stay chronon positions.** Your words were about length.
- **(f) No breve or long.** Three bits hold whole to 128th, so a length of two whole
  notes is two tied whole notes. Palestrina editions show breves at final cadences.
  Adding the breve and the long takes one more bit, which the four bytes have spare.
- **(g) Two tuplet levels only.** The tuplet key refuses a third.
- **(h) Spelling by context can be wrong.** It will sometimes spell a note
  differently from the way you would. A hand spelling is kept.
- **(i) Saved files.** Until the next full merge, other trees' builds refuse a file
  saved at version 3, as they refused version 2 last night. Text copies kept inside
  other records (resource snapshots) keep the old form.

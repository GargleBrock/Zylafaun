# The root read in context: a plan

Written 2026-12-22 in the Counterpoint Agent thread, at his order: "Develop a plan for
including what information is necessary to make a decision on the root based on context."
Nothing in this plan is built.

## The case that raised it

Check 263 (`ZyComps\Audit 2026-12-21`), measure 14, beat 4. Sounding: E4 on two staves, the
melody's C5 held, the top staff's D5. The top staff goes E5, D5, C5: the D5 is a passing note.

- The analyzer behind the Chord at Cursor window shows the root C with the name "Minor
  Seventh". The root is the Hindemith method's; the name is the stacked-thirds method's, built
  on E. Two analyses are mixed (ruling D101 first amendment of 2026-11-08, "They must not
  mix", ruled and not built).
- His words: "That should be a ninth chord. And whether or not the root is C is questionable";
  then: "the information about the passing tone is important. I hadn't considered the
  possibility that context would be necessary for Hindemith analysis in Renaissance polyphonic
  music."

## What the program has today

1. **The analyzer (Chord at Cursor, the analyzer studio).** It is given the pitches sounding at
   one moment and nothing else: no voices, no note lengths, no place in the measure, no note
   before or after. It cannot know that a note is passing.
2. **The Root Trace (the Harmonic Flow Analysis window).** Built in September (rulings C80 to
   C82). It reads the whole piece voice by voice, sets aside the incidental dissonances, and
   reads the root from what is left. It also works out a Hindemith root on what is left.
   - Set aside, the whole note: passing note, neighbour note, cambiata, escape note,
     anticipation.
   - Kept: a suspension (its earlier part is its consonant preparation).
   - Kept: a consonant note that only clashes with a note being set aside (C82 fourth amendment).
3. **For the case above the Root Trace already gives the answer:** measure 14 beats 3 and 4 are
   one event, root C, major, the third in the lowest voice, no fifth; Hindemith root C as well.
   The D5 is set aside. (Read 2026-12-22 with the scratch probe `Audit1222ChordNameProbe`.)

So the context reading exists. What is missing is that the analyzer at the cursor does not use
it, and that the two readings have never been compared.

## The information a decision on the root needs

For each note sounding at the moment:

1. Which voice sings it.
2. When it was struck and how long it lasts (struck now, or held from before).
3. Its place in the measure: on beat 1 or 3, on beat 2 or 4, or between the beats.
4. The note before it in the same voice, and the interval between them (step, leap, or a rest).
5. The note after it in the same voice, and the interval. This looks ahead.
6. Whether it is dissonant against the other notes (a second or seventh with any of them; a
   fourth or tritone over the lowest).

From these the existing grammar names the note: chord note, passing note, neighbour note,
cambiata, escape note, anticipation, or suspension.

## Steps

1. **Measure first.** Over Palestrina's four-voice movements and over the program's pieces:
   at how many moments does the root from the notes alone differ from the root with the
   incidental dissonances set aside, on which beats, and which way (as here: E against C).
   This says how much is at stake before anything is built.
2. **One reader of "the sonority in context".** Given a piece, its voices and a moment, it
   answers: the sounding notes, each marked chord note or set aside, with the kind. It runs
   the Root Trace's own grammar code, not a second copy, so the two can never disagree.
3. **The Chord at Cursor window uses it.** Root and name are read from the chord notes. A note
   set aside stays visible but is marked, with its kind in words ("D5: passing note"). Where
   the context is missing (see Limits) the window reads the notes alone, as today, and says so.
4. **The 8 November ruling is built in the same work.** The name comes from the same analysis
   as the root. With root C and the D counted, the name is a ninth chord without fifth or
   seventh; with the D set aside it is C major with E lowest.
5. **Tests.** Check 263 measure 14 is the first case; a handful of places from the corpus, one
   for each kind of note set aside, are the rest.
6. **Help page and help cards** for whatever changes on screen.

## Step 1, measured (2026-12-22, afternoon)

Scratch probe `Audit1222RootInContextProbe` (untracked); result in
`obj\audit-1222\root-in-context.txt`. A "moment" is the time between two successive note starts
or ends, with two or more notes sounding. At each one: the Hindemith root of the notes alone,
against the Hindemith root of the same notes with the incidental dissonances set aside (the
Root Trace's own list and its own code).

| | Palestrina, 499 four-voice movements | The 48 melody pieces | The program's own 136 pieces |
|---|---|---|---|
| Bars | 49,599 | 1,520 | 14,520 |
| Moments | 120,350 | 3,723 | 33,296 |
| A note is set aside | 13,064 (10.9% of moments) | 603 (16.2%) | 3,456 (10.4%) |
| The root is the same either way | 7,895 | 321 | 1,759 |
| **The root differs** | **3,830** | **206** | **1,464** |
| The root differs, per 1,000 bars | 77 | 136 | 101 |
| The root differs, share of sounding time | 2.0% | 3.7% | 2.7% |
| Fewer than two notes left, no root in context | 1,206 | 71 | 183 |

Where the root differs, in Palestrina:

- **Beat:** 83% on beat 2 or 4, 13% on beat 1 or 3, 4% between the beats.
- **Kind of note set aside:** passing note 77%, neighbour note 16%, the rest 7%.
- **The root from the notes alone is the very note set aside:** 63%.
- **Which way:** the root from the notes alone lies a fourth above the root in context in 45%
  (a passing or neighbour fourth over the lowest note read as a root); a minor third above in
  16%; a major third above in 12% (the case of check 263: E against C); a fifth above in 9%.

Apart from the above, for decision 2 below: a suspension sounds at 13,046 moments of Palestrina
(10.8% of sounding time). With the suspended note left out, the Hindemith root differs at 4,831
of them (3.9% of sounding time): about twice the time at stake in the notes set aside today.
The melody pieces: 158 moments, 64 differ. The program's own pieces: 3,434 moments, 1,637 differ.

What it says: for one moment in nine a note is set aside; at three of every ten of those the
root changes. That is one changed root about every 13 bars of Palestrina, nearly all on beats
2 and 4, nearly all from passing notes.

Limits of this measurement: the root both ways is the Hindemith method's (the Root Trace's
other root, read from the score, was not compared); a moment is counted once whatever its
length; where fewer than two notes are left nothing is compared; the 48 melody pieces are a
small set.

## Step 2, built (2026-12-22, late afternoon)

At his word "build it here in the Counterpoint Agent thread" (ruling D598 first amendment).

- The file: `Services/Analysis/Context/SonorityInContext.cs`. No other thread's file changed.
- `PieceInContext.Read(composition, channels)` reads a piece once.
  `At(time)` gives the notes sounding at that time. Each note carries: its channel, its pitch,
  the start and end of the whole note, its kind, and whether it is set aside.
- The kinds, in the Glossary's terms: chord tone; passing tone, neighbor tone, cambiata,
  escape tone, anticipation (these five are set aside); suspension, other dissonance (these
  two are kept).
- What is set aside is decided by the Root Trace's own code. A test checks that the reader's
  chord tones give the same Hindemith root as the Harmonic Flow Analysis window at every event.
- Check 263, measure 14 beat 4, as the reader gives it: E4, E4 and C5 are chord tones; D5 is a
  passing tone, set aside. The Hindemith root is C either way at that beat. So the fault there
  is the chord's name, which step 4 mends, and not the root.

Found while building, to say out loud:

- Only dissonant incidental notes are set aside. A consonant passing or neighbor note still
  changes the root: check 263, measure 14 beat 2, the melody's B4 between two C5's reads root
  E for one quarter note.
- Where any channel sounds two notes at once, the whole piece is read from the notes alone.
- The step from a composition to the grammar's own form repeats code private to the Harmonic
  Flow thread. A test holds the two together.

## Steps 3 and 4, built (2026-12-22, evening)

At his word "build steps 3 and 4 here" (ruling D598 second amendment). The cursor-chord tree
and the Hindemith tree were clean and level with the trunk when their files were edited here.

**Step 3, the Chord at the cursor window.**

- Under a key marker with a church mode the window reads in context. A note set aside is
  drawn gray, takes no part in the root or the name, and is named under the staff
  ("D5 passing tone"). A suspended note is treated the same way until it resolves
  (decided 2026-12-23, see "Decision 2, measured and decided" below).
- Where the piece cannot be read voice by voice, the notes are read alone and the line under
  the staff says why.
- Under a Major or minor key marker, or none, the window reads as before.
- Added at his order the same evening: the inversion's name after the chord's name
  ("Major Triad, root position").
- Check 263, measure 14 beat 4, drawn off screen: "Minor Sixth", C5 marked as the root, D5
  gray, "D5 passing tone".

**Step 4, the name from the same analysis as the root: on a switch in the code, off.**

With the switch on, E4 C5 D5 reads root C, "Major ninth". It is off because the same step
renames ordinary chords whose Hindemith root is not their stacked-thirds root:

| Notes | Root (Hindemith) | Name as it stands | Name with the switch on |
|---|---|---|---|
| E C D | C | Minor Seventh | Major ninth |
| B D F A | D | Half Diminished Seventh | Minor Thirteenth |
| C E G A | C | Minor Seventh | Major Thirteenth |
| C F G | C | Major ninth | Major Eleventh |
| G sharp B D F A | D | Diminished Ninth | Minor Thirteenth |

Twelve other common chords (the triads in every position, the dominant, major, minor and
diminished sevenths, C D G, F A B) are named the same both ways. What stands where the name
stands under the Hindemith method is his to rule (D101 first amendment).

**Step 4, settled the same night by his rule (ruling D101 second amendment), and switched on.**

The switch above is replaced by this rule, under the Hindemith method, for three or more note
names: read the sounding note names from the lowest to the highest. In the order of the
chord's stack of thirds, starting on its root, the chord is that stack: root and name are the
stacked-thirds reading's. In any other order root and name are both read on the Hindemith root.

| Notes, lowest first | Root | Name |
|---|---|---|
| B, D, F, A | B | Half Diminished Seventh |
| D, F, A, B | D | Minor Thirteenth |
| A, C, E, G | A | Minor Seventh |
| C, E, G, A | C | Major Thirteenth |
| E, C, D (check 263) | C | Major ninth |
| E, D, C | E | Minor Seventh |

His three readings, confirmed: the spacing does not matter; a doubled note counts once, at its
lowest place; a missing degree does not break the order. The tension still reads the Hindemith
root, so no tension value and no generated piece changes.

Provisional answers to the decisions below, his to change: decision 1, the key marker decides
(a church mode reads in context). Decisions 2 and 3 are decided (2026-12-23; the next part,
and the list of decisions at the end).

## Decision 2, measured and decided (ruling D598 third amendment, 2026-12-23)

His words: "Leave the suspended note out until it resolves if that moves us closer to
Palestrina's style." The condition was measured first (untracked Audit1223SuspensionRootProbe;
result `obj\audit-1223\suspension-root.txt`).

The question put to the corpus: while a suspension sounds, which reading already gives the root
the chord has at the moment the suspended note has stepped down? Palestrina's 499 four-voice
movements; a suspension sounds at 12,951 moments; 12,289 of them are compared (one suspended
note, which steps down, and no other suspension sounding at the resolution).

| At the compared moments | Moments |
|---|---|
| Both readings give the resolution's root | 5,349 |
| Only the reading with the suspended note LEFT OUT gives it | 1,550 |
| Only the reading with the suspended note COUNTED gives it | 9 |
| Neither gives it | 4,799 |
| Leaving the note out leaves one note (two voices sounding) | 582 |

- Where the other voices hold through the resolution (4,846 moments with two or more notes
  left): left out gives the resolution's root at 4,256 (88%), counted at 3,653 (75%).
- With the suspended note counted, the root is the suspended note itself at 2,191 of the
  12,289 moments (18%).
- "Neither" is mostly a resolution at which another voice moves too (4,210 of the 4,799).
  Among the other 589 (seen in the examples, not counted by kind): the 7 to 6 suspension,
  whose resolution is a sixth with the resolution tone as its root.

So the condition is met, and it is built: while its dissonance lasts the suspended note is drawn
gray, named under the staff ("E4 suspension") and left out of the root and the name; before
(its preparation) and after (the note it steps down to) nothing is set aside. Switch in the
code: `PieceInContext.SuspendedNoteIsLeftOut`, normally true.

What this does not change: no generated piece and no tension value. The Root Trace behind the
Harmonic Flow Analysis window still keeps the suspended note, so at a suspension the two windows
can now show different roots.

Not built: step 5's corpus cases, an on-screen switch for step 4, the tonal analyzer.

## Decided (ruling D598, 2026-12-22)

His words, on reading this plan: "For tonal music, we will use a different analyzer to
determine the root, one that's fully context-aware. For atonal music, we will generally use
the Hindemith method without context. So it depends on the idiom and the style."

So the root is found by a method that fits the music:

| The music | How the root is found | Where it stands |
|---|---|---|
| Renaissance polyphony (modal) | In context: the incidental dissonances set aside first | This plan |
| Tonal music | A different analyzer, fully aware of context | Not designed yet; not in this plan |
| Atonal music | Generally the Hindemith method on the notes alone | As the analyzer works today |

What follows for the steps: the reader of step 2 is the modal idiom's reader, and step 3 needs
to know which idiom a piece is in (see decision 1 below).

## Decisions that are his

1. **How the program knows the idiom.** Today a key marker with a church mode reads as modal
   and one with Major or a minor reads as tonal; nothing marks a piece as atonal. Is the key
   marker enough, or does a piece carry its idiom as a setting of its own?
2. **Suspensions.** DECIDED 2026-12-23: left out of the chord at the cursor until it resolves
   (see "Decision 2, measured and decided"). Still open under it: whether the Root Trace of the
   Harmonic Flow Analysis window, which keeps the suspended note, follows.
3. **Both readings or one.** DECIDED 2026-12-23, his "Both readings side by side" (ruling
   D598 fourth amendment), built: where a note is set aside the window shows two columns
   under the staff, "In context" and "Notes alone", each with its chord name and its root.
4. **The counterpoint rules.** Some rules read chords from the notes alone (the rule against
   root-position triads moving by step, for one). The plan leaves them as they are; whether
   they should read in context is a separate question, to be measured.
5. **Which thread.** The analyzer belongs to the Hindemith thread; the Root Trace is shared
   with the Palestrina corpus work. The reader of step 2 could be built in either.

## Limits to say out loud

- **It needs voices.** Each staff must hold one line. Chords on one staff (a piano texture)
  give no "note before" and "note after"; such music is read from the notes alone.
- **It looks ahead.** At the last note of a piece, or where the next note is not written yet,
  a note cannot be called passing. The reading there is from the notes alone.
- **The grammar is one style's.** What counts as passing is Palestrina's practice. Another
  style needs its own list.
- **Hindemith's own book** treats non-chord notes before roots, as I remember it; that should
  be checked against the book before the help text says so.

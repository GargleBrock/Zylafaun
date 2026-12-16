# Semiological rhythm tuning

The Semiological rhythm follows Dom Eugène Cardine's semiology: the line runs quick
and even (the *currens*), and notes grow longer only as they lead into a cadence.
This page opens when Semiological is picked in the Rhythm list.

**Space** accepts the page (as OK does); **Esc** cancels it (as Cancel does).

Every control carries its own description on hover; this page covers what the
groups mean together.

## How the lengths are made

Each note of a word is given a share, and the word's time is divided among its
notes in proportion to their shares. A plain note has a share of 1. A cadence note
with a share of 2.0 takes twice a plain note's time, and the word's other notes
become a little shorter to make room: the lengthening stays within the word.

## Tempo

**Crotchet** — how long a crotchet (quarter note) lasts, in milliseconds, from 200
to 800; 400 at start. It sets the tempo written on the melody, which is the tempo it
plays at, and the timing of the breath marks and the rests at mid-phrase cadences.
One value serves every rhythm: the same slider stands at the top of the
Pseudo-metric and Free Metric page and of the Solesmes page. Reset sets it back to
400; the presets leave it alone.

## Cadence approach

**Approach window** — how many notes, ending with the cadence note, grow longer step
by step: the first keeps a plain note's share, each later one more, up to the
cadence note's share. 1 to 6 notes; 3 at start.

The cadence note's share, one slider for each kind of cadence:

  **Final cadence** — 1.0 to 3.0; 2.0 at start.
  **Mid-phrase cadence** — a cadence inside a phrase (a mediatio); 1.0 to 2.5; 1.6 at start.
  **Reciting-tone cadence** — a cadence on the reciting tone; 1.0 to 2.0; 1.4 at start.
  **Word-level pause** — a pause inside a word, the lightest; 1.0 to 2.0; 1.3 at start.

## Mora vocis

**Lengthen the final** — ticked, the note of a final cadence is made at least as
long as **Final against the note before** asks: a multiple of the note before it,
1.0 to 3.0, 1.5 at start.

## Volpiano → Parameterized

**Blend** — how fully the shaping above is applied: 1 = full shaping, 0 = every
note of a word the same length.

## Presets

**Default** sets the start values; **Expressive** a wider window and stronger
lengthening into every cadence; **Pure Currens** the least lengthening, the line
kept almost even. A preset leaves the Crotchet slider alone.

## What this page does not show

The Semiological settings also hold a plain-note weight, an inner-note weight and
the quilisma, liquescent, oriscus and episema factors. None of them changes a
generated chant: every plain note takes the same weight, so it cancels out when a
word's time is divided; every generated note is marked as starting a new neume, so
the inner-note weight never applies; and no generated note carries the quilisma,
liquescent, oriscus or episema marks. They are kept as they are.

OK lands every value on the page; it takes effect at the next Generate and is kept
with the melody on Save Asset. The values last accepted are also kept for the next
session. Cancel leaves everything as it was.

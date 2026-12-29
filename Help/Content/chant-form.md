# Form

The Form drawer is where a chant is laid out and generated.

## Top row

The mode-tools menu, the Mode box, the Rhythm box and the time signature moved to the
top lane of the **Mode & Mode Framework** drop bar above this one on 2026-08-23; see
that bar's "?". What remains here:

- **Msrs** — how many measures the antiphon is to have. It may be left empty; the antiphon
  then has the length it comes to. See "An antiphon of a given length" below. (With the
  Solesmes and Semiological rhythms the box reads Secs, and is not read yet.)
- The **Morph. phrases** and **Fine contour** boxes were removed on 2026-11-07:
  a unit's phrases come from the genre table, and the fine phrase type
  always shapes the contour of words made by the Walker (a rising opening phrase
  ends its first word on the tenor).

## An antiphon of a given length

For a suite of one antiphon, in the Pseudo-metric or Free Metric rhythm:

1. Type the number of measures in the Msrs box.
2. Lay the antiphon out: right-click it in the structural timeline and choose Auto Complete.
   Where it is laid out already, click Generate All.

No note is made longer or shorter to reach the number. Antiphons are made until one ends in
that measure, and the Seed box shows the seed of the one kept. For another of the same length,
draw a new seed and click Generate All again.

An antiphon cannot be as short as you like: the shortest have two to five measures of 4/4,
depending on the mode. Where none has the number asked for, a box offers:

- an antiphon of a greater length, chosen from a list;
- the first measures of the next longer antiphon, from the first one forward;
- its last measures, from the last one backward;
- measures from both its ends, until they meet in the middle.

With the last three, the tree still shows the whole antiphon, the words left out included.

A change of a word, a variant, another rhythm or another time signature can change the length
afterwards. Generate All gives the antiphon its length again.

## How an antiphon is laid out

An antiphon's phrases and words are drawn, each time a new antiphon is laid out,
as often as real antiphons of its mode have them (measured in the Cantus Database's
antiphons, about fifteen thousand). A phrase ends with each cadence inside the antiphon:
a word that closes on the final, or one that closes on the reciting tone (D517 third
amendment, 2026-12-02; before, the phrases followed the marks in the transcriptions,
which are mostly where the manuscript's staff line ended).

- **Phrases and the words in each:** the number of phrases and the number of words in each
  phrase are taken together from one real antiphon of the mode, chosen at random (D517
  fourth amendment, 2026-12-07; before, each phrase's number of words was drawn on its own).
  So a long first phrase goes with a short last one as often as in real antiphons. About a
  third of antiphons have one phrase (no cadence before the last word), a third two, a fifth
  three, the rest four or more; about twelve and a half words in an antiphon in all.
- **The first word** is the opening word; **the last word** closes on the final.
- **The end of each phrase before the last** is a cadence word: it closes on the final
  about half of the time, otherwise on the reciting tone (as a Mediatio).
- **A recitation word**, which repeats the reciting tone, stands in about one antiphon in
  four; every other word is an ordinary word.

Where one phrase ends and the next begins, the piece takes a short rest, lengthens the
phrase's last note and slows into it, and shapes its loudness phrase by phrase. With the
Profile, the next phrase's first note follows on from the cadence as the real antiphons'
words do after that kind of cadence in the same mode: it repeats the cadence note about a
third of the time, and otherwise mostly moves a step.

The phrases are named Intonation (the first), Progressive (those between) and Cadential
(the last, and the only phrase of a one-phrase antiphon); with the Walker, these names
shape the contour of its words. A piece already laid out keeps its phrases and words: an
antiphon is laid out again only when its phrases are cleared, or at Generate All. Every
other kind of chant still takes its phrases from the genre table.
- **Generate All** — appears once creation has begun; draws the phrases and words of every
  chant unit again, from the seed shown. A unit with a lock in it stays as it is.
- **Tree button** — opens the 3D Navigator to visualize the structure.

## Structural timeline

The lane below the top row is the structural timeline. Once Mode and Rhythm are set (in the
Mode & Mode Framework bar above), clicking the suite rectangle begins creation; the timeline then holds the tree of the
piece — Chant Suite, Chant Units, Phrases, Words — and is where the structure is
drilled into and edited.

Above the timeline is a palette. At the suite level, the **Forms / Units** button at the left
of the lane above the palette says which palette is shown, and switches it:

- **Forms** (the start) — the forms a whole suite can take. Clicking one adds all its chant
  units.
- **Units** — the kinds of chant unit. Clicking one adds that unit.

Phrase components are placed by **dragging them onto the timeline**. The line under the
timeline is a readout, not an instruction: it is blank until something is inserted, and
then names what was inserted and where.

## Extrema Map

The Extrema Map has its own drop bar directly below this drawer — see that bar's
own "?" for details.

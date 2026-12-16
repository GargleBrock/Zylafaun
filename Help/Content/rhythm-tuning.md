# Rhythm tuning

Adjusts how chant rhythm is realized. Five groups of controls, each on its own
heading in the dialog: the **tempo**, the **Volpiano → Parameterized blend**, the
**duration rates** (per-length usage weights), **density-based clustering**, and the
**metered agogic gradient**. The page opens in one of the two pseudo-metric modes,
Pseudo-metric or Free Metric, as chosen in the Rhythm list.

Keys: **Space** accepts the page (as OK does); **Esc** cancels it.

Every control carries its own description on hover; this page covers what the
groups mean together.

## Tempo

**Crotchet** — how long a written crotchet (quarter note) lasts, in milliseconds;
400 at start. The reading at the right of the slider gives the milliseconds, and
under them the same tempo in crotchets a minute (BPM), which is shown and not set.
Every other note value follows from it by halving and doubling:

  quaver 200 ms, crotchet 400 ms, minim 800 ms, semibreve 1,600 ms, breve 3,200 ms
  (at the start value of 400)

On the Free Metric page the slider runs from 200 to 800 ms; on the Pseudo-metric page
from 290 to 800 ms (207 to 75 crotchets a minute), because the piano roll's Tempo lane
stops at 208 a minute.

It sets the tempo written on the melody, which is the tempo it plays at. It also
sets how the breath marks and the rests at mid-phrase cadences are timed: they fall
after a number of seconds sung, so with a shorter crotchet more notes come between
them.

One value serves every rhythm: the slider stands at the top of this page and of the
Solesmes and Semiological pages, and setting it on one sets it on all. It takes
effect at the next Generate and is kept with the melody on Save Asset; Reset sets it
back to 400. Opening the Pseudo-metric page when another page has set a value under
290 shows 290, and leaves that value as it was unless the slider is moved.

**Under Pseudo-metric the chant is written at twice its drawn length.** The ordinary
note is written as a crotchet, not a quaver, and every other note and every rest is
written twice as long with it (a cadence note that was a crotchet is a minim, a whole
note at the chant's end is a breve). The written crotchet lasts the Crotchet slider's
value: at 400 ms an ordinary note lasts 400 ms. Free Metric, Solesmes and Semiological
are written as drawn.

**Under Pseudo-metric an ordinary word ends on a longer note.** The last note of an
ordinary (Body) word of two notes or more is half as long again: written, a dotted
crotchet where it was a crotchet. A word ending on a cadence keeps its cadence
length, a one-note word keeps its crotchet, and recitations, mediants, terminations
and the other word kinds are as before. The word grows by a quaver, so the next word
begins off the crotchet beat until another ordinary word puts it back; more notes are
tied over the bar lines in the piano roll and the Notation. Free Metric, Solesmes and
Semiological are not changed by it.

**On the Pseudo-metric page the names are the written values.** The weights read
Quarter, Half, Whole and "Breve (final only)", the sprinkle is of eighths ("8th
amount", "Min 8th spacing"), and the quarter is the floor. The tempo slider is the
Crotchet, as on the other pages. The rest lengths in Chant Suite Properties still name
the drawn values; under Pseudo-metric each is written as the next longer value.

**Arsis / Thesis tempo** — a switch under the Crotchet slider, on the Pseudo-metric
page only (Free Metric does not show it). Its label is light teal when on and white
when off; it is on at start.

- On: the hurry through each recitation and the ritardando into each cadence, as set
  by the Arsis / Thesis sliders in Chant Suite Properties, are played through the
  tempo. The chant gets a tempo curve, shown in the piano roll's Tempo lane, and its
  crotchets keep the Crotchet slider's length on average: at 400 ms the chant takes
  as long as with the switch off, its recitations quicker and its cadences slower.
  No crotchet is quicker than 288 ms (208 a minute, the lane's top) or slower than
  800 ms (75 a minute), so near either end of the slider the curve has less room to
  move, and at 800 ms it is flat.
- Off: the chant gets no tempo curve and plays at the Crotchet slider's tempo from
  beginning to end. Its notes are written exactly as when the switch is on, and the
  Arsis / Thesis sliders stay where they are.

It takes effect at the next Generate and is kept with the melody on Save Asset; a
chant already generated keeps the tempo it was made with. Reset turns it on.

**Breathing places** — a switch under the tempo slider, on the Pseudo-metric and Free
Metric pages (on the Pseudo-metric page it stands under Arsis / Thesis tempo). Its
label is light teal when on and white when off; it is off at start (D462 second
amendment, 2026-12-07).

- On: where a phrase has gone on for a dozen notes or more with no rest and no note
  as long as a minim, the ordinary word that ends there has its last note held a
  minim, and a short rest follows. The rest is as long as the Phrase Subordinate row
  of Rest Lengths in Chant Suite Properties (written as a quaver in Pseudo-metric).
  No breathing place is made right before a phrase's last word, nor within six notes
  of the phrase's end.
- Off: no breathing places; a phrase pauses only at its cadences.

It takes effect at the next Generate and is kept with the melody on Save Asset. Reset
turns it off.

## Volpiano → Parameterized blend

Sets how far the realization moves away from the durations implied by the
Volpiano source toward durations chosen by the parameters below. At one end the
source governs; at the other the parameters do.

## Note-value weights

The relative chance of each note value. These weights are the vocabulary the
gradient draws from.

The mix is the same anywhere in the phrase. The eighth is the floor — nothing
shorter appears unless the sixteenth sprinkle is dialed in (on the Pseudo-metric
page, written: the quarter, and the eighth sprinkle). (The Phrase Ramp that
once tilted the mix toward longer values late in the phrase, and its Abrupt box,
are gone: tempo across the phrase is set in the Arsis / Thesis drawer of Chant
Suite Properties.)

Whatever the weights draw, the notes leading into a cadence never get shorter: from
eight notes before the cadence note up to it, across the join from the word before,
a note drawn shorter than the one before it is lengthened to match it. The phrase
grows by what those notes gain. How much more the approach slows is set by the
Thesis Ritardando, and how each phrase hurries by the Arsis Urgency, both in the
Arsis / Thesis drawer. Under Free Metric they act on the lengths drawn here; under
Pseudo-metric the lengths stay as drawn and they play through the tempo instead (the
melody's tempo curve).

## Cadence's last note (Pseudo-metric only)

The last note of a cadence must stand out from the notes before it (D443 nineteenth
amendment). Three cadences are read: a medial cadence (a mediatio, ending on the
reciting tone), a closing cadence inside a chant (ending on the final), and the last
note of each chant. For each, the written length of its last note must be at least

  **ratio × M + spread weight × S**

where **M** is the weighted average written length of the notes before it and **S** how
much their lengths vary (a weighted standard deviation). The notes are read back to the
previous rest, and at most the **Look-back** (2 written bars at start). Each counts by
how long ago it sounded, not by how many notes ago: fully just before the cadence note,
less farther back, nothing at the look-back's edge. **Near slope** shapes that fall: at
1 a straight line; at 0.5, the start, gentle near the cadence and steeper farther back
(a note a quarter of the look-back away counts 0.84, half way 0.63, three quarters
0.34).

The ratios start at 1.5 for a medial cadence, 1.75 for a closing cadence inside a
chant and 2 for the chant's end (the Solesmes rules double the last note of a piece);
0 turns the rule off for that cadence. The **Spread weight** starts at 1: where a long
note stands near the cadence, the last note must clear it too. A last note short of
the length is lengthened to the next written value (crotchet, dotted crotchet, minim,
dotted minim, semibreve, dotted semibreve, breve); the notes before it are never
shortened, so the chant grows by what the last notes gain (about 2% at the start
values). Example: notes of 1, 1, 2 and 2 crotchets before a last note of 3 require
3.7, so the last note becomes a semibreve.

The tempo still slows into the cadence as before; this lengthens the last note in
writing on top of it, which the seventeenth amendment had stopped for every cadence
note. Free Metric, Solesmes and Semiological keep their own rule at a phrase's end
(the last note at least twice the note before it in Free Metric, one and a half times
in Solesmes and Semiological, at start); the Free Metric page does not show this group.

## Density clustering

Groups notes by local density rather than spreading them evenly, so passages
thicken and thin instead of running at one rate.

## Metered agogic gradient

Lengthens and shortens notes against the bar grid. It is an expressive
gradient, not a change of the written values.

## Graduation and granularity (Free Metric only)

**Graduation amount** sets how much of each phrase is graduated: short runs of
notes are lengthened by small added values, and each run's additions come to
exactly one eighth, so the run returns to the eighth grid and no note is ever
shorter than an eighth.

**Granularity** sets the finest added value:

- **Sixteenth** — notes are lengthened only in pairs, each by a sixteenth.
- **Thirty-second** — also in fours, each by a thirty-second (the value before
  the list existed).
- **Sixty-fourth** — also in eights, each by a sixty-fourth.

Every Free Metric length is kept to the granularity's grid, including the
slowing into a cadence. Pseudo-metric shows neither control.

## Rests in Free Metric

Free Metric's graduated lengths loosen the meter; at each rest it is found
again. Every rest ends on a beat line, and a bar line counts as one. This holds
wherever the rest stands: after a cadence inside a phrase, after a phrase, or
between chant units.

- A rest that already ends on a beat line stays as it is.
- Otherwise the rest is lengthened to the next beat line, which is always less
  than a beat away.
- If a beat line lies behind the rest's end by a sixteenth or less, and the note
  before the rest is a crotchet or longer, the rest moves back onto that line
  instead. It keeps its length, and the note before it ends that much sooner.
- A rest set as a crotchet whose end stands less than a quaver before the bar
  line runs on to the bar line, and is never moved back.

The piece's last note is the exception: it is lengthened to the end of its
bar, so the piece ends on a bar line.

The beat is one note of the time signature's lower number — a quarter in 4/4
and 3/4 — and a dotted quarter in 6/8, 9/8 and 12/8. Breath marks (the
short rest a note gives up inside its own time) are not moved.
Pseudo-metric, Solesmes and Semiological keep every rest exactly as set.

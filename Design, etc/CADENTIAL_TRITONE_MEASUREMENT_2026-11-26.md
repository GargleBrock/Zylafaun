# The tritone at the cadence (2026-11-26)

Counterpoint thread, ruling C156 eighth amendment. Every table carries each figure's
percentage deviation from Palestrina's.

## 1. His order

His words, 2026-11-26, on the session's report that a third of Palestrina's diminished triads
lie near a cadence: "This is very important, both musically and historically, so our defaults
must bring us to Palestrina's cadential use of the tritone. And make sure it's in the
annotation data on the notes of the tritone in the cadence."

## 2. What was measured, and how

`CadentialTritoneProbe` (in the test project) reads every suspension cadence that the corpus
tool's cadence analyzer finds (not evaded, with a suspension), in Palestrina's 499 four-voice
movements and in the program's pieces, with one piece of code.

- **The penultimate moment** is the moment just before the cadence's arrival, when the
  suspension has resolved to the leading note.
- **The partner** is the note of another voice that stands a tritone from the leading note at
  that moment (with a leading note B it is an F).
- **The lowest voice** at that moment is one of: the voice that steps down to the final, the
  voice with the leading note, or another voice (named by how it goes into the arrival).

## 3. Palestrina's cadential use of the tritone (his 499 four-voice movements)

- **How often.** 3,774 suspension cadences, 7.56 a movement. At the penultimate moment the
  leading note stands a tritone from another voice in 25.1% of them: 1.9 such cadences a
  movement.
- **Which voice is lowest.** In 81.9% of the cadences that hold the tritone, the lowest sounding
  voice is the one that steps down to the final. Where that voice is the lowest (35.2% of all
  his suspension cadences), 58.4% hold the tritone; where a lowest voice leaps from the fifth
  (32.9%), 3.8% do.
- **What sounds.** In 76.0% of the cadences that hold it, the sounding notes are exactly a
  diminished triad with its third lowest (the stepping voice's note, the partner a third above
  it, the leading note).
- **How it begins and how long it lasts.** The leading note is struck while the partner already
  sounds in 57.7%; the two are struck together in 20.4%. The tritone sounds more than a
  crotchet and a minim at most in 75.6%.
- **Where the partner goes.** Down a semitone 38.9%, down a tone 15.3% (to the third of the
  close), it sounds on 26.3%, up a tone 13.1% (to the fifth).
- **By the suspension.** The 7-6 suspension (leading note's voice above the stepping voice)
  holds the tritone in 37.2% of its cadences, the 2-3 in 7.0%, the 4-3 over a leaping lowest
  voice in 3.5%.

## 4. Palestrina against the program's pieces

The program's 480 seeds (30 in each of the eight modes, by each writing technique), before the
cadence form was built and with it. The tables count SUSPENSION cadences only, and the program
stages a cadence suspension at almost no planned close (the chants its agents use move in
minims, and the planner stages the suspension only over two semibreves), so the closes the new
form writes, which have no suspension, are not counted in these tables. Their effect is in the
diminished triad's figures of section 5.

### The first writing technique (by rhythm figure first)

## The suspension cadences

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| Movements (the program: pieces) | 499 | 229 | -54% | 220 | -56% |
| Suspension cadences read | 3774 | 27 | -99% | 20 | -99% |
| Suspension cadences a movement (the program: a piece) | 7.56 | 0.12 | -98% | 0.09 | -99% |
| Semibreves a movement (the program: a piece) | 99.4 | 109.38 | +10% | 109.4 | +10% |
| Suspension cadences in 100 semibreves | 7.61 | 0.11 | -99% | 0.08 | -99% |
| Cadences with the leading note's tritone in 100 semibreves | 1.91 | 0 | -100% | 0 | -100% |
| 7-6 (the leading note's voice above the voice that steps down) | 61.9% | 63.0% | +2% | 75.0% | +21% |
| 2-3 (the leading note's voice below the voice that steps down) | 20.1% | 33.3% | +66% | 25.0% | +24% |
| 4-3 (over a lowest voice that leaps from the fifth) | 18.0% | 3.7% | -79% | 0 | -100% |

## How many voices sound at the penultimate moment

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| four voices sound | 67.4% | 100.0% | +48% | 100.0% | +48% |
| three voices sound | 30.7% | 0 | -100% | 0 | -100% |
| two voices sound | 2.0% | 0 | -100% | 0 | -100% |

## Which voice is lowest at the penultimate moment

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the voice that steps down to the final | 35.2% | 0 | -100% | 0 | -100% |
| another voice, which leaps from the fifth (down a fifth or up a fourth) | 32.9% | 55.6% | +69% | 60.0% | +82% |
| another voice, which rests | 9.2% | 0 | -100% | 0 | -100% |
| another voice, which goes up a tone | 8.0% | 0 | -100% | 0 | -100% |
| another voice, which goes up a semitone | 6.3% | 0 | -100% | 0 | -100% |
| the voice with the leading note | 3.4% | 29.6% | +780% | 25.0% | +643% |
| another voice, which sounds on | 1.4% | 0 | -100% | 0 | -100% |
| another voice, which goes down a tone | 0.9% | 3.7% | +311% | 0 | -100% |
| another voice, which goes down a third | 0.8% | 0 | -100% | 0 | -100% |
| another voice, which leaps down otherwise | 0.8% | 3.7% | +382% | 5.0% | +551% |
| another voice, which leaps up otherwise | 0.7% | 0 | -100% | 0 | -100% |
| another voice, which goes down a semitone | 0.4% | 7.4% | +1764% | 10.0% | +2416% |
| another voice, which goes up a third | 0.0% | 0 | -100% | 0 | -100% |

## The tritone at the penultimate moment (shares of the suspension cadences)

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| The leading note stands a tritone from another voice | 25.1% | 0.0% | -100% | 0.0% | -100% |
| Such cadences a movement (the program: a piece) | 1.9 | 0 | -100% | 0 | -100% |
| The sounding notes are exactly a diminished triad | 21.4% | 0.0% | -100% | 0.0% | -100% |
| Exactly a diminished triad with its third lowest | 19.6% | 0.0% | -100% | 0.0% | -100% |
| Any two voices stand a tritone apart | 28.0% | 0.0% | -100% | 0.0% | -100% |

## The leading note's tritone, by the lowest voice (share of the cadences with that lowest voice)

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the voice that steps down to the final | 58.4% | 0 | -100% | 0 | -100% |
| another voice, which leaps from the fifth (down a fifth or up a fourth) | 3.8% | 0.0% | -100% | 0.0% | -100% |
| another voice, which rests | 6.6% | 0 | -100% | 0 | -100% |
| another voice, which goes up a tone | 15.8% | 0 | -100% | 0 | -100% |
| another voice, which goes up a semitone | 5.9% | 0 | -100% | 0 | -100% |
| the voice with the leading note | 7.1% | 0.0% | -100% | 0.0% | -100% |
| another voice, which sounds on | 1.9% | 0 | -100% | 0 | -100% |
| another voice, which goes down a tone | 38.2% | 0.0% | -100% | 0 | -100% |
| another voice, which goes down a third | 0.0% | 0 | n/a | 0 | n/a |
| another voice, which leaps down otherwise | 0.0% | 0.0% | n/a | 0.0% | n/a |
| another voice, which leaps up otherwise | 0.0% | 0 | n/a | 0 | n/a |
| another voice, which goes down a semitone | 100.0% | 0.0% | -100% | 0.0% | -100% |
| another voice, which goes up a third | 100.0% | 0 | -100% | 0 | -100% |

## The leading note's tritone, by the voices sounding (share of the cadences with that many)

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| four voices sound | 26.9% | 0.0% | -100% | 0.0% | -100% |
| three voices sound | 22.6% | 0 | -100% | 0 | -100% |
| two voices sound | 0.0% | 0 | n/a | 0 | n/a |

## The leading note's tritone, by the suspension (share of the cadences of that kind)

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| 7-6 (the leading note's voice above the voice that steps down) | 37.2% | 0.0% | -100% | 0.0% | -100% |
| 2-3 (the leading note's voice below the voice that steps down) | 7.0% | 0.0% | -100% | 0.0% | -100% |
| 4-3 (over a lowest voice that leaps from the fifth) | 3.5% | 0.0% | -100% | 0 | -100% |

## Cadences with the leading note's tritone: which voice is lowest

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the voice that steps down to the final | 81.9% | 0 | -100% | 0 | -100% |
| another voice, which goes up a tone | 5.1% | 0 | -100% | 0 | -100% |
| another voice, which leaps from the fifth (down a fifth or up a fourth) | 5.0% | 0 | -100% | 0 | -100% |
| another voice, which rests | 2.4% | 0 | -100% | 0 | -100% |
| another voice, which goes down a semitone | 1.6% | 0 | -100% | 0 | -100% |
| another voice, which goes up a semitone | 1.5% | 0 | -100% | 0 | -100% |
| another voice, which goes down a tone | 1.4% | 0 | -100% | 0 | -100% |
| the voice with the leading note | 1.0% | 0 | -100% | 0 | -100% |
| another voice, which goes up a third | 0.1% | 0 | -100% | 0 | -100% |
| another voice, which sounds on | 0.1% | 0 | -100% | 0 | -100% |

## Cadences with the leading note's tritone: what sounds

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| exactly a diminished triad, its third lowest | 76.0% | 0 | -100% | 0 | -100% |
| the tritone with other notes, no complete diminished triad | 22.2% | 0 | -100% | 0 | -100% |
| exactly a diminished triad, another note lowest | 1.8% | 0 | -100% | 0 | -100% |

## Cadences with the leading note's tritone: how the tritone begins

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the leading note is struck while the partner already sounds | 57.7% | 0 | -100% | 0 | -100% |
| the partner is struck while the leading note already sounds | 21.9% | 0 | -100% | 0 | -100% |
| the two are struck together | 20.4% | 0 | -100% | 0 | -100% |

## Cadences with the leading note's tritone: how long it sounds before the arrival

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| more than a crotchet, a minim at most | 75.6% | 0 | -100% | 0 | -100% |
| a crotchet or less | 22.2% | 0 | -100% | 0 | -100% |
| longer than a minim | 2.2% | 0 | -100% | 0 | -100% |

## Cadences with the leading note's tritone: where the partner lies

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the partner lies above the leading note | 66.0% | 0 | -100% | 0 | -100% |
| the partner lies below the leading note | 34.0% | 0 | -100% | 0 | -100% |

## Cadences with the leading note's tritone: which voice holds the partner

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the partner is in a voice above the lowest note | 96.9% | 0 | -100% | 0 | -100% |
| the partner is the lowest note | 3.1% | 0 | -100% | 0 | -100% |

## Cadences with the leading note's tritone: where the partner goes at the arrival

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the partner goes down a semitone | 38.9% | 0 | -100% | 0 | -100% |
| the partner sounds on | 26.3% | 0 | -100% | 0 | -100% |
| the partner goes down a tone | 15.3% | 0 | -100% | 0 | -100% |
| the partner goes up a tone | 13.1% | 0 | -100% | 0 | -100% |
| the partner rests | 3.9% | 0 | -100% | 0 | -100% |
| the partner goes up a third | 2.3% | 0 | -100% | 0 | -100% |
| the partner leaps down otherwise | 0.1% | 0 | -100% | 0 | -100% |

## Not read

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| Cadences whose leading-note voice does not sound just before the arrival | 0 | 0 | n/a | 0 | n/a |

### The second writing technique (by length and pitch together)

## The suspension cadences

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| Movements (the program: pieces) | 499 | 236 | -53% | 235 | -53% |
| Suspension cadences read | 3774 | 653 | -83% | 646 | -83% |
| Suspension cadences a movement (the program: a piece) | 7.56 | 2.77 | -63% | 2.75 | -64% |
| Semibreves a movement (the program: a piece) | 99.4 | 109.91 | +11% | 109.84 | +11% |
| Suspension cadences in 100 semibreves | 7.61 | 2.52 | -67% | 2.5 | -67% |
| Cadences with the leading note's tritone in 100 semibreves | 1.91 | 0.34 | -82% | 0.34 | -82% |
| 7-6 (the leading note's voice above the voice that steps down) | 61.9% | 25.4% | -59% | 25.5% | -59% |
| 2-3 (the leading note's voice below the voice that steps down) | 20.1% | 19.4% | -3% | 19.2% | -5% |
| 4-3 (over a lowest voice that leaps from the fifth) | 18.0% | 55.1% | +207% | 55.3% | +208% |

## How many voices sound at the penultimate moment

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| four voices sound | 67.4% | 92.3% | +37% | 92.4% | +37% |
| three voices sound | 30.7% | 6.1% | -80% | 6.0% | -80% |
| two voices sound | 2.0% | 1.5% | -22% | 1.5% | -21% |

## Which voice is lowest at the penultimate moment

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the voice that steps down to the final | 35.2% | 11.5% | -67% | 11.5% | -67% |
| another voice, which leaps from the fifth (down a fifth or up a fourth) | 32.9% | 44.4% | +35% | 44.1% | +34% |
| another voice, which rests | 9.2% | 0.2% | -98% | 0.2% | -98% |
| another voice, which goes up a tone | 8.0% | 12.1% | +51% | 12.2% | +52% |
| another voice, which goes up a semitone | 6.3% | 3.8% | -40% | 3.9% | -39% |
| the voice with the leading note | 3.4% | 7.0% | +109% | 7.0% | +107% |
| another voice, which sounds on | 1.4% | 8.9% | +545% | 9.0% | +552% |
| another voice, which goes down a tone | 0.9% | 5.8% | +546% | 5.9% | +553% |
| another voice, which goes down a third | 0.8% | 2.5% | +189% | 2.5% | +192% |
| another voice, which leaps down otherwise | 0.8% | 0 | -100% | 0 | -100% |
| another voice, which leaps up otherwise | 0.7% | 0.8% | +11% | 0.8% | +12% |
| another voice, which goes down a semitone | 0.4% | 2.8% | +594% | 2.8% | +601% |
| another voice, which goes up a third | 0.0% | 0.3% | +1056% | 0.3% | +1068% |

## The tritone at the penultimate moment (shares of the suspension cadences)

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| The leading note stands a tritone from another voice | 25.1% | 13.6% | -46% | 13.8% | -45% |
| Such cadences a movement (the program: a piece) | 1.9 | 0.38 | -80% | 0.38 | -80% |
| The sounding notes are exactly a diminished triad | 21.4% | 2.8% | -87% | 2.8% | -87% |
| Exactly a diminished triad with its third lowest | 19.6% | 2.8% | -86% | 2.8% | -86% |
| Any two voices stand a tritone apart | 28.0% | 14.1% | -50% | 14.2% | -49% |

## The leading note's tritone, by the lowest voice (share of the cadences with that lowest voice)

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the voice that steps down to the final | 58.4% | 16.0% | -73% | 16.2% | -72% |
| another voice, which leaps from the fifth (down a fifth or up a fourth) | 3.8% | 15.2% | +301% | 15.4% | +308% |
| another voice, which rests | 6.6% | 0.0% | -100% | 0.0% | -100% |
| another voice, which goes up a tone | 15.8% | 15.2% | -4% | 15.2% | -4% |
| another voice, which goes up a semitone | 5.9% | 8.0% | +37% | 8.0% | +37% |
| the voice with the leading note | 7.1% | 0.0% | -100% | 0.0% | -100% |
| another voice, which sounds on | 1.9% | 6.9% | +259% | 6.9% | +259% |
| another voice, which goes down a tone | 38.2% | 23.7% | -38% | 23.7% | -38% |
| another voice, which goes down a third | 0.0% | 0.0% | n/a | 0.0% | n/a |
| another voice, which leaps down otherwise | 0.0% | 0 | n/a | 0 | n/a |
| another voice, which leaps up otherwise | 0.0% | 0.0% | n/a | 0.0% | n/a |
| another voice, which goes down a semitone | 100.0% | 33.3% | -67% | 33.3% | -67% |
| another voice, which goes up a third | 100.0% | 0.0% | -100% | 0.0% | -100% |

## The leading note's tritone, by the voices sounding (share of the cadences with that many)

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| four voices sound | 26.9% | 14.6% | -46% | 14.7% | -45% |
| three voices sound | 22.6% | 2.5% | -89% | 2.6% | -89% |
| two voices sound | 0.0% | 0.0% | n/a | 0.0% | n/a |

## The leading note's tritone, by the suspension (share of the cadences of that kind)

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| 7-6 (the leading note's voice above the voice that steps down) | 37.2% | 14.5% | -61% | 14.5% | -61% |
| 2-3 (the leading note's voice below the voice that steps down) | 7.0% | 3.9% | -44% | 4.0% | -42% |
| 4-3 (over a lowest voice that leaps from the fifth) | 3.5% | 16.7% | +371% | 16.8% | +375% |

## Cadences with the leading note's tritone: which voice is lowest

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the voice that steps down to the final | 81.9% | 13.5% | -84% | 13.5% | -84% |
| another voice, which goes up a tone | 5.1% | 13.5% | +166% | 13.5% | +166% |
| another voice, which leaps from the fifth (down a fifth or up a fourth) | 5.0% | 49.4% | +895% | 49.4% | +895% |
| another voice, which rests | 2.4% | 0 | -100% | 0 | -100% |
| another voice, which goes down a semitone | 1.6% | 6.7% | +325% | 6.7% | +325% |
| another voice, which goes up a semitone | 1.5% | 2.2% | +52% | 2.2% | +52% |
| another voice, which goes down a tone | 1.4% | 10.1% | +636% | 10.1% | +636% |
| the voice with the leading note | 1.0% | 0 | -100% | 0 | -100% |
| another voice, which goes up a third | 0.1% | 0 | -100% | 0 | -100% |
| another voice, which sounds on | 0.1% | 4.5% | +4152% | 4.5% | +4152% |

## Cadences with the leading note's tritone: what sounds

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| exactly a diminished triad, its third lowest | 76.0% | 18.0% | -76% | 18.0% | -76% |
| the tritone with other notes, no complete diminished triad | 22.2% | 82.0% | +269% | 82.0% | +269% |
| exactly a diminished triad, another note lowest | 1.8% | 0 | -100% | 0 | -100% |

## Cadences with the leading note's tritone: how the tritone begins

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the leading note is struck while the partner already sounds | 57.7% | 9.0% | -84% | 9.0% | -84% |
| the partner is struck while the leading note already sounds | 21.9% | 80.9% | +270% | 80.9% | +270% |
| the two are struck together | 20.4% | 10.1% | -50% | 10.1% | -50% |

## Cadences with the leading note's tritone: how long it sounds before the arrival

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| more than a crotchet, a minim at most | 75.6% | 14.6% | -81% | 14.6% | -81% |
| a crotchet or less | 22.2% | 85.4% | +285% | 85.4% | +285% |
| longer than a minim | 2.2% | 0 | -100% | 0 | -100% |

## Cadences with the leading note's tritone: where the partner lies

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the partner lies above the leading note | 66.0% | 5.6% | -91% | 5.6% | -91% |
| the partner lies below the leading note | 34.0% | 94.4% | +177% | 94.4% | +177% |

## Cadences with the leading note's tritone: which voice holds the partner

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the partner is in a voice above the lowest note | 96.9% | 78.7% | -19% | 78.7% | -19% |
| the partner is the lowest note | 3.1% | 21.3% | +596% | 21.3% | +596% |

## Cadences with the leading note's tritone: where the partner goes at the arrival

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| the partner goes down a semitone | 38.9% | 40.4% | +4% | 40.4% | +4% |
| the partner sounds on | 26.3% | 3.4% | -87% | 3.4% | -87% |
| the partner goes down a tone | 15.3% | 27.0% | +76% | 27.0% | +76% |
| the partner goes up a tone | 13.1% | 28.1% | +114% | 28.1% | +114% |
| the partner rests | 3.9% | 0 | -100% | 0 | -100% |
| the partner goes up a third | 2.3% | 0 | -100% | 0 | -100% |
| the partner leaps down otherwise | 0.1% | 0 | -100% | 0 | -100% |
| the partner goes up a semitone | 0 | 1.1% | n/a | 1.1% | n/a |

## Not read

| Figure | Palestrina | before | deviation | with the cadence form | deviation |
|---|---|---|---|---|---|
| Cadences whose leading-note voice does not sound just before the arrival | 0 | 0 | n/a | 0 | n/a |

## 5. What was built, and what it changes in the diminished triad's figures

**The cadence form.** At a close inside the piece that qualifies, the cadence plan is rewritten
(`CadencePlanner.PlanLeadingNoteTritones`): every written voice below the chant is silent
through the chant's last two notes of the phrase, so the chant is the lowest voice and its
step down a tone is the lowest voice's; one voice above the chant, other than the voice with
the leading note, holds the fourth degree above the closing tone through the chant's note
before its last (the partner), then goes down to the third of the close (four times in five)
or up to its fifth. A close qualifies when the chant sounds and steps down a tone onto its
last note, the leading note lies a semitone under the closing tone and is struck on the weak
minim for a minim, the close is not evaded, and it is not the piece's last. The share of the
qualifying closes that take the form is the style's value "Leading note tritone share"
(`CadenceProfile.LeadingNoteTritoneShare`), shipped 1.

**The annotation.** The leading note of every planned cadence that was written as planned, and
every written note that sounds a tritone from it while it sounds, carry the dissonance
treatment "tritone of the cadence" (`DissonanceRole.CadentialTritone`), shown on the
Annotations tab of the note's Event Properties window.

**The same 480 seeds, all eight modes, the first writing technique** (the switch
"Diminished triads admitted" off / the seventh amendment's values / with the cadence form;
Palestrina's figure and the last column's deviation from it in brackets):

| Figure | Palestrina | off | seventh amendment | with the cadence form | deviation |
|---|---|---|---|---|---|
| Mean gap from his figure, in points (25 figures) | | 11.3 | 8.2 | 7.9 | |
| Pieces written of 240 | | 229 | 229 | 220 | |
| Diminished triads a piece (Palestrina: a movement) | 5.44 | 0.3 | 1.37 | 1.87 | -66% |
| Diminished triads, share of the time complete triads sound | 4.4% | 0.2% | 0.8% | 1.5% | -66% |
| It begins on a weak minim (third lowest) | 65.7% | 27.9% | 36.1% | 58.3% | -11% |
| The B goes up a semitone | 78.5% | 47.1% | 74.7% | 83.7% | +7% |
| The B goes down a tone | 16.2% | 33.8% | 21.5% | 12.4% | -23% |
| The lowest note goes down a tone | 60.8% | 29.4% | 51.9% | 71.3% | +17% |
| The D minor triad follows | 10.3% | 13.2% | 16.6% | 9.5% | -8% |
| The C major triad follows | 28.7% | 4.4% | 11.2% | 8.3% | -71% |
| C with E above it, two notes, follows | 17.9% | 8.8% | 31.3% | 41.4% | +131% |
| Its tritone: both leave together, the lower falling and the upper rising | 10.6% | 11.5% | 16.3% | 30.9% | +192% |

**By mode, the first technique** (mean gap, the seventh amendment's values to the cadence
form; diminished triads a piece): Dorian 10.9 to 7.8 (1.33 to 1.87); Hypodorian 7.6 to 7.3
(2.21 to 2.32); Phrygian 11.0 to 10.1 (1.04 to 1.11); Hypophrygian 12.9 to 12.2 (0.57 to
0.6); Lydian 7.9 to 11.1 (1.21 to 2.28); Hypolydian 6.6 to 8.6 (1.3 to 2.03); Mixolydian 14.3
to 9.7 (2.42 to 3.32); Hypomixolydian 11.9 to 9.5 (0.96 to 1.82). The gap falls in six modes
and rises in Lydian and Hypolydian.

**The second writing technique** is unchanged in every figure (mean gap 10.5, 1.23
diminished triads a piece): no close of this kind is planned there.

## 6. Limits

- **Palestrina's cadential tritone stands at SUSPENSION cadences, and the program writes almost
  none by the first technique**: 0.09 a piece against his 7.56 a movement (2.75 by the
  second). The planner stages a cadence suspension only over two semibreves of the chant, and
  the chants in use move in minims. So the new closes hold the leading note's tritone without
  the suspension before it, and the tables of section 4 do not count them.
- **The second writing technique is not reached**: no cadence plans arrive at the point where
  the form is planned.
- **The count is still short**: 1.87 diminished triads a piece against 5.44.
- **Pieces written fall from 229 to 220 of 240** within the test's 60 seconds a piece.
- **The partner lies below the leading note** in the program's closes of this kind (the
  leading note is in the top voice); in Palestrina it lies above in 66.0%. That is why "the
  lower falling and the upper rising" stands at 30.9% against his 10.6%.
- **The arrival has three voices** (the voices below the chant are silent), so the complete C
  major triad follows less often than before (8.3% against 11.2%; Palestrina 28.7%) and C with
  E alone more often.
- **Lydian and Hypolydian** stand farther from Palestrina with the form than without it.
- **The share is one value for all modes**; it is not yet fitted mode by mode.
- **A tritone note in the chant itself is not annotated** (the program does not write the
  chant's notes); in the closes built here the chant holds neither note of the tritone.
- **The partner "sounds on"** into the arrival in 26.3% of Palestrina's cadences; not built.

## 7. How to reproduce

- **Measure**: `CadentialTritoneProbe` with CADENCE_TRITONE_OUT (the report file),
  CADENCE_TRITONE_CORPUS (the corpus folder) and CADENCE_TRITONE_SETS (label=path;label=path,
  the pieces as `SilentFrameProbe` dumps them); MEASURE_CORPUS_MODE and MEASURE_CORPUS_AMBITUS
  keep one mode.
- **Compose without the form**: SILENT_FRAME_STYLE_SET=`CadenceProfile/LeadingNoteTritoneShare=0`.
- **What became of each close**: `SilentFrameProbe` writes, beside its report, a file ending
  `-tritone-closes.txt` that counts the closes planned with the form and, for the others, why
  not.

## 8. Note lengths at the suspension cadence (added 2026-11-27)

Measured for the question put at the end of the eighth amendment: shall the program stage the
cadence's suspension where the chant moves in minims? Same probe (new tables "Note lengths"),
Palestrina's 499 four-voice movements against the shipped sets of the eighth amendment (480
seeds, eight modes). "The stepping voice" is the voice that steps down to the final; in the
program it is usually the chant.

| Figure | Palestrina | first technique | deviation | second technique | deviation |
|---|---|---|---|---|---|
| Suspension cadences with a stepping voice | 3096 | 20 | -99% | 289 | -91% |
| Stepping voice's note before the final: a semibreve | 94.8% | 0 | -100% | 59.2% | -38% |
| ... longer than a semibreve | 5.0% | 0 | -100% | 8.7% | +72% |
| ... a minim or shorter | 0.1% | 100.0% | +103100% | 21.8% | +22397% |
| ... more than a minim, less than a semibreve | 0.0% | 0 | -100% | 10.4% | n/a |
| Its note before that: a minim or shorter | 75.4% | 85.0% | +13% | 27.7% | -63% |
| ... a semibreve or longer | 23.9% | 5.0% | -79% | 63.6% | +166% |
| Both last notes a semibreve or longer (the planner's present condition) | 23.9% | 0 | -100% | 43.6% | +82% |
| The dissonance sounds a minim (more than a crotchet) | 91.4% | 0 | -100% | 86.4% | -5% |
| The dissonance sounds a crotchet or less | 8.5% | 100.0% | +1079% | 13.2% | +55% |

What it says:

- **Palestrina never stages the cadence's suspension over a minim.** The stepping voice holds
  its note before the final a semibreve or longer in 99.8% of his suspension cadences (4 of
  3,096 shorter). Staging the suspension over the chant's minims would write a crotchet
  dissonance over a minim: a form he all but never uses. The program's first technique writes
  exactly that in all 20 of its suspension cadences.
- **The planner's present condition is stricter than his.** It asks for the chant's last TWO
  notes before the close to be a semibreve or longer; Palestrina's stepping voice has that in
  23.9%. In 76.0% only the note before the final is that long, and the note before it is a
  minim (54.1%) or a crotchet (21.3%).
- **So the form his figures point to** is the chant's note before its last held a semibreve at
  a planned close, the note before that left as it is. With the chants in use moving in minims
  that means lengthening one chant note at each such close: a change to the given voice's
  rhythm (its pitches kept), which is his to rule.

CORRECTION (section 9): the chants in use move mostly in crotchets, not in minims.

## 9. The chant's note lengthened for the suspension (2026-11-27, C156 ninth amendment)

His words on section 8's finding: "yes, lengthen it and stage the suspension if that's
consistent with practice."

### 9.1 Two more measurements of Palestrina's practice (his 3,774 suspension cadences)

| Figure | Palestrina |
|---|---|
| The dissonance begins at the start of a semibreve | 98.1% |
| ... at the semibreve's second minim | 1.8% |
| ... off the minim beat | 0.1% |
| The suspended note sounds a minim before it becomes the dissonance (its preparation) | 68.3% |
| ... more than a minim, less than a semibreve | 29.1% |
| ... a semibreve or longer | 2.4% |
| ... a crotchet or less | 0.2% |

### 9.2 What was built

At a close inside the piece where the sung chant lands on the mode's final and the pitches
allow the suspension (the planner's own test), the chant's note before its last is held a
semibreve, and the later notes move later by the time added. "Consistent with practice" is
read as a condition on each close: the note is lengthened only where it already begins a
semibreve (so the dissonance falls where his does) and the note before it runs into it and is
a whole number of minims (so the preparation lasts a minim or more). The closes are taken in
order, each judged where it stands after the lengthenings before it. The planner stages the
suspension there; where the chant's note before is one minim, the voice above holds its
preparation over the whole of it. Style value "Chant lengthened for the suspension" (group
Cadence profile), shipped yes. The lengthened note's "Relation to source" reads "lengthened
for the cadence's suspension".

It acts where the chant is sung as the cantus firmus and the piece takes the melody's own
length (the Studio's Audit; the test program). A span in a score keeps its length; the second
writing technique does not sing the chant.

### 9.3 The program with the switch off and on (first technique, 240 seeds, eight modes)

| Figure | Palestrina | switch off | deviation | switch on | deviation |
|---|---|---|---|---|---|
| Pieces written of 240 (Palestrina: movements) | 499 | 220 |  | 218 |  |
| Suspension cadences a piece (Palestrina: a movement) | 7.56 | 0.10 | -99% | 0.51 | -93% |
| Suspension cadences in 100 semibreves | 7.61 | 0.10 | -99% | 0.46 | -94% |
| Cadences with the leading note's tritone in 100 semibreves | 1.91 | 0 | -100% | 0.20 | -90% |
| Semibreves a piece (Palestrina: a movement) | 99.4 | 109.57 | +10% | 109.94 | +11% |
| The dissonance sounds a minim (more than a crotchet) | 91.4% | 0 | -100% | 92.8% | +2% |
| The dissonance sounds a crotchet or less | 8.5% | 100.0% | +1079% | 7.2% | -15% |
| The dissonance begins at the start of a semibreve | 98.1% | 100.0% | +2% | 100.0% | +2% |
| The preparation sounds a minim | 68.3% | 26.1% | -62% | 79.3% | +16% |
| The preparation sounds a crotchet or less | 0.2% | 69.6% | +43657% | 3.6% | +2167% |
| The stepping voice's note before the final: a semibreve | 94.8% | 0 | -100% | 90.8% | -4% |
| ... a minim at most | 0.1% | 100.0% | +103100% | 9.2% | +9390% |
| 7-6 suspension | 61.9% | 60.9% | -2% | 69.4% | +12% |
| 2-3 suspension | 20.1% | 30.4% | +51% | 9.0% | -55% |
| 4-3 suspension | 18.0% | 8.7% | -52% | 21.6% | +20% |
| Four voices sound just before the arrival | 67.4% | 100.0% | +48% | 28.8% | -57% |
| The leading note stands a tritone from another voice | 25.1% | 0 | -100% | 42.3% | +69% |
| Diminished triads a piece | 5.44 | 1.91 | -65% | 2.07 | -62% |
| Mean distance from Palestrina, 25 figures of the diminished triad's manner (points) | 0 | 7.7 |  | 8.1 |  |

The manner of the suspension cadences the program writes is now close to his (the length of
the dissonance, its place, the preparation, the length of the note it is sung against). The
count is not: 0.51 a piece against 7.56 a movement.

### 9.4 Why the count stays low

The sung chant's note lengths in the pieces: crotchet 74.6%, minim 18.8%, dotted minim 3.1%,
semibreve 2.2%, longer 1.3%. Its closes inside the piece, counted in the 224 pieces of a
switch-off set (the chant's last three notes of each phrase):

| Closes inside the piece | Count | A piece |
|---|---|---|
| The chant lands on the mode's final | 2,818 | 12.58 |
| ... of them, the pitches allow the suspension | 1,332 | 5.95 |
| ... of them, the note before the last begins a semibreve and a whole number of minims stands before it (lengthened as built) | 162 | 0.72 |
| ... of them, reachable if the note before it is re-timed too (to a minim or a semibreve, so that the note before the last begins a semibreve) | 680 | 3.04 |

Not candidates by pitch: the chant comes down a semitone onto the final (378); the suspended
note would be consonant with the chant's note (845); its preparation would be dissonant (263).
Among the 1,332 candidates the chant's note before its last begins on the first, second,
third and fourth crotchet of the semibreve about equally (307, 324, 357, 344), and the note
before it is a crotchet in 596 and a minim in 736: the chant has no fixed place in the bar at
its closes, which is what keeps the rule as built to one candidate in eight.

With the switch on, 165 chant notes were lengthened in 218 pieces (0.76 a piece), every one
beginning a semibreve, and the suspension cadences read rose by 0.41 a piece: a little over
half of the lengthened closes come out as a suspension cadence the analyzer reads (the others
were evaded, dropped against the notes that sound, or given up by the search; not separated).

### 9.5 Limits

- The count: 0.51 a piece against 7.56 a movement (section 9.4).
- The leading note's tritone stands in 42.3% of the program's suspension cadences against his
  25.1%: the eighth amendment's share (1) was fitted when the program wrote almost no
  suspension cadence, and is not refitted here.
- Three voices sound just before the arrival in 71% (his 31%): at these closes the eighth
  amendment silences the voice below the chant.
- The mean distance of the diminished triad's manner moved from 7.7 to 8.1 points (two
  different sets of pieces; 220 and 218 written).
- Each lengthening moves the rest of the chant a minim later against the bar lines.
- The second writing technique is unchanged.

### 9.6 How the sets were composed

All eight modes in one pool of 30 pieces at a time (`SilentFrameProbe`, SILENT_FRAME_MODES),
60 seconds a piece; SILENT_FRAME_STYLE_SET=`CadenceProfile/ChantLengthenedForTheSuspension=no`
for the switch-off set. A first pair of sets composed mode by mode (224 and 224 pieces) showed
a fault in the step, since repaired: a lengthening moved the later closes a minim, and 41 of
159 lengthened notes no longer began a semibreve.

## 10. The chant's note before it lengthened as well: an experiment on its own switch (2026-11-27, C156 tenth amendment)

His words on section 9's count (0.72 of 5.95 closes a piece reached; 3.04 with the note
before re-timed): "yes, build it on its own switch and measure".

### 10.1 What was built

Style value "Chant note before also lengthened for the suspension" (group Cadence profile),
off as shipped, read only while "Chant lengthened for the suspension" is yes. Where the
pitches allow the suspension but the chant's note before its last does not begin a semibreve,
the chant's note before THAT one is lengthened by the one to three crotchets that bring the
next note to the start of a semibreve, but only where it thereby becomes a minim or a
semibreve (a crotchet to a minim, +1; a crotchet to a semibreve, +3; a minim to a semibreve,
+2). Then the note before the last is held a semibreve as in section 9. The later notes move
later by the time added. The lengthened note's "Relation to source" reads "lengthened to
bring the cadence's suspension to a bar's start". Checked first: the chant's phrases begin on
the first, second, third and fourth crotchet of the semibreve in 30, 23, 24 and 22% (3,966
phrases), and its notes of a minim or longer on each in 25 to 26%, so the chant holds no place
in the bar that a move by an odd number of crotchets would undo.

### 10.2 The three settings (first technique, 240 seeds, eight modes, all composed in one pool)

| Figure | Palestrina | both off | deviation | first on | deviation | both on | deviation |
|---|---|---|---|---|---|---|---|
| Pieces written of 240 (Palestrina: movements) | 499 | 216 |  | 215 |  | 209 |  |
| Chant notes held a semibreve for the suspension, a piece | n/a | 0 |  | 0.76 |  | 2.76 |  |
| Suspension cadences a piece (Palestrina: a movement) | 7.56 | 0.11 | -99% | 0.51 | -93% | 2.27 | -70% |
| Suspension cadences in 100 semibreves | 7.61 | 0.10 | -99% | 0.47 | -94% | 2.03 | -73% |
| Cadences with the leading note's tritone in 100 semibreves | 1.91 | 0 | -100% | 0.20 | -90% | 1.17 | -38% |
| Semibreves a piece (Palestrina: a movement) | 99.4 | 109.61 | +10% | 109.91 | +11% | 112.11 | +13% |
| The dissonance sounds a minim (more than a crotchet) | 91.4% | 0 | -100% | 92.7% | +1% | 97.9% | +7% |
| The dissonance begins at the start of a semibreve | 98.1% | 100.0% | +2% | 100.0% | +2% | 100.0% | +2% |
| The preparation sounds a minim | 68.3% | 26.1% | -62% | 79.1% | +16% | 75.6% | +11% |
| The preparation sounds a crotchet or less | 0.2% | 69.6% | +43657% | 3.6% | +2187% | 1.1% | +562% |
| The stepping voice's note before the final: a semibreve | 94.8% | 0 | -100% | 90.8% | -4% | 97.7% | +3% |
| Its note before that: a minim | 54.1% | 76.2% | +41% | 81.6% | +51% | 37.8% | -30% |
| ... a semibreve | 21.1% | 0 | -100% | 0 | -100% | 43.2% | +105% |
| ... a crotchet or less | 21.3% | 9.5% | -55% | 5.7% | -73% | 4.6% | -78% |
| 7-6 suspension | 61.9% | 60.9% | -2% | 70.0% | +13% | 78.1% | +26% |
| 2-3 suspension | 20.1% | 30.4% | +51% | 9.1% | -55% | 3.8% | -81% |
| 4-3 suspension | 18.0% | 8.7% | -52% | 20.9% | +16% | 18.1% | +1% |
| Four voices sound just before the arrival | 67.4% | 100.0% | +48% | 28.2% | -58% | 20.0% | -70% |
| The leading note stands a tritone from another voice (share of the suspension cadences) | 25.1% | 0 | -100% | 42.7% | +70% | 57.9% | +131% |
| Diminished triads a piece | 5.44 | 1.87 | -66% | 2.07 | -62% | 2.87 | -47% |
| Tritones between two voices a piece | 14.35 | 2.77 | -81% | 2.87 | -80% | 3.72 | -74% |
| Mean distance from Palestrina, 25 figures of the diminished triad's manner (points) | n/a | 7.7 |  | 8.5 |  | 9.9 |  |

### 10.3 What it says

- **The count moves a long way**: 0.11 to 2.27 suspension cadences a piece (his 7.56), and the
  cadences that hold the leading note's tritone from none to 1.17 in 100 semibreves (his 1.91).
  577 chant notes were held a semibreve in 209 pieces, every one beginning a bar; the note
  before them is a minim in 283 and a semibreve in 294. About four in five of those closes
  come out as a suspension cadence the analyzer reads (with the first switch alone, a little
  over half).
- **The suspension's own manner holds**: the dissonance a minim, at the start of a semibreve,
  prepared for a minim, against a semibreve.
- **What it costs.** Seven fewer pieces of 240 are written within the 60 seconds (216 to 209).
  The piece is 2.3% longer. The stepping voice's note before its semibreve is now a semibreve
  twice as often as his (43.2% against 21.1%) and a minim less often (37.8% against 54.1%).
  The diminished triad's manner stands farther from his (7.7 to 9.9 points), because the
  eighth amendment's close (the voice below the chant silent, the tritone over the chant's
  step) now comes at 57.9% of the program's suspension cadences against his 25.1%, and three
  voices sound just before the arrival in 80% against his 30.7%. That share was fitted when the
  program wrote almost no suspension cadence, and is the next thing to fit.
- **Still short of his count**: of the 5.95 closes a piece where the pitches allow the
  suspension, 2.76 are reached; the rest would need the note before made some other length (a
  dotted minim, a semibreve and a crotchet), or a crotchet before a note that already begins a
  bar; and his cadences fall on other degrees than the final, where the program grades no close
  as full (C139).

Sets: r-off (both off), q-on2 (first on), r-both (both on), in the scratchpad of session
e3209c4d; reports tenth.md and r-scorecard.txt there.

### 10.4 The eighth amendment's share fitted again with the experiment on (not shipped)

"Leading note tritone share" (shipped 1) with both switches on; first technique, 240 seeds,
eight modes, one pool:

| Figure | Palestrina | share 0.25 | deviation | share 0.375 | deviation | share 0.5 | deviation | share 0.75 | deviation | share 1 | deviation |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Pieces written of 240 | n/a | 202 |  | 200 |  | 201 |  | 199 |  | 209 |  |
| Suspension cadences a piece | 7.56 | 2.14 | -72% | 2.16 | -71% | 2.19 | -71% | 2.24 | -70% | 2.27 | -70% |
| The leading note's tritone, share of the suspension cadences | 25.1% | 17.1% | -32% | 25.7% | +3% | 33.2% | +32% | 46.9% | +87% | 57.9% | +131% |
| Four voices sound just before the arrival | 67.4% | 78.5% | +17% | 67.1% | 0% | 57.5% | -15% | 37.7% | -44% | 20.0% | -70% |
| Cadences with the leading note's tritone in 100 semibreves | 1.91 | 0.33 | -83% | 0.50 | -74% | 0.65 | -66% | 0.94 | -51% | 1.17 | -38% |
| Diminished triads a piece | 5.44 | 1.81 | -67% | 2.07 | -62% | 2.30 | -58% | 2.55 | -53% | 2.87 | -47% |
| Mean distance, 25 figures of the diminished triad's manner (points) | n/a | 7.5 |  | 8.3 |  | 8.2 |  | 8.7 |  | 9.9 |  |

At 0.375 the two proportions stand at his: the tritone at 25.7% of the suspension cadences
(25.1%) and four voices sounding just before the arrival in 67.1% (67.4%). The counts that
depend on how many suspension cadences there are (the tritone cadences in 100 semibreves, the
diminished triads a piece) stand lower than at 1, and rise with the cadence count, not with
the share. With both off the distance is 7.7 and 216 pieces are written; so the experiment
with the share at 0.375 costs 16 pieces of 240 within the 60 seconds and 0.6 points of the
diminished triad's manner, for 2.16 suspension cadences a piece against 0.11.

The share is NOT changed in the style: at 0.375 with the experiment off, the eighth
amendment's closes would fall to three in eight for no gain. It belongs with the experiment:
if the experiment ships on, the share ships 0.375.

Sets s-025, s-0375, s-05, s-075 (and r-both for share 1) in the same scratchpad.

## 11. Where the missing cadences are, and two more experiments (2026-11-27, C156 eleventh amendment)

His words on section 10's figures: "not yet. Can we get any closer to Palestrina's numbers,
where they're so far off?" (The tenth amendment's experiment stays off as shipped.)

### 11.1 Palestrina's suspension cadences by the degree they fall on, against the program's

The probe's new tables: the degree above the piece's final (the lowest tone of its last
sonority) on which each suspension cadence arrives, and the closes whose stepping voice comes
down a semitone. The program: the tenth amendment's experiment on, the share at 0.375.

| Figure | Palestrina | the program | deviation |
|---|---|---|---|
| Suspension cadences a movement (the program: a piece) | 7.56 | 2.16 | -71% |
| ... on the final | 3.11 | 2.14 | -31% |
| ... on another degree | 4.45 | 0.03 | -99% |
| Share on the final | 41.1% | 98.8% | +141% |
| Share on the fifth | 24.4% | 0.7% | -97% |
| Share on the fourth | 14.6% | 0 | -100% |
| Share on the third | 6.6% | 0 | -100% |
| Share on the second | 5.0% | 0.2% | -95% |
| Share on the sixth | 4.5% | 0.2% | -95% |
| Share on the seventh | 3.8% | 0 | -100% |
| The stepping voice comes down a semitone (share of the cadences with a stepping voice) | 16.8% | 0.3% | -98% |
| ... such cadences a movement | 1.04 | 0.01 | -100% |

So the count on the final was already two thirds of his, and the gap was two things: no
suspension cadence on any other degree (ruling C139 makes a close inside the piece full only
where the chant lands on the final), and none where the chant comes down a semitone (the
planner staged no suspension at the Phrygian close), which left the two Phrygian modes at
0.67 and 0.48 a piece against his 6.00 and 7.07.

The chant's phrase ends inside the piece, a piece (216 pieces): on the final 12.58, the fifth
1.85, the fourth 1.07, the third 0.96, the sixth 0.50, the second 0.03, the seventh 0.02.

### 11.2 The two experiments (each on its own switch, off as shipped)

- "Suspension at the Phrygian close": the suspension staged where the chant comes down a
  semitone onto its last note of the phrase; the voice above falls and rises a whole tone.
- "Suspension cadences on other degrees": the suspension staged at a close inside the piece
  where the chant's phrase ends on a degree other than the final; where it is staged the close
  is full and not evaded; every other such close stays as C139 has it.

First technique, 240 seeds, eight modes, one pool; all four sets with the tenth amendment's
experiment on and the share at 0.375:

| Figure | Palestrina | before | deviation | Phrygian close on | deviation | other degrees on | deviation | both on | deviation |
|---|---|---|---|---|---|---|---|---|---|
| Pieces written of 240 | n/a | 200 |  | 207 |  | 209 |  | 207 |  |
| Suspension cadences a piece | 7.56 | 2.16 | -71% | 2.70 | -64% | 2.63 | -65% | 3.22 | -57% |
| ... on the final | 3.11 | 2.14 | -31% | 2.68 | -14% | 2.11 | -32% | 2.64 | -15% |
| ... on another degree | 4.45 | 0.03 | -99% | 0.02 | -99% | 0.52 | -88% | 0.57 | -87% |
| Suspension cadences in 100 semibreves | 7.61 | 1.93 | -75% | 2.40 | -68% | 2.32 | -69% | 2.83 | -63% |
| The stepping voice comes down a semitone | 16.8% | 0.3% | -98% | 24.1% | +43% | 0.7% | -96% | 20.8% | +24% |
| The leading note's tritone, share of the suspension cadences | 25.1% | 25.7% | +3% | 20.2% | -19% | 24.6% | -2% | 20.0% | -20% |
| Four voices sound just before the arrival | 67.4% | 67.1% | 0% | 74.2% | +10% | 69.0% | +2% | 74.9% | +11% |
| The dissonance sounds a minim | 91.4% | 98.8% | +8% | 99.1% | +8% | 98.9% | +8% | 99.4% | +9% |
| Diminished triads a piece | 5.44 | 2.07 | -62% | n/a |  | n/a |  | 2.13 | -61% |
| Mean distance, 25 figures of the diminished triad's manner (points) | n/a | 8.3 |  | n/a |  | n/a |  | 9.2 |  |

Mode by mode, both on (each mode's pieces against his movements of that mode):

| Mode | Palestrina, a movement | before, a piece | deviation | both on, a piece | deviation | his on the final | both on: on the final | his on another degree | both on: on another degree |
|---|---|---|---|---|---|---|---|---|---|
| Dorian | 8.78 | 2.78 | -68% | 2.79 | -68% | 3.36 | 2.54 | 5.42 | 0.25 |
| Hypodorian | 8.00 | 2.75 | -66% | 3.63 | -55% | 3.15 | 2.63 | 4.85 | 1.00 |
| Phrygian | 6.00 | 0.67 | -89% | 3.54 | -41% | 1.76 | 3.00 | 4.24 | 0.54 |
| Hypophrygian | 7.07 | 0.48 | -93% | 2.42 | -66% | 1.36 | 2.13 | 5.71 | 0.29 |
| Lydian | 7.87 | 2.55 | -68% | 3.76 | -52% | 3.20 | 2.52 | 4.67 | 1.24 |
| Hypolydian | 7.81 | 2.85 | -63% | 3.17 | -59% | 3.71 | 2.93 | 4.10 | 0.24 |
| Mixolydian | 6.99 | 2.83 | -60% | 3.35 | -52% | 2.99 | 2.74 | 4.00 | 0.61 |
| Hypomixolydian | 6.89 | 2.50 | -64% | 3.03 | -56% | 3.64 | 2.59 | 3.25 | 0.45 |
| all | 7.56 | 2.16 | -71% | 3.22 | -57% | 3.11 | 2.64 | 4.45 | 0.57 |

### 11.3 What it says

- **On the final the program now stands at his count**: 2.64 a piece against 3.11 (-15%). The
  Phrygian close closes the two Phrygian modes' gap (0.67 to 3.54 and 0.48 to 2.42), and
  overshoots there: in the Phrygian mode 3.00 on the final against his 1.76, the semitone
  close in 82% of them against his 36%.
- **On the other degrees the experiment reaches little**: 0.57 a piece against 4.45. The
  chant ends a phrase on another degree only 4.4 times a piece, and one in eight of those
  becomes a suspension cadence. His cadences on the fifth, the fourth and the rest are not at a
  cantus firmus's phrase ends: they are made between two written voices in the course of the
  points of imitation.
- **So what is left (4 of his 7.56) cannot come from the chant's phrase ends.** It needs
  suspension cadences between two written voices inside the chant's phrases: a new structure,
  his to rule.
- Costs: the diminished triad's manner 8.3 to 9.2 points; pieces written 200 to 207.

Sets: s-0375 (before), t-phr, t-deg, t-all; reports eleventh.md, bymode2-table.md,
t-scorecard.txt in the scratchpad of session e3209c4d.

## 12. What followed (2026-11-28)

The other voices at Palestrina's suspension cadences and the places the program's chants
offer were measured, and a design made from them:
`CADENCES_BETWEEN_TWO_WRITTEN_VOICES_DESIGN_2026-11-28.md`. Its main finding corrects the
last point of 11.3: the missing cadences need not stand inside the chant's phrases. At about
4 of the chant's phrase ends a piece that now carry no suspension cadence, two written voices
can make one while the chant holds another tone of it. That was built as an experiment the
same day (ruling C156 twelfth amendment) and measured: 3.22 to 3.45 suspension cadences a
piece. Section 10 of that document holds the tables and the three reasons it adds so little.

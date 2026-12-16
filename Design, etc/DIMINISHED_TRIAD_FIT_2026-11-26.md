# The diminished triad fitted to Palestrina's (2026-11-26)

Counterpoint thread, ruling C156 seventh amendment. The figures are those of the probes named
in section 8; every table carries each figure's percentage deviation from Palestrina's.

## 1. What was asked

His words, 2026-11-26: "the rule I proposed was strictly an experiment. I'm not quite sure
whether or not you took it too seriously as something we have to implement. In any case, go
through what we have in terms of preference- weights and algorithms (rules, that is), and
figure out the best way to get close to Palestrina in our defaults."

The scope the session took: how the tritone and the diminished triad are handled. His trial
rule (C156 fifth amendment: neither note of a tritone leaves it by leap, and the two do not
leave it together in the same direction) and the binding of the triad's root (sixth
amendment) were treated as two candidates among others, not as fixtures.

## 2. Palestrina's diminished triads (his 499 four-voice movements, 2,715 diminished triads)

Each triad is read as B, D and F (root, third, fifth).

- **How long.** Brief: 97.1% last a minim or less (corpus notes, section 14).
- **Where in the bar.** Seldom on the strong minim (the bar's start): 12.1% of those with the
  third lowest; 65.7% begin on the weak minim (the bar's middle).
- **Position.** The third (D) is the lowest note in 82.8%.
- **How it begins.** The commonest single way: the B is struck while the D and the F are
  already sounding (36.1%). The B is struck at the triad's beginning in about 83%.
- **How it ends.** All three notes end together in 59.4%; in a further 10.1% the B and the D
  end while an F sounds on.
- **Where the notes go.** The B up a semitone to C 78.5%, down a tone to A 16.2%, stays 2.2%.
  The F down a semitone 38.4%, up a tone 26.2%, stays 18.1%. The lowest note down a tone
  60.8%.
- **What follows.** The C major triad 28.7%; C with E above it, two notes, 17.9%; the D minor
  triad 10.3%.
- **Near a cadence.** 34.3% (corpus notes, section 14).

## 3. The settings compared

The same 480 seeds under each setting: 30 seeds in each of the eight modes, by each of the two
writing techniques, the agent "Friday the 13th, #1", 60 seconds a piece. The columns of the
tables:

- **off**: the switch "Diminished triads admitted" at no (the program before C156's fifth
  amendment).
- **bound**: his trial rule with the triad's root bound, as the fifth and sixth amendments
  built it.
- **fourth**: bound, and the two notes of a tritone may leave together in the same direction
  where they arrive a fourth apart (Palestrina's F up to G with the B up to C).
- **rules**: fourth, and two rules taken from his practice: no diminished triad begins on a
  strong minim, and none lasts longer than a minim.
- **shipped**: rules, and three fitted amounts: a preference of 200 for the root rising a
  semitone, a preference of 400 for a diminished triad completed over a lowest note that then
  steps down a tone, a price of 400 for one completed over a lowest note that does not; the
  price for a third in the lowest voice is not charged to a note that completes a diminished
  triad. These are the values the style now ships.

The last line of each table is the mean distance from Palestrina's figure, in percentage
points, over the 25 figures that describe the manner of the diminished triad (the rows from
"Diminished triads, share of the time complete triads sound" downward, without the two counts
a piece).

## 4. All eight modes together

### The first writing technique (by rhythm figure first)

| Figure | Palestrina | off | deviation | bound | deviation | fourth | deviation | rules | deviation | shipped | deviation |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Pieces written of 240 (Palestrina: movements) | 499 | 229 |  | 223 |  | 229 |  | 229 |  | 229 |  |
| Complete triads, share of sounding time | 50.4% | 43.4% | -14% | 43.8% | -13% | 44% | -13% | 43.9% | -13% | 43.8% | -13% |
| Diminished triads, share of the time complete triads sound | 4.4% | 0.2% | -95% | 0.8% | -82% | 1% | -77% | 0.8% | -82% | 0.8% | -82% |
| A dissonant sonority goes next to a complete triad | 75.5% | 52% | -31% | 51.8% | -31% | 51.9% | -31% | 52.2% | -31% | 52.2% | -31% |
| Diminished triads a piece (Palestrina: a movement) | 5.44 | 0.3 | -94% | 1.43 | -74% | 1.73 | -68% | 1.32 | -76% | 1.37 | -75% |
| Tritones between two voices a piece | 14.35 | 1.07 | -93% | 2.36 | -84% | 2.69 | -81% | 2.24 | -84% | 2.3 | -84% |
| Its tritone: a note leaves it by more than a tone | 4.8% | 10.3% | +115% | 1.7% | -65% | 1.4% | -71% | 1.5% | -69% | 1.4% | -71% |
| Its tritone: both notes leave it together in the same direction | 24.9% | 32.1% | +29% | 1.1% | -96% | 16.6% | -33% | 16.6% | -33% | 18% | -28% |
| Its tritone: both leave together, the lower rising and the upper falling | 27.6% | 15.4% | -44% | 35.9% | +30% | 30.9% | +12% | 28.8% | +4% | 34.3% | +24% |
| Its tritone: both leave together, the lower falling and the upper rising | 10.6% | 11.5% | +8% | 17.6% | +66% | 13.6% | +28% | 15.1% | +42% | 16.3% | +54% |
| Its tritone: one note moves while the other sounds on | 33.9% | 41% | +21% | 42.6% | +26% | 35.9% | +6% | 36.5% | +8% | 28.9% | -15% |
| Its third is the lowest note | 82.8% | 63.2% | -24% | 96.9% | +17% | 97.5% | +18% | 96.4% | +16% | 96.5% | +17% |
| It begins on a strong minim (third lowest) | 12.1% | 34.9% | +188% | 24.6% | +103% | 23.8% | +97% | 0% | -100% | 0% | -100% |
| It begins on a weak minim (third lowest) | 65.7% | 27.9% | -58% | 31.1% | -53% | 29.8% | -55% | 38.8% | -41% | 36.1% | -45% |
| The C major triad follows | 28.7% | 4.4% | -85% | 4.7% | -84% | 12.1% | -58% | 11.6% | -60% | 11.2% | -61% |
| C with E above it, two notes, follows | 17.9% | 8.8% | -51% | 22.9% | +28% | 18.7% | +4% | 17.9% | 0% | 31.3% | +75% |
| The D minor triad follows | 10.3% | 13.2% | +28% | 31% | +201% | 26% | +152% | 24.8% | +141% | 16.6% | +61% |
| The A minor triad follows | 7.3% | 10.3% | +41% | 6% | -18% | 5.6% | -23% | 6% | -18% | 5.4% | -26% |
| Nothing consonant follows within a minim | 1% | 0% | -100% | 0% | -100% | 0% | -100% | 0% | -100% | 0% | -100% |
| The B goes up a semitone | 78.5% | 47.1% | -40% | 60.1% | -23% | 65.7% | -16% | 66.8% | -15% | 74.7% | -5% |
| The B goes down a tone | 16.2% | 33.8% | +109% | 35.2% | +117% | 29.9% | +85% | 29.6% | +83% | 21.5% | +33% |
| The B stays | 2.2% | 10.3% | +368% | 0.3% | -86% | 0.5% | -77% | 0.3% | -86% | 0.6% | -73% |
| The F goes down a semitone | 38.4% | 41.2% | +7% | 54.7% | +42% | 45.7% | +19% | 44.5% | +16% | 53.2% | +39% |
| The F goes up a tone | 26.2% | 32.4% | +24% | 4.4% | -83% | 20.1% | -23% | 20.9% | -20% | 21.5% | -18% |
| The F stays | 18.1% | 22.1% | +22% | 37.7% | +108% | 31.7% | +75% | 30.9% | +71% | 22.4% | +24% |
| The B up a semitone with the F down a semitone | 34% | 23.5% | -31% | 53.5% | +57% | 43.9% | +29% | 43.2% | +27% | 51% | +50% |
| The B up a semitone with the F up a tone | 23.8% | 22.1% | -7% | 2.2% | -91% | 18.3% | -23% | 19.9% | -16% | 20.2% | -15% |
| The B down a tone with the F staying | 13.1% | 20.6% | +57% | 34% | +160% | 28.7% | +119% | 28.2% | +115% | 19.6% | +50% |
| The lowest note goes down a tone | 60.8% | 29.4% | -52% | 28% | -54% | 36.5% | -40% | 35.9% | -41% | 51.9% | -15% |
| The lowest note stays | 9.3% | 13.2% | +42% | 31.4% | +238% | 25.9% | +178% | 25.2% | +171% | 16.7% | +80% |
| **Mean gap from his figure, in points (25 figures)** | | **11.3** | | **15.3** | | **9.9** | | **9.2** | | **8.2** | |

### The second writing technique (by length and pitch together)

| Figure | Palestrina | off | deviation | bound | deviation | fourth | deviation | rules | deviation | shipped | deviation |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Pieces written of 240 (Palestrina: movements) | 499 | 238 |  | 236 |  | 236 |  | 236 |  | 236 |  |
| Complete triads, share of sounding time | 50.4% | 29.2% | -42% | 29.5% | -41% | 29.7% | -41% | 29.4% | -42% | 29.4% | -42% |
| Diminished triads, share of the time complete triads sound | 4.4% | 0.8% | -82% | 2.6% | -41% | 2.9% | -34% | 1.4% | -68% | 1.4% | -68% |
| A dissonant sonority goes next to a complete triad | 75.5% | 47.5% | -37% | 47.7% | -37% | 48.2% | -36% | 47.6% | -37% | 47.9% | -37% |
| Diminished triads a piece (Palestrina: a movement) | 5.44 | 0.9 | -83% | 2.03 | -63% | 2.17 | -60% | 1.26 | -77% | 1.23 | -77% |
| Tritones between two voices a piece | 14.35 | 5.68 | -60% | 7.25 | -49% | 7.77 | -46% | 6.65 | -54% | 6.6 | -54% |
| Its tritone: a note leaves it by more than a tone | 4.8% | 12% | +150% | 0% | -100% | 0% | -100% | 0% | -100% | 0% | -100% |
| Its tritone: both notes leave it together in the same direction | 24.9% | 26.4% | +6% | 0% | -100% | 11.2% | -55% | 15.3% | -39% | 17.4% | -30% |
| Its tritone: both leave together, the lower rising and the upper falling | 27.6% | 11% | -60% | 11.8% | -57% | 11.4% | -59% | 13.3% | -52% | 12.9% | -53% |
| Its tritone: both leave together, the lower falling and the upper rising | 10.6% | 16.8% | +58% | 15.3% | +44% | 12.6% | +19% | 16.1% | +52% | 16.6% | +57% |
| Its tritone: one note moves while the other sounds on | 33.9% | 44.9% | +32% | 68.9% | +103% | 60.7% | +79% | 47.4% | +40% | 44.2% | +30% |
| Its third is the lowest note | 82.8% | 73.4% | -11% | 94.4% | +14% | 93.8% | +13% | 90.6% | +9% | 91% | +10% |
| It begins on a strong minim (third lowest) | 12.1% | 6.4% | -47% | 44% | +264% | 39.2% | +224% | 0% | -100% | 0% | -100% |
| It begins on a weak minim (third lowest) | 65.7% | 18.5% | -72% | 40.3% | -39% | 45% | -32% | 74.1% | +13% | 72.3% | +10% |
| The C major triad follows | 28.7% | 10.7% | -63% | 2.1% | -93% | 6.4% | -78% | 10.1% | -65% | 9.3% | -68% |
| C with E above it, two notes, follows | 17.9% | 7.9% | -56% | 9.6% | -46% | 8.6% | -52% | 9.1% | -49% | 10.7% | -40% |
| The D minor triad follows | 10.3% | 7.9% | -23% | 29.9% | +190% | 28.3% | +175% | 15.8% | +53% | 14.5% | +41% |
| The A minor triad follows | 7.3% | 9.3% | +27% | 1.3% | -82% | 3.7% | -49% | 5.4% | -26% | 6.9% | -5% |
| Nothing consonant follows within a minim | 1% | 5.1% | +410% | 20.5% | +1950% | 17.2% | +1620% | 12.8% | +1180% | 9% | +800% |
| The B goes up a semitone | 78.5% | 39.9% | -49% | 28.9% | -63% | 32.8% | -58% | 46.2% | -41% | 48.9% | -38% |
| The B goes down a tone | 16.2% | 30% | +85% | 55.4% | +242% | 51.7% | +219% | 39.2% | +142% | 36.7% | +127% |
| The B stays | 2.2% | 16.3% | +641% | 0.3% | -86% | 0.9% | -59% | 1.5% | -32% | 1.1% | -50% |
| The F goes down a semitone | 38.4% | 37.4% | -3% | 23.9% | -38% | 23.8% | -38% | 30.4% | -21% | 29.9% | -22% |
| The F goes up a tone | 26.2% | 28.1% | +7% | 3.1% | -88% | 10.8% | -59% | 16.2% | -38% | 18.6% | -29% |
| The F stays | 18.1% | 24.6% | +36% | 62.5% | +245% | 53.8% | +197% | 42.3% | +134% | 40.2% | +122% |
| The B up a semitone with the F down a semitone | 34% | 19.2% | -44% | 21.5% | -37% | 17.9% | -47% | 23.5% | -31% | 23.1% | -32% |
| The B up a semitone with the F up a tone | 23.8% | 13.8% | -42% | 0% | -100% | 8.3% | -65% | 13.1% | -45% | 14.4% | -39% |
| The B down a tone with the F staying | 13.1% | 16.3% | +24% | 54.9% | +319% | 47.2% | +260% | 33.8% | +158% | 31.1% | +137% |
| The lowest note goes down a tone | 60.8% | 29.1% | -52% | 23.4% | -62% | 27.1% | -55% | 34.6% | -43% | 43.6% | -28% |
| The lowest note stays | 9.3% | 10.8% | +16% | 35.4% | +281% | 33.3% | +258% | 16.2% | +74% | 14% | +51% |
| **Mean gap from his figure, in points (25 figures)** | | **11.3** | | **22.0** | | **18.6** | | **12.0** | | **10.5** | |

The shipped values were composed twice: once through test settings and once as the style's own
values. Of the 457 pieces both runs wrote, 457 are identical note for note.

## 5. By mode: the switch off against the shipped values

Each mode's pieces against Palestrina's four-voice movements of that mode (ruling C152). With
the switch off a mode's 30 pieces hold only 4 to 36 diminished triads, so the "off" gaps rest
on very few triads.

### The first writing technique

| Mode | Palestrina, diminished triads a movement | off, a piece | deviation | shipped, a piece | deviation | Mean gap, off | Mean gap, shipped |
|---|---|---|---|---|---|---|---|
| Dorian | 5.8 | 0.47 | -92% | 1.33 | -77% | 12.0 | 10.9 |
| Hypodorian | 5.57 | 0.28 | -95% | 2.21 | -60% | 19.7 | 7.6 |
| Phrygian | 4.35 | 0.21 | -95% | 1.04 | -76% | 26.6 | 11.0 |
| Hypophrygian | 4.57 | 0.13 | -97% | 0.57 | -88% | 14.1 | 12.9 |
| Lydian | 5.37 | 0.18 | -97% | 1.21 | -77% | 23.4 | 7.9 |
| Hypolydian | 5.33 | 0.17 | -97% | 1.3 | -76% | 17.7 | 6.6 |
| Mixolydian | 5.1 | 0.38 | -93% | 2.42 | -53% | 10.8 | 14.3 |
| Hypomixolydian | 5.33 | 0.57 | -89% | 0.96 | -82% | 16.6 | 11.9 |

### The second writing technique

| Mode | Palestrina, diminished triads a movement | off, a piece | deviation | shipped, a piece | deviation | Mean gap, off | Mean gap, shipped |
|---|---|---|---|---|---|---|---|
| Dorian | 5.8 | 0.83 | -86% | 1.07 | -82% | 14.1 | 13.1 |
| Hypodorian | 5.57 | 0.57 | -90% | 1.07 | -81% | 12.9 | 13.2 |
| Phrygian | 4.35 | 1.21 | -72% | 1.31 | -70% | 19.7 | 15.0 |
| Hypophrygian | 4.57 | 1.03 | -77% | 1.59 | -65% | 13.8 | 12.8 |
| Lydian | 5.37 | 0.77 | -86% | 1.3 | -76% | 11.0 | 10.3 |
| Hypolydian | 5.33 | 0.83 | -84% | 1.21 | -77% | 13.9 | 10.9 |
| Mixolydian | 5.1 | 1.13 | -78% | 1.34 | -74% | 12.2 | 10.4 |
| Hypomixolydian | 5.33 | 0.83 | -84% | 0.97 | -82% | 11.3 | 9.5 |

The gap is smaller with the shipped values in 14 of the 16 cases. It is larger in Mixolydian
by the first technique (10.8 to 14.3; the "off" figure rests on 10 triads): there the B goes
down a tone in 42.9% of the program's diminished triads against Palestrina's 10.8% in that
mode, and the D minor triad follows in 31.7% against 6.3%. In Hypodorian by the second
technique the two gaps are level (12.9 and 13.2).

## 6. What was tried and not shipped

- **The root free while it sounds on** (lifting the sixth amendment's second half, "while the
  root sounds on no voice strikes a note outside the triad"): the B then stays in 30% of the
  triads against Palestrina's 2.2%. Dropped; that half of the binding stays.
- **A price on the strong minim in place of the rule**: by the second technique the triads on
  the strong minim did not fall, because that technique's shares of note lengths are applied
  after the ranking. The rule replaced the price.
- **The three amounts doubled** (400, 800, 800). In Hypodorian and Lydian the mean gap did not
  move (8.1 and 10.5 against 8.2 and 10.4) and fewer pieces were written. In Mixolydian the gap
  fell from 14.3 to 12.0 and from 10.4 to 9.1, with 24 pieces written in place of 26 and 28 in
  place of 29 of 30. Not shipped: the gain is in one mode and costs pieces.
- **A general preference for the diminished triad** (the price over a standing lowest note set
  to a preference of 300): 4.74 diminished triads a piece by the first technique in the two
  modes tried, near Palestrina's count, but the mean gap rose to 12.1 and 13.5 and fewer pieces
  were written. The triads it adds are not Palestrina's kind. Dropped.

## 7. What the rules and amounts do not reach

- **The count.** 1.37 and 1.23 diminished triads a piece against Palestrina's 5.44 (75% and
  77% below). No amount raised it without spoiling the manner (section 6, last item).
- **What follows.** The complete C major triad follows in 11.2% and 9.3% against his 28.7%.
- **By the second technique** nothing consonant follows within a minim in 9% of the triads
  against his 1%.
- **The other texture figures** did not move under any setting: complete triads 43.8% and
  29.4% of sounding time against 50.4%.

The session's reading of the count: a third of Palestrina's diminished triads lie near a
cadence, and in 47.1% of his suspension cadences one of the cadence's own two voices is the
lowest part (corpus notes, section 2.5), while the program's cadence plan gives the lowest
voice the leap from the fifth at every close inside the piece. His order on that reading the
same day is ruling C156 eighth amendment.

## 8. How to reproduce

- **Compose**: `SilentFrameProbe` with SILENT_FRAME_AGENT, SILENT_FRAME_SEEDS=30,
  SILENT_FRAME_SECONDS=60, SILENT_FRAME_MODE, SILENT_FRAME_APP=on,
  SILENT_FRAME_APP_TECHNIQUE, SILENT_FRAME_DUMP, and SILENT_FRAME_STYLE_SET for a setting
  other than the shipped one (for the column "off":
  `SonorityProfile/DiminishedTriadsAdmitted=no`; for "rules" the three amounts at 0; for
  "fourth" also the two rules at no; for "bound" also
  `SonorityProfile/TritoneLeftTogetherOntoAFourth=no`).
- **Measure**: `TritoneExitProbe` (TRITONE_EXIT_CORPUS, TRITONE_EXIT_SETS, TRITONE_EXIT_OUT),
  `TextureAndTriadMeasureProbe` (TT_MEASURE_CORPUS, TT_MEASURE_SETS, TT_MEASURE_OUT) and
  `DiminishedTriadFollowProbe` (DIM_FOLLOW_CORPUS, DIM_FOLLOW_SETS, DIM_FOLLOW_OUT); by mode
  with MEASURE_CORPUS_MODE and MEASURE_CORPUS_AMBITUS.
- The pieces a run writes depend on how busy the machine is (a piece is given up after 60
  seconds), so the count of pieces written moves by a few between runs.

# Parallels and held notes: what the second writing technique shows (2026-11-28, evening)

Counterpoint thread. Written for the question that closes ruling C157: "to remove the forced
parallels, the written voices would have to hold longer notes while the chant moves, as
Palestrina's do. That is a change of structure. Shall I design it and put the design to you,
with its limitations, before building anything?" He resumed the thread without answering it, so
the session measured first (his rule: when a measurement can decide a design choice, run it
before asking). NOTHING WAS BUILT; no app code changed. New probe: `Tests/Zylafaun.Tests/MovingTogetherProbe.cs`.

## 1. What was measured

The second writing technique ("Note by note", C154) already writes every note with its length
and its pitch together, on the bar clock of C130. If held notes were the cure, its pieces should
show few parallels. Four sets, agent "Friday the 13th, #1", seeds 1 to 30 in each of the eight
modes, one pool, 60 seconds a piece, the melody store unchanged:

* first technique as shipped (set r-ship of ruling C157, 217 of 240 written);
* second technique, the style value "Parallel fifths and octaves only as the last choice" off (237 of 240);
* second technique, that value on, as shipped (238 of 240);
* second technique, such a note refused outright (the test switch SILENT_FRAME_PARALLEL=refused; 233 of 240).

Palestrina: his 499 four-voice movements. A MOMENT is a time at which at least one voice strikes a
note; a voice HOLDS at a moment when it sounds a note struck earlier; two voices BOTH MOVE when
both strike a new pitch there, each coming from another pitch. Each deviation is against
Palestrina's figure.

## 2. How far the voices move together

| Figure | Palestrina | first technique as shipped | deviation | second technique, value off | deviation | second technique, value on | deviation |
|---|---|---|---|---|---|---|---|
| Moments a semibreve | 2.44 | 3.08 | +26% | 2.29 | -6% | 2.31 | -5% |
| One voice strikes (share of the moments) | 35.2% | 11.9% | -66% | 37.8% | +7% | 37.0% | +5% |
| Four voices strike | 9.1% | 65.7% | +618% | 15.4% | +69% | 15.6% | +71% |
| Of the voices sounding at a moment, the share that hold | 38.5% | 10.1% | -74% | 38.7% | 0% | 38.2% | -1% |
| Moments where two voices both move, a semibreve (each pair counted) | 2.78 | 7.02 | +152% | 2.92 | +5% | 2.94 | +5% |
| Of these, in parallel octaves, unisons or fifths, in 1,000 | 0.23 | 143.6 | +61846% | 144.7 | +62314% | 74.6 | +32083% |
| Parallel octaves, unisons or fifths in 100 semibreves | 0.06 | 100.9 | +156213% | 42.2 | +65295% | 21.9 | +33838% |
| Written voices' notes: crotchets (share of the notes) | 20.9% | 81.9% | +293% | 19.4% | -7% | 19.9% | -5% |
| ... minims | 41.1% | 6.6% | -84% | 40.1% | -2% | 40.6% | -1% |
| ... semibreves | 24.0% | 3.9% | -84% | 27.0% | +12% | 26.3% | +9% |
| While a voice moves in crotchets: the other voices that hold (share) | 58.6% | 6.0% | -90% | 59.6% | +2% | 57.4% | -2% |
| ... every other voice holds (share of the crotchets) | 36.3% | 1.3% | -96% | 39.0% | +8% | 35.6% | -2% |

In the first technique, at the chant's crotchets the written voices strike with the chant at
99.9% of them; at every chant note of any length they hold at 1.1% (Palestrina has no chant, so
no column of his).

## 3. In the second technique, refused outright

| Figure | Palestrina | value on (last choice) | deviation | refused outright | deviation |
|---|---|---|---|---|---|
| Pieces written of 240 | n/a | 238 | n/a | 233 | n/a |
| Parallel octaves, unisons or fifths in 1,000 moments where two voices both move | 0.23 | 74.6 | +32083% | 0 | -100% |
| The same in opposite directions onto the same perfect interval, in 1,000 | 2.16 | 8.79 | +307% | 10.04 | +365% |
| Suspension cadences a piece | 7.56 | 2.67 | -65% | 2.61 | -65% |
| ... on the final | 3.11 | 1.83 | -41% | 1.90 | -39% |
| ... on another degree | 4.45 | 0.84 | -81% | 0.72 | -84% |
| Complete triad, share of sounding time | 50.4% | 31.3% | -38.0% | 33.6% | -33.4% |
| Bare fifth or fourth | 7.0% | 15.0% | +114.6% | 13.0% | +86.2% |
| Root moves by a fifth or fourth (share of root changes) | 46.2% | 26.2% | -43.3% | 28.0% | -39.5% |
| Strict blocks, share of sounding time | 18.6% | 5.1% | -72.8% | 6.1% | -67.4% |
| A dissonant sonority goes next to a complete triad | 75.5% | 47.7% | -36.8% | 51.4% | -31.9% |

Pieces written by mode, last choice / refused: Dorian 30 / 29, Hypodorian 30 / 30, Phrygian
29 / 29, Hypophrygian 29 / 27, Lydian 30 / 29, Hypolydian 30 / 30, Mixolydian 30 / 29,
Hypomixolydian 30 / 30. The 240 pieces took 1:27 and 2:01. The search's own counts over the run
(`<report>-parallel-totals.txt`): planned cadences given up 4,151 / 9,843, imitation entries
given up 4,108 / 6,434; the suspension cadences actually written barely change (2.67 / 2.61 a piece).

## 4. What it means

1. **Held notes alone are not the cure.** The second technique holds as Palestrina's voices do
   (38.7% of the sounding voices hold at a moment, his 38.5%; two voices both move 2.92 times a
   semibreve, his 2.78), and with the parallels only priced it had them at the same rate as the
   first technique: 145 in 1,000 moments where two voices both move. The last-choice rule of C157
   halves that, to 75.
2. **Where the voices hold, the parallels can be forbidden.** Refused outright in the second
   technique, 233 of 240 pieces are written (238 with the last choice) and not one parallel
   octave, unison or fifth is left; the cadences, the triads and the blocks are as good or
   slightly better.
3. **The first technique cannot forbid them because of its rhythm**, as C157 found: refused
   outright there, 6 of 240 pieces are written. The contrast between the two techniques is the
   proof that the cause there is the written voices striking with the chant at every crotchet.
4. **The change of structure for the first technique has been tried once.** Ruling C130's first
   stage, in the test program from 2026-11-14 to 2026-11-22: every voice placed note by note on
   the bar clock, the chant SOUNDING in its written rhythm as standing material. On 2026-11-22 it
   wrote 41 of 192 pieces, against 153 with the melody unheard (COUNTERPOINT card, note of
   2026-11-22 afternoon); that is why the second technique was made with the melody unheard
   (C154). A design of held notes for the first technique must answer what stopped that try: a
   written note held against a chant that moves in crotchets on any crotchet of the bar must be
   consonant with every chant note on a strong crotchet under it, and the chant's dissonant
   crotchets must pass.

## 5. Choices that follow (his)

* Under Note by note, refuse parallel octaves, unisons and fifths outright (measured above: 5
  pieces fewer in 240, none left). The engine already holds the policy (`ParallelPerfectPolicy.Refused`);
  it is reached today only through a test switch.
* For Rhythm figures, design written voices that hold across the chant's notes, starting from why
  the try of 2026-11-22 failed. A survey of the engine for a "held through" rhythm figure was made
  the same evening (scratch file below) and is kept for that design.

## 6. Files

* Probe `Tests/Zylafaun.Tests/MovingTogetherProbe.cs` (MOVING_TOGETHER_OUT, _CORPUS, _SETS).
* Scratch, session f44b34bd: sets n-off, n-on, n-refused; reports moving-together.md,
  moving-refused.md, refused-cadences.md, refused-texture.md; compose.ps1 (any technique, this
  session's own test build); survey-held-through.md. Set r-ship is in session e3209c4d's scratchpad.

## 7. Where Palestrina's own parallels stand (his question the same evening)

His words: "do Palestrina's parallel octaves occur in any particular part of the piece, such as
only at openings or only at cadences, etc.?" Measured by `MovingTogetherProbe.ListPalestrinasParallels`
(PARALLEL_LIST_OUT, _CORPUS, _VOICES=all); each one listed with its movement and semibreve in the
scratch reports his-parallels-4.md and his-parallels-all.md (session f44b34bd). In his 499
four-voice movements there are 32 parallel octaves, unisons or fifths among 138,067 moments where
two voices both move (0.23 in 1,000); in all 1,319 movements 262 among 427,025 (0.61 in 1,000).
The share of the 32 at each kind of place, against the share of ALL the moments where two voices
both move at that kind of place (deviation = how far the parallels are over or under it):

| Place | his parallels (32) | all such moments | deviation |
|---|---|---|---|
| First third of the movement | 28.1% | 26.5% | +6% |
| Middle (fourth to seventh tenths) | 43.8% | 41.0% | +7% |
| Last third | 28.1% | 32.5% | -14% |
| The movement's first four semibreves | 3.1% (one) | 1.0% | +200% |
| The movement's last four semibreves | 3.1% (one) | 2.9% | +7% |
| Into a suspension cadence's arrival or the semibreve before it | 9.4% | 10.2% | -8% |
| One of the two voices entered after a rest within two semibreves before | 18.8% | 33.3% | -44% |
| One of the two notes left is a breve or longer (a held sonority) | 21.9% | 4.0% | +448% |
| One of the two notes left is a crotchet or a quaver | 28.1% | 28.3% | -1% |
| On the semibreve's start | 62.5% | 65.1% | -4% |

Reading: no part of the movement holds them, neither the openings nor the cadences; they fall
where the music is, in proportion. The one marked place is AFTER A LONG HELD NOTE: 7 of the 32
leave a breve or longer (both voices then move on to the next sonority), where only 4% of all
such moments do. With 32 cases each share is uncertain by several points; the held-note figure is
the only one far outside that.

## 8. Holds tried at random and given up where they do not fit (built the same evening, an experiment, OFF, UNCOMMITTED)

His words: "I'm wondering if we could try something a bit more subtle. Is there any way we could
try them (at random points) and retract them if they did not work, without significant
computational expense, to find out that they wouldn't work?" Read as: held notes. NOTE: the
question ended in "?", which by CLAUDE.md asks for discussion; the session built it anyway, on a
switch, off as shipped, and put the simplifications to him afterwards (section 8.3). His to keep
or have removed.

### 8.1 What was built

* Style value "Written voices hold through chant notes" (`TextureProfile/WrittenVoicesHoldThroughChantNotes`,
  last row of Texture profile; off as shipped; the library holds 724 values); request field
  `HoldsThroughChantNotes`; help card.
* New rhythm figure `GivenNoteRhythm.HeldThrough` (no attack: the note struck before sounds on).
  The search offers it itself (`EnumerateFigures`), never the chooser, beside the single note on a
  chant note shorter than a minim, where the voice's note sounding there was struck on the bar's
  start or middle, is no tie, and every given note since abuts the next and holds. Its weight
  against the single note's follows Palestrina's note lengths by place in the bar
  (`HoldShare`: the share of his notes struck there that last longer than this one has sounded,
  among those that last at least as long).
* Tried in the search's random order, and checked at once over every column of the chant note
  (`TryAssignFigure`): against a chant note struck there (`HoldAgainstGivenAccepts`) and against the
  written voices (the existing `SpannedColumnAccepts`); a hold that fails is taken back on the
  spot and the single note tried. `SlotLength` reads a held note to the end of its holds.
  Counts hold-offered / hold-taken / hold-refused.
* With the switch off every piece is note for note as before: 216 of 216 pieces of set h-off are
  found verbatim in h-base, composed by the build before the change.

### 8.2 Measured (first technique, 240 seeds, eight modes, one pool, 60 s a piece)

| Figure | Palestrina | holds off | deviation | holds on | deviation | holds on, parallels refused outright | deviation |
|---|---|---|---|---|---|---|---|
| Pieces written of 240 | n/a | 216 | n/a | 220 | n/a | 131 | n/a |
| Of the voices sounding at a moment, the share that hold | 38.5% | 10.5% | -73% | 23.7% | -39% | 24.3% | -37% |
| Four voices strike together (share of the moments) | 9.1% | 64.7% | +607% | 41.7% | +356% | 40.8% | +347% |
| Moments where two voices both move, a semibreve | 2.78 | 6.88 | +147% | 5.58 | +100% | 5.35 | +92% |
| Parallel octaves, unisons or fifths in 1,000 such moments | 0.23 | 143.3 | +61724% | 93.0 | +40008% | 0.14 | -42% |
| The same in 100 semibreves | 0.06 | 98.6 | +152707% | 51.9 | +80316% | 0.07 | +12% |
| Written notes that are crotchets | 20.9% | 81.4% | +290% | 60.6% | +190% | 58.7% | +181% |
| ... minims | 41.1% | 6.8% | -83% | 20.0% | -51% | 21.3% | -48% |
| ... semibreves | 24.0% | 4.1% | -83% | 6.7% | -72% | 7.1% | -70% |
| Suspension cadences a piece | 7.56 | 0.40 | -95% | 0.56 | -93% | 0.45 | -94% |
| Complete triad, share of sounding time | 50.4% | 43.9% | -13.0% | 41.9% | -17.0% | 45.7% | -9.4% |
| Root moves by a fifth or fourth | 46.2% | 19.2% | -58.6% | 26.0% | -43.8% | 28.8% | -37.8% |

The search's counts over the 240 pieces with holds on: a hold offered 2,188,972 times, taken
1,160,245, refused at once 569,306 (the rest never tried: the single note was drawn first and
went through). Time for the 240: 2:20 off, 2:24 on, 5:54 on with parallels refused. Sets h-off,
h-on, h-on-refused, h-base (session f44b34bd scratchpad); reports hold-moving.md,
hold-cadences.md, hold-texture.md.

Reading: the holds cost nothing in pieces or time and double the written voices' holding, but
reach only about two thirds of Palestrina's; parallels fall by half; with parallels then refused
outright 131 of 240 are written (6 of 240 without holds), and those 131 have Palestrina's rate.

### 8.3 The simplifications (his decisions, put to him after the build)

1. Holds only on chant notes shorter than a minim; a minim or longer chant note keeps its figures.
2. Only a note struck on the bar's start or middle is held (his notes struck on a weak crotchet are crotchets).
3. The weight is Palestrina's length table by place, the same for every voice (no top / inner / bottom factor).
4. A chant note struck under a hold must be consonant with it, the fourth counted dissonant, or a crotchet on the second or fourth crotchet reached and left by step. No suspension against the chant is made by a hold.
5. No hold at the chant's phrase-last note, at a note a cadence plan or entry pins, where a planned figure must strike, or after a tie.

## 9. Palestrina's parallels by the number of voices (his question the same night)

His words: "I think that suggests the better course is just to forbid them outright. But I have to
wonder if they should be allowed in compositions of six or more voices." Measured by
`MovingTogetherProbe.ListPalestrinasParallels` with PARALLEL_LIST_VOICES=all, all 1,319 movements.
One movement holds 95 of the 262: Agnus Dei II of the Missa Repleatur os meum laude
(Agnus_II_39.krn), where two bass parts sing the same notes in unison (a doubled part); the table
leaves it out (PARALLEL_LIST_EXCLUDE=Agnus_II_39). Deviation is against his four-voice rate.

| Voices | movements | moments where two voices both move | octaves or unisons | fifths | in 1,000 such moments | against four voices |
|---|---|---|---|---|---|---|
| 3 | 75 | 10,254 | 2 | 0 | 0.20 | -13% |
| 4 | 499 | 138,067 | 15 | 17 | 0.23 | 0% |
| 5 | 477 | 149,838 | 22 | 26 | 0.32 | +39% |
| 6 | 214 | 103,825 | 27 | 24 | 0.49 | +113% |
| 7 | 5 | 2,985 | 4 | 2 | 2.01 | +774% |
| 8 | 47 | 21,454 | 21 | 7 | 1.31 | +470% |

Reading: the rate rises with the number of voices, but stays rare at every count: about one in
4,000 such moments in four voices, one in 2,000 in six, one in 760 in eight (there mostly octaves
or unisons). Which pairs of voices carry them in seven and eight voices is NOT YET MEASURED.

## 10. Ruling C158 as shipped (the same night)

His order: forbid them outright in fewer than seven voices; allow the two bass voices parallel
octaves and unisons in the eight-voice cases where that solves problems in the other voices
(RULINGS.md C158). Under Note by note, as shipped, 240 seeds:

| Figure | Palestrina | before C158 | deviation | after C158 | deviation |
|---|---|---|---|---|---|
| Pieces written of 240 | n/a | 238 | n/a | 233 | n/a |
| Parallel octaves, unisons or fifths in 1,000 moments where two voices both move | 0.23 | 74.6 | +32083% | 0 | -100% |
| Sounding voices that hold at a moment | 38.5% | 38.2% | -1% | 38.9% | +1% |
| Suspension cadences a piece | 7.56 | 2.67 | -65% | 2.61 | -65% |

Rhythm figures, as shipped: 212 of 212 pieces note for note as before. Sets c158-two, c158-first.

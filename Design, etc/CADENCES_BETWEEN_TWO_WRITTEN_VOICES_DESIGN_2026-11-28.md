# Suspension cadences between two written voices: measurements and design (2026-11-28)

Counterpoint thread (`wip/counterpoint-agent-studio`). This follows ruling C156's eleventh
amendment (section 11 of `CADENTIAL_TRITONE_MEASUREMENT_2026-11-26.md`), which ended on the
question: shall the session design suspension cadences between two written voices inside the
chant's phrases, and put the design to him before building? His words of 2026-11-28: "here,
continue working on the Counterpoint agent branch." Sections 1 to 9 are the two new
measurements and the design they led to, as they were put to him. **His answer the same day:
"yes, build it on its own switch and measure" = ruling C156 twelfth amendment. Stage one is
built; section 10 holds what was built, what was measured, and why the count moved far less
than the ceiling of section 4.1.**

Terms. A SUSPENSION CADENCE has two CADENCING VOICES: the voice with the leading note (it holds
the arrival tone over as a dissonance, falls to the leading note, and returns), and the
STEPPING VOICE (it steps down onto the arrival tone). The ARRIVAL TONE is the tone the two
reach together. Every other voice of the piece is an OTHER VOICE of that cadence. The WRITTEN
VOICES are the three voices the program writes; the chant is the fourth.

## 1. Summary

1. The program stages a suspension cadence only where the chant is the stepping voice, at the
   end of a chant phrase. With all four experiments of the ninth to eleventh amendments on it
   writes 3.22 a piece against Palestrina's 7.56 a movement (-57%).
2. In Palestrina's four-voice movements another voice sings on through the arrival in 81.7% of
   the suspension cadences, and through the semibreve before the arrival an other voice
   **holds one note** (56.0% of them), far more often than it sings crotchets (9.1%). The note
   it holds is the fifth above the arrival tone (64.3%), the fourth above it (21.1%) or the
   stepping voice's own tone (13.2%).
3. The program's chants, left in their crotchets, offer almost no place where two written
   voices could hold a cadence's long notes across them: 0.9 places a piece where every chant
   note is consonant, 2.1 where passing crotchets are allowed. So the chant must hold a long
   note at such a cadence, as the ninth amendment already makes it do, and that is Palestrina's
   practice for an other voice (point 2).
4. The room is at the chant's own phrase ends, not inside its phrases. A chant has 17 phrase
   ends inside a piece and phrases of about 6 semibreves. Only 3.5 of the 17 ends take the
   cadence the program builds now. At **4.0 more** a piece the chant does not step down onto
   its last note, but its last three notes fit a cadence that two written voices make while
   the chant holds another tone of it. The two together give a ceiling of 7.2 a piece against
   his 7.56 (-5%), before the search's losses.
5. **Design, stage one (recommended):** at those phrase ends two written voices make the
   suspension cadence and the chant holds its note before the last for a semibreve, in one of
   three roles taken from Palestrina's figures (section 5). An experiment on its own switch of
   the style, off as shipped.
6. Stage two, a cadence inside a chant phrase, stays possible (many places) but would stand
   within three semibreves of a phrase end and would lengthen chant notes in mid-phrase. Not
   recommended before stage one is measured.
7. Stage one's limitations and the simplifications of Palestrina's practice it embeds are
   listed in section 6; they are his to decide before it is built.

## 2. How the program writes now

- By the first writing technique with the chant sounding as cantus firmus, every written
  voice takes one rhythm figure at each note of the chant. The chant moves in crotchets (74.6%
  of its notes), so the written voices move with it: in one Dorian piece the top written voice
  sings 195 crotchets among 269 notes, the chant 163 among 227. A written note lasts longer
  than the chant's note only by a tie into the next chant note.
- The cadence planner makes one plan a chant phrase, on its last three notes, with the chant's
  last note as the arrival tone. So the chant is the stepping voice of every planned cadence,
  and a cadence falls on the degree the chant's phrase happens to end on.
- Measured on the program's pieces (207 pieces, all four experiments on): the chant is the
  stepping voice in 80.3% of the suspension cadences; the leading note is in the top voice and
  the stepping voice is the third voice from the top (the chant's place) in 77.4% (Palestrina:
  24.4%).

## 3. Palestrina's other voices at his suspension cadences

New probe `CadenceOtherVoicesProbe.Measure`. Palestrina: his 499 four-voice movements, 3,774
suspension cadences. The program: 207 pieces by the first technique, eight modes, all four
experiments on (set t-all). Each deviation is the program's figure against Palestrina's, in
percent of Palestrina's.

### 3.1 The cadence stands inside the music

| Figure | Palestrina | the program | deviation |
|---|---|---|---|
| Suspension cadences a movement (the program: a piece) | 7.56 | 3.22 | -57% |
| Cadences where another voice sings on through the arrival (no rest of a minim after its note there), share | 81.7% | 76.6% | -6% |
| ... such cadences a movement | 6.18 | 2.46 | -60% |
| ... of them on the final | 2.32 | 1.95 | -16% |
| ... of them on another degree | 3.86 | 0.52 | -87% |
| Cadences after which all voices fall silent within two semibreves, share | 0.6% | 10.4% | +1529% |
| The two cadencing voices after the arrival: both end a phrase there | 26.3% | 40.4% | +54% |
| ... the stepping voice ends a phrase, the voice with the leading note sings on | 26.2% | 55.0% | +110% |
| ... the voice with the leading note ends a phrase, the stepping voice sings on | 21.8% | 1.8% | -92% |
| ... both sing on | 25.8% | 2.8% | -89% |
| The gap from one suspension cadence to the next, semibreves: lower quartile | 5 | 10 | +100% |
| ... median | 8 | 21 | +163% |
| ... upper quartile | 15 | 37 | +147% |
| The arrival falls at the start of a semibreve | 98.1% | 99.4% | +1% |

### 3.2 What an other voice does through the semibreve before the arrival

| Figure (share of the other voices) | Palestrina | the program | deviation |
|---|---|---|---|
| Holds one note through all of it | 56.0% | 74.4% | +33% |
| Rests through all of it | 15.8% | 11.6% | -27% |
| Sings two or more notes, none shorter than a minim, no rest | 12.4% | 13.5% | +8% |
| Sings crotchets or quicker notes in it | 9.1% | 0.6% | -94% |
| Rests for part of it, no note shorter than a minim | 6.7% | 0 | -100% |
| By cadence: at least one other voice holds one note through all of it | 76.8% | 95.6% | +25% |
| By cadence: at least one other voice sings crotchets or quicker in it | 18.8% | 0.6% | -97% |

### 3.3 Which tone an other voice sounds (named by its place above the arrival tone)

| Figure | Palestrina | the program | deviation |
|---|---|---|---|
| The note held through that semibreve: the fifth above the arrival tone | 64.3% | 43.3% | -33% |
| ... the fourth above it | 21.1% | 21.7% | +3% |
| ... the second above it (the stepping voice's own tone) | 13.2% | 24.8% | +88% |
| ... the whole tone below it | 1.3% | 9.4% | +610% |
| Just before the arrival, where the other voice is the lowest note: the fifth | 95.1% | 70.2% | -26% |
| Just before the arrival, where a note lies below it: the fourth | 44.8% | 29.1% | -35% |
| ... the fifth | 33.4% | 16.0% | -52% |
| ... the second | 21.2% | 35.2% | +67% |
| At the arrival: the third above the arrival tone | 29.6% | 15.8% | -47% |
| ... the fifth | 24.0% | 34.0% | +42% |
| ... the arrival tone itself | 22.2% | 48.8% | +120% |
| ... the sixth | 13.7% | 1.1% | -92% |
| ... the fourth | 10.3% | 0.2% | -98% |

From just before the arrival to the arrival (share of the other voices sounding at both):

| An other voice goes from ... to ... | Palestrina | the program | deviation |
|---|---|---|---|
| the fifth to the arrival tone | 20.9% | 29.8% | +43% |
| the fifth to the fifth (it stays) | 12.9% | 8.4% | -35% |
| the fourth to the third | 12.0% | 9.7% | -20% |
| the second to the third | 11.7% | 5.2% | -55% |
| the fifth to the sixth | 11.6% | 0.9% | -92% |
| the fourth to the fifth | 9.5% | 7.0% | -26% |
| the fourth to the fourth (it stays) | 8.6% | 0.1% | -99% |
| the fifth to the third | 6.6% | 0.1% | -99% |
| the second to the fifth | 1.6% | 15.5% | +843% |
| the whole tone below to the arrival tone | 0 | 8.0% | n/a |

An other voice that is the lowest note goes into the arrival by a leap from the fifth (down a
fifth or up a fourth) in 61.8%, up a tone in 15.6%, up a semitone in 12.3% (Palestrina).

### 3.4 Which voices make the cadence (four voices, counted from the top)

| Leading note in ..., stepping down in ... | Palestrina | the program | deviation |
|---|---|---|---|
| the top voice, the third voice | 24.4% | 77.4% | +218% |
| the third voice, the lowest voice | 15.0% | 0 | -100% |
| the second voice, the lowest voice | 14.3% | 0.2% | -99% |
| the second voice, the top voice | 10.8% | 0 | -100% |
| the top voice, the second voice | 10.1% | 22.2% | +121% |
| the top voice, the lowest voice | 7.3% | 0 | -100% |
| the second voice, the third voice | 6.2% | 0 | -100% |
| the third voice, the top voice | 3.7% | 0 | -100% |
| the third voice, the second voice | 3.1% | 0 | -100% |
| the lowest voice, the third voice | 2.7% | 0.2% | -93% |

The chant is the program's third voice from the top. In Palestrina 45.0% of the cadences are
made by two voices that are neither of them the third voice.

## 4. Places in the program's chants

New probe `CadenceOtherVoicesProbe.ChantPlaces`, on the chants of 216 pieces as they were
written before any lengthening (set r-off), eight modes. Every figure is a count a piece. The
chant: 254 notes, 110 semibreves and 18 phrases a piece, so a phrase is about 6 semibreves.

A place is three chant notes in a row in one phrase: the note before, the note held, the note
at the arrival. Three forms were counted.

- FORM 1: the chant itself steps down onto the arrival tone (what the program builds now, at
  phrase ends only).
- FORM 2: the chant holds another tone of the cadence and two written voices make it. Admitted
  for the chant, from section 3.3 (together 93.8% of what his other voices do): the fifth then
  the arrival tone, the fifth, the third or the sixth; the fourth then the third, the fifth or
  the fourth; the second then the third.
- FORM 3: the chant left as it stands, two written voices holding the cadence's long notes
  across its crotchets.

"Timing fits" means the ninth and tenth amendments' rule: the chant's held note begins a
semibreve, and the note before it is, or is lengthened to, a minim or a semibreve.

### 4.1 At the chant's phrase ends (17.0 a piece inside the piece)

| Figure, a piece | Dorian | Hypodorian | Phrygian | Hypophrygian | Lydian | Hypolydian | Mixolydian | Hypomixolydian | all |
|---|---|---|---|---|---|---|---|---|---|
| Form 1 fits by pitch | 5.81 | 6.89 | 7.78 | 4.52 | 8.88 | 7.45 | 8.26 | 6.00 | 6.90 |
| Form 1 fits by pitch and timing | 3.04 | 3.50 | 3.81 | 2.48 | 4.28 | 3.34 | 4.30 | 3.17 | 3.46 |
| Form 1 does not fit, form 2 fits by pitch | 9.41 | 7.54 | 6.74 | 10.81 | 4.56 | 6.17 | 7.13 | 7.93 | 7.56 |
| Form 1 does not fit, form 2 fits by pitch and timing | 4.81 | 4.04 | 3.63 | 5.48 | 2.36 | 3.21 | 3.83 | 4.37 | 3.98 |
| ... of them as the chant stands, with no lengthening of the note before | 1.22 | 1.29 | 1.52 | 1.26 | 0.44 | 0.76 | 1.30 | 1.33 | 1.14 |
| Neither form fits by pitch | 1.78 | 2.64 | 2.48 | 1.67 | 3.64 | 3.34 | 1.61 | 3.07 | 2.55 |

The ceiling stage one could reach, before the search's losses: the program's count now plus
the phrase ends where only form 2 fits by pitch and timing.

| Suspension cadences | Dorian | Hypodorian | Phrygian | Hypophrygian | Lydian | Hypolydian | Mixolydian | Hypomixolydian | all |
|---|---|---|---|---|---|---|---|---|---|
| Palestrina, a movement | 8.78 | 8.00 | 6.00 | 7.07 | 7.87 | 7.81 | 6.99 | 6.89 | 7.56 |
| The program now, a piece (all four experiments on) | 2.79 | 3.63 | 3.54 | 2.42 | 3.76 | 3.17 | 3.35 | 3.03 | 3.22 |
| deviation | -68% | -55% | -41% | -66% | -52% | -59% | -52% | -56% | -57% |
| Ceiling with stage one | 7.60 | 7.67 | 7.17 | 7.90 | 6.12 | 6.38 | 7.18 | 7.40 | 7.20 |
| deviation | -13% | -4% | +20% | +12% | -22% | -18% | +3% | +7% | -5% |

The sum is an upper figure: 0.63 of the program's 3.22 a piece already have the chant as an
other voice (19.7%; the search made them unplanned), and some of those may stand at the same
phrase ends. The two rows also come from different sets of the same seeds (216 and 207 pieces).

The degrees those form 2 phrase ends admit, against the piece's final (a phrase end may admit
several): the fourth 1.60 a piece, the sixth 1.30, the fifth 1.10, the third 0.92, the final
0.61, the seventh 0.49, the second 0.33. Palestrina's cadences off the final, a movement: the
fifth 1.84, the fourth 1.10, the third 0.50, the second 0.38, the sixth 0.34, the seventh 0.29.

### 4.2 Inside the chant's phrases

| Figure, a piece (all modes) | Form 1 | Form 2 | Either |
|---|---|---|---|
| Places where the pitches allow it | 35.8 | 137.7 | n/a |
| ... and the timing fits | 17.9 | 68.7 | n/a |
| ... and the timing fits as the chant stands | 1.04 | 3.24 | n/a |
| Timing fits, taken at least 3 semibreves from each other and from every phrase end | 3.40 | 7.60 | 7.75 |
| ... at least 4 semibreves | 1.61 | 3.01 | 3.09 |
| ... at least 6 semibreves | 0.14 | 0.24 | 0.24 |

Because a phrase is about 6 semibreves, a cadence inside it stands within 3 semibreves of a
phrase end nearly always. Palestrina's suspension cadences lie less than 4 semibreves apart in
12.6% of the gaps and 4 to under 8 apart in 30.3%.

### 4.3 The chant left as it stands (form 3)

| Figure, a piece (all modes) | count |
|---|---|
| Starts of a semibreve inside a phrase where every chant note under the figure is consonant with it | 0.88 |
| ... or the dissonant chant notes are passing crotchets off the minim beat | 2.11 |
| ... taken at least 3 semibreves apart and from the phrase ends (passing crotchets allowed) | 0.48 |

Form 3 gives next to nothing, and it is the rarer practice in Palestrina (9.1% of his other
voices sing crotchets through the semibreve before the arrival). It would also need a new
kind of rhythm figure in the search (a written note held across several chant notes). **Ruled
out by measurement.**

## 5. The design: stage one, at the chant's phrase ends

### 5.1 Where

At a chant phrase end inside the piece (not the piece's last close) where the cadence the
program builds now is not staged, and the chant's last three notes of the phrase fit form 2
for some arrival tone of the mode: the suspended arrival tone is consonant with the chant's
note before the two, and the chant's last two notes are one of the admitted pairs of
section 4.

### 5.2 Which voices sing what

The chant's note before its last is held a semibreve from the start of a bar (the ninth
amendment's lengthening, the tenth's where its switch is on), and the chant then sings its
last note at the arrival. The three written voices are planned by the tone the chant holds.
Example tones are for an arrival on D.

**Case A, the chant holds the fifth above the arrival tone** (A; his other voices' commonest
held note, 64.3%). The chant then stays on it (the fifth of the arrival), falls a third (to
the third), or rises a tone (to the sixth). The two written voices above the chant make the
cadence: one steps down a tone onto the arrival tone (E to D), the other holds the arrival
tone over (D, a seventh above the stepping voice or a second below it), falls to the leading
note (C sharp) on the weak minim, and returns to D. The written voice below the chant sounds
the chant's tone an octave lower and falls a fifth or rises a fourth to the arrival tone (his
lowest other voice does so in 61.8%), or is silent through the chant's last two notes where
its range does not hold that.

**Case B, the chant holds the fourth above the arrival tone** (G; 21.1% of his held notes, and
44.8% of his other voices that have a note below them). The chant then steps down to the third
of the arrival (F, his 12.0%) or up to the fifth (A, 9.5%). The stepping voice is the lowest
voice sounding: the written voice below the chant steps down onto the arrival tone (E to D);
one written voice above carries the leading note. Where the stepping voice falls a whole tone
this is the leading note's tritone against the chant's tone, the eighth amendment's cadence
with the chant on the other note of the tritone, and it is drawn at the style's "Leading note
tritone share". The other written voice above is left to the search.

**Case C, the chant holds the stepping voice's own tone** (E; 13.2%). The chant then rises a
step to the third of the arrival (F; his 11.7%). A written voice sings the same tone, at the
unison or the octave, and steps down onto the arrival tone; another written voice carries the
leading note; the written voice below falls a fifth to the arrival tone where its range
holds it.

The session's choices, his to change: the three cases; the leading note's voice is the top
written voice where its range holds it, else the second. (As built: each arrival tone gives
one case, so where the chant's notes fit several arrival tones the case follows from the tone
drawn under 5.3. In case C, where no written voice above can sing the chant's tone an octave
higher, the lowest written voice sings it an octave lower and steps down.)

### 5.3 Which degree

Where a phrase end admits several arrival tones, one is drawn at the style's cadence-degree
shares for the piece's mode (the seven values the form planner already reads, ruling C156).

### 5.4 Grade and the rest of the plan

As with the eleventh amendment's experiment "Suspension cadences on other degrees": the close
takes the Full grade only where the cadence is staged, so it is not evaded there; every other
close stays as ruling C139 has it. The notes of the leading note's tritone are annotated as
the eighth amendment has it. The chant's lengthened note carries the source relation
"lengthened for the cadence's suspension".

### 5.5 The switch

One value of the style, group "Cadence profile": **"Suspension cadences between two written
voices"**, off as shipped, with a help card. A second value, "Between two written voices
share" (1 as built), to be fitted by mode if the count overshoots (the ceiling is over his
count in the two Phrygian modes).

### 5.6 What changes in the code

- `ChantCloseLengthening`: a phrase end that fits form 2 is lengthened as one that fits form 1
  is now.
- `CadencePlanner.Plan` (as built: inside `Plan`, through the new
  `CadenceBetweenWrittenVoices`, so that every place that makes cadence plans gets it): at a
  phrase end fitting form 2 the phrase's plan is replaced by the arrival tone, the two
  cadencing voices, the third written voice's part, each voice's prescribed rhythm and pinned
  tones on the chant's last three notes of the phrase.
- No new rhythm figure and no change to the search's rules: the plan uses the figures the
  ninth amendment's suspension uses (the preparation tied over, the resolution on the weak
  minim, one note at the arrival), on two written voices in place of one.
- `StyleProfiles.cs` (two values), the help page, tests, the measuring probes of this document.

### 5.7 What will be measured

The same 240 seeds in eight modes, the switch off and on, by `CadentialTritoneProbe` and
`CadenceOtherVoicesProbe`: suspension cadences a piece on the final and on each other degree
against Palestrina's by mode; which voices make the cadence (section 3.4); the two cadencing
voices after the arrival (3.1); the other voices' tones (3.3); pieces written of 240; the
diminished triad's manner (the 25 figures of the seventh amendment).

## 6. Limitations of stage one, and the simplifications it embeds

What it cannot do:

1. It makes no cadence inside a chant phrase. Cadences stay at the chant's phrase ends, so
   their spacing follows the chant's phrase lengths (about 6 semibreves), not Palestrina's
   spacing (median 8, a quarter of the gaps 5 or less, a quarter 15 or more).
2. It does nothing at the 2.55 phrase ends a piece where neither form fits by pitch, and its
   ceiling stays under Palestrina's count in Lydian (-22%) and Hypolydian (-18%).
3. It changes nothing in the second writing technique, which does not sing the chant.

What it changes:

4. With the switch off, nothing: every seed composes as it does now. With it on, the chant is
   lengthened at up to 4 more phrase ends a piece (its note before the last held a semibreve;
   the note before that lengthened too where the tenth amendment's switch is on), the piece
   grows by an estimated 3 to 5 semibreves, and the same seed gives a different piece.

Simplifications of Palestrina's practice, his to decide:

5. The chant, as the other voice, always holds ONE note through the semibreve before the
   arrival. His other voices do so in 56.0%; they rest through it in 15.8% and move in it in
   28.2%.
6. Which two voices make the cadence is fixed by the tone the chant holds and by the voices'
   ranges (cases A to C). It is not drawn at his shares of section 3.4.
7. In case A the lowest voice always falls a fifth (or rises a fourth) to the arrival tone
   where its range allows. His lowest other voice goes up a tone or a semitone instead in
   27.9%, which puts the sixth under the arrival tone.
8. The arrival's degree is drawn only among the degrees the chant's three notes admit, so the
   style's degree shares are met only as far as the chants allow.

Unknowable until measured:

9. How many of the planned cadences the search keeps. Under the ninth amendment about half of
   the lengthened closes lost their suspension, for reasons not yet found.
10. How many of the 240 pieces are written with three voices planned at more closes, and what
    it does to the diminished triad's manner and the other fitted figures.

## 7. Stage two: inside the chant's phrases (not recommended first)

The same three cases, and form 1, on three chant notes in mid-phrase: a chant note held a
semibreve inside the phrase, the phrase going on after the arrival. Places are plentiful
(section 4.2). Against it: the chant's rhythm is changed in mid-phrase, not only at its
closes; a cadence would stand within 3 semibreves of a phrase end; and the search's plans are
kept one to a phrase, so a second plan inside a phrase needs a new kind of plan. Stage one's
measured count decides whether it is needed.

## 8. Open points for him (one at a time)

1. Build stage one as designed, on its own switch, off as shipped, and measure it?
2. After the measurement: which of the experiments ship on (the tenth amendment's, the
   eleventh's two, this one).
3. Stage two, only if stage one falls short.

## 9. How to reproduce

`CadenceOtherVoicesProbe.Measure`: CADENCE_OTHERS_OUT (the report), CADENCE_OTHERS_CORPUS (the
corpus folder of the Palestrina thread's tree), CADENCE_OTHERS_SETS (label=path;label=path).
`CadenceOtherVoicesProbe.ChantPlaces`: CADENCE_PLACES_OUT, CADENCE_PLACES_SETS
(mode=path;mode=path, each mode's own file of a set), CADENCE_PLACES_PAIRS
(`5>1;5>5;5>3;5>6;4>3;4>5;4>4;2>3` for this document). Sets: s-0375, t-all and r-off in the
scratchpad of session e3209c4d; the two reports of this document, others.md and places.md, in
the scratchpad of session d9fb7c55.

## 10. As built and measured (2026-11-28, ruling C156 twelfth amendment)

His words on the design: "yes, build it on its own switch and measure".

### 10.1 What stands

- Style values "Suspension cadences between two written voices" (off as shipped) and
  "Between two written voices share" (1), group "Cadence profile"; 721 values.
- `CadenceBetweenWrittenVoices` (new), called inside `CadencePlanner.Plan`; the chant's
  lengthening prepares the same closes.
- The three cases of section 5.2, with four choices of the session, his to change:
  1. No close where the chant's last note is the fifth of the arrival (the chant repeats its
     note, or rises from the fourth to the fifth). The arrival tone would stand a fourth
     above the chant in the top voice, which the search writes whole before any voice under
     the chant, and the search refuses it. This was the commonest case.
  2. No arrival on a tone with no perfect fifth above it in the mode (B in the white-key
     modes).
  3. The lowest voice from the fifth holds one note through the chant's held note.
  4. In case B the leading note goes to the top voice first.

### 10.2 The figures (first technique, 240 seeds, eight modes, one pool)

Both sets with the three earlier experiments on and the leading-note-tritone share at 0.375.

| Figure | Palestrina | switch off | deviation | switch on | deviation |
|---|---|---|---|---|---|
| Pieces written of 240 | n/a | 207 |  | 200 |  |
| Suspension cadences a movement (the program: a piece) | 7.56 | 3.22 | -57% | 3.45 | -54% |
| ... on the final | 3.11 | 2.64 | -15% | 2.69 | -14% |
| ... on another degree | 4.45 | 0.57 | -87% | 0.76 | -83% |
| Suspension cadences in 100 semibreves | 7.61 | 2.83 | -63% | 3.02 | -60% |
| The chant is neither cadencing voice (share of the program's cadences) | n/a | 15.8% |  | 22.4% |  |
| Leading note in the top voice, stepping voice the lowest | 7.3% | 0 | -100% | 5.8% | -21% |
| Leading note in the top voice, stepping voice the third voice (the chant's place) | 24.4% | 77.4% | +218% | 70.3% | +189% |
| Both cadencing voices sing on after the arrival | 25.8% | 2.8% | -89% | 5.9% | -77% |
| The leading note's tritone, share of the suspension cadences | 25.1% | 20.0% | -20% | 20.2% | -20% |
| Four voices sound just before the arrival | 67.4% | 74.9% | +11% | 77.1% | +14% |
| The stepping voice comes down a semitone | 16.8% | 20.8% | +24% | 23.6% | +40% |
| The gap between suspension cadences, median, semibreves | 8 | 21 | +163% | 19 | +138% |
| Diminished triads a piece | 5.44 | 2.13 | -61% | 2.18 | -60% |
| Mean distance, 25 figures of the diminished triad's manner (points) | n/a | 9.2 |  | 9.1 |  |

By mode, suspension cadences (each mode's pieces against his movements of that mode):

| Mode | Palestrina, a movement | switch off, a piece | deviation | switch on, a piece | deviation | on: on the final | on: on another degree |
|---|---|---|---|---|---|---|---|
| Dorian | 8.78 | 2.79 | -68% | 2.86 | -67% | 2.50 | 0.36 |
| Hypodorian | 8.00 | 3.63 | -55% | 3.85 | -52% | 2.96 | 0.88 |
| Phrygian | 6.00 | 3.54 | -41% | 3.43 | -43% | 2.52 | 0.91 |
| Hypophrygian | 7.07 | 2.42 | -66% | 2.81 | -60% | 2.42 | 0.38 |
| Lydian | 7.87 | 3.76 | -52% | 3.83 | -51% | 2.65 | 1.17 |
| Hypolydian | 7.81 | 3.17 | -59% | 3.31 | -58% | 3.00 | 0.31 |
| Mixolydian | 6.99 | 3.35 | -52% | 3.61 | -48% | 2.78 | 0.83 |
| Hypomixolydian | 6.89 | 3.03 | -56% | 3.82 | -45% | 2.57 | 1.25 |
| all | 7.56 | 3.22 | -57% | 3.45 | -54% | 2.69 | 0.76 |

### 10.3 Why the count moved so little against the ceiling of 7.2

Each cause was found with a trace of what the planner and the search did at every close.

1. **Timing.** At more than half of the closes whose pitches fit, the chant's note before
   its last is not lengthened: the tenth amendment's rule lengthens the note before it only
   where that makes a minim or a semibreve. Section 4.1 already showed it (7.56 by pitch,
   3.98 with timing). The same rule holds the OLDER cadence to 3.46 of the 6.90 closes a
   piece where its pitches fit, and the older cadence is the one the search keeps: 3.22
   written of 3.46.
2. **The chant's repeated last note** (choice 1 of 10.1), the commonest case among the
   closes that fit.
3. **The search writes one voice at a time.** The preparation is a fixed tone the voice's
   line must reach; at most plans the search gives it up at the eighth refusal, for a
   forbidden leap or an upward leap from an accented crotchet. The lowest voice's held note
   is refused where the top voice, written first, strikes against it.

### 10.4 Three forms built, measured and taken out again

| Form | Suspension cadences a piece | Pieces written of 240 |
|---|---|---|
| Switch off | 3.22 | 207 |
| First build (no correction) | 3.61 | 197 |
| The leading note in the second voice, its voice bound, no close on the chant's fifth | 3.61 | 190 |
| The voice with the leading note bound, and the search told the lower voice's planned tone | 3.71 | 160 |
| The same, not bound | 3.56 | 190 |
| As it stands (10.1) | 3.45 | 200 |

"Bound" means the search goes back over the voice's notes before the preparation instead of
giving the cadence up at the eighth refusal; it kept the preparations and cost pieces to the
60-second limit. The first build's 3.61 included arrivals on B and plans the search then
gave up after the chant had been lengthened for them.

### 10.5 A fault found on the way, older than this work, not repaired

In 16.9% of the program's suspension cadences with a stepping voice (0.46 a piece with the
switch off, 0.50 on) another voice steps down onto the arrival tone together with the
stepping voice: the same step in octaves or at the unison. Palestrina's movements show 0.0%.

### 10.6 Reading, and the next question

The experiment is not worth shipping on as it stands. The larger lever is cause 1: the timing
rule holds back the cadence that already works. If the chant's lengthening were widened (the
two notes before the held note lengthened where one is not enough), the older cadence alone
could reach up to 6.9 closes a piece by pitch, and the search keeps about nine in ten of
those it is given. That changes the chant's rhythm at more closes and is his to decide.

Sets: u-off (switch off), final-on (as it stands), u-on, v-on, w-on, x-on (the forms of 10.4)
in the scratchpad of session e3209c4d; reports final-cadences.md, final-others.md in the
scratchpad of session d9fb7c55. Audition pieces and their guide:
`E:\ZylaphonX\ZyComps\Cadence between written voices 2026-11-28`.

## 11. The chant's two notes before the held note lengthened (2026-11-28, ruling C156 thirteenth amendment)

His answer to the question of 10.6: "yes, build it on its own switch and measure".

### 11.1 What stands

Style value "Chant two notes before lengthened for the suspension"
(`CadenceProfile.ChantTwoNotesBeforeLengthenedForTheSuspension`, shipped NO; read only while
"Chant note before also lengthened for the suspension" is yes). Where lengthening one earlier
note cannot put the chant's held note on a bar's start with whole minims before it,
`ChantCloseLengthening.TwoNotesBeforeNeed` lengthens the two notes before the held note: each
stays as it is or becomes a minim or a semibreve, never shorter than it was; of the pairs of
lengths that fit, the one that adds least time is taken, and of two that add the same, the one
that adds less to the earlier note. The planner and the search are unchanged.

### 11.2 The figures (first technique, 240 seeds, eight modes, one pool)

Every set has the three earlier experiments on and the eighth amendment's share at 0.375.
"off" = this switch off; "two notes" = this switch on; "two notes and between" = the twelfth
amendment's switch on as well. Each deviation is against Palestrina's figure.

| Figure | Palestrina | off | deviation | two notes | deviation | two notes and between | deviation |
|---|---|---|---|---|---|---|---|
| Pieces written of 240 (Palestrina: movements) | 499 | 207 | | 208 | | 204 | |
| Suspension cadences a piece | 7.56 | 3.22 | -57% | 6.25 | -17% | 6.81 | -10% |
| ... on the final | 3.11 | 2.64 | -15% | 5.24 | +68% | 5.25 | +69% |
| ... on another degree | 4.45 | 0.57 | -87% | 1.02 | -77% | 1.56 | -65% |
| Suspension cadences in 100 semibreves | 7.61 | 2.83 | -63% | 5.24 | -31% | 5.63 | -26% |
| Semibreves a piece | 99.4 | 113.6 | +14% | 119.3 | +20% | 120.9 | +22% |
| Gap between suspension cadences, median, in semibreves | 8 | 21 | +163% | 14 | +75% | 13 | +63% |
| The stepping voice comes down a semitone, a piece | 1.04 | 0.57 | -45% | 1.00 | -4% | 1.26 | +21% |
| The leading note's tritone, cadences a piece | 1.90 | 0.64 | -66% | 1.29 | -32% | 1.49 | -21% |
| The leading note's tritone, share of the suspension cadences | 25.1% | 20.0% | -20% | 20.7% | -18% | 21.9% | -13% |
| Four voices sound before the arrival | 67.4% | 74.9% | +11% | 72.0% | +7% | 74.7% | +11% |
| The leading note above the stepping voice (7-6) | 61.9% | 83.3% | +35% | 84.3% | +36% | 84.2% | +36% |
| Diminished triads a piece | 5.44 | 2.13 | -61% | 2.60 | -52% | 2.72 | -50% |
| The diminished triad's manner, mean gap in points | | 9.2 | | 9.3 | | 10.7 | |

By mode, suspension cadences a piece (each mode against Palestrina's movements of that mode):

| Mode | Palestrina | off | deviation | two notes | deviation | two notes and between | deviation |
|---|---|---|---|---|---|---|---|
| Dorian | 8.78 | 2.79 | -68% | 5.69 | -35% | 5.81 | -34% |
| Hypodorian | 8.00 | 3.63 | -55% | 6.96 | -13% | 7.11 | -11% |
| Phrygian | 6.00 | 3.54 | -41% | 5.96 | -1% | 6.70 | +12% |
| Hypophrygian | 7.07 | 2.42 | -66% | 4.75 | -33% | 5.38 | -24% |
| Lydian | 7.87 | 3.76 | -52% | 7.50 | -5% | 7.67 | -3% |
| Hypolydian | 7.81 | 3.17 | -59% | 6.10 | -22% | 6.50 | -17% |
| Mixolydian | 6.99 | 3.35 | -52% | 6.82 | -2% | 7.95 | +14% |
| Hypomixolydian | 6.89 | 3.03 | -56% | 6.31 | -8% | 7.55 | +10% |

By mode, where they fall, with "two notes" on:

| Mode | Palestrina, on the final | the program | deviation | Palestrina, on another degree | the program | deviation |
|---|---|---|---|---|---|---|
| Dorian | 3.36 | 5.12 | +52% | 5.42 | 0.58 | -89% |
| Hypodorian | 3.15 | 5.37 | +70% | 4.85 | 1.59 | -67% |
| Phrygian | 1.76 | 4.69 | +166% | 4.24 | 1.27 | -70% |
| Hypophrygian | 1.36 | 4.08 | +200% | 5.71 | 0.67 | -88% |
| Lydian | 3.20 | 5.00 | +56% | 4.67 | 2.50 | -46% |
| Hypolydian | 3.71 | 5.73 | +54% | 4.10 | 0.37 | -91% |
| Mixolydian | 2.99 | 6.23 | +108% | 4.00 | 0.59 | -85% |
| Hypomixolydian | 3.64 | 5.59 | +54% | 3.25 | 0.72 | -78% |

### 11.3 Reading

The timing rule was the lever. The count of suspension cadences now stands near Palestrina's
(five modes within 13% with this switch alone). The placing does not: the chant ends most of
its phrases on the final, so the program's cadences stand on the final two thirds over his
count and on the other degrees at a quarter to a third of his. The chant's rhythm is changed
at about twice as many phrase ends, and the piece is about six semibreves longer.

### 11.4 A fault measured on the way, older than all of this work (ISS-264)

Two voices strike together, both moving the same way, an octave, a unison or a perfect fifth
apart before and after (`CadenceOtherVoicesProbe.Measure`, a new section):

| Figure | Palestrina | off | deviation | two notes | deviation | two notes and between | deviation |
|---|---|---|---|---|---|---|---|
| Into a suspension cadence's arrival, in octaves or at the unison (share of the cadences) | 0.0% | 31.7% | n/a | 30.4% | n/a | 31.6% | n/a |
| Into a suspension cadence's arrival, in fifths (share of the cadences) | 0.0% | 2.9% | n/a | 3.1% | n/a | 3.2% | n/a |
| Into a suspension cadence's arrival, either (share of the cadences) | 0.1% | 34.2% | +64500% | 33.2% | +62558% | 34.3% | +64702% |
| Anywhere in the piece, in octaves or at the unison, a piece | 0.03 | 83.5 | +277588% | 79.9 | +265586% | 80.0 | +266115% |
| Anywhere in the piece, in fifths, a piece | 0.03 | 56.4 | +165482% | 55.0 | +161468% | 55.4 | +162535% |
| Anywhere in the piece, either, in 1,000 moments where two voices both move | 0.23 | 181 | +78165% | 176 | +75883% | 176 | +75702% |

The second writing technique (235 pieces): 32.9 and 14.5 a piece, 148 in 1,000. The search
prices such motion and never refuses it, and a cadence plan's pinned tone is taken whatever it
costs. The twelfth amendment's "doubled step" (10.5) is one part of this.

Sets: m-two (two notes), m-two-between (two notes and between), aud13 (the audition pieces'
set) in the scratchpad of session e3209c4d; reports thirteenth-others.md and
parallels-by-technique.md, and the scripts print-bars.ps1 and check-parallels.ps1, in the
scratchpad of session d9fb7c55. Audition pieces and their guide:
`E:\ZylaphonX\ZyComps\Suspension cadences 2026-11-28`.

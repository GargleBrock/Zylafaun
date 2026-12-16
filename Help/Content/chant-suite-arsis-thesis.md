# Arsis / Thesis

The suite-wide arsis–thesis breath, in pitch and in tempo. Every unit and phrase
without an override of its own follows these values. OK lands them; Generate
again to hear a change.

## Registral breath

Breath in the pitch dimension:

- **Registral Bias** — a positive value makes the melodic line climb (arsis); a
  negative value makes it settle (thesis). Above 0, one ordinary word of each phrase
  becomes the phrase's apex word and climbs above the reciting tone: at +1 two scale
  steps above it (three in mode 2, four in mode 5), which is where the highest tenth of
  the antiphons' phrases stand; that word is given the notes the climb and the return
  need, so the phrase grows by about three notes. Below 0 the generated words of each
  phrase are held down: at −1 to the reciting tone itself, where the lowest tenth of the
  antiphons' phrases stand. Between, a part of a step is taken in a part of the phrases.
  The mode's own range still bounds the climb.
- **Registral Weight** — how strongly the effect is applied, 0 to 1. 1 to start with,
  so the Registral Bias acts at the value it shows; at 0 the Bias does nothing.

**Only stochastically-generated words are reshaped.** Words drawn from the
cento formulas or from the corpus are not affected. For the clearest test, push
the Realization Vector slider to the Stochastic end before regenerating.

**Only the Walker's words are reshaped.** With the Profile / Walker button (the
Mode & Mode Framework lane) on PROFILE the registral breath does nothing; set it
to WALKER.

How far the Bias moves each phrase's highest note is set in the Walker tab of the
Mode & Mode Framework pane, group Gravity: **Registral crest reach** (1 to start with;
at 0 the Bias only leans the moves, which moves the line very little), **Registral
hold** and **Crest word notes**.

A rising opening phrase (Intonation, Deep Intonation, Finalis Intonation) always
ends its first word on the tenor. (The Contour gate box this once needed was
removed on 2026-11-07; the contour path is always on.)

## Rhythmic breath

Breath in note length, in every rhythm (under Pseudo-metric, in the tempo: see
below). The Thesis Ritardando's and the Arsis
Urgency's effects are each one's value times the **Rhythmic Weight**; at a weight
of 0 neither acts.

- **Thesis Ritardando** — the notes approaching each cadence slow. At 1 (with the
  weight at 1) the cadence note sounds the Ritardando Depth times the length of the
  slowing's first note. The slowing is the THESIS: the word that carries the
  cadence, from its first note (at most the eight notes before the cadence note);
  the words before it are the arsis. A slowed phrase is longer. 0.5 to start with.
- **Ritardando Depth** — how deep the ritardando goes at full Thesis Ritardando, ×1
  to ×4: the cadence note against the slowing's first note, as they sound, whatever
  lengths the rhythm drew. ×2 (twice as long) to start with.
- **Arsis Urgency** — how hard the arsis hurries, 0 to 1 (with the weight at 1, the
  quickest notes twice as fast — half their drawn length). Where it acts is read
  from the shape of the notes, described below. Each accelerando is measured as it
  sounds, against its own beginning: at 1 its first notes sound the Top Speed times
  (×2: twice) the length of its fastest notes, and where the rhythm drew them
  shorter, or the fastest notes cannot get shorter, the first notes are lengthened.
  0.5 to start with.
- **Melodic Opening** — how strongly the arsis acts, 0 to 1, in a phrase that opens
  melodically rather than into a recitation (0.5 to start with). Not scaled by the
  weight.
- **Melisma** — how strongly the arsis acts on a melisma, 0 to 1 (0.5 to start
  with). Not scaled by the weight.
- **Rhythmic Weight** — how strongly the Thesis Ritardando and the Arsis Urgency
  act, 0 to 1. It also adds to the depth of each phrase's loudness rise and fall
  (Arsis Thesis Strength, in the Dynamics drawer), more for a longer phrase. 1 to
  start with.

A new or cleared suite starts with the ritardando and the arsis on at half: Rhythmic
Weight 1, Thesis Ritardando 0.5, Ritardando Depth ×2, Arsis Urgency 0.5, Top Speed
×2. In Free Metric that makes a phrase's last note about 1.4 times as long as the
rhythm drew it, the note before it half as long again as the phrase's usual
note, an opening's first notes a third longer than its quickest, and the piece about
15% longer. The Registral Bias starts at 0, which leaves each phrase type's own
contour, and the Registral Weight at 1.

### Under Pseudo-metric: the tempo, not the lengths

Under **Pseudo-metric** the arsis and the thesis do not touch the written notes: every
length stays as the rhythm drew it (written at twice it, the ordinary note a
crotchet). They play through the TEMPO
instead. Each note the arsis or the thesis would have made longer or shorter is
played that much slower or quicker, so it sounds as long as it would under Free
Metric with no grid. The tempo is saved with the melody as its tempo curve, which
the piano roll's Tempo lane shows and its playback follows. The whole curve is set so
that the chant's crotchets, notes and rests together, last the Crotchet slider's
length on average: the chant takes as long as it would at that tempo with no curve,
its recitations quicker and its cadences slower.

No crotchet is quicker than 288 ms (208 BPM, the top of the Tempo lane) or slower
than 800 ms (75 BPM, the Crotchet slider's longest). A note that would pass either is
held there, and the other notes are set again so the average stays; near either end
of the Crotchet slider the curve has less room to move, and at 800 ms it is flat.

### How the arsis reads the notes

- **A recitation** is a note sounded at least three times, twice in a row at least
  once, with no other note between but one a step away and back. Its first note
  runs at drawn speed (after an initium leading into it, a little quicker), the
  next quicker, and from the third it runs at the full quickening. A note a step away and back slows slightly (it keeps half the
  quickening around it), and the recitation recovers over the next two notes. Its
  last note before what follows eases back (the consequent slowing). Every
  recitation is shaped so, including one reached by a descent.
- **A phrase opening into a recitation** — on one, or with an initium rising to one
  within its first ten notes without going above it — takes the arsis at full
  strength, and its notes before the recitation are a little slow (up to a quarter
  longer), so the quickening has room to grow.
- **A phrase opening melodically** takes the arsis at the Melodic Opening strength:
  its recitations quicken that much less, and its first rise of two steps or more
  within its first ten notes quickens toward its top, eases there, and slows as it
  descends, as in a melisma.
- **In a melisma** (a Cauda, an Internal Melisma, a Terminal Melisma Appendage — a
  generated chant has no text, so a melisma is known by its word kind) every rise
  of two steps or more quickens from its first note to its top; the top of a rise
  of three steps or more eases (it keeps half the quickening); the descent after it
  slows back to drawn length by its foot. At the Melisma strength.
- **The word carrying each cadence** — a Termination, a Mediatio, a Preparatio, a
  Cauda, or a recitation word that ends its phrase; at most its eight notes before
  the mark — keeps its lengths (it is the thesis); the words before it quicken right
  up to it. An initium ending inside a phrase holds nothing: an initium is arsis.
  Everything else runs as drawn.

The amounts and note counts above are where the **Arsis Shape** drawer starts.

The Arsis Extent slider (a share of each phrase's time) is gone: the shape of the
notes decides where the arsis acts.

## Arsis Shape

The drawer below Arsis / Thesis sets how far each change goes and how many notes it
takes, so the changes can be made greater and sharper. Every amount is measured
against the Top Speed's quickening; an amount above 100% takes a note past its
drawn length, slower than drawn. All act at full Arsis Urgency and Rhythmic Weight,
less of either, less of them.

- **Top Speed** — how fast the quickest notes run, ×1 (drawn speed) to ×4 (four
  times as fast). ×2 to start with. It is also the ratio each accelerando keeps
  between its first notes and its fastest, as they sound.
- **Opening Hold** — how much longer than drawn the notes before an opening
  recitation are, 0 to 100%. 25% to start with.
- **Recitation Onset** — in how many notes a recitation reaches the Top Speed, 1 to
  6. 3 to start with; at 1 its first note is already there.
- **Step-away Slowing** — how much of the quickening a note a step away and back
  gives up, 0 to 150%. 50% to start with; 100% is drawn length.
- **Step-away Recovery** — in how many reciting notes after it the recitation is
  back at full speed, 1 to 6. 2 to start with.
- **Recitation Ease-out** — how much of the quickening a recitation's last note
  gives up, 0 to 150%. 50% to start with.
- **Rise Onset** — in how many notes a rise reaches full speed from its first note,
  1 to 6; *entire* (0) spreads it over the entire rise, which is where it starts.
- **Top Ease** — how much of the quickening the top of a rise of three steps or
  more gives up, 0 to 150%. 50% to start with; above 100% the top lingers.
- **Descent Reach** — in how many notes the descent after a top slows back, 1 to 6;
  *entire* (0) spreads it over the entire descent, which is where it starts.
- **Descent Slowing** — how much slower than drawn the descent ends, 0 to 100%.
  0 to start with: back to drawn length and no further.

Lengths stay on the rhythm's grid, never below one step; under Free Metric the grid
is its Granularity. Under Pseudo-metric the shape is played through the tempo (above),
with no grid.

The Rhythm Tuning page's Phrase Ramp (Accel ← 0 → Decel, and its Abrupt box) is
gone: its slowing into the cadence is the Thesis Ritardando's, and its slow start
the Arsis Urgency's.

**Under Solesmes** the Thesis Ritardando and the Arsis Urgency also set that
rhythm's shaping by melodic direction, which used to be set on the Solesmes page:
the last note of an ascending run is shortened by up to 40% (Arsis Urgency), the
last note of a descending run lengthened by up to half (Thesis Ritardando). With
both at 0 that shaping is off.

Whatever the sliders, the notes approaching a cadence never get shorter: from
eight notes before the cadence note up to it, each note is at least as long as
the one before it, in every rhythm.

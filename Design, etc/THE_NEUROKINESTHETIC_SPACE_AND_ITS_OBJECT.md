# The Neurokinesthetic Space and Its Object

*Consolidated design, 7 October 2026. Compiled from the Neurokinesthetics as Motion
notes of 2 October and the design conversations of 3 to 6 October
(recorded day by day in TURBULENCE_DIMENSION.md). The rulings file,
RULINGS.md, remains the authority; where this document names a ruling it
gives its number and says in plain words what it ruled. Nothing here is
new; everything here is settled or marked open.*

*Updated later on 7 October from two further conversations of the same
day: an examination of section 0's caution, which corrected it (section 0 is rewritten accordingly), and the
spans thread's readings of Beethoven's First and Fourth Symphonies
(sections 1.2, 2.2 and 8). Nothing in either conversation is ruled.
Everything taken from them is marked as his words, as a reading offered
to him, or as an open question.*

## 0. How literally to take the formulas

The model describes musical feeling as the motion of a body carried
through a space of felt qualities, and it writes that motion with the
form of Newton's laws. Two cautions govern how that is to be read, and
they come first because everything after them depends on them.

**The body feels solid-body motion, not physics.** Weight, momentum, a
jolt, rocking, settling: these are felt. Fluid mechanics, energy
cascades and spectral slopes are not, and they appear in this design only
as scaffolding that may suggest the shape of a formula and may never
carry a parameter the ear is asked to set (ruling D307).

**The formulas are analogies, and friction and drag belong to them.**
Two statements of his, both of 7 October, are read together here. The
second was made on examining the first, and it corrects how the first
is to be taken.

The first (ruling D338): the relationship between the formulae of
physics and physical experience "is in some strange area between the
actual formulas that we have derived here and how it's experienced,
which is (culturally) subjective. We need to be very careful about how
literally we take the Newtonian formulas that are the analogies to what
we experience in our bodies."

The second (his words; not yet entered in the rulings file): "Friction
and drag are innate to lived experience."

Read together they say this. What a body feels is that things need a
continuing push and come to rest of themselves. That is not a departure
from the laws; it is the laws with friction and drag left in, their
heavily damped case, where a steady push gives a steady speed and
motion dies away when the push stops. What no body has ever felt is the
frictionless textbook idealisation. So the care about literalness falls
first on the idealisation, not on the laws: a formula without a
dissipation term is not a fair source for the analogy at all, and a
formula with one is closer to experience than the bare caution
suggests. Some of the gap between formula and experience comes from
missing or misjudged damping, and that part is repaired in the formula,
not set aside as subjective.

Two consequences are carried through the rest of the document (readings
offered to him, not ruled). **Momentum decays:** a pattern continues
only while energy keeps being put in, so continuation costs something.
**Rest is the default:** coming to rest needs no explanation; what needs
explaining is whatever keeps the music moving.

**"Culturally subjective" holds three layers, and only one of them is
subjective in the strong sense.** This too came from examining the
first statement, and is offered to him, not ruled:

| Layer | What it is | How widely shared |
|---|---|---|
| bodily | weight, effort, breath, gait; friction and drag | by nearly everyone |
| learned | the expectations of a style: tonal pull, cadence | within a culture; stable and measurable |
| personal | what differs from one listener to the next | not shared |

The learned layer is the one the formulas can most usefully describe,
and it is where this design already places the corpus: the centers of
section 1.3 and the style predictor of section 5.2 are both
measurements of it. The bodily layer is what makes the analogy an
analogy to something. Only the personal layer is beyond the reach of
both, and it is where his ear has the last word.

The formulas are also more than analogies in one respect. Once a formula
is in the program and produces numbers it is a model, and it owes a
test. The ruling says as much: the formulas are hypotheses about the
shape of experience, kept because they can be fitted and tested.

So three strata are kept apart throughout:

| Stratum | What it holds | How it is checked |
|---|---|---|
| **Measured** | quantities read from the notes: attack rates, the sizes of melodic moves, the sonority's dissonance, voices' ranges and spacing | by the corpus; deterministic |
| **Formal** | the laws of motion and the estimators built on them: a dynamical skeleton whose parameters are fitted, whose terms carry felt names so the ear can judge them | by fitting: can the skeleton recover laws planted in synthetic data, and does it beat a null model on held-out phrases |
| **Felt** | the experience itself: bodily, learned and personal (the three layers above) | by audition, his ear within his culture; the only check that the analogy holds |

Naming a term for a felt thing does not make the formula the feeling.
Where the literal reading of a formula and the felt reading diverge, the
felt reading wins and the formula is amended or demoted to scaffolding.
Where they agree, the agreement is a finding about this listener and
this idiom, not a law. Every mechanical term below is to be read with
that in mind.

### 0.1 What this caution leaves open

**Open, asked of him and not yet answered:**

1. **What carries over from formula to feeling?** "Be very careful" is a
   caution, not a rule. The proposal: orderings carry over (this moment
   has more pull than that one); exact magnitudes and ratios do not;
   constants are settings tuned to a repertoire, not facts. Against it
   stands section 2.2, which holds the damping ratio and jerk to be
   candidate constants of a style, and those are ratios. An answer of
   "orderings only" would demote them to settings.
2. **Is the drag one fixed amount, or does it vary with style and
   tempo?** As the design stands, each context's well has its own
   damping ratio, and the damping ratio does not change with tempo while
   the fitted damping does (sections 2.2 and 2.3). Whether that is the
   answer he wants is his to say.

## 1. The space

### 1.1 Dimensions and what may be done with them

A neurokinesthetic dimension is one quality the music can have more or less of, and
the dimensions are of different kinds. Each kind allows different
arithmetic:

| Kind | Example | Meaningful | Not meaningful |
|---|---|---|---|
| ordinal | cadence grade: full, weakened, evaded | compare, rank, take a median | differences, averages |
| categorical | mode; a function label | equality, frequency | order, distance |
| cyclic | pitch class; position in the measure | differences modulo the period; a circular mean | an ordinary mean; a linear order |
| interval or ratio | register in semitones; activity; tension | differences, means, scaling | — |

A distance across several dimensions is meaningful only inside a
declared view: the chosen dimensions are all interval or ratio, their
units are ruled into a common one, and the view is valid within a stated
context, never across contexts. Such a view is a derived reading of the
state, never the state itself (settled decisions S1 and S3 of the Neurokinesthetics
as Motion notes). The signed per-dimension differences are always
recorded alongside any distance, because a distance says how far and
not in which direction.

### 1.2 The layered state

The state is not flat. A **discrete layer** selects a regime (the mode,
the span function in force at a given level — Opening, Tasis or Closure
— the cadential position) and a **continuous layer** is the trajectory
experienced inside that regime. The same tension means different things
under Opening and under Closure. The span functions themselves are the
subject of the companion document, *Opening, Tasis, Closure*; here they
are the contexts that shape the landscape.

Three refinements stand (settled decision S5):

- The useful split is *contextualize* versus *measure*, not discrete
  versus continuous. Cyclic dimensions are continuous. Some discrete
  readings, cadence grade among them, are coarse readings of a
  continuous quantity and belong to the measured layer.
- A context is a **distribution of belief** over categories, not a
  label: a mode shift is felt as an event, a key can stay ambiguous, and
  some changes are recognized only in retrospect. The first four bars of
  Beethoven's First Symphony are heard as F, then A minor, then G, and
  as C only afterwards.
- If the span function were inferred from the continuous dimensions and
  then used to read them, the analysis would feed on itself. It needs
  evidence from outside the neurokinesthetic coordinates. For Palestrina that
  evidence is rule-detected cadences and points of imitation (ruling
  D309, which replaced the earlier proposal of text phrases, since this
  corpus carries no text).

The spans thread's readings of two Beethoven first movements add three
cautions to this layer. None is ruled. The readings were first made
from memory; they have since been checked against note files and, for
the Fourth, against Mark Ferraguto's Cornell dissertation of 2012, and
what follows is the checked wording (the companion document, sections 6
and 7, has the detail; bar numbers are the printed score's).

- **The evidence must be indexed by level.** A cadence detector finds a
  dominant resolving to its tonic, in F, in bar 1 of the First Symphony.
  At the span of the introduction that gesture does not close anything:
  the key it settles in is not the movement's. Evidence that answers
  the lowest level answers the wrong question for every level above it.
- **A span function cannot be read from a snapshot.** The First shows
  that a resolution with nothing before it is not a close. The Fourth
  shows that sitting quietly on the tonic note is not a close either:
  its slow introduction begins on the note B-flat alone, the tonic note
  itself, held through bar 5 and again through bars 13 to 18, and for
  its first twenty-four bars the harmony moves very little, yet the
  music is unresolved, not closed. (From bar 25 to bar 35 the chord
  changes almost every bar.) Closure is a process, a descent with loss
  of energy, and it needs a history.
- **Tension can be stored in the belief, not in the position.** In
  those first twenty-four bars the body sits at or near the rest point.
  What is unsettled is the landscape: major or minor, and, once the
  G-flat is respelled as F-sharp at bars 17 to 18 and the music stands
  on the dominant seventh of B minor, which key at all. B minor itself
  never sounds; that dominant goes to G major at bar 25. A context held
  as a distribution of belief can carry that; a label cannot.

### 1.3 Scale: the center of every dimension

Every interval dimension needs a point that counts as "nothing
remarkable" and a unit of distance from it. The corpus mean is that point
and the corpus standard deviation is that unit, computed per context,
and the ear moves either off center (settled decision S2; the C92 rulings
scope this to the style measured, Palestrina).

Setting a center is consequential, and the consequences are these:

1. It fixes where participation in turbulence begins (section 6).
2. It is the style half of the amelioration (section 5): whatever the
   idiom does habitually sits at zero and never reads as turbulence.
3. It is the unit of every tolerance and gap on that dimension, and
   under the laws it sets the mass of that dimension: a narrow spread is
   "heavy," because a small change is a large move in its units. The
   dimensionless quantities (the damping ratio, the natural frequency,
   jerk) do not depend on it.
4. It is what makes fitting possible at all: only ratios are
   recoverable unless one scale is fixed by ruling, and the center fixes
   it.
5. It comes in sets: per dimension, per context.
6. It limits comparison across idioms to dimensionless quantities.
7. It anchors the ear's adjustments, which are offsets from it; if the
   center later moves, the offsets must be re-expressed or re-auditioned.
8. It is binding data, shipped as tables.

### 1.4 Distinction of states

Whether two moments are the *same* state is a question of identity, not
distance: a per-dimension equality test fitted to each kind, a ruled set
of participating dimensions, the identifications that hold for neurokinesthetics
(octave equivalence, voice exchange, transposition), and an index by
level. Exact equality is perceptually wrong and tolerance breaks
transitivity, so classes are regions with **graded membership** near
their thresholds and **hysteresis** (enter at one threshold, leave at a
lower one) so that a trajectory at a boundary does not flicker (settled
decision S4). Under the laws, hysteresis is inertia.

## 2. The object and its laws

### 2.1 The carried body

The object is the body carried through the neurokinesthetic space. Its motion has
three parts, and the decomposition is meaningful because the body feels
them differently (ruling D307):

| Part | Felt as | In the model |
|---|---|---|
| the mean | **carried**: smooth travel | the trajectory the laws govern |
| the periodic | **rocked**: a swing, a boat on regular swell; predictable, calming | the amelioration (section 5) |
| the remainder | **jostled**: a cart on a rough road; unpredictable | turbulence (section 3) |

### 2.2 The laws, as analogy

The form of the laws is

    M·x″ + C·x′ + ∇V(x; context) = f(t)

read, with section 0's caution, as follows:

| Term | Formal role | Felt name (analogy) |
|---|---|---|
| x(t) | the object's position in the continuous layer | where the body is |
| M | the mass matrix, which is also the metric; set by the centers of section 1.3; may be context-dependent and non-orthogonal | weight; how hard each dimension is to move in |
| C | damping | why music comes to rest |
| V(x; context) | the landscape; one quadratic well per context as the starting form, with a rest point, a stiffness and a damping ratio; more wells only if the single well fails | stability; the finalis, the cadence goal; stored obligation as potential energy |
| f(t) | the driving force; three families: impulse, periodic, continuous | what the composer or generator injects |

The laws are dissipative and driven, not energy-conserving (S6).
Discrete contexts change the landscape, not the coordinates; an abrupt
context change delivers an impulse. Cyclic dimensions are angle
coordinates. The mapping of felt terms (Opening as injection of energy,
Tasis as being held off equilibrium, Closure as descent into a well with
dissipation) is set out in the companion document.

That the laws are dissipative is, by his statement of 7 October, part of
the analogy and not a convenience of the mathematics: friction and drag
are innate to lived experience (section 0).

The Fourth Symphony strains the mapping of felt terms in two places
(the spans thread's reading, since checked; not ruled). Its first
movement begins with thirty-five unresolved bars, and the injection of
energy comes only afterwards, when all seventeen parts enter on the
dominant seventh at bar 36, still inside the slow section, three bars
before the Allegro (Ferraguto: at full volume, with trumpets and
timpani heard for the first time): the reading called this "the Opening
after the Tasis". And its recapitulation reaches the rest point with
all parts at once at bar 333, after twenty-eight bars of the tonic
chord with its fifth in the bass and the timpani holding the tonic note
from bar 311, so that the reading called arriving home there "an
Opening and not a Closure". Position in the span and
injection of energy coincide in the First and come apart in the Fourth.
A context therefore cannot be told from where the body is, nor from how
much energy it has, but only from which way the energy is going. The
question this raises is in section 8.

He has since answered that question (ruling D339, 7 October): Opening
is defined by position, it occurs only at the beginning of a work or of
a major section such as a movement, and it is a different kind of thing
from Tasis and Closure. So the two places named above are not Openings.
The injection of energy at the outburst and at the recapitulation is
still there in the reading, as an impulse of the driving force, and it
now has no name. The mapping "Opening as injection of energy" earlier
in this section no longer stands as written.

One invariance matters for everything that follows: stretching time by a
factor scales the acceleration term and the velocity term but leaves the
damping ratio unchanged, and rescaling a coordinate leaves it unchanged
too. The damping ratio is therefore a candidate constant of a style, and
so is jerk (section 3.3); both survive changes of tempo, of center, and
of the clock.

### 2.3 Time

The laws run in **real time**, not musical time (S7). The corpus is
notation, so a tempo is assumed (for Palestrina a tactus of about 60 per
semibreve, tested over roughly 45 to 80), and the fitted mass, damping
and stiffness depend on it, while the damping ratio does not.

Everything time-dependent reads its time through **one clock function**
that maps notated position to seconds (ruling D305). Today that function
is tempo times note values. **Experienced time**, real time warped by
what fills it, was raised and then rescinded by him as too complex for
now; it is parked, with its design kept, as a second function to be
substituted at that one seam when wanted. Nothing downstream would
change.

The **window** over which fluctuations are measured is the smoothing
scale that splits the smooth path from the fluctuation (S8). It is a
sliding real-time window; Palestrina's defaults are four seconds wide,
sliding by a quarter of its width, and they are the idiom's parameters,
not constants of the core (ruling D325). Its width is the one knob
besides tempo whose change moves energy between "the object moved" and
"the texture roiled," and it is varied as a sensitivity check whenever
the fit is run.

## 3. Turbulence

### 3.1 Definition

Turbulence is the part of the music's fluctuation that a listener could
not have predicted: what is left of the jostling after the smooth path
is subtracted and the rocking is removed (rulings D300 and D311). It has
two components, both his: **investment** and **jerk**.

The name collides with the harmonic turbulence quantity already in the
program (the sonority's dissonance, Turbulence + Resonance = Total
tension). The collision is lived with; where confusion is possible the
documents say neurokinesthetic turbulence and harmonic turbulence. The harmonic
quantity is one of the governed aspects below.

### 3.2 Investment

Investment is purely the **fraction of the governed aspects
participating** in turbulence, an unweighted count, so no ruling is
needed to combine measures (D300). With five aspects it takes the values
0, one fifth, two fifths, and so on. It moves in steps; the smoothing of
section 2.3 carries them.

For each aspect the pipeline is fixed (ruling D308):

1. The notes give the aspect's **fluctuation**: its departure from its
   own local average, the average supplied by the window; measured as
   the variance of the remainder in corpus-standard-deviation units.
2. The **amelioration** removes the part of that fluctuation explained
   by repetition and by style (section 5).
3. The remainder is tested against the aspect's **threshold**, with
   hysteresis (section 6).
4. The aspect participates or not; the participants are counted.

A noted alternative, kept at his interest and not computed: investment
as the mean of the aspects' fluctuation shares, breadth and depth
together. The two are the sharp and soft ends of one ramp-width knob;
the count is the sharp end.

### 3.3 Jerk

Jerk is the **texture** of the roughness: 0 is homogeneous, rough at one
scale only, the washboard; 1 is fractal, rough at every level, the rocky
trail. His word is the body's own: what a carried body feels in a
vehicle is the change of acceleration, not the speed.

Jerk is read on a **ladder** of levels. For now the ladder has two rungs
(ruling D321): the **surface**, where every melodic move counts, and the
**reduced line**, where only structural notes remain. A note is
structural at the second rung by the **tactus rule** (D323, on trial): it
is attacked on a tactus beat, or it lasts a tactus or more; for Palestrina
the tactus is the minim. Rhythm alone decides; nothing harmonic enters.
Deeper rungs, the nested span levels, join when the span analysis
exists to supply them.

Jerk's **formula** is survival (D324): the roughness of the reduced line
divided by the roughness of the surface, clipped to the range 0 to 1;
with more rungs, the average survival from each rung to the next. A
smooth line under a rough surface reads 0: bumps on the path. A line as
rough as its surface reads 1: the path itself zigzags. Jerk is a ratio of
like to like, so it needs no corpus center and compares across idioms.

## 4. The governed aspects: the Palestrina binding

### 4.1 The five

The aspects are what can be turbulent. They belong to the idiom, not the
core (the Neurokinesthetics as Motion architecture, §8). For Palestrina, five (rulings
D301, D302, D304, D320):

| Aspect | What its fluctuation is |
|---|---|
| **rhythmic surface** | the attack rate (every attack, his "voice events") speeding up and slowing down around its local average |
| **contour** | the change in the signed melodic move from one move to the next, divided by the duration of the note the move departs from; taken over every move at the surface |
| **ambitus** | each voice's own range widening and narrowing from window to window |
| **harmonic turbulence** | the sonority's dissonance quantity jumping around its local level |
| **close spacing** | the gaps between adjacent voices opening and closing |

Imitation is not an aspect; it is the cross-voice moderator (section 5).
Text rate was proposed and withdrawn: the corpus carries no text, and
counted as every attack it is the rhythmic surface under another name.
Voice crossing was dropped as a by-product of close spacing and voice
count.

### 4.2 Why contour is measured that way

His statement (ruling D301): a sequence with many leaps going randomly
up and down is more turbulent than one whose leaps run in one
direction. Mean step size cannot hear that; the change in the signed
move can. His test case (ruling D319): leaps timed short–long, a
sixteenth then a dotted eighth, feel much jerkier than the same pitches
in even eighths. The change in the signed move counted per move cannot
hear that either, because the moves are identical; divided by the
duration of the departing note it can: the leap from a sixteenth is
twice as abrupt as the leap from an eighth. Rhythm therefore enters
contour through the time base, which is his "rhythm is deeply entangled
in this" given its mechanism.

### 4.3 What the corpus said

Measured over 1,319 movements in four-breve windows, inside movements
(each movement's own mean removed), the aspects are largely independent
of one another. The findings that shaped the list:

- Contour against the ensemble's outer span: weak (the span follows the
  number of voices sounding). Each voice's own ambitus is distinct from
  contour (correlation 0.14) and answers the opposite case: leaps all
  one way give a wide ambitus and no change in the move.
- Spacing is unrelated to rhythm and to every contour measure.
- Quick notes move by step: rhythm and step size avoid each other, so
  full investment will be rare.
- A leap is followed by another leap in the same direction only 3% of
  the time in this corpus, which is why the corpus alone could not
  distinguish direction-sensitive from direction-blind contour
  measures; his statement decided it.

Not yet measured: harmonic turbulence and close spacing against each
other and the rest. The corpus files live only in the Palestrina
worktree.

## 5. Amelioration

### 5.1 Principle

His word for the moderator's effect: amelioration. A stretch of high
turbulence has its turbulence diminished when its pattern is repeated:
the same rhythm and predominantly or entirely the same step relations,
the pitches free. Predictable fluctuation is rocking, not jostling, and
turbulence is defined as what is left after it is removed.

### 5.2 The two predictors

Something must say what was predictable, and whatever says it defines
turbulence. Left open, a strong enough predictor predicts everything.
So the list is closed (ruling D311): two entries, with named parameters.

**Repetition within the piece.** A pattern heard earlier in the same
voice, or in another voice by imitation (ruling D304: imitation is the
cross-voice moderator). Each aspect is ameliorated by its own kind of
repetition: a repeated rhythm quiets the rhythmic surface, a repeated
contour quiets contour, a full pattern quiets both. Its parameters:

- the **matching tolerance**, his "predominantly": the first four
  intervals agreeing in direction within a semitone (the imitation
  battery's rule), with a rhythm match to be added;
- **proximity to the previous statement** (ruling D310): the
  amelioration decays with elapsed real time since the last hearing,
  through the clock function; no corpus center yet;
- the **statement-count ramp** (ruling D306): geometric, each repetition
  closing about half the remaining distance.

**Style across pieces.** The idiom's commonplaces (a leap recovered by
step, a suspension's resolution, a cadential formula) are predictable
without having been heard in this piece. This entry builds nothing new:
the corpus centering of section 1.3 already puts the idiom's habits at
zero, and the trained expectation tables of the harmonic-flow work hold
the finer expectation.

Excluded: any predictor fitted by learning, any general theory of
expectation, any predictor read from the neurokinesthetic coordinates. A third
entry is admitted only when the ear finds a passage plainly predictable
that neither entry explains.

### 5.3 Projection, and the second face of the moderator

The amelioration begins at **projection**: the first note that matches
a pattern's beginning projects the pattern, the more strongly the more
often it has been heard (ruling D306). The onset within a statement and
the ramp across statements are one quantity, the strength of the
projection, rising with matching notes and with prior hearings. The
corpus offers a prior: the share of entries that continue as the pattern
rather than diverging is 47% at the second occurrence, 69% at the third,
75% at the fourth. Geometric, as ruled, and sobering: a projection
after one hearing is right about half the time in this corpus.

A projection that **fails** (the prefix matches and then diverges) is
a jolt in its own right. The moderator removes turbulence and makes it.

### 5.4 Where it acts

Before the threshold, on each aspect's fluctuation (ruling D308). The
amelioration is monotonic within a repetition, so a repeated aspect
leaves participation once and does not flicker; the one re-entry is a
failed projection. Without a corpus the style predictor is empty and
only repetition within the piece ameliorates: the idiom is heard as a
stranger hears it, which is accepted as true to experience.

## 6. Thresholds, centers, corpora

**The rule** (ruling D313): an aspect participates when its ameliorated
fluctuation share is more than one corpus standard deviation above the
context mean, and stops participating when it falls below half a
standard deviation above it. The same rule for every aspect, in the unit
section 1.3 already fixed. Roughly the top sixth of corpus windows
participate per aspect; full investment is rare, as it should be.

**What a corpus supplies** is two numbers per aspect per context, a mean
and a spread: cheap statistics, fixed by a few dozen movements where
trained tables need hundreds.

**Where an idiom has no corpus** (ruling D318, on trial), the center
comes from a ladder, each rung used only when the one above is absent:
the idiom's own corpus however small; a number borrowed from a related
idiom at his word, per number, never assumed; the piece's own running
mean and spread per context, computed live once enough windows exist;
the ear outright. The binding records which rung each center came from;
moving up a rung re-expresses the ear's offsets or re-auditions. On the
lower rungs the style predictor is empty.

## 7. Fitting the laws

Analysis observes the trajectory and tries to recover the mass, damping,
landscape and force. The problem is ill-posed in seven ways (the Neurokinesthetics as
Motion notes §6, plus one from this thread):

1. Scale: only ratios are recoverable unless one quantity is fixed by
   ruling; the centers fix the mass.
2. The driving force can absorb everything, so it must be constrained
   structurally before fitting: impulses at events identified from the
   notes (for Palestrina, cadences and points of imitation), impulse
   sizes penalized.
3. Potential and damping trade off; they separate only across many
   phrases crossing the same region at different speeds.
4. The landscape is known only along paths taken.
5. Each context multiplies the unknowns.
6. Differentiation amplifies noise, so the fit is by forward simulation,
   never by differentiating.
7. The window width decides where the object's motion ends and its
   turbulence begins; it is ruled and varied as a sensitivity check, like
   tempo.

What makes it tractable: fix the mass by ruling; constrain the force
structurally; give the landscape few parameters (one well per context);
pool many phrases per context; fit by forward simulation; and **test
identifiability on synthetic data first**: if the fit cannot recover
laws we planted, it cannot discover unknown ones. The physics earns its
place only by beating a descriptive null model with the same parameter
count on held-out phrases; the ear makes the final choice among the
parameter sets that fit.

## 8. Open decisions

**On the table now.** The wells in the turbulence coordinates and the
handling of their boundaries at 0 and 1. Recommended: one fitted
quadratic well per context in each coordinate, the expectation (Closure's
rest point near zero investment, Opening's higher, Tasis's held high)
stated as a prediction for the fit to confirm, the 0-to-1 range stretched
onto an open line at the boundaries. Alternatives: Closure's rest point
pinned at zero by ruling; or wells in investment only.

The Fourth Symphony bears on that recommendation. The first twenty-four
bars of its introduction, and the last seventy-six bars of its
development (three harmonies only, bars 257 to 332; Ferraguto calls
this "harmonic stasis"), are unresolved with very little moving: Tasis
with turbulence near zero, as read, though turbulence has not been
measured there. That contradicts the expectation
stated above that Tasis holds investment high. Low turbulence therefore
does not identify a close, and Tasis may come in two kinds, agitated and
still, which one well per context would not fit. That is evidence
toward open decision O5 below, and a reason to state the Tasis
expectation as a question for the fit and not as a prediction.

**Raised on 7 October, each asked of him and not yet answered:**

1. **May a span begin already off equilibrium**, its displacement given
   as a starting condition, or must every span contain all three
   functions? Raised by the first chord of the First Symphony, which
   has a held tension and a close but no Opening of its own, since no
   rest precedes it. Recommended: allow it. The Fourth was read as
   strengthening the case: its introduction begins on the tonic note
   alone and is unresolved from the second bar. He has since said this
   is a question of fact for the corpora, not for argument (see
   question 2).
2. **Is Opening defined by position**, as whatever begins a span, **or
   by energy**, as the injection wherever it falls? Raised by the
   Fourth. Recommended: energy. **ANSWERED, against the recommendation
   (ruling D339, 7 October):** by position. His words: "Opening is
   defined by position and is constrained to the opening of a work or
   the major sections of a work, such as first movement, second
   movement, etc. In fact, it's a different kind of thing from thesis
   and closure." Spans below the level of a movement therefore contain
   no Opening. That they consist of Tasis and Closure and begin off
   equilibrium is, in his words of the same day, "an assertion of fact
   which needs to be validated by the analysis of the corpra": a
   hypothesis, so question 1 stays open. Not yet said by him: what
   kind of thing Opening is, whether it has a length, and whether the
   well recommendation above may still give Opening a well of its own.
3. **What carries over from formula to feeling**: orderings only, or
   magnitudes as well? (section 0.1)
4. **Is the drag fixed, or does it vary with style and tempo?**
   (section 0.1)

**Still open from the Neurokinesthetics as Motion notes**, numbered as there: O1,
which views may be treated as Euclidean (working answer: continuous
dimensions within a fixed context); O2, which discrete dimensions are
contextualizers and which quantized measures; O5, the landscape's
parameterization beyond one well; O6, the assumed corpus tempo and its
sensitivity range; O7, the definition of the tension coordinate, given
that the harmonic analyzer still lacks Series 1 classification and chord
groups; O8, the mapping and momentum rule across an idiom change within
a piece; O9, the second, contrasting idiom for the stub binding (the
first movement of Beethoven's First Symphony is now a candidate, and the
first movement of the Fourth has been read beside it); O10,
the distinction of states.

**Answered since.** O3 and the Palestrina half of O4, by the cadences and
points of imitation of ruling D309; the turbulence questions O11 to O15,
by the rulings cited above, except the wells.

## 9. Next build

The Neurokinesthetics as Motion notes' first step, unaffected by what remains open:
the synthetic identifiability test in one dimension. Generate
trajectories from known stiffness, damping ratio, rest point and
impulses; add noise, onset sampling and the window's smoothing; fit;
check recovery. Its part B, from this thread: plant known investment and
jerk (fluctuation at one scale, and self-similar fluctuation across the
two rungs, at several amplitudes) and check that the estimators of
sections 3 and 4 recover them. If recovery fails, redesign before the
corpus.

## Appendix A. The Palestrina binding, as it stands

| Parameter | Value | Ruling |
|---|---|---|
| tactus | a minim, assumed about 60 semibreves per minute, tested 45–80 | Neurokinesthetics as Motion 7c |
| window | 4 s wide, sliding by a quarter | D325 |
| governed aspects | rhythmic surface, contour, ambitus, harmonic turbulence, close spacing | D301, D302, D304 |
| contour measure | change in the signed move over the departing note's duration; every move at the surface | D302, D312, D320 |
| structural notes (jerk's second rung) | attacked on a tactus beat, or lasting a tactus or more | D323 (on trial) |
| jerk | reduced-line roughness over surface roughness, clipped to 0–1 | D324 |
| participation threshold | context mean + 1 SD in; mean + ½ SD out | D313 |
| matching tolerance | four intervals agreeing in direction within a semitone; rhythm match to add | D311 |
| proximity decay | in real time via the clock; no corpus center yet | D310 |
| statement-count ramp | geometric; corpus prior 47 / 69 / 75% | D306 |
| force events | rule-detected cadences; points of imitation | D309 |
| corpus centers | mean and SD per aspect per context; the no-corpus ladder otherwise | D313, D318 |

## Appendix B. The rulings, in one line each

- **D300**: the name collision with harmonic turbulence is lived with; investment is purely the fraction of aspects participating.
- **D301**: "voice events" means every attack; leaps going randomly up and down are more turbulent than leaps in one direction.
- **D302**: the contour measure is the change in the signed move; ambitus is an aspect of its own.
- **D303**: in discussion, since closed: rhythm is entangled in contour; a repeated pattern ameliorates; periodicity, then predictability, as the general factor.
- **D304**: imitation is the cross-voice moderator, not an aspect.
- **D305**: experienced time rescinded; real time with one clock function as the seam.
- **D306**: the amelioration ramp is geometric per statement; its onset is projection.
- **D307**: the body does not feel fluid mechanics; the physics is a source of form, never content.
- **D308**: the moderator acts on each aspect's fluctuation before its threshold.
- **D309**: the text clause of the Neurokinesthetics as Motion notes withdrawn; cadences and points of imitation in its place.
- **D310**: the repetition predictor is not parameter-free; proximity is a factor.
- **D311**: the closed predictor list: repetition within the piece, style across pieces.
- **D312**: the contour unit is by level: every move at the surface, the reduced line to jerk.
- **D313**: thresholds: one standard deviation in, half out.
- **D318**: the no-corpus ladder, on trial.
- **D319**: the short–long test case.
- **D320**: the contour measure in real time.
- **D321**: jerk's ladder has two rungs for now.
- **D323**: the tactus rule for structural notes, on trial.
- **D324**: jerk is survival.
- **D325**: the sliding real-time window; Palestrina's defaults.
- **D338**: the formulas are analogies; the experience is culturally subjective; the strata kept apart. Read with the statement below, which corrects it.
- **Not yet numbered** (his words, 7 October): friction and drag are innate to lived experience.
- **D339**: Opening is defined by position, only at the beginning of a work or of a major section such as a movement; it is a different kind of thing from Tasis and Closure.

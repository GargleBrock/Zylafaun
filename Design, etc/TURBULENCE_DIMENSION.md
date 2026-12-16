# Turbulence: a two-component neurokinesthetic dimension

Zylafaun — working notes extending *Neurokinesthetics as Motion* (2026-10-02) at his
instruction of 2026-10-03. Ruled so far: D300 (the name, and the reading of
investment). Everything else is proposed.

## 0. His statement

> The [neurokinesthetic] space work left out an important dimension, turbulence, which
> has two components: investment and jerk. Investment is the extent to which
> the governed aspects express turbulence. For jerk, 0.0 = homogeneous,
> 1.0 = fractal.

**Ruled 2026-10-03 (D300):** **investment** is purely the *fraction of the
governed aspects participating* in turbulence, regardless of how strongly
each does. The breadth-and-depth reading these notes first adopted is kept
as a noted alternative at his expressed interest (§4), not computed.

Reading still proposed (flagged for correction): **jerk** measures the
*scale structure* of the turbulence — at 0 the roughness is confined to one
scale and uniform there, at 1 it is self-similar across every level of the
span hierarchy.

## 0b. State of play, end of 2026-10-03 (read this first)

**AT RESTART:** the question on the table is wells in the turbulence
coordinates and boundary handling (O15) — the last on this list. The restart card is in
ISSUES.md, MORNING STARTUP, "NEUROKINESTHETICS." He answers one question at a time.

Sections 3a–3h below are the day's log; this is where it left things.

**Settled (D300–D307).** Turbulence is a neurokinesthetic dimension with two
components. *Investment* is the fraction of the governed aspects whose
unexplained fluctuation is over its threshold — an unweighted count, R04
not engaged. *Jerk* is the texture of the roughness, homogeneous (one
scale) to fractal (every level). The abstraction is the body carried
through neurokinesthetic space: carried (the mean), rocked (periodicity — the
moderator), jostled (turbulence); every term must name something the
carried body feels. The Palestrina binding has FIVE governed aspects:
rhythmic surface (every attack), contour (the change in the signed move),
ambitus (each voice's range), harmonic turbulence, close spacing.
Imitation is the cross-voice moderator, not an aspect. The moderator —
his word: amelioration — discounts repetition: periodicity within the
piece (in-voice and imitative) and style across pieces (S2, C91); its ramp
is geometric per statement; its onset is projection, the first matching
note, stronger the more often heard; a failed projection is a jolt. Time
is real time (S7, assumed tactus) read through ONE clock function;
experienced time is rescinded and parked as a later layer at that seam.
The name collision with harmonic turbulence is lived with.

**Also settled (D308):** the moderator acts on each aspect's fluctuation
*before* its threshold (place 1). Pipeline per aspect: fluctuation →
amelioration removes the repeated part → remainder against the threshold
with hysteresis → participates or not → count → investment.

**Also settled (D309), amending the parent PDF:** 7(a)'s text clause is
withdrawn; for Palestrina the force events and the independent
span-context evidence are rule-detected cadences and points of imitation.
That answers O3 and the Palestrina half of O4 in the main document.

**Also settled (D311):** the closed predictor list — repetition within
the piece (parameters: matching tolerance, proximity to the previous
statement, the statement-count ramp) and style across pieces (S2, C91);
nothing else without a case the ear finds. Fluctuation defined (3k).
Nothing from D303 remains in discussion.

**Also settled (D312):** the contour unit is by level — every move for
participation, the reduced line as jerk's first rung (3l).

**Also settled (D313):** thresholds — enter at context mean + 1 corpus
SD, leave below mean + ½ SD, every aspect (3m). His caveat: not every
idiom has a corpus.

**Also settled (D318, on trial):** the no-corpus ladder — own corpus,
borrowed number at his word, the piece's own running center, the ear
(3n).

**Test case (D319):** short–long leaps feel much jerkier than the same
pitches in even eighths; the contour measure per move cannot hear it,
per unit of real time it can (3o).

**Also settled (D320):** the contour measure is in real time — each
change in the signed move over the departing note's duration (3p).

**Also settled (D321):** jerk's ladder has two rungs for now, the surface
and the reduced line; span levels to follow (3q).

**Also settled (D323, on trial):** the tactus rule — structural if
attacked on a tactus beat or lasting a tactus or more (3r).

**Also settled (D324):** jerk is survival — reduced-line roughness over
surface roughness, clipped to [0, 1]; dimensionless (3s).

**Also settled (D325):** a sliding real-time window, Palestrina's
defaults 4 s wide sliding by a quarter; per-idiom binding parameters (3t).

**Next question (one at a time):** wells in the turbulence coordinates
and boundary handling (O15) — the last item on this document's list.

**Open, his to rule.** The contour measure's unit — every move, leaps
only, or level-indexed with rhythm supplying the reduction (3d, which
hands it to jerk) — and the leap threshold if leaps. Each aspect's
participation threshold (corpus SD the center, per S2). Jerk's scale
ladder and formula (O13), now read as levels of reduction. The window for
ambitus and for the estimators generally, in real time. Wells in the
turbulence coordinates and boundary handling (O15). Not measured:
harmonic turbulence and close spacing against each other and the rest.
Main-document items touched: 7a's text clause withdrawn (D309); O3 and
the Palestrina half of O4 answered by it; O1, O2, O5–O10 stand.

**Next build, unaffected by what is open:** the main document's §9 step
1, the synthetic identifiability test, with a part B that plants known
investment and jerk and checks their recovery (§7). It needs the core and
planted parameters, not the corpus rulings. When measurement is wanted
again: a rhythm-and-interval restatement census, to replace the
intervals-only soggetto shares as the ramp's numbers (3h).

## 1. Name collision

"Turbulence" already names the harmonic dissonance quantity:
`Intervals.IntervalTurbulence`, `HarmonicAnalysisService.Turbulence`, the
cursor-chord readout's Turbulence + Resonance = Total tension (LOOSE_ENDS
§cursor-chord; ISS-090's model). That turbulence is a property of **one
sonority**; the new dimension is a property of **motion over a span**. They
are related but not the same thing — indeed harmonic turbulence is a natural
*governed aspect* feeding the new dimension (§3).

**Ruled 2026-10-03 (D300):** the collision is lived with for now. Both
quantities keep the name; these notes say **neurokinesthetic turbulence** and
**harmonic turbulence** where confusion is possible. Nothing is renamed.

## 2. What kind of thing it is

Both components are interval/ratio dimensions on [0, 1] — **measures, not
contextualizers** in the §4 split of the main document. They ride in the
continuous layer of x like tension or activity. But they are second-order:
they describe the character of the surface's own fluctuation, not a position.

The clean formalization is the **Reynolds decomposition** from fluid
mechanics. S8 already rules that sampled neurokinesthetic coordinates are smoothed before
dynamics are computed. Take that seriously: the smoothing splits every
observed neurokinesthetic signal into

- a **mean trajectory** x̄(t) — the object the laws of motion govern, and
- a **fluctuation** x′(t) = x(t) − x̄(t) — which until now was discarded as
  noise.

Neurokinesthetic turbulence promotes the fluctuation to signal. Investment and jerk are
the two slowly-varying *statistics of the fluctuation field*, carried as
coordinates of the object alongside the mean trajectory.

Precedent, cited from memory (verify): the standard two-equation closures of
fluid turbulence (k–ε, k–ω) model a flow as a mean field plus exactly **two**
transported turbulence scalars — one for the energy of the fluctuation, one
for its scale character. His proposal has the same shape: investment is the
energy-like component, jerk the scale-like component. The name "jerk" is
mechanically apt as well: d³x/dt³ is large exactly where motion is rough, and
a fractal trajectory has divergent jerk at every scale of refinement.

### 2a. Ruled 2026-10-03 (D307): the body does not feel fluid mechanics

His words, on the fluid framing above and in §3d: "The human body isn't
capable, really, of feeling fluid mechanics per se, and what we're aiming
for is a meaningful abstraction of it."

The fluid framing — Reynolds decomposition, the triple decomposition,
k–ε — is demoted to scaffolding: it suggested the shape of a
decomposition and may not supply a felt term or an ear-set parameter.
The main document's premise is the test: bodily motion is experienced in
Newtonian terms, and it is *solid-body* motion the body feels.

**The abstraction (my construction under his principle, flagged).** The
object is the body carried through neurokinesthetic space; turbulence is the
roughness of the ride. The decomposition's three parts are three felt
things:

| Part | Felt as | In the model |
|---|---|---|
| the mean | **carried** — smooth travel | the trajectory the laws govern |
| the periodic | **rocked** — a swing, regular swell; predictable, calming | the moderator's periodicity |
| the remainder | **jostled** — a cart on a rough road; unpredictable | turbulence: investment its share, jerk its texture |

The decomposition is meaningful because the body feels these three
differently, not because fluids have them. His word "jerk" is the body's
own: what a carried body feels in a vehicle is the change of
acceleration, not the speed. The homogeneous–fractal axis is the texture
of the road — a washboard, rough at one scale; a rocky trail, rough at
every scale.

**Admissibility test, standing:** every term of the model must name
something the carried body feels; what cannot be felt is scaffolding and
carries no parameter. Investment, jerk, amelioration, and the main
document's mass, damping and wells pass; Reynolds stresses, the energy
cascade and spectral slopes do not.

## 3. Governed aspects (binding, not core)

*Which* activity can be invested with turbulence is idiom-specific — a
binding in the §8 architecture. Palestrina candidates:

| Governed aspect | Fluctuation of what |
|---|---|
| Rhythmic surface | onset density, duration mix per window |
| Melodic contour | direction changes, leap incidence per voice |
| Harmonic turbulence | the existing sonority quantity, as a time series |
| Imitation fabric | entry spacing, overlap of points of imitation |
| Text rate | syllables per unit time |
| Registral spread | ambitus and voice-crossing incidence |

That the existing harmonic turbulence enters as one governed aspect is the
real content of the name collision: sonority-level roughness is one of the
things motion-level roughness can run through.

### 3a. His amendments of 2026-10-03, and what the corpus says

His words on the list above: melodic contour is "how often each voice
changes direction and signed magnitude of each pitch change"; on text rate,
"We have no text per se. Should it be voice events?"; on registral spread,
"I expect 2 and 6 are dependent. Look into that. I'm not sure how often
voices cross has anything to do with perceived turbulence. Close spacing is
slightly more turbulent than open spacing. I'm not sure what else is
relevant here." None of this is ruled; the list is still open (O12).

Measured the same day: `Tools\PalestrinaCorpus\Results\ASPECT_DEPENDENCE.md`
(1,319 movements, 15,024 four-breve windows; correlations below are inside
movements, each movement's own mean removed).

- **Contour against spread: weak.** The largest link is outer-voice step
  size against mean outer span, +0.26. Step size against the span's
  variation inside the window is +0.09. In the top-quarter co-occurrence
  test no contour measure exceeds 1.5 against any spread measure (1.0 =
  independent, 4.0 = identical). The expected dependence is not there in
  these proxies.
- **Why:** the outer span follows the number of voices sounding (+0.67), not
  the lines' motion. Its variation is produced by voices entering and
  leaving.
- **Crossing is largely a by-product of close spacing and voice count**
  (against adjacent-voice gap −0.25, against voices sounding +0.36). Dropping
  it loses little, which agrees with his doubt.
- **Spacing stands alone.** The adjacent-voice gap is uncorrelated with
  rhythm and with every contour measure (all within ±0.03). As an aspect it
  counts nothing twice — among the aspects measured. Not measured: its
  dependence on harmonic turbulence, which is likely, because
  `Intervals.IntervalTurbulence` already damps by octave spread.
- **Contour's two parts are mostly separate.** Turn rate against step size
  is +0.27 (co-occurrence 1.55). Mean step size and the SD of the signed
  step are one measure (+0.89, co-occurrence 3.09): for turbulence the sign
  adds almost nothing to the size. What the sign does carry is net drift,
  which is uncorrelated with everything and belongs to the mean trajectory,
  not to its fluctuation.
- **Voice entries are not the rhythmic surface** (+0.28, co-occurrence 0.98).
  Voice events counted as every attack would be aspect 1 exactly; counted as
  entries after a rest they are a distinct aspect, and they are the material
  of the imitation fabric (aspect 4), which is not yet measurable.
- **Rhythm and step size avoid each other** (−0.13; outer voices −0.28;
  co-occurrence 0.59–0.73): quick notes move by step. Full investment will
  be rare for that reason alone.

### 3b. Ruled 2026-10-03 (D301), correcting 3a

- **Voice events are every attack.** That is the rhythmic surface, aspect 1,
  under another name. No separate fifth aspect remains unless he names one.
- **Direction matters to contour.** His words: "A sequence of events with a
  significant number of leaps which are ~randomly up and down is perceived
  as more turbulent than such a sequence with leaps that are predominantly
  in the same direction."

This withdraws two things written in 3a: that the sign adds almost nothing,
and that contour should be split into turning and step size. Mean step size
reads his two sequences alike and cannot be the measure. The +0.89 between
step size and the scatter of the signed move is a fact about Palestrina, not
about the measures: a leap is followed by a same-direction leap 3.1% of the
time, and only 11.6% of leap-to-leap successions keep direction, so this
corpus hardly ever presents the case that separates them.

Contour is one aspect, as he defined it. Two measures satisfy his statement:

| Measure | Leaps all one way | Leaps alternating | Against turn rate | Against step size |
|---|---|---|---|---|
| Scatter of the signed move | 0 | L | +0.32 | +0.89 |
| Bend: mean change in the signed move, one move to the next | 0 | 2L | +0.64 | +0.83 |

Bend carries both halves of his definition in one number: it rises with
direction changes and with size. It is also the discrete second difference
of pitch — the line's acceleration — which sits well with the mechanics.
The choice between the two is his, by ear (O12).

### 3c. Ruled 2026-10-03 (D302)

**The contour measure is the change in the signed move** (Bend), chosen
over the scatter. His question mark stands open: from one *move* to the
next, or from one *leap* to the next? They are different measures (+0.40
inside movements):

| | Every move (Bend) | Leaps only (BendLeap) |
|---|---|---|
| Leap up, step back, leap up, step back | large | 0 — leaps all one way |
| Stepwise neighbor-note wiggle | counts, mildly | does not count |
| Against turn rate | +0.64 | +0.10 |
| Against step size | +0.83 | +0.32 |
| Defined in four-breve windows | all | 82% (needs three leap successions) |
| Needs a ruled leap threshold | no | yes (minor third in the probe) |

Leaps-only is the literal reading of his D301 statement, which speaks of
leaps. Its gaps close if a window with too few leaps simply reads zero — no
leaps, no leap turbulence — and if the measure is a *total* per unit of
sounding time and not a mean, so that "a significant number of leaps" is
part of it. Both are proposals, not measured yet.

**Ambitus is restored as its own aspect.** It could not be folded into
contour without diminishing it: against Bend +0.14, against BendLeap +0.09,
and by construction they answer opposite cases — leaps all one way give a
wide ambitus and no bend, leaps alternating give a narrow ambitus and a
large bend. Its nearest partners are attack rate (+0.45: more notes cover
more range) and step size (+0.35; +0.46 with attack rate held fixed).

Correction to 3a: the "spread" measured there was the ensemble's outer
span. Each voice's own ambitus was not measured until this run.

Candidate list now (proposed, his to rule): rhythmic surface; contour
(change in the signed move); ambitus (each voice's range); harmonic
turbulence; close spacing; imitation fabric (not yet measurable). Six.

**Consequence for the main document.** Recommendation 7a and O3 lean on
text phrase boundaries as the independent source of force events and of
span context. The corpus carries no text. Voice entries after rests and
rule-detected cadences are the available substitutes; entries would then be
both a governed aspect and a force trigger, which reopens the circularity
7a was meant to break.

### 3d. In discussion 2026-10-03 (D303): rhythm, pattern, periodicity

His words, on the leap-up-step-back row of 3c: "Thinking and feeling
through this, it's clear that rhythm is deeply entangled in this." Then:
"Pattern becomes a moderator. A sequence of events that has high turbulence
or relatively high turbulence over a short period of time may have its
turbulence diminished if the pattern of the first turbulence is repeated.
It doesn't have to be the same pitches, but the same rhythm and
predominantly or entirely the same step relationships." And: "Perhaps the
mitigating factor is periodicity, so look at it in that more general
context as well." No measurement at his word; nothing ruled.

My reading, offered the same turn:

1. **The every-move / leaps-only question is a question of level.** Which
   reading is right for leap-up-step-back depends on durations: a quick
   step back leaves the leaps as the line (leaps-only), a long one makes
   the line zigzag (every move). Rhythm supplies the reduction — long notes
   and metric weight make notes structural — and "leaps only" was a crude
   reduction by interval size in place of one by duration. Jerk is the
   component that spans levels: the change in the signed move taken at the
   surface and at the reduced line(s); homogeneous = a turbulent surface
   over a smooth line, fractal = turbulent at every level.
2. **The moderator is constitutive, not corrective.** Fluid mechanics
   splits a flow three ways — mean, organized (periodic), turbulent — the
   triple decomposition (Hussain & Reynolds 1970, cited from memory,
   verify). A repeated pattern is organized motion, a wave; a pendulum is
   not turbulent however violent. Turbulence is the unpredictable remainder
   of the fluctuation after the mean (S8) and the periodic part are taken.
   Investment is that remainder's share, jerk its scale shape.
3. **The moderator's ramp is already measured.** His pattern definition is
   the melodic sequence in its technical sense (rhythm kept, intervals kept
   or nearly, pitches free). The soggetto recognition probe gives the ramp:
   recognized 40.6% at the second statement, 62.5% at the third,
   inevitability 36.9% → 49.1% → 55.0%, then flat — his own "the third
   time closes it." The first statement is fully turbulent; the second is
   moderated from mid-statement (median recognition note 4–5).
4. **Periodicity generalizes it** to meter, ostinato, sequence, isorhythm
   (rhythm and pitch pattern with different periods — the two halves of
   his definition can moderate separately, which is why "predominantly"
   matters), and imitation, which is the same pattern at a lag in another
   voice: periodicity across voices. That raises whether imitation fabric
   (aspect 6) is an aspect or the cross-voice moderator. In the mechanics,
   periodic surface motion is periodic forcing — the force family the main
   document says the core must allow from the start — and periodically
   forced oscillation is not turbulence; the energy becomes a texture.
5. **What periodicity does not cover** is predictability without
   repetition: a run's continuation, a cadential formula, the
   leap-and-recover figure itself — predictable by style, not by period.
   That is the corpus-trained expectation (C91) and S2's corpus centering:
   the idiom's commonplaces sit at the center and never count as turbulent.
   Two moderators, two horizons — periodicity within the piece, style across
   pieces — or one factor, predictability, with periodicity its
   within-piece form. His to name.
6. **Rhythm's two homes.** As an aspect, rhythm is density (repeated notes
   at speed are rhythmic turbulence with no contour). In the moderator it
   is constitutive: a contour with a new rhythm is not a repeat. The
   entanglement he felt lives in the moderator and in the reduction, not in
   the aspect list.

Put to him: (a) does the moderator act on each aspect's fluctuation before
the participation threshold, so a repeated turbulent figure can stop
participating — under the count reading the only place it can act; (b) is
imitation fabric an aspect or the cross-voice moderator; (c) periodicity,
or predictability with periodicity inside it.

### 3e. Ruled and discussed 2026-10-03 (D304; D303 first amendment)

**Ruled (D304): imitation is the cross-voice moderator**, not an aspect.
The list is now FIVE: rhythmic surface; contour (change in the signed
move); ambitus; harmonic turbulence; close spacing. Each investment step is
a fifth of the range. An imitative entry repeats the leading voice's figure
at a lag; the entering voice's fluctuation is predicted and discounted like
any repetition. The soggetto table (recognized 40.6% at the second entry,
62.5% at the third) is this moderator's ramp, measured on exactly these
entries. The entries still count in the rhythmic surface.

**Where the moderator acts — the choice explained.** Per aspect the
pipeline runs: notes → the aspect's fluctuation → its threshold →
participates or not → the count → investment. Three places:

| Place | What happens | Consequence |
|---|---|---|
| 1. The fluctuation, before the threshold | the repeated part is removed from the aspect's wobble | a repeated figure's aspects drop out of the count one at a time; the count stays a count (D300) |
| 2. The count | investment scaled by a predictability factor | 3 of 5 × 0.6 is not a fraction of aspects; D300 loses its meaning — rejected |
| 3. The dynamics | coordinates read raw; the object's response to a repeated pattern weakens | the texture stays turbulent, the listener stops being moved |

His words say the turbulence itself is diminished: place 1. Audition case
that separates 1 from 3: an agitated ostinato stated eight times — calm
under 1, agitated-but-settled under 3. Under place 1 each aspect is
moderated by its own repetition (a repeated rhythm quiets rhythm; a
repeated contour quiets contour; a full pattern in his sense quiets both;
isorhythm quiets them on different periods), and with S4 hysteresis an
aspect at its threshold leaves only when it falls below the lower one.

**The general factor — his lean and my analytic choice.** His lean:
predictability with periodicity inside it, uncertain. My choice:
predictability as the *definition*, with a *closed, ruled list* of
predictors, because an open predictor is the driving-force trap of the
inverse problem (main document §6, item 2): strong enough, it predicts
everything and turbulence vanishes, and "turbulence relative to which
predictor?" becomes a hidden parameter. The list to start:

1. **Periodicity within the piece** — in-voice repetition and cross-voice
   imitation (D304). Parameter-free except for the matching tolerance (his
   "predominantly"); the physics' own method, phase-averaging over the
   period. A run is periodicity at pattern length one (step up, step up…),
   so process continuation is covered.
2. **Style across pieces** — already in the architecture: S2 centers every
   scale on the corpus, so the idiom's commonplaces (leap-and-recover, the
   cadential formulas) are the zero of turbulence; C91's tables hold the
   finer expectation. Nothing new to build.

A third family is admitted only when the ear finds a case neither covers.
Two horizons follow: periodicity learned in two or three statements
(the soggetto ramp), style fixed by the corpus.

### 3f. In discussion 2026-10-03 (D303 second amendment): the speed of amelioration, and experienced time

His words: "I have a weak intuitive feeling that amelioration increases very
fast with the first repetition. But that is complicated by yet another
dimension not yet included, which is tempo. We are not concerned just with
the relative duration of events, but with their ~experienced duration."

**The speed of amelioration.** The corpus's information structure agrees.
Soggetto recognition by occurrence (SOGGETTO_RECOGNITION.md §2):

| occurrence | 1 | 2 | 3 | 4 | 5 | 6+ |
|---|---|---|---|---|---|---|
| recognized | 0 | 40.6% | 62.5% | 67.7% | 68.6% | 70.3% |
| increment | — | +40.6 | +21.9 | +5.2 | +0.9 | +1.7 |
| inevitability | — | 36.9% | 49.1% | 55.0% | 55.8% | 54.1% |

Each repetition closes roughly half the remaining distance; the first does
about three fifths of the whole. Two nuances: the onset is mid-statement
(median recognition at note 4 of the second statement, 5 of the third), so
a three- or four-note figure's first repetition is nearly over before
amelioration bites; and the probe measures what the corpus *affords*, not
perception — the corpus-only evidence base of C92's first amendment.
Starting shape proposed: geometric per statement, onset at recognition,
S4 hysteresis on the way out.

**Three clocks.** Notated time (chronons) is the corpus's; S7 rejects it
as the base. Real time is S7's base and needs the 7c tactus assumption.
Experienced time is real time warped by what fills it — event density (a
filled stretch feels longer), tempo and arousal, and predictability (a
novel event dilates, a repeated one compresses: the oddball effect). All
three warping sources are cited from memory, background only, never a
source of numbers.

**Proposed: keep S7, add a warp.** Experienced time τ(t) is a warp on
real time, not a replacement base. A local time stretch by a scales the
acceleration term by 1/a² and the velocity term by 1/a and leaves the
potential alone — the main document's own §6 calculation, applied
locally — and ζ is unchanged under it. The candidate style constant
survives this dimension. A varying warp is a varying natural frequency,
nothing more.

**Where the warp acts first:** the amelioration's forgetting between
statements (the ramp counts statements; the decay between them runs in
experienced time); the "short period of time" of his pattern statement;
the windows and per-time measures of §4 (the probe's fixed-breve windows
were a convenience). The two observations meet here: a repeated stretch is
itself compressed in experienced time, which is amelioration seen from the
time side.

**A circularity, named.** Predictability warps experienced time, on which
turbulence — the unpredictable remainder — is measured: the main
document's §4 item 4 again. Remedy: the warp's first version takes density
and tempo only, both independent of the neurokinesthetic coordinates; predictability
enters a second version with the circle acknowledged (explicit fixed-point
iteration, as the main document prescribes).

**The corpus is silent on experienced duration.** It offers no center
point here (C92 first amendment), so the warp is an ear-ruled function
over measurable inputs — the one place in this design where the ear sets
the shape and not merely the offset.

Put to him: (a) S7 kept with a warp, not replaced; (b) density and tempo
as the warp's first inputs; (c) the geometric ramp with onset at
recognition as the starting shape.

### 3g. Ruled 2026-10-03 (D305): experienced time rescinded; real time, with a seam

His words: "Given all this complexity, I'm going to rescind my request for
a consideration of experienced time. Let's see how far we get simply using
absolute/real time and possibly some style-based heuristics. And hopefully
be able to do it in a way that would accommodate adding or layering
experienced time later."

So 3f is parked, not refuted: it is the design of the later layer. What
stands now:

- **Time is S7's real time:** notated time under an assumed tempo, the 7c
  tactus until he rules a figure.
- **Style-based heuristics** are the corpus-grounded ones already here:
  S2's corpus centering, C91's trained expectation, and the amelioration
  ramp read from the soggetto table. Never literature numbers.
- **The seam (my construction, flagged):** one clock function, notated
  position → seconds, read by everything time-dependent in the binding —
  the windows, the per-time measures, the amelioration's forgetting, the
  integrator's step. Today it is tempo × chronons. Experienced time, when
  it comes, is a second function substituted at that seam, and nothing
  downstream changes. ζ is invariant under the substitution, so a style
  constant measured under real time keeps its meaning under a later warp.
- **The ramp is clock-free:** amelioration counts statements; only its
  forgetting between statements reads the clock.

Still in discussion from D303: place 1 for the moderator; the closed
predictor list {periodicity within the piece, style across pieces}.

### 3h. Ruled 2026-10-03 (D306): the ramp is geometric; its onset is projection

His ruling: the geometric ramp per statement is the starting shape. His
correction of the onset: "wouldn't one project a recognition sooner, the
more times it has been heard? Once you've heard it twice, there's already
some expectation that it will come at least one more time. Even the first
note, if it matches the beginning of the pattern, it will be projected to
be the beginning of the recognized pattern."

He is right; the probe's later-and-later recognition note (4, then 5) is
an artefact of its criterion. Its recognition point is the smallest
prefix matching *only* earlier statements of the same figure among
everything heard so far — uniqueness with no prior — which must lengthen
as the piece's vocabulary grows. It is a lower bound on how fast the
moderator bites, not a listener.

**Onset and ramp are one quantity.** The discount at note k of statement
n is the strength of the projection: it rises with k (evidence: fewer
alternatives remain) and with n (prior: the pattern is expected). After
one hearing the prior is weak and several matching notes are needed;
after two, the first matching note nearly suffices.

**A corpus prior for the projection (my construction, flagged).** The
share of entries that continue as the pattern rather than diverging, by
occurrence — one minus the probe's "diverged as new":

| occurrence | 2 | 3 | 4 | 5 | 6+ |
|---|---|---|---|---|---|
| continues as the pattern | 47.4% | 69.1% | 75.0% | 75.3% | 77.1% |

Geometric in shape, as he ruled; and it says that in this corpus a
projection after one hearing is right only about half the time. Limit:
the probe matches intervals only, never rhythm, and his pattern
definition requires both — so these are a proxy for the shape, not the
numbers, until a rhythm-and-interval census is run (not now).

**A failed projection is a jolt.** When the prefix matches and then
diverges, the moderator's own machinery produces turbulence — the
deceptive restatement — as C91's retrospect measure does at the harmonic
level. The moderator removes turbulence and makes it.

### 3i. In discussion 2026-10-03: threshold instability, and text phrases

His questions: on place 1, "I'm not sure. Which, if either, would be more
likely to suppress instability at a threshold?"; on 3a's remark that the
main document leans on text phrases, "The only place where you/we are
concerned with text phrases is in parsing the Volpiano representations of
Gregorian chant. Is that not the case?" And his method, standing: "You're
going to have to keep confronting me with these questions while I
resolve them one at a time."

**Threshold instability.** Neither place is designed to suppress it;
S4's hysteresis is (enter at one threshold, leave at a lower one). But
the two differ in how they live with it. Under place 1 the discount is
monotone through a repetition — half at the second statement, three
quarters at the third — so a repeated aspect is pushed steadily below
the exit threshold and leaves once: at most one crossing per repetition,
in one direction. Under place 3 the threshold sees the raw value, which
keeps hovering; with hysteresis holding it in, the moderator may never
reach investment at all, and the count stays high through the
repetitions — the opposite of "turbulence diminished." So place 1
cooperates with hysteresis and place 3 defeats the count. The one
re-entry place 1 allows — a failed projection withdraws the discount — is
the deceptive-restatement jolt and should show. If flicker appears at
audition, widen the hysteresis gap; do not move the moderator.
**Ruled the same day (D308): place 1.** "Discount" in these notes means
amelioration, his word, adopted from here on.

**Text phrases.** He is right about the code: text exists only on the
chant side (VolpianoParser, the syllable editor, the cantus corpus, the
Gregorian generators). The polyphony code has none, and the Palestrina
kern corpus carries no lyrics. The only mention for Palestrina was the
main document's recommendation 7(a) — text phrases as the independent
source of force events and of span context — which was pending ruling
and never ruled. Proposed: withdraw 7(a)'s text clause. For Palestrina
the force events and the independent context evidence are rule-detected
cadences and points of imitation, both detected from the notes (the
imitation battery's clustering) and neither read from the neurokinesthetic
coordinates, so the circularity-breaking role of 7(a) and O3 is kept
without text.

### 3j. Ruled 2026-10-03 (D310): proximity is a factor; "parameter-free" withdrawn

His words: "'Parameter-free.' I'm not certain about that. Proximity to
previous repetition certainly is a factor."

The repetition predictor needs no fitted model — it looks up what was
heard — but it has parameters, and they are these:

| Parameter | Whose | Measured in | Corpus center |
|---|---|---|---|
| matching tolerance ("predominantly") | his, D303 | intervals ± a semitone, rhythm to be added | the imitation battery's knob |
| proximity to the previous statement | his, D310 | real time via the clock seam (D305) | none yet; a restatement census by distance would give one |
| statement-count ramp | his, D306 | statements | the soggetto shares |

A second sense of distance — intervening material, interference, which is
what the soggetto probe's lengthening recognition point measured — is a
candidate, not adopted. Closed means named predictors with named
parameters, not zero parameters.

### 3k. Ruled 2026-10-04 (D311): the closed predictor list adopted

His word: "yes." Turbulence is defined: the fluctuation left after
repetition within the piece and style across pieces are removed, nothing
else. **Fluctuation**, defined at his request: an aspect's departure from
its own local average (the S8 smoothing supplies the average), measured
in a window as the variance of the remainder in corpus-SD units; what an
aspect brings to its threshold is the share of its activity in the rough
part. Excluded as predictors: anything fitted by learning, any general
theory of expectation, anything read from the neurokinesthetic coordinates.

### 3l. Ruled 2026-10-04 (D312): the contour unit is by level

His words: "yes, I take option C." Every move, steps included, is the
contour aspect's unit for participation (the probe's Bend). The reduced
line — rhythm deciding which notes are structural — is the first rung of
jerk's ladder; its reduction rule belongs to O13. The leaps-only measure
(BendLeap) is retired; no leap threshold is needed for participation.

### 3m. Ruled 2026-10-04 (D313): the threshold rule, and the corpus caveat

His words: "I take your recommendations. But that implies we have
sufficient corpus for every idiom style we want to implement, which is
not the case."

Ruled: enter at the context mean + 1 corpus SD of the aspect's
fluctuation share, leave below mean + ½ SD; every aspect, per context.
The form is corpus-independent; a corpus supplies two numbers per aspect
per context, the mean and the SD — cheap statistics, a few dozen
movements fix them (an estimate). C92's second amendment already scopes
corpus grounding to the style measured and makes any borrowing his call
per number. Without a corpus the style predictor (D311) is empty and
only within-piece repetition ameliorates: the idiom is heard as a
stranger hears it. The fallback ladder for a center with no corpus is
the next question.

### 3n. Ruled 2026-10-04 (D318): the no-corpus ladder, on trial

His words: "yes let's try that." Centers come from, in order, each
used only when the one above is absent: the idiom's own corpus however
small; a borrowed number at his word per number (C92 second amendment);
the piece's own running mean and spread per context (live, after enough
windows — the count his to rule); the ear outright. The binding records
which rung each center came from; moving up a rung re-expresses the
ear's offsets or re-auditions. On rungs 3 and 4 the style predictor is
empty — the stranger's hearing. Revisited at the first audition of an
idiom on rung 3 or 4.

### 3o. Test case 2026-10-04 (D319): short–long leaps versus even eighths

His words: "a sequence of Leaps timed as 1/16 + 3/16. The first note of
each such leap, except the first, begins a step below the previous leap.
Then time that as 1/8 + 1/8 and jerk feels much lower all else being
equal." Read as leap up, step down, leap up, step down, the leap from
the short note to the long one; "jerk" as the felt jolt.

| What reads it | short–long | even eighths | passes? |
|---|---|---|---|
| rhythmic surface, its fluctuation (D311) | attack rate swings 16 ↔ 5⅓ per whole | constant 8 | yes |
| rhythmic surface, its level (the probe's density) | 8 | 8 | no |
| contour, change in the signed move per move (D302/D312) | identical | identical | **no** |
| contour, the same per unit of real time (departing note's duration) | leap from a sixteenth: twice as abrupt | — | yes |
| jerk's two-rung ladder (texture) | surface-only over a smooth line | the same | not its job |
| amelioration | sequence, pattern length two | the same | equal, as he said |

Finding: the contour measure must be taken in real time, or it cannot
hear his example. The ladder is untouched; his example is about level,
not texture.

### 3p. Ruled 2026-10-04 (D320): the contour measure in real time

His word: "yes." Each change in the signed move is divided by the
duration of the note it departs from, in real time through the clock
seam. The D319 case passes. The weighting applies at every rung of
jerk's ladder. The corpus centers for contour are to be measured on
this form; the probe's per-move Bend becomes a diagnostic. Noted, not
ruled: whether the window's peak should stand beside its mean, the felt
jolt being a maximum.

### 3q. Ruled 2026-10-04 (D321): two rungs for now

His words: "yes, a." The ladder is the surface and the reduced line;
the span levels join it when the span analysis exists; doubling windows
are rejected as a ruler, not a hearing. Jerk for now reads whether the
roughness stays at the surface or runs into the line. Next: the
reduction rule, then the formula, written so that added rungs change
nothing in its meaning.

### 3r. Ruled 2026-10-04 (D323, on trial): the tactus rule

His words: "Yes. Let's try that." A note is structural at the second
rung if attacked on a tactus beat or lasting a tactus or more; the
idiom binding supplies the tactus (Palestrina: the minim). Rhythmic
weight only. The reduced rung's contour measure is the real-time form
over the structural notes alone. The agogic rule is the noted
alternative if this proves too coarse. Deeper rungs, when the span
levels arrive, bring their own retention rules.

### 3s. Ruled 2026-10-04 (D324): jerk is survival

His word: "A." Jerk = roughness of the reduced line ÷ roughness of the
surface, clipped to [0, 1]; with more rungs, the average survival rung
to rung. Dimensionless: no corpus center, comparable across idioms,
beside ζ. A window with fewer than two structural notes has no jerk
reading (not a zero) — his to change.

### 3t. Ruled 2026-10-04 (D325): the window

His words: "A sliding real-time window. Default: four seconds, sliding
by default of a quarter of its width. But those defaults are for
Palestrina." The window is the S8 smoothing scale, in real time through
the clock seam; width and slide are idiom-binding parameters, Palestrina's
being 4 s and a quarter (sensitivity 2–8 s, my construction). Cutting at
the D309 events is the noted remedy for cadence-straddling.

## 4. Estimators (proposed, all parameters his to rule)

**Investment (ruled, D300).** Per governed aspect *a*, in a window, a
fluctuation ratio r_a ∈ [0, 1]: the energy of the aspect's fluctuation over
its total energy, in that aspect's corpus-SD units per S2 (per context, per
§4 of the main document). An aspect **participates** when r_a exceeds its
participation threshold. Investment = participating aspects ÷ governed
aspects. With six governed aspects it takes the values 0, 1/6, … 1.

- It is an unweighted count, so **R04 (C91) is not engaged**: no measures
  are folded into one number by weights.
- The r_a are still recorded as named per-aspect series (C91's named-series
  rule), so nothing is lost by counting.
- Still his to rule: the aspect list per idiom, and each aspect's threshold
  (corpus SD as the center, his ear moving it, per C92's first amendment).
- My construction, flagged: participation uses S4's hysteresis — enter at
  the threshold, leave at a lower one — so investment does not flicker.

**The alternative reading, kept at his interest (not computed).** Investment
as the mean of the r_a: breadth and depth together. How the two relate:

- *They are two ends of one knob.* Replace the hard threshold with S4's
  graded membership, a ramp of some width around the threshold. Width zero
  gives his fraction exactly; a ramp spanning the whole range gives the
  mean of the r_a. No separate mechanism is needed to move between them.
- *What his reading has that mine lacks.* It needs no weights, and it
  answers a distinct musical question — how much of the texture is caught
  up — which the listener plausibly hears as a count of things in motion.
- *What mine has that his lacks.* It distinguishes one aspect roiling
  violently from one aspect barely over its threshold. Under his reading
  that depth is not lost; it lives in the per-aspect series, and arguably
  belongs to a third quantity (intensity) rather than to investment.
- *The cost of his reading.* It moves in steps, and the laws of motion act
  on continuous coordinates. A step is an impulse; S8's smoothing, already
  ruled as part of the model, is what carries it. With few governed aspects
  the steps are coarse, which argues for a generous aspect list.
- *Where they disagree most.* A passage with every aspect just over
  threshold reads 1.0 under his and low under mine; one aspect at full
  violence reads 1/6 under his and moderate under mine. Those two passages
  are the audition cases if the choice is ever reopened.

**Jerk.** Compute the fluctuation energy of the governed aspects at each
rung of a scale ladder. Two candidate ladders: (i) the levels of the span
hierarchy itself — A06's levels, the musical choice; (ii) windows of doubling
width — the neutral choice. Jerk = the **flatness** of that energy spectrum
across rungs: all energy at one rung → 0 (homogeneous); equal energy per rung
(a self-similar cascade) → 1 (fractal). Candidate formula: 1 − normalized
concentration (Herfindahl) of the rung-energy distribution; spectral-slope
estimators (Hurst/DFA style) are the alternative. Choice is O13.

## 5. Mechanics consequences

- **The core is untouched.** Two more coordinates in x; M, C, V, f apply as
  written. The main document's consequence 3 (§8) wanted evidence that the
  core survives new material without modification — neurokinesthetic turbulence is the
  first test case, and it passes on paper: everything idiom-specific lands in
  the binding (aspect list, weights, ladder).
- **Wells in turbulence coordinates.** Contexts plausibly *want* turbulence
  levels: Opening drives investment up (injection of energy); Tasis holds it
  off equilibrium (stored agitation); **Closure has its well at investment
  ≈ 0 — turbulence must die for a close to feel closed.** This extends the
  §5 mapping table: decaying un-driven turbulence is the fluid-mechanical
  commonplace, and it is S6 (dissipative) restated.
- **Hysteresis is inertia here too (§3):** established turbulence persists.
- **Boundedness.** Both coordinates live on [0, 1]; a quadratic well near a
  boundary gets clipped. Options: logit-transform the coordinate, or accept
  clipped wells. O15.
- **Coupling.** Investment is not orthogonal to tension (high investment
  will often raise tension). The generalized Riemannian M of §5 already
  allows ruled, context-local coupling; A08 says local-only, as ever.

## 6. Inverse-problem consequences

A seventh ill-posedness joins the six:

7. **The mean/fluctuation split is a choice.** The S8 smoothing scale now
   does double duty: it defines where the object's motion ends and its
   turbulence begins. Energy moved across that line converts "the landscape
   pulled it" into "the texture roiled" and back. The scale must be **ruled**
   (it is part of the model, as S8 already says), and varied as a sensitivity
   check exactly as the assumed tempo is.

And one relief: the residual of the mean-trajectory fit is no longer pure
nuisance. Its statistics are predictions of investment and jerk, giving the
fit a second, partly independent target.

## 7. Prototype impact (§9 revised)

Step 1 (synthetic identifiability) gains a part B: generate fluctuations
with **known** investment and jerk — e.g. band-limited noise at one rung
(jerk ≈ 0) versus 1/f self-similar noise across rungs (jerk ≈ 1), at several
amplitudes — add the step-sampling and S8 smoothing, and check the §4
estimators recover the planted values. If they cannot, redesign the
estimators before the corpus, same discipline as the main document's step 1.
The 1-D prototype stays 1-D for the mean motion; turbulence is estimated on
the same dimension's fluctuation.

## 8. Open decisions (continuing the main document's numbering)

| ID | Question |
|---|---|
| O11 | The name. **Settled for now (D300):** the collision is lived with; qualify in prose. |
| O12 | Investment. **Reading settled (D300):** fraction of governed aspects participating. Still open: the governed-aspect list per idiom, and each aspect's participation threshold. |
| O13 | Jerk: the scale ladder (span-hierarchy levels vs doubling windows) and the flatness formula. |
| O14 | The mean/fluctuation split: confirm it is S8's smoothing, and rule its scale (with a sensitivity range). |
| O15 | Wells in turbulence coordinates per context; boundary handling on [0, 1] (logit vs clipped). |

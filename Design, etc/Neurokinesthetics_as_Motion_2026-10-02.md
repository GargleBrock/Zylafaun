# Neurokinesthetics as Motion

*Zylafaun — working notes on heterogeneous neurokinesthetic space and
quasi-physical motion through it. Compiled 2 October 2026 from the design
conversations of 30 September – 2 October, for continuation in Claude
Code.*

## 0. Purpose

Musical feeling is embodied, and bodily motion is experienced in Newtonian
terms: weight, gravity, momentum, velocity, acceleration. The project
investigates whether a quasi-physical object can be defined that moves
through a multidimensional neurokinesthetic space, governed by invented
laws of motion. The architecture must apply to all idioms; each idiom may
have its own object parameters and its own spatial dimensions.

The work rests on two of Anonis's documents: *Opening / Tasis / Closure*
(hierarchical span functions) and *Musical Objects in Heterogeneous
Multidimensional Space v2* (voice-objects, the relational field, the
ensemble-object, no single global metric; A06–A08).

## 1. Settled decisions

| # | Decision | Status |
|---|---|---|
| S1 | No ruling that Euclidean distances are used to distinguish states. Distinction of states is a separate matter from distance. | Settled |
| S2 | Scaling: the corpus standard deviation is the center of each weight; the ear adjusts weights off center (the pattern of C92's first amendment). Under the mechanics, this scaling sets the mass matrix M. | Settled |
| S3 | Which subspaces may be treated as Euclidean: deferred. Working answer: continuous dimensions with the discrete context held fixed. | Open |
| S4 | Experience progresses fuzzily; threshold-defined state classes are nonetheless useful. Classes use graded membership and hysteresis. | Settled |
| S5 | Discrete dimensions act largely as contextualizers of the continuous layer (with the refinements in §4). Accepted with all conclusions of that analysis. | Settled |
| S6 | The laws of motion are dissipative and driven, not energy-conserving. | Settled |
| S7 | Time base is real time, not musical time (chronons). | Settled |
| S8 | Sampled neurokinesthetic coordinates (step functions at onsets) are smoothed or interpolated before dynamics are computed; the smoothing is part of the model. | Settled |
| S9 | The architecture is idiom-general: a shared mechanics core plus idiom-specific bindings. | Settled |

## 2. Heterogeneous space: operations by dimension type

A Euclidean space needs real coordinates, meaningful addition and scaling,
and an inner product (which supplies distance, angle and orthogonality).
Each dimension type supports a different subset.

| Type | Example | Meaningful | Not meaningful |
|---|---|---|---|
| Ordinal | Cadence grade: Full > Weakened > Evaded | Compare, rank, median | Differences, mean |
| Categorical | Mode, function label | Equality, frequency | Order, distance |
| Cyclic | Pitch class, metric position | Differences modulo the period, circular mean | Ordinary mean, linear order |
| Interval / ratio | Register (semitones), activity, tension | Differences, means, scaling | — |

**Conditions for treating a subspace as Euclidean.** All three must hold:

1. Every dimension is interval or ratio scale (others only through an
   encoding, which is a design decision).
2. The dimensions share a unit, or a conversion is ruled. Any distance
   over several dimensions combines measures into one number, which R04
   (C91) reserves to ruling.
3. Orthogonality is defensible. By A08, relations between dimensions hold
   only locally, so a Euclidean treatment is valid only within a stated
   context.

A Euclidean neurokinesthetic space is therefore a declared derived view of
the heterogeneous state — chosen dimensions, ruled scaling, stated context,
not invertible — never the state itself. The voice registers in semitones
are the clean example; octave equivalence or unordered voices turn the
space into a quotient of ℝ<sup>n</sup> (Tymoczko, *A Geometry of Music*,
2011).

**Distance versus difference vector.** A distance tells whether and how
much two states differ within a subspace, under the ruled scaling. It does
not tell which dimension or which direction. The same computation yields
the signed per-dimension difference vector; record both.

**Metric-free comparisons that remain available:** per-dimension
difference series (as R04 requires); dominance (A ≥ B in every ordered
dimension), a weightless partial order; threshold conditions per dimension
(Q04b's region definition).

## 3. Distinction of states

Distance asks how far apart two states are; distinction asks whether they
are the same state. Distinction needs an identity criterion, not a metric.
It must specify:

1. **A per-dimension equality test fitted to type:** identical value
   (categorical); equal under the modulus (cyclic); same rank (ordinal);
   exact equality or within tolerance (interval/ratio). Two states are
   distinct if they differ on any participating dimension. No weights are
   involved, so R04 is not engaged.
2. **Which dimensions participate.** If all do, nearly every pair is
   distinct. The participating set is a claim about what makes two moments
   feel like the same moment.
3. **Identifications (quotients):** octave equivalence, voice exchange,
   transposition.
4. **Level.** By A06 a stretch can be Opening at one level and Tasis at
   another, so identity is indexed by level.

**Tolerance breaks transitivity** (the semiorder problem: Luce 1956;
Poincaré on sensation). Exact equality is transitive but perceptually
wrong; tolerance is perceptually honest but yields neighborhoods, not
classes; bins are transitive but their boundaries are arbitrary. A
tolerance expressed in corpus-SD units, adjusted by ear, uses the same unit
as S2.

**Resolution adopted (S4).** The trajectory is continuous and experienced
fuzzily. Classes are regions defined by thresholds that the trajectory
passes through, with:

- **Graded membership:** membership ramps near a threshold rather than
  switching 0→1. This dissolves the transitivity problem.
- **Hysteresis:** enter at one threshold, leave at a lower one, so a
  trajectory at a boundary does not flicker. Whether listeners actually
  behave this way is an empirical question. Under the mechanics (§5),
  hysteresis follows from inertia.

## 4. Layered state: contextualizers and measures

The state is layered, not flat. A discrete layer selects a regime (mode,
span function at a level, cadential position). A continuous layer is the
trajectory experienced inside that regime. The context determines how the
continuous dimensions are read: the same tension means different things
under Opening and under Closure. This is the structure of switching
state-space models; Lerdahl's regional space is a musical analogue. It
realizes A08: the discrete dimensions are the context on which the local
relations depend.

**Consequences.**

- Euclidean views are valid within a context, not across contexts (working
  answer to S3).
- Corpus standard deviations for scaling (S2) are computed per context,
  not pooled; a pooled spread mixes distributions and is the wrong unit for
  each.

**Refinements.**

1. **The useful split is contextualize vs measure, not discrete vs
   continuous.** Cyclic dimensions are continuous (circles). Metric
   position contextualizes; pitch class is mostly a coordinate.
2. **Some discrete dimensions are quantized measures.** Cadence grade is
   plausibly a coarse reading of continuous closure strength — an output of
   the continuous layer, not a context for it.
3. **Context changes are felt, and contexts can be ambiguous.** A mode
   shift is an event, not a silent reframing; modal finals can stay
   ambiguous; some changes are recognized only retrospectively (pivots).
   Remedy: model the context as a probability distribution over categories
   (a point on a simplex, which is continuous). Context change becomes a
   continuous, sometimes abrupt, sometimes revised shift of belief.
4. **Circularity risk.** If span function is inferred from the continuous
   dimensions and then contextualizes them, the analysis feeds on itself.
   It needs independent evidence (e.g. rule-based cadence detection, text
   phrasing) or an explicit fixed-point iteration with the risk
   acknowledged. This is the same circle as the ledger posting-rule problem
   in the Neurokinesthetics brief.

## 5. Mechanics of neurokinesthetics

General form of the laws:

<p style="text-align:center">M ẍ + C ẋ + ∇V(x; context) = f(t)</p>

- **x(t)** — position of the object in neurokinesthetic space (continuous
  layer).
- **M** — mass matrix, which is also the metric: kinetic energy =
  ½ ẋ<sup>T</sup>Mẋ. Set by the scaling ruling (S2). Anisotropic mass is
  natural (register heavy, activity light). A generalized (Riemannian) M
  allows non-orthogonal, context-dependent coupling, relaxing the strict
  Euclidean constraint in the way A08 requires.
- **C** — damping: why music comes to rest. Required, since the system is
  dissipative (S6).
- **V(x; context)** — potential landscape. Discrete contexts change the
  landscape, not the coordinates; an abrupt context change delivers an
  impulse.
- **f(t)** — driving force: what the composer or generator injects.
- Cyclic dimensions are angle coordinates, as for a pendulum. Hysteresis
  (§3) is inertia: established motion persists.

**Mapping to existing concepts**

| Mechanical term | Neurokinesthetic term |
|---|---|
| Potential energy V(x; context) | Tension (Hindemith tension possibly one component) |
| Gravity well | Stability: finalis, cadence goal |
| Injection of energy, departure | Opening |
| Held off equilibrium, stored potential | Tasis; Suspensio |
| Descent into a well with dissipation | Closure |
| Stored obligation | ThesisDebtLedger as stored potential energy |
| Damping | Loss of energy; coming to rest |
| Driving force | Composer / generator input |

**Precedent** (cited from memory; verify before relying on details): Steve
Larson, *Musical Forces* (2012) — melodic gravity, magnetism, inertia
fitted to listener data; Lerdahl, *Tonal Pitch Space* (2001) — tonal
attraction; Neil Todd (1990s) — expressive timing and vestibular motion;
Friberg & Sundberg (1999) — final ritardandi modeled on runners'
deceleration. None defines a full object with laws of motion in a
multidimensional neurokinesthetic space.

**Two roles, kept separate**

- **Analysis:** fit trajectories from the corpus and infer potential and
  damping; the fitted parameters are the empirical content of the laws.
- **Generation:** integrate the laws forward to obtain a target trajectory;
  Hindemith's constraint system realizes notes that follow it. Physics
  proposes; counterpoint disposes.

**Time base (S7): real time.** The model then predicts that tempo changes
felt momentum — testable by ear. The corpus is notation, so a tempo must be
assumed (see §6).

## 6. The inverse problem

Analysis observes x(t) and tries to recover M, C, V and f. It is ill-posed
in six ways:

1. **Scale.** Multiplying M, C, V and f by one constant leaves the
   trajectory unchanged; only ratios are recoverable. One quantity must be
   fixed by ruling — S2 fixes M.
2. **The driving force can absorb everything (the serious one).** With f
   unconstrained, any trajectory is fit exactly with any M, C, V; the fit
   then says nothing about the landscape. f must be constrained
   structurally, before fitting. This decides “the music pushed it” versus
   “the landscape pulled it”; the data cannot.
3. **Potential and damping trade off.** On one trajectory, position and
   velocity are tied; they separate only when the corpus crosses the same
   region at different speeds. Many phrases are needed.
4. **The potential is known only along paths taken,** and one path reveals
   only the slope along its own direction. The full landscape needs paths
   crossing each region in different directions.
5. **Context multiplies unknowns.** Each context has its own landscape;
   rare contexts will be poorly determined.
6. **Differentiation amplifies noise.** Acceleration is a second
   derivative of smoothed step data (S8). Remedy: fit by forward
   simulation, not by differentiating.

**Tempo dependence.** Stretching time by a factor a scales the acceleration
term by 1/a², the velocity term by 1/a, and the potential term not at all.
Fitted M, C, V therefore depend on the assumed tempo, which is a ruled
parameter of the analysis, varied as a sensitivity check.

**What makes it tractable:** fix M by ruling; constrain f structurally;
give V few parameters; pool many phrases per context; fit by forward
simulation; test identifiability on synthetic data first — if the fit
cannot recover known laws, it cannot discover unknown ones. The laws will be
partly ruled (M, the form of f, the form of V) and partly fitted (their
parameters). Several parameter sets will likely fit; the ear makes the
final choice.

## 7. Recommendations pending ruling

These were proposed but not yet ruled. Section 8 reclassifies the
Palestrina-specific parts as bindings.

### (a) Constraint on the driving force

Impulses at events identified independently of the neurokinesthetic
coordinates, with impulse sizes penalized. For Palestrina the best
independent source is the text: each new text phrase typically brings a new
point of imitation. Text boundaries, together with rule-based cadence
detection, also supply independent evidence for span context, breaking the
circularity in §4. An impulse J changes velocity instantly by J/M; between
impulses only the landscape acts.

### (b) Form of the potential

Start with one quadratic well per context: V = ½k(x − x<sub>0</sub>)².
With damping this is the damped oscillator:

| Parameter | Meaning |
|---|---|
| x<sub>0</sub> | Rest point: where the phrase wants to settle |
| k | Stiffness: strength of the pull back |
| ζ = C / (2√(kM)) | Damping ratio. ζ < 1: overshoot before settling. ζ = 1: fastest settling without overshoot. ζ > 1: slow creep to rest |

Add wells, or wells with width, only if the single well fails.

### (c) Tempo

Rescaling time changes the natural frequency √(k/M) but leaves ζ
unchanged. Tempo uncertainty is confined to the time-scale parameter; ζ is
a candidate tempo-invariant style constant. For Palestrina, assume a tactus
of about 60 per semibreve (from memory; disputed) and test sensitivity over
roughly 45–80.

## 8. Idiom-general architecture

| Mechanics core (all idioms) | Idiom binding (each idiom) |
|---|---|
| Form of the laws: M ẍ + C ẋ + ∇V(x; context) = f(t) | Which dimensions exist, and how each is computed from notes |
| Dimension types and their admissible operations | Which contexts exist, and how they are detected |
| Contexts as distributions over categories; landscape changes | Where the wells are, and how many |
| Force families: impulse, periodic, continuous | Which force family applies, and what triggers it |
| Real-time integrator; fitting by forward simulation | Tempo assumptions |
| Identifiability test harness | Corpus statistics for scaling, plus ear adjustments |

**Palestrina-specific items in §7 that are bindings, not core:** text
phrases as force events (vocal polyphony only); impulse-only forcing
(metric and dance idioms plausibly need periodic driving — the core must
allow periodic forcing from the start); wells at the finalis (modal
closure; tonal idioms differ, some idioms may have weak wells or none); the
tactus estimate.

**Consequences**

1. **Cross-idiom comparison is limited to dimensionless parameters** (such
   as ζ) on dimensions with the same meaning, i.e. on a shared subspace if
   one exists.
2. **An idiom change within a piece changes the dimension set itself.**
   Carrying the object across needs a mapping between spaces and a rule
   for momentum. Open; named, not solved.
3. **Test the core on two contrasting idioms early.** Otherwise Palestrina
   assumptions leak into the core. A stub second binding (metric pulse,
   functional tonality), run through the synthetic test, checks that the
   core needs no modification.
4. **Link to Idiom → Form → Surface.** The binding is plausibly where that
   model's Idiom layer meets the neurokinesthetics work, and could be its
   first concrete piece. That model exists only in design documents; verify
   against them.

## 9. First prototype (one dimension)

1. **Synthetic identifiability test, first,** written against the core,
   with Palestrina as the first binding and a stub second binding. Generate
   tension trajectories from known k, ζ, x<sub>0</sub> and impulses; add
   noise, step-sampling and the S8 smoothing; fit; check recovery. If
   recovery fails, redesign before touching the corpus.
2. **Define tension.** Open problem. The existing Hindemith analyzer lacks
   Series 1 classification and chord groups, so full Hindemith tension is
   not computable yet. Either build that first or use a declared
   provisional measure.
3. **Segment the corpus** at text phrases and rule-detected cadences.
4. **Fit by forward simulation:** M fixed by ruling; fit k, ζ,
   x<sub>0</sub> and impulse sizes per phrase by least squares on the
   trajectory.
5. **Compare against a null model** — a descriptive curve with the same
   parameter count (e.g. exponential decay). The physics earns its place
   only by doing better on held-out phrases; stronger still, fit each
   phrase's opening and predict its approach to the cadence.
6. **Test by ear:** integrate fitted laws forward, realize through the
   constraint system, listen.

Tightly clustered ζ across phrases would be a finding (a characteristic
damping of the corpus). Wide scatter means the single well is too simple or
tension is the wrong coordinate.

## 10. Open decisions

| ID | Question |
|---|---|
| O1 | Which subspaces are treated as Euclidean (S3); working answer: continuous dimensions within a fixed context. |
| O2 | Classify each discrete dimension as contextualizer or quantized measure. |
| O3 | Independent evidence for span function, to break the circularity. |
| O4 | Constraint on the driving force — core force families and, per idiom, triggers (rec. 7a). |
| O5 | Parameterization of the potential (rec. 7b). |
| O6 | Assumed corpus tempo and sensitivity range (rec. 7c). |
| O7 | Definition of the tension coordinate given the analyzer's current gaps. |
| O8 | Mapping and momentum rule across an idiom change within a piece. |
| O9 | Choice of second (contrasting) idiom for the stub binding. |
| O10 | Distinction of states: structural vs perceptual criterion; participating dimensions; which identifications hold for neurokinesthetics. |

## 11. Carried over from the Neurokinesthetics brief session (30 September)

- **Earlier offer, still deferred:** revise R07 and E10 in the brief
  (E10's reason for keeping span functions off notes is A06, not D139;
  voice-level neurokinesthetic data such as a note's tension share, E04,
  may be a NoteAnnotation); add the analysis-vs-specification scope
  distinction as a ruling; add A01 universality and the Euclidean question
  to the open questions.
- **Q12 naming:** “Tasis” (span architecture), “neurokinesthetics” (family
  of dimensions), “Suspensio” (state variable) look like three levels, not
  three names for one thing.
- **The ledger posting rule** (Q04a, P03, Q13b) is circular if
  requirements are defined by the devices that discharge them.
- **Existing code anchors for the neurokinesthetics work:**
  ThesisDebtLedger, SonorityPolicy delegates, cogency series,
  InterVoiceJudge. Counterpoint scoring already combines measures by
  weighted sum. Rulings touched: C79, C91 (R04), C92, D139, D288; issue
  ISS-232.
- **Repository:** GargleBrock/Zylaphon2025 (GitHub copy last pushed
  2026-09-09; local work since then not visible). Ruling numbers are
  allocated with number-audit.ps1 on the local machine.

## 12. References to verify

All cited from memory, not checked: Larson, *Musical Forces* (2012);
Lerdahl, *Tonal Pitch Space* (2001); Todd (1990s, vestibular/motion
papers); Friberg & Sundberg (1999, final ritardandi); Tymoczko, *A Geometry
of Music* (2011); Luce (1956, semiorders); Gower (1971, mixed-type
similarity coefficient); Palestrina tactus ≈ 60 per semibreve.

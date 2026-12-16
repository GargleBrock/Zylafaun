# The faithful fifth-species plan — figure and pitch chosen together

Ruling C27 (2026-08-07). Ordered by the user: "Create a phased plan. And
proceed." This document is the plan of record; each phase ends at a
measurement gate, and NO phase begins before the previous phase's numbers
and his audition verdict are in.

Per his same-day process order (CLAUDE.md, "Limitations are stated up
front"), every phase carries its LIMITATIONS explicitly.

## Why (the finding this plan answers)

The florid engine draws every voice's rhythm figures from the seed BEFORE
any pitch is searched (`VoiceRhythmGrid`, ruling C10). That is faithful
pedagogy for species 1–4, where the species prescribes the rhythm, but a
computational simplification of species 5, where the practice chooses the
figure and its pitches as one act. The simplification held while the rules
left slack. His two 2026-08-07 rulings (the ISS-136 pair gate; C26 silence
breaks the line) removed the slack — correctly — and the fixed rhythms
could not adapt: the four-voice structured paraphrase fell to 0/28 seeds
(ISS-137). The repair is not to loosen the rules but to give the search the
adaptation the practice itself has.

## Phase 1 — the tied two-minim preparation figure (BUILT with this commit)

The rhythm vocabulary (`GivenNoteRhythm`) gains **`TwoNotesTied`**: two
minims, the FIRST sung in motion, the SECOND tied over into the next given
note. This is the textbook form of the suspension preparation. The cadence
planner's staged suspension chains prescribe it for the preparation given
note in place of `SuspensionAttack` (whose opening minim is a REST, so
under C26 every planned preparation was an entry from silence — the
measured plan-abandonment cascade behind ISS-137).

Scope pin: Phase 1 changes ONLY the planner's prescriptions. The free
choosers (Fux rules, style weight tables) do NOT draw the new figure yet —
the C25 corpus weights do not cover it, so free draws keep their measured
distributions untouched.

**LIMITATIONS of Phase 1:**
1. It repairs the PLANNED cadences specifically. Free-drawn syncopes still
   open with a rest and still demand consonant strikes; imitation entries
   and breath pre-statements are genuine entries from silence and remain
   under C26's consonance demand. How much of the four-voice solve rate
   returns is unknowable until measured — the gate below.
2. Every florid piece with a planned cadence changes: prior seeds produce
   different music, stored audition impressions and sweep baselines for
   such records are stale.
3. The corpus was not measured for this figure's frequency; its planner use
   is doctrine-driven (the treatises' preparation form), not statistics-
   driven. If he later wants the free choosers to draw it, the Palestrina
   corpus must first be measured for sung-versus-rested preparations.
4. The preparation's first minim is now a sung tone that must itself pass
   the melodic and modal rules — in rare corners harder to place than the
   rest it replaces.

**Measurement gate:** the deploy sweeps (2-voice, 3-voice, 4-voice
paraphrase textures, seeds 1–14 minimum) re-run; numbers recorded in
ISS-137; his audition of a solving four-voice seed if one exists.

**GATE OUTCOME (measured 2026-08-07, recorded in ISS-137):** solve rates
unchanged everywhere — two-voice 7/7, three-voice 2/7 (seeds 2, 6),
four-voice 0/14 — and the per-seed `cadence-plan-abandoned` profile is
unchanged within noise (sum 1572 before, 1578 after; five of fourteen
seeds byte-identical). So the rest-entry of the planned preparation was
NOT the binding refusal: the preparation pitch is PINNED by the close,
and where it lands dissonant against a standing co-voice it is refused
under either shape — the doctrine's own consonant-preparation demand
binds regardless of entry manner. Phase 1 is KEPT (the treatises' form
of the figure, at no measured cost), and the finding STRENGTHENS the
Phase 2 premise: only a search that can move the figures and the
co-voices together can seat the pinned tones. Phase 2 begins only on
his word after reviewing this outcome.

## Phase 2 — the joint figure-and-pitch search (the destination)

The figure choice enters the search. Sub-staged:

**2a — the fixed lattice.** The union grid becomes the SUPERSET of all
possible attack points of every figure (halves, thirds, quarters of each
given note — exact in chronons). Columns stay a fixed precomputed array;
which points a voice actually attacks stops being precomputed
(`_startsHere` and its derivatives become per-decision search state). A
decision becomes: at this voice's next unfilled given note, a figure AND
the pitches of its attacks, ranked by the pair grammar, the sonority
oracle, AND the style's rhythm weights as PRICES (the C25 statistics stop
dictating and start preferring).

*2a working design (settled 2026-08-07, built with this commit):*
1. Only a FLORID voice's unprescribed given notes are search-decided;
   species voices and prescribed given notes keep their statically forced
   figures and the exact arrays the engine has today, so a texture with no
   florid voice takes the identical column set and the identical code
   answers — the byte-identical pin by construction.
2. A figure decision is its own trail entry, made when the search's
   column tick first enters the given note, BEFORE any pitch is placed at
   that tick — so every voice's sounding picture (including a tied
   preparation's extension into the new given note) is settled before any
   co-voice judges a pitch there. A tie extension the decided figure
   creates answers for its newly spanned columns AT the figure decision,
   by the same spanned-column checks a placed note runs.
3. Figure candidates come from the chooser's new `WeightedShapes` form
   (the Fux rules filter to equal weights; the style table IS the
   weights) and are ORDERED by a deterministic weighted draw (exponential
   clocks over the engine's salted jitter): the first candidate is
   distributed exactly as today's chooser drew, so where the first choice
   solves the C25 surface statistics stand, and where it fails the search
   adapts instead of dying. The rebuild ladder's salt varies the draw —
   rhythm-adaptive rebuilds fall out of the design for free.
4. A cadence or imitation pin naming a free given note (the basizans and
   step-close penult pins, attack ordinal −1) resolves to its column AT
   the figure decision; a figure that cannot host a pinned ordinal is
   refused as a candidate. Pins on prescribed given notes resolve
   statically, exactly as today.
5. An obligation's due column can no longer be precomputed (the struck
   voice's next attack may sit in a not-yet-decided given note), so
   obligations are re-keyed "due at the voice's first attack after
   column X" and matched dynamically.
6. NEW LIMITATIONS found while designing, beyond the plan's list: (a) the
   single-voice-phase enumeration memo is DISABLED for florid voices (its
   key assumed a static grid) — florid solves lose that speedup until 2b
   re-derives it; the sonority memo stays. (b) Search Replay does not show
   figure decisions — pitch work only — until 2b reworks the trace.
   (c) The C10-3 windowed negotiation (deployed by nothing) falls back to
   the linear construction when an outer voice carries free figure
   decisions.

**2b — machinery re-tuning.** Budgets, the visit caps, the rebuild ladder,
the plan-abandonment valves, and Search Replay's trace format all assume
the fixed grid; each is re-derived and re-measured. The cadence and
imitation planners' shape prescriptions become pinned figure decisions
(a cleaner fit than today's pre-grid prescriptions).

**2c — corpus validation.** With weights acting as prices, the OUTPUT
rhythm distribution is emergent. Measure it against the corpus profile;
re-tune the prices until the distributions agree; record the loop's
numbers.

**LIMITATIONS of Phase 2:**
1. The largest engine rework since the joint engine was built; multi-
   session; the counterpoint thread carries no other feature work while it
   is open.
2. The branching factor multiplies by the figure count; solve times may
   rise; currently-solving textures may regress during the transition.
   (They may also improve — the current worst costs are hopeless grinds on
   hostile rhythm draws — but that is a hypothesis for the gate, not a
   promise.)
3. Every florid output changes again — the third reshuffle of this arc.
   Nothing florid auditioned before Phase 2 predicts what it produces.
4. The output rhythm distribution matching the corpus becomes an emergent
   property needing the 2c tuning loop — possibly several iterations.
5. Even the faithful form does not promise rich solve rates: the rules
   stay as strict as he has made them. What it removes is the structural
   inability to adapt, not the strictness.
6. The 1:1 and fixed-species paths stay pinned byte-identical throughout;
   any drift there fails the phase.

**Measurement gates:** after 2a on the small textures (2-voice parity with
today's quality); after 2b the full sweeps; after 2c the corpus
distribution comparison. His audition at every gate.

**2a GATE OUTCOME (measured 2026-08-07, built the same day):**
- Two-voice **7/7** (parity held); three-voice **7/7** (was 2/7);
  four-voice **14/14** (was 0/14 — ISS-137's defect, CLOSED with these
  numbers, record in ISSUES_RESOLVED).
- Realized duration mix of the solved four-voice set 30/47/22
  (wholes/halves/quarters) against the C25 corpus fit ≈ 30/46/23 — the
  weighted-draw candidate order held the style surface while the search
  adapted.
- The stored-record sweep: 66 deployments, 0 dead ends, 0 failures; every
  florid hash moved (limitation 3, as stated); the hash baseline was
  rewritten for the 2a surface. The suite's 1:1 and fixed-species pins
  are all green — the byte-identity pin (limitation 6) held.
- Suite 2634/2635 (the one red = pre-existing ISS-131). Full-suite wall
  time rose ~20s → ~72s: the florid enumeration memo is disabled (2a
  limitation (a)); re-deriving it is 2b work.
- HIS 2a AUDITION VERDICT (2026-08-07): "still fairly dreadful" — a
  quality verdict, not a solvability one — with the order to COMPLETE
  2b/2c, after which he audits measure by measure. He named the standing
  quality cause himself: line shape is unplanned (filed as ISS-138,
  queued on his order behind this plan's completion).

**2b GATE OUTCOME (built and measured 2026-08-07, on his completion
order):**
- The florid enumeration memo is RESTORED: the key gained the previous
  two attack positions and the governing figures, which together
  determine everything figure-dependent the enumeration reads; a static
  voice's extra key fields are zeros, so its entries are the pre-2a ones
  exactly.
- Search Replay carries figure decisions: FigureDecided/FigureRetracted
  trace events (with each figure's attack-onset span), the replay model
  stamps every note step with its governing figure, and the readout line
  shows it ("… · figure TwoNotes").
- Budgets measured, NO change needed: steps per solved deploy — 2-voice
  mean 3,269 (max 6,747), 3-voice mean 11,574 (max 44,950), 4-voice mean
  77,964 (max 149,729) against the voice-scaled ceiling of 750,000.
  Solve rates identical to the 2a gate (7/7, 7/7, 14/14) — also the
  memo's consistency evidence. The planners' shape prescriptions already
  ARE pinned figure decisions in the 2a construction (statically forced
  figures); nothing further to move.

**2c GATE OUTCOME (measured 2026-08-07):**
- The duration mix AGREES with the corpus fit (≈30/46/23% of notes as
  semibreve/minim/crotchet): 4-voice 30/47/22, 3-voice 30/48/20 — within
  the fit's own caveats; NO price change made. The 2-voice texture
  drifts to 29/52/18 (+6 halves, −5 quarters) — recorded, not chased:
  the corpus voices are all free voices in full textures, so the thin
  2-voice texture is the fit's weakest comparison.
- The SYNCOPE RATE does NOT agree and CANNOT be price-tuned: 0.5–0.6
  minim syncopes per 100 notes against the corpus's ≈7. Cause, measured
  and structural: the free syncope figure (SuspensionAttack) opens with
  a REST, and under ruling C26 a rest-entered strike must be consonant
  against everything sounding — ~95% of the figure's draws are refused
  and fall to other figures. Raising its weight would raise churn, not
  syncopes. The doctrinally correct sung form (TwoNotesTied) exists in
  the vocabulary but is excluded from free draws by the Phase 1 scope
  pin ("the C25 corpus weights do not cover it"). AWAITING HIS RULING
  (ISS-139): lift the pin — ideally after the Palestrina corpus is
  measured for sung-versus-rested preparations (the
  palestrina-statistics thread's territory) — or accept the rate.
- Also standing (a C25 fit caveat, not a 2c failure): the vocabulary has
  no dotted-figure or quaver-pair shape, so "shorter than crotchet" is
  0% by construction.

## What this plan supersedes

ISS-137's repair option 2 (re-drawing whole rhythm layouts on dead end) is
SKIPPED — subsumed by Phase 2. Option 3 (wait for the texture planner) is
moot for this defect; the texture planner (ISS-132(b)) remains its own
future work for its own defects (phrase-seam textures, evasion).

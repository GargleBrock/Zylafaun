# The top-line tenure plan: converting the synthetic-top-line and phrase-contour data into weights and algorithms

**Status: PLAN FOR HIS WORD — nothing built, no code touched.** Written
2026-08-20 in the counterpoint thread on his order "work up a plan to
implement the usable implications of this data in code." The data is the
2026-08-20 measurement recorded in
`PALESTRINA_SYNTHETIC_TOP_LINE_MEASUREMENT_SPEC.md` (both trees; the
palestrina thread reproduces it) and, behind it, the corpus record
`PALESTRINA_CORPUS_HEURISTICS.md` §3.3/§3.4/§8/§9. The plan stands under
rulings C61 (nothing here may preclude the agent-mode failure interaction;
the audit is the tweaking surface) and C62 (a system-written line is
revisable; a user-supplied one is absolute). His seven questions of the
same day were not yet answered when this was written; §6 carries the
answers ASSUMED, each marked, with what changes if he answers otherwise.
Every weight below is a knob with a corpus default or a [DESIGNER] draft,
per his standing order (parameterize rules and processes; name the knobs).

## 1. What the data licenses — and what it does not

Each implication names its number and the mechanism it implies. Nothing
unmeasured gets a weight.

1. **The soprano line is a RELAY, not a melody.** Rank 0 holds the top
   76.1% of sounding time (8 voices: 48.5%); the top trades owner about
   21 times per 100 semibreves; a tenure lasts a median 2.5 semibreves /
   4 notes. → The engine needs an object that says WHO holds the top WHEN
   (a tenure plan), not a soprano line written first.
2. **Two thirds of hand-offs are crossings with both voices sounding;
   one third are the top voice resting.** → Crossing at a planned hand-off
   is LICENSED; crossing elsewhere is priced (this is the rule form ISS-175
   has been waiting on, narrowed by battery (f) of the crossing spec).
3. **Arrivals above are imitation entries a third of the time and phrase
   beginnings more than half the time; the soprano's own re-entry above
   the voice that held the top is the commonest arrival (A 71%, C 65%
   have the new owner = rank 0); the lower voice's takeover signature is
   the unison transfer (D, 72% lower voice) plus the rest of A/C.** → The
   hand-off is an ENTRY event: the plan's hand-offs derive from the entry
   schedule (imitation plan) and the rest schedule (seam plan); a rank-1
   entry arrives on top 38% of the time, rank 2 12%, rank 3+ 3% — prices,
   not gates; a rank-0 entry arrives on top 92.7% — gate candidate.
4. **The synthetic line leaps at hand-offs (58% a third or more, 50% up)
   and is smooth inside a tenure (73% steps).** → No smoothness price
   across a hand-off; the voice's OWN line keeps its melodic rules.
5. **The opening imitative line is an arch 76.6% (general 67.0%), opens
   upward 60.8% (52.1%), peaks at 0.40 of elapsed time (0.286), rises and
   falls 5 semitones each (3 up / 5 down general), 6 direction changes.**
   → A phrase-shape plan per (slot, phrase) with these as its default
   distributions, conditioned on "opening point" vs "later point"; the
   ISS-138 Phase D object, minimal fields (LINE_SHAPE_PLAN_DESIGN.md Q3).
6. **The generated texture is 2.5× too homorhythmic** (all voices attack
   together 56.5% against 22.5%; oblique motion 27% against 45%; from the
   seed-12345 diagnosis, same day). → Rhythm choice must see the other
   voices: a texture context handed to the shape chooser.
7. **Parallel perfect fourths are ordinary (5,895; 93% between upper
   voices; ~4.5 per movement) and are heard only when the texture is in
   lockstep.** → A small price on parallel fourths, heavier when the
   fourth's lower note is the bass; the real cure is implication 6.
8. **Not licensed by the data:** any weight for dynamics, timbre or text
   (unmeasured); any gate on entry order (corpus: descending 1,749 /
   ascending 1,935 / mixed 3,646 — no preference); double-choir behaviour
   (proxy only); any claim that the top line is the only line the ear
   follows.

## 2. The model (data) — design alternatives, his to choose

### 2.1 The tenure plan object

`Services/Generators/Counterpoint/Texture/TopLinePlanning.cs` (new), beside
`SeamPlanning.cs`:

```
enum HandOffKind { TopVoiceReEntersAbove /*A,C*/, UnisonTransfer /*D*/,
                   TopVoiceRests /*B,E1*/, CrossingBothAttack /*C*/,
                   OldOwnerDropsBeneath /*E2*/ }
record TopLineTenure(int Slot, int FromGivenIndex, int ToGivenIndex,
                     HandOffKind EntryKind);           // how this tenure BEGAN
record TopLinePlanEntry(int Phrase, IReadOnlyList<TopLineTenure> Tenures);
record TopLinePlannerOptions(bool PlanTopLine = true,
    double TradesPer100Semibreves = 21, int TenureMedianQuarters = 10,
    double Rank1ArrivesOnTop = 0.38, double Rank2ArrivesOnTop = 0.12,
    double Rank3PlusArrivesOnTop = 0.03, double Rank0ArrivesOnTop = 0.927,
    double HandOffByRestShare = 0.31, double UnisonTransferShare = 0.157,
    ... )                                              // all corpus defaults
```

- **(a) DERIVED plan (recommended).** The planner reads the imitation
  plan's entries (who enters when, `EntryGivenIndex`) and the seam plan's
  rests (`RestingSlots`, `RestFromGivenIndex`..`RestEntryGivenIndex`),
  plus each slot's register rank, and DERIVES the tenures: the owner at
  each given note is the highest-ranked slot planned to sound there; a
  hand-off is where that changes; its kind follows from what changed
  (an entry above a sounding voice = TopVoiceReEntersAbove or
  UnisonTransfer by a drawn share; a rest = TopVoiceRests). The
  corpus-rate knobs then PRICE deviations in the search; they do not
  redraw the schedule. Tradeoff: no new schedule authority (the entry and
  rest planners stay the only clocks — no second clock to disagree with
  them); the trade rate follows from the entry delays and rest rates
  already planned, so the corpus trade rate becomes a MEASURED OUTPUT and
  a knob on those planners (entry delay is fixed at 2 given notes today;
  the corpus lag median is 3 semibreves on the semibreve grid — a draw
  replaces the constant).
- **(b) INDEPENDENT plan.** The top-line planner draws tenures first from
  the corpus distributions and REQUESTS entries and rests from the other
  planners. Tradeoff: the relay is shaped directly to the corpus numbers,
  but it becomes a clock that the imitation and seam planners must obey
  — three planners negotiating where today two cooperate; more code, more
  ways to disagree, and the form plan (points, soggetti) would have to be
  reconciled with it.
- **(c) Per-note ROLE only, no plan.** Mark each note's top-line state
  after the fact and price nothing. Measures; changes nothing. Rejected
  as an end state; kept as Phase 0's instrument.

### 2.2 Where the plan rides

A new optional request field `IReadOnlyList<TopLinePlanEntry>? TopLinePlans
= null` on `JointVoiceSearchRequest` (null = every pre-plan caller
byte-identical, the house form), assembled in `MultiVoiceComposer` beside
the cadence, imitation and seam plans; options in
`CounterpointPlanSettings.Values` (`TopLine`), so a caller with no window
sets them (D78). No UI in the first build beyond the plans drawer's
existing pattern; the studio readout's placement is his call, as it was
for the figure vocabulary.

### 2.3 The phrase-shape plan object (ISS-138, brought forward for the top voice)

`record LineShapePlan(int Slot, int Phrase, ContourClass Class, double
PeakWindowStart, double PeakWindowEnd /*share of elapsed time*/, int
FirstMove /*+1 up, -1 down*/, int RiseSemitones, int FallSemitones)`,
drawn per (slot, phrase) from two distributions: OPENING point (arch 76.6
/ falls 12.7 / rises 8.3 / level 2.4; peak 0.40; up 60.8; rise 5 / fall 5)
and LATER point (arch 68.9 / 21.6 / 7.0 / 2.6; peak 0.28; up 52.7; 3 / 5),
by voice position (outer-top / internal / outer-bottom rows of §3.4 where
they differ — the bottom falls a seventh). This is the MINIMAL field set
of LINE_SHAPE_PLAN_DESIGN.md Q3; binding strength is one scalar per role
(Q2/Q3 lean). Built for the TOP-VOICE slot first (his "the soprano has to
come first"), extended to the other slots after audition.

### 2.4 Annotation and diagnostics (C50/C59)

- A new `NoteBindingKind.TopLineHandOff` for an entry note the plan asked
  to arrive above or onto the held top (the C50 record already carries
  rule ids of charges, so the new rule ids below appear with no schema
  change). Whether the hand-off KIND is stored per note is a data-model
  question for him: (a) kind in the binding byte (cheap, visible in the
  Event Data dialog), (b) a separate top-line trace in the companion
  .zycomp (richer; larger file).
- Inspector heading **TOP LINE**: planned tenures per point; realized
  owner shares; trades per 100 semibreves; arrival kinds; all-attack
  share; oblique share; per-phrase contour class realized vs planned.

## 3. Engine integration — the algorithms

3.1 **Ownership price** (`top-line-ownership`, new ModalRuleKeys id +
catalogue row, Motion group, MultiVoiceOnly). At a column whose planned
owner is slot P, a candidate pitch for slot Q ≠ P that sounds ABOVE P's
sounding pitch pays `base × weight` — except at a planned hand-off column
(and the tenure it begins), where Q = the new owner and the crossing is
licensed at zero. Base [DESIGNER] 0.5; Baseline R weight [DESIGNER] 60.
This is the first WIRED crossing rule (ISS-175's `no-voice-crossing` row
stays catalogued; its rule form is answered by this plan's licensed /
priced split, pending the crossing spec's own numbers).

3.2 **Arrival preference at a hand-off** (`top-line-arrival`). At the
first attack of a planned hand-off entry, candidate pitches at or above
the held top pitch are DISCOUNTED by `arrivalWeight × (1 − rankRate)`
where rankRate is the corpus arrival-on-top share for the entering
voice's rank (0.927 / 0.38 / 0.12 / 0.03): a rank-0 entry below the held
top pays nearly a gate's worth; a rank-3 entry pays almost nothing.
Unison arrival onto the held top pitch is admitted at a UnisonTransfer
hand-off (the medieval upper-pair table already reads a unison as a
perfect consonance; the cantus-unison exclusion of C9 is untouched
because the cantus is not a free voice).

3.3 **Tenure length and trade rate** arise from the entry delays and the
seam rests (design (a)). Two existing constants become draws: the
imitation planner's `EntryDelayGivenNotes = 2` → a draw from the corpus
lag distribution (median 12 quarters; 4/8/12/16/20/24 quarters; on the
semibreve grid), and the seam planner's `RestExtensionGivenNotes = 3` →
kept, its rate knob unchanged. Gate metric: realized trades per 100
semibreves and tenure median against 21 and 10 quarters.

3.4 **Rhythmic independence** — `IFloridShapeChooser.WeightedShapes`
gains an optional `TextureContext? texture = null` (null = every caller
byte-identical) carrying, for the given note being decided: the number
of OTHER voices already committed to attack at its start, the number
holding through it, and whether the planned top owner attacks there.
`StyleFloridShapeChooser` multiplies a shape's weight by a complementarity
factor: when k other voices already attack at the given note's start, a
shape attacking there too is scaled by `1 − independence × k/(n−1)`;
shapes whose attacks fall where others hold are left at full weight.
`independence` [DESIGNER] 0.5, a knob; corpus targets are the GATE:
all-voices-attack share 22.5%, oblique share 45%. The Fux chooser ignores
the context (its species contracts are fixed). The engine supplies the
context from the figures already committed at that column (C27 2a runs
figure decisions before pitch work at a tick, so the committed set is
known).

3.5 **Phrase-shape pricing** (`line-shape-peak`, `line-shape-direction`,
`line-shape-extent`; plan-relative, Q4 (a)). For a slot with a
LineShapePlan: (i) before the peak window, a candidate above the running
maximum by more than the planned rise pays; after the window, a candidate
exceeding the planned peak pays (a second peak); (ii) the phrase's first
move pays when it contradicts the drawn FirstMove; (iii) a phrase-final
candidate whose fall from the peak is under the planned fall pays. All
priced, weights [DESIGNER], one binding scalar per role. Top-voice slot
first.

3.6 **Parallel-fourth price** (`limit-parallel-fourths`, beside
`NoParallelFifths` in ModalRuleset): similar motion keeping interval
class 5 pays base 0.15 between upper voices and 0.6 when the fourth's
lower note is the texture's bottom register [DESIGNER, corpus 93/7 split];
Baseline R row [DESIGNER] 40. Expected to be inaudible once 3.4 works; it
is a guard, not a cure.

3.7 **Failure policy** (C62's open question, RECOMMENDED form): the
planner draws K ranked tenure plans per seed (K = `MaxOuterBuildAttempts`),
ranked by distance from the corpus profile; rebuild attempt k uses plan k
(attempt 1 = the preferred plan; today's jitter salt still varies the
pitch draw). On a dead end the FAILING POINT's tenures are redrawn first
(regional rewrite using the C59 failure point: phrase index, voice, cause)
before the next whole plan is taken. Nothing here alters a user-supplied
line (C62.1); the chant under C.F. Freedom < 100 keeps its own rules.

3.8 **Measurement harness (Phase 0, no engine change).** A generated
piece is exported in the corpus `notes.csv` schema (File, Voice, Rank,
Position, OnTick, DurTicks, Pitch, Name, Measure, Beat, PhraseIndex,
ScoreIndex) from the companion `.zycomp`, so the SAME two perl passes and
the crossing/motion batteries measure engine output and corpus on
identical definitions. Lives in `Tools\CounterpointSweep` (the sweep
already re-deploys stored audits). Baseline for today's engine recorded
at that commit (seed 12345: all-attack 56.5%, oblique 27.4%, strict
parallel 6.1%).

## 4. Order and gates (each phase gated on measurement and his word)

- **Phase 0 — the harness.** Export + batteries + baseline numbers.
  Outputs byte-identical. Gate: the Inspector TOP LINE heading prints the
  batteries for a generated piece and the corpus numbers beside them.
- **Phase 1 — rhythmic independence + the fourth price** (3.4, 3.6). The
  smallest change that addresses what he hears ("parallel force"). Gate:
  all-attack share moves from 56% toward 22%, oblique from 27% toward
  45%, solve rates and solve time not regressed on the standard sweep;
  his audition.
- **Phase 2 — the tenure plan exists** (2.1(a), 2.2, 2.4 Inspector).
  Derived, logged, no pricing — outputs byte-identical. Gate: planned
  trades per 100 semibreves and tenure median within the corpus band;
  he has looked at one plan.
- **Phase 3 — ownership + arrival pricing** (3.1, 3.2, 3.3). Gate:
  realized ownership shares, trade rate, arrival-kind mix and
  arrival-on-top by rank against the corpus; crossing episodes measured
  by the crossing battery; solve rates; his audition.
- **Phase 4 — top-voice phrase shape** (2.3, 3.5). Gate: contour classes
  and peak positions of the top voice against §1.5; his audition. Then
  the other slots.
- **Phase 5 — failure policy** (3.7). Gate: dead-end rate and time on the
  standard sweep before/after; C61 check that the failure point, the
  constraining material and the windowless call path are all intact.

## 5. LIMITATIONS

1. **Plan-then-search stages what the practice does jointly** (the named
   structural simplification, his 2026-08-07 order): the tenure plan and
   the shape plans are drawn before the search and not adapted during it
   except by the Phase-5 redraw.
2. The top line is pitch height only; loudness, timbre and text are not
   modeled and the corpus cannot supply them.
3. The entry-relation weights are bracketed (detector lower bound 34–40%
   against the phrase-start ceiling 58–61%); the rank-conditioned arrival
   rates are computed over DETECTED entries.
4. Scope is three to five voices; six to eight (double choir) is measured
   only by proxy and is excluded from the defaults.
5. The corpus is masses (plus one motet); motets and madrigals may differ
   in an unknown direction.
6. Every weight marked [DESIGNER] is a draft for his tuning; the gates
   measure, they do not promise convergence to the corpus numbers.
7. Solve-rate and solve-time cost of 3.1–3.5 are unknowable until Phase 1
   and Phase 3 measure them; the rebuild ladder and the time governor
   bound the damage.
8. Phases 1, 3 and 4 change every florid output irreversibly against
   stored baselines and auditions; the sweep hash baseline is re-recorded
   at each such commit.
9. Design (a) makes the trade rate a consequence of the entry and rest
   planners; if the corpus rate is not reached by their knobs, design (b)
   is the escalation — a separate decision, not assumed.
10. The phrase here is the engine's phrase (the chant's, or the form
    plan's point); the corpus phrase is the rest-delimited line. The
    opening-entry profile applies to the FIRST phrase of a point.
11. C61: the per-note record gains at most a binding kind and rule ids;
    the failure point (C59) and the note data (D124/C50) stay
    addressable; every operation is a service call with explicit
    arguments (D78). Nothing here builds the agent-mode interaction.

## 6. Assumptions standing in for his unanswered questions (2026-08-20, 1b–7b)

- 1b construction → ASSUMED: a tenure plan over the joint search (not a
  line written first). If he rules "soprano slot written first as a
  shaped line" instead, Phase 4 moves before Phase 2 and the tenure plan
  becomes a constraint on the lower voices' fit rather than on all.
- 2b source of the plan → ASSUMED (a) derived from the imitation and seam
  plans. If (b), a TopLinePlanner with schedule authority is added and
  Phase 2 grows by the reconciliation with FormPlanner.
- 3b price or gate → ASSUMED prices everywhere except two gate candidates
  (rank-0 entry arrives on top; top voice never below the bass), both
  left as PRICES at near-gate weight in the first build so the audit can
  show whether a gate is needed.
- 4b scope → ASSUMED three to five voices now; eight-voice defaults not
  drawn.
- 5b what "the soprano" means for the shape objective → ASSUMED the
  voice's phrase carries the shape plan; the tenure plan says who is on
  top. If he wants the synthetic line itself shaped, 3.5 would price the
  synthetic line's notes across hand-offs — the corpus says it leaps
  there, so the plan advises against it.
- 6b next-melody policy → ASSUMED 3.7's ranked plans + regional redraw.
- 7b the five ISS-138 questions → ASSUMED the Q1–Q4 leans of
  LINE_SHAPE_PLAN_DESIGN.md (five roles derived with an override field;
  tier enum laxity table; minimal LineShapePlan; plan-relative pricing)
  and Q5 deferred.

## 7. What is needed from him

1. His word on §6 (strike or confirm each assumption) and on the §4 order.
2. The data-model choice in §2.4 (hand-off kind in the binding byte, or a
   separate top-line trace).
3. Whether Phase 0's harness export lives in `Tools\CounterpointSweep`
   (recommended) or inside the app as an Inspector action.
4. Nothing else: every weight is a knob with a default; the plan is built
   phase by phase on his "go," each phase's gate reported before the next.

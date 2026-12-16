# The Florid Organum Caller — design

**Status:** design ratified by the user 2026-07-08 (all four rulings below); build begun same day.
**Context:** the decision to bring the medieval styles alive FIRST (before authoring per-style
dissonance defaults) by giving the counterpoint engine florid rhythm — and the user's correction
of where the intelligence lives (see §1).

---

## 1. The governing conception (user, 2026-07-08)

> The evaluator is just that. It doesn't generate any notes. It's handed a note and its context,
> and it returns an evaluation — a floating-point number — on how well that note fits in the given
> local context, given the evaluator's rules and parameters. It is the CALLER's responsibility to
> build an intelligent line. That requires more than just knowing the technical rules of
> counterpoint. The florid rhythm has to come from a caller designed to construct appropriate
> florid segments in the appropriate place.

Consequences, pinned:

- **The evaluator (CounterpointTechnician / IIdiomRuleset.Score) never changes to "motivate"
  anything.** No activity rewards, no florid-drive. It stays a pure meter: note + context in,
  weighted strain out. (`TotalPenalty` is the floating-point number; the itemized violations are
  diagnostics for the Inspector's "why".)
- **All line intelligence lives in the caller**: contour, climax, register, figure choice, where
  melismas belong, and the rhythmic subdivision itself.
- **The `IdiotCaller` was test scaffolding only** (user, 2026-07-08). It keeps its place as a test
  baseline proving the plumbing; it has no production role beyond that.
- **Whole-line properties migrate to the caller.** Catalogue rules that cannot be judged one note
  at a time (single climax, ambitus discipline, stasis avoidance) are the caller's own parameters,
  not evaluator rules. Local legality (parallels, dissonance treatment, spacing, mode membership)
  stays evaluator-side.
- **Rejection policy is the caller's.** The evaluator returns strain, never yes/no; "can I use it"
  is the caller's tolerance threshold — per-style tunable.

## 2. The four ratified rulings (user, 2026-07-08)

1. **Two-pass architecture** — skeleton, then elaboration. ("Excellent design.")
2. **Density** — a per-style density profile varied by phrase position (moderate at the opening,
   most florid mid-phrase, contracting into the cadence), seed-varied within that.
3. **Figure vocabulary** — authored first; corpus-derivation refines later.
4. **Structural consonances** — unison, FOURTH, fifth, octave. The fourth is admitted as
   structural, as the repertoire does.

## 3. Architecture

### 3.1 Two passes over one phrase

The piece pipeline already hands the caller ONE PHRASE at a time (a form-tree leaf =
one phrase run extracted from the CF's recipe — `PhraseSpanExtractor` → `FormTreeBuilder` →
per-leaf `Generate` calls in `MultiVoiceComposer`/`CantusFirmusPieceComposer`). So the caller's
unit of work is the phrase, and the clausula target is the leaf's final onset. No new phrase
plumbing was needed (verified 2026-07-08).

**Pass 1 — skeleton.** For each tenor (CF) note, choose the STRUCTURAL TONE the upper voice
sounds at that tenor's onset: a perfect consonance in the medieval table (ic 0, 5, 7 — unison/
octave, fourth, fifth). Chosen for line reasons: an arch contour rising to a single climax
(seed-placed in roughly the second half of the phrase), register kept inside the ambitus,
stasis avoided (no third consecutive repetition of the same structural tone), the phrase-final
tone drawn from {unison, fifth, octave} (the fourth is interior vocabulary, not a final).
Each candidate is ALSO costed through the evaluator (strong position, full context), so the
meter has veto weight inside the skeleton too: cost = contour distance + technical strain.

**Pass 2 — elaboration.** Connect each structural tone to the next with a florid segment filling
the tenor note's chronon span. Figures come from the authored vocabulary (§4), density from the
profile (§5). Every proposed note is evaluated through the technician with an HONEST metric
position (sub-onset 0 = strong, the rest weak) and pair-lookahead: because the treatment grammar
identifies a device at its EXIT, a figure is costed as a whole (each note evaluated knowing its
successor) before any of it is committed. A figure whose summed strain exceeds the tolerance is
rejected and the next candidate figure tried; the final fallback is the bare structural tone held
for the whole span (always available, so generation never wedges).

### 3.2 Timing

Chronons only, engine-pure. A tenor note's span is divided EVENLY among its figure's notes
(remainder chronons on the last note so the tiling is exact). This approximates unmeasured
melismatic organum with even values — deliberate v1. **The rhythmic modes (Notre Dame measured
discant) are Stage 2, deferred** until that style is specifically built.

### 3.3 The medieval sonority table (ruling 4 made executable)

`SpeciesTableDissonanceJudge.Classify` is Renaissance: the fourth is a DISSONANCE. Under ruling 4
the sustained-tenor styles treat it as a perfect consonance. The dissonance-judgment module was
designed swappable for exactly this, so:

- A **medieval classification**: ic {0, 5, 7} = perfect consonance (unison/octave, fourth,
  fifth); ic {3, 4, 8, 9} = imperfect (thirds, sixths); the rest dissonant.
- A **medieval treatment-grammar judge** (`treatment-grammar-medieval`): the same temporal
  treatment grammar (passing/neighbor licenses at weak positions, suspension obligations, the
  unlicensed-dissonance master rule) judging SONORITY by the medieval table. Registered in
  `DissonanceJudges.All`, so it is also pickable in the studio's refinement drawer.
- Consequence, historically correct: with the fourth consonant, the 4-3 suspension subtype never
  fires under this judge — suspensions barely exist in this practice.

This is idiom VOCABULARY (the layering ruling: idiom = vocabulary, style = valuation): choosing
the sustained-tenor styles IS choosing the consonant fourth.

### 3.4 Selection at deployment

`SpeciesLevel.Florid` already existed in the topology ladder (declared Stage 0, never exercised).
Wiring: `MultiVoiceComposer.Compose` gains a species parameter (default `OneToOne` — every
existing path unchanged); `Florid` routes leaf generation to the `FloridOrganumCaller`.
`CounterpointPieceAbstraction` resolves the species from the agent's persisted style:
**Aquitanian polyphony / Notre Dame polyphony → Florid** (the sustained-tenor styles), and for
florid runs resolves the dissonance judge to the medieval treatment grammar. Everything else
stays 1:1 with the agent's configured judge.

### 3.5 Downstream (verified florid-safe, 2026-07-08)

- `PieceAssembler` places arbitrary events (barline splits + ties, rest filling) — no 1:1 assumption.
- `FreeVoicePhrasePlanner` assigns events to owned boundaries by onset — count-agnostic.
- `InterVoiceJudge` inner-joins free-voice pairs on exact onsets; florid voices simply judge only
  coinciding onsets. Acceptable v1 degradation, noted here so nobody mistakes it for full judging.
- Determinism: per-leaf seeds exactly as today (`baseSeed*31 + leafIndex` etc.); the caller uses
  one seeded RNG for all its choices. Seed → output invariant preserved.

## 4. The authored figure vocabulary (v1 — draft values, user corrects)

Tried in seed-shuffled preference order; each instantiated diatonically (in-mode steps), costed
whole through the evaluator, accepted under tolerance:

| Figure | Use | Shape contract |
|---|---|---|
| **Stepwise run** | gap-filling toward the next structural tone | opens ON the structural tone, moves by in-mode steps toward the target, ends within a step of it |
| **Neighbor circling** | static or near-static structural motion | departs a step (upper or lower), returns; ends on/next to the origin |
| **Chained thirds** | larger gaps | alternating third-leap + step, direction toward the target; at most one third-leap per figure half |
| **Cadential turn** | the penultimate tenor note, always | circles the final's approach tone and steps into the clausula |
| **Held tone** (fallback) | when everything else is rejected | the structural tone held for the whole span — always legal |

The shape contracts deliberately echo the chant cell-elaborator's proven contract (opens on the
elaborated note, ≤ 1 third-leap, ends one step from its target) — same design, re-instantiated
over a tenor instead of over text.

## 5. The density profile (v1 — draft values, user corrects)

Notes per tenor note, decided by position in the phrase, ±1 seed jitter, cap 4:

- opening tenor note: **2**
- interior: **2–4**, peaking near the climax region
- penultimate: **2** (the cadential turn)
- final: **1** (the clausula lands as one held tone; co-terminal with the tenor)

These numbers plus the tolerance and climax-position range form the caller's parameter set —
which is STYLE VALUATION, the same layer as the evaluator's sliders. When the deferred
per-style-defaults work resumes, a style's profile covers BOTH its evaluator weights and its
caller parameters. (That thread rejoins here.)

## 6. Deferred / explicitly out of scope

- **Rhythmic modes** (Notre Dame measured discant) — Stage 2, when that style is built.
- **Corpus-derived figure vocabulary** — refinement after the authored set audits well.
- **Full inter-voice judging of florid pairs** (onset-aligned only today).
- **Per-style default profiles** (the deferred defaults thread; rejoins at §5).
- **Drone realization** (pedal exemption; mode-pegged; extent/termination at application
  context) — see ISS-102/ISS-103; independent of this caller.
- Lookahead beyond the figure (whole-phrase search): the greedy-per-figure walk is a known v1
  limit; revisit if audition shows line-shaping failures.

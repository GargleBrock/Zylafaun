# Seed-1984 phrase-1 examination — briefing for the design sessions (2026-08-18)

Prepared during the seed-1984 phrase-1 examination, on the user's order to
execute what needs no ruling and bring back what does. Sources: the audit's
companion record (`(unsaved agent) · seed 1984 · 2026-08-17 16.47.20.zycomp`,
every note carrying its C50 annotation), `PALESTRINA_CORPUS_HEURISTICS.md` §16
(the executed ISS-152/ISS-170 measurement, in this tree since the thirty-second
merge), and the engine code cited per section. **Nothing here is built. Every
section ends in decisions that are HIS.** The deferred cadence faults (false
relation, empty arrival) are ISS-172 and are NOT treated here.

---

## 1. The ISS-170 design session — melodic interval conditioned on note value

### What the engine does today (verified in code)

All in `Services/Generators/Counterpoint/Idioms/ModalRuleset.cs` unless said:

- **`max-leap`** (florid branch): a flat price per interval class — 3rds 0.1,
  4th 0.2, 5th 0.25, m6 0.35 up / 1.0 down, M6 1.0, octave 0.4, beyond 2.0 —
  read nowhere against the note's duration.
- **`prefer-stepwise`**: flat 0.15-class charge on any leap, thirds exempt.
- **`avoid-immediate-repetition`** (florid branch): flat base 1.0 on any
  repetition, value-blind in the opposite direction — one price whether the
  repeated note is a fusa or a breve.
- **`leap-recovery`**: base 0.5, blind to the leaping pair's value.
- **`successive-leap-limit`**: catalogued in `ModalRuleCatalogue.cs`,
  `Wired: false` — charges nothing.
- The C25 `MelodicProfile` bass overrides (4th/5th/octave costs) are the only
  interval prices conditioned on anything, and the condition is register, not
  value.

### What the corpus says (§16, the session's data)

- **Interval by value (§16.5):** leap share (4th+) runs **0.3% (fusa) → 2.3%
  (semiminim) → 12.4% (minim) → 22.6% (semibreve)**. Fusas step 98.8%. The
  FASTER flank of a mixed pair governs the interval — shorter-flank
  conditioning is canonical.
- **Absences (§16.8):** m6/7th against a fusa: **zero in 624,804 intervals**
  (seed-1984's m6-on-fusas is a measured zero). 4th/5th against a fusa: 49
  total, 43 of them the ornamental rising entry into a ≥minim goal tone.
  5th+/8ve against a semiminim: 0.38%, and 1,403 of 2,363 are the LONGER note
  falling onto the semiminim — direction and flank order carry the licence.
- **Recovery (§16.6):** a semiminim-class leap heals by opposite step 75.8%;
  a breve-class leap only 19.7%. Opposite-direction share is flat 73–76% from
  minim up — what value changes is whether the recovery is a STEP.
- **Successive leaps (§16.7):** per-1,000-triples rate 0.00 (fusa) / 1.46
  (semiminim) / 9.81 (minim) / 19.42 (semibreve) — a 13× gradient, same
  outline vocabulary at every value. The wired rule can be a per-value RATE.
- **Repetition (§16.5 repeat column):** 0.4% (fusa) / 7.9% (semiminim) /
  14.0% (minim) / 24.3% (breve+). The engine's flat 1.0 charge is wrong in
  both directions: too dear at the minim, too cheap at the fusa.

### The rule-form alternatives (the session's first decision)

- **(A) Admission rule at the fast end, price above it** — the corpus's own
  shape (§16.8's engine-facing reading): at the fusa class leaps are
  inadmissible (with or without the one ornamental rising-entry licence); at
  the semiminim class 5ths/8ves stay admissible but priced, cheaper when the
  longer note falls onto the semiminim; minim and up keeps priced rules with
  value-scaled bases. Tradeoff: hard refusals prune the search (helps tight
  columns converge or dead-ends them — unknowable until the gates re-run);
  admission rules need an explicit licence list where the corpus has one.
- **(B) Value-conditioned price everywhere, no admissions** — one
  interval-by-value price table replacing the flat `max-leap` bases. Tradeoff:
  nothing is ever structurally impossible, so a tight column can still buy a
  fusa leap exactly as seed-1984 did; the fix is only as strong as the price.
- **(C) B plus a ceiling** — priced tables, with only the measured-zero cells
  (m6/7th on fusa) as refusals. The minimal-admission variant of A.

In the same sitting, per the commission: **wire `successive-leap-limit`**
(per-value rate from §16.7), and **value-condition `avoid-immediate-repetition`
and `leap-recovery`** from §16.5/§16.6 — each is one decision on the same data.

### Decisions that are his
1. The rule form: A, B, or C.
2. The mapping values (base prices / admission thresholds per §16 cell) —
   [DESIGNER] drafts can be put up from the tables for his tuning.
3. Whether `successive-leap-limit`, repetition, and recovery conditioning ride
   in the same build or follow separately.
4. Gates re-run after wiring (cost unknowable until measured) — accepted as
   part of the build?

---

## 2. The ISS-152 design session — shape admission by slot length

### The wiring fact (verified in code)

`StyleFloridShapeChooser.PaletteAt(givenIndex, givenCount, isPhraseLast,
isPhrasePenultimate)` — **the chooser never sees the slot's duration.** Any
admission mapping threads the slot length into that signature (and the organum
callers' grid path). The engine divides ANY slot proportionally
(`VoiceRhythmGrid.AttacksOf`), so TwoNotes on the subject's semiminim slots is
what wrote seed-1984's fusas — half of them imitation-PINNED tones, because the
imitation plan seats statement tones on whatever grid the shapes made.

### What the corpus says (§16.2–16.4, the session's data)

- **A minim span divides into at most two sung parts** (§16.3): three attacks
  0.4%, four attacks once per 26,000 spans. **A semibreve span divides freely
  up to four** (A1A1A1A1 a real 1.7%). The admission boundary sits BETWEEN
  minim and semibreve.
- **Fusas live in pairs** (§16.2): 96.5% paired, runs of 3+ = 54 in 1,319
  movements (36 of the 54 in two movements). Seed-1984's six-fusa run is a
  figure the corpus writes three times, stepwise every time.
- **Fusas are stepwise-through 98.3% and 99.0% off the tactus** (§16.4),
  concentrated 3.3× in the suspension regime — an ornament of the cadential
  approach, never of the resolution.
- **Cadential regimes suppress division** (§16.3 by-station): the engine's
  phrase-final SingleNote forcing already agrees; a station-conditioned
  mapping could carry the rest.

### The candidate mapping (a starting point for HIS choice, not a decision)

From §16.3 read directly: FourNotes/ThreeNotes admissible on slots ≥ semibreve;
TwoNotes/TwoNotesTied/SuspensionAttack admissible on slots ≥ minim; a semiminim
slot admits SingleNote only. This makes the seed-1984 fusa run structurally
impossible while keeping every corpus-real division. Variants: admit the fusa
PAIR (TwoNotes on a semiminim slot) at a small weight — the corpus's 0.3%
H1A0.5A0.5 pattern — or not at all.

### Decisions that are his
1. The shape-to-slot-length mapping itself (the table above or a variant).
2. Whether the mapping is flat or station-conditioned (§16.3's by-station cut).
3. Gates re-run cost, as in session 1.

**Sequencing fact:** §16.3's spans are grid-aligned (limitation §16.9.1); the
engine's slots are currently NOT (section 3). Applying the mapping to displaced
slots reads corpus tables against spans the corpus cannot exhibit — an argument
for settling section 3 in the same sitting or before.

---

## 3. NEW FINDING — the scaffold leaves the semibreve lattice after the subject (subsumes the weak-beat-arrival observation)

**Mechanism (verified in the record and the emitter's arithmetic).** P1's
subject carries canonical durations semibreve + three semiminims = 1.75
semibreves. C45 makes every filler exactly one semibreve and lets the CLOSE
absorb the lattice fraction — but the fraction is absorbed at the phrase END,
so every interior boundary after the subject sits at x.75: givens 4–9 run
1.75→7.75, the close attacks at 7.75. **The entire phrase body — every voice,
six of nine semibreves — is displaced a semiminim off the notated lattice.**

**Consequences observed in phrase 1:**
- Every minim in mm.3–8 attacks at x.25/x.75 — the weak semiminims of the bar.
  The corpus puts cadential arrivals on a strong minim **99.2%** of the time
  (§2.3); this arrival, and every interior strong beat, is off that grid.
- The displaced attacks are "off-grid" to the sonority oracle, so verticals
  were judged under **D109's 2.5× ceiling (28.75) instead of the grid ceiling
  11.5** — the t=6.25 vertical stood at 28.6. The displacement WIDENED the
  tension door for the whole phrase body.
- §16.3's span-division tables (grid-aligned by construction) cannot govern
  slots that are not on the grid — the ISS-152 mapping presumes this is fixed.

**Repair alternatives (the decision is HIS — each changes where the subject's
identity ends and the lattice begins):**
- **(3a) The FIRST filler absorbs the fraction** (1.25 semibreves, 1.75→3.0);
  every later boundary and the close return to the lattice. Subject rhythm
  untouched. The close returns to exactly one semibreve.
- **(3b) The subject's own slots are padded/quantized to the lattice** —
  touches the subject's sounding identity and every imitation statement;
  named as the invasive option, not recommended without corpus grounds.
- **(3c) Point lengths become lattice-plus-subject-remainder aware at the
  planner** — the FormPlanner drops the displacement before emission; larger
  rework, same output as 3a for this phrase.

LIMITATION: whichever repair, every free-fabric output changes and the C45
pins (close formula, whole-W fillers) are rewritten to the new arithmetic.

---

## 4. NEW FINDING — voice crossing is ungoverned (the phrase-1 soprano spends the cadence approach below the tenor)

**Mechanism (verified in code):**
- Each free voice's pitch window is anchored on the given's own range ± the
  user-set reach per stack (`MultiVoiceComposer.FloridSideAnchoredWindow`,
  C22) — adjacent windows overlap by the given's whole span, by construction.
- Register rank is assigned ONCE from window centers
  (`JointVoiceSearchEngine`, ~line 1490) for cadence roles and spacing; **no
  rule anywhere reads two free voices' relative order during the search.**
- **`no-voice-crossing` sits in `ModalRuleCatalogue.cs` marked `Wired: false`**
  — the same standing `successive-leap-limit` had in ISS-170.
- `ModalRuleset.AmbitusFor` is a flat placeholder (final−2..final+14, same for
  every role) and is not what the free-fabric path uses anyway.

**Evidence:** seed-1984 phrase 1 — the top-ranked voice descends to A3, a
sixth below the tenor's F4, for the full semibreve t=6.25–7.25, having sat
below the alto from t≈4.75; it re-enters its register by an octave leap into
its suspension. Palestrina crosses voices, but briefly and purposefully; a
top voice living as an inner voice for a third of the phrase is not the
practice. **The corpus rate/duration of crossing is UNMEASURED** — no section
of `PALESTRINA_CORPUS_HEURISTICS.md` measures it.

**Decisions that are his:**
1. Measure first (the standing pattern — a crossing battery: rate, duration,
   which voice pairs, register-return behavior) or rule now from judgment?
2. The rule form when ruled: wire `no-voice-crossing` as a price on crossed
   sonorities / a duration-of-crossing charge / narrower per-voice windows
   (cheapest, no new rule, but constrains lines everywhere, crossed or not).

---

## 5. Measurement gap — repetition RUN lengths

§16.5 measures single repetitions by value (minim repeats 14% — idiomatic).
**No section measures runs of repetition** (seed-1984's three consecutive A4
minims) or the oscillation figure (E–F–E–F–D–E). If value-conditioning
`avoid-immediate-repetition` (session 1) does not satisfy his ear, the
run-length cut is a small addendum battery for the stats thread — flagged
here so the gap is on record; commissioning it is his call.

---

## LIMITATIONS of this briefing

1. §16 carries one author-round of verification plus an independent from-CSV
   re-derivation — NOT the two adversarial rounds of the pre-enlargement
   sections (§16.9.5; ISS-166's warning stands).
2. Solve-rate cost of ANY admission rule (sessions 1 and 2) is unknowable
   until the gates re-run.
3. The candidate ISS-152 mapping and every named price are drafts from the
   tables, not decisions; all values are his to set.
4. Whether `avoid-immediate-repetition` actually charged in seed-1984's run
   (weights-bag membership at the deployed style) was not traced — if session
   1's re-pricing is built, the trace is moot; noted for honesty.
5. Sections 3–5 name repairs for phrase-1 faults; the deferred cadence faults
   (ISS-172) and modal-harmony governance (ISS-156) are untouched by all of
   them and will still be audible after any of these builds.

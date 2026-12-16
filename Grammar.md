# Grammar.md — Briefing for Authoring a Chant Melodic Grammar

> **What this file is.** A self-contained briefing so that two authors (this LLM and
> another) can each independently draft a melodic *grammar* for the Zylafaun chant
> generator. The user will merge the two drafts into the final grammar. **This is not
> the grammar itself** — it is the inventory of infrastructure, requirements, gaps,
> open decisions, and the required output format that any good grammar draft must
> address. Read it end-to-end before drafting; ground every rule in the components
> named here.

> **Scope note.** This grammar covers **melodic pitch well-formedness and style**
> (scale-degree sequences). It explicitly does **not** cover rhythm, dynamics, or the
> separately-tracked end-goal feature *recurring melodic shapes* (see §10).

---

## 1. The goal in one sentence

Produce a **single authoritative melodic grammar** — a hard well-formedness layer plus
a soft stylistic layer — expressed over **scale degrees relative to the modal finalis**,
that **every** chant generation path conforms to, so the studio can no longer emit
illegal leaps, uncompensated leaps, degenerate words, or mis-placed structural pitches.

The motivating defects (observed in live output): a 1-note "Opening" and 2-note
"Tenor"; an uncompensated descending fifth; an ascending sixth with no recovery; a
descending ninth; a phrase opening on B♭. None are currently caught (see §3, §4).

---

## 2. Representation / coordinate system (what the grammar operates on)

- **Degree**: an `int` = diatonic scale position **relative to the finalis**, where
  `0` = final, positive = above, negative = below. (e.g. mode 1/D: D=0, E=1, F=2, G=3,
  A=4, B=5, C=6, D=7.) Octave-equivalence is mod 7.
- **Word output** is a `ChantSchematic` (`Models/ChantSchematic.cs`):
  `Degrees : ImmutableArray<int>`, `NoteFlags`, `AccentWeights`, `SemitoneAdjustments`,
  `CentoReference`, `SegmentKind`, `Mode`, `FinalisMidi`, `ClosurePolicy`,
  `EstimatedChronons`.
- **Diatonic vs. accidental are separated.** `Degrees` are diatonic positions;
  chromatic inflection (B♭/B♮) is a *separate* per-note `SemitoneAdjustments` array
  produced by `AccidentalInflectionPass` and applied later in `SchematicProcessor` at
  the degree→semitone boundary. **A grammar must decide whether B♭/structural-pitch
  rules live in the degree layer, the inflection layer, or both.** (Note: in modes
  1,2,5,6,7,8 the B-step renders as B♭ *by default*; inflection only ever *raises* it,
  and never touches the first or last note of a word — which is exactly why phrases can
  open on B♭.)
- A melody is a tree: **Suite → ChantUnit → Phrase → Word**, each a
  `ChantTimelineNode` (`ViewModels/ChantStudio/ChantTimelineNode.cs`). Words are the
  leaves that carry `LastSchematic`.

---

## 3. The generation pipeline — where a grammar must hook in

Live path for the ModalChant Studio surface (the authoritative one; the Ductus path is
dormant — ignore it):

1. `StructuralTimelineViewModel.FinishTree` builds the suite→unit→phrase→word tree
   from morphology/genre. Each word gets a `Duration`; later
   `TargetDegreeCount = clamp(round(Duration), 2, 10)` sets its target note count
   (`ProjectorPipelineUnitStrategy`).
2. `GregorianChantStudioWindow.RunMelodyPipeline` anchors the seed tree
   (`suiteNode.NodeSeed`) then calls `ChantGenerationCoordinator.GenerateMelodies` →
   `ChantMelodyGenerator.GenerateMelodies`.
3. Per unit: `GenerateChantUnit` → **`ProjectorPipelineUnitStrategy`**.
4. Per phrase: **`ChantPhraseOrchestrator.ProjectPhrase`** — runs a **cell pre-pass**
   (Mediatio/Terminatio words get a cadential cell) then projects each word, threading
   `previousTailDegree`, `EndAnchorDegree`, and `ObligationState`.
5. Per word: `ChantWordProjector` → **`ChantWordProjectionEngine.Project`**, which
   branches:
   - **Cell-bearing word**: generate an *approach* (validated) then **splice authored
     cell pitches verbatim** — the combined surface is **not** re-validated.
   - **Other word**: `DefaultMelodicSegmentBehavior` tries **cento → corpus →
     stochastic**, each candidate gated by `ObligationScorer` (§4).
6. Emission: `SchematicSurfaceEmitter` / `MetricSurfaceEmissionStrategy` →
   `SchematicProcessor` (degree→semitone, applies `SemitoneAdjustments`, rhythm grid).

**The seams where well-formedness currently leaks** (a grammar must name a policy for
each):
- within a word — *validated* (against the thin scorer);
- word→word **within** a phrase — *partially* validated (junction seen via
  `ObligationState.LastEmittedDegree`);
- phrase→phrase join — **NOT validated** (`ProjectPhrase` resets per phrase);
- cell splice + cell pitches themselves — **NOT validated** (verbatim);
- unit→unit / inter-chant — **NOT validated**.

---

## 4. Existing infrastructure inventory (reuse vs. gap)

| Component | File | Provides | Current role | Reuse |
|---|---|---|---|---|
| `ModalContract` | `Modal/ModalContract.cs` | Per-mode: `Final=0`, `TenorDegree`, `MediantDegree`, `Ambitusceiling`/`AmbitusFloor`, `TritoneDegrees`, `ModeClass` (Authentic/Plagal); `IsTritone(a,b)` (mod-7) | Used by the live scorer + inflection | **Modal data source of truth for the live path** |
| `ModeProfile` | `Infrastructure/StochasticChant/Core/ModeProfile.cs` | `Final`, `Dominant`, `CoDominants`, `AmbitusLow/High`, `PreferredDegrees: map<deg,weight>`, `AvoidedDegrees: map<deg,penalty>`, `CadenceLibrary`, `RecitingTonePolicy` | Used by the rich engine | **Richer modal data; reconcile with `ModalContract`** |
| `ObligationScorer` | `Modal/ObligationScorer.cs` | HARD: tritone, consecutive same-direction leaps ≥ 4th, ambitus. SOFT: visit fulfillment, leap compensation, centripetal bias, ambitus decay, waypoint alignment | **The only gate in the live path** | Thin; the grammar likely supersedes/extends it |
| `ConstraintFilter` | `Infrastructure/StochasticChant/Core/ConstraintFilter.cs` | HARD (rich): max leap size, **leap healing/compensation** (strict), consecutive leaps, ambitus + span, subtonic-in-incipit, forbidden degrees, directional-run cap, smooth-hill, repeated patterns, oscillation, ending-window ceilings; probabilistic "allowance" sliders | **Disconnected** from studio surface; drives the standalone Stochastic generator only | **The closest thing to an existing grammar — strong reuse candidate** |
| `ScoringModel` | `Infrastructure/StochasticChant/Core/ScoringModel.cs` | Soft heuristic feature scoring | Disconnected (same engine) | Soft layer of the grammar |
| `LeapPolicy` | `Infrastructure/StochasticChant/Core/LeapPolicy.cs` | `MaxAllowedLeapSize`, `StrictMode`, `ConsecutiveLeapAllowed`, `RequireImmediateHealing` | Disconnected | Leap-rule parameters |
| `CandidateProposer` | `Infrastructure/StochasticChant/Core/CandidateProposer.cs` | Proposes next-note candidates; `IsLeap`, `IsStep`, `GetIntervalSize`, `GetMotionDirection` | Disconnected | Interval primitives |
| `AccidentalInflectionPass` | `Modal/AccidentalInflectionPass.cs` | Contextual B♭→B♮ (modes 1,2,7,8); never touches first/last note | Live (emission) | Structural-pitch rules hook here |
| `ObligationState` / `ChantSectionObligationState` | `Modal/` | Phrase-local state + chant-section-scoped Tenor/Mediant/Finalis visits, waypoints, phrase progress | Live | Two-tier obligation scope |
| Cells | `Centonization/Syllabic/` (`CellResolver`, `CellPlacementPlanner`, `CellPlacement`, `BuiltInFunctionalCellSets`) | Authored cadential degree shapes (`SyllableCell.FinalRelative`) for Mediatio/Terminatio | Live (cadences) | Authored vocabulary the grammar must police at the join |
| Corpus / cento | `Centonization/CentoFragmentPicker.cs`, `CantusIndexCentoFragmentSource.cs` | Length-distance fragment selection from the embedded Cantus corpus | Live (β path) | Authored vocabulary; corpus = rule-evidence source |
| `StochasticWordGenerator` | `Stochastic/StochasticWordGenerator.cs` | The projector path's note-by-note stochastic fallback | Live | Where a grammar-walk could attach in the live path |
| `CantusLeapStatistics`, `CorpusDerived*Provider` | `Infrastructure/StochasticChant/Core/` | Corpus-derived leap/ambitus/scoring defaults | Standalone | **Empirical defaults for rule parameters** |
| `MelodicSegmentKind`, `PhraseComponentKind`, `CadentialEventRole` | various | Functional labels (Opening/Tenor/Mediatio/Termination/ConjunctiveClosure, …) | Live | Function→rule keying |
| `MelodicMorphologyProfile`, `PhraseStructureTransform` | `Structure/Morphology/` | Genre/morphology → phrase structure | Live | Genre parameterization |
| `TraceLogger` | `Infrastructure/StochasticChant/Core/TraceLogger.cs` | Per-decision provenance log → Inspector | Live + standalone | Auditability requirement (every reject/choice logged) |

**Spec already on hand:** `Views/GregorianChantSpecs.md` (pipeline
ModeProfile→PhrasePlan→CandidateProposer→ConstraintFilter→ScoringModel→
StochasticSelector→TraceLogger) and
`Services/Generators/GregorianChant/Analysis_for_Implementation_docs/` (esp.
`MelodicArchitectureAndModalLogic.md`, `modal_constraints_and_prescriptions.md`,
`GregorianChant_Obligations.md`). These are prose; no `Grammar` class exists yet.

---

## 5. What the grammar must cover (rule taxonomy to fill in)

Each author should produce concrete rules under every category, with parameters and
hard/soft designation:

- **A. Interval / leap** — the allowed leap set (P4, P5, octave?); a **max single
  leap** (the missing rule — sixths/sevenths/ninths must be rejected or repaired);
  **compensation/healing** (a leap resolved by contrary stepwise motion); consecutive
  leaps; leap-direction bias; the sanctioned structural Final↔Dominant leap.
- **B. Contour** — directional-run cap; smooth-hill (over-regular arches);
  oscillation (ABAB); repeated n-gram patterns.
- **C. Modal / pitch** — ambitus ceiling/floor; total span; preferred/avoided/
  **forbidden** degrees; tritone (incl. across joins); subtonic handling; **structural
  B♭ placement** (may a phrase open/close on the B-step? when is it raised?); reciting-
  tone gravity.
- **D. Functional / zone** — per `MelodicSegmentKind`/zone expectations:
  incipit (mode lock-in, subtonic avoidance), recitation (tenor-axis), mediation,
  termination (cadence reachability, ending-window ceiling); **minimum musical
  substance per function** (an Opening/Tenor must be more than 1–2 notes).
- **E. Cross-boundary** — explicit rules for word/phrase/unit joins and the
  cell-splice join (the currently-unguarded seams).
- **F. Two-tier obligations** — phrase-local (compensation, centripetal pull, ambitus
  decay toward cadence) vs section-scoped (Tenor/Mediant visited; Finalis only in the
  terminal phrase).
- **G. Genre/mode parameterization** — which rules/params vary by mode and by genre.

---

## 6. Integration requirements & constraints (every draft must address)

1. **Single authority.** All four realization sources (cento, corpus, cell, stochastic)
   and all joins must answer to the same grammar. Name the enforcement point per rule.
2. **Determinism.** The generator has a strict seed-reproducibility invariant (seed
   tree, structural-index keyed). The grammar must be **deterministic and
   seed-threaded** — no `Random.Shared`/unseeded `Random`, no hash-order dependence.
3. **Choose an integration model** (or argue a hybrid):
   - **(A) Grammar-as-generator** — realization becomes a grammar-gated walk
     (propose → hard-filter → soft-score → seeded-select); cells/corpus become *bias*,
     not verbatim splices. Most faithful; largest change.
   - **(B) Grammar-as-validator/repair** — keep assembling from cells/corpus, then run
     the **merged surface (including joins and cell splices)** through the grammar;
     reject-and-regenerate or minimally repair on violation. Incremental; downstream
     policing.
4. **Authored-material policy.** Decide how cells and corpus fragments (which *can*
   violate rules) are treated: validated like anything else, grandfathered, or
   join-repaired only.
5. **Hard vs. soft, and probabilistic enforcement.** `ConstraintFilter` uses 0–10
   "allowance" sliders for several rules; decide which rules are absolute vs.
   tunable-probabilistic, and expose the knobs.
6. **Reconcile the two existing rule engines.** `ObligationScorer` (live, thin) vs.
   `ConstraintFilter`+`ScoringModel` (rich, disconnected). Pick one as canonical, or
   define the merge — do not leave two.
7. **Reconcile the two modal data sources** — `ModalContract` (live) vs. `ModeProfile`
   (rich). One must become authoritative (or a documented bridge).
8. **Auditability.** Every rejection/selection logged via `TraceLogger` with the rule
   id and reason (see [[diagnostics-to-inspector-log]]).
9. **Performance.** Per-note (walk) vs. per-surface (validate) cost; the studio
   regenerates whole suites interactively.

---

## 7. Decisions the grammar author must make (answer these explicitly)

1. Integration model: (A), (B), or hybrid — and why.
2. Canonical rule engine and canonical modal-data type.
3. Max-leap rule: exact allowed set + ceiling + the Final↔Dominant exception.
4. Compensation: hard or soft? immediate or within-N-notes? direction requirement?
5. Cross-join policy: validate joins? repair vs. regenerate on a bad join?
6. Cell/corpus: validate, grandfather, or join-repair?
7. Structural B♭: degree-layer rule, inflection-layer rule, or both?
8. Minimum-substance per function: concrete floors per `MelodicSegmentKind`.
9. Where each rule is enforced in the pipeline (§3 stage).
10. Conflict resolution when two hard rules collide (e.g. cadence target requires a
    leap the leap rule forbids).

---

## 8. Required deliverable format (so the two drafts merge cleanly)

Produce a **structured rule catalog** plus the decisions from §7. Each rule:

```
- Id:                e.g. LEAP-MAX-01
  Name:              short human name
  Category:          A–G (§5)
  Scope:             note | word | phrase | section | join
  Severity:          Hard (reject) | Soft (score, with weight) | Probabilistic (allowance 0–10)
  Parameters:        named knobs + default values (cite corpus evidence/CantusLeapStatistics where possible)
  Statement:         precise rule in degree-space (testable)
  Rationale:         chant-theory justification
  EnforcementPoint:  pipeline stage from §3
  ConflictResolution: what yields when this collides with another rule
  ReusesExisting:    component from §4, if any (e.g. ConstraintFilter.IsValidCandidate)
```

Plus, as prose: the §7 decisions, the chosen integration model with a migration sketch
(how `ObligationScorer`/`ConstraintFilter` are unified and wired into the live path),
the determinism plan, and a short list of new tests the grammar implies (e.g.
"no emitted surface contains a leap > P5 except the sanctioned Final↔Dominant gesture,
across word/phrase/cell joins").

---

## 9. File map (ground yourself here before drafting)

- Live generation: `Services/Generators/GregorianChant/ChantMelodyGenerator.cs`,
  `ProjectorPipelineUnitStrategy.cs`, `ChantPhraseOrchestrator.cs`,
  `ChantWordProjectionEngine.cs`, `DefaultMelodicSegmentBehavior.cs`,
  `Stochastic/StochasticWordGenerator.cs`.
- Live validation/modal: `Modal/ObligationScorer.cs`, `Modal/ModalContract.cs`,
  `Modal/ObligationState.cs`, `Modal/ChantSectionObligationState.cs`,
  `Modal/AccidentalInflectionPass.cs`.
- Rich (disconnected) grammar engine: `Services/Infrastructure/StochasticChant/Core/`
  (`ConstraintFilter.cs`, `ScoringModel.cs`, `LeapPolicy.cs`, `CandidateProposer.cs`,
  `ModeProfile.cs`, `CantusLeapStatistics.cs`, `CorpusDerived*.cs`, `TraceLogger.cs`).
- Cells: `Centonization/Syllabic/` (`CellResolver.cs`, `CellPlacementPlanner.cs`,
  `CellPlacement.cs`, `BuiltInFunctionalCellSets.cs`).
- Corpus/cento: `Centonization/CentoFragmentPicker.cs`,
  `Centonization/CantusIndexCentoFragmentSource.cs`.
- Structure: `ViewModels/ChantStudio/StructuralTimelineViewModel.cs` (`FinishTree`),
  `Structure/Morphology/`.
- Specs: `Views/GregorianChantSpecs.md`,
  `Services/Generators/GregorianChant/Analysis_for_Implementation_docs/`.
- Tests proving the rich engine works:
  `Tests/Zylafaun.Tests/GregorianChantTests.cs`, `ConsecutiveLeapRejectionTests.cs`,
  `StochasticChantNoConsecutiveLeapsIntegrationTests.cs`, `LeapDirectionBiasTests.cs`,
  `StructuralLeapGestureTests.cs`, `ObligationScorerTests.cs`.

---

## 10. Out of scope for this grammar

- **Rhythm** (Mensuralist/Solesmes/Semiological allocators), meter, ties.
- **Dynamics / velocity** envelopes.
- **Recurring melodic shapes** — the *separate* end-goal feature: reuse of motivic
  shapes expressed as scale-degree step patterns, transposable across the modal frame,
  to give the line motivic coherence. It rides **on top of** the grammar and builds on
  the existing `FormulaMemory`. Tracked as the finish line for the chant unit; do not
  fold it into this grammar.
- The **Ductus** pipeline (`Ductus/`, dormant/disconnected).

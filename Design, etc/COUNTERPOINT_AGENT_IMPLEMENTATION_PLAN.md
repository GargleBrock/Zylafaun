# Counterpoint Agent Generator — Implementation Plan

**Status:** PLAN — approved work not yet started. Written 2026-07-03 against HEAD `d1cec93`.
**Companion:** `COUNTERPOINT_AGENT_FABLE_V_BRIEF.md` (the consolidated state-of-the-world this plan
builds on). Everything the brief marks **Built** is treated as done here; this plan covers only the
distance from "runnable engine" to "deployable, configurable counterpoint style agent."

**What "implement the counterpoint agent generator" means.** The engine, the score/choose split, the
dissonance judge, the blackboard host, the texture timeline, and the first composition all exist.
What does NOT exist is the *agent* as the vision defines it: a **named, configured, parameterized
unit in a library** that the **blackboard selects and deploys over a span**, optionally shaped by an
**intention** drawn from the expression tree. This plan closes that gap in phases.

**If the joint search becomes slow, read ISS-149 before touching the algorithm.** The joint-voice
search is the one place in this program where allocation churn on discarded records — candidates,
obligations, rule evaluations, partial solutions — is the warranted first suspicion rather than a
distraction. ISS-149 holds what to measure, the answer that measurement would license (a slot arena,
whose retained seed is `Services/Infrastructure/SlotArena/`), and the settled points not to revisit.
It also records why the measurement must be taken against a GRADED search — free voices, plural
weighted criteria, no fixed line — and never against species counterpoint over a cantus firmus.
Analysis: `EVENT_STORAGE_STRUCTURE_REVIEW.md`.

---

## 0. Decision gates (user-owned — the plan routes around them, never through them)

These are decisions only the user can make. No phase below builds around an assumed answer; phases
that depend on a gate are marked and sequenced after it.

- **D1 — ISS-089: who bounds the free-voice count n? — DECIDED (user, 2026-07-03).**
  The authority is the USER or the COMPOSITION SYSTEM, never the generator's contract — Option B
  (blackboard assembly, generator stays sealed and two-voice) — with an absolute limit of FOUR
  (applied per side; see the interpretation note in ISSUES.md ISS-089).
- **D2 — ISS-087: which larger-temporal-structure step first?**
  (a) phrase-level generative contracts (drive-to-the-cadence), (b) divergent divisions (the
  Palestrina seamless join), (c) levels above the phrase. **Blocks:** Phase 5 ordering.
- **D3 — expression structure: tree or overlay?**
  `AESTHETIC_REGIONS_MODEL.md` works out a lateral expression tree; `IDIOM_FORM_SURFACE_MODEL.md`
  §5 demotes it to an advisory bias overlay and leaves the final form open (its open point #6).
  The user has stated (2026-07-03, in conversation) that a **separate expression tree** is the
  intent, whose input creates an **intention** for the agent. That statement should be confirmed
  and recorded in `IDIOM_FORM_SURFACE_MODEL.md` before Phase 6 starts. **Blocks:** Phase 6.
- **D4 — aesthetic vocabulary** (AESTHETIC_REGIONS open point #4, user said "later").
  **Blocks:** Phase 6 content (not its seam).
- **D5 — ISS-086 naming review** (user-led; ripples through serialization and display names).
  Independent of this plan's phases; do it with the user whenever they choose.

**Also settled already, relied on here, not re-opened:** the sealed-generator boundary (blackboard
commissions whole assets), the mode-resolution layering (engine receives one resolved
`ModeContext`), chronons-only timing, rules-live-in-the-idiom, determinism as a hard property.

---

## Phase 1 — The style-agent definition and library (no gates)

**STATUS: BUILT 2026-07-03** (uncommitted; see ISSUES.md ISS-088 for the build record — definition,
idiom registry, JSON library, window save/load row, 9 green tests). One deviation from the letter of
item 4: the window reaches the panel via `TextureBar.DrawerContent` because the `DropdownBar` drawer
is its own XAML name scope (no `x:Name` allowed inside it).

**Goal:** make "a configured agent" a first-class, named, saveable object.

1. **`CounterpointStyleAgentDefinition`** (new, `Services/Generators/Counterpoint/Agents/`):
   an immutable record capturing one configured agent —
   - `AgentId` (stable GUID) + `Name` (user-visible),
   - `IdiomId` (→ `IIdiomRuleset` registry),
   - `DissonanceJudgeId` (→ `DissonanceJudges.ById`),
   - `RuleWeights` defaults (the slider values),
   - the configured **texture section**: an ordered list of texture-unit entries
     (catalog key + percent duration + per-unit parameters), i.e. the serializable form of what
     the universal timeline displays. Single-unit is the common case and must stay trivial.
   - per-voice role data where the texture implies it (CF position, salience, ambitus policy).
   Pure data; no behavior; engine types only (no UI references).
2. **Idiom registry.** `DissonanceJudges` already models the pattern (`All`, `Default`, `ById`).
   Add the equivalent `IdiomRulesets` registry over `IIdiomRuleset` so `IdiomId` resolves the same
   way. One entry today (`ModalRuleset`).
3. **`CounterpointAgentLibrary`** (new): load/save the set of definitions as JSON in the app data
   location, following the `GlobalMelodyAssets.json` precedent. Deterministic serialization;
   versioned envelope so definitions survive later schema growth. Read API for the blackboard:
   `All`, `ById`, `Save`, `Delete`.
4. **UI wiring in `ContrapuntalStylesWindow`:** name field + Save/Load of the current timeline
   configuration as a named agent. Structure only — no new business logic in the UI. DialogLite
   conventions; any sliders are `ZySlider` with attached-event syntax.
5. **Tests:** round-trip serialization; library CRUD; definition → engine-input resolution
   (idiom + judge + weights resolve to the same objects every load); determinism of a run driven
   from a definition (same definition + CF + seed ⇒ identical output).

**Acceptance:** the user can configure a texture timeline, name it, save it, reopen the app, and
see it in the library. A definition fully determines an engine run given (CF, span, seed).

---

## Phase 2 — The per-unit parameter dialog, minus the gated controls (partially gated by D1)

**STATUS: BUILT 2026-07-03** (uncommitted; see ISSUES.md ISS-088 for the build record). Count
controls stubbed per D1 as planned. Item 3 (placement semantics) delivered as the sign-off note
`TEXTURE_PLACEMENT_SEMANTICS_NOTE.md` — NOT coded, awaiting the user's decision. Design addition
during the build: per-unit parameters live on `TextureUnitEntry` as nullable overrides
(null = inherit the agent's defaults; a non-null weight bag replaces the agent's outright), and
`TextureUnitParameterEdit.Apply` is the single normalization point.

**Goal:** double-click on a timeline unit opens its parameter dialog (today: placeholder border).

1. **Dialog (DialogLite)** hosting: idiom picker (one entry today), dissonance-judge picker,
   the **rule-weight sliders** (`ZySlider`) for the wired Stage-1 rules, grouped
   Vertical / Melodic / Motion / Cadence / Modal per the catalogue in the brief §3.3.
   Rules not yet wired in `ModalRuleset` are shown disabled (visible target set, inert).
2. **Free-voice count controls (×n above / ×m below): STUBBED, not built.** Display the counts the
   SVG unit declares, read-only, with a tooltip stating the bound authority is undecided
   (ISS-089/D1). No clamping logic on either interpretation.
3. **Placement semantics (ISS-082 open point #2).** The dialog needs the mapping from an exact
   texture selection to ambitus + above/below placement. Propose the minimal resolution in a short
   design note for user sign-off *before* coding this part: texture unit → ordered `VoiceKind`
   slots with `FreeIsUpper` per slot and default ambitus from `IIdiomRuleset.AmbitusFor`. This is
   a small decision but it is a decision — raise it, don't bury it in code.
4. **Tests:** dialog round-trips its values into the unit's entry in the definition; weights
   changed in the dialog change the engine result (one integration case).

**Acceptance:** double-click edits a unit's parameters and they persist into the saved agent.
Count controls visibly deferred, not silently invented.

---

## Phase 3 — Live deployment: blackboard wiring + production CF commissioner (no gates)

**STATUS: BUILT 2026-07-03** (uncommitted; see ISSUES.md ISS-088 for the build record). Two design
resolutions made during the build, both recorded there: (a) the deployed build step runs the PIECE
pipeline (`CantusFirmusPieceComposer`, phrase-aware per-leaf solving) via a new
`CounterpointPieceAbstraction`, not the whole-span `ContrapuntalAbstraction` — the plan's "consume
the payload and splice" wording would have regressed the musical output to a single-cadence
whole-span solve; the original abstraction remains live for buttons 1–2 and its tests. (b) The
ModalChant headless generation needed by the commissioner existed only as a transcription inside the
test batch harness — it was extracted to `Services/ChantStudio/HeadlessChantAssetPipeline` (one
shared copy; the harness delegates). Item 2's "read the live code first" resolved the docs tension:
`Construct()` is direct execution with goal-stack auditing; deployments run on MainWindow's live
`InMemoryBlackboard`.

**Goal:** the blackboard actually invokes the agent. This is the named "deferred wiring" and it is
the heart of "generator → agent."

1. **Agent selection seam.** The blackboard goal that wants counterpoint carries an
   `AgentId` (explicit user choice for now — blackboard *taste* in choosing agents is future) plus
   optional parameter overrides (weights, seed, span). Resolution order mirrors the settled mode
   policy: explicit override > definition default.
2. **Wire `ContrapuntalAbstraction` into a live blackboard run.** It is built and test-covered;
   this step is registration + goal enqueueing + resource consumption, following whichever
   execution shape `Models/Abstraction.cs` actually has (the brief flags the direct-vs-scheduler
   documentation tension — **read the live code first**, treat neither doc as gospel).
3. **Production `ICantusFirmusCommissioner`** backed by ModalChant, living **blackboard-side**
   (decision A is settled: the host holds no generator references). It commissions a *whole*
   `MelodyAsset` from a recipe + seed in the resolved mode; rejection carries a variation handle
   (new seed / constraint delta), per the sealed-generator rules.
4. **Span + length semantics.** Implement the resolved rule from the brief §4: the caller hands a
   duration (+ optional per-section seconds list); empty list + single texture → the duration is
   that texture's length; otherwise the configured percent durations divide it. Chronons only.
5. **Result integration.** Consume the published `CounterpointVoicePayload` and splice through the
   existing composition path (`PieceAssembler` precedent): CF and free voice onto surface
   channels, two-sided tree built by `TwoSidedTreeBuilder`, playback through the **workspace**
   path (chronon time base — the known PPQ trap).
6. **Diagnostics:** every deployment logs agent id, seed, resolved mode, span, and violation
   summary via `TraceLogger.LogInspectorEvent` — never a MessageBox.
7. **Tests:** end-to-end blackboard run with (a) supplied CF, (b) commissioned CF; determinism of
   the full path; defer path when the region/mode context is unresolved.

**Acceptance:** from a clean app session — pick a named agent, give it a span, press one action,
and a two-voice result lands in the composition, plays correctly, and renders in the Navigator,
with the CF commissioned automatically when none is supplied.

---

## Phase 4 — Multi-voice realization (GATED on D1)

**STATUS: BUILT 2026-07-03** under the D1 decision (Option B; see ISSUES.md ISS-089 for the build
record). Count controls live in the dialog (0–4 per side); `MultiVoiceComposer` assembles one
sealed two-voice run per free voice with stacked registers; `InterVoiceJudge` reports idiom-supplied
inter-voice strains board-side (parallels between all pairs, spacing between adjacent pairs);
`spacing-limit` wired into the idiom; tree and assembler generalized to N voices. Deliberately
deferred within this phase: voices-as-mutual-givens (needs a multi-given engine), doubling rules
(need full-chord context), enforcement/re-roll of judged strains (negotiation machinery, Phase 6
territory).

**Goal:** n>1 free voices, per the texture's ×n/×m multipliers.

- If **D1 = Option A** (generator contract): extend the engine/topology to solve multiple free
  voices in one run; activate the `[>2]` rule group (spacing, doubling) in `ModalRuleset`; the
  dialog clamps counts to `ContrapuntalCapabilities`.
- If **D1 = Option B** (blackboard assembly): the engine stays two-voice; the blackboard
  commissions one run per free voice against the same CF (each prior free voice becoming a given
  for the next, or independent — that sub-choice belongs to the D1 discussion); assembly and
  inter-free-voice obligation checking live blackboard-side as a judging pass.
- Either way: the count controls in the Phase-2 dialog come alive here, and the `[>2]` catalogue
  rules get wired and tested.

**Do not start any part of this phase before D1 is decided.**

---

## Phase 5 — The musical frontier: taste above the technician + ISS-087 (GATED on D2 for order)

**Goal:** replace the idiot caller as the *deployed* chooser, and give the free voice real
larger-scale structure. These are the user's named musical priorities; the order of the ISS-087
steps is D2.

1. **A taste-bearing caller with lookahead** (new `ICounterpointCaller` implementations beside
   `IdiotCaller`, same `CounterpointTechnician` underneath — the split exists for exactly this):
   first cut = bounded beam search over the span (beam width + horizon as parameters, seeded
   tie-breaks, deterministic), scoring = technician penalty plus *caller-side* shape preferences
   (climax placement, cadence approach) that are explicitly taste, not idiom rules. The idiot
   caller remains as the baseline/test scaffold; the definition (Phase 1) gains a `CallerId` so a
   style agent names its chooser.
   *Musical design of the taste terms is a conversation with the user before coding.*
2. **ISS-087 step per D2** — e.g. drive-to-the-cadence as a phrase-level generative contract, or
   the divergent-division policy replacing `MirrorBoundaries` in `FreeVoicePhrasePlanner` (the
   seam is already in place).
3. **Widen the wired rule set** in `ModalRuleset` from the Stage-1 subset toward the full
   catalogue (melodic rules first: leap recovery, outlined dissonance, single climax, anti-stasis)
   — each rule lands with its slider in the Phase-2 dialog and a test.

**Acceptance:** an A/B audition (same CF, same seed, idiot caller vs. taste caller) that the user
can run from the Inspector and judge by ear. Determinism preserved for both.

---

## Phase 6 — Intention from the expression tree (GATED on D3, content on D4)

**Goal:** input from the expression tree creates an **intention** for the agent — without ever
breaching the sealed boundary.

1. **Confirm and record D3** (expression = separate lateral tree) in `IDIOM_FORM_SURFACE_MODEL.md`
   open point #6, reconciling it with the "advisory overlay" wording.
2. **The `Intention` DTO** (engine-side, pure): the *resolved* expressive instruction for one
   deployment — concretely, a set of parameter deltas: weight adjustments, caller taste-term
   targets (e.g. climax position tolerance), ambitus bias — each carried **as a tolerance
   (target + acceptable range), not a point**, per the locked intent-as-tolerance decision.
3. **Translation lives blackboard-side.** The blackboard queries the expression tree over the
   deployment span (pull; defer while unready — the existing `Defer` path), **blends/translates**
   expressive goals into the `Intention`, and hands the agent the finished object. The agent never
   reads the expression tree, exactly as it never reads the board for mode. Incompatibility on
   audition runs the bounded-negotiation loop (Push/Defer, tolerance edge primary, budget
   backstop, least-bad compromise kept + Inspector-logged, session compromise counter).
4. **Vocabulary (D4)** decides *what* the expressive goals are and how they map to parameter
   deltas. Until then, the seam ships with a pass-through/no-op intention so the plumbing is
   testable without inventing the vocabulary.
5. **Tests:** intention deltas move the output deterministically; defer-until-ready; negotiation
   round trip with a synthetic incompatibility.

---

## Phase 7 — Cleanup and hardening (no gates; do opportunistically)

- **Retire superseded code:** the 22-frame `ContrapuntalStyleSelectorControl` and the
  `TextureSelection`/`TextureStrip` model + `TextureStripResolveTests` (both compile today,
  no live host).
- **A-metric CF read path** in `CounterpointAssetAdapter` (currently throws) — needed before a
  Solesmes-channel chant can serve as a CF.
- **Decide the monolith's fate:** `ContrapuntalEngine.Solve` vs. technician+caller as the single
  live path (the equivalence test makes this safe); one path should win to avoid drift.
- **Single dissonance authority (ISS-090 follow-through):** a Turbulence-backed `IDissonanceJudge`
  from `Services/Analysis/Harmony`, registered beside `species-table`, so the app converges on one
  dissonance model. Ships as an additional judge, never a silent replacement.
- The two Navigator viewer bugs (ISS-085) stay on their own track — viewer-side, not agent work.

---

## Sequencing summary

```
now:      Phase 1  →  Phase 2 (minus count controls)  →  Phase 3
gated:    Phase 4 (D1)        Phase 5 (D2 for order)       Phase 6 (D3, content D4)
anytime:  Phase 7 items, D5 naming review (user-led)
```

Phases 1–3 have no decision gates and produce the visible outcome — a named agent, saved in a
library, deployed live by the blackboard with an auto-commissioned CF. Phases 4–6 each sit behind
exactly one user decision and must not start early.

## Standing guardrails (restated, apply to every phase)

Chronons only; engine stays pure (no UI/blackboard references); rules live in the idiom, never the
blackboard; blackboard commissions whole assets and never reaches inside a generator; the CF is a
filler, never a driver — no inference of idiom/form from surface; determinism: same
(definition, CF, span, seed, intention) ⇒ identical output; diagnostics to the Inspector log;
DialogLite dialogs; `ZySlider` everywhere (attached-event syntax); span parameters named `length`.

# The Counterpoint Agent — Consolidated Brief for Fable V

**What this document is.** A single, self-contained briefing on Zylafaun's *counterpoint agent* —
the vision, the ontology it lives in, the architecture as actually built, the current state, the
open decisions, and the guardrails. It is assembled from the project's design notes (the "chats"),
the issue tracker, cross-session memory, and a direct read of the source. It is written to be read
**start to finish by a capable collaborator with no prior context**, and it doubles as an index:
every claim points to the authoritative file so you can go deeper (see §10, the source manifest).

**Provenance & currency.** Assembled 2026-07-03. Current as of git HEAD **`d1cec93`** on branch
`wip/tempo-function-channels`. **The working tree is clean and pushed** — everything described below
as "built" is committed. *Note:* the issue bodies in `ISSUES.md` and several memory notes were
written 2026-07-02 and still say "uncommitted"; that is stale — the texture selector (ISS-088), the
dissonance judge (ISS-090), and the harmonic analyzer all landed in commits `5f477a0`, `4e44600`,
`f101678`, `d682efe`, `d1cec93`. Where this brief and those older notes disagree on committed-state,
**this brief is right** (verified against git).

**One thing left blank on purpose.** §12 — *what we actually want Fable V to do with this* — is a
placeholder. That is the user's to specify (review the design? advance a specific slice? resolve the
decide-first question?), and it is deliberately not invented here.

---

## 0. Orientation — the whole thing in one page

Zylafaun is a WPF/C# application for **machine composition**. It does not write notes from a prompt;
it composes in a fixed, principled order — **Idiom → Form → Surface** — and treats every piece of
concrete material as a *filler seated in a declared slot*, never as something to reverse-engineer a
structure from.

The **counterpoint agent** is the part of the system that grows one or more *free* voices against a
*given* voice (a cantus firmus) under the rules of a chosen idiom. It is deliberately **not** a
"counterpoint generator" in the sense of a sealed box that emits a finished contrapuntal surface.
It is a **configurable, named style agent**: you pick an idiom, configure a texture (how many voices,
where the CF sits, how the free voices relate) and a dissonance sensibility, set default parameters,
and the result becomes a **named agent in a library**. A coordinator (the *blackboard*) later reads
that library, chooses the agent whose behavior fits its current goal, overrides parameters when it
wants something other than the defaults, and deploys it **over a span, from a node in the composition
structure** — possibly well below the finished surface.

What exists today, working and tested:
- A **pure, deterministic engine** that solves one free voice note-against-note (1:1) above or below a
  given cantus firmus in a **modal** idiom, driven by a **swappable rule set** whose every rule is a
  *graded weight* (a slider), not a hard boolean.
- That engine split cleanly into **a part that scores and a part that chooses** — a technique meter
  with no taste, and the most mindless possible caller on top of it. Taste is deliberately left as a
  seam *above* the meter, unfilled.
- A **pluggable dissonance judge** (which intervals count as dissonant, and when) as its own module.
- A **blackboard host** and a **cantus-firmus commissioning seam** that let the agent run as a
  knowledge source and get its CF supplied or auto-commissioned — built and tested, **not yet wired
  live**.
- The **first actual machine-made composition**: a two-voice cantus-firmus piece that builds, plays,
  and renders in the piano roll, with a real **two-sided structural tree** behind it.
- A **texture/style-agent configurator UI**: a universal timeline onto which you drop texture units.

What is *not* yet built: taste above the meter; any idiom beyond modal; any species beyond 1:1; the
per-texture parameter dialog; multi-voice (n>1) realization; live blackboard deployment; a production
CF commissioner. And two design questions are flagged **decide-first** (§7).

---

## 1. The vision — a counterpoint-STYLE agent, not a note-factory

This reframing is load-bearing; it governs *where* the agent is commissioned from and *what* it
returns. From `TWO_SIDED_COUNTERPOINT_TREE.md` §3 (verbatim intent):

> "'Counterpoint generator' is a misleading name … it implies a sealed box that emits a whole
> counterpoint asset at the surface. What is wanted is a **counterpoint-style agent** whose
> application is managed from layers below the surface … commissioned from a node on the composed
> side over a span, possibly well below the surface … It realizes a **lateral voice-branch**; it is
> not a surface note-factory."

Concretely (user framing, ISS-088):

- The current taste-less caller is a **functional stub** — one swappable configuration of the agent,
  replaceable later by something with taste.
- Once configured (idiom + texture + dissonance judgment + default parameters), the result is a
  **named counterpoint style agent**.
- The **blackboard reads a library** of such agents, decides which one suits its current goal, sets
  parameters when it doesn't want the defaults, and applies it.
- **The timeline the user configures is the SECTION handed to the agent, not the whole piece.** Most
  calls use a **single texture**; the multi-unit sequence is for the less-common case where a longer
  section carries an inherent pattern of changing textures.

The consequence for design: the agent must stay **small, sealed, and parameterized**. Intelligence
about *which* agent to use, *where* to deploy it, and *how* to satisfy its dependencies lives in the
blackboard, not in the agent.

---

## 2. The ontological home — Idiom / Form / Surface

The counterpoint agent is the **first concrete instance** of a broader settled ontology
(`IDIOM_FORM_SURFACE_MODEL.md`, the design-of-record for the top level). You need three ideas from it.

### 2.1 The forward-only spine

Composition is specified in a fixed order and **never inferred backward**:

- **Idiom** — declared first. The admitted event-set plus the preference rules governing selection
  and order. More general than "pitch space": it defines what "consonance", "cadence", "tension",
  "resolution", "stability" *mean*, or whether they apply at all.
- **Form** — selected or authored *within* the idiom. A typed constituent structure: a topology, a
  set of functional slots, and inter-slot obligations. Each slot advertises a realization contract.
- **Surface** — the concrete notes, realized into slots.

Dependency runs Surface → Form → Idiom; **specification runs the reverse, forward-only for the
machine.** The system **never infers idiom or form from surface material.** Recovering a latent
structure from a fragment is a human activity, outside the system's competence. Material dropped in
is **"filler, never driver"**: a seed *animates a declared slot*; it does not *generate* the idiom or
form. (This is why the CF is always consumed as a self-describing asset, and why reading its phrasing
is "generation provenance," not "surface analysis" — see §5.)

*Retired by this model, do not resurrect:* machine-side inference of idiom/form; GTTM as a universal
deep grammar (it is retained only as the *tonal idiom's* rule-set); "Region" as a top-level structural
or aesthetic block; a single privileged growth direction; an "affect-first" hard gate (affect is now
an advisory bias overlay).

### 2.2 Lateral trees & consistent co-division

The structural tree is **general multi-voice**, not monody-only. The test for whether concurrent
strands belong in one tree or several is **not** "are they simultaneous?" but **"do they divide time
consistently?"**

- **Consistent co-division** → strands live as *strata within one tree* (one division, many surfaces,
  no negotiation). **Note-against-note (1:1) counterpoint is this cheap case** — the two voices share
  one division, so the free voice just picks a pitch per shared onset. *This is where the first cut
  deliberately lives.*
- **Inconsistent co-evolution** → the strands are **separate lateral trees**, mutually aware.
  **Florid counterpoint is where the divisions drift apart** and true inter-voice negotiation begins.

Monody is the single-tree special case. **Counterpoint is where multi-tree stops being hypothetical:
two voices are two lateral trees.**

### 2.3 Two-layer cross-influence — the rule that must survive into code

How voices influence each other is **two layers that must never be collapsed**
(`IDIOM_FORM_SURFACE_MODEL.md` §3.5.2):

1. **Cross-influence RULES = inter-tree obligations.** *Static, idiom-supplied.* The species-
   counterpoint constraints — no parallel fifths/octaves, consonance on downbeats, dissonance
   treatment, cadence alignment. **These live in the idiom rule set, authored once. They must NOT
   migrate into the blackboard.**
2. **Cross-influence RESOLUTION = blackboard negotiation.** *Dynamic.* Per-tree goal stacks posting
   Push/Defer/Fail, arbitrated by precedence, spliced into composition data.

> The rule, verbatim: *"'the blackboard handles cross-influence' is true only of layer 2. The rules of
> cross-influence are idiom-supplied obligations and do not live in the blackboard."*

The lateral trees interact **only through the blackboard** (sealed-boundary discipline). The idiom is
the **source** of the obligations; the blackboard is the **venue** where they are negotiated; the
engine selects the notes. Losing this separation is the single most consequential design error to
avoid.

---

## 3. The architecture as built

All engine code is under `Services/Generators/Counterpoint/`. It is **pure**: no UI references, no
blackboard references, chronons only. It is fully unit-testable in isolation, and is.

### 3.1 Three orthogonal axes (kept orthogonal to prevent a combinatorial style explosion)

- **Axis 1 — Idiom** (the grammar of legal sound): a pluggable rule set, not a branch of `if`s.
  Modal (built), Tonal (future), Twelve-tone (future), Organum/quartal/etc. (future slots). Maps onto
  the existing `Syntax` enum in `Models/Pitch/Idiom.cs`.
- **Axis 2 — Texture topology** (the lateral-tree set and its inter-tree edges): nodes are voices
  (lateral trees), edges are inter-tree obligations. *Case 1 (asymmetric):* ≥1 given/pinned voice,
  free voices solved against it (directional edges). *Case 2 (symmetric):* every voice constrains
  every other (undirected, solved jointly). **One engine, two configs.** Only Case 1 / two-voice is
  exercised today.
- **Axis 3 — Elaboration / species** (rhythmic density against the reference): 1:1 → florid, the Fux
  ladder. Independent of idiom and topology. **This is the axis that turns a shared-division
  realization into two genuinely independent lateral trees.** Only 1:1 is built.

A per-voice **role layer** (not an axis): each voice carries `Given|Free`, a melodic-salience weight
(subordinate ↔ co-equal), register/ambitus, and its species level.

### 3.2 The pure engine + the score/choose split

The engine's inner loop is split into two named layers — the model's "scores vs. chooses" distinction
pushed down to a single note (ISS-082, commit `bd50372`):

- **`CounterpointTechnician` — scores, never chooses.** A single-note technique evaluator over a fixed
  idiom. Hand it one context + one candidate note; it returns a `TechnicalVerdict` (weighted penalty +
  which inter-tree obligations that note strains, and by how much). **It has no aesthetics: the score
  is a meter, not a judge.** A high penalty means "technically strained under *this* idiom and *these*
  tunings," never "musically wrong."
- **`IdiotCaller` — chooses, tasteless.** The most mindless client of the technician: propose every
  ambitus pitch, submit each, keep the lowest-penalty one (greedy, left-to-right, seeded tie-break).
  **The only aesthetic decision in the whole thing — "cleanest wins" — lives HERE, in the caller.**
  Swap this caller for one with taste (or a future taste model, or the composer) and the same
  technician serves a very different musician. **The idiot caller is a testing/baseline scaffold, not
  a design endpoint** — it exists to prove the technician and the pipeline (it is the placeholder
  chooser in the first-composition demo, Inspector button 3), and it is meant to be **replaced by a
  taste-bearing caller with lookahead** (§7, the user's named musical frontier). Do not read it as the
  intended chooser.

Real signatures (as built):

```csharp
public interface IIdiomRuleset {
    string IdiomId { get; }
    string Name { get; }
    RuleAssessment Score(in CandidateContext context, RuleWeights weights);   // total penalty + per-rule strains
    IReadOnlyList<CadenceShape> Cadences(ModeContext mode);
    Ambitus AmbitusFor(VoiceKind voiceRole, ModeContext mode);
}

public readonly record struct CandidateContext(
    int CfPitch, int CandidatePitch, int? PrevCfPitch, int? PrevFreePitch,
    bool FreeIsUpper, bool IsFirst, bool IsLast, bool IsPenultimate, ModeContext Mode);

public sealed class CounterpointTechnician {              // SCORES one note; never chooses
    public CounterpointTechnician(IIdiomRuleset idiom);
    public TechnicalVerdict Assess(in CandidateContext context, RuleWeights weights);
}
public readonly record struct TechnicalVerdict(double TotalPenalty, IReadOnlyList<RuleViolation> Violations)
    { public bool IsClean => TotalPenalty <= 0; }

public sealed class IdiotCaller {                          // CHOOSES: propose every ambitus pitch, keep cleanest
    public IdiotCaller(CounterpointTechnician technician);
    public GenerationOutcome Generate(GivenVoice given, TextureTopology topology,
                                      RuleWeights weights, ModeContext mode, long seed);
}
```

**The original monolith `ContrapuntalEngine.Solve(...)` still exists and is still called live** (by
the blackboard host and by Inspector test buttons 1 & 2). It walks identically — the test
`CounterpointTechnician​Tests.IdiotCaller_MatchesTheEngineNoteForNote` proves the caller reproduces it
note-for-note. `ISSUES.md` records the finding bluntly: *the "smart" engine "was always just this
idiot."* The engine's pure note currency is `VoiceEvent(StartChronons, LengthChronons, Pitch)`,
decoupled from `ZyNote`; the mapping to/from `MelodyAsset` is the adapter's job (§3.6).

Determinism is a hard property: same (CF, settings, seed) ⇒ identical output.

### 3.3 The idiom rule set (`ModalRuleset`) + the rule catalogue

`Idioms/ModalRuleset.cs` is the one concrete idiom (Fux-style modal). Every rule is a **graded weight
(0 = free … high = effectively hard), never a hard boolean**, so a hardness slider scales the penalty
— soft-CSP, the "playground, not enforcer" philosophy. `Idioms/ModalRuleKeys.cs` holds the stable
rule-id constants.

The **full catalogue** the sliders are meant to expose (design decision: expose *all*; rules marked
`[>2]` only bite with three or more voices and stay inert for the two-voice cut). Grouped for the UI
as Vertical / Melodic / Motion / Cadence / Modal:

- **Vertical:** consonance on strong beats; limit consecutive perfects; no parallel 5ths; no parallel
  8ves/unisons; no direct/hidden 5ths; no direct/hidden 8ves; no voice crossing; no voice overlap;
  spacing limit `[>2]`; interior-unison avoidance; harmonic-tritone avoidance; doubling rules `[>2]`.
- **Melodic (per voice):** stepwise preference; max leap size; no augmented/diminished melodic
  intervals; leap recovery; successive-leap limit; no outlined dissonance; single climax; ambitus
  limit; anti-stasis; immediate-repetition avoidance.
- **Motion (relational):** contrary-motion preference; limit consecutive parallel imperfects;
  oblique-motion allowance; avoid simultaneous same-direction leaps.
- **Cadence/boundary:** begin on a perfect consonance; end on a perfect consonance; penultimate
  approached by step (clausula); cadential/leading-tone treatment (ficta toggle); approach the final
  by contrary stepwise motion.
- **Modal identity:** mode-membership; modal-degree weighting (favor finalis/tenor/confinalis);
  mi-contra-fa mitigation.

**Only the Stage-1 subset is actually wired** (begin/end perfect, consonant downbeats, no parallels,
ambitus, contrary-motion preference, one stepwise cadence). The catalogue above is the target slider
set, verified by the Stage-1 test gate (see §6).

### 3.4 The pluggable dissonance judge

*Which* intervals count as dissonant — and eventually *when*, given voice-leading and metric position
— is its own swappable module (ISS-090 seam, `IDissonanceJudge.cs`):

```csharp
public interface IDissonanceJudge {
    string JudgeId { get; }
    string Name { get; }
    ConsonanceClass Judge(in CandidateContext context);   // receives the FULL context, deliberately
}
```

- The judge receives the **full `CandidateContext`** (not a bare interval) *on purpose*, so a future
  voice-leading-aware judge (passing/suspension legality, metric weight) plugs in without changing the
  seam.
- The default and only production impl, **`SpeciesTableDissonanceJudge`** (`Id = "species-table"`): an
  instantaneous interval-class table — ic 0/7 → Perfect; 3/4/8/9 → Imperfect; else (2nds, P4, tritone,
  7ths) → Dissonance.
- **`DissonanceJudges`** is the registry (`All`, `Default`, `ById(...)`).
- `ModalRuleset` takes an **optional judge via constructor** (defaults to `DissonanceJudges.Default`)
  and drives its consonant-downbeat AND begin/end-perfect rules off the judged class — never a
  hardcoded table. A test-only `EverythingConsonantJudge` proves the plug point moves scoring.

*Future single-source opportunity:* the ported harmonic analyzer's Turbulence model (§6, ISS-090)
could back a richer `IDissonanceJudge` so the app has one dissonance authority instead of two.

### 3.5 The blackboard host + CF commissioning (the sealed-generator boundary)

`ContrapuntalAbstraction : Abstraction` wraps the engine as a blackboard knowledge source. **Built and
fully test-covered, but no live blackboard invokes it yet.**

- `ValidateDependencies(...)` → true if no CF required; else true if a CF is supplied **or** a
  commissioner is present; else **defers** with `"cantus firmus required but neither supplied nor
  commissionable"`.
- `BuildInternal(...)` → resolve CF (supplied wins, else `commissioner.Commission(...)`, else Defer) →
  `CounterpointAssetAdapter.ReadGivenVoice` + `ReadModeContext` → `engine.Solve(...)` →
  `WriteFreeVoice(...)` → publish a `CounterpointVoicePayload(freeAsset, violations, cfUsed)` resource
  → mark completed.

**The sealed-generator boundary (decision A, the whole game).** When the agent needs a CF and none is
supplied, the **blackboard** — not the agent — commissions one in-idiom (e.g. from ModalChant) through
`ICantusFirmusCommissioner`. The host holds **no reference to any other generator.** This preserves the
project-wide rule (`blackboard-asset-generator-separation`): asset generators are **sealed,
deterministic black boxes**; the blackboard commissions/integrates/judges **whole assets** and never
reaches inside a generator's interior. Dependency direction is strictly Blackboard → generator, never
the reverse, never Blackboard → generator interior.

```csharp
public interface ICantusFirmusCommissioner {
    MelodyAsset? Commission(ModeContext mode, ContrapuntalCapabilities capabilities, long seed);
}
```

**Status:** the seam is built; the only implementation is a test double (`FixedCommissioner`). The
live ModalChant-backed commissioner is **deferred** — the first composition (§5) used a user-supplied
CF, so it was never needed yet.

### 3.6 The asset adapter, capabilities, and topology types

- **`CounterpointAssetAdapter`** — the *only* place `MelodyAsset`/`ZyNote` meet the pure engine.
  `ReadGivenVoice`, `ReadModeContext`, `WriteFreeVoice`. **Metric assets only** — a-metric throws
  `NotSupportedException` (a-metric read path is future work).
- **`ContrapuntalCapabilities`** (self-describing contract the system reads before running):
  ```csharp
  public sealed record ContrapuntalCapabilities(int MinVoices, int MaxVoices,
      bool RequiresCantusFirmus, string IdiomId) { public static ContrapuntalCapabilities ModalTwoVoice { get; } }
  ```
- **`TextureTopology`** (Axis 2 shells): `TextureTopology(Voices, Edges)`,
  `LateralTreeNode(ChannelIndex, Kind, MelodicSalience, Range, Species)`,
  `InterTreeObligation(FromVoice, ToVoice, Directional)`, enums `VoiceKind{Given,Free}`,
  `SpeciesLevel`. Only `OneToOne` / two-voice is exercised.

### 3.7 Mode resolution policy (settled)

"Mode" conflates two questions: (a) the CF's *own* identity (self-described by its asset's `Idiom` =
pitch-class set + origin + system kind), and (b) *contextual fit* (the composition's Foundation at the
target span, concurrent material, ambitus for the placement — only the blackboard knows this). When
they disagree that is a real conflict and **the blackboard is the arbiter**. Layered resolution,
highest wins: (1) explicit user override, (2) the asset's generator metadata/`Idiom`, (3) the
blackboard's Foundation at the span. Whichever wins is published as a constraint, and **the engine
receives a single, already-resolved `ModeContext`** — it never reads the asset or the board directly.

---

## 4. The style-agent configurator (texture selector — ISS-088)

A **texture** is a voice configuration — how many parts, where the CF sits, how independent the
accompaniment is. **Texture is orthogonal to idiom and style**: the same texture can host a modal
chant CF or a twelve-tone row. Idiom is a **precondition chosen before the selector opens**; the
strip carries no idiom.

**Design of record (user, 2026-07-02): ten drawn texture units + a universal timeline.** (An earlier
"continuous strip with fractional interleave" model, `TextureSelection`/`TextureStrip`, is
**superseded** — see §6.)

- **Ten textures, drawn and supplied** as SVGs (`Resources/OrganumSelectorFrames/*.svg`, 1282×325):
  CF with drone; CF with intermittent drone; Organum A; Organum B; Organum A interleaved with drone;
  Organum B interleaved with drone; CF with upper free voices; CF with lower free voices; CF with free
  voices above and below; free voices alone. Free-voice regions carry a **×n multiplier** (interior
  schema has **independent n above / m below** — user ruling). **Bare CF is NOT a texture** — it is the
  supplied given.
- **Mixing is explicit on a timeline**, not implicit fractional position. The selector is a **pure
  palette** of the ten units; the user drops units onto a timeline in order. Repetition is legal
  (Byrd A–B–A). The timeline the user builds is **the section handed to the agent**, most often a
  single unit.
- **Timeline interaction grammar (FINAL — no blanks, no Normalize; always contiguous, every edit
  redistributes the fixed whole):** (1) plain body drag — node + toward-side compress, far side
  expands; (2) Shift-click+drag — node keeps size and translates, only toward-side compresses; (3)
  edge drag — grabbed edge moves, opposite edge stays, others in the growth direction compress; (4)
  Delete — remove selected node, neighbors absorb its span; (5) double-click — open the node's
  parameter dialog; (6) insertion — drag a new unit near a node's begin/end, a small transient gap
  opens as an obvious drop target (drag-time affordance only). Scroll wheel resizes the selected unit
  symmetrically about its center.
- **The timeline is a UNIVERSAL control** — reusable everywhere in the app going forward *except*
  Gregorian Chant (which keeps its own). Generic over unit type (a typed chip = a texture SVG scaled to
  chip height).
- **Length semantics.** The caller hands the agent a **duration** and optionally a **list of seconds**.
  Empty list + single texture → the duration *is* that texture's length. Interleaved agent + list →
  read top-to-bottom per section. Interleaved + no list → the configured **default percent durations**
  divide the duration. The resolved value + its dimension displays just above each node's upper-left
  corner (built via a `CaptionProvider` caption band, live during drags; seconds arrive with blackboard
  integration).

**Built and live** (`d682efe`, `f101678`, `5f477a0`): `Views/Controls/UniversalTimeline/`
(`UniversalTimelineControl`, `TimelineUnit`, and the pure `TimelineRedistribution` weight arithmetic
with 14 green tests); `Views/Controls/ContrapuntalStyleSelector/ContrapuntalTexturePanel` (palette +
timeline in one frame, with `OrganumTextureCatalog` + a bespoke `OrganumFrameSvgParser`);
`ContrapuntalStylesWindow` (a modeless DialogLite hosting the panel in a `DropdownBar`; title
"Contrapuntal Textures"). **Not built:** the per-unit **parameter dialog** on double-click (its
content is specified — idiom, style, and free-voice counts — but the count controls wait on ISS-089,
§7). Double-click currently just shows a yellow "activated" border and a status-line placeholder.

---

## 5. The first composition & the two-sided tree (ISS-084 / 085 / 087)

The agent has a first real embodiment: a **two-voice cantus-firmus piece** that builds, plays, and
renders (`FIRST_COMPOSITION_PLAN.md`, all steps green; Inspector **test button 3**). Code under
`Services/Composing/`.

**The pipeline** (`CantusFirmusPieceComposer.Compose(cfAsset, baseSeed, idiom?, weights?)`; defaults
= `ModalRuleset`, all sliders max):

1. **`PhraseSpanExtractor`** — reads contiguous phrase-run leaves from a generator-backed CF via
   **note-level provenance** (`ZyNote.ProgenitorLink.SourceWordId` → recipe node id), *not* recipe node
   durations (those are a layout sketch, not a partition — ISS-083). The real test asset yields 12
   contiguous runs from 6 distinct phrases — a reprise structure `(0 1 2)(3 4 5)(3 4 5)(0 1 2)`, an
   AABA-ish shape richer than a flat list.
2. **`FormTreeBuilder`** — the **first real `Sheaf.Express()` run in the whole codebase**. Seats the
   phrase runs into a contiguous sheaf tree; inter-phrase rest gaps resolved by **leading-edge
   absorption** (each phrase absorbs its preceding breath so children abut and sum to the root).
3. **Per leaf:** slice the CF into that span, build a Case-1 topology (CF pinned below, free above),
   and run `new IdiotCaller(new CounterpointTechnician(idiom)).Generate(...)` with a per-leaf seed
   (`baseSeed*31 + i`).
4. **`FreeVoicePhrasePlanner`** — relocates phrase-partition authority to the *composed* side.
   `Plan(freeVoice, boundaries)` assigns notes to phrases **by onset position** (not surface
   inference). The only policy today is **`MirrorBoundaries`** (take the CF's spans) → **byte-identical
   output**. *This is the single seam where the free voice's spans will later diverge* (the Palestrina
   seamless join).
5. **`TwoSidedTreeBuilder`** — builds the structural tree (below).
6. **`PieceAssembler`** — splices both voices onto a two-surface-channel `Composition` (CF = channel 0,
   free = channel 1), splitting notes at barlines with tie flags, and returns a flat chronon playback
   list.

**The two-sided tree** (`TWO_SIDED_COUNTERPOINT_TREE.md`, BUILT). Two voices that cannot share a
division are **two lateral trees, mutually aware** — not one collapsed spine (the original defect).

- **Orientation (locked, user re-confirmed — do not invert):** the **root is at the BOTTOM** (most
  abstract), **leaves/surface at the TOP** (most concrete), derivation grows **upward**. "Above" =
  surface-ward.
- **One root = a pure junction** carrying no phrase/section content. (When the *classical tonality*
  idiom arrives, this same root will sprout a genuine central tree; for chant-CF counterpoint there is
  no central spine — that idea was explicitly retracted here.)
- **Two lateral branches on the Z-axis (depth), +Z toward the user.** The **given/dominant CF tree
  branches to the FRONT** (`BranchIndex = -1`); **composed voices BEHIND** (`BranchIndex = +1`); extra
  composed voices +2/+3, extra given strata -2/-3.
- **CF side = the chant's own generator tree**, imported whole from `MelodyAsset.Recipe.Suite`
  (Suite → Units → Phrases → Words) in emission order. **Inviolable, the source of truth** — read-only.
- **Composed side** now carries **its own Phrase level** (ISS-087 slice 1): one node per commissioned
  span, **generation provenance never surface analysis** (§2.1 forbids inferring form from surface),
  with pitch-named note leaves beneath. Today its phrases mirror the CF's runs; the division **belongs
  to the composed side and is free to diverge later**.

The tree is bridged into the 3D Navigator via `CompositionFormTreeRoot` — the first time a
Sheaf/DeepStructure form-tree (not a chant tree) rendered there.

**Two known viewer-side bugs** (do *not* touch `TwoSidedTreeBuilder` for these — the data is proven
contiguous): (2) free-voice leaves on the far plane get sub-pixel-culled and read as gaps — a clamp
fix is committed, **verify it visually**; (3) left-click opens the node menu instead of selecting
(menu should be right-click only). Both are in `Views/DeepStructureControl.xaml.cs`.

**Two load-bearing gotchas** (from `first-composition-built`): (a) **playback time base** — chronon-
timed voices must play via the *workspace* path (`PlayWorkspaceNotesAsync` → `FromZyNoteChronon`); the
composition path treats duration as PPQ ticks (÷480) and plays absurdly long notes. (b) **provenance**
is not a flat field — it lives on `ZyNote.ProgenitorLink`, with the surface word id at `.SourceWordId`.

User verdict on the first audition: *"sounds terrible but a good start."* The stated next frontier is
**not** better sound but **taste above the technician** (the caller's odd cadences/dissonances) and
progress on the workflow.

---

## 6. Current state — built / seam / orphan (as of `d1cec93`)

| Component | File(s) | State |
|---|---|---|
| Idiom seam | `IIdiomRuleset.cs` (+ DTOs) | **Built** (interface + value types) |
| Engine monolith | `ContrapuntalEngine.cs` (`Solve`) | **Built, live** — still called by the host & buttons 1–2 |
| Score/choose split | `CounterpointTechnician.cs`, `IdiotCaller.cs` | **Built, live** — proven byte-identical to the monolith |
| Modal idiom | `Idioms/ModalRuleset.cs`, `ModalRuleKeys.cs` | **Built** — only Stage-1 rule subset wired; **only concrete idiom** |
| Dissonance judge | `IDissonanceJudge.cs` (`SpeciesTableDissonanceJudge`, `DissonanceJudges`) | **Built** — one production judge |
| Blackboard host | `ContrapuntalAbstraction.cs`, `ContrapuntalCapabilities.cs` | **Built + tested, NOT wired to a live blackboard** |
| CF commissioner | `ICantusFirmusCommissioner.cs` | **Seam only** — test double `FixedCommissioner`; no production impl |
| Asset adapter | `CounterpointAssetAdapter.cs` | **Built** — metric CFs only (a-metric throws) |
| Topology types | `TextureTopology.cs` | **Built (shells)** — only OneToOne/two-voice exercised |
| Composition pipeline | `Services/Composing/*.cs` (6 files) | **Built, live** via Inspector button 3 |
| Two-sided tree | `TwoSidedTreeBuilder.cs`, `Models/CompositionFormTreeRoot.cs` | **Built, live**; 2 viewer bugs open |
| Free-voice partition | `FreeVoicePhrasePlanner.cs` | **Built** — only `MirrorBoundaries` policy (byte-identical) |
| Universal timeline | `Views/Controls/UniversalTimeline/*` | **Built, live** — 6-op grammar + pure redistribution math |
| Texture panel + palette | `Views/Controls/ContrapuntalStyleSelector/ContrapuntalTexturePanel*`, `OrganumTextureCatalog`, `OrganumFrameSvgParser` | **Built, live** |
| Texture parameter dialog | (double-click target) | **NOT built** — content specified; count controls blocked on ISS-089 |
| Harmonic analyzer (Turbulence) | `Services/Analysis/Harmony/*` (`HarmonicAnalysisService`, `DissonanceProfile`) | **Built** — isolated/quarantined; a *future* `IDissonanceJudge` source |
| 22-frame strip selector | `Views/Controls/ContrapuntalStyleSelector/ContrapuntalStyleSelectorControl*` | **Orphan/superseded** — compiles, no live host |
| Strip-interleave model | `Services/Generators/Counterpoint/Textures/TextureSelection.cs` | **Superseded** — compiles, `TextureStripResolveTests` still green |

**Test coverage** (`Tests/Zylafaun.Tests/`): `ContrapuntalEngineTests` (the 8-case Stage-1 gate:
begin/end perfect, consonant downbeats, no parallels, ambitus, contrary-motion preference, **soft-CSP
relaxation**, determinism, stepwise cadence); `CounterpointTechnicianTests` (scores/never-chooses,
caller-matches-engine, determinism); `DissonanceJudgeTests` (table content, plug-point moves scoring,
boundary rules, registry); `CounterpointAssetAdapterTests` (round-trip, engine never sees asset
types); `ContrapuntalAbstractionTests` (defer/supplied/commissioned paths, resource published);
`PhraseSpanExtractorTests`, `FormTreeBuilderTests`, `CantusFirmusPieceComposerTests` (7, self-skips if
the local melody store is absent — CI-safe), `FreeVoicePhrasePlannerTests`, `TimelineRedistribution​Tests`
(14), `TextureStripResolveTests` (the *superseded* model, still green). Two pre-existing suite failures
(`CorpusFitting_LiveEmittedPhraseSpans…`, a `SeedTreeAndLock` NRE) are **environmental, unrelated —
do not chase.**

> **Naming trap for a fresh reader:** `TextureInheritanceTests` / `TextureDensityTests` /
> `StructuralTimeline*Tests` are the **Gregorian ChantStudio** density/timeline subsystem — *not* the
> contrapuntal texture selector, despite the shared "Texture"/"Timeline" prefixes.

---

## 7. The open frontier & decide-first gates

**The live resume point is ISS-087** — give the free voice real larger temporal structure, building
upward from the mesoscale. Three queued steps, *ask the user which before starting any*:

1. **Phrase-level generative contracts** — structure governs generation. First target:
   *drive-to-the-cadence* (note values contract toward the phrase end; climax placement; join type).
2. **Divergent divisions** — the free voice's phrase spans deliberately depart from the CF's (the
   **Palestrina seamless join**: the next phrase launches before the CF's cadence lands). Slice 2 laid
   the seam (`FreeVoicePhrasePlanner`); this is a new policy replacing `MirrorBoundaries`, then
   generating the free voice *over* divergent spans.
3. **Levels above the phrase** — sections/pars, textural alternation (Byrd), affective tableaux
   (Lassus) — each added only when a real generative mechanism occupies it.

**Two hard decide-first gates** (do not build around an assumed answer):

- **⭐ ISS-089 — WHO BOUNDS n? (HIGH, DECIDE FIRST).** The texture units carry free-voice count
  multipliers (×n; independent n above / m below). Undecided: **where n's bound and fulfillment
  authority lives.** *Option A — generator contract:* the dialog clamps n to what the selected
  generator self-describes; one run produces the whole texture. *Option B — blackboard assembly:* n is
  free at the UI; the blackboard commissions one run per free voice and assembles the texture, keeping
  generators sealed and small. **This blocks the texture count controls, the parameter dialog, and any
  n>1 realization.** The user has said this is important **but not yet ready to decide** — raise it,
  don't pre-empt it.
- **ISS-082 Open Point #2 — placement semantics.** Nominally the "what do the 22 frames mean" question
  (superseded by the ten-SVG timeline), but the substantive part survives: how a **pure (exact)
  texture selection maps to ambitus + above/below placement**, which the per-unit **parameter dialog**
  needs. Still unbuilt.

**Also HIGH and user-led:** **ISS-086** — review the structural-name renamings (e.g. `Initium→Opening`,
`RespondCorpus→Body`, `Differentia→ConjunctiveClosure`). Do this *with* the user; renames ripple
through serialization (there is a legacy alias map in `CompositionMapper`) and every `GetDisplayName()`
call site including the tree's word labels. The queued "Style→Texture" rename across the window/menu
ties into this.

**Deferred wirings** (needed to make the agent *deployable*, not just runnable): the **live blackboard
invocation** of `ContrapuntalAbstraction`; the **production `ICantusFirmusCommissioner`** (ModalChant-
backed); the **a-metric CF** read path; **taste above the technician** (a caller with lookahead —
the user's named next musical frontier).

---

## 8. Invariants & guardrails (non-negotiable)

From `MANDATORY_READING_FOR_LLM.md`, `CONTRAPUNTAL_GENERATOR_DESIGN.md` §7, and the project rules:

- **Chronons only for all timing.** 1 whole note = **1,961,990,553,600 chronons**; no floating point
  in the time base. Ticks/480/PPQ are **MIDI-export only** and must never enter the engine. (This is
  the root of the first-composition playback bug.)
- **No hardcoded music theory.** Idiom logic lives in swappable `IIdiomRuleset` / `IDissonanceJudge`;
  constraints are read from the blackboard/parameters. Every rule is a graded weight, never a hard
  boolean.
- **Rules stay in the idiom, not the blackboard.** The inter-tree obligation layer is idiom-supplied
  and authored once; the blackboard is only the negotiation venue (§2.3). Do not let "the blackboard
  handles it" absorb the obligation layer.
- **Generators do not write the surface directly.** Output flows through the blackboard as resources.
- **The engine stays pure** — no UI, no blackboard references — so it is unit-testable in isolation.
- **The given is a filler, never a driver.** The CF asset animates a declared slot; the system never
  infers idiom or form from it. No machine inference of latent structure from surface material.
- **Sealed-generator boundary.** The blackboard commissions/judges *whole assets* and never reaches
  into a generator's interior; dependency is Blackboard → generator only. Rejections carry a variation
  handle (new seed or constraint delta).
- **Span parameters are named `length`.** Deep structure is a DAG with variable depth and lateral
  `BranchIndex`.
- **UI wires structure only** — no assumed business logic until explicitly directed. Diagnostics go to
  the Inspector log (`TraceLogger.LogInspectorEvent`), never a MessageBox. Dialogs are DialogLite;
  sliders are `ZySlider`.

*One known documentation tension to be aware of:* `BLACKBOARD_SYSTEM.md` describes **synchronous/direct
`Construct()` execution**, while `MANDATORY_READING` describes **enqueue-goals-and-let-the-scheduler**.
Treat neither as gospel over the other; the live `Models/Abstraction.cs` is ground truth when it
matters.

---

## 9. The aesthetic frame — what large-scale counterpoint should become

`large_scale_phenomena_palestrina_byrd_lassus.md` catalogues the organizing phenomena **above the
motif** in the three canonical Renaissance polyphonists. This is domain knowledge for the **Form**
layer (it lives in the form, not the note-picker), and it names the standing cases the architecture
must eventually serve:

- **Palestrina** — the **point of imitation** as the fundamental constructional cell (a self-
  liquidating polyphonic wave, the mesoscale directly above the motif); **overlapping cadential
  evasion** (the *seamless join* — as one point cadences, another voice launches the next → the
  "endless surface"; full cadences reserved for structural termini); text-driven sectional form; a
  modal final/cofinal/cadence-degree regime; the rhythmic **"drive to the cadence."**
- **Byrd** — the point of imitation **articulated, not dissolved** (the join marked, a positive
  structural resource); **textural alternation** (imitation ↔ block homophony as a primary structural
  rhythm); the verse anthem; modular liturgical construction; variation/ground-bass macro-forms.
- **Lassus** — **anti-architectural**: rhetoric and word-expression subordinate form at every scale;
  the **affective tableau, not the point, as the true mesoscale** (a chain of tableaux, each as long
  as its textual image requires); chromaticism as a large-scale affective regime; the modal cycle as
  supra-work architecture.

The **seamless join** is the explicit reason the two-sided tree keeps the composed and CF divisions
separate (§5). *Caution the source itself insists on:* the "arch," "drive to the cadence," and dynamic
schemes are descriptive overlays; the point of imitation and the modal-cadence regime are secure
practice. Carry hypotheses as hypotheses.

---

## 10. Source manifest — authoritative files & supersession map

**Design docs** (`Design, etc/`), ranked by centrality to the counterpoint agent:

| Rank | File | Role | Status |
|---|---|---|---|
| 1 | `TWO_SIDED_COUNTERPOINT_TREE.md` | The counterpoint structural shape **and** the "style-agent" reframing | **Current, BUILT** (orientation corrected 2026-07-02) |
| 2 | `IDIOM_FORM_SURFACE_MODEL.md` | The parent ontology (lateral trees, two-layer cross-influence) | **Current, design-of-record** (design only, no code) |
| 3 | `CONTRAPUNTAL_GENERATOR_DESIGN.md` | The engine design & staged build brief (Stages 0–3 built) | **Current** (re-seated on the ontology; Stage 4 open) |
| 4 | `FIRST_COMPOSITION_PLAN.md` | The first two-voice piece — plan + build record | **Built**; its single-tree shape superseded by the two-sided tree |
| 5 | `large_scale_phenomena_palestrina_byrd_lassus.md` | Musicological frame for large-scale counterpoint | **Current** (analytic reference) |
| 6 | `AESTHETIC_REGIONS_MODEL.md` | Aesthetic-goal/affect layer + negotiation machinery | **Ontology superseded**; its negotiation machinery is reseated as layer-2 |
| 7 | `COMPOSITION_REGIONS.md` | Original "Region" sketch (GTTM-grounded) | **Largely dead**; only the external-content Join-node survives |

**Supersession map.** `IDIOM_FORM_SURFACE_MODEL` supersedes the *ontology* of both Region docs
(COMPOSITION_REGIONS outright; AESTHETIC_REGIONS after its machinery is carried, which it is).
`AESTHETIC_REGIONS_MODEL` superseded COMPOSITION_REGIONS's structural framing. `TWO_SIDED_COUNTERPOINT_TREE`
supersedes the flat single form-tree **as the structure** (`FormTreeBuilder` is retained only as an
internal phrase partition). **Explicitly dead:** GTTM as a universal deep grammar; Regions as top-level
blocks; structural junction/elision/segue nodes; a single privileged growth direction; machine
inference of idiom/form from surface; the affect-first hard gate; the single-tree/shared-division shape
for two independent voices. **Superseded code:** the 22-frame `ContrapuntalStyleSelectorControl` and the
`TextureSelection`/`TextureStrip` strip-interleave model (both compile; retire in a cleanup pass).

**Code.** Engine: `Services/Generators/Counterpoint/` (+ `Idioms/`, `Textures/`). Composition:
`Services/Composing/`. UI: `Views/ContrapuntalStylesWindow.*`, `Views/Controls/UniversalTimeline/`,
`Views/Controls/ContrapuntalStyleSelector/`. Analyzer: `Services/Analysis/Harmony/`. Blackboard
substrate: `Models/Abstraction.cs`. Pitch identity/idiom axis: `Models/Pitch/Idiom.cs`. Chronon
constants: `Views/ChrononTime.cs`.

**Issues** (`ISSUES.md`): ISS-082 (engine, Stages 0–3), ISS-084 (first composition, done), ISS-085
(two-sided tree + viewer bugs), ISS-086 (naming, HIGH, user-led), ISS-087 (larger temporal structures,
**resume point**), ISS-088 (texture selector), ISS-089 (who-bounds-n, **decide-first**), ISS-090
(harmonic analyzer / dissonance judge). Also ISS-083 (recipe-duration reconciliation, background).

**Supporting docs to reference (not core):** `MANDATORY_READING_FOR_LLM.md` (invariants — mandatory
baseline), `md files/BLACKBOARD_SYSTEM.md` (the substrate — note the direct-execution tension),
`md files/GENERATOR_ARCHITECTURE.md` (the older surface-write generator contract Stage-4 UI plugs into).
**Not part of this thread** (checked and excluded): `md files/CHAT_HANDOFF_CURRENT.md` is a chant-side
task (Modal Chant "Form section change"), unrelated to counterpoint.

**Cross-session memory** (`%USERPROFILE%\.claude\projects\e--ZylaphonX-Zylafaun\memory\`):
`contrapuntal-generator-contract`, `contrapuntal-texture-selector`, `blackboard-asset-generator-separation`,
`first-composition-built`, `tree-orientation-and-lateral-branch-defect`, `harmonic-analyzer-port`,
`recurring-melodic-shapes-endgoal`, `chant-grammar-and-validation-landscape`.

---

## 11. Glossary

- **Idiom** — the grammar of legal sound (admitted events + preference rules). Modal is the only one
  built. Swappable `IIdiomRuleset`.
- **Form** — the typed constituent structure (topology + slots + inter-slot obligations) selected
  within an idiom.
- **Surface** — the concrete realized notes.
- **Lateral tree** — one independently-evolving voice. Two voices that don't share a time division are
  two lateral trees.
- **Consistent co-division** — voices sharing one time division (1:1 counterpoint); the cheap case, no
  negotiation.
- **Inter-tree obligation** — an idiom-supplied rule constraining how two voice-trees co-evolve
  (parallels, consonance, cadence). *Lives in the idiom, never the blackboard.*
- **Cantus firmus (CF) / given voice** — the pinned, read-only voice; always consumed as a
  self-describing **asset**; a filler, never a driver.
- **Blackboard** — the coordination venue that holds constraints/resources, arbitrates by precedence,
  commissions whole assets, and negotiates cross-influence (layer 2 only).
- **Style agent** — a configured, named, parameterized counterpoint unit the blackboard picks from a
  library and deploys over a span.
- **Technician / caller** — the scoring meter (no taste) and the choosing client (all the taste).
- **Dissonance judge** — the swappable module deciding which intervals are dissonant, and when.
- **Chronon** — the integer time unit; 1 whole note = 1,961,990,553,600. Ticks are MIDI-export only.
- **Texture** — a voice configuration (part count, CF placement, accompaniment independence);
  orthogonal to idiom.

---

## 12. What we want from Fable V — orientation only

This package is a **cold-start orientation, not a work order.** Its job is to bring Fable V fully up to
speed on the counterpoint agent — the vision, the ontology, the architecture as built, the current
state, and the open questions — so it can then be **directed live, in conversation.** There is no
single predefined task to execute from this document alone.

For reference, the live frontier the user is most likely to point at (see §7): the resume point
**ISS-087** (phrase-level generative contracts → the Palestrina seamless join → levels above the
phrase); **taste above the technician** (a caller with lookahead to replace the idiot caller — the
user's named musical frontier); and, when the user judges the moment right, the decide-first question
**ISS-089** (who bounds the free-voice count) and the deferred **live blackboard deployment** +
production CF commissioner. Which of these, and in what order, is the user's call — made live, not
read off this page.

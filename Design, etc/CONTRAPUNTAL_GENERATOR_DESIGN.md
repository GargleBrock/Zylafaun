# Contrapuntal Styles Generator — Design & Implementation Brief

**Status:** ✅ APPROVED FOR IMPLEMENTATION — Stages 0–3 built & green (ISS-082). All gating
decisions (§1–§3, §6A, §6B) are locked. This file is the durable record *and* the handoff brief
for the implementer.
**Started:** 2026-06-30 · **Approved for build:** 2026-06-30
**Revised:** 2026-07-01 — *re-seated on the Idiom / Form / Surface model.* This brief was
authored before `IDIOM_FORM_SURFACE_MODEL.md` (the settled top-level ontology). It is now the
**first concrete instance** of that model (its open point #9 — inter-tree obligations — names the
counterpoint work as the natural probe). The vocabulary below is aligned to that model: **voices
are lateral trees**; **motion/parallel/cadence-alignment rules are inter-tree obligations**;
**CF-placement is a slot in an externally-configured form**; **the given voice is a span-attached
resource**. See §0.1 for the term map and §2 for the layer alignment. Where this brief and the
model ever disagree, **the model governs the ontology and this brief governs the built code** —
and §9 records exactly what is built.
**Scope:** The next asset generator — selecting and configuring contrapuntal styles.
**API shapes below are *design sketches*** to fix intent; exact signatures are settled when
each stage is actually built. **Build Stage 0 first and gate it green before any later stage.**

---

## 0. One-paragraph summary

Counterpoint is two or more **lateral trees** (`IDIOM_FORM_SURFACE_MODEL.md` §3.5) — one per
independently-evolving voice — whose legal co-evolution is fixed by **inter-tree obligations**
supplied by the **idiom** (§3.5.2 layer 1), and whose satisfaction is **negotiated** at generation
time. In this first cut the negotiation is trivial (one given tree, one free tree, greedy
left-to-right), but the split is already the model's split: a **technique layer that scores** and
a **caller layer that chooses** (§2.1). The scoring runs on a **pure, deterministic,
unit-testable engine** (a weighted constraint solver driven by a swappable idiom ruleset),
**hosted as a knowledge source on the blackboard**. The blackboard is the **venue** where
cross-influence is negotiated (validates dependencies, holds constraints/resources, arbitrates by
precedence, splices results into composition data); the idiom is the **source** of the obligations
being negotiated; the engine selects the notes. The given voice is **always an asset** — a
span-attached resource, a given (§4.5.2 of the model), never a driver of idiom or form.
Everything is parameterized; no musical theory is hardcoded. We build the smallest real case
first (one given tree + one free tree, modal idiom, note-against-note) and grow outward along
orthogonal axes.

### 0.1 Term map — this brief ⇄ the Idiom / Form / Surface model

The concepts are the same; only the names were local to counterpoint. Read the brief with this map.

| This brief (counterpoint-local) | `IDIOM_FORM_SURFACE_MODEL.md` |
|---|---|
| Idiom ruleset (`IIdiomRuleset`) | **Idiom** — admitted events + governing preference rules (§1.1); the swappable NRules-like module (§2) |
| A voice (given or free) | a **lateral tree** — one independently-evolving strand (§3.5.1) |
| Two voices in counterpoint | two **mutually-aware lateral trees** — the case where multi-tree stops being hypothetical (§3.5.1) |
| Motion / parallel-5th & 8ve / cadence-alignment / no-crossing rules | **inter-tree obligations** — static, idiom-supplied (§3.5.2 layer 1); §1.2 inter-slot obligations *promoted to inter-tree* |
| The technician scores; the caller chooses; the blackboard arbitrates | **blackboard negotiation** — dynamic cross-influence resolution (§3.5.2 layer 2) |
| CF-placement (soprano/tenor/bass) in the 22-frame selector | a **slot** in an **externally-configured form**; placement fixes which slot the given line occupies (§1.2, §1.3) |
| The given cantus-firmus asset | a **span-attached resource** — a *given*, distinct in identity from the surface it seeds (§4.5.2), a *filler, never a driver* (§0) |
| Hardness slider (per rule) | **fixity / fuzziness-as-tolerance** — a graded weight, not a hard boolean; the negotiating room *is* the fuzziness (§5) |
| Note-against-note (consistent 1:1 division) | the model's **consistent co-division** limiting case — the two trees share one division; the cheap, no-negotiation case (§3.5.1). Florid species is where divisions drift and true inter-tree negotiation begins. |

**One load-bearing consequence** (do not lose it in code): *"the blackboard handles
cross-influence"* is true **only of the resolution layer**. The **rules** of counterpoint
(consonance, parallels, cadence approach) are **inter-tree obligations that live in the idiom
ruleset**, authored once, and must **not** migrate into the blackboard. The blackboard is where
they are negotiated, not where they are defined (model §3.5.2, and §2 below).

---

## A. Implementation handoff brief (READ FIRST)

**For the implementing agent (Claude Code). Do these in order.**

### A.0 Mandatory pre-work (non-negotiable, this repo's rules)
- Read `/MANDATORY_READING_FOR_LLM.md` in full, then post the exact line:
  `I have read and understood MANDATORY_READING_FOR_LLM.md v1.3`.
- Planning rule: present a plan and get approval before generating code for each stage. A
  prompt ending in `?` means *answer only, no code*.
- Build/run protocol: if the app is running, `taskkill /F /IM Zylafaun.exe` first. After a
  successful stopping point, build; retry a failing build up to 3 times, then halt and report.
- **Chronons only** for all timing. `480`/PPQ/ticks are MIDI-export only and must never enter
  the engine. 1 whole note = `1,961,990,553,600` chronons.

### A.1 Verified repo map (entry points — confirmed to exist)
- **Generator contract:** `Services/ICompositionGenerator.cs`
  (`GenerateAsync`, `GenerationContext.Parameters`, `GenerationResult`).
- **Reference generator (copy the shape):** `Services/Generators/SimpleMelodyGenerator.cs`.
- **View-update orchestration (generators never touch UI):** `Services/GenerationCoordinator.cs`.
- **Blackboard + base `Abstraction` + `InMemoryBlackboard`:** `Models/Abstraction.cs`;
  overview `md files/BLACKBOARD_SYSTEM.md`. (`PublishResource`/`QueryResources`/
  `MarkCompleted`/`PublishConstraint`; `BuildResult.Ok/Defer/Fail`.) **This is the negotiation
  venue** (model §3.5.2 layer 2) — the lateral trees interact only through it.
- **Idiom enum + pitch identity:** `Models/Pitch/Idiom.cs` (`Syntax`, `Idiom` = PCS + origin +
  system kind). **`Syntax` is the idiom axis** of the model (§1.1).
- **Chronon constants/helpers:** `Views/ChrononTime.cs` (`CHRONONS_PER_WHOLE_NOTE`,
  `CHRONONS_PER_HALF_NOTE`, `CHRONONS_PER_QUARTER_NOTE`, `GetNoteLength(...)`).
- **Note/event + voice bar:** `Models/ZyNote.cs`, `Models/ZyRest.cs`; `ChannelBar_Voice`
  (`StartTime`/`MetricChronons` in chronons; see SimpleMelodyGenerator for the write pattern).
- **Given-voice asset (a span-attached resource; decision #2):** `MelodyAsset` in
  `Models/Resources/Melodies`, managed by the singleton `Services/MelodyAssetManager.cs`
  (JSON-persisted; `ResourceNameId`, `BarKind`, `EventCount`, `TotalChronons`). Browser:
  `Views/AssetExplorer.xaml.cs`. **The engine's input is read from a `MelodyAsset`** — the
  *given* the free voice is grown around (model §4.5.2).
- **Existing UI shell (already present, inert):** `Views/ContrapuntalStylesWindow.xaml(.cs)`;
  selector `Views/Controls/ContrapuntalStyleSelector/ContrapuntalStyleSelectorControl.xaml(.cs)`
  (22 frames); opened via `Views/MainWindow.xaml.cs` → `OpenContrapuntalStyles_Click`.
- **Tests:** `Tests/Zylafaun.Tests/Zylafaun.Tests.csproj`; pattern reference
  `Tests/Zylafaun.Tests/ChantMelodyGeneratorTests.cs`.

### A.2 Build & test commands
- Build (VS Code task `build`): `dotnet build Zylafaun.csproj /property:GenerateFullPaths=true`.
- Tests: `dotnet test Tests/Zylafaun.Tests/Zylafaun.Tests.csproj`.

### A.3 Suggested new-code locations (implementer confirms in the Stage-0 plan)
- Pure engine + interfaces under `Services/Generators/Counterpoint/` — **no UI, no blackboard
  references** in the engine itself. Ruleset (idiom) implementations in a `.../Counterpoint/Idioms/`
  subfolder. The blackboard host (`Abstraction`/`ICompositionGenerator` wrapper) lives
  alongside but is a thin shell that calls the engine.

### A.4 Stage 0 — the only thing to build now
Deliver the empty seams (no musical logic): `IIdiomRuleset`, `TextureTopology`,
`ContrapuntalEngine` shells; the engine returns the given voice unchanged. Add one unit test
("engine echoes the given voice"). **Gate: solution builds; that test passes.** Then stop and
report for approval of Stage 1. Do not implement rules, asset I/O, the blackboard host, or any
UI wiring in Stage 0.

---

## 1. The model (confirmed)

These are **orthogonal axes**, not one flat list of "styles." Keeping them orthogonal is
what prevents a combinatorial explosion of hardcoded styles. They sit under the model's
top-level axes: Axis 1 here **is** the model's **Idiom** axis; Axis 2 configures the **lateral-tree
set and its inter-tree obligations**; Axis 3 is a per-tree elaboration parameter.

### Axis 1 — Idiom (the grammar of legal sound)
A pluggable **ruleset**, not a branch of `if`s — the model's **Idiom** (§1.1): the admitted
event-set plus the preference rules governing selection and order. It defines what is consonant,
what motion is forbidden, how dissonance is prepared/resolved, and how cadences close. **The
motion/relational rules here are exactly the model's inter-tree obligations** (§3.5.2 layer 1):
the constraints one voice-tree places on another.
- **Modal** — Fux-style consonance set + motion bans (no parallel 5ths/8ves; dissonance
  only as passing/neighbor/suspension), modal cadence shapes, ambitus per mode.
- **Tonal** — functional harmony governs the vertical; dissonance is chord-relative;
  tendency-tone resolution. (Use "tonal" strictly — harmonic-functional CPP — per project note.)
- **Twelve-tone** — the row governs; "consonance" is irrelevant; constraints become
  row-order, no octave doubling, aggregate/hexachordal logic.
- **Others (future slots):** Organum, free-atonal / pitch-class-set, quartal,
  micropolyphony, minimalist phasing.

Maps onto the existing `Syntax` enum in `Models/Pitch/Idiom.cs`
(`ModalCounterpoint`, `BaroqueTonality`, `Tonality`, `ToneRow`, `Organum`, …).

### Axis 2 — Texture topology (the lateral-tree set and its inter-tree edges)
The two cases from the brief generalize to a **voice-constraint graph**: nodes are voices
(**lateral trees**), edges are **inter-tree obligations**.
- **Case 1 (asymmetric):** one or more voices are *given* (pinned/read-only — a given tree
  seeded by a resource); free voices are solved *against* them. Directional edges. Multiple free
  voices are solved in a priority order and may also constrain one another.
- **Case 2 (symmetric):** every voice constrains every other; no voice privileged.
  Undirected, fully-connected edges; solved jointly — the fullest inter-tree negotiation.

Both are the **same object** with different configuration: Case 1 = some nodes pinned +
directional edges; Case 2 = no nodes pinned + symmetric edges. **One engine, two configs.**

> **Model note (consistent division).** Note-against-note (1:1) is the model's *consistent
> co-division* limiting case: the two trees share one temporal division, so at 1:1 there is no
> genuine inter-tree negotiation to run — the free tree just chooses its pitch per shared onset.
> **Florid species (Axis 3) is where the divisions drift apart** and the two voices become
> genuinely independent lateral trees requiring negotiation (model §3.5.1). The first cut lives
> in the cheap case on purpose.

### Axis 3 — Elaboration / species (rhythmic density against the reference)
Note-against-note → florid (the Fux species ladder). Independent of idiom and topology.
This is the likely meaning of the existing 22-frame organum→florid selector continuum. In model
terms: this axis moves the free tree from **consistent co-division** (1:1) toward **inconsistent
co-evolution** (florid) — i.e. it is the dial that turns a within-shared-division realization into
a genuinely independent lateral tree.

### Role layer (per voice, not an axis)
"Free voices may be accompaniment or equal melodic importance" is a **per-voice weight**:
each voice node carries `given|free`, a melodic-salience weight (subordinate ↔ co-equal),
register/ambitus, and its species level.

---

## 2. Where the work lives (confirmed): algorithmic engine, blackboard-coordinated

Not either/or. This is the model's **two-layer cross-influence split** (§3.5.2), made concrete:

- **The idiom is the SOURCE of the inter-tree obligations** (layer 1, static). The rules of
  counterpoint live in the swappable `IIdiomRuleset` — authored once per idiom, never in the
  blackboard. This is the hard boundary the model insists on: *do not let "the blackboard handles
  it" absorb the obligation layer, or the counterpoint rules lose their home.*
- **The blackboard is the VENUE where they are negotiated** (layer 2, dynamic). `IBlackboard`
  (`Models/Abstraction.cs`) holds constraints (mode, meter, the given voice) and resources;
  validates dependencies (`Defer` if the given-voice asset or Foundation is missing); arbitrates
  conflicts by precedence; marks completion; splices results into composition data; provides the
  audit trail / replay. The lateral trees interact **only** through it (sealed-boundary discipline,
  one level up — model §3.5.2).
- **The engine** (new, pure): the constraint solver + idiom ruleset. This *is* the algorithm.
  It runs inside an abstraction's `BuildInternal()`, publishes its result as a resource, and
  lets the blackboard integrate it. It has **no blackboard references** of its own.

```mermaid
graph LR
    BB[Blackboard<br/>negotiation venue: constraints + resources + precedence] -->|given voice asset, mode,<br/>per-rule hardness| ENG[Counterpoint engine<br/>weighted CSP + IIdiomRuleset<br/>=source of inter-tree obligations]
    ENG -->|publishes candidate<br/>free-voice notes as resource| BB
    BB -->|arbitrate + splice| COMP[Composition data → surface notes in chronons]
```

Rejected alternatives and why:
- **Bare algorithm writing the surface directly** — violates "generators do NOT write
  surface channels directly"; loses dependency deferral, precedence arbitration, the
  sheaf/goal-stack record, and the bidirectional pattern-extraction hook.
- **Blackboard does note-selection** — the coordinator has no note-picking intelligence and
  must not grow any; every new idiom would bloat it. Idiom rulesets must stay swappable.
- **Rules living in the blackboard** — forbidden by model §3.5.2: the obligation layer belongs
  to the idiom. The blackboard negotiates; it does not define.

### 2.1 Technique vs. taste — the score/choose split (built; ISS-082)

The engine's inner loop is **split into two named layers**, and this split *is* the model's
"scores vs. resolves" distinction pushed all the way down to a single note:

- **`CounterpointTechnician` (scores, never chooses).** A single-note technique evaluator over a
  fixed idiom. Hand it one context + one candidate note; it returns a `TechnicalVerdict` — the
  weighted penalty and exactly which inter-tree obligations that note strains, and by how much.
  It has **no aesthetics**: the score is a **meter, not a judge**. A high penalty means
  "technically strained under *this* idiom and *these* tunings," never "musically wrong."
- **`IdiotCaller` (chooses, tasteless).** The most mindless possible client of the technician: it
  proposes every ambitus pitch, submits each, and keeps the lowest-penalty one. **The only
  aesthetic decision in the whole thing — "cleanest wins" — lives HERE, in the caller, not in the
  technician.** Swap this caller for one with taste (or the composer, or a future taste model) and
  the same technician serves a very different musician. This is the model's principle that
  *choosing surface is an aesthetic act above the rule layer*, realized in code.

`ContrapuntalEngine.Solve` is the original monolithic solver and still exists (it walks
identically — greedy, left-to-right, seeded tie-break); the technician/caller pair is the same
walk cleanly separated so the scoring meter can be used on its own. Both are pure.

---

## 3. Decisions locked in this conversation

1. **First cut = the recommendation:** Modal idiom, Case 1 topology, 1:1 species, one given
   + one free voice (the classic cantus-firmus problem — two lateral trees at consistent
   co-division).
2. **The given voice is always an asset** — i.e. a **span-attached resource / given** (model
   §4.5.2). Even material generated independently of the user is created as an asset and consumed
   as an asset. The engine's input comes from an asset. The asset is a *filler seated in a slot*,
   never a driver of idiom or form (model §0 guard).
3. **The 22-frame selector is an experimental texture selector** that also carries
   cantus-firmus / melody **placements** (soprano, tenor, bass, …) — i.e. which **slot** the given
   line occupies and where the free voice(s) sit relative to it. Placement = the externally-
   configured form's slot assignment (model §1.2–§1.3).
4. **Always start small, test, then progress.**
5. **Each rule's hardness is set by a slider.** A hardness value becomes a **weighted
   constraint**: high penalty ≈ hard rule, low penalty ≈ relaxed. This is the model's
   **fixity / fuzziness-as-tolerance** (§5): the slider is the negotiating room. Same engine,
   soft-CSP behavior. This realizes the "playground, not enforcer" philosophy.

---

## 4. Component sketch (design intent, not committed signatures)

### 4.1 The idiom ruleset (Axis 1, swappable — source of inter-tree obligations)
```
interface IIdiomRuleset
    IdiomId / Name
    // score one candidate free-voice placement in context; returns the total
    // weighted penalty + the per-rule (inter-tree obligation) strains that made it up.
    RuleAssessment Score(in CandidateContext context, RuleWeights weights)
    // cadence shapes available for closing a span
    IReadOnlyList<CadenceShape> Cadences(ModeContext mode)
    // ambitus / register defaults per voice role
    Ambitus AmbitusFor(VoiceKind voiceRole, ModeContext mode)
```
> **Built note (desync fixed 2026-07-01).** The shipped seam is a single `Score(context,
> weights) → RuleAssessment` call (the idiom sums all vertical / relational / melodic / cadence
> obligations internally and returns the total + `RuleViolation` list), **not** the finer-grained
> `Classify` / `JudgeMelodicStep` / `JudgeMotion` / `JudgeDissonance` sketch this section
> originally listed. Those verbs were a design sketch; the one-call scoring surface is what exists.
> `CandidateContext` carries `CfPitch`, `CandidatePitch`, the previous pair, `FreeIsUpper`, and the
> `IsFirst`/`IsLast`/`IsPenultimate` boundary flags. Each assessment is a **graded penalty**
> (0 = free, large = effectively forbidden) so the slider hardness scales it; nothing returns a
> hard boolean.

### 4.2 The voice-constraint graph (Axis 2 — lateral trees + inter-tree edges)
```
record LateralTreeNode(          // config record for one lateral tree (§3.5.1)
    int ChannelIndex,
    VoiceKind Kind,          // Given (pinned) | Free
    double MelodicSalience,  // subordinate ↔ co-equal
    Ambitus Range,
    SpeciesLevel Species)    // Axis 3

record InterTreeObligation(int FromVoice, int ToVoice, bool Directional)  // §3.5.2 layer 1

record TextureTopology(IReadOnlyList<LateralTreeNode> Voices, IReadOnlyList<InterTreeObligation> Edges)
// Case 1: ≥1 Given node + directional edges.  Case 2: all Free + symmetric edges.
```

### 4.3 The engine (pure) + the score/choose split (§2.1)
```
class ContrapuntalEngine
    GenerationOutcome Solve(
        GivenVoice given,             // notes read from the asset (a span-attached resource), in chronons
        TextureTopology topology,
        IIdiomRuleset idiom,
        RuleWeights hardness,         // per-rule slider values (fixity / fuzziness)
        ModeContext mode,
        long seed)                    // deterministic
    // returns free-voice notes (chronons) + a per-rule violation report

// The same walk, split into the model's score-vs-choose layers (§2.1, ISS-082):
class CounterpointTechnician              // SCORES one note; never chooses (the meter)
    TechnicalVerdict Assess(in CandidateContext ctx, RuleWeights weights)
class IdiotCaller                         // CHOOSES: proposes every ambitus pitch, keeps cleanest
    GenerationOutcome Generate(GivenVoice given, TextureTopology topology,
                               RuleWeights weights, ModeContext mode, long seed)
```
Properties: deterministic given a seed; no blackboard / no UI / no chronon-vs-tick
confusion (chronons only; ticks are MIDI-export-only); fully unit-testable in isolation. The
engine's pure note currency is `VoiceEvent(StartChronons, LengthChronons, Pitch)`, deliberately
decoupled from `ZyNote` / the node pool; mapping to/from `MelodyAsset` is the adapter's job (§4.4).

### 4.4 The blackboard host (thin — the negotiation venue)
A `ContrapuntalAbstraction : Abstraction`:
`ValidateDependencies` → given-voice asset supplied **or** commissionable, else `Defer`;
`BuildInternal` → resolve the CF (supplied wins, else commissioned by the board-side
`ICantusFirmusCommissioner`), read it via `CounterpointAssetAdapter`, resolve the `ModeContext`,
run the engine, wrap the free voice into a `MelodyAsset`, and `PublishResource` a
`CounterpointVoicePayload` (free asset + violations + the CF used), then `MarkCompleted`. The
hardness sliders flow in as constraints / `GenerationContext.Parameters`. The host holds **no
reference to any other generator** — auto-CF creation goes through the commissioner (the board's
role), preserving the sealed-generator boundary (see
[[contrapuntal-generator-contract]], [[blackboard-asset-generator-separation]]).

---

## 5. Staged build plan (each stage is a separate approval + build + test gate)

> Per decision #4, every stage ends green before the next begins. Builds use the existing
> `dotnet build Zylafaun.csproj` task. Chronons only.

**Stage 0 — Skeleton & seams (no musical logic).** ✅ built
- Create the engine project area + `IIdiomRuleset`, `TextureTopology`, `ContrapuntalEngine`
  shells returning empty/echo output. Add a unit-test project hook.
- Gate: builds; a trivial test (engine returns the given voice untouched) passes.

**Stage 1 — Modal ruleset, 1:1, one given + one free voice (the first real case).** ✅ built
- Implement `ModalRuleset`: consonance classification, parallel-5th/8ve ban (inter-tree
  obligations), contrary-motion preference, ambitus, one modal cadence shape — all graded by
  `RuleWeights`.
- Engine solves a single free voice note-against-note above/below a given cantus firmus.
- Gate: the cantus-firmus test cases in §6 pass; builds.

**Stage 2 — Asset I/O (the given as a span-attached resource).** ✅ built
- Read the given voice from an **asset** (decision #2); write the generated result back as an
  asset / into the blackboard pathway (no direct surface writes).
- Gate: round-trip test — load CF asset, generate, produce output asset; builds.

**Stage 3 — Blackboard host (the negotiation venue).** ✅ built
- Wrap the engine in the abstraction/knowledge-source; dependency-defer when the asset or
  Foundation is missing; publish result + mark completion.
- Gate: host test (defer path + success path); builds.

**Stage 4 — UI wiring (structure only).** ▶ NEXT (blocked on Open Point #2)
- Wire the existing `ContrapuntalStylesWindow` selector: idiom choice, CF placement
  (soprano/tenor/bass — the form's slot assignment), and per-rule **hardness sliders** →
  `GenerationContext.Parameters`.
- **No business logic beyond passing parameters** (house rule: wire UI structure only).
- Gate: selecting a placement + moving sliders changes generated output deterministically.

**Stage 5 — Grow along the axes (separately, each its own gate).**
- Species ladder (Axis 3): 2:1, 4:1, syncopated/suspension, florid. **This is where the two
  voices stop sharing a division and become genuinely independent lateral trees** (model §3.5.1)
  — the first point real inter-tree negotiation is needed.
- More free voices (still Case 1) with priority ordering + per-voice salience.
- Case 2 (symmetric joint CSP with backtracking) — heaviest; explicitly last. This is the full
  blackboard-negotiation case (model §3.5.2 layer 2) between many co-equal lateral trees.
- Additional idioms (Tonal, then Twelve-tone) as new `IIdiomRuleset` implementations.

---

## 6. First-cut test cases (Stage 1, modal, 1:1, two voices)

Deterministic (fixed seed). Given a diatonic cantus firmus, the generated free voice must:

1. **Begin and end on a perfect consonance** (unison/5th/8ve) relative to the CF.
2. **Use only consonances on every 1:1 downbeat** when all hardness sliders are maxed.
3. **Contain no parallel perfect 5ths or octaves** between CF and free voice at max hardness.
4. **Stay within the configured ambitus** for the chosen placement (soprano/tenor/bass).
5. **Prefer contrary/oblique motion** (measurable: parallel-motion count below a threshold).
6. **Relax measurably when a slider is lowered** — e.g. dropping the parallel-5th hardness to
   0 permits parallels that case 3 forbade (proves soft-CSP / fuzziness-as-tolerance, not
   hardcoded rules).
7. **Determinism:** same (CF, settings, seed) ⇒ identical output across runs.
8. **Cadence:** the final two notes match a legal modal cadence shape for the mode.

A per-rule **violation report** accompanies each result so tests assert on counts, and the UI
can later surface "why." Each violation names the inter-tree obligation strained.

---

## 6A. Modal rule catalogue (Open Point #3 — resolved: expose **all**)

Decision #3 is "as many as possible." The full catalogue below is the slider set. Each rule
is a **graded weight** (0 = free … high = effectively hard), never a hard boolean, so the
slider scales the penalty. Rules marked **[>2]** only bite with three or more voices; they
stay in the catalogue but are inert (weight ignored) for the two-voice first cut. The engine
silently zeroes any rule that cannot apply to the current topology/species. Groups C and D below
are the **inter-tree obligations** proper (they constrain how two trees co-evolve); A, B, and E
mix vertical/melodic obligations with per-tree melodic legality.

**A. Vertical (harmonic) rules**
1. Consonance on strong beats (downbeats must be consonant).
2. Perfect-consonance treatment (limit consecutive perfects).
3. No parallel perfect fifths.
4. No parallel perfect octaves / unisons.
5. No direct/hidden fifths (perfect reached by similar motion, esp. outer voices).
6. No direct/hidden octaves (perfect reached by similar motion).
7. No voice crossing.
8. No voice overlap (a voice moving past where the other just was).
9. Spacing limit between adjacent voices. **[>2 mostly]**
10. Interior-unison avoidance (unison only at start/end).
11. Harmonic tritone avoidance (diminished 5th / augmented 4th between voices).
12. Doubling rules (avoid doubling leading tone / sensitive degrees). **[>2]**

**B. Horizontal (melodic) rules, per voice**
13. Stepwise-motion preference (penalize leaps).
14. Maximum leap size.
15. No augmented/diminished melodic intervals (no melodic tritone, no aug 2nd).
16. Leap recovery (large leap followed by step in the opposite direction).
17. Successive-leap limit (cap consecutive leaps / same-direction leaps).
18. No outlined dissonance (e.g. a tritone spanned across several notes).
19. Single climax (one melodic high point per line).
20. Range / ambitus limit (mode + placement: soprano / tenor / bass).
21. Anti-stasis (penalize excessive repetition of one pitch).
22. Immediate-repetition avoidance (in 1:1).

**C. Relational / motion rules between voices**
23. Contrary-motion preference (reward contrary, penalize similar/parallel).
24. Limit consecutive parallel imperfects (e.g. ≤3 parallel 3rds/6ths).
25. Oblique-motion allowance.
26. Avoid simultaneous same-direction leaps in both voices.

**D. Boundary / cadence rules**
27. Begin on a perfect consonance (unison / 5th / 8ve).
28. End on a perfect consonance (unison / 8ve; sometimes 5th).
29. Penultimate sonority approached by step (clausula).
30. Cadential-degree / leading-tone treatment (modal cadence shape; *musica ficta* toggle).
31. Approach the final by contrary stepwise motion (6→8 / 3→1 clausula).

**E. Modal-identity rules**
32. Mode-membership (penalize pitch-classes outside the active mode/`Idiom` PCS unless ficta).
33. Modal-degree weighting (favor finalis / tenor / confinalis as structural landings).
34. *Mi-contra-fa* mitigation (avoid B against F — the classic tritone clash).

**UI grouping:** present as five collapsible slider groups (Vertical / Melodic / Motion /
Cadence / Modal). Inapplicable rules for the current topology render disabled, not hidden, so
the catalogue is legible. **[>2]** rules are present from day one even though the first cut is
two-voice.

---

## 6B. Mode source — resolution policy (Open Point #4 — ✅ **CONFIRMED / LOCKED**)

Separate two questions the word "mode" conflates:
- **(a) Given-voice identity** — what mode/finalis the CF *is*. Self-described by a
  generator-backed asset (its `Idiom`: PCS + origin + system kind).
- **(b) Contextual fit** — the Foundation at the *target span*, concurrent material, and the
  ambitus for the chosen placement. Only the blackboard/composition knows this.

A self-described asset supplies (a); the blackboard always supplies (b). When (a) and (b)
disagree, that is a real conflict and the **blackboard is the arbiter** (the negotiation venue,
model §3.5.2 layer 2).

**Layered resolution (highest wins):**
1. Explicit user override in the generator UI.
2. The asset's own generator metadata / `Idiom` — when the asset is generator-backed (the
   user's "all the information is within the generator" case).
3. The blackboard's composition Foundation at the span — the user's "otherwise," and always
   the source of context.

Whichever source wins, the resolved value is **published to the blackboard as a constraint**,
and the **engine receives a single, already-resolved `ModeContext`** — it never reads the
asset or the board directly (keeps the engine pure). Conflicts are **reported**, not silently
settled by read-order. **Confirmed 2026-06-30 — no longer gating.**

---

## 7. Invariants & guardrails (from MANDATORY_READING / copilot-instructions)

- **Chronons only** for all timing (`AbsoluteStartTime`, `Duration`); `ChrononTime` constants.
  Ticks/480/PPQ are MIDI-export only and must never enter the engine.
- **No hardcoded theory** — idiom logic lives in swappable `IIdiomRuleset`; constraints read
  from blackboard/parameters.
- **Rules stay in the idiom, not the blackboard** — the inter-tree obligation layer is
  idiom-supplied and authored once; the blackboard is only the negotiation venue (model §3.5.2).
- **Generators do not write the surface directly** — output flows through the blackboard.
- **`Span` parameters named `length`.**
- **UI: wire structure only**, no assumed business logic, until explicitly directed.
- **Engine stays pure** — no UI, no blackboard refs — so it is unit-testable in isolation.
- **The given is a filler, never a driver** — the CF asset animates a declared slot; the system
  never infers idiom or form from it (model §0 guard).

---

## 8. Open points (settle before the stages they gate)

1. **Asset shape for the given voice** — ✅ **RESOLVED (Stage 2):** the CF is a metric
   `MelodyAsset`; the generated free voice is returned as a new `MelodyAsset` wrapped in a
   `CounterpointVoicePayload` resource the blackboard splices. A-metric assets throw until a later
   stage. *(This is the model's "given attaches as a named span-attached resource," §4.5.2.)*
2. **CF-placement semantics in the selector** — exact mapping of soprano/tenor/bass placement
   to ambitus + above/below relationship, and how the 22 frames index idiom × species ×
   placement (i.e. how the form's slot assignment is read off the selector). *Gates Stage 4.*
3. **Rule catalogue for the hardness sliders** — ✅ **RESOLVED:** expose all (see §6A).
4. **Mode source** — ✅ **CONFIRMED:** policy locked in §6B.

Remaining open point #2 (CF-placement ↔ selector mapping) gates Stage 4; it does not gate the
built Stages 0–3.

---

## 9. Resume here

**STAGES 0–3 BUILT & GREEN (ISS-082).** All new code under `Services/Generators/Counterpoint/`
(engine pure; chronons only).

- **Stage 0** — `IIdiomRuleset`, `TextureTopology`, `ContrapuntalEngine` shells. ✅
- **Stage 1** — `Idioms/ModalRuleset.cs` + `ModalRuleKeys.cs`; weighted soft-CSP 1:1 solver,
  one given + one free voice (two lateral trees at consistent co-division). **All 8 §6 cases
  pass.** ✅
- **Stage 2** — `CounterpointAssetAdapter.cs`: `MelodyAsset`⇄engine round-trip. Settles Open
  Point #1 (CF = `MelodyAsset`, a span-attached resource; metric only, a-metric throws). ✅
- **Stage 3** — `ContrapuntalAbstraction : Abstraction` + `ContrapuntalCapabilities`
  (voice count + requires-CF, self-described) + `ICantusFirmusCommissioner` seam. Defer / supplied /
  **auto-commission via blackboard (decision A)** paths tested. ✅
- **Technique/taste split (ISS-082, commit bd50372)** — `CounterpointTechnician` (scores one
  note, never chooses) + `IdiotCaller` (proposes every ambitus pitch, keeps the cleanest; the
  lone "cleanest wins" aesthetic lives here). This is the model's score-vs-choose split at
  single-note grain (§2.1). The original `ContrapuntalEngine.Solve` monolith still exists and
  walks identically. ✅
  Tests: `ContrapuntalEngineTests`, `ContrapuntalAbstractionTests` (and the adapter round-trip),
  all green.

**Runtime model (folded into Stage 3):** the user creates/configures a generator; the system
consumes it. A generator self-describes a **capabilities** contract (voice count + whether one
voice is a required cantus firmus). A required CF must be supplied as an asset; if none is
supplied, the **blackboard** (not the generator) commissions one in-idiom — preserving the
sealed-generator boundary (see [[contrapuntal-generator-contract]]). The contrapuntal host holds
no reference to any other generator.

**▶ NEXT — Stage 4 (UI wiring) is BLOCKED on Open Point #2.** Wiring the inert
`ContrapuntalStylesWindow` 22-frame selector (idiom + CF placement + hardness sliders →
`GenerationContext.Parameters`) needs the 22-frame semantics (idiom × species × placement) and the
placement→ambitus/above-below mapping settled first. Resume by resolving Open Point #2 with the user,
then wire **structure only**. Also pending: the live ModalChant-backed `ICantusFirmusCommissioner`
(currently a test double only).

**Model tie-in (the natural next probe).** `IDIOM_FORM_SURFACE_MODEL.md` open point #9 asks how an
idiom expresses its **inter-tree obligations** and how per-tree goal stacks **negotiate over the
blackboard** to satisfy them — and names this counterpoint work as the first concrete instance.
Stage 5's move from 1:1 (consistent co-division) to florid / Case 2 (genuinely independent lateral
trees) is exactly where that negotiation stops being trivial and must be built for real.

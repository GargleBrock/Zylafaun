# Aesthetic Regions — Design Conversation Log

**Status:** Active design dialogue — model being worked out in conversation. This file is the durable record so the discussion is not lost to a crash.
**Started:** 2026-06-29
**Supersedes:** the structural framing in `COMPOSITION_REGIONS.md`, which is now stale (it treated Regions as structural children of the root and invented structural junction/elision/segue nodes — that approach has been abandoned).

---

## ⏸ Resume here (session paused 2026-06-29)

**This whole document is DESIGN ONLY — no code has been written.** The concepts below (regions, intent-as-tolerance, negotiation, tolerance-edge + budget) exist only as prose here. The only *code* they are meant to map onto is the existing blackboard plumbing (`BuildResult.Ok/Defer/Fail` + goal stack in `Models/Abstraction.cs`); the aesthetic-region layer on top of it is not built.

**Where we are:** the top-level frame (§0, givens-and-growth) is committed. The aesthetic-region model (§1–§7) is committed. **2026-07-04:** the sketch-first interface vision was added (§8) — intent is now a curve with a tolerance band, function lanes modulate curves before sheaves consume them, and dropped fragments are level-inferred givens (open points #9–#11 added). **2026-07-10:** vertical-refinement semantics for intent curves added (§10, user-stated) — a child inherits the domain-restricted segment of its parent's curve and may redraw it under integral conservation + a deviation envelope + a local-smoothing bound; pointwise-drift compounding flagged and ruled "track first, decide later" → **ISS-104**; open points #21–#23 added, then **settled the same day**: #21 = seam-deviation dial [0–10] (area cap on the initial-deviation region, default = pro-rata budget share, user-confirmed) + compensation checkbox (end-of-span same-area mirror, budget-free, still under D(t) and smoothing); #22 = all refinement parameters root-set and per-node overridable; #23 = envelope and §8 tolerance band are two distinct parameters sharing one band representation (provisional, user-delegated guess). Several open points remain (see bottom of file).

**Pick up next (suggested order):**
1. Open point #1 — *lateral-split semantics* (working assumption: original-plus-new lateral node, partial overlap, independently editable endpoints). Confirm + lock.
2. Open point #2 — *"complete at its level"* meaning.
3. Open point #3-remainder — *blending* of multiple concurrent aesthetic goals.
4. Then #5 (naming), #6 (span editing), #7/#8 (given/vessel data model). #4 (aesthetic vocabulary) deferred.

**Do NOT start coding** until the open points the code depends on (#1–#3) are settled and a plan is approved.

---

## 0. The givens-and-growth frame (top-level composition model)

This is the **foundational frame** within which Regions (and everything else) sit. It is grounded in how composition is actually practised, and it **replaces the old claim** that there is a single authoritative generative direction.

### Entry points are not a single direction

Real compositional practice starts from different places, at different structural layers:

- **Seed** — a small **concrete *surface*** fragment (motif, melody, cadence). Tiny, generative; its potential is *felt*, then unfolded over time. (Classical sketch practice.)
- **Skeleton** — **concrete *surface*** material fixed as an **external grid** (story-/dance-driven rhythms), with melodic/harmonic sketches drawn over it, placed non-contiguously. (Ballet score practice.)
- **Vessel** — an **abstract *structural template*** (symphony, string quartet, sonata, fugue): mostly **empty slots** plus conventional expectations (proportion, movement/section partition, tonal architecture, characteristic textures/procedures). This is the one entry point that genuinely arrives at the **deep/abstract layer first**.
- **Deep-first** (the old root→leaf model) is now just the **special case** where the only given is a deep abstraction.

In every case an intuitive grasp of the **necessary deep structure** is what lets the surface be implemented from the sketch — but that deep structure is usually **implicit/inferred**, not the authored starting object.

### A *given* is a first-class object

Seed, skeleton, and vessel are all represented uniformly as a **given**, carrying two tags:

- **Layer it pins** — surface-concrete / surface-grid / deep-schema.
- **Fixity** — immovable vs. bendable.

The engine does not care which flavour a given is; it just sees **constraints to honour**.

### The engine reconciles and grows — it does not only elaborate downward

The construction loop becomes:

1. **Collect** all givens.
2. **Test** their mutual consistency against deep-structure heuristics.
3. **Grow** the unfixed remainder to fit.
4. Where givens **conflict**, run the **bounded-negotiation** machinery (§7).

**No single growth direction is privileged.** Direction is **opportunistic**, set by where the givens land. (The old "central architectural commitment: root→leaf" is demoted to one mode among several.)

### Deep structure is an advisory heuristic, available from any starting point

Deep structure can be **inferred** from concrete givens (analyse a seed) or **supplied** as a template (vessel). It is **no longer required** to be the authored root.

### How the vessel meets the region layer

A vessel **pre-populates the region graph with expected slots** — named aesthetic-functional trajectories (exposition→development→recap; mvt I–IV). Seeds then **animate** those slots; the composer **accepts, bends, or breaks** the template (affordance, not law — *playground, not enforcer*).

### What this does *not* change

The composition tree, blackboard, goal stack, sheaves, and GTTM **all remain**. We retire only the claim that there is a single fixed direction of growth.

---

## The reframed model (current understanding)

### 1. Sheaves carry dual goals

A **sheaf** is responsible both for *knowing how* to create its children and for *doing so*. Knowing how requires knowing each child's **musical goals**, which are irreducibly of two kinds:

- **Structural / technical** — mode, cadence, density, voice-leading, etc. (carried by the main composition tree).
- **Experiential / aesthetic** — the neurophysiological, aural-felt target (e.g. *peacefulness*, tension, warmth).

The main tree already carries the structural side. The aesthetic side needs its own home.

### 2. Regions = the aesthetic-goal layer

A **Region** outlines the **experiential-aesthetic goals over an arbitrary temporal span**. Region spans **need not coincide** with the structural divisions of the main tree. Example: the tail of one sheaf and the head of the next can share a single aesthetic goal (*peacefulness*) — expressed simply as one Region whose span crosses the structural seam. This *looks* like a join but is **not structural**; it is aesthetic continuity laid across the structure.

### 3. Regions live in a lateral tree off the root

The Region structure is a **lateral tree branched from the root** of the main composition tree — a sibling subtree, carrying a **different kind of data** (aesthetic goals) and **temporal-span nodes**.

- It **does not direct** the construction of the main tree.
- It **is necessary for** that construction (sheaves depend on it).

### 4. Two branching modes in the region tree

- **Vertical branching** — refinement/nesting: a broad aesthetic goal subdivides into finer goals over sub-portions of its span.
- **Lateral branching** — overlap: a node **splits laterally** off the tree, producing a sibling region that shares part of its **time domain**. This is how two aesthetic goals can be live simultaneously over overlapping spans (e.g. *peaceful* + *warm*).

This lateral-branch / same-time-domain shape is **already a known construct** in the project — the DeepStructureControl 3D viewer's `BranchDepthSpacing` / `IntraBranchZOffset` machinery exists precisely to separate lateral branches that share a time domain so they remain spatially distinct and individually hit-testable.

**Consequence:** a query over a span may return a **set of concurrent aesthetic goals**, so the sheaf must **blend** multiple simultaneous aesthetic dimensions, not just arbitrate structure-vs-aesthetic.

### 5. Consultation = pull, with a hard readiness gate

When a sheaf constructs, it:

1. **Checks** that the region tree exists and is **defined at the sheaf's level**.
2. **Queries** it for the aesthetic goals over the sheaf's span.
3. **Cannot realize itself until the region tree reports it is complete and ready to contribute its data** at that level.

Region-tree readiness is therefore a **hard dependency**, mapping onto the existing blackboard `BuildResult.Defer()` path: an unready region tree → the sheaf defers and retries once the region tree fills to that depth. This implies an **ordering discipline**: aesthetic intent must be laid down (to the relevant depth) before structural realization of that span proceeds — *decide the feeling before generating the notes meant to achieve it.*

### 6. Sheaf → region feedback: two cases only

When a sheaf realizes its span, what it hands back to the region does exactly **one of two things**:

1. **Information** — data the region *may or may not* need to produce its children. If useful, the region consults it; otherwise it is ignored. No special machinery: the data is simply there to read.
2. **Incompatibility** — the realized result contradicts the region's intent. The region cannot simply proceed, so **backtracking must be implemented**.

Case 1 needs nothing new. Case 2 is the entire cost of accepting feedback.

### 7. Backtracking = bounded negotiation

Incompatibility (case 2) triggers a **negotiation loop** between sheaf and region:

- the **sheaf** offers an alternative structural means to the *same* aesthetic goal (different motifs / form);
- the **region** checks the result against its intent and may **flex its intent** within an allowed tolerance;
- repeat until compatible — **or** a **boundary** is reached, at which point they give up.

Two consequences:

**Intent is a tolerance, not a point.** For the region to flex, its aesthetic goal must carry a *range* of acceptable satisfaction. This unifies with "fuzzy": a region's fuzziness is not only **temporal** (its span) but **aesthetic** (its intent tolerance). The negotiating room *is* the fuzziness.

**The boundary is where flex runs out.** The musically meaningful limit is the **edge of the region's intent tolerance** (primary); a **retry/effort budget** sits behind it only as a safety backstop.

**Maps onto existing machinery.** A negotiation round = a blackboard **Push / Defer** cycle; hitting the boundary = **Defer → Fail**; giving up = the **Fail escalates to the parent** (parent region re-plans with the failure as input), and on reaching the root unresolved it surfaces to the user. The existing Push/Pop/Defer/Fail **audit trail** records each round for free (replayable in the inspector).

**Regeneration is a concrete alternative means — the last backstop (user-stated 2026-07-04).** When the sheaf's material is **generator-backed** (the common case for the early counterpoint), one of the "alternative structural means" it can offer is simply to **regenerate the asset**: its parameters are already set, so regeneration returns a **close-vicinity variant** (same recipe, new seed). This is the concrete exercise of the blackboard's **"reject carries a variation handle."** It is a **last-resort backstop in some cases** — cheaper than abandoning the asset, tried late in the loop when finer flexing has not reconciled the conflict, and before **Defer → Fail** escalates. "In some cases" because it applies only where material is generator-backed and a near-neighbour is plausibly acceptable; hand-annotated (non-generator) material has no such handle.

**Give-up outcome.** At final failure the system **keeps the least-bad compromise** (best-effort, never a hard stop — consistent with "musical playground, not enforcer") and **logs it to the inspector**. Per **generation session**, the system **counts** these compromise loggings; when the count exceeds a threshold (**5 for now**), it opens a project message box advising the user they may want to reconsider. (Threshold is a tunable constant, not a hard rule.)

---

## 8. The sketch-first interface (added 2026-07-04)

**The intended composer-facing workflow** for the givens-and-growth frame: an interface where
the composer **sketches the composition (or parts of it) first** —

- **draws expression curves**, including overlapping ones, and
- **drops in assets** at various places to be incorporated: a motif, a melody, a cadence.

The system's job is to **build the tree around these fragments** and **place each fragment at
its proper level** as the tree is built. This permits a two-phase construction: the **tree
scaffolding** is built first, and the **sheaf contents are filled in, in full detail, later**.

### How this maps onto the model above

- **Dropped fragments are givens** (seed flavour, surface-concrete layer). The sketch interface
  is the front end for §0's collect-and-grow loop; deep structure is inferred around the
  fragments to decide which node owns each one.
- **Expression curves are the Region layer made visible.** Drawing overlapping curves is the
  composer-facing form of lateral branching (§4).
- **Scaffolding-then-fill is consistent with the readiness gate** (§5) and with the standing
  rule that incomplete trees must be saveable. Note the inversion of emphasis: sketch-first
  *naturally enforces* the ordering discipline ("decide the feeling before generating the
  notes") — curves and fragments are laid down at sketch time, so the readiness gate is
  satisfied by construction, and Defer becomes the exception (generating a span whose curves
  aren't drawn yet) rather than the normal path.

### What this adds to the model (three revisions)

1. **Intent is a curve, not a value-with-tolerance over a span.** A drawn expression curve is a
   *continuous function of time* — intensity rising and falling within one region. The
   tolerance idea survives as a **band around the curve**. §2's "region = span + intent" becomes
   **"region = span + intent curve + tolerance band."**
2. **Function lanes modulate expression between region and sheaf.** The composer's drawn curve
   is the authored intent; **function lanes transform it** before it reaches generation. Sheaves
   therefore do not consume the region tree's curves raw — the query result **passes through the
   lane machinery first**. (Locks *where* the lanes sit in the data flow.)
3. **Placement-at-level is an inference task.** The fragment's own scale largely announces its
   level: a motif is small and leaf-adjacent; a melody spans a phrase; a **cadence pins a
   boundary point rather than a span** — which implies **givens can be point-like, not only
   span-like** (the given model in §0 doesn't yet say that). The engine infers enough deep
   structure around each fragment to know which node should own it, then builds the scaffolding
   so that node exists.

---

## 9. The sketch timeline (added 2026-07-04 — in dialogue, not yet locked)

The Sketch surface's backbone is a **timeline**, but a nested one — different from and more
complicated than the piano roll's flat timeline.

> **Terminology ruling (user, 2026-07-13):** the sketch timeline's lower-level units are
> **sections**; the major grouping units are **divisions**. A division holds an ordered list
> of sections, and exactly one grouping level exists — sections contain nothing, divisions
> never contain divisions. Earlier entries in this log wrote "component" (and sometimes
> "division") for the lower-level unit; the vocabulary throughout has been normalized to
> this ruling. Unaffected, separate domains: "division" as a composition-tree node, and the
> "structural divisions" of a consumed asset (chant phrase types).

- **First step of any sketch: establish the form.** Either **select** an existing form or
  **define a custom one**, beginning with its **major divisions**. (This is the *vessel* entry
  point of §0 made concrete: picking/defining a form is authoring the vessel.)
- **The form is constructed with the standard structural sheaf trees, in the background.**
  The user is not made to fiddle with the composition tree unless necessary. The sketch's
  sections and divisions are translated/transformed into the composition tree; the more abstract
  information the user supplies in the sketch determines where the sketch's parts belong
  in the actual tree.
- **The sketch timeline is an approximate nested expression of the tree to be built.**
  Approximate because, being a sketch, it is **incomplete** — its complete expression exists
  only in the composition tree. Put another way: there is an **approximate mapping** between
  the sketch and the composition tree.
- Stated plainly: **every sketch section or division corresponds to some node of the
  composition tree, but not every tree node has a sketch counterpart.** Where the sketch is silent, the
  givens-and-growth engine (§0) fills in.
- **"Approximate" also means the transform is negotiated (user-stated 2026-07-04).**
  Properly transforming the sketch tree into the composition tree may require
  **negotiation**. That negotiation is **accomplished by the system**; when the system has
  problems, it has **recourse to the user**. This makes the sketch→tree transform a second
  client of §7's bounded-negotiation machinery (rounds = Push/Defer; failure escalates
  parent → root → user).
- *(Discussion note:)* negotiation is also the mechanism through which **looseness** would
  be exercised — a sketch boundary as intent rather than exact final position, settling
  within tolerance during the negotiated transform. Ties into open point #6 (fuzzy,
  not-yet-pinned spans).
- Consistency note: the sketch is by definition an incomplete specification, so the
  background tree must be saveable with holes — already a standing project rule
  (incomplete trees MUST be saveable).
- **Build order (user-stated 2026-07-04):** how the negotiation works in detail is *not*
  yet clear, deliberately. The plan is to **attempt literal translations first** and see
  what problems actually come up (there may be some; there may be none). A literal
  translation is the degenerate case where negotiation succeeds in zero rounds, so
  literal-first is stage one of the full design, not a detour — observed failures become
  the specification for the negotiation vocabulary. Do not build the negotiation
  machinery speculatively.

### Form selection UI (user-stated 2026-07-04)

- **UI parallelism principle:** maintain as much parallelism with the existing UIs as
  possible, even though the sketch timeline is a nested view. The concrete precedent is
  the Chant Suite's `StructuralTimelineControl`: a horizontal palette strip above the
  timeline, square draggable palette blocks, drag-onto-timeline with drop indicator,
  breadcrumb + Russian-doll navigation into nesting levels.
- **The Sketch surface starts with a palette of available forms.** One palette option is
  **Construct Custom**.
- **Choosing Construct Custom switches the palette** to provide the **sections for the
  creation of arbitrary forms**.

### Section properties + idiom refinement (user-stated 2026-07-04)

- **No separate properties dialog.** A section's properties (label renaming, and the
  refinements below) live in a **user control that opens under the timeline** when a
  section is selected.
- **Interaction order (user-stated 2026-07-04): drop first, then double-click to
  refine.** The composer **drops one or more sections** into the sketch timeline; they
  exist as blocks first. **Double-clicking a block** — at whatever nesting level is
  currently displayed (the Russian-doll level) — **opens the properties control** for that
  block, where the composer (a) gives it a **custom name** and (b) **selects and
  parameterizes the idiom sub-styles**. Refinement is therefore a **post-placement** act:
  a block must be on the timeline before it can be named and refined. ("Dialog" in the
  user's phrasing = this docked under-timeline control, opened by double-click — not a
  separate popup window.)
- **Deep parameterization lives in the generator, not the sketch (user-corrected
  2026-07-04).** This was briefly recorded as sketch sub-styles being
  "select-and-parameterize"; that was an **over-build**. **Machine-built chant always
  comes from the generator** (we don't hand-assemble generator-style chant structure), so
  the rich parameterization (mode, finalis, ambitus, seed, phrase-type constraints) is
  done **inside the generator**, and regeneration is done there too (see the
  generator-backed provenance case below). **But a chant asset can also be created by hand
  inside the system (user-clarified 2026-07-04)** — the user may **write it directly in
  the piano roll and notate it there**, not only import it. A hand-written or imported
  chant has no generator behind it, so the user **marks its phrases by hand**. That
  marking job is deliberately **simple**: drop a small set of phrase marks on the melody.
  Keep this simple.
- **Structure provenance: generator-fixed vs hand-annotated (user-stated 2026-07-04).**
  The machine never infers structure from surface (`IDIOM_FORM_SURFACE_MODEL.md` §0), so a
  consumed asset's structural divisions are established one of exactly two ways, by
  provenance:
  - **Generator-backed → structure is FIXED IN THE GENERATOR.** **ModalChant is the first
    exception** to the drop-and-refine flow: its output arrives with the divisions
    (intonatio / recitation / mediatio / terminatio, the phrase types) baked in. The user
    does **not** hand-annotate it; the structure comes with it. **"Fixed" is about
    provenance, not immutability (user-stated 2026-07-04):** a generator-backed asset is
    **regenerable** — its parameters having been set, regeneration yields something in the
    **close vicinity** of what was wanted (same recipe, different seed → a near-neighbour
    variant). **Regeneration happens IN THE GENERATOR, not in a sketch panel
    (user-clarified 2026-07-04):** the user goes into the generator, picks a subtree,
    regenerates it, and resubmits; equally the **system caller can call the parameterized
    generator to recompute, specifying where on the tree** to do it. This makes
    **regeneration a last backstop** in negotiation (see §7) — the common case for the
    early counterpoint, where material is generator-commissioned. There is **no
    generator-backed properties panel on the sketch** (no read-only view / knobs /
    Regenerate button — that idea was floated and dropped as an over-build).
  - **No generator → the user must HAND-ANNOTATE the divisions before consumption.**
    A **hand-written (piano-roll) or imported** chant — or any raw surface without a
    generator — cannot be consumed until the user has marked, by hand, where its
    structural divisions fall. The machine will not guess them.
  - **Consequence for #18a (simplified 2026-07-04, marks revised):** the Modal annotation
    case is a **hand-written (piano-roll) or imported** chant, and the annotation is just
    a small set of **phrase marks inserted into the MIDI**: **openings, medial cadences,
    final cadences, and participatory-tone cadences**. It is **not** a parameterized
    sub-style system. Generator-built chant bypasses it entirely (structure fixed;
    regenerate in the generator). *Implementation note (user, 2026-07-04):* the phrase
    marks need a **mark object inserted into the MIDI at a piano-roll time position**, and
    this is **one instance of a broader piano-roll task the user is doing NEXT** —
    supporting **various contextualizing events that have no duration** (zero-duration
    marker events). **The idiom/sketch design thread is paused here** and resumes after
    that piano-roll work is done. (Also still open when it resumes: the meaning of a
    *participatory-tone cadence* mark, and #18b, the multi-idiom palette.)
- **The general categories get refined there.** Both the form categories and the
  section categories are deliberately very general; the properties control is where
  they are refined. This refinement may offer **specific subcategories depending on the
  nature of the idiom**.
- **Idioms:** the system allows **three different idioms to be used in a composition**.
  They may **alternate or overlap**. Each idiom has **its own channels**, and the
  channels **coordinate during the construction process**. (Not necessarily at
  note-selection time — that may be one moment of coordination, but the log does not
  assert it as *the* moment.)
- **Idioms carry priorities, and mixing resolves by priority-as-constraint.** When
  idioms are **mixed** (the overlap case), the **highest-priority** idiom is primary;
  the **alternate idiom works against it as a constraint** — the primary idiom is the
  fixed ground the lower-priority idiom is bent to fit. This is the coordination
  mechanism: not symmetric mutual negotiation, but a priority ordering in which the
  senior idiom constrains the junior.
- Ergonomics note: text entry in the properties control submits **only via an explicit
  Apply button** — never a bare Enter (standing CLAUDE.md rule).
- **Idiom library v1 (user-stated 2026-07-04):** **Modal (chant) · Tonal (CPP) ·
  Gamelan (stub).** "Three idioms" is a per-composition **concurrency cap**, not the
  library size. Gamelan is a **declarable stub** — it reconfigures initialization
  (Kepatihan, per the init section below) but its generators/vocabularies are not built;
  it is kept in the library so the idiom⊥topology machinery has a live cyclic case to
  target, stubbed where appropriate.
- **Initialization strictly precedes the sketch (user-stated 2026-07-04).** A composition
  must be initialized before the sketch surface can open. Therefore, by sketch time the
  declared idiom(s), their **priorities (the idiom hierarchy)**, and the resulting
  **palette(s) and palette hierarchy** are all already fixed. The sketch surface carries
  **no idiom-declaration UI of its own** — it inherits everything idiom-related from
  initialization.
- **The Construct-Custom palette is idiom-determined (not reinterpreted).** Because the
  idiom is known before the sketch opens, the palette *is a function of the declared
  idiom*: declaring a cyclic idiom (Gamelan) yields that idiom's own (stub) colotomic
  palette, not the sequential Introduction/Statement/Contrast/Return/Transition/Closing
  vocabulary bent to fit. (Resolves the reinterpret-vs-replace fork toward **replace**,
  by the same principle as idiom-dependent initialization affordances below.)
- **Idiom priority: global default with per-division override (user-stated 2026-07-04).**
  Initialization sets the **default idiom hierarchy** — the global priority ordering of
  the declared idioms. A **division may override that ordering locally**, in its
  properties control, re-ranking which of the *declared* idioms is senior for that
  division. The override **only re-ranks the declared pool** — it cannot introduce a new
  idiom. This matters exactly at **overlap**: a piece whose global hierarchy makes Tonal
  primary can make one passage **Modal-primary**, so the Tonal material there bends to the
  modal ground instead of the reverse. A division's *membership* in an idiom is still
  settled **by construction** (which idiom's palette its blocks came from); the override
  governs only the **ranking** among co-present idioms. **Overlap** is authored by placing
  two idioms' sections over a shared span; the effective hierarchy then decides which is
  primary and which works against it as a constraint (priority-as-constraint, above).
  Set via the properties control's Apply button — never a bare Enter.
- **The override is inherited upward through the branch (orientation-correct,
  user-stated 2026-07-04).** Remember the tree grows **upward** (root at bottom/abstract,
  leaves at top/surface; see CLAUDE.md "Tree orientation"): an override set at a division
  is **inherited quietly by all of its children and grandchildren throughout the rest of
  its branch** (upward toward the surface) until a division further up supersedes it. The
  **effective hierarchy** at any division is therefore the **nearest override *below* it
  (toward the root), else the global default** — this is the generative-grammar direction,
  the abstract parent constraining its concrete descendants.
- **"Quietly" = an indicator/entry button in each division's properties control.** Every
  division's properties control carries a button that is **illuminated when an idiom-
  hierarchy override is in force below it** (inherited from an ancestor toward the root)
  and is plain **black-and-white otherwise** (running on the global default). Clicking the
  button lets the user **inspect and set an override** at that division. So the button is
  both the *inheritance indicator* and the *override entry point*.
- **Override-setting is enabled at ALL levels by default (user-stated 2026-07-04).**
  Reversing the earlier trunk-restriction lean: allowing overrides at **different levels**
  is judged potentially **advantageous**, so the set-override button is **placed up the
  whole tree by default as it is built**, editable at every division. If it proves a
  disaster it is easy to **back out**; the user will **prune where the authority is not
  wanted from real building experience**, rather than guessing the cut in advance. (So
  the button is both indicator and editor at every division — no read-only deep tier.)
- **Refinement = a lookup keyed on (idiom × general-section-category).** The general
  section vocabulary stays idiom-neutral on the palette; the properties control refines
  the selected section's category **in the terms of the section's idiom** — e.g.
  *Closing* refines to {PAC, IAC, half, deceptive, plagal, codetta} under Tonal, to
  {terminatio, finalis confirmation, differentia} under Modal, and to {gong-ageng stroke}
  (stub) under Gamelan. These per-(idiom, category) subcategory lists are authored once
  per idiom and live with the idiom module (§2 of `IDIOM_FORM_SURFACE_MODEL.md`). The
  concrete lists for Modal and Tonal are **not yet drafted** (see open point #18).

### Composition initialization + idiom declaration (user-stated 2026-07-04)

- **Idioms are declared in the Composition Initialization Dialog, always by the user.**
  Idioms are **primary** and are **always set by the composer** at initialization —
  never inferred. (This is the concrete UI home for the idiom-declared-first spine of
  `IDIOM_FORM_SURFACE_MODEL.md` §0/§7.)
- **The composer starts from the palette of voices.** Working at a slightly abstract
  level she may arbitrarily write in **one, two, three, or (rarely) four staves**; but
  she **most often starts knowing the ensemble concretely** — a string quartet, a piano
  fantasy, and so on.
- **Initialization affordances vary from idiom to idiom.** The dialog **currently
  assumes a diatonic staff system**, but that should **change with the declared idiom**.
  A gamelan composition would start from **Kepatihan notation**, not staves. What (if
  anything, in staff/notation terms) is offered at initialization is **idiom-dependent**;
  the diatonic staff is the *tonal/diatonic idiom's* affordance, not a universal given.
- **First step (rename):** the dialog's **type title** changes
  **Composition Creation → Composition Initialization**. The **File menu item is
  "Composition Creation"** (the normal "make a composition" procedure); the
  differentiation is carried by the dialog's own title.
- **One composition at a time (single-composition invariant).** The app holds a single
  composition. Because there is only ever one, the File-menu item is just **"Composition
  Creation"** (no "new"/multiplicity connotation).
- **Composition Creation is guarded when one is already loaded.** Choosing Composition
  Creation while a composition is open raises a dialog stating you must either **close
  the current composition** (save it) **or it will be terminated for you** (discarded) —
  with a button for **each** plus **Cancel**. (Implemented by reusing the existing
  `SaveClearConfirmDialog`: Save&Close / Terminate / Cancel.)
- **File ▸ Edit Composition appears once a composition is initialized**, and reopens the
  **Composition Initialization Dialog** on the loaded composition. It is the **single
  door in** — the former Edit ▸ Composition Properties item was removed. (The dialog is
  create/edit-dual; the underlying edit path is unchanged.)
- **The Initialization/Edit dialog is the locus of transformations.** Beyond first setup,
  reopening it is where **transformations** are performed. Worked example: a composition
  begun as a **score reduction** has those reduced parts **transformed into specific
  voices** *in this dialog* — likely one of the *simpler* transformations to build; more
  will follow.
- **Voice channels are specified at mixed levels, and mixing is allowed within one
  composition.** Two levels coexist:
  - **Fully specified voice** — the channel is bound to a **specific instrument** and
    carries **all the constraints that go with it** (range, idiomatic limits, etc.).
  - **Abstract voice** — only a **clef + ambitus/tessitura** is given; no concrete
    instrument yet.
- **Finalization is a transform (abstract → specified).** A **finalized composition** is
  produced by a **transform process** that converts the **unspecified (abstract) voices
  into specified ones under their constraints**, **notifying the composer of any conflicts
  with the chosen instruments' constraints**. This is a second concrete instance of the
  initialization/edit dialog as the transformation locus (sibling to score-reduction →
  specific-voices), and it is where the **conflict-notification** obligation lives.

---

## 10. Vertical refinement of intent curves — conservative redraw (added 2026-07-10)

**User-stated 2026-07-10** (untangled in dialogue; the core scheme is his design — the
consequences below are derived and were confirmed in conversation). This gives §4's **vertical
branching** its concrete semantics and settles the inheritance sub-question inside open point #9.

**The objects.** Each node of the expression tree carries, for one neuro-emotional dimension
(energy, say), a curve — a function of time whose domain is the node's span and whose range is the
elicited strength of that dimension. The curve governs everything within the node's scope: its whole
subtree, everything above it toward the surface.

**The rules, per node:**

1. **Inheritance by restriction.** A child receives the portion of its parent's curve whose time
   domain matches the child's own — a segment cut at the child's boundaries. Child boundaries are
   the **mandatory parsing points**; parsing always happens there, whether or not anything else does.
2. **Freedom of shape, conservation of quantity.** The child may replace its inherited segment with
   a newly drawn curve, under one hard invariant: **the integral is conserved** — the area under the
   child's curve must equal the area under the inherited segment. Any increase in strength at one
   moment is offset by an equal decrease at another moment within the same span. The child
   redistributes *when* the energy is spent, never *how much*.
3. **Deviation envelope.** With δ(t) = child's curve − inherited segment (so conservation says
   ∫δ = 0), the parent hands along a constraint on the magnitude of deviation: **|δ(t)| ≤ D(t)**,
   where D is itself parameterizable over time — the permitted looseness can vary across the span.
4. **Distribution constraint (local smoothing).** A bound on the locally averaged deviation — a
   sliding-window mean of |δ| — travels with the segment, preventing the pathological redraw where
   the entire allowance is spent as one spike while the rest of the span tracks the parent exactly.
   The deviation allowance must be spread, not concentrated.
5. **Identity is the default.** A node with no modulation to apply does the minimum: it takes its
   inherited segment, parses it at its own children's boundaries, and hands the pieces up unchanged.
   Modulation is optional at every level; parsing is not.

**Consequences:**

- **The composition's total is inviolable.** Conservation holds at every level, so it telescopes:
  the root's authored total for the dimension is exactly preserved all the way to the surface.
- **Freedom shrinks toward the surface.** A node can redistribute only within its own span, and
  spans get shorter as derivation climbs toward the surface — broad reallocation near the root,
  increasingly local shuffling near the notes. This is the generative-grammar direction: the
  abstract parent constrains what its concrete descendants may become.
- **Pointwise drift can compound.** Each level deviates from its *immediate* parent's (possibly
  redrawn) curve, so a surface value can differ from the root's original curve by up to the sum of
  the per-level envelopes, even though every level stayed within its own D(t). The integral rules
  contain this in quantity but not in pointwise shape. **User ruling 2026-07-10:** possibly
  advantageous, possibly destructive; do not design containment now — **instrument and track it when
  built**, decide from observation. → **ISS-104** (candidate remedies recorded there, none chosen).

---

## Decisions locked so far

- **Top-level frame = givens-and-growth.** Composition proceeds from **givens fixed at varying layers/granularities** (seed = surface-concrete, skeleton = surface-grid, vessel = deep-schema; old deep-first is a special case). The engine **reconciles the givens and grows the unfixed remainder** to be mutually consistent under deep-structure heuristics. **No growth direction is privileged** — direction is opportunistic.
- A **given** is a first-class object tagged with its **layer** (surface-concrete / surface-grid / deep-schema) and **fixity** (immovable / bendable).
- **Deep structure is advisory**, available from any starting point — **inferred** from concrete givens or **supplied** as a template; no longer required to be the authored root.
- A **vessel pre-populates the region graph with expected slots** that seeds animate and the composer may bend/break (affordance, not law).
- The composition tree, blackboard, goal stack, sheaves, and GTTM are **retained**; only the single-fixed-direction claim is retired.
- Regions are an **aesthetic-goal layer**, not structural blocks.
- Region spans are **independent of** main-tree structural divisions.
- The region structure is a **lateral tree off the root**, advisory but required.
- Overlap between aesthetic regions is achieved by **lateral node splits** (same-time-domain siblings).
- Sheaf → region tree consultation is **pull**, gated on region-tree **completeness at the sheaf's level** (defer until ready).
- **Sheaf → region feedback is exactly two cases:** (1) information the region may or may not need; (2) incompatibility, which requires **backtracking**.
- **Backtracking = bounded negotiation** between sheaf (alternative structural means) and region (flex intent within tolerance), until compatible or a boundary is hit.
- **Region intent is a tolerance, not a point** — the region's aesthetic fuzziness *is* its negotiating room.
- **Boundary:** the region's **intent-tolerance edge is primary**; a retry/effort **budget is the backstop**.
- **Final-failure outcome:** keep the **least-bad compromise**, log it to the inspector. Count compromises **per generation session**; when they exceed a threshold (**5 for now**, tunable), open a project message box suggesting the user reconsider.
- Negotiation reuses the blackboard **goal stack**: round = Push/Defer, boundary = Defer→Fail, give-up = Fail escalates to parent → root → user.
- Structural drop-in / external-content joining (MIDI note channels, Zylafaun voice channels) is a **separate, main-tree** concern — *not* an aesthetic region. (Kept distinct from the abandoned structural-junction idea.)
- **(2026-07-04) The composer-facing workflow is sketch-first** (§8): draw expression curves (overlap allowed) + drop in fragment assets (motif / melody / cadence); the system builds the tree around the fragments and places each at its proper level; scaffolding may be built first with sheaf contents filled in later.
- **(2026-07-04) Region intent is a curve with a tolerance band** — "region = span + intent curve + tolerance band" replaces the point-with-range formulation.
- **(2026-07-04) Function lanes sit between the region tree and the sheaf** — sheaves consume the drawn curves only after lane modulation.
- **(2026-07-04) The sketch→composition-tree transform is negotiated:** the system performs the transformation; where it has problems it has recourse to the user. Reuses the §7 bounded-negotiation/escalation machinery.
- **(2026-07-04) UI parallelism:** the Sketch surface reuses the established palette/timeline idiom (per `StructuralTimelineControl`) as far as possible despite being a nested view.
- **(2026-07-04) Form selection flow:** the sketch opens with a **palette of available forms**, including a **Construct Custom** option that **switches the palette to form-construction sections**.
- **(2026-07-04) Idiom mixing resolves by priority-as-constraint:** up to **three idioms** per composition (alternating or overlapping), each with **its own channels** that coordinate during construction. Idioms carry **priorities**; when mixed, the **highest-priority idiom is primary** and the **alternate works against it as a constraint** — not symmetric mutual negotiation. Coordination is not pinned to note-selection time.
- **(2026-07-04) Idiom library v1 = Modal (chant) · Tonal (CPP) · Gamelan (stub).** "Three idioms" is a per-composition **concurrency cap**, not the library size. Gamelan is a **declarable stub** (reconfigures initialization to Kepatihan; generators unbuilt), kept so the idiom⊥topology machinery has a live cyclic target.
- **(2026-07-04) Initialization strictly precedes the sketch.** By sketch time the declared idiom(s), their **priorities (idiom hierarchy)**, and the resulting **palette(s) + palette hierarchy** are already fixed; the sketch surface has **no idiom-declaration UI of its own** and inherits all of it. Consequences: the Construct-Custom palette is **idiom-determined** (declaring a cyclic idiom yields *its* palette — reinterpret-vs-replace resolved to **replace**); idiom **priority defaults to the global init hierarchy but a division may override the ordering locally** — the override is **inherited quietly upward through the branch** to all children/grandchildren (root-at-bottom orientation) until a division further up supersedes it, so the effective hierarchy = **nearest override below (toward root) else global default**; the override re-ranks only the declared idioms, never adds one; each division's properties control carries a **button that illuminates when an override is in force below it** and is the entry point to set one; **override-setting is enabled at all levels by default** (buttons placed up the whole tree as built; prune later from experience if warranted — the earlier trunk-restriction lean was reversed); a division's idiom is settled **by construction** (which idiom's palette its blocks came from), and **overlap** is authored by co-placing two idioms' sections over a shared span, the effective hierarchy deciding primary vs constraint.
- **(2026-07-04) Refinement is a lookup keyed on (idiom × general-section-category):** the palette stays idiom-neutral; the properties control refines the selected section's category **in its idiom's terms** (e.g. *Closing* → cadence taxonomy under Tonal, terminatio/differentia under Modal, gong-stroke under Gamelan-stub). Per-(idiom, category) subcategory lists are authored once per idiom (idiom-module vocabularies); the concrete Modal/Tonal lists are not yet drafted.
- **(2026-07-10) Vertical refinement of intent curves = conservative redraw (§10):** a child inherits the **domain-restricted segment** of its parent's curve (child boundaries are mandatory parsing points); it may redraw the segment freely under **integral conservation** (area preserved — redistribute *when*, never *how much*), a **pointwise deviation envelope** |δ(t)| ≤ D(t) (D parameterizable over time), and a **local-smoothing distribution bound** on windowed |δ| (no single spike absorbs the allowance); **identity/pass-through is the default** (parse and hand up unchanged). Pointwise-drift compounding across levels is a known open behavior — ruled "track first, decide later" → **ISS-104**.
- **(2026-07-10) Refinement-scheme parameters (open points #21–#23 settled):** sibling-seam behavior is governed by a **seam-deviation dial [0–10]** capping the **area** of the initial-deviation region as a multiple of its **pro-rata share of the child's deviation budget** (user-confirmed 2026-07-10; a scaling may later be attached to the dial — deliberately not an issue) plus a **compensation checkbox** (deviation at the child's start must be answered by an end-of-span **same-area mirror** sharing its basic shape; the counter-deviation is **budget-free** but stays under D(t) pointwise and under local smoothing). **All refinement parameters — D(t), smoothing window, dial, checkbox — are set at the root and overridable at any node for its own subtree** (nearest setting toward the root wins, the idiom-hierarchy-override shape). The **§10 deviation envelope and the §8 tolerance band are two distinct parameters sharing one band representation** (curve + time-varying offsets) — provisional, user-delegated; revisit if practice contradicts it.
- **(2026-07-04) Idioms are declared at initialization, always by the user, and idiom sets the initialization affordances:** idioms are **primary** and **user-set** in the (renamed) **Composition Initialization Dialog**, never inferred. The composer starts from the **palette of voices** (1–4 staves abstractly, but usually a known ensemble). The **staff/notation system offered at initialization is idiom-dependent** — the current diatonic staff is the diatonic idiom's affordance, not universal (gamelan → Kepatihan).

---

## Open points still to settle

1. **Lateral-split semantics:** does a split produce two siblings from a shared point, or original-plus-new lateral node? Can overlap be **partial** (lateral region shares only a sub-range and extends past) — needed for *peaceful → peaceful+warm → warm* gradients? (Working assumption: partial, independently editable endpoints.)
2. **"Complete at its level":** does region-tree depth track main-tree depth in lockstep, or does a sheaf just need full temporal coverage of its span at sufficient granularity regardless of nesting depth?
3. **Reconciliation / blending:** how the sheaf combines multiple concurrent aesthetic goals, and how it arbitrates when aesthetic goals pull against structural ones. (Partially addressed: structural-vs-aesthetic conflict now resolves via bounded negotiation/backtracking; the *blending of multiple concurrent aesthetic goals* remains open.)
4. **Aesthetic category definitions:** how the aesthetic goal vocabulary itself is defined (deferred by user — "later").
5. **Naming cleanup:** "Region" now = aesthetic span; main-tree structural blocks are just sheaves (no separate structural "region").
6. **Chronon-based span editing:** how a composer paints/edits region spans, and how a fuzzy not-yet-pinned span is represented before neighbours resolve.
7. **Given representation & inference:** the concrete data model for a *given* (layer + fixity tags), and how deep structure is **inferred from a seed** vs **supplied by a vessel** — i.e. what the heuristic layer reads and produces. **(2026-07-04 addition: must now also cover point-like givens — a cadence pins a boundary, not a span.)**
8. **Vessel templates:** how a formal vessel's expected slots (and their conventional aesthetic-functional trajectories) are declared and pre-loaded into the region graph.
9. **(2026-07-04) Intent-curve representation:** the concrete form of an expression curve + tolerance band (sampling/breakpoints, units, how the band is authored). **(2026-07-10: the vertical-refinement sub-question is SETTLED — a child inherits the domain-restricted segment of the parent's curve; refinement = conservative redraw, §10.)** *Still open within this point:* the concrete representation itself (sampling/breakpoints, units, band authoring).
10. **(2026-07-04) Function-lane modulation semantics:** exactly how lanes transform a drawn curve before the sheaf consumes it (which lanes apply, composition order, whether modulation can push a value outside the tolerance band and what happens then).
11. **(2026-07-04) Level-inference rules for dropped fragments:** how the engine decides a fragment's proper tree level from its scale/kind (motif → leaf-adjacent, melody → phrase, cadence → boundary), and what happens when the inference is ambiguous or the composer disagrees.
12. **(2026-07-04) Background tree building cadence:** does the composition tree stay continuously synchronized with sketch edits, or is it (re)built on demand?
13. **(2026-07-04) Sketch↔tree mapping representation:** is the approximate mapping stored as explicit persistent links (sketch section → tree node), so a later sketch edit re-targets the same nodes rather than re-inferring from scratch?
14. **(2026-07-04) Sketch edits after growth:** when the user redraws a sketch section whose tree region has already been grown/realized, what happens to the existing material (re-map, regenerate, negotiate)?
15. **(2026-07-04) Form selection source:** where the selectable forms come from (a declared vessel library) — concretizes open point #8. (UI side settled: a palette of available forms; content side — what a stored form contains — still open.)
16. **(2026-07-04) Custom-form section vocabulary:** ~~what the sections in the Construct-Custom palette actually are~~ — **initial vocabulary v1 SET (user-approved 2026-07-04, BUILT in `Models/Sketch/FormSectionLibrary.cs` on wip/sketch-ui):** Section (neutral, nestable), Introduction, Statement, Contrast, Return (restates a label, literal/varied), Transition, Closing — each with a relative-weight default (proportional intent, not duration) and an Initial/Medial/Terminal/Connective category mirroring the chant palette colors. Revise from real sketching experience. *Still open within this point:* how dropping/arranging sections expresses a form (awaits the nested timeline).
17. **(2026-07-04) Saving custom forms:** can a constructed custom form be named and saved back into the forms palette (a self-extending vessel library)? Feels like it wants to be true; not yet decided.
18. **(2026-07-04) Subcategory vocabularies (idiom set + declaration now SETTLED).** *Settled 2026-07-04:* idiom **library v1 = Modal · Tonal · Gamelan-stub** ("three" = concurrency cap, not library size); declaration is **inherited from initialization** (which strictly precedes the sketch), so the palette is **idiom-determined**, idiom priority **defaults to the global init hierarchy with a per-division override** (effective = nearest-ancestor override else global default; re-ranks only declared idioms), a division's idiom is settled **by construction**, and overlap = co-placement under priority-as-constraint (all in Decisions locked). *Still open within this point:* (a) *Modal simplified/revised 2026-07-04:* the Modal annotation case is a **hand-written (piano-roll) or imported** chant (chant can be created by hand in the system, not only imported), marked with a **small set of phrase marks inserted into the MIDI** — **openings, medial cadences, final cadences, participatory-tone cadences** — **not** a parameterized sub-style system; generator-built chant is fixed/regenerated in the generator and bypasses it. Needs a **MIDI-insertable mark object** — one case of the **zero-duration contextualizing-event** support the user is building into the piano roll **next** (design thread paused pending that). Tonal deferred (too big for now). Gamelan stubbed; (b) with **2–3 idioms declared**, how the sketch presents **multiple idiom palettes** at once and whether overlap is authored purely by co-placement or needs an explicit affordance; (c) *cascade SETTLED (2026-07-04):* an override **inherits quietly upward through the branch** to all children/grandchildren until a division further up supersedes it (nearest override below wins), surfaced by an **illuminate-when-overridden button** in each division's properties control that is also the set-override entry point. *Restriction SETTLED (2026-07-04):* **no trunk restriction** — override-setting is **enabled at all levels by default** (buttons up the whole tree, editable everywhere; the earlier near-trunk lean was reversed as potentially advantageous), to be **pruned later from real building experience** if it proves problematic. **Point #18c is now fully settled.**
19. **(2026-07-04) Idiom-specific initialization affordances:** what each idiom offers at initialization and how the **Composition Initialization Dialog reconfigures per declared idiom** — the notation/staff system (diatonic staves for the diatonic idiom, Kepatihan for gamelan) and the shape of the voice palette. The current diatonic-staff assumption is the special case to generalize.
20. **(2026-07-04) Abstract→specified voice transform + conflict notification:** the concrete representation of an **abstract voice** (clef + ambitus/tessitura, no instrument) vs. a **fully specified** one (instrument + its constraints); how the **finalization transform** assigns instruments to abstract voices **under their constraints**; and how **conflicts with instrument constraints** are detected and **surfaced to the composer**. **Conflict-notification routing is a switch (at least for a while)** — not hard-wired to the Inspector log; the composer can choose where conflicts are reported. Resolution stays with the composer. See ISS-092.
21. **(2026-07-10) Sibling-seam continuity:** SETTLED (user, 2026-07-10; record cleaned the same day after a transcription mishap, and the default-allotment formula explicitly confirmed by the user after the cleanup). Adjacent children redraw their segments independently; two controls govern how a child's redraw behaves at the seam where it leaves its inherited segment:
    - **Seam-deviation dial, range [0, 10].** Applies to the **initial-deviation region** — from where the child's curve first leaves the inherited curve to where it stabilizes (user-defined 2026-07-10). The dial caps the **area** of that initial deviation as a multiple of its **default allotment**: **default allotment (dial = 1.0) = the portion of the child's total deviation budget that falls within the initial-deviation region** — its pro-rata share, ∫ D(t) over the region (USER-CONFIRMED 2026-07-10; NOT budget ÷ region-width, which the garbled record briefly said — that quantity grows as the region shrinks, backwards from an allotment). Dial = 0 → the curve must be followed as given in that region (the epsilon any real construction needs is acknowledged and not modeled at this layer). Dial > 1 → the default allotment multiplied by the dial value. **A scaling may later be attached to the dial** — to be decided after trying it out (user: record here, deliberately NOT an issue).
    - **Integral-vs-pointwise: resolved by the definition.** The dial is an **area cap** over the initial-deviation region; the pointwise ceiling everywhere remains D(t)'s job (§10 rule 3). Two caps, two roles — the earlier "integral or pointwise?" sub-question dissolves.
    - **Compensation checkbox.** When ON, a deviation at the child's start must be approximately compensated by a **contrary deviation at the end of the child's span** — **same-area mirror; the counter-deviation need only share the initial deviation's basic shape, not follow it** (a starting spike is answered by an ending spike of equal area; width and height may differ). The counter-deviation is **free** — it does not count against the deviation budget — but it can never instantaneously exceed the partition's D(t), and it **IS constrained by local smoothing** (first ruled exempt, reversed by the user the same day: smoothing applies to all deviation shape). *Note (derived in cleanup, consistent with §10):* integral conservation already forces every deviation to be offset somewhere in the child's span; the checkbox **localizes** that offset at the span's end as a recognizable mirror — hence "free," since the offset is already owed.
    - **Authoring locus** for the dial and checkbox rides with open point #22 (same question as D(t) and the smoothing window: root-set or per-node overridable).
22. **(2026-07-10) Authoring locus of D(t) and the smoothing window:** SETTLED (user, 2026-07-10). **Set at the root, overridable at any node for its own subtree** — the shape of the idiom-hierarchy override: an override set at a division governs everything above it toward the surface until a division further up supersedes it, so the effective value at any division = the nearest setting below it (toward the root), else the root default. Applies to the whole refinement parameter set: **D(t), the smoothing window, and the #21 seam-deviation dial + compensation checkbox**.
23. **(2026-07-10) Deviation envelope vs the §8 tolerance band:** SETTLED provisionally (user delegated the call 2026-07-10 — "make your best guess; if it doesn't work, we'll figure something else out"). **Two distinct parameters sharing one representation.** The shared representation is a **band object** — a reference curve plus time-varying widths (offsets above/below; the symmetric |δ| ≤ D(t) case is a band with equal offsets). Instance 1: the **§10 deviation envelope** — parent↔child refinement room, checked at redraw time inside the expression tree. Instance 2: the **§8 tolerance band** — region↔sheaf negotiating room, exercised during §7 bounded negotiation. Kept distinct because the two freedoms must be tunable independently (tight refinement with generous realization tolerance, or the reverse) and they accumulate differently (per-level envelopes compound — ISS-104 — while the band is exercised once, at realization). Shared representation buys one authoring surface, one serialization, one inside-the-band check. Revisit if practice contradicts it.

---

## Note

When the model stabilises, `COMPOSITION_REGIONS.md` should be rewritten from scratch to match this, or replaced by this file.

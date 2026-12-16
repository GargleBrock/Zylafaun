# Idiom / Form / Surface — Compositional Ordering Model

**Status:** DESIGN ONLY — no code. This file records the ontology settled in discussion and is the durable handoff artifact.
**Started:** 2026-07-01
**Revised:** 2026-07-01 — *forward-only correction*: the machine never infers idiom or form from surface material (see §0, §6). The earlier "start from a seed with idiom/form inferred" proposal is retired.
**Supersedes:** the **ontology** of both `COMPOSITION_REGIONS.md` and `AESTHETIC_REGIONS_MODEL.md`. Their still-valid *machinery* (fixity/remainder-growth, fuzziness-as-tolerance, negotiation/backtracking over the blackboard `Defer/Fail` path) is **absorbed and re-seated** below, not discarded — but narrowed where those files assumed capabilities the system does not have. The term **Region**, overloaded across those two files (structural block in one, aesthetic goal in the other), is retired at the top level pending naming cleanup (open point #7).

**Guard for the implementer:** do **not** begin code. Open point #1 (whether the existing sheaf/abstraction tree already carries a slot/role notion) gates build cost and must be settled against the actual types in `Models/Abstraction.cs` before any plan is approved.

---

## 0. The ordering (the spine)

Composition is specified in a fixed, **forward-only** order:

1. **Idiom** — declared first.
2. **Form** — selected, or authored, *within* the declared idiom.
3. **Surface** — the concrete detail realized to satisfy the form's slot contracts and the composer's intent.

The dependency runs `Surface → Form → Idiom`; specification runs the reverse, and runs it **in one direction only**.

**The order is forward-only for the machine.** The system **never infers idiom or form from surface material.** It receives the idiom **declared** and the form **selected or authored**, and only then admits surface. A composer who chooses to begin from a fragment must **themselves** fix the idiom and determine the form before handing them to the machine. That reverse work — analysing a seed to recover its idiom and latent form — is a **human activity, categorically outside the system's competence.** It is not, and will not be, a system capability.

**Surface material: filler, never driver.** Supplying a seed, motif, or external grid *as material to be seated in the slots of an already-declared form* is allowed and expected (step 3). Supplying surface material *so that the machine may derive the idiom or form from it* is forbidden. Seeds **animate declared slots**; they do **not generate** idiom or form. (This preserves v2's "seeds animate the vessel's slots" and discards only v2's "analyse a seed to infer deep structure.")

---

## 1. The four axes

These four are **orthogonal** and were previously fused. Keeping them apart is the whole correction.

| Axis | What it fixes | Ranges over | Prior treatment |
|---|---|---|---|
| **Idiom** | the admitted events and the rules governing their selection/order | tonal CPP, a modal system, a gamelan colotomic/tuning system, integral serialism, … | conflated with pitch-space, and with form |
| **Form** | constituent-structure: topology + slots + obligations | many forms per idiom; also user-authored | smeared across grouping + junctions (v1); demoted to the "vessel" given and never made first-class (v2) |
| **Form-provenance** | whether the form is self-answering or supplied from outside the music | autonomous vs. externally-imposed | half-seen as *skeleton* / *vessel* givens (v2) |
| **Register** | a manner/costume within an idiom | learned style, *stile antico*, … | absent |

### 1.1 Idiom

> An **idiom** is a set of aural events in time whose element-selection and order are determined by a set of rules — more generally, **preference rules**. That admitted event-set together with those rules *constitutes* the idiom.

Consequences:

- **More general than pitch-space.** An idiom need not be pitched. The definition is event-and-rule based; pitch is one possible substrate, not a requirement.
- The idiom **defines legality.** Whatever a form's slot contract later accepts as a filler is accepted *in the idiom's terms*. What "cadence," "tension," "resolution," "stability" mean — or whether such notions apply at all — is fixed here.
- **GTTM is bound to a single idiom** (common-practice tonality) and therefore **cannot** be the universal deep layer. Prolongational reduction presupposes the tonal pitch-hierarchy; a *gongan* has no tonal tension to reduce *to*. This is the foundation crack in `COMPOSITION_REGIONS.md` (which itself concedes GTTM applies strictly only to the Classical period). GTTM is retained **as the rule-set of the tonal idiom**, not as a system-wide deep grammar.

**Load-bearing case (idiom ⊥ form).** A Beethoven symphony, a Beethoven mass, and *Fidelio* are **one idiom** — Beethoven's tonal language runs continuously through all three. They differ in **form** and in **form-provenance**, not in idiom. This is the proof that the two axes are independent: one idiom hosts sonata, fugue, rondo, variation, liturgical-sectional, and operatic-number forms alike.

### 1.2 Form

> A **form** is a typed constituent-structure: a **topology**, a set of functional **slots**, and a set of **inter-slot obligations**. Each slot advertises a **realization contract** — what surface material may fill it, under what constraints, stated in the idiom's terms.

- Forms range **freely within** an idiom; the idiom carries a **repertoire of recognized forms**, and the composer may declare a **bespoke** form (first-class, validated against the idiom — open point #5).
- The deep↔surface "integration" that both prior files struggled to build **dissolves into per-slot binding**: a cadence-motif binds to a cadence-slot under that slot's contract; a gong-stroke binds to a cycle-boundary slot. There is **no global glue**. Each seam is typed and local.

### 1.3 Form-provenance

Whether a form is:

- **Autonomous** — answers only to itself (sonata logic). Or
- **Externally-imposed** — its topology and slots are supplied by a **non-musical structure**: liturgical text, dramatic action, choreography, verse.

A mass's top-level form **is** the Ordinary (Kyrie–Gloria–Credo–Sanctus–Agnus: the sections, their order, proportion, and affect are handed over). An opera's is the drama; a ballet's is the choreography. When form is imposed, the **external structure is the topology-and-slot source**, and the idiom governs only what fills the slots.

Provenance does **not** breach the ordering, and does **not** reintroduce inference. Idiom is still declared first; step 2 (form selection) becomes *"adopt this external structure as the form"* — the human **supplies** it; the machine does not derive it. This is the precise home for **"the surface features often brought to the process"** — melodies, dance-rhythms, textual accents. They are not glued to a monolith; they are **seated in slots whose shape came from outside the music**. This subsumes v2's *skeleton* (surface-grid given, i.e. an externally-imposed form) and *vessel* (a supplied form).

### 1.4 Register

A **register** is a stratum *within* an idiom — a manner or costume (the learned style, *stile antico*) that **gestures toward another idiom without leaving the current one**: the strict-counterpoint stratum of a mass, the Dorian-tinted *Et incarnatus*. It is **not** a form and **not** an idiom.

The engine must be able to tell a genuine instance of idiom X from **idiom Y wearing X's costume** — surfaces can be near-identical while the governing rule-sets differ. Flagged, subordinate (open point #4).

---

## 2. The engine manipulates only the meta-schema

The engine is idiom-neutral because it only ever handles the **meta-schema**: the idiom-interface, topology, slots, obligations, contracts, provenance, and fixity. **Idiom modules supply the vocabularies** — what a slot means, what obligations hold, what counts as a legal filler.

This is the modularity already trusted elsewhere in Zylafaun: a **form-instance is to the meta-schema what an NRules rule-set is to the blackboard engine**. Each idiom is written **once** as a rule-set plus a form repertoire, rather than re-deriving segmentation and boundary logic per idiom.

---

## 3. Topology is a parameter, not an assumption

Both prior files silently assumed linear-sequential structure (inherited, reasonably, from Modal Chant, which is linear-functional: initium → tenor → mediatio → terminatio). That is the **special case**, not the universal shape. Topology is declared per form. Minimum inventory:

| Topology | Description | Exemplars |
|---|---|---|
| **sequential** | ordered, non-recurring constituents | chant; sonata exposition → dev → recap |
| **cyclic** | a repeating frame with structural points at proportional positions | *gongan* (colotomic strokes); passacaglia ground; isorhythmic *talea* |
| **subdivisive / recursive** | proportional nesting of the frame | nested colotomic levels; hypermeter |
| **stratified** | simultaneous elaboration layers over one skeleton | *balungan* realizations across *irama*; cantus-firmus texture |

**Junctions dissolve into form.** A *gongan*'s boundary elision (last stroke = first) **falls out of the cyclic topology** — it is not a "junction node." A sonata bridge is a **form-mandated transition slot**, not a boundary object. Most of v1's junction / elision / segue apparatus is therefore absorbed into form and need not be authored as separate structural nodes. (Genuine external-content joining — MIDI/voice-channel drop-in — remains a distinct main-tree concern, as v2 already held.)

---

## 3.5 Trees, lateral trees, and cross-influence

Topology (§3) describes the shape of **one** tree. Concurrency — more than one thing happening at once — is governed by a separate, prior rule about what may share a tree at all.

### 3.5.1 The consistent-division rule

> A **single tree must divide time consistently.** All of its abstractions partition the same time-span coherently. The moment two abstractions **evolve inconsistently relative to each other**, they cannot inhabit one tree — they split off into a **lateral tree**.

This makes the test for concurrency **not** "is it simultaneous?" but **"do the strands divide time consistently?"** That blade sorts all concurrency into two cases, and dissolves the "stratified" topology of §3 into them:

- **Consistent co-division → within-tree strata.** Several surfaces that share the same temporal division (note-against-note, homophony, realizations locked to the skeleton's divisions) stay in **one tree**: one division, multiple surfaces per node. This is the legal "one span, many realizations" case — legal *precisely because* the division is consistent. No lateral tree, no negotiation needed.
- **Inconsistent co-evolution → lateral trees.** Surfaces whose divisions drift apart (florid heterophony, independent rhythmic strata, genuine polyphonic independence) **must** become separate **lateral trees**.

The structural tree is therefore **general multi-voice**: a set of mutually-aware lateral trees, one per independently-evolving strand. Monody is the single-tree special case — and is all that has been built so far, because chant is monody. Counterpoint is where the multi-tree case stops being hypothetical: two voices are two lateral trees.

### 3.5.2 Cross-influence: obligations (static) vs. negotiation (dynamic)

Lateral trees are **mutually aware, because they influence each other.** That cross-influence is represented in **two distinct layers that must not be collapsed into one:**

1. **Cross-influence rules = inter-tree obligations (static, idiom-supplied).** The *rules* of how voices constrain one another — species-counterpoint constraints, no parallel fifths/octaves, cadence alignment, permissible dissonance treatment — are **inter-tree obligations**: the §1.2 inter-slot obligations **promoted to inter-*tree*** obligations. They live in the **idiom**, are authored once per idiom, and state *what* legal co-evolution is.
2. **Cross-influence resolution = blackboard negotiation (dynamic).** *Satisfying* those obligations at generation time is **negotiation over the blackboard** between the trees' per-tree goal stacks (§5): each tree posts its commitments/needs; conflicts surface as `Push/Defer/Fail`; least-bad compromise is kept and logged; give-up escalates parent → root → user. This is the §5 machinery applied **one level up** — between lateral trees rather than within one tree's slots.

**The rule that must survive into code:** *"the blackboard handles cross-influence"* is true only of layer 2. The **rules** of cross-influence are idiom-supplied obligations and do **not** live in the blackboard. Do not let "the blackboard handles it" absorb the obligation layer, or the counterpoint rules lose their home. The blackboard is the **venue** where cross-influence is negotiated; the idiom is the **source** of what is being negotiated.

**Sealed-boundary discipline preserved.** Lateral trees never reach inside one another; they interact **only through the blackboard** — the same discipline by which the blackboard commissions and judges sealed generators, applied at the tree level. And the cheap case stays cheap: consistent co-division needs **no** blackboard negotiation, because a shared division is not a conflict to resolve.

---

## 4. Seams are contracts

The two seams that both prior files tried to bridge with bespoke machinery are, under this model, the **same mechanism** at two faces of a slot:

- **Idiom ↔ Form.** A slot's realization contract expresses its acceptance criteria **in the idiom's rule-set**. This is the concrete idiom/form seam (open point #3).
- **Form ↔ Surface.** Step-3 surface material is admitted **iff** it satisfies the contract of the slot it is offered to. Rejection, negotiation, and give-up run over these contracts (see §5).

No monolithic deep→surface bridge exists to be built. There are only typed, local slot contracts.

---

## 4.5 Interactive configuration and resource-drop (the working loop)

The spine of §0 describes the *ordering*; this section describes the **interactive workflow** that walks it. It is the model's happy path.

1. **Declare idiom.** The user selects an idiom.
2. **Select/configure form, interactively, with the idiom's heuristics.** The user selects or authors a form and configures its spans, driven throughout by the idiom's rule-set (§2 vocabularies; §1.1 legality). The configuration UI is an idiom module surfacing its own heuristics.
3. **Drop material into spans as resources.** Once spans exist, the user **or the system** may drop musical ideas — motifs, rhythms, fragments — into spans, where they are held as **span-attached resources**.

### 4.5.1 Per-span heterogeneous specification depth (the stub state)

Specification need **not** proceed to uniform depth. **Different spans may be specified to different levels**, and any span may be left as a **stub** — declared and typed (it exists, it has a contract) but not yet realized — **for completion later**.

This is the composition-model face of an already-locked project invariant: **incomplete trees must be saveable** (multi-day workflow). A tree with stub spans is **valid and persistable**. Stub-ness is stronger than §5's fuzziness: fuzziness is *a range within a specified span*; a stub is *a declared-but-unrealized span*. Both coexist — a span may be present-but-stubbed, or present-and-fuzzy, or hard-pinned.

### 4.5.2 Dropped material is a span-attached resource, not yet surface

A dropped motif/rhythm/idea **exists as a specific resource bound to the span**, with its own identity — **distinct from** the eventual surface that will realize the span. The resource is a **given** (§5 fixity, §8.8 attachment); the surface is what the machine grows around/from it under the span's contract. Realization consumes the resource **into** the span; it does not erase the resource's identity as the given that seeded it.

This is the concrete answer to open point #8's "how does a given attach to a slot": **as a named resource held at the span, at a stated fixity.**

### 4.5.3 System-side drop is span-filling, never structure-inventing (§0 guard restated)

When "the **system** drops a resource into a span," that means the system **realizes or proposes material into an already-declared span, under that span's contract** — nothing more. The system may generate surface, and may propose/commission a resource, but it does so **into an existing slot**. It must **never** invent structure to hold material, nor infer idiom or form from material it drops. That reverse direction remains a human activity outside the system (§0, §6). The tripwire: *system drops = fill a declared slot; system must not = create a slot to fit a fragment.*

---

## 5. Retained machinery from `AESTHETIC_REGIONS_MODEL.md` (re-seated and narrowed)

The following survive the reframe and are **re-pointed at slots/contracts** rather than at "regions":

- **Fixity and remainder-growth**, *narrowed*: the composer may fix material — a slot constraint, a motif, an external grid — at varying **fixity** (immovable / bendable) **within the declared idiom and form**, and the machine grows the unfixed remainder to satisfy the form's contracts. **Retained:** the fixity concept and remainder-growth. **Retired:** v2's claims that *no growth direction is privileged* and that *direction is opportunistic* — the order is forward-only (§0), and givens are fillers within a declared form, never drivers of idiom or form.
- **Fuzziness-as-tolerance**, both temporal (a span not yet hard-pinned) and satisfaction-level (a contract's acceptance is a *range*, not a point). The negotiating room *is* the fuzziness.
- **Negotiation / backtracking** over the blackboard goal stack: a round = `Push/Defer`; boundary = `Defer → Fail`; give-up = `Fail` escalates to parent → root → user; least-bad compromise kept and logged; per-session compromise count with a tunable advisory threshold. **Now operates over slot-contract satisfaction**, not "region intent."
- The **affect layer** (v2's misnamed "aesthetic Region"): **retained but renamed and demoted to a cross-cutting bias overlay** — orthogonal to idiom/form/surface, biasing slot-filling and surface realization. It is neither a Region nor a form (open point #6).

---

## 6. Superseded framings (audit trail)

Recorded so the reasoning is not re-litigated:

- **Machine-side inference of idiom or form** (v2's *"deep structure inferred from a seed"*, and its *"available from any starting point"* / *"no direction privileged"* / *"opportunistic direction"* claims) — **retired.** The machine never infers idiom or form from surface. Any such reverse-engineering is a human task performed **before** the machine is engaged. Surface givens are consumed **into** declared slots; they are never analysed **to produce** idiom or form.
- **"Deep structure is idiom-kinded"** (loose phrasing from early in this discussion) — **corrected** to: *idiom and form are orthogonal.* There is no per-idiom "kind of deepness"; there is one idiom axis and one form axis, and the tonal-vs-gamelan difference lives on the **idiom** axis.
- **GTTM as the system-wide deep grammar** (v1) — retired; GTTM is the rule-set of *one* idiom.
- **"Region" as a structural block** (v1) / **as an aesthetic goal** (v2) — the overloaded term is retired at top level.
- **A single privileged growth direction, root→leaf, deep-first** (v1) — retired; replaced by the idiom→form→surface **forward-only** order, which is not "deep-first" in GTTM's sense.
- **Affect-first hard gate** — v2 §5's *"decide the feeling before generating the notes"* contradicts v2 §0 and its own seed entry. **Resolved to advisory**, consistent with *"playground, not enforcer."*

---

## 7. Locked

- The specification order **Idiom → Form → Surface**, **forward-only for the machine** (§0).
- **No machine inference of idiom or form from surface.** The reverse direction — recovering idiom or latent form from a fragment — is a **human activity, outside the system** (§0, §6).
- **Surface material is a slot-filler, never a driver** of idiom or form (§0).
- The idiom definition (§1.1): admitted event-set + governing (preference) rules; more general than pitch-space.
- **Idiom ⊥ Form**, established by the Beethoven symphony/mass/opera case.
- **Form** = topology + slots + inter-slot obligations, each slot bearing an idiom-termed realization contract (§1.2).
- **Form-provenance** (autonomous vs. externally-imposed) as a property of the form chosen at step 2; imposed provenance is **supplied by the human** and is the seat of "surface brought to the process" (§1.3).
- **Register** as a within-idiom stratum, distinct from both idiom and form (§1.4).
- **Topology is a per-form parameter**; the sequential shape is a special case; junction/segue apparatus dissolves into form (§3).
- **The consistent-division rule** (§3.5): one tree divides time consistently; inconsistent co-evolution splits into **lateral trees**. Concurrency sorts by *"do the strands divide time consistently?"* — consistent co-division = within-tree strata; inconsistent co-evolution = lateral trees. "Stratified topology" dissolves into these two cases. Monody is the single-tree special case.
- **Cross-influence is two layers, not one** (§3.5.2): the **rules** are **inter-tree obligations** (static, idiom-supplied); the **resolution** is **blackboard negotiation** (dynamic, per-tree goal stacks). "The blackboard handles cross-influence" applies **only** to the resolution layer — the obligation layer lives in the idiom and must not be absorbed into the blackboard. Lateral trees interact **only through the blackboard** (sealed-boundary discipline, one level up).
- **The interactive working loop** (§4.5): declare idiom → configure form/spans with the idiom's heuristics → drop material into spans as resources. **Per-span heterogeneous specification depth**, including the **stub** state (declared-but-unrealized), with incomplete trees **saveable**. **Dropped material = a span-attached resource** with its own identity, distinct from realized surface. **System-side drop fills a declared span; it never invents structure** and never infers idiom/form from material (§0 guard).
- The engine manipulates only the **meta-schema**; idiom modules supply vocabularies (§2).
- **Structure provenance is binary (2026-07-04).** A consumed asset's structural divisions come either **fixed by its generator** (generator-backed material — **ModalChant is the first case, and the first exception** to the sketch's build-and-annotate flow: intonatio/recitation/mediatio/terminatio and the phrase types arrive baked in) **or hand-annotated by the user** (non-generator material — imported MIDI or any raw surface — whose divisions the user must mark by hand before it can be consumed). The machine **never infers structural divisions from surface** (restates §0). The idiom refinement vocabularies (`AESTHETIC_REGIONS_MODEL.md` #18a) are the **hand-annotation menus** for the non-generator case.
- Retained-and-narrowed machinery per §5.

---

## 8. Open points still to settle

1. **Existing slot/role notion (highest priority).** *Partly resolved (2026-07-01):* the abstraction tree carries **no explicit slot/role type**, but the slot/role notion was **one of the motivations** for the tree structure, and ModalChant is a worked instance of the tree used that way (initium → tenor → mediatio → terminatio are functional slots in a sequential topology) — even though ModalChant does not use sheaves. So the slot notion is **latent-but-unnamed**, living at the **tree** level above the sheaf machinery. The work is to make it **first-class and explicit**, not to invent it; a form-instance is closer to a **re-typing of existing structure** than to new scaffolding. Still requires reading the actual types in `Models/Abstraction.cs` before a plan is approved, to confirm the re-typing surface.
2. **Stratified topology vs. the blackboard.** *Resolved (2026-07-01) — see §3.5.* The framing was wrong: there is no "one-span-one-realization" violation to patch. Concurrency is governed by the **consistent-division rule** — consistent co-division stays as **within-tree strata**; inconsistent co-evolution splits into **mutually-aware lateral trees**. "Stratified topology" dissolves into these two cases. Cross-influence between lateral trees is represented in two layers: **inter-tree obligations** (static, idiom-supplied — the rules) and **blackboard negotiation** (dynamic — the resolution). The successor open question (below) is #9. **This resolution must be carried into code.**
3. **Contract representation.** How a slot's acceptance criteria are expressed **in an idiom's rule-set** — the concrete idiom↔form seam.
4. **Register detection.** How the engine distinguishes idiom-X-in-Y-costume from genuine idiom Y. Deferred.
5. **Custom-form authoring.** How a composer declares a bespoke topology + slots + obligations, and how it **validates** against the declared idiom.
6. **Affect overlay.** Final name; and whether the bias applies at form-selection, at surface-realization, or both. Fold in the resolved advisory-gate (§6).
7. **Naming cleanup.** Retire or re-scope "Region." Fix terms for a **form-instance**, a **slot**, a **contract**, and the **affect overlay**.
8. **Given/fixity data-model.** *Direction set by §4.5.2:* a given attaches to a span **as a named resource held at that span, at a stated fixity**, distinct in identity from the surface that later realizes the span. Still to settle: the concrete representation of **fixity** (immovable / bendable) on the resource; how "grow the unfixed remainder" is bounded; and how a **stub** span (declared, unrealized — §4.5.1) is typed and persisted so incomplete trees remain saveable. (Distinct from #1: #1 asks whether slots already exist in code; this asks how declared givens attach to them.)
9. **Inter-tree obligation representation (successor to #2).** How an idiom expresses its **inter-tree obligations** (the static cross-influence rules — species constraints, parallel-motion bans, cadence alignment), and how per-tree goal stacks **post to and negotiate over the blackboard** to satisfy them. The counterpoint work (ISS-082 technique-evaluator) is the first concrete instance of adjudicating cross-tree influence and is the natural probe. Also: how consistent-co-division strata (the cheap, no-negotiation case) are represented **within** one tree.

---

## Note

When this model stabilises, `COMPOSITION_REGIONS.md` and `AESTHETIC_REGIONS_MODEL.md` should be **replaced** by this file (the former outright; the latter after its retained-and-narrowed machinery, §5, is confirmed to be faithfully carried here).

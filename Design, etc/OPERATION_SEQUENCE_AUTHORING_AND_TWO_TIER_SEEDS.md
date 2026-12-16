# Operation-Sequence Authoring Layer & Two-Tier Seed Model

Status: DESIGN RATIFIED 2026-07-14. NOTHING BUILT. This document is the reference for
two decisions; any build that touches operation authoring, generator seeding, or
rule-arbitration order must conform to it (see §6, Implementation obligations).
Tracked as ISS-110 in `ISSUES.md`.

## 1. Scope

Two separable design decisions, resolved together:

1. How users compose operation sequences without touching code.
2. How determinism/reproducibility work across the generator and arbitration tiers,
   and how that yields a variation-browsing feature.

## 2. Tier distinction (prerequisite)

- **Generators**: leaf-level, note/surface-producing. Must be pure functions of
  `(state, params, seeded PRNG)`. No hidden inputs (existing rule — no
  `DateTime.Now`, no unseeded `new Random()`, etc.).
- **Blackboard-engaging processes**: higher-level; they post goals/facts to the
  rule coordinator's working memory. Conflict resolution (priority/salience, agenda
  strategy) decides what fires and in what order. Eventually bottoms out in
  generator calls.

  The coordinator this refers to is the one ruled in ISS-098: rules as first-class
  objects (condition predicate + action + priority) over a small in-house
  deterministic agenda loop, with NRules as the designated replacement engine if
  fact volume or truth-maintenance complexity ever outgrows the in-house loop
  (the NRules package itself was removed 2026-07-07). The seed model in §4 applies
  to whichever engine is in place.

These are different tiers with different determinism obligations. Do not conflate
them.

## 3. User-facing authoring layer

**Not a DSL.** No parser, no interpreter, no separate grammar/type system.

- **Closed operation table**: `Expand`, `Cadence`, `Sequence`, `Ornament`, etc. —
  existing typed C# methods / rule-triggering calls. The table of available
  operations is closed in the same sense the ZySymbol vocabulary is closed: adding
  an operation means editing code and recompiling, never runtime definition.
- **Sequence = data, not code**: a JSON/YAML list of `{ op, params }` entries in
  order. Deserialized, not parsed as a language.
- **Dispatch = lookup table**, not evaluation: a `Dictionary<string, Action<...>>`
  or equivalent. An unknown op is a lookup failure, not a syntax error. Safe by
  construction.
- **UI = reorderable node/chain composer** (WPF), consistent with the existing
  Organum Selector precedent. JSON is the serialization target underneath, not the
  user-facing surface.

Rationale for rejecting a general expression/command language at this tier: each
operation is a single-shot dispatch, and there is no recurring control-flow pattern
here for a language to abstract — a DSL would wrap each operation 1:1 with no
abstraction payoff.

**Reach of this decision (ruled 2026-07-14):** the focused-idiom design thread had
contemplated attributes carrying interpreter code for its low-frequency, high-level
operations (machinery selection, conditional parameter binding). That is
**rejected**. Where such an operation is needed, it is authored with this same
system — a `{ op, params }` sequence over the closed operation table, dispatched by
lookup. No interpreter of attribute contents exists anywhere.

Two further rulings (2026-07-14):

- **The execution-frequency boundary — what it protects (clarified 2026-07-14):**
  the thing that must stay at composition/division scale is execution of the
  operation sequence itself. A sequence never *makes per-note decisions* —
  dispatching data-driven operations once per note would slow processing to an
  impossible speed. A sequence is, however, **expected to invoke per-note
  machinery and supply its parameters** (as valued attributes): the sequence runs
  a few times per composition, and the compiled machinery it configures then does
  the note-level work at full speed. Parameter values flowing into per-note
  machinery is the intended use, not a violation. This boundary is a
  recommendation to authors, not an enforced gate — the system builds no blocking
  machinery.
- **The operation vocabulary is developed as needed.** Operations are added to the
  closed table (code edit + recompile) when a real need appears; there is no
  upfront vocabulary-design step.

## 4. Two-tier seed model

Two independent seed points, both stored per generated output (not collapsed into
one composite seed):

| Seed | Governs | Fix this, vary the other → |
|---|---|---|
| Generator seed | surface note-level content | same structural decisions, different note-level content ("different take") |
| Arbitration tie-break seed | which rule fires among equal-priority ties | identical surface except at genuine tie points; structurally a near sibling ("more like this") |

- Vary both → effectively an unrelated new generation.
- **Default mode: fresh entropy on both seeds, every run.** The user never sets a
  seed by hand.
- Both seeds are captured **after the fact** on every generation, enabling:
  - **Pin**: reproduce a specific past output exactly (debugging, "keep this one").
  - **Nearby variation**: fix one seed, re-roll the other, to browse closely
    related alternatives.

## 5. Determinism scope clarification

The existing "stored PRNG seed for replay determinism" requirement (the ISS-037
invariant: seed derivation keyed on structural position, seeded RNG threaded
through every generation stage) applies at the **generator** tier as previously
specified. It does **not** extend to arbitration/tie-break order by default —
tie-breaking among equal-priority rules is allowed to be nondeterministic (fresh
entropy) unless the arbitration seed is explicitly pinned via the
capture-after-the-fact mechanism in §4.

Net effect: "identical seeds ⇒ identical output" still holds, but now requires
**both** seeds to be identical, not just the generator seed. This is not a silent
divergence from the existing principle — the principle's scope is now explicit
rather than assumed.

## 6. Implementation obligations

Any build on this design must honor all of the following:

1. **Two stored seeds per output.** Every generated output records its generator
   seed and its arbitration seed as two separate values in whatever store holds
   the output's recipe (as `GlobalMelodyAssets.json` holds recipe+seed today).
   Never combine them into one composite value.
2. **The arbitration tie-break draws only from a PRNG seeded by the arbitration
   seed.** "Allowed to be nondeterministic" in §5 means a fresh arbitration seed
   per run — it never means unseeded randomness inside the agenda loop. Given a
   fixed arbitration seed, the fire order must replay exactly; otherwise Pin
   cannot work. All the ISS-037/ISS-038 rules against hidden randomness
   (`Random.Shared`, Guid-derived seeds, time, dictionary iteration order) apply
   inside the coordinator too.
3. **Generator purity is unchanged.** The generator tier keeps the existing
   invariant exactly as written; this design adds the second seed beside it, it
   relaxes nothing at the generator tier.
4. **Capture, don't ask.** Seeds are recorded after generation; no UI flow may
   require the user to enter a seed before generating. Pin and Nearby-variation
   are operations on an already-generated output's recorded seeds.
5. **Authoring stays data-shaped.** Operation sequences are serialized lists of
   `{ op, params }`; dispatch is a lookup table; the operation vocabulary is
   closed (code edit + recompile to extend). No parser, no interpreter, no
   expression language may be introduced at this tier — and not via
   operation-carrying attributes either (the focused-idiom interpreter-code idea
   is rejected; see §3).
6. **The authoring UI is a reorderable node/chain composer**, following the
   Organum Selector precedent; JSON stays underneath, never the surface the user
   edits.

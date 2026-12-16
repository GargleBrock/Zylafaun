# Note-Role and Provenance Design — Handoff to the Counterpoint Agent Studio thread

Written 2026-08-09 in the piano-roll tree (`Zylafaun-sketch`, branch
`wip/piano-roll`), where the design conversation happened and ruling **D124 with
four amendments** was recorded. This document is the complete summary for the ctp
thread (`Zylafaun-ctp`, branch `wip/counterpoint-agent-studio`), which has been
waiting on this data model to make better engine decisions.

**Authority:** D124 + amendments in THIS tree's `RULINGS.md` (they reach the ctp
tree at the next full merge; until then read them cross-tree at
`e:\ZylaphonX\Zylafaun-sketch\RULINGS.md`). This handoff summarizes; the ruling
text governs. Cite D124 by number in ctp documents — never copy its text (the
merge-collision rule).

---

## 1. What this is

A per-note record of the note's FUNCTION in its context — passing tone, part of a
cambiata, suspension preparation, cantizans close, figure statement, cell member —
collected from the engines that already compute it and throw it away, persisted
with the note, displayable (the Search Replay Audit display was the original
want), and readable by future composing and backtracking processes. The user's
direction throughout: enums wherever possible, not strings; and the data-model
design is done WITH him (his order, now in CLAUDE.md).

## 2. The ruled data model

**The role record** — one fixed-size `readonly record struct`, 8 bytes, held
directly on the note (no side table, no dictionary):

| bytes | field | state |
|---|---|---|
| 0 | Vocabulary discriminator: which describing vocabulary wrote the tag. 0 = untagged (every user-drawn / imported note). Identifies a VOCABULARY, not an idiom — chant and the counterpoint texture are two STYLES of ONE idiom, diatonic modality (his correction of record, D124.7) | RULED |
| 1 | Coarse role — DEFERRED (second amendment): reserved at 0 = Unspecified; a cross-vocabulary list is defined only when a genuinely vocabulary-blind consumer exists, members his to rule then | RULED (deferred) |
| 2 | Flags — reserved. Candidate bits, neither ruled: tag-suspect (user edited the note after tagging), guessed (tag written by analysis, not intent) | OPEN |
| 3–7 | Payload, recast per the discriminator through per-vocabulary typed accessor views (plain bytes, NO memory overlay / no LayoutKind.Explicit) | RULED (registries pending) |

Handling rules (first amendment): whole-value replacement only, never field
mutation; view-models unwrap the struct at any WPF binding boundary (binding a
struct boxes it, and two-way binding into a struct sub-field cannot work); no
`Nullable<T>` — discriminator 0 IS the untagged state.

**The provenance pair** — present only on a note that IS or DERIVES FROM a
source tone:

- **Source pointer**: a plain integer index into the embedded source's note
  list. It can be a bare index because the source is FROZEN (below).
- **Relation kind**: a byte enum naming the intended relation. Six members
  RATIFIED (append-only from here): `Identical`, `Rescaled`, `Transposed`,
  `Elaborated`, `ModifiedAtDeadEnd`, `Merged`.

**The frozen embedded source** (D124.2, his design): the source material — the
ORIGINAL chant — is copied INTO the composition and belongs to it, frozen by
construction (not reachable by the ordinary editing surfaces), never a reference
to a user asset that can be edited or deleted. Consequences:

- Downstream deviations become VISIBLE AS DATA: a note whose pitch or duration
  disagrees with its source note was modified (C23 dead-end tone modification,
  C12 rescaling) — no separate modification bookkeeping.
- **This answers the ctp LOOSE_ENDS question about original-vs-working chant
  authority.** THE CTP THREAD OWES: update that row citing D124.2.
- Source-layer tags can never go stale (frozen material).

**Scope of pointers** (D124, his answer 3): only where a note is or derives from
a source tone — cantus notes, imitation statements, paraphrase tones. The weaker
"written against given note X" relation every free note has STAYS IN THE ENGINE
GRIDS and is not surfaced by this structure.

**No duplication, no derivables**: a derived note never carries a copy of its
source's roles — consumers follow the pointer and read them once at the frozen
source. Nothing derivable on demand is stored (consonance class, mode
membership — recompute).

**Intent vs appearance** (discussed and accepted in conversation, not separately
ratified): persist decision-time INTENT (including concessions — a least-bad
unlicensed dissonance the search accepted is recorded as what the process meant);
derive current APPEARANCE by pure analysis when wanted; disagreement between them
is itself signal (the note was edited). Three writer classes of tags exist
(fourth amendment): generator-written and user-declared (both authoritative
intent) and system-guessed (analysis, lower trust).

**One-writer rule** (D124.1 context): a note's tag belongs to the vocabulary
that wrote the note. Counterpoint judgments ABOUT chant tones (what the
suspension strikes against, the phrase-final the cadence targets) live on the
free-voice notes' own tags or in the plan objects that already exist — never in
the chant note's slot.

## 3. What already changed in code — reaches ctp at the next merge

**The repercussion rule (D124 third amendment), BUILT on wip/piano-roll, commit
`da48157`.** His rule: "We keep all repercussions unless they are less than X."
Background: nobody had ever ruled the repercussion-merge question — the original
C12 build kept them with a [DESIGNER] flag "awaiting his ruling" (standing since
2026-08-03 in the ctp RULINGS), while the 2026-08-09 minim floor was fusing SOME
of them by accident, scale-factor-dependently.

- `CantusFirmusSemibreveNormalizer` pass 2 gains a run-forward preference: a
  sub-floor strike whose backward-absorption target holds a DIFFERENT pitch,
  while the next tone continues its own pitch contiguously, routes forward into
  its run. Strikes at or above the floor survive as repeated cantus tones; a
  whole sub-floor run fuses to one tone of its own pitch.
- **X is read as the minim** (the ruled cantus floor) — flagged, his to re-rule
  if a distinct or settable threshold was meant.
- The `EighthLevelChant` pin migrated (its old expectation was the wrong-pitch
  migration the rule eliminates, documented in-test); two new pins. Suite
  2672/2673, the red = ISS-131 exactly.
- The engine file was verified byte-identical to the ctp tip before the change;
  reconcile at the next full merge (the D108 precedent). **Florid outputs whose
  chant carries a sub-floor same-pitch adjacency CHANGE**; the audition rides
  the ctp varied-cantus row (0l).
- **THE CTP THREAD OWES:** record the C12 amendment for this in its own
  RULINGS.md, citing D124.3 — cite, never copy.

## 4. What the ctp thread can now build — the counterpoint side

**Capture point:** `TreatmentGrammarDissonanceJudge.AnalyzeCharges` computes,
per candidate, `TreatmentCharge(RuleId, BasePenalty, Detail)` — the full
dissonance-device identity — and DISCARDS it after the decision. That is the
decision-time capture site for intent tags. `Detail` (the human sentence) is
NEVER stored: it is regenerated at display time from the enum (the
`SubtypeName`/`DescribeMotion` pattern), so storage stays numeric and wording
can change without touching saved data.

**Drafted counterpoint payload registry** (bytes 3–7; awaiting his review):

1. `DissonanceRole` — None, PassingTone, NeighborTone, Cambiata, EscapeTone,
   Anticipation, Suspension76, Suspension43, Suspension23, Suspension98,
   Unlicensed. (`Unlicensed` is a legal output value — the search sometimes
   places the least-bad candidate; an audit display must be able to say so.)
2. `CadenceRole` — the EXISTING enum in `Cadences/CadencePlanning.cs`
   (Cantizans, Basizans, Altizans, StepClose) plus None.
3. `CadenceDevice` — the existing enum (None, Suspension).
4. `FigureKind` — the existing enum in `Figures/FigureVocabularyPlanning.cs`
   (Soggetto, HeadCell, TailCell, InteriorSegment) plus None.
5. `FigureVocabularyIndex` — index into the piece's own figure list.

**Known hazard for any enum conversion:** `ModalRuleKeys` is a static class of
~30 `const string` ids, and `CounterpointStyleAgentDto.RuleWeightValues` is a
`Dictionary<string,double>` keyed by those exact literal strings in every saved
agent's JSON. Converting the identifiers to an enum requires pinning the JSON
keys (the legacy-alias rule) or every stored agent's slider values break on
load.

**Display gap:** `ReplayStep` (`JointVoiceSearch/SearchReplayModel.cs`) has no
treatment field — only `FigureName`. Wiring the role record into the Search
Replay Audit readout is the original want that started this design.

**Provenance plumbing:** the mappings all exist momentarily and are discarded —
the C12 normalizer knows which source tones merged into each output note, the
imitation planner knows which chant tones its statements transpose, the C23 loop
knows which tone it modified. Capture must happen AT derivation time: the C12
merges and drops make the mapping unreconstructable from the note lists.
The main cost: provenance must survive `VoiceEvent` (a bare start/length/pitch
record with no identity field) → `PieceAssembler` → `ZyNote`. The chant side's
`ProgenitorLink` (note-level word link, stamped at assembly, serialized,
preserved by the normalizer) is the mechanism precedent.

**Merged capture note** (D124.3.5): the normalizer's fusion may emit a LATER
strike's `ZyNote` as the survivor (a run head routed forward lands in the second
strike's slot) — the provenance capture must record the run's FIRST source tone,
not the emitted head. Tied chains need no `Merged` relation: the frozen source's
own tie flags license the walk; the pointer takes the chain head, relation
`Rescaled`.

## 5. The chant side (context — not ctp's to build)

Capture points: `CellResolver` (cell members), `IdentityElaborators` /
`DuctusMelodyGenerator` (ornament tones + which member each decorates),
`RepercussionExpansion.Expand` (soundings from skeleton+count, ISS-078),
`ChantWordProjectionEngine` (recitation vs cadence function). Chant payload
registry undrafted; candidates fall out of those points (cell member / ornament
of cell member / recitation tone / repercussion sounding / final, mediatio
anchor, tenor) — his to rule.

Hand-drawn chant (fourth amendment): the creation tools gain a USER-INVOKED
checkbox list for declaring roles; an untagged hand-drawn chant stays legal and
is ANALYZED-AND-GUESSED where roles matter downstream.

## 6. OPEN — do not invent; his to rule

1. The "guessed" flag bit (distinguishing analysis from intent in the data) —
   recommended, unruled.
2. Cell-formula pointers for chant notes (the same source relation one level
   down) — lean no, unruled.
3. The chant payload registry members — candidates drafted, unruled.
4. The counterpoint payload registry — drafted above, awaiting his review.
5. The invalidation rule (user edit sets tag-suspect) — first build or
   deferred, unruled.
6. X, the repercussion threshold — read as the minim, his to re-rule.
7. The coarse-role byte stays 0 until a vocabulary-blind consumer exists.

## 7. Status, plainly

**NOTHING of the struct or the provenance machinery is built anywhere.** The
only code that exists is the repercussion rule (§3). The design is ruled to the
depth recorded above; the build order and its placement are the user's to give.
The full working state also lives in the per-machine memory file
`note-role-provenance-design.md` (sketch project memory).

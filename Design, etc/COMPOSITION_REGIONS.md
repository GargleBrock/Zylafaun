# Composition Regions

**Status:** Design sketch — incomplete; expand as decisions are made.  
**Last updated:** 2026-06-29

---

## What is a Region?

A **Region** is a fuzzy compositional block — a stretch of the composition that has its own musical character, intent, or identity. Top-level regions are direct children of the root composition node; the blackboard's sheaf and abstraction machinery operates within each Region to realise it as surface content.

"Fuzzy" is intentional: a region does not require hard, pre-committed time boundaries at creation time. Its extent may be approximate, emergent, or partially determined by what neighbouring regions (and their junction nodes) eventually resolve to.

---

## Theoretical Basis

Zylafaun's tonal composition architecture is grounded in Lerdahl and Jackendoff's *A Generative Theory of Tonal Music* (GTTM, 1983). This is not a loose analogy — the structural choices in this design, and in the broader architecture of the blackboard and composition tree, are intended to honour GTTM's formal framework for tonal adjacent systems GTTM's only apply strictly to the Classical perod.

### Relevant GTTM components

**Grouping structure** is the most direct theoretical ancestor of Regions. GTTM grouping defines how a listener perceives music as hierarchically nested groups — from individual motives up to sections and whole movements. Regions are Zylafaun's top-level grouping units: the broadest segments the composer consciously defines as having a distinct musical character or purpose.

**Prolongational reduction** is the theoretical basis for the out-of-order and backward-propagation properties of Regions. GTTM prolongational reduction captures how structural pitches and harmonies are prolonged — tensed or relaxed — across large time spans. A Region created after its temporal predecessor can carry tonal implications that retroactively shape what that predecessor needs to establish. This is a prolongational phenomenon, not a special case.

**Time-span reduction** governs how events within a Region reduce to structurally prominent heads. As the blackboard fills in the surface content of a Region, time-span reduction principles determine which events are structurally significant at each hierarchical level within the Region.

**Metrical structure** is already present in Zylafaun as the Meter constraint on the blackboard. Its interaction with Region boundaries — particularly at junction nodes — is a concern for future design.

### Generative direction

GTTM is a *generative* theory in the Chomskyan sense — a formal system of well-formedness rules and preference rules — not an algorithm that composes music. Its analytical procedure runs **surface → deep**: a heard musical surface is reduced to reveal its grouping, metrical, time-span, and prolongational structure.

Zylafaun inverts this for *composition*. It runs the same structural relationships in the **productive** direction, **deep → surface**: abstract structure is posited first and elaborated into concrete musical events. This inversion is the central architectural commitment of the system — the theory is used as a generator, not as an analyser.

In Zylafaun's composition tree this productive direction is **root to leaf**. The tree is oriented with its roots in the ground (deep, abstract) and its leaves at the top (surface, concrete) — consistent with both a living tree and the deep/surface vocabulary of generative linguistics. Construction therefore flows **upward from root toward leaves**.

This is the authoritative generative direction for all architectural descriptions in this project. The phrase "bottom-up" used in `BLACKBOARD_SYSTEM.md` describes dependency-ordering within the realization pipeline (prerequisites complete before the abstractions that depend on them) and should not be confused with the generative direction described here. That document's terminology should be corrected when opportunity allows.

---

## Region Graph

Regions are **not assumed to be created in temporal order**. A composer may author Region C before Region B, even if Region B is intended to come first in the final composition. The system must therefore treat the set of regions as a **directed graph** (ordered by intended sequence) rather than a simple linear array.

### Out-of-order creation

When a region is created ahead of its temporal predecessors:

- It is added to the graph at its intended position (or in a provisional "floating" state if position is not yet decided).
- It may establish constraints — modal, textural, dynamic — that will propagate **backward** to predecessor regions when those are eventually authored.
- Predecessor regions authored later should be able to query what their successors have already established, and use that as one input to their own construction.

Backward propagation is **advisory, not mandatory**: a predecessor region may choose to ignore, blend, or counteract what its successor established. The design intent is creative possibility, not mechanical constraint enforcement.

---

## Junction Nodes

Between any two adjacent regions there is optionally a **Junction Node**. The junction node owns the boundary: it decides how the end of one region relates to the start of the next.

If no junction node is present, the boundary is a **hard cut** — the two regions are placed end-to-end with no overlap or bridging material.

### Junction node boundary types

| Type | Description |
|------|-------------|
| **Hard cut** | No junction node. Regions are adjacent with a clean boundary. |
| **Elision** | The ending of Region A and the beginning of Region B share material or overlap. There is no gap and no explicit bridging passage — the boundary dissolves into itself. In classical usage, the closing beat of one phrase simultaneously serves as the opening beat of the next. |
| **Segue** | An explicit bridging passage is inserted between the two regions. The segue is authored content (possibly generated) that transitions from the character of A to the character of B. |
| *(others TBD)* | Additional junction types to be named as the design develops. |

Junction nodes are themselves authored objects — they have their own parameters, generators, and blackboard resources.

---

## Surface-Specified Regions

A Region is *surface-specified* when its content is provided by dropping in an existing source rather than generated from deep structure. The system controls what may be dropped; the allowed formats are:

- **MIDI note channels** imported from another composition
- **Zylafaun voice channels** taken from another composition

Because the allowed formats are fully known and controlled, the system can provide a dedicated, format-aware adapter for each rather than a generic import mechanism.

### Join Nodes

A **Join Node** sits at the boundary of a surface-specified region. It is a dedicated structural node that knows how to handle both directions of the integration problem:

1. **Drop-in**: When content is dropped into a Region, the join node reads the incoming format, maps it to the composition's chronon timeline, and integrates it with the surrounding composition data — publishing the appropriate blackboard resources on behalf of the surface content.

2. **Build-up bump**: When generation proceeds outward from an adjacent region and reaches the boundary of the surface-specified content, the join node negotiates the meeting point. It must bring the generated content to the boundary in a musically coherent state — harmonically, rhythmically, and structurally consistent with what it is meeting.

Both obligations live in the same node because the two scenarios are mirrors of each other: one is about ingesting external content into the composition, the other is about the composition growing up to meet that content. The join node understands both the format of the surface content and the expectations of the adjacent generated material.

*Open: whether join nodes are a subtype of junction node or a separate structural concept — see Open Questions.*

---

## Relationship to the Blackboard and Composition Tree

Regions and junction nodes slot into the existing architecture as follows:

- Each top-level region is a **node in the composition configuration tree**, a direct child of the root and parent to the sheaf/abstraction machinery that realises it. The region sits *nearer the root* (deeper) than the abstractions that branch from it toward the surface.
- A region's time span, once resolved, maps to a contiguous range of **surface spans** on the blackboard.
- The region's blackboard resources (mode, texture, role assignments, etc.) scope to that span range, with the usual precedence rules applying.
- Junction nodes occupy their own (typically short) span between their two neighbouring regions; an elision junction may occupy zero additional chronons (the boundary is a shared point, not an interval).

The goal-sheaf relationship is preserved: when the system constructs a region, it pushes a primary goal for that region onto the goal stack; the region's sheaf is added to the composition tree. Sub-regions, junction nodes, and abstractions within the region become sub-goals in the usual way.

---

## Open Questions

- What is the exact data model for a Region? (identifier, label, intended-position hint, constraints published, constraints consumed)
- How is "intended position" represented for a floating/out-of-order region before its neighbours are known?
- What triggers backward propagation — is it automatic when a predecessor is authored, or explicit?
- Can junction nodes themselves contain sub-regions (e.g. a long segue that is itself composed as a small region)?
- Is there a concept of **nested regions** (a region containing smaller sub-regions)?
- How does the Deep Structure window display the region graph?
- **Join node classification**: are join nodes a subtype of junction node (a boundary between two regions, one of which is surface-specified), or a separate structural concept that lives at the edges of a surface-specified region regardless of what is on the other side? The distinction matters for the composition tree representation and for how the Deep Structure window displays them.
- **Deep structure of surface-specified regions**: a dropped region has no GTTM deep structure initially. Whether the system ever infers or requires it (for cross-region prolongational coordination) is undecided. A surface-specified region may simply remain analytically opaque, participating in the composition as a fixed constraint rather than as a generative node.

---

## Terminology note

The word *elision* is used here exclusively for the junction-node boundary type described above. It does not refer to the melodic centre-note elision used in the mirror-gesture grammar (`CentreElisionTolerance`), which is an unrelated concept.

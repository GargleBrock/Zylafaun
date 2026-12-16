# Design Philosophy

This document records the *why* beneath Zylafaun's architecture — the small set of
commitments that the rest of the system serves. It is meant as a stable entry point:
the deeper introductory material (the Musician and Developer guides) can draw on it,
and it explains why certain engineering choices that look unusual in isolation are, in
this project, deliberate.

These are not implementation notes. They are the reasons the implementation is shaped
the way it is.

---

## 1) Glass-box generation: the derivation *is* the artifact

Zylafaun generates music symbolically, not with a learned statistical model. Its
generators are deterministic; the composition built from them is not (section 2). This
is a deliberate choice, and nearly everything else here follows from it.

Because the system is symbolic, *how* a result was produced is not an explanation bolted
on afterward — it is the object itself. The derivation tree, the seed, the constraints
that fired, the blackboard's record of what was commissioned and judged: all of it is
present and inspectable. There is a legible chain from the abstract intent to the
concrete note.

A learned model can produce a convincing modal line, but it has no readable intermediate
structure — there is no "why this note and not that one" to descend into. Our generation
does have that structure, exposed by design. We call this *glass-box* generation, and it
is the property that makes the two later theses (visual understanding and the educational
avenue) possible at all.

## 2) Deterministic generators, non-deterministic composition

Determinism is owed at one place only: the generator (ruling A6, "reproducibility is
owed only at the asset seam"). A generator's recipe plus its seed must reproduce its
result exactly. This is a first-class invariant, not a convenience.

Composition is not held to it. The Blackboard Inference Engine builds a composition from
the generators' results, and that processing is non-deterministic by design (ruling A6).
Two runs of the same composition request may give two different pieces. What a
composition keeps is its record — what was commissioned, judged and chosen (section 1) —
so it can be read and understood afterward, but not reproduced by running it again.

Reproducibility at the generator is worth engineering discipline for its own sake — it
is how a live bug is told apart from a stale artifact, and how a generator's result can
be reconstructed later. It also makes each generator available to the *controlled
experiment*. Hold the generator's recipe and seed fixed, change one input, and observe
exactly what moves. That is the single most powerful way to understand a generator, and
here it is a free consequence of determinism. A learned model cannot offer it.

## 3) Visual representation is a path to understanding

For a significant kind of mind, seeing and manipulating a structure is how that structure
is understood — not a convenience laid over a "real" textual understanding, but the
understanding itself. Music theory has always known this: the staff is a picture, and so
are Schenkerian graphs and generative-grammar trees.

Zylafaun therefore treats visual, direct-manipulation representation as *epistemics, not
decoration*. The composition tree is meant to be seen and walked, not merely described in
a rule file. This is also a place where the glass-box choice pays off directly: a learned
model has no visible intermediate structure to render, so it cannot offer this at all.
Making the structure visible and manipulable is part of what distinguishes this project,
not a detour from it.

## 4) The interface is the verification instrument

We verify by eye. Rather than reading long chains of log output or code to confirm the
model is behaving, we look at the screen and check that what is drawn maps faithfully to
what is underneath. Optimizing the system for this kind of legibility is, for a
long-lived one-person instrument, a wiser choice than optimizing for raw feature
velocity.

This carries one engineering discipline, and it is worth stating plainly because it is
the reason to care, not an outside orthodoxy:

> **The screen is only a trustworthy instrument if the render is a faithful function of
> the model.** The drawing must be, as nearly as possible, a pure readout of state, with
> little independent logic of its own.

If view logic and model logic fuse, the picture and the model can drift apart, and then
the screen can *lie* — showing something plausible over a wrong model, or a render
artifact over a correct one. The moment that happens, verification-by-eye silently stops
working. So keeping the drawing a readout of the state is not tidiness for its own sake;
it is the minimum condition for the screen to stay honest and keep earning its place as
the instrument we check the core against.

## 5) An educational avenue, offered but never imposed

At the composition-creation level, a few button clicks should produce something. But
because generation is glass-box (thesis 1), every such result carries an exposed
derivation that an interested person can descend into and pursue. The tree makes the
levels of musical abstraction *walkable* in both directions a musician already moves in:
downward from an abstract intent into its concrete realization, and upward from the note
surface toward what the surface was for. This is progressive disclosure with real
structure behind it, not a simplified summary.

Two commitments keep this honest:

- **Musical reason, not machinery.** The educational value lives entirely in translating
  internal provenance into the language a learner thinks in. "This cadence needed its
  leading tone approached by step" is education; the internal rule name and seed that
  produced it are only bookkeeping. Where derivation is surfaced, it is surfaced in
  musical terms. (This is the same register discipline the Inspector log and the
  project's terminology already keep.)

- **Held lightly.** The button-clicker loses nothing; the curious person finds a way in.
  The affordance costs almost nothing to build, because the provenance already exists for
  reasons of correctness and reproducibility — it simply doubles as a teaching surface.
  We do not design *for* anyone's aversion to learning, and we do not require anyone to
  learn. We only decline to build a wall where a door was already going to be. This
  serves the curious, self-directed, visually-minded learner — the one that mass
  education tends to under-serve precisely because it optimizes for the reluctant — and
  it asks no institution's permission.

## 6) Pleasure in the path is a design constraint

This is a long-horizon, single-author instrument. For projects of that shape, the version
that gets finished is the version its author keeps wanting to work on. So sustainability
is a genuine optimization target, not an indulgence.

Two practical consequences:

- **Interleaving is a survival strategy.** Alternating the difficult, abstract work with
  the easier, concrete, visual work manages cognitive load and keeps the project moving.
  The visual work is not a distraction from the core — it is both the verification
  instrument (thesis 4) and, often, the more restorative kind of effort.

- **Deep intuition is admissible evidence.** Decades of thinking about music and its
  idioms is a form of compressed data. That a design "will work" cannot always be audited
  in advance; some of it is only confirmed later, by building the next idiom and seeing
  whether the general structure holds. That uncertainty is accepted knowingly, and the
  pleasure of the path toward the answer is counted as part of the point.

---

## What this commits us to

- Prefer symbolic, inspectable mechanisms over opaque ones, even at a cost in raw
  capability — the inspectability is the product, not overhead.
- Keep each generator's recipe + seed → output relationship reproducible without
  exception. Composition by the Blackboard is non-deterministic by design (ruling A6).
- Keep rendering a faithful readout of the model, so the screen can be trusted as a
  verification instrument.
- When derivation is exposed to a user, express it as musical reason, not internal
  machinery.
- Treat the visual surface and the generative core as one system with two faces, not as a
  feature layer sitting beside the "real" work.

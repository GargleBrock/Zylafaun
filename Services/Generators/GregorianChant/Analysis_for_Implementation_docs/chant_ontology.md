# Chant Ontology

This document defines **what exists** in the modal chant playground.

It establishes a **clean ontology** separating:
- phrase components
- phrase-level units
- formal modules
- chant-level units

Nothing here is obligatory; everything is **typed, tagged, and parameterized** for algorithmic generation.

---

## 1. Structural Levels

### Level 0 — Phrase Components
Sub-phrase building blocks. They **cannot stand alone**.

Components:
- Intonation
- Opening Gesture
- Phrase Body
- Recitation / Sustaining Span
- Preparation (Pre-cadential motion)
- Cadence
- Cauda (Post-cadential extension)

Each component is tagged with functional metadata (teleology, directionality, boundary behavior).

---

### Level 1 — Phrase-Level Units
Teleological musical units that **generate and/or discharge obligation**.

Phrase-level units:
- Opening Phrase
- Medial Phrase
- Closing Phrase

Notes:
- A phrase **must contain a Cadence** to qualify as a phrase.
- A Cauda may follow a cadence but is not part of the phrase core.

---

### Level 2 — Formal Modules
Prescriptive structures that **dictate internal ordering** of lower-level units.

Formal modules include:
- Psalm Tone (ABAB)
- Responsory Frame (R–V–R)
- Alleluia Frame (A–J–V–J)

Formal modules:
- occupy time on the timeline
- are audible as structure
- are not necessarily self-delimiting

---

### Level 3 — Chant-Level Units
Self-delimiting or terminal musical objects.

Chant-level units:
- Antiphon
- Hymn
- Responsory
- Alleluia
- Benedicamus Domino

These may contain phrases and/or formal modules internally.

---

## 2. Phrase Components (Declared)

### Intonation
- Role: initiation
- Teleology: neutral
- Can initiate structure

### Opening Gesture
- Role: begin directed motion
- Teleology: generates

### Phrase Body
- Role: core directed motion
- Teleology: generates

### Recitation / Sustaining Span
- Role: temporal extension
- Teleology: neutral
- Pitch-static

### Preparation
- Role: make closure due
- Teleology: generates

### Cadence
- Role: closure
- Teleology: discharges
- Parameter: weak / strong

### Cauda
- Role: post-closure prolongation
- Teleology: post-teleological
- Requires a preceding cadence

---

## 3. Boundary Emissions

Certain components emit **BoundaryConstraints**:

- Cadence (optionally)
- Phrase-ending antiphons (implicitly)

BoundaryConstraints are metadata, not objects.

---

## 4. Modal Parameters (Non-Objects)

The following are **parameters**, not structural units:
- Mode
- Finalis
- Tenor
- Ambitus

They are inferred, inherited, or constrained — never required.

---

## 5. Design Principle

> Ontology distinguishes **what a thing is** from **what it does**.

Form emerges from interaction, not enforcement.


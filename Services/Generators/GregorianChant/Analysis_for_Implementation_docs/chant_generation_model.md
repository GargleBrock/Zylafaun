# Gregorian Chant Phrase-Level Generation Model

This document defines the internal logic governing phrase selection,
obligation management, and legality of termination.

No melodic realization is specified here.

---

## 1. Core Principle

Phrase-level generation operates entirely on structural state.

Sound is a downstream concern.

---

## 2. Phrase State Vector

Each phrase contributes the following state:

- Range Behavior
  - Stable
  - Expansion
  - Contraction
  - Terminal Contraction

- Closure State
  - None
  - Medial
  - Terminal

- Obligation Effects
  - Generate
  - Preserve
  - Discharge

---

## 3. Expansion Phrase (Formal Definition)

A phrase is an Expansion Phrase iff:
- Its effective pitch envelope exceeds the established contextual envelope
- No compensating contraction occurs within the phrase

Expansion properties:
- Expansion may be upward, downward, or bidirectional
- Expansion is relative, not absolute
- Expansion is independent of contour or direction

Default effect:
- Generates a Resolution Obligation

---

## 4. Structural Obligations (Internal Logic)

Structural obligations are mandatory future constraints.

They are:
- Forward-binding
- Persistent
- Non-inferential

---

### 4.1 Obligation Semantics

#### Continuation Obligation
- Prohibits termination
- Requires at least one additional phrase

---

#### Resolution Obligation
- Requires a future phrase with compensating range behavior
- Closure alone does not satisfy it

---

#### Target Obligation
- Requires explicit affirmation of a privileged pitch
- Must be discharged before termination

---

#### Prohibition Obligation
- Temporarily restricts legal phrase endings

---

## 5. Obligation Lifecycle

- Obligations may be created, stacked, and discharged independently
- Obligations persist across medial closures
- Obligations are cleared only by explicit discharge events

---

## 6. Closure vs. Termination (Critical Distinction)

- Closure is a phrase-level declaration
- Termination is a global state transition

Termination is legal iff:
- Terminal closure is declared
- Obligation set is empty

---

## 7. Generation Algorithm (Abstract)

1. Initialize:
   - Modal context
   - Empty obligation set
   - Initial range envelope

2. Loop:
   a. Determine legal phrase classes given obligations
   b. Select phrase consistent with:
      - obligation constraints
      - desired rhetoric
   c. Apply phrase effects:
      - update range envelope
      - add/remove obligations
   d. Validate state

3. Terminate only when legal

---

## 8. Debugging Invariants

A structurally invalid chant is one where:
- Termination occurs with active obligations, OR
- An obligation is never discharged, OR
- A prohibited closure occurs

These are logic errors, not stylistic ones.

---

## 9. Explicit Non-Responsibilities

This model does NOT handle:
- Note choice
- Neume generation
- Cadence formulas
- Monotonicity
- Intervallic motion

Those belong to intraphase realization layers.


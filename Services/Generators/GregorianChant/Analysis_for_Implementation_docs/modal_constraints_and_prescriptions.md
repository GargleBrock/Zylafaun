# Modal Constraints and Prescriptions (Modes I–VIII)

This document lists **mode-specific formal constraints and prescriptions** suitable for a **modal composition playground**.

These are **biases, affordances, and tendencies**, not laws. They are intended to:
- guide algorithmic generation
- inform continuity scoring and obligation pressure
- reflect historically stable modal behavior

No constraint here is obligatory.

---

## Reading Guide

For each mode, the following categories are given:

- **Finalis**: primary terminal pitch
- **Tenor**: preferred recitation / structural reference pitch
- **Ambitus Bias**: typical range tendencies
- **Opening Bias**: favored starting regions
- **Cadential Bias**: preferred closing motions
- **Continuity Sensitivities**: what breaks or preserves modal sense
- **Algorithmic Notes**: how to use this in generation

Pitch names are given in relative terms; absolute pitch is external.

---

## Mode I (Dorian)

- **Finalis**: D
- **Tenor**: A
- **Ambitus Bias**: D–d (often centered below tenor)
- **Opening Bias**: D, F, or A
- **Cadential Bias**:
  - Strong: stepwise descent to D
  - Weak: repose on A
- **Continuity Sensitivities**:
  - Overemphasis on C♯ weakens modal clarity
  - Strong pull to D is stabilizing
- **Algorithmic Notes**:
  - Favor descending cadential motion
  - Recitation strongly prefers A
  - High continuity if next entry begins on A or D

---

## Mode II (Hypodorian)

- **Finalis**: D
- **Tenor**: F
- **Ambitus Bias**: A–a (lower-heavy)
- **Opening Bias**: F or A
- **Cadential Bias**:
  - Strong: descent through E to D
  - Weak: repose on F
- **Continuity Sensitivities**:
  - Excessive upper-range activity destabilizes mode
- **Algorithmic Notes**:
  - Increase O_range pressure if range climbs too high
  - Prefer cadences that approach D from above

---

## Mode III (Phrygian)

- **Finalis**: E
- **Tenor**: C
- **Ambitus Bias**: E–e (often narrow)
- **Opening Bias**: E or G
- **Cadential Bias**:
  - Strong: half-step descent F→E
  - Weak: repose on C
- **Continuity Sensitivities**:
  - Loss of semitone emphasis weakens identity
- **Algorithmic Notes**:
  - Reward half-step cadential satisfaction
  - Penalize large leaps near cadence

---

## Mode IV (Hypophrygian)

- **Finalis**: E
- **Tenor**: A
- **Ambitus Bias**: B–b (lower focus)
- **Opening Bias**: A
- **Cadential Bias**:
  - Strong: descent to E
  - Weak: repose on A
- **Continuity Sensitivities**:
  - Overuse of upper B–C region obscures mode
- **Algorithmic Notes**:
  - Favor continuity when next entry begins on A

---

## Mode V (Lydian)

- **Finalis**: F
- **Tenor**: C
- **Ambitus Bias**: F–f (upper expansion common)
- **Opening Bias**: F or C
- **Cadential Bias**:
  - Strong: descent to F
  - Weak: repose on C
- **Continuity Sensitivities**:
  - B-natural vs B-flat tension is identity-critical
- **Algorithmic Notes**:
  - Allow bright upward motion
  - Track accidental usage as modal signal strength

---

## Mode VI (Hypolydian)

- **Finalis**: F
- **Tenor**: A
- **Ambitus Bias**: C–c (lower-weighted)
- **Opening Bias**: A or F
- **Cadential Bias**:
  - Strong: stepwise descent to F
  - Weak: repose on A
- **Continuity Sensitivities**:
  - Excessive high-range activity destabilizes
- **Algorithmic Notes**:
  - Reward downward resolution gestures

---

## Mode VII (Mixolydian)

- **Finalis**: G
- **Tenor**: D
- **Ambitus Bias**: G–g (upper expansion common)
- **Opening Bias**: G or D
- **Cadential Bias**:
  - Strong: descent to G
  - Weak: repose on D
- **Continuity Sensitivities**:
  - Overemphasis on leading-tone F♯ undermines mode
- **Algorithmic Notes**:
  - Favor open fifth gestures
  - Avoid sharp leading-tone behavior

---

## Mode VIII (Hypomixolydian)

- **Finalis**: G
- **Tenor**: C
- **Ambitus Bias**: D–d (lower-centered)
- **Opening Bias**: C or D
- **Cadential Bias**:
  - Strong: descent to G
  - Weak: repose on C
- **Continuity Sensitivities**:
  - Upper-register saturation weakens identity
- **Algorithmic Notes**:
  - Encourage mid-range continuity

---

## Cross-Mode Design Principles

- **Finalis governs closure**, not melodic dominance
- **Tenor governs continuity**, not termination
- **Weak cadences preserve linkage; strong cadences reset it**
- Modal identity is preserved statistically, not categorically

---

## Integration with Continuity and Obligation Model

Use these prescriptions to:
- bias `entryPitchConstraint` emission
- weight continuity scoring (`S_pitch`, `S_mode` if added)
- adjust `O_range` and `O_close` behavior per mode

Modes shape probability, not legality.

---

## Final Principle

> Modes describe **how motion prefers to behave**, not what motion must do.

This document is a bias map, not a rulebook.


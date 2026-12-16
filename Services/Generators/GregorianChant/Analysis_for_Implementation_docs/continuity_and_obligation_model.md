# Continuity and Obligation Model for Modal Chant Generation

This document specifies a **first-pass, implementable model** for:

1. **Continuity scoring** between adjacent components on a timeline
2. **Obligation generation, discharge, and inheritance** across boundaries

The model is designed for a **modal composition playground**:
- No structure is obligatory
- All behavior is probabilistic and parameterized
- Historical chant behavior emerges without hard rules

---

## 0. Core State

Maintain a minimal obligation state:

```
O_close >= 0   // need-for-closure
O_link  >= 0   // need-for-continuity / interface satisfaction
```

Also track the most recent **BoundaryConstraint** (`BC`), which may be null.

---

## 1. Phrase Components and ΔO Table

Each component instance exposes two vectors:

- `gen = (g_close, g_link)`  // obligation generated
- `dis = (d_close, d_link)`  // obligation discharged

Apply generation first, then discharge, clamping obligations at >= 0.

### 1.1 Component Classes

| Component | gen (close, link) | dis (close, link) | Notes |
|---------|-------------------|-------------------|------|
| Intonation | (0.2, 0.4) | (0.0, 0.0) | Slight promise of continuation |
| Opening Gesture | (0.7, 0.8) | (0.0, 0.0) | Begins directed motion |
| Phrase Body | (1.0, 0.7) | (0.0, 0.0) | Primary generator |
| Recitation / Sustain | (0.0, 0.1) | (0.0, 0.0) | Teleologically inert |
| Preparation | (0.4, 0.2) | (0.0, 0.0) | Makes closure feel due |
| Cadence (Weak) | (0.0, 0.0) | (0.8, 0.3) | Partial discharge |
| Cadence (Strong) | (0.0, 0.0) | (∞, ∞) | Clears all obligation |
| Cauda | (0.0, 0.0) | (0.0, 0.2) | Optional post-closure sealing |

**Notes**:
- `∞` means clamp to zero
- Values are bias knobs, not laws
- Ordering matters more than exact numbers

---

## 2. BoundaryConstraint

A **BoundaryConstraint** is emitted by a component end (typically a cadence).

Minimal required fields:

```
BoundaryConstraint {
  continuityStrength C ∈ [0,1]
  entryPitchConstraint (optional)
  scope = next-only | persistent
  namedDifferentia (optional metadata)
}
```

Historically named *differentiae* are simply BoundaryConstraints with strong defaults.

---

## 3. Obligation Inheritance Across Boundaries

Let `R` = finality of the previous end:
- `R = 1.0` after strong cadence
- `R = 0.4` after weak cadence
- `R = 0.0` otherwise

### 3.1 Transfer

```
t_close = 1 - R
t_link  = C

O_close *= t_close
O_link  *= t_link
```

Strong closure suppresses inheritance; weak closure allows carryover.

### 3.2 Differentia-like Injection

If the boundary sets a strong entry constraint:

```
O_link += 0.8 * C
```

Interpretation: the next component now *owes* a compatible entry.

---

## 4. Continuity Scoring Function

Each candidate next component `X` receives a continuity score `S(X) ∈ [0,1]`.

### 4.1 Pitch-Based Continuity (First Pass)

If `BC.entryPitchConstraint` exists:
```
S_pitch = match(BC.entryPitchConstraint, X.startPitchSet)
```
Else:
```
S_pitch = match(prev.endPitchSet, X.startPitchSet)
```

Where `match(A,B)`:
- `1.0` if intersection non-empty
- else `exp(-distance(A,B)/σ)`

Blend with continuity strength:
```
S = C * S_pitch + (1 - C) * 0.5
```

When `C` is low, continuity becomes neutral.

---

## 5. Candidate Selection Policy

For each candidate component `X`, compute utility:

```
U(X) =
  w_cont  * S(X)
+ w_close * close_gain(X)
+ w_link  * link_gain(X)
- w_len   * length_penalty(X)   // optional
+ noise
```

Then sample using softmax with temperature `T`.

### 5.1 Close Gain

```
close_gain(X) = min(O_close, dis_close(X)) / (1 + O_close)
```

Strong cadence discharges all remaining `O_close`.

### 5.2 Link Gain

```
direct  = min(O_link, dis_link(X)) / (1 + O_link)
satisfy = S(X)

link_gain(X) = α * direct + (1 - α) * satisfy
```

Default: `α = 0.3`

### 5.3 Default Weights

```
w_cont  = 1.0
w_close = 1.2
w_link  = 0.8
T       = 0.8
```

Raise `T` for more surprise.

---

## 6. Generation Loop (Conceptual)

At each step:

1. Apply boundary inheritance (`R`, `C`)
2. Inject link obligation if differentia-like
3. Score all candidates with continuity
4. Compute utilities and sample next component
5. Apply generation: `O += gen(X)`
6. Apply discharge: `O -= dis(X)` (clamp ≥ 0)
7. Emit new BoundaryConstraint

---

## 7. Sanity Tests (Unit-Test Style)

- **Rising O_close** → cadences become increasingly likely
- **Differentia constraint** → compatible starts dominate selection
- **Cauda** → does not resolve O_close
- **Strong cadence** → resets both obligations

---

## 8. Design Summary

- Obligation is **scalar pressure**, not rule enforcement
- Continuity is **scored**, not required
- Differentiae are **boundary constraints**, not special objects
- Chant-like behavior emerges without encoding chant law

This model is intentionally minimal and extensible.


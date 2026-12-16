# Stochastic Chant Generation Engine
## Transparent, Auditable

---

## 1. Purpose

This document specifies a **Stocastic chant melody generation engine** based on
explicit Stochastics, grammar, and constraints.

+## Related reference material
+
+- `PsalmToneInitiumReference.md` (reference data for psalm-tone initium / phrase openings)
+
The system MUST:
- avoid all learned models
- remain fully transparent and auditable
- allow deterministic replay via seed control

Stochastic choice is permitted **only** when:
- all probabilities are explicitly parameterized
- probabilities may be learned from data but are presented to and made adjustable by the configuration.
- full provenance is logged per decision

---

## 2. High-Level Architecture

The generator is structured as a fixed pipeline:

1. **ModeProfile**
2. **PhrasePlan**
3. **LeapPolicy** (configurable soft/strict constraint mode)
4. **CandidateProposer**
5. **ConstraintFilter** (hard constraints)
6. **ScoringModel** (explicit Stochastic features)
7. **StochasticSelector**
8. **TraceLogger**


---

## 3. Core Data Structures

### 3.1 ModeProfile

Defines modal behavior.

Required fields:
- `Final` : pitch degree (relative system)
- `Dominant` : pitch degree
- `CoDominants[]`
- `AmbitusLow`
- `AmbitusHigh`
- `PreferredDegrees : Map<int, weight>`
- `AvoidedDegrees : Map<int, penalty>`
- `CadenceLibrary : List<CadenceFormula>`
- `RecitingTonePolicy`

All modal behavior must be encoded here, not inferred.

---

### 3.2 PhrasePlan

Defines macro-structure.

Fields:
- `NumPhrases`
- For each phrase:
  - `TargetNoteCount`
  - `ZoneRatios`  
    (`Intonation`, `Recitation`, `Mediation`, `Termination`)
  - `ApexPosition` (0.0–1.0)
  - `ApexTargetDegree`
  - `EndingCadenceId`

Phrase shape must be defined before note generation begins.

---

### 3.3 CadenceFormula

Cadences are **degree sequences relative to the final**.

Fields:
- `Id`
- `DegreeSequence[]`
- `AllowedOrnamentPrefixLength`
- `PreferredApproachDirection`
- `Weight`

Cadences are mandatory at phrase ends.

---

### 3.4 LeapPolicy

Defines leap behavior and constraint mode.

Fields:
- `StrictMode : bool` (default: `false`, controlled by UI checkbox)

#### Interval Limits (Hard Constraints - Both Modes)
- `MaxAllowedLeapSize : int` (default: `3`)
  - Leaps larger than ±3 are **always forbidden** (hard constraint)

#### Soft Mode (Default)
- `ConsecutiveLeapAllowed : bool` (default: `true`)
- `ConsecutiveLeapBasePenalty : float`
- `SmallLeapPenalty : float` (for ±2)
- `MediumLeapPenalty : float` (for ±3)
- `UnhealedLeapPenalty : float`
- `HealedLeapBonus : float`
- `RelaxedHealingAllowed : bool` (default: `true`)
  - A leap may be followed by an upward step if that upward step is then followed by two downward steps
- `PostLeapStepwiseWindowMin : int` (minimum steps before next leap allowed)
- `PostLeapStepwiseWindowMax : int` (maximum steps before next leap allowed)
- `PostLeapStepwiseWindowProbabilityDistribution : Map<int, float>`
  - Explicit probability distribution for number of stepwise notes required after leap

#### Strict Mode
- `ConsecutiveLeapAllowed : bool` (default: `false` in strict mode)
- `RequireImmediateHealing : bool` (default: `true` in strict mode)
  - Leap must be followed immediately by stepwise motion in opposite direction
- `RelaxedHealingAllowed : bool` (default: `false` in strict mode)

---

## 4. Candidate Generation

### 4.1 CandidateProposer

From current pitch `p`, propose candidates:

Allowed intervals (configurable):
- step: ±1 (default always allowed)
- small leap: ±2 (soft penalty or strict constraint)
- medium leap: ±3 (soft penalty or strict constraint)
- large leap: ±4 or greater ? **always forbidden** (hard constraint)

Candidate generation MUST:
- be independent of corpus statistics
- respect ambitus bounds
- respect LeapPolicy hard limits

---

## 5. Hard Constraints (Non-Negotiable)

The following constraints MUST be enforced before scoring:

- Ambitus violation ? reject
- Max repeat run exceeded ? reject
- Leap size > MaxAllowedLeapSize ? reject
- Cadence unreachable within remaining notes ? reject
- Forbidden degree ? reject

### Conditional Hard Constraints (Strict Mode Only)
When `LeapPolicy.StrictMode == true`:
- Two consecutive leaps ? reject
- Leap without immediate opposite-direction stepwise healing ? reject

When `LeapPolicy.StrictMode == false`:
These constraints move to the **ScoringModel** as soft penalties.

Hard constraints are binary and never probabilistic.

---

## 6. Scoring Model (Stochastic Features)

Each candidate receives a score as a **weighted sum of named features**.

Examples (non-exhaustive):

### Motion
- `StepBonus`
- `LeapPenaltyBySize`
  - `SmallLeapPenalty` (±2)
  - `MediumLeapPenalty` (±3)
- `RepeatPenalty`
- `DirectionChangePenalty`
- `DirectionalRunBonus`

### Leap Handling (Soft Mode Only)
- `ConsecutiveLeapPenalty`
  - Applied when a leap follows a leap
- `UnhealedLeapPenalty`
  - Applied when leap is not followed by proper healing motion
- `HealedLeapBonus`
  - Reward for proper stepwise correction after leap
- `RelaxedHealingBonus`
  - Applied when leap followed by upward step, then two downward steps
- `PostLeapStepwisePenalty`
  - Applied if leap occurs before required stepwise window has elapsed
  - Penalty weight decreases based on `PostLeapStepwiseWindowProbabilityDistribution`

### Contour
- `ApexOvershootPenalty`
- `NewExtremePenalty`
- `RangeCompressionBias`

### Modal Centering
- `DominantAttractor` (zone-dependent)
- `FinalAttractor` (phrase start/end)
- `DegreePreferenceWeight`

### Cadential
- `CadenceLockBonus`
- `CadenceDeviationPenalty`

All feature weights MUST be explicit and configurable.

No hidden scoring logic is permitted.

---

## 7. Selection Mechanism

### 7.1 Probability Mapping

Scores are converted to probabilities via a **hand-chosen mapping**, e.g.:


```

- linear normalization
- softmax with configurable temperature

No learned calibration is permitted.

### 7.2 Stochastic Selection

- Selection is performed via explicit RNG
- RNG seed must be injectable
- Deterministic output must be achievable by fixing the seed

---

## 8. Provenance and Trace Logging

For every generated note, the system MUST log:

- Phrase index
- Zone
- Current pitch
- Candidate list
- Feature contributions per candidate
- Final score per candidate
- Normalized probabilities
- RNG value
- Selected candidate
- Leap constraint mode (strict/soft)
- Leap healing status (if applicable)

This trace exists to support tuning, debugging, and aesthetic refinement.

---

## 9. Output Representation

Primary output:
- pitch degrees relative to final

Optional post-processing layers:
- neume grouping
- syllable mapping
- ornament insertion

Surface embellishment must not alter core pitch decisions.

---

## 10. Explicit Non-Goals

This system intentionally does NOT:
- imitate a specific chant corpus statistically
- learn from examples
- optimize for stylistic "accuracy" via data
- claim historical authenticity

The goal is **structural plausibility through explicit musical grammar**.

---

## 11. Implementation Notes

- Designed for C# (.NET) usage
- Intended to integrate with constraint-based or blackboard architectures
- Favor small, testable components
- Prefer tables and config over code branching
- UI should provide checkbox to toggle `LeapPolicy.StrictMode`

All future code should be written to conform to this specification.

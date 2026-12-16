# Stochastic Heuristic Gregorian Chant Generation Engine
## Non-Learned, Transparent, Auditable

---

## 1. Purpose

This document specifies a **Gregorian chant melody generation engine** based on
explicit heuristics, grammar, and constraints.

The system MUST:
- use only hand-designed rules, weights, and stochastic processes
- remain fully transparent and auditable
- allow deterministic replay via seed control

Stochastic choice is permitted **only** when:
- all probabilities are explicitly parameterized
- full provenance is logged per decision

---

## 2. High-Level Architecture

The generator is structured as a fixed pipeline:

1. **ModeProfile**
2. **PhrasePlan**
3. **CandidateProposer**
4. **ConstraintFilter** (hard constraints)
5. **ScoringModel** (explicit heuristic features)
6. **StochasticSelector**
7. **TraceLogger**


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
  - `ApexPosition` (0.0�1.0)
  - `ApexTargetDegree`
  - `EndingCadenceId`

Phrase shape must be defined before note generation begins.

---

### 3.3 CadenceFormula

Cadences are **degree**

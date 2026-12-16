# Gregorian Chant Generator Overhaul — Handoff Document

**Created:** Session handoff for continuity  
**Purpose:** Bootstrap new chat with architectural context for generator revision

---

## Authoritative Documentation

**Location:** `E:\ZylaphonX\Zylafaun\Services\Generators\GregorianChant\Analysis_for_Implementation_docs`

### Primary (Supersede Others When Conflicting)
1. `chant_ontology.md` — Defines structural levels and what exists
2. `continuity_and_obligation_model.md` — Obligation generation/discharge mechanics
3. `modal_constraints_and_prescriptions.md` — Mode-specific biases (not rules)

### Secondary Reference
- `chant_generation_model.md` — Phrase-level generation logic
- `GregorianCentonizationCentos.md` — Catalog of mode-specific melodic formulas
- `gregorian_chant_computational_framework.md` — Rhythm/neume framework
- `MelodicArchitectureAndModalLogic.md` — Macro/micro structural levels
- `StochasticChant.md` — Stochastic engine specification
- `PsalmToneInitiumReference.md` — Psalm tone reference data
- `chant_timeline_ui.md` — Timeline UI constraints

---

## Core Finding: Four Structural Levels (Not Just Phrases)

From `chant_ontology.md`:

| Level | Name | Description | Examples |
|-------|------|-------------|----------|
| **0** | Phrase Components | Sub-phrase building blocks (cannot stand alone) | Intonation, Opening Gesture, Phrase Body, Recitation, Preparation, Cadence, Cauda |
| **1** | Phrase-Level Units | Teleological units that generate/discharge obligation | Opening Phrase, Medial Phrase, Closing Phrase |
| **2** | Formal Modules | Templates dictating internal ordering | Psalm Tone (ABAB), Responsory Frame (R–V–R), Alleluia Frame (A–J–V–J) |
| **3** | Chant-Level Units | Self-delimiting terminal objects | Antiphon, Hymn, Responsory, Alleluia, Benedicamus Domino |

**Critical insight:** Current implementation only addresses Level 0-1. Levels 2-3 are missing entirely.

---

## Design Philosophy (MUST PRESERVE)

From authoritative docs and user corrections:

> **Formal Modules provide DEFAULT CUSTOMARY behavior, not mandates.**
> - Nothing is obligatory — everything is typed, tagged, and parameterized
> - The system provides historically-informed defaults
> - Users retain full creative control
> - This is a "modal playground" not a "chant enforcer"

This is codified in `.github/copilot-instructions.md`.

---

## Obligation Model Summary

From `continuity_and_obligation_model.md`:

### Core State
```
O_close >= 0   // need-for-closure
O_link  >= 0   // need-for-continuity / interface satisfaction
```

### Component Effects
Each phrase component has:
- `gen = (g_close, g_link)` — obligation generated
- `dis = (d_close, d_link)` — obligation discharged

| Component | gen (close, link) | dis (close, link) |
|-----------|-------------------|-------------------|
| Intonation | (0.2, 0.4) | (0.0, 0.0) |
| Opening Gesture | (0.7, 0.8) | (0.0, 0.0) |
| Phrase Body | (1.0, 0.7) | (0.0, 0.0) |
| Recitation | (0.0, 0.1) | (0.0, 0.0) |
| Preparation | (0.4, 0.2) | (0.0, 0.0) |
| Cadence (Weak) | (0.0, 0.0) | (0.8, 0.3) |
| Cadence (Strong) | (0.0, 0.0) | (∞, ∞) |
| Cauda | (0.0, 0.0) | (0.0, 0.2) |

### BoundaryConstraint
Emitted by cadences to constrain subsequent entry:
```
BoundaryConstraint {
  continuityStrength C ∈ [0,1]
  entryPitchConstraint (optional)
  scope = next-only | persistent
  namedDifferentia (optional)
}
```

---

## Agreed UI Architecture: Russian Doll Pattern

### Three Editing Levels with Drill-Down

```
┌─────────────────────────────────────────────────────────────────────┐
│ Breadcrumb: [Composition] > [Responsory "Aspiciens"] > [Verse 1]   │
├─────────────────────────────────────────────────────────────────────┤
│ ┌─────────────────┐  ┌────────────────────────────────────────────┐ │
│ │ PALETTE         │  │ TIMELINE / EDITOR AREA                     │ │
│ │ (context-aware) │  │ (swapped per level)                        │ │
│ │                 │  │                                            │ │
│ │ Level 3:        │  │ Double-click to drill down                 │ │
│ │  [Antiphon]     │  │ Click breadcrumb to drill up               │ │
│ │  [Responsory]   │  │                                            │ │
│ │  [Hymn]         │  └────────────────────────────────────────────┘ │
│ │                 │  ┌────────────────────────────────────────────┐ │
│ │ Level 2:        │  │ PROPERTIES PANEL (context-aware)           │ │
│ │  [Opening]      │  │                                            │ │
│ │  [Medial]       │  │ Obligations: ○ O_close: 0.4  ○ O_link: 0.2 │ │
│ │  [Closing]      │  │                                            │ │
│ │                 │  └────────────────────────────────────────────┘ │
│ │ Level 1:        │                                                 │
│ │  [Initium]      │                                                 │
│ │  [Recitative]   │                                                 │
│ │  [Mediatio]     │                                                 │
│ │  [Differentia]  │                                                 │
│ │  [Cauda]        │                                                 │
│ └─────────────────┘                                                 │
└─────────────────────────────────────────────────────────────────────┘
```

| Level | Unit Type | Palette Items | Double-Click |
|-------|-----------|---------------|--------------|
| **3** | Chant-Level | Antiphon, Responsory, Hymn, Alleluia | Opens Level 2 |
| **2** | Phrase-Level | Opening, Medial, Closing (+ formal module presets) | Opens Level 1 |
| **1** | Component-Level | Initium, Recitative, Mediatio, Differentia, Flexa, Cauda | Edit params |

---

## Code Reuse Assessment

### ✅ HIGH REUSE (Keep As-Is)
- **Generic UI Controls:** ModeProfileEditorControl, HistogramEditorControl, DistributionRangeControl, ScrollWheelThumbDial
- **Note-Level Pipeline:** ModeProfile, ScoringModel, ConstraintFilter, CandidateProposer, StochasticSelector, LeapPolicy
- **Corpus Infrastructure:** CantusMelodyCorpus, CantusMelodyEntry, CantusGenre, mode statistics

### 🔶 MODERATE REUSE (Refactor)
- **PhrasePlan:** Becomes OUTPUT of Formal Module, not user input
- **StochasticChantGenerator:** Becomes ComponentGenerator called per phrase component

### ❌ NEW REQUIRED
| Component | Purpose |
|-----------|---------|
| `ObligationState` | Tracks O_close, O_link |
| `BoundaryConstraint` | Entry constraints between components |
| `PhraseComponent` | Base: Intonation, PhraseBody, Cadence, etc. |
| `FormalModule` | Psalm Tone, Responsory Frame templates |
| `ChantLevelUnit` | Antiphon, Hymn, Responsory definitions |
| `EditingLevel` enum | Composition, ChantUnit, Phrase |
| `EditingContext` | Navigation state with breadcrumb |
| Level-specific editor controls | ChantLevelEditor, PhraseLevelEditor, ComponentLevelEditor |

---

## Existing Code Reference

### Already Created
- `Views\Controls\StructuralTimeline\PhraseComponentKind.cs` — Component enum exists

### Key Files to Understand
- `Services\Generators\StochasticChant\Core\StochasticChantGenerator.cs` — Current orchestrator
- `Services\Generators\StochasticChant\Core\ModeProfile.cs` — Modal parameters
- `Services\Generators\StochasticChant\Core\ScoringModel.cs` — Feature scoring
- `Views\GregorianChantStudioWindow.xaml` — Main studio UI

---

## Next Steps (Suggested)

1. **Define domain types** for Levels 2-3 (FormalModule, ChantLevelUnit)
2. **Create ObligationState and BoundaryConstraint** types
3. **Build EditingLevel/EditingContext** navigation infrastructure
4. **Create level-specific editor controls** with palette switching
5. **Wire existing note-level pipeline** as the "engine" inside Component generation
6. **Integrate with existing StructuralTimeline** folder

---

## Questions to Confirm at Session Start

1. Start with domain model types (FormalModule, ChantLevelUnit, ObligationState)?
2. Or start with UI infrastructure (EditingLevel, breadcrumb navigation)?
3. Any changes to the agreed architecture?

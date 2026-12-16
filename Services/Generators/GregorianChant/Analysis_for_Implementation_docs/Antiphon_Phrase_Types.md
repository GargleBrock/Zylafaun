# Antiphon Phrase Types: Functional Taxonomy

> **Purpose:** This document categorizes phrase types in the Gregorian antiphon repertoire based on their structural role and modal behavior. For computational simulation, these are treated as **functional modules** with specific entry and exit constraints.

> **⚠️ PLAYGROUND PRINCIPLE:** These categories represent *historically-informed defaults* derived from repertoire analysis. All constraints are parameterizable — users may override, blend, or subvert these behaviors for creative exploration.

---

## 1. Initial Phrases (Protasis)

These phrases establish the modal environment and the starting pitch relationship.

| Phrase Type | Description | Use Case |
| :--- | :--- | :--- |
| **Intonation Phrase** | Moves from the *finalis* or a lower neighbor up to the *tenor* (reciting tone). Defines the "scale" of the mode. | Most common initial type |
| **Direct Recitation Phrase** | Starts directly on the *tenor*. Melodic energy reserved for later clauses. | Longer texts |
| **Exclamatory Phrase** | Begins at the top of the *ambitus* and descends toward the *tenor*. | Emphasis on keywords (e.g., "Ecce," "Hodie") |

### Implementation Notes
- **Intonation** maps to L4 `Intonatio` machinery (Section 1 of More_on_Chant_Simulation.md)
- **Direct Recitation** maps to L4 `DirectStart` machinery (CV >= StabilizationThreshold)
- **Exclamatory** requires special handling: high entry point, immediate descent bias

---

## 2. Medial Phrases (Mediatio)

These phrases provide the core melodic development. Functionally "open" — they do not conclude on the *finalis*.

| Phrase Type | Description | Functional Role |
| :--- | :--- | :--- |
| **Stable Recitation Phrase** | Maintains the *tenor* throughout with minor fluctuations (upper/lower neighbors). | Processes bulk text without shifting modal center |
| **Progressive Medial Phrase** | Moves melodic focus from *tenor* to a different structural pitch (*confinalis* or related mode's *dominant*). | Modal development / tension building |
| **Elaborative (Melismatic) Phrase** | Higher concentration of notes per syllable. | Melodic variety before conclusion (typically phrase 3 of 4) |
| **Parenthetical Phrase** | Short, formulaic insertions for minor syntactic units (e.g., "dicit Dominus"). | Restricted range, simplified contour |

### Implementation Notes
- **Stable Recitation** uses high `DominantBiasStrength` to cluster around *tenor*
- **Progressive Medial** temporarily lowers `DominantBiasStrength`, introduces secondary anchor
- **Elaborative** increases `NeumeComplexity` parameter, may trigger liquescent/quilismatic patterns
- **Parenthetical** uses constrained `AmbitusOverride` and shorter duration targets

---

## 3. Terminal Phrases (Apodosis)

These phrases provide modal closure and prepare for transition to the Psalm Tone.

| Phrase Type | Description | Exit Behavior |
| :--- | :--- | :--- |
| **Cadential Phrase (Finalis)** | Standard conclusion. Descends or moves stepwise to the modal *finalis*. | Internal modal symmetry |
| **Transitional Phrase (Differentia-focused)** | Shaped to lead into a particular Psalm Tone ending (*differentia*). | Exit governed by Psalm Tone requirements |
| **Alleluia Phrase (Appendix)** | Functionally distinct terminal phrase. Often serves as melodic summary. | May repeat/summarize prior contours |

### Implementation Notes
- **Cadential** maps to L4 `Terminatio` machinery targeting *finalis*
- **Transitional** requires `DifferentiaTarget` parameter — exit pitch overrides internal logic
- **Alleluia** may be generated separately or as specialized terminal with `IsMelismatic = true`

---

## 4. Connective / Ancillary Phrases

Found primarily in complex or irregular antiphons.

| Phrase Type | Description | Functional Role |
| :--- | :--- | :--- |
| **Bridge Phrase** | Short transitional unit between medial phrases. Lacks clear recitation tone. | Pitch reset for subsequent phrase |
| **Iterative Phrase** | Repeats melodic contour of a preceding phrase with different text. | Creates "strophic" effect within antiphon |

### Implementation Notes
- **Bridge** should not update CV significantly; acts as "neutral" connector
- **Iterative** requires contour memory — store and replay pitch-delta sequence

---

## 5. Functional Constraints for Simulation

### 5.1 Constraint Matrix

| Phrase Type | Entry Pitch Constraint | Internal Behavior | Exit Pitch Constraint |
| :--- | :--- | :--- | :--- |
| **Initial** | Modal Finalis / Sub-finalis | Ascent to Tenor | Tenor |
| **Medial** | Tenor / Confinalis | Recitation / Fluctuating | Non-Finalis (Open) |
| **Terminal** | Any within Ambitus | Descent / Cadence | Finalis |
| **Alleluia** | Finalis or Tenor | Melismatic / Summary | Finalis |

### 5.2 Parameterized Constraint Record

```csharp
public sealed record PhraseTypeConstraints
{
    public required PhraseCategory Category { get; init; }  // Initial, Medial, Terminal, Connective
    public required string TypeName { get; init; }          // e.g., "Intonation", "StableRecitation"
    
    // Entry constraints (nullable = any pitch allowed)
    public int? EntryPitchRelative { get; init; }           // Relative to finalis (0 = finalis, 4 = tenor, etc.)
    public ImmutableArray<int>? AllowedEntryPitches { get; init; }  // Set of allowed entry degrees
    
    // Internal behavior modifiers
    public double? DominantBiasOverride { get; init; }      // null = use config default
    public double? AmbitusContractionOverride { get; init; }
    public double? NeumeComplexityFactor { get; init; }     // 1.0 = normal, >1 = melismatic
    
    // Exit constraints
    public int? ExitPitchRelative { get; init; }            // null = open (non-finalis for medial)
    public bool MustExitOnFinalis { get; init; } = false;
    public bool MustExitOnTenor { get; init; } = false;
    
    // Special flags
    public bool IsParenthetical { get; init; } = false;     // Simplified/restricted behavior
    public bool PreservesPrecedingContour { get; init; } = false;  // For iterative phrases
}

public enum PhraseCategory { Initial, Medial, Terminal, Connective }
```

### 5.3 Default Constraint Presets

```csharp
public static class PhraseTypePresets
{
    public static PhraseTypeConstraints Intonation => new()
    {
        Category = PhraseCategory.Initial,
        TypeName = "Intonation",
        AllowedEntryPitches = [0, -1, -2],  // Finalis, sub-finalis, sub-sub-finalis
        MustExitOnTenor = true,
        DominantBiasOverride = 0.3  // Low bias during ascent
    };

    public static PhraseTypeConstraints StableRecitation => new()
    {
        Category = PhraseCategory.Medial,
        TypeName = "StableRecitation",
        EntryPitchRelative = 4,  // Tenor
        DominantBiasOverride = 1.5,  // Strong clustering around tenor
        MustExitOnFinalis = false  // Open ending
    };

    public static PhraseTypeConstraints Cadential => new()
    {
        Category = PhraseCategory.Terminal,
        TypeName = "Cadential",
        MustExitOnFinalis = true,
        AmbitusContractionOverride = 0.25  // Stronger contraction toward close
    };

    // ... additional presets ...
}
```

---

## 6. Integration with Simulation Layers

| Specification Layer | Phrase Type Mapping |
| :--- | :--- |
| **L2 (Component)** | Tracks current `PhraseCategory` and accumulated phrase sequence |
| **L3 (Phrase)** | Instantiates `PhraseTypeConstraints` for current phrase |
| **L4 (Machinery)** | Applies constraint modifiers to `Intonatio`, `Tenor`, `Terminatio` operations |

### Cross-Reference
- **CV/Gravity Model:** See `More_on_Chant_Simulation.md` Section 2-3
- **Parameterization:** See `More_on_Chant_Simulation.md` Section 8
- **DCSE Architecture:** See `DCSE_Further_Considerations.md`

---

## 7. Future Extensions

### 7.1 Melodic Formula Catalog
A future document should catalog specific melodic formulas (neumes) that define transitions between phrase types, particularly:
- **Medial → Terminal** cadential formulas
- **Initial → Medial** continuation patterns
- Mode-specific formula variants

### 7.2 Corpus-Derived Phrase Segmentation
Analysis pipeline to automatically segment `CantusMelodyEntry.RelativeSteps` into phrase boundaries and classify each segment by phrase type.

# Phrase Transition Modeling for Stochastic Chant Generation

This document describes the technical parameters and constraints governing the relationship between phrase endings (finals) and phrase openings (incipits) in stochastic Gregorian chant generation.

---

## 1. Phrase Boundary Behavior

### 1.1 The Energy "Reset" Pattern

Gregorian chant phrases follow a characteristic **melodic arch**:

| Phase | Direction | Behavior |
|-------|-----------|----------|
| **Incipit** (Opening) | Ascending | Climbs toward reciting tone |
| **Recitation** | Stable | Hovers around reciting tone |
| **Approach to Final** | Descending | Slowing movement (mora), signals repose |

The transition between phrases creates an **energy cycle**: release → breath → renewal.

### 1.2 The Custos (Bridge Note)

The **custos** is a guide note appearing at the end of a phrase that indicates the first pitch of the next phrase. In generation terms:

- The ending pitch of phrase N and opening pitch of phrase N+1 are **connected but distinct**
- The singer's "mental ear" anticipates the new starting point before the breath
- This suggests phrase transitions should be **melodically prepared**, not arbitrary jumps

### 1.3 Modal Consistency

Both the final of one phrase and the opening of the next are governed by the **same mode**:

- Transitions remain within the modal tonal center
- Rarely involves jumps to a new "key"
- Movement is typically **stepwise within a narrow vocal range**

### 1.4 Punctuation and Breath

Full vertical bars (phrase boundaries) indicate:

- A silence of brief duration
- A full breath opportunity
- Physical relationship of **"release and renewal"** rather than continuous melodic linkage

---

## 2. Technical Parameters

### 2.1 Phrasing and Boundary Parameters

#### Mora (Phrase-Final Lengthening)

```
As position approaches phrase boundary:
  → Increase probability of "long" duration
  → Decrease probability of large intervals
  → Increase probability of descending motion toward finalis
```

**Implementation Note**: The mora is a temporal slowing that signals closure. In stochastic terms, weight duration probabilities based on distance-to-boundary.

#### Incipit/Intonation Formulas (Centonization)

Rather than random phrase starts, use **formulaic building blocks**:

- Define mode-specific intonation patterns
- System selects from valid formulas based on assigned mode
- Formulas typically ascend from final toward reciting tone

| Mode | Final | Reciting Tone | Typical Incipit Motion |
|------|-------|---------------|------------------------|
| 1 (Dorian Auth.) | D | A | D → F → A |
| 2 (Dorian Plag.) | D | F | D → E → F |
| 3 (Phrygian Auth.) | E | C' | E → G → A → C' |
| 4 (Phrygian Plag.) | E | A | E → F → G → A |
| 5 (Lydian Auth.) | F | C' | F → A → C' |
| 6 (Lydian Plag.) | F | A | F → G → A |
| 7 (Mixolydian Auth.) | G | D' | G → A → C' → D' |
| 8 (Mixolydian Plag.) | G | C' | G → A → B → C' |

#### Energy Reset Model

```
Phrase N ending:
  - Descending contour toward finalis
  - Reduced intervallic variety
  - Convergence on final or co-final

Phrase N+1 opening:
  - Ascending contour toward reciting tone
  - Renewed melodic energy
  - May begin on final, a step above, or directly on reciting tone
```

---

### 2.2 Transition and Interval Constraints

#### Conjunct Motion Probability

Set **high probability weight for stepwise (conjunct) motion**:

```
Recommended weights:
  - Unison/repeat: moderate
  - Second (step): HIGH (primary motion type)
  - Third (skip): moderate
  - Fourth or larger: LOW (requires compensation)
```

Stochastic models like nested hierarchical Pitman-Yor language models can segment melodies into logical conjunct units.

#### Directional Compensation

**Constraint**: After a large melodic leap, the following note should move in the **opposite direction**.

```
if (interval > threshold):
    next_direction = -current_direction
    prefer stepwise motion for recovery
```

This maintains the smooth contour characteristic of the genre.

#### Interval State Space (Pitch-Based Representation)

Use a **pitch-based representation** rather than purely interval-based:

- System remains aware of position within modal scale
- Essential for mode classification
- Improves memory efficiency
- Enables context-aware interval selection

```
State = (current_pitch_offset, mode, phrase_position)
NOT just: State = (previous_interval)
```

---

### 2.3 Structural Metadata

#### Modal Finalis vs. Reciting Tone

Each mode has two primary tonal centers that govern phrase transitions:

| Mode | Finalis (offset 0) | Reciting Tone (offset) | Transition Pivot |
|------|-------------------|------------------------|------------------|
| 1 | D (0) | A (+4) | Phrases gravitate between 0 and +4 |
| 2 | D (0) | F (+2) | Plagal: lower range, pivot at +2 |
| 3 | E (0) | C' (+5) | Wide range, distinctive B-C cadence |
| 4 | E (0) | A (+3) | Plagal: pivot at +3 |
| 5 | F (0) | C' (+4) | Avoid B (tritone), pivot at +4 |
| 6 | F (0) | A (+2) | Plagal: pivot at +2 |
| 7 | G (0) | D' (+4) | Uses B-natural, pivot at +4 |
| 8 | G (0) | C' (+3) | Plagal: pivot at +3 |

**Transition Probability Weighting**: Weight phrase boundary probabilities to favor landing on finalis or reciting tone.

#### Text-Setting Modes

Parameter to control note density per syllable:

| Style | Notes per Syllable | Rhythmic Character |
|-------|-------------------|-------------------|
| **Syllabic** | 1 (occasionally 2) | Speech-like, crisp |
| **Neumatic** | 2-5 | Moderate elaboration |
| **Melismatic** | 5+ | Florid, free-flowing |

This fundamentally alters the rhythmic "free flow" of the output.

---

## 3. Implementation Recommendations

### 3.1 Phrase Transition State Machine

```
States:
  PHRASE_OPENING    → ascending bias, intonation formulas active
  PHRASE_MIDDLE     → balanced motion, reciting tone gravity
  PHRASE_CLOSING    → descending bias, mora lengthening, finalis convergence
  PHRASE_BOUNDARY   → custos calculation, breath mark, energy reset
```

### 3.2 Transition Probability Modifiers

At phrase boundaries, apply these modifiers to the candidate scoring model:

1. **Final Pitch Convergence**: Boost scores for candidates landing on finalis or a step above
2. **Custos Preparation**: The last 2-3 notes should prepare the ear for the next phrase's incipit
3. **Range Reset**: New phrase may begin anywhere in modal range, but typically near finalis
4. **Directional Reset**: Descending motion at end → ascending motion at start is preferred

### 3.3 Inter-Phrase Interval Constraints

The interval between the last note of phrase N and first note of phrase N+1:

- **Preferred**: Unison, second, third
- **Acceptable**: Fourth, fifth (especially to/from finalis or reciting tone)
- **Rare**: Sixth or larger (requires strong modal justification)

---

## 4. References

- Phrase segmentation using hierarchical Pitman-Yor language models
- Cantus Index corpus analysis for mode-specific transition patterns
- Traditional chant theory: centonization and formulaic composition

---

*Document Version: 1.0*
*Created for: Zylafaun Stochastic Chant Generator*
*Related Files: `StochasticChantConfig.cs`, `ModePresets.cs`, `ScoringModel.cs`, `ConstraintFilter.cs`*

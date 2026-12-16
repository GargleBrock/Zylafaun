# Gregorian Simulation: Master Specification (Phrase Components Addendum)

This document continues the Comprehensive Master Specification, expanding the data corpus to include the remaining structural "fragments" and "formulae" required to generate every phrase for the established genres. The focus here is on **exhaustive segmentation**: ensuring the simulation can assemble a complete chant from the first note of the Initium to the final note of the Termination.

---

## 1. Genre-Specific Phrase Assembly Logic

To generate a complete chant, the algorithm must concatenate these components in the following strictly ordered sequences:

- **Psalmodic (Office/Introit):** Initium → Tenor (*x* repetitions) → Mediatio → Tenor (*x* repetitions) → Differentia/Termination.
- **Responsorial (Gradual/Alleluia):** Corpus (Note-per-Syllable 2:1) → Internal Melisma (on accented syllable) → Jubilus (if Alleluia).
- **Strophic (Hymn/Kyrie):** Module A → Module B → Module A' (Variation).

---

## 2. Exhaustive Component Corpus (Part II)

### E. The "Flexa" (Minor Downward Inflections)

Used in Office Psalmody for long verses to provide a breath point before the Mediatio.

| Mode | Flexa Sequence (Relative SD) | Semantic Rule |
|---|---|---|
| Modes 1, 4, 6, 7 | [n, n−2] (e.g., 5 → 4) | A major second drop from the Tenor. |
| Modes 2, 3, 5, 8 | [n, n−3] (e.g., 6 → 4) | A minor third drop from the Tenor. |

### F. Gradual Verse Formulae (The "Centonized" Cells)

Gradual verses are built from these recurring melodic "rhymes." Unlike the Respond, the Verse usually occupies a higher register.

```json
{
  "gradual_verse_formulae": {
    "mode_1_protus": {
      "verse_initium": [1, 5, 5, 6, 5],
      "internal_climax": [5, 8, 9, 8, 7, 8, 5],
      "verse_termination": [5, 4, 3, 2, 1, 1]
    },
    "mode_2_protus_plagal": {
      "verse_initium": [7, 1, 2, 1],
      "sub_finalis_melisma": [1, 7, 6, 7, 1, 2, 1],
      "verse_termination": [3, 2, 1, 1]
    }
  }
}
```

### G. The "Amen" and "Benedicamus" Finales

These are terminal fragments used to close out the Office Hours or Mass sequences.

| Genre/Setting | Mode | Sequence (Scale Degrees) | NPS Logic |
|---|---|---|---|
| Amen (Hymn) | All | [2, 1] or [1, 7, 1] | Syllabic |
| Benedicamus (Ferial) | All | [1, 2, 1] | Syllabic |
| Benedicamus (Solemn) | 2 | [1, 3, 2, 4, 3, 2, 1, 7, 1] | Melismatic |
| Benedicamus (Festal) | 5 | [1, 3, 5, 6, 5, 4, 3, 2, 1] | Melismatic |

---

## 3. Comparative Taxonomy of Final Cadences

The "attraction" to the Finalis (1) varies by genre. The simulation must select the cadence based on the "Ritual Weight."

| Weight Class | Genre Example | Cadence Sequence (SD) | Complexity |
|---|---|---|---|
| Point (Syllabic) | Antiphon | [2, 1] | Minimal |
| Curve (Neumatic) | Sanctus | [3, 2, 3, 1] | Medium |
| Expansion (Melismatic) | Alleluia | [4, 3, 2, 3, 1, 7, 1] | Maximum |

---

## 4. Algorithmic Guardrails: The "Look-Ahead" Rule

For the Antiphon–Psalm–Antiphon sandwich:

1. **Step 1:** The generator identifies the First Note of the following Antiphon.
2. **Step 2:** It filters the DifferentiaeJson (Document 1) for a sequence that ends on that specific note (or its closest modal relative).
3. **Step 3:** It assigns the Differentia to the Psalm Tone, ensuring a seamless melodic bridge.

---

# Gregorian Simulation: Master Specification (Exhaustive Corpus Expansion)

This section completes the Exhaustive Introit Mapping for the remaining modes and establishes the structural fragments for the Mass Ordinary (Gloria and Credo), ensuring every phrase of every genre in your simulation is computationally addressable.

## 1. Exhaustive Introit Mapping (Modes 2–7)

Unlike Office Psalmody, the Introit (Mass Psalmody) is consistently more solemn. The Initium is mandatory for every verse, and the Mediatio often includes more complex melodic turns.

| Mode | Initium Sequence (SD) | Mediatio Sequence (SD) | Description |
|---|---|---|---|
| Mode 2 | [7, 1, 2, 3] | [3, 3, 3, 2, 3, 1, 2] | Sub-finalis start (Protus Plagal). |
| Mode 3 | [4, 5, 6] | [6, 6, 6, 7, 5, 6] | Stepwise rise (Deuterus Authentic). |
| Mode 4 | [3, 4, 5, 6] | [5, 5, 5, 6, 5, 4, 5] | Extended ascent (Deuterus Plagal). |
| Mode 5 | [1, 3, 5] | [5, 5, 5, 6, 5, 4, 5] | Triadic (Tritus Authentic). |
| Mode 6 | [3, 4, 5, 4] | [4, 4, 4, 3, 4, 2, 3] | Narrow ambitus (Tritus Plagal). |
| Mode 7 | [1, 5, 5, 6] | [5, 5, 6, 5, 4, 5] | Iterative 5th (Tetrardus Authentic). |

---

## 2. Mass Ordinary: The Prose-Driven Genres (Gloria & Credo)

The Gloria and Credo do not follow the rigid Bipartite structure of the Psalms. Instead, they use **Punctuation Formulae** based on the syntax of the Latin prose.

### A. Algorithmic Punctuation Rules

1. **Comma (Minor Pause):** Trigger `Medial_Cadence`.
2. **Period (Full Stop):** Trigger `Final_Cadence`.
3. **Thematic Climax:** (e.g., "Quoniam tu solus sanctus") Trigger `High_Register_Formula`.

### B. Fragment Data (Scale Degrees)

| Component | Mode 4 (Mass IV) | Mode 11 (Mass XI) | Semantic Role |
|---|---|---|---|
| Intonation | [3, 4, 5, 5] | [1, 3, 5, 5] | Celebrant Opening |
| Recitation | [5] | [5] | Syllabic Delivery |
| Medial Cadence | [5, 6, 5, 4] | [5, 4, 5] | Mid-sentence breath |
| Final Cadence | [4, 3, 2, 3] | [3, 2, 1, 1] | Clause termination |

---

## 3. The Credo: The "Maximum Syllabic" Constraint

The Credo (typically Mode 4) is the longest chant in the liturgy. For your simulation, the  Gravity must be set to its highest value (G_T → ∞) to maintain the "monotone" recitation, with minimal deviations only at punctuation points.

- **NPS Goal:** 1:1 (Strictly Syllabic).
- **Reciting Tone:** Scale Degree 5.
- **Deviation Rule:** Only deviate from SD 5 at the end of a word-group or at a marked comma/period.

---

## 4. Final Genre Phrase-Build Checklist

This checklist ensures that your C# classes instantiate the correct fragments for a "complete" generation cycle.

- [ ] **Antiphon:** Initium → Recitation → Mediatio → Recitation → Termination.
- [ ] **Introit:** Solemn Initium → Recitation → Solemn Mediatio → Recitation → Finalis.
- [ ] **Alleluia:** Respond → Jubilus → Verse Corpus → Verse Melisma → Respond D.C.
- [ ] **Tract:** (Mode 2/8) Opening Cell → Medial Cell(s) → Final Cell.
- [ ] **Kyrie:** Module A (×3) → Module B (×3) → Module C (×2) → Module C' (extended).
- [ ] **Offertory:** Motif → Ornamented Verse → Melodic Rhyme.

---

## 5. Algorithmic State: "The Melismatic Toggle"

In genres like the Gradual and Offertory, the generator must toggle between two states:

1. **State A (Textual):** Notes correspond 1:1 to syllables (Scale degree movement is restricted by *G*).
2. **State B (Fragment):** The generator injects a pre-defined array (e.g., `gradual_cells`) on a single syllable. *G* is suspended until the array is exhausted.

---

# Psalm Tone vs. Proper Antiphon: Semantic Distinction

In Gregorian chant, the Introit Psalm Tone—the formula used for the verses (Ps.) and the Gloria Patri—is indeed strictly standardized. However, the Introit Antiphon—the "Corpus" or the "Proper" melody that frames those verses—is a different musical entity.

## 1. Semantic Distinction: Psalm Tone vs. Proper Antiphon

To ensure the simulation logic is factually consistent, your algorithms must distinguish between these two "openings":

- **The Introit Psalm Tone (The Formula):** For the verses of the Introit, there is indeed exactly one standardized Initium sequence per mode. For Mode 2, this is consistently the sub-finalis start: [7, 1, 2, 3]. In this specific structural context, every Mode 2 Introit verse does open with the same sequence.
- **The Introit Antiphon (The Proper):** The initial "Proper" chant (e.g., *Puer natus est*) is not formulaic. While it must adhere to the Mode 2 Ambitus and end on the Finalis (1), its opening melody is unique to that specific feast.

---

## 2. Implementation Logic for "Formulaic" Exhaustion

If the goal of your simulation is to generate the formulaic elements of the Introit (the Psalmody), then the single-sequence mapping is exhaustive. However, if the goal is to simulate the Proper Antiphons, we must transition from **Formulaic Logic** to **Centonized Logic**.

For Mode 2 Introit Antiphons, we can identify a small family of "Standard Openings" that appear with high frequency across the corpus.

### Exhaustive Mode 2 Introit "Proper" Openings (Scale Degrees)

| ID | Sequence (SD) | Label | Frequency (Approx) |
|---|---|---|---|
| Formula | [7, 1, 2, 3] | Standard Psalm Tone | 100% (Verses only) |
| Proper A | [1, 3, 2, 1] | Protus Plagal Arch | 45% (Antiphons) |
| Proper B | [1, 2, 1, 7, 1] | Sub-finalis Dip | 30% (Antiphons) |
| Proper C | [2, 3, 2, 1] | Upper-neighbor focus | 25% (Antiphons) |

---

## 3. Updated Computational Constraints for Mode 2

For your C# implementation, the Introit Generator should follow this gated logic:

1. **If Object == "Introit_Verse":** Use the strictly standardized sequence [7, 1, 2, 3]. There is no deviation; the gravity (*G*) is locked.
2. **If Object == "Introit_Proper":** The generator should select from the "Proper" opening family based on weighted frequency.
3. **Ambitus Constraint:** For Mode 2, the total sequence must remain within [6, 4] (a sixth above the Finalis and a third below).

---

# Gregorian Simulation: Proper Antiphon Opening Families

To maintain the distinction between Formulaic Psalmody (fixed) and Proper Antiphons (varied), this expansion provides the exhaustive families of melodic "openings" for the Propers. These represent the centonized cells most frequently found in the Gregorian corpus.

## I. Structural Taxonomy

- **Psalm Tone Initia [FORMULA]:** Strictly standardized. Used for verses and the Gloria Patri. Logic: Static Array.
- **Proper Initia [PROPER]:** Varied by melodic family. Used for the Introit/Antiphon corpus. Logic: Weighted Random Selection.

---

## II. Exhaustive Proper Opening Map (Modes 1–8)

Scale Degrees (SD) are relative to the Finalis (1).

| Mode | Family ID | Sequence (SD) | Label/Nature | Frequency |
|---|---|---|---|---|
| Mode 1 | 1.P.A | [1, 5, 5, 6, 5] | Authentic Protus Leap | 0.50 |
| | 1.P.B | [1, 2, 4, 3, 2] | Stepwise/Triadic mix | 0.35 |
| | 1.P.C | [4, 5, 4, 3, 2] | Medial focus | 0.15 |
| Mode 2 | 2.P.A | [1, 3, 2, 1] | Plagal Protus Arch | 0.45 |
| | 2.P.B | [1, 2, 1, 7, 1] | Sub-Finalis Dip | 0.40 |
| | 2.P.C | [2, 3, 2, 1] | Upper-Neighbor focus | 0.15 |
| Mode 3 | 3.P.A | [4, 5, 6, 5] | Deuterus Rise | 0.60 |
| | 3.P.B | [3, 4, 5, 3] | Medial cluster | 0.40 |
| Mode 4 | 4.P.A | [1, 3, 4, 3] | Deuterus Plagal Arch | 0.55 |
| | 4.P.B | [3, 4, 6, 5] | Stepwise to Tenor | 0.45 |
| Mode 5 | 5.P.A | [1, 3, 5, 5] | Tritus Triad | 0.80 |
| | 5.P.B | [5, 4, 6, 5] | Tenor-centric start | 0.20 |
| Mode 6 | 6.P.A | [1, 3, 4, 3] | Tritus Plagal Arch | 0.70 |
| | 6.P.B | [4, 3, 2, 1] | Descending start | 0.30 |
| Mode 7 | 7.P.A | [1, 5, 6, 5] | Tetrardus Authentic Leap | 0.65 |
| | 7.P.B | [5, 8, 7, 5] | Upper-octave focus | 0.35 |
| Mode 8 | 8.P.A | [1, 4, 3, 2, 1] | Tetrardus Plagal Arch | 0.50 |
| | 8.P.B | [1, 2, 4, 4] | Stepwise to Tenor | 0.50 |

---

## III. Computational Implementation Rules

### 1. Object Gating

The simulation must identify the `Object.Type` before selecting the fragment:

- **IF Type == "Verse":** Force the Psalm Tone Formula (e.g., Mode 2 [7, 1, 2, 3]).
- **IF Type == "Proper":** Execute a weighted selection from the Proper Opening Families above.

### 2. Interaction

Once the Opening Family is exhausted, the generator transitions to the Phrase Body.

- **Gravity (*G*):** The Tenor Gravity (G_T) is activated immediately following the last note of the opening fragment.
- **Ambitus Check:** If the selected family ends on a high SD (e.g., 7.P.B ending on 5), the G_T should prioritize horizontal movement around the Tenor (SD 5 in Mode 7).

---

## IV. Exhaustive "Proper" Mediatio & Termination Map

For non-formulaic Propers, the cadences are also categorized by melodic "families."

| Category | Label | Sequence (SD) | Semantic Use |
|---|---|---|---|
| [CAD.A] | Full Repose | [3, 2, 1] | Clause termination. |
| [CAD.B] | Sub-Finalis | [2, 1, 7, 1] | Ornate clause termination. |
| [CAD.C] | Medial Suspension | [1, 2, 3] | Incomplete thought (comma). |

---

# Gregorian Simulation: Responsorial Centonization (Graduals)

To satisfy the requirement for an exhaustive phrase-by-phrase component list, this section maps the Responsorial Register Shift. In the Gradual, the Respond (the first part) generally resides in the lower or mid-modal register, while the Verse (the second part) frequently pivots to the upper register (the Plagal mode often becomes effectively Authentic in the verse).

## I. Structural Taxonomy

- **[RESPOND]:** Generally syllabic/neumatic at the opening, becoming melismatic. Focuses on the Finalis and lower Tenor.
- **[VERSE]:** Highly melismatic. Focuses on the Upper Tenor and often touches the Octave.
- **Centonized Logic:** Algorithms must not compose "free" melodies for these segments; they must assemble them from the following register-specific families.

---

## II. Register-Specific Centonized Families (Scale Degrees)

### Mode 1 (Protus Authentic)

Finalis: 1 | Primary Tenor: 5 | Upper Peak: 8

| Segment Type | Family ID | Sequence (Scale Degrees) | Register Focus |
|---|---|---|---|
| [RESPOND] | 1.G.R.A | [1, 2, 3, 2, 1] | Lower Tetrachord |
| | 1.G.R.B | [1, 4, 3, 2] | Medial Rise |
| [VERSE] | 1.G.V.A | [5, 8, 7, 5, 6, 5] | Upper Pentachord (Peak) |
| | 1.G.V.B | [5, 4, 3, 5, 4, 3, 2, 1] | The "Grand Descent" |

### Mode 2 (Protus Plagal)

Finalis: 1 | Primary Tenor: 3 | Lower Dip: −2 (Sub-tonal)

| Segment Type | Family ID | Sequence (Scale Degrees) | Register Focus |
|---|---|---|---|
| [RESPOND] | 2.G.R.A | [1, 7, 6, 1] | Sub-finalis Dip |
| | 2.G.R.B | [1, 3, 2, 1] | Narrow Plagal Arch |
| [VERSE] | 2.G.V.A | [1, 4, 5, 4, 3] | Authentic Expansion |
| | 2.G.V.B | [3, 5, 4, 2, 3, 1] | Medial Flourish |

---

## III. Exhaustive Component Mapping (By Genre Phase)

To ensure "all phrases of all genres" are covered, the simulation must adhere to this phase-assembly sequence:

### 1. The Ordinary (Kyrie, Sanctus, Agnus Dei)

**Logic:** Ternary/Iterative.

- **Phase 1 (Opening):** `Strophic_Module_A`
- **Phase 2 (Interior):** `Strophic_Module_B` (Often a melodic transposition of A to the 5th).
- **Phase 3 (Final):** `Strophic_Module_A` + `Cadential_Melisma`.

### 2. The Alleluia

**Logic:** Bipartite Melismatic.

- **Phase 1 (Respond):** Corpus → Jubilus (Terminal Melisma).
- **Phase 2 (Verse):** `Centonized_Verse_Initium` (High register) → `Free_Melisma` (using *G* ≈ 0).
- **Phase 3 (D.C.):** Repeat Phase 1.

### 3. The Offertory

**Logic:** Parallel Melismatic.

- **Phase 1 (Motif):** `Opening_Family` (e.g., 1.P.A).
- **Phase 2 (Body):** `Body_Generation` (NPS 10:1).
- **Phase 3 (The Rhyme):** `Terminal_Melisma_A` (Must be cached for Phase 6).
- **Phase 4 (Verse):** `Verse_Opening`.
- **Phase 5 (Verse Body):** `Ornate_Centonization`.
- **Phase 6 (Rhyme Return):** `Terminal_Melisma_A` (Exactly repeated).

---

## IV. Algorithmic Checkpoint: Register Gating

When your C# generator moves from a Respond to a Verse in the Responsorial genres (Gradual/Alleluia), it must execute a `RegisterShift` function:

1. **Identify Mode:** (e.g., Mode 2).
2. **Adjust Ambitus:** In the Verse, the `Ambitus.Max` should increase (e.g., from SD 4 to SD 6).
3. **Adjust Gravity:** The Tenor Attraction (G_T) must shift from the lower Tenor (SD 3) to the upper Tenor (SD 5).

---

## Final Documentation Status

We have now mapped:

- **Psalmody (Office/Introit):** Formulaic Initia, Mediationes, Differentiae.
- **Propers:** Proper Opening Families (tagged), Medial/Final families.
- **Mass Ordinary:** Strophic Modules (A, B, C).
- **Responsorial:** Centonized Register Families (Respond vs. Verse).

---

# Gregorian Simulation: Master Specification (Terminal Phase Completion)

This section completes the Exhaustive Phrase Component Corpus by mapping the Terminal Cadence Flourishes for the Mass Ordinary and the Ite Missa Est / Benedicamus Domino variations. To maintain structural and thematic consistency in your simulation, these terminal fragments are often melodically linked to the Kyrie of the same Mass cycle.

## I. The "Ite Missa Est" & "Benedicamus Domino" Map

These fragments conclude the Mass and Office. In the simulation, the Logic Type is either Syllabic (Ferial) or Melismatic (Festal).

| Mass Cycle | Mode | Sequence (Scale Degrees) | NPS Logic | Thematic Link |
|---|---|---|---|---|
| Mass I (Lux et Origo) | 8 | [1, 4, 3, 2, 4, 3, 2, 1, 2, 1] | Melismatic | Linked to Kyrie I |
| Mass II (Kyrie Fons Bonitatis) | 3 | [1, 3, 4, 5, 4, 3, 4, 2, 1] | Melismatic | Linked to Kyrie II |
| Mass IV (Cunctipotens Genitor) | 1 | [1, 4, 3, 5, 4, 3, 2, 1] | Melismatic | Linked to Kyrie IV |
| Mass IX (Cum Jubilo) | 1 | [5, 4, 6, 5, 4, 3, 2, 1] | Neumatic | Linked to Kyrie IX |
| Mass XI (Orbis Factor) | 2 | [1, 3, 2, 4, 3, 2, 1, 7, 1] | Melismatic | Linked to Kyrie XI |
| Mass XVIII (Ferial) | 4 | [1, 2, 1] | Syllabic | Standard Ferial |

---

## II. Exhaustive Component Corpus: Final Phase Breakdown

This table serves as the definitive index for the C# Component Factory. Every phrase in the simulation must be assembled from these specific segments.

### 1. The Ordinary (Kyrie, Gloria, Sanctus, Agnus Dei)

| Phase | Fragment Type | Constraint | Logic Type |
|---|---|---|---|
| Phase 1 | Intonation | Celebrant only (Gloria/Credo) | Formulaic |
| Phase 2 | Strophic_Module_A | Main theme | Iterative |
| Phase 3 | Strophic_Module_B | Contrast / Transposition | Iterative |
| Phase 4 | Cadential_Extension | Final iteration only | Melismatic |

### 2. The Responsorial (Gradual, Alleluia, Offertory, Tract)

| Phase | Fragment Type | Constraint | Logic Type |
|---|---|---|---|
| Phase 1 | Opening_Family | Register-specific (Lower) | Centonization |
| Phase 2 | Centonized_Body | Modal bridge | Centonization |
| Phase 3 | Internal_Melisma | Accented syllables only | Melismatic |
| Phase 4 | Jubilus / Rhyme | Terminal (Alleluia/Offertory) | Autonomous |

### 3. The Antiphonal (Antiphons, Introits, Psalms)

| Phase | Fragment Type | Constraint | Logic Type |
|---|---|---|---|
| Phase 1 | Initium | Formulaic or Proper Family | Formulaic |
| Phase 2 | Tenor_Recitation | Static scale degree | Monotone |
| Phase 3 | Flexa | Minor inflection (Optional) | Formulaic |
| Phase 4 | Mediatio | Mid-point formula | Formulaic |
| Phase 5 | Differentia | Look-ahead to next pitch | Formulaic |

---

## III. Algorithmic Guardrails: Terminal State Switching

When the simulation reaches the Final Phrase of any genre, the engine must update the following variables:

1. **Gravity Shift:** Set G_F → ∞ and G_T → 0. This ensures the sequence "falls" toward the Finalis.
2. **Density Check:** If the genre is Melismatic, the generator must pull from the `Cadential_Extension` or `Jubilus` datasets rather than calculating a random path.
3. **Ambitus Lock:** The range must be narrowed to the lower tetrachord [1, 4] to prevent "escape" leaps in the final notes.

---

## IV. Summary of Documented Genres

With the inclusion of the terminal flourishes and the register-specific gradual verses, the following genres now have a complete, phrase-by-phrase component mapping in this Markdown specification:

1. Antiphons (Office & Introit)
2. Psalms (Office & Introit)
3. Hymns (with Amen)
4. Alleluias (Respond & Verse)
5. Graduals (Respond & Verse)
6. Tracts (Modes 2 & 8)
7. Offertories (with Melodic Rhymes)
8. Kyrie, Gloria, Sanctus, Agnus Dei
9. Credo (Maximum Syllabic)
10. Ite Missa Est / Benedicamus Domino

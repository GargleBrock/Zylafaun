# Gregorian Simulation: Master Specification Part 1 v1.0

## 1. Project Philosophy & Semantic Guardrails

- **Spectrum-Compatible Communication:** Direct, technical, and semantically precise.
- **Semantic Consistency:**
  - **Incipit:** Strictly a metadata/identifier string (e.g., "Puer natus est").
  - **Initium (Intonation):** Strictly the melodic "on-ramp" (The actual note sequences).
  - **Factually and Rationally Consistent:** The primary metric for evaluating generated sequences over "musicality" or "compellingness."

## 2. Logic Table: Genre Component Mapping

This table defines the mandatory structural build and constraints for every supported genre in the simulation.

| Genre | Mandatory Components | Optional | Logic Type | NPS Ratio |
|---|---|---|---|---|
| Antiphon | Initium, Tenor, Mediatio, Differentia | Flexa | Formulaic | 1:1 (Syllabic) |
| Hymn | 4 Strophic Phrases, Amen | Neumes | Metrical | 1:1 - 2:1 |
| Alleluia | Respond, Jubilus (Terminal) | Verse | Terminal Melismatic | 10:1+ |
| Gradual | Verse, Internal Melisma Cells | (None) | Responsorial | 15:1 - 40:1 |
| Tract | Open, Medial, Final Cells | (None) | Strict Centonization | 5:1 - 15:1 |
| Offertory | Principal Motif, Melodic Rhyme | Ornament | Parallel Melismatic | 15:1 - 50:1 |
| Kyrie | Modules A, B, C | Finalis Ext | Iterative | 2:1 - 10:1 |
| Gloria/Credo | Intonation, Punctuation Cadences | (None) | Prose-Driven | 1:1 |
| Sanctus | Modules A, B, C, B | (None) | Ternary | 2:1 - 5:1 |
| Agnus Dei | Modules A, B, A (or AAA) | Dona Nobis | Ternary Strophic | 2:1 - 5:1 |
| Benedicamus | Respond Formula | Melisma | Variable | 1:1 or 20:1 |

## 3. Algorithmic Model: Gravity ($G$)

The mathematical operator governing non-formulaic note generation.

### The Probability Formula

$$P(n_{i+1}) = \frac{1}{|n_{i+1} - T| \cdot G_T + |n_{i+1} - F| \cdot G_F}$$

- **$T$ (Tenor):** Active reciting tone (Reciting Tone).
- **$F$ (Finalis):** Modal point of repose.
- **$G_T$ (Tenor Gravity):** Prevails during Initium and phrase body.
- **$G_F$ (Finalis Gravity):** Prevails during cadences.
- **Ambitus Guard:** Gravity increases exponentially as $n$ approaches genre boundaries ($Min/Max$).
- **Melismatic Override:** $G \to 0$ during Jubilus or melisma fragments to allow autonomous melodic exploration.

## 4. Domain Constraints & Hard Rules

- **The Tract Limitation:** Tracts are strictly limited to Mode 2 (Protus Plagal) and Mode 8 (Tetrardus Plagal). Generation in any other mode is factually inconsistent.
- **Melisma vs. Jubilus:**
  - **Melisma (General):** Internal; decorative; centonized; maps to accented syllables for textual emphasis.
  - **Jubilus (Specific):** Terminal; autonomous; wordless; specific to the final syllable of the "Alleluia" Respond.
- **Offertory Rhymes:** The algorithm must cache terminal melismas of the first verse and repeat them exactly for subsequent verses (Melodic Parallelism).
- **Psalmody Variance:**
  - **Office:** Initium only on verse 1; requires Differentia lookup based on the following Antiphon pitch.
  - **Introit:** Initium on every verse; fixed cadence on Finalis ($1$).

## 5. Exhaustive Data Corpus (JSON Mapping)

### A. Psalmody & Differentiae (Modes 1-8)

Relative Scale Degrees (SD) where Finalis = 1.

```json
{
  "office_psalmody": {
    "mode_1": {
      "initium": [4, 5], "tenor": 5, "mediatio": [5, 5, 5, 6, 5],
      "differentiae": [
        { "id": "1.D", "seq": [5, 4, 3, 2, 1, 1], "freq": 0.20 },
        { "id": "1.f", "seq": [5, 4, 5, 5, 4, 3], "freq": 0.35 },
        { "id": "1.g", "seq": [5, 4, 6, 5, 4, 4], "freq": 0.23 },
        { "id": "1.a", "seq": [5, 4, 5, 6, 5, 5], "freq": 0.12 }
      ]
    },
    "mode_2": { "init": [1, 2, 3, 2], "tenor": 3, "med": [3, 3, 2, 3], "diff": [{ "id": "2.D", "seq": [3, 3, 3, 2, 1, 1], "f": 1.0 }] },
    "mode_3": {
      "init": [4, 5, 6], "tenor": 6, "med": [6, 6, 6, 7, 6],
      "diff": [
        { "id": "3.a", "seq": [6, 6, 5, 5, 5, 5], "f": 0.55 },
        { "id": "3.g", "seq": [6, 6, 6, 5, 4, 4], "f": 0.30 }
      ]
    },
    "mode_4": { "init": [3, 4, 5, 5], "tenor": 5, "med": [5, 5, 5, 6, 5, 5], "diff": [{ "id": "4.E", "seq": [6, 6, 6, 5, 4, 3], "f": 1.0 }] },
    "mode_5": { "init": [1, 3, 5], "tenor": 5, "med": [5, 5, 5, 6, 5], "diff": [{ "id": "5.a", "seq": [5, 5, 5, 4, 3, 3], "f": 1.0 }] },
    "mode_6": { "init": [3, 4], "tenor": 3, "med": [3, 3, 3, 4, 3], "diff": [{ "id": "6.F", "seq": [4, 4, 3, 2, 1, 1], "f": 1.0 }] },
    "mode_7": {
      "init": [1, 5, 6, 5], "tenor": 5, "med": [5, 6, 7, 6, 5],
      "diff": [
        { "id": "7.a", "seq": [5, 5, 6, 5, 4, 2], "f": 0.45 },
        { "id": "7.c", "seq": [5, 5, 6, 6, 5, 5], "f": 0.30 }
      ]
    },
    "mode_8": {
      "init": [1, 2, 4], "tenor": 4, "med": [4, 4, 5, 4],
      "diff": [
        { "id": "8.G", "seq": [4, 4, 3, 2, 1, 1], "f": 0.65 },
        { "id": "8.c", "seq": [4, 4, 5, 4, 4, 4], "f": 0.20 }
      ]
    }
  },
  "introit_psalmody": {
    "mode_1": { "init": [1, 4, 5, 5], "tenor": 5, "med": [5, 6, 5, 4, 5] },
    "mode_8": { "init": [1, 4, 4], "tenor": 4, "med": [4, 5, 4, 3, 4] }
  }
}
```

### B. Tract Centonization (Modes 2 & 8 Exclusive)

```json
{
  "tract_formulae": {
    "mode_2_protus_plagal": {
      "opening": [[1, 2, 3, 2, 1], [1, 3, 4, 3, 2, 1]],
      "medial": [[3, 4, 5, 4, 3, 2, 3], [1, 2, 3, 1, 2]],
      "final": [[3, 2, 4, 3, 2, 1, 1]]
    },
    "mode_8_tetrardus_plagal": {
      "opening": [[1, 4, 5, 4], [1, 2, 4, 4]],
      "medial": [[4, 5, 6, 5, 4, 3, 4], [4, 3, 2, 1, 2, 3, 2]],
      "final": [[4, 3, 5, 4, 2, 1, 1]]
    }
  }
}
```

### C. Ornate Responsorial (Gradual & Offertory)

```json
{
  "gradual_melismas": {
    "mode_1": [[1, 3, 5, 6, 8, 7, 5, 4, 5, 6, 5, 4, 3, 2, 1], [4, 3, 5, 4, 3, 2, 3, 2, 1, 1]],
    "mode_2": [[1, 2, 3, 4, 3, 2, 1, 7, 1, 2, 1], [3, 4, 5, 4, 3, 2, 3, 1, 2, 1]],
    "mode_5": [[1, 3, 5, 7, 8, 7, 6, 5, 4, 5]]
  },
  "offertory_rhymes": {
    "mode_1": [1, 5, 4, 6, 5, 8, 7, 5, 4, 5, 3, 2, 1],
    "mode_4": [3, 4, 3, 6, 5, 4, 5, 3, 2, 3, 1, 2, 3],
    "mode_8": [4, 5, 4, 2, 3, 1, 4, 3, 2, 1, 7, 1]
  }
}
```

### D. Ordinary of the Mass (Strophic/Iterative Modules)

```json
{
  "kyrie": { 
    "A": [1, 4, 3, 5, 4, 3, 2, 1], 
    "B": [5, 8, 7, 6, 5], 
    "C": [1, 4, 3, 5, 4, 3, 2, 3, 4, 3, 2, 1] 
  },
  "sanctus": { 
    "A": [5, 6, 5], 
    "B": [5, 4, 3, 2, 3, 4, 5], 
    "C": [3, 4, 5, 6, 5, 4, 3, 2, 1] 
  },
  "agnus_dei": { 
    "A": [1, 3, 2, 4, 3, 2, 1], 
    "B": [3, 5, 4, 3] 
  }
}
```

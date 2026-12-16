# Psalm Tone Initium Reference

This document captures reference data for **phrase openings** (initium/intonation ingress patterns) to be used when constructing psalm-tone-like phrases in `StochasticChant`.

Notes in the **Initium Sequence** column are given as pitch names as provided (e.g., `F?G`). No transposition or mode mapping is implied here.

## Table

| Psalm Tone | Initium Sequence (Notes) | Tenor (Destination) | Character of Movement |
|---:|---|---|---|
| 1 | F?G | A | Diatonic ascent (Stepwise) |
| 2 | C?D | F | Minor third leap (via D) |
| 3 | G?A | C | Major third ascent |
| 4 | G?A | A | Direct ingress (Often one note) |
| 5 | F?A | C | Triadic / Bright ascent |
| 6 | F?G | A | Diatonic ascent (Soft/Major) |
| 7 | C?D | E | Major third ascent |
| 8 | G?A | C | Direct ingress (Often one note) |

## Intended usage (non-normative)

- Treat the initium sequence as an opening gesture that precedes the reciting tone (tenor).
- The tenor is the target degree/pitch that the phrase should stabilize on in the recitation zone.
- The “character of movement” is descriptive metadata that can inform candidate weights or starting-formula selection.

---

## Cadence hierarchy (resting points)

In non-formulaic chant, phrases are terminated by different types of melodic “resting points”:

- **Full cadence (Finalis)**: The phrase ends on the “home note” of the mode. This provides the most stable sense of resolution.
- **Half cadence (Confinalis / Dominant)**: The phrase ends on the “reciting tone” or another secondary structural note (often the 5th or 3rd above the final). This signals that the melodic thought is incomplete.
- **Intermediary cadence (Mediant)**: The phrase ends on a note that is neither the final nor the dominant, often creating a sense of suspended expectation.

---

## Incipit (pre-organum) functions

Pre-organum (pre-9th century), the incipit functions purely within monophonic chant tradition:

### Identificatory function

- Opens with characteristic intervals defining the mode’s ethos.
- Establishes finals and ambitus boundaries.
- Signals authentic (higher range, emphasizing octave above final) vs. plagal (range centered on final).

### Melodic economy

- Stepwise motion or small leaps (third, fourth) predominate.
- Avoids melodic complexity; reserves melismatic elaboration for interior or terminal positions.
- Functions as a threshold: a simple entry point before the chant’s internal development.

### Formulas and centonization

- Many incipits draw from shared melodic stock: mode-specific opening gestures recycled across multiple chants.
- Allows singers to anticipate continuation based on recognized opening patterns.

The incipit serves as a rubric, modal signpost, and mnemonic trigger—compressed information enabling oral/notational retrieval in a manuscript culture with limited indexing apparatus.

---

## List the characteristic intervals for each mode

### Authentic modes

- **Mode I (Dorian, D final)**
  - Opening: D–F (minor third) or D–A (fifth) common
  - Emphasis on sixth degree (B) and reciting tone A

- **Mode III (Phrygian, E final)**
  - Opening: E–G (minor third) or E–C (minor sixth)
  - Characteristic semitone E–F immediately establishes Phrygian identity
  - Reciting tone C

- **Mode V (Lydian, F final)**
  - Opening: F–A (major third) or F–C (fifth)
  - Tritone F–B avoided in incipit; B often flattened
  - Reciting tone C

- **Mode VII (Mixolydian, G final)**
  - Opening: G–B (major third) or G–D (fifth)
  - Emphasis on major third above final
  - Reciting tone D

### Plagal modes

- **Mode II (Hypodorian, D final)**
  - Opening: A–D (fourth below final to final) or D–F
  - Lower range centering on A (cofinal)
  - Reciting tone F

- **Mode IV (Hypophrygian, E final)**
  - Opening: C–E (third to final) or E–G
  - Semitone E–F characteristic but approached from below
  - Reciting tone A

- **Mode VI (Hypolydian, F final)**
  - Opening: C–F (fourth to final) or F–A
  - Lower range; C as cofinal
  - Reciting tone A

- **Mode VIII (Hypomixolydian, G final)**
  - Opening: D–G (fourth to final) or G–B
  - Lower tessitura than Mode VII
  - Reciting tone C

### Ethos markers

- Minor third openings: Modes I, II, III, IV (Dorian/Phrygian families)—somber, penitential affect
- Major third openings: Modes V, VII (Lydian/Mixolydian)—brighter, festive character
- Semitone proximity: Mode III/IV Phrygian immediately flagged by E–F
- Plagal vs. authentic: plagal incipits often ascend from cofinal to final; authentic descend from reciting tone or leap upward from final

---

## Recitation-hold formulas in Gregorian chant

### Basic recitation structure

Recitation on the tenor (reciting tone) forms the **psalmodic core** of most Gregorian structures. The hold isn’t absolute stasis—it involves subtle inflection patterns:

**Simple recitation:**

- Sustained repetition of the tenor pitch
- Minimal melodic motion (clivis, podatus on tenor)
- One note per syllable in strict psalmody
- Duration determined by text quantity

**Inflected recitation:**

- Brief ornamental figures returning to tenor
- Upper/lower neighbor motions (tenor ± semitone/tone)
- Liquescent neumes on certain consonant clusters
- Maintains perceptual stability while adding surface interest

### Psalm tone recitation patterns

Each mode’s psalm tone has a characteristic recitation hold between **initium** (opening) and **mediant** (mid-verse cadence):

**Mode I psalm tone:**

```text
Initium: D-F-A (rising to tenor)
Recitation: A-A-A-A... (hold on A)
Flex (optional): A-G-A (brief inflection)
Mediant cadence: A-G-F (descent to mediant point)
```

**Mode II psalm tone:**

```text
Initium: D-F (rising to tenor)
Recitation: F-F-F-F... (hold on F)
Mediant cadence: F-E-D or F-G-F-E-D
```

**Mode III psalm tone:**

```text
Initium: E-G-A-B (complex rise to tenor)
Recitation: B-B-B-B... (hold on B, note the chromatic B?)
Mediant cadence: B-A-G or B-C-B-A-G
```

**Mode IV psalm tone:**

```text
Initium: E-G-A (rise to tenor)
Recitation: A-A-A-A... (hold on A)
Mediant cadence: A-G-E or A-C-A-G-E
```

**Mode V psalm tone:**

```text
Initium: F-A-C (rising to tenor)
Recitation: C-C-C-C... (hold on C)
Mediant cadence: C-B-A or C-D-C-A
```

**Mode VI psalm tone:**

```text
Initium: F-A (rise to tenor)
Recitation: A-A-A-A... (hold on A)
Mediant cadence: A-G-F or A-C-A-G-F
```

**Mode VII psalm tone:**

```text
Initium: G-B-C-D (rise to tenor)
Recitation: D-D-D-D... (hold on D)
Mediant cadence: D-C-B-A or D-E-D-C-B-A
```

**Mode VIII psalm tone:**

```text
Initium: G-C (rise to tenor)
Recitation: C-C-C-C... (hold on C)
Mediant cadence: C-B-G or C-D-C-B-G
```

---

## Flex formulas (Flexa)

Optional internal articulation during long recitation passages, typically placed at a textual colon.

### Most common flex patterns

- **Simple flex**: Reciting tone ? whole step down ? return to reciting tone
  - Mode I: A–G–A
  - Mode III: B–A–B

- **Extended flex**: brief descent and return
  - Mode I: A–G–F–G–A
  - Mode VII: D–C–B–C–D

- **Rare melodic flex**: more elaborate ornamentation
  - Mode VIII: C–D–C–B–A–B–C

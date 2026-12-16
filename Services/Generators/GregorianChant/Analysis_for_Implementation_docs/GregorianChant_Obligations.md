# Technical Specification: Gregorian Chant Structural Logic

**Version:** 2.0  
**Purpose:** Comprehensive specification for the analysis and generation of Gregorian chant. Incorporates modal theory, computational metrics, generative rules, and genre-specific constraints. Intended for implementation in C# using Opus 4.6 as the generative engine.

---

## 1. Semantic Framework: Obligations and Fulfillments

The system operates on a teleological model where melodic movement creates structural obligations that must be resolved to achieve modal coherence. This framework is a computational metaphor; the nearest scholarly equivalents are Porterfield's terms *tenorization* (the process of establishing the tenor as a melodic center of repose) and *finalization* (directed convergence toward the finalis).

**Obligations** arise from two sources:

- Structural constraints imposed by the mode: the required visits to Tenor, Mediant, and Finalis nodes in that order.
- Imbalance created by melodic expansion. A wide incipit establishes a high-energy state that obligates subsequent containment. The mechanism is not thermodynamic but centonization-grammatical: the opening gesture selects a formula family that constrains all subsequent positional slots.

**Fulfillments** are the actualizations of modal rules. Fulfillment is achieved through *rebalance* — the narrowing of melodic range and the dissipation of accumulated leap-distance as the melody converges on the Finalis.

**Critical directional asymmetry by mode-class:**

- In **authentic modes** (1, 3, 5, 7), the Finalis sits at or near the bottom of the ambitus. Centripetal motion is predominantly *downward*: the melody expands upward toward the Tenor and returns downward to rest.
- In **plagal modes** (2, 4, 6, 8), the Finalis sits near the *center* of the ambitus. Convergence is bidirectional: the melody surrounds the Finalis from above and below. All centripetal bias formulas must be parameterized separately for each mode-class.

---

## 2. The Modal Contract

### 2.1 Structural Components

| Component | Analytical Role | Implementation Note |
|---|---|---|
| **Finalis** | Terminal pitch; graph sink node. The primary resting point; analogous to but not identical with the modern tonic. | Enumerated per mode: D (1,2), E (3,4), F (5,6), G (7,8) |
| **Ambitus** | Total permitted pitch range; defines the boundaries of the state space. Mode-class-specific. | Authentic: ~octave above Finalis + one subfinal step below. Plagal: fourth below to fifth above Finalis. |
| **Tenor (Cofinal)** | Secondary focal pitch; the melodic center of gravity during the medial portion. The pitch of recitation in psalm tones. | Enumerated per mode; see §2.2. Not synonymous with Repercussio. |
| **Mediant** | Mid-cadential pitch; obligatory intermediate structural node. In psalm tones the formal Mediatio; in longer chants the structural midpoint cadence. | Required node visit in graph traversal; precedes terminal convergence. |
| **Repercussio** | Behavioral pattern of characteristic repeated return to the Tenor pitch. | Distinct from Tenor: Tenor is a pitch-node; Repercussio is a return-frequency weight on that node's edges. Implement as a usage-probability modifier, not a structural pitch. |
| **Differentiae** | Mode-specific Terminatio variants of the psalm tone, chosen to facilitate smooth melodic connection back to the antiphon incipit. | Implement as a keyed lookup: `Differentia(mode, antiphon_incipit_pitch)`. Use the EUOUAE field in CANTUS for empirical data. |
| **Subfinal** | The step below the Finalis, permitted in modes 1, 3, and 7 (whole tone below); absent in mode 5 (Lydian, where F is the absolute floor). | Hard lower-bound constraint per mode. |

### 2.2 Tenor Values by Mode

These are enumerated constants, not derived values. Implement as a lookup table.

| Mode | Name | Final | Tenor | Reason for Exception |
|------|------|-------|-------|----------------------|
| 1 | Dorian (authentic) | D | A | Fifth above |
| 2 | Hypodorian (plagal) | D | F | Third below Mode 1 tenor |
| 3 | Phrygian (authentic) | E | C | Sixth above — B avoided as the unstable leading tone |
| 4 | Hypophrygian (plagal) | E | A | Fourth above — inherits the Mode 3 exception |
| 5 | Lydian (authentic) | F | C | Fifth above |
| 6 | Hypolydian (plagal) | F | A | Third below Mode 5 tenor |
| 7 | Mixolydian (authentic) | G | D | Fifth above |
| 8 | Hypomixolydian (plagal) | G | C | Fourth above — B avoided due to flattening instability |

### 2.3 Ambitus by Mode-Class

| Mode-class | Ceiling | Floor | Character |
|---|---|---|---|
| Authentic (1, 3, 5, 7) | ~Octave above Finalis | Subfinal (one step below, where permitted) | Unfolds above Finalis; converges downward |
| Plagal (2, 4, 6, 8) | ~Fifth above Finalis | Fourth below Finalis | Surrounds Finalis; converges from both directions |

---

## 3. Computational Metrics and Formulae

### 3.1 The Balance Coefficient $B$

Measures the interval density (imbalance) of a specific segment.

$$B_{\text{segment}} = \frac{\sum_{i=1}^{n} |I_i|}{A_{\text{local}} \times D_{\text{segment}}}$$

- $I_i$: individual intervals in the segment (in semitones)
- $A_{\text{local}}$: the ambitus of the segment itself (not the whole chant)
- $D_{\text{segment}}$: the neume count of the segment

**Implementation notes:**

- Use local segment ambitus $A_{\text{local}}$ for segment-level scoring. Reserve global ambitus for whole-chant balance.
- Track two separate duration measures: $D_{\text{syllable}}$ (syllable count) and $D_{\text{neume}}$ (neume count). For structural balance, $D_{\text{syllable}}$ is the more stable denominator. For melodic density analysis, $D_{\text{neume}}$ is more informative. Melismatic passages inflate $D_{\text{neume}}$ without proportionally increasing structural weight.

### 3.2 Ambitus Decay (Tessitura Compression)

The allowable local pitch variance must decrease as the chant approaches the terminal cadence. The decay is **not monotone**: longer chants exhibit a medial expansion before the terminal compression. Use a piecewise model indexed to the structural midpoint $t_{\text{medial}}$.

$$\sigma_t = \begin{cases} \sigma_0 \cdot f_{\text{expand}}(t) & 0 \le t < t_{\text{medial}} \\ \sigma_{\text{medial}} \cdot \left(1 - \dfrac{t - t_{\text{medial}}}{T - t_{\text{medial}}}\right)^k & t_{\text{medial}} \le t \le T \end{cases}$$

- $\sigma_t$: target pitch standard deviation at neume index $t$
- $\sigma_0$: initial standard deviation (from the incipit)
- $\sigma_{\text{medial}}$: local variance at the medial cadence point
- $f_{\text{expand}}(t)$: a mild plateau or expansion function for the opening phase; a constant $\approx 1.0$ is an acceptable approximation
- $k \ge 1$: steepness of terminal compression; tune empirically from corpus
- $T$: total chant length in neumes
- $t_{\text{medial}}$: estimated from text structure (midpoint of verse or phrase count)

**Genre-dependent simplification:** for short chants (antiphons, psalm tones) where a medial structure is absent or vestigial, use the simplified single-phase model:

$$\sigma_t = \sigma_0 \times \left(1 - \frac{t}{T}\right)^k$$

### 3.3 Centripetal Bias (Transition Probability)

The probability of moving toward the Finalis is weighted by accumulated melodic debt within the current phrase.

$$P(\text{step toward Finalis}) = \sigma\!\left(\alpha_{\text{base}} + \alpha \cdot \frac{D_{\text{leap, phrase}}}{A_{\text{local}}}\right)$$

- $\sigma(x) = \frac{1}{1+e^{-x}}$: sigmoid normalization (ensures result remains a valid probability)
- $\alpha_{\text{base}}$: baseline logit for return probability; tune from corpus
- $\alpha$: scaling constant; tune from corpus
- $D_{\text{leap, phrase}}$: accumulated leap distance *within the current phrase only* — reset at each phrase boundary
- $A_{\text{local}}$: local ambitus

**Direction weighting by mode-class:**

- Authentic modes: "step toward Finalis" = downward motion
- Plagal modes: "step toward Finalis" = motion toward the central Finalis from either direction; weight both ascending and descending steps that reduce distance from Finalis

---

## 4. Genre as a Primary Generative Parameter

Genre is a top-level input, not an afterthought. Applicable rule sets, centonization grammar, ambitus constraints, syllabic style, and structural arc all vary by genre. The following table enumerates the major genre-classes.

| Genre | Centonization | Modal Constraint | Syllabic Style | Structural Arc |
|---|---|---|---|---|
| Antiphon | Weak–moderate | All modes | Syllabic–neumatic | Single or double phrase; compact arc; vestigial or absent medial structure |
| Psalm tone | Formulaic (fixed template) | All modes | Syllabic | Initium → Tenor → Mediatio → Tenor → Terminatio → Differentia |
| Introit | Moderate | All modes | Neumatic | Antiphon + verse + antiphon repeat |
| Gradual | Strong | All modes | Melismatic | Respond + elaborate verse; centonized by mode-family; formula slots per position |
| Alleluia | Moderate | All modes | Neumatic–melismatic | Alleluia respond (with jubilus) + verse + respond repeat |
| Tract | Very strong | **Modes 2 and 8 only — hard constraint** | Melismatic | Multiple psalm verses; shared cadential formulas across verses of same mode |
| Office Responsory | Strong | All modes | Neumatic–melismatic | Respond + verse + partial respond repeat |
| Hymn | None (strophic) | All modes | Syllabic | Same melody repeats for each stanza; no centonization |

---

## 5. Procedural Rules for Generation and Analysis

### Rule 1: Interval Compensation

Any interval $|I_n| \ge 5$ semitones (Perfect Fourth or larger) creates an obligation for stepwise continuation.

- The following interval $|I_{n+1}|$ must satisfy $|I_{n+1}| \le 2$ semitones.
- Directional inversion is preferred but not required.
- Consecutive leaps of $\ge 5$ semitones in the same direction are absolutely forbidden.

**Threshold note:** A minor third (3 semitones) and major third (4 semitones) are common in chant and carry no compensatory obligation. The triggering boundary is the Perfect Fourth (5 semitones).

### Rule 2: Tritone Prohibition

The tritone interval (6 semitones, augmented fourth) is systematically prohibited.

- Direct melodic leap of F→B (ascending) or B→F (descending): absolute prohibition.
- Melodic line that traverses the tritone span by step in the ascending direction F→...→B: absolute prohibition unless B♭ is substituted.
- Mitigation: B♭ is available (via the hexachord system) when B is approached from above (descending approach). The B♭ option should be implemented as a conditional edge in the graph, active when the preceding pitch makes B♮ tritone-conflicted.

Implement as an explicit set of forbidden edges in the modal graph.

### Rule 3: Incipit Gestalt and Formula Selection

A wide-range incipit is a structurally significant opening gesture. In a computational model, the incipit:

1. Triggers a state change where subsequent transition probabilities favor smaller intervals and centripetal motion.
2. Selects a **formula family** appropriate to the mode and genre. Subsequent phrase slots draw from the vocabulary of that family.

**For centonized genres** (Gradual, Tract, Office Responsory): the generative model should maintain a `currentSlot` index and a `formulaFamily` pointer. At each structural slot (opening, medial, cadential), draw from the permissible formula vocabulary for that slot within the selected family. This is a finite-state machine, not a Markov chain.

**For freely-composed genres** (antiphons, hymns): transition-matrix modulation is appropriate. The incipit range sets $\sigma_0$, which then drives the ambitus decay model.

### Rule 4: Graph Theory — Modal Transition Model

Pitches and neumes are modeled as a directed graph with modal constraints.

- **Nodes:** represent pitches within the modal gamut
- **Edges:** permitted melodic transitions
- **Required visits** (in order): incipit pitch → Tenor → Mediant → Finalis
- **Sink node:** Finalis

**Forbidden edges** (implement as edge-removal or zero-weight transitions):

- Tritone motion: F→B, B→F
- Consecutive same-direction leaps ≥ P4
- Motion above the modal ambitus ceiling
- Motion below the modal ambitus floor (below subfinal for authentic; below the fourth below Finalis for plagal; F is the absolute floor for mode 5)

**Node weights:** assign residence-probability weights derived from corpus pitch-frequency profiles. Compute empirically from the CANTUS Volpiano encodings per mode. The Tenor and Finalis dominate; the Mediant and the leading-tone neighbor of the Finalis show secondary peaks. Node weights drive baseline transition probabilities before centripetal bias is applied.

---

## 6. Psalm-Tone Structure

The psalm tone is a fixed-template generator — the most mechanically regular structure in the corpus and the most tractable for exact computational modeling. It should be implemented as a separate constrained generator, not as a free melodic generator.

**Template:**

```
INITIUM → [TENOR recitation] → MEDIATIO → [TENOR recitation] → TERMINATIO → DIFFERENTIA
```

| Slot | Function | Notes |
|------|----------|-------|
| Initium | Opening intonation formula | Sung only on the first verse; omitted on subsequent verses |
| Tenor recitation | Text declaimed on the reciting tone (Tenor pitch) | Length varies with text; pitch is constant |
| Mediatio | Half-cadence formula at the midpoint of the verse | Mode-specific; marks end of first hemistich |
| Tenor recitation | Second recitation section | Same as first; length varies |
| Terminatio | Full cadence formula at the verse end | Mode-specific |
| Differentia | Variant of Terminatio chosen to connect smoothly to antiphon incipit | Keyed to `(mode, antiphon_incipit_pitch)` |

The Differentia is a junction point: its final pitch must prepare the opening pitch of the antiphon. Implement as `Differentia(mode, antiphon_incipit_pitch)` returning the appropriate cadential formula.

---

## 7. Text-Melody Interaction

For a centonization system that maps arbitrary Latin texts to generated melodies, text structure must drive melodic structure. A generated melody that ignores Latin prosody will be rhythmically incoherent regardless of its modal correctness.

### 7.1 Accentual Mapping

The tonic accent of each Latin word receives the melodic peak of its neume group.

- Identify word accents via the Latin accentuation rules: penultimate accent if the penultimate syllable is heavy (long vowel or closed syllable); otherwise antepenultimate accent.
- Accented syllables attract higher pitches or more complex neumes.
- Unstressed syllables are set to single pitches or descending stepwise motion.

### 7.2 Phrase Boundary Alignment

Latin phrase boundaries (comma, colon, period) must align with musical cadential events.

- Comma → Mediatio-level cadence (partial cadence, may not reach Finalis)
- Major phrase division (colon, strong syntactic break) → mediant-level cadence
- Period / text end → Terminatio-level cadence (reaches or strongly implies Finalis)

The centripetal bias accumulator (§3.3) should reset at each phrase boundary.

### 7.3 Syllabic Style Assignment

| Context | Style |
|---|---|
| Default (most syllables) | Syllabic or neumatic |
| Final syllable before major cadence | Melismatic (in ornate genres) |
| Alleluia jubilus (final vowel of *Alleluia*) | Melismatic |
| Gradual verse ornamental figures | Melismatic |
| Short antiphon text | Syllabic throughout |

Syllabic style is a position-indexed parameter driven by genre and text structure, not a random variable.

---

## 8. Philosophical Integration

The structure of each chant represents a directed movement from *tensio* (melodic tension; range expansion; distance from the modal center) to *remissio* (relaxation; range contraction; convergence on the Finalis). The narrowing of melodic range enacts the gravity of the modal center reclaiming the melodic line from the expansive state established in the incipit.

In the authentic modes, this is a predominantly descending trajectory — *ascensus* followed by *descensus*, the modal arc tracing an arc of projection and return. In the plagal modes, the arc is one of encirclement and inward settling.

**Terminological note:** the terms *arsis* and *thesis* in Solesmes rhythmic doctrine (Dom Mocquereau, *Nombre Musical Grégorien*, 1908) refer specifically to the upbeat and downbeat of the rhythmic binary unit. Their application to tessitural range is a borrowing that will mislead a rhythmically literate reader, particularly given that this system implements multiple interpretive traditions including the Solesmes tradition itself. The terms *tensio/remissio* (melodic tension and relaxation) and *dilatatio/contractio* (range expansion and compression) are the appropriate substitutes for this document's intended meaning.

---

## 9. Corrections Reference

This table summarizes all corrections to earlier draft specifications.

| Issue | Incorrect or Incomplete | Correct |
|---|---|---|
| Convergence model | Single undifferentiated centripetal model | Bifurcated by mode-class: downward for authentic, bidirectional for plagal |
| Tenor vs. Repercussio | Treated as synonyms | Tenor = structural pitch-node; Repercussio = return-frequency weight on that node |
| Tenor values | Described generically | Enumerated constants per mode; implement as lookup table |
| Differentiae | Generic smoothing formulas | Mode-specific and antiphon-incipit-specific; keyed lookup |
| Mediant | Absent | Required structural component and required graph node visit |
| $B$ coefficient ambitus | Global $A$ used for segment analysis | Use local segment ambitus $A_{\text{local}}$ |
| Ambitus decay | Linear to zero: $\sigma_0(1 - t/T)$ | Piecewise: plateau/expansion to medial cadence, then compression to terminal |
| Centripetal bias | Unbounded sum; no direction weighting | Sigmoid-normalized; phrase-local accumulation; direction-weighted by mode-class |
| Leap threshold | $> 4$ semitones (Major Third) | $\ge 5$ semitones (Perfect Fourth) |
| Compensation direction | Mandatory inversion | Mandatory step ($|I_{n+1}| \le 2$); inversion preferred; consecutive same-direction leaps forbidden |
| Tritone | Absent | Explicit forbidden edges F→B, B→F; B♭ conditional edge |
| Centonization model | Continuous Markov chain | Finite-state machine with position-indexed formula slots for centonized genres |
| Tract modal constraint | Not stated | Modes 2 and 8 only; hard constraint |
| Graph node visits | Tenor, Finalis only | Incipit pitch → Tenor → Mediant → Finalis (in order) |
| Genre parameter | Absent | Primary top-level parameter; all rule sets genre-dependent |
| Text-melody interaction | Absent | Latin accent mapping, phrase boundary alignment, syllabic style assignment |
| Psalm-tone structure | Absent | Fixed-template generator; separate implementation |
| Arsis/Thesis terminology | Applied to melodic range | Belongs to Solesmes rhythmic doctrine; substitute *tensio/remissio*, *dilatatio/contractio* |

---

## 10. References

- Porterfield, Richard. *Melodic Function and Modal Process in Gregorian Chant*. PhD diss., CUNY Graduate Center, 2014.
- Apel, Willi. *Gregorian Chant*. Bloomington: Indiana University Press, 1958.
- Mocquereau, Dom André. *Le Nombre Musical Grégorien*. Tournai: Desclée, 1908.
- Cornelissen, Bas, et al. "Mode Classification and Natural Units in Plainchant." *Proceedings of ISMIR*, 2020.
- CANTUS Database: [cantusdatabase.org](https://cantusdatabase.org) — primary corpus; Volpiano melodic encoding in 60,000+ melodies.
- Cantus Index: [cantusindex.org](https://cantusindex.org) — federated search across partner databases.

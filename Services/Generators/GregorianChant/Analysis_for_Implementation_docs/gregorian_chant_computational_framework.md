# Computational Framework for Solesmes Interpretation of Gregorian Chant
## Heuristic Rules for Rhythm Generation from Latin Text and Modal Structure

---

## I. FOUNDATIONAL CONCEPTS

### A. Textural Density Categories

Rhythmic treatment varies by note-to-syllable ratio:

1. **Syllabic** (1 note per syllable)
   - Rhythm follows speech-natural accentuation
   - Direct mapping of Latin prosodic stress
   - Examples: Simple Office antiphons, psalm tones

2. **Neumatic** (2-5 notes per syllable)
   - Rhythm organized by phrase-structural grouping
   - Motion toward cadences (acceleration/compression)
   - Motion away from initia (expansion/deliberation)
   - Examples: Mass Propers, responsorial antiphons

3. **Melismatic** (10+ notes per syllable)
   - Rhythm derived from modal-melodic logic
   - Centonization: assembly of formulaic modules
   - Text accent becomes irrelevant at this scale
   - Examples: Alleluia jubilus, gradual verses

### B. Latin Prosodic Structure

**Medieval Ecclesiastical Latin**: Accentual system (stress-based) rather than classical quantitative meter

**Key elements:**
- **Primary stress**: One per word (excluding enclitics)
- **Secondary stress**: In polysyllabic words
- **Stress placement rules**:
  - Penultimate syllable if heavy (long vowel or closed by consonant)
  - Antepenultimate if penultimate is light
  - Monosyllables vary by grammatical function

**Cursus patterns** (phrase-final accentual rhythms):
- *Cursus planus*: stress pattern ´ x x ´ x
- *Cursus tardus*: ´ x x x ´ x
- *Cursus velox*: ´ x x ´ x x
- Influence cadential formula selection

---

## II. MODAL FRAMEWORK (8-Mode System)

### A. Mode Definitions

| Mode | Type | Finalis | Ambitus | Dominant | Reciting Tone |
|------|------|---------|---------|----------|---------------|
| I | Dorian (Authentic) | D | D–d | A | A |
| II | Hypodorian (Plagal) | D | A–a | F | F |
| III | Phrygian (Authentic) | E | E–e | C* | C |
| IV | Hypophrygian (Plagal) | E | B–b | A | A |
| V | Lydian (Authentic) | F | F–f | C | C |
| VI | Hypolydian (Plagal) | F | C–c | A | A |
| VII | Mixolydian (Authentic) | G | G–g | D | D |
| VIII | Hypomixolydian (Plagal) | G | D–d | C | C |

*Mode III uses C instead of theoretical B to avoid E–B tritone

**Plus:**
- *Tonus peregrinus*: Two reciting tones (A for first half-verse, G for second)
- *Tonus in directum*: Simplified recitation for penitential contexts

### B. Modal Laws (Computational Constraints)

**Foundational:**
1. **Finalis obligation**: All phrases cadence on or orient toward finalis
2. **Ambitus constraint**: Melodies respect authentic (octave above) vs. plagal (fifth below + fourth above) ranges
3. **Dominant centrality**: Reciting tone/dominant serves as secondary tonal pole

**Intervallic:**
4. **Diatonic integrity**: Only natural pitches (A B C D E F G) + Bb in Modes V/VI
5. **Tritone avoidance**: F–B interval prohibited melodically
6. **Leap constraints**: Max fifth/sixth; larger leaps require stepwise compensation in opposite direction
7. **Stepwise primacy**: Seconds are default; leaps mark structural events

**Phrase-structural:**
8. **Cadential formula specificity**: Each mode has characteristic descent patterns
9. **Medial vs. final cadence**: Hierarchical closure (dominant/third vs. finalis)
10. **Intonation-recitation-termination**: Tripartite psalm tone schema

**Centonization (melismatic):**
11. **Formulaic modularity**: Melismas built from mode-specific stock patterns (centos)
12. **Cento compatibility**: Formulae chain via stepwise connections
13. **Apex placement**: Melodic highpoint on/near dominant
14. **Diatonic sequence**: Pattern repetition at different pitch levels within mode

**Text-music coordination:**
15. **Syllable-neume correspondence**: Neumes don't cross syllable boundaries
16. **Accentual alignment**: Musical accent reinforces textual stress
17. **Melismatic placement**: Extended passages on theologically significant words
18. **Syntactic-cadential alignment**: Phrase breaks match textual punctuation

---

## III. NEUMATIC VOCABULARY

### A. Simple Neumes (1-2 notes)

| Neume | Structure | Description | Rhythmic Implication |
|-------|-----------|-------------|----------------------|
| Punctum | Single note | Dot notation | Standard duration |
| Virga | Single note | Vertical stroke | Slight emphasis (upward gesture) |
| Podatus/Pes | Low–high | Ascending | Lifting motion, momentum |
| Clivis | High–low | Descending | Settling, repose tendency |

### B. Compound Neumes (3+ notes)

| Neume | Structure | Description | Rhythmic Character |
|-------|-----------|-------------|-------------------|
| Scandicus | Low–mid–high | Ascending stepwise | Gathering momentum upward |
| Climacus | High–mid–low | Descending stepwise | Cascading, gravitational |
| Torculus | Low–high–low | Arch (twist) | Ornamental inflection |
| Porrectus | High–low–high | Dip-recovery | Suspension-resolution |
| Pressus | Note–[same note] | Reiteration | Prolongation via repercussion |

### C. Special Ornamental Markings

**Quilisma**: Wavy note in ascending leap (typically filling third)
- Function: Agogic prolongation, vocal tremolo/oscillation
- Rhythmic effect: Slows ascent, intensifies approach to target pitch

**Liquescence**: Diminutive tail on neume at phonetic junctures
- Triggers: Nasals (m, n) + consonant, liquids (l, r), diphthongs
- Function: Vocal glide accommodating Latin phonetics
- Rhythmic effect: Grace-note dissolution into consonant/syllable transition
- Not discrete pitch but transitional gesture

**Episema**: Horizontal stroke (in some manuscripts)
- Function: Lengthening marker
- Placement: Often on accented syllables or cadential notes

---

## IV. RHYTHMIC INTERPRETATION RULES (SOLESMES METHOD)

### A. Core Principles

1. **Non-mensural foundation**: No fixed durational ratios (no 2:1 long/short)
2. **Ictus system**: Rhythmic pulse (non-accentual) marking neumatic group initiation
3. **Binary/ternary grouping**: 2- or 3-note units as basic rhythmic cells
4. **Equalist tendency**: Notes approximately equal unless marked otherwise
5. **Text-driven modification**: Latin accent and syntax modulate basic equality

### B. Syllabic Context Rules

**Input**: Text with marked stress, one note per syllable

**Processing:**
1. Identify word stress via Latin accentuation rules
2. Map stressed syllables to:
   - Higher pitch (if melodic contour permits)
   - Slight agogic lengthening (mora vocis ~1.2x base duration)
3. Unstressed syllables: base duration
4. Phrase boundaries: additional lengthening (1.5–2x)

**Computational formula:**
```
duration(syllable) = base_duration × stress_multiplier × boundary_multiplier

stress_multiplier:
  - Primary stress: 1.2
  - Secondary stress: 1.1
  - Unstressed: 1.0

boundary_multiplier:
  - Phrase-final: 1.5–2.0
  - Phrase-medial cadence: 1.3
  - Phrase-internal: 1.0
```

### C. Neumatic Context Rules

**Input**: Text with neumatic groups (2-5 notes per syllable), phrase structure marked

**Processing:**

1. **Identify phrase architecture:**
   - Intonation (opening gesture, if present)
   - Interior elaboration
   - Cadential approach
   - Cadence

2. **Apply temporal trajectory:**
   - **Initiation zone** (first 1/3 of phrase):
     - Spacious: base_duration × 1.1–1.2
     - Deliberate launch from finalis or opening pitch
   
   - **Elaboration zone** (middle 1/3):
     - Flowing: base_duration × 1.0
     - Neutral temporal movement
   
   - **Cadential approach** (final 1/3):
     - Accelerating: base_duration × 0.9–0.95
     - Compression toward goal
   
   - **Cadence arrival**:
     - Lengthening: final note(s) × 1.5–2.0
     - Mora vocis on penultimate in some formulae

3. **Neumatic group internal rhythm:**
   - **Podatus/Pes** (low–high): slight acceleration into second note
   - **Clivis** (high–low): weight on first note, settling second
   - **Torculus** (low–high–low): apex (middle) receives slight emphasis
   - **Porrectus** (high–low–high): dip (middle) brief, recovery (third) emphasized
   - **Scandicus** (ascending): gathering momentum, slight acceleration
   - **Climacus** (descending): cascading, slight acceleration

4. **Ictus placement:**
   - First note of each neumatic group receives ictus
   - Align ictus with word stress where possible
   - Binary groups: ictus on 1 (of 2)
   - Ternary groups: ictus on 1 (of 3)

**Computational approach:**
```
for each phrase:
  zone = identify_zone(note_position, phrase_length)
  
  zone_multiplier:
    - initiation (0–33%): 1.1–1.2
    - elaboration (33–67%): 1.0
    - approach (67–95%): 0.9–0.95
    - cadence (95–100%): 1.5–2.0
  
  neume_type = identify_neume(note, context)
  neume_position = note_position_in_neume(note)
  
  duration(note) = base × zone_multiplier × neume_shape_factor(neume_type, neume_position)
```

### D. Melismatic Context Rules

**Input**: Extended note sequences on single syllable, mode identification, formulaic analysis

**Processing:**

1. **Cento identification:**
   - Parse melisma into constituent formulae
   - Each mode has ~20–30 standard centos (requires database)
   - Example Mode I opening formulae: D–F–G–a, D–E–F–G–F–E–D, etc.

2. **Formula-specific rhythm:**
   - Each cento has traditional execution pattern (requires performance practice database)
   - Example: Ascending scandicus chain accelerates
   - Example: Climacus descent from dominant to finalis accelerates then broadens at arrival

3. **Apex treatment:**
   - Identify melodic highpoint (typically on/near dominant)
   - Slight prolongation at apex (1.2–1.3x)
   - Post-apex descent typically accelerates toward cadence

4. **Quilisma handling:**
   - Ascending approach: gradual ritardando
   - Quilisma note itself: ~1.5x duration (oscillation/tremolo)
   - Post-quilisma: slight acceleration recovering tempo

5. **Pressus handling:**
   - Reiterated pitch: each iteration ~1.1x base duration
   - Creates dwelling effect without strict doubling
   - Often appears at cadential penultimate

6. **Cadential formula:**
   - Mode-specific descent pattern (requires formula database)
   - Penultimate note: mora vocis (1.3–1.5x)
   - Final note: maximum lengthening (2.0–2.5x)

**Computational structure:**
```
melisma_analysis:
  1. Segment into centos via pattern matching (mode-specific database)
  2. For each cento:
     - Apply formula-specific rhythm template
     - Identify internal apex → apply prolongation
     - Detect quilisma → apply ritardando + prolongation
     - Detect pressus → apply reiteration timing
  3. Global adjustments:
     - Melisma apex (if distinct from cento apexes) → additional emphasis
     - Cadential formula → apply terminal lengthening pattern
```

### E. Liquescence Rules

**Trigger detection** (phonetic analysis of Latin text):
- Nasal + consonant: *sanctus* (nc), *tantum* (nt)
- Liquid + consonant: *gloria* (none here, but *psalmus* has lm)
- Diphthongs: *ejus*, *alleluia* (iu, ia)
- Semi-vowels: *cujus*, *huius*

**Rhythmic treatment:**
- Liquescent note: ~0.5–0.7x base duration (grace-note quality)
- Preceding note: slight prolongation (1.1x) to accommodate transition
- Total time for syllable remains approximately constant (time "borrowed" from liquescent note)

**Computational:**
```
if syllable_contains(nasal+consonant OR liquid+consonant OR diphthong):
  if neume_on_syllable has liquescent_marking:
    liquescent_note.duration = base × 0.6
    preceding_note.duration = base × 1.1
```

---

## V. CADENTIAL FORMULAE BY MODE

### A. Mode I (Dorian, finalis D)

**Final cadences** (complete closure):
1. A–G–F–E–D (standard, from dominant)
2. c–a–G–F–E–D (elaborate, from upper register)
3. F–E–D (simple, proximate approach)

**Medial cadences** (incomplete closure):
1. ...G–A (rest on dominant)
2. ...E–F (rest on third)
3. ...F–G–A (ascending to dominant)

**Rhythmic pattern (final):**
- Descent begins: base tempo
- Penultimate (E): mora vocis (1.3–1.5x)
- Final (D): maximum length (2.0x)

### B. Mode III (Phrygian, finalis E)

**Final cadences:**
1. C–A–G–F–E (from dominant C, avoiding B)
2. a–G–F–E (descent from upper)
3. G–F–E (simple)

**Medial cadences:**
1. ...A–C (to dominant)
2. ...F–G (middle range suspension)

**Characteristic:** Semitone E–F creates distinctive close (often prolonged)

### C. Mode V (Lydian, finalis F)

**Final cadences:**
1. C–Bb–A–G–F (with Bb to avoid tritone)
2. a–G–F (from upper)
3. G–F (simple, semitone approach)

**Note:** Bb usage restricted to descending approach; ascending lines use B-natural

### D. Mode VII (Mixolydian, finalis G)

**Final cadences:**
1. D–C–B–A–G (from dominant)
2. d–c–B–A–G (elaborate)
3. A–G (simple)

**Medial cadences:**
1. ...c–D (to dominant)
2. ...A–B (middle range)

### E. Plagal Modes (II, IV, VI, VIII)

Similar cadential structures to their authentic pairs but:
- Approach from lower register more common
- May use finalis as reciting tone in verses
- Termination formulae often simpler (fewer notes)

**General plagal final cadence:**
- Stepwise descent from fourth or fifth above finalis
- Or direct approach from below
- Example Mode II: F–E–D or C–D (ascending to finalis)

---

## VI. PHRASE STRUCTURE ANALYSIS

### A. Syntactic Parsing

**Punctuation hierarchy** (determines cadence type):

1. **Period (.)**: Complete thought → **final cadence to finalis**
2. **Semicolon (;)**: Major division → **medial cadence to dominant**
3. **Comma (,)**: Minor division → **medial cadence to third** or brief rest on dominant
4. **Colon (:)**: Anticipatory → **incomplete cadence**, forward momentum

**Computational:**
```
parse_text_syntax(latin_text):
  segments = split_by_punctuation(text)
  
  for segment in segments:
    if segment.ends_with('.'):
      cadence_type = 'final'
      target_pitch = mode.finalis
    elif segment.ends_with(';'):
      cadence_type = 'medial_major'
      target_pitch = mode.dominant
    elif segment.ends_with(','):
      cadence_type = 'medial_minor'
      target_pitch = mode.third OR mode.dominant
    elif segment.ends_with(':'):
      cadence_type = 'incomplete'
      target_pitch = mode.dominant (without full descent)
```

### B. Psalm Tone Structure

**Three-part schema:**

1. **Intonation** (initium):
   - First verse only
   - Ascent from starting pitch to reciting tone
   - Mode-specific pattern
   - Rhythmic character: Deliberate, establishing (each note ~1.2x base)

2. **Recitation** (tenor):
   - Monotone or near-monotone on dominant
   - All verse syllables except final words
   - Rhythmic character: Speech-natural, flowing (base duration)
   - May include **flex** (flexa): brief medial inflection, not full cadence

3. **Termination** (terminatio):
   - Final words of verse
   - Descent to finalis or preparation for antiphon return
   - Multiple *differentiae* (variants) match antiphon's opening pitch
   - Rhythmic character: Cadential lengthening on penultimate/final

**Computational structure:**
```
psalm_tone_rhythm(verse_text, mode, differentia):
  
  # First verse only
  if verse_number == 1:
    intonation = mode.intonation_pattern
    apply_rhythm(intonation, deliberate_multiplier=1.2)
  
  # Recitation on tenor
  recitation_syllables = verse_text[:-final_word_count]
  for syllable in recitation_syllables:
    pitch = mode.dominant
    duration = base × text_accent_multiplier(syllable)
  
  # Check for flex (optional medial point)
  if verse_has_flex:
    flex_position = identify_flex_point(verse_text)
    apply_medial_inflection(flex_position, brief=True)
  
  # Termination
  termination = mode.differentiae[differentia_number]
  apply_cadential_rhythm(termination, lengthening_pattern='standard')
```

---

## VII. COMPUTATIONAL WORKFLOW

### A. Input Requirements

1. **Text layer:**
   - Latin text with punctuation
   - Syllable boundaries marked
   - Word stress identified (via Latin accentuation rules)
   - Optional: phonetic analysis for liquescence triggers

2. **Musical layer:**
   - Pitch sequence (letter notation: A–G, optionally with octave markers)
   - Mode identification (I–VIII or tonus peregrinus)
   - Neume grouping (which pitches belong to same neume)
   - Neume type identification (punctum, podatus, torculus, etc.)

3. **Structural layer:**
   - Phrase boundaries (aligned with text punctuation)
   - Genre classification (Office antiphon, gradual, alleluia, etc.)
   - Form type (antiphon, psalm tone, responsory, etc.)

### B. Processing Pipeline

**Stage 1: Text Analysis**
```
1. Parse Latin text
2. Identify syllable boundaries
3. Apply stress rules (penultimate/antepenultimate)
4. Mark syntactic boundaries (punctuation)
5. Detect liquescence triggers (phonetic analysis)
6. Identify cursus patterns (phrase-final)
```

**Stage 2: Musical Analysis**
```
1. Verify mode assignment (check finalis, ambitus, dominant usage)
2. Parse pitch sequence into phrases (using text boundaries)
3. Identify cadential formulae (pattern matching against mode-specific database)
4. Classify cadences (final vs. medial, based on target pitch and syntax)
5. Map pitches to neumes (grouping information)
6. Classify neume types (scandicus, climacus, torculus, etc.)
```

**Stage 3: Structural Analysis**
```
1. Determine textural density (syllabic/neumatic/melismatic per phrase)
2. Identify phrase zones (initiation/elaboration/approach/cadence)
3. Locate melodic apex (highest pitch, typically near dominant)
4. For melismatic passages: segment into centos (formula database lookup)
5. Mark special features (quilisma, pressus, liquescence)
```

**Stage 4: Rhythm Assignment**
```
1. Select rhythm regime (syllabic/neumatic/melismatic) per phrase

2. Apply base durations:
   - Syllabic: text-accent driven
   - Neumatic: phrase-trajectory + neume-type modulation
   - Melismatic: formula-specific templates

3. Apply global modifiers:
   - Zone multipliers (initiation, elaboration, approach, cadence)
   - Apex prolongation
   - Quilisma ritardando + prolongation
   - Liquescence grace-note reduction
   - Pressus reiteration

4. Apply cadential lengthening:
   - Identify cadence type (final vs. medial)
   - Apply mode-specific formula rhythm
   - Penultimate mora vocis
   - Final maximum lengthening

5. Normalize/smooth:
   - Ensure phrase-level coherence
   - Avoid extreme duration ratios (limit to ~0.5x–2.5x range)
   - Adjust for singability (breath points, tempo fluctuation limits)
```

**Stage 5: Output Generation**
```
1. Assign absolute durations (map relative multipliers to actual milliseconds/beat units)
2. Generate performance data:
   - MIDI with velocity/duration
   - MusicXML with fermatas, articulations
   - Notation rendering (VexFlow, etc.)
3. Optional: Generate pronunciation guide (IPA, syllable timing)
```

### C. Example Pseudocode

```python
def compute_solesmes_rhythm(chant_data):
    """
    chant_data contains:
      - text: Latin syllables with stress marks
      - pitches: sequence of note names
      - neumes: grouping/type information
      - mode: I-VIII
      - phrases: boundary markers
    """
    
    rhythm_sequence = []
    base_duration = 1.0  # arbitrary unit
    
    for phrase in chant_data.phrases:
        # Determine density
        density = compute_density(phrase.syllables, phrase.notes)
        
        if density == 'syllabic':
            phrase_rhythm = apply_syllabic_rules(phrase, base_duration)
        
        elif density == 'neumatic':
            # Identify zones
            zones = partition_phrase(phrase, ['init', 'elab', 'approach', 'cad'])
            phrase_rhythm = []
            
            for zone in zones:
                zone_mult = zone_multiplier(zone.type)
                
                for neume in zone.neumes:
                    neume_rhythm = apply_neume_shape(neume, base_duration * zone_mult)
                    phrase_rhythm.extend(neume_rhythm)
            
            # Cadential adjustment
            cadence = identify_cadence(phrase, chant_data.mode)
            apply_cadential_lengthening(phrase_rhythm, cadence)
        
        elif density == 'melismatic':
            # Segment into centos
            centos = segment_melisma(phrase.notes, chant_data.mode)
            phrase_rhythm = []
            
            for cento in centos:
                template = lookup_cento_rhythm(cento, chant_data.mode)
                phrase_rhythm.extend(template)
            
            # Global adjustments
            apex_index = find_apex(phrase.notes)
            phrase_rhythm[apex_index] *= 1.3
            
            # Quilisma, pressus handling
            for i, note in enumerate(phrase.notes):
                if note.has_quilisma:
                    apply_quilisma_timing(phrase_rhythm, i)
                if note.is_pressus:
                    phrase_rhythm[i] *= 1.1
        
        rhythm_sequence.extend(phrase_rhythm)
    
    return rhythm_sequence


def apply_syllabic_rules(phrase, base):
    rhythm = []
    for syllable in phrase.syllables:
        mult = 1.0
        
        # Stress
        if syllable.stress == 'primary':
            mult *= 1.2
        elif syllable.stress == 'secondary':
            mult *= 1.1
        
        # Boundary
        if syllable.is_phrase_final:
            mult *= 1.8
        elif syllable.precedes_major_boundary:
            mult *= 1.3
        
        rhythm.append(base * mult)
    
    return rhythm


def apply_neume_shape(neume, base):
    """Apply internal rhythm to compound neumes"""
    
    if neume.type == 'podatus':  # Low-high
        return [base * 1.0, base * 0.95]  # Slight acceleration into second
    
    elif neume.type == 'clivis':  # High-low
        return [base * 1.1, base * 0.9]  # Weight on first, settling second
    
    elif neume.type == 'torculus':  # Low-high-low
        return [base * 1.0, base * 1.1, base * 0.95]  # Apex emphasis
    
    elif neume.type == 'porrectus':  # High-low-high
        return [base * 1.05, base * 0.85, base * 1.0]  # Brief dip, recovery
    
    elif neume.type == 'scandicus':  # Ascending (3+ notes)
        # Gathering momentum
        count = len(neume.notes)
        return [base * (1.0 - i*0.02) for i in range(count)]
    
    elif neume.type == 'climacus':  # Descending (3+ notes)
        # Cascading
        count = len(neume.notes)
        rhythm = [base * (1.0 - i*0.03) for i in range(count-1)]
        rhythm.append(base * 1.2)  # Arrival lengthening
        return rhythm
    
    else:  # Punctum, virga, etc.
        return [base] * len(neume.notes)
```

---

## VIII. DATABASES REQUIRED

### A. Modal Formula Database

For each mode (I–VIII):

1. **Intonation patterns** (psalm tones)
   - Standard ascent to dominant
   - Variant patterns

2. **Cadential formulae**
   - Final cadences (3–5 variants per mode)
   - Medial cadences (2–3 variants)
   - Pitch sequences + rhythm templates

3. **Termination differentiae** (psalm tones)
   - 6–10 variants per mode
   - Match antiphon opening pitch

### B. Cento Database (melismatic)

For each mode:
- ~20–30 standard melodic formulae
- Opening gestures
- Interior sequences
- Cadential patterns
- Rhythm templates for each
- Compatibility matrix (which centos chain together)

### C. Neume Shape Database

For each neume type:
- Internal rhythm template
- Contextual variations
- Common positions (phrase-initial, phrase-final, etc.)

### D. Liquescence Trigger Database

Phonetic patterns in Latin:
- Nasal + consonant combinations
- Liquid + consonant combinations
- Diphthongs
- Semi-vowel transitions

---

## IX. VALIDATION CRITERIA

### A. Musical Validity

1. **Modal coherence:**
   - All pitches within mode's ambitus
   - Cadences use mode-appropriate formulae
   - Dominant/finalis properly emphasized

2. **Intervallic legality:**
   - No tritones outlined
   - Leaps compensated by contrary stepwise motion
   - Diatonic integrity maintained

### B. Rhythmic Naturalness

1. **Singability:**
   - No extreme duration ratios (avoid >3:1)
   - Phrase lengths allow breathing
   - Tempo fluctuations gradual

2. **Text-music coordination:**
   - Musical accent aligns with word stress (syllabic/neumatic)
   - Phrase boundaries match syntax
   - Cursus patterns honored at cadences

### C. Solesmes Conformity

1. **Ictus placement:**
   - Neumatic group initials
   - Aligned with text stress where possible

2. **Mora vocis application:**
   - Cadential penultimates
   - Episema-marked notes (if manuscript data available)

3. **Non-mensuralism:**
   - No strict 2:1 ratios
   - Equalist tendency with text-driven modification

---

## X. EDGE CASES AND EXCEPTIONS

### A. Tonus Peregrinus

- Two reciting tones (A, then G)
- Switch occurs at verse midpoint (flex)
- Requires special handling in psalm tone algorithm

### B. Mode III Tritone Avoidance

- Dominant is C (not theoretical B)
- Affects cadential formulae
- Reciting tone patterns avoid B in certain contexts

### C. Mode V Bb Usage

- Only in descending contexts (C–Bb–A–G–F)
- Never in ascending lines
- Requires directional analysis before pitch assignment

### D. Liquescent Ambiguity

- Not all nasal/liquid clusters trigger liquescence
- Medieval manuscripts inconsistent
- Heuristic: apply if cluster is intervocalic or phrase-final

### E. Genre-Specific Overrides

**Graduals:**
- More elaborate melismas than standard
- May exceed normal ambitus by third
- Cadential lengthening more pronounced

**Alleluias:**
- Jubilus (wordless melisma) on final syllable
- Often 30–60 notes
- Highly formulaic centonization

**Office Antiphons:**
- Simpler than Mass Propers
- Minimal melismatic extension
- Direct text-music correspondence

---

## XI. IMPLEMENTATION PRIORITIES

### Phase 1: Core Engine
1. Latin text parser (stress, syllables, syntax)
2. Modal framework (finalis, dominant, ambitus per mode)
3. Syllabic rhythm generator (text-accent driven)
4. Basic cadence detection

### Phase 2: Neumatic Handling
1. Neume type classification
2. Phrase zone identification
3. Neumatic rhythm templates
4. Cadential formula database (simplified)

### Phase 3: Melismatic Support
1. Cento pattern matching (initial database: 5–10 centos per mode)
2. Quilisma/pressus detection and timing
3. Apex identification and prolongation
4. Formula chaining logic

### Phase 4: Refinement
1. Liquescence phonetic analysis
2. Full cadential formula database
3. Differentiae system (psalm tones)
4. Cursus pattern recognition
5. Performance smoothing algorithms

### Phase 5: Validation
1. Compare against Solesmes recordings/editions
2. Expert review (musicologists, chanters)
3. Iterative refinement of multipliers/templates
4. Edge case handling

---

## XII. CRITICAL REMINDERS FOR COMPUTATION

1. **Context-dependence**: Same neume type has different rhythm in different phrase positions, modes, genres

2. **Hierarchical structure**: Global (phrase trajectory) modifies local (neume shape) modifies atomic (note duration)

3. **Approximate, not absolute**: Solesmes method is interpretive, not mathematically precise—aim for stylistic plausibility

4. **Database-driven**: Much knowledge encoded in modal formulae, cento patterns—computational success depends on database quality

5. **Gradual refinement**: Start simple (syllabic, single mode), iterate toward complexity (melismatic, full octoechos)

6. **Validation essential**: Human expert review required—computational output is hypothesis, not ground truth

---

## XIII. NEXT STEPS FOR RULE GATHERING

In subsequent conversation, focus on:

1. **Detailed cadential formulae**: Pitch sequences + rhythm templates for all modes (final and medial)

2. **Cento patterns**: Specific melodic formulae for at least Modes I and VIII (most common), with rhythm

3. **Neume rhythm templates**: Precise relative durations for compound neumes in different contexts

4. **Psalm tone mechanics**: Intonation, flex, termination patterns with differentiae variants

5. **Liquescence phonetic rules**: Comprehensive trigger list and execution guidelines

6. **Cursus-cadence mapping**: How phrase-final accentual patterns select cadential formulae

7. **Genre modifiers**: How graduals, alleluias, Office antiphons differ in rhythmic treatment

8. **Manuscript evidence**: If available, specific episema placement rules, St. Gall/Laon nuance notation

---

## DOCUMENT SCOPE

This framework synthesizes:
- Modal theory (8-mode system, laws, constraints)
- Neumatic vocabulary (simple/compound neumes, ornaments)
- Rhythmic interpretation (Solesmes ictus, phrase trajectory, centonization)
- Text-music coordination (Latin prosody, syntactic alignment)
- Computational structure (parsing, processing, rhythm assignment)

**Goal**: Enable heuristic generation of Solesmes-style rhythmic interpretation from:
- Input: Latin text + pitch sequence + mode + neume grouping
- Output: Duration values per note, stylistically consistent with Solesmes editorial practice

**Not included** (requires further specification):
- Exact numerical duration ratios (awaiting corpus analysis)
- Complete formula databases (requires systematic encoding)
- Manuscript-specific nuances (requires paleographic study)

**Next iteration**: Populate databases, refine algorithms, validate against known repertoire.

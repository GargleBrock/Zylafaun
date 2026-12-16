# Gregorian Chant Approximation System - Implementation Specification
## For Visual Studio C# Development

---

## PROJECT GOAL

**Generate stylistically plausible Gregorian chant melodies from arbitrary Latin texts**

- **Input:** Latin text (poetic or liturgical)
- **Processing:** Text analysis → modal melody generation → rhythmic interpretation
- **Output:** GABC notation, MIDI, notation rendering (via VexFlow/WebView2)

**Success Criteria:** Output convinces non-specialist listeners that it falls within Gregorian style

---

## SYSTEM ARCHITECTURE OVERVIEW

```
┌─────────────────────────────────────────────────────────────┐
│                      INPUT LAYER                             │
│  Latin Text → Syllabification → Stress → Phrase Segmentation│
└─────────────────────────────────────────────────────────────┘
                              ↓
┌─────────────────────────────────────────────────────────────┐
│                   GENERATIVE LAYER                           │
│  Modal Constraints → Melody Generation → Rhythm Application  │
│  (Probabilistic neume selection + cadential templates)       │
└─────────────────────────────────────────────────────────────┘
                              ↓
┌─────────────────────────────────────────────────────────────┐
│                     OUTPUT LAYER                             │
│  GABC Format → MIDI → Notation Rendering → Audio (FluidSynth)│
└─────────────────────────────────────────────────────────────┘
```

---

## DATA SOURCES AND THEIR USES

### Source 1: Gregobase (gregobase.selapa.net)

**What it is:**
- Online database of Gregorian chant in GABC format (Gregorio ABC notation)
- Text-based encoding: pitches, neumes, text alignment, modal metadata
- Hundreds of chants from Graduale Romanum and Antiphonale Romanum
- Free access, downloadable files

**What we extract:**

1. **Cadential Formulae (TOP PRIORITY)**
   - **Purpose:** Authentic phrase endings per mode
   - **Method:** 
     - Parse GABC files by mode (I-VIII)
     - Segment by punctuation (phrases)
     - Extract final 5-7 notes before period (final cadence) or comma (medial cadence)
     - Cluster by similarity, rank by frequency
     - Select top 3-5 patterns per mode per type
   - **Data structure:**
     ```json
     {
       "mode": 1,
       "type": "final",
       "patterns": [
         {
           "pitches": ["a", "g", "f", "e", "d"],
           "neumes": ["climacus", "punctum", "punctum"],
           "frequency": 47,
           "examples": ["haec_dies", "puer_natus", ...]
         },
         ...
       ]
     }
     ```

2. **Intonation Patterns (HIGH PRIORITY)**
   - **Purpose:** Characteristic phrase openings per mode
   - **Method:**
     - Extract first 3-5 notes of each chant
     - Cluster and rank
     - Select top 3 per mode
   - **Data structure:** Similar to cadences

3. **Neume Probability Distributions (HIGH PRIORITY)**
   - **Purpose:** Probabilistic neume selection by context
   - **Method:**
     - For each mode, count neume types by position (initial/medial/final)
     - Normalize to probabilities
   - **Data structure:**
     ```json
     {
       "mode": 1,
       "density": "neumatic",
       "initial": {
         "podatus": 0.30,
         "torculus": 0.25,
         "scandicus": 0.20,
         ...
       },
       "medial": { ... },
       "final": { ... }
     }
     ```

4. **Ambitus Statistics (MEDIUM PRIORITY)**
   - **Purpose:** Validate theoretical ranges, identify practical boundaries
   - **Method:** Track highest/lowest pitches per mode in corpus
   - **Data structure:**
     ```json
     {
       "mode": 1,
       "theoretical_ambitus": ["D", "d"],
       "actual_range": {
         "min": "D",
         "max": "d",
         "common_ceiling": "c",
         "common_floor": "D"
       }
     }
     ```

5. **Cento Patterns (OPTIONAL, LOW PRIORITY)**
   - **Purpose:** Pre-formed melodic modules for melismatic generation
   - **Method:**
     - Extract melismatic passages (10+ notes per syllable)
     - Generate sliding windows (7-12 notes)
     - Hash and cluster by frequency
     - Top 5-10 per mode
   - **Data structure:**
     ```json
     {
       "mode": 1,
       "cento_id": "I-C-042",
       "pitches": ["d", "f", "g", "a", "g", "f", "e", "d"],
       "neumes": ["torculus", "porrectus", "climacus"],
       "frequency": 23,
       "context": "gradual_verses_interior"
     }
     ```

**How to access:**
- **Manual download:** Browse site, download individual GABC files
- **Bulk scraping:** (If permitted) automated download of all files
- **Alternative:** Use Cantus Index Melody IDs with Volpiano as supplementary source

**Extraction tool requirements:**
- GABC parser (C# library or custom implementation)
- Pattern matching algorithms (clustering, frequency ranking)
- JSON serialization for output

**Estimated data volume:**
- ~100 chants per mode = 800 total chants to analyze
- Output: 5 small JSON files (<50KB total)

---

### Source 2: Modal Theory (Hard-coded Constants)

**What it is:**
- Theoretical framework for the 8-mode system
- Defines finalis, dominant, ambitus, intervallic structure per mode
- Tritone avoidance rules
- Leap constraints

**What we extract:**
- Nothing (this is definitional knowledge, not corpus data)

**How we use it:**
- Hard-coded constants in C# (enums, structs, or JSON config)

**Data structure:**

```json
{
  "modes": [
    {
      "number": 1,
      "name": "Dorian (Authentic)",
      "type": "authentic",
      "finalis": "D",
      "dominant": "A",
      "third": "F",
      "ambitus_min": "D",
      "ambitus_max": "d",
      "characteristic_intervals": ["M2", "m2", "M2", "M2", "M2", "m2", "M2"],
      "avoid_tritone": true,
      "special_notes": null
    },
    {
      "number": 3,
      "name": "Phrygian (Authentic)",
      "type": "authentic",
      "finalis": "E",
      "dominant": "C",
      "third": "G",
      "ambitus_min": "E",
      "ambitus_max": "e",
      "characteristic_intervals": ["m2", "M2", "M2", "M2", "m2", "M2", "M2"],
      "avoid_tritone": true,
      "special_notes": "Dominant adjusted from B to C to avoid tritone with finalis"
    },
    {
      "number": 5,
      "name": "Lydian (Authentic)",
      "type": "authentic",
      "finalis": "F",
      "dominant": "C",
      "third": "A",
      "ambitus_min": "F",
      "ambitus_max": "f",
      "characteristic_intervals": ["M2", "M2", "M2", "aug4", "M2", "M2", "m2"],
      "avoid_tritone": true,
      "special_notes": "Use Bb in descending passages to avoid F-B tritone"
    },
    {
      "number": 7,
      "name": "Mixolydian (Authentic)",
      "type": "authentic",
      "finalis": "G",
      "dominant": "D",
      "third": "B",
      "ambitus_min": "G",
      "ambitus_max": "g",
      "characteristic_intervals": ["M2", "M2", "m2", "M2", "M2", "m2", "M2"],
      "avoid_tritone": true,
      "special_notes": null
    },
    {
      "number": 2,
      "name": "Hypodorian (Plagal)",
      "type": "plagal",
      "finalis": "D",
      "dominant": "F",
      "third": "A",
      "ambitus_min": "A",
      "ambitus_max": "a",
      "characteristic_intervals": ["M2", "m2", "M2", "M2", "M2", "m2", "M2"],
      "avoid_tritone": true,
      "special_notes": null
    },
    {
      "number": 4,
      "name": "Hypophrygian (Plagal)",
      "type": "plagal",
      "finalis": "E",
      "dominant": "A",
      "third": "C",
      "ambitus_min": "B",
      "ambitus_max": "b",
      "characteristic_intervals": ["m2", "M2", "M2", "M2", "m2", "M2", "M2"],
      "avoid_tritone": true,
      "special_notes": null
    },
    {
      "number": 6,
      "name": "Hypolydian (Plagal)",
      "type": "plagal",
      "finalis": "F",
      "dominant": "A",
      "third": "C",
      "ambitus_min": "C",
      "ambitus_max": "c",
      "characteristic_intervals": ["M2", "M2", "M2", "aug4", "M2", "M2", "m2"],
      "avoid_tritone": true,
      "special_notes": "Use Bb in descending passages"
    },
    {
      "number": 8,
      "name": "Hypomixolydian (Plagal)",
      "type": "plagal",
      "finalis": "G",
      "dominant": "C",
      "third": "E",
      "ambitus_min": "D",
      "ambitus_max": "d",
      "characteristic_intervals": ["M2", "M2", "m2", "M2", "M2", "m2", "M2"],
      "avoid_tritone": true,
      "special_notes": null
    }
  ]
}
```

**Implementation:**
- Load at startup into `Mode` objects
- Use for pitch validation, constraint checking, cadence target identification

---

### Source 3: Solesmes Rhythmic Principles (Literature-derived)

**What it is:**
- Theoretical writings on Solesmes interpretation method
- Dom Mocquereau, Dom Cardine, semiological research
- Principles: ictus, binary/ternary grouping, phrase trajectory, text accent

**What we extract:**
- Rhythm multiplier values (approximate, iteratively refined)
- Zone-based timing (initiation, elaboration, approach, cadence)
- Neume-internal rhythm patterns
- Text-accent influence

**How we use it:**
- Hard-coded rules in rhythm application algorithm
- JSON config for easy tuning

**Data structure:**

```json
{
  "rhythm_rules": {
    "zone_multipliers": {
      "initiation": 1.15,
      "elaboration": 1.0,
      "approach": 0.92,
      "cadence": 1.0
    },
    "cadence_lengthening": {
      "penultimate": 1.4,
      "final": 2.0
    },
    "text_accent": {
      "primary_stress": 1.2,
      "secondary_stress": 1.1,
      "unstressed": 1.0
    },
    "neume_internal_rhythm": {
      "podatus": [1.0, 0.95],
      "clivis": [1.1, 0.9],
      "torculus": [1.0, 1.1, 0.95],
      "porrectus": [1.05, 0.85, 1.0],
      "scandicus_3": [1.0, 0.98, 0.96],
      "climacus_3": [1.0, 0.97, 0.94],
      "scandicus_4": [1.0, 0.98, 0.96, 0.94],
      "climacus_4": [1.0, 0.97, 0.94, 0.92]
    },
    "special_markings": {
      "quilisma": 1.5,
      "liquescence": 0.6,
      "pressus_per_note": 1.1,
      "episema": 1.3
    },
    "phrase_boundary": {
      "major_medial": 1.3,
      "final": 1.8
    }
  }
}
```

**Sources:**
- Dom Eugene Cardine, *Gregorian Semiology* (1982)
- Dom Joseph Gajard, *The Rhythm of Plainsong* (1945)
- Solesmes publications (prefaces to Graduale Romanum)
- Online resources: GregoBase documentation, CMAA articles

**Implementation:**
- Load into `RhythmEngine` class
- Apply hierarchically: zone → text accent → neume type → special markings

---

### Source 4: Latin Prosody Rules (Algorithmic)

**What it is:**
- Rules for Latin syllabification
- Rules for stress placement (penultimate/antepenultimate)
- Cursus pattern identification

**What we extract:**
- Nothing (algorithmic knowledge)

**How we use it:**
- Implement as methods in `LatinTextAnalyzer` class

**Key algorithms:**

1. **Syllabification:**
   - VC-CV pattern (consonant between vowels splits: *pa-ter*)
   - VCC-V pattern (double consonant splits: *mit-to*)
   - V-V (diphthongs stay together: *ae*, *au*, *ei*)
   - Consonant clusters: *str*, *scr*, *spr* stay together

2. **Stress placement:**
   - **Penultimate rule:** If penultimate syllable is heavy (long vowel or closed by consonant), stress falls there
   - **Antepenultimate rule:** If penultimate is light, stress falls on antepenultimate
   - **Monosyllables:** Context-dependent (prepositions unstressed, nouns stressed)

3. **Cursus patterns** (phrase-final accentual rhythms):
   - *Cursus planus*: ´ x x ´ x (*Dóminus vobíscum*)
   - *Cursus tardus*: ´ x x x ´ x
   - *Cursus velox*: ´ x x ´ x x
   - Use to select cadential formula variants (optional refinement)

**Implementation:**
```csharp
public class LatinTextAnalyzer
{
    public List<Syllable> Syllabify(string text);
    public void MarkStress(List<Syllable> syllables);
    public List<Phrase> SegmentByPunctuation(string text);
    public CursusType IdentifyCursus(Phrase phrase);
}

public class Syllable
{
    public string Text { get; set; }
    public bool IsPrimaryStress { get; set; }
    public bool IsSecondaryStress { get; set; }
    public PhoneticsInfo Phonetics { get; set; }  // For liquescence triggers
}

public class Phrase
{
    public List<Syllable> Syllables { get; set; }
    public BoundaryType Boundary { get; set; }  // Final, Medial, Minor
    public CursusType Cursus { get; set; }
}
```

**Reference sources:**
- *Allen & Greenough's New Latin Grammar*
- Online tools: Latin syllabification algorithms (validate against)
- Wiktionary Latin entries (stress markings for validation)

---

### Source 5: Neume Type Definitions (Reference Data)

**What it is:**
- Catalog of Gregorian neume types with structural definitions
- Pitch relationships, graphical forms, neumatic classification

**What we extract:**
- Neume catalog with pitch patterns

**How we use it:**
- Define `Neume` classes/enums
- Use in melody generation (select neume type → generate pitches matching pattern)

**Data structure:**

```json
{
  "neumes": [
    {
      "name": "punctum",
      "type": "simple",
      "note_count": 1,
      "pattern": "single",
      "description": "Single note"
    },
    {
      "name": "virga",
      "type": "simple",
      "note_count": 1,
      "pattern": "single",
      "description": "Single note with upward emphasis"
    },
    {
      "name": "podatus",
      "type": "simple",
      "note_count": 2,
      "pattern": "ascending",
      "interval_range": [1, 3],
      "description": "Two ascending notes (pes)"
    },
    {
      "name": "clivis",
      "type": "simple",
      "note_count": 2,
      "pattern": "descending",
      "interval_range": [1, 3],
      "description": "Two descending notes"
    },
    {
      "name": "scandicus",
      "type": "compound",
      "note_count": 3,
      "pattern": "ascending_stepwise",
      "description": "Three ascending notes (low-mid-high)"
    },
    {
      "name": "climacus",
      "type": "compound",
      "note_count": 3,
      "pattern": "descending_stepwise",
      "description": "Three descending notes (high-mid-low)"
    },
    {
      "name": "torculus",
      "type": "compound",
      "note_count": 3,
      "pattern": "arch",
      "description": "Low-high-low (arch contour)"
    },
    {
      "name": "porrectus",
      "type": "compound",
      "note_count": 3,
      "pattern": "dip",
      "description": "High-low-high (dip-recovery contour)"
    },
    {
      "name": "scandicus_flexus",
      "type": "compound",
      "note_count": 4,
      "pattern": "ascending_then_descending",
      "description": "Scandicus followed by descent"
    },
    {
      "name": "torculus_resupinus",
      "type": "compound",
      "note_count": 4,
      "pattern": "arch_then_ascending",
      "description": "Torculus followed by ascent"
    },
    {
      "name": "quilisma",
      "type": "ornament",
      "note_count": 1,
      "pattern": "ornamental_ascending",
      "description": "Wavy note in ascending leap context"
    },
    {
      "name": "oriscus",
      "type": "ornament",
      "note_count": 1,
      "pattern": "ornamental",
      "description": "Light, oscillating note"
    },
    {
      "name": "pressus",
      "type": "ornament",
      "note_count": 2,
      "pattern": "reiteration",
      "description": "Repeated note (same pitch)"
    }
  ]
}
```

**Sources:**
- GregoBase neume documentation
- *The Interpretation of Plainchant* (Hiley)
- GABC specification documentation

**Implementation:**
```csharp
public enum NeumeType
{
    Punctum, Virga, Podatus, Clivis,
    Scandicus, Climacus, Torculus, Porrectus,
    // ... etc
}

public class Neume
{
    public NeumeType Type { get; set; }
    public List<Pitch> Pitches { get; set; }
    public int NoteCount { get; set; }
    public string Pattern { get; set; }  // "ascending", "arch", etc.
}

public class NeumeGenerator
{
    public Neume GenerateNeume(NeumeType type, Pitch startingPitch, Mode mode);
}
```

---

### Source 6: Liquescence Phonetic Triggers (Algorithmic)

**What it is:**
- Phonetic patterns in Latin that trigger liquescent neumes
- Nasal + consonant, liquid + consonant, diphthongs, semi-vowels

**What we extract:**
- Pattern catalog (list of triggers)

**How we use it:**
- During text analysis, mark syllables that require liquescence
- During melody generation, apply liquescent variant of neume
- During rhythm application, apply grace-note timing

**Data structure:**

```json
{
  "liquescence_triggers": {
    "nasal_consonant_clusters": [
      "nc", "nt", "nd", "ng", "nf", "ns",
      "mc", "mt", "md", "mg", "mf", "ms"
    ],
    "liquid_consonant_clusters": [
      "lc", "lt", "ld", "lg", "lf", "ls",
      "rc", "rt", "rd", "rg", "rf", "rs"
    ],
    "diphthongs": [
      "ae", "au", "ei", "eu", "oe", "ui"
    ],
    "semivowel_transitions": [
      "ia", "ie", "io", "iu",
      "ua", "ue", "ui", "uo"
    ],
    "word_final_nasals": [
      "m", "n"
    ]
  }
}
```

**Implementation:**
```csharp
public class PhoneticsAnalyzer
{
    public bool RequiresLiquescence(Syllable syllable);
    public LiquescenceType GetLiquescenceType(Syllable syllable);
}

public enum LiquescenceType
{
    None,
    NasalConsonant,
    LiquidConsonant,
    Diphthong,
    SemivowelGlide
}
```

**Sources:**
- GABC liquescent neume documentation
- Cardine, *Gregorian Semiology* (chapter on liquescence)
- Latin phonetics reference (Allen & Greenough)

---

## IMPLEMENTATION WORKFLOW

### Phase 1: Data Preparation (Pre-implementation)

**1A. Extract Gregobase Data (Python/C# script)**

**Script tasks:**
1. Download GABC files from Gregobase (manually or via scraping)
2. Parse GABC format
3. Extract patterns:
   - Cadences (final/medial per mode)
   - Intonations (per mode)
   - Neume probabilities (by mode, by position)
   - Ambitus statistics
4. Cluster, rank by frequency
5. Output to JSON files

**Output files:**
- `cadence_patterns.json`
- `intonation_patterns.json`
- `neume_probabilities.json`
- `ambitus_stats.json`
- (Optional) `cento_patterns.json`

**1B. Create Configuration Files (Manual)**

**Files to create:**
- `modal_definitions.json` (from modal theory above)
- `rhythm_rules.json` (from Solesmes principles above)
- `neume_catalog.json` (from neume type definitions above)
- `liquescence_triggers.json` (from phonetic patterns above)

### Phase 2: Core C# Implementation

**Project structure:**
```
ChantGenerator/
├── Data/
│   ├── cadence_patterns.json
│   ├── intonation_patterns.json
│   ├── neume_probabilities.json
│   ├── modal_definitions.json
│   ├── rhythm_rules.json
│   ├── neume_catalog.json
│   └── liquescence_triggers.json
├── Models/
│   ├── Mode.cs
│   ├── Neume.cs
│   ├── Pitch.cs
│   ├── Syllable.cs
│   ├── Phrase.cs
│   ├── Chant.cs
│   └── MusicalEntity.cs
├── Analysis/
│   ├── LatinTextAnalyzer.cs
│   ├── PhoneticsAnalyzer.cs
│   └── CursusDetector.cs
├── Generation/
│   ├── MelodyGenerator.cs
│   ├── NeumeSelector.cs
│   ├── PitchGenerator.cs
│   ├── CadenceInserter.cs
│   └── ConstraintValidator.cs
├── Rhythm/
│   ├── RhythmEngine.cs
│   ├── ZoneAnalyzer.cs
│   └── DurationCalculator.cs
├── Output/
│   ├── GABCRenderer.cs
│   ├── MIDIRenderer.cs
│   └── NotationRenderer.cs (via VexFlow/WebView2)
└── Program.cs (main orchestration)
```

**2A. Models (Data structures)**

```csharp
// Pitch representation
public class Pitch
{
    public string NoteName { get; set; }  // "a", "b", "c", etc.
    public int Octave { get; set; }
    public int StaffPosition { get; set; }
    public Accidental Accidental { get; set; }  // Natural, Flat (for Bb)
    
    public static Pitch FromGABC(string gabcPitch);
    public int SemitoneDistance(Pitch other);
    public Pitch StepwiseNeighbor(Direction direction, Mode mode);
}

// Mode definition
public class Mode
{
    public int Number { get; set; }
    public string Name { get; set; }
    public ModeType Type { get; set; }  // Authentic, Plagal
    public Pitch Finalis { get; set; }
    public Pitch Dominant { get; set; }
    public Pitch Third { get; set; }
    public Pitch AmbitusMin { get; set; }
    public Pitch AmbitusMax { get; set; }
    public bool AvoidTritone { get; set; }
    public string SpecialNotes { get; set; }
    
    public bool IsWithinAmbitus(Pitch pitch);
    public bool ViolatesTritone(List<Pitch> pitchSequence);
}

// Neume
public class Neume
{
    public NeumeType Type { get; set; }
    public List<Pitch> Pitches { get; set; }
    public bool IsLiquescent { get; set; }
    public bool HasQuilisma { get; set; }
    public bool HasEpisema { get; set; }
    
    public int NoteCount => Pitches.Count;
}

// Syllable
public class Syllable
{
    public string Text { get; set; }
    public bool IsPrimaryStress { get; set; }
    public bool IsSecondaryStress { get; set; }
    public LiquescenceType Liquescence { get; set; }
    public Neume AssociatedNeume { get; set; }  // Set during generation
}

// Phrase
public class Phrase
{
    public List<Syllable> Syllables { get; set; }
    public BoundaryType Boundary { get; set; }  // Final, MedialMajor, MedialMinor
    public CursusType Cursus { get; set; }
    public List<Neume> Neumes { get; set; }  // Set during generation
    public List<double> Durations { get; set; }  // Set during rhythm application
}

// Chant (full composition)
public class Chant
{
    public string SourceText { get; set; }
    public Mode Mode { get; set; }
    public DensityType Density { get; set; }  // Syllabic, Neumatic, Melismatic
    public List<Phrase> Phrases { get; set; }
    
    public List<Pitch> GetAllPitches();
    public List<double> GetAllDurations();
    public string ToGABC();
    public byte[] ToMIDI();
}
```

**2B. Analysis Layer**

```csharp
public class LatinTextAnalyzer
{
    public List<Syllable> Syllabify(string text)
    {
        // Algorithm: VC-CV, VCC-V patterns
        // Handle diphthongs, consonant clusters
    }
    
    public void MarkStress(List<Syllable> syllables)
    {
        // Penultimate/antepenultimate rules
        // Word boundaries, monosyllable handling
    }
    
    public List<Phrase> SegmentByPunctuation(string text, List<Syllable> syllables)
    {
        // Period → Final boundary
        // Semicolon → MedialMajor
        // Comma → MedialMinor
    }
}

public class PhoneticsAnalyzer
{
    private Dictionary<string, LiquescenceType> _triggers;
    
    public PhoneticsAnalyzer(string triggersJsonPath)
    {
        // Load liquescence_triggers.json
    }
    
    public void AnalyzePhoneticsForLiquescence(List<Syllable> syllables)
    {
        // Check each syllable for nasal+consonant, liquid, diphthong
        // Set syllable.Liquescence property
    }
}
```

**2C. Generation Layer**

```csharp
public class MelodyGenerator
{
    private Mode _mode;
    private Random _random;
    private NeumeSelector _neumeSelector;
    private PitchGenerator _pitchGenerator;
    private CadenceInserter _cadenceInserter;
    private ConstraintValidator _validator;
    
    public MelodyGenerator(Mode mode, string dataDirectory)
    {
        _mode = mode;
        // Load pattern databases from JSON
        _neumeSelector = new NeumeSelector(mode, dataDirectory);
        _pitchGenerator = new PitchGenerator(mode);
        _cadenceInserter = new CadenceInserter(mode, dataDirectory);
        _validator = new ConstraintValidator(mode);
    }
    
    public void GenerateMelody(Chant chant)
    {
        foreach (var phrase in chant.Phrases)
        {
            GeneratePhrase(phrase);
        }
    }
    
    private void GeneratePhrase(Phrase phrase)
    {
        // 1. Add intonation (if phrase-initial)
        if (phrase.IsInitial)
        {
            var intonation = _cadenceInserter.GetIntonation();
            phrase.Neumes.AddRange(intonation);
        }
        
        // 2. Generate interior
        for (int i = intonationLength; i < phrase.Syllables.Count - cadenceLength; i++)
        {
            var syllable = phrase.Syllables[i];
            var position = ClassifyPosition(i, phrase.Syllables.Count);
            var neumeType = _neumeSelector.SelectNeume(position, chant.Density);
            
            var currentPitch = phrase.Neumes.Last().Pitches.Last();
            var neume = _pitchGenerator.GenerateNeume(neumeType, currentPitch, syllable);
            
            // Validate constraints
            if (!_validator.IsValid(phrase.Neumes.SelectMany(n => n.Pitches).ToList()))
            {
                // Backtrack or retry
                continue;
            }
            
            phrase.Neumes.Add(neume);
        }
        
        // 3. Add cadence
        var cadence = _cadenceInserter.GetCadence(phrase.Boundary);
        phrase.Neumes.AddRange(cadence);
    }
}

public class NeumeSelector
{
    private Dictionary<Position, Dictionary<NeumeType, double>> _probabilities;
    
    public NeumeSelector(Mode mode, string dataDirectory)
    {
        // Load neume_probabilities.json
        // Filter by mode
    }
    
    public NeumeType SelectNeume(Position position, DensityType density)
    {
        // Weighted random selection based on probabilities
        var probs = _probabilities[position];
        return WeightedRandomChoice(probs);
    }
}

public class PitchGenerator
{
    private Mode _mode;
    
    public Neume GenerateNeume(NeumeType type, Pitch startingPitch, Syllable syllable)
    {
        var neume = new Neume { Type = type };
        
        switch (type)
        {
            case NeumeType.Punctum:
                neume.Pitches = new List<Pitch> { startingPitch };
                break;
            
            case NeumeType.Podatus:
                var higher = startingPitch.StepwiseNeighbor(Direction.Up, _mode);
                neume.Pitches = new List<Pitch> { startingPitch, higher };
                break;
            
            case NeumeType.Torculus:
                var mid = startingPitch.StepwiseNeighbor(Direction.Up, _mode, steps: 1-2);
                var returnPitch = mid.StepwiseNeighbor(Direction.Down, _mode);
                neume.Pitches = new List<Pitch> { startingPitch, mid, returnPitch };
                break;
            
            // ... etc for all neume types
        }
        
        // Apply liquescence if required
        if (syllable.Liquescence != LiquescenceType.None)
        {
            neume.IsLiquescent = true;
        }
        
        return neume;
    }
}

public class CadenceInserter
{
    private List<CadencePattern> _finalCadences;
    private List<CadencePattern> _medialCadences;
    private List<IntonationPattern> _intonations;
    
    public CadenceInserter(Mode mode, string dataDirectory)
    {
        // Load cadence_patterns.json and intonation_patterns.json
        // Filter by mode
    }
    
    public List<Neume> GetIntonation()
    {
        var pattern = _intonations[_random.Next(_intonations.Count)];
        return ConvertPatternToNeumes(pattern);
    }
    
    public List<Neume> GetCadence(BoundaryType boundary)
    {
        var patterns = boundary == BoundaryType.Final ? _finalCadences : _medialCadences;
        var pattern = WeightedRandomChoice(patterns);  // Use frequency weights
        return ConvertPatternToNeumes(pattern);
    }
    
    private List<Neume> ConvertPatternToNeumes(CadencePattern pattern)
    {
        // Convert pitch strings + neume type strings to actual Neume objects
    }
}

public class ConstraintValidator
{
    private Mode _mode;
    
    public bool IsValid(List<Pitch> pitchSequence)
    {
        // Check ambitus
        if (pitchSequence.Any(p => !_mode.IsWithinAmbitus(p)))
            return false;
        
        // Check tritone
        if (_mode.ViolatesTritone(pitchSequence))
            return false;
        
        // Check leap compensation (optional, more sophisticated)
        
        return true;
    }
}
```

**2D. Rhythm Layer**

```csharp
public class RhythmEngine
{
    private RhythmRules _rules;
    private ZoneAnalyzer _zoneAnalyzer;
    private DurationCalculator _durationCalculator;
    
    public RhythmEngine(string rulesJsonPath)
    {
        // Load rhythm_rules.json
        _rules = JsonConvert.DeserializeObject<RhythmRules>(File.ReadAllText(rulesJsonPath));
        _zoneAnalyzer = new ZoneAnalyzer();
        _durationCalculator = new DurationCalculator(_rules);
    }
    
    public void ApplyRhythm(Chant chant)
    {
        foreach (var phrase in chant.Phrases)
        {
            ApplyPhraseRhythm(phrase, chant.Density);
        }
    }
    
    private void ApplyPhraseRhythm(Phrase phrase, DensityType density)
    {
        var zones = _zoneAnalyzer.PartitionPhrase(phrase);
        var durations = new List<double>();
        
        foreach (var zone in zones)
        {
            var zoneMult = _rules.ZoneMultipliers[zone.Type];
            
            foreach (var neume in zone.Neumes)
            {
                var syllable = phrase.Syllables[neume.SyllableIndex];
                var neumeDurations = _durationCalculator.CalculateNeumeDurations(
                    neume, 
                    syllable, 
                    zoneMult, 
                    zone.Type, 
                    density
                );
                
                durations.AddRange(neumeDurations);
            }
        }
        
        phrase.Durations = durations;
    }
}

public class ZoneAnalyzer
{
    public List<PhraseZone> PartitionPhrase(Phrase phrase)
    {
        var totalNeumes = phrase.Neumes.Count;
        
        return new List<PhraseZone>
        {
            new PhraseZone 
            { 
                Type = ZoneType.Initiation, 
                Neumes = phrase.Neumes.Take((int)(totalNeumes * 0.20)).ToList() 
            },
            new PhraseZone 
            { 
                Type = ZoneType.Elaboration, 
                Neumes = phrase.Neumes.Skip((int)(totalNeumes * 0.20))
                                      .Take((int)(totalNeumes * 0.50)).ToList() 
            },
            new PhraseZone 
            { 
                Type = ZoneType.Approach, 
                Neumes = phrase.Neumes.Skip((int)(totalNeumes * 0.70))
                                      .Take((int)(totalNeumes * 0.20)).ToList() 
            },
            new PhraseZone 
            { 
                Type = ZoneType.Cadence, 
                Neumes = phrase.Neumes.TakeLast((int)(totalNeumes * 0.10)).ToList() 
            }
        };
    }
}

public class DurationCalculator
{
    private RhythmRules _rules;
    
    public List<double> CalculateNeumeDurations(
        Neume neume, 
        Syllable syllable, 
        double zoneMult, 
        ZoneType zone,
        DensityType density)
    {
        var baseDuration = 1.0;
        var durations = new List<double>();
        
        // Get neume-internal rhythm template
        var neumeRhythm = _rules.NeumeInternalRhythm.ContainsKey(neume.Type.ToString())
            ? _rules.NeumeInternalRhythm[neume.Type.ToString()]
            : Enumerable.Repeat(1.0, neume.NoteCount).ToArray();
        
        for (int i = 0; i < neume.NoteCount; i++)
        {
            var duration = baseDuration * zoneMult * neumeRhythm[i];
            
            // Text accent (syllabic/neumatic only)
            if (density != DensityType.Melismatic && i == 0)  // First note of neume
            {
                if (syllable.IsPrimaryStress)
                    duration *= _rules.TextAccent["primary_stress"];
                else if (syllable.IsSecondaryStress)
                    duration *= _rules.TextAccent["secondary_stress"];
            }
            
            // Special markings
            if (neume.HasQuilisma && i == neume.QuilismaIndex)
                duration *= _rules.SpecialMarkings["quilisma"];
            
            if (neume.IsLiquescent && i == neume.NoteCount - 1)
                duration *= _rules.SpecialMarkings["liquescence"];
            
            // Cadence lengthening
            if (zone == ZoneType.Cadence)
            {
                var notesFromEnd = neume.NoteCount - i - 1;
                if (notesFromEnd == 1)
                    duration *= _rules.CadenceLengthening["penultimate"];
                else if (notesFromEnd == 0)
                    duration *= _rules.CadenceLengthening["final"];
            }
            
            durations.Add(duration);
        }
        
        return durations;
    }
}

public class RhythmRules
{
    public Dictionary<string, double> ZoneMultipliers { get; set; }
    public Dictionary<string, double> CadenceLengthening { get; set; }
    public Dictionary<string, double> TextAccent { get; set; }
    public Dictionary<string, double[]> NeumeInternalRhythm { get; set; }
    public Dictionary<string, double> SpecialMarkings { get; set; }
    public Dictionary<string, double> PhraseBoundary { get; set; }
}
```

**2E. Output Layer**

```csharp
public class GABCRenderer
{
    public string RenderToGABC(Chant chant)
    {
        var sb = new StringBuilder();
        
        // Header
        sb.AppendLine($"mode: {chant.Mode.Number};");
        sb.AppendLine("%%");
        
        // Body
        foreach (var phrase in chant.Phrases)
        {
            for (int i = 0; i < phrase.Syllables.Count; i++)
            {
                var syllable = phrase.Syllables[i];
                var neume = phrase.Neumes[i];
                
                // Syllable text
                sb.Append(syllable.Text);
                sb.Append("(");
                
                // Pitches
                foreach (var pitch in neume.Pitches)
                {
                    sb.Append(pitch.ToGABC());
                    
                    // Special markings
                    if (neume.HasEpisema)
                        sb.Append("_");
                    if (neume.IsLiquescent)
                        sb.Append("~");
                }
                
                sb.Append(") ");
            }
            
            // Phrase boundary
            if (phrase.Boundary == BoundaryType.Final)
                sb.Append("(:) ");
            else
                sb.Append("(,) ");
        }
        
        return sb.ToString();
    }
}

public class MIDIRenderer
{
    public byte[] RenderToMIDI(Chant chant, int tempo = 120)
    {
        // Use NAudio or similar library
        // Convert pitches to MIDI note numbers
        // Convert durations to MIDI ticks
        // Generate single-track MIDI file
    }
}

public class NotationRenderer
{
    // Using VexFlow via WebView2 (as in your existing system)
    public void RenderToSVG(Chant chant, string outputPath)
    {
        var vexFlowScript = GenerateVexFlowScript(chant);
        // Execute in WebView2, capture SVG output
    }
    
    private string GenerateVexFlowScript(Chant chant)
    {
        // Convert Chant to VexFlow StaveNote objects
        // Return JavaScript that renders notation
    }
}
```

**2F. Main Orchestration**

```csharp
public class Program
{
    static void Main(string[] args)
    {
        // Configuration
        var dataDirectory = "./Data";
        var mode = Mode.LoadFromJson(Path.Combine(dataDirectory, "modal_definitions.json"), 1);
        
        // Input
        var inputText = @"
            Gloria Patri, et Filio, 
            et Spiritui Sancto.
            Sicut erat in principio, 
            et nunc, et semper, 
            et in saecula saeculorum. Amen.
        ";
        
        // Analysis
        var textAnalyzer = new LatinTextAnalyzer();
        var syllables = textAnalyzer.Syllabify(inputText);
        textAnalyzer.MarkStress(syllables);
        var phrases = textAnalyzer.SegmentByPunctuation(inputText, syllables);
        
        var phoneticsAnalyzer = new PhoneticsAnalyzer(
            Path.Combine(dataDirectory, "liquescence_triggers.json"));
        phoneticsAnalyzer.AnalyzePhoneticsForLiquescence(syllables);
        
        // Create Chant object
        var chant = new Chant
        {
            SourceText = inputText,
            Mode = mode,
            Density = DensityType.Neumatic,
            Phrases = phrases
        };
        
        // Generation
        var melodyGenerator = new MelodyGenerator(mode, dataDirectory);
        melodyGenerator.GenerateMelody(chant);
        
        // Rhythm
        var rhythmEngine = new RhythmEngine(
            Path.Combine(dataDirectory, "rhythm_rules.json"));
        rhythmEngine.ApplyRhythm(chant);
        
        // Output
        var gabcRenderer = new GABCRenderer();
        var gabc = gabcRenderer.RenderToGABC(chant);
        File.WriteAllText("output.gabc", gabc);
        
        var midiRenderer = new MIDIRenderer();
        var midi = midiRenderer.RenderToMIDI(chant);
        File.WriteAllBytes("output.mid", midi);
        
        var notationRenderer = new NotationRenderer();
        notationRenderer.RenderToSVG(chant, "output.svg");
        
        Console.WriteLine("Chant generated successfully!");
        Console.WriteLine($"Mode: {chant.Mode.Name}");
        Console.WriteLine($"Total pitches: {chant.GetAllPitches().Count}");
        Console.WriteLine($"Total duration: {chant.GetAllDurations().Sum()} beats");
    }
}
```

### Phase 3: Testing and Validation

**3A. Unit Tests**

```csharp
[TestFixture]
public class LatinTextAnalyzerTests
{
    [Test]
    public void Syllabify_SimpleWord_CorrectSyllables()
    {
        var analyzer = new LatinTextAnalyzer();
        var result = analyzer.Syllabify("Dominus");
        Assert.AreEqual(3, result.Count);
        Assert.AreEqual("Do", result[0].Text);
        Assert.AreEqual("mi", result[1].Text);
        Assert.AreEqual("nus", result[2].Text);
    }
    
    [Test]
    public void MarkStress_PenultimateHeavy_CorrectStress()
    {
        var syllables = new List<Syllable>
        {
            new Syllable { Text = "Pa" },
            new Syllable { Text = "ter" }
        };
        var analyzer = new LatinTextAnalyzer();
        analyzer.MarkStress(syllables);
        Assert.IsFalse(syllables[0].IsPrimaryStress);
        Assert.IsTrue(syllables[1].IsPrimaryStress);
    }
}

[TestFixture]
public class MelodyGeneratorTests
{
    [Test]
    public void GenerateMelody_ModeI_ValidPitches()
    {
        var mode = GetTestMode(1);
        var chant = GetTestChant(mode);
        var generator = new MelodyGenerator(mode, "./Data");
        
        generator.GenerateMelody(chant);
        
        var allPitches = chant.GetAllPitches();
        Assert.IsTrue(allPitches.All(p => mode.IsWithinAmbitus(p)));
        Assert.IsFalse(mode.ViolatesTritone(allPitches));
    }
}
```

**3B. Perceptual Testing**

1. Generate 10-20 chants from diverse Latin texts
2. Render to audio (FluidSynth with Gregorian soundfont)
3. Present to listeners (mixed backgrounds)
4. Collect feedback on:
   - "Does this sound like Gregorian chant?" (yes/no)
   - "What sounds wrong/off?" (open-ended)
5. Identify common issues:
   - Melodic: too many leaps, implausible intervals, wrong cadences
   - Rhythmic: too mechanical, wrong emphasis, unnatural flow
6. Iterate on generation rules and rhythm multipliers

**3C. Corpus Comparison**

1. Generate 100 phrases in Mode I
2. Extract statistics:
   - Interval frequency (M2, m2, M3, etc.)
   - Neume type distribution
   - Ambitus usage histogram
   - Cadence target distribution
3. Compare against Gregobase Mode I corpus statistics
4. Adjust generation probabilities to match corpus profile

---

## DATA FILE SPECIFICATIONS

### cadence_patterns.json

```json
{
  "modes": [
    {
      "mode": 1,
      "final_cadences": [
        {
          "id": "I-F-001",
          "pitches": ["a", "g", "f", "e", "d"],
          "neumes": ["climacus", "punctum", "punctum"],
          "frequency": 47,
          "weight": 0.50,
          "examples": ["haec_dies", "puer_natus"]
        },
        {
          "id": "I-F-002",
          "pitches": ["f", "e", "d"],
          "neumes": ["climacus"],
          "frequency": 28,
          "weight": 0.30,
          "examples": ["ad_te_levavi"]
        },
        {
          "id": "I-F-003",
          "pitches": ["c", "a", "g", "f", "e", "d"],
          "neumes": ["climacus", "climacus"],
          "frequency": 19,
          "weight": 0.20,
          "examples": ["resurrexi"]
        }
      ],
      "medial_cadences": [
        {
          "id": "I-M-001",
          "pitches": ["g", "a"],
          "neumes": ["podatus"],
          "frequency": 62,
          "weight": 0.60,
          "examples": ["dominus_vobiscum"]
        },
        {
          "id": "I-M-002",
          "pitches": ["e", "f"],
          "neumes": ["podatus"],
          "frequency": 41,
          "weight": 0.40,
          "examples": ["et_cum_spiritu"]
        }
      ]
    }
    // ... modes 2-8
  ]
}
```

### intonation_patterns.json

```json
{
  "modes": [
    {
      "mode": 1,
      "patterns": [
        {
          "id": "I-I-001",
          "pitches": ["d", "f", "g", "a"],
          "neumes": ["podatus", "podatus"],
          "frequency": 53,
          "weight": 0.55,
          "examples": ["introit_ad_te"]
        },
        {
          "id": "I-I-002",
          "pitches": ["d", "e", "f", "g", "a"],
          "neumes": ["scandicus", "podatus"],
          "frequency": 31,
          "weight": 0.30,
          "examples": ["communion_dicite"]
        },
        {
          "id": "I-I-003",
          "pitches": ["d", "f", "a"],
          "neumes": ["salicus"],
          "frequency": 15,
          "weight": 0.15,
          "examples": ["gradual_haec_dies"]
        }
      ]
    }
    // ... modes 2-8
  ]
}
```

### neume_probabilities.json

```json
{
  "modes": [
    {
      "mode": 1,
      "density": "neumatic",
      "initial": {
        "podatus": 0.30,
        "torculus": 0.25,
        "scandicus": 0.20,
        "punctum": 0.15,
        "virga": 0.10
      },
      "medial": {
        "torculus": 0.22,
        "porrectus": 0.18,
        "podatus": 0.15,
        "climacus": 0.15,
        "clivis": 0.15,
        "punctum": 0.15
      },
      "final": {
        "climacus": 0.35,
        "clivis": 0.25,
        "punctum": 0.20,
        "torculus": 0.10,
        "virga": 0.10
      }
    }
    // ... modes 2-8, different densities
  ]
}
```

---

## DEPENDENCIES AND LIBRARIES

### C# Libraries

1. **Newtonsoft.Json** (or System.Text.Json)
   - Purpose: Load/parse JSON configuration files
   - Usage: Deserialize modal definitions, cadence patterns, etc.

2. **NAudio** (or CSCore, DryWetMidi)
   - Purpose: MIDI file generation
   - Usage: Convert pitch/duration data to MIDI format

3. **WebView2** (Microsoft.Web.WebView2)
   - Purpose: Render VexFlow notation
   - Usage: Execute JavaScript, capture SVG output

4. **FluidSynth.NET** (or managed wrapper)
   - Purpose: Audio rendering
   - Usage: Play generated MIDI with Gregorian soundfont
   - Note: Requires FluidSynth DLLs (x64/x86)

### External Resources

1. **Gregorian Soundfont**
   - Source: MuseScore community, freepats.zenvoid.org
   - Recommended: "FluidR3_GM.sf2" or specialized Gregorian organ font
   - Usage: Realistic chant playback

2. **VexFlow Library**
   - Source: vexflow.com, CDN or local copy
   - Usage: Music notation rendering
   - Integration: Via WebView2 JavaScript execution

---

## DEVELOPMENT PHASES AND MILESTONES

### Milestone 1: Data Extraction (Week 1-2)

- [ ] Download Gregobase GABC files (~100 chants per mode)
- [ ] Implement GABC parser
- [ ] Extract cadence patterns (top 5 per mode, final/medial)
- [ ] Extract intonation patterns (top 3 per mode)
- [ ] Extract neume probabilities (by mode, by position)
- [ ] Generate JSON output files
- [ ] Validate against known chants (manual spot-checks)

### Milestone 2: Core Models (Week 3)

- [ ] Implement Pitch, Mode, Neume, Syllable, Phrase, Chant classes
- [ ] Unit tests for data structures
- [ ] Load modal definitions from JSON
- [ ] Pitch arithmetic (semitone distance, stepwise neighbors)
- [ ] Modal constraint validation (ambitus, tritone)

### Milestone 3: Text Analysis (Week 4)

- [ ] Implement LatinTextAnalyzer (syllabification, stress marking)
- [ ] Unit tests for Latin prosody rules
- [ ] Implement PhoneticsAnalyzer (liquescence triggers)
- [ ] Phrase segmentation by punctuation
- [ ] Integration test: arbitrary Latin text → structured data

### Milestone 4: Melody Generation (Week 5-6)

- [ ] Implement NeumeSelector (probabilistic selection)
- [ ] Implement PitchGenerator (neume-specific pitch patterns)
- [ ] Implement CadenceInserter (template-based insertion)
- [ ] Implement ConstraintValidator (backtracking on violations)
- [ ] Integration test: generate melodies for 10 sample texts
- [ ] Validate: all pitches within ambitus, no tritones

### Milestone 5: Rhythm Application (Week 7)

- [ ] Implement ZoneAnalyzer (phrase partitioning)
- [ ] Implement DurationCalculator (hierarchical multipliers)
- [ ] Load rhythm_rules.json
- [ ] Apply zone-based, text-accent, neume-internal, cadential timing
- [ ] Integration test: generate rhythms for melodies from Milestone 4

### Milestone 6: Output Rendering (Week 8)

- [ ] Implement GABCRenderer
- [ ] Implement MIDIRenderer (NAudio integration)
- [ ] Implement NotationRenderer (VexFlow/WebView2)
- [ ] FluidSynth integration for audio playback
- [ ] Test: full pipeline (text → GABC, MIDI, SVG, audio)

### Milestone 7: Validation and Refinement (Week 9-10)

- [ ] Generate 20 diverse chants
- [ ] Perceptual testing (listener feedback)
- [ ] Corpus statistical comparison (interval/neume distributions)
- [ ] Identify and fix common issues:
  - Melodic implausibility (too many leaps, wrong intervals)
  - Rhythmic unnaturalness (mechanical, wrong emphases)
- [ ] Iterate on generation probabilities and rhythm multipliers
- [ ] Expert review (chant scholar or experienced chanter)

### Milestone 8: UI/UX Polish (Week 11)

- [ ] Simple GUI (WPF or console with menu)
- [ ] Input: text area for Latin text, mode selector, density selector
- [ ] Output: display GABC, play audio, show notation
- [ ] Save/export options (GABC, MIDI, SVG files)

---

## SUCCESS CRITERIA

**Technical:**
- All generated melodies respect modal constraints (100% compliance)
- No tritone violations (100% compliance)
- Cadences use mode-appropriate patterns (>90% match corpus)
- Neume distributions approximate corpus statistics (within 10% variance)

**Perceptual:**
- Non-specialist listeners: >80% judge output as "sounds like Gregorian chant"
- Specialist listeners: >60% judge output as "plausible, though not scholarly authentic"
- Common criticisms identified and addressed in iteration

**Functional:**
- Generate chant from arbitrary Latin text in <5 seconds
- Output in multiple formats (GABC, MIDI, notation, audio)
- Stable, no crashes on valid input

---

## FUTURE ENHANCEMENTS (Post-MVP)

1. **Multiple density modes:** Automatic detection (syllable count, genre hints)
2. **Psalm tone system:** Dedicated intonation-recitation-termination structure
3. **Genre-specific templates:** Gradual vs. alleluia vs. antiphon characteristics
4. **User-editable patterns:** GUI to add/modify cadence/intonation templates
5. **Machine learning refinement:** Train on corpus to improve probabilities
6. **Manuscript style variants:** Solesmes vs. semiological interpretation options
7. **Polyphonic extension:** Generate simple organum (parallel 4ths/5ths)

---

## CRITICAL NOTES FOR IMPLEMENTATION

1. **Start simple, iterate:** Begin with Mode I only, neumatic density, validate thoroughly before adding modes 2-8

2. **Probabilistic robustness:** Ensure variety in output—multiple runs on same text should produce different (but equally valid) melodies

3. **Constraint validation is key:** Backtracking/retry logic essential when generation violates modal rules

4. **Rhythm is approximate:** Don't over-engineer precision—Solesmes method itself is interpretive, not mathematically exact

5. **Perceptual validation trumps analytical:** If it sounds good to listeners, technical deviations from corpus statistics are acceptable

6. **Data quality matters:** Invest time in Gregobase extraction—accurate patterns are foundation of entire system

7. **Modularity:** Keep analysis/generation/rhythm/output layers cleanly separated for easy testing and refinement

---

## REFERENCES

**Primary Sources:**
- Gregobase: https://gregobase.selapa.net
- Cantus Database: https://cantus.uwaterloo.ca
- Cantus Index: https://cantusindex.org

**Theoretical Resources:**
- Dom Eugene Cardine, *Gregorian Semiology* (1982)
- David Hiley, *Western Plainchant: A Handbook* (1993)
- Solesmes editions: *Graduale Romanum*, *Antiphonale Romanum*
- GregoBase documentation on GABC format

**Technical:**
- GABC specification: http://gregorio-project.github.io/gabc/
- VexFlow: https://www.vexflow.com/
- NAudio: https://github.com/naudio/NAudio
- FluidSynth: https://www.fluidsynth.org/

---

## FINAL CHECKLIST FOR SUBMISSION

**Data Files to Create:**
- [ ] `modal_definitions.json` (hard-coded from theory)
- [ ] `rhythm_rules.json` (hard-coded from Solesmes principles)
- [ ] `neume_catalog.json` (hard-coded from neume definitions)
- [ ] `liquescence_triggers.json` (hard-coded from phonetics)

**Data Files to Extract (from Gregobase):**
- [ ] `cadence_patterns.json` (extracted, top 5 per mode)
- [ ] `intonation_patterns.json` (extracted, top 3 per mode)
- [ ] `neume_probabilities.json` (extracted, statistical)
- [ ] `ambitus_stats.json` (extracted, validation data)

**C# Project Components:**
- [ ] Models/ (Pitch, Mode, Neume, Syllable, Phrase, Chant)
- [ ] Analysis/ (LatinTextAnalyzer, PhoneticsAnalyzer)
- [ ] Generation/ (MelodyGenerator, NeumeSelector, PitchGenerator, CadenceInserter, ConstraintValidator)
- [ ] Rhythm/ (RhythmEngine, ZoneAnalyzer, DurationCalculator)
- [ ] Output/ (GABCRenderer, MIDIRenderer, NotationRenderer)
- [ ] Program.cs (orchestration)
- [ ] Unit tests (NUnit or xUnit)

**External Dependencies:**
- [ ] Newtonsoft.Json (NuGet)
- [ ] NAudio (NuGet)
- [ ] Microsoft.Web.WebView2 (NuGet)
- [ ] FluidSynth DLLs (manual, platform-specific)
- [ ] Gregorian soundfont (.sf2 file)
- [ ] VexFlow library (CDN or local)

**Documentation:**
- [ ] README.md (setup instructions, usage examples)
- [ ] ARCHITECTURE.md (system design overview)
- [ ] DATA_SOURCES.md (how data was gathered/extracted)
- [ ] API_REFERENCE.md (class/method documentation)

---

**This specification provides everything needed to implement the Gregorian chant approximation system in Visual Studio C#. All sources, uses, algorithms, data structures, and implementation phases are detailed for direct translation into code.**

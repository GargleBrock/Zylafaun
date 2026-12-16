# Rhythms in Western Classical Music
## Implementation-Ready Catalog v1.0

## 1. Scope

This catalog covers named rhythmic cells, dance-derived templates, recurring accompaniment families, metrical procedures, and compositional processes used in Western art music from the medieval period through the twentieth and twenty-first centuries.

It does **not** assert that every named dance or genre is a single rhythm. The implementation must distinguish:

```text
FixedCell       finite onset/duration geometry
PatternFamily   related realizations sharing a recognizable geometry or function
StyleTemplate   constrained grammar with meter, roles, patterns, accents, and phrase rules
Process         operation applied to rhythmic material
NotationSystem  historically specific system for interpreting durations
```

This file is a classical-music subset and companion to `parameterized_rhythm_templates_implementation.md`.

---

## 2. Canonical Representation

### 2.1 Integer pulse grid

Default resolution:

```text
quarter = 4 pulses
eighth = 2 pulses
sixteenth = 1 pulse
```

Compound and historical meters may override this. Catalog geometry is normalized before rendering.

### 2.2 Core records

```csharp
public enum RhythmCatalogKind
{
    FixedCell,
    PatternFamily,
    StyleTemplate,
    Process,
    NotationSystem
}

public enum CatalogMaturity
{
    Executable,      // sufficient data for direct generation
    Functional,      // generates characteristic but incomplete results
    Skeleton,        // constraints known; corpus still required
    CatalogOnly      // registered name and classification only
}

public readonly record struct AccentPoint(int Pulse, double Weight);

public sealed record RhythmGeometry(
    string Id,
    int CycleUnits,
    IReadOnlyList<int> Onsets,
    IReadOnlyList<int> InterOnsetUnits,
    IReadOnlyList<AccentPoint> Accents);

public sealed record MeterProfile(
    int Numerator,
    int Denominator,
    IReadOnlyList<int> AdditiveGroups,
    int PulsesPerNotatedBeat);

public sealed record ClassicalRhythmEntry(
    string Id,
    string DisplayName,
    RhythmCatalogKind Kind,
    string Period,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<MeterProfile> AllowedMeters,
    string? GeometryId,
    IReadOnlyList<string> PatternFamilyIds,
    IReadOnlyList<string> ProcessIds,
    CatalogMaturity Maturity,
    IReadOnlySet<string> Tags);
```

### 2.3 Event representation

```csharp
public sealed record RhythmEvent(
    int Pulse,
    int GatePulses,
    double MetricAccent,
    double CellAccent,
    double StyleAccent,
    double PhraseAccent,
    string SourceId);
```

Onset, sounding duration, accent, articulation, and metrical position remain independent.

### 2.4 Compact notation in this catalog

```text
L = long duration, normalized as 2 units
S = short duration, normalized as 1 unit
X = accented attack
x = unaccented attack
. = continuation or silence on the current grid
> = preferred stress
| = barline
() = optional event or variant
```

An onset list always includes the cycle length separately. For example:

```text
CycleUnits: 4
Onsets: [0,1,3]
InterOnsetUnits: [1,2,1]
```

---

## 3. Medieval Fixed Cells: Rhythmic Modes

These are normalized generative cells. Phrase endings and ligature interpretation may change surface values.

| ID | Name | Durations | Cycle | Onsets | Maturity |
|---|---|---:|---:|---:|---|
| `Medieval.Mode1` | Mode I / trochaic | `[2,1]` | 3 | `[0,2]` | Executable |
| `Medieval.Mode2` | Mode II / iambic | `[1,2]` | 3 | `[0,1]` | Executable |
| `Medieval.Mode3` | Mode III / dactylic | `[2,1,1]` | 4 | `[0,2,3]` | Executable |
| `Medieval.Mode4` | Mode IV / anapestic | `[1,1,2]` | 4 | `[0,1,2]` | Executable |
| `Medieval.Mode5` | Mode V / spondaic | `[2,2]` | 4 | `[0,2]` | Executable |
| `Medieval.Mode6` | Mode VI / tribrachic | `[1,1,1]` | 3 | `[0,1,2]` | Executable |

Implementation rule:

```text
The rhythmic mode supplies a repeating duration grammar, not an immutable
bar pattern. Cadential alteration, rests, ligature context, and phrase length
belong to the realization layer.
```

---

## 4. Quantitative Metric Cells

These cells are useful for analysis, motive generation, and historically informed text-rhythm modeling. They are not all autonomous style markers.

| ID | Name | Durations | Cycle | Onsets |
|---|---|---:|---:|---:|
| `Foot.Iamb` | Iamb | `[1,2]` | 3 | `[0,1]` |
| `Foot.Trochee` | Trochee | `[2,1]` | 3 | `[0,2]` |
| `Foot.Dactyl` | Dactyl | `[2,1,1]` | 4 | `[0,2,3]` |
| `Foot.Anapest` | Anapest | `[1,1,2]` | 4 | `[0,1,2]` |
| `Foot.Spondee` | Spondee | `[2,2]` | 4 | `[0,2]` |
| `Foot.Tribrach` | Tribrach | `[1,1,1]` | 3 | `[0,1,2]` |
| `Foot.Amphibrach` | Amphibrach | `[1,2,1]` | 4 | `[0,1,3]` |
| `Foot.Cretic` | Cretic / amphimacer | `[2,1,2]` | 5 | `[0,2,3]` |
| `Foot.Bacchius` | Bacchius | `[1,2,2]` | 5 | `[0,1,3]` |
| `Foot.Antibacchius` | Antibacchius | `[2,2,1]` | 5 | `[0,2,4]` |
| `Foot.Molossus` | Molossus | `[2,2,2]` | 6 | `[0,2,4]` |
| `Foot.Choriamb` | Choriamb | `[2,1,1,2]` | 6 | `[0,2,3,4]` |
| `Foot.IonicMajor` | Major ionic | `[2,2,1,1]` | 6 | `[0,2,4,5]` |
| `Foot.IonicMinor` | Minor ionic | `[1,1,2,2]` | 6 | `[0,1,2,4]` |
| `Foot.Paeon1` | First paeon | `[2,1,1,1]` | 5 | `[0,2,3,4]` |
| `Foot.Paeon2` | Second paeon | `[1,2,1,1]` | 5 | `[0,1,3,4]` |
| `Foot.Paeon3` | Third paeon | `[1,1,2,1]` | 5 | `[0,1,2,4]` |
| `Foot.Paeon4` | Fourth paeon | `[1,1,1,2]` | 5 | `[0,1,2,3]` |

Alias rule: `Foot.Cretic` and `Foot.Amphimacer` resolve to one geometry but retain both search names.

---

## 5. Named European Rhythmic Figures

### 5.1 Scotch snap / Lombard rhythm

```yaml
id: Figure.ScotchSnap
kind: FixedCell
aliases: [Scottish Snap, Lombard Rhythm, Lombardic Rhythm]
gridUnit: sixteenth
cycleUnits: 4
onsets: [0, 1]
interOnsetUnits: [1, 3]
durations: [1, 3]
accents: [{ pulse: 0, weight: 0.85 }]
notation: "Xx.."
maturity: Executable
```

The defining relation is short–long, normally with salience on the short note. Do not equate every short–long pair with the historically or stylistically marked snap.

### 5.2 Alla zoppa

```yaml
id: Figure.AllaZoppa
kind: FixedCell
gridUnit: eighth
cycleUnits: 4
onsets: [0, 1, 3]
interOnsetUnits: [1, 2, 1]
durations: [1, 2, 1]
accents: [{ pulse: 1, weight: 0.9 }]
notation: "xX.x"
maturity: Executable
```

The central displaced long value is structurally salient.

### 5.3 Dotted families

| ID | Name | Durations | Typical notation | Kind |
|---|---|---:|---|---|
| `Figure.Dotted` | dotted rhythm | `[3,1]` | dotted eighth–sixteenth at unit scale | PatternFamily |
| `Figure.ReverseDotted` | reverse dotted | `[1,3]` | sixteenth–dotted eighth | PatternFamily |
| `Figure.DoubleDotted` | double-dotted | `[7,1]` | double-dotted value–short value | PatternFamily |
| `Figure.ReverseDoubleDotted` | reverse double-dotted | `[1,7]` | short value–double-dotted value | PatternFamily |

Scaling is allowed; articulation and accent are template-dependent.

---

## 6. Medieval and Renaissance Systems and Processes

| ID | Name | Kind | Required parameters | Maturity |
|---|---|---|---|---|
| `System.Mensural` | Mensural rhythm | NotationSystem | tempus, prolatio, coloration, proportion signs | Skeleton |
| `Process.Isorhythm` | Isorhythm | Process | talea, color, alignment policy, repetition count | Executable |
| `Process.Talea` | Talea repetition | Process | duration sequence, repeat/truncate policy | Executable |
| `Process.Color` | Color repetition | Process | pitch sequence, repeat/truncate policy | Executable |
| `Process.Hocket` | Hocket | Process | participating voices, partition rule, overlap policy | Executable |
| `Process.Coloration` | Coloration rhythm | Process | affected span, base mensuration, local ratio | Functional |
| `Process.Proportion` | Proportional rhythm | Process | rational scale factor, scope | Executable |
| `Process.Hemiola` | Hemiola | Process | source grouping, target grouping, span | Executable |
| `Process.Sesquialtera` | Sesquialtera | Process | `3:2` proportion, notation context | Functional |
| `Process.Augmentation` | Rhythmic augmentation | Process | rational multiplier | Executable |
| `Process.Diminution` | Rhythmic diminution | Process | rational divisor | Executable |
| `Process.RhythmicCanon` | Rhythmic canon | Process | source, delay, scale, voice mapping | Executable |

### 6.1 Isorhythm data model

```csharp
public sealed record IsorhythmParameters(
    IReadOnlyList<int> TaleaDurations,
    IReadOnlyList<int> ColorPitchClasses,
    int TaleaRepetitions,
    SequenceClosurePolicy ClosurePolicy,
    Rational DurationScale);
```

The engine must preserve the independence of talea and color. Their least common multiple determines realignment when neither sequence is truncated.

---

## 7. Renaissance and Common-Practice Metrical Procedures

| ID | Name | Kind | Core behavior |
|---|---|---|---|
| `Process.Syncopation` | Syncopation | Process | accent or continuation contradicts prevailing metric hierarchy |
| `Process.SuspensiveSyncopation` | suspension-chain syncopation | PatternFamily | tied preparation crosses a beat; dissonance and resolution belong to counterpoint layer |
| `Process.CrossAccent` | cross-accent | Process | accents regroup an unchanged meter |
| `Process.Hemiola.Cadential` | cadential hemiola | PatternFamily | temporary 2×3 ↔ 3×2 regrouping near cadence |
| `Process.MetricDisplacement` | metric displacement | Process | pattern shifted against meter while geometry is retained |
| `Process.Ostinato` | rhythmic ostinato | Process | bounded rhythmic object repeats under explicit variation policy |
| `Process.GroundBass` | ground-bass periodicity | PatternFamily | bass cycle controls phrase-scale recurrence |
| `Process.SequenceRhythm` | sequential rhythmic repetition | Process | rhythm repeats with transposed melodic/harmonic content |

Cadential hemiola must be represented as a reinterpretation of grouping and accent, not merely as a changed time signature.

---

## 8. Baroque Dance and Style Templates

Each entry is a template family. The stated traits seed generation; a high-fidelity implementation still requires a curated pattern corpus indexed by composer, region, date, and subtype.

| ID | Template | Meter families | Required structural traits | Maturity |
|---|---|---|---|---|
| `Style.FrenchOverture` | French overture | duple; notational variants | slow opening; dotted/double-dotted families; strong metric articulation; optional faster imitative section | Functional |
| `Style.Allemande` | Allemande | simple quadruple | moderate tempo; short anacrusis common; flowing subdivision; imitative compatibility | Skeleton |
| `Style.Courante.French` | French courante | triple/compound | triple–compound ambiguity; cadential hemiola favored; dignified tempo | Skeleton |
| `Style.Corrente.Italian` | Italian corrente | fast triple | running motion; clearer triple pulse; lighter texture | Skeleton |
| `Style.Sarabande` | Sarabande | slow triple | beat 2 receives increased style weight; cadential hemiola allowed | Functional |
| `Style.Gigue.French` | French gigue | compound duple or related | dotted/compound motion; imitative entries; moderate-to-fast | Skeleton |
| `Style.Giga.Italian` | Italian giga | fast compound | continuous running subdivisions; lighter articulation | Skeleton |
| `Style.Gavotte` | Gavotte | duple | characteristic half-bar pickup; balanced phrase structure | Functional |
| `Style.Bourree` | Bourrée | duple | short anacrusis, commonly one beat; energetic regular pulse | Functional |
| `Style.Minuet` | Minuet | `3/4` | moderate triple; phrase regularity; restrained density | Functional |
| `Style.Passepied` | Passepied | fast triple | faster/lighter than minuet; anacrusic tendency | Skeleton |
| `Style.Rigaudon` | Rigaudon | lively duple | anacrusis; firm accent profile; short balanced units | Skeleton |
| `Style.Louree` | Loure | slow compound | weighty first beat; dotted rhythm favored | Skeleton |
| `Style.Ciaccona` | Ciaccona | triple-family | repeating harmonic/bass cycle; variation superstructure | Skeleton |
| `Style.Passacaglia` | Passacaglia | usually triple | recurring bass/harmonic framework; cumulative variation | Skeleton |
| `Style.Hornpipe` | Hornpipe | duple/compound | subtype required; dotted and even-note families remain distinct | Skeleton |
| `Style.Siciliana` | Siciliana | `6/8`, `12/8` | lilting dotted compound motion; moderate/slow tempo | Functional |
| `Style.Pastoral` | Pastoral | compound families | drone/pedal support; lilting subdivision; subtype required | Skeleton |
| `Style.Musette` | Musette | duple/compound | drone support; pastoral phrase vocabulary | Skeleton |
| `Style.Polonaise` | Polonaise | triple | processional profile; characteristic first-beat activity; phrase corpus required | Skeleton |

### 8.1 Minimal role model

```text
Surface       melodic attacks and local figures
Bass          metric anchors, ground, or dance bass
InnerVoice    complementary rhythm and contrapuntal activity
Chord         homorhythmic or accompanimental attacks
PedalDrone    sustained or reiterated supporting pitch
```

### 8.2 Pickup policies

```csharp
public enum PickupPolicy
{
    Forbidden,
    Optional,
    Required,
    RequiredWithAllowedLengths
}
```

Gavotte and Bourrée must not share a generic `HasPickup=true`; each stores its own allowed pickup lengths and phrase-boundary behavior.

---

## 9. Classical-Era Templates and Pattern Families

Classical style is less well described by a list of invariant dance cells than by accompaniment families, phrase functions, and surface figures.

| ID | Name | Kind | Core representation | Maturity |
|---|---|---|---|---|
| `Style.Minuet.Classical` | Classical minuet | StyleTemplate | triple meter; balanced phrase hierarchy; dance-derived accent | Functional |
| `Style.Scherzo` | Scherzo | StyleTemplate | triple-family default; faster tempo; displacement and irregular phrase accents allowed | Skeleton |
| `Family.AlbertiBass` | Alberti bass | PatternFamily | arpeggiated role-index sequence, normally `low-high-middle-high` | Executable |
| `Family.MurkyBass` | Murky bass | PatternFamily | alternating outer chord members/octaves; subtype controls interval | Functional |
| `Family.WaltzBassChord` | bass–chord–chord | PatternFamily | three-beat composite role pattern | Executable |
| `Family.DrumBass` | drum bass | PatternFamily | repeated bass notes articulating a martial or dramatic pulse | Skeleton |
| `Family.OomPah` | bass–chord alternation | PatternFamily | low attack on strong beat, chord response on weak beat | Executable |
| `Family.RepeatedChordPulse` | repeated-chord accompaniment | PatternFamily | chord attacks mapped to metrical subdivision | Executable |
| `Family.BrokenChord` | broken-chord figuration | PatternFamily | chord-index permutation plus register contour | Executable |
| `Family.Tremolo` | measured tremolo | PatternFamily | rapid measured alternation/repetition | Executable |
| `Process.HypermetricAccent` | hypermetric accent | Process | accent hierarchy above the bar | Functional |
| `Process.CadentialAcceleration` | cadential rhythmic acceleration | Process | density increases toward cadence under bounded profile | Functional |
| `Process.CadentialLiquidation` | rhythmic liquidation | Process | motive shortened/simplified toward formal boundary | Functional |

### 9.1 Accompaniment pattern schema

```csharp
public sealed record AccompanimentPattern(
    string Id,
    int CyclePulses,
    IReadOnlyList<int> Onsets,
    IReadOnlyList<int> ChordToneIndices,
    IReadOnlyList<int> RegisterOffsets,
    IReadOnlyList<AccentPoint> Accents,
    string Role,
    IReadOnlySet<string> AllowedInversions);
```

For Alberti bass, chord-tone order is semantic and must not be reduced to onset geometry alone.

---

## 10. Nineteenth-Century Dance Templates

| ID | Template | Meter | Required distinctions | Maturity |
|---|---|---|---|---|
| `Style.Waltz` | Waltz | `3/4` | bass on beat 1; chordal responses on 2 and 3; multiple tempo/region subtypes | Functional |
| `Style.Landler` | Ländler | triple | heavier/rustic profile; slower than many waltz subtypes | Skeleton |
| `Style.Mazurka` | Mazurka family | triple | flexible accent toward beat 2 or 3; subtype required | Functional |
| `Style.Mazur` | Mazur | triple | Polish subtype; independent corpus key | Skeleton |
| `Style.Kujawiak` | Kujawiak | triple | slower, lyrical subtype; independent corpus key | Skeleton |
| `Style.Oberek` | Oberek | triple | fast rotating subtype; independent corpus key | Skeleton |
| `Style.Polonaise.Romantic` | Concert polonaise | triple | processional profile; stylized concert variants | Skeleton |
| `Style.Polka` | Polka | duple | regular dance propulsion; bass/chord role pattern | Functional |
| `Style.Galop` | Galop | fast duple | rapid regular propulsion; do not confuse with `Figure.Gallop` | Skeleton |
| `Style.March` | March | duple/quadruple | military, processional, concert subtypes | Functional |
| `Style.FuneralMarch` | Funeral march | slow duple/quadruple | heavy articulation; dotted figures weighted but not mandatory | Functional |
| `Style.Tarantella` | Tarantella | fast compound | subtype and regional corpus required | Skeleton |
| `Style.Saltarello` | Saltarello | fast triple/compound | leaping character; historical subtype required | Skeleton |
| `Style.Bolero.Spanish` | Spanish bolero | triple | Spanish dance corpus; distinct from Cuban bolero | Skeleton |
| `Style.Fandango` | Fandango | triple/compound | historical and regional subtype required | Skeleton |
| `Style.Seguidilla` | Seguidilla | triple-family | phrase/accent corpus required | Skeleton |
| `Style.Jota` | Jota | triple-family | regional subtype required | Skeleton |

### 10.1 Waltz executable seed

At 12 pulses per `3/4` bar:

```yaml
id: Style.Waltz.General
meter: { numerator: 3, denominator: 4, groups: [1,1,1], pulsesPerBeat: 4 }
roles:
  bass:
    cyclePulses: 12
    onsets: [0]
    accents: [{ pulse: 0, weight: 0.90 }]
  chord:
    cyclePulses: 12
    onsets: [4, 8]
    accents:
      - { pulse: 4, weight: 0.55 }
      - { pulse: 8, weight: 0.50 }
hardConstraints:
  - PreserveTripleMeter
preferences:
  - BassOnBeat1
  - ChordResponsesOnBeats2And3
transformations:
  - GateVariation
  - OrnamentInsertion
  - AnticipationWithinTolerance
maturity: Functional
```

### 10.2 Mazurka seed policy

```text
Meter: 3/4
Hard constraint: preserve triple meter
Style accent candidates: beat 2, beat 3, or delayed accent within either beat
Required metadata: subtype = Mazur | Kujawiak | Oberek | StylizedMazurka
Forbidden shortcut: AccentBeat2Always
```

---

## 11. Twentieth- and Twenty-First-Century Processes

| ID | Name | Kind | Parameters | Maturity |
|---|---|---|---|---|
| `Process.AdditiveRhythm` | additive rhythm | Process | ordered duration/group list | Executable |
| `Process.DivisiveRhythm` | divisive rhythm | Process | span, equal subdivision count, accent grouping | Executable |
| `Process.MixedMeter` | mixed meter | Process | ordered meter sequence | Executable |
| `Process.ChangingMeter` | changing meter | Process | meter timeline and transition policy | Executable |
| `Process.AdditiveMeter` | additive meter | Process | explicit groups such as `[2,2,3]` | Executable |
| `Process.IrrationalMeter` | irrational meter | Process | local ratio against prevailing unit | Functional |
| `Process.Polyrhythm` | polyrhythm | Process | simultaneous subdivisions/periods | Executable |
| `Process.Polymeter` | polymeter | Process | simultaneous bar cycles, alignment horizon | Executable |
| `Process.CrossRhythm` | cross-rhythm | Process | competing grouping over common pulse grid | Executable |
| `Process.MetricDissonance` | metric dissonance | Process | reference meter, conflicting layer, displacement/grouping type | Functional |
| `Process.MetricModulation` | metric modulation | Process | pivot duration, old tempo, ratio | Executable |
| `Process.Phase` | phase rhythm | Process | source pattern, phase increment, schedule | Executable |
| `Process.Phasing` | gradual phasing | Process | duplicate streams, rate difference, convergence rule | Executable |
| `Process.Rotation` | cyclic rotation | Process | offset modulo cycle | Executable |
| `Process.Permutation` | rhythmic permutation | Process | permutation function, protected anchors | Executable |
| `Process.Palindrome` | rhythmic palindrome | Process | onset or duration reflection policy | Executable |
| `Process.NonRetrogradable` | non-retrogradable rhythm | PatternFamily | palindromic duration sequence | Executable |
| `Process.Resultant` | resultant rhythm | Process | component streams, union/weighted mode | Executable |
| `Process.Interference` | interference of periodicities | Process | periods, phases, horizon, merge policy | Executable |
| `Process.DensityTransform` | density transformation | Process | target density curve, insertion/deletion weights | Functional |
| `Process.DurationSerialization` | duration serialization | Process | ordered duration-class row, transformations | Functional |
| `Process.AttackPointSerialization` | attack-point serialization | Process | ordered onset-interval row, transformations | Functional |
| `Process.TaleaModern` | modern talea | Process | duration sequence independent of pitch organization | Executable |
| `Process.Indeterminacy` | bounded rhythmic indeterminacy | Process | allowed interval/range distributions and synchronization policy | Skeleton |

### 11.1 Periodicity interference

```csharp
public sealed record PeriodicStream(
    int Period,
    int Phase,
    double Accent,
    string Role);

public sealed record InterferenceParameters(
    IReadOnlyList<PeriodicStream> Streams,
    int Horizon,
    CoincidencePolicy CoincidencePolicy,
    bool IncludeTerminalBoundary);
```

Example, periods 5 and 3, phases 0 and horizon 15:

```text
Onsets: [0,3,5,6,9,10,12,15]
Durations: [3,2,1,3,1,2,3]
```

The resultant is seed material. Style templates may rotate, thin, accent, tie, orchestrate, or phrase it.

### 11.2 Polyrhythm versus polymeter

```text
Polyrhythm: simultaneous incompatible subdivisions or groupings within a
shared temporal span.

Polymeter: simultaneous metric cycles retain distinct bar periodicities.
```

The engine must not represent both merely as an onset union.

---

## 12. Generic Transformations

```csharp
public enum RhythmTransformationKind
{
    Augment,
    Diminish,
    Rotate,
    Displace,
    RetrogradeDurations,
    RetrogradeOnsets,
    PermuteDurations,
    InsertOrnament,
    DeleteOptionalOnset,
    SplitDuration,
    FuseAdjacentDurations,
    TieAcrossBoundary,
    ChangeGate,
    Reaccent,
    Regroup,
    PhaseShift
}
```

Every entry declares allowed transformations. Mathematical validity does not imply stylistic validity.

```csharp
public sealed record TransformationPolicy(
    IReadOnlySet<RhythmTransformationKind> Allowed,
    IReadOnlySet<int> ProtectedOnsets,
    IReadOnlySet<int> ProtectedAccents,
    double MaximumDensityChange,
    bool PreserveCycleLength,
    bool PreserveMetricFunction);
```

---

## 13. Accent Model

Keep these independent:

```text
MetricAccent       position in the local meter
CellAccent         internal identity of the selected cell
StyleAccent        dance- or idiom-specific weighting
RoleAccent         bass/chord/surface function
PhraseAccent       opening, continuation, cadence, or climax
PerformanceAccent  realization-level expressive deviation
```

Suggested combination:

```csharp
double CombinedAccent(AccentLayers a, AccentWeights w) =>
    Clamp01(
        a.Metric * w.Metric +
        a.Cell * w.Cell +
        a.Style * w.Style +
        a.Role * w.Role +
        a.Phrase * w.Phrase +
        a.Performance * w.Performance);
```

Weights belong to the active template and may vary by historical subtype.

---

## 14. Phrase Functions

```csharp
public enum RhythmicPhraseFunction
{
    Opening,
    Presentation,
    Continuation,
    Intensification,
    Fragmentation,
    Liquidation,
    Cadential,
    Closing,
    Transition,
    Parenthetical
}
```

Pattern selection must accept phrase function as input. A rhythm admissible in continuation is not automatically suitable at a cadence.

```csharp
public sealed record RhythmSelectionContext(
    string TemplateId,
    string SubtypeId,
    RhythmicPhraseFunction PhraseFunction,
    int PhrasePosition,
    MeterProfile Meter,
    IReadOnlyList<RhythmEvent> RecentHistory,
    IReadOnlySet<string> ActiveObligations,
    ulong Seed);
```

---

## 15. Catalog Registry

```csharp
public interface IClassicalRhythmCatalog
{
    ClassicalRhythmEntry Get(string id);
    bool TryResolveAlias(string name, out ClassicalRhythmEntry entry);
    IEnumerable<ClassicalRhythmEntry> ByKind(RhythmCatalogKind kind);
    IEnumerable<ClassicalRhythmEntry> ByPeriod(string period);
    IEnumerable<ClassicalRhythmEntry> ByMeter(MeterProfile meter);
    IEnumerable<ClassicalRhythmEntry> ByTag(string tag);
    IEnumerable<ClassicalRhythmEntry> ExecutableEntries();
}
```

Canonical IDs are stable. Display names and aliases may be extended without data migration.

---

## 16. Data-File Shape

```json
{
  "id": "Style.Sarabande",
  "displayName": "Sarabande",
  "kind": "StyleTemplate",
  "period": "Baroque",
  "aliases": [],
  "allowedMeters": [
    {
      "numerator": 3,
      "denominator": 4,
      "additiveGroups": [1, 1, 1],
      "pulsesPerNotatedBeat": 4
    }
  ],
  "geometryId": null,
  "roles": ["Bass", "InnerVoice", "Surface"],
  "patternFamilyIds": ["Figure.Dotted"],
  "processIds": ["Process.Hemiola.Cadential"],
  "accentPreferences": [
    { "beat": 2, "weightDelta": 0.25, "hard": false }
  ],
  "hardConstraints": ["PreserveTripleMeter"],
  "preferenceRules": ["FavorBeat2Salience", "AllowCadentialHemiola"],
  "maturity": "Functional",
  "tags": ["dance", "baroque", "triple", "slow"]
}
```

---

## 17. Validation Rules

For every fixed cell:

```text
CycleUnits > 0
Onsets are unique and satisfy 0 <= onset < CycleUnits
Onsets are sorted for canonical storage
InterOnsetUnits are positive
sum(InterOnsetUnits) == CycleUnits
Accent pulses correspond to stored onsets
Alias IDs do not create duplicate canonical objects
```

For every style template:

```text
At least one allowed meter exists
Every role references an existing pattern family or generator
Every hard constraint has an implementation handler
Every preference has a scorer
Subtype-required templates reject unspecified generation requests
Skeleton templates cannot claim high-fidelity generation
```

For every process:

```text
Parameters validate before application
Transformations preserve exact rational time
Deterministic mode reproduces output from identical input and seed
Provenance records the source entry and transformation chain
```

---

## 18. Minimum Unit Tests

```text
1. All fixed cells round-trip between durations and onsets.
2. Every inter-onset list sums to its cycle.
3. Medieval modes produce the six canonical normalized cells.
4. Scotch snap and alla zoppa retain their defining accent locations.
5. Gavotte and Bourrée apply distinct pickup policies.
6. Courante and corrente never resolve to the same template ID.
7. Spanish bolero and Cuban bolero never resolve to the same template ID.
8. Galop style and gallop figure never resolve to the same catalog kind.
9. Waltz seed produces bass on pulse 0 and chord attacks on pulses 4 and 8.
10. Mazurka generation fails without a subtype when strict mode is enabled.
11. Isorhythm keeps talea and color lengths independent.
12. Cadential hemiola changes grouping/accent without corrupting pulse time.
13. Metric modulation preserves the pivot duration exactly.
14. Polyrhythm and polymeter produce distinct analysis objects.
15. Periods 5 and 3 reproduce `[0,3,5,6,9,10,12,15]` through horizon 15.
16. All transformations append provenance records.
17. Catalog aliases resolve case-insensitively but canonical IDs remain stable.
18. `Skeleton` entries are excluded from high-fidelity generation.
```

---

## 19. Initial Registry

### Fixed cells

```text
Medieval.Mode1
Medieval.Mode2
Medieval.Mode3
Medieval.Mode4
Medieval.Mode5
Medieval.Mode6
Foot.Iamb
Foot.Trochee
Foot.Dactyl
Foot.Anapest
Foot.Spondee
Foot.Tribrach
Foot.Amphibrach
Foot.Cretic
Foot.Bacchius
Foot.Antibacchius
Foot.Molossus
Foot.Choriamb
Foot.IonicMajor
Foot.IonicMinor
Foot.Paeon1
Foot.Paeon2
Foot.Paeon3
Foot.Paeon4
Figure.ScotchSnap
Figure.AllaZoppa
```

### Style templates

```text
Style.FrenchOverture
Style.Allemande
Style.Courante.French
Style.Corrente.Italian
Style.Sarabande
Style.Gigue.French
Style.Giga.Italian
Style.Gavotte
Style.Bourree
Style.Minuet
Style.Passepied
Style.Rigaudon
Style.Louree
Style.Ciaccona
Style.Passacaglia
Style.Hornpipe
Style.Siciliana
Style.Pastoral
Style.Musette
Style.Polonaise
Style.Minuet.Classical
Style.Scherzo
Style.Waltz
Style.Landler
Style.Mazurka
Style.Mazur
Style.Kujawiak
Style.Oberek
Style.Polonaise.Romantic
Style.Polka
Style.Galop
Style.March
Style.FuneralMarch
Style.Tarantella
Style.Saltarello
Style.Bolero.Spanish
Style.Fandango
Style.Seguidilla
Style.Jota
```

### Pattern families

```text
Figure.Dotted
Figure.ReverseDotted
Figure.DoubleDotted
Figure.ReverseDoubleDotted
Family.AlbertiBass
Family.MurkyBass
Family.WaltzBassChord
Family.DrumBass
Family.OomPah
Family.RepeatedChordPulse
Family.BrokenChord
Family.Tremolo
Process.SuspensiveSyncopation
Process.Hemiola.Cadential
Process.GroundBass
```

### Processes and systems

```text
System.Mensural
Process.Isorhythm
Process.Talea
Process.Color
Process.Hocket
Process.Coloration
Process.Proportion
Process.Hemiola
Process.Sesquialtera
Process.Augmentation
Process.Diminution
Process.RhythmicCanon
Process.Syncopation
Process.CrossAccent
Process.MetricDisplacement
Process.Ostinato
Process.SequenceRhythm
Process.HypermetricAccent
Process.CadentialAcceleration
Process.CadentialLiquidation
Process.AdditiveRhythm
Process.DivisiveRhythm
Process.MixedMeter
Process.ChangingMeter
Process.AdditiveMeter
Process.IrrationalMeter
Process.Polyrhythm
Process.Polymeter
Process.CrossRhythm
Process.MetricDissonance
Process.MetricModulation
Process.Phase
Process.Phasing
Process.Rotation
Process.Permutation
Process.Palindrome
Process.NonRetrogradable
Process.Resultant
Process.Interference
Process.DensityTransform
Process.DurationSerialization
Process.AttackPointSerialization
Process.TaleaModern
Process.Indeterminacy
```

---

## 20. Implementation Order

1. Implement exact rational time, geometry, aliases, and validation.
2. Load the six medieval modes, metric feet, Scotch snap, and alla zoppa.
3. Implement augmentation, diminution, rotation, displacement, hemiola, isorhythm, and interference.
4. Implement phrase function and layered accents.
5. Implement executable accompaniment families and the Waltz seed.
6. Add Functional Baroque and nineteenth-century templates.
7. Build curated pattern corpora for every Skeleton template before promoting maturity.
8. Add analysis scoring using the same hard constraints and preferences used by generation.

The registry must permit incomplete historical coverage without permitting incomplete entries to masquerade as complete implementations.

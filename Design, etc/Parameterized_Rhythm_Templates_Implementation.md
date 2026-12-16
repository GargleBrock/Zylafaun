# Parameterized Named-Rhythm Templates
## Implementation Specification v1.1 — Complete Catalog Edition

### Purpose

Implement named rhythmic styles such as **waltz, mazurka, tango, bossa nova, samba, and bolero** without pretending that each style is a single fixed onset sequence.

The architecture separates:

1. **RhythmCell** — a finite deterministic onset geometry.
2. **RhythmPattern** — a concrete one- or multi-bar pattern, named or unnamed.
3. **RhythmRole** — the functional stream that performs a pattern (bass, chord, timeline, percussion, etc.).
4. **RhythmTemplate** — a constrained generative grammar for a named rhythmic style.
5. **RhythmRealization** — one generated result.
6. **RhythmPhrase** — a sequence of realizations governed by repetition, variation, and phrase-position rules.

The system must support both:
- generation of stylistically plausible rhythms;
- analysis/scoring of an existing rhythm against a style template.

The same rules should serve both tasks.

---

# 1. Core Principle

Do **not** implement:

```text
BossaNovaRhythm = [fixed onset array]
```

Implement:

```text
BossaNovaTemplate
    meter
    roles
    pattern vocabulary
    placement preferences
    accent behavior
    inter-role relationships
    transformations
    repetition behavior
    phrase behavior
    scoring rules
```

The fixed cell library is the vocabulary.

The style template is the grammar.

The phrase layer controls larger-scale organization.

---

# 2. Time Representation

Use an integer pulse grid.

```csharp
public readonly record struct Pulse(int Value);
```

A meter supplies the default pulse count per bar.

Recommended default resolution:

```text
quarter note = 4 pulses
eighth note  = 2 pulses
sixteenth    = 1 pulse
```

Therefore:

```text
2/4 = 8 pulses
3/4 = 12 pulses
4/4 = 16 pulses
```

Compound-meter templates may define another local subdivision.

Do not assume that every rhythm is permanently tied to this resolution. A cell stores a normalized geometry and may be scaled where its rules permit.

---

# 3. Events

Onset, accent, and gate duration are separate.

```csharp
public sealed record RhythmEvent(
    int Pulse,
    double Accent,
    int GatePulses,
    string? SourceId = null);
```

Rules:

```text
Pulse       = attack location
Accent      = 0.0 .. 1.0
GatePulses  = sounding duration
SourceId    = provenance
```

Never derive gate duration automatically from the distance to the next onset unless the selected `GatePolicy` explicitly requests that behavior.

This is essential for percussion, piano chords, guitar comping, staccato accompaniment, and tied/held bossa-nova attacks.

---

# 4. RhythmCell

```csharp
public sealed record RhythmCell(
    string Id,
    string Name,
    int CyclePulses,
    IReadOnlyList<int> Onsets,
    IReadOnlyList<AccentPoint> Accents,
    CellTransformPolicy TransformPolicy,
    IReadOnlySet<string> Tags);
```

```csharp
public sealed record AccentPoint(
    int Pulse,
    double Weight);
```

Examples already suitable for the fixed-cell library include:

```text
Tresillo
Habanera
Cinquillo
SonClave32
SonClave23
RumbaClave32
RumbaClave23
ScotchSnap
AllaZoppa
Gallop
ReverseGallop
Medieval rhythmic-mode cells
```

Named cells and unnamed template patterns must use the same geometric representation.

---

# 5. RhythmPattern

A style needs patterns that do not necessarily have independent historical names.

```csharp
public sealed record RhythmPattern(
    string Id,
    string? DisplayName,
    int CyclePulses,
    IReadOnlyList<int> Onsets,
    IReadOnlyList<AccentPoint> Accents,
    PatternFunction Function,
    double BaseWeight,
    string Provenance,
    PatternConfidence Confidence);
```

```csharp
public enum PatternFunction
{
    Opening,
    Normal,
    Continuation,
    Intensification,
    Relaxation,
    Cadential,
    Fill,
    Transition,
    Ending
}
```

```csharp
public enum PatternConfidence
{
    Canonical,
    StronglyAttested,
    AttestedVariant,
    Derived,
    Provisional
}
```

Do not manufacture names for unnamed variants.

Use IDs such as:

```text
BossaNova.Chord.Basic01
BossaNova.Chord.Variant03
Tango.Sincopa.Anticipated02
Samba.Tamborim.TelecoTeco01
```

---

# 6. Pattern Provenance

Every built-in pattern must record why it exists.

```csharp
public sealed record PatternProvenance(
    string Source,
    string Description,
    string? CitationKey,
    bool IsTranscription,
    bool IsDerived);
```

This is not optional metadata.

The generator should remain auditable: a future developer must be able to distinguish an attested pattern from one derived by the program.

---

# 7. Pattern Sources

A role may draw from several source types.

```csharp
public enum PatternSourceKind
{
    NamedCell,
    StoredPattern,
    PeriodicityInterference,
    DerivedPattern,
    Silence
}
```

```csharp
public sealed record PatternSource(
    PatternSourceKind Kind,
    string SourceId,
    double Weight,
    IReadOnlyList<Condition> Conditions);
```

All source types produce the same intermediate object:

```csharp
public sealed record CandidateGeometry(
    int CyclePulses,
    IReadOnlyList<int> Onsets,
    IReadOnlyList<AccentPoint> Accents,
    GenerationTrace Trace);
```

---

# 8. Rhythm Roles

A style is generally a relationship among rhythmic streams.

```csharp
public enum RhythmRoleType
{
    Bass,
    Chord,
    Pulse,
    Timeline,
    PercussionLow,
    PercussionMid,
    PercussionHigh,
    Bell,
    MelodySupport,
    AccentVoice
}
```

```csharp
public sealed record RhythmRole(
    string Id,
    RhythmRoleType Type,
    bool Required,
    DensityRange Density,
    IReadOnlyList<PatternSource> Sources,
    IReadOnlyList<IRhythmRule> Rules,
    IReadOnlyList<RoleRelation> Relations,
    GatePolicy GatePolicy);
```

A template may instantiate only a subset of optional roles.

---

# 9. Style Template

```csharp
public sealed record RhythmTemplate(
    string Id,
    string Name,
    string Tradition,
    string Region,
    string Era,
    IReadOnlyList<MeterProfile> Meters,
    IReadOnlyList<RhythmRole> Roles,
    IReadOnlyList<IRhythmRule> GlobalRules,
    TransformationPolicy Transformations,
    VariationPolicy Variation,
    PhrasePolicy Phrase,
    ParameterMap ParameterMap);
```

Do not use a deep inheritance hierarchy for styles.

Prefer composition of:

```text
PatternVocabulary
RuleSet
AccentProfile
TransformationPolicy
PhrasePolicy
```

---

# 10. Hard Constraints vs Preference Rules

Two kinds of rules are required.

```csharp
public interface IHardRhythmConstraint
{
    bool Accept(RhythmEvaluationContext context);
}
```

```csharp
public interface IRhythmPreferenceRule
{
    double Weight { get; }
    double Score(RhythmEvaluationContext context); // 0.0 .. 1.0
}
```

Total score:

```text
StyleScore =
    weighted mean of preference-rule satisfaction
```

A hard failure rejects a candidate.

A weak stylistic mismatch lowers the score.

Do not turn normal performance tendencies into hard prohibitions.

---

# 11. Generic User Parameters

Expose a common set of normalized controls:

```csharp
public sealed record RhythmParameters(
    double Density,
    double Syncopation,
    double Regularity,
    double Variation,
    double Repetition,
    double Complexity,
    double Interlock,
    double MetricStrength,
    double AccentStrength,
    double CellFidelity,
    double StyleStrength,
    double PhraseDevelopment,
    double ChoiceFreedom);
```

All values:

```text
0.0 .. 1.0
```

Each style maps these generic values into its own legal ranges.

Example:

```text
Syncopation = 0.8
```

means:

```text
80% of the way from the least-syncopated to the
most-syncopated ordinary realization of this style
```

It does **not** mean that every style receives the same absolute syncopation index.

---

# 12. Candidate Generation

For each cycle:

```text
1. Resolve meter.
2. Instantiate required roles.
3. Select pattern source for each role.
4. Produce candidate geometry.
5. Apply legal transformations.
6. Apply role-level hard constraints.
7. Combine roles.
8. Apply inter-role hard constraints.
9. Calculate accents.
10. Calculate gate durations.
11. Apply phrase-position rules.
12. Score all preference rules.
13. Reject candidates below MinimumStyleScore.
14. Rank survivors.
15. Choose deterministically or stochastically among the best candidates.
16. Store realization in rhythm history.
```

Recommended initial search:

```text
CandidatesPerCycle = 64
EliteCandidates    = 8
```

These must remain configurable.

---

# 13. Determinism

Every request accepts a random seed.

```csharp
RhythmRealization Generate(
    RhythmTemplate template,
    RhythmParameters parameters,
    PhraseContext phrase,
    int seed);
```

Identical:

```text
template
parameters
phrase context
seed
```

must produce identical output.

This is required for:

```text
testing
serialization
undo
reproducible composition
debugging
```

---

# 14. Rhythm History

```csharp
public sealed class RhythmHistory
{
    public List<RhythmRealization> PreviousCycles { get; } = [];
    public List<string> RecentlyUsedPatternIds { get; } = [];
    public int ConsecutiveExactRepeats { get; set; }
}
```

History-dependent rules may:

```text
prefer exact repetition
prefer A A A' B behavior
discourage excessive immediate novelty
discourage excessive repetition
prefer return after contrast
```

---

# 15. Transformation System

Supported operations:

```csharp
[Flags]
public enum RhythmTransform
{
    None             = 0,
    Rotate           = 1 << 0,
    Scale            = 1 << 1,
    Retrograde       = 1 << 2,
    InsertOnset      = 1 << 3,
    DeleteOnset      = 1 << 4,
    DisplaceOnset    = 1 << 5,
    AccentShift      = 1 << 6,
    Fragment         = 1 << 7,
    Concatenate      = 1 << 8
}
```

A style decides which are legal.

`CellFidelity` controls how far a named cell may depart from its source geometry.

Suggested interpretation:

```text
1.00 exact cell
0.75 rotation/scaling or very small local changes
0.50 recognizable structural seed
0.25 loose derivation
0.00 cell identity irrelevant after candidate generation
```

Provenance must remain even when a derived result no longer qualifies as a literal instance of the named cell.

---

# 16. Periodicity-Interference Source

The periodicity/interference generator is orthogonal to style.

```csharp
public sealed record PeriodicitySpec(
    int CyclePulses,
    IReadOnlyList<int> Periods,
    IReadOnlyList<int> Phases,
    PeriodicityCombination Combination,
    CollisionPolicy CollisionPolicy);
```

It produces candidate onset geometry.

The style template decides whether the result is acceptable.

Therefore:

```text
periodicity interference = geometry generator
style template           = stylistic evaluator
```

Do not embed bossa-nova, tango, or samba knowledge in the periodicity generator.

---

# 17. Accent Model

Final accent is calculated after onset selection.

Conceptually:

```text
FinalAccent =
      Wmetric * MetricAccent
    + Wcell   * CellAccent
    + Wrole   * RoleAccent
    + Wstyle  * StyleAccent
    + Wphrase * PhraseAccent
    + Wuser   * UserAccent
```

Clamp:

```text
0.0 .. 1.0
```

This permits two styles with identical onset geometry to remain perceptually different.

---

# 18. Inter-Role Relations

```csharp
public enum RoleRelationType
{
    Coincide,
    AvoidCoincidence,
    PreferComplement,
    FillGap,
    Answer,
    Alternate,
    Reinforce,
    OffsetBy,
    Interlock
}
```

Example:

```text
BossaNova:
    Bass = metrically stabilizing
    Chord = preferentially complementary/syncopated
```

The relationship is more important than pretending that one fixed composite pattern defines the style.

---

# 19. Built-In Template: Waltz

## Identity

This is a **general waltz accompaniment template**, not a claim that all historical waltzes use one accompaniment.

```text
Id: Waltz.General
Meter: 3/4
BarPulses: 12
PreferredCycleBars: 1..4
```

## Roles

### Bass

Anchor pattern:

```text
CyclePulses: 12
Onsets: [0]
Accent:
    pulse 0 = 1.0
```

Strong preference:

```text
beat 1 onset
```

At lower regularity, permit:

```text
pickup into beat 1
occasional approach attack
phrase-final extension
```

### Chord

Anchor pattern:

```text
CyclePulses: 12
Onsets: [4, 8]
```

This is the familiar accompaniment skeleton:

```text
Bass:  X . .
Chord: . x x
```

## Rules

Hard:

```text
meter = 3/4
```

Preferences:

```text
Bass strongly prefers beat 1.
Chord prefers beats 2 and 3.
Beat 1 receives greatest composite metric weight.
Exact oom-pah-pah repetition is favored at high Regularity.
Variation is more likely near phrase boundaries.
```

## Parameter behavior

```text
Regularity ↑
    increases exact [bass 1][chord 2,3] behavior

Syncopation ↑
    allows anticipations or delayed chord attacks,
    but retains triple-meter orientation

Variation ↑
    increases omission/substitution of beat-2/beat-3 chord attacks

StyleStrength ↓
    weakens accompaniment-role preferences while preserving meter
```

---

# 20. Built-In Template: Mazurka / Mazur Family

## Identity

Do not model mazurka as "waltz with a different accent."

The template requires its own rhythmic vocabulary.

```text
Id: Mazurka.General
Meter: 3/4
BarPulses: 12
```

## Seed Cell

A documented mazurka-family rhythmic figure is:

```text
short-short-long-long
ratio = 1+1+2+2
```

Store normalized:

```text
Id: Mazurka.ShortShortLongLong
CycleUnits: 6
Onsets: [0,1,2,4]
InterOnsetUnits: [1,1,2,2]
```

The template may scale and position this cell; do not assume that every bar must consist of repeated copies of it.

## Accent behavior

The strong accent is characteristically variable and may occur on beat 2 or beat 3.

Represent this as a weighted choice, not as a permanent fixed accent:

```text
Beat1 style accent weight: 0.25
Beat2 style accent weight: 0.65
Beat3 style accent weight: 0.65
```

The normal metric layer still exists separately.

The style layer may therefore override the expected perceptual emphasis without destroying the meter.

## Roles

```text
Bass/Pulse
Chord/Accompaniment
SurfaceRhythm
```

## Rules

Preferences:

```text
At moderate/high StyleStrength:
    use mazurka-family short/short/long/long figures regularly
    permit strong accent on beat 2 or 3
    prefer rhythmic differentiation from ordinary waltz
    permit anacrusic behavior
```

Do not require a beat-2 or beat-3 accent in every bar.

## Anti-confusion rule

When comparing `Mazurka.General` with `Waltz.General`, reward:

```text
secondary/tertiary-beat accent
mazurka seed-cell presence
greater first-beat subdivision
```

This makes the style recognizer capable of distinguishing the two even when both occupy 3/4.

---

# 21. Built-In Template: Bossa Nova

## Identity

```text
Id: BossaNova.GilbertoDerived
Meter: 4/4
BarPulses: 16
PreferredCycleBars: 1..2
```

This template is intentionally based on the guitar-accompaniment grammar associated with João Gilberto rather than on the misleading idea of a universal "bossa clave."

Research basis:

```text
A corpus study of 622 measures of João Gilberto accompaniment
identified 39 one-measure patterns.

Four closely related patterns accounted for approximately 75%
of the transcribed measures.

Less-common patterns tended to occur at structurally meaningful
locations.
```

This directly motivates a frequency-weighted pattern vocabulary.

## Roles

```text
Bass
Chord
OptionalPercussion
```

## Bass anchor

Basic pulse:

```text
CyclePulses: 16
Onsets: [0, 8]
BeatPositions: 1, 3
```

This role should have:

```text
high regularity
low variation
moderate-to-high gate duration
```

## Chord basic seed A

A documented elementary bossa guitar pattern places chord attacks on:

```text
beat 1
beat 2
and-of-3
```

On the 16-pulse grid:

```text
Id: BossaNova.Chord.Basic01
CyclePulses: 16
Onsets: [0, 4, 10]
```

Do not treat this as the entire style.

It is an initial high-frequency seed.

## Chord corpus architecture

Pattern entries require frequency classes:

```csharp
public enum PatternFrequencyClass
{
    Core,
    Common,
    Uncommon,
    StructuralMarker
}
```

Selection policy:

```text
Core/Common:
    ordinary continuation

Uncommon/StructuralMarker:
    phrase boundary
    dominant-function region
    secondary dominant
    cadence
    melodic high point
    multiple harmonies within bar
```

The engine itself does not need harmonic knowledge if the host system supplies structural flags.

Example context:

```csharp
public sealed record MusicalContext(
    bool IsPhraseBoundary,
    bool IsCadential,
    bool IsDominantRegion,
    bool IsSecondaryDominant,
    bool IsMelodicHighPoint,
    bool HasMultipleHarmoniesInBar);
```

## Inter-role rule

Strong preference:

```text
Bass provides stable beat framework.
Chord attacks produce complementary syncopation.
```

Do not require all chord attacks to avoid bass attacks; coincidence at structurally strong locations is legal.

## Variation

High repetition is stylistically preferable to independent random regeneration.

Default:

```text
Repetition = 0.75
Variation  = 0.30
```

Suggested phrase behavior:

```text
A
A
A'
B(structural marker)
```

rather than:

```text
A
B
C
D
```

## Required data-extension task

The first implementation can ship with `Basic01`.

The corpus loader must make it trivial to add the remaining documented Gilberto-derived one-bar patterns without code changes.

Do **not** invent the missing patterns.

---

# 22. Built-In Template: Tango

## Identity

Use explicit historical/style profiles.

Initial target:

```text
Id: Tango.RioDeLaPlata.GoldenAge
Meter: 4/4
BarPulses: 16
```

Do not reduce tango to habanera.

Recognized accompaniment families include:

```text
Marcato
Sincopa
Habanera/Milonga-derived patterns
3-3-2
```

## Pattern family: Marcato in 4

```text
Id: Tango.Marcato4
CyclePulses: 16
Onsets: [0,4,8,12]
```

Style accent:

```text
beat 1 strong
beat 3 strong
beats 2 and 4 weaker
```

Suggested accent weights:

```text
pulse 0  = 1.00
pulse 4  = 0.55
pulse 8  = 0.85
pulse 12 = 0.55
```

These weights are defaults, not immutable performance truth.

## Pattern family: Marcato in 2

```text
Id: Tango.Marcato2
CyclePulses: 16
Onsets: [0,8]
```

## Pattern family: 3-3-2

Normalized:

```text
ratio: 3+3+2
```

If one 4/4 bar is divided into eight eighth-note units:

```text
Onsets in eighth units: [0,3,6]
```

On the 16-pulse grid:

```text
Onsets: [0,6,12]
```

## Pattern family: Habanera-derived

Use the existing named `Habanera` cell.

Do not duplicate its geometry.

The tango template references it as a source with historically dependent weight.

## Pattern family: Sincopa

Do not hard-code one "sincopa" onset array.

Treat `Sincopa` as a family with stored variants:

```text
Tango.Sincopa.OnBeat.*
Tango.Sincopa.Anticipated.*
Tango.Sincopa.AnticipatedContratiempo.*
```

The literature explicitly distinguishes these categories.

Until exact source transcriptions have been entered into the pattern corpus, the engine may generate candidates by rule:

```text
1. create an off-beat attack;
2. direct it toward the following strong beat;
3. stabilize on a strong beat;
4. optionally anticipate from the preceding bar.
```

Any rule-derived realization must be labeled:

```text
Confidence = Derived
```

not `Canonical`.

## Arrastre

`Arrastre` is not an onset cell.

Implement it as an articulation/anticipation transformation associated especially with marcato and sincopa.

```csharp
public sealed record ArrastreSpec(
    int LeadPulses,
    double Probability,
    bool BassPreferred,
    bool ChordPreferred);
```

## Phrase behavior

Tango should permit pattern-family changes within a passage.

Example:

```text
Marcato
Marcato
Sincopa
Marcato
3-3-2
Marcato
Cadential tag
```

The selected family is itself part of phrase-level rhythm.

---

# 23. Built-In Template: Samba

## Identity

```text
Id: Samba.General
PrimaryMeter: binary
DefaultBar: 2/4
BarPulses: 8
PreferredTimelineCycle: 2 bars = 16 pulses
```

Research-supported general traits:

```text
binary meter
strong second-beat tendency
syncopated rhythmic texture
multi-role/polyrhythmic construction
```

A recurrent samba timeline known as **teleco-teco** is commonly described as a four-beat cycle spanning two 2/4 bars.

## Roles

Initial role set:

```text
Pulse/Surdo-like low role
Tamborim/Timeline
Continuous subdivision role
Optional mid percussion
Optional chord role
```

## Low pulse role

Do not encode one universal surdo orchestration.

For the general template:

```text
prefer low attacks that articulate the binary cycle
give beat 2 substantial stylistic weight
```

Instrument-specific samba subtemplates can later specialize this.

## Timeline role

The template requires a stored pattern family:

```text
Samba.TelecoTeco.*
```

However, **v1 must not invent a canonical teleco-teco onset mask**.

The literature describes multiple practical realizations and performance microtiming matters.

Therefore the shipped template contains:

```text
PatternFamilyRequired = true
PatternCorpusKey = "Samba.TelecoTeco"
Fallback = ConstraintGenerated
```

Fallback candidate constraints:

```text
CyclePulses = 16
attack density = moderate/high
syncopation = high
avoid simple continuous equal subdivision
support two-bar asymmetry
preserve binary reference
```

Fallback outputs are always:

```text
Confidence = Derived
```

## Microtiming

Samba must eventually support a microtiming layer distinct from the discrete onset grid.

Reserve:

```csharp
public sealed record MicrotimingProfile(
    IReadOnlyList<double> PulseOffsetsMilliseconds,
    double Strength);
```

The initial generator may use zero offsets.

Do not bake microtiming deviations into integer onset positions.

## Inter-role behavior

Prefer:

```text
interlocking rather than wholesale unison
stable low reference + syncopated upper roles
composite density greater than any individual role
```

This is where the multi-role template architecture becomes essential.

---

# 24. Built-In Template: Spanish Bolero

Bolero is historically ambiguous.

The implementation must distinguish at least:

```text
Bolero.Spanish
Bolero.Cuban
```

They are not aliases.

## Spanish bolero identity

```text
Id: Bolero.Spanish
Meter: triple
TempoClass: moderate
Pickup: characteristic
```

A documented structural feature is an anacrusis beginning on the last eighth note of the third beat.

For 3/4 with a 16th-note pulse grid:

```text
bar pulses = 12
last eighth-note position of beat 3 = pulse 10
```

Therefore:

```text
PreferredPickupPulse = 10
```

## Roles

```text
Castanet/UpperPercussion
Accompaniment
DancePulse
```

A historically documented distinctive castanet rhythm exists, but v1 should not encode a made-up mask if the exact notation has not been transcribed from a source.

Use:

```text
PatternCorpusKey = "Bolero.Spanish.Castanet"
```

with the anacrusis and triple-meter rules available immediately.

---

# 25. Built-In Template: Cuban Bolero

## Identity

```text
Id: Bolero.Cuban
AllowedMeters:
    2/4
    4/4
```

Do not inherit the Spanish triple-meter template.

Use a separate role vocabulary:

```text
Pulse
Chord
ClaveOrTimeline (optional)
CongaOrLowPercussion (optional)
```

The exact accompaniment corpus must be supplied by documented Cuban-bolero patterns.

Do not assume:

```text
CubanBolero = SonClave
```

or:

```text
CubanBolero = Habanera
```

merely because those geometries may appear in related repertories.

The general template can operate initially with:

```text
slow/moderate density
duple meter
stable pulse
limited syncopation range
phrase-sensitive accompaniment variation
```

while its pattern corpus is expanded.

---

# 26. Why Some Templates Are More Complete Than Others

This is intentional.

A reliable implementation must distinguish:

```text
known
derived
unknown
```

rather than filling missing musical knowledge with plausible-looking arrays.

Initial status:

```text
Waltz:
    implementable general skeleton

Mazurka:
    implementable with documented seed cell and accent behavior

Bossa Nova:
    implementable core grammar with one documented basic chord seed;
    corpus expansion required

Tango:
    implementable with marcato, 3-3-2, Habanera reference,
    and rule-based Sincopa family;
    corpus expansion recommended

Samba:
    implementable multi-role grammar;
    documented teleco-teco corpus still required for high fidelity

Spanish Bolero:
    implementable meter/anacrusis grammar;
    castanet corpus required

Cuban Bolero:
    implementable general grammar;
    accompaniment corpus required
```

This status must be visible in the data.

---

# 27. Template Completeness

```csharp
public enum TemplateMaturity
{
    Skeleton,
    Functional,
    CorpusBacked,
    Validated
}
```

Each template stores:

```csharp
public sealed record TemplateStatus(
    TemplateMaturity Maturity,
    IReadOnlyList<string> MissingData,
    IReadOnlyList<string> ValidationNotes);
```

The UI or developer tooling may expose this status.

---

# 28. Pattern Selection

Pattern selection must not be uniform random.

Suggested weight:

```text
SelectionWeight =
      BasePatternWeight
    * FunctionCompatibility
    * PhrasePositionCompatibility
    * ContextCompatibility
    * RepetitionCompatibility
    * UserParameterCompatibility
```

Then normalize candidate weights.

For bossa nova this is particularly important because low-frequency pattern variants can carry structural meaning.

---

# 29. Phrase State

```csharp
public enum PhrasePosition
{
    Opening,
    Early,
    Middle,
    PreCadential,
    Cadential,
    Ending
}
```

```csharp
public sealed record PhraseContext(
    PhrasePosition Position,
    int CycleIndex,
    int CyclesRemaining,
    MusicalContext MusicalContext,
    RhythmHistory History);
```

This allows style-specific behavior such as:

```text
rare bossa variant near cadence
tango family switch near climax
waltz stabilization at ending
mazurka accent intensification
samba fill/variation near section boundary
```

---

# 30. Analysis Mode

The generator and recognizer use the same template.

```csharp
StyleAnalysisResult Analyze(
    RhythmRealization realization,
    RhythmTemplate template);
```

Return:

```csharp
public sealed record StyleAnalysisResult(
    double OverallScore,
    IReadOnlyList<RuleScore> RuleScores,
    IReadOnlyList<string> MatchedPatterns,
    IReadOnlyList<string> ViolatedConstraints);
```

This is important for tuning.

If generated bossa rhythms score poorly against `BossaNova.GilbertoDerived`, the generator is not allowed to hide that fact.

---

# 31. Generation Trace

```csharp
public sealed record GenerationTrace(
    string SourceType,
    string SourceId,
    IReadOnlyList<string> Transformations,
    IReadOnlyList<RuleScore> RuleScores,
    double FinalStyleScore);
```

Optional verbose trace example:

```text
Role: Chord
Source: BossaNova.Chord.Basic01
Transformations: none

Rule scores:
    MeterFit               1.00
    BassChordComplement    0.91
    SyncopationRange       0.86
    RepetitionPreference   0.95
    PhraseCompatibility    0.88

Final = 0.92
```

---

# 32. Data-Driven Definitions

Templates and pattern corpora should live outside generator code.

Recommended:

```text
/Rhythm
    /Cells
        cells.json

    /Templates
        waltz.json
        mazurka.json
        bossa-nova.json
        tango.json
        samba.json
        bolero-spanish.json
        bolero-cuban.json

    /Patterns
        bossa-nova-patterns.json
        tango-patterns.json
        samba-patterns.json
        bolero-spanish-patterns.json
        bolero-cuban-patterns.json
```

The code supplies:

```text
generic rules
generic transformations
candidate search
scoring
serialization
validation
```

The data supplies:

```text
musical vocabulary
weights
style-specific parameter ranges
pattern corpora
```

---

# 33. Minimal JSON Shape

```json
{
  "id": "BossaNova.GilbertoDerived",
  "name": "Bossa Nova",
  "maturity": "Functional",

  "meters": [
    {
      "numerator": 4,
      "denominator": 4,
      "pulsesPerBar": 16
    }
  ],

  "roles": [
    {
      "id": "Bass",
      "type": "Bass",
      "required": true,
      "sources": [
        {
          "kind": "StoredPattern",
          "sourceId": "BossaNova.Bass.Basic01",
          "weight": 1.0
        }
      ]
    },

    {
      "id": "Chord",
      "type": "Chord",
      "required": true,
      "sources": [
        {
          "kind": "StoredPattern",
          "sourceId": "BossaNova.Chord.Basic01",
          "weight": 1.0
        }
      ]
    }
  ]
}
```

---

# 34. Validation Rules for Data Files

Reject template/pattern data if:

```text
onset < 0
onset >= cycle length
duplicate onset
accent pulse is not an onset unless explicitly permitted
negative pattern weight
meter pulse count inconsistent
unknown source ID
unknown role ID
invalid transformation
invalid parameter range
```

Warnings rather than rejection:

```text
template has no corpus-backed pattern
all patterns have identical geometry
no phrase-level variation
no inter-role relationship
style rule has zero weight
```

---

# 35. Unit Tests

At minimum:

## Geometry tests

```text
Tresillo remains [3,3,2] under legal proportional scaling.
Rotation preserves attack count.
Retrograde preserves cycle length.
```

## Waltz tests

```text
Default realization has bass preference on beat 1.
Default chord role prefers beats 2 and 3.
High Regularity increases exact skeleton repetition.
```

## Mazurka tests

```text
Mazurka scores the short-short-long-long seed above Waltz.
Beat-2/beat-3 style accent increases Mazurka score.
Ordinary oom-pah-pah scores higher as Waltz than Mazurka.
```

## Bossa tests

```text
Default bass pattern = pulses [0,8].
Basic chord pattern = pulses [0,4,10].
High Repetition reduces cycle-to-cycle pattern entropy.
StructuralMarker patterns become more likely in cadential context.
```

## Tango tests

```text
Marcato4 = [0,4,8,12].
Marcato2 = [0,8].
3-3-2 = [0,6,12] on 16-pulse 4/4 grid.
High StyleStrength favors recognized tango pattern families.
```

## Samba tests

```text
Default meter is binary.
Two-bar timeline cycle = 16 pulses.
Fallback timeline output is labeled Derived, never Canonical.
Interlock increase reduces upper-role unison.
```

## Bolero tests

```text
Spanish and Cuban bolero are distinct template IDs.
Spanish bolero allows characteristic pickup at pulse 10 of 12.
Cuban bolero does not inherit triple meter.
```

## Determinism

```text
same seed + same state => identical realization
different seed may vary realization
```

---

# 36. Statistical Validation Tests

After pattern corpora become available, add corpus-based tests.

For each style:

```text
1. Generate 10,000 realizations.
2. Measure:
       onset density
       syncopation
       inter-onset interval distribution
       pattern-family frequency
       accent-position distribution
       role-coincidence distribution
       repetition rate
3. Compare generated distributions with reference corpus.
4. Tune preference weights, not hard-coded exceptions.
```

The generator remains heuristic and transparent; corpus statistics calibrate the rules rather than replace them with a black-box model.

---

# 37. First Implementation Milestone

Implement in this order:

```text
1. Pulse/grid primitives
2. RhythmEvent
3. RhythmCell
4. RhythmPattern
5. Pattern provenance
6. RhythmRole
7. Hard/preference rule interfaces
8. RhythmTemplate
9. CandidateGeometry
10. Candidate generation
11. Transformation engine
12. Scoring engine
13. Deterministic weighted selector
14. RhythmHistory
15. PhraseContext
16. GenerationTrace
17. JSON loaders and validation
18. Waltz template
19. Mazurka template
20. Bossa Nova template
21. Tango template
22. Samba template
23. Spanish Bolero template
24. Cuban Bolero template
25. Analysis mode
26. Unit tests
```

Do not begin with a large library of pattern data before the generic engine and validation model are stable.

---

# 38. Second Implementation Milestone

Populate source-backed pattern corpora.

Priority:

```text
1. João Gilberto bossa-nova guitar patterns
2. Tango sincopa variants
3. Samba teleco-teco and related timeline variants
4. Samba role-specific percussion patterns
5. Spanish bolero castanet patterns
6. Cuban bolero accompaniment variants
7. Historical waltz and mazurka subtemplates
```

Each corpus entry must record provenance and confidence.

---

# 39. Third Implementation Milestone

Add:

```text
microtiming
template blending
historical/era subtemplates
instrument-specific realization
automatic corpus analysis
style-recognition diagnostics
periodicity-interference candidate sources
```

---

# 40. Acceptance Criteria

The first implementation is complete when:

```text
A named cell can generate a concrete pattern.

A style template can generate multiple different realizations.

The same style template can score an existing realization.

A realization preserves complete provenance.

The same seed reproduces the same result.

Style parameters alter behavior without violating hard constraints.

Waltz and mazurka can be distinguished by the evaluator.

Bossa nova uses separate bass and chord roles.

Tango can alternate among pattern families.

Samba is represented as a multi-role grammar rather than one onset mask.

Spanish and Cuban bolero are separate templates.

Unknown pattern data is represented explicitly as missing/provisional
rather than silently invented.

Templates and corpora can be extended through JSON without changing
the generator engine.
```

---

# 41. Research Basis for Initial Seed Data

The following sources motivate the initial implementation model and should be retained in project notes.

## Bossa Nova

Bruno Alcalde, **“Frequency as Determinant of Function and Structure: A Usage-Based Approach to João Gilberto’s Guitar Accompaniment in Bossa Nova.”**

Important implementation findings:

```text
622 measures transcribed
39 distinct one-measure rhythmic patterns
four closely related patterns = approximately 75% of measures
rarer patterns correlate with structural locations
```

Larry Gray, University of Illinois Jazz Guitar, **“Bossa Nova Guitar.”**

Useful elementary implementation observation:

```text
bass pulse on beats 1 and 3
basic chord attacks on beat 1, beat 2, and the & of beat 3
```

## Mazurka

Polish Music Center, University of Southern California, **“Mazur (Mazurka).”**

Useful implementation findings:

```text
mazurka-family short-short-long-long figure
irregular strong accents on beat 2 or beat 3
triple meter
```

## Tango

Music Theory Online review of Kacey Link and Kristin Wendland, **Tracing Tangueros: Argentine Tango Instrumental Music**.

Useful implementation findings:

```text
marcato and sincopa are principal accompaniment categories
habanera/milonga-derived figures and 3-3-2 also participate
sincopa contains multiple variants
arrastre is a performance transformation
historical period matters
```

## Samba

Luiz Naveda and Marc Leman, **“Accessing Structure of Samba Rhythms through Cultural Practices of Vocal Percussions.”**

Useful implementation findings:

```text
binary meter
second-beat accent tendency
syncopated texture
microtiming is structurally important
```

Andy Smith, **O Baterista: Contemporary Brazilian Drum-Set — Afro-Brazilian Roots & Current Trends in Contemporary Samba-Jazz Performance Practice**, Indiana University.

Useful implementation finding:

```text
teleco-teco operates as a four-beat time cycle divided into two 2/4 bars
```

## Spanish Bolero

Luisa Morales, **“The Bolero: Its Structure and Musical Sources.”**

Useful implementation findings:

```text
triple meter
moderate tempo
anacrusic start on the final eighth note of beat 3
distinctive castanet pattern
```

---

# 42. Final Architectural Rule

The rhythm engine should understand only generic operations:

```text
generate
transform
combine
score
remember
vary
```

The **data** tells it what bossa nova, tango, samba, mazurka, waltz, or bolero prefers.

This preserves a clean separation:

```text
RHYTHM CELLS / STORED PATTERNS / PERIODICITY
                    ↓
             candidate geometry
                    ↓
               role grammar
                    ↓
              style template
                    ↓
              phrase context
                    ↓
            scored realization
```

That is the implementation target.

---

# 43. Master Catalog of Named Rhythms, Dances, Groove Families, and Rhythmic Processes

This section consolidates the complete vocabulary developed for the rhythm subsystem. Every named item belongs to one of four implementation categories:

```text
A. FixedCell
   finite reproducible onset geometry

B. StyleTemplate
   dance, groove, accompaniment style, or rhythmic idiom whose identity
   is a constrained family rather than one invariant onset sequence

C. PatternFamily
   recognized family of related onset patterns used by one or more templates

D. RhythmicProcess
   transformation, metrical phenomenon, or organizational procedure
```

Suggested enumeration:

```csharp
public enum NamedRhythmKind
{
    FixedCell,
    StyleTemplate,
    PatternFamily,
    RhythmicProcess
}
```

The catalog is part of the required implementation registry, not merely explanatory prose.

---

# 44. Fixed-Cell Catalog: Medieval Rhythmic Modes

Normalize Short = 1 unit and Long = 2 units.

## Rhythmic Mode I — Trochee

```text
Pattern: Long-Short
Ratio: [2,1]
CycleUnits: 3
Onsets: [0,2]
InterOnsetUnits: [2,1]
Grid: x.x
```

## Rhythmic Mode II — Iamb

```text
Pattern: Short-Long
Ratio: [1,2]
CycleUnits: 3
Onsets: [0,1]
InterOnsetUnits: [1,2]
Grid: xx.
```

## Rhythmic Mode III — Dactyl

```text
Pattern: Long-Short-Short
Ratio: [2,1,1]
CycleUnits: 4
Onsets: [0,2,3]
InterOnsetUnits: [2,1,1]
Grid: x.xx
```

## Rhythmic Mode IV — Anapest

```text
Pattern: Short-Short-Long
Ratio: [1,1,2]
CycleUnits: 4
Onsets: [0,1,2]
InterOnsetUnits: [1,1,2]
Grid: xxx.
```

## Rhythmic Mode V — Spondee

```text
Pattern: Long-Long
Ratio: [2,2]
CycleUnits: 4
Onsets: [0,2]
InterOnsetUnits: [2,2]
Grid: x.x.
```

## Rhythmic Mode VI — Tribrach

```text
Pattern: Short-Short-Short
Ratio: [1,1,1]
CycleUnits: 3
Onsets: [0,1,2]
InterOnsetUnits: [1,1,1]
Grid: xxx
```

These are the generative base cells. Historical modal notation may alter surface values at phrase boundaries.

---

# 45. Fixed-Cell Catalog: Classical Metric Feet

The same normalized short/long representation can be retained as general finite rhythmic cells.

## Iamb
```text
Ratio: [1,2]
CycleUnits: 3
Onsets: [0,1]
```

## Trochee
```text
Ratio: [2,1]
CycleUnits: 3
Onsets: [0,2]
```

## Dactyl
```text
Ratio: [2,1,1]
CycleUnits: 4
Onsets: [0,2,3]
```

## Anapest
```text
Ratio: [1,1,2]
CycleUnits: 4
Onsets: [0,1,2]
```

## Spondee
```text
Ratio: [2,2]
CycleUnits: 4
Onsets: [0,2]
```

## Tribrach
```text
Ratio: [1,1,1]
CycleUnits: 3
Onsets: [0,1,2]
```

## Amphibrach
```text
Pattern: Short-Long-Short
Ratio: [1,2,1]
CycleUnits: 4
Onsets: [0,1,3]
Grid: xx.x
```

## Amphimacer / Cretic
```text
Pattern: Long-Short-Long
Ratio: [2,1,2]
CycleUnits: 5
Onsets: [0,2,3]
Grid: x.xx.
```

## Bacchius
```text
Pattern: Short-Long-Long
Ratio: [1,2,2]
CycleUnits: 5
Onsets: [0,1,3]
```

## Antibacchius
```text
Pattern: Long-Long-Short
Ratio: [2,2,1]
CycleUnits: 5
Onsets: [0,2,4]
```

## Molossus
```text
Pattern: Long-Long-Long
Ratio: [2,2,2]
CycleUnits: 6
Onsets: [0,2,4]
```

## Choriamb
```text
Pattern: Long-Short-Short-Long
Ratio: [2,1,1,2]
CycleUnits: 6
Onsets: [0,2,3,4]
```

## Ionic Major
```text
Pattern: Long-Long-Short-Short
Ratio: [2,2,1,1]
CycleUnits: 6
Onsets: [0,2,4,5]
```

## Ionic Minor
```text
Pattern: Short-Short-Long-Long
Ratio: [1,1,2,2]
CycleUnits: 6
Onsets: [0,1,2,4]
```

## Paeon I
```text
Pattern: Long-Short-Short-Short
Ratio: [2,1,1,1]
CycleUnits: 5
Onsets: [0,2,3,4]
```

## Paeon II
```text
Pattern: Short-Long-Short-Short
Ratio: [1,2,1,1]
CycleUnits: 5
Onsets: [0,1,3,4]
```

## Paeon III
```text
Pattern: Short-Short-Long-Short
Ratio: [1,1,2,1]
CycleUnits: 5
Onsets: [0,1,2,4]
```

## Paeon IV
```text
Pattern: Short-Short-Short-Long
Ratio: [1,1,1,2]
CycleUnits: 5
Onsets: [0,1,2,3]
```

---

# 46. Fixed-Cell Catalog: European Named Rhythmic Figures

## Scotch Snap

Aliases:

```text
Scottish Snap
Lombard Rhythm
Lombardic Rhythm
```

```text
GridUnit: 1/16
CycleUnits: 4
Onsets: [0,1]
InterOnsetUnits: [1,3]
Ratio: 1+3
Grid: Xx..
AccentOnsets: [0]
Conceptual note values: accented sixteenth + dotted eighth
```

## Alla Zoppa

```text
GridUnit: 1/8
CycleUnits: 4
Onsets: [0,1,3]
InterOnsetUnits: [1,2,1]
Ratio: 1+2+1
Grid: xX.x
AccentOnsets: [1]
Conceptual note values: eighth + accented quarter + eighth
```

---

# 47. Fixed-Cell Catalog: Afro-Caribbean and Latin-Derived Cells

## Tresillo

```text
Ratio: 3+3+2
GridUnit: 1/16
CycleUnits: 8
Onsets: [0,3,6]
InterOnsetUnits: [3,3,2]
Grid: x..x..x.
AccentOnsets: []
```

## Habanera

```text
Ratio: 3+1+2+2
GridUnit: 1/16
CycleUnits: 8
Onsets: [0,3,4,6]
InterOnsetUnits: [3,1,2,2]
Grid: x..xx.x.
AccentOnsets: []
```

## Cinquillo / Cinquillo Cubano

```text
Ratio: 2+1+2+1+2
GridUnit: 1/16
CycleUnits: 8
Onsets: [0,2,3,5,6]
InterOnsetUnits: [2,1,2,1,2]
Grid: x.xx.xx.
AccentOnsets: []
```

## Double Tresillo

```text
Ratio: 3+3+3+3+2+2
CycleUnits: 16
Onsets: [0,3,6,9,12,14]
InterOnsetUnits: [3,3,3,3,2,2]
Grid: x..x..x..x..x.x.
AccentOnsets: []
```

## Son Clave 3-2

Two-bar 4/4 cycle on an eighth-note grid:

```text
CycleUnits: 16
BarUnits: 8
Onsets: [0,3,6,10,12]
InterOnsetUnits: [3,3,4,2,4]
Grid: x..x..x.|..x.x...
AccentOnsets: []

BeatPositions:
Bar 1: 1, 2&, 4
Bar 2: 2, 3
```

## Son Clave 2-3

```text
CycleUnits: 16
BarUnits: 8
Onsets: [2,4,8,11,14]
InterOnsetUnits: [2,4,3,3,4]
Grid: ..x.x...|x..x..x.
AccentOnsets: []

BeatPositions:
Bar 1: 2, 3
Bar 2: 1, 2&, 4
```

## Rumba Clave 3-2

```text
CycleUnits: 16
BarUnits: 8
Onsets: [0,3,7,10,12]
InterOnsetUnits: [3,4,3,2,4]
Grid: x..x...x|..x.x...
AccentOnsets: []

BeatPositions:
Bar 1: 1, 2&, 4&
Bar 2: 2, 3
```

## Rumba Clave 2-3

```text
CycleUnits: 16
BarUnits: 8
Onsets: [2,4,8,11,15]
InterOnsetUnits: [2,4,3,4,3]
Grid: ..x.x...|x..x...x
AccentOnsets: []
```

## 6/8 Clave Son / Fume-Fume

```text
CycleUnits: 12
Onsets: [0,2,4,7,9]
InterOnsetUnits: [2,2,3,2,3]
Grid: x.x.x.|.x.x..
AccentOnsets: []
```

## Bembé Bell Timeline

```text
CycleUnits: 12
Onsets: [0,2,4,5,7,9,11]
InterOnsetUnits: [2,2,1,2,2,2,1]
Grid: x.x.xx.x.x.x
AccentOnsets: []
```

## Bo Diddley Beat

Use the same underlying geometry as Son Clave 3-2:

```text
CycleUnits: 16
Onsets: [0,3,6,10,12]
InterOnsetUnits: [3,3,4,2,4]
```

Implementation:

```text
BoDiddleyBeat -> Geometry.SonClave32
```

Keep a separate semantic name, not a duplicate geometry object.

---

# 48. Fixed-Cell Catalog: Jazz and Popular Cells

## Charleston

```text
Meter: 4/4
GridUnit: 1/8
CycleUnits: 8
Onsets: [0,3]
InterOnsetUnits: [3,5]
Grid: x..x....
BeatPositions: 1, 2&
AccentOnsets: []
```

## Reverse Charleston

```text
Meter: 4/4
GridUnit: 1/8
CycleUnits: 8
Onsets: [1,4]
InterOnsetUnits: [3,5]
Grid: .x..x...
BeatPositions: 1&, 3
AccentOnsets: []
```

## Gallop

```text
GridUnit: 1/16
CycleUnits: 4
Onsets: [0,2,3]
InterOnsetUnits: [2,1,1]
Ratio: 2+1+1
Grid: x.xx
```

## Reverse Gallop

```text
GridUnit: 1/16
CycleUnits: 4
Onsets: [0,1,2]
InterOnsetUnits: [1,1,2]
Ratio: 1+1+2
Grid: xxx.
```

## Four-on-the-Floor Component Pattern

Although the surrounding style is variable, the low-role component itself is deterministic:

```text
Meter: 4/4
GridUnit: 1/16
CycleUnits: 16
Onsets: [0,4,8,12]
InterOnsetUnits: [4,4,4,4]
```

## Two-Beat Component Pattern

```text
Meter: 4/4
GridUnit: 1/16
CycleUnits: 16
Onsets: [0,8]
InterOnsetUnits: [8,8]
```

## Backbeat Component Pattern

```text
Meter: 4/4
GridUnit: 1/16
CycleUnits: 16
Onsets: [4,12]
InterOnsetUnits: [8,8]
StyleAccent: strong
BeatPositions: 2,4
```

---

# 49. Named Pattern Families

These names identify recognizable pattern families but should not initially be reduced to one immutable onset array.

```text
Cáscara
Martillo
Tumbao
Baqueteo
Mambo bell pattern
Mozambique bell pattern
Songo
Bamboula / Bamboulé rhythm
Sicá
Partido-alto rhythm
Baião rhythm
Samba-reggae rhythm
New Orleans clave / Spanish-tinge rhythms
Tresillo-over-backbeat
Train beat
Second-line rhythm
Skank
Bubble
Dancehall beat
Dembow
Purdie shuffle
Rosanna shuffle
Texas shuffle
Chicago shuffle
Half-time shuffle
Double-time shuffle
Boogie-woogie / eight-to-the-bar
Surf beat
D-beat
Blast beat
Motown backbeat
Disco beat
Rock beat
One drop
Rockers
Steppers
```

Implementation:

```text
PatternFamily
    1..N stored PatternVariants
    optional derivation rules
    role restrictions
    style/template references
```

Do not collapse a family to one onset mask unless a specific subtype or variant is selected.

---

# 50. Complete Style / Dance Template Catalog

All of the following belong in the template library or template backlog.

## 50.1 European Historical and Dance Templates

```text
French Overture
Siciliana
Pastoral
Sarabande
Gavotte
Bourrée
Minuet
Courante
Corrente
Gigue
Hornpipe
Polonaise
Mazurka
Krakowiak
Oberek
Kujawiak
Waltz
Ländler
Polka
Galop
March
Funeral March
Bolero — Spanish
Fandango
Seguidilla
Jota
Tarantella
```

## 50.2 Latin American / Caribbean Templates

```text
Tango
Milonga
Cuban Contradanza
Danzón
Bossa Nova
Samba
Partido Alto
Baião
Samba-Reggae
Bolero — Cuban
Songo
Bamboula / Bamboulé
Sicá
```

## 50.3 Jazz / Blues / Popular Templates

```text
Swing
Shuffle
Straight Eighths
Half-Time Shuffle
Double-Time Shuffle
Texas Shuffle
Chicago Shuffle
Boogie-Woogie / Eight-to-the-Bar
Charleston-derived comping
Backbeat
Four-on-the-Floor
Two-Beat
Half-Time
Double-Time
Train Beat
Second-Line
New Orleans Spanish-Tinge
Tresillo-over-Backbeat
Purdie Shuffle
Rosanna Shuffle
Motown Backbeat
Disco
Rock Beat
Surf Beat
D-Beat
Blast Beat
Skank
Gallop-family groove
Reverse-Gallop-family groove
```

## 50.4 Reggae and Related Caribbean Popular Templates

```text
One Drop
Rockers
Steppers
Skank
Bubble
Dancehall
Dembow
```

## 50.5 Asymmetrical / Balkan / Eastern-European Templates

```text
Aksak
Limping Rhythm
Bulgarian Rhythm
Paidushko / Pajduško
Rachenitsa / Râčenica
Daichovo / Dajčovo
Kopanitsa
Buchimish
Lesnoto
Pravo
Kalamatianos
Zeibekiko
Hasapiko
Syrtos
```

These often encode characteristic additive grouping and accent organization in addition to local rhythmic cells.

---

# 51. Rhythmic Processes and Organizational Techniques

These belong in the rhythm engine, but not in the finite-cell or dance-template libraries.

```text
Isorhythm
Talea
Hocket
Coloration Rhythm
Hemiola
Sesquialtera
Proportional Rhythm
Proportions
Dotted Rhythm
Double-Dotted Rhythm
Syncopation
Cross-Rhythm
Polyrhythm
Polymeter
Additive Rhythm
Divisive Rhythm
Euclidean Rhythm
Resultant Rhythm
Interference Rhythm
Phase Rhythm
Phasing
Metric Displacement
Metric Dissonance
Metric Modulation
Augmentation
Diminution
Rhythmic Canon
Rhythmic Ostinato
Rhythmic Palindrome
Non-Retrogradable Rhythm
Cross-Accent
Additive Meter
Mixed Meter
Changing Meter
Irrational Rhythm
Irrational Meter
Swing Ratio
Clave orientation
```

Suggested interface:

```csharp
public interface IRhythmProcess
{
    RhythmRealization Apply(
        RhythmRealization input,
        RhythmProcessParameters parameters);
}
```

`InterferenceRhythm` may also serve as a primary candidate generator.

---

# 52. Concrete Template Inventory Already Defined

The following templates already have concrete implementation definitions earlier in this document:

```text
Waltz.General
Mazurka.General
BossaNova.GilbertoDerived
Tango.RioDeLaPlata.GoldenAge
Samba.General
Bolero.Spanish
Bolero.Cuban
```

These form the initial executable style library.

---

# 53. Skeleton Specifications for the Remaining Dance and Groove Names

Every remaining template should be registrable immediately, even before its complete pattern corpus is populated. Each must support:

```text
Id
Name
Tradition
Region
Era
AllowedMeters
DefaultPulseResolution
Roles
CorePatternFamilies
AccentProfile
DensityRange
SyncopationRange
TransformationPolicy
VariationPolicy
PhrasePolicy
HardConstraints
PreferenceRules
PatternCorpusKey
TemplateMaturity
```

## French Overture

```text
Kind: StyleTemplate
Core traits:
    strongly dotted opening rhythm
    relatively slow opening section
    pronounced metric articulation
Pattern families:
    dotted
    double-dotted
    complementary faster continuation
```

## Siciliana

```text
Kind: StyleTemplate
Core traits:
    compound meter
    lilting dotted subdivision
    pastoral association
Pattern corpus required for high-fidelity realization.
```

## Pastoral

```text
Kind: StyleTemplate
Core traits:
    pastoral meter families
    regular drone/pulse support
    lilting subdivisions
Historical subtype metadata required.
```

## Sarabande

```text
Kind: StyleTemplate
Meter: triple
Core trait:
    characteristic emphasis toward beat 2
Roles:
    bass
    chord/accompaniment
    surface rhythm
```

## Gavotte

```text
Kind: StyleTemplate
Meter: duple
Pickup:
    characteristic half-bar-type entry controlled by template
Pattern corpus: required
```

## Bourrée

```text
Kind: StyleTemplate
Meter: duple
Pickup:
    short anacrusic behavior
Pattern corpus: required
```

## Minuet

```text
Kind: StyleTemplate
Meter: 3/4
Traits:
    clear triple meter
    moderate density
    phrase-level regularity
```

## Courante

```text
Kind: StyleTemplate
HistoricalSubtypeRequired: true
Traits:
    triple/compound interaction
    possible hemiola behavior
```

## Corrente

```text
Kind: StyleTemplate
HistoricalSubtypeRequired: true
Traits:
    faster Italian family
    flowing subdivision
```

## Gigue

```text
Kind: StyleTemplate
Traits:
    compound meter
    energetic repeated motives
    imitation-compatible rhythmic vocabulary
```

## Hornpipe

```text
Kind: StyleTemplate
HistoricalSubtypeRequired: true
Traits:
    dotted and even-note subfamilies
    strong dance pulse
```

## Polonaise

```text
Kind: StyleTemplate
Meter: triple
Traits:
    processional rhythmic vocabulary
Pattern corpus: required
```

## Krakowiak

```text
Kind: StyleTemplate
Meter: duple
Traits:
    syncopated Polish dance family
Pattern corpus: required
```

## Oberek

```text
Kind: StyleTemplate
Meter: triple
Traits:
    fast rotating Polish dance family
Pattern corpus: required
```

## Kujawiak

```text
Kind: StyleTemplate
Meter: triple
Traits:
    slower Polish dance family
Pattern corpus: required
```

## Ländler

```text
Kind: StyleTemplate
Meter: triple
Traits:
    precursor/relative of waltz
    heavier rustic accent profile
```

## Polka

```text
Kind: StyleTemplate
Meter: duple
Traits:
    strong regular dance pulse
    characteristic accompaniment families
```

## Galop

```text
Kind: StyleTemplate
Meter: duple
Traits:
    very fast regular propulsion
Important:
    do not confuse with the fixed Gallop cell
```

## March

```text
Kind: StyleTemplate
Meter:
    usually duple or quadruple
Roles:
    pulse
    bass
    accompaniment
    optional percussion
Subtemplates:
    military
    processional
    concert
```

## Funeral March

```text
Kind: StyleTemplate
Parent: March
Traits:
    slow tempo
    heavy metric articulation
    characteristic dotted figures may receive higher weight
```

## Fandango

```text
Kind: StyleTemplate
HistoricalSubtypeRequired: true
Pattern corpus: required
```

## Seguidilla

```text
Kind: StyleTemplate
HistoricalSubtypeRequired: true
Pattern corpus: required
```

## Jota

```text
Kind: StyleTemplate
HistoricalSubtypeRequired: true
Pattern corpus: required
```

## Tarantella

```text
Kind: StyleTemplate
Traits:
    fast compound/triple subdivision
    high regularity
    repeated-cell vocabulary
```

## Milonga

```text
Kind: StyleTemplate
Relation:
    historically and rhythmically related to tango
Core vocabulary:
    habanera/tresillo-derived families may be available
HistoricalSubtypeRequired: true
```

## Cuban Contradanza

```text
Kind: StyleTemplate
Core vocabulary:
    habanera-derived cells
Roles:
    accompaniment
    bass/pulse
```

## Danzón

```text
Kind: StyleTemplate
Core vocabulary:
    cinquillo and related Cuban rhythmic material
Multi-section phrase policy: recommended
```

## Partido Alto

```text
Kind: PatternFamily / StyleTemplate
Context:
    samba-derived Brazilian practice
Core:
    syncopated cyclic upper-role patterns
Pattern corpus: required
```

## Baião

```text
Kind: StyleTemplate
Context:
    Brazilian/Northeastern
Roles:
    low pulse
    accompaniment
    upper rhythmic role
Pattern corpus: required
```

## Samba-Reggae

```text
Kind: StyleTemplate
Parent vocabulary:
    samba-derived multi-role system
Traits:
    layered percussion
    interlocking timelines
Pattern corpus: required
```

## Swing

```text
Kind: StyleTemplate / PerformanceFeel
Important:
    swing is not a fixed 2:1 ratio
Represent:
    timing-ratio profile
    accent profile
    articulation profile
    role-specific feel
```

## Shuffle

```text
Kind: PatternFamily / StyleTemplate
Represent:
    triplet-derived long-short subdivision family
    role-specific backbeat behavior
Subtypes:
    Half-Time Shuffle
    Double-Time Shuffle
    Texas Shuffle
    Chicago Shuffle
    Purdie Shuffle
    Rosanna Shuffle
```

## Straight Eighths

```text
Kind: PerformanceTemplate
Represent:
    even subdivision
    no swing displacement
```

## Boogie-Woogie / Eight-to-the-Bar

```text
Kind: StyleTemplate
Roles:
    bass ostinato
    chord/right-hand rhythm
Traits:
    repeated eighth-note propulsion
    shuffle/swing-compatible timing
```

## Backbeat

```text
Kind: PatternFamily
Typical role:
    snare/accent voice
Core geometry in 4/4:
    beats 2 and 4
```

## Four-on-the-Floor

```text
Kind: PatternFamily / role pattern
Typical role: bass drum
Core geometry in 4/4:
    beats 1,2,3,4
```

## Two-Beat

```text
Kind: PatternFamily / role pattern
Typical low-role geometry in 4/4:
    beats 1 and 3
```

## Half-Time

```text
Kind: RhythmicProcess / GrooveTemplate
Effect:
    perceived backbeat/pulse rate halved relative to prevailing meter
```

## Double-Time

```text
Kind: RhythmicProcess / GrooveTemplate
Effect:
    perceived rhythmic activity doubled relative to prevailing meter
```

## Train Beat

```text
Kind: PatternFamily
Roles:
    alternating/snare-like continuous subdivision
    accented pulse structure
Pattern corpus: required
```

## Second-Line

```text
Kind: StyleTemplate
Context: New Orleans
Traits:
    syncopated layered percussion
    Spanish-tinge/tresillo-related vocabulary may participate
Pattern corpus: required
```

## New Orleans Spanish-Tinge

```text
Kind: PatternFamily
Vocabulary:
    tresillo
    habanera
    related syncopated cells
```

## Tresillo-over-Backbeat

```text
Kind: CompositePattern
Components:
    Tresillo role
    Backbeat role
Represent as:
    multi-role composite, not flattened unless required
```

## Motown Backbeat

```text
Kind: StyleTemplate
Core:
    backbeat-oriented drum architecture
Pattern corpus: required
```

## Disco

```text
Kind: StyleTemplate
Core:
    FourOnTheFloor low role
    backbeat
    subdividing upper role
```

## Rock Beat

```text
Kind: StyleTemplate
Core:
    low-role pulse
    backbeat
    optional eighth-note upper subdivision
```

## Surf Beat

```text
Kind: PatternFamily / StyleTemplate
Pattern corpus: required
```

## D-Beat

```text
Kind: PatternFamily
Pattern corpus: required
```

## Blast Beat

```text
Kind: PatternFamily
Traits:
    very dense alternating/coincident drum-role patterns
Pattern corpus: required
```

## One Drop

```text
Kind: StyleTemplate
Context: reggae
Core trait:
    omission/de-emphasis of beat 1
    strong beat-3 event in common 4/4 representation
Multi-role pattern corpus: required
```

## Rockers

```text
Kind: StyleTemplate
Context: reggae
Pattern corpus: required
```

## Steppers

```text
Kind: StyleTemplate
Context: reggae
Typical low role:
    four-on-the-floor tendency
Pattern corpus: required
```

## Skank

```text
Kind: PatternFamily
Typical role:
    guitar/keyboard offbeat accompaniment
Represent:
    offbeat placement family
```

## Bubble

```text
Kind: PatternFamily
Typical role:
    keyboard/organ
Pattern corpus: required
```

## Dancehall

```text
Kind: StyleTemplate
Pattern families:
    Dembow and related grooves
```

## Dembow

```text
Kind: PatternFamily
Pattern corpus: required
```

---

# 54. Additive and Aksak Template Representation

Asymmetrical dance types require explicit additive grouping.

```csharp
public sealed record AdditiveMeterProfile(
    IReadOnlyList<int> Groups,
    int SubdivisionUnit);
```

Catalog members:

```text
Aksak
Limping Rhythm
Bulgarian Rhythm
Paidushko / Pajduško — commonly 5-unit organization
Rachenitsa / Râčenica — commonly 7-unit organization
Daichovo / Dajčovo — commonly 9-unit organization
Kopanitsa — commonly 11-unit organization
Buchimish — commonly 15-unit organization
Lesnoto
Pravo
Kalamatianos
Zeibekiko
Hasapiko
Syrtos
```

Do not represent these merely as numerator values such as `7/8`.

Store the grouping explicitly, for example:

```text
Groups = [2,2,3]
```

when that grouping applies to the selected regional/style subtype.

The additive grouping itself influences:

```text
accent structure
onset placement
pattern selection
phrase grouping
```

---

# 55. Shared Geometry Registry

Several culturally distinct names may use the same onset geometry.

Do not duplicate arrays.

```csharp
public sealed record RhythmGeometry(
    string Id,
    int CycleUnits,
    IReadOnlyList<int> Onsets);
```

```csharp
public sealed record NamedRhythmReference(
    string Id,
    string Name,
    NamedRhythmKind Kind,
    string? GeometryId,
    string? TemplateId,
    IReadOnlyList<string> Aliases);
```

Examples:

```text
Geometry.Tresillo
    [0,3,6] / 8

Geometry.SonClave32
    [0,3,6,10,12] / 16
```

Names may share geometry:

```text
SonClave32      -> Geometry.SonClave32
BoDiddleyBeat   -> Geometry.SonClave32
```

but retain distinct semantic identities.

---

# 56. Accent Semantics

Do not infer a fixed accent hierarchy merely because an onset occurs on a strong metric beat.

Keep separate:

```text
MetricAccent
CellAccent
StyleAccent
RoleAccent
PhraseAccent
PerformanceAccent
```

Definitional accents established in the current catalog:

```text
ScotchSnap:
    first short onset accented

AllaZoppa:
    middle syncopated long onset accented
```

Onset geometries whose internal accent pattern should remain unspecified by default:

```text
Tresillo
Habanera
Cinquillo
SonClave32
SonClave23
RumbaClave32
RumbaClave23
ClaveSon68
Bembe
Charleston
ReverseCharleston
```

---

# 57. Rotation Policy

Every cyclic geometry can be mathematically rotated.

But a rotation becomes a separately named rhythm only when musical practice names the orientation.

Explicit named orientation pairs:

```text
SonClave32
SonClave23

RumbaClave32
RumbaClave23
```

A one-pulse rotation of Tresillo is simply:

```text
Rotate(Tresillo, 1)
```

unless a recognized style supplies another established name.

---

# 58. Scaling Policy

Fixed cells are identified primarily by normalized interval ratios, not absolute note values.

Example:

```text
Tresillo = [3,3,2]
```

may be rendered at multiple proportional scales when the selected template permits it.

Store separately:

```text
NormalizedRatio
CycleUnits
Onsets
```

from:

```text
RenderedGridUnit
Tempo
GateDuration
```

---

# 59. Composite Rhythms

Some familiar named rhythms are fundamentally multi-role composites.

Examples:

```text
Tresillo-over-Backbeat
Rock Beat
Disco
Bossa Nova
Samba
Reggae One Drop
Tango accompaniment
Waltz accompaniment
```

Represent them as simultaneous role patterns:

```csharp
public sealed record CompositeRhythmPattern(
    string Id,
    int CyclePulses,
    IReadOnlyList<CompositeRolePattern> Roles);

public sealed record CompositeRolePattern(
    string RoleId,
    string PatternId,
    int PhaseOffset);
```

Do not flatten composites to one onset set unless an analysis operation explicitly asks for the resultant rhythm.

---

# 60. Resultant Rhythm

When multiple roles are combined, the engine may compute their resultant attack stream.

```csharp
IReadOnlyList<int> ComputeResultant(
    IEnumerable<RhythmTrack> tracks);
```

Useful modes:

```text
Union
    any role attack produces one resultant onset

Weighted
    coincident attacks increase resultant accent/weight
```

This provides a bridge between multi-role style generation and single-stream rhythmic analysis.

---

# 61. Canonical Initial Registry

The initial registry should contain at least the following names.

## Fixed Cells

```text
RhythmicModeI
RhythmicModeII
RhythmicModeIII
RhythmicModeIV
RhythmicModeV
RhythmicModeVI

Iamb
Trochee
Dactyl
Anapest
Spondee
Tribrach
Amphibrach
Amphimacer
Cretic
Bacchius
Antibacchius
Molossus
Choriamb
IonicMajor
IonicMinor
PaeonI
PaeonII
PaeonIII
PaeonIV

ScotchSnap
ScottishSnap
LombardRhythm
LombardicRhythm
AllaZoppa

Tresillo
Habanera
Cinquillo
CinquilloCubano
DoubleTresillo
SonClave32
SonClave23
RumbaClave32
RumbaClave23
ClaveSon68
FumeFumeClave
Bembe
BembeBellPattern
Charleston
ReverseCharleston
Gallop
ReverseGallop
BoDiddleyBeat
FourOnTheFloorPattern
TwoBeatPattern
BackbeatPattern
```

Aliases should point to one canonical object where appropriate.

## Style Templates

```text
FrenchOverture
Siciliana
Pastoral
Sarabande
Gavotte
Bourree
Minuet
Courante
Corrente
Gigue
Hornpipe
Polonaise
Mazurka
Krakowiak
Oberek
Kujawiak
Waltz
Landler
Polka
Galop
March
FuneralMarch
BoleroSpanish
Fandango
Seguidilla
Jota
Tarantella

Tango
Milonga
CubanContradanza
Danzon
BossaNova
Samba
PartidoAlto
Baiao
SambaReggae
BoleroCuban

Swing
Shuffle
StraightEighths
HalfTimeShuffle
DoubleTimeShuffle
TexasShuffle
ChicagoShuffle
BoogieWoogie
CharlestonComping
BackbeatGroove
FourOnTheFloorGroove
TwoBeatGroove
HalfTimeGroove
DoubleTimeGroove
TrainBeat
SecondLine
NewOrleansSpanishTinge
TresilloOverBackbeat
PurdieShuffle
RosannaShuffle
MotownBackbeat
Disco
RockBeat
SurfBeat
DBeat
BlastBeat
SkankGroove
GallopGroove
ReverseGallopGroove

OneDrop
Rockers
Steppers
Skank
Bubble
Dancehall
Dembow

Aksak
LimpingRhythm
BulgarianRhythm
Paidushko
Rachenitsa
Daichovo
Kopanitsa
Buchimish
Lesnoto
Pravo
Kalamatianos
Zeibekiko
Hasapiko
Syrtos
```

## Pattern Families

```text
Cascara
Martillo
Tumbao
Baqueteo
MamboBell
MozambiqueBell
Songo
Bamboula
Sica
PartidoAltoPattern
BaiaoPattern
SambaReggaePattern
TrainBeatPattern
SecondLinePattern
SkankPattern
BubblePattern
DembowPattern
PurdieShufflePattern
RosannaShufflePattern
TexasShufflePattern
ChicagoShufflePattern
HalfTimeShufflePattern
DoubleTimeShufflePattern
BoogieWoogiePattern
SurfBeatPattern
DBeatPattern
BlastBeatPattern
MotownBackbeatPattern
DiscoPattern
RockBeatPattern
OneDropPattern
RockersPattern
SteppersPattern
```

## Rhythmic Processes

```text
Isorhythm
Talea
Hocket
ColorationRhythm
Hemiola
Sesquialtera
ProportionalRhythm
Proportions
DottedRhythm
DoubleDottedRhythm
Syncopation
CrossRhythm
Polyrhythm
Polymeter
AdditiveRhythm
DivisiveRhythm
EuclideanRhythm
ResultantRhythm
InterferenceRhythm
PhaseRhythm
Phasing
MetricDisplacement
MetricDissonance
MetricModulation
Augmentation
Diminution
RhythmicCanon
RhythmicOstinato
RhythmicPalindrome
NonRetrogradableRhythm
CrossAccent
AdditiveMeter
MixedMeter
ChangingMeter
IrrationalRhythm
IrrationalMeter
SwingRatio
```

---

# 62. Naming and Alias Rules

Canonical IDs must be ASCII-safe and stable.

Examples:

```text
Bourrée   -> Bourree
Ländler   -> Landler
Danzón    -> Danzon
Baião     -> Baiao
Cáscara   -> Cascara
Sicá      -> Sica
Râčenica  -> Rachenitsa
Dajčovo   -> Daichovo
```

Store typographically correct display names separately.

Do not use display spelling as a serialization key.

---

# 63. Similar Names That Must Remain Distinct

```text
Gallop
    fixed short-long popular/rock cell or groove family

Galop
    historical fast dance template

Bolero.Spanish
    Spanish triple-meter dance

Bolero.Cuban
    Cuban duple-meter genre/template

Courante
    French/historical family

Corrente
    Italian/historical family

Swing
    feel/template

SwingRatio
    timing parameter/process

Tresillo
    fixed finite cell

TresilloOverBackbeat
    composite multi-role groove

BackbeatPattern
    finite role pattern

RockBeat
    multi-role style template
```

---

# 64. Template Maturity

Every catalog entry must indicate implementation maturity.

```csharp
public enum TemplateMaturity
{
    CatalogOnly,
    Skeleton,
    Functional,
    CorpusBacked,
    Validated
}
```

Meanings:

```text
CatalogOnly
    registered name; detailed rules not yet entered

Skeleton
    meter/roles/broad rules exist; pattern corpus incomplete

Functional
    sufficient data exists for useful generation

CorpusBacked
    substantial source-backed vocabulary is present

Validated
    generation and recognition have been tested against reference material
```

---

# 65. Initial Maturity Assignments

## Functional or better

```text
Waltz.General
Mazurka.General
BossaNova.GilbertoDerived
Tango.RioDeLaPlata.GoldenAge
Samba.General
Bolero.Spanish
Bolero.Cuban
```

## Skeleton

```text
FrenchOverture
Siciliana
Pastoral
Sarabande
Gavotte
Bourree
Minuet
Courante
Corrente
Gigue
Hornpipe
Polonaise
Krakowiak
Oberek
Kujawiak
Landler
Polka
Galop
March
FuneralMarch
Fandango
Seguidilla
Jota
Tarantella
Milonga
CubanContradanza
Danzon
PartidoAlto
Baiao
SambaReggae
Swing
Shuffle
BoogieWoogie
SecondLine
OneDrop
Rockers
Steppers
Dancehall
Aksak
Paidushko
Rachenitsa
Daichovo
Kopanitsa
Buchimish
Lesnoto
Pravo
Kalamatianos
Zeibekiko
Hasapiko
Syrtos
```

## CatalogOnly / pattern corpus pending

```text
Cascara
Martillo
Tumbao
Baqueteo
MamboBell
MozambiqueBell
Songo
Bamboula
Sica
Bubble
Dembow
SurfBeat
DBeat
BlastBeat
```

This is deliberately conservative. Missing data must be represented explicitly rather than replaced by invented onset arrays.

---

# 66. Master Catalog Data Schema

All names in this section should be serializable through one registry.

Fixed-cell example:

```json
{
  "id": "Tresillo",
  "name": "Tresillo",
  "kind": "FixedCell",
  "geometry": {
    "cycleUnits": 8,
    "onsets": [0, 3, 6]
  },
  "ratio": [3, 3, 2],
  "aliases": [],
  "templateIds": [],
  "tags": [
    "LatinDerived",
    "Syncopated",
    "ThreeAttack"
  ]
}
```

Style example:

```json
{
  "id": "Sarabande",
  "name": "Sarabande",
  "kind": "StyleTemplate",
  "templateId": "Sarabande.General",
  "aliases": [],
  "tags": [
    "EuropeanDance",
    "TripleMeter"
  ]
}
```

Process example:

```json
{
  "id": "Hemiola",
  "name": "Hemiola",
  "kind": "RhythmicProcess",
  "processId": "Process.Hemiola",
  "aliases": []
}
```

---

# 67. Catalog Registry Interface

```csharp
public interface IRhythmCatalog
{
    NamedRhythmReference Get(string id);

    IReadOnlyList<NamedRhythmReference> GetByKind(
        NamedRhythmKind kind);

    IReadOnlyList<NamedRhythmReference> Search(
        string text);

    IReadOnlyList<NamedRhythmReference> GetByTag(
        string tag);
}
```

Examples:

```text
GetByKind(FixedCell)
GetByKind(StyleTemplate)
GetByTag("Reggae")
GetByTag("TripleMeter")
GetByTag("LatinDerived")
```

The caller should not need to know in advance whether a name resolves to a cell, template, family, or process.

---

# 68. Required Implementation Behavior for Catalog-Only Styles

A cataloged style whose detailed pattern corpus is incomplete must still behave predictably.

Allowed behavior:

```text
1. expose metadata;
2. expose known meter and role constraints;
3. expose known pattern-family references;
4. generate only from explicitly available material;
5. mark derived material as Derived or Provisional;
6. report incomplete maturity in GenerationTrace.
```

Forbidden behavior:

```text
inventing a supposedly canonical rhythm;
hiding missing pattern data;
using an unrelated fixed cell merely because it seems stylistically plausible;
reporting CatalogOnly or Skeleton data as historically validated.
```

---

# 69. Complete Implementation Objective

The rhythm subsystem is complete at the architecture level when it can represent all four classes:

```text
FixedCell
StyleTemplate
PatternFamily
RhythmicProcess
```

and every item in the master catalog exists in the registry even if some begin at `CatalogOnly` or `Skeleton` maturity.

The complete path is:

```text
Named item
    ↓
Catalog classification
    ↓
Fixed geometry
    OR
Template grammar
    OR
Pattern family
    OR
Rhythmic process
    ↓
Candidate generation
    ↓
Transformation
    ↓
Role combination
    ↓
Style evaluation
    ↓
Phrase context
    ↓
Rhythm realization
```

The distinctions are therefore explicit:

```text
Tresillo
    actual finite rhythm

Bossa Nova
    bounded generative grammar containing many possible rhythms

Tumbao
    pattern family contributing to one or more templates

Hemiola
    organizational process that can transform or reinterpret material
```

All belong in the rhythm system, but they are not the same kind of object.

---

# 70. Final Registry Requirement

The lists in this document are part of the initial required registry.

At startup, validation should confirm that every canonical ID in this catalog is either:

```text
implemented
```

or explicitly marked:

```text
CatalogOnly
Skeleton
```

No listed rhythmic name should silently disappear merely because its detailed corpus has not yet been populated.

This preserves the breadth of the vocabulary while allowing the implementation to mature incrementally.


# Parameterized Rhythmic Generation System

## Purpose

Implement two complementary rhythm sources for use with pitch material such as a twelve-tone row:

1. **Rhythmic Cells** — short, explicitly defined duration/accent patterns.
2. **Cyclic Rhythmic Resultants** — longer rhythms generated from synchronized periodic processes and transformed through a configurable sequence of operations.

The cyclic system is inspired by Joseph Schillinger's use of **interference of periodicities** and **rhythmic resultants**, but it should not be limited to direct clock interference. The useful implementation is a parameterized transformation system in which periodic interference supplies seed material and subsequent operations reshape that material into rhythms of arbitrary practical length and complexity.

The system should be deterministic and reproducible from its parameter set.

---

# 1. Rhythmic Cells

## 1.1 Definition

A rhythmic cell is a short ordered sequence of attacks.

Each attack contains:

- a duration;
- an optional accent value.

Pitch and meter are not intrinsic properties of the cell.

Conceptually:

```text
RhythmicCell =
[
    (Duration1, Accent1),
    (Duration2, Accent2),
    ...
]
```

Recommended initial cell length:

```text
MinimumEvents = 2
MaximumEvents = 4
```

A fifth event may eventually be allowed, but longer repeating structures should normally be represented by the cyclic rhythm system instead.

## 1.2 Duration Representation

Durations should be stored in integer multiples of a configurable primitive time unit.

For example, if:

```text
PrimitiveUnit = 1/16 note
```

then:

```text
1 = sixteenth
2 = eighth
3 = dotted eighth
4 = quarter
```

This integer representation makes scaling, partitioning, merging, comparison, and clock synchronization straightforward.

## 1.3 Accent Representation

Accent should be independent of meter.

Possible representations include:

```text
0 = unaccented
1 = accented
```

or a graded system:

```text
0 = none
1 = weak
2 = medium
3 = strong
```

The implementation should not assume that an accented event is metrically strong.

Example:

```text
Durations: [1, 1, 2]
Accents:   [1, 0, 0]
```

and

```text
Durations: [1, 1, 2]
Accents:   [0, 1, 0]
```

are distinct rhythmic cells.

---

# 2. Cyclic Rhythmic Resultants

## 2.1 General Principle

The cyclic generator begins with two or more periodic pulse streams.

Example:

```text
Clock A period = 5
Clock B period = 3
```

Their attacks occur at:

```text
A: 0, 5, 10, 15, ...
B: 0, 3, 6, 9, 12, 15, ...
```

Combining their attacks produces:

```text
0, 3, 5, 6, 9, 10, 12, 15
```

and therefore the duration sequence:

```text
[3, 2, 1, 3, 1, 2, 3]
```

The synchronized periodic processes therefore generate a **seed rhythmic resultant**.

The system should treat this resultant as raw material, not necessarily as the final rhythm.

---

# 3. Generator Parameters

The generator should accept an arbitrary list of periodic sources.

Conceptually:

```text
PeriodicSource
{
    Period
    Phase
    Weight
    Enabled
}
```

## 3.1 Period

The period is an integer multiple of the primitive time unit.

Example:

```text
Period = 5
```

means one attack every five primitive units.

## 3.2 Phase

Phase offsets the starting position of a clock.

Example:

```text
Period = 5
Phase  = 2
```

produces attacks at:

```text
2, 7, 12, 17, ...
```

Phase should be independently configurable for every clock.

## 3.3 Weight

A clock may optionally carry a weight used when several clocks attack simultaneously.

For example:

```text
Clock A weight = 1
Clock B weight = 2
```

A coincidence can then be converted into an accent value.

Weight is optional and should not affect timing.

## 3.4 Number of Clocks

The implementation should support:

```text
MinimumClocks = 2
```

with no unnecessarily low hard maximum.

Two- and three-clock systems will probably be most common, but the architecture should permit more.

---

# 4. Seed Resultant Construction

## 4.1 Attack Union

Generate attacks from every enabled periodic source.

Combine all attacks into a sorted set of time positions.

Coincident attacks occupy one time position but may retain information about how many or which clocks coincided.

Example:

```text
Clock 3: 0, 3, 6, 9, 12, 15
Clock 5: 0, 5, 10, 15
```

Union:

```text
0, 3, 5, 6, 9, 10, 12, 15
```

## 4.2 Convert Attack Positions to Durations

Adjacent attack positions are converted into inter-onset durations.

```text
[0, 3, 5, 6, 9, 10, 12, 15]
```

becomes:

```text
[3, 2, 1, 3, 1, 2, 3]
```

For a closed cycle, include the interval from the final attack back to the beginning of the next cycle.

## 4.3 Natural Cycle Length

For integer-period clocks beginning in phase, the natural synchronization length is normally the least common multiple of their periods.

Example:

```text
LCM(3, 5) = 15
```

However, the final generated rhythm must not be required to retain this natural cycle length.

---

# 5. Transformation Pipeline

The primary implementation requirement is that transformations be **composable**.

A resultant should pass through zero or more transformations in sequence.

Conceptually:

```text
Periodic Sources
      ↓
Interference Resultant
      ↓
Transformation
      ↓
Transformation
      ↓
Transformation
      ↓
Length / Event Constraints
      ↓
Final Rhythm
```

Each transformation should accept a rhythmic sequence and return another rhythmic sequence.

A useful abstraction is:

```text
IRhythmTransform
{
    Rhythm Apply(Rhythm input, TransformParameters parameters);
}
```

The transformation sequence itself should be data rather than hard-coded logic.

Example:

```text
Interference
→ Rotate
→ Split
→ Permute
→ Scale
→ Truncate
```

---

# 6. Required Transformations

## 6.1 Rotation

Circularly shift the sequence.

Example:

```text
[3, 2, 1, 3]
```

rotated by one position:

```text
[2, 1, 3, 3]
```

Parameter:

```text
RotationOffset
```

## 6.2 Retrograde

Reverse the duration sequence.

```text
[3, 2, 1, 4]
```

becomes:

```text
[4, 1, 2, 3]
```

Accent information should reverse with the corresponding events unless explicitly configured otherwise.

## 6.3 Circular Permutation

Generate or select among the circular rotations of a rhythmic sequence.

For:

```text
[a, b, c]
```

the circular permutations are:

```text
[a, b, c]
[b, c, a]
[c, a, b]
```

The system may either:

- select one permutation;
- enumerate all permutations;
- concatenate selected permutations.

## 6.4 Arbitrary Permutation

Allow unrestricted reordering of durations.

Example:

```text
[3, 3, 3, 3, 4]
```

may become:

```text
[3, 3, 4, 3, 3]
```

Selection may be:

- deterministic by index;
- exhaustive;
- pseudo-random using an explicit seed.

## 6.5 Grouping

Partition a sequence into larger groups.

Example:

```text
[1, 2, 1, 3, 2, 1]
```

could be grouped as:

```text
[[1, 2], [1, 3], [2, 1]]
```

Groups can then be transformed or permuted as units.

Grouping must preserve the durations within each group unless another transform explicitly changes them.

## 6.6 Group Permutation

Reorder groups while preserving their internal content.

Example:

```text
A = [1, 2]
B = [1, 3]
C = [2, 1]
```

may become:

```text
C + A + B
```

resulting in:

```text
[2, 1, 1, 2, 1, 3]
```

## 6.7 Split / Fraction

Replace one duration with two or more positive durations whose sum equals the original.

Example:

```text
4
```

may become:

```text
1 + 3
2 + 2
3 + 1
1 + 1 + 2
```

Possible parameters:

```text
TargetIndices
AllowedPartitions
MaximumParts
MinimumPartDuration
```

This operation increases attack density without changing total duration.

## 6.8 Merge

Replace adjacent durations by their sum.

Example:

```text
[1, 2, 1, 3]
```

merging the first two events produces:

```text
[3, 1, 3]
```

Possible parameters:

```text
MergeStartIndex
MergeCount
MaximumMergedDuration
```

This operation reduces attack density without changing total duration.

## 6.9 Augmentation

Multiply all durations by an integer or rational scale factor.

Example:

```text
[1, 2, 1]
```

with factor 2:

```text
[2, 4, 2]
```

## 6.10 Diminution

Divide durations by a valid scale factor.

The implementation should preserve integer primitive units unless fractional primitive units are explicitly allowed.

Example:

```text
[4, 2, 2]
```

divided by 2:

```text
[2, 1, 1]
```

## 6.11 Selective Scaling

Scale only selected events or duration classes.

Example:

```text
[1, 2, 1, 3]
```

scale every duration of value 1 by 2:

```text
[2, 2, 2, 3]
```

This provides much greater flexibility than uniform augmentation.

---

# 7. Algebraic Expansion

A rhythmic sequence may be expanded multiplicatively.

Given:

```text
D = [2, 1, 1]
```

an order-2 expansion can be constructed by scaling the entire sequence by each member of the sequence:

```text
2 × [2, 1, 1] = [4, 2, 2]
1 × [2, 1, 1] = [2, 1, 1]
1 × [2, 1, 1] = [2, 1, 1]
```

Concatenating gives:

```text
[4, 2, 2, 2, 1, 1, 2, 1, 1]
```

This turns a short sequence into a considerably longer derived rhythm while retaining a mathematical relationship to the source.

Parameters:

```text
ExpansionOrder
MaximumGeneratedEvents
MaximumGeneratedDuration
```

Expansion order must be bounded because sequence length can grow rapidly.

---

# 8. Selection and Length Control

The final rhythm should not be forced to equal the natural LCM cycle of the clocks.

The generator should support independent final constraints.

## 8.1 Exact Event Count

```text
ExactEvents = N
```

## 8.2 Event Range

```text
MinimumEvents
MaximumEvents
```

## 8.3 Exact Total Duration

```text
ExactDuration = T
```

## 8.4 Duration Range

```text
MinimumDuration
MaximumDuration
```

## 8.5 Truncation

Stop a generated sequence when a duration or event-count target is reached.

A truncation policy must specify what happens if the final event would cross the target duration:

```text
Reject
ShortenFinalEvent
AllowOvershoot
```

`Reject` should be the default if duration integrity is important.

## 8.6 Repetition

Repeat a sequence until a requested event count or duration is reached.

Example:

```text
[3, 2, 1]
```

repeated:

```text
[3, 2, 1, 3, 2, 1, ...]
```

## 8.7 Subsequence Selection

Select a contiguous or non-contiguous subset from a generated resultant.

Possible parameters:

```text
StartIndex
Length
SelectionMask
```

---

# 9. Concatenation and Recursive Combination

## 9.1 Concatenation

Several independently generated resultants may be joined.

```text
R1 + R2 + R3
```

This permits large-scale rhythmic structures to remain built from relatively simple generators.

## 9.2 Alternation

Alternate between resultants.

Example:

```text
R1, R2, R1, R3, R1, R2
```

## 9.3 Recursive Interference

A transformed resultant may itself be interpreted as a periodic structure and combined with another resultant.

This should be considered an advanced operation because it can rapidly create large structures.

The architecture should allow it without requiring it in the initial implementation.

---

# 10. Accent Generation

Accent should remain a distinct parameter layer.

The rhythmic duration structure and accent structure should be independently generated where possible.

## 10.1 Explicit Accent Vector

Example:

```text
Durations: [3, 3, 4, 3, 3]
Accents:   [1, 0, 0, 1, 0]
```

## 10.2 Periodic Accent Cycle

Apply an independent accent clock.

Example:

```text
AccentPeriod = 3
```

Every third attack receives an accent.

## 10.3 Coincidence Accent

Clock coincidences may generate stronger attacks.

Example:

```text
one clock attacks      → Accent 0
two clocks coincide    → Accent 1
three clocks coincide  → Accent 2
```

The exact mapping should be configurable.

## 10.4 Accent Rotation

Accent patterns may be rotated independently of the duration pattern.

This permits the same durations to generate several perceptually distinct rhythms.

---

# 11. Bossa-Nova Example

A familiar bossa-nova timeline may be represented by the inter-onset durations:

```text
[3, 3, 4, 3, 3]
```

Total duration:

```text
16 primitive units
```

Number of attacks:

```text
5
```

This rhythm need not be required to arise as a direct interference resultant.

Instead, the generator may derive or select the duration vocabulary:

```text
{3, 4}
```

and impose:

```text
ExactEvents   = 5
ExactDuration = 16
```

The integer constraint is:

```text
d1 + d2 + d3 + d4 + d5 = 16
```

with:

```text
di ∈ {3, 4}
```

The only multiset satisfying this is:

```text
{3, 3, 3, 3, 4}
```

Permutation then supplies:

```text
[3, 3, 4, 3, 3]
```

This illustrates the central design principle:

> **Periodic generators establish rhythmic relationships; transformations and constraints establish the final rhythm.**

The implementation should therefore not attempt to make direct clock interference a universal generator of every desired rhythmic pattern.

---

# 12. Recommended Data Model

A possible conceptual model is:

```text
Rhythm
{
    Events[]
    IsCyclic
    PrimitiveUnit
}

RhythmEvent
{
    Duration
    Accent
}

PeriodicSource
{
    Period
    Phase
    Weight
    Enabled
}

RhythmGeneratorParameters
{
    PeriodicSources[]
    TransformPipeline[]

    ExactEvents?
    MinimumEvents?
    MaximumEvents?

    ExactDuration?
    MinimumDuration?
    MaximumDuration?

    RandomSeed?
}

TransformStep
{
    TransformType
    Parameters
}
```

The exact class design is implementation-dependent, but the generator configuration should be serializable.

A complete generated rhythm should be reproducible from:

```text
GeneratorParameters + RandomSeed
```

where randomness is used.

---

# 13. Determinism

Every operation should be deterministic unless explicitly configured otherwise.

If pseudo-random choices are permitted, they must use an explicit stored seed.

Therefore:

```text
Generate(parameters, seed)
```

must always return the same rhythm for identical inputs.

This is important for:

- reproducibility;
- editing;
- undo/redo;
- serialization;
- comparison of alternatives;
- regeneration of saved compositions.

---

# 14. Search / Enumeration Modes

Transformations such as permutation, splitting, grouping, or constrained selection can produce many possible results.

The generator should support at least three modes:

```text
Single
Enumerate
RandomSample
```

## Single

Return one deterministic result selected by parameter values.

## Enumerate

Return every valid result up to an explicit limit.

## RandomSample

Return one or more pseudo-random valid results using an explicit seed.

All enumeration routines require maximum-result safeguards.

---

# 15. Validity Constraints

Every generated final rhythm must satisfy:

```text
Duration > 0 for every event
```

and, when specified:

```text
MinimumEvents <= EventCount <= MaximumEvents
MinimumDuration <= TotalDuration <= MaximumDuration
```

If exact constraints are specified:

```text
EventCount == ExactEvents
TotalDuration == ExactDuration
```

Transformations that cannot satisfy the active constraints should return failure rather than silently altering them.

---

# 16. Separation of Concerns

The implementation should keep the following logically independent:

```text
Pitch
Rhythm
Accent
Meter
Tempo
Articulation
Dynamics
```

A rhythmic cell or generated cyclic rhythm contains no pitch information.

Meter should not be required to generate a rhythm.

A generated rhythm can later be mapped into whatever metrical structure the calling system chooses.

---

# 17. Minimum Initial Implementation

A useful first implementation should include:

### Primitive generation

```text
Periodic source generation
Attack union
Coincidence detection
Resultant-duration extraction
```

### Transformations

```text
Rotation
Retrograde
Circular permutation
Arbitrary permutation
Split
Merge
Uniform scaling
Selective scaling
Concatenation
Repetition
Truncation
Subsequence selection
```

### Constraints

```text
Exact / minimum / maximum event count
Exact / minimum / maximum total duration
Minimum / maximum individual duration
```

### Accent operations

```text
Explicit accent vector
Coincidence-derived accents
Independent periodic accent pattern
Accent rotation
```

### Reproducibility

```text
Serializable parameter set
Explicit random seed
Deterministic regeneration
```

---

# 18. Later Extensions

The following can be added after the basic system is functioning:

```text
Algebraic expansion
Grouped permutations
Recursive interference
Weighted transformation choice
Constraint-guided search
Transformation depth limits
Pattern similarity / distance metrics
Duplicate-equivalence detection under rotation
Duplicate-equivalence detection under retrograde
```

For cyclic rhythms, equivalence under rotation may be especially useful: two sequences that differ only in their chosen starting point can optionally be treated as one cyclic pattern.

---

# 19. Core Design Principle

The system should not ask:

> Can this final rhythm be generated directly by synchronized clocks?

It should instead ask:

> Can synchronized periodicities provide structured rhythmic material from which this rhythm can be derived through explicit, parameterized transformations?

The first approach produces a narrow mathematical family.

The second preserves the structural advantages of periodic generation while allowing a very wide range of rhythm lengths, densities, accent patterns, and surface forms.

The resulting architecture is:

```text
CLOCKS
   ↓
INTERFERENCE
   ↓
RESULTANT
   ↓
TRANSFORMATION PIPELINE
   ↓
CONSTRAINT FILTER
   ↓
ACCENT LAYER
   ↓
FINAL RHYTHM
```

This should remain separate from the short rhythmic-cell palette. The two systems are complementary:

```text
Rhythmic Cell
    = short, explicitly defined local gesture

Cyclic Resultant Generator
    = parameterized construction of longer rhythmic structures
```

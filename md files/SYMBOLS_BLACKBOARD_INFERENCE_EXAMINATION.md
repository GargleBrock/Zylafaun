# Examination: Symbols, Symbol Values, Blackboard, and Inference Engine

**Document Version:** 1.0  
**Date:** 2025-12-09  
**Author:** Architecture Review  
**Status:** Analytical Examination

---

## Executive Summary

This document examines the architectural relationship between **ZySymbol** (the legacy symbolic value system), **IBlackboard** (the modern knowledge-sharing substrate), and **IInferenceArbiter** (the integration-layer conflict resolver). It identifies areas of overlap, incompatibility, and potential integration pathways.

### Key Findings

1. **Two Parallel Type Systems**: `ZySymbol` represents a legacy LISP-inspired symbolic attribute system, while `IResource.Payload` uses modern C# `object` with runtime type checking
2. **Blackboard is Resource-Oriented**: The blackboard publishes typed resources (harmonic progressions, motifs, constraints) but has no native understanding of ZySymbol semantics
3. **Inference Engine is Stub-Only**: `IInferenceArbiter` currently exists as `StubInferenceArbiter` — no production implementation leverages symbols yet
4. **Symbol Usage is UI-Bound**: Symbols primarily appear in `CompositionDefinitionDialog` for user-facing attribute creation, not in core generation logic
5. **Integration Opportunity**: Symbols could serve as **metadata tags** on blackboard resources or as **constraint payload** structures

---

## 1. The ZySymbol System: Legacy Symbolic Typing

### 1.1 Overview

`ZySymbol.cs` defines a **closed enumeration** of musical and structural concepts, inspired by LISP-style symbolic programming. It predates the modern resource/blackboard architecture.

**Key Characteristics:**

```csharp
internal class ZySymValType
{
    internal enum SymValType
    {
        None, Integer, Boolean, FloatingPoint, String,
        IntArray, Note, Interval, Chord, NoteList,
        NotelistArray, ChordList, ChordListArray
    }
}

internal class ZySymbol
{
    public enum Symbol : int
    {
        // 300+ predefined symbols covering:
        // - Musical elements (Note, Chord, Interval, Rest)
        // - Structural roles (Melody, Harmony, Accompaniment)
        // - Temporal concepts (Tempo symbols: Larghissimo..Prestissimo)
        // - Channel types (DiatonicStaffGroup, PercussionStaffGroup)
        // - Modes (Major, Minor, Dorian, Phrygian, etc.)
        // - Clefs, barlines, meters
        // - Attributes (ZyAttribute, AccentMap, etc.)
        ...
    }
}
```

**Design Philosophy:**
- **Closed set**: Symbols are compile-time constants (enum values)
- **Mapped to other enums**: Some symbol ranges align with external enums (e.g., `ChannelClassGroup`, `HarmonicAnalysisType`)
- **Value typing**: `SymValType` defines what kind of data a symbol can hold (integer, chord, note list, etc.)
- **Dangerous to modify**: Comments warn that changing symbol values breaks external enum mappings

**Usage Locations:**
- `CompositionDefinitionDialog.xaml.cs`: UI for creating symbolic attribute sets
- Legacy channel/event models (mostly dormant in current codebase)
- **NOT used in modern generators or resource payloads**

---

### 1.2 Symbol Value Types

The `SymValType` enum defines **semantic data categories** that symbols can represent:

| Type              | Meaning                                     | Example Use Case                          |
|-------------------|---------------------------------------------|-------------------------------------------|
| `None`            | No value (symbol acts as flag/tag)          | Marker symbols                            |
| `Integer`         | Whole number                                | MIDI note number, beat count              |
| `Boolean`         | True/false                                  | Enable/disable flags                      |
| `FloatingPoint`   | Decimal number                              | Tempo (BPM), dynamic level                |
| `String`          | Text                                        | Chord symbol, progression name            |
| `IntArray`        | Array of integers                           | Accent pattern, rhythm mask               |
| `Note`            | Single pitch representation                 | Tonic note, pedal tone                    |
| `Interval`        | Pitch distance                              | Harmonic interval constraint              |
| `Chord`           | Pitch collection                            | Chord voicing                             |
| `NoteList`        | Sequence of pitches                         | Melodic motif, scale                      |
| `ChordList`       | Sequence of chords                          | Harmonic progression                      |

**Problem**: This type system is **incompatible** with the modern `IResource.Payload` system, which uses:
```csharp
public interface IResource
{
    string Type { get; }         // Free-form string (e.g., "RhythmPattern", "Progression")
    object Payload { get; }      // Arbitrary C# object (dynamic, opaque)
    ...
}
```

**Consequence**: No direct mapping exists between `SymValType.Chord` and a resource with `Type = "Progression"` whose `Payload` contains a chord sequence.

---

## 2. The Blackboard: Modern Knowledge Substrate

### 2.1 Architecture

The blackboard implements a **publish-subscribe knowledge-sharing pattern** for musical abstractions.

**Interface Contract:**

```csharp
public interface IBlackboard
{
    // Resource publication/discovery
    void PublishResource(IResource resource);
    IEnumerable<IResource> QueryResources(string type, Span within, string? treeId = null);

    // Completion tracking (for bottom-up construction)
    void MarkCompleted(string abstractionId, Span span);
    bool IsCompleted(string abstractionId, Span span);

    // Constraint publication
    void PublishConstraint(Constraint constraint);
    IEnumerable<Constraint> QueryConstraints(Span within);

    // Goal scheduling
    void EnqueueGoal(Goal goal);
}
```

**Data Structures:**

```csharp
// Resource: Carries musical knowledge with provenance
public sealed record Resource(
    string Type,              // e.g., "TonicContext", "Progression", "RhythmPattern"
    Span Time,                // Chronon span where resource applies
    Provenance Provenance,    // Who/what/when created it
    object Payload            // Arbitrary data (JSON-serializable preferred)
) : IResource;

// Constraint: Hard requirement or forbidden region
public sealed record Constraint(
    string Name,              // e.g., "Meter", "KeyConstraint", "VoiceRange"
    Span Time,                // Chronon span where constraint applies
    object? Payload,          // Constraint parameters
    Provenance Provenance
);

// Provenance: Audit trail
public sealed record Provenance(
    string SourceAbstractionId,
    OriginKind Origin,        // Generated | UserAssigned | BacktrackInternal
    DateTimeOffset Timestamp,
    string? InitiatingUser = null,
    string? Lineage = null
);
```

**Key Properties:**
- **Type-agnostic**: Resource `Type` is a free-form string, not tied to `ZySymbol`
- **Opaque payloads**: Payload is `object`, requiring runtime type checking or convention
- **Temporal indexing**: All resources/constraints are indexed by chronon span
- **Bottom-up construction**: Abstractions mark completion, enabling parent activation
- **Provenance tracking**: Every resource carries origin metadata

---

### 2.2 Blackboard vs. Symbols: Incompatibility Analysis

| Aspect                | ZySymbol System                  | Blackboard System                     |
|-----------------------|----------------------------------|---------------------------------------|
| **Type Definition**   | Closed enum (compile-time)       | Open string (runtime)                 |
| **Value Semantics**   | `SymValType` defines categories  | `object` Payload (opaque)             |
| **Extensibility**     | Requires code changes            | Add new `Type` strings dynamically    |
| **Musical Theory**    | Baked into enum names            | Theory-agnostic (payload defines)     |
| **Temporal Context**  | Not inherently temporal          | Every resource has `Span Time`        |
| **Provenance**        | None                             | Built-in `Provenance` tracking        |
| **UI Binding**        | Yes (CompositionDefinitionDialog)| Indirect (via `ResourceRef` display)  |

**Example Mismatch:**

```csharp
// Symbol-based approach (legacy):
var chordSymbol = ZySymbol.Symbol.Chord;
var chordValue = new { Root = 60, Quality = "Major7" }; // No type safety!

// Blackboard approach (modern):
var progression = new Resource(
    Type: "Progression",
    Time: new Span(0, 4800),
    Provenance: Provenance.Generated("HarmonyAbstraction"),
    Payload: new { Chords = new[] { "Cmaj7", "Dm7", "G7" }, Key = "C" }
);
blackboard.PublishResource(progression);
```

**Critical Gap**: There's no bridge class that maps `ZySymbol.Symbol.Chord` + `SymValType.Chord` to a blackboard resource with `Type = "Progression"`.

---

## 3. The Inference Engine: Arbitration and Integration

### 3.1 Role in the Architecture

The **IInferenceArbiter** sits at the **Integration Layer** (penultimate level before Surface). Its job:

1. **Resolve conflicts** when multiple `SurfaceSpanDescriptor` resources overlap
2. **Derive influences** (contextual parameters) from conflicting resources
3. **Produce unified `ChannelSchematic`** for surface generators

**Interface:**

```csharp
public interface IInferenceArbiter
{
    (IReadOnlyList<ResolvedResource> locals, IReadOnlyDictionary<string, object?> influences)
        Arbitrate(
            int channelIndex,
            Span segment,
            IReadOnlyList<ResolvedResource> resolvedLocalCandidates
        );
}
```

**Current Implementation:**

```csharp
// StubInferenceArbiter.cs (production placeholder)
public class StubInferenceArbiter : IInferenceArbiter
{
    public (IReadOnlyList<ResolvedResource> locals, IReadOnlyDictionary<string, object?> influences)
        Arbitrate(int channelIndex, Span segment, IReadOnlyList<ResolvedResource> resolvedLocalCandidates)
    {
        // STUB: Return all candidates unmodified, no derived influences
        return (resolvedLocalCandidates, ImmutableDictionary<string, object?>.Empty);
    }
}
```

**Status**: The inference engine is **not yet implemented**. All conflict resolution currently happens via **precedence values only** (lower number = higher priority).

---

### 3.2 Where Symbols Could Enter

The inference arbiter is the **natural insertion point** for symbol-based reasoning:

**Scenario 1: Constraint Validation**
```csharp
// Symbol-tagged constraint published to blackboard
var voiceRangeConstraint = new Constraint(
    Name: "VoiceRange",
    Time: new Span(0, 9600),
    Payload: new {
        SymbolTag = ZySymbol.Symbol.UpperContrapuntalLine,
        MinPitch = 60,  // Middle C
        MaxPitch = 84   // C6
    },
    Provenance: Provenance.Generated("FoundationLayer")
);
blackboard.PublishConstraint(voiceRangeConstraint);

// Arbiter reads symbol tag to select appropriate voice-leading rules
public (IReadOnlyList<ResolvedResource>, IReadOnlyDictionary<string, object?>) Arbitrate(...)
{
    var constraints = _blackboard.QueryConstraints(segment);
    foreach (var c in constraints)
    {
        if (c.Payload is { SymbolTag: ZySymbol.Symbol tag })
        {
            // Apply tag-specific inference logic
            switch (tag)
            {
                case ZySymbol.Symbol.UpperContrapuntalLine:
                    influences["RegisterBias"] = 0.7; // Favor higher register
                    influences["LeapPenalty"] = 2.0;  // Discourage large leaps
                    break;
                case ZySymbol.Symbol.BassLine:
                    influences["RegisterBias"] = 0.3; // Favor lower register
                    influences["StepwiseMotion"] = true;
                    break;
            }
        }
    }
    return (locals, influences);
}
```

**Scenario 2: Resource Metadata Tagging**
```csharp
// Resource with symbol metadata
var motifResource = new Resource(
    Type: "Motif",
    Time: new Span(600, 2200),
    Payload: new {
        Notes = new[] { 60, 62, 64 },
        SymbolRole = ZySymbol.Symbol.Melody,  // Tag indicating usage context
        CharacterTag = ZySymbol.Symbol.Vivace // Tag indicating expressive character
    },
    Provenance: Provenance.Generated("MotifLibrary")
);
```

**Scenario 3: Constraint Payload as Symbol Values**
```csharp
// Constraint using symbol value type semantics
var harmonicConstraint = new Constraint(
    Name: "TonicContext",
    Time: new Span(0, 4800),
    Payload: new {
        ModeSymbol = ZySymbol.Symbol.Dorian,
        TonicNote = 62,  // D
        ValueType = SymValType.NoteList,
        Scale = new[] { 62, 64, 65, 67, 69, 71, 72, 74 } // D Dorian
    },
    Provenance: Provenance.UserEdit("FoundationChannel", "User123")
);
```

---

## 4. Current Usage Patterns

### 4.1 Where Symbols ARE Used

1. **CompositionDefinitionDialog** (`Views\CompositionDefinitionDialog.xaml.cs`)
   - UI for selecting symbols and assigning values
   - Loads all symbols from `ZySymbol.Symbol` enum
   - Loads value types from `SymValType` enum
   - Prompts user for typed values (integer, string, note, chord, etc.)
   - Builds `"SymbolName: Value"` display strings
   - **NOT integrated with blackboard or generators**

2. **Legacy Channel Metadata** (partially dormant)
   - Some channel types map to symbol values (e.g., `DiatonicStaffGroup = 1000`)
   - Used for display purposes, not generation logic

3. **Example Test Code** (`HybridManualCheck.cs`)
   - Does NOT use symbols at all
   - Uses modern resource system with anonymous object payloads

---

### 4.2 Where Symbols ARE NOT Used

1. **Generators** (`Services\Generators\*`)
   - `DeepStructureGenerator`: Uses blackboard resources, no symbols
   - `SimpleMelodyGenerator`: No symbol references
   - All generators use `GenerationContext.Parameters` (string keys ? object values)

2. **Resource System** (`Models\Resources\*`)
   - `ResourceRef`: No symbol field
   - `ResourceRegistry`: Payloads are opaque objects
   - `PrecedenceSelectionService`: No symbol-aware logic
   - `SpanResolutionService`: No symbol translation

3. **Blackboard** (`Models\Abstraction.cs`)
   - `InMemoryBlackboard`: Indexes by string `Type`, not symbols
   - `IResource`: Payload is `object`, no symbol metadata
   - `Constraint`: Payload is `object?`, no symbol metadata

4. **Surface Layer** (`Models\SurfaceSpanDescriptor.cs`)
   - `LocalParams`: `KeyValuePair<string, object?>[]` — no symbol types

---

## 5. Integration Pathways: Four Approaches

### 5.1 Approach A: Symbols as Resource Type Enumerations (Conservative)

**Concept**: Use symbols as **standardized string constants** for resource types.

```csharp
// Extension method to convert symbols to resource type strings
public static class SymbolResourceExtensions
{
    public static string ToResourceType(this ZySymbol.Symbol symbol)
    {
        return symbol switch
        {
            ZySymbol.Symbol.Melody => "Motif",
            ZySymbol.Symbol.Harmony => "Progression",
            ZySymbol.Symbol.Accompaniment => "Texture",
            ZySymbol.Symbol.Dorian => "ModeContext",
            _ => symbol.ToString() // Fallback to enum name
        };
    }
}

// Usage in generator
var modeSymbol = ZySymbol.Symbol.Dorian;
var resource = new Resource(
    Type: modeSymbol.ToResourceType(), // "ModeContext"
    Time: span,
    Payload: new { Mode = "Dorian", Tonic = 62 },
    Provenance: Provenance.Generated(Id)
);
blackboard.PublishResource(resource);
```

**Pros:**
- Minimal disruption to existing blackboard architecture
- Provides standardized vocabulary for resource types
- Easy to implement

**Cons:**
- Doesn't leverage symbol value types (`SymValType`)
- Symbols remain disconnected from payload structure
- Limited to type naming only

---

### 5.2 Approach B: Symbols as Metadata Tags (Additive)

**Concept**: Add symbol tags to resources/constraints as **optional metadata**.

```csharp
// Enhanced Resource with symbol tagging
public interface ISymbolTaggedResource : IResource
{
    IReadOnlyList<ZySymbol.Symbol> SymbolTags { get; }
}

public sealed record SymbolTaggedResource(
    string Type,
    Span Time,
    Provenance Provenance,
    object Payload,
    IReadOnlyList<ZySymbol.Symbol> SymbolTags
) : ISymbolTaggedResource;

// Usage
var motif = new SymbolTaggedResource(
    Type: "Motif",
    Time: new Span(0, 2400),
    Payload: new { Notes = new[] { 60, 62, 64 } },
    Provenance: Provenance.Generated("MotifLibrary"),
    SymbolTags: new[] {
        ZySymbol.Symbol.Melody,
        ZySymbol.Symbol.Vivace,
        ZySymbol.Symbol.UpperContrapuntalLine
    }
);
```

**Arbiter can then filter/reason by tags:**

```csharp
public (IReadOnlyList<ResolvedResource>, IReadOnlyDictionary<string, object?>) Arbitrate(...)
{
    var taggedResources = resolvedLocalCandidates
        .Where(r => r.Resource is ISymbolTaggedResource tagged &&
                    tagged.SymbolTags.Contains(ZySymbol.Symbol.Melody))
        .ToList();
    
    // Apply melody-specific inference rules
    influences["FavorStepwiseMotion"] = true;
    influences["DissonancePenalty"] = 1.5;
    
    return (taggedResources, influences);
}
```

**Pros:**
- Backward compatible (old resources still work)
- Symbols add semantic richness without changing payload structure
- Arbiter gains query-by-tag capabilities

**Cons:**
- Doesn't solve payload type validation problem
- Tags are metadata only (not constraints)

---

### 5.3 Approach C: Symbol Value Types as Payload Schemas (Structural)

**Concept**: Use `SymValType` to define **expected payload structures** with runtime validation.

```csharp
// Payload validator based on symbol value type
public static class SymbolPayloadValidator
{
    public static bool ValidatePayload(SymValType expectedType, object payload)
    {
        return expectedType switch
        {
            SymValType.Integer => payload is int or long,
            SymValType.FloatingPoint => payload is float or double,
            SymValType.String => payload is string,
            SymValType.NoteList => payload is IEnumerable<int> notes &&
                                   notes.All(n => n >= 0 && n <= 127),
            SymValType.Chord => payload is IEnumerable<int> pitches &&
                                pitches.Count() >= 2 &&
                                pitches.All(p => p >= 0 && p <= 127),
            SymValType.ChordList => payload is IEnumerable<IEnumerable<int>>,
            _ => true // Permissive for unknown types
        };
    }
}

// Typed resource wrapper
public sealed record TypedSymbolResource(
    ZySymbol.Symbol Symbol,
    SymValType ValueType,
    Span Time,
    object Payload,
    Provenance Provenance
) : IResource
{
    public TypedSymbolResource
    {
        // Validate payload matches declared value type
        if (!SymbolPayloadValidator.ValidatePayload(ValueType, Payload))
            throw new ArgumentException($"Payload does not match {ValueType}");
    }
    
    public string Type => Symbol.ToString(); // Use symbol name as type
}

// Usage
var scaleResource = new TypedSymbolResource(
    Symbol: ZySymbol.Symbol.Dorian,
    ValueType: SymValType.NoteList,
    Time: new Span(0, 4800),
    Payload: new[] { 62, 64, 65, 67, 69, 71, 72, 74 }, // D Dorian scale
    Provenance: Provenance.Generated("FoundationLayer")
);
blackboard.PublishResource(scaleResource);

// Query with type checking
var scales = blackboard.QueryResources("Dorian", span)
    .OfType<TypedSymbolResource>()
    .Where(r => r.ValueType == SymValType.NoteList)
    .Select(r => (int[])r.Payload);
```

**Pros:**
- Brings type safety to payloads
- Symbols become first-class resource identifiers
- Arbiter can validate data integrity

**Cons:**
- Requires parallel class hierarchy (`TypedSymbolResource` vs. `Resource`)
- Doesn't integrate with existing `ResourceRef` system
- Closed enum limits extensibility (hard to add new symbols)

---

### 5.4 Approach D: Symbols as Constraint Language (Declarative)

**Concept**: Use symbols to define **constraint payloads** that the arbiter interprets.

```csharp
// Symbol-based constraint DSL
public sealed record SymbolConstraintPayload
{
    public ZySymbol.Symbol PrimarySymbol { get; init; }
    public SymValType ExpectedValueType { get; init; }
    public object? Value { get; init; }
    public Dictionary<string, object?>? Attributes { get; init; }
}

// Example: Mode constraint
var modeConstraint = new Constraint(
    Name: "ModeContext",
    Time: new Span(0, 9600),
    Payload: new SymbolConstraintPayload
    {
        PrimarySymbol = ZySymbol.Symbol.Dorian,
        ExpectedValueType = SymValType.NoteList,
        Value = new[] { 62, 64, 65, 67, 69, 71, 72, 74 },
        Attributes = new Dictionary<string, object?>
        {
            { "Tonic", 62 },
            { "FinalNote", 62 }
        }
    },
    Provenance: Provenance.Generated("FoundationLayer")
);
blackboard.PublishConstraint(modeConstraint);

// Arbiter interprets symbol constraints
public (IReadOnlyList<ResolvedResource>, IReadOnlyDictionary<string, object?>) Arbitrate(...)
{
    var constraints = _blackboard.QueryConstraints(segment)
        .Where(c => c.Payload is SymbolConstraintPayload)
        .Cast<Constraint<SymbolConstraintPayload>>();
    
    foreach (var c in constraints)
    {
        var symbolPayload = c.Payload;
        switch (symbolPayload.PrimarySymbol)
        {
            case ZySymbol.Symbol.Dorian:
                // Apply Dorian-specific voice-leading rules
                influences["AvoidAugmentedSecond"] = true;
                influences["Scale"] = symbolPayload.Value;
                influences["Tonic"] = symbolPayload.Attributes?["Tonic"];
                break;
            
            case ZySymbol.Symbol.Vivace:
                // Apply Vivace tempo/character influence
                influences["PreferredTempoBPM"] = 168;
                influences["ArticulationStyle"] = "Staccato";
                break;
        }
    }
    
    return (locals, influences);
}
```

**Pros:**
- Symbols become a **declarative constraint language**
- Arbiter can reason symbolically without hardcoding every case
- Constraints are auditable (blackboard query shows what's active)
- Compatible with existing architecture (constraints already exist)

**Cons:**
- Requires robust arbiter implementation (currently stub)
- Symbol enum remains closed (extensibility issue)
- Constraint semantics need documentation

---

## 6. Recommended Integration Strategy

### 6.1 Phased Approach

**Phase 1: Metadata Tagging (Approach B) — Low Risk, Immediate Value**

1. Add `ISymbolTaggedResource` interface
2. Update `ResourceRegistry` to preserve symbol tags during versioning
3. Modify `CompositionDefinitionDialog` to emit symbol-tagged resources instead of UI-only display
4. Document symbol tag semantics in `MANDATORY_READING_FOR_LLM.md`

**Phase 2: Constraint Payload Schemas (Approach D) — Medium Risk, High Value**

1. Define `SymbolConstraintPayload` record
2. Update Foundation layer to publish mode/key constraints using symbols
3. Implement initial arbiter logic for common symbols (mode, tempo character, voice roles)
4. Add blackboard inspector visualization for symbol-tagged constraints

**Phase 3: Payload Validation (Approach C) — Higher Risk, Refactoring Required**

1. Define `TypedSymbolResource` wrapper
2. Add runtime validation for critical resource types (motifs, progressions)
3. Provide migration path for existing resources ? typed resources
4. Update generators to check value types before casting payloads

**Phase 4: Symbol Enum Extensibility (Future Work)**

1. Investigate replacing closed `Symbol` enum with:
   - Open registry (like `ResourceKind` but with value type metadata)
   - Plugin-based symbol definition
   - Runtime symbol creation from user attributes
2. Preserve backward compatibility with existing enum values

---

### 6.2 Immediate Action Items

1. **Document Symbol Semantics**
   - Add section to `MANDATORY_READING_FOR_LLM.md` explaining symbol system
   - Create symbol-to-resource-type mapping table
   - Document which symbols are UI-only vs. generation-relevant

2. **Bridge CompositionDefinitionDialog to Blackboard**
   - Currently, attribute creation dialog outputs UI strings
   - Modify to publish `Constraint` or `Resource` objects to blackboard
   - Enable user-defined attributes to flow into generators

3. **Expand StubInferenceArbiter**
   - Add basic symbol-aware logic for:
     - Mode symbols ? scale constraints
     - Tempo character symbols ? BPM ranges
     - Voice role symbols ? register biases
   - Use dictionary-based lookup to avoid hardcoding

4. **Add Symbol Tag Support to SurfaceSpanDescriptor**
   - Extend `LocalParams` to include optional `SymbolTags` field
   - Update `PrecedenceSelectionService` to filter by tags
   - Enable UI to assign symbol tags to regions

---

## 7. Architectural Risks and Mitigations

### 7.1 Risk: Closed Enum Limits Musical Playground Philosophy

**Problem**: `ZySymbol.Symbol` is a closed enum, contradicting the "musical playground" principle (no hardcoded theory).

**Mitigation**:
- Use symbols as **semantic hints**, not **prescriptive rules**
- Generators should remain theory-agnostic; symbols only inform **arbiter** logic
- Allow user-defined symbols via runtime registry (future)

---

### 7.2 Risk: Payload Type Ambiguity

**Problem**: `IResource.Payload` is `object`, requiring unsafe casts.

**Mitigation**:
- Define common payload types as records (e.g., `ProgressionPayload`, `MotifPayload`)
- Use pattern matching instead of `as` casts
- Document expected payload shapes in resource type definitions

---

### 7.3 Risk: Symbol Semantics Drift Over Time

**Problem**: Symbols like `Vivace` might mean different things to different generators.

**Mitigation**:
- Centralize symbol interpretation in `IInferenceArbiter` implementation
- Document symbol semantics in versioned specification files
- Add provenance tracking to constraints so users can audit where symbols came from

---

### 7.4 Risk: Performance Overhead from Symbol Queries

**Problem**: Symbol-based filtering could slow blackboard queries.

**Mitigation**:
- Index symbol tags in `InMemoryBlackboard` (hash set lookups)
- Cache arbiter results for repeated segment queries
- Profile before optimizing

---

## 8. Example Integration: Mode Symbol ? Arbiter Influences

### Full Workflow

1. **Foundation Layer publishes mode constraint**:
```csharp
var modeConstraint = new Constraint(
    Name: "ModeContext",
    Time: new Span(0, 9600),
    Payload: new {
        Symbol = ZySymbol.Symbol.Dorian,
        Tonic = 62,
        Scale = new[] { 62, 64, 65, 67, 69, 71, 72, 74 }
    },
    Provenance: Provenance.Generated("FoundationChannel")
);
blackboard.PublishConstraint(modeConstraint);
```

2. **Structural layer queries constraints**:
```csharp
var constraints = blackboard.QueryConstraints(span);
var modeCtx = constraints
    .FirstOrDefault(c => c.Name == "ModeContext" && c.Payload is { Symbol: var s });
```

3. **Arbiter derives influences from mode symbol**:
```csharp
public (IReadOnlyList<ResolvedResource>, IReadOnlyDictionary<string, object?>) Arbitrate(
    int channelIndex, Span segment, IReadOnlyList<ResolvedResource> localCandidates)
{
    var influences = new Dictionary<string, object?>();
    var constraints = _blackboard.QueryConstraints(segment);
    
    foreach (var c in constraints.Where(c => c.Name == "ModeContext"))
    {
        if (c.Payload is ExpandoObject eo && eo.TryGetValue("Symbol", out var symbolValue))
        {
            if (symbolValue is ZySymbol.Symbol symbol)
            {
                switch (symbol)
                {
                    case ZySymbol.Symbol.Dorian:
                        influences["AvoidLeadingTone"] = true;
                        influences["EmphasizeSubtonic"] = true; // Natural 7th
                        influences["Scale"] = c.Payload.Scale;
                        break;
                    case ZySymbol.Symbol.Phrygian:
                        influences["EmphasizeFlatSecond"] = true;
                        influences["Scale"] = c.Payload.Scale;
                        break;
                    // ... other modes
                }
            }
        }
    }
    
    return (localCandidates, influences);
}
```

4. **Surface generator consumes influences**:
```csharp
// In SimpleMelodyGenerator
var scale = context.Influences.GetValueOrDefault("Scale") as int[];
var avoidLeadingTone = context.Influences.GetValueOrDefault("AvoidLeadingTone") as bool? ?? false;

if (avoidLeadingTone && scale != null)
{
    // Avoid 7th scale degree in melodic motion
    var forbiddenPitch = scale[6]; // 7th degree (0-indexed)
    pitchCandidates = pitchCandidates.Where(p => p != forbiddenPitch).ToList();
}
```

---

## 9. Conclusion

### Current State

- **ZySymbol**: Legacy symbolic type system, mostly UI-bound, not integrated with generators
- **Blackboard**: Modern knowledge substrate, type-agnostic, no symbol awareness
- **IInferenceArbiter**: Stub implementation, no production logic leveraging symbols

### Gaps

1. No mapping between `SymValType` and `IResource.Payload` structures
2. Symbols are not published to blackboard (except via manual constraint creation)
3. Arbiter has no symbol interpretation logic
4. CompositionDefinitionDialog outputs UI strings, not blackboard resources

### Opportunity

Symbols can serve as:
- **Metadata tags** on resources for query/filtering
- **Constraint payload schemas** for declarative music theory
- **Semantic hints** for arbiter-driven inference
- **Bridge between user intent and generator behavior**

### Recommended Path

1. **Start with Approach B** (symbol tagging) — low risk, immediate value
2. **Expand to Approach D** (constraint payloads) — enables arbiter logic
3. **Consider Approach C** (payload validation) — longer-term type safety
4. **Document everything** — symbols are powerful and dangerous (per original comments)

### Final Note

The symbol system represents **accumulated musical domain knowledge** (300+ concepts). Rather than discarding it, we should **bridge it to the modern blackboard architecture** in a way that:
- Preserves theory-agnostic flexibility
- Enables user-defined symbolic attributes
- Provides semantic richness for inference
- Maintains backward compatibility

This examination provides the foundation for that integration.

---

**End of Document**

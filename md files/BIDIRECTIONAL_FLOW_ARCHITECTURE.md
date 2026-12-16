# Bidirectional Flow Architecture: Surface ? Deep Structure Analysis

**Document Version:** 1.0  
**Date:** 2025-12-09  
**Status:** Future Extension (Not Yet Implemented)  
**Purpose:** Ensure architecture supports reverse flow without refactoring

---

## Executive Summary

Zylafaun's architecture supports **bidirectional flow** between surface events and deep structure abstractions:

- **Forward Flow (Current)**: Abstract intent ? Concrete surface events (fully implemented)
- **Reverse Flow (Future)**: Surface events ? Extracted abstractions ? Reuse elsewhere (extension point reserved)

This document explains how reverse flow will integrate seamlessly into the existing architecture **without breaking changes**.

---

## Architectural Principle: Extensibility by Design

### Current Flow (Implemented)

```
Foundation Layer (Abstract Musical Intent)
    ? publishes resources to blackboard
Structural Layers (Harmonic/Rhythmic/Motivic Patterns)
    ? publishes resources to blackboard
Integration Layer (Unified Context Resolution)
    ? produces ChannelSchematic
Surface Generators (Note/Rest Creation)
    ?
Surface Events (ZyNote, ZyRest)
```

**Direction**: Top-down, goal-driven generation

---

### Future Flow (Extension Point)

```
Surface Events (User-Created Notes)
    ? analyzed by pattern extractor
Blackboard (Publishes Observations)
    ? queried by structural abstractions
Deep Structure Nodes (Auto-Created from Patterns)
    ? registered as reusable resources
Surface Generators (Reuse Abstraction Elsewhere)
    ?
New Surface Events (Pattern Applied in Different Context)
```

**Direction**: Bottom-up, pattern-driven reuse

---

## Why Current Architecture Supports This

### 1. **Blackboard is Type-Agnostic**

The blackboard accepts **arbitrary resource types** via string-based `Type` parameter:

```csharp
public interface IBlackboard
{
    void PublishResource(IResource resource);
    IEnumerable<IResource> QueryResources(string type, Span within, string? treeId = null);
}

public interface IResource
{
    string Type { get; }      // Free-form string (e.g., "Motif", "ExtractedPattern")
    object Payload { get; }   // Opaque object
    Span Time { get; }
    Provenance Provenance { get; }
}
```

**Future Extension**:
```csharp
// No blackboard changes needed - just publish new resource types
blackboard.PublishResource(new Resource(
    Type: "ExtractedPattern",  // New type
    Time: new Span(0, 4800),
    Payload: new {
        IntervalSequence = new[] { 2, 2, -1 },
        RhythmicProfile = new[] { 0.25, 0.5, 0.25 },
        SourceSpan = new Span(0, 4800)
    },
    Provenance: Provenance.Generated("PatternExtractor")
));
```

? **Zero changes to blackboard interface or implementation**

---

### 2. **Resource Registry Versions Opaque Payloads**

Current usage:
```csharp
// Pre-defined motif resource
registry.Register(ResourceKind.Motif, "M1", 1, 
    new { Name = "Motif M1 v1", Notes = new[] { 60, 62, 64 } });
```

Future usage (identical mechanism):
```csharp
// User-extracted motif resource
registry.Register(ResourceKind.Motif, "ExtractedMotif_m5-8", 1,
    new {
        Name = "User pattern (m5-8)",
        IntervalSequence = new[] { 2, 2, -1 },
        RhythmicProfile = new[] { 0.25, 0.5, 0.25 },
        SourceSpan = new Span(4800, 9600),
        ExtractedAt = DateTimeOffset.UtcNow
    });
```

? **Zero changes to resource registry**

---

### 3. **Deep Structure Nodes are Extensible**

`DeepStructureNode` uses properties, not rigid schemas:

```csharp
public class DeepStructureNode
{
    public string Role { get; set; }        // Can be "ExtractedMotif"
    public long Offset { get; set; }
    public long Length { get; set; }
    public int DepthFromRoot { get; set; }
    public int DistanceToSurface { get; set; }
    // ... other properties
}
```

**Future Addition (non-breaking)**:
```csharp
public class DeepStructureNode
{
    // Existing properties unchanged...
    
    // NEW: Optional pattern data (null for non-extracted nodes)
    public object? ExtractedPattern { get; set; }
}
```

Old code continues working (ignores new property). New code uses it.

? **Backward-compatible property addition**

---

### 4. **Surface Span Descriptors Already Reference Resources**

Current:
```csharp
var motifRef = new ResourceRef("M1", ResourceKind.Motif, version: 1, 
    followLatest: false, label: "Motif:M1@v1");
var desc = new SurfaceSpanDescriptor("motif-M1-v1-001", channelIndex, 
    new Span(600, 2200), new[] { motifRef }, localParams, precedence);
```

Future (same mechanism):
```csharp
var extractedRef = new ResourceRef("ExtractedMotif_m5-8", ResourceKind.Motif, 
    version: 1, followLatest: false, label: "Extracted (m5-8)");
var desc = new SurfaceSpanDescriptor("apply-extracted", channelIndex,
    new Span(9600, 14400), new[] { extractedRef }, localParams, precedence);
```

? **No changes to surface span system**

---

### 5. **Goal System Supports Arbitrary Actions**

Current:
```csharp
public sealed record Goal(
    string TargetAbstractionId,
    string Action,  // "ConstructSection", "IntegrateFixedPoints"
    Span Time,
    GoalPriority Priority,
    ImmutableDictionary<string, object?> Args,
    // ...
);
```

Future:
```csharp
// Add new goal actions without changing Goal record
blackboard.EnqueueGoal(new Goal(
    TargetAbstractionId: "PatternExtractorService",
    Action: "ExtractMelodicPattern",  // New action type
    Time: userSelectionSpan,
    Priority: GoalPriority.High,
    Args: ImmutableDictionary<string, object?>.Empty.Add("MinConfidence", 0.8)
));
```

? **String-based actions are inherently extensible**

---

## Use Cases: Why Reverse Flow Matters

### Use Case 1: User Sketches, System Learns

**Scenario**: User plays a melodic phrase in measures 1-4 via MIDI or piano roll.

```
User Input ? Surface Events (ZyNote instances)
    ?
Pattern Extractor analyzes intervallic structure, rhythm, contour
    ?
Creates DeepStructureNode with ExtractedPattern payload
    ?
Registers as reusable Motif resource
    ?
User applies motif to measures 9-12 with transposition
    ?
Generator realizes pattern in new key/register
```

**Power**: System captures **structural relationships** (intervals, not absolute pitches), enabling musical transformations (transposition, inversion, augmentation) rather than literal copy-paste.

---

### Use Case 2: Find Similar Patterns Across Composition

**Scenario**: User highlights measures 5-8 and asks: "Where else does this appear?"

```
Selected Surface Events
    ?
Extract abstraction (melodic contour, harmonic progression, rhythmic profile)
    ?
Search deep structure tree for similar abstractions
    ?
Return matches:
    - Measure 17-20: Exact transposition (up a 5th)
    - Measure 33-36: Rhythmic augmentation
    - Measure 49-52: Inverted contour
```

**Power**: Finds **structural similarities** even when surface details differ (different keys, tempos, registers).

---

### Use Case 3: Generate Variations from User Material

**Scenario**: User enters a 4-bar phrase, wants 8 related variations.

```
Original Phrase (measures 1-4)
    ?
Extract deep structure abstraction
    ?
Apply transformations at abstract level:
    - Retrograde (reverse time)
    - Inversion (flip intervals)
    - Rhythmic diminution (halve note values)
    - Mode shift (Dorian ? Phrygian)
    ?
Surface generator realizes each variation
```

**Power**: Transformations operate on **abstract properties**, producing musically coherent variations rather than random modifications.

---

## Implementation Roadmap (Future)

### Phase 1: Add Stub Interfaces (Done)

**Goal**: Reserve extension points without implementing functionality.

**Deliverables**:
- `Models\Analysis\IPatternExtractor.cs` (stub interface)
- `Models\Analysis\StubPatternExtractor.cs` (no-op implementation)
- Comment in `IBlackboard` documenting future `PublishObservation` method

**Impact**: Zero (stubs return null)

---

### Phase 2: Implement Basic Pattern Extraction (Future)

**Goal**: Extract simple melodic patterns from surface events.

**Deliverables**:
- `MelodicPatternExtractor` (analyzes interval sequences, rhythmic profiles)
- Add `ExtractedPattern` property to `DeepStructureNode`
- UI trigger: Context menu "Extract Pattern" on piano roll selection

**Integration**:
```csharp
// User selects notes in piano roll
var selectedNotes = GetSelectedNotes();
var span = GetSelectionSpan();

// Extract pattern
var extractor = new MelodicPatternExtractor();
var pattern = extractor.ExtractAbstraction(selectedNotes, span);

if (pattern != null)
{
    // Add to composition deep structure
    composition.RootSheaf.AddChild(pattern);
    
    // Register as reusable resource
    resourceRegistry.Register(ResourceKind.Motif, 
        $"Extracted_{Guid.NewGuid()}", 1, pattern.ExtractedPattern);
}
```

**Impact**: Additive (no changes to existing generators or blackboard)

---

### Phase 3: Pattern Search and Reuse (Future)

**Goal**: Find similar patterns and apply them elsewhere.

**Deliverables**:
- `PatternSimilarityService` (compares abstractions)
- UI: "Find Similar" command
- UI: "Apply Pattern Here" command

**Integration**:
```csharp
// Find similar patterns
var searchPattern = GetSelectedPattern();
var matches = composition.RootSheaf.FindSimilarAbstractions(
    searchPattern,
    similarityThreshold: 0.85,
    allowTransposition: true
);

// Apply pattern to new location
var targetSpan = GetTargetSpan();
var transposedPattern = searchPattern.Transform(
    operation: AbstractionTransform.Transpose,
    semitones: 7 // Up a 5th
);
var generatedNotes = surfaceGenerator.Realize(transposedPattern, targetSpan);
composition.AddNotes(generatedNotes);
```

**Impact**: Additive (uses existing resource/generator infrastructure)

---

### Phase 4: Advanced Transformations (Future)

**Goal**: Symbolic transformations of extracted patterns.

**Deliverables**:
- `AbstractionTransform` enum (Retrograde, Invert, Augment, Diminish, ModeShift)
- `PatternTransformationService`
- UI: Pattern transformation dialog

**Integration**:
```csharp
// Apply retrograde transformation
var retrograde = pattern.Transform(AbstractionTransform.Retrograde);

// Apply inversion around axis pitch
var inversion = pattern.Transform(
    AbstractionTransform.Invert, 
    axis: 64 // Invert around E4
);

// Apply mode shift
var phrygian = pattern.Transform(
    AbstractionTransform.ModeShift,
    fromMode: Symbol.Dorian,
    toMode: Symbol.Phrygian
);
```

**Impact**: Additive (transformations produce new resources)

---

## Architectural Guarantees

### What Will NOT Break

? **Existing generators**: Continue generating from abstract ? concrete  
? **Blackboard implementation**: No interface changes needed  
? **Resource registry**: Already handles arbitrary payloads  
? **Surface span system**: Already references resources generically  
? **Deep structure tree**: Property additions are non-breaking  
? **Goal scheduler**: String-based actions support new goal types  

### What WILL Be Added

?? **New services**: Pattern extractors, similarity search, transformations  
?? **New resource types**: `"ExtractedPattern"`, `"UserObservation"`  
?? **New goal actions**: `"ExtractPattern"`, `"FindSimilar"`, `"Transform"`  
?? **New UI commands**: Context menus, pattern dialogs  
?? **Optional node property**: `DeepStructureNode.ExtractedPattern`  

### Migration Path

**Phase 0 (Current)**: Stub interfaces document extension points  
**Phase 1**: Add pattern extraction (users can extract patterns)  
**Phase 2**: Add pattern search (users can find similar patterns)  
**Phase 3**: Add transformations (users can vary patterns)  
**Phase 4**: Integrate with symbol system (patterns publish symbolic constraints)  

**At each phase**: Existing code continues working unchanged.

---

## Technical Design: Pattern Payload Structure

### Proposed Data Model (Future)

```csharp
/// <summary>
/// Structural pattern data extracted from surface events.
/// Stores abstract relationships (intervals, rhythmic ratios) rather than
/// absolute values (pitches, chronon durations).
/// </summary>
public sealed record PatternPayload
{
    // === Melodic Properties ===
    
    /// <summary>Interval sequence in semitones (e.g., [2, 2, -1, -2]).</summary>
    public int[]? IntervalSequence { get; init; }
    
    /// <summary>Melodic contour shape (e.g., "Ascending", "Arch", "Wave").</summary>
    public string? ContourShape { get; init; }
    
    /// <summary>Total melodic range in semitones.</summary>
    public int? AmbitusInSemitones { get; init; }
    
    // === Harmonic Properties ===
    
    /// <summary>Chord progression (e.g., ["Imaj7", "IVmaj7", "V7"]).</summary>
    public string[]? ChordProgression { get; init; }
    
    /// <summary>Beats per chord (e.g., [4, 4, 2, 2]).</summary>
    public int[]? HarmonicRhythm { get; init; }
    
    // === Rhythmic Properties ===
    
    /// <summary>Normalized durations as fractions (e.g., [0.25, 0.25, 0.5]).</summary>
    public double[]? RhythmicProfile { get; init; }
    
    /// <summary>Whether pattern contains syncopation.</summary>
    public bool HasSyncopation { get; init; }
    
    /// <summary>Metrical stress pattern (e.g., [strong, weak, medium, weak]).</summary>
    public string[]? MetricalStress { get; init; }
    
    // === Textural Properties ===
    
    /// <summary>Number of simultaneous voices.</summary>
    public int VoiceCount { get; init; }
    
    /// <summary>Textural density ("Sparse", "Moderate", "Dense").</summary>
    public string? TextureDensity { get; init; }
    
    // === Provenance ===
    
    /// <summary>Original chronon span where pattern was extracted.</summary>
    public Span SourceSpan { get; init; }
    
    /// <summary>Timestamp of extraction.</summary>
    public DateTimeOffset ExtractedAt { get; init; }
    
    /// <summary>Confidence score (0.0-1.0) of pattern extraction.</summary>
    public double Confidence { get; init; }
}
```

**Key Design Decisions**:
- **Relative, not absolute**: Intervals instead of pitches, ratios instead of chronons
- **Transposable**: Can apply in any key
- **Tempo-independent**: Rhythmic proportions preserved across tempo changes
- **Provenance-tracked**: Always know where pattern came from

---

### Integration with Existing Systems

#### 1. Storage in DeepStructureNode

```csharp
public class DeepStructureNode
{
    // Existing properties...
    public string Role { get; set; }
    public long Offset { get; set; }
    public long Length { get; set; }
    
    // NEW (future): Pattern data
    /// <summary>
    /// Extracted pattern data (null for manually-created or generated nodes).
    /// Populated when pattern extractor analyzes surface events.
    /// </summary>
    public PatternPayload? ExtractedPattern { get; set; }
}
```

**Backward compatibility**: Existing nodes have `ExtractedPattern = null` (default).

---

#### 2. Registration in ResourceRegistry

```csharp
// Extract pattern from user material
var pattern = extractor.ExtractAbstraction(userNotes, span);

// Register as versioned resource
resourceRegistry.Register(
    ResourceKind.Motif,
    id: $"Extracted_{Guid.NewGuid().ToString("N")[..8]}",
    version: 1,
    payload: new {
        Name = "User motif (m5-8)",
        Pattern = pattern.ExtractedPattern,
        OriginalKey = "C",
        OriginalSpan = span
    }
);
```

**Retrieval** (identical to existing resources):
```csharp
var resolved = spanResolutionService.Resolve(
    new ResourceRef("Extracted_3a7f2b1c", ResourceKind.Motif, version: 1)
);

var patternData = resolved.Payload.Pattern as PatternPayload;
```

---

#### 3. Consumption by Generators

```csharp
public class MotifRealizationGenerator : ICompositionGenerator
{
    public async Task<GenerationResult> GenerateAsync(
        Composition composition,
        GenerationContext context,
        IProgress<GenerationProgress>? progress,
        CancellationToken ct)
    {
        // Query for extracted pattern resources
        var patterns = context.Resources
            .Where(r => r.Kind == ResourceKind.Motif && r.Payload.Pattern != null)
            .ToList();
        
        foreach (var patternResource in patterns)
        {
            var pattern = patternResource.Payload.Pattern as PatternPayload;
            var transpose = context.Parameters.GetValueOrDefault("transpose", 0) as int? ?? 0;
            
            // Realize pattern in target span
            var notes = RealizePattern(pattern, context.Span, transpose);
            
            // Add to composition
            foreach (var note in notes)
                composition.AddNote(context.ChannelIndex, note);
        }
        
        return GenerationResult.Success();
    }
    
    private IEnumerable<ZyNote> RealizePattern(
        PatternPayload pattern, 
        Span targetSpan, 
        int transposeSemitones)
    {
        // Convert relative intervals to absolute pitches
        var basePitch = 60 + transposeSemitones; // C4 + transpose
        var pitches = new List<int> { basePitch };
        
        foreach (var interval in pattern.IntervalSequence ?? Array.Empty<int>())
        {
            basePitch += interval;
            pitches.Add(basePitch);
        }
        
        // Convert rhythmic ratios to chronon durations
        var spanLength = targetSpan.End - targetSpan.Start;
        var chronons = pattern.RhythmicProfile?
            .Select(ratio => (long)(spanLength * ratio))
            .ToArray() ?? Array.Empty<long>();
        
        // Create notes
        var notes = new List<ZyNote>();
        long position = targetSpan.Start;
        
        for (int i = 0; i < Math.Min(pitches.Count, chronons.Length); i++)
        {
            notes.Add(new ZyNote
            {
                Pitch = pitches[i],
                Duration = chronons[i],
                StartTime = position,
                Velocity = 100,
                Channel = 0
            });
            position += chronons[i];
        }
        
        return notes;
    }
}
```

**Key Points**:
- Generator reads `PatternPayload` from resource
- Converts relative data (intervals, ratios) to absolute (pitches, chronons)
- Respects `transpose` local parameter
- Uses existing `Composition.AddNote` infrastructure

---

## Coexistence: Generated vs. User-Created Material

### Hybrid Workflow Example

```
1. Foundation layer generates harmonic progression (top-down)
    ?
2. User enters melodic phrase in measures 1-4 (surface input)
    ?
3. System extracts melodic pattern (bottom-up)
    ?
4. User applies extracted pattern to measures 9-12 with variation (reuse)
    ?
5. Generator creates counterpoint against user material (top-down)
    ?
6. System extracts contrapuntal relationship (bottom-up)
    ?
7. User applies contrapuntal pattern elsewhere (reuse)
```

**Result**: Generated and user-created material **inform each other**. The system becomes a **collaborative composition partner** that learns from and extends user ideas.

---

## Non-Goals (Out of Scope)

? **Automatic pattern detection**: Pattern extraction requires user initiation (select notes ? "Extract Pattern")  
? **AI/ML pattern recognition**: Uses deterministic heuristics (interval analysis, rhythm ratios), not neural networks  
? **Real-time pattern extraction**: Extraction is user-triggered, not continuous background process  
? **Pattern versioning conflicts**: Extracted patterns are immutable once registered (new extraction = new resource ID)  
? **Cross-composition pattern libraries**: Patterns are composition-local (future: export/import as separate feature)  

---

## Testing Strategy (Future)

### Unit Tests

```csharp
[TestClass]
public class PatternExtractionTests
{
    [TestMethod]
    public void ExtractMelodicPattern_SimpleAscendingScale_ReturnsCorrectIntervals()
    {
        // Arrange
        var notes = new[] {
            new ZyNote { Pitch = 60, Duration = 480000000000, StartTime = 0 },
            new ZyNote { Pitch = 62, Duration = 480000000000, StartTime = 480000000000 },
            new ZyNote { Pitch = 64, Duration = 480000000000, StartTime = 960000000000 }
        };
        var extractor = new MelodicPatternExtractor();
        
        // Act
        var pattern = extractor.ExtractAbstraction(notes, new Span(0, 1440000000000));
        
        // Assert
        Assert.IsNotNull(pattern);
        Assert.AreEqual(new[] { 2, 2 }, pattern.ExtractedPattern.IntervalSequence);
    }
}
```

### Integration Tests

```csharp
[TestMethod]
public void RoundTrip_ExtractAndRealize_ProducesEquivalentStructure()
{
    // Arrange: User creates surface material
    var composition = new Composition(/* ... */);
    var userNotes = CreateTestPhrase();
    composition.AddNotes(userNotes);
    
    // Act 1: Extract pattern
    var extractor = new MelodicPatternExtractor();
    var extractedPattern = extractor.ExtractAbstraction(userNotes, new Span(0, 4800));
    
    // Act 2: Register as resource
    var registry = new ResourceRegistry();
    registry.Register(ResourceKind.Motif, "TestPattern", 1, extractedPattern.ExtractedPattern);
    
    // Act 3: Realize pattern in new location with transposition
    var generator = new MotifRealizationGenerator();
    var realizedNotes = generator.RealizePattern(
        extractedPattern.ExtractedPattern, 
        new Span(9600, 14400), 
        transposeSemitones: 7
    );
    
    // Assert: Structural relationships preserved (intervals match, transposed)
    var originalIntervals = GetIntervals(userNotes);
    var realizedIntervals = GetIntervals(realizedNotes);
    Assert.AreEqual(originalIntervals, realizedIntervals);
}
```

---

## Documentation Requirements

When implementing pattern extraction, update:

1. **MANDATORY_READING_FOR_LLM.md**: Add "Pattern Extraction" section explaining reverse flow
2. **User Manual**: Add "Working with Patterns" chapter
3. **API Documentation**: Document `IPatternExtractor`, `PatternPayload`, transformation methods
4. **Architecture Diagrams**: Show bidirectional flow alongside current unidirectional flow

---

## Open Questions (To Be Resolved During Implementation)

1. **Confidence Thresholds**: What minimum confidence score should trigger user approval dialog?
2. **Pattern Granularity**: Should extraction work on single notes, motifs, phrases, or all levels?
3. **Multi-Voice Patterns**: How to extract contrapuntal relationships (e.g., fugue subject + countersubject)?
4. **Harmonic Analysis**: Should pattern extraction include chord analysis, or only melodic/rhythmic?
5. **UI Placement**: Where should "Extract Pattern" command appear (context menu, toolbar, keyboard shortcut)?
6. **Conflict Resolution**: If extracted pattern overlaps existing deep structure node, merge or replace?

---

## Related Documentation

- **`md files\SYMBOLS_BLACKBOARD_INFERENCE_EXAMINATION.md`**: Symbol system integration with blackboard/inference
- **`MANDATORY_READING_FOR_LLM.md`**: Core architectural principles (chronons, spans, musical playground philosophy)
- **`md files\LINKED_LISTS.md`**: Event storage and semantic linking
- **`md files\STABLE_MEASURE_IDS_WITH_INDEX_HANDLES.md`**: Measure identity and chronon span management

---

## Summary: Design Commitments

### Guaranteed Now

? Architecture supports reverse flow without refactoring  
? Stub interfaces reserve extension points  
? Existing systems (blackboard, registry, nodes) ready for pattern data  
? No breaking changes required  

### Guaranteed Later (When Implemented)

? Pattern extraction via `IPatternExtractor` service  
? Pattern storage in `DeepStructureNode.ExtractedPattern`  
? Pattern registration in `ResourceRegistry`  
? Pattern reuse via `SurfaceSpanDescriptor` + `ResourceRef`  
? Pattern transformations (transpose, invert, retrograde)  

### Not Guaranteed (Requires Design)

?? Automatic pattern detection (user-initiated only)  
?? Cross-composition pattern libraries (future feature)  
?? Real-time pattern extraction (triggered by user action)  

---

**End of Document**

*This architecture ensures Zylafaun can evolve from a generative tool into a collaborative composition partner that learns from and extends user musical ideas—without tearing apart the foundation.*

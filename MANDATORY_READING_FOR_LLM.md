# ?? MANDATORY READING FOR LLM ASSISTANTS ??

**Operational instructions (must follow in this order):**
1. If the app under development is running, issue: `taskkill /F /IM Zylafaun.exe`.
2. When you change code, you must run a build before terminating any session.
3. If a build fails three (3) times in a row, halt and report the problems to the user.
4. After reaching a successful termination point, launch the app on Monitor 1.

**?? PLANNING REQUIREMENT: Do not generate code until your plan for generating the code has been made and presented to the user for approval. Once you get a direct indication that you should generate code, then and only then should you go ahead and do it. ??**

**?? QUESTION MARK RULE: If a user prompt ends with a question mark, DO NOT generate code. Provide a conceptual answer, explanation, or discussion only. ??**

```
?????????????????????????????????????????????????????????????????????????????
?                                                                           ?
?  ??  STOP! YOU MUST READ THIS ENTIRE DOCUMENT BEFORE ANY CODE CHANGES ??  ?
?                                                                           ?
?  After reading, you MUST acknowledge by stating:                         ?
?  "I have read and understood MANDATORY_READING_FOR_LLM.md v1.3"          ?
?                                                                           ?
?  This document contains CRITICAL architectural decisions and             ?
?  interconnected systems in Zylafaun.                                 ?
?                                                                           ?
?  Violating these principles WILL cause cascading errors across           ?
?  the codebase and waste significant developer time.                      ?
?                                                                           ?
?????????????????????????????????????????????????????????????????????????????
```

**ACKNOWLEDGMENT REQUIRED:**
Before making ANY code changes, you must:
1. Read this ENTIRE document (no skipping sections)
2. Post this exact statement: **"I have read and understood MANDATORY_READING_FOR_LLM.md v1.3"**
3. Only then proceed with code modifications

---

## ?? Core Architectural Principles

### 1. **Composition Mode vs Performance Mode - CRITICAL**

**Composition Mode** (what we're building now):
- Time is measured in **CHRONONS** (metric grid positions)
- 1 whole note = 1,961,990,553,600 chronons
- Formula: `1 � 2 � 4 � 8 � 16 � 32 � 64 � 128 � 3 � 5 � 7 � 11 � 13 � 17 � 19 � 23`
- This allows exact division for all standard rhythms and complex tuplets
- **NO FLOATING POINT** - all arithmetic is exact integer math
- Tempo-independent - metric positions don't change with tempo
- **Capacity:** ~9,402 whole notes (~37,608 measures in 4/4 time) - sufficient for this system

**Performance Mode** (future, not yet implemented):
- MIDI ticks (PPQ = pulses per quarter note, typically 480)
- Real-time seconds (derived from chronons + tempo map)
- **Only used for playback/export** - NOT for composition

**RULE:** 
- If you see "ticks" in composition code ? it's **LEGACY** or **MIDI export only**
- If you see chronon positions ? this is **AUTHORITATIVE** composition data
- Properties like `StartTime`, `Duration`, `AbsoluteStartTime` in `ChannelEvent` are **CHRONONS**
- Method `GetDurationInTicks(int ppq)` in `MetricLength` is **MIDI CONVERSION ONLY**

### 2. **Span and Metric Positions - CRITICAL NAMING**

```csharp
// Models\Abstraction.cs
public readonly record struct Span(long Start, long End)
```

**CRITICAL:**
- `Span.Start` and `Span.End` are **CHRONON POSITIONS** in the score
- They represent **metric regions** (boundaries), NOT time durations
- They are **score-relative**, meaning:
  - Measures can be inserted/deleted
  - Chronon positions shift accordingly
  - BUT relative metric position is preserved
- **NOT arbitrary timebase** - they're on the exact metric grid

**Used everywhere:**
- `DeepStructureNode.Offset/Length` - chronons
- `SurfaceSpanDescriptor.Time` - chronon span
- `Measure.StartTime/Duration/EndTime` - chronons
- `ChannelEvent.StartTime/Duration/AbsoluteStartTime` - chronons

**NAMING CONVENTION - MANDATORY:**

When a method parameter accepts a `Span`, it MUST be named **`length`**, NOT `time`, `window`, `range`, or any other term that implies duration or temporal measurement.

```csharp
// ? CORRECT - parameter named 'length'
public ImmutableArray<SurfaceSpanDescriptor> Query(int channelIndex, Span length)

// ? WRONG - misleading parameter names
public ImmutableArray<SurfaceSpanDescriptor> Query(int channelIndex, Span time)     // NO!
public ImmutableArray<SurfaceSpanDescriptor> Query(int channelIndex, Span window)   // NO!
public ImmutableArray<SurfaceSpanDescriptor> Query(int channelIndex, Span range)    // NO!
```

**Why this matters:**
- `Span` represents **positional boundaries** (where something starts and ends)
- `length` correctly conveys "a region/extent in metric space"
- `time`/`window` incorrectly imply temporal duration or time units
- This semantic precision prevents confusion with actual duration calculations

---

## ??? Deep Structure Architecture

### Hierarchical Layers (Foundation ? Surface)

```
Foundation (Level 0, singular)
    ? One root node at depth 0
    ? Global tempo, key, mode, tonal center
    ?
Structural (Level 1-N, variable depth)
    ? Sectioning, phrasing, harmonic progression
    ? Variable depth - different paths can have different numbers of levels
    ? NOT a uniform tree - it's a DAG (Directed Acyclic Graph)
    ?
schematic (Penultimate, singular)
    ? Resolves conflicts from multiple structural paths
    ? Produces unified ChannelSchematic
    ? ALL paths converge here before surface
    ?
Surface (Ultimate, singular)
    ? Generates ZyNote/ZyRest events
    ? What user sees/hears in piano roll
```

**Key Concepts:**

1. **Not all paths have the same depth**
   - Simple material: Foundation ? Structural (1 level) ? Schematic ? Surface
   - Complex material: Foundation ? Structural (3+ levels) ? Schematic ? Surface
   - Foundation, Schematic, and Surface are **always present and singular**

2. **Lateral Branching (`BranchIndex`)**
   - `BranchIndex = 0` ? Main branch (synchronous with parent segmentation)
   - `BranchIndex > 0` ? Lateral branch (polymetric, asynchronous segmentation)

3. **Role Property**
   - Examples: "Foundation", "Structural", "Phrase", "Motif", "Schematic", "Surface"
   - This is **ANNOTATION ONLY** - not a structural constraint
   - Don't rely on `Role` for program logic - use actual hierarchy relationships

---

## ?? Resource System & Schematic Layer

### Resource Flow (Bottom-Up Construction)

```
1. Abstractions publish Resources to Blackboard
2. SurfaceSpanDescriptor references Resources via ResourceRef
3. PrecedenceSelectionService picks winning descriptors
4. SpanResolutionService resolves ResourceRef ? actual payload
5. IInferenceArbiter arbitrates conflicts
6. ChannelSchematic built with unified context
7. Surface generators consume ChannelSchematic
```

### Key Classes:

**ResourceRef** (`Models\Resources\ResourceRef.cs`):
- Lightweight reference to a resource
- Contains: `Id`, `Kind`, `Version`, `FollowLatest`, `Label`
- Does NOT contain actual data (data lives in `ResourceRegistry`)

**SurfaceSpanDescriptor** (`Models\SurfaceSpanDescriptor.cs`):
- User/system-placed region marker
- Properties:
  - `Time` - chronon span
  - `ChannelIndex` - which channel
  - `ResourceRefs` - what rules apply here
  - `Precedence` - conflict resolution priority
  - `LocalParams` - generator-specific config

**ResourceKind** (enum):
- `Foundation` - key, mode, tonal center
- `Structural` - harmonic progression, section type
- `Progression` - chord sequence
- `Cadence` - cadential formula
- `Role` - voice leading role
- `Motif` - melodic pattern
- `Texture` - density, register constraints

**Precedence Values** (`Models\PrecedencePolicy.cs`):
- Lower number = higher priority
- `FoundationPrecedence = 0` (highest)
- `StructuralPrecedence = 100`
- `LocalPrecedence = 200`
- `DefaultLocalPrecedence = 300` (lowest)

---

## ?? Musical Playground Philosophy

**DO NOT HARDCODE musical theories or paradigms**

Examples of what **NOT** to do:
```csharp
// ? WRONG - hardcoded harmonic progression
var chords = new[] { "I", "IV", "V", "I" };

// ? WRONG - assuming specific phrase structure
if (level == 2) { /* this must be phrase level */ }

// ? WRONG - enforcing specific voice leading
if (interval > 12) { /* reject leap */ }
```

Examples of what **TO** do:
```csharp
// ? CORRECT - read from resource
var progression = resource.Payload as HarmonicProgression;

// ? CORRECT - use actual hierarchy relationships
if (node.DepthFromRoot == targetDepth) { /* ... */ }

// ? CORRECT - let user configure constraints
var maxLeap = localParams.GetValueOrDefault("MaxLeap", 12);
```

**Why:**
- Users want to experiment with GTTM, Schenkerian, jazz theory, serial techniques, etc.
- Different generators implement different theories
- Surface spans select which theory applies to which region
- Schematic layer reconciles overlapping theories

---

## ?? Generator Architecture

### ICompositionGenerator Interface

```csharp
public interface ICompositionGenerator
{
    string GeneratorName { get; }
    
    Task<GenerationResult> GenerateAsync(
        Composition composition,
        GenerationContext context,
        IProgress<GenerationProgress>? progress,
        CancellationToken cancellationToken);
}
```

**CRITICAL RULES:**

1. **Generators write to data structures ONLY**
   - Never trigger UI updates directly
   - `GenerationCoordinator` handles view updates
   - Update frequency is user-configurable

2. **Use chronons, not ticks**
   ```csharp
   // ? CORRECT
   note.Duration = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
   note.MetricLength = MetricLength.Quarter;
   
   // ? WRONG (unless explicitly converting for MIDI export)
   note.Duration = composition.TicksPerQuarterNote;
   ```

3. **Parameters via GenerationContext.Parameters**
   - `Dictionary<string, object>` - flexible, serializable
   - Enables preset save/load
   - No hardcoded configuration

4. **Respect IsUserAuthored flag**
   ```csharp
   if (node.IsUserAuthored)
   {
       // Skip regeneration - user manually edited this
   }
   ```

---

## ??? Data Model Key Relationships

### Composition Hierarchy

```
Composition (root)
  ?? RootSheaf (deep structure tree root, Foundation level)
  ?   ?? Child Sheaves (structural layers, variable depth)
  ?       ?? ... (recursive, DAG structure)
  ?           ?? Surface nodes
  ?
  ?? Measures[] (sequential, metric division)
  ?   ?? ChannelBars[] (one per channel)
  ?       ?? Events[] (ZyNote, ZyRest, ZyArtifact)
  ?
  ?? ChannelMetadata{} (channel info, hierarchy level)
  ?? SurfaceSpanStore (region markers, resource references)
  ?? ResourceRegistry (authoritative resource data)
  ?? FunctionCurves{} (tempo, dynamics, per-channel curves)
```

### Event Source Tracking

```csharp
public enum EventSourceKind
{
    Generated,  // Algorithmically created
    User,       // Directly user-created
    Artifact    // Imported/loaded from file
}
```

**User-created events (`User`) have special handling:**
- Not auto-deleted by regeneration
- Highlighted differently in UI
- `IsUserAuthored` flag prevents modification

---

## ?? Common Pitfalls to Avoid

### 1. **Confusing Ticks with Chronons**
```csharp
// ? WRONG
measure.Duration = composition.TicksPerQuarterNote * 4;

// ? CORRECT
measure.Duration = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
```

### 2. **Assuming Uniform Tree Depth**
```csharp
// ? WRONG
if (node.DepthFromRoot == 2)
{
    // Assume this is phrase level
}

// ? CORRECT
if (node.Role == "Phrase" || node.DistanceToSurface == targetDistance)
{
    // Use explicit role or relative distance
}
```

### 3. **Hardcoding Musical Knowledge**
```csharp
// ? WRONG
var scale = new[] { 0, 2, 4, 5, 7, 9, 11 }; // C major

// ? CORRECT
var foundation = blackboard.QueryResources("TonicContext", span).First();
var scale = foundation.Payload.Scale; // Read from resource
```

### 4. **Direct UI Updates from Generators**
```csharp
// ? WRONG
voiceBar.AddEvent(note);
viewModel.LoadComposition(); // NO!

// ? CORRECT
voiceBar.AddEvent(note);

// GenerationCoordinator handles view updates
```

### 5. **Treating Span as Duration**
```csharp
// ? WRONG
long duration = span.End - span.Start; // This is chronons, not duration!

// ? CORRECT
long chrononLength = span.End - span.Start; // Metric position range
var duration = DurationModel.FromChronon(chrononLength); // Proper duration object
```

### 6. **Floating point for musical time, or float where double belongs** (ruling D391)
```csharp
// WRONG — thirds are inexact in binary floating point; bar sums drift, equality fails
double tripletEighth = quarter / 3.0;

// CORRECT — chronons are exact integers; a whole note divides by every tuplet through 12
ulong tripletEighth = ChrononTime.CHRONONS_PER_QUARTER_NOTE / 3;

// WRONG — float outside the audio sample path; every meeting with double converts
float weight = (float)Math.Clamp(score, 0.0, 1.0);

// CORRECT — double is the floating-point type everywhere but the sample buffers
double weight = Math.Clamp(score, 0.0, 1.0);
```
Seconds are computed per onset from the exact chronon position through the tempo map,
never accumulated note by note. A chronon count never passes through a `double`.
Existing `float` outside the audio path is converted opportunistically; the ledger is the
`PendingConversion` list in `Tests/Zylafaun.Tests/FloatUsageLedgerTests.cs` (D391 first amendment).

---

## ?? Documentation Standards

### Required Comments for New Code

**Time-related properties:**
```csharp
/// <summary>
/// Duration in chronons (metric length, composition mode).
/// For MIDI export, convert via ChrononTime.ChrononToMidiTicks().
/// </summary>
public long Duration { get; set; }
```

**Generator methods:**
```csharp
/// <summary>
/// Generates harmonic structure using [SPECIFIC THEORY NAME].
/// Reads tonic context from Foundation, publishes chord progression to Schematic.
/// Parameters: [list expected LocalParams keys]
/// </summary>
```

**Resource payloads:**
```csharp
/// <summary>
/// Payload type: HarmonicProgression
/// Expected structure: { Chords: ChordSymbol[], Rhythm: ... }
/// </summary>
```

---

## ?? Code Style & Encoding Standards

### Unicode Characters - ALLOWED AND ENCOURAGED

**This codebase uses UTF-8 encoding and ALLOWS Unicode characters in:**
- String literals (musical symbols, progression names, user-facing text)
- Comments (musical notation, examples)
- Resource payloads (chord symbols, theory notation)
- Debug/test code (clearer examples with proper symbols)

```csharp
// ? CORRECT - Unicode is allowed and encouraged for clarity
registry.Register(ResourceKind.Progression, "P1", 1, 
    new { Name = "I�V�I", Key = "C" });  // Em dash (�) is fine

var chordSymbol = "Cmaj7";  // Unicode superscripts welcome if needed
var notation = "? = 120";   // Musical symbols encouraged in comments

// ? CORRECT - Unicode in comments for musical clarity
// Progression: I ? IV ? V ? I (authentic cadence)
// Rhythm: ????? (quarter-quarter-eighth-eighth-quarter)
```

**Why Unicode is preferred:**
- **Musical accuracy**: Proper symbols (�, ?, ?, ?, ?, ?) vs ASCII approximations
- **Readability**: "I�V�I" is clearer than "I-V-I" (em dash vs hyphen)
- **International support**: UTF-8 handles all musical notation systems
- **.NET 10 / C# 14**: Full Unicode support in strings and identifiers

**When NOT to use Unicode:**
- **Never in identifiers** (class names, method names, variables) - use ASCII only
- **Never in file paths** - stick to ASCII for cross-platform compatibility
- **API boundaries** - consider ASCII fallbacks for external systems

```csharp
// ? WRONG - Unicode in identifiers
public class M�thodeDeux { }  // NO! Use ASCII: MethodTwo

// ? CORRECT - Unicode in string content only
public class MethodTwo
{
    public string Name => "M�thode Deux";  // OK - content, not identifier
}
```

---

## ?? Before Making Changes - Checklist

- [ ] Read this document completely
- [ ] Understand composition mode vs performance mode
- [ ] Know that Span/positions are chronons, not ticks
- [ ] Understand the DAG structure (variable depth, not uniform tree)
- [ ] Know the resource flow (bottom-up construction)
- [ ] Checked for hardcoded musical assumptions
- [ ] Verified generators don't trigger UI updates
- [ ] Confirmed chronon usage (not ticks) for composition-mode code
- [ ] Reviewed precedence and conflict resolution if touching Schematic layer

---

## ?? Quick Reference

### When to Use What:

| Concept | Use For | Don't Use For |
|---------|---------|---------------|
| **Chronons** | All composition positions/durations | MIDI export, playback |
| **Ticks** | MIDI export ONLY | Composition logic |
| **Span** | Score regions (start/end positions) | Duration calculation |
| **ResourceRef** | Referencing resources | Storing actual data |
| **Precedence** | Conflict resolution priority | Temporal ordering |
| **Role** | Display/annotation | Program logic decisions |
| **DepthFromRoot** | Visualization, actual hierarchy | Musical semantics |
| **DistanceToSurface** | Visualization, relative position | Absolute hierarchy level |

### Critical Files to Understand:

1. **Models\Abstraction.cs** - Span definition, resource system
2. **Views\ChrononTime.cs** - Chronon constants and conversions
3. **Models\ChannelEvent.cs** - Base class for all events (chronon-based)
4. **Models\Composition.cs** - Root model, owns everything
5. **Models\Resources\PrecedenceSelectionService.cs** - Conflict resolution
6. **Models\SurfaceSpanDescriptor.cs** - Region markers
7. **Services\ICompositionGenerator.cs** - Generator contract

---

## ?? Related Documentation

- `AA notes ect.txt` - User's original design notes
- `WIP_NOTES.md` - Current work in progress
- `md files\DEEP_STRUCTURE_VIEW_IMPLEMENTATION.md` - Deep structure visualization
- `md files\STABLE_MEASURE_IDS_WITH_INDEX_HANDLES.md` - Measure identity system
- `THIRD_PARTY_NOTICES.txt` - License compliance

---

## ?? When in Doubt

**ASK THE USER** before:
- Changing time representations (chronons ? ticks)
- Adding new musical theory assumptions
- Modifying deep structure hierarchy rules
- Changing resource flow or precedence logic
- Adding UI updates to generators
- Assuming uniform tree depth or fixed roles

**The user has spent significant time cleaning up contamination from earlier misunderstandings. Don't repeat those mistakes.**

---

## ?? Interconnected Subsystems - Read Before Touching

### If Modifying **Events/Notes/Rests**:
**Must Understand:** Linked list architecture, measure identity, event sourcing  
**Critical Files:** `md files\LINKED_LISTS.md`, `Models\Collections\ZyListNode.cs`, `Models\Collections\NodeFactory.cs`

**Key Concepts:**
- **ZyListNode** - Intrusive linked lists with semantic metadata
- **NodeFactory** - Manages node pool, slot assignment, generation counters
- **SemanticsStore** - Maps semantic IDs to node chains across measures
- **DualImmutableCollection** - Hybrid mutable/immutable for WPF binding

**Critical Rules:**
- Events use **slot-based pool allocation** - never manual `new ZyNote()`
- `NodeFactory.CreateFromNote(note, slot, generation)` assigns pool slots
- **Never manually manipulate `Next`/`Prev` pointers** - breaks pool integrity
- Semantic IDs link related events across measure boundaries

**Common Mistake:**
```csharp
// ? WRONG - manual linking breaks pool
note1.Next = note2;

// ? CORRECT - use semantic IDs
var nodeId = NodeFactory.CreateFromNote(note, slot, generation);
semanticsStore.Link(semanticId, nodeId);
```

---

### If Modifying **Measures/Composition Structure**:
**Must Understand:** Measure identity system, chronon recalculation, sheaf tree  
**Critical Files:** `md files\STABLE_MEASURE_IDS_WITH_INDEX_HANDLES.md`, `Models\Measure.cs`, `Models\Composition.cs`

**Key Concepts:**
- **Stable MeasureId (GUID)** - persists across insert/delete operations
- **Index-based lookups** - positional (1-based), changes with structure edits
- **Chronon offset recalculation** - when measures inserted/deleted
- **RootSheaf.Length** must equal `Composition.TotalDuration`

**Critical Rules:**
- Store references using **`MeasureId`** (stable), not index (changes)
- After insert/delete: call `RenumberMeasures()` and `RecalculateMeasureTimes()`
- Sheaf child boundaries must fit within parent chronon span
- Measure `StartTime`/`EndTime` are **chronons**, not indices

**Common Mistake:**
```csharp
// ? WRONG - caching index across structural changes
int cachedMeasureNum = 5;
composition.InsertMeasure(3); // Now measure 5 is measure 6!
var measure = composition.GetMeasure(cachedMeasureNum); // WRONG!

// ? CORRECT - use stable ID
string measureId = measure.MeasureId;
composition.InsertMeasure(3);
var sameMeasure = composition.Measures.First(m => m.MeasureId == measureId);
```

---

### If Modifying **Tempo/Dynamics/Function Curves**:
**Must Understand:** Metered domain, StartPositionEx, composition ownership  
**Critical Files:** `Models\Curves\Interfaces.cs`, `Models\TempoFunctionAbstraction.cs`, `Services\Curves\CurveSerializer.cs`

**Key Concepts:**
- **IPiecewiseMeteredCurve** - Metered domain (measure.beat.fraction), NOT chronons
- **Anchors use StartPositionEx** - (measureNum, beatNum, fraction), tempo-independent
- **Evaluation** at metric positions returns double values (e.g., BPM)
- **Owned by Composition** - stored in `Composition.FunctionCurves{}`

**Critical Rules:**
- Curves use **`StartPositionEx`**, not chronon positions or absolute time
- Tempo curves **override** composition-level `Tempo` property
- Evaluation uses **nearest-left anchor** (step function between anchors)
- Modifications must call `Composition.SetFunctionCurve()` to persist

**Common Mistake:**
```csharp
// ? WRONG - using chronons for curve anchors
var anchor = new MeteredAnchor(Position: chronons, Y: 120);

// ? CORRECT - use metered position
var anchor = new MeteredAnchor(
    Position: StartPositionEx.Create(measureNum: 5, beatNum: 3, num: 0, den: 1),
    Y: 120.0 // BPM value
);
```

---

### If Modifying **Channels/Channel Metadata**:
**Must Understand:** Channel hierarchy, metadata, channel sets, factory pattern  
**Critical Files:** `Models\ChannelMetadata.cs`, `Models\ChannelBarFactory.cs`, `Models\ChannelSet.cs`

**Key Concepts:**
- **ChannelMetadata** - tracks hierarchy level (0 = Foundation, max = Surface)
- **ChannelKind** - Surface vs DeepStructure (determined by hierarchy level)
- **ScoreOrder** - display order in UI (null for deep structure channels)
- **ChannelSets** - user-defined channel groupings for viewing/editing
- **ChannelBarFactory** - creates appropriate bar types per metadata

**Critical Rules:**
- Foundation channel (level 0) is **singular** - only one foundation exists
- Surface channels have **ScoreOrder** (determines staff arrangement in score)
- Deep structure channels have **no ScoreOrder** (not displayed in score view)
- Channels indexed 0-based internally, displayed 1-based in UI

**Common Mistake:**
```xaml
<!-- ? WRONG - assuming all channels have ScoreOrder -->
var sorted = channels.OrderBy(c => c.ScoreOrder); // NullReferenceException!

<!-- ? CORRECT - filter surface channels first -->
var surfaceChannels = channels
    .Where(c => c.IsSurface)
    .OrderBy(c => c.ScoreOrder ?? int.MaxValue);
```

---

### If Modifying **Generators**:
**Must Understand:** UI update decoupling, goal scheduling, event sourcing  
**Critical Files:** `Services\ICompositionGenerator.cs`, `Helpers\GoalScheduler.cs`, `Services\GenerationCoordinator.cs`

**Key Concepts:**
- **Generators write to data structures ONLY** - never trigger UI updates
- **GenerationCoordinator** controls view refresh frequency
- **Update frequencies** - OnCompletion, Every1Second, etc.
- **SuspendableObservableCollection** batches UI notifications
- **EventSourceKind** tracks origin (Generated vs User vs Artifact)

**Critical Rules:**
- **NEVER call `LoadComposition()` from generator** - coordinator handles it
- Report progress via `IProgress<GenerationProgress>`, not UI updates
- Preserve **User-authored events** (`EventSourceKind.User`) - don't delete them
- Use chronons for all composition-mode time values

**Common Mistake:**
```csharp
// ? WRONG - generator triggers UI
voiceBar.AddEvent(note);
await viewModel.LoadComposition(); // NO!

// ? CORRECT - only write data, report progress
voiceBar.AddEvent(note);
progress?.Report(new GenerationProgress { EventsGenerated = ++count });
// Coordinator handles view updates based on frequency
```

---

### If Modifying **Resources/Schematic Layer**:
**Must Understand:** Resource resolution pipeline, precedence, arbitration  
**Critical Files:** `Models\Resources\PrecedenceSelectionService.cs`, `Models\Resources\IInferenceArbiter.cs`, `Models\ChannelSchematic.cs`

**Key Concepts:**
- **ResourceRef** - Lightweight reference (ID + Kind + Version), NOT the data
- **ResourceRegistry** - Authoritative storage (ID ? payload)
- **SpanResolutionService** - Dereferences ResourceRef ? ResolvedResource
- **PrecedenceSelectionService** - Picks winners by precedence value
- **IInferenceArbiter** - Resolves complex conflicts, derives influences
- **ChannelSchematic** - Unified output for surface generators

**Critical Rules:**
- **ResourceRef is NOT the data** - it's a pointer to registry
- Resolution happens at **Schematic layer**, not during resource publication
- **Lower precedence value = higher priority** (0 beats 100)
- Arbitration occurs when multiple resources overlap with same precedence
- Bottom-up construction: children publish before parents

**Common Mistake:**
```csharp
// ? WRONG - treating ResourceRef as data
var data = resourceRef.Payload; // ResourceRef has NO Payload property!

// ? CORRECT - resolve through service
var resolved = resolutionService.Resolve(descriptor);
var data = resolved.Payload; // ResolvedResource has Payload
```

---

### If Modifying **Blackboard/Goal Scheduling**:
**Must Understand:** Blackboard pattern, goal queue, bottom-up construction  
**Critical Files:** `Models\Abstraction.cs`, `Helpers\GoalScheduler.cs`

**Key Concepts:**
- **IBlackboard** - Shared knowledge repository (resources, completion markers, constraints)
- **Goal** - Unit of work (target abstraction, action, span, priority, args)
- **GoalScheduler** - Priority queue execution with idempotency
- **Bottom-up construction** - children complete before parents can activate
- **Provenance** - tracks origin, lineage, timestamps

**Critical Rules:**
- Goals are **enqueued**, not executed immediately
- Abstractions **query blackboard** to check if dependencies are met (`CanActivate`)
- Resources are **published** to blackboard, not returned from `Construct()`
- Completion markers **guard against re-execution** of same goal
- Idempotency keys prevent duplicate goals in queue

**Common Mistake:**
```csharp
// ? WRONG - calling Construct() directly
abstraction.Construct(blackboard, span, ct);

// ? CORRECT - enqueue goal, let scheduler manage
blackboard.EnqueueGoal(new Goal(
    TargetAbstractionId: abstraction.Id,
    Action: "ConstructSection",
    Time: span,
    Priority: GoalPriority.High,
    Args: ImmutableDictionary<string, object?>.Empty
));
```

---

### If Modifying **Sheaf Tree (Deep Structure)**:
**Must Understand:** DAG structure, temporal containment, lateral branching  
**Critical Files:** `Models\DeepStructureNode.cs`, `Models\Composition.cs`

**Key Concepts:**
- **Sheaf** - Inherits DeepStructureNode, represents hierarchical segments
- **RootSheaf** - Composition itself is root (Foundation level)
- **Child/Parent relationships** - `AddChild()`, `RemoveChild()` with validation
- **Temporal containment** - child offset+length ? parent length
- **DistanceToSurface** - calculated bottom-up after tree construction
- **BranchIndex** - 0 = main branch, >0 = lateral (polymetric)

**Critical Rules:**
- **Never violate temporal containment** - child must fit in parent chronon bounds
- Root sheaf length must equal `Composition.TotalDuration`
- Sheaves are **both temporal AND hierarchical** (both constraints apply)
- `DepthFromRoot` calculated top-down, `DistanceToSurface` calculated bottom-up
- Lateral branches allow polymetric/asynchronous segmentation

**Common Mistake:**
```csharp
// ? WRONG - child extends beyond parent
parent.Length = 1000;
child.Offset = 500;
child.Length = 600; // INVALID! (500 + 600 > 1000)
parent.AddChild(child); // Will throw

// ? CORRECT - validate before adding
if (child.Offset + child.Length <= parent.Length)
    parent.AddChild(child);
else
    throw new InvalidOperationException("Child exceeds parent bounds");
```

---

### If Modifying **UI/View Updates**:
**Must Understand:** Suspendable collections, update decoupling  
**Critical Files:** `Models\Collections\DualImmutableCollection.cs`, `ViewModels\PianoRollViewModel.cs`, `Views\DeepStructureControl.xaml.cs`

**Key Concepts:**
- **SuspendableObservableCollection** - Batches change notifications for WPF
- **GenerationCoordinator** - Decouples generator writes from view updates
- **DeepStructureControl** - 3D navigator; renders the deep-structure tree and owns the camera (orbit/pan/dolly on `viewport.Camera`, `DispatcherTimer`-based `RunTween` animation)
- **LoadComposition()** - Expensive operation, call sparingly

**Critical Rules:**
- Use `Suspend()`/`Resume()` around bulk collection updates
- **Never call `LoadComposition()` from generators** - coordinator decides when
- 3D navigator updates via `RenderScene()` on `DeepStructureControl`
- Update frequency determines UI responsiveness vs performance

**Common Mistake:**
```xaml
<!-- ? WRONG - individual adds trigger WPF updates each time -->
<ComboBox x:Name="FormCombo" Width="215">
    <ComboBoxItem Content="Option 1"/>
</ComboBox>

<!-- ? CORRECT - suspend notifications during bulk add -->
using (VisibleNotes.Suspend())
{
    foreach (var note in 1000notes)
        VisibleNotes.Add(note);
} // Single UI update on resume
```

---

## ?? Cross-Reference Guide

**When you see this in the code ? Read this documentation:**

| Code Pattern | Must Read |
|--------------|-----------|
| `Span(long Start, long End)` | Chronons vs Ticks, Span = Score Regions |
| `NodeFactory.Create...()` | Linked Lists, Node Pool Architecture |
| `measure.MeasureId` | Stable Measure IDs, Index Handles |
| `StartPositionEx.Create(...)` | Function Curves, Metered Domain |
| `ResourceRef(...)` | Resource Resolution Pipeline |
| `blackboard.EnqueueGoal(...)` | Goal Scheduling, Bottom-Up Construction |
| `EventSourceKind.User` | Event Sourcing, Provenance |
| `sheaf.AddChild(...)` | Sheaf Tree, Temporal Containment |
| `ChannelMetadata.HierarchyLevel` | Channel Hierarchy, Foundation/Surface |
| `GetDurationInTicks(ppq)` | Chronons vs Ticks (this is MIDI export only!) |

---

## ?? Top 10 Mistakes LLMs Make (Avoid These!)

1. **Using ticks where chronons belong** - Composition mode uses chronons!
2. **Treating Span as duration** - It's score region boundaries, not length
3. **Naming Span parameters incorrectly** - Always use `length`, never `time`/`window`/`range`
4. **Assuming uniform tree depth** - Deep structure is a DAG with variable depth
5. **Hardcoding musical assumptions** - Musical playground = no hardcoded theory
6. **Triggering UI from generators** - Generators write data only, coordinator updates UI
7. **Manual linked list manipulation** - Use NodeFactory, never touch Next/Prev
8. **Caching measure indices** - Use MeasureId (stable), indices change
9. **Treating ResourceRef as data** - It's a pointer, resolve it first
10. **Calling Construct() directly** - Enqueue goals, let scheduler manage
11. **Avoiding Unicode in strings** - Unicode IS allowed in string literals and comments!

---

## ?? UI Styling Standards

### ComboBox/DropDown Styling - MANDATORY

**All ComboBoxes and dropdown controls MUST use the standardized dark theme style** as defined in `Views\CompositionDefinitionDialog.xaml`.

**Key Requirements:**
- **Background**: `#2D2D30` (dark gray)
- **Foreground**: `White`
- **Border**: `#FF3A3A3A` or `#E0E0E0`
- **Item hover**: `#414146` (lighter gray)
- **Item selected**: `#1DDDE0` (teal/cyan accent) with `#1A1A1A` foreground
- **Item padding**: `4,6,4,6` (horizontal 4px, vertical 6px)
- **MUST include full ControlTemplate** for proper contrast when closed

**Required Pattern (FULL TEMPLATE):**
```xaml
<Style TargetType="ComboBox">
    <Setter Property="Background" Value="#2D2D30"/>
    <Setter Property="Foreground" Value="White"/>
    <Setter Property="BorderBrush" Value="#FF3A3A3A"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="ItemContainerStyle">
        <Setter.Value>
            <Style TargetType="ComboBoxItem">
                <Setter Property="Padding" Value="4,6,4,6"/>
                <Setter Property="Foreground" Value="White"/>
                <Setter Property="Background" Value="#2D2D30"/>
                <Style.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter Property="Background" Value="#414146"/>
                    </Trigger>
                    <Trigger Property="IsSelected" Value="True">
                        <Setter Property="Background" Value="#1DDDE0"/>
                        <Setter Property="Foreground" Value="#1A1A1A"/>
                    </Trigger>
                </Style.Triggers>
            </Style>
        </Setter.Value>
    </Setter>
    <Setter Property="Template">
        <Setter.Value>
            <ControlTemplate TargetType="ComboBox">
                <Grid>
                    <Border Background="{TemplateBinding Background}" 
                            BorderBrush="{TemplateBinding BorderBrush}" 
                            BorderThickness="{TemplateBinding BorderThickness}">
                        <Grid>
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width="*"/>
                                <ColumnDefinition Width="24"/>
                            </Grid.ColumnDefinitions>
                            <ContentPresenter Grid.Column="0" Margin="6,2,6,2" VerticalAlignment="Center"
                                              Content="{TemplateBinding SelectionBoxItem}" 
                                              ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}"
                                              ContentTemplateSelector="{TemplateBinding ItemTemplateSelector}"/>
                            <ToggleButton x:Name="ToggleButton" Grid.Column="1"
                                          Focusable="False" 
                                          IsChecked="{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"
                                          ClickMode="Press"
                                          Background="#3A3A3D" BorderBrush="Transparent" BorderThickness="0">
                                <Path x:Name="Arrow" HorizontalAlignment="Center" VerticalAlignment="Center" 
                                      Data="M 0 0 L 4 4 L 8 0 Z" Fill="White"/>
                            </ToggleButton>
                        </Grid>
                    </Border>
                    <Popup x:Name="Popup" Placement="Bottom" IsOpen="{TemplateBinding IsDropDownOpen}" 
                           AllowsTransparency="True" Focusable="False" PopupAnimation="Fade">
                        <Border x:Name="DropDown" Background="#1E1E1E" BorderBrush="#FF3A3A3A" BorderThickness="1">
                            <ScrollViewer Margin="0" SnapsToDevicePixels="True">
                                <StackPanel IsItemsHost="True" KeyboardNavigation.DirectionalNavigation="Contained"/>
                            </ScrollViewer>
                        </Border>
                    </Popup>
                </Grid>
                <ControlTemplate.Triggers>
                    <Trigger Property="HasItems" Value="False">
                        <Setter TargetName="DropDown" Property="MinHeight" Value="20"/>
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                        <Setter Property="Opacity" Value="0.6"/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

**Common Mistake:**
```xaml
<!-- ? WRONG - missing ControlTemplate, low contrast when closed -->
<ComboBox x:Name="MyCombo" Background="#2D2D30" Foreground="White">
    <ComboBox.ItemContainerStyle>
        <Style TargetType="ComboBoxItem">
            <Setter Property="Padding" Value="4,6,4,6"/>
            <!-- ...only ItemContainerStyle without full Template -->
        </Style>
    </ComboBox.ItemContainerStyle>
</ComboBox>

<!-- ? CORRECT - includes full ControlTemplate for proper contrast -->
<Style TargetType="ComboBox">
    <!-- ...full template as shown above, defined in Window.Resources -->
</Style>
```

**Reference Implementation:** `Views\CompositionDefinitionDialog.xaml` (lines 56-127) and `Views\GregorianChantStudio.xaml`

---

## ?? Disclosure of Collateral Breakage

When a change removes, renames, or replaces a binding source, command, event,
DataContext owner, view-model, control, or any other publisher that other code
might depend on, the assistant **must**:

1. Search the workspace for every dependent UI element, subscriber, or call site
   *before* finalizing the change (e.g. grep the type name, every public
   property/command/event, and any `x:Name` it had).
2. Either rewire the dependents in the same change, or list every orphaned
   dependent explicitly in the chat reply with proposed options
   (rewire / leave broken / remove).
3. Burying the fact in a code comment (e.g. "kept here as a plain field with no
   UI binding") is **not** acceptable disclosure. Comments are not
   communication. WPF binding failures are silent at runtime, so an undisclosed
   binding orphan will look like a working build until a user notices.

This rule exists because removing the Test Generation status/audition bar
silently orphaned `ChantResourceStorageControl`'s RND seed TextBox and dice
button (their `{Binding Seed}` / `{Binding RandomizeSeedCommand}` had no
source), and the regression was only caught visually much later.

---

*Last Updated: 2025-12-09*
*Version: 1.3*
*Critical for all LLM assistants working on Zylafaun*


## ?? Future Extension Points (Non-Breaking)

The architecture includes **reserved extension points** for features not yet implemented:

1. **Bidirectional Flow** (`md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md`):
   - Pattern extraction from user-created surface events
   - Abstraction search and similarity matching
   - Pattern transformation and reuse
   - **Status**: Stub interfaces (`Models\Analysis\IPatternExtractor.cs`, `DeepStructureNode.ExtractedPattern`)
   - **Why it matters**: Reverse flow (surface ? deep) can be added without refactoring

2. **Symbol-Based Inference** (`md files\SYMBOLS_BLACKBOARD_INFERENCE_EXAMINATION.md`):
   - Symbol system integration with blackboard resources
   - Symbolic constraint payloads for IInferenceArbiter
   - Runtime symbol extension beyond closed enum
   - **Status**: Design documented, stub arbiter (`Models\Resources\StubInferenceArbiter.cs`)
   - **Why it matters**: Enables declarative musical reasoning without hardcoded theory

**These extensions use additive changes only** - existing code continues working unchanged.

See also:
- **`md files\SYMBOLS_BLACKBOARD_INFERENCE_EXAMINATION.md`** - Full analysis of symbol/blackboard/inference integration
- **`md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md`** - Complete bidirectional flow design specification

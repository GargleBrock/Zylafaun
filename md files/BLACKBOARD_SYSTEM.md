# Blackboard System Overview

**Version:** 1.0  
**Last Updated:** 2025-12-09  
**Audience:** LLMs working with Zylafaun symbolic reasoning architecture

---

## What is the Blackboard?

The **Blackboard** is a **shared knowledge repository** where abstractions (knowledge sources) communicate during hierarchical musical composition. It serves as the central coordination point for **symbolic reasoning** and **goal-driven construction**.

---

## Core Concepts

### 1. **Blackboard as Coordination Hub**
- **Resources**: Type-agnostic data published by abstractions (e.g., `RhythmPattern`, `PitchSet`, `TempoFunction`)
- **Constraints**: Immutable facts about the composition (e.g., `Meter`, `Tempo`, `Key`)
- **Completion Markers**: Track which abstractions have successfully completed construction for specific time spans
- **Goal Stack**: The goal stack stores/is the state of the system

**Goal-Sheaf Relationship:**
- There is an intimate connection between goals and sheaves
- A sheaf completion goal is a **primary goal**
- Other goals are **subgoals** of sheaf completion goals
- Every primary goal has a reference to the sheaf it is tasked with completing
- The **goal stack** is stored and serialized from the root composition object
- The composition is stored as a tree built from the root up, but generally with the surface channels as a constraint
- Every time a primary goal is initiated, its sheaf is added to the tree that is the composition
- This composition tree is displayed in the Deep Structure window

### 2. **Execution Model: Direct, Not Scheduled**
- **NO asynchronous scheduler** - execution is **synchronous and direct**
- When an abstraction calls `Construct()`, it executes **immediately** on the calling thread
- Goals represent **actual construction work**, not just audit records
- The "goal stack" is the state of the system during construction�an execution trace showing which abstractions are constructing

**Serializable Audit Trail:**
- Each stack change is recorded (Push, Pop, Defer, Fail) for replay/debugging
- This recording is **incidental** to the stack's operation�merely documentation of what occurred
- The audit trail allows reproduction of the construction sequence but is not part of the stack mechanism itself

### 3. **Bottom-Up Construction with Dependency Validation**
- **Children must complete before parents** can complete
- Each abstraction validates dependencies (e.g., "I need Meter and TempoFunction to proceed")
- If dependencies are missing ? `BuildResult.Defer()` ? recorded in goal stack
- If dependencies satisfied ? `BuildInternal()` ? publish resources ? mark completion

### 4. **Lifecycle Events for Auditing**
Abstractions fire events during construction:
- **Push**: Goal created (fired BEFORE execution begins)
- **Completed**: Construction succeeded, resources published
- **Deferred**: Missing dependencies, will retry later
- **Failed**: Construction failed permanently

These events drive the **BlackboardInspector** UI with replay functionality. The **blackboard populates the goal stack** as the state machine tracking construction progress.

---

## Key Interfaces

### `IBlackboard`
```csharp
void PublishResource(IResource resource);           // Add data to blackboard
IEnumerable<IResource> QueryResources(string type, Span within, string? treeId = null);

void MarkCompleted(string abstractionId, Span span, string? notation = null);
bool IsCompleted(string abstractionId, Span span);

void PublishConstraint(Constraint constraint);      // Add immutable facts
IEnumerable<Constraint> QueryConstraints(Span within);

void EnqueueGoal(Goal goal);                        // For auditing only
```

### `Abstraction` (Base Class)
```csharp
bool CanActivate(IBlackboard board, Span span);     // "Am I ready to work on this span?"
bool ValidateDependencies(IBlackboard board, Span span, out string? reason);
BuildResult Construct(IBlackboard board, Span span, CancellationToken ct);

// Template method pattern:
// 1. Fire "Push" event (goal visible in audit trail)
// 2. Call BuildInternal() (concrete class implements musical logic)
// 3. On success ? PublishResource + MarkCompleted + fire "Completed" event
// 4. On defer ? fire "Deferred" event
// 5. On failure ? fire "Failed" event
```

---

## Execution Flow Example

```
User creates composition (4 measures, 4/4 meter)
?
MainWindow publishes Meter constraint to blackboard
?
MainWindow calls CompositionRoot.Construct(board, span)
?
CompositionRoot validates dependencies:
  - Needs TempoFunction ? TempoFunctionAbstraction.Construct()
    - TempoFunc has no dependencies ? executes immediately
    - Publishes TempoFunction resource
    - Marks completed
    - Fires "Completed" event
?
CompositionRoot now has TempoFunction ? continues construction
  - Calls ExampleRhythmAbstraction.Construct()
    - ExampleRhythmAbstraction validates: needs Meter + TempoFunction
    - Both present ? executes BuildInternal()
    - Publishes RhythmPattern resource
    - Marks completed
    - Fires "Completed" event
?
All children complete ? CompositionRoot completes
?
BlackboardInspector shows audit trail:
  [timestamp] Push: TempoFunctionAbstraction
  [timestamp] Completed: TempoFunctionAbstraction
  [timestamp] Push: ExampleRhythmAbstraction
  [timestamp] Completed: ExampleRhythmAbstraction
```

---

## Common Misconceptions (for LLMs)

? **WRONG**: "Goals are queued and executed asynchronously by a scheduler"  
? **RIGHT**: Goals represent actual construction work; execution is synchronous and direct

? **WRONG**: "The goal stack is just an audit trail with no semantic meaning"  
? **RIGHT**: The goal stack is:
   - An execution trace showing which abstractions are constructing (during runtime)
   - A serializable record of reasoning steps (Push/Completed/Deferred/Failed) persisted with the composition
   - Intimately connected to sheaves: primary goals complete sheaves, other goals are subgoals

? **WRONG**: "Abstractions poll the blackboard for work"  
? **RIGHT**: Abstractions are explicitly called via `Construct()` and validate dependencies on-demand

? **WRONG**: "Resources are stored in the blackboard"  
? **RIGHT**: The blackboard indexes metadata; payloads are opaque and managed by concrete abstractions

? **WRONG**: "The goal stack lives only in memory during execution"  
? **RIGHT**: The goal stack is stored and serialized from the root composition object for persistence and replay

---

## Related Files

- **Implementation**: `Models\Abstraction.cs` (base class + InMemoryBlackboard)
- **UI**: `Views\BlackboardInspector.xaml.cs` (audit trail + replay)
- **Example**: `Models\CompositionRoot.cs`, `Models\TempoFunctionAbstraction.cs`, `ExampleRhythmAbstraction` (in `Models\Abstraction.cs`)

---

## Future Extensions

**Bidirectional Flow** (planned, not yet implemented):
- Current: Abstractions ? Surface (generation)
- Future: Surface ? Abstractions (pattern extraction/learning)
- Will add `PublishObservation()` and `QueryObservations()` to `IBlackboard`

See: `md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md`

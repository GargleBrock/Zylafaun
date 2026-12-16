# Symbol-Based Inference Implementation - Status and Next Steps

**Date**: 2025-12-09  
**Status**: Partial Implementation - Architecture Complete, Symbols Need Extension  

---

## ? What Was Accomplished

### 1. **Created Symbolic Inference Arbiter** (`Models\Resources\SymbolicInferenceArbiter.cs`)
   - Full implementation of `IInferenceArbiter` interface
   - Symbol-to-scale mapping logic (mode symbols ? MIDI pitch arrays)
   - Symbol-to-progression logic (mode + cadence ? Roman numeral progressions)
   - Influence derivation system (density, tempo, register)
   
### 2. **Extended Resource System**
   - Added `ResourceKind.Foundation` and `ResourceKind.Structural` to enum
   - Added `PrecedencePolicy.FoundationPrecedence` and `StructuralPrecedence` constants
   - Updated `PrecedenceSelectionService` with arbiter support
   - Added `SelectAndResolveWithInfluences()` method to expose derived influences

### 3. **Created Test Harness** (`Models\Debug\HybridManualCheck.cs`)
   - Demonstrates symbol-value set publication as resources
   - Shows arbiter integration with precedence selection
   - Validates influence derivation workflow

### 4. **Documentation**
   - Created `md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md` (future pattern extraction)
   - This status document

---

## ? What Needs Completion

### **Critical Blocker: Symbol Enum Extension Required**

The `ZySymbol.Symbol` enum (in `Models\ZySymbol.cs`) does **NOT** currently include the symbols needed for symbolic inference:

**Missing Symbols** (would need to be added):
- `Symbol.Mode` - to specify musical mode (currently only individual mode names exist: `Dorian`, `Major`, etc.)
- `Symbol.Tonic` - to specify root pitch
- `Symbol.Cadence` - to specify cadential type
- `Symbol.Phrase` - to mark phrase-level structures
- `Symbol.TextureDensity` - to specify texture density value
- `Symbol.HarmonicRhythm` - to specify harmonic rhythm pattern
- `Symbol.Register` - to specify register constraints
- `Symbol.PerfectAuthentic` - specific cadence type
- `Symbol.Plag alCadence` - specific cadence type
- `Symbol.Deceptive Cadence` - specific cadence type
- `Symbol.HalfCadence` - specific cadence type
- `Symbol.PhrygianCadence` - specific cadence type
- `Symbol.MelodicMinor` - melodic minor scale
- `Symbol.MajorPentatonic` - major pentatonic scale
- `Symbol.MinorPentatonic` - minor pentatonic scale

**Why This is Critical**:
The `ZySymbol.cs` file has **explicit warnings**:

```csharp
/// <summary>
/// Symbols are powerful and DANGEROUS.
/// Do not change Symbols in any way nor add to them without
/// fully understanding the restrictions placed on such changes.
///
/// Some groups are mapped by absolute value to other enums.
/// The values so assigned must never be changed in either enum.
/// </summary>
```

Adding symbols requires:
1. Understanding existing symbol range groupings
2. Ensuring new symbols don't conflict with enum value mappings
3. Verifying no external dependencies rely on specific enum values
4. Testing backward compatibility with serialized data

---

## ?? Alternative Approaches (Avoid Symbol Enum Extension)

### **Option A: Use Existing Symbols (Recommended Short-Term)**

Instead of creating new "Mode" symbol, use **existing mode symbols directly**:

```csharp
// Current arbiter expects:
{ Symbol.Mode, Symbol.Dorian }  // Mode as KEY, Dorian as VALUE

// Alternative using existing symbols:
{ Symbol.Dorian, true }  // Dorian as KEY, boolean as VALUE (flag: "use Dorian mode")
```

**Modified Arbiter Logic**:
```csharp
// Check if any mode symbol is present as a key
var modeSymbol = mergedSymbols.Keys.FirstOrDefault(k => 
    k == Symbol.Dorian || k == Symbol.Phrygian || k == Symbol.Lydian ||
    k == Symbol.Mixolydian || k == Symbol.Aeolian || k == Symbol.Locrian ||
    k == Symbol.Major || k == Symbol.Minor);

if (modeSymbol != default(Symbol))
{
    var tonic = mergedSymbols.GetValueOrDefault(Symbol.Tonic, 60); // Still need Tonic symbol
    influences["Scale"] = InferScale(modeSymbol, (int)tonic);
}
```

**Pros**: No enum changes needed  
**Cons**: Less semantically clear, still needs `Symbol.Tonic` added

---

### **Option B: Use Resource Payload Conventions (Recommended Long-Term)**

Instead of relying on symbols, use **payload shape conventions**:

```csharp
// Resource payload with agreed-upon structure
registry.Register(ResourceKind.Foundation, "ModeContext", 1,
    new {
        Type = "ModeContext",  // Convention: this is a mode context resource
        Mode = "Dorian",       // String representation
        Tonic = 62,            // MIDI pitch
        Scale = new[] { 62, 64, 65, 67, 69, 71, 72, 74 }
    });

// Arbiter checks payload structure, not symbols
var modeResources = resolvedLocalCandidates
    .Where(r => r.Kind == ResourceKind.Foundation)
    .Where(r => HasProperty(r.Payload, "Mode") && HasProperty(r.Payload, "Tonic"));

foreach (var res in modeResources)
{
    var mode = GetProperty<string>(res.Payload, "Mode");
    var tonic = GetProperty<int>(res.Payload, "Tonic");
    influences["Scale"] = ModeNameToScale(mode, tonic);
}
```

**Pros**:
- No symbol enum changes
- Extensible (users can define custom payload shapes)
- Theory-agnostic (aligns with musical playground philosophy)

**Cons**:
- Requires helper methods for dynamic property access (`HasProperty`, `GetProperty`)
- Less compile-time safety

---

### **Option C: Create Parallel Symbol Registry (Future Work)**

Create a **runtime symbol registry** separate from the closed enum:

```csharp
// Models\Resources\SymbolRegistry.cs (new file)
public class SymbolRegistry
{
    private readonly Dictionary<string, SymbolDefinition> _symbols = new();
    
    public void RegisterSymbol(string name, Type valueType, string? description = null)
    {
        _symbols[name] = new SymbolDefinition(name, valueType, description);
    }
    
    public bool TryGetSymbol(string name, out SymbolDefinition definition)
    {
        return _symbols.TryGetValue(name, out definition);
    }
}

public record SymbolDefinition(string Name, Type ValueType, string? Description);

// Usage
var symbolRegistry = new SymbolRegistry();
symbolRegistry.RegisterSymbol("Mode", typeof(string), "Musical mode (Dorian, Phrygian, etc.)");
symbolRegistry.RegisterSymbol("Tonic", typeof(int), "Root pitch (MIDI note number)");
symbolRegistry.RegisterSymbol("Cadence", typeof(string), "Cadence type");

// Resources use string-based symbol names
registry.Register(ResourceKind.Foundation, "ModeContext", 1,
    new Dictionary<string, object>
    {
        { "Mode", "Dorian" },
        { "Tonic", 62 }
    });
```

**Pros**:
- Extensible at runtime
- No enum modification required
- Supports user-defined symbols
- Type-safe via `SymbolDefinition.ValueType`

**Cons**:
- Requires new infrastructure
- Parallel system to existing `ZySymbol` enum

---

## ?? Immediate Next Steps (Choose One Path)

### **Path 1: Minimal Demo (2-4 hours)**
1. Use **Option A** (existing symbols)
2. Add only `Symbol.Tonic` to enum (safe, low risk)
3. Update `SymbolicInferenceArbiter` to check for mode symbols as keys
4. Update `HybridManualCheck` to use this pattern
5. Build and verify symbolic reasoning works

### **Path 2: Payload Conventions (1-2 days)**
1. Implement **Option B** (payload conventions)
2. Create helper methods for dynamic payload inspection
3. Update arbiter to use payload structure instead of symbols
4. Document payload conventions in `MANDATORY_READING_FOR_LLM.md`
5. Update generators to consume influences from arbiter

### **Path 3: Runtime Symbol Registry (3-5 days)**
1. Implement **Option C** (parallel registry)
2. Create `SymbolRegistry` class with registration/validation
3. Migrate symbol-based logic to use registry
4. Preserve backward compatibility with `ZySymbol` enum
5. Add UI for user-defined symbol creation

---

## ?? Recommendation

**Start with Path 2 (Payload Conventions)** because:

1. ? **No enum modifications** - avoids "dangerous" symbol changes
2. ? **Theory-agnostic** - aligns with musical playground philosophy
3. ? **Extensible** - users can define custom payload shapes
4. ? **Immediate value** - arbiter can derive influences today
5. ? **Future-compatible** - can migrate to runtime registry later

**Implementation Priority**:
1. Create payload inspection helpers (`HasProperty`, `GetProperty`)
2. Update `SymbolicInferenceArbiter` to use payload conventions
3. Update `HybridManualCheck` to publish conventioned payloads
4. Document payload conventions
5. Add unit tests for arbiter logic

---

## ?? Integration Roadmap (from `SYMBOLS_BLACKBOARD_INFERENCE_EXAMINATION.md`)

**Phase 1 – Metadata Tagging (Approach B, low risk / immediate value)**
- Add `ISymbolTaggedResource` and persist tags through `ResourceRegistry`.
- Update `CompositionDefinitionDialog` (and related publishers) to emit symbol-tagged resources.
- Document tag semantics so arbiters/generators can filter by symbol roles.

**Phase 2 – Symbol-Aware Constraints (Approach D, medium risk / high value)**
- Introduce `SymbolConstraintPayload` and publish mode/tempo/role constraints from the Foundation layer.
- Teach the inference arbiter to interpret those constraints and derive influences.
- Enhance debugging/inspection tooling (e.g., Blackboard inspector) to visualize active symbol constraints.

**Phase 3 – Typed Payload Validation (Approach C, higher risk / refactor)**
- Create `TypedSymbolResource` wrappers with `SymValType`-based runtime validation.
- Provide migration paths for existing payloads and update generators to rely on validated types before casting.
- Ensure `ResourceRef` / `SpanResolutionService` can surface typed resources without breaking current callers.

**Phase 4 – Runtime Symbol Registry (Future work / extensibility)**
- Build a pluggable registry for user-defined symbols (names + expected value types).
- Maintain backward compatibility with the closed `ZySymbol` enum while allowing dynamic additions.
- Expose UI for registering custom symbols and bind those definitions into resource publishing + arbiter logic.

---

## ?? Files Modified (This Session)

1. `Models\Resources\SymbolicInferenceArbiter.cs` - Created (needs symbol fixes or payload refactor)
2. `Models\Resources\ResourceKind.cs` - Added `Foundation`, `Structural`
3. `Models\PrecedencePolicy.cs` - Added `FoundationPrecedence`, `StructuralPrecedence`
4. `Models\Resources\PrecedenceSelectionService.cs` - Added arbiter support + `SelectAndResolveWithInfluences()`
5. `Models\Debug\HybridManualCheck.cs` - Updated with symbol demonstration (needs fixes)
6. `md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md` - Created
7. `Models\Analysis\IPatternExtractor.cs` - Created (future bidirectional flow)
8. `Models\DeepStructureNode.cs` - Added `ExtractedPattern` property

---

## ?? Related Documentation

- `md files\SYMBOLS_BLACKBOARD_INFERENCE_EXAMINATION.md` - Full analysis of symbol/blackboard integration
- `md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md` - Pattern extraction design (future)
- `MANDATORY_READING_FOR_LLM.md` - Core architectural principles

---

**End of Status Document**

*The architecture is sound. The implementation awaits a decision on symbol management strategy.*

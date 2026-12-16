# Idiom (Developer Notes)

An idiom is the foundational pitch-organization triple:

- pitch-class set
- pitch-class set origin
- organizational system kind

This replaces legacy "key + mode" *conceptually*, while keeping the system theory-agnostic.

Current development phase: **single idiom only**.
Multi-idiom support is explicitly stubbed.

---

## 1) Time model: `Span` is chronon positions

Composition mode uses **chronons** (exact integer metric positions). `Span` is `[Start, End)` positions.

Do not introduce seconds or MIDI ticks in composition structures.

---

## 2) Where the idiom fits

### A) Blackboard + abstractions
See `Models/Abstraction.cs` and `md files/BLACKBOARD_SYSTEM.md`.

- Abstractions publish `IResource` (string `Type`, `Span Time`, payload)
- Blackboard indexes resources/constraints/completions
- Overrides block construction for affected spans

### B) Resources + spans (surface arbitration)
See `MANDATORY_READING_FOR_LLM.md` and `HYBRID_RESOURCES_SPANS_PLAN.md`.

Intended flow:

1. resources live in `ResourceRegistry`
2. `SurfaceSpanDescriptor` references resources via `ResourceRef`
3. precedence selection chooses winning descriptors
4. resolution resolves `ResourceRef` -> payload
5. arbitration reconciles conflicts
6. `ChannelSchematic` is built
7. generators consume `ChannelSchematic`

For this phase, the idiom is expected to come from the **foundation** context.

---

## 3) Current code artifacts

- `Models/Pitch/Idiom.cs`
  - `Idiom` + `IdiomOrigin`
  - ordering / default weight: `IdiomOrdering`
  - multi-instance stubs: `IdiomScope`, `IdiomSelection`
- `Models/Resources/Pitch/IdiomResource.cs`
  - minimal authoritative payload wrapper
- `Models/Pitch/IdiomResolver.cs`
  - `ResolveSingleOrDefault(ChannelSchematic)`
  - multi-idiom stub APIs throwing `NotSupportedException`

> **On-disk compatibility.** The C# identifiers are now all `Idiom*`, but two persisted
> JSON keys are pinned to their historical names (`Alpha3Resource`, `Alef`) via
> `[JsonPropertyName]`, and two persisted resource/span Ids keep their old string values
> (`alpha3:default`, `foundation:alpha3`), so composition files saved before the rename
> still load unchanged. See `Services/Serialization/Dtos/CompositionFileDto.cs`.

---

## 4) Multi-idiom design (not implemented)

Planned behavior:

- select one **dominant** idiom per resolved region
- treat others as **lateral** (channel-scoped or branch-scoped)

The deep structure layer already contains primitives for lateral partitioning:
- `BranchPlanPayload` resources
- `WeavePartitions(...)`

---

## 5) Composition init placeholder

`CompositionInitData` now contains an optional `Idiom` field to carry a single idiom selection.
Legacy `KeyNote`/`KeyMode` remain in place for now.

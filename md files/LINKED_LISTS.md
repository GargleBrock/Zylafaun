# Stable measure identity without managed references (index+generation handles)

Problem
- Measure numbers change when inserting/removing earlier measures.
- Nodes must keep a stable identity to a measure and detect when it has been removed, without storing managed object references in hot nodes.

Solution overview
- Use a small handle that indexes into a central store and includes a generation/version.
- Keep measure numbers as a separate, mutable ordering view mapped to the stable identities.
- Nodes store only value types (indices, flags, small structs) to stay POD-like and cache-friendly.

Handle type
```csharp
public readonly struct MeasureId
{
 public readonly int Slot; // index in the store table
 public readonly int Generation; // version for liveness/ABA detection
 public MeasureId(int slot, int generation) { Slot = slot; Generation = generation; }
}
```
- Size:8 bytes. Suitable for the64-byte node budget.

MeasureStore (central table)
- Holds SoA/AoS of measure data, plus a generation array and a free list of slots.
- Readers are lock-free; writers use a small lock.

Minimal API
```csharp
public sealed class MeasureStore
{
 // Table
 private Measure[] _data;
 private int[] _generation;
 private int _freeHead; // freelist head (index); -1 if none

 // Allocate new or reuse a free slot. Bumps generation.
 public MeasureId Allocate(Measure measure);

 // Returns false if removed or stale generation.
 public bool TryGet(in MeasureId id, out Measure measure);

 // Logically removes: bump generation and add slot to freelist.
 public void Remove(in MeasureId id);

 // Maps identity <-> current measure number (order view)
 public int GetNumber(in MeasureId id);
 public MeasureId GetByNumber(int number);
}
```

Order mapping (numbers are a view)
- Keep an array `orderByNumber[number] -> MeasureId` or a gap buffer/rope if insert-heavy.
- Keep a reverse map for fast lookup: `numberBySlot[slot] -> number` (int array aligned to store size).
- Insert before/after only updates the order structures; identities do not change.

Using the handle in nodes
```csharp
public struct ZyNode
{
 public int Prev; // index in node pool
 public int Next; // index in node pool
 public MeasureId Measure; // stable identity

 // Hot payload fields (time, duration, velocity, flags, etc.)
 public int StartTicks;
 public int DurationTicks;
 public ushort Flags;
 public ushort TypeTag; // e.g., Note/Rest/Interval discriminant
 // ...pad/pack to64 bytes
}
```

Detecting removal (no managed refs needed)
```csharp
if (!measureStore.TryGet(node.Measure, out var m))
{
 // Stale: measure removed or id recycled; handle unlink/cleanup here
}
```
- `TryGet` checks `generation[Slot] == id.Generation`. If not equal, the node knows the target is gone.

Optional: back-index for proactive cleanup
- Maintain, per measure slot, a small list of node indices that reference it (ints).
- On `Remove`, walk that list to unlink/fix nodes immediately. No managed refs; only ints.

Concurrency
- Single lock around writes in `MeasureStore` and order mapping.
- Readers resolve via `TryGet` without locks; the generation check prevents ABA.

Why avoid managed references in nodes
- Cache locality: scattered heap objects cause cache misses. Indices keep traversal linear.
- GC cost: reference fields add write barriers and LOH scanning; long-lived arrays of refs keep objects alive.
- Blittability: any ref makes nodes non-blittable; unions/explicit layouts can’t overlap refs safely.
- Pinning/compaction: refs require pinning/GCHandle for stable addresses; indices stay stable.

Size guarantees
- Keep nodes POD-only fields and assert layout budget with `Unsafe.SizeOf<ZyNode>()` at startup.
- Pad to64 bytes explicitly if needed to keep alignment predictable.

Summary
- Use `MeasureId(slot, generation)` for stable identity.
- Maintain a separate, mutable order view for measure numbers.
- Nodes stay64-byte POD structs with only indices/flags/hot fields.
- Removal is detected via generation mismatch; no managed references required.

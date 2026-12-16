# Event storage: the linked list, the skip list, and the slot arena

**Status:** research, written 2026-08-11. NOTHING BUILT. This document reconstructs why
the doubly-linked-list event store was removed from this codebase, corrects the errors in
the arena design text it is reviewing, and separates the parts of that design that are
still worth having from the parts that are not.

**Tracked as ISS-149** (`ISSUES.md`, Infrastructure section), which carries the operative
short form: what to measure, when the answer becomes live, and what is settled. The build,
if there is one, belongs to the COUNTERPOINT thread (`Zylafaun-ctp`), not here. The one
action taken from this research was moving the retained files out of the score model — §9.1.

---

## 1. The design was already built here, and it is still in the tree

`Models/Collections/ZyListNode.cs` is the design under discussion, written out in C#.
It is a 64-byte POD struct with:

- a type tag (`Type`, one byte at offset 28) naming which record kind occupies the slot;
- a generation counter (`NodeGeneration`, offset 30) for reuse detection;
- a packed 32-bit handle type (`PackedHandle`) carrying 20 bits of slot index and
  12 bits of generation, exactly the `{317, 9}` pair the source text proposes;
- a payload region overlaid per type (`NotePayload` / `RestPayload` / `IntervalPayload` /
  `ChordPayload`, all exactly 32 bytes, all at `[FieldOffset(32)]`);
- **and `Prev` / `Next`, two `ushort` slot indices** — the doubly linked list.

`Models/Collections/SemanticsStore.cs` is its cold-data side: parallel arrays keyed by
slot index, with per-slot generation stamps so a stale slot reads as invalid without
being cleared on recycle.

So the idea was not merely discussed. It was implemented, threaded through `ChannelBar`
as a node pool (`_hotNodes`, `_hotSlotsBySequenceId`, `_freeHotSlots`,
`_freeHotSlotCount`, `_nextHotSlot`), and then taken out in two stages.

### Its present condition

The node machinery has **zero live readers**. The only remaining caller is
`Services/Generators/SimpleMelodyGenerator.cs:130`, which builds a node and discards it
on the next line:

```csharp
var node = NodeFactory.CreateFromNote(note, nextSlot, generationCounter, ...);
_ = node;
```

`SemanticsStore` is reachable only through that same generator. `ZyListNode`,
`NodeFactory`, and `SemanticsStore` are, as of this reading, dead code kept deliberately
(the Tier 2 plan §4.4 says "STAY — future playback/analysis engine material").

---

## 2. Why the linked list was removed — the reasons on record

Commit **7b27bbe, 2026-07-18**, "Tier 1 insertion/deletion speed work on channels,
measures, and notes", states it directly:

> ChannelBar: removed the pooled-node ordered linked list (**O(n) splice walk per
> insert, O(n) tie-break scan, zero traversal readers**). The 64-byte node pool and
> generation handles remain; **re-add ordering with the code that reads it.**

Three reasons, and a standing invitation. Taken one at a time:

### 2.1 The O(1) insertion never happened

A doubly linked list inserts in constant time **given the node it inserts next to**.
Nothing in an event editor gives you that node. You know a time — beat 40, the position
under the cursor — and you must find the node at that time before you can splice. The
find is a walk from a known end, and it is O(n).

This is the whole of the matter. The advertised advantage is real only for callers that
already hold a neighbor reference, and this application has none: every insertion
arrives from a time value (a click position, a generator's `currentTime`, a
deserialized `StartTime`).

Deletion has the identical shape. You delete "the selected note", and finding it is the
same walk.

### 2.2 Equal start times forced a second linear scan

Two events at the same `StartTime` are ordinary — a chord, a note against a marker, two
voices in one bar. The splice point among the tied group had to be found by scanning
the group. The comparer's tie-break at the time was the 36-character GUID string, which
made each comparison in that scan an ordinal string compare. (Tier 1 also introduced
`ChannelEvent.SequenceId`, a monotonic `long`, to replace that string in tie-breaks —
that half of the change survived and is still in `ChannelEvent.cs:60`.)

### 2.3 Nothing traversed it

The list maintained an order that no code read in order. Every consumer either
enumerated the parallel `ObservableCollection`, queried the `SortedSet`, or indexed by
position. The pool paid a write on every insert and every remove and returned nothing.

### 2.4 The general reasons, beyond what the commit recorded

These were not written into the commit but are the standing case, and they are the ones
worth being reminded of:

1. **No random access, therefore no binary search.** Every positional question — which
   notes are in the visible viewport, which note is under the pointer, what plays in the
   next 200 milliseconds, which notes fall inside a rubber-band selection — is a range
   query on start time. A sorted contiguous list answers it with a binary search plus a
   contiguous run. A linked list answers it by walking from an end.

2. **Pointer chasing defeats the prefetcher, and the arena does not fix this.** The
   address of the next node is not known until the current node has arrived from memory,
   so the processor cannot issue the two loads in parallel and cannot run ahead. This is
   the dominant real cost of a linked list, and it is worth being exact about the
   arena's effect on it: putting the nodes in one contiguous arena makes the *slots*
   contiguous, not the *traversal order*. After a period of editing — insertions taking
   whatever slot the free list hands back, deletions returning slots to it — list order
   becomes an arbitrary permutation of slot order, and a walk is again a sequence of
   dependent loads landing on unrelated cache lines. Dense allocation helps the case
   where the whole arena is resident; it does not restore sequential access.

3. **The sort key is edited in bulk.** Quantize, transpose, shift-right, time-stretch,
   paste, and undo restore all change start times across many events at once. Changing
   start times changes the order. Re-sorting an array is a single fast operation on
   contiguous 8-byte references; re-sorting a linked list is slower by a large factor and
   invalidates every position anyone was holding.

4. **Snapshots and serialization.** Undo in this application is whole-state channel
   snapshots (`Services/Editing/ChannelEditSnapshot.cs`, ISS-147). Copying a list of
   references is one contiguous block move. Copying a linked structure is a walk that
   rebuilds every link, and restoring it is a second walk.

5. **Stable identity across edits is the one genuine advantage — and it is available
   without the list.** A node reference stays valid when other events are inserted or
   removed; an array index does not. That is real, and it is what the linked list was
   actually buying. But the thing that supplies it is the **slot arena with
   generation-checked handles**, not the `Prev`/`Next` fields. Keep the arena, drop the
   links, and you keep the stable identity.

6. **Iterator survival is not free either.** People choose a linked list believing a
   held reference cannot go stale. It survives insertion elsewhere, but deleting the
   node you hold is still a use-after-free — which is precisely why the design carries a
   generation field. The invalidation problem is not removed; it is converted into a
   handle-validation problem that every reader must remember to perform.

7. **Parallel work.** An array splits into ranges for a background analyzer or a
   playback-scheduling thread by arithmetic. A linked list cannot be split without first
   walking it.

---

## 3. What the skip list was for, and why this application does not need one

The instinct behind "a skip list could handle measure bars" is correct as a diagnosis:
a linked list cannot jump, so it needs a separate ordered index laid over it to answer
"where is bar 40". A skip list is one such index — a probabilistic ordered structure
with expected O(log n) search, used where a balanced tree would otherwise go.

Three things follow.

**First, once you have paid for an ordered index, the list underneath has lost its
reason to exist.** A sorted array *is* an ordered index, with better constants, no
per-node overhead, and no separate structure to keep in step with the list. Adding a
skip list to make a linked list usable produces two structures that must agree, in place
of one that cannot disagree with itself.

**Second, a skip list would fight the arena.** Its nodes have randomly chosen heights,
so they are variable-sized. A fixed-size-slot arena either wastes the maximum height in
every slot or needs a second allocator for the tower levels. It also needs a random
number source, which in this project touches the seed-reproducibility invariant
(ISS-037) — a separate generator solves it, but it is one more thing that must never be
got wrong.

**Third, and decisively: in this application bar lines are not events.** The composition
is `Composition > Measure > ChannelBar > Events`. Measures are objects in a list, and
since Tier 1 `Composition.GetMeasure` is a direct O(1) index (renumbering keeps
`MeasureNumber == index + 1`). The measure list already *is* the ordered index over
time, and it partitions the events: each `ChannelBar` holds only the events of one
channel in one measure.

That partition also removes most of the pressure the linked list was meant to relieve.
`ChannelBar._sortedEvents` is a `List<ChannelEvent>` in comparer order, and a bar holds
a handful of events, not thousands. Insertion is a binary search over that handful plus
one contiguous move of a few 8-byte references.

---

## 4. What was right, and survives

Not everything in the original idea was wrong, and the parts that were right are worth
naming so they are not thrown out with the rest.

- **The free list living inside the free slots is correct, and it is the right use of a
  linked list.** A linked list is the right structure exactly when the order is *not*
  derivable from a key and no one ever asks for the nth element — an allocator's free
  list, a least-recently-used chain, an undo chain. The free list qualifies on every
  count. The list of musical events does not: its order is derivable from start time,
  and callers ask positional questions constantly.

- **Fixed-size slots with a type tag and generation-checked handles are the right answer
  for stable identity.** This is what the codebase currently does with a 36-character
  GUID string plus a monotonic `long`. A packed 32-bit `{slot, generation}` handle is
  smaller than either and compares in one instruction.

- **Dense blittable records are the right shape at the scale where they matter.** The
  record kinds the source text names — candidates, obligations, rule evaluations —
  belong to a search, not to a score. See §8.

- **Tier 1 left the door open on purpose:** "re-add ordering with the code that reads
  it." The removal was of an unread structure, not a refusal of the approach.

---

## 5. The arena design, cleaned

What follows is the source text's design with its errors corrected and its gaps filled.
The changes are itemized in §6 and §7.

### 5.1 Layout

One contiguous region of fixed-size slots. The owner knows only four things: base
address, slot size, slot count, free-list head. An address is `base + index * slotSize`.
The owner does not know what any slot means.

Each slot begins with a header whose fields have the same meaning for every record kind:

```
offset  size  occupied slot          free slot
0       2     layout ID (nonzero)    0 (FREE)
2       2     flags                  unused
4       4     generation             index of next free slot
8       ...   payload, per layout    no meaning
```

Reading the layout ID tells the consumer how to interpret the rest.

**The generation field must not be the field the free list reuses.** Above, `nextFree`
overlays the generation, which destroys the stale-handle check the generation exists to
provide: a handle presented against a freed slot reads a slot index where it expects a
generation. `ZyListNode` already gets this right — `Prev`/`Next` at offsets 24 and 26,
`NodeGeneration` at 30, disjoint. Either place `nextFree` in the payload region (which
genuinely has no meaning when free) or accept that a handle to a *currently free* slot
cannot be distinguished from a stale one.

Two bytes of generation, not four, is usually the right choice: it wraps after 65,536
reuses of one slot, which is ample for catching a stale handle, and it returns two bytes
to the payload. `PackedHandle` in this repo allots 12 bits, wrapping at 4,096 — thinner
than I would choose, but the principle is settled.

### 5.2 Allocation and release

```
allocate:  index = freeHead
           freeHead = slot[index].nextFree
           slot[index].layoutId = requested
           slot[index].generation++
           return {index, generation}

free:      slot[index].layoutId = FREE
           slot[index].nextFree = freeHead
           freeHead = index
```

Both are constant time and a handful of memory writes. No search, no compaction, no
collection. Reuse is last-in-first-out, so a recently freed slot is likely still
resident in cache when it is handed back.

### 5.3 Growth

**The source text does not address this and it is a real hole.** A fixed slot count plus
a base pointer held by the consumer means the arena cannot be reallocated: reallocation
moves the base, and every address the consumer computed becomes wrong.

The remedy is a chunked arena — a list of fixed-size blocks, with the index decomposed
by shift and mask:

```
block  = index >> blockShift
offset = index & blockMask
address = blockBase[block] + offset * slotSize
```

Growth appends a block. Existing addresses never move. The cost is one extra load
(the block base) per access, which the processor overlaps with the rest of the work.
Choose the block size so a block holds many thousands of slots; then the block-base
array itself is small enough to stay resident.

### 5.4 Concurrent access

**Also unaddressed in the source text, and this application has an audio thread.**
`freeHead` is a single mutable word. If two threads allocate, the read-modify-write
must be atomic. A lock-free last-in-first-out free list has the well-known problem where
a thread reads `freeHead = 317`, is descheduled, and by the time it writes, slot 317 has
been allocated, freed, and reallocated — the compare-exchange succeeds on a stale view.
The cure is to tag the head word with a counter incremented on every push, and
compare-exchange the pair — the same generation trick, applied to the head rather than
to a slot. Alternatively give each thread its own free list and never share.

The simpler discipline, and the one I would choose first: **only one thread allocates.**
Let the audio thread read a snapshot and never mutate.

### 5.5 The boundary, if there is one

The source text assumes a native allocator and a managed consumer, then spends a section
on the cost of crossing between them and a further section on batching releases to
amortize that cost.

**That cost is self-inflicted.** Once the consumer holds the base pointer and writes slot
bytes directly, it can perform the free-list pop and push directly too — they are three
memory operations on memory it already has in hand. There is no reason to put a
three-instruction operation behind a boundary and then build a batching interface to
recover the loss. `FreeMany` solves a problem created two sections earlier.

Put the allocator across the boundary only if **native code also allocates from the same
arena**. If the consumer is the sole allocator, the boundary crossing happens once, at
creation, to obtain the region — and `NativeMemory.AlignedAlloc` is the call, not
`NativeMemory.Alloc`, if slots are to begin on cache-line boundaries.

If the answer is that nothing native allocates at all, then the arena need not be
unmanaged memory either: a managed array of a blittable struct is contiguous, is not
traced by the collector (it contains no references to follow), and is addressable by
span. `ZyListNode[]` is what this repo used. The remaining reasons to prefer unmanaged
memory are that its address is stable against compaction and that it can be shared with
native code — and neither applies unless there is native code.

### 5.6 Layout by record, or layout by field

The source text describes only one arrangement: each record whole and contiguous, with
the payload region overlaid per type. That is what `ZyListNode` does with its four
`[FieldOffset(32)]` payloads.

There is a second arrangement, and this repo already contains it: `SemanticsStore` holds
parallel arrays keyed by slot — all the chord qualities in one array, all the extensions
in another, all the generation stamps in a third.

Which is better depends on how the data is read:

- **A pass that reads one field across many records** — collect every start time, find
  every pitch above the staff, sum every duration — is far cheaper with parallel arrays.
  Reading 32 eight-byte start times touches four cache lines if they are in their own
  array, and 32 cache lines if each sits inside its own 64-byte record.
- **A pass that reads most fields of one record at a time** — render this note, evaluate
  this candidate — is cheaper with whole contiguous records, which is one cache line.

Both readings occur here, so the honest answer is that the split should follow measured
access, not be chosen up front. Naming it matters because the source text presents the
whole-record arrangement as the only option.

---

## 6. Errors in the source text

1. **The cache figures are wrong by roughly a factor of twenty at L1, and the capacity
   table built on them is misleading.** "L1 2 MB, L2 16 MB, L3 128 MB" are the *sums
   across all cores* that Windows reports, not the per-core capacities that govern
   locality. On current desktop processors the per-core level-1 data cache is 32 to 48
   kilobytes and the per-core level-2 cache is 1 to 2 megabytes; only level 3 is shared
   and measured in tens of megabytes.

   The error is exactly one level. Corrected, for 64-byte slots:

   | Level | Real capacity | 64-byte slots |
   |---|---|---|
   | L1 data, per core | ~48 KB | ~768 |
   | L2, per core | 1–2 MB | 16,384–32,768 |
   | L3, shared | 32–128 MB | 524,288–2,097,152 |

   The source text's claim that "32,768 64-byte slots fit within the stated 2 MB L1" is
   wrong for L1 — the true figure is about 768 — but that number 32,768 is the correct
   figure for a 2 MB **per-core L2**. The conclusion that a working set of a few tens of
   thousands of records stays in fast cache survives; the level it survives at is L2,
   not L1, and the difference in latency between them is roughly fourfold.

2. **The advantage over a managed array of blittable structs is overstated.** The
   summary says "GC cost eliminated for the records themselves". A managed array of a
   struct containing no references is not traced by the collector either — there are no
   interior pointers to follow. What unmanaged memory adds is that its address does not
   move under compaction and it is not subject to large-object-heap behavior. Those are
   real and narrower than the claim.

3. **The batching section answers a cost the design imposed on itself.** See §5.5.

4. **`NativeMemory.Alloc` is named where `NativeMemory.AlignedAlloc` is wanted.** The
   design's whole argument for 64-byte slots is cache-line coincidence, which requires
   the base to be 64-byte aligned; the plain allocation does not promise that.

5. **The 8-byte header leaves 56 bytes of payload, and the source text does not notice
   the pressure that creates.** Fifty-six is an awkward budget. `ZyListNode` chose the
   opposite split — 32 bytes of header, 32 of payload — and its `NotePayload` still ends
   with twelve reserved bytes, so on the evidence in this repo the payload was not the
   binding constraint and the header was generous. Either way the split is a decision to
   be made from the actual record layouts, which is the one thing the source text says
   correctly on this point (its §9).

6. **`SuppressGCTransition` is named without its principal hazard.** It is not merely an
   advanced optimization: a native function called under it must not block, must not
   throw, and must not run long, because the collector cannot proceed while it runs. A
   function that violates any of those stalls every managed thread. The advice to
   measure first is right; the risk is worse than "restrictions".

---

## 7. What the source text leaves out entirely

- Growth of a full arena (§5.3).
- Concurrent allocation (§5.4).
- The parallel-array alternative to the overlaid payload (§5.6).
- **Debuggability.** A record in an arena is bytes. It has no type in the debugger, no
  meaningful display, and corruption of one record is silent until something downstream
  reads nonsense. Every record kind needs a hand-written display and a validation pass,
  and both are ongoing costs. In this repo that cost is paid where it is visible — the
  Inspector log — and any arena would need the same treatment.
- **What the whole thing is for.** See below.

---

## 8. Where this would actually pay in Zylafaun, and where it would not

The arena earns its cost at hundreds of thousands to millions of records, in a working
set that is allocated and released rapidly and read densely.

**A composition's notes are not that.** A long piece holds a few thousand events,
partitioned by measure and channel into bars holding a handful each. They are read
through a property-change notification system, bound to a user interface, serialized to
JSON, and edited one gesture at a time. The measured performance incident in this
application, on 2026-08-11 (commit 4201ada), was an undo taking a third of a second —
and the cause was **notification traffic**, not container operations: `InsertEventSorted`
raised its change announcement once per event, and the velocity lane answered every one
with a full re-subscription and redraw, so refilling one bar of a hundred events drove
about a hundred full passes. Not one microsecond of that was list insertion. Replacing
the list with an arena would have changed nothing.

**The counterpoint search is that.** The record kinds the source text names — candidate,
obligation, rule result, phrase state — are search state: produced and discarded in
enormous numbers, examined in tight loops, never bound to a control, never serialized.
`Services/Generators/Counterpoint/JointVoiceSearch/` is where that lives. If the arena is
built for anything here, it is for the solver's working set, and the case should be made
with a measurement of that solver, not with a general argument about memory layout.

That distinction is worth holding firmly, because the source text's own type list —
Note, Obligation, Candidate, PhraseState, RuleResult — silently mixes the two. `Note`
does not belong with the other four.

---

## 9. What is still open, and yours to decide

1. **The dead node machinery — DECIDED and done, 2026-08-11.** `ZyListNode`,
   `NodeFactory`, and `SemanticsStore` had no live reader; the one call site builds a
   node and discards it. On the user's instruction they were moved from
   `Models/Collections/` to `Services/Infrastructure/SlotArena/`, so nothing implies
   they are part of the score model, and each carries a header note saying it is
   unwired and pointing at ISS-149. `DualImmutableCollection` stayed behind —
   `ChannelMetadata` uses it and it is unrelated to any of this.

2. **Whether the arena is built for the solver.** This is a measurement question before
   it is a design question: how many records the joint-voice search allocates per run,
   and what fraction of its time goes to allocation and to cache misses. Nothing should
   be built before that is known.

3. **Whether stable event identity moves to packed handles.** The score model currently
   carries a 36-character GUID string plus a monotonic `long` per event. A packed
   `{slot, generation}` handle would replace both, but `EventId` is the durable
   serialized identity and appears in saved files, so this is a persistence change, not
   only an in-memory one.

Items 2 and 3 are data-model questions in the sense of the standing rule, and are
brought here with their alternatives rather than as a proposal.

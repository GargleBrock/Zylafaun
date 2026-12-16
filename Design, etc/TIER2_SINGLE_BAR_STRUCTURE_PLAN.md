# Tier 2 — one authoritative event structure per ChannelBar

**Status:** implementation plan, ratified direction, NOTHING BUILT. Written 2026-07-19
during the channel-structure optimization thread (see RULINGS A16; Tier 1 landed at
e149d8e). This document is complete enough that the build session should need no new
design decisions — only mechanical execution and the verification steps at the end.

**Goal (user-approved direction):** each `ChannelBar` currently maintains four parallel
representations of the same ordered event set, and every insert/delete pays for all of
them. Tier 2 collapses them to ONE authoritative structure — a plain
`List<ChannelEvent>` kept in comparer order — with everything else derived, and
decouples UI notification from model mutation (one coarse notification per operation
instead of per-item collection events).

---

## 1. Current state (after Tier 1, commit e149d8e)

Per bar, four structures:

1. `SortedSet<ChannelEvent> _eventSet` — the authoritative order (red-black tree).
   Comparer: `_eventComparer` — StartTime, Channel, SequenceId for voice bars;
   StartTime, SequenceId for a-metric bars (set in `ChannelBar_AMetricVoice`'s ctor).
2. `ObservableCollection<ChannelEvent> _events` (public `Events`) — kept in the same
   order via binary-search insert; fires per-item CollectionChanged into WPF.
3. The pooled-node array `_hotNodes` + `_hotSlotsBySequenceId` + free-slot machinery —
   written on every insert/remove, read by NOTHING (the ordered linked list through it
   was removed in Tier 1; the remaining per-insert pool write is still pure cost).
4. `ChannelEventIntervalIndex _intervalIndex` — a dictionary keyed by SequenceId
   supporting `QueryConcurrentAt` / `QueryOverlapping`.

## 2. Audited facts the plan relies on (verified 2026-07-19)

- `QueryConcurrentAt`, `QueryOverlapping`, and `RemoveEventById` have **zero callers**
  anywhere (app code and tests). The interval index exists only to serve the first two.
- `ZyListNode` / `NodeFactory` / `SemanticsStore` are used independently by
  `SimpleMelodyGenerator` (its own slot counter) — removing the pool from `ChannelBar`
  touches nothing outside `ChannelBar.cs`. `DualImmutableCollection` belongs to
  `ChannelMetadata`, unrelated.
- `_eventSet` is referenced only by `ChannelBar.cs`, `ChannelBar_Voice.cs`
  (SubtractIncomingRangeFromExisting, GetSoundingDuration, GetRestDuration,
  NormalizeEvents), and `ChannelBar_AMetricVoice.cs` (ctor + AddEvent +
  SubtractIncomingRangeFromExisting).
- Every flow that changes an event's time (NoteChannelLane moves, `NotePlacement`,
  marker placement, studio/pipeline merges) follows **remove → mutate → re-add**; no
  code today mutates `StartTime` on an event while it is inside a bar. The reposition
  hook in §4.3 is therefore hardening against a latent corruption class (which exists
  today in the SortedSet too), not a behavior change.
- Comparer uniqueness: `SequenceId` is unique per event instance, so the comparer
  returns 0 **only** for the same instance. Binary search therefore locates an exact
  instance, and duplicate-add rejection by binary search is semantically identical to
  today's `SortedSet.Add` rejection.
- `Events` consumer classification: see §7 (filled from the dedicated audit).

## 3. Target shape

Per bar, ONE structure plus one comparer:

- `List<ChannelEvent> _sortedEvents` — authoritative, always in `_eventComparer` order.
- `public IReadOnlyList<ChannelEvent> Events => _sortedEvents;` — same property NAME,
  new type; zero-copy read view.
- `public event EventHandler? EventsChanged;` — raised ONCE per completed mutating
  operation. UI re-renders from the list on this event; no per-item notifications.
- The SortedSet, the ObservableCollection maintenance, the hot-node pool, and the
  interval index are all deleted from `ChannelBar`.

Cost model: insert = O(log k) binary search + one `List.Insert` (a contiguous move of
8-byte references — microseconds even at thousands of events); delete symmetric; bulk
add = append + one sort + one notification. Zero per-insert allocations beyond the
event itself.

## 4. Model changes, method by method

### 4.1 `ChannelBar.cs`

Fields:
- DELETE: `_eventSet`, `_events`, `_hotNodes`, `_hotSlotsBySequenceId`,
  `_freeHotSlots`, `_freeHotSlotCount`, `_nextHotSlot`, `InitialHotCapacity`,
  `_intervalIndex`.
- ADD: `protected readonly List<ChannelEvent> _sortedEvents = new();`
  (keep `_eventComparer` exactly as Tier 1 left it).

Methods:
- `FindInsertionIndex(newEvent)` — keep the Tier 1 binary search, now over
  `_sortedEvents` (upper bound with `_eventComparer`). Rename is not needed.
- ADD `protected int IndexOfEvent(ChannelEvent evt)`: binary search for the exact
  instance (comparer 0 ⇔ same instance). On a miss, fall back to a linear
  `IndexOf` by reference; when the fallback FINDS the event, the list order was
  corrupted by an in-place key mutation — log one line via
  `TraceLogger.LogInspectorEvent("ChannelBar", ...)` (diagnostics rule) and still
  remove correctly. Returns -1 when absent.
- `AddEvent` / `AddEventDirect`: keep the A16 owner wiring
  (`OwningBar`/`Channel`/`Composition`) exactly as is. Replace
  `_eventSet.Add` + hot-node + interval-index + ObservableCollection insert with:
  binary-search position; if the instance is already present → return (duplicate
  rejection); else `_sortedEvents.Insert(pos, evt)`; raise
  `PropertyChanged(EventCount)` + `EventsChanged`.
- `RemoveEvent`: `IndexOfEvent` → `RemoveAt`; keep the A16 fallback-sync + detach
  (`MeasureNumber = MeasureNumber; OwningBar = null;`); raise the two notifications.
  DELETE the hot-node and interval-index calls.
- `ClearEvents`: detach loop (as today) + `_sortedEvents.Clear()` + notifications.
  DELETE all pool re-initialization.
- `AddEventsBulk`: for each event do the owner wiring; append to a scratch list;
  concat + `Sort(_eventComparer)`; drop exact-duplicate instances (equal SequenceId
  is only possible for the same instance appearing twice — after sorting they are
  adjacent); assign to `_sortedEvents`; ONE `EventsChanged`.
- `GetEventsInRange(start, end)`: binary search the lower bound on StartTime, then
  yield while `StartTime < end` — O(log k + m) instead of the SkipWhile scan.
- `GetEventsOfType<T>` → `_sortedEvents.OfType<T>()`.
- `EventCount` → `_sortedEvents.Count`.
- DELETE: `RemoveEventById`, `QueryConcurrentAt`, `QueryOverlapping`,
  `RebuildObservableCollection`, `UpsertHotNode`, `RemoveHotNode`, `AllocateHotSlot`,
  `EnsureHotCapacity`, `CreateHotNode` (all verified caller-free outside the class or
  replaced here).
- ADD batching guard: `public IDisposable DeferEventsChanged()` — increments a
  counter; `EventsChanged` raising is suppressed while the counter > 0 and fired once
  on release if anything changed. Used by the subtract/normalize cascades (§4.2) so a
  single user action yields a single UI refresh. Implementation: a tiny private
  struct/class holding the bar; no allocation concerns at this frequency.

### 4.2 `ChannelBar_Voice.cs` and `ChannelBar_AMetricVoice.cs`

- Replace every `_eventSet` read with `_sortedEvents` (identical iteration order).
  `SubtractIncomingRangeFromExisting` and `NormalizeEvents` already snapshot with
  `.ToList()/.Where(...)` before mutating — that pattern carries over unchanged.
- Wrap `AddEvent`'s subtract-then-add cascade and `NormalizeEvents` in
  `using (DeferEventsChanged())`.
- `ChannelBar_AMetricVoice` ctor: set `_eventComparer` only (its custom
  StartTime/SequenceId comparer); no set construction. Its `AddEvent` body collapses
  to: validate type → zero-duration guard → EnsureStableEventId → subtract → owner
  wiring → base insert path (or simply call a shared protected insert helper; do NOT
  duplicate the insert logic a third time).
- `Notes` / `Rests` / `GetSoundingDuration` / `GetRestDuration`: unchanged semantics.

### 4.3 `ChannelEvent.cs` — the reposition hook (hardening)

- `StartTime` setter: after the value change, call
  `_owningBar?.RepositionEvent(this)`.
- ADD `internal void RepositionEvent(ChannelEvent evt)` on `ChannelBar`: find the
  event by reference (`IndexOfEvent`'s fallback path already handles the
  stale-position case), `RemoveAt` + binary-search re-insert, one `EventsChanged`.
  This makes in-place time edits SAFE for the first time (under the SortedSet they
  silently corrupted the tree). `Channel` writes while owned are already impossible
  to get wrong (the bar itself assigns Channel on add); do not hook it.
- Everything else from A16 (OwningBar, derived MeasureNumber/AbsoluteStartTime,
  lazy AccentLevel) is untouched.

### 4.4 Deletions outside ChannelBar

- DELETE `Models/Collections/ChannelEventIntervalIndex.cs` (only ChannelBar used it).
- The pool files (`ZyListNode.cs`, `NodeFactory.cs`, `SemanticsStore.cs`,
  `DualImmutableCollection.cs`) STAY — `SimpleMelodyGenerator` and `ChannelMetadata`
  use them independently of the bar.

## 5. Notification contract (the UI decoupling)

- `EventsChanged` (EventHandler, no payload) = "re-read `Events`". Renderers redraw
  the bar wholesale; that is what the piano-roll lanes do anyway.
- `PropertyChanged(nameof(EventCount))` stays for existing bindings.
- Additionally raise `PropertyChanged(nameof(Events))` on every mutation so any
  straggler `{Binding Events}` re-evaluates; do not rely on it for correctness.
- Rewiring rule per consumer category (audit in §7): A (enumeration) — no change;
  B (WPF ItemsSource binding) — bind stays but the owning view must also subscribe
  EventsChanged → refresh (or re-set ItemsSource); C (CollectionChanged subscribers)
  — replace subscription with EventsChanged; D (direct mutation of the collection) —
  becomes a compile error; redirect through AddEvent/RemoveEvent.

## 6. What must NOT change (invariants to re-verify at the end)

- Iteration order: identical to today for every bar type (same comparers).
- Seed determinism: unaffected (order and tie-breaks unchanged from Tier 1).
- A16 owner chain: add sets OwningBar before Channel/Composition; remove syncs the
  fallback MeasureNumber then detaches. `CompositionRoundTripTests` guards this.
- Serialization: `CompositionMapper.ToDto` reads `bar.Events` in order — same order,
  read-only → category A.
- The `.zycomp` load path (bars created from channel metadata, events added via
  `AddEvent`) — `CompositionRoundTripTests.FileRoundTrip_PreservesEvents` guards it.
- Store guard (`StoreCfTestSource`) and `MergedBarTotals` — read-only consumers.

## 7. Events-consumer audit and rewiring list (audit completed 2026-07-19)

Full sweep of Views/, ViewModels/, Services/, Models/, Converters/, Tests/ and all
XAML. Result:

**Category A — plain enumeration/LINQ/indexing/Count (~80 sites): NO change needed.**
Direct `bar.Events` reads: `NotePlacement.cs:91`; `Measure.cs:210` (GetAllEvents);
`ChannelEvent.cs:590,611,634,655` (Next/PreviousEvent); `CompositionMapper.cs:302`
(serialize); `CompositionToAlphaTab.cs:92,206`; `PieceAssembler.cs:257`;
`MergedBarTotals.cs:36`; `HeadlessChantAssetPipeline.cs:157,176`;
`DefaultRepriseResolver.cs:84`; `PianoRollViewModel.cs:1144,1353,1598`;
`AssetExplorer.xaml.cs:1027`; `DiatonicModalMonophonyStudioWindow.xaml.cs:1016,1046`;
`VoiceStaffControl.cs:326,563,579`; `NoteChannelLane.xaml.cs` (12 read sites:
1545,1604,2204,2614,2793,2808,2891,2943,2955,2997,2998,3085); plus the whole
`GetAllEvents()` surface (PianoRollView, MainWindow, Inspector, InputWorkspace,
VelocityAftertouchEnvelope) and the test files (AMetricChannelTests indexes
`Events[0]/[1]` — order preserved, stays valid; ChannelBarNormalizationTests;
MarkerStorageTests; CompositionRoundTripTests; others).

**Category B — WPF binding to the collection: ZERO.** No XAML binds `ChannelBar.Events`
(the only XAML "Events" hit is a literal ComboBoxItem string in Inspector.xaml).

**Category C — INotifyCollectionChanged dependence: EXACTLY ONE FILE.**
`Views/Controls/VelocityAftertouchLane.xaml.cs` — field `_subscribedBarEvents`
(line 50), two `is INotifyCollectionChanged` casts + `CollectionChanged +=`
subscriptions (294-307), unsubscribe (317), handler `OnNoteCollectionChanged` →
`Redraw` (321). **Rewire:** subscribe the bars' new `EventsChanged` directly
(field becomes `List<ChannelBar> _subscribedBars`), same Redraw handler, same
subscribe/unsubscribe lifecycle points. This is the ONLY silent-breakage risk of
the whole change: if missed, velocity diamonds stop live-updating on note
add/delete — verify it explicitly in the smoke run.

**Category D — direct mutation of `bar.Events`: ZERO.** All mutation already goes
through `AddEvent`/`RemoveEvent`/`ClearEvents`. (The `.Events.Add` hits elsewhere are
DTO lists and a local render-column class in VoiceStaffControl — unrelated.)

**Same-named but unrelated `.Events` members (do NOT touch):** `SurfaceEmission.Events`
(ImmutableArray), `Voice`/`RetainedVoice.Events` (VoiceEvent lists),
`ChannelBarDto.Events` (DTO list), `VoiceStaffControl` render-column `col.Events`.
Note `SurfaceEmission.Bars[i].Events` IS a ChannelBar read (category A, listed above).

## 8. New tests (Zylafaun.Tests)

1. Out-of-order inserts yield sorted `Events` (voice + a-metric comparers).
2. Re-adding the same instance is rejected; a distinct instance at an equal
   StartTime/Channel is kept (SequenceId tie).
3. Remove by instance: middle, first, last; removed event keeps last-known
   MeasureNumber (exists — extend if needed).
4. StartTime mutation on an OWNED event repositions it and preserves sort order
   (the new hook).
5. `AddEventsBulk` sorts once and produces the same final order as sequential adds.
6. `EventsChanged` fires once per operation; once total under `DeferEventsChanged`
   across a subtract cascade.
7. `GetEventsInRange` equivalence on random data against a LINQ reference filter.

## 9. Commit plan (each commit builds green, suite ≥ current 2148/2149)

1. **Commit 1 — model swap.** §4.1–§4.3 + §4.4 deletions + the single §7 rewire
   (VelocityAftertouchLane subscribes `EventsChanged` instead of CollectionChanged)
   + §8 tests. The audit found no other consumer needing change (B and D are empty),
   so this is ONE commit. Run the full suite AND a manual studio smoke: generate a
   chant, save an asset, reload it, and confirm the velocity lane's diamonds still
   live-update when a note is added/deleted in the piano roll (the one silent-breakage
   risk).
2. LOOSE_ENDS.md: add an audition row (piano-roll editing + velocity-lane live update
   + studio save/reload behave identically) in the same commit; remove on the user's
   confirmation.

## 10. Explicitly out of scope

- No change to `Measure`/`Composition` structures (measure list is already right).
- No change to the ZyListNode pool files (future playback/analysis engine material).
- No API additions beyond `EventsChanged` / `DeferEventsChanged` / `RepositionEvent`.
- Tier 3 ideas (e.g. per-bar dirty-region rendering) are not part of this plan.

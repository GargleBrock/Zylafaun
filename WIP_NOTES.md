WIP: Tempo / Function Channel Work

Summary of current state
- Added function curve registry to `Composition` (per-channel dictionary of named `IPiecewiseMeteredCurve`).
 - Event: `FunctionCurveChanged` raised from `SetFunctionCurve` / `RemoveFunctionCurve`.
 - Helper: `GetFunctionValue(channelId, name, StartPositionEx)` to evaluate a curve at a metered position.
- Added `FunctionChange.cs` (event args + change type).
- Implemented `Composition.GetTempoAtPosition(StartPositionEx)`:
 - Prefers `tempo` curve on foundation channel (hierarchyLevel ==0).
 - Returns the most recent anchor value at or before the requested position (anchors take precedence).
 - Falls back to any registered `tempo` curve, then to `Composition.Tempo`.
- Added `DualImmutableCollection` constructor overload to seed from `IEnumerable<T>` (deduplicates using set semantics).
- All changes build successfully (local build verified).

Files changed / created
- Modified: `Models/Composition.cs` (curve registry, events, helpers, `GetTempoAtPosition`)
- Modified: `Models/Collections/DualImmutableCollection.cs` (new constructor overload)
- Created: `Models/FunctionChange.cs`

Assumptions & important notes
- `MeteredAnchor.Y` is treated as BPM for the `tempo` channel currently. If anchors use normalized0..1 values, we must add conversion.
- `GetTempoAtPosition` uses a linear scan over anchors; for large anchor lists or high-frequency queries, add binary search or a compiled/sampled mapping.
- No UI wiring yet: piano roll view / tempo lane must subscribe to `FunctionCurveChanged` and refresh when curves change.
- Auto-fit / undo for anchor edits and segment parameter changes not implemented yet.
- Performance playback (ticks?seconds, `GetBpmAtTick`) is deferred to a future `TempoCompiler` / performance layer.

Next prioritized tasks (short-term)
1. Add `IPiecewiseMeteredCurve` change/version token and `Changed` event.
2. Wire `PianoRollViewModel` and `TempoLane` / `FunctionChannelLane` to subscribe to `Composition.FunctionCurveChanged` and per-curve `Changed` events; trigger targeted lane refreshes.
3. Replace linear anchor scan with binary search for `GetTempoAtPosition` (log N lookup).
4. Implement per-segment sample cache API on curves for fast UI rendering (immutable sample arrays + version token).
5. Implement auto-fit behavior for point edits and make it transactional (use `BeginBacktrack` / composition-level edit transaction); push undo actions.
6. Add unit tests covering anchor precedence, GetTempoAtPosition behavior, and FunctionCurveChanged notifications.

Medium-term tasks
- Implement `TempoCompiler` (performance layer) that compiles tempo points+curves into a ticks?seconds mapping and exposes `GetBpmAtTick` / tick?seconds conversions for playback/export.
- Integrate sample cache invalidation with background rebuilds (Task.Run) and Dispatcher marshaling to UI.
- Persistence: ensure Curve DTOs persist canonical parameters (not sample caches).

Quick checklist for committing / saving work before leaving
- Run a build: `dotnet build` (already done locally)
- Commit to WIP branch:
 - `git checkout -b wip/tempo-function-channels`
 - `git add Models/Composition.cs Models/FunctionChange.cs Models/Collections/DualImmutableCollection.cs WIP_NOTES.md`
 - `git commit -m "WIP: function curve registry, FunctionCurveChanged event, GetTempoAtPosition"`
 - `git push -u origin wip/tempo-function-channels`
- If you cannot push, stash: `git stash push -m "WIP: tempo/curve work"` or zip the workspace.

Notes for tomorrow
- Start by implementing the `IPiecewiseMeteredCurve.Changed` event and update `PiecewiseCurve` to raise it when anchors/segments change.
- Then wire the `FunctionCurveChanged` event consumers in the ViewModel and tempo/function lanes so the UI reflects curve edits.

---

## Open Thread: Flexa (Flex) Implementation - Gregorian Chant

**Status:** Deferred. Constraint metadata is in place; behavior is not.

The phrase registries already carry a `Parenthetical` profile usable for a flex
(entry/exit constrained to confinalis..tenor, degrees 2..4 - see
`PhrasePitchProfileRegistry.RegisterBenedicamusProfiles` "Flex Phrase" entry and
the antiphon `Parenthetical` entry). What is **missing** is the actual
implementation of *when* and *how* a flexa is inserted.

Musicologically the flexa is:
- A single descending whole-step (or minor-third, mode-dependent) inflection on
  one accented syllable inside an otherwise straight recitation.
- Inserted **only** when a verse-half is exceptionally long and the singer needs
  a brief breath/inflection point before the mediant cadence.
- Governed by the **cursus / text length**, not by any melodic obligation -
  it is a *text-pacing* decision, not a *centonization* decision.

Implications for where it lives:
- Probably **not** in the centonizer or the phrase profile registry per se.
- More naturally a pre-pass in the recitation/text-pacing layer that decides
  *whether* to insert a flex into a given verse-half before the phrase planner
  ever sees it. The existing Flex Phrase profile would then be *consumed* by
  that pre-pass, not arbitrarily picked by phrase selection.

Open questions to settle before implementing:
1. Where does the cursus / text-length analysis live? (Candidate: a Recitation
   or TextPacing service alongside the chant generator.)
2. What is the threshold for "exceptionally long" - syllable count, accent
   count, or a parameterized rule per genre?
3. Should the flex pitch be derived from the mode (e.g., always tenor to
   tenor-1 stepwise) or from the surrounding profile's exit constraint?
4. Does the flex count as its own phrase component or as an inflection inside
   `StableRecitation` (a sub-event rather than a full phrase)?

Pick this up when text-pacing / recitation work resumes.
- I can implement these changes next if you want—confirm and I will proceed.

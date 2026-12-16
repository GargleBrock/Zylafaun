# Key / Meter / Tempo Change Retrofit Plan

Status: SUPERSEDED (2026-07-04) by `CONTEXT_META_MARKERS_DESIGN.md` — the current design
stores markers as channel events (not `List<IContextEvent>` on `Composition`) and supports
per-voice scope. This file is retained for history only.

## Current State
- `CompositionInitData` stores initial defaults (Title, Creator, Tempo, Meter, Key, Measures, PPQ, AutoFill).
- Composition creation uses these values to build measures and assign an initial meter and tempo.
- Key is stored only as initial display metadata (no change events or transposition logic yet).
- No timeline event types exist for key/meter/tempo/clef changes.
- Channel events (`ZyNote`, `ZyRest`) use absolute ticks and measure numbers; pitch spelling handled separately.

## Guiding Rule
- Early correction (before meaningful event creation) can replace initial key defaults.
- After notes/events exist: add explicit change events; do not mutate `CompositionInitData`.

## Planned Additions
1. Event Types (simple classes or records):
   - `KeyChangeEvent(long Tick, string KeyNote, string ModeName)`
   - `TempoChangeEvent(long Tick, int Bpm)`
   - `MeterChangeEvent(long Tick, int BeatsPerBar, int BeatUnit)`
   - `ClefChangeEvent(long Tick, int ChannelIndex, ClefType NewClef)`
2. Storage:
   - Add `List<IContextEvent>` or separate lists on `Composition`.
   - Maintain sorted insertion by `Tick`.
3. Resolver:
   - `ContextResolver.GetEffectiveContext(long tick)` returns current tempo, meter, key, per-channel clef.
   - Binary search per event list for latest <= tick.
4. Transposition Utility:
   - `PitchTransposer.TransposeRange(Composition comp, int channelIndex, long startTick, long endTick, int semitoneDelta)`.
   - Optionally global transpose; adjust pitch spelling via `SpellingUtil`.
5. UI Hooks:
   - Dialog / palette to insert change events at playhead or selection start.
   - Visual indicators (e.g., vertical markers at change ticks).
6. Serialization:
   - Extend save model with arrays per change type.
   - Backward compatible load: absence of arrays => no changes.
7. Validation:
   - Prevent meter change splitting existing measures without realignment.
   - Warn if transposition pushes pitches outside channel nominal range.
8. Performance:
   - Number of changes expected small; linear lists + binary search acceptable.
   - If large (>10k) consider interval tree / segment map.

## Implementation Order (Minimal Viable)
1. Define change event interfaces and classes.
2. Add lists + add methods to `Composition`.
3. Implement tempo resolver (already partially present with function curves) unified with change events.
4. Add key resolver.
5. Add simple key change insertion UI (menu -> New Key Dialog already present reference point).
6. Optional: transpose existing events when user chooses key replacement with transposition.

## Deferred Items
- Partial measure meter changes with automatic measure splitting.
- Tempo ramps (continuous curves) merging with anchor points.
- Clef changes impacting staff rendering only (no pitch modifications).
- Voice range constraints auto-adjust after transposition.

## Risks / Notes
- Retroactive changes must not invalidate saved event absolute times; tick domain remains stable.
- Ensure any pitch spelling recalculation does not alter stored MIDI pitch values (only display spelling).
- Avoid mutating initial snapshot; keep history chain intact.

## References
- `Models/CompositionInitData.cs` comment block.
- `Models/Theory/KeyTheory.cs` for interval logic.
- `Models/Theory/SpellingUtil.cs` for pitch spelling refresh.

---
Placeholder created on: {{DATE}}. Update this file as implementation progresses.

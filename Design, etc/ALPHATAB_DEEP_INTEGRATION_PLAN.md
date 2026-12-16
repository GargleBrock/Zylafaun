# alphaTab deep integration — plan (playback cursor, per-note color, live piano-roll sync)

**Status: BUILT 2026-09-07 (D298), same day, through P4 on Path A. Audition owed
(LOOSE_ENDS 0ge). His "Carry this as far as you can without my assistance" delegated
the open decisions — resolved to the recommendations (OD1 Path A, OD2-i, OD-M3 without
any model change, OD3 first driver = selection marking; OD4 IN by his word).**

**UPDATE 2026-10-23 (D395): OD1 has moved to PATH B.** The engine host is built
(`ALPHATAB_ENGINE_HOST_PLAN.md`, `Views/Controls/AlphaTabEngineHost`), and the Notation
tab now runs on it: the cursor is drawn by the view from the bounds tables
(`NotationCursorGeometry`, M5b), the external-media player mode and its handler are
gone, the scout is a layout-only measurement on the host, and the overlays share the
host's cell. E5 below is no longer true. L2 is repaired in part: a colour change
repaints one system (`AlphaTabEngineHost.RecolorNotes`), and the engine's partial
update re-lays out only from a changed bar to the end; a content rebuild still lays
out the whole piece once. Everything else below stands as the record of the Path A
build it describes.

## Build record (2026-09-07)

- P0 PASSED against the stock WPF control, offscreen with PNG captures:
  `EnabledExternalMedia` auto-constructs `ExternalMediaSynthOutput`;
  `UpdatePosition(3500)` landed on exactly tick 6720 (7 quarters at 120); the writable
  `api.TickPosition` drive works too; `NoteStyle` colors render; after a mid-position
  `Tracks` reassignment the player re-readies (state falls to Paused) and the cursor
  re-seats on the next position push.
- Two found constraints, both now guarded in `NotationWindow`: (1) assigning `Settings`
  with the player enabled before the control's template applies throws in
  `WpfUiFacade.CreateCursors` — the window defers rendering until after Loaded, at
  idle; (2) `Tab.Tracks` is a dependency property, so re-assigning the SAME Tracks
  reference is a no-change and renders nothing — a style-only refresh (selection
  recolor) must call `Tab.RenderTracks()`.
- OD-M3 resolved with NO model addition: `Composition.Measures` and
  `InputWorkspace.Measures` are ObservableCollections (CollectionChanged covers
  add/insert/remove and the undo restore), every bar replacement raises
  `Measure.PropertyChanged("ChannelBars")`, and `ChannelBar.EventsChanged` covers
  edits — `CompositionChangeRelay` only aggregates them.
- Built: `NotationBuildMap`, `PlaybackPositionFeed` (+ piano-roll per-frame publisher),
  `CompositionChangeRelay`, `NotationNoteColoring`, and the `NotationWindow` wiring
  (cursor ≤30 pushes/s, hidden until first play, frozen on stop, re-seated after every
  re-render; 200 ms rebuild debounce; notehead click → `PianoRollViewModel.SelectedNote`;
  selection marked in ZySplitBorderHighlight teal both ways). 9 new unit tests; suite
  3,503 green.
- P0.5 MEASURED (2026-09-07, offscreen, 2 voices, 4 quarters/bar/voice, shipped
  settings): render time is close to linear in bar count, ~1.3–1.6 ms per bar.
  64 bars: build 3 ms, full render 79 ms, re-render 72 ms. 256 bars: 13/389/335 ms.
  1024 bars: 80/1602/1340 ms. So L2 is real from a few hundred bars up: each edit
  rebuild and each selection recolor pays the full-piece price. The repair is the
  user's own technique (his 2026-09-07 statement: paginate to the screen, render only
  what needs display plus a page each side) — the builder already takes an ordered
  measure list, so a window is a sub-range; the paging slice's work is the window
  policy (follow scroll and cursor), the scrollbar (slice-local vs whole-piece), a
  bar-number offset for slices (alphaTab support to be checked), and window swaps
  during playback (the cursor already re-seats after re-renders). Not built —
  awaiting his word on the two choices (build now vs when a piece hurts; scrollbar
  behavior).
- D299 BUILT the same day (the static-page playback display, page-turn variant): the
  playback display is a page of whole systems; pagination is discovered by rendering
  measure runs on a hidden scout control (player off, same settings signature as the
  page, so layouts match) and cutting at the last whole system fitting the height
  (`NotationPageMap.CutPage`, unit-tested); alphaTab's bar numbers are hidden on pages
  (a slice would number from 1 — no offset exists) and the true numbers drawn onto an
  overlay canvas from the bounds tables; positions push relative to the page's first
  bar. Verified offscreen: page entry, a turn to "bars 14–24 of 24" with true numbers
  14/21 and the cursor on bar 21, a cached jump back, selection and edits persisting
  across page renders. TWO more found constraints, both guarded: alphaTab's worker maps
  finished bounds onto the renderer's CURRENT score by index, so a SHORTER score
  assigned mid-render throws inside the worker (`BoundsLookup.FromJson`) — renders on
  the visible control are serialized (busy flag + pending queue), Settings are only
  reassigned when materially changed, and when both change the score is assigned first;
  the same ordering guards the scout. The zip variant is ISS-231 (engine-host
  dependent); the whole-score view when nothing plays keeps the full-render edit cost
  (L2 residual) — the page model absorbs it during playback only.
- EIGHTH item (his 2026-09-08 fourth report: intermittent misses, cross-STAFF
  selections, accidentals never selecting): the previous repair still obtained the
  beat from alphaTab's `GetBeatAtPos`, whose within-system search runs on X alone
  (`MasterBarBounds.FindBeatAtPos(double x)` — decompiled), so staff identity was
  luck and accidental-region clicks fell between beats. Click resolution no longer
  uses any alphaTab lookup: `NotationClickTarget.Resolve` walks the bounds tree
  (system → masterbar → staff bar → beat → note) and picks the nearest notehead
  center to the click with Y counted, within `MaxReach` = 24 px (unit-tested,
  including the cross-staff case). Also his literal order applied: the WHOLE-note
  marker mask shifts +1 px right (`BravuraGlyphs.NoteheadGeometry`).
- SEVENTH item (his 2026-09-08 look ruling: the ring marker "looks like a cluge"):
  the selection marker is now the REAL notehead glyph in teal — Bravura extracted at
  first use from the alphaTab assembly's embedded resource
  (`AlphaTab.Platform.Skia.Bravura.otf`, SIL OFL) into `bin\Fonts\`, the
  duration-correct SMuFL glyph built as geometry (`BravuraGlyphs.NoteheadGeometry`)
  and fitted exactly onto `NoteHeadBounds`. Hollow heads keep their holes; still
  overlay-drawn, so a click still renders nothing. The ring survives only as the
  fallback when the font cannot load. The accidental stays black (head-only marking;
  tinting the accidental would need its bounds, which the tables do not carry).
- SIXTH found item (his third 2026-09-08 report: a C♯ never selects):
  `BeatBounds.FindNoteAtPos` is an exact rectangle test on `NoteHeadBounds` — no
  tolerance, and an accidental glyph lies wholly outside it. Repair: the click unit is
  now the BEAT (`api.BeatMouseDown` + the control-level preview point, since the beat
  event carries no coordinates); `NotationClickTarget.Nearest` picks the beat's note
  nearest the click by notehead-center distance (unit-tested). A direct head hit still
  wins; a rest selects nothing; each click logs one Inspector line.
- FIFTH found item (his second 2026-09-08 report: clicks dead for 5–10 s after
  several selections): selection marking as an ENGRAVED color means one full
  re-render per click (L2 price at click frequency), and the serialized renders
  queue behind each other. Repair: the selection marker is now drawn on an overlay
  canvas from the bounds tables (like the true bar numbers), repositioned on render
  finished and on the control's inner scroll — a click renders nothing at all.
  `NotationNoteColoring` (engraved color through the map) stays as the mechanism for
  STANDING color drivers applied once per render (OD3's future options), no longer
  for selection.
- FOURTH found constraint (his first audition, 2026-09-08, crashed the app): alphaTab
  1.8.3's `_onBeatMouseDown` sets `_selectionStart` with a null `_selectionEnd` on any
  beat press when `EnableUserInteraction` is on; if mouse-up cannot clear it (the tick
  cache not yet loaded — his case, before any Play), the next completed render's
  `_onPostRenderFinished` dereferences the null `_selectionEnd.Beat` and the app dies
  (verified by decompile of the shipped DLL and his startup-log stack). Cure:
  `EnableUserInteraction = false` — the decompiled click pipeline raises NoteMouseDown
  unconditionally, so notehead selection keeps working; the flag's only other effects
  (alphaTab's click-seek, drag range selection) were never wanted here.
  composition (scratchpad `NotHarness`, headless recipe): A no cursor before first
  play; B cursor shading bar 2 with the beat line at the pushed position; C a bar-4
  edit self-re-rendered with the cursor re-seated; D the VM-selected note engraved
  teal. Unverified without him: a real mouse click (the handler is three lines over
  spike-verified events), auto-scroll on long scores, cursor look on the black ground,
  re-render latency on a long piece (L2), scroll-position behavior across rebuilds.

All package facts below were verified 2026-09-07 against the 1.8.3 packages in the local
NuGet cache (`alphatab\1.8.3\lib\netstandard2.0\AlphaTab.xml`,
`alphatab.windows\1.8.3\lib\net8.0-windows7.0\AlphaTab.Windows.xml`); all code facts
against the current tree (head fb854c9c).

## Goal

Three capabilities on the existing notation window (`Views/NotationWindow.xaml(.cs)`):

- G1. A playback cursor that moves along the notation while the app plays, positioned by
  the app's own playback clock. alphaTab stays silent — the app owns audio (unchanged).
- G2. Per-note coloring under program control: any notated note, any color, changeable at
  run time (selection marking, voice coloring, role coloring — whichever drivers are
  chosen in OD3; this plan builds the mechanism).
- G3. The notation re-renders by itself when the piano roll's content changes — no
  reopen, no button.

## What exists now

- E1. `NotationWindow` hosts the stock `<wpf:AlphaTab>` control; content arrives once via
  `LoadFromPianoRoll(vm)` (composition mode or asset mode, the standing gate); Size/Gray/
  invert lane; player off; metric material only.
- E2. `Services/Notation/CompositionToAlphaTab.Build(measures, channelIndices, title,
  nameOf)` builds the alphaTab `Score` directly. It keeps NO record of which `ZyNote`
  produced which alphaTab `Note` — nothing needed one until now.
- E3. The playback clock lives in the piano roll: `PlaybackNoteScheduler.CurrentTicks`
  (PPQ ticks, audio-derived), read once per displayed frame in
  `PianoRollView.OnPlaybackFrameRendering` (hooked to `CompositionTarget.Rendering`),
  with a frame-smoothed visual clock pulled ~8 %/frame toward the audio clock
  (`Views/PianoRollView.xaml.cs` ~4357–4410). No object outside that view can read the
  position today.
- E4. Content-change notification: `ChannelBar.EventsChanged` — one coarse event per
  completed edit operation per bar, batch-deferred via `DeferEventsChanged`
  (`Models/ChannelBar.cs:88`). There is NO composition-level structural event (add/remove
  measure or channel, undo-snapshot restore) — `Composition` exposes only
  `FunctionCurveChanged`, `PropertyChanged`, `SheafSelectionChanged`.
- E5. The parked engine-host plan (`Design, etc\ALPHATAB_ENGINE_HOST_PLAN.md`) stands:
  parked 2026-08-05, not near-term, do not start unasked. This plan does NOT reopen it;
  see OD1.

## Package facts (verified 2026-09-07, decisive for the design)

- F1. The WPF control exposes `Api` — the full `AlphaTabApiBase` surface — plus three
  cursor brushes: `BarCursorFill`, `BeatCursorFill`, `SelectionFill`. The control carries
  a complete built-in cursor implementation.
- F2. External-position player mode exists in the core package:
  `PlayerMode.EnabledExternalMedia`, `IExternalMediaHandler` (`Play`, `Pause`,
  `SeekTo(ms)`, `BackingTrackDuration`, `PlaybackRate`, `MasterVolume`) and
  `IExternalMediaSynthOutput.UpdatePosition(ms)`. This is the mode in which an outside
  audio owner pushes the position and alphaTab runs its cursor, active-beat highlight,
  and auto-scroll machinery from it. Api events `PlayedBeatChanged` and
  `ActiveBeatsChanged` report what the cursor reaches.
- F3. `AlphaTab.Midi.MidiTickLookup`: tick → beat (`FindBeat`, `GetBeatStart`,
  next-beat + cursor-mode results).
- F4. `AlphaTab.Rendering.Utils.BoundsLookup` → `BeatBounds` (`VisualBounds`,
  `RealBounds`, `OnNotesX`, `Notes`) → `NoteBounds` (`NoteHeadBounds`);
  `CoreSettings.IncludeNoteBounds` turns per-note bounds on.
- F5. Style API at the model level: `NoteStyle`/`BeatStyle` are `ElementStyle`s whose
  `Colors` dictionary is keyed by sub-element (`NoteSubElement.StandardNotationNoteHead`,
  `.StandardNotationAccidentals`, `.StandardNotationEffects`, …). Colors are read at
  render time — changing them requires a re-render, and gives true engraved color
  (notehead, accidental), not an overlay.
- F6. `BeatMouseDown` / `NoteMouseDown` events exist on the Api (relevant only to OD4).

## OD1 — the one structural decision (HIS): which rendering host provides the cursor

**Path A — stock control, alphaTab's own cursor machinery (recommended).**
Keep `<wpf:AlphaTab>`. Set `Settings.Player.PlayerMode = EnabledExternalMedia`. The app
implements `IExternalMediaHandler` as a display-only implementation (the app remains the
transport master; alphaTab never controls audio). During playback, once per displayed
frame, convert the app's position to the score's timeline and call
`UpdatePosition(ms)`; alphaTab places and animates the beat cursor and bar cursor,
highlights the active beats, and auto-scrolls. Cursor look = the three brushes (F1).

- Cost: no new rendering host; the work is the common machinery M1–M4 plus wiring.
- Risk (all Phase-0 items): whether the .NET control actually constructs the
  external-media output in this mode and exposes it (`Api.Player.Output as
  IExternalMediaSynthOutput`); whether the cursor runs under `Tracks`-assignment
  rendering; what a mid-playback re-render does to cursor and scroll position.

**Path B — engine host first (the parked plan), cursor and highlights drawn by us.**
Build `ALPHATAB_ENGINE_HOST_PLAN.md` (2–3 sessions), then draw our own overlay above the
tiles: cursor X interpolated between beat onsets via the M1 map + `BoundsLookup`;
transient playback highlighting as overlay rectangles over `NoteHeadBounds` (no
re-render per flash); durable colors still via the style API + re-render.

- Cost: 2–3 sessions before the first cursor moves, plus re-implementing cursor motion
  and auto-scroll ourselves.
- Gain: full ownership of scroll preservation and overlay effects; delivers the
  "surfaces without its chrome" goal he named on 2026-08-05.

**Recommendation: Path A.** He parked the engine host as not near-term; Path A needs
none of it; and nothing built for A is discarded if B is built later — the score
building, identity map, position feed, and color service all carry over, only the
cursor-drawing half changes.

## Common machinery (needed on either path)

### M1. Identity bridge — the builder output map

`CompositionToAlphaTab.Build` gains an optional output object (working name
`NotationBuildMap`):

- M1a. alphaTab `Note` → source `ZyNote`, and the reverse `ZyNote` → LIST of alphaTab
  `Note`s. The list matters: a tied chain is several notated Notes but playback merges
  it into one sounding note (`ScheduledPlaybackService.MergeTiedSegments`), so lighting
  a sounding note must light every notated segment.
- M1b. Per `Beat`: absolute onset in chronons and in alphaTab ticks. Per `MasterBar`:
  start chronon.
- M1c. Position conversion chain: app playback ticks (PPQ; the scheduler's domain) →
  chronons → alphaTab ticks (both sides are exact notated-duration arithmetic; one fixed
  ratio, verified in Phase 0 against a known piece) → milliseconds on the score's
  timeline for `UpdatePosition` (Path A), or → X by interpolation between beat bounds
  (Path B). The app's tempo curve never enters this chain — position is pushed by tick,
  so the cursor is on the correct beat whatever tempo the audio actually took.

### M2. Playback position feed — OD2 (placement is his call; alternatives below)

Today only `PianoRollView` can read the clock (E3). The notation cursor needs the same
per-frame position. Two placements:

- OD2-i (recommended): a small `PlaybackPositionFeed` publisher in `Services/Playback`
  carrying {playing yes/no, tick, ticks-per-quarter, source mode (composition/asset)}.
  The piano roll's existing per-frame handler pushes into it; any listener subscribes
  (the notation window first; the D78 test passes — a caller with no window could
  publish or listen; D78 = operations of consequence live in the model or a service,
  the view calls them, see RULINGS.md).
- OD2-ii: the notation window reads `PlaybackNoteScheduler` directly through a shared
  reference. Fewer parts, but it binds the notation window to the piano roll view's
  private scheduler lifetime, and any second playback origin would not feed it.

### M3. Rebuild-on-change pipeline (G3)

- M3a. Subscribe: composition mode — every `ChannelBar.EventsChanged` in the loaded
  composition; asset mode — the `InputWorkspace` equivalent. Structural changes
  (add/remove measure or channel, undo-snapshot restore) have NO event today (E4);
  the choice of repair is open decision **OD-M3**: either (i) add one coarse composition-level
  content-changed aggregation event to `Composition` (small model addition), or
  (ii) the notation window re-walks and re-hooks its per-bar subscriptions on every
  rebuild and additionally polls structure identity on a slow tick. (i) is recommended
  and is the only model-shape touch in this plan.
- M3b. Debounce: rebuild ~200 ms after the last change event (the model already batches
  to one event per completed operation).
- M3c. A rebuild = `Build()` with a fresh M1 map + reapply the standing color map (M4)
  + re-render + restore the view position (and cursor state, if playing).

### M4. Color service (G2)

- M4a. Mechanism: a standing color map, ZyNote → color. Applying it = writing
  `NoteStyle.Colors` (notehead + accidental sub-elements at minimum) on every mapped
  alphaTab Note via M1, then one re-render. Clearing = removing the styles + re-render.
  Reapplied automatically at every rebuild (M3c).
- M4b. Placement (D78): the map and its set/clear operations live on a service-level
  object; the window only applies it at render time.
- M4c. What DRIVES the colors is OD3 — this plan builds the mechanism and one driver of
  his choice.

### M5. Cursor drive (path-specific, small once M1+M2 exist)

- M5a. Path A: implement the handler; on the piano roll starting/stopping
  playback, put alphaTab's player state in/out of "playing" so the cursor appears and
  hides; per frame push `UpdatePosition(M1c ms)`. Milliseconds are computed from the
  tick through the score's flat tempo; if the score ever carries tempo automation, the
  conversion switches to `MidiTickLookup` (F3).
- M5b. Path B: per frame — tick → current + next beat onset (binary search in the M1
  map) → X interpolation via `BoundsLookup` → move an overlay line; auto-scroll is ours.
- M5c. Gate: the cursor runs only when the notation window is showing the same content
  that is playing (same mode, same source), else it stays hidden.

## Phases and estimate

- P0. Spike on Path A's unknowns (½ session, first): hardcoded score in the existing
  window; `EnabledExternalMedia`; a fake clock pushing `UpdatePosition`; verify cursor
  draws/animates/auto-scrolls in the WPF control; verify `NoteStyle` color renders;
  verify mid-"playback" `Tracks` re-assignment behavior (cursor + scroll). **GATE: if
  the control's external-media cursor path proves absent or broken in .NET, stop and
  re-decide OD1 — Path B becomes the cursor path.**
- P0.5. Measurements (same session): rebuild+re-render time on his largest current
  piece (bounds L2); chronon↔tick ratio check (M1c).
- P1. Identity bridge + position feed (1 session): M1, M2 (per OD2), piano-roll
  publisher, conversions.
- P2. Live cursor end-to-end (½–1 session): M5a, start/stop sync, mid-piece start,
  asset-mode clock.
- P3. Rebuild-on-change (1 session): M3 (per OD-M3), view-position restore, color
  reapply.
- P4. Color service + the OD3 driver (½–1 session).

Total Path A: ~3½–4½ sessions. Path B: add the parked plan's 2–3 sessions, and P2
becomes overlay drawing (+½ session). Help (`Help/Content/notation.md`) and tooltips
updated in the same commits as the surfaces they describe, per the house rules.

## LIMITATIONS

- L1. Metric material only, unchanged: the cursor cannot run on a-metric (Solesmes)
  content because alphaTab cannot notate it at all (standing boundary). A
  window-level repair — a second, non-alphaTab surface of our own construction — is
  deferred as OD5 (tracked ISS-230).
- L2. Every content change and every color change re-renders the whole score — alphaTab
  has no partial re-render. Latency grows with piece length and is unknown until P0.5
  measures it. If a long piece proves slow, the repair (rendering only the measures
  near the view) is a separate later slice, not in this estimate.
- L3. Cursor continuity across a mid-playback re-render is unknown until P0 (Path A);
  worst case the cursor disappears for one frame and re-seats at the next position push.
- L4. The M1 map is discarded and rebuilt with each rebuild; nothing may cache alphaTab model references
  across edits.
- L5. Path A's cursor is alphaTab's: beat-resolution, with alphaTab's animation between
  beats — not a sample-accurate time ruler. The piano roll playhead remains the precise
  surface.
- L6. Under a strong tempo curve the cursor lands correctly ON each beat but its glide
  WITHIN a beat assumes the score's flat tempo, so intra-beat motion can be slightly
  uneven. Beat placement is never wrong (M1c).
- L7. Color applies to engraved sub-elements (notehead, accidental, …). A beam or stem
  shared by differently-colored notes is drawn once by alphaTab in one color; which
  color wins is alphaTab's choice (observed in P0).
- L8. Nothing here adds pointer interaction on the notation (no click-to-seek, no
  click-to-select) — see OD4.

## Open decisions (all his, before or during the build)

- OD1. Path A (stock control + alphaTab cursor; recommended) or Path B (engine host
  first + our overlay). Section OD1 above has the tradeoffs.
- OD2. Position-feed placement: (i) `PlaybackPositionFeed` service (recommended) or
  (ii) direct scheduler read. Section M2.
- OD3. The first color DRIVER (the mechanism is M4 regardless): (i) voice/channel
  colors matching the piano roll's channel colors; (ii) selection sync — notes selected
  in the piano roll show marked in the notation; (iii) a playback trail — already-sounded
  notes keep a tint; (iv) mechanism only — colors arrive with future features (e.g. the
  note-role/provenance world, D124 = provenance frozen into the composition, see
  RULINGS.md). Any combination; each is its own slice of P4.
- OD-M3. Structural-change notification: (i) add one coarse content-changed event to
  `Composition` (recommended; the only model-shape addition in this plan) or (ii)
  re-hook per-bar subscriptions on every rebuild plus a slow structure poll. Section M3a.
- OD4. RESOLVED BY HIM 2026-09-07 (D298): note-click selection is IN scope. Clicking a
  notehead makes that note the app's selected note (`PianoRollViewModel.SelectedNote` —
  the selection the piano roll and Navigator share), and the selection is marked in the
  notation by the color service. First slice: one note per click, no additive modifier,
  no preview sound (the playhead-nearest selection's behavior, not the lane click's).
  Click-to-seek stays OUT.
- OD5 (DEFERRED 2026-09-07 at his word; tracked as ISS-230, Priority: Low). An
  overlaid non-alphaTab surface for a-metric channels, repairing L1 at the window
  level. Whole-piece a-metric: our surface alone, no alphaTab, exact cursor. Mixed
  piece placements: (i) a docked lane above/below the alphaTab area — requires the
  horizontal layout so X is monotonic in time; (ii) enlarged inter-system spacing
  with our staff segments drawn into the gaps — the page layout survives, each gap's
  time span known from the bounds tables; (iii) a placeholder spacer track painted
  over — not recommended. Time alignment: a-metric events take X by interpolation
  between engraved metric beat onsets (exact at anchors, approximate between them —
  a simplification that is his to accept or refuse). An overlay is ordinary drawing
  under Path B and requires reaching the stock control's internal ScrollViewer under
  Path A — a genuine weight on OD1.

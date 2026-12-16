# ChronLines, Markers & Context — Design

Status: DESIGN AGREED, EVOLVING. This doc supersedes the earlier *marker-only* framing (and
`KEY_CHANGE_RETROFIT_PLAN.md`). The model now rests on three layers — **chronon → ChronLine →
marker/barline** — with classification carried by **DataTags**.

**Built so far.** Type skeleton in `Models/Markers/` (2026-07-04). Channel-marker **model commit**
landed 2026-07-05 (`ChannelBar_Voice.AddEvent` marker branch), and placement was **redirected to the
active document** the same day (§7): `MarkerPlacement.PlaceMarker` (document-agnostic, over a measure
list) now serves both the live `Composition` (composition mode) and the asset `InputWorkspace`, and the
crosshair-click computes the chronon render-consistently so it works in **composition mode**.

**ChronLine / DataTags type layer BUILT 2026-07-05.** `MarkerEvent` recast into the `ChronLine` base
(adds `Level`, `Origin`, `Tags`); `DataTagSet` (tag-name→object; shared-singleton **and** owned) with
`DataTagKeys`; load-bearing classification objects `IReadingRole`/`ReadingRole` and
`IScoreVisibility`/`ScoreVisibility` (+ the `ScoreColor` token) **replace** the removed `MarkerDomain`
enum; each concrete kind declares its `role` + `score-visibility` tags in its constructor; "Performance"
is renamed **structurally-expressive**; mapping **(A)** is wired (all nine kinds score-visible; bright green since 2026-12-14).
`PointMarker`/`SpanMarker` now derive from `ChronLine`; `OverlapPolicy` kept as the typed per-kind
property (the DataTag exemplar). Verified by `MarkerStorageTests` (12 green). *Live WPF click-to-place is
user-tested; the model path is covered.*

**MarkerLane rendering CORE BUILT 2026-07-05.** The existing top marker band (`MarkerLaneCanvas`, the
white 16px row that carries the magenta playhead grip) is split at y=8: the grip keeps the bottom half,
a new `MarkerTrianglesCanvas` fills the top half. `DrawMarkerTriangles()` (wired into `DrawLaneBars()`,
the single render hook) draws a downward triangle per active-document `ChronLine` at its chronon-x,
filled by its `score-visibility` DataTag — bright green (score-visible; yellow until 2026-12-14) / sky blue (meta), with a thin dark
outline for legibility on white. All channels' markers show (the unfocused state). *Rendering only, and
NOT visually verified from the agent shell — user must eyeball it.*

**Not built:** the MarkerLane **interaction** layer (Alt-click focus + dimming, hover-greys-the-other-
half, overlap right-click dropdown, click-select, arrow-key nav, the `[Edit]`/`[Delete]` quick-info
lane); master/root storage; serialization; and the ChronLine `Level`/`Origin`/derived-barline
**machinery** (the properties exist with sensible defaults; the regenerate-from-meter logic is not built).

---

## 1. The model: chronon → ChronLine → marker / barline

### Chronon — the neutral time substrate
Time is measured in **absolute chronons**: a single, grid-free axis fine enough to represent any
rational subdivision exactly. It is **not a rhythm** and confers **no dominance** on any layer — it is
the common pulse (density referent) taken to the limit. An event's *ground truth* position is its
`AbsoluteStartTime`; a measure + within-measure offset is a **derived bucket** over the current grid,
never the event's identity. Polyrhythm (3-against-4), polymetre (different barlines per voice), and
a-metric music are all *interpretations layered over one shared chronon axis*, not different storages.

### ChronLine — the general positional division
A **ChronLine** is a distinguished instant on the chronon axis — a vertical cut across the timeline.
It is the general case; a barline is a special case. A ChronLine separates **position** (neutral) from
**structural claim** (optional, typed). Properties:

- **position** — a chronon (`AbsoluteStartTime`).
- **scope** — `master` (root) vs `voice`. The scope *is* the structural level it operates at: a
  master ChronLine is a shared reference across the score; a voice ChronLine divides one lane.
- **level** — a coarse/fine rank (e.g. beat · measure · phrase/section). Barlines are the
  measure-level ChronLines in metric music; the chant *divisiones* (quarter/half/full-bar breath
  divisions) are this same level ladder without metric content.
- **origin** — `derived` (regenerated from a meter) vs `authored` (placed/imported by hand). This
  distinction is **load-bearing**: a meter change must move derived barlines but must not disturb
  authored lines, and only authored lines are hand-editable. Keep it explicit.

A ChronLine is neutral by itself. What it *means* is carried by **DataTags** (§3).

### Barline = a metric ChronLine
A **barline** is a ChronLine whose *level* is measure and whose DataTags include a metric one. Barlines
therefore **fold into this system** rather than being a hard-coded global grid primitive. A barline
"can't help but imply a structure on its content" — that structure is exactly the metric DataTag; strip
it and you have a neutral ChronLine again.

### Marker = a ChronLine carrying content
- **Point marker** — a single ChronLine carrying content (time sig, key, tempo, clef).
- **Span marker** — **two linked ChronLines** (an open and a close endpoint) sharing a span-id; the
  span's content-tags are shared across the pair. Extent is implicit (the distance between endpoints),
  so each endpoint is itself durationless.

### A-metric, polyrhythm, polymetre — no forced master barline
Because the substrate is neutral, the model represents both figure-ground music (a clear governing
tactus) and genuinely co-equal polyrhythm (a shared *counting* reference that dominates no one). A
**master ChronLine can assert position without asserting accent**, which is the escape hatch: perceived
dominance (which "differs by listener and shifts over time") is never written into the data. Per-voice
barlines = voice-scoped metric ChronLines. The one invariant that keeps this open: **anchor everything
to the chronon, and route every "which bar / where in the bar" question through a voice-aware
meter/barline resolver** (§8). When true polymetre arrives it changes that resolver's body, not stored
events.

---

## 2. Storage — markers are `ChannelEvent`s, inline in the channel stream

A marker/ChronLine lives **inline in the channel's event stream**, score-native, exactly where a note
would (as in MusicXML `<attributes>`, MIDI meta-events, AlphaTab bar attributes). Per-voice channels
then give per-voice scope for free.

- Kind hangs on `ChannelEvent.EventType`.
- Every marker is **durationless** in storage (point = open-ended; span endpoint = implicit extent).
  `NormalizeEvents` exempts `is MarkerEvent` from the zero-duration sweep and boundary clamp.
- `ChannelBar_Voice.AddEvent` routes any `MarkerEvent` straight to base storage — past the
  note/rest guard, past the zero-duration drop, past `SubtractIncomingRangeFromExisting` (a marker
  **coexists** with the notes it annotates; it never displaces them). **[BUILT 2026-07-05]**

---

## 3. DataTags — the classification mechanism

Replaces the fixed `MarkerDomain` enum with a general, open-ended mechanism.

- **Shape:** a host carries a **map from tag-name → object**. The value is a full object (data +
  behaviour + how it renders), not a scalar. `color-category` doesn't map to the string `"yellow"`; it
  maps to a *ScoreVisibility* object that knows its brush, its meaning, and whether composition mode
  consumes it.
- **Scope:** completely general — DataTags attach to **anything** (markers, ChronLines, notes,
  channels, tree nodes), not just markers.
- **Both storage modes, by design:** a tag-object may be a **shared stateless singleton** (pure
  classifications — score-visibility, role, overlap policy — one instance referenced by all; serializes
  as an id/reference) **or** a **per-instance owned** object (instance-specific data; serializes by
  value). We need both.
- **Precedent:** this generalizes the existing `OverlapPolicy` pattern — `SpanMarker.Policy` already
  maps a span kind to a shared, stateless, behavioural object (Nestable / Overlapping / Exclusive with
  real predicates). DataTags widens that one fixed aspect into an open set.
- **Reliable core (the discipline):** the general map can only expose values as a base type. The tags
  that **drive behaviour** — the one that picks the color, the one that says "composition mode reads
  this" — are load-bearing, so their objects must implement a **known interface** (e.g.
  `IScoreVisibility`, an `IReadingRole`) so consumers can actually use them. General bag, reliable core.
  (Same discipline as ChronLine `derived` vs `authored`: distinctions that *do* something must not
  dissolve into the general soup.)

**Extensibility payoff:** a new classification is a new tag-name + a new object type, dropped in — no
edit to a central enum, and the behaviour travels with the tag.

---

## 4. Classification & color — mapping (A)

The two axes that used to collide are now **two independent DataTags**:

- **`role`** (what it does / who consumes it) — drives per-mode consumption. Values:
  - **notation** — changes the notated/sounding reading (`MetricChronons`); **read in composition
    mode**. Meter, key, clef, tuplet, 8va.
  - **structurally-expressive** — shapes performed rendering / structural expression (dynamics,
    articulation, pacing, harmonic aggregation); read in performance mode when built. Tempo, slur,
    hairpin, pedal. *(Renamed from "Performance": these are not divorced from the composition's
    structure — tempo/hairpin/pedal are root/global-structural, slur is phrase-structural, and even
    pedal is structural because sustain converts a melodic reading into a harmonic one. The scope a
    marker lives at is the structural level it acts on.)*
  - **meta** — read by neither mode; information *about* the composition. Structural/form markers,
    imported surface features, generator-parsing markers (none built yet).
- **`score-visibility`** (engraved or meta) — drives the **MarkerLane triangle color**. Decision **(A),
  the engraved-symbol test**: *"would a musician see this mark in printed notation?"*
  - **score-visible → BRIGHT GREEN** (D550 first amendment, 2026-12-14; yellow until then). All nine current kinds (notation + structurally-expressive) are
    engraved, so **all are bright green**. Yellow is the edit span's alone.
  - **meta → SKY BLUE.** Reserved for the true system/analytical/structural markers; the first in
    a composition's own channels is the section start (D551, below the table).

| Kind (current) | `role` | `score-visibility` → color |
|---|---|---|
| Time signature, Key, Clef, Tuplet, 8va | notation | score-visible → **bright green** |
| Tempo, Slur, Hairpin, Pedal | structurally-expressive | score-visible → **bright green** |
| Section start (`ZySectionStart`, D551) — where a section or subsection of the Sketch begins | meta | meta → **sky blue** |
| *(future)* other structural / analytical / imported | meta | meta → **sky blue** |

**Section start — BUILT 2026-11-26 (D551).** The first structural meta kind in a composition's
own channels: a point context marker in the root (Foundation) channel at the first bar of every
leaf of the Sketch (`Measure.SketchLeafId`, D544), carrying the members in force from there
(names, ids, kinds — division / section / subsection) and how many of them begin there.
Derived (`ChronOrigin.Derived`), kept in step by `Services/Editing/SectionStartMarkers.Refresh`
(the Sketch after each change; the piano roll before it draws a composition), never written to
the file. The piano roll draws its bar line blue (`NoteChannelLane.SectionStartLineBrush`, the
meta sky blue) in the note lanes and the lanes above them; the marker lane shows its triangle
and names it, and refuses to edit or delete it.

**The colour code (D550 and its first amendment, 2026-12-14):** yellow is kept for the edit span; the
context markers (clef, key signature, time signature and the other engraved kinds) are bright green;
a blue triangle stands at the beginning of each section, and the bar line there is blue as
well — built as the section start above, in the meta sky blue. Every triangle is isosceles,
point down, about 41 degrees at the point (6 pixels wide over 8). Where a section start shares
its place with a bright green marker, the section start lies under it; the selected marker is drawn
over every other. A section always ends at a bar line (D544: every leaf holds whole bars).

**Elision — SPECIFIED, NOT BUILT (D550).** His words: "Elisions will be a special category of
section which contains the segue between two sections. We have yet to deal with them. They just
need to be part of the specification." An elision is therefore a SECTION in its own right, of a
special category, holding the passage that carries one section into the next; how it is made
in the Sketch, how its bars are counted and how it is marked in the roll are still to be
settled. To reconcile when it is dealt with: the counterpoint generator already says that a
boundary between two points of imitation ELIDES when the next point enters as the last one
closes, with no breath (ruling C72, `FormPointPlan.ElidesIntoNext`): there the elision is a
property of a boundary, here it is a section (one term, one meaning).

---

## 5. Scope — master / root vs voice, nearest-override resolution

- **Master = the root's data lane** — the Foundation channel (`HierarchyLevel 0`,
  `Composition.GetFoundationChannel()`): the global abstractions every voice inherits (tempo, global
  key, global meter). Today it holds **only tempo, as a function curve**, so it has **no event bars**
  (§10 open item).
- **Per-voice** = the voice's own channel — overrides master for that voice (polytonal key, per-voice
  meter/clef).
- **Resolution** for (voice V, kind K) at position P: nearest governing ChronLine in V's own stream,
  else fall back to the master. Tree direction: nearest-**ancestor** override (root is the shared
  default; an override higher in a voice's branch wins for that branch).

---

## 6. The MarkerLane — piano-roll rendering & editing

**Composition mode is the only mode in scope right now.** The MarkerLane is where the user edits
surface/structural features imported from outside the system or authored by hand.

### Layout
- **Split the top cursor-grip band in half.** Bottom half stays the grip lane (it now tops off at the
  base of the grip triangle); the top half is the new **`MarkerLane`**. The divider between them is
  **invisible** (no border). Both hold same-size, same-proportion triangles.
- **Invisible-divider disambiguation:** whichever of the two stacked lanes is **not** under the pointer
  turns **medium grey** (hover reveals the seam without drawing it).

### Contents & color
- Triangles, colored by the `score-visibility` DataTag: **bright green** (score-visible) / **sky blue**
  (meta) — §4.

### Focus (channel mode)
- **Alt-click a note** → the other channels **dim substantially** → channel mode.
- A focused channel's MarkerLane shows **its own markers plus every master (inherited) marker that
  applies to it**.
- Unfocused: **all** channels' markers **and** the master's, piled together at their positions.

### Selection & navigation
- Click a single triangle to select it.
- **Overlap:** right-click any of a stack of overlapping markers → a **dropdown** describes each and
  lets you pick one.
- Once a marker is selected, **Left/Right arrow keys** move the selection **chronologically** through
  the currently-shown markers (respecting the focus filter).

### Marker edit mode (the quick-info lane)
- Selecting a marker opens a **new lane** beneath the grip/marker band, **pushing everything else
  down** (including the piano roll) **except the vertical dialog-access lane**.
- The info lane shows: **marker name**, a **function description**, and on the far right **`[Edit]`**
  then **`[Delete]`**.
  - `[Edit]` opens a **small per-kind value dialog** (DialogLite) — this is where a marker's *value* is
    set (4/4 vs 3/4, D minor, ♩=120, tuplet ratio, etc.). Default interaction stays read-and-maybe-
    delete; no dialog opens on a plain selection.
- **Exit:** a click **outside** the marker lane, the info lane, **and** any open marker dialog
  deselects, closes the info lane, and pushes everything back up.

### Deletion (both paths warn)
- The info-lane **`[Delete]` button** and the **Delete key** on a selected marker **both** raise a
  warning via the **custom message box** before removing it.

### Tuplets — gesture-created, not hand-placed
Tuplets are a **special case**: the MarkerLane **renders, selects, and deletes** their span endpoints
but never *creates* them. Creation flow: select a note → **tuplet key** on the note keypad page → the
keypad flips to **number entry** → type the count → **keypad Enter** (return glyph) → the note's span
(offset + length) divides into that many **repercussions**. Delete a tuplet by selecting **all notes in
the group** and deleting, **or** selecting either the **begin/end endpoint** in the MarkerLane and
deleting it.

### v1 boundary
**Point markers (hand-placed) + tuplet span endpoints (gesture-created).** The other spans (slur,
hairpin, pedal, 8va) are structurally-expressive and score-visible, but their hand-placement is
**deferred** — only their eventual rendering matters here, not v1 creation.

---

## 7. Placement — target the ACTIVE DOCUMENT (structural fix)

A marker belongs to **the document the piano roll currently holds**, identified by the mode setting
(Composition vs Asset — both are voice-channel documents that hold `Measure`s of `ChannelBar_Voice`).
Placement must **resolve the active document and write there**, not hard-code one surface. The crosshair
gesture already appears in composition mode; only the chronon computation and the store were coupled to
the asset workspace. The fix: one placement path that (a) reads the active document from the mode, (b)
computes the chronon from that document's geometry, (c) finds the measure and channel bar, and (d)
`AddEvent`s the marker — a document-agnostic helper over a measure list, not an `InputWorkspace` method.
Chronon-anchoring is the ground truth; the measure bucket is derived. **[BUILT 2026-07-05]**
`MarkerPlacement.PlaceMarker(measures, absChronon, marker, channel)` is the shared placer;
`PlaceChannelMarkerAt` resolves the active document's measures (asset workspace in asset mode, else the
`Composition`); the crosshair-click computes the chronon render-consistently (`pxPerChronon = PixelsPerUnit
/ CHRONONS_PER_QUARTER_NOTE`), dropping the old workspace-only requirement. `InputWorkspace.AddMarker` now
delegates to the shared placer.

---

## 8. Meter / barline resolver — master-only v1, polymetre-ready

Time signature ships **master-only** in v1 (single global meter). Polymetre (per-voice meter) is a
**deferred, graceful extension**, because per-voice meter is mechanically the same as the per-voice key
we already allow: a metric ChronLine living in a voice's channel instead of the master's. Two v1
commitments keep the door open:

1. The metric ChronLine is **scope-capable** from day one (it *can* live at master or voice); v1 only
   ever creates/offers it at the master.
2. Every "what meter/barline governs here?" query goes through a resolver that **takes a voice
   argument** (ignored in v1, returns the master meter). Per-voice meter later changes that resolver's
   *body*, not its callers.

**Built 2026-11-25 (D549):** the resolver is `Models/MeterLookup.cs`, asked for one channel
(`Meter`, `Time`) or for all channels together (`SharedMeter`, `SharedTime`); every reader of a bar's
meter goes through it, and only the code that stores the meter reads `Measure.Meter` directly.

**Trap:** the global-meter assumption currently lives in the per-`Measure` meter + the single shared
bar grid. Route meter/barline queries through the voice-aware seam so v1 doesn't entrench it.
Synchronization machinery (realignment points, common-multiple barlines, cross-voice tie-ups) is
**explicitly out of scope** until a voice actually carries its own meter.

---

## 9. Span integrity — paired endpoints

- A shared **span-id** links the two ChronLine endpoints.
- Deleting one end cleans up / flags the other.
- **Overlap/nesting is a per-kind DataTag** (the `OverlapPolicy` object, §3). Three policies cover
  everything: *properly-nestable* (may fully contain another of its kind, no partial overlap — tuplets),
  *freely-overlapping* (slurs, phrase marks), *exclusive* (8va, pedal). Pin per kind as it ships; the
  first shipped span is the **tuplet ⇒ properly-nestable**.

---

## 10. Open items

- **Master/root storage (a) vs (b)** — ✅ **DECIDED (a) 2026-07-07, BUILT.** Authored root markers
  live in the root (Foundation) channel's per-measure event bars, exactly like every voice's markers;
  the bar is created on demand (`Composition.PlaceRootMarker` — the ChannelBars array always reserved
  the root's slot; the factory gives the root a `ChannelBar_Tempo`, whose base `AddEvent` accepts
  ChronLines). The master keypad flow (`PlaceArmedMarkerAtCursor`) now really commits, and the
  MarkerLane redraws on any placement (VM `MarkersChanged` event). Rationale from the deciding
  discussion (settled positional ontology):
  1. An event owns only its content; its **position is its placement relative to the containing cut**,
     and the cut is placed relative to composition start — the absolute chronon is *inferred/cached*.
     A flat absolute-keyed list (option b) would store absolute position as owned truth: a foreign
     ontology.
  2. The **flat chronological marker line** that context resolution needs ("walk the line, picking up
     and dropping context; what you've accumulated when you stop is the active context") is a **VIEW**:
     walking the measures in order yields exactly that line. Flat *ordering* does not require flat
     *storage*.
  3. **Polymeter-safe** because measures are neutral positional partitions (buckets), not musical
     bars — bar-ness/metric significance is semantics attached to a cut (a ChronLine), never a
     property of the storage container. The one discipline: never read a cached `MeasureNumber` as
     "the bar this marker is in."
- **Derived vs authored ChronLines** — mechanism to regenerate derived barlines from meter while
  leaving authored lines untouched (§1).
- **Serialization** — extend `ChannelEventDto` with marker kinds, span-id, and DataTags (shared-tag =
  id/reference, owned-tag = by value). Backward-compatible: absence ⇒ none.
- **DataTag load-bearing interfaces** — nail the `IScoreVisibility` / `IReadingRole` contracts and the
  known tag vocabulary for the behaviour-driving tags.
- **Non-tuplet span hand-placement** (slur/hairpin/pedal/8va) — deferred; revisit when performance-side
  work begins.
- **AlphaTab reconciliation** — bar-centric renderer; mid-measure placement may need snap/degrade at
  render time. Keep the internal model free.

---

## 11. What already exists (build on, don't reinvent)

- **Root = Foundation channel:** `HierarchyLevel 0`, `GetFoundationChannel()` (returns
  `ChannelMetadata` with `IsFoundation`). "Foundation" is a term of art — the global underlying context
  (mode/key/tempo; `ResourceKind.Foundation`, `FoundationPrecedence`, the Alef/Alpha3 foundation spans)
  — not merely the tree's root node, so it is *not* renamed to RootChannel despite sitting at the root
  level.
- **Two storage mechanisms:** discrete events (notes, rests, markers) live in per-`Measure`
  `ChannelBar`s; continuous functions (tempo) live in a separate curve store keyed by (channel, name) —
  the "function channels" of this branch. The Foundation channel uses curve storage, which is why it
  has no event bars yet.
- **Meter** already lives per-`Measure` (`Measure.MeterId`; `TimeSignature` in `ZyMeter.cs`).
- **`OverlapPolicy`** — the existing shared-singleton-object-per-kind pattern DataTags generalizes.

## History
- Supersedes the marker-only framing and **`KEY_CHANGE_RETROFIT_PLAN.md`** (which stored context as a
  separate `List<IContextEvent>` on `Composition` and made key global-only — both overridden here).
- A prior tuplet-span implementation (~decade old) lives on the **F: drive** (possibly `ZylafaunX`);
  not used here, may be revisited later.

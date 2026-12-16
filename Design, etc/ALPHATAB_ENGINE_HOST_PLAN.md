# alphaTab engine host — plan

**Status: BUILT 2026-10-23 (D395), Phase 0 through Phase 2 in one session, at his order
"okay, let's take it through 2" on the four-rung integration sizing. Parked 2026-08-05
until then. Audition owed (LOOSE_ENDS 0gt).**

## Build record (2026-10-23)

- Phase 0 PASSED offscreen (`Tests/Zylafaun.Tests/AlphaTabEngineHostSpikeTests.cs`), the
  five unknowns settled: (1) the Skia backend boots ITSELF — `SkiaCanvas`'s static
  constructor registers the embedded `Bravura.otf` (16 ms); no `EnableAlphaSkia` call is
  needed on .NET. (2) Every engine event fires synchronously on the thread that called
  `RenderScore` / `RenderResult`; the host therefore gives the engine a thread of its own
  and posts results to the Dispatcher. (3) A tile is `AlphaTab.Platform.Skia.AlphaSkiaBridge.
  AlphaSkiaImage`; `Image.ReadPixels(IntPtr, stride)` copies straight into a
  `WriteableBitmap` back buffer (Pbgra32), frozen, usable from any thread. (4) DPI: the
  engine's internal static `Environment.HighDpiFactor` (set by reflection) multiplies the
  pixel size while the layout size stands (800×160 layout → 1600×318 px at 2.0); the tile
  is drawn into its layout rectangle, so it is crisp. (5) Core `AlphaTab` declares the
  `AlphaSkia` dependency itself (nuspec); `AlphaSkia.Native.Windows` is in the cache
  through it. Further findings: one lazy partial per SYSTEM (`VerticalLayoutBase._paintSystem`),
  plus a title partial and a barless "rendered by alphaTab" partial after the last system
  (`ScoreLayout._layoutAndRenderAnnotation`, hard-coded); the lazy partials can be
  rasterized again by id at any time; a note's colour is fixed at LAYOUT
  (`ScoreBeatGlyph.DoLayout` → `NoteHeadGlyph.ColorOverride`), so a repaint after a style
  change shows nothing — the retained glyph's override set directly and one system
  repainted takes 2 ms; the engine's partial update (`Render` with `FirstChangedMasterBar`,
  lazy loading on) re-lays out from that system to the end and re-emits the earlier
  partials with their ids unchanged (5 ms from bar 21 of 24); `ResizeRender` 5 ms;
  256 bars × 2 voices: layout 158 ms, rasterizing all 54 systems 79 ms.
- Phase 1 BUILT: `Views/Controls/AlphaTabEngineHost.cs` — see its class comment and D395.
- Phase 2 BUILT: `NotationView` on the host inside our ScrollViewer. The `AlphaTab.Windows`
  package is NOT dropped: `Views/Controls/EngravedStaffControl` (Row Studio thread) still
  hosts the stock control; that swap is that thread's work.
- The engine source consulted was the shipped 1.8.3 DLL decompiled with ilspycmd; the
  reflection path in `Services/Notation/EngravedNoteRecolor.cs` is pinned to it.

The original plan follows, unchanged.

Written 2026-08-05 from an estimate discussion in the sketch thread. The engine API facts
below were verified that day against the 1.8.3 packages in the local NuGet cache
(`alphatab\1.8.3\lib\netstandard2.0\AlphaTab.xml`, `alphatab.windows\1.8.3\...\AlphaTab.Windows.xml`).

## Goal

Stop hosting the stock `<wpf:AlphaTab>` control (AlphaTab.Windows) and instead drive
alphaTab's rendering engine directly onto our own WPF element, so score windows and
staves use alphaTab's engraving without the wrapper control's ScrollViewer, sizing
behavior, and package baggage. The user's words: "put up score windows and staves using
its surfaces without its chrome."

## Current state (what already exists)

- `Zylafaun.csproj` references **AlphaTab.Windows 1.8.3** (line ~27). The native
  drawing library deploys to bin: `runtimes/win-x64/native/libalphaskia.dll`.
- `Services/Notation/CompositionToAlphaTab.cs` builds alphaTab's `Score` model directly
  from our measures/channels/ZyNotes (no serialization). Duration mapping is nearly an
  identity map — `MetricLength.BaseNote/Dots/Tuplet*` line up with alphaTab's `Duration`
  enum and `Beat.Dots`/`Beat.Tuplet*`. Ties, clefs, chord grouping handled.
- `Views/NotationWindow.xaml(.cs)` hosts the stock control (`<wpf:AlphaTab x:Name="Tab">`)
  on a light ground, with the Size/Gray/invert control lane and a re-exposed dark
  scrollbar style to reach the control's internal scrollbars.
- Boundary ruling stands: METRIC material only. A-metric (Solesmes / ZyAMNote) stays on
  the piano roll and on our own `VoiceStaffControl` line of work — alphaTab cannot
  notate free rhythm.

## The engine/wrapper split (verified)

The **core `AlphaTab` package** (netstandard2.0) contains the entire engine; the
**AlphaTab.Windows package's public surface is only three types**: the WinForms control,
the WPF control (`AlphaTab.Wpf.AlphaTab`), and `NAudioSynthOutput` (the player, which we
keep OFF). So the Windows package is fully droppable once nothing hosts its control —
the reference shrinks to core `AlphaTab` plus its alphaSkia native dependency.

Pinned engine API (`AlphaTab.Rendering`):

- `ScoreRenderer : IScoreRenderer` — "the main wrapper of the rendering engine which can
  render a single track of a score object into a notation sheet."
  - `RenderScore(Score, IList<double> trackIndexes, RenderHints)` — start a render.
  - `RenderTracks(IList<Track>)` — alternate entry.
  - `Render(RenderHints)` — re-render current setup.
  - `ResizeRender()` — resize-optimized re-render (this is the on-window-resize path).
  - `UpdateSettings(Settings)` — width, scale, layout, colors live here.
  - `RenderResult(string id)` — request the pixels of a chunk that was laid out before
    (layout and rasterization are separate steps; tiles can be requested on demand).
  - `BoundsLookup` — beat-position lookup table for later hit-testing/interactivity.
  - `Destroy()`.
- Events: `PreRender`, `PartialLayoutFinished`, `PartialRenderFinished`,
  `RenderFinished`, `PostRenderFinished`, `Error`.
- `RenderFinishedEventArgs` (what a tile delivery carries): `Id`, `X`, `Y`, `Width`,
  `Height`, `TotalWidth`, `TotalHeight`, `FirstMasterBarIndex`, `LastMasterBarIndex`,
  `ReuseViewport`, and `RenderResult` — "the render engine specific result object."
  With the Skia backend that object wraps an **`AlphaSkia.AlphaSkiaImage`**
  (bridge type `AlphaTab.Platform.Skia.AlphaSkiaBridge.AlphaSkiaImage`, property
  `.Image` gives the target AlphaSkia image).
- Backend boot: `AlphaTab.Environment.EnableAlphaSkia(ArrayBuffer, object)` enables the
  alphaSkia backend; `Environment.RegisterAlphaSkiaCustomFont(Uint8Array)` registers a
  font. The stock control does this internally today — our host must do it once at
  startup (Phase 0 confirms the exact call sequence and where the bundled music font
  comes from).

## What carries over unchanged

`CompositionToAlphaTab` (written against the `Score` model, not the wrapper), the
duration/tie/clef mapping, the Size/Gray/invert lane logic and its
`SharedSettings.NotationDarkFontGrayPercent` persistence, the DialogLite window shell,
the metric-only gate, player OFF.

## Phases

**Phase 0 — prove the engine offscreen (an hour or two).** Console-style or harness
code: boot the backend (`EnableAlphaSkia` + font registration — read how
`AlphaTab.Wpf.AlphaTab` does it, via decompile or the alphaTab GitHub source for 1.8.3),
build a Score with the existing builder, run `ScoreRenderer` at a fixed width, receive
`PartialRenderFinished` tiles, convert one `AlphaSkiaImage` to pixels, save a PNG.
Settles ALL remaining unknowns:
  1. Backend + music-font boot sequence.
  2. Which thread the events fire on (marshal to Dispatcher?).
  3. `AlphaSkiaImage` → WPF `BitmapSource` (pixel copy into `WriteableBitmap` vs
     PNG-encode/decode; pixel copy preferred).
  4. DPI/sharpness: where render scale is set (`Settings` scale vs `RenderHints`) so
     tiles are rendered at monitor DPI, not stretched.
  5. Whether core `AlphaTab` alone pulls the AlphaSkia native package (check its nuspec
     dependencies) or the reference needs to name it.

**Phase 1 — the host element (half a session to a session).** A code-only
FrameworkElement (same construction pattern as `Views/Controls/VoiceStaffControl.cs`):
takes a `Score`, asks the engine for a layout at the element's current width, receives
tiles, draws them at their X/Y offsets, re-renders on element resize (debounced, via
`ResizeRender`). Scrolling belongs to whatever ScrollViewer WE put it in; ground color
and engraving color are plain properties (colors via `UpdateSettings`); scale is a plain
property. Expose `BoundsLookup` pass-through for later interactivity, but build no
interactivity now.

**Phase 2 — the swap (half a session).** `NotationWindow` hosts the new element instead
of `<wpf:AlphaTab>`; delete the implicit dark-scrollbar re-expose (ours is styled
directly); rewire Size/Gray/invert to the element's properties. Replace the
`AlphaTab.Windows` PackageReference with core `AlphaTab` (+ AlphaSkia native if Phase 0
item 5 says so). Update `Help/Content/notation.md` and tooltips in the same commit.
About-dialog font acknowledgment for alphaTab's bundled font stays accurate.

## Estimate

Two sessions likely; three if event threading or DPI sharpness is awkward. Phase 0 is
cheap and first, so a surprise surfaces early.

## Out of scope (deliberately)

- A-metric notation (impossible in alphaTab; boundary ruling stands).
- Any click/edit interactivity on the rendered staves (BoundsLookup makes it possible
  later; separate work, separate estimate).
- The player/audio path (app owns audio; NAudioSynthOutput goes away with the package).

## Verification

Offscreen PNG via the headless WPF harness recipe (per-machine memory:
`headless-wpf-window-smoke-test`), then his audition of NotationWindow via Inspector
Test-Routines button 5.

# The Piano Roll — what it is today, and where its capability stops

Written 2026-08-06 at the opening of the piano-roll thread (folder
`E:\ZylaphonX\Zylafaun-sketch`, branch `wip/piano-roll`). This is a **record of the
built state**, not a plan. Nothing here proposes work; the expansion is the user's to
specify. Verified against the code at commit `f3deb55`.

Keep it current: a session that adds a gesture, a lane, or a mode corrects the matching
section here in the same commit.

---

## 1. The files

**The roll itself**

| File | Lines | Role |
|---|---|---|
| `Views/PianoRollView.xaml` | 1031 | Toolbar, keypad popup, measure-number lane, marker lane, marker info lane, Search Replay strip, keyboard gutter, timeline scroll area, minimized-dialogs lane, status bar |
| `Views/PianoRollView.xaml.cs` | 5426 | Zoom and scroll, playhead and playback wiring, keyboard drawing, marker lane, mode combo, help, MIDI export |
| `Views/PianoRollView.SearchReplay.cs` | 401 | The counterpoint Search Replay transport (`partial PianoRollView`) |
| `Views/PianoRollView.Transposition.cs` | 214 | The strip of numbers above the keyboard and its Degrees / Semitones toggle (D577); the strip is `Views/Controls/TranspositionStrip.cs`, the arithmetic `Services/Editing/AdjustableTransposition.cs` |
| `ViewModels/PianoRollViewModel.cs` | 2053 | Mode, snap, channel sets, keypad modes, marker arming, asset workspace, save and clear, playback commands, `LoadMelodyAsset` |

**The lane stack inside the scroll area**

| File | Lines | Role |
|---|---|---|
| `Views/Controls/ChannelSetHost.xaml.cs` | 907 | Builds the lane stack per mode (`Rebuild`, line 244); owns the asset-mode shadow `Composition` |
| `Views/Controls/NoteChannelLane.xaml.cs` | 4074 | **The note area** — all note drawing and every editing gesture |
| `Views/Controls/NoteChannelLane.SearchReplay.cs` | 266 | Replay overlay over the dimmed final picture |
| `Views/Controls/VelocityAftertouchLane.xaml.cs` | 1334 | The Velocity / Aftertouch lane (D104) |
| `Views/Controls/FunctionChannelLane.xaml.cs` | 1408 | Tempo lane and every deep-structure function lane |
| `Views/Controls/MetadataChannelLane.cs` | 468 | Metadata lane (A22) |
| `Views/Controls/NoteChannelColors.cs` | 47 | The per-channel color palette, shared with the cursor-chord window |
| `Views/Controls/TimelineChannelBase.cs`, `LaneRollAnimation.cs`, `MinimizedDialogsLane.cs` | — | Lane base type, the open/close roll animation, the right-edge lane of minimized DialogLite windows |

**Surfaces the roll opens:** `KeypadControl`, `TransportDialogLite` (the transport is NOT
in the toolbar), `CreateAssetDialog`, `CursorChordWindow`, `KeySignatureMarkerDialog`,
`EventPropertiesDialog`, `ChannelViewSetsDialog`.

**Model and services:** `ZyNote`, `ChannelEvent`, `InputWorkspace`, `Measure`,
`Composition`, `ChannelMetadata`, `ChannelSet`; `NotePlacement`, `MarkerPlacement`,
`MarkerFactory`, `ScheduledPlaybackService`, `SoundfontPlayer`, `PlaybackNoteScheduler`,
`MidiExporter`, `UndoRedoManager`, `HelpService`, `SharedSettingsStore`, `TraceLogger`.

**Present but not part of the roll** — do not edit these expecting a change on screen:
`Views/PianoRollView.backup.xaml` and `PianoRollView.backup.xaml.cs.txt` (excluded in
`Zylafaun.csproj:104,107`); `Views/PianoRollEditorView.xaml.cs` (a class with zero
references); `Views/Controls/TwoOctavePianoRollControl.cs` (the 12 Tone Studio's own
two-octave roll); `Views/Controls/PercussionChannelLane.xaml.cs` (used only by the
Rhythm Studio window).

## 2. The surface

**Toolbar**, one row, left to right: `?` help · Mode combo · loaded-item name box · Save ·
Clear · Key Pad · Snap · snap-value glyph · Pitch focus · Viewing (channel set) · channel
view-sets button · time signature readout · Bar Lines · Beat Lines · beat-line level glyph ·
Link to Navigator tree · hover note info (αⁿₓ) · chord at the cursor. There is no second row.

**Strips above and beside the note area**, top to bottom: the Search Replay strip (present
only after an Audit left a trace, D41 puts it topmost) · the measure-number ruler · the
marker lane (marker triangles in its top half, the magenta playhead grip in its bottom
half) · the marker quick-info lane (collapsed until a triangle is clicked; Name,
description, Edit, Delete) · over the keyboard, at the left of the ruler and the
marker lane, the Degrees / Semitones toggle and the strip of numbers that transposes the
selected notes, or all notes (D577) · then the 88-key piano keyboard gutter at the left, the
magenta cursor line overlay, and the scrolling lane stack.

**The lane stack.** Composition mode: one Piano Roll lane holding every metric pitch
surface channel, then Velocity / Aftertouch, then a Metadata lane per metadata channel,
then Tempo if the channel set selects it, then one function lane per deep-structure
channel. Asset mode: Piano Roll on the workspace, Tempo, Velocity / Aftertouch, and
Metadata when the asset carries responsorial sections. Every lane carries a 16px
**footer** (not a header) with an open/close chevron and its title; the note lane's
footer reads "Piano Roll".

## 3. What can be done on the note area

**Built:** create a note by Ctrl+Click (pitch from the row, time quantized to the snap
grid, a sixteenth when snap is off, duration from the current keypad value) · select by
click, Shift+click, drag-box, Shift+drag-box · clear by right-click on empty grid or Esc ·
drag a note to change its pitch and start time · drag its RIGHT EDGE to change its length
(D106) · a Write / Shift Right menu when a drop
collides on a monophonic channel, with Regenerate Source Word when the note came from a
word · delete through the delete menu (D259): Fill with Rests, Fill with Artifacts
(the former standing behavior), or Close the Gap — later events shift leftward, all
channels by default, only the soloed channels under a D183 solo, refused when a
non-deleted note sounds inside a deleted span · double-click for Event
Properties · Alt+Click for that channel's marker mode · right-click for Copy, Delete,
Properties, Channel Properties · arrow keys to step the selection through events, or to
move between channels, or to transpose · Space to play or stop · Ctrl+Z and Ctrl+Shift+Z ·
Ctrl+R to enter and leave Asset mode · hover note info · the gold snap crosshair · the
playhead drag with live audition · Q/W/E + wheel for horizontal scroll, horizontal scale,
vertical row-height scale · Export MIDI from the timeline's right-click menu.

**Where the capability stops — the facts, in one list**

1. ~~A note's length cannot be changed on the surface.~~ **CLOSED 2026-08-06 by ruling
   D106** — dragging a note's right edge stretches it: smooth for the whole gesture,
   quantized only on release and only when Snap is on, in which case the note's end
   lands on the snap-to grid. Growing past a bar line on a metric channel rebuilds the
   tied per-bar segments; shrinking removes them. The gesture lives in the "Note length
   stretch" region of `NoteChannelLane.xaml.cs`; the release arithmetic is covered by
   `Tests/Zylafaun.Tests/NoteStretchSnapTests.cs`. A note lengthened into the note
   after it WRITES OVER it by default (shortened by the overlap, removed if covered
   whole); Shift held PUSHES the following events right instead. Shortening fills the
   vacated span with artifacts, one per bar (**D107 — no space may be left unfilled in
   a channel's visual representation**, a channel invariant that binds any future
   operation removing or shortening an event, not just this one). A leftward drag stops
   at the last bar line the note crosses and severs the tie there; crossing it needs a
   fresh press.
   **Since 2026-10-08 (D106 third amendment)** the gold snap-to line stands at the
   grid position the END will take on release — during the drag and already while
   the pointer rests in the grab zone with the resize cursor showing — whenever Snap
   is on; with Snap off there is no line. The line and the stored length come from
   the one computation `StretchedEndChronon`. The end is measured from the GRABBED
   SEGMENT's start (for a tied note, the last bar line it crosses), the length from
   the chain head's start. A following note partly covered by the growth is moved
   forward by the overlap once, keeps its end, and is shortened to fit; after any
   stretch the channel is walked from the note's start to the next event and every
   hole filled (D107).
   **Since 2026-10-08 (D106 fourth amendment) the LEFT edge stretches the note from
   its start**, the end staying put: same cursor, same snap rule and snap-to line,
   start measured by `StretchedStartChronon` / `SnapChrononToGridBelow`, release in
   `CommitNoteStretchFromStart` / `ApplyLogicalNoteStart`. A start moved earlier
   does to what came before what the keypad's three modes say, read as for the end
   (his reversal, same day, of a first write-over-only choice): Overwrite through
   `ClearChannelSpan`; the push modes through `PushEventsEarlier`, which moves the
   events ending at or before the old start EARLIER — limited to the room before
   the earliest of them, since nothing can go before the start of the piece; when
   the room runs out the growth is limited to it (his ruling the same day, D106
   item 15). The buttons read Overwrite / Push / Push All since the same day's D269
   amendment (`LengthenMode.Overwrite` / `Push` / `PushAll`; older stored names
   still read). A start moved later leaves artifacts. Grabbable only on a chain's
   head; on a note offering both edges each zone is at most a third of its width
   (`StretchZonePx`).
   **Since 2026-10-08 the roll's accessories follow the roll's visibility** (his
   order; `SyncAccessoriesToRollVisibility` in `PianoRollView`): when the roll's
   tab is not on screen, the transport, the chord-at-the-cursor window, the keypad,
   the Channel View Sets dialog and the lanes' open Event Data dialog are HIDDEN —
   not closed, no toggle or setting changes — and come back with the roll.
   `EnsureTransportDialogVisibility` refuses to show the transport while the roll
   is away. The Channel Properties dialog is not tracked and is not covered.
   **Since 2026-10-10 (D350) a keypad key that cannot act is grayed and every key
   carries a standard tooltip**: `KeypadButtonDefinition.ToolTip`, each key's
   `RelayCommand` CanExecute as the liveness test (the Chords palette's
   `CanPressChordQuality` / `CanApplyChordInversion` mirror the presses' own
   refusals), `KeypadControl.RefreshKeyStates` applying it on requery, after each
   press and on every palette change; the view model invalidates on selection
   and chord-in-hand changes.
   **Since 2026-10-10 (D351) chord building is a SESSION** in the view model
   (`BeginChordSession` / `EndChordSession` / `EndChordSessionIfSubjectDeselected`,
   fields `_chordRootFacts`, `_chordPositionChosen`, `_chordCommitted`): the pressed
   keys stay lit (`ChordKeypadLitKeys` → `KeypadControl.SetLitKeys`), Enter needs a
   quality and a position (`CanCommitChord`), and after Enter the lane selects the
   placed chord (`SelectCommittedChord`) and the session continues, the next Enter
   replacing it (`TryCommitChord(chord, replacing)`). The session ends when neither
   the root note nor the placed chord is selected.
   **Since 2026-10-10 (D352) the keypad acts on a chord selected whole**: a duration
   or dot key changes the WHOLE chord (`SelectedChordLengthChangeRequested` →
   `NoteChannelLane.TrySetChordLength`, room by the lane's mode, artifacts when
   shorter, capped at the bar's end since a chord has no tied segments), and a rest
   or artifact key REPLACES the chord with one rest or artifact of that length in
   its place (`ArmRestDuration` → `SelectedChordReplaceRequested` →
   `TryReplaceChordWithRest`, same room and cap rules; the new event is selected,
   which ends the chord session). A rest or artifact key with a NOTE selected still
   sets the note's length; not ordered otherwise. Undo reaches chords since the
   same evening (his report): `TryCommitChord` now commits the edit scope it began
   (it committed an empty slot before), and `ChannelEditSnapshot.Reading` includes
   a chord's tones, root and inversion, so a tone's pitch change, a doubling or a
   tone's deletion counts as a change (tests in `EditHistoryTests`). The chord
   notehead's right-click menu (`ShowChordContextMenu`) carries Copy Chord, Delete
   Tone, Reduce to Root (D353, `ReduceChordToRoot`: the chord becomes its root tone
   alone, same place and length), Delete Chord, Properties, Channel Properties.
   **Since 2026-10-11 (D354) the Event Data dialog has no Commit and no Revert**: the
   dialog raises `EditBeginning` / `EditEnded` around each edit and the lane opens and
   commits an `UndoableEdit` on them (`OnEventDialogEditBeginning` / `OnEventDialogEditEnded`),
   so every dialog edit is one Ctrl+Z step; `RepointEventDialogAfterRestore` points an
   open dialog at the restored event after an undo. The lane's private channel snapshot
   (`CaptureChannelSnapshot`, Revert) is gone. Same day: `BuildNeighborFinder` finds a
   tie partner by same channel, same pitch, abutting, so unchecking a tie box clears
   the partner's flag too (it had taken the next note in an all-channel list).
   **Since 2026-10-11 (D355) a MIDI file dropped on the roll opens in it**: the roll's
   root takes the drop (`PianoRollRoot_DragOver` / `_Drop`, MIDI or .zycomp files only)
   and hands the path to `MainWindow.OpenDroppedFile`, which asks save / discard /
   cancel through `SaveClearConfirmDialog` when the composition has content
   (`CompositionHasContent`), saves through `TrySaveCompositionForReplacement`, and
   installs the result through `InstallComposition` (File ▸ Open uses it too).
   `Services/Midi/MidiFileImporter` reads the file with NAudio and writes the notes
   through `TakeAssembler` / `TakeWriter` (one voice channel per MIDI channel per
   track, measures from the time signatures, first tempo); tests in
   `MidiFileImportTests`. Same day, after a 13,000-note movement took "forever" to
   appear: a lane property change now only SCHEDULES a draw (`ScheduleRender`, one
   per dispatcher render pass; an explicit `RenderContent()` still draws at once and
   cancels the pending one), beat lines and measure lines are one `Path` each per
   lane instead of one `Line` per beat, the rest/artifact bar brush is cached per
   colour pair, and `InstallComposition` logs install time, settle time and the lane
   draw count to the Inspector.
   **Two traps in this area, both of which bit the first build — read
   `BuildMonophonicDisplayDurations` before changing anything here.** (a) A note's
   DRAWN width is clipped to the start of the next note on its channel, so a length
   change into a neighbour looks like it did nothing; room is now cleared before the
   new length is applied. (b) Since D143 EVERY segment of a tied chain has its own
   rectangle, abutting at the bar line, so the visible right end is the LAST
   segment's rectangle and the grabbable test is the absence of a RIGHT tie
   (`CanStretchFromRightEdge`). Before D143 the chain was drawn as one rectangle
   owned by the head and the test was the LEFT tie; any arithmetic that still
   measures from the head while handling the last segment's rectangle is wrong (that
   was the 2026-10-08 tied-note defect).
   Also ruled: a tie is drawn nowhere, so **D110** marks the opposite — a note
   meeting a bar line untied takes a 1px black cap at that edge, and the absence of
   caps at a line is the tie. The decision is pure arithmetic on the drawn span
   (`UntiedBarLineEdges`).
2. **No drag-to-draw.** One Ctrl+Click makes exactly one note.
3. **No clipboard paste.** The right-click Copy writes the selection to the Windows
   clipboard as plain text and nothing reads it back; a Ctrl+C copy and a paste from
   the clipboard are not built. He set that operation aside on 2026-08-22 as a separate
   thing from the drag ("For now, let's just ignore the Control-C copy"). What IS built,
   the same day, is copying and moving material by dragging it — **ruling D219**. Ctrl
   held at the press makes a drag a COPY: the selection stays where it stands and fresh
   copies are written where it is let go. The Velocity / Aftertouch lane's circle
   channel buttons, in their A (aftertouch) state with no voice soloed, name the
   DESTINATION channels a drag writes to (a fourth meaning on those buttons, beside solo,
   show/hide in A, and the Shift+Click and Alt+Click sliders); in the S (solo) state, and
   in A while a solo runs, they name none (D183 first amendment, 2026-12-27). Source and destination channels pair off by count —
   equal counts pair in channel order, one source maps to every destination, several
   sources merge onto one, anything else refuses and names both counts
   (`Services/Editing/ChannelTransfer.cs`, covered by
   `Tests/Zylafaun.Tests/ChannelTransferTests.cs`). Each destination's covered span is
   REPLACED by the same write-over rule D106 uses, and every span the pass vacates or
   replaces is walked and its holes filled with artifacts (D107). The commit is the
   "Channel transfer (ruling D219)" region of `NoteChannelLane.xaml.cs`.
4. ~~A group drag moves in time only.~~ **CLOSED 2026-08-11 by ruling D142 and its
   two amendments** — a drag commits pitch, one note or the whole group by one rule.
   The governing context is resolved once per drag from the earliest selected note
   (`PitchContextResolver`, `Services/Editing/PitchContext.cs`), walking: a
   key-signature marker on the note's own channel → one on the master channel → the
   channel's melody resource (`MelodyAsset.Mode`/`FinalisMidi`, stamped at chant
   registration; matched by channel name, or the composition's single melody
   resource) → the composition's idiom. Under a KEY-GOVERNED context the group
   transposes rigidly (one semitone delta, clamped so every member stays in range)
   and respells by the key's side — sharp names in sharp-side keys, flat otherwise.
   Under a MODAL context the drag moves by SCALE DEGREES: the vertical drag snaps to
   scale pitches, an out-of-scale note keeps its chromatic offset from its degree,
   and the mutable step (B♭/B♮) is decided at the destination — native form by the
   chant contract (B♭ in Protus/Tritus/Tetrardus), raised in the upper-neighbor
   figure C–B–C and the cadential figure A–B–C onto a note carrying a D124 cadence
   annotation, and one tritone-repair pass by half-step counting (ISS-045: E–B♭ is
   the diabolus of the B♭ modes, repaired by raising). The arithmetic and the
   inflection plan live in `Services/Editing/NoteTransposition.cs` (covered by
   `Tests/Zylafaun.Tests/NoteTranspositionTests.cs`, 18 tests); the lane computes
   targets and applies them with tie propagation and source-word back-propagation
   (`CommitPitchMove` in `NoteChannelLane.xaml.cs`). Broken explicit data — a marker
   naming an unknown mode, a melody resource with an invalid one — refuses the whole
   drag with a message box. Limits that stand: the repair is a single pass (a note
   whose both forms make a tritone keeps native form); Deuterus and Aeolian have no
   mutable step, so their tritones stand; arrow-key transposition and Ctrl+Click
   creation stay chromatic on every channel (his call pending);
   melody resources are matched to channels by name or singleness, not by a stored
   link. ~~A group spanning more than one channel stays blocked.~~ **CLOSED 2026-08-22
   by ruling D219** — a selection lying across several channels now commits. Each
   channel resolves its OWN pitch context and converts the drag's one vertical distance
   into its own delta (semitones under a chromatic context, scale degrees counted in
   that channel's own scale under a modal one), clamped per channel, so a selection
   spanning a key-governed channel and a modal one moves each half by the rule that
   governs it. A multi-channel drop writes over what it lands on rather than raising
   the Write / Shift Right menu, that menu being a per-channel question. Until
   2026-08-11 the multi-channel case threw an uncaught `NotSupportedException`,
   crashing the app; from then until D219 it was refused with a MessageBoxLite.
5. **The snap crosshair is suppressed in Composition mode** (line 3445 requires an asset
   workspace), although Ctrl+Click creation itself works against a composition.
6. **One of the four keypad palettes is empty, and the dots are unwired.** The bottom-row
   drop list (and `N`/`R`/`H`/`U`) switches the keypad to NOTES, RESTS, CHORDS and
   ARTIFACTS. Since D115 (2026-08-08) NOTES, RESTS and ARTIFACTS all carry the same
   duration layout — rests and artifacts drawn as standard notation rests, artifacts in
   purple — but the rest and artifact keys only set the input DURATION; placing a rest or
   an artifact from the keypad is not built. CHORDS is still an empty `case` body. Both
   dot keys (one dot on `.`, two on `0`/Insert) are glyphs with no machinery behind them.
7. **Performance mode is a label.** The enum has `Composition`, `Performance`, `Asset`;
   nothing in the codebase branches on `Performance` except a description string, a
   status line and the MIDI export's source label. (This is where the deferred aftertouch
   performance would land — D104 stored the anchors and deliberately left them silent.)
8. **`AssetKind` has one member, `Melody`.** Any other kind sets "Asset kind '…' is not
   yet supported."
9. **Marker Edit is built for one kind.** Only `KeySignatureMarkerDialog` exists; Edit on
   a time-signature, tempo, clef, tuplet, slur, hairpin, ottava or pedal marker writes an
   Inspector line and does nothing else. Marker **focus filtering** was deferred at the
   time the lane was written and is still unbuilt.
10. **`Y`+wheel is advertised and dead.** The status bar reads `Y/E+Wheel=Scale V`;
    `UserControl_MouseWheel` returns early for both and only `E` is honored downstream.
11. **`Notes:0` in the status bar is a literal** that nothing updates.
12. **Asset mode rebuilds the lane stack by reflection** on `ChannelSetHost`'s private
    `Rebuild`, inside an empty `catch` (`PianoRollView.xaml.cs:837`). Renaming that
    method breaks asset mode with no error.
13. **The "Demo Function (smoke test)" fallback lane can reach the user** — it is added
    whenever a rebuild produced no lanes (`ChannelSetHost.xaml.cs:534`).
14. **The Pitch Range channel is parked by ruling D30** — machinery kept, caller removed,
    reserved for the electronica work.
15. **`R` on a selection creates a resource that is never registered** — a `TODO` and a
    MessageBox saying so (`NoteChannelLane.xaml.cs:3875`).
16. **Undo covers the note grid only** (ISS-147, built 2026-08-11). Until that day
    `Ctrl+Z`/`Ctrl+Y` were connected to `UndoRedoManager` and NOTHING in the whole
    application had ever pushed onto it — every press did nothing, silently. Now the
    note lane's gestures record themselves by whole-state capture of the channels they
    touch (`Services/Editing/ChannelEditSnapshot.cs` + `UndoableEdit.cs`, covered by
    `Tests/Zylafaun.Tests/EditHistoryTests.cs`): create, delete, drag in time and
    pitch, Write and Shift Right, the D106 stretch, the arrow-key transposition and
    channel move. **Everything else in the application still has no undo** — the Event
    Data dialog (which has its own Revert), markers, the velocity/aftertouch and
    function lanes, the sketch surface, the Navigator, the studios. Three limits by
    construction: an undo clears the selection (a restore makes fresh objects), an
    open Event Data dialog goes stale, and opening other material empties the history.
    Nothing shows the history; an undo, a redo, and an empty stack each write one
    Inspector line.

## 4. Modes

`PianoRollViewModel.PianoRollMode` = `Composition` | `Performance` | `Asset`. The combo
shows the strings "Composition", "Performance", "Create Asset…", plus a disabled
"Editing Asset" entry while an asset is open.

- **Composition** — the whole piece, built from `Composition.ChannelMetadata`. Clicks
  select and audition.
- **Performance** — see gap 7 above.
- **Create Asset…** — opens the kind picker, then `BeginAssetCreation`, which drops the
  workspace and builds a fresh 8-measure `InputWorkspace`.
- **Asset** ("Editing Asset") — the only mode the help calls a drawing mode: the name box
  becomes editable, Save and Shift+Save operate, `1`–`5` set the input duration, the
  timeline tints faintly green, and a transient shadow `Composition` carries the Tempo
  and Velocity lanes (never persisted).

Two other axes live in the same view model and are easy to confuse with the above:
**keypad modes** (NOTES, RESTS, CHORDS, ARTIFACTS, MARKERS) and **marker modes**
(Off, Channel, Master).

## 5. The data it edits

`ZyNote : ChannelEvent` carries `MidiNoteNum`, `Velocity`, `OffVelocity`,
`SemiologicalOffset`, and the computed `EffectiveVelocity` (D104 — velocity is note data,
there is no parallel store); `AftertouchAnchors` + `AftertouchSegmentKinds` with the
invariant `kinds.Count == anchors.Count + 1`; `Accidental` and `IsSpellingManual` (flat is
the default spelling); `IsExtensionValue`; and `FunctionFlags`, a 64-bit word **all of
whose bits are currently unassigned**. `DurationEx` and `StartEx` are scaffolding — the
legacy `MetricChronons` and `AbsoluteStartTime` remain authoritative, and the two are
mirrored.

The container path is `Composition` → `Measures` → `ChannelBars[]` → `ChannelEvent`s. A
channel's kind (`ChannelMetadata.ChannelKind`) decides which lane takes it; the note lane
takes the two **metric** pitch-surface kinds only. `ChannelSet` (a name plus a list of
channel indices) drives the "Viewing:" combo. Asset mode swaps the whole container for an
`InputWorkspace`.

Notes reach the roll two ways: setting `PianoRollViewModel.Composition` (→
`LoadComposition` → `RenderComposition`), or `LoadMelodyAsset` for a library asset
(→ Asset mode → rebuild → auto-fit).

## 6. The rulings that bind this surface

D30 (Pitch Range parked) · D36 (marker lane wired) · D37, D39, D41 (Search Replay: it
lives in the roll, a dead end still loads it, the strip is the topmost lane) · D46 (Bar
Lines and Beat Lines are on/off label-color toggles) · D58 (key handling) · D59 and D91
(the cursor-chord window: sounding notes at their own octaves on the left, root position
on the right) · D100 (channel colors in that window) · **D104 (velocity is note data; the
composition-wide envelope is deleted; aftertouch is display and storage only until
performance mode exists)** · D105 (tooltips over 12 words are explanation tip cards) ·
D106 (a note's length is stretched by dragging its right edge) · D107 (no space may be
left unfilled in a channel's visual representation) · D110 (untied bar-line end caps) ·
**D111 (the highlight colour is WHITE — a selected note goes solid white, a selected
rest or artifact keeps its bars and whitens the black between them; asset-mode notes
move off white to channel 0's colour, changeable at Settings ▸ Asset Mode Note
Colour)** · **D112 (an a-metric note is drawn as any other note, at its true chronon
length, running over the bar line untied and uncut; a-metric rests and artifacts draw
too; bar lines on those channels are visual markers only)** · A22 (the metadata channel).

**A trap worth knowing before touching this lane:** `ZyAMNote`, `ZyAMRest` and
`ZyAMArtifact` are SIBLING types of `ZyNote` / `ZyRest` / `ZyArtifact`, all deriving
straight from `ChannelEvent`. Neither pair is a subclass of the other, so any
`is ZyNote` check silently drops all a-metric material. That is exactly how a-metric
notes went unrendered until D112 — audible, exportable, invisible. When adding a check
on an event type here, spell out both names or test the base type.

## 7. Its help pages

`Help/Content/piano-roll.md` (the roll and its note lanes), `note-lane-controls.md` (the
toolbar, control by control), `function-lanes.md` (tempo, velocity, aftertouch — rewritten
for D104), `search-replay.md`. Each is reachable from the toolbar `?`. Changing a control
means correcting its page in the same commit.

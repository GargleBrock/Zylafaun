# Search Replay — detached, kept whole (ruling D140, 2026-08-11)

His order: "I don't think we're going to need the replay feature with the note
annotations that we have. Can you detach it and keep that code, but set it aside
somewhere where it can't go away but won't get into trouble?"

Nothing in this folder compiles — `Zylafaun.csproj` removes `RetiredFeatures\**`
from every item type, and the `Tests` subfolder sits outside the test project's
own folder, so no project sees it. Everything also survives in git history; the
detachment commit is the one that created this folder.

## What the feature was

Search Replay recorded the joint-voice-search engine's search during a
Counterpoint Agent Studio audit and replayed it step by step over the piano
roll: a transport strip above the roll (play/pause, step, speed, position), an
overlay canvas drawing provisional notes / refusals / the seam floor over
dimmed final notes, a modeless readout DialogLite naming each step (with the
D124 device names and figure names appended), and a dead-end mode that loaded
the given voices from the trace so a failed search could be watched up to its
failure point. Rulings D39 (dead-end replay) and D41 (transport strip, arrow
keys, readout dialog) defined it; both are detached with it, not repealed.

## What is parked here (the whole consumer side)

| File here | Original path |
|---|---|
| `SearchReplayHandoff.cs` | `Services/Composing/SearchReplayHandoff.cs` |
| `SearchReplayModel.cs` | `Services/Generators/Counterpoint/JointVoiceSearch/SearchReplayModel.cs` |
| `PianoRollView.SearchReplay.cs` | `Views/PianoRollView.SearchReplay.cs` (partial class of PianoRollView) |
| `NoteChannelLane.SearchReplay.cs` | `Views/Controls/NoteChannelLane.SearchReplay.cs` (partial class of NoteChannelLane) |
| `SearchReplayReadoutDialog.xaml` + `.xaml.cs` | `Views/Dialogs/` |
| `PianoRollView.SearchReplayLane.fragment.xaml` | the transport-strip Border cut from `Views/PianoRollView.xaml` (sat before the "Keyboard + Timeline" comment, Grid.Row 0, collapsed by default) |
| `search-replay.md` | `Help/Content/search-replay.md` |
| `Tests/SearchReplayModelTests.cs` | `Tests/Zylafaun.Tests/SearchReplayModelTests.cs` |
| `Tests/FallbackLadderTraceBalanceTest.cs` | one test cut from `Tests/Zylafaun.Tests/JointVoiceSearchEngineTests.cs` (needs SearchReplayModel) |

## What stayed live, deliberately (the producer side)

`Services/Generators/Counterpoint/JointVoiceSearch/SearchTrace.cs` — the
recorder and its event records — and the engine's `_recorder?.Record(...)`
sites are still compiled. Three reasons: a null recorder makes every site a
no-op, which was already the production path outside audits; the engine tests
still use the recorder to pin engine facts (phase ladder, determinism,
candidate widening, phase ordering — recorder-vs-no-recorder parity included);
and cutting twenty sites out of the search loop is a behavior risk taken for
nothing. No caller in the application creates a recorder any more.

## The inline deletions (small call sites, recoverable from the detachment commit)

- `Views/ContrapuntalStylesWindow.xaml.cs` — the `LastSearchReplay` property,
  the recorder creation in the audit retry loop, the `traceRecorder:` argument
  to `Deploy`, the D39 dead-end replay block, the success-path handoff block,
  and the dead-end dialog's sentence pointing at the replay strip.
- `Views/MainWindow.xaml.cs` — the `BeginSearchReplay` handoff inside the
  `PieceComposed` handler.
- `Views/PianoRollView.xaml.cs` — two `EndSearchReplay()` calls
  (LoadComposition / UnloadComposition) and the D41 arrow-key stepping block.
- `Views/Controls/NoteChannelLane.xaml` — the `SearchReplayCanvas` overlay
  canvas (z-index 3, between NotesCanvas and PitchOverlayCanvas) and its
  comment; `.xaml.cs` — its two size-sync lines and the redraw-on-rescale call.
- `Tools/help-audit.ps1` — the `search-replay` entry in `$ExtraTopicFiles`.

## To reattach

Reverse the table and the list above: move the files back to their original
paths, paste the fragment back into `PianoRollView.xaml` before the
"Keyboard + Timeline" comment, restore the call sites from the detachment
commit's diff (`git show` on the commit titled "D140: Search Replay detached"),
and delete this folder. The producer side needs nothing — it never left.

## Drift since detachment

- Ruling C43 first amendment (2026-08-12) removed the SeamBacktrackingLimit
  everywhere live: the JointVoiceSearchRequest field, the dead-end record's
  seams-used/allowance pair, the agent definition's field, and the
  SeamBacktrackingLimitExhausted cause (renamed SearchSpaceExhausted).
  This folder's handoff record, view partials, and model tests still name
  them; reattachment would have to rework those references.

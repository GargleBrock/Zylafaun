# First Composition — Two-Voice Cantus-Firmus Piece (Plan)

**Status:** ✅ BUILT — all 6 steps done and green (2026-07-01). The first machine-made composition
exists and plays: asset `'2'` → 12-leaf phrase form-tree (first real `Sheaf.Express()`) → tasteless
caller fills each leaf → two-channel piece, auditioned from Inspector button **3**. 16 new tests green
(incl. real-asset integration); full suite 1795 pass / 2 pre-existing fails (not from this work).
Code under `Services/Composing/` + `Tests/Zylafaun.Tests/{PhraseSpanExtractor,FormTreeBuilder,CantusFirmusPieceComposer}Tests.cs`.
Follow-ups below (§8).
**Started:** 2026-07-01
**Goal:** The first actual machine-made composition — a **two-voice cantus-firmus piece** in which
the tasteless caller (`IdiotCaller` + `CounterpointTechnician`) constructs the accompanying voice,
and that voice is seated in a real **sheaf-node form-tree** whose leaf spans come from the CF's own
chant phrase structure.
**Model:** faithful to `IDIOM_FORM_SURFACE_MODEL.md` — idiom→form→surface, forward-only. See also
`CONTRAPUNTAL_GENERATOR_DESIGN.md` (the counterpoint engine, ISS-082) and ISSUES.md ISS-083.

---

## 0. What this piece is (and isn't)

- **Is:** genuine tree structure *above the note* — the CF's phrasing is the formal skeleton, which
  is exactly what a cantus-firmus setting does (the CF governs the whole). Idiom (modal) declared,
  form (the CF's phrase tree) supplied by the generator, surface (both voices) realized into slots.
- **Isn't:** independent inter-tree negotiation. At 1:1 the two voices share a division (the model's
  *consistent co-division*, §3.5.1), so the caller fills leaves with **no** cross-tree
  Push/Defer/Fail. That is the model's cheap case, correct for piece #1. Florid / Case-2 negotiation
  (model open point #9, counterpoint Stage 5) stays future.

---

## 1. Decisions locked this session (2026-07-01)

1. **Two voices, CF + tasteless caller.** The accompanying voice is built by `IdiotCaller`
   (proposes every ambitus pitch, keeps the technically cleanest) over `CounterpointTechnician`
   (scores one note, never chooses). Both are built, pure, and green (ISS-082).
2. **CF supplied as an asset by the user** for this first test — a `MelodyAsset`.
3. **CF carries its generator (recipe).** `MelodyAsset.Recipe != null` (ModalChant). This is the
   "melody + generator" asset form: its structure travels with it, so reading its phrase boundaries
   is **generator provenance, not surface inference** (model §0 forward-only is not breached).
   - *Provenance rule (for later, general case):* CF **with** generator → read structure from the
     generator record. CF as a **bare voice channel** (no generator) → the system must **ask the
     user** to parse it into spans (the human supplies the form; the machine never infers it).
4. **The form is a real tree from the declared form**, not a flat line. The tree's complexity comes
   from the **form**, and the caller fills its leaves — it never sees the whole piece. (Chosen over
   "flat line in one sheaf node," which would fight the caller's tasteless design.)
5. **Leaf granularity = phrase level.** The CF's chant tree is Suite→Unit→Phrase→Word; the
   form-tree leaves are the **phrase** spans (the natural cantus-firmus unit — one phrase = one
   contrapuntal arc).
6. **Tree mechanism = the first real `Sheaf.Express()` run.** `Express()` (parent segments into
   contiguous children) exists but has **never been called** anywhere in the codebase. This piece
   makes it the first real use. (Chosen over the safe `AddChild` path — accepting the probe cost;
   see §4 step 3 risk.)

---

## 2. The pipeline (6 steps)

| Step | What it does | State |
|---|---|---|
| 1 | User supplies CF as `MelodyAsset` with recipe | ✅ exists (7 real assets on disk) |
| **2** | **Read phrase form-spans from the CF** (provenance reconstruction) | ✅ **BANKED AS CODE** (§3) — `PhraseSpanExtractor` + 6 green tests |
| 3 | Build the form-tree via the first real `Sheaf.Express()` run | ✅ **BUILT + GREEN** (§4) — `FormTreeBuilder`, gap-absorption (a), 6 tests |
| 4 | Partition CF `VoiceEvent`s to the leaf spans | ✅ **DONE** — `CantusFirmusPieceComposer` slices CF notes by leaf span |
| 5 | `IdiotCaller` fills each leaf independently (seed per leaf) | ✅ **DONE** — per-leaf seed `baseSeed*31+i`, 1:1, deterministic |
| 6 | Assemble both voices to a playable surface | ✅ **DONE** (§5) — `PieceAssembler` → 2-channel `Composition` + chronon playback |

**Discipline (from step 2's success):** probe each load-bearing unknown *in isolation* before wiring
it into the composition. Steps 3 and 6 are the remaining unknowns; each gets its own probe/test.

---

## 3. Step 2 — PROVEN (2026-07-01)

**Goal:** read contiguous, note-aligned phrase spans (chronons) from a generator-backed CF asset.

**What did NOT work — the recipe durations alone.** The recipe tree (`Recipe.Suite` → Unit →
Phrase → Word, each with a proportional `Duration`) is a **layout sketch, not a partition**. For
asset `'2'`: `Suite.Duration=145.5`, Σunits=120, Σphrases=115 (three totals disagree); `Unit[3]`
(~18%) has **zero phrase children**; no single factor maps `Duration`→`TotalChronons`; `Bars` (36
metric measures) are not phrase segments. The durations cannot tile the CF. (Tracked as **ISS-083**:
a later post-generation reconciliation would write realized chronon spans back onto the recipe nodes,
making this a direct field read. Deferred — not blocking.)

**What DOES work — note-level provenance (exact).**
- Each surface `ZyNote` carries `ProvenanceSourceWordId`.
- Each recipe **word** node carries `NodeId`.
- Join (normalize both ids: strip braces/dashes, lowercase): **17/17** surface word-ids resolved to
  a tree phrase for asset `'2'`.
- Sweep notes in **absolute-time order**; start a new span each time the phrase index changes.
- Result: **12 contiguous phrase-run leaves** reaching `TotalChronons` exactly. Gaps between runs are
  the inter-phrase **rests** (~a quarter-note each), which legitimately belong to no phrase.
- Run sequence `(0 1 2)(3 4 5)(3 4 5)(0 1 2)` — **12 runs from 6 distinct phrases**: the surface
  **reuses** phrase nodes (reprise structure). This is *richer* than a flat phrase list, not a defect;
  the accompanying voice inherits an AABA-ish shape.

**Probe artifact → now CODE (2026-07-01).** The reconstruction was first verified read-only in
PowerShell against `%LOCALAPPDATA%\Zylafaun\MelodyAssets\GlobalMelodyAssets.json` (all 7 assets are
ModalChant with a recipe + phrase nodes), then banked as `Services/Composing/PhraseSpanExtractor.cs`
(input: `MelodyAsset`; output: ordered `PhraseLeaf` list = `(PhraseNodeId, ChrononSpan, RunIndex,
NoteCount)`). Tests: `Tests/Zylafaun.Tests/PhraseSpanExtractorTests.cs` — 6 green, incl. an integration
test that runs against the real on-disk asset `'2'` and asserts **12 runs / 6 distinct phrases / tiling
to `TotalChronons` exactly / reprise (P0 reused at run 0 & 9, P3 at 3 & 6)**. Synthetic tests carry the
contract when the local store is absent (CI-safe).

**Provenance implementation note (correction to earlier field guesses):** the surface word-id is NOT a
flat `ProvenanceSourceWordId` field on `ZyNote`; it lives on `ZyNote.ProgenitorLink` (a
`ProgenitorLink?` struct) as `.SourceWordId` (a stringified Guid, "N" format). The recipe word node id
is `ChantTimelineNodeSnapshot.NodeId` (a `Guid?`). Normalization = parse both sides with `Guid.Parse`
(handles "N"/"D"/braces/case in one step). Pitch is `ZyNote.MidiNoteNum`; sweep on `AbsoluteStartTime`.
Notes enumerated via `bar.Notes` over `asset.Bars.OfType<ChannelBar_Voice>()`.

**Data facts to carry into code:**
- Store path: `%LOCALAPPDATA%\Zylafaun\MelodyAssets\GlobalMelodyAssets.json` (top-level JSON array).
- Event provenance fields: `ProvenanceSourceWordId`, `ProvenanceSegmentKind`, `ProvenancePhraseComponent`,
  `AbsoluteStartTime`, `MetricChronons`.
- Recipe root: `MelodyAsset.Recipe.Suite` (`ChantSuiteNodeSnapshot`), recursive `.Children`
  (`ChantTimelineNodeSnapshot`), node `.Kind` ∈ {Suite,Unit,Phrase,Word,Generic}, node `.NodeId`.
- Inter-phrase gaps are rests: the form-tree must decide to either absorb each rest into an adjacent
  leaf or carry small rest-spans between leaves (a small choice at build time).

---

## 4. Step 3 — the form-tree via `Sheaf.Express()` (UNVERIFIED — next probe)

**Goal:** segment `Composition.RootSheaf` into the step-2 phrase spans as contiguous child sheaves —
the first real exercise of `Sheaf.Express(children, validateContiguity: true)`.

**Why it's a real unknown.** `Sheaf.Express()` is **defined but never called** anywhere in the
codebase. The two ways sheaf trees actually get built today are:
- `ChantDeepStructureProjector` — walks a pre-existing `ChantTimelineNode` tree and calls
  `parent.AddChild(sheaf)` level by level (chant-specific, not general).
- `DeepStructureGenerator` — explicitly a **"LEGACY PLACEHOLDER… fake sheaf hierarchy… for
  visualization testing."** Not real.

So `Express()` has no proven caller. `Sheaf` IS a `DeepStructureNode` (temporal span: `Offset`,
`Length`); `Express` clears children, `AddChild`s the new ones, and `ValidateChildren()` requires
they be **contiguous and sum to parent length**.

**Probe (do in isolation, like step 2):** build a `RootSheaf` of length `TotalChronons`, feed it the
12 phrase spans as child sheaves, call `Express(children, validateContiguity: true)`, assert it
accepts (contiguous, sums to length) and yields 12 leaves.

**Known risk to resolve in the probe:** the phrase spans have **rest gaps** between them (§3). Raw,
they are NOT contiguous and will FAIL `ValidateChildren()`. The probe must settle the reconciliation:
either (a) extend each leaf to absorb the trailing rest so leaves abut, or (b) insert explicit
rest-span leaves, or (c) relax/҂configure contiguity. Decide against real numbers, not in the abstract.

**RESOLVED (2026-07-01) — option (a), leading-edge absorption.** Built as
`Services/Composing/FormTreeBuilder.cs`. Measured gaps on asset `'2'`: an inter-phrase rest before every
run — the small gap is exactly a quarter-note (`490497638400`, ×1), with ×3.5 and ×4 gaps at phrase-group
boundaries; the runs already reach `TotalChronons` exactly (verified, diff = 0). Each leaf `i` is seated
as `[end of leaf i-1, end of leaf i's last note)`, first leaf from 0 — so each phrase absorbs its LEADING
breath and the children abut and sum to root length. Chosen over (b)/(c) because it keeps leaves **1:1
with phrase runs** (what the caller fills — a rest-leaf has no phrase arc) and does not abandon the model's
contiguity invariant on `Express()`'s first real use; musically the inter-phrase rest is the breath BEFORE
a phrase, so folding it into that phrase's leading edge is honest for a cantus firmus. The first real
`Sheaf.Express(children, validateContiguity: true)` call in the codebase lives here and is green, incl. an
integration test that builds the 12-leaf tree from real asset `'2'` and asserts contiguity + exact tiling.
`FormTreeBuilder.Build` returns `FormTree(Root, IReadOnlyList<FormLeaf>)`, each `FormLeaf` pairing the
source `PhraseLeaf` (raw note span) with its seated `Sheaf` (gap-absorbed span) — so step 4 partitions CF
events into the same leaf without re-deriving the map.

---

## 5. Step 6 — asset → composition → playback (UNVERIFIED — the deferred recon question)

**This is the "something else" from earlier planning.** ISS-082's prior-session notes list it as
**recon question (b)**, dispatched to Explore agents that "did not report before shutdown." Never
answered. It is the gap between *generated* and *audible*.

**What must be found (read-only recon first):**
1. How a `Composition` is constructed in code (root sheaf, channels, measures).
2. How a `MelodyAsset`'s notes get **placed onto** a composition's surface channels/measures
   (the asset is a free-floating `LocalResource` bar list; something splices it in).
3. What drives **playback** — the FluidSynth backend — and whether the app holds a "current/active"
   composition that transport plays.
4. The two-channel question: the CF voice and the caller's voice must land on **two** channels so
   they sound together.

`CounterpointAssetAdapter.WriteFreeVoice` already produces a `MelodyAsset` for the free voice, so the
per-voice asset shape exists; the gap is purely asset→composition→transport.

**ANSWERED + BUILT (2026-07-01).** Recon (two Explore agents) mapped the path; `PieceAssembler` is the
result. Findings:
1. `Composition` is built with `new Composition(surfaceChannelCount, initialMeasureCount)`; it holds a
   `RootSheaf`, per-channel `ChannelMetadata`, and a `Measures` grid. Two surface voices via
   `surfaceChannelCount: 2` (Soprano/Alto default names).
2. **Playback time base — the load-bearing catch:** the composition-mode converter
   (`PerformanceTimeConverter.FromZyNote`) treats the duration field as **PPQ ticks** (÷ `TicksPerQuarterNote`,
   480). Our voices are in the **chronon** base (`CHRONONS_PER_QUARTER_NOTE`, ~4.9e11), so that path would
   play absurdly long notes. The correct path is the **workspace** one:
   `ScheduledPlaybackService.PlayWorkspaceNotesAsync` → `PerformanceTimeConverter.FromZyNoteChronon`, which
   divides by `CHRONONS_PER_QUARTER_NOTE` **and** honours each note's `Channel`. So two channels sound
   together with correct durations through the workspace transport — no `Composition` needed for audio.
3. `PlaybackEngine` self-initializes a `SoundfontPlayer` from a resolved `.sf2` (`TryApplySettings` /
   `GetMelodyPlayer`); the Inspector button constructs one lazily.
4. Two-channel question: `ZyNote.Channel` (0 = CF, 1 = free) flows straight through
   `FromZyNoteChronon` → `ScheduledNote.Channel` → `SoundfontPlayer.NoteOn(channel, …)`.

**Decision (scope for piece #1):** we build a genuine two-surface-channel `Composition` object (the
plan's "however trivial, so it exists as a real playable object") but **audition via the flat chronon
note list**, not by splicing notes into the composition's metric measure grid — that bar-slicing is a
larger, separate concern not needed to hear the piece. Both voices play on the same Diapason voice-proxy
program (distinguishable by register); a per-voice timbre is a trivial future `SetProgram` call.

---

## 6. Build order — ✅ ALL DONE (2026-07-01)

1. ✅ **Bank step 2 as code** — `Services/Composing/PhraseSpanExtractor.cs` + tiling/reprise tests.
2. ✅ **Probe + build step 3** — `Services/Composing/FormTreeBuilder.cs`, first `Express()` run;
   rest-gap contiguity resolved by leading-edge absorption (§4); tests.
3. ✅ **Recon + build step 6** — `Services/Composing/PieceAssembler.cs`; two channels; hearable (§5).
4. ✅ **Wire the middle (steps 4–5)** — `Services/Composing/CantusFirmusPieceComposer.cs`: partitions
   CF to leaves; `IdiotCaller` fills each leaf (seed `baseSeed*31+i`, determinism preserved);
   concatenates the free-voice slices.
5. ✅ **Trigger** — Inspector button **3** (`BtnTestRoutine3_Click`), logging to the Inspector log
   (never a MessageBox), then plays the two voices.

**Not in scope for piece #1:** florid species, Case-2 symmetric counterpoint, inter-tree negotiation,
the live `ICantusFirmusCommissioner` (CF is user-supplied here), and the ISS-083 recipe reconciliation.

---

## 7a. Score into the piano roll (2026-07-01, after first audition)

User feedback on the first audition: "sounds terrible but a good start" — and the real next step is
NOT better sound (the greedy caller is fine for what it tests) but progress toward the actual workflow:
the user creates a composition, specifies an asset, the system builds it — and the score must be
**readable in the piano roll**, not just audible.

**Done:** `PieceAssembler` now actually SPLICES both voices onto the two-channel `Composition`'s
channels/measures (was: built an empty container + a flat list). Key facts: the measure grid is in the
CHRONON base (`Measure.CalculateDuration` uses `CHRONONS_PER_WHOLE_NOTE`), same as the notes — no
conversion. A note crossing a barline is SPLIT into per-measure segments joined by tie flags (reads as
one note; the playback merge re-fuses it). `AssembledPiece` now carries `CfChannelIndex`/`FreeChannelIndex`
(read from `GetSurfaceChannelsByScoreOrder`, since a Foundation channel offsets the surface indices).
Inspector button 3 raises a new `FirstCompositionBuilt` event; `MainWindow.WireInspectorFirstCompositionToPianoRoll`
loads it via the SAME path as a newly-created composition (`vm.Composition = comp; pianoRollView.LoadComposition(comp)`).
Test `Assemble_PutsCfAndFreeOnSeparateChannels` asserts the notes are present in the composition's measure
grid (the readable side), partitioned across two channels. **Visual confirmation (score renders both
staves) still needs an eyeball in the running app** — the data path + UI wiring are proven/mirrored but
the render itself was not observed headlessly.

**Next toward the workflow:** a user-facing entry point to pick WHICH asset is the CF and trigger the
build (button 3 currently hardcodes asset `'2'`).

## 8. Follow-ups (surfaced while building; none blocking)

- **Free voice is greedy/local** (the tasteless caller by design): asset `'2'` gave 11 technique strains
  across 166 notes — mostly consonant (fifths/sixths/thirds/octaves) with a few dissonances where the
  greedy per-note pick had no clean option. That is a faithful "idiot" baseline, not a defect; a caller
  with lookahead / taste is the future work ABOVE the technician.
- **Per-voice timbre:** both voices currently share program 0 (Diapason proxy). A one-line
  `SetProgram(FreeChannel, …)` would separate them by ear if desired.
- **Composition surface splice:** the notes are auditioned from the flat chronon list; splicing them
  into the two-channel `Composition`'s metric measure grid (so the piece opens/edits in the piano roll
  as a real composition) is a clean separate task.
- **A-metric CF:** `PhraseSpanExtractor` and the composer handle metric assets only (assets `'1'`/`'2'`).
  A-metric CFs (`'3'..'6'`) need the a-metric bar/event read path first (mirrors the counterpoint
  adapter's a-metric `NotSupportedException`).
- **ISS-083** would turn step 2's note-provenance reconstruction into a direct field read.

---

## 7. Open threads referenced

- **ISS-082** — the counterpoint engine (Stages 0–3 built; Stage 4 UI blocked, independent of this).
- **ISS-083** — post-generation recipe/surface duration reconciliation (would simplify step 2's read).
- **IDIOM_FORM_SURFACE_MODEL.md** — open point #1 (slot/role latent-but-unnamed), #8 (given/fixity
  data-model), #9 (inter-tree obligations — the florid/Case-2 future).
- **`large_scale_phenomena_palestrina_byrd_lassus.md`** — the aesthetic frame: structure above the
  note (point of imitation, sectional form, cadence regime) lives in the FORM, not the note-picker.

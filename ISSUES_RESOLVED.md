# ISSUES_RESOLVED.md — closed issues and historical records

Created 2026-07-16. Everything here was moved VERBATIM out of ISSUES.md: resolved
issues, completed-feature notes, old session handoffs, and superseded diagnosis
trails. Nothing is edited; conditional "revisit only if" tails stay inside their
sections. New closures are appended under "Resolved issues" in the commit that
closes them.

## Resolved issues

### ISS-283 — an asset longer than 128 bars loses the bars after the 128th when it is saved from the piano roll (2026-12-31)
**Closed:** 2026-12-31 on the piano-roll thread by D618, his "Fix that." The limit is taken away.
**Status:** 🔴 OPEN, nothing built. Found on the piano-roll thread while ISS-282 was tested on a copy of his library.
**Priority:** HIGH: it loses his work with no message.

**What happens.** The piano roll opens at most 128 bars of an asset and says nothing. Save then stores
what the roll holds, so the bars after the 128th are gone from the library.

**His library, 2026-12-31:** two of 19 melodies are longer: "W4HIW" (144 bars) and "Chanty-2" (134).
Both are still whole. Until this is repaired, opening them is safe and saving them from the roll is not.

**The cause.** The number 128 stands twice: `PianoRollViewModel.GetRenderableMelodyBarCount` and the
constructor of `InputWorkspace`. Why it was set is not written anywhere that was found.

**To decide.** Take the limit away, or raise it; either way a Save never stores fewer bars than the asset had.

### ISS-282 — an asset without a metre is lost after it is saved from the piano roll (2026-12-30)
**Closed:** 2026-12-31 on the piano-roll thread by D615, his "yes, repair the lost chants, then run it". A chord in such an asset (point (2) at the end): none can be entered, D616, his "chants can't have chords".
**Status:** 🔴 OPEN, nothing built, ON HOLD UNTIL 2026-12-31 at his word of 2026-12-30, night: "hold off work on that
fault for tomorrow. Put it in issues and have it put in front of my face tomorrow." PUT TO HIM 2026-12-31, 8:22, in the
full-merge tab; mend it at his yes. Found on the piano-roll thread while D613 was tested; older than D613.
**Priority:** HIGH: it loses his work with no message.

**What happens.** An asset without a metre (a Solesmes or semiological chant, a Byzantine one) is
opened in the piano roll, changed and saved with the roll's Save. In that run of the program it
is there. The next time the library's file is read (the program started again, or another copy
having written the file) the asset is missing from the list, and the next save of ANY melody
writes the file without it: then it is gone for good.

**The cause, tested.** `PianoRollViewModel.LoadMelodyAsset` turns the asset's `ZyAMNote`,
`ZyAMRest` and `ZyAMArtifact` into `ZyNote`, `ZyRest` and `ZyArtifact` for editing. Save stores
those (`SnapshotAssetBar`) and keeps the asset's kind Ametric. On reading, `CompositionMapper.FromDto`
makes a `ChannelBar_AMetricVoice` of each bar, whose `AddEvent` refuses a `ZyNote` with an
exception; `MelodyAssetManager.LoadAssets` skips the asset and writes one line to the debug
console, which he cannot see. Tested through a library file in a scratch folder: the generated
asset is read again (2 events), the one saved from the roll is not.

**His library** (`GlobalMelodyAssets.chronons-2026-11-06.json`, read 2026-12-30): 19 melodies, one
without a metre ("Byzy test1"), and it reads. Whether one was lost this way before is not known.

**What is to be decided when it is mended.** (1) Save writes the events back in their own kinds,
or the reader takes both kinds (assets saved wrongly and still in the file would then open).
(2) What becomes of a chord entered in such an asset: a bar without a metre has no form for one.
(3) In any case an asset that cannot be read must not vanish: a message box names it, and it
stays in the file as it is.

### ISS-275 — Help cards that still cannot be edited on the card: 20 windows and controls, and 41 cards more that refuse a save
**Closed:** 2026-12-27 in the Navigator tab, by D595 second amendment (his "yes, repair all the remaining help cards in one pass"): both kinds are repaired, no file is left on the list, and the test that counted them now allows none.
**Status:** 🟡 OPEN, counted 2026-12-27 on the Navigator thread at his "determine if it's an isolated problem or more widespread" (D595 first amendment). Whether the rest are converted in one pass or as each window is worked on (D595's rule) is his to say; asked 2026-12-27.
**Priority:** Medium (the session's setting, his to change).

**Kind 1: the card's words stand in the code.** 21 files, 20 windows and controls; the list is `NotYetEditable` in `HelpCardsAreEditableTests`. Three windows show NO pencil: Harmonic Flow Analysis, and the two MIDI import windows (voices, keys). The other 17 show the pencil, and Save says that the edit shows in this run only: the textures list, the texture timeline and the order lists of the Counterpoint Agent Studio; the fixed lanes of the Composition Initialization window; the two settings lists of the mode features editor; the palettes' buttons; the sliders beside the velocity and function lanes; the chant form timeline's Contrafactum; Add bars; the open and save window; New span, the span box and the sequence name box; Rhythm Tuning; the motivic tone row window; the Rhythm Studio. THE REPAIR: the words go into a help page under keys and the control gets `HelpCard.SetParts`, as in this window and the Style Library.

**Kind 2: the card's very words stand on another card too.** 41 cards in 7 files, of the 472 written in XAML: Audio Settings 16, Shared Settings 18, Sketch 2, the bar's signature window 2, the new asset's name box 1, the two rhythm tuning windows 1 each. Mostly a row's name and the control beside it. They show the pencil; Save finds the words twice and writes nothing. The other 431 were each saved once in a copy of the project, by the program's own writer. Until 2026-12-27 no test counted these; `CardsSharingTheirWords` in the same test file now does. THE REPAIR PROPOSED: Save writes the edit onto every card that holds the same title and words, in one change to `HelpCardSource.WriteBack`; the two cards of a row then stay alike.

### ISS-268 — A saved Counterpoint agent holds no seed: it is to hold the seed of the last audit made before it was saved (ordered 2026-12-15, D583 third amendment)
**Closed:** 2026-12-17 in the counterpoint tab, built by D583 fourth amendment (that entry names the choices made on the two points left open below).

**Owner:** the counterpoint thread (its files were being worked on that afternoon, so it was not built in the Byzantine tab, where he gave the order). **His words:** "The one concession in that direction that we will make is to initialize it with the seed that generated the last audit before saving." No audit, and no link to one, is saved with the agent. **Today:** `CounterpointStyleAgentDefinition` has no seed, `SaveAgentToLibrary` writes none, and `LoadAgent` (`Views/ContrapuntalStylesWindow.xaml.cs`) leaves the Seed box as it stood. **To build:** a seed on the agent, written at Save from the last audit's (`_lastAuditedSeed` will not do as it stands: it holds the last seed TRIED, a dead end's or a stopped run's included, and it is not cleared when another agent is loaded; the seed wanted is the one that made the last finished audit); `LoadAgent` puts it in the Seed box; an agent with none leaves the box as it is. **His to decide there, if it matters:** what is saved when no audit has been made of the agent (nothing, or the Seed box's number), and whether the seed also starts the Apply Counterpoint Agent box.

### ISS-267 — A piece the Counterpoint agent writes does not carry its generator: the composition file names neither the agent nor the seed (found 2026-12-15)
**Closed:** 2026-12-15 in the Byzantine tab, nothing built: by D583 second amendment the agent itself is the asset, and a piece it generates in the studio is an audit, whose agent and seed its Asset Testing record already holds. The last sentences below (the ruling "yes" and what it asked for) are replaced by that amendment.

**Owner:** the counterpoint thread. Found by the Byzantine thread while carrying out D583 ("the generator is saved with each generated melody ... Generally, this should be the case for all generators"). Every other generator saves its settings with what it makes. The agent writes its notes into a composition and makes no asset; the composition's file keeps the tree and the plan (D508) but not which agent wrote it, with what settings, or from what seed. The Audit record keeps them, apart from the piece. **Cost today:** a piece saved and opened later cannot be composed again or changed from its agent unless its Audit record still stands. **RULED 2026-12-15 (D583 first amendment):** "yes, it should carry its agent and seed." To be built by the counterpoint thread. **Still to be put to him there, before building:** the agent can be applied to spans of one composition, so the agent and seed are kept for each span written, or once for the piece.

### ISS-111 — Regenerate-from-recipe reproduces the NEXT iterate, not the captured piece (duration feedback)
**Closed:** 2026-12-09 in the chant tab, by D294 hundred-and-sixth amendment (his "yes, fix it"): the walker makes a word with as many notes as the word already has, and reads its timeline length as its note count only when it has none; the same tree with the same seed now gives the same notes (every mode, Walker and Profile), and a recipe saved after a generation gives back that generation's notes (`RegenerationKeepsNoteCountsTests`). Option (b) for the walker's words, as the ninetieth amendment ruled it for the Profile's.
**Status:** 🔴 Open — found 2026-07-16 while building the user-ordered invariant tests. Engine
behavior NOT changed; the direction is the user's call.
**Priority:** High (sits directly on the seed-reproducibility contract).

**The finding (diagnostic-proven, session of 2026-07-16):** `GenerateMelodies` is not idempotent
on the same tree. Node Durations BOTH feed the walk AND are overwritten by the post-generation
duration write-back, so two consecutive runs over the same tree with the same seed differ. A
recipe captured after generation therefore stores the post-write-back durations, and regenerating
from it reproduces the FOLLOWING run — not the piece the user audited. Evidence trail:
- Fresh three-unit tree (all durations 1.0), seed 4242: run A ≠ immediate rerun B.
- A recipe captured post-A, restored onto a fresh root and regenerated, equals B exactly. So
  **same state + same seed → same output HOLDS**, and the recipe captures the complete
  generative state (now pinned in `RecipeSeedDeterminismTests`, at both the schematic and the
  emitted-surface level).
- Resetting ONLY the durations back to 1.0 after run A makes the rerun equal A — **duration is
  the sole feedback driver**; nulling only `LastSchematic` changes nothing.

**What this does NOT yet establish:** whether the real studio workflow is affected. Stored assets
HAVE reproduced from recipe+seed before (the ISS-077 tritone reproduced exactly from the store),
which may mean real trees sit at a duration fixed point by capture time, or that the studio path
differs. Check against a real stored asset (`GlobalMelodyAssets.json`) before any engine change.

**The user's options (recorded, not decided):** (a) the recipe captures PRE-generation durations,
so a stored recipe reproduces the audited piece; (b) generation stops reading the durations it
also writes (ISS-083's reconciliation direction); (c) accept and document, if real assets prove
to be at the fixed point. Relates: ISS-083, ISS-054, ISS-037 (seed-reproducibility-invariant).

**2026-11-02 (chant thread):** D294 ninetieth amendment rules that once the word-morphology
profile is connected, the profile draws every word's note count and the generator no longer reads
a word's timeline length as its note count — option (b) for the note count. Whether the
written-back lengths feed anything else in the walk is checked at the connection; this issue stays
open until then. CONNECTED the same day (ninety-fifth amendment): on a profile suite the profile's
words come out the same on the first run and after the write-back (measured on default trees);
the walker's words — on walker suites, and the kinds the walker keeps on profile suites — still
read the length, so the loop stands for them.

### ISS-263 — The Palette Creation Studio's help calls the buttons of one type on a palette "its type's group", a second meaning of "group" (2026-11-21)
**Closed:** 2026-11-27 in the palette tab, by his answer to the wording put to him: yes, use "the buttons of its type". Recorded as D252 tenth amendment. Changed in every place named below, in the comments of the palette code, in the method `PaletteReference.GroupKey` (now `ButtonTypeKey`), in two test names and in LOOSE_ENDS row 0gs step 5; no behavior changed.
**Status:** 🔵 OPEN — **Priority: Low.** Filed under his standing "not now means file it"
order, from his words of 2026-11-21: "I want to address that the next time we work on the
Palette Creation Studio." Filed by the Composition Initialization tab. NOT CHANGED.
**Take it up:** at the start of the next work on the Palette Creation Studio (the palette
thread, `Branches\Zylafaun-palette`, card PALETTE), before anything else there.
**What it is:** since D521 third amendment (2026-11-21) "group" names a section of the symbol
vocabulary, a SYMBOL GROUP (Modes, Meters, Tempo Markings ...), and the same window's help now
uses it in that sense (the Library Attribute list is ordered by symbol group; its Search box
reads the symbol's group). The window's help also uses "group" for the buttons of one type
standing together on a palette, a second meaning (his rule: one term, one meaning). Where:
`Help/Content/palette-creation-studio.md` lines 23-24 ("a new button joins the end of its
type's group, and the arrows move a button within its group only") and line 89 ("at the end
of its type's group"); `Views/Dialogs/PaletteCreationStudioDialog.xaml`, the help cards of
Add ("goes at the end of its type's group", "so the groups can be told apart") and of the
two arrows above the palette ("within its own type's group", "the first button of a group
cannot move earlier", "the last button of a group cannot move later"). Code comments in the
palette code may say the same; they follow whatever he decides.
**What its absence costs today:** nothing breaks; a reader of that page meets "group" in two
senses a few lines apart.
**His to decide:** the wording. Put to him on 2026-11-21, not answered: say "the buttons of
its type" in place of "its type's group" ("joins the end of the buttons of its type"; "the
first button of its type cannot move earlier"), or another word of his.

### ISS-261 — The color window's background: a Note Lanes / Contrast button, and the channel colors as a staircase of notes in lanes a third as high (D522 first amendment, 2026-11-18)
**Closed:** 2026-11-20 by the build of D522 first amendment, his "build the new background" in the sketch tab: `Views/Dialogs/PaletteNoteStaircase.cs` holds the staircase's geometry and is tested without a window (`ChannelColorDialogTests`); the window's Contrast / Note Lanes button replaces the Background list. His audition is LOOSE_ENDS row 0ju step (5); his reservation ("it may be more complicated than that") is to be looked at there.
**Status:** 🟡 OPEN, **Priority: Low** — filed 2026-11-18 by the sketch thread at his words: "Put that in issues for something we need to build a test for and fix. Not high priority." NOT BUILT.

**What to build.** Ruling D522 first amendment in `RULINGS.md` holds his words, the readings and the measurement; in short: in `Views/Dialogs/ChannelColorDialog.xaml(.cs)` the `BackgroundList` DropList becomes a `SplitBorderToggleButton` reading Note Lanes / Contrast; Contrast shows the color being chosen as now; Note Lanes draws rows a third of `NoteLaneRowHeight` (14) and the channel colors as notes, each a twelfth of the palette's width, each a semitone above the last and half a note later, turning down at the top row, stopping at the bottom or the right side.

**The test.** Put the staircase's geometry in one function (palette width and height, row height → each note's left, width and row) and test it without a window: a note is a twelfth of the width; each starts half a note after the one before; each is one row above it while climbing; the turn at the top row; the last note stops at the right side or the bottom.

**Decided 2026-11-18:** Contrast is today's "The color being chosen" (the new color fills the whole area behind the squares); Plain goes. In Note Lanes the notes take the squares' place, lanes and colored notes only — his words "let's start with 2, though it may be more complicated than that", so show it to him and look again. Readings that follow (a click on a note starts from its color; the channel being colored has white-bordered notes; no numbers on the notes) are in the ruling, his to change.

**Noted.** With today's 112-pixel palette the climb ends one row short of the top, so the turn down will not show unless the palette grows.

### ISS-183 — Retire the debugging-period corpus cantus-firmus supply when the rebuilt chant generator lands
**Closed:** 2026-11-08 by D221's first amendment, his "the chant generator is now restored. Remove that dependency on the chant corpus itself": the Audit click and the two tools commission through `GregorianCantusFirmusCommissioner` again; `CorpusCantusFirmusCommissioner`, `CorpusCantusFirmusExtractor` and `CorpusCantusFirmusExtractorTests` are deleted (counterpoint thread). The three choices below lapse with the supply.
**Status:** 🟢 OPEN, filed 2026-08-22 (branch `wip/chant-studio`) under ruling D221.
**Priority:** LOW until the rebuild nears release; then it becomes a release blocker, because
the supply it retires hands VERBATIM corpus melodies to the counterpoint engine, which
D220 forbids in the product.

**What stands.** `CorpusCantusFirmusCommissioner` (`Services/Composing/`) is wired at the
Counterpoint Agent Studio's Audit click in place of `GregorianCantusFirmusCommissioner`.
It calls `CorpusCantusFirmusExtractor` (`Services/Generators/GregorianChant/Corpus/`), which
picks one whole Cantus melody of the requested maneria, deterministically for the seed,
and wraps it as a metric, recipe-bearing, Gregorian-provenance asset: words from the
Volpiano word marks, phrases cut at a target note count, every note a crotchet, one
crotchet between phrases — the C12 normalizer then makes semibreves with a semibreve
breath per phrase. His words (2026-08-22): "this is just during the debugging period
that will allow us to continue to work on the Palestrina style counterpoint engine while
we rebuild the chant generation module."

**What it costs today.** Nothing for the debugging work; it is what makes the work
possible. Two things are not what the generator gave: the phrase partition is a
[DESIGNER] rule (target twelve notes, whole-word cuts), not a chant's own phrasing; and
B♭/B♮ is lost (the corpus parser discards the Volpiano `i` flat marker, so every B is
natural — a standing corpus-layer limitation, not this extractor's).

**What is his to decide.** The phrase rule: (a) whole melody = one phrase, (b) one
phrase per Volpiano word, (c) word-aligned cuts at a target note count (built, default
12), or a target he names. And the length window (12–48 notes) and whether a request for
an authentic mode may draw on its plagal (built: yes).

**To retire.** Switch the Audit click back to the rebuilt generator's commissioner;
delete `CorpusCantusFirmusCommissioner`, `CorpusCantusFirmusExtractor` and
`CorpusCantusFirmusExtractorTests`; delete this entry's row in LOOSE_ENDS if still
present; nothing else references them.

### ISS-253 — The Volpiano span map stops at the first character 0–7, so a melody beginning "1.." or holding an interior barline is mapped short (2026-11-07)
**Closed:** 2026-11-08 by D465's first, second and third amendments, his "yes" to each step of the repair plan he asked for: the corpus syllable reader, the counterpoint thread's given chants and the Volpiano index map all read the melody parser's own walk; the old map routine is retired; word tables version 4.
**Status:** 🔵 Open, found 2026-11-07 while answering his question about an 82-note Cauda
(the cause of ISS-249, which D465 closed by taking the word reader off this map).
Branch `wip/chant-studio`.
**Priority:** Moderate (his to re-rank)

**The fault.** `VolpianoParser.BuildPitchToCharSpanMap` (DataAnalytics/Analysis) starts after
a leading "1-" or "1--" and stops at the first character '0'–'7', the barline glyphs. A string
beginning "1.." (the catalogue's hymns, msta records) or "1i" stops at its own clef and maps
no note; a string with an interior barline (the Benedicamus melodies, mbal records, hold 6s
and 7s inside the melody) is mapped only up to it. The melody parser's walk was repaired for
interior division marks by D295 (ISS-228); this map was not. On the compiled-in catalogue the
map left 14 melodies with word division wholly or partly unmapped (10 Benedicamus, 3 hymns,
1 Alleluia), and agreed with the parser's word division on 1,211 of 1,407 records (ISS-249).

**What it touches.** Seven users still read the map: the centonization fragments
(`CantusIndexCentoFragmentSource`, `CentoFragment`, `CentoFragmentPickerProvider`,
`MarkdownCentoFragmentSource`), the syllabic scanner (`Centonization/Syllabic/CorpusSyllableScanner`),
the cantus-firmus extractor (`Corpus/CorpusCantusFirmusExtractor`, which the counterpoint
thread's given chants come through), the corpus syllable tokenizer
(`CorpusMeasurement/CorpusSyllableTokenizer`) and the text pipeline (`GregorianChantTextPipeline`).
Where a map is short, notes after its end lose their word and syllable places.

**His to decide:** whether the map is repaired (to walk as the parser does: past a leading
"1..", and on through interior barlines), or each user moved to the parser's walk as D465 did
for the word reader; and which users are checked first.

**2026-11-08 — the users surveyed (read only, nothing run), and the PLAN he asked for ("Develop
a plan for fixing those problems and present it to me").**

*Corrections to the list above.* Only FOUR parts read the map directly:
`CantusIndexCentoFragmentSource` (quotation fragments: the raw Volpiano slice and per-note
dash counts), `Centonization/Syllabic/CorpusSyllableScanner` (dash counts as slice bounds;
reached only from tests), `Corpus/CorpusCantusFirmusExtractor.MorphemesOf` (word breaks only;
live for the counterpoint thread through `CorpusCantusFirmusCommissioner`) and
`CorpusMeasurement/CorpusSyllableTokenizer.SyllablesOf` (syllable breaks only). `CentoFragment`,
`CentoFragmentPickerProvider`, `MarkdownCentoFragmentSource` and `GregorianChantTextPipeline`
do not call it. MISSED: `CorpusSyllableTokenizer` feeds `MorphologyCorpusPhraseSegmenter.Segment`
(checked by this tab: line 58), which `CorpusMorphemeKindClassifier` (line 123) uses to find
cadence ends inside phrases — Mediatio against inner Termination — so the word tables of D465
(version 3) still lean on the map; so do `CadenceCellIndexService`, the `PhraseStructureLibrary`
rows (`CorpusTemplateRowMeasurementService`) and `WalkerCorpusMeasurementService`.

*The faults, wider than first written.* (1) A string beginning "1..", "1.--" or "1i-" maps no
note (msch218, msta223, msta239, msta259); (2) the map stops at the first interior barline —
156 catalogue records, all Benedicamus (135 mbal, 21 mbar); (3) NEW: the map's backward walk
stops at a flat sign or a '.' standing between a dash run and its note, so "--ij" gives j no
dashes (79 records have "--" then a flat sign, 33 "---" then one). By reading, syllable
division is short in about 160 records; word division in fewer. Not yet run.

*The plan.*
- **Step 0, measure, change nothing.** Over the 2,132 catalogue melodies compare the map and the
  parser's walk note by note (word place, syllable place); list the records that differ; for
  each user count what would change (cadence ends found, word-table rows, cantus-firmus phrase
  breaks, fragment slices); run the counterpoint thread's fixed-seed tests to see which take an
  affected melody. Report to him before any change.
- **Step 1, the word tables first** (the studio uses them now): `CorpusSyllableTokenizer` takes
  the parser's syllable walk (`CantusMelodyParser.SyllableIndexPerNote`), as D465 did for the
  word reader. The phrase-end finder and the word-kind sorting move with it, so the word
  tables are rebuilt as version 4 and the four reports re-rendered (`CADENCE_CELL_INDEX.md`,
  `WORD_MORPHOLOGY_ROWS.md`, `MORPHOLOGY_CORPUS_ROWS.md`, `WALKER_CORPUS_DEFAULTS.md`); the
  pinned Hymn and Benedicamus rows of `PhraseStructureLibrary` updated; version 3 against
  version 4 compared row by row and the moved rows shown to him before his audition.
- **Step 2, the counterpoint thread's given chants:** `CorpusCantusFirmusExtractor.MorphemesOf`
  takes the parser's word walk (`WordIndexPerNote`). About 15 melodies in its 12–48-note window
  gain word breaks (msta239 and msta259 read today as one word: one phrase, no breath); a note
  on the COUNTERPOINT card, its audition that thread's.
- **Step 3, one walk only:** the parser's walk carries each note's place in the ORIGINAL Volpiano
  string through its clef-stripping and barline rewriting; `VolpianoIndexMapService` (the map's
  only production caller, in the app) builds the map from it; `VolpianoParser.BuildPitchToCharSpanMap`
  is retired with its test that pins the fault (`BuildPitchToCharSpanMap_StopsAtBarlineDigits`).
  This repairs the quotation fragments (off by default since D288) and the syllabic scanner.
  `CantusPitchExtractor`, a third copy of the clef-stripping, is checked and folded in or filed.
- **Step 4:** full suite; counterpoint seeds re-checked; this issue closed.

*The alternative, not recommended:* repair the old map in place as a second walk. It drifted
from the parser once already (D295 repaired the parser in 2026-09, not the map), and the map
lives in the DataAnalytics project, which cannot call the parser.

*Put to him 2026-11-08:* go ahead with the plan, in this order, starting with Step 0? He said
"yes."

**2026-11-08 — STEP 0 MEASURED** (probe `Tests/Zylafaun.Tests/obj/ZzSpanMapProbe.kept.txt`, output
`obj/zz-spanmap.txt`; it needs two temporary switches, `ZzProbeWalk`, in `CorpusSyllableTokenizer`
and `CorpusCantusFirmusExtractor`, env `ZZ_ISS253_WALK=1` for a whole-suite run — written for the
measurement, NOT committed; the probe file carries the switch code in its header comment).
- *A. Division, map against the parser's walk.* The walk covers every note of every melody, in
  both corpora. CATALOGUE (2,132 melodies, 66,565 notes): syllable division differs in 228
  melodies (1,220 syllable starts), word division in 196 (457 word starts): the map stopping at
  a barline 156 (all Benedicamus, 977 syllable starts), no note mapped 4 (118), the dash count
  lost at a flat sign or a dot 68 (125 syllable starts; word division in 37). By genre:
  Benedicamus 163 of 318, hymns 46 of 329, untagged 10, Alleluias 6, antiphons 3. CANTUS
  DATABASE FOLDER (57,155 melodies, 3.4 million notes): the map stops early in 40,479 melodies
  (its strings carry a barline at every phrase end), no note mapped 146, dash count 193. NOTHING
  reads the folder through the map today: the four reports and the word tables' folder rows are
  measured otherwise (every changed table row below is a catalogue word kind).
- *B. Phrase finding (catalogue).* Phrases 5,018 → 5,194, cuts at a cadence 2,680 → 2,840; 115
  melodies' phrases change.
- *C. Word kinds (catalogue).* 57 melodies' word units change: Body −57, Mediatio +36, inner
  Termination +29; every other kind unchanged.
- *D. The word tables.* Today's build with the map EQUALS the shipped version 3 (fingerprint).
  Built with the walk: 115 rows either way, 88 unchanged, 27 changed, all small except thin
  rows: inner Termination mode 6 (words 6 → 8, note-count table shifted 25%), Tenor mode 5
  (3 → 2, 17%), Mediatio mode 6 (3 → 4, 17%), Mediatio mode 5 (17 → 20, 9%), inner Termination
  mode 2 (37 → 40, 8%); the rest 6% or less; no row gained or lost.
- *E. The counterpoint thread's given chants* (12–48 notes, by maneria): 37 of 340 candidates
  change word division, 18 of them their phrase division. Worst: msta239 and msta259 (mode 1
  hymns: one word → 11 and 15 words, one phrase → 3); the Benedicamus candidates (mbar…) two
  words → four; the rest one word more (a lost dash count at a flat sign).
- *F. Quotation fragments* (off by default): 6,773; 142 have no Volpiano slice, all from the
  affected melodies; 799 come from affected melodies (their dash counts suspect).
- *G. The whole suite with the walk switched on* (both switches; 5,121 tests on the merged head
  dd5d7718): 2 fail, exactly the two foreseen — `WordMorphologyLibraryTests.TheNewestVersion_MatchesTheMeasurement…`
  (a version 4 of the word tables is needed) and `CorpusMorphologyMeasurementTests.Library_MeasuredRows_MatchThePipelineOutput`
  (the pinned Hymn and Benedicamus rows). No counterpoint test changes. With the switches off
  all 5,121 pass. The switches are removed again; nothing in the program changed.
- *Put to him:* go on to Step 1 (the syllable reader takes the parser's walk; word tables
  version 4; the pinned rows and four reports renewed; the changed rows shown to him)? He said
  "yes."

**2026-11-08 — STEP 1 DONE = D465 first amendment** (RULINGS, right after D465). The syllable
reader takes the parser's walk; word tables version 4 (27 of 115 rows changed, as measured in
Step 0); the Benedicamus Domino phrase preset re-measured (Density Dense, Formula
BoundaryFormulas, sequence FinalisIntonation → Cadential, 2–4 phrases; the Hymn row did NOT
move); the four reports re-rendered (they also carry older drift: not re-rendered since D465).
Suite 5,125. Left for Steps 2–3: the cantus-firmus extractor and the quotation fragments still
read the map. Put to him: the Benedicamus row's re-approval (shown with the report), then Step 2.
He said "yes." (re-approved, recorded on the amendment).

**2026-11-08 — STEP 2 DONE = D465 second amendment.** `CorpusCantusFirmusExtractor.MorphemesOf`
reads `WordIndexPerNote`; 37 of 340 given-chant candidates change words (18 their phrases);
a NOTE on the COUNTERPOINT card. Suite 5,129. Left: Step 3 (one walk only — the map built from
the parser's walk; the quotation fragments and the syllabic scanner), Step 4. Put to him: go on
to Step 3? He said "yes."

**2026-11-08 — STEPS 3 AND 4 DONE = D465 third amendment; ISSUE CLOSED.** One walk only:
`CantusMelodyParser` carries each character's place in the original string through its
rewriting (clef strip, division marks to "---", ".." to "-"); `PitchCharSpans` gives each
note's span and the dash run the walk counted (`VolpianoPitchCharSpan.LeadingDashes`, new);
`VolpianoIndexMapService` builds its map from it; `VolpianoParser.BuildPitchToCharSpanMap`
retired with its six tests (one pinned the fault), rewritten as `PitchCharSpansTests`.
`CantusPitchExtractor` (the third copy) now reads the parser's walk — checked first: identical
notes on all 61,110 strings of both corpora. The fragments and the syllabic scanner read the
walk's dash counts. Measured: quotation fragments 6,773, none without a slice (were 142), every
slice's notes equal its fragment's. Suite 5,129 green; no counterpoint test changed (Step 0, G).

### ISS-249 — The morpheme tokenizer misreads the word division of most Cantus Database records (2026-10-28)
**Closed:** 2026-11-07 by D465, his order: the word reader takes the melody parser's own walk (`CantusMelodyParser.WordIndexPerNote` / `SyllableIndexPerNote`) and the word tables are rebuilt as version 3. The cause, the span map's stop at the first character 0-7, stays open for its seven other users as ISS-253.
**Status:** 🔵 Open, found 2026-10-28 while building the Amen measurement (D294
sixty-ninth amendment). Branch `wip/chant-studio`.
**Priority:** Moderate (his to re-rank)

**The fault.** `CorpusMorphemeTokenizer.MorphemesOf` reads word and syllable
boundaries from the span map of `VolpianoIndexMapService`. Against the
melody parser's own walk (`CantusMelodyParser.WordIndexPerNote`, the walk
`SyllableIndexPerNote` already uses), the word division agrees on only 16,468
of 57,155 Cantus Database records; for example a 304-note hymn is read as 6
words. On the compiled-in catalogue it agrees on 1,211 of 1,407. The cause is
not yet found.

**What it touches.** The tokenizer feeds `CorpusMorphemeKindClassifier`, which
the word-morphology rows (`WORD_MORPHOLOGY_ROWS.md`) and the cadence cell index
(`CADENCE_CELL_INDEX.md`) run over the catalogue: the 196 catalogue records
that disagree may hold misread words in rows already ruled on. The verse
measurement and the Amen measurement use the parser's walk and are not
touched. Nothing over the database corpus uses the tokenizer today.

**His to decide:** whether the catalogue rows are re-checked, and whether the
tokenizer is replaced by the parser's walk.

**2026-11-07, found on his question about an 82-note Cauda in a generated Alleluia**
(6667 seed 29, the Melismatic Refrain; probe `obj/ZzCaudaSourceProbe.kept.txt`).
When `VolpianoIndexMapService` gives no span map, the tokenizer makes the whole
melody ONE morpheme of ONE syllable, and the classifier then counts the whole melody
as a final-syllable melisma (a Cauda). The library's Cauda rows rest on 24 units; the
82 in them (the all-modes row and mode 3) is the whole of hymn msta223 (mode 3,
Volpiano beginning `1..` where `1---` is usual; the map gave 0 spans for 82 notes),
which is syllabic, its last syllable one note — the parser's walk reads it as 20 words,
48 syllables. The 41 in the mode-1 row is likely hymn msta259 (`1.` prefix, the same
fault). A mode-1 piece draws its Cauda count from the all-modes row (mode 1 has under
30 units), so about one Cauda in twelve drew 41 or 82 from these. On the catalogue
the tokenizer collapses 739 of 2,132 melodies: 725 are 9-note incipits without word
division (every mbos, mmel, mscb, mtha record), 14 have word division (10 Benedicamus
mbal, 3 hymns msta, 1 Alleluia msch218) and the parser's walk reads all 14 with every
note, 13 of them as more than one word. Volpiano carries no durations; the even note
lengths of that Cauda are the Free Metric rhythm's. The catalogue holds no measured
Alleluia jubilus (its Alleluias are cut at 51 characters); the longest correctly read
single-syllable melisma in the library is 38 notes (InternalMelisma). QUESTION PUT:
replace the tokenizer by the parser's walk and rebuild the word library?

### ISS-245 — a voice channel's instrument field, holding the instrument's name and the key it is in: built with the piano roll's rework of how channel data is reached (2026-10-26) — ✅ CLOSED 2026-10-26: built in the MIDI thread at his word, D412 first amendment
**Closed:** the same evening it was filed. At his audition of the import's window he ruled
D411's first amendment ("I definitely need the instruments transposition key"), was asked
whether to build the field now, in the MIDI thread, and answered "yes." Built: `VoiceInstrument`
on `ChannelMetadata.Instrument`, saved with the piece; the import's window, renamed **Voices from
the MIDI file**, sets every voice's instrument and key, the key read from the track's name where
it states one (D407, built with it). The open points below were settled as the session's
choices, his to change, listed in D412's first amendment: the key a note name without the
octave; two texts, the voice's name and the instrument's; the field on every channel's
metadata; one instrument for the whole piece; shown and set only in the import's window. The
piano roll's rework of how channel data is reached is untouched and stays his for the piano
roll. Original entry:

**Status:** 🟡 OPEN, Priority: Low — filed 2026-10-26 (MIDI thread) under the not-now rule, at his
words with D412: "The way we currently access channel data is too long. We'll fix this when I
address that issue. That's for the piano roll." Do not start unasked; it is taken up with the
piano-roll thread's work on reaching channel data.

**The work.** D412: every voice channel carries a field for its instrument, with two parts — the
instrument's name and the key the instrument is in (a clarinet in B♭, a horn in G). The way the
piano roll reaches a channel's data, "too long" in his words, is reworked at the same time.

**What its absence costs today.** (1) The MIDI import's window "Voice names from the MIDI file"
(D411) writes what the user types into the voice's NAME, there being no instrument field; once
the field exists, whether that entry goes there, or there and into the name, is his call.
(2) A voice's transposition has nowhere to be stored: D412 answers the question ISS-244
(alphaTab thread) leaves open, "where a voice's transposition is stored", and the MIDI thread's
D407 (the import proposes each voice's transposition from its track's name) waits on the field.
(3) Otherwise nothing in composition mode, a reduction at concert pitch (D405 first amendment).

**Still his to decide (data-model design, D124).** (a) How the key is held: as the interval from
written to sounding pitch (a B♭ clarinet sounds a major second lower), as a note name ("B♭", the
pitch a written C sounds), or both; how octave transpositions are held (piccolo, contrabassoon,
double bass), and horn crooks with basso or alto. (b) Whether the instrument's name and the
voice's name are one text or two (a voice "Corno 1" playing the instrument "Corno in G").
(c) Whether the field is on voice channels only, or also on a-metric and percussion channels.
(d) Whether the instrument may change within a piece (a horn changing crook between movements,
a clarinettist changing between A and B♭). (e) Where the piano roll shows the field and where it
is edited, with the rework of how channel data is reached.

### ISS-166 — the post-enlargement corpus measurements have had one verification round, by their own author — ✅ CLOSED 2026-10-25: the independent audit run, two adversarial rounds, every finding ruled on or fixed
**Closed:** at his word, 2026-10-25, the morning after the audit he ordered 2026-10-24 ("let's run
the audit now"). Ten auditors, fresh sessions forbidden the analyzer's source and reports, each
wrote its own Perl against the raw CSVs for one section group; ten verifiers checked every
disagreement adversarially in a second round. That is the standard the corpus document states,
met for everything measured from 2026-08-15 to 2026-10-24. The record is
`Tools\PalestrinaCorpus\IndependentAudit\`: `README.md` (protocol and outcome), `LEDGER.md` (180
findings with verdicts — 135 confirmed, 19 refuted, 17 definition-dependent, 9 records; 16
material — and his eleven rulings), `round1\`, `round2\` and `refresh\` (briefs, scripts, reports,
change logs). About a hundred confirmed findings were one cause: the 2026-10-24 re-run moved small
counts that were never re-quoted; all refreshed in place. One was an analyzer defect, the §13
span lookup at arrival ticks, fixed in `Positional.cs` and re-run. The material text errors were
corrected with the old figure named beside the new; the four findings that changed a stated
conclusion were ruled one at a time on 2026-10-25 (the engine's removed `LimitFor` was
behavior-neutral at every tone count, and the audit's own TN-10 correction to it was reversed;
the diminished triad's cadence concentration 2.4× against a reproducible baseline; voice
crossing's "sharpest concentration anywhere" withdrawn; a movement's own end is not a general
pause). What is left over — the analyzer's `GeneralPause` flag, §18's August inputs, three record
texts with the "2,214 voicings" count, the ISS-135 status line, and three items for the
counterpoint thread — is listed under "Left over" in the audit's `README.md`. Original entry,
verbatim:

**Status:** 🔴 OPEN, Priority: Medium — filed 2026-08-16 in the palestrina-statistics thread,
when the question "are we ready for an audit?" was put and the honest answer was "not by the
standard the document itself states." (Opened as ISS-165 and renumbered the same day: the
scala-tuning thread coined ISS-165 concurrently for adaptive just intonation, and renumbering
here was the cheaper resolution — three citations, all in this tree's own documents.)

**What the standard says.** `PALESTRINA_CORPUS_HEURISTICS.md` opens by claiming every headline
statistic was re-derived by **independent agents** writing their own code against raw CSV dumps,
**in two adversarial rounds**. That is true of the original 37-movement measurement.

**What has actually happened since.** The 2026-08-15 corpus enlargement (37 → 1,319 movements),
the ISS-162 / ISS-163 / ISS-164 repairs, §13, §14, §15, and the 2026-08-16 re-quote of the three
downstream documents have had **one round, by their own author.** Each headline was re-derived
from the raw CSVs by separate code — the first half of the standard — but nothing was handed to
an independent reader, which is the second half and the part that catches an author's blind
spots rather than his slips.

**Why this is not a formality.** The single round found **nine** defects, several in material
that had already been checked once:
1. the station table binned slices by start tick, putting the held cadential resolution in the
   suspension cell (arrival cell read 0.3% against the true 3.6%);
2. `internal-voice-line-battery.ps1` keyed voices by NAME, merging same-named pairs and losing
   7,836 internal phrases;
3. ISS-163's hard-coded 4/4 beat rule had a third instance, in `TensionAnalysis\Corpus.cs`;
4. two arithmetic errors in §15's own prose (66.6 for 65.9; "every row ≥ 30%" false for the
   unison row at 24.9%);
5. §10 item 17 still carried the RANK-bucketed ornament rate that ISS-162 was opened to remove,
   and it implied a four-step gradient the by-position measurement (6.75 / 7.03 / 3.19) shows
   does not exist;
6. the suspension-type order reversed with the larger corpus — 7-6 ×6,003, **2-3 ×2,048**, 4-3
   ×1,755, where the small corpus put 4-3 second — which contradicts the BaselineR row that
   charges the 2-3 the most of the three;
7. §3.3 and §3.4 published two DIFFERENT quantities under one name: the peak's position in
   elapsed time (0.286) and its ordinal among the phrase's notes (0.278). They disagree on
   29,642 of 45,026 phrases, and §3.4 read a four-point contour finding off the pair;
8. §10 item 34 still carried the voice-sectioning figures measured BEFORE ISS-164 restated the
   activity halo in note values — full ensemble 67.0% and rotation 88.7%, where §8.3 in the
   same document says **80.8%** and **83.8%**. Two thirds against four fifths: a texture
   planner fitted to the constraint list would have thinned the texture far too often;
9. §15.1's census table said it listed every figure holding at least 0.10% of sounding time.
   It listed the 17 above 0.7%; **39 figures holding 9.53% between them** were in neither the
   table nor the stated dropped tail — a silent truncation of the kind the house rule forbids.

**What its absence costs today.** The engine's Palestrina corner is fitted from these numbers.
Items 5, 6 and 7 above each reached a proposed engine value before being caught; three more
`⚠ RETUNE` rows in `PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md` are open for the same reason.
Anything not caught is fitted silently.

**What is still to decide, and it is his:** whether an independent audit is worth its cost now
or after the ISS-156 design session; and if now, its scope. The two highest-value targets are
**§10, the 40-item constraint list** (what the engine actually reads) and **§15's station and
transition tables** (new, and nothing has ever cross-checked them). After those, the prose
arithmetic in §§3, 7, 8.3, 9 and 13 — the sections the repairs touched — because that is the
layer where the tables are computed but the sentences around them are hand-arithmetic.

**The technique to hand an auditor**, since it found all seven: put each new number beside the
number it replaces and demand a reason for the difference. "The corpus is twenty times larger"
is a reason; no reason at all is a defect.

**A TENTH DEFECT, found and fixed 2026-08-16 the same day (D179).** He raised it himself: the
mode-conditioned tables were grouped by the movement's **final**, and the final is not the mode.
G with no flat is Mixolydian and G with one flat is Dorian transposed, so §6.2's and §15.6's
largest bucket averaged 300 movements of one mode with 202 of another **from opposite
triad-quality families** — which is why §6.2 could report a 45-point spread with no structure
inside it. The key signature that separates them is declared in every one of the 1,318 kern
movements, all spines agreeing, and `Kern.cs` had never read it. Both sections are re-cut by
mode, and the general repair is the part to carry forward: **every per-mode figure now prints
its movement count, its work count, and a clustering-corrected standard error**, because
movements of one Mass are not independent evidence (ICC 0.668 on triad quality; 1,313 movements
carry the information of ~146 observations). The reporting floor is 15 distinct works.

This is the ninth and tenth entries in the list above by count, and the pattern across all of
them is the same: **a repair that rewrites a section does not rewrite what quotes it.** ISS-162
rewrote the per-voice rows and left §10 item 17 on ranks; ISS-164 rewrote §8.3 and left §10 item
34 on pre-repair numbers; the enlargement rewrote §6.2 and left it conditioned on the wrong
variable. Any audit should walk §10 item by item against its section, and every downstream
document against §10.

---

**THE FIRST AUDIT PASS WAS RUN 2026-08-16 on his order ("good run it"), against the targets named
above: §10 item by item, then §15 and §6.2.** It found **seven more**, numbered 11 to 17, all
confirmed against the generated report or the raw CSVs rather than against other prose. Every one
is fixed in the same commit. The pass did NOT clear anything — it is still one author — but it is
evidence about where the defects live: **all seven are in hand-written text pointing at a
computed table; not one is a computation.**

11. **§2.5 contradicted itself inside one sentence.** "Steps up to the degree above the final"
    (which is the 2nd degree) followed immediately by "on the 6th degree". Measured to settle it:
    in **1,054 of 1,054** such cadences the arrival sonority contains a sixth above the final and
    3 contain a second. The 6th degree is right; the phrase was wrong. The analyzer never
    measured a degree here at all — `BassMotion` records only the interval the bass moved by, so
    the degree was an interpretation nobody had checked.
12. **§10 item 4 called those 1,054 cadences an "evasion sonority".** They are **completed,
    non-evaded** suspension cadences; evasion is §2.7's 63.0% and a different measurement.
    Wiring `CadenceProfile.BassApproachMix` from item 4 would have filed a deceptive bass
    approach into the evasion mix — a wrong dial, not a wrong number.
13. **§6.3 labelled slice counts as quarters.** "5,803 quarters … 385 … 507, 86.7%" — those are
    slices, and 86.7% is their share, a third quantity nobody asks for. The two readings that
    mean something: first inversion is **86.3% of runs and 90.3% of the time**. This made §6.3
    disagree with §14.1 while explicitly pointing at it.
14. **§14.1's 90.2% should be 90.3%** (trivial, corrected).
15. **§13.2's Table 1 did not reproduce.** Its four distance-bucket rows were from the run before
    the ISS-164 threshold repair, covering 422,366 notes where the current reading covers
    625,169, and the table was abridged to six of ten deciles. **The decile rows were fine; only
    the absolute-distance buckets were stale** — which is the diagnostic, since deciles are
    normalized and buckets are measured in quarters. §13.3 and §13.7 were checked and do
    reproduce, so the staleness is one table, not the section.
16. **§10 item 38 quoted that stale table and mixed two readings** — its 60.5% and 75.7% came
    from §13.2's pre-repair block, while its 47.7% happens to match the declamatory-excluded
    reading rather than the written one. Re-quoted from one reading throughout.
17. **§6.2's new table, written the same day, paired census counts with figures computed on a
    smaller population.** Lydian is 174 movements / 25 works in the census but 173 / 24 for
    major share and root motion, because a movement with no triad time contributes neither;
    Mixolydian is 345 for root motion. No figure moves — the denominators are now true and
    footnoted. **Found within hours of writing it**, which is the plainest possible evidence
    that a single author's fresh pass is not verification.

**What the pass deliberately did not re-derive:** the corpus headlines. 58.2% triad share, 59.6%
major and 48.8% fifth-class root motion have now reproduced from independent code three separate
times. The computation layer is not where the defects are, and audit effort spent there is wasted.

### ISS-161 — the Palestrina corpus enlargement: kern reader and merge — the licensing agreement RECOVERED 2026-10-20 ✅ CLOSED 2026-10-24:
**Closed:** at his word, on the day the thread cut for it (`wip/corpus-enlargement`) found this card
stale and finished what was actually left. The enlargement itself — the corpus seam, the kern reader,
the work-level merge and the official merged run of 1,319 movements — was built and run 2026-08-15
(commit 5dd4ab9) and the documents rewritten on it then; the card's paragraph saying the run had NOT
been made was written before it and never struck. The licensing agreement was recovered 2026-10-20.
The pooling question was answered with evidence 2026-10-24 (`Tools\PalestrinaCorpus\SourceComparison`,
`Results\SOURCE_COMPARISON.md`: the grammar rates agree between the two encodings within two standard
errors; time-weighted sonority shares, the duration mix and phrase-based figures do not) and decided
by him the same day — "pool on those terms". The MIDI reader now normalizes its source on read
(`Midi.cs`: ticks ×2, time-signature denominators halved, gaps shorter than a semiminim closed),
verified by the comparison tool at factor 1 on every work; both analyzers were re-run, which left
every count and headline figure unchanged and corrected the fusa statistics — the motet's transcribed
eighths, musically semiminims, had been counted as fusae (9,400 → 9,178; runs of three or more 54 → 33,
all of length four; no six-fusa run and no semifusa exist in the corpus). The one residual — the
MIDI's gaps of a semiminim to a minim between different pitches and the 19% phrase-count gap they
leave — is ISS-243. The "If the answer is no" procedure at the end stands as the procedure should the
licence position ever change. Original entry, verbatim:

**Status:** 🟡 OPEN, Phase A BUILT 2026-08-15 — filed under ruling D176. **Priority: Medium.**

**THE AGREEMENT WAS FOUND 2026-10-20**, in the Internet Archive, captured March 2005 from
`csml.som.ohio-state.edu/HumdrumDatabases/classical/Renaissance/Palestrina/license.txt` — a
second hostname for Huron's laboratory, which no letter and no earlier search had looked at;
it came from Bret Aarden's archived 2006 CV. The copy, Aarden's 2004 README and a
`PROVENANCE.md` with the archived address and capture timestamp are in the Palestrina
worktree under `Tools\PalestrinaCorpus\GatheredSourceMaterial\ArchivedLicence-2005\`. The
terms are summarised in the kern corpus entry of `THIRD-PARTY-NOTICES.md`: non-commercial
individual use without further agreement, no redistribution in any derivative form, no
network loading, acknowledge John Miller in publications. **His word, same day: the search
is over — no more letters, and everything but the licence deleted.** The letter drafts are
gone; the paragraph below is all that remains of the search.

Every measured number this project publishes about Palestrina — all 30 CSVs in
`Tools\PalestrinaCorpus\Results\`, §1–§14 of `Design, etc\PALESTRINA_CORPUS_HEURISTICS.md`,
the T1–T15 tension heuristics, the ISS-093 style-triangle figures — rests on 37 MIDI
movements from learnchoralmusic.co.uk. Five Masses and one motet is a thin base for
distributional claims, and MIDI cannot express note spelling or editorial ficta, which the
dissonance work needs.

**The blocker, as it stood from 2026-08-15 to 2026-10-20.** The obvious enlargement is the
Humdrum kern Palestrina Masses corpus — John Miller's encoding (`!!!YEC: Copyright 2000, John
Miller`), Bret Aarden's conversion, distributed as `music21/corpus/palestrina` and long hosted
on kernScores at CCARH Stanford. Every file in it carries `!!!YEM: This file must be
accompanied by the licensing agreement`, citing
`music-cog.ohio-state.edu/HumdrumDatabases/Palestrina/license.txt`, an address dead for
years; and a missing agreement is not permission. Letters asking where it went were sent
2026-08-19 to Michael Scott Asato Cuthbert of music21 (replied 2026-08-20: cannot help,
refers the question to counsel, no contact with Miller since about 2008), 2026-09-05 to David
Huron, whose laboratory the server was (he had, it turned out, died 2025-06-05), 2026-10-04 to
Craig Stuart Sapp of CCARH (no reply) and 2026-10-20 to Seymour Shlien of abcMIDI, asking how
to reach Miller. The agreement was found the same afternoon on a second hostname of Huron's
laboratory, named in Aarden's archived 2006 CV, and the search ended there. (Lesson kept: this
issue once recorded a letter as sent that had not yet been sent;
a send date is written only on his word.)
**Phase A — the seam. BUILT and verified 2026-08-15.** `CorpusModel.cs` (format-agnostic
model), `CorpusSources.cs` (`ICorpusReader`, provenance, registry, `CorpusLoader.LoadAll`),
`Midi.cs` (one reader). `MidiNote` → `CorpusNote` with a nullable `Spelling` carrying letter,
octave, alteration and accidental provenance — null on everything read from MIDI. Both
analyzers re-run against the 37 files: all 30 CSVs and `TENSION_ANALYSIS.md` byte-identical,
the only change the report timestamp and its new **Corpus sources** section. Removing a
source is one deleted file plus one deleted line in `CorpusRegistry.Readers`; the README
section "Corpus sources, and how to remove one" is the procedure.

**Phase B — the kern reader. BUILT 2026-08-15** (`Kern.cs`, fetched by
`Corpus\fetch_palestrina_kern.ps1`, one sparse clone rather than 1,318 requests). The format
turned out far simpler than feared, and every claim below was counted across all 1,318 files
rather than assumed: only `**kern` spines; **no spine splits or joins anywhere**, so each
spine is walked independently; no chords; durations 0/1/1./2/2./3/3./4/4./6/8, all landing on
whole ticks at 192 per quarter; meters 4/2, 3/2, 2/2; 3–8 voices. All 1,318 parse with no
error: **6,305 voices, 669,400 notes** against the MIDI set's 35,448, with zero self-overlaps
and zero zero-length notes — the two failures that would appear first if the duration
arithmetic or tie merging were wrong.

**A correction to what this issue first claimed.** The case for kern was spelling *and*
editorial ficta. **This corpus marks no editorial accidentals at all** — not one `i`, `X`, `x`
or `y` signifier in any data token, and no `!!!RDF` record defining one. It spells every note
and says nothing about which accidentals stood in the print. So `AccidentalSource.Written` is
never emitted by any reader in this tool, altered notes carry `Unknown`, and the enum's
documentation was rewritten to say that `Unknown` means "present, provenance unstated" rather
than "no spelling at all" — `Spelling == null` is what means the latter. Spelling itself is a
real gain and stands: a B♭ is now distinguishable from an A♯.

**Phase C — merge and overlap report. BUILT 2026-08-15** (`Merge.cs`). **The unit is the work,
not the movement**, because the sources segment differently (Missa Brevis is 7 movements in
MIDI, 8 in kern); movement-to-movement matching would leave a MIDI Sanctus beside a kern
Sanctus that had been split in two. Titles are normalized for case, diacritics, punctuation, a
leading "missa", and **the i/j alternation** — MIDI writes *Nasce la gio**j**a mia* where kern
writes *gio**i**a*, and without that rule the Mass would be counted twice. Result on the
present corpus: 5 contested works, all won by kern on spelling, **36 MIDI movements and 34,325
notes dropped**, leaving `Sicut_cervus_and_Sitivit_anima_mea.mid` as the one MIDI movement kern
does not hold — exactly his "contain the 37 if they're distinct from it". Every decision is
listed in `corpus_overlap.csv` and in the report; nothing is dropped silently.

**THE OFFICIAL MERGED RUN WAS MADE 2026-08-15** (commit 5dd4ab9, "ISS-161: the official merged
run. 1,319 movements, 670,523 notes"), and the documents were rewritten on it that day and the
next: `PALESTRINA_CORPUS_HEURISTICS.md` §1 and `PALESTRINA_TENSION_HEURISTICS.md` 2026-08-15, the
parameterization plan and the handoff re-quoted 2026-08-16. **The paragraph that stood here until
2026-10-24 said the opposite** — that the run had NOT been made, that `Results\` still held the
37-movement figures and that a campaign awaited his call. It was written before the run and never
struck, and on 2026-10-24 it sent a new thread (`wip/corpus-enlargement`) looking for a campaign
that was over. The 37-movement figures are in git history at 5dd4ab9 and before; the README's
"Reproducing the committed results" section carried the same stale claim and was corrected the
same day.

**Also his — DECIDED 2026-10-24, see below:** whether the two sources' numbers may be pooled at all. Different transcription
sources have different editorial practice, and that moves measured dissonance counts.
`Movement.Source` is stamped on every movement so the question can be answered with evidence.
On the present merge it is nearly moot — 1,318 of 1,319 movements are kern.

**THE POOLING EVIDENCE — MEASURED 2026-10-24** on `wip/corpus-enlargement` (the thread cut that
morning for this campaign), at his word "side-by-side comparison first". Tool:
`Tools\PalestrinaCorpus\SourceComparison` (`dotnet run --project .\SourceComparison`); report
`Results\SOURCE_COMPARISON.md`, with `source_comparison.csv` (every figure, per work and pooled)
and `source_comparison_movements.csv` (the movement mapping). The five contested Masses were
measured in each encoding separately by the analyzer's own code, linked by source, so no
difference is one of method; the MIDI was first put on the kern's frame. Five findings:

1. **The MIDI is a halved 4/4 transcription.** Ratio of sounding time kern/MIDI 1.96–2.06 on
   every work; factor 2. Consequence beyond this comparison: the one MIDI movement in the
   merged corpus (the Sicut cervus motet) is read today with every `NoteValue` threshold at
   TWICE its musical value, and a MIDI-only re-run with today's thresholds would not reproduce
   the committed baseline either. The merged run must scale MIDI on read.
2. **Two of the five MIDI Masses are transposed** — Papae Marcelli +2 semitones, Sicut lilium
   +3 (the README's "performing-key transpositions"). Relative measures do not see it; finals
   and the mode census do.
3. **Editorial accidentals differ by a few dozen notes per Mass** — Brevis: 16 more B♭ and 14
   fewer B♮ in the MIDI; Papae Marcelli: 17 fewer F♯ and 21 fewer B♭ — **and they do not move
   the dissonance grammar.** Dissonance per 100 notes 33.11 kern / 33.13 MIDI; struck 14.68 /
   14.72; held 18.43 / 18.42; every kind within a tenth of a point; suspension cadences per
   1,000 notes 14.33 / 13.69 (2·SE 1.25); melodic intervals, syncopes, beat placement alike.
4. **The MIDI cuts notes short and writes more music.** 2.8% of its notes are a 32nd (own
   frame) short, leaving gaps the kern never writes (kern: 0.00% of note pairs gapped below a
   minim; MIDI: 4.1%); and it carries 2.5% more notes — repeats written out (Nasce Credo +170,
   Nigra sum Sanctus +111, Papae Marcelli Benedictus +245). The shortening moves TIME-WEIGHTED
   shares: complete-triad time 62.6% kern / 61.1% MIDI, unison time 2.4% / 3.6%, minim notes
   41.1% / 38.2% of notes. Closing every gap shorter than a semiminim (the report's "healed"
   column) restores the minim share exactly (40.8%) and halves the sonority gaps (T 61.7%).
5. **One residual healing does not touch: phrases per 1,000 notes, 68.8 kern / 81.6 MIDI.**
   The MIDI has gaps of a semiminim to a minim between DIFFERENT pitches (1.3% of pairs) that
   the kern has nowhere, so every phrase-based figure — phrase length, extrema, imitation
   entries, the line battery — differs by encoding alone. Its cause needs note-level alignment.

**What this says for the decision.** Grammar RATES (dissonance kinds, cadences, intervals,
syncopes) pool safely across the two encodings. Time-weighted sonority shares, the duration mix
and anything phrase-based do NOT, unless MIDI is normalized on read (scale ×2, close
sub-semiminim gaps) — and phrase counts stay apart even then. For the rewrite: old (MIDI) and
new (kern) heuristics figures are comparable on grammar rates and NOT on §5/§13 time shares, §8
durations or phrase statistics, and the documents must say so. **His decision, the same day:
"yes" — pool on those terms.**

**THE NORMALIZATION — BUILT, VERIFIED AND RE-RUN 2026-10-24.** `PalestrinaAnalysis\Midi.cs` now
reads its source in original values (ticks ×2, time-signature denominators halved;
`MidiCorpusReader.OriginalValuesPerTranscribedQuarter`) and closes every gap shorter than a
semiminim between consecutive notes of a voice (`HealGapBelow`); neither step adds or removes a
note. The app compiles the same file (C91), so its in-app corpus reading is normalized too.
Verified by the comparison tool, which is from now on the reader's check: factor **1** on every
work (ratios 0.97–1.02) and the as-read column identical to the healed one. Then both analyzers
were re-run over the merged corpus. First, with the reader as committed, today's analyzer
reproduced the committed `Results\` byte for byte but the timestamp line — the code had not
drifted since 2026-08-19, so every difference below is the normalization. With the normalized
reader: counts unchanged (1,319 / 6,309 / 670,523); meters 4/2 ×1,204 (the motet joins them);
the headline figures unchanged at printed precision (33.3 dissonances per 100 notes, T 58.17%,
X 18.47%, 45,719 phrases); 397 report lines and 39 CSVs moved at the second decimal or in a
count; `TENSION_ANALYSIS.md` 35 lines. **One real correction fell out: the motet's transcribed
eighths — musically semiminims — had been counted as FUSAE.** The fusa census falls 14,098 →
13,740; fusae approached by a repeated note 0.4% → 0.0%; fusae off the tactus 99.0% → 99.6%;
fusae standing alone 1.2% → 0.1%; repetition runs whose shortest note is a fusa 44 → 3. Every
fusa figure in the documents measured before 2026-10-24 carried the motet's semiminims. Records corrected the same
day: `PALESTRINA_CORPUS_HEURISTICS.md` §1 (licence recovered; meters; a §1.1 paragraph on the
normalization and the fusa correction), `PALESTRINA_TENSION_HEURISTICS.md` (§1.1 paragraph; its
28 quoted figures that moved updated in place, each named beside the one it replaces), the
README. The PDF report in `Results\` is stale and was not rebuilt.

**What remains on ISS-161:** finding 5's residual — the MIDI's gaps of a semiminim to a minim
between different pitches, which leave its phrase count 19% above kern's; a note-level alignment
of the five Masses would say what they are. Not promised. Otherwise the issue looks complete, and
his word on closing it is awaited.

**The Wayback route is EXHAUSTED — settled 2026-08-20, do not spend time on it again.** Earlier
attempts returned 429 and were recorded as a rate limit rather than a missing snapshot. Checked
properly through the archive availability API: the licence URL with `www`, without `www`, and
its parent directory all return `archived_snapshots: {}`. No snapshot of that file exists. The
reason is broader than one file — the whole `music-cog.ohio-state.edu` server is retired, and
every path tried, including Humdrum pages still appearing in search results, returns `301 Moved
Permanently` to `music.osu.edu`. The agreement is not recoverable from the web; only a person
can produce it.

**If the answer is no.** Delete the kern reader and its registry line; he collects a corpus
manually and points `ZYLAFAUN_PALESTRINA_CORPUS` at it. Nothing else changes. That is what
Phase A is for.

### ISS-233 — Harmonic analyzer: a voice unison inside a chord still aborts the analysis for every caller except HindemithSounding — ✅ CLOSED 2026-09-08: repaired in the analyzer itself, at his order, the same day it was filed
**Closed:** he had wanted the analyzer-level repair (option 2a) from the start — "I
wanted it fixed at the Hindemith level, that's why I opened this tab" — so the
caller-side dedupe in `Classing.HindemithSounding` was REVERTED and the repair moved
into `BuildSans8veList` itself
(`Services/Analysis/Harmony/HarmonicAnalyzer.cs`): the sans-octave walk now appends
each pitch class at most once (a `classTaken` guard), so a voice unison — two notes
on the same midi value, both equal to their class's representative — no longer
overruns the count. Every caller of `TotalAnalysis` is covered: the Harmonic Flow
Analysis curve, the corpus battery, the Harmonic Analyzer Studio, the cursor-chord
readout. The throw itself stands as a safety invariant but is no longer reachable by
a unison; its misworded message ("enharmonics") was left unedited, since it can no
longer fire on the case it miswords. Verified by probe: (55,55,59,62) and
(55,59,59,62) read root G, rank 1, strength 1 — identical to the plain triad — and a
bare unison dyad (55,55) still returns the (-1,-1,-1) sentinel. Original entry,
verbatim:

**Status:** 🟢 OPEN — Priority: Low. Filed when he chose the caller-side repair
(option 1a) over an analyzer-side one, which leaves this defect standing for
every other caller.

**The defect.** `BuildSans8veList` (`Services/Analysis/Harmony/HarmonicAnalyzer.cs:1638`)
reduces a voicing to one note per pitch class: it keeps one representative midi
value per class, then walks every note and appends each note whose midi value
equals its class's representative. When two voices sound the SAME midi note — a
unison doubling — both notes match the representative, the class is appended
twice, the count overruns, and the analyzer throws "Can't handle enharmonics
within a chord." The message is misworded for what it detects: it fires on a
unison doubling, not on enharmonics.

**What its absence costs today.** Any caller that hands the analyzer a real
voicing holding a unison anywhere in it gets NO Hindemith reading at all — the
whole analysis is abandoned, not just the doubled tone. Musically the refusal is
groundless: a unison doubling adds no interval content, so G–B–D with the G
doubled is the same Hindemith object as G–B–D. The one caller repaired
(2026-09-08) is `Classing.HindemithSounding`
(`Tools/PalestrinaCorpus/SonoritySequence/Classing.cs`), which now removes
exact-duplicate midi values before calling — that covers the Harmonic Flow
Analysis window's curve and the corpus battery. Every other path into
`TotalAnalysis` (the Harmonic Analyzer Studio, the cursor-chord readout, any
future caller) still loses the whole reading on a unison.

**Still his to decide.** Whether the repair goes inside the quarantined analyzer
port (against the ISS-090 keep-repairs-minimal pin) or each caller dedupes at
its own boundary; and whether the throw's misworded message is corrected in the
same change.

### ISS-228 — 156 Benedicamus Domino corpus melodies are truncated at their first interior division mark — ✅ CLOSED 2026-09-07: repaired under D295 on his same-day order
**Closed:** his order, given the moment the issue was put to him ("We best do that
now"), recorded as D295. The repair, all in the closing commit: the division-mark rule
(an interior 0–7 digit with pitch content after it is a word separator; the first digit
after the last pitch still cuts) applied identically in `CantusMelodyParser`,
`CantusPitchExtractor`, and the DataAnalytics regeneration tool; the corpus regenerated
by `Tools/ReparseCorpus` (melody corpus, mode defaults, functional index, diagnostics,
DataAnalytics copies — a latent codegen defect in `WriteModeDefaultsSource`, a dropped
`using` keyword, fixed on the way); the ISS-226 battery's exclusion check re-based to
stored-degrees-vs-fresh-reparse, which now finds 0 incomplete entries and guards the
repair as a test assertion. Downstream corrections, each named: the D232 BD library row
re-landed from the re-measured pipeline (Density Dense→HighlyOrnate, Ambitus
Narrow→Moderate, Ornament High→Saturated, base sequence FinalisIntonation→
ExtendedMelisma; the measured median is now genuinely two phrases, agreeing with his
2026-08-25 floor-of-2 ruling); the one D248 landed constant the repaired corpus moved
corrected (Third interval weight 0.716→0.715); the walker golden digest re-captured
(every seed's output changes); `MORPHOLOGY_CORPUS_ROWS.md`, `WALKER_CORPUS_DEFAULTS.md`,
`WALKER_CORPUS_VALIDATION.md`, `FLAT_INFERENCE_CALIBRATION.md`, and
`WORD_MORPHOLOGY_ROWS.md` re-rendered on the repaired corpus. The ctp debugging
cantus-firmus supply changes its draw for seeds that picked a BD melody (reaches that
thread at the next merge). Original entry, verbatim:

**Status:** 🟢 OPEN, filed 2026-09-07 (branch `wip/chant-studio`), found by the ISS-226
Phase-1 battery's population survey.
**Priority:** MEDIUM — the truncated forms have fed every corpus-derived measurement to
date, and the repair changes measured populations and a seeded supply, so its timing is
his to schedule.

**What stands.** `CantusMelodyParser.Preprocess` cuts the Volpiano string at the first
digit 0–7 — a guard against trailing label text and end markers. Of the 2,132 raw
strings, 879 carry such a digit; for 723 of them it is only the trailing barline
(`3`/`4`) and the cut is harmless. For **156 — all genre BD (Benedicamus Domino), ids
`mbal*` (135, mode 0) and `mbar*` (21, modes 1–8)** — the digits are interior division
marks (`6`/`7` quarter/half bars, plus barlines), and everything after the first one was
discarded at parse time: 3,198 of those melodies' 5,423 notes (59%), median 19 notes
lost per melody against 11 kept. The generated corpus (the runtime authority) carries
the truncated forms; every measurement to date (the D232 rows, the D248 walker
defaults, the initium figure tables, the flat-inference calibration) read them.

**What it costs today.** The 156 melodies contribute broken data wherever position
matters — their last surviving note is wherever the first interior mark fell, not an
ending. The ISS-226 Phase-1 battery detects and excludes them (the exclusion is a
stated knob in its report); the earlier reports did not exclude them.

**The opportunity inside the defect, corrected by inspection.** Those interior digits
are TRUE division marks — the only ones anywhere in the corpus. Inspection of the
known-mode `mbar` strings (ISS-226 Phase-1 battery, same day) shows the mark standing
between the COMPLETE STATEMENT and its repeat or variant, both halves ending on the
final (19 of 21 landings on degree 0) — the Benedicamus Domino respond-and-response
shape. So the surviving stored prefix is usually a complete statement, the lost tail
usually its repeat; the damage is milder than a mid-phrase cut, but the loss is real
and the two non-final landings show completeness cannot be certified per melody.
Repaired, the marks give statement-level boundaries — an independent check on the D232
segmentation at that level — but NOT a mediatio-landing observable (they are full
closes, not medial cadences; the Phase-1 report's C6 section states this).

**His to decide.** Whether and when to repair: the parser keeps the trailing-guard (a
digit followed by no pitch content still cuts) but treats an interior 0–7 digit as a
division mark instead of a truncation point; `Tools/ReparseCorpus` regenerates the
corpus; the downstream measured reports are re-rendered for his review where their
numbers move; and the ctp debugging corpus cantus-firmus supply (ISS-183) changes its
draw for any seed that picked a BD melody. Until he orders the repair, the Phase-1
battery's exclusion stands.

### ISS-225 — The corpus word-query supply route places words that do not fit their slot (135566-2 m19–20) — ✅ CLOSED 2026-09-06: the route itself retired under D288
**Closed:** the issue's own overtaken-note said it closes in the commit that
retires the route, and this is that commit. D288's gate
(`CorpusQuotationPolicy`, standing default off) removes the word-query route —
and the centonization fragment route beside it — from every realization, so the
defect's carrier is gone rather than repaired; the 1c/2c/3c remedy question was
never ruled and needs no ruling. Audition row 0fy covers the retirement.
Original text follows.

**Status:** 🟢 OPEN, filed 2026-09-06 (branch `wip/chant-studio`) on his audition report
"135566-2 measures 19 and 20 don't make sense."
**Priority:** HIGH — audible nonsense in a generated unit; his verdict on the intended
constraint wanted before the fix is designed.

**Diagnosis, read from the saved asset's role annotations**
(`%LOCALAPPDATA%\Zylafaun\MelodyAssets\GlobalMelodyAssets.json`, asset `135566-2`,
generated 2026-09-04 late evening, D282 origins present). In the unit whose
responsorial section is labeled Ornate Soloistic (beginning at measure 19):

1. The unit's Opening word is ONE note — the tenor A held a dotted half — with
   origin **corpus word query** (`ChantNoteOrigin.CorpusWordQuery`). An intonation
   of a single sustained note climbs to nothing and establishes nothing.
2. After a two-sounding recitation on the tenor A (walker origin, correct) and a
   quarter rest, the next word is LABELED Tenor/StableRecitation but holds
   **C4 then D4 — a sixth below the reciting tone A4** — both notes origin
   **corpus word query**, the D tied across the barline. The following
   Preparatio word must leap a fifth (D up to A) to recover the register.
3. The walker produced none of the senseless material, and the D279 cycling cap
   is not involved — the supply route is the corpus word-query path (the one
   that draws a whole corpus word by shape query, holding no source reference;
   already the carrier of the D236-era stated limitation on color).

**The defect to establish:** where the word-query route anchors a drawn word's
register (degree-relative to what?) and what eligibility its shape query applies
per slot — a Sustained slot accepted a word sitting at the final's register, and
an Opening slot accepted a one-note word. **His ruling wanted:** what the intended
constraint is (reject and re-walk, as the cycling cap does for corpus assemblies;
transpose to the slot's register; or bar the route from Sustained/Opening slots).

**2026-09-06 later, same day: OVERTAKEN BY D288** (the corpus is analysis-only;
verbatim supply routes retire; the morphology machinery is the direction). The
remedy question above is subsumed — retiring the word-query route removes the
defect's carrier. This issue closes in the commit that retires the route; until
that build lands, the defect remains live in generated output.

### ISS-219 — the harmonic-flux probe series resumption docket — ✅ CLOSED 2026-09-03: all seven decisions ruled, all three builds landed
**Closed:** its own rule was to close when the builds land, and they have. The
seven decisions were ruled one at a time, in sequence, this day — recorded as
the C81 first through sixth amendments and the C82 second and third amendments
— and the three builds landed the same day: the `root-trace` rename, the
configuration-column split with its re-run (the close profile re-read and
surviving, softened; the fifth-absent column readable for the first time), and
the alongside candidate-root distribution (ROOT_TRACE.md §14: the measured-rate
table, the admission tests for further keys, the trace consumed against
forced). Still HIS, tracked in the ISSUES.md live queue rather than by this
docket: admission of further distribution keys on §14's numbers; the
replace-or-alongside ruling, made on the probe's numbers (C81 second
amendment); the `third=` root-authority value, set from the measured numbers
(C81 third amendment). Original text follows.

## ⏰ FIRST THING NEXT SESSION (2026-09-03) — ISS-219

**ISS-219. The harmonic-flux probe series is open mid-design; resume here.**
Priority: High (it is the thread's live work, and its next step is a decision of
his that no session may take alone). Opened 2026-09-02 at his word: "I don't feel
up to this tonight… I would very much like to start over from here tomorrow
morning." Close this entry in the commit that resumes the design session.

**Where the work stands.** Four rulings were made today and all are recorded in
`RULINGS.md`: C80 (a sonority's identity is its root together with its interval
configuration — major against minor, the distinctions of the fifth, and root
position; and analysis proceeds by probes, so no battery's candidate list is a
closed set), C81 (the Hindemith root is rejected as the basis of root motion for
this corpus; the root is found where it actually exists in the score and traced
across the phrase), C82 with its first amendment (time-limited, properly resolved
dissonances are incidental and removed — then: not removed or kept outright but
WEIGHTED by significance, a knob for the experimental period), and C83 (root
ambiguity has two distinct kinds and they are not points on one scale of
strength).

**What is built and run.** The `phrase-root` mode of
`Tools\PalestrinaCorpus\SonoritySequence` (`PhraseRoot.cs`), reporting to
`Results\PHRASE_ROOT_MOTION.md` with per-event and per-phrase CSVs. It reads a
root from the sounding score for every sonority, identifies each by quality,
position and fifth-presence, merges slices into events, cuts phrases three ways,
and applies per-construction root-authority weights. Nothing is wired into the
engine; no flux object has been chosen.

**Run it with:** `dotnet run root-trace
"E:\ZylaphonX\Zylafaun-palestrina\Tools\PalestrinaCorpus\Corpus"` (the command
was `phrase-root` until the C81 fifth amendment renamed it, 2026-09-03; the
report is now `Results\ROOT_TRACE.md`) — the ctp tree
has no Corpus folder of its own, and `cadences.csv` IS already in the ctp
`Results` folder. Weight overrides are extra arguments, e.g. `third=0.5`.

**The two findings that survived every grading**, and are the material the design
session works from:
1. Step root motion and fourth-or-fifth root motion are two different objects. On
   complete triads in root position on both sides, a rising whole-tone root
   relation is a real rising motion of the sounding root 98.2% of the time; a
   rising fourth relation, 46.0%. Mean registral size 2.42 semitones against 6.25.
2. The phrase close is a three-event figure, not a gradient. Root position 83.4%
   at the last event; one before it, 33.1% third in the bass and 22.7%
   diminished; two before it, 27.1% fifth in the bass with major down to 13.9%;
   everything earlier is flat at about 61%.

**HIS DECISIONS OWED, none of them a session's to take.** Nothing should be built
against these until he rules:
1. C83's open question, and the one the rest depends on: does C81's rule that a
   root must be a SOUNDING pitch class hold absolutely, or is the third-or-sixth
   dyad its exception, so that context may name an absent root? (`{G, B}` is
   forced to G today because the E of an E minor reading is not sounding.)
2. Whether the context probe runs first, so that decision is made against
   measured numbers: for every bare third and sixth, does the surrounding music
   complete it as the sounding-root reading, as the absent-root reading, or say
   nothing either way?
3. Whether the candidate-root DISTRIBUTION replaces the single root field in the
   sonority, or is measured alongside it first so its shape can be looked at.
4. C82 first amendment, three parts: which axis carries the dissonance weight
   (one global number / one per ornament kind / a per-tone function of duration
   and metric position); what supplies "significance" as a measured quantity; and
   whether the suspension gets a weight applied to its DISSONANT SPAN rather than
   to the whole note.
5. The root-authority weight for the bare third and sixth, currently 0 by his own
   2026-08-19 grading — a value, not a finding.
6. Whether the configuration columns (fifth present or absent, quality, position)
   are split out of the root-authority weighting, which is an error of mine he
   caught: root authority grades certainty about the ROOT, and multiplying a
   question about fifth-presence by it emptied that column to 0.0% everywhere.
7. Whether the `phrase-root` command is renamed. It is a command name, not a
   musical term; there is no object in the measurement that is "the root of the
   phrase," and the name misled him once already.


**UPDATE, same evening (7d4be891).** At his "if you can build it now, what
should I look for?" the CONTEXT PROBE was built and run — the one item in this
docket that measures rather than decides, so it needed no ruling first. New
`third-context` mode of SonoritySequence (`ThirdContext.cs`), report
`Results\BARE_THIRD_CONTEXT.md`, sampled CSV `bare_third_context.csv`. Run it
with `dotnet run third-context "E:\ZylaphonX\Zylafaun-palestrina\Tools\PalestrinaCorpus\Corpus"`.

The criteria were stated to him BEFORE the run, so the numbers could not be read
afterwards to suit a conclusion: (1) how often exactly one witness appears and
not the other — the share context settles at all; (2) among the settled, the
share resolving to the ABSENT-root reading — the number that decides whether
C81's sounding-root rule needs its exception; (3) whether a third in the bass
resolves differently from a sixth in the bass; (4) direct completion, where the
music supplies the missing note itself.

**Measured, over 45,166 bare thirds and sixths (17.5% of sounding time, median
two quarters):**
1. Context settles a MINORITY: 40.8% from the sonority before, 39.1% from the one
   after, 45.7% from everything within a semibreve.
2. Where it settles, the two sides DISAGREE: the sonority before favours the
   sounding-root reading (22.6% absent-root), the sonority after is near even
   (52.1% absent-root), the window sits between (39.1%).
3. Position barely separates them: third in the bass settles 45.4% / 37.4%
   absent-root, sixth in the bass 46.9% / 44.9%.
4. Direct completion happens for 14.1% of bare thirds; 37.7% of those complete as
   the absent-root reading.
5. Near a cadence the case settles slightly more often (49.8% against 44.6%) and
   slightly more often the absent-root way (42.2% against 38.1%).

**What that means for decision 1 above, stated plainly:** the bare third is not
cleanly either of C83's two kinds. A substantial minority is settleable by
context and a majority is not, and among the settleable the absent-root reading
is common enough that C81's rule is not merely picking correctly by default. On
the window reading roughly 17.9% of all bare thirds — about 3% of sounding time —
point the other way from what the rule forces.

**KNOWN WEAKNESS, stated in the report's own Limitations and to be fixed before
these numbers carry weight:** there is NO BASE-RATE CONTROL. The two witnesses
sit at different distances below the third's lower note, and those pitch classes
do not occur equally often in this repertory, so §4's split between the major
third (settles 36.3%) and the minor third (settles 56.0%) may be partly the
frequency of the witnesses rather than evidence about these sonorities. The
control — compare each witness's presence against that pitch class's own
frequency in the same window — is the first thing to add to this probe.

**SECOND UPDATE, same evening (5c210655) — THE BASE-RATE CONTROL IS BUILT AND IT
RETRACTS THE UPDATE ABOVE.** At his "yes, proceed". The control applies the
identical window rule at four displaced positions in the same movement (4, 8, 12
and 16 breves away, wrapped): same piece, same pitch-class pair, same window
shape, different music; fixed offsets so the probe stays deterministic, four of
them so no single offset lands on the music's own periodicity.

**The raw settling rates do not survive it.** Adjacent window against displaced
control, as lift: sounding-root 27.8% against 27.3% = **1.02**; absent-root 17.9%
against 20.5% = **0.87**; both 44.2% against 38.2% = 1.16; neither 10.0% against
14.0% = 0.71. The only verdicts that move are the two uninformative ones, which
says no more than that music next door shares more pitch classes than music far
away.

**RETRACTED from the first update:** "context settles 40.8%–45.7% of bare thirds,
and among the settleable the absent-root reading is common enough that C81's rule
is not merely picking correctly by default." That was base rate. Also retracted:
the major-against-minor difference (raw 36.3% against 56.0%, lifts 0.92 and 1.10).

**What stands.** On this test immediate context does not discriminate between the
two readings. That is a result about THIS test, not a proof that context cannot
resolve a bare third: "the witness pitch class is somewhere in the neighbourhood"
is weak evidence in a diatonic repertory where all seven circulate constantly.
One small deviation survives — with the sixth in the bass the sounding-root
witness lifts to 1.15, against 0.99 with the third in the bass.

**So decision 1 in this docket is still open, and is now open on different
ground:** the resolvable-by-context hypothesis has no support from the
pitch-class-presence test, which pushes the bare third toward C83's second kind
unless a better test finds otherwise. The better test not yet tried is
voice-leading: whether the voice that would carry the absent root actually
arrives on it, and what the bass does. Nothing about it is built and it should
not be built without his word.

**THIRD UPDATE, same evening (13543c0a) — THE VOICE-LEADING TEST IS BUILT AND RUN,
at his "Build it. Run the analysis."** Report §§7–9 of `BARE_THIRD_CONTEXT.md`.
Three questions per bare third, each against the same displaced-attack control:
does a voice ARRIVE on each reading's predicted pitch class at the attack ending
the third; is that arriving voice the BASS; and did a voice holding it RESOLVE
into one of the third's own two notes (the departure half).

**The two halves answer differently, and only one carries information.**
- ARRIVAL is BELOW chance for both readings: lift 0.74 (sounding-root) and 0.90
  (absent-root); the bass lower still, 0.62 and 0.79. A bare third is not
  typically completed by a voice turning up on either predicted pitch class.
- DEPARTURE is FAR ABOVE chance for both: the sounding-root reading's fifth
  resolves into the third 24.3% against a 4.4% control — **lift 5.49**; the
  absent-root reading's root does so 6.7% against 2.4% — **lift 2.78**.

**So the bare third is mostly a RESIDUE of a completing tone leaving, not a
fragment awaiting completion — and BOTH readings are real, the sounding-root one
about twice as strongly supported.** That is C83's FIRST kind after all (a small
candidate set, both members viable, one better supported), reached from the
departure side; the presence test in §6 and the arrival test in §7 both failed to
find it because both looked forward for a completion that mostly does not come.

Two positional findings beside it, neither yet controlled:
- With the third in the bass, the bass moves onto the absent root 9.4% of the
  time against 6.5% onto the sounding-root's fifth. With the SIXTH in the bass
  the order reverses: 2.3% against 6.0%.
- Near a cadence a voice arrives on the absent root 28.1% of the time against
  18.3% elsewhere — the largest split in §9.

**WHAT THIS DOES TO DECISION 1 (does C81's sounding-root rule get an exception).**
It is still his, and the evidence now says something specific rather than nothing:
a bare third genuinely carries two viable readings in unequal proportion, roughly
2:1 in favour of the reading C81 already forces. An exception that let context
name an absent root would therefore be right about a real minority rather than
about noise — which is an argument for the candidate DISTRIBUTION (docket
decision 3) over a rule change, since a distribution can carry a 2:1 split and a
rule cannot.

**RESUMPTION, 2026-09-03 — the docket is being worked ONE DECISION AT A TIME, in
sequence, at his instruction; the entry stays open until all seven are ruled.**
- Decision 1 is RESOLVED: the bare third and sixth carry a candidate-root
  distribution, context-dependent; C81's sounding-root rule stands absolutely
  everywhere a single root is recorded. Recorded as the C81 first amendment in
  RULINGS.md.
- Decision 2 needed no ruling: the context probe was built and run the same
  evening (the three UPDATE blocks above), so the decision-1 ruling was made
  against measured numbers as intended.
- Decision 3 is RESOLVED, same day: measured ALONGSIDE first — "probe first,
  decide on measured numbers." Recorded as the C81 second amendment. The
  alongside probe itself is not yet built; whether it is built now or after the
  remaining docket decisions is his call.
- Decision 4, parts one and two, are RESOLVED, same day: the weight is a
  PER-TONE function of THREE measured parameters — duration, metric position,
  and the tone's Hindemith-turbulence contribution (Turbulence with the
  ornamental tone minus without it) — and that measured function IS the
  "significance"; no separate hand-set knob. Recorded as the C82 second
  amendment. The FORM of the function (how the three combine) is later design
  work done with him.
- Decision 4 part three is RESOLVED, same day: the suspension's weight applies
  to its DISSONANT SPAN only, the preparation at full weight — his acceptance
  of the stated recommendation. Recorded as the C82 third amendment. Decision 4
  is CLOSED.
- Decision 5 is RESOLVED, same day: the bare third/sixth root-authority weight
  STAYS 0 until the alongside probe reports, then is SET FROM its measured
  numbers; decision 6's column split lands before any nonzero value goes in.
  Recorded as the C81 third amendment.
- Decision 6 is RESOLVED, same day: root-authority weight multiplies only
  testimony about the root; the configuration columns are split out, their
  per-position shares measured as shares of EVENTS (the duration census
  stays). Recorded as the C81 fourth amendment. The split is a probe code
  change NOT YET BUILT; the close-profile numbers will move at the re-run and
  are not to be cited until re-read.
- Decision 7 is RESOLVED, same day: the command is renamed `root-trace`, its
  report `ROOT_TRACE.md`, CSVs with it — his own ground: "root motion" carries
  the functional-harmonic association this measurement exists to avoid.
  Recorded as the C81 fifth amendment.

**ALL SEVEN DECISIONS ARE RULED (2026-09-03).** What remains in this docket is
BUILD work, now unlocked in this order: (1) the rename (fifth amendment);
(2) the configuration-column split and the re-run that re-reads the close
profile (fourth amendment); (3) the alongside-probe build (second amendment) —
its shape-measuring half is buildable now, but the half that re-runs the trace
CONSUMING the distribution waits on his word for what supplies the
context-dependent weights, which is the one design question still open. This
entry closes in the commit that lands the builds, with the weight question
carried forward.

**BUILDS 1 AND 2 LANDED, same day, at his "proceed as you suggest."** The
rename is complete (`root-trace`, `RootTrace.cs`, `Results\ROOT_TRACE.md`,
`root_trace_events.csv` / `root_trace_phrases.csv`, all git-moved so history
follows); the configuration-column split is built per the fourth amendment
(§9's position table and the position shares of §§12-13 are event shares; root
testimony keeps the weight); the probe was re-run over the full corpus.

**THE CLOSE PROFILE, RE-READ (supersedes the retracted weighted numbers).** The
three-event figure SURVIVES the split, softened: last event 83.3% root position
(was 83.4%); one before, 29.0% third in the bass and 18.2% diminished (were
33.1% / 22.7%); two before, 24.3% fifth in the bass with major at 17.9% (were
27.1% / 13.9%); earlier flat at 61-63%. NEW, readable for the first time — the
fifth-absent column the old weighting zeroed: 25.1% of phrase LAST events and
25.7% of FIRST events are fifth-absent sonorities, against 10.3% two before the
end — the bare dyads concentrate at the phrase's two ends. The step-against-
fourth finding stands unchanged (98.2% / 46.0%, triads-only column). The
sonority-sequence tool prints that the Results PDF is now out of date
(`Tools\PalestrinaCorpus\Report\build-report-pdf.ps1` regenerates it); not run.

Remaining in this docket: build 3, the alongside probe — its shape-measuring
half buildable now, the trace-consuming half waiting on his word for WHAT
SUPPLIES THE CONTEXT-DEPENDENT WEIGHTS, the one design question still open.
This entry closes when that probe lands.

### ISS-218 — shutdown docket 2026-08-30 evening — ✅ CLOSED 2026-08-31: the design session resumed in this commit
**Closed:** its own instruction was to close it in the commit that resumes the
phrase-plan design session. That is this commit: the thread is rebound
(EnterWorktree `E:\ZylaphonX\Zylafaun-ctp`, head 66698e3e, the 47th merge), and
the Q1/Q2 questions are put back to him in the same turn. The queued items
(C77 wiring, the C76 operator design list, Phase 1 visibility, auditions
0fb/0fc, the two offered batteries) remain live work, tracked by their own
rulings and LOOSE_ENDS rows, not by this docket. This commit also adds the four
battery CSVs the 2026-08-29/30 battery commits left untracked
(dissonance_factors, line_phrases, trajectory_cells, held_sonorities — their
.md reports were committed without their data files). Original text follows.

### ISS-218 — shutdown docket 2026-08-30 evening: the phrase-plan design session is OPEN mid-discussion, and four work items stand queued
**Status:** 🔴 OPEN, Priority: High — filed at his "do a full merge and get
ready for shutdown." Close in the commit that resumes the design session.
Bind: EnterWorktree `E:\ZylaphonX\Zylafaun-ctp`; the memory file
`counterpoint-agent-studio-state.md` top blocks carry the detail.

**Where the design session stands (opened tonight, ISS-214 closed by it):**
Q1 (data model) recommended and unobjected: the per-voice per-phrase
contour-plan record layered with position-conditioned cadential gates.
Q2 narrowed to TWO governed quantities: the apex window (corpus: first third,
median 0.27–0.29) and the closing envelope (drive to a tension peak 1.5–2
breves out, liquidate in the last minim). The collective-density floor was
WITHDRAWN — the held-sonority battery (Results/HELD_SONORITY_QUALITY.md,
agent-run tonight) measured collective halts as practice-normal (4.31/100sb,
96.9% perfect-framed). His seed-12345 m3 complaint was then re-diagnosed in
discussion: not sonority structure ("bloodless", his correction) but HARMONIC
FLUX — the m2→m3 move carries BOTH cadence-role formulas (bass falling fifth,
semitone rise) with ZERO tension discharge (consonance→consonance), where the
corpus close discharges ~12.9→8.2. Flux = the per-vertical tension scalar's
delta, sonority to sonority — computable with the engine's own oracle. An
OFFERED-NOT-COMMISSIONED battery: tension-delta distribution at collective
halts vs true cadences (his call).

**The queued items, in recommended order:**
1. His Q1/Q2 word to open the phrase-plan build (values stay his at tuning).
2. The C77 ceiling-anchor WIRING (queued behind the audition; scale the
   per-count table so 4v equals today's effective ceiling; every value a knob).
3. The C76 repair-operator design list (his delegation stands: recommendations
   for his yes/no — what may never be revised, firing sites, per-phrase budget,
   replacement choice, re-verification, determinism).
4. Phase 1 of the deeper-repair plan (same-voice future-pin visibility; his
   settled calls: hard refusal at the abutting approach, C58 stays out).
5. Auditions owed: 0fb (dead-end button — needs a FAILING seed, 2002 or 19)
   and 0fc (repair 1, rides any listening). The unison-doubling battery and
   the flux battery stand OFFERED, uncommissioned.

**Unwired reminders:** ISS-217 (two-voice special case, Low) and ISS-216
(stored-audition regeneration mismatch, Low) are parked, not forgotten.

### ISS-214 — morning resumption docket for the counterpoint thread — ✅ CLOSED 2026-08-30: every docket item disposed, and the Phase 1 design session opened in this commit
**Closed:** its own instruction was to close it in the commit that opens the
Phase 1 phrase-plan design work. That is this commit. Disposition: item 1 =
the design session OPENED 2026-08-30 evening (data-model recommendation (a)+(c)
layered; the seed-12345 audition evidence and the held-sonority corpus battery
are its inputs); item 2 = DECIDED as C77 (ceiling anchors at four voices);
item 3 = DECIDED (VisitCap stands, re-measured only after the C76 repair
operator); item 4 = the audition happened on the 2026-08-30 binary (seed 12345,
his arsis/thesis report — the diagnosis is in ISS-214's successor work; the
dead-end-button audition 0fb remains a LOOSE_ENDS row, not this docket's).
Original text follows.

### ISS-214 — morning resumption docket for the counterpoint thread: the Phase 1 phrase-plan design session and the three calls he parked overnight
**Status:** 🔴 OPEN, Priority: High — filed 2026-08-29 at his instruction at shutdown
("I'm going to count on being able to find this thread and reopen it tomorrow
morning. If you need to add any things to issues for tomorrow morning to
facilitate that, do so."). Close this issue in the commit that opens the Phase 1
design work, once the docket below has been put to him.

**Where the thread stands at shutdown (all pushed, tip a0c6916d):** Phase 0 of the
line/closure work is DONE — the phrase-trajectory battery
(`Tools\PalestrinaCorpus\SonoritySequence`, mode `trajectory`) ran over the whole
corpus; the numbers are in `Tools\PalestrinaCorpus\Results\TRAJECTORY_ANALYSIS.md`
(commit a0c6916d). The C75 first amendment (held-tone discipline) is built
(48795de0) and measured (dc16f510: zero outcome flips, 95/126 deployments changed
content). The binary in this tree's `bin\Debug\net10.0-windows` (built 2026-08-29
20:02) carries everything; his audition of it is owed.

**DOCKET STATUS 2026-08-30 afternoon:** item 2 DECIDED (C77 — ceiling anchors
at four voices; wiring queued behind the 0fb/0fc audition so the audition's
seeds stay put); item 3 DECIDED (his "OK" — VisitCap stands, re-measured only
after the C76 repair operator); item 4 IN PROGRESS (fresh instance launched
for 0fb/0fc); item 1 (the Phase 1 phrase-plan design session) is NEXT after
the audition, at his 10a word — close this issue in the commit that opens it.

**The morning docket — items for him, in recommended order:**
1. **The Phase 1 design session (the next ordered step).** The phrase-plan data
   model, designed WITH him. Alternatives already on the table: (a) a per-voice
   per-phrase contour-plan record; (b) interior goal pins through the existing C74
   future-pin machinery; (c) position-conditioned gates only — and they layer
   rather than compete ((c) for the cadential zone, (a) or (b) for line). Phase 0
   already sharpens one knob: the corpus apex is EARLY (median position 0.27–0.29,
   40% in the first fifth) — an apex window belongs in the first third, and the
   line's shape is a fast rise then a long steepening descent, not a mid-phrase
   arch.
2. **The voice-count ceiling anchor (his open call from 2026-08-29 evening).** The
   measured equal-quantile per-count ceiling table is 2v 4.7 / 3v 11.5 / 4v 13.6 /
   5v 14.8 / 6v 24.7 / 7v 28.2 / 8v 27.8. Anchoring at 3 voices (as computed)
   tightens 2-voice writing and loosens 4-and-up; anchoring to preserve current
   4-voice behavior shifts the whole table. His pick starts the wiring.
3. **Seed-2002 VisitCap relief: stands or relieved.** Recommendation on record:
   leave the cap alone until VisitCap deaths spread beyond marginal seeds.
4. **Audition of the current binary** — the first build carrying the C75 held-tone
   discipline, the direct answer to his "dreadful" complaint's loudest component.

---

### ISS-180 — four of the Rhythm Studio's five input methods do not draw on the resultant lane — ✅ CLOSED 2026-08-30: every panel draws on it now, and D274 settled the last open question
**Closed 2026-08-30.** All six input methods write to the header lane: the Rhythm
Generator through `RegenerateFromClocks`, Accent Bars and Keypad Notation Entry through
`ShowStripOnDisplayLane`, Traditional Rhythms through `RefreshTraditionalSequence`,
Cellular Rhythms through its own reduction, and Rhythm Templates through
`RefreshTemplateOnsets`. The four decisions it held for him are settled: (1) the keypad's
in-drawer percussion line was DELETED by D256 (2026-08-28) as superseded by the header
lane, and its missing write caret is ISS-207; (2) the header lane draws a template
realization in the TEMPLATE'S meter, which is what the panel's Meter readout then shows;
(3) D274 (2026-08-30) settles the per-role question by removing roles altogether — a
template produces events with accents and nothing else, so there is one row to draw;
(4) the lane redraws for the panel that opens and clears where that panel has produced
nothing.

The entry as it stood follows, moved verbatim.

### ISS-180 — four of the Rhythm Studio's five input methods do not draw on the resultant lane
**Status:** 🟢 OPEN, filed 2026-08-20 (branch `wip/rhythm-generator`) under D209, which
moved the lane into the window's permanent header on his order. His words carry the
deferral: "Eventually, we'll hook all the drawers up to it, so whenever a rhythm is
generated, it is displayed at the top."
**Priority:** LOW — nothing is broken and nothing is lost; the lane simply says less than
it could.

**What is missing.** The resultant lane (`GeneratorLane`, a `PercussionChannelLane`) now
stands in the permanent header under the Meter / Bars / Cycle line and is on screen
whichever drawer is open. Only the **Rhythm Generator** writes to it — through
`RegenerateFromClocks`, which calls `GeneratorLane.Render(sig, barCount, rows, notes)`.
The other four input methods leave it holding whatever the generator last drew, or empty:

1. **Accent Bars** — edits the strip; the lane never redraws.
2. **Keypad Notation Entry** — has its OWN percussion line inside its drawer, which is a
   second, separate rendering of the same kind of thing.
3. **Traditional Rhythms** — the picked sequence is computed by
   `JoinTraditionalSequence` and fed to Play and Save, but never drawn.
4. **Rhythm Templates** — draws its realization in its own in-drawer lane, one row per
   role plus the union row, in the TEMPLATE'S meter rather than the studio's.

**What it costs today.** A rhythm built by any method other than the generator is heard
and saved but not seen on the window's own lane, so the header can show a rhythm that is
not the one Play would sound. The Indefinite Percussion Line reading — the notation view
— is reachable only for generated rhythms.

**What is his to decide.**
1. Whether the keypad's in-drawer percussion line and the template drawer's role lane are
   REPLACED by the header lane or kept alongside it. The keypad line is an editing
   surface with a caret, which the header lane is not, so replacing it is not a
   like-for-like swap.
2. What the header lane shows when the open drawer's rhythm is in a different meter from
   the studio's — the template drawer's realization is in the template's meter, not the
   studio's, and the lane's whole frame of reference is the line above it.
3. Whether the lane shows per-role rows for a template realization, or only the union.
4. Whether it clears on a drawer change or holds the last rhythm drawn.

### ISS-215 — TEMP: context for the points-of-imitation placement work — ✅ CLOSED 2026-08-30: the reopened session read it and did the work it pointed at
**Closed:** the entry was written to be read once by the reopened session and
moved here after, as its own text ordered. That is this commit. **One correction
for the record: its item 5 was STALE when written.** It described the engine
abandonment as "undiagnosed" with "which gates kill them not yet known" and cited
296 of 476 tones — the pre-C74 state. The diagnosis had in fact been measured on
2026-08-28 and recorded in ISS-209, and C74 was ruled and built the same day as
its repair, taking four-voice realized statement tones from 170 to 316 of 508.
The re-measurement this session ran on the current head is filed under ISS-209;
its headline is that the own-pin valve now carries 91% of the remaining loss, the
relief sweep 9%, and that every pin-to-pin melodic ban proved to be across a
phrase seam, closing ISS-209 direction (d). Items 1 to 4 and 6 of the chain below
stand as written. Original text follows.
### ISS-215 — TEMP: context for the POINTS-OF-IMITATION PLACEMENT work (why points are hard to place), for the restarted session
**Status:** 🟡 OPEN, filed 2026-08-30 at his order at restart ("we're going to be
working on points and why we're having trouble placing them — provide any context
at the top of issues (temporary) for that"). **TEMPORARY: move to
ISSUES_RESOLVED.md once the reopened session has absorbed it.** ISS-214 below is
the OTHER standing docket (the line/closure Phase 1 design front, 08-29); this
entry carries the point-placement front (built 08-28, rulings C72 + two
amendments and C73 in RULINGS.md). Bind: EnterWorktree `E:\ZylaphonX\Zylafaun-ctp`;
the memory file `counterpoint-agent-studio-state.md` top blocks hold the detail.

**THE PLACEMENT-LOSS CHAIN, top to bottom — where a point of imitation can fail
to land, with the 2026-08-28 measurements (20 free-fabric seeds, 7 points each,
corpus chants, 96 boundaries; the probe recipe is in the C72 second amendment's
memory block — console-capture over `CounterpointAgentDeployment.Deploy`,
regexes over the Inspector lines):**

1. **Form level — no loss.** `Form\FormPlanner.cs` draws every requested point
   (lengths from the corpus table, floored at soggetto + close); the scaffold
   emitter (`Form\FormPlanning.cs`) gives each its span. Boundaries elide at the
   drawn 0.72 (`FormPlannerOptions.ElisionRate`); observed draw 64.6% (noise).
2. **Phrase floor — measured 77 of 112 phrases took a point.** The imitation
   planner (`Imitation\ImitationPlanning.cs`, `TryPrepare`) refuses a phrase
   under the floor: the drawer's "Shortest phrase planned" (default 8) at
   non-elided phrases, the computed `ElidedMinPhraseGivenNotes = 5` at elided
   ones. THE FIRST PHRASE has no preceding boundary, so it always keeps the
   user floor — a short first point takes no imitation plan at all.
3. **Entry level.** Followers space at the soggetto's DRAWN lag (C72: joint
   rhythm × lag × interval draw, `SubjectImitationDesign.Draw`, ladder-relaxed,
   fitted to the shortest point the soggetto leads); a follower whose slot
   would reach the cadence zone (`gLast − 2`) pairs with the previous follower
   or dies; short points clamp the lag.
4. **Statement level, at PLAN time.** A statement pins only if ≥ 4 tones fit
   before the cadence zone (`StatementLayout` + `LegalPrefix` truncation:
   window, melodic bans, weak-minim step rule, cross-entry consonance, elided
   seam consonance). A 5-given-note point offers 2 notes → only all-minim
   rhythms carry 4 tones; failures fall to `EntranceOnly` (entrance kept, pins
   lost). An eliding leader that cannot carry the seam anchor retries plain.
5. **Statement level, in the ENGINE — THE DOMINANT LOSS, undiagnosed: 296 of
   476 planned statement tones (62%) died with entries the engine abandoned
   during the solve** (`JointVoiceSearchEngine` — pin resolution ~line 1180,
   `AbandonImitationEntriesInPhrase` ~line 2851: a death in phrase p abandons
   p AND p+1 per voice; `imitation-entry-abandoned` in the refusal counts).
   WHICH gates kill them is not yet known — this diagnosis is the standing
   next investigation, and likely the heart of "trouble placing points."
6. **Overlap (elision) level.** Of drawn-elided boundaries, 66.1% carry a true
   overlapping entry → 42.7% of ALL boundaries overlap vs the corpus's 53.4%
   within-one-semibreve rate. Remaining losses: per-entry seam feasibility and
   cadence-role eligibility (bass and suspension carriers never elide; the
   cadence planner assigns roles blind to the coming elision).

**HIS ORDERED NEXT WORK on this front:** (a) the DESIGN PASS WITH HIM —
seam-aware cadence-role assignment + the statement tail reaching INTO the
cadence zone (his "I take your recommendation", 2026-08-28); (b) the
engine-abandonment diagnosis (item 5). **Reading the output:** the Inspector's
"Form plan" line says how many boundaries elide; the "Imitation plans" line
gives per point g (given notes), e (entries), s (pinned statement tones),
b (breath tones), el (first voice elides into the previous close).

### ISS-208 — TEMP: context reconstruction for the restarted ctp session — ✅ CLOSED 2026-08-28: the reopened session read it, reconstructed, and closed it as the entry itself ordered
**Closed:** the entry was written to be read once by the reopened Counterpoint
Agent Studio session and then moved here in that session's first commit. That is
this commit. The session bound to the thread, read the three 2026-08-28 blocks of
the per-machine memory file, and holds the context the entry lists. Original text
follows.

### ISS-208 (original) — TEMP: context reconstruction for the restarted Counterpoint Agent Studio session (2026-08-28)
**Status:** 🟡 OPEN, filed 2026-08-28 at his order ("I want to restart this session…
put at the top of issues a temp entry for you to read when I reopen this").
**This entry is TEMPORARY: once the reopened session has the context, move it to
ISSUES_RESOLVED.md in its first commit.**

1. **Bind:** Counterpoint Agent Studio thread — EnterWorktree
   `E:\ZylaphonX\Zylafaun-ctp`, branch `wip/counterpoint-agent-studio`. Then read
   the top three dated blocks of the per-machine memory file
   `counterpoint-agent-studio-state.md` — they hold the whole of 2026-08-28.
2. **Where things stand (all committed AND pushed, tip 7a888432):**
   - **C73** (RULINGS.md): the C.F. Freedom slider is GONE; a "Subject source"
     DropList (Polyphonic model / Chant paraphrase / Cantus firmus / Free
     invention) stands in its place; the two last-named entries are unwired
     (LOOSE_ENDS 0el). Closed ISS-151.
   - **C72 + two amendments** (RULINGS.md): point boundaries ELIDE at the drawn
     0.72 rate (breath = the exception); each soggetto draws rhythm + entry lag
     + entry interval JOINTLY, fitted to the shortest point it leads, constraints
     relaxing on a ladder; the eliding voice re-strikes its own cadence close
     (ElidedCloseRewriter); the "Entry delay (semibreves)" drawer control is
     REMOVED. Measured over 20 seeds: 42.7% of boundaries carry a true overlap
     (corpus: 53.4%); realized statement tones 147 → 170.
   - Suite baseline: 3,323 green + 6 known reds under the OutDir redirect (2
     ISS-185 + 4 redirect artifacts). His app instance was relaunched from this
     tree's 2:28 PM build, which is CURRENT with everything above.
3. **His ordered next work, in his sequence:**
   - The DESIGN PASS WITH HIM (his "I take your recommendation"): seam-aware
     cadence-role assignment + the statement tail reaching INTO the cadence
     zone — bring alternatives, not a finished design.
   - The ENGINE-ABANDONMENT diagnosis: 296 of 476 planned statement tones (62%)
     die with entries the engine abandons during the solve — now the dominant
     loss, measured 2026-08-28.
   - Stage 3 of the C73 plan: the FREE INVENTION subject generator ("Yes, free
     invention first"), then paraphrase alterations (his ruling on the allowed
     operations first), then parody (gated on ISS-206, the corpus licensing).
4. **Owed him:** auditions 0en (elision + joint design), 0em (Subject source
   list), 0ej (C71 soggetto rhythm), 0ed (C69 outlier detector); the ISS-172
   next-move ruling (false relation survives C69).
5. **His communication orders in force** (memory files exist for each): every
   ISS/C/D number cited to him carries a one-line statement + a file link;
   2+ lists in one message take per-list letter IDs; literal language, no
   analogy; "?" questions want discussion, not code.

### ISS-151 — the C.F. Freedom dial below 100 — ✅ CLOSED 2026-08-28 by ruling C73: the choice is CATEGORICAL, the dial is gone
**Closed:** the issue's own closing question — "whether a dial is the appropriate
control at all, if the real choice turns out to be categorical rather than
gradual" — was answered by his C73 ruling: the slider is replaced entirely by
the "Subject source" drop list of the four repertory approaches (Polyphonic
model, Chant paraphrase, Cantus firmus, Free invention). What the values 1–99
"should mean" is thereby settled as: nothing on the surface. The part-chant
middle band is DORMANT — its machinery (the C24 scale's InteriorPinFraction
band) is untouched but no control reaches it; it survives only inside agents
saved in the dial era, which keep their stored degree until the user picks an
entry. Re-raise only at his word. Original text follows.

### ISS-151 (original) — the C.F. Freedom dial below 100: what 1–99 mean in the free-fabric era, and whether a dial is the right control
**Status:** ⏸️ OPEN, Priority: LOW — deferred by the user 2026-08-12 ("Later. Free
still isn't right. When we get free right, then we'll work on what the Slider
control values mean below 100"). Filed under his standing not-now rule.

Since C41/C42, dial value 100 is the free-fabric mode: the chant is a derivation
source only, and the form (point count, point lengths, cadence degrees, subjects)
comes from the corpus tables. Values 1–99 still run the older path — the chant used
as a literal cantus firmus with per-note freedom — the very use C41 judged wrong at
the top of the same scale. What its absence costs today: the dial presents one
continuous scale whose top value is a different kind of operation from every value
below it, and nothing on the surface announces the break at 99→100. What is his to
decide (C42 item 1, recorded OPEN there): what the values below 100 should do once
free fabric is judged right — and whether a dial is the appropriate control at all,
if the real choice turns out to be categorical rather than gradual. Gate: parked
until the free-fabric mode itself is judged right.

### ISS-192 — flats into centonization/corpus-fitting — ✅ CLOSED 2026-08-25, designed WITH him (D235/D236) and BUILT
**Closed:** the design conversation ran in two rounds the same day — the four
top-level questions (D235: per-note full-fidelity storage; the mode and its pass
win on disagreement; inferred = marked standing; the singers' rules on generated
B's) and the four sub-decisions (D236: ONE unified ModalColorPass absorbing the
retired AccidentalInflectionPass's raising rules; flattening outranks raising as
a knob; modes 7/8 flip to baked B-natural; stored fragment color as Strong-tier
weighted evidence). Built at 4f3b67ba (pass + 7/8 flip) and 386429b3 (carrier
storage + threading): `CentoFragment.FlatClasses` sliced from the whole source
melody, syllable slices deriving color from their source reference at the point
of copy, `MelodicSegmentResult.FlatClasses` → the pass at the projection sites,
the corpus CF colored at its degree→MIDI boundary. Walker golden digest
re-captured (the accepted D236(3) seed-output change); an anchored-walk
fallback hole the new mode-7 geometry exposed was fixed (the walk is refused,
never an illegal seam). STATED LIMITS at closure: the corpus-word-query path
(DataAnalytics hydrator) carries no source reference, so it runs rules-only;
formula-memory replay re-derives color by rule rather than replaying stored
color; hand-authored syllable cells have no source and carry all-None. Audible
audition owed: LOOSE_ENDS 0dm.
**Closed:** engine + calibration built harness-first; the calibration table
(`Design, etc/FLAT_INFERENCE_CALIBRATION.md`) went to him and he accepted the
recommendation: STRONG-AND-ABOVE counts as an inferred flat (71.2% precision at
71.4% recall); the Certain class was DEMOTED into Strong — the tritone-leap rule
measured 57.9% on 19 firings, below the 62.5% base rate. The consumption rule is
named once in code: `FlatInferenceClass.CountsAsInferredFlat()`. Corpus-wide,
Strong flags 1,449 of 3,761 B notes; 53.2% stay Undecidable (NOT B♮).

### ISS-190 — the per-row color statistic — ✅ CLOSED 2026-08-25, in the report
**Closed:** every D232 genre row now carries its modal color, measured on a fresh
parse of each Raw (pitch identity survives the mode-0 re-basing): Alleluia 1,397 B
notes (3% marked, 36% inferred), Hymn 1,157 (14%, 28%), Benedicamus 492 (10%,
39%), Antiphon 310 (6%, 37%). Report regenerated in `Design, etc/
MORPHOLOGY_CORPUS_ROWS.md`. The library rows are UNCHANGED — whether any Mode
dimension is amended on this evidence stays HIS call.

### ISS-191 — flat statistics into the mode statistics — ✅ CLOSED 2026-08-25, with one part deliberately left out
**Closed:** `CantusModeStatistics` gained BNoteCount / MarkedFlatCount /
InferredFlatCount (+ share properties), computed per mode by the extractor from
the shared `FlatColorMeasurement`. Inert to generation until a later ruling wires
them (they reach generated defaults only at the next corpus regeneration). LEFT
OUT, deliberately: the ModalIncipitProfileAnalyzer half — it lives in the dead
Core engine and serves mode-confusion logic; a flat rate there would have no
consumer. His to reopen if he wants it anyway. The original entries follow.

### ISS-189 — Modal color, step 2: the flat-inference engine, calibrated against the 228 marked entries
**Status:** 🟢 OPEN, filed 2026-08-25 (the plan's Phase 4). **Blocked by ISS-188;
blocks ISS-190/191/192's inferred-flat use.**
**Priority:** MEDIUM — his words: modal color important "fairly soon."

**What it is.** Infer unmarked B♭s from the line, the way the singers' own rules ran:
(1) the direct F↔B tritone leap (near-certain flat, rare); (2) the outlined tritone —
B and F bounding one melodic span, window size a knob; (3) "una nota super la" — a
lone B as upper neighbor above A (likely the largest recoverable class); (4)
hexachord/ambitus context (soft F–D span vs hard G–E span); (5) the mode prior
(modes 5/6 near-default B♭; 1/2 with F emphasis often; 7/8 rarely — agreeing with
`ModalContract`'s existing Protus/Tritus-with-B♭ step tables). Output per note is a
GRADED confidence class, never a bare yes; the undecidable stay labeled undecidable.

**Build the calibration harness FIRST:** run every candidate rule over the 228 marked
entries with marks hidden; report precision and recall, per rule and combined — the
same discipline that disqualified mode inference on 2026-08-25 (ISS-187's history).
**HIS GATE:** he sees the calibration table and rules which confidence classes count
as "inferred flat" for which consumers; nothing consumes inference before that
ruling. Known limits, stated up front: ~11% marking density bounds ground truth; an
unmarked B inside a marked entry is only probably natural (the harness tests this
assumption but cannot escape it); regional/period variation puts a ceiling no rule
set passes.

### ISS-190 — Modal color, step 3: a per-row color statistic in the D232 measurement
**Status:** 🟢 OPEN, filed 2026-08-25 (the plan's Phase 5, item 1e). **Blocked by
ISS-188 (marked flats) and ISS-189 (inferred flats); needs ISS-187 closed first.**
**Priority:** MEDIUM.

The D232 measurement pipeline gains a modal-color statistic per genre row:
marked-flat rate, inferred-flat rate, undecidable rate. Report regenerated
(`Design, etc/MORPHOLOGY_CORPUS_ROWS.md`); HE decides whether any library row's Mode
dimension is amended. Named limitation from the plan: rows written under ISS-187 embed
color-blind Mode values; amending them later changes matcher behavior at that moment
— an expected before/after, not a defect.

### ISS-191 — Modal color, step 4: flat statistics into the mode statistics and incipit profiles
**Status:** 🟢 OPEN, filed 2026-08-25 (the plan's Phase 5, item 2e). **Blocked by
ISS-188; uses ISS-189 where he has ruled its classes usable.**
**Priority:** LOW-MEDIUM.

`CantusModeStatisticsExtractor` and `ModalIncipitProfileAnalyzer` gain flat-rate
measures, feeding the corpus-derived mode defaults the codegen writes. Measurement
and reporting only; no generated sound changes.

### ISS-188 — Modal color, step 1: the flat carried through the corpus parser — ✅ CLOSED 2026-08-25, same day
**Closed:** Step A refuted the one-note reading and he confirmed the word-scope rule
("I confirm 3b"): a flat character flats every following B at its own octave up to
the next word boundary. Step B: `CantusMelodyParser` rebuilt around ONE shared
character walk emitting (pitch, isFlat) pairs — degree emission and flat flags can
never disagree — with `FlattedNoteIndices(raw)` public; naturals (`I`/`Y`/`Z`)
cancel defensively (none occur in the corpus); `w`/`x` stay skipped as before.
Step C: `VolpianoFlatMapService` (cached by MelodyId, Inspector-log line on a
Raw-string contract violation). Nine tests including a full-corpus reparse guard
(every stored degree array reproduced byte-for-byte) and an every-flagged-note-
is-a-B invariant. Suite 3,233 green + the two pre-existing ISS-185 rhythm
failures. The original entry, with the Step-A evidence, follows verbatim.

### ISS-188 — Modal color, step 1: verify the Volpiano flat-scope rule, then carry B♭ through the corpus parser
**Status:** 🟢 OPEN, filed 2026-08-25 on his approval of the modal-color plan (this
conversation; "modal color will be very important fairly soon"). Phases 2–3 of that
plan. **Blocks ISS-189, ISS-190, ISS-191, ISS-192.**
**Priority:** MEDIUM-HIGH — first in the modal-color chain.

**The plan it belongs to (recorded here in full, five issues):** ISS-188 (parser),
ISS-189 (inference engine), ISS-190 (measurement statistic), ISS-191 (mode
statistics/incipit profiles), ISS-192 (centonization/generation — design WITH him).
ISS-187 (the D232 report review) precedes them all and does not depend on them.

**Step A — the fact to settle FIRST (cheapest step, poisons everything if wrong):**
does a written Volpiano flat (`i`, low-octave `y`) govern only the note it touches, or
run to the end of the word? Verify against the Volpiano specification AND against the
228 corpus entries that carry flat signs (their figures will betray the convention).
Bring him the finding with evidence BEFORE building on it. The project's parser
comment currently assumes the one-note reading; that assumption is what needs
verifying.

**Step B — the parser correction (small, contained):** `CantusMelodyParser` (and the
matching change in DataAnalytics `VolpianoParser` so the char-span maps stay aligned)
emits, beside the degree array, a sparse list of flatted note indices per melody under
the Step-A rule. Tests against hand-checked entries. **Step C:** a cached derivation
service beside `VolpianoIndexMapService` — entry in, flat-index list out, computed
from the stored Raw strings. No schema change, no corpus regeneration, no existing
consumer touched.

**Corpus fact:** only 228 of 2,132 entries contain any flat sign (1 uses `y`, 0 use
`z`); absence of a mark is NOT evidence of B♮ — Cantus transcribers mark only what
their source shows.

**Step A finding (2026-08-25, measured; awaiting his confirmation before Step B):**
the ONE-NOTE reading is refuted; the flat runs TO THE END OF THE WORD. Evidence:
(1) within flat-marked words, 45 later B's stand bare after an `ij` — B♮ beside B♭
inside a single word is musically implausible, and under word scope those are simply
still flat; 31 words also re-mark (`…ij…ij…`), legal redundancy under word scope;
(2) music21's volpiano parser (reference implementation of the Cantus convention)
documents `e--we--e--We--e` → E, E♭, E♭, E, E — the accidental persists past its own
note and across a syllable break until cancelled; (3) across word boundaries the
word-scope signature appears: after a flat-marked word, 95 later B-bearing words
re-mark the flat and 89 leave B bare (a genuine reversion to B♮ — chant alternates);
(4) NO natural signs (`I`/`Y`/`Z`) and no E-accidentals (`w`/`x`) occur anywhere in
the corpus, so cancellation handling is moot in our data (Step B still treats a
natural defensively as a canceller if one ever appears). Proposed Step-B rule: a
flat character flats every following B AT ITS OWN OCTAVE (`i`→`j`/`J`, `y`→`b`/`B`,
`z`→`q`/`Q`) up to the next word boundary (`---`).

### ISS-187 — D232 corpus-measured morphology rows — ✅ CLOSED 2026-08-25, the rows are in the library
**Closed:** he reviewed `Design, etc/MORPHOLOGY_CORPUS_ROWS.md` and accepted it as-is
("I'm good with it. Begin implementation."): the two mode-0 assumptions accepted,
Benedicamus Domino kept with the floor-2 band (2–3), no knob changes. The four
measured rows were written into `PhraseStructureLibrary` the same day: the three
replaced presets (CompactModal ← Antiphon, PatternedRepetition ← Hymn,
MelismaticRefrain ← Alleluia) carry the measured dimension values and default
sequences in `MorphologyPresetRegistry` (Boundary keeps its hand value — that
dimension was pinned by the pipeline, never measured), and Benedicamus Domino is a
new eleventh row with its own baseline profile. A drift-guard test
(`Library_MeasuredRows_MatchThePipelineOutput`) re-runs the pipeline and fails if
the library drifts from what the corpus measures. Consequence, deliberate: the
Morph. phrases β switch now changes the phrase skeleton for the three measured
presets (the measured rows live only on the morphology path). The original entry
follows verbatim.

### ISS-187 — D232 corpus-measured morphology rows: his review of the report, then write the rows into the library
**Status:** 🟢 OPEN, filed 2026-08-25 (branch `wip/chant-studio`) at his word ("Put this
in issues so we can start on it tomorrow morning").
**Priority:** HIGH — this is the next morning's work; Phase 4 of the morphology
phrase-structure engine is blocked on it.

**Where things stand.** The D232 measuring pipeline is BUILT, green, and pushed
(commit `b49d25d7`): `Services/Generators/GregorianChant/Structure/Morphology/
CorpusMeasurement/`. Its output — the report he reviews — is
`Design, etc/MORPHOLOGY_CORPUS_ROWS.md`: knob values, threshold tables, the
span→phrase-kind classification table, and four proposed rows (Alleluia 526,
Hymn 326, Benedicamus Domino 318, Antiphon 86). **Nothing has been written into
`PhraseStructureLibrary`** — his review is the gate (LOOSE_ENDS row 0dk).

**His decisions, waiting:**
1. The two mode-0 [DESIGNER] assumptions (all 527 Alleluias and 222 Benedicamus
   entries carry no source mode): final = last note, and the melody's most frequent
   degree above the final standing in for the modal tenor. Accept, or exclude mode-0
   melodies — which forfeits the Alleluia row and most of Benedicamus. (Heuristic
   mode inference was evaluated and rejected: 40% exact at confidence ≥0.25 against
   the 655 known-mode melodies; details in the report and ruling D232 first
   amendment.)
2. Benedicamus Domino's median is ONE phrase, but `TemplateRow.MinPhrases` floors
   at 2. Lower the library floor to 1, keep the floor and the row's 2–3 band, or
   drop the row.
3. Any knob, threshold, or classification-table cell he wants changed — regenerate
   with: run the `CorpusMorphologyMeasurementTests` with environment variable
   `ZYLAFAUN_MORPHOLOGY_REPORT=<output path>`.

**Then the build step:** write the approved rows into `PhraseStructureLibrary` —
replacements per his 3b choice (Alleluia→MelismaticRefrain hand row,
Hymn→PatternedRepetition, Antiphon→CompactModal; Benedicamus Domino is a NEW row) —
and close this issue and LOOSE_ENDS 0dk in that commit.

**Corpus fact recorded here so it is not re-derived:** Kyrie, Sanctus, Agnus Dei, and
Gloria exist in the corpus only as ~10-note single-dash incipit tokens ("mmel"/"mtha"
ids), not full melodies — no measured row is possible for them unless the corpus
itself grows (the Cantus Corpus Builder dialog is the tool for that).

### ISS-169 — hovering the pointer over notes, nothing clicked, moved and changed them — ✅ CLOSED 2026-08-16, the day he reported it
**Status:** reported by him 2026-08-16 ("the mouse, when just tracking over the notes
with nothing clicked, is changing notes, moving notes. It's all kinds of weirdness")
and fixed the same turn on branch `wip/piano-roll`.

**The mechanism.** The lane's drag machinery runs from flags armed at mouse-down and
cleared at mouse-up — and the clearing lives in the RECTANGLES' mouse-up handlers. A
gesture whose release those handlers never see leaves its flags armed: a refused mouse
capture is enough, since the release then lands on the canvas, where no rectangle's
handler runs. With `_pendingDrag` or the D178 tone-drag state stranded, every later
MouseMove over any note ran the drag body with NO button held — rectangles followed the
passive pointer, previews sounded, and the next click committed an edit nobody made.
The D178 tone drag (built 2026-08-15) added one more gesture that could strand, and its
mouse-up branch stands in front of the others, so one strand also blocked every later
release from clearing the rest — the cascade he saw.

**The fix is an invariant, not a patch:** with the left button up, no drag can be in
progress — so `NoteRect_MouseMove` now treats ANY armed drag state seen button-up as a
stranded gesture and cancels it whole (`CancelStrandedPointerGestures`): tone drag,
stretch, move drag, group drag — rectangles back where the model says, preview
silenced, capture released, the open undo recording abandoned, one Inspector line
written. A strand now survives at most until the next hover and commits nothing. At the
likeliest source, `BeginToneDrag` refuses to arm at all when its mouse capture is
refused — the tone stays selected and the drag simply does not start.

**Verify by:** the reported weirdness gone — hover moves nothing, changes nothing; and
after any interrupted gesture (press a notehead, alt-tab away, release elsewhere) the
next hover is inert. Suite 2967/2967 green.

### ISS-157 — take the arrow glyph off the two-path toggle buttons (D170) — ✅ CLOSED 2026-08-14, the day it was filed
**Status:** filed and built the same day on branch `wip/piano-roll`. He queued it —
"put that in an execution queue" — and cleared it to run a few minutes later with
"Proceed."

**What was done.** Both styles in `Styles/ButtonStyles.xaml` lost the `StateGlyph`
TextBlock and the left-hand column it sat in: `SplitBorderToggleButton` (a plain
`Button`, state through `SplitBorderToggle.State`) and `SplitBorderCheckedToggleButton`
(a `ToggleButton` following `IsChecked`). The `ContentPresenter` now takes the padding
directly and centres in the whole width, and the triggers that switched the glyph text
between ⇅ and ⇵ are gone. Everything else of the look is untouched — the passive gray
outline on three sides, the white label on black, no focus highlight, and the
`UseLayoutRounding` + `EdgeMode="Aliased"` pair that keeps the 1px lines from rendering
blended and dimmed.

**Verified, not assumed.** The lit edge is now the ONLY state indicator, so a broken
edge would leave the button saying nothing at all. The offscreen harness set each state
in turn and read the template parts back: Initial → top visible, bottom collapsed;
Alternate → top collapsed, bottom visible; `StateGlyph` resolving to null in both. The
keypad was rendered at its hosted width of 200 and looked at, per that control's
standing rule.

**Widths.** Dropping the glyph column narrowed the keypad's button from 69 to 56 device
units — still well inside the 200. The other two buttons wearing the look
(`PercussionChannelLane`'s Drum Map / Indefinite Percussion Line, `SketchView`'s Form
Templates / Inventio) carry labels long enough that losing the column costs them
nothing; both fix their width with `WidestLabelWidth` and neither depended on the
glyph.

**Also updated in the same commit:** CLAUDE.md's two-path-button rule, which told
future sessions to put an arrow at one end of the label and is now an explicit
instruction not to; the two style header comments; the superseded 2026-07-29 audition
row in LOOSE_ENDS, which had asked him to check the arrow's position; and audition row
0bf, which now asks whether the moving line reads clearly enough on its own — that
being the whole point of D170.

**House-wide.** The styles are shared, so every button wearing the look loses its arrow
at the next merge, in every thread.

### ISS-145 — Playback output level is hot enough that an ordinary chord distorts — ✅ CLOSED 2026-08-10 by the D134 first amendment (master volume)
**Status:** measured and filed 2026-08-10 on branch `wip/piano-roll` while building the
three-stop registration (D134); PRE-EXISTING, not introduced by it. Closed the same day
when he heard it — "the distortion is awful" — and asked for a master volume control.

**The finding.** `SoundfontPlayer` sets FluidSynth's `synth.gain` to 0.5, which is 2.5×
FluidSynth's own default of 0.2. Rendered measurements at velocity 110, left channel,
with NO mixing of any kind — one soundfont on one synthesizer, exactly as the app ran
before the D134 build — put a six-note chord at peak 1.9322 and 4,126 of 44,032 samples
past full scale. A single note had ample headroom; the distortion appeared as soon as
several notes sounded together, which is most of the time in this program.

**Densities measured on the shipped 8'+4' registration** (summed peak, velocity 100):
0.616 one voice, 0.955 two, 1.245 three, 1.635 four, 2.556 six, 3.003 eight. At velocity
127: 0.701, 1.145, 1.480, 2.027, 2.943, 3.733. So anything past two voices overloaded.
For comparison the 8' ALONE at six voices peaked at 1.589 — already over. Adding the 4'
did not create the problem; it made an existing one plainly audible.

**How it was closed.** A master volume applied to the SUMMED FLOAT MIX, immediately
before the conversion to the sound card. His question — whether the distortion happened
before the mixer — had a decisive answer: FluidSynth writes floating point, in which a
value above 1.0 is just a number and nothing has been lost, so scaling at that point
removes the overload rather than quietening something already spoiled. Default 0.30,
clean through eight voices at velocity 100 and six at 127; the one measured case still
over is eight voices at 127, at 1.12, which the output clamp catches.

**What was NOT done, and stays available if he ever wants it:** `synth.gain` itself is
untouched at 0.5, and the last stage is still a hard clamp rather than a soft limiter. A
limiter would let him raise the master without harsh clipping, at the cost of changing
the character of loud passages — his call, not taken.

### ISS-142 — the body-saturation measurement over the Palestrina corpus: machinery built, the run delegated — ✅ CLOSED 2026-08-08, official run complete
**Status:** filed 2026-08-08 (this thread, the measuring half of the Palestrina folder
split). The detector is built, smoke-verified, and run-to-run deterministic; nothing is
measured into the record yet. The complete procedure — commands, verification checkpoints,
the heuristics-document section to write, the closure step — is
`Tools\PalestrinaCorpus\BODY_SATURATION_RUNBOOK.md`. It is deliberately mechanical: the
executing session follows it and moves this entry to ISSUES_RESOLVED.md in the run's
commit. Where a judgment call appears to be needed, stop and report instead of deciding.

**Why:** his order 2026-08-08 — "we need a proper body-saturation measurement from the
corpus" — answering the counterpoint thread's C32 figure-vocabulary plan at its §7d with
that section's option (2): measure the share of tones lying inside completed figure
statements over the corpus BEFORE that plan's Phase B builds statement pricing. Phase B
(ctp thread) waits on this number. The plan lives in the ctp tree
(`Design, etc\FIGURE_VOCABULARY_AND_LINE_SHAPE_PLAN.md`); this entry cites it and copies
none of it. Marking §7d ANSWERED is the ctp thread's own edit, in its own tree.

**What was built (this commit):** `PalestrinaAnalysis\Saturation.cs`, report section 14 in
`PALESTRINA_ANALYSIS.md`, and two new CSVs (`body_saturation.csv`,
`body_saturation_figures.csv` — these exist in `Results\` only after the run lands). The
definitions and every decision embedded in them are listed in the runbook §2–3.

**CLOSED 2026-08-08 — the official run:** the corpus analyzer was re-run against the
committed 37-file manifest (unchanged); the diff was scoped exactly as expected —
`PALESTRINA_ANALYSIS.md` at line 2 (timestamp) and the new section 14 only, all 16 prior
CSVs byte-identical, two new CSVs added. Headline numbers at n=4 (the primary reference
length): exact-mode body coverage 75.0%, top5-family (closed-stock) body coverage 20.8%,
contour-only body coverage 99.3%, 3,901 certified figure families over 13,069 certified
statements; per-movement spread med 72.7%, p10 65.1%, p90 80.9% across all 37 movements.
Full table (n=3..6) and the reading-against-Phase-B guidance are recorded in
`Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` §12. The PDF report was rebuilt from the
new numbers. Next step (the ctp tree's own edit, not done here): mark the C32 plan's §7d
ANSWERED and gate Phase B against the n=4..6 top5-body band.

### ISS-137 — the four-voice structured paraphrase rarely solves under C26 (silence breaks the line) — ✅ CLOSED 2026-08-07 by C27 Phase 2a (the joint figure-and-pitch search)

**Filed and closed the same day.** The measured consequence of building his C26 ruling
(silence breaks the line) on top of the ISS-136 pair gate, over rhythm grids FIXED per
seed: the four-voice structured paraphrase fell to **0/28** seeds (was 4/14 before
ISS-136), three-voice to 2/7; doubling budgets rescued nothing.

**What was measured on the way (both engines under identical instrumentation):**
- C27 Phase 1 (the sung tied preparation, `TwoNotesTied`) recovered NOTHING: solve rates
  unchanged (2v 7/7, 3v 2/7, 4v 0/14) and the per-seed `cadence-plan-abandoned` profile
  unchanged within noise (sum 1572 pre → 1578 post; five of fourteen seeds identical).
  Conclusion: the rest-entry of the planned preparation was NOT the binding refusal — the
  preparation tone is PINNED by the close and refused where dissonant against a standing
  co-voice under either shape (the doctrine's own consonant-preparation demand). The
  cause was the pinned tone against UNCOORDINATED co-voices on FIXED grids. Phase 1 was
  KEPT anyway (the treatises' own form of the figure, no measured cost).
- The earlier single-figure "98 → 138" abandonment claim was superseded by that per-seed
  profile.

**The repair (C27 Phase 2a, built 2026-08-07 — `Design, etc/FAITHFUL_FIFTH_SPECIES_PLAN.md`):**
the figure choice entered the search itself. The union grid became the superset lattice
of every figure's attack points; a florid voice's unprescribed given note takes a FIGURE
DECISION in the backtracking trail, ordered by a deterministic weighted draw over the
style's C25 weights (first candidate distributed exactly as the old chooser drew, so the
style surface stands where the first choice solves); the rebuild ladder's salt varies the
draw; plan pins on free given notes resolve at the figure decision; obligations re-keyed
"due at the first attack after column X".

**Gate numbers (deploy sweep, commissioned CF, PracticeDefault, seam limit 1):**
- Two-voice: **7/7** (parity held).
- Three-voice: **7/7** (was 2/7).
- Four-voice (1+2 + cantus): **14/14** (was 0/14).
- Realized duration mix across the solved four-voice set: 30% wholes / 47% halves /
  22% quarters, against the C25 corpus fit ≈ 30/46/23 — the style surface held.
- The stored-record sweep (66 deployments, all florid Classical-polyphony agents):
  0 dead ends, 0 failures; all florid hashes moved as the plan's limitation 3 states;
  the suite's 1:1 and fixed-species pins all green (the byte-identity pin held).

The deploy test `Deploy_StructuredParaphrase_TheCantusVoiceSoundsAmongTheRequested` was
restored to the original 1+2 texture (seed 7). Phases 2b (machinery re-tuning; the
enumeration memo is disabled for florid voices meanwhile) and 2c (corpus distribution
validation) remain in the plan document; his audition of the 2a surface is pending
(LOOSE_ENDS).

### ISS-136 — struck-against-sustained dissonance between free voices was never judged — ✅ CLOSED 2026-08-07 (fixed the day it was found)

**His report (2026-08-07):** in the most recent generation (seed −656505756909656960, one above /
two below, structured paraphrase), the last notes of measure 49 held a literal minor second in the
bass register — Free voice 2 (below) struck A3 from a rest, by an upward major seventh, one
semitone under Free voice 1 (below)'s sustained B♭3, on the weak minim. "My ear says they are
awful." He was right: no judge ever saw the pair.

**Root cause (three-part hole in `JointVoiceSearchEngine`):**
1. The phases compose in register order (outer voices first, C9-32), so the bass's strike was
   committed before the holding inner voice existed — the strike's pair judging could not see a
   voice not yet composed.
2. A voice is pair-judged only at its OWN attack columns. The inner voice's B♭3 was judged at its
   attack (beat 1, where the bass rested) and never re-judged at beat 3, where the bass's attack
   created the dissonance. The spanned-column check (the measure-52 fix of 2026-08-04) ran only
   the whole-sonority tier — never the pair-level treatment grammar.
3. `SoundingOthers` reported a free voice's last-STARTED note without checking that it still
   sounded — across a rest (the syncope shape's opening half, an imitation entry's removed given
   notes) a lapsed tone was judged and measured as if sounding.

**Fix (same commit):** (a) `SoundingOthers` now skips a note that has ended before the column —
at 1:1 every note reaches the next column, so 1:1 is byte-identical; (b) the
struck-against-sustained pair gate `SpannedPairsAccept`: when a placed note holds through a column
where an already-standing FREE voice attacks, the attack is judged by the treatment grammar's
ENTRY analysis (new `TreatmentAnalysisScope.EntryTreatment` on `AnalyzeCharges`) exactly as it
would have been had the held tone been standing — vs-lowest pairs only (parity with the C9-16
categorical gate), fixed voices excluded, violation-class charges refuse the placement. The m49
shape (leap or rest entry into a struck dissonance against a sustained tone) is refused.

**Measured boundary (the paraphrase deploy sweep, four pre-gate solving seeds 6/7/8/12):** the
FULL reconstructed analysis — entry, exit obligations and chains, or part A alone at co-onset
columns — solved 0 of 4 (the exit charges do not depend on the candidate, so one standing
geometry empties whole decisions and the phrase budgets exhaust); the entry analysis alone solved
2 of 4 (8 and 12). Shipped at the entry scope. **Recorded, unenforced remainder:** a stepwise-
entered strike under a held tone whose EXIT then breaks its license goes unjudged when the striker
was placed first; chain conditions are not reconstructed; and the grammar reads entry motion by
pitch relation ACROSS a rest (a step relation after silence still defers) — each a candidate for
a later ruling, none the shape he reported.

**Tests:** `StruckAgainstSustainedTests` (two tests; verified red against the pre-fix engine,
green after). Full suite 2633/2634 — the one red is ISS-131's pre-existing chant-generator
corpus-fitting failure, no counterpoint code in its call graph.
`Deploy_StructuredParaphrase_TheCantusVoiceSoundsAmongTheRequested` re-seeded 7 → 8 (re-measured).

**Amendment 2026-08-07 (same day, his rulings on the three reported remainders):** (1) the
rest-blind entry reading is TIGHTENED per his ruling — silence breaks the line; recorded as
**ruling C26** in RULINGS.md and built the same turn (contiguity facts on CandidateContext, the
joint engine supplies them from its per-voice grids). Measured consequence: two-voice paraphrase
7/7 seeds, three-voice 2/7, the FOUR-voice 1+2 paraphrase 0/28 — **ISS-137** (open) tracks
restoring that texture; the deploy test moved to the 1+1 texture at a measured solving seed.
(2) The unenforced exit reconstruction stands by his word ("we'll live with it for now").
(3) The audit pass's struck-against-sustained blindness he questioned — answered as a 1:1-era
leftover with no principled justification; awaiting his word on extending the audit
(report-only, so no solve-rate cost).

### ISS-134 — the cardinality-aware stable ceiling `LimitFor(n)` is inert — ✅ CLOSED 2026-08-06: REMOVED (ruling D108.1)
**Closure:** he took the recommendation ("I take your recommendation") after first inclining
toward restating D50.1's per-count application on a construction that could actually differ. The
exhaustive scan showed no such construction exists over consonant triads while D48 stands. Removed
the same day: `SonorityTensionOracle.LimitFor` and its `_limitByCount` cache, the
`SonorityPolicy.LimitForCardinality` parameter and its `LimitFor` method, and the engine's call at
`JointVoiceSearchEngine` (now reads the flat `_sonority.Limit`). Behavior-neutral — `LimitFor`
already returned `StableLimit` at every count — and confirmed by the suite: 2604/2605, the single
red being ISS-131 exactly (pre-existing, generator-side, no counterpoint code in its call graph).
Ruling D108 in RULINGS.md carries the reasoning. The two related questions this issue raised but
did not settle — ceiling-as-refusal versus ceiling-as-price, and how the diminished triad is
admitted — moved to **ISS-135**. Original record follows verbatim; its present-tense descriptions
describe the code as it stood before this closure.

**Status:** 🔴 OPEN — measured and located, awaiting his ruling. Found 2026-08-06 while measuring
the Palestrina corpus's harmonic tension over time (`Design, etc\PALESTRINA_TENSION_HEURISTICS.md`).

**What was measured.** `SonorityTensionOracle.LimitFor(n)` returns exactly **11.500 for n = 3, 4,
5 and 6** — that is, `StableLimit` unchanged at every tone count. Verified two ways: by
constructing the real oracle (D-Dorian mode context, Default analyzer) and asking it directly, and
by re-deriving its construction independently in the external tension analyzer. Both agree.

**Why, structurally.** `LimitFor` starts `worst = StableLimit` and raises it by measuring
close-position consonant triads completed to *n* tones with octave doublings. Under the D49
stacked-over-lowest pair reading, `ClosestSoundingInstances` keeps the closest pair for each
pitch-class pair, so an octave doubling can never create a closer pair than the voicing already
contains — every doubled voicing measures exactly its three-tone value (C3 G3 E4 C5 = 8.200, the
same as C4 E4 G4). So `Math.Max` never lifts `worst` above 11.5, at any cardinality.

**Why it matters.** The mechanism was built 2026-08-04 (its comment records that a flat 11.5
"refused every four-voice consonant close" and that four-voice deployments "thrashed … and
dead-ended at every seed"). Whatever produced that behavior then, the per-count ceiling cannot be
what fixes it now: it is arithmetically incapable of differing from `StableLimit` while the
stacked reading and the present tables stand. Either the four-voice failure has another cause
that is still live, or it was fixed by something else and this code is dead weight.

**DECISIVE MEASUREMENT (2026-08-06, added after his first reading).** He asked which triad
positions measure above 11.5, being inclined toward restating D50.1 on a construction that can
differ. An exhaustive scan settles it: **every set of 3, 4, 5 or 6 distinct pitches within a
three-octave register (MIDI 48–84) whose pitch-class set is a complete major or minor triad —
2,214 voicings across three roots *[correction 2026-10-25: that count cannot come from the rule
as stated, which gives 1,782, 2,046 or 2,310 depending on the roots, and the scan's enumeration
was not recorded; the six-value result stands, confirmed on all 150,330 major- and minor-triad
slices of the corpus; ISS-166 audit, ledger row TN-14]* — measures exactly one of six values**:
major 8.20 / 10.20 /
11.10 and minor 8.60 / 10.60 / 11.50, by inversion. **None exceeds 11.5, at any tone count, in
any spacing, with any doubling.** That is ruling D48 working exactly as ruled ("INVERSION
legitimately changes tension; SPACING must not"). So per-tone-count differentiation over
consonant triads is not merely unimplemented — it is impossible while D48 stands, and option 3
below is struck.

**Options for him (do not act unasked):**
1. **Leave it.** Harmless, and it becomes live again if the pair reading is ever changed back to
   `SoundingRegisters`, where doublings do move the total.
2. **Remove it**, keeping the flat ratified ceiling. Behavior-neutral today (it already returns
   `StableLimit` at every count), so nothing composed changes; checkable by re-running the sweep.
   ~~3. Restate D50.1's per-count application on a construction that can actually differ.~~
   STRUCK by the measurement above — no such construction exists over consonant triads.

Related, from the same measurement and also for a ruling: the corpus spends **19.5% of its
sounding time above 11.5**, in excursions of median half a quarter (92.7% ≤ 1 quarter), so a
categorical refusal at the ceiling cannot write this style; and the diminished triad, which
Palestrina writes routinely in first inversion, measures ≈ 14.8 and is refused. Both are set out
in §4 of the tension-heuristics document.

### ISS-124 — Set the span budget value — ✅ CLOSED 2026-08-02: the span budget is REMOVED (C9-16 amendment)
**Closure:** the user ruled 2026-08-02: "SpanBudget — it's really worthless … It doesn't
make any musical sense, so how about just removing that entirely?" The span-level budget
was removed from the code the same day (the `SonorityTensionOracle.SpanBudget` constant,
the `SonorityPolicy` parameter, the engine's "span-budget" refusal, the replay readout's
denominator); the C9-16 amendment in RULINGS.md records it. The note-level tier and the
per-phrase summed-tension REPORTING (the F1 Inspector line, the replay phrase cost)
remain. The issue's still-open question — folding license charges into the span sum — is
moot with the sum no longer enforced. Original record follows verbatim; its present-tense
descriptions of the budget describe the code as it stood before this closure.

### ISS-124 ORIGINAL RECORD — Set the span budget value (best guess first, then tune from audits)
**Status:** 🟡 Best guess SET 2026-07-27 — `SpanBudget = 450.0` is live in
`SonorityTensionOracle` (the constant sits beside the 8.2 and `CreatePolicy` passes it);
awaiting the user's tuning. The order this answers (2026-07-26 close of session): "Setting
the budget is going to be kind of ad hoc, so let's start by having you make your best guess
and we'll tune it from there."

What the value is (dimension first): the span budget carries the SAME dimension as the
harmonic analyzer's tension (the dimension of the 8.2 stable-sonority limit), but summed
— it is a ceiling on the SUM of the accepted sonorities' tension values across all the
onsets of one phrase. The 8.2 limit judges one instant; this judges a phrase's total
dissonant load, refusing a phrase that passes every instant-level test but sits near the
limit continuously (saturation).

Where it lives: `SonorityPolicy.SpanBudget` (double, `Services/Generators/Counterpoint/
JointVoiceSearch/SonorityPolicy.cs`), currently positive infinity = disabled. When finite,
the note pushing a phrase's running total (`_phraseCosts` in `JointVoiceSearchEngine`,
named `MultiGivenEngine` before the C9-33 rename) past the budget is refused — counted as
"span-budget" in the refusal histogram — and the search backtracks. The Inspector's
"Joint voice search engine" line now prints the per-phrase summed tensions (added
2026-07-27, same order), so audits show the numbers the budget would be compared against.

How the guess was made (2026-07-27): all six stored Asset Testing records (each carries
its embedded agent) were re-deployed headlessly, plus five extra seeds on the 43611
agent — 11 runs, 24 phrases each = 264 per-phrase totals, ranging 29.0 to 470.1 with
per-run maxima 342.5–470.1 (every stored record reproduced its cantus firmus
byte-identically). 450 sits just under the observed maximum, so it binds only on the most
saturated phrases: re-running the same 11 audits WITH the budget, 4 runs had refusals
(histogram key "span-budget", counts 35–1210), the engine recovered by backtracking in
every case — no dead ends — pulling those phrases down to ≤ 447.4; runs already under
budget reproduced byte-identically (same step counts, determinism untouched). Worst-case
search growth was 2 890 → 4 300 oracle calls, far inside the 250k-step bound. 79/79
counterpoint/engine tests green.

Tuning from here (the user's part): the Inspector's "Joint voice search engine" line prints the
per-phrase summed tensions — the numbers the budget is compared against. Lowering the
value refuses more (cleaner phrases, more backtracking, eventually dead ends); raising
it toward 500+ means it never fires on current output. Ruling C9-16 makes the value
style-supplied long-term; this interim constant has the same standing as the 8.2.
His assessment 2026-08-01 (recorded in the C9 open-points paragraph of RULINGS.md): the
budget is probably only a gross-wrongness detector — "we'll leave it up for now."
Still open inside this issue: ruling C9-16 words the accumulated quantity as license
charges PLUS summed sonority tension; today only the tension is summed — folding the
license charges in awaits the user's word.

### ISS-115 — Store-backed RealAsset2 tests fail against the live melody-asset store — ✅ RESOLVED 2026-07-28
**Status:** 🟢 CLOSED 2026-07-28 by his decision: the two tests were REMOVED (they read
his live working store). Diagnosis that produced the decision: the melody named "2" in
the store is well-formed, metric, recipe-bearing, and tiles exactly to its stated total
— nothing wrong with the asset. The two tests pinned the *musical shape* of that
particular melody (12 phrase runs from 6 distinct phrases, with runs 1/10 and 4/7 the
same phrase); the melody named "2" today has 18 runs from 18 distinct phrases and no
repeats — a DIFFERENT melody saved under the same name during ordinary app use. Options
put to him: (a) remove the two store-reading tests, (b) re-pin the numbers, (c) leave
them red. He chose (a), on the stated reason that a test failing because he did his
normal work trains him to ignore red. Verified before removing: the synthetic tests in
both files assert the identical contract on melodies the test files build themselves —
one leaf per contiguous run, reprise as phrase-node reuse, run tiling with rest gaps,
exact partition to TotalChronons (the two StoreGuard tests), contiguous children summing
to the root, gap absorption into the leading edge, and the refusal when runs fall short.
Both files carry a comment recording the removal and forbidding a re-add.

ORIGINAL RECORD: observed 2026-07-19 (night). `PhraseSpanExtractorTests.
Extract_RealAsset2_TilesTo12RunsReachingTotalChronons` and `FormTreeBuilderTests.
Build_RealAsset2_YieldsTwelveContiguousLeavesToTotalChronons` fail; stash-verified on the
untouched tip ee00227, so no session change caused it — the live store's asset "2" no
longer matches the recorded 12-run expectation (the store was written during the
evening's app runs). Suite baseline until resolved: these two + the recorded flaky
CorpusFitting ordering test.

2026-07-28: FOUR MORE tests joined the red baseline — `MultiVoiceCompositionTests`
`StructureTree_GivesEachVoiceItsOwnLateralBranch`,
`Deployment_UsesTheUnitsCounts_AndSystemOverrideWins`,
`Assembly_PlacesEachVoiceOnItsOwnChannel`, and
`MultiVoice_TwoAboveOneBelow_PlacesRegistersCorrectly`. Stash-verified on the untouched
tip 9666b9a from the 12-tone thread, so the row-marker work did not cause them; they
belong to the counterpoint/multi-voice thread and are logged here only so the next
session does not chase them from an unrelated commit. Suite baseline is now 7 red of
2328 in that tree. (Those four were closed the same day as ISS-125, below.)

REMAINING SUITE BASELINE after this closure: ONE failure —
`ChantMelodyGeneratorTests.CorpusFitting_LiveEmittedPhraseSpans_StronglyBiasUnderTwelveSecondsAt64Bpm`,
the order-sensitive one tracked under ISS-029, NOT here.

### ISS-125 — 4 MultiVoiceCompositionTests fixtures dead-end under the C9-28 cantus-side rule — ✅ RESOLVED 2026-07-28
**Status:** 🟢 CLOSED 2026-07-28, the same day it was logged — resolved by the C9-30/31
automatic outer-rebuild ladder rather than by touching the fixtures. Original record:
the suite baseline was 7 failures; three are ISS-115; the other FOUR were
`MultiVoiceCompositionTests` fixtures all dying on the same
`CounterpointDeadEndException` ("Free voice 1 (above) at onset 225, phrase 13,
SeamBacktrackingLimitExhausted") — the engine dead-ended on the tests' fixed seeds,
stash-verified pre-existing on 2026-07-27, a consequence of the C9-28 cantus-side rule
narrowing old seeds' search spaces. Resolution: the engine now recovers such runs
itself — failed linear outer construction triggers interleaved rebuilds of the outer
voices under varied jitter salts (C9-31), truncated candidate lists widen on
exhaustion, and the per-phrase work budget fails hopeless attempts early. All four
fixtures solve; the suite baseline is the ISS-115 trio only (2327 pass / 3 fail).
### ISS-120 — Piano roll (handwritten melody): exit notification for Save / Clear — ✅ RESOLVED 2026-07-25
**Status:** 🟢 CLOSED 2026-07-25, built the same day it was logged. Awaiting his
audition — see the LOOSE_ENDS §2 row.

The user's specification, verbatim (2026-07-25):

> When the piano roll opens for handwriting a melody, a notification should come up
> saying that to exit, either the Save button or the Clear button needs to be hit.
> If the melody hasn't been previously saved, the Clear button deletes the current
> work.

Built (second build the same day — the first build wrongly presented the notice as a
bordered `MessageBoxLite`; the user's correction produced ruling **D22**, notification
vs. message box): entering melody handwriting now shows a **notification** — the new
`Views/Dialogs/NotificationWindow`, a small borderless modeless window (no title bar,
no buttons) centered over the main window: *"To exit melody handwriting, click the
piano roll's Save button or its Clear button. / If the melody has not been previously
saved, the Clear button deletes the current work."*, with a "Don't show this message
again" checkbox. A click anywhere on the screen dismisses it — inside the card
(except on the checkbox) closes directly, anywhere else deactivates and closes. No
keystroke dismisses it. Checking the box records key
`pianoRoll.melodyHandwritingExit` in `InfoDialogSuppression` (the store the
message-box checkbox already used), so Settings ▸ "Restore suppressed notices"
brings it back.

Both entry routes show it — the Asset Creation ▸ Melodies ▸ Handwritten Melody menu
(`MainWindow.OpenHandwrittenMelody_Click`) and the piano roll Mode combo's
Create Asset… ▸ Melody route — via `PianoRollView.ShowMelodyHandwritingExitNotice`,
called right after `BeginAssetCreation(Melody)`.

Verified by an offscreen harness against the built exe: it shows; a synthesized click
on the message closes it; a click on the checkbox does not; closing with the box
checked records the suppression key; a suppressed key shows nothing;
`InfoDialogSuppression.Restore` re-enables it; the PNG render was inspected
(borderless dark card, both sentences, checkbox).


### ISS-118 — A composition loaded in the piano roll ignored the Clear button — ✅ RESOLVED 2026-07-20
**Status:** 🟢 CLOSED 2026-07-20, same day it was opened (his report: an audited
counterpoint result stays on screen when Clear is clicked).

Cause: `PianoRollViewModel.ClearWorkspaceContent()` cleared only the **asset
workspace** — its whole body sat inside `if (_assetWorkspace != null)`, and the
`Composition` property was never touched. Anything loaded as a COMPOSITION (an audited
counterpoint result, a piece opened from file) therefore survived Clear along with its
lanes, its Navigator tree content and its transport channels; with no asset workspace
present the button did nothing at all beyond setting the status text.

Fix: Clear now releases the composition as well — `Composition = null` plus the two
active-asset provenance flags. That one property drives most of the teardown, because
the lane host (`ChannelSetHost.Composition`) and the sketch surface
(`MainWindow.WireSketchToComposition`) both bind to it. Added alongside:
`PianoRollView.UnloadComposition()` (the counterpart of `LoadComposition` — drops the
view's reference and PropertyChanged subscription, resets the playhead, repaints),
driven from `OnViewModelPropertyChanged` when Composition goes null; a
`SyncPianoRollTransport()` call in MainWindow's `WorkspaceCleared` handler; and
`PianoRollViewModel.SetOwningGeneratorWindow`, used by `LoadComposedPiece` so the
window that produced the piece (the Counterpoint Agent Studio) closes with the clear,
the same treatment a melody asset's generator window already received.

Verified: 2 new `ClearWorkspaceTests` + an offscreen harness hosting the real
`PianoRollView` — note lanes 1 → 0, view model and view both release the composition,
status "All views cleared".

Consequence worth knowing: Clear now unloads a composition opened from file too. Nothing
is written or deleted on disk (the button says "No Save, No Delete"), but the piece must
be reopened afterwards.


### ISS-112 — Melody asset saved with phrase runs that do not reach TotalChronons; 23 store-backed tests fail — ✅ RESOLVED 2026-07-19
**Status:** 🟢 CLOSED 2026-07-19 (opened 2026-07-18 during the channel-structure optimization work;
NOT caused by that work — identical failure set verified on pristine HEAD by stash/re-run).

The global melody-asset store (`%LOCALAPPDATA%\Zylafaun\MelodyAssets\GlobalMelodyAssets.json`) was
rewritten at 10:45 PM on 2026-07-18 by the running app and now holds a single asset,
`ResourceNameId "1"` (Metric, GeneratedUtc 2026-07-19T02:45:19Z, TotalChronons 168731187609600).
Its phrase runs end at 168240689971200 — 490497638400 chronons short of TotalChronons — so
`FormTreeBuilder.Build` throws "The CF partition is not exact" for any consumer that uses it as a
cantus firmus. 23 tests (MultiVoiceCompositionTests, TextureNatureAndDroneTests,
CounterpointDeploymentTests) pick their CF as the alphabetically-first Metric asset from the LIVE
store, so they all fail on this machine until the store holds a well-formed first asset.

**DIAGNOSED 2026-07-18.** End-with-drone is NOT the cause — the asset holds no drone tail; the
region past the last note is empty. The numbers (whole note = 1,961,990,553,600 chronons, 4/4,
bar = 1 whole): the chant's last note ends at 85.75 bars, the merged grid holds 87 bars with bar
87 EMPTY, and TotalChronons = 86.0 bars. The defect is the merged-total computation shared
verbatim by the Monophony-studio save (`Views/DiatonicModalMonophonyStudioWindow.xaml.cs`) and
the headless CF pipeline (`Services/ChantStudio/HeadlessChantAssetPipeline.cs`): it counts every
bar at full width except the LAST, which counts content — but the last emission's bar array can
extend a full bar past its sounding content (its trailing bar holds only rests/artifacts, which
the merge strips), so the content-measured rule lands on an EMPTY bar (0) and the partially-
filled bar 86 is counted at full width, violating the CF-partition invariant
(`FormTreeBuilder.Build`: last phrase run must end exactly at TotalChronons).

**PRODUCER FIXED 2026-07-19 (d39e2d0).** All three total rules now go through one authority,
`Services/ChantStudio/MergedBarTotals.cs`: full width for every bar before the last NOTE-bearing
bar, plus that bar's note-content span (overhang included); trailing note-less bars contribute
nothing. The two duplicated merge computations were replaced with calls to it, and
`PianoRollViewModel` save-as-asset (which summed ALL measure durations — always padded) now
applies the same rule across its measures. `MergedBarTotalsTests` (6 tests) covers the ISS-112
shape, flush end, overhang, rest/artifact exclusion, and the empty store.

**ASSET DELETED 2026-07-19** at the user's direction ("Just delete it"): the store file was
removed (the manager treats a missing file as first-run), with a backup copy kept in the session
scratchpad.

**TEST GUARD BUILT 2026-07-19 (closes the issue).** New `Tests/Zylafaun.Tests/StoreCfTestSource.cs`
is the ONE place store-backed tests obtain a live-store CF: every result is gated by
`IsWellFormedMetricCf` (metric + recipe-bearing + `PhraseSpanExtractor` partition ends exactly at
TotalChronons). All six pick sites route through it — the three alphabetical-first helpers
(MultiVoiceCompositionTests, CounterpointDeploymentTests, TextureNatureAndDroneTests) and the
three named-asset-"2" sites (CantusFirmusPieceComposerTests, FormTreeBuilderTests,
PhraseSpanExtractorTests). A malformed store asset is now simply not returned and the tests
self-skip, exactly as on an empty store. Two guard tests in PhraseSpanExtractorTests prove
acceptance of an exact partition and rejection of the overshooting-total shape. Suite 2148/2149;
the sole failure is the long-recorded flaky CorpusFitting statistical test.

### TODO — Do a merge
**Status:** 🟢 DONE 2026-07-09 — `wip/ui-work` merged into `wip/tempo-function-channels`
(main session owns merges). The CompositionDialog lane restructure came over intact. The
ui branch's WIP counterpoint/texture changes were a PARALLEL DRAFT of the drone
early-entry feature (inserted-time solo lead-ins at the start and after each structural
rest, `EntersEarly`/`BeginningLeadIn`/`InteriorLeadIn`); the main line's implementation
of the same request (head start displacing the chant + break rests measured from the
seam with early retake, user-ruled via structured question and auditioned working
2026-07-09) SUPERSEDES it — the draft was not merged but remains in history at 9a9fb24
if its inserted-time interior model is ever wanted. `wip/ui-work` re-split from the
merged tip.

---

### ISS-098 — DECISION: NRules is installed but entirely unused — adopt or remove
**Status:** 🟢 Resolved 2026-07-07 — **REMOVED** (user accepted the recommendation). The PackageReference
is deleted from `Zylafaun.csproj`; re-adding it later costs one line. The DESIGN DIRECTION is the durable
part: when the blackboard's sheaf-realization coordinator is built (Phase-6 negotiation, divergent
divisions, ISS-096 emanation opportunities), design it as a PRODUCTION SYSTEM — rules as first-class
objects (condition predicate + action + priority) over a small in-house DETERMINISTIC agenda loop, every
firing logged to the Inspector — with NRules as the designated replacement engine if fact volume or
truth-maintenance complexity ever outgrows the in-house loop. Rationale in the placement analysis below
(kept for that future build).

**UPDATE 2026-07-09 (design direction revised — symbolic-processing model ratified):** A design
conversation on attributes/symbols settled the realization model and revises the *forward-looking* half of
this issue (the removal still stands). Three changes:

1. **Determinism caution relaxed — it no longer binds this layer.** Composition-level symbolic processing
   is NOT required to be reproducible; determinism is owed ONLY at the asset-commissioning seam (recipe+seed
   → sealed generator → identical asset). So the placement note's "agenda ordering must be pinned or
   seed→output determinism breaks" does NOT apply to the realization coordinator — a nondeterministic agenda
   is acceptable, even intended. That removes one of the two pillars that favored a hand-rolled DETERMINISTIC
   loop over a real RETE engine.
2. **Workload confirmed RETE-shaped.** The ratified symbol model is a single BROADCAST POOL: any process may
   observe any symbol; each process carries its own rule to EAT it (withdraw it so peers/successors never see
   it) or PASS it on; user- and process-issued symbols are one species distinguished only by provenance
   (`SymbolSource`). Eat = fact retraction = truth maintenance; posting is concurrent across lateral trees.
   That is exactly the dynamic-fact-churn-with-retraction RETE exists for — the "outgrows the in-house loop"
   trigger this issue flagged, now confirmed likely rather than hypothetical (incremental re-matching under
   retraction is the one thing a hand loop does NOT give cheaply).
3. **Boundary sharpened: coordination and matching only — NEVER meaning.** Meaning is private to each
   recognizing process ("what it means to me"), not a property of the symbol; there is no central meaning
   registry and none may be built. A RETE/production layer may only MATCH the pool and ACTIVATE eligible
   processes; interpretation lives inside each knowledge source's own recognition manifest. This adds a second
   prohibition to the existing layer-2 boundary (which already excludes the idiom's graded `IIdiomRuleset.Score`):
   not the symbols' meaning either.

Also settled (coordinator diagnostics): every issued symbol is tracked for whether it is ever RECOGNIZED by
≥1 process (not merely eaten); symbols orphaned at end of a realization pass are reported to the Inspector
log. Net: re-adding NRules is MORE attractive and LOWER-risk than the 2026-07-07 note implied — but still not
now (one `Express()` call site, nothing to wire it to until the coordinator is built). The model is equally
expressible as a pure blackboard (processes self-activate off the pool) with RETE as only an efficiency
layer, so the direction is "production/RETE is the clearer eventual target," not "adopt forced." NB: the
dormant hand-written `SymbolicInferenceArbiter` (`Models/Resources/`) centralizes meaning (mode→scale,
cadence→progression baked into one class) — that is at odds with change 3 above and must NOT be taken as the
template.

`NRules` 1.0.3 (a RETE production-rules engine for .NET) is a `PackageReference` in `Zylafaun.csproj`
but is **referenced by ZERO source files** — no `using NRules`, no `ISessionFactory`/`RuleRepository`/
`[Rule]`, nothing. It ships in the build doing nothing. (Verified 2026-07-07: the only grep hit was a
false positive inside the test-method name `...BoundaryPerfectionRules`.)

**Why this matters / the confusion it caused:** it was believed the blackboard's backbone was a RETE
inference engine. It is NOT — `InMemoryBlackboard` (`Models/Abstraction.cs`) is dictionaries + lists +
a goal stack (classic blackboard-pattern coordinator), and the counterpoint rules run through the
hand-written soft-CSP penalty scoring in the idiom rulesets (`IIdiomRuleset.Score`), not through NRules.
The package looks like an intention that was never wired up.

**Decision needed (do not act unasked):**
- **Adopt** — make RETE real somewhere it earns its place, OR
- **Remove** — drop the PackageReference so it stops misleading and stops bloating the build.

**User's intended placement (2026-07-07):** assist the blackboard in the REALIZATION of sheafs — the
birthing of children. That targets a real hole: `Sheaf.Express()` is purely mechanical (caller hands it
pre-decided children; it only validates contiguity), and the sibling-coordination its own header comment
promises does not exist anywhere. The fit: realization eligibility/triggering is condition–action pattern
matching over blackboard facts (unrealized sheafs, posted constraints, satisfied dependencies, inter-tree
obligations), and RETE's incremental re-matching pays off once multiple lateral trees + emanation-node
opportunities (ISS-096) post facts concurrently. Boundary that must hold: NRules would be layer-2
COORDINATION only (when/what may realize); the idiom's graded rules stay in `IIdiomRuleset.Score` — RETE
matches discrete conditions and must not absorb the numeric penalty scoring. Engineering caution: agenda
ordering must be pinned (explicit priorities + stable tiebreak) or seed→output determinism breaks.
**[SUPERSEDED 2026-07-09 — the realization coordinator is no longer required to be deterministic; see UPDATE
above. Determinism is owed only at the asset-commissioning seam.]**
Timing: today there is ONE `Express()` call site with hand-made children — adoption earns its keep when
realization becomes rule-driven (Phase-6 negotiation, divergent divisions, ISS-096). Options: keep the
package with this purpose recorded, or remove and re-add at that moment.

<!-- ═══════════════════════════════════════════════════════════════════════════
     TEMPORARY SESSION HANDOFF — delete this block once you've picked up the thread.
     Written 2026-06-27.
═══════════════════════════════════════════════════════════════════════════ -->

### Retained last composition (built 2026-07-11)
**Status:** 🟢 Built + verified 2026-07-11 (user ruling: "keep the results immediately after
they're generated, but discard them the next time another composition or asset is created").
One slot, not a library: a successful Compose writes the whole piece (all voices, absolute
chronons, plus agent/seed/CF/judge provenance) to
`%LOCALAPPDATA%\Zylafaun\LastComposition.json` (`LastCompositionStore`,
Services/Composing); the next Compose replaces it; `MelodyAssetManager.Register` (any new
melody asset — e.g. chant-studio generation) deletes it. Store load at startup does NOT
discard. Inspector lines on retain/discard ("CounterpointAgents"). 5 store tests
(`LastCompositionStoreTests`) + an offscreen-window probe drove the REAL `Compose_Click`
headlessly and confirmed the file appears with the exact piece (seed 12345, 259 CF notes).
Any session can read the retained piece directly — no regeneration needed.

### Seed box takes any text (built 2026-07-11)
**Status:** 🟢 Built + verified 2026-07-11 (user request: translate arbitrary keyboard text in
the seed box into a number for the RNG). `SeedText.Resolve` (Services/SeedText.cs): a literal
whole number passes through EXACTLY (every numeric seed keeps its output — reproducibility
pin); any other text hashes via FNV-1a 64 over normalized text (trimmed, internal whitespace
runs collapsed, case folded — "Kyrie  Eleison" = "kyrie eleison"); blank = compose skipped.
The algorithm/constants/normalization are FROZEN — changing them re-seeds every phrase;
`SeedTextTests` (17) pins golden values ("kyrie eleison" → −6505097707871028158). Wired into
the studio's Compose only; the Inspector logs each translation ("Seed text '…' → N"). Offscreen
probe typed the phrase into the real SeedBox → full piece composed under the pinned hash.
The chant studio's seed field is NOT wired (offer, don't build unasked).

### ISS-089 — WHO BOUNDS n? Free-voice count authority — ✅ DECIDED (user, 2026-07-03) + BUILT
**Status:** ✅ Decided and built (uncommitted). **The decision (user, verbatim intent): the count
authority is "either the user or the composition system" — NOT the generator's contract — and the
actual absolute limit is FOUR.** That is Option B (blackboard assembly): the generator stays sealed
and two-voice; the blackboard commissions one run per free voice and assembles the texture.

Implemented (implementation-plan Phase 4, same day):
- `FreeVoiceLimits` (`TotalFreeMax = 4`, `AbsoluteMax = 4` per side, defaults 1 above / 0 below);
  counts live on `TextureUnitEntry` (user authority, set in the parameter dialog's pickers) and a
  deployment `countsOverride` (composition-system authority — override wins).
  *Total resolved (user, 2026-07-03): "four" is FOUR FREE VOICES TOTAL — five voices including the
  cantus firmus — split any way across the sides (above + below ≤ 4; a single side may hold all
  four). `FreeVoiceLimits.Clamp` enforces the joint cap (trimming the below-count first); the two
  parameter-dialog pickers share a budget of four so an invalid combination can't be selected.*
- `Services/Composing/MultiVoiceComposer.cs` — Option B assembly: one two-voice run per free voice
  against the same CF (independent runs, stacked registers: octave-out per stack; below voices
  mirror the default window under the final), per-voice seeds derived from the base seed (voice 1
  above = the base seed exactly → the two-voice case reproduces the Phase-3 pipeline byte-for-byte,
  test-pinned). Voices ARE independent — each-prior-voice-as-given needs a multi-given engine and is
  deliberately deferred; the judging pass makes the difference visible instead of silent.
- `Services/Composing/InterVoiceJudge.cs` — the board-side judging pass: every free-voice pair
  assessed through the SAME `CounterpointTechnician` (rules stay in the idiom; the board is only the
  venue). Reported (not enforced): parallel 5ths/8ves between any pair; the spacing limit between
  register-adjacent pairs. Vertical consonance between upper voices deliberately NOT judged (a 4th
  between upper voices is legal over a supporting bass — needs the lowest-voice-aware judge,
  ISS-090). Rejection/re-roll = later negotiation machinery.
- `spacing-limit` wired into `ModalRuleset` (adjacent voices within a tenth, progressive penalty,
  weight-scaled) — the first `[>2]`-group rule live; doubling rules still need full-chord context.
- `TwoSidedTreeBuilder` N-voice overload: each composed voice its own lateral branch (+1, +2, +3…);
  `PieceAssembler` multi overload: CF + one surface channel per voice.
- 10 green `MultiVoiceCompositionTests` (clamps/defaults, single-voice parity, register placement,
  determinism + voices-differ, zero-counts fallback, N-branch tree, N-channel assembly, unit-counts
  vs system-override, engineered parallel-octave detection, adjacent-only spacing).

### ISS-084 — First machine-made composition (two-voice cantus-firmus piece) — ✅ BUILT
**Status:** 🟢 Done — created & completed 2026-07-01. All 6 plan steps built and green.
**Priority:** — (milestone). **Plan:** `Design, etc/FIRST_COMPOSITION_PLAN.md` (full design + decisions).

The first actual machine-made composition exists and plays. The tasteless caller (`IdiotCaller` +
`CounterpointTechnician`) builds an accompanying voice against a user-supplied cantus-firmus asset, and
that voice is seated in a real **sheaf form-tree** whose leaf spans come from the CF's own chant phrase
structure (idiom→form→surface, forward-only). Built under `Services/Composing/`:
- **`PhraseSpanExtractor`** (step 2) — reads contiguous phrase-run leaves from a generator-backed CF via
  **note-level provenance** (`ZyNote.ProgenitorLink.SourceWordId` → recipe `ChantTimelineNodeSnapshot.NodeId`,
  both normalized by `Guid.Parse`). Recipe node *durations* are a layout sketch, not a partition (ISS-083),
  so we read note positions instead. Real asset `'2'`: 12 runs from 6 distinct phrases (reprise), tiling to
  `TotalChronons` exactly.
- **`FormTreeBuilder`** (step 3) — the **first real `Sheaf.Express()` run** in the codebase. Resolves the
  inter-phrase rest gaps by **leading-edge absorption** (each phrase absorbs its preceding breath) so the
  12 children abut and sum to the root length; keeps leaves 1:1 with phrase runs.
- **`CantusFirmusPieceComposer`** (steps 4–5) — partitions the CF to leaves and fills each with the caller,
  seed per leaf (`baseSeed*31+i`), 1:1, deterministic. Asset `'2'`: 166 free notes, 11 technique strains
  (mostly consonant — faithful greedy baseline).
- **`PieceAssembler`** (step 6) — two-surface-channel `Composition` + flat chronon `ZyNote` list
  (CF=ch0, free=ch1). **Playback catch:** chronon-timed voices must play via the WORKSPACE path
  (`PlayWorkspaceNotesAsync` → `FromZyNoteChronon`), NOT the composition path (`FromZyNote` treats the
  duration as PPQ ticks — wrong for the chronon base).
- **Trigger:** Inspector button **3** (`BtnTestRoutine3_Click`) — loads asset `'2'`, composes, assembles,
  logs to the Inspector log, and plays.

Tests: `PhraseSpanExtractorTests`, `FormTreeBuilderTests`, `CantusFirmusPieceComposerTests` — 16 new,
green (incl. real-asset integration; synthetic tests carry the contract when the local store is absent).
Full suite 1795 pass / 2 pre-existing fails (`CorpusFitting_LiveEmittedPhraseSpans…`,
`SeedTreeAndLockTests.GenerateMelodies_LockedSuiteRoot…` — both fail on HEAD, corpus-thin env, NOT from
this work). Follow-ups (none blocking) in the plan §8: caller lookahead/taste, per-voice timbre, splicing
onto the composition measure grid, a-metric CF support, ISS-083.

Note vs. the earlier ISS-082 sketch: the CF here is **user-supplied** (asset `'2'`), so the live
`ICantusFirmusCommissioner` was NOT needed for this path (it stays deferred, cf. ISS-082).

### ISS-081 — Untracked "Design, etc/" design notes need a home — ✅ RESOLVED
**Status:** 🟢 Resolved 2026-06-30 — committed as-is under `Design, etc/`.
**Priority:** Low (housekeeping; no code impact).

Both design notes (`AESTHETIC_REGIONS_MODEL.md`, `COMPOSITION_REGIONS.md`) are now tracked in git,
committed as-is. Note that `AESTHETIC_REGIONS_MODEL.md` declares it *supersedes* `COMPOSITION_REGIONS.md`
(the latter marked stale within its own text); both are kept — pruning the stale one is a separate
future call, not part of this resolution.

### ISS-078 — Repercussion as articulation (strophicus) — Stream A + Stream B SHIPPED
**Status:** 🟢 Done — Stream A (representation + realization + default cadential strophicus) + Stream B (recitation-dial unification, via the safe collapse) both DONE 2026-06-28. Deep walk/grammar/scorer cleanup deferred (see Stream B note).
**Priority:** Medium (enhancement; user-requested after the ISS-077 #3 cadence work).

**Concept.** A repercussion (bistropha/tristropha/strophicus) is ONE structural pitch sounded 2–3× in succession. Modeled as a per-note **articulation count** on a single degree, NOT as repeated degrees — so the melodic SKELETON stays clean (`A-G-F-E-D`, "the A has count 3") through the grammar / shape-memory / conformance, and the repeated soundings materialize only at realization. Time model = **MULTIPLY** (each sounding ≈ a note-value, so a count-N note takes ~N× the time; words lengthen — musicality over length). Default = a tasteful tenor strophicus on the Direct Cadence, governed by a dial.

**Stream A SHIPPED (2026-06-28).** Plan: `~/.claude/plans/lexical-coalescing-giraffe.md`.
- **Representation:** `ChantSchematic.RepercussionCounts` (parallel int array, empty ⇒ all-1 ⇒ byte-identical; `IsValid` enforces length + ≥1) + DTO/mapper round-trip; `SyllableCell.RepercussionCounts` (cells can author strophae) threaded `CellResolver → CellPlacement.FinalRelativeRepercussions → ChantWordProjectionEngine`.
- **Realization:** shared pure `Structure/RepercussionExpansion.cs` (index maps + flag/accent expansion) used by BOTH `SchematicProcessor.Process` (expands BEFORE the allocator so each sounding is a real note-value, `EnforceApexAgogic` shapes the run long–short, each sounding floored/snapped to the eighth grid) AND `ChantWordProjectionEngine.EstimateChronons` (counts soundings so the budget grows — estimate == allocation footprint). `ProgenitorLink` keeps the structural `EntryIndex` + a new `AttackSubIndex`.
- **Dynamics:** tail soundings carry graded-down `AccentWeight` (`TailAccentDamping`, default 0.8); `ChantNoteAccentDataBuilder` mirrors the expansion so per-`SchematicId` velocity spans stay aligned.
- **Default strophicus + governance:** one choke point `ChantWordProjectionEngine.BuildRepercussionCounts` puts `CadentialTenorCount` (default 2) on the Direct Cadence's opening tenor (`A-A-G-F-E-D`), clamped to `MaxRun` (3). New `Structure/RepercussionArticulationParameters` (Enabled/CadentialTenorCount/MaxRun/TailAccentDamping) + `ChantGenerationOptions.RepercussionArticulation` + recipe persistence (capture/restore). Mediatio cells left count-1 by DEFAULT (plumbing supports authored cell strophae; deliberately conservative for taste — revisit by ear).
- **Tests:** `RepercussionArticulationTests` (10) — pure expansion, IsValid, SchematicProcessor 7-sounding expansion + MULTIPLY + accent lift + byte-identical empty, and a DETERMINISTIC `Project`-level cadence guard (clean `[4,3,2,1,0]` skeleton + strophicus count, MaxRun clamp, disabled = no counts). Full suite 1764 pass, same 2 pre-existing env failures (`CorpusFitting_LiveEmittedPhraseSpans…`, `GenerateMelodies_LockedSuiteRoot…`).
- **Test-infra note:** the two `DuctusCellWiringTests` cadence tests were environmentally fragile (the FULL Ductus pipeline elaborates the close with a sub-final lower-neighbour `…E-C-D`, gated by disk-loaded `DuctusElaborationSettings` + intra-suite ordering — `Terminal_Cell_Word_Has_Approach_Prepended` was already a pre-existing flake). Relaxed the over-specified exact-shape assertions there; the exact contract is now pinned deterministically at the engine layer. Adding any test file reshuffles xUnit ordering and can flip them — they are NOT Stream A logic regressions (the engine's `directCadenceShaped` path is deterministically `[4,3,2,1,0]`).

**Stream B SHIPPED (2026-06-28) — recitation-dial unification, via the SAFE collapse, NOT the deep walk-rewrite.** Implementation discovery changed the approach: the approved plan's "rewrite the walk at skeleton length L = T−B" would generate DIFFERENT recitation melodies (a different walk = a regression of recitation the user didn't ask for), and recitation runs (up to 6) vs the cadential strophicus cap (MaxRun 3) + geometric damping conflict (a 6-note run would drop notes / fade out). So instead: the stochastic recitation's forced reciting-tone repeats are COLLAPSED after the walk into a clean unison-free skeleton + counts (`RepercussionExpansion.Collapse`), which realization re-expands to the SAME soundings — identical pitches, flags, durations and budget; only the strophic accent lift is added (floored so long runs stay audible, new `TailAccentFloor`). Net: recitation is unified onto the articulation model at the representation+realization layer (clean skeleton in the schematic / shape-memory / conformance) with ZERO change to the tuned walk, grammar, scorer or golden vectors. Scope: `DefaultMelodicSegmentBehavior.Generate`, gated `isRecitation && Hint == Stochastic` so the **centonization path is untouched** (authentic cento repeats stay literal — B5). Counts thread `MelodicSegmentResult` + `FormulaMotive` (memory replay) → schematic → `EstimateChronons`. Tests: `Collapse_*` round-trip + accent-floor guards; two dispatcher/memory byte-identity tests scoped with `Dial = 0` (the collapse is a legitimate divergence, covered separately). Full suite 1757 pass, same 2 pre-existing env failures. The DEEP walk/grammar/scorer cleanup (unconditional Unison rule, scorer S1, golden-vector regen) was deliberately deferred — it changes recitation output and carries the corpus-unison surprisal landmine for marginal internal-hygiene gain; revisit only if the walk's internal unison special-case becomes a real problem.

### ISS-077 — Joins/splices bypass the hard grammar (cell-approach + word seams + cadence quality ALL FIXED)
**Status:** 🟢 Done — fix #1 (cell-approach splice) + #2 (word seams) + #3 (cadence quality) all DONE 2026-06-27.
**Priority:** High (shipped audible tritones)

**How it surfaced.** User audited saved assets and flagged: 1-4 m46 "a fucking tritone", 1-4 m39-40 + recurring angularity, 1-4 last phrase weak closure, 1-2 m20-21 angular. I reproduced the exact assets from the store (`%LOCALAPPDATA%\Zylafaun\MelodyAssets\GlobalMelodyAssets.json`, names `1`,`1-2`…`1-5`) and **regenerated 1-4 from its recipe+seed with current code** — the tritone REPRODUCED, so it was a LIVE bypass, not a stale binary. (Build then hit MSB3027 — the user's running app was the stale binary holding the DLL; killed PID, rebuilt.)

**Root cause (one class).** **Joins bypass the grammar.** The note-by-note gate guards *inside* a word and inside a walk, but where pieces are *stitched together* the result was unchecked:
- **Cell-approach splice** (`ChantWordProjectionEngine.Project`): an approach figure is spliced before an authored cadence cell. All three 1-4 violations were `cento=cell:PhraseFinal/ModeFinal`. The approach landed on B♭ (deg 5) before a cell opening on E (deg 1) → **B♭→E tritone at the splice**; and a leaping approach `[6,7,6,2]` carried a non-structural fifth INSIDE it. The engine had a seam check + repair, but when neither resolved it **"fell through unchanged" and shipped the dirty splice**, only logging it.

**Fix #1 SHIPPED (cell-approach).** The splice now validates the WHOLE assembled word against the single-authority hard gate (`StochasticWordGenerator.ScoreLikelihood` + `IsNeverAcceptable`, density-off — the same `CellWordViolatesHardGrammar` mirror of `ViolatesHardCentoGrammar`). On a dirty result it re-resolves the seam, then **REGENERATES the approach** (bounded, 8 tries — the approach is stochastic), and as a guaranteed-clean last resort emits the **cell alone** (`ProjectFromCell`). Byte-identical when the first approach is already clean. Verified: regenerated 1-4 + 1-2 now carry **0 never-acceptable failures**; the tritone slot became a clean `E-D`, and the rich cadences (`A-F-G-F-D-C-D-F-E-D` etc.) are proper stepwise descents to the final — which also improves the closure complaint. Full suite unchanged failure set (1749 pass; same 3 pre-existing env failures). Test fixture `ChantPhraseOrchestratorCellWiringTests` synthetic cell changed `[4,5,4]`→`[4,3,4]` (the B♭ middle framed an E↔B♭ tritone the gate now correctly rejects — the old test only passed because the buggy code shipped that framed tritone).

**Fix #2 SHIPPED (word seams).** `ClampOpeningLeapAfterFinalisLanding` gained a third regime — a **general seam-width cap** (tail above the finalis, no leap debt): an opening more than a FIFTH from the previous tail is pulled to within a fifth, preserving direction (1-2 m20's recitation-A → mediation-C sixth becomes the idiomatic A→D fifth). Plus **seam-tritone avoidance** (when a `ModalContract` is passed): a tail→opening tritone surviving the width caps is broken by nudging the opening one step toward the tail. The production caller now passes the contract. Also applied in `ChantWordProjectionEngine.ProjectFromCell` so the cell-only fallback (fix #1) heals its seam too — that closed the `Hard LEAP-MAX-01 7→1` in 1-4 (Tenor tail D5 → bare cadence cell E). Verified: regenerated 1-2 AND 1-4 now have **0 wide/tritone within-unit word seams**. Guards: `Clamp_TailAboveFinalis_WideDescendingLeap_ClampedToFifth`, `Clamp_TailAboveFinalis_FifthOrLess_Untouched`, `Clamp_SeamTritone_NudgedTowardTailToBreakIt`. Note: the seam-heal couples a later word's opening to its predecessor (correct), so `GenerateMelodies_LockedWord_DoesNotFreezeSibling` was retargeted to reseed the phrase-OPENING sibling (no predecessor) to isolate the lock-spine property from seam-healing. Full suite: 1753 pass, same 3 pre-existing env failures.
**Fix #3 SHIPPED (cadence quality — a genuinely strong mode-1 close).** The final-resolution cell to the mode final IS the Direct Cadence ("Simple cadence directly from tenor to finalis", `PhraseTypeRegistry`). Diagnosis: the authored cell was already clean (mode 1 `[2,1,0]` = F-E-D); the WEAK part was the **generic stochastic approach** spliced in front. Asset "8"'s `B♭ A F E D` = `[5,4,2,1,0]` is approach `[5,4]` (B♭-A, opening above the tenor) + cell `[2,1,0]` — the seam A→F is a third LEAP, so the descent was neither tenor-anchored nor conjunct (both passed the hard gate, so #1's whole-word validation let it through). **Fix:** for the `PhraseFinal/ModeFinal` slot ONLY, the approach is no longer a free gesture — it is the canonical **conjunct descent from the tenor down to the cell opening** (`BuildDirectCadenceDescent`: degrees `[tenor, tenor-1, …, cellOpening+1]`), so the spliced word is one unbroken stepwise descent from the tenor onto the finalis — mode 1: A-G-F-E-D; mode 3: C-B-A-G-F-E. Deterministic (a cadence is formulaic; the approach draws no rng — the cell's variant draw already ran in the planner), still gated through the single-authority evaluator (`CellWordViolatesHardGrammar`) so the contract is enforced not assumed, and the combined opening is healed against the previous word's tail via `ClampOpeningLeapAfterFinalisLanding` (ISS-077 #2 seam discipline). The stochastic approach path is untouched for every other cell slot (byte-identical). Guard: `DuctusCellWiringTests.Terminal_DirectCadence_Is_Conjunct_Descent_From_Tenor_To_Finalis` (asserts the terminal is exactly `[4,3,2,1,0]`). **Bonus:** this also fixed the previously-failing `Terminal_Cell_Word_Has_Approach_Prepended_To_Cell_Pitches` (the approach is now deterministic, never a cell-only fallback). Full suite: 1755 pass, 2 pre-existing env failures (`CorpusFitting_LiveEmittedPhraseSpans…`, `GenerateMelodies_LockedSuiteRoot_PreservesEverything_AcrossReseed`).


## Session handoffs (historical)
## ⏭️ NEXT SESSION (updated 2026-07-10, close-down) — Counterpoint Agent Studio thread

**Close-down 2026-07-10:** everything committed and pushed on `wip/tempo-function-channels`;
build green; full suite 2076/2077 (the one failure = the documented pre-existing SeedTreeAndLock
NRE; the order-sensitive CorpusFitting one passed this run). The `wip/ui-work` worktree was at
rest, clean and synced (4 new Rhythm Studio commits, files fully disjoint — no collision).
**LATER THE SAME NIGHT (post-close-down session): ISS-105 RESOLVED + user-confirmed**
(ruling = two tied notes; fix committed a48fedb — see the issue entry), **and the
end-with-drone checkbox was built + pushed (6ee6d44):** on the C.F.-with-intermittent-drone
dialog, checked = a pattern that would end the piece without a drone instead extends the
last drone segment to the end of the cantus firmus, uninterrupted
(`TextureUnitEntry.DroneEndWithDrone` → `DronePlan.EndWithDrone` →
`IntermittentDronePlanner` post-alternation extension). CONFIRMED WORKING by the user the
same night (his first try seemed to fail only because the box was unchecked). The 2026-07-09 start point below (intermittent-drone semantics) is
now substantially DONE: dialog parameterization + timing realization built and verified 2026-07-10
(see the PROGRESS note and ISS-102 rounds 3–4); PITCH semantics (re-pitch to mode at occurrence)
still await his full definition. The user runs this thread STRICTLY on the Counterpoint Agent
Studio in the MAIN folder — reject drift into other topics.

**START POINT — the user's declared next step (stated 2026-07-09 evening, then he had to
quit before elaborating):** *"C.F. with intermittent drone — our next step is to parameterize
the semantics of this texture."* He will supply the semantics; do NOT invent them
(standing rule). **PROGRESS 2026-07-10: he supplied the dialog spec + rulings, and BOTH the
parameterization UI AND the TIMING REALIZATION are BUILT (uncommitted)** — Segment Termination +
Solo Length + Re-intro controls on the intermittent dialog; "DroneIntro:" label on both C.F. drone
dialogs; `IntermittentDronePlanner` performs segments/solos/intro/re-intro with re-intro time
INSERTED (piece lengthens — his ruling). Details in ISS-102. PITCH is still the held modal final —
the re-pitch-to-mode-at-occurrence rule awaits his full definition. What is already pinned,
scattered in the florid handoff below and ISS-102/103:
- Intermittent-drone semantics are PROVISIONAL: the current one-note-per-phrase realization was
  never specified — do not build on it.
- First real semantic (user, 2026-07-09): each occurrence re-pitches to the C.F.'s mode at its
  point of occurrence; the realizer still holds one constant pitch (placeholder).
- All drone-bearing textures map to Early organum only (`StyleTextureApplicability`).
- The texture-detail dialog for this texture is part of ISS-102 (unfinished dialogs).

**Also new today:** the studio retains its last settings across app restarts
(ISS-102 sub-question resolved — snapshot store, details in ISS-102).

---

## Older handoff (2026-07-08, afternoon) — FLORID ORGANUM IS BUILT; audition it first

Everything committed and pushed on `wip/tempo-function-channels` (both worktrees identical at
the same tip after the morning consolidation). Build clean; full suite green except the 2
documented pre-existing failures (SeedTreeAndLock NRE + the order-sensitive CorpusFitting one).

**What was built while the user was away (authorized "proceed as far as you can"):**
the florid-rhythm program, Stage 1 — design + code + tests, per
`Design, etc/FLORID_ORGANUM_CALLER_DESIGN.md` (READ THAT FIRST — it pins the ratified
conception: evaluator = pure meter, ALL line intelligence in the caller).
- **`FloridOrganumCaller`** (Services/Generators/Counterpoint/): two-pass per phrase —
  skeleton (structural tones ic {0,5,7}, arch contour to a seeded climax, final restricted to
  {0,7}) then elaboration (authored figures: stepwise run / chained thirds / neighbor circling /
  cadential turn / held-tone fallback; density profile by phrase position; every note metered
  with honest strong/weak flags + an exit probe; per-note tolerance acceptance). Deterministic.
- **`MedievalTreatmentGrammarDissonanceJudge`** ("treatment-grammar-medieval"): the treatment
  grammar over the MEDIEVAL sonority table — the FOURTH is a perfect consonance (user ruling).
  Registered, pickable in the drawer (rows stay live — gating is now by type).
- **Wiring:** `MultiVoiceComposer.Compose(..., species)`; deployment resolves species from the
  agent's persisted style — **Aquitanian polyphony / Notre Dame polyphony → Florid** with the
  medieval judge (`FloridStylePolicy`); all other styles unchanged 1:1. Deploy message names
  the realization ("florid organum (medieval sonority)").
- **Tests:** FloridOrganumCallerTests (7) + MedievalSonorityTests (5) + an end-to-end
  deployment pin (Aquitanian agent → more free notes than tenor) — all green.

**AUDITION FIRST** (texture BEFORE idiom/style — the bar is gated on a placed texture): place a
texture, then choose the idiom + style *Aquitanian polyphony* (wheel ~1100), Compose. Draft
values awaiting the user's correction: the density profile (2/peak 4/cadential 2), tolerance
0.5/note, figure vocabulary (`FloridProfile`, design doc §4–5), and the DRONE pitch (final − 12).

**DRONE FIX (user's audition report, 2026-07-08 — "the texture produced must match the texture
given"):** cf-drone had realized as first species ABOVE the chant. Two defects, both fixed:
(1) the texture key never reached realization (voice counts only), and a bare unit fell back to
the generic 1-above/0-below — `TextureNatures` (engine-side nature table, pinned to the Views
catalog by test) now supplies each texture's natural counts through `EffectiveCounts`;
(2) no drone realizer existed — `MultiVoiceComposer` now realizes a drone texture's drone as a
PEDAL (placed not composed, zero violations — the ISS-103 pedal exemption): continuous for
cf-drone/organum-drones; extent honors the unit's entire/first-phrase/percent (percent releases
at the nearest phrase end = cadence). Florid never touches a drone. Drone octave is user-set
(0 = at the final … 4 = deep organ pedal; default 1) in the texture detail dialog, persisted
per unit. NOTE: the remaining textures (organum A/B parallel motion, etc.) still realize
generically — texture-faithful realization for them is future work. **Interleaved-drone texture
semantics (user confirmation, 2026-07-09): "Organum A/B with interleaved drone" means
SIMULTANEOUS LAYERING — the note-against-note organum pair sounds continuously while an
independent drone enters and leaves BENEATH it (three sounding parts) — NOT a temporal
alternation between organum passages and drone passages.** Historically undocumented as three
parts; user classes it speculative-or-playground. Build the realization to this reading.

**⚠ INTERMITTENT DRONE SEMANTICS ARE PROVISIONAL (user correction, 2026-07-08):** the
one-note-per-phrase realization of `cf-intermittent-drone` was NOT specified by the user — it
awaits his definition; do not build on it or extend it unasked. **First real semantic (user,
2026-07-09): the individual occurrences of an intermittent drone match the mode of the cantus
firmus at the point of occurrence** — i.e., each retaken drone tone re-pitches to the C.F.'s
current mode/final, unlike the continuous drone's single held tone (which tacitly assumes one
mode throughout). The current realizer still holds ONE constant pitch across occurrences — a
placeholder; the re-pitching awaits the full definition. Style-mapping consequence recorded the
same day: ALL drone-bearing textures (continuous, intermittent, interleaved organum A/B) map to
**Early organum only** — the enchiriadis oblique practice (added voice holds beneath the moving
chant); Aquitanian/Notre Dame sustained-tenor practice inverts those roles (the held voice IS
the chant), so no under-drone texture is theirs (`StyleTextureApplicability`). Separately (his ruling): a drone
that **rests during the C.F.'s LONGEST structural rests** is a KIND OF CONTINUOUS drone, not an
intermittency — built 2026-07-08 as a checkbox on the C.F.-with-drone dialog
(`DroneRestsAtStructuralBreaks`): the drone holds through ordinary breaths, releases during the
maximal-length gaps between phrase runs (the deepest structural level present — rest lengths are
level-assigned), and retakes with the music after each.

**Known v1 limits (deliberate, in the doc §6):** rhythmic modes (measured Notre Dame discant)
deferred; inter-voice judging of florid pairs is onset-aligned only; even subdivision
approximates unmeasured melisma; greedy per-figure walk (no whole-phrase lookahead).

**Deferred threads that rejoin later:** per-style defaults now cover BOTH slider weights AND
`FloridProfile` (design doc §5); ISS-102 (texture dialogs, incl. drone modal-degree gap);
ISS-103 (mode↔texture restrictions — user researching, unrestricted until then; also holds the
mode-list/positional-pairing + drone termination model).

---

## Older handoff (2026-07-08, end of night) — Counterpoint Agent Studio, style-refinement drawer

Everything is committed and pushed on `wip/tempo-function-channels`; working tree clean at
handoff; build green, counterpoint suites 42/42.

**Where we are.** The Configure Style Refinement drawer now exists and has its first section:
- **The layering ruling (user, 2026-07-07), the frame for everything ahead:** the idiom is the
  VOCABULARY (which rules/operators exist); a **style is a concrete valuation over that
  vocabulary** — the refinement drawer is where that valuation is edited; the agent = idiom +
  style + texture timeline. Each style should eventually ship a **seeded baseline profile**
  (Fux/Jeppesen presets — the treatises-as-corpus pin) with the agent as an override layer;
  presets are NOT built yet, and they are also the agreed fix for the slider-scale problem
  (engine default weight 1 on a 0–100 rail reads as "off").
- **Built:** "Configure Style: \<style\> Refinement" DropdownBar under the Idiom/Style bar
  (exposed while that bar is open; title tracks the Style combo). Section 1 = **dissonance
  treatment**: judgment-method picker (species table / treatment grammar) + the 14
  treatment-catalogue sliders (`StyleRefinementPanel`; licenses = cost-of-use, others =
  enforcement hardness; unwired rows grayed; ALL rows grayed under the species table with a
  hint line; musical tooltips on every label). Wiring: loading an agent fills the drawer;
  Save merges the drawer's section over the agent's weight bag; Compose applies the drawer on
  a transient agent always, on a saved agent only when touched since load.
- Also: Shift+wheel = 3× scrub on the style year wheel; **ZySlider app-wide fix** (one press
  anywhere on the rail now jumps AND live-drags — was press-twice).
- **The parallel session (same folder tonight)** built the ChevronComboBox house style +
  rollout, `DropdownBar.IsActionable` (inert gray chevron until preconditions met), help
  buttons on the studio bars, and idiom/style-combos-open-blank gating (commit 4505e70).

**Morning menu — the drawer's next sections** (user chose start-with-one, reorganize when it
makes sense; recommended order):
1. **Sonority / consonance-set valuation** — incl. the ISS-093 Palestrina/Byrd/Lassus triangle,
   which belongs IN this drawer as this section's control.
2. Cadence vocabulary + cadence rate. 3. Melodic preference operators. 4. Ficta policy
   (ISS-100 queue item 3). Capability-gated, reserve space only: motion density (needs florid
   rhythm), imitation (machinery exists nowhere). Recommended regardless: the style
   preset/provenance strip + a strictness master dial (opportunity ↔ obligation).

**Also still open on the studio:** wire the reticle/Style-combo selection into the agent
definition (ISS-100 pitch-idiom vs rule-idiom relation); composer-period determination for the
wheel (user will explain how a composer's period is fixed; `StyleSpanKind.Composer` is ready).

---

## Older handoff (2026-07-04) — resume at **ISS-093** (Palestrina/Byrd/Lassus style triangle)

The user is opening the new session with surface-level research on the three composers in
hand. Read **ISS-093** below first — it holds the agreed design conclusions and the ordered
next steps (ingest research → author corner parameter sets → design blend semantics).
Everything is committed and pushed; the working tree was clean at handoff.

---

## Older handoff (2026-07-03) — ISS-087, larger temporal structures in the free-voice tree

**Session ended 2026-07-02 (user had to quit); all work committed & pushed on `wip/tempo-function-channels`.**

**Context to reload first:**
1. Read `Design, etc/large_scale_phenomena_palestrina_byrd_lassus.md` — the musicological briefing
   (Palestrina/Byrd/Lassus large-scale phenomena above the motif) that drives this program.
2. Read **ISS-087** below — it records slice 1 (BUILT: composed side now has its Phrase level) and the
   queued next steps. Do NOT start a queued step unasked; ask the user which one.
3. **Tree orientation (user re-confirmed 2026-07-02, I had inverted it twice):** root at the BOTTOM
   (most abstract), leaves/surface at the TOP (most concrete), growth UPWARD. "Above" = surface-ward.

**Where the thread stands:** Inspector button 3 composes the two-voice CF piece; its structural tree is
two-sided (CF side: Unit→Phrase→Word; composed side: NOW Phrase 1..N → note leaves, one phrase per
commissioned span — generation provenance, never surface analysis). All 7 `CantusFirmusPieceComposerTests`
green. The natural next conversation: phrase-level generative contracts (drive-to-the-cadence first),
then divergent divisions (Palestrina seamless join), then levels above the phrase.

**Also open in the same area:** ISS-085 viewer bug 3 (left-click should select, not open the node menu);
bug 2 (far-plane leaf culling) has an uncommitted→now-committed clamp fix in `DeepStructureControl.xaml.cs`
— verify it visually with the user. ISS-086 (structural-name review) is user-led, HIGH.

---

## Previous handoff (2026-06-27) — walker-derived melody scorer (Phase 5 of 5)

**Branch** `wip/tempo-function-channels`, latest commit **`56d0a9b`** — everything below is committed & pushed; working tree is clean.
**Approved plan (read it first):** `%USERPROFILE%\.claude\plans\make-a-plan-toasty-castle.md` — full design + verification strategy.

**What this is.** The chant walker (`StochasticWordGenerator`) generates grammar-clean melodies note-by-note. We made it *also* an analyzer/scorer under a single source of truth, and used that to close the authored-word grammar gap — the user's `D-G-C` ("practically an abomination") and `F-A-E-G` angularity that leaked past the cento/corpus acceptance gate.

**Done & pushed (Phases 0–4):**
- **Shared engine** `WalkStepEvaluator` — nested `partial` class in `StochasticWordGenerator` (`Services/Generators/GregorianChant/Stochastic/WalkStepEvaluator.cs`): the per-step hard filters + soft weights, RNG-free, reusing the walker's own private helpers/constants. `Walk` now **delegates** to it — proven **byte-identical** by the SHA-256 golden-vector test. *The golden digest must never change unless generation is deliberately changed.* True single authority — no duplicated rule logic.
- **Scorer** `StochasticWordGenerator.ScoreLikelihood(mode, kind, texture, degrees, …)` (`WalkerLikelihoodScorer.cs`): replays a degree sequence through the evaluator (target terms neutralized), returns per-note legality + `HardRuleFailure` + probability/surprisal. `ScoreAsset(MelodyAsset)` audits a *saved* melody by reading degrees from `Recipe.Suite` cached schematics — **never inverts MIDI** (degree is canonical; assets without a recipe return `HadRecipe=false`).
- **Diagnostics:** `ChantMelodyGenerator.LogGrammarFindings` emits an Inspector `"LikelihoodCheck"` event per never-acceptable illegal note on each generation (detect-only, no output change).
- **Enforce:** `DefaultMelodicSegmentBehavior.ViolatesHardCentoGrammar` routes through the evaluator and rejects authored words on the **never-acceptable subset only** (`StochasticWordGenerator.IsNeverAcceptable`). *Keep this split:* the walker's full rule set includes GENERATION heuristics (Unison / CellRepeat / Mirror / Circling / Ambitus) that authentic chant uses legitimately — enforcing all of them re-walked ~48% of corpus. The never-acceptable subset (tritone, >fifth, consecutive/stacked leaps, leap-debt, leap-heal, framed-tritone, trailing-leap, subfinal-overshoot, seam-*) passes **≥85%** of corpus while still catching `D-G-C`/`F-A-E-G`.

**Phase 5 (rank) — STEP 1 (calibration) DONE; STEP 2 (wiring) is the resume point.**

**Step 1 — calibration measured (read-only, `WalkerRankingCalibrationTests.cs`).** Two empirical findings settle the design:
- **Ranking is safe on average, but only as a PREFERENCE.** Corpus gate-passers' MeanSurprisal median ≈ 1.56 ≈ walker's own ≈ 1.50 — so preferring lower surprisal does NOT systematically demote authentic chant. BUT the corpus has a fat tail (max mean ≈ 6.29): a ranker must only *prefer* the most walker-like among gate-passers, **never reject** on a surprisal floor.
- **Surprise cannot be a gate (spoiler idea rejected via empiricism).** A per-note "spoiler" threshold false-rejects ~46–58% of authentic gate-passing corpus words at every threshold tried (2.5–6 bits), and the walker's own output reaches per-note max ≈ 6.75 — any spoiler below that self-rejects the walker. The known-bad shapes' defect is the *infinite illegal edge the hard gate already owns*, not a high finite note. **Surprisal stays a ranker + diagnostic only, always BEHIND the hard gate.**

**Architecture conclusion — NO library of proscribed shapes (investigated, user-directed).** Every element the user flagged (`D-G-C`/`A-D-A`/m20 → `ConsecutiveLeap`; `F-A-E-G`/"too triadic" → `LeapHeal`/`ConjunctDominance`; `m4` rising fifth → `LeapHeal`; `m44` → `LeapDebt`; `>fifth` → `LeapTooWide`; ISS-056 fifth-lands-structural → `FifthNonStructural`; oscillation → `Circling`/`CellRepeat`; `A-C-Bb-E-D` → `Tritone`) is a **relational hard rule already in `WalkStepEvaluator`** — intensional/general, none an enumerated shape. The semitone dimension is already inside the rules (`Tritone`/`SeamTritone`/`FramedTritone` consult pitch via the contract). Proscription stays **rules in the single shared evaluator**: local relations → new `HardRuleFailure` in `IsNeverAcceptable`; wider-scope relations (B♮/B♭ false relation, Direct Cadence tenor→finalis) → phrase-scoped analyzer rules. The scale-degree-vs-semitone "two library" idea belongs on the PRESCRIPTIVE/identity side (recurring-shapes endgoal), not proscription.

**Phase 5 STEP 2 (rank wiring) — DONE for the CORPUS path; cento path deliberately deferred.**

**Shipped (corpus path).** `DefaultMelodicSegmentBehavior.TryCorpusWordQuery` now, instead of returning the FIRST gate-passer of its 32-sample, scores the whole sampled set and returns the MOST WALKER-LIKE (lowest mean walker-surprisal via the new `WalkerLikelihoodSurprisal` helper, scored density-off — the gate's regime and the calibration's). Prefer-not-reject, strictly behind the hard gate. Helper sits beside `AcceptAuthored`/`ViolatesHardCentoGrammar` (shared scoring regime).

**Design pin — rank among the RNG-SAMPLED set, NOT the whole bucket deterministically.** A first cut ranked the whole bucket deterministically (RNG-free) to keep downstream generation byte-identical; it made corpus picks SEED-INVARIANT — reseeding an unlocked word no longer re-rolled it (`SeedTreeAndLockTests.GenerateMelodies_UnlockedWord_Reseeded_DoesChange` failed). Seed sensitivity (the reseed-to-explore UX) is the load-bearing constraint, so the shipped version samples with the shared RNG exactly as before and ranks WITHIN the sample: same seed → same output (determinism holds), different seed → different sample → can land a different word (sensitivity holds). The melodic-content cascade (a changed word shifts the next word's `PreviousTailDegree`) is inherent to any output-changing refinement and is accepted.

**Verification.** Full suite identical failure set WITH and WITHOUT the change: 1749 pass, 3 fail — all pre-existing/environmental, NOT to chase: `CorpusFitting_LiveEmittedPhraseSpans...` (documented), **`SeedTreeAndLockTests.GenerateMelodies_LockedSuiteRoot_PreservesEverything_AcrossReseed`** (NREs at HEAD too — a word realizes empty → null `LastSchematic`; corpus-thin environment), **`DuctusCellWiringTests.Terminal_Cell_Word_Has_Approach_Prepended...`** (fails at HEAD too — approach pull returns empty; corpus-thin environment). One test was legitimately adjusted: `ProcessAndEmitAll_ContrafactumReprise...` now compares emitted pitch progressions with immediate repeats collapsed — the contrafactum's articulation reroll can add a repercussion (repeated note); degrees are provably preserved, so the raw-MIDI equality was over-strict.

**▶ NEXT — Phase 5 cento-path ranking (DEFERRED, needs its own calibration first):** ranking the `PickFragment`/cento path was NOT done. The calibration measured the CORPUS-WORD surprisal band, not the cento-FRAGMENT band; applying a surprisal ranker to fragments on a corpus-word warrant would act past the evidence. Measure the cento-fragment band (extend `WalkerRankingCalibrationTests`) BEFORE wiring. Also note the picker (`CentoFragmentPicker`) returns one fragment from its own length-ranker, so ranking there means sampling it repeatedly or refactoring it — and would churn the cento wiring tests; weigh that when the band is known.

**Guards — run before & after any change:** `WalkerGoldenVectorTests` (byte-identity), `WalkerLikelihoodScorerTests` (parity drift-guard + bad-shape regressions + corpus pass-rate ≥0.85), `StochasticWordGeneratorTests`.
**Pre-existing failure — DO NOT chase:** `ChantMelodyGeneratorTests.CorpusFitting_LiveEmittedPhraseSpans_StronglyBiasUnderTwelveSecondsAt64Bpm` (fails on HEAD too — an unrelated phrase-length/breath issue).

**Deferred follow-ups (not blocking Phase 5):**
- UI trigger ("analyze this melody" command) to invoke `ScoreAsset` on a saved asset (only the generation-time auto-log surfaces likelihood today).
- SEPARATE melodic-audit items still open (enforce does NOT touch these — not walker hard-filter issues): the **B♮/B♭ false relation** within a phrase and the **"Direct Cadence" not honoring its tenor→finalis contract** (Melody 8). See memory `chant-rhythm-and-melodic-followups`.
- **Free mensural** rework toward "Solesmes quantized in thirty-seconds" (still the old random gradient). **Partial fix 2026-06-27:** the metered-gradient path's `ParameterizationBlend` (toward flat recitation) interpolates with floats and pushed notes OFF the 1/32 grid — asset "3" m18 showed a 27/40-quarter (5.4 thirty-seconds) glyph'd as a plain eighth under a 0.30 blend. `RealizeMeteredGradient` now re-snaps to the nearest 1/32 after the blend (`SnapDurationsToThirtySecondGrid`), honouring "no finer than a 32nd". Guard: `Gradient_ParameterizationBlendBelowOne_StaysOn32ndGrid`. The broader Solesmes-quantized rework is still open.

**Tooling note:** the in-place rewrite of `Walk` (~590 lines) and the gate body were done with a **PowerShell line-range splice** (read file → slice by index → rejoin preserving EOL), because a single ~590-line `Edit` `old_string` is unreliable. Verify boundaries with a quick index print first; use the `Edit` tool normally for small edits.

<!-- ═══════════════════════ END TEMPORARY HANDOFF ═══════════════════════ -->

# Zylafaun — Issue Tracker

Issues identified during development sessions. Check this file at the start of each session and update status as work proceeds.

**Status legend:**
- 🔴 **Op
en** — not started
- 🟡 **In Progress** — actively being worked
- 🟢 **Resolved** — done and verified
- ⏸️ **Deferred** — intentionally postponed (reason noted)

---


## Superseded diagnosis trails
#### ISS-066 — earlier diagnosis trail (SUPERSEDED by the ★ block above; kept for history)

**User obs (2026-06-15):** the **piano roll and the navigator tree are in sync** in all respects, but the **Word Editor** shows data that "isn't consistent with the piano roll and the tree."

**Preliminary diagnosis (to confirm with repro).** `WordEditorDialog` is a pure READOUT of `WordNode.LastSchematic` (the "Plan A" design — it no longer fabricates a local preview; see [WordEditorDialog.xaml.cs:196-215](Views/Dialogs/WordEditorDialog.xaml.cs#L196-L215)). The likely cause is that `LastSchematic` has **multiple producers that can disagree** with the schematic the piano-roll surface was actually emitted from:
- Production emission: [ProjectorPipelineUnitStrategy.cs:181](Services/Generators/GregorianChant/ProjectorPipelineUnitStrategy.cs#L181), `DuctusMelodyGenerator` (354/563/709/897).
- Tree builder's **isolated** projection: [StructuralTimelineViewModel.cs:1783](ViewModels/ChantStudio/StructuralTimelineViewModel.cs#L1783) (phrase-level, via `ChantPhraseOrchestrator.ProjectPhrase`) and [:1852](ViewModels/ChantStudio/StructuralTimelineViewModel.cs#L1852) (leaf-level, via `ChantWordProjector.Project()`), guarded by `LastSchematic is null` — but a stale-but-non-null cache survives.
- Piano-roll back-propagation: [MainWindow.xaml.cs:1498](Views/MainWindow.xaml.cs#L1498).
- Recipe restore: [ChantGenerationRecipeService.cs:203](Services/ChantStudio/ChantGenerationRecipeService.cs#L203).

If the editor reads a `LastSchematic` cached by the **tree-builder's isolated projection** (no phrase context, note-count clamp, or shared seed) while the roll renders the **full pipeline** emission, the pitch list / note-count / accents diverge — the exact divergence "Plan A" was meant to eliminate. Compounding it: the editor is opened/retargeted from **two host controls** ([DeepStructureControl.xaml.cs](Views/DeepStructureControl.xaml.cs) and [StructuralTimelineControl.xaml.cs:3047](Views/Controls/StructuralTimeline/StructuralTimelineControl.xaml.cs#L3047)), each with its own `_wordEditor`, so a refresh fired on one path may not retarget the other.

**Refined diagnosis — CONFIRMED (2026-06-15, after repro).** Not a generation/realization divergence (the melody is correct). It is a **surface↔editor index-space mismatch**. User repro: open a melody, play it, double-click a word → the Word Editor goes out of sync during/after playback; stopping and clicking a word in the tree seeks "about an eighth note off"; further play + reselection compounds the drift.

Root cause: `SchematicProcessor.Process(schematic)` receives the very schematic that is stored as `WordNode.LastSchematic`, then applies `ApplyClosurePolicy` at **emission** ([SchematicProcessor.cs:126](Models/SchematicProcessor.cs#L126)) and builds the surface entries — and every `ProgenitorLink.EntryIndex` ([SchematicProcessor.cs:279-300](Models/SchematicProcessor.cs#L279-L300), `EntryIndex: i` over `normalizedDegrees`, `count = normalizedDegrees.Length`) — in **post-closure** index space. The Word Editor lists **pre-closure** `schematic.Degrees` ([WordEditorDialog.cs DisplaySchematic, :259](Views/Dialogs/WordEditorDialog.xaml.cs#L259)). For any word whose closure policy is non-trivial — a finalis **bridge** appended by `NormalizeEndingToFinalis`, or an overshoot **trim** by `TrimSubFinalisOvershoot` (cadence/final words) — the two arrays differ in count and tail content:
- editor shows fewer/extra notes than the roll → **different pitches + different count**;
- the playback-highlight (`HighlightPlaybackNoteInOpenWordEditor`) and tree-seek feed the surface's post-closure `EntryIndex` straight into the editor's pre-closure list → highlight lands a note (≈ **an eighth**) off, or out of range;
- `WordSurfaceSyncService.IsSpanClean` already encodes the (now-violated) assumption that the span is **1:1 with `schematic.Degrees`** ([WordSurfaceSyncService.cs:72](Services/ChantStudio/WordSurfaceSyncService.cs#L72)) — closure words silently fail it.

**Candidate fixes (pick a direction).**
1. **Single index space at the source (preferred):** apply the closure policy when the schematic is **created** (projector), so `LastSchematic.Degrees` already equals the realized/surface degrees and `SchematicProcessor.ApplyClosurePolicy` becomes an idempotent no-op. Cleanest, but a generation-pipeline change (verify `NormalizeEndingToFinalis`/`TrimSubFinalisOvershoot` are idempotent so re-emission doesn't double-apply).
2. **Realized readout on the schematic:** store the post-closure degrees+flags (what actually became the surface) alongside `LastSchematic` and have the Word Editor render THOSE, so the list and the `EntryIndex` highlight agree with the roll.
3. **Map at the boundary:** expose the closure transform and have the editor normalize `schematic.Degrees` (and migrate flags/accents the way `SchematicProcessor` does) before display, mapping the highlight index through the same delta. Most contained, but duplicates the closure+flag-extension logic (drift risk).

Watch for a possible SECOND seam: reprise word leaves use a **proportional** seek in `TrySeekToWordLeaf` (unique-id leaves use exact provenance and are fine). If drift persists on non-cadence words after fixing the index space, instrument the playback-highlight + seek paths (Inspector log) to confirm.

**PRIMARY root cause CONFIRMED (2026-06-15) — opening a melody does not bind the tree to it.** User repro: double-click a word node in the tree → editor opens with the correct NAME but a pitch list that "doesn't match at all" (a whole different realization, not the small closure offset). Trace:
- The asset-explorer "open melody" handler ([MainWindow.xaml.cs:607](Views/MainWindow.xaml.cs#L607)) calls `vm.LoadMelodyAsset(...)` — loading the melody's surface into the **piano roll only**. It does **not** call `studio.ApplyRecipe(melody)`, so the studio's structural tree is NOT re-hydrated from the opened melody.
- The Navigator/Word-Editor tree is built from the **studio's current timeline VM** ([ChantTimelineTreeRoot.FromViewModel](Models/ChantTimelineTreeRoot.cs#L92), via `MainWindow.ShowActiveChantTree`), or falls back to a stale `_lastShownChantTreeRoot`. Either way it reflects a DIFFERENT melody than the one just opened.
- Double-clicking a word opens the editor on that other melody's `WordNode`: `OpenWordEditorFromTimeline`/navigator both pass `wordNode.Label` (header) AND `wordNode.LastSchematic` (pitch list) from the SAME node — so the **label matches** (labels are segment-kind: Opening/Tenor/Termination…, identical across melodies) but the **pitches are the other melody's**.
- The asset is internally consistent — the saved surface note's `ProvenanceSchematicId` (e.g. `ebe6…`) equals that word's snapshot `LastSchematic.SchematicId` ([GlobalMelodyAssets.json] surface line 38 vs snapshot line 6630) — so this is purely a tree-binding gap on open, not a save/realization divergence.

**Candidate fix.** On opening a melody into the piano roll, also re-hydrate the studio/Navigator tree from THAT asset's recipe (call `ApplyRecipe(melody)` / rebuild the navigable tree from its snapshot) so the Navigator and Word Editor reflect the opened melody. Guard the case where the studio already shows it (`LastGeneratedAssetId == ResourceNameId`). Confirm with the user before implementing (they asked to find the cause first).

**Fix shipped (2026-06-15) — bind the tree on open.** [MainWindow.xaml.cs](Views/MainWindow.xaml.cs#L591) `AssetViewRequested` (double-click melody → load into roll) now mirrors the asset-EDIT entry: when a studio instance already exists and is NOT already bound to the opened asset, it calls `studio.ApplyRecipe(e.Melody)` to rehydrate the studio's suite tree (restoring per-word `LastSchematic` via `ApplyToSuite`) and refresh the Navigator (`NotifyTreeRehydrated`) — so the tree and Word Editor reflect the same chant as the roll. Carefully scoped per the user's "don't break anything else": only when a studio instance ALREADY exists (never pops one open — closed-studio behavior unchanged); only for recipe-bearing melodies (`ApplyRecipe` no-ops on plain ones); skips when the studio already reflects the asset (`LastGeneratedAssetId`/`CurrentRecipeAssetId` match) so live state isn't needlessly reset; wrapped in try/catch (logs to Inspector) so a binding failure can never block the roll load. Build clean. **Needs in-app re-test:** open a saved melody, open the tree, double-click words — names AND pitches should now match the roll. Watch item: if the user has the Navigator already open *before* opening the melody, it may need a re-open to repaint (binding happens at open time; the repro opens the tree afterward).

**Interim fix shipped (2026-06-15) — approach 3 (boundary alignment), addresses the SECONDARY closure offset only.** `SchematicProcessor.ApplyClosurePolicy` is now `public`. The Word Editor renders a display copy via new `WordEditorDialog.NormalizeForDisplay`, which reproduces the realized post-closure degrees and migrates the cadence flag / re-aligns accents exactly as the emitter does — so the editor's list, count, and the (post-closure) highlight index all share the surface's index space. No-op for non-closure words (byte-identical), so generation/seed/roll/tree are untouched. Build clean. Cosmetic caveat: bridge notes show neutral neume/contour glyphs (degree/accent/cadence are correct). **Durable follow-up:** single-source the realized degrees at schematic creation (approach 1) so `WordSurfaceSyncService.IsSpanClean` and in-place pitch refresh also stop failing on cadence words. **Still to verify in-app:** whether the playback-drift-while-reselecting and the "eighth-off" tree seek are fully covered by this, or whether the proportional reprise-seek seam also contributes.

---


### ISS-162 — voice buckets were RANK NUMBERS labelled with the old MIDI channel scheme — ✅ CLOSED 2026-08-16
**Closed by** the sonority-measurement commission's Part 1
(`Design, etc\PALESTRINA_SONORITY_MEASUREMENT_SPEC.md`), his order: "the issues must be
addressed" before the ISS-156 battery runs. Recorded in `PALESTRINA_CORPUS_HEURISTICS.md` §3.0.

**The fix.** `VoicePart.Position` — "outer-top", "internal", "outer-bottom" — is stamped on every
voice by the corpus loader from registral order, so the analyzer, the tension analyzer and the
auxiliary scripts cannot derive it differently. Every per-voice report groups on it. A secondary
per-rank cut survives in `PALESTRINA_ANALYSIS.md` §2 under neutral "rank N" labels, carrying no
voice names.

**The cross-check the spec demanded, and it holds:** the outer-top rows reproduce the old rank-0
rows exactly — 1,319 voices, median span 12 semitones, E3..A5, 9,121 phrases of ≥ 4 notes.

**What it was worth.** The bottom voice is now measured on 1,319 movements instead of 53:
111,047 within-phrase intervals against 6,261. Step motion 60.3% where the rank-6 row said 43.5%,
fourths-and-fifths 18.4% where it said 27.6%. **A bass-line rule written from the old row would
have been much too disjunct.** Internal voices turn out to sit between the outer two on every
column of every battery.

**Two further instances found while fixing it, both of the same kind — an identity scheme
inherited from the MIDI corpus applied to a corpus that does not share it:**

1. **The crossing classifier's "equal" pairs.** `CrossingAnalyzer` tested a fixed list of rank
   tuples {(0,1),(2,3),(4,5),(6,7)}, which named the MIDI channel scheme's paired parts. On the
   kern corpus ranks are dense and assigned by mean sounding pitch, so the list selected nothing
   but the 1st-2nd and 3rd-4th voices of every movement, and §8.1 had to publish the bucket with
   a warning that it was diluted (11.9%). Pair kind now compares the source's own part names with
   numerals stripped. **The aggregate reads 36.0% and reproduces the old corpus's 34.8%**, and it
   agrees with its own per-pair rows instead of contradicting them.
2. **`internal-voice-line-battery.ps1` keyed voice position on the voice NAME.** Many movements
   carry two voices with the same label — the tenor/tenor and calto/calto pairs — so the name key
   collapsed each pair into one voice AND the phrase grouping merged their phrases, meaning a
   measured "phrase" could hold notes from two different voices and its contour was a fiction.
   It cost **7,836 internal phrases**: 18,701 published against the 26,537 that exist. The script
   now reads the Position column the analyzer stamps on each note and keys phrases by
   (File, Voice, Rank, PhraseIndex). Its three counts now match the analyzer's exactly.

**The lesson, and it is the same one ISS-163 taught in a different register:** a defect fixed at
every call site *in one project* is not fixed. Both further instances were outside the file where
the bucketing lived — one in a sibling analyzer class, one in a PowerShell script nothing builds.

### ISS-164 — analyzer thresholds written as absolute ticks encoded a musical intention the corpus's notation changed — ✅ CLOSED 2026-08-16
**Closed by** the sonority-measurement commission's Part 1, alongside ISS-162. Recorded in
`PALESTRINA_CORPUS_HEURISTICS.md` §4.0.1.

**The fix.** Every threshold in both analyzers is now stated as a named note value in
`NoteValue` (fusa, semiminim, minim, semibreve, breve, long) and converted to ticks in that one
place. A bare tick literal in analyzer code is treated as a defect from here on.

**Translated (doubled), because the words documenting them named a transcription-relative unit:**
the joined-notes tolerance in the cadence, dissonance, diminished-triad and positional detectors
("an eighth at div 192" → a semiminim); the imitation clustering window (§9 always said "8-bar",
and 6,144 ticks is eight bars of 4/4 and four of 4/2 → 8 breves); the positional decile floor
("shorter than 4 quarters" → one bar); the cadence-proximity windows (±2 transcription quarters →
±2 minims); and all three sectioning constants in `Sections.cs`.

**Settled by measurement, because the words named the NOTATION and were true of the same tick
count in both corpora while the music halved underneath — the D171 pattern, both candidates
measured and both published:**

- **The chordal-block minimum: the BREVE.** Three independent reproductions of the 37-movement
  corpus decide it and only the breve gives them — strict block share **25.4% against the old
  25.6%** (semibreve: 41.7%), blocks ending at a cadence **7.7% against the old 9%** (semibreve:
  17.3%), tolerant block share **46.6% against the old 50.0%**. Also the musically defensible
  reading: homophony shorter than one bar of 4/2 is not a block, and the median block runs 11
  quarters at the breve against 6 at the semibreve. The semibreve is published as the bound in
  `PALESTRINA_ANALYSIS.md` §5. Both analyzers take it from the same constant.
- **The cantizans final-pitch run limit: left at the SEMIBREVE, because the choice is inert.**
  The whole detector was re-run at each: **9,806 suspension cadences either way**, resolved
  arrivals 54,525 against 54,894, evaded 16,725 against 16,719. Not one published figure depends
  on it. Reported in `PALESTRINA_ANALYSIS.md` §1.

**Measured and left alone, recorded so nobody re-opens them:** the phrase gap (45,719 / 45,719 /
45,671 phrases at a fusa, semiminim and minim — the spec said leave it, and the measurement says
it cannot matter), and the joined-notes tolerance, whose doubling moved **five event
classifications out of 223,000**. This corpus has very few rests of that length inside a formula.

**The one measurement that was dead and is now alive.** The tolerant-block bridge was to let a
passing semiminim not break a chordal block, and was written 96 ticks — a semiminim of the old
transcription, a fusa in original values, and fusae are 1.4% of the corpus's notes. Tolerant
blocks had collapsed onto strict ones (42.1% against 41.7%, saying nothing). At a semiminim they
separate properly again: **46.6% of sounding time against 25.4% strict**, close to the old
corpus's 50.0% against 25.6%. **Roughly a fifth of sounding time is chordal writing momentarily
interrupted by one passing note**, and that is a perceptual figure the counterpoint thread can use.

**The symmetric discovery, which is the part worth remembering.** Two thresholds needed NO change
because they had been named in real note values and their tick counts were wrong BEFORE and are
right now: `SemibreveTicks` and the two-semibreve block window. So every §13 Table 4 figure
published before 2026-08-15 used a window twice as long as its own name said — including the
elision headline. **Elision at the breve is 72.0% against the old corpus's 79.8%, not the 53.4%
the semibreve gives**; comparing like with like turns an apparent collapse into a modest fall.
Both windows are now measured and both are published (§13.6). A unit change does not only break
thresholds — it repairs the ones that were already wrong, and both directions have to be checked.

---

### ISS-200 (CLOSED 2026-08-26) — moved from ISSUES.md the day it was filed and finished

### ISS-200 — Corpus-shaped walker defaults: every measurable initial and default parameter takes its value from the corpus
**Status:** 🟢 OPEN, filed 2026-08-26 (branch `wip/chant-studio`) under ruling D248.
**Priority:** HIGH — his order the same day: "We want the walker's openings
corpus-shaped, we want initial and default parameters to be corpus-shaped, all of
them."

**What it is.** A D232-pattern measurement pipeline over the embedded Cantus corpus
producing a reviewed report (`Design, etc/WALKER_CORPUS_DEFAULTS.md`), then — after
his review — the measured values land as the DEFAULTS of `WalkerParameters`, the two
dials, and the segment profile table (`StochasticProfile.ForSegment`, reopening
ISS-186 into this entry). Parameters with no corpus observable stay hand values,
NAMED as [HAND] rows in the report. The openings additionally need a MECHANISM (the
three profile numbers cannot produce the corpus's repeated-note and neighbor-figure
incipits — measured 2026-08-26: repetition is the most common first move at 33.6%,
top trigram (0,0,−1) at 6.3%, up-up contour only 25%).

**His design choices (asked 2026-08-26; (1)–(3) ANSWERED the same day):**
(1) the openings mechanism — DECIDED, his "1b. (i)": a per-mode incipit figure
table sampled by seed, the walk continuing from the figure's last note, present
mechanism as the thin-data fallback; (2) DECIDED, his "I'll take that as fair
use": a per-mode figure distribution counts as aggregate statistics under D220;
(3) DECIDED, his "I agree": measure per mode, land per-mode values only where
modes genuinely differ, global elsewhere, thin modes fall back to global;
(4) DECIDED 2026-08-26 ("I'll go with your recommendation"): the [HAND] engine
constants (gravity slopes/floors, register decay rates, recitation
dial-to-weight numbers, LeapThreshold, IntonationDischargeSoundings, MaxRetries,
the note-count draw shape) keep their hand values; no calibration loop. The
question is reopenable after the post-landing validation report if the walker's
output statistics still miss the corpus in an attributable way. NOTE 2026-08-26:
MaxLeap and the FifthLeapDebt/FourthLeapDebt integers reclassified MEASURABLE
(largest used leap; post-leap contrary-recovery extent).

**Consequences when built:** every seed output changes; walker golden vectors are
re-captured; the D232 segmenter's [DESIGNER] choices (syllable unit, cadence cuts +
20-note ceiling) propagate into every per-span measurement.

**PIPELINE BUILT + REPORT RENDERED 2026-08-26**
(`Services/Generators/GregorianChant/Stochastic/CorpusDefaults/`, tests
`WalkerCorpusDefaultsTests`; regenerate with env
`ZYLAFAUN_WALKER_DEFAULTS_REPORT=<path>`). **THE GATE IS NOW HIS REVIEW of
`Design, etc/WALKER_CORPUS_DEFAULTS.md`** — global + 8 per-mode scopes (mode 6
below the 30-melody floor, marked FALLBACK-TO-GLOBAL). No default has changed.
Headline divergences for the review: proposed Third weight 0.716 vs hand 1.5;
Fourth 0.137 vs 0.30; recitation-span axis share 0.556 vs dial 0.65; median
contrary-step recovery after a FIFTH is 1.0 vs the hand debt of 3; the 3-note
incipit figure table covers 82.6% of openings globally.


**CLOSED 2026-08-26, the same day, after his wholesale approval of the report
("I'll take your word for it. Go ahead and do the best you can."). The landing is
D248 first amendment in RULINGS.md: interval weights 0.716/0.137/0.06, fifth leap
debt 1, repercussion dial 0.56, run cap 3, opening weights 8/4/3, the per-mode
incipit figure mechanism (IncipitFigureTables + walker prefix wiring, four new
Opening knobs, Walker-tab rows), golden digest re-captured, and the validation
report WALKER_CORPUS_VALIDATION.md showing walker output tracking the corpus
within ~4 points on step share in every mode. The segment profile table did NOT
land (stated deviation: phrase-level spans cannot honestly set word-level rows;
ISS-186's reopen path is a word-level estimator). His audition is LOOSE_ENDS row
0ef.**


### ISS-197 — rebuild the cell representation (chronon length + ZyNote per event), retire the 64-per-whole grid, then build the ordered triplet cells
**Status:** ✅ RESOLVED 2026-08-26, the day it was filed (branch
`wip/rhythm-generator`). Filed at his shutdown order ("put this into issues")
executing the D213 fourth amendment; all four steps built the same day.

**What was built.** Step 1 under the D213 FIFTH amendment ("DualList was
bullshit... create them as efficiently as possible"): `RhythmCell` holds a single
`ImmutableArray<RhythmCellEvent>` — per event, the exact chronon length and the
notated ZyNote — with every derived view precomputed and the library one static
array with name indexes; each cell records its authored unit (modes/feet at
eighths, sub-measure figures at sixteenths). Steps 2–4 under D249: the cellular
line's arithmetic runs on chronons and reduces to the coarsest exact integer
lattice only at the display/play/asset boundary (`CellularTicksPerWhole` deleted);
`RhythmCellStrip` draws glyph, dots, tuplet digit and tie arc from each event's
own Duration; the sixteen triplet cells of his 2026-08-26 membership order ship —
four note-then-triplet figures at his four fraction labels, four reversed, eight
tied — growing the library 33 → 49, with the palette height-capped behind the
dark scroll bar (his order).

**What it settled and what it left.** Open question 1a (the fraction list's
mechanism) was answered as working behavior — a placement opens at the cell's
authored unit and the fraction list re-values by exact power-of-two ratio (D249
point 4, his to overrule). Question 2a (membership) was settled by his order,
confirmed "exactly as I typed them." Question 3a is ISS-185's own: those two
guard tests break further under the new cells and still await his ruling.
Audition owed: LOOSE_ENDS row 0ee.

---

### ISS-201 (CLOSED 2026-08-27) — Run the full merge (the 42nd) FIRST, before any other work

**Status:** 🔴 OPEN, Priority: HIGH. Filed 2026-08-26 at close of the chant session, at
his order: "put in issues for tomorrow morning that the first thing we need to do is a
full merge."

**What to do.** The full merge procedure: fold every thread branch into `master` in the
trunk folder `E:\ZylaphonX\Zylafaun`, then bring every branch level with the merged
trunk and push everything. Run `Tools\number-audit.ps1` BEFORE merging (collision
check), and again after.

**State at filing (all committed and pushed, nothing in flight):**
- `wip/chant-studio` tip `4a503218` carries the unmerged D245/D246/D248 work: the
  cadence-formula corrections, the chant note-role annotations, and the corpus-shaped
  walker (defaults + incipit figures + validation). Unmerged numbers per the audit:
  D247, D248, D249, ISS-200 (ISS-200 is closed, in `ISSUES_RESOLVED.md`).
- Chant suite at tip: 3,297 green + the 2 known ISS-185 reds (his ruling still owed —
  they live on master and will show in the merged trunk's suite too).
- LOOSE_ENDS merge caution: chant rows `0dz` and `0ea` are new since the 41st merge;
  the 41st merge renumbered `0ds`→`0dz`, and INDENTED rows escape `^0d` greps — scan
  with `^\s*(0[a-z]{2})\.` when checking label collisions.


**CLOSED 2026-08-27 — the forty-second full merge ran and is complete.** Six branches
carried work and were folded into `master` in the trunk folder, each as its own no-fast-
forward merge commit: `wip/sketch` (8e13c6c1), `wip/asset-palette-manager` (f5d043da),
`wip/piano-roll` (39a6dd3e), `wip/counterpoint-agent-studio` (fd0f2d72),
`wip/chant-studio` (c4994d4e), `wip/rhythm-generator` (5c054cdf). Eight branches were
already level and needed no merge (clap-host, composition-init-dialog,
cursor-chord-display, droplist-control, hindemith-harmonic-analysis,
palestrina-statistics, scala-tuning, row-studio).

**Conflicts, all in the tracker files and all resolved by keeping both sides** except
one: five conflicts across `RULINGS.md`, `LOOSE_ENDS.md`, `ISSUES_RESOLVED.md` and
`ISSUES.md` were parallel appends of distinct entries. The exception is `ISSUES.md`,
where the rhythm thread had MOVED ISS-197 out to `ISSUES_RESOLVED.md`; the merge takes
the rhythm side, so ISS-197 is closed and no longer open.

**A four-way LOOSE_ENDS row-id collision on `0ea`,** worse than the caution above
predicted: four threads coined the same id on 2026-08-26, and the counterpoint thread's
copy had merged in silently without conflicting. Resolved on creation order — the
earliest-created row keeps the id, the three later ones renumber and carry the house
renumbering note naming the commit that cites the old id:
- `0ea` KEPT — the rhythm thread's cell-palette click row (commit 480796fc, 20:44).
- `0ea` → `0ee` — the rhythm thread's triplet cells / chronon cell line (5e1d3316, 22:27).
- `0ea` → `0ef` — the chant thread's corpus-shaped walker (4a503218, 22:54).
- `0ea` → `0eg` — the counterpoint thread's fill-leap limit (1aa8eaab, 23:29).
Cross-references in `ISSUES_RESOLVED.md` (ISS-200 → `0ef`, ISS-197 → `0ee`) were
repointed in the same commit. Row ids are unique across the file again, checked with
`^\s*(0[a-z]{2})\.` so indented rows are not missed.

**Numbers.** `Tools\number-audit.ps1` reported NO COLLISIONS before the merge and none
after. Next free: **D252**, **ISS-203**. Highest LOOSE_ENDS label in use: `0eg`.

**Build and suite on the merged trunk.** Build 0 errors (772 warnings, all pre-existing).
Suite **3,299 passed, 2 failed** — the two failures are the known ISS-185 guard tests
(`TheLibraryHoldsTwentySevenCells_EachNamedOnce`, now 27 asserted against 49 actual, and
`EveryCellIsShort_AndItsLengthsAreReal`, range 2–6 against 8), whose bounds moved again
when D249's sixteen triplet cells landed. That ruling is still owed by him; ISS-185
stays open and its numbers are updated there.

All fifteen worktrees were then brought level with the merged trunk and everything was
pushed.

### ISS-205 (CLOSED 2026-08-28) — Run the FORTY-THIRD FULL MERGE before any other work
**Status:** 🔴 OPEN, Priority: HIGH — his closing order, 2026-08-28, shutting the
ctp session down: "I need to be reminded in the morning to run a full merge."
Do the full merge FIRST, before touching anything else in any thread. The
standard procedure: `Tools\number-audit.ps1` first (at close of 2026-08-28 it
reported next free D254 / ISS-206, with unmerged D252/D253 and ISS-203/ISS-204
in other threads), the label-collision scan with `^\s*(0[a-z]{2})\.[\s(]` on the
MERGED file (labels ran through 0ei at close — ctp C71 renumbered to 0ej, palette holding 0eh), keep-both
conflict resolution, citation-weight renumbering in the losing thread's own
tree BEFORE merging, fold every branch into master, fast-forward all branches,
run the suite on the merged trunk (expected reds: the 2 ISS-185 rhythm tests
only), push everything. What ctp brings since the forty-second merge: C71
soggetto rhythmic identity (2247f0b8) and this entry. Close this issue in the
merge commit.


**CLOSED 2026-08-28 — the forty-third full merge ran and is complete.** Three branches
carried work and were folded into `master` in the trunk folder, each as its own
no-fast-forward merge commit: `wip/piano-roll` (565f1fd1), `wip/asset-palette-manager`
(02e364b0), `wip/counterpoint-agent-studio` (1e6af779). Eleven branches were already
level with the trunk and needed no merge (chant-studio, clap-host,
composition-init-dialog, cursor-chord-display, droplist-control,
hindemith-harmonic-analysis, palestrina-statistics, rhythm-generator, row-studio,
scala-tuning, sketch). All fifteen branches were then brought level with the merged
trunk and pushed.

**What the merge carried:** D252 (the palette as stored, the palette control, and the
Palette Creation Studio), D253 (stopping playback ends the notes and leaves the audio
device running), and C71 (soggetti carry a drawn rhythmic identity from the
corpus-measured head-rhythm table).

**Number audit before merging:** next free D254 / ISS-206, no collisions.

**One label collision, resolved before merging.** Both the palette thread (2026-08-27,
the Palette Creation Studio) and the ctp thread (2026-08-28, C71) had opened a loose end
numbered `0eh`. Earliest-created keeps the label, so the palette row kept `0eh` and the
C71 row was renumbered to `0ej` in the ctp thread's own tree, in commit e95ffcdc, before
any merge. `0ei` was already the piano-roll thread's D253 row. Labels now run through
`0ej` with no duplicates.

**Conflicts, all keep-both:** `LOOSE_ENDS.md` and `RULINGS.md` conflicted on the palette
merge (the two threads appended in the same place) and `RULINGS.md` again on the ctp
merge. Every conflict was resolved by keeping both sides — the rulings placed in numeric
order (D252, D253, then C71).

**Suite on the merged trunk:** build clean, 0 errors. 3,322 tests green, 2 red — the two
known ISS-185 rhythm cell-library guards and nothing else, exactly the expected state.
His ISS-185 ruling is still owed.

---

### ISS-185 (CLOSED 2026-08-28 by D254) — the cell-library guard tests: the count, and the "short cell" bound that never measured length

**Status:** 🟠 OPEN, filed 2026-08-23 (branch `wip/rhythm-generator`), found by the
thirty-eighth full merge. **The test suite is RED on every branch until this is settled**
— all twelve branches were levelled onto the merged trunk, so each tree's suite now shows
the same two failures.

**What fails.** In `Tests/Zylafaun.Tests/RhythmTemplateTests.cs`, class
`RhythmCellLibraryTests`:
1. `TheLibraryHoldsTwentySevenCells_EachNamedOnce` — asserts `SystemRhythmCells.All.Count`
   is 27; the actual count is 49 (it was 31 when this was filed; D249's sixteen triplet
   cells, 2026-08-26, took it to 49 — the guard was never updated).
2. `EveryCellIsShort_AndItsLengthsAreReal` — asserts each cell's `TotalUnits` is in the
   range 2 to 6; Double-Dotted 7+1 has a `TotalUnits` of 8.

**Cause, and it is NOT the merge.** Commit 1c385298 ("Classical catalog phases 1 and 2:
dotted cells, cell aliases, and five new pipeline steps") added four dotted cells to
`Services/SystemRhythmCells.cs` — Dotted 3+1, Reverse Dotted 1+3, Double-Dotted 7+1,
Reverse Double-Dotted 1+7 — taking the library from 27 cells to 31. Its new coverage went
into a NEW file, `Tests/Zylafaun.Tests/ClassicalCatalogTests.cs`, so that commit's "33
unit tests green" was true of that file alone. The two older guards in
`RhythmTemplateTests.cs` were left asserting the pre-change numbers. Verified twice: the
merge never touched `RhythmTemplateTests.cs` (`git diff wip/rhythm-generator master` over
it is empty), and the same two tests fail when run in the `Zylafaun-rhythm` tree on its
own tip, before any merge.

**HIS DECISION, not the merge session's, which is why this was filed rather than fixed.**
The count 27 → 31 is arithmetic and uncontroversial (the test's own NAME would need
changing with it). But `EveryCellIsShort_AndItsLengthsAreReal` is not arithmetic — it
states a design position about what makes a cell SHORT enough to belong in the fixed-cell
library, and a double-dotted cell at 8 units is deliberately longer than that bound ever
allowed. Widening the bound changes the definition. The two ways out:
1. **Widen the guards** — the count to the current total, the `TotalUnits` range to 2
   through 8 — and rename `TheLibraryHoldsTwentySevenCells_EachNamedOnce` accordingly,
   accepting that a cell may now run to 8 units.
2. **Rule the four dotted cells out of the fixed-cell library**, leaving the definition of
   a short cell where it stands, and rehouse them (a template, a traditional rhythm, or
   nothing) as he directs.

**2026-08-25 update (D244):** he ordered two more dotted cells — Dotted 6+1+1 and Reverse
Dotted 1+1+6, both `TotalUnits` 8 — so the library now holds 33 and the count test's
mismatch widened; the length-bound question is unchanged in kind (8 units, as 7+1 already
is). His explicit order for the cells narrows way 2: ruling dotted cells out of the
library would now contradict D244, so the live question is the BOUND (and the count),
not the cells' membership.

Whichever he rules, do it in the `wip/rhythm-generator` tree, get the suite green there,
and close this into ISSUES_RESOLVED.md in the same commit.

**CLOSED 2026-08-28 — his ruling D254: the limit on a cell is its EVENT COUNT, not its
length.** Put to him with the three ways out, he rejected the premise all three shared.
His words: "the limit on a cell has nothing to do with chronons, but with the event
counts. How many indefinite pitch events occur in the cell? Those are limited to 8, and
we're not anywhere close to that."

**What was measured before he ruled**, and what the issue text above had not recorded:
the failing set was EIGHT cells, not one. Four dotted cells at `TotalUnits` 8
(Double-Dotted 7+1, Reverse Double-Dotted 1+7, and the two D244 cells Dotted 6+1+1 and
Reverse Dotted 1+1+6), and four D249 triplet cells at `TotalUnits` 9 (Eighth + Triplet
Eighths, Triplet Eighths + Eighth, and both Tied variants). The four triplet ones had
never been listed because `Assert.InRange` stops at its first failure. The measurement
also showed WHY the bound was wrong rather than merely stale: `TotalUnits` counts steps
on each cell's own lattice — the authored unit for a plain or dotted cell, a derived
greatest-common-divisor for a tuplet cell — so it is not comparable between two cells.
It accepted Half + Triplet Quarters, which sounds a whole note, and rejected Eighth +
Triplet Eighths, which sounds three eighths of one.

**What changed** (`Tests/Zylafaun.Tests/RhythmTemplateTests.cs`, class
`RhythmCellLibraryTests`):
1. `TheLibraryHoldsTwentySevenCells_EachNamedOnce` → `TheLibraryHoldsFortyNineCells_EachNamedOnce`, asserting 49.
2. `EveryCellIsShort_AndItsLengthsAreReal`: the `TotalUnits` bound of 2–6 is REMOVED, and
   the event-count bound widens from 2–4 to 2–8. The floor of 2 is untouched — it
   predates the ruling and he did not rule on it. The "every length is at least 1" check
   stands.

No production code changed: the 49 shipped cells run from 2 to 4 events and were never at
issue. The suite is green in this tree, and the two reds that had stood on every branch
since 2026-08-23 are gone.

**Named to him in the same turn, and RULED the same turn (D254 first amendment).** The
eight-event maximum was asserted only by this guard over the SHIPPED library, leaving
`RhythmCell.FromUnits` and `RhythmCell.FromNotes` accepting any number of events — so a
cell built by a future caller, or by the user once cell authoring arrives (ISS-181),
would not have been refused at nine. Asked whether the factories should enforce the
maximum, he ruled: "for the user the event limit should be 32." Two limits at two levels,
both now in place — thirty-two as `RhythmCell.MaximumEvents`, enforced in both factories
and covered by `ACellRefusesMoreThanThirtyTwoEvents`; eight as the tighter bound on what
the program itself ships, asserted by the library guard. Nothing in the shipped library
changed. Suite green at 3,325.

---

### ISS-210 (CLOSED 2026-08-29) — Encoding damage was repaired in the palette tree ONLY; the other fifteen worktrees still carried it, and the next full merge would bring it back

**Status:** 🔴 Open — **FIRST THING NEXT SESSION (his order, 2026-08-29, filed at
the top of this file at his direction).** Priority: High. Opened in the PALETTE
thread (`wip/asset-palette-manager`, commit 7c0296a5).

**What was done.** A sweep of that one worktree repaired 35 tracked text files
carrying two distinct encoding faults:

1. **31 files written in Windows-1252 instead of UTF-8** — not valid UTF-8 at all
   (curly quotes, dashes, bullets, ±, ×, ¹ as single high bytes). One was
   user-visible: the Tone Row Editor's two error messages carried a broken en dash
   in "an integer 0–11".
2. **4 files double-encoded (mojibake)** — valid UTF-8 of the WRONG characters,
   where one em dash reads as three: `ISSUES.md` (2,791 runs), the schematic
   emitter tests (1,386 broken `═` comment banners), `ISSUES_RESOLVED.md`,
   `LOOSE_ENDS.md`.

**Why it was still open.** A worktree holds its own working copy on its own branch,
and no session commits in another thread's tree. The other fifteen worktrees
therefore still held the damaged copies of the shared tracking files
(`ISSUES.md`, `ISSUES_RESOLVED.md`, `LOOSE_ENDS.md` above all). At the next full
merge those damaged copies come back into the trunk, and they will conflict with
the repaired lines wherever another branch also edited them.

**What to do.**
- Run `Tools\repair-encoding.ps1` (added in the same commit) — it reports by
  default, repairs with `-Apply`, and exits 1 when it finds damage.
- **After the next full merge, run it on the trunk with `-Apply`.** That is the
  one place every branch's content meets, so one run there cleans the whole
  repository.
- Verify a repair three ways: a second pass must report nothing; every touched
  file must decode as strict UTF-8; and **no line count may change** — in
  `git diff --stat`, insertions must equal deletions.
- Merge conflicts that are encoding-only: take the repaired side, then re-run the
  tool.

**The cause, so it stops recurring.** PowerShell's `Set-Content`/`Out-File`
without `-Encoding utf8` writes the system ANSI codepage (fault 1); a
`Get-Content` + `Set-Content` round trip produces fault 2. Bulk-edit repository
files with `perl -pi`, or with .NET calls that name the encoding explicitly, and
run the tool afterward.

**CLOSED 2026-08-29 — the forty-fourth full merge ran, and the repair now stands in
every tree.** Five branches carried work and were folded into `master` in the trunk
folder, each as its own no-fast-forward merge commit: `wip/asset-palette-manager`
(0c9c741a — carrying the repair and the tool), `wip/counterpoint-agent-studio`
(1b8df7bc), `wip/piano-roll` (cef34177), `wip/rhythm-generator` (f08c51fe),
`wip/ui-cleanup` (1012a29e). Ten branches were already level and needed no merge
(chant-studio, clap-host, composition-init-dialog, cursor-chord-display,
droplist-control, hindemith-harmonic-analysis, palestrina-statistics, row-studio,
scala-tuning, sketch). All fifteen were then brought level with the merged trunk
and pushed.

**The encoding half went exactly as this issue predicted.** The palette merge
brought the 35 repaired files in; the other branches' tracker edits, written
against their trees' damaged copies, conflicted with repaired lines in three
places in `ISSUES.md` (ctp's ISS-206 and ISS-209 insertions and rhythm's ISS-207
insertion each sat against a repaired heading of the entry below) — resolved
each time by keeping the inbound entry and the repaired heading. After all five
folds, `Tools\repair-encoding.ps1 -Apply` on the trunk found ONE file still
damaged: `ISSUES_RESOLVED.md`, 12 mojibake runs, all inside the ISS-185 text the
rhythm thread had moved there from its unrepaired tree (commit bfdadb18 repaired
it). Verified all three ways: the second pass reports the whole repository clean
— "every tracked text file is valid, singly-encoded UTF-8" — the file decodes as
strict UTF-8, and the repair's insertions equal its deletions (12 = 12).

**What the merge carried besides the repair:** D254 and its first amendment (a
cell is limited by event count — ISS-185 closed, the suite's two standing reds
healed), D255, D256 (ISS-207 opened for the lost write caret), D257, D258, D259,
D260, D261 and its first amendment, D262, C72 and its two amendments, C73
(ISS-151 closed — the C.F. Freedom slider replaced by the Subject source drop
list), C74, ISS-206 opened, ISS-208 opened and closed on its own thread, ISS-209
opened.

**One label collision, resolved in the losing tree before merging.** The rhythm
thread (12:45) and the piano-roll thread (21:49) both coined `0ek` on 2026-08-28;
rhythm coined it first and cites it from two commit bodies against one, so rhythm
kept `0ek` and piano-roll's D259 row was renumbered to `0eq` in its own tree
(commit d8f8887d) before the merge. Labels now run through `0eq` (`0el`–`0eo`
ctp's, `0ep` ui-cleanup's), no duplicates on the merged trunk.

**Number audit before and after: no collisions.** Next free **D263 / ISS-211**.

**Build and suite on the merged trunk:** build 0 errors (765 warnings, all
pre-existing). Suite **3,349 passed, 0 failed — the first fully green merged
suite since the thirty-seventh merge**; the two ISS-185 guards run green under
D254's rewrite (`TheLibraryHoldsFortyNineCells_EachNamedOnce`, and the event-count
bound in `EveryCellIsShort_AndItsLengthsAreReal`).

### ISS-001 — `BeatsBetween` hardcodes 4 beats per measure — ✅ CLOSED 2026-10-18: the curve now measures by the composition's own meters, on his report of a kink at a bar line
**Closed:** his report, in the First's tempo lane: "if I have a control point on
either side of a bar line and I move one of the control points, the line has a a sharp
angle at the measure bar, moving up or down to the level in the previous measure, as if
there were another control very near, or at the measure bar even though there is none."
That is this issue in a 2/2 stretch: the line's progress between two control points
jumped at every bar line because the curve counted four beats to a measure of two. Fixed
at the root the same day: `PiecewiseCurve.TimeRuler` (a position's time in quarter notes)
is attached by `Composition.AttachTimeRuler` whenever a curve is registered or read
(`SetFunctionCurve`, `TryGetFunctionCurve`, `GetFunctionCurves`), using
`Composition.QuarterNoteTimeOf`, which follows every measure's own meter and continues at
the last measure's meter past the end, where a curve's domain ends. `BeatsBetween` uses
the ruler when there is one and the old count only for a curve outside any composition.
The detector `ChannelSetHost.WarnIfCurveCrossesMeterChange` and its warning (a system
MessageBox since 2026-05-28, an Inspector line for a few hours on 2026-10-18) are removed.
Five tests in `PiecewiseCurveMeterTests`. The original entry follows verbatim.

### ISS-001 — `BeatsBetween` hardcodes 4 beats per measure (detected, not fixed)
**Status:** 🟡 In Progress (warn-only — 2026-05-28; since 2026-10-18 the warning is ONE
Inspector log line per curve, category FunctionCurve, no longer a system MessageBox — his
report on opening Beethoven's First: "Does not appear to be one of our message boxes, and
its content cannot be copied")
**Priority:** Low
**Files:** `Models/Curves/PiecewiseCurve.cs:187`, `Views/Controls/ChannelSetHost.xaml.cs` (`WarnIfCurveCrossesMeterChange`)

`PiecewiseCurve.BeatsBetween` multiplies measure distance by a hardcoded `4.0`. The error cancels inside any uniform-meter span (numerator and denominator of `u = BeatsBetween(a0, pos) / BeatsBetween(a0, a1)` both use the same wrong factor), so the bug only misrenders when a single curve segment's two adjacent anchors straddle a measure where `BeatsPerMeasure` changes. For chant work that scenario doesn't arise (chants are a-metric and the surrounding composition is uniform-meter), so a real fix is deferred.

A detector now lives in `ChannelSetHost.WarnIfCurveCrossesMeterChange`. It runs (a) after every `FunctionCurveChanged` Add/Update event and (b) for every curve bound to a lane at the end of `Rebuild()`. If it finds a segment crossing a meter change, it shows a `MessageBox` with the channel id, curve name, boundary measure, and the two `BeatsPerMeasure` values. Dedup is per `(channelId, curveName)` for the rebuild cycle so the dialog doesn't spam.

Workaround when warned: place an explicit anchor exactly at the meter-change boundary measure. With both segments confined to uniform-meter spans, the ratio cancels and the curve renders correctly. The originally-noted `TempoLane.ToScalarApprox` half is gone (TempoLane was deleted with ISS-004).

---

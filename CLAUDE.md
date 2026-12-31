# CLAUDE.md — Zylafaun project instructions

Standing instructions for any Claude session working in this repo. These are the
**stable** rules. Evolving session state (what's built, what's queued, ISS-* status)
lives in the per-machine memory system and in `ISSUES.md` — see the end of this file.

## Working with the user

- **Git — full service, no questions.** The user is git-ignorant by choice and wants
  to stay that way. When he says "save my work," "clean up," "push," do the whole
  thing: sensible commit grouping, accurate messages, push — no questions about
  branches/staging/messages. Report in plain words ("your work is saved and backed up
  to GitHub"). Commit-message quality is for future sessions, not for him.
- **Ergonomics.** Never ask the user to press key chords (Shift+F5, etc.).
  Do the action yourself via commands. Mis-hit keys and erroneous carriage returns
  are common in his typing. In any text-entry/prompt UI
  (in this app or elsewhere), only an explicit submit button should submit — a bare
  carriage return/Enter keystroke should not.
- **Literal language — no analogies or metaphors.** Use plain, literal word meanings; avoid
  figurative idioms and jargon ("write the code," not "cut"). In technical/design explanation
  especially, use NO analogy or metaphor of any kind — describe things by their literal general
  meaning or the actual data type/structure ("a list field holding the items," "a single
  ZySymbol that names the list"), never a comparison to an unrelated object. For this user,
  analogy/metaphor create uncertainty and waste his time
  instead of clarifying.
- **Explanation style that works for him (the positive model).** When explaining a concept or
  data model: if a question combines several ideas, separate them out explicitly before
  answering; describe each thing by its actual data type/structure and its literal role ("an
  integer code," "a readable name," "a list field," "a per-instance identifier"); enumerate the
  distinct cases as a plain list; use concrete examples from the real vocabulary; and close with
  a direct plain-language summary ("So, directly: …"). He confirmed this on 2026-07-12 as exactly
  the kind of language he needs.
- **Unique item IDs when a message holds more than one list** (his order 2026-08-16,
  REINFORCED 2026-08-18 after a session broke it in a work report). A message with one
  numbered list may use bare numbers. The moment a message holds a second list —
  whatever the categories — every list takes a per-list letter suffix (first list 1a,
  2a, 3a…; second list 1b, 2b…) so he can answer any item by its ID alone without
  restating context. No two items in one message may share an ID. This binds EVERY
  message without exception — work reports, summaries, question lists, LIMITATIONS
  lists. His words: "I want to be able to refer to numbers in your segmentations
  without having to provide context." When in doubt, suffix every list.
- **Scope discipline.** Do exactly what's asked. Build the container, don't fill its
  content/scope unasked — ask first.
- **"Not now" means FILE IT, at low priority** (his instruction 2026-08-10, given over
  ruling D137's deferred delete-an-authored-tag option). When he defers a piece of work
  — "not now", "later", "we'll do that sometime" — that is not a dismissal and not a
  LOOSE_ENDS row: open an **ISS-\* entry in `ISSUES.md` marked Priority: Low** in the
  same turn, holding what the work is, what its absence costs today, and what about it
  is still his to decide. Track it in ONE place: if a LOOSE_ENDS row already covers it,
  replace the row with a pointer to the issue so the two texts cannot drift apart.
- **Limitations are stated up front, and structural simplifications are HIS decisions**
  (his order 2026-08-07, after the florid engine's rhythm-before-pitch structure reached
  him only when a failure exposed it — the mechanism had been described, its consequence
  never stated). Two duties: (1) any plan he is asked to approve carries an explicit
  LIMITATIONS list — what it cannot do, what it changes irreversibly (seed outputs,
  baselines, stored auditions), what it leaves unrepaired, and what is unknowable until
  measured; (2) wherever a build embeds a simplification of the musical practice being
  modeled — anything the practice does jointly that the build does in stages, anything
  the build fixes that the practice chooses freely — that simplification is named to him
  as a decision BEFORE building. His words: "I do seem to need to be more involved in
  development at this level than you were allowing."
- **Data-model design is done WITH him, not merely approved by him** (his order
  2026-08-09, made during the note-role/provenance design; ruling D124). When work
  involves choosing the shape of data — how it is represented, attached, referenced,
  owned, or persisted — bring him the design question with the alternatives and their
  tradeoffs while the design is still open; do not arrive with one finished design to
  approve. The note-role design is the worked example: the session proposed a role
  table keyed by note ID; his counter-proposals (a fixed-size record whose payload
  fields are recast per describing vocabulary; a provenance pointer into source
  material copied into and FROZEN inside the composition, replacing all role
  duplication) were better on every axis examined — the freeze turned fragile ID
  references into stable integer indices and removed the staleness problem for the
  whole source layer. His words: "This is exactly why I need to be involved at this
  level of design."
- **No unasked explanatory text in the UI** (ruled 2026-07-28, extended same day). Do not
  add hint lines, "no items yet" placeholders, instructional captions, or any other prose
  to a surface because it seems helpful. He finds them an annoyance and did not ask for
  them. **There are exactly TWO places help may live** (his words, 2026-07-28: "that's
  where all help should go other than on tool tips"): the **help pages** under
  `Help/Content` — including the `ElementExplanation` text the drop-bar "?" assembles into
  its control list — and **tooltips** on a control. Nowhere else, and never as standing
  text on a surface. If a surface genuinely needs a line of text, ask first. The rule is **retroactive**
  — remove every such line you find, without waiting to be pointed at each one — and
  removing the text is not enough: **the space that held it goes too** (its container, its
  margins, the row it sat in), so that nothing else in the window moves. A blank lane
  where the text used to be is still a defect. Carry what the line said into the help
  page in the same commit.
- **Questions ending in "?"** want discussion/explanation, NOT code.
- **Musicological precision.** The user is musicologically literate. Reserve "tonal"
  for functional-harmonic behavior (leading tone, dominant-tonic polarity). Modal-
  diatonic output with arch contour / B♭ color is NOT tonal. Terminological looseness
  reads as a credibility error.

## Build & run

- **NEVER close a running Zylafaun instance — not even this folder's own** (D93
  amendment, his order 2026-08-12, retiring the kill-before-build step and its
  2026-08-02 same-folder scoping). He runs many sessions at once, each raising
  instances of the app, and cannot tell which is which — no session may take one
  down on its own judgment. Closing instances is HIS, always. The same applies to
  the "Visual Studio Debug Adapter for .NET" the VS Code C# extension leaves
  running: name it, don't kill it.
  - A build in a folder whose exe is running fails on the copy lock
    (`MSB3027`/`MSB3021` — the C# compiled but the fresh binary never landed, so
    the running exe is STALE). Do NOT kill the named PID. Report which instance
    holds the lock (`Get-Process Zylafaun | Select-Object Id, StartTime, Path`
    names each one's folder and start time), say the build needs it closed, and
    wait for his word.
  - Launching a NEW instance is still fine — it never disturbs a running one.
- **A copy a session starts to check its own work is a TEST COPY: start it with
  `--test-copy`** (ruling D417, his order 2026-10-30, after test windows covered the tabs he
  was working in). A test copy never takes the keyboard: its main window opens unactivated
  and unmaximized (filling the main screen's work area), never brings itself to the front,
  and any moment one of its windows does get the keyboard it is handed straight back
  (`Diagnostics/TestCopyKeyboardGuard.cs`). `--open "path"` makes it open a composition or
  MIDI file once loaded, so a check can run on a piece — never type into a test copy's Open
  dialog (simulated keys go to whatever window has the keyboard, his included). He has two
  screens and no spare: a test copy opens on the left (main) one; VS Code with his tabs is on
  the right. Keep visible runs short. The build HE runs is launched without the switch.
- **Stale-binary corollary.** When a reported UI behavior contradicts HEAD, suspect a
  stale running instance first — "try relaunching the latest build" before code-
  spelunking.
- **A test that composes several pieces composes them side by side** (ruling D619, his
  words 2026-12-31: "multiple cores should be used whenever available"):
  `SideBySide.Compose(items, compose)` in `Tests/Zylafaun.Tests/SideBySide.cs`, never a loop
  over the seeds. A switch the test sets in the composing code is `[ThreadStatic]` and is set
  inside `compose`. A whole suite cannot end before its longest test does. The development
  build is optimized (`<Optimize>true</Optimize>` in `Zylafaun.csproj`); leave it so.
- **WPF markup corruption** (`CS2001 …g.cs not found` / phantom `_wpftmp.csproj`):
  `dotnet build-server shutdown`, delete `obj`, rebuild `-m:1`. Confirm success by the
  `Zylafaun.dll` timestamp in `bin\Debug\net10.0-windows`, not just "Build succeeded".
- **Launch detached**, not as a tracked background task:
  `Start-Process "...\bin\Debug\net10.0-windows\Zylafaun.exe" -PassThru`. A killed
  `dotnet run` host orphans the WPF window (lingers in taskbar, won't paint).
  `startup-log.txt` (in the app base dir) is the ground-truth forensic record for any
  "won't show / crashed" report — read it first.

## Which folder, which branch, which thread

Each long-running thread has one folder and one branch, and commits **only** there.
The marker file at the top of each folder (`SKETCH-TREE.md`, `PIANO-ROLL-TREE.md`,
`COUNTERPOINT-TREE.md`, …) names the thread that owns it. **A session's home folder
does not by itself decide which thread the session is** — see "A tabbed session binds
to its thread" at the end of this section.

| Folder | Branch | Thread |
|---|---|---|
| `E:\ZylaphonX\Zylafaun` (trunk) | `master` | no thread — merges only |
| `E:\ZylaphonX\Branches\Zylafaun-sketch` | `wip/sketch` | the sketch surface (restored 2026-08-12) |
| `E:\ZylaphonX\Branches\Zylafaun-piano-roll` | `wip/piano-roll` | the piano roll (own folder since 2026-08-12) |
| `E:\ZylaphonX\Zylafaun-ctp` | `wip/counterpoint-agent-studio` | Counterpoint Agent Studio (the Harmonic Flow Analysis window left it for its own thread 2026-11-19) |
| `E:\ZylaphonX\Branches\Zylafaun-hindemith` | `wip/hindemith-harmonic-analysis` | the Hindemith harmonic analyzer |
| `E:\ZylaphonX\Branches\Zylafaun-serial` | `wip/row-studio` | the 12-tone Row Studio |
| `E:\ZylaphonX\Branches\Zylafaun-rhythm` | `wip/rhythm-generator` | the Rhythm Studio rhythm generator |
| `E:\ZylaphonX\Branches\Zylafaun-dialog-fade` | `wip/droplist-control` | the house DropList (since 2026-08-01) |
| `E:\ZylaphonX\Branches\Zylafaun-cursor-chord` | `wip/cursor-chord-display` | the chord-at-the-cursor readout (since 2026-08-02) |
| `E:\ZylaphonX\Branches\Zylafaun-palestrina` | `wip/palestrina-statistics` | statistical analysis of the Palestrina corpus (since 2026-08-07) |
| `E:\ZylaphonX\Branches\Zylafaun-scala` | `wip/scala-tuning` | Scala tuning files (`.scl`/`.kbm`) into FluidSynth (since 2026-08-10) |
| `E:\ZylaphonX\Branches\Zylafaun-comp-init` | `wip/composition-init-dialog` | the Composition Initialization window (since 2026-08-11) |
| `E:\ZylaphonX\Branches\Zylafaun-chant` | `wip/chant-studio` | the REBUILD of the Diatonic Modal Monophony (chant) Studio (since 2026-08-22) |
| `E:\ZylaphonX\Branches\Zylafaun-clap` | `wip/clap-host` | plugins inside the program: CLAP plugin hosting — Surge XT + per-note aftertouch (ISS-077/D238, since 2026-08-25), and a VST3 instrument plugin as a playback output (D611/ISS-280, since 2026-12-30) |
| `E:\ZylaphonX\Branches\Zylafaun-palette` | `wip/asset-palette-manager` | the Asset Palette Manager / palette creation dialog (RULINGS §A10, ISS-107, since 2026-08-27) |
| `E:\ZylaphonX\Branches\Zylafaun-ui-cleanup` | `wip/ui-cleanup` | minor UI cleanup across existing windows and controls (since 2026-08-28; the 2026-08-03 branch of the same name was merged and deleted 2026-08-16 — this is a fresh tree) |
| `E:\ZylaphonX\Branches\Zylafaun-zysymbols` | `wip/zysymbols` | the user's edits to the ZySymbol vocabulary file, `Models\ZySymbol.cs` (since 2026-09-07) |
| `E:\ZylaphonX\Branches\Zylafaun-alphatab` | `wip/alphatab-integration` | the alphaTab notation-window integration (since 2026-09-08; previously built on `wip/sketch`, moved out after the 54th merge) |
| `E:\ZylaphonX\Branches\Zylafaun-midi-io` | `wip/midi-io` | MIDI input and output — `Services/Midi/`, ISS-222/223/224 (since 2026-10-03; MIDI out and in were commissioned on the piano-roll thread 2026-09-04, D281, and move here) |
| `E:\ZylaphonX\Branches\Zylafaun-note-length-lookup` | `wip/note-length-lookup` | the cost of making a note: the written-value lookup in `Models\Duration.cs` that built and discarded up to 48 candidates per note (since 2026-11-03) |
| `E:\ZylaphonX\Branches\Zylafaun-navigator` | `wip/navigator` | the Navigator — the 3-D deep-structure view, `Views\DeepStructureControl.xaml` and what draws and drives it (since 2026-11-11) |
| `E:\ZylaphonX\Branches\Zylafaun-harmonic-flow` | `wip/harmonic-flow` | the Harmonic Flow Analysis window — `Views\Dialogs\HarmonicCogencyWindow.xaml`, `Services\Analysis\Cogency\` and the corpus battery behind it (since 2026-11-19; until then on the counterpoint thread, which keeps the Counterpoint Agent Studio) |
| `E:\ZylaphonX\Branches\Zylafaun-blackboard` | `wip/blackboard` | the blackboard and its inference engine: the coordinator, the Shared Attribute Store, recognition by declared symbols, the sheaf tree built through the blackboard (since 2026-11-20; its first rulings, D534 and D535, were recorded on the Composition Initialization thread) |
| `E:\ZylaphonX\Branches\Zylafaun-byzantine` | `wip/byzantine-chant-studio` | the Byzantine chant generator and the Byzantine side of the monophony studio — `Services\Generators\ByzantineChant\`; its formula library is private and lives outside every tree, in `E:\ZylaphonX\Corpora\Byzantine` (since 2026-12-14) |
| `E:\ZylaphonX\Branches\Zylafaun-lassus` | `wip/lassus` | the style of Orlando di Lassus for the counterpoint generator: his own values in the style library, and measuring his scores beside Palestrina's; the scores and measurements stay outside every tree, in `E:\ZylaphonX\ZylafaunResearchMaterial` (since 2026-12-22) |
| `E:\ZylaphonX\Branches\Zylafaun-gesualdo` | `wip/gesualdo` | the style of Carlo Gesualdo for the counterpoint generator: his own values in the style library, and measuring his encoded scores; the scores, the studies and the measurements stay outside every tree, in `E:\ZylaphonX\ZylafaunResearchMaterial` (since 2026-12-24) |
| `E:\ZylaphonX\Branches\Zylafaun-more-voices` | `wip/more-voices` | more than four staves and more than four voices: the names and clefs of the fifth staff and those after it, and the counterpoint generator in five and six voices (their ranges, values, cadences, and the measuring behind them); the plan stands outside every tree, in `E:\ZylaphonX\ZylafaunResearchMaterial\reports\More than four voices` (since 2026-12-27) |
| `E:\ZylaphonX\Branches\Zylafaun-organum` | `wip/organum` | the counterpoint generator's styles before late Renaissance polyphony, begun with early organum: their rules from the treatises, their values, and measuring the music; editions and measurements stay outside every tree, in `E:\ZylaphonX\ZylafaunResearchMaterial` (since 2026-12-27) |
| `E:\ZylaphonX\Branches\Zylafaun-lully` | `wip/lully` | the style of Jean-Baptiste Lully: his own values, and measuring his encoded scores; the scores, the studies and the measurements stay outside every tree, in `E:\ZylaphonX\ZylafaunResearchMaterial` (since 2026-12-29) |
| `E:\ZylaphonX\Branches\Zylafaun-synful-orchestra` | `wip/synful-orchestra` | SynfulOrchestra, Synful's free orchestra plug-in: installing it from its maker's website, and later playing it from Zylafaun; nothing of Synful's is in git or shipped (since 2026-12-30) |
| `E:\ZylaphonX\Branches\Zylafaun-test-speed` | `wip/test-speed` | how long the test suite and the builds take: the optimized development build, tests that compose side by side, the parts of the suite; and the store of settings.json (D619, since 2026-12-31) |

Since 2026-07-31 the main folder `E:\ZylaphonX\Zylafaun` is the TRUNK: checked out
on `master`, it receives the periodic merges and hosts no thread. No session commits
in the trunk folder.

**Thread folders live under `E:\ZylaphonX\Branches` since 2026-10-03** (his order: put
the branch folders inside another folder, leaving the trunk at the top level). They
were moved with `git worktree move`, so git knows where each one is; `git worktree
list` is the ground truth if this table and the disk ever disagree. **One folder did
not move: `E:\ZylaphonX\Zylafaun-ctp`**, held open that evening by a running session.
To finish, with no session or app standing in it:
`git -C E:\ZylaphonX\Zylafaun worktree move E:\ZylaphonX\Zylafaun-ctp E:\ZylaphonX\Branches\Zylafaun-ctp`,
then correct its row above and its `"path"` in `E:\ZylaphonX\Zylaphon.code-workspace`,
and delete this sentence. Paths in older design documents and handoffs still read
`E:\ZylaphonX\Zylafaun-<name>`; they are records and were left as written.

**The sketch and the piano roll are two threads with two folders and two branches, as
of 2026-08-12** (his order: "they should each have their own branch. I need to work on
both the piano roll and the sketch at the same time without collision"). Between
2026-08-05 and that date they shared `Zylafaun-sketch`: the folder was put on
`wip/piano-roll` and the sketch thread was left with no worktree. He called that "a
terrible accident." The separation now stands as:

- `E:\ZylaphonX\Branches\Zylafaun-sketch` on `wip/sketch` — sketch-surface work only.
- `E:\ZylaphonX\Branches\Zylafaun-piano-roll` on `wip/piano-roll` — piano-roll work only.

**`wip/sketch` is no longer fast-forwarded by name.** While it had no worktree it was
kept level with the trunk at each merge (`git branch -f wip/sketch master`). It now
carries its own commits, so forcing it would destroy work. Merge it like any other
thread branch.

- **Palestrina work is split across two folders, by kind.** MEASURING the corpus —
  running the external analyzers, writing numbers into
  `Design, etc\PALESTRINA_*.md`, ISS-093 and ISS-135 measurement — is the
  `Zylafaun-palestrina` thread. WIRING those numbers into the counterpoint engine
  (the C25 ruling series, style presets, profile blocks) is the `Zylafaun-ctp`
  thread. Measured numbers reach the engine at the next full merge. Neither folder
  does the other's half; if a session is asked for both, say so and split it.
  From 2026-10-24 to 2026-10-25 a THIRD Palestrina folder, `Zylafaun-corpus-enlargement`
  on `wip/corpus-enlargement`, held the remainder of ISS-161 (the pooling evidence, the
  MIDI reader's normalization on read, the re-run after it, the record corrections). Its
  work is on master since the 2026-10-24 afternoon full merge; the folder and branch were
  retired at his word after the 2026-10-25 morning full merge. Its ignored data (the kern
  Masses, the curated MIDI, the 2005 licence) were identical copies of the palestrina
  folder's, and its `CORPUS-ENLARGEMENT-TREE.md` was kept there.
- **Harmonic-analyzer work starts in `Zylafaun-hindemith`.** Between 2026-07-26 and
  2026-07-30 the analyzer thread ran in the main folder instead and its commits
  (ISS-126, rulings D48/D49/D50.2, the stacked-pair reading, HarmonicIdiomContext)
  landed on `wip/sketch`, while its own branch stood still. The user named this himself
  ("I should have set that on its own branch"). If an analyzer session is open in the
  main folder, say so and move it before editing.
- **Check the branch before every commit** (`git status -sb`). Two threads once shared
  the main folder and the checkout flipped mid-turn, so commits landed under the wrong
  name. A wrong-branch commit is recoverable; noticing it later is the expensive part.
- **Only one branch can be checked out at a time in a folder** — so a folder holding two
  threads collects both threads' commits under whichever name is checked out. One thread
  per folder is the cure; the periodic full merge is the repair.
- `master` is the trunk: it receives merges and is committed to directly by nobody.
  Retired names are deleted once their content is contained in the trunk
  (`wip/tempo-function-channels`, 2026-07-30; `handMelody`, 2026-07-28).

### Setting up a new thread (written 2026-10-03, from the `wip/midi-io` setup)

When he orders a new thread, do all of this in one go, from the trunk folder by
`git -C` (nothing is checked out or committed in the trunk itself):

1. **Check first** that neither the branch name nor the folder exists
   (`git branch -a --list`, and look in `E:\ZylaphonX\Branches`).
2. **Create the branch and its folder together, off `master`:**
   `git -C E:\ZylaphonX\Zylafaun worktree add -b wip/<name> E:\ZylaphonX\Branches\Zylafaun-<name> master`.
3. **Write the marker file** `<NAME>-TREE.md` at the top of the new folder: folder,
   branch, the date and the `master` commit it was cut from, his order in his words,
   and what the thread owns. It is gitignored (`/*-TREE.md`) and stays local.
4. **Add the row** to the folder / branch / thread table above, in the NEW folder's
   `CLAUDE.md`, and commit it there (`git status -sb` first). It reaches the trunk and
   the other folders at the next full merge — until then a session started elsewhere
   does not see the row, so the thread must be named to it.
5. **Push with tracking:** `git push -u origin wip/<name>`.
6. **Build once** in the new folder (`dotnet build Zylafaun.csproj`) and check that
   `bin\Debug\net10.0-windows\build-branch.txt` holds the new branch name.
7. **Add the folder** to `E:\ZylaphonX\Zylaphon.code-workspace` under `"folders"`
   (its `"path"` is relative: `Branches/Zylafaun-<name>`).

**No window colors and no tree-switcher entry.** He stopped using the tree-switcher
buttons ("seemed to keep breaking") and is oriented by the branch name in the VS Code
window title instead, which follows the name of the active Claude tab. So his first
message in the thread's new session should name the branch; nothing is set up for it.

### A tabbed session binds to its thread (settled 2026-08-17)

The user works in ONE VS Code window holding several Claude tabs at the same time, each
tab a different thread on a different branch. This is how he works and it is not to be
argued with.

- **A tab's home folder does NOT identify its thread.** The window is opened on
  `E:\ZylaphonX\Zylaphon.code-workspace`, whose first listed folder is
  `Zylafaun-sketch`, and a tab created in that window is rooted there whatever thread
  the user means it to be. The Claude Code VS Code extension offers no setting for a
  session's working directory and no way to change it once the tab exists (checked
  against extension version 2.1.233 on 2026-08-17). So a session cannot work out its
  own thread from where it is running.
- **Binding procedure, in order:**
  1. If the user's first message names a thread, or names work that plainly belongs to
     one (the piano roll window, the Row Studio, the Palestrina corpus), bind to that
     thread at once. Do not ask.
  2. Otherwise, if the home folder carries a `*-TREE.md` marker file, take that thread,
     say so in one line, and start. The user corrects it if it is wrong.
  3. The user may re-bind the tab at any time, including mid-session. Re-bind, say so
     in one line, and carry on.
- **Confirm the binding in ONE line — folder, branch, head commit — and get to work.**
  Do not recite the mechanism, do not lay out the alternatives, do not explain why the
  home folder is not the thread. That explanation was given in full on 2026-08-17 and
  the user does not want it again. His words: "I hopefully don't have to go round and
  round with you every time I open a new tab in the morning."
- **Once bound, MOVE the session into that thread's tree — do not reach across folders.**
  Call `EnterWorktree` with `path` set to the thread's folder from the table above. Every
  tree in the table is already registered in `git worktree list`, so entering one is
  permitted, creates nothing, and checks nothing out. The session's working directory
  becomes that tree: bare `git` commands, relative paths, `ISSUES.md`, `LOOSE_ENDS.md`,
  `RULINGS.md`, and the design documents are then the right thread's automatically.
  Verify once with `git rev-parse --show-toplevel` and `git status -sb`, then work
  normally.
  - **Reaching across folders by absolute path and `git -C` is the WORKAROUND, not the
    method.** It leaves the session's own working directory pointed at another thread,
    which is how commits have landed under the wrong branch name before. Use it only if
    `EnterWorktree` is unavailable.
  - **Never `git checkout` another thread's branch in the folder the tab started in.**
    Git allows one branch in one worktree only, and forcing it strands the launch
    folder's own thread — that is how the sketch thread lost its worktree on 2026-08-12,
    which he called "a terrible accident."
  - The move lasts for the session only. A tab opened tomorrow in the launch folder is
    unbound again and re-binds by the procedure above. That is expected.
  - **One thing does not follow the session: F5.** The VS Code window's F5 target follows
    the WINDOW's active tree, which every tab shares (it was moved by the tree-switcher
    buttons at the far left of the status bar, which he no longer uses). Build and launch the app by its full path from the bound tree instead of
    assuming F5 points at it.
- **The arrangement is settled; do not reopen it.** On 2026-08-17 the alternatives were
  put to him — one VS Code window per tree, or sessions hosted in the integrated terminal
  — and he kept the arrangement he has: one window, several tabs, each moved into its own
  tree. Do not propose changing his window arrangement.

## Architecture invariants

- **Tree orientation (do not invert).** The composition/Navigator tree has the **root at
  the BOTTOM (abstract — the whole composition), leaves/surface at the TOP (concrete —
  the note surface), and it grows UPWARD.** So a division's **children/grandchildren are
  ABOVE it, toward the surface**; its **ancestors are BELOW it, toward the root**. This
  is the *generative-grammar* direction: derivation runs from the abstract division (lower)
  up into its concrete descendants — a parent constrains what its children may become.
  I have repeatedly inverted this; do not. When something "inherits down the branch" it
  propagates **upward** (root → leaves); an override set at a division reaches everything
  **above** it in that branch. "Nearest ancestor" means nearest **downward** (toward the
  root). The tree is **general multi-voice** (lateral sub-trees per independently-evolving
  voice), not Gregorian-monophony-only.
  - **Never write a bare "up", "down", "top-down" or "bottom-up" for a direction in the
    tree; write "toward the root" and "toward the surface".** The habit that inverts it
    is the common computing picture, with the root at the top. On 2026-11-20 a session
    described the blackboard building the tree as "goals flow down, music flows up"
    (meaning root → surface) and had to correct a ruling's words (D535); he: "The
    direction of the tree mistake is one you constantly make." His own "from the bottom
    up" means from the root toward the surface. **This file is not loaded in his tabs**
    (they open in the user-profile folder), so the memory index carries the same rule.
  - **This is a screen-space invariant, not only a conceptual one.** In every rendering,
    diagram, and description the **root sits at the bottom of the screen** and the
    **leaves at the top** — the base from which it grows. The user looks *up* from the
    root toward the growing surface: she sees leaves at the top, root at the bottom.
    Honor this in **language and in construction** alike — never draw, lay out, or
    describe the root at the top or the surface at the bottom.
- **Rhythm assignment is an override placeable at any level; the root is its maximal
  scope.** An assigned/given rhythm is an override the user may place at **any division**
  while building or editing the tree by hand. Its scope is that division's subtree —
  everything **above** it toward the surface — and a nearer assignment higher up
  re-overrides within its own region. At the root it governs the whole composition; that
  is just the largest scope, not the only allowed one. Realization *begins* from the
  assigned rhythm **within its scope**; only *derived* rhythm (no assignment governing a
  point) is a downstream surface consequence. The user can add, change, or remove these
  assignments at any time, on complete or partial trees — including deleting and replacing
  a branch — and incomplete trees stay saveable. Do not describe periodicity/rhythm
  generically as a "surface" fact — where a rhythm is assigned, that inverts the
  generative order.
- **Build nothing the system cannot drive** (ruling D78, 2026-08-01). Automatic
  composing is NOT being built and is not to be built unasked — the user said
  plainly it is not his objective and does not interest him. What binds is the
  SHAPE of what is built: any operation of consequence lives in the model or a
  service, taking its arguments explicitly, and the view calls it. The view keeps
  only what is genuinely presentation — the pointer gesture, the drawing, the
  notification. The test for a new piece of work: **could a caller with no window
  do this?** An operation reachable only by clicking is a dead end the day the
  system reaches for it. This is a rule about placement, not a demand for a
  scripting surface or an automation API; neither is asked for.
- **Generative inversion (generate, don't analyze).** Our trees are *chunk-skinned* (the
  concrete chunks are the skin at the surface), but the process is run **backwards** from
  the analytical tradition. Analytical reduction (Schenker, GTTM time-span/prolongation)
  starts from the finished surface chunks and reduces toward a background; we keep the same
  chunk-skinned shape but drive it **root → surface to GENERATE**. The substrate is
  **idiom-neutral** — it produces output in any idiom, tonal or not — so the tree never
  confers tonality (keep "tonal" reserved for functional-harmonic behavior).

## Code conventions

- **Diagnostics → Inspector log.** Anything that would otherwise land in the system debug
  console (`Debug.WriteLine`), a terminal, or another out-of-sight sink should instead go to
  the Inspector log via `TraceLogger.LogInspectorEvent("Category", "message")`
  (`Services/Infrastructure/StochasticChant/Core/TraceLogger.cs`), so the user can watch what
  is happening live and copy/paste lines. This is about keeping diagnostics **visible**, not a
  blanket ban on dialogs — a genuine user-facing message or confirmation can still be a dialog
  (a DialogLite). The point: never let diagnostic output disappear where he cannot see it. Keep
  logged lines concise (one tidy line per event, not a verbose per-step dump).
- **Dialogs are DialogLite** unless the user specifies otherwise. DialogLite windows
  carry a question-mark button in their lane; a help "?" gives a dialog-function
  overview with a standard tooltip.
- **Message boxes are ours, never Windows'** (ruling D427 second amendment, his order
  2026-11-19: "convert all the Windows message boxes to ours"). Show a message with
  `MessageBoxLite` (`Show`, `ShowConfirmOverride`, `ShowChoices`), or with
  `HouseMessageBox.Show(...)`, which takes the Windows message box's argument lists and
  returns its `MessageBoxResult`. Never call `MessageBox.Show`; `HouseMessageBoxTests`
  fails when a program file does. Our boxes are topmost (D427 first amendment).
- **Every control gets a tooltip, written in the operating style** (his order
  2026-08-03, after the 12 Tone Studio's Save button cost him a long debugging
  session — its old tooltip said what the button did but not what it acted on, so
  he clicked Save with nothing highlighted in the Trial Rows list and the button
  silently did nothing). A tooltip states, in this order:
  1. **What the control acts on**, naming the surface literally as it is labeled on
     screen ("the entry highlighted in the Trial Rows list above"), and where it
     could be mistaken, what it does NOT act on ("NOT the row shown in the roll at
     the left").
  2. **The precondition, and what happens when it is not met** — spelled out, not
     implied: "an entry must be highlighted there or this button does nothing."
  3. **The result and where it lands** — which list, which panel, which store — plus
     what is deliberately left untouched when that is a live worry ("rows already
     saved to the assets are not touched").
  Literal language throughout, per the house rule: no analogy, no metaphor, and the
  actual on-screen names of surfaces rather than descriptions of them. This applies
  to every new control and to any control whose behavior changes; the 12 Tone
  Studio's dialog (`TwelveToneRowDialog.xaml`) is the worked example. A tooltip is
  one of the only TWO places help may live (the other is the help pages) — it is
  not covered by the ban on unasked explanatory text, which forbids standing prose
  on a surface, not tooltips.
  **Content is for the USER of the surface, never the implementation record**
  (ruling D291, his order 2026-09-06: "this lack of usable information" is "a
  common problem"). Where a record is carried or stored, which mechanism wrote
  it, what internal structure it is distinct from — none of that is tooltip or
  help-card material unless it changes what the user can see or do. A card on a
  surface that PRESENTS named entries or values is organized as one **bold,
  left-justified heading per entry** — the entry's exact on-screen name — with
  a brief description of the DISPLAYED VALUE indented under each (D292):
  `HelpCardWindow` renders `**...**` spans bold, `[words](glossary:file-name)` as a
  link to that Glossary entry (D567 first amendment), and a line with two leading
  spaces indented, for exactly this. Where the surface's entries vary with its
  content, the card is CONTEXT-SPECIFIC: the code that fills the surface also
  gives the card its parts with `HelpCard.SetParts` (the next rule) and an
  explicit `SuppressionKey`. The Annotations tab in
  `EventPropertiesDialog.xaml`/`.xaml.cs` is the worked example: its words stand in
  `event-annotations-cards.md`, and `HelpCardPart.AsEntry` gives the form. Before finishing any card, apply the test: every sentence either
  tells the user what something on the surface means, or what she can do, or
  what will happen — a sentence doing none of those is deleted.
  **A card is short** (D291 first amendment, his notes of 2026-12-06 on the
  palette's help card: "these cards are for the user. They are not for
  developers ... These help. cards are not to be treatises"; "Do not make these
  cards ponderous with information a person should be expected to have"): a few
  short sentences, or a short list. Nothing any computer user knows (clicking,
  Ctrl+click and Shift+click selection, Escape, typing to shorten a list),
  nothing on how the program does its work, nothing the user can already see.
  Nothing on what the user will see happen when using the control (D291 second
  amendment, his words 2026-12-07: "Find that out from themselves when they do
  it"): no frames, greying out, controls enabled or hidden, captions changing,
  messages or questions that will come. "Succinct and directly to the point. If
  the user has to read multiple cards to get the full picture, that's fine"
  (his note on the Name card, D538 first amendment). No code names and no word
  on why the code names a thing as it does, in cards, help pages or the
  Glossary ("That's not the user's concern", 2026-12-07).
- **A tooltip longer than 12 words is a help card, converted as you go**
  (his order 2026-08-06; the cards were named explanation tip cards until D292
  renamed them on 2026-09-06). The plain WPF `ToolTip=` single line does not hold
  the amount of text this project's controls need, so any tooltip over 12 words is
  authored instead as the house help card (D95): the attached properties
  `help:HelpCard.Title` and `help:HelpCard.Text` on the control, with
  `xmlns:help="clr-namespace:Zylafaun.Views.Help"` in the file. Setting the text
  turns that element's plain WPF tooltip off, so a converted control never shows
  both. Twelve words or fewer stays a plain `ToolTip=`.
  **The conversion is opportunistic, not a sweep:** whenever a session writes code
  in a dialog or window, it converts every over-12-word tooltip in that dialog or
  window in the same commit — not only the controls it came to change. Do not open
  files solely to convert them unless the user asks for a sweep. The card's text
  follows the same operating style as the tooltip rule above (what it acts on, the
  precondition and what happens when unmet, the result and where it lands), kept
  short as D291 first amendment orders (above) — `&#10;&#10;` separates paragraphs. `Views/PianoRollView.xaml`
  is the worked example.
- **Every help card is editable, and a session checks it in every window it works on**
  (his order 2026-12-19: "The style library's HelpCards aren't editable, and they need to
  be. That's something that needs to be checked every time a dialog is opened until we're
  sure everything is corrected on that front"). Editable means: the card shows its ✎
  button, and a saved edit is kept in a file of the project. A card authored in XAML is
  editable. A card whose words stand in the code is not (`HelpCard.SetText` from code):
  the edit could be kept nowhere. Never write a card that way. Put the words in a page
  under `Help/Content` whose name ends in `-cards.md`, each under a key, and give the
  control its card: `HelpPageCardWords.GiveCard(control, title, page, key)` for words under
  one key, or `HelpCard.SetParts(control, () => parts)` for a card put together from
  several, where `HelpCardPart.Written(words, save)` is a part he can edit and
  `HelpCardPart.Made(words)` one the program makes from what the window shows. A value of
  the window that stands in the words is written in braces, `{section}`, and given with
  the card. The Style Library window and the motivic tone row window are the worked
  examples (`StyleValueCardWords`, `motivic-tone-row-cards.md`). A card whose words change
  with what the window shows takes an explicit `SuppressionKey`.
  **Every card was converted by 2026-12-27** (D595 second amendment).
  `HelpCardsAreEditableTests` fails when a file puts a card's words in the code, and
  `HelpCardsMadeInTheCodeTests` when a card made there has no words or a page's entry is
  used by none; a window that gets its first such card is added to that test.
- **Drop-down bar help is required and must stay true.** Every `DropdownBar` shows a
  "?" at its right end (the button is part of the control and cannot be turned off)
  and MUST declare a `HelpTopic` naming a markdown file under `Help/Content` —
  `HelpCoverageTests` (Zylafaun.Tests) fails the build red otherwise. Clicking "?"
  shows the topic page plus a control list assembled live from the drawer's element
  tree: author `help:ElementExplanation.Label` / `.Text` attached properties on each
  control (or on its containing row/panel — an explanation covers everything inside
  the element it sits on). An interactive control with no explanation on itself or an
  ancestor renders a loud "no explanation written yet" bullet. **When changing a
  control inside a drawer, update its ElementExplanation text and the topic .md in
  the same commit.** `Tools\help-audit.ps1` lists topics whose control files changed
  after their help was last touched (re-read those); extend its `$ExtraTopicFiles`
  map when a drawer gains hosted content living in a new file. The audit runs at
  most ONCE per calendar day per tree (his order 2026-09-06; date stamp in the
  tree's own git directory): a same-day invocation prints one `SKIPPED` line and
  exits with the stamped run's exit code — pass `-Force` to run it again in full.
- **User notes in help files (`FOR-CLAUDE`).** During development the user edits help
  pages in the help window ("Edit this page") and leaves notes addressed to Claude:
  `<!-- FOR-CLAUDE: your note -->` (inserted by the "Insert note to Claude" button).
  The renderer never shows comments; `help-audit.ps1` reports pages holding notes as
  `NOTES` lines (exit 1). **Any session touching help — and every session at start,
  via the audit — must digest each note, correct the page text accordingly, and
  DELETE the note in the same commit.** The note is the user's correction directive
  and is authoritative over whatever a session previously wrote; his direct hand
  edits to the page text are equally authoritative.
- **Sliders are `ZySlider`** — the project's standard horizontal slider (black rail,
  teal fill, magenta terminating line + downward triangle thumb). Class:
  `Views/Controls/ZySlider.cs`; look defined by the implicit style in
  `Themes/Generic.xaml` (auto-applied app-wide via `ThemeInfo` in `AssemblyInfo.cs`, so
  no per-dialog resource merge). It is a drop-in `Slider` subclass — same `Value`,
  `Minimum`, `Maximum`, `TickFrequency`, `IsSnapToTickEnabled`, `ValueChanged`. Use
  `<controls:ZySlider .../>` (add `xmlns:controls="clr-namespace:Zylafaun.Views.Controls"`
  if the file lacks it) for every new slider in any dialog/DialogLite/control. Never
  drop a bare `<Slider>` into UI. The lone deliberate exception is the 3 `SlimSlider`-
  styled sliders in the 3D Navigator panel (`DeepStructureControl.xaml`), a bespoke thin
  variant. Note: WPF implicit styles match the exact type, so a `<Style TargetType="Slider">`
  in a dialog's resources does NOT apply to `ZySlider` — put shared setters on the
  ZySlider style in `Generic.xaml` instead. **Event handlers on a `ZySlider` MUST use
  attached-event syntax** — write `Slider.ValueChanged="Handler"`, NOT
  `ValueChanged="Handler"`. The WPF markup compiler will not resolve a routed event
  inherited from a framework base class on a same-assembly custom control; the plain form
  is silently dropped and re-emitted into BAML as a property, throwing at window load
  ("Failed to create a 'ValueChanged' from the text ..."). The `BaseType.Event=` attached
  form forces correct wiring.
- **Menus take the house menu look, and no window styles its own** (ruling D505,
  2026-11-14: "Menu headings and their menu items should have black backgrounds and
  white text. When they are highlighted, the text highlights with our highlight color.
  The background does not change."). `Styles/MenuStyles.xaml`, merged in `App.xaml`,
  holds implicit styles for `Menu`, `MenuItem`, `ContextMenu` and the menu separator:
  black plate, white text, no border round a dropped list or a context menu (D505
  first amendment), the highlighted item's TEXT in `ZySplitBorderHighlight` on an
  unchanged plate. Write a menu as a bare
  `<ContextMenu>` / `<MenuItem>` or `new ContextMenu()`, or build it with
  `DarkContextMenu.Create()` (the same look from its own template) — never give a menu
  or its items a `Background`, a `Foreground`, a style, a template or an
  `IsHighlighted` trigger in a window's own XAML; `HouseMenuLookTests` fails the build
  when one appears. A highlight is set on the item's label, never on the item's
  `Foreground`, which the items of its list inherit.
- **Backgrounds are `ZyWndBackground`** (ruling D16, 2026-07-20): the house background color for windows and controls is the
  `ZyWndBackground` brush (#FF2D2D30, `Styles/Colors.xaml`). New and reworked
  surfaces reference the resource, never the literal number. Existing windows keep
  their current backgrounds until reworked or a sweep is ordered.
- **Scroll bars are the house dark scroll bars, and only those** (ruling D554, his order
  2026-11-28: "Use our own dark mode scroll bars ... we should only use our custom
  scroll bars. Whenever you work on a WPF file that uses the standard scroll bars,
  replace them with our dark mode scroll bars"). The style is `DarkHalfWidthScrollBar`
  in `Styles/ScrollBarStyles.xaml` (merged in `App.xaml`): 8 pixels wide, dark. A
  window, dialog or control takes it with ONE line in its resources:
  `<Style TargetType="ScrollBar" BasedOn="{StaticResource DarkHalfWidthScrollBar}" />`.
  That implicit style reaches every scroll bar inside the element: those of a
  `ScrollViewer`, a `ListBox`, a `ListView`, a `TreeView`, a `DataGrid`, a scrolling
  `TextBox`, and of panels hosted in it. Never leave a standard (light, Windows-drawn)
  scroll bar in a file you work on. **A session that edits a window, dialog or control
  (its XAML or its code-behind) checks whether anything in it scrolls and whether its
  resources hold that line, and adds the line in the same commit if they do not.** Like
  the DropList conversion (D491), this is made as the work goes: files nobody is working
  on are not swept unless he orders a sweep. Say in the report which windows were given
  the dark scroll bars.
- **Every drop-down is a `DropList`** (D491 first amendment, 2026-11-20; his words:
  "all drop downs must be converted to our DropLists"). Never add a `ComboBox`, and
  never leave one in a file you touch, whatever its neighbours are; "it matches the
  combo boxes beside it" is not a reason. Say in your report how many are left.
- **One name everywhere** (D536, 2026-11-20). The name a thing has in the code is the
  name it has on screen and in a saved file (in a file, the same words in lower case
  with hyphens). Never map a code name to a hidden or a different name: no
  `JsonPropertyName` that keeps an older word in the file, no "legacy" ids read as if
  they were today's. The exceptions are his to name, one by one.
- **No keeping up with files he saved under an older form, until the program is
  public** (D537, 2026-11-20). When a change makes his saved files unreadable, write no
  compatibility path into the stores. A store reads today's form only; it never reads
  an older file as if it were today's, and never writes over one. Instead a message box
  warns him what he is about to do, with a count of the files and saved things
  affected (`Services/Serialization/OlderSavedNames`; the box is in `App.OnStartup`).
  This never means deleting or abandoning his files (D537 first amendment): before any
  file of his is deleted he is told, with the count, and his approval is had.
- **`ChevronComboBox` is no longer used for new combo boxes** (ruling D12,
  2026-07-18, amended by D491 on 2026-11-11): a keyed style in
  `Styles/ComboBoxStyles.xaml` (app-merged), applied per instance with
  `Style="{StaticResource ChevronComboBox}"` — one black rectangle, 1px gray border,
  the DropdownBar's animated twirly chevron. The combo boxes still carrying it are
  converted to `DropList` when their window is worked on (the rule below). Never apply
  it to a new combo box, and never author a new local combo template.
- **Combo boxes are `DropList`** — the house combo (rulings D35 and D80; D491 made it
  the only one): a `ComboBox` subclass in `Views/Controls/DropList.cs`, look defined by
  the default style in `Themes/Generic.xaml` (auto-applied app-wide like `ZySlider`,
  so no per-dialog resource merge and it reaches relocated drawer content). Use
  `<controls:DropList .../>`; it is a drop-in combo (ItemsSource, SelectedItem,
  SelectedValuePath, DisplayMemberPath, ItemTemplate, SelectionChanged all work).
  **Its behavior is the ruling, not a detail to re-tune:** the list opens on a CLICK
  on the box and on nothing else; the pointer entering or leaving the box does nothing
  (D80 amendment 7, 2026-11-06: "Let's require a click to get them to drop" — his
  reversal of amendment 4's open-on-entry of 2026-08-25, which took its leave-close
  with it). It closes on a pick or a click outside. The POINTER over any DropList is the plain
  arrow (D80 amendment 3, 2026-08-25): entering a drop list never changes the cursor —
  no hand, and no cursor carried by the surface under it; the style sets
  `Cursor="Arrow"` and the flavors inherit it.
  Presentation: black box, blank until something is selected, the entry under the
  cursor showing its text in `ZySplitBorderHighlight` on an unchanged black, as a menu
  item does (D80 amendment 8, 2026-11-14; it stood on a dim teal plate before), no
  keyboard path (it takes no focus and
  is no tab stop, so a bare Enter can never act on it). The open list has **no scroll
  bar and no height cap** — it is as long as it needs to be (D80 amendment; his "for
  now" is explicit, so do not reinstate a cap unasked). A list TOO LONG FOR THE
  SCREEN opens on groups instead (D80 amendment 9, 2026-11-25, his "1, submenus"):
  its items are `DropListSubmenu` groups, `SubmenuPickIsValue="True"`, and the entry
  picked in a group's submenu becomes `PickedEntry`, the value the box shows (the
  channel entry's From and To lists, by octave). It also raises
  `SelectedItemChanged`, which — unlike the stock `SelectionChanged` — fires ONLY on
  a user pick, never on a programmatic assignment; use it wherever "the user touched
  this" must be told from "a load restored this." Sizing rule: the text gets 4px on
  each side, so make a DropList at least 8px wider than its longest entry — and the
  open list is EXACTLY as wide as the box (D80 amendment 5, 2026-08-25), so a box
  narrower than its entries clips them.
  **Four flavors (ruling D87).** Plain `DropList` is the STAND-ALONE, bordered all
  the way around. For a row of drop lists that should read as one unbroken
  rectangle, concatenate `LeftEndDropList`, any number of `CenterDropList`, and
  `RightEndDropList` in a horizontal panel **with no spacing between them**: each
  drops its border edge and its corner rounding on the side it joins, so the run
  carries one outline and no vertical line between neighbors. They differ from the
  stand-alone in nothing else. Never fake this with margins or a hand-set
  BorderThickness on a plain DropList.
- **When a window is worked on, every combo box in it becomes a `DropList`** (ruling
  D491, his order 2026-11-11: "when a WPF window is worked on, it checks to see if all
  its combo boxes have been converted to drop lists. And if not, to make that
  change"). A session that edits a window, dialog or control — its XAML or its
  code-behind — checks every combo box that file pair makes, in the XAML
  (`<ComboBox`) and in code (`new ComboBox`), and converts each one that is not yet a
  `DropList` in the same commit, `ChevronComboBox`-styled ones included. Converting
  one means:
  1. The element becomes `<controls:DropList` (add
     `xmlns:controls="clr-namespace:Zylafaun.Views.Controls"` if the file lacks it);
     in code, `new DropList`.
  2. Its `ChevronComboBox` style, any local template, and any background, border or
     foreground setters go; the DropList's own style draws it.
  3. Its name, items, bindings, handlers, tooltip or help card, and its present
     starting selection stay as they are.
  4. It is made at least 8px wider than its longest entry (the open list is exactly
     as wide as the box).
  5. Where the window's help page, the control's tooltip or help card, or an
     `ElementExplanation` speaks of a chevron or of the list opening as the pointer
     enters, that text is corrected in the same commit.
  **One exception:** a combo the user types a value into (`IsEditable="True"`) stays a
  `ComboBox`, because a `DropList` takes no keyboard. The conversion is made as the
  work goes, like the help-card conversion: files nobody is working on are not swept
  unless he orders a sweep. The rule follows the file edited — a control hosted in a
  window but kept in a file of its own is converted when that file is worked on.
- **A text-labelled ON/OFF toggle says its state by its LABEL'S COLOR** (ruling D46
  third amendment, 2026-08-03): white when off, `LightTeal` (#FF5EFCFF) when on,
  on a black plate with a 1px `ZyPassiveOutline` border. Style: `OnOffTextToggle` in
  `Styles/ButtonStyles.xaml`. This is for a button that turns ONE thing on and off —
  Bar Lines shown or not, preferences engaged or not. It is NOT the split-border
  look below, and the two are not interchangeable: he corrected an error of his own
  making here, having first let the split-border look take these buttons too.
- **Text-labelled TWO-PATH buttons show their state by a lit border edge** (ruling
  D46, amended 2026-07-29 twice and by D170 on 2026-08-14), where the two states are
  two different things the control does and neither is an "off" — Form Templates against
  Inventio, Drum Map against Indefinite Percussion Line. The whole 1px outline is
  `ZyPassiveOutline` except ONE edge in `ZySplitBorderHighlight` (#FF02D1D4).
  **Fixed by rule, not by taste: the button's default/initial state has the TOP edge
  lit; the alternate state has the BOTTOM edge lit.** That moving line is the ONLY
  thing distinguishing the two states — **D170 removed the arrow glyph these buttons
  used to carry** ("we don't need the arrows. The horizontal line that switches position
  is enough"), so do NOT add an arrow, and do not put one in a label either. The label
  stays white on black in every condition — there is no focus highlight, deliberately. Both styles
  carry `UseLayoutRounding` and draw the outline `EdgeMode="Aliased"`; without that the
  1px lines land on fractional pixels and render blended and dimmed. Styles:
  `SplitBorderToggleButton` (a plain `Button`; the view sets `SplitBorderToggle.State`
  to `Initial` or `Alternate`) and `SplitBorderCheckedToggleButton` (a `ToggleButton`;
  follows `IsChecked`, with `SplitBorderToggle.InitialStateIsChecked` when the button
  starts checked) — both in `Styles/ButtonStyles.xaml`, attached properties in
  `Views/Controls/SplitBorderToggle.cs`. Nothing else takes this look — not on/off
  toggles (they take `OnOffTextToggle` above), selector groups, icon toggles, chevron
  open/close buttons, template parts, or action buttons that merely relabel
  themselves.
- **A button whose label changes takes `WidestLabelWidth`** (`Views/Controls/WidestLabelWidth.cs`):
  declare `controls:WidestLabelWidth.FirstLabel` and `.SecondLabel` and it holds the
  button's width at the wider of the two, so it never resizes when clicked. Set BOTH;
  one alone does nothing. It carries no look and belongs to no style — use it under
  either toggle look above, or under none. (It lived on `SplitBorderToggle` as
  `InitialLabel`/`AlternateLabel` until 2026-08-03; that name tied a width mechanism
  to a style it has nothing to do with.)
- **`ZyPassiveOutline` is the default passive outline color** (#FF5A5A5A,
  `Styles/Colors.xaml`): the standing color for any control, or part of a control, that
  is not highlighted. Reference the resource, never the literal number.
- **Names carry their meaning.** Every identifier — variable, method, type, and especially a
  UI element the user will refer to by name — must map in a reasonable way to its function or
  significance. Do NOT coin obscure lexical shorthand or borrow an unrelated metaphor for a
  domain/UI thing (calling a labeled draggable attribute box a "chip" is exactly the kind of
  name to avoid); name it for what it does (e.g. `LaneAttributeElement`). Never introduce such
  a term without the user's approval; if an existing name is opaque, propose a functional
  rename rather than perpetuating it.
- **Double is the floating-point type; float only in the audio sample path; exact quantities
  are never floating point** (ruling D391, his order 2026-10-22). Every continuous quantity —
  tempo, seconds, Hz, cents, scores, weights, pixels, curves — is `double`; WPF and
  `System.Math` are double, so a `float` there only adds a conversion where it meets the rest.
  `float` is confined to the NAudio sample providers, the CLAP bridge, the SoundFont mix and
  the impulse responses, because those libraries define 32-bit samples; convert once per event
  or per buffer at that boundary, never per sample. Musical time stays in `ulong` chronons and
  the measure/beat/fraction integers of `StartPositionEx`; pitch, degree, interval, velocity,
  channel, count and index stay `int`; a chronon count never passes through a `double` and a
  chronon product never through 64 bits.
  **Existing `float` is converted opportunistically, not as a sweep** (his order 2026-10-22,
  D391 first amendment): the ledger is the `PendingConversion` list in
  `Tests/Zylafaun.Tests/FloatUsageLedgerTests.cs`. A session that edits a listed file converts
  it to `double` in the same commit and strikes its line. The test fails if a listed file no
  longer uses `float`, or if `float` appears in any file outside the list and the audio path —
  so the ledger cannot drift from the code. Do not add to the list except for a file you are
  deliberately leaving for later, and say why in the commit.
  The pre-commit hook makes the same two checks on the staged files, in shell without a
  build (check 5 in `Tools/git-hooks/pre-commit`, D391 second amendment); nothing is added
  to push. The test remains the authority.
- **Audio assets stay out of git.** Large audio is deliberately untracked to keep the
  repo small and the GitHub bill $0 (no Git LFS). Tracked: `Aeolus Open Diapason 8.sf2`
  and `ImpulseResponses/`. Ignored: the big `.sf2` files and `SoundFonts/Data - *`
  source. Rules live at the end of `.gitignore`. Any new big audio must be added there
  or shipped as a GitHub Release asset — never committed.

## Project memory & tracking

- **`ISSUES.md`** (repo root) tracks OPEN problems (ISS-*). Read and update it every
  session. **Closed issues move to `ISSUES_RESOLVED.md`** (same root) in the commit
  that closes them — nothing is deleted, only relocated; the live file stays short.
- **`LOOSE_ENDS.md`** (repo root) is the ledger of unfinished connections: (1) UI
  that exists on screen but is connected to no machinery, (2) built features awaiting
  the user's audition (with exact audition steps), (3) other known gaps. **Same-commit
  rule:** a session that builds a control ahead of its machinery, or finishes a
  feature the user has not confirmed, adds its row in the same commit; a session that
  wires the control or receives the user's confirmation removes the row in the same
  commit. "Unwired" is not script-detectable — this rule is the enforcement.
- **`RULINGS.md`** (repo root) is the durable record of the user's design rulings,
  dated, in plain statements. **A new ruling is written there in the same turn the
  user makes it** — the per-machine memory keeps only the pointer and working detail.
  Never contradict a recorded ruling; propose a dated amendment instead. **Write the
  heading in the house form, `**D111 (2026-08-07). Statement.**`** — a `## D111 —`
  heading is invisible to the duplicate-number greps that guard the merges.
- **Allocating a D or ISS number: run `Tools\number-audit.ps1`, do not count by eye.**
  It reads `RULINGS.md`, `ISSUES.md` **and** `ISSUES_RESOLVED.md` in every worktree,
  reports the next free number of each kind, and fails (exit 1) on a COLLISION — one
  number carrying two different titles in two threads. It also reports a COPY — one
  thread holding a copy of another thread's entry. **Run it before allocating a number
  and again before every full merge**; resolve any collision on citation weight, in
  the losing thread's own tree, before merging. Counting by eye failed twice: both
  threads coined D109 on 2026-08-06, and both opened an ISS-137 on 2026-08-07 — the
  second invisible to any check of the highest OPEN number, because that issue was
  opened and closed the same day and had already moved to `ISSUES_RESOLVED.md`.
- **Never write another thread's ruling or issue text into your branch.** Cite the
  number and say which thread owns it. A pasted copy merges silently while the two
  texts stay identical and conflicts in a place nobody would look the moment either
  side is edited (`wip/row-studio` carried copies of the piano-roll thread's D111 and
  D112 into the eighteenth merge).
- **The Cantus Database corpus lives OUTSIDE every tree** (D294 forty-fifth amendment,
  2026-10-24): `E:\ZylaphonX\Corpora\Cantus`, one CSV per source as the database exports
  it plus `manifest.json`, found through the environment variable `ZYLAFAUN_CANTUS_CORPUS`
  (that path the default). It is downloaded by the scraper project's `sources` command
  (`E:\ZylaphonX\CantusCorpusScraper`, where the internet code lives; the app ships none),
  is never in git and never shipped (D322, ISS-235), and is a development input read by
  the measurement tests only — `CantusDatabaseCorpusFolder.TryLoad` returns null and the
  tests skip when the folder is absent. The corpus's one record type is
  `CantusChantRecord` (forty-fourth amendment); the compiled-in Cantus Index catalogue is
  converted into it at load and is tolerated until the rebuild is done.
- **Per-machine memory:** `E:\ZylaphonX\ClaudeMemory\` with `MEMORY.md` as its index
  (since 2026-11-01, his order; set by `autoMemoryDirectory` in the Claude user settings
  file, so every session on this machine reads and writes the one folder). This holds
  evolving cross-session knowledge and live work state (what's built vs uncommitted,
  seed/regeneration details, generator/blackboard boundaries, etc.). It is local, not
  in git; this `CLAUDE.md` holds only the stable rules above. Keep the two in sync when
  a stable rule changes. **Why it moved:** his tabs open in the user-profile folder,
  and once a session moves into a thread's tree Claude Code refuses file writes inside
  the folder the tab was opened in — which held the old memory folder
  (`.claude\projects\<the user-profile folder's name>\memory\` there, now a frozen
  backup). A folder
  beside the trees, inside none of them, is writable from every tree. Do not move it
  back under the user-profile folder or into a tree.

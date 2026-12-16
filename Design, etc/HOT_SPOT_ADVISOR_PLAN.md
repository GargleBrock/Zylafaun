# The advisor at a hot spot — the plan

**Status: WRITTEN 2026-11-06; S0 and S1 BUILT the same day (§6); the rest not built.** Counterpoint thread. Becomes RULINGS **C118** when
built (C117 is the highest number in every tree; the OUTER_VOICE_COMPROMISE_PLAN's "C116" is
stale — that number went to the peak retouch price). This plan absorbs the
OUTER_VOICE_COMPROMISE_PLAN of 2026-11-05 as its §5.

His orders of 2026-11-06, in his words:

- "Especially when used as an agent, a pre-existing voice or voices may cause algorithmically
  insoluble dead ends. When this kind of hot spot procedure is implemented user input is
  necessary. And this needs to be done interactively in the Notation window. And in this mode,
  it's function is more as an amanuensis than as a generator."
- Correcting the session's reading ("the engine takes dictation"): "Close, but not exactly.
  The engine remains an advisor. The user needs to know what rule they're waiving, and if any
  other helpful hints can be created by the generator, they should be given."
- On the C23 chant-tone modification becoming a suggestion rather than an act: "Yes.
  Modifying the Cantus Firmus or any user given line, should be handled that way."
- "Build a plan for doing all this, and let me see the part that involves the notation window.
  I know that's going to be the hard part."

## 1. The principle

1. **Two kinds of dead end.** Where every voice is the engine's own, a dead end is a failure of
   search and the engine may cure it by yielding its own voices over one or two notes (§5).
   Where a pre-existing voice — the cantus firmus, a user-given line, a voice standing in the
   score the agent fills — is the obstacle, the algorithm cannot cure it: the obstacle lies in
   material the engine may not touch.
2. **The engine never alters a user-given line.** His ruling today. Every change to a given
   note is a SUGGESTION put to the user with its consequence; the user makes it or not. The
   C23 chant-tone modification, which today acts on its own at the end of the relief ladder and
   reports only to the Inspector log, becomes the first suggestion of this kind.
3. **The engine is an advisor, not a scribe.** At a hot spot it reports where it is stuck, why
   (every pitch it tried and the rule that refused it, against whose tone), and what each way
   out would cost: the rule the user would be waiving, named and described, the pitches a
   waiver frees and their prices, the corpus's figure for the thing waived where a table has
   one, and any other hint it can compute (§3.3). The user chooses; the engine writes on.
4. **The venue is the Notation window** (§4). The user reads the score, sees the column marked,
   reads the account, takes a suggestion or edits the notes by hand, and tells the engine to
   continue.
5. **Mode.** With a user-given line in the texture, the run is the amanuensis's: a hot spot
   stops and asks. With no given line (an Audit at a seed, every voice the engine's own) the
   engine keeps today's conduct — its own yielding (§5) and the seed question — because there
   is nothing of the user's to consult. [DECISION for him, §8 item 1.]

## 2. What exists today (read 2026-11-06)

- **The dead end record** (`JointVoiceSearchDeadEnd`): the voice, the cause, the onset where
  BACKTRACKING ran out (not where the search labored — ISS-220), the phrase, the deepest onset
  any attempt reached, the partial voices of the last attempt, the diagnostics (the refusal
  census, also by phrase).
- **The marker.** `CounterpointAgentDeployment` assembles the incomplete piece and places a
  `ZySearchDeadEnd` point marker (voice, cause, onset number, phrase) on the composition's
  annotation channel; `AnnotationChannelLane` draws it. The Studio's dialog (ruling C9-26, his
  "2b" of 2026-08-30) offers "Try a new seed" and "Show what was composed" (view-only in the
  piano roll; the Notation tab, bound to the roll's content, shows it too). It says "one or
  more of the constraining/given voices would have to be altered ... or softer rule settings
  tried" and names neither.
- **Every refusal, by gate.** At each decision `Enumerate` records each refused pitch with a
  reason key (`RefusedPitch(Pitch, Reason)`; 38 named gates in `RefusalCode`) and the ranked
  survivors (`DecisionPreparedTraceEvent`; the departure hook `PeakDepartureProbeEvent`).
  Placement-time refusals by the sonority test carry a reason too
  (`CandidateRefusedTraceEvent`). The gates are separate pure functions since C98
  (`LineRefusalRules`, `DissonanceRefusalRules`), so any one can be switched off for one
  column without touching the others.
- **The pair gate knows its partner but does not say.** `PassesCategoricalGate` loops over the
  judged partners and returns false at the first that refuses; the record says
  "pair-categorical" and nothing of which voice, which tone, or whether that voice is fixed.
- **Charges with detail.** The treatment judge yields each charge with its rule id, base
  penalty and a detail text; the Annotations tab shows them on finished notes
  (`NoteChargeEntry(RuleId, Penalty, AgainstHeldTone)`, persisted).
- **The relief ladder** (`MultiVoiceComposer`, automatic, in order): the imitation entries
  of the dying phrase abandoned (C20/C74); seam plans dropped (C34); the C24 relaxation
  rungs; the outer rebuilds (C9-30/31); and LAST, when the chant stands as given
  (`chantAsGiven`), `TryModifyCantusTone`: one chant tone at the stuck onset moved to the
  nearest untried scale tone within a major third that keeps the line legal, never a phrase's
  last two notes, marked `ModifiedAtDeadEnd`, reported to the Inspector, the piece re-solved
  under the same seed. Up to `MaxCantusModificationAttempts`.
- **Resume.** ISS-141 Phase 2: a step-budget dead end keeps a resumable context (phase,
  voices, prior composed, state) and `Resume(raisedMaxSteps)` continues it. Nothing resumes
  after an outside edit.
- **Pins.** A planned tone (cadence close, imitation entry, suspension figure) is enumerated
  as the only candidate at its column. A user-written note can be the same thing (§3.5).
- **The agent's span.** C62: the agent fills a span; what stands in the span is fixed and
  worked around. A span that starts at the hot column, with everything before it standing, is
  the natural "continue from here" (§4.6).
- **The Notation tab** (`NotationView`, D395 engine host, alphaTab): the score drawn from the
  piano roll's content; a click on a notehead selects it app-wide; a notehead dragged up or
  down moves its pitch letter by letter and records an undo (D397); the cursor follows the
  roll (D419); Ctrl+Z forwarded (D199); overlay canvases share the engine's page space, so
  marks need no offset arithmetic; `NotationBuildMap` maps every drawn note to its model
  note and locates a chronon in a bar. Colouring exists for rests (the artifact colour) and
  the same style mechanism colours notes. No note ENTRY exists in the tab, no side pane, no
  text on beats, no column shading across staves. The tab is the alphaTab thread's ground.

## 3. The engine's side: the hot-spot report

### 3.1 Where the trouble is (Stage 0 of the compromise plan, kept)

The column the phase's exhaustion counts peak at — where the search LABORED — not the onset
where backtracking ran out. One engine hook: per (voice, column) the count of decisions
exhausted there in the dying phase; the hot column is the maximum, ties to the earliest. The
probe `obj\labor-probe.ps1` gains the hot column per failure, run on the 11 dead seeds of
`obj\fail-anatomy-300-texture.md` to see that the hot column is one column and not a smear
(the plan's §4 doubt stands until measured).

### 3.2 The column's account

For the stuck voice at the hot column, for every pitch of its window:

- refused — by which gate (the `RefusalCode`), against which voice's tone (new in
  `RefusedPitch`: partner slot, partner pitch, and whether that voice is FIXED, a PIN derived
  from a fixed voice, or the engine's own), or by a line rule of its own (no partner); or
- legal — at what price, with its charges.

The pair gate records the first refusing partner today; the account wants every refusing
partner for the pitch, so the gate gains a "report all" path used only at the hot column.

### 3.3 The suggestions (the hints the generator can give)

Each a record: KIND, WHAT CHANGES (voice, column, from, to), WHAT IT FREES (the pitches made
legal and their prices), THE RULE WAIVED (its id, its plain-language description from the
help, the corpus's figure where a table exists), and WHOSE it is (the user's line, the
engine's own, a rule). Computed at the hot column only, each by re-enumerating the column
with one thing changed:

1. **Waive one rule here, for this pair.** Each gate that refused something, switched off for
   the column: the pitches freed and their prices. The rule's description is the help page's
   sentence for it (`contrapuntal-style-refinement.md` and the rule catalogue); the corpus
   figure where measured (the refused devices, the dissonance figures, the melodic bans). A
   gate whose waiver frees nothing is not offered.
2. **Release a pin.** An imitation entry's or a cadence plan's pinned tone at or near the
   column: what releasing it frees. This is the relief valve's act, offered instead of taken
   when the pin descends from a user-given line (a subject drawn from the cantus); taken
   automatically as today when it is the engine's own plan. [DECISION, §8 item 2.]
3. **Move a given tone.** The C23 search as a suggestion: for the given note sounding at the
   column, the nearest scale tones within a major third that keep the given line legal, each
   with what it frees. Never a phrase's last two given notes (C23's bound, kept). The user's
   acceptance sets the note USER-SET (§3.5); `ModifiedAtDeadEnd` becomes unreachable in
   production.
4. **Move one of the engine's own notes.** The one-or-two-note window of §5 on the bass then
   the soprano, as a suggestion when the run is the amanuensis's, automatic otherwise.
5. **Write it yourself.** No computation: the user enters or drags notes of the stuck voice
   over the window; they become user pins (§3.5) and the engine continues around them.

What is NOT possible generically: a corpus figure for every gate (only the measured ones have
one); a guarantee that a freed pitch leads anywhere (the suggestion is one column deep; the
continuation may dead-end again, and then the procedure repeats there).

### 3.4 Whose problem: the classification

At the hot column, from the account: if every refusing partner is the engine's own voice or
an engine-own pin, the hot spot is THE ENGINE'S (§5 applies, automatic in both modes). If any
refusing partner is a user-given tone or a pin derived from one, or the only legal pitches
are refused by line rules against the given rhythm, the hot spot is THE USER'S: stop and
report. A mixed column is the user's (the engine's own yielding is still offered as a
suggestion).

### 3.5 The data — RULED 2026-11-06: the user-set flag on a base class alone

Designed with him the same day (the waiver record of the first draft withdrawn at his word):

- **One flag, "user-set", on everything the user can edit.** His words: "Every event, any
  object that can be modified by the user, should have a flag indicating that the user set
  it. That may be all we need. When reprocessing a score or continuing, it doesn't matter
  which rule was broken. All we need to know is that the user set those notes to regenerate
  that area." And: "it's not only events that may be user-set. In tree generation, for
  example, in modal monophony, we can lock objects, and that's really what that is. That's
  just saying it's user-set. Anything the user can edit should have that bool field. That
  means that we may need a much deeper base class from which any editable user data can flag
  that it has been made inviolable without user interaction."
- **The shape: ONE ABSTRACT BASE CLASS under every editable family's root, alone** (his
  ruling "base class alone", after the implications of base class / interface / both were
  put; "I prefer things to be orthogonal if it's not costly"). The flag, its change
  notification and its description live there once. Each family's root class — channel
  events, the tree's deep-structure nodes, the chant recipe nodes, the sketch's form members,
  measures, channel metadata, attributes — is re-rooted by one line; derived classes inherit
  it. No interface: every editable record (the idiom signature, the curve segments, the
  note's annotation record) is a payload held by a class, and the holder is what the user
  edits. The chant recipe's `IsLocked` (ISS-033) and the idiom set's two lock fields are this
  flag under older names.
- **The one rule.** No automatic process changes a user-set object — not a generator, a
  regeneration, a parent's reprogramming, the counterpoint agent, a normalizer at save. It
  may only PROPOSE; the user accepts or not. The hot-spot advisor is the counterpoint case
  of that general consultation.
- **What it replaces.** The waiver: a user-set note is a pin (enumerated as the only
  candidate at its column); which rule it breaks is computed by the annotation record and
  shown, never stored. The user pin and the moved given tone are the same thing: a note
  with the flag. `ModifiedAtDeadEnd` becomes unreachable in production; no `ModifiedByUser`.
  A fixed (given) voice, seen from the engine, is a voice whose notes are all user-set.
- **Persistence.** In memory the base class gives the flag everywhere. On disk: a family
  saved by reflection (the chant recipe, the payload JSON) writes it with no work; a family
  saved through the hand-written file records (notes, rests, markers, measures, channel
  metadata — 37 record types mapped by `CompositionMapper`) needs the one field and two copy
  lines per family. Absent in an old file = false.
- **How it gets set** (OPEN, his to say — asked 2026-11-06, not yet answered): every user edit
  sets it on the edited object (the undo path knows an edit is the user's; undo restores the
  old state), AND an explicit "mark as user set" / "unmark" for untouched objects. Without the
  first, a dragged note is free for the engine to move again. Marking MANY needs a
  multi-selection in the piano roll and the Notation tab (today the composition's selection is
  one event), or a first form by span: from bar to bar, one voice or all.
- **The subtree question** (OPEN, later): the chant lock protects the node AND its subtree;
  either the flag protects the object alone and marking a node offers to mark its subtree,
  or a user-set node protects everything that derives from it (the chant lock's reading).
- **Shown.** A user-set object is drawn distinctly in every window; the plan's colours (given
  black, the engine's own dim blue) become user-set black, free blue.
- **The hot-spot report** stays transient: the column, the voice, the account, the
  suggestions, in the deployment result beside the dead end; the piece keeps only what the
  user set.
- **Named choices of the build** (his to rename): the base class `UserEditable`, the
  property `UserSet`.

## 4. The Notation window: the interaction (the part he asked to see)

### 4.1 The stop

The run reaches a hot spot that is the user's (§3.4). The automatic ladder has done what is
the engine's own (entries abandoned, seams dropped, relaxation rungs, outer rebuilds); the
C23 tone modification does NOT run. The deployment result carries the incomplete piece, the
dead-end marker and the hot-spot report. The piece is loaded as today ("2b"), the Notation
tab is opened or brought to front, and the view scrolls so the hot column stands in the
middle of the page (`NotationBuildMap.TryLocateChronon` and the cursor geometry already
locate a chronon on the page).

### 4.2 The marking on the score

- **The hot column**: a translucent amber band across every staff at the column's chronon
  span, on the overlay canvas that today holds the cursor and the selection marker (same
  page space, scrolls with the engraving). Its width is the stuck voice's note value there.
- **The stuck voice's staff**: its name lit in the readout at the right end of the control
  lane ("Free voice 2 (above) — no legal pitch at bar 21, beat 3").
- **Whose notes are whose**: user-given voices drawn in black, the engine's own in a dim blue,
  pinned tones (imitation, cadence) in the engine's blue with a small ring, through the
  note-style colours the builder already uses for the artifact rests. A legend in the
  readout. [DECISION: colours his.]
- **The refusing tones**: each tone that refused something at the column gets a small marker
  above its notehead (a red dot for a user-given tone, blue for an engine-own); hovering it
  shows "the Cantus's E4 (given): refuses D4, F4 — unprepared dissonance on a strong position".

### 4.3 The advisor pane

A pane docked at the right of the Notation tab (the tab is a docking document; a side
anchorable beside it, closable, remembered), in three parts top to bottom:

1. **The account**, as prose and one table: "Free voice 2 has no legal pitch at bar 21, beat
   3 (a minim). 14 pitches in its window: 6 refused by the dissonance gate against the
   Cantus's E4 (given); 3 by the imitation pin of point 3, entry 2 (the Tenor, drawn from the
   cantus); 2 by the melodic ban (a tritone from its own B♭); 3 by the mode." Each row names
   the rule in the words of the help page; a click on the rule opens its help card.
2. **The suggestions**, one row each with a button, grouped by whose they are and ordered by
   what they free:
   - "Waive the dissonance gate here, for Free voice 2 against the Cantus → frees D4 (12),
     F4 (30). Palestrina: a strong-position unprepared dissonance 0.3 per 100 semibreves."
     [button: Waive here]
   - "Move the Cantus's E4 to D4 (your line) → frees C4, D4, F4, A4; the Cantus still legal."
     [button: Move it] — the given line's suggestions are marked YOURS and never pre-selected.
   - "Release the Tenor's entry of point 3 (its subject is drawn from the cantus) → frees
     G4, A4." [button: Release]
   - "Move Free voice 1's F4 at beat 1 to G4 (the engine's own) → frees D4." [button: Move it]
   Hovering a row shades the pitches it frees on the stuck voice's staff (ghost noteheads in
   green at the column) and the note it would change in amber.
3. **Continue / Stop / Undo.** Continue re-solves from the hot column (§4.6) with what the
   user accepted. Stop leaves the incomplete piece standing in the roll and the Notation —
   EDITABLE and saveable, no longer view-only, marked incomplete in its title. [DECISION, §8
   item 3: today's view-only rule was his "2b"; the amanuensis's stop needs the piece kept.]
   Undo (Ctrl+Z, the D199 path) retracts the last accepted suggestion as one edit.

### 4.4 Writing it yourself

- **Dragging** a notehead up or down already edits its pitch (D397). It applies to any note,
  a given voice's too — so the user may move the Cantus's E4 by hand instead of taking the
  suggestion; the pane re-computes the account for the new state (one re-enumeration of the
  column, immediate).
- **Entering notes** in the stuck voice over the window: the Notation tab has no note entry.
  Two ways, his choice [§8 item 4]: (a) the pane offers the legal-pitch ghosts at the column
  and a click on a ghost writes that note (the simplest entry; one note per column, the
  column's value); (b) full note entry in the Notation tab — a keypad as the piano roll's,
  the alphaTab thread's work, weeks. Lean: (a) now, (b) never on this thread.
- Notes the user writes or accepts are user pins (§3.5): the engine writes around them and
  never moves them. The Annotations tab reads "written by the user at a hot spot".

### 4.5 The account re-computed live

Every edit in the window (a drag, a ghost click, a waiver) re-enumerates the hot column and
refreshes the account and the suggestions. If the column now has a legal pitch, the pane
says so and Continue is lit. This is one `Enumerate` call on a column with everything else
standing — milliseconds.

### 4.6 Continue: how the engine goes on

Alternatives, with the lean:

- **(A) Re-solve from the start under the same seed** with the edited given line, the
  waivers in force, the user pins. What exists today (the C23 path does exactly this). Cheap.
  Cost: everything before the hot column may change — the user watched a piece and gets a
  different one. The amanuensis cannot work this way.
- **(B) Continue from the hot column.** Everything written before the column, in every voice,
  stands as fixed material (C62: the span the agent fills starts at the hot column; what
  stands outside it is fixed and worked around). The plans (form, imitation, cadences,
  suspension figures) are kept from the first run, their entries before the column already
  realized or abandoned as they were. The free voices' notes just before the column — the
  one-or-two-note window of §5 — are NOT fixed: they are the engine's own and may yield. The
  search runs the phases on the span from there. LEAN: (B).
- **(C) Resume the search state** (ISS-141's resumable context) after the edit: the state's
  trail refers to the old fabric; an edit to a fixed tone invalidates every judgment made
  against it. Rejected for the first build; (B) gives the same outcome with no state surgery.

Under (B) a later hot spot stops the same way; the procedure repeats. A run is a sequence of
stretches between stops, each a solve of a span.

### 4.7 Ownership and the merge

The Notation tab is the alphaTab thread's ground (CLAUDE.md: a session asked for both halves
says so and splits). The split proposed: THIS thread builds the engine side (§3), the hot-spot
report, the advisor pane as a control of its own (`Views/Controls/HotSpotAdvisorPane`), and
the small hooks in `NotationView` (open the pane, scroll to a chronon, the overlay band, the
note colours, the ghost noteheads and their click) — the hooks named in a NOTE on the
ALPHATAB card at the merge, as the D440 note was. Full note entry in the tab, if he wants it,
is the alphaTab thread's.

### 4.8 What the window cannot do, named

- It shows metric material only; an a-metric span goes to the piano roll (the tab's standing
  rule). A hot spot in such a span would have to be served in the roll — not planned here.
- The page re-renders on every edit (D397's practice); on a long piece the re-render is
  visible. D418 keeps the previous drawing until the new one is painted, so no flicker, but a
  lag of a fraction of a second per edit.
- The ghost noteheads are overlay drawings, not alphaTab notes: they do not reflow with the
  engraving until the next render; a window resize mid-interaction redraws them.
- The pane's wording of a rule comes from the help text; a gate with no help sentence yet
  shows its id — those are listed and written at the build.

## 5. The engine's own voices: yielding (the compromise plan, absorbed)

His words of 2026-11-05 stand: "compromise with the bass first and then the soprano in terms
of adjusting very short spans of one or two notes". Mechanism as that plan's (B): at the hot
column a window of one given note (then two) before it; the bass's notes in the window
re-solved together with the inner voices, then the soprano's, under a floating pin on the
soprano's set extrema pitches. Stage 1's cheap gate (the window alone, mechanism (A)) runs
first on the 11 dead seeds as that plan said; if it rescues none, mechanism (B) is built
with the same test. In the amanuensis's run the yield is a SUGGESTION (§3.3 item 4); in the
generator's run it is automatic, before the seed question.

## 6. Order of work (each step measured and at his word)

- **S0.** The partner recorded in every refusal (§3.2); the hot column located (§3.1); the
  account printed as text in the Inspector at every dead end; the labor probe prints it for
  the 11 dead seeds. No behaviour changes. One day.
- **S1.** The C23 act becomes a suggestion: the ladder stops before it; today's dead-end
  dialog gains the suggestion text ("Move the Cantus's E4 to D4 — frees …") with Accept and
  Decline; Accept re-solves as the C23 path does now (mode (A), the only one that exists),
  the note USER-SET. Before it, the base class and the flag (§3.5) on every editable family,
  persisted. His ruling honoured in the smallest visible step, no Notation work. One day.
- **S2.** The suggestion enumerator (§3.3 items 1–3) and the classification (§3.4); the dialog
  lists them. Two days.
- **S3.** The waiver's data shape (§3.5, with him first) and the engine honouring a waiver at
  its place; the Annotations reading it. Two days.
- **S4.** Continue mode (B) (§4.6): the span from the hot column; the window not fixed;
  measured on the 11 dead seeds and on his saved records — does continuing from the column
  solve what re-solving from the start did not? Three days.
- **S5.** The Notation window: the band, the colours, the scroll, the pane with the account
  and the suggestion rows, hover shading, Continue/Stop/Undo (§4.1–4.3, §4.5). A week.
- **S6.** Ghost-notehead entry and user pins (§4.4 (a), §3.5). Two days.
- **S7.** The engine's own yielding (§5), Stage 1 then (B). As the old plan said.

S0–S2 are the advisor in today's dialog; S5 moves him into the window. He may stop after any
step with a working product.

**S0 BUILT 2026-11-06.** `RefusedPitch` gains the refusing partner (free slot or fixed voice);
the pair gate (`PassesCategoricalGate`, now with an `out` refuser), the cantus-side gate and
the future-pin gate name theirs, the line gates and the placement tests name none. The phase
loop passes a reused scratch list to every enumeration (the recorder keeps its own); each
FRESH arrival that places nothing (`RecordEmptyArrival`) is counted per (voice, column) and its
refusals — the enumeration's and the placement test's (sonority, held-suspension,
spanned-column, dissonance-overlong) — summed by gate, partner and pitch. `BuildHotSpot` picks
the column with the most empty arrivals; the dead end carries it (`JointVoiceSearchDeadEnd.
HotSpot`, a `HotSpotAccount` with `Describe()`), with the column whose decisions exhausted most
and the deepest column placed. The composer's DEAD END Inspector line and the Studio's dead-end
dialog print the account; the dialog says whether a given voice's tone is among the obstacles
(the old sentence said one always was). No decision reads any of it. The windowed outer phase
builds no counters and reports no hot spot.

**S1 BUILT 2026-11-06.** `CantusToneNegotiation` (Services/Generators/Counterpoint): the C23
change is offered through its handler and made only on acceptance; no handler (headless, the
probes) = declined; a decline ends the offers for the run. The tone offered is the one at the
hot spot where there is one (before: at the onset where backtracking ran out). The Studio
installs the handler around each attempt: "Change it to X and compose again" / "Leave the line
as it is". An accepted tone keeps the `ModifiedAtDeadEnd` relation until the user-set flag
exists.

**S0 MEASURED 2026-11-06** (RULINGS C118 point 5; `obj\hotspot-300-texture.md`): his newest
agent, 96 seeds at five minutes, 87 solved, 9 true dead ends. In all nine the given line is a
silent scaffold (adherence 0), so every hot spot is the ENGINE'S (§3.4); the hot voice is an
inner voice in all nine, refused chiefly by the pair gate against the finished outer voices.
The hot column sits within 5.5 sb of the most-exhausted column (§4.1 (c) of the old plan) and
far from where backtracking ran out (a) and from the deepest column (b) — §7's "smear" doubt
answered: one column carries 7–30% of the phase's empty arrivals. Consequence: in the Audit's
default texture §5 (the outer voices yielding) is what serves; §4 (the Notation window) serves
the agent filling a span of a score that holds real given voices.

**The test case, his choice (2026-11-06): the true cantus firmus** (Subject source "Cantus
firmus", adherence 100). Measured (C118 point 6): 94 of 96 solved with every suggestion
declined; the 2 dead ends are both the user's (the given Cantus the chief obstacle) and
each drew one suggested change at its hot spot; with every suggestion accepted, 96 of 96.
This is the case the Notation window's work (§4) is built and tried on.

**The Notation work, reordered with him 2026-11-06** (his "Are we doing that next?", then
"sounds excellent. Let's try it."): step 1 the stop opens the Notation tab at the hot spot
(§4.1–4.3, with today's one suggestion); step 2 the suggestion list (S2, with ghost noteheads
on hover); step 3 continue from the hot spot (S4); step 4 his own notes (S3 the flag, S6,
§8 item 3). **Step 1 BUILT the same day** (RULINGS C118 point 7): the band, the advisor pane,
the awaited choice; the suggestion returned with the dead end instead of asked mid-search;
an accepted change composes the seed again (§4.6 mode (A)). Measured on that path: 96 of 96.

## 7. LIMITATIONS

- Every seed's output changes at S1 (the C23 act no longer runs) for runs with the chant as
  given; stored Audits of those runs will not reproduce. His rule stands: pieces need not
  regenerate.
- A suggestion is one column deep. Taking it may lead to another hot spot a few notes on;
  the plan does not look ahead past the column (a lookahead is §4's "jointness" question of
  the voices-together plan, not this one).
- The corpus figure beside a waived rule exists only for measured rules; the rest show no
  figure.
- Continue mode (B) fixes everything before the column; a fault the user sees earlier in the
  piece is edited by hand (the window's drag) and is then fixed material — the engine will
  not reconsider it.
- The hot column may be a smear (several columns labored alike); §3.1's measurement decides
  how the pane presents that (one column, or the first of several, each with its account).
- The Notation tab serves metric material only (§4.8).
- The alphaTab thread's files are touched (§4.7); the merge carries a note.
- Unknowable until measured: how many of the 11 dead seeds are the user's (a given tone the
  obstacle) and how many the engine's own; how often Continue (B) dead-ends again at once.

## 8. Simplifications named as decisions (his, before the build)

1. The mode is decided by the presence of a user-given line: with one, hot spots stop and
   ask; with none, the engine yields its own voices and asks the seed question as today.
2. A pin derived from a user-given line (an imitation subject drawn from the cantus) counts as
   the user's — released only by suggestion; an engine-own plan's pin is abandoned
   automatically as today.
3. Stop at a hot spot leaves the incomplete piece editable and saveable, marked incomplete
   (today's view-only "2b" rule changes for the amanuensis's run only).
4. Note entry in the Notation tab is the ghost-click of §4.4 (a), one note per column at the
   column's value; the piano roll remains the place for free entry.
5. (Withdrawn 2026-11-06: no waiver record; the user-set flag of §3.5 instead.)
6. The first build re-solves by mode (A) at S1 and moves to (B) at S4; between them a run
   that accepts a suggestion may change before the hot column.

## 9. Questions for him (one at a time)

- **Q1 (now):** S0 and S1 first — the partner in every refusal, the hot column, and the C23
  act turned into the suggestion in today's dialog?
- **Q2 (after S0's measurement):** the waiver's shape, §3.5.
- **Q3 (before S5):** the colours and the pane's place.
- **Q4 (before S5):** §8 items 3 and 4.

# Compromising the outer voices at a dead end — the plan

**Status: WRITTEN 2026-11-05, NOT BUILT; ABSORBED 2026-11-06 into HOT_SPOT_ADVISOR_PLAN.md §5 (its "C116" below is stale: that number went to the peak retouch price).** Counterpoint thread. His order, after the failure
measurement of 2026-11-05 (§1): "let's investigate some alternatives when we reach a dead end
after n number of tries. The soprano line need not be sacrosanct (unless we're dealing with
Cantus Firmus). Its most important points are the extrema, and not so much the location, but
the pitch of extrema that have been set is important. The construction should be able to
interactively compromise with the bass first and then the soprano in terms of adjusting very
short spans of one or two notes to reach a satisfactory conclusion. I would think that's a
fairly major undertaking. Come up with a plan for that, and if it looks practical, we'll try
it." It becomes RULINGS **C116** when built (C115 is the highest number in every tree).

## 1. The problem, as measured 2026-11-05

His own setup (the newest Asset Testing record's agent: Classical polyphony 1575, two voices
above the Cantus line and one below, six points), 96 seeds, `obj\labor-probe.ps1 -Tag
fail-anatomy-300 -Points 6 -Seeds 96 -Seconds 300` → `obj\fail-anatomy-300-texture.md`:

- At one minute **67 of 96** finish (29 time-outs — the probe runs 32 pieces at once).
- At five minutes **85 of 96**. The 11 left are TRUE DEAD ENDS (7 by the visit cap, 4 by the
  phrase work budget); none by time. More time does not help them.
- First attempts: 74 solved; 22 dead-ended (14 visit cap, 8 phrase budget). The outer rebuilds
  of §2 rescued 11 of the 22 and not the other 11.
- Half the pieces solve in 11 s; nine in ten within 62 s. Pieces under 60 semibreves finish
  51 of 53; pieces of 80 and more, 6 of 13.
- In 8 of the 11, the last attempt died in phrase 1, mostly within its first two semibreves;
  every one's hottest refusals are the same three — the pair dissonance gate
  (`pair-categorical`), the struck dissonance's exit (`strike-exit-unlicensed`, C114) and the
  melodic bans. His seed 2 in the app (12:19): a dead end at 58 s of this kind.

## 2. What the engine does today at an inner dead end (C9-30/31, C20, C74, C34)

`JointVoiceSearchEngine.Solve`: the top voice is written whole (linear), then the bottom
voice whole, then the inner voices together, column by column (C9-32: the outer voices are
COMPLETED before the inner phase starts). When the inner phase dies:

1. The relief valve: the planned imitation entries of the dying phrase are abandoned and the
   inner phase retried, no attempt spent (C20, C74 — monotone, finite).
2. The rebuild ladder: `DiscardCommitted(outer)` — BOTH outer voices over the WHOLE piece —
   then `RunPhase(outer together)` under a new jitter salt, then the inner phase again. Up to
   `max(MaxOuterBuildAttempts = 4, 2 × free voices)` = 8 attempts for four voices.
3. The C34 seam relief: the seam bridges dropped, and the ladder once more (the second eight).

Two facts the plan rests on. **The rebuilds start at bar 1 every time**, whatever phrase the
trouble is in. And **the death column is not the trouble**: the dead end says "backtracking
exhausted at onset 13" while "the search had reached onset 258 (phrase 6)" — under the visit
cap (64 returns to one decision point) the trail retreats from deep in the piece all the way
to the front; where backtracking RAN OUT is reported, where it kept FAILING is not.

What already exists for a local rewrite: the windowed negotiation (C10-3, `JointVoiceSearchEngine.Windowed.cs`:
`WriteRange`, `ResumeRange`, `RetractFrom`, `UnwindTo`, an `excluded` pitch set at a window's
first note) — but it writes ONE voice over a range and has no figure decisions (C27 2a:
`canNegotiate` falls back to linear when an outer voice carries free figures, which every
florid style does); the pins (`_imitationPinnedPitch`, the future-pin gate of C74) — a free
slot with a required pitch at a column; the resume machinery (ISS-141 Phase 2: a phase
continued from its stashed state); the designs (`VoiceDesignGoal`: per slot and phrase, the
peak's pitch and its place as a fraction, C94 fourth amendment — "the extremum's PITCH is the
main field, priced the dearer; its place is approximate"); the per-column exhaustion counts
(`PhaseState.Exhausts[local][col]`) and the deepest column reached (`_deepestOnsetEver`).

## 3. His design, as data

- **Who yields:** a system-written outer voice (C62: "a system-written melody is revisable");
  a user-supplied cantus firmus never (C62: "absolute"). Note that in the app's default
  (C.F. Freedom 100, adherence 0) the Cantus voice is a COMPOSED inner voice, not a cantus
  firmus — in seed 2 it was the voice that died.
- **In what order:** the bass first, then the soprano.
- **How much:** a very short span, one or two notes.
- **What the soprano keeps:** the PITCH of each extremum already set — not its place. Two
  sources of "set": the design's peak (`VoiceDesignGoal.PeakPitch` for the phrase, where a
  goal exists) and the written line's own highest and lowest note of the phrase.
- **The inner voices never yield** in this plan: they are what the yield serves.

## 4. The mechanism

### 4.1 Where to open the window — the hot column

Alternatives: **(a)** the death column (where backtracking exhausted) — wrong by §2; **(b)**
the deepest column any attempt reached (`_deepestOnsetEver`) — the furthest the search got,
so the blocker is at or just past it; **(c)** the column where the dying phase's decision
points EXHAUSTED most often (`Exhausts` summed over the inner voices) — the place the search
kept failing at, whatever the retreat did afterwards. Lean: (c), (b) as the tie-break; Stage 0
measures how far apart the three lie on the 11 dead seeds.

**The window** is the span of the given note that holds the hot column, from its first column
to the next given note's first column (`_firstColumnOfGiven`, the windowed negotiation's
unit): one or two outer notes in a semibreve-and-minim texture — his "one or two notes".
Widened once, to two given notes, when the one-note window fails.

### 4.2 What "the bass yields" means — two mechanisms

**(A) Re-solve alone.** Uncommit the bass over the window only; write it there again as
attempt 1 wrote it — against the fixed layer and the committed soprano, no inner voice in
sight — with its former pitches in the window EXCLUDED, joined to its own committed note
after the window; then run the inner phase from scratch. Cheap (the inner phase's median is
10 s; the window a few hundred steps). Blind: the bass's new notes are merely different, not
chosen for what the inner voices need. Needs the figure path: `WriteRange` cannot serve a
florid bass (§2), so even (A) is a bounded `RunPhaseLoop` (one voice, from the window's start
to its end), not the windowed negotiation's writer.

**(B) Re-solve together.** The window as a mini-phase whose voices are the inner voices AND
the bass — column-synchronous, exactly as the inner phase already works — with the inner
voices' standing restored to what they had at the window's start (a SNAPSHOT of the dying
phase's deepest standing, truncated at the window's start), the bass's notes outside the
window held fixed, its notes inside free. On the window's success the bass's window notes are
committed and the inner phase CONTINUES from the window's end with the same state; the
window's bass decisions stay on the trail, so the continuing inner phase can still back into
them if the next columns need it. Informed: the bass yields exactly what the inner voices
need, at the moment they need it. Costs, each a bounded change:

1. `RunPhaseLoop` takes an END column (today `col >= n` ends the phase) and a per-voice end
   (the bass stops working at the window's end and is held there while the inner voices go
   on; its frontier is pinned at the piece's end).
2. A snapshot of the deepest standing: whenever the inner phase's frontier reaches a new
   deepest column, copy the Assignment arrays (at most once per column — cheap).
3. The JOIN at the window's end: the bass's last new note against its committed note after
   the window — the line rules (`LineRefusalRules`, the C98 checker; leaps, the cadence-leap
   fill, the bans) read with the new previous note. The pair rules of that committed note
   against the fixed voices still hold (nothing there changed); against the inner voices they
   are judged as the continuing phase places them.
4. The window's floor: the trail below the window's start is not on the trail (restored, not
   decided), so backtracking stops at the window's start; a need to go further back is the
   window's failure and the next rung of §4.3.

Lean: **(B)**, with (A) as Stage 1's cheap test of whether local yielding rescues anything at
all before the larger build.

### 4.3 The ladder of yields

bass, one given note → bass, two given notes → soprano, one (under §4.4) → soprano, two →
then the existing full rebuilds of §2. Each rung at the hot column of the LAST failure (the
window moves when the trouble moves). Alternatives for its place in `Solve`: **(i)** the
yields BEFORE the full rebuilds — a window is a few hundred steps, a rebuild is two whole
voices and the inner phase again; **(ii)** AFTER the ladder is spent — his words "after n
number of tries". Either way every seed that solves at the first attempt (74 of 96) is
byte-identical (A4), and the yields are deterministic (no Random: the hot column, the window,
the exclusions are functions of the trail). Lean: (i), reported both ways by the measurement;
his call.

### 4.4 The soprano's extremum rule

Before the soprano's window opens, read its set extrema for the window's phrase: the design's
`PeakPitch` where the phrase has an own-contour goal, and the line's written highest and
lowest pitch in the phrase. Then:

- an extremum whose note stands INSIDE the window becomes a FLOATING PIN: the rewrite must
  place that pitch at some column of the window (its place free, its pitch fixed) — the
  `FigureRequirement` shape of C105, a requirement on the window rather than on a column;
- an extremum OUTSIDE the window is left alone, and the rewrite may not pass it: a new note
  above the phrase's peak or below its trough is refused, so the extremum stays the extremum.

The bass has the mirror rule for its trough (C94 fourth amendment: "the soprano's goal is its
peak, the bass's its trough") — session's construction, his to strike.

### 4.5 What he sees

The dead-end message and the Inspector line name the yields tried and their outcome ("the
bass yielded two notes at bar 7; the soprano's window refused: its peak G5 stands there and no
line reaches it"). The yielded notes can carry a role flag (the C106 record's spare bits) so
the Annotations tab names them — a later amendment, not this build.

## 5. Order of work, each step gated on measurement and his word

- **Stage 0 — where is the trouble?** No engine change but one probe hook: at the dead end,
  expose the exhaustion counts and the deepest column. On the 11 dead seeds: the hot column
  (§4.1 (c)), the deepest column (b), the death column (a), and the distances between them.
  Decides §4.1.
- **Stage 1 — does local yielding rescue anything?** Mechanism (A), probe-only, at the hot
  column: the bass over one given note, then two; count the rescues among the 11 and the
  solves over 96. THE PRACTICALITY GATE: if (A) rescues none, the trouble is not in the outer
  notes near the hot column but in the rule set itself, and (B) is unlikely to pay; the plan
  stops here and the rules are measured instead.
- **Stage 2 — the compromise proper.** Mechanism (B): the bounded phase loop, the snapshot,
  the join check, the floating pin; the bass, then the soprano under §4.4; measured over 96
  seeds at one minute (the app's own gate) and at five.
- **Stage 3 — into the app.** The ladder's place (§4.3) by the Stage 2 numbers; RULINGS C116;
  the help page's dead-end paragraph; a LOOSE_ENDS row; the Inspector lines of §4.5.

## 6. Practicality (the session's judgment)

Practical, in stages. Stage 0 and 1 are a day: a probe and two engine hooks, no change to any
production path. Stage 2 is the "fairly major undertaking" he expects: four bounded changes
to the phase loop (§4.2 (B) 1–4) and the floating pin — two to three sessions, every step
measured. The risk is in §4.1, not in the machinery: if the hot column lands where the trouble
is not (the visit cap's retreat muddles the trail), the windows open in the wrong place and
rescue nothing. That is why Stage 1 runs before any surgery on the phase loop.

## 7. Limitations, named

- The window is a GIVEN-NOTE span, not "one or two notes" of the outer voice exactly; in a
  florid bass a given note may hold three or four crotchets.
- The inner voices' snapshot is the deepest standing of a phase that died — a path the search
  found promising, not one it proved; the window serves that path.
- A yield can turn a rescued seed's outer voice into a line Palestrina would not write (a
  leap the join check allows, a contour the design priced against); the measurement counts
  the yielded notes' refusals and prices, and his audition decides.
- Nothing here touches WHY phrase 1 of a long piece cannot be fitted — the rule set and the
  visit cap. If Stage 1 rescues none of the 11, that is the finding.

## 8. Questions for him (one at a time)

- **Q1 (now):** build Stage 0 and Stage 1 — the probe that opens the bass over one given note
  at the hot column on the 11 dead seeds — and read the numbers before any more?
- **Q2 (after Stage 1):** mechanism (B), the window re-solved together with the inner voices?
- **Q3 (after Stage 2):** the yields before the full rebuilds, or after them?

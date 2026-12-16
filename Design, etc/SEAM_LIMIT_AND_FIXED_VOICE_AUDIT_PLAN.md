# The seam-limit rework, and the fixed-melody audit — one plan

Ordered by the user, 2026-08-08 (folded into one document on his instruction:
"fold it in"). This document is the plan of record; nothing below is built
until he approves it. Per his standing order (CLAUDE.md, "Limitations are
stated up front"), every phase carries its LIMITATIONS explicitly.

## Why (the finding this plan answers)

He asked whether a seam where every voice rests together is different, for
backtracking purposes, from a seam where voices continue through it — and
verified logic held: a phrase's dissonance-resolution debt can never fall
due past ANY phrase boundary (`TakeObligation`, absolute, coded once); a
rest breaks melodic continuity outright (ruling C26); and a phrase's first
and last columns must each stand consonant unaided (the treatment grammar's
boundary rule). So where every voice genuinely rests at a seam, the phrase
before it is causally sealed off from the phrase after — no amount of
backtracking past that seam can repair a failure on the far side, because
there is nothing back there bearing on it.

`FloorOnset`, the code that enforces `SeamBacktrackingLimit`, cannot tell
this case apart from the other one. It counts phrase-index distance only:
`Math.Max(0, phrase − SeamBacktrackingLimit)`. Many seams are NOT joint
rests — a suspension prepared in one phrase strikes into the next, a voice
sustains through a breath while others pause, an imitative entry overlaps
the boundary. At those seams the two phrases genuinely are linked, and a
tight limit can wall off a real repair — as measured last night, where
four-voice seed 8 exhausted its one allowed crossing under the C29 build.

Separately, he asked why a limit exists at all rather than searching for as
long as it takes, with the user notified and asked whether to continue. The
reason is the project's own hard invariant (ruling A4): the same seed must
produce the same output. A wall-clock timeout breaks that outright — the
same seed could solve on a fast machine and fail on a slow one. A STEP-count
ceiling does not: the search's bound is a count, not a clock, so two runs of
the same input always agree. He confirmed this approach.

**A qualification to A4 surfaced in this same discussion, and belongs on
record here:** "same seed ⇒ identical output" is not exactly true once the
blackboard's commissioning enters. `GregorianCantusFirmusCommissioner`
picks its cantus-firmus TEMPLATE by reading the live melody asset store
(`MelodyAssetManager.Instance`), not anything keyed by seed. The seed
governs generation FROM whichever template is picked, not WHICH template is
picked. Add, remove, or rename a store asset between two runs of the same
seed, and the commissioned cantus firmus can differ. Nothing in this plan
changes that; it is recorded so the plan's own determinism claims below are
not overstated the same way.

## Phase 1 — tell seams apart: shared-rest vs. continuous

**What it builds.** At engine build time, classify every phrase boundary by
one fact: does EVERY voice in the texture (every fixed voice and every free
voice's PLANNED window, where planned) actually rest across that boundary —
no voice sounding through it? This is computable from the same column/rest
data the engine already reads (`ContiguousWithPrev`'s per-voice test,
generalized across all voices at a boundary). Store it as a per-phrase-pair
flag alongside the existing `Phrase` index.

**What changes in the search.** `FloorOnset` treats a JOINT-REST seam as
free to cross — his verified logic says crossing it can never help solve
anything past it, so there is no reason to spend the user's numeric limit
holding it back, and no reason to let backtracking waste steps trying either
(a joint-rest seam becomes a hard stop in EITHER direction: nothing behind
it can be affected by, or affect, anything ahead of it). A CONTINUOUS seam
(at least one voice sounds through it) is exactly what `SeamBacktrackingLimit`
already governs today, unchanged in mechanism — only continuous seams count
against the limit.

**LIMITATIONS of Phase 1:**
1. A voice's PLANNED window (free voices not yet placed) is read from the
   request's texture plan, not a certainty — a free voice not yet composed
   could in principle still be given a rest exactly at a boundary the plan
   did not foresee. The classification is therefore a plan-time estimate,
   not a guarantee; measured wrong classifications (if any) are a defect to
   watch for at the gate, not assumed absent.
2. This changes search behavior at every seam that was previously counted
   against the limit but is in fact a joint rest — prior seeds may now solve
   where they exhausted before, or take a different path to the same
   solution. Every existing seed's output can move; stored audition
   impressions and sweep baselines go stale (as every C27/C29 phase's did).
3. It does not, by itself, raise what a continuous seam is allowed to cross
   — that is Phase 2.

## Phase 2 — BUILT 2026-08-08, scoped down to restart-only

What is written below this note is the ORIGINAL Phase 2 design (true
mid-search resume). It was not built as planned. During the build, exposing
`JointVoiceSearchEngine.Solve`'s already-built `Resume`/`CanResume`
mechanism to the UI turned out to require restructuring
`MultiVoiceComposer.Compose` — a large, heavily-tuned method (florid
register shifts, the C24 relaxation ladder, the C23 cantus-modification
retry loop) nothing had touched for this purpose before — so its post-solve
assembly work could run after a resumed engine call as well as a fresh one.
Asked whether to do that restructuring now, scope down to restart-only for
now, or something else; his answer: "better safe than sorry. Let's just do
2. and see if that's good enough" (restart-only).

What actually shipped: `JointVoiceSearchEngine.Resume`/`CanResume` are BUILT
and gate-tested at the engine level (two pinned regression tests) but wired
to nothing — a capability sitting ready, not dead code. The deployment-layer
change is smaller: a dead end in `ContrapuntalStylesWindow.Audit_Click` is
now an ACTIONABLE choice ("Try a new seed (seed + 1)" / "Stop") via
`MessageBoxLite.ShowChoices`, instead of a passive notice he had to act on
elsewhere. Choosing to retry re-deploys immediately at the next seed — A4
still holds for it, the same as any other seed.

The SeamBacktrackingLimit drawer control was initially removed as part of
this phase (see the original design below) on the reasoning that a higher
value is never worse once Phase 1 makes joint-rest crossings free. Measuring
the unbounded default against the standard gate showed that reasoning was
incomplete: the one seed that still fails (4-voice seed 8) took 10m45s to
fail unbounded instead of seconds bounded — the extra freedom did not
rescue it, only delayed the same failure. Reported and asked; his answer:
"I am back to thinking I want the user to be able to adjust it." The
control is RESTORED unchanged (default 1, 0–12 range, part of the saved
agent) — Phase 2 does not touch it after all.

### Original design (not built as such)

## Phase 2 — the step-ceiling checkpoint, replacing the raw numeric limit

**What it builds.** The user-facing `SeamBacktrackingLimit` slider (currently
a raw phrase-count number in the Miscellaneous bar, meaningless without
knowing which seams are continuous) is replaced by a STEP-count ceiling
already native to the engine (`EngineLimits.MaxSteps`, today a fixed
250,000, scaled per voice). When the search exhausts the ceiling —
`DeadEndCause.StepBudgetExhausted` already exists and already carries the
diagnostics needed — the dialog he described appears: the search tried N
steps and did not find a solution; raise the ceiling and continue, or stop.
Choosing to continue resumes the SAME search from where it left off (the
decision trail is already the engine's working state; no seed change, no
restart from the top) under a higher, explicitly recorded ceiling.

**Why this preserves determinism.** The ceiling is a number, recorded with
the piece exactly as the seed is. Same seed + same final ceiling ⇒ same
output, always — the dialog is a human pause in an otherwise identical,
reproducible run, not a source of new randomness or timing dependence.

**LIMITATIONS of Phase 2:**
1. This does not change the SeamBacktrackingLimit mechanism itself (Phase 1
   already narrowed what counts against it) — it changes how its cost is
   surfaced to him: as "the search is still working, allow more?" rather
   than a number he had to guess a musical meaning for.
2. A search that is going to fail no matter how high the ceiling goes (a
   genuinely contradictory set of given voices and rules) will still run to
   whatever ceiling he allows before failing — raising the ceiling has a
   real time cost, unbounded by this plan. The dialog reports steps taken so
   far so he can judge whether to keep going, but nothing here estimates
   whether more steps would help.
3. The four-voice scaled ceiling (750,000 measured) and the two/three-voice
   ceilings are current defaults, not re-derived by this plan — they become
   the STARTING point the dialog offers to raise from.

## Phase 3 — the fixed-melody audit: propose a change, or accept the violation

Design settled 2026-08-08, in direct conversation with him (his answers
lettered a–d, distinct from this document's numbered lists so either can be
cited without ambiguity). Still NOTHING BUILT — the design below is now
fixed; the engineering has not started.

**What it builds.** When a dead end is reported AND the voice at fault is
constrained by a FIXED voice (a supplied cantus firmus, or another already-
committed voice under C9-32's outer-then-inner order) — as opposed to a dead
end the search's own free choices caused — the dialog gains a second choice
beyond "raise the ceiling": let the user see and decide on the fixed voice
itself. It opens RIGHT AT THE POINT OF FAILURE (his answer d) — not a
separate surface visited afterward — so he can look at it, play the proposed
changes, and decide, with the piece's state at the failure still standing.
Two forms, both requiring his decision, never automatic:

- **Propose a change (his answer a).** The FIRST search is the wide one: the
  fixed voice is searched more broadly for a better fix — not limited to the
  exact column where the free-voice search died — using the same kind of
  reasoning the engine already applies when it looks for a culprit tone's
  resolution, but run outward from the fixed voice rather than confined to
  one column. Only when no better fix is found anywhere does the dialog fall
  back to proposing a change AT THE FAILING COLUMN specifically. He approves,
  edits, or rejects each proposed change before it is written; the changed
  passage should be playable from the dialog before he decides.
- **Accept the violation.** The search is allowed to write the specific
  refused candidate anyway, at THAT column only, with the violation it
  causes named and recorded — see provenance, below — never a silent bypass.

**Provenance (his answer b).** Every note in a piece carries a provenance
record — not only a log line, a fact ATTACHED TO THE NOTE, readable by
anything that later reads the piece. The project already has a `Provenance`
record for whole generated resources (`Models/Abstraction.cs`:
`SourceAbstractionId`, `Origin`, `Timestamp`, `Lineage` — attached today at
the RESOURCE level, e.g. `Provenance.Generated(Id)` in
`ContrapuntalAbstraction.cs`). This is new ground, not a reuse: nothing in
the engine currently carries provenance PER NOTE. The natural extension is
the same shape at note grain — an `OriginKind` value for an accepted
violation (and one for an approved fixed-voice edit), naming which rule was
overridden, its cost, and when/by whom the acceptance was made — carried on
the note itself so the Search Replay, the Inspector log, and any later
consumer of the piece all read the SAME fact from the SAME place, rather
than three separate tellings that could drift apart.

**Solved-with-violations eligibility (his answer c).** No restriction for
now — a piece carrying accepted violations is eligible for every use a clean
piece is (stored as a cantus firmus, compared against a clean solve,
whatever else the store allows). "If that doesn't work, we'll tighten it" —
his words. The per-note provenance record above is what would let a later
tightening rule find and exclude such pieces without a redesign, if one is
ever needed.

**LIMITATIONS of Phase 3:**
1. This is new interactive machinery, not a tuning knob — a genuinely new
   surface (what the in-place dialog shows, how playback of a proposed
   change works before commit, how a mid-search edit to a fixed voice
   re-enters the search without restarting it from scratch). Scope and
   screens are still undesigned in detail; this plan now names the shape and
   the four decisions above, not the pixel-level UI.
2. The wide search for a better fix (answer a) is a genuinely harder search
   than anything Phase 3 otherwise needs — it has to explore the fixed
   voice's own alternatives, not just react to one failed column. Its cost
   and its own possible failure mode (finding nothing better anywhere) are
   unmeasured; the column-local fallback exists exactly because the wide
   search is not guaranteed to succeed.
3. Per-note provenance is a data-model change that reaches beyond this one
   feature — every code path that reads or writes a note (serialization,
   the piano roll, Search Replay, any future analysis pass) needs to know
   the field exists and at minimum not silently drop it. This plan does not
   enumerate every touched site; that enumeration is part of the eventual
   build, not this design.
4. Both forms apply ONLY to dead ends implicating a fixed voice. A dead end
   caused by the free voices' own choices (the ordinary case, most dead
   ends today) is unaffected by Phase 3 and stays on Phase 2's ceiling
   dialog alone.
5. Every accepted or edited change is per-piece, per-run — it does not alter
   the original fixed-voice asset in the store. Whether he ever wants a
   change to feed back into the stored cantus firmus itself is a separate,
   later decision, not assumed here.
6. No restriction on solved-with-violations pieces (answer c) means nothing
   today distinguishes a violation-bearing piece from a clean one AT THE
   POINT OF USE — only at the point of inspection (the provenance record,
   if someone looks). If he later wants tightening, that is new filtering
   logic wherever pieces are selected for reuse, not assumed built here.

## Order and gates

Phased, each measured before the next, per his standing rule — no phase
begins before the previous phase's numbers and (where applicable) his
audition are in:

1. Phase 1 (seam classification) — measurement gate: the C27/C29 sweep
   textures and seeds re-run; report how many previously-limited seams
   reclassify as joint rests, and whether previously-exhausted seeds now
   solve.
2. Phase 2 (step-ceiling dialog) — measurement gate: confirm the dialog
   fires at the existing StepBudgetExhausted path with no change to solved
   outputs when the ceiling is left at today's default; his audition of the
   dialog itself.
3. Phase 3 (fixed-melody audit) — a design/scope conversation with him
   BEFORE any code, since its LIMITATIONS above are still open questions,
   not settled decisions.

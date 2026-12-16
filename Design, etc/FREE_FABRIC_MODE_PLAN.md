# The free-fabric mode: the planner owns the clock

**Status: BUILD ORDERED 2026-08-10.** Written 2026-08-09 under ruling C34.
This document fixes the DESTINATION so that the four C34 items (the seam
half of the texture planner, the body-statement planner, the soggetto
rhythm, the positional measurements) are engineered against it and carry
over unchanged when the mode is built. The §7 questions were answered
2026-08-10 — **ruling C37** in `RULINGS.md` records the answers in his
words; §7 below carries the short form. Phase 1 (§6) is under way.

## 1. The ruling this serves

C34 (2026-08-09), his words: "In Palestrina's music, I hear no basis for
the chant owning the clock (though I would say it's likely the text
actually owns the clock but we don't have the text, and we don't care
about text), except in the few cases where he uses the chant as written."

Consequence: in the current build the chant's given notes fix the total
duration, the phrase spans, and every voice's rhythm lattice. That is a
standing structural simplification — correct for chant-as-written
cantus-firmus settings (C34's exception), wrong as a frame for the
imitative fabric. In the destination mode the PLANNER owns the clock:
point lengths, entries, cadence placement, and the total span are planned
values, with corpus statistics standing in for the role the text played
in the practice.

## 2. What the mode is

A deployment mode in which:

1. A **FormPlan** is computed first — a list of points of imitation. Each
   point carries: its soggetto (degree contour + rhythm, drawn from the
   C32 Phase A vocabulary; under paraphrase treatments the vocabulary is
   chant-derived, so the chant remains the SOURCE of subjects per C23
   without supplying the clock); its planned length in semibreves; its
   entry schedule (which voices, at which lags, at which pitch
   intervals); its cadence plan (degree, grade, evaded or complete); and
   its seam plan into the next point (which voice bridges, who rests
   when — the item-1 object).
2. A **silent scaffold** is emitted from the FormPlan: a rhythm-bearing
   given voice of semibreves spanning the planned points, sounding
   nowhere. The engine already supports exactly this
   (`FixedVoiceSpec.Sounding = false`, the C21 dissolved-cantus
   machinery: scaffold duties without sounding duties, no cantus channel,
   `CfChannelIndex = -1`).
3. The joint voice search runs unchanged against that scaffold. Free
   voices, figures, statement pins, cadence pins, seam plans — all the
   machinery of the current mode — operate on scaffold given-notes
   exactly as they operate on chant given-notes today.

## 3. Why this is cheap where it is cheap

The engine's seams are already clean for this:

- `JointVoiceSearchRequest` takes the fixed voice, the phrase spans, and
  the plans EXPLICITLY. Nothing inside the search knows the given voice
  came from a chant. The FormPlan replaces the chant→normalizer→
  PhraseSpanExtractor pipeline as the builder of that request; the
  request's shape does not change.
- The goal span (`CounterpointAgentDeployment`, today
  `cf.TotalChronons`) becomes the FormPlan's total.
- The planners already key on given-note indices within phrase spans,
  not on chant-specific data. The C32 vocabulary already separates
  "where figures come from" (the chant) from "where they are stated"
  (anywhere).

## 4. The lattice rule binding the four C34 items

**Every plan object built under C34 keys on given-note indices and
phrase spans — never on chant gap chronons, word/phrase breath
provenance, or the C12 normalizer's output shape.** Specifically:

- The item-1 **seam plan** is defined per boundary between consecutive
  phrase spans, whatever produced them. Its bridging/entry columns are
  planner-owned given-note columns, not "the chant's breath measure."
  (In the current mode the breath IS the seam's location; the plan
  object must carry the location, not assume it.)
- The item-2 **statement plans** key on (phrase span, position window
  within it).
- The item-3 soggetto rhythm comes from the vocabulary record, which is
  lattice-free already (degree contour + canonical rhythm).
- The item-4 measurements are expressed as position-within-
  inter-cadence-span — the same coordinate the FormPlan plans in.

## 5. What must generalize or be bypassed (the honest engineering list)

1. `CantusFirmusSemibreveNormalizer` (C12) and `PhraseSpanExtractor`
   word/phrase breath classification (C15/C18.3) — chant-specific;
   bypassed in this mode. Word breaths do not exist here; articulation
   between points is the seam plan's decision, not a gap in the given.
2. The C24 cantus-adherence slider's stations assume the chant's own
   span. Under free fabric, adherence must be REINTERPRETED: how much of
   each point's material derives from the chant phrase (subject only →
   subject plus interior statements → chant tones threaded as pins).
   The two ends stay honest: 100 ("chant exactly") is only meaningful in
   the chant-clocked mode — at 100 this mode hands over to that one.
   [OPEN QUESTION §7.3]
3. Phrase/cadence flags, phrase-final tones, note-end clamps: already
   scaffold duties; the FormPlan sets them per point.
4. `MultiVoicePiece.CantusFirmus` stays EMPTY (dissolved semantics); the
   structure tree's CF branch stands for the source chant as it does
   under C21.
5. The ISS-141 seam accounting (joint-rest seams free) interacts:
   elided seams are NOT joint rests, so they count against
   `SeamBacktrackingLimit`. With few or no general pauses, long
   continuous spans raise backtracking cost — the compute risk below.

## 6. Phasing (when its build is ordered — not now)

- **Phase 1 — parity harness.** FormPlan with a single point whose
  length and phrase span exactly mirror a chant phrase; scaffold
  emitted; engine output compared against the chant-clocked mode on the
  same pins. Gate: the machinery runs; solve rates measured.
  **BUILT + MEASURED 2026-08-10** (`Form/FormPlanning.cs`, the
  `FreeFabricParityHarness` test, gated on
  `ZYLAFAUN_FREE_FABRIC_PARITY`): chant seeds 1–7 × their mirrorable
  phrases × engine seeds 12345/2002/777 = 174 single-phrase pairs;
  **174/174 solved in both arms, planned closing tones agree 174/174**;
  the free-fabric arm costs about double the steps (mean 45 vs 22) at
  ~1 ms wall time. 110/284 phrases skipped — no soggetto under the C32
  eight-note phrase minimum. **GATE ACCEPTED 2026-08-10 (C39.1).** The
  scaffold's interior filler tone (the finalis) is a ruled interim
  (C39.2) until the line-shape machinery plans a real internal line;
  the eight-note minimum stays, judged by Phase 2's measured
  subject-reuse rate against the corpus's 10.9% (C39.3).
- **Phase 2 — multi-point form.** Point lengths drawn from the corpus
  (inter-cadence gaps: median 16 quarters, p10 4, p90 48; ~4.3
  suspension cadences per 100 quarters), entries per the §9 numbers,
  cadence degree plan per §2.8 (final 44%, 5th 21%, 4th 15%), evasion
  per §2.7, seams elided per the item-1 machinery. Gate: corpus-fit of
  spacing/entry/texture statistics + solve rates + compute times.
  **BUILT + MEASURED 2026-08-10** (`Form/FormPlanner.cs` — corpus-table
  draws for lengths / cadence degrees / the §9.1 subject sequence, the
  ending per C37.1; `FreeFabricFormHarness`, gated on
  `ZYLAFAUN_FREE_FABRIC_FORM`): seven-point forms, chants 1–7 × engine
  seeds ×3 = 21 forms, **21/21 solved**, mean 1,085 steps / 34 ms,
  worst 4,521 steps / 113 ms — the LIMITATION-3 compute risk did not
  materialize at this scale. Corpus fit: lengths p10 4 / median 4 /
  p90 10 against 1/4/12 (the low end is the documented soggetto+close
  floor truncation); subject repeats 7.5% against the census 10.9%;
  cadence degrees 49/24/7.5/20 against 44/21/15/20; evasions 61%
  against 58%; planned rests 25% against the 27% rate. Bridges are
  structurally ZERO here: points abut, and the item-1 bridge fires
  only across a nonzero gap — elision replaces bridging until planned
  inter-point gaps exist. His gate review: LOOSE_ENDS 0w.
- **Phase 3 — chant threading.** The reinterpreted adherence dial
  (§7.3): chant tones as pinned material inside points.
- **Phase 4 — corpus validation** against PALESTRINA_CORPUS_HEURISTICS
  §§2.9, 8.3, 9 plus the item-4 positional tables.

## 7. The gate questions — ANSWERED 2026-08-10 (ruling C37)

1. **How a piece ends: a weighted seeded draw at the corpus
   proportions** (suspension cadence on the final 28/37; plagal-type
   extension). *[2026-10-25: in the enlarged corpus those proportions are
   the last suspension cadence on the final in 967 of the 1,276 movements
   that have one (75.8%), and the plagal-type extension in 5.7% to 9.7%
   of movements, which the heuristics called "often" until 2026-10-24
   (heuristics §2.8; ISS-166 audit, ledger row CL-5, ruling 2). A draw
   at the corpus proportions means about one ending in ten or fewer,
   not "often".]* His standing caveat over every draw in this mode:
   marginal-distribution draws have no local context and are the
   accepted INTERIM mechanism — the destination is choice conditioned
   on what came before and what comes next, unbuilt and possibly
   unbuildable, but the goal.
2. **Piece length: the commissioned span of score is the primary
   authority.** The agent is asked to write counterpoint over a span
   that has fixed voices (which it manipulates only in conversation
   with the user, often not at all); the FormPlan's total is normally
   that INPUT, and the planner fits points into it. Generator use
   (no span given) is secondary; its length authority is a POINT
   COUNT (ruled 2026-08-10, closing the C37.2 open sliver).
   (Msrs/Secs stays dormant per C1.)
3. **The adherence dial = chant-derivation depth, with DISCRETE
   thresholds.** Direction of §5.2 confirmed; 100 hands over to the
   chant-clocked mode. The dial is not a smooth continuum: an early
   threshold enables migrating the cantus's pitches through different
   voices (the fourteenth-century practice); further discrete points
   await his word. Deviations from the cantus should eventually be
   inspired by musical concerns, not statistics alone.
4. **A third entry, "Free fabric," in the "Realization manner" list**
   (beside Fux and Style approximation).

## 8. LIMITATIONS

1. Point lengths and cadence degrees come from marginal corpus
   distributions — the text's actual role (syntax, declamation, rhetoric)
   is replaced by statistics. His "thin shadows" criticism applies at the
   form level and is accepted deliberately (C34: "we don't care about
   text").
2. Declamatory writing is out of scope: the corpus's homorhythmic blocks
   are text declamation (only **7.7%** border cadences, re-measured
   2026-08-16 on 1,319 movements at the corrected breve block minimum);
   **271 of 1,319 movements (20.5%) open on a complete triad** where the
   37-movement corpus gave 13/37. This mode writes the imitative fabric
   only.
3. Compute risk is real and unmeasured: elision removes the general
   pauses that today give backtracking cheap seams (ISS-141 accounting).
   Failure rates and compute times are gates at every phase — his
   stated priority (2026-08-09: simple problem sets first, to see
   failure rates and compute times).
4. ISS-138 (line shape) and C28 (harmonic regions) are separate work;
   this mode inherits whatever state they are in.
5. The chant-clocked mode remains, unreplaced, for chant-as-written
   settings (C34's exception) and for everything already gated on it.

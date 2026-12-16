# C34 item 1 — the seam half of the texture planner

**Status: PLAN — awaiting his answers to §8 before any build.** Written
2026-08-09 under ruling C34 item 1 ("the texture planner's seam half —
elision, planned rests, the corpus evasion mix — plus the ISS-133 entry
repairs"). Destination-compatible per `FREE_FABRIC_MODE_PLAN.md` §4: every
plan object here keys on phrase-boundary indices and given-note indices,
never on chant gap chronons.

## 1. The absence this corrects

His report (2026-08-09, on the seed-12345 four-voice generation): "things
are chopped up into these independent sounding phrases." Measured on that
piece: 135 semibreves of music containing **22 moments where all four
voices are silent at once** — 14 of them the full one-semibreve
inter-phrase breath, 8 the word-breath crotchet — and at every one of the
22, all four voices end together within the final minim. Every phrase
closes fully, waits, and the next begins. This is the built seam behavior:

1. The C12 inter-phrase breath is one semibreve of TOTAL silence — no
   free-voice columns exist in it (except injected Form B breath columns),
   and note-end clamps stop every voice at the phrase's last given note.
2. The cadence planner plans EVERY phrase as a genuine close (evasion was
   explicitly deferred at C20.2 — "interior = all Weakened-complete until
   the texture planner". The planner's grades today: Full, Weakened —
   both are completions).
3. Every phrase opens its own point of imitation (the every-phrase
   first-audition choice), so each stop is followed by a fresh start.
4. C26 (silence breaks the line) makes each phrase grammatically
   self-contained as well — correct in itself, compounding here.

## 2. The corpus targets (PALESTRINA_CORPUS_HEURISTICS.md, cited not copied)

**Re-quoted 2026-08-16** from the 1,319-movement corpus and the ISS-164 repairs; the plan below
is unchanged by the new numbers, but the gate values in §5 were fitted to the old ones.

- §2.7 evasion: **63.0% of cadential preparations do not complete**
  (16,725 evaded against 9,806 completed). The mix, as a share of the
  evaded: cantizans deflected **30.6%**, lower voice RESTS at the
  resolution moment **23.1%**, lower voice leaps **23.1%**, steps up
  **14.6%**, restruck **7.0%**.
- §2.8: the movement's LAST suspension cadence is on the final in **967 of
  the 1,276 movements that have one (75.8%)** — the ending is where
  completion lives. (28/37 = 75.7% in the old corpus, which is as close as
  two independent samples come.)
- §8.3: full ensemble sounds **80.8%** of the time; one voice resting
  **11.7%**; two or more **7.6%**. The low pair rests most, the inner alto
  least. **83.8% of consecutive reduced sections use different subsets —
  the resting voice rotates**, and more strictly than the old 73%. A
  reduced section runs a median of 20 quarters, two and a half bars of
  4/2. *(Until 2026-10-25 this read "a median of five bars", the 20
  quarters counted in the old transcription's four-quarter bars;
  heuristics §8.3, ISS-166 audit, ledger row RP-1.)*
- §9: entry lags **median 12 quarters on the SEMIBREVE grid** (4, 8, 12,
  16, 20, 24 — the old "median 7 on the even grid, 2/4/6/8/10/12" is the
  same music in halved transcription units, §1.1); median 3 entries per
  point; entry order top-down, bottom-up, and mixed all occur, with no
  preference.
- §7.4: only **7.7%** of chordal blocks end at a suspension cadence — the
  general pause / block arrival is NOT the normal cadence approach.

## 3. The plan object

A pure planner (`SeamPlanner`, new file
`Services/Generators/Counterpoint/Texture/SeamPlanning.cs`; D78: model
side, deterministic function of (phrases, freeSlots, cadence plans, seed))
producing one record per boundary between consecutive phrase spans:

    SeamPlanEntry(
        int Boundary,                 // between phrase b and b+1
        IReadOnlyList<int> BridgeSlots,   // voices that SOUND through the seam
        IReadOnlyList<int> RestingSlots,  // voices whose rest is planned to extend
        CadenceEvasion? Evasion)      // null = the close completes as planned

    CadenceEvasion(int Slot, EvasionKind Kind)
    enum EvasionKind { Deflected, RestsAtResolution, StepsUp, Restruck }

Keyed on boundary index + given-note indices only (the lattice rule); in
the current mode the seam's LOCATION is the chant breath, carried on the
entry, never assumed.

## 4. The mechanisms

**(a) Evasion of interior cadences.** Per interior boundary, a seeded draw
at the corner rate 0.58 selects evasion and its kind from the §2.7 mix
(normalized over the four built kinds). Realization is pin-level work in
the CadencePlanner — different pinned tones, no new engine machinery:

- *Deflected*: the cantizans' resolution pin moves off the expected close
  (down a step onto the sixth degree — the clausula's standard deflection)
  while the other voices' pins stand.
- *RestsAtResolution*: the basizans voice's closing pin is REMOVED and its
  slot at the arrival is planned silent (the voice re-enters after).
- *StepsUp*: the lowest planned voice's close approaches from below by
  step instead of the fifth-fall.
- *Restruck*: the arrival tone is struck again as the FIRST tone of the
  next point's leading entry — the elision case; couples with (b).

The LAST phrase never evades (corpus §2.8; the piece final's formula and
C14.4 stand untouched).

**(b) Bridging the breath — elision in the chant-clocked frame.** The
vehicle already exists: the Form B machinery injects COLUMNS into the
phrase-breath gap (they classify to the upcoming given note, carry no
cadence flags, and emission handles them — proven by C20.5). The seam
plan generalizes this: for each BridgeSlot, columns are injected in the
breath and the voice is planned to sound through — either its cadence
tone held over the seam or the next point's pre-entry beginning in the
breath. A bridging voice is CONTIGUOUS across the seam, so C26 reads its
line as unbroken (correct: sound is continuity), and the ISS-141 seam
classification automatically grades the boundary CONTINUOUS rather than
joint-rest (it then charges SeamBacktrackingLimit — the accounted compute
risk, measured at the gate).

**(c) Planned rests with rotation.** The resting voice is a PLANNED fact
per seam region, drawn to match §8.3: mostly zero or one resting voice,
weighted toward the lower slots, with consecutive seams rotating the
subset (83.8%). This replaces "everyone happens to rest at once" with "one
voice rests on purpose while the others carry across."

**(d) The ISS-133 entry repairs** (in ImitationPlanning.cs):
1. `EntryDelayGivenNotes` default 1 → 2 (two semibreves; one semibreve is
   stretto, a marked device). ⚠ Re-quoted 2026-08-16: the corpus's median
   lag is **12 quarters = THREE semibreves**, not two, and the mode is 4
   quarters — the distribution is wide (4 ×2,826, 8 ×2,330, 12 ×2,195,
   16 ×2,053) rather than concentrated, which is the argument for the
   `EntryLagMix` seeded draw over any single default. Whether the default
   goes to 2 or 3 is the counterpoint thread's call.
2. **An abandoned entry keeps its ENTRANCE**: every `return null` in
   `BuildEntry` that today drops the whole entry instead returns an entry
   with the rest-to-entry-column intact and no pins — the voice still
   enters late and freely, never in the opening block. (Causes the
   measured simultaneous openings at 0/150/157/233 in the ISS-133 table.)
3. The minimum recognizable statement rises from 2 tones to 4 (a
   truncation below the floor abandons the PINS, not the entrance, per
   repair 2).
4. Where the phrase is too short for successive delays at 2 (the ISS-133
   coupling note: `MinPhraseGivenNotes = 8`, `cadenceStart = gLast − 2`),
   the last two voices enter PAIRED (together at one delay) — the corpus's
   real economy for tight room — rather than shrinking the delay.

## 5. What changes where (the honest engineering list)

- NEW `Texture/SeamPlanning.cs` — the pure planner + records (§3).
- `CadencePlanning.cs` — evasion realization at pin level; grade enum
  untouched (evasion is an overlay on a planned close, not a new grade —
  the D124 cadence-role tags keep meaning "what the plan intended").
- `ImitationPlanning.cs` — the four §4(d) repairs.
- `JointVoiceSearchEngine` — the gap-column injection generalized from
  breath tones to seam-bridge tones; a per-seam abandonment valve
  mirroring the entry valve (a refused bridge falls back to today's
  silent seam, histogram-counted, never a dead end).
- `MultiVoiceComposer` — computes the seam plan beside the cadence and
  imitation plans, from the same working chant, re-planned on every C23
  retry; hands it through the request.
- `JointVoiceSearchRequest` — gains `SeamPlans` (null = byte-identical,
  the standing pattern).
- D124 carriage: bridge/evasion tones carry their roles through the
  existing capture (cadence tags already say what the plan staged;
  no new vocabulary fields needed).

Determinism: all draws from a seed derived from baseSeed (the imitation
planner's pattern); same seed + same store ⇒ same plan.

## 6. Gates (standing methodology: commissioned CF per seed, no counts
override; 2v/3v seeds 1–7, 4v seeds 1–14)

1. Solve rates vs the current baseline (7/7 · 7/7 · 13/14 after ISS-141
   Phase 1) and wall time per solve — the compute risk is REAL: bridged
   seams charge the backtracking limit.
2. Seam statistics on the solved pieces: joint-silence count per piece
   (today ~22 per 135 semibreves; target: the general pause becomes rare),
   realized evasion fraction vs **0.63**, ensemble share vs **~81%**,
   rotation vs **~84%**.
3. The standing suite (2701/2702 baseline; ISS-131 the one red);
   null-plan byte-identity pinned.

## 7. LIMITATIONS (his order 2026-08-07: stated before building)

1. **Elision here fills the breath with sound; it does not remove the
   breath from the clock.** The chant still owns total duration and phrase
   positions (C34's named simplification); true time-compressed elision
   belongs to the free-fabric mode. If a seam still FEELS long with sound
   across it, that is the clock, not the bridge.
2. The draws use MARGINAL statistics (rate 0.58, the §2.7 mix) with one
   positional rule only (the last phrase completes). Position-conditional
   behavior — which degrees evade where, how evasion clusters — waits on
   item 4's tables (ISS-143 wires them when the palestrina thread
   delivers).
3. Realized statistics will undershoot the drawn targets: a bridge or an
   evasion the grammar refuses falls back to the silent seam / the full
   close (the abandonment valves). The gap between drawn and realized is
   measured at the gate, not assumed away.
4. The word-breath joint rests (8 of the 22 stops) are NOT this item's
   object — free voices can already sound across word breaths; those
   stops are texture-draw accidents that planned rests should reduce but
   are not planned against directly.
5. Every florid output changes again — seed outputs, stored auditions,
   and the sweep-hash baseline are all invalidated (he has said previous
   generations are disposable; the baseline is re-recorded at the gate).
6. Declamatory chordal blocks (§7.4's text-driven state) remain out of
   scope entirely.
7. The evasion kinds are four built approximations of clausulae behavior;
   "assorted leaps" (the corpus remainder) is not modeled.

## 8. Questions for him (gate the build)

1. Confirm LIMITATION 1's frame: in this mode the breath stays in the
   clock and elision means sounding across it. (The alternative —
   removing seam time — changes total duration and belongs to free
   fabric.)
2. The evasion draw: corner rate **0.63** over the five kinds, last phrase
   always completes — confirm, or set a different rate/mix dial. (All
   values land in the plans drawer as settable data per C20.6.)
3. Planned rests: weight resting toward the LOWER voices (corpus: low
   pair rests most, inner alto least) with **83.8%** rotation — confirm or
   adjust.
4. ISS-133 delay: default 2 given notes, with PAIRED entries as the
   short-phrase economy — confirm, or prefer fewer entries per point.
5. The SeamPlanEntry record shape in §3 — his data-model review (D124
   discipline: alternatives on request; the main alternative considered
   was folding seam facts into CadencePlanEntry, rejected because a seam
   is BETWEEN phrases and the cadence plan is inside one).

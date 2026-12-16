# The per-piece figure vocabulary and line-shape plan

Status: **RULED C32 (2026-08-08), NOTHING BUILT.** His decision, made in
conversation after the C29-surface audit: line shape (ISS-138's melodic
half) and imitation saturation are one build, and the structure is **a
per-piece figure vocabulary planned BEFORE the search that all voices draw
from** — the practice-shaped alternative, chosen over the smaller
forward-only alternative (figures discovered in already-committed voices
and answered only by voices not yet composed). His order: this document
first, his word on it before any code.

Related documents: `IMITATION_ENGINE_PLAN.md` (the built Stage 1/2 phrase-
opening machinery this plan extends, not replaces),
`PALESTRINA_CORPUS_HEURISTICS.md` §9–10 (the measured numbers cited
below), `FAITHFUL_FIFTH_SPECIES_PLAN.md` (the C27 figure-in-search
machinery the pricing layer rides on).

## 1. The two absences, and why they are one problem

What his audits found on the C29 surface: coherent opening (mm 1–6),
slow disintegration after, a foreground figure at m13 that belongs to no
context, and — with imitation turned ON — no audible imitation anywhere.

Both findings have the same structural cause.

- **Line shape** (ISS-138): every melodic judgment is local — note-to-note
  bans and prices, three-note cadence approaches. No object above the
  single note exists, so "the sum of cheapest-legal is shapeless."
- **Imitation**: the planner's subject comes only from the chant phrase
  head, is stated only at phrase openings, and dissolves immediately. A
  figure arising mid-phrase in a free voice's own search is structurally
  ineligible for imitation — there is no mechanism by which anything a
  free voice invents can recur.

What the practice actually does (corpus §9–10): a line is mostly **figure
statements** — a small stock of melodic-rhythmic shapes per point, stated,
restated at transpositions, exchanged between voices — with genuinely free
motion as connective material. 59% of phrase entries participate in points
of imitation; rhythm is preserved between paired entries 67.3% of the
time; the perceived sense of a line IS the recurrence. Local statistics
tuned in isolation would produce lines that wander more gracefully but are
about nothing; more chant-head pinning in isolation would decorate lines
that stay incoherent between the pins. The unit of line construction and
the unit of imitation are the same unit: the figure.

His salience criterion, from the audit conversation, is recorded as a
design input: a figure gains salience by its rhythmic DEPARTURE from the
prevailing motion (his example: quarter notes amid whole and half notes)
and by its RETURN to that motion — and salient figures are exactly what
should be imitated.

## 2. The ruled structure (C32)

A **FigureVocabulary** is planned per piece, before the joint voice
search runs, by a pure planner (ruling D78: a function of chant, phrases,
mode, options, seed — no UI, no search state). Every voice draws from the
same vocabulary, so motivic commonality between voices is guaranteed by
construction, not hoped for — the reason this structure was chosen over
the forward-only alternative, where the last-composed voice's inventions
could never be answered.

Integration into the search is **priced, not forced** (the C25 pattern):
the existing hard machinery — the imitation planner's phrase-opening pins,
the cadence planner's closing formulas — stands unchanged as the skeleton;
the new layer shapes the search's candidate ranking in the phrase BODY so
that statements of vocabulary figures are rewarded and statement-free
spans accumulate pressure. The search remains free to write connective
material; solvability is not gated on any particular statement landing.

## 3. The model

### 3.1 A figure (data)

A figure is a rhythm-and-contour shape, 2–6 tones:

- a **rhythm sequence** in the engine's existing figure currency (the
  `GivenNoteRhythm` lattice the C27 Phase 2a search already draws from);
- a **degree contour**: the successive intervals in MODE DEGREES (the
  II.13.E modal-transposition discipline the imitation planner already
  uses — a statement at a new degree offset re-sings the contour on the
  mode's own scale, adjusting itself as a tonal answer does);
- **provenance**: which chant phrase and segment it derives from.

A **statement** of a figure is an exact realization: the contour at some
degree offset, the rhythm exact (with 2:1 augmentation admitted as an
option, off by default). Inversion, retrograde, and free variation are
deliberately out of Stage 1 (LIMITATION 4).

### 3.2 The vocabulary (data)

Per phrase, the vocabulary holds:

- the phrase's **soggetto** — the chant phrase head, exactly the existing
  subject (`SubjectToneCount` tones, default 4);
- its **head cell** (the first 2–3 tones) and **tail cell** (the last
  2–3) — the fragments the practice sequences and exchanges when the full
  subject will not fit;
- optionally (an open decision, §7a) **interior segments**: salient
  stretches of the phrase's interior, admitted by the same derivation.

Across phrases, the FIRST phrase's soggetto is additionally marked as the
piece's **head figure**, statable in any phrase — the corpus's cyclic
head-motive practice at single-piece scale.

Stage 1 derives from the chant ONLY (LIMITATION 2). The vocabulary is
deterministic per (chant, options, seed), logged to the Inspector one
line per figure, and — Phase A — readable in the studio so he can SEE
what stock a piece is built from before hearing it.

### 3.3 The named structural simplification (his sign-off)

The practice composes subject and counterpoint JOINTLY — a soggetto is
shaped by what it must combine with. This build separates them: the
vocabulary is fixed before the search and never adapted during it. His
choice of the vocabulary-first structure implies this, but the rule is
that it be named plainly: **plan-then-search is a staging of something
the practice does in one act.** A figure that proves contrapuntally
awkward is stated less (the pricing simply loses to the rules), never
reshaped. Adapting the vocabulary mid-search would be a redesign, not a
tuning.

## 4. Engine integration

### 4.1 The exposition stands

The imitation planner's phrase-opening entries (pins + prescribed shapes,
entry delays, Vorimitation) are unchanged. One connection is added: its
subject and the vocabulary's soggetto are the SAME object, so the
exposition states what the body then develops.

### 4.2 Statement pricing in the body (the core of Phase B)

Candidate ranking gains a statement term. Per voice, the search tracks
whether the trailing committed tones + the candidate under evaluation
realize a prefix of some vocabulary figure at some degree offset:

- continuing a statement in progress: discount;
- completing one: the full reward;
- a span with no completed statement: pressure that grows with span
  length, so saturation is sought where the rules permit it.

Engineering constraint, named honestly: the ranking context today reaches
two tones back (the enumeration memo is keyed on Onset/Prev/PrevPrev/
Positions/Figures). Figures of 2–6 tones need more trailing context, and
widening the key degrades memo hit rates — solve time WILL rise by an
amount unknowable until measured (LIMITATION 3). The Phase B gate
measures it.

### 4.3 Cross-voice answering (Phase C)

A completed statement in any committed voice — an earlier phase's voice,
or a frontier-committed span of a same-phase voice — opens an **answer
window**. Another voice completing the same figure inside the window
earns an additional reward, shaped by the corpus:

- lags on the even minim/breve grid, the §9 values (2, 4, 6, 8, 10, 12
  quarters; median 7);
- entry-interval weighting: unison/octave 40.4%, fourth-class 24.5%,
  fifth-class 21.3%.

Phase order bounds this (C9-32, outer voices first): an inner voice can
answer anything; an outer voice can answer only what stood before it.
Because all voices draw one vocabulary, RECURRENCE is symmetric even
where answering-at-a-specific-moment is not — the asymmetry the
forward-only alternative suffered piece-wide is here confined to the
answer bonus.

### 4.4 Salience shaping (his criterion, encoded)

A statement's reward scales with its rhythmic contrast against its
surroundings: a figure whose duration classes depart from the prevailing
motion around it (quarters against halves and wholes) and that returns to
that motion after earns more than one indistinguishable from its
background. This spends salience on purpose — the m13 problem inverted:
a foreground figure should exist BECAUSE it recurs, and recur because it
is foreground. The formalization of "prevailing motion" (the window, the
measure of departure) is drafted at build time and flagged [DESIGNER]
for his tuning.

### 4.5 Contour pricing (the ISS-138 melodic half, Phase D)

Phrase-level shape terms fitted to corpus §10.11–13, priced not forced:

- one peak per phrase per voice (corpus: single peak **57.6%**), placed
  early (median **0.286 of elapsed time**, or **0.278 by note ordinal** —
  two different measures, and a window in note indices wants the second),
  left by step (**71.7%**);
- a per-piece ceiling and floor touched sparingly (median 3 touches per
  movement); compass held near a tenth (median 14 semitones);
- an oscillation penalty for aimless direction reversal across a phrase.

Ordering rationale: recurrence (B/C) before contour (D), because contour
constraints on shapeless material tune the wrong thing — the material the
contour disciplines should first BE something. The order is swappable on
his word.

## 5. Order and gates

Phased, each gated on measurement and his word before the next
(his standing rule):

- **Phase A — the vocabulary exists.** Model + planner + Inspector lines +
  studio readout. No engine effect; every output byte-identical. Gate:
  the vocabulary is visible, deterministic, and he has looked at one.
  **BUILT 2026-08-08 (the Inspector half)** on his "proceed":
  `Services/Generators/Counterpoint/Figures/FigureVocabularyPlanning.cs`
  (MelodicFigure / FigureVocabulary / FigureVocabularyOptions /
  FigureVocabularyPlanner — pure, deterministic, seed reserved), planned
  once per florid composition from the ORIGINAL chant (a C23 tone
  modification never silently shifts the shown vocabulary) and logged
  one line per phrase under the Inspector category "FigureVocabulary".
  His §7a/§7b answers are in: interior segments admitted (melodic
  salience scoring, [DESIGNER]-flagged for his tuning — the normalized
  chant has no rhythm to be salient WITH), and figure identity carries
  canonical rhythms ready for 2:1 matching in Phase B. 7 pinned tests;
  suite 2659/2660 (ISS-131 the red). The STUDIO READOUT is deliberately
  not built yet — its placement is his call, asked alongside this build.
- **Phase B — body saturation.** Statement pricing wired into ranking.
  Gate: tones-inside-completed-statements share measured across the
  standard sweep (the corpus's 59% entry participation is the reference
  point, not a promised target); solve rates not regressed; solve-time
  cost measured; his audition.
  **BUILT AND MEASURED 2026-08-09 — the soft posture is structurally
  capped; the LIMITATION-1 escalation decision is now his.** What was
  built: the vocabulary rides the request (null = byte-identical, suite
  pins it); statement pricing applies POST-MEMO in `Enumerate` (base
  ranks stay memoized, hit rate untouched) on BOTH decision kinds — the
  pitch candidates (continue/complete discounts) and the figure-shape
  draws (durations that would advance a figure) — body columns, florid
  voices only; the solved piece carries a measured `BodySaturationReport`
  (same matcher as the pricing, one Inspector line). Two derivation
  corrections found by measurement: figure rhythms take SLOT lengths
  (the C15 breath rest folded back — a 3.5-minim breath-shortened value
  is unrealizable) and a CANONICAL REGISTER (halved until the longest
  value ≤ a semibreve, so the chant's own presentation is exactly the
  admitted 2:1 augmentation and free voices state figures at factor 1).
  The measurements, standard sweep: solve rates 7/7, 7/7, 14/14 and
  solve time unchanged at every setting; body saturation ~0% at draft
  discounts, at 5× discounts, and after the derivation fixes (completed
  statements rose 2 → 15, mostly the expositions now recognized — the
  identity works); an engine-level A/B pinned that the pricing DOES
  reach decisions (a crafted figure gets stated). The structural cause:
  a statement needs 3–4 CONSECUTIVE decisions (shape and pitch,
  interleaved) to each win against the whole rule field; independent
  per-decision discounts cannot chain that reliably at any magnitude
  that stays a price. The escalation this plan named (LIMITATION 1) —
  hard-planned BODY statements, pinned by a planner the way the
  exposition's imitation entries already are, with the proven per-voice
  abandonment valve bounding the dead-end risk — is a separate decision
  with real dead-end risk, NOT assumed: awaiting his word.
- **Phase C — answering + salience.** Gate: answered-statement counts
  measured; his EAR is the gate — the question this whole plan exists to
  answer is "do I now hear imitation," and only he answers it.
- **Phase D — contour.** Gate: peak-placement statistics against §10;
  his audition.

## 6. LIMITATIONS

1. Soft pricing raises the probability of audible imitation; it cannot
   guarantee it. If Phase C's audition finds it still inaudible, the
   escalation is hard-planned body statements (planner-pinned, like the
   exposition) — a separate decision with real dead-end risk, not
   assumed here.
2. Stage 1's vocabulary is chant-derived only: a chant with a dull head
   yields a dull stock. Freely invented figures (and their source — a
   seeded draw? his hand?) are a later stage needing his ruling.
3. Ranking-context widening degrades the enumeration memo; solve time
   rises by an amount unknowable until Phase B measures it.
4. Statement identity is exact (diatonic transposition; exact rhythm,
   2:1 augmentation optional). The corpus's 67.3% rhythm preservation
   means a THIRD of real paired entries vary rhythm — variation this
   stage cannot produce. Inversion/retrograde/free variation deferred.
5. Phase B changes every florid output irreversibly with respect to
   stored baselines and auditions; the sweep hash baseline is
   re-recorded at that commit.
6. Species (non-florid) voices are untouched; their rhythm contracts
   carry no figures.
7. The backtracking search can retract a statement it began; economy
   targets are statistical, never per-figure guarantees.
8. The vocabulary is fixed before the search and never adapted during it
   (§3.3 — the named structural simplification).
9. The HARMONIC-REGION half of ISS-138 (ruling C28: drift made salient
   or abandoned; the seed-12345 mechanics) is NOT addressed by this
   plan. It needs its own design; nothing here represents a region.
10. Text-driven figures (the Lassus word-figure tradition) are out of
    scope; the vocabulary is melodic-rhythmic only.

## 7. Open decisions — his answers (2026-08-08)

a. **Interior segments** (§3.2): ANSWERED — admit salient stretches from
   the interior of a chant phrase into the Stage 1 vocabulary.
b. **Augmentation**: ANSWERED — admit statements at doubled note values
   (2:1) from the start.
c. **Phase order**: ANSWERED — imitation (recurrence) before contour, as
   §4.5 argues.
d. **The saturation reference**: ANSWERED — he took option (2), the real
   corpus measurement, and it was RUN 2026-08-08 in the
   Zylafaun-palestrina thread (ISS-142; results folded into
   `PALESTRINA_CORPUS_HEURISTICS.md` §12, runbook at
   `Tools\PalestrinaCorpus\BODY_SATURATION_RUNBOOK.md` in that tree;
   the numbers reach this tree's copy at the next full merge). What the
   Phase B gate reads, from §12: the **n=4–6 band** — closed-stock
   ("top5") body saturation **20.8% / 13.8% / 10.1%**, open-stock
   ("exact") ceilings 75.0% / 52.7% / 35.7%; n=3 near-saturated,
   not informative. The measurement's statement identity matches this
   plan's (contour + rhythm, 2:1 augmentation admitted as the same
   figure), and its body definition — phrase tones minus the first 4
   (entry zone) and last 2 (cadential arrival) — is adopted for the
   Phase B gate so the two numbers stay commensurable. The corpus band
   orients the gate; his ear still sets the final target after hearing
   Phase B.

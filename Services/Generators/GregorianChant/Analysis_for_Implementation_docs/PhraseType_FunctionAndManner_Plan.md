# Phrase Type — Function & Manner: making the fine layer drive realization (ISS-071)

**Status:** Stage 0 (contract audit) — analysis only, no code paths touched.
**Origin:** asset "1" first phrase is a Deep Intonation but realizes as a bare finalis→tenor
fifth. Root cause: the fine `PhraseTypeKind` (40 contour contracts) collapses to the coarse
`PhraseComponentKind` (~12) at `MapPhraseTypeToComponent`, and **only the coarse layer reaches
generation.** The fine type's `(entry, behavior, target)` triple is read only by
`PhraseConformanceAnalyzer` (after the fact) and `InitialNoteHeuristic` (syllabic path only).

## Governing idea (settled with the user 2026-06-20)

Two layers, cleanly assigned:
- **`PhraseComponentKind` (coarse) = FUNCTION** (position on the arsis/thesis arch). **KEPT**, but
  becomes a *derived* projection of the fine type — it keeps driving obligations/cadence, never
  contour. (Decision 1: component kept-as-derived — user-confirmed.)
- **`PhraseTypeKind` (fine) = FUNCTION + MANNER + register.** Its `(entry, behavior, target)`
  triple becomes a real generative constraint.

We do **not** flatten 40→8 and do **not** write 40 special cases. We implement the *axes*; the 40
named types are curated cells in the `entry × behavior × target` grid and realize for free once the
axes are wired.

---

## The contract table (all 42 registry types)

Entry/target windows in final-relative scale degrees (0 = finalis). Windows:
SubFinalis −1..0 · Finalis 0 · Confinalis 2..3 · Tenor 4..5 · UpperAmbitus 6..8 ·
ModalAmbitus −1..8 · NonFinalis 1..8.

### Initial (9)
| Type | Entry | Behavior | Target |
|---|---|---|---|
| Intonation | SubFinalis | Ascent | Tenor |
| DirectRecitation | Tenor | Recitation | Tenor |
| Exclamatory | UpperAmbitus | Descent | Tenor |
| MetricHead | SubFinalis | Metric | Tenor |
| MelismaticIntonation | SubFinalis | Melismatic | Tenor |
| FinalisIntonation | Finalis | Ascent | Tenor |
| DeepIntonation | −1..1 | Ascent | Tenor |
| FormulaicInitium | Finalis | Formulaic | Tenor |
| MetricOpening | Finalis | Metric | Tenor |

### Medial (11)
| Type | Entry | Behavior | Target |
|---|---|---|---|
| StableRecitation | Tenor | Recitation | NonFinalis |
| Progressive | Tenor | Progressive | Confinalis |
| Elaborative | Tenor | Melismatic | NonFinalis |
| Parenthetical | 2..4 | Formulaic | 2..4 |
| AscendingMedial | Tenor | Ascent | UpperAmbitus |
| FormulaicMedial | Tenor | Formulaic | Confinalis |
| HighProgressive | Tenor | Progressive | UpperAmbitus |
| FormulaicRecitation | Tenor | Formulaic | Tenor |
| MetricRecitation | Tenor | Metric | NonFinalis |
| IterativeExtension | Tenor | Iterative | NonFinalis |
| OpenMelisma | ModalAmbitus | Melismatic | NonFinalis |

### Terminal (12)
| Type | Entry | Behavior | Target |
|---|---|---|---|
| Cadential | ModalAmbitus | Cadential | Finalis |
| Transitional | ModalAmbitus | Progressive | 0..4 |
| MelismaticSummary | Finalis | Melismatic | Finalis |
| Cauda | Tenor | Melismatic | Finalis |
| DirectCadence | Tenor | Cadential | Finalis |
| FormulaClosure | Finalis | Formulaic | Finalis |
| FormulaicCadence | Tenor | Formulaic | Finalis |
| FormulaicTerminal | ModalAmbitus | Formulaic | Finalis |
| ExtendedMelisma | ModalAmbitus | Melismatic | Finalis |
| DescentMelisma | UpperAmbitus | Melismatic | Finalis |
| HalfCadence | Tenor | HalfCadence | Confinalis |
| StrophicRepeat | Finalis | Iterative | Finalis |

### Connective (5)
| Type | Entry | Behavior | Target |
|---|---|---|---|
| Bridge | ModalAmbitus | Formulaic | Tenor |
| Iterative | ModalAmbitus | Iterative | ModalAmbitus |
| ProgressiveBridge | Tenor | Progressive | ModalAmbitus |
| FreeMelisma | Tenor | Melismatic | ModalAmbitus |
| MelismaticBridge | ModalAmbitus | Melismatic | ModalAmbitus |

### Special (1) + Free composition (4)
| Type | Entry | Behavior | Target | Note |
|---|---|---|---|---|
| Climactic | UpperAmbitus | Virtuosic | UpperAmbitus | |
| Inventio (Initium Ficta) | SubFinalis | Ascent | Tenor | = Intonation contract |
| MediatioInventa (Mediatium Ficta) | Tenor | Recitation | NonFinalis | = StableRecitation contract |
| Terminatio (Finalis Ficta) | ModalAmbitus | Cadential | Finalis | = Cadential contract |
| Transitus (Transitus Ficta) | ModalAmbitus | Progressive | ModalAmbitus | = Transitus's own |

---

## Findings

### F1 — The 38 non-Ficta types are all genuinely distinct `(entry, behavior, target)` cells.
There are **no exact contract duplicates** among them. Pairs that look like synonyms differ on at
least one axis — e.g. the three Formulaic→Finalis terminals separate purely by entry register
(FormulaClosure=Finalis, FormulaicCadence=Tenor, FormulaicTerminal=ModalAmbitus), which is a real
gestural difference (where the close descends *from*). **This vindicates the user's instinct:** at
the contract level the distinct names ARE distinct functions-plus-manners; there is no redundancy to
prune. The only exact duplicates are the **4 "Ficta" free-composition types**, and those are
*intentional user slots* that default to a stock contract — keep them as customization handles, not
merge targets.

### F2 — "Behavior" conflates THREE orthogonal manner sub-axes (the key architectural finding).
The single `PhraseBehavior` enum mixes three unrelated kinds of "how":
1. **Contour trajectory** — how the line travels entry→target: **Ascent, Descent, Progressive,
   Recitation** (flat), **Cadential / HalfCadence** (resolving descent). A *walker contour bias*.
2. **Texture / density** — **Melismatic** (many notes per syllable) vs. the implicit
   syllabic/neumatic default. A *note-count / ornamentation* lever, orthogonal to direction.
3. **Source / repetition** — **Formulaic** (stock formula / cento) and **Iterative** (repeat/vary
   prior material). A *realization-source routing*, orthogonal to both above.
   (**Virtuosic** = density + high-register license; **Metric** = a syllabic/metric constraint, a
   texture+rhythm variant.)

So "implement the behavior axis" is really **three small mechanisms**, not one — and they plug into
three *different* existing subsystems.

### F3 — Each manner sub-axis already has a partial home.
- Texture/Melismatic ↔ the melisma / cento note-multiplier machinery.
- Source/Formulaic + Iterative ↔ `FormulaMemory` + the centonization path.
- Cadential / HalfCadence ↔ the existing cadence-closure policy.
- Recitation ↔ the tenor-lock recitation already generated.
- **The genuinely missing piece is the contour-trajectory bias (Ascent / Descent / Progressive)** —
  which is exactly what makes DeepIntonation fail today. The walker has the right insertion point:
  `PhraseTypeRegisterPolicy` + the walker's `RegisterTrespassDecay` already apply soft, seeded,
  fine-type-aware weights — a directional bias is the same shape of lever.

### F4 — Behavior population (build-priority signal).
Melismatic 9 · Formulaic 8 · Ascent 4(+1) · Progressive 4(+1) · Metric 3 · Iterative 3 ·
Recitation 2(+1) · Cadential 2(+1) · Descent 1 · HalfCadence 1 · Virtuosic 1.
Density (Melismatic) and Source (Formulaic) dominate by count — but they mostly **connect existing
machinery**, whereas the contour-trajectory behaviors are fewer yet **carry the audible bug and have
no home**. Priority follows *audible deficit*, not raw count.

---

## Refined staged plan

- **Stage 0 — DONE (this doc).** Contract audit; three-manner decomposition; Decision 1 confirmed.
- **Stage 1 — Inert plumbing.** Resolve each phrase's `(entry, target)` generation-side via the
  existing `PhrasePitchWindowResolver` (analyzer parity), and thread the fine `PhraseTypeKind` +
  resolved windows + `PhraseBehavior` into `MelodicSegmentRequest`, tagged with **word
  position-in-phrase** (first/interior/last). Nothing consumes them → byte-identical. Wiring tests.
- **Stage 2 — Entry & target (the cheap axes), gated.** First word's initial note into the entry
  window (generalize `InitialNoteHeuristic` onto the default path); last word's final note biased to
  the target window (extend cadence pull). Soft, seeded, default-off. Acceptance = analyzer
  entry/exit conformance + re-walk on miss. **Fixes the Deep Intonation by itself.**
- **Stage 3 — Manner, split by F2:**
  - **3a Contour trajectory** (Ascent/Descent/Progressive; Recitation=flat) — a soft directional
    bias in the walker, sibling to `RegisterTrespassDecay`. *Highest value (the audible deficit).*
  - **3b Texture/density** (Melismatic, Metric) — wire to the melisma/note-count machinery.
  - **3c Source/repetition** (Formulaic, Iterative) — route to `FormulaMemory`/cento.
  - Each behavior a build+test-gated sub-stage; surface-affecting ones get a listening check.
- **Stage 4 — Cleanup.** `MapPhraseTypeToComponent` becomes a derived FUNCTION tag only (no longer
  the contour authority). No synonym merges needed (F1) beyond documenting the Ficta slots.
- **Stage 5 — Flip defaults / retire the gate** after parity + listening. Bonus: the morphology
  checkbox becomes audible (distinct fine types now realize distinctly).

## Stage 3a design — settled with the user (2026-06-20)

**Ascent is graded, not either/or; net-upward, not monotone.** A strict staircase sounds
mechanical and re-introduces the triad-arpeggio it would climb through. Model the trajectory as a
soft, gradeable lean (sibling to the walker's `RegisterTrespassDecay`), net-upward with local slack.

**Intonation is a short bridging pickup, not a phrase-long climb.** Per the user's *in-tonare* +
mode-declaration gloss: the figure is *n* preparatory pitches bridging a note near the final up to
the **tenor-onset**, then recitation takes over. Abstract it text-divorced as "reach tenor within
*n* pre-pitches," *n* set by syllables/density — NOT a fixed note count.

**Leap-vs-fill of the bridge ≈ f(modal gap, pre-pitch budget).** The two interact:
- **Gap is modal** — authentic tenor is a *fifth* above the final, plagal a *third*; the
  mode-declaring interval IS the gap to cross.
- **Budget is density** — syllabic → 1–2 pre-pitches → can't fill a fifth → leap; melismatic →
  a neume's worth → room to fill stepwise.
Leap-probability rises as budget falls short of the gap (probabilistic around the boundary). The
intonation's leap is the **licensed** one — it lands on the tenor, a structural tone (the grammar's
"a fifth must land on a structural tone"), categorically unlike the suppressed C-F-A foreign
arpeggio (ISS-061). No special case needed; the consistency falls out.

**Synthesis — density MODULATES the trajectory's fill granularity; it is not a parallel axis.** The
Stage-0 split (contour-trajectory / texture-density / source) over-separated the first two: density
is a *parameter to the one trajectory engine* (inputs = gap, target, density), deciding step-vs-leap
fill, not a separate post-pass. This simplifies Stage 3.

**Density source = the unit's up-front genre/texture profile** (antiphon vs gradual is broadly
syllabic vs melismatic *by kind*), read before realization — no running look-ahead. See the deferred
complication below.

## Open items needing the user's musical judgment (before Stage 3)
- Where the *Intonation* default sits on the smooth↔florid axis (sets the monotonicity-tolerance
  default); "Progressive" gentle-drift vs. "Ascent" climb; whether Descent is rare-by-design.
- Density targets for Melismatic (notes-per-syllable range) and what "Metric" constrains.
- Whether Formulaic should *prefer* a stored formula or *require* one (fall through if none).
- **Deferred (logged in ISSUES.md):** the density/texture property that conditions trajectory fill
  is read from historical-genre presets, which are only *starting points*. The Ficta/Inventio
  user-defined phrase types must let the user define their own "genre" and assign such properties
  (density/texture) to it, so the conditioning works for custom genres — not just the historical
  table. Stage 3a reads the existing up-front texture property; per-custom-genre authorability is a
  later capability, not in this stage.

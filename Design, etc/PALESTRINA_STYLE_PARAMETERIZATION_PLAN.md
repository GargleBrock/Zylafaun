# Palestrina style parameterization plan

Written 2026-08-06 for **ISS-093**. Input: `PALESTRINA_CORPUS_HEURISTICS.md` (the measured
constraint list, items 1–35 cited below by number). Target: the Counterpoint Agent Studio
(worktree `Zylafaun-ctp`, branch `wip/counterpoint-agent-studio`) — **all implementation
happens in that tree**; this document travels there by the periodic merge. Nothing is built
by this document; §10 lists the decisions that gate each phase.

---

## 1. Where the Palestrina identity already lives in code

- `Services\Generators\Counterpoint\Idioms\StyleSettingsPresets.cs` — `BaselineR`
  ("Renaissance strict — the Jeppesen reading of Palestrina") is the rule-weight bag shared
  **by reference** between the `Classical polyphony` and `Roman school` presets, and the file
  records the standing rule: *Baseline R must stay the same data as the ISS-093 Palestrina
  corner when that research lands.* The corpus numbers are that research. No new style label
  is needed: `Roman school` already carries `StationRef: "Triangle:Palestrina"`
  (`Views\Controls\StyleTimeline\DiatonicModalityStyleCatalog.cs`), and the future triangle's
  P corner is defined to be this same data.
- `StyleFloridShapeChooser.ByStyle` holds a `Classical polyphony` entry (rhythm-shape draw
  weights). **`Roman school` is absent from `ByStyle`**, and membership is the gate for
  florid realization (`RealizationMannerPolicy.StyleAssignedSpecies`), so today Roman school
  does not realize florid at all — §10 Q4.
- `StyleSettingsPreset.FloridProfile` is the one existing style-owned typed parameter block —
  the pattern §5's new blocks follow.

## 2. Units: corpus ↔ engine

**CORRECTED 2026-08-16 (after the 2026-08-15 corpus enlargement, heuristics §1.1).** The
doubling rule below governed the OLD 37-movement MIDI corpus, whose transcriptions notated
the original minim as a quarter note. The enlarged corpus (1,319 movements, Humdrum kern) is
in **original mensural values — 4/2, the minim a half note — which is the engine's own
convention** (the engine, after C12 normalization, holds the cantus firmus in whole notes
and free voices in quarters/halves/wholes). So, for every number taken from the REWRITTEN
heuristics documents: **durations cross to the engine UNCHANGED — do not double them.**
Corpus "strong minims" (4/2 beats 1 and 5) = given-note boundaries in the engine; corpus
"weak minims" = the engine's mid-given-note half position; corpus crotchet offsets = the
engine's quarter offsets.

The historical mapping, kept for reading anything fitted from the OLD documents (git
history at 5dd4ab9 and before) and for auditing values already baked into the engine
before the enlargement:

| original value | OLD corpus transcription (4/4) | engine |
|---|---|---|
| semibreve | half (2q) | whole |
| minim (the suspension unit) | quarter (1q) | half |
| crotchet | eighth (0.5q) | quarter |
| quaver (ornament unit) | sixteenth (0.25q) | eighth |

Under the OLD documents only: engine duration = 2 × the corpus-transcription duration.
**Every duration-typed value in `StyleProfiles.cs` and every §-citation in this plan was
written against the OLD documents** — their numbers are the old corpus's sample and the
old transcription's units, and refitting them against the rewritten documents is a
decision that belongs to the user (the C25 values were auditioned as built). The
`IsStrongPosition` mapping caveat stands unchanged (§10 Q5).

## 3. Three destinations, three parameter kinds

Every corpus constraint goes to exactly one **destination**:

- **D1 — an existing dial.** The number replaces a current value: a `BaselineR` bag row, a
  `StyleFloridShapeChooser` weight, a `CounterpointPlanSettings` default. No new machinery.
- **D2 — a new field in a style-owned profile block** on `StyleSettingsPreset` (§5), consumed
  by an existing engine/planner through a small new read.
- **D3 — a target for machinery that does not exist yet** (chiefly the texture planner,
  ISS-132(b), and a sonority-preference layer). The field is still declared in its profile
  block now, so the number has a home; the consumer arrives later.

And it is expressed as one of three **parameter kinds**:

- **K1 — a refusal** where the corpus cell is empty or nearly so (direct tritone/7th leaps 4 in
  624,804 intervals; parallel perfects 152 events in 427,025 both-moved motions; struck
  dissonance on the weak minim 5.3% of struck dissonant slices). Grammar, not taste. *(Until
  2026-10-24 this read "where the corpus cell is empty (0 direct tritone/7th leaps; parallel
  perfects 6 events in 22,140; struck dissonance on weak minims 7%)", the 37-movement corpus's
  figures; ISS-166 audit, ledger row RP-12.)*
- **K2 — a priced preference** (a weight-bag row or judge charge) where the corpus shows a
  strong but not absolute tendency.
- **K3 — a seeded draw distribution** where the corpus gives a mix of discrete outcomes
  (clausula forms, bass approaches, entry intervals, entry lags, resolution figures). The
  planner draws per event **from the seed tree**, preserving seed→output determinism — this
  is exactly the ISS-093 categorical-policy agreement of 2026-07-04.

**Provenance labeling.** A frequency that lands as a draw distribution is `[CORPUS]` as
measured. A frequency translated into a **cost** (K2) involves a hand-set scale even when the
rate is measured — label those `[DESIGNER-FROM-CORPUS]` (rate measured, cost scale designer).
Never label a hand-scaled cost as corpus-measured.

## 4. The mapping, constraint by constraint

Numbers refer to `PALESTRINA_CORPUS_HEURISTICS.md` §10. "Status" = what exists in ctp today.

> **The FINDING column was re-quoted 2026-08-16 from the 1,319-movement corpus** (it held the
> 37-movement figures, and §2 warned of exactly that). This was done in the
> palestrina-statistics thread, which owns the measurements. **Nothing in the destination,
> carrier or status columns was touched, and no proposed engine value was changed** — that is
> the counterpoint thread's half, per the standing folder split. Where a re-measured number
> makes a proposal below wrong rather than merely imprecise, the row carries a **⚠ RETUNE**
> note naming what moved and by how much; those are decisions for the ctp thread, and §6.1's
> `leap-recovery` and `cambiata` proposals, item 15's duration cap, and item 17's ornament
> scale are the four that need one.

### Cadence (1–7)

| # | finding | dest / kind | carrier → consumer | status |
|---|---|---|---|---|
| 1 | suspension formula rhythm: strong-minim strike **96.6%**, one minim long **91.8%**, arriving on the next strong minim **99.2%** | confirmation | CadencePlanner already stages exactly this | built ✔ |
| 2 | ficta mix: semitone with subsemitonium **81.8%** / phrygian **14.5%** / whole-tone bare **3.7%** | confirmation | per-degree ficta obligations already produce the mix degree-driven; the 3.7% says: no "ficta-less" option needed | built ✔ |
| 3 | resolution figure: plain **83.4%** / lower-neighbour ornament **~13%**; the 14 commonest figures cover 98.2% | D2 / K3 | `CadenceProfile.OrnamentedResolutionShare = 0.12` → CadencePlanner gains one optional ornament shape for the cantizans | small build |
| 4 | free lowest voice (5,186 of 9,806): bassizans **59.3%** / **steps up to the 6th degree 20.3%** — the deceptive family, and measured: 1,054 of 1,054 have a sixth above the final at the arrival — / enters from rest **9.7%** / steps down 4.3%. A kernel voice is itself lowest **47.1%** of the time. **These are bass APPROACHES in completed cadences, not evasions**; evasion is row 5 | D2 / K3 | `CadenceProfile.BassApproachMix` → CadencePlanner.PlanBass draws instead of fixed preference order | small build |
| 5 | evasion rate **0.63** + type mix (cantizans deflected 30.6%, lower voice rests 23.1%, leaps 23.1%, steps up 14.6%, restruck 7.0%) | D3 / K3 | `CadenceProfile.EvasionRate` + `EvasionMix` → the texture planner (evasion was explicitly deferred there, ruling C20.2) | planner unbuilt |
| 6 | degree plan: final **42.4%** / 5th **23.2%** / 4th **15.7%**, mode-adjusted (the per-Mass spread is large — §2.8) | D2 / K3 | `CadenceProfile.DegreeMix` — applies only where the system plans its own phrase finals (paraphrase freedom, future free composition); with a followed chant the degrees are given | mostly future |
| 7 | spacing median **4 bars = 32 quarters**, **2.0** per 100 quarters; consecutive cadences on the same degree 31.6% | D3 | `CadenceProfile.SpacingQuartersMedian` — form-level; no consumer while phrase structure comes from the chant. ⚠ RETUNE: the rate is 2.0 per 100 quarters in original values, not 4.3 — the old figure was per 100 transcription quarters, which are half as long | future |

### Line (8–13)

| # | finding | dest / kind | carrier → consumer | status |
|---|---|---|---|---|
| 8 | step **67.4%** corpus-wide; by voice POSITION (not rank — ISS-162) step **72.3 / 67.7 / 60.3** and fourths-and-fifths together **5.2 / 8.1 / 18.4** for outer-top / internal / outer-bottom | D2 / K2 | `MelodicProfile` per-role leap costs; the florid leap-cost table in `ModalRuleset` is voice-uniform and hard-coded today — new channel keyed on `CandidateContext.FreeIsBottomRegister` (exists) | small build |
| 9 | **4 tritone/7th leaps in 624,804 intervals** (0.001%); m6 ascending **99.1%**; octave ascent **2.6:1** | K1 confirmed + D2/K2 | `FloridMelodicBan` already refuses exactly the corpus-empty cells (ISS-132(a) signed ban corpus-confirmed). New: mild price on descending octave (`MelodicProfile.OctaveDescentCost`) | ban built ✔ |
| 10 | leap recovery: opposite direction **76.4%**; by size 4th 50.3 / 5th 33.2 / m6 70.4 / octave 58.8 recovered by opposite step | D1 / K2 | `leap-recovery` row: BaselineR 90 → **80** (the ISS-093 P-corner slider 0.90 was the estimate; 0.78 is the measurement). ⚠ RETUNE: the measurement is now 0.764, so the proposed 80 wants re-deriving from 76.4 rather than 78 | retune |
| 11 | phrase peak early (median **0.286**, identical for the top and internal voices), touched once **57.6%**, left by step **71.7%** | D3 / K2 | `MelodicProfile.Contour*` fields; the inert `single-climax` row (BaselineR 70) finally has its numbers; the engine has no phrase-contour judge yet. ⚠ `FloridProfile.ClimaxEarliest/Latest = 0.55/0.75` encodes a MID-LATE climax — correct for its current medieval users, WRONG for Palestrina if ever reused | machinery unbuilt |
| 12 | composition-fixed ceiling/floor, revisited (median 3 touches) | D3 | `MelodicProfile.CompassIsCompositionLevel` — window construction is per-phrase side-anchored today | future |
| 13 | compass a 9th to a 10th per movement (**median 14 semitones**, 12 at the top); tessitura a 5th to an octave, **7 / 8 / 10 semitones** by position | D1 confirmation | `VoiceWindowReachSemitones = 7` (C22) sits inside the measured tessitura band 7–10 — annotate as corpus-consistent | built ✔ |

### Dissonance (14–17)

| # | finding | dest / kind | carrier → consumer | status |
|---|---|---|---|---|
| 14 | struck dissonance NEVER on the weak minim (the **5.3%** cell); off-tactus = passing regime, held into the strong minim = suspension regime (**75.6%**) | D2 / K1-or-K2 | **new rule row `weak-beat-struck-dissonance`** in the treatment judge — the one genuinely new grammar rule the corpus discovered; the §2 metric mapping is settled now (durations cross unchanged) | small build |
| 15 | any dissonant vertical is short: **77.0% ≤ a quarter**, and **none over 4 quarters** | D2 / K2 | `SonorityProfile.DissonantVerticalCapQuarters` → sonority-duration charge (relates to the C23 spanned-column machinery). ⚠ RETUNE: in original values the hard cap is **4 quarters (2 minims)**, not 1 minim, and the 77% band is "≤ a quarter", i.e. half a minim — both halves of the old row meant transcription quarters | small build |
| 16 | vs-bass vocabulary: 4th **46.4%** > 2nd/9th **32.0%** > 7th **28.5%** >> tritone **6.2%** | D2 / K2 | per-interval license costs in the treatment judge; confirms `avoid-harmonic-tritone` 70 | partial |
| 17 | ornamental dissonance per 100 notes **by voice position**: outer-top **6.75**, internal **7.03**, outer-bottom **3.19**. It is one step at the bottom voice, not a gradient — the top and the internal voices ornament alike | D2 / K2 | `MelodicProfile.BassOrnamentCostScale ≈ 3` on ornamental licenses when `FreeIsBottomRegister`. ⚠ RETUNE: the ratio is **2.1×**, not 3×, so the scale wants ≈ 2 — and the dial is correctly keyed on the LOWEST voice alone, which the position measurement confirms and the old rank reading did not (it implied a four-step gradient that does not exist) | small build |

### Rhythm (18–20)

| # | finding | dest / kind | carrier → consumer | status |
|---|---|---|---|---|
| 18 | duration mix in original values — **minim 40.0% of notes, semibreve 25.1% (36.5% of time), semiminim 20.2%, fusa 1.4%** — plus the metric stratification (fusae off the tactus 99.6% — until 2026-10-24 this read 99.0%, the figure from before the motet's eighths stopped being counted as fusae; ISS-166 audit, ledger row RP-11 — minims always on a tactus position, 3q+ starting on one and 76.2% strong) | D1 / K3 | `StyleFloridShapeChooser.ByStyle` retune (§6.2) | retune |
| 19 | tactus syncope **7.3 outer-top / 6.6 internal / 4.4 outer-bottom** per 100 notes. **Do not use the sub-tactus figure** — at 4/2 it counts ordinary crotchet motion, not syncopation (§5, ISS-164) | D1 + D2 | the `SuspensionAttack` share in the shape weights carries this; per-role scaling (bass lower) with the §17 channel | retune + small |
| 20 | final-tenth slowdown, mean **2.62 → 3.51 quarters**; the opening is slightly slow too (2.87) | D3 | `RhythmProfile.ClosingSlowdown` — the shape chooser sees phrase position only, not movement position | future |

### Sonority (21–25) — all D2/D3: the engine has NO triad-aiming machinery today

The judge prices dissonance, spacing, and motion; nothing prefers a complete triad, a root
position, or a root motion. These five constraints define a new **sonority-preference layer**
(new style-valued rows or a judge extension — his ruling gates it, §10 Q6):

Re-quoted 2026-08-16 against the 1,319-movement corpus; the field names and the proposals are
unchanged, only the measured numbers beside them.

- 21 `SonorityProfile.TriadTimeShare` — measured **0.582** of all sounding time, **0.642** when
  at least three voices sound. ⚠ RETUNE, and it changes the FIELD not just the value: the
  maj/min mix must be keyed on the mode **FAMILY**, not on the mode — **major-leaning (Lydian,
  Mixolydian, Ionian) 0.712, minor-leaning (Dorian, Phrygian, Aeolian) 0.505**, a 20.7-point
  split against standard errors of 1.4. The six per-mode figures differ by 2–3 points inside a
  family against errors of 1.8–3.5, so a six-row `QualityMixByModeClass` would be fitting noise
  in four of its rows. The corpus mean 59.6% is the midpoint between the families and is usable
  as nothing (§6.2, re-cut by mode 2026-08-16).
- 22 `RootPositionShare` — measured **0.772** against first inversion 0.199 and six-four 0.029.
  First inversion = weak-beat stepwise-bass connective (struck on a strong minim 29.8% against
  root position's 44.4%; its bass leaves by step 65.2%), 6-4 tissue only, diminished in first
  inversion **86.3% of runs and 90.3% of the time** (the 86.7% printed until 2026-08-16 was a
  slice share, a third quantity — §6.3).
- 23 `DoublingPriority = root > fifth > third` — measured root **72.8%**, fifth **30.1%**,
  third **24.4%**; third-doubling is ordinary practice.
- 24 `RootMotionPrior` (n = **59,546**): 5th-class **48.8%**, steps **17.2%**, m3-down **9.8%**,
  M3 both directions 9.8%, m3-up 6.7%, semitone-up 5.4% (a measured succession prior of modal
  practice — NOT functional harmony; do not describe it as tonal). **Do not condition this one
  on the mode.** Across the six modes it runs 42.8–47.5% on the fifth-relation with errors of
  1.1–1.9, so the extremes are about two standard errors apart — at the edge of what the corpus
  resolves, against a 20.7-point family split in quality. One prior, shared (§15.6).
- 25 `DissonanceResolvesToTriadShare` — measured **0.831**; after a rest a voice enters onto a
  complete triad **96.3%**.

### Texture (26–31) — all D3: this is the texture planner's requirements spec

Ruling C20.7 queued the texture planner (ISS-132(b)); evasion and rest-holes were already
deferred to it. The corpus now makes its specification numeric — a `TextureProfile` block
holding: `StrictBlockTimeShare` **0.255** / `TolerantBlockTimeShare` **0.466**,
`BlockMedianQuarters` **11** (**~7** strict blocks per movement, median 3 chord changes each,
changes snapping to the strong minim 61.5%, one chord per ~2.86 quarters), the **switch
property** (medians per block: simultaneity **+0.50** voices/event inside, attack density **−0.50**, exact restore
after — no ramp), block placement bordering dissonant flow not cadences (**7.7%** end at one),
the strike-together/triad coupling (≥ 4 voices striking together → triad **86.5–94.8%**), and
the opening protocol (movements open on a single pitch class **72.9%**, first complete triad
median **~16 quarters** in, bare 5ths at double rate in the first tenth, saturation rising to
**68.6%** in the last decile and **72.8%** at cadences). Declare the block now; the planner
consumes it when built.

**A block is a triad run of at least a BREVE** (8 quarters), not a semibreve — settled on
evidence 2026-08-16 under ISS-164, because only the breve reproduces the 37-movement corpus's
three headline figures (25.5% against 25.6%, 7.7% against 9%, 46.6% against 50.0%; the strict
share read 25.4% until the 2026-10-24 re-run). The
semibreve reading is published in heuristics §7.1 as the bound; if the planner is ever fitted
to it instead, every number in this paragraph moves.

### Voices together (32–34)

| # | finding | dest / kind | carrier → consumer | status |
|---|---|---|---|---|
| 32 | crossing by pair kind, decided by the source's own part names (ISS-162): **equal-named 36.0%** of shared time inverted (median episode 6q, depth 5 semitones) / **unequal adjacent 5.8%** / **non-adjacent 1.3%** / top voice below the bass **0.01%**; cluster at the upper voice's phrase-end + the lower's entry | D3 / K2 | `TextureProfile.CrossingPolicy` per pair relationship; the `no-voice-crossing` catalogue row is an unwired placeholder today | future |
| 33 | contrary **56.5%** of both-moved motions; parallel 3rds **19.0%** and 6ths **4.9%** of both-moved motions in the ordinary sense (any third to any third); imperfect-parallel chains in that ordinary sense: **19,792, of which 89.6% run 2–4 and 10.4% longer, the longest 22** (heuristics §8.2 carries the full length distribution); parallel perfects **152 in 427,025 (0.036%)** — absolute; unison doubling a distinct legal device | D1 confirmed | `prefer-contrary-motion`, `limit-parallel-imperfects` — **his ruling 2026-10-24: the rule counts any third followed by any third (and sixth by sixth).** The built rule already does (`SameImperfectFamily` groups 3 and 4 semitones, 8 and 9) and charges a small cost per successive pair, with no hard cap; until 2026-10-24 this row said "chain cap 4 now measured", which described SAME-SIZE chains only (ISS-166 audit, ledger row TX-10). Any weight tuned to "chains of 2–4" should be checked against the distribution above. **Checked 2026-10-26 (counterpoint thread): no weight is tuned to chain length.** The rule charges the same cost for every pair, the second or the twentieth; Baseline R does not name the rule, so the Palestrina presets charge nothing for parallel imperfects; only Trecento (5) and Contenance angloise (0) name it, and no saved agent does (`CounterpointStyleAgents.json`, 2026-09-06). `NoParallelFifths/Octaves = 100` corpus-confirmed | built ✔ |
| 34 | full ensemble **80.8%** of time, one voice resting 11.7%, two or more 7.6%; the resting subset **rotates 83.8%**; the bass and tenor rest most; a reduced section runs a median of 20 quarters, **two and a half bars** of 4/2 (until 2026-10-24 this read "five bars", a unit slip; ISS-166 audit, ledger row RP-1) | D3 | `TextureProfile.SectioningPolicy` → texture planner. ⚠ RETUNE: **four fifths** full-ensemble, not two thirds — the 67.0% figure was measured before ISS-164 restated the activity halo in note values, and a planner fitted to it would thin the texture far too often | future |

### Imitation (35)

| finding | dest / kind | carrier → consumer | status |
|---|---|---|---|
| **60.6%** of entries imitative (26,497 of 43,753; 7,330 points, median 3 entries each) | D2 / K3 | `ImitationProfile.ImitativeEntryShare = 0.59` — the "Palestrina alternation dial" the plan-settings code comment already anticipates (today `EveryPhrase = true`). The measurement is now 0.606; the proposal is within a point of it | small build |
| lags on the **semibreve grid**, median **12 quarters**; the common values are multiples of four quarters — 4 ×2,826, 8 ×2,330, 12 ×2,195, 16 ×2,053, 20 ×1,301, 24 ×1,256 | D2 / K3 | `ImitationProfile.EntryLagMix` → seeded draw replacing fixed `EntryDelayGivenNotes = 1`. **In original values one semibreve is the grid unit**, so the old row's "2/4/6/8/10/12 corpus-q" is the same music at 4/8/12/16/20/24 | small build |
| entry intervals: unison/octave **37.3%** / 4th-class **24.7%** / 5th-class **23.7%** / other 14.3% | D2 / K3 | `ImitationProfile.EntryIntervalMix` → seeded draw replacing the fixed prime-first preference order. The 4th and the 5th are near-equal at scale where the small corpus separated them | small build |
| head rhythm preserved **70.3%**; entry order shows no preference (descending 1,749, ascending 1,935, mixed 3,646) | D2 | `ImitationProfile.RhythmPreservationShare` — a loosening dial; defer wiring | future |
| subject heads span exactly a 4th or a 5th **66.9%**, wind (**67.5%** change direction twice or more), open long-first **53.3%**; **1,296 of 1,319 movements** contain at least one point | D1 confirmation + D3 | `SubjectToneCount = 4` [DESIGNER] → corpus-consistent, re-annotate; `OpensImitativelyShare = 0.65` → form-level, future. ⚠ the head measurement describes **openings of 5–7 tones**, never whole subjects (§9.2's standing limit) | annotate |

## 5. The new style-owned profile blocks

Extend `StyleSettingsPreset` with optional typed records, following the `FloridProfile`
precedent — names proposed, subject to approval (§10 Q3): **`CadenceProfile`**,
**`MelodicProfile`**, **`RhythmProfile`**, **`SonorityProfile`**, **`TextureProfile`**,
**`ImitationProfile`**, with the fields named in §4. Every field carries its corpus number
and a `[CORPUS]` / `[DESIGNER-FROM-CORPUS]` tag in the declaration comment. Blocks are
declared complete (including D3 fields with no consumer yet) so the measured numbers have
one home; a null block means "the style states nothing" and every consumer keeps its
current behavior — existing styles are byte-identical by construction.

Note: the name `DissonanceProfile` is already taken (the sonority-tension asset read by
`SonorityTensionOracle`) — dissonance-treatment fields therefore live in `MelodicProfile` /
`SonorityProfile` rather than a block that would collide with that name.

## 6. Phase-1 concrete values (numbers into existing dials)

### 6.1 BaselineR bag retunes ([DESIGNER-FROM-CORPUS] unless noted)

**The corpus-ground column was re-quoted 2026-08-16 from the 1,319-movement corpus.** The
"proposed" column is untouched — it is the ctp thread's — but three rows now rest on ground
that moved far enough to want re-deciding, and they carry ⚠ RETUNE.

| row | now | proposed | corpus ground |
|---|---|---|---|
| `leap-recovery` | 90 | **80** | opposite-direction recovery measured **76.4%** (the 0.90 corner estimate → 0.764 measured). ⚠ RETUNE: 80 was derived from 78 |
| `cambiata` | 25 | **60** | ⚠ RETUNE: **659 events**, not 42. Still a small rate (0.1 per 100 notes) and almost perfectly off-tactus (97.1%), but a stocked figure rather than a handful of curiosities — a cost of 60 was argued from the handful |
| `anticipation` | (unlisted) | **85** | **460 events** corpus-wide, not 25 |
| `escape-tone` | 85 | keep | **1,502 events** (not 58) — still rare against 670,523 notes |
| `cross-relation` | 70 | **85** | non-cadential chromaticism essentially absent (not re-measured on the enlarged corpus — the analyzer has no cross-relation detector) |
| `suspension-7-6/4-3/2-3` | 10/10/15 | keep | ⚠ RETUNE: the order CHANGED. **7-6 ×6,003, 2-3 ×2,048, 4-3 ×1,755** — the 2-3 is now the second-commonest where the small corpus (277:120:93) put it last, so charging it the most of the three (15) contradicts the corpus |
| `passing-tone` / `neighbor-tone` | 10/20 | keep | **32,025 / 7,944 events** — order confirmed at scale (until 2026-10-24 the passing count read 32,023; ISS-166 audit, ledger row RP-10) |
| `no-parallel-fifths/octaves` | 100/100 | keep | **152 events in 427,025 both-moved motions (0.036%)** — [CORPUS]-confirmed absolute (until 2026-10-24 the total read 426,797; ISS-166 audit, ledger rows TX-9 and RP-12) |
| `avoid-harmonic-tritone` | 70 | keep | tritone vs bass only **6.2%** of dissonant time |
| `stepwise-preference` | 70 | keep (upper) | **67.4%** step corpus-wide, **72.3%** in the top voice; the bass exception is §4 item 8, not a bag value |
| `close-on-final` / `cadence-semitone-arrival` | 85/50 | keep | the CadencePlanner now steers these; rows are backstops (C18 lesson: a priced row pays, it does not steer) |
| inert rows `single-climax` / `dissonance-density` | 70/70 | keep, annotate | their target numbers now exist (**57.6%** single-touch peak; ornaments **6.75 / 7.03 / 3.19** per 100 notes by voice position) for when they are wired |

Because `Classical polyphony` and `Roman school` hold `BaselineR` by reference, both inherit
the retune, and preset-based agents that never deviated inherit it too (that propagation is
the deliberate preset design). The `CounterpointSweep` hash gate will move — re-baseline it
in the same commit.

### 6.2 StyleFloridShapeChooser retune

Fitting the shape vocabulary to the corpus note-duration mix — **semibreve 25.1% : minim 40.0%
: semiminim 20.2%** per notes, tactus syncopes **4.4–7.3 per 100 notes** by voice position —
gives approximately the values below. **This fit barely moved with the enlargement**: the small
corpus gave 25:38:19 against the full corpus's 25:40:20, which is the closest agreement anywhere
in this document, so the proposals stand as drafted.

| shape | now (Classical polyphony) | corpus-fit |
|---|---|---|
| SingleNote (semibreve) | 10 | **~45** |
| TwoNotes (2 minims) | 40 | **~30** |
| FourNotes (4 crotchets) | 25 | **~10** |
| SuspensionAttack (syncope) | 25 | **~15** |

Honest caveats: the corpus voices are all free (not composed against a semibreve cantus), the
vocabulary has no dotted-figure or fusa-pair shape (the dotted minim is 7.0% of notes and the
fusa 1.4%, both unrepresentable), and
a 45% semibreve draw may audition as too static — the fit is [DESIGNER-FROM-CORPUS] and his
ear rules. Add the `Roman school` entry at the same values (§10 Q4).

### 6.3 Plan-settings re-annotations (no value changes)

`SubjectToneCount 4`, `EntryDelayGivenNotes 1`, `VoiceWindowReachSemitones 7` — all three
[DESIGNER] drafts turn out corpus-consistent; update their provenance comments from
[DESIGNER] to corpus-annotated. Value changes here wait for the K3 draws (§4 imitation).

## 7. Ownership gap: plan settings are session-scoped

`CounterpointPlanSettings.Current` (cadence + imitation dials, adherence, window reach) is
deliberately session-scoped and not part of the saved agent. A Palestrina style cannot own
its cadence/imitation numbers until the style can supply **defaults** under the session's
**overrides**. Proposed: `StyleSettingsPreset` gains optional plan-settings defaults; the
drawer seeds from the style; a touched drawer wins (the existing Touched discipline). This
changes ownership semantics — his ruling, §10 Q2.

## 8. Consequences and cautions

- **Hash gates and auditions move.** 6.1 + 6.2 change composed output for Classical
  polyphony / Roman school agents. Re-baseline `spanbudget-baseline.json` (already flagged
  obsolete for chant-CF records) and re-run the suite; expect StyleSettingsPresetTests to
  need value updates (one test pins R by reference — keep the sharing, update values).
- **The FloridProfile climax band (0.55–0.75) contradicts the corpus early peak (0.286).**
  No defect today (its only users are medieval styles); do not reuse it for Palestrina
  contour — the contour targets live in `MelodicProfile`.
- **Two peak positions, and they are different numbers.** "Peak at 0.286" means the peak's
  onset falls 28.6% of the way through the phrase's onset span — a TIME fraction. The peak's
  ordinal among the phrase's notes is a different quantity: 0.278 in the top voice, and the
  two disagree on 29,642 of the corpus's 45,026 phrases (heuristics §3.4, corrected
  2026-08-16). A `PeakWindow` expressed as a note-index range must be fitted to the note-index
  figure, not to 0.286.
- **Metric semantics check before item 14**: confirm `IsStrongPosition` distinguishes the
  three corpus positions (given-note boundary / mid-given-note half / quarter offsets) per §2.
- **Determinism**: every K3 draw reads the seed tree; no draw may read wall clock, dictionary
  order, or unstable enumeration (seed-reproducibility invariant, ISS-037 scope).
- **Genre floor**: the corpus is Latin sacred polyphony; nothing here licenses importing
  Byrd/Lassus genre features into the corner (2026-07-04 agreement stands).

## 9. Build phases (each gated on his go-ahead)

1. **Phase 1 — numbers into existing dials** (§6): bag retunes, shape-chooser retune +
   Roman school entry, provenance re-annotations, hash re-baseline. No new machinery.
2. **Phase 2 — small new channels**: weak-minim struck-dissonance rule (14); dissonant-
   vertical duration charge (15); per-role scaling — bass leap budget (8), bass ornament
   scarcity (17), bass syncope (19); cadence draws — resolution ornament (3), bass approach
   (4); imitation draws — entry lag, entry interval, imitative-share dial (35). Each is one
   profile block field + one consumer read + tests.
3. **Phase 3 — the texture planner (ISS-132(b))** consuming `TextureProfile` + the deferred
   evasion machinery (5) + sectioning (34) + crossing policy (32). Already the named next
   big engine; its spec is now numeric.
4. **Phase 4 — the sonority-preference layer** (21–25): new judge/row territory that shifts
   the engine's vertical behavior; design ruling first (§10 Q6).

## 10. Open decisions (await his numbered answers)

1. **BaselineR updated in place** (recommended — the recorded intent; both presets and
   non-deviating agents inherit) vs a forked Palestrina-only bag?
2. **Plan-settings ownership**: may the style supply defaults under session overrides (§7)?
3. **Block names** (`CadenceProfile`, `MelodicProfile`, `RhythmProfile`, `SonorityProfile`,
   `TextureProfile`, `ImitationProfile`) — approve or rename.
4. **Roman school** added to `ByStyle` so it realizes florid (recommended), or left 1:1?
5. **Item 14 as refusal or high price?** The corpus cell is 5.3% of struck dissonant slices
   (until 2026-10-24 this read 7%, the 37-movement corpus's figure; ISS-166 audit, ledger row
   RP-12), near-empty but not zero —
   refusal (K1) matches "the one place dissonance may not be struck"; a 95-weight row (K2)
   matches the playground's everything-is-a-dial rule. Recommendation: priced row defaulted
   near the top of the scale.
6. **Phase 4 scope**: whether the sonority-preference layer (triad aiming, root-position
   ratio, root-motion prior) is wanted as engine pricing, as texture-planner policy, or
   deferred entirely.

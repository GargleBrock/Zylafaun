# Round 2 — adversarial verification of `texture-voices-imitation` (2026-10-24)

## Header

**Round-1 report verified:** `Tools/PalestrinaCorpus/IndependentAudit/round1/texture-voices-imitation.md` — its twenty-one Findings against `Design, etc/PALESTRINA_CORPUS_HEURISTICS.md` §7 (lines 766–852), §8 (853–933), §9 (934–1014) and §10 items 26–37 (1093–1136). The round-1 auditor's scripts were not opened.

**Data files used (all `Tools/PalestrinaCorpus/Results/`, read-only):** `triad_runs.csv`, `slices.csv`, `notes.csv`, `cadences.csv`, `subset_spans.csv`, `imitation_entries.csv`, `phrases.csv`, `subject_census.csv`, `subject_head_shapes.csv`. Definitions taken from the document's §1, §1.1, §4.0, §4.0.1, §6.1 and the audit brief.

**Scripts (all in `Tools/PalestrinaCorpus/IndependentAudit/round2/texture-voices-imitation/`, outputs beside them as `out_*.txt`):**
- `v00_samples.pl` — header and sample rows of each file
- `v01_triad_runs.pl` — Findings 1, 3, 4 from `triad_runs.csv` (movement ends from `slices.csv`)
- `v02_slices.pl` — Findings 2, 3, 5, 6, 7, 8, 21 from `slices.csv` (+ `cadences.csv`, `triad_runs.csv`): tolerant blocks under ten bridging rules, 125 cadence-window readings, deciles, chord-change metre, window coverage
- `v02b_tolerant_variants.pl` — Finding 2, four more bridging rules; the motet's strict runs at the old-frame minimum (Finding 1's motet arithmetic)
- `v03_subset_spans.pl` — Findings 12, 13 and the section counts of Finding 1; the activity grid re-derived from `notes.csv` at 192 and 384 ticks and matched row by row against `subset_spans.csv`
- `v04_motion.pl` — Findings 9, 10, 11 from `notes.csv`: dyad transitions under three gap tolerances, three parallel readings, chain rules
- `v04b_motion_motet_chains.pl` — the motet's share of the §8.2 totals; seven chain-breaking rules
- `v05_imitation.pl` — Findings 1 (imitation counts), 14, 15, 16, 17, 18, 19, 20 from `imitation_entries.csv`, `phrases.csv`, `subject_head_shapes.csv`, `subject_census.csv`
- `v06_checks.pl` — two assertions used above: every movement's first slice starts at tick 0 (1,319 of 1,319); the motet's blocks with non-empty windows (14 of 15)

**Definitions I chose (my own, from the document's words and the CSV columns):**
- *Strict run*: maximal sequence of consecutive `slices.csv` rows of Class T in one movement with each slice starting where the previous ends (a general pause breaks a run). This gives 72,476 runs, equal to the row count of `triad_runs.csv`; letting a general pause not break a run gives 72,366, so the analyzer's runs break at pauses.
- *Tolerant block*: a chain of strict T runs joined across a contiguous stretch of non-T slices totalling at most 192 ticks (one semiminim), the chain beginning and ending on T slices and spanning at least 1,536 ticks. Variants listed under Finding 2.
- *Dyad transition*: a tick at which at least one voice of a pair attacks while both voices were sounding immediately before (held, or a note ending exactly there) and both sound after; a re-struck dyad with no pitch change is not a transition. Voices are the movement's Ranks (no rank is shared by two part names).
- *Activity*: samples every 192 ticks from 0 to the movement's last note-off; a voice is active at t if one of its notes overlaps the open interval (t − 1,536, t + 1,536); a section is a run of samples with the same active set, fewer than all voices, spanning at least 3,072 ticks.
- *Metre* (Finding 5): the document's own rule at §4.0 line 474 — "positions on a notated beat are tactus positions, every other one strong in a duple bar, only the first in a triple bar, anything between beats off" — against the brief's shorthand (beats 1 and 5 strong in every bar).

---

## Finding 1 — ten stale counts (lines 770, 771, 779, 793, 803, 827, 918, 922, 944, 948; auditor: MINOR)

**Restatement.** The document prints ten whole-number counts; the auditor says each is a few units off today's files while every share and median agrees, and attributes the gap to the one MIDI motet re-read in original values on 2026-10-24.

**Recomputation.** All ten recount exactly as the auditor says: runs 72,476 (doc 72,479); blocks 9,026 (9,015); blocks at a cadence 696 (695); semibreve-bound runs 24,532 (24,499); blocks with non-empty windows 7,761 (7,751) and semibreve-bound ones 23,192 (23,159); reduced sections 1,805 (1,803), 3-of-4 kind 344 (343); participating entries 26,494 (26,497); lags at 4/8/12/16/20/24 quarters 2,829 / 2,329 / 2,198 / 2,053 / 1,303 / 1,257 (2,826 / 2,330 / 2,195 / 2,053 / 1,301 / 1,256). Every share, median and ratio around them agrees (58.17%, 25.45%, 7.71%, 41.73%, median 11, median 20, 60.55%, median lag 12).

**Motet test.** The motet's old frame halved its ticks, so every threshold met it at twice its musical value. Its strict T runs today: 139 runs, 47 of at least 768 ticks, 15 of at least 1,536, 4 of at least 3,072. Old-frame arithmetic: blocks 9,026 − 15 + 4 = **9,015 exactly**; semibreve-bound 24,532 − 47 + 15 = 24,500 (doc 24,499, one off — the reader also closes sub-semiminim gaps, which re-slices the motet); reduced sections: the motet's two sections today (16 and 24 quarters) are both shorter than the old-frame minimum of 6,144 ticks, so 1,805 − 2 = **1,803 exactly**, and the 3-of-4 one gives 344 − 1 = **343 exactly**; tolerant blocks 13,644 − 23 + 13 = 13,634 (doc 13,635). The motet holds 46 participating entries today, enough to move 26,497 → 26,494 and the lag counts by one to three.

**Verdict: CONFIRMED.** The counts are stale against the 2026-10-24 re-run, and the motet explanation is verified arithmetically on three of them.

**Severity: MINOR — agree.** No percentage or median moves; a reader concludes nothing different.

*In plain words:* the document's whole numbers were written before the one MIDI motet was re-read; the motet alone accounts for the handful of units they are off by, and nothing a reader would use changes.

---

## Finding 2 — tolerant blocks not reproduced (lines 785–786; auditor: DEFINITION-DEPENDENT)

**Restatement.** The document says bridging non-triad interruptions of up to a semiminim gives 13,635 tolerant blocks spanning 46.6% of sounding time, 41.4% net triad content, median 14 quarters; the auditor tried three bridging rules, landed nearest at 13,592 / 46.75% / 41.50% / 14, and concluded the rule has an unstated detail.

**Recomputation (fourteen readings; `out_v02.txt`, `out_v02b.txt`).**

| rule | blocks | span | net triad | median |
|---|---|---|---|---|
| **R1 contiguous non-T stretch ≤ 192 ticks bridged; a general pause breaks (as it breaks strict runs)** | **13,644** | **46.62%** | **41.37%** | **14** |
| R12 as R1 but a general pause does not break | 13,592 | 46.75% | 41.50% | 14 |
| R2 only a single non-T slice ≤ 192 | 13,612 | 45.70% | 40.70% | 13 |
| R3 only X-class slices, ≤ 192 | 13,389 | 45.30% | 40.37% | 13 |
| R11 each non-T slice ≤ 192, stretch may total more | 14,705 | 58.09% | 47.31% | 14 |
| R4 stretch ≤ 384 (a minim) | 11,345 | 66.80% | 52.63% | 20 |
| R5 single slice ≤ 192 with one attack | 12,364 | 37.65% | 34.90% | 12 |
| R6 stretch ≤ 192 and same root on both sides | 11,417 | 33.98% | 32.11% | 12 |
| R7 / R9 stretch ≤ 96 / < 192 (the old 96-tick bridge) | 9,134 / 9,136 | 25.81% | 25.77% | 11 |
| R8 stretch ≤ 192, minimum on triad content | 11,950 | 43.60% | 39.03% | 14 |
| R10 stretch ≤ 192, only blocks that actually bridge | 9,813 | 35.96% | 30.71% | 14 |

R1 — the plain reading of "bridging non-triad interruptions of up to a semiminim", with blocks breaking at general pauses exactly as the strict runs in `triad_runs.csv` do — reproduces **46.6%, 41.4% and the median 14 exactly**, and its count of 13,644 is nine above the printed 13,635; the motet holds 23 of these blocks today and about 13 in its old frame (bridge 384 / minimum 3,072 in today's ticks), giving 13,634 — the same staleness as Finding 1. R12 reproduces the auditor's 13,592 / 46.75% / 41.50% to the digit: the auditor's engine let a general pause (a stretch where no voice sounds) count as part of a block, which the analyzer's own run definition does not (72,366 runs without the break against the file's 72,476).

**Verdict: REFUTED.** The document's tolerant figures are reproducible under the plainly stated rule; the auditor's three readings all shared one departure from the strict-run definition (ignoring general pauses), and that, not an unstated detail of the bridge, is why none landed. The count's nine-unit gap is the vintage effect of Finding 1.

**Severity: none** (the auditor gave none; the headline "about a fifth of sounding time is interrupted chordal writing" holds under every rule within a point of 192 ticks).

*In plain words:* if you let one passing note's worth of non-chord sound be skipped over, but stop a block where everybody falls silent, you get the document's 46.6% and 41.4% exactly; the first auditor's code did not stop at the silences.

---

## Finding 3 — "full 2-semibreve windows" means "windows holding at least one attack" (line 793; auditor: MINOR)

**Restatement.** The caption says 7,751 blocks with full 2-semibreve windows; the auditor finds the table reproduced only on the set whose pre and post windows each contain an attack (7,761 today), not on the set whose windows lie wholly inside the movement (7,710).

**Recomputation.** Four block sets from `triad_runs.csv` and `slices.csv`:

| set | n | attacks/semibreve | voices attacking together | ≥ 3 together | voices sounding |
|---|---|---|---|---|---|
| **both windows hold an attack** | **7,761** | **2.59 / 2.01 / 2.79** | **2.31 / 2.85 / 2.30** | **41.4 / 60.7 / 41.4** | **3.96 / 4.20 / 4.08** |
| both windows inside the movement | 7,710 | 2.60 / 2.01 / 2.80 | 2.31 / 2.85 / 2.30 | 41.4 / 60.7 / 41.3 | 3.97 / 4.20 / 4.08 |
| both windows wholly covered by sounding slices | 7,556 | 2.63 / 2.02 / 2.81 | 2.29 / 2.83 / 2.29 | 40.8 / 60.2 / 41.0 | 3.99 / 4.20 / 4.08 |
| all blocks (empty windows as zero) | 9,026 | 2.56 / 1.84 / 2.47 | 2.25 / 2.90 / 2.04 | 40.2 / 61.4 / 36.8 | 3.96 / 4.28 / 3.61 |

Only the "attack in both windows" set gives every printed figure (the "before" ≥ 3 share prints 41.4 on today's ten-block-larger set against the document's 41.5). The two readings a reader would take from the word "full" — window inside the movement, or window fully sounding — give 2.60 and 2.63 for the first cell against the printed 2.59. Every run in the file carries numeric window columns, so "empty" means an attack density of zero.

**Verdict: CONFIRMED.** The caption's "full" means non-empty; 7,751 is the stale count (7,761 − the motet's 14 blocks with non-empty windows today + its 4 old-frame blocks = **7,751 exactly**; `out_v06.txt`).

**Severity: MINOR — agree.** The table's figures are right for the set it uses; only the caption's word misleads, by 0.01–0.04 in the first row.

*In plain words:* the 7,751 blocks are those with some attack in the bar before and the bar after, not those whose surrounding bars are complete; the numbers in the table belong to that set and are right.

---

## Finding 4 — switch deltas misstated against the table (lines 804–805, §10 item 27 lines 1097–1098; auditor: MINOR)

**Restatement.** The prose says simultaneity +0.50 in / −0.50 out and attack density −0.50 in / +0.78 out; the auditor reads the table's own columns as +0.54 / −0.55 and −0.58 / +0.78.

**Recomputation.** Table arithmetic: 2.85 − 2.31 = +0.54; 2.30 − 2.85 = −0.55; 2.01 − 2.59 = **−0.58**; 2.79 − 2.01 = +0.78. Mean per-block deltas on the 7,761 blocks: +0.538 / −0.546 and −0.584 / +0.784. I also tried the semibreve-minimum set (23,192 runs) in case the prose was a relic: +0.459 / −0.448 and −0.527 / +0.623 — that explains neither the −0.50 nor the +0.78. §10 item 27 repeats +0.50 / −0.50.

**Verdict: CONFIRMED.** "−0.50" for the attack-density drop is wrong against the table it summarises under every set tried; the simultaneity "+0.50 / −0.50" is a rounding of +0.54 / −0.55.

**Severity: MINOR — agree.** The point of the passage (symmetric in/out, no ramp) holds; the mis-stated delta is 0.08 off.

*In plain words:* the sentence under the table does not quite match the table above it — the attack-density drop is 0.58, not 0.50 — but the claim it supports (blocks switch on and off cleanly) is unaffected.

---

## Finding 5 — strong/weak/off split depends on how 3/2 bars are read (lines 831–832, §10 item 28; auditor: DEFINITION-DEPENDENT)

**Restatement.** The document prints chord changes inside blocks at 61.5% strong / 33.7% weak / 4.8% off; the auditor reproduces this only when, in triple bars, just the first minim is strong, and says the document should say which rule it means.

**Recomputation.** 30,532 chord changes inside the 9,026 blocks (a change = root or quality differs from the previous slice; equal to the file's ChordChanges sum). Bar lengths from the slices' own Measure column: 1,204 movements of 1,536 ticks, 114 of 1,152 (3/2), one of 768 (2/2). Under the document's own metric rule — §4.0, line 474: "positions on a notated beat are tactus positions, every other one strong in a duple bar, only the first in a triple bar, anything between beats off" — the split is **61.50% / 33.68% / 4.83%**, the printed figures exactly. Under the brief's shorthand (beats 1 and 5 strong in every bar) it is 63.36% / 31.82% / 4.83%.

**Verdict: REFUTED.** The document does say which rule it means: §4.0 states it, in a section the brief names as a definition source, and that rule reproduces the printed split exactly. The alternative the auditor weighed is the audit brief's simplification, not a reading the document leaves open.

**Severity: none.**

*In plain words:* the document explains earlier on how it decides which beats are strong in a 3/2 bar (only the first), and with that rule its 61.5% / 33.7% / 4.8% comes out to the digit.

---

## Finding 6 — decile shares depend on how a straddling slice is counted (lines 840–841, §10 item 31; auditor: DEFINITION-DEPENDENT)

**Restatement.** The document gives the triad share as 39.5% in the first tenth and 63.4% / 68.6% in the last two; the auditor reproduces these by assigning each slice to the decile of its start tick, and gets 39.2 / 62.5 / 69.6 by splitting slice time exactly at the boundaries.

**Recomputation.** Slice assigned by start tick (span measured from the first slice or from tick 0 — identical, every movement's first slice starts at 0): 39.54, 57.34, 59.17, 58.55, 58.50, 59.07, 58.48, 59.79, 63.41, 68.63. Exact split: 39.24, 57.15, 59.06, 58.60, 58.59, 58.94, 58.59, 59.50, 62.46, 69.57. The printed 39.5 / 57–60 / 63.4 / 68.6 are the first reading to the digit; the D-open 10.1% / 3.4–4.9% of line 845 likewise (10.15; 3.43–4.87 by start tick; 10.24; 3.49–4.87 exact).

**Verdict: UNDECIDED.** The document does not state the convention; the natural slice-tabulation reading (each slice to the decile where it starts) reproduces every printed figure exactly, the time-splitting reading moves them by 0.3–1.0 point. Not a defect in the figures.

**Severity: none — agree with the auditor** that the shape of the finding is identical either way.

*In plain words:* the document's decile numbers are exactly right if each sonority is filed under the tenth of the piece where it begins; filing the sliver that crosses a boundary separately moves them by less than a point.

---

## Finding 7 — "72.8% within a quarter of a suspension-cadence arrival" not reproduced (line 841, §10 item 31; auditor: DEFINITION-DEPENDENT)

**Restatement.** The document says the triad share within a quarter of a suspension-cadence arrival is 72.8% against a 58.2% baseline; the auditor found 70.9% around the 9,806 non-evaded suspension cadences (pooled or per cadence), 60.4% around all 26,533 suspension-bearing arrivals, 59.2% for the arrival slice alone, and nothing at 72.8 in a 49-window sweep.

**Recomputation (125 readings; `out_v02.txt`).** Cadence populations from `cadences.csv`: 26,533 with Susp ≠ None, of which **9,806 non-evaded** (the §4.0.1 figure). Windows around the arrival tick t, slices from `slices.csv`:

| reading, non-evaded suspension cadences | triad share |
|---|---|
| time inside [t − 192, t + 192), slices clipped at the window edge, pooled | 70.90% |
| the same, mean of per-cadence shares | 70.90% |
| the same, overlapping windows merged | 70.91% |
| slices that lie partly within one quarter of t, each weighted by its **whole** duration | **72.81%** |
| the same, slice count | 70.82% |
| arrival slice plus one slice each side, time / count | 70.86% / 67.43% |
| arrival slice alone, time / count | 59.16% / 54.33% |
| slices that **start** within one quarter, time / count | 55.80% / 48.06% |
| suspensions of exactly one minim (9,019), whole-slice weighting | 72.98% |
| all 26,533 suspension-bearing arrivals, whole-slice weighting | 61.89% |
| all 54,524 non-evaded cadences, whole-slice weighting | 65.76% |

The pooled clipped sweep over [t − a, t + b) for a, b ∈ {0, 96, 192, 384, 768} never gives 72.8 (it runs 50.3–89.7 and is 70.90 at ±192), which matches the auditor. But the reading "every slice any part of which lies within a quarter of the arrival, weighted by its full duration" gives **72.81%** on exactly the population the sentence names (non-evaded suspension cadences). That is how a slice census is naturally filtered: select the slices near the arrival, sum their durations by class.

**Verdict: REFUTED.** The figure reproduces at 72.8% under a natural reading of "within a quarter of … arrival" applied to slices; the auditor clipped every slice at the window edge and so never saw it. The document could add "slices lying within a quarter", but it is not wrong.

**Severity: none.** The conclusion (well above the 58.2% baseline) holds under every reading, as the auditor also said.

*In plain words:* take every sonority that touches the quarter-note either side of a cadence arrival and weigh each by how long it lasts in full — 72.8% of that is a complete triad, which is the document's number.

---

## Finding 8 — "70% of D-open time" is a slice count (line 846; auditor: MINOR)

**Restatement.** The document says 70% of bare-fifth (D-open) time has three voices or fewer; the auditor finds 70.0% of D-open slices but 68.6% of D-open time.

**Recomputation.** 10,251 of 14,653 D-open slices (69.96%) have Voices ≤ 3; 3,068,384 of 4,475,584 D-open ticks (68.56%).

**Verdict: UNDECIDED.** The printed "70%" is a round figure with no decimal, unlike its neighbours (85.2%, 14.8%). It equals the slice share to the digit and is a loose rounding of the time share; the data cannot tell which the author meant, and the two readings differ by 1.4 points.

**Severity: MINOR — agree.** A reader loses at most 1.4 points either way; the sentence would be exact as "about two thirds of D-open time (68.6%)".

*In plain words:* seven in ten bare-fifth sonorities are thin (three voices or fewer); by time it is a little under seven in ten, and the document's round "70%" sits between the two.

---

## Finding 9 — §8.2 totals differ slightly (lines 890–891; auditor: MINOR)

**Restatement.** The document counts 1,162,935 dyad transitions and 426,797 both-moved events; the auditor counts 1,162,961 and 427,025.

**Recomputation.** Under my own definition (header), with gap tolerances of 0, ≤ 96 and < 192 ticks for the "sounding before" test (identical results — today's files hold no such gaps): **1,162,961 transitions**, 735,936 oblique (63.28%), **427,025 both-moved**, 241,310 contrary (56.51%); 107,060 re-struck dyads excluded. Perfect parallels 76 fifths and 76 octaves, 110 unison doublings, parallel fourths 9,906 (2.32%) — every published check figure reproduces, so the definition is the analyzer's. Two independent implementations now agree against the document's two counts, which are 26 and 228 lower. The motet contributes 1,645 transitions and 575 both-moved today; its old reading (sub-semiminim gaps between its notes, since closed) would have lost or reclassified transitions in exactly this file, so the vintage explanation is sufficient in magnitude though not provable from today's data.

**Verdict: CONFIRMED.** The two totals are off by 0.002% and 0.05%; every share built on them agrees.

**Severity: MINOR — agree.**

*In plain words:* two auditors writing separate code get the same two totals, which differ from the document's by a few dozen and a couple of hundred out of over a million; nothing built on them changes.

---

## Finding 10 — "parallel 3rds/10ths 6.6%, parallel 6ths 1.9%, similar non-parallel 32.7%" count only same-size parallels (lines 891–892, §10 item 33; auditor: DEFINITION-DEPENDENT, MATERIAL)

**Restatement.** The auditor reproduces the three printed figures only when a parallel third means a third followed by a third of the same size (major to major, minor to minor), and finds 19.0% / 4.9% / 17.2% when any third follows any third.

**Recomputation (427,025 both-moved events).**

| reading | parallel 3rds/10ths | parallel 6ths | parallel 4ths | similar non-parallel |
|---|---|---|---|---|
| same size, mod 12 (both voices move by the same semitone count) | **28,009 = 6.56%** | **7,934 = 1.86%** | 9,906 = 2.32% | **139,604 = 32.69%** |
| same size, exact semitones (a 3rd must stay a 3rd, a 10th a 10th) | 28,009 = 6.56% | 7,934 = 1.86% | 9,906 = 2.32% | 139,604 = 32.69% |
| generic (any 3rd → any 3rd, any 6th → any 6th, same direction) | 81,224 = 19.02% | 20,767 = 4.86% | 9,906 = 2.32% | 73,556 = 17.23% |

The printed figures are the same-size reading. The document writes "parallel 3rds/10ths" and "parallel 6ths" without qualification; in ordinary contrapuntal usage a scale sung in thirds is "parallel thirds" though its thirds alternate major and minor, and under the document's reading most of such a passage is filed as "similar non-parallel". The chain figures of line 905 rest on the same reading (Finding 11).

**Verdict: CONFIRMED** (as the auditor framed it: definition-dependent, and the printed figures carry the narrow definition without saying so).

**Severity: MATERIAL — agree.** A generator or reader taking 6.6% as the rate of parallel thirds in the ordinary sense would be low by a factor of three; the ordinary-sense figure (19%) makes parallel thirds the commonest kind of similar motion, which the printed table hides.

*In plain words:* the document counts two voices moving in thirds only when both thirds are the same size; counted the way musicians normally mean it (any third to any third), parallel thirds are 19% of two-voice motions, not 6.6%.

---

## Finding 11 — parallel-chain counts differ by a little (lines 905–906; auditor: MINOR)

**Restatement.** The document counts 2,422 chains of two or more parallel 3rds/6ths (2 × 2,091, 3 × 255, 4 × 69, 5 × 6, one of 6 or more, max 7); the auditor finds 2,451 (2 × 2,117, 3 × 255, 4 × 71, 5 × 7, one of 7).

**Recomputation (same-size parallels, seven chain rules; `out_v04.txt`, `out_v04b.txt`).** Same kind only (3rds with 3rds, 6ths with 6ths), an oblique motion breaking the chain: **2,451 — 2 × 2,117, 3 × 255, 4 × 71, 5 × 7, 7 × 1** (identical to the auditor). Mixed 3rds/6ths allowed: 2,462. A re-struck dyad also breaking: 2,370 (2 × 2,061, 3 × 242, 4 × 61, 5 × 5, 7 × 1). Same direction required throughout: 780. Thirds only: 2,013; sixths only: 438. Oblique motions not breaking: 3,176. Generic parallels: 19,792–22,158 chains with one of length 22. No rule gives 2,422; the length-3 count of 255 and the maximum of 7 reproduce exactly under the auditor's rule, and the whole gap (+26 at length 2, +2 at 4, +1 at 5) is of the size the motet's 52 parallel thirds and 12 parallel sixths could supply.

**Verdict: CONFIRMED.** Off by 29 chains (1.2%); the shape and the maximum hold.

**Severity: MINOR — agree.**

*In plain words:* chains of parallel thirds or sixths come out 2,451 under two independent codes against the document's 2,422; the document's conclusion — they stay short, longest 7 — is right.

---

## Finding 12 — "half-tactus grid" is a quarter-note grid (line 913; auditor: observation)

**Restatement.** The auditor finds that only a 192-tick sampling grid reproduces `subset_spans.csv`, and says the phrase "half-tactus" is right only if the tactus is the minim.

**Recomputation.** All 1,805 section boundaries in the file are multiples of 192 ticks; only 55 rows have both boundaries on multiples of 384. My re-derivation at 192 ticks reproduces **all 1,805 rows exactly** (File, StartTick, EndTick, ActiveRanks) and gives 80.76% / 11.66% / 7.57% (doc 80.8 / 11.7 / 7.6) over 480,670 samples; at 384 ticks it reproduces 55 rows and gives 79.34% / 12.57% / 8.09%. So the grid in force is 192 ticks, a semiminim — the auditor is right about the grid. But the document's own word "tactus" means the notated beat, the minim: §4.0 line 474 ("positions on a notated beat are tactus positions, every other one strong in a duple bar"), §5 lines 604–606 ("minims are always on a tactus position, split 42.5% strong / 57.5% weak"; "semiminims mostly off it"), and the brief's own class "off the tactus = odd quarters" — all of which make the minim the tactus and the semiminim half of it. Under the document's consistent usage "half-tactus grid" is exactly the 192-tick grid.

**Verdict: REFUTED.** The phrase is correct in the document's own vocabulary, which is stated and used consistently; the auditor's doubt rests on the historical semibreve tactus, not on anything the document says. A re-implementer reading the document's §4.0 and §5 would build the right grid.

**Severity: none** (the auditor called it an observation, not a defect; I find no wording defect either).

*In plain words:* throughout this document "the tactus" is the half-note beat, so "half a tactus" is a quarter note — and a quarter-note grid is exactly what the data show was used.

---

## Finding 13 — "median five bars" is a unit slip (line 930 and §10 item 34 line 1122; auditor: MATERIAL)

**Restatement.** The document says a reduced section is a rather long event, median five bars; the auditor says the median is 20 quarters, which is 2.5 bars of 4/2.

**Recomputation.** `subset_spans.csv`: 1,805 rows, all with ActiveCount < TotalVoices; DurQuarters equals (EndTick − StartTick)/192 on every row, so the unit is quarters (semiminims). Median **20 quarters** (p90 33, max 224 — all as printed at line 919). In 4/2 bars of 8 quarters: **2.50 bars**; in each movement's own bar (1,204 movements of 8 quarters, 114 of 6, one of 4): median 2.625 bars, mean 2.98; only 5.8% of reduced sections reach five bars (40 quarters). The one frame in which 20 quarters is five bars is the old 4/4 transcription (4 quarters a bar) — which §1.1 says the document no longer uses. The activity grid, halo and minimum re-derived from `notes.csv` reproduce every row, so there is no alternative population.

**Verdict: CONFIRMED.** Under the document's own unit (one bar of 4/2 = 8 quarters, line 771 and §1.1) the median reduced section is two and a half bars, and §10 item 34 repeats the slip.

**Severity: MATERIAL — agree.** A reader or generator relying on "five bars" rests voices for twice the real median; the correct figure (20 quarters) stands nine lines earlier, so the document contradicts itself.

*In plain words:* the document's own count says a typical reduced passage lasts 20 quarter-notes, which is two and a half bars of this music, not five; "five bars" is the old transcription's bar.

---

## Finding 14 — the stated detector rule is not exactly what the clusters obey (lines 936–937; auditor: MINOR)

**Restatement.** The document describes the detector as phrase heads whose first four intervals match in direction and within one semitone, clustered within an 8-bar window; the auditor finds 81 of 7,330 points holding an entry whose first four intervals match no **earlier** entry of its point.

**Recomputation (`out_v05.txt`).** 43,753 entries = the 43,753 phrases of at least 5 notes; 7,330 clusters of two or more entries; 26,494 entries in them. Matching rule as stated: for each of the first four intervals, same sign and absolute difference ≤ 1.

| what an entry must match | entries failing | points affected |
|---|---|---|
| some earlier entry of its point (the auditor's reading) | 82 | 81 |
| some earlier entry, zero treated as direction-neutral | 82 | 81 |
| some earlier entry, direction ignored | 82 | 81 |
| some earlier entry within 8 bars | 86 | 85 |
| some earlier entry on the first three intervals | 36 | 36 |
| **some other entry of its point, earlier or later** | **0** | **0** |
| **some other entry within 8 bars (64 quarters), earlier or later** | **0** | **0** |

Every one of the 26,494 clustered entries matches at least one other entry of its point under the rule exactly as written, and within the 8-bar window. Successive entries of a point are never more than 64 quarters apart (maximum exactly 64; 0 gaps over), while a point may span 304 quarters — so the window is a linking window, as the auditor also found. The 81 "failures" arise only from the auditor's added requirement that the match be with an entry that enters **earlier**; clustering by matching pairs has no such direction — an entry whose only match is a later one is joined to the point when that later entry arrives.

**Verdict: REFUTED.** The rule as stated is obeyed by every entry; the auditor read "clustered" as "chained to an earlier entry", which the document does not say.

**Severity: none.**

*In plain words:* every entry in every point does match another entry of that point in the way the document describes; the 81 exceptions appear only if you insist the matching partner must come first in time.

---

## Finding 15 — "rhythm preserved 70.3%" compares only the first three durations (line 954, §10 item 35; auditor: DEFINITION-DEPENDENT)

**Restatement.** The document says the rhythm of the head is preserved between paired entries 70.3% of the time; the auditor reproduces 70.3% only by comparing the first three durations of successive entries, against 61.4% for all four stored durations and 75.4% for two.

**Recomputation.** All 43,753 entries store exactly four durations. Successive entries within a point (19,164 pairs): first two durations equal 75.40%; **first three 70.32%**; first three proportional (same ratios) 70.63%; all four 61.36%. Each entry against the point's first entry: 67.80% (three), 58.98% (four).

**Verdict: UNDECIDED.** The printed 70.3% is reproducible only as a comparison of the first three of the four stored durations, and the document does not say so; "rhythm of the head" would more naturally mean all four (61.4%).

**Severity: MINOR — agree.** The qualitative claim (the rhythm is usually kept) holds under every reading; the number needs the words "first three durations".

*In plain words:* paired entries keep the rhythm of their first three notes 70% of the time and of their first four notes 61% of the time; the document prints the first without saying which it is.

---

## Finding 16 — entry-order counts use a non-strict register order (line 955, §10 item 35; auditor: DEFINITION-DEPENDENT)

**Restatement.** "Descending 1,749, ascending 1,935, mixed 3,646" is reproduced by the auditor only when a re-entering voice counts as continuing the direction and simultaneous entries keep file order, with 270 single-voice points filed as mixed.

**Recomputation.** Entries sorted by tick, ties in file order, direction judged on Rank (0 = top): non-strict (equal ranks continue) gives **descending 1,749, ascending 1,935, mixed 3,376 + 270 single-voice = 3,646** — the printed figures exactly. Ties ordered top voice first: 1,855 / 1,810 / 3,395 + 270. Strict (equal ranks break): 1,672 / 1,875 / 3,783. Judged on pitch instead of rank, non-strict: 1,667 descending / 1,790 ascending / 716 level / 3,157 mixed.

**Verdict: UNDECIDED.** The document does not state the convention; the natural one (a voice that re-enters does not reverse the direction) reproduces the figures exactly, and every alternative keeps the conclusion — no preference for entering from the top (descending never exceeds ascending by more than 45 points in any reading, and in most readings ascending leads).

**Severity: none — agree** with the auditor that the conclusion holds either way.

*In plain words:* whichever reasonable way one orders the voices, roughly as many points enter from the bottom up as from the top down, which is all the sentence claims.

---

## Finding 17 — "octave 0.1% (all up)" is false by one head (line 1001; auditor: MINOR)

**Restatement.** The auditor finds ten heads opening with an octave, nine rising and one falling.

**Recomputation.** FirstInterval = +12 on 9 heads, −12 on 1; 10 of 7,330 = 0.14%. The falling one is a real row of `subject_head_shapes.csv`.

**Verdict: CONFIRMED.** "All up" is wrong by one head in ten.

**Severity: MINOR — agree.** 9 of 10 is still a strong lean; the sentence's point survives.

*In plain words:* of the ten subject heads that begin with an octave leap, nine go up and one goes down, so "all up" overstates it by one.

---

## Finding 18 — "Spans of a sixth are rare (127) — the sixth is skipped" misreads a semitone count (lines 1005–1006; auditor: MATERIAL)

**Restatement.** The auditor says the 127 heads are those spanning exactly 6 semitones — an augmented fourth — and that heads spanning a sixth (8 or 9 semitones) number 895.

**Recomputation.** `subject_head_shapes.csv`, column SpanSemitones, 7,330 heads; the column equals the range of each Head's own cumulative intervals on every row.

| span (semitones) | heads | share | interval name |
|---|---|---|---|
| 0–4 | 873 | 11.91% | a third or less (doc 11.9% ✓) |
| 5 | 2,892 | 39.45% | perfect fourth (doc "exactly a fourth 39.5%" ✓) |
| **6** | **127** | 1.73% | **augmented fourth / tritone** |
| 7 | 2,011 | 27.44% | perfect fifth (doc "exactly a fifth 27.4%" ✓) |
| 8 | 473 | 6.45% | minor sixth |
| 9 | 422 | 5.76% | major sixth |
| 10–11 | 254 | 3.47% | sevenths |
| 12 | 267 | 3.64% | octave (doc "a full octave 3.6%" ✓) |
| 14, 16 | 11 | 0.15% | beyond the octave |

The bullet at lines 1002–1006 labels its items by interval name — "a fourth", "a fifth", "a third or less (span ≤ 4 semitones)", "a full octave" — converting semitone spans to names correctly four times, then writes "a sixth" for the 127 heads whose span is 6 semitones. Heads spanning a true sixth (8 or 9 semitones) number **895 = 12.21%**, more than the octave spans (3.6%) and nearly half the fifth spans. What the heads skip is the tritone span (1.7%), which the document's own neighbouring sentence ("zero tritones") would have led a reader to expect.

**Verdict: CONFIRMED.** Under no reading is a 6-semitone span a sixth; the bold conclusion "the sixth is skipped" is false (12.2% of heads span a sixth).

**Severity: MATERIAL — agree.** The sentence is a bolded rule for the generator and states the opposite of the data.

*In plain words:* the "127" is the number of subject openings whose range is six half-steps — a tritone, not a sixth; openings that really span a sixth are 895, one in eight, so the sixth is common and it is the tritone span that is avoided.

---

## Finding 19 — "minor thirds and steps are balanced" is generous for the half step (line 997; auditor: observation)

**Restatement.** The auditor notes half steps are 44.6% up / 55.4% down while whole steps are 49.4% up and minor thirds 47.5%.

**Recomputation.** 43,075 intervals: half step 4,221 up / 5,246 down (44.6% up); whole step 9,026 / 9,240 (49.4%); minor third 1,947 / 2,156 (47.5%); for comparison the document's "lean down" cases: major third 27.4% up, fifth 38.8% up. The half step sits between "balanced" (49%) and "leans down" (39%).

**Verdict: CONFIRMED as an observation**, as the auditor filed it. "Balanced" is exact for whole steps and minor thirds and loose for half steps (a 55:45 lean).

**Severity: none — agree.** A one-word qualification ("half steps lean slightly down") would make it exact.

*In plain words:* whole steps and minor thirds go up and down about equally; half steps go down a little more often than up (55 to 45), which the word "balanced" smooths over.

---

## Finding 20 — data vintage of the §9.1–9.2 files (observation)

**Restatement.** The auditor notes `subject_census.csv` and `subject_head_shapes.csv` are dated 2026-08-15, before the re-run every other file reflects, while their totals still match today's `imitation_entries.csv`.

**Recomputation.** File dates: `subject_census.csv` 2026-08-15 16:43, `subject_head_shapes.csv` 2026-08-15 16:50, `imitation_entries.csv` 2026-10-24 12:01. Counts: 7,330 head rows, 1,296 census rows; today's entries give 7,330 points and 1,296 movements with a point; the motet has 12 points in both. Row-level check: all 7,330 (File, Cluster) pairs of the head file exist today; the stored Head is one of that cluster's heads today on 7,320 rows and the HeadDurs on 7,318 — the misses are all in the motet (10 of its 12 Heads and all 12 of its HeadDurs no longer match; its durations are stored in the old half-value frame, "4 2 2 1" against today's "8 4 4 2"). So the two stale files carry twelve motet heads from the old frame, 0.16% of the 7,330; no §9.1–9.2 figure can move at printed precision from that, but the files are not the re-run's.

**Verdict: CONFIRMED (observation).** Agree with the auditor; the inconsistency is now located (the motet's 12 rows) and bounded.

**Severity: none — agree.**

*In plain words:* two of the imitation files were made in August and the motet's dozen entries in them belong to the old reading; that is a tenth of a percent of the data and changes no printed number, but the files should be regenerated.

---

## Finding 21 — slice counts stale against §1 and §6.1 (observation for other auditors)

**Recomputation.** `slices.csv` holds 297,556 rows (§1 says 297,565); class counts today: T 157,152, X 73,959, D-imperfect 42,187 (§6.1 42,192), D-open 14,653 (14,655), U 5,768 (5,770), D-dissonant 3,837; time shares 58.17 / 18.47 / 14.62 / 4.85 / 2.97 / 0.91%.

**Verdict: CONFIRMED (observation).** Same vintage effect as Finding 1.

**Severity: none — agree.**

*In plain words:* the sonority inventory's row counts are off by two to nine from today's file for the same reason as Finding 1; every share agrees.

---

## Summary

| finding # | verdict | severity |
|---|---|---|
| 1 stale counts | CONFIRMED (motet explanation verified: 9,015, 7,751, 1,803 and 343 reproduce exactly from the motet's old frame) | MINOR — agree |
| 2 tolerant blocks not reproduced | **REFUTED** — the plain rule with general pauses breaking blocks gives 46.62% / 41.37% / median 14 (printed 46.6 / 41.4 / 14) and 13,644 blocks (printed 13,635; motet vintage); the auditor's engine bridged across general pauses | none |
| 3 "full windows" = non-empty | CONFIRMED | MINOR — agree |
| 4 switch deltas vs table | CONFIRMED (−0.58, not −0.50) | MINOR — agree |
| 5 strong/weak split in 3/2 bars | **REFUTED** — the document states the rule at §4.0 line 474 and it reproduces 61.50 / 33.68 / 4.83 exactly | none |
| 6 decile convention | UNDECIDED (slice-by-start reproduces exactly; exact split differs by ≤ 1 point) | none — agree, not a defect |
| 7 72.8% near cadences not reproduced | **REFUTED** — 72.81% for slices lying within a quarter of a non-evaded suspension-cadence arrival, weighted by whole duration; the auditor clipped slices at the window edge | none |
| 8 70% of D-open time | UNDECIDED (69.96% of slices, 68.56% of time; "70%" is a round figure) | MINOR — agree |
| 9 §8.2 totals | CONFIRMED (1,162,961 / 427,025 by two independent codes; motet's 1,645 / 575 suffice for the gap) | MINOR — agree |
| 10 parallel thirds same-size only | CONFIRMED (6.56% same-size; 19.02% generic) | MATERIAL — agree |
| 11 chain counts | CONFIRMED (2,451; no rule gives 2,422) | MINOR — agree |
| 12 "half-tactus grid" | **REFUTED** — the document's tactus is the minim throughout (§4.0, §5); half of it is the 192-tick grid that reproduces all 1,805 rows | none |
| 13 "median five bars" | CONFIRMED (20 quarters = 2.5 bars of 4/2; 2.625 in each movement's own bars) | MATERIAL — agree |
| 14 detector rule not obeyed | **REFUTED** — every clustered entry matches another entry of its point under the rule as written; the 81 failures need the auditor's extra "earlier" requirement | none |
| 15 rhythm 70.3% = first three durations | UNDECIDED (70.32% three; 61.36% four; 75.40% two) | MINOR — agree |
| 16 entry order non-strict | UNDECIDED (reproduced exactly under the natural reading; conclusion holds under all) | none — agree |
| 17 octave "all up" | CONFIRMED (9 up, 1 down) | MINOR — agree |
| 18 "sixth is skipped" | CONFIRMED (127 = 6-semitone spans; sixth spans 895 = 12.2%) | MATERIAL — agree |
| 19 half steps "balanced" | CONFIRMED as observation (44.6% up) | none — agree |
| 20 vintage of §9 files | CONFIRMED as observation (12 motet rows in the old frame; no printed figure moves) | none — agree |
| 21 slice counts stale | CONFIRMED as observation | none — agree |

**Totals:** CONFIRMED 12 (of which 3 observations), REFUTED 5 (findings 2, 5, 7, 12, 14), UNDECIDED 4 (findings 6, 8, 15, 16). The three MATERIAL calls (findings 10, 13, 18) all survive and I agree with each.

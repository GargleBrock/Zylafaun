# Palestrina corpus — harmonic tension over time, and the heuristics it yields

Written 2026-08-06 for **ISS-093** (the Palestrina / Byrd / Lassus style triangle) and for the
counterpoint engine's sonority tier (rulings C9-15 / C9-25 / D50.1). Companion to
`PALESTRINA_CORPUS_HEURISTICS.md`, which measures the same corpus for cadence, line, dissonance,
rhythm, sonority, texture, voice relations and imitation. This document adds the one dimension
that one does not carry: **the value of the harmonic tension at every instant, and how that value
moves through time.**

**Rewritten 2026-08-15 on the enlarged corpus** (ISS-161, ruling D176): 1,319 movements against
the 37 this document was first measured on, a factor of 18.9. The previous text is in git history
at commit 20b9d62 and before. Two things changed besides the sample size, and both are structural
— read §1.1 and §1.2 before reading any number here.

---

## 1. What was measured, and in what units

**The measuring instrument is the app's own.** Tension here is `TotalTension` — Turbulence +
Resonance, ruling D24 — obtained through `HarmonicAnalysisService.TotalTension`, which is the
same D25 saved-asset call `SonorityTensionOracle` hands the composing engine. The analyzer asset
is the system's **Default**: stacked-over-lowest pair reading, dissonant-dyad floor 8.6 with
slope 1.0, Hindemith root method, the standard interval-turbulence and root-resonance tables.

Landmark values on that scale, so the numbers below can be read without consulting the tables:

| sonority | tension |
|---|---|
| octave, or a single pitch | 0.00 |
| perfect 5th, two voices | 1.00 |
| major 3rd, two voices | 3.40 |
| **major triad, root position, close** | **8.20** |
| **minor triad, root position, close** | **8.60** |
| minor triad, first inversion | 10.60 |
| major triad, first inversion | 11.10 |
| minor triad, second inversion | 11.50 ← `SonorityTensionOracle.StableLimit` |
| diminished triad, first inversion | ≈ 14.8 |
| minor 7th, two voices | 15.90 |
| minor 2nd, two voices | 20.40 |

**What was measured.** The **297,556** vertical slices of the corpus — a slice being a span
during which no voice attacks or releases — each given the tension of its complete set of
sounding pitches, exactly as `SonorityTensionOracle.Tension` measures an aggregation. Every
statistic is **duration-weighted**: a whole note counts eight times an eighth. Slices holding
fewer than two distinct pitches measure 0 by the oracle's own contract (**1.9%** of sounding
time, 3,001 slices). No aggregation was refused by the analyzer.

### 1.1 THE UNIT OF TIME CHANGED — every duration here is twice what it was

The 37-movement corpus was transcribed into **4/4 with the quarter carrying the original minim's
function**. The enlarged corpus is in **original mensural values — 4/2, where the minim is a half
note**. Ticks are 192 per quarter in both. So a duration stated in quarters means half as much
music as the same statement did before this rewrite. The full evidence for the doubling is in
`PALESTRINA_CORPUS_HEURISTICS.md` §1.1; this document's own figures confirm it independently
three times over — the excursion length distribution (§2.7), the cadence profile's peak position
(§2.4) and the band dwell times (§2.8) all doubled exactly.

**Re-measured 2026-10-24 after the MIDI reader began normalizing its one movement on read** (ISS-161,
his decision "pool on those terms"; the evidence is `Tools\PalestrinaCorpus\Results\SOURCE_COMPARISON.md`).
The motet had entered the corpus in its transcribed frame, every threshold meeting it at twice its
musical value; it is now read in original values with its cut-short notes closed, like the Masses it
sits among. It is 0.17% of the notes, and the re-run moved 35 lines of `TENSION_ANALYSIS.md`, all at
the second decimal or in a count. The figures this document quotes that moved, each put beside the
one it replaces: slices 297,565 → 297,556 and refused slices 3,002 → 3,001 (§1); the dissonant
dyad's maximum 20.80 → 20.40 (a one-slice maximum in a class holding 0.9% of time) and the off-the-minim
mean 18.20 → 18.19 (§2.1–2.2); the one-voice row 67.4% → 67.5% (§2.3); the cadence-neighborhood means
11.93 → 11.92, 13.15 → 13.16, 6.92 → 6.93, 8.68 → 8.67 (§2.4); the 20–30% decile 9.96 → 9.95 and the
integrated tension median 275 → 276, p90 540 → 541 (§2.5); chordal-block time 25.4% → 25.5% and flow
74.6% → 74.5% (§2.9); the dissonance-kind means passive-hold 25.78 → 25.77, agent 21.20 → 21.19,
passing 21.41 → 21.40, cambiata 25.24 → 25.23, anticipation 15.71 → 15.73 with 69.6% → 69.7%,
entered-from-rest 19.06 → 19.05 (§2.8); six voices 12.86 → 12.85 (§3); the sixth-minim mean 5.55 → 5.54
(§2.6). No heuristic T1–T15 turns on any of them. The reason for every difference is the same one:
one movement of 1,319 changed its time frame.

To keep the units unambiguous, durations below are given in **original note values** wherever the
value is the point:

| name | quarters | ticks |
|---|---|---|
| crotchet | 1 | 192 |
| **minim (the tactus, the suspension unit)** | **2** | **384** |
| semibreve | 4 | 768 |
| the 4/2 bar (a breve) | 8 | 1536 |

**Carrying these into the counterpoint engine.** The units map in
`PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md` was written against the old transcription (engine
duration = 2 × corpus duration). That factor no longer applies: the corpus is now in the same
note values the engine uses, so **a duration in this document goes into the engine unchanged**.
The map needs correcting where it is consumed; that is not done here.

### 1.2 THE METRIC CLASSIFIER WAS WRONG UNTIL 2026-08-15 — ISS-163, in this analyzer too

`TensionAnalysis` carried its own beat classifier, hard-coded to 4/4: odd quarters strong, even
quarters weak. In 4/2 that calls **every minim onset** "strong" and every crotchet "weak", which
is not a metric distinction at all. The corpus analyzer's copy of the same defect was fixed
earlier the same day; this one was found while rewriting this document, and the whole battery was
re-run. Both analyzers now call the movement's own `Movement.BeatStrengthAt`, so the three
classes mean the same thing in both documents and in both corpora:

| class | in the 4/2 corpus | in the old 4/4 transcription |
|---|---|---|
| **strong quarter** | quarters 1 and 5 — the semibreve downbeats | quarters 1 and 3 |
| **weak quarter** | quarters 3 and 7 — the other two minims | quarters 2 and 4 |
| **off quarter** | quarters 2, 4, 6, 8 — the crotchet, off the minim | between the quarters |

Every figure in §2.2 and every claim in T4 is stated on the corrected classification, and is
therefore directly comparable with the old numbers. **They reproduce to within about a point**
(§2.2), which is the strongest single check in this document that the enlargement did not change
the style, only the sample.

### 1.3 Where the numbers come from

**Verification.** The instrument-side checks stand unchanged, being about the analyzer and not
the corpus: (1) the tension pipeline was checked against the live `SonorityTensionOracle`
constructed for a D-Dorian context, and its `Tension` and `LimitFor` values are identical to
those used here up to five distinct pitches (at six or more the analyzer's copy of `LimitFor` sets
no limit where the engine's returned 11.5, §4(b)); (2) the stored "Default" asset was compared field by field and then measured
against the pristine `CreateDefault()` over 1,557 real corpus aggregations, 0 differences;
(3) tension proved invariant to the spelling key — over 403 real aggregations measured in C major,
D Dorian and F♯ minor there was **one** disagreement (the two-voice major 2nd G4–A4, 18.40 against
18.60, where the root selection flips), so the corpus's per-file performing transpositions do not
disturb these figures. On the corpus side, the figures re-derived from the emitted CSV by separate
code for this rewrite are: the above-ceiling share and its split by beat class, the triad time by
quality and inversion, the share of triad time at or below the ceiling, the ceiling-raise
admission costs of §4(c), the excursion length distribution against musical units, and the opening
statistics of T10. All agreed with the analyzer. Not every figure was re-quoted after the
2026-10-24 re-run of §1.1, however: seven in §2, §3 and §5 — the counts of evaded kernels, spans,
other-struck and escape events and full-window blocks, the gap p90 and the excursion rate — still
printed values that the re-run's files do not give, and are missing from §1.1's list of moved
figures. They were refreshed on 2026-10-24 after the ISS-166 independent audit
(`Tools\PalestrinaCorpus\IndependentAudit\LEDGER.md`, rows TN-3, TN-5 and TN-12).

**Where it lives.** Analyzer: `Tools\PalestrinaCorpus\TensionAnalysis\` (standalone console
project, committed but not referenced by the app; it links the corpus analyzer's `CorpusModel.cs`,
`CorpusSources.cs`, `Merge.cs`, `Midi.cs`, `Kern.cs`, `Sonorities.cs` and `Paths.cs` by source so
both tools see identical slices and the identical merged corpus, and references the containing
worktree's built `Zylafaun.dll` — build Zylafaun first). `dotnet run` regenerates everything in
about forty seconds. Outputs, beside the corpus analyzer's own:
`Tools\PalestrinaCorpus\Results\TENSION_ANALYSIS.md` (the full statistical dump, committed),
`Results\tension_slices.csv` (all 297,556 slices with tension, metric position, class and ceiling
— 33 MB, **regenerated rather than committed**), `Results\tension_quarters.csv` (the tension
series on the quarter grid — 20 MB, likewise).

**The corpus is not in the repository.** Both sources are third parties' work, measured here and
never redistributed. See `PALESTRINA_CORPUS_HEURISTICS.md` §1 and
`Tools\PalestrinaCorpus\README.md` for how to obtain your own copies.

---

## 2. The measured shape of the curve

### 2.1 The distribution

| statistic | all sounding time | measurable sonorities only |
|---|---|---|
| mean | 9.77 | 9.96 |
| standard deviation | 6.91 | 6.84 |
| p10 | 3.40 | 3.40 |
| p25 | **8.20** | **8.20** |
| p50 | **8.20** | **8.20** |
| p75 | **11.10** | **11.10** |
| p90 | 15.90 | 16.10 |
| p99 | 33.90 | 34.10 |
| max | 81.80 | 81.80 |

The quartiles are not round numbers by accident: **the middle half of Palestrina's sounding time
lies between the root-position major triad (8.20) and the first-inversion major triad (11.10),
and the median is exactly the root-position major triad.** The distribution is not a hump around
a mean — it is a set of narrow spikes at the triad values with a long tail above. (At 37 movements
the median sat one step higher, on the root-position minor triad at 8.60; the larger corpus is
slightly more major.)

**19.5% of sounding time measures above the engine's stable ceiling of 11.5** — the old corpus
gave 19.5% as well.

By the corpus analyzer's own sonority classes:

| class | share of time | mean | median | p90 | max |
|---|---|---|---|---|---|
| complete triad | 58.2% | 9.07 | 8.60 | 11.10 | 15.50 |
| dissonant set | 18.5% | 19.98 | 16.10 | 30.70 | 81.80 |
| 3rd/6th dyad | 14.6% | 4.00 | 4.20 | 4.80 | 4.80 |
| bare 5th/4th | 4.9% | 1.22 | 1.00 | 2.50 | 2.50 |
| single pitch class | 3.0% | 0.00 | — | — | — |
| dissonant dyad | 0.9% | 17.51 | 18.40 | 18.40 | 20.40 |

**96.2% of complete-triad time falls at or below 11.5.** What the ceiling excludes is the
diminished triad (mean 14.8, **3.76%** of triad time), which the style uses routinely in first
inversion, plus a negligible 0.06% of augmented.

### 2.2 The metric grid — the strongest reproduction in the document

| beat class | share of time | mean | p90 | above 11.5 | *old corpus, same classification* |
|---|---|---|---|---|---|
| strong quarter (semibreve downbeat) | 48.8% | 8.30 | 13.60 | 13.2% | *47.6% / 8.52 / 13.4%* |
| weak quarter (the other minim) | 36.0% | 8.20 | 11.10 | 7.1% | *34.5% / 8.65 / 7.9%* |
| off the minim (the crotchet) | 15.2% | **18.19** | 31.00 | **68.9%** | *17.9% / 16.57 / 58.4%* |

The mean on the semibreve downbeat and on the other minim are the same within noise — 8.30 against
8.20, a difference of one tenth on a scale whose standard deviation is 6.91. Off the minim it is
more than double. **53.7% of all above-ceiling time falls on the crotchet** (the old corpus: 53.4%),
and only 7.1% of weak-minim time is above the ceiling.

Restricting to sonorities where a voice actually strikes gives the same answer, which rules out the
possibility that the pattern is an artifact of held notes: struck on the semibreve downbeat, mean
8.32 with 13.3% above; struck on the other minim, 8.21 with 7.1% above; struck on the crotchet,
18.19 with 69.0% above.

Struck against released: sonorities in which at least one voice attacks mean 9.79 with 19.6% above
the ceiling; sonorities formed by a release only mean 5.79 with **0.2%** above. A sonority that
comes into being by a voice letting go is almost never dissonant.

### 2.3 Attack simultaneity

The share column is time-weighted, like every statistic here (§1), and is taken against the
per-sonority ceiling `LimitFor(n)` as the analyzer emits it — 11.5 up to five distinct pitches, no
limit at six or more (§4(b)). Against the flat 11.5 each share would be 0.2 to 2.0 points lower.

| voices striking together | events | mean tension | share of time at or below `LimitFor(n)` |
|---|---|---|---|
| 1 | 99,146 | 11.26 | 67.5% |
| 2 | 81,763 | 9.96 | 77.7% |
| 3 | 67,560 | 8.95 | 87.6% |
| 4 | 37,708 | 8.83 | 94.2% |
| 5 or more | 10,332 | 8.55 | 98.7% |

The old corpus gave 68 / 76 / 86 / 93 / 98% on 14,801 events. At 296,509 events the curve is
unchanged.

### 2.4 The cadence

**9,806 completed suspension cadences** (a suspension kernel that is not evaded; there are 16,727
evaded ones besides, 63.0% of all kernels). Bin *b* covers the quarter beginning *b* quarters from
the arrival; bin 0 is the arrival quarter.

| quarter relative to arrival | −8 | −7 | −6 | −5 | **−4** | **−3** | −2 | −1 | **0** | +1 | +2 | +3 | +4 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| mean tension | 11.92 | 13.16 | 9.05 | 10.63 | **14.05** | **14.37** | 10.53 | 11.32 | **6.93** | 8.67 | 7.04 | 12.13 | 7.99 |
| above 11.5 | 31% | 37% | 11% | 26% | **65%** | **65%** | 24% | 29% | **5%** | 17% | 1% | 32% | 8% |
| complete-triad share | 53% | 47% | 70% | 53% | **10%** | **13%** | **92%** | **88%** | 54% | 46% | 72% | 49% | 66% |

The shape is the old one at twice the resolution, and it is now unmistakable:

- **The dissonance occupies one minim** — bins −4 and −3 together, both at ≈14.2 with 65% above
  the ceiling and a complete-triad share collapsing to 10–13%. In the old corpus this was the
  single bin −2 at 14.68 / 65% / 13%. One bin became two adjacent bins with the same values: that
  is the doubling, and it is what a suspension held for a minim must look like.
- **The resolution occupies the next minim** — bins −2 and −1 at 10.53 and 11.32, with the
  complete-triad share at its neighborhood maximum, 92% and 88%.
- **The arrival is the lowest value in the whole thirteen-quarter neighborhood**, 6.93, with only
  5% of its time above the ceiling. It measures *below* the root-position major triad because only
  54% of arrivals are complete triads — the rest are bare octaves and fifths, which measure 0 to 1.

The rise and fall occupy two minims in total. There is no gradual approach and no decay: by two
quarters after the arrival the curve is at 7.04, below the corpus mean.

### 2.5 Between cadences

**7,053 spans** between consecutive completed suspension cadences (4 to 64 quarters apart, median
**28 quarters** = 14 minims = three and a half bars).

| tenth of the span | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| mean tension | 7.98 | 9.41 | 9.95 | 10.16 | 10.63 | 10.41 | 11.09 | 11.40 | 12.20 | 11.96 |

A steady rise of about 4.0 from the beginning of the span to its end, against 3.8 in the old
corpus. The integrated tension·time of a span is not a stable quantity (median 276, p10 104,
p90 541 — it tracks the span's length); the same figure taken as a **density** is much steadier
(median 10.54 per quarter, p10 7.76, p90 13.90).

### 2.6 The movement

| decile | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| mean tension | 6.73 | 9.96 | 10.30 | 9.84 | 10.02 | 9.95 | 9.84 | 10.38 | 10.43 | 10.35 |
| complete-triad share | 40% | 57% | 59% | 59% | 59% | 59% | 58% | 60% | 63% | 69% |

*(Until 2026-10-24 decile 7's complete-triad share read 59%; the data give 58.48%; ISS-166 audit,
ledger row TN-15.)*

After the first decile the whole movement stays within **9.84–10.43** — a range of 0.6 against a
slice-level standard deviation of 6.91. At 37 movements the range was 1.8; the flatness is not a
small-sample artifact, it is sharper at scale.

Autocorrelation of the tension series sampled on the quarter grid (mean over movements, weighted
by length):

| lag in quarters | 1 | **2** | 3 | **4** | 5 | **6** | 7 | **8** | 9 | **10** | 11 | **12** |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| r | 0.15 | **0.31** | 0.05 | **0.21** | 0.05 | **0.16** | 0.03 | **0.14** | 0.01 | **0.10** | −0.01 | **0.10** |

**This is a finding the old corpus could not show.** The even lags are whole-minim displacements
and the odd lags are half-minim ones, and the two behave completely differently: at whole minims
r runs 0.31 → 0.10 and is still positive six minims out; at half minims it is 0.15 at the first and
then indistinguishable from zero. The curve is essentially *defined on the minim grid* — it does
not correlate with itself between minims at all. The old 4/4 transcription had no way to show this,
because there every lag was a whole minim.

The opening is the one exception to the flatness. Mean tension in the first twelve quarters (six
minims), averaged over the 1,319 movements: 1.82, 1.82, 1.89, 2.21, 2.89, 3.01, 3.16, 3.60, 4.46,
5.08, 4.38, 5.54 — still little more than half the corpus mean after six minims. Counting back
from each movement's last quarter of nonzero tension: −0 through −7 all 7.45 to 7.94, then 9.24,
8.43, 9.56, 8.56. A closing octave or unison measures 0.00, so the count skips it and starts from
the sonority before it; the twenty movements that end on one are measured from there. *(Until
2026-10-24 this read "counting back from each movement's last sounding quarter", which is not the
method that gives these cells; ISS-166 audit, ledger row TN-4.)*

### 2.7 Excursions above the ceiling

| ceiling | excursions | per 100 minims | median length | p90 | max | ≤ one minim |
|---|---|---|---|---|---|---|
| flat 11.5 | 68,030 | 28.3 | 1 crotchet | 1 minim | 5 minims | **92.5%** |
| cardinality-aware `LimitFor(n)` | 64,303 | 26.8 | 1 crotchet | 1 minim | 5 minims | 92.4% |

The old corpus, in its own units, gave 28.3 excursions per 100 minims with 92.7% lasting one minim
or less. **These are the same numbers.** The rate, the median, the ninetieth percentile and the
tail share all reproduce at 18.9× the sample, once the unit is stated correctly. (The analyzer's
own dump reports these in quarters — 14.2 per 100 quarters, median 1.00 q, p90 2.00 q, max 10.00 q
— which is the same thing said in the smaller unit.)

Gap from one excursion's end to the next one's start: median 3 quarters (1.5 minims), p10 1
quarter, p90 13 quarters. 7.5% of excursions run longer than one minim; these are chains of
*different* dissonant verticals, each individually short — the corpus's "no dissonant vertical
lasts more than a minim" law is about a single vertical, and does not stop the curve from staying
high across a succession of them for up to five minims.

### 2.8 The curve as a five-state machine

Bands: **open** below 2, **imperfect** 2 to 5, **triadic** 5 to 11.5, **charged** 11.5 to 20,
**acute** above 20.

| band | share of time | median dwell | *old corpus dwell, in the same musical unit* |
|---|---|---|---|
| open | 7.1% | 1 minim | *1 minim* |
| imperfect | 15.3% | 1 minim | *1 minim* |
| triadic | 58.0% | 1 minim | *1 minim* |
| charged | 11.6% | 1 crotchet | *1 crotchet* |
| acute | 7.9% | 1 crotchet | *1 crotchet* |

Every dwell reproduces exactly. Transition probabilities between contiguous slices (row = the band
left, column = the band entered):

| from \ to | open | imperfect | triadic | charged | acute |
|---|---|---|---|---|---|
| **open** | 22% | 31% | 24% | 22% | 2% |
| **imperfect** | 11% | 28% | 28% | 24% | 9% |
| **triadic** | 3% | 9% | 56% | 14% | 18% |
| **charged** | 6% | 20% | **62%** | 10% | 3% |
| **acute** | 1% | 11% | **73%** | 6% | 9% |

### 2.9 The dissonance figures, priced in tension

Every dissonance event the corpus analyzer classified, joined to the tension of the verticals
sounding during it, duration-weighted over the event's own span:

| figure | events | median duration | mean tension | median | above 11.5 |
|---|---|---|---|---|---|
| passive-hold (a passer against a held note) | 56,995 | 1 crotchet | **25.77** | 27.20 | 97.3% |
| cambiata | 659 | 1 crotchet | 25.23 | 27.00 | **98.5%** |
| irregular-hold | 36,191 | 1 crotchet | 24.27 | 24.60 | 95.9% |
| passing | 32,025 | 1 crotchet | 21.40 | 18.40 | 87.1% |
| agent-of-suspension | 53,241 | 1 crotchet | 21.19 | 18.40 | 93.3% |
| entered-from-rest | 323 | 1 minim | 19.05 | 14.30 | 85.5% |
| **suspension** | 30,023 | **1 minim** | **16.65** | 13.60 | 75.3% |
| neighbor | 7,944 | 1 crotchet | 15.80 | 13.50 | 69.1% |
| anticipation | 460 | 1 minim | 15.73 | 13.60 | 69.7% |
| other-struck | 1,542 | 1 minim | 15.60 | 13.60 | 68.7% |
| appoggiatura | 2,279 | 1 minim | 15.38 | 13.60 | 63.5% |
| escape | 1,502 | 1 minim | 14.35 | 13.60 | 60.9% |

### 2.10 Texture blocks

**A block is a triad run of at least a BREVE**, settled under ISS-164 on 2026-08-16. It had been
768 absolute ticks under the words "at least one whole note" — a breve of music in the old
transcription and a semibreve here, so the requirement had silently halved.
`PALESTRINA_CORPUS_HEURISTICS.md` §4.0.1 has the evidence; the short form is that only the breve
reproduces the 37-movement corpus, on three separate figures. Both analyzers take the value from
the same named constant, so the two documents cannot drift apart on it.

**7,710** chordal blocks with a full two-semibreve window on both sides:

| | mean tension | above 11.5 |
|---|---|---|
| two semibreves before | 10.77 | 27.2% |
| inside the block | 8.99 | 3.1% |
| two semibreves after | 11.42 | 28.6% |

Taken over all time rather than around blocks: inside a chordal block, **25.5%** of sounding time
at mean 8.88 with 2.7% above the ceiling; polyphonic flow, **74.5%** at mean 10.08 with 25.3%
above. (At the semibreve minimum the same corpus reads 41.7% / 9.02 / 3.3% inside and 58.3% /
10.31 / 31.2% outside — the figures this document carried on 2026-08-15, superseded.)

The contrast is *sharper* at the longer minimum, which is what one expects if the longer runs are
the real homophony: 2.7% of block time above the ceiling against 25.3% of flow time, a ratio of
nine to one where the semibreve gave nine-and-a-half to one on a much more diluted definition.

### 2.11 The level of the curve, per movement

Per-movement mean tension: median 9.68, range 3.91 to 15.81, standard deviation 1.56. Across the
1,319 movements it correlates with the mean number of voices sounding at **r = 0.82** and with the
share of time spent in dissonant sets at **r = 0.73**. A two-term least-squares fit:

> mean tension ≈ 1.67 + 1.46 × (mean voices sounding) + 13.42 × (share of time in dissonant sets)

with residual standard deviation 0.54 against a raw 1.56 — the two terms account for 88% of the
between-movement variance.

Per mass, the extremes of 101 Masses: lowest **Missa Ad fugam** 7.17 (3.17 mean voices), then
Missa Spem In Alium 8.04, Missa Virtute magna 8.05, Missa Io mi son giovinetta 8.06, Missa Sine
nomine (Mantuan) 8.10. Highest **Missa Confitebor tibi** 11.95 (5.28 voices), then Missa Dum
complerentur 11.55, Missa De beata virgine (1570) 11.53, Missa Fratres Ego Enim Accepi 11.50,
Missa Viri Galilaei 11.45. Missa Papae Marcelli sits at 11.20 (4.67 voices). The whole per-mass
table is in `Results\TENSION_ANALYSIS.md` §10.

Per number of voices sounding: 1 voice 0.00, 2 voices 4.05, 3 voices 8.37, 4 voices 10.79,
5 voices 11.84, 6 voices 12.85, 7 voices 14.61, 8 voices 13.96 (3,027 slices in 45 movements,
0.92% of sounding time; seven voices hold 1,012 slices, 0.31%). The rise is therefore not
monotone at the top: eight voices measure below seven. *(Until 2026-10-24 this list stopped at
seven voices; ISS-166 audit, ledger row TN-6.)*

---

## 3. The heuristics

Numbered T1–T15 to keep them distinct from the constraint list in
`PALESTRINA_CORPUS_HEURISTICS.md` §10. **Durations are original note values** (§1.1): the minim is
the tactus and the suspension unit, and these values go into the engine unchanged.

**T1 — The resting value of the curve is 8.2, and the working band is 8.2 to 11.5.**
The middle half of sounding time lies in 8.20–11.10, with the median exactly on the root-position
major triad; 58.0% of the time sits in the triadic band. A generator that holds the curve inside
8.2–11.5 and leaves it only briefly reproduces nearly three fifths of the style's harmonic surface
by construction.

**T2 — A fifth of the style lives above the stable ceiling, and that is correct.**
19.5% of sounding time measures above 11.5 — the identical figure at 37 movements and at 1,319. A
categorical per-sonority refusal at that ceiling cannot write this style: it forbids one fifth of
what Palestrina writes. Either the ceiling is a **price** rather than a refusal in this style, or
it is gated by metric position (T4). This is a question for a ruling, not a fact to act on unasked.

**T3 — Above-ceiling states are brief and frequent, never sustained.**
28.3 excursions per 100 minims; median length one crotchet; **92.5% last one minim or less**; the
longest in the corpus is five minims. Median gap between excursions one and a half minims. Every
one of these figures reproduces the 37-movement measurement. Generator rule: an above-ceiling state
may last one minim, exceptionally up to five across a chain of different verticals, and must then
return to the triadic band.

**T4 — Metric position, not magnitude, is what licenses tension.**
Off the minim the mean is 18.19 and 68.9% of that time is above the ceiling; on the semibreve
downbeat 8.30 and 13.2%; on the other minim 8.20 and 7.1%. **The minim grid is the consonance
grid**, and the two minim positions are not distinguishable from each other — the strong/weak
distinction inside the bar does almost nothing to tension, while the on-minim/off-minim distinction
does nearly all of it. Generator rule, in the same three-way form the corpus's dissonance grammar
takes: free off the minim; on a minim only as a prepared suspension; and do not spend effort
distinguishing the first minim of the bar from the third.

*This heuristic was measured on a broken classifier until 2026-08-15 (§1.2). Its statement did not
change, because the defect happened to collapse two categories that behave alike; the numbers did.*

**T5 — Measured tension does not rank stylistic licence; it inverts it.**
The most regulated figure in the style, the suspension, is the **least** tense of the three held
dissonances (16.65, 75.3% above ceiling, against 24.27 for the irregular hold and 25.77 for the
passive hold) and sits in the lower half of §2.9's table, below the passing note's 21.40; only five
struck kinds — neighbour, anticipation, other-struck, appoggiatura and escape, 14.35 to 15.80 —
measure below it. *(Until 2026-10-24 this called the suspension "the least tense of the struck
dissonances"; the suspension is not a struck figure, and those five struck kinds are less tense;
ISS-166 audit, noted in passing by the tension verifier.)* The least regulated — the incidental
collision of a passing note against held notes — is the **most** tense (25.77, 97.3%), and the cambiata, a figure
the style admits only in a specific shape, has the highest above-ceiling share of any figure
(98.5%). Consequence: **the tension oracle cannot stand in for the dissonance grammar.** Use
tension to choose *which sonority*; use the figural and metric grammar to decide *how a dissonance
is treated*. A system that priced dissonance by tension alone would write cambiatas freely and
suspensions sparingly, which is the style upside down. At 37 movements this rested on 42 cambiatas;
at 659 it is not a small-sample effect.

**T6 — Rhythmic unison buys consonance, at a measured rate.**
P(sonority at or below its ceiling | k voices strike together) = 0.674, 0.777, 0.876, 0.942, 0.987
for k = 1…5+ (time-weighted, against the per-sonority ceiling `LimitFor(n)`, as in §2.3), and the
mean tension falls 11.26 → 8.55 across the same range. **Use the table, not a line**: the old linear approximation P ≈ 0.68 + 0.075 × (k − 1) understates the middle of the range
by up to five points. What the numbers say plainly is that each added simultaneous attack removes
roughly half of the remaining chance of a non-stable sonority (residuals 0.326, 0.223, 0.124, 0.058,
0.013). Generator rule, unchanged: when four or more voices strike together, write a consonant
triad.

**T7 — The cadence is one minim of dissonance, one minim of resolution, then the lowest value in
the neighborhood.** Target values, relative to the arrival:

> tension(arrival − 1 minim, both crotchets) ≈ **14.0 and 14.4** ·
> tension(arrival − half a minim … the resolution minim) ≈ **10.5 and 11.3** ·
> tension(arrival) ≈ **6.9**

with the resolution minim's complete-triad share at 92% and 88% — its neighborhood maximum — and
the arrival's at 54%, because roughly half the arrivals are bare octaves or fifths. The four
quarters before the dissonance sit at or slightly above the corpus mean (9.1–13.2), and by one
minim after the arrival the curve is at 7.0, below it. **There is no approach ramp to build and no
decay to write** — the whole event is two minims wide.

**T8 — Between cadences the curve rises steadily, and that is the only intermediate-scale shape.**
Over 7,053 spans (median 28 quarters = three and a half bars), the tenth-by-tenth means run
7.98 → 11.96. A linear approximation for a generator planning a span is

> expected tension at normalized position *p* in the span ≈ **7.8 + 4.4 p**

with the tenth-by-tenth table of §2.5 as the ground truth (the real curve rises faster in the first
third than the line does). Do not turn this into a summed budget over the span — the integrated
tension·time is unstable (p10 104, p90 541) because it tracks the span's length; the density is
what is stable (p10 7.76, p90 13.90). Ruling C9-16's amendment of 2026-08-02 removed the span-level
numeric budget from the engine, and nothing here reopens it.

**T9 — There is no movement-scale tension trajectory. Do not plan one. But the curve is defined on
the minim grid.** After the opening decile every decile of every movement sits between 9.84 and
10.43, a range of 0.6 against a slice-level standard deviation of 6.91 — flatter at 1,319 movements
than the 1.8 measured at 37. All of the structure is local. **What the enlarged corpus adds is the
period**: the autocorrelation at whole-minim lags runs 0.31, 0.21, 0.16, 0.14, 0.10, 0.10 out to
six minims, while at half-minim lags it is 0.15 and then zero. So a generated tension curve should
be *sampled on the minim*, and successive minims should carry a weak positive correlation that
decays to about a third of its initial value over three bars — but nothing above that scale should
be planned. If a large-scale shape is wanted in generated music it will have to come from somewhere
other than imitation of this corpus.

**T10 — The opening's shape is produced by the entry schedule, not set independently.**
Mean tension over the first six minims climbs 1.82 → 5.54, little more than half the corpus mean at
the end of that stretch, because **67.8% of movements begin with a single voice sounding** and the
first complete triad arrives a median of 16 quarters (8 minims, two bars) in. A generator that
schedules staggered imitative entries gets this shape for free; a generator that sets an "opening
tension" dial is setting the same thing twice. *Correction from the 37-movement text, which said
"35 of 37 movements begin on one voice or a unison" — 95% against the true 68.7%. The small corpus
overstated how uniformly monophonic Palestrina's openings are; the shape of the ramp survives, the
near-universality does not.*

**T11 — The close settles onto a held consonance for about one bar.**
Counting back from the last quarter of nonzero tension (§2.6), −0 through −7 all measure 7.45 to
7.94 — eight cells, one 4/2 bar, at the same value, so in nearly every movement one sonority is held across the final
breve. It is preceded by 8.4–9.6. So the approach to the end runs above the corpus mean and the end
itself sits below it. (7.45 is a mean over 1,319 movements; it falls below the root-position major
triad's 8.20 because in a minority of movements the −0 cell holds a bare fifth (1.00, 95
movements, about half a point of the pull) or a bare third or sixth (3.40, 78 movements, about
three tenths). A closing octave or unison measures 0.00 and is skipped by the count, so it pulls
nothing.) *(Until 2026-10-24 this said the mean falls "because a minority of movements close on a
bare fifth or octave, which measures 1.00 or 0.00" and counted back from "the last sounding
quarter"; under the method that gives 7.45 the octave cells are skipped; ISS-166 audit, ledger row
TN-4.)* The old corpus measured the same held value over four transcription quarters — the same
breve, in the halved unit.

**T12 — A chordal block is an inserted low-tension state with no approach and no decay.**
Before 10.77 / inside 8.99 / after 11.42, over 7,710 blocks; the level before and after is the
same within noise, and 3.1% of block time is above the ceiling against 27.2% just outside it.
Generator rule: entering a block drops the curve to the triad value at once, and leaving it
restores the previous level at once. This matches the attack-density switch measured in
`PALESTRINA_CORPUS_HEURISTICS.md` §7.2 and is the tension-side statement of the same fact. The
heuristic survived the block minimum being redefined from a semibreve to a breve (§2.10), which
cut the block count by two thirds and left the before/inside/after shape untouched — a definition
change that alters the population but not the finding is the best evidence a finding is real.

**T13 — The level of the curve is a consequence of texture, not a style parameter.**
Across the 1,319 movements, mean tension ≈ 1.67 + 1.46 × (mean voices) + 13.42 × (dissonant-set
time share), residual standard deviation 0.54 against a raw 1.56 — 88% of the between-movement
variation is accounted for by two things a generator already sets. Do not expose a "tension level"
dial for this style: set the voice count and the dissonance rate, and the level follows. The
per-voice-count means (2 voices 4.05, 3 voices 8.37, 4 voices 10.79, 5 voices 11.84, 6 voices 12.85,
7 voices 14.61, 8 voices 13.96 — the one step that falls, §2.11) are the table to consult when a
texture change is planned. *(Until 2026-10-24 the list stopped at seven voices; ISS-166 audit,
ledger row TN-6.)* The spread across
individual Masses — 7.17 for Missa Ad fugam at 3.17 voices, 11.95 for Missa Confitebor tibi at 5.28
— is almost entirely the voice count, not a compositional choice about tension.

**T14 — The curve is well described by a five-state machine, which is directly implementable.**
Band time shares and median dwells: open 7.1% / 1 minim, imperfect 15.3% / 1 minim, triadic 58.0% /
1 minim, charged 11.6% / 1 crotchet, acute 7.9% / 1 crotchet — every dwell identical to the
37-movement measurement in musical units. The two rows that carry the style are **charged → triadic
62%** and **acute → triadic 73%**: a charged or acute sonority returns to the triadic band on the
very next slice about two thirds to three quarters of the time. The full matrix is in §2.8.

**T15 — The corpus's own consonance boundary is 10.7; the ruled ceiling of 11.5 is close and admits
96.2% of triad time.** The threshold that best separates complete triads from dissonant sets is
**10.7** (balanced accuracy 93.1%, unchanged from 93.7% at 37 movements): 86.3% of triad time falls
at or below it and 99.9% of dissonant-set time above it. At the ruled 11.5, **every** complete-triad
slice that is excluded is diminished or augmented — measured, not inferred: triad-above-ceiling
time is 3.8% of triad time, which is 2.22% of all sounding time, and of those 2.22 points
diminished first inversion is 1.97, diminished root 0.11, diminished second 0.10, augmented 0.04
in total, and major and minor triads contribute **nothing at all**. *(Until 2026-10-24 this read
"of the 3.8% of all sounding time that is triad-above-ceiling"; 3.8% is of triad time; ISS-166
audit, ledger row TN-8.)* Whether a Palestrina harmonic-idiom context should bring the
diminished triad inside the ceiling is a question for a ruling; see §4(c).

### The complete triad table, exhaustively

Every set of 3, 4, 5 or 6 distinct pitches within MIDI 48–84 whose pitch-class set is a complete
major or minor triad measures exactly one of six values. *(Until 2026-10-24 this sentence carried
the scan's count, "2,214 voicings across three roots". The rule as written cannot give that count:
it gives 297 voicings per triad, or 561 for a triad containing C, the one pitch class with four
pitches in that range, so three roots in both qualities make 1,782, 2,046 or 2,310 depending on the
roots; the scan's exact enumeration rule was not recorded. The result does not rest on the count:
every complete major or minor triad slice in the corpus, 150,330 of them, carries exactly its
inversion's value below. ISS-166 audit, ledger row TN-14.)*

| position | major | minor |
|---|---|---|
| root | **8.20** | **8.60** |
| first inversion | 11.10 | 10.60 |
| second inversion | 10.20 | **11.50** |

Tone count, register, spacing and doubling change nothing: the value depends on the inversion and
nothing else. That is ruling D48 working as ruled — inversion changes tension, spacing must not.
The diminished triad measures 14.20–15.50 by position and root selection, the augmented 12.10 in
all three positions. *(This scan is a property of the analyzer, not of the corpus, and is unchanged
by the enlargement.)*

In the corpus, diminished triads occupy **3.76% of triad time and 90.2% of that is first inversion**
(of slice time; `PALESTRINA_CORPUS_HEURISTICS.md` §6.3 and §14.1 give 90.3%, measured over triad
runs) — exactly where the tritone sounds between two upper voices rather than against the lowest.
The old corpus gave 3.2% and 87%; the preference for first inversion is stronger at scale, not weaker. The
diminished triad's own behavior is measured in full in `PALESTRINA_CORPUS_HEURISTICS.md` §14
(ISS-135(b)), which adds the finding that the augmented-fourth voicing is the **majority** at 61.4%
and that it expands only 16% of the time.

---

## 4. What this says about the engine's present constants

These are observations about code that is already built, offered for a ruling; nothing here has
been changed.

**(a) `StableLimit` = 11.5 as a categorical refusal refuses a fifth of the style.** 19.5% of
Palestrina's sounding time measures above it, at both corpus sizes. The ruled *definition* (D50.1:
the most tense close-position consonant triad, any inversion) is sound and this corpus confirms it
— 96.2% of complete-triad time falls at or below 11.5. What the corpus does not support is treating
the ceiling as a categorical bar on what may sound, since the style spends about one fifth of its
time above it, in excursions of a crotchet to a minim.

**(b) The cardinality-aware ceiling `LimitFor(n)` was inert, and has been REMOVED (ruling D108.1,
2026-08-06).** The engine's function returned exactly 11.500 for n = 3, 4, 5 and 6 — verified by
constructing the real `SonorityTensionOracle` and asking it, and separately by re-deriving its
construction. The analyzer's own copy of the function, the one behind its `Ceiling` column, agrees
for n = 3, 4 and 5 and departs at six or more distinct pitches: there it returns Infinity, no limit
at all ("beyond the oracle's construction", `TensionAnalysis\Corpus.cs`), where the engine's went
on measuring with two doublings and returned 11.5. *(On 2026-10-24 this sentence was cut to "for
n = 3, 4 and 5" on the evidence of the `Ceiling` column, Infinity for all 9,211 slices of six or
more distinct pitches; ISS-166 audit, ledger row TN-10. The column is right, but it is the
analyzer's copy, not the engine's function. Restored 2026-10-25 from the removed engine code,
commit bc5d17f3.)* The reason was structural: under the stacked-over-lowest pair reading an
octave doubling never creates a closer instance pair than the voicing already contains. The exhaustive scan under T15 closed the
question: no voicing of a major or minor triad, at any tone count from 3 to 6, in any spacing,
exceeds 11.5. Removal was behavior-neutral in the engine, at every tone count: its `LimitFor`
never returned anything but 11.5. ISS-134, closed; the reasoning is in RULINGS.md under D108. The
enlarged corpus re-confirms it below six pitches: the flat ceiling excludes 19.5% of sounding time
and the analyzer's per-sonority column 18.6%, and the difference, 0.94 points, is entirely the
sonorities of six or more distinct pitches, to which the analyzer's copy sets no limit and the
engine's set 11.5. *(ISS-166 audit, ledger ruling 8, 2026-10-25.)*

**(c) The diminished triad sits above the ceiling, and raising the ceiling is the wrong instrument
for admitting it.** Settled by ruling D108.2/D108.3: the mechanism is `HarmonicIdiomContext`.
Measured cost of a blanket raise on the enlarged corpus, as a share of all sounding time newly
admitted:

| raise the ceiling to | newly admitted | of which dissonant sets | of which triads |
|---|---|---|---|
| 12.5 | 1.21% | 1.17 | 0.04 |
| 14.0 | 6.16% | 6.12 | 0.04 |
| 15.0 | 8.70% | 6.55 | **2.15** |
| 15.5 | 9.24% | 7.02 | 2.22 |

A ceiling set high enough to take in the diminished triads takes in **three times as much dissonant
tissue as triad** — the same verdict the 37 movements gave, at the same magnitudes. The style's own
reckoning points elsewhere: 90.2% of the corpus's diminished-triad slice time is **first
inversion**, the one position where the tritone sounds between two upper voices instead of against the lowest —
which is the same lowest-voice-relative rule the corpus's dissonance definition already uses (a 4th
or tritone is dissonant *above the lowest sounding voice*; between upper voices it is not).
`HarmonicIdiomContext` v1 carries only a flat 12-class consonance classification and gates the
two-pitch-class dyad floor, so as built it cannot express this. The mechanism is a question for a
ruling.

---

## 5. Caveats

1. **These numbers describe the app's tension model, not a psychoacoustic ground truth.** If the
   interval-turbulence table, the root-resonance table, the pair reading or the dyad floor are
   retuned, every figure here moves. They are cheap to regenerate: `dotnet run` in
   `Tools\PalestrinaCorpus\TensionAnalysis`, about forty seconds.
2. **The corpus's caveats carry over** — see `PALESTRINA_CORPUS_HEURISTICS.md` §1.2 for what the
   encoding does and does not carry. Two matter here: the kern corpus marks **no editorial ficta at
   all**, so an accidental's provenance is unknown throughout and no ficta-versus-written
   distinction can be drawn from these figures; and per-file performing transpositions are
   immaterial to tension (§1.3, verification 3).
3. Slices holding a single distinct pitch measure 0 and are included in the "all sounding time"
   figures; excluding them raises the overall mean from 9.77 to 9.96 and changes nothing else
   materially.
4. The cadence profile of §2.4 is built from the 9,806 **completed** suspension cadences. The
   16,727 evaded preparations were not profiled separately; that remains the obvious next
   measurement, and it is now more pressing than it was, since evasion is **63.0%** of the style's
   cadential behavior at this corpus size against the 58% the small corpus showed.
5. **ISS-164 is fixed** (2026-08-16). It touched this document at one point — the chordal-block
   minimum, now a breve and taken from a shared named constant rather than written as ticks in each
   analyzer (§2.10). The other absolute-tick thresholds in the tension battery — the excursion
   measure, the band definitions, the cadence and span windows — are either unitless or stated in
   this document in musical units, and were checked when it was rewritten.
6. **ISS-162 is fixed** (2026-08-16) **and never affected this document.** That defect was in the
   corpus analyzer's per-voice rows, which labelled rank buckets with MIDI channel names. Nothing
   in the tension battery is bucketed by voice identity; §2.11 and T13 use the *number* of voices
   sounding, which is a count and carries no labels.
7. Not measured: the same battery over Byrd and Lassus, which the style triangle will need for its
   other two corners; and the tension curve of the reduced-voice sections as a class.

# Independent audit, round 2 — verifier `tension` (2026-10-24)

## Header

**Task.** Adversarial verification of the sixteen Findings in `round1/tension.md` against
`Design, etc/PALESTRINA_TENSION_HEURISTICS.md` §1.3, §2, §3 and §4. For each finding I tried to
refute it: recomputed the figure with my own Perl from the raw CSVs, tried the readings the auditor
named plus at least one more, and tested the pre-normalization frame of the motet Sicut cervus where
a count sat near the printed one.

**Read.** `round1/AUDIT_BRIEF.md`, `round2/VERIFY_BRIEF.md`, `round1/tension.md` (Findings and the
table rows they cite). The document's §1 (lines 38–47) for its weighting convention, and two lines
of `PALESTRINA_CORPUS_HEURISTICS.md` (771, 793) to confirm the block counts the auditor quoted.
Nothing under `round1/tension/`, nothing under the analyzer folders, no `.md`/`.pdf` in `Results/`.

**Files used** (all `Tools/PalestrinaCorpus/Results/`, dated 2026-10-24 12:01–12:05 unless noted):
`tension_slices.csv` (297,556 rows), `tension_quarters.csv` (481,989 rows), `cadences.csv` (71,251),
`dissonance_events.csv` (223,184), `triad_runs.csv`; `trajectory_cells.csv` only for its date
(2026-08-31). Conventions: ticks, 192 per quarter; "above 11.5" strictly greater; time shares in
ticks; contiguity = `Start == previous Start + DurTicks` within a file; BOM and CRLF stripped.

**One fact established on the way, used in several verdicts.** The documents' block counts
(tension document 7,700; corpus document 9,015) and the span count 7,056 reproduce EXACTLY when the
motet's ticks are halved — the frame before its 2026-10-24 re-read in original values (today's
frame gives 7,710 / 9,026 / 7,053). Several knife-edge figures in §2 are therefore pre-normalization
values that were correctly computed then and are stale against today's CSVs. Where that is the
whole story I say "CONFIRMED (stale)".

**Scripts** (all in `Tools/PalestrinaCorpus/IndependentAudit/round2/tension/`, run with `perl <script>`):
`01_profile.pl` (vocabularies, Ceiling by distinct pitches, mean by voices), `02_simultaneity.pl`
(Finding 1, four variants), `03_dissonance.pl` (Finding 2, three variants), `04_closing.pl`
(Finding 4, three anchors), `05_slices_misc.pl` (Findings 7, 8, 10, 15), `06_excursions.pl`
(Findings 5, 12; five percentile rules), `07_populations.pl` (Findings 3, 9; Struck by Kind),
`08_spans_tenths.pl` (Findings 11, 13; span-boundary variants; motet span test),
`09_voicings.pl` (Finding 14), `10_variants.pl` (gap populations, decile variants, motet events),
`11_spans_bucketing.pl` (Finding 11 slice-level bucketing; motet old-frame blocks; triad values),
`12_oldframe.pl` (Findings 5, 12, 15 with the motet's ticks halved), `13_closing_cell_values.pl`
(Finding 4, what the −0 cell holds).

---

## Finding 1 — §2.3's "share at or below the ceiling" (lines 209–215) and T6 (line 453)

**Restatement.** The document prints 67.5 / 77.7 / 87.6 / 94.2 / 98.7% for 1, 2, 3, 4, 5+ voices
striking; the auditor says these reproduce only as TIME shares against the per-slice `Ceiling`
column (infinite for six or more distinct pitches), not as event shares and not against the flat
11.5, and that the heading "events" misleads.

**Recomputation** (296,509 struck slices; counts 99,146 / 81,763 / 67,560 / 37,708 / 10,332 and
means 11.26 / 9.96 / 8.95 / 8.83 / 8.55 agree exactly):

| variant | k=1 | k=2 | k=3 | k=4 | k=5+ |
|---|---|---|---|---|---|
| A time share, Tension ≤ `Ceiling` column | **67.46** | **77.70** | **87.63** | **94.24** | **98.73** |
| B time share, Tension ≤ 11.5 flat | 65.47 | 76.71 | 87.39 | 93.99 | 97.59 |
| C event share, Tension ≤ `Ceiling` | 59.10 | 73.41 | 86.34 | 92.91 | 98.19 |
| D event share, Tension ≤ 11.5 flat | 56.53 | 71.91 | 85.97 | 92.56 | 96.49 |

Only A reproduces the five printed figures (and T6's 0.674 … 0.987 and its residuals).

**Readings under which the document is right.** Two of the auditor's three objections fall:
(i) the document's §1 (line 44) states "Every statistic is duration-weighted", so a time share is
the document's declared convention and the "events" heading is only the count column's label;
(ii) T6 says "at or below ITS ceiling", which names the per-sonority ceiling `LimitFor(n)`. What
remains: §2.3 itself says "the ceiling", and up to that point in the document "the ceiling" means
the engine's 11.5 (line 167); §4(b) calls `LimitFor(n)` inert, yet it is not inert in the
analyzer's output (Finding 10), so the two readings the document itself licenses differ by 2.0
points at k = 1 and 1.1 at k = 5+.

**Verdict: UNDECIDED.** The weighting half of the finding is refuted by the document's own §1; the
ceiling half stands as an unpinned definition (A vs B), traceable to Finding 10.

**Severity: MINOR** (the auditor gave none). The monotone rise and the generator rule survive under
all four variants; the largest gap between readings the document's words allow is 2 points.

*Plainly:* the table's numbers are right under the document's stated rule that everything is
weighted by duration; what the table does not say is that "the ceiling" here is the per-sonority
one, which is infinite for six or more pitches — against the flat 11.5 the first figure would be
65.5%, not 67.5%.

---

## Finding 2 — §2.9's "above 11.5" column (lines 340–353), reused in T5

**Restatement.** The auditor says the twelve "above 11.5" values are the duration-weighted share
of EVENTS whose average tension exceeds 11.5, not the share of dissonant time above 11.5, and that
the heading should say which.

**Recomputation.** Every event joined to the slices overlapping its span (0 unmatched of 223,184).
Counts, median durations, means agree exactly (other-struck 1,542 and escape 1,502 as the auditor
found). Three readings of "above 11.5":

| kind | T: time share > 11.5 | W: duration-weighted share of events with span-mean > 11.5 | E: plain share of events with span-mean > 11.5 | printed |
|---|---|---|---|---|
| passive-hold | 97.2 | **97.3** | 97.2 | 97.3 |
| cambiata | 98.2 | **98.5** | 98.6 | 98.5 |
| irregular-hold | 95.9 | **95.9** | 95.9 | 95.9 |
| passing | 86.1 | **87.1** | 90.5 | 87.1 |
| agent-of-suspension | 93.1 | **93.3** | 94.4 | 93.3 |
| entered-from-rest | 84.5 | **85.5** | 88.5 | 85.5 |
| suspension | 73.3 | **75.3** | 78.2 | 75.3 |
| neighbor | 67.1 | **69.1** | 79.6 | 69.1 |
| anticipation | 69.3 | **69.7** | 69.6 | 69.7 |
| other-struck | 68.3 | **68.7** | 70.7 | 68.7 |
| appoggiatura | 63.0 | **63.5** | 69.2 | 63.5 |
| escape | 60.0 | **60.9** | 62.3 | 60.9 |

W reproduces all twelve. The "median" column settles which statistic the table is built on: it
reproduces as the duration-weighted median of PER-EVENT means (cambiata 27.00, entered-from-rest
14.30, irregular-hold 24.60) and NOT as the median of slice time inside events (26.90, 13.60,
24.70). So every column of the table is a statistic of the per-event tension.

**Reading under which the document is right.** The table's own preamble (line 338): each event is
"joined to the tension of the verticals sounding during it, duration-weighted over the event's own
span" — one tension per event; and §1 line 44: every statistic is duration-weighted. Those two
sentences define reading W and nothing else. The auditor measured a different statistic (T) that
the document never states and reported the gap as a defect.

**Verdict: REFUTED.** The column is what the document's preamble and convention say it is; the
auditor compared it with a quantity the document does not claim.

**Severity:** not a defect (the auditor's MINOR becomes moot). The ranking T5 rests on is the same
under T, W and E anyway.

*Plainly:* the table gives each dissonance one tension figure, its average while it sounds, and
then asks what fraction of the dissonances (weighted by how long they last) are above 11.5; that is
what the numbers are, and it is what the paragraph above the table says they are.

---

## Finding 3 — four counts one or two off today's CSVs (lines 222, 249, 351, 353, 364; T8, T12)

**Restatement.** The document prints 16,725 evaded kernels, 7,056 between-cadence spans,
1,543 other-struck and 1,501 escape events, 7,700 blocks with full windows; the auditor finds
16,727 / 7,053 / 1,542 / 1,502 / 7,710 in today's files.

**Recomputation.** Today's CSVs: evaded rows 16,727 (distinct arrivals 13,148 — not 16,725 either;
63.04% of evaded + completed-suspension kernels, matching the printed 63.0%); completed-suspension
spans with 4 ≤ gap ≤ 64 quarters: 7,053 (8,528 consecutive pairs, 12 shorter, 1,463 longer, two
zero-length duplicates; the same by rows or by distinct arrivals); other-struck 1,542, escape
1,502; blocks with StartTick ≥ 1,536 and EndTick + 1,536 ≤ movement end: 7,710 (strict
inequalities 7,658; windows fully sounding 7,556; windows free of other blocks 4,658).

**Reading under which the document is right — the motet's old frame.** The motet's 19
completed-suspension gaps are 20 36 44 36 64 16 12 84 44 100 28 32 36 24 96 44 56 28 52 quarters:
16 lie in 4..64 today; with the motet's ticks halved all 19 do, and 7,053 − 16 + 19 = **7,056**.
The motet has 15 blocks today, 14 with windows; in the halved frame (runs of ≥ 16 of today's
quarters, windows of 3,072 ticks) it has 4 and 4, and 7,710 − 14 + 4 = **7,700**. Both printed
counts are exactly the pre-normalization values. The evaded count (the motet holds 36 evaded rows
today) and the other-struck/escape pair (the motet holds 2 and 2) are consistent with the same
cause but cannot be verified by rescaling, since cadence and dissonance classification depend on
durations in ways a scale factor does not reproduce.

**Verdict: CONFIRMED (stale).** The counts do not match the CSVs the document's text now rests on;
the cause is that §2.4, §2.5, §2.9 and §2.10 were not refreshed after the motet's re-read, not a
counting error. The auditor's remark that "no reading of 4 to 64 adds three" is true of today's
data only. Note also that the auditor's closing clause ("except the tenth-by-tenth row") is
withdrawn by Finding 11 below: that row reproduces exactly on today's 7,053 spans.

**Severity: MINOR** (agree). Every statistic built on these populations prints the same.

*Plainly:* the four counts are the ones the data gave before one motet was re-read at its original
note values; the data today give numbers one to ten away, and nothing built on them changes.

---

## Finding 4 — closing cells of §2.6 (lines 289–290) and T11 (lines 508–513)

**Restatement.** The document says "counting back from each movement's last sounding quarter" the
cells −0…−7 read 7.45 to 7.94, then 9.24, 8.43, 9.56, 8.56; the auditor says these are counted
back from the last quarter whose tension is NOT ZERO, and that T11's explanation (octaves at 0.00
pull the mean down) is inconsistent with that method.

**Recomputation** (1,319 movements; the grid holds exactly one trailing silent cell per movement
beyond its last sounding quarter):

| anchor | −0 | −1 | −2 | −3 | −4 | −5 | −6 | −7 | −8 | −9 | −10 | −11 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| last NONZERO quarter | **7.45** | **7.45** | **7.62** | **7.64** | **7.69** | **7.47** | **7.94** | **7.78** | **9.24** | **8.43** | **9.56** | **8.56** |
| last SOUNDING quarter | 7.33 | 7.33 | 7.44 | 7.45 | 7.62 | 7.38 | 7.84 | 7.62 | 9.17 | 8.42 | 9.56 | 8.59 |
| last grid row | 0.00 | 7.33 | 7.33 | 7.44 | 7.45 | 7.62 | 7.38 | 7.84 | 7.62 | 9.17 | 8.42 | 9.56 |

Only the nonzero anchor reproduces. Twenty movements end on an octave or unison (0.00) for 4, 8 or
16 quarters; the nonzero anchor skips those cells. What the −0 cell holds under that anchor:
8.20 ×1,124, 1.00 ×95 (bare fifth), 3.40 ×78 (third or sixth), 14.80 ×7, 8.60 ×7, 10.60 ×6, two
others — no 0.00 at all. The pull below 8.20 is 0.52 points from the bare fifths and 0.28 from the
thirds and sixths; octaves contribute nothing under the method that yields 7.45. The opening row
(1.82 … 5.54) reproduces exactly. Excluding the motet changes no cell.

**Reading under which the document is right.** From the quarter grid alone, silence and a unison
both read 0, so an analyzer working on the grid cannot find the last sounding quarter except as the
last nonzero one; that explains the method but does not make "last sounding quarter" accurate, and
the T11 sentence names the one case (0.00) the method excludes while omitting the thirds and sixths
that contribute as much as the fifths.

**Verdict: CONFIRMED.**

**Severity: MINOR** (agree). The heuristic — a held consonance across the final breve, preceded by
higher values 8.4–9.6 — holds under both anchors.

*Plainly:* the numbers come from counting back from the last quarter with a non-zero reading, so
the twenty movements that end on a bare octave are measured one sonority early; the sentence that
blames octaves for the 7.45 is therefore wrong — it is bare fifths and thirds that pull it down.

---

## Finding 5 — gap between excursions, p90 "12.5 quarters" (line 305)

**Restatement.** The auditor says the usual percentile rules give 13 and that 12.5 "can only come
from a percentile rule that interpolates halfway across the jump".

**Recomputation.** 68,030 excursions above the flat 11.5, 66,717 gaps. Gaps are NOT all whole
quarters: 2,703 are fractional because slices start on half-quarters, and 22 gaps are exactly
12.5 quarters. Cumulative share today: 0.89958 at 12 q, 0.89991 at 12.5 q (7 gaps short of 90%),
0.91399 at 13 q. Nearest-rank, linear interpolation (R type 7), Excel-exclusive (type 6) all give
13; a midpoint-of-jump rule gives 12.83, not 12.5; a population excluding the 119 gaps that span a
silence gives 12. Median 3 and p10 1 under every rule. **In the motet's old frame** the cumulative
share at 12.5 q is 0.90003 and the nearest-rank p90 is exactly **12.5**.

**Reading under which the document is right.** The pre-normalization frame, under the plainest
percentile rule. The auditor's mechanism is wrong on both counts: 12.5 is a real gap length, and
no interpolating rule is needed to reach it.

**Verdict: CONFIRMED (stale).** Today's data give 13; the printed 12.5 was correctly computed on
the earlier frame and sits on a knife-edge (0.01% of the gaps). The auditor's DEFINITION-DEPENDENT
reasoning is refuted.

**Severity: MINOR** (agree). T3 quotes only the median, which is 3 quarters either way.

*Plainly:* the 90th-percentile gap is 12.5 quarters on the old data and 13 on today's, and the
difference is seven gaps out of sixty-seven thousand; the auditor's explanation — an unusual way
of taking percentiles — is not what happened.

---

## Finding 6 — the per-voice-count table stops at seven voices (lines 399–400; T13 531–532)

**Restatement.** The auditor says 3,027 eight-voice slices (0.92% of sounding time, mean 13.96)
are omitted and break the monotone rise.

**Recomputation.** By `Voices`: 1 → 0.00, 2 → 4.05, 3 → 8.37, 4 → 10.79, 5 → 11.84, 6 → 12.85,
7 → 14.61 (1,012 slices, 0.31%, in 51 movements), **8 → 13.96 (3,027 slices, 0.92%, in 45
movements)**. The seven printed values agree; the eight-voice row exists and is larger than the
seven-voice one it follows.

**Reading under which the document is right.** None found: the list is introduced as "per number
of voices sounding" without a cap, and T13 calls it the table to consult for texture planning.

**Verdict: CONFIRMED.**

**Severity: MINOR** (the auditor gave "defect by omission"). A planner at eight voices has no row,
and the omitted value (13.96) is below the seven-voice 14.61, so the rise the list suggests is not
monotone; nothing else in the document depends on it.

*Plainly:* forty-five movements have passages with eight voices sounding; their average tension,
13.96, is missing from the list and is lower than the seven-voice figure above it.

---

## Finding 7 — T10's 67.8% and 68.7% (lines 499, 503)

**Restatement.** The auditor says the two percentages are different measures presented as one
fact and a reader will take one for a misprint.

**Recomputation.** First slice of each of the 1,319 movements: `Voices = 1` in 894 (**67.8%**);
one distinct pitch (one voice OR a unison) in 906 (**68.7%**); one pitch class (octaves allowed)
in 962 (72.9%, the corpus document's figure, which this document does not quote).

**Reading under which the document is right — its own words.** Line 499: "67.8% of movements
begin with a SINGLE VOICE sounding" — that is `Voices = 1`, 894. Line 503: the old text said
"35 of 37 movements begin on ONE VOICE OR A UNISON — 95% against the true 68.7%" — one voice or
a unison is one distinct pitch, 906. A unison is two voices on one pitch, not a single voice, so
the two phrasings name two different measures, and each percentage is attached to the right one.
The correction note compares the old claim with the true value of the SAME quantity the old text
measured, which is the proper comparison.

**Verdict: REFUTED.** Both figures are correctly labelled; the auditor read two differently worded
measures as one.

**Severity:** not a defect. (One could add "(one distinct pitch)" after 68.7% for a hurried reader;
that is an editorial nicety, not an error.)

*Plainly:* 894 movements open with one voice; twelve more open with two voices on the same note;
the document gives 67.8% for the first count and 68.7% for the first plus the second, and says
which is which.

---

## Finding 8 — T15's "3.8% of all sounding time" (line 547)

**Restatement.** The auditor says 3.8% is the share of TRIAD time; of all sounding time it is
2.22%, which is what the four listed components sum to.

**Recomputation.** Complete-triad time above 11.5 = 3.823% of triad time = **2.224% of all
sounding time**. Components as shares of all sounding time: diminished first inversion 1.970,
diminished root 0.111, diminished second 0.103, augmented 0.039 (0.013 + 0.007 + 0.019) — the
printed 1.97 / 0.11 / 0.10 / 0.04, summing to 2.22. As shares of triad time they would be
3.387 / 0.191 / 0.177 / 0.067, which the sentence does not print. Major and minor above 11.5:
0.000%. §4(c)'s table (line 612) carries 2.22 correctly.

**Reading under which the document is right.** None: the one sentence uses two denominators —
3.8 is of triad time, the four components are of all time.

**Verdict: CONFIRMED.**

**Severity: MINOR** (agree). The claim the heuristic rests on — major and minor contribute nothing —
is exactly right.

*Plainly:* the sentence says 3.8% of all the music is triads above the ceiling; the right figure
for all the music is 2.2%, and 3.8% is the figure for the triads alone — the four parts it then
lists add up to 2.2, not 3.8.

---

## Finding 9 — the block count across the two documents and the CSVs (in passing)

**Restatement.** The auditor notes three printed counts for one population: 9,015 (corpus
document §7.1), 7,751 (corpus document §7.2), 7,700 (this document), against 9,026 and 7,710 in
today's CSVs.

**Recomputation.** `triad_runs.csv` IsBlock = True: 9,026, all with DurQuarters ≥ 8;
`tension_slices.csv` contiguous InBlock runs: 9,026, start and end identical in every case. With
full two-semibreve windows: 7,710. **With the motet in its old frame: 9,026 − 15 + 4 = 9,015 and
7,710 − 14 + 4 = 7,700** — both documents' counts are the pre-normalization values of the same
population. The corpus document's 7,751 is reproduced by none of my variants (today 7,710; old
frame 7,700; fully sounding 7,556; strict 7,658; one-semibreve windows 7,758); it lies outside the
document I am verifying.

**Verdict: CONFIRMED (record).** The two analyzers do not drift on the definition, as the document
says; the printed counts are stale, and the cause is now identified for two of the three.

**Severity:** not material (agree). No figure built on the blocks changes.

*Plainly:* both documents counted the blocks before one motet was re-read; the data today hold
eleven more, and the before/inside/after figures are unchanged.

---

## Finding 10 — §4(b) "exactly 11.500 for n = 3, 4, 5 and 6" (line 592)

**Restatement.** The auditor says the emitted `Ceiling` is Infinity for six or more distinct
pitches, so the sentence is wrong for n = 6 and contradicts the document's next sentence.

**Recomputation.** `Ceiling` by `DistinctPitches`: 11.500 for 1 (3,001 slices), 2 (28,123),
3 (98,607), 4 (120,482), 5 (38,132); **Infinity for 6 (8,348), 7 (790), 8 (73)** — a clean split
on distinct pitches, not on voices or pitch classes. Above-11.5 time: 19.515% flat, 18.573%
against the `Ceiling` column; the 0.943-point difference is 0.825 (six pitches) + 0.104 (seven) +
0.014 (eight). So the document's lines 598–600 ("entirely the 6-or-more-tone sonorities the
construction cannot reach") match the data and line 592 ("11.500 for n = … 6") does not.

**Reading under which the document is right.** The LimitFor claim is instrument-side (an oracle
query), which the CSVs cannot run. But line 115 says the analyzer's "LimitFor values are identical
to those used here", so the `Ceiling` column IS the document's LimitFor; and the document's own
next sentence relies on six-tone sonorities being unreachable. The two sentences cannot both be
right; the data side supports the second.

**Verdict: CONFIRMED.**

**Severity: MINOR** (agree). The 19.5% / 18.6% comparison and the conclusion that the
cardinality-aware ceiling adds nothing below six tones are untouched.

*Plainly:* the data say the per-sonority ceiling is "no limit" once six different pitches sound,
and the document says so itself one sentence later; the sentence that says it was 11.5 at six
tones is the odd one out.

---

## Finding 11 — tenth-by-tenth means of §2.5 (line 254) and T8

**Restatement.** The auditor's recomputation (each span cut into ten equal time slices, pooled)
gives 7.98 9.45 9.82 10.23 10.64 10.42 11.09 11.50 12.07 12.00 against the printed 7.98 9.41 9.95
10.16 10.63 10.41 11.09 11.40 12.20 11.96, and no variant tried came closer.

**Recomputation.** The auditor's exact partition reproduces my own exact partition to the
hundredth. But that is not the analyzer's method. Assigning each SLICE WHOLE to the tenth that
holds its MIDPOINT within the span, weighted by its duration (clipped or not — identical), on
today's 7,053 spans gives

> **7.98 9.41 9.95 10.16 10.63 10.41 11.09 11.40 12.20 11.96**

— all ten printed cells exactly. (By slice start: 8.18 9.65 … 12.09; by slice end: 7.95 9.26 …;
per-span averaging, nine span-boundary shifts and five quarter-grid variants all miss.) The §2.6
deciles had already shown that this analyzer buckets slices whole by position; the auditor applied
an exact partition instead.

**Verdict: REFUTED.** The printed row is exactly right on today's data under the analyzer's
evident bucketing; the auditor measured with a different method and reported its difference.

**Severity:** not a defect. The three-span population difference of Finding 3 does not even show
at the printed precision.

*Plainly:* if every sonority is counted in the tenth of the span where its middle falls, the ten
printed numbers come out to the last digit; the auditor split sonorities across tenth boundaries
instead, which is a different (also reasonable) calculation, not an error in the document.

---

## Finding 12 — "28.4 per 100 minims" (line 296, T3 line 423)

**Restatement.** The auditor says the rate is 28.33 (prints 28.3) and that the document doubled the
analyzer's rounded 14.2 per 100 quarters.

**Recomputation.** Today: 68,030 excursions over 480,259.0 quarters = 240,129.5 minims → 14.165
per 100 quarters, **28.331 per 100 minims** (prints 28.3); without the motet 28.337. Median 1 q,
p90 2 q, max 10 q, 92.51% ≤ one minim, all as printed. **In the motet's old frame** (its 466.5
minims become 233.25; its excursion count is unchanged): 14.179 per 100 quarters → 14.2, and
**28.358 per 100 minims → 28.4**; the ≤-one-minim share 92.52%.

**Reading under which the document is right.** The pre-normalization frame yields 28.4 directly.
The auditor's mechanism — doubling a rounded 14.2 — is not needed and not established; 28.4 was
the correctly rounded value of the data it was computed on.

**Verdict: CONFIRMED (stale).** Against today's CSV the figure prints 28.3; the error is vintage,
not arithmetic.

**Severity: MINOR** (agree). "These are the same numbers" (line 300, against the old corpus's
28.3) is true either way.

*Plainly:* 28.4 was right before one motet was re-read; today the same calculation gives 28.3,
one tenth lower, and nothing else in the row moves.

---

## Finding 13 — T8's line "7.8 + 4.4 p" (line 478)

**Restatement.** The auditor says the printed line is the straight line through the first and
last tenth means, not a least-squares fit (which would be 8.54 + 3.95 p), and that the remark
"the real curve rises faster in the first third than the line does" would be false of the fit.

**Recomputation.** Through (0.05, 7.98) and (0.95, 11.96): 7.76 + 4.42 p → prints 7.8 + 4.4 p.
Least squares through the ten printed means at tenth midpoints: 8.54 + 3.95 p (8.74 + 3.95 p at
p = k/10). The curve rises 7.98 → 9.95 over the first three tenths (0.2 of the span): a slope of
9.85 per unit p, against 4.4 for the endpoint line and 3.95 for the fit. Curve minus endpoint line
at tenths 1–3: 0.00, +0.99, +1.09; curve minus fit: −0.76, +0.27, +0.42 — rising in both cases.

**Reading under which the document is right — its own words.** Line 476 says "a linear
approximation for a generator planning a span", not a fit; the endpoint line is a linear
approximation and reproduces the printed coefficients. The remark about the first third is a
statement about slope and is true of either line; the auditor's claim that it "would be false of
the fitted one" is not.

**Verdict: REFUTED.** The document claims an approximation and gives one that reproduces; the
remark attached to it holds under both candidate lines.

**Severity:** not a defect.

*Plainly:* the document offers a rough straight line from the first tenth to the last and says the
real curve climbs faster than that line early on; both statements are true, and the document never
said the line was a best fit.

---

## Finding 14 — "2,214 voicings across three roots" (line 556)

**Restatement.** The auditor could not reach 2,214 by the stated rule (3–6 distinct pitches
within MIDI 48–84 forming a complete major or minor triad) and marked the count NOT RECOMPUTABLE
while confirming the scan's result on the corpus.

**Recomputation.** Enumerated every set of distinct pitches whose pitch-class set equals a given
triad: range 48–84 inclusive gives 297 voicings per triad avoiding C and 561 per triad containing
C (C has four pitches in that range, every other class three), for tone counts 3–6; ranges 48–83
and 49–84 give 297 for all; 49–83 gives 297 / 138; tone counts 3–5, 4–6, 3–7, 3–8 and wider
ranges were tried too. No triple of roots (both qualities) and no choice of any three triads sums
to 2,214 under any of these. Bass fixed at 48 (voicings up to transposition) gives 264 per
C-containing triad, 1,584 for six. Allowing unison doublings gives thousands per triad.
2,214 = 2·3³·41, which no combination of the per-triad counts produces. **Substance confirmed on
the corpus:** every complete major or minor triad slice carries exactly its inversion's value —
major 8.20 / 11.10 / 10.20, minor 8.60 / 10.60 / 11.50 (one value each, 150,330 slices);
diminished 14.20 14.40 14.80 14.90 15.00 15.50; augmented 12.10 in all three positions.

**Reading under which the document is right.** None found among nine range/tone-count readings and
three counting rules; the analyzer's actual enumeration rule (perhaps a spacing or close-position
restriction) is not stated.

**Verdict: CONFIRMED** (the count cannot be derived from the rule as written; the finding it
supports is sound).

**Severity: MINOR** (agree). The number is incidental; the six-value result is what matters and it
holds.

*Plainly:* counting the voicings the sentence describes gives totals like 1,782, 2,046 or 2,310,
never 2,214, so the sentence is not describing exactly what was counted; the conclusion drawn from
the scan — that only the inversion matters — is confirmed by the corpus itself.

---

## Finding 15 — decile 7 complete-triad share, 59 vs 58.48 (line 266)

**Restatement.** The auditor finds 58.48 (prints 58) for the seventh decile under the bucketing
that reproduces all ten decile means.

**Recomputation.** Bucketing each slice by the decile of its `MovementPos` (floor) reproduces the
mean row exactly (6.73 9.96 10.30 9.84 10.02 9.95 9.84 10.38 10.43 10.35) and gives triad shares
39.54 57.34 59.17 58.55 58.50 59.07 **58.48** 59.79 63.41 68.63. Variants: boundary slices to the
lower decile 58.45; without the motet 58.49; motet in the old frame 58.49. The exact time
partition (58.59) and slice-midpoint bucketing (58.63) would print 59 but do not reproduce the mean
row (6.70 … 10.27 and 10.49/10.51 in decile 9). Decile 5 sits at exactly 58.50 and prints 59 under
round-half-up, as the document has it.

**Reading under which the document is right.** Only a bucketing that contradicts the mean row in
the same table.

**Verdict: CONFIRMED.**

**Severity: MINOR** (agree). A rounding-edge cell; the flatness claim is untouched.

*Plainly:* one cell in the row reads 59 where the data give 58.48, which rounds to 58; the point
of the row — that the share is flat through the middle of a movement — is unaffected.

---

## Finding 16 — data vintage of trajectory_cells.csv

**Restatement.** The auditor records that `trajectory_cells.csv` is dated 2026-08-31 and was not
used for any verdict.

**Recomputation.** File dates: `trajectory_cells.csv` 2026-08-31 10:16; every other CSV used
2026-10-24 12:01–12:05. I did not use the file either.

**Verdict: CONFIRMED (record).** Not a finding against the document. I add the complementary
vintage fact established above: four figures in §2 (7,056; 7,700; 28.4; 12.5) and the corpus
document's 9,015 are pre-normalization values, which qualifies §1.3's statement (lines 121–125)
that the figures were re-derived for this rewrite.

**Severity:** none.

---

## Noted in passing (outside the sixteen findings)

- T5 (line 442) calls the suspension "the least tense of the STRUCK dissonances". By the
  `Struck` column, suspension, passive-hold and irregular-hold are the three UNSTRUCK kinds
  (Struck = False for all 30,023 / 56,995 / 36,191 events); among the nine struck kinds the least
  tense is the escape (14.35), not the suspension (16.65). The sentence's contrast (suspension
  least, passive-hold most) is right as a contrast between the regulated and the incidental, but
  "struck" is the wrong word for the suspension. The round-1 table marked the T5 row AGREES.

---

## Summary

| finding # | verdict | severity |
|---|---|---|
| 1 | UNDECIDED (weighting half refuted by §1 line 44; "the ceiling" in §2.3 not pinned — flat vs per-sonority differ by up to 2 points) | MINOR |
| 2 | REFUTED (the column is the per-event statistic the table's preamble and §1 define; medians confirm it) | not a defect |
| 3 | CONFIRMED (stale: 7,056 and 7,700 are exactly the pre-normalization counts; 16,725 and 1,543/1,501 consistent with the same cause) | MINOR |
| 4 | CONFIRMED (nonzero anchor; T11's octave explanation inconsistent with it) | MINOR |
| 5 | CONFIRMED (stale: 12.5 is the nearest-rank p90 in the old frame, 13 today; auditor's percentile-rule mechanism refuted) | MINOR |
| 6 | CONFIRMED (8 voices: 3,027 slices, 45 movements, mean 13.96) | MINOR |
| 7 | REFUTED ("single voice" = 894 = 67.8%; "one voice or a unison" = 906 = 68.7%; both correctly labelled) | not a defect |
| 8 | CONFIRMED (3.8% is of triad time; 2.22% of all sounding time) | MINOR |
| 9 | CONFIRMED (record; 9,015 and 7,700 are the old-frame counts; 7,751 unexplained, outside this document) | not material |
| 10 | CONFIRMED (Ceiling is Infinity at 6, 7, 8 distinct pitches; the document contradicts itself about n = 6) | MINOR |
| 11 | REFUTED (slice-midpoint bucketing reproduces all ten cells exactly on today's data) | not a defect |
| 12 | CONFIRMED (stale: 28.358 → 28.4 in the old frame, 28.331 → 28.3 today; the "doubled 14.2" mechanism refuted) | MINOR |
| 13 | REFUTED (the document says "approximation", the endpoint line reproduces, and the first-third remark is true of both lines) | not a defect |
| 14 | CONFIRMED (2,214 unreachable under nine readings of the rule; the six-value result confirmed) | MINOR |
| 15 | CONFIRMED (58.48 → 58; variants 58.45–58.49) | MINOR |
| 16 | CONFIRMED (record only) | none |

Tally: CONFIRMED 11 (of which stale-vintage 3, 5, 12 and record-only 9, 16) · REFUTED 4
(2, 7, 11, 13) · UNDECIDED 1 (1). No finding is MATERIAL; I agree with every MINOR call that
survives.

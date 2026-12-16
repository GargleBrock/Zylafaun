# Round 2 — adversarial verification of the round-1 `melodic-values` findings (ISS-166, 2026-10-24)

Verifier: `melodic-values` (round 2). Document under audit: `Design, etc/PALESTRINA_CORPUS_HEURISTICS.md`
§16 (lines 2036–2319), with §1.1 (65–108) and §5 (584–623). Round-1 report:
`IndependentAudit/round1/melodic-values.md` (twenty-six findings). The round-1 scripts were not opened.

## Header

**Files used** (all `Tools/PalestrinaCorpus/Results/`): `notes.csv` (670,523 rows, streamed), `cadences.csv`,
`fusa_dossier.csv`, `leap_recovery_by_value.csv`, `successive_leaps_by_value.csv`,
`leap_value_absence_inventory.csv`, `value_run_lengths.csv`, `value_span_divisions.csv`,
`repetition_runs.csv`, `oscillation_runs.csv`. No analyzer source, no analyzer report, no version control.

**Scripts written** (`Tools/PalestrinaCorpus/IndependentAudit/round2/melodic-values/`, all Perl, outputs `out_*.txt` beside them):
- `explore.pl` — layout of notes.csv; the motet's duration vocabulary (the pre-correction frame is derived from it).
- `recompute.pl <frame>` — the main pass over notes.csv + cadences.csv: fusa and semiminim runs by position, the
  span census (both span lengths, every pattern, four station rules), the fusa dossier, the interval-by-value table
  under both conditionings, leap recovery by class and size, successive leaps under two leap definitions, the two
  absence rules, repetition runs, oscillation chains under two chain readings, sounding time by station. Run three
  times: `current`, `nomotet`, `half`.
- `station_calib.pl` — joins my runs and chains to the CSV rows and finds the station rule that reproduces the CSV's
  labels (twelve candidate rules).
- `span_station.pl <frame>` — the span census' station cells under five rules, both frames (finding 9).
- `stations_frame.pl <frame>` — run and chain station shares under the reproduced rule, both frames (findings 22, 25).
- `agg_spans.pl` — folds `value_span_divisions.csv` as the document quotes it.
- `absence_shapes.pl <frame>` — the absence inventory's shapes under two "longer note" definitions, the list of all
  fusa-leap events, the §5 tactus check.
- `dossier_passturn.pl` — pass/turn from the dossier CSV under both denominators (finding 10).

**The three frames.** *Current* = the CSVs of 2026-10-24 as they stand. *No-motet* = Sicut cervus (the one `.mid`
File, 1,123 notes) removed. *Pre-correction* = the motet's `OnTick`, `DurTicks` and cadence ticks halved: that is the
reading §1.1 says held until 2026-10-24 (its 222 notes of 192 ticks become 96-tick "fusae", 9,178 + 222 = 9,400,
the old census; its 8 notes of 96 ticks become the eight old "semifusae"). One part of the old reading cannot be
rebuilt: the old reader left about 31 of the motet's notes (2.8%) a 32nd short, gaps the new reader closes, so an
old-frame count that depends on the motet's contiguity or on its notes being plain values may sit a few units from
mine. Where I write "exact" below the match is to the unit.

**Definitions I used** (my own, from the document's words). Voice = File + Voice + Rank. Within-phrase interval =
consecutive notes of one voice with equal `PhraseIndex` (45,719 phrases, 624,804 intervals, both exact). Contiguous =
the next note attacks at this note's end tick. Value class by duration: ≤ 96 ticks fusa; ≤ 288 semiminim; ≤ 576
minim; ≤ 1,152 semibreve; longer breve+ (so the two 128-tick triplets sit in the semiminim class, as the CSV has them).
Leap = 5 semitones or more, except §16.7 where it is 3 or more (the only definition that gives the document's own
3,788; 5-or-more gives 659). Arrival = a `cadences.csv` row with `Susp` not `None` and `Evaded` False (9,804 over
1,276 files, §13.1's numbers). Station of a tick: opening before the movement's first arrival; after-last-arrival if no
arrival follows; otherwise by quarters to the next arrival strictly after it — under 2 arrival, under 4 suspension,
under 8 approach, else body. This reproduces all 9,178 `Station` labels of `fusa_dossier.csv`. Station of a span or
run: see finding 22 — the rule that reproduces the CSVs is "the regime holding most of its ticks; ties to the tied
regime the run enters first".

**Headline check first.** In the current frame my recomputation equals every §16 CSV to the unit: 4,562 fusa runs
(12 / 4,517 / 33 by length; 1,102 / 2,924 / 536 by position); 66,502 semiminim-ceiling runs with the CSV's whole
length-by-position table; 1,096,202 minim spans and 548,542 semibreve spans with every pattern count; every row of
the leap-recovery CSV; every row of the successive-leap CSV; 46 and 2,333 absence events with every size; 54,444
repetition runs by class and length; 11,904 oscillation chains by length and class; and, after calibrating the tie
rule, every station label in `repetition_runs.csv` and `oscillation_runs.csv`. So wherever the document's text
disagrees with my numbers it disagrees with its own CSVs too. The question for each finding is then whether the
printed figure is the pre-correction frame's, a different reading of the current data, or neither.

---

## Finding 1 — the 2026-10-24 correction reached the headline fusa figures but not the rest of §16

**Restatement.** §1.1 lines 100–107 say the re-run corrected §16's fusa headlines and that only §16.2's
semiminim-class run counts "moved by a few units each and were not re-quoted"; the auditor says most of §16's other
counts are still the pre-correction values.

**Recomputation.** I rebuilt the pre-correction frame and tested every figure the auditor listed (table in the stale
block below). Of the forty-odd figures, all but a handful equal the motet-halved frame **to the unit**: 560 / 3,002;
1,095,288; 548,086; 42 and 73; 50.6%; 271,006; 152,143 and 72,391; the per-position ranges 98.7–99.1 and 1.5 / 2.4 /
3.1; every n and every share of the leap-recovery table (46 / 63.0 / 50.0 / 32.6; 4,416 / 89.8 / 82.1 / 75.8; 38,744;
10,831; 614 / 73.6 / 19.7 / 13.4); 355 and 2,799; 49 with 24 / 21 / 4 and three in Sicut cervus; 2,363 with 1,765 /
588 / 9 / 1 and 607; breve+ 1,138; 65.6%; 7,537 / 2,906 / 1,225. Three more are the old frame within the motet's
irreproducible gap artefacts (270,647 ±30; 1,403 ±2; "23 patterns" against my 21). Two figures the auditor listed as
stale are **not**: the pass/turn pair 69.9 / 30.1 is the current data over a different denominator (finding 10,
REFUTED), and 65.6% is the old value but within 0.1 of the current 65.67. Two figures match neither frame (the
"all other 0.4%", an arithmetic slip — finding 6; the scanner's "54,442" — finding 20). The §16.10 class table was
in fact re-quoted in four of its five rows (fusa 3 was 44 in the old frame; semiminim 12,513 was 12,525; minim
34,846 was 34,809; semibreve 5,943 was 5,928); only breve+ 1,138 (now 1,139) was missed.

**Verdict: CONFIRMED**, and sharpened: the stale figures are not approximately old, they are the pre-correction
frame exactly. The §1.1 sentence (lines 106–107) that implies the rest of §16 is current is wrong: about forty-five
figures across §16.1, 16.2, 16.3, 16.5, 16.6, 16.7, 16.8, 16.9 and 16.10 are the old values.

**Severity: MATERIAL for the §1.1 currency claim, MINOR for each figure** (agree with the auditor). No musical
conclusion in §16 changes; what a reader would wrongly conclude from §1.1 is that §16's numbers can be checked against
today's files.

*Plainly:* when the one MIDI motet was re-read at its true note values, the author fixed the fusa headlines but left
most of §16's other numbers as they were; every one of those numbers is exactly what the old reading gave.

---

## The stale-count block — findings 3, 4, 5, 6, 7, 11, 12, 13, 15, 16, 18, 20, 21, 24 (and the stale parts of 9)

**Restatement.** For each, the document prints a count or share; the auditor says it is the pre-correction value.
**Recomputation.** One row per figure. "Pre-correction" is my motet-halved frame.

| F | line | printed | current data (= CSV) | pre-correction frame | verdict |
|---|---|---|---|---|---|
| 18 | 2058 | absence counts 49 and 2,363 | 46 and 2,333 | 49 and 2,363 exact | stale (a historical statement about the old re-derivation; true of the old data) |
| 11 | 2071 | semiminims 270,647 of 271,006 flank appearances | 270,272 of 270,388 | 270,677 of 271,006 (271,006 exact; 270,647 within the ~31 gap-shortened motet notes) | stale |
| 3 | 2092 | outer-top 1,707 vs 1,715 | len 4 1,707 / len 3 1,707 | len 4 1,707 / len 3 1,716 | stale (§1.1 admits it) |
| 3 | 2092 | internal 4,992 vs 4,983 | len 4 4,990 / len 3 4,967 | len 4 4,993 / len 3 4,983 | stale |
| 3 | 2092–93 | 6 beats 5: 2,015 vs 1,439 | 2,008 vs 1,421 | 2,013 vs 1,439 | stale; ordering holds |
| 4 | 2096 | 560 against 3,002 fusa runs | 536 / 2,924 (outer-top 1,102) | 560 / 3,002 exact | stale; ordering holds |
| 5 | 2105 | minim spans n = 1,095,288 | 1,096,202 | 1,095,288 exact | stale |
| 6 | 2115 | all other 0.4%, 23 patterns | 1,196 = 0.11%, 13 patterns | 1,373 = 0.13%, 21 patterns (+ gap-artefact patterns) | 0.4% matches **neither** frame: it is 100 − (48.0 + 27.7 + 15.7 + 4.2 + 4.0), i.e. the H1A0.5A0.5 row (0.3%) counted twice; the column sums to 100.3. "23 patterns" is plausibly old. |
| 7 | 2117–18 | four attacks 42 times; one in 26,000 | 33; one in 33,218 | 42 exact; one in 26,078 | stale |
| 7 | 2118–19 | A1.5A0.5 73 occurrences | 12 | 73 exact | stale; still rarer than the fusa-pair patterns |
| 7 | 2120–21 | FourNotes once per 26,000 | once per 33,218 | once per 26,078 | stale |
| 5 | 2123 | semibreve spans n = 548,086 | 548,542 | 548,086 exact | stale |
| 9 | 2131 | arrival cell H2 = 50.6% of minim spans | 20,901 / 41,216 = 50.71% | 20,868 / 41,216 = 50.63% exact | stale |
| 9 | 2131 | arrival cell H2A2 38.3% of semibreve spans | 305 / 762 = 40.03% (CSV's own rule) | 307 / 802 = 38.28% exact under that rule | stale; and rule-dependent, see finding 9 |
| 12 | 2172 | first-note semibreve 152,143 at 15.2% | 152,336 at 15.31% | 152,143 exact, at 15.32% | count stale; 15.2% matches neither frame (both print 15.3; 15.2 is the share without the 6ths/7th/TT column) |
| 12 | 2173 | shorter-flank semibreve 72,391 at 22.6% | 72,508 at 22.62% | 72,391 exact at 22.63% | stale; contradicts the table's 72,508 two lines above |
| 13 | 2177 | fusa step 98.7–99.1% by position | 99.11 / 99.57 / 99.46 | 98.68 / 99.11 / 98.94 exact | stale |
| 13 | 2178 | semiminim leap 1.5 / 2.4 / 3.1 | 1.51 / 2.38 / 3.00 | 1.52 / 2.39 / 3.07 exact | stale (only the outer-bottom cell moves at the printed precision) |
| 15 | 2187 | fusa 46 / 63.0 / 50.0 / 32.6 | 43 / 60.47 / 46.51 / 27.91 | 46 / 63.04 / 50.00 / 32.61 exact | stale |
| 15 | 2188 | semiminim 4,416 / 89.8 / 82.1 / 75.8 | 4,365 / 90.15 / 82.52 / 76.29 | 4,416 / 89.83 / 82.13 / 75.79 exact | stale |
| 15 | 2189 | minim n 38,744 | 38,783 (75.92 / 52.84 / 46.16) | 38,744 exact (75.93 / 52.83 / 46.17) | stale n; shares unchanged |
| 15 | 2190 | semibreve n 10,831 | 10,845 (72.74 / 38.27 / 31.39) | 10,831 exact (72.76 / 38.27 / 31.40) | stale n; shares unchanged |
| 15 | 2191 | breve+ 614 / 73.6 / 19.7 / 13.4 | 615 / 73.66 / 19.84 / 13.50 | 614 / 73.62 / 19.71 / 13.36 exact | stale |
| 15 | 2194–97, 2253 | 75.8%, 19.7%, "46 events", "(n=46)" | 76.29, 19.84, 43 | as printed | follow the table |
| 16 | 2208 | semiminim 355, 1.46 per 1,000 | 350, 1.44 | 355, 1.46 exact | stale |
| 16 | 2209 | minim 2,799, 9.81 | 2,804, 9.81 | 2,799, 9.81 exact | stale |
| 16 | 2210 | semibreve 601, 19.42 | 601, 19.39 | 601, 19.42 exact | the rate's denominator moved |
| 18 | 2225 | 49 in 624,804 (0.008%) | 46 (0.0074%) | 49 exact (0.0078%) | stale |
| 18 | 2225–26 | 24 fourths, 21 fifths, 4 octaves | 23 / 20 / 3 | 24 / 21 / 4 exact | stale |
| 18 | 2227 | 43 of the 49 rise into a minim or longer | 43 of 46 | 43 of 49 exact | denominator stale |
| 19 | 2230 | three of the 49 are in Sicut cervus | 0 of 46 | 3 of 49 exact | stale — see finding 19 |
| 18 | 2231 | 2,363 (0.38%) | 2,333 (0.37%) | 2,363 (0.38%) exact | stale |
| 18 | 2231–32 | 1,765 fifths, 588 octaves, 9 m6, 1 seventh | 1,740 / 583 / 9 / 1 | 1,765 / 588 / 9 / 1 exact | stale |
| 18 | 2232–33 | 1,403 falling, 607 rising | 1,402 / 603 (same under "longer class" and "longer duration") | 1,405 / 607 (607 exact; 1,403 within the gap artefacts) | stale |
| 20 | 2277 | scanner's run count 54,442 | 54,444 | 54,444 (no-motet 54,333) | matches **neither** frame; contradicts line 2282 |
| 21 | 2291 | breve+ runs 1,138 | 1,139 | 1,138 exact | stale — the one row of the table not re-quoted; with 1,138 the rows sum to 54,443 |
| 22 | 2294 | body 65.6% of runs | 35,756 / 54,444 = 65.67% | 65.63% exact | old value, but within 0.1 of current |
| 24 | 2309 | semiminim 7,537 / minim 2,906 / fusa 1,225 | 7,556 / 2,907 / 1,205 | 7,537 / 2,906 / 1,225 exact | stale |

**Verdicts.** Findings 3, 4, 5, 7, 11, 12, 13, 15, 16, 18, 21, 24: **CONFIRMED** — each printed figure is the
pre-correction frame's value (exact or within the motet's irreproducible gap artefacts) and the current CSVs give the
auditor's numbers. Finding 6: **CONFIRMED**, with a corrected reason — the 0.4% is not a stale value but an
arithmetic slip (the H1A0.5A0.5 row double-counted), which is why the column sums to 100.3. Finding 20: **CONFIRMED**
— 54,442 equals no frame; the data gives 54,444 under both readings.

**Severity: MINOR for every row** (agree with the auditor). Every ordering and every conclusion the text draws from
these cells survives on the current data; the leap-recovery, successive-leap and absence conclusions move by at most
a few tenths of a point. A reader checking any cell against the files finds it wrong, which is finding 1's point.

*Plainly:* these numbers were right on 2026-08-18 and were never re-typed after the motet was re-read; the new
numbers differ by a few units and change nothing musical.

---

## Finding 2 — "Length 4 matches or beats length 3 in every position" (lines 2091–92)

**Restatement.** The document says semiminim runs of length 4 are at least as common as length 3 in every voice
position; the auditor says this is false in the outer-bottom voice.

**Recomputation.** Semiminim-ceiling runs (notes ≤ 192 ticks, contiguous), current data: outer-top len 3 = 1,707,
len 4 = 1,707 (equal); internal 4,967 vs 4,990 (4 ahead); **outer-bottom 1,320 vs 1,230 (3 ahead by 7%)**; pooled
7,994 vs 7,927 (3 ahead). Pre-correction frame: outer-top 1,716 vs 1,707 (3 ahead), internal 4,983 vs 4,993,
outer-bottom 1,327 vs 1,234 (3 ahead). So the sentence was false in two positions in the old frame — including the
outer-top cell the text itself quotes as "1,707 vs 1,715", which read in the text's own order (length 4 first) shows
length 4 behind — and is false in one position now. The even-length pattern is real at 6 vs 5 (2,008 vs 1,421) and
8 vs 7 (701 vs 418), and that is where "crotchet motion fills whole minims" draws its support.

**Verdict: CONFIRMED.** No reading of the data makes length 4 match or beat length 3 in every position, in either
frame.

**Severity: MATERIAL** (agree). The bullet's headline claim is that these runs "come in even lengths"; at lengths 3
and 4 — where three-quarters of the runs longer than two live — they do not: pooled, length 3 leads, and in the bass
by 7%. The downstream design conclusion is weakened, not reversed (6 vs 5 and 8 vs 7 stand).

*Plainly:* runs of four quick notes are not commoner than runs of three in every voice; in the bass they are rarer,
and over the whole corpus the two are a dead heat.

---

## Finding 8 — "Three attacks inside a minim ≈ 0.4%" / "ThreeNotes once per 250" (lines 2117, 2121)

**Restatement.** The document says a minim span holds three attacks in about 0.4% of spans and the engine's
ThreeNotes shape realizes a division the corpus writes once per 250 minims; the auditor says this is true only if a
held note counts as one of the three parts, and that three literal attacks is 0.09%.

**Recomputation.** Minim spans, current: `A1A0.5A0.5` (three attacks as the token legend defines `A`) 983 =
0.09%, one per 1,115; `H1A0.5A0.5` (a held half, then two attacks) 3,534 = 0.32%; the two together 4,517 = 0.41%,
one per 243. A third reading — every span divided into three or more sung parts, held or attacked — adds only
the four-fusa span: 4,550 = 0.42%, one per 241. Pre-correction frame: 990 /
3,544 / 4,534 = 0.41%, one per 242. So 0.4% and "once per 250" hold under any reading that counts the held note as a
part, and fail under the legend's own word "attack".

**Verdict: UNDECIDED.** The figures are right for "three sung parts" and wrong for "three attacks" as the table's
own legend defines an attack; the document does not say which it means, and the two readings differ by a factor of
four.

**Severity: MINOR** (agree). Both readings put the three-part minim at well under half a percent; the conclusion
"vanishing at the minim" stands either way. The fix is one word ("three sung parts") or one number (0.09%).

*Plainly:* a minim split three ways is rare under either count; the document's word "attacks" picks the stricter
count but its number is the looser one.

---

## Finding 9 — the arrival cell's H2 and H2A2 shares (line 2131)

**Restatement.** The document says the arrival cell has H2 = 50.6% of its minim spans and H2A2 = 38.3% of its
semibreve spans; the auditor says 50.7% and 40.0% in the CSV's labelling, 54.6% on 183 spans by a majority rule, and
that the cell is too small and rule-dependent to quote to a decimal.

**Recomputation.** I first found the station rule the span CSV uses: "the regime holding most of the span's ticks,
ties to the regime at the span's start" reproduces all six station totals of `value_span_divisions.csv` at both span
lengths (arrival 41,216 minim spans; 762 semibreve spans). Under that rule: minim H2 = 20,901 / 41,216 = 50.71%
now, 20,868 / 41,216 = **50.63%** in the pre-correction frame — the document's 50.6. Semibreve H2A2 = 305 / 762 =
40.03% now, 307 / 802 = **38.28%** in the pre-correction frame — the document's 38.3. So both printed figures are
the old values under the analyzer's own rule, not mis-definitions. The rule-dependence the auditor describes is real
and larger than he found: a grid-aligned semibreve span can never lie wholly inside the 2-quarter arrival regime, so
the "arrival" cell of semibreve spans is whatever the tie rule makes it — 5 spans (ties to the farther regime),
762 (ties to the start regime, the CSV's choice), or 41,216 (ties to the nearer regime), with H2A2 at 0%, 40.0%
or 19.2%.

**Verdict: CONFIRMED** — stale as printed, and the semibreve arrival cell is a convention, not a measurement.

**Severity: MINOR** (agree). The sentence's point (the arrival cell is held-note country) holds under every rule for
the minim spans, which is the robust half of the claim.

*Plainly:* both percentages are the old reading's; and the second one depends on a coin-toss rule for spans that
straddle the cadence, so it should not be printed to a decimal.

---

## Finding 10 — pass 69.9% / turn 30.1% (lines 2142–43)

**Restatement.** The document says that of fusae stepwise through, 69.9% pass and 30.1% turn; the auditor says the
current data gives 70.7% / 29.3% and the printed pair is stale.

**Recomputation.** Current data (notes.csv and the dossier CSV agree): 9,178 fusae, every one with both neighbours
in its phrase; 9,075 stepwise through (98.88%); of those 6,416 pass and 2,659 turn = 70.70% / 29.30%. Pre-correction
frame: 9,235 through, 6,549 pass, 2,686 turn = 70.91% / 29.09%. No-motet: 70.71 / 29.29. **The printed 69.9 / 30.1
matches no frame as a share of stepwise-through fusae — but 6,416 / 9,178 = 69.91% and (9,178 − 6,416) / 9,178 =
30.09%.** The printed pair is the *current* data with all fusae as the denominator: 69.9% of all fusae pass, and
30.1% is "everything else" — the 2,659 that turn (29.0%) plus the 103 that leap in or out (1.1%).

**Verdict: REFUTED as to staleness and as to the 69.9%.** The sentence's own grammar ("Of fusas with both neighbors
in the phrase, 98.9% are stepwise through …; 69.9% pass, 30.1% turn") takes all 9,178 both-flanked fusae as the
denominator, and on that denominator 69.9% is exactly right today. What remains is a MINOR mislabel: the 30.1% is
"not a pass", not "turn (neighbor shape)" — turns are 29.0% of all fusae (29.3% of stepwise-through).

**Severity: MINOR** (the auditor also said MINOR). The error is 1.1 points in the label of a complement.

*Plainly:* the auditor divided by the fusae that step in and out; the author divided by all fusae. The author's 69.9%
is right on today's data; his "30.1% turn" quietly includes the 1% of fusae that leap.

---

## Finding 14 — "a 20-fold spread" (line 2170)

**Restatement.** The document says §3.1's pooled 10.3% leap share averages over a 20-fold spread; the auditor says no
pair of printed figures gives 20.

**Recomputation.** Leap shares (4th and larger, shorter-flank conditioning): fusa 0.33%, semiminim 2.27%, minim
12.41%, semibreve 22.62%, breve+ 25.14%. Ratios: fusa→breve+ 76; fusa→semibreve 68; fusa→minim 38; semiminim→breve+
11; semiminim→semibreve 10. Pre-correction frame 0.35 → 25.13 = 72. Nothing yields 20 in either frame.

**Verdict: CONFIRMED.** The wording is wrong, not loose: 20 is neither the full spread (about 76-fold) nor the
spread without the thin fusa row (about 11-fold); it understates the argument the sentence is making.

**Severity: MINOR** (agree). A reader concludes "a very wide spread the pooled figure hides" either way.

*Plainly:* the spread from the fastest to the slowest note class is roughly 76-fold, not 20-fold; the point stands,
the number does not.

---

## Finding 17 — "−3,−4 / −4,−3 / +4,+3 / −5,−7 lead everywhere" (lines 2215–16)

**Restatement.** The document says these four outlines lead the successive-leap inventory in every value class; the
auditor says they do not all lead in the semiminim and breve+ classes.

**Recomputation.** Leaders (leap ≥ 3 semitones, class = shortest of the triple), current: minim −3,−4 680, −4,−3
542, +4,+3 399, −5,−7 175 (the four named, in that order); semibreve −3,−4 131, −5,−7 119, +4,+3 79, −4,−3 54 (the
four named); **semiminim −3,−4 144, −4,−3 100, −7,−3 22, −5,−7 16, then +4,+3 13** (fifth); **breve+ −3,−4 14,
+4,+3 9, then −4,−5 / −5,−5 / −5,−7 at 2 each and −4,−3 absent**; fusa none. Pre-correction frame: the same
rankings (semiminim +4,+3 = 15, still fifth behind −7,−3 = 22).

**Verdict: CONFIRMED.** "Lead everywhere" is false as a universal in two of the four non-empty classes; −3,−4 does
lead in every class and the descending-triad vocabulary is the same throughout.

**Severity: MINOR** (agree). The design conclusion ("value scales the rate, not the vocabulary") survives: the
semiminim's third leader is another descending triad outline.

*Plainly:* the same handful of triad shapes dominate at every speed, but not the same four in the same order; one
of the four named is fifth at the semiminim and missing at the breve.

---

## Finding 19 — "Three of the 49 are in Sicut cervus" (line 2230) — MATERIAL

**Restatement.** The document says three of the fusa-flanked leaps are in the motet; the auditor says none are.

**Recomputation.** Current: 46 events, all in `.krn` files (list in `out_absence_current.txt`); the inventory CSV
has no motet row under the fusa rule. Pre-correction frame: 49 events, **exactly three in the motet** —
Countertenor B3(0.5q) → E4(1.5q), a fourth; Tenor D4(1q) → D3(0.5q), an octave; Bass 1 G3(1q) → C3(0.5q), a fifth —
which is precisely the old 24 / 21 / 4 against today's 23 / 20 / 3. Read at true values those notes are a
semiminim → dotted minim, and two minim → semiminim falls; the latter two now appear as the motet's two rows under
the semiminim rule.

**Verdict: CONFIRMED.** The sentence is the pre-correction frame's; the current data has no fusa leap in the motet.

**Severity: MATERIAL** (agree). It is a direct factual claim about a named movement, and §1.1 says precisely this
error (the motet's eighths read as fusae) was corrected in §16; a reader would believe the motet writes fusa leaps.

*Plainly:* the three leaps were the motet's quarter- and eighth-notes read at half their true value; at true value
the motet has no fast-note leap at all.

---

## Finding 20 — 54,442 (line 2277) against 54,444 (line 2282)

Covered in the stale block: both frames give 54,444; the no-motet frame 54,333; 54,442 matches nothing I can build.
**CONFIRMED, MINOR** (agree) — an internal contradiction of two units in a verification paragraph.

## Finding 21 — breve+ 1,138 (line 2291)

Covered in the stale block: 1,138 is the pre-correction value (the motet's repeated breves were semibreve-class in
the old frame); the current CSV and my recomputation give 1,139, and the other four class rows are current.
**CONFIRMED, MINOR** (agree).

---

## Finding 22 — the run-station shares (lines 2294–95), definition-dependent

**Restatement.** The document says runs sit body 65.6%, suspension 1.8%, arrival 0.7% (against 59.6 / 3.5 / 3.6% of
time), with station = "the §13 regime holding the majority of its span (overlap-split)"; the auditor says the CSV is
quoted correctly but his own majority rule gives 66.5 / 1.6 / 0.3 and the tie convention should be stated.

**Recomputation.** I joined my 54,444 runs and 11,904 chains to the CSV rows (File + Voice + ScoreIndex + StartTick;
every row matched, every length and class agreed) and tried twelve station rules. **One reproduces every label:
the regime holding the most ticks of the run, ties broken in favour of the tied regime the run enters first.**
"Majority with ties to the regime at the run's start" misses 68 of 54,444 (two-note runs split 2 quarters arrival /
1 suspension / 2 body, where the CSV takes the arrival); ties to the farther regime (the auditor's rule) misses 547;
ties to the nearer regime 1,961; the start tick alone 4,153; the midpoint 1,487; majority of note onsets 3,806. Shares
under the alternatives: body 64.6–67.8%, suspension 0.4–1.8%, arrival 0.0–2.8%. Under the CSV's rule the current
shares are 65.67 / 1.83 / 0.68 and the pre-correction frame's 65.63 / 1.85 / 0.69 (so the document's 65.6 is the
old value; its 1.8 / 0.7 fit either frame). Under every rule the suspension and arrival cells stay below their time shares (3.54 / 3.55%), so the
sentence's conclusion holds whatever the convention.

**Verdict: UNDECIDED** (the brief's sense): the document's figures are right under the analyzer's rule, which is a
legitimate reading of "majority of its span", and the auditor's figures are right under another legitimate reading;
the document does not state the tie-break, and most runs are two notes straddling a boundary, so the small cells move
by up to two points with it. The auditor's finding that the convention must be stated stands; his implied suggestion
that the printed cells are off does not.

**Severity: MINOR** (agree). No rule changes the conclusion.

*Plainly:* a two-note run often sits half in one cadence zone and half in the next; the CSV settles such ties in
favour of the zone the run starts in, the auditor settled them the other way; the document should say which.

---

## Finding 23 — "dies by a factor of ~8 per added note" (line 2308)

**Restatement.** The auditor says the oscillation length distribution does not fall by ~8 per step.

**Recomputation.** 10,461 → 1,348 → 88 → 6 → 1: ratios 7.76, 15.3, 14.7, 6.0; geometric mean per step 10.1. Same
in the pre-correction frame (the length distribution is identical).

**Verdict: CONFIRMED** as loose wording. Only the first step is ~8; the two middle steps are ~15; "by an order of
magnitude per added note" would be the accurate phrase.

**Severity: MINOR** (agree). The sentence's point — a steep geometric collapse that leaves nothing past 8 — is right.

*Plainly:* each extra note makes the figure roughly ten times rarer, not eight; the decay is if anything steeper than
the text says.

---

## Finding 25 — "Station: overwhelmingly body" (line 2310)

**Restatement.** The auditor says body holds 64.1% of oscillation chains, a majority but not an overwhelming one.

**Recomputation.** Under the CSV's rule (which I reproduce label for label): body 7,631 = 64.10%, opening 16.64,
approach 9.84, after-last-arrival 7.62, suspension 1.24, arrival 0.55. Under the alternative rules body is 62.2–67.8%.
Pre-correction frame 64.01%. Body holds 59.6% of the movement timeline, so chains sit in the body almost exactly in
proportion to its time; the real concentration is the *absence* from the cadential cells (1.8% of chains against 7.1%
of time).

**Verdict: CONFIRMED.** Sixty-four percent, barely above the body's time share, is not "overwhelmingly".

**Severity: MINOR** (agree). The sentence that follows draws nothing from the word.

*Plainly:* about two chains in three are in the open body, which is also where two-thirds of the music is; the
figure is not concentrated there, it is merely absent from the cadences.

---

## Finding 26 — definition notes (a)–(e)

**Restatement.** Five notes for the reader, not claimed as errors.

**Recomputation.** (a) Two notes of 128 ticks (0.667 quarter) exist; with them in the semiminim class the fusa row's
n is 13,740 — the CSV's and the document's — so the CSV follows "anything above a fusa"; the first sentence's
"prolongations" reading would move them. Confirmed. (b) The station time shares 59.61 / 6.80 / 3.54 / 3.55 reproduce
on one movement timeline from first onset to end; summing each voice's sounding time gives 60.28 / 7.10 / 3.70 / 3.91.
Confirmed. (c) The CSV's census starts at the span that holds the voice's first onset: for minim spans every voice
enters on the minim grid (the two variants coincide at 1,096,202); for semibreve spans the CSV's 548,542 includes 634
spans in which the voice enters at the second minim (631 `R2A2`, 3 `R2A1A1`), and spans before a voice's entry are
not counted. Confirmed; the text's "every grid-aligned span of every voice" does not say so. (d) Minims (384 ticks)
starting off a tactus beat: 61 of 268,209 by my beat rule (beats 1, 3, 5, 7 on the tactus); notes of three quarters or
more off it: 19. The auditor's 54 and 26 reflect a different 3/2-bar convention; either way "always" has a few dozen
exceptions in a quarter of a million, which is "always" at the document's precision. (e) The opening station (before
the first arrival) holds 17.2% of the movement timeline (14.6% of per-voice sounding time, the auditor's "14%"); §16's
body shares exclude it, which §13.1's wording does not make plain. Confirmed.

**Verdict: CONFIRMED as notes** (no defect claimed by either round). **Severity: none** — presentational.

---

## Summary

| finding # | verdict | severity |
|---|---|---|
| 1 | CONFIRMED (sharpened: the stale figures are the pre-correction frame to the unit; §16.10's table was re-quoted but for one row; findings 10 and 65.6% are not stale) | MATERIAL for the §1.1 currency claim; MINOR per figure (agree) |
| 2 | CONFIRMED (false in the outer-bottom now and in the outer-top then; pooled, length 3 leads) | MATERIAL (agree) |
| 3 | CONFIRMED (pre-correction values ±1) | MINOR (agree) |
| 4 | CONFIRMED (pre-correction values exact) | MINOR (agree) |
| 5 | CONFIRMED (exact) | MINOR (agree) |
| 6 | CONFIRMED — corrected reason: 0.4% is an arithmetic double-count, not a stale value | MINOR (agree) |
| 7 | CONFIRMED (exact) | MINOR (agree) |
| 8 | UNDECIDED (right for "three sung parts", wrong for "attacks" as the legend defines it) | MINOR (agree) |
| 9 | CONFIRMED (both figures are pre-correction values under the CSV's own rule; the semibreve cell is rule-dependent 5 / 762 / 41,216 spans) | MINOR (agree) |
| 10 | **REFUTED** as to staleness and the 69.9% (current data over all fusae); residual MINOR mislabel of the 30.1% | MINOR (agree on severity) |
| 11 | CONFIRMED (271,006 exact; 270,647 within the motet's gap artefacts) | MINOR (agree) |
| 12 | CONFIRMED (counts exact; 15.2% matches neither frame) | MINOR (agree) |
| 13 | CONFIRMED (exact) | MINOR (agree) |
| 14 | CONFIRMED (wrong, not merely loose: ~76-fold or ~11-fold) | MINOR (agree) |
| 15 | CONFIRMED (every cell exact) | MINOR (agree) |
| 16 | CONFIRMED (exact; leap ≥ 3 semitones is the definition in use) | MINOR (agree) |
| 17 | CONFIRMED (wrong as a universal; −3,−4 does lead everywhere) | MINOR (agree) |
| 18 | CONFIRMED (every count exact or ±2) | MINOR (agree) |
| 19 | CONFIRMED (the pre-correction frame has exactly the three motet events; current none) | MATERIAL (agree) |
| 20 | CONFIRMED (54,442 matches no frame) | MINOR (agree) |
| 21 | CONFIRMED (1,138 is the old value; the other four rows are current) | MINOR (agree) |
| 22 | UNDECIDED (the CSV's rule — majority, ties to the regime entered first — reproduces every label and the printed cells; the auditor's rule is also legitimate; the tie-break is unstated) | MINOR (agree) |
| 23 | CONFIRMED (loose: 7.8 / 15.3 / 14.7 / 6.0, mean ~10) | MINOR (agree) |
| 24 | CONFIRMED (exact) | MINOR (agree) |
| 25 | CONFIRMED (64%, in proportion to the body's time) | MINOR (agree) |
| 26 | CONFIRMED as notes (with my own counts for (d) and (e)) | none |

Tally: 22 CONFIRMED (one with a corrected reason, finding 6), 2 UNDECIDED (8, 22), 1 REFUTED (10), 1 notes (26).
Two findings MATERIAL (2, 19) plus the §1.1 currency claim in finding 1; the rest MINOR.

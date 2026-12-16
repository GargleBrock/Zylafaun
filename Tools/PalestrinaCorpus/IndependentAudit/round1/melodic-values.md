# Independent audit, round 1 — auditor `melodic-values` (2026-10-24)

## Header

**Sections audited.** `Design, etc/PALESTRINA_CORPUS_HEURISTICS.md` §16 Melodic values, lines 2036–2319
(§16.1 value classes and checksums, §16.2 run lengths, §16.3 span divisions, §16.4 fusa dossier, §16.5 interval
by value, §16.6 leap recovery by value, §16.7 successive leaps, §16.8 absence inventory, §16.9 limitations,
§16.10 Battery R repetition runs and oscillation); the fusa correction of §1.1 (lines 100–107); the fusa
sentences and the whole duration table of §5 (lines 584–623); §10 item 18 (line 1068). Definitions were taken
from §1, §3.0–3.2, §4.0.1, §13.1 and `Design, etc/PALESTRINA_MELODIC_VALUE_MEASUREMENT_SPEC.md`.

**Files used (all under `Tools/PalestrinaCorpus/Results/`).** `notes.csv` (670,523 rows, streamed),
`cadences.csv` (71,251 rows), `fusa_dossier.csv`, `interval_by_value.csv`, `leap_recovery_by_value.csv`,
`successive_leaps_by_value.csv`, `leap_value_absence_inventory.csv`, `value_run_lengths.csv`,
`value_span_divisions.csv`, `repetition_runs.csv`, `oscillation_runs.csv`. Nothing under the analyzer folders,
no `.cs`/`.ps1`/`.pl`, and no `.md`/`.pdf` in Results was opened.

**Scripts written** (`Tools/PalestrinaCorpus/IndependentAudit/round1/melodic-values/`):
- `explore.pl` — layout of notes.csv (grouping by voice, tick order, duration vocabulary, bar lengths per file).
- `agg_csvs.pl` — folds the pre-aggregated CSVs into the tables the document prints (the "quoted correctly" check).
- `calib_station.pl` — finds the station definition that reproduces the dossier's Station / QuartersToArrival.
- `dossier_agg.pl` — aggregates `fusa_dossier.csv` and `leap_value_absence_inventory.csv` as the text quotes them.
- `recompute.pl` — the main independent pass over notes.csv + cadences.csv (output `recompute_out.txt`).
- `recompute2.pl` — second pass: successive leaps with a third-or-larger leap, majority-overlap stations,
  movement-timeline time shares (output `recompute2_out.txt`).

**Definitions I used (stated because the document does not pin all of them down).**
Voice = File + Voice + Rank. Phrase = the `PhraseIndex` column; a within-phrase interval joins consecutive notes of
one voice with equal PhraseIndex (gives 45,719 phrases and 624,804 intervals, both exact). Contiguous = the next
note attacks at this note's end tick. Value class by duration in ticks: fusa below 192, semiminim 192–383,
minim 384–767, semibreve 768–1,535, breve+ 1,536 and up (the analyzer puts the two 0.667-quarter triplet notes in
the semiminim class; where that matters I say so). Leap = 5 semitones or more (a fourth), except §16.7 where the
document's own outline list shows a leap is a third or more. Arrival = a `cadences.csv` row with `Susp` not None and
`Evaded` False (9,804 distinct ticks over 1,276 files, matching §13.1). Station of a tick: after-last-arrival if no
arrival lies strictly after it; opening if it precedes the movement's first arrival; otherwise by quarters to the next
arrival strictly after it — under 2 arrival, under 4 suspension, under 8 approach, else body. This reproduces all
9,178 dossier rows. Station of a span or a run = the regime holding the majority of its ticks, ties to the farther
regime. Metric class from `Beat`: quarter 0 or 4 of the bar strong, 2 or 6 weak, else off; in 3/2 bars quarter 4 is
weak (the only variant that reproduces §5's 42.5/57.5). "Sounding time" by station = one movement timeline from the
first onset to the movement's end (the only basis that reproduces 59.6/6.8/3.5/3.6). Span census = every
grid-aligned minim (384-tick) and semibreve (768-tick) span from each voice's first grid-aligned minim to the end of
its last note (the only range that reproduces the CSV's 1,096,202 / 548,542).

**Data vintage note.** Every §16 CSV is dated 2026-10-24. Wherever my recomputation agrees with the CSV to the unit
but the text differs, the text is carrying a pre-correction (motet-as-transcribed) figure.

## Table

| # | doc line | claim as printed | recomputed | verdict | note |
|---|---|---|---|---|---|
| 1 | 2056 | re-derivation agreed: 624,804 intervals | 624,804 | AGREES | 670,523 notes − 45,719 phrases |
| 2 | 2057 | 9,178 fusas | 9,178 notes of exactly 96 ticks | AGREES | |
| 3 | 2057 | leap recovery 76.4% on 54,651 | 76.39% opposite on 54,651 leaps with a following note | AGREES | |
| 4 | 2058 | successive leaps 3,788 | 3,788 with leap = a third or larger (659 with leap = a fourth or larger) | AGREES | definition noted (Finding 16) |
| 5 | 2058 | absence counts 49 and 2,363 | 46 and 2,333 | DIFFERS (MINOR) | stale; CSV also 46 / 2,333 |
| 6 | 2071 | semiminims 270,647 of the class's 271,006 flank appearances | 270,272 of 270,384 (270,388 if the two 0.667q triplets are semiminims) | DIFFERS (MINOR) | 271,006 exceeds 2 × 135,332 notes; cannot be current |
| 7 | 2074 | within-phrase intervals 624,804 (§3.1) | 624,804 | AGREES | |
| 8 | 2075 | 76.4% opposite / 51.9% by step / 45.3% opposite step, n = 54,651 | 76.39 / 51.94 / 45.26 on 54,651 | AGREES | |
| 9 | 2076 | successive same-direction leaps 3,788 (§3.1) | 3,788 (third or larger) | AGREES | |
| 10 | 2076 | fusas 1.37% of notes | 9,178 / 670,523 = 1.369% | AGREES | |
| 11 | 2076 | 99.6% off the tactus | 9,145 / 9,178 = 99.64% | AGREES | |
| 12 | 2083 | 4,562 fusa runs | 4,562 | AGREES | runs = contiguous chains of notes ≤ 96 ticks |
| 13 | 2083 | 98.4% of fusas stand in a pair | 9,034 / 9,178 = 98.43% | AGREES | |
| 14 | 2084 | 0.1% alone | 12 / 9,178 = 0.13% | AGREES | |
| 15 | 2084 | 1.4% in a run of 3+ | 132 / 9,178 = 1.44% | AGREES | |
| 16 | 2084 | runs of 3 or more: 33 | 33 | AGREES | |
| 17 | 2084–85 | every one exactly four fusas | all 33 are length 4 | AGREES | |
| 18 | 2085 | every one listed in report §18a | — | NOT RECOMPUTABLE | the report is off-limits to the audit |
| 19 | 2085–86 | 14 of the 33 in `Benedictus_60.krn` | 14 | AGREES | next: Credo_97_a 5, Credo_12_b 2 |
| 20 | 2086–87 | outside it about once per 70 movements | 19 runs in 1,318 movements = 1 per 69.4 | AGREES | |
| 21 | 2087 | no run longer than four | longest fusa run 4; none in Sicut cervus | AGREES | |
| 22 | 2088–89 | until 2026-10-24: 54 runs, 21 in Sicut cervus, longest 7, six fusas three times | — | NOT RECOMPUTABLE | historical figures; the current data has 0 / 0 / 4 / 0, consistent with the correction |
| 23 | 2091–92 | length 4 matches or beats length 3 in every position | outer-top 1,707 vs 1,707; internal 4,990 vs 4,967; **outer-bottom 1,230 vs 1,320** | DIFFERS (MATERIAL) | false in one of three positions (Finding 2) |
| 24 | 2092 | outer-top 1,707 vs 1,715 | 1,707 (len 3) vs 1,707 (len 4) | DIFFERS (MINOR) | stale |
| 25 | 2092 | internal 4,992 vs 4,983 | 4,967 (len 3) vs 4,990 (len 4) | DIFFERS (MINOR) | stale; as printed, length 4 is below length 3 if read 3-then-4 |
| 26 | 2092–93 | length 6 beats 5 (2,015 vs 1,439 pooled) | 2,008 vs 1,421 | DIFFERS (MINOR) | stale; ordering holds |
| 27 | 2093 | 8 beats 7 | 701 vs 418 | AGREES | |
| 28 | 2093–94 | half the runs are a single semiminim | 33,465 / 66,502 = 50.3% | AGREES | semiminim ceiling = notes ≤ 192 ticks (reproduces the CSV's 66,502) |
| 29 | 2094 | longest: 14 | 14 | AGREES | |
| 30 | 2096 | outer-bottom runs fusas least: 560 against internal 3,002 | 536 against 2,924 (outer-top 1,102) | DIFFERS (MINOR) | stale; ordering holds |
| 31 | 2105 | minim spans n = 1,095,288 | 1,096,202 | DIFFERS (MINOR) | stale (the motet's spans doubled with its ticks); CSV 1,096,202 |
| 32 | 2109 | A2 48.0% | 525,848 = 47.97% | AGREES | |
| 33 | 2110 | H2 27.7% | 304,272 = 27.76% | AGREES | prints 27.8; within 0.1 |
| 34 | 2111 | R2 15.7% | 172,472 = 15.73% | AGREES | |
| 35 | 2112 | A1A1 4.2% | 45,449 = 4.15% | AGREES | prints 4.1; within 0.1 |
| 36 | 2113 | H1A1 4.0% | 43,431 = 3.96% | AGREES | |
| 37 | 2114 | H1A0.5A0.5 0.3% | 3,534 = 0.32% | AGREES | |
| 38 | 2115 | all other 0.4% — 23 patterns | 1,196 = 0.11% over 13 patterns | DIFFERS (MINOR) | stale; the printed column sums to 100.3 |
| 39 | 2117 | three attacks inside a minim ≈ 0.4% | strictly three attacks (A1A0.5A0.5) 983 = 0.09%; held note counted as a part (H1A0.5A0.5 + A1A0.5A0.5) 4,517 = 0.41% | DEFINITION-DEPENDENT | "attacks" contradicts the H legend (Finding 8) |
| 40 | 2117–18 | FOUR attacks occur 42 times in 1,095,288 — one in 26,000 | 33 in 1,096,202 — one in 33,218 | DIFFERS (MINOR) | stale (the motet's sixteenth groups); CSV 33 |
| 41 | 2118–19 | A1.5A0.5 rarer than the fusa-pair patterns (73 occurrences) | 12 | DIFFERS (MINOR) | stale; still rarer |
| 42 | 2120–21 | FourNotes: once per 26,000 minims | once per 33,218 | DIFFERS (MINOR) | follows row 40 |
| 43 | 2121 | ThreeNotes: once per 250 | once per 1,115 (strict attacks) / once per 243 (held note counted) | DEFINITION-DEPENDENT | follows row 39 |
| 44 | 2123 | semibreve spans n = 548,086 | 548,542 | DIFFERS (MINOR) | stale; CSV 548,542 |
| 45 | 2123 | A4 30.4% | 167,022 = 30.45% | AGREES | |
| 46 | 2123 | A2A2 20.2% | 110,612 = 20.16% | AGREES | |
| 47 | 2124 | H2A2 8.9% | 48,711 = 8.88% | AGREES | |
| 48 | 2124 | A3A1 4.7% | 25,810 = 4.71% | AGREES | |
| 49 | 2124–25 | three-attack patterns ~6.4% together | 34,653 = 6.32% | AGREES | within 0.1 of a "~" figure |
| 50 | 2125 | A1A1A1A1 1.7% | 9,435 = 1.72% | AGREES | |
| 51 | 2129–30 | suspension cell A1A1 0.5% of its minim spans | 0.47% (CSV labels; my majority-overlap station gives the same 41,135 spans) | AGREES | |
| 52 | 2130 | against 4.4% in the body | 4.42% | AGREES | |
| 53 | 2130 | A4 rises to 43.0% of suspension semibreve spans | 42.98% | AGREES | |
| 54 | 2131 | arrival cell H2 = 50.6% of its minim spans | 20,901 / 41,216 = 50.71% (CSV and recompute) | DIFFERS (MINOR) | stale by 0.1 |
| 55 | 2131 | arrival cell H2A2 38.3% of its semibreve spans | CSV labels: 305 / 762 = 40.03%; my majority-overlap station: 54.64% on 183 spans | DEFINITION-DEPENDENT | 38.3 matches neither; a 183–762-span cell (Finding 9) |
| 56 | 2136 | all 9,178 fusas (1.37% of notes) | 9,178; 1.37% | AGREES | |
| 57 | 2139 | 99.6% off the tactus | 99.64% | AGREES | |
| 58 | 2140 | 0.3% strong, 0.1% weak | 27 = 0.29%; 6 = 0.07% | AGREES | |
| 59 | 2141 | entered by step 99.9% | 9,172 / 9,178 = 99.93% | AGREES | every fusa has a within-phrase predecessor |
| 60 | 2141 | left by step 98.9% | 9,081 / 9,178 = 98.94% | AGREES | |
| 61 | 2142 | 98.9% stepwise through (both neighbours in phrase) | 9,075 / 9,178 = 98.88% | AGREES | |
| 62 | 2142–43 | 69.9% pass, 30.1% turn | 6,416 = 70.70% pass; 2,659 = 29.30% turn | DIFFERS (MINOR) | stale; dossier CSV gives the same 70.7 / 29.3 |
| 63 | 2143–44 | only 28.9% of fusa-class non-repeat intervals move up | 3,973 / 13,741 = 28.91% | AGREES | |
| 64 | 2146 | suspension regime 11.5% of fusa onsets | 1,052 / 9,178 = 11.46% | AGREES | |
| 65 | 2146 | against 3.5% of sounding time | 3.54% on the movement timeline (3.70% on per-voice summed time) | AGREES | definition noted (Finding 26b) |
| 66 | 2146 | (3.3×) | 11.5 / 3.5 = 3.3 | AGREES | |
| 67 | 2146–47 | approach 10.4% against 6.8% | 10.41% against 6.80% | AGREES | |
| 68 | 2147 | arrival 1.6% against 3.6% (0.4×) | 1.57% against 3.55%; 0.44 | AGREES | |
| 69 | 2148–49 | 57.1% in the body against 59.6% of time | 57.14% against 59.61% | AGREES | |
| 70 | 2150 | median distance to the next arrival 17 quarters | 17 (8,686 fusas with an arrival after them) | AGREES | |
| 71 | 2151 | no semifusa (0.25q) exists | 0 notes shorter than 96 ticks | AGREES | |
| 72 | 2151–52 | until 2026-10-24 eight were reported, all in Sicut cervus | — | NOT RECOMPUTABLE | historical; the motet now holds 8 fusae (0.5q), consistent |
| 73 | 2162 | fusa n 13,740 | 13,740 (two 0.667q notes as semiminims) / 13,744 (as fusae) | AGREES | class boundary noted (Finding 26a) |
| 74 | 2162 | fusa 0.0 / 99.3 / 0.4 / 0.2 / 0.1 / 0.0 / 0.0 | 0.02 / 99.25 / 0.39 / 0.17 / 0.15 / 0.02 / 0.00 | AGREES | |
| 75 | 2163 | semiminim n 197,026 | 197,026 / 197,022 | AGREES | same boundary |
| 76 | 2163 | semiminim 7.9 / 85.3 / 4.6 / 1.1 / 0.9 / 0.3 / 0.0 | 7.85 / 85.30 / 4.58 / 1.09 / 0.87 / 0.29 / 0.01 | AGREES | |
| 77 | 2164 | minim n 335,583 | 335,583 | AGREES | |
| 78 | 2164 | minim 14.0 / 58.6 / 15.0 / 6.5 / 4.5 / 1.2 / 0.2 | 13.99 / 58.61 / 14.99 / 6.51 / 4.50 / 1.19 / 0.21 | AGREES | |
| 79 | 2165 | semibreve n 72,508 | 72,508 | AGREES | |
| 80 | 2165 | semibreve 10.6 / 55.5 / 11.3 / 11.6 / 9.8 / 1.0 / 0.2 | 10.55 / 55.54 / 11.29 / 11.63 / 9.79 / 0.99 / 0.21 | AGREES | |
| 81 | 2166 | breve+ n 5,947 | 5,947 | AGREES | |
| 82 | 2166 | breve+ 24.3 / 41.4 / 9.2 / 13.0 / 11.7 / 0.4 / 0.1 | 24.28 / 41.40 / 9.18 / 13.00 / 11.72 / 0.35 / 0.07 | AGREES | |
| 83 | 2168–69 | leap share 0.3 → 2.3 → 12.4 → 22.6 → 25.1 | 0.33 / 2.27 / 12.41 / 22.62 / 25.14 | AGREES | |
| 84 | 2169 | §3.1's pooled 10.3% leap share | 64,066 / 624,804 = 10.25% | AGREES | |
| 85 | 2170 | a 20-fold spread | 0.33% → 25.14% is 76-fold; semiminim → breve+ is 11-fold | DIFFERS (MINOR) | prose ratio matches no pair of the printed figures |
| 86 | 2172 | first-note conditioning: semibreve 152,143 at 15.2% leap | 152,336 at 15.31% | DIFFERS (MINOR) | stale; CSV 152,336 |
| 87 | 2173 | shorter-flank semibreve 72,391 at 22.6% | 72,508 at 22.62% | DIFFERS (MINOR) | count stale; contradicts the table's 72,508 (row 79) |
| 88 | 2177 | fusa step 98.7–99.1% everywhere | outer-top 99.46 / internal 99.11 / outer-bottom 99.57 | DIFFERS (MINOR) | stale range; now 99.1–99.6 |
| 89 | 2178 | semiminim leap share 1.5 / 2.4 / 3.1 | 1.51 / 2.38 / 3.00 | DIFFERS (MINOR) | outer-bottom prints 3.0 |
| 90 | 2187 | fusa n 46 | 43 | DIFFERS (MINOR) | stale; CSV 43 |
| 91 | 2187 | fusa opposite 63.0% | 60.47% | DIFFERS (MINOR) | 26 of 43 |
| 92 | 2187 | fusa by step 50.0% | 46.51% | DIFFERS (MINOR) | 20 of 43 |
| 93 | 2187 | fusa opposite step 32.6% | 27.91% | DIFFERS (MINOR) | 12 of 43 |
| 94 | 2188 | semiminim n 4,416 | 4,365 | DIFFERS (MINOR) | stale |
| 95 | 2188 | semiminim opposite 89.8% | 90.15% | DIFFERS (MINOR) | |
| 96 | 2188 | semiminim by step 82.1% | 82.52% | DIFFERS (MINOR) | |
| 97 | 2188 | semiminim opposite step 75.8% | 76.29% | DIFFERS (MINOR) | |
| 98 | 2189 | minim n 38,744 | 38,783 | DIFFERS (MINOR) | stale |
| 99 | 2189 | minim 75.9 / 52.8 / 46.2 | 75.92 / 52.84 / 46.16 | AGREES | |
| 100 | 2190 | semibreve n 10,831 | 10,845 | DIFFERS (MINOR) | stale |
| 101 | 2190 | semibreve 72.8 / 38.3 / 31.4 | 72.74 / 38.27 / 31.39 | AGREES | |
| 102 | 2191 | breve+ n 614 | 615 | DIFFERS (MINOR) | stale |
| 103 | 2191 | breve+ opposite 73.6% | 73.66% | AGREES | |
| 104 | 2191 | breve+ by step 19.7% | 19.84% | DIFFERS (MINOR) | prints 19.8 |
| 105 | 2191 | breve+ opposite step 13.4% | 13.50% | DIFFERS (MINOR) | prints 13.5; at the tolerance edge |
| 106 | 2193 | the 76.4% pooled figure | 76.39% | AGREES | |
| 107 | 2194 | semiminim-class leap recovered by opposite step 75.8% | 76.29% | DIFFERS (MINOR) | follows row 97 |
| 108 | 2195 | breve-class leap recovers by step only 19.7% | 19.84% | DIFFERS (MINOR) | follows row 104 |
| 109 | 2196 | opposite-direction share flat (73–76%) from minim upward | 75.9 / 72.7 / 73.7 | AGREES | 72.74 rounds to 73 |
| 110 | 2197 | the fusa row is 46 events | 43 | DIFFERS (MINOR) | |
| 111 | 2207 | fusa 0 / 0.00 per 1,000 | 0 of 17,786 fusa-class triples | AGREES | holds under either leap definition |
| 112 | 2208 | semiminim 355 | 350 | DIFFERS (MINOR) | stale; CSV 350 |
| 113 | 2208 | semiminim 1.46 per 1,000 | 350 / 242,739 = 1.44 | AGREES | within tolerance; moves to 1.44 |
| 114 | 2209 | minim 2,799 | 2,804 | DIFFERS (MINOR) | stale; CSV 2,804 |
| 115 | 2209 | minim 9.81 per 1,000 | 2,804 / 285,700 = 9.81 | AGREES | |
| 116 | 2210 | semibreve 601 / 19.42 | 601 / 30,991 = 19.39 | AGREES | |
| 117 | 2211 | breve+ 33 / 16.18 | 33 / 2,039 = 16.18 | AGREES | |
| 118 | 2207–11 | column sum (implied) 3,788 | 3,788 | AGREES | |
| 119 | 2213 | a 13× gradient | 19.39 / 1.44 = 13.5 | AGREES | |
| 120 | 2214 | semiminim rate one seventh of the minim rate | 1.44 / 9.81 = 1 / 6.8 | AGREES | |
| 121 | 2215–16 | −3,−4 / −4,−3 / +4,+3 / −5,−7 lead everywhere | semiminim: −3,−4 144, −4,−3 100, −7,−3 22, −5,−7 16 (+4,+3 is fifth at 13); semibreve: −3,−4, −5,−7, +4,+3, −4,−3; breve+: −3,−4 14, +4,+3 9, then three outlines at 2 | DIFFERS (MINOR) | −3,−4 does lead everywhere; the set of four does not |
| 122 | 2225 | 4th+ against a fusa: 49 in 624,804 | 46 | DIFFERS (MINOR) | stale; CSV 46 |
| 123 | 2225 | (0.008%) | 46 / 624,804 = 0.0074% | AGREES | within tolerance |
| 124 | 2225–26 | 24 fourths, 21 fifths, 4 octaves | 23 / 20 / 3 | DIFFERS (MINOR) | stale |
| 125 | 2226 | no sixth of either kind, no seventh | none | AGREES | |
| 126 | 2227 | 43 of the 49 rise into a note of a minim or longer | 43 of 46 | DIFFERS (MINOR) | the 43 holds; denominator stale |
| 127 | 2228–29 | D4(0.5q) → G4(2q+) and its transpositions dominate | D4→G4 15 of 46; G3→D4 5; D3→A3 3; C4→G4 2 | AGREES | qualitative |
| 128 | 2230 | three of the 49 are in Sicut cervus | 0 of 46 | DIFFERS (MATERIAL) | the motet's three were its transcribed eighths (Finding 19) |
| 129 | 2231 | 5th+ against a semiminim-class note: 2,363 (0.38%) | 2,333 (0.373%) | DIFFERS (MINOR) | count stale; the share is within tolerance |
| 130 | 2231–32 | 1,765 fifths, 588 octaves, 9 minor sixths, 1 seventh | 1,740 / 583 / 9 / 1 | DIFFERS (MINOR) | stale |
| 131 | 2232–33 | 1,403 of the 2,363 are a longer note falling onto the semiminim | 1,402 of 2,333 | DIFFERS (MINOR) | falling = downward with the first note's class longer |
| 132 | 2233 | 607 are the rising fast-into-long entry | 603 | DIFFERS (MINOR) | |
| 133 | 2234 | the remainder mixed | 328 | AGREES | |
| 134 | 2239–40 | 5ths/8ves at 0.38% | 0.37% | AGREES | within tolerance |
| 135 | 2253 | fusa leap-recovery row (n=46) | 43 | DIFFERS (MINOR) | follows row 90 |
| 136 | 2277 | re-derivation: run count 54,442 | 54,444 | DIFFERS (MINOR) | contradicts line 2282 (Finding 20) |
| 137 | 2278 | oscillation count 11,904 | 11,904 | AGREES | |
| 138 | 2282 | 54,444 runs | 54,444 | AGREES | |
| 139 | 2282 | 125,968 notes inside a run, 18.8% | 125,968 = 18.79% | AGREES | |
| 140 | 2287 | fusa 3 / 100.0 / 0.0 / 0.0 / 0.0 / longest 2 | 3 / 100 / 0 / 0 / 0 / 2 | AGREES | |
| 141 | 2288 | semiminim 12,513 / 72.4 / 19.5 / 5.7 / 2.4 / 10 | 12,513 / 72.36 / 19.55 / 5.67 / 2.42 / 10 | AGREES | |
| 142 | 2289 | minim 34,846 / 74.8 / 19.9 / 3.9 / 1.4 / 11 | 34,846 / 74.83 / 19.89 / 3.88 / 1.41 / 11 | AGREES | |
| 143 | 2290 | semibreve 5,943 / 89.4 / 8.9 / 1.4 / 0.2 / 9 | 5,943 / 89.42 / 8.93 / 1.43 / 0.22 / 9 | AGREES | |
| 144 | 2291 | breve+ 1,138 | 1,139 | DIFFERS (MINOR) | the rows then sum to 54,444 as stated; CSV 1,139 |
| 145 | 2291 | breve+ 91.7 / 7.3 / 0.7 / 0.3 / longest 8 | 91.75 / 7.29 / 0.70 / 0.26 / 8 | AGREES | |
| 146 | 2293 | runs live in minims (64% of all runs) | 34,846 / 54,444 = 64.00% | AGREES | |
| 147 | 2294 | body 65.6% of runs | CSV station labels 65.67%; majority-overlap recompute 66.45% | DEFINITION-DEPENDENT | file quoted within tolerance; recompute depends on the straddling rule (Finding 22) |
| 148 | 2294–95 | against 59.6% of sounding time | 59.61% (movement timeline) | AGREES | |
| 149 | 2295 | suspension and arrival cells 1.8% / 0.7% of runs | CSV labels 1.83 / 0.68; recompute 1.62 / 0.28 | DEFINITION-DEPENDENT | same |
| 150 | 2296 | against 3.5% / 3.6% of time | 3.54 / 3.55 | AGREES | |
| 151 | 2300 | minim-class runs of length 3 or more 25.2% | 8,772 / 34,846 = 25.17% | AGREES | |
| 152 | 2303 | single minim repeat 14.0% of minim-class intervals | 13.99% | AGREES | |
| 153 | 2306 | 11,904 chains | 11,904 when a chain's last note may begin the next (11,711 if not) | AGREES | definition noted |
| 154 | 2307 | 1,775 per 100,000 notes | 1,775.3 | AGREES | |
| 155 | 2307 | 4 = 10,461, 5 = 1,348, 6 = 88, 7 = 6, 8 = 1 | identical | AGREES | |
| 156 | 2308 | dies by a factor of ~8 per added note | 7.8, then 15.3, 14.7, 6.0 | DIFFERS (MINOR) | only the first step is ~8 |
| 157 | 2308–09 | nothing exceeds 8 | longest 8 | AGREES | |
| 158 | 2309 | semiminim 7,537 / minim 2,906 / fusa 1,225 | 7,556 / 2,907 / 1,205 | DIFFERS (MINOR) | stale; CSV identical to recompute |
| 159 | 2309 | semibreve 208 / breve+ 28 | 208 / 28 | AGREES | |
| 160 | 2310 | station: overwhelmingly body | CSV labels: body 64.1%, opening 16.6, approach 9.8, after-last 7.6, suspension 1.2, arrival 0.6 | DIFFERS (MINOR) | wording; 64% is a majority, not overwhelming |
| 161 | 591 | 2q 40.0% of notes, 29.0% of time | 40.00 / 29.04 | AGREES | |
| 162 | 592 | 4q 25.1% / 36.5% | 25.15 / 36.51 | AGREES | |
| 163 | 593 | 1q 20.2% / 7.3% | 20.17 / 7.32 | AGREES | |
| 164 | 594 | 3q 7.0% / 7.6% | 7.00 / 7.62 | AGREES | |
| 165 | 595 | 8q 3.5% / 10.1% | 3.49 / 10.14 | AGREES | |
| 166 | 596 | 6q 1.9% / 4.1% | 1.88 / 4.10 | AGREES | |
| 167 | 597 | 0.5q 1.4% / 0.3% | 1.37 / 0.25 | AGREES | 0.25 rounds either way; within 0.1 |
| 168 | 598 | 16q / 12q 0.8% / 4.4% | 0.82 / 4.33 | AGREES | within 0.1 |
| 169 | 601 | eighth-note 1.4% of notes and 0.3% of time | 1.37 / 0.25 | AGREES | |
| 170 | 604 | eighths sit off the tactus (99.6%) | 99.64% | AGREES | |
| 171 | 604–05 | semiminims mostly off it (65.7%) | 65.68% | AGREES | |
| 172 | 605 | minims are always on a tactus position | 99.98%; 54 of 268,209 minims start off the tactus | AGREES | within tolerance; counter-examples noted (Finding 26d) |
| 173 | 605 | split 42.5% strong / 57.5% weak | 42.46 / 57.51 with 3/2 bars read beat 1 strong, beats 3 and 5 weak (44.8 / 55.2 if beat 5 is strong) | AGREES | 3/2 rule noted |
| 174 | 606 | 3 quarters or more on a tactus position, 76.2% strong | 99.99% on a tactus position (26 exceptions); 76.21% strong | AGREES | |
| 175 | 1068 | §10 item 18: fusae off the tactus (99.6%) | 99.64%; equals §5 and §16 | AGREES | |
| 176 | 103 | fusa census 9,178, not 9,400 | 9,178 | AGREES | |
| 177 | 103–04 | fusae off the tactus 99.6%, not 99.0% | 99.64% | AGREES | |
| 178 | 104 | fusa runs of three or more number 33, not 54 | 33 | AGREES | |
| 179 | 104 | every one exactly four long | all 33 | AGREES | |
| 180 | 104–05 | none in Sicut cervus | 0 of 33 (the motet holds 8 fusae, all in pairs) | AGREES | |
| 181 | 105 | no run of six fusae | longest 4 | AGREES | |
| 182 | 105 | no semifusa anywhere | 0 | AGREES | |
| 183 | 106–07 | the semiminim-class run counts in §16.2 moved by a few units and were not re-quoted (implying nothing else did) | stale pre-correction figures remain in §16.2 (fusa runs by position), §16.3, §16.4, §16.5, §16.6, §16.7, §16.8, §16.9 and §16.10 | DIFFERS (MATERIAL) | Finding 1 |

## Findings

1. **The 2026-10-24 correction reached the headline fusa figures but not the rest of §16** (document lines 106–107
   state that only §16.2's semiminim run counts moved). Everywhere my recomputation from notes.csv matches the
   re-run CSVs to the unit, the text still prints the earlier values: fusa runs by position (line 2096), the span
   counts and three small-cell counts (2105, 2115, 2117–2121, 2123, 2131), pass/turn (2142–43), the flank
   appearances (2071), the first-note semibreve row and the per-position ranges (2172–2178), the whole fusa and
   semiminim rows and every n of the leap-recovery table (2187–2197, 2253), the semiminim/minim split of the
   successive-leap table (2208–09), every count of the absence inventory (2058, 2225–2233), and the oscillation
   class split (2309). None of these changes the musical conclusions, but a reader checking any of them against
   the files will find them wrong, and the §1.1 sentence that implies the rest is current is itself incorrect.
2. **Line 2091–92: "Length 4 matches or beats length 3 in every position" is false.** In the outer-bottom voice,
   semiminim runs of length 3 number 1,320 and runs of length 4 only 1,230. The two positions the sentence quotes
   are also stale: outer-top is 1,707 against 1,707 and internal 4,967 (length 3) against 4,990 (length 4). The
   "even lengths" pattern does hold at 6 vs 5 (2,008 vs 1,421) and 8 vs 7 (701 vs 418).
3. **Lines 2092–93:** the semiminim run figures 1,707 vs 1,715, 4,992 vs 4,983 and 2,015 vs 1,439 are the
   pre-correction values; current are 1,707 / 1,707, 4,967 / 4,990 and 2,008 / 1,421 (§1.1 acknowledges this).
4. **Line 2096:** fusa runs by position are 536 outer-bottom against 2,924 internal (and 1,102 outer-top), not 560
   against 3,002. The ordering the sentence draws stands.
5. **Lines 2105, 2118, 2123:** the span census has 1,096,202 minim spans and 548,542 semibreve spans, not
   1,095,288 and 548,086. The motet's ticks were doubled on read, so its spans doubled.
6. **Line 2115:** "all other" is 0.1% over 13 patterns, not 0.4% over 23 patterns. As printed, the minim-span
   column sums to 100.3%; with the current figure it sums to 100.0%.
7. **Lines 2117–2121:** the four-attack minim span occurs 33 times (one span in 33,000), not 42 (one in 26,000);
   the dotted division A1.5A0.5 occurs 12 times, not 73. Both conclusions (rarer than the fusa-pair patterns;
   vanishing at the minim) still hold.
8. **Lines 2117 and 2121 (definition-dependent):** "Three attacks inside a minim ≈ 0.4%" and "ThreeNotes once per
   250" are true only if the held note of H1A0.5A0.5 is counted as one of the three sung parts (3,534 + 983 = 4,517
   spans, 0.41%, one per 243). Counting attacks as the token legend defines them, three attacks is the single
   pattern A1A0.5A0.5: 983 spans, 0.09%, one per 1,115. The sentence should say "three sung parts" or print 0.09%.
9. **Line 2131:** the arrival cell's H2 share is 50.7%, not 50.6%; its H2A2 share of semibreve spans is 40.0% in the
   CSV's own labelling (305 of 762 spans), not 38.3%, and my majority-overlap station gives 54.6% on 183 spans. The
   cell is a few hundred spans whose station depends on how a span straddling the arrival is assigned; it should
   not be quoted to a decimal, or the assignment rule should be stated.
10. **Lines 2142–43:** of stepwise-through fusas, 70.7% pass and 29.3% turn, not 69.9% and 30.1%.
11. **Line 2071:** the semiminim class has 270,384 flank appearances, 270,272 of them plain semiminims (270,388 if
    the two 0.667-quarter triplets are counted as semiminims), not 271,006 and 270,647. The printed figure is
    larger than twice the number of semiminim-class notes in the corpus (135,332), so it cannot describe the
    current data. The point of the sentence (plain values dominate) stands.
12. **Lines 2172–73:** first-note conditioning gives the semibreve class 152,336 intervals at 15.3% leap, not
    152,143 at 15.2%; the shorter-flank count is 72,508 (as the table two lines above already says), not 72,391.
13. **Lines 2177–78:** fusa step share by position now runs 99.1–99.6%, not 98.7–99.1%; the semiminim leap share in
    the outer-bottom voice is 3.0%, not 3.1%. The conclusion (no voice-position term needed) stands.
14. **Line 2170:** "a 20-fold spread" matches none of the printed figures: fusa to breve+ (0.3% → 25.1%) is about
    80-fold, semiminim to breve+ about 11-fold.
15. **Lines 2187–2197 and 2253 (the leap-recovery table):** the fusa row is 43 events at 60.5% opposite / 46.5% by
    step / 27.9% opposite step, not 46 at 63.0 / 50.0 / 32.6; the semiminim row is 4,365 at 90.2 / 82.5 / 76.3, not
    4,416 at 89.8 / 82.1 / 75.8; the n's are 38,783, 10,845 and 615, not 38,744, 10,831 and 614; breve+ by step is
    19.8 and opposite step 13.5, not 19.7 and 13.4. The prose "75.8%", "19.7%", "46 events" and §16.9's "(n=46)"
    follow. Every conclusion drawn from the table survives.
16. **Lines 2208–09:** the successive-leap counts are semiminim 350 and minim 2,804 (rate 1.44 per 1,000 for the
    semiminim class), not 355 and 2,799. Note for the reader: this measure counts a leap as a third or larger (that
    is what makes the −3,−4 and −4,−3 outlines count and the total 3,788); with the fourth-or-larger definition
    used by §16.6 and §16.8 the total would be 659. §16.7 does not say which it uses.
17. **Lines 2215–16:** the four outlines do not all "lead everywhere": in the semiminim class the third leader is
    −7,−3 (+4,+3 is fifth), and in breve+ only −3,−4 and +4,+3 stand clear of the rest. −3,−4 does lead in every
    class.
18. **Lines 2058 and 2225–2233 (the absence inventory):** the fusa rule has 46 events (23 fourths, 20 fifths,
    3 octaves), not 49 (24 / 21 / 4); the semiminim rule has 2,333 (1,740 fifths, 583 octaves, 9 minor sixths,
    1 seventh), not 2,363 (1,765 / 588 / 9 / 1); the shapes are 1,402 falling and 603 rising, not 1,403 and 607; and
    "43 of the 49" is 43 of 46. The measured zeros (no sixth or seventh against a fusa) hold.
19. **Line 2230: "Three of the 49 are in Sicut cervus" — none are.** Those three were the motet's transcribed
    eighths read as fusae, the very error §1.1 says was corrected in §16; this sentence was missed. A reader would
    believe the motet contains three fusa leaps when it contains none.
20. **Line 2277 against line 2282:** the verification paragraph says the independent scanner reproduced a run count of
    54,442; the measurement paragraph says 54,444 runs. The data gives 54,444.
21. **Line 2291:** breve+ repetition runs number 1,139, not 1,138 (with 1,138 the class rows sum to 54,443, not the
    stated 54,444).
22. **Lines 2294–95 (definition-dependent):** the run-station shares (body 65.6%, suspension 1.8%, arrival 0.7%)
    quote the CSV correctly (65.7 / 1.8 / 0.7), but a recomputation by "the regime holding the majority of the run's
    span" with ties going to the farther regime gives 66.5 / 1.6 / 0.3. Most runs are two notes and many straddle a
    regime boundary, so the tie and boundary conventions move these cells; the document should state them.
23. **Line 2308:** the oscillation lengths do not fall "by a factor of ~8 per added note": the ratios are 7.8, 15.3,
    14.7 and 6.0.
24. **Line 2309:** the oscillation classes are semiminim 7,556 / minim 2,907 / fusa 1,205, not 7,537 / 2,906 / 1,225.
25. **Line 2310: "Station: overwhelmingly body"** — body holds 64.1% of chains (opening 16.6%, approach 9.8%,
    after-last-arrival 7.6%, suspension 1.2%, arrival 0.6%). A majority, not an overwhelming one.
26. **Definition notes for the reader (not errors in the numbers):** (a) §16.1's two sentences disagree on where a
    triplet semiminim (0.667 quarter) falls — "prolongations that do not reach the next plain value" puts it in the
    fusa class, "anything above a fusa" in the semiminim class; the CSV follows the second; two notes are affected.
    (b) The "sounding time" shares by station in §16.4 and §16.10 reproduce only on a single movement timeline from
    first onset to end (59.6 / 6.8 / 3.5 / 3.6); summing each voice's own sounding time gives 60.3 / 7.1 / 3.7 / 3.9.
    (c) The span census counts spans from each voice's first grid-aligned minim to the end of its last note; spans
    before a voice's entry or after its exit are not counted, which the text's "every grid-aligned span of every
    voice" does not say. (d) §5 line 605's "minims are always on a tactus position" has 54 exceptions in 268,209
    (0.02%), and "anything of 3 quarters or more" has 26; both within tolerance, but "always" is not literally true.
    (e) The §16 station labels include an "opening" station — everything before a movement's first arrival, 14% of
    time — which §13.1 does not name (it folds that stretch into the first span); §16's "§13's regimes" phrasing hides
    that the body shares exclude it.

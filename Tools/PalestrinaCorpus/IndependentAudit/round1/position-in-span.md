# Independent audit, round 1 — auditor `position-in-span` (2026-10-24)

## Header

**Sections audited.** `Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` §13 "Position within the inter-cadence span", lines 1281–1600 (§13.1 the coordinate, §13.1.1 the restruck-versus-tied reading, tables 1–7, §13.9), and §10 items 38–40 (lines 1138–1148). Definitions taken from §1, §4.0.1, §5 and `PALESTRINA_POSITIONAL_MEASUREMENT_SPEC.md` only.

**Files used** (all in `Tools\PalestrinaCorpus\Results\`): `positional_spans.csv`, `positional_duration_mix.csv`, `positional_suspension_preparations.csv`, `positional_entries.csv`, `positional_arrivals.csv`, `positional_texture.csv`, `positional_crotchet_episodes.csv`, `tie_ambiguity_pairs.csv`, `cadences.csv`, `notes.csv`. Vintage note: `positional_duration_mix.csv`, `positional_spans.csv` and `positional_texture.csv` carry a 14:28 timestamp today; the other seven 12:01. The three later files agree with the 12:01 files wherever they overlap (every span end is a resolved suspension arrival in `cadences.csv`; the entries file's deciles follow the same span lookup).

**Scripts** (all in `Tools\PalestrinaCorpus\IndependentAudit\round1\position-in-span\`):
- `scan_notes.pl` — first pass over notes.csv: per-movement summary (`file_summary.csv`: notes, voices, first onset, end tick, ticks per bar), duration histogram, voice key.
- `scan_notes2.pl` — voice key is (File, Rank): 6,309 voices; voice names repeat inside a movement.
- `tally.pl` — value distribution of named columns in any CSV.
- `cadalt.pl` — §13.1's boundary alternatives from cadences.csv; span boundaries checked against resolved suspension cadences.
- `spans.pl` — span count, per-movement rate, median/p10/p90/max, decile floor (three floors), declamatory flag, time after the last arrival.
- `tiecmp.pl`, `tiecmp2.pl` — §13.1.1: same-pitch contiguous pairs from notes.csv, compared with tie_ambiguity_pairs.csv; metre, cadence-arrival, cantizans, merged-value and baseline discriminators.
- `durmix.pl` — tables 1, 2, 4, 7 and the by-position line recomputed from notes.csv + positional_spans.csv under three boundary conventions (`CONVENTION=A|B|C`, see below), two bucket rules and two syncope definitions; writes `my_duration_mix_{A,B,C}.csv`; console output in `durmix_{A,B,C}.txt`.
- `mixcmp.pl` — cell-by-cell comparison of my mix files with positional_duration_mix.csv.
- `syncvar.pl` — twelve candidate definitions of "minim syncope" against the file's rates.
- `susp.pl` — table 3 from positional_suspension_preparations.csv; every preparation's entry class re-derived from notes.csv.
- `arrivals.pl`, `arrivals2.pl`, `arrivals3.pl` — table 5 from notes.csv + cadences.csv, per-row comparison with positional_arrivals.csv, entry-window and general-pause definitions; table 6 time-weighted voices per decile.
- `entcmp.pl`, `bndry.pl`, `bndry2.pl`, `bsearch.pl` — diagnosis of how the analyzer assigns an event at a span-boundary tick.
- `filefacts.pl` — exact figures straight from the analyzer's CSVs (table 7 rates, table 4 deciles, by-position line).

**Three conventions I had to resolve** (the document pins none of them; the file pins all three):
- *Boundary tick.* A note that begins exactly at an arrival tick is the end of one span and the start of the next. Convention A: it belongs to the next span (position 0). Convention B: it belongs to the span that ends there (position 1, distance 0) — the document's own reading at L1393–1394 ("0–2 quarters … the arrival note, held"). Convention C, what the analyzer does: a binary search over closed intervals [start, end] returns whichever of the two spans it visits first; the outcome is arbitrary per arrival (`bsearch.pl` reproduces it on all 1,225 boundary-tick entries). Only C reproduces the file. Deciles 1–8 and the 2–4 / 4–8 buckets are identical under all three; deciles 0 and 9 and the 0–2 / 8+ buckets are not.
- *Buckets.* "0–2, 2–4, 4–8, 8+" are distance d to the next arrival in quarters with d < 2, 2 ≤ d < 4, 4 ≤ d < 8, d ≥ 8 (the lower edge inclusive). The inclusive-upper-edge reading moves the 16,209 resolution minims at exactly d = 2 into 0–2 and does not reproduce the file.
- *Minim syncope.* The file's rates reproduce exactly for "a note of a semibreve or longer beginning on a weak minim"; the printed definition (§5, §13.3: "onset on the weak minim, lasting across the strong one that follows") also admits the dotted minim and gives higher rates (table 2 rows).

Under C, the lower-edge bucket rule and the analyzer's syncope rule, all 224 cells of `positional_duration_mix.csv` (both readings, four groups, with and without the declamatory movements) reproduce with zero difference in note count, all four shares, mean duration and syncope rate. The tie-merged reading is my own merge of same-pitch exactly-contiguous notes within a voice. Table 5's voice counts agree with the file on all 26,439 rows; table 3's entry classes agree on all 26,519 rows; table 4's rest lengths agree on all 45,297 rows; table 6 agrees to three decimals.

## Table of numbers checked

`# | doc line | claim as printed | recomputed | verdict | note`

### §13.1 The coordinate

1 | 1295 | every detected cadence: 93.8 boundaries per movement | 48.7 distinct arrival ticks per movement over 1,319 (48.8 over the 1,316 having any); 54.0 if every cadence row is counted | DIFFERS (MINOR) | pre-ruling figure, not reproducible from today's cadences.csv
2 | 1295 | (median span 1 measure) | 1 | AGREES |
3 | 1296 | suspension incl. evaded: 31.8 | 17.4 (17.7 over 1,299); rows 20.1 | DIFFERS (MINOR) | as 1
4 | 1296 | (2 measures) | 2 | AGREES |
5 | 1296 | suspension, not evaded: 13.2 | 7.4 (7.7 over 1,276) | DIFFERS (MINOR) | contradicts the document's own 7.7 per movement at L1300
6 | 1296–1297 | (4 measures) | 4 | AGREES |
7 | 1297 | phrase-final rows: 23.5 | 12.8 (12.9 over 1,309) | DIFFERS (MINOR) | as 1
8 | 1297 | (3 measures) | 3 | AGREES |
9 | 1297 | the 687 evaded arrivals | 16,633 evaded suspension arrivals in positional_arrivals.csv (16,727 rows in cadences.csv); table 5 itself says 16,631 | DIFFERS (MINOR) | stale text
10 | 1300 | 9,804 spans | 9,804 | AGREES | every span ends on a resolved suspension arrival and every such arrival ends a span; spans contiguous
11 | 1300 | 1,276 movements | 1,276 | AGREES |
12 | 1300 | 7.7 per movement | 7.68 | AGREES |
13 | 1301 | median 32 quarters | 32 | AGREES |
14 | 1301 | p10 12 | 12 | AGREES | same under nearest-rank and interpolated percentiles
15 | 1301 | p90 92 | 92 | AGREES |
16 | 1301 | max 368 | 368 | AGREES | min 2
17 | 1301 | 43 movements have no boundary | 43 | AGREES |
18 | 1302 | first span runs from first onset | all 1,276 opening spans start at the movement's first onset | AGREES |
19 | 1303 | 9.3% of movement time excluded | 9.33% of all movement time, counting the 43 boundary-less movements as wholly excluded; 8.60% over the 1,276 movements alone | AGREES | definition stated
20 | 1304 | 37-movement corpus lost 4.1% | — | NOT RECOMPUTABLE | historical
21 | 1306 | 32 quarters = four 4/2 bars | 32/8 = 4 | AGREES |
22 | 1309 | 366 spans fall below the floor | file flags 365; my count 365 at an 8-quarter floor, 362 at one bar of each movement's own metre | DIFFERS (MINOR) | count off by one
23 | 1310 | 3.7% | 3.72% (365); 3.69% (362) | AGREES |
24 | 1309, 1312 | the floor is "one bar" | the flag is 8 quarters for every movement, including the 114 in 3/2 whose bar is 6 quarters (there 8 spans flagged, 5 shorter than a bar) | DEFINITION-DEPENDENT | immaterial to 3.7%
25 | 1313 | halved version excluded 0.1% | 4-quarter floor: 12 spans = 0.12% | AGREES |
26 | 1313 | small corpus excluded 3.9% | — | NOT RECOMPUTABLE | historical

### §13.1.1 The restruck-versus-tied reading

27 | 1322 | 1,318 of 1,319 movements are kern | 1,318 .krn, 1 .mid | AGREES |
28 | 1332 | 70,319 same-pitch exactly contiguous pairs | 70,321 in the 1,276 movements with a boundary (71,524 corpus-wide; the file holds the 1,276) | DIFFERS (MINOR) | off by 2
29 | 1332 | of 658,506 adjacent pairs | 658,506 (notes minus voices in the 1,276 movements) | AGREES |
30 | 1332 | 10.68% | 10.68% | AGREES |
31 | 1333 | old 12.06% | — | NOT RECOMPUTABLE | historical
32 | 1335 | second note on beat 1: 22.2% | 22.2% on quarter-beat 1 of the bar (the barline) | AGREES | see finding 5
33 | 1335 | beat 3: 23.6% | 23.6% on quarter-beat 3 (the first WEAK minim) | AGREES | see finding 5
34 | 1335 | beats 2 and 4 under 3% each | 1.5% and 2.7% | AGREES |
35 | 1335 | off-grid 49.9% | 50.0% if "off-grid" means quarter-beats 5–8 and fractions; 45.9 points of it are quarter-beats 5 and 7, which are on the tactus | AGREES (figure) | description wrong, finding 5
36 | 1336–1337 | "sits on the two strong minims or off the tactus entirely — not at a barline" | on the tactus: strong minims (quarters 1, 5) 42.8%, weak minims (3, 7) 48.9%, off the tactus 8.3%; at the barline 22.2% | DIFFERS (MATERIAL for the sentence) | finding 5
37 | 1338 | second note begins at a detected arrival 11.7% | 11.71% (8,233 of 70,321; any cadence row's tick) | AGREES |
38 | 1339 | 29.4% baseline for notes at large | 29.36% of all 670,523 notes begin on a detected cadence tick (28.7% of the notes inside spans) | AGREES |
39 | 1339 | cantizans 1.76% | 1.76% (1,236; cadence's CantizansVoice by name) | AGREES |
40 | 1339 | (1,237 pairs) | 1,236 | DIFFERS (MINOR) | off by 1
41 | 1341 | merged value the corpus does not write: 15.1% | 15.06% on the file's flag, whose "written" set is {2, 3, 4, 6, 8, 16} quarters; 11.82% if "written" means any duration that appears in notes.csv (the dotted breve, 12q, is written 2,107 times; 24q 507 times) | DEFINITION-DEPENDENT | finding 6
42 | 1342 | old 17.2% | — | NOT RECOMPUTABLE | historical
43 | 1343 | suspension 1.5% (1,032) | 1,032 = 1.47% | AGREES |
44 | 1344 | old 1.3% (55 pairs) | — | NOT RECOMPUTABLE | historical
45 | 1346 | table 3 recovers 1,020 hidden suspensions | 1,020 (HiddenByRestrike) | AGREES |
46 | 1346 | 3.8% of the combined total | 3.85% | AGREES |
47 | 1355–1356 | tie-merged reading keeps the shapes (2–4 minim spike, 4–8 trough) | tie-merged 2–4 minim 73.4%; 4–8 semibreve+ 52.8%, crotchet 17.0% | AGREES |

### §13.2 Table 1 — duration mix

48 | 1363–1364 | current reading covers 625,169 notes | 625,169 | AGREES |
49 | 1363 | stale block covered 422,366 | — | NOT RECOMPUTABLE | historical
50 | 1370 | dec 0: 47535, 38.8 / 43.9 / 16.2 / 1.0, 3.05 | file and C: 47,535, 38.89 / 43.99 / 16.13 / 0.99, 3.052; B: 35,834, 31.93 / 46.60 / 20.16 / 1.31, 2.724; A: 66,036, 44.91 / 41.78 / 12.60 / 0.72, 3.348 | DEFINITION-DEPENDENT | finding 7
51 | 1371 | dec 1: 55505, 28.9 / 49.9 / 20.1 / 1.1, 2.60 | 55,505, 28.92 / 49.96 / 20.03 / 1.09, 2.606 (all conventions) | AGREES |
52 | 1372 | dec 2: 60091, 29.2 / 49.7 / 19.9 / 1.2, 2.63 | 60,092, 29.26 / 49.71 / 19.89 / 1.14, 2.636 | DIFFERS (MINOR) | n off by 1
53 | 1373 | dec 3: 61778, 27.6 / 49.9 / 21.2 / 1.2, 2.57 | 61,779, 27.67 / 49.97 / 21.16 / 1.19, 2.574 | DIFFERS (MINOR) | n off by 1
54 | 1374 | dec 4: 53586, 28.1 / 46.8 / 23.6 / 1.6, 2.55 | 53,586, 28.09 / 46.86 / 23.56 / 1.49, 2.555 | DIFFERS (MINOR) | quaver 1.6 vs 1.49
55 | 1375 | dec 5: 74195, 28.1 / 50.2 / 20.6 / 1.1, 2.59 | 74,198, 28.13 / 50.29 / 20.52 / 1.06, 2.595 | DIFFERS (MINOR) | n off by 3
56 | 1376 | dec 6: 66493, 28.6 / 48.3 / 21.7 / 1.4, 2.60 | 66,495, 28.68 / 48.37 / 21.60 / 1.35, 2.598 | DIFFERS (MINOR) | n off by 2
57 | 1377 | dec 7: 66784, 27.5 / 48.2 / 23.0 / 1.3, 2.54 | 66,784, 27.50 / 48.28 / 22.95 / 1.26, 2.538 | AGREES |
58 | 1378 | dec 8: 67684, 31.9 / 44.0 / 22.1 / 2.0, 2.62 | 67,685, 31.92 / 44.05 / 22.09 / 1.94, 2.623 | DIFFERS (MINOR) | n off by 1
59 | 1379 | dec 9: 69487, 43.8 / 40.8 / 13.1 / 2.2, 3.43 | file and C: 69,491, 43.90 / 40.81 / 13.10 / 2.19, 3.438; B: 81,221, 46.36 / 40.02 / 11.75 / 1.87, 3.528; A: 45,769, 32.52 / 45.87 / 18.30 / 3.31, 2.571 | DEFINITION-DEPENDENT | n also off by 4; finding 7
60 | 1380 | q0-2: 26401, 61.2 / 28.9 / 9.2 / 0.7, 4.81 | file and C: 26,374, 61.29 / 28.98 / 9.12 / 0.62, 4.821; B: 38,533, 61.18 / 30.98 / 7.41 / 0.43, 4.581; A: 1,806, 0.00 / 0.00 / 91.14 / 8.86, 0.956 | DEFINITION-DEPENDENT | n also off by 27; finding 7
61 | 1381 | q2-4: 18703, 8.4 / 74.8 / 10.0 / 6.8, 2.00 | 18,623, 8.48 / 74.93 / 9.92 / 6.66, 2.002 (B 18,604; A 18,645; shares within 0.1) | DIFFERS (MINOR) | n off by 80; minim 0.13, quaver 0.14 off
62 | 1382 | q4-8: 59732, 47.5 / 30.0 / 20.5 / 2.0, 2.82 | 59,611, 47.63 / 30.10 / 20.36 / 1.91, 2.823 (B 59,172, 47.38; A 60,278, 48.05) | DIFFERS (MINOR) | n off by 121; semibreve+ 0.13, crotchet 0.14 off
63 | 1383 | q8+: 520333, 28.7 / 49.1 / 21.0 / 1.2, 2.63 | 520,561, 28.73 / 49.12 / 20.97 / 1.18, 2.632 (B 508,860, 28.00; A 539,062, 29.81) | DIFFERS (MINOR) | n off by 228
64 | 1387 | mean 2.52–2.61 through deciles 1–8 | 2.538–2.636 (own table 2.54–2.63) | DIFFERS (MINOR) | stale against own table
65 | 1388 | rises to 3.49 in the final tenth | 3.438 (own table 3.43) | DIFFERS (MINOR) | stale against own table
66 | 1388 | decile 0 is also slow (3.06) | 3.052 under the analyzer's lookup (own table 3.05); 2.724 if the arrival note ends its span (the document's own reading, L1393); 3.348 if it starts the next | DEFINITION-DEPENDENT (MATERIAL) | finding 7
67 | 1391 | minim share 74.8% against 49.1% | 74.93 / 49.12 | DIFFERS (MINOR) | 0.13 off; repeated in §13.9 and §10 item 38
68 | 1392 | semibreve+ 28.7% → 8.4% | 28.73 / 8.48 | AGREES |
69 | 1393 | 0–2: semibreve+ 61.2% | 61.29 (B 61.18; A 0.00) | AGREES |
70 | 1394 | mean 4.81 quarters | 4.821 (prints 4.82; B 4.58; A 0.96) | AGREES | rounding
71 | 1395 | 4–8: semibreve+ 47.5% | 47.63 | DIFFERS (MINOR) | 0.13 off; repeated in §13.9 and §10 item 38
72 | 1396 | old corpus 46.7% against 27.6% | — | NOT RECOMPUTABLE | historical
73 | 1398 | tie-merged leaves the shape unchanged | yes (rows 47, 86–87) | AGREES |
74 | 1399 | 420 declamatory-opening movements | 315 movements carry the Declamatory flag (2,357 spans); excluding exactly those reproduces the file's "excluded" rows | DIFFERS (MINOR) |
75 | 1399 | changes nothing structurally | excluded rows move deciles by at most 1.2 points and buckets by at most 1.2 (2–4 minim 76.06 vs 74.93) | AGREES |
76 | 1400–1401 | outer-top crotchet-or-shorter 18.4 → 26.6 → 17.3 | 18.36 (dec 0) → 26.59 (dec 4) → 17.27 (dec 9); B ends 23.0 / 15.5; A 14.4 / 23.5 | AGREES | middle value is decile 4, not the peak (27.71 at decile 7)
77 | 1401 | n=135,428 | 135,432 | DIFFERS (MINOR) |
78 | 1401 | internal 17.6 → 25.6 → 16.5 | 17.51 → 25.55 → 16.50 | AGREES |
79 | 1401 | n=376,519 | 376,526 | DIFFERS (MINOR) |
80 | 1402 | outer-bottom 14.4 → 21.5 → 8.5 | 14.45 → 21.41 → 8.36 | DIFFERS (MINOR) | 8.36 vs 8.5
81 | 1402 | n=111,191 | 111,192 | DIFFERS (MINOR) |
82 | 1402 | lower voices are slower at every position | crotchet-or-shorter: bottom < internal < top at all 10 deciles; mean duration: bottom longest at all 10, but the top voice is longer than the internal voices in 8 of 10 | AGREES | finding 25
83 | 1404 | bottom voice's final decile is the slowest cell | outer-bottom dec 9: 8.36% crotchet-or-shorter, mean 3.918 — slowest of the 30 by-position decile cells on both measures | AGREES |

### §13.3 Table 2 — minim syncope

84 | 1412 | written deciles 7.5 6.1 5.4 5.9 5.7 6.4 6.4 7.6 8.0 5.6 | analyzer's rule (semibreve or longer on a weak minim): 7.58 6.13 5.38 5.91 5.67 6.37 6.39 7.56 8.01 5.70; stated rule (lasting across the next strong minim, dotted minim included): 10.13 8.79 7.67 8.93 8.12 9.54 9.50 10.91 11.42 7.42 | DEFINITION-DEPENDENT | finding 12; deciles 0 and 9 also carry finding 7 (B 10.03 / 4.89, A 5.48 / 8.61)
85 | 1413 | written buckets 0.1 / 8.3 / 15.1 / 5.7 | 0.12 / 8.21 / 15.14 / 5.73; stated rule 0.15 / 10.64 / 17.52 / 8.72 | DEFINITION-DEPENDENT | finding 12
86 | 1414 | tie-merged deciles 11.8 9.1 7.5 8.0 7.5 8.2 8.0 8.6 8.3 5.6 | 11.92 9.08 7.47 7.97 7.47 8.20 8.00 8.64 8.26 5.62 (11.8 is 0.12 off); stated rule 13.75 11.71 9.76 10.98 9.85 11.36 11.16 12.01 11.73 7.25 | DEFINITION-DEPENDENT | finding 12
87 | 1415 | tie-merged buckets 0.2 / 9.8 / 13.4 / 7.9 | 0.17 / 9.82 / 13.42 / 7.87; stated rule 0.21 / 12.01 / 15.72 / 10.81 | DEFINITION-DEPENDENT | finding 12
88 | 1419 | small corpus 14.4 against 6.0 | — | NOT RECOMPUTABLE | historical
89 | 1420–1421 | 15.1 against 5.7, a factor of 2.6 | 15.14 / 5.73 = 2.64 (stated rule 17.52 / 8.72 = 2.0) | AGREES | on the analyzer's rule
90 | 1421 | 2–4 at 8.3, 0–2 at 0.1 | 8.21 / 0.12 | AGREES |
91 | 1429 | decile view nearly flat (5.4–8.0) | 5.38–8.01 | AGREES |
92 | 1432 | tie-merged raises the level, keeps the shape | yes | AGREES |

### §13.4 Table 3 — suspension preparations

93 | 1445 | all suspensions 25499 | 25,499 (HiddenByRestrike = False) | AGREES |
94 | 1445 | 73.2 / 16.1 / 10.3 / 0.4 | 73.2 / 16.1 / 10.3 / 0.4; every one of the 26,519 rows' entry class re-derived from notes.csv (gap to the previous note in the voice, same pitch or not) agrees with the file | AGREES |
95 | 1446 | cadential 17073 | 17,074 | DIFFERS (MINOR) | one row's flag moved
96 | 1446 | 71.0 / 17.5 / 11.2 / 0.4 | 71.0 / 17.5 / 11.2 / 0.4 | AGREES |
97 | 1447 | body 8426 | 8,425 | DIFFERS (MINOR) |
98 | 1447 | 77.8 / 13.1 / 8.7 / 0.4 | 77.9 / 13.1 / 8.7 / 0.4 | AGREES | within 0.1
99 | 1448 | outer-top 8056, 72.2 / 19.8 / 7.8 / 0.2 | same | AGREES |
100 | 1449 | internal 15900, 74.2 / 15.2 / 10.3 / 0.4 | same | AGREES |
101 | 1450 | outer-bottom 1543, 69.0 / 5.2 / 24.6 / 1.2 | same | AGREES |
102 | 1453 | 87.8% sung (combined) | 23,267 of 26,519 = 87.74%, which rounds to 87.7 | AGREES | within tolerance; mis-rounded; finding 14
103 | 1454 | 11.9% from a rest | 11.88% | AGREES |
104 | 1455–1456 | 25,499 + 1,020 = 26,519 | yes | AGREES |
105 | 1456 | written reading 89.3% against 10.3% | 89.29 / 10.35 | AGREES |
106 | 1457 | exception moves the headline 1.5 points | 1.55 | AGREES |
107 | 1459 | 37-movement corpus 88.5% on 1,269 | — | NOT RECOMPUTABLE | historical
108 | 1460 | within seven-tenths of a point | 88.5 − 87.74 = 0.76 | AGREES | nearer eight-tenths
109 | 1462 | roughly eight to one | 87.74 / 11.88 = 7.4 to one | AGREES | prose
110 | 1464 | cadential / body 88.5% / 90.9% sung | 88.47 / 90.94 | AGREES |
111 | 1465 | sung-moving 69–74% across positions | 69.0 / 74.2 / 72.2 | AGREES |
112 | 1467 | three times as often (24.6 vs 7.8) | 3.15× | AGREES |
113 | 1467–1468 | a quarter as often (5.2 vs 19.8) | 0.26 | AGREES |
114 | 1468 | 1,543 of 25,499 | yes | AGREES |
115 | 1473 | 1,020 events, 3.8% of 26,519 | 1,020, 3.85% | AGREES |
116 | 1477–1478 | rest-entered by decile (combined) 29.7 19.3 16.5 13.7 13.5 15.4 12.8 11.0 5.7 8.8 | 30.33 19.32 16.41 13.70 13.51 15.36 12.80 10.86 5.74 8.67 | DIFFERS (MINOR) | dec 0 off 0.6, dec 7 0.14, dec 9 0.13; finding 15
117 | 1478 | buckets 32.0 / 31.7 / 6.2 / 13.8 | 32.04 (n 852) / 40.82 (n 49) / 6.21 (n 8,193) / 13.74 (n 16,443) | DIFFERS (MINOR for the conclusion) | 2–4 is 40.8 on 49 events; finding 15
118 | 1479–1480 | 29.7 in the first tenth falling to 5.7–8.8 | 30.3 → 5.7–8.7 | AGREES | direction
119 | 1480–1481 | concentrated in both the 0–2 and 2–4 bands (32.0, 31.7) | 32.0 and 40.8; the 2–4 cell holds 49 preparations | DIFFERS (MINOR) | n not shown; finding 15

### §13.5 Table 4 — rests before entries

120 | 1492 | all entries 45297 | 45,297 (the corpus has 45,719 phrases; the 422 in the 43 boundary-less movements are absent from the file) | AGREES |
121 | 1492 | 36.2 / 6.7 / 12.4 / 31.2 / 13.5 | 36.20 / 6.67 / 12.42 / 31.24 / 13.47 from notes.csv (rest ≤ 2q, ≤ 4q, ≤ 8q, > 8q, none); the rest before every entry agrees with the file's RestTicks on all 45,297 | AGREES |
122 | 1493 | imitative 24664 | 26,490 flagged Imitative in positional_entries.csv | DIFFERS (MINOR) | stale split; finding 16
123 | 1493 | 29.5 / 5.6 / 13.0 / 35.4 / 16.5 | 29.6 / 5.8 / 13.0 / 35.1 / 16.5 with the current flag | DIFFERS (MINOR) | up to 0.3
124 | 1494 | free 20633 | 18,807 | DIFFERS (MINOR) | finding 16
125 | 1494 | 44.3 / 7.9 / 11.7 / 26.2 / 9.8 | 45.4 / 7.9 / 11.7 / 25.8 / 9.2 | DIFFERS (MINOR) | up to 1.1
126 | 1497 | median rest before a non-opening entry 6 quarters | 6.0 | AGREES |
127 | 1497 | imitative 6 | 6.0 | AGREES |
128 | 1497 | free 4 | 2.0 with the current flag (free non-opening entries split exactly 50/50 at a 2-quarter rest) | DIFFERS (MATERIAL) | finding 16
129 | 1497 | small corpus 3 quarters | — | NOT RECOMPUTABLE | historical
130 | 1499 | 48.4% of imitative entries follow a breve or more | 48.1 (13.0 + 35.1) | DIFFERS (MINOR) |
131 | 1499 | 37.9% of free | 37.5 | DIFFERS (MINOR) |
132 | 1500 | small corpus 38.6 / 29.8 | — | NOT RECOMPUTABLE | historical
133 | 1501 | decile shares 18.1 11.5 9.7 9.6 7.6 11.1 8.9 8.5 7.2 7.8 | 18.12 11.57 9.70 9.65 7.61 10.95 8.90 8.52 7.21 7.78 (n 43,077, analyzer's lookup); deciles 0/9 are 16.9 / 9.1 under B, 20.0 / 5.9 under A | DIFFERS (MINOR) | dec 5 is 10.95; ends carry finding 7
134 | 1502 | small corpus 15.9 | — | NOT RECOMPUTABLE | historical

### §13.6 Table 5 — the overlap rate

135 | 1507 | resolved n=9806 | 9,806 (cadence rows; 9,804 distinct ticks) | AGREES |
136 | 1507 | evaded n=16631 | 16,633 | DIFFERS (MINOR) |
137 | 1508 | an entry inside [−1 minim, +1 breve] 72.7% / 62.9% | 77.9 / 66.5 (a phrase entry in any voice within −2 to +8 quarters, which is what the file's nearest-entry column holds); no window tried gives 72.7 / 62.9 ([−1q, +8q] 72.0 / 63.4; [−2q, +8q) 75.3 / 61.6; [−2q, +4q] 63.9 / 50.2; [−4q, +8q] 80.1 / 74.2) | DIFFERS (MINOR) | not reproducible; finding 19
138 | 1509 | within one semibreve after 53.4% / 43.4% | 53.30 / 43.37 (entry at offset 0 to +4 quarters, both ends included; agrees with the file on all 26,439 rows) | AGREES | 53.3 correctly rounded; finding 20
139 | 1510 | within one breve after 72.0% / 62.1% | 71.96 / 62.05 | AGREES |
140 | 1511 | nearest entry offset, median +2.0 / +0.0 | 2 / 2 (nearest by absolute offset within −2..+8 quarters, ties to the earlier; reproduces the file's column on all rows); 0 / 0 if arrivals with no entry in the window count as 0 | DIFFERS (MINOR) | evaded; finding 21
141 | 1512 | general pause within a semibreve 0.8% / 0.3% | 0.74% (73) / 0.34% (56) when the instant exactly one semibreve after the arrival counts — reproduces the file's flag exactly; 0.00% (0) / 0.32% (54) for a silence strictly inside the semibreve; of the 73, 16 are movements that end within the semibreve; of the 54, 36 are movement ends | DEFINITION-DEPENDENT | finding 22
142 | 1513 | voices at the arrival 4.09 / 4.12 | 4.094 / 4.124 (agrees with the file on every row) | AGREES |
143 | 1514 | one minim later 4.52 / 3.85 | 4.522 / 3.850 | AGREES |
144 | 1518–1520 | 53.4%, 72.0%, median two quarters | 53.30, 71.96, 2 | AGREES |
145 | 1521–1524 | 79.8% measured at 768 ticks | — | NOT RECOMPUTABLE | historical
146 | 1526 | nearly three quarters within a bar, about half within half a bar | 72.0 / 53.3 | AGREES |
147 | 1528–1531 | 0.8%, 0.3%, small corpus 6.7% | see 141; 6.7 historical | NOT RECOMPUTABLE | the 6.7
148 | 1532–1535 | 4.09 → 4.52; evaded 4.12 → 3.85 | 4.094 → 4.522; 4.124 → 3.850 | AGREES | 4.33 → 4.12 historical

### §13.7 Table 6 — texture density

149 | 1542 | 3.62 3.61 3.65 3.72 3.77 3.81 3.87 3.90 3.95 4.06 | 3.621 3.603 3.646 3.718 3.769 3.812 3.868 3.896 3.945 4.058 (time-weighted over the 9,439 spans at or above the floor, silence 0) | AGREES | 3.603 prints 3.60, not 3.61
150 | 1542 | at arrival 4.09, one minim later 4.52 | 4.094 / 4.522 over the 9,804 span ends | AGREES |
151 | 1545 | climbing monotonically from 3.62 to 4.06 | not monotonic: 3.621 → 3.603 at the first step (the table's own 3.62 → 3.61 shows it); monotonic from decile 1 on | DIFFERS (MINOR) | prose; finding 23
152 | 1547 | levels about 0.15 lower than the small corpus | — | NOT RECOMPUTABLE | historical

### §13.8 Table 7 — crotchet episodes

153 | 1557 | 20,756 episodes | 20,680 (file rows; my detector finds exactly 20,680 in the 1,276 movements, 20,779 corpus-wide; 19,312 begin inside a span) | DIFFERS (MINOR) | finding 24
154 | 1557 | median 4 notes / 4 quarters | 4 / 4 | AGREES |
155 | 1563 | deciles 2.9 3.3 3.3 3.4 3.7 3.4 3.3 3.3 2.8 1.8 | 2.87 3.33 3.24 3.42 3.67 3.39 3.30 3.27 2.77 1.84 (analyzer's lookup; deciles 0/9 are 3.0 / 1.9 under B, 2.7 / 1.8 under A) | AGREES | dec 2 within 0.1
156 | 1564 | buckets 0-2=2.9 2-4=0.8 4-8=1.0 8+=3.4 | 2.91 (768/26,374) / 0.75 (139/18,623) / 0.97 (579/59,611) / 3.42 (17,826/520,561); 0–2 is 2.8 under B and 15.9 under A (then a cell of 1,806 ornamental notes) | AGREES | 0.75 prints 0.7; finding 24
157 | 1565 | by position 3.2 / 3.2 / 2.7 | 3.19 / 3.18 / 2.65 | AGREES |
158 | 1568–1569 | a drop of about three quarters | 0.75 and 0.97 against 3.42: 78% and 72% | AGREES |
159 | 1572 | small corpus 3.3 against 10.1 | — | NOT RECOMPUTABLE | historical
160 | 1575 | flat at 2.8–3.7, falls to 1.8 | 2.77–3.67 over deciles 0–8, 1.84 | AGREES |

### §13.9 and §10

161 | 1579–1581 | 87.8%, 26,519, small corpus 88.5% | 87.74, 26,519; 88.5 historical | AGREES | see 102
162 | 1584–1587 | regimes: 61.2, 0.1, 74.8, 0.8, 15.1, 47.5, 1.0, 28.7 | each equals its table figure (74.8 and 47.5 are 0.13 off the file; 0.8 is 0.75) | AGREES | consistent with the tables
163 | 1589–1592 | 53.4%, 79.8%, 0.8%, 6.7%, +2 quarters, 4.09 → 4.52 | consistent with table 5 (53.30; 0.74 and finding 22; 79.8 and 6.7 historical) | AGREES | consistent
164 | 1593–1594 | syncope peak at 4–8 not 2–4 | 15.14 vs 8.21 (stated rule 17.52 vs 10.64) | AGREES |
165 | 1139–1143 | item 38: 61.2, 0.1, 74.8, 8.3, 0.8, 15.1, 47.5, 28.7, 49.1, 5.7 | each equals the §13 table figure | AGREES | inherits rows 67, 71, 84–85 (syncope definition)
166 | 1143–1144 | item 38 formerly 60.5 / 75.7 / 47.7 | — | NOT RECOMPUTABLE | historical
167 | 1145 | item 39: 87.8 / 11.9 | equals §13.4 (87.74 / 11.88) | AGREES |
168 | 1146–1148 | item 40: 53.4, 72.0, 0.8, +2, 4.09 → 4.52 | equals §13.6 (53.30; 0.74 and finding 22) | AGREES |
169 | 1487 | caption "every phrase entry" | every phrase entry in the 1,276 movements with a boundary: 45,297 of 45,719 | AGREES | unstated restriction; finding 26
170 | 1539 | caption "per decile of the span" | over the 9,439 spans at or above the floor (365 excluded) | AGREES | unstated restriction; finding 26

**Counts.** AGREES 97 · DIFFERS 45 · DEFINITION-DEPENDENT 11 · NOT RECOMPUTABLE 17 (170 rows).

## Findings

1. (Lines 1295–1297) The four "alternatives measured before the ruling" — 93.8, 31.8, 13.2 and 23.5 boundaries per movement — cannot be reproduced from today's `cadences.csv`, which gives 48.8, 17.7, 7.7 and 12.9 distinct arrival ticks per movement (54.0, 20.1, 7.4 and 13.4 if every cadence row is counted). The medians (1, 2, 4 and 3 measures) reproduce exactly. The bold "13.2" also contradicts the document's own "7.7 per movement" three lines later; the paragraph is pre-repair text that was never refreshed.

2. (Line 1297) "The 687 evaded arrivals" contradicts table 5, which reports 16,631 evaded arrivals (the file holds 16,633). Stale text.

3. (Line 1309) "366 spans" below the decile floor: the file flags 365 (3.72%). The floor is applied as 8 quarters to every movement, including the 114 in 3/2 whose bar is 6 quarters; a floor of one bar of each movement's own metre would exclude 362 spans (3.69%). The printed 3.7% stands either way.

4. (Lines 1332, 1339) Small count drifts against the current files: 70,319 same-pitch pairs (file 70,321), 1,237 cantizans pairs (file 1,236). The shares are unaffected.

5. (Lines 1335–1337) The metre discriminator misreads its own numbers. "Beat 1" and "beat 3" are quarter-beats 1 and 3 of the 4/2 bar — the barline and the first WEAK minim — and the 49.9% called "off-grid" is mostly quarter-beats 5 and 7 (45.9 of the 49.9 points), which are the strong and weak minims of the second half of the bar. Read on the tactus, the second note of a repeated pair falls on a strong minim 42.8% of the time, on a weak minim 48.9%, off the tactus 8.3%, and at the barline 22.2% — so the sentence "not at a barline" is contradicted by the data. The headline conclusion (restrikes are genuine) is settled by the kern encoding and does not depend on this.

6. (Line 1341) "Merging would produce a duration the corpus does not write in 15.1% of pairs": the 15.06% comes from a flag whose set of written values is {minim, dotted minim, semibreve, dotted semibreve, breve, longa}; it treats the dotted breve (12 quarters) as unwritten although the corpus writes it 2,107 times (and the 24-quarter value 507 times). Counting as written every duration that appears in `notes.csv`, the figure is 11.8%.

7. (Table 1, lines 1368–1383; also lines 1388, 1400–1402, 1501, 1563–1564) THE ANALYZER'S SPAN LOOKUP IS PATH-DEPENDENT. A note that begins exactly at an arrival tick is the end of one span and the start of the next; the analyzer assigns it to whichever of the two a binary search over closed intervals happens to visit first. The choice is arbitrary per arrival — 502 arrivals send their notes to the next span, 723 to the ending span, never a mixture within one arrival — and it was verified on all 1,225 boundary-tick entries. It touches about 11,700 notes (1.9% of the 625,169 positioned) and only deciles 0 and 9 and the 0–2 / 8+ buckets; deciles 1–8 and the 2–4 / 4–8 buckets are stable to a tenth under every convention. Mimicking the search reproduces every one of the 224 cells of `positional_duration_mix.csv` exactly. The two consistent conventions give: decile 0 mean duration 3.05 (file) against 2.72 if the arrival note ends its span (the document's own reading at lines 1393–1394) or 3.35 if it starts the next; decile 9 3.44 against 3.53 or 2.57; bucket 0–2 n = 26,374 against 38,533 (shares 61.2 / 31.0 / 7.4 / 0.4, mean 4.58 — the "arrival note, held" reading survives) or 1,806 (then a cell of ornamental notes, 91% crotchets). The sentence that depends on it is §13.2's "Decile 0 is also slow (3.06)" — MATERIAL: under the document's own stated reading decile 0 is 2.72, barely slower than the body's 2.54–2.64. The same artifact moves table 4's decile shares at the ends (18.1 / 7.8 printed; 16.9 / 9.1 or 20.0 / 5.9) and table 7's (2.9 / 1.8; 3.0 / 1.9 or 2.7 / 1.8).

8. (Table 1, lines 1370–1383) The table's note counts and bucket shares are slightly stale against the current `positional_duration_mix.csv`: ten of the fourteen n differ (by 1 to 228 notes) and five shares by 0.11–0.14 points (decile 4 quaver 1.6 / 1.49; 2–4 minim 74.8 / 74.93 and quaver 6.8 / 6.66; 4–8 semibreve+ 47.5 / 47.63 and crotchet 20.5 / 20.36). No conclusion moves. The 74.8 and 47.5 propagate to lines 1391, 1395, §13.9 and §10 item 38.

9. (Lines 1387–1388) The prose under table 1 is stale against its own table: "2.52–2.61 through deciles 1–8" (table and file 2.54–2.64), "3.49 in the final tenth" (3.43), "decile 0 … 3.06" (3.05).

10. (Line 1399) "420 declamatory-opening movements": the current file flags 315 movements (2,357 spans); excluding exactly those 315 reproduces the file's "excluded" rows cell for cell.

11. (Lines 1400–1402) The by-position n are off by 4, 7 and 1 (135,428 / 376,519 / 111,191 against 135,432 / 376,526 / 111,192), and the bottom voice's final-decile crotchet-or-shorter share is 8.36, printed 8.5. The middle number of each "a → b → c" run is decile 4, not the peak (outer-top peaks at 27.7 in decile 7); the text does not say which decile it is.

12. (Table 2, lines 1412–1415; also §5 line 607–608) The syncope definition as printed does not match what was counted. The file's rates reproduce exactly only when a "tactus syncope" is a note of a SEMIBREVE OR LONGER beginning on a weak minim. The stated definition — "onset on the weak minim, lasting across the strong one that follows" — also admits the dotted minim, which does sound across the strong minim, and then gives written deciles 10.1 8.8 7.7 8.9 8.1 9.5 9.5 10.9 11.4 7.4 and buckets 0.15 / 10.6 / 17.5 / 8.7 (tie-merged deciles 13.8 11.7 9.8 11.0 9.9 11.4 11.2 12.0 11.7 7.3, buckets 0.21 / 12.0 / 15.7 / 10.8). The shape — peak at 4–8, near zero at 0–2, flat deciles — holds under both; the levels and "a factor of 2.6" (2.0 under the stated rule) do not. §5's 7.3 / 6.6 / 4.4 per 100 rest on the same narrower rule.

13. (Lines 1446–1447) Cadential / body n: 17,073 / 8,426 printed, 17,074 / 8,425 in the file (one row's flag moved). The shares are unaffected.

14. (Line 1453; repeated at 1579, §10 item 39) "87.8% sung": 23,267 of 26,519 = 87.74%, which rounds to 87.7. Within tolerance, but the printed digit is the wrong rounding. Likewise "within seven-tenths of a point" of 88.5 is 0.76, and "roughly eight to one" is 7.4 to one.

15. (Lines 1477–1481) The rest-entered share by position (combined reading) is stale against the current file: decile 0 is 30.3 (printed 29.7), decile 7 10.9 (11.0), decile 9 8.7 (8.8), and the 2–4 bucket is 40.8% (printed 31.7%) — on 49 preparations. The sentence "concentrated in both the 0–2 and 2–4 bands" rests on those 49 events, and the table does not show the n.

16. (Table 4, lines 1493–1494, 1497, 1499) The imitative / free split is stale: `positional_entries.csv` now flags 26,490 imitative and 18,807 free entries (printed 24,664 / 20,633). With the current flag the rows read imitative 29.6 / 5.8 / 13.0 / 35.1 / 16.5 and free 45.4 / 7.9 / 11.7 / 25.8 / 9.2, and "48.4% / 37.9% follow a breve or more" become 48.1 / 37.5. The median rest before a free entry is 2 quarters (one minim), not 4: the free non-opening entries split exactly 50 / 50 at the 2-quarter rest, so the median sits on the boundary. MATERIAL for "free 4". The all-entries row and its median (6) are exact, and the rest before every one of the 45,297 entries agrees with the file.

17. (Line 1501) Entry decile shares: decile 5 is 10.95 (printed 11.1); deciles 0 and 9 (18.1 / 7.8) carry the lookup artifact of finding 7.

18. (Table 5, line 1507) Evaded n = 16,633 in the file, printed 16,631.

19. (Line 1508) Row 1, "an entry inside [−1 minim, +1 breve]: 72.7% / 62.9%", is not reproducible. The file's nearest-entry column is filled for 77.9% of resolved and 66.5% of evaded arrivals (window −2 to +8 quarters, which is the labelled window), and no window I tried gives 72.7 / 62.9 ([−1q, +8q] 72.0 / 63.4; [−2q, +8q) 75.3 / 61.6; [−2q, +4q] 63.9 / 50.2). Probably pre-repair figures. MINOR: no later text uses the row.

20. (Line 1509; repeated at 1590, §10 item 40) "53.4% within a semibreve": the file and my recomputation give 53.30%, which rounds to 53.3. Within tolerance.

21. (Line 1511) "Nearest entry offset, median +2.0 / +0.0": the file's column gives a median of 2 quarters for BOTH resolved and evaded arrivals (its rule, which I reproduced on all 26,439 rows, is the nearest entry by absolute offset within −2 to +8 quarters, ties to the earlier). A median of 0 for both sets results only if arrivals with no entry in the window are counted as 0, so the printed pair (+2.0 and +0.0) does not come from one rule.

22. (Line 1512; repeated at 1528–1531, 1590, §10 item 40) "A general pause within a semibreve after: 0.8% / 0.3%". The file's flag (73 resolved, 56 evaded) reproduces exactly only when the INSTANT exactly one semibreve after the arrival is included; 73 / 9,806 = 0.74%, which rounds to 0.7. Strictly inside the semibreve there is no general pause after any of the 9,806 resolved arrivals (0.0%). Of the 73 resolved cases, 16 are movements that simply end within the semibreve and 57 are silences beginning exactly four quarters after the arrival; of the 54 evaded cases with a silence inside the window, 36 are movement ends, leaving 18 real pauses (0.11%). "Near zero" is right; the number is a definition and partly an artifact of movement endings.

23. (Line 1545) "Climbing monotonically from 3.62 to 4.06": the first step falls (3.621 → 3.603; the table's own 3.62 → 3.61 shows it, and 3.603 rounds to 3.60). Monotonic from decile 1 onwards.

24. (Lines 1557, 1564) "20,756 episodes": `positional_crotchet_episodes.csv` holds 20,680, and my detector (a maximal run of three or more notes of a quarter or shorter inside one phrase) finds exactly 20,680 in the 1,276 movements with a boundary, 20,779 corpus-wide; 19,312 begin inside a span. The 2–4 rate prints 0.8; 139 / 18,623 = 0.75, which rounds to 0.7.

25. (Line 1402) "Lower voices are slower at every position" holds on the crotchet-or-shorter share (bottom < internal < top at every decile) and for the bottom voice on mean duration; but on mean duration the TOP voice is longer than the internal voices in 8 of 10 deciles (it holds more long notes as well as more short ones). The printed figures are right; the sentence wants a qualifying clause.

26. (Captions, lines 1361, 1487, 1507, 1539) Table 4's "every phrase entry" and table 5's rows are over the 1,276 movements with a boundary (45,297 of the corpus's 45,719 phrases; 16,633 of 16,727 evaded suspension cadences); table 6's deciles are over the 9,439 spans at or above the floor; table 1's "all voices" excludes the 39,438 notes after each movement's last arrival and the 43 boundary-less movements (this one is stated at lines 1302–1303). None is wrong; the first two restrictions are unstated.

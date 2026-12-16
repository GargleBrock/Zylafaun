# Refresh change log — PALESTRINA_CORPUS_HEURISTICS.md (C), 2026-10-24

His ruling: refresh every stale count and share to today's data (the 2026-10-24 re-run), in place,
and correct the two §1.1 sentences that claimed the re-run moved nothing. Brief: `../REFRESH_BRIEF.md`.
Line numbers are those of the document AFTER the refresh. "r2 X Fn" = round-2 report `round2/X.md`,
finding n. Scripts (own Perl, CSVs only, in `corpus-heuristics/`): `blocks.pl`, `entries.pl`,
`preps.pl`, `flanks.pl`, `spans.pl`, `recovery.pl`, `reps.pl`; each takes the Results folder as its
one argument.

124 rows. Rows marked **(wording)** change words, not only a number; rows marked **(beyond the
ledger)** change a cell the ledger does not name, because it differs from today's file at its
printed precision inside a table or sentence the ledger does name.

| line | ledger ID | old text | new text | source |
|---|---|---|---|---|
| 27–29 | (his instruction: verification protocol) | — | added: "The independent two-round audit was run on 2026-10-24 (ISS-166, `Tools\PalestrinaCorpus\IndependentAudit\LEDGER.md`); its findings are being ruled on and corrected." **(wording)** | caller's instruction |
| 31 | RP-15 | found all seven | found all nine **(wording)** | r2 requote-and-prose F15 |
| 79 | CL-1 | 2 quarters, 91.8% | 2 quarters, 92.0% | r2 cadence-and-line F1 |
| 102–104 | CL-1, MV-1, RP-9 (the §1.1 claim) | left every count and every headline figure unchanged at printed precision and moved 397 report lines at the second decimal or in a count — and corrected one thing outright: | moved counts throughout this document by small amounts and a few shares at their last printed digit (397 report lines moved at the second decimal or in a count); no conclusion moved. It also corrected one thing outright: **(wording)** | LEDGER "The one systematic cause" |
| 108–111 | MV-1 (the §1.1 claim) | The semiminim-class run counts in §16.2 moved by a few units each and were not re-quoted. | The rest of the text was refreshed to the re-run's data on 2026-10-24, wherever the ISS-166 independent audit found it stale (`Tools\PalestrinaCorpus\IndependentAudit\LEDGER.md`); §18 still rests on its 2026-08-19 files. **(wording)** | r2 melodic-values F1 |
| 146 | CL-2 | 45,719 / 45,719 / 45,671 | 45,719 / 45,719 / 45,694 | r2 cadence-and-line F2 |
| 147 | CL-1, DR-5, RP-9 | 297,565 slices | 297,556 slices | r2 cadence-and-line F1; r2 dissonance-rhythm-sonority F5 |
| 155–157 | CL-1 | 44,757 … only 7,065 … 16,725 cadential preparations | 44,718 … only 7,060 … 16,727 cadential preparations | r2 cadence-and-line F1 |
| 184 | CL-1 | **91.8%**. One quarter: 8.0%. | **92.0%**. One quarter: 7.9%. | r2 cadence-and-line F1 |
| 185 | CL-1 | **99.2%** — downbeat 6,083, mid-bar 3,640 | **99.3%** — downbeat 6,083, mid-bar 3,651 (ratio 1.67 unchanged) | r2 cadence-and-line F1 |
| 189 | CL-1 | **83.4%** (6,904 falling a semitone, 1,278 a tone) | **83.6%** (6,913 falling a semitone, 1,282 a tone) | r2 cadence-and-line F1 |
| 225 | CL-1 | (16,725 evaded against 9,806 completed) | (16,727 evaded against 9,806 completed) (63.0% unchanged) | r2 cadence-and-line F1 |
| 230 | CL-1 | cantizans deflected 5,124 | 5,125 (30.6% unchanged) | r2 cadence-and-line F1 |
| 232 | CL-1 | lower voice leaps 3,866 | 3,867 (23.1% unchanged) | r2 cadence-and-line F1 |
| 503 | RP-9 | strict block share 25.4% | strict block share 25.5% | `blocks.pl`: 25.4539% |
| 511 | DR-6 | arrivals 54,525 … evaded 16,725 | arrivals 54,524 … evaded 16,727 (the 54,894 / 16,719 comparison figures untouched) | r2 dissonance-rhythm-sonority F6 |
| 515 | DR-7, CL-2 | 45,719 / 45,719 / 45,671 | 45,719 / 45,719 / 45,694 | r2 dissonance-rhythm-sonority F7 |
| 525 | RP-9 | tolerant against 25.4% strict | tolerant against 25.5% strict | `blocks.pl` |
| 543 | DR-1 | other-struck 1,543 | 1,542 | r2 dissonance-rhythm-sonority F1 |
| 544 | DR-1 | escape 1,501 | 1,502 | r2 dissonance-rhythm-sonority F1 |
| 555 | DR-4 | 6.9% an eighth or less | 6.7% an eighth or less | r2 dissonance-rhythm-sonority F4 |
| 573–574 | DR-2 | 9,851 / 28,426 | 9,852 / 28,427 (rates unchanged) | r2 dissonance-rhythm-sonority F2 |
| 635–637 | DR-5, SV-6 | 42,192 / 14,655 / 5,770 | 42,187 / 14,653 / 5,768 | r2 dissonance-rhythm-sonority F5 |
| 738 | DR-8 (counts only) | 9,469 of 10,486 quarters (90.3%) | 9,475 of 10,494 quarters (90.3%) — 9,474.5 and 10,493.5 rounded half up; the 90.3% left as instructed | r2 dissonance-rhythm-sonority F8 |
| 763 | DR-12 (participation only) | participates in 10.8% | participates in 10.9% ("never follows itself" left) | r2 dissonance-rhythm-sonority F12 |
| 774–775 | TX-1, RP-9 | 72,479 runs … 9,015 and hold 25.4% | 72,476 runs … 9,026 and hold 25.5% | r2 texture-voices-imitation F1; `blocks.pl` |
| 781–783 | RP-9, TX-1 | **25.4% of sounding time** … 24,499 blocks | **25.5% of sounding time** … 24,532 blocks | r2 texture-voices-imitation F1; `blocks.pl` |
| 791 | RP-9 | Against 25.4% strict | Against 25.5% strict | `blocks.pl` |
| 797 | TX-1 | (7,751 blocks with full 2-semibreve windows) | (7,761 blocks …) (the caption's word "full", TX-3, left) | r2 texture-voices-imitation F1, F3 |
| 802 | TX-1 **(beyond the ledger: the share beside the refreshed count)** | ≥ 3 voices together, before 41.5% | 41.4% | r2 texture-voices-imitation F3 (the 7,761-block set prints 41.4) |
| 807 | TX-1 | 23,159 blocks to 7,751 | 23,192 blocks to 7,761 | r2 texture-voices-imitation F1 |
| 811 | TX-1 **(beyond the ledger, as line 802)** | 60.7% inside against 41.5% outside | 60.7% inside against 41.4% outside | r2 texture-voices-imitation F3 |
| 831 | TX-1 | (695 of 9,015) | (696 of 9,026) (7.7% unchanged) | r2 texture-voices-imitation F1 |
| 894 | TX-9 | **1,162,935** … Of the 426,797 | **1,162,961** … Of the 427,025 | r2 texture-voices-imitation F9 |
| 899 | TX-9 | 152 events in 426,797 | 152 events in 427,025 (0.036% and 0.18 per thousand unchanged) | r2 texture-voices-imitation F9 |
| 909–910 | TX-11 | **2,422 chains** — length 2 ×2,091, 3 ×255, 4 ×69, 5 ×6 | **2,451 chains** — length 2 ×2,117, 3 ×255, 4 ×71, 5 ×7 (one of 6 or more, max 7 unchanged) | r2 texture-voices-imitation F11 |
| 923 | TX-1 | 1,803 reduced sections | 1,805 | r2 texture-voices-imitation F1 |
| 927 | TX-1 | 3-of-4 (343) | 3-of-4 (344) | r2 texture-voices-imitation F1 |
| 948 | TX-1 | (26,497 of 43,753) | (26,494 of 43,753) (60.6% unchanged) | r2 texture-voices-imitation F1 |
| 952 | TX-1 | 4 ×2,826, 8 ×2,330, 12 ×2,195, … 20 ×1,301, 24 ×1,256 | 4 ×2,829, 8 ×2,329, 12 ×2,198, … 20 ×1,303, 24 ×1,257 | r2 texture-voices-imitation F1 |
| 1026 | CL-1 (§10 item 1) | (91.8%) … (99.2%) | (92.0%) … (99.3%) | r2 cadence-and-line F1 |
| 1029 | CL-1 (§10 item 3) | plain **83.4%** | plain **83.6%** | r2 cadence-and-line F1 |
| 1075 | DR-14, RP-6 (§10 item 19) | Tactus syncope 4.3–7.1 | Tactus syncope 4.4–7.3 | §5's own 7.3 / 6.6 / 4.4; r2 dissonance-rhythm-sonority F14 |
| 1098 | RP-9 (§10 item 26) | strict blocks 25.4% | strict blocks 25.5% | `blocks.pl` |
| 1122 | TX-9 (§10 item 33) | 152 events in 426,797 | 152 events in 427,025 | r2 texture-voices-imitation F9 |
| 1144–1146 | PS-8, PS-24 (§10 item 38) | semibreve+ 61.2% … minims 74.8% … moving runs 0.8 … semibreve+ 47.5% | 61.3% … 74.9% … 0.7 … 47.6% | `positional_duration_mix.csv`; r2 position-in-span F24 |
| 1149 | PS-14 (§10 item 39) | sung 87.8% | sung 87.7% | r2 position-in-span F14; `preps.pl` 87.737% |
| 1150–1151 | PS-20, PS-22 (§10 item 40) | elision 53.4% … general pause 0.8% | 53.3% … 0.7% | r2 position-in-span F20, F22 |
| 1275 | RP-15 | The 56.4% §9 entry-participation figure | The 60.6% §9 entry-participation figure | r2 requote-and-prose F15 |
| 1298–1302 | PS-1, PS-2, RP-3 | The alternatives measured before the ruling, per movement: every detected cadence 93.8 … 31.8 … 13.2 … 23.5 … The 687 evaded arrivals | The alternatives the ruling chose between, per movement on today's data: every detected cadence 48.8 … 17.7 … 7.7 … 12.9 … The 16,633 evaded arrivals (medians 1 / 2 / 4 / 3 measures kept) **(wording)** | r2 position-in-span F1, F2, F18 |
| 1313 | PS-3 | 366 spans | 365 spans (3.7% unchanged) | r2 position-in-span F3 |
| 1336 | PS-4 | 70,319 of 658,506 | 70,321 of 658,506 (10.68% unchanged) | r2 position-in-span F4 |
| 1343 | PS-4 | (1,237 pairs) | (1,236 pairs) | r2 position-in-span F4 |
| 1374–1387 | PS-8 **(beyond the ledger: whole table re-cut)** | table 1 as printed (n of the old frame; dec 0 38.8/43.9/16.2; dec 1 49.9/20.1/2.60; dec 2 60091, 29.2, 1.2, 2.63; dec 3 61778, 27.6, 49.9; dec 4 46.8, 1.6; dec 5 74195, 50.2, 20.6; dec 6 66493, 28.6, 48.3, 21.7; dec 7 48.2; dec 8 67684, 2.0; dec 9 69487, 43.8, 3.43; q0-2 26401, 61.2, 28.9, 9.2, 0.7, 4.81; q2-4 18703, 8.4, 74.8, 10.0, 6.8; q4-8 59732, 47.5, 30.0, 20.5, 2.0; q8+ 520333) | every n and every cell from today's file: dec 0 38.9/44.0/16.1; dec 1 50.0/20.0/2.61; dec 2 60092, 29.3, 1.1, 2.64; dec 3 61779, 27.7, 50.0; dec 4 46.9, 1.5; dec 5 74198, 50.3, 20.5; dec 6 66495, 28.7, 48.4, 21.6; dec 7 48.3; dec 8 67685, 1.9; dec 9 69491, 43.9, 3.44; q0-2 26374, 61.3, 29.0, 9.1, 0.6, 4.82; q2-4 18623, 8.5, 74.9, 9.9, 6.7; q4-8 59611, 47.6, 30.1, 20.4, 1.9; q8+ 520561. Cells whose file value sits exactly on a rounding boundary (2.555, 2.595, 1.35, 22.95, 44.05) kept as printed. | `positional_duration_mix.csv` (written / All / included rows), which r2 position-in-span F7–F8 reproduces from notes.csv |
| 1391–1392 | PS-9, RP-4 | 2.52–2.61 … 3.49 … (3.06) | 2.54–2.64 … 3.44 … (3.05) (the "Decile 0 is also slow" claim left for PS-7) | table 1 as re-cut; r2 position-in-span F9 |
| 1395–1399 | PS-8 | 74.8% … 8.4% … 61.2% … 4.81 … 47.5% | 74.9% … 8.5% … 61.3% … 4.82 … 47.6% | table 1 as re-cut |
| 1401 | PS-8 | says 74.8% against 49.1% | says 74.9% against 49.1% | table 1 as re-cut |
| 1403 | PS-10 | 420 declamatory-opening movements | 315 | r2 position-in-span F10 |
| 1405–1406 | PS-11 | n=135,428; internal 17.6 → …; n=376,519; outer-bottom … 21.5 → 8.5 (n=111,191) | n=135,432; internal 17.5 → …; n=376,526; outer-bottom … 21.4 → 8.4 (n=111,192). 17.5 and 21.4 **(beyond the ledger)**: crotchet + quaver of today's file, 17.51 and 21.41 | r2 position-in-span F11; `positional_duration_mix.csv` |
| 1428 | PS-8 | (table 1: 74.8% minims there) | (table 1: 74.9% minims there) | table 1 as re-cut |
| 1450–1451 | PS-13 | cadential 17073 … body 8426 77.8% | cadential 17074 … body 8425 77.9% (77.9 **beyond the ledger**: the share beside the refreshed n, 77.852%) | r2 position-in-span F13; `preps.pl` |
| 1457 | PS-14 | 87.8% of suspension preparations | 87.7% | `preps.pl` 87.737% |
| 1463–1466 | PS-14 | gives 87.8% … within seven-tenths of a point … by roughly eight to one | gives 87.7% … within eight-tenths of a point … by roughly 7.4 to one **(wording)** | r2 position-in-span F14 (0.76; 87.74 / 11.88 = 7.4) |
| 1481–1485 | PS-15 | deciles 29.7, 19.3, 16.5, …, 11.0, 5.7, 8.8; buckets … 2–4 = 31.7%, … 8+ = 13.8% … 29.7% in the first tenth falling to 5.7–8.8% … (32.0% and 31.7%) | deciles 30.3, 19.3, 16.4, …, 10.9, 5.7, 8.7; buckets … 2–4 = 40.8%, … 8+ = 13.7% … 30.3% … 5.7–8.7% … (32.0% and 40.8%) | r2 position-in-span F15 |
| 1497–1498 | PS-16, RP-5 | imitative 24664 29.5 5.6 13.0 35.4 16.5; free 20633 44.3 7.9 11.7 26.2 9.8 | imitative 26490 29.6 5.8 13.0 35.1 16.5; free 18807 45.4 7.9 11.7 25.8 9.2 | `entries.pl` (= r2 position-in-span F16) |
| 1501–1502 | PS-16 | (imitative 6, free 4) | (imitative 6, free 2: half of free entries follow exactly a minim's rest) **(wording)** | `entries.pl`: free median 2 q, 50.006% ≤ 2 q; r2 position-in-span F16 |
| 1504 | PS-16, RP-5 | 48.4% … against 37.9% | 48.0% … against 37.5% | `entries.pl` 48.045 / 37.491 |
| 1506 | PS-17 (+ decile 1 **beyond the ledger**) | 18.1, 11.5, … 11.1, … | 18.1, 11.6, … 11.0, … (decile 1 = 4,983 / 43,077 = 11.57; decile 5 = 4,717 / 43,077 = 10.950 → 11.0; deciles 0 and 9 untouched, PS-7) | `entries.pl` |
| 1512 | PS-18 | evaded (n=16631) | evaded (n=16633) | r2 position-in-span F18 |
| 1514 | PS-20 | 53.4% | 53.3% | r2 position-in-span F20 |
| 1517 | PS-22 | GENERAL PAUSE 0.8% | 0.7% | r2 position-in-span F22 |
| 1523 | PS-20 | 53.4% of them | 53.3% of them | r2 position-in-span F20 |
| 1529–1530 | PS-20 | not to 53.4% … the 53.4% figure | not to 53.3% … the 53.3% figure | r2 position-in-span F20 |
| 1533 | PS-22 | 0.8% of resolved arrivals | 0.7% of resolved arrivals | r2 position-in-span F22 |
| 1562 | PS-24 | 20,756 episodes | 20,680 episodes | r2 position-in-span F24 |
| 1569 | PS-24 | 2-4=0.8 | 2-4=0.7 | r2 position-in-span F24 |
| 1573 | PS-24 | 0.8 per 100 notes in the 2–4 band | 0.7 per 100 notes | r2 position-in-span F24 |
| 1584–1586 | PS-14 | sung **87.8%** … within seven-tenths | sung **87.7%** … within eight-tenths **(wording)** | r2 position-in-span F14 |
| 1589–1591 | PS-8, PS-24 (§13.9) | 61.2% … minims 74.8%, episodes 0.8 … 47.5% | 61.3% … 74.9%, episodes 0.7 … 47.6% | table 1 as re-cut; r2 position-in-span F24 |
| 1595 | PS-20, PS-22 (§13.9) | **53.4%** … general pause **0.8%** | **53.3%** … **0.7%** | r2 position-in-span F20, F22 |
| 1630 | DR-8 | 10,485.8 quarters | 10,493.5 quarters | r2 dissonance-rhythm-sonority F8 |
| 1782 | SV-6 | 4 / 3 major 16,426 | 16,425 | r2 sonority-vocabulary F6 |
| 1783 | SV-6 | 3 / 3 minor 16,574 | 16,572 | r2 sonority-vocabulary F6 |
| 1787 | SV-6 | 7 / bare 5th 11,703 | 11,701 | r2 sonority-vocabulary F6 |
| 1788 | SV-6 | (none) 5,770 | 5,768 | r2 sonority-vocabulary F6 |
| 1791 | SV-6 | 8 / 6 minor 4,363 | 4,361 | r2 sonority-vocabulary F6 |
| 1938 | SV-7 | 32,023 … **42,588 tones** | 32,025 … **42,590 tones** | r2 sonority-vocabulary F7 |
| 1942 | SV-5 | **21,706 collapses** | **21,696 collapses** | r2 sonority-vocabulary F5 |
| 1945 | SV-5 | (147 such crossings) | (146 such crossings) | r2 sonority-vocabulary F5 |
| 1947 | SV-5 | 205,424 runs and 204,252 transitions … 220,101 and 218,917 raw | 205,432 … 204,259 … 220,109 and 218,924 raw | r2 sonority-vocabulary F5 |
| 1954 | SV-5 | major triad n 53,872 | 53,877 | r2 sonority-vocabulary F5 |
| 1955 | SV-5 | minor triad n 41,790 | 41,793 | r2 sonority-vocabulary F5 |
| 1956 | SV-5 | 3rd/6th maj n 20,588 | 20,589 | r2 sonority-vocabulary F5 |
| 1957 | SV-5 | 3rd/6th min n 18,982 | 18,983 | r2 sonority-vocabulary F5 |
| 1960 | SV-5 | unison/octave n 7,670 | 7,668 | r2 sonority-vocabulary F5 |
| 1973–1974 | SV-5 | n = 53,333 … Raw slices, n = 52,259 | n = 53,339 … Raw slices, n = 52,265 | r2 sonority-vocabulary F5 |
| 1999 | SV-5 | no key signature / 95 transitions | / 101 transitions | r2 sonority-vocabulary F5 |
| 2063 | MV-18 | absence counts 49 and 2,363 | absence counts 46 and 2,333 (the sentence already carried today's 9,178 fusae, so it is read as current) | r2 melodic-values stale block |
| 2076 | MV-11 | semiminims 270,647 of … 271,006 | semiminims 270,272 of … 270,388 (the ledger's 270,384 is a slip; round 2 and `flanks.pl` give 270,388) | r2 melodic-values stale block; `flanks.pl` |
| 2096–2098 | MV-2, MV-3 | Length 4 matches or beats length 3 in every position (outer-top 1,707 vs 1,715; internal 4,992 vs 4,983), length 6 beats 5 (2,015 vs 1,439 pooled) | Length 4 matches or beats length 3 in the outer-top and internal positions (outer-top 1,707 vs 1,707; internal 4,990 vs 4,967; not in the outer-bottom, 1,230 vs 1,320), length 6 beats 5 (2,008 vs 1,421 pooled) **(wording)** | r2 melodic-values F2 and stale block |
| 2101 | MV-4 | (560 runs against the internal voices' 3,002) | (536 runs against … 2,924) | r2 melodic-values stale block |
| 2110 | MV-5 | Minim spans (n = 1,095,288) | (n = 1,096,202) | r2 melodic-values stale block; `spans.pl` |
| 2115, 2117 | MV-6 **(beyond the ledger)** | H2 27.7%; A1A1 4.2% | H2 27.8%; A1A1 4.1% (27.757 / 4.146 in today's file) | `spans.pl` |
| 2120 | MV-6 | all other 0.4%, 23 patterns | all other 0.1%, 13 patterns | r2 melodic-values stale block; `spans.pl` (1,196 = 0.109%) |
| 2122–2126 | MV-7, MV-5 | occur 42 times in 1,095,288 spans — one in 26,000 … (73 occurrences) … once per 26,000 minims | occur 33 times in 1,096,202 spans — one in 33,000 … (12 occurrences) … once per 33,000 minims | r2 melodic-values stale block; `spans.pl` |
| 2128 | MV-5 | Semibreve spans (n = 548,086) | (n = 548,542) | r2 melodic-values stale block; `spans.pl` |
| 2136 | MV-9 | H2 = 50.6% … H2A2 38.3% | H2 = 50.7% … H2A2 40.0% (the tie-rule caveat left for a later ruling) | r2 melodic-values F9; `spans.pl` |
| 2177–2178 | MV-12 | 152,143 intervals at 15.2% leap … leaves 72,391 | 152,336 at 15.3% … 72,508 | r2 melodic-values stale block |
| 2182–2183 | MV-13 | fusa step 98.7–99.1% … 3.1% outer-bottom | 99.1–99.6% … 3.0% outer-bottom | r2 melodic-values stale block |
| 2192–2196 | MV-15 | fusa 46 / 63.0 / 50.0 / 32.6; semiminim 4,416 / 89.8 / 82.1 / 75.8; minim 38,744; semibreve 10,831 / 72.8; breve+ 614 / 73.6 / 19.7 / 13.4 | fusa 43 / 60.5 / 46.5 / 27.9; semiminim 4,365 / 90.1 / 82.5 / 76.3; minim 38,783; semibreve 10,845 / 72.7; breve+ 615 / 73.7 / 19.8 / 13.5. Semiminim 90.1 not 90.2: 3,935 / 4,365 = 90.149%. 72.7 and 73.7 **(beyond the ledger)**: the file's 72.74 and 73.66 | `leap_recovery_by_value.csv` "all" rows; `recovery.pl`; r2 melodic-values stale block |
| 2199–2200 | MV-15 | opposite step 75.8% … by step only 19.7% | 76.3% … 19.8% | as above |
| 2202 | MV-15 | The fusa row is 46 events | 43 events | as above |
| 2213–2215 | MV-16 | semiminim 355 / 1.46; minim 2,799; semibreve 19.42 | 350 / 1.44; 2,804; 19.39 (the rates' denominators moved; breve+ 33 / 16.18 and the 13× and one-seventh remarks still hold) | r2 melodic-values stale block; `reps.pl` |
| 2230–2231 | MV-18 | 49 in 624,804 intervals (0.008%) … 24 fourths, 21 fifths, 4 octaves | 46 (0.007%) … 23 fourths, 20 fifths, 3 octaves | r2 melodic-values stale block |
| 2232 | MV-18 | 43 of the 49 | 43 of the 46 | r2 melodic-values stale block |
| 2235 | MV-19 | Three of the 49 are in Sicut cervus. | None of the 46 is in Sicut cervus. **(wording)** | r2 melodic-values F19 |
| 2236–2239 | MV-18 | 2,363 (0.38%) … 1,765 fifths, 588 octaves … 1,403 of the 2,363 … 607 | 2,333 (0.37%) … 1,740 fifths, 583 octaves … 1,402 of the 2,333 … 603 | r2 melodic-values stale block |
| 2245 | MV-18 | (5ths/8ves at 0.38% | 0.37% | r2 melodic-values stale block |
| 2258 | MV-15 | (n=46) | (n=43) | r2 melodic-values stale block |
| 2282 | MV-20 | run count 54,442 | run count 54,444 | r2 melodic-values F20; `reps.pl` |
| 2296 | MV-21 | breve+ 1,138 | 1,139 (row shares unchanged at print) | r2 melodic-values F21; `reps.pl` |
| 2314 | MV-24 | semiminim 7,537 / minim 2,906 / fusa 1,225 | 7,556 / 2,907 / 1,205 | r2 melodic-values stale block; `reps.pl` |
| 2379 | VC-2 | (5,669 episodes | (5,671 episodes (23.8% unchanged) | r2 voice-crossing F2 |
| 2402–2403 | VC-3 | re-entry 8,326, upper-moves 4,231 … rest 8,572 … upper-yields 3,345 | 8,325, 4,232 … 8,571 … 3,346 | r2 voice-crossing F3 |

## Not applied, and why

- **SV-5, the old G row 21,705** (C 1985): the sentence is history ("its 21,705 transitions were
  two modes averaged" describes the superseded by-final table as it was published). Today's frame
  would give 21,711. Left under the brief's history rule; the other fourteen SV-5 counts are refreshed.
- **Tolerant blocks 13,635** (C 789–790): round 2 (texture F2) found 13,644 today, but the ledger row
  TX-2 is REFUTED and the brief puts refuted rows out of scope. Left.
- **§16.10 body 65.6% of runs** (C 2299): 65.67% in today's file under its own station rule; the
  ledger row MV-22 is UNDECIDED (the tie-break). Left.
- **§13.3 table 2 (tactus syncope by position)**, not in the ledger: today's file gives written
  deciles 7.58 … 5.70 and the 2–4 bucket 8.21 against the printed 7.5 … 5.6 and 8.3; the 8.3 is also
  quoted in §10 item 38 and §13.3's prose. Left: no audit finding names it.
- **§16.3 "three-attack patterns ~6.4%"** (C 2130): today's four patterns sum to 6.32%; 6.4 is
  the sum of the rounded cells, not a stale value. Left.
- **§13.7 table 6 second cell 3.61** (C 1547; today 3.603) is PS-23, a non-staleness finding. Left.

## Added by the lead session after review (same ruling; figures the editor found stale but no ledger row named)

| line (approx.) | ledger ID | old | new | source |
|---|---|---|---|---|
| 1416 | none (§13.3 table 2) | written decile 0 7.5 / decile 9 5.6 / bucket 2–4 8.3 | 7.6 / 5.7 / 8.2 | positional_duration_mix.csv (7.58, 5.70, 8.21) |
| 1418 | none (§13.3 table 2) | tie-merged decile 0 11.8 | 11.9 | positional_duration_mix.csv (11.92) |
| 1424 | none (§13.3 prose) | 2–4 quarters at 8.3 | 8.2 | as above |
| 1145 | none (§10 item 38) | syncope 8.3 | 8.2 | as above |
| 789 | TX-2 (count only; the definition was refuted as a defect) | 13,635 tolerant blocks | 13,644 | round2/texture-voices-imitation.md (rule reproducing 46.62 / 41.37 / 14 exactly) |
| 2299 | MV-22 (share only; the tie rule stays an open question) | body 65.6% of runs | 65.7% | repetition_runs.csv Station column (65.67%) |

## C. Cross-quotes between the corpus document (C) and the tension document (T)

| # | quoting line | quoted value | source line | source value | verdict |
|---|---|---|---|---|---|
| 1 | T 41, 134 | **297,556** slices | C 143; C 627–634 (§6.1 slice column sums to 297,565) | **297,565** | **DIFFERS** — T 64 says the 2026-10-24 re-run moved slices 297,565 → 297,556; C 100 says the same re-run "left every count … unchanged" and C still prints 297,565. Both tools build slices from the same linked source (T 129–130), so one of the two documents is out of date on this count |
| 2 | T 174–179 | class shares 58.2 / 18.5 / 14.6 / 4.9 / 3.0 / 0.9 | C 629–634 | identical | AGREES |
| 3 | T 182 | diminished 3.76% of triad time | C 637, 1625 | 3.8% | AGREES (rounding) |
| 4 | T 211–215 | 99,146 / 81,763 / 67,560 / 37,708 / 10,332 | C 820 | identical; sum 296,509 = T 217 | AGREES |
| 5 | T 222–223 | 9,806 completed; 16,725 evaded; 63.0% | C 151–153, 221 | identical | AGREES |
| 6 | T 249, 475 | **7,056 spans**, median **28 quarters** (three and a half bars) | C 252–253 (median 32, n 8,530); C 1300 (9,804 spans, median 32) | 32 quarters = four bars | not a mismatch (T restricts to spans 4–64 quarters apart, which truncates the tail), but the two documents give a reader two medians for "the inter-cadence span" with no cross-reference |
| 7 | T 296, 302 | 28.4 per 100 minims = 14.2 per 100 quarters | — | 28.4 / 2 = 14.2 | AGREES |
| 8 | T 342–353 | event counts 56,995 / 659 / 36,191 / 32,025 / 53,241 / 323 / 30,023 / 7,944 / 460 / 1,543 / 2,279 / 1,501 | C 532–543 | identical, all twelve | AGREES |
| 9 | T 364, 517 | **7,700** blocks with a full two-semibreve window | C 793, 803 | **7,751** | **DIFFERS (MINOR)** — same words, 51 blocks apart, no reason given in either document |
| 10 | T 372–373 | chordal block **25.5%** of time, flow 74.5% | C 772, 1094 | **25.4%** | **DIFFERS at printed precision** — T 68 says the re-run moved it 25.4 → 25.5; C 100 says no headline moved |
| 11 | T 374–375 | semibreve minimum 41.7% | C 779–780 | 41.7% | AGREES |
| 12 | T 357–361 | block = a breve, settled 2026-08-16, ISS-164 | C 774–782 | identical | AGREES |
| 13 | T 499 | "**67.8%** of movements begin with a single voice sounding" | T 503 | "the true **68.7%**" | **DIFFERS** — the tension document contradicts itself four lines apart (digits transposed in one of them). C 836 gives 72.9% on a single pitch class, a different quantity |
| 14 | T 500 | first complete triad median 16 quarters (8 minims, two bars) | C 838 | 16 | AGREES |
| 15 | T 570, 616 | diminished first-inversion share of diminished time **90.2%** | C 1630, 734 | **90.3%** (ISSUES item 14 corrected C's 90.2 → 90.3 on 2026-08-16) | **DIFFERS (MINOR)** — the correction reached §14.1 and §6.3 but not the tension document |
| 16 | T 574–575 | augmented-fourth voicing 61.4%, expands 16% | C 1655, 1687 | identical | AGREES |
| 17 | T 521 | matches the attack-density switch of C §7.2 | C 802–805 | consistent | AGREES |
| 18 | C 1869 | "§7.5 and T10" for the staggered opening | T 497–505 | consistent | AGREES |
| 19 | T 10–11 | "1,319 movements against the 37 … a factor of 18.9" | C 37, 41, 52; T 62 | 1,319 / 37 = 35.6; 18.9 holds only by NOTE count (670,523 against about 35,500: 34,325 dropped + the motet's ~1,140 = 0.17%) | LOOSE — the sentence pairs a movement count with a note ratio; C 37 has the same "18.9 times" |

## D. Prose arithmetic in the corpus document

Columns: `# | line | claim as printed | my arithmetic from the figures in the same passage | verdict`.

| # | line | claim | arithmetic | verdict |
|---|---|---|---|---|
| 1 | 41, 123 | 1,319 movements; 6,309 voices | 499+477+215+75+47+5+1 = 1,319; 4·499+5·477+6·215+3·75+8·47+7·5+2·1 = 6,309 | holds |
| 2 | 120–122 | meters 1,204 + 114 + 1 | = 1,319 | holds |
| 3 | 20 vs 29 | "That single round found **nine** defects" … "The technique that found **all seven**" | nine ≠ seven | **STALE** — line 29 was written at seven; ISSUES 5284 has the same stale "all seven" after listing nine |
| 4 | 37 | "a corpus 18.9 times the size" | by movements 35.6×; by notes ≈ 18.9× (see C-19) | LOOSE — true of notes, never said so |
| 5 | 52 | 36 MIDI movements dropped + 1 kept | = 37 | holds |
| 6 | 103 | fusa census 9,178 = 1.4% (1.37% at 2136) | 9,178 / 670,523 = 1.369% | holds |
| 7 | 136–137 | 20 of 9,806 = 0.2% | 0.204% | holds |
| 8 | 143 | 297,565 slices | §6.1 slice column: 157,152+73,959+42,192+14,655+5,770+3,837 = 297,565 | holds internally (but see C-1) |
| 9 | 269, 283 | "only **53** of 1,319 movements have a rank-6 voice" | movements with ≥ 7 voices by the §1.2 census (line 123): 47 + 5 = **52** | **DIFFERS by one** (MINOR) |
| 10 | 279, 386, 435 | outer-top: 1,319 voices, median span 12, 9,121 phrases | consistent across §3.0, §3.4, §3.5 | holds |
| 11 | 294 | 18.4% vs 27.6% fourths-and-fifths | 9.0+9.4 = 18.4; 14.8+12.8 = 27.6 | holds |
| 12 | 302 | 670,523 − 45,719 = 624,804 | correct | holds |
| 13 | 307 | interval row sums to 100 | 11.5+67.4+10.9+5.3+4.0+0.15+0.85 = 100.1 | holds |
| 14 | 313–315 | position rows; n sum | rows 100.0 / 100.0 / 99.9; 136,642+377,115+111,047 = 624,804 | holds |
| 15 | 318–319 | 5.2 / 8.1 / 18.4 | 3.6+1.6; 4.9+3.2; 9.0+9.4 | holds |
| 16 | 324–325 | six events = 0.001% | 1+3+2 = 6; 6 / 624,804 = 0.00096% | holds |
| 17 | 327–329 | 2.6× ; 99.1% | 3,862/1,463 = 2.64; 814/821 = 99.15% | holds |
| 18 | 331 | 47.2/52.8; 54.1/45.9 | each pair sums to 100 | holds |
| 19 | 335–343 | n = 54,651; by size 29,061 + 19,632 + 821 + 5,076 | sum 54,590; the 61 missing = M6 55 + 7ths 3 + beyond-octave 2 + tritone 1 (lines 324–330) = 61 exactly | holds |
| 20 | 350 | 3,788 = 0.61% | 3,788 / 624,804 = 0.606% | holds |
| 21 | 354 | once 57.6, twice 25.1, three+ 17.3; at most twice 82.7 | 100.0; 57.6+25.1 = 82.7 | holds |
| 22 | 362 | peak approach: step 46.9, phrase-initial 22.1, leap 18.1 | sums to 87.1 — 12.9% (repeated note) unlisted | incomplete list, not an error |
| 23 | 365 | higher 33.5 / same 34.5 / lower 31.9 (n 7,803) | 99.9; 9,121 − 1,319 = 7,802 | holds |
| 24 | 370 vs 384–388 | all-voice phrase-final step 65.3% / down 34.5% / repeat 9.0% | phrase-weighted from the §3.4 rows: 65.7 / 34.8 / 8.8 (universe 45,026 phrases of ≥ 4 notes vs §1's 45,719) | DEFINITION-DEPENDENT, within 0.4 pt |
| 25 | 384–388 | phrases 9,121 + 26,537 + 9,368; final columns | = 45,026 (line 393); rows 100 / 100 / 100 | holds |
| 26 | 407 | 7,836 lost phrases | 26,537 − 18,701 = 7,836 | holds |
| 27 | 413–415 | "about four points" of peak uniqueness | 57.6 − 53.8 = 3.8 | holds |
| 28 | 433–437 | voices 1,319 + 3,671 + 1,319 | = 6,309 | holds |
| 29 | 439 | "a 9th to a 10th — median 14 … the top 12" | 12 semitones is an octave, 14 a major 9th, a 10th is 15–16 | LOOSE wording (also §10 item 13) |
| 30 | 644, 658–659 | 300 Mixolydian + 202 Dorian G-finals | table: G ×300, G+1♭ ×202 | holds |
| 31 | 657–665 | mode census | 202+158 = 360; 300+46 = 346; 154+69 = 223; 164+10 = 174; 116+1 = 117; 94; 3+1 = 4; 1 → total 1,319; Lydian fourth-largest | holds |
| 32 | 669–674 | 12.9 per Mass; inflation 8.97 / 4.45 / 2.42; ~146 | 1,319/102 = 12.9; 1 + 11.9·0.668 = 8.95, 1 + 11.9·0.289 = 4.44, 1 + 11.9·0.119 = 2.42; 1,313/8.97 = 146 | holds |
| 33 | 672, 701–704 | "1,313 classified movements"; family table 613 + 700 | six modes by census = 1,314; Lydian+Mixolydian+Ionian = 174+346+94 = **614**, not 613; Dorian+Phrygian+Aeolian = 700 | DIFFERS by one — the family row uses the major-share population (Lydian 173, footnote (a)) without saying so; footnote missing from the family table |
| 34 | 706 | 20.7-point gap; "about fifteen standard errors" | 71.2 − 50.5 = 20.7; 20.7/1.4 = 14.8 — but the error of a DIFFERENCE of two ±1.4 means is ≈ 2.0, giving about ten | LOOSE — arithmetic matches the words, the statistics would say ten |
| 35 | 707–708 | inside-family spread 2–3 points, errors 1.8–3.5 | major 72.7/70.8/69.7 → 3.0; minor 51.4/50.9/48.7 → 2.7; SEs 1.8 … 3.5 | holds |
| 36 | 719–720 | Phrygian 63.7 is 4.7 above the next, ≈ 1.7 SE | 63.7 − 59.0 = 4.7; 4.7/2.8 = 1.7 | holds |
| 37 | 721–722 | root motion 45.7–49.4, extremes ≈ 1.7 SE | 3.7 / √(1.1²+1.9²) = 1.7 | holds |
| 38 | 771–772 | 72,479 runs at 58.2%; 9,015 blocks, ~7 per movement | 9,015 / 1,319 = 6.8 | holds |
| 39 | 790 | "roughly a fifth" interrupted chordal time | 46.6 − 25.4 = 21.2 | holds |
| 40 | 796–797 vs 804–805 | switch deltas "+0.50 going in, −0.50 coming out; attack density −0.50 in, +0.78 out" | table: simultaneity 2.31→2.85 = **+0.54**, 2.85→2.30 = **−0.55**; attack density 2.59→2.01 = **−0.58**, 2.01→2.79 = **+0.78** | **DIFFERS (MINOR)** — +0.78 is read off the table exactly, −0.50 is not (−0.58); the ±0.50 reads as a rounded 0.54/0.55 |
| 41 | 807–808 | 60.7 vs 41.5 | table line 798 | holds |
| 42 | 820 | n row sum | 296,509 (= T 217) | holds |
| 43 | 827 | 695 of 9,015 = 7.7% | 7.71% | holds |
| 44 | 831 | 61.5 + 33.7 + 4.8 | = 100.0 | holds |
| 45 | 836–837 | 962 (72.9%), 271 (20.5%), 60, 26 | 962/1,319 = 72.9; 271/1,319 = 20.5; sum 1,319 | holds |
| 46 | 845–847 | 85.2 + 14.8; "double rate" | 100; 10.1 vs 3.4–4.9 = 2.1–3.0× | holds |
| 47 | 890–892 | 63.3% oblique; both-moved row | 1 − 426,797/1,162,935 = 63.3%; 56.5+32.7+6.6+1.9+2.3 = 100 | holds |
| 48 | 895–896 | 152 = 0.036%; 0.18 per thousand each | 152/426,797 = 0.0356%; 76/426,797 = 0.178‰ | holds |
| 49 | 905–906 | chains 2,422 | 2,091+255+69+6+1 = 2,422 | holds |
| 50 | 918–919 | 80.8 + 11.7 + 7.6 | = 100.1 | holds |
| 51 | 919 vs 930 | median 20 quarters … "median five bars" | 20 / 8 = **2.5 bars** of 4/2 (five bars of the old 4/4 transcription) | **DIFFERS (MATERIAL)** — quoted into §10 item 34 (line 1122) and P 201 |
| 52 | 921–923 | "the low voices rest most and the inner alto least" | bass 1,022, tenor 1,018, cant 549, calto 429, barit 62 | holds as an ordering of the four common names |
| 53 | 944–945 | 26,497 / 43,753 = 60.6%; "adds four points" | 60.56%; 60.6 − 56.4 = 4.2 | holds |
| 54 | 951 | 37.3 + 24.7 + 23.7 + 14.3 | = 100.0 | holds |
| 55 | 955 | 1,749 + 1,935 + 3,646 | = 7,330 | holds |
| 56 | 971 | 362 of 7,330 = 4.9% | 4.94% | holds |
| 57 | 975–977 | 32/3,313 = 1.0%, 138/2,577 = 5.4%, 192/1,440 = 13.3%; new 3,281 → 2,439 → 1,248 | 0.97 / 5.36 / 13.3; points sum 7,330; repeats sum 362; new = points − repeats in every tercile | holds |
| 58 | 979 | 19 of 1,296 = 1.5% | 1.47% | holds |
| 59 | 991–992 | head intervals; 64.4% steps | row sums 100.0; 42.4+22.0 = 64.4 | holds |
| 60 | 995–997 | direction counts vs the row shares | fourths 2,149/43,075 = 5.0; octaves 175 = 0.4; m6 35 = 0.1; M3 1,659 = 3.9; fifths 1,308 = 3.0 | holds |
| 61 | 998–1001 | opening gesture row; "rising fourth 6.1% (354 of 445 upward, 79.6%)" | row sums 100.1; 354/445 = 79.6%; **445/7,330 = 6.1% is ALL fourths — the rising ones are 4.8%** | label slightly off (MINOR) |
| 62 | 1002–1003 | 39.5 + 27.4 = 66.9 | correct | holds |
| 63 | 1007–1008 | contour 67.5 + 26.4 + 6.0; first move 37.5 + 30.8 + 31.8 | 99.9; 100.1; repeat 31.8 = line 998's 31.8 | holds |
| 64 | 1294–1297 | "the alternatives measured before the ruling, per movement: … suspension, not evaded **13.2** … The **687** evaded arrivals are still measured, in their own row of table 5" | line 1300: 7.7 spans per movement; **table 5 (line 1507): evaded n = 16,631**; §2.7: 16,725 | **STALE (MATERIAL)** — the whole passage is the 37-movement corpus's; 687 contradicts the table it points at by a factor of 24 |
| 65 | 1300–1301 | 9,804 spans / 1,276 movements = 7.7; 1,276 + 43 = 1,319 | 7.68; 1,319 | holds (and 9,804 − 1,276 = 8,528 ≈ §2.9's n 8,530) |
| 66 | 1303 | 9.3% after the last arrival | = §15.3 line 1854's 9.3% | holds |
| 67 | 1309–1310 | 366 spans = 3.7% | 366 / 9,804 = 3.73% | holds |
| 68 | 1332 | 70,319 / 658,506 = 10.68% | 10.68% | holds |
| 69 | 1339–1340 | 1.76% (1,237 pairs) | 1,237 / 70,319 = 1.76% | holds |
| 70 | 1343–1346 | 1.5% (1,032); 1,020 = 3.8% of 26,519 | 1.47%; 3.85% | holds |
| 71 | 1369–1383 | Table 1: every row sums to 100; bucket n | rows 99.9–100.1; 26,401+18,703+59,732+520,333 = 625,169 (= line 1364); deciles sum 623,138 (= the by-position n at 1400–1402) | holds |
| 72 | 1387–1389 vs table | "Mean duration sits at **2.52–2.61** through deciles 1–8 and rises to **3.49** in the final tenth. Decile 0 is also slow (**3.06**)" | table 1370–1379: deciles 1–8 run **2.54–2.63**; decile 9 **3.43**; decile 0 **3.05** | **DIFFERS (MINOR)** — the prose beside the re-cut table still describes the pre-repair table (ISSUES item 15 re-cut the table, not these three numbers) |
| 73 | 1391–1394 | 74.8 vs 49.1; 28.7 → 8.4; 61.2; 4.81; 47.5 | all in the table | holds |
| 74 | 1412, 1429 | decile view "nearly flat (5.4–8.0)" | min 5.4, max 8.0 | holds |
| 75 | 1420–1421 | 15.1 vs 5.7 "a factor of 2.6" | 2.65 | holds |
| 76 | 1444–1450 | Table 3 rows and n | every row 100.0 ±0.1; 17,073+8,426 = 25,499; 8,056+15,900+1,543 = 25,499 | holds |
| 77 | 1453–1457 | 87.8 / 11.9 combined; written 89.3 vs 10.3; "1.5 points"; 26,519 | 73.2+16.1 = 89.3; 89.3 − 87.8 = 1.5; 25,499 + 1,020 = 26,519 | holds (implies about half the 1,020 recovered preparations are rest-entered, which the text does not say) |
| 78 | 1459–1462 | "seven-tenths of a point"; "21 times the data"; "roughly eight to one" | 88.5 − 87.8 = 0.7; 26,519/1,269 = 20.9; 87.8/11.9 = **7.4** | "eight to one" is loose (seven to one on the combined row; 8.7 on the written row) |
| 79 | 1464–1468 | 88.5 / 90.9; 69–74; three times; a quarter; 1,543 of 25,499 | 71.0+17.5; 77.8+13.1; 69.0–74.2; 24.6/7.8 = 3.2; 5.2/19.8 = 0.26 | holds |
| 80 | 1477–1480 | rest-entered deciles 29.7 → 5.7–8.8 | matches the list | holds |
| 81 | 1490–1494 | Table 4 rows and n | rows 100.0 / 100.0 / 99.9; 24,664 + 20,633 = 45,297 | holds internally |
| 82 | 1492 vs 944 | Table 4: **24,664 imitative** entries of 45,297 | §9: **26,497 imitative of 43,753** at the restored eight-bar window; **24,664 / 43,753 = 56.37% — the four-bar-window figure §9 line 945 names (56.4%)** | **suspected STALE table** — the imitative count fell while the entry base rose, and it reproduces the pre-ISS-164 window to a tenth of a point |
| 83 | 1499–1500 | 48.4% vs 37.9% follow a breve or more | 13.0+35.4; 11.7+26.2 | holds |
| 84 | 1501 | decile shares | sum 100.0 | holds |
| 85 | 1507 vs 221 | Table 5 evaded n **16,631** | §2.7 / §4.0.1 evaded **16,725** | unexplained 94-event difference (no reason stated) — MINOR |
| 86 | 1517–1526 | 53.4 / 72.0; "three quarters within a bar; about half within half a bar" | from the table | holds |
| 87 | 1542, 1545 | "climbing **monotonically** from 3.62 to 4.06" | 3.62, **3.61**, 3.65 … — the second decile dips | wrong word (trivial) |
| 88 | 1563–1569 | runs 0.8 and 1.0 vs 3.4, "a drop of about three quarters"; deciles "flat at 2.8–3.7" | 1 − 0.8/3.4 = 76%; 1 − 1.0/3.4 = 71%; min 2.8 max 3.7 (excluding the 1.8 last tenth) | holds |
| 89 | 1441 | "(§1 caveat **4**)" | §1 has three caveats (lines 129–139) | dangling reference (the old document had four) |
| 90 | 1271 | "The **56.4%** §9 entry-participation figure" | §9 line 944: 60.6% (56.4% is the retired four-bar figure) | **STALE** quote in §12 |
| 91 | 540 vs 1933, 2524 | escape 1,501 (§4, T 353) vs 1,502 (§15.6, §18.1, P 241) | differ by one | internal inconsistency, no reason given |
| 92 | 535 vs 1933 | passing 32,025 (§4, T 345) vs 32,023 (§15.6 removal table; P 244) | differ by two; §15.6's total 42,588 = 32,023+7,944+1,502+659+460 | internal inconsistency, no reason given |
| 93 | 539 vs 2528 | other-struck 1,543 (§4) vs 1,542 (§18.1) | differ by one | internal inconsistency |
| 94 | 2277, 2282, 2285–2291 | repetition runs: "run count **54,442** … reproduced exactly"; "**54,444** runs"; class rows 3+12,513+34,846+5,943+1,138 = **54,443** | three different totals within nine lines | DIFFERS (trivial) |
| 95 | 2531–2534 | 233,100 entries, absorbs 15,461, "leaving 202,178" | 233,100 − 15,461 = 217,639; 233,100 − 2·15,461 = 202,178 — holds only if each absorption also merges the two flanking entries | holds under a reading the sentence does not state |
| 96 | 2574–2577 | change points: quarters 1 and 5 = 23.8 + 22.7; "as beat classes: strong 45.7%" | 46.5 ≠ 45.7; weak 15.0+14.5 = 29.5 ≠ 30.3 | DEFINITION-DEPENDENT — presumably the 3/2 movements; unexplained |

Also checked and found to hold (not tabulated row by row): §2.1–§2.9's counts and shares (every table
sums to its total and every percentage recomputes to the printed decimal, including 967/1,276 = 75.8%
against 28/37 = 75.7%); §4's twelve kinds summing to 223,184 and the by-position ornament rates
(9,851/145,872 = 6.75, 28,426/404,073 = 7.03, 3,851/120,578 = 3.19; the three note counts sum to
670,523); §6.3/§14.1's 5,539/6,417 = 86.3% and 9,469/10,486 = 90.3%; §14.3–§14.5's row sums;
§15.1's seventeen shares summing to 87.66 and 17 + 39 + 192 = 248; §15.3's station shares summing
to 100 and its "twelvefold / twentyfold / three fifths / twice / thirteenfold"; §15.6's row
arithmetic ("every row but one ≥ 32%", unison 24.9%, bare 5th 44.7%, dim 55.0%) and mode n summing
to 53,333; §16's checksums (624,804; 54,651; 3,788; 9,178 = 1.37%), run-length and span arithmetic,
and the absence inventory (24+21+4 = 49 = 0.008%; 1,765+588+9+1 = 2,363 = 0.38%); §17's entry/exit
counts (both sum to 23,855); §18's deletion, substitution and exception sums; and in the tension
document the above-ceiling split (53.7% on the crotchet from the §2.2 table), the T6 residuals, the
§4(c) table and the band rows.

## E. Stale text and captions noticed (both heuristics documents)

Each is carried to the Findings; listed here by place.

- C 29 "all seven" against C 20 "nine" (and ISSUES 5284 the same).
- C 930 "median five bars" against C 919 "median 20 quarters"; copied to C 1122 and P 201.
- C 1294–1297: a paragraph of 37-movement figures ("13.2 per movement", "687 evaded arrivals") standing
  in front of a table that says 16,631.
- C 1387–1389: three decile means that are not in the table two lines above them.
- C 1492 (Table 4): the imitative row matches the retired four-bar window.
- C 1271: "the 56.4% §9 figure" where §9 says 60.6%.
- C 1441: "§1 caveat 4" — there are three.
- C 1545: "monotonically" over a series that dips once.
- C 1070–1071 (§10 item 19): "4.3–7.1" where §5 says 4.4–7.3.
- C 1051–1052 (§10 item 11) and 1132–1133 (item 36): wording firmer than the figures (45.9%; major thirds only).
- C 100 "every count … unchanged" against T 64 and T 68 (slices and block share moved).
- T 499 vs T 503: 67.8% / 68.7% for the same quantity.
- T 547: "of the 3.8% of all **sounding** time that is triad-above-ceiling" — the four shares listed
  beside it sum to 2.22 points; 3.8% is the share of TRIAD time (T 181, C 1625: 3.8% of triad time =
  2.2% of sounding time). Denominator misnamed.
- T 570, 616: 90.2% where the corpus document was corrected to 90.3%.
- H §6–§8: the stale rows in table B2 (nine figures in §6, seven in §7, three in §8).
- Captions: none of the tables in C or T misdescribes its contents as far as a reading can tell;
  the one caption defect the card recorded (§15.1) is fixed. Table 4's heading ("Every phrase
  entry") is right; it is the imitative/free split under it that looks stale (D-82).


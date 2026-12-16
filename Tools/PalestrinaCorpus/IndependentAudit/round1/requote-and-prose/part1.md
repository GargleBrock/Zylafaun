# Independent audit, round 1 — `requote-and-prose` (2026-10-24)

**Kind of audit:** a READING audit. Every number quoted in one place was compared with the number
where it was measured; prose arithmetic was recomputed by hand from the figures printed in the same
passage. No CSV was opened and no analyzer source or report was read. The only "recomputation" is
the hand arithmetic shown in the tables.

**Documents read in full** (all under `Design, etc\`): `PALESTRINA_CORPUS_HEURISTICS.md` (2,637
lines, "C" below), `PALESTRINA_TENSION_HEURISTICS.md` (654 lines, "T"),
`PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md` (343 lines, "P"),
`PALESTRINA_STYLE_IMPLEMENTATION_HANDOFF.md` (345 lines, "H"); `ISSUES.md` lines 5228–5350 (the
ISS-166 card) plus one grep for the ISS-163 header (line 3350).

**Scripts written:** none. Nothing here needed code.

**Verdict words.** AGREES = the quoted figure is identical to the source figure. DIFFERS = it is
not; MATERIAL / MINOR says whether a reader would conclude something different. STALE = the text
carries a figure the document itself has since replaced. LOOSE = qualitative wording that the
figure beside it does not quite support.

**Totals.** §10 constraint list: 160 figures checked, 2 DIFFERS (items 19 and 34), 3 LOOSE (items
11, 27, 36). Parameterization plan: 118 figures checked, 3 DIFFERS/STALE (lines 74, 137, 201)
plus 2 LOOSE (lines 200, 337). Implementation handoff: 61 figures checked, 27 STALE (old-corpus
figures stated as current, concentrated in §6, §7 and §8). Corpus ↔ tension cross-quotes: 34
checked, 4 DIFFERS. Prose arithmetic: 96 checks, 10 do not hold as written. Earlier defects: 17
checked, 15 fixed as the card says, 2 fixed in the table but not in the text that quotes it.

---

## A. §10, the 40-item constraint list, item by item

Columns: `# | quoting line (C) | quoted value | source line (C) | source value | verdict`. A row
may hold several figures of one sentence; the figure count is in the Totals above.

| # | quoting line | quoted value | source line | source value | verdict |
|---|---|---|---|---|---|
| 1 | 1021 | strong-minim strike 96.6% | 178–179 | 9,473 of 9,806 = 96.6% | AGREES |
| 2 | 1022 | one minim long 91.8% | 180 | 91.8% | AGREES |
| 3 | 1022 | arrival on next strong minim 99.2% | 181 | 99.2% | AGREES |
| 4 | 1023 | subsemitonium 81.8% | 169 | 6,583 = 81.8% | AGREES |
| 5 | 1024 | phrygian 14.5% | 170 | 1,168 = 14.5% | AGREES |
| 6 | 1024 | whole-tone 3.7% | 171 | 300 = 3.7% | AGREES |
| 7 | 1025 | plain resolution 83.4% | 185 | 83.4% | AGREES |
| 8 | 1025 | lower-neighbour ~13% | 188 | ~13% | AGREES |
| 9 | 1025–1026 | 14 commonest figures cover 98.2% | 189 | 14 / 98.2% | AGREES |
| 10 | 1027 | bassizans 59.3% | 197 | 59.3% | AGREES |
| 11 | 1028 | steps up to the 6th degree 20.3% | 197 | 20.3% | AGREES |
| 12 | 1028 | enters from rest 9.7% | 199 | 9.7% | AGREES |
| 13 | 1029 | steps down 4.3% | 199 | 4.3% | AGREES |
| 14 | 1029 | kernel voice lowest 47.1% | 194 | 4,620 of 9,806 = 47.1% | AGREES |
| 15 | 1032, 1033 | evasion 0.63 | 221 | 63.0% | AGREES |
| 16 | 1034 | degree plan 42.4 / 23.2 / 15.7 | 237 | 42.4 / 23.2 / 15.7 | AGREES |
| 17 | 1036 | spacing median 4 bars (32 q) | 252 | median 32 quarters (four 4/2 bars) | AGREES |
| 18 | 1036 | 2.0 per 100 quarters | 253 | 2.0 | AGREES |
| 19 | 1037 | same degree 31.6% | 254 | 31.6% | AGREES |
| 20 | 1040–1041 | step 67.4, repeat 11.5, 3rd 10.9, 4th 5.3, 5th 4.0, 8ve 0.85 | 307 | identical | AGREES |
| 21 | 1041–1042 | 4ths+5ths 5.2 / 8.1 / 18.4 | 318–319 | 5.2 / 8.1 / 18.4 (and table 313–315: 3.6+1.6, 4.9+3.2, 9.0+9.4) | AGREES |
| 22 | 1042–1043 | step 72.3 / 67.7 / 60.3 | 313–315, 319 | identical | AGREES |
| 23 | 1043 | old "rank 6: 27.6%" | 294, 320 | 27.6% (14.8 + 12.8) | AGREES |
| 24 | 1045 | tritones/sevenths: 4 events in 624,804 | 324–325 | 1 tritone + 3 sevenths (= 4); §3.1's "six" adds 2 beyond-octave leaps | AGREES |
| 25 | 1045–1046 | minor sixths ascend 99.1% | 328–329 | 814 up / 7 down = 99.1% | AGREES |
| 26 | 1046 | major 6th ≈ never | 330 | 54 up, 1 down (55 of 624,804 = 0.009%) | AGREES (loose but fair) |
| 27 | 1046 | octave ascent 2.6:1 | 327 | 3,862 / 1,463 = 2.64 | AGREES |
| 28 | 1047 | opposite direction 76.4% | 335 | 76.4% | AGREES |
| 29 | 1048 | opposite step after m6 70.4%, octave 58.8%, 5th 33.2% | 341–343 | 70.4 / 58.8 / 33.2 | AGREES |
| 30 | 1050 | peak once 57.6% | 354 | 57.6% | AGREES |
| 31 | 1050–1051 | median 0.286 of elapsed time, 0.278 by note ordinal | 356, 386 | 0.286 / 0.278 | AGREES |
| 32 | 1051 | left by step 71.7% | 362 | 71.7% | AGREES |
| 33 | 1051–1052 | "the lowest voice … its low point IS its cadence note" | 388, 421 | min at final 45.9% for outer-bottom | LOOSE — under half, stated as a rule |
| 34 | 1053 | ceiling touched median 3 times | 368 | median 3 | AGREES |
| 35 | 1054 | compass median 14 semitones | 439–440 | 14 (top 12) | AGREES |
| 36 | 1054 | tessitura a 5th–octave | 441 | "a 5th to an octave" (7 / 8 / 10 semitones) | AGREES with source wording (10 semitones is a minor 7th, not an octave — same looseness in both places) |
| 37 | 1058 | suspension regime 75.6% | 536 | 75.6% | AGREES |
| 38 | 1058 | weak-minim cell 5.3% | 548 | 5.3% | AGREES |
| 39 | 1059 | 77.0% ≤ a quarter; none over 4 quarters | 551–552 | 77.0%; none exceeds 4 quarters | AGREES |
| 40 | 1060–1061 | 4th 46.4 > 2nd/9th 32.0 > 7th 28.5 >> tritone 6.2 | 555–557 | identical | AGREES |
| 41 | 1062–1063 | ornaments 6.75 / 7.03 / 3.19 per 100 | 569–571 | identical | AGREES |
| 42 | 1064 | old "3.1 against 6.8" | 576 | ranks 0 / 6 = 6.8 / 3.1 | AGREES |
| 43 | 1068 | fusae off the tactus 99.6% | 604 | 99.6% | AGREES |
| 44 | 1068–1069 | minims always on a tactus position; 3q+ 76.2% strong | 605–606 | identical | AGREES |
| 45 | 1070 | minim 40.0% of notes | 591 | 40.0% | AGREES |
| 46 | 1071 | semibreve 36.5% of time | 592 | 36.5% | AGREES |
| 47 | 1071 | **tactus syncope 4.3–7.1 per 100 notes** | 608 | **7.3 outer-top / 6.6 internal / 4.4 outer-bottom** (range 4.4–7.3; P line 259 quotes 4.4–7.3) | **DIFFERS (MINOR)** — neither end matches |
| 48 | 1073 | final tenth 2.62 → 3.51 | 618–619 | 2.62–2.67 through the middle, 3.51 final tenth | AGREES |
| 49 | 1074 | opening 2.87 | 618 | 2.87 | AGREES |
| 50 | 1077 | triad 58.2% of time | 629 | 58.2% | AGREES |
| 51 | 1077 | 64.2% at ≥ 3 voices | 636 | 64.2% | AGREES |
| 52 | 1078–1079 | major-leaning 71.2%, minor-leaning 50.5% | 703–704 | 71.2 ±1.4 / 50.5 ±1.3 | AGREES |
| 53 | 1080 | 20.7-point split, errors 1.4 | 706 | 20.7; ±1.4 / ±1.3 | AGREES |
| 54 | 1080–1081 | inside a family 2–3 points, errors 1.8–3.5 | 707–708 | 2 to 3; 1.8 to 3.5 | AGREES |
| 55 | 1082 | corpus mean 59.6% | 637, 715 | 59.6% | AGREES |
| 56 | 1084 | root 77.2 / first inversion 19.9 (~4:1) | 638, 730 | 77.2 / 19.9 (3.9:1) | AGREES |
| 57 | 1086 | diminished first inversion 86.3% of runs, 90.3% of time | 734, 1630 | 86.3% / 90.3% | AGREES |
| 58 | 1087 | doubling root 72.8 > fifth 30.1 ≈ third 24.4 | 746 | identical | AGREES |
| 59 | 1088 | root motion 5th-class 48.8, steps 17.2, m3-down 9.8 | 753–755 | identical | AGREES |
| 60 | 1089–1090 | X → triad 83.1%; after rest 96.3% | 751–752 | identical | AGREES |
| 61 | 1094 | strict blocks 25.4%, median 11q, ~7/movement, median 3 changes | 772 | 25.4%; 11; 9,015/1,319 = 6.8; 3 | AGREES |
| 62 | 1095 | tolerant 46.6% | 786 | 46.6% | AGREES |
| 63 | 1097–1098 | switch +0.50 simultaneity, −0.50 attack density | 804–805 | prose says +0.50 / −0.50; **table 796–797 gives 2.31→2.85 = +0.54 and 2.59→2.01 = −0.58** | AGREES with the prose; the prose disagrees with its own table (see D) |
| 64 | 1099–1100 | one chord per ~2.86 q; strong-minim changes 61.5%; bass step 39.5 / 4th–5th 32.5 / held 16.6 | 830–832 | identical | AGREES |
| 65 | 1101 | 7.7% end at a cadence | 827 | 695 of 9,015 = 7.7% | AGREES |
| 66 | 1102 | ≥ 4 strike → triad 86.5–94.8% | 819 | 86.5 / 94.8 | AGREES |
| 67 | 1104 | open on a single pitch class 72.9% | 836 | 962 of 1,319 = 72.9% | AGREES |
| 68 | 1104 | first triad ~16 quarters | 838 | median 16 | AGREES |
| 69 | 1104–1105 | bare 5ths at double rate in the first tenth | 845 | 10.1% vs 3.4–4.9% (2–3×) | AGREES |
| 70 | 1105–1106 | 68.6% last decile; 72.8% at cadences | 841 | 68.6 / 72.8 | AGREES |
| 71 | 1109–1110 | same-named 36.0% (23.9–37.9 by pair), episode 6q, depth 5 | 858, 871–872 | identical | AGREES |
| 72 | 1111 | unequal adjacent 5.8%, non-adjacent 1.3% | 859–860 | 5.8 / 1.3 | AGREES |
| 73 | 1112 | same-register differently-named 34–44% | 876 | 34.9 / 44.3 | AGREES |
| 74 | 1113 | top voice below bass 0.01% | 878 | 0.01% | AGREES |
| 75 | 1114 | 27–29% of episodes in the upper voice's last tenth | 881 | 27.4–29.4% | AGREES |
| 76 | 1116 | contrary 56.5% | 891 | 56.5% | AGREES |
| 77 | 1116–1117 | imperfect chains 2–4, longer negligible | 905–907 | 2 ×2,091 … 5 ×6, one ≥ 6, max 7 | AGREES |
| 78 | 1117–1118 | 152 in 426,797 = 0.036% | 895–896 | 152 / 426,797 = 0.0356% | AGREES |
| 79 | 1120 | rotation 83.8% | 925 | 83.8% | AGREES |
| 80 | 1121 | full texture 80.8%, one resting 11.7%, two+ 7.6% | 918–919 | identical | AGREES |
| 81 | 1121–1122 | **reduced section "median five bars"** | 919 vs 930 | §8.3 prose line 930 says "median five bars"; **its own figure at line 919 is median 20 quarters = 2.5 bars of 4/2** (5 bars only in the old 4/4 transcription) | **DIFFERS (MATERIAL)** — a texture planner fitted to it would write reduced sections twice too long |
| 82 | 1122–1123 | old 88.7% / 67.0% | 928 (67.0) | 67.0% named; 88.7% is the card's old rotation figure | AGREES as "was" figures |
| 83 | 1127 | 60.6% imitative | 944 | 26,497 of 43,753 = 60.6% | AGREES |
| 84 | 1128 | lag median 12q, semibreve grid | 947–949 | 12; multiples of four quarters | AGREES |
| 85 | 1128 | entry intervals 37.3 / 24.7 / 23.7 | 951 | identical | AGREES |
| 86 | 1129 | head rhythm preserved 70.3% | 954 | 70.3% | AGREES |
| 87 | 1129–1130 | order 1,749 / 1,935 / 3,646 | 955 | identical | AGREES |
| 88 | 1131 | heads span a 4th or 5th 66.9% | 1003 | 39.5 + 27.4 = 66.9 | AGREES |
| 89 | 1131–1132 | 67.5% change direction twice or more | 1007 | 67.5% | AGREES |
| 90 | 1132 | long-first 53.3% | 1010 | 53.3% | AGREES |
| 91 | 1132–1133 | "fourths and octaves leap up, thirds and fifths lean down" | 995–997 | fourths up, octaves up, MAJOR thirds down (455/1,204), fifths down, MINOR thirds balanced | LOOSE — "thirds" should read "major thirds" |
| 92 | 1134 | repeats 4.9% | 971 | 362 of 7,330 = 4.9% | AGREES |
| 93 | 1135 | by tercile 1.0 / 5.4 / 13.3 | 975–976 | identical | AGREES |
| 94 | 1136 | opening subject returns 1.5% | 979 | 19 of 1,296 = 1.5% | AGREES |
| 95 | 1140 | 0–2 q: semibreve+ 61.2%, syncope 0.1 | 1380, 1413 | 61.2; 0.1 | AGREES |
| 96 | 1141 | 2–4 q: minims 74.8%, syncope 8.3, runs 0.8 | 1381, 1413, 1564 | 74.8; 8.3; 0.8 | AGREES |
| 97 | 1142 | 4–8 q: syncope 15.1, semibreve+ 47.5% | 1413, 1382 | 15.1; 47.5 | AGREES |
| 98 | 1142–1143 | 8+: semibreve+ 28.7%, minims 49.1%, syncope 5.7 | 1383, 1413 | identical | AGREES |
| 99 | 1145 | preparations sung 87.8%, from rest 11.9% | 1453–1454 | identical | AGREES |
| 100 | 1146 | elision 53.4% semibreve, 72.0% breve | 1509–1510 | identical | AGREES |
| 101 | 1147 | general pause 0.8%; nearest entry median +2 q | 1512, 1511 | 0.8; +2.0 | AGREES |
| 102 | 1148 | texture 4.09 → 4.52 | 1513–1514 | identical | AGREES |


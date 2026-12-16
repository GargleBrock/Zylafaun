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

## B1. The parameterization plan (P) against the two heuristics documents

| # | quoting line (P) | quoted value | source line | source value | verdict |
|---|---|---|---|---|---|
| 1 | 74 | K1 examples: "parallel perfects **6 events in 22,140**; struck dissonance on weak minims **7%**" | C 895–896; C 548 | 152 in 426,797; 5.3% cell | **STALE** — the old corpus's figures stated as the present grammar; the same document quotes the current ones at lines 128 and 245 |
| 2 | 105 | 96.6 / 91.8 / 99.2 | C 178–181 | identical | AGREES |
| 3 | 106 | 81.8 / 14.5 / 3.7 | C 169–171 | identical | AGREES |
| 4 | 107 | 83.4 / ~13 / 14 figures 98.2 | C 185–189 | identical | AGREES |
| 5 | 108 | 5,186 of 9,806; 59.3 / 20.3 / 1,054 of 1,054 / 9.7 / 4.3; 47.1 | C 194–200 | identical | AGREES |
| 6 | 109 | 0.63; 30.6 / 23.1 / 23.1 / 14.6 / 7.0 | C 221, 226–230 | identical | AGREES |
| 7 | 110 | 42.4 / 23.2 / 15.7 | C 237 | identical | AGREES |
| 8 | 111 | 4 bars = 32 q; 2.0 per 100 q; 31.6%; "not 4.3" | C 252–254, 79 | identical | AGREES |
| 9 | 117 | 67.4; 72.3 / 67.7 / 60.3; 5.2 / 8.1 / 18.4 | C 307, 313–319 | identical | AGREES |
| 10 | 118 | 4 in 624,804 (0.001%); m6 99.1%; octave 2.6:1 | C 324–329 | 4 / 624,804 = 0.00064% → 0.001% at three decimals | AGREES |
| 11 | 119 | 76.4; 50.3 / 33.2 / 70.4 / 58.8 | C 335–343 | identical | AGREES |
| 12 | 120 | 0.286; 57.6; 71.7 | C 354–362, 386 | identical | AGREES |
| 13 | 121 | median 3 touches | C 368 | 3 | AGREES |
| 14 | 122 | median 14 (12 at the top); 7 / 8 / 10 | C 435–440 | identical | AGREES |
| 15 | 128 | 5.3% cell; 75.6% | C 548, 536 | identical | AGREES |
| 16 | 129 | 77.0% ≤ a quarter; none over 4 quarters | C 551–552 | identical | AGREES |
| 17 | 130 | 46.4 / 32.0 / 28.5 / 6.2 | C 555–557 | identical | AGREES |
| 18 | 131 | 6.75 / 7.03 / 3.19; ratio 2.1× | C 569–571 | 6.75 / 3.19 = 2.12 | AGREES |
| 19 | 137 | minim 40.0, semibreve 25.1 (36.5% time), semiminim 20.2, fusa 1.4; 76.2% strong | C 591–597, 606 | identical | AGREES |
| 20 | 137 | **fusae off the tactus 99.0%** | C 604, 103 | **99.6%** since 2026-10-24 ("99.6%, not 99.0%", C 103–104) | **DIFFERS (MINOR)** — the 2026-10-24 correction did not reach the plan |
| 21 | 138 | 7.3 / 6.6 / 4.4 | C 608 | identical | AGREES |
| 22 | 139 | 2.62 → 3.51; 2.87 | C 618–619 | identical | AGREES |
| 23 | 150–157 | 0.582; 0.642; 0.712 / 0.505; 20.7; 1.4; 2–3 vs 1.8–3.5; 59.6 | C 629, 636, 703–708, 715 | identical | AGREES |
| 24 | 158–162 | 0.772 / 0.199 / 0.029; 29.8 vs 44.4; 65.2; 86.3 / 90.3; old 86.7 | C 638, 730–739 | identical | AGREES |
| 25 | 163–164 | 72.8 / 30.1 / 24.4 | C 746 | identical | AGREES |
| 26 | 165–166 | n 59,546; 48.8 / 17.2 / 9.8 / 9.8 / 6.7 / 5.4 | C 753–756 | identical | AGREES |
| 27 | 168–169 | per mode 42.8–47.5%, errors 1.1–1.9; 20.7 | C 1986–1998 | Phrygian 42.8, Mixolydian 47.5; SE 1.1 / 1.9 | AGREES |
| 28 | 171–172 | 0.831; 96.3% | C 751–752 | identical | AGREES |
| 29 | 178–180 | 0.254 / 0.466; 11; ~7; 3; 61.5%; 2.86 | C 772, 786, 830–831 | identical | AGREES |
| 30 | 181 | switch +0.50 / −0.50 | C 804–805 | prose identical (table says +0.54 / −0.58, see D) | AGREES with prose |
| 31 | 182–186 | 7.7%; 86.5–94.8; 72.9; ~16; 68.6; 72.8 | C 827, 819, 836–841 | identical | AGREES |
| 32 | 189–192 | breve = 8 q; 25.4 vs 25.6, 7.7 vs 9, 46.6 vs 50.0; semibreve bound in §7.1 | C 777–780 | identical | AGREES |
| 33 | 199 | 36.0 (6q, 5 semis) / 5.8 / 1.3 / 0.01 | C 858–860, 878 | identical | AGREES |
| 34 | 200 | 56.5; 152 in 426,797 (0.036%) | C 891, 895–896 | identical | AGREES |
| 35 | 200 | "chain cap 4 now measured" | C 905–907 | measured max is 7 (length 5 ×6, one of 6 or more) | LOOSE — "cap 4" is the small corpus's statement; the large corpus has a tail to 7 |
| 36 | 201 | 80.8; 11.7; 7.6; 83.8; old 67.0 | C 918–928 | identical | AGREES |
| 37 | 201 | **"a reduced section runs a median of five bars"** | C 919 | median 20 quarters = 2.5 bars | **DIFFERS (MATERIAL)** — inherits §8.3's error (A row 81) |
| 38 | 207 | 60.6% (26,497 of 43,753; 7,330; median 3); 0.606 | C 944–945 | identical | AGREES |
| 39 | 208 | median 12 q; 4 ×2,826, 8 ×2,330, 12 ×2,195, 16 ×2,053, 20 ×1,301, 24 ×1,256 | C 947–948 | identical | AGREES |
| 40 | 209 | 37.3 / 24.7 / 23.7 / 14.3 | C 951 | identical | AGREES |
| 41 | 210 | 70.3; 1,749 / 1,935 / 3,646 | C 954–955 | identical | AGREES |
| 42 | 211 | 66.9; 67.5; 53.3; 1,296 of 1,319; 5–7 tones | C 1003–1010, 968, 988 | identical | AGREES |
| 43 | 238 | 76.4% (0.764) | C 335 | 76.4 | AGREES |
| 44 | 239 | 659 events (not 42); 0.1 per 100; 97.1% | C 541, 560–562 | identical | AGREES |
| 45 | 240 | anticipation 460 | C 542 | 460 | AGREES |
| 46 | 241 | **escape-tone 1,502 events** | C 540 (§4 table) **1,501**; C 1933 (§15.6) and 2524 (§18.1) **1,502**; T 353 1,501 | the corpus document carries both counts | AGREES with §15.6; the source documents disagree by one (see D) |
| 47 | 243 | 7-6 ×6,003, 2-3 ×2,048, 4-3 ×1,755 | C 158–160 | identical | AGREES |
| 48 | 244 | **passing 32,023** / neighbor 7,944 | C 535 (§4) **32,025**; C 1933 (§15.6) **32,023**; T 345 32,025 | both counts in the corpus document | AGREES with §15.6; sources disagree by two (see D) |
| 49 | 245 | 152 in 426,797 (0.036%) | C 895–896 | identical | AGREES |
| 50 | 246 | tritone vs bass 6.2% | C 557 | 6.2 | AGREES |
| 51 | 247 | 67.4 corpus-wide, 72.3 top voice | C 307, 313 | identical | AGREES |
| 52 | 249 | 57.6%; 6.75 / 7.03 / 3.19 | C 354, 569–571 | identical | AGREES |
| 53 | 258–259 | 25.1 : 40.0 : 20.2; syncopes 4.4–7.3 | C 591–593, 608 | identical (and shows §10 item 19's 4.3–7.1 is the odd one out) | AGREES |
| 54 | 261 | small corpus 25:38:19 vs full 25:40:20 | C 591–593 | 25.1 / 40.0 / 20.2 | AGREES |
| 55 | 273 | dotted minim 7.0% of notes, fusa 1.4% | C 594, 597 | identical | AGREES |
| 56 | 298 | climax band 0.55–0.75 vs corpus peak 0.286 | C 356 | 0.286 | AGREES |
| 57 | 301–304 | 0.286 (time) / 0.278 (ordinal); disagree on 29,642 of 45,026 | C 386, 392–393 | identical | AGREES |
| 58 | 337 | "The corpus cell is 7%" (Q5 as put) | C 548 | 5.3% | LOOSE/STALE — the question is historical (C25 was ruled on it), but a reader of §10 Q5 today meets the old figure with no "was" |

## B2. The implementation handoff (H) against the two heuristics documents

The header (H 7–11) states that "every count and figure in this document was checked against the
current heuristics" on 2026-08-16. §§1–5 bear that out; §6, §7, §8 and part of §2 do not.

| # | quoting line (H) | quoted value | source line | source value | verdict |
|---|---|---|---|---|---|
| 1 | 20, 59–61 | 1,319 movements; 1,318 kern; 37 MIDI; 1,319 after merge | C 41, 47–48, 1154–1156 | identical | AGREES |
| 2 | 39 | corpus document = "**15 sections** plus a 40-item" list; §15 the last named | C 2036, 2320, 2441 | §16, §17, §18 exist (added 2026-08-18/19); H 73 itself cites §17 and §16.10 | STALE (MINOR) |
| 3 | 40 | 15 heuristics T1–T15; rewritten 2026-08-15 | T 404–551, 10 | identical | AGREES |
| 4 | 64 | "the raw loader double-counts those five Masses (**ISS-163**)" | ISSUES.md 3350; C 465 | ISS-163 is the 4/4 metric-classifier defect | wrong issue number (MINOR) |
| 5 | 114 | C25.5: "The corpus cell is 7%" | C 548 | 5.3% | historical ruling text; carries the old figure without a "was" (MINOR) |
| 6 | 154–157 | Phase 1 values 90→80, 25→60, 40→85, 70→85; shapes 10→45, 40→30, 25→10, 25→15 | P 238–242, 266–269 | P lists `anticipation` "now (unlisted)" → 85, not 40 | AGREES except the anticipation "now" value differs from P (MINOR, between P and H only) |
| 7 | 164 | ornament licenses ×3 for the bass | P 131 | ×3 proposed, ⚠ RETUNE to ≈ 2 (ratio 2.1×) | AGREES as a built value; the retune note is in P |
| 8 | 186 | "resolution ornament **12%**" | C 188 | ~13% (P proposes 0.12) | proposal figure stated as the draw; MINOR |
| 9 | 187 | "bass approach mix **63% bassizans / 16% step-up / 11% enters from rest**" | C 196–199 | **59.3 / 20.3 / 9.7** | **STALE (MATERIAL)** — old-corpus figures; these are the values the Phase 2 draw would be built to |
| 10 | 188–189 | "entry-lag weights on the **even minim grid (median 7 quarters)**" | C 947–949 | semibreve grid, median **12 quarters** | **STALE (MATERIAL)** — old units and old median |
| 11 | 189 | "entry-interval mix (**octave 40% / fourth 25% / fifth 21%**)" | C 951 | **37.3 / 24.7 / 23.7** (old 40.4 / 24.5 / 21.3) | **STALE** |
| 12 | 189–190 | "imitative-share dial (**59%** of entries)" | C 944 | 60.6% (P keeps 0.59 as its proposal) | proposal stated as measurement; MINOR |
| 13 | 192–193 | "constraint 15: **no dissonant vertical longer than one quarter**" | C 551–552, 1059 | 77.0% ≤ a quarter, **none over 4 quarters** | **STALE (MATERIAL)** — states as a rule what the corpus breaks 23% of the time |
| 14 | 196–197 | blocks "**25.6%** strictly, **~50%** tolerantly, median **5.5** quarters, **~13** per movement, one chord per **1–2** quarters, changes on strong quarters **63%**" | C 772, 786, 830–831 | 25.4%; 46.6%; median 11 q; ~7; 2.86 q; 61.5% | **STALE (MATERIAL)** — every figure is the 37-movement one, which C 777–779 names as "the old" |
| 15 | 198 | switch "+0.5 voices per event inside, **−20% attack density**" | C 796–797, 804–805 | +0.50 (table +0.54); attack density −0.50 (table 2.59 → 2.01 = −22%) | +0.5 AGREES; "−20%" is the old wording — roughly right by the table, MINOR |
| 16 | 199–200 | blocks ending at cadences "(**9%**)" | C 827 | 7.7% (9% is the old corpus) | STALE |
| 17 | 200 | rotating resting subset "(**73%**)" | C 925–926 | 83.8% ("more strictly than the small corpus's 73%") | **STALE (MATERIAL)** |
| 18 | 213 | 19.5% of sounding time above 11.5 | T 167 | 19.5% | AGREES |
| 19 | 213–215 | excursions "of median **half a quarter** (**92.7%** last one quarter or less; longest **four quarters**; **28.3** excursions per 100 **quarters**)" | T 296–303 | median 1 crotchet; 92.5% ≤ one minim; longest 5 minims; 28.4 per 100 minims (14.2 per 100 quarters) | **STALE** — old-corpus figures in old units (T 299 names 28.3 / 92.7 as the old corpus's) |
| 20 | 216–217 | "**96.6%** of complete-triad time falls at or below 11.5" | T 181, 544, 587 | **96.2%** | **DIFFERS (MINOR)** |
| 21 | 218–219 | "off the quarter grid … above the ceiling **58.4%** of the time but on the weak quarter only **7.9%**" | T 191 | 68.9% / 7.1% (58.4 / 7.9 are printed as the OLD corpus in T's table) | **STALE** |
| 22 | 222, 240 | diminished triads "**3.2%** of complete-triad time and **87%** of that is first inversion" | T 570–572; C 1625, 1630 | 3.76% / 90.2% (T) — 3.8% / 90.3% (C); "the old corpus gave 3.2% and 87%" | **STALE** — and §7(b) still says the measurement "belongs in the tension analyzer" and is unmade, where C §14 made it 2026-08-14 |
| 23 | 257–259 | 403 aggregations, one disagreement 18.4 vs 18.6 | T 118–120 | identical | AGREES |
| 24 | 261–262 | stored vs pristine asset: 0 differences over 1,557 | T 116–117 | identical | AGREES |
| 25 | 263–265 | landmarks 0.00 / 1.00 / 3.40; major 8.20 / 10.20 / 11.10, minor 8.60 / 10.60 / 11.50 "by inversion"; diminished 14.20–15.50; augmented 12.10; m7 15.90; m2 20.40 | T 29–39, 558–566 | values all present; but major root / first / second = 8.20 / **11.10 / 10.20** | AGREES on values; the major triad's inversion order is transposed (MINOR) |
| 26 | 266–268 | suspension **16.93**; passing-against-held **26.12** | T 348, 342 | **16.65**; **25.77** | **STALE (MINOR)** — old-corpus means |
| 27 | 272–274 | `subset_spans.csv` cannot re-derive the activity shares | C 1197–1199 | identical caveat | AGREES |
| 28 | 275–279 | caveat 9: "cadence arrivals are restruck rather than tied in these transcriptions, so held anticipations are nearly absent"; "Missa Nasce's second soprano is on MIDI channel 11" | C 134–139 | those were MIDI-transcription facts and "are gone with it"; held anticipation is now measured (20 events, 0.2%) | **STALE** — describes the retired 37-movement MIDI corpus as if it were the current one |
| 29 | 252 | FloridProfile climax 0.55–0.75 vs corpus peak 0.28 | C 356 | 0.286 | AGREES |
| 30 | 25–26, 41 | constraints 38–40 measured, not mapped; §15 input to ISS-156 | C 1138–1148; P 41 | consistent | AGREES |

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

## F. The 17 earlier defects on the ISS-166 card (ISSUES.md 5248–5345)

| # | the card says | current text | status |
|---|---|---|---|
| 1 | station table binned by start tick; arrival cell 0.3% → 3.6% | C 2028–2032 states duration-weighting; C 1853 arrival 3.6% | FIXED |
| 2 | line battery keyed by voice name, 7,836 phrases lost | C 402–409: 26,537 internal phrases, position read from the stamped column | FIXED |
| 3 | ISS-163's third instance in `TensionAnalysis` | T 91–109 documents the fix and the re-run | FIXED (as text) |
| 4 | §15 prose: 66.6 → 65.9; "every row ≥ 30%" false for the unison | C 1809 says 65.9% (sum 65.85); C 1958–1961 says "every row but one … at least 32% … the exception is the unison at 24.9%" (3rd/6th-minor row = 32.3%) | FIXED |
| 5 | §10 item 17 on ranks | C 1062–1065: 6.75 / 7.03 / 3.19, two values not a gradient | FIXED |
| 6 | suspension order 7-6, 2-3, 4-3 contradicts BaselineR | C 158–160; P 243 carries ⚠ RETUNE | FIXED in the documents (engine retune is the ctp thread's, by design) |
| 7 | peak position: time vs ordinal conflated | C 359–361, 390–400: two columns, both named; P 301–306 | FIXED |
| 8 | §10 item 34 on pre-ISS-164 figures | C 1120–1124: 80.8 / 83.8 / 11.7 / 7.6, old figures named as old | FIXED — but item 34 and §8.3 line 930 carry a new error, "median five bars" (Finding 1) |
| 9 | §15.1 caption claimed a 0.10% cutoff | C 1770–1771 "at least 0.7%"; C 1793–1798 states the two unlisted bands | FIXED |
| 10 | mode-conditioned tables grouped by final (D179) | C 640–727 and 1978–2001 by mode with mov / works / SE; floor 15 works | FIXED |
| 11 | §2.5 "degree above the final" | C 197–203: 6th degree, 1,054 of 1,054 | FIXED |
| 12 | §10 item 4 "evasion sonority" | C 1030–1032: "bass APPROACHES … not evasions" | FIXED |
| 13 | §6.3 slice counts labelled quarters | C 734–741: 86.3% of runs, 90.3% of time, the slip described | FIXED |
| 14 | §14.1 90.2% → 90.3% | C 1630 says 90.3% | FIXED in C; **T 570 and T 616 still print 90.2%** (Finding 7) |
| 15 | §13.2 Table 1 did not reproduce | the table (C 1369–1383) is the re-cut one, 625,169 notes; **the prose at C 1387–1389 still gives 2.52–2.61 / 3.49 / 3.06, which are not in the new table** (Finding 4) | table FIXED, sentence beside it not |
| 16 | §10 item 38 quoted the stale table and mixed readings | C 1139–1144: 61.2 / 74.8 / 47.5 / 28.7, all from Table 1's written-reading rows | FIXED |
| 17 | §6.2 census counts paired with smaller populations | C 694–697 footnotes (a) and (b) | FIXED for the per-mode table; the family table (C 701–704) uses 613 (the footnoted population) with no footnote (D-33) |

---

## Findings

Each finding in plain sentences, with line numbers. "C" is `PALESTRINA_CORPUS_HEURISTICS.md`,
"T" `PALESTRINA_TENSION_HEURISTICS.md`, "P" `PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md`,
"H" `PALESTRINA_STYLE_IMPLEMENTATION_HANDOFF.md`.

1. **A reduced-texture section is "median five bars" in three places, but the measured median is 20 quarters, which is two and a half bars of 4/2.** C line 919 prints the measurement (median 20 quarters); C line 930, eleven lines later, says "median five bars"; §10 item 34 (C 1122) and the plan (P 201) repeat "five bars". Five bars is what 20 quarters was in the old 4/4 transcription, where a bar had four quarters. A texture planner fitted to the constraint list would write reduced sections twice as long as the corpus does. MATERIAL.

2. **The handoff's "what comes next" section (H §6) and "what is blocked" section (H §7) still quote the 37-movement corpus, although its header (H 7–11) says every figure was re-checked on 2026-08-16.** The bass-approach draw is given as 63 / 16 / 11 where the corpus says 59.3 / 20.3 / 9.7 (H 187 vs C 196–199); the entry-lag grid as "even minim grid, median 7 quarters" where it is the semibreve grid, median 12 (H 188 vs C 947); the entry intervals as 40 / 25 / 21 where they are 37.3 / 24.7 / 23.7 (H 189 vs C 951); constraint 15 as "no dissonant vertical longer than one quarter" where the corpus has none over four quarters and 23% over one (H 192 vs C 551–552); the texture planner's whole requirement list — 25.6%, ~50%, median 5.5 quarters, ~13 per movement, 1–2 quarters per chord, 63%, 9%, 73% — where the current figures are 25.4%, 46.6%, 11 quarters, ~7, 2.86 quarters, 61.5%, 7.7%, 83.8% (H 196–200 vs C 772–831, 925). In §7 the tension figures are the old ones too: "median half a quarter", "92.7%", "longest four quarters", "28.3 per 100 quarters", "96.6%", "58.4%", "7.9%" (H 213–219) where T 181, 191 and 296 give one crotchet, 92.5%, five minims, 28.4 per 100 minims, 96.2%, 68.9%, 7.1%; and the diminished triad is "3.2% … 87% first inversion" and "blocked until measured" (H 222, 240) where C §14 measured it on 2026-08-14 at 3.8% / 90.3%. The suspension and passive-hold tensions in H 267–268 (16.93, 26.12) are the old means (now 16.65, 25.77 — T 348, 342). A new session starting from this document, as it is told to, would build Phase 2 and specify Phase 3 on the retired corpus. MATERIAL.

3. **§13.1 of the corpus document opens with a paragraph of 37-movement figures standing in front of a table that contradicts them.** C 1294–1297 says the alternatives gave "13.2 per movement" and that "the 687 evaded arrivals are still measured, in their own row of table 5"; table 5 (C 1507) has 16,631 evaded arrivals and C 1300 gives 7.7 spans per movement. The 687 is the small corpus's count. A reader who trusts the sentence under-counts evaded arrivals 24-fold. MATERIAL as a quote, though no downstream document copies it.

4. **The sentence under §13.2's Table 1 describes the table it replaced.** C 1387–1389 says mean duration runs "2.52–2.61 through deciles 1–8 and rises to 3.49 in the final tenth; decile 0 is also slow (3.06)". The table two lines above (C 1370–1379) reads 2.54–2.63, 3.43 and 3.05. The card's item 15 re-cut the table on 2026-08-16; these three numbers were not re-read from it. MINOR (the finding does not change), but it is exactly the "repair rewrites a section and not what quotes it" pattern the card names.

5. **§13.5's Table 4 appears to be measured at the four-bar imitation window that ISS-164 retired.** It splits 45,297 entries into 24,664 imitative and 20,633 free (C 1492–1494). §9 (C 944–945) says 26,497 of 43,753 entries are imitative at the restored eight-bar window and that the four-bar window "read 56.4%". 24,664 ÷ 43,753 = 56.37%. The imitative count went down while the entry base went up, and it lands on the retired figure to a tenth of a point. I cannot prove it from the text alone, but no other reading explains both numbers. If so, the table's imitative/free rows (and the sentence at C 1498–1500, "48.4% of imitative entries follow a breve or more, against 37.9% of free entries") rest on the pre-repair run. Needs a re-run to settle; flagged DEFINITION-DEPENDENT.

6. **§10 item 19 gives the tactus-syncope range as "4.3–7.1 per 100 notes"; §5 measured 7.3 / 6.6 / 4.4 (C 1071 vs C 608), and the plan quotes 4.4–7.3 (P 259).** Neither end of item 19's range matches anything in the document. MINOR.

7. **The tension document still prints 90.2% for the diminished triad's first-inversion share of time (T 570 and T 616), where the corpus document was corrected to 90.3% on 2026-08-16 (card item 14; C 1630, 734).** The same tension passage (T 547) says "of the 3.8% of all sounding time that is triad-above-ceiling" and then lists shares that sum to 2.22 points: 3.8% is the share of TRIAD time (T 181), 2.2% the share of sounding time (C 1625). MINOR, two slips in one paragraph.

8. **The tension document contradicts itself on how many movements open with one voice: "67.8%" at T 499 and "the true 68.7%" at T 503.** One of them has its digits transposed. The corpus document's 72.9% (C 836) is a different quantity (single pitch class, not single voice) and does not settle it. MINOR until the right one is known.

9. **Three counts disagree between the corpus and tension documents with no reason given.** Slices: C 143 says 297,565 (and §6.1's slice column sums to that); T 41 and 134 say 297,556, and T 64 says the 2026-10-24 re-run moved the count from the first to the second — while C 100 says that re-run "left every count … unchanged". Blocks with a full two-semibreve window: C 793 says 7,751, T 364 says 7,700, for what both describe in the same words. Strict block share: C 772 says 25.4%, T 372 says 25.5% (T 68: moved 25.4 → 25.5 by the re-run; C 100 again says nothing moved). The two analyzers build slices from the same linked source (T 129–130), so these should be one number each. MINOR in size, but by the document's own rule a difference with no reason is a defect.

10. **The corpus document's event counts for three dissonance kinds differ by one or two between sections.** Escape tones: 1,501 in the §4 table (C 540) and in T 353; 1,502 in §15.6's removal table (C 1933), §18.1 (C 2524) and P 241. Passing tones: 32,025 in §4 (C 535) and T 345; 32,023 in §15.6 (C 1933) and P 244. Other-struck: 1,543 in §4 (C 539), 1,542 in §18.1 (C 2528). §16.10 gives the repetition-run total three ways within nine lines: 54,442 (C 2277), 54,444 (C 2282) and 54,443 as the sum of its class rows (C 2285–2291). All trivial in size; none is explained. MINOR.

11. **Two "was" figures survived the 2026-10-24 fusa correction in the plan.** P 137 says fusae fall off the tactus 99.0%; C 103–104 and 604 say 99.6%, "not 99.0%". MINOR.

12. **The plan states two old figures as the present grammar.** P 74 gives the K1 (refusal) examples as "parallel perfects 6 events in 22,140; struck dissonance on weak minims 7%", and P 337 (open question 5) says "the corpus cell is 7%". The current figures, quoted correctly elsewhere in the same document (P 128, 245), are 152 in 426,797 and 5.3%. H 114 repeats "7%" inside the record of ruling C25.5, which is historical text and may stand, but a reader meets the old figure three times without a "was". MINOR.

13. **Mode-family arithmetic: the family table's 613 major-leaning movements is one short of the census.** Lydian 174 + Mixolydian 346 + Ionian 94 = 614 (C 657–663); the family table says 613 (C 703) and the prose says "1,313 classified movements" (C 672) where the six modes sum to 1,314. The footnote at C 694 explains that Lydian has 173 movements for major share (one has no triad time), which accounts for both — but the footnote is on the per-mode table, not the family table or the sentence at 672. Also C 269 and 283 say 53 movements have a rank-6 (seventh) voice; the voice census at C 123 has 47 eight-voice + 5 seven-voice = 52. MINOR, one-off slips.

14. **The §7.2 switch deltas in the prose do not all come from the table above them.** C 804–805 says simultaneity "+0.50 going in, −0.50 coming out; attack density −0.50 in, +0.78 out". The table (C 796–797) gives +0.54, −0.55, −0.58 and +0.78. One of the four is read off the table exactly and the other three are rounded to a half, which makes "−0.50" for attack density wrong by 0.08. §10 item 27 (C 1097), P 181 and H 198 carry the ±0.50. MINOR.

15. **Four pieces of text in the corpus document are stale against figures elsewhere in it.** C 29 says "the technique that found all seven" nine lines after C 20 says the round found "nine" defects (ISSUES 5284 has the same "all seven"). C 1271 (§12) cites "the 56.4% §9 entry-participation figure" where §9 now says 60.6%. C 1441 cites "§1 caveat 4"; §1 has three caveats (C 129–139). C 1545 says the texture curve climbs "monotonically" from 3.62 to 4.06; its second value (3.61) is lower than its first. MINOR.

16. **Several §10 sentences are firmer than the figures they summarize.** Item 11 (C 1051–1052) says the lowest voice's "low point is its cadence note"; §3.4 measures 45.9% (C 388), under half. Item 36 (C 1133) says "thirds … lean down"; §9.2 (C 996–997) says major thirds lean down and minor thirds are balanced. Item 13 (C 1054) and C 439 call a median of 14 semitones (and 12 at the top) "a 9th to a 10th"; 12 is an octave, 14 a ninth. C 706 calls a 20.7-point gap "about fifteen standard errors" by dividing by one group's ±1.4; the error of a difference of two such means is about 2.0, giving ten — still unmissable, but the figure is overstated. C 1462 calls 87.8 : 11.9 "roughly eight to one"; it is 7.4. P 200 says "chain cap 4 now measured" where the measured maximum is 7 (C 905–907). MINOR wording.

17. **The handoff has three small reference errors.** H 39 says the corpus document has "15 sections"; it has 18 (C 2036, 2320, 2441), and H 73 itself cites §17. H 64 attributes the loader's double-counting to ISS-163, which is the 4/4 metric-classifier defect (ISSUES.md 3350; C 465). H 264 lists the major triad's values "by inversion" as 8.20 / 10.20 / 11.10, but root / first / second inversion are 8.20 / 11.10 / 10.20 (T 558–562); the minor row is in the right order. H 275–279 (caveat 9) still describes the retired MIDI corpus — restruck arrivals, a part on channel 11 — as the corpus in use, where C 134–139 says those artifacts "are gone" and held anticipation is now measured. MINOR.

18. **One cross-document convention worth a sentence, not a fix.** C 37 and T 10–11 say the corpus is "18.9 times" the old one; by movements it is 1,319 / 37 = 35.6 times. The 18.9 holds by note count (670,523 against roughly 35,500), which neither document says; T 10 puts "1,319 movements against the 37" and "a factor of 18.9" in the same sentence. The tension document's "7,056 spans, median 28 quarters" (T 249, 475) and the corpus document's "median 32 quarters" (C 252, 1300) are both correct for their own populations (T keeps only spans 4–64 quarters apart), but a reader is given two medians for "the inter-cadence span" with no cross-reference. Observations only.

**What this reading did not find.** Every figure in §10 except the two above is identical to its source; every figure in the parameterization plan's four mapping tables and its §6 is identical to its source (the plan's re-quote of 2026-08-16 was done well); the tension document's event counts and class shares match the corpus document's twelve for twelve and six for six; and every table in both heuristics documents whose rows should sum to a total does so within rounding. The defects are, as the card predicted, in hand-written sentences beside computed tables — and, in the handoff, in two sections the re-quote did not reach.

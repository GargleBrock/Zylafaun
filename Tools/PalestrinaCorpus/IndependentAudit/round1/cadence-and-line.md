# Independent audit, round 1 — auditor `cadence-and-line` (2026-10-24)

## Header

**Document audited:** `Design, etc/PALESTRINA_CORPUS_HEURISTICS.md`
**Sections:** §1 The corpus and its properties (lines 35–148); §2 Cadences (lines 149–260); §3 The melodic line (lines 261–454); §10 items 1–13 (lines 1015–1060).

**Files used (all under `Tools/PalestrinaCorpus/Results/`, dates as found on disk):**
notes.csv (2026-10-24), cadences.csv (2026-10-24), phrases.csv (2026-10-24), phrase_extrema.csv (2026-10-24), slices.csv (2026-10-24, row count only), leap_recovery_by_value.csv and successive_leaps_by_value.csv (2026-10-24), movement_extrema.csv (2026-08-19), ambitus.csv (2026-08-19), corpus_overlap.csv (2026-08-19), line_battery_by_voice_position.csv (2026-08-15), line_phrases.csv (2026-08-31). No analyzer source, no analyzer report, no `.md`/`.pdf` in Results was read.

**Scripts written (all in `Tools/PalestrinaCorpus/IndependentAudit/round1/cadence-and-line/`):**
`probe.pl`, `probe2.pl`, `probe3.pl`, `probe4_motet.pl` (data-shape probes and the calibration of cadence-row timing against notes.csv); `s1_corpus.pl` (§1); `s2_cadences.pl` (§2; output in `s2_output.txt`); `s3_notes.pl` (§3 from notes.csv alone; output `s3_output.txt`); `s4_files.pl` and `s4b_lastcols.pl` (the analyzer's per-phrase/per-voice files checked against the document and against my notes.csv figures; outputs `s4_output.txt`).

**Definitions I used (stated where the document leaves them open):**
- A voice = one (File, Rank) stream; a phrase = the analyzer's PhraseIndex within that stream; an interval = two consecutive notes of the same phrase, in semitones of MIDI pitch. Classes: repeat 0; step 1–2; third 3–4; fourth 5; tritone 6; fifth 7; minor 6th 8; major 6th 9; seventh 10–11; octave 12; beyond-octave >12.
- Cadence rows: `Tick`/`Beat` are the arrival note's onset (verified against notes.csv in `probe3.pl`); the `Ornament` unit is 96 ticks (a fusa); the dissonance is struck at `Tick − 96·(sum of ornament units) − 192·SuspLenQ`. "Strong minim" = quarters 0 and 4 of the bar (bar length inferred per movement from Measure/Beat/OnTick).
- Completed suspension cadence = `Evaded = False` and `Susp ≠ None`; plain stepwise arrival = `Evaded = False`, `Susp = None`; evaded = `Evaded = True`.
- Peak time position = (onset of the first note at the phrase maximum − first onset) / (last onset − first onset); peak note-index position = (ordinal of that note) / (note count − 1). Battery rows use phrases of ≥ 4 notes.
- Tessitura = time-weighted P90 − P10 of pitch (ambitus.csv's TessituraWidth equals P90 − P10 in all 6,309 rows).

**Verdict totals:** AGREES 266 · DIFFERS 17 (1 MATERIAL, 16 MINOR) · DEFINITION-DEPENDENT 6 · NOT RECOMPUTABLE 8 (297 rows).

## Table

`#` | doc line | claim as printed | recomputed | verdict | note
---|---|---|---|---|---
1 | 36 | corpus 18.9 times the size of the 37-movement one | 670,523 / (34,325 dropped MIDI notes + 1,123 motet notes) = 18.92 | AGREES | old-corpus size taken from corpus_overlap.csv + the motet
2 | 40 | 1,319 movements | 1,319 distinct File values | AGREES |
3 | 40 | 101 Masses | not derivable | NOT RECOMPUTABLE | kern paths are flat (`Palestrina_Kern\Credo_81_c.krn`); no Mass identity in any CSV
4 | 40 | one motet | 1 `.mid` file (Sicut cervus / Sitivit anima mea) | AGREES |
5 | 40 | 6,309 sounding voices | 6,309 distinct (File, Rank) | AGREES | ambitus.csv and movement_extrema.csv also 6,309 rows
6 | 40 | 670,523 notes | 670,523 rows | AGREES |
7 | 46 | 1,318 kern movements | 1,318 `.krn` files | AGREES |
8 | 47 | 1 MIDI movement | 1 | AGREES |
9 | 49 | all five Masses of the old MIDI corpus are in the kern set | the 36 dropped MIDI movements belong to 5 Masses (Brevis, Nasce la gioja mia, Nigra sum, Papae Marcelli, Sicut lilium) | AGREES | from corpus_overlap.csv
10 | 50 | dropped 36 MIDI movements | 36 rows `dropped` | AGREES |
11 | 50 | 34,325 notes dropped | 34,325 | AGREES |
12 | 76 | suspension length 2 quarters, 91.8% | SuspLenQ = 2 in 9,019 of 9,806 = 92.0% | DIFFERS (MINOR) | stale: without the motet's 18 two-quarter suspensions it is 9,001/9,806 = 91.8% exactly; see Finding 1
13 | 77 | median inter-cadence gap 32 quarters | 32 | AGREES |
14 | 78 | 2.0 suspension cadences per 100 quarters | 2.016 (median over the 1,276 movements with a cadence) | AGREES | 1.97 if the 43 cadence-less movements count as zero
15 | 85–86 | reader closes every gap shorter than a semiminim in the motet | motet voice streams: 0 gaps with 0 < gap < 192 ticks | AGREES |
16 | 86–87 | the transcription cuts 2.8% of its notes a 32nd short | — | NOT RECOMPUTABLE | the gaps are closed in the dump
17 | 88 | gaps moved time-weighted sonority shares by about 1.5 points | — | NOT RECOMPUTABLE | needs the five Masses in both encodings; not in Results
18 | 94 | MIDI phrase count runs 19% above kern's | — | NOT RECOMPUTABLE | same
19 | 100–101 | the re-run left every count and headline figure unchanged at printed precision | at least eight §1–§2 counts and two shares moved | DIFFERS (MINOR) | Finding 1 lists them
20 | 103–104 | fusa census 9,178 | DurTicks = 96: 9,178 | AGREES |
21 | 104 | fusae off the tactus 99.6% | 9,145 / 9,178 = 99.6% | AGREES | off-tactus = odd or fractional quarter of the bar
22 | 104–105 | fusa runs of three or more number 33 | 33 | AGREES | consecutive 96-tick notes of a voice
23 | 105 | every one exactly four long | all 33 of length 4 | AGREES |
24 | 105 | none in Sicut cervus | 0 in the motet (it has 8 fusae) | AGREES |
25 | 106 | no run of six fusae | longest run 4 | AGREES |
26 | 106 | no semifusa anywhere | DurTicks = 48: 0 | AGREES |
27 | 111 | note spelling present on 1,318 of 1,319 | not visible | NOT RECOMPUTABLE | notes.csv's Name uses one fixed enharmonic per pitch class (only C#, Eb, F#, Ab, Bb ever appear, for kern and MIDI alike); the dump carries no spelling
28 | 114–116 | editorial ficta not marked in any of 1,318 files | — | NOT RECOMPUTABLE | kern tokens are not in the CSVs
29 | 120 | no spine splits/joins, no chords | consistent: 0 overlapping notes in any voice | AGREES | indirect
30 | 120–121 | meter 4/2: 1,204 movements, motet included | dominant bar length 1,536 ticks in 1,204 movements, the motet among them | AGREES | bar length from Measure/Beat/OnTick
31 | 122 | 3/2: 114 | bar length 1,152 in 114 | AGREES |
32 | 122 | 2/2: 1 | bar length 768 in 1 (Credo_81_c, two voices) | AGREES |
33 | 123 | voices per movement 4 (499) | 499 | AGREES |
34 | 123 | 5 (477) | 477 | AGREES |
35 | 123 | 6 (215) | 215 | AGREES |
36 | 123 | 3 (75) | 75 | AGREES |
37 | 123 | 8 (47) | 47 | AGREES |
38 | 123 | 7 (5) | 5 | AGREES |
39 | 123 | 2 (1) | 1 | AGREES |
40 | 124–125 | 0 overlapping notes | 0 (next onset ≥ previous end, every voice) | AGREES |
41 | 124–125 | 0 zero-length notes | 0 | AGREES |
42 | 133 | 75 three-voice and one two-voice movement | 75 and 1 | AGREES |
43 | 137–138 | held anticipation 20 events in 9,806, 0.2% | ArrivalTied = True in 20 of 9,806 (0.20%) | AGREES |
44 | 141–142 | 45,719 phrases | 45,719 distinct (File, Rank, PhraseIndex); my own gap ≥ 192 rule gives 45,719 | AGREES |
45 | 142 | median 12 notes | 12 | AGREES |
46 | 142 | deciles 6 / 12 / 26 | 6 / 12 / 26 (nearest-rank) | AGREES |
47 | 143 | threshold 96 ticks gives 45,719 | 45,719 | AGREES |
48 | 143 | 192 gives 45,719 | 45,719 | AGREES |
49 | 143 | 384 gives 45,671 | 45,694 | DIFFERS (MINOR) | the only within-voice gaps between 192 and 383 ticks are 25 gaps of exactly 192; 45,719 − 25 = 45,694; Finding 2
50 | 144 | 297,565 slices | slices.csv holds 297,556 data rows | DIFFERS (MINOR) | file dated 2026-10-24; Finding 1
51 | 151 | 9,806 completed suspension cadences | 9,806 | AGREES |
52 | 151 | 44,757 plain stepwise octave-arrivals | 44,718 | DIFFERS (MINOR) | Finding 1
53 | 151 | only 7,065 phrase-final or followed by a stop | 7,060 (7,043 phrase-final, 55 full stop) | DIFFERS (MINOR) | Finding 1
54 | 153 | 16,725 preparations that never complete | 16,727 | DIFFERS (MINOR) | Finding 1
55 | 158 | 7-6: 6,003 | 6,003 | AGREES |
56 | 158 | 61.2% | 61.22% | AGREES |
57 | 159 | 2-3: 2,048 | 2,048 | AGREES | 234 of these rows carry CantizansAbove = True; see Finding 11
58 | 159 | 20.9% | 20.89% | AGREES |
59 | 160 | bassizans-4-3: 1,755 | 1,755 | AGREES |
60 | 160 | 17.9% | 17.90% | AGREES |
61 | 165 | 8,051 cadences with a tenorizans | 8,051 (Susp ≠ FourThree; also 8,051 with a TenorizansVoice named) | AGREES |
62 | 169 | +1/−2: 6,583 | 6,583 | AGREES |
63 | 169 | 81.8% | 81.77% | AGREES |
64 | 170 | +2/−1: 1,168 | 1,168 | AGREES |
65 | 170 | 14.5% | 14.51% | AGREES |
66 | 171 | +2/−2: 300 | 300 | AGREES |
67 | 171 | 3.7% | 3.73% | AGREES |
68 | 178–179 | dissonance struck on a strong minim 9,473 of 9,806 | 9,457–9,463 (quarter 0 or 4 of the bar, by arithmetic from the row) | DEFINITION-DEPENDENT | the strike position must be reconstructed; Finding 3
69 | 179 | 96.6% | 96.4–96.5% | DEFINITION-DEPENDENT | within 0.1–0.2 pp; Finding 3
70 | 180 | dissonance lasts one minim 91.8% | 92.0% (9,019) | DIFFERS (MINOR) | same as row 12; Finding 1
71 | 180 | one quarter 8.0% | 7.9% (771) | AGREES | borderline; pre-normalization it was 8.0%
72 | 181 | arrival on the following strong minim 99.2% | 9,734 / 9,806 = 99.3% (quarter 0 or 4 of the bar) | AGREES | 6,083 + 3,651
73 | 181 | downbeat 6,083 | Beat = 1: 6,083 | AGREES |
74 | 181 | mid-bar 3,640 | Beat = 5: 3,651 | DIFFERS (MINOR) | the motet's 11 beat-5 arrivals; Finding 1
75 | 181–182 | ratio 1.67 : 1 | 6,083 / 3,651 = 1.67 | AGREES |
76 | 185 | plain resolution 83.4% | 8,195 / 9,806 = 83.6% (figures −1:4 and −2:4); 83.9% if any single-note figure counts | DIFFERS (MINOR) | Finding 1
77 | 185 | 6,904 falling a semitone | 6,913 (−1:4) | DIFFERS (MINOR) | the motet's 9; Finding 1
78 | 185 | 1,278 a tone | 1,282 (−2:4) | DIFFERS (MINOR) | the motet's 4; Finding 1
79 | 187–188 | lower-neighbour pair and variants ~13% | 13.4% (three-note figures of shape −1/−2, −3/−4, −1/−2); 10.5% strictly (x, x−2, x); 16.1% for all non-plain figures | DEFINITION-DEPENDENT | "~13%" matches the loose reading; Finding 4
80 | 189 | 14 commonest figures cover 98.2% | 98.3% (cumulative at 14 = 9,643) | AGREES | borderline, 0.1 at printed precision
81 | 190 | held anticipation 20 events, 0.2% | 20 (0.20%) | AGREES |
82 | 194 | kernel voice is lowest in 4,620 of 9,806 | 4,620 | AGREES |
83 | 194 | 47.1% | 47.11% | AGREES |
84 | 195 | free lowest voice 5,186 | 5,186 | AGREES |
85 | 195 | falls a 5th 2,523 | 2,523 | AGREES |
86 | 195 | rises a 4th 553 | 553 | AGREES |
87 | 196 | bassizans 59.3% | 3,076 / 5,186 = 59.31% | AGREES |
88 | 196 | steps up to the 6th degree 20.3% | 1,054 / 5,186 = 20.32% | AGREES |
89 | 198 | enters from rest 9.7% | 501 = 9.66% | AGREES |
90 | 198 | steps down 4.3% | 224 = 4.32% | AGREES |
91 | 199 | 1,054 of 1,054 arrival sonorities contain a sixth | 1,054 of 1,054 contain pitch class 8 or 9 above the final | AGREES |
92 | 199 | 3 contain a second | 3 contain 1 or 2 | AGREES |
93 | 209 | complete triad 4,021 | 4,021 | AGREES |
94 | 209 | 41.0% | 41.01% | AGREES |
95 | 210 | third only 1,524 | 1,524 | AGREES |
96 | 210 | 15.5% | 15.54% | AGREES |
97 | 211 | fifth only 685 | 685 | AGREES |
98 | 211 | 7.0% | 6.99% | AGREES |
99 | 212 | unison/octave only 509 | 509 | AGREES |
100 | 212 | 5.2% | 5.19% | AGREES |
101 | 213 | other 3,067 | 3,067 | AGREES |
102 | 213 | 31.3% | 31.28% | AGREES |
103 | 215 | [0+5+7] ×796 | 796 | AGREES |
104 | 215 | [0+5+8] ×377 | 377 | AGREES |
105 | 215 | [0+4+9] ×338 | 338 | AGREES |
106 | 215 | [0+8] ×328 | 328 | AGREES | the commonest four inside "other", in that order
107 | 217 | 65.7% phrase-final (6,441) | 6,441 = 65.68% | AGREES |
108 | 217–218 | only 57 followed by a full stop | 57 | AGREES |
109 | 221 | 63.0% of preparations do not complete | 16,727 / (16,727 + 9,806) = 63.04% | AGREES |
110 | 221 | 16,725 evaded against 9,806 | 16,727 against 9,806 | DIFFERS (MINOR) | same as row 54
111 | 226 | cantizans deflected 5,124 | 5,125 | DIFFERS (MINOR) | Finding 1
112 | 226 | 30.6% | 30.64% | AGREES |
113 | 227 | lower voice rests 3,867 | 3,867 | AGREES |
114 | 227 | 23.1% | 23.12% | AGREES |
115 | 228 | lower voice leaps 3,866 | 3,867 (all `lower-leaps(…)` kinds) | DIFFERS (MINOR) | Finding 1
116 | 228 | 23.1% | 23.12% | AGREES |
117 | 229 | lower voice steps up 2,442 | 2,442 | AGREES |
118 | 229 | 14.6% | 14.60% | AGREES |
119 | 230 | lower voice restruck 1,168 | 1,168 | AGREES |
120 | 230 | 7.0% | 6.98% | AGREES |
121 | 231 | stops / irregular / cantizans rests 258 | 148 + 88 + 22 = 258 | AGREES |
122 | 231 | 1.5% | 1.54% | AGREES |
123 | 237 | final 42.4% | 4,154 = 42.36% | AGREES |
124 | 237 | 5th above 23.2% | 2,275 = 23.20% | AGREES |
125 | 237 | 4th above 15.7% | 1,544 = 15.75% | AGREES |
126 | 237 | 2nd 4.8% | 470 = 4.79% | AGREES |
127 | 237 | minor 3rd 4.3% | 425 = 4.33% | AGREES |
128 | 237–238 | minor 7th 3.8% | 376 = 3.83% | AGREES |
129 | 238 | 6th 2.4% | 231 = 2.36% | AGREES |
130 | 238 | everything else under 2% | largest remaining: minor 6th 1.64%, major 3rd 1.63% | AGREES |
131 | 242–243 | In duplicibus minoribus: 34% on the 4th degree vs 36% on the final | — | NOT RECOMPUTABLE | no Mass identity in the CSVs
132 | 243–244 | Gia fu chi m'ebbe cara: 25 on the 5th vs 21 on the final | — | NOT RECOMPUTABLE | same
133 | 246–247 | last suspension cadence on the final in 967 of 1,276 | 967 of 1,276 (no movement has two rows at its last tick) | AGREES |
134 | 247 | 75.8% | 75.78% | AGREES |
135 | 248 | 43 movements contain no suspension cadence | 1,319 − 1,276 = 43 | AGREES |
136 | 248–249 | the very last arrival is often a plagal-type extension (lowest voice falling a fourth) | among the last cadence row of each of 1,316 movements, BassMotion = falls-4th in 75 (5.7%); steps-down 29.5%, falls-5th 22.4%, held 20.1% | DEFINITION-DEPENDENT | "arrival" and "often" are not pinned down; the cadence rows do not support "often"; Finding 5
137 | 252 | inter-cadence gap median 32 quarters | 32 | AGREES |
138 | 252 | p10 = 12 | 12 | AGREES |
139 | 252 | p90 = 88 | 88 | AGREES |
140 | 252 | max 300 | 300 | AGREES |
141 | 253 | n = 8,530 | 8,530 (= 9,806 − 1,276; two gaps are zero, two cadences at one tick) | AGREES |
142 | 253 | median rate 2.0 per 100 quarters | 2.016 | AGREES |
143 | 253–254 | same degree 31.6% | 2,694 / 8,530 = 31.58% | AGREES |
144 | 268–269 | only 53 of 1,319 movements have a rank-6 voice | 53 | AGREES |
145 | 278 | outer-top: 1,319 voices | 1,319 | AGREES |
146 | 278 | median span 12 semitones | 12 | AGREES |
147 | 278 | E3..A5 | 52..81 = E3..A5 | AGREES |
148 | 278 | 9,121 phrases of ≥ 4 notes | 9,121 | AGREES |
149 | 287 | new outer-bottom within-phrase intervals 111,047 | 111,047 | AGREES |
150 | 288 | repeated notes 9.5% | 9.52% | AGREES |
151 | 289 | step motion 60.3% | 60.31% | AGREES |
152 | 290 | fourths 9.0% | 9.05% | AGREES |
153 | 291 | fifths 9.4% | 9.44% | AGREES |
154 | 293–294 | fourths and fifths take 18.4% of the bottom's motion | 18.49% | AGREES | borderline; 9.05 + 9.44 rounds to 18.5, the document adds the rounded 9.0 + 9.4
155 | 302 | 624,804 within-phrase intervals | 624,804 | AGREES |
156 | 302–303 | = 670,523 − 45,719 | arithmetic holds | AGREES |
157 | 307 | repeat 11.5% | 11.45% | AGREES |
158 | 307 | step 67.4% | 67.40% | AGREES |
159 | 307 | 3rd 10.9% | 10.90% | AGREES |
160 | 307 | 4th 5.3% | 5.32% | AGREES |
161 | 307 | 5th 4.0% | 3.94% | AGREES |
162 | 307 | 6th 0.15% | 0.140% (821 + 55 = 876) | AGREES | within tolerance, but 0.14 is the correct two-decimal figure
163 | 307 | 8ve 0.85% | 0.85% (5,325) | AGREES |
164 | 307 | 7th/tritone ~0.00% | 4 of 624,804 = 0.0006% | AGREES |
165 | 313 | outer-top n = 136,642 | 136,642 | AGREES |
166 | 313 | 11.8 / 72.3 / 10.1 / 3.6 / 1.6 / 0.2 / 0.37 | 11.82 / 72.28 / 10.14 / 3.57 / 1.65 / 0.16 / 0.37 | AGREES | all seven cells
167 | 314 | internal n = 377,115 | 377,115 | AGREES |
168 | 314 | 11.9 / 67.7 / 11.3 / 4.9 / 3.2 / 0.1 / 0.92 | 11.88 / 67.72 / 11.32 / 4.85 / 3.16 / 0.15 / 0.92 | AGREES | all seven cells
169 | 315 | outer-bottom n = 111,047 | 111,047 | AGREES |
170 | 315 | 9.5 / 60.3 / 10.4 / 9.0 / 9.4 / 0.1 / 1.21 | 9.52 / 60.31 / 10.42 / 9.05 / 9.44 / 0.05 / 1.21 | AGREES | all seven cells
171 | 318–319 | fourths + fifths 5.2% / 8.1% / 18.4% | 5.21 / 8.01 / 18.49 | AGREES | see row 154
172 | 319 | step 72.3 → 67.7 → 60.3 | 72.28 / 67.72 / 60.31 | AGREES |
173 | 324 | 1 direct tritone | 1 (Kyrie_101, rank 0, 71→77) | AGREES |
174 | 324 | 3 direct sevenths | 3 (Credo_55_a 57→67; Kyrie_65 71→60; Kyrie_99 55→65) | AGREES |
175 | 325 | 2 beyond-octave leaps | 2 (Credo_85_e 62→77; Sanctus_06_c 55→70) | AGREES |
176 | 325 | six events, 0.001% | 6 = 0.00096% | AGREES |
177 | 327 | octave up ×3,862 | 3,862 | AGREES |
178 | 327 | octave down ×1,463 | 1,463 | AGREES |
179 | 327 | ascending 2.6× | 2.64 | AGREES |
180 | 328 | minor 6th up ×814 | 814 | AGREES |
181 | 328 | minor 6th down ×7 | 7 | AGREES |
182 | 328–329 | ascending-minor-6th rule 99.1% | 814 / 821 = 99.15% | AGREES |
183 | 330 | major 6th up ×54 | 54 | AGREES |
184 | 330 | major 6th down ×1 | 1 | AGREES |
185 | 331 | steps 47.2% up / 52.8% down | 198,700 / 222,414 = 47.2 / 52.8 | AGREES |
186 | 331 | leaps 54.1% up / 45.9% down | leaps of a 4th or more: 34,637 / 29,429 = 54.1 / 45.9; leaps of a 3rd or more: 59,823 / 72,343 = 45.3 / 54.7 | DEFINITION-DEPENDENT | "leap" is not defined here; the direction reverses if thirds count; Finding 6
187 | 335 | leap ≥ 4th with a following note n = 54,651 | 54,651 | AGREES |
188 | 335 | opposite direction 76.4% | 76.39% | AGREES |
189 | 336 | by step 51.9% | 51.94% | AGREES |
190 | 336 | opposite step 45.3% | 45.26% | AGREES |
191 | 340 | 4th n = 29,061 | 29,061 | AGREES |
192 | 340 | 50.3% | 50.32% | AGREES |
193 | 341 | 5th n = 19,632 | 19,632 | AGREES |
194 | 341 | 33.2% | 33.21% | AGREES |
195 | 342 | minor 6th n = 821 | 821 | AGREES |
196 | 342 | 70.4% | 70.40% | AGREES |
197 | 343 | octave n = 5,076 | 5,076 | AGREES |
198 | 343 | 58.8% | 58.79% | AGREES |
199 | 345 | ascending leaps recover by opposite step 50.7% | 31,664 ascending: 50.7% | AGREES |
200 | 345 | descending 37.8% | 22,987 descending: 37.8% | AGREES |
201 | 350 | consecutive same-direction leaps 3,788 | 3,788 (both intervals ≥ a 3rd, same sign) | AGREES |
202 | 350 | 0.61% of intervals | 0.606% | AGREES |
203 | 351 | −3,−4 ×969 | 969 | AGREES |
204 | 351 | −4,−3 ×696 | 696 | AGREES |
205 | 351 | +4,+3 ×500 | 500 | AGREES |
206 | 351 | −5,−7 ×312 | 312 | AGREES |
207 | 353 | 9,121 top-voice phrases of ≥ 4 notes | 9,121 | AGREES |
208 | 354 | maximum touched once 57.6% | 57.6% | AGREES |
209 | 354 | twice 25.1% | 25.1% | AGREES |
210 | 354 | three or more 17.3% | 17.3% | AGREES |
211 | 354 | at most twice 82.7% | 82.7% | AGREES |
212 | 355 | minimum touched once 64.3% | 64.3% | AGREES |
213 | 356 | peak median position 0.286 | 0.286 (time, first touch) | AGREES |
214 | 356 | 27.4% of maxima in the first tenth | 27.4% (time position < 0.1) | AGREES |
215 | 357 | minimum's median position 0.46 | 0.459 | AGREES |
216 | 358 | 22.0% in the first decile | 22.0% | AGREES |
217 | 358 | 18.1% in the last decile | 18.1% (first touch of the minimum at time position ≥ 0.9) | AGREES |
218 | 363 | leaves its peak by step 71.7% | 71.7% (departure from the LAST touch of the maximum; from the first touch 63.7%) | AGREES |
219 | 363 | approach: step 46.9% | 46.9% (approach to the FIRST touch) | AGREES |
220 | 363 | phrase-initial 22.1% | 22.1% | AGREES |
221 | 363 | leap 18.1% | 31.0% (approach to the first touch by leap; the analyzer's own phrase_extrema.csv MaxApproach column also gives 31.0%) | DIFFERS (MATERIAL) | 46.9 + 22.1 + 18.1 = 87.1, not 100; Finding 7
222 | 364 | leaves its minimum by step 50.3% | 50.3% (from the last touch) | AGREES |
223 | 364 | minimum is the phrase's last note 23.4% | 23.4% | AGREES |
224 | 365 | successive maxima higher 33.5% | 33.5% | AGREES |
225 | 365 | same 34.5% | 34.5% | AGREES |
226 | 365 | lower 31.9% | 31.9% | AGREES |
227 | 365 | n = 7,803 | 7,803 (consecutive qualifying phrases of the same top voice) | AGREES |
228 | 366 | median move 2 semitones | 2 (median of the absolute move, zeros included; 3 if zeros excluded) | AGREES |
229 | 367 | the movement's highest phrase is its first in 43.7% of movements | 578 / 1,319 = 43.8% (among phrases of ≥ 4 notes); 551 / 1,319 = 41.8% among all phrases | AGREES | borderline; 577 would give 43.7
230 | 367 | median position 0.17 | 0.167 as index among ALL the voice's phrases; 0.143 as index among qualifying phrases; 0.225 as time of the first ceiling touch | DEFINITION-DEPENDENT | the 43.7% uses qualifying phrases, the 0.17 all phrases; Finding 8
231 | 368 | ceiling touched a median of 3 times | 3 | AGREES |
232 | 368 | once only in 357/1,319 | 357 | AGREES |
233 | 369 | reached within a single phrase in 500/1,319 | 500 | AGREES |
234 | 369 | at median position 0.22 | 0.225 (time of first touch within the voice's own span; 0.281 against the movement's span) | AGREES |
235 | 370 | phrase-final approach, all voices: by step 65.3% | 65.3% over all 45,549 phrases of ≥ 2 notes (65.7% over the 45,026 phrases of ≥ 4 notes) | AGREES | population not stated; matches the all-phrases reading
236 | 370 | descending step 34.5% | 34.5% (all phrases) | AGREES |
237 | 371 | repeated note 9.0% | 9.0% (all phrases) | AGREES |
238 | 387 | outer-top: 9,121 / 57.6 / 82.7 / 0.278 / 0.286 / 39.3 / 23.4 / 9.0 / 80.6 / 34.3 / 10.4 | 9,121 / 57.6 / 82.7 / 0.278 / 0.286 / 39.3 / 23.4 / 9.0 / 80.6 / 34.3 / 10.4 | AGREES | all 11 cells, recomputed from notes.csv; the CSV is quoted correctly
239 | 388 | internal: 26,537 / 53.8 / 79.2 / 0.286 / 0.286 / 44.6 / 29.9 / 11.1 / 67.7 / 35.1 / 21.2 | 26,537 / 53.8 / 79.2 / 0.286 / 0.286 / 44.6 / 29.9 / 11.1 / 67.7 / 35.1 / 21.2 | AGREES | all 11 cells
240 | 389 | outer-bottom: 9,368 / 52.5 / 79.9 / 0.273 / 0.273 / 58.3 / 45.9 / 2.0 / 45.4 / 34.4 / 52.6 | 9,368 / 52.5 / 79.9 / 0.273 / 0.273 / 58.3 / 45.9 / 2.0 / 45.4 / 34.4 / 52.6 | AGREES | all 11 cells
241 | 393 | the two peak measures disagree on 29,642 of 45,026 phrases | 29,726 (exact inequality); 29,710 (at three decimals); 28,789 (at two decimals) | DIFFERS (MINOR) | no rounding rule reproduces 29,642; Finding 9
242 | 393 | 45,026 phrases | 45,026 | AGREES |
243 | 410–411 | cost 7,836 internal phrases: 18,701 against 26,537 | 26,537 − 18,701 = 7,836; 26,537 confirmed | AGREES | 18,701 is the retired script's figure, not recomputable
244 | 414 | 9,121 / 26,537 / 9,368 | 9,121 / 26,537 / 9,368 | AGREES |
245 | 418–419 | 53.8% against 57.6%; peak 0.286 for either | 53.8 / 57.6; 0.286 / 0.286 | AGREES |
246 | 424 | leaps onto the final 10.4 / 21.2 / 52.6 | 10.4 / 21.2 / 52.6 | AGREES |
247 | 425 | minimum at the edge 39.3 / 44.6 / 58.3 | 39.3 / 44.6 / 58.3 | AGREES |
248 | 426 | at the last note 23.4 / 29.9 / 45.9 | 23.4 / 29.9 / 45.9 | AGREES |
249 | 427 | cadential step 80.6 / 67.7 / 45.4 | 80.6 / 67.7 / 45.4 | AGREES |
250 | 431–432 | bottom voice leap onto the final now 52.6%, cadential step 45.4% | 52.6 / 45.4 | AGREES |
251 | 437 | outer-top voices 1,319 | 1,319 | AGREES |
252 | 437 | span 12 [3..19] | 12 [3..19] | AGREES |
253 | 437 | E3 .. A5 | E3..A5 | AGREES |
254 | 437 | tessitura 7 | 7 (median P90 − P10, time-weighted) | AGREES |
255 | 438 | internal voices 3,671 | 3,671 | AGREES |
256 | 438 | 14 [3..19] | 14 [3..19] | AGREES |
257 | 438 | F2 .. G5 | 41..79 = F2..G5 | AGREES |
258 | 438 | 8 | 8 | AGREES |
259 | 439 | outer-bottom voices 1,319 | 1,319 | AGREES |
260 | 439 | 14 [0..20] | 14 [0..20] | AGREES |
261 | 439 | E2 .. C5 | 40..72 = E2..C5 | AGREES |
262 | 439 | 10 | 10 | AGREES |
263 | 441–442 | a voice's compass is "a 9th to a 10th" — median 14 for every position but the top, which is 12 | medians 12 / 14 / 14; but 12 semitones is an octave and 14 a major 9th | AGREES on the numbers | the interval names misdescribe them; Finding 10
264 | 442–444 | the 80% band is "a 5th to an octave": 7 at the top, 10 at the bottom | medians 7 / 8 / 10 semitones = a 5th to a minor 7th | AGREES on the numbers | the interval name misdescribes them; Finding 10
265 | 445 | extreme spans 0 and 20 are single movements | span 0: 1 voice (the two-voice Credo's "bass", 12 notes); span 20: 1 voice | AGREES |
266 | 450–451 | every rank 1–7 has median span 14, rank 0 has 12 | rank 0: 12; ranks 1–7: 14 each | AGREES |
267 | 1020 | §10 item 1: 96.6% | = §2.3 (rows 68–69) | AGREES with §2 | both rest on the same reconstruction
268 | 1021 | 91.8% | = §2.3 line 180, which the data now puts at 92.0% | AGREES with §2 | both stale, Finding 1
269 | 1021 | 99.2% | = §2.3 | AGREES |
270 | 1022 | item 2: 81.8% | = §2.2 | AGREES |
271 | 1023 | 14.5% | = §2.2 | AGREES |
272 | 1023 | 3.7% | = §2.2 | AGREES |
273 | 1024 | item 3: plain 83.4% | = §2.4 line 185, which the data now puts at 83.6% | AGREES with §2 | both stale, Finding 1
274 | 1024 | ~13% | = §2.4 | AGREES |
275 | 1025 | 98.2% | = §2.4 | AGREES |
276 | 1026 | item 4: 59.3% | = §2.5 | AGREES |
277 | 1027 | 20.3% | = §2.5 | AGREES |
278 | 1027 | 9.7% | = §2.5 | AGREES |
279 | 1028 | 4.3% | = §2.5 | AGREES |
280 | 1028 | 47.1% | = §2.5 | AGREES |
281 | 1032 | item 5: evasion 0.63 | 63.04% | AGREES |
282 | 1033 | item 6: 42.4 / 23.2 / 15.7 | = §2.8 | AGREES |
283 | 1035 | item 7: median 4 bars (32 quarters) | = §2.9 | AGREES |
284 | 1035 | 2.0 per 100 quarters | = §2.9 | AGREES |
285 | 1036 | 31.6% | = §2.9 | AGREES |
286 | 1039–1040 | item 8: step 67.4, repeat 11.5, third 10.9, 4th 5.3, 5th 4.0, octave 0.85 | = §3.1 | AGREES |
287 | 1040–1042 | 5.2 / 8.1 / 18.4; 72.3 / 67.7 / 60.3 | = §3.1 | AGREES |
288 | 1044 | item 9: no direct tritones or sevenths — 4 events in 624,804 | 1 tritone + 3 sevenths = 4; §3.1's "six events" adds the 2 beyond-octave leaps | AGREES | the two counts are of different things; a reader comparing them needs the note
289 | 1044–1045 | minor sixths ascend 99.1% | = §3.1 | AGREES |
290 | 1045 | octave leaps prefer ascent 2.6:1 | = §3.1 | AGREES |
291 | 1046 | item 10: 76.4% | = §3.2 | AGREES |
292 | 1047 | 70.4% / 58.8% / 33.2% | = §3.2 | AGREES |
293 | 1049 | item 11: once 57.6% | = §3.3 | AGREES |
294 | 1049 | median 0.286 of elapsed time, 0.278 by note ordinal | = §3.3 / §3.4 | AGREES |
295 | 1050 | left by step 71.7% | = §3.3 | AGREES |
296 | 1052 | item 12: median 3 touches | = §3.3 | AGREES |
297 | 1053 | item 13: compass "a 9th to a 10th", median 14 semitones; tessitura "a 5th–octave" | median 14 for the lower positions, 12 for the top; the interval names are off as in rows 263–264 | AGREES on the numbers | Finding 10

## Findings

1. **§2's cadence counts were not re-quoted after the 2026-10-24 re-run (lines 100–101, 151, 153, 180, 181, 185, 226, 228; and 76, 144).** The document says the re-run "left every count and every headline figure unchanged at printed precision". The data say otherwise, in a consistent direction: the plain stepwise arrivals are 44,718 (document 44,757), of which 7,060 are phrase-final or at a stop (7,065); the evaded preparations are 16,727 (16,725), with cantizans deflected 5,125 (5,124) and lower-voice leaps 3,867 (3,866); the plain resolution figures are 6,913 falling a semitone and 1,282 a tone (6,904 and 1,278), making the plain share 83.6% (83.4%); mid-bar arrivals are 3,651 (3,640); the one-minim suspension share is 92.0% (91.8%, also quoted in the §1.1 table and §10 item 1); and slices.csv holds 297,556 slices (297,565). The motet accounts for the changes I could trace exactly: it has 20 completed suspension cadences, 18 of them two quarters long, 9 with figure −1:4 and 4 with −2:4, 11 arriving on beat 5; subtract those and the document's 91.8%, 6,904, 1,278 and 3,640 come back exactly. So the figures were measured before the motet's ticks were doubled, and the sentence claiming nothing changed is wrong for this section. None of the changes alters a conclusion; all are MINOR.

2. **The 384-tick phrase count is 45,694, not 45,671 (line 143).** The only within-voice gaps between 192 and 383 ticks in today's notes.csv are 25 gaps of exactly 192 ticks, so a rest threshold of 384 can remove exactly 25 phrases from 45,719. The document's 45,671 cannot be produced from the current data by any threshold rule; it is probably another pre-re-run figure. MINOR.

3. **The strong-minim strike count is reconstructed, not read (lines 178–179).** The cadence rows carry only the arrival's tick and beat. I located the dissonance by stepping back from the arrival through the ornament figure (units of 96 ticks, verified against notes.csv) and the suspension length. That gives 9,457 strikes on quarter 0 or 4 of the bar, or 9,463 allowing for triplet rounding, i.e. 96.4–96.5%, against the document's 9,473 and 96.6%. The remaining ten cases could be a different treatment of the 3/2 bars (where most strikes fall on the bar's second minim) or of the few triplet-length suspensions. DEFINITION-DEPENDENT; the conclusion "near-invariant" stands.

4. **"Lower-neighbour pair and its variants ~13%" depends on what a variant is (lines 187–188).** Three-note figures of the shape (step below, third below, step below the final) are 13.4% of cadences; the strict (x, x−2, x) shape alone is 10.5%; all non-plain figures together are 16.1%. The document's "~13%" matches the loose reading. DEFINITION-DEPENDENT.

5. **"The very last arrival of all is often a plagal-type extension" is not supported by the cadence rows (lines 248–249).** Taking the last cadence row of each movement (1,316 movements have one), the lowest voice falls a fourth in 75 of them, 5.7%; it steps down in 29.5%, falls a fifth in 22.4%, is held in 20.1%. If the plagal extension is not itself a cadence row, the claim is outside the data; if it is, "often" is wrong. DEFINITION-DEPENDENT, and worth a rewording.

6. **"Leaps 54.1% up / 45.9% down" holds only if a leap is a fourth or more (line 331).** Counting thirds as leaps, the split reverses: 45.3% up, 54.7% down, because thirds (10.9% of all intervals) descend more than they rise. §3.2 next door uses "leap ≥ 4th" for recovery but includes thirds in its "consecutive same-direction leaps" (the −3,−4 pairs). The sentence should say which it means. DEFINITION-DEPENDENT.

7. **The peak-approach "leap 18.1%" is wrong; it is 31.0% (line 363).** The three stated approach shares (step 46.9%, phrase-initial 22.1%, leap 18.1%) sum to 87.1%, not 100%. Recomputed from notes.csv, and read straight from the analyzer's own phrase_extrema.csv MaxApproach column, the top voice reaches its peak by leap in 31.0% of phrases. 18.1% is a different quantity (the share of peaks LEFT by leap, measured at the first touch, and also the share of minima in the last decile), so it looks like a copying slip. A reader would conclude the peak is approached by leap about half as often as it is; MATERIAL. A related note, not a defect: in the same sentence "leaves its peak by step 71.7%" is measured at the LAST touch of the peak while the approach figures are measured at the FIRST touch; both reproduce, but the text does not say so.

8. **The highest-phrase position 0.17 and the 43.7% use different phrase populations (line 367).** "The movement's highest phrase is its first" holds in 578 of 1,319 movements (43.8%) when only phrases of four or more notes are counted, and in 551 (41.8%) when every phrase counts; the median position of the first highest phrase is 0.143 by the first count and 0.167 by the second. The document's 43.7% matches the first, its 0.17 the second. DEFINITION-DEPENDENT.

9. **The peak-measure disagreement count does not reproduce (line 393).** The time-position and note-index measures differ on 29,726 of 45,026 phrases exactly, 29,710 at three decimals, 28,789 at two; the document's 29,642 is not reached by any rounding I tried. The point of the sentence (they differ on about two-thirds of phrases) survives. MINOR, probably another pre-re-run figure.

10. **Interval names in §3.5 and §10 item 13 do not match their semitone counts (lines 441–444, 1053).** Twelve semitones is an octave and fourteen a major ninth, so medians of 12 and 14 describe "an octave to a ninth", not "a 9th to a 10th". Likewise the tessitura medians of 7, 8 and 10 semitones run from a fifth to a minor seventh, not "a 5th to an octave". The numbers themselves are right. Defect in the prose.

11. **The "2-3 (cantizans below)" label does not fit 234 of its 2,048 rows (line 159), and notes.csv carries no spelling (line 111).** In cadences.csv, 234 of the TwoThree cadences have CantizansAbove = True, so "cantizans below" is a description of most, not all, of the form. Separately, the Name column of notes.csv uses one fixed enharmonic per pitch class (only C#, Eb, F#, Ab, Bb ever appear, in kern and MIDI alike), so the claim that spelling is present on 1,318 movements, while probably true of the kern files, is not checkable from the dump and the dump should not be taken as spelled. Observations, not errors in the numbers.

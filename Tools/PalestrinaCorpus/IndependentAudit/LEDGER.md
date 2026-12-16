# Audit ledger — ISS-166 independent audit, 2026-10-24

One row per round-1 finding, with the round-2 verdict. CONFIRMED = the document is wrong as
printed; REFUTED = the document is right; UNDECIDED = the document does not pin down a definition
and reasonable readings disagree. Severity: MATERIAL = a reader relying on the figure would
conclude something different; MINOR = the figure is wrong but the conclusion stands. "Ruling"
is filled in as he decides each one. Document "C" = PALESTRINA_CORPUS_HEURISTICS.md,
"T" = PALESTRINA_TENSION_HEURISTICS.md, "P" = PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md,
"H" = PALESTRINA_STYLE_IMPLEMENTATION_HANDOFF.md.

## cadence-and-line (§1–§3, §10 items 1–13) — 297 rows: 266 agree, 17 differ, 6 definition-dependent, 8 not recomputable

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| CL-1 | C 76, 100–101, 144, 151, 153, 180–181, 185, 226, 228; §10 item 1 | §2's cadence counts and the one-minim share (91.8%) are the pre-2026-10-24 values; current: 44,718 plain arrivals, 7,060 final, 16,727 evaded, 5,125 / 3,867, 6,913 / 1,282 → plain 83.6%, mid-bar 3,651, one-minim 92.0%, 297,556 slices. The §1.1 sentence "every count unchanged" is wrong for §2. Verifier reproduced seven of the old figures to the unit by re-framing the motet's 20 cadences. | CONFIRMED | MINOR | |
| CL-2 | C 142–143, 511 | 384-tick phrase count is 45,694, not 45,671 (the old count: 25 kern gaps + the motet's gaps at half scale). | CONFIRMED | MINOR | |
| CL-3 | C 178–179 | Strong-minim strike 96.6% (9,473) reconstructs as 96.4–96.5% (9,452–9,463); 3/2 bars not covered by the definition. | UNDECIDED | none | |
| CL-4 | C 187–188 | "lower-neighbour pair and its variants ~13%": plain reading 13.4%, the tilde covers it. | REFUTED | — | |
| CL-5 | C 248–249 | "the very last arrival of all is often a plagal-type extension": last-cadence bass falls a 4th in 5.7% (9.7% by the final onset); not "often". | CONFIRMED | MATERIAL (sentence only; no figure or §10 item rests on it) | |
| CL-6 | C 331 | "leaps 54.1% up / 45.9% down" is exact only for leaps ≥ 4th; with thirds 45.3 / 54.7. Needs the definition stated. | UNDECIDED | MINOR | |
| CL-7 | C 363 | Peak approached by leap is 31.0%, not 18.1% (the three shares printed sum to 87.1%); 18.1% is a different quantity. | CONFIRMED | MATERIAL | |
| CL-8 | C 367 | 43.7% is over phrases ≥ 4 notes (576/1,319); the median position 0.17 is over all phrases (0.143 qualifying). Two populations in one sentence. | CONFIRMED | MINOR | |
| CL-9 | C 393 | 29,642 disagreeing phrases not reproduced exactly (29,643 under one rounding rule; 29,726 exact). | UNDECIDED | MINOR | |
| CL-10 | C 441–444, 1053 | Interval names wrong for the semitone counts: medians 12 / 14 = an octave to a ninth (not "a 9th to a 10th"); tessitura 7 / 8 / 10 = a fifth to a minor seventh (not "a 5th to an octave"). | CONFIRMED | MINOR | |
| CL-11 | C 159, 111 | "2-3 (cantizans below)" label: REFUTED (the notes confirm the cantizans is below in every checkable row; the CantizansAbove column is the oddity). The dump carries one fixed spelling per pitch class: an observation, not a document error. | REFUTED / observation | — | |

Not recomputable (8): the 101-Mass count and per-Mass profiles (no Mass identity in any CSV), the spelling and ficta claims (no kern tokens in the dump), the motet's 2.8% / 1.5 points / 19% (need both encodings).

## sonority-sequence (§18) — 113 rows: 99 agree, 4 differ, 6 definition-dependent, 4 not recomputable

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| SS-1 | C 2556–2557, 2563, 2622 | The three per-mode ranges are averages over movements, not pooled shares; the text does not say so (pooled: 0.95–1.15 / 16.99–18.00 / 37.14–39.66). Conclusions hold either way. | CONFIRMED | MINOR | |
| SS-2 | C 2622 | "errors of 0.7–1.3" on the per-mode fifth-class share cannot be reproduced under any error model tried (0.25–0.87); the error model is unstated. | CONFIRMED | MINOR | |
| SS-3 | C 2543 | "zero analyzer refusals" sits beside 176 unnamed classes (20,883 entries) plus 14 "?" classes (131 entries), 6.31% of skeleton time; right if "refusal" means no analysis returned, wrong if it means no name. | UNDECIDED | MINOR | |
| SS-4 | C 2524–2527 vs 534–536 | §18.1's deletion counts come from the 2026-08-19 run; the real drift against today's grammar is irregular-hold +67, passing +2, suspension +1 (about 0.06%). The 517-suspension gap the auditor named is a counting-unit difference (events vs substituted notes: 516 notes are both appoggiatura and suspension), not vintage. | CONFIRMED (magnitude corrected) | MINOR | |
| SS-5 | C 2533–2534 | 233,100 − 15,461 ≠ 202,178 as printed; right because each absorption removes two entries. One clause needed. | CONFIRMED | MINOR | |
| SS-6 | C 2552 | "C Major↔G Major (282 chains)" is length ≥ 4 only; all lengths 866; the restriction is not carried. | CONFIRMED | MINOR | |
| SS-7 | C 2565–2566 | "a fourth statement is a one-in-two-hundred event": exactly four 1 in 194, four or more 1 in 139. | UNDECIDED | MINOR | |
| SS-8 | — | The motet is at half scale in the August §18 files (436 of 233,100 entries); the "unknown" rows of two CSVs describe it. A record, not a defect. | CONFIRMED (record) | none | |
| SS-9 | C 2523–2528 | All nine deletion/substitution counts of §18.1 lack an event-level §18 file; checkable only across the vintage gap. | CONFIRMED (restated) | MINOR | |
| SS-10 | C 2540–2543 | "C Major Seventh" appears under two root-basis tags (355 rows, 354 names); the analyzer's name is not by itself the class identity. | CONFIRMED | MINOR | |
| SS-11 | C 2589–2592 | The M5 rule (111 semibreve repeats) is not written down; windows must start at any note boundary (the literal semibreve grid gives 103). | CONFIRMED | MINOR | |
| SS-12 | — | §10 does not quote §18. | note | none | |

## requote-and-prose (reading audit: §10 vs sections, P and H vs the heuristics, cross-quotes, prose arithmetic, the 17 earlier defects) — 160 §10 figures, 118 plan figures, 61 handoff figures, 34 cross-quotes, 96 arithmetic checks

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| RP-1 | C 930, §10 item 34 (C 1122), P 201 | "median five bars" for a reduced-texture section: the measured median is 20 quarters = 2.5 bars of 4/2 (minimum exactly 16 q). Five bars is the old 4/4 reading. A texture planner would rest voices twice as long as the corpus. | CONFIRMED | MATERIAL | |
| RP-2 | H §6 (187–200), §7 (213–222, 240), 267–268 | The handoff's "what comes next" and "what is blocked" sections quote the 37-movement corpus throughout (bass approach 63/16/11 vs 59.3/20.3/9.7; lag grid; entry intervals; constraint 15; the whole texture-planner list; the tension figures; the diminished triad "blocked until measured"; suspension/hold tensions). No historical marker anywhere. A new session starting there would build on the retired corpus. | CONFIRMED | MATERIAL | |
| RP-3 | C 1294–1297 | §13.1 opens with 37-movement figures ("13.2 per movement", "the 687 evaded arrivals") in front of a table saying 16,631 (file 16,633) and prose saying 7.7 per movement. | CONFIRMED | MATERIAL (sentence) | |
| RP-4 | C 1387–1389 vs 1370–1379 | Prose under Table 1 describes the table it replaced (2.52–2.61 / 3.49 / 3.06 vs the table's 2.54–2.63 / 3.43 / 3.05). | CONFIRMED | MINOR | |
| RP-5 | C 1492–1500 | Table 4's imitative/free split (24,664 / 20,633) is at the retired four-bar window; today's file reads 26,490 / 18,807 at the eight-bar clustering. Shares move ≤ 1.1 pt; "imitative entries wait longer" survives (48.0 vs 37.5). | CONFIRMED | MINOR | |
| RP-6 | C 1071 vs 608, P 259 | §10 item 19's tactus-syncope range "4.3–7.1" matches nothing; §5 says 7.3 / 6.6 / 4.4 (plan quotes 4.4–7.3 correctly). | CONFIRMED | MINOR | |
| RP-7 | T 570, 616 vs C 734, 1630; T 547 | Diminished first-inversion share: the data give 90.18% today (90.20% in the pre-re-read frame), so the tension document's 90.2% is RIGHT and the 2026-08-16 "correction" to 90.3% in C 734 / C 1630 (card item 14) went the wrong way. T 547's "3.8% of all sounding time" should be "of triad time" (2.2% of sounding time). [Open: the dissonance-rhythm-sonority round-1 auditor read 90.3% as unchanged; its verifier settles it.] | CONFIRMED (direction reversed) | MINOR | |
| RP-8 | T 499 vs 503 | "67.8%" and "the true 68.7%" presented as one fact: 894/1,319 = 67.8% (one voice) is right; 68.7% is one distinct pitch. | CONFIRMED | MINOR | |
| RP-9 | C 100, 143, 772, 793 vs T 41, 64, 68, 364, 372 | Slices 297,565 (C) vs 297,556 (T, and the data); strict block share 25.4% (C) vs 25.5% (T, and the data: 25.45%); full-window blocks 7,751 (C) vs 7,700 (T) vs 7,710 (data; definition-dependent). The tension document was re-quoted after the 10-24 re-run; the corpus document was not, and C 100's "every count unchanged" is false. | CONFIRMED | MINOR | |
| RP-10 | C 535, 539, 540, 1933, 2277–2291, 2524, 2528; P 241, 244; T 345, 353 | One-off count differences between sections: data say passing 32,025, escape 1,502, other-struck 1,542, repetition runs 54,444, breve+ runs 1,139. | CONFIRMED | MINOR | |
| RP-11 | P 137 | Plan still says fusae off the tactus 99.0% (corrected to 99.6% on 10-24). | CONFIRMED | MINOR | |
| RP-12 | P 74, 337; H 114 | Plan states old figures as present grammar: "6 events in 22,140", "7%" weak-minim cell, "0 tritone/7th leaps" (current 152 in 426,797; 5.3%; 4). H 114 is historical ruling text and may stand. | CONFIRMED | MINOR | |
| RP-13 | C 657–663, 672, 703; C 269, 283 vs 123 | (a) 613 vs 614 major-leaning movements and "1,313 classified": numbers right for their columns, the footnote marker is missing on the family table and the sentence. (b) 53 movements with a rank-6 voice: REFUTED, the data say 53 (the motet's ranks are 0, 2, 4, 6). | (a) CONFIRMED footnote only; (b) REFUTED | MINOR | |
| RP-14 | C 804–805, §10 item 27, P 181, H 198 | Switch deltas ±0.50 / −0.50 / +0.78: REFUTED. They are the MEDIANS of the per-block deltas (+0.51 / −0.50 / −0.50 / +0.78 to the hundredth); the round-1 reader subtracted pooled means. Only the word "median" is missing. [Also raised by texture-voices-imitation round 1, finding 4; same resolution.] | REFUTED | — | |
| RP-15 | C 29 (and ISSUES 5284), 1271, 1441, 1545 | Four stale sentences: "found all seven" after "nine"; §12 cites "56.4%" where §9 says 60.6%; "§1 caveat 4" (there are three); "climbing monotonically" where the first step falls. | CONFIRMED | MINOR | |
| RP-16 | C 1051–1052, 1133, 1054 / 439, 706, 1462; P 200 | Sentences firmer than their figures: "low point is its cadence note" (45.9%); "thirds lean down" (major only); "a 9th to a 10th" (= CL-10); "fifteen standard errors" (about ten); "chain cap 4 now measured" (max 7). "Roughly eight to one" for 7.4 is fair. | CONFIRMED (five) | MINOR | |
| RP-17 | H 39, 264, 275–279; H 64 | Handoff: "15 sections" (18); major-triad values listed in the wrong inversion order; caveat 9 describes the retired MIDI corpus as current. The ISS-163 attribution at H 64 is REFUTED (the card does record the loader fix). | CONFIRMED (three); REFUTED (one) | MINOR | |
| RP-18 | C 37, T 10–11; T 249, 475 vs C 252, 1300 | "18.9 times" is by note count, not movements (35.6×), unstated; two inter-cadence medians (32 over all gaps, 28 over gaps of 4–64 q) both reproduce exactly but are not cross-referenced. | observations | none | |

Earlier defects (the card's 17): 15 fixed as the card says; item 14 (90.2 → 90.3) was a correction in the wrong direction (RP-7); item 15's table was re-cut but the prose under it was not (RP-4).

## tension (T §1.3, §2, §3, §4) — 142 rows: 109 agree, 13 differ, 11 definition-dependent, 9 not recomputable

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| TN-1 | T 209–215, 453 | §2.3's "at or below the ceiling" column: time-weighted (which §1 line 44 declares for every statistic, so that half is refuted) but "the ceiling" is not pinned — the printed figures use the per-sonority ceiling, the flat 11.5 differs by up to 2 points. Caption needs "against LimitFor(n)". | UNDECIDED | MINOR | |
| TN-2 | T 340–353 | §2.9's "above 11.5" column: REFUTED — the preamble (line 338) defines one duration-weighted tension per event, and that reading reproduces all twelve values exactly. | REFUTED | — | |
| TN-3 | T 222, 249, 351, 353, 364, 475, 517 | Counts stale against today's CSVs: 16,725 → 16,727 evaded; 7,056 → 7,053 spans; other-struck 1,543 → 1,542; escape 1,501 → 1,502; 7,700 → 7,710 full-window blocks. The pre-normalization frame of the motet reproduces the old counts exactly. | CONFIRMED | MINOR | |
| TN-4 | T 289–290, 508–513 | Closing cells counted back from the last NONZERO quarter, not the last sounding quarter as the text says; T11's explanation (bare fifth or octave pulling the mean down) is wrong about the octave under that method. | CONFIRMED | MINOR | |
| TN-5 | T 305 | Gap p90 "12.5 quarters" is 13 on today's data (12.5 in the old frame). | CONFIRMED (stale) | MINOR | |
| TN-6 | T 399–400, 531–532 | The per-voice-count table stops at seven voices; 3,027 eight-voice slices (0.92% of time) have mean tension 13.96, below the seven-voice 14.61. T13 points planners at this table. | CONFIRMED | MINOR | |
| TN-7 | T 499, 503 | 67.8% (one voice) vs 68.7% (one distinct pitch): REFUTED — two measures, each worded correctly. [RP-8 called this a defect; the tension verifier's reading is the closer one; put to him as wording.] | REFUTED | — | |
| TN-8 | T 547 | "of the 3.8% of all sounding time that is triad-above-ceiling": 3.8% is of TRIAD time; of all sounding time it is 2.22%, which is what the four listed components sum to. | CONFIRMED | MINOR | |
| TN-9 | C 772, 793; T 364, 372 | Block counts: three printed numbers for one population (9,015 / 7,751 C; 7,700 T; data 9,026 / 7,710); the old frame explains two of three. | CONFIRMED (record) | not material | |
| TN-10 | T 592 | "LimitFor(n) returned exactly 11.500 for n = 3, 4, 5 and 6": the Ceiling column is Infinity for all 9,211 slices of six or more distinct pitches; the next sentence relies on that. Should read "3, 4 and 5". | CONFIRMED | MINOR | |
| TN-11 | T 254, T8 | Tenth-by-tenth means: REFUTED — assigning each slice whole to the tenth holding its midpoint reproduces all ten cells exactly. | REFUTED | — | |
| TN-12 | T 296, 423 | "28.4 per 100 minims" is 28.3 on today's data (28.358 in the old frame). The "beats the old 28.3 by a tenth" remark falls with it. | CONFIRMED (stale) | MINOR | |
| TN-13 | T 478 | "7.8 + 4.4 p" is the endpoint line, called a "linear approximation": REFUTED — not claimed as a fit; the slope remark holds either way. | REFUTED | — | |
| TN-14 | T 556 | "2,214 voicings across three roots" is unreachable by the stated rule (1,782 / 2,046 / 2,310 possible); the six-value result it supports is confirmed on all 150,330 triad slices. | CONFIRMED (count only) | MINOR | |
| TN-15 | T 266 | Decile-7 complete-triad share prints 59; data 58.49 under the bucketing that reproduces the other cells (old frame does not rescue it). | CONFIRMED | MINOR | |
| TN-16 | — | trajectory_cells.csv is the 2026-08-31 pre-normalization file; not used for any verdict; its cells 0–3 still reproduce §2.4. Record only. | CONFIRMED (record) | none | |

In passing (verifier): T5 calls the suspension "the least tense of the struck dissonances", but the Struck column marks suspension, passive-hold and irregular-hold as unstruck; among struck kinds the escape (14.35) is least tense. Also: T §1.3's claim that the figures were re-derived for the 10-24 rewrite is not true of the four stale ones (TN-3, 5, 12).

## voice-crossing (§17, §8.1, §10 item 32) — 114 rows: 100 agree, 8 differ, 3 definition-dependent, 3 not recomputable

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| VC-1 | C 2375–2376 | Differently-named adjacent pairs: the crossing lasts a median of 4 quarters (not 3), 90th percentile 9.5 (not 12), 10.9% longer than a breve (not 18.6%; 1,283 of 11,807). No reading of the data yields the printed trio. The true figures strengthen the section's argument. | CONFIRMED | MATERIAL | |
| VC-2 | C 2374 | "5,669 episodes" longer than a breve should be 5,671 (old frame of the motet). | CONFIRMED (stale) | MINOR | |
| VC-3 | C 2396–2398 | Four entry/exit counts off by one (8,325 / 4,232 / 8,571 / 3,346); one motet episode relabelled by the re-read. | CONFIRMED (stale) | MINOR | |
| VC-4 | C 2396–2397 | The re-entry definition is not what the parenthesis says: re-entry takes precedence when both voices attack; 4,615 of the re-entry episodes (55.4%) are both-attack. Conclusion holds either way; text should say which rule. | CONFIRMED (definition) | MINOR | |
| VC-5 | C 2409–2410 | Per-episode Station labels: REFUTED as a defect — the majority-of-ticks rule reproduces all 33,431 labels; only the rule is unstated, and no printed figure uses the column. | REFUTED | — | |
| VC-6 | C 2359 | Equal-named row captioned "§8.1's relationship" prints 44.4% where §8.1 prints 36.0%: the frame (written order vs rank) explains 7.6 points, the non-adjacent pairs 0.8; both right, the gap unexplained in the text. | CONFIRMED (observation) | MINOR | |
| VC-7 | C 881–887, §10 item 32 | "Position in the phrase" undefined; the file uses the episode midpoint over the phrase's onset span, which puts 6,022 episodes (20.4%) at exactly 1.0. The last decile stays largest under every reading; the magnitude does not. | CONFIRMED (definition) | MINOR | |
| VC-8 | C 1112–1113 | §10 item 32 "never goes below the bass (0.01%)": 4 episodes exist (4,608 ticks of 58.4 million); §8.1's "essentially never" is right, "never" is not. | CONFIRMED | MINOR | |
| VC-9 | C 2346–2348 | The 15-movement walker check is unreproducible (movements unnamed) and superseded by two exact full sweeps. | observation | none | |
| VC-10 | C 867, 870 | 11.9% reproduces today under the superseded rank-pair rule (11.91%); 34.8% is historical. Neither a defect. | REFUTED (not a defect) | — | |

In passing (verifier): 31 eight-voice movements are written choir by choir, so choir I's bass sits directly above choir II's cantus; those pairs are crossed 99.9% of their shared time and supply 154 of the 1,283 long differently-named episodes. §17.7 item 1 half-covers this.

## melodic-values (§16, with §1.1 and §5) — 183 rows: 121 agree, 54 differ, 5 definition-dependent, 3 not recomputable

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| MV-1 | C 106–107 and §16 throughout | The 2026-10-24 correction reached the headline fusa figures but not the rest of §16: the stale figures are the pre-correction frame (the motet at half scale) EXACTLY, reproduced to the unit by the verifier for every one listed in MV-3 to MV-24. The §1.1 sentence saying only §16.2's semiminim counts moved is wrong. | CONFIRMED | MATERIAL for the currency claim; MINOR per figure | |
| MV-2 | C 2091–2092 | "Length 4 matches or beats length 3 in every position" is false: outer-bottom 1,320 (len 3) vs 1,230 (len 4); pooled len 3 leads 7,994 vs 7,927. | CONFIRMED | MATERIAL | |
| MV-3 | C 2092–2093 | Semiminim run figures are pre-correction (current 1,707 / 1,707; 4,967 / 4,990; 2,008 / 1,421). | CONFIRMED (stale) | MINOR | |
| MV-4 | C 2096 | Fusa runs by position 536 / 2,924 / 1,102, not 560 / 3,002. | CONFIRMED (stale) | MINOR | |
| MV-5 | C 2105, 2118, 2123 | Span census 1,096,202 minim and 548,542 semibreve spans, not 1,095,288 and 548,086. | CONFIRMED (stale) | MINOR | |
| MV-6 | C 2115 | "all other 0.4% over 23 patterns": an arithmetic slip (100 minus the five rows, one row double-counted), true value 0.11% over 13 patterns; the column summed to 100.3%. | CONFIRMED (reason corrected) | MINOR | |
| MV-7 | C 2117–2121 | Four-attack minim span 33 (not 42); dotted division A1.5A0.5 12 (not 73). | CONFIRMED (stale) | MINOR | |
| MV-8 | C 2117, 2121 | "Three attacks ≈ 0.4%" is right for "three sung parts", 0.09% for attacks as the legend defines them. | UNDECIDED | MINOR | |
| MV-9 | C 2131 | Arrival-cell shares 50.6% / 38.3% are old values; the semibreve arrival cell is a few hundred spans whose station depends on the tie rule (5 / 762 / 41,216 under three defensible rules). Should not be quoted to a decimal without the rule. | CONFIRMED | MINOR | |
| MV-10 | C 2142–2143 | Pass 69.9% / turn 30.1%: REFUTED as stale — the pair is current data over ALL fusae (6,416 / 9,178). Residual: the 30.1% is "not a pass" (includes 103 leaping fusae), turns proper are 29.0%. | REFUTED (mislabel remains) | MINOR | |
| MV-11 | C 2071 | Semiminim-class flank appearances 270,384 (270,272 plain), not 271,006 / 270,647. | CONFIRMED (stale) | MINOR | |
| MV-12 | C 2172–2173 | Semibreve-class first-note conditioning 152,336 at 15.3%, not 152,143 at 15.2%; shorter-flank 72,508, not 72,391. | CONFIRMED (stale) | MINOR | |
| MV-13 | C 2177–2178 | Fusa step share by position 99.1–99.6%, not 98.7–99.1%; semiminim leap share outer-bottom 3.0%, not 3.1%. | CONFIRMED (stale) | MINOR | |
| MV-14 | C 2170 | "a 20-fold spread" matches nothing (about 76-fold fusa to breve+, 11-fold semiminim to breve+). | CONFIRMED | MINOR | |
| MV-15 | C 2187–2197, 2253 | Leap-recovery table: fusa row 43 at 60.5 / 46.5 / 27.9 (not 46 at 63.0 / 50.0 / 32.6); semiminim 4,365 at 90.2 / 82.5 / 76.3 (not 4,416 at 89.8 / 82.1 / 75.8); n's 38,783 / 10,845 / 615; breve+ 19.8 / 13.5. Prose "75.8%", "19.7%", "46 events", §16.9 "(n=46)" follow. Conclusions survive. | CONFIRMED (stale) | MINOR | |
| MV-16 | C 2208–2209 | Successive leaps semiminim 350 / minim 2,804 (not 355 / 2,799); the section does not say it counts thirds as leaps (total 3,788; with ≥ 4th it would be 659). | CONFIRMED (stale + definition) | MINOR | |
| MV-17 | C 2215–2216 | The four outlines do not all "lead everywhere" (+4,+3 is fifth at the semiminim; −4,−3 absent at breve+). | CONFIRMED | MINOR | |
| MV-18 | C 2058, 2225–2233 | Absence inventory: fusa rule 46 (23 / 20 / 3) not 49 (24 / 21 / 4); semiminim rule 2,333 (1,740 / 583 / 9 / 1) not 2,363; shapes 1,402 / 603 not 1,403 / 607; "43 of the 49" is 43 of 46. | CONFIRMED (stale) | MINOR | |
| MV-19 | C 2230 | "Three of the 49 are in Sicut cervus" — none are; the three were the motet's transcribed eighths read as fusae (the very error §1.1 says was corrected). | CONFIRMED | MATERIAL | |
| MV-20 | C 2277 vs 2282 | Run count 54,442 vs 54,444: data 54,444 (54,442 matches no frame). | CONFIRMED | MINOR | |
| MV-21 | C 2291 | Breve+ repetition runs 1,139, not 1,138. | CONFIRMED (stale) | MINOR | |
| MV-22 | C 2294–2295 | Run-station shares quote the CSV correctly; the tie-break rule is unstated (the auditor's equally legitimate rule gives 66.5 / 1.6 / 0.3). | UNDECIDED | MINOR | |
| MV-23 | C 2308 | "by a factor of ~8 per added note": ratios 7.8 / 15.3 / 14.7 / 6.0. Loose. | CONFIRMED (loose) | MINOR | |
| MV-24 | C 2309 | Oscillation classes 7,556 / 2,907 / 1,205, not 7,537 / 2,906 / 1,225. | CONFIRMED (stale) | MINOR | |
| MV-25 | C 2310 | "Station: overwhelmingly body" — 64.1%, barely above the body's 59.6% share of time. | CONFIRMED | MINOR | |
| MV-26 | C §16.1, 16.4, 16.10; §5 605–606; §13.1 | Definition notes: triplet semiminim class ambiguous (two notes); station shares reproduce only on one movement timeline; the span census excludes pre-entry/post-exit spans; §5's "always" has 54 and 26 exceptions; §16's "opening" station is not one of §13.1's regimes. | notes | none | |

## sonority-vocabulary (§15) — 474 rows: 419 agree, 25 differ, 21 definition-dependent, 9 not recomputable

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| SV-1 | C 2005 (§15.7) | The "raw" transition bound ("no removal, no sandwich") has the A–X–A sandwich collapse applied: the file's raw table (220,109 runs / 218,924 transitions) is reproduced only with the collapse on the unfiltered stream; with neither filter there are 267,289 runs — 30% more than canonical, not the 7% printed. The bound shows the ornament removal's cost only. | CONFIRMED | MATERIAL | |
| SV-2 | C 1873–1882, 1889–1893 | §15.4's struck and one-voice columns are time-weighted under an "events" header; by events the figures move 4–13 points (e.g. 3,7,10 struck 58.7% → 45.9%). The two-kinds split survives. | CONFIRMED | MINOR | |
| SV-3 | C 1884 | "Not one non-triadic figure is ever formed by a release alone": one real counterexample (Agnus I of Mass 73, bar 28, figure 2,4) plus one harmless. "0.0% at printed precision" is true; "not one" is not. | CONFIRMED | MINOR | |
| SV-4 | C 1905 | "Stands at a phrase opening 444 times": 444 if any attacking voice begins a phrase, 9 if the seventh-forming voice must. Whose phrase is unstated. | UNDECIDED | MINOR | |
| SV-5 | C 1937–1994 (fifteen counts) | §15.6's counts are the 2026-08-16 values; every difference is the motet (+6 triad-to-triad; kern-only 53,238 + the old motet 95 = the printed 53,333). No share moves. | CONFIRMED (stale) | MINOR | |
| SV-6 | C 1777–1786 | Five §15.1 slice counts stale by 1–2 (and §6.1's unison row 5,770 → 5,768). | CONFIRMED (stale) | MINOR | |
| SV-7 | C 1933 vs 535, 540 | Removal table vs §4.0.1: §15.6 prints passing 32,023 / total 42,588 (file 32,025 / 42,590, as §4.0.1 has); §15.6's escape 1,502 is the file's, §4.0.1's 1,501 is not. Each section stale on one number. | CONFIRMED | MINOR | |
| SV-8 | C 1968–1970 | "Complete triads" in the root-motion n include 144 augmented-triad pairs (n = 53,333 only with them; 53,195 without, 46.2% vs 46.1%); unstated. "Raw slices, n = 52,259" are runs. | CONFIRMED | MINOR | |
| SV-9 | C 1981–1993 | "Works" column not recomputable: REFUTED — outer_motion_events.csv carries a Mass column (1,314 of 1,319 movements, 102 titles) and reproduces every works figure (53 / 56 / 54 / 25 / 28 / 16 / 3) and the 15-work floor. | REFUTED | — | |
| SV-10 | C 1830 | "69.5% (minor)" is a sum of rounded cells; exact 69.39 (and 22.8 is a double rounding of 22.7482). | CONFIRMED | MINOR | |
| SV-11 | C 1820–1827 | §15.2's table silently omits degrees 1, 6 and 11 (1.3% of major-triad time, 2.2% of 7/3 time, 0.7% of bare-fifth time); rows do not sum to 100 and nothing says why. | CONFIRMED | MINOR | |
| SV-12 | C 1854 | "After the last arrival 9.3%" includes the 43 movements with no arrival (0.80% of time), which §13.1 says are excluded; the CSV files them there, the text does not say so. | CONFIRMED | MINOR | |
| SV-13 | C 1858 | "Twentyfold" is 22–23×. Understated. | CONFIRMED (wording) | MINOR | |
| SV-14 | C 2008 | "23.6% to other against the canonical 16.7%" compares two column sets; like for like 24.4%. | CONFIRMED (note) | MINOR | |
| SV-15 | — | Confirmed in full: the §15.1 caption matches its table (17 / 87.66%; 39 / 9.53%; 192 / 2.81%); the station table bins by overlap, not start tick; the bass-degree table equals its file on all 1,288 rows; the canonical matrix is exact; the by-mode shares are exact; the seventh counts reproduce. | record | none | |

## dissonance-rhythm-sonority (§4, §5, §6, §14, §10 items 14–25) — 226 rows: 176 agree, 22 differ, 14 definition-dependent, 14 not recomputable

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| DR-1 | C 539–540 | §4 table: other-struck 1,542 and escape 1,502 (printed 1,543 / 1,501; the errors cancel in the total). | CONFIRMED | MINOR | |
| DR-2 | C 569–570 | Ornament counts off by one (9,852 / 28,427); the position table does not add up to the kind table as printed. Rates unchanged. | CONFIRMED | MINOR | |
| DR-3 | C 576 | The superseded rank cut is misquoted: today 6.8 / 6.9 / 4.6 / 3.6 for ranks 0 / 2 / 4 / 6, not 6.8 / 6.4 / 4.4 / 3.1; not reproducible under any rank reading. | CONFIRMED | MINOR | |
| DR-4 | C 551 | "6.9% an eighth or less" is 6.7% (6.9 = the motet in the old frame). | CONFIRMED (stale) | MINOR | |
| DR-5 | C 631–633, 139 | Slice-class counts and the slice total stale by a few (42,187 / 14,653 / 5,768; 297,556). Shares unchanged. | CONFIRMED (stale) | MINOR | |
| DR-6 | C 506–507 | §4.0.1's cadence counts: 54,524 resolved, 16,727 evaded (printed 54,525 / 16,725). | CONFIRMED (stale) | MINOR | |
| DR-7 | C 511, 142 | Minim-gap phrase count 45,694, not 45,671 (= CL-2). | CONFIRMED (stale) | MINOR | |
| DR-8 | C 1625, 734 | Diminished-triad time 10,493.5 quarters (printed 10,485.8 / 10,486) and first-inversion time 9,474.5 (printed 9,469): the printed values are exactly the old frame. By run time the share is 90.3% in both frames. [See RP-7: by SLICE time it is 90.18% today / 90.20% old; the document's "of the time" does not say runs or slices. The two verifiers' readings differ by population, so 90.2 vs 90.3 is DEFINITION-DEPENDENT, not a wrong-direction correction; the text must say which it means.] | CONFIRMED (stale counts); share UNDECIDED | MINOR | |
| DR-9 | C 1627 | "The longest is 4 quarters" has a counter-example: one 8-quarter diminished run (Credo_77_c.krn, bar 17, beat 5, one slice, C3 E♭4 A4 C5 for a breve). 97.1% and 40.1% unaffected. The verifier suspects the source encoding. | CONFIRMED | MINOR | |
| DR-10 | C 1676, 1683, 1720 | Lower tritone tone's departure leap is 0.55% (35 runs), not 0.3%; no rule gives 0.3 and 0.2 together. | CONFIRMED | MINOR | |
| DR-11 | C 1680–1682, 1720 | "Nothing leaps into a diminished triad" / "leaps are absent from the approach entirely": 57 (0.9%) and 48 (0.75%) leap approaches exist and fill the rows' missing per cent exactly. "Essentially absent" would be right. Wording matters for §14.6. | CONFIRMED | MINOR | |
| DR-12 | C 759 vs 1963 | "Never follows itself" has four counter-examples (§15.6 already says 0.1%); participation 10.9%, not 10.8%. | CONFIRMED | MINOR | |
| DR-13 | C 672–673 | "1,313 classified movements" should be 1,314 (1,313 have triad time) (= RP-13a). | CONFIRMED | MINOR | |
| DR-14 | C 1071 vs 608 | §10 item 19 tactus syncope "4.3–7.1" vs §5's 7.3 / 6.6 / 4.4 (= RP-6). | CONFIRMED (stale) | MINOR | |
| DR-15 | C 608 (and §13 Table 2, §5) | Tactus syncope reproduces only as "onset on a weak minim AND duration ≥ a semibreve" (7.3 / 6.6 / 4.4); the words as written also admit the dotted minim (10.3 / 9.2 / 5.6). Caption must say which before wiring. | CONFIRMED (definition) | MINOR | |
| DR-16 | C 470 | "beat 5 carries 37% of all cadential arrivals": REFUTED — under §2's own vocabulary (completed cadences 9,806, or the phrase-final plain arrivals, or their union) it is 37.2% every way. | REFUTED | — | |
| DR-17 | C 670–672 | Within-Mass correlations 0.668 / 0.289 / 0.119 reproduce to the second decimal under some estimator each, none under one; design effects use 1,319 movements where the sentence says 1,313. | CONFIRMED (definition) | MINOR | |
| DR-18 | C 687–692, 703–704 | §6.2's twenty standard errors reproduce under one recipe (design-effect root × pooled within-mode SD / √n); the recipe is unstated; cluster-robust errors are smaller in 16 of 18 cells. No conclusion moves. | CONFIRMED (definition) | MINOR | |
| DR-19 | C 1708 | The 17.1% cadence-proximity baseline matches none of ~40 populations tried (13.4–20.7%); the 34.3% reproduces exactly; concentration 1.9–2.5× under every baseline. Needs its definition. Note: NearCadence means ±2 q overlap in diminished_triads.csv and ±4 q at run end in triad_runs.csv. | UNDECIDED | MINOR | |
| DR-20 | C 1709 | The historical 10.0% baseline lands under five readings (10.0–10.2). | UNDECIDED | MINOR | |
| DR-21 | C 659–674, 703–704 | Work identity: five movements have no Mass label in outer_motion_events.csv (the only file carrying one; 101 of 107 file numbers span several Masses). The works counts hold on the assumption those five belong to Masses already present. [SV-9: the Mass column reproduces every §15 works figure.] | CONFIRMED (data gap) | MINOR | |
| DR-22 | C 605–606 | "Always" claims: 61 minims (0.02%) and 19 long notes begin off the tactus. Round to 100%. | observation | MINOR | |
| DR-23 | C 752 | "After silence, a triad 96.3%" rests on n = 134 (129 triads); the n is not printed. | observation | MINOR | |
| DR-24 | C 726 | Papae Marcelli "near the p90": today it is the 80th percentile (73.0–73.4; p90 = 76.6); Nigra sum near the minimum is fair. | observation | MINOR | |
| DR-25 | C 551–552, 589–598, 686–687 | Captions: "dissonant verticals" are slices (merged runs reach 10 q, 127 over 4); the §5 table has no "other" row (sums 99.9 / 99.3); §6.2's per-mode figures are unweighted means of per-movement shares, unstated (pooled differs by up to 2.2 points). | observations | MINOR | |

In passing (verifier): Credo_61_c.krn and Credo_62_c.krn share a bar-5 passage note for note (possible duplicate Credo under two Mass labels; a corpus-overlap matter, ISS-243's territory).

## position-in-span (§13, §10 items 38–40) — 170 rows: 97 agree, 45 differ, 11 definition-dependent, 17 not recomputable

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| PS-1 | C 1295–1297 | The "alternatives measured before the ruling" (93.8 / 31.8 / 13.2 / 23.5 per movement) are pre-repair text; today's data give 48.8 / 17.7 / 7.7 / 12.9; "13.2" contradicts the "7.7" three lines later. | CONFIRMED | MINOR | |
| PS-2 | C 1297 | "The 687 evaded arrivals" vs table 5's 16,631 (file 16,633) (= RP-3). | CONFIRMED | MINOR (RP calls the sentence MATERIAL) | |
| PS-3 | C 1309 | "366 spans" below the floor: file 365 (old frame 366); the 8-quarter floor is applied to the 3/2 movements too (a one-bar floor would give 362). 3.7% stands. | CONFIRMED (stale) | MINOR | |
| PS-4 | C 1332, 1339 | 70,319 pairs (file 70,321), 1,237 cantizans pairs (1,236). | CONFIRMED (stale) | MINOR | |
| PS-5 | C 1335–1337 | The metre discriminator misreads quarter-beats as minims: "beat 3" is the first weak minim, not strong, and the 49.9% "off-grid" is mostly beats 5 and 7 (strong and weak minims of the bar's second half); on the tactus the second note falls on a strong minim 42.8%, weak 48.9%, off 8.3%, at the barline 22.2%, so "not at a barline" is contradicted. The analyzer's own flag is False for every beat-3 row. The sentence was true in the old 4/4 frame. Headline conclusion (restrikes are genuine) unaffected. | CONFIRMED | MATERIAL for the sentence | |
| PS-6 | C 1341 | "15.1% would produce a duration the corpus does not write" treats the dotted breve (written 2,107 times) as unwritten; counting every written duration gives 11.8%. | CONFIRMED | MINOR | |
| PS-7 | C 1368–1383, 1388, 1393–1394, 1400–1402, 1501, 1563–1564 | THE ANALYZER'S SPAN LOOKUP IS PATH-DEPENDENT: a note starting exactly at an arrival tick goes to the ending span or the next one depending on which a binary search over closed intervals visits first; arbitrary per arrival (723 ticks one way, 521 the other, never mixed), about 11,700 notes (1.9%). Only deciles 0 and 9 and the 0–2 / 8+ buckets are touched. Under the document's own stated reading (the arrival note held, in the 0–2 band) decile 0's mean is 2.72, not 3.05, so "Decile 0 is also slow (3.06)" does not survive; table 4's and table 7's end deciles move likewise. Verifier reproduced the artifact independently on every row of three files and all 224 cells. | CONFIRMED | MATERIAL | |
| PS-8 | C 1370–1383, 1391, 1395, §13.9, §10 item 38 | Table 1's n and five shares are the old frame (74.8 / 47.5 etc. propagate to §10 item 38). No conclusion moves. | CONFIRMED (stale) | MINOR | |
| PS-9 | C 1387–1388 | Prose under table 1 is stale against its own table (= RP-4). | CONFIRMED | MINOR | |
| PS-10 | C 1399 | "420 declamatory-opening movements": the file flags 315. | CONFIRMED | MINOR | |
| PS-11 | C 1400–1402 | By-position n off by 4 / 7 / 1 (old frame); bottom-voice final-decile crotchet share 8.36 printed 8.5; the middle number of each "a → b → c" run is decile 4, unstated. | CONFIRMED (stale) | MINOR | |
| PS-12 | C 1412–1415, 607–608 | Tactus-syncope definition as printed admits the dotted minim; the file's rates need "semibreve or longer on a weak minim" (= DR-15). "Across" is ambiguous; one clause fixes it. | UNDECIDED | MATERIAL for the wording | |
| PS-13 | C 1446–1447 | Cadential / body n 17,074 / 8,425 (printed 17,073 / 8,426). | CONFIRMED (stale) | MINOR | |
| PS-14 | C 1453, 1579, §10 item 39 | "87.8% sung" is 87.74% → 87.7 (wrong rounding, within tolerance); "within seven-tenths" is 0.76; "roughly eight to one" is 7.4. | CONFIRMED | MINOR | |
| PS-15 | C 1477–1481 | Rest-entered share by position stale (decile 0 30.3 not 29.7; the 2–4 bucket 40.8% not 31.7%, on 49 preparations); the n is not shown. | CONFIRMED (stale) | MINOR | |
| PS-16 | C 1493–1494, 1497, 1499 | Table 4's imitative/free split is stale (26,490 / 18,807 today; = RP-5); the median rest before a free entry is 2 quarters under every convention today (50.01% ≤ 2q), where the stale split legitimately gave 4. A knife-edge statistic: report as "half of free entries follow exactly a minim's rest". | CONFIRMED | MATERIAL as printed | |
| PS-17 | C 1501 | Entry decile 5 share 10.95 (printed 11.1); deciles 0 and 9 carry PS-7's artifact. | CONFIRMED | MINOR | |
| PS-18 | C 1507 | Evaded n 16,633 (printed 16,631). | CONFIRMED (stale) | MINOR | |
| PS-19 | C 1508 | Table 5 row 1 (72.7% / 62.9%) not reproducible under any window tried; probably pre-repair. No later text uses it. | CONFIRMED | MINOR | |
| PS-20 | C 1509, 1590, §10 item 40 | "53.4% within a semibreve" is 53.30% → 53.3 today (53.4 in the old frame). | CONFIRMED (stale) | MINOR | |
| PS-21 | C 1511 | Median nearest-entry offsets +2.0 / +0.0: REFUTED — the spec's window [−2, +4] quarters yields exactly that pair under one rule (resolved median +2 on 6,265; evaded 0 on 8,358). Residual: the row does not name the window, and the file's same-named column uses a different one. | REFUTED (label only) | MINOR | |
| PS-22 | C 1512, 1528–1531, 1590, §10 item 40 | General pause "0.8% / 0.3%": the flag is the closed interval [T, T+4q] (73 / 56); strictly inside gives 0 / 54; 16 of 73 are movement endings; 0.8 is the old frame's digit (today 0.7). "Near zero" holds every way. | UNDECIDED | MINOR | |
| PS-23 | C 1545 | "Climbing monotonically from 3.62 to 4.06": the first step falls (3.621 → 3.603) (= RP-15). | CONFIRMED | MINOR | |
| PS-24 | C 1557, 1564 | "20,756 episodes": file 20,680 (old frame 20,756); the 2–4 rate 0.75 → 0.7, printed 0.8. | CONFIRMED (stale) | MINOR | |
| PS-25 | C 1402 | "Lower voices are slower at every position" holds for the crotchet share; on mean duration the top voice is longer than the internal voices in 8 of 10 deciles. Wants a clause. | observation | — | |
| PS-26 | C 1361, 1487, 1507, 1539 | Captions: tables 4 and 5 are over the 1,276 movements with a boundary (45,297 of 45,719 phrases; 16,633 of 16,727 evaded); table 6 over the 9,439 spans at or above the floor; unstated. | observation (caption fix) | MINOR | |

Systematic cause (verifier): simulating the motet at half scale reproduces EXACTLY table 1's fourteen n and five shares, the by-position n and 8.5, "366", "20,756" and 0.8, "53.4%", the pause "0.8%", and the 2–4 bucket "31.7%". §13's text rests on the run before today's re-read.

## texture-voices-imitation (§7, §8, §9, §10 items 26–37) — 252 rows: 184 agree, 29 differ, 16 definition-dependent, 23 not recomputable

| # | lines | finding | verdict | severity | ruling |
|---|---|---|---|---|---|
| TX-1 | C 770, 771, 779, 793, 803, 827, 918, 922, 944, 948 | Ten whole-number counts are the old frame (72,479 → 72,476 runs; 9,015 → 9,026 blocks; 695 → 696; 24,499 → 24,532; 7,751 / 23,159 → 7,761 / 23,192; 1,803 → 1,805 sections, 343 → 344; 26,497 → 26,494 entries; lags 2,829 / 2,329 / 2,198 / 1,303 / 1,257). Every share around them agrees. | CONFIRMED (stale) | MINOR | |
| TX-2 | C 785–786 | Tolerant blocks 13,635 / 46.6% / 41.4%: REFUTED — bridging non-triad stretches ≤ 192 ticks with a general pause breaking the block gives 46.62 / 41.37 / median 14 exactly (13,644 blocks today, the count being TX-1's vintage effect). | REFUTED | — | |
| TX-3 | C 793 | §7.2's "full 2-semibreve windows" means "both windows hold an attack" (7,761 blocks); "wholly inside the movement" would give 7,710 and 2.60. Caption should say so. | CONFIRMED | MINOR | |
| TX-4 | C 804–805, §10 item 27 | Switch deltas: the TX verifier confirmed −0.58 against −0.50 from the table's pooled means, but the requote verifier (RP-14) found the printed four figures are the MEDIANS of the per-block deltas to the hundredth (+0.51 / −0.50 / −0.50 / +0.78). A reading exists under which the document is right, so: not a defect; add the word "median". | REFUTED (per RP-14) | — | |
| TX-5 | C 831–832, §10 item 28 | Strong/weak split in 3/2 bars: REFUTED — §4.0 line 474 states the rule ("only the first [beat] in a triple bar"), which gives 61.50 / 33.68 / 4.83 exactly. | REFUTED | — | |
| TX-6 | C 840–841, §10 item 31 | Decile shares: slice-by-start-tick reproduces exactly; exact time-splitting differs slightly. Convention unstated; not a defect. | UNDECIDED | none | |
| TX-7 | C 841, §10 item 31 | "72.8% within a quarter of a suspension-cadence arrival": REFUTED — every slice lying at least partly within ±1 quarter of a non-evaded arrival, weighted by its whole duration, is a complete triad 72.81% of the time. | REFUTED | — | |
| TX-8 | C 846 | "70% of D-open time" is 69.96% of slices, 68.56% of time. | UNDECIDED (wording) | MINOR | |
| TX-9 | C 890–891 | §8.2 totals 1,162,961 / 427,025 (printed 1,162,935 / 426,797) by two independent codes; shares all agree. A boundary detail. | CONFIRMED | MINOR | |
| TX-10 | C 891–892, §10 item 33 | "Parallel 3rds/10ths 6.6%, parallel 6ths 1.9%, similar non-parallel 32.7%" count only SAME-SIZE parallels (major→major, minor→minor). In the ordinary sense parallel thirds are 19.0% of both-moved motions, sixths 4.9%, other similar 17.2%. A reader would be low by a factor of three. The chain figures rest on the same narrow reading. | CONFIRMED | MATERIAL | |
| TX-11 | C 905–906 | Parallel-chain counts 2,451 (printed 2,422); no rule gives 2,422; max 7 and the conclusion hold. | CONFIRMED | MINOR | |
| TX-12 | C 913 | "Half-tactus grid" is a 192-tick grid: REFUTED — the document's tactus is the minim, half of it is 192 ticks. | REFUTED | — | |
| TX-13 | C 929, §10 item 34 (C 1122) | "Median five bars" is a unit slip: 20 quarters = 2.5 bars of 4/2 (only 5.8% of reduced sections reach five bars) (= RP-1). | CONFIRMED | MATERIAL | |
| TX-14 | C 936–937 | Detector rule not obeyed by 81 entries: REFUTED — under the rule as written every clustered entry matches another in its point within 64 quarters; the 81 appear only if the match must be with an EARLIER entry, which the document does not say. | REFUTED | — | |
| TX-15 | C 954, §10 item 35 | "Rhythm preserved 70.3%" compares the first three durations (whole stored rhythm 61.4%; first two 75.4%). Unstated. | UNDECIDED | MINOR | |
| TX-16 | C 955, §10 item 35 | Entry-order counts use a non-strict register order (strict: 1,776 / 1,756 / 3,798); conclusion holds either way. | UNDECIDED | none | |
| TX-17 | C 1001 | "Octave 0.1% (all up)": ten heads open with an octave, nine rise and one falls. | CONFIRMED | MINOR | |
| TX-18 | C 1005–1006 | "Spans of a sixth are rare (127) — the sixth is skipped" misreads a semitone count: the 127 heads span exactly 6 SEMITONES (a tritone); heads spanning a sixth (8 or 9 semitones) number 895, 12.2% of all heads, more than the octave spans. The bold conclusion must be rewritten: what the heads skip is the tritone span. | CONFIRMED | MATERIAL | |
| TX-19 | C 997 | "Minor thirds and steps are balanced": whole steps and minor thirds are; half steps lean down (44.6% up). | observation | none | |
| TX-20 | — | subject_census.csv and subject_head_shapes.csv are 2026-08-15 files holding the motet's 12 heads in the old frame (0.16%); no printed figure moves. | observation | none | |
| TX-21 | C 139–143, 631–633 | Slice counts stale (= DR-5). | observation | none | |

---

## Totals

| block | findings | confirmed | refuted | undecided (definition) | records / observations |
|---|---|---|---|---|---|
| cadence-and-line | 11 | 6 | 2 | 3 | 0 |
| sonority-sequence | 12 | 8 | 0 | 2 | 2 |
| voice-crossing | 10 | 7 | 2 | 0 | 1 |
| tension | 16 | 9 | 4 | 1 | 2 |
| melodic-values | 26 | 22 | 1 | 2 | 1 |
| requote-and-prose | 18 | 16 | 1 | 0 | 1 |
| dissonance-rhythm-sonority | 25 | 22 | 1 | 2 | 0 |
| sonority-vocabulary | 15 | 13 | 1 | 1 | 0 |
| position-in-span | 26 | 21 | 1 | 2 | 2 |
| texture-voices-imitation | 21 | 11 | 6 | 4 | 0 |
| **all** | **180** | **135** | **19** | **17** | **9** |

Round-1 rows: 1,971 numeric checks (1,571 agree outright) plus 469 reading checks of quoted figures and prose arithmetic.

### The sixteen MATERIAL findings that survived round 2

CL-5, CL-7, VC-1, MV-1 (the §1.1 currency claim), MV-2, MV-19, RP-1 (= TX-13), RP-2, RP-3 (= PS-2), SV-1, PS-5, PS-7 (an analyzer defect, not a text defect), PS-12 (= DR-15, wording), PS-16, TX-10, TX-18.

### The one systematic cause

About a hundred of the confirmed findings are one defect: the 2026-10-24 re-run (the MIDI motet read in original values) moved counts and a few shares by small amounts throughout §2, §4, §6, §13, §15, §16, §17 and the tension document, and the text was re-quoted only for the headline fusa figures and the tension document's headlines. Six verifiers reproduced the printed stale figures EXACTLY by simulating the motet at half scale, so these are vintage, not computation. The §1.1 sentence "left every count and every headline figure unchanged at printed precision" and T §1.3's re-derivation claim are both false.

### Verified wrong-direction correction from the first audit pass

Card item 14 (90.2 → 90.3 for the diminished triad's first-inversion share): by RUN time it is 90.3%, by SLICE time 90.2%; the document says "of the time" without saying which. Definition-dependent, not a correction either way.

---

## Rulings

1. **2026-10-24, his "yes" to the first question:** refresh every stale count and share in both
   heuristics documents to today's data, in place, and correct the sentences claiming the re-run
   moved nothing. DONE the same day: 124 + 6 changes in the corpus document, 12 in the tension
   document; change logs in `refresh/`. Out of scope and still open: every non-stale finding
   (the MATERIAL list above, the definitions, the wording), §18 (its files not re-run), and the
   plan and handoff documents.

2. **2026-10-24, his "yes" to the second question:** correct the five single-answer material
   errors in place. DONE the same day, each with the old figure named beside the new:
   CL-7 (peak approached by leap 31.0%, C §3.3), RP-1 / TX-13 (median reduced section 20
   quarters = two and a half bars: C §8.3, C §10 item 34, and the parameterization plan row 34),
   VC-1 (differently-named crossings 4q / 9.5q / 10.9%, C §17.2), TX-18 (the tritone span is
   skipped, sixths are 12.2% of heads, C §9.2), CL-5 (the plagal extension 5.7–9.7%, not
   "often", C §2.8).
   **For the counterpoint thread (not edited here, its documents):**
   `SEAM_TEXTURE_PLAN.md` line 50 repeats "a reduced section runs a median of five bars";
   `FREE_FABRIC_MODE_PLAN.md` §7 item 1 (ruling C37) draws the piece's ending "at the corpus
   proportions (… plagal-type extension)" — the corpus proportion of that extension is 6–10%,
   not the "often" the old sentence gave.

3. **2026-10-24, his "yes" to the third question:** bring the handoff's §6 and §7 up to the
   current figures, naming each old figure as the 37-movement corpus's. DONE the same day in
   `PALESTRINA_STYLE_IMPLEMENTATION_HANDOFF.md`: a second re-quote note in the header; §6's
   cadence, imitation, constraint-15 and texture-planner figures; §7 rewritten for the current
   status — ISS-135(a) was RULED 2026-08-06 (D109) and built, (b) was MEASURED 2026-08-14
   (§14) — with current tension figures; §8 item 7's two tensions (16.65 / 25.77), whose old
   claim "the least tense struck dissonance" no longer holds and was reworded.
   **For the record, not edited:** ISSUES.md's ISS-135 card still quotes the 37-movement figures
   in its description of D109's evidence (that text is the record of the ruling and stays), and
   its status line still says (b) "stays blocked on a measurement" although §14 made it on
   2026-08-14 — a card update for whichever session next touches ISS-135.
   Handoff items still open (later questions): RP-17 (the "15 sections" count, the major-triad
   inversion order in §8 item 6, caveat 9 describing the retired MIDI corpus).

4. **2026-10-24, his "YES" to the fourth question:** fix the analyzer's span lookup so an arrival
   note always belongs to the span it closes, re-run, and update §13 and §10 item 38. DONE the
   same day. `PalestrinaAnalysis\Positional.cs`, `SpanLocator.SpanAt`: the search now tests
   Start < t <= End (the first span also holds its own Start), with the defect's history in its
   comment. Re-run over the whole corpus: every result file byte-identical except
   `PALESTRINA_ANALYSIS.md` (§15 of the report), `positional_duration_mix.csv`, and the untracked
   `positional_entries.csv`, `positional_suspension_preparations.csv`,
   `positional_crotchet_episodes.csv`; `positional_arrivals.csv`, `positional_texture.csv` and
   `tie_ambiguity_pairs.csv` unchanged. Exactly as the round-2 verifier predicted: decile 0 mean
   2.72 (was 3.05), decile 9 3.53 (3.44), bucket 0–2 n 38,533 (26,374), mean 4.58 (4.82); the
   middle deciles and the 2–4 / 4–8 buckets unchanged at printed precision. §13.2's "Decile 0 is
   also slow" is withdrawn; table 1, table 2, table 3's by-position line, table 4's decile
   shares, table 7, §13.9 and §10 item 38 re-quoted; a "re-cut a third time" paragraph added to
   §13.2. The PDF report in Results was already stale (2026-08-19) and was not regenerated.
   The corpus-enlargement tree's Results now lag this tree's by this fix; the trunk receives
   this tree's at the next merge, and that tree is to be retired.

5. **2026-10-24, his "yes" to the fifth question:** correct four single-answer material items in
   place, each with the old wording named. DONE the same day:
   SV-1 (§15.6 and §15.7: the "raw" table is without the ornament removal but WITH the sandwich
   collapse; with neither filter 267,289 runs / 266,104 transitions, 30% above canonical);
   PS-5 (§13.1.1 item 1: on the tactus the second note of a repeated pair falls on a strong minim
   42.8%, weak 48.9%, off the tactus 8.3%, at the barline 22.2%; "not at a barline" withdrawn);
   DR-15 / PS-12 (§5 and §13.3: tactus syncope defined as a semibreve or longer on a weak minim;
   the dotted minim not counted, counting it gives 10.3 / 9.2 / 5.6);
   TX-10 (§8.2, the chain paragraph, §10 item 33, and the parameterization plan row 33:
   parallel 3rds 19.0% and 6ths 4.9% in the ordinary sense; same-size 6.6% / 1.9% named as the
   narrow reading; ordinary-sense chains about 19,800, longest 22; plan row's 426,797 refreshed to
   427,025).
   **For the counterpoint thread:** `limit-parallel-imperfects` (built) carries a chain cap of 4
   measured on SAME-SIZE chains; if the rule counts any third followed by any third, the corpus's
   chains run to 22. Flagged in the plan's row 33.

6. **2026-10-24, his ruling on the parallel-imperfect rule:** "If the rule counts any third
   followed by any third, the corpus writes chains as long as 22 — that should be the rule."
   Checked against the counterpoint thread's code (`Zylafaun-ctp`,
   `Services\Generators\Counterpoint\Idioms\ModalRuleset.cs`): `limit-parallel-imperfects`
   ALREADY counts that way — `SameImperfectFamily` groups 3 and 4 semitones as one family and 8
   and 9 as another — and charges 0.05 per successive pair, with no hard cap. No code change is
   needed. The plan's "chain cap 4" was a description of same-size chains, not a value in code;
   plan row 33 now records his ruling and the ordinary-sense distribution (19,792 chains:
   89.6% of length 2–4, 10.4% longer, longest 22), and §8.2 and §10 item 33 carry it. For the
   counterpoint thread: any style weight on that rule tuned to "chains of 2–4" should be checked
   against the distribution.

7. **2026-10-24, his "yes" to the sixth question:** the minor pass — every remaining confirmed or
   undecided finding fixed by stating the definition a figure uses, rewording to match the
   figure, or correcting a small wrong figure. In progress; see `refresh/minor-pass-*.md`.
   - Tension document, plan, handoff: 21 fixes (13 / 5 / 3), logs `refresh/minor-pass-tension-heuristics.md`,
     `minor-pass-plan.md`, `minor-pass-handoff.md`; plus, by the lead session under ruling 1, the
     plan's strict block share 0.254 / 25.4% → 0.255 / 25.5% and "medians per block" on the switch
     property. Left as needing his decision: T §4(b) still calls `LimitFor(n)` "inert" and its
     removal "behavior-neutral", which holds for triads and for sonorities of up to five distinct
     pitches but not for six or more (the old function returned no limit there; 0.94% of
     sounding time lies above 11.5 in such sonorities). For the record, not edited: the
     unreachable "2,214 voicings" count also stands in RULINGS.md (D108.1), ISSUES_RESOLVED.md
     (ISS-134) and the comment above the removed `LimitFor` in `SonorityTensionOracle.cs`.
   - Corpus document: 95 fixes, every listed row done, log `refresh/minor-pass-corpus-heuristics.md`.
     Departures from the ledger, all following round 2: "about eleven standard errors" (20.7 / 1.9);
     the strict entry-order counts 1,672 / 1,875 / 3,783; table 5 row 1 recomputed under its own
     window, 77.9% / 66.5%; SS-2 prints the movement-mean error 0.4–0.9 and the design-effect
     version 0.7–1.4; SV-10 also corrects 68.6 → 68.7 and a cell 22.8 → 22.7. Plus five wording
     fixes by the lead session that the editor noticed outside its rows (§3.3 first/last touch,
     §16.1's cross-reference to §3.2, §16.4 "never the resolution", §16.8 "overwhelmingly" = 60%,
     §18.7 "raw slices" = runs).
   - Left for his decision: T §4(b) "behavior-neutral" (above); DR-19, whether §14.5 adopts the
     reproducible baseline (14.2%, concentration 2.4×) in place of the unreproducible 17.1% / 2.0×;
     VC-7, whether §8.1 keeps "the sharpest positional concentration anywhere" (true only under the
     midpoint definition); PS-22, whether a movement's own ending counts as a general pause (16 of
     73 resolved cases).

8. **2026-10-25, his "yes" to the seventh question** (T §4(b), "behavior-neutral"): the
   sentence is to be qualified so it is true. Checked before editing against the removed engine
   code (commit bc5d17f3, `SonorityTensionOracle.LimitFor`) and the analyzer's copy
   (`TensionAnalysis\Corpus.cs`, `LimitFor`): the two agree up to five distinct pitches and part
   at six or more, where the ENGINE's function went on measuring with two doublings and returned
   11.5 and the ANALYZER's copy returns Infinity ("beyond the oracle's construction"). So the
   removal WAS behavior-neutral in the engine at every tone count, and the question as put to him
   (that the old ceiling set no limit at six or more) described the analyzer's copy, not the
   engine; he was told so. TN-10's 2026-10-24 correction ("for n = 3, 4 and 5") was a
   wrong-direction correction for the engine's function and is reversed. DONE: T §4(b) restores
   "n = 3, 4, 5 and 6" for the engine, names the analyzer's departure, keeps "behavior-neutral"
   with "in the engine, at every tone count", and attributes the 0.94-point gap (19.5% against
   18.6%) to the analyzer's copy; T §1.3's "identical to those used here" now reads "up to five
   distinct pitches". Still open for his decision: DR-19, VC-7, PS-22.

9. **2026-10-25, his "yes" to the eighth question** (DR-19): §14.5 adopts the reproducible
   baseline. DONE: the headline now reads 34.3% against a 14.2% baseline, a 2.4× concentration
   (each diminished run, at its own length, placed at every quarter position of its own
   movement), with the 1.9–2.5× range kept and the old 17.1% / 2.0× named in a note as not
   reproducible; §14.6 item 2 and §15's arrival-cell paragraph re-quoted 2.0× → 2.4×. No other
   Palestrina document quoted the figure; no engine value rests on it. Still open for his
   decision: VC-7, PS-22.

10. **2026-10-25, his "yes" to the ninth question** (VC-7): §8.1 drops "the sharpest positional
    concentration anywhere in the corpus" and its "sharpest of all for equal-named pairs". DONE:
    now "a strong positional concentration, about three and a half times a middle tenth's share
    (27.4–29.4% against about 8%), … strongest for equal-named pairs", with the old wording named
    in a note. The superlative held only under the midpoint reading and lost to §15.3's
    suspension cell (twelve- to twenty-three-fold), which keeps the document's one superlative.
    Still open for his decision: PS-22.

11. **2026-10-25, his ruling on the tenth question** (PS-22): "end of a piece doesn't count as a
    pause." DONE in the corpus document, from the round-2 verifier's counts
    (`round2/position-in-span/arrivals_out.txt`, "pause inside-or-at, movement end excluded"):
    general pause after a cadence 0.6% of resolved arrivals (57, every one a silence beginning
    exactly one semibreve after) and 0.1% of evaded ones (18, all strictly inside), where it read
    0.7% / 0.3% (73 / 56, counting the 16 and 38 movements that end at or before the semibreve).
    Changed in §13.6's table and its paragraph, §10 item 40 and §13.9's seam-planner targets.
    The closed-interval convention is kept and stated. **Not changed:** the analyzer's
    `GeneralPause` flag and its generated report (`PALESTRINA_ANALYSIS.md`) still count
    movement endings and print 0.7% / 0.3%; the document now states the narrower count.
    With this ruling every finding left for his decision under ruling 7 is settled.

12. **2026-10-25, his "yes" to fixing the analyzer's general-pause test** (the first "Left over"
    item in the README): `PalestrinaAnalysis\Positional.cs`, table 5, the silence scan now stops
    at the movement's last note-off (`t < mov.LastOffTick`), so the movement's own end is no
    longer a pause; the report line says so (`Program.cs`). The corpus re-run changed only
    `PALESTRINA_ANALYSIS.md` (its two general-pause lines, 0.7% → 0.6% and 0.3% → 0.1%, and the
    timestamp) and the untracked `positional_arrivals.csv`, whose flag now counts 57 of 9,806
    resolved and 18 of 16,633 evaded arrivals — the round-2 verifier's "movement end excluded"
    counts, and the figures the corpus document already states under ruling 11. Every other
    result file byte-identical. The PDF report was not regenerated (stale since 2026-08-19).

13. **2026-10-25, his "yes" to re-running §18** (the second "Left over" item): the app built in
    this folder first (its `bin\Debug\Zylafaun.dll` was the 2026-08-19 build, older than the C91
    move of the measurement chain into the app), then `SonoritySequence` run over the whole
    corpus. Every §18 file moved but `slice_repeats.csv`. Two causes, separated by splitting the
    row differences: the motet (now 117 breves, was 58.5; 424 of 233,072 entries), and the app's
    harmonic analyzer, changed by the Hindemith thread 2026-09-08 to 2026-10-18, which now names
    every set — 0 unnamed classes where August had 190 (21,014 entries, 6.31% of time); about
    22,000 entries outside the motet changed class name; the census fell from 355 classes to
    229 as formerly distinct unnamed sets took names other sets already bore. The roots barely
    moved (every §18.7 share unchanged at printed precision). Checked by running the round-1
    and round-2 sonority-sequence scripts over the August files (they reproduce every printed
    August figure) and over the new ones (their internal checks against the tool's files agree,
    but for six Mixolydian change-position cells, 92 of 231,612, that disagreed the same way in
    August). §18 re-quoted with the old figures named: §18.1 counts and a new "Vintage"
    paragraph (its 2026-10-24 version expected 1 more suspension and 67 more irregular-holds
    from `dissonance_events.csv`; the re-run finds only the 2 passing tones), §18.2 the census
    (229 classes, 226 names, three names under two tags), §18.3 M1 (24,658 chains, 89.4%
    minimal, 2,608 of length ≥ 4, 83 of length 6, tail 115 vs 143, per mode 1.1–1.4, pooled
    0.99–1.24, "C Major Eleventh"↔C Major now ranking), §18.4 M2 (82.5%, 16.8–18.2%, four or
    more 1 in 138), §18.5 M3 (37.5%, quarter 5 22.8%, even quarters 4.4–7.2%), §18.7's two
    counts; §1.1's vintage sentence; the analyzer README's re-run history. Script copies and
    outputs: the driver `refresh/run_audit_scripts.pl` (runs those scripts against a chosen Results folder) and `refresh/split_diff.pl` (splits row differences into the motet and the rest) are kept; their outputs were not.

14. **2026-10-25, his "yes" to rebuilding the PDF report** (stale since 2026-08-19):
    `Report\build-report-pdf.ps1` run over the three current reports. Its title page had been
    typed in for the 37-movement corpus (37 movements, 191 voices, 35,448 notes) and still said
    so in every PDF built after the enlargement; it now reads the movements, voices, notes and
    the per-source split from the corpus analyzer's own report (1,319 movements, 6,309 voices,
    670,523 notes), and its provenance note names the kern and MIDI sources and all three
    analyses. Checked in the intermediate HTML: the title page, the three reports, today's
    general-pause line and the re-run sonority-sequence report are all in it.

15. **2026-10-25, his order to address the ISS-135 status line and the "2,214 voicings" count**,
    with his question whether the engine comment had to wait for the counterpoint thread. It did
    not: the counterpoint folder (`E:\ZylaphonX\Zylafaun-ctp`, `wip/counterpoint-agent-studio`)
    stood level with master at c1876e08, its copy of `SonorityTensionOracle.cs` was identical to
    this tree's and untouched since 2026-10-19, and the comment states a measurement, which is
    this thread's. Edited here, so it reaches master at the next full merge and the counterpoint
    branch when it next takes master; the counterpoint folder itself was not touched. DONE: the
    count stripped from the comment, which now cites the 150,330 major- and minor-triad slices
    instead (TN-14); in RULINGS.md D108.1 and ISSUES_RESOLVED.md ISS-134, records kept verbatim,
    a dated bracketed correction set beside the count rather than the count deleted; the ISS-135
    card's status line, its (b) heading and its measurement paragraph brought up to the
    2026-08-14 measurement (§14), the design named open and the counterpoint thread's.

16. **2026-10-25, his "yes" to fixing the two wording items in the Counterpoint Agent Studio's
    plans** from this tree, on the reasoning of ruling 15 (both files identical in
    `E:\ZylaphonX\Zylafaun-ctp` and that branch level with master). DONE:
    `SEAM_TEXTURE_PLAN.md` — "a reduced section runs a median of five bars" now reads 20 quarters,
    two and a half bars of 4/2, the old wording named (RP-1); `FREE_FABRIC_MODE_PLAN.md` §7 item
    1, a record of his ruling C37 — its words kept, and a dated bracketed note beside them giving
    the corpus proportions (the last suspension cadence on the final in 967 of 1,276 movements,
    75.8%; the plagal-type extension 5.7% to 9.7%, not "often"; CL-5). Left for that thread: the
    chain-length check on `limit-parallel-imperfects` (rulings 5 and 6), which is tuning, not
    wording.

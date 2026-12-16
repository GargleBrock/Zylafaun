# Independent audit, round 1 — auditor `sonority-sequence` (2026-10-24)

## Header

**Sections audited:** `Design, etc/PALESTRINA_CORPUS_HEURISTICS.md` §18 (lines 2441–2637): the reduction (§18.1),
the class census (§18.2), M1 period-2 oscillation (§18.3), M2 period-1 restatement (§18.4), M3 harmonic rhythm
(§18.5), M4/M5 literal repetition (§18.6), root motion by root basis (§18.7), plus the numbers in the section's
preamble (decisions 2 and 4, the verification paragraph). §10 (lines 1015–1150) was searched for quotations of §18:
it contains none (its item "18." is an unrelated constraint number), so there was nothing to cross-check there.

**Files used (all under `Tools/PalestrinaCorpus/Results/`):** skeleton_entries.csv, skeleton_exceptions.csv,
oscillation_chains.csv, statement_histogram.csv, harmonic_rhythm.csv, change_positions.csv, sonority_class_census.csv,
root_motion_transitions.csv, figure_restatements.csv, slice_repeats.csv (all dated 2026-08-19); slices.csv, notes.csv,
dissonance_events.csv (2026-10-24 re-run). The pre-aggregated files (statement_histogram, harmonic_rhythm,
change_positions, sonority_class_census, root_motion_transitions, oscillation_chains) were each recomputed from
skeleton_entries.csv; M4 and M5 were recomputed from notes.csv and slices.csv.

**Scripts written** (`Tools/PalestrinaCorpus/IndependentAudit/round1/sonority-sequence/`):
`a_reduction.pl` (exceptions, entries, pauses, the short-sonority rule under eight candidate definitions, cross-check
against today's grammar output; writes `absorbed_entries.csv`), `b_census.pl`, `c_m1.pl`, `d_m2.pl`, `e_m3.pl`,
`f_m4m5.pl`, `f2_m5_variants.pl`, `f3_m5_grid.pl`, `g_root.pl`, `h_motet_vintage.pl`, `i_per_movement.pl`,
`j_weakpairs.pl`.

**Definitions I had to pin down (the document does not state them; each reproduces the file exactly):**
- *Short-sonority rule:* an entry of strictly fewer than 384 ticks (under a minim) whose two neighbours in the same
  pause-free run share a class is removed and the neighbours merge into one entry whose statement count is the sum
  of the two neighbours' (not including the absorbed entry's). Each absorption removes two entries. "Under or
  equal to a minim" gives 21,915 absorptions, so the rule is strict.
- *M1 chain:* a maximal run of entries, within a pause-free run, in which every entry's class equals the class two
  entries earlier; length ≥ 3; Repetitions = floor(length/2); a chain's last entry may open the next chain.
- *Transitions:* adjacent entries of one movement, not across a general pause; root motion from the RootPc
  difference (0 same; 1–2 up 2nd; 3–4 up 3rd; 5 down 5th; 6 tritone; 7 up 5th; 8–9 down 3rd; 10–11 down 2nd);
  "no-root" when either end is a tritone dyad.
- *M4:* within one voice, notes are grouped between rests (a gap after a note's end); a rest-group restatement is a
  group identical in pitch and duration to the group before it; a window-n restatement is n consecutive notes
  identical to the n notes just before them inside one group. No minimum group size was needed: every rest-group
  hit has at least 4 notes.
- *M5:* a semibreve (768-tick) window beginning at a slice boundary whose every voice is identical to the preceding
  semibreve in pitch, onset relative to the window, duration clipped to the window, and attacked-versus-held status,
  with at least one attack in each of the two windows. Windows on the semibreve grid alone reproduce only 103 of
  the 111 rows; windows at every minim reproduce 111 plus 2 extras; adding "starts at a slice boundary" gives
  exactly the 111.

**Data vintage.** The §18 files are of 2026-08-19; slices.csv, notes.csv and dissonance_events.csv are of 2026-10-24.
For the one MIDI motet the difference is not at the second decimal: in the August skeleton the motet spans 89,856 ticks
(58.5 breves, 4-quarter bars, mean entry 205 ticks); in today's slices and notes it spans 179,712 ticks (117 breves,
8-quarter bars) — exactly double. Its August M4 window-3 hit at tick 52,224 is today's hit at tick 104,448. The
motet contributes 436 of 233,100 skeleton entries (0.19%), so every corpus-wide §18 figure would move by at most
about 0.1–0.2 points on a re-run; the per-mode rows labelled "unknown" in harmonic_rhythm.csv and
change_positions.csv describe this half-scale motet and are not a mode. The document never quotes them.

## Table

`#` | doc line | claim as printed | recomputed | verdict | note
---|---|---|---|---|---
1 | 2454–2457 | skeleton_entries, skeleton_exceptions, oscillation_chains "over 1 MB each" | 21.4 MB, 4.0 MB, 3.1 MB | AGREES |
2 | 2492 | 155 neighbor events filed as exceptions | 155 | AGREES | skeleton_exceptions.csv
3 | 2492 | 94 passing events filed as exceptions | 94 | AGREES |
4 | 2504 | same class on both sides of a general pause 52 times | 52 (of 142 pauses) | AGREES | skeleton_entries, PauseBefore=True rows
5 | 2514 | the 15,461 absorption count | 15,461 | AGREES | see pinned rule
6 | 2515 | the 38,238 exception total | 38,238 | AGREES |
7 | 2516 | M4's 67 | 67 | AGREES | from figure_restatements.csv and from notes.csv
8 | 2516 | M5's 0 and 111 | 0 and 111 | AGREES | from slice_repeats.csv and from notes.csv/slices.csv
9 | 2523 | over 1,319 movements | 1,319 files in skeleton_entries.csv and notes.csv | AGREES |
10 | 2523 | 42,339 ornament tones deleted | no §18 file lists them; today's dissonance_events.csv: 42,590 minus the 249 residue = 42,341 | DIFFERS | MINOR; −2, all in passing; cross-vintage grammar output (finding 4)
11 | 2524 | passing 31,929 | 32,025 − 94 residue = 31,931 (today's grammar) | DIFFERS | MINOR; cross-vintage
12 | 2524 | neighbor 7,789 | 7,944 − 155 residue = 7,789 | AGREES | cross-check exact
13 | 2524 | escape 1,502 | 1,502 | AGREES | cross-check exact
14 | 2524 | cambiata 659 | 659 | AGREES |
15 | 2524 | anticipation 460 | 460 | AGREES |
16 | 2524–2525 | 31,785 substituted by their resolutions | 32,302 (today's grammar) | DIFFERS | MINOR; +517 (1.6%), all in suspensions; not the motet (61 suspensions today); finding 4
17 | 2525 | suspensions 29,506 | 30,023 (today's grammar; §4's own table, line 536, prints 30,023) | DIFFERS | MINOR; §18 stale against §4 (finding 4)
18 | 2525 | appoggiaturas 2,279 | 2,279 | AGREES |
19 | 2526 | exceptions 38,238 | 38,238 rows in skeleton_exceptions.csv | AGREES | today's grammar would give 38,056 + 249 = 38,305
20 | 2527 | irregular-hold 36,124 | 36,124 (file); today's grammar 36,191, the +67 spread over 64 kern files | AGREES | file exact; vintage note in finding 4
21 | 2528 | other-struck 1,542 | 1,542 (file and today) | AGREES |
22 | 2529 | entered-from-rest 323 | 323 (file and today) | AGREES |
23 | 2529 | plus the 155 + 94 substitution-note residue | 155 + 94; 36,124 + 1,542 + 323 + 249 = 38,238 | AGREES |
24 | 2531 | skeleton entries 233,100 ("plain") | 233,100 | AGREES |
25 | 2532–2533 | an entry under a minim between two same-class entries is absorbed: absorbs 15,461 | 15,461 with "strictly under 384 ticks"; 21,915 with "384 or under" | AGREES | the strict reading is the file's; statement histogram reproduced row for row
26 | 2534 | leaving 202,178 ("short-absorbed") | 202,178 = 233,100 − 2 × 15,461 | AGREES | the printed subtraction does not work as written (finding 5)
27 | 2534 | the bound: 36,757 deleted | — | NOT RECOMPUTABLE | no CSV of the commission-literal run is tracked
28 | 2534–2535 | the bound: 22,689 substituted | — | NOT RECOMPUTABLE |
29 | 2535 | the bound: 53,489 exceptions | — | NOT RECOMPUTABLE |
30 | 2535 | the bound: 233,018 entries | — | NOT RECOMPUTABLE |
31 | 2539 | eight of the top nine classes are major/minor triads | 8 of top 9 by sounding time | AGREES |
32 | 2540 | jointly 52.0% of skeleton sounding time | 51.97% (92,118,744 ticks total) | AGREES |
33 | 2540 | C Major Triad 10.0% | 9.97% | AGREES |
34 | 2540 | G Major 8.5% | 8.53% | AGREES |
35 | 2540 | D Minor 8.3% | 8.31% | AGREES |
36 | 2541 | F Major 8.1% | 8.06% | AGREES |
37 | 2541 | A Minor 6.5% | 6.46% | AGREES |
38 | 2541 | G Minor 4.5% | 4.47% | AGREES |
39 | 2541 | D Major 3.1% | 3.12% | AGREES |
40 | 2541 | B♭ Major 3.0% | 3.04% ("Bb Major Triad") | AGREES |
41 | 2542 | first non-triad class is "C Major Third" 3.1%, eighth by time | 3.09%, rank 8 | AGREES |
42 | 2543 | Zero analyzer refusals | 187 classes (21,007 entries, 6.3% of skeleton time) are "unnamed {…}" pitch-class-set classes; 14 classes (131 entries) carry "?" inside their name | DEFINITION-DEPENDENT | finding 3
43 | 2543 | every class carries its root-basis tag in sonority_class_census.csv | 355 rows, all tagged, all 355 (ticks, entries, tag) reproduced | AGREES | one name under two tags, finding 10
44 | 2547–2548 | plain: 24,648 maximal alternation chains of length ≥ 3 | 24,648 (file; and 24,648 rescanned from skeleton_entries, every chain's file, start and length identical) | AGREES |
45 | 2548 | 22,208 of them (90.1%) are A–B–A | 22,208; 90.10% | AGREES |
46 | 2549 | length ≥ 4 is 2,440 chains | 2,440 | AGREES |
47 | 2549 | ~2 per movement | 2,440 / 1,319 = 1.85 | AGREES |
48 | 2549–2550 | length 6 is 73 | 73 | AGREES |
49 | 2550 | maximum 13 entries (6 repetitions), once | 13, Repetitions 6, one chain (Agnus_II_51) | AGREES |
50 | 2551 | short-absorbed tail: length ≥ 6: 114 vs 128 | 114 (short-absorbed), 128 (plain); my absorbed skeleton rescanned gives the same 10,546 chains as the file | AGREES |
51 | 2552 | C Major↔G Major (282 chains) | 282 = C Major↔G Major chains of length ≥ 4 in the plain variant; all lengths: 866 | AGREES | the restriction is unstated (finding 6)
52 | 2552–2553 | and the single length-13 chain | the one length-13 chain is G Major↔C Major | AGREES |
53 | 2553 | pairs rank: C Major↔G Major, C Major↔F Major, A Major↔D Minor | length ≥ 4: 282 / 128 / 120 (plain, with two dyad pairs between), 338 / 148 / 139 (short-absorbed, top three) | AGREES |
54 | 2554–2555 | in plain, G Major↔"G Perfect Fourth" and D Minor↔"D Perfect Fifth" also rank | length ≥ 4: 127 and 123 (ranks 3 and 4); all lengths: 623 and 566 (ranks 2 and 5) | AGREES |
55 | 2556–2557 | per mode 1.0–1.3 length-≥4 chains per 100 entries | mean of per-movement rates 1.00–1.31 (six named modes); pooled rate per mode 0.95–1.15 | DEFINITION-DEPENDENT | finding 1
56 | 2561 | plain: 82.6% of entries stated once | 82.55% (192,434 / 233,100) | AGREES | histogram file reproduced row for row
57 | 2561 | 14.5% twice | 14.50% | AGREES |
58 | 2561 | 2.2% three times | 2.23% | AGREES |
59 | 2561–2562 | ≥ 5 statements 0.2% (482) | 482; 0.21% | AGREES |
60 | 2562 | short-absorbed 76.0% once | 75.99% (153,636 / 202,178) | AGREES |
61 | 2562 | 18.2% twice | 18.18% | AGREES |
62 | 2562 | 4.1% three times | 4.10% | AGREES |
63 | 2562 | ≥ 5 is 955 | 955 | AGREES |
64 | 2563 | per mode share restated at all 16.8–18.1% | mean of per-movement shares 16.84–18.14%; pooled 16.99–18.00% | DEFINITION-DEPENDENT | finding 1
65 | 2564 | about one entry in six is struck twice | restated at all 17.45% = one in 5.7; exactly twice 14.50% = one in 6.9 | AGREES |
66 | 2565–2566 | a fourth statement is a one-in-two-hundred event | exactly four statements 1,201 = one in 194; four or more 1,683 = one in 139 | DEFINITION-DEPENDENT | finding 7
67 | 2570–2571 | minim-to-three-semiminims is the mode (39.7%) | 39.69% (92,512) | AGREES | all 8 bins × 8 modes of harmonic_rhythm.csv reproduced; bins are half-open at 192/384/576/768/1152/1536/3072 ticks
68 | 2571 | half-to-minim 37.6% | 37.57% | AGREES |
69 | 2571 | semibreve-class 12.3% | 12.30% (the semibreve-to-under-three-minims bin alone; with the three-minims-to-breve bin 13.35%) | AGREES |
70 | 2571 | under half a minim 2.7% | 2.74% | AGREES |
71 | 2571–2572 | longer than a breve 1.7% | 1.71% (breve-to-long 1.47% + long-or-more 0.25%) | AGREES |
72 | 2572 | mean entry duration per mode 1.0–1.1 minims | 1.02–1.07 (six named modes), unclassified 1.11; the motet 0.53 (August half-scale) | AGREES |
73 | 2572–2573 | class changes per breve 3.6–3.9 | 1536 / mean: 3.75–3.94 (named modes), unclassified 3.59; entries per breve of movement span (today's slices) 3.59–3.94 | AGREES |
74 | 2574–2575 | quarter 1 carries 23.8% | 23.76% of 231,639 change points (file); 23.74% recomputed by mapping entries onto today's slices | AGREES |
75 | 2575 | quarter 5 22.7% | 22.72% (file); 22.74% recomputed | AGREES |
76 | 2575 | quarter 3 15.0% | 15.04%; 15.02% | AGREES |
77 | 2575 | quarter 7 14.5% | 14.47%; 14.49% | AGREES |
78 | 2576 | even quarters 4.4–7.3% each | 4.41, 7.26, 4.53, 6.19% | AGREES |
79 | 2576 | off-grid 1.6% | 1.63% | AGREES |
80 | 2576 | strong 45.7% | 45.74%; 45.71% | AGREES |
81 | 2576–2577 | weak 30.3% | 30.30%; 30.29% | AGREES |
82 | 2577 | off 24.0% | 23.96%; 24.00% | AGREES | 18 cells differ between my mapping and the file's 75 rows (the motet's 4- vs 8-quarter bar; one kern 2/2 file, Agnus_III_a); the shares do not move
83 | 2582–2583 | M4: 67 times in 670,523 notes | 67 from figure_restatements.csv; 67 rescanned from notes.csv (670,523 notes), all 67 at the same file, voice and tick | AGREES |
84 | 2583 | 66 a single restatement, one A–A–A | 66 with 2 statements, 1 with 3 (an outer-bottom voice) | AGREES |
85 | 2583–2584 | internal 33, outer-bottom 25, outer-top 9 | 33 / 25 / 9 (file and rescanned) | AGREES |
86 | 2584–2585 | window-based 3/4/5-note: 572 / 37 / 23 | 572 / 37 / 23 (file); 572 / 37 / 23 rescanned from today's notes.csv (the motet's one hit moved by the vintage factor 2) | AGREES |
87 | 2585 | every one a single restatement | all 632 window rows have 2 statements; rescanned likewise | AGREES |
88 | 2585–2586 | rate per mode 0.0–0.2 per 1,000 notes | rest-group hits per 1,000 notes: Phrygian 0.02, Dorian 0.09, Aeolian 0.10, Mixolydian 0.11, Lydian 0.12, Ionian 0.16 | AGREES |
89 | 2589–2590 | M5 breve-long literal repeat: 0 | 0 under the pinned definition at every grid tested (and 0 at a slice-boundary start even without the attack requirement) | AGREES |
90 | 2590–2591 | semibreve-long literal repeat: 111 | 111 rows in slice_repeats.csv; 111 recomputed from today's notes.csv with the pinned definition, same files and ticks | AGREES | the definition is unstated (finding 11)
91 | 2591 | 104 movements | 104 distinct files (file and recomputed) | AGREES |
92 | 2591 | one per twelve movements | 1,319 / 104 = 12.7 | AGREES |
93 | 2592 | 36 of the 111 stand in measures 1–3 | 36 (file Measure ≤ 3); 36 recomputed with today's slice measures | AGREES |
94 | 2603–2605 | seven root-basis tags, strong = triad-or-larger, fifth-dyad, fourth-dyad | the seven tags are the only values in the data; 69.1% / 2.7% / 3.8% of skeleton time | AGREES |
95 | 2609 | 231,639 transitions | 231,639 = 233,100 entries − 1,319 first entries − 142 pause entries; the whole 1,329-cell matrix reproduced cell for cell | AGREES |
96 | 2609 | 59.6% strong-rooted at both ends (138,146) | 138,146; 59.64% | AGREES |
97 | 2610 | two fifths of all transitions would have laundered weak roots | 100 − 59.64 = 40.4% | AGREES |
98 | 2611 | triad↔triad 49.4% | 49.39% (114,407) | AGREES |
99 | 2612 | biggest weak classes triad↔third-or-sixth-dyad 11.6% + 11.3% | 11.64% + 11.32%; the next weak pair (dyad↔dyad) is 3.91% | AGREES |
100 | 2614 | strong-rooted: same root 22.7% | 22.66% (31,310 / 138,146) | AGREES |
101 | 2615 | down a 5th 21.9% | 21.91% | AGREES |
102 | 2616 | up a 5th 16.7% | 16.70% | AGREES |
103 | 2616 | fifth-class 38.6% | 38.61% | AGREES |
104 | 2616–2617 | up a 2nd 11.1% | 11.13% | AGREES |
105 | 2617 | down a 2nd 8.4% | 8.43% | AGREES |
106 | 2617 | down a 3rd 10.0% | 9.96% | AGREES |
107 | 2617 | up a 3rd 8.6% | 8.56% | AGREES |
108 | 2617–2618 | tritone 0.6% | 0.65% | AGREES | at the edge of rounding (0.648)
109 | 2619 | all endpoints: up-2nd 13.9% | 13.90% of all 231,639 (13.94% of the 230,879 rooted ones) | AGREES |
110 | 2620 | down-2nd 10.7% | 10.68% (10.71%) | AGREES |
111 | 2622 | per mode fifth-class share 37.6–39.6% | mean of per-movement shares 37.64–39.56% (six named modes); pooled per mode 37.14–39.66% (Phrygian lowest, Mixolydian highest) | DEFINITION-DEPENDENT | finding 1
112 | 2622 | with errors of 0.7–1.3 | standard error of the per-movement mean 0.43–0.87; binomial standard error of the pooled share 0.25–0.46; neither gives 0.7–1.3 | DEFINITION-DEPENDENT | finding 2
113 | 2636–2637 | M1 chains overlap by one entry at their joints | the scanner that lets a chain's last entry open the next one reproduces every chain in the file | AGREES |

**Verdict counts:** AGREES 99 · DIFFERS 4 · DEFINITION-DEPENDENT 6 · NOT RECOMPUTABLE 4 (113 rows).

## Findings

1. **The three per-mode ranges are averages over movements, not shares of the pooled counts, and the text does not say
   so** (lines 2556–2557, 2563, 2622). Taking each movement's own rate and averaging reproduces the document exactly:
   1.00–1.31 length-≥4 chains per 100 entries, 16.84–18.14% of entries restated, 37.64–39.56% fifth-class motion. Adding
   up the counts for a whole mode first gives 0.95–1.15, 16.99–18.00% and 37.14–39.66% instead. The conclusions (flat
   across modes) hold either way, but a reader checking the figures from the CSVs gets the second set.

2. **The "errors of 0.7–1.3" on the per-mode fifth-class share cannot be reproduced** (line 2622). The standard error
   of the movement average is 0.43–0.87; the binomial error of the pooled share is 0.25–0.46. Under the smaller
   errors the gap between Phrygian (37.1%) and Mixolydian (39.7%) is about five standard errors, so "differences at
   the error floor" rests on the error model the document does not state. Minor: the spread is 2.5 points either way.

3. **"Zero analyzer refusals" (line 2543) sits beside 187 classes the analyzer could not name.** The section's own
   definition says that where the analyzer has no name it answers "?" and the class keeps its pitch-class set as its
   identity; the census shows 187 such "unnamed {…}" classes with 21,007 entries and 6.3% of skeleton time. A further
   14 classes (131 entries, 0.03% of time) carry a "?" inside the name itself ("G ? + Db": an unnamed base chord plus an
   added tone), where the pitch-class-set fallback was not applied, so two different unnamed base chords with the same
   added tone would fall into one class — which the CSVs cannot confirm or refute, since they store the name, not the
   set. Either "refusal" means something narrower than the "?" answer, in which case the sentence should say what, or
   the sentence is wrong.

4. **§18.1's deletion and substitution counts come from an older grammar run than §4's table in the same document**
   (lines 2524–2527 against lines 534–536). §4 prints suspension 30,023, irregular-hold 36,191 and passing 32,025 from
   the 2026-10-24 run; §18 prints 29,506, 36,124 and 31,929 (+94 filed as exceptions) from 2026-08-19. The irregular-hold
   gap of 67 is spread one or two at a time over 64 kern movements, and the motet has only 61 suspensions, so this is
   not the motet's re-reading: the grammar's output over the kern files changed between the two dates. The difference is
   at most 1.7% of one category and would move §18's downstream figures by less; but the document now disagrees with
   itself by vintage, and §18's "all exact" verification applies to the August data.

5. **The arithmetic at lines 2533–2534 does not work as printed:** 233,100 entries minus 15,461 absorbed is 217,639,
   not 202,178. The figures are right because every absorption also merges the two same-class neighbours into one
   entry, removing two entries per absorption (233,100 − 2 × 15,461 = 202,178). One clause saying so would spare the
   reader the puzzle.

6. **"C Major↔G Major (282 chains …)" at line 2552 counts only chains of length 4 or more.** All C Major↔G Major
   chains in the plain variant number 866. The sentence follows one about length-≥4 chains but does not carry the
   restriction, so a reader takes 282 as the pair's total.

7. **"A fourth statement is a one-in-two-hundred event" (lines 2565–2566) depends on the reading:** entries struck
   exactly four times are 1,201 of 233,100, one in 194; entries reaching a fourth statement (four or more) are 1,683,
   one in 139. The sentence as worded suggests the second.

8. **Vintage, stated for the record (not a defect of the printed figures):** the one MIDI motet in the August §18 files
   runs at exactly half of today's tick scale (89,856 against 179,712 ticks for the same piece; 4-quarter against
   8-quarter bars). Its weight is 436 of 233,100 skeleton entries, so a re-run moves the corpus-wide figures by at most
   about 0.1–0.2 points; the rows labelled "unknown" in harmonic_rhythm.csv and change_positions.csv (mean entry 0.53
   minims, 7.5 changes per breve, a 4-quarter bar) describe the half-scale motet and should not be read as a mode. The
   M4 and M5 surface counts are unchanged by the re-reading (the motet's one window-3 hit simply moves from tick 52,224
   to 104,448).

9. **The two deletion counts that disagree with today's grammar output** (lines 2523–2525: passing 31,929 against
   31,931; suspensions 29,506 against 30,023) are the only §18.1 figures no §18 CSV carries at event level, so they
   could be checked only across the vintage gap of finding 4. The other seven kinds (neighbor, escape, cambiata,
   anticipation, appoggiatura, other-struck, entered-from-rest) agree exactly across the gap.

10. **One class name appears under two root-basis tags in the census** (sonority_class_census.csv; lines 2540–2543):
    "C Major Seventh" is both a two-note class (C and B, 57 entries, tagged second-or-seventh dyad) and a four-note
    class (886 entries, tagged triad-or-larger). The file has 355 rows but 354 distinct names. Harmless for every
    figure quoted, but a reader counting classes by name will be off by one, and it shows that the analyzer's name is
    not by itself the class identity the section says it is.

11. **The M5 definition (lines 2589–2592) is not written down and took four tries to recover.** The 111 semibreve
    repeats reproduce only when the window starts at a slice boundary (a point where some voice attacks or releases),
    every voice matches the preceding semibreve in pitch, timing, clipped duration and attacked-or-held status, and each
    window holds at least one attack. Windows on the semibreve grid alone give 103; windows at every minim without the
    slice-boundary rule give 113; dropping the attack requirement gives about 2,100 (held chords counted as repeats).
    The number is right; the text should state the rule so the next reader does not have to rediscover it.

12. **§10 (lines 1015–1150) does not quote §18**, so the cross-check the brief asks for has nothing to bite on; noted so
    that nobody reads the absence as an oversight of this audit.

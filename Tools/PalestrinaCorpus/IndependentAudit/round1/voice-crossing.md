# Independent audit, round 1 — auditor `voice-crossing` (2026-10-24)

## Header

**Sections audited** (`Design, etc\PALESTRINA_CORPUS_HEURISTICS.md`):
- §17 Voice crossing in score order, lines 2320–2440 (header, 17.1 prevalence, 17.2 episode duration, 17.3 which voices cross, 17.4 entry and exit, 17.5 station conditioning, 17.6 imitative-entry crossing, 17.7 limitations).
- §8.1 Crossing (rank frame), lines 855–888.
- §10 item 32, lines 1109–1116, against §8.1 and §17.

**Definitions read**: §1 (corpus), §3.0 (Position), §13.1 (inter-cadence spans and the four regimes), and the commissioning spec `Design, etc\PALESTRINA_VOICE_CROSSING_MEASUREMENT_SPEC.md`.

**Raw files used** (`Tools\PalestrinaCorpus\Results\`): `notes.csv` (670,523 rows, streamed), `crossing_prevalence.csv`, `crossing_episodes.csv`, `crossing_pairs.csv`, `crossing_rank_episodes.csv`, `positional_spans.csv` (the §13 spans, for the station regimes), `cadences.csv` (only to confirm that the spans' arrivals are exactly the non-evaded suspension cadences — they are, in all 1,276 movements), `phrases.csv` (header and first rows only).

**Method.** Two layers. (1) Quote checks: does the document say what the four crossing CSVs say? (2) The check that matters: a complete re-derivation of voice crossing from `notes.csv` alone — my own sweep over every pair of voices in every movement (12,636 pairs), in the written-score frame (`ScoreIndex`) and in the mean-pitch rank frame (`Rank`), with my own episode segmentation, entry/exit reading, entry-proximity flags, station regimes and phrase positions. The sweep reproduces the analyzer's `crossing_prevalence.csv` on all 12,636 pair rows (both-sounding, crossed and unison ticks, episode counts, pair class, pair kind, equal-named flag — all exact) and `crossing_episodes.csv` on all 33,431 episode rows (start tick, duration, depth, entry, exit, exit state, both entry-proximity flags — all exact); in the rank frame it reproduces `crossing_pairs.csv` by kind and all 29,522 rows of `crossing_rank_episodes.csv` (duration, depth, and the two phrase positions in 29,496 / 29,477 of them, the remainder being join collisions in movements with two identically named pairs). The only analyzer column I could not reproduce exactly is the per-episode `Station` label (best 94.4%); the §17.5 headline shares nonetheless reproduce under the natural time-weighted reading (row 58–63).

**Scripts** (all in `Tools\PalestrinaCorpus\IndependentAudit\round1\voice-crossing\`):
- `01_census.pl` — column census of the four crossing CSVs.
- `02_notes_sanity.pl` — structure of notes.csv (grouping, dense indices, overlaps, voice names, frame check).
- `03_score_csv_check.pl` — §17 quote check against the two score-frame CSVs.
- `04_rank_csv_check.pl` — §8.1 quote check against the two rank-frame CSVs.
- `05_station_def.pl` — first station-regime test (its cadence cross-check line tests the wrong column values; superseded by 07c).
- `06_sweep.pl` — the independent re-derivation from notes.csv; writes `vc_pairs.csv`, `vc_episodes.csv`, `vc_station.csv` (in the same folder).
- `07a_rank_oddity.pl` — the one movement with non-dense ranks; the frame check under three readings.
- `07b_duration_subsets.pl` — duration statistics by subset; the DurQuarters anomalies.
- `07c_station_diag.pl`, `07d_station_variants.pl` — which arrival set and which rule reproduce the Station column.
- `08_compare.pl` — pair-by-pair and episode-by-episode comparison of my sweep with the analyzer's CSVs; every §17 and §8.1 headline from my data.
- `09_rank_fix_and_position.pl` — rank adjacency by rank order; what the phrase-position 1.0 rows are.
- `10_position_probe.pl`, `11_position_midpoint.pl` — recovering and verifying the analyzer's phrase-position definition.

**Units.** Ticks, 192 per quarter; minim 384, semibreve 768, breve 1,536. Percentages of time are tick-weighted; episode shares are counts. Percentiles: medians exact (even n: both middle values reported when they differ); p90 by nearest rank.

## Table

| # | doc line | claim as printed | recomputed | verdict | note |
|---|---|---|---|---|---|
| 1 | 2337 | written order and mean-pitch rank order agree in only 816 of 1,319 movements | 816 movements where the voices ordered by `Rank` stand in written order; 815 if one demands Rank number == ScoreIndex | AGREES | the one MIDI motet carries ranks 0, 2, 4, 6 (its old channel scheme), so only the order reading gives 816. Ranking the voices myself by count-weighted mean pitch also gives 816 |
| 2 | 2345 | equal-named name normalization: 0 rows disagree | my own normalization (lower-case, strip spaces and trailing numerals) agrees with `EqualNamed` on 12,636 of 12,636 pair rows | AGREES | the kern names carry no numerals at all (tenor, calto, cant, bass, barit); only the motet's "Bass 1" has one |
| 3 | 2346–2348 | 32-tick walker reproduced the crossed share on all 15 sampled movements | the 15 movements are not named; superseded: my sweep reproduces both-sounding, crossed and unison ticks exactly on all 12,636 pairs of all 1,319 movements | NOT RECOMPUTABLE | the claim is the author's process, not a corpus figure |
| 4 | 2353 | crossed 13.4% of both-sounding time (adjacent pairs) | 13.36% (of 235,966,336 ticks) | AGREES | |
| 5 | 2353 | unison 5.6% | 5.63% | AGREES | |
| 6 | 2354 | written order 81.0% | 81.01% | AGREES | |
| 7 | 2354 | 23,855 episodes | 23,855 | AGREES | from notes.csv and from the CSV |
| 8 | 2354 | 1,300 of 1,319 movements contain crossing | 1,300 with adjacent crossing (1,301 counting non-adjacent pairs) | AGREES | |
| 9 | 2359 | equal-named crossed 44.4% | 44.37% (1,093 pairs, 46,244,736 ticks) | AGREES | |
| 10 | 2359 | equal-named unison 8.2% | 8.17% | AGREES | |
| 11 | 2359 | equal-named written order 47.5% | 47.46% | AGREES | |
| 12 | 2360 | differently-named crossed 5.8% | 5.80% (3,897 pairs, 189,721,600 ticks) | AGREES | |
| 13 | 2360 | differently-named unison 5.0% | 5.01% | AGREES | |
| 14 | 2360 | differently-named written order 89.2% | 89.19% | AGREES | |
| 15 | 2365 | differently-named internal/internal 10.1% | 10.05% | AGREES | within tolerance; prints 10.1 or 10.0 |
| 16 | 2365 | differently-named outer-top/internal 3.1% | 3.06% | AGREES | |
| 17 | 2365 | differently-named internal/outer-bottom 2.7% | 2.69% | AGREES | |
| 18 | 2366–2368 | 5.8%, not 13.4%; equal-named 44.4% | same figures as rows 4, 9, 12 | AGREES | |
| 19 | 2372 | median 4 quarters (all adjacent episodes) | 4 (both middle values 4) | AGREES | |
| 20 | 2372 | p90 15q | 15 | AGREES | |
| 21 | 2372 | max 102q | 102 | AGREES | |
| 22 | 2372–2373 | up to a minim 27.9% | 27.84% (6,641 of 23,855; a duration of exactly one minim goes to this bucket) | AGREES | within 0.1 point, but prints 27.8 at the document's precision; the four buckets as printed sum to 100.1 |
| 23 | 2373 | minim–semibreve 24.5% | 24.50% (5,845) | AGREES | |
| 24 | 2373 | semibreve–breve 23.9% | 23.89% (5,698) | AGREES | |
| 25 | 2373 | longer than a breve 23.8% | 23.77% (5,671) | AGREES | |
| 26 | 2374 | 5,669 episodes (longer than a breve) | 5,671 — in the CSV (DurTicks > 1,536, and equally DurQuarters > 8) and from notes.csv | DIFFERS (MINOR) | two episodes short; the share (row 25) is unaffected |
| 27 | 2374–2375 | the longest is 102 quarters, tenor under tenor for 12¾ bars | Gloria_58.krn, bar 30, tenor (score index 2) over tenor (3), 19,584 ticks = 102q = 12.75 bars | AGREES | |
| 28 | 2375 | differently-named pairs alone: median 3q | 4q (11,807 episodes; 42.5% are shorter than 4q, 66.0% at most 4q) | DIFFERS | see Finding 1 |
| 29 | 2375 | differently-named: p90 12q | 9.5q nearest rank (9.4 interpolated) | DIFFERS | see Finding 1 |
| 30 | 2376 | differently-named: longer than a breve 18.6% | 10.87% (1,283 of 11,807) | DIFFERS (MATERIAL) | see Finding 1; no subset of the episodes file reproduces the printed trio |
| 31 | 2376–2377 | a full-semibreve episode sits above only 32.3% of corpus episodes | 32.27% of adjacent episodes are shorter than 4q | AGREES | |
| 32 | 2377–2378 | a two-semibreve stretch is only at the 68th percentile | 68.39% are shorter than 8q | AGREES | |
| 33 | 2380 | top voice under an unequal neighbor: a 3.1%-of-time state | 3.06% (row 16) | AGREES | |
| 34 | 2385–2386 | internal/internal holds 16,478 of 23,855 episodes | 16,478 | AGREES | |
| 35 | 2386 | 20.4% of its time crossed | 20.37% (all adjacent internal/internal pairs, 109,744,448 ticks) | AGREES | |
| 36 | 2387 | episodes involving the written outer-bottom voice: 2,530 | 2,530 (all in the adjacent internal/outer-bottom class; the adjacent outer-top/outer-bottom class has none) | AGREES | |
| 37 | 2387 | 4.8% of that class's time | 4.81% | AGREES | |
| 38 | 2388 | differently-named 2.7% | 2.69% | AGREES | |
| 39 | 2390 | non-adjacent crossing 3.0% of non-adjacent both-sounding time | 3.03% (326,571,584 ticks) | AGREES | |
| 40 | 2391 | 9,576 episodes | 9,576 | AGREES | |
| 41 | 2391 | longest 78q | 78q (Gloria_13_b.krn, tenor over cant) | AGREES | |
| 42 | 2391–2392 | about half the adjacent differently-named rate | 3.03 / 5.80 = 0.52 | AGREES | |
| 43 | 2396 | entry both-move 8,404 | 8,404 | AGREES | |
| 44 | 2396–2397 | re-entry 8,326 | 8,325 (CSV and notes.csv) | DIFFERS (MINOR) | Finding 3 |
| 45 | 2397 | upper-moves 4,231 | 4,232 | DIFFERS (MINOR) | Finding 3 |
| 46 | 2397 | lower-moves 2,894 | 2,894 | AGREES | |
| 47 | 2398 | exit both-yield 8,588 | 8,588 | AGREES | |
| 48 | 2398 | rest 8,572 | 8,571 | DIFFERS (MINOR) | Finding 3 |
| 49 | 2398 | lower-yields 3,350 | 3,350 | AGREES | |
| 50 | 2398 | upper-yields 3,345 | 3,346 | DIFFERS (MINOR) | Finding 3 |
| 51 | 2399 | single-mover entries not ended by a rest: the SAME voice returns 23.9% | 23.91% (1,079 of 4,512) | AGREES | upper-moves and lower-moves entries only |
| 52 | 2399 | the OTHER yields 19.4% | 19.41% (876) | AGREES | |
| 53 | 2399–2400 | both move 56.7% | 56.67% (2,557) | AGREES | |
| 54 | 2404 | exit state: back to written order 30.1% | 30.06% (7,171) | AGREES | |
| 55 | 2405 | to a unison 34.0% | 34.01% (8,113) | AGREES | |
| 56 | 2405 | into a rest 35.9% | 35.93% (8,571) | AGREES | |
| 57 | 2396–2397 | definition: "re-entry (the attacking voice began after a rest)" | the CSV is reproduced only if re-entry takes precedence over both-move: in 6,356 of the 8,325 re-entry episodes BOTH voices attack at the first tick. Classified both-attack-first, both-move would be 13,019 (54.6%) and re-entry 1,969 (8.3%) | DEFINITION-DEPENDENT | Finding 4; the conclusion "entries are mostly joint or new entries" holds either way |
| 58 | 2409 | crossed share within the opening regime 12.7% | 12.69% of 30,903,552 adjacent both-sounding ticks (opening span takes precedence over cadence proximity; 12.72% if proximity wins) | AGREES | regimes from the §13 spans; see Finding 5 |
| 59 | 2410 | body 13.7% | 13.65% (141,952,256 ticks) | AGREES | |
| 60 | 2410 | approach 12.7% | 12.68% (12.57% if proximity wins inside the opening span) | AGREES | |
| 61 | 2410 | suspension 13.1% | 13.14% | AGREES | |
| 62 | 2410 | arrival 12.8% | 12.76% | AGREES | |
| 63 | 2410 | after-last-arrival 13.4% | 13.36% (13.35% when the 43 movements without any §13 boundary are folded in, as the CSV does) | AGREES | |
| 64 | CSV | `Station` column of crossing_episodes.csv (the per-episode label) | no simple rule reproduces it: start tick with "opening wins" and inclusive thresholds 30,947 of 33,431 (92.6%); episode midpoint with strict thresholds 31,560 (94.4%) | DEFINITION-DEPENDENT | Finding 5; the headline shares (rows 58–63) do not depend on it |
| 65 | 2417–2418 | episodes beginning within one semibreve after the written-lower voice's entry from a rest: 30.7% | 30.71% (7,325 of 23,855; at most 768 ticks after the entry; a voice's first note counts as an entry) | AGREES | the strict "< 768" reading gives 26.4%; excluding first notes 28.4% |
| 66 | 2418 | after the written-upper voice's entry 23.0% | 23.01% (5,490) | AGREES | |
| 67 | 2418 | after either voice's 48.7% | 48.71% (11,619) | AGREES | |
| 68 | 2419 | about half of all crossing begins at or just after a new entry | 48.7% | AGREES | |
| 69 | 2430–2431 | the 0-disagreement check | 0 (row 2) | AGREES | |
| 70 | 2436 | outer-top/outer-bottom holds 3 both-sounding bars corpus-wide | 4,608 ticks = 3.00 bars (the one two-voice movement) | AGREES | |
| 71 | 858 | §8.1 equal-named: 36.0% of shared time inverted | 35.98% (1,250 pairs, 50,194,368 ticks) | AGREES | rank frame, from notes.csv and from the CSV |
| 72 | 858 | unison 9.5% | 9.45% | AGREES | |
| 73 | 858 | episodes 11,937 | 11,937 | AGREES | |
| 74 | 858 | median length 6q | 6 | AGREES | |
| 75 | 858 | median depth 5 semitones | 5 | AGREES | |
| 76 | 859 | unequal adjacent 5.8% | 5.75% (3,745 pairs) | AGREES | within tolerance |
| 77 | 859 | unison 5.5% | 5.46% | AGREES | |
| 78 | 859 | episodes 11,824 | 11,824 with adjacency by rank ORDER (a rank-difference-of-one test gives 11,804, because the motet's ranks are 0, 2, 4, 6) | AGREES | |
| 79 | 859 | median length 4q | 4 | AGREES | |
| 80 | 859 | median depth 4 | 4 | AGREES | |
| 81 | 860 | non-adjacent 1.3% | 1.34% (7,641 pairs) | AGREES | |
| 82 | 860 | unison 2.1% | 2.12% | AGREES | |
| 83 | 860 | episodes 5,761 | 5,761 | AGREES | |
| 84 | 860 | median length 4q | 4 | AGREES | |
| 85 | 860 | median depth 4 | 4 | AGREES | |
| 86 | 867 | the bucket read 11.9% (old rank-pair classifier) | historical figure of a superseded classifier | NOT RECOMPUTABLE | |
| 87 | 870 | the old corpus's 34.8% | historical figure of the 37-movement corpus | NOT RECOMPUTABLE | |
| 88 | 871 | calto/calto 37.9% | 37.94% (260 pairs) | AGREES | |
| 89 | 871 | tenor/tenor 36.5% | 36.45% (665 pairs) | AGREES | within tolerance |
| 90 | 871–872 | cant/cant 35.5% | 35.52% (237 pairs) | AGREES | |
| 91 | 872 | bass/bass 23.9% | 23.90% (88 pairs) | AGREES | |
| 92 | 872–873 | invert more than a third of their shared time, for a median of six quarters | 35.98%; median 6q | AGREES | |
| 93 | 876 | tenor over calto 34.9% | 34.93% (6 pairs, 287,232 ticks) | AGREES | |
| 94 | 876 | calto over cant 44.3% | 44.27% (3 pairs, 157,440 ticks) | AGREES | |
| 95 | 877 | tenor over barit 12.3% | 12.25% (58 pairs) | AGREES | within tolerance |
| 96 | 878 | cant over bass 0.01% of shared time non-adjacent | 0.0079% (4 episodes in 58,394,688 ticks over 1,406 pairs) | AGREES | |
| 97 | 878 | 0.00% adjacent | 0.0000% (one pair, 36,864 ticks) | AGREES | |
| 98 | 879 | across 670,523 notes | 670,523 rows in notes.csv | AGREES | |
| 99 | 881–882 | 27.4–29.4% of episodes fall in the upper voice's final tenth | file: adjacent 27.4, non-adjacent 27.6, equal-named 29.4; from notes.csv under the recovered definition (row 105): 27.5 / 27.6 / 29.5 | AGREES | definition recovered, see row 105 |
| 100 | 882 | about 8% in each middle decile | 6.5–9.9% across deciles 1–8 and the three kinds | AGREES | |
| 101 | 883–884 | lower voice's phrase: 9–13% in each of the first two deciles | 9.9–12.5% | AGREES | |
| 102 | 884 | and again at the end 13–20% | 13.0–20.3% | AGREES | |
| 103 | 886–887 | equal-named: 29.4% in the upper voice's last tenth | file 29.4; mine 29.5 | AGREES | |
| 104 | 887 | 20.2% in the lower's | file 20.2; mine 20.3 | AGREES | |
| 105 | 881–887 | what "position in the phrase" means | not stated in the document. Reproduced (29,496 / 29,477 of 29,522 positions) only as: the episode's MIDPOINT measured against the phrase's span from first onset to last onset, capped at 1.0. 6,022 episodes (20.4%) sit at exactly 1.0 — their midpoint falls on or after the onset of the phrase's last note; they are three quarters of the "final tenth". Excluding them the upper-voice deciles are flat (last decile 9.9%) | DEFINITION-DEPENDENT | Finding 7 |
| 106 | 1109 | §10 item 32: 36.0% | = §8.1 (35.98%) | AGREES | |
| 107 | 1110 | 23.9–37.9% by pair | 23.90–37.94% | AGREES | |
| 108 | 1110 | median episode 6 quarters | 6 | AGREES | |
| 109 | 1110 | median depth 5 semitones | 5 | AGREES | |
| 110 | 1111 | 5.8% as a class (different-named adjacent) | 5.75% (§8.1) | AGREES | |
| 111 | 1111 | 1.3% non-adjacent | 1.34% | AGREES | |
| 112 | 1112 | same-register pairs run to 34–44% | 34.93% and 44.27% | AGREES | |
| 113 | 1112–1113 | the top voice never goes below the bass (0.01%) | 0.0079% = 4 episodes; §8.1 says "essentially never" | AGREES (number); wording defect | Finding 8 |
| 114 | 1114 | 27–29% of episodes in its last tenth | 27.4–29.4% (file), 27.5–29.5% (mine) | AGREES | |

**Verdict counts:** AGREES 100 · DIFFERS 8 · DEFINITION-DEPENDENT 3 · NOT RECOMPUTABLE 3 (114 rows).

## Findings

1. **Line 2375–2376 — the differently-named duration figures are wrong (MATERIAL).** The document says that for differently-named adjacent pairs the median crossing lasts 3 quarters, the 90th percentile is 12 quarters and 18.6% of episodes last longer than a breve. The analyzer's own episodes file and my re-derivation from notes.csv both give a median of 4 quarters, a 90th percentile of 9.5 quarters and 10.9% longer than a breve (1,283 of 11,807 episodes). A reader would think the unequal-pair tail is almost twice as heavy as it is; the correct figures actually strengthen the section's argument that differently-named crossings are short. No subset of the episodes file (by pair kind, pair class or equal-named flag) reproduces the printed trio, so the cause is not recoverable from the CSVs.

2. **Line 2374 — "5,669 episodes" longer than a breve should be 5,671.** Both the CSV and notes.csv hold 5,671 adjacent episodes longer than 1,536 ticks. The printed share 23.8% is unaffected. MINOR.

3. **Lines 2396–2398 — four entry/exit counts are off by one.** Re-entry is 8,325 (printed 8,326), upper-moves 4,232 (printed 4,231), rest exits 8,571 (printed 8,572), upper-yields 3,346 (printed 3,345). The CSV and my independent sweep agree with each other on all four. The totals (23,855) and every derived share are unaffected. MINOR.

4. **Lines 2396–2397 — the entry definition is not what the parenthesis says (DEFINITION-DEPENDENT).** The text defines re-entry as "the attacking voice began after a rest", which reads as a single attacker. In 6,356 of the 8,325 re-entry episodes both voices attack at the episode's first tick; the analyzer files such an episode under re-entry whenever either attacker comes from a rest, and only otherwise under both-move. Had both-attack been classified first, both-move would be 13,019 (54.6%) and re-entry 1,969 (8.3%). The section's conclusion — entries are mostly joint or new entries, so the mover should not be charged — holds under either reading, but the text should say which it uses.

5. **Lines 2409–2410 and the CSV's Station column — the headline shares reproduce, the per-episode labels do not (DEFINITION-DEPENDENT).** Taking the §13 spans (whose arrivals are exactly the non-evaded suspension cadences), weighting each instant of adjacent both-sounding time by its regime, and letting the opening span take precedence over cadence proximity, I get 12.7 / 13.7 / 12.7 / 13.1 / 12.8 / 13.4 — the document's six numbers. But the `Station` label stamped on each episode in crossing_episodes.csv matches no simple rule I tried: the best (episode midpoint, strict thresholds) agrees on 94.4% of episodes, the start-tick rule on 92.6%. The document does not say how an episode's station is assigned. The "flat" conclusion stands; the column is only approximately documented.

6. **Line 2359 — caption cross-reference.** The equal-named row is captioned "§8.1's relationship" and prints 44.4%, where §8.1 prints 36.0% for the same relationship. The difference is the frame (written order here, mean-pitch rank there) and the subset (score-adjacent pairs here, every equal-named pair there, 157 of which are non-adjacent and share only 3.9 million ticks). Both numbers are right; the document does not explain the gap where the two meet. MINOR.

7. **Lines 881–887 — the phrase-position claims rest on an unstated definition (DEFINITION-DEPENDENT).** The document never says what "position in the phrase" is. The file's values are reproduced only by one definition: the episode's midpoint, measured against the phrase's span from its first note's onset to its last note's onset, capped at 1.0. Under it, 6,022 episodes (20.4% of all) sit at exactly 1.0 — their midpoint lies on or after the onset of the phrase's last note — and they are three quarters of the "final tenth"; without them the upper-voice deciles are flat (last decile 9.9%). The text's reading ("the descent into a cadence tone while the neighbour passes above") is consistent with this: the middle of the crossing falls during the upper voice's phrase-final note. But a reader imagining the crossing's START in the last tenth is misled, and the §10 constraint "place crossings at the upper voice's phrase-end" inherits the ambiguity. The definition should be stated.

8. **Lines 1112–1113 (§10 item 32) — "never" contradicts its own parenthesis.** §8.1 says the top voice "essentially never" goes below the bass; item 32 drops the qualifier and says "never goes below the bass (0.01%)". The data hold 4 such episodes in 58.4 million ticks of shared time. Wording defect, MINOR.

9. **Lines 2346–2348 — the 15-movement walker check is not reproducible** because the movements are not named (NOT RECOMPUTABLE). It is superseded: my sweep reproduces the analyzer's both-sounding, crossed and unison ticks exactly on every one of the 12,636 pairs in all 1,319 movements.

10. **Lines 867 and 870 — 11.9% and 34.8% are historical** (the superseded rank-pair classifier and the 37-movement corpus) and cannot be recomputed from today's CSVs (NOT RECOMPUTABLE).

## Notes in passing (not defects)

- Line 2337: "816 of 1,319" holds when the frame check asks whether the voices ordered by rank stand in written order. A literal test "Rank number equals ScoreIndex" gives 815, because the one MIDI motet (Sicut cervus) carries ranks 0, 2, 4, 6 from its channel scheme. The same motet is why rank adjacency must be read by order, not by a difference of one (row 78).
- The `Rank` column is the rank by count-weighted mean pitch (reproduced in 1,318 of 1,319 movements; the motet's ranks are not dense); time-weighted mean pitch would re-rank 132 movements.
- Eight episodes in two movements (Agnus_III_b, Benedictus_66_b) have triplet durations (DurQuarters 2.67, 6.67 ...); my sweep reproduces their tick lengths exactly.
- Row 22: the four duration buckets as printed sum to 100.1; the first bucket is 27.84%, which the document rounds up to 27.9.

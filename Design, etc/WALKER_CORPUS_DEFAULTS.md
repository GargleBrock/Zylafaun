# Walker corpus defaults — the D248/ISS-200 measurement report

Corpus entries: 2132; measured full melodies: 658 (ductus and sub-3-note entries excluded; mode-0 entries excluded).

Nothing in this report has changed a default. Review gates landing.
All degrees are relative to the final (0 = final). "Axis" is the
modal tenor for known-mode melodies. Phrase spans come from the D232
segmenter, whose [DESIGNER] choices (syllable unit, cadence cuts +
20-note ceiling) propagate into every per-span number here.

## Options ([DESIGNER] values of this pipeline)

- IncludeModeZeroInGlobal = False
- MinMelodiesPerMode = 30 (thinner modes marked FALLBACK-TO-GLOBAL)
- FigureLengths = 3, 4; MinFigureCount = 3; TopFiguresReported = 12
- StartWeightScaleMax = 8; StepWeightAnchor = 3
- RecoveryWindowIntervals = 3; ConjunctWindowMoves = 8
- RecitationSpanTenorShare = 0.5; RunMaxPercentile = 95
- Band percentiles = 10/90

## Hand values being compared against

- Interval weights: Step 3.0, Third 1.5, Fourth 0.30, Fifth 0.12
- Opening start weights: finalis 8, mediant 7, subfinal 5
- Leap debts: fourth 1, fifth 3; MaxLeap 4 (a fifth)
- Repercussion dial 0.65; conjunct dial 1.00
- Profile rows: Opening start 0/subfinal → target tenor, bias +0.6;
  Sustained tenor → tenor, 0; Body mediant → tenor, +0.1;
  Terminal mediant → 0, −0.5. (Inflection and Appendage: NO corpus
  observable under this segmentation — they stay hand values.)

The [HAND] constants stay per his 4b ruling: gravity slopes/floors,
register decay rates, recitation dial-to-weight numbers, LeapThreshold,
IntonationDischargeSoundings, MaxRetries, the note-count draw shape.

## global — 658 melodies

### Openings

| start degree | count | share |
|---:|---:|---:|
| 0 | 336 | 51.1 % |
| -1 | 96 | 14.6 % |
| 1 | 55 | 8.4 % |
| 4 | 48 | 7.3 % |
| 2 | 43 | 6.5 % |
| 3 | 24 | 3.6 % |
| -2 | 17 | 2.6 % |
| -3 | 17 | 2.6 % |

Proposed start weights (largest scaled to 8): finalis 8, mediant 4, subfinal 3 (hand: 8/7/5; "mediant" here = any above-final start).

Initium figures, first 3 notes (count ≥ 3; table covers 83.0 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,0,-1) | 41 | 6.2 % |
| (0,0,0) | 31 | 4.7 % |
| (0,-1,0) | 30 | 4.6 % |
| (0,1,2) | 29 | 4.4 % |
| (-1,0,0) | 27 | 4.1 % |
| (0,0,1) | 27 | 4.1 % |
| (0,1,0) | 26 | 4.0 % |
| (-1,0,1) | 24 | 3.6 % |
| (-1,0,2) | 20 | 3.0 % |
| (0,2,3) | 16 | 2.4 % |
| (0,0,3) | 15 | 2.3 % |
| (0,4,5) | 12 | 1.8 % |
| … 43 more in the full table … | | |

Initium figures, first 4 notes (count ≥ 3; table covers 62.9 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,0,-1,0) | 16 | 2.4 % |
| (0,-1,0,2) | 14 | 2.1 % |
| (0,0,0,-1) | 13 | 2.0 % |
| (-1,0,1,2) | 13 | 2.0 % |
| (0,0,1,2) | 13 | 2.0 % |
| (0,1,2,3) | 12 | 1.8 % |
| (0,0,3,1) | 12 | 1.8 % |
| (-1,0,0,1) | 12 | 1.8 % |
| (0,1,0,-1) | 12 | 1.8 % |
| (0,2,3,4) | 11 | 1.7 % |
| (-1,0,0,4) | 10 | 1.5 % |
| (-1,-1,0,0) | 10 | 1.5 % |
| … 57 more in the full table … | | |

### Motion

| move magnitude | count |
|---:|---:|
| 0 | 6689 |
| 1 | 21078 |
| 2 | 5024 |
| 3 | 961 |
| 4 | 422 |
| 5 | 8 |
| 6 | 2 |
| 7 | 3 |

Repeat share of all moves: 19.6 % (repeats are the repercussion machinery's territory, not an interval weight).
Proposed interval weights (Step anchored at 3): Step 3, Third 0.715, Fourth 0.137, Fifth 0.06  (hand: 3.0 / 1.5 / 0.30 / 0.12).
Largest move observed: 7 degrees; moves beyond a fifth: 13 (0.04 % of moves).

### Post-leap recovery (window = 3 intervals)

| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |
|---|---:|---:|---:|---:|---:|
| fourth | 961 | 50.9 % | 34.2 % | 24.8 % | 1.0 |
| fifth | 421 | 44.4 % | 28.0 % | 28.0 % | 1.0 |

(Hand debts: fourth owes 1 contrary step, fifth owes 3.)

### Conjunct evidence

Step share of non-repeat moves: 76.7 %. Non-step moves per 8-move window (P10/median/P90): 0/1/3.

### Recitation

Median axis share per melody: 12.9 %. Median axis share WITHIN recitation spans: 55.6 % (the repercussion-dial proposal; hand 0.65). At-axis run lengths: median 1, P95 = 3 (the RunMax proposal).

### Register

Ambitus band P10(lowest)/P90(highest): -3 to 7; absolute extremes -6 to 11.

### Phrase-span categories (the profile-row evidence)

| category | spans | notes P10/med/P90 | median start | median end | mean net | up−down share |
|---|---:|---|---:|---:|---:|---:|
| Opening | 635 | 6/9/19 | 0.0 | 0.0 | 1.21 | 0.04 |
| Sustained | 94 | 6/8/12 | 4.0 | 4.0 | 0.65 | 0.03 |
| Body | 1774 | 6/9/18 | 1.0 | 0.0 | -0.12 | -0.06 |
| Terminal | 635 | 5/11/20 | 1.0 | 0.0 | -1.19 | -0.12 |

## mode 1 — 223 melodies

### Openings

| start degree | count | share |
|---:|---:|---:|
| 0 | 103 | 46.2 % |
| -1 | 44 | 19.7 % |
| 4 | 31 | 13.9 % |
| 2 | 20 | 9.0 % |
| 3 | 11 | 4.9 % |
| -2 | 5 | 2.2 % |
| 1 | 5 | 2.2 % |
| 6 | 3 | 1.3 % |

Proposed start weights (largest scaled to 8): finalis 8, mediant 6, subfinal 4 (hand: 8/7/5; "mediant" here = any above-final start).

Initium figures, first 3 notes (count ≥ 3; table covers 82.5 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,-1,0) | 17 | 7.6 % |
| (0,0,-1) | 16 | 7.2 % |
| (-1,0,0) | 15 | 6.7 % |
| (-1,0,2) | 15 | 6.7 % |
| (-1,-1,0) | 9 | 4.0 % |
| (0,4,5) | 9 | 4.0 % |
| (0,0,0) | 9 | 4.0 % |
| (0,0,2) | 7 | 3.1 % |
| (0,2,0) | 7 | 3.1 % |
| (4,4,4) | 7 | 3.1 % |
| (0,4,4) | 7 | 3.1 % |
| (0,1,2) | 6 | 2.7 % |
| … 14 more in the full table … | | |

Initium figures, first 4 notes (count ≥ 3; table covers 58.3 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (-1,0,0,4) | 10 | 4.5 % |
| (0,0,-1,0) | 10 | 4.5 % |
| (-1,-1,0,0) | 9 | 4.0 % |
| (0,-1,0,0) | 8 | 3.6 % |
| (0,4,5,4) | 7 | 3.1 % |
| (-1,0,2,1) | 7 | 3.1 % |
| (0,0,0,-1) | 6 | 2.7 % |
| (0,0,2,0) | 5 | 2.2 % |
| (0,-1,0,2) | 5 | 2.2 % |
| (2,3,4,4) | 5 | 2.2 % |
| (-1,0,2,3) | 5 | 2.2 % |
| (0,1,2,3) | 4 | 1.8 % |
| … 15 more in the full table … | | |

### Motion

| move magnitude | count |
|---:|---:|
| 0 | 2406 |
| 1 | 7673 |
| 2 | 1896 |
| 3 | 349 |
| 4 | 202 |
| 5 | 4 |
| 6 | 1 |

Repeat share of all moves: 19.2 % (repeats are the repercussion machinery's territory, not an interval weight).
Proposed interval weights (Step anchored at 3): Step 3, Third 0.741, Fourth 0.136, Fifth 0.079  (hand: 3.0 / 1.5 / 0.30 / 0.12).
Largest move observed: 6 degrees; moves beyond a fifth: 5 (0.04 % of moves).

### Post-leap recovery (window = 3 intervals)

| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |
|---|---:|---:|---:|---:|---:|
| fourth | 349 | 50.4 % | 35.5 % | 29.8 % | 1.0 |
| fifth | 202 | 40.6 % | 26.7 % | 30.2 % | 1.0 |

(Hand debts: fourth owes 1 contrary step, fifth owes 3.)

### Conjunct evidence

Step share of non-repeat moves: 75.8 %. Non-step moves per 8-move window (P10/median/P90): 0/1/3.

### Recitation

Median axis share per melody: 14.6 %. Median axis share WITHIN recitation spans: 54.4 % (the repercussion-dial proposal; hand 0.65). At-axis run lengths: median 1, P95 = 3 (the RunMax proposal).

### Register

Ambitus band P10(lowest)/P90(highest): -1 to 7; absolute extremes -3 to 11.

### Phrase-span categories (the profile-row evidence)

| category | spans | notes P10/med/P90 | median start | median end | mean net | up−down share |
|---|---:|---|---:|---:|---:|---:|
| Opening | 219 | 7/10/19 | 0.0 | 4.0 | 1.57 | 0.04 |
| Sustained | 48 | 6/7/12 | 4.0 | 4.0 | 0.85 | 0.04 |
| Body | 675 | 6/9/18 | 2.0 | 0.0 | -0.27 | -0.07 |
| Terminal | 219 | 6/12/20 | 2.0 | 0.0 | -1.48 | -0.15 |

## mode 2 — 63 melodies

### Openings

| start degree | count | share |
|---:|---:|---:|
| 0 | 31 | 49.2 % |
| -1 | 11 | 17.5 % |
| 2 | 7 | 11.1 % |
| -3 | 4 | 6.3 % |
| 4 | 4 | 6.3 % |
| 1 | 4 | 6.3 % |
| 3 | 1 | 1.6 % |
| 6 | 1 | 1.6 % |

Proposed start weights (largest scaled to 8): finalis 8, mediant 4, subfinal 4 (hand: 8/7/5; "mediant" here = any above-final start).

Initium figures, first 3 notes (count ≥ 3; table covers 39.7 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,0,-1) | 7 | 11.1 % |
| (0,-1,0) | 6 | 9.5 % |
| (-1,0,0) | 5 | 7.9 % |
| (0,0,0) | 4 | 6.3 % |
| (0,1,2) | 3 | 4.8 % |

Initium figures, first 4 notes (count ≥ 3; table covers 23.8 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,-1,0,2) | 5 | 7.9 % |
| (0,0,-1,0) | 4 | 6.3 % |
| (-1,0,0,1) | 3 | 4.8 % |
| (0,1,2,3) | 3 | 4.8 % |

### Motion

| move magnitude | count |
|---:|---:|
| 0 | 482 |
| 1 | 1683 |
| 2 | 419 |
| 3 | 75 |
| 4 | 17 |

Repeat share of all moves: 18.0 % (repeats are the repercussion machinery's territory, not an interval weight).
Proposed interval weights (Step anchored at 3): Step 3, Third 0.747, Fourth 0.134, Fifth 0.03  (hand: 3.0 / 1.5 / 0.30 / 0.12).
Largest move observed: 4 degrees; moves beyond a fifth: 0 (0.00 % of moves).

### Post-leap recovery (window = 3 intervals)

| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |
|---|---:|---:|---:|---:|---:|
| fourth | 75 | 53.3 % | 34.7 % | 25.3 % | 1.0 |
| fifth | 17 | 52.9 % | 47.1 % | 0.0 % | 2.0 |

(Hand debts: fourth owes 1 contrary step, fifth owes 3.)

### Conjunct evidence

Step share of non-repeat moves: 76.7 %. Non-step moves per 8-move window (P10/median/P90): 0/2/3.

### Recitation

Median axis share per melody: 17.9 %. Median axis share WITHIN recitation spans: 50.0 % (the repercussion-dial proposal; hand 0.65). At-axis run lengths: median 1, P95 = 2 (the RunMax proposal).

### Register

Ambitus band P10(lowest)/P90(highest): -3 to 6; absolute extremes -4 to 9.

### Phrase-span categories (the profile-row evidence)

| category | spans | notes P10/med/P90 | median start | median end | mean net | up−down share |
|---|---:|---|---:|---:|---:|---:|
| Opening | 59 | 7/8/20 | 0.0 | 0.0 | 0.42 | 0.01 |
| Sustained | 8 | 6/7/12 | 2.0 | 2.0 | 0.88 | 0.09 |
| Body | 132 | 6/8/15 | 1.0 | 0.0 | -0.20 | -0.06 |
| Terminal | 59 | 5/10/22 | 1.0 | 0.0 | -0.88 | -0.10 |

## mode 3 — 75 melodies

### Openings

| start degree | count | share |
|---:|---:|---:|
| 0 | 31 | 41.3 % |
| 2 | 13 | 17.3 % |
| -1 | 13 | 17.3 % |
| 1 | 7 | 9.3 % |
| 4 | 4 | 5.3 % |
| 5 | 2 | 2.7 % |
| 3 | 2 | 2.7 % |
| -2 | 2 | 2.7 % |

Proposed start weights (largest scaled to 8): finalis 8, mediant 7, subfinal 4 (hand: 8/7/5; "mediant" here = any above-final start).

Initium figures, first 3 notes (count ≥ 3; table covers 57.3 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,-1,2) | 9 | 12.0 % |
| (-1,0,1) | 7 | 9.3 % |
| (0,0,-1) | 5 | 6.7 % |
| (-1,1,1) | 4 | 5.3 % |
| (2,3,5) | 3 | 4.0 % |
| (4,5,4) | 3 | 4.0 % |
| (0,2,3) | 3 | 4.0 % |
| (1,1,0) | 3 | 4.0 % |
| (0,1,2) | 3 | 4.0 % |
| (0,1,0) | 3 | 4.0 % |

Initium figures, first 4 notes (count ≥ 3; table covers 46.7 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,-1,2,3) | 8 | 10.7 % |
| (-1,0,1,2) | 6 | 8.0 % |
| (0,0,-1,2) | 5 | 6.7 % |
| (-1,1,1,2) | 4 | 5.3 % |
| (4,5,4,3) | 3 | 4.0 % |
| (1,1,0,-1) | 3 | 4.0 % |
| (0,1,2,1) | 3 | 4.0 % |
| (0,1,0,-1) | 3 | 4.0 % |

### Motion

| move magnitude | count |
|---:|---:|
| 0 | 734 |
| 1 | 2658 |
| 2 | 599 |
| 3 | 111 |
| 4 | 47 |
| 5 | 3 |

Repeat share of all moves: 17.7 % (repeats are the repercussion machinery's territory, not an interval weight).
Proposed interval weights (Step anchored at 3): Step 3, Third 0.676, Fourth 0.125, Fifth 0.053  (hand: 3.0 / 1.5 / 0.30 / 0.12).
Largest move observed: 5 degrees; moves beyond a fifth: 3 (0.07 % of moves).

### Post-leap recovery (window = 3 intervals)

| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |
|---|---:|---:|---:|---:|---:|
| fourth | 111 | 42.3 % | 29.7 % | 33.3 % | 1.0 |
| fifth | 47 | 55.3 % | 27.7 % | 23.4 % | 1.0 |

(Hand debts: fourth owes 1 contrary step, fifth owes 3.)

### Conjunct evidence

Step share of non-repeat moves: 77.8 %. Non-step moves per 8-move window (P10/median/P90): 0/1/3.

### Recitation

Median axis share per melody: 10.0 %. Median axis share WITHIN recitation spans: 51.9 % (the repercussion-dial proposal; hand 0.65). At-axis run lengths: median 1, P95 = 3 (the RunMax proposal).

### Register

Ambitus band P10(lowest)/P90(highest): -2 to 7; absolute extremes -4 to 9.

### Phrase-span categories (the profile-row evidence)

| category | spans | notes P10/med/P90 | median start | median end | mean net | up−down share |
|---|---:|---|---:|---:|---:|---:|
| Opening | 72 | 7/11/20 | 0.0 | 2.0 | 1.72 | 0.04 |
| Sustained | 2 | 13/13/20 | 4.5 | 5.0 | 0.50 | -0.06 |
| Body | 165 | 7/14/21 | 2.0 | 0.0 | -0.23 | -0.07 |
| Terminal | 72 | 5/12/21 | 1.0 | 0.0 | -1.31 | -0.11 |

## mode 4 — 56 melodies

### Openings

| start degree | count | share |
|---:|---:|---:|
| 1 | 16 | 28.6 % |
| 0 | 13 | 23.2 % |
| -1 | 11 | 19.6 % |
| -2 | 6 | 10.7 % |
| 3 | 4 | 7.1 % |
| 5 | 3 | 5.4 % |
| 2 | 3 | 5.4 % |

Proposed start weights (largest scaled to 8): finalis 4, mediant 8, subfinal 5 (hand: 8/7/5; "mediant" here = any above-final start).

Initium figures, first 3 notes (count ≥ 3; table covers 23.2 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (-1,0,1) | 4 | 7.1 % |
| (1,-1,0) | 3 | 5.4 % |
| (1,1,1) | 3 | 5.4 % |
| (-1,0,2) | 3 | 5.4 % |

Initium figures, first 4 notes (count ≥ 3; table covers 12.5 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (-1,0,1,2) | 4 | 7.1 % |
| (-1,0,2,2) | 3 | 5.4 % |

### Motion

| move magnitude | count |
|---:|---:|
| 0 | 646 |
| 1 | 1817 |
| 2 | 408 |
| 3 | 47 |
| 4 | 25 |
| 5 | 1 |

Repeat share of all moves: 21.9 % (repeats are the repercussion machinery's territory, not an interval weight).
Proposed interval weights (Step anchored at 3): Step 3, Third 0.674, Fourth 0.078, Fifth 0.041  (hand: 3.0 / 1.5 / 0.30 / 0.12).
Largest move observed: 5 degrees; moves beyond a fifth: 1 (0.03 % of moves).

### Post-leap recovery (window = 3 intervals)

| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |
|---|---:|---:|---:|---:|---:|
| fourth | 47 | 66.0 % | 44.7 % | 10.6 % | 1.0 |
| fifth | 25 | 32.0 % | 20.0 % | 56.0 % | 1.0 |

(Hand debts: fourth owes 1 contrary step, fifth owes 3.)

### Conjunct evidence

Step share of non-repeat moves: 79.1 %. Non-step moves per 8-move window (P10/median/P90): 0/1/3.

### Recitation

Median axis share per melody: 12.3 %. Median axis share WITHIN recitation spans: 50.0 % (the repercussion-dial proposal; hand 0.65). At-axis run lengths: median 1, P95 = 2 (the RunMax proposal).

### Register

Ambitus band P10(lowest)/P90(highest): -2 to 6; absolute extremes -4 to 9.

### Phrase-span categories (the profile-row evidence)

| category | spans | notes P10/med/P90 | median start | median end | mean net | up−down share |
|---|---:|---|---:|---:|---:|---:|
| Opening | 55 | 6/9/20 | 0.0 | 0.0 | 0.87 | 0.05 |
| Sustained | 11 | 6/7/8 | 3.0 | 3.0 | 0.82 | 0.03 |
| Body | 170 | 6/9/15 | 1.0 | 0.0 | 0.24 | -0.03 |
| Terminal | 55 | 5/11/18 | 1.0 | 0.0 | -0.80 | -0.09 |

## mode 5 — 36 melodies

### Openings

| start degree | count | share |
|---:|---:|---:|
| 0 | 22 | 61.1 % |
| 4 | 5 | 13.9 % |
| 1 | 5 | 13.9 % |
| -3 | 4 | 11.1 % |

Proposed start weights (largest scaled to 8): finalis 8, mediant 4, subfinal 1 (hand: 8/7/5; "mediant" here = any above-final start).

Initium figures, first 3 notes (count ≥ 3; table covers 27.8 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,0,1) | 5 | 13.9 % |
| (0,1,2) | 5 | 13.9 % |

Initium figures, first 4 notes (count ≥ 3; table covers 13.9 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,0,1,2) | 5 | 13.9 % |

### Motion

| move magnitude | count |
|---:|---:|
| 0 | 209 |
| 1 | 999 |
| 2 | 218 |
| 3 | 46 |
| 4 | 22 |
| 6 | 1 |
| 7 | 2 |

Repeat share of all moves: 14.0 % (repeats are the repercussion machinery's territory, not an interval weight).
Proposed interval weights (Step anchored at 3): Step 3, Third 0.655, Fourth 0.138, Fifth 0.066  (hand: 3.0 / 1.5 / 0.30 / 0.12).
Largest move observed: 7 degrees; moves beyond a fifth: 3 (0.20 % of moves).

### Post-leap recovery (window = 3 intervals)

| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |
|---|---:|---:|---:|---:|---:|
| fourth | 46 | 56.5 % | 41.3 % | 19.6 % | 1.0 |
| fifth | 21 | 71.4 % | 38.1 % | 14.3 % | 1.0 |

(Hand debts: fourth owes 1 contrary step, fifth owes 3.)

### Conjunct evidence

Step share of non-repeat moves: 77.6 %. Non-step moves per 8-move window (P10/median/P90): 0/1/3.

### Recitation

Median axis share per melody: 13.6 %. Median axis share WITHIN recitation spans: 50.0 % (the repercussion-dial proposal; hand 0.65). At-axis run lengths: median 1, P95 = 2 (the RunMax proposal).

### Register

Ambitus band P10(lowest)/P90(highest): -3 to 8; absolute extremes -4 to 8.

### Phrase-span categories (the profile-row evidence)

| category | spans | notes P10/med/P90 | median start | median end | mean net | up−down share |
|---|---:|---|---:|---:|---:|---:|
| Opening | 32 | 6/10/20 | 0.0 | 0.0 | 1.25 | 0.04 |
| Sustained | 2 | 8/8/8 | 3.5 | 4.0 | 0.50 | 0.14 |
| Body | 58 | 6/10/15 | 2.0 | 1.0 | 0.02 | -0.06 |
| Terminal | 32 | 6/13/22 | 1.0 | 0.0 | -1.44 | -0.12 |

## mode 6 — 15 melodies  **[FALLBACK-TO-GLOBAL: below the sample floor]**

### Openings

| start degree | count | share |
|---:|---:|---:|
| 0 | 9 | 60.0 % |
| -3 | 2 | 13.3 % |
| -1 | 1 | 6.7 % |
| 1 | 1 | 6.7 % |
| 4 | 1 | 6.7 % |
| -2 | 1 | 6.7 % |

Proposed start weights (largest scaled to 8): finalis 8, mediant 2, subfinal 4 (hand: 8/7/5; "mediant" here = any above-final start).

Initium figures, first 3 notes (count ≥ 3; table covers 0.0 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|

Initium figures, first 4 notes (count ≥ 3; table covers 0.0 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|

### Motion

| move magnitude | count |
|---:|---:|
| 0 | 143 |
| 1 | 328 |
| 2 | 98 |
| 3 | 23 |
| 4 | 3 |

Repeat share of all moves: 24.0 % (repeats are the repercussion machinery's territory, not an interval weight).
Proposed interval weights (Step anchored at 3): Step 3, Third 0.896, Fourth 0.21, Fifth 0.027  (hand: 3.0 / 1.5 / 0.30 / 0.12).
Largest move observed: 4 degrees; moves beyond a fifth: 0 (0.00 % of moves).

### Post-leap recovery (window = 3 intervals)

| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |
|---|---:|---:|---:|---:|---:|
| fourth | 23 | 43.5 % | 34.8 % | 30.4 % | 1.0 |
| fifth | 3 | 100.0 % | 33.3 % | 0.0 % | 0.0 |

(Hand debts: fourth owes 1 contrary step, fifth owes 3.)

### Conjunct evidence

Step share of non-repeat moves: 72.6 %. Non-step moves per 8-move window (P10/median/P90): 0/2/3.

### Recitation

Median axis share per melody: 12.5 %. Median axis share WITHIN recitation spans: 0.0 % (the repercussion-dial proposal; hand 0.65). At-axis run lengths: median 1, P95 = 2 (the RunMax proposal).

### Register

Ambitus band P10(lowest)/P90(highest): -3 to 5; absolute extremes -5 to 8.

### Phrase-span categories (the profile-row evidence)

| category | spans | notes P10/med/P90 | median start | median end | mean net | up−down share |
|---|---:|---|---:|---:|---:|---:|
| Opening | 14 | 7/10/17 | 0.0 | 0.0 | 0.64 | -0.06 |
| Body | 22 | 7/9/20 | 1.0 | 2.0 | 0.55 | 0.06 |
| Terminal | 14 | 7/9/17 | 0.0 | 0.0 | -0.64 | -0.07 |

## mode 7 — 84 melodies

### Openings

| start degree | count | share |
|---:|---:|---:|
| 0 | 59 | 70.2 % |
| -4 | 8 | 9.5 % |
| 1 | 7 | 8.3 % |
| 4 | 3 | 3.6 % |
| 3 | 2 | 2.4 % |
| -1 | 2 | 2.4 % |
| -3 | 2 | 2.4 % |
| -2 | 1 | 1.2 % |

Proposed start weights (largest scaled to 8): finalis 8, mediant 2, subfinal 2 (hand: 8/7/5; "mediant" here = any above-final start).

Initium figures, first 3 notes (count ≥ 3; table covers 56.0 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,1,0) | 10 | 11.9 % |
| (0,2,3) | 7 | 8.3 % |
| (0,1,2) | 7 | 8.3 % |
| (0,0,0) | 6 | 7.1 % |
| (0,1,3) | 4 | 4.8 % |
| (0,0,1) | 4 | 4.8 % |
| (0,0,3) | 3 | 3.6 % |
| (0,0,2) | 3 | 3.6 % |
| (0,0,-1) | 3 | 3.6 % |

Initium figures, first 4 notes (count ≥ 3; table covers 25.0 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,2,3,4) | 6 | 7.1 % |
| (0,1,0,-1) | 6 | 7.1 % |
| (0,0,2,3) | 3 | 3.6 % |
| (0,1,0,0) | 3 | 3.6 % |
| (0,0,0,1) | 3 | 3.6 % |

### Motion

| move magnitude | count |
|---:|---:|
| 0 | 798 |
| 1 | 2670 |
| 2 | 573 |
| 3 | 137 |
| 4 | 66 |

Repeat share of all moves: 18.8 % (repeats are the repercussion machinery's territory, not an interval weight).
Proposed interval weights (Step anchored at 3): Step 3, Third 0.644, Fourth 0.154, Fifth 0.074  (hand: 3.0 / 1.5 / 0.30 / 0.12).
Largest move observed: 4 degrees; moves beyond a fifth: 0 (0.00 % of moves).

### Post-leap recovery (window = 3 intervals)

| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |
|---|---:|---:|---:|---:|---:|
| fourth | 137 | 55.5 % | 37.2 % | 19.7 % | 1.0 |
| fifth | 66 | 42.4 % | 27.3 % | 27.3 % | 1.0 |

(Hand debts: fourth owes 1 contrary step, fifth owes 3.)

### Conjunct evidence

Step share of non-repeat moves: 77.5 %. Non-step moves per 8-move window (P10/median/P90): 0/1/3.

### Recitation

Median axis share per melody: 10.0 %. Median axis share WITHIN recitation spans: 62.5 % (the repercussion-dial proposal; hand 0.65). At-axis run lengths: median 1, P95 = 3 (the RunMax proposal).

### Register

Ambitus band P10(lowest)/P90(highest): -4 to 7; absolute extremes -6 to 8.

### Phrase-span categories (the profile-row evidence)

| category | spans | notes P10/med/P90 | median start | median end | mean net | up−down share |
|---|---:|---|---:|---:|---:|---:|
| Opening | 83 | 6/8/15 | 0.0 | 0.0 | 1.41 | 0.08 |
| Sustained | 15 | 6/8/11 | 4.0 | 4.0 | -0.33 | -0.03 |
| Body | 239 | 6/9/17 | 1.0 | 0.0 | -0.03 | -0.06 |
| Terminal | 83 | 6/11/18 | 1.0 | 0.0 | -1.66 | -0.15 |

## mode 8 — 106 melodies

### Openings

| start degree | count | share |
|---:|---:|---:|
| 0 | 68 | 64.2 % |
| -1 | 14 | 13.2 % |
| 1 | 10 | 9.4 % |
| -3 | 5 | 4.7 % |
| 3 | 4 | 3.8 % |
| -4 | 3 | 2.8 % |
| -2 | 2 | 1.9 % |

Proposed start weights (largest scaled to 8): finalis 8, mediant 2, subfinal 3 (hand: 8/7/5; "mediant" here = any above-final start).

Initium figures, first 3 notes (count ≥ 3; table covers 67.0 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,0,3) | 12 | 11.3 % |
| (0,0,1) | 12 | 11.3 % |
| (0,0,0) | 8 | 7.5 % |
| (0,1,0) | 7 | 6.6 % |
| (-1,0,0) | 6 | 5.7 % |
| (-1,0,1) | 6 | 5.7 % |
| (0,0,-1) | 6 | 5.7 % |
| (1,-1,0) | 5 | 4.7 % |
| (0,1,3) | 3 | 2.8 % |
| (3,3,3) | 3 | 2.8 % |
| (0,4,5) | 3 | 2.8 % |

Initium figures, first 4 notes (count ≥ 3; table covers 46.2 % of the scope — the rest walker-fallback):

| figure | count | share |
|---|---:|---:|
| (0,0,3,1) | 12 | 11.3 % |
| (0,0,1,2) | 7 | 6.6 % |
| (-1,0,0,1) | 5 | 4.7 % |
| (-1,0,1,0) | 5 | 4.7 % |
| (1,-1,0,0) | 5 | 4.7 % |
| (0,0,-1,-2) | 5 | 4.7 % |
| (0,0,0,3) | 4 | 3.8 % |
| (0,0,1,3) | 3 | 2.8 % |
| (0,4,5,3) | 3 | 2.8 % |

### Motion

| move magnitude | count |
|---:|---:|
| 0 | 1271 |
| 1 | 3250 |
| 2 | 813 |
| 3 | 173 |
| 4 | 40 |
| 7 | 1 |

Repeat share of all moves: 22.9 % (repeats are the repercussion machinery's territory, not an interval weight).
Proposed interval weights (Step anchored at 3): Step 3, Third 0.75, Fourth 0.16, Fifth 0.037  (hand: 3.0 / 1.5 / 0.30 / 0.12).
Largest move observed: 7 degrees; moves beyond a fifth: 1 (0.02 % of moves).

### Post-leap recovery (window = 3 intervals)

| leap | n | contrary next | contrary step next | same direction | median contrary-step extent |
|---|---:|---:|---:|---:|---:|
| fourth | 173 | 48.0 % | 27.2 % | 17.3 % | 1.0 |
| fifth | 40 | 40.0 % | 27.5 % | 27.5 % | 1.0 |

(Hand debts: fourth owes 1 contrary step, fifth owes 3.)

### Conjunct evidence

Step share of non-repeat moves: 76.0 %. Non-step moves per 8-move window (P10/median/P90): 0/1/3.

### Recitation

Median axis share per melody: 11.8 %. Median axis share WITHIN recitation spans: 56.7 % (the repercussion-dial proposal; hand 0.65). At-axis run lengths: median 1, P95 = 3 (the RunMax proposal).

### Register

Ambitus band P10(lowest)/P90(highest): -4 to 5; absolute extremes -5 to 7.

### Phrase-span categories (the profile-row evidence)

| category | spans | notes P10/med/P90 | median start | median end | mean net | up−down share |
|---|---:|---|---:|---:|---:|---:|
| Opening | 101 | 6/9/16 | 0.0 | 0.0 | 0.63 | 0.02 |
| Sustained | 8 | 7/9/16 | 2.0 | 3.0 | 0.88 | 0.03 |
| Body | 313 | 6/9/17 | 0.0 | 0.0 | -0.05 | -0.05 |
| Terminal | 101 | 6/9/17 | 0.0 | 0.0 | -0.46 | -0.05 |

## Stated limits

1. The known-mode sample is unevenly spread; scopes below the floor are
   marked FALLBACK-TO-GLOBAL and land nothing of their own.
2. Span categories map position to the profile table's categories
   ([DESIGNER]): first span = Opening, last = Terminal, interior by axis
   share. Inflection and Appendage are unmeasurable here and stay hand.
3. The corpus has no rhythm; nothing here shapes durations.
4. Landing any proposal changes every seed's output and re-captures the
   walker golden vectors.

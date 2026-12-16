# Phrase trajectory — what the practice does that a point-filter cannot see

Phase 0 of the line/closure work. Anchors: 9,806 completed suspension
cadences (57 full stops). Cells: 254,333 quarter-note cells over the
last 32 quarters into each arrival, truncated at the previous anchor.
Phrases: 42,115 rest-delimited voice phrases of 6+ notes (gap >= one semiminim,
the corpus analyzer's own threshold). Units: 192 ticks per transcription quarter.

## T1. The approach to the close: texture by distance to the arrival

Distance d covers the quarter beginning d quarters before the arrival. Alignment =
attacks per distinct onset tick (1.0 = every voice moves alone; the voice count is
the ceiling). Dissonant share uses the engine's interval-class predicate (C75), not
tension. The BASELINE row is the whole corpus, every sounding quarter.

dist | cells  | tension p50 | p90  | pooled | attacks/q | alignment | diss share
-----|--------|-------------|------|--------|-----------|-----------|-----------
BASE |    all |           — |    — |   10.0 |      1.40 |      2.26 |    21.9 %
   0 |   9804 |         8.2 | 15.0 |   11.3 |      0.19 |      1.03 |    10.8 %
   1 |   9804 |         8.2 | 14.8 |   10.5 |      1.66 |      1.73 |     6.5 %
   2 |   9792 |        12.9 | 21.4 |   14.4 |      0.25 |      1.09 |    88.1 %
   3 |   9792 |        12.9 | 21.4 |   14.1 |      2.50 |      2.50 |    91.3 %
   4 |   9448 |        10.2 | 20.7 |   10.6 |      0.45 |      1.11 |    30.0 %
   5 |   9448 |         8.6 | 11.5 |    8.8 |      2.65 |      2.65 |    12.4 %
   6 |   9438 |        10.6 | 28.1 |   13.0 |      0.70 |      1.27 |    40.9 %
   7 |   9438 |         8.6 | 24.8 |   11.5 |      2.81 |      2.85 |    33.2 %
   8 |   9087 |        10.6 | 29.2 |   14.3 |      0.70 |      1.37 |    40.3 %
   9 |   9087 |         8.2 | 11.1 |    8.3 |      2.57 |      2.64 |     3.5 %
  10 |   9075 |        10.2 | 28.8 |   13.3 |      0.55 |      1.27 |    40.2 %
  11 |   9075 |         8.6 | 11.5 |    8.7 |      2.99 |      3.01 |    12.3 %
  12 |   8557 |        11.1 | 29.3 |   14.6 |      0.77 |      1.41 |    42.9 %
  13 |   8557 |         8.2 | 11.1 |    8.0 |      2.28 |      2.40 |     2.7 %
  14 |   8545 |         8.6 | 27.8 |   12.4 |      0.44 |      1.28 |    37.2 %
  15 |   8545 |         8.2 | 11.1 |    8.4 |      3.04 |      3.08 |    13.4 %
  16 |   7784 |         8.6 | 27.7 |   12.6 |      0.54 |      1.31 |    31.6 %
  17 |   7783 |         8.2 | 11.1 |    7.9 |      2.26 |      2.42 |     2.7 %
  18 |   7749 |         8.6 | 22.3 |   11.1 |      0.32 |      1.23 |    30.9 %
  19 |   7749 |         8.2 | 11.5 |    8.3 |      2.93 |      2.98 |    13.5 %
  20 |   7153 |         8.6 | 27.3 |   12.1 |      0.51 |      1.30 |    29.8 %
  21 |   7153 |         8.2 | 11.1 |    7.9 |      2.07 |      2.28 |     3.1 %
  22 |   7138 |         8.6 | 19.9 |   10.5 |      0.28 |      1.19 |    28.5 %
  23 |   7138 |         8.2 | 11.5 |    8.1 |      2.93 |      2.99 |    13.8 %
  24 |   6276 |         8.6 | 24.7 |   11.2 |      0.44 |      1.27 |    26.1 %
  25 |   6276 |         8.2 | 11.1 |    7.7 |      2.01 |      2.27 |     2.8 %
  26 |   6264 |         8.6 | 18.4 |   10.1 |      0.28 |      1.23 |    28.6 %
  27 |   6264 |         8.2 | 12.1 |    8.0 |      2.73 |      2.84 |    15.1 %
  28 |   5555 |         8.6 | 25.2 |   11.2 |      0.46 |      1.27 |    27.2 %
  29 |   5555 |         8.2 | 11.1 |    7.7 |      1.97 |      2.26 |     3.3 %
  30 |   5502 |         8.6 | 17.7 |   10.0 |      0.27 |      1.20 |    27.7 %
  31 |   5502 |         8.2 | 12.7 |    8.1 |      2.82 |      2.91 |    15.3 %

## T3. The arrival itself

- Arrivals sampled: 9,806; mean voices per movement at the arrival 4.84.
- Of the voice-slots at an arrival: 77.4 % sound and ATTACK at the arrival tick, 7.2 % sound but are held from before, 15.5 % rest through it.
- Arrival-tone duration (tones attacked at the arrival), quarters: p50 4.00, p90 8.00, share >= a semibreve 64.1 %.
- Full stops (all voices rest within a breve after the arrival): 57 of 9,806 — the close normally elides onward (C72's finding from the other side).

Arrival sonority (the cadence detector's own label):

- with-3rd-and-5th: 4,021 (41.0%)
- other: 3,067 (31.3%)
- with-3rd: 1,524 (15.5%)
- with-5th: 685 (7.0%)
- unison-8ve-only: 509 (5.2%)

## T2. Line: per-voice phrase statistics

CAD = the phrase ends at a completed suspension cadence arrival; free = it does not.
Contour thirds are mean signed semitones per melodic move in the first, middle and
last third of the phrase's moves (positive = rising).

group                |      n | apex pos p50 | 1-touch | range p50 | step  | step L3 | desc L3 | finaldur p50 | thirds A/B/C
---------------------|--------|--------------|---------|-----------|-------|---------|---------|--------------|-------------
all                  |  42115 |         0.29 |    54 % |         9 |  66 % |    70 % |    51 % |         2.00 | +0.07/-0.12/-0.33
cadence-final        |  15823 |         0.27 |    54 % |         9 |  68 % |    73 % |    54 % |         2.00 | +0.07/-0.11/-0.39
free                 |  26292 |         0.29 |    53 % |         9 |  65 % |    68 % |    50 % |         2.00 | +0.07/-0.12/-0.30
outer-top CAD        |   3504 |         0.27 |    58 % |         8 |  73 % |    80 % |    50 % |         2.00 | +0.07/-0.11/-0.24
internal CAD         |   8929 |         0.27 |    53 % |         8 |  69 % |    75 % |    53 % |         2.00 | +0.06/-0.08/-0.33
outer-bottom CAD     |   3390 |         0.25 |    53 % |        10 |  61 % |    59 % |    60 % |         2.00 | +0.10/-0.19/-0.68
outer-top free       |   5166 |         0.29 |    56 % |         8 |  71 % |    77 % |    49 % |         2.00 | +0.08/-0.12/-0.19
internal free        |  15918 |         0.29 |    53 % |         9 |  66 % |    69 % |    49 % |         2.00 | +0.05/-0.11/-0.26
outer-bottom free    |   5208 |         0.29 |    51 % |         9 |  58 % |    56 % |    53 % |         2.00 | +0.10/-0.15/-0.52

Apex position histogram (share of phrases whose apex first sounds in each fifth of
the phrase), cadence-final vs free:

group         | 0-0.2 | 0.2-0.4 | 0.4-0.6 | 0.6-0.8 | 0.8-1.0
--------------|-------|---------|---------|---------|--------
cadence-final |  40 % |    23 % |    19 % |    13 % |     5 %
free          |  39 % |    22 % |    17 % |    13 % |     9 %

The final approach (the last melodic move of the phrase):

group             | step-above | step-below | leap-above | leap-below | repeat
------------------|------------|------------|------------|------------|-------
cadence-final     |     33.2 % |     38.2 % |     15.3 % |      6.2 % | 7.0 %
free              |     35.7 % |     27.7 % |     19.4 % |      7.5 % | 9.6 %
outer-bottom CAD  |     37.7 % |      7.1 % |     34.5 % |     20.4 % | 0.3 %

## Limitations
- Anchors are the DETECTED completed suspension cadences; misses and false detections
  flow into every profile. Evaded cadences and cadences without suspensions are not
  anchors, so "free" phrases include phrases ending at weaker real closes.
- A voice phrase is rest-delimited; where a voice sings through a texture cadence
  without a rest, its line at that close lives inside a longer phrase row.
- Tension is the shipped analyzer's pair-sum (ISS-126): it grows with voice count,
  and the voice count itself thins near some closes — read the tension columns
  beside the alignment column, not alone.
- Contour thirds divide MOVES, not time; melismatic runs weight their third heavier.
- Corpus side only; the engine's own trajectories are the other half (unmeasured).

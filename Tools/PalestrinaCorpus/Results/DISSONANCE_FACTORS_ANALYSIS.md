# Dissonance factors — the four-factor question measured

Per dissonant tone event (the §4 grammar's classification): duration of the tone's
dissonant stretch, metric class at the clash tick, aggregate tension (shipped analyzer,
C-major substrate), and the aggregate's Hindemith root basis. 223,184 events.
Units: 192 ticks per transcription quarter; the corpus minim (the tactus) is 2 quarters.

## 1. By contrapuntal kind (the trunk): duration and tension per figure

kind                 |      n | share  | durQ p50 | p90 | p99 |  max | <=1q  | <=2q  | ten p50 |  p90 |  p99 |   max
---------------------|--------|--------|----------|-----|-----|------|-------|-------|---------|------|------|------
passive-hold         |  56995 | 25.5 % |     1.00 | 1.00 | 2.00 |  9.0 |  98 % | 100 % |    26.8 | 36.8 | 56.9 |  81.8
agent-of-suspension  |  53243 | 23.9 % |     1.00 | 2.00 | 2.00 |  6.0 |  71 % | 100 % |    20.7 | 33.6 | 54.9 |  81.8
irregular-hold       |  36191 | 16.2 % |     1.00 | 1.00 | 2.00 |  5.0 |  98 % | 100 % |    24.7 | 34.9 | 55.8 |  81.8
passing              |  32023 | 14.3 % |     1.00 | 2.00 | 4.00 |  8.0 |  89 % |  99 % |    20.7 | 34.6 | 55.0 |  79.7
suspension           |  30023 | 13.5 % |     2.00 | 2.00 | 3.00 |  6.0 |  35 % |  98 % |    13.6 | 29.8 | 51.0 |  81.8
neighbor             |   7944 | 3.6 % |     1.00 | 2.00 | 4.00 |  6.0 |  73 % |  94 % |    13.6 | 29.2 | 52.1 |  79.7
appoggiatura         |   2279 | 1.0 % |     2.00 | 2.00 | 4.00 |  8.0 |  39 % |  98 % |    13.6 | 27.7 | 33.0 |  55.4
other-struck         |   1542 | 0.7 % |     2.00 | 2.00 | 4.00 |  8.0 |  22 % |  97 % |    13.6 | 27.9 | 34.6 |  58.6
escape               |   1502 | 0.7 % |     2.00 | 2.00 | 4.00 |  8.0 |  14 % |  99 % |    13.6 | 23.2 | 32.6 |  44.2
cambiata             |    659 | 0.3 % |     1.00 | 1.00 | 2.00 |  4.0 |  98 % | 100 % |    27.0 | 34.4 | 54.6 |  59.9
anticipation         |    460 | 0.2 % |     2.00 | 2.00 | 2.00 |  8.0 |  29 % |  99 % |    13.6 | 26.3 | 32.1 |  52.6
entered-from-rest    |    323 | 0.1 % |     2.00 | 2.00 | 4.00 |  8.0 |  49 % |  96 % |    17.8 | 30.2 | 33.1 |  47.4

## 2. Kind × metric position (the licence table): event counts

kind                 | strong | weak   | off    
---------------------|--------|--------|--------
passive-hold         |     49 |   2636 |  54310
agent-of-suspension  |  19384 |   2207 |  31652
irregular-hold       |    148 |    880 |  35163
passing              |   2444 |   3159 |  26420
suspension           |  22689 |    701 |   6633
neighbor             |   1652 |    796 |   5496
appoggiatura         |   1364 |    783 |    132
other-struck         |   1227 |    139 |    176
escape               |   1381 |     61 |     60
cambiata             |     16 |      3 |    640
anticipation         |    335 |      7 |    118
entered-from-rest    |    160 |    163 |      0

## 3. Root strength: tension by root basis, whole population then within-kind

root basis            |      n | ten p50 |  p90 |  p99 | durQ p50 | p90
----------------------|--------|---------|------|------|----------|-----
triad-or-larger       | 210952 |    22.0 | 34.2 | 55.6 |     1.00 | 2.00
second-or-seventh-dyad|   8317 |    18.4 | 18.4 | 20.4 |     1.00 | 2.00
fourth-dyad           |   1832 |     2.5 |  2.5 |  2.5 |     1.00 | 2.00
fifth-dyad            |   1556 |     2.5 |  2.5 |  2.5 |     1.00 | 2.00
tritone-dyad          |    527 |    15.6 | 15.6 | 15.6 |     1.00 | 1.00

Within-kind split (does root clarity carry weight the figure does not already fix?):

kind                 | strong-root n | ten p50/p90   | weak-root n | ten p50/p90   | durQ p90 strong/weak
---------------------|---------------|---------------|-------------|---------------|---------------------
passive-hold         |         54701 |   27.2/36.9  |        2294 |   18.4/19.3  |      1.00/1.00     
agent-of-suspension  |         50734 |   21.4/34.1  |        2509 |   18.4/18.4  |      2.00/2.00     
irregular-hold       |         34892 |   25.2/35.3  |        1299 |   18.4/19.3  |      1.00/1.00     
passing              |         30654 |   21.4/35.2  |        1369 |   18.4/19.3  |      2.00/1.00     
suspension           |         29001 |   13.6/29.9  |        1022 |   18.4/18.4  |      2.00/2.00     
neighbor             |          7718 |   13.5/29.4  |         226 |   18.4/18.4  |      2.00/1.00     
appoggiatura         |          2214 |   13.6/27.7  |          65 |   18.4/18.4  |      2.00/2.00     
other-struck         |          1522 |   13.6/28.0  |          20 |   18.4/18.4  |      2.00/2.00     

### 3c. Root strength conditioned on voice count (the confound controlled)

voices | root   |      n | ten p50 |  p90 |  p99 | durQ p50 | p90  | share >23
-------|--------|--------|---------|------|------|----------|------|----------
2      | strong |    907 |     2.5 |  2.5 |  2.5 |     1.00 | 2.00 |    0.0 %
2      | weak   |   4444 |    17.4 | 19.3 | 20.4 |     1.00 | 2.00 |    0.0 %
3      | strong |  41192 |    13.6 | 21.2 | 25.2 |     1.00 | 2.00 |    3.7 %
3      | weak   |   3240 |    18.4 | 18.4 | 20.4 |     1.00 | 2.00 |    0.0 %
4      | strong |  93102 |    21.4 | 31.8 | 39.4 |     1.00 | 2.00 |   45.4 %
4      | weak   |   1033 |    18.4 | 18.4 | 20.4 |     1.00 | 1.00 |    0.0 %
5+     | strong |  79139 |    28.2 | 49.4 | 57.8 |     1.00 | 2.00 |   71.8 %
5+     | weak   |    127 |    18.4 | 18.4 | 18.4 |     1.00 | 1.00 |    0.0 %

Same cut by root BASIS at four sounding voices (the texture the agent writes):

root basis (4 voices) |      n | ten p50 |  p90 |  p99 | share >23
----------------------|--------|---------|------|------|----------
triad-or-larger       |  92316 |    21.4 | 31.8 | 39.4 |   45.7 %
second-or-seventh-dyad|   1001 |    18.4 | 18.4 | 20.4 |    0.0 %
fourth-dyad           |    427 |     2.5 |  2.5 |  2.5 |    0.0 %
fifth-dyad            |    359 |     2.5 |  2.5 |  2.5 |    0.0 %
tritone-dyad          |     32 |    15.6 | 15.6 | 15.6 |    0.0 %

## 4. The time-harshness trade: tension distribution by duration bin

duration bin | n      | ten p50 | p90  | p99  | share of all events
-------------|--------|---------|------|------|--------------------
<=1q         | 176659 |    24.8 | 35.7 | 56.5 | 79.2 %
1-2q         |  44584 |    13.6 | 26.2 | 43.4 | 20.0 %
>2q          |   1941 |    13.5 | 29.8 | 37.3 | 0.9 %

## 5. Joint occupancy: duration × tension × metric class × root strength

Every combination, with its event count and share. Empty and near-empty cells at the
harsh/long/strong end are the corpus's own statement of what Palestrina does not write.

dur   | tension | metric | root   |      n | share
------|---------|--------|--------|--------|-------
<=1q  | <=11.5  | strong | strong |   1086 | 0.49 %
<=1q  | <=11.5  | strong | weak   |      0 | 0.00 %
<=1q  | <=11.5  | weak   | strong |    285 | 0.13 %
<=1q  | <=11.5  | weak   | weak   |      0 | 0.00 %
<=1q  | <=11.5  | off    | strong |   6215 | 2.78 %
<=1q  | <=11.5  | off    | weak   |      0 | 0.00 %
<=1q  | 11.5-23 | strong | strong |   5009 | 2.24 %
<=1q  | 11.5-23 | strong | weak   |    416 | 0.19 %
<=1q  | 11.5-23 | weak   | strong |   2355 | 1.06 %
<=1q  | 11.5-23 | weak   | weak   |    251 | 0.11 %
<=1q  | 11.5-23 | off    | strong |  60326 | 27.03 %
<=1q  | 11.5-23 | off    | weak   |   6600 | 2.96 %
<=1q  | >23     | strong | strong |   4224 | 1.89 %
<=1q  | >23     | strong | weak   |      0 | 0.00 %
<=1q  | >23     | weak   | strong |   3229 | 1.45 %
<=1q  | >23     | weak   | weak   |      0 | 0.00 %
<=1q  | >23     | off    | strong |  86663 | 38.83 %
<=1q  | >23     | off    | weak   |      0 | 0.00 %
1-2q  | <=11.5  | strong | strong |  10782 | 4.83 %
1-2q  | <=11.5  | strong | weak   |      0 | 0.00 %
1-2q  | <=11.5  | weak   | strong |    695 | 0.31 %
1-2q  | <=11.5  | weak   | weak   |      0 | 0.00 %
1-2q  | <=11.5  | off    | strong |     36 | 0.02 %
1-2q  | <=11.5  | off    | weak   |      0 | 0.00 %
1-2q  | 11.5-23 | strong | strong |  23595 | 10.57 %
1-2q  | 11.5-23 | strong | weak   |   1457 | 0.65 %
1-2q  | 11.5-23 | weak   | strong |   1939 | 0.87 %
1-2q  | 11.5-23 | weak   | weak   |    109 | 0.05 %
1-2q  | 11.5-23 | off    | strong |    125 | 0.06 %
1-2q  | 11.5-23 | off    | weak   |      1 | 0.00 %
1-2q  | >23     | strong | strong |   3983 | 1.78 %
1-2q  | >23     | strong | weak   |      0 | 0.00 %
1-2q  | >23     | weak   | strong |   1741 | 0.78 %
1-2q  | >23     | weak   | weak   |      0 | 0.00 %
1-2q  | >23     | off    | strong |    121 | 0.05 %
1-2q  | >23     | off    | weak   |      0 | 0.00 %
>2q   | <=11.5  | strong | strong |     51 | 0.02 %
>2q   | <=11.5  | strong | weak   |      0 | 0.00 %
>2q   | <=11.5  | weak   | strong |    796 | 0.36 %
>2q   | <=11.5  | weak   | weak   |      0 | 0.00 %
>2q   | <=11.5  | off    | strong |     62 | 0.03 %
>2q   | <=11.5  | off    | weak   |      0 | 0.00 %
>2q   | 11.5-23 | strong | strong |    170 | 0.08 %
>2q   | 11.5-23 | strong | weak   |      4 | 0.00 %
>2q   | 11.5-23 | weak   | strong |     96 | 0.04 %
>2q   | 11.5-23 | weak   | weak   |      2 | 0.00 %
>2q   | 11.5-23 | off    | strong |    165 | 0.07 %
>2q   | 11.5-23 | off    | weak   |      4 | 0.00 %
>2q   | >23     | strong | strong |     72 | 0.03 %
>2q   | >23     | strong | weak   |      0 | 0.00 %
>2q   | >23     | weak   | strong |     37 | 0.02 %
>2q   | >23     | weak   | weak   |      0 | 0.00 %
>2q   | >23     | off    | strong |    482 | 0.22 %
>2q   | >23     | off    | weak   |      0 | 0.00 %

## 6. Is the dissonant tone the root? (share per kind)

kind                 |      n | diss tone IS analyzer root
---------------------|--------|---------------------------
passive-hold         |  56995 | 30.3 %
agent-of-suspension  |  53243 | 24.7 %
irregular-hold       |  36191 | 37.6 %
passing              |  32023 | 25.0 %
suspension           |  30023 | 32.3 %
neighbor             |   7944 | 26.2 %
appoggiatura         |   2279 | 28.0 %
other-struck         |   1542 | 11.6 %

## Limitations
- Duration here is the TONE's dissonant stretch, not the aggregate's whole dissonant
  span across voices; the practice's own rule is stated per tone value, so this is the
  matching quantity, but aggregate-span maxima are a separate (unmeasured) statistic.
- Tension is the shipped analyzer's pair-sum (ISS-126): it grows with voice count.
  Condition on the Voices column before comparing across textures.
- The root basis is computed on the pitch-class set with doubling erased; doubling-
  weighted root strength is not measured.
- Corpus side only: the separating power against engine-refused configurations needs
  the generated-side extract (Phase B, unbuilt).

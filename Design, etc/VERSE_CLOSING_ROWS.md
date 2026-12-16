# Verse closing rows — SoftDescentClosure and FinalisLandingClosure

Rendered 2026-10-28 over Cantus Database (https://cantusdatabase.org) (74301 records, the corpus folder). D294 sixtieth to sixty-sixth amendments: the unit is the verse's LAST WORD whole (read by the parser's word walk); entry from the word's own landing, the landing (exit) from the final. SoftDescentClosure = the gradual verses, off-final endings kept, a transposed verse in the shape rows only (its exit not counted); closing figure three notes. FinalisLandingClosure = every tract record (Tc, TcV), the off-final exclusion applied; closing figure five notes; the global row pools modes 2 and 8 and serves a tract in any other mode. 20+ notes, a mode digit, no missing-music marker. Closing figures: the verse's last notes from the landing, those in 3+ verses listed. Aggregate statistics only (D288).

## Population

- Candidates (records with a melody): GrV 160, TcV 110, Tc 37.
- Excluded, missing-music marker inside: GrV 7.
- Excluded, fewer than 20 notes: GrV 10, Tc 8, TcV 2.
- Excluded, no mode digit (or the melody string unreadable): GrV 7.
- Excluded, off the final (FinalisLandingClosure only): TcV 3, Tc 1.
- UNITS: GrV 136, TcV 105, Tc 28.
- SoftDescentClosure: 136 units, transposed 35, off the final 31; 4 manuscripts, the most: CH-P 18 116, FIN-Hy F.m.I.26 12, US-Cai 1911.142b 6.
- FinalisLandingClosure: 133 units, transposed 0, off the final 0; 3 manuscripts, the most: CH-P 18 125, CDN-Mrb MS Medieval 0073 6, FIN-Hy F.m.I.26 2.

## SoftDescentClosure

The gradual verse's last word. Scopes: global, modes 1–8 (a transposed verse counted under its digit), transposed alone.

Entry anchor: own landing; exit anchor: final.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 136 | 136 | 10/21/33 | 2.0 | 0.0 | 4/5/6 |
| mode 1 ⌄ | 19 | 19 | 11/19/34 | 4.0 | 0.0 | 4/5/7 |
| mode 2 | 32 | 32 | 8/21/24 | 2.0 | 0.0 | 4/5/5 |
| mode 3 ⌄ | 11 | 11 | 12/22/35 | 3.0 | 0.0 | 5/5/6 |
| mode 4 ⌄ | 3 | 3 | 12/13/27 | 1.0 | 0.0 | 4/5/6 |
| mode 5 | 52 | 52 | 10/20/32 | 2.0 | 0.0 | 4/5/6 |
| mode 6 ⌄ | 1 | 1 | 9/9/9 | 4.0 | 0.0 | 4/4/4 |
| mode 7 ⌄ | 14 | 14 | 14/23/42 | 2.0 | 0.0 | 3/6/7 |
| mode 8 ⌄ | 4 | 4 | 17/21/27 | 1.5 | 0.0 | 5/5/6 |
| transposed | 35 | 35 | 8/21/24 | 2.0 | 0.0 | 4/5/6 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 0.0 % | 5.1 % | 29.4 % | 58.1 % | 7.4 % | 0.0 % | 94/35/7 |
| mode 1 | 0.0 % | 0.0 % | 57.9 % | 36.8 % | 5.3 % | 0.0 % | 16/3/0 |
| mode 2 | 0.0 % | 3.1 % | 15.6 % | 68.8 % | 12.5 % | 0.0 % | 23/7/2 |
| mode 3 | 0.0 % | 0.0 % | 54.5 % | 45.5 % | 0.0 % | 0.0 % | 10/1/0 |
| mode 4 | 0.0 % | 33.3 % | 33.3 % | 33.3 % | 0.0 % | 0.0 % | 1/2/0 |
| mode 5 | 0.0 % | 7.7 % | 26.9 % | 55.8 % | 9.6 % | 0.0 % | 35/13/4 |
| mode 6 | 0.0 % | 0.0 % | 100.0 % | 0.0 % | 0.0 % | 0.0 % | 1/0/0 |
| mode 7 | 0.0 % | 7.1 % | 14.3 % | 78.6 % | 0.0 % | 0.0 % | 6/7/1 |
| mode 8 | 0.0 % | 0.0 % | 0.0 % | 100.0 % | 0.0 % | 0.0 % | 2/2/0 |
| transposed | 0.0 % | 2.9 % | 14.3 % | 68.6 % | 14.3 % | 0.0 % | 24/9/2 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 14.9 % | 51.6 % | 29.5 % | 2.5 % | 1.5 % | 47 % | 11/101/24 |
| mode 1 | 10.3 % | 55.8 % | 30.3 % | 1.8 % | 1.8 % | 46 % | 0/15/4 |
| mode 2 | 10.7 % | 53.5 % | 31.2 % | 0.4 % | 4.3 % | 53 % | 9/23/0 |
| mode 3 | 18.1 % | 51.4 % | 26.5 % | 4.0 % | 0.0 % | 42 % | 0/7/4 |
| mode 4 | 14.3 % | 49.0 % | 32.7 % | 4.1 % | 0.0 % | 50 % | 0/3/0 |
| mode 5 | 18.5 % | 46.4 % | 32.1 % | 2.5 % | 0.4 % | 45 % | 2/40/10 |
| mode 6 | 25.0 % | 50.0 % | 25.0 % | 0.0 % | 0.0 % | 33 % | 0/1/0 |
| mode 7 | 14.2 % | 58.4 % | 20.2 % | 5.2 % | 2.0 % | 46 % | 0/8/6 |
| mode 8 | 14.5 % | 56.6 % | 26.5 % | 2.4 % | 0.0 % | 45 % | 0/4/0 |
| transposed | 10.9 % | 53.7 % | 30.5 % | 1.0 % | 4.0 % | 53 % | 9/26/0 |

The last syllable (a Cauda unit at 6+ notes, thirty-third amendment) and the closing figure against the last word:

| scope | units | last syllable notes, median | last syllable of 6+ notes | last word shorter than the 3-note figure |
|---|---:|---:|---:|---:|
| global | 136 | 16 | 93.4 % | 0 |
| mode 1 | 19 | 12 | 94.7 % | 0 |
| mode 2 | 32 | 17 | 93.8 % | 0 |
| mode 3 | 11 | 12 | 81.8 % | 0 |
| mode 4 | 3 | 7 | 66.7 % | 0 |
| mode 5 | 52 | 15 | 94.2 % | 0 |
| mode 6 | 1 | 7 | 100.0 % | 0 |
| mode 7 | 14 | 20 | 100.0 % | 0 |
| mode 8 | 4 | 21 | 100.0 % | 0 |
| transposed | 35 | 17 | 94.3 % | 0 |

Entry/exit histograms (entry from the own landing, exit from the final; degree:count):

- global entry: -4:4, -3:1, -2:6, -1:8, 0:20, 1:7, 2:33, 3:18, 4:27, 5:7, 6:4, 7:1
  global exit: -1:4, 0:70, 1:4, 2:13, 3:4, 4:6
- mode 2 entry: -4:1, -3:1, -2:3, -1:6, 0:4, 2:12, 3:3, 4:1, 6:1
  mode 2 exit: 0:1
- mode 5 entry: -4:1, -2:2, -1:1, 0:8, 1:3, 2:18, 3:2, 4:14, 5:3
  mode 5 exit: 0:36, 1:2, 2:8, 3:1, 4:4
- transposed entry: -4:1, -3:1, -2:3, -1:6, 0:4, 1:1, 2:12, 3:4, 4:2, 6:1
  transposed exit: —

### Closing figures (3 notes from the landing, in 3+ verses)

- global: 10 figures cover 126 of 136 verses: [1,1,0] 31 (2 ms.), [1,2,0] 19 (1 ms.), [2,2,0] 18 (2 ms.), [2,1,0] 13 (2 ms.), [3,1,0] 13 (2 ms.), [3,2,0] 13 (2 ms.), [-2,-1,0] 8 (2 ms.), [0,1,0] 5 (2 ms.), [-2,-3,0] 3 (1 ms.), [-3,-2,0] 3 (1 ms.).
- mode 1: 2 figures cover 10 of 19 verses: [1,2,0] 7 (1 ms.), [1,1,0] 3 (2 ms.).
- mode 2: 4 figures cover 29 of 32 verses: [2,2,0] 12 (2 ms.), [1,2,0] 10 (1 ms.), [-2,-1,0] 4 (2 ms.), [-3,-2,0] 3 (1 ms.).
- mode 3: 2 figures cover 9 of 11 verses: [2,1,0] 6 (2 ms.), [1,1,0] 3 (1 ms.).
- mode 4: 0 figures cover 0 of 3 verses.
- mode 5: 6 figures cover 44 of 52 verses: [1,1,0] 16 (1 ms.), [3,2,0] 10 (1 ms.), [3,1,0] 9 (2 ms.), [-2,-1,0] 3 (2 ms.), [-2,-3,0] 3 (1 ms.), [2,2,0] 3 (1 ms.).
- mode 6: 0 figures cover 0 of 1 verses.
- mode 7: 1 figures cover 8 of 14 verses: [1,1,0] 8 (2 ms.).
- mode 8: 0 figures cover 0 of 4 verses.
- transposed: 4 figures cover 31 of 35 verses: [2,2,0] 12 (2 ms.), [1,2,0] 11 (1 ms.), [-2,-1,0] 5 (2 ms.), [-3,-2,0] 3 (1 ms.).

## FinalisLandingClosure

The tract verse's last word. Scopes: global (modes 2 and 8 pooled: the row for a tract in any other mode), modes 2 and 8.

Entry anchor: own landing; exit anchor: final.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 133 | 133 | 5/16/33 | 2.0 | 0.0 | 2/4/5 |
| mode 2 | 77 | 77 | 5/14/33 | 2.0 | 0.0 | 1/4/5 |
| mode 8 | 56 | 56 | 7/21/33 | 3.0 | 0.0 | 3/4/5 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 9.8 % | 0.8 % | 43.6 % | 31.6 % | 9.8 % | 4.5 % | 93/25/2 |
| mode 2 | 13.0 % | 0.0 % | 33.8 % | 28.6 % | 16.9 % | 7.8 % | 53/13/1 |
| mode 8 | 5.4 % | 1.8 % | 57.1 % | 35.7 % | 0.0 % | 0.0 % | 40/12/1 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 18.2 % | 60.9 % | 17.1 % | 3.7 % | 0.1 % | 44 % | 54/79/0 |
| mode 2 | 16.5 % | 67.6 % | 12.0 % | 3.9 % | 0.0 % | 44 % | 44/33/0 |
| mode 8 | 19.8 % | 54.1 % | 22.4 % | 3.5 % | 0.2 % | 45 % | 10/46/0 |

The last syllable (a Cauda unit at 6+ notes, thirty-third amendment) and the closing figure against the last word:

| scope | units | last syllable notes, median | last syllable of 6+ notes | last word shorter than the 5-note figure |
|---|---:|---:|---:|---:|
| global | 133 | 10 | 53.4 % | 11 |
| mode 2 | 77 | 4 | 48.1 % | 7 |
| mode 8 | 56 | 10 | 60.7 % | 4 |

Entry/exit histograms (entry from the own landing, exit from the final; degree:count):

- global entry: -3:1, -1:10, 0:35, 1:16, 2:29, 3:42
  global exit: 0:133
- mode 2 entry: -1:4, 0:23, 1:10, 2:29, 3:11
  mode 2 exit: 0:77
- mode 8 entry: -3:1, -1:6, 0:12, 1:6, 3:31
  mode 8 exit: 0:56

### Closing figures (5 notes from the landing, in 3+ verses)

- global: 11 figures cover 122 of 133 verses: [-1,0,1,1,0] 36 (1 ms.), [0,0,1,1,0] 30 (1 ms.), [2,1,0,1,0] 14 (2 ms.), [1,0,1,1,0] 13 (1 ms.), [1,2,1,1,0] 6 (1 ms.), [2,0,1,1,0] 5 (1 ms.), [2,3,1,1,0] 5 (1 ms.), [1,0,1,2,0] 4 (1 ms.), [-1,0,0,1,0] 3 (1 ms.), [0,1,2,0,0] 3 (2 ms.), [1,0,0,-1,0] 3 (1 ms.).
- mode 2: 5 figures cover 73 of 77 verses: [-1,0,1,1,0] 36 (1 ms.), [0,0,1,1,0] 19 (1 ms.), [1,0,1,1,0] 11 (1 ms.), [1,0,1,2,0] 4 (1 ms.), [2,1,0,1,0] 3 (1 ms.).
- mode 8: 7 figures cover 44 of 56 verses: [0,0,1,1,0] 11 (1 ms.), [2,1,0,1,0] 11 (2 ms.), [1,2,1,1,0] 6 (1 ms.), [2,0,1,1,0] 5 (1 ms.), [2,3,1,1,0] 5 (1 ms.), [-1,0,0,1,0] 3 (1 ms.), [1,0,0,-1,0] 3 (1 ms.).


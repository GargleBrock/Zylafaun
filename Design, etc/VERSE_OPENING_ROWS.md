# Verse opening rows — HighOpening

Rendered 2026-10-28 over Cantus Database (https://cantusdatabase.org) (74301 records, the corpus folder). D294 fifty-seventh to fifty-ninth amendments: entry and exit from the FINAL; the unit is the Initium rule applied to the verse — its leading words through the word holding the first note on the recitation axis (the mode's tenor), stopping before the first Tenor unit; a verse that never touches the axis before its last word keeps its first word alone. Gradual verses, the Alleluia's verse after its first section bar, the separate Alleluia-verse records; 20+ notes, a mode digit, no missing-music marker, transposed out. Seed figures: the verse's first 3 notes from the final, those in 3+ verses; a mode with 30+ verses draws on its own table, the others on the all-modes table. Aggregate statistics only (D288).

Convention, his to overturn: the Initium rule's stop before the first Mediatio is not applied — the cadence detection runs on the morpheme tokenizer, which misreads these records (ISS-249); words are read by the parser's word walk.

## Population

- Candidates (records with a melody): Al verse 184, GrV 160, AlV 13.
- Excluded, missing-music marker inside: GrV 7, Al verse 6.
- Alleluia records without a section bar (respond alone, no verse): 60.
- Excluded, fewer than 20 notes in the verse: GrV 10, AlV 1.
- Excluded, no mode digit (or the melody string unreadable): GrV 7, Al verse 2, AlV 2.
- Excluded, transposed: GrV 35, Al verse 8, AlV 2.
- UNITS: Al verse 108, GrV 101, AlV 8.
- 4 manuscripts, the most: CH-P 18 199, FIN-Hy F.m.I.26 10, US-Cai 1911.142b 6.

## HighOpening

Entry anchor: final; exit anchor: final. Scopes: global, modes 1–8, and each genre.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 217 | 217 | 3/12/33 | 0.0 | 3.0 | 2/5/7 |
| mode 1 | 43 | 43 | 3/10/32 | 0.0 | 3.0 | 4/5/6 |
| mode 2 ⌄ | 19 | 19 | 5/14/19 | 0.0 | 0.0 | 3/4/6 |
| mode 3 ⌄ | 22 | 22 | 5/15/34 | 0.0 | 3.5 | 3/6/7 |
| mode 4 ⌄ | 18 | 18 | 1/10/35 | 3.0 | 1.5 | 0/4/6 |
| mode 5 | 55 | 55 | 4/12/37 | 0.0 | 4.0 | 2/5/6 |
| mode 6 ⌄ | 4 | 4 | 7/19/61 | 0.0 | 1.0 | 3/3/7 |
| mode 7 | 32 | 32 | 2/12/36 | 0.5 | 4.0 | 3/5/6 |
| mode 8 ⌄ | 24 | 24 | 4/7/27 | 0.0 | 1.5 | 2/3/7 |
| GrV | 101 | 101 | 3/10/37 | 0.0 | 4.0 | 2/5/7 |
| Al verse | 108 | 108 | 4/13/30 | 0.0 | 1.0 | 2/5/7 |
| AlV ⌄ | 8 | 8 | 1/6/27 | 0.5 | 3.5 | 0/4/7 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 6.9 % | 33.2 % | 7.4 % | 46.5 % | 2.8 % | 3.2 % | 47/68/82 |
| mode 1 | 4.7 % | 41.9 % | 18.6 % | 34.9 % | 0.0 % | 0.0 % | 14/15/9 |
| mode 2 | 5.3 % | 21.1 % | 0.0 % | 73.7 % | 0.0 % | 0.0 % | 4/10/4 |
| mode 3 | 4.5 % | 45.5 % | 0.0 % | 45.5 % | 4.5 % | 0.0 % | 1/10/10 |
| mode 4 | 22.2 % | 16.7 % | 16.7 % | 33.3 % | 11.1 % | 0.0 % | 2/6/6 |
| mode 5 | 7.3 % | 36.4 % | 5.5 % | 49.1 % | 1.8 % | 0.0 % | 10/9/32 |
| mode 6 | 0.0 % | 25.0 % | 0.0 % | 75.0 % | 0.0 % | 0.0 % | 2/1/1 |
| mode 7 | 6.2 % | 40.6 % | 6.2 % | 40.6 % | 6.2 % | 0.0 % | 10/2/16 |
| mode 8 | 4.2 % | 12.5 % | 0.0 % | 54.2 % | 0.0 % | 29.2 % | 4/15/4 |
| GrV | 6.9 % | 42.6 % | 5.0 % | 41.6 % | 4.0 % | 0.0 % | 20/27/43 |
| Al verse | 6.5 % | 23.1 % | 10.2 % | 51.9 % | 1.9 % | 6.5 % | 26/41/33 |
| AlV | 12.5 % | 50.0 % | 0.0 % | 37.5 % | 0.0 % | 0.0 % | 1/0/6 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 19.2 % | 50.6 % | 24.5 % | 4.3 % | 1.3 % | 53 % | 30/132/55 |
| mode 1 | 19.7 % | 51.1 % | 22.7 % | 1.4 % | 5.1 % | 48 % | 3/35/5 |
| mode 2 | 18.1 % | 63.4 % | 16.8 % | 1.7 % | 0.0 % | 55 % | 7/12/0 |
| mode 3 | 19.8 % | 49.6 % | 23.0 % | 6.5 % | 1.1 % | 56 % | 2/12/8 |
| mode 4 | 14.8 % | 56.3 % | 26.4 % | 2.5 % | 0.0 % | 50 % | 6/10/2 |
| mode 5 | 19.9 % | 43.3 % | 31.9 % | 4.6 % | 0.2 % | 55 % | 4/27/24 |
| mode 6 | 16.5 % | 44.7 % | 31.1 % | 7.8 % | 0.0 % | 50 % | 0/3/1 |
| mode 7 | 17.4 % | 53.4 % | 20.5 % | 7.0 % | 1.6 % | 52 % | 0/18/14 |
| mode 8 | 25.0 % | 55.0 % | 15.4 % | 4.2 % | 0.4 % | 50 % | 8/15/1 |
| GrV | 19.7 % | 44.9 % | 28.7 % | 5.4 % | 1.3 % | 55 % | 7/55/39 |
| Al verse | 18.7 % | 56.2 % | 20.4 % | 3.3 % | 1.4 % | 50 % | 22/72/14 |
| AlV | 19.5 % | 54.0 % | 23.0 % | 3.4 % | 0.0 % | 57 % | 1/5/2 |

Where the opening ends, and its first note:

| scope | units | words, median | at the axis contact | before the first Tenor unit | first word, no axis before the last word | first note on the final |
|---|---:|---:|---:|---:|---:|---:|
| global | 217 | 1 | 210 | 6 | 1 | 55.3 % |
| mode 1 | 43 | 1 | 43 | 0 | 0 | 58.1 % |
| mode 2 | 19 | 1 | 19 | 0 | 0 | 57.9 % |
| mode 3 | 22 | 2 | 21 | 1 | 0 | 50.0 % |
| mode 4 | 18 | 1 | 17 | 0 | 1 | 0.0 % |
| mode 5 | 55 | 2 | 51 | 4 | 0 | 78.2 % |
| mode 6 | 4 | 1 | 4 | 0 | 0 | 75.0 % |
| mode 7 | 32 | 1 | 32 | 0 | 0 | 50.0 % |
| mode 8 | 24 | 1 | 23 | 1 | 0 | 45.8 % |
| GrV | 101 | 1 | 95 | 6 | 0 | 69.3 % |
| Al verse | 108 | 1 | 107 | 0 | 1 | 43.5 % |
| AlV | 8 | 1 | 8 | 0 | 0 | 37.5 % |

Entry/exit histograms (from the final; degree:count):

- global entry: -4:2, -3:3, -2:6, -1:14, 0:120, 1:11, 2:10, 3:22, 4:29
  global exit: -2:3, -1:9, 0:50, 1:11, 2:18, 3:32, 4:73, 5:18, 6:1, 7:2
- mode 1 entry: -1:6, 0:25, 2:1, 3:1, 4:10
  mode 1 exit: -1:5, 0:13, 1:2, 2:1, 3:3, 4:17, 5:2
- mode 5 entry: 0:43, 2:1, 4:11
  mode 5 exit: 0:5, 1:5, 2:7, 4:34, 5:4
- mode 7 entry: 0:16, 1:6, 3:3, 4:7
  mode 7 exit: 0:2, 1:2, 2:2, 3:4, 4:19, 5:1, 6:1, 7:1
- GrV entry: -1:3, 0:70, 1:2, 2:5, 3:4, 4:17
  GrV exit: 0:9, 1:7, 2:11, 3:10, 4:50, 5:12, 6:1, 7:1
- Al verse entry: -4:1, -3:3, -2:6, -1:11, 0:47, 1:7, 2:5, 3:17, 4:11
  Al verse exit: -2:3, -1:9, 0:40, 1:4, 2:7, 3:19, 4:19, 5:6, 7:1

### Seed figures (the verse's first 3 notes from the final, in 3+ verses)

- global: 29 figures cover 180 of 217 verses: [0,0,0] 16 (2 ms.), [0,0,2] 16 (2 ms.), [0,4,4] 16 (4 ms.), [0,-1,0] 11 (2 ms.), [0,2,2] 10 (2 ms.), [3,2,4] 8 (2 ms.), [3,3,2] 8 (1 ms.), [-1,0,0] 7 (1 ms.), [0,2,4] 7 (1 ms.), [0,1,3] 6 (1 ms.), [4,4,4] 6 (1 ms.), [4,5,4] 6 (2 ms.), [0,1,-1] 5 (1 ms.), [0,3,3] 5 (2 ms.), [0,0,1] 4 (1 ms.), [0,1,0] 4 (1 ms.), [0,2,1] 4 (2 ms.), [1,0,1] 4 (1 ms.), [1,3,3] 4 (1 ms.), [2,2,2] 4 (1 ms.), [4,4,3] 4 (1 ms.), [4,4,5] 4 (2 ms.), [-2,-1,1] 3 (1 ms.), [0,-1,2] 3 (2 ms.), [0,2,0] 3 (2 ms.), [0,3,4] 3 (1 ms.), [2,2,3] 3 (1 ms.), [3,5,3] 3 (1 ms.), [4,3,3] 3 (2 ms.).
- mode 1 — its own table: 5 figures cover 27 of 43 verses: [0,4,4] 14 (4 ms.), [-1,0,0] 4 (1 ms.), [0,-1,0] 3 (2 ms.), [0,2,0] 3 (2 ms.), [4,4,3] 3 (1 ms.).
- mode 2 — draws on the all-modes table: 1 figures cover 6 of 19 verses: [0,-1,0] 6 (1 ms.).
- mode 3 — draws on the all-modes table: 3 figures cover 11 of 22 verses: [0,1,-1] 5 (1 ms.), [0,-1,2] 3 (2 ms.), [2,2,3] 3 (1 ms.).
- mode 4 — draws on the all-modes table: 3 figures cover 14 of 18 verses: [3,3,2] 7 (1 ms.), [1,0,1] 4 (1 ms.), [3,5,3] 3 (1 ms.).
- mode 5 — its own table: 8 figures cover 53 of 55 verses: [0,0,2] 15 (2 ms.), [0,0,0] 8 (2 ms.), [0,2,2] 8 (2 ms.), [0,2,4] 7 (1 ms.), [0,2,1] 4 (2 ms.), [4,4,4] 4 (1 ms.), [4,5,4] 4 (1 ms.), [4,4,5] 3 (1 ms.).
- mode 6 — draws on the all-modes table: 0 figures cover 0 of 4 verses.
- mode 7 — its own table: 3 figures cover 10 of 32 verses: [1,3,3] 4 (1 ms.), [0,1,0] 3 (1 ms.), [0,3,3] 3 (1 ms.).
- mode 8 — draws on the all-modes table: 3 figures cover 12 of 24 verses: [3,2,4] 6 (2 ms.), [0,0,0] 3 (1 ms.), [0,1,3] 3 (1 ms.).
- GrV: 12 figures cover 78 of 101 verses: [0,0,2] 15 (2 ms.), [0,0,0] 11 (2 ms.), [0,4,4] 11 (3 ms.), [0,2,2] 8 (2 ms.), [4,5,4] 6 (2 ms.), [0,1,-1] 4 (1 ms.), [0,2,1] 4 (2 ms.), [0,2,4] 4 (1 ms.), [0,3,3] 4 (2 ms.), [4,4,4] 4 (1 ms.), [4,4,5] 4 (2 ms.), [0,-1,2] 3 (2 ms.).
- Al verse: 14 figures cover 67 of 108 verses: [0,-1,0] 10 (2 ms.), [3,2,4] 8 (2 ms.), [3,3,2] 7 (1 ms.), [-1,0,0] 5 (1 ms.), [0,4,4] 5 (2 ms.), [0,0,0] 4 (1 ms.), [0,1,0] 4 (1 ms.), [0,1,3] 4 (1 ms.), [1,0,1] 4 (1 ms.), [4,4,3] 4 (1 ms.), [-2,-1,1] 3 (1 ms.), [0,0,1] 3 (1 ms.), [0,2,4] 3 (1 ms.), [1,3,3] 3 (1 ms.).
- AlV: 0 figures cover 0 of 8 verses.


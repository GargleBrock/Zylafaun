# Walker validation — output statistics vs the corpus (D248)

Sampled with the landed defaults: 200 seeds per (mode, kind) for the
Opening, Tenor, and Termination kinds, 8-note words, ambient dials at
their defaults. Corpus columns are the global scope of
WALKER_CORPUS_DEFAULTS.md. Regenerate: run this test with env
ZYLAFAUN_WALKER_VALIDATION_REPORT=<path>.

| mode | walker step share | corpus | walker third share | corpus | opening-figure share | corpus coverage | tenor-word axis share | dial |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 78.4 % | 75.8 % | 17.8 % | 18.7 % | 89.5 % | 82.5 % | 54.4 % | 0.56 |
| 2 | 80.0 % | 76.7 % | 17.7 % | 19.1 % | 49.5 % | 39.7 % | 56.9 % | 0.56 |
| 3 | 79.6 % | 77.8 % | 17.7 % | 17.5 % | 71.5 % | 57.3 % | 56.0 % | 0.56 |
| 4 | 81.6 % | 79.1 % | 16.1 % | 17.8 % | 25.0 % | 23.2 % | 55.1 % | 0.56 |
| 5 | 79.0 % | 77.6 % | 17.4 % | 16.9 % | 50.0 % | 27.8 % | 55.6 % | 0.56 |
| 6 | 79.1 % | 72.6 % | 18.0 % | 21.7 % | 96.0 % | 0.0 % | 57.2 % | 0.56 |
| 7 | 78.7 % | 77.5 % | 18.0 % | 16.6 % | 63.5 % | 56.0 % | 56.9 % | 0.56 |
| 8 | 81.1 % | 76.0 % | 15.8 % | 19.0 % | 70.0 % | 67.0 % | 56.3 % | 0.56 |

Reading notes: the walker's Tenor-word axis share sits above the dial
because the profile also starts and targets the tenor; the corpus
recitation-span share (0.556) is the dial's source, not a per-word cap.
The opening-figure share sits below the corpus coverage by the tritone
fallback and pool clamping — except where a thin mode (mode 6) uses the
GLOBAL figure table while its corpus-coverage column shows its own thin
table's near-zero coverage. Judging the fit is his.

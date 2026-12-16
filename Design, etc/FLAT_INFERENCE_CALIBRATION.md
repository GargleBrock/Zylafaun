# Flat-inference calibration (ISS-189)

The rules run over the corpus entries that MARK flats, with the marks
hidden, and are scored against the transcriber's marks. Stated limit: an
unmarked B inside a marked entry counts as a negative — only probably right.
NOTHING consumes any class until he rules which classes count.

Ground truth: 159 marked entries; 564 B notes, of which
340 are marked flat (base rate 60.3%).

## Per rule (each alone)

| Rule | Fired on | Precision | Recall |
|---|---|---|---|
| Tritone leap | 20 | 55% | 3.2% |
| Outlined tritone | 279 | 68.1% | 55.9% |
| Upper neighbor above la | 167 | 77.2% | 37.9% |
| Soft-hexachord context | 205 | 64.4% | 38.8% |
| Mode prior alone | 263 | 57.8% | 44.7% |

## Per class threshold (what a consumer would take)

| Threshold | Flagged | Precision | Recall |
|---|---|---|---|
| Strong and above (D233: counts as inferred flat) | 355 | 68.2% | 71.2% |
| Contextual and above (reported, never consumed) | 447 | 61.3% | 80.6% |

## Corpus-wide coverage (all full melodies, marked or not)

B notes in the whole corpus: 3984. Class assignment:
- Strong: 1566 (39.3%)
- Contextual: 321 (8.1%)
- Undecidable: 2097 (52.6%)

## Knobs used

WindowNotes 4; weights: leap 3, outline 1.5, neighbor 2, hexachord 0.75; mode priors 1–8: 0.3 / 0.3 / -0.2 / -0.2 / 0.6 / 0.6 / -0.5 / -0.5.

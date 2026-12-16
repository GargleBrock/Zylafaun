# Independent audit, round 1 — auditor `sonority-vocabulary` (2026-10-24)

## Scope

`Design, etc/PALESTRINA_CORPUS_HEURISTICS.md` §15, lines 1736–2035: the census (§15.1), by bass degree
(§15.2), by formal station (§15.3), entry and duration of the non-triadic figures (§15.4), sevenths (§15.5),
the transition table and its root-motion and by-mode cuts (§15.6), the bound (§15.7) and the limitations
(§15.8). Definitions were taken from §1, §3.0, §4.0.1, §6.1, §6.2, §6.5, §13.1, §14 and the commissioning spec
`Design, etc/PALESTRINA_SONORITY_MEASUREMENT_SPEC.md`. §10 (lines 1015–1150) was searched for quotations of
§15: there are none (items 21–25 quote §6), so no §10 cross-check applies.

## Files used (all under `Tools/PalestrinaCorpus/Results/`)

`slices.csv` (297,556 rows), `notes.csv` (670,523), `cadences.csv` (71,251), `dissonance_events.csv`
(223,184), `skeleton_entries.csv` (for the mode of each movement only), and the five pre-aggregated files
the section rests on: `sonority_census.csv`, `sonority_census_by_bass_degree.csv`,
`sonority_census_by_station.csv`, `sonority_transitions.csv`, `seventh_onsets.csv`. Nothing under the
analyzer folders, no `.cs`/`.ps1`/`.pl`, no `.md`/`.pdf` in Results was opened.

## Scripts (all in `Tools/PalestrinaCorpus/IndependentAudit/round1/sonority-vocabulary/`)

| script | what it does | output kept |
|---|---|---|
| `explore.pl` | vocabularies: pitch names, rest slices, cadence flags, beat classes, dissonance kinds, modes | (stdout) |
| `census.pl` | §15.1–15.4 from `slices.csv` + `cadences.csv`; compares with the three census CSVs | `census_out.txt`, `my_census.csv`, `my_bass_degree.csv`, `my_station.csv` |
| `sevenths.pl` | §15.5 from `slices.csv` + `notes.csv` + `cadences.csv`; compares with `seventh_onsets.csv` row by row | `sevenths_out.txt` |
| `transitions.pl` | §15.6–15.7 from `notes.csv` + `dissonance_events.csv` (+ modes, finals); rebuilds the canonical and raw timelines, compares with `sonority_transitions.csv` cell by cell | `transitions_out.txt` |
| `works_probe.pl` | tests whether the kern file-name number can stand for a Mass (it cannot) | (stdout) |
| `report_rows.pl` | holds every checked number with my value, applies the brief's tolerance rules, prints the table below and the tally | `rows.md` |

## Definitions chosen where the document leaves a choice (each is marked in the table)

- **Figure**: the distinct nonzero values of (pitch − lowest sounding pitch) mod 12 in a slice, sorted; the
  lowest pitch is found from the `Pitches` column, never from a rank. Weight = `DurTicks`; sounding time =
  92,209,728 ticks (there are no rest slices).
- **Struck / one voice / held**: `Attacks` ≥ 2 / = 1 / = 0. The analyzer's shares turn out to be
  **time-weighted** (share of the figure's ticks); I also computed the share of slices. Both are reported.
- **Final**: from `cadences.csv`, (Pc − DegreeRelFinal) mod 12, consistent within every movement; the three
  movements without cadence rows take the lowest pitch of their last slice.
- **Arrival**: a `cadences.csv` row with `Susp ≠ None` and `Evaded = False` (§13.1's boundary ruling) —
  9,806 rows, 9,804 distinct ticks in 1,276 movements. **Stations**: before the first arrival = opening; at or
  after the last = after-last-arrival (the 43 movements with no arrival fall here too); otherwise by distance
  d to the next arrival: d < 2 quarters arrival, 2–4 suspension, 4–8 approach, 8+ body. Each slice is split at
  the boundaries it crosses (overlap weighting); a start-tick binning was computed beside it.
- **Removal**: a note is deleted when `dissonance_events.csv` has a row for it (`File`, `Rank`, `Tick` =
  onset, `Pitch`) with `Kind` ∈ {passing, neighbor, cambiata, escape, anticipation}. Matching by `Rank` is
  exact (42,590 keys, 42,590 notes, one to one); matching by `Voice` is not, because voice names repeat
  within a movement.
- **Runs**: a sweep over the remaining notes; maximal spans of one pitch-class set (inversions, re-voicings
  and doublings equal); an empty set between two sounding runs is a general pause. **Set class** =
  transposition class (major and minor triads distinct), written as the most compact rotation from 0.
  **Sandwich**: A–X–A with X a sounding run ≤ 384 ticks and equal flanking sets, applied left to right with
  chaining. **Root motion**: adjacent runs that are both complete triads; the analyzer admits the augmented
  triad, so both readings are given.
- **Seventh onset**: the first slice of a run of one bass-relative figure holding interval 10 or 11 — the
  reading that reproduces `seventh_onsets.csv` tick for tick.

## Headline of the audit

Every table in §15.1–§15.3 and every share in §15.6 reproduces from the raw CSVs; the station table is binned
by overlap (my overlap computation matches `sonority_census_by_station.csv` to the tick on all 911 rows, and
start-tick binning gives the 0.31% arrival cell §15.8 describes as the old defect); the §15.1 caption now
matches its table (exactly 17 figures hold ≥ 0.7%, together 87.66%). The one material finding is in §15.7:
the published "raw" table is not "no removal, no sandwich" — it has the sandwich collapse applied.

## Table — one row per number checked

Verdict rule: percentages AGREE within 0.1 point of the printed figure; counts must be exact; text claims are
judged as stated. "Stale" means the document's figure is the 2026-08-16 value and the file's is the
2026-10-24 re-run's; the difference is the MIDI motet, re-read in original values that day.


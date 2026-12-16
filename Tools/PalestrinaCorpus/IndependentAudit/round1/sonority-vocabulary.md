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

| # | doc line | claim as printed | recomputed | verdict | note |
|---|---|---|---|---|---|
| 1 | 1760 | 248 distinct figures occur | 248 | AGREES | figure = distinct nonzero semitone intervals above the lowest sounding pitch, mod 12, per slice |
| 2 | 1770 | figures holding at least 0.7% of sounding time: 17 | 17 | AGREES | 17th = bare 4th at 0.7195%; 18th = 3,7,10 at 0.5457%; caption now matches the table |
| 3 | 1770 | those 17 hold 87.66% | 87.66 | AGREES | sum of the 17 shares, ticks / 92,209,728 sounding ticks |
| 4 | 1775 | 4,7 share 29.02% | 29.0175 | AGREES |  |
| 5 | 1775 | 4,7 slices 71,392 | 71,392 | AGREES |  |
| 6 | 1775 | 4,7 struck 81.3% | 81.34 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 76.86% |
| 7 | 1775 | 4,7 one voice moves 18.1% | 18.11 | AGREES | time-weighted (Attacks == 1) |
| 8 | 1775 | 4,7 med dur 2q | 2q | AGREES | median slice duration |
| 9 | 1776 | 3,7 share 15.76% | 15.7496 | AGREES |  |
| 10 | 1776 | 3,7 slices 45,523 | 45,523 | AGREES |  |
| 11 | 1776 | 3,7 struck 82.7% | 82.72 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 78.51% |
| 12 | 1776 | 3,7 one voice moves 16.9% | 16.95 | AGREES | time-weighted (Attacks == 1) |
| 13 | 1776 | 3,7 med dur 2q | 2q | AGREES | median slice duration |
| 14 | 1777 | 4 share 5.82% | 5.8270 | AGREES |  |
| 15 | 1777 | 4 slices 16,426 | 16,425 | DIFFERS (MINOR) | the file also says 16,425; the doc is stale against the 2026-10-24 re-run by 1 slice(s) |
| 16 | 1777 | 4 struck 80% | 79.98 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 75.15% |
| 17 | 1777 | 4 one voice moves 19.2% | 19.25 | AGREES | time-weighted (Attacks == 1) |
| 18 | 1777 | 4 med dur 2q | 2q | AGREES | median slice duration |
| 19 | 1778 | 3 share 5.66% | 5.6574 | AGREES |  |
| 20 | 1778 | 3 slices 16,574 | 16,572 | DIFFERS (MINOR) | the file also says 16,572; the doc is stale against the 2026-10-24 re-run by 2 slice(s) |
| 21 | 1778 | 3 struck 80.8% | 80.81 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 76.68% |
| 22 | 1778 | 3 one voice moves 18.8% | 18.80 | AGREES | time-weighted (Attacks == 1) |
| 23 | 1778 | 3 med dur 2q | 2q | AGREES | median slice duration |
| 24 | 1779 | 5,7 share 5.16% | 5.1635 | AGREES |  |
| 25 | 1779 | 5,7 slices 14,475 | 14,475 | AGREES |  |
| 26 | 1779 | 5,7 struck 87.7% | 87.73 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 81.19% |
| 27 | 1779 | 5,7 one voice moves 12.3% | 12.26 | AGREES | time-weighted (Attacks == 1) |
| 28 | 1779 | 5,7 med dur 2q | 2q | AGREES | median slice duration |
| 29 | 1780 | 3,8 share 4.91% | 4.9170 | AGREES |  |
| 30 | 1780 | 3,8 slices 14,375 | 14,375 | AGREES |  |
| 31 | 1780 | 3,8 struck 86% | 86.03 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 81.34% |
| 32 | 1780 | 3,8 one voice moves 13.8% | 13.84 | AGREES | time-weighted (Attacks == 1) |
| 33 | 1780 | 3,8 med dur 2q | 2q | AGREES | median slice duration |
| 34 | 1781 | 4,9 share 4.68% | 4.6759 | AGREES |  |
| 35 | 1781 | 4,9 slices 14,118 | 14,118 | AGREES |  |
| 36 | 1781 | 4,9 struck 79.8% | 79.80 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 74.85% |
| 37 | 1781 | 4,9 one voice moves 20.1% | 20.12 | AGREES | time-weighted (Attacks == 1) |
| 38 | 1781 | 4,9 med dur 2q | 2q | AGREES | median slice duration |
| 39 | 1782 | 7 share 4.13% | 4.1342 | AGREES |  |
| 40 | 1782 | 7 slices 11,703 | 11,701 | DIFFERS (MINOR) | the file also says 11,701; the doc is stale against the 2026-10-24 re-run by 2 slice(s) |
| 41 | 1782 | 7 struck 63.6% | 63.62 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 55.79% |
| 42 | 1782 | 7 one voice moves 35.5% | 35.54 | AGREES | time-weighted (Attacks == 1) |
| 43 | 1782 | 7 med dur 2q | 2q | AGREES | median slice duration |
| 44 | 1783 | (none) share 2.97% | 2.9682 | AGREES |  |
| 45 | 1783 | (none) slices 5,770 | 5,768 | DIFFERS (MINOR) | the file also says 5,768; the doc is stale against the 2026-10-24 re-run by 2 slice(s) |
| 46 | 1783 | (none) struck 28% | 28.02 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 32.84% |
| 47 | 1783 | (none) one voice moves 70.2% | 70.26 | AGREES | time-weighted (Attacks == 1) |
| 48 | 1783 | (none) med dur 2q | 2q | AGREES | median slice duration |
| 49 | 1784 | 3,9 share 1.97% | 1.9705 | AGREES |  |
| 50 | 1784 | 3,9 slices 5,803 | 5,803 | AGREES |  |
| 51 | 1784 | 3,9 struck 63.5% | 63.46 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 57.59% |
| 52 | 1784 | 3,9 one voice moves 36.5% | 36.54 | AGREES | time-weighted (Attacks == 1) |
| 53 | 1784 | 3,9 med dur 2q | 2q | AGREES | median slice duration |
| 54 | 1785 | 9 share 1.63% | 1.6259 | AGREES |  |
| 55 | 1785 | 9 slices 4,829 | 4,829 | AGREES |  |
| 56 | 1785 | 9 struck 73.2% | 73.14 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 68.25% |
| 57 | 1785 | 9 one voice moves 26.8% | 26.81 | AGREES | time-weighted (Attacks == 1) |
| 58 | 1785 | 9 med dur 2q | 2q | AGREES | median slice duration |
| 59 | 1786 | 8 share 1.51% | 1.5115 | AGREES |  |
| 60 | 1786 | 8 slices 4,363 | 4,361 | DIFFERS (MINOR) | the file also says 4,361; the doc is stale against the 2026-10-24 re-run by 2 slice(s) |
| 61 | 1786 | 8 struck 80.3% | 80.27 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 75.35% |
| 62 | 1786 | 8 one voice moves 19.5% | 19.55 | AGREES | time-weighted (Attacks == 1) |
| 63 | 1786 | 8 med dur 2q | 2q | AGREES | median slice duration |
| 64 | 1787 | 3,10 share 1.09% | 1.0872 | AGREES |  |
| 65 | 1787 | 3,10 slices 3,530 | 3,530 | AGREES |  |
| 66 | 1787 | 3,10 struck 87.7% | 87.62 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 81.44% |
| 67 | 1787 | 3,10 one voice moves 12.3% | 12.38 | AGREES | time-weighted (Attacks == 1) |
| 68 | 1787 | 3,10 med dur 1q | 1q | AGREES | median slice duration |
| 69 | 1788 | 2,7 share 1.05% | 1.0519 | AGREES |  |
| 70 | 1788 | 2,7 slices 5,236 | 5,236 | AGREES |  |
| 71 | 1788 | 2,7 struck 15.5% | 15.51 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 12.13% |
| 72 | 1788 | 2,7 one voice moves 84.5% | 84.49 | AGREES | time-weighted (Attacks == 1) |
| 73 | 1788 | 2,7 med dur 1q | 1q | AGREES | median slice duration |
| 74 | 1789 | 5,8 share 0.84% | 0.8403 | AGREES |  |
| 75 | 1789 | 5,8 slices 2,558 | 2,558 | AGREES |  |
| 76 | 1789 | 5,8 struck 73.9% | 73.93 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 66.11% |
| 77 | 1789 | 5,8 one voice moves 25.9% | 25.87 | AGREES | time-weighted (Attacks == 1) |
| 78 | 1789 | 5,8 med dur 2q | 2q | AGREES | median slice duration |
| 79 | 1790 | 5,9 share 0.74% | 0.7454 | AGREES |  |
| 80 | 1790 | 5,9 slices 2,364 | 2,364 | AGREES |  |
| 81 | 1790 | 5,9 struck 68.7% | 68.71 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 60.66% |
| 82 | 1790 | 5,9 one voice moves 31% | 30.93 | AGREES | time-weighted (Attacks == 1) |
| 83 | 1790 | 5,9 med dur 2q | 2q | AGREES | median slice duration |
| 84 | 1791 | 5 share 0.72% | 0.7195 | AGREES |  |
| 85 | 1791 | 5 slices 2,952 | 2,952 | AGREES |  |
| 86 | 1791 | 5 struck 39.2% | 39.16 | AGREES | time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is 30.08% |
| 87 | 1791 | 5 one voice moves 60.7% | 60.69 | AGREES | time-weighted (Attacks == 1) |
| 88 | 1791 | 5 med dur 1q | 1q | AGREES | median slice duration |
| 89 | 1793 | 231 unlisted figures | 231 | AGREES |  |
| 90 | 1793 | unlisted hold 12.34% | 12.34 | AGREES |  |
| 91 | 1794 | figures between 0.10% and 0.7%: 39 | 39 | AGREES |  |
| 92 | 1794 | those 39 hold 9.53% | 9.53 | AGREES |  |
| 93 | 1795 | 3,7,10 0.55% | 0.5457 | AGREES |  |
| 94 | 1795 | 4,7,11 0.51% | 0.5059 | AGREES |  |
| 95 | 1796 | 2,4,7 0.49% | 0.49 | AGREES |  |
| 96 | 1796 | 2,3,7 0.49% | 0.4864 | AGREES |  |
| 97 | 1796 | 3,5 0.43% | 0.433 | AGREES |  |
| 98 | 1796 | figures below 0.10%: 192 | 192 | AGREES | 17 + 39 + 192 = 248 |
| 99 | 1797 | those 192 hold 2.81% | 2.81 | AGREES |  |
| 100 | 1798 | caption history: until 2026-08-16 claimed "everything above 0.10%" | caption now reads "at least 0.7%" and is right | AGREES | the specific check asked for: 17 figures >= 0.7% holding 87.66%; the 39 figures of the 0.10-0.7 band are described in the prose |
| 101 | 1801 | T 58.2% | 58.17 | AGREES | by figure (10 triad figures) and by the slices.csv Class column alike |
| 102 | 1801 | X 18.5% | 18.47 | AGREES |  |
| 103 | 1801 | D-imperfect 14.6% | 14.62 | AGREES |  |
| 104 | 1801 | D-open 4.9% | 4.85 | AGREES |  |
| 105 | 1802 | U 3.0% | 2.97 | AGREES |  |
| 106 | 1802 | D-dissonant 0.9% | 0.91 | AGREES |  |
| 107 | 1802 | "§6.1 exactly, to the decimal" | section 6.1 prints 58.2 / 18.5 / 14.6 / 4.9 / 3.0 / 0.9 | AGREES | quote agrees with section 6.1 as printed |
| 108 | 1803 | figures making up T: 10 | 10 | AGREES | 4,7 3,7 3,8 4,9 5,8 5,9 3,6 3,9 6,9 4,8 |
| 109 | 1803 | 226 make up X | 226 | AGREES |  |
| 110 | 1807 | root-position major + minor 44.8% | 44.77 | AGREES |  |
| 111 | 1809 | six figures hold 65.9% | 65.84 | AGREES | exact sum is 65.84 -> 65.8; the doc summed the rounded shares (65.85); inside tolerance |
| 112 | 1810 | 6/4 both 1.58% | 1.5857 | AGREES | exact sum 1.586 -> 1.59; the doc summed the rounded shares; inside tolerance |
| 113 | 1810 | bare 4th 0.72% | 0.7195 | AGREES |  |
| 114 | 1812 | 5,7 is the fifth most common figure, ahead of both 6/3 triads | rank 5 (after 4,7 / 3,7 / 4 / 3); 3,8 and 4,9 rank 6 and 7 | AGREES |  |
| 115 | 1813 | 5,7 5.16% of sounding time | 5.1635 | AGREES |  |
| 116 | 1813 | 5,7 struck 87.7% of the time | 87.73 | AGREES | time-weighted, as the words "of the time" say |
| 117 | 1814 | 5,7 median duration one minim | 2q = one minim | AGREES |  |
| 118 | 1822 | 4,7 on degree 0: 33.5 | 33.52 | AGREES | final from cadences.csv (Pc - DegreeRelFinal); 3 movements without cadences take the last slice's bass; the file is reproduced to the tick on all 1,288 rows |
| 119 | 1822 | 4,7 on degree 2: 4 | 4.05 | AGREES |  |
| 120 | 1822 | 4,7 on degree 3: 8.7 | 8.70 | AGREES |  |
| 121 | 1822 | 4,7 on degree 4: 0.2 | 0.25 | AGREES |  |
| 122 | 1822 | 4,7 on degree 5: 18.8 | 18.85 | AGREES |  |
| 123 | 1822 | 4,7 on degree 7: 16.3 | 16.31 | AGREES |  |
| 124 | 1822 | 4,7 on degree 8: 4.9 | 4.94 | AGREES |  |
| 125 | 1822 | 4,7 on degree 9: 0.7 | 0.67 | AGREES |  |
| 126 | 1822 | 4,7 on degree 10: 11.4 | 11.40 | AGREES |  |
| 127 | 1823 | 3,7 on degree 0: 28.3 | 28.30 | AGREES |  |
| 128 | 1823 | 3,7 on degree 2: 14.8 | 14.77 | AGREES |  |
| 129 | 1823 | 3,7 on degree 3: 0.1 | 0.08 | AGREES |  |
| 130 | 1823 | 3,7 on degree 4: 2.9 | 2.91 | AGREES |  |
| 131 | 1823 | 3,7 on degree 5: 18.4 | 18.35 | AGREES |  |
| 132 | 1823 | 3,7 on degree 7: 22.8 | 22.75 | AGREES |  |
| 133 | 1823 | 3,7 on degree 8: 0 | 0.00 | AGREES |  |
| 134 | 1823 | 3,7 on degree 9: 9.1 | 9.17 | AGREES |  |
| 135 | 1823 | 3,7 on degree 10: 3.7 | 3.66 | AGREES |  |
| 136 | 1824 | 5,7 on degree 0: 24.8 | 24.81 | AGREES |  |
| 137 | 1824 | 5,7 on degree 2: 16.8 | 16.80 | AGREES |  |
| 138 | 1824 | 5,7 on degree 3: 2.7 | 2.71 | AGREES |  |
| 139 | 1824 | 5,7 on degree 4: 1.4 | 1.37 | AGREES |  |
| 140 | 1824 | 5,7 on degree 5: 7.3 | 7.31 | AGREES |  |
| 141 | 1824 | 5,7 on degree 7: 39.2 | 39.23 | AGREES |  |
| 142 | 1824 | 5,7 on degree 8: 0.3 | 0.30 | AGREES |  |
| 143 | 1824 | 5,7 on degree 9: 2.8 | 2.82 | AGREES |  |
| 144 | 1824 | 5,7 on degree 10: 4.6 | 4.64 | AGREES |  |
| 145 | 1825 | 3,9 on degree 0: 11.5 | 11.46 | AGREES |  |
| 146 | 1825 | 3,9 on degree 2: 30.9 | 30.91 | AGREES |  |
| 147 | 1825 | 3,9 on degree 3: 0.1 | 0.11 | AGREES |  |
| 148 | 1825 | 3,9 on degree 4: 2.2 | 2.18 | AGREES |  |
| 149 | 1825 | 3,9 on degree 5: 14.5 | 14.49 | AGREES |  |
| 150 | 1825 | 3,9 on degree 7: 17.6 | 17.63 | AGREES |  |
| 151 | 1825 | 3,9 on degree 8: 0 | 0.00 | AGREES |  |
| 152 | 1825 | 3,9 on degree 9: 17.3 | 17.35 | AGREES |  |
| 153 | 1825 | 3,9 on degree 10: 5.7 | 5.69 | AGREES |  |
| 154 | 1826 | 3,10 on degree 0: 6.4 | 6.42 | AGREES |  |
| 155 | 1826 | 3,10 on degree 2: 33.6 | 33.55 | AGREES |  |
| 156 | 1826 | 3,10 on degree 3: 0.1 | 0.06 | AGREES |  |
| 157 | 1826 | 3,10 on degree 4: 7.8 | 7.80 | AGREES |  |
| 158 | 1826 | 3,10 on degree 5: 5.7 | 5.71 | AGREES |  |
| 159 | 1826 | 3,10 on degree 7: 17.9 | 17.88 | AGREES |  |
| 160 | 1826 | 3,10 on degree 8: 0 | 0.00 | AGREES |  |
| 161 | 1826 | 3,10 on degree 9: 24.1 | 24.08 | AGREES |  |
| 162 | 1826 | 3,10 on degree 10: 2.3 | 2.26 | AGREES |  |
| 163 | 1827 | 7 on degree 0: 40.1 | 40.12 | AGREES |  |
| 164 | 1827 | 7 on degree 2: 6 | 5.99 | AGREES |  |
| 165 | 1827 | 7 on degree 3: 4.2 | 4.22 | AGREES |  |
| 166 | 1827 | 7 on degree 4: 0.9 | 0.92 | AGREES |  |
| 167 | 1827 | 7 on degree 5: 19 | 19.02 | AGREES |  |
| 168 | 1827 | 7 on degree 7: 15.8 | 15.78 | AGREES |  |
| 169 | 1827 | 7 on degree 8: 2.1 | 2.10 | AGREES |  |
| 170 | 1827 | 7 on degree 9: 3.4 | 3.42 | AGREES |  |
| 171 | 1827 | 7 on degree 10: 7.7 | 7.67 | AGREES |  |
| 172 | 1830 | degrees 0+5+7 take 68.6% of the major triad | 68.68 | AGREES | exact 68.68 -> 68.7; the doc summed rounded cells; inside tolerance |
| 173 | 1830 | degrees 0+5+7 take 69.5% of the minor triad | 69.39 | DIFFERS (MINOR) | exact 69.39 -> 69.4; the doc summed three rounded cells (28.3 + 18.4 + 22.8) and lands 0.11 away, just outside tolerance; nothing a reader would conclude changes |
| 174 | 1831 | bare 5th on degree 0: 40.1% | 40.12 | AGREES | and it is the highest degree-0 share of any listed figure |
| 175 | 1833 | diminished 6/3 on degree 2: 30.9% | 30.91 | AGREES |  |
| 176 | 1833 | 7/3 on degree 2: 33.6% | 33.55 | AGREES |  |
| 177 | 1845 | 4,7 in opening: 22.1% | 22.13 | AGREES | overlap-weighted: each slice split at the arrival ticks and at 2/4/8 quarters before them; reproduces the file to the tick on all 911 rows |
| 178 | 1845 | 4,7 in body: 28.5% | 28.52 | AGREES |  |
| 179 | 1845 | 4,7 in approach: 19.6% | 19.63 | AGREES |  |
| 180 | 1845 | 4,7 in suspension: 7.5% | 7.54 | AGREES |  |
| 181 | 1845 | 4,7 in arrival: 57.7% | 57.69 | AGREES |  |
| 182 | 1846 | 3,7 in opening: 13% | 13.03 | AGREES |  |
| 183 | 1846 | 3,7 in body: 18.5% | 18.44 | AGREES |  |
| 184 | 1846 | 3,7 in approach: 15.4% | 15.32 | AGREES |  |
| 185 | 1846 | 3,7 in suspension: 1.1% | 1.08 | AGREES |  |
| 186 | 1846 | 3,7 in arrival: 2.9% | 2.86 | AGREES |  |
| 187 | 1847 | 5,7 in opening: 4.4% | 4.35 | AGREES |  |
| 188 | 1847 | 5,7 in body: 3.7% | 3.70 | AGREES |  |
| 189 | 1847 | 5,7 in approach: 4.9% | 4.87 | AGREES |  |
| 190 | 1847 | 5,7 in suspension: 46% | 45.98 | AGREES |  |
| 191 | 1847 | 5,7 in arrival: 0.1% | 0.06 | AGREES |  |
| 192 | 1848 | 3,10 in opening: 1% | 0.98 | AGREES |  |
| 193 | 1848 | 3,10 in body: 0.6% | 0.58 | AGREES |  |
| 194 | 1848 | 3,10 in approach: 0.8% | 0.83 | AGREES |  |
| 195 | 1848 | 3,10 in suspension: 13.3% | 13.40 | AGREES | at the edge of tolerance: 13.40 printed as 13.3 |
| 196 | 1848 | 3,10 in arrival: 0.1% | 0.04 | AGREES |  |
| 197 | 1849 | 3,9 in opening: 1.6% | 1.65 | AGREES |  |
| 198 | 1849 | 3,9 in body: 1.4% | 1.41 | AGREES |  |
| 199 | 1849 | 3,9 in approach: 1.5% | 1.51 | AGREES |  |
| 200 | 1849 | 3,9 in suspension: 0.8% | 0.78 | AGREES |  |
| 201 | 1849 | 3,9 in arrival: 18.1% | 18.14 | AGREES |  |
| 202 | 1850 | 4,9 in opening: 3.7% | 3.72 | AGREES |  |
| 203 | 1850 | 4,9 in body: 4.9% | 4.91 | AGREES |  |
| 204 | 1850 | 4,9 in approach: 8.8% | 8.84 | AGREES |  |
| 205 | 1850 | 4,9 in suspension: 0.5% | 0.44 | AGREES |  |
| 206 | 1850 | 4,9 in arrival: 7.5% | 7.52 | AGREES |  |
| 207 | 1851 | (none) in opening: 10.7% | 10.68 | AGREES |  |
| 208 | 1851 | (none) in body: 1.6% | 1.65 | AGREES |  |
| 209 | 1851 | (none) in approach: 0.5% | 0.54 | AGREES |  |
| 210 | 1851 | (none) in suspension: 0% | 0.01 | AGREES |  |
| 211 | 1851 | (none) in arrival: 0% | 0.00 | AGREES |  |
| 212 | 1853 | station share opening 17.2% | 17.18 | AGREES |  |
| 213 | 1853 | body 59.6% | 59.6 | AGREES |  |
| 214 | 1853 | approach 6.8% | 6.8 | AGREES |  |
| 215 | 1853 | suspension 3.5% | 3.546 | AGREES | 3,270,144 ticks |
| 216 | 1854 | arrival 3.6% | 3.551 | AGREES | 3,274,752 ticks |
| 217 | 1854 | after the last arrival 9.3% | 9.32 | AGREES | includes the 43 movements with no arrival at all (0.80% of time), which section 13.1 says are excluded; the doc does not say so here |
| 218 | 1856 | 5,7 takes 46.0% of the suspension cell | 45.98 | AGREES |  |
| 219 | 1857 | against 3.7% of body time | 3.7 | AGREES |  |
| 220 | 1857 | a twelvefold concentration | 12.4x | AGREES |  |
| 221 | 1857 | 3,10 takes 13.3% | 13.4 | AGREES | edge of tolerance |
| 222 | 1858 | against 0.6% | 0.58 | AGREES |  |
| 223 | 1858 | a twentyfold concentration | 23x (13.40 / 0.58); 22x from the printed figures | AGREES | understated; "twentyfold" is loose rather than wrong |
| 224 | 1858 | three fifths of the suspension cell is those two figures | 59.4% | AGREES |  |
| 225 | 1862 | major triad takes 57.7% of the arrival cell | 57.69 | AGREES |  |
| 226 | 1862 | twice its corpus share | 1.99x (57.69 / 29.02) | AGREES |  |
| 227 | 1863 | diminished 6/3 takes 18.1% of arrival | 18.14 | AGREES |  |
| 228 | 1863 | against 1.4% of body time | 1.41 | AGREES |  |
| 229 | 1865 | section 14 concentration near cadences 2.0x | section 14.5 prints 2.0x | AGREES | quote |
| 230 | 1866 | the concentration is thirteenfold | 12.9x | AGREES |  |
| 231 | 1868 | unison 10.7% of opening time | 10.68 | AGREES |  |
| 232 | 1868 | against 1.6% of body time | 1.65 | AGREES |  |
| 233 | 1875 | 5,7 events 14,475 | 14,475 | AGREES | slices carrying the figure (the figure-run count is 14,305) |
| 234 | 1875 | 5,7 struck (>=2 attack) 87.7% | 87.73% of the figure's TIME; 81.19% of its events | DEFINITION-DEPENDENT | the table is headed "events" but the share is time-weighted; by event count the value is 81.2 |
| 235 | 1875 | 5,7 one voice moves 12.3% | 12.26% of time; 18.8% of events | DEFINITION-DEPENDENT | same weighting question |
| 236 | 1875 | 5,7 med 1 minim | 2q | AGREES |  |
| 237 | 1875 | 5,7 p90 1 minim | 2q (nearest rank) | AGREES |  |
| 238 | 1875 | 5,7 max 2 minims | 4q | AGREES |  |
| 239 | 1876 | 3,10 events 3,530 | 3,530 | AGREES | slices carrying the figure (the figure-run count is 3,517) |
| 240 | 1876 | 3,10 struck (>=2 attack) 87.7% | 87.62% of the figure's TIME; 81.44% of its events | DEFINITION-DEPENDENT | the table is headed "events" but the share is time-weighted; by event count the value is 81.4 |
| 241 | 1876 | 3,10 one voice moves 12.3% | 12.38% of time; 18.56% of events | DEFINITION-DEPENDENT | same weighting question |
| 242 | 1876 | 3,10 med 1 crotchet | 1q | AGREES |  |
| 243 | 1876 | 3,10 p90 1 minim | 2q (nearest rank) | AGREES |  |
| 244 | 1876 | 3,10 max 2 minims | 4q | AGREES |  |
| 245 | 1877 | 2,7 events 5,236 | 5,236 | AGREES | slices carrying the figure (the figure-run count is within 1% of it) |
| 246 | 1877 | 2,7 struck (>=2 attack) 15.5% | 15.51% of the figure's TIME; 12.13% of its events | DEFINITION-DEPENDENT | the table is headed "events" but the share is time-weighted; by event count the value is 12.1 |
| 247 | 1877 | 2,7 one voice moves 84.5% | 84.49% of time; 87.87% of events | DEFINITION-DEPENDENT | same weighting question |
| 248 | 1877 | 2,7 med 1 crotchet | 1q | AGREES |  |
| 249 | 1877 | 2,7 p90 1 crotchet | 1q (nearest rank) | AGREES |  |
| 250 | 1877 | 2,7 max 2 minims | 4q | AGREES |  |
| 251 | 1878 | 3,7,10 events 2,087 | 2,087 | AGREES | slices carrying the figure (the figure-run count is within 1% of it) |
| 252 | 1878 | 3,7,10 struck (>=2 attack) 58.7% | 58.7% of the figure's TIME; 45.86% of its events | DEFINITION-DEPENDENT | the table is headed "events" but the share is time-weighted; by event count the value is 45.9 |
| 253 | 1878 | 3,7,10 one voice moves 41.3% | 41.3% of time; 54.14% of events | DEFINITION-DEPENDENT | same weighting question |
| 254 | 1878 | 3,7,10 med 1 crotchet | 1q | AGREES |  |
| 255 | 1878 | 3,7,10 p90 1 minim | 2q (nearest rank) | AGREES |  |
| 256 | 1878 | 3,7,10 max 2 minims | 4q | AGREES |  |
| 257 | 1879 | 4,7,11 events 1,982 | 1,982 | AGREES | slices carrying the figure (the figure-run count is within 1% of it) |
| 258 | 1879 | 4,7,11 struck (>=2 attack) 56.4% | 56.43% of the figure's TIME; 44.5% of its events | DEFINITION-DEPENDENT | the table is headed "events" but the share is time-weighted; by event count the value is 44.5 |
| 259 | 1879 | 4,7,11 one voice moves 43.6% | 43.57% of time; 55.5% of events | DEFINITION-DEPENDENT | same weighting question |
| 260 | 1879 | 4,7,11 med 1 crotchet | 1q | AGREES |  |
| 261 | 1879 | 4,7,11 p90 1 minim | 2q (nearest rank) | AGREES |  |
| 262 | 1879 | 4,7,11 max 1 minim | 2q | AGREES |  |
| 263 | 1880 | 2,4,7 events 2,297 | 2,297 | AGREES | slices carrying the figure (the figure-run count is within 1% of it) |
| 264 | 1880 | 2,4,7 struck (>=2 attack) 23.5% | 23.56% of the figure's TIME; 21.16% of its events | DEFINITION-DEPENDENT | the table is headed "events" but the share is time-weighted; by event count the value is 21.2 |
| 265 | 1880 | 2,4,7 one voice moves 76.5% | 76.44% of time; 78.84% of events | DEFINITION-DEPENDENT | same weighting question |
| 266 | 1880 | 2,4,7 med 1 crotchet | 1q | AGREES |  |
| 267 | 1880 | 2,4,7 p90 1 crotchet | 1q (nearest rank) | AGREES |  |
| 268 | 1880 | 2,4,7 max 1 minim | 2q | AGREES |  |
| 269 | 1881 | 3,5 events 2,181 | 2,181 | AGREES | slices carrying the figure (the figure-run count is within 1% of it) |
| 270 | 1881 | 3,5 struck (>=2 attack) 27.6% | 27.6% of the figure's TIME; 25.63% of its events | DEFINITION-DEPENDENT | the table is headed "events" but the share is time-weighted; by event count the value is 25.6 |
| 271 | 1881 | 3,5 one voice moves 72.4% | 72.4% of time; 74.37% of events | DEFINITION-DEPENDENT | same weighting question |
| 272 | 1881 | 3,5 med 1 crotchet | 1q | AGREES |  |
| 273 | 1881 | 3,5 p90 1 crotchet | 1q (nearest rank) | AGREES |  |
| 274 | 1881 | 3,5 max 1 minim | 2q | AGREES |  |
| 275 | 1882 | 4,5,7 events 1,794 | 1,794 | AGREES | slices carrying the figure (the figure-run count is within 1% of it) |
| 276 | 1882 | 4,5,7 struck (>=2 attack) 9.7% | 9.66% of the figure's TIME; 8.19% of its events | DEFINITION-DEPENDENT | the table is headed "events" but the share is time-weighted; by event count the value is 8.2 |
| 277 | 1882 | 4,5,7 one voice moves 90.3% | 90.34% of time; 91.81% of events | DEFINITION-DEPENDENT | same weighting question |
| 278 | 1882 | 4,5,7 med 1 crotchet | 1q | AGREES |  |
| 279 | 1882 | 4,5,7 p90 1 crotchet | 1q (nearest rank) | AGREES |  |
| 280 | 1882 | 4,5,7 max 1 minim | 2q | AGREES |  |
| 281 | 1884 | Not one non-triadic figure in the corpus is ever formed by a release alone | 2 of 73,959 dissonant slices begin with no attack | DIFFERS (MINOR) | Kyrie 65 bar 50 (a release that leaves the 5/4 figure as it was) and Agnus I of Mass 73 bar 28, where two voices release out of a 2/5/7 set and leave the new dissonant figure 2,4 - a genuine counterexample; the census file itself lists 2,4 with HeldShare 0.22 |
| 282 | 1885 | the held column is 0.0% for every row | 0.00-0.01% for the eight rows of the table | AGREES | true at the printed precision (5,7 has one held slice in 14,475) |
| 283 | 1889 | struck ones: 5,7 and 3,10 at 87.7% | 87.73 / 87.62 (time); 81.2 / 81.4 (events) | DEFINITION-DEPENDENT |  |
| 284 | 1892 | moved-into ones: 2,7 at 84.5% | 84.49 (time); 87.9 (events) | DEFINITION-DEPENDENT |  |
| 285 | 1893 | 4,5,7 at 90.3% | 90.34 (time); 91.8 (events) | DEFINITION-DEPENDENT |  |
| 286 | 1893 | 2,4,7 at 76.5% | 76.44 (time); 78.8 (events) | DEFINITION-DEPENDENT |  |
| 287 | 1902 | onsets of a sonority carrying a seventh above the bass: 22,996 | 22,996 | AGREES | onset = first slice of a run of one bass-relative figure holding interval 10 or 11; the file's 22,996 rows are matched tick for tick (a stricter "new 7th where none sounded before" gives 22,169) |
| 288 | 1902 | 5.53% of sounding time | 5.53 | AGREES | 5,095,200 ticks |
| 289 | 1904 | never at a movement opening, not once in 1,319 movements | 0 of 22,996 at the first slice; 0 at the first slice with 2+ voices | AGREES |  |
| 290 | 1905 | at a phrase opening 444 times | 444 when any voice attacking at the onset begins a phrase; 9 when the seventh-forming voice itself must begin a phrase | DEFINITION-DEPENDENT | the file's PhraseOpening flag is reproduced row for row under the first reading |
| 291 | 1905 | 1.9% of its onsets | 1.93 | AGREES | 444 / 22,996 |
| 292 | 1906 | 43.9% struck with the seventh-forming voice attacking | 43.93 | AGREES | a note at interval 10 or 11 above the bass attacks at the onset tick; reproduces the file's Unprepared flag on all 22,996 rows |
| 293 | 1906 | 10,102 of them | 10,102 | AGREES |  |
| 294 | 1908 | that file is 2.5 MB | 2,488,858 bytes | AGREES |  |
| 295 | 1912 | onsets on the crotchet (of 22,996): 16,472 | 16,472 | AGREES | Beat not in {1,3,5,7} (in 3/2 movements beat 5 counts as weak, not strong) |
| 296 | 1912 | 5,297 on the strong minim | 5,297 | AGREES |  |
| 297 | 1913 | 1,227 on the weak minim | 1,227 | AGREES |  |
| 298 | 1917 | falls from 5.53% to 3.79% | 3.79 | AGREES | rebuilt timeline from notes.csv minus the 42,590 ornament notes; 3.79% of the canonical and of the raw sounding time alike |
| 299 | 1918 | the removal takes away 31.4% of it | 31.44 | AGREES |  |
| 300 | 1918 | two thirds survive | 68.6% | AGREES |  |
| 301 | 1933 | passing 32,023 | 32,025 | DIFFERS (MINOR) | dissonance_events.csv Kind = passing; section 4.0.1 prints 32,025; the doc is stale here by 2 |
| 302 | 1933 | neighbor 7,944 | 7,944 | AGREES |  |
| 303 | 1933 | escape 1,502 | 1,502 | AGREES | section 4.0.1 prints 1,501 for the same class - the two sections disagree; the file says 1,502 |
| 304 | 1933 | cambiata 659 | 659 | AGREES |  |
| 305 | 1933 | anticipation 460 | 460 | AGREES |  |
| 306 | 1933 | total 42,588 tones | 42,590 | DIFFERS (MINOR) | each event is one distinct note (42,590 keys match 42,590 notes one to one), so "tones" is right; the total is stale by 2 |
| 307 | 1937 | 21,706 sandwich collapses | 21,696 (chained A-X-A-X-A) / 21,686 (single pass) | DIFFERS (MINOR) | not carried by any file; my run and transition counts match today's file exactly, so the 10 missing collapses are most likely the 2026-10-24 re-read of the motet |
| 308 | 1940 | 147 general-pause crossings | 146 | DIFFERS (MINOR) | the file's canonical general-pause row has 146; stale by 1 |
| 309 | 1942 | 205,424 canonical runs | 205,432 | DIFFERS (MINOR) | runs - 1,319 movements + 146 pauses = 204,259 transitions, the file's total; stale by 8 |
| 310 | 1942 | 204,252 canonical transitions | 204,259 | DIFFERS (MINOR) | the file's canonical total is 204,259; stale by 7 |
| 311 | 1942 | 220,101 raw runs | 220,109 | DIFFERS (MINOR) | reproduced only WITH the sandwich collapse applied (23,590 collapses); without it the raw stream has 267,289 runs; stale by 8 |
| 312 | 1942 | 218,917 raw transitions | 218,924 | DIFFERS (MINOR) | the file's raw total is 218,924 and is reproduced only with the sandwich applied; without it 266,104 |
| 313 | 1949 | major triad -> major triad 28.1% | 28.1 | AGREES | every named cell of the canonical matrix equals the file to the count once ornament notes are matched by (File, Rank, Tick, Pitch) |
| 314 | 1949 | major triad -> minor triad 23.5% | 23.5 | AGREES |  |
| 315 | 1949 | major triad -> 3rd/6th maj 9.5% | 9.5 | AGREES |  |
| 316 | 1949 | major triad -> 3rd/6th min 6.7% | 6.7 | AGREES |  |
| 317 | 1949 | major triad -> bare 5th 7.8% | 7.8 | AGREES |  |
| 318 | 1949 | major triad -> add-2 4.1% | 4.1 | AGREES |  |
| 319 | 1949 | major triad -> unison 2% | 2 | AGREES |  |
| 320 | 1949 | major triad -> dim triad 1.5% | 1.5 | AGREES |  |
| 321 | 1949 | major triad -> other 16.7% | 16.7 | AGREES | other = all classes outside the eight, general pause included |
| 322 | 1949 | major triad n = 53,872 | 53,877 | DIFFERS (MINOR) | the file's row total is 53,877; stale |
| 323 | 1950 | minor triad -> major triad 27.2% | 27.2 | AGREES |  |
| 324 | 1950 | minor triad -> minor triad 19.3% | 19.3 | AGREES |  |
| 325 | 1950 | minor triad -> 3rd/6th maj 5.3% | 5.3 | AGREES |  |
| 326 | 1950 | minor triad -> 3rd/6th min 8.9% | 8.9 | AGREES |  |
| 327 | 1950 | minor triad -> bare 5th 10% | 10 | AGREES |  |
| 328 | 1950 | minor triad -> add-2 5.2% | 5.2 | AGREES |  |
| 329 | 1950 | minor triad -> unison 0.9% | 0.9 | AGREES |  |
| 330 | 1950 | minor triad -> dim triad 4.5% | 4.5 | AGREES |  |
| 331 | 1950 | minor triad -> other 18.7% | 18.65 | AGREES | other = all classes outside the eight, general pause included |
| 332 | 1950 | minor triad n = 41,790 | 41,793 | DIFFERS (MINOR) | the file's row total is 41,793; stale |
| 333 | 1951 | 3rd/6th maj -> major triad 23.9% | 23.9 | AGREES |  |
| 334 | 1951 | 3rd/6th maj -> minor triad 15.3% | 15.3 | AGREES |  |
| 335 | 1951 | 3rd/6th maj -> 3rd/6th maj 7.2% | 7.2 | AGREES |  |
| 336 | 1951 | 3rd/6th maj -> 3rd/6th min 11% | 11 | AGREES |  |
| 337 | 1951 | 3rd/6th maj -> bare 5th 11.7% | 11.7 | AGREES |  |
| 338 | 1951 | 3rd/6th maj -> add-2 5.2% | 5.2 | AGREES |  |
| 339 | 1951 | 3rd/6th maj -> unison 7.3% | 7.3 | AGREES |  |
| 340 | 1951 | 3rd/6th maj -> dim triad 0.8% | 0.8 | AGREES |  |
| 341 | 1951 | 3rd/6th maj -> other 17.6% | 17.6 | AGREES | other = all classes outside the eight, general pause included |
| 342 | 1951 | 3rd/6th maj n = 20,588 | 20,589 | DIFFERS (MINOR) | the file's row total is 20,589; stale |
| 343 | 1952 | 3rd/6th min -> major triad 16.3% | 16.3 | AGREES |  |
| 344 | 1952 | 3rd/6th min -> minor triad 16% | 16 | AGREES |  |
| 345 | 1952 | 3rd/6th min -> 3rd/6th maj 12.1% | 12.1 | AGREES |  |
| 346 | 1952 | 3rd/6th min -> 3rd/6th min 8.6% | 8.6 | AGREES |  |
| 347 | 1952 | 3rd/6th min -> bare 5th 14.4% | 14.4 | AGREES |  |
| 348 | 1952 | 3rd/6th min -> add-2 6% | 6 | AGREES |  |
| 349 | 1952 | 3rd/6th min -> unison 9.3% | 9.3 | AGREES |  |
| 350 | 1952 | 3rd/6th min -> dim triad 1.1% | 1.1 | AGREES |  |
| 351 | 1952 | 3rd/6th min -> other 16.4% | 16.4 | AGREES | other = all classes outside the eight, general pause included |
| 352 | 1952 | 3rd/6th min n = 18,982 | 18,983 | DIFFERS (MINOR) | the file's row total is 18,983; stale |
| 353 | 1953 | bare 5th/4th -> major triad 20.1% | 20.1 | AGREES |  |
| 354 | 1953 | bare 5th/4th -> minor triad 14.9% | 14.9 | AGREES |  |
| 355 | 1953 | bare 5th/4th -> 3rd/6th maj 25.1% | 25.1 | AGREES |  |
| 356 | 1953 | bare 5th/4th -> 3rd/6th min 19.6% | 19.6 | AGREES |  |
| 357 | 1953 | bare 5th/4th -> bare 5th 4.3% | 4.3 | AGREES |  |
| 358 | 1953 | bare 5th/4th -> add-2 6.3% | 6.3 | AGREES |  |
| 359 | 1953 | bare 5th/4th -> unison 3.4% | 3.4 | AGREES |  |
| 360 | 1953 | bare 5th/4th -> dim triad 0.7% | 0.7 | AGREES |  |
| 361 | 1953 | bare 5th/4th -> other 5.7% | 5.7 | AGREES | other = all classes outside the eight, general pause included |
| 362 | 1953 | bare 5th/4th n = 18,663 | 18,663 | AGREES |  |
| 363 | 1954 | add-2 set -> major triad 60.7% | 60.7 | AGREES |  |
| 364 | 1954 | add-2 set -> minor triad 23.9% | 23.9 | AGREES |  |
| 365 | 1954 | add-2 set -> 3rd/6th maj 3.4% | 3.38 | AGREES |  |
| 366 | 1954 | add-2 set -> 3rd/6th min 2.9% | 2.9 | AGREES |  |
| 367 | 1954 | add-2 set -> bare 5th 5.5% | 5.5 | AGREES |  |
| 368 | 1954 | add-2 set -> add-2 0.1% | 0.1 | AGREES |  |
| 369 | 1954 | add-2 set -> unison 0.2% | 0.2 | AGREES |  |
| 370 | 1954 | add-2 set -> dim triad 0.6% | 0.6 | AGREES |  |
| 371 | 1954 | add-2 set -> other 2.7% | 2.7 | AGREES | other = all classes outside the eight, general pause included |
| 372 | 1954 | add-2 set n = 8,911 | 8,911 | AGREES |  |
| 373 | 1955 | unison/octave -> major triad 14% | 14.03 | AGREES |  |
| 374 | 1955 | unison/octave -> minor triad 10.9% | 10.9 | AGREES |  |
| 375 | 1955 | unison/octave -> 3rd/6th maj 16.5% | 16.5 | AGREES |  |
| 376 | 1955 | unison/octave -> 3rd/6th min 17% | 17 | AGREES |  |
| 377 | 1955 | unison/octave -> bare 5th 20.5% | 20.5 | AGREES |  |
| 378 | 1955 | unison/octave -> add-2 2.8% | 2.8 | AGREES |  |
| 379 | 1955 | unison/octave -> unison 11% | 11 | AGREES |  |
| 380 | 1955 | unison/octave -> dim triad 0.3% | 0.3 | AGREES |  |
| 381 | 1955 | unison/octave -> other 7% | 7 | AGREES | other = all classes outside the eight, general pause included |
| 382 | 1955 | unison/octave n = 7,670 | 7,668 | DIFFERS (MINOR) | the file's row total is 7,668; stale |
| 383 | 1956 | dim triad -> major triad 33.3% | 33.3 | AGREES |  |
| 384 | 1956 | dim triad -> minor triad 21.7% | 21.7 | AGREES |  |
| 385 | 1956 | dim triad -> 3rd/6th maj 14.8% | 14.8 | AGREES |  |
| 386 | 1956 | dim triad -> 3rd/6th min 4.7% | 4.7 | AGREES |  |
| 387 | 1956 | dim triad -> bare 5th 13.1% | 13.14 | AGREES |  |
| 388 | 1956 | dim triad -> add-2 4.2% | 4.15 | AGREES |  |
| 389 | 1956 | dim triad -> unison 0.4% | 0.4 | AGREES |  |
| 390 | 1956 | dim triad -> dim triad 0.1% | 0.07 | AGREES |  |
| 391 | 1956 | dim triad -> other 7.7% | 7.7 | AGREES | other = all classes outside the eight, general pause included |
| 392 | 1956 | dim triad n = 5,874 | 5,874 | AGREES |  |
| 393 | 1958 | every row but one sends at least 32% to a major or minor triad | lowest is 3rd/6th min at 32.2%; unison 24.9% | AGREES |  |
| 394 | 1960 | add-2 to major triad 60.7% | 60.7 | AGREES |  |
| 395 | 1960 | diminished triad to a triad 55.0% | 55 | AGREES | 33.3 + 21.7 |
| 396 | 1961 | the unison at 24.9% | 24.95 | AGREES | 1,913 / 7,668 |
| 397 | 1962 | unison 33.5% to a third or sixth | 33.44 | AGREES | exact 33.44 -> 33.4; the doc summed rounded cells |
| 398 | 1962 | 20.5% to a bare fifth | 20.5 | AGREES |  |
| 399 | 1963 | the diminished triad never follows itself (0.1%) | 4 of 5,874 = 0.07% | AGREES | "never" with four cases, as the bracketed 0.1% concedes |
| 400 | 1963 | the add-2 set 0.1% | 0.1 | AGREES | 9 of 8,911 |
| 401 | 1965 | bare 5th 44.7% to a third or sixth | 44.68 | AGREES |  |
| 402 | 1968 | root motion n = 53,333 | 53,339 | DIFFERS (MINOR) | triad-to-triad run pairs with the augmented triad admitted (144 pairs); 53,195 without it; the 6 extra are the motet, re-read 2026-10-24 (its own count moved 95 -> 101) |
| 403 | 1968 | 5th-class 46.1% | 46.1 | AGREES | with the augmented triad's root taken as the lowest pitch class of its set; 46.2 excluding augmented triads or rooting them on the bass |
| 404 | 1969 | step 24.6% | 24.6 | AGREES |  |
| 405 | 1969 | 3rd-class 27.9% | 27.9 | AGREES |  |
| 406 | 1969 | tritone 1.2% | 1.2 | AGREES |  |
| 407 | 1969 | same root 0.1% | 0.1 | AGREES |  |
| 408 | 1969 | raw slices, n = 52,259 | 52,265 | DIFFERS (MINOR) | raw runs WITH the sandwich applied, augmented admitted; the 6 extra are the motet; the unit is runs, not slices |
| 409 | 1970 | raw 5th-class 46.8% | 46.8 | AGREES | 46.9 when augmented triads are excluded |
| 410 | 1972 | section 6.5 cross-check 48.8% on 59,546 events | section 6.5 prints 48.8% / 59,546 | AGREES | quote agrees; my raw runs WITHOUT the sandwich give 48.8% on 59,461 |
| 411 | 1979 | the old G row pooled 300 Mixolydian with 202 Dorian movements | 300 Mixolydian + 202 Dorian movements have final G (plus the motet) | AGREES |  |
| 412 | 1980 | its 21,705 transitions | 21,711 | DIFFERS (MINOR) | 21,610 in the 502 kern movements + 101 in the motet; with the motet's pre-re-read 95 the doc's figure is recovered exactly |
| 413 | 1981 | a bucket is reported at >= 15 distinct works | cannot be checked | NOT RECOMPUTABLE | no CSV carries the Mass a movement belongs to (corpus_overlap.csv covers only the five contested Masses; the file-name number is not a Mass) |
| 414 | 1986 | Dorian 360 movements | 360 | AGREES | mode per file from skeleton_entries.csv |
| 415 | 1986 | Dorian 53 works | cannot be checked | NOT RECOMPUTABLE | Mass identity is not in the CSVs |
| 416 | 1986 | Dorian n = 14,405 | 14,405 | AGREES | augmented triads admitted, as in the pooled figure |
| 417 | 1986 | Dorian 5th-class 47.2% | 47.2 | AGREES |  |
| 418 | 1986 | Dorian step 23.9% | 23.9 | AGREES |  |
| 419 | 1986 | Dorian 3rd-class 27.3% | 27.3 | AGREES |  |
| 420 | 1986 | Dorian tritone 1.4% | 1.4 | AGREES |  |
| 421 | 1987 | Mixolydian 346 movements | 346 | AGREES | mode per file from skeleton_entries.csv |
| 422 | 1987 | Mixolydian 56 works | cannot be checked | NOT RECOMPUTABLE | Mass identity is not in the CSVs |
| 423 | 1987 | Mixolydian n = 13,729 | 13,729 | AGREES | augmented triads admitted, as in the pooled figure |
| 424 | 1987 | Mixolydian 5th-class 47.5% | 47.5 | AGREES |  |
| 425 | 1987 | Mixolydian step 24.4% | 24.4 | AGREES |  |
| 426 | 1987 | Mixolydian 3rd-class 26.9% | 26.9 | AGREES |  |
| 427 | 1987 | Mixolydian tritone 1.1% | 1.1 | AGREES |  |
| 428 | 1988 | Aeolian 223 movements | 223 | AGREES | mode per file from skeleton_entries.csv |
| 429 | 1988 | Aeolian 54 works | cannot be checked | NOT RECOMPUTABLE | Mass identity is not in the CSVs |
| 430 | 1988 | Aeolian n = 9,327 | 9,327 | AGREES | augmented triads admitted, as in the pooled figure |
| 431 | 1988 | Aeolian 5th-class 45.2% | 45.2 | AGREES |  |
| 432 | 1988 | Aeolian step 24.5% | 24.5 | AGREES |  |
| 433 | 1988 | Aeolian 3rd-class 28.7% | 28.7 | AGREES |  |
| 434 | 1988 | Aeolian tritone 1.4% | 1.4 | AGREES |  |
| 435 | 1989 | Lydian 174 movements | 174 | AGREES | mode per file from skeleton_entries.csv |
| 436 | 1989 | Lydian 25 works | cannot be checked | NOT RECOMPUTABLE | Mass identity is not in the CSVs |
| 437 | 1989 | Lydian n = 6,831 | 6,831 | AGREES | augmented triads admitted, as in the pooled figure |
| 438 | 1989 | Lydian 5th-class 44.2% | 44.2 | AGREES |  |
| 439 | 1989 | Lydian step 25.3% | 25.3 | AGREES |  |
| 440 | 1989 | Lydian 3rd-class 29.6% | 29.6 | AGREES |  |
| 441 | 1989 | Lydian tritone 0.8% | 0.8 | AGREES |  |
| 442 | 1990 | Ionian 94 movements | 94 | AGREES | mode per file from skeleton_entries.csv |
| 443 | 1990 | Ionian 28 works | cannot be checked | NOT RECOMPUTABLE | Mass identity is not in the CSVs |
| 444 | 1990 | Ionian n = 4,483 | 4,483 | AGREES | augmented triads admitted, as in the pooled figure |
| 445 | 1990 | Ionian 5th-class 46.6% | 46.6 | AGREES |  |
| 446 | 1990 | Ionian step 24.6% | 24.6 | AGREES |  |
| 447 | 1990 | Ionian 3rd-class 27.7% | 27.7 | AGREES |  |
| 448 | 1990 | Ionian tritone 1.2% | 1.2 | AGREES |  |
| 449 | 1991 | Phrygian 117 movements | 117 | AGREES | mode per file from skeleton_entries.csv |
| 450 | 1991 | Phrygian 16 works | cannot be checked | NOT RECOMPUTABLE | Mass identity is not in the CSVs |
| 451 | 1991 | Phrygian n = 4,343 | 4,343 | AGREES | augmented triads admitted, as in the pooled figure |
| 452 | 1991 | Phrygian 5th-class 42.8% | 42.8 | AGREES |  |
| 453 | 1991 | Phrygian step 26.8% | 26.8 | AGREES |  |
| 454 | 1991 | Phrygian 3rd-class 29.2% | 29.2 | AGREES |  |
| 455 | 1991 | Phrygian tritone 1% | 1 | AGREES |  |
| 456 | 1993 | unclassified 4 movements | 4 | AGREES |  |
| 457 | 1993 | unclassified 3 works | cannot be checked | NOT RECOMPUTABLE |  |
| 458 | 1993 | unclassified 120 transitions | 120 | AGREES |  |
| 459 | 1994 | the movement with no key signature: 95 transitions | 101 | DIFFERS (MINOR) | the MIDI motet, re-read in original values on 2026-10-24 (brief: data vintage); the pre-re-read 95 reconciles the pooled 53,333 and the G-row 21,705 exactly |
| 460 | 1996 | spread 4.7 points | 4.7 | AGREES | 47.5 - 42.8 |
| 461 | 1997 | standard errors 1.1 (Dorian, Mixolydian) and 1.9 (Phrygian) | section 6.2 prints 49.4% +/-1.1 and 45.7% +/-1.9 | AGREES | quote agrees |
| 462 | 1998 | about two standard errors apart | 4.7 / sqrt(1.1^2 + 1.9^2) = 2.1 | AGREES |  |
| 463 | 1999 | 20.7-point family split | 71.2 - 50.5 = 20.7 (section 6.2 / section 10 item 21) | AGREES | quote agrees |
| 464 | 2005 | the raw-slice table (no removal, no sandwich) | the published raw table is reproduced exactly (218,924 transitions, all nine row totals, 1,152 cells) only when the sandwich collapse IS applied; with no removal and no sandwich the stream has 267,289 runs and 266,104 transitions | DIFFERS (MATERIAL) | the description of the bound is wrong: it isolates the ornament removal only, not both filters |
| 465 | 2008 | the raw reading has 7% more runs | 220,109 / 205,432 = 1.071 for the table as published; 1.30 for a true no-sandwich raw | AGREES | true of the table, not of the reading the words describe |
| 466 | 2008 | sends 23.6% of major-triad transitions to other | 23.6 | AGREES | other measured against the RAW table's own eight commonest classes (4/2 set in, unison out); against the canonical eight it is 24.4% |
| 467 | 2009 | against the canonical 16.7% | 16.7 | AGREES |  |
| 468 | 2009 | promotes the 4/2 set into the eight commonest classes, where canonically it is not | raw: 4/2 set 8th (5,342) above unison (4,713); canonical: 9th (4,055) below unison (7,668) | AGREES |  |
| 469 | 2012 | 260 diminished-triad runs dissolved | 260 | AGREES | raw runs of one diminished set with no run of that set surviving the removal anywhere in their span |
| 470 | 2012 | of 6,417 diminished-triad runs | 6,417 | AGREES | maximal chains of contiguous slices with the same diminished pitch-class set; equals section 14 |
| 471 | 2013 | 4.1% | 4.05 | AGREES |  |
| 472 | 2030 | start-tick binning left the arrival cell holding 0.3% | 0.31 | AGREES | binning each slice by the cell its start tick falls in |
| 473 | 2031 | instead of 3.6% | 3.55 | AGREES | overlap weighting |
| 474 | 2032 | the sampled timeline agrees to a tenth of a point | cannot be checked | NOT RECOMPUTABLE | an internal cross-check of the analyzer; nothing in the CSVs carries it |

## Verdict counts

AGREES 419 · DIFFERS 25 (1 MATERIAL, 24 MINOR) · DEFINITION-DEPENDENT 21 · NOT RECOMPUTABLE 9 — 474 rows.

## Findings

1. **(line 2005, DIFFERS, MATERIAL) The "raw" bound has the sandwich collapse applied.** The document says the
   raw table is "no removal, no sandwich", and the spec asked for exactly that. But the raw table in
   `sonority_transitions.csv` — and the §15.6 figures 220,101 runs, 218,917 transitions and n = 52,259 — is
   reproduced exactly (all nine row totals, the grand total 218,924, 1,152 cells) only when the A–X–A collapse
   is applied to the unfiltered slice stream (23,590 collapses). With neither filter the stream has 267,289
   runs and 266,104 transitions: 30% more than the canonical reading, not the 7% the text quotes. So the bound
   shows what the ornament removal costs and nothing about what the sandwich costs. The reader is told
   otherwise.

2. **(lines 1873–1882 and 1889–1893, DEFINITION-DEPENDENT) The §15.4 struck and one-voice columns are
   time-weighted, under a header that says "events".** The shares are the part of each figure's sounding
   time that lies in slices begun by two or more attacks (or by one), not the part of its events. Counted by
   events the figures move by 4 to 13 points: 3,7,10 struck 58.7% becomes 45.9%, 4,7,11 56.4% becomes 44.5%,
   5,7 87.7% becomes 81.2%, 2,7 15.5% becomes 12.1%, 4,5,7 9.7% becomes 8.2%. The two-kinds split survives
   either way. §15.1 says "struck 87.7% of the time" and is right; §15.4 should say the same.

3. **(line 1884, DIFFERS, MINOR) "Not one non-triadic figure in the corpus is ever formed by a release
   alone" has a counterexample.** Two of the 73,959 dissonant slices begin with a release and no attack. One
   is harmless (Kyrie 65, bar 50: a doubled D drops out and the 5/4 figure stands as it was). The other is
   real: Agnus I of Mass 73, bar 28, where two voices release out of an F–C–F–A–G set and leave F3–A4–G5, the
   dissonant figure 2,4 made by release alone. The census file itself lists 2,4 with a held share of 0.22%.
   "0.0% for every row" of the §15.4 table is true at the printed precision; "not one in the corpus" is not.

4. **(line 1905, DEFINITION-DEPENDENT) "Stands at a phrase opening 444 times" needs the voice named.** The 444
   are onsets at which some voice attacking at that instant is beginning a phrase (its first note after a
   rest); that reading reproduces the file's flag on all 22,996 rows. If the seventh-forming voice itself
   must be the one beginning a phrase, the count is 9. The spec's question was whether a seventh sonority
   stands at a phrase opening; the sentence should say whose phrase.

5. **(lines 1937, 1940, 1942, 1949–1956, 1968–1969, 1980, 1994 — fifteen counts, DIFFERS, MINOR) §15.6's
   counts are the 2026-08-16 values and were not re-quoted after the 2026-10-24 re-run.** Runs 205,424 →
   205,432; transitions 204,252 → 204,259; raw 220,101 → 220,109 and 218,917 → 218,924; general-pause
   crossings 147 → 146; collapses 21,706 → 21,696 (my count); the matrix row totals 53,872 → 53,877, 41,790 →
   41,793, 20,588 → 20,589, 18,982 → 18,983, 7,670 → 7,668; root-motion n 53,333 → 53,339 and the raw
   52,259 → 52,265; the old G row 21,705 → 21,711; the motet 95 → 101. Every one is the motet, whose own
   triad-to-triad count moved from 95 to 101 — the +6 that reappears in each pooled total. No share moves.

6. **(lines 1777, 1778, 1782, 1783, 1786, DIFFERS, MINOR) Five slice counts in the §15.1 table are stale by 1
   or 2 against `sonority_census.csv`:** 16,426 → 16,425; 16,574 → 16,572; 11,703 → 11,701; 5,770 → 5,768;
   4,363 → 4,361. Same cause. (§6.1's unison row, 5,770, carries the same staleness.)

7. **(line 1933, DIFFERS, MINOR, and a contradiction inside the document) The removal table disagrees with
   §4.0.1 on two counts.** §15.6 prints passing 32,023 and a total of 42,588; the file has 32,025 and 42,590,
   and §4.0.1 prints 32,025. The other way round, §15.6 prints escape 1,502 (the file's figure) while §4.0.1
   prints 1,501. Each section is stale on one number. "Tones" is the right word: each event is one distinct
   note, matched one to one.

8. **(lines 1968–1970, note on definition) "Complete triads" in the root-motion count include the augmented
   triad.** The printed n = 53,333 and the by-mode n's (14,405, 13,729, 9,327, 6,831, 4,483, 4,343) are
   recovered only when augmented triads are admitted (144 of the pairs involve one); without them n is
   53,195 and the fifth-class share is 46.2% instead of 46.1%. The document does not say they count, nor how a
   rootless chord is given a root. Also, "Raw slices, n = 52,259" are raw runs (with the sandwich), not
   slices.

9. **(lines 1981–1993, NOT RECOMPUTABLE) The "works" column and the 15-work floor cannot be checked from the
   CSVs.** Nothing in Results carries the Mass a movement belongs to: `corpus_overlap.csv` covers only the
   five contested Masses, and the number in a kern file name is not a Mass (number 15 carries nine Credos and
   nine Glorias). Seven numbers (53 / 56 / 54 / 25 / 28 / 16 / 3) rest on that column.

10. **(line 1830, DIFFERS, MINOR) "69.5% (minor)" is a sum of rounded cells.** 28.3 + 18.4 + 22.8 = 69.5, but
    the exact share of minor-triad time on degrees 0, 5 and 7 is 69.39%, 0.11 away. The neighbouring sums —
    68.6% (exact 68.68), 65.9% (exact 65.84), 1.58% (exact 1.59) — are the same habit inside tolerance.

11. **(lines 1820–1827, defect in passing) The §15.2 table silently omits degrees 1, 6 and 11.** The omitted
    mass is 1.3% of major-triad time (degree 1), 2.2% of 7/3 time (degree 11) and 0.7% of bare-fifth time, so
    the printed rows do not sum to 100 and nothing says why.

12. **(line 1854, defect in passing) "After the last arrival 9.3%" includes the 43 movements that have no
    arrival at all** (0.80% of corpus time), which §13.1 says are excluded. The station CSV files them under
    after-last-arrival, so the table is self-consistent; the text does not say so.

13. **(line 1858, in passing) "Twentyfold" is loose.** 13.3 against 0.6 is 22× on the printed figures and 23×
    on the exact ones (13.40 / 0.58). Understated rather than wrong.

14. **(line 2008, note on definition) "23.6% to other against the canonical 16.7%" compares two different
    column sets.** The 23.6% is measured against the raw table's own eight commonest classes (4/2 set in,
    unison out); against the same eight classes the canonical table uses, the raw major-triad row sends 24.4%
    to "other".

15. **Confirmed in full, for the record:** the §15.1 caption now matches its table (exactly 17 figures hold at
    least 0.7%, 87.66% between them; 39 hold 0.10–0.7%, 9.53%; 192 below 0.10%, 2.81%); the station table is
    binned by overlap, not by start tick (my overlap computation equals `sonority_census_by_station.csv` to
    the tick on all 911 rows, and start-tick binning gives the 0.31% arrival cell that §15.8 names as the old
    defect); the bass-degree table equals its file on all 1,288 rows; the canonical transition matrix equals
    its file in every named cell; every share in the by-mode table is exact; the 260 of 6,417 dissolved
    diminished-triad runs, the 5.53% → 3.79% seventh share and the 22,996 / 10,102 / 444 / 0 seventh counts
    all reproduce.

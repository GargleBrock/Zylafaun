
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

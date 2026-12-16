# Independent audit, round 2 — verifier `sonority-vocabulary` (2026-10-24)

Adversarial verification of the fifteen findings in `round1/sonority-vocabulary.md` against
`Design, etc/PALESTRINA_CORPUS_HEURISTICS.md` §15 (lines 1736–2035), with §4.0.1 for finding 7 and
§13.1 for finding 12. Every figure below was recomputed from the raw CSVs in
`Tools/PalestrinaCorpus/Results/` with my own Perl, written from the document's words and the CSV
columns; the round-1 auditor's scripts and derived files were not opened.

## Files used

`slices.csv` (297,556 rows), `notes.csv` (670,523), `dissonance_events.csv` (223,184), `cadences.csv`
(71,251), `phrases.csv` (45,719), `skeleton_entries.csv` (mode per movement), `outer_motion_events.csv`
(Mass per movement, see finding 9), `corpus_overlap.csv`, and the five pre-aggregated files
`sonority_census.csv`, `sonority_census_by_bass_degree.csv`, `sonority_census_by_station.csv`,
`sonority_transitions.csv`, `seventh_onsets.csv`.

## Scripts (all in `Tools/PalestrinaCorpus/IndependentAudit/round2/sonority-vocabulary/`)

| script | what it does | output |
|---|---|---|
| `explore.pl` | file layout and vocabularies: contiguity by movement, pitch-name alphabet, `Pcs` format, cadence flags, dissonance kinds, transition-file totals | (stdout) |
| `census.pl` | §15.1 / §15.4 from `slices.csv`: figure per slice, three weightings of struck / one-voice / held, held-entry slices, census bands; compares with `sonority_census.csv` | `census_out.txt` |
| `bassdeg.pl` | §15.2 from `slices.csv` + finals from `cadences.csv`; all twelve degrees; compares all 1,288 rows of the bass-degree file | `bassdeg_out.txt` |
| `station.pl` | §15.3 from `slices.csv` + arrivals from `cadences.csv`; overlap weighting and two start-tick conventions; the no-arrival movements; compares all 911 rows of the station file | `station_out.txt` |
| `transitions.pl` | §15.6 / §15.7: run streams in four variants (raw, raw + sandwich, removal only, removal + sandwich) with three sandwich algorithms; cell-by-cell comparison with both readings of `sonority_transitions.csv`; root motion with and without augmented triads; by mode; the "other" column under two column sets | `transitions_out.txt` |
| `sevenths.pl` | §15.5 phrase-opening count under four readings, against `seventh_onsets.csv` and `phrases.csv` | `sevenths_out.txt` |
| `works.pl`, `works2.pl` | finding 9: whether any CSV carries a movement's Mass, and the works-per-mode count | `works_out.txt`, `works2_out.txt` |

Definitions I used, stated once: a **figure** is the sorted distinct nonzero values of (pitch − lowest
sounding pitch) mod 12 in a slice; the lowest pitch comes from the `Pitches` column (my pitch-class set
agreed with the `Pcs` column on all 297,556 slices). A **run** is a maximal stretch of consecutive slices
with one pitch-class set; a gap with nothing sounding is a **general pause** node that breaks runs, is
never collapsed and never serves as the middle of a sandwich. **Sandwich**: A–X–A with X sounding and
≤ 384 ticks and equal flanks becomes one A; I tried three algorithms (single pass; left-to-right with
re-check; repeat to a fixed point) and report which one the file uses. **Set class** = the most compact
rotation of the pitch-class set written from 0 (major and minor triads distinct). **Arrival** = a
`cadences.csv` row with `Susp ≠ None` and `Evaded = False`. **Final** = (`Pc` − `DegreeRelFinal`) mod 12,
constant within every movement; the three movements without cadence rows take the lowest pitch class of
their last slice.

---

## Finding 1 — the "raw" transition table has the sandwich collapse applied (document line 2005)

**Restatement.** The document says the raw-slice table published beside the canonical one is "no
removal, no sandwich"; the auditor says it is reproduced only WITH the sandwich collapse applied.

**Recomputation.** From `slices.csv`, run and transition counts of the unfiltered stream in three
variants, and the canonical stream rebuilt from `notes.csv` minus the 42,590 ornament notes (one note
per `dissonance_events.csv` row of kind passing, neighbor, cambiata, escape or anticipation, matched by
movement, rank, onset tick and pitch, one to one):

| variant | runs | general pauses | transitions | collapses |
|---|---|---|---|---|
| raw, no filter at all | 267,289 | 134 | 266,104 | — |
| raw + sandwich, fixed point | **220,109** | 134 | **218,924** | 23,590 |
| raw + sandwich, left-to-right with re-check | 220,131 | 134 | 218,946 | 23,579 |
| raw + sandwich, single pass | 227,177 | 134 | 225,992 | 20,056 |
| removal only | 248,824 | 146 | 247,651 | — |
| removal + sandwich, fixed point (canonical) | **205,432** | 146 | **204,259** | 21,696 |
| removal + sandwich, left-to-right | 205,452 | 146 | 204,279 | 21,686 |
| removal + sandwich, single pass | 211,204 | 146 | 210,031 | 18,810 |

The file's raw reading totals 218,924 transitions with 134 general-pause crossings; the file's
canonical reading totals 204,259 with 146. The fixed-point sandwich reproduces both to the count. Cell
by cell, the raw + sandwich stream matches the file's raw table on 1,152 of 1,178 cells and 78 of 80
row totals; the 26 remaining cells and 2 rows are the same two rare five-note sets written as a
different rotation (my "0,1,3,7,8" is the file's "0,1,5,6,8", my "0,1,5,7,8" its "0,2,3,7,8", with
identical counts), so the match is complete. The unfiltered stream matches only 795 cells and 12 rows.
The stream rebuilt from `notes.csv` with no removal gives the same 267,289 / 266,104 as `slices.csv`, so
the no-filter count is not an artefact of my slice handling. The document's own raw figures 220,101 and
218,917 are the sandwich-applied counts (stale by 8 and 7, see finding 5). Raw-to-canonical run ratio:
1.071 with the sandwich, 1.301 without — the document's "7% more runs" is true of the table as
published and false of the reading its words describe.

**Verdict: CONFIRMED.** The file's raw table is the slice stream with the sandwich collapse applied
and no ornament removal; no reading of "no sandwich" produces it.

**Severity: MATERIAL — agree.** A reader is told the bound isolates both filters when it isolates only
the ornament removal; the sandwich's own cost (47,000 runs, 30% of the canonical count) is invisible.

**Plainly:** the table labelled "no removal, no sandwich" does have the sandwich; if you take it away
the stream has 267,289 runs, not 220,101.

---

## Finding 2 — §15.4's struck and one-voice columns are time-weighted under an "events" header (lines 1873–1882, 1889–1893)

**Restatement.** The table's count column is headed "events" and its share columns are "struck (≥2
attack)" and "one voice moves"; the auditor says the shares are shares of each figure's sounding time,
not of its events.

**Recomputation.** Three weightings for the eight figures (struck = `Attacks` ≥ 2; one voice = 1):

| figure | slices | struck: of ticks | of slices | of figure-runs | one voice: of ticks | of slices | of runs |
|---|---|---|---|---|---|---|---|
| 5,7 | 14,475 | **87.73** | 81.19 | 81.67 | **12.26** | 18.80 | 18.33 |
| 3,10 | 3,530 | **87.62** | 81.44 | 81.75 | **12.38** | 18.56 | 18.25 |
| 2,7 | 5,236 | **15.51** | 12.13 | 12.15 | **84.49** | 87.87 | 87.85 |
| 3,7,10 | 2,087 | **58.70** | 45.86 | 45.63 | **41.30** | 54.14 | 54.37 |
| 4,7,11 | 1,982 | **56.43** | 44.50 | 44.55 | **43.57** | 55.50 | 55.45 |
| 2,4,7 | 2,297 | 23.56 | 21.16 | 21.16 | 76.44 | 78.84 | 78.84 |
| 3,5 | 2,181 | 27.60 | 25.63 | 25.60 | 72.40 | 74.37 | 74.40 |
| 4,5,7 | 1,794 | 9.66 | 8.19 | 8.19 | 90.34 | 91.81 | 91.81 |

The printed shares are the tick-weighted ones in every row (and equal `sonority_census.csv`'s
`StruckShare` / `OneVoiceShare`, which I reproduce on all 248 rows). I tried a second event reading the
auditor did not — one event per figure-run, judged by its first slice — and it lands beside the
slice-count reading, nowhere near the printed values. No reading of "events" rescues the header.

**Verdict: CONFIRMED.** Severity: **MINOR** (the auditor filed it as definition-dependent; I agree it
changes no conclusion — the two-kinds split and the ranking survive under either weighting, though
3,7,10 drops from 58.7% struck to 45.9%, below half). §15.1 says "87.7% of the time" and is right; §15.4
should say the same.

**Plainly:** the percentages are shares of how long each chord sounds, not of how many times it
occurs; the header says the opposite.

---

## Finding 3 — "not one non-triadic figure is ever formed by a release alone" has a counterexample (line 1884)

**Restatement.** The document says no non-triadic figure is ever entered by a release (held column
0.0% in every row); the auditor found two dissonant slices that begin with no attack.

**Recomputation.** 1,047 slices in the corpus begin with `Attacks = 0`: 618 of class T, 203
D-imperfect, 128 U, 96 D-open, and exactly **2 of class X** (the 73,959 slices the §15.4 figures belong
to), none of class D-dissonant. The two are the ones the auditor named: Kyrie 65, bar 50, beat 5 — the
figure 5,7 [D3 D4 G4 A4 D5] follows 5,7 [D3 D4 D4 G4 A4 D5], a doubled D4 leaving, the figure unchanged;
and Agnus I of Mass 73, bar 28, beat 5 — the figure 2,4 [F3 A4 G5] follows 2,4,7 [F3 C4 F4 A4 G5], two
voices releasing. The census file lists 2,4 with `HeldShare` 0.22 (one held slice of 908). For the
eight printed rows the held share is 0.000–0.007%, so "0.0% for every row" holds at the printed
precision. In passing: 16 held-entry slices carry a fourth above the lowest voice (the 6/4 figures 5,8
and 5,9 and the bare 4th, 5) — consonant classes under §6.1, so outside the sentence's scope, but
§15.0's own rule calls the fourth above the bass dissonant.

**A reading under which the document is right:** if "formed by a release" means "the dissonance was
created by a release", neither case qualifies — in Agnus I 73 the G against F already sounded in the
2,4,7; the release only removed consonant tones. But the sentence says "figure", and the figure 2,4 was
indeed formed by release alone.

**Verdict: CONFIRMED.** Severity: **MINOR — agree.** One slice in 73,959; the table's 0.0% stands.

**Plainly:** there is one place in the corpus where a dissonant chord shape appears because two voices
stopped, not because any voice moved; the sentence says there is none.

---

## Finding 4 — "stands at a phrase opening 444 times" needs the voice named (line 1905)

**Restatement.** The document counts 444 seventh onsets at a phrase opening; the auditor says the
count depends on whose phrase, and is 9 if the seventh-forming voice must begin a phrase.

**Recomputation.** Phrase starts from `phrases.csv` (movement, rank, start tick) and, as a second
source, from `PhraseIndex` changes in `notes.csv`; the two agree exactly. Of the 22,996 onsets in
`seventh_onsets.csv`:

| reading | count |
|---|---|
| some voice attacking at the onset begins a phrase there | **444** (equals the file's `PhraseOpening` flag on all 22,996 rows) |
| the seventh-forming voice (10 or 11 semitones above the lowest pitch) attacks and begins a phrase | **9** |
| the lowest voice attacks and begins a phrase | 8 |
| every voice attacking at the onset begins a phrase | 1 |

**Verdict: UNDECIDED** (definition-dependent, as the auditor said). The document does not say whose
phrase; the spec asked whether "a seventh simultaneity ever stands at a phrase opening", which either
reading answers. Severity: **MINOR** — the printed 1.9% and the 0.04% of the strict reading both say
"rarely", and the section's conclusion rests on the movement-opening count (0), which is exact.

**Plainly:** 444 is how often any voice starts a new phrase at the moment a seventh sounds; only 9
times is it the voice making the seventh that starts a phrase — the sentence should say which it means.

---

## Finding 5 — fifteen §15.6 counts are the pre-2026-10-24 values (lines 1937, 1940, 1942, 1949–1956, 1968–1969, 1980, 1994)

**Restatement.** The auditor says every count in §15.6 is the 2026-08-16 value and the differences
against today's file are all the motet, re-read in original values on 2026-10-24.

**Recomputation** (fixed-point sandwich, which is the file's construction):

| count | document | file | mine | of which motet today |
|---|---|---|---|---|
| canonical runs | 205,424 | — | 205,432 | 402 |
| canonical transitions | 204,252 | 204,259 | 204,259 | 402 |
| general-pause crossings | 147 | 146 | 146 | 1 |
| sandwich collapses | 21,706 | — | 21,696 | — |
| raw runs / transitions | 220,101 / 218,917 | — / 218,924 | 220,109 / 218,924 | 418 / 418 |
| major-triad row n | 53,872 | 53,877 | 53,877 | |
| minor-triad row n | 41,790 | 41,793 | 41,793 | |
| 3rd/6th major row n | 20,588 | 20,589 | 20,589 | |
| 3rd/6th minor row n | 18,982 | 18,983 | 18,983 | |
| unison row n | 7,670 | 7,668 | 7,668 | |
| root-motion n (canonical) | 53,333 | — | 53,339 | 101 |
| root-motion n (raw) | 52,259 | — | 52,265 | |
| old G row | 21,705 | — | 21,711 | 101 |
| the motet | 95 | — | 101 | 101 |

**The motet test, two ways that the document itself makes possible.** The document prints the
motet's own root-motion count as 95. Today the kern movements alone give 53,238 triad-to-triad pairs
and the motet 101; 53,238 + 95 = **53,333**, the document's pooled n, exactly. The G-final kern
movements give 21,610; 21,610 + 95 = **21,705**, the document's old G row, exactly. The by-mode n's
(14,405 / 13,729 / 9,327 / 6,831 / 4,483 / 4,343), from which the motet is excluded as "unknown",
reproduce today's file exactly — the one table the motet cannot touch is the one table that is not
stale. The run and transition differences are also consistent with one movement: today's motet has
402 runs, 1 pause and 402 transitions; the document's totals imply it had 394 runs, 2 pauses and 395
transitions (394 − 1 + 2 = 395). No share in the matrix or the by-mode table moves at the printed
precision.

**Verdict: CONFIRMED.** Severity: **MINOR — agree.** Every difference is 1 to 10 in counts of tens of
thousands and no share moves.

**Plainly:** fifteen counts in this section were not re-quoted after the motet was re-read on
2026-10-24; the differences are all that one movement, and no percentage changes.

---

## Finding 6 — five §15.1 slice counts are stale by 1 or 2 (lines 1777, 1778, 1782, 1783, 1786)

**Recomputation.** From `slices.csv`: figure 4 — 16,425 (document 16,426); 3 — 16,572 (16,574); 7 —
11,701 (11,703); (none) — 5,768 (5,770); 8 — 4,361 (4,363). The census file agrees with my count on
all 248 rows (slices, ticks and shares). The shares agree with the document to four decimals, so the
ticks are unchanged and only the slicing of one movement moved; the motet holds 49 / 35 / 27 / 5 / 14
slices of these five figures today, and a re-read in original values (fewer, longer notes) losing one
or two slices per figure is exactly the pattern. No other reading of "slices" gives the document's
counts.

**Verdict: CONFIRMED.** Severity: **MINOR — agree.**

**Plainly:** five slice counts are one or two higher than the data; the percentages beside them are
right.

---

## Finding 7 — the removal table disagrees with §4.0.1 on two counts (line 1933 against line 535/540)

**Recomputation.** `dissonance_events.csv` by kind: passing **32,025**, neighbor 7,944, escape
**1,502**, cambiata 659, anticipation 460, total **42,590**; 42,590 distinct (movement, rank, tick,
pitch) keys, so each event is one note and "tones" is the right word. §15.6 prints passing 32,023 and
total 42,588 (stale by 2) with escape 1,502 (right); §4.0.1 prints passing 32,025 (right) with escape
1,501 (stale by 1). In passing, outside my scope: §4.0.1's other-struck 1,543 is 1,542 in the file.

**Verdict: CONFIRMED.** Severity: **MINOR — agree.** The two sections should quote the same five
numbers; today neither matches the file on all five.

**Plainly:** two sections of the document print the same table with different numbers in two cells;
the data agree with each section on one of them.

---

## Finding 8 — "complete triads" include the augmented triad; "raw slices" are runs (lines 1968–1970)

**Recomputation** (canonical stream, fixed-point sandwich). Adjacent triad-run pairs: **53,339** with
augmented triads admitted (144 pairs involve one), **53,195** without. Fifth-class share: 46.15% with
the augmented triad's root taken as its lowest pitch-class number (→ 46.1, the printed figure); 46.17%
with its root taken as the bass (→ 46.2); 46.24% without augmented triads (→ 46.2). The by-mode n's
reproduce only with augmented triads admitted (Dorian 14,405 against 14,344 without; Mixolydian
13,729 / 13,713; Aeolian 9,327 / 9,276; Lydian 6,831 / 6,831; Ionian 4,483 / 4,480; Phrygian 4,343 /
4,330). "Raw slices, n = 52,259": in the raw slice stream, adjacent complete-triad SLICE pairs number
84,676 (all), 59,617 (different pitch-class set) and 59,546 (different root — exactly §6.5's figure,
which settles what §6.5 counts); the raw RUN stream with the sandwich gives 52,265 (52,259 + the
motet's 6). So the unit is runs, as the auditor says.

**A reading under which the document is right:** the augmented triad is a complete triad in the
textbook sense (three pitch classes stacked in thirds), so admitting it needs no apology; what the
document does not say is how it gives a rootless chord a root, and the printed 46.1% depends on that
choice (46.2% under the other two conventions).

**Verdict: CONFIRMED** (as the auditor filed it: a note on definition, plus the "slices" mislabel).
Severity: **MINOR.** The fifth-class share moves 0.1 point; the mislabel is one word.

**Plainly:** the count includes 144 pairs with an augmented chord, which the text does not mention,
and "raw slices" should read "raw runs".

---

## Finding 9 — the "works" column and the 15-work floor cannot be checked (lines 1981–1993)

**Restatement.** The auditor says nothing in Results carries the Mass a movement belongs to, so the
seven work counts (53 / 56 / 54 / 25 / 28 / 16 / 3) are not recomputable.

**Recomputation.** `outer_motion_events.csv` in Results has a `Mass` column beside `File`. It maps
**1,314 of the 1,319 movements** to one of 102 Mass titles ("Missa Papae Marcelli", "Missa Ad fugam",
…; the motet to "Motets"), with no movement given two titles; five movements have no row there
(Benedictus 29a, Credo 15b, Credo 16c, Gloria 90b, Kyrie II 11a). The auditor's observation about the
file-name number is right (number 15 carries nine Glorias and six Credos; 100 of 106 numbers span
several Masses), but the Mass is carried elsewhere. Distinct Masses per mode (mode from
`skeleton_entries.csv`):

| mode | movements | works (mine) | works (document) |
|---|---|---|---|
| Dorian | 360 | **53** | 53 |
| Mixolydian | 346 | **56** | 56 |
| Aeolian | 223 | **54** | 54 |
| Lydian | 174 | **25** | 25 |
| Ionian | 94 | **28** | 28 |
| Phrygian | 117 | **16** | 16 |
| unclassified | 4 | **3** | 3 |

All seven reproduce. The six reported modes hold 16 or more works, the unclassified bucket 3, so the
15-work floor is applied as the text says. The five unmapped movements could only raise a count, and
since every count already equals the document's, they belong to Masses already counted or the document
counted them the same way. The file is dated 2026-09-02, before the re-run; a movement's Mass does not
change with a re-read.

**Verdict: REFUTED.** The works column is recomputable from a CSV in Results and is correct. The
auditor erred in stating that no Results file carries the Mass: `outer_motion_events.csv` does; it is
absent from the brief's header list, which is probably why it was not looked at.

**Plainly:** there is a file in the results folder that names the Mass each movement comes from, and
counting Masses per mode gives exactly the document's numbers.

---

## Finding 10 — "69.5% (minor)" is a sum of rounded cells (line 1830)

**Recomputation.** Minor-triad time on degrees 0, 5 and 7: 10,077,824 of 14,522,656 ticks =
**69.3938%**. The three cells to four decimals are 28.2952, 18.3504 and 22.7482; rounded to one
decimal they are 28.3, 18.4 and **22.7**, summing to 69.4. The document's cell is 22.8 — the file's
two-decimal 22.75 rounded again — and 28.3 + 18.4 + 22.8 = 69.5. So the printed figure carries two
rounding steps and lands 0.11 above the exact value; the cell 22.8 is itself 0.05 high (within
tolerance). The major-triad figure 68.6% is exact 68.68 (→ 68.7), inside tolerance. Excluding the three
movements whose final had to be taken from their last slice changes the minor figure to 69.39 — the
same. My bass-degree ticks equal the file on all 1,288 rows.

**Verdict: CONFIRMED.** Severity: **MINOR — agree.** Nothing a reader concludes changes.

**Plainly:** the 69.5 was made by adding three already-rounded numbers, one of them rounded twice;
the exact value is 69.4.

---

## Finding 11 — the §15.2 table silently omits degrees 1, 6 and 11 (lines 1820–1827)

**Recomputation.** Share of each figure's time on the three omitted degrees (1 / 6 / 11): major triad
4,7 — 1.27 / 0.02 / 0.02 (1.31% missing; the nine printed cells sum to 98.69); minor 3,7 — 0.00 / 0.00 /
0.02; 5,7 — 0.00 / 0.00 / 0.02; diminished 6/3 3,9 — 0 / 0 / 0.18; 7/3 3,10 — 0.00 / 0.04 / **2.21**
(2.25% missing; the row sums to 97.75); bare 5th 7 — **0.74** / 0.00 / 0.02 (0.75% missing). The
auditor's 1.3 / 2.2 / 0.7 are these.

**Verdict: CONFIRMED.** Severity: **MINOR — agree.** A caption clause ("degrees 1, 6 and 11, together
under 2.3% of any row, omitted") would settle it.

**Plainly:** three columns are missing from the table and two rows therefore fall noticeably short
of 100.

---

## Finding 12 — "after the last arrival 9.3%" includes the 43 movements with no arrival (line 1854 against §13.1 line 1301)

**Recomputation.** 1,276 movements have at least one arrival (9,806 rows, 9,804 distinct ticks); **43
have none**, and they hold 733,824 ticks = **0.796%** of sounding time. The after-last-arrival cell is
**9.323%** with them filed there (the station file's practice: my overlap computation under that
convention equals the file to the tick on all 911 rows) and 8.527% without them. §13.1's own "9.3% of
movement time" after the last arrival reproduces only with them included, so the two sections are
built the same way and agree; what neither says is that 43 whole movements sit in that cell. §13.1's
word "excluded" refers to the span frame, not to the time total.

**Verdict: CONFIRMED** (a textual omission; the figure is right under the convention both sections
use). Severity: **MINOR — agree.** The fix is one clause in §13.1 or §15.3.

**Plainly:** the 9.3% "after the last cadence" also contains 43 movements that have no cadence at
all; both sections use that number, neither says so.

---

## Finding 13 — "twentyfold" is loose (line 1858)

**Recomputation.** 7/3 (3,10) takes 13.400% of the suspension cell against 0.583% of body time:
**23.0×** exact, 22.2× on the printed 13.3 / 0.6. The 5,7 figure beside it is 45.978 / 3.702 = 12.4×,
printed "twelvefold" — so the section's own style is to name the multiple precisely, and "twentyfold"
understates by a tenth. "Three fifths of the suspension cell" = 59.38%, right.

**Verdict: CONFIRMED** as wording, not as fact. Severity: **MINOR — agree.** An understatement in
the document's favour.

**Plainly:** the concentration is about twenty-three times, and the text says twenty.

---

## Finding 14 — "23.6% to other against the canonical 16.7%" compares two column sets (line 2008)

**Recomputation** from the file's raw and canonical tables (and from my own streams, which give the
same eight commonest classes in each). Canonical eight: major, minor, 3rd/6th major, 3rd/6th minor,
bare 5th, add-2, unison, diminished. Raw eight: the same but the 4/2 set (0,2,5; row total 5,342)
replaces the unison (4,713). Major-triad row of the raw table (n = 57,591): other = **23.63%** against
the raw table's own eight, **24.43%** against the canonical eight; canonical major row (n = 53,877):
16.72%.

**A reading under which the document is right:** the same sentence says the raw reading "promotes
the 4/2 set into the eight commonest classes", so a careful reader is told that the column sets differ;
23.6% is exactly the raw table's "other" column. Like for like, the figure is 24.4%, and the
direction and size of the gap (7–8 points) are the same either way.

**Verdict: CONFIRMED** as a note (the numbers are as the auditor says); as a defect it is weak, since
the basis change is disclosed in the sentence. Severity: **MINOR — agree.**

**Plainly:** the two percentages being compared do not count the same chords as "other"; on the same
basis the raw figure is 24.4%, not 23.6%, and the point the sentence makes still stands.

---

## Finding 15 — confirmed in full, for the record

All reproduce: 248 figures; 17 hold ≥ 0.7% (87.66% together; 17th = bare 4th at 0.7195%, 18th = 3,7,10
at 0.5457%), 39 hold 0.10–0.7% (9.53%), 192 below 0.10% (2.81%); the census file equals my recount on
all 248 rows (slices, ticks, struck / one-voice / held shares); the bass-degree file on all 1,288 rows;
the station file on all 911 rows under overlap weighting; the canonical transition matrix on every
cell once two rare set names are aligned; every by-mode share; the 22,996 / 10,102 / 444 / 0 seventh
counts (the file's `Unprepared` and `MovementOpening` flags and `PhraseOpening` under the any-voice
reading). One detail worth recording: the start-tick binning that §15.8 names as the old defect (an
arrival cell of 0.3%) reproduces — **0.310%** — only under strict bands (a slice beginning exactly one
minim before the arrival falls in the suspension cell); with the boundary assigned the other way the
start-tick arrival cell is 3.407%. The overlap weighting the document uses is indifferent to that
boundary (3.551% either way).

Not in the findings, noted in passing: my median duration (mean of the two middle values) differs from
the census file's `MedDurQuarters` on 15 of 248 figures, all rare ones, by the convention for an even
count; every median printed in §15.1 and §15.4 agrees.

**Verdict: CONFIRMED** (agreement recorded). Severity: none.

---

## Summary

| finding | subject | verdict | severity |
|---|---|---|---|
| 1 | the "raw" transition table has the sandwich collapse applied | CONFIRMED | MATERIAL |
| 2 | §15.4 shares are time-weighted under an "events" header | CONFIRMED | MINOR |
| 3 | one non-triadic figure (2,4, Agnus I of Mass 73, bar 28) is formed by release alone | CONFIRMED | MINOR |
| 4 | "444 at a phrase opening" — whose phrase (444 any voice; 9 the seventh-forming voice) | UNDECIDED | MINOR |
| 5 | fifteen §15.6 counts are pre-re-run; all differences are the motet (53,238 + 95 = 53,333; 21,610 + 95 = 21,705) | CONFIRMED | MINOR |
| 6 | five §15.1 slice counts stale by 1–2 | CONFIRMED | MINOR |
| 7 | removal table against §4.0.1: passing 32,023 / 32,025, escape 1,502 / 1,501, total 42,588 / 42,590 | CONFIRMED | MINOR |
| 8 | augmented triads admitted into "complete triads" (n = 53,339 with, 53,195 without); "raw slices" are runs | CONFIRMED | MINOR |
| 9 | "works" column not recomputable | **REFUTED** — `outer_motion_events.csv` carries the Mass; all seven counts reproduce | none |
| 10 | 69.5% is a sum of rounded cells; exact 69.39 | CONFIRMED | MINOR |
| 11 | §15.2 omits degrees 1, 6, 11 (1.31% of the major-triad row, 2.25% of the 7/3 row) | CONFIRMED | MINOR |
| 12 | "after the last arrival 9.3%" includes the 43 no-arrival movements (0.80%); §13.1's 9.3% does too | CONFIRMED | MINOR |
| 13 | "twentyfold" is 23.0× | CONFIRMED (wording) | MINOR |
| 14 | 23.6% vs 16.7% compares two column sets; like for like 24.4% | CONFIRMED (note; basis disclosed in the sentence) | MINOR |
| 15 | record of agreements | CONFIRMED | none |

Thirteen findings confirmed (one MATERIAL, finding 1), one undecided (finding 4, a definition the
document does not pin down), one refuted (finding 9).

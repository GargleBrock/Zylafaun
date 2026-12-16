# Sonority measurement commission: the ISS-156 vocabulary battery and the transition table, with the ISS-162 / ISS-164 repairs first

**Written 2026-08-16 in the counterpoint thread (Zylafaun-ctp) under the
user's orders of 2026-08-15/16. EXECUTION BELONGS TO THE
PALESTRINA-STATISTICS THREAD** (folder `E:\ZylaphonX\Zylafaun-palestrina`,
branch `wip/palestrina-statistics`) — that tree holds the corpus and the
analyzers. This spec says WHAT to do; the how is that thread's. Results
land as **§15** of `Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` plus CSVs
in `Tools\PalestrinaCorpus\Results\`, and reach the counterpoint tree at
the next merge. Measure only; wire nothing into the engine.

> **EXECUTED IN FULL 2026-08-16, both parts, in this tree.** Part 1: ISS-162 and
> ISS-164 closed and moved to `ISSUES_RESOLVED.md`; every warned section rewritten.
> Part 2: `PALESTRINA_CORPUS_HEURISTICS.md` §15, report §17, and five CSVs —
> `sonority_census.csv`, `sonority_census_by_bass_degree.csv`,
> `sonority_census_by_station.csv`, `sonority_transitions.csv`, `seventh_onsets.csv`.
> Nothing was wired into the engine. Three things the executing thread decided and
> the counterpoint thread should know before reading §15: figures are named by
> **computed figured bass** rather than hand-written labels (248 distinct figures
> occur; hand-naming would mean inventing terms the practice does not use, so the
> exact semitones above the bass are carried alongside every name); the station
> table is **duration-weighted by overlap** rather than by each slice's start tick,
> because start-tick binning put the held cadential resolution in the wrong cell
> (§15.8 item 5); and the "arrival instant" of item (c) is operationalised as §13's
> 0–2 quarter cell, so the two sections share a coordinate.

**Setup.** Use the merged registry corpus — `CorpusLoader.LoadAll` (merged
is the default; the raw loader double-counts the five contested Masses,
ISS-163's second half). Restore sources if absent via
`Corpus\fetch_palestrina_kern.ps1` and
`Corpus\download_palestrina_curated.ps1`, verifying both SHA-256
manifests. The kern licence stands as the user's working position (proceed
as though answered yes; publish nothing on it). Expected scale: 1,319
movements, 297,565 slices. State every duration and threshold in musical
note values per heuristics §1.1 (a minim = 2 quarters = 384 ticks) and
convert to ticks at one place.

## Part 1 — the repairs, before any new measurement (his order: "the issues must be addressed")

**ISS-162 — per-voice rows bucketed by rank and labeled with the MIDI
channel scheme.** Re-bucket per-voice reporting by voice POSITION per
movement — outer-top, internal, outer-bottom — the grouping
`internal-voice-line-battery.ps1` already uses and the issue names as
correct. Relabel every affected row and rewrite the affected sections
(heuristics §3.0 warning, §3.5, `PALESTRINA_ANALYSIS.md` §4 extrema, and
any other row the §3.0 warning covers). The cross-check: the outer-top
rows must reproduce the current rank-0 rows exactly.

**ISS-164 — thresholds written as absolute ticks whose musical meaning
halved.** Restate every analyzer threshold at its documented musical
intention and convert once. Known dead: the tolerant-block bridge (96
ticks — chosen to mean "a passing semiminim does not break a block"; a
semiminim in original values is 192 ticks). Known harmless: the phrase
gap (measured insensitive; leave it). For any threshold whose musical
intention is genuinely a choice rather than a translation — the issue
names the block minimum, a semibreve as it stands where the old
transcription's requirement was a breve — measure BOTH candidates, state
which is taken as canonical and why in the document (the D171 pattern:
settle on evidence, publish the alternative as the bound), and flag it in
the section text for his review.

After both repairs: re-run both analyzers, update every warned section,
quote the corrected tolerant-block figure, and move ISS-162 and ISS-164 to
`ISSUES_RESOLVED.md` in the closing commit.

## Part 2 — the battery and the transition table

Two standing cautions carried out of Part 1: never bucket or label voices
by rank — every "against the lowest voice" statement below means the
lowest SOUNDING voice per slice, determined by pitch; and inherit no tick
constant chosen before the enlargement.

Over the merged slice table:

**(a)** the census of vertical sonorities by interval-class content
against the lowest voice — complete triads, incomplete triads (bare
fifths, thirds, sixths), and every non-triadic simultaneity class that
actually occurs, each with its share of sounding time. This refines
§6.1's five-class inventory; report the aggregation of these classes back
onto §6.1's rows as the consistency check.

**(b)** each class conditioned on the scale degree of the lowest voice
relative to the movement's final.

**(c)** each class conditioned on formal station, aligned with §13's four
positional regimes: movement opening (before the first cadence arrival),
then per inter-cadence cell — body (8+ quarters from the arrival),
approach (4–8), suspension zone (2–4), and the arrival instant itself.

**(d)** for every non-triadic class: struck (two or more voices attack
it) or arrived at by one voice moving, and its duration distribution, in
musical values.

**(e)** specifically: does a major-seventh or minor-seventh simultaneity
ever stand at a phrase or movement OPENING, and if any seventh-containing
sonority is ever struck with no preparation, list every occurrence with
movement and tick.

**(f) the sequence of sonorities — the transition table, under the
canonical reading he ruled 2026-08-16.** Construction, in order:

1. **Ornament removal.** Before computing a slice's pitch content, delete
   tones the §4 dissonance grammar classifies as moving-voice ornaments —
   passing, neighbor, cambiata, escape, anticipation. **Suspensions are
   NOT ornaments**: the suspended tone stays in the sonority. Report
   removal counts per device class.
2. **Run construction.** Collapse contiguous slices into runs by exact
   pitch-class content, **inversions and re-voicings equal** (his ruling:
   the same pitch classes over any bass are one sonority; a re-spacing is
   no transition). Note the deliberate asymmetry with (a): the census
   stays bass-relative because the idiom-context design needs
   bass-relative facts; the transition table merges inversions by his
   ruling.
3. **Sandwich collapse.** After removal, collapse A–X–A to one A run
   where the flanking runs have identical pitch-class content and X lasts
   **one minim or less**. Report the number of collapses.
4. **Counting.** One transition per adjacent run pair within one
   movement; never across movement boundaries; where all voices rest
   between runs, count into and out of a "general pause" class rather
   than joining across the silence. Event-counted, not time-weighted.
5. **Reporting.** For each class in the (a) census: the distribution of
   classes immediately preceding it and immediately following it (one
   matrix read both ways, rows and columns normalized, raw counts
   carried). For triad-to-triad transitions, the root-motion breakdown,
   reported against §6.5's coarse figures (5th-class 48.8% on 59,546
   events) as the cross-check. Report **pooled and split by movement
   final** where cell counts stay meaningful (§6.2: quality is a function
   of the mode — pooling hides mode structure); state which finals were
   reportable.
6. **The bound.** Publish the raw-slice transition table (no removal, no
   sandwich) beside the canonical one — the §13.1.1 pattern: where the
   two disagree is where the ornament tissue lives. Also report how many
   §14 diminished-triad runs the ornament removal dissolves (expected:
   part of the root-position minority; first inversion is untouched by
   construction), so §14 and this table stay reconcilable.

Known limitations to carry in the section text: the canonical table
inherits the §4 grammar's classifications wholesale; consonant ornaments
in the A–X–B shape survive both filters and stand as transitions; the
vocabulary deliberately contains dissonant classes (suspensions kept).

## Closing

The full transition matrix ships as its own CSV, canonical and raw.
Rebuild the PDF with `Report\build-report-pdf.ps1`. House verification
standard: every headline re-derived by independent code from the raw
CSVs; the check-new-numbers-against-old-and-ask-why technique that caught
ISS-163 is the standard here too. Commit and push on
`wip/palestrina-statistics`.

## Consumers (the counterpoint tree, on merge)

(a)–(e) and (f) are the data for the ISS-156 modal-harmony design session
(held WITH the user, together with C25.6's Phase-4 mechanism choice and
ISS-135(b)'s diminished-triad admission). Nothing in the counterpoint
tree blocks on Part 1, but the battery must not run before it.

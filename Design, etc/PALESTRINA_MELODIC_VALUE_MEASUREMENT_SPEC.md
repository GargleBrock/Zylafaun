# Melodic-value measurement commission: the ISS-152 shape-floor battery and the ISS-170 interval-by-value battery

**Written 2026-08-17 in the counterpoint thread (Zylafaun-ctp) under the
user's orders of the same day ("3a measure first. 3b measure first."),
from the seed-1984 audition — six consecutive fusas carrying a fifth, a
minor sixth and two further leaps, which the corpus would not write.
EXECUTION BELONGS TO THE PALESTRINA-STATISTICS THREAD** (folder
`E:\ZylaphonX\Zylafaun-palestrina`, branch `wip/palestrina-statistics`) —
that tree holds the corpus and the analyzers. This spec says WHAT to do;
the how is that thread's. Results land as **§16** of
`Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` plus CSVs in
`Tools\PalestrinaCorpus\Results\`, and reach the counterpoint tree at the
next merge. Measure only; wire nothing into the engine.

**Setup.** Use the merged registry corpus — `CorpusLoader.LoadAll`
(merged is the default; the raw loader double-counts the five contested
Masses, ISS-163's second half). Expected scale: 1,319 movements. All
durations are ORIGINAL mensural values (the 2026-08-16 units correction);
state every value in musical note names — breve, semibreve, minim,
semiminim, fusa — and convert to ticks at one place. Bucket voices by
POSITION (outer-top / internal / outer-bottom), never by rank — the
ISS-162 standard. Where a conditioning variable is a formal station, use
§13's four positional regimes so the sections share a coordinate.

## Battery A — duration patterns and subdivision (the ISS-152 consumer)

The engine's florid shapes divide a given slot into 1, 2, 3 or 4 sounding
parts; the design question is which divisions are admissible on which
slot lengths. The corpus has no slots, so measure the observable
counterparts:

**(a) Run lengths of fast values.** For semiminims and for fusas
separately: the distribution of run lengths — maximal chains of
consecutive notes at or below that value within one voice, rests and
longer notes breaking the chain. Report per voice position. The expected
headline: fusas overwhelmingly in runs of length 2; state the actual
distribution whatever it is, and the count of runs of 3 or more with
movement and tick for the longest.

**(b) Span-division census.** For every tactus-aligned minim span and
every semibreve span of each voice: the attack pattern inside it — the
number of attacks and their placements (1 sustained / 2 equal / 2 dotted
/ 3 / 4 / syncopated across the boundary / rest-containing; report the
pattern vocabulary that actually occurs). This is the direct counterpart
of the shape-on-slot table. Condition on formal station and voice
position; report both the pooled table and the conditioned ones.

**(c) The fusa dossier.** Every fusa in the corpus: metric placement
(§5's stratification, re-verified on this cut), pair-vs-run standing,
stepwise share of its approach and departure, and distance to the nearest
cadence arrival in §13 regime terms — the "cadential ornament" claim made
quantitative.

## Battery B — melodic interval conditioned on note value (the ISS-170 consumer)

§3.1–3.2 measured interval, recovery, and successive leaps
duration-blind. Re-cut them against note value:

**(d) The interval × value cross table.** The distribution of melodic
interval (repeat / step / 3rd / 4th / 5th / m6 / M6 / 8ve, direction
kept) conditioned on note value. CANONICAL conditioning: the value of the
SHORTER of the two notes flanking the interval; publish the
first-note-value conditioning beside it as the bound (the D171 pattern —
where the two disagree is where the asymmetry lives). Report per voice
position, pooled and station-conditioned.

**(e) Leap recovery by value.** §3.2 re-run with the leaping pair's value
class as a conditioning variable: is the 76.4% opposite-direction figure
uniform, or do fast-value leaps (if any exist) recover differently?

**(f) Successive leaps by value.** The 0.61% consecutive-same-direction
figure and the triad-outline inventory, conditioned on value class — the
expectation is that the outlines live in minims and longer; state what is
found.

**(g) The absence inventory.** Every leap of a fourth or larger where
either flanking note is a fusa, and every leap of a fifth or larger where
either flanking note is a semiminim: exact counts, and if small, the full
list with movement, tick, and context (the seventh-onsets pattern from
the sonority battery — an absence stated as a measured absence, not an
assumption).

## Closing

Each battery ships its own CSVs (run lengths, span divisions, fusa
dossier; interval-by-value matrix, recovery-by-value, successive-by-value,
absence inventory). Rebuild the PDF with `Report\build-report-pdf.ps1`.
House verification standard: every headline re-derived by independent
code from the raw CSVs; check new numbers against the old duration-blind
ones (§3.1–3.2, §5) and explain every divergence — the technique that
caught ISS-163. Commit and push on `wip/palestrina-statistics`.

## Consumers (the counterpoint tree, on merge)

Battery A is the data for the ISS-152 design session — the
shape-to-slot-length admission mapping, chosen WITH the user from the
span-division census rather than from a drafted floor. Battery B is the
data for the ISS-170 design session — admission rule versus
value-conditioned price, and the mapping itself, chosen WITH the user;
`successive-leap-limit` (catalogued, unwired) is decided in the same
sitting on (f)'s numbers. After either wiring, the solve-rate gates must
re-run; that cost is unknowable until measured.

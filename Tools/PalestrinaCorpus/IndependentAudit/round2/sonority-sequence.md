# Independent audit, round 2 — verifier `sonority-sequence` (2026-10-24)

**Task:** adversarial verification of the twelve findings in `round1/sonority-sequence.md` against
`Design, etc/PALESTRINA_CORPUS_HEURISTICS.md` §18 (lines 2441–2637) and §4's table (lines 534–536).

**Files used (all under `Tools/PalestrinaCorpus/Results/`):** skeleton_entries.csv, skeleton_exceptions.csv,
oscillation_chains.csv, statement_histogram.csv, root_motion_transitions.csv, sonority_class_census.csv,
slice_repeats.csv (the §18 files, 2026-08-19); notes.csv, slices.csv, dissonance_events.csv (2026-10-24 re-run);
corpus_overlap.csv (looked at for a file-to-work map; it has none).

**Scripts written** (`Tools/PalestrinaCorpus/IndependentAudit/round2/sonority-sequence/`, all my own, written from the
document's words and the CSV headers; the round-1 scripts were not opened): `s1_permode.pl` (findings 1, 2: per-mode
figures two ways, six error candidates), `s2_census.pl` (3, 10), `s3_grammar.pl` (4, 9: today's dissonance events
joined to notes.csv, per-note and per-event counts, the residue, per-file comparison with the August exceptions),
`s4_absorb.pl` (5, 7: my own short-sonority rule), `s5_chains.pl` (6), `s6_m5.pl` (11: my own whole-texture repeat
scanner over notes.csv on five window grids), `s7_vintage.pl` (8, 10), `s8_qmark.pl` (3: the "?" classes against raw
slices), `s9_dupes.pl` (4: same-named-voice duplicates). Outputs `s3_out.txt`, `s6_out.txt` and the side file
`dup_name_entries.csv` are kept beside them.

**Vintage note.** The §18 files are of 2026-08-19; notes.csv, slices.csv and dissonance_events.csv are of 2026-10-24.
My own check: the motet Sicut cervus spans 89,856 ticks in the August skeleton and 179,712 in today's notes and
slices (117 bars of 1,536 ticks) — exactly double, as the round-1 report says. Every kern file is on the same tick
scale in both vintages, so cross-vintage comparisons of kern movements are exact.

---

## Finding 1 — the per-mode ranges are movement averages, not pooled shares

**Restatement.** The document prints per-mode ranges "1.0–1.3 length-≥4 chains per 100 entries" (line 2556), "16.8–18.1%
restated at all" (line 2563) and "37.6–39.6% fifth-class" (line 2622); the auditor says these are averages of each
movement's own rate and that pooling a mode's counts first gives different ranges.

**Recomputation** (`s1_permode.pl`, from skeleton_entries.csv and oscillation_chains.csv, six named modes):

| figure | mean of per-movement rates | pooled share of the mode's counts |
|---|---|---|
| M1 chains of length ≥ 4 per 100 entries | 1.00 (Lydian) – 1.31 (Ionian) | 0.95 (Aeolian) – 1.15 (Mixolydian), prints as 1.0–1.2 |
| M2 entries restated at all | 16.84 (Dorian) – 18.14 (Mixolydian) | 16.99 (Aeolian) – 18.00 (Mixolydian) |
| fifth-class share of strong-rooted motion | 37.64 (Phrygian) – 39.56 (Ionian) | 37.14 (Phrygian) – 39.66 (Mixolydian) |

The movement averages reproduce all three printed ranges to the digit; the pooled shares reproduce none. The pooled
per-mode fifth-class shares also equal root_motion_transitions.csv's own per-mode rows, so the file supports the pooled
reading and the text prints the other. I found no third reading (entry-weighted, transition-weighted) that gives the
printed figures. Nothing in §18 says the per-mode figures are averages over movements.

**Verdict: CONFIRMED** (the figures are right under the movement-average reading; the defect is that the text does not
name it, and a reader working from the CSVs gets the pooled set). **Severity: MINOR** — agree; the flatness conclusion
holds either way and the two sets differ by at most 0.5 point.

*Plain language:* the printed per-mode numbers were made by taking each piece's own rate and averaging the pieces; the
document does not say so, and adding up each mode's counts first gives slightly different numbers.

## Finding 2 — the "errors of 0.7–1.3" cannot be reproduced

**Restatement.** Line 2622 gives the per-mode fifth-class share "with errors of 0.7–1.3"; the auditor could not reproduce
these from either a movement-level standard error or a binomial error.

**Recomputation** (`s1_permode.pl`, six named modes, percentage points):

| error model | range over modes |
|---|---|
| binomial SE of the pooled share, N = strong-rooted transitions (10,886–38,488 per mode) | 0.25 – 0.46 |
| 1.96 × binomial SE | 0.49 – 0.91 |
| SE of the mean of per-movement shares (SD 8.1–9.8 points, 94–360 movements) | 0.43 – 0.87 |
| 1.96 × that SE | 0.84 – 1.71 |
| cluster-robust SE of the pooled share, movement as cluster | 0.36 – 0.75 |
| 1.96 × cluster-robust SE | 0.71 – 1.48 |
| √(p(1−p)/n_movements) | 2.6 – 5.0 |

None gives 0.7–1.3. A clustering by WORK (the Mass a movement belongs to) is not computable: no CSV maps a kern file to
its work (file names are "Agnus_II_51.krn" and the like; corpus_overlap.csv holds 51 work-level rows about the
MIDI-versus-kern overlap, not a movement map). Such a clustering would plausibly give errors of the printed size, but
that is a guess, not a reproduction.

One correction to the auditor's gloss: "about five standard errors" between Phrygian and Mixolydian is the binomial
model's figure (2.5 points / 0.53). The binomial model ignores that movements vary by 8–10 points in this share, so it
is the least defensible model here; under the movement-level models the gap is 1.9 SE (means: 37.64 vs 39.55,
SE 0.87 and 0.53) to 3.0 SE (cluster-robust), and under the document's own 0.7–1.3 it is about 1.3 SE. So "differences at
the error floor" is consistent with the document's own numbers; what cannot be reproduced is the numbers.

**Verdict: CONFIRMED** (the stated errors match no standard model; the model is not named). **Severity: MINOR** — agree;
the per-mode spread is 2–2.5 points under every reading and the conclusion "flat across modes" does not turn on it.

*Plain language:* the document quotes a margin of error on its per-mode figures but does not say how it was computed,
and none of the usual ways of computing one gives the quoted margin.

## Finding 3 — "Zero analyzer refusals" beside the unnamed classes

**Restatement.** Line 2543 says "Zero analyzer refusals"; the auditor counts 187 classes the analyzer could not name
(21,007 entries, 6.3% of time) plus 14 classes with "?" inside the name, and says either "refusal" means something
narrower or the sentence is wrong.

**Recomputation** (`s2_census.pl`, `s8_qmark.pl`). sonority_class_census.csv has 355 rows (354 distinct names), every
row tagged. Classes named "X unnamed {set}": **176 rows**, 20,883 entries (8.96% of entries), 6.28% of skeleton time,
all tagged triad-or-larger, 176 distinct pitch-class sets (3–6 notes), present in 1,301 of 1,319 movements. Classes with
"?" inside the name ("G ? + Db"): **14 rows**, 131 entries, 0.03% of time. Together 190 classes, 21,014 entries, 6.31%
of time. skeleton_entries.csv gives the same counts entry for entry. The auditor's 187 / 21,007 are therefore slightly
off (176 / 20,883 for the braced names; 190 / 21,014 for both kinds together); the substance is unchanged.

The "?" classes, checked against today's raw slices at each entry's start tick: "G ? + Db" sits on two different raw
sets (D G Bb ×41; D F# G Bb ×1), "C ? + Gb" on two, "Ab ? + B" on two, "C# ? + E" on three. Raw sets are pre-reduction,
so this is indicative only, but it supports the auditor's suspicion that for the "base ? + added tone" names the
pitch-class-set fallback was not applied and different sets can share a class.

What is a "refusal"? §18's preamble (lines 2466–2468) describes the "?" answer as the analyzer's normal response to a
combination its name table lacks, with a defined fallback — an author who wrote that rule knows "?" answers occur, so
"zero refusals" in §18.2 most plausibly means something else: the analyzer returning no analysis at all (no root, no
tag), which is what the next sentence ("every class carries its root-basis tag") is evidence for. Under that reading the
sentence is right: every one of the 355 rows has a root letter and a tag, including all 190 unnamed ones. Under the
reading "the analyzer gave no name", it is wrong by 190 classes. The document defines neither.

**Verdict: UNDECIDED** — the document does not define "refusal"; the sentence is right if a refusal is a missing
analysis and wrong if it is a missing name. **Severity: MINOR** (the auditor gave none) — no printed figure depends on
it; but the unnamed share (190 classes, 9% of entries, 6.3% of time) is the informative fact and the section should
print it, since a reader will otherwise take "zero refusals" to mean every sonority was named.

*Plain language:* about one entry in eleven got no name from the chord analyzer and was filed by its notes instead; the
document's "zero refusals" is true only if "refusal" means the analyzer giving no answer at all, which it never does.

## Finding 4 — §18.1's grammar counts come from an older run than §4's table

**Restatement.** §18.1 (lines 2523–2527) prints passing 31,929, suspensions 29,506, irregular-hold 36,124; §4's table
(lines 534–536) prints 32,025, 30,023, 36,191; the auditor attributes the whole difference to the August-versus-October
grammar run and says the suspension gap (517, 1.7%) is not the motet's doing.

**Recomputation** (`s3_grammar.pl`, `s9_dupes.pl`). Every one of today's 223,184 dissonance events was joined to its
note in notes.csv (0 unmatched). Every kind except passive-hold has exactly one event per note. Today's events, and the
§18 model applied to them:

| kind | today's events | §18 model on today's data | §18 prints | difference |
|---|---|---|---|---|
| passing (deleted) | 32,025 | minus 94 on substituted notes = 31,931 | 31,929 | −2 |
| neighbor (deleted) | 7,944 | minus 155 on substituted notes = 7,789 | 7,789 | 0 |
| escape / cambiata / anticipation | 1,502 / 659 / 460 | same | 1,502 / 659 / 460 | 0 |
| suspension (substituted) | 30,023 | **516 of these notes also carry an appoggiatura**; counted once under the appoggiatura: 29,507 | 29,506 | **−1** |
| appoggiatura (substituted) | 2,279 | 2,279 | 2,279 | 0 |
| irregular-hold (exception) | 36,191 | 36,191 | 36,124 | −67 |
| other-struck / entered-from-rest | 1,542 / 323 | same | 1,542 / 323 | 0 |

The residue is reproduced exactly (155 neighbor and 94 passing notes carry a suspension too). The decisive new fact is
the 516 notes classified both appoggiatura and suspension: a note can be substituted only once, §18 counts substituted
NOTES (31,785 = 29,506 + 2,279), and 30,023 − 516 = 29,507 is one away from the printed 29,506. So the 517-suspension
gap the auditor calls a vintage difference is a counting-unit difference (events in §4, substituted notes in §18) plus
one event of drift. The motet (61 suspensions, 9 appoggiaturas today) has nothing to do with it.

The genuine vintage differences are: irregular-hold +67 (today's grammar finds more: 60 kern files by one, 3 kern files
by two, the motet 40 → 41), passing +2, suspension +1 — about 70 of some 110,000 handled tones, 0.06%. The August
exceptions file's 294 repeated (file, voice, pitch, tick) rows are not double counting: today's events give 290 under
the same key, because 905 movements use one voice name for two parts and the file has no Rank column.

In passing, outside my section: §4's table prints escape 1,501 and other-struck 1,543, where today's
dissonance_events.csv holds 1,502 and 1,542. §4's own table is therefore not exactly today's CSV either (one event
moved between the two kinds); §18's 1,502 / 1,542 match the CSV.

**Verdict: CONFIRMED, with the magnitude corrected.** §18 does rest on the August grammar output and differs from
today's by 67 irregular-holds, 2 passings and 1 suspension, spread over 63 kern movements and the motet; the auditor's
headline gap (517 suspensions, "at most 1.7% of one category") is REFUTED as a vintage effect — 516 of it is the
one-substitution-per-note convention. **Severity: MINOR** — agree, and smaller than stated: the drift is 0.06% of the
handled tones and would not move any downstream §18 figure at the printed precision.

*Plain language:* the two sections do disagree because §18 was measured in August and §4 in October, but the
disagreement is about seventy notes, not five hundred; the big suspension gap is because §4 counts a note that is both a
suspension and an appoggiatura under both headings and §18 counts it once.

## Finding 5 — 233,100 − 15,461 ≠ 202,178

**Restatement.** Lines 2531–2534: 233,100 plain entries, the short-sonority rule "absorbs 15,461, leaving 202,178"; the
auditor notes the subtraction gives 217,639 and that each absorption removes two entries.

**Recomputation** (`s4_absorb.pl`). My own rule over skeleton_entries.csv — inside each pause-free run, an entry of
strictly under 384 ticks whose two neighbours share a class is removed and the neighbours merge into one entry whose
statement count is the sum of the neighbours' — gives **15,461 absorptions, 30,922 entries removed (exactly 2.000 per
absorption), 202,178 remaining**, and a statement histogram that matches statement_histogram.csv's short-absorbed rows
row for row (16 rows). Variants fail: "384 or under" gives 21,915 absorptions and 189,270 entries; counting the absorbed
entry's statements into the merged entry breaks the histogram match. statement_histogram.csv's rows sum to 233,100 and
202,178. So the printed figures are right and the printed subtraction is not: the text omits that the two neighbours
merge, which removes a second entry per absorption.

**Verdict: CONFIRMED.** **Severity: MINOR** — agree (the auditor marks it a presentation defect); the numbers are right.

*Plain language:* removing a short chord that sits between two identical chords also fuses those two into one, so every
removal takes two entries off the count; the document's "absorbs 15,461, leaving 202,178" is correct but reads as a
subtraction that does not add up.

## Finding 6 — "C Major↔G Major (282 chains)" counts only chains of length ≥ 4

**Restatement.** Line 2552; the auditor finds 282 is the plain-variant count of C Major↔G Major chains of length 4 or
more, and that all such chains number 866.

**Recomputation** (`s5_chains.pl`). oscillation_chains.csv, plain variant: C Major Triad↔G Major Triad chains of length
≥ 4 = **282** (123 starting on C, 159 on G; identical to Repetitions ≥ 2); all lengths **866**; length 3 alone 584;
length ≥ 5 is 89. Short-absorbed: 338 (≥ 4) and 944 (all). No other reading yields 282. The sentence's ranking is the
length-≥4 ranking (C↔G 282, C↔F 128, G↔"G Perfect Fourth" 127, D Minor↔"D Perfect Fifth" 123, A Major↔D Minor 120); in the
all-lengths ranking C↔F (546) is outranked by G↔G Perfect Fourth (623), C↔C Perfect Fifth (595), D Minor Ninth↔D Minor
(583) and D Minor↔D Perfect Fifth (566), so the whole passage is implicitly about length ≥ 4 — but the number carries no
such qualifier and the previous sentence had moved on to length ≥ 6.

**Verdict: CONFIRMED** (the figure is right under the unstated restriction). **Severity: MINOR** — agree; the pillars and
their order are the same under both readings.

*Plain language:* 282 is the number of longer C–G–C–G alternations (four chords or more); counting every C–G–C return
gives 866; the sentence does not say which it means.

## Finding 7 — "a fourth statement is a one-in-two-hundred event"

**Restatement.** Lines 2565–2566; the auditor says exactly-four statements are 1 in 194 of plain entries and four-or-more
are 1 in 139, and that the wording suggests the latter.

**Recomputation** (`s4_absorb.pl`, statement_histogram.csv and skeleton_entries.csv agree row for row). Plain: exactly 4
statements 1,201 of 233,100 entries = 1 in 194; four or more 1,683 = 1 in 139; per statement rather than per entry
(283,139 statements) 1 in 236 and 1 in 168; of the 6,870 entries that reach three statements, 24.5% reach four.
Short-absorbed: 1 in 79 and 1 in 58. Only the exactly-four reading on plain entries gives "one in two hundred".

The sentence follows a list of exact bins — "stated once ... twice ... three times ... ≥ 5" — that skips the four bin,
and the sentence supplies it, so I read "a fourth statement" as that exact bin, where the figure is right. The auditor's
reading ("an entry reaching a fourth statement", 1 in 139) is also tenable. The document does not say which.

**Verdict: UNDECIDED** — two reasonable readings, the document's figure right under the one its own list structure
suggests and off by 40% under the other. **Severity: MINOR** — agree; both readings say "rare", and the C53 use (a price
on a fourth immediate restatement) is the same either way.

*Plain language:* an entry struck exactly four times is one in about two hundred; an entry struck four times or more is
one in about 140; the sentence fits the first and does not rule out the second.

## Finding 8 — the motet's August data is at half scale (for the record)

**Restatement.** The auditor records that the motet in the August §18 files runs at half of today's tick scale (89,856
vs 179,712 ticks), weighs 436 of 233,100 entries, and that the "unknown" rows describe it.

**Recomputation** (`s7_vintage.pl`). Motet in skeleton_entries.csv: 436 entries, last tick 89,856 (58.5 breves), mean
entry 205 ticks. In today's notes.csv and slices.csv: last tick 179,712 (117.0 breves), 117 bars of 1,536 ticks. Exactly
double; the kern files are on one scale in both vintages. The rows labelled "unknown" in the §18 files carry the motet's
mode value (skeleton_entries.csv Mode = unknown for the motet only). Nothing to refute.

**Verdict: CONFIRMED** (a record, not a defect, as the auditor says). **Severity:** none claimed; agree.

*Plain language:* the one MIDI piece was measured in August at twice the speed it is read at today; it is a fifth of one
percent of the data, so no corpus-wide figure moves at the printed precision.

## Finding 9 — which §18.1 figures are unverifiable at event level

**Restatement.** The auditor says the passing and suspension counts are "the only §18.1 figures no §18 CSV carries at
event level", checkable only across the vintage gap, and that the other seven kinds agree exactly across it.

**Recomputation** (`s3_grammar.pl`). No §18 CSV carries ANY of the nine deletion or substitution counts at event level
(passing, neighbor, escape, cambiata, anticipation, suspension, appoggiatura — none is listed anywhere; only the 38,238
exceptions and the 155 + 94 residue are, in skeleton_exceptions.csv), nor the bound's four figures (36,757 / 22,689 /
53,489 / 233,018). All nine can be checked only against today's dissonance_events.csv: seven agree exactly, passing
differs by 2, and suspension by 1 once a note carrying both a suspension and an appoggiatura is counted once (finding
4) — not by 517.

**Verdict: CONFIRMED in substance, restated.** The point that §18.1's reduction counts cannot be verified from §18's own
files stands and is broader than the auditor says (all nine, not two); the characterisation of the suspension count as
"disagreeing" with today's grammar is REFUTED (it agrees to within one). **Severity: MINOR** — agree.

*Plain language:* the section lists how many notes of each kind were removed or replaced, but its data files only list
the ones that were kept; the removal counts can only be checked against October's grammar output, and they match it to
within a handful once like is counted with like.

## Finding 10 — one class name under two root-basis tags

**Restatement.** sonority_class_census.csv has "C Major Seventh" twice, as a dyad class (57 entries) and a
triad-or-larger class (886 entries); 355 rows, 354 names.

**Recomputation** (`s2_census.pl`, `s7_vintage.pl`). Confirmed: the only name under two tags; 355 rows, 354 distinct
names, all 355 (class, tag) pairs and their entry and tick counts identical between the census and skeleton_entries.csv.
The 57 dyad-tagged entries start on raw slices whose pitch-class set is {C, B} in 48 of 57 cases (the other nine are raw
slices the reduction altered), consistent with the auditor's reading that this is the bare major seventh C–B carrying
the four-note class's name. The four-note class's pitch content cannot be confirmed from the CSVs.

**Verdict: CONFIRMED.** **Severity: MINOR** — agree; no quoted figure depends on it, and the (name, tag) pair keeps the
two apart in every §18 table.

*Plain language:* the analyzer gives the same name to a two-note and a four-note chord; the data files keep them apart by
a second column, but anyone counting classes by name alone will be one short.

## Finding 11 — the M5 definition is not written down

**Restatement.** Lines 2589–2592 print 0 breve-long and 111 semibreve-long whole-texture literal repeats; the auditor
says the 111 reproduce only under rules the text does not state (window starts at a slice boundary, every voice matched
in pitch, timing, clipped duration and attacked-or-held status, at least one attack per window).

**Recomputation** (`s6_m5.pl`, my own scanner over notes.csv; a window of W ticks starting at T repeats if every voice's
content in [T−W, T) — pitch, onset relative to the window, duration clipped to the window, attacked or held — equals its
content in [T, T+W)):

| window starts tried (W = 768) | hits | of which in slice_repeats.csv | missing from the file's 111 |
|---|---|---|---|
| every semibreve of the piece (tick multiple of 768) | 103 | 103 | 8 (all start at tick ≡ 384 mod 768) |
| same, no attack requirement | 1,098 | 103 | 8 |
| every minim (multiple of 384) | 113 | 111 | 0 (2 extra) |
| every quarter (multiple of 192) | 124 | 111 | 0 (13 extra) |
| every note boundary (an onset or release in any voice) | **111** | **111** | **0** |
| every note boundary, no attack requirement | 111 | 111 | 0 |
| note boundaries on the minim grid | 111 | 111 | 0 |
| W = 1,536 (breve), any of the above | 0 | — | — |

So: the 111 are reproduced exactly, with the same files and ticks, when and only when windows may start at any note
boundary; the plain "semibreve" reading (bar-aligned semibreves) gives 103; the breve figure 0 holds on every grid. The
attack requirement is redundant once windows start at boundaries (a boundary without an attack in either window cannot
produce equal contents), so the rule is one clause shorter than the auditor's; the auditor's "about 2,100 without the
attack requirement" belongs to a non-boundary grid (on the semibreve grid I get 1,098).

**Verdict: CONFIRMED** (the numbers are right; the text does not say where a window may begin, and the most literal
reading gives 103, not 111). **Severity: MINOR** — agree.

*Plain language:* the count of 111 is right, but only if a repeated semibreve may begin at any moment some voice moves,
not only at the start of a half-bar; the document does not say so, and the obvious reading gives 103.

## Finding 12 — §10 does not quote §18

**Restatement.** The auditor notes §10 (lines 1015–1150) contains no figure from §18.

**Recomputation.** grep of lines 1015–1150 for "18", "skeleton", "M1", "M2", "oscillat", "restate": three hits, none a
§18 figure — the "18." at line 1068 is constraint number 18 (the duration–meter stratification of §5). Confirmed.

**Verdict: CONFIRMED** (a note, not a defect). **Severity:** none.

---

## Summary

| finding # | verdict | severity |
|---|---|---|
| 1 per-mode ranges are movement averages, text silent | CONFIRMED (figures right under that reading) | MINOR (agree) |
| 2 errors 0.7–1.3 not reproducible | CONFIRMED (no standard model gives them; cluster-by-work not computable) | MINOR (agree) |
| 3 "zero analyzer refusals" vs 190 unnamed classes | UNDECIDED ("refusal" undefined; right if it means no analysis, wrong if it means no name; auditor's 187 / 21,007 corrected to 176 / 20,883 braced + 14 / 131 "?") | MINOR |
| 4 §18.1 counts from an older grammar run | CONFIRMED, magnitude corrected (drift is 67 + 2 + 1 events, 0.06%; the 517-suspension gap is a counting convention, REFUTED as vintage) | MINOR (agree; smaller than stated) |
| 5 233,100 − 15,461 ≠ 202,178 | CONFIRMED (two entries per absorption; 15,461 / 202,178 reproduced, histogram row for row) | MINOR (agree) |
| 6 "282 chains" is length ≥ 4 only | CONFIRMED (282 = length ≥ 4; 866 all lengths; no other reading gives 282) | MINOR (agree) |
| 7 "one-in-two-hundred" fourth statement | UNDECIDED (exactly four: 1 in 194; four or more: 1 in 139; the list structure favours the first) | MINOR (agree) |
| 8 motet at half scale in August | CONFIRMED (record, not a defect) | none |
| 9 unverifiable §18.1 figures | CONFIRMED in substance, restated (all nine deletion/substitution counts lack an event-level §18 file; suspension agrees to within 1, not 517) | MINOR (agree) |
| 10 one class name under two tags | CONFIRMED | MINOR (agree) |
| 11 M5 definition unwritten | CONFIRMED (111 only with boundary-start windows; literal grid gives 103; attack clause redundant) | MINOR (agree) |
| 12 §10 does not quote §18 | CONFIRMED (note) | none |

No finding is wholly refuted. Two are refuted in part: finding 4's attribution of the 517-suspension gap to the grammar
vintage (516 of it is the one-substitution-per-note convention; the vintage drift is about 70 events), and finding 9's
listing of the suspension count among the figures that disagree with today's grammar (it agrees to within one).
Corrections of detail: finding 3's counts (176 braced-unnamed classes with 20,883 entries, not 187 / 21,007), finding
11's attack clause (redundant on the boundary grid).

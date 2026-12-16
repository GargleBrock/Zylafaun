# Independent audit, round 2 — verifier `dissonance-rhythm-sonority` (2026-10-24)

## Header

**Task.** Adversarial verification of the twenty-five findings of the round-1 report
`round1/dissonance-rhythm-sonority.md` against `Design, etc/PALESTRINA_CORPUS_HEURISTICS.md` §4 (lines
455–583), §5 (584–623), §6 (624–765), §14 (1601–1735) and §10 items 14–25 (1054–1096). Each finding was
recomputed from the raw CSVs with code written from the document's words and the CSV columns; the round-1
scripts were not opened.

**Files used** (all `Tools/PalestrinaCorpus/Results/`, the 2026-10-24 dump unless noted): `dissonance_events.csv`
(223,184 rows), `notes.csv` (670,523), `slices.csv` (297,556), `triad_runs.csv` (72,476), `diminished_triads.csv`
(6,417), `cadences.csv` (71,251), `root_trace_phrases.csv` (mode per movement, 2026-09-04), `outer_motion_events.csv`
(Mass per movement, 2026-09-02); headers only of `corpus_overlap.csv`, `source_comparison.csv`,
`source_comparison_movements.csv` (work columns, for finding 21).

**Scripts** (all in `round2/dissonance-rhythm-sonority/`): `vocab.pl` (column vocabularies), `diss.pl` (findings 1–3),
`slices_basic.pl` (4, 5, 12, 13, 23, 25a; writes `perfile.tsv`), `cad.pl` and `probe16.pl` (6, 16), `phrases.pl` (7),
`dim.pl` and `run17.pl` (8–11), `rhythm.pl` (14, 15, 22, 25b), `works.pl` and `unlabelled.pl` (13, 21; writes `map.tsv`),
`icc.pl`, `icc2.pl`, `icc3.pl` (17, 18, 24, 25c), `near.pl`, `near2.pl`, `near3.pl`, `near4.pl` (19, 20),
`rank_score.pl` and `pitchrank.pl` (3).

**Conventions I chose** (stated where a finding turns on them). The motet is the one `.mid` File. "Motet in the old
frame" = that movement's tick durations halved, which is what §1.1 says the pre-2026-10-24 reader did. Metric
class is derived from the `Beat` column and a bar length per movement taken from the commonest distance between
bar starts (1,204 movements at 1,536 ticks, 114 at 1,152, 1 at 768 — matching §1.2). "Dissonant slice" = Class
`X` or `D-dissonant`. Adjacent slices = the next starts where this one ends. For cadence proximity, arrivals = the
9,806 `cadences.csv` rows with `Susp` ≠ None and `Evaded` = False (I checked that `Tick` is the arrival: a slice
begins at every one of those ticks and 54% of them are complete triads, so it is not the strike); a span is
"within ±W" when it overlaps `[arrival − W, arrival + W]` (closed), a point when `|t − arrival| ≤ W`.

**Verdict vocabulary.** CONFIRMED = the document is wrong as printed under every reasonable reading I tried;
REFUTED = the document is right and I say how the auditor erred; UNDECIDED = the document does not pin the
definition and reasonable readings disagree. For the auditor's DEFINITION-DEPENDENT findings, CONFIRMED means I
agree the printed figure reproduces under only one of several readings the words allow.

---

## Findings, one block each

### 1. Two event counts in the §4 table (lines 539–540)

*Restatement.* The table prints other-struck 1,543 and escape 1,501; the auditor finds 1,542 and 1,502.

*Recomputation.* `Kind` counts in `dissonance_events.csv`: other-struck 1,542 (of which 2 in the motet), escape 1,502
(2 in the motet). With the motet excluded: 1,540 / 1,500. The twelve kinds sum to 223,184 either way, and all
other ten counts match the table exactly. No population tried (today's data, motet excluded) gives 1,543 / 1,501; the
printed pair differs from today's by one event swapped between the two kinds, which is what a reclassification of a
single motet event under the halved durations would do, but that cannot be checked.

*Verdict.* CONFIRMED. *Severity.* MINOR (agree): the percentages are unaffected and the table still sums.

*Plain language.* Two neighbouring rows of the dissonance table are each off by one, in opposite directions; the
data today say 1,542 and 1,502.

### 2. Two ornament counts (lines 569–570)

*Restatement.* The position table prints 9,851 outer-top and 28,426 internal ornaments; the auditor finds 9,852 and
28,427.

*Recomputation.* passing + neighbor + cambiata + escape by `Position`: outer-top 9,852 / 145,872 notes = 6.754,
internal 28,427 / 404,073 = 7.035, outer-bottom 3,851 / 120,578 = 3.194. Motet excluded: 9,832 / 28,396 / 3,842 (rates
6.753 / 7.038 / 3.193). Neither population gives the printed counts. As printed the position table sums to 42,128
against 42,129 for the kind table as printed and 42,130 in the data.

*Verdict.* CONFIRMED. *Severity.* MINOR (agree): the rates 6.75 / 7.03 / 3.19 are exact.

*Plain language.* Two counts are one short; the per-100-notes rates built on them are right.

### 3. The superseded rank cut (line 576)

*Restatement.* The paragraph says the old rank cut read 6.8 / 6.4 / 4.4 / 3.1 for ranks 0 / 2 / 4 / 6; the auditor
finds today's data give 6.8 / 6.9 / 4.6 / 3.6, so rank 2 is not below rank 0.

*Recomputation.* Ornaments per 100 notes by `Rank`: 6.75 / 6.84 / 6.90 / 5.76 / 4.60 / 3.97 / 3.60 / 2.37 for ranks
0–7. I tried to rescue the quoted figures under other indexings and definitions: by `ScoreIndex` (which differs from
Rank for 19% of notes) 6.75 / 6.84 / 6.90 → ranks 0/2/4/6 give 6.75 / 6.84 / 4.51 / 9.64; by pitch rank (parts
ordered by mean pitch; differs from Rank for 3 of 6,309 parts) 6.75 / 6.90 / 4.60 / 3.59; passing + neighbour only
6.57 / 6.41 / 4.36 / 3.58; without escape 6.64 / 6.56 / 4.44 / 3.58. None gives 6.8 / 6.4 / 4.4 / 3.1.

*Verdict.* CONFIRMED that today's data do not produce the quoted figures under any reading tried. The sentence
quotes a superseded line, so whether it quotes it accurately cannot be checked from the CSVs; what can be said is
that the argument hung on it ("reads as a steady fall through the texture") is not true of today's data, where rank 2
is the highest-ornamenting rank. *Severity.* MINOR (agree): the paragraph's conclusion — one step at the bottom
voice — is what the position table shows and is unaffected. Judged a defect of quotation, not of measurement.

*Plain language.* The old numbers the paragraph quotes to dismiss cannot be found in the data; the point it makes
with them survives without them.

### 4. "6.9% an eighth or less" (line 551)

*Restatement.* The document says 6.9% of dissonant verticals last an eighth or less; the auditor finds 6.7%.

*Recomputation.* Slices of Class X or D-dissonant lasting ≤ 96 ticks: 5,236 of 77,796 = 6.73%. Motet excluded:
5,232 of 77,664 = 6.74%. Motet in the old halved frame (its slices of ≤ 192 ticks counted as ≤ 96): 5,333 of
77,796 = 6.855%, which prints as 6.9%. X alone: 6.65%.

*Verdict.* CONFIRMED, and the cause is pinned: the printed figure is exactly the pre-2026-10-24 reading of the motet.
*Severity.* MINOR (agree).

*Plain language.* The 6.9% is the number before the motet's note values were corrected; today it is 6.7%.

### 5. Three slice counts and the slice total (lines 631–633; §1 line 143)

*Restatement.* The inventory prints 42,192 D-imperfect, 14,655 D-open, 5,770 U and a total of 297,565; the auditor
finds 42,187 / 14,653 / 5,768 / 297,556.

*Recomputation.* Class census of `slices.csv`: T 157,152, X 73,959, D-imperfect 42,187, D-open 14,653, U 5,768,
D-dissonant 3,837; total 297,556. The motet contributes 284 / 127 / 107 / 35 / 5 / 5 = 563 slices; excluding it
gives 296,993, further from the printed total, not nearer. The printed excess (+5 / +2 / +2 = +9) can only be the
motet's old slicing, which is not recomputable. Time shares (14.62 / 4.85 / 2.97%) print unchanged.

*Verdict.* CONFIRMED (stale). *Severity.* MINOR (agree).

*Plain language.* Three counts and the total are nine slices stale from the re-run; the percentages did not move.

### 6. Cadence counts of §4.0.1 (lines 506–507)

*Restatement.* The document prints 54,525 resolved arrivals and 16,725 evaded; the auditor finds 54,524 and 16,727.

*Recomputation.* `Evaded` = False 54,524; True 16,727; `Susp` ≠ None and not evaded 9,806 (exact). Motet excluded:
54,448 / 16,691 / 9,786 — not the printed values either. §2 line 153 repeats "16,725".

*Verdict.* CONFIRMED (stale). *Severity.* MINOR (agree): the figures are cited to show a threshold is inert, which
they still do.

*Plain language.* Two cadence counts are off by one and two; the 9,806 that matter are exact.

### 7. The phrase count at a minim gap (line 511; §1 line 142)

*Restatement.* The document prints 45,719 / 45,719 / 45,671 phrases at a fusa, semiminim and minim gap; the auditor
finds the third is 45,694.

*Recomputation.* Parts keyed by File + Rank (6,309 parts; voice names repeat inside movements), notes sorted by
onset, new phrase when the rest before a note is ≥ threshold: 96 → 45,719; 192 → 45,719; 384 → 45,694. With a
strict ">" the three are 45,719 / 45,694 / 29,213. Motet excluded or in its old frame: identical (it has no rests
near the thresholds). The `PhraseIndex` column gives 45,719. Nothing gives 45,671.

*Verdict.* CONFIRMED. *Severity.* MINOR (agree).

*Plain language.* The third phrase count is 23 low; the first two are exact.

### 8. Diminished-triad time (lines 1625 and 734)

*Restatement.* §14.1 prints 10,485.8 quarters and §6.3 "9,469 of 10,486 quarters"; the auditor finds 10,493.5 and
9,474.5.

*Recomputation.* Σ `DurQuarters` = Σ (EndTick − StartTick)/192 = 10,493.5; first inversion 9,474.5 (90.29%), root
534.5, six-four 484.5. Motet excluded 10,478.0. **Motet halved: 10,485.8 total and 9,469.3 first inversion** — the
printed figures exactly. Shares move by 0.02 points.

*Verdict.* CONFIRMED, cause pinned: both passages carry the pre-2026-10-24 motet frame. *Severity.* MINOR (agree).

*Plain language.* The quarter totals are the ones from before the motet correction; the shares built on them
(3.8%, 90.3%) are unchanged.

### 9. "The longest is 4 quarters" (line 1627)

*Restatement.* The document says the longest diminished run is 4 quarters; the auditor finds one of 8 quarters in
Credo_77_c.krn bar 17.

*Recomputation.* `DurQuarters` distribution: 2 ×3,667, 1 ×2,358, 0.5 ×209, 4 ×144, 3 ×35, 2.67 ×3, **8 ×1**. The 8-quarter
run (StartTick 25,344–26,880, bar 17 beat 5, strong minim) has `Slices` = 1, and `slices.csv` shows it as a single
1,536-tick slice: four voices, pitches C3 E♭4 A4 C5, Class T, Quality dim, root A, first inversion, four attacks,
preceded by a G-major slice (bar 17 beat 3) and followed by D major (bar 18 beat 5). It is one sonority, not two
adjacent runs. (Musically a breve of diminished triad struck by all four voices on a strong minim is odd enough to
suspect the source encoding; that is a question for the corpus, not for this sentence, which must describe the
data it rests on.)

*Verdict.* CONFIRMED. *Severity.* MINOR (agree): one run in 6,417; the 97.1% and 40.1% stand.

*Plain language.* One diminished chord in the corpus lasts a whole bar, so "longest is 4 quarters" has exactly one
exception.

### 10. The lower tritone tone's departure leap (lines 1676, 1683, 1720)

*Restatement.* The table prints 0.3% leaps for the lower tone's departure; the auditor finds 0.55%.

*Recomputation.* `LowerDeparture`: +2 ×2,037 and +1 ×1,757 (step up 59.12%), −1 ×767 and −2 ×402 (18.22%), 0 ×1,121
(17.47%), ±3/±4 ×116 (1.81%), to-rest 175 (2.73%), ends 7 (0.11%), **leaps 35 = 0.545%** (−5 ×18, +7 ×9, +5 ×7,
−7 ×1). Every other cell reproduces. Subsets that would print 0.3: downward leaps only (19 = 0.30%) — but applied to
the upper tone that gives 0.02%, not the printed 0.2; upward only gives 0.25 / 0.25; 4ths-and-5ths 0.55 / 0.25. No
one rule gives 0.3 and 0.2 together. The upper tone's 17 leaps = 0.265% (0.249% without its one octave) print as 0.3
or 0.2 depending on that octave. The lower row as printed sums to 99.6%; the 0.11% "ends" and the uncounted leaps
are the remainder.

*Verdict.* CONFIRMED. *Severity.* MINOR (agree): 0.55% is still "essentially absent".

*Plain language.* Thirty-five of 6,417 runs leave the lower tritone tone by a leap; that is 0.5%, not 0.3%.

### 11. "Nothing leaps into a diminished triad" (lines 1680–1682, 1720)

*Restatement.* The document says leaps are absent from the approach entirely; the auditor finds 57 (0.9%) and 48
(0.75%).

*Recomputation.* `LowerApproach` leaps of a 4th or more: 57 = 0.888% (+5 ×33, −7 ×14, +8 ×7, +12 ×2, −12 ×1) plus 4
first-notes; `UpperApproach`: 48 = 0.748% (+12 ×23, +5 ×16, +8 ×6, −7 ×3) plus 3 first-notes. The printed approach
rows sum to 99.0% and 99.2%; 61 = 0.95% and 51 = 0.79% fill the gaps exactly. All six printed cells of each row
reproduce (36.17 / 31.71 / 19.25 / 5.63 / 4.13 / 2.17 and 35.14 / 34.19 / 23.94 / 1.76 / 3.09 / 1.09).

*Verdict.* CONFIRMED. *Severity.* MINOR (agree), with a caveat: §14.6 is a design brief and says "none on approach";
an engine rule written as a prohibition would be stricter than the corpus, which admits a leap into the triad about
once in 120 runs. "Under 1%" is the honest wording.

*Plain language.* The corpus does leap into a diminished triad — rarely, in about one run in 120 — so "nothing
leaps" should read "almost nothing".

### 12. "Never follows itself"; participation 10.8% (line 759)

*Restatement.* The document says the diminished triad takes part in 10.8% of root changes and never follows itself;
the auditor finds 10.9% and four counter-examples.

*Recomputation.* Adjacent T→T slice pairs 84,676; with a root change 59,546 (the document's n). Quality succession
reproduces: maj→maj 29.37, maj→min 23.16, min→maj 21.18, min→min 15.15. Diminished on either side: 6,497 =
**10.91%**. Alternatives: of all adjacent T→T pairs 8.01%; of root changes plus same-root quality/inversion
changes (60,758) 11.16%. Excluding the motet cannot move it below 10.90. dim→dim with a root change: **4**
(Credo_61_c bar 5 and Credo_62_c bar 5, both E-dim/first → F♯-dim/first on G–B♭–E then A–C–F♯; Gloria_08 bar 43,
E-dim six-four → F♯-dim first; Gloria_19_a bars 125–126, B-dim first → C♯-dim first); same-root inversion changes
of a diminished triad 11.

*Verdict.* CONFIRMED on both parts. *Severity.* MINOR (agree): 0.11 points on the share; 4 of 59,546 on "never".
§15.6 line 1963 says "never follows itself (0.1%)" — the two sections should use the same words ("virtually never").

*Plain language.* The share is 10.9%, and four times in the corpus one diminished triad does follow another.

### 13. "1,313 classified movements" (lines 672–673)

*Restatement.* The text says 1,313 classified movements; the auditor says the census sums to 1,314.

*Recomputation.* Modes from `root_trace_phrases.csv`: Dorian 360, Mixolydian 346, Aeolian 223, Lydian 174,
Phrygian 117, Ionian 94 = 1,314; unclassified 4; unknown 1. Of the 1,314, 1,313 have any triad time (Credo_81_c,
Lydian, has none) and 1,312 have a triad-to-triad root change (Credo_16_c also has none). The sentence is about
triad quality, for which 1,313 is the right population; the word "classified" is the slip.

*Verdict.* CONFIRMED. *Severity.* MINOR (agree): a wording slip a few lines from the table that contradicts it.

*Plain language.* 1,314 movements have a mode; 1,313 of them have triads to measure.

### 14. §10 item 19 against §5 on tactus syncope (line 1071 vs 608)

*Restatement.* §10 says 4.3–7.1 per 100 notes; §5 says 7.3 / 6.6 / 4.4.

*Recomputation.* Under the reading that reproduces §5 (onset on a weak minim, duration ≥ a semibreve):
7.33 / 6.63 / 4.37. The other readings (finding 15) give 10.34 / 9.21 / 5.56 and 7.11 / 6.38 / 4.03; by rank the same
quantity runs 7.33 … 4.06. No reading yields both 4.3 and 7.1.

*Verdict.* CONFIRMED. *Severity.* MINOR (agree): the constraint list quotes a stale range.

*Plain language.* The summary list and the section it summarises give different syncope figures; the section's are
the ones the data support.

### 15. Tactus syncope definition (line 608) — DEFINITION-DEPENDENT

*Restatement.* The caption says "onset on the weak minim, lasting across the strong one that follows"; the auditor
says the printed 7.3 / 6.6 / 4.4 reproduce only as "duration of a semibreve or longer", and the literal words give
10.3 / 9.2 / 5.6.

*Recomputation.* Per 100 notes of each position (outer-top / internal / outer-bottom): (a) weak onset and duration
≥ 768 ticks: **7.33 / 6.63 / 4.37** (motet excluded: identical to two decimals); (b) weak onset and still sounding at
the next strong minim: 10.34 / 9.21 / 5.56; (c) weak onset and covering the whole next strong minim: 7.11 / 6.38 /
4.03 — this equals (a) in duple bars and differs only in the 114 triple-metre movements; (d) weak onset and longer
than a minim: 10.66 / 9.54 / 5.95. Only (a) prints the document's figures. The words "lasting across the strong
one that follows" describe (b) most naturally — a dotted minim from beat 3 sounds across beat 5 — and (c) is a
defensible second reading; neither is (a).

*Verdict.* CONFIRMED (as definition-dependent). *Severity.* MINOR for the document's conclusions (the position
gradient and the match with the old corpus hold under every reading), but the spread between readings is three
notes per hundred, so the caption must say "a semibreve or longer" before anyone wires the number.

*Plain language.* The number is right for one definition of syncope; the sentence beside it describes a looser
definition that would count 40% more notes.

### 16. "Beat 5 carries 37% of all cadential arrivals" (line 470) — DEFINITION-DEPENDENT

*Restatement.* The auditor says beat 5 carries 37.2% only of the 9,806 completed suspension cadences and 22.7% of all
71,251 detector rows, so "all cadential arrivals" is not the population that gives 37%.

*Recomputation.* `Beat` = 5 shares: the 9,806 completed suspension cadences 37.2% (3,651); all 71,251 rows 22.7%;
the 54,524 non-evaded rows 29.0%; the 16,727 evaded preparations 2.3%. But §2 (lines 151–153) defines the
document's cadence vocabulary: the 9,806 are "completed suspension cadences", the 44,757 plain octave arrivals are
"ordinary counterpoint, not cadences" except the 7,065 that are phrase-final or followed by a stop, and the 16,725
evaded rows are "preparations that never complete" — they have no arrival. Under that vocabulary every population
that can be called "cadential arrivals" gives the same answer: the 9,806 → 37.2%; the 7,060 phrase-final or
full-stop plain arrivals → 37.2%; their union of 16,866 → 37.2%. The auditor's 22.7% and 29.0% are reached only by
counting the 37,658 rows §2 says are not cadences, or the evaded rows that have no arrival at all.

*Verdict.* REFUTED. The auditor read "cadential arrivals" as every row of the cadence detector; the document's own
§2 excludes most of those rows from the word "cadence", and under each reading consistent with §2 the figure is
37.2%. *Severity.* No defect. (A reader would still be helped by "of all completed cadences"; that is wording, not
error.)

*Plain language.* Of the cadences the document counts as cadences, 37% do land on beat 5, whichever way the
boundary is drawn; the lower figures come from counting things the document itself says are not cadences.

### 17. Within-Mass correlations and design effects (lines 670–672) — DEFINITION-DEPENDENT

*Restatement.* The document prints intraclass correlations 0.668 / 0.289 / 0.119 (triad quality, triad share, root
motion) and inflation factors 8.97 / 4.45 / 2.42; the auditor gets 0.672 / 0.292 / 0.124 and 8.97 / 4.47 / 2.47.

*Recomputation.* Per-movement shares (major ticks / triad ticks; triad ticks / sounding ticks; 5th-class root
changes / root changes), works from the `Mass` column, one-way ANOVA with the unequal-size n₀: five unlabelled
movements dropped 0.6741 / 0.2951 / 0.1257; as one pseudo-work 0.6716 / 0.2923 / 0.1240; all 1,319 movements
0.6714 / 0.2911 / 0.1243; as five singleton works 0.6752 / 0.2987 / 0.1303; attached to the largest Mass of their mode
0.6738 / 0.2897 / 0.1197. Other estimators: pair-level Pearson 0.6698 / 0.2611 / 0.1105; Fisher pairwise 0.6811 /
0.2449 / 0.1171; biased sums of squares 0.6900 / 0.3126 / 0.1378; shares by slice count instead of ticks 0.6682 /
0.2575 / —; mode-centred values 0.3048 / 0.2892 / 0.1116. Each printed value is hit by some variant (0.6682 by
count-based quality; 0.2897 and 0.1197 by the "largest Mass" assignment) but no single variant hits all three, and
the document does not say which it used. Two arithmetic checks: the printed inflation factors equal 1 + (1,319/102 −
1) × printed ICC exactly (8.969 / 4.448 / 2.420), whereas with the 1,313 movements the sentence names they would be
8.93 / 4.43 / 2.41 (both 12.87 and 12.93 print as "12.9"); and 1,313 / 8.97 = 146.4, so "about 146" holds.

*Verdict.* CONFIRMED (as definition-dependent): reproducible to two decimals, not three, without the estimator, the
weighting and the Mass of five movements (finding 21). *Severity.* MINOR (agree): no conclusion moves; the
inflation factors should say which movement count they use.

*Plain language.* The correlations come out a few thousandths higher than printed under every recipe I tried; the
document should name its recipe, and the "12.9 movements per Mass" quietly uses 1,319 movements where the sentence
says 1,313.

### 18. The standard errors of §6.2 (lines 687–692, 703–704) — DEFINITION-DEPENDENT

*Restatement.* The auditor reproduces all twenty printed errors as √(printed design effect) × one pooled within-mode
standard deviation per quantity ÷ √n, and says the document does not state this recipe.

*Recomputation.* Pooled within-mode SD (six modes, df N − 6): 11.449 / 14.231 / 13.458 for the three quantities.
Reading A (the auditor's): Dorian 1.81 / 1.58 / 1.10, Mixolydian 1.84 / 1.61 / 1.13, Aeolian 2.30 / 2.01 / 1.40,
Lydian 2.61 / 2.28 / 1.59, Phrygian 3.17 / 2.78 / 1.94, Ionian 3.54 / 3.10 / 2.16, families 1.38 / 1.30 — every one
rounds to the printed figure. Reading B (each mode's own SD): Dorian major 2.04, Lydian 2.16, Phrygian 2.87,
Mixolydian triad 1.81, Lydian triad 1.88, Phrygian triad 2.27 — several printed cells fail. Reading C (cluster-robust
by work, mean of per-movement shares): Dorian 1.58 / 1.36 / 1.01, Mixolydian 1.26 / 1.72 / 1.20, Aeolian 1.17 / 1.38
/ 1.01, Lydian 1.62 / 1.40 / 1.45, Phrygian 1.81 / 1.89 / 2.04, Ionian 1.77 / 2.83 / 1.66, families 0.99 / 1.04 — smaller
than printed in 16 of 18 cells, by up to half (Aeolian and Ionian major share). The means reproduce exactly
(51.41 / 70.80 / 48.74 / 72.72 / 50.93 / 69.73; 71.18 / 50.48).

*Verdict.* CONFIRMED (as definition-dependent): the recipe is recoverable but unstated. *Severity.* MINOR (agree):
the printed errors are the conservative choice; the two-family split (20.7 points) is 15 to 20 errors under any
reading, and the within-family gaps (2–3 points) stay inside two errors even with the smaller cluster-robust errors.

*Plain language.* The error bars are consistent and if anything generous; the document should say in one line how
they were computed.

### 19. The 17.1% cadence-proximity baseline (line 1708) — DEFINITION-DEPENDENT

*Restatement.* 34.3% of diminished runs lie within ±2 quarters of a resolved suspension-cadence arrival "against a
17.1% baseline"; the auditor could not reproduce 17.1 from any population.

*Recomputation.* The 34.3% reproduces exactly: 2,201 of 6,417 runs overlap `[arrival − 384, arrival + 384]`, and this
test agrees with the file's `NearCadence` flag on all 6,417 rows (a half-open window gives 33.7%, so the window is
closed). Baselines with the same window and arrival set — the auditor's readings and more: all slices 13.38% by
count, 15.93% by time, onsets within 10.20% (12.23% by time); T slices 13.74% / 15.71%; struck slices 13.42%;
same-chord triad runs (contiguous T slices with the same root, quality and inversion) 14.44% by count, 16.93% by
time, onsets 13.59%; per-movement means of those 14.52% / 17.95%; same-pitch-class-set runs of any class 13.75%;
`triad_runs.csv` runs 18.12% (22.97% by time), onsets within 16.56%; **the length-matched baseline the brief asked
for: placing each diminished run at every quarter-aligned position of its own movement, 14.15% of placements fall
within the window (10.77% by onset); same-chord triad runs re-weighted to the diminished runs' length mix 13.99%;
the share of all triad runs whose start lies within ±2 quarters 16.56%**; quarter positions 10.12%; sounding time
inside the windows 8.16%; merged dissonant runs 16.25%. At ±4 quarters: quarter positions 17.90%, slice onsets
18.22%, T-slice onsets 17.96%, same-chord runs ending within 17.53%. Nothing equals 17.1%. A by-product: the
`NearCadence` flag of `triad_runs.csv` is "run END within ±768 ticks of an arrival" (100% agreement), a different rule
from the diminished file's, and it is what "blocks ending at a cadence 7.7%" (§4.0.1) means — so "near a cadence"
is two different tests in two CSVs. The concentration under every run-based baseline is 1.9× (vs 18.1) to 2.5×
(vs 14.0); under the length-matched one 2.4×.

*Verdict.* UNDECIDED. The document does not say what 17.1% is a share of, and no population I can construct from
the CSVs gives it; the finding's direction ("about double") holds under every baseline tried. *Severity.* MINOR
(agree): the conclusion wired into §14.6 — a real concentration, far from a requirement — survives.

*Plain language.* The diminished chord's 34% near cadences is solid; the 17% it is compared with cannot be traced
to any population, though every sensible population lands between 14% and 18%.

### 20. The historical 10.0% baseline (line 1709) — DEFINITION-DEPENDENT

*Restatement.* The auditor finds two readings that land on 10.0: sounding time within ±1 quarter (9.97%) and quarter
positions within ±2 quarters (10.1%).

*Recomputation.* Slices overlapping ±192 ticks, by time 9.97%; quarter positions within ±384 ticks 10.12%; slice
onsets within ±384 10.20%; struck-slice onsets 10.23%; same-set run onsets 10.22%. Five readings land on 10.0–10.2.

*Verdict.* UNDECIDED (historical figure, several readings). *Severity.* MINOR (agree): recorded for whoever settles
finding 19.

*Plain language.* Several natural measures sit at about 10%, so the old figure is plausible but not pinned.

### 21. Five movements have no work label (data defect)

*Restatement.* The auditor says the Mass of a movement is carried only by `outer_motion_events.csv`, which lacks five
kern movements, and that the number in a kern file name is a running index, not a Mass id.

*Recomputation.* `slices.csv` names 1,319 movements; `outer_motion_events.csv` labels 1,314 with 102 distinct `Mass`
values (101 Masses and "Motets"); the unlabelled five are Benedictus_29_a (Mixolydian), Credo_15_b (Aeolian),
Credo_16_c, Gloria_90_b, Kyrie_II_11_a (Mixolydian). Refutation attempt: grouping the labelled kern files by the
number in their name, 101 of 107 numbers span several Masses (e.g. number 11 is carried by six different Masses),
so the number cannot assign the five. No other CSV with a work column (`corpus_overlap.csv`, `source_comparison*.csv`)
names them. Works per mode with the five dropped — Dorian 53, Mixolydian 56, Aeolian 54, Lydian 25, Phrygian 16,
Ionian 28 — equal the printed table exactly, so the five belong to Masses already present in their modes; 89 of
the 102 labelled works span more than one mode, as printed.

*Verdict.* CONFIRMED. *Severity.* MINOR (agree): no printed figure is contradicted; the work counts are auditable
only on the assumption just stated. Stamping the work into `notes.csv` or `slices.csv` would close the gap.

*Plain language.* Five of the 1,319 movements cannot be assigned to a Mass from the data files, and nothing in
their file names helps; the document's work counts are consistent with those five belonging to Masses already
counted.

### 22. Two "always" claims (lines 605–606)

*Restatement.* The auditor finds 61 minims and 19 notes of three quarters or more that begin off the tactus.

*Recomputation.* Minims (384 ticks) 268,209; off the tactus 61 (0.023%) in 49 movements; of the rest 42.47% strong /
57.53% weak (42.46 / 57.51 of all minims, as printed). Notes ≥ 576 ticks 257,643; off the tactus 19 (0.007%), all in
Benedictus_66_b.krn; 76.21% strong. Fusae 99.64% off, semiminims 65.68% off, as printed.

*Verdict.* CONFIRMED as counts; judged an observation, not a defect — both claims are true to 99.98% and 99.99%.
*Severity.* MINOR (agree). A parenthesis "(61 exceptions, 0.02%)" would make §5 and §10 item 18 literally true.

*Plain language.* "Always" has sixty-one exceptions in 268,000 minims; the rule is right, the word is a rounding.

### 23. A missing sample size (line 752)

*Restatement.* "After silence, a triad 96.3%" rests on 134 events, which the document does not say.

*Recomputation.* Gaps between consecutive slices of a movement: 134; the slice after the gap is T in 129 (96.27%),
D-imperfect 3, U 2. Movement openings are a different population (U 962, T 271 = 20.5%, D-open 60, D-imperfect 26),
so the 96.3% is pinned to the 134 internal gaps.

*Verdict.* CONFIRMED (observation). *Severity.* MINOR (agree): a figure on 134 events carries a ±1.6-point error and
should print its n.

*Plain language.* The 96% is right but rests on only 134 cases; the reader should be told.

### 24. "Near the p90" (line 726)

*Restatement.* The auditor says the Papae Marcelli and Nigra sum figures are old-corpus values and that 73.4% sits
near the 80th percentile of today's per-work distribution, not the 90th.

*Recomputation.* Per-work major share, ticks pooled within the work, 102 works: min 37.3 (Salvum me fac), p10 42.7,
median 58.0, p80 73.1, p90 76.6, max 83.1 (Hodie Christus natus est), spread 45.8 points (the document's "45"). The
old value 73.4 has 82 of 102 works below it (80th percentile); 38.6 has 2 below it (2nd). Today's values: Papae
Marcelli 73.0% (81st of 102), Nigra sum 39.1% (3rd lowest).

*Verdict.* CONFIRMED (observation on wording). *Severity.* MINOR (agree): "near the minimum" is fair; "near the p90"
overstates by one decile and the sentence's point (the small corpus sampled the extremes) still holds.

*Plain language.* Papae Marcelli is more major than four works in five, not nine in ten.

### 25. Caption notes

*(a) Lines 551–552.* Merging contiguous dissonant slices gives 70,312 runs; the longest is 10 quarters and 127 exceed 4
(X-only runs: 118). "None exceeds 4 quarters" is true of slices only — CONFIRMED as an observation; MINOR; the caption
could say "dissonant slices".

*(b) Lines 589–598.* The eight printed rows cover 99.89% of notes and 99.30% of time; 755 notes have other values,
507 of them 24 quarters (0.076%). CONFIRMED (observation); MINOR; an "other" row would make the columns sum.

*(c) Lines 686–692.* The per-mode figures are unweighted means of per-movement shares; pooling ticks within the mode
gives Phrygian triad share 61.50 against the printed 63.74, Aeolian 56.29 against 57.53, Dorian major share 50.27
against 51.41, Ionian root motion 48.18 against 47.18. CONFIRMED (observation); MINOR, but worth a caption: under
pooling the Phrygian stand-out shrinks from "4.7 points above the next" to 2.2 (61.5 against Ionian's 59.3), which
the document already labels "suggestive rather than established".

---

## Summary table

| finding # | verdict | severity |
|---|---|---|
| 1 | CONFIRMED | MINOR |
| 2 | CONFIRMED | MINOR |
| 3 | CONFIRMED (not reproducible under any indexing) | MINOR |
| 4 | CONFIRMED — equals the motet in its pre-2026-10-24 frame | MINOR |
| 5 | CONFIRMED (stale) | MINOR |
| 6 | CONFIRMED (stale) | MINOR |
| 7 | CONFIRMED | MINOR |
| 8 | CONFIRMED — equals the motet in its pre-2026-10-24 frame | MINOR |
| 9 | CONFIRMED (one 8-quarter run, a single slice) | MINOR |
| 10 | CONFIRMED | MINOR |
| 11 | CONFIRMED | MINOR (wording matters for §14.6) |
| 12 | CONFIRMED | MINOR |
| 13 | CONFIRMED | MINOR |
| 14 | CONFIRMED (stale) | MINOR |
| 15 | CONFIRMED (definition-dependent) | MINOR; caption must state "a semibreve or longer" |
| 16 | REFUTED | no defect |
| 17 | CONFIRMED (definition-dependent) | MINOR |
| 18 | CONFIRMED (definition-dependent; recipe recoverable) | MINOR |
| 19 | UNDECIDED (17.1% not reproduced; direction holds) | MINOR |
| 20 | UNDECIDED | MINOR |
| 21 | CONFIRMED (data gap) | MINOR |
| 22 | CONFIRMED (observation) | MINOR |
| 23 | CONFIRMED (observation) | MINOR |
| 24 | CONFIRMED (observation) | MINOR |
| 25 (a, b, c) | CONFIRMED (observations) | MINOR |

Totals: CONFIRMED 22 (of which 7 observations or definition-dependent), REFUTED 1, UNDECIDED 2. No finding is
MATERIAL: no reader following the printed figures would reach a conclusion the data do not support.

## Noticed in passing

- The §4.0.1 "10,485.8 / 10,486 / 9,469" and the §4 "6.9%" are the clearest evidence that §1.1's claim — the
  2026-10-24 re-run "left every count and every headline figure unchanged at printed precision" — is not quite
  true of this document: those three and the slice, cadence and event counts of findings 1, 2, 5 and 6 did move.
- Credo_61_c.krn and Credo_62_c.krn contain the same bar-5 passage note for note (finding 12's first two
  counter-examples). If the two files are one Credo filed under two Masses, that bears on `corpus_overlap.csv`, not
  on the sections audited; recorded for the corpus thread.
- `cadences.csv` has 44,718 non-evaded rows with `Susp` = None where §2 line 151 prints 44,757; outside my sections.

# Independent audit, round 2 — verification of `requote-and-prose` (2026-10-24)

**Task.** Try to refute each of the eighteen Findings in `../round1/requote-and-prose.md`. That round was a
reading audit (it opened no CSV); this round re-read every cited line on both sides and, where a
computation could settle a finding, recomputed it from the raw CSVs with code written from the documents'
words alone. The round-1 scripts folder was not opened (there were no scripts). No analyzer source or
analyzer report was read; no version-control command was run.

**Documents** (under `Design, etc\`): `PALESTRINA_CORPUS_HEURISTICS.md` = C (2,637 lines),
`PALESTRINA_TENSION_HEURISTICS.md` = T (654), `PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md` = P (343),
`PALESTRINA_STYLE_IMPLEMENTATION_HANDOFF.md` = H (345). Line counts match the round-1 report, so its line
numbers are current. Also read: `ISSUES.md` lines 3350–3390 (the ISS-163 card) for Finding 17.

**CSVs used** (all under `Tools\PalestrinaCorpus\Results\`, 2026-10-24 vintage): `subset_spans.csv`,
`positional_entries.csv`, `imitation_entries.csv`, `ambitus.csv`, `triad_runs.csv`, `slices.csv`,
`cadences.csv`, `dissonance_events.csv`, `repetition_runs.csv`.

**Scripts** (all in `Tools\PalestrinaCorpus\IndependentAudit\round2\requote-and-prose\`):
`colcount.pl` (count a column's values, optional File exclusion), `f01_subset_spans.pl`,
`f05_imitation.pl`, `f05b_table4.pl`, `f07_dim_vintage.pl`, `f08_09_slices.pl`, `f13_ranks.pl`,
`f14_switch.pl`, `f14b_fullwindow.pl`, `f18_gaps.pl`.

**Verdict words** are the verify brief's: CONFIRMED (the document is wrong as printed under every
reasonable reading), REFUTED (the document is right; the auditor erred), UNDECIDED (reasonable readings
disagree). Severity MATERIAL / MINOR as the brief defines them.

**In one paragraph.** Fifteen findings stand. Two are refuted outright: Finding 14 (the §7.2 switch
deltas are the medians of the per-block changes, exactly what the sentence says, and they reproduce from
`triad_runs.csv` to the hundredth) and the second half of Finding 13 (53 movements do carry a rank-6
voice: the four-voice MIDI motet is ranked 0/2/4/6). One sub-item of Finding 17 is refuted (ISS-163's card
does record the loader double-count). Three findings are confirmed but with their direction corrected by
the data: in Findings 7, 8 and 9 the figure the round-1 reader implied was stale is the one the CSVs
support — the tension document's 90.2%, 67.8%, 297,556 slices and 25.5% are current; the corpus
document's 90.3%, 297,565 and 25.4% (and the ISS-166 card's 90.2 → 90.3 "correction") are not.
Finding 5's suspicion is upgraded to a fact: Table 4's imitative/free rows do not match today's
`positional_entries.csv`, whose flag follows the eight-bar clustering exactly.

---

## Finding 1 — "median five bars" for a 20-quarter median

**Restatement.** C 919 measures reduced-texture sections at "median 20 quarters"; C 930, §10 item 34
(C 1122) and P 201 say "median five bars". The auditor says 20 quarters is 2.5 bars of 4/2 and that
"five bars" is the old 4/4 transcription's reading of the same 20 quarters.

**Reading.** Confirmed on both sides as quoted. C 919: "1,803 reduced sections of ≥ 2 bars, median 20
quarters, p90 33, max 224." C 930: "a reduced section is a deliberate, rather long event — median five
bars." C 1121–1122 and P 201 repeat "five bars". Nothing in any of the three places marks "five bars"
as an old-transcription figure, and C 915–916 says the figures below it are the post-repair ones.

**Recomputation** (`f01_subset_spans.pl` on `subset_spans.csv`, column `DurQuarters`): 1,805 spans,
minimum 16, median 20 (both middle values 20), p90 33, max 224. The minimum of exactly 16 quarters is
the "≥ 2 bars" floor at 8 quarters per bar, so the column is in original quarters and the median is
20 / 8 = **2.5 bars of 4/2**. 20 / 4 = 5.0 is what the same figure reads in the retired 4/4 frame. (The
count is 1,805 against the printed 1,803; the 2026-10-24 re-run moved it by two, which C 100 allows.)

**Verdict: CONFIRMED.** No reading rescues "five bars": the data's own floor fixes the unit.

**Severity: MATERIAL, agreeing.** The plan (P 201) is the build document a texture planner would be
fitted to, and it carries only "five bars", never the 20 quarters; a planner built to it would write
reduced sections twice as long as the corpus does.

*Plain words:* the corpus says a thinned-out passage lasts about two and a half bars; three places in the
documents say five, which is the length it would have had in the old way of writing the music out.

## Finding 2 — the handoff's §6 and §7 quote the 37-movement corpus

**Restatement.** H §6 ("what comes next") and §7 ("what is blocked") give figures the auditor says are
the retired corpus's, while H 7–11 says every figure was re-checked on 2026-08-16.

**Reading, figure by figure** (H line → H value → source line → source value):
- H 187 bass approach "63% bassizans / 16% step-up / 11% enters from rest" → C 196–199: 59.3 / 20.3 / 9.7. Confirmed.
- H 188–189 "even minim grid (median 7 quarters)" → C 947–949: median 12 quarters, semibreve grid. Confirmed.
- H 189 "octave 40% / fourth 25% / fifth 21%" → C 951: 37.3 / 24.7 / 23.7, and C 952 names 40.4 / 24.5 / 21.3 as "the old corpus". Confirmed.
- H 192–193 "constraint 15: no dissonant vertical longer than one quarter" → C 551–552: 77.0% last a quarter or less, none exceeds 4 quarters. Confirmed.
- H 196–197 "25.6% strictly, ~50% tolerantly, median 5.5 quarters, ~13 per movement, one chord per 1–2 quarters, 63%" → C 771–772 (25.4%, median 11 q, about 7 per movement), C 786 (46.6%), C 830–831 (2.86 q per chord; 61.5%). C 777–779 names 25.6% and 50.0% as "the old". Confirmed.
- H 199–200 "cadences (9%)", "rotating resting subset (73%)" → C 827 (7.7%, "against the old corpus's 9%"), C 925–926 (83.8%, "more strictly than the small corpus's 73%"). Confirmed.
- H 213–215 "median half a quarter (92.7% … longest four quarters; 28.3 excursions per 100 quarters)" → T 296: median 1 crotchet, 92.5% ≤ one minim, longest 5 minims, 28.4 per 100 minims; T 299 names 28.3 / 92.7 as the old corpus's "in its own units". Confirmed (old figures in old units).
- H 216–217 "96.6% of complete-triad time" → T 181: 96.2%. Confirmed.
- H 218–219 "58.4% … 7.9%" → T 191: 68.9% / 7.1%, with 58.4 / 7.9 printed in the "old corpus" column. Confirmed.
- H 222 and 240 "3.2% … 87% first inversion", "BLOCKED by D108.3 until measured" (H 221), "belongs in the tension analyzer" (H 227) → T 570–572: 3.76% / 90.2%, "the old corpus gave 3.2% and 87%"; C §14 (C 1623 ff.) carries the measurement. Confirmed.
- H 267–268 suspension 16.93, passing-against-held 26.12 → T 348: 16.65; T 342: 25.77. Confirmed.

**Does the handoff mark any of these as historical?** No. A search of H for "old corpus", "37-movement",
"37 movements", "small corpus", "superseded", "historical", "before the enlargement" finds lines 7, 40,
43, 249, 251 and 290 only — none inside §6 (H 182–206) or §7 (H 210–241). H 40 even says the tension
document's earlier figures "are superseded", and then §7 quotes them.

**Verdict: CONFIRMED.** Every figure checks as the auditor states; no "was" marker exists.

**Severity: MATERIAL, agreeing.** H 5 calls itself "the single place a new session starts", and §6 is the
list of what that session builds next; the bass-approach, entry-lag, entry-interval and texture-planner
numbers it would build to are all the retired corpus's.

*Plain words:* the start-here document's "what to build next" list still carries the numbers from the old
37-piece corpus, with no note saying so, although its own header claims every number was re-checked.

## Finding 3 — §13.1 opens with 37-movement figures in front of a table that contradicts them

**Restatement.** C 1294–1298 gives "suspension, not evaded 13.2 (4 measures)" per movement and says "the
687 evaded arrivals are still measured, in their own row of table 5"; table 5 (C 1507) has 16,631 evaded
arrivals and C 1300 gives 7.7 spans per movement.

**Reading.** Confirmed as quoted. One partial defence exists for the first half: C 1294–1295 frames the
list as "the alternatives measured before the ruling" (his ruling of 2026-08-14, the day before the
enlargement), so a reader who knows the dates can infer that 13.2 is a small-corpus figure — but the
passage never says "37 movements". No defence exists for "the 687 evaded arrivals are still measured, in
their own row of table 5": it is present tense and points at a row reading 16,631. Today's `cadences.csv`
holds 16,727 evaded suspension cadences (`f18_gaps.pl`), so no vintage of the current corpus gives 687.

**Verdict: CONFIRMED.**

**Severity: MATERIAL, agreeing, for the sentence as printed**; the table beside it is right, so the harm is
confined to a reader who trusts the prose over the table.

*Plain words:* a sentence says 687 evaded cadences are counted in the table below; the table below counts
16,631. The 687 is the old corpus's number.

## Finding 4 — the sentence under §13.2's Table 1 describes the table it replaced

**Restatement.** C 1387–1389: mean duration "2.52–2.61 through deciles 1–8 … 3.49 in the final tenth …
decile 0 (3.06)". The table at C 1370–1379 reads otherwise.

**Reading.** Confirmed. The table's deciles 1–8 are 2.60, 2.63, 2.57, 2.55, 2.59, 2.60, 2.54, 2.62 —
range **2.54–2.63**; decile 9 is **3.43**; decile 0 is **3.05**. None of the three prose figures appears
in the table two lines above it.

**Verdict: CONFIRMED.** **Severity: MINOR, agreeing** — the shape (flat middle, slow ends) is unchanged.

*Plain words:* the sentence under the table quotes three numbers from an earlier version of that table.

## Finding 5 — §13.5's Table 4 appears to be at the retired four-bar imitation window

**Restatement.** Table 4 (C 1491–1494) splits 45,297 entries into 24,664 imitative and 20,633 free; §9
(C 944–945) says 26,497 of 43,753 are imitative at the restored eight-bar window and that the four-bar
window "read 56.4%". The auditor notes 24,664 / 43,753 = 56.37% and suspects the table predates the
window repair; flagged DEFINITION-DEPENDENT, "needs a re-run to settle".

**Recomputation** (`f05_imitation.pl`, `f05b_table4.pl`).
- `positional_entries.csv` has **45,297** rows — Table 4's population exactly — and its `Imitative`
  column reads **True 26,490 / False 18,807**, not 24,664 / 20,633. The "all entries" row of Table 4
  reproduces to the decimal (36.2 / 6.7 / 12.4 / 31.2 / 13.5); the imitative and free rows do not.
- `imitation_entries.csv` has 43,753 rows. Reading a point of imitation as a `Cluster` holding two or
  more entries of one movement gives **7,330 points** holding 26,494 entries (§9: 7,330 and 26,497),
  median 3 entries per point, max 28 (§9: 3 and 28). The largest gap between consecutive entries of one
  cluster is exactly **12,288 ticks = 64 quarters = eight 4/2 bars**, and 1,603 such gaps lie between 32
  and 64 quarters — so this file is at the eight-bar window, and those 1,603 links are the ones a four-bar
  window would cut.
- Joining the two files on File + Rank + Tick: every one of the 26,331 positional entries that sits in a
  point is flagged `Imitative = True`; **no entry in a point is flagged False**. The flag in today's
  `positional_entries.csv` follows the eight-bar clustering.
- Table 4 recomputed from today's file: imitative 29.6 / 5.8 / 13.0 / 35.1 / 16.5 (printed 29.5 / 5.6 /
  13.0 / 35.4 / 16.5); free 45.4 / 7.9 / 11.7 / 25.8 / 9.2 (printed 44.3 / 7.9 / 11.7 / 26.2 / 9.8).
  "Breve or more": 48.0% imitative vs 37.5% free (printed 48.4 vs 37.9). Median rest before a non-opening
  entry: all 6 q, imitative 6 q (as printed); free **2 q** where the text says 4 — a boundary effect, since
  8,530 of the 17,084 free non-opening entries rest exactly 2 quarters (49.9%) and the next value is 4.

**Judgement of the inference.** The printed imitative count is 1,826 below today's; the number of
within-point links in the 32–64-quarter band is 1,603; and 24,664 / 43,753 = 56.37% equals the four-bar
figure §9 names. The data cannot show the printed table's window directly (the file no longer holds it),
but every current fact is consistent with the auditor's reading and none with an alternative: the
population is identical (45,297), the "all" row is identical, only the imitative/free split differs, and
it differs in the direction and by about the amount the four-bar window would produce.

**Verdict: CONFIRMED** — the table's imitative and free rows are stale against the current data; the
four-bar-window explanation is the one the data support.

**Severity: MINOR, agreeing with the auditor's caution.** Every share moves by at most 1.1 points, the
sentence "imitative entries wait longer" survives (48.0 vs 37.5), and the free-entry median's move from
4 to 2 quarters is a knife-edge between two adjacent values, not a change in the music.

*Plain words:* the table's two lower rows were computed before the imitation window was repaired; the
current data put about 1,800 more entries on the imitative side, and the conclusions drawn from the rows
still hold.

## Finding 6 — §10 item 19's syncope range "4.3–7.1" matches nothing

**Restatement.** C 1071 says tactus syncope "4.3–7.1 per 100 notes"; C 608 measures 7.3 / 6.6 / 4.4; P 259
quotes 4.4–7.3.

**Reading.** Confirmed on all three lines. No innocent reading: the old corpus's four-rank figures at C
608–609 are 7.0 / 7.8 / 6.4 / 4.4 (range 4.4–7.8), so 4.3–7.1 is neither the current nor the old range;
the one MIDI movement is 0.17% of the notes and cannot move a per-100-notes rate by 0.2.

**Verdict: CONFIRMED. Severity: MINOR, agreeing.**

*Plain words:* the summary list gives a range for syncopation that neither end of the measurement
supports; the right figures are 4.4 to 7.3.

## Finding 7 — 90.2% vs 90.3% for the diminished triad in first inversion; T 547's denominator

**Restatement.** T 570 and T 616 print 90.2%; C 734 and C 1630 print 90.3% ("9,469 of 10,486 quarters"),
and the ISS-166 card's item 14 says C was corrected from 90.2 to 90.3 on 2026-08-16. T 547 says "of the
3.8% of all sounding time that is triad-above-ceiling" and lists shares summing to 2.22 points.

**Reading.** Confirmed as quoted on every line.

**Recomputation** (`f08_09_slices.pl`, `f07_dim_vintage.pl` on `slices.csv`: Class T, Quality dim, time =
DurTicks summed by Inversion). Today: diminished 10,493.5 quarters = 3.76% of triad time = 2.18% of
sounding time; first inversion 9,463.5 q = **90.18%**, root 5.09%, second 4.72%; slice counts 5,803 /
385 / 507 (the three numbers C 738 says were once mislabelled as quarters — they reproduce). With the
motet's ticks at half weight, which is the frame before the 2026-10-24 re-read, the diminished total is
**10,485.8 quarters — exactly C 1625's figure** — and first inversion is 9,458.2 q = **90.20%**. The
kern files alone give 90.22%. In no frame does the data give 9,469 quarters or 90.3%.

T 547–549: the listed shares (first inversion 1.97, root 0.11, second 0.10, augmented 0.04) are shares
of SOUNDING time (2.18% × 90.2% = 1.97; × 5.1% = 0.11; × 4.7% = 0.10), while "3.8%" is the share of
TRIAD time (T 181). The denominator is misnamed, as the auditor says.

**Verdict: CONFIRMED, with the direction corrected.** The two documents do disagree — but the tension
document's 90.2% is the figure the data support in both frames, and the corpus document's 90.3% (and
the card's 2026-08-16 "correction" to it) is the unsupported one. The round-1 report implied the fix
belongs in T; it belongs in C 734, C 1630 and the ISS-166 card.

**Severity: MINOR, agreeing** (one tenth of a point either way).

*Plain words:* the two documents disagree by a tenth of a point on how often the diminished chord sits in
first inversion; the data side with the tension document's 90.2, so the earlier "correction" of the
corpus document to 90.3 was itself the slip.

## Finding 8 — T 499's 67.8% vs T 503's "the true 68.7%"

**Restatement.** The tension document gives two figures four lines apart for the share of movements that
begin with one voice sounding.

**Reading.** Confirmed: T 499 "67.8% of movements begin with a single voice sounding"; T 503 "95% against
the true 68.7%".

**Recomputation** (`f08_09_slices.pl`: each movement's earliest slice, `Voices` column): **894 of 1,319 =
67.8%** open with one voice sounding (962 = 72.9% open on class U, a single pitch class — C 836's figure,
a different quantity, as the auditor says).

**Verdict: CONFIRMED;** T 499 is right and T 503's "68.7%" is the transposed one. **Severity: MINOR,
agreeing.**

*Plain words:* two lines give two numbers for the same thing; the data say 67.8 is the right one.

## Finding 9 — three counts disagree between C and T with no reason given

**Restatement.** Slices: C 143 says 297,565, T 41 and T 134 say 297,556 (T 64: the re-run moved it; C 100:
the re-run "left every count … unchanged"). Full-window blocks: C 793 says 7,751, T 364 says 7,700. Strict
block share: C 772 says 25.4%, T 372 says 25.5% (T 68: moved by the re-run).

**Reading.** Confirmed on every cited line, including the contradiction between C 100 and T 64 / T 68.

**Recomputation.** `slices.csv` has **297,556** rows (`f08_09_slices.pl`) — T's figure; C 143 and §6.1's
slice column (which the auditor summed to 297,565) are the pre-re-run count. Strict blocks
(`triad_runs.csv`, IsBlock True): 9,026 blocks holding 122,244.8 of 480,259 sounding quarters =
**25.45% → 25.5%** — again T's figure; C 771–772's "9,015 … 25.4%" is the earlier run. All runs hold
58.17% (C 770: 58.2%, unchanged). Full-window blocks: with movement bounds taken from `slices.csv` and a
1,536-tick window required on both sides, I count **7,710** (`f14b_fullwindow.pl`) — nearer T's 7,700
than C's 7,751 but equal to neither; the exact rule for a "full window" is not written down, so this one
stays definition-dependent. Other counts the re-run visibly moved against C's text: triad runs 72,476
(C 770: 72,479), reduced sections 1,805 (C 919: 1,803), evaded suspension cadences 16,727 (C 221: 16,725).

**Verdict: CONFIRMED.** The two documents do disagree, and the data say the tension document is the
current one; the corpus document's C 100 ("every count … unchanged") is contradicted by its own CSVs.

**Severity: MINOR, agreeing** — nine slices, a tenth of a point, and fifty-odd blocks — but the brief's
rule stands: a difference with no stated reason is a defect, and here the reason (C was not re-quoted
after the 2026-10-24 re-run) is now known.

*Plain words:* where the two documents give different counts for the same thing, the tension document
has the newer numbers and the corpus document's claim that nothing moved is not true.

## Finding 10 — event counts differing by one or two between sections

**Restatement.** Escape 1,501 (C 540, T 353) vs 1,502 (C 1933, C 2524, P 241); passing 32,025 (C 535, T 345)
vs 32,023 (C 1933, P 244); other-struck 1,543 (C 539) vs 1,542 (C 2528); repetition runs 54,442 (C 2277),
54,444 (C 2282), 54,443 as the sum of the class rows (C 2285–2291).

**Reading.** Confirmed on every line; 3 + 12,513 + 34,846 + 5,943 + 1,138 = 54,443 as stated.

**Recomputation.** `dissonance_events.csv` (`colcount.pl … Kind`): 223,184 events; **passing 32,025,
escape 1,502, other-struck 1,542**. So the §4 table is off by one on two kinds against today's census
file, §15.6 is off by two on passing, and §18.1 matches on both of its two. Excluding the motet the counts
are 31,981 / 1,500 / 1,540, i.e. the motet contributes 44 / 2 / 2 today; a change of one or two in the
motet's own events at its 2026-10-24 re-read is a plausible, unstated cause of the §4 differences.
`repetition_runs.csv`: **54,444** rows (C 2282 is right; C 2277's 54,442 is not), by class minim 34,846,
semiminim 12,513, semibreve 5,943, fusa 3 (all as printed) and **breve+ 1,139** (C 2291 prints 1,138).

**Verdict: CONFIRMED** — internal inconsistencies, none explained in the text; the data now say which
member of each pair is current. **Severity: MINOR, agreeing.**

*Plain words:* a handful of counts differ by one or two between sections; the files say 1,502 escape
tones, 1,542 other-struck, 32,025 passing tones and 54,444 repeated-note runs.

## Finding 11 — the plan still says fusae off the tactus 99.0%

**Reading.** P 137: "fusae off the tactus 99.0%". C 103–104: "fusae off the tactus 99.6%, not 99.0%"; C 604:
99.6%. Confirmed; the 2026-10-24 correction did not reach the plan.

**Verdict: CONFIRMED. Severity: MINOR, agreeing.**

*Plain words:* the plan carries the pre-correction 99.0 where the corpus document now says 99.6.

## Finding 12 — the plan states two old figures as the present grammar

**Reading.** P 73–74 (the K1 examples): "parallel perfects 6 events in 22,140; struck dissonance on weak
minims 7%" — and also "0 direct tritone/7th leaps", which the auditor did not list; C 895–896 gives 152 in
426,797, C 548–549 gives 5.3%, and C 324–325 gives four direct tritone/seventh leaps. P 337 (question 5):
"The corpus cell is 7%". H 114 (ruling C25.5 as recorded): "The corpus cell is 7%". P 128 and P 245 carry
the current 5.3% and 152 / 426,797. Confirmed. H 114 is the record of a ruling and may stand as history,
as the auditor allowed; P 74 and P 337 carry no "was".

**Verdict: CONFIRMED. Severity: MINOR, agreeing.**

*Plain words:* the plan's example of a hard refusal still uses the small corpus's numbers.

## Finding 13 — 613 vs 614 major-leaning movements; 53 vs 52 movements with a seventh voice

**Restatement (a).** The family table (C 703) says 613 major-leaning movements and C 672 says "1,313
classified movements"; the census (C 658–663) gives Lydian 174 + Mixolydian 346 + Ionian 94 = 614 and
six modes summing to 1,314.

**Reading (a).** The arithmetic is as stated. Footnote (a) at C 694 says "Lydian: 173 movements / 24
works" and is attached to Lydian's major-share cell (C 690); footnote (b) ("Mixolydian: 345 movements")
is attached to Mixolydian's ROOT-MOTION cell only (C 688), not its major share. So the major-share
population is 173 + 346 + 94 = **613** and 613 + 700 = **1,313**: the family table and C 672 are correct
for the quantity they accompany (major share needs triad time; one Lydian movement has none). What is
missing is the footnote marker on the family table and at C 672.

**Verdict (a): CONFIRMED as a missing footnote; the numbers themselves are right.** MINOR, agreeing.

**Restatement (b).** C 269 and C 283 say 53 of 1,319 movements have a rank-6 voice; the census (C 123)
has 47 eight-voice + 5 seven-voice = 52.

**Recomputation (b)** (`f13_ranks.pl` on `ambitus.csv`, one row per voice per movement): 1,319
movements, 6,309 voices, census 2:1, 3:75, 4:499, 5:477, 6:215, 7:5, 8:47 (all as C 123). Movements with
≥ 7 voices: 52. Movements with a voice whose `Rank` is 6: **53**. The extra one is the MIDI motet *Sicut
cervus*, four voices ranked **0, 2, 4, 6** (Treble, Countertenor, Tenor, Bass 1) — the old MIDI channel
scheme C 266 describes ("rank 0 Treble, 2 Countertenor, 4 Tenor, 6 Bass"). The auditor's 47 + 5 assumes
contiguous ranks, which holds for 1,318 movements and not for this one.

**Verdict (b): REFUTED.** The document's 53 is what the data say. (C 269's gloss that the rank-6 row
"described the seventh voice of large-scoring works and nothing else" is a shade loose — one of the 53
is a four-voice motet's bass — but the count is right.)

*Plain words:* 613 is right for the column it sits in and only lacks the footnote the other table has;
53 is right because the one MIDI piece numbers its four voices 0, 2, 4 and 6, so its bass is "rank 6".

## Finding 14 — the §7.2 switch deltas in the prose do not come from the table

**Restatement.** C 804–805: "the per-block deltas are symmetric — simultaneity +0.50 going in, −0.50
coming out; attack density −0.50 in, +0.78 out." The auditor subtracts the table's before / during /
after means (C 796–797: 2.31 → 2.85 → 2.30; 2.59 → 2.01 → 2.79) to get +0.54, −0.55, −0.58, +0.78 and
calls three of the four prose figures wrong.

**Recomputation** (`f14b_fullwindow.pl`: `triad_runs.csv` blocks with a full 1,536-tick window on both
sides, movement bounds from `slices.csv`; 7,710 blocks against the document's 7,751).
- The table reproduces: attack events per semibreve 2.60 / 2.01 / 2.80 (printed 2.59 / 2.01 / 2.79);
  voices attacking together 2.31 / 2.85 / 2.30 (exact); events with ≥ 3 together 41.4% / 60.7% / 41.3%
  (printed 41.5 / 60.7 / 41.4); voices sounding 3.97 / 4.20 / 4.08 (printed 3.96 / 4.20 / 4.08).
- The per-block deltas, taken as the sentence says, block by block: simultaneity going in **median
  +0.51** (mean +0.54), coming out **median −0.50** (mean −0.55); attack density going in **median
  −0.50** (mean −0.59), coming out **median +0.78** (mean +0.79).

The prose figures are the **medians of the per-block deltas** — all four, to the hundredth (the +0.51
would be +0.50 on the document's own 7,751-block set, or is a rounding of it). The auditor compared the
prose with a different statistic, the difference of the pooled means, which the sentence does not claim
to give. The one thing the sentence omits is the word "median".

**Verdict: REFUTED.** The document is right under its own words; the auditor erred by substituting
differences of means for "per-block deltas".

**Severity: none** (no defect); if anything, a one-word clarification ("median per-block deltas").

*Plain words:* the sentence reports the typical change block by block; the auditor computed the change
in the averages instead, which is a different number, and the typical block-by-block change really is
half a voice and 0.78 of an attack.

## Finding 15 — four stale pieces of text inside the corpus document

**Reading.** C 20 "nine defects" vs C 29 "the technique that found all seven": confirmed (the list at C
20–26 has nine items). C 1271 "The 56.4% §9 entry-participation figure" vs C 944's 60.6%: confirmed
(56.4% is the four-bar figure C 945 names as superseded). C 1441 "(§1 caveat 4)" vs §1's three caveats at
C 129–138: confirmed. C 1545 "climbing monotonically from 3.62 to 4.06" vs the series at C 1542
(3.62, 3.61, 3.65 …): confirmed, the second value dips.

**Verdict: CONFIRMED. Severity: MINOR, agreeing.**

*Plain words:* four sentences were not re-read after the numbers near them changed.

## Finding 16 — §10 sentences firmer than their figures

**Reading.** Item 11 (C 1051–1052) "its low point is its cadence note" vs C 388 min-at-final 45.9% for
outer-bottom: confirmed, under half. Item 36 (C 1132–1133) "thirds and fifths lean down" vs C 996–997
"major thirds lean down … minor thirds and steps are balanced": confirmed. Item 13 (C 1054) and C 439 "a
9th to a 10th" for a median of 14 semitones (12 at the top): confirmed loose — 12 is an octave, 14 a major
ninth; C 442 shows "a 9th to a 10th" (14–16 semitones) is the old corpus's description. C 706 "about
fifteen standard errors": 20.7 / 1.4 = 14.8 as a ratio to one group's error; the error of the difference
is √(1.4² + 1.3²) = 1.9, giving about eleven — confirmed as overstated. P 200 "chain cap 4 now measured"
vs C 905–907 max 7: confirmed loose. C 1462 "roughly eight to one": 87.8 / 11.9 = 7.4 on the combined
reading and 89.3 / 10.3 = 8.7 on the written reading, both given in the same paragraph — I would not count
this one; "roughly eight" is a fair word for a ratio that sits between 7.4 and 8.7 depending on the
reading.

**Verdict: CONFIRMED** (five of six sub-items; the sixth is fair wording). **Severity: MINOR, agreeing.**

*Plain words:* several summary sentences round a tendency up into a rule; the figures beside them are
right, the words are a little too firm.

## Finding 17 — three small reference errors in the handoff (plus caveat 9)

**Reading.**
- H 39 "15 sections plus a 40-item" list vs C 2036 (§16), C 2320 (§17), C 2441 (§18); H 73 itself cites
  §17 and §16.10. Confirmed.
- H 64 "the raw loader double-counts those five Masses (ISS-163)". `ISSUES.md` line 3350 heads ISS-163 as
  the 4/4 metric-classifier defect — but the same card, at lines 3380–3388, records "a second defect of
  the same class, found the same way and fixed the same day": the tension analyzer "called the raw corpus
  loader instead of the merged one, so it measured the five contested Masses twice … Fixed by making
  `CorpusLoader.LoadAll` merge by default". The double-count is documented under ISS-163. The auditor
  read the header and not the card. **This sub-item is REFUTED.**
- H 264 major triad "8.20 / 10.20 / 11.10 … by inversion" vs T 560–562 root 8.20, first 11.10, second
  10.20; the minor row (8.60 / 10.60 / 11.50) is in true inversion order. Confirmed: the major row is in
  ascending order, not inversion order, while labelled "by inversion".
- H 275–279 caveat 9 ("cadence arrivals are restruck rather than tied in these transcriptions …
  Missa Nasce's second soprano is on MIDI channel 11") vs C 134–138 ("transcription facts and are gone
  with it … held anticipation … is now measured: 20 events in 9,806"). Confirmed stale.

**Verdict: CONFIRMED on three sub-items, REFUTED on the ISS-163 attribution.** **Severity: MINOR,
agreeing.**

*Plain words:* three small slips stand (the section count, the order of one row of numbers, an old
caveat about the MIDI files); the issue number the auditor queried is in fact the card that records the
fix.

## Finding 18 — "18.9 times" and the two inter-cadence medians (observations)

**Reading.** C 37 "a corpus 18.9 times the size"; T 10–11 "1,319 movements against the 37 … a factor of
18.9". By movements 1,319 / 37 = 35.6; by notes 670,523 / (34,325 dropped + about 1,140 in the motet,
0.17% per T 62) = 670,523 / 35,465 = 18.9. Confirmed: the ratio is a note ratio placed beside a movement
count. T 249 and T 475 "7,056 spans … median 28 quarters"; C 252 "median 32 quarters (n = 8,530)"; C 1300
"9,804 spans … median 32".

**Recomputation** (`f18_gaps.pl` on `cadences.csv`, suspension cadences with Evaded = False, gaps between
consecutive completed cadences of one movement): 9,806 completed, 16,727 evaded; **8,530 gaps, median 32,
p10 12, p90 88, max 300** across 1,276 movements — C 252 and C 1300 exactly; gaps of 4 to 64 quarters
inclusive: **7,053, median 28** (T: 7,056 and 28). Both documents are right for their own populations.

**Verdict: CONFIRMED as observations; not a defect** (the auditor did not call it one). **Severity:
none.**

*Plain words:* "18.9 times" counts notes, not pieces; and the two "median gap between cadences" figures
are both right, one over all gaps and one over gaps between one bar and eight bars long.

---

## Summary

| finding | verdict | severity |
|---|---|---|
| 1 — "median five bars" for 20 quarters | CONFIRMED (median 20 q = 2.5 bars; floor 16 q fixes the unit) | MATERIAL, agreeing |
| 2 — H §6/§7 quote the 37-movement corpus | CONFIRMED (every figure; no "was" marker anywhere in §6–§7) | MATERIAL, agreeing |
| 3 — §13.1's "13.2 per movement", "687 evaded" | CONFIRMED (687 vs 16,631 in the table it cites; today 16,727) | MATERIAL for the sentence, agreeing |
| 4 — prose under Table 1 | CONFIRMED (table reads 2.54–2.63 / 3.43 / 3.05) | MINOR, agreeing |
| 5 — Table 4 at the retired four-bar window | CONFIRMED (file reads 26,490 / 18,807; flag follows the eight-bar clustering; printed split matches a four-bar window) | MINOR, agreeing |
| 6 — syncope "4.3–7.1" | CONFIRMED | MINOR, agreeing |
| 7 — 90.2 vs 90.3; T 547's denominator | CONFIRMED, direction reversed: data give 90.2 in both frames; C 734 / C 1630 / the card's correction are the stale side | MINOR, agreeing |
| 8 — T 499 67.8% vs T 503 68.7% | CONFIRMED; 67.8% (894 of 1,319) is right | MINOR, agreeing |
| 9 — slices, full-window blocks, block share | CONFIRMED; data side with T (297,556; 25.5%); C 100's "unchanged" is false; full-window count definition-dependent (7,710 here) | MINOR, agreeing |
| 10 — one-off count differences | CONFIRMED; data: passing 32,025, escape 1,502, other-struck 1,542, runs 54,444, breve+ 1,139 | MINOR, agreeing |
| 11 — fusae 99.0% in P | CONFIRMED | MINOR, agreeing |
| 12 — old K1 examples, "7%" cell | CONFIRMED (also P 74's "0 tritone/7th leaps"; current is 4) | MINOR, agreeing |
| 13 — 613 / 1,313; 53 vs 52 | (a) CONFIRMED as a missing footnote, numbers right; (b) REFUTED — 53 is right, the motet is ranked 0/2/4/6 | MINOR, agreeing |
| 14 — §7.2 switch deltas | REFUTED — the prose gives the medians of the per-block deltas (+0.51 / −0.50; −0.50 / +0.78), as it says | none |
| 15 — four stale sentences | CONFIRMED | MINOR, agreeing |
| 16 — firmer than the figures | CONFIRMED on five sub-items; "roughly eight to one" is fair wording | MINOR, agreeing |
| 17 — handoff references | CONFIRMED on "15 sections", the major-triad order, caveat 9; REFUTED on ISS-163 (the card records the loader fix) | MINOR, agreeing |
| 18 — 18.9× and the two medians | CONFIRMED as observations; both medians reproduce exactly (32 over 8,530; 28 over 7,053) | none |

**Side facts the recomputation turned up** (not round-1 findings; for the card): the 2026-10-24 re-run
moved several counts the corpus document still prints — slices 297,565 → 297,556, triad runs 72,479 →
72,476, blocks 9,015 → 9,026 (25.4% → 25.5%), reduced sections 1,803 → 1,805, evaded suspension cadences
16,725 → 16,727, escape 1,501 → 1,502, other-struck 1,543 → 1,542, diminished-triad time 10,485.8 →
10,493.5 quarters — so C 100's sentence that the re-run "left every count and every headline figure
unchanged at printed precision" should be withdrawn, and the ISS-166 card's item 14 (90.2 → 90.3) should
be reversed.

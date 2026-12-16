# Independent audit, round 2 — verifier `position-in-span` (2026-10-24)

## Header

**Task.** Adversarial verification of the twenty-six findings in `round1\position-in-span.md` against
`Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` §13 (lines 1281–1600), §10 items 38–40 and §5 lines 605–608.
Raw CSVs only (`Tools\PalestrinaCorpus\Results\`): `notes.csv`, `positional_spans.csv`,
`positional_duration_mix.csv`, `positional_entries.csv`, `positional_arrivals.csv`, `positional_texture.csv`,
`positional_crotchet_episodes.csv`, `positional_suspension_preparations.csv`, `tie_ambiguity_pairs.csv`,
`cadences.csv`, `phrases.csv`, `imitation_entries.csv`. The round-1 auditor's scripts were not opened.

**Scripts** (all in `Tools\PalestrinaCorpus\IndependentAudit\round2\position-in-span\`, own code; each writes a
`*_out.txt` beside it):
- `common.pl` — CSV reader (BOM stripped), span loader, the three boundary conventions (A next span, B ending
  span, S closed-interval binary search), decile and bucket rules.
- `scan.pl` — one pass over notes.csv: per-movement bar length from the Beat column, extents, duration
  histogram; writes `file_meta.csv` (1,204 movements in 4/2, 114 in 3/2, 1 in 2/2).
- `boundary.pl` — finding 7: the four lookup conventions tested against the analyzer's own Decile/Bucket
  columns on every row of three files; per-boundary-tick consistency.
- `durmix.pl` + `cells.pl` — tables 1, 2 and 7 recomputed from notes.csv under A, B, S and H (= S with the
  motet simulated at half scale, the pre-2026-10-24 frame); written and tie-merged readings; two syncope rules
  × two weak-minim rules; own crotchet-episode detector; writes `my_duration_mix.csv`.
- `entries.pl`, `imitflag.pl` — table 4 (findings 16, 17).
- `tiepairs.pl` — §13.1.1 (findings 4, 5, 6).
- `cadalt.pl`, `cadmed.pl` — §13.1 (findings 1, 2, 18).
- `spans_check.pl` — findings 3, 10.
- `preps.pl`, `motetpreps.pl` — table 3 (findings 13, 14, 15).
- `arrivals.pl`, `arrivals2.pl` — table 5 (findings 18–22).
- `texture.pl` — table 6 (finding 23).

**One result that explains eight findings.** The motet *Sicut cervus* was re-read in original values on
2026-10-24; before that its ticks were worth half as much music. Simulating that old frame for the motet alone
(its durations and distances halved, its decile floor doubled; everything else unchanged) reproduces, EXACTLY,
the printed table 1's fourteen note counts and all five of its "off" shares, the three by-position n and the
8.5, the "366 spans", the "20,756 episodes" and the 2–4 rate of 0.8, the "53.4%", the general-pause "0.8%",
and the "2–4 = 31.7%" of table 3. §13's text therefore rests on the run BEFORE today's re-read, not on today's
CSVs as the audit brief assumes. None of those figures is a copying or arithmetic error; all are stale by one
re-run, and none moves a conclusion.

**Verdict counts.** CONFIRMED 21 · REFUTED 1 (finding 21) · UNDECIDED 2 (findings 12, 22) · observations, not
defects 2 (findings 25, 26 — 26 with a one-line caption fix).

---

## The findings, one block each

### Finding 1 — the four boundary alternatives (lines 1295–1297)
**Restatement.** The document gives 93.8 / 31.8 / 13.2 / 23.5 boundaries per movement for four cadence
definitions "measured before the ruling"; the auditor says today's `cadences.csv` gives 48.8 / 17.7 / 7.7 /
12.9 and that the bold 13.2 contradicts the 7.7 three lines later.
**Recomputation.** Distinct arrival ticks per movement over 1,319: all cadences 48.7, suspension incl. evaded
17.4, suspension not evaded 7.4, phrase-final 12.8 (48.8 / 17.7 / 7.7 / 12.9 over the movements having any);
counting every cadence row instead: 54.0 / 20.1 / 7.4 / 13.4. The median gaps in whole measures are 1 / 2 / 4
/ 3 as printed. No population or denominator reaches 93.8; the motet's 112 rows cannot move a per-movement
rate by a factor of two.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree): the paragraph is labelled as pre-ruling and the result
paragraph follows, but it never says the alternatives were measured on a different corpus state, and its own
chosen alternative (13.2) disagrees with its own result (7.7).
**Plain words.** The four comparison numbers come from an older measurement and cannot be got from today's
data; the medians can.

### Finding 2 — "the 687 evaded arrivals" (line 1297)
**Restatement.** 687 printed; table 5 and the file say 16,631 / 16,633.
**Recomputation.** `positional_arrivals.csv` holds 16,633 evaded arrivals (36 in the motet); `cadences.csv`
holds 16,727 evaded suspension rows. 687 is consistent with a 37-movement corpus, not with this one.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree). **Plain words.** The sentence still carries the small
corpus's count.

### Finding 3 — "366 spans" below the decile floor (line 1309)
**Restatement.** 366 printed; the file flags 365; the floor is 8 quarters for every movement, not "one bar".
**Recomputation.** 365 spans have DurQuarters < 8 and the flag equals that test on all 9,804 spans. The motet
has exactly one span of 8–15 quarters (12 quarters, ticks 56,064–58,368); at half scale it was 6 quarters and
fell below the floor — so 366 is the pre-2026-10-24 count. A floor of one bar of each movement's own metre
flags 362 (the 114 movements in 3/2 have 8 flagged, 5 of them shorter than their 6-quarter bar). 3.7% holds
(3.72 / 3.69).
**Verdict.** CONFIRMED (stale by one re-run; the "one bar" wording is loose for 3/2). **Severity.** MINOR
(agree). **Plain words.** The count is one off because the motet was re-read today; the percentage is
unchanged.

### Finding 4 — 70,319 pairs and 1,237 cantizans pairs (lines 1332, 1339)
**Recomputation.** `tie_ambiguity_pairs.csv` has 70,321 rows (133 in the motet; 70,188 without it); cantizans
at arrival 1,236 (1.76%); suspension 1,032 (1.47%); at a cadence 8,233 (11.71%). Neither printed count is
today's, the motet-excluded count, or explicable by the half-scale frame (the pairs are tick-contiguity
facts that do not change with scale).
**Verdict.** CONFIRMED. **Severity.** MINOR (agree). **Plain words.** Two counts drifted by 2 and 1; no share
moves.

### Finding 5 — the metre discriminator (lines 1335–1337)
**Restatement.** The document says the second note of a repeated pair falls on "beat 1 22.2%, beat 3 23.6%,
… off-grid 49.9%", and reads this as "the two strong minims or off the tactus — not at a barline"; the
auditor says beat 3 is the first WEAK minim and the 49.9% is mostly beats 5 and 7, which are on the tactus.
**Recomputation.** SecondBeat: 1 = 22.20%, 2 = 1.47%, 3 = 23.65%, 4 = 2.71%, not-1-to-4 = 49.98%, of which
beats 5 and 7 are 45.87 points. The analyzer's own `SecondOnStrongQuarter` flag is True for every beat-1 row
and every beat-5 row of a 4/2 bar (13,558) and False for all 16,630 beat-3 rows — the file itself says beat 3
is not strong. On the tactus: strong minims 41.5% (42.8% if 3/2's beat 5 is called strong), weak minims
50.2% (48.9%), off the tactus 8.3%, and at the barline 22.2%. The sentence would have been true in the old
4/4 transcription, where "beat 1 and 3" were the two strong minims and anything off the beat was off the
tactus; the numbers were refreshed for the 4/2 frame and the sentence was not.
**Verdict.** CONFIRMED. **Severity.** MATERIAL for the sentence (agree): a reader would conclude restrikes
avoid barlines, when 22% sit on one and half sit on weak minims. The subsection's conclusion (restrikes are
genuine, settled by the kern ties) does not depend on it.
**Plain words.** "Beat" in this table counts quarters, so beat 3 is the weak half of the first semibreve, and
the sentence reads the numbers as if beats were minims.

### Finding 6 — "a duration the corpus does not write: 15.1%" (line 1341)
**Recomputation.** `MergedIsStandardValue` is False for 10,593 pairs = 15.06%. Its "standard" set is {2, 3,
4, 6, 8, 16} quarters; it marks 12 quarters (2,014 pairs) and 24 quarters (256 pairs) as unwritten, while
`notes.csv` writes the dotted breve 2,107 times and the 24-quarter value 507 times. Counting those two as
written: 8,323 pairs = 11.84%. (Counting literally every duration that occurs — including 5 quarters, written
3 times, and 40 quarters, written once — gives 3.93%, which is not a reasonable reading.)
**Verdict.** CONFIRMED: the phrase is false for 2,270 of the 10,593 pairs. **Severity.** MINOR (agree with
the auditor's implicit call): the discriminator is re-reported for interest and the subsection's conclusion
no longer rests on it. **Plain words.** The test forgot that a dotted breve is a real written value.

### Finding 7 — the span lookup is path-dependent (table 1 and lines 1388, 1400–1402, 1501, 1563–1564)
**Restatement.** A note that begins exactly at an arrival tick ends one span and starts the next; the auditor
says the analyzer assigns it to whichever span a closed-interval binary search visits first, arbitrarily per
arrival, and that only this reproduces the file.
**Recomputation.** (i) 31,349 notes begin at one of the 8,528 interior boundary ticks (63 of them in the
motet). (ii) I wrote a plain binary search over closed intervals [start, end] with a floor midpoint (S) and
two consistent conventions (A: the note starts the next span; B: it ends its span). Tested against the
analyzer's own Decile and Bucket columns: S reproduces 45,297 of 45,297 phrase entries, 20,680 of 20,680
crotchet episodes and 26,519 of 26,519 suspension preparations (positioned at the dissonance tick); A fails on
866 / 481 / 654 rows, B on 565 / 304 / 383. (iii) Within one boundary tick every row goes the same way (0
mixed ticks among 1,244 / 702 / 998; on the 217 ticks that appear in two files the files agree, never
disagree), and different ticks go different ways: 723 ticks send their entries to the ending span, 521 to the
next. (iv) Recomputing all 224 cells of `positional_duration_mix.csv` from notes.csv: S reproduces every cell
exactly (n, four shares, mean); A and B reproduce the 128 cells the boundary does not touch. The disputed
cells:

| cell | A (next span) | B (ends its span) | S = file |
|---|---|---|---|
| decile 0 n / mean | 66,036 / 3.348 | 35,834 / 2.724 | 47,535 / 3.052 |
| decile 9 n / mean | 45,769 / 2.571 | 81,221 / 3.528 | 69,491 / 3.438 |
| 0–2 n; semibreve+ / minim / crotchet / quaver; mean | 1,806; 0.0 / 0.0 / 91.1 / 8.9; 0.956 | 38,533; 61.2 / 31.0 / 7.4 / 0.4; 4.581 | 26,374; 61.3 / 29.0 / 9.1 / 0.6; 4.821 |
| 8+ n / semibreve+ | 539,062 / 29.81 | 508,860 / 28.00 | 520,561 / 28.73 |

The analyzer sends 11,701 boundary notes (47,535 − 35,834) to the next span and the other 19,648 to the
ending span. Deciles 1–8 and the 2–4 / 4–8 buckets are identical under all three. Table 7's episode rates
inherit it (decile 0: A 2.71, B 2.96, file 2.87; decile 9: 1.78 / 1.94 / 1.84; bucket 0–2: A 15.89, B 2.78,
file 2.91), as do table 4's decile ends. The document's own description of the 0–2 band ("the arrival note,
held", lines 1393–1394) is convention B; under B decile 0's mean is 2.72 against a body of 2.54–2.64, so
**"Decile 0 is also slow (3.06)" does not survive the document's own reading** (under A it would be 3.35).
**Verdict.** CONFIRMED. The file's cells can be reproduced only by imitating the search; no consistent rule
gives them. **Severity.** MATERIAL (agree) for the decile-0 sentence, the 0–2 n and the decile-9 mean; the
section's headline (flat deciles, sharp distance buckets) survives under both conventions.
**Plain words.** Notes that sit exactly on a cadence are counted sometimes with the music before it and
sometimes with the music after, depending on where a search happens to land, so the first and last tenths of
the span and the "last two quarters" cell are a blend of two different measurements.

### Finding 8 — table 1's n and five shares are stale (lines 1370–1383)
**Recomputation.** Today (S): the n differ from the printed ones by 1–228 as the auditor says. With the motet
simulated at half scale (H), ALL fourteen printed n reproduce exactly (47,535 … 69,487; 26,401 / 18,703 /
59,732 / 520,333) and the five disputed shares round to the printed digits (decile 4 quaver 1.55 → 1.6; 2–4
minim 74.76 → 74.8, quaver 6.79 → 6.8; 4–8 semibreve+ 47.48 → 47.5, crotchet 20.48 → 20.5).
**Verdict.** CONFIRMED: the printed table is the frame before today's re-read. **Severity.** MINOR (agree).
**Plain words.** The table was right before the motet was re-read this morning; it has not been refreshed.

### Finding 9 — prose under table 1 (lines 1387–1388)
**Recomputation.** Deciles 1–8 mean 2.538–2.636 today, 2.536–2.633 in the old frame (printed 2.52–2.61);
decile 9 3.438 / 3.435 (printed 3.49); decile 0 3.052 / 3.049 (printed 3.06). Neither frame gives the prose.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree). **Plain words.** The commentary is older than the table
under it.

### Finding 10 — "420 declamatory-opening movements" (line 1399)
**Recomputation.** 315 movements carry the Declamatory flag; all 2,357 of their spans are flagged and no
other span is; the flag always sits on the opening span. 420 matches nothing in today's file or the
motet-excluded file. The "excluded" rows move deciles by at most 1.2 points, so "changes nothing
structurally" holds.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree). **Plain words.** The count is from an older run.

### Finding 11 — by-position n and the 8.5 (lines 1400–1402)
**Recomputation.** Today (S): n = 135,432 / 376,526 / 111,192; outer-bottom decile 9 crotchet-or-shorter
8.36. Old frame (H): n = 135,428 / 376,519 / 111,191 — exactly the printed ones — and 8.48 → 8.5. The middle
figure of each "a → b → c" is decile 4; the outer-top peak is 27.71 at decile 7, as the auditor says.
**Verdict.** CONFIRMED (stale by one re-run). **Severity.** MINOR (agree). **Plain words.** Same cause as
finding 8.

### Finding 12 — the syncope definition as printed (table 2; §5 lines 607–608)
**Restatement.** The auditor says the file's rates reproduce only for "a note of a semibreve or longer
beginning on a weak minim", while the printed words "onset on the weak minim, lasting across the strong one
that follows" also admit the dotted minim.
**Recomputation.** All 224 syncope cells of the file reproduce exactly under the narrow rule with a
metre-aware weak minim (4/2: quarters 2 and 6; 3/2: 2 and 4); the rule that also admits the dotted minim
(duration > one minim) reproduces none. Under that broader rule the written deciles are 10.13 8.79 7.67
8.93 8.12 9.54 9.50 10.91 11.42 7.42 and the buckets 0.15 / 10.64 / 17.52 / 8.72 (tie-merged 13.75 11.71
9.76 10.98 9.85 11.36 11.16 12.01 11.73 7.25; 0.21 / 12.01 / 15.72 / 10.81); the "factor of 2.6" becomes
2.0; the shape (peak at 4–8, near zero at 0–2, flat deciles) is the same.
**Where the document may be right.** "Lasting across the strong one that follows" has two readings. If
"across" means across the strong minim's ONSET, a dotted minim on the weak minim qualifies (the auditor's
reading). If it means across the whole strong MINIM — a two-quarter unit, so the note must still be sounding
when that minim ends — only a semibreve or longer qualifies, which is exactly what the analyzer counts. Both
are natural English and both are defensible musically.
**Verdict.** UNDECIDED: the wording does not pin the threshold, and the analyzer's rule is one of its two
readings. **Severity.** MATERIAL for the wording, as the auditor implies: anyone re-implementing the measure
from the words may land a third higher (10.1 against 7.5 per 100), and §5's 7.3 / 6.6 / 4.4 feed the same
rule. The fix is one clause: "a semibreve or longer beginning on a weak minim".
**Plain words.** The numbers count only notes at least a semibreve long; the sentence can be read either to
mean that or to include the shorter dotted note.

### Finding 13 — cadential / body n (lines 1446–1447)
**Recomputation.** Written reading: cadential 17,074, body 8,425 (printed 17,073 / 8,426); the motet's rows
are 34 / 19, so its exclusion does not explain a ±1. Shares agree to 0.1.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree). **Plain words.** One suspension changed sides.

### Finding 14 — "87.8% sung" (line 1453; §13.9; §10 item 39)
**Recomputation.** 23,267 of 26,519 = 87.737%, which rounds to 87.7; the motet contributes 50 sung of 57 and
its exclusion leaves 87.737%; at half scale none of its rest-entered rows would flip (their gaps are a minim
or longer). 88.5 − 87.74 = 0.76 ("seven-tenths" is nearer eight), and 87.74 / 11.88 = 7.4 to one.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree) — within tolerance, wrong last digit.
**Plain words.** The headline should read 87.7, not 87.8.

### Finding 15 — rest-entered share by position (lines 1477–1481)
**Recomputation.** Combined reading, deciles: 30.33 19.32 16.41 13.70 13.51 15.36 12.80 10.86 5.74 8.67 on
n = 798 1,273 1,645 1,795 1,791 2,631 2,696 2,881 4,917 4,974 (printed 29.7 … 11.0 … 8.8). Buckets today:
0–2 = 32.04 (273/852), 2–4 = 40.82 (20/49), 4–8 = 6.21 (509/8,193), 8+ = 13.74 (2,260/16,443). With the
motet at half scale its 14 sung preparations at 4–8 quarters sit in the 2–4 bucket: 2–4 = 20/63 = 31.75 →
31.7, 8+ = 13.76 → 13.8 — the printed bucket row exactly. Decile 0's 29.7 is not the motet (it has one
decile-0 row, sung; 30.36 without it).
**Verdict.** CONFIRMED (buckets stale by one re-run; decile 0 older). **Severity.** MINOR (agree): the
sentence "concentrated in both the 0–2 and 2–4 bands" stands on 49–63 events and today's 40.8 strengthens
rather than weakens it; the table should show the n.
**Plain words.** The 2–4 figure is based on about fifty suspensions; today's data make it larger, not
smaller.

### Finding 16 — table 4's imitative / free split and the free median (lines 1493–1499)
**Recomputation.** `positional_entries.csv`: Imitative True 26,490, False 18,807 (motet excluded 26,444 /
18,784). The flag is close to "the entry's imitation cluster has two or more members" (agrees on 43,227 of
45,297); no cluster rule I tried gives 24,664 (26,331 / 19,839 / 15,618 / 25,788 / 18,570 / 12,230). Current
rows: imitative 29.6 / 5.8 / 13.0 / 35.1 / 16.5, free 45.4 / 7.9 / 11.7 / 25.8 / 9.2; breve-or-more 48.0 /
37.5. Median rest before a non-opening free entry (n = 17,084): 0.08% are under 2 quarters, 49.93% exactly 2,
50.01% at most 2 — both middle values are 2, so the median is 2 under every convention (not quite the
auditor's "exactly 50 / 50": thirteen entries decide it). Under the PRINTED split the free row's ≤ minim share
was 44.3 of a 90.2 non-opening share = 49.1%, below half, so its median was 4: the printed "free 4" was
consistent with the printed table; both are stale.
**Verdict.** CONFIRMED. **Severity.** MATERIAL as printed (agree): one minim against one semibreve is a
doubling, and the seam planner reads it. But the statistic is a knife edge — half of all free entries follow
a rest of exactly one minim — and the document should say that rather than quote a median that flips on
thirteen entries.
**Plain words.** Free entries do not wait a semibreve; half of them wait exactly one minim, and the median
sits on that pile.

### Finding 17 — entry decile shares (line 1501)
**Recomputation.** 18.12 11.57 9.70 9.65 7.61 10.95 8.90 8.52 7.21 7.78 on n = 43,077 (motet excluded: 10.94
at decile 5). Decile 5 prints 11.1; 10.95 rounds to 10.9 or 11.0. Deciles 0 and 9 inherit finding 7.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree). **Plain words.** One decile is 0.15 off.

### Finding 18 — evaded n = 16,631 (line 1507)
**Recomputation.** 16,633 in the file (motet 36). Not explained by the motet's exclusion; a half-scale
cadence count for the motet is not recoverable.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree). **Plain words.** Two arrivals off.

### Finding 19 — row 1 of table 5, "[−1 minim, +1 breve] 72.7% / 62.9%" (line 1508)
**Recomputation.** Phrase entries (phrases.csv) relative to each arrival, resolved / evaded: [−2,+8] 77.91 /
66.52 (this is what the file's nearest-entry column is filled for); [−1,+8] 71.97 / 63.40; [−2,+8) 75.28 /
61.57; [−2,+4] 63.89 / 50.25; [−4,+8] 80.13 / 74.15; [−1,+4] 53.31 / 45.44; [−2,+16] 85.96 / 84.83; (0,+8]
66.70 / 56.74; imitation entries only [−2,+8] 76.73 / 65.26; [−2,+8] with the cadence's own cantizans and
tenorizans voices excluded 66.20 / 46.31; with the entry at offset 0 excluded 73.37 / 61.55; both exclusions
59.21 / 37.89. None gives 72.7 / 62.9, and the motet's 56 arrivals cannot bridge five points.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree): no later sentence uses the row. **Plain words.** The
first row of the table cannot be reproduced under any window tried; it should be re-run or dropped.

### Finding 20 — "53.4% within a semibreve" (line 1509; §13.9; §10 item 40)
**Recomputation.** 5,227 of 9,806 = 53.30% (the file's flag agrees row by row), which rounds to 53.3. In the
old frame the motet's "semibreve" was 768 ticks = 8 original quarters; 5 more of its 20 resolved arrivals
then qualify: 5,232 / 9,806 = 53.36 → 53.4. Evaded: 7,213 → 43.37 (old frame 7,226 → 43.44), both print 43.4.
**Verdict.** CONFIRMED (stale by one digit, old frame). **Severity.** MINOR (agree). **Plain words.** Today's
value is 53.3.

### Finding 21 — "nearest entry offset, median +2.0 / +0.0" (line 1511)
**Restatement.** The auditor says the file's nearest-entry rule gives a median of 2 for both resolved and
evaded arrivals, that 0 / 0 results only if arrivals without an entry count as 0, and therefore that the
printed pair cannot come from one rule.
**Recomputation.** The file's column is the nearest entry by absolute offset within [−2, +8] quarters, ties
to the earlier (my rule agrees on 26,433 of 26,439 rows); its median is 2 / 2, as the auditor found. But the
commissioning spec (table 5, item (a)) defines the measurement over the window [arrival − 2 quarters, arrival
+ 4 quarters]. Over arrivals that have an entry in THAT window, both the earliest entry and the nearest entry
give **resolved median +2 (n = 6,265: offsets −2: 1,990, −1: 1, 0: 1,114, 2: 2,680, 4: 475 — the cumulative
count reaches half only at +2) and evaded median 0 (n = 8,358: −2: 1,496, −1: 459, 0: 2,284 — half is reached
at 0)**. One rule, the spec's own window, yields the printed pair.
**Verdict.** REFUTED. The auditor tried only the file's [−2, +8] window; the document's figures follow from
the window its commission names. Two caveats remain, neither a defect of the figures: the row's label does
not state the window (and the file's same-named column uses a different one), and the resolved median is
within 28 arrivals of flipping to 0. **Severity.** MINOR for the labelling.
**Plain words.** Measured the way the commission asked — entries from half a bar before to a semibreve after —
the typical entry after a resolved cadence is one minim late and after an evaded one is on the beat, as
printed.

### Finding 22 — "general pause within a semibreve after: 0.8% / 0.3%" (line 1512; §13.9; §10 item 40)
**Recomputation.** From notes.csv, the file's GeneralPause flag reproduces on all 26,439 rows when the test is
"all voices silent at some instant in the CLOSED interval [arrival, arrival + 4 quarters]": 73 resolved
(0.74%) / 56 evaded (0.34%). Strictly inside the open interval: 0 resolved (0.00%) / 54 evaded (0.32%). Of the
73 resolved, all 73 are silences that begin exactly four quarters after the arrival, and 16 of them are
movements that end at or before that instant; of the 54 evaded, 36 are movement ends, leaving 18 pauses
inside a movement (0.11%). In the old frame the motet (semibreve = 8 original quarters) adds one resolved
case: 74 / 9,806 = 0.755 → 0.8, the printed digit; today the closed reading gives 0.7.
**Where the document may be right.** "Within a semibreve after" can include the instant one semibreve after
(the closed reading, which is the analyzer's); the spec's "at any instant within one semibreve after" reads
the same way. Under it the figure is a real count, not an artifact — except for the 16 movement endings,
which are not pauses after a cadence under any reading.
**Verdict.** UNDECIDED on the endpoint (two reasonable readings, 0.7 versus 0.0); the inclusion of movement
endings is a genuine looseness. **Severity.** MINOR (agree with the auditor's tenor): "near zero" holds under
every reading, and the 0.8 is the old frame's digit.
**Plain words.** Almost every "general pause" counted here is a rest that begins exactly one semibreve after
the cadence, and some are simply the end of the piece; the conclusion that true pauses are nearly absent is
right either way.

### Finding 23 — "climbing monotonically from 3.62 to 4.06" (line 1545)
**Recomputation.** Time-weighted voices per decile over the 9,439 spans at or above the floor, recomputed from
notes.csv: 3.621 3.603 3.646 3.718 3.769 3.812 3.868 3.896 3.945 4.058 — identical to the file; at arrival
4.094, one minim later 4.522. The first step falls, and the table's own second cell should print 3.60, not
3.61. The motet's 20 spans cannot lift 3.603 above 3.621 in any frame.
**Verdict.** CONFIRMED. **Severity.** MINOR (agree). **Plain words.** The curve dips at its second point
before climbing.

### Finding 24 — "20,756 episodes" and the 2–4 rate 0.8 (lines 1557, 1564)
**Recomputation.** My own detector (a maximal run of three or more notes of a quarter or shorter inside one
phrase) finds 20,680 episodes in the 1,276 movements with a boundary — exactly the file's row count — and
20,779 corpus-wide; 21 are in the motet. At half scale the motet's "quarter or shorter" was two original
quarters or shorter, and the same detector then finds 97 episodes in it: 20,680 − 21 + 97 = 20,756, the
printed figure exactly. The 2–4 rate: today 139 / 18,623 = 0.746 → 0.7; old frame 142 / 18,703 = 0.759 → 0.8.
**Verdict.** CONFIRMED (stale by one re-run). **Severity.** MINOR (agree). **Plain words.** The count was
right until this morning's re-read of the motet.

### Finding 25 — "lower voices are slower at every position" (line 1402)
**Judgment.** On the measure the sentence quotes (crotchet-or-shorter share) the bottom voice is lowest at
all ten deciles; but the internal voices are NOT always between the two (decile 3: internal 23.43 against
outer-top 22.53; decile 2 a tie), and on mean duration the top voice is longer than the internal voices at 8
of 10 deciles. The printed figures are right; the sentence is right for the bottom voice and loose about a
gradient. **Verdict.** Observation, not a defect (agree). **Severity.** none. **Plain words.** The bass is
the slow voice; the top and inner voices trade places.

### Finding 26 — captions (lines 1361, 1487, 1507, 1539)
**Judgment.** Table 4's "every phrase entry" is 45,297 of the corpus's 45,719 phrases (the 422 in the 43
boundary-less movements are absent); table 5's evaded n is 16,633 of 16,727 evaded suspension rows (94
absent for the same reason). Table 6's floor restriction IS stated at §13.1 ("deciles are published only for
spans of one bar or longer"), and table 1's exclusions are stated at lines 1302–1303. The two unstated
restrictions are under 1% of their populations and move no share. **Verdict.** Observation; a one-line
caption fix for tables 4 and 5. **Severity.** MINOR (agree). **Plain words.** Two tables quietly leave out
the 43 movements that have no cadence boundary.

---

## Summary table

| finding # | verdict | severity |
|---|---|---|
| 1 | CONFIRMED | MINOR |
| 2 | CONFIRMED | MINOR |
| 3 | CONFIRMED (pre-2026-10-24 frame) | MINOR |
| 4 | CONFIRMED | MINOR |
| 5 | CONFIRMED | MATERIAL for the sentence; conclusion unaffected |
| 6 | CONFIRMED | MINOR |
| 7 | CONFIRMED | MATERIAL |
| 8 | CONFIRMED (pre-2026-10-24 frame) | MINOR |
| 9 | CONFIRMED | MINOR |
| 10 | CONFIRMED | MINOR |
| 11 | CONFIRMED (pre-2026-10-24 frame) | MINOR |
| 12 | UNDECIDED (two readings of "lasting across") | MATERIAL for the wording |
| 13 | CONFIRMED | MINOR |
| 14 | CONFIRMED | MINOR |
| 15 | CONFIRMED (buckets: pre-2026-10-24 frame) | MINOR |
| 16 | CONFIRMED | MATERIAL as printed; knife-edge statistic |
| 17 | CONFIRMED | MINOR |
| 18 | CONFIRMED | MINOR |
| 19 | CONFIRMED | MINOR |
| 20 | CONFIRMED (pre-2026-10-24 frame) | MINOR |
| 21 | REFUTED | MINOR (label only) |
| 22 | UNDECIDED (endpoint of the window) | MINOR |
| 23 | CONFIRMED | MINOR |
| 24 | CONFIRMED (pre-2026-10-24 frame) | MINOR |
| 25 | observation, not a defect | — |
| 26 | observation; caption fix | MINOR |

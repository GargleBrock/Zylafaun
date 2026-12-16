# Independent audit, round 2 — verifier `voice-crossing` (2026-10-24)

## Header

**Task.** Adversarial verification of the ten findings in `round1\voice-crossing.md` against
`Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` §17 (lines 2320–2440), §8.1 (855–888) and §10 item 32
(1109–1115). I read the round-1 report, not the round-1 scripts; every number below is from my own Perl.

**Raw files used** (`Tools\PalestrinaCorpus\Results\`): `notes.csv` (670,523 rows, streamed),
`crossing_episodes.csv`, `crossing_prevalence.csv`, `crossing_pairs.csv`, `crossing_rank_episodes.csv`,
`positional_spans.csv`, `cadences.csv`, `phrases.csv` (header and first rows, to learn what `EndTick` is).
Definitions read: §17 header, the spec `PALESTRINA_VOICE_CROSSING_MEASUREMENT_SPEC.md` (Definition and
battery (e)), §13.1.

**Scripts** (`Tools\PalestrinaCorpus\IndependentAudit\round2\voice-crossing\`):
- `01_episode_subsets.pl` — duration statistics of `crossing_episodes.csv` under 54 subsets (pair kind ×
  equal-named × pair class × with/without the motet), `>` versus `≥` a breve, ticks versus quarters, per-movement
  and time-weighted variants; the Finding 2, 3 and 8 counts. Output `01_out.txt`.
- `02_rank_file_subsets.pl` — the same search over `crossing_rank_episodes.csv`.
- `03_sweep.pl` — my own re-derivation from `notes.csv` in both frames: both-sounding intervals per voice pair,
  episodes, depth, who attacks at the first tick and whether from a rest, exit, exit state, §13 regime
  tick-weighting, phrase positions under five definitions. Writes `sw_pairs.csv`, `sw_score_episodes.csv`,
  `sw_rank_episodes.csv`, `sw_regimes.txt`. (Its `RegMaj*` columns are superseded by script 07.)
- `04_score_compare.pl` — episode-by-episode join of my sweep to `crossing_episodes.csv`; entry-rule test.
- `05_rank_compare.pl` — join to `crossing_rank_episodes.csv`; which phrase-position definition reproduces it.
- `06_pairs.pl` — pair sums for Findings 6 and 8.
- `07_station_rules.pl` — which arrival set and which rule reproduce the per-episode `Station` label.
- `08_reentry_direct.pl` — Finding 4's count taken directly from the CSV and `notes.csv`, without my sweep.
- `09_old_classifier_and_seam.pl` — two last readings for Finding 1.
- `10_checks.pl` — the superseded classifier's inverted share (Finding 10) and rank-episode depth agreement.

**Baseline.** My sweep reproduces the analyzer exactly: all 12,636 pair rows of `crossing_prevalence.csv`
(both-sounding, crossed and unison ticks, episode count, equal-named flag), all 33,431 rows of
`crossing_episodes.csv` (start tick, duration, depth, entry, exit, exit state), all 29,522 rows of
`crossing_rank_episodes.csv` (start and duration on all 29,522; depth on 29,376, every mismatch falling on
one of the 230 join keys shared by two same-named pairs, none on an unambiguous key; phrase positions in
99.86% / 99.41%, the remainder likewise collisions). Units: 192 ticks a quarter; breve = 1,536 ticks.

## Findings, one block each

### Finding 1 — the differently-named duration trio (line 2375–2376)

**Restatement.** The document says differently-named adjacent crossings have median 3 quarters, 90th
percentile 12 quarters, 18.6% longer than a breve; the auditor says the data give 4 / 9.5 / 10.9%.

**Recomputation.** The 11,807 differently-named adjacent episodes (`PairKind` adjacent, `EqualNamed` False):
median 4 quarters (both middle values 4; 42.2% are shorter than 4q, 66.0% at most 4q — 3,754 episodes last
exactly a minim and 2,774 exactly a semibreve); 90th percentile 9.5q by nearest rank, 9.4q interpolated;
longer than a breve 1,283 = 10.87%; at least a breve 2,047 = 17.34%. `DurQuarters` equals `DurTicks`/192 in
every row and `PairKind` adjacent equals a ScoreIndex difference of 1 in every row, so units and adjacency
readings change nothing. My sweep from `notes.csv` gives the same 11,807 durations. I then searched for ANY
reading that yields the trio:
- all 54 subsets of pair kind × equal-named × pair class × with/without the motet (script 01): no subset
  has median 3 together with p90 12; median 3 appears only for outer-top/internal differently-named pairs
  (2,367 episodes: 3 / 8 / 5.9%); p90 12 only for internal/outer-bottom with equal-named included (2,530:
  4 / 12 / 16.0%) and non-adjacent internal/internal (6,800: 4 / 12 / 16.5%); 18.6% appears nowhere — the
  nearest are 18.29% (≥ a breve, all differently-named including non-adjacent, 4 / 10) and 18.75%
  (longer than 6 quarters, differently-named adjacent);
- `Entry`, `Exit`, `ExitState` subsets; per-movement medians (median of medians 4, mean per-movement tail
  9.7%); time-weighted (median 6, p90 18); without the motet (11,787: 4 / 9.5 / 10.87%);
- the rank-frame file under every pair kind and my own equal-named test (unequal adjacent 11,824:
  4 / 8 / 9.9%; the whole file 29,522: 4 / 12 / 17.9%);
- the superseded fixed-pair classifier (ranks (0,1),(2,3),(4,5),(6,7) as "equal") in both frames
  (4 / 14 / 22.1%, 4 / 12 / 19.1%, 4 / 10 / 14.6%);
- the 31 double-choir seam pairs removed (see Notes): 11,437 episodes, 4 / 8 / 9.9%.
Nothing gives 3 / 12 / 18.6, and the motet (all 20 of whose adjacent episodes are differently-named) moves
nothing, so an older data vintage does not explain it either.

**Verdict: CONFIRMED.** The printed trio is reproducible under no reading of today's data.

**Severity: MATERIAL — agree.** A reader pricing a duration bound would take the over-a-breve tail of unequal
pairs as 18.6% when it is 10.9%; the correct figures make the section's own point (unequal crossings are
short) more strongly.

**Plain sentence.** For pairs of voices with different names, half of the crossings last a semibreve or less
and about one in nine lasts longer than a bar — not one in five as printed.

### Finding 2 — "5,669 episodes" longer than a breve (line 2374)

**Restatement.** The document counts 5,669 adjacent episodes longer than a breve; the auditor counts 5,671.

**Recomputation.** 5,671 adjacent episodes have `DurTicks` > 1,536 (CSV and my sweep); 7,540 have ≥ 1,536
(1,869 last exactly a breve), so no boundary rule gives 5,669. The motet Sicut cervus holds exactly two
adjacent episodes over a breve (bar 24, 16 quarters, and bar 95, 10 quarters, both Countertenor over Tenor),
and none over two breves. Without the motet, or with the motet's durations in a halved frame, the count is
5,669 exactly. The share is 23.77% with the motet and 23.78% without; the printed 23.8% stands either way.

**Verdict: CONFIRMED, as a stale figure.** The document is wrong against today's CSV; the cause is the
2026-10-24 re-read of the one MIDI motet, which brought two of its episodes over the breve.

**Severity: MINOR — agree.** Two episodes in 5,671; no derived figure moves.

**Plain sentence.** The count is two short because it predates the motet's re-reading; refresh it to 5,671.

### Finding 3 — four entry/exit counts off by one (lines 2396–2398)

**Restatement.** The document prints re-entry 8,326, upper-moves 4,231, rest exits 8,572, upper-yields 3,345;
the auditor finds 8,325 / 4,232 / 8,571 / 3,346.

**Recomputation.** The CSV and my sweep agree on every one of the 23,855 adjacent episodes: both-move 8,404,
re-entry 8,325, upper-moves 4,232, lower-moves 2,894; both-yield 8,588, rest 8,571, lower-yields 3,350,
upper-yields 3,346. Entry and exit are attack tests at a boundary tick, so there is no threshold whose `≥`
versus `>` reading could move them. Excluding the motet moves each count by 3–8, not by 1. The printed
numbers differ from today's by ONE episode moved from re-entry to upper-moves and from rest exit to
upper-yields — exactly what one episode re-read with a note-off gap closed would do. The motet holds exactly
one upper-moves / upper-yields episode (bar 45, tick 68,352, Tenor over Bass 1, 6 quarters): in today's data
the tenor's attack is exactly contiguous with its previous note (gap 0) and the episode ends on a new tenor
note; in a MIDI frame with a short note-off gap the same episode reads re-entry / rest. I cannot verify the
old frame, but the pattern fits it and nothing else tried does.

**Verdict: CONFIRMED, as stale figures.** Four numbers predate the motet's re-read.

**Severity: MINOR — agree.** Totals and every share printed from them are unchanged at the printed precision
(rest exits 35.93% either way).

**Plain sentence.** One crossing in the motet changed its label when the motet was re-read, and the four
printed counts still carry the old label.

### Finding 4 — the entry definition (lines 2396–2397)

**Restatement.** The text defines re-entry as "the attacking voice began after a rest"; the auditor says the
analyzer applies re-entry first, so that episodes where BOTH voices attack are filed as re-entry whenever
either attacker comes from a rest, and the text should say so.

**Recomputation.** I classified every episode from `notes.csv` under four rules. Only one reproduces the
CSV's `Entry` on all 33,431 episodes: re-entry if ANY voice attacking at the first tick begins after a rest
(a voice's first note counts as such an entry), otherwise both-move if both attack, otherwise upper- or
lower-moves. Testing both-attack first reproduces 27,075; counting only true gaps (not first notes) as rests
reproduces 32,524. Directly from the CSV and `notes.csv` (script 08, no sweep): of the 8,325 adjacent
re-entry episodes, both voices attack at the first tick in **4,615 (55.4%)** — 335 with both voices entering
from rests, 2,333 with only the lower, 1,947 with only the upper — and one voice attacks in 3,710. Under
both-attack-first, both-move would be 13,019 (54.6%) and re-entry 3,710 (15.6%). The auditor's 13,019 agrees
with mine; the auditor's "6,356 of 8,325" and "re-entry 1,969 (8.3%)" do not — 8,404 + 6,356 ≠ 13,019, and
1,969 + 13,019 + 4,231 + 2,894 ≠ 23,855 — so those two figures are slips.

**Verdict: CONFIRMED (DEFINITION-DEPENDENT), with the auditor's count corrected to 4,615.** The parenthesis
reads as a single attacker; the analyzer's rule needs two more facts stated (re-entry takes precedence over
both-move; a voice's first note is an entry from a rest).

**Severity: MINOR — agree.** The section's conclusion (entries are mostly joint or new entries) holds under
either precedence.

**Plain sentence.** More than half of the "re-entry" crossings begin with both voices striking together, and
the text should say that a fresh entry by either voice is what puts them in that bin.

### Finding 5 — station shares and the per-episode `Station` label (lines 2409–2410)

**Restatement.** The auditor reproduces the six regime shares but says no simple rule reproduces the
`Station` label stamped on each episode (best 94.4%), so the column is only approximately documented.

**Recomputation.** Regimes from `positional_spans.csv`, whose arrivals I confirm are exactly the non-evaded
suspension cadences of `cadences.csv` in all 1,276 movements. Tick-weighting adjacent both-sounding time with
the opening span taking precedence gives crossed shares opening 12.69% (30,903,552 ticks), body 13.65%,
approach 12.68%, suspension 13.14%, arrival 12.76%, after-last-arrival 13.36% (13.35% when the 43 movements
without an arrival are folded in) — the document's six numbers. For the label, script 07 tests five arrival
sets × start / midpoint / end tick × inclusive or strict thresholds × majority-of-ticks. The auditor's two
figures reproduce (start tick inclusive 92.57%; midpoint strict 94.49%). But **the regime that holds the
largest share of the episode's ticks, ties going to the regime met first in the episode, with the opening
span wholly "opening" and span-less movements "after-last-arrival" (229 episodes in 35 movements),
reproduces the column on 33,431 of 33,431 episodes.** With an alphabetical tie-break it is 96.95%; with
proximity winning inside the opening span 98.59%.

**Verdict: REFUTED as a defect.** The one item the auditor could not reproduce follows a simple rule the
auditor did not try (majority of ticks). What remains true is that neither the document nor the CSV header
states the rule — an observation about an undocumented column, not an error in any printed figure, since
§17.5's numbers are tick-weighted and never use the label.

**Severity: none.** The auditor gave none either; the "flat" conclusion is confirmed.

**Plain sentence.** Each crossing is labelled with the cadence-distance zone in which it spends most of its
time; that rule matches the file exactly, and the document's six percentages are right.

### Finding 6 — the "§8.1's relationship" caption (line 2359)

**Restatement.** §17 prints 44.4% for equal-named pairs and captions them "§8.1's relationship", where §8.1
prints 36.0%; the auditor says both are right and the gap (frame and subset) is unexplained where they meet.

**Recomputation.** The 1,093 score-adjacent equal-named pairs: 44.37% crossed in the written frame over
46,244,736 ticks; the same 1,093 pairs read in the mean-pitch-rank frame: 36.73% inverted. All 1,250
equal-named pairs (adding the 157 score-non-adjacent ones, 3,949,632 ticks, 31.97% crossed / 27.22%
inverted): 43.39% written frame, 35.98% rank frame — the §8.1 figure, which `crossing_pairs.csv` also gives.
So the frame accounts for 7.6 of the 8.4 points and the subset for 0.8. The mechanism: in 497 of the 1,093
pairs the rank order is the reverse of the written order, so the written frame counts their predominant state
as "crossed". Line 2335–2336 already says the rank frame "stands beside this section as a different
measurement".

**Verdict: CONFIRMED as an observation, not a defect.** The arithmetic and the auditor's explanation are
right; the gap is explained in the header, not at the table.

**Severity: MINOR — agree** (presentation only).

**Plain sentence.** Same-named voices cross 44% of the time when "crossed" means against the written order
and 36% when it means against their average pitch; both are right, and the table could say which.

### Finding 7 — what "position in the phrase" means (lines 881–887)

**Restatement.** The document says 27.4–29.4% of episodes fall in the upper voice's final tenth without
defining the position; the auditor recovers the definition as the episode's midpoint over the phrase's span
from first onset to last onset, capped at 1.0, and says 20.4% of episodes sit at exactly 1.0.

**Recomputation.** Five definitions, each joined episode by episode to `crossing_rank_episodes.csv`:
- D1 midpoint over the onset span (first onset to LAST ONSET): reproduces 99.86% upper / 99.41% lower;
- D5 the same with the phrase chosen at the start tick instead of the midpoint: identical to D1;
- D2 episode START over the onset span: 13.2% / 5.6%;
- D3 midpoint over the span to the last note's END (what `phrases.csv`'s `EndTick` holds): 1.1% / 1.0%;
- D4 start over the span to the end: 0.01%.
Episodes at exactly 1.0 (the CSV prints them as `1`): CSV upper 6,022 (20.4%), lower 2,778 (9.4%) — the
auditor's figures; D1 gives 6,042 / 2,793, the 20 extra upper rows being single-note phrases, which the
analyzer evidently scores otherwise; D2 3,906 / 1,693 (13.2% / 5.7%); D3 and D4 none. Last-decile share for
adjacent / non-adjacent / equal-named: D1 27.5 / 27.6 / 29.5 (CSV 27.4 / 27.6 / 29.4); D2 20.7 / 21.6 / 17.3
(with a first-decile bump of 16.0 / 13.7 / 21.6); D3 16.6 / 16.7 / 13.6; D1 without the 1.0 rows 9.0 / 9.0 /
11.1 (the auditor's "flat").

**Verdict: CONFIRMED (DEFINITION-DEPENDENT).** The printed figures are right under D1 and under nothing else;
D1 means "the middle of the crossing falls during the upper voice's phrase-final note", which the text's
musical reading describes but never states.

**Severity: MINOR, with a caveat.** The direction survives every reading (the last decile is the largest
under D1, D2 and D3), so a reader would not conclude the opposite; the magnitude — and the word "sharpest" —
is definition-dependent (27–29% under D1, 17–22% under D2, 14–17% under D3). One sentence stating the
definition settles it.

**Plain sentence.** The "final tenth" figure counts a crossing as at the phrase end when its middle falls
during the upper voice's last note; measured from where the crossing starts, the share is about 21%.

### Finding 8 — "never goes below the bass (0.01%)" (§10 item 32, lines 1112–1113)

**Restatement.** §8.1 says the top voice "essentially never" goes below the bass; item 32 says "never
(0.01%)"; the auditor says the data hold 4 such episodes.

**Recomputation.** Rank frame, pairs named cant and bass: 1,406 non-adjacent pairs with 58,394,688 ticks of
shared time, inverted 4,608 ticks (0.0079%) in **4 episodes** — Agnus_08 bar 5 (7 quarters), Kyrie_59 bars 35,
36 and 42 (7, 4 and 6 quarters), depths 4–5 semitones; the one rank-adjacent cant/bass pair (36,864 ticks)
has none. The same four episodes appear in the written frame. 4,608 ticks is 24 quarters, three bars of 4/2.

**Verdict: CONFIRMED.** "Never" is contradicted by its own parenthesis and by four episodes; §8.1's
"essentially never" is the right wording.

**Severity: MINOR — agree.**

**Plain sentence.** The top voice does dip below the bass — four times in the whole corpus, for three bars in
all — so "essentially never" is right and "never" is not.

### Finding 9 — the 15-movement walker check (lines 2346–2348)

**Restatement.** The auditor could not reproduce the author's grid-walker check because the 15 movements are
not named, and calls it superseded by a full sweep.

**Recomputation.** Not a corpus figure; nothing to recompute. My own sweep reproduces the analyzer on all
12,636 pairs (both-sounding, crossed, unison ticks, episode counts, equal-named flag) and all 33,431
episodes (start, duration, depth, entry, exit, exit state) — a stronger statement than the walker's.

**Verdict: CONFIRMED as an observation (NOT RECOMPUTABLE), not a defect.** The sentence describes the
author's process honestly; it is now superseded twice over.

**Severity: none.**

**Plain sentence.** The author's spot-check of 15 movements cannot be repeated, but two independent
re-derivations now cover every movement exactly, so nothing rides on it.

### Finding 10 — 11.9% and 34.8% (lines 867 and 870)

**Restatement.** The auditor says these two figures are historical and not recomputable from today's CSVs.

**Recomputation.** Both are explicitly labelled as history in the text ("The bucket read 11.9%" — the
superseded fixed-rank-pair classifier; "the old corpus's 34.8%" — the 37-movement corpus). The first IS
recomputable from today's `notes.csv`: taking the superseded rule literally — the rank pairs (0,1), (2,3),
(4,5), (6,7) as the "equal-named" bucket — gives 2,874 pairs, 136,296,512 ticks of shared time, **inverted
11.91%** (script 10), and only 902 of those 2,874 pairs are truly equal-named, which is exactly the dilution
the text diagnoses. The 34.8% rests on the 37-movement corpus and is not in today's CSVs.

**Verdict: REFUTED in part.** The 11.9% is recomputable and AGREES (11.91%); the 34.8% is historical as the
auditor says. Neither is a defect: both are quoted as the superseded readings they were.

**Severity: none.**

**Plain sentence.** The old "equal-named" bucket can be rebuilt from today's notes and does read 11.9%, so the
text's account of why it was wrong is confirmed; the 34.8% belongs to the small corpus and cannot be redone.

## Notes in passing (not verdicts on round-1 findings)

- **The double-choir seam.** In 31 eight-voice movements written choir by choir (e.g. Agnus_02: cant, calto,
  tenor, bass, cant, calto, tenor, bass), choir I's bass stands directly above choir II's cantus in the
  score. These 31 written-adjacent pairs are "differently-named" and are crossed 99.9% of their shared time
  (840,192 of 841,344 ticks); they hold 370 episodes (median 6 quarters, p90 28, 41.6% longer than a breve,
  the longest 78 quarters in Gloria_13_b) — 154 of the 1,283 differently-named episodes over a breve. Without
  them the differently-named adjacent rate falls from 5.80% to about 5.4% and the tail from 10.87% to 9.87%.
  §17.7 item 1 ("except where whole movements interleave") half-covers this; the pair is not a registral
  intent at all. The equal-named class has the same feature in a milder form: in 497 of its 1,093 adjacent
  pairs the rank order is the reverse of the written order.
- `phrases.csv`'s `EndTick` is the last note's END, not its onset; the phrase positions in
  `crossing_rank_episodes.csv` use the last ONSET, so they cannot be rebuilt from `phrases.csv` alone.
- The CSV writes capped phrase positions as `1`, not `1.000`; a text match on `1.000` misses them.

## Summary

| finding # | verdict | severity |
|---|---|---|
| 1 | CONFIRMED — no reading of the data yields 3q / 12q / 18.6%; the data give 4q / 9.5q / 10.9% | MATERIAL (agree) |
| 2 | CONFIRMED — stale: 5,671 today; 5,669 is the count before the motet's re-read | MINOR (agree) |
| 3 | CONFIRMED — stale: one motet episode re-labelled by the re-read moves all four counts by one | MINOR (agree) |
| 4 | CONFIRMED (DEFINITION-DEPENDENT) — re-entry takes precedence; auditor's 6,356 corrected to 4,615 (55.4%) | MINOR (agree) |
| 5 | REFUTED as a defect — the Station label is reproduced 33,431/33,431 by majority-of-ticks with first-met tie-break; the six shares reproduce | none |
| 6 | CONFIRMED as an observation — frame explains 7.6 of the 8.4 points, subset 0.8; not an error | MINOR (agree) |
| 7 | CONFIRMED (DEFINITION-DEPENDENT) — D1 (midpoint over the onset span) reproduces the file; 6,022 at 1.0; start-based reading gives ~21% | MINOR (direction robust, magnitude not) |
| 8 | CONFIRMED — 4 episodes, 4,608 ticks of 58.4 million; "never" contradicts its parenthesis | MINOR (agree) |
| 9 | CONFIRMED as an observation (NOT RECOMPUTABLE) — superseded by two exact full sweeps | none |
| 10 | REFUTED in part — the 11.9% reproduces today (11.91%, 2,874 fixed-list pairs, 902 truly equal-named); the 34.8% is historical; neither a defect | none |

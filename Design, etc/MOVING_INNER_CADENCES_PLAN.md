# Moving a cadence inside a point clear of the subject — the plan

**Status: BUILT 2026-11-04, ruling C111 — measured, §8; uncommitted.** Written 2026-11-04
morning in the counterpoint thread. It answers the question put to him on the night of 2026-11-03: where a voice stating
the subject would clash with a cadence inside a point of imitation, which gives way? (1) move
the cadence, or (2) end that voice's statement before the cadence. His answer: "1." He then
asked whether "harder to build" meant harder to write or more likely to fail; it means harder
to write (answered the same morning). It becomes RULINGS **C111** when built (C110 is the
highest number in every tree's RULINGS.md).

## 1. The problem, as measured on 2026-11-03

All of this concerns the points that hold several cadences (ruling C109, with C110's spacing
of the entries). They are **switched off in the app** (C109 first amendment) and measured in
the probe only (`SoloStretchProbe`, `SOLO_PROBE_SPANS=on`). Four-voice pieces of five points,
96 seeds, one minute each:

- New points: **65 of 96** finished.
- The same points with no cadence inside them: **75**.
- The old points of one cadence each: about **85** — but in those only two voices stated the
  subject 89% of the time. The drop from 85 to 75 is the cost of having as many voices state
  the subject as Palestrina does. This plan does not touch that drop.

Most of the drop from 75 to 65: at **102 of 482** cadences inside a point (21%), a voice still
stating the subject is fixed, at the moment the cadence arrives, to a note a second, seventh or
tritone away from one of the cadence's closing notes, or a fourth above the lowest of them.
The search cannot keep both, so it keeps trying until it gives one of them up.

Changing the cadence's degree removed the clash (median time 17 s to 9 s, 69 finished), but
it moved the cadences inside points onto the final 33% of the time instead of the drawn 41%.
In Palestrina's four-part movements a cadence inside a point stands on the final as often as
his other cadences do (24.5% against 26.0%), so the degree must stay as drawn.

## 2. What the code shows

- **The entries do not depend on where the cadences inside a point fall.** The imitation
  planner lays a point's entries over the whole point, from the first note of its first
  stretch to the last note of its last (`ImitationPlanner.Plan`, `TryPrepare`). The
  boundaries between the point's stretches play no part in it.
- **Moving a cadence is moving the boundary between two stretches.** In the form plan a
  point of several cadences is a list of stretches (`FormPointPlan.Spans`), each with a
  length in semibreves and a closing tone. Moving the boundary between stretch k and
  stretch k+1 by one semibreve makes one of them a semibreve longer and the other a
  semibreve shorter. The point's length, the piece's length, the number of scaffold notes
  and every scaffold note's number stay the same. Only three things change: which scaffold
  note carries the close (on the same degree; the old close becomes an ordinary filler on
  the final), the two stretches' lengths, and which voices are busy in that cadence's last
  three notes, and so which voices make the cadence.
- **Everything that reads the phrases is computed after the point where the move goes.**
  The scaffold notes, the phrase spans and the form plan are read again only once the search
  loop starts. The voice windows, the run chains, the figure vocabulary and the
  register check of the closes are all unchanged by a move.

## 3. The design

1. **When.** Once per piece, after the form plan is drawn and the voices' ranges are
   final, just before the search begins. To judge each possible place, the program plans
   the cadences, the entries, and the release of the busy voices from their cadence roles
   exactly as the search's first attempt will plan them.
2. **The test** (the one measured on 2026-11-03): each subject note struck at the cadence's
   arrival, against each closing note of the voices that make the cadence. A second, seventh
   or tritone is a clash. A fourth is a clash when its lower note is the lowest of those
   notes.
3. **The search for a place.** For each cadence inside a point that clashes, try one
   semibreve earlier and one later (a seeded draw decides which comes first), then two
   earlier and two later in the same order. Take the first place where all three of these
   hold:
   - this cadence has no clash;
   - it is still made by at least two voices;
   - no other cadence of the point gains a clash or loses its close.

   Every stretch stays at least two semibreves long, and the first stretch still holds the
   subject and its close.
4. **When no place within two semibreves fits,** the cadence stays where it was drawn, with
   its clash, as it does today.
5. **Only cadences inside a point move.** A point's last cadence never moves, because that
   would change the point's length and where the next point begins.
6. **A switch** on the form planner's options, on by default (`MoveInnerCadencesClearOfSubject`).
   It acts only where the points of several cadences are on, and it is not stored in agent
   files. The probe turns it off with `SOLO_PROBE_MOVE=off`.
7. **One Inspector line per piece:** how many cadences inside points clashed, how many moved
   one semibreve, how many moved two, and how many stayed.

## 4. Choices that are mine, named for your word before building

1. **Earlier or later, at the same distance: a seeded draw.** Nothing can be measured here,
   because a cadence in Palestrina's music has no "drawn" place to move from.
2. **Reach: two semibreves either way.** This was "a semibreve or two" in the question put
   to you.
3. **Decided once, before the search,** against the first attempt's entries. When a dead end
   later frees the subject's transposition or the cantus voice's leadership, or changes a
   scaffold note, the cadence is not moved again.
4. **Only the subject note struck with the arrival is judged.** A subject note struck on the
   arrival's second minim is not judged, and neither are the voices singing freely through
   the cadence. (No subject note is longer than a semibreve, so none is held into the
   arrival from before it.)

## 5. Build steps

1. `FormPlanner`: a function that moves one boundary inside a point by a signed number of
   semibreves and returns the new plan. It returns nothing when a stretch would fall under
   two semibreves or the first stretch could no longer hold its subject and close.
2. The clash test moves out of the probe code (`MultiVoiceComposer.RetuneDissonantCloses`)
   into one shared function, so the probe and the new step judge alike.
3. The new step in its own file, `Services\Generators\Counterpoint\Form\InnerCadenceFitting.cs`.
   It is called in `MultiVoiceComposer` just before the search loop. When a cadence moves,
   the step emits the scaffold again and replaces the scaffold notes, the phrase spans and
   the form plan the run chains read.
4. **Tests:**
   - a move keeps every scaffold note's number and the point's length;
   - a move is refused when a stretch would fall under two semibreves, or the first stretch
     could no longer hold its subject;
   - a built clash is moved;
   - a clash with no place in reach leaves the plan unchanged;
   - with the points of several cadences off, the output is unchanged (the existing suite).
5. **Measure** with the move on and off: 96 seeds, five points, one minute each, points of
   several cadences on. Report:
   - pieces finished and the median time;
   - clashes found, moved one semibreve, moved two, and left;
   - the stretch lengths against the corpus's table of distances between cadences;
   - the cadences inside points on the final, which must stay as drawn.
6. **Records:** RULINGS C111, the COUNTERPOINT card in ISSUES.md, and memory. The help page
   (`contrapuntal-plan-settings.md`) gains one sentence in its paragraph on the points of
   several cadences.

## 6. Limitations

- **No change in the app.** The points of several cadences stay switched off there. Whether
  to switch them on again is your decision, after the measurement.
- **Seeded pieces change.** With those points on (the probe), any piece with a moved cadence
  comes out differently under the same seed. Last night's 65 of 96 is the "before".
- **It cannot win back the drop from 85 to 75,** the cost of the corpus's number of voices
  stating the subject. It also does not touch the failures that send the search all the way
  back to the first phrase; their cause is still not found.
- **How much it recovers is unknown until measured.** Changing the degree, the nearest test,
  recovered 4 of the 10 pieces lost. Some clashes may have no place within two semibreves.
- **The distances between cadences move a little away from the corpus's table.** This is
  measured and reported (step 5).
- **When the first cadence inside a point moves,** one scaffold note moves earlier or later
  by the fraction of a semibreve left over when the subject's length is not a whole number of
  semibreves. The entries are planned again after the move, so nothing goes unchecked, but an
  entry on that note sounds that fraction earlier or later.
- **The probe-only degree change from 2026-11-03** (`SOLO_PROBE_CLOSES=consonant`) stays as a
  probe switch. It is not part of this plan.

## 7. The reach, measured 2026-11-04 (his question "why do we set the limit at two semibreves?")

The two was not measured: it came from the wording of the question put to him. Measured at his
"yes, run that measurement." Probe `Tests\Zylafaun.Tests\SoloStretchProbe.CadenceReach.cs`
(`MeasureInnerCadenceReach`, REACH_PROBE_OUT; script `obj\reach-probe.ps1`; report
`obj\reach-96.md`). The only change outside the probe is a hook in `MultiVoiceComposer`
(`ProbeCadenceMoveContext`, null in production) that hands over the first attempt's form plan
and a way to plan the cadences, entries and release exactly as that attempt does. Four-voice
pieces of five points, seeds 1–96, points of several cadences on; 94 pieces reached the
measuring point, and in every one the scaffold matched the plan's own emission.

- Cadences inside points: 482. Clashing at the arrival: **116** (24.1%). Last night's 102
  counted seconds, sevenths and tritones only; this count also takes the fourth above the
  lowest note, as §3's test does.
- **The nearest place that fits,** each clashing cadence moved alone from the drawn plan:

  | moved | cadences | cleared so far |
  |---|---|---|
  | 1 semibreve | 72 | 62% |
  | 2 | 8 | 69% |
  | 3 | 5 | 73% |
  | 4 | 2 | 75% |
  | no place at any distance | 29 | |

  Of the 29 with no place, 18 have no room at all: both stretches beside the cadence are
  already two semibreves long. The condition that no other cadence gets worse never refused
  a place. Places found earlier 32, later 55.
- **The moves applied in order:** a reach of 1 leaves 44 clashing; 2 leaves 36; 3 leaves 31;
  4 and no limit leave 29.
- **The cost to the distances between cadences hardly changes with the reach.** The share of
  stretches whose length moves away from the drawn distribution is 4.4% at a reach of 1,
  5.9% at 2, 6.0% at 3, 5.7% at 4 or no limit. The median (5), tenth percentile (2) and
  ninetieth (8) stay as drawn at every reach.
- **Found on the way, not caused by moving:** the drawn stretches already depart from the
  form's table of distances between cadences: 32% are five semibreves long against the
  table's 9%, and 10% are four against its 14%.
- **Bearing on §4 choice 4:** 54 cadences inside points have a subject note struck on the
  arrival's second minim that clashes the same way. The plan does not judge these.

### 7.1 Where the 29 that cannot move sit (his "see if you can figure out a better solution")

Second run, the same seeds (`obj\reach-96b.md`; `obj\corpus-head-match.ps1` for the corpus
figure):

- **By piece:** 70 of the 94 pieces hold a clash (median one, at most five). After the moves,
  pieces with no clash left: reach 1: 62; reach 2: 66; reach 3: 69; no limit: 70. So moving
  alone leaves **24 of 94 pieces** (a quarter) still carrying a clash.
- **The wall:** 19 of the 29 are the boundary after a point's FIRST stretch, and 19 have the
  next stretch drawn at two semibreves. The first stretch is floored at the whole subject
  figure plus a close (median 5), so it cannot shrink; the next is at the minimum, so it
  cannot either. This floor is also why 32% of the drawn stretches are five semibreves long
  against the table's 9%; the leader's pinned head rhythm (2–3 semibreves) is shorter than
  the figure the scaffold writes (median 4), so the floor is higher than the statement
  needs. Lowering it would change the scaffold emitter — a separate question, not this
  plan's.
- **Re-voicing the close** (same degree and place, another chord tone for a non-essential
  voice) could clear at most 13 of the 29: 16 clash with the close's own degree, which every
  voicing sounds. It would also touch C97's corpus-drawn voicings. Not recommended.
- **Ending the clashing voice's statement before the arrival** (his option 2, as a FALLBACK
  for the 29 only) clears every one. It shortens 29 statements of about 1,300 (2.2%). In the
  corpus (four-part movements, 6,345 followers), 6.2% of followers state fewer than four
  tones of the leader's head alike before diverging (1.1% one tone, 1.4% two, 3.7% three) —
  counted as scale steps from `imitation_entries.csv`'s Head column within each Cluster;
  since the analyzer's clusters are themselves formed by head likeness, this is a floor on
  the true share. The fallback stays inside it.

**Recommended:** move as far as the stretches allow (no reach limit); where no place exists,
end the clashing statement before the arrival. Reported per piece in the Inspector line.
The solve count is the real test and comes only with the build (§5 step 5). **His word
2026-11-04: "yes"** — with the figures of §7.2 first.

### 7.2 The lengthening against Palestrina's distances between cadences

The reach report's "table" row was the form's own fitted table, not Palestrina. Measured from
`cadences.csv` (`obj\corpus-cadence-distances.ps1`; 192 ticks a crotchet, checked against the
Measure and Beat columns): the distances between consecutive UNEVADED SUSPENSION cadences —
the analysis's "cadential rhythm" set (PALESTRINA_ANALYSIS.md §12), the structural cadences
(the Palestrina thread's rule: cadence = structural cadences only). Over every movement the
count is 8,530, the §12 line's exact n. Four-part movements (477, by the Rank column):

| | 10th pct | median | 90th | at 1–2 sb | at 5 | at 16+ |
|---|---|---|---|---|---|---|
| Palestrina, four-part, structural cadences | 3 | 7 | 19 | 9.6% | 8.7% | 15.5% |
| the form's table (`PointLengthWeights`) | 1 | 4 | 12 | 24% | 9% | 3.5% |
| our stretches as drawn | 2 | 5 | 8 | 20.6% | 32.1% | 0.3% |
| after the moves, no reach limit | 2 | 5 | 8 | 20.7% | 28.3% | 0.3% |

Share of stretches that would have to change length to match Palestrina's distribution: 44.7%
as drawn, 42.3% after the moves. The moves lengthen 87 stretches of 767 (11%) — 72 by one
semibreve, 8 by two, 5 by three, 2 by four or more — and shorten 87 by the same amounts. They
move the whole slightly TOWARD Palestrina: the pile at five thins from 32% to 28%, the sixes
rise from 8% to 11% (his 10.7%).

**Found on the way, not caused by the moves — a separate question for him:** the form's table
("fitted to §2.9: p10 1, median 4, p90 12, max 34") stands at about HALF Palestrina's
structural-cadence spacing (every movement: p10 3, median 8, p90 22, max 75 semibreves; the
§12 line says the same in crotchets, 12 / 32 / 88 / 300). The stretches drawn inside a point
therefore put a cadence about twice as often as his structural cadences, and 21% of them at
the two-semibreve minimum against his 9.6% at one or two. Corrected, the cadences inside
points would be fewer and wider apart, and fewer would clash (the walled-in ones especially).
The C109 measurement's "cadences inside points" counted the dense unevaded set (every
stepwise arrival the analyzer calls a cadence, median one semibreve apart), not this one.

## 8. Built and measured (2026-11-04, ruling C111)

Built as §7.1 recommends: no reach limit, the end-the-statement fallback. Code:
`Services\Generators\Counterpoint\Form\InnerCadenceFitting.cs` (the shared clash test
`ClashingStatements`, `MoveBoundary`, the move pass `Fit`, the fallback
`EndStatementsAtClashingCloses`); `FormPlannerOptions.ClearInnerCadencesOfSubject` (default
true; nothing without `CorpusPointSpans`); `MultiVoiceComposer` (the fit before the search
loop, the fallback each attempt after the C109 release, two Inspector lines); the probe-only
degree change now judges by the shared test. Tests `InnerCadenceFittingTests` (5, green).
Help page sentence added.

Measured, 96 seeds at 60 s, five points, 32 at once, both runs the same hour
(`obj\c111-on-texture.md`, `obj\c111-off-texture.md`):

| | solved of 96 | median s | 75th pct s | 90th |
|---|---|---|---|---|
| fitting on | 64 | 17.1 | 32.9 | 46.3 |
| fitting off | 60 | 17.4 | 38.7 | 46.7 |

The first attempt's steps per semibreve, which machine load does not touch: 50–59 sb
2,070 against 2,222; 60–69 sb 1,700 against 1,842; 70–79 sb 1,719 against 2,232 — 7–23%
fewer. The 116 clashing cadences: moved one semibreve 72, two 8, three or more 7, no place
29; of those, 14 statements ended before the arrival and 14 clashes left because the
clashing tone is the statement's first (the entry falls on the arrival — a remedy would
be delaying that entry a note, a C110 gap of +1; not built).

**Limits of the result:** a swing of four pieces is within what load alone has moved (the
night before, the same settings gave 65 off and 75 with no cadence inside a point). The
steps-per-semibreve figures are the firmer evidence of a modest gain. The gap to "no cadence
inside a point" (75) remains, and the two findings outside this plan — the form's table at
half Palestrina's cadence spacing (§7.2) and the first-stretch floor (§7.1) — are the larger
levers left.

## 9. The table corrected (2026-11-04 afternoon, ruling C112, his "yes.")

`PointLengthWeights` is now the measured count of Palestrina's distances between consecutive
structural cadences, four-part movements (3,024; one row per semibreve to 30, three tail
bins; 10th percentile 3, median 7, 90th 19, max 75; `obj\corpus-cadence-table.ps1`). Suite
4,767 green. Measured, 96 seeds at 60 s (`obj\reach-c112.md`, `obj\c112-on-texture.md`,
`obj\c112-app-old-texture.md`, `obj\c112-app-new-texture.md`):

| | old table | corrected |
|---|---|---|
| cadences inside points (five points, 94 pieces) | 482 | 303 |
| clashing at the arrival | 116 | 79 |
| with no place to move | 29 | 7 |
| pieces left with a clash after the moves | 24 | 6 |
| stretches off Palestrina's spacing | 44.7% | 35.0% |
| spanning points, five, C111 on: solved of 96 | 64 (morning) | 58 |
| the app's path, seven one-cadence points: solved of 96 | 83 | 69 |
| the app's pieces, semibreves | about 45 | about 65 |

The clashes halve and the search is cheaper per semibreve (first attempt, 50–69 sb: 1,162 /
1,460 steps against 2,070 / 1,700), but the pieces are longer at the same point count, so
fewer finish within the minute. The piece's length is the point count times the spacing; the
point count (7 at the start) is his setting.

**What still keeps the stretches off his spacing** (35%): the first stretch's floor at the
subject figure plus a close (29% of stretches at five semibreves, his 8.7%), and the point's
total being set by its entries (C110), so that his long distances — 15.5% at sixteen semibreves
and over — are never drawn. Both are structural, outside this plan.

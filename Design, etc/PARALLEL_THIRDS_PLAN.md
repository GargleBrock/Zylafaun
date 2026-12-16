# Why the generator writes so few parallel thirds — the measurement and the plan

**Status: PLAN FOR HIS WORD — nothing built except the measuring probe.** Written 2026-10-26
in the counterpoint thread on his order "find out why the generator avoids parallel thirds.
Develop a plan to fix that and report back to me." It follows the same morning's chain-length
check (`PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md` row 33: no weight in the code is tuned to
chain length).

## 1. How it was measured

`Tests\Zylafaun.Tests\ParallelImperfectChainProbe.cs`, a by-hand probe that skips itself in
the ordinary test run. It deploys the Classical polyphony preset (the Palestrina weights,
four voices: cantus + two above + one below, free fabric, seven points) for seeds 1–100,
32 pieces at a time on his 32 cores, three minutes allowed per piece, and counts every voice
pair by the audit script's rule (`Tools\PalestrinaCorpus\IndependentAudit\round2\
texture-voices-imitation\v04_motion.pl`, generic reading, gap 0), so the generator's numbers
and the corpus's are counted the same way. Composing side by side does not change the music:
two parallel runs agreed seed for seed, and seeds 1–3 matched the one-at-a-time run.

Switches (environment variables): `CHAIN_PROBE_OUT` (report path; without it the probe
skips), `CHAIN_PROBE_SEEDS`, `CHAIN_PROBE_THREADS`, `CHAIN_PROBE_SECONDS`, `CHAIN_PROBE_WEIGHTS`
(rule-weight deviations for experiments, `key=value;key=value`), `CHAIN_PROBE_TRACE` (the
step analysis below, from the search trace and the engine's candidate scores),
`CHAIN_PROBE_NO_FIGURE_PRICING`, `CHAIN_PROBE_DUMP` (one seed's notes to a text file).

Two probe hooks were added to `JointVoiceSearchEngine` for this, in the same form as
`FormPlanner.ProbePlanFilter`: `ProbeDisableFigureStatementPricing` and
`ProbeCandidateScored`. Both are internal, off in production, and change no rank or choice.

## 2. What the generator writes (100 seeds, about 72 finished)

| | generator | Palestrina corpus |
|---|---|---|
| contrary motion, share of both-moved | 56.8% | 56.5% |
| parallel thirds, share of both-moved | 5.2% | 19.0% |
| parallel sixths, share of both-moved | 3.8% | 4.9% |
| parallel thirds or sixths, share of SIMILAR motion | 21% | 55% |
| chains of 2 or more, per 1,000 both-moved motions | 8.4 | 46.3 |
| longest chain | 4 | 22 |
| parallel fifths, octaves, unison-to-unison | ~770 in ~72 pieces (~10 a piece) | 262 in 1,319 movements (0.2 a movement) |
| pieces finished in three minutes | about 72–77 of 100 | — |

Each voice's melodic intervals inside a line:

| | repeat | step | 3rd | 4th | 5th |
|---|---|---|---|---|---|
| generator, upper free voices | 23.8% | 37.9% | 20.6% | 9.0% | 6.1% |
| generator, cantus voice | 28.2% | 31.3% | 21.4% | 10.3% | 5.7% |
| generator, voice below | 20.0% | 34.0% | 18.1% | 7.1% | 16.2% |
| corpus, all voices (§3.1) | 11.5% | 67.4% | 10.9% | 5.3% | 4.0% |

## 3. The diagnosis

**3.1 The missing thirds are a symptom of lines that do not step.** In the corpus, 92.4% of
parallel thirds and sixths have BOTH voices moving by step (measured 2026-10-26 from the
palestrina tree's `notes.csv`, same rule). The generator's voices step about a third of the
time against Palestrina's two thirds, and repeat and leap about twice as often. Two voices
that rarely step rarely step together.

**3.2 Where the non-steps come from** (13,645 notes reached from the voice's own previous
note without a rest):
- 29% of decisions had ONE possible pitch: a tone fixed in advance by the plan (subject
  tones of the imitation, cadence tones) or the only pitch every rule allowed. These notes
  are themselves only 43% steps.
- 71% the search chose among several. Even there: 34% steps, 24% repeats, 42% leaps.

**3.3 Why the search does not take the step** (for every repeat or leap it chose, what
became of the diatonic step up and down): priced below the chosen pitch 38%; never ranked
(fixed tone, or cut) 43%; refused outright by the vertical gate (a dissonance with no
licence against the lowest voice or a held tone) 9%; tried first and lost further on 7%.

Of the steps priced out (5,780), compared charge by charge with the pitch chosen instead:
- **35% — no charge on the step was larger.** The step and the leap were priced the same,
  and the later layers or the tie-break decided.
- About 1 in 5 — a dissonance struck on a weak minim (that row prices 45).
- About 1 in 5 — similar motion (15 per pair), often with a parallel fifth or octave (100),
  which it is right to refuse.
- The rest scattered: hidden fifths and octaves, mi contra fa, the opening perfect
  consonance, spacing, a planned tone's clash.

**3.4 The root of it: the Palestrina weights give the step no advantage.** The style's
weight list does not name the two melodic rows — leap size (`max-leap`) and the repeated
note (`avoid-immediate-repetition`) — so they run at the engine default of 1, while every
row the list names runs on a 0–100 scale. The prices that result, per voice pair:

| | price |
|---|---|
| a step | 0 |
| a leap of a third | 0.1 |
| a repeated note | 0.15 – 0.3 |
| a passing tone | 0.5 |
| similar motion | 15 |
| a dissonance struck on a weak minim | 45 |
| a dissonance with no licence | 95 |
| a parallel fifth or octave | 100 |

So the line has almost no say. Whenever a step touches any vertical charge, a third or a
repeated note that stays consonant wins.

**3.5 No single price is the lever** (each experiment 100 seeds):

| experiment | steps (search's choices) | repeats | parallel thirds, share of both-moved |
|---|---|---|---|
| baseline | 33.6% | 24.4% | 5.3% |
| similar-motion charge at 0 | 36.4% | 19.6% | 6.0% |
| figure-statement discount off | 33.3% | 24.8% | 5.2% |
| repeats and leaps priced at weight 30 | 35.7% | 19.4% | 5.3% |
| both of the last two | 36.0% | 19.5% | 5.2% |

**3.6 The structure behind it.** The engine writes the soprano complete first, then the bass
complete, then the inner voices together (its standing design). Palestrina's parallel thirds
are two voices stepping together; the engine can make one only when a later voice happens to
shadow an earlier one already fixed. This is a simplification of the practice and is HIS
decision, not a thing to change unasked.

**3.7 Found on the way, a defect of its own:** parallel fifths, octaves and unisons run at
about fifty times the corpus rate. About a third have both arriving notes fixed in advance
(two plans' tones colliding: seed 2, measure 7–8, the cantus and an upper voice both on F,
both leaping to A, a third voice landing on the same A); about a third are the search's own
choices despite the price of 100.

**3.8 The cause under 3.4: the melodic rules are charged per voice PAIR, not per voice**
(found 2026-10-26, confirmed by the run in §5.5). Every rule about the voice's own line —
the repeated note, the leap size, successive leaps, the melodic tritone, the stepwise
preference, leap recovery, the cadence approach — is computed inside `ModalRuleset.Score`
(`Services/Generators/Counterpoint/Idioms/ModalRuleset.cs`, the block at lines 141–471),
which runs only when the PARTNER voice has a previous pitch; and the engine calls it once
for each sounding partner it judges the candidate against (`JointVoiceSearchEngine.cs`,
the loop at lines 4046–4057). The engine was designed for one free voice against a cantus
that always sounds. In a four-voice fabric that design gives:

- a note judged against NO other voice (the partners rest, or have just entered) pays no
  melodic charge at all — its leaps are free;
- a note judged against three voices pays the melodic charge three times, and pays the
  pair charges (similar motion 15, hidden perfects 30, parallels 100) against each — while
  a REPEATED note is oblique motion against every partner and escapes all of the pair-motion
  charges, for a price of 0.15–0.3 per partner. With more partners, staying on the same
  pitch is the cheapest move.

The measurement (§5.5) shows exactly that: against no partner, leaps are at their highest
(49%); against three or more, repeats are at their highest (33%) and steps at their lowest
(27%). It also explains why the weight sweep (§5.2) could not be tuned: one weight is one
price against one partner and three times that price against three.

## 4. The plan

Every stage is measured with the probe (100 pieces, about five minutes) against the corpus
targets: steps 67%, repeats 11.5%, thirds 11% of melodic motion; parallel thirds 19% and
sixths 5% of both-moved motion; contrary 56.5%; then the chain lengths — 46 chains per 1,000
both-moved motions, 90% of length 2–4, the longest about 22.

**Stage 1 — prices (no structural change).** Measured 2026-10-26, §5: no price is the
lever; the structural cause is §3.8, and the stages below wait on his decision in §5.6.
- 1a. Find what the weak-minim dissonance row (45) is charging when it beats a step. If it is
  charging passing tones in minims — the corpus's commonest dissonance — that is a misfire to
  correct. Measurement only, first.
- 1b. Name the two melodic rows in the Palestrina weights and sweep their values with the
  probe until the step, third and repeat shares come as near the corpus as they will.
  Weight 30 moved repeats 24% → 19% and steps hardly at all, so the sweep goes higher.
- 1c. Split the similar-motion charge: parallel thirds and sixths with both voices stepping
  pay less (or nothing), other similar motion pays more, tuned so contrary motion stays near
  56.5%. Removing the charge alone moved little, so this goes with 1b, not instead of it.

**Stage 2 — the fixed tones.**
- 2a. The subject tones (only 43% steps): compare them with the chant they come from and the
  corpus's subjects.
- 2b. The parallel unisons, octaves and fifths between fixed tones: find which plans collide
  (paired imitation entries, cadence plans, the cantus voice) and stop the collision where it
  is planned.

**Stage 3 — only if stages 1 and 2 plateau short of the corpus.** The remaining cause is
the soprano-then-bass-then-inner order. Writing the voices together is a structural change;
it would come to him as its own plan with its alternatives. BROUGHT 2026-10-26, at his word,
before Stage 2: `WRITING_THE_VOICES_TOGETHER_PLAN.md`. His direction is ruling C94 — the
soprano gets a mutable design (contour and extrema) instead of being written first, and
every voice is written together; the design of that design is open with him.

## 5. Stage 1 — what was measured (2026-10-26)

All runs: 100 seeds, 32 threads, 180 s per piece. "Steps" are the search's own choices
(planned tones left out) unless a voice is named. The reports are in the session's
scratchpad (run-baseline.md, run-metric.md, sweep-100.md, sweep-300.md, run-contrary0.md,
run-outer-together.md, run-all-together.md, run-two-voices.md, run-judged.md).

**5.1 Stage 1a — the weak-minim dissonance row is NOT misfiring.** Entries by metric
position (4/2 bar; the minims at quarter-beats 1 and 5 are strong, 3 and 7 weak; the
engine's given-note start = strong, its middle = weak):

| position | generator: step / leap / repeat | corpus: step / leap / repeat | step-entered dissonant: generator / corpus |
|---|---|---|---|
| strong minim | 33% / 47% / 21% | 66% / 24% / 9% | 2.5% / 15.7% |
| weak minim | 35% / 40% / 25% | 59% / 24% / 17% | 7.3% / 5.1% |
| off the tactus | 47% / 15% / 38% | 90% / 4% / 6% | 68% / 77% |

The dissonant share of each row is near the corpus (the weak-minim steps a little over, the
strong-minim steps well under). The missing steps are CONSONANT steps the search did not
take, on every row; on the minims they went to leaps, off the tactus to repeats (38%
against the corpus's 6% — a defect of its own).

**5.2 Stage 1b — the melodic weights plateau.** `max-leap` and `avoid-immediate-repetition`
named in the Palestrina weights and swept (the free voice above; baseline = weight 1):

| weight | step | repeat | third | parallel 3rds, share of both-moved | contrary | solved |
|---|---|---|---|---|---|---|
| 1 (baseline) | 37.9% | 23.8% | 20.6% | 5.3% | 56.7% | 72 |
| 30 | 38.9% | 20.7% | 23.3% | 5.3% | 57.4% | 77 |
| 100 | 40.7% | 17.5% | 24.2% | 5.5% | 55.9% | 77 |
| 300 | 44.4% | 13.2% | 26.4% | 6.2% | 54.0% | 73 |
| corpus | 67.4% | 11.5% | 10.9% | 19.0% | 56.5% | |

Raising the weight turns repeats into leaps of a third, not into steps; at 300 the step
share is still far short and contrary motion begins to fall. The reason is §3.8: the
weight is multiplied by the number of partners, so no one value fits every note.

**5.3 Stage 1c — bounded.** With the similar-motion charge at 0 (the largest possible
split): steps 36.4%, repeats 19.6%, parallel thirds 6.0%, contrary 53.6%. Removing the
charge entirely gains under one point of parallel thirds; splitting it cannot gain more.

**5.4 The voice order is not the cause of the missing steps** (measured through probe
switches in the engine; the production order is unchanged):

| order | step (free voice above) | parallel 3rds | solved | time |
|---|---|---|---|---|
| production: soprano, then bass, then the inner voices together | 37.9% | 5.3% | 72 | 5.4 min |
| outer pair interleaved, then the inner voices | 36.8% | 5.0% | 77 | 5.0 min |
| all voices together, column by column | 34.9% | 5.1% | 98 | 0.5 min |

A side finding: writing all voices together solves 98 of 100 in half a minute against 72
in five. It is the cure for the unsolved quarter, not for the steps. Two voices only
(cantus + one free voice above; 100 solved): the free voice steps 49.6%, repeats 10.9%,
the search's choices 43% steps; among its priced-out steps the median charge gap is 0 —
ties, decided by the later pricing layers and the tie-break.

**5.5 The confirming run — notes by the number of partners they were judged against**
(the search's choices, baseline weights):

| partners | notes | step | repeat | leap |
|---|---|---|---|---|
| 0 | 2,290 | 37.0% | 14.0% | 49.0% |
| 1 | 2,584 | 37.4% | 24.6% | 38.0% |
| 2 | 2,084 | 34.2% | 25.0% | 40.8% |
| 3 or more | 2,690 | 26.8% | 32.6% | 40.6% |

**5.6 What Stage 1 concludes.** No price moves the step share past about 44%, because the
melodic rules are charged per pair (§3.8). The fix is structural: charge the melodic rules
ONCE per note, on the voice's own line (its own previous one or two pitches), whether or
not any other voice is sounding, and take them out of the pair score. That changes every
seed's music and the meaning of the melodic weights (charged once instead of n times), so
the sweep of 5.2 is redone after it. DECIDED 2026-10-26, his "yes": ruling C93, built the
same day; the measurement after it is §5.8, the redone sweep §5.9.

**5.7 The test of the main use.** The engine's main use is filling in a missing voice
beside given ones. The faithful test is to take a Palestrina movement from the corpus,
remove one voice, let the engine fill it, and compare the filled voice's intervals with
the removed voice's. The probe measures free fabric over a commissioned cantus only; the
fill-in test is not built, and what it needs (a reader from the kern Masses or `notes.csv`
into the engine's given-voice form) is unknown until looked at.

**5.8 After C93, same weights** (100 seeds, 2026-10-26; the search's choices unless a voice
is named):

| | before C93 | after C93 | corpus |
|---|---|---|---|
| step / repeat / leap | 33.6% / 24.4% / 42.0% | 43.3% / 19.6% / 37.2% | 67.4% / 11.5% / 21.1% |
| free voice above: step / repeat / third | 37.9% / 23.8% / 20.6% | 47.3% / 20.1% / 19.6% | 72% / 12% / 10% |
| judged against no partner: step / leap | 37.0% / 49.0% | 83.2% / 13.3% | |
| against 1 / 2 / 3 or more partners: step | 37% / 34% / 27% | 37% / 32% / 25% | |
| strong minim / weak minim / off the tactus: step | 33% / 35% / 47% | 44% / 42% / 43% | 66% / 59% / 90% |
| parallel thirds, share of both-moved | 5.3% | 5.1% | 19.0% |
| contrary, share of both-moved | 56.7% | 58.0% | 56.5% |
| parallel fifths / octaves / unisons | 155 / 299 / 308 | 180 / 337 / 287 | |
| solved | 72 | 69 | |

The note judged against no partner is cured. Against partners the step share did not move:
the melodic charge that was n times is now once, and what prices those steps out is the
pair charges — a parallel octave or fifth with similar motion (a third of the priced-out
steps), the weak-minim dissonance (one in six), similar motion alone (one in ten). The
tie row of §3.3 is gone. The parallel thirds have not moved, as expected: a parallel third
needs two voices stepping together, and the earlier-written voice is fixed (§3.6).

**5.9 The sweep redone after C93** (`max-leap` and `avoid-immediate-repetition` together;
the free voice above; 100 seeds each, 2026-10-26):

| weight | step | repeat | third | parallel 3rds, share of both-moved | contrary | parallel 8ves (count) | solved |
|---|---|---|---|---|---|---|---|
| 1 (the preset) | 47.3% | 20.1% | 19.6% | 5.1% | 58.0% | 337 | 69 |
| 30 | 48.1% | 18.9% | 20.3% | 5.6% | 57.5% | 384 | 77 |
| 100 | 52.0% | 14.7% | 20.4% | 5.7% | 57.0% | 413 | 76 |
| 300 | 56.5% | 11.2% | 20.2% | 5.9% | 55.1% | 548 | 77 |
| 300, before C93 | 44.4% | 13.2% | 26.4% | 6.2% | 54.0% | | 73 |
| corpus | 72.3% | 11.8% | 10.1% | 19.0% | 56.5% | 76 | |

After C93 the weight moves the steps: 47% → 56.5%, and the repeats reach the corpus's
share at 300. The thirds do not move (20%, twice the corpus): a third costs 0.1 × weight
against a repeat's 0.15–0.3 × weight, so the weight converts repeats into steps and thirds
alike, and the steps the pair charges refuse go to a third. Parallel thirds stay at 5–6%
at every weight. Parallel octaves rise with the weight (337 → 548): the dearer the repeat,
the more both voices move, and the earlier-written voice is fixed (§3.6). A second sweep,
pricing the repeat and the leap rows apart, is §5.10.

**5.10 The repeat and leap rows apart** (the free voice above; 100 seeds each):

| repeat weight / leap weight | step | repeat | third | parallel 3rds | 3rds + 6ths | contrary | parallel 8ves (count) | solved |
|---|---|---|---|---|---|---|---|---|
| 300 / 1 | 50.3% | 9.0% | 24.3% | 5.8% | 9.8% | 56.2% | 421 | 80 |
| 300 / 1,000 | 59.7% | 14.9% | 16.8% | 5.0% | 12.6% | 52.6% | 895 | 78 |
| 1,000 / 1,000 | 60.3% | 9.9% | 20.3% | 6.0% | 12.8% | 53.6% | 871 | 75 |
| corpus | 72.3% | 11.8% | 10.1% | 19.0% | 23.9% | 56.5% | 76 (in 1,200 movements) | |

The repeat row alone converts repeats into thirds, not steps. Weights past the 0–100 scale
break the hierarchy of charges: at 1,000 a leap of a third costs 100, the price of a
parallel octave, and the parallel octaves rise twelvefold — the moving voice follows the
fixed one. Parallel thirds stay at 5–6% in every row. Prices are exhausted; the order of
writing is the cause left (`WRITING_THE_VOICES_TOGETHER_PLAN.md`).

**5.11 Two voices after C93** (cantus voice + one free voice above; 100 seeds, all solved):

| | before C93 | after C93 | after C93, similar-motion charge 0 | corpus |
|---|---|---|---|---|
| free voice above (written first, alone): step / repeat / third | 49.6% / 10.9% / 18.9% | 80.3% / 6.2% / 10.4% | 80.6% / 5.9% / 10.4% | 72% / 12% / 10% |
| cantus voice (written second, against it): step / repeat / third | 41.9% / 16.7% / 22.2% | 47.7% / 14.3% / 20.2% | 52.5% / 12.0% / 19.8% | 60–68% / 12% / 11% |
| parallel thirds / sixths, share of both-moved | 3.5% / 3.9% | 3.3% / 4.9% | 7.7% / 13.5% | 19.0% / 4.9% |
| contrary, share of both-moved | 73.2% | 71.5% | 55.2% | 56.5% |
| chains per 1,000 both-moved | 3.7 | 5.3 | 40.3 | 46.3 |

In free fabric the first-written voice has no sounding partner (the scaffold is silent), so
after C93 its line is all its own rules: 80% steps. The second voice, against it, steps
half the time. With the similar-motion charge at zero the chains reach the corpus's rate
and contrary motion lands on the corpus; the thirds-against-sixths split is a spacing
matter (the free voice above sits a sixth or a tenth off). For the fill-in use beside given
voices, the price of similar motion is the lever (Stage 1c), independent of the voice order.

## 6. LIMITATIONS

1. Every change in stages 1 and 2 changes the music of every seed in the Palestrina weights
   (Classical polyphony and Roman school share them); stored auditions of earlier seeds will
   not reproduce.
2. The corpus is texted four-to-six-voice music with homophonic declamation; the generator
   writes free fabric with no text, for any number of voices up to its ceiling — the probe
   measures it at four only because that is the preset's standard texture and the reference
   chosen for this check (his correction, 2026-10-26). Some of the gap may be legitimate (the
   text, and the voice count where the corpus has five or six); how much is unknowable until
   the prices are corrected.
3. Prices only reorder what the gates allow. If the refusals and the voice order are the
   binding cause, stage 1 will plateau; how far it gets is unknowable until measured.
4. A quarter of the seeds do not finish in three minutes today. Changed prices may raise or
   lower that; it is measured at every step.
5. The probe compares shares; it does not hear. His audition is the judge of each stage.
6. The step analysis reads the LAST time each decision was prepared before its note stood,
   and the engine's last scoring of each candidate; where the search revisited a decision
   under a different context the comparison is approximate.
7. Charging the melodic rules once per note (§5.6; in force since C93, 2026-10-26) changes
   what every stored melodic weight means — a weight that acted n times in an n-partner
   texture acts once — so every agent definition's deviations on those rows, and the sweep
   of §5.2, are re-measured after it (§5.9).
8. The fill-in test (§5.7) needs the corpus readable as given voices by the engine; its
   cost is unknown until the readers are looked at.

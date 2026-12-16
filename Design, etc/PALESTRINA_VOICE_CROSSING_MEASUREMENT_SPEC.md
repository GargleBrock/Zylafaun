# Voice-crossing measurement commission: the crossing battery for the `no-voice-crossing` design session

**Written 2026-08-18 in the counterpoint thread (Zylafaun-ctp) under the
user's order of the same day ("1d. Yes, measure first."), from the
seed-1984 phrase-1 finding: the top-ranked voice below the tenor for a
full semibreve at the cadential approach, having sat below the alto for
two semibreves before it — and nothing in the engine reads two free
voices' relative order (`no-voice-crossing` is catalogued `Wired: false`;
windows overlap by construction). EXECUTION BELONGS TO THE
PALESTRINA-STATISTICS THREAD** (folder `E:\ZylaphonX\Zylafaun-palestrina`,
branch `wip/palestrina-statistics`) — that tree holds the corpus and the
analyzers. This spec says WHAT to do; the how is that thread's. Results
land as **§17** of `Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` plus CSVs
in `Tools\PalestrinaCorpus\Results\`, and reach the counterpoint tree at
the next merge. Measure only; wire nothing into the engine.

**Setup.** Use the merged registry corpus — `CorpusLoader.LoadAll`
(1,319 movements expected; the raw loader double-counts the five
contested Masses). Durations in ORIGINAL mensural values; state values in
musical note names and convert to ticks at one place. **Voice identity
for THIS battery is the score order** (the movement's written voice
list, top to bottom), NOT sounding rank — crossing is precisely the
disagreement between written order and sounding order, so the written
order is the reference frame. Keep the ISS-162 lesson in view: the key
for a voice must include Rank/score position, never File+Voice-name alone
(tenor/tenor and calto/calto pairs abound). Where a conditioning variable
is a formal station, use §13's four positional regimes.

**Definition.** At any instant where two voices adjacent IN SCORE ORDER
both sound, they are CROSSED when the written-upper voice's sounding
pitch is BELOW the written-lower voice's (strict; a unison is not a
cross — count unisons separately as their own row). A crossing EPISODE is
a maximal time span over which one ordered pair stays continuously
crossed (a rest in either voice ends the episode; re-crossing after a
rest is a new episode). Measure adjacent pairs as the primary table;
report non-adjacent pairs (voice 1 under voice 3) as a separate, smaller
table — those are the aggravated case.

## The battery

**(a) Prevalence.** Of all sounding time for each adjacent pair class
(outer-top/internal, internal/internal, internal/outer-bottom): the share
spent crossed, the share at the unison, the share in written order.
Report pooled and per pair class, and the share of movements containing
any crossing at all. This is the base-rate number the design session
prices against.

**(b) Episode duration.** The distribution of crossing-episode lengths in
musical values (up to a minim / minim to semibreve / semibreve to breve /
longer), with count, median and the tail listed exactly (every episode
longer than a breve: movement, tick, pair, length). Seed-1984's full
semibreve below the tenor — and two-semibreve stretch below the alto — is
the figure to place against this distribution.

**(c) Which voices cross.** The pair-class table of (a) refined: does
crossing live between the internal voices (the expectation), and how rare
is a crossed pair INVOLVING an outer voice — the outer-bottom especially
(a crossed bass changes the sonority's real bass, which the treatment
grammar keys on). Exact counts for outer-voice episodes if small.

**(d) Entry and exit shape.** For each episode: does the crossing arise
by the upper voice descending, the lower ascending, or both converging;
and is it left by the same voice returning or the other yielding? Report
the four entry x two exit combinations. This decides whether a rule
should charge the MOVER or the STATE.

**(e) Station conditioning.** Episodes by §13's four positional regimes
(0-2q arrival / 2-4q suspension / 4-8q approach / 8+ body), normalized by
each regime's share of sounding time. The engine question underneath: is
crossing body behavior that cadences clean up (the seed-1984 case says
the engine currently allows the opposite), or is it indifferent to
station?

**(f) Imitative-entry crossing.** The share of episodes that begin within
one semibreve after the written-lower voice's entry from a rest (the
classic licensed case — a new entry striking above/below a voice already
sounding mid-line). If the corpus's crossing is mostly THIS figure, the
rule form narrows sharply.

## Battery R — repetition runs (added 2026-08-18 on his order: "add it to the corpus analysis instructions you've got set up")

A gap §16 left: §16.5's cross table counts SINGLE repetitions by value
class (minim repeats 14.0% of minim-class intervals — idiomatic); nothing
measures RUNS of repetition or the oscillation figure. The engine data
this feeds: the C53 `avoid-immediate-repetition` per-class prices are
drafts, and seed-1984's three consecutive repeated minims and E–F–E–F–D–E
noodling have no corpus number to be judged against. Results land as
**§16.10** (an addendum to the melodic-value section, since that is what
it extends), CSVs beside the crossing battery's.

**(g) Repetition-run lengths.** A repetition run = a maximal chain of
consecutive same-pitch notes in one voice (rests break it; a tie is ONE
note, not a repetition — use the §13/D171 written-reading convention and
say so in the section). The run-length distribution (2 / 3 / 4 / 5+),
pooled and conditioned on the run's value class (shortest value in the
run) and on §13's positional regimes. Repeated-note declamation is a real
Palestrina texture — the expectation is that runs exist and live in
minims and semibreves at text-declamation stations; state what is found.

**(h) The oscillation figure.** Maximal chains alternating between
exactly TWO pitches a step apart (A–B–A–B…, length ≥ 4 notes): count,
length distribution, value class, station. This is the "line stands
still" figure of the seed-1984 report; measure whether the corpus writes
it at all beyond the ordinary neighbor-tone pair.

## Closing

Ship the CSVs (`crossing_prevalence.csv`, `crossing_episodes.csv` — one
row per episode with movement, tick, pair, duration, entry/exit shape,
station, entry-proximity flag; `repetition_runs.csv` and
`oscillation_runs.csv` for Battery R). Rebuild the report PDF. House
verification standard: every headline re-derived by independent code from
the raw CSVs; the ISS-166 warning applies to single-round measurements —
state the verification honestly in the section header.

## Consumers (the counterpoint tree, on merge)

The battery is the data for the `no-voice-crossing` rule-form design
session (ruling C55; briefing
`Design, etc\PHRASE1_SEED1984_DESIGN_BRIEFING.md` §4), chosen WITH the
user: price on the crossed state vs duration charge vs charge-the-mover
vs narrower windows, and the licensed-entry exception if (f) supports
one. Battery R is the data for tuning the C53
`avoid-immediate-repetition` per-class prices and for deciding whether
repetition RUNS and the oscillation figure need their own rule — his
call on the numbers. After any wiring, the solve-rate gates re-run; that
cost is unknowable until measured.

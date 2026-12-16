# The chant at twice its written lengths: what it does (2026-11-29, morning)

Counterpoint thread. Written for his question of 2026-11-28, 23:53: "Do we need to measure the
chant at twice its lengths because the chants themselves are written in notes, twice too short?"
The answer given then: the chants are not wrongly written; their ordinary note is a crotchet, as
in modern chant editions, and ruling C12's fifth amendment (2026-11-13) keeps a chant sounding as
the cantus firmus in its written rhythm, so each chant crotchet is read as one of Palestrina's
crotchets. Reading it as a minim is a musical choice and his. The question put, "Shall the
chant's ordinary note be read as a minim when it sounds as the cantus firmus, and I measure what
that does?", was not answered; he resumed the thread with "here, we continue work on the
counterpoint agent branch", so the session measured (his rule: measure first).

NOTHING THE APP DOES WAS CHANGED. Built for the test program only:
`CounterpointAgentDeployment.ProbeCantusLengthFactor` (1 in the app), `CantusFirmusAsWritten.LengthenedBy`,
and the test switch `SILENT_FRAME_CHANT_FACTOR` of `SilentFrameProbe`. With factor 2, where the
chant sounds as the cantus firmus and the piece takes the melody's own length, every start and
length of the chant is doubled after its rhythm is kept as written. Its phrases are told from the
chant as written and doubled with it, so a crotchet rest that becomes a minim rest makes no new
phrase.

## 1. What was measured

Agent "Friday the 13th, #1", seeds 1 to 30 in each of the eight modes (240 pieces a set), one
pool, the style as shipped (the cadence experiments off), the melody store unchanged through the
runs. The doubled pieces are twice as long, so they were given 120 seconds each against 60.

* first technique (Rhythm figures), chant as written, 60 s: 213 of 240 written;
* first technique, chant doubled, 120 s: 171 of 240;
* first technique, chant doubled, 120 s, the search's work allowance for a phrase doubled
  (`SILENT_FRAME_BUDGET=2`, since the phrases are twice as long): 177 of 240;
* second technique (Note by note), as written 233 of 240, doubled 236 of 240.

THE SECOND TECHNIQUE IS NOT TOUCHED by the doubling: there the chant is not heard, the voice in
its place is written note by note on the semibreve frame (C154), and every figure of the two sets
is the same to the first decimal; the three pieces more were written by the longer time allowed.
Everything below is the first technique.

Palestrina: his 499 four-voice movements. Each deviation is against Palestrina's figure, in
percent of it.

## 2. The figures

| Figure | Palestrina | as written | deviation | doubled | deviation | doubled, twice the allowance | deviation |
|---|---|---|---|---|---|---|---|
| Pieces written, of 240 | n/a | 213 | n/a | 171 | n/a | 177 | n/a |
| Semibreves a piece (his: a movement) | 99.4 | 107.84 | +8% | 216.07 | +117% | 215.92 | +117% |
| Of the voices sounding at a moment, the share that hold | 38.5% | 10.5% | -73% | 26.8% | -30% | 26.8% | -30% |
| Moments where all four voices strike (share of the moments) | 9.1% | 64.7% | +607% | 37.2% | +306% | 37.2% | +307% |
| Parallel octaves, unisons or fifths in 1,000 moments where two voices both move | 0.23 | 143.22 | +61694% | 55.48 | +23836% | 55.53 | +23858% |
| The same in 100 semibreves | 0.06 | 98.48 | +152549% | 18.5 | +28577% | 18.59 | +28715% |
| Written voices' notes that are crotchets | 20.9% | 81.4% | +290% | 46.9% | +125% | 46.8% | +125% |
| ... minims | 41.1% | 6.8% | -83% | 42.6% | +4% | 42.5% | +3% |
| ... semibreves | 24.0% | 4.1% | -83% | 4.9% | -80% | 4.9% | -79% |
| Suspension cadences a piece (his: a movement) | 7.56 | 0.40 | -95% | 1.44 | -81% | 1.47 | -81% |
| Suspension cadences in 100 semibreves | 7.61 | 0.37 | -95% | 0.67 | -91% | 0.68 | -91% |
| Complete triad, share of sounding time | 50.4% | 43.9% | -13.0% | 50.8% | +0.7% | 50.7% | +0.5% |
| One voice resting, share of time | 9.4% | 0.1% | -98.5% | 3.7% | -61.1% | 3.6% | -62.0% |
| Cadences after which every voice falls silent within two semibreves | 0.6% | 11.6% | +1728% | 30.9% | +4758% | 31.2% | +4799% |

Why pieces were not written: as written, all 27 at the time limit; doubled, 49 at the work
allowance for a phrase and 20 at the time limit; doubled with twice the allowance, 42 and 21. The
allowance is therefore not the main cause: the longer chant notes are harder for the search.

## 3. What it shows

1. The written voices come to Palestrina's proportions of minims (42.6% against his 41.1%) and of
   complete triads (50.8% against 50.4%). Crotchets fall from 81% to 47% (his 21%), and the share
   of sounding voices that hold rises from 10.5% to 26.8% (his 38.5%).
2. Parallel octaves, unisons and fifths fall to about two fifths in 1,000 moments where two voices
   move (143 to 55) and to one fifth in 100 semibreves (98 to 18.5). They remain hundreds of times
   his rate: the doubling does not remove them, and the first technique still cannot refuse them
   (C157; C158 refuses them under Note by note only).
3. Suspension cadences rise little: 0.37 to 0.67 in 100 semibreves against his 7.61.
4. Costs: 42 pieces fewer written of 240 (213 to 171); every piece twice as long (216 semibreves
   against his 99.4 a movement); the silence after a cadence grows (31% of cadences against his
   0.6%), presumably because the chant's rests between phrases double with it; not traced.

## 4. Limitations

* The pieces were not heard.
* The doubling was measured only with the style as shipped; the cadence experiments of C156
  (tenth to thirteenth amendments) were off. The C156 ninth amendment (the chant's note before
  its last held a semibreve, shipped on) acts on the doubled chant as on the chant as written.
* Reading the ordinary note as a minim would amend C12's fifth amendment (2026-11-13), which keeps
  the chant's rhythm as written. It is his to decide; nothing has been changed in the app.
* A piece of the program twice as long is set against Palestrina's movements: per-piece counts
  are given in 100 semibreves where that matters.

Sets in session fa498ea4's scratchpad (x1-first, x2-first, x2b-first, x1-two, x2-two), with the
scripts compose.ps1 and measure.ps1 and the full tables m-*.md and f-*.md.

## 5. Later the same day: the chant sounding under Note by note (ruling C159)

Told that under Rhythm figures "all the voices move whenever the chant moves", he said: "Okay,
that's the problem that must be corrected." A first correction was built as an experiment on a
switch, off as shipped (ruling C159, the full account): the style value "Chant sounds under note
by note". With it on, under Note by note, the melody sounds in the place of the voice that
technique writes in the chant's register, and every written voice is judged against it. The
written voices keep the bar's beats.

Trials: 4 seeds in each of the eight modes, 32 pieces a trial, agent "Friday the 13th, #1".
"Rule (e)" is the chant-passing rule: a chant note struck dissonant under a written voice's held
note must be a crotchet or shorter on the bar's second or fourth crotchet that comes and goes by
step, or make the held note a suspension. Palestrina's figure does not exist for these rows: they
count pieces the search finished.

| Trial | Chant's lengths | Seconds a piece | Pieces written, of 32 |
|---|---|---|---|
| As built (rule (e) on, parallels refused, cadences and imitation planned) | as written | 60 | 1 |
| Rule (e) off | as written | 60 | 3 |
| Parallels the last choice instead of refused | as written | 60 | 2 |
| Rule (e) off and parallels the last choice | as written | 60 | 9 |
| No cadences planned | as written | 60 | 0 |
| No imitation planned | as written | 60 | 6 |
| Neither planned | as written | 60 | 2 |
| Neither planned, parallels the last choice | as written | 60 | 6 |
| As built | twice | 60 | 3 |
| As built | twice | 120 | 5 |
| Parallels the last choice | twice | 60 | 14 |
| Parallels the last choice | twice | 120 | 16 |
| Rule (e) off | twice | 60 | 1 |
| Neither planned | twice | 60 | 2 |
| Neither planned, parallels the last choice | twice | 60 | 21 |
| As built | four times | 180 | 5 |
| Parallels the last choice | four times | 180 | 19 |

What the trials show:

1. The experiment is not usable as built, and no trial reaches two thirds of the pieces.
2. The cadence and imitation plans are NOT the main cause (the session first said they were, and
   corrected it): with neither planned, 2 of 32 are written.
3. With neither planned and the chant as written, rule (e) makes 826,055 of the refusals named at
   the dead ends, against 90,035 between two struck notes. The chant moves mostly in crotchets
   (74.6% of its notes), by leap as well as by step, on the bar's strong crotchets as well as its
   weak ones; Palestrina's crotchets are mostly passing notes on weak crotchets. A written voice
   can seldom hold a note while such a chant moves under it, is driven to move with the chant,
   and then meets the refusal of parallel octaves, unisons and fifths (C158).
4. With the chant at twice its lengths rule (e) nearly stops refusing (12,714). What remains is
   the refusal of parallels (5 written against 16 at 120 seconds) and the time a piece twice or
   four times as long takes (at four times its lengths every piece not written stopped at the
   time limit or, in 2 cases, at the work allowance).

With the switch off both techniques compose as before: Rhythm figures 211 of the 211 pieces written
in both sets identical; Note by note 232 of 233 identical to that morning's set, the other
(Hypomixolydian seed 29) identical to the set of the night before; three runs of the build repeat
each other in all 233. Found beside it, not traced: three Note-by-note pieces of 233 differ
between the set of 2026-11-28 23:39 and that of 2026-11-29 09:20, with the same chant.

Trial sets t1 to t7, p1 to p6, q1 to q4, v-two, v-two-b, v-two-c and v-first in the same scratchpad;
scripts matrix.ps1, matrix2.ps1, matrix3.ps1, verify.ps1, verify2.ps1, tally.ps1.

## 6. What the chant itself allows to be held against it (his question on plans)

He asked whether the program looks ahead in the known cantus firmus when it chooses a note's
length (it does, for the span of that one note: every pair of a length and a pitch is tested
against all the chant notes under it before it is chosen; it plans nothing beyond the note's end
and does not plan the voices jointly), and then: "is it worthwhile looking into creating such
plans?" A plan cannot make a held note where the given line allows none, so the room the line
leaves was measured, apart from any search: probe `Tests/Zylafaun.Tests/HeldAgainstGivenLineProbe.cs`
(HELD_AGAINST_OUT, _CORPUS, _SETS).

One voice is the given line: in Palestrina's 499 four-voice movements every voice in turn (1,996
lines); in the program's pieces the cantus firmus (213 pieces as written, 171 at twice its
lengths, 19 at four times). A place is a point of the minim grid where the line sounds. A pitch
class can be held from a place where it is consonant with the line's note at the start and with
every note the line strikes under the hold, except a crotchet off the minim grid that comes and
goes by step as a passing note or a lower neighbour (rule (e)). The suspension licence is not
counted, so the shares are somewhat below what the rules allow. Each deviation is against
Palestrina's figure.

| Figure | Palestrina, each voice in turn | chant as written | deviation | chant at twice its lengths | deviation | chant at four times | deviation |
|---|---|---|---|---|---|---|---|
| Notes of a crotchet or shorter, share of the line's notes | 22.5% | 74.0% | +229% | 0.0% | -100% | 0.0% | -100% |
| Of those crotchets, struck on the minim grid | 32.5% | 50.1% | +54% | n/a | n/a | n/a | n/a |
| Of those crotchets, reached and left by step | 79.8% | 28.0% | -65% | n/a | n/a | n/a | n/a |
| Of those crotchets, licensed when dissonant under a held note | 53.7% | 9.7% | -82% | n/a | n/a | n/a | n/a |
| Moves from note to note that are leaps | 19.5% | 18.5% | -5% | 18.6% | -5% | 26.7% | +37% |
| Mean length of a note in crotchets | 2.65 | 1.41 | -47% | 2.80 | +6% | 7.41 | +180% |
| Held a MINIM: two different consonant pitch classes can both be held | 99.8% | 96.4% | -3% | 100.0% | 0% | 100.0% | 0% |
| Held a MINIM: a complete major or minor triad can be held | 95.7% | 72.8% | -24% | 98.8% | +3% | 98.8% | +3% |
| Held a MINIM: pitch classes that can be held, mean | 4.81 | 4.19 | -13% | 4.90 | +2% | 4.96 | +3% |
| Held a SEMIBREVE: two different consonant pitch classes can both be held | 93.8% | 80.2% | -15% | 94.1% | 0% | 97.8% | +4% |
| Held a SEMIBREVE: a complete major or minor triad can be held | 64.7% | 43.5% | -33% | 62.8% | -3% | 81.4% | +26% |
| Held a SEMIBREVE: pitch classes that can be held, mean | 3.81 | 3.24 | -15% | 3.92 | +3% | 4.48 | +18% |

What it shows:

1. The chant as written is a harder given line than one of Palestrina's voices, by its crotchets:
   three quarters of its notes against his 22.5%, and only 28% of them come and go by step
   against his 80%.
2. It still leaves much room: a complete triad can be held a minim at 73% of the places, two
   consonant pitches at 96%.
3. At twice its lengths the chant leaves as much room as one of Palestrina's own voices leaves
   the others (98.8% against 95.7% for a minim, 62.8% against 64.7% for a semibreve).
4. The search of section 5 finds little of that room: 1 to 9 pieces of 32 with the chant as
   written, 5 to 16 at twice its lengths. So the statement of section 5 that the chant's
   crotchets are THE cause was too strong (and rule (e) alone was never the cure: switched off,
   3 of 32). The chant's rhythm is one cause; the larger loss lies in how the voices are found,
   one voice whole before the next, each against the chant alone or against what stands. What
   exactly stops that search is NOT pinned down: the plans, rule (e) and the refusal of
   parallels were each switched off alone and none of them is the cure.
5. A plan made ahead from the known chant (a sonority that can be held, chosen for each stretch
   before the voices are composed) is therefore worth designing. What the figure does not count:
   each voice's own line (its leaps, its range), the connection of one sonority to the next
   without parallels, and the imitation and cadence plans.

Full tables: held-against.md in the same scratchpad (script held.ps1).

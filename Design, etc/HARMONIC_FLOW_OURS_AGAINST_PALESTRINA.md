# Harmonic Flow Analysis: fifty of our pieces against the Palestrina corpus

Written 2026-11-19 on the Harmonic Flow thread (`wip/harmonic-flow`), at his order: "Create 50
Palestrina-style compositions using the current version of the Counterpoint agent. Run the
analyzer on all of them. Then run the analyzer on the Palestrina corpus that we have. Then
compare the results of ours and Palestrina's, and see if there's anything useful that can be
said of that comparison."

**Corrected the same day.** The first writing of this document sorted our pieces into five
modes and spoke of pieces "declared Aeolian on D" that sang B natural. His question ("in
Aeolian mode, starting on D, B has to be flat. Does it not?") showed the fault: it does, and no
piece was ever declared Aeolian. The agent's pieces carry no declared mode at all; the labels
were the window's own guess (finding 2 below). The agent composed all fifty in its default
mode, Dorian on D, and they are measured here as Dorian on D against Palestrina's Dorian.

**Widened the same afternoon.** His remark: "I'm not sure it was advisable to use the same
mode for all 50." Fifty pieces were then composed in each of the four modes the agent
composes in. The findings below are of the Dorian pieces, as first written; what the other
three modes added, and what they overturned, is under "Across the four modes" in the trials
section. In short: the faults stand in every mode, Dorian is the agent's best mode, and the
B flat fault is a different fault in each mode.

**Built the same day.** His answer to the first ruling: "yes yes, for the classical polyphony
idiom, we want everything tuned to weights and heuristics that meet that end", corrected to
"classical polyphony idiom style". The endings, the bass price and the B flat price by mode
are now values of the Classical polyphony style itself (rulings C142 to C145); the agent
composes that way with no switch set. See "What was built into the Classical polyphony
style", after the trials section. What is not yet met, and the next ruling wanted (how the
lowest voice comes to the last sonority), are at the end of that section.

## What was done

- **Our pieces.** The Counterpoint agent as it stands on master at the 2026-11-19 morning full
  merge (`377a237b`), Classical polyphony preset, its preset texture of four voices (two above
  and one below the Cantus line), composing headlessly from a commissioned chant, in the
  agent's default mode, Dorian on D. Seeds 1 to 72 were tried, 120 seconds each; 59 finished;
  the first 50 in seed order (seeds 1 to 60 less the ten that did not finish) are the sample.
  They are saved as compositions in `Tools\PalestrinaCorpus\Results\GeneratedFlowCompositions`
  (not in git), one file per seed, and each opens in the app and in the Harmonic Flow Analysis
  window.
- **The analyzer.** Every piece was read by the same code the Harmonic Flow Analysis window
  runs (checked event for event against the window's own call on five pieces).
- **The corpus.** All 1,319 movements, through the same code. The comparison column in every
  table ("corpus, same mix of modes") is Palestrina's 136 Dorian movements in four voices.
- **A fairness correction.** The window's expectation tables were made from the corpus, so a
  corpus movement scored against them is scored on what the tables already know. Here each
  corpus movement is scored against tables made without it. The correction turned out small
  (0.94 bits against 0.96).
- **The probe** is `Tests\Zylafaun.Tests\HarmonicFlowComparisonProbe.cs`; it writes the tables
  below and can be run again at any time.

## What can usefully be said

**1. The analyzer tells our pieces from Palestrina's almost without error.** On Prospect
(how well each harmony fits what the ear expects from the two before it), our pieces average
0.43 bits over chance and his Dorian movements 0.94 (ours 54% lower). 49 of our 50 pieces lie
below the level that 95% of his movements exceed. On Retrospect all 50 do (0.26 against 1.14,
77% lower). So the window's measure is a usable yardstick for the agent: a change to the
agent can be judged by whether these two figures move toward his.

**2. The window misnamed the mode of thirty of our fifty pieces (mended the same day).** The
agent did not write its mode into the composition, so the window worked it out from the lowest
tone of the last sonority and from whether B flats outnumber B naturals. It read 20 of the 50
as Dorian on D; the rest as Aeolian on D (13), Aeolian on A (5), Mixolydian on G (5), Phrygian
on E or A (4), Lydian on F or B flat (2) and Dorian on G (1), and scored each against the wrong
expectations (a mean Prospect of 0.36 where the true mode gives 0.43). At his "yes." the agent
now writes its mode into each piece and the window reads it. The two causes of the misreading
were real faults of the pieces and not only of the window; they are the next two findings.

**3. A third of our pieces do not end on the final, and almost none ends as he ends.** (The
cause in the agent, and a trial that mends it, are under "The trials" below.)
  - 17 of the 50 end with a tone other than D at the bottom: A (7 pieces), G (6), E (2),
    F (1), B flat (1).
  - His Dorian movements end on a sonority with a major third in 74%, with no third in 24%,
    with a minor third in 2%. Ours: a major third in 8%, no third in 34%, a minor third in 58%.
    Of the 33 pieces that do end over D, none has the raised third (F sharp).

**4. We sing twice his B flat, and almost none of his raised notes.**
  - B flat takes 5.4% of all note time in ours and 2.1% in his Dorian (155% more); B natural
    7.1% against 6.3%. B flats are 44% of all our B's, and 16 pieces hold more B flats than
    B naturals. A sonority rooted on B flat is 8.5% of our root events and 2.6% of his (228%
    more).
  - The raised seventh (C sharp) takes 0.4% of our note time and 1.4% of his (69% less); the
    raised third (F sharp) 0.0% against 1.5%. Diminished sonorities, which he writes at
    cadences, are 0.4% of our events and 3.1% of his (88% fewer).
  - About half of the shortfall in Prospect stands here: the events on a degree he seldom uses
    in Dorian, with the two events after each, are 31.3% of our music (20.1% of his) and fit at
    -0.33 bits (his 0.25).

**5. The other half is ordinary harmony in the wrong order, and the bass is the place to
look.** With those events set aside, our fit is still 0.79 against his 1.11 (29% lower).
  - The lowest voice carries the third of the sonority in 35.4% of our events and 20.5% of his
    (73% more); the root in 57.2% against 68.6%. 46 of our 50 pieces have more thirds in the
    bass than 95% of his movements.
  - The root moves by a third in 32.3% of our moves and 18.0% of his (79% more); by a fifth or
    fourth in 25.8% against 32.8% (21% fewer); it stays, with the sonority changing over it,
    in 16.4% against 23.6% (30% fewer). Of the 0.51-bit gap, 0.20 comes from this different
    mix of moves and 0.31 from a worse fit inside each kind of move.

**6. In Palestrina the harmony that follows explains the one before; in ours it does not.**
His Revelation averages +0.21 bits (a harmony fits better once the next two are heard); ours
averages -0.16, and 45 of 50 pieces lie below his 5th percentile. Harmonies that look worse
in hindsight by a bit or more are 17.7% of ours and 8.0% of his (120% more).

**7. Our closes are not prepared.** In Palestrina the fit rises through the last four
harmonies before a pause: 0.96, 1.05, 1.32, 1.38 bits. In ours it lies flat and then jumps at
the last: 0.34, 0.35, 0.39, 0.69.

**8. Dissonance drives his harmony twice as often as ours.** A harmony entered under a
suspension is 11.4% of his events and 5.0% of ours (56% fewer); the sonority a suspension
makes (a fifth with an added tone) 11.0% against 5.1%. Harmonies entered under an
appoggiatura, which he scarcely writes, are 0.51% of his and 1.87% of ours (more than three
and a half times as many).

**9. Our pieces do not teach the ear their own habits.** The Piece so far curve, over each
piece's first hundred root events, averages 0.21 bits in ours and 0.44 in his (52% lower): a
Palestrina movement repeats its own root successions and ours seldom do.

**10. What already conforms.** Harmonic rhythm: 192.1 root events per 100 semibreves in ours
and 194.7 in his (1% fewer); a root event lasts 1.01 minims against 0.99. The share of
complete triads (50.1% against 50.6%), of root moves by step (24.8% against 23.8%) and the
balance of major and minor (38.0% and 43.0% against 35.3% and 39.8%) are close. And measured
by root succession our pieces are recognisably Dorian: 45 of 50 fit the Dorian expectations
better than any other mode's (90%; 88% of his movements fit their own mode best).

## The trials: getting our figures closer to his

His second order, 2026-11-19: "I need to be gone for some hours. Can I just set you up to
grind away on figuring out how to get our percentages here closer to his?" What follows was
done unattended.

**What went into the app (his "yes." the same day).** The agent now writes the mode it
composed in into each piece (`CounterpointAssetAdapter.ReadModeName`, called where
`CounterpointAgentDeployment` assembles the piece). The Harmonic Flow Analysis window reads it
and no longer guesses: for the fifty pieces it now reads Dorian on D fifty times.

(This section is the record of the trials as they stood that afternoon. Trials 1, 2 and 3
have since been built into the Classical polyphony style, trial 3 in a by-mode form; see the
section after this one. Trial 4 is still a trial.)

**Everything else is a trial, switched off.** Each is a switch in the agent's code that
changes nothing until it is set, so the app composes exactly as before (the fifty pieces
composed again with the switches in place and off came out note for note the same, checked
voice by voice; and the whole test suite passes, 5,705 tests). The
agent's code is the counterpoint thread's; these trials were built on `wip/harmonic-flow` and
reach that thread at the next full merge. Each needs his ruling before it becomes the agent's
behaviour.

### What each trial is, and what in the agent caused the fault

**Trial 1, the ending.** Two faults, two causes.
- *Ending off the final.* The form planner closes the piece's last point on the final only 28
  times in 37 (`FormPlannerOptions.LastPointOnFinalRate`, ruling C37.1), a figure taken from
  the corpus: his last SUSPENSION cadence is on the final in 28 of 37 movements. But the agent
  ends the piece on that cadence, where he goes on after it to the final. So about a quarter
  of our pieces ended on another tone. The trial sets the rate to 1: the last point always
  closes on the final. (The other way to keep his 28 in 37 would be to let the last cadence
  fall elsewhere and then add a short close that brings the piece home; that is not built.)
- *The minor third at the end.* A voice completing a cadence draws its closing tone among the
  final, the fifth and "the mode's own third" (`CadencePlanner.PlanCompletingVoice`, ruling
  C97), which in Dorian is the minor third, F. He ends on the major third or on none. The
  trial, at the piece's last close only: one completing voice takes the major third (F sharp)
  in three pieces of four, his Dorian rate (his rate differs by mode; see "Across the four
  modes" below); in the fourth no completing voice takes a third; and no voice may close on
  the minor third.

**Trial 2, the bass.** Nothing in the search told the lowest voice from any other when a
sonority was weighed, so the lowest voice took the third of the sonority as readily as the
root. The trial is a price (`JointVoiceSearchEngine.ProbeThirdInBassPrice`) on a note that
puts a sixth and no fifth over the lowest sounding voice. Fitted at 100: at 0 the third is in
the bass in 35.4% of root events, at 100 in 21.2%, at 200 in 19.2%, at 300 in 18.4%; his
20.5%.

**Trial 3, B flat.** Ruling C14.5 admits to the mode every note the chant sings, and the
commissioned Dorian chants sing B flat and almost never B natural (9 B flats to 0 B naturals
in a typical one). So B flat was as free as B natural in every voice. The trial is a price
(`ProbeFlatFormPrice`) on the flatter form of a degree the mode holds in two forms; the rules
that forbid B natural where it would make a tritone are untouched, so B flat keeps the places
that need it. Fitted at 40: B flat takes 5.4% of note time at 0, 2.6% at 25, 2.1% at 40, 1.7%
at 60 and above; his 2.1%. This price was fitted in Dorian and holds only there; the
four-mode measurement below replaced it with a price that follows each mode's own figures.

**Trial 4, how the root moves (two forms, less sure than the first three).**
- *4a, by kind of move.* A price (`ProbeRootMovePricePerBit`) on the root's move from the
  sonority standing before a note to the sonority the note makes, by how much rarer than a
  held root each kind of move is in his Dorian movements (a move by a third costs about three
  and a half times a move down a fifth). At 120 per bit.
- *4b, by his own expectations.* The same price, but weighed by the window's own tables: how
  unexpected the root is, in Dorian, after the two roots before it. At 60 per bit. Because the
  window's Prospect curve measures this same expectation, under 4b that curve is no longer an
  independent witness; the other figures still are.

### The result, on seeds the prices were not fitted on

The prices were fitted on seeds 1 to 72. The table is seeds 101 to 172, each trial added to
the ones before it; 72 seeds tried, the first 50 that finished measured (all that finished,
where fewer than 50 did).

| measure | as it stands | 1 endings | 2 + bass | 3 + B flat | 4a + root moves | 4b + his expectations | Palestrina |
|---|---|---|---|---|---|---|---|
| seeds solved of 72 | 52 | 52 | 50 | 53 | 58 | 48 |  |
| Prospect fit, mean bits | 0.48 (-49%) | 0.48 (-49%) | 0.52 (-45%) | 0.57 (-39%) | 0.62 (-34%) | 0.65 (-31%) | 0.94 |
| Retrospect fit, mean bits | 0.34 (-70%) | 0.32 (-72%) | 0.40 (-65%) | 0.43 (-62%) | 0.52 (-54%) | 0.55 (-52%) | 1.14 |
| Revelation, mean bits | -0.14 (-167%) | -0.14 (-167%) | -0.11 (-152%) | -0.13 (-162%) | -0.10 (-148%) | -0.09 (-143%) | 0.21 |
| Piece so far fit, first 100 events | 0.20 (-55%) | 0.20 (-55%) | 0.24 (-45%) | 0.25 (-43%) | 0.28 (-36%) | 0.28 (-36%) | 0.44 |
| pieces ending over the final, % | 72 (-28%) | 100 (0%) | 100 (0%) | 100 (0%) | 100 (0%) | 100 (0%) | 100 |
| last sonority with a major third, % | 8 (-89%) | 68 (-8%) | 66 (-11%) | 72 (-3%) | 72 (-3%) | 67 (-9%) | 74 |
| last sonority with a minor third, % | 66 (+3200%) | 0 (-100%) | 0 (-100%) | 0 (-100%) | 0 (-100%) | 0 (-100%) | 2 |
| last sonority with no third, % | 26 (+8%) | 32 (+33%) | 34 (+42%) | 28 (+17%) | 28 (+17%) | 33 (+38%) | 24 |
| B flat, % of note time | 5.2 (+148%) | 5.2 (+148%) | 5.4 (+157%) | 2.0 (-5%) | 2.1 (0%) | 1.9 (-10%) | 2.1 |
| B natural, % of note time | 7.4 (+17%) | 7.4 (+17%) | 6.7 (+6%) | 9.2 (+46%) | 9.1 (+44%) | 9.2 (+46%) | 6.3 |
| C sharp (raised seventh), % of note time | 0.5 (-64%) | 0.6 (-57%) | 0.5 (-64%) | 0.5 (-64%) | 0.6 (-57%) | 0.5 (-64%) | 1.4 |
| F sharp (raised third), % of note time | 0.1 (-93%) | 0.4 (-73%) | 0.4 (-73%) | 0.5 (-67%) | 0.4 (-73%) | 0.5 (-67%) | 1.5 |
| root on B flat, % of root events | 7.5 (+188%) | 7.5 (+188%) | 7.3 (+181%) | 3.3 (+27%) | 3.8 (+46%) | 2.5 (-4%) | 2.6 |
| root on a seldom-used degree, % | 11.7 (+54%) | 11.8 (+55%) | 10.7 (+41%) | 8.2 (+8%) | 8.6 (+13%) | 7.4 (-3%) | 7.6 |
| third in the lowest voice, % | 34.8 (+70%) | 34.6 (+69%) | 20.5 (0%) | 21.5 (+5%) | 22.8 (+11%) | 23.6 (+15%) | 20.5 |
| root in the lowest voice, % | 57.8 (-16%) | 58.0 (-15%) | 72.3 (+5%) | 71.2 (+4%) | 70.8 (+3%) | 70.1 (+2%) | 68.6 |
| root moves by a third, % | 32.1 (+78%) | 31.7 (+76%) | 27.9 (+55%) | 29.2 (+62%) | 24.3 (+35%) | 27.8 (+54%) | 18.0 |
| root moves by a fifth or fourth, % | 26.8 (-18%) | 26.8 (-18%) | 26.8 (-18%) | 25.9 (-21%) | 30.3 (-8%) | 29.3 (-11%) | 32.8 |
| root moves by step, % | 23.0 (-3%) | 23.2 (-3%) | 24.8 (+4%) | 23.9 (0%) | 21.6 (-9%) | 21.3 (-11%) | 23.8 |
| root stays, % | 17.3 (-27%) | 17.5 (-26%) | 19.6 (-17%) | 20.2 (-14%) | 22.9 (-3%) | 20.9 (-11%) | 23.6 |
| entered under a suspension, % | 5.1 (-55%) | 5.2 (-54%) | 4.9 (-57%) | 4.9 (-57%) | 5.4 (-53%) | 5.3 (-54%) | 11.4 |
| entered under an appoggiatura, % | 2.10 (+312%) | 2.08 (+308%) | 2.30 (+351%) | 2.48 (+386%) | 2.18 (+327%) | 2.13 (+318%) | 0.51 |
| diminished sonorities, % | 0.3 (-90%) | 0.4 (-87%) | 0.3 (-90%) | 0.3 (-90%) | 0.3 (-90%) | 0.4 (-87%) | 3.1 |
| complete triads, % | 50.2 (-1%) | 50.4 (0%) | 49.3 (-3%) | 49.1 (-3%) | 46.0 (-9%) | 45.2 (-11%) | 50.6 |
| bare third or sixth, % | 30.0 (+28%) | 29.7 (+26%) | 29.2 (+24%) | 28.6 (+22%) | 32.1 (+37%) | 32.3 (+37%) | 23.5 |
| fit, three events before a pause | 0.24 (-75%) | 0.21 (-78%) | 0.44 (-54%) | 0.45 (-53%) | 0.44 (-54%) | 0.61 (-36%) | 0.96 |
| fit, two events before a pause | 0.71 (-32%) | 0.75 (-29%) | 0.63 (-40%) | 0.63 (-40%) | 0.65 (-38%) | 0.72 (-31%) | 1.05 |
| fit, one event before a pause | 0.75 (-43%) | 0.79 (-40%) | 0.71 (-46%) | 0.80 (-39%) | 0.80 (-39%) | 0.87 (-34%) | 1.32 |
| fit, the last event before a pause | 0.91 (-34%) | 1.02 (-26%) | 0.90 (-35%) | 1.02 (-26%) | 0.72 (-48%) | 0.96 (-30%) | 1.38 |
| root events per 100 semibreves | 196.3 (+1%) | 196.4 (+1%) | 186.9 (-4%) | 191.9 (-1%) | 180.9 (-7%) | 181.2 (-7%) | 194.7 |
| median semibreves per piece | 58.0 (-26%) | 58.0 (-26%) | 55.5 (-29%) | 57.0 (-27%) | 59.0 (-24%) | 52.5 (-33%) | 78.0 |

- **as it stands**: none (the agent as it stands)
- **1 endings**: the last point always closes on the final, the major third at the piece's last close
- **2 + bass**: the last point always closes on the final, the major third at the piece's last close, a price of 100 on the third in the lowest voice
- **3 + B flat**: the last point always closes on the final, the major third at the piece's last close, a price of 100 on the third in the lowest voice, a price of 40 on the flat form of a two-form degree
- **4a + root moves**: the last point always closes on the final, the major third at the piece's last close, a price of 100 on the third in the lowest voice, a price of 40 on the flat form of a two-form degree, a price of 120 per bit on the rarer root moves
- **4b + his expectations**: the last point always closes on the final, the major third at the piece's last close, a price of 100 on the third in the lowest voice, a price of 40 on the flat form of a two-form degree, a price of 60 per bit on the rarer root moves (weighed by his own Dorian expectations, the window's tables)

### What the trials did, in Dorian

- **Endings (trial 1): mended.** Every piece ends over the final (72% before); the last
  sonority holds a major third in 68% to 72% of pieces (8% before; his 74%), a minor third in
  none (66% before; his 2%).
- **The bass (trial 2): mended.** The third is in the lowest voice in 20.5% of root events
  (34.8% before; his 20.5%), the root in 72.3% (57.8% before; his 68.6%, so a little over).
- **B flat (trial 3): mended in Dorian only.** B flat takes 2.0% of note time (5.2% before;
  his 2.1%); roots on B flat 3.3% of root events (7.5% before; his 2.6%). B natural rose to
  9.2% (his 6.3%): the sixth degree as a whole is now sung more than he sings it. Outside
  Dorian this price does not hold, and a by-mode form takes its place (see "Across the four
  modes" below).
- **Root moves (trial 4): moved part of the way.** With 4a the root moves by a fifth or fourth
  in 30.3% of moves (26.8% before; his 32.8%), by a third in 24.3% (32.1%; his 18.0%), and
  stays in 22.9% (17.3%; his 23.6%). It costs something: complete triads fall from 49% to 46%
  (his 50.6%), bare thirds and sixths rise from 29% to 32% (his 23.5%), and the harmony moves a
  little slower (181 root events per 100 semibreves against his 195).
- **The expectation curves rose between a fifth and a third of the way to his.** Prospect: 0.48 as the agent
  stands, 0.57 with trials 1 to 3, 0.62 with 4a, 0.65 with 4b; his 0.94. Retrospect: 0.34,
  0.43, 0.52, 0.55; his 1.14.
- **The search is not slowed.** Seeds finished out of 72: 52 as it stands; 52, 50, 53 and 58
  as trials 1, 2, 3 and 4a are added. 4b finished 48: it turns off one of the search's
  short cuts, and would need that restored before it could be used.

### What the trials did not touch, and where it lies

- **Suspensions and appoggiaturas.** A harmony entered under a suspension stays at 5% (his
  11.4%), under an appoggiatura at 2% (his 0.5%). This is the dissonance treatment, the
  counterpoint thread's standing work (its rulings on suspension figures); nothing here was
  aimed at it.
- **The raised notes inside the piece.** C sharp stays at 0.5% of note time (his 1.4%) and
  F sharp at 0.4% to 0.5% (his 1.5%); diminished sonorities at 0.3% (his 3.1%). The agent
  raises the leading note at the cadences it plans, and now the third at the last one; he
  raises them at many more closes inside the piece than we plan.
- **Revelation.** Still below zero (-0.10 against his +0.21): what follows a harmony still
  does not explain it.
- **The approach to a close.** His fit climbs through the last four harmonies before a pause
  (0.96, 1.05, 1.32, 1.38); with trials 1 to 3 ours reads 0.45, 0.63, 0.80, 1.02: better at
  the close itself, still unprepared three harmonies out.
- **Length.** Our pieces run 55 to 59 semibreves at the median; his movements 78.

### Across the four modes (added the same afternoon)

His remark on reading the result above: "I'm not sure it was advisable to use the same mode
for all 50." And then: "we can expand the number of generated examples to test against if
that would be statistically relevant with multiple modes." One mode had not been chosen: the
probe named no mode, and the agent fell to its default, Dorian on D, every time. It mattered,
as the figures below show.

**What was composed.** The agent composes in four modes, the four the chant generator makes:
Dorian on D, Phrygian on E, Lydian on F and Mixolydian on G. It cannot be asked for Aeolian
or Ionian, which are 139 of his 495 classified four-voice movements (98 and 41). Fifty pieces
were composed in each of the four modes (72 seeds tried for each set; Dorian on seeds 101 to
172, which no price was fitted on, the other modes on seeds 1 to 72), in four sets each:

- the agent as it stands;
- with trials 1 to 3 as they were fitted in Dorian;
- with trials 1 and 2 and the B flat price in a by-mode form (described below);
- that, with trial 4a added.

Sixteen sets of fifty, 800 pieces. Every set finished at least 50 of its 72 seeds (as it
stands: Dorian 52, Mixolydian 56, Lydian 56, Phrygian 59; with all the trials: 56, 57, 60, 65).

**Why fifty in each mode and not fifty in all.** Fifty spread across the modes in his
proportions would have left Phrygian with 5 pieces and Lydian with 8. So each mode is measured
on its own fifty against his four-voice movements of that mode (136 Dorian, 129 Mixolydian,
56 Lydian, 35 Phrygian), and the four are also laid together in his proportions: all 50
Dorian pieces, 47 Mixolydian, 21 Lydian and 13 Phrygian, 131 pieces, against his movements of
those four modes in the same proportions.

**How sure fifty pieces are.** A share near 70% measured on 50 pieces is uncertain by about 6
points either way, on 131 pieces by about 4. The differences reported below of 20 points and
more are sound. A difference of 5 to 10 points between two sets of one mode is not: under the
same trial 1 the Dorian major third at the end reads 72%, 62% and 70% in three sets.

**The four modes together, in his proportions (131 pieces in each column):**

| measure | as it stands | trials 1 to 3 (B flat price as fitted in Dorian) | trials 1 and 2 with the B flat price by mode | the same with trial 4a | Palestrina |
|---|---|---|---|---|---|
| Prospect fit, mean bits | 0.39 (-59%) | 0.47 (-51%) | 0.56 (-41%) | 0.61 (-36%) | 0.95 |
| Retrospect fit, mean bits | 0.22 (-81%) | 0.30 (-74%) | 0.42 (-63%) | 0.51 (-55%) | 1.14 |
| Revelation, mean bits | -0.16 (-180%) | -0.16 (-180%) | -0.13 (-165%) | -0.09 (-145%) | 0.20 |
| Piece so far fit, first 100 events | 0.20 (-57%) | 0.24 (-48%) | 0.26 (-43%) | 0.28 (-39%) | 0.46 |
| pieces ending over the final, % | 72 (-28%) | 100 (0%) | 100 (0%) | 100 (0%) | 100 |
| last sonority with a major third, % | 38 (-52%) | 76 (-4%) | 73 (-8%) | 79 (0%) | 79 |
| last sonority with a minor third, % | 40 (+3900%) | 0 (-100%) | 0 (-100%) | 0 (-100%) | 1 |
| last sonority with no third, % | 21 (+5%) | 24 (+20%) | 27 (+35%) | 21 (+5%) | 20 |
| B flat or its transposed equal, % of note time | 6.0 (+150%) | 2.4 (0%) | 2.8 (+17%) | 3.2 (+33%) | 2.4 |
| B natural or its transposed equal, % of note time | 8.9 (+37%) | 10.9 (+68%) | 8.0 (+23%) | 7.9 (+22%) | 6.5 |
| root on a seldom-used degree, % | 11.4 (+93%) | 8.7 (+47%) | 7.0 (+19%) | 7.3 (+24%) | 5.9 |
| third in the lowest voice, % | 35.7 (+72%) | 22.6 (+9%) | 22.3 (+8%) | 25.5 (+23%) | 20.7 |
| root in the lowest voice, % | 56.8 (-17%) | 70.3 (+3%) | 70.4 (+3%) | 68.2 (0%) | 68.5 |
| root moves by a third, % | 33.1 (+78%) | 29.7 (+60%) | 30.4 (+63%) | 25.6 (+38%) | 18.6 |
| root moves by a fifth or fourth, % | 25.9 (-20%) | 25.6 (-20%) | 25.5 (-21%) | 29.8 (-7%) | 32.2 |
| root moves by step, % | 22.8 (-3%) | 24.2 (+3%) | 23.5 (0%) | 20.8 (-11%) | 23.5 |
| root stays, % | 17.3 (-27%) | 19.8 (-17%) | 19.9 (-16%) | 23.1 (-3%) | 23.8 |
| entered under a suspension, % | 5.2 (-53%) | 5.2 (-53%) | 5.2 (-53%) | 5.2 (-53%) | 11.1 |
| entered under an appoggiatura, % | 2.04 (+353%) | 2.34 (+420%) | 2.11 (+369%) | 2.29 (+409%) | 0.45 |
| diminished sonorities, % | 0.3 (-89%) | 0.3 (-89%) | 0.3 (-89%) | 0.4 (-86%) | 2.8 |
| complete triads, % | 50.5 (+1%) | 49.3 (-2%) | 49.3 (-2%) | 47.2 (-6%) | 50.1 |
| bare third or sixth, % | 30.1 (+24%) | 28.8 (+19%) | 29.0 (+20%) | 31.1 (+29%) | 24.2 |
| fit, three events before a pause | 0.36 (-60%) | 0.43 (-52%) | 0.71 (-20%) | 0.55 (-38%) | 0.89 |
| fit, two events before a pause | 0.47 (-56%) | 0.47 (-56%) | 0.59 (-45%) | 0.62 (-42%) | 1.07 |
| fit, one event before a pause | 0.35 (-71%) | 0.47 (-61%) | 0.51 (-58%) | 0.56 (-53%) | 1.20 |
| fit, the last event before a pause | 0.56 (-59%) | 0.78 (-43%) | 0.74 (-46%) | 0.81 (-40%) | 1.36 |
| root events per 100 semibreves | 193.9 (+1%) | 186.7 (-3%) | 186.3 (-3%) | 177.4 (-8%) | 192.7 |
| median semibreves per piece | 53.0 (-32%) | 53.0 (-32%) | 53.0 (-32%) | 53.0 (-32%) | 78.0 |

- **as it stands**: none (the agent as it stands)
- **trials 1 to 3 (B flat price as fitted in Dorian)**: the last point always closes on the final, the major third at the piece's last close, a price of 100 on the third in the lowest voice, a price of 40 on the flat form of a two-form degree
- **trials 1 and 2 with the B flat price by mode**: the last point always closes on the final, the major third at the piece's last close, a price of 100 on the third in the lowest voice, a price of 25 per bit on either form of a two-form degree, by how rare that form is in his movements of the mode
- **the same with trial 4a**: the last point always closes on the final, the major third at the piece's last close, a price of 100 on the third in the lowest voice, a price of 25 per bit on either form of a two-form degree, by how rare that form is in his movements of the mode, a price of 120 per bit on the rarer root moves

(In this table and the four below, "B flat or its transposed equal" is the flatter form of
the one degree a mode holds in two forms, counted by its place above the final: B flat over
D in Dorian, over G in Mixolydian, over F in Lydian, over E in Phrygian. "B natural or its
transposed equal" is the other form.)

### What Dorian alone did not show

**1. Dorian is the agent's best mode.** As the agent stands the Prospect fit is 0.48 in
Dorian (his 0.94; 49% lower), 0.33 in Mixolydian (his 0.97; 66% lower), 0.32 in Lydian (his
0.97; 67% lower) and 0.30 in Phrygian (his 0.94; 68% lower). Across the four in his
proportions it is 0.39 against 0.95, 59% lower, where the Dorian pieces alone read 49% to 54%
lower.

**2. The faults of findings 3 and 5 stand in every mode, and trials 1 and 2 mend them in
every mode as fitted.** In the order Dorian, Mixolydian, Lydian, Phrygian:

- Pieces ending over the final: 72, 68, 68, 64% as the agent stands; 100% in all four with
  trial 1.
- The third of the sonority in the lowest voice: 34.8, 36.5, 35.4, 36.8% (his 20.5, 20.3,
  21.6, 22.2); with trial 2 at its price of 100: 20.7, 23.0, 21.9, 23.7.
- Root moves by a third: 32.1, 33.4, 34.1, 33.6% (his 18.0, 18.3, 19.8, 21.3).
- Harmonies entered under a suspension: 5.1, 5.5, 5.3, 3.8% (his 11.4, 11.1, 11.0, 10.5).

**3. B flat is a different fault in each mode, and the price fitted in Dorian was wrong
outside Dorian.** Share of all note time, %:

| mode | his B flat | his B natural | ours as it stands, B flat | ours as it stands, B natural |
|---|---|---|---|---|
| Dorian on D | 2.1 | 6.3 | 5.2 (+148%) | 7.4 (+17%) |
| Mixolydian on G | 0.6 | 8.4 | 6.6 (+1000%) | 10.8 (+29%) |
| Lydian on F | 8.5 | 1.1 | 6.7 (-21%) | 7.3 (+564%) |
| Phrygian on E | 0.2 | 9.1 | 4.5 (+2150%) | 10.7 (+18%) |

In three modes we sing too much B flat. In Lydian the fault is the other way round: he sings
B flat and all but never B natural (the tritone over the final), and we sing as much B
natural as B flat. Trial 3 as fitted in Dorian, a price of 40 on B flat, therefore made
Lydian worse: B flat fell from 6.7% to 2.7%, B natural rose from 7.3% to 9.5%, and the
Prospect fit fell from 0.32 to 0.23. The four modes taken together hid this: with that trial
B flat reads 2.4% against his 2.4%, exactly his, while it is wrong in three of the four
modes (too little in Lydian cancelling too much in Mixolydian and Phrygian).

**Trial 3 in a by-mode form** (`JointVoiceSearchEngine.ProbeFormPricePerBit`, standing in
place of `ProbeFlatFormPrice`; off unless set, as the others). Each of the two forms is
priced by how rare it is among the two in his four-voice movements of the piece's mode: the
bits of its share, times one constant, 25. That prices B flat at 50 and B natural at 10 in
Dorian; 97 and 2.5 in Mixolydian; 4 and 78 in Lydian; 138 and 1 in Phrygian. The constant is
set so that Dorian keeps the difference of 40 fitted there; every other figure is his.

| mode | his B flat | his B natural | ours with the by-mode price, B flat | ours with the by-mode price, B natural |
|---|---|---|---|---|
| Dorian on D | 2.1 | 6.3 | 1.8 (-14%) | 6.8 (+8%) |
| Mixolydian on G | 0.6 | 8.4 | 2.2 (+267%) | 11.3 (+35%) |
| Lydian on F | 8.5 | 1.1 | 6.4 (-25%) | 2.9 (+164%) |
| Phrygian on E | 0.2 | 9.1 | 1.4 (+600%) | 11.6 (+27%) |

Lydian is turned the right way (Prospect 0.32 as it stands, 0.52 with trials 1, 2 and this),
and in Dorian the excess of B natural that the first form left (9.2%) is gone (6.8%).

**What is left in Mixolydian and Phrygian is in the chant.** Nearly every commissioned chant
sings B flat, in every mode: 72 of 72 Dorian chants (B flat 3.4% of the chants' note time, B
natural none), 69 of 72 Mixolydian chants (1.8% and 6.4%), 72 of 72 Lydian chants (8.2% and
1.6%), 68 of 72 Phrygian chants (1.2% and 9.1%). The mode admits the chant's B flat, and the
subjects of the piece are taken from the chant, so no price in the search removes what the
chant supplies (not traced further). His Mixolydian and Phrygian polyphony has almost none (0.6% and
0.2% of note time). Whether chants in those two modes should sing B flat as often as these do
is a question for the chant thread.

**4. The major third at the end differs by mode too.** His four-voice movements end on a
sonority with a major third in 74% (Dorian), 75% (Lydian), 80% (Mixolydian) and 100%
(Phrygian: all 35). Trial 1's "three pieces of four" is his Dorian rate. In Mixolydian and
Lydian, where the mode's own third is major, the trial gives 78% to 84%. In Phrygian, asked
of three pieces in four, it gave 52%; asked of every piece (`ProbeThirdAtPieceEndRate` set to
1) it gave 74% to 76%. In the remaining quarter no voice took it: where the search gave up
the planned close of the voice that was to take it, that voice closed freely, and a raised
tone is admitted only where it is planned. (First written here as a path through
`CadencePlanner.PlanAltizans`; that was wrong, the chant does not sound in these pieces. The
real cause in Phrygian is how the lowest voice comes to the final; see "What is not met"
below.)

**5. Trial 4a behaves alike in all four modes.** Added to trials 1, 2 and the by-mode B flat
price, root moves by a third fall to 25.5, 24.9, 26.4, 26.0% (from 29.0, 30.3, 32.7, 32.0),
moves by a fifth or fourth rise to 30.1, 30.3, 28.3, 28.3% (from 25.6, 26.5, 24.2, 24.3), and
the Prospect fit rises by 0.04 to 0.07. Its cost is the same everywhere: the third in the
lowest voice goes back up 2 to 4 points (to 23.8, 26.2, 26.1, 25.6%) and complete triads
fall 2 to 3 points.

**6. Where the trials leave the fit.** Prospect with trials 1, 2 and the by-mode B flat
price: 0.60, 0.54, 0.52, 0.48 (his 0.94, 0.97, 0.97, 0.94); with trial 4a added 0.67, 0.60,
0.56, 0.53. The four modes together: 0.39 as the agent stands, 0.56, 0.61, against his 0.95.
Suspensions, appoggiaturas, the raised notes inside the piece and piece length are untouched
in every mode, as in Dorian.

### Each mode on its own fifty

Columns as in the table above; the last is his four-voice movements of that mode.

**Dorian on D** (seeds 101 to 172; his 136 movements)

| measure | as it stands | trials 1 to 3 (B flat price as fitted in Dorian) | trials 1 and 2 with the B flat price by mode | the same with trial 4a | Palestrina |
|---|---|---|---|---|---|
| seeds finished of 72 | 52 | 53 | 51 | 56 | |
| Prospect fit, mean bits | 0.48 (-49%) | 0.57 (-39%) | 0.60 (-36%) | 0.67 (-29%) | 0.94 |
| Retrospect fit, mean bits | 0.34 (-70%) | 0.43 (-62%) | 0.46 (-60%) | 0.60 (-47%) | 1.14 |
| pieces ending over the final, % | 72 (-28%) | 100 (0%) | 100 (0%) | 100 (0%) | 100 |
| last sonority with a major third, % | 8 (-89%) | 72 (-3%) | 62 (-16%) | 70 (-5%) | 74 |
| last sonority with a minor third, % | 66 (+3200%) | 0 (-100%) | 0 (-100%) | 0 (-100%) | 2 |
| B flat or its transposed equal, % of note time | 5.2 (+148%) | 2.0 (-5%) | 1.8 (-14%) | 2.2 (+5%) | 2.1 |
| B natural or its transposed equal, % of note time | 7.4 (+17%) | 9.2 (+46%) | 6.8 (+8%) | 6.5 (+3%) | 6.3 |
| third in the lowest voice, % | 34.8 (+70%) | 21.5 (+5%) | 20.7 (+1%) | 23.8 (+16%) | 20.5 |
| root moves by a third, % | 32.1 (+78%) | 29.2 (+62%) | 29.0 (+61%) | 25.5 (+42%) | 18.0 |
| root moves by a fifth or fourth, % | 26.8 (-18%) | 25.9 (-21%) | 25.6 (-22%) | 30.1 (-8%) | 32.8 |
| entered under a suspension, % | 5.1 (-55%) | 4.9 (-57%) | 4.6 (-60%) | 4.8 (-58%) | 11.4 |
| complete triads, % | 50.2 (-1%) | 49.1 (-3%) | 49.4 (-2%) | 47.5 (-6%) | 50.6 |

**Mixolydian on G** (seeds 1 to 72; his 129 movements)

| measure | as it stands | trials 1 to 3 (B flat price as fitted in Dorian) | trials 1 and 2 with the B flat price by mode | the same with trial 4a | Palestrina |
|---|---|---|---|---|---|
| seeds finished of 72 | 56 | 56 | 55 | 57 | |
| Prospect fit, mean bits | 0.33 (-66%) | 0.48 (-51%) | 0.54 (-44%) | 0.60 (-38%) | 0.97 |
| Retrospect fit, mean bits | 0.16 (-86%) | 0.33 (-72%) | 0.40 (-66%) | 0.49 (-58%) | 1.17 |
| pieces ending over the final, % | 68 (-32%) | 100 (0%) | 100 (0%) | 100 (0%) | 100 |
| last sonority with a major third, % | 64 (-20%) | 82 (+3%) | 78 (-3%) | 84 (+5%) | 80 |
| last sonority with a minor third, % | 16 | 0 | 0 | 0 | 0 |
| B flat or its transposed equal, % of note time | 6.6 (+1000%) | 2.6 (+333%) | 2.2 (+267%) | 2.5 (+317%) | 0.6 |
| B natural or its transposed equal, % of note time | 10.8 (+29%) | 13.0 (+55%) | 11.3 (+35%) | 10.8 (+29%) | 8.4 |
| third in the lowest voice, % | 36.5 (+80%) | 23.8 (+17%) | 23.0 (+13%) | 26.2 (+29%) | 20.3 |
| root moves by a third, % | 33.4 (+83%) | 29.2 (+60%) | 30.3 (+66%) | 24.9 (+36%) | 18.3 |
| root moves by a fifth or fourth, % | 25.3 (-22%) | 26.1 (-20%) | 26.5 (-19%) | 30.3 (-7%) | 32.6 |
| entered under a suspension, % | 5.5 (-50%) | 5.6 (-50%) | 5.7 (-49%) | 5.5 (-50%) | 11.1 |
| complete triads, % | 50.8 (+4%) | 49.6 (+1%) | 49.5 (+1%) | 46.9 (-4%) | 48.9 |

**Lydian on F** (seeds 1 to 72; his 56 movements)

| measure | as it stands | trials 1 to 3 (B flat price as fitted in Dorian) | trials 1 and 2 with the B flat price by mode | the same with trial 4a | Palestrina |
|---|---|---|---|---|---|
| seeds finished of 72 | 56 | 60 | 60 | 60 | |
| Prospect fit, mean bits | 0.32 (-67%) | 0.23 (-76%) | 0.52 (-46%) | 0.56 (-42%) | 0.97 |
| Retrospect fit, mean bits | 0.12 (-89%) | -0.03 (-103%) | 0.35 (-69%) | 0.45 (-60%) | 1.13 |
| pieces ending over the final, % | 68 (-32%) | 100 (0%) | 100 (0%) | 100 (0%) | 100 |
| last sonority with a major third, % | 68 (-9%) | 80 (+7%) | 84 (+12%) | 80 (+7%) | 75 |
| last sonority with a minor third, % | 16 | 0 | 0 | 0 | 0 |
| B flat or its transposed equal, % of note time | 6.7 (-21%) | 2.7 (-68%) | 6.4 (-25%) | 6.6 (-22%) | 8.5 |
| B natural or its transposed equal, % of note time | 7.3 (+564%) | 9.5 (+764%) | 2.9 (+164%) | 2.9 (+164%) | 1.1 |
| third in the lowest voice, % | 35.4 (+64%) | 22.6 (+5%) | 21.9 (+1%) | 26.1 (+21%) | 21.6 |
| root moves by a third, % | 34.1 (+72%) | 31.6 (+60%) | 32.7 (+65%) | 26.4 (+33%) | 19.8 |
| root moves by a fifth or fourth, % | 25.4 (-17%) | 25.5 (-16%) | 24.2 (-21%) | 28.3 (-7%) | 30.5 |
| entered under a suspension, % | 5.3 (-52%) | 6.1 (-45%) | 6.3 (-43%) | 6.4 (-42%) | 11.0 |
| complete triads, % | 50.7 (-1%) | 48.3 (-5%) | 49.3 (-3%) | 47.0 (-8%) | 51.0 |

**Phrygian on E** (seeds 1 to 72; his 35 movements; in the last two columns the major third
is asked of every piece's last sonority, in the second column of three pieces in four)

| measure | as it stands | trials 1 to 3 (B flat price as fitted in Dorian) | trials 1 and 2 with the B flat price by mode | the same with trial 4a | Palestrina |
|---|---|---|---|---|---|
| seeds finished of 72 | 59 | 62 | 63 | 65 | |
| Prospect fit, mean bits | 0.30 (-68%) | 0.44 (-53%) | 0.48 (-49%) | 0.53 (-44%) | 0.94 |
| Retrospect fit, mean bits | 0.10 (-91%) | 0.28 (-74%) | 0.32 (-70%) | 0.40 (-63%) | 1.08 |
| pieces ending over the final, % | 64 (-36%) | 100 (0%) | 100 (0%) | 100 (0%) | 100 |
| last sonority with a major third, % | 12 (-88%) | 52 (-48%) | 74 (-26%) | 76 (-24%) | 100 |
| last sonority with a minor third, % | 72 | 0 | 0 | 0 | 0 |
| B flat or its transposed equal, % of note time | 4.5 (+2150%) | 1.9 (+850%) | 1.4 (+600%) | 1.5 (+650%) | 0.2 |
| B natural or its transposed equal, % of note time | 10.7 (+18%) | 12.8 (+41%) | 11.6 (+27%) | 11.3 (+24%) | 9.1 |
| third in the lowest voice, % | 36.8 (+66%) | 23.6 (+6%) | 23.7 (+7%) | 25.6 (+15%) | 22.2 |
| root moves by a third, % | 33.6 (+58%) | 31.5 (+48%) | 32.0 (+50%) | 26.0 (+22%) | 21.3 |
| root moves by a fifth or fourth, % | 25.0 (-19%) | 24.6 (-21%) | 24.3 (-22%) | 28.3 (-9%) | 31.0 |
| entered under a suspension, % | 3.8 (-64%) | 4.2 (-60%) | 4.2 (-60%) | 4.3 (-59%) | 10.5 |
| complete triads, % | 51.4 (0%) | 49.2 (-4%) | 49.4 (-4%) | 46.7 (-9%) | 51.4 |

The scripts that made these are in `obj\harmonic-flow-comparison` (not in git):
`run-mode-sets.ps1` and `run-form-sets.ps1` compose a mode's sets, `run-mixed.ps1` gathers
the 131, measures every set and lays the tables.

### The rulings asked for after the trials, and what became of them

1. Trial 1, the endings, put by mode: answered "yes yes"; built, ruling C143 (below).
2. Trial 2, the bass price: built under C142, ruling C144.
3. Trial 3 in its by-mode form: built under C142, ruling C145.
4. Trial 4, the root moves: open; not built in.

### To hear the trial sets

In `Tools\PalestrinaCorpus\Results\GeneratedFlowCompositions` (not in git). Each piece's
title names its number, its set and its mode, and each opens in the app and in the Harmonic
Flow Analysis window. These are the trials as they were measured, before the style was
built; the style as built is in `mixed-modes-built` (below).

**The four modes together**, 131 pieces in each folder (50 Dorian, 47 Mixolydian, 21 Lydian,
13 Phrygian). The first figure of a file's number tells the mode: 1 Dorian, 2 Mixolydian,
3 Lydian, 4 Phrygian. A number found in more than one folder is the same chant in each.

- `mixed-modes-as-it-stands`: the agent before the rulings.
- `mixed-modes-trials-1-to-3`: endings, bass, and the B flat price as fitted in Dorian.
- `mixed-modes-trials-1-2-3m`: endings, bass, and the B flat price by mode.
- `mixed-modes-trials-1-2-3m-4a`: those and the root moves by kind.

**Dorian only**, the first sets made, three sets of the same seeds (1 to 72), fifty pieces
each:

- `as-it-stands`: the agent before the rulings.
- `trials-1-to-3`: endings, bass and B flat (as fitted in Dorian).
- `trials-1-to-4a`: those and the root moves by kind.

Each of these three holds the first 50 seeds that finished in it, so a few seeds late in the
run are in one set and not another; seeds 1 to 26 are in all three. The figures of exactly
these Dorian pieces:

| measure | as it stands | trials 1 to 3 | trials 1 to 4a | Palestrina |
|---|---|---|---|---|
| seeds solved of 72 | 59 | 64 | 59 |  |
| Prospect fit, mean bits | 0.43 (-54%) | 0.55 (-41%) | 0.64 (-32%) | 0.94 |
| Retrospect fit, mean bits | 0.26 (-77%) | 0.39 (-66%) | 0.55 (-52%) | 1.14 |
| Revelation, mean bits | -0.16 (-176%) | -0.14 (-167%) | -0.08 (-138%) | 0.21 |
| Piece so far fit, first 100 events | 0.21 (-52%) | 0.24 (-45%) | 0.28 (-36%) | 0.44 |
| pieces ending over the final, % | 66 (-34%) | 100 (0%) | 100 (0%) | 100 |
| last sonority with a major third, % | 8 (-89%) | 74 (0%) | 72 (-3%) | 74 |
| last sonority with a minor third, % | 58 (+2800%) | 0 (-100%) | 0 (-100%) | 2 |
| last sonority with no third, % | 34 (+42%) | 26 (+8%) | 28 (+17%) | 24 |
| B flat, % of note time | 5.4 (+157%) | 2.1 (0%) | 2.1 (0%) | 2.1 |
| B natural, % of note time | 7.1 (+13%) | 8.9 (+41%) | 9.2 (+46%) | 6.3 |
| C sharp (raised seventh), % of note time | 0.4 (-71%) | 0.4 (-71%) | 0.5 (-64%) | 1.4 |
| F sharp (raised third), % of note time | 0.0 (-100%) | 0.4 (-73%) | 0.4 (-73%) | 1.5 |
| root on B flat, % of root events | 8.5 (+227%) | 3.4 (+31%) | 2.9 (+12%) | 2.6 |
| root on a seldom-used degree, % | 12.6 (+66%) | 8.9 (+17%) | 8.3 (+9%) | 7.6 |
| third in the lowest voice, % | 35.4 (+73%) | 21.3 (+4%) | 25.2 (+23%) | 20.5 |
| root in the lowest voice, % | 57.2 (-17%) | 72.2 (+5%) | 68.5 (0%) | 68.6 |
| root moves by a third, % | 32.2 (+79%) | 28.2 (+57%) | 23.2 (+29%) | 18.0 |
| root moves by a fifth or fourth, % | 25.8 (-21%) | 25.4 (-23%) | 32.7 (0%) | 32.8 |
| root moves by step, % | 24.7 (+4%) | 26.1 (+10%) | 21.9 (-8%) | 23.8 |
| root stays, % | 16.4 (-31%) | 19.5 (-17%) | 21.4 (-9%) | 23.6 |
| entered under a suspension, % | 5.0 (-56%) | 5.1 (-55%) | 5.1 (-55%) | 11.4 |
| entered under an appoggiatura, % | 1.87 (+267%) | 2.01 (+294%) | 2.74 (+437%) | 0.51 |
| diminished sonorities, % | 0.4 (-87%) | 0.3 (-90%) | 0.2 (-94%) | 3.1 |
| complete triads, % | 50.1 (-1%) | 50.0 (-1%) | 45.2 (-11%) | 50.6 |
| bare third or sixth, % | 30.0 (+28%) | 28.3 (+20%) | 32.5 (+38%) | 23.5 |
| fit, three events before a pause | 0.34 (-65%) | 0.51 (-47%) | 0.58 (-40%) | 0.96 |
| fit, two events before a pause | 0.35 (-67%) | 0.72 (-31%) | 0.79 (-25%) | 1.05 |
| fit, one event before a pause | 0.39 (-70%) | 0.64 (-52%) | 0.69 (-48%) | 1.32 |
| fit, the last event before a pause | 0.69 (-50%) | 0.99 (-28%) | 0.87 (-37%) | 1.38 |
| root events per 100 semibreves | 192.1 (-1%) | 187.1 (-4%) | 178.2 (-8%) | 194.7 |
| median semibreves per piece | 53.5 (-31%) | 54.0 (-31%) | 53.0 (-32%) | 78.0 |

- **as it stands**: none (the agent as it stands)
- **trials 1 to 3**: the last point always closes on the final, the major third at the piece's last close, a price of 100 on the third in the lowest voice, a price of 40 on the flat form of a two-form degree
- **trials 1 to 4a**: the last point always closes on the final, the major third at the piece's last close, a price of 100 on the third in the lowest voice, a price of 40 on the flat form of a two-form degree, a price of 120 per bit on the rarer root moves

## What was built into the Classical polyphony style (rulings C142 to C145, 2026-11-19)

The first ruling was put to him by mode: shall every piece end on the final, with the major
third in the last sonority at his rate for the piece's mode, and never the minor third? His
answer: "yes yes, for the classical polyphony idiom, we want everything tuned to weights and
heuristics that meet that end." And then: "Correction: classical polyphony idiom style."

That is two things: a yes to the endings, and a standing aim for the style. They are recorded
as four rulings in `RULINGS.md`:

- **C142**: the Classical polyphony style is tuned to Palestrina's figures, mode by mode.
- **C143**: a piece ends on its final; its last sonority holds the final, the fifth and, at
  his rate for the mode, the major third; the minor third and every other tone are refused
  there; the major third is reached as he reaches it; and no piece is lost to the rule (a
  piece that cannot be closed so is written once more with another tone allowed where
  nothing else closes).
- **C144**: the third of the sonority in the lowest voice is priced (trial 2).
- **C145**: either form of B (or its transposed equal) is priced by how rare it is in his
  movements of the piece's mode (trial 3 in its by-mode form).

C144 and C145 were built under C142 without a separate question for each, since each is a
value fitted to his figure; that reading is his to change. Trial 4 (the root moves) is NOT
built in: it moves two figures toward his and two away, and waits.

**Where the values live.** Each style of the agent carries its own blocks of corpus-fitted
values (`PalestrinaCorpusProfiles`, read by the Classical polyphony preset; the Roman school
preset reads the same blocks by an earlier ruling). The endings are in the cadence block
(`CadenceProfile.LastPointOnFinalRate`, `LastSonorityMajorThirdShare`), the rest in the
sonority block (`SonorityProfile.LastSonorityOtherTonesRefused`,
`LastSonorityUnplannedMajorThirdPrice`, `LastSonorityOtherTonePrice`,
`ThirdInLowestVoicePrice`, `TwoFormDegreePricePerBit` and his four shares). A style with no
such block composes exactly as before. No switch has to be set: the agent composes this way
from now on. A piece composed from a given seed in this style is therefore no longer the
piece that seed gave before; saved pieces are untouched. The whole test suite passes
(5,719 tests, 14 of them new: `PieceEndingRulesTests`).

**Measured before building: what his last sonority holds and how it is reached.** His
four-voice movements, and ours as the style is now built (fifty pieces a mode):

### What the last sonority holds above its lowest tone (share of pieces, %)

| set | mode | pieces | final and fifth only | with a major third | with a minor third | holds another tone |
|---|---|---|---|---|---|---|
| Palestrina, four voices | Aeolian | 98 | 15 | 82 | 2 | 1 |
| Palestrina, four voices | Dorian | 136 | 24 | 73 | 1 | 2 |
| Palestrina, four voices | Ionian | 41 | 15 | 85 | 0 | 0 |
| Palestrina, four voices | Lydian | 56 | 25 | 68 | 0 | 7 |
| Palestrina, four voices | Mixolydian | 129 | 20 | 80 | 0 | 0 |
| Palestrina, four voices | Phrygian | 35 | 0 | 100 | 0 | 0 |
| ours, built | Dorian | 50 | 26 | 74 | 0 | 0 |
| ours, built | Mixolydian | 50 | 18 | 82 | 0 | 0 |
| ours, built | Lydian | 50 | 16 | 84 | 0 | 0 |
| ours, built | Phrygian | 50 | 42 | 58 | 0 | 0 |

### From which tone the lowest voice comes to the last sonority (share of pieces, %; the tone named by its place above the lowest tone of the last sonority)

| set | mode | pieces | the fifth | the fourth | the semitone above | the tone above | the tone below | the final itself | another tone | no earlier note |
|---|---|---|---|---|---|---|---|---|---|---|
| Palestrina, four voices | Aeolian | 98 | 29 | 43 | 7 | 12 | 3 | 5 | 1 | 0 |
| Palestrina, four voices | Dorian | 136 | 40 | 26 | 0 | 29 | 3 | 2 | 1 | 0 |
| Palestrina, four voices | Ionian | 41 | 59 | 15 | 0 | 17 | 0 | 7 | 2 | 0 |
| Palestrina, four voices | Lydian | 56 | 41 | 21 | 0 | 34 | 0 | 0 | 4 | 0 |
| Palestrina, four voices | Mixolydian | 129 | 27 | 29 | 0 | 29 | 5 | 5 | 4 | 0 |
| Palestrina, four voices | Phrygian | 35 | 0 | 69 | 17 | 0 | 11 | 3 | 0 | 0 |
| ours, built | Dorian | 50 | 100 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| ours, built | Mixolydian | 50 | 98 | 0 | 0 | 2 | 0 | 0 | 0 | 0 |
| ours, built | Lydian | 50 | 98 | 2 | 0 | 0 | 0 | 0 | 0 | 0 |
| ours, built | Phrygian | 50 | 82 | 2 | 0 | 0 | 10 | 4 | 2 | 0 |

### From which tone a voice comes to the major third of the last sonority (share of the voices that close on it, %)

| set | mode | voices on the major third | the fourth | the fifth | the final | the second | the minor third | the major third itself | the sixth | another tone | no earlier note |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Palestrina, four voices | Aeolian | 80 | 63 | 6 | 0 | 28 | 0 | 4 | 0 | 0 | 0 |
| Palestrina, four voices | Dorian | 100 | 41 | 20 | 0 | 36 | 0 | 3 | 0 | 0 | 0 |
| Palestrina, four voices | Ionian | 35 | 34 | 46 | 0 | 14 | 0 | 6 | 0 | 0 | 0 |
| Palestrina, four voices | Lydian | 47 | 32 | 32 | 0 | 28 | 2 | 2 | 0 | 4 | 0 |
| Palestrina, four voices | Mixolydian | 103 | 51 | 11 | 0 | 30 | 0 | 8 | 0 | 0 | 0 |
| Palestrina, four voices | Phrygian | 35 | 91 | 0 | 0 | 3 | 0 | 6 | 0 | 0 | 0 |
| ours, built | Dorian | 39 | 0 | 46 | 0 | 54 | 0 | 0 | 0 | 0 | 0 |
| ours, built | Mixolydian | 42 | 0 | 45 | 0 | 38 | 0 | 17 | 0 | 0 | 0 |
| ours, built | Lydian | 45 | 0 | 40 | 0 | 44 | 0 | 16 | 0 | 0 | 0 |
| ours, built | Phrygian | 29 | 7 | 93 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

What those three tables say, and what was built from them:

- **What it holds.** His last sonority is the final and the fifth, with a major third in
  most movements (Dorian 74%, Lydian 75%, Mixolydian 80%, Aeolian 82%, Ionian 85%, Phrygian
  100%); a minor third in 1 to 2% of Dorian and Aeolian movements and in no other mode's;
  another tone in 0 to 2% (7% in Lydian). So the style refuses, at the piece's closing
  attack, the minor third and every tone but the final, the fifth and the major third.
- **How the major third is reached.** Of his 400 voices that close on it: from the fourth
  above the final (a step down) 32% to 91% by mode, from the second (a step up) 3% to 36%,
  from the fifth 0% to 46%, held 2% to 8%; from the mode's own minor third (a chromatic step),
  from the final or from the sixth, none. The trial that came before this ruling reached the
  raised third from the minor third in 32% of its Phrygian pieces; the style now refuses
  every approach he does not use. The major third is open to any voice above the lowest,
  raised where the mode's own third is minor, so a voice refused the minor third has the
  close he gives it; a third the plan did not place is priced, so the final and the fifth
  are tried first.
- **How the lowest voice comes to the final.** This is NOT built, and is the next matter (see
  "What is not met").

**No piece is lost to the rule.** The counterpoint thread's standing check (his own stored
agents on the Audit's path, 32 seeds each) showed that the refusal, by itself, left the
search with no close at all in two pieces of agent "Friday the 13th, #1" (29 written against
31 before the ruling). Three remedies were measured:

| remedy | pieces written of 32, "Friday the 13th, #1" | last sonority with a minor third, the 131 probe pieces (his 1%) |
|---|---|---|
| before the ruling | 31 | 40% |
| the minor third and other tones refused | 29 | 0% |
| the same, the major third opened to every upper voice | 29 | not measured |
| a price of 1000 in place of the refusal | 32 | 6% |
| refused; a piece that cannot be closed is written once more with the price (built) | 32 | 0% |

The last is what the style does. His other stored agent, "paly", writes 30 of 32 (29 at the
last recorded check); its two unwritten pieces end in their third phrase, not at the close.

### The result: the style as built, no switch named

The four modes together in his proportions (131 pieces in each column):

| measure | before the rulings | the style as built | Palestrina |
|---|---|---|---|
| Prospect fit, mean bits | 0.39 (-59%) | 0.56 (-41%) | 0.95 |
| Retrospect fit, mean bits | 0.22 (-81%) | 0.42 (-63%) | 1.14 |
| Revelation, mean bits | -0.16 (-180%) | -0.13 (-165%) | 0.20 |
| Piece so far fit, first 100 events | 0.20 (-57%) | 0.26 (-43%) | 0.46 |
| pieces ending over the final, % | 72 (-28%) | 100 (0%) | 100 |
| last sonority with a major third, % | 38 (-52%) | 79 (0%) | 79 |
| last sonority with a minor third, % | 40 (+3900%) | 0 (-100%) | 1 |
| last sonority with no third, % | 21 (+5%) | 21 (+5%) | 20 |
| B flat or its transposed equal, % of note time | 6.0 (+150%) | 2.8 (+17%) | 2.4 |
| B natural or its transposed equal, % of note time | 8.9 (+37%) | 8.0 (+23%) | 6.5 |
| root on a seldom-used degree, % | 11.4 (+93%) | 7.0 (+19%) | 5.9 |
| third in the lowest voice, % | 35.7 (+72%) | 22.3 (+8%) | 20.7 |
| root in the lowest voice, % | 56.8 (-17%) | 70.4 (+3%) | 68.5 |
| root moves by a third, % | 33.1 (+78%) | 30.3 (+63%) | 18.6 |
| root moves by a fifth or fourth, % | 25.9 (-20%) | 25.6 (-20%) | 32.2 |
| root moves by step, % | 22.8 (-3%) | 23.5 (0%) | 23.5 |
| root stays, % | 17.3 (-27%) | 19.9 (-16%) | 23.8 |
| entered under a suspension, % | 5.2 (-53%) | 5.2 (-53%) | 11.1 |
| entered under an appoggiatura, % | 2.04 (+353%) | 2.11 (+369%) | 0.45 |
| diminished sonorities, % | 0.3 (-89%) | 0.3 (-89%) | 2.8 |
| complete triads, % | 50.5 (+1%) | 49.3 (-2%) | 50.1 |
| bare third or sixth, % | 30.1 (+24%) | 28.9 (+19%) | 24.2 |
| fit, three events before a pause | 0.36 (-60%) | 0.72 (-19%) | 0.89 |
| fit, two events before a pause | 0.47 (-56%) | 0.59 (-45%) | 1.07 |
| fit, one event before a pause | 0.35 (-71%) | 0.52 (-57%) | 1.20 |
| fit, the last event before a pause | 0.56 (-59%) | 0.74 (-46%) | 1.36 |
| root events per 100 semibreves | 193.9 (+1%) | 186.3 (-3%) | 192.7 |
| median semibreves per piece | 53.0 (-32%) | 53.0 (-32%) | 78.0 |


Mode by mode (fifty pieces each; Dorian on seeds 101 to 172, the others on seeds 1 to 72):

| mode | measure | before the rulings | the style as built | Palestrina |
|---|---|---|---|---|
| Dorian on D | seeds finished of 72 | 52 | 51 | |
| | pieces ending over the final, % | 72 (-28%) | 100 (0%) | 100 |
| | last sonority with a major third, % | 8 (-89%) | 74 (0%) | 74 |
| | last sonority with a minor third, % | 66 (+3200%) | 0 (-100%) | 2 |
| | third in the lowest voice, % | 34.8 (+70%) | 20.6 (0%) | 20.5 |
| | B flat, % of note time | 5.2 (+148%) | 1.8 (-14%) | 2.1 |
| | B natural, % of note time | 7.4 (+17%) | 6.8 (+8%) | 6.3 |
| | Prospect fit, mean bits | 0.48 (-49%) | 0.60 (-36%) | 0.94 |
| Mixolydian on G | seeds finished of 72 | 56 | 55 | |
| | pieces ending over the final, % | 68 (-32%) | 100 (0%) | 100 |
| | last sonority with a major third, % | 64 (-20%) | 82 (+3%) | 80 |
| | last sonority with a minor third, % | 16 | 0 | 0 |
| | third in the lowest voice, % | 36.5 (+80%) | 22.8 (+12%) | 20.3 |
| | B flat, % of note time | 6.6 (+1000%) | 2.2 (+267%) | 0.6 |
| | B natural, % of note time | 10.8 (+29%) | 11.4 (+36%) | 8.4 |
| | Prospect fit, mean bits | 0.33 (-66%) | 0.54 (-44%) | 0.97 |
| Lydian on F | seeds finished of 72 | 56 | 60 | |
| | pieces ending over the final, % | 68 (-32%) | 100 (0%) | 100 |
| | last sonority with a major third, % | 68 (-9%) | 84 (+12%) | 75 |
| | last sonority with a minor third, % | 16 | 0 | 0 |
| | third in the lowest voice, % | 35.4 (+64%) | 21.9 (+1%) | 21.6 |
| | B flat, % of note time | 6.7 (-21%) | 6.4 (-25%) | 8.5 |
| | B natural, % of note time | 7.3 (+564%) | 2.9 (+164%) | 1.1 |
| | Prospect fit, mean bits | 0.32 (-67%) | 0.52 (-46%) | 0.97 |
| Phrygian on E | seeds finished of 72 | 59 | 63 | |
| | pieces ending over the final, % | 64 (-36%) | 100 (0%) | 100 |
| | last sonority with a major third, % | 12 (-88%) | 58 (-42%) | 100 |
| | last sonority with a minor third, % | 72 | 0 | 0 |
| | third in the lowest voice, % | 36.8 (+66%) | 23.6 (+6%) | 22.2 |
| | B flat, % of note time | 4.5 (+2150%) | 1.4 (+600%) | 0.2 |
| | B natural, % of note time | 10.7 (+18%) | 11.7 (+29%) | 9.1 |
| | Prospect fit, mean bits | 0.30 (-68%) | 0.48 (-49%) | 0.94 |

(B flat and B natural stand here for the two forms of the mode's two-form degree, as in the
tables above.)

### What is not met, and why

**1. The major third at the end, in two modes of four.** Dorian 74% (his 74) and Mixolydian
82% (his 80) are met; Lydian 84% (his 75) and Phrygian 58% (his 100) are not. Fifty pieces
settle a share to about 6 points either way, so Lydian is near the edge of what this sample
can tell; Phrygian is not.

- *Lydian, too many.* Where a piece is drawn to end without a third, a voice whose planned
  close was given up may still close on the mode's own major third; the price on a third the
  plan did not place only puts it after the final and the fifth.
- *Phrygian.* The cause is the next point.

**2. The lowest voice always comes to the final by a falling fifth (or rising fourth); he
does so in a minority of movements, and in Phrygian never.** His lowest voice comes to the
last sonority from the fifth in 40% of Dorian movements, 27% of Mixolydian, 41% of Lydian and
none of the 35 Phrygian; from the fourth (the bass falling a fourth or rising a fifth) in 26%,
29%, 21% and 69%; by step from the tone above in 29%, 29% and 34% (in Phrygian from the
semitone above, 17%). Ours comes from the fifth in 100%, 98%, 98% and 82%. In Phrygian the
two go together: he reaches the major third from the fourth above the final in 91% of the
voices that hold it (A to G sharp, over a lowest voice that comes from A), and with our
falling fifth the voice can reach it only from the fifth, B. To end a Phrygian piece as he
does, and the other modes in his proportions, the planner needs his other two ways of
coming to the last sonority. That is a new form of close, and his to decide before it is
built.

**3. B flat in Mixolydian and Phrygian** stays above his (2.2% against 0.6%, 1.4% against
0.2%): nearly every commissioned chant sings B flat, and no price removes what the chant
supplies. A question for the chant thread.

**4. Not touched by these rulings:** how the root moves (by a third in 29% to 33% of moves
against his 18% to 21%; trial 4 lowers it to about 25% at a cost), suspensions (4% to 6%
against 10.5% to 11.4%), appoggiaturas, the raised notes inside the piece, the length of a
piece, and that the agent cannot be asked for Aeolian or Ionian.

### What is wanted next

1. His ruling on the lowest voice's other two ways of coming to the last sonority (point 2
   above), each at his rate for the mode. (Answered and built: C146, the next section.)
2. Trial 4, the root moves, fitted together with the bass price so that neither figure
   leaves his.
3. For the chant thread: the B flats of the Mixolydian and Phrygian chants.
4. For the counterpoint thread: Aeolian and Ionian (139 of his 495 four-voice movements).

### To hear the style as built

`Tools\PalestrinaCorpus\Results\GeneratedFlowCompositions\mixed-modes-built` (not in git):
131 pieces, 50 Dorian, 47 Mixolydian, 21 Lydian, 13 Phrygian. The first figure of a file's
number tells the mode (1 Dorian, 2 Mixolydian, 3 Lydian, 4 Phrygian); each title names its
number, "as built" and its mode; each opens in the app and in the Harmonic Flow Analysis
window. The same numbers in `mixed-modes-as-it-stands` are the same chants as the agent
composed them before the rulings.


## His three ways into the last sonority (ruling C146, 2026-11-19 night)

His answer to point 2 above: "yes, as always, Palestrina is our guide here, so give it his
other two ways, at his rates by mode." Built into the Classical polyphony style; the full
record is C146 in `RULINGS.md`.

### What was measured first

Each of his four-voice movements sorted by the way its lowest voice comes to the last
sonority, and for each way what the voices above do (`DumpFinalCloseVoices`; tables in
`obj\harmonic-flow-comparison\close-voices*.md`, not in git). Three things decided the build:

1. **The ways and their leaps**, by mode (above). From the fifth he falls a fifth in 76, 66
   and 57% of those closes (Dorian, Mixolydian, Lydian); from the fourth he rises a fifth in
   77, 55, 67 and 83% (and Phrygian).
2. **The plagal close has no cantizans.** No voice rises by step onto the final at the
   arrival; the voices above fall from the fourth to the third and from the sixth to the
   fifth, and one keeps the final.
3. **His major third depends on the way, alike in all six modes.** Every close from the
   fourth holds it (158 of 158 movements); from the fifth 75 to 85%; by step from above 31%
   in Dorian, 47% in Mixolydian, Lydian and Aeolian, 100% in Phrygian and Ionian. So the
   major third is now drawn by the way the lowest voice came, not by the mode alone.

Two faults of register came out on the way. In Mixolydian and Lydian the chant sits low
(its final G3 or F3), and the lowest voice closed an octave under it, on G2 or F2, a fourth
or more under every other note it sang; no leap from below could reach that close. He closes
those modes on G3 and F3 in about two pieces of three. With the chant silent the lowest voice
now closes on the final inside its range. And the Audit's path (his stored agents) found a
chant closing on D3, its bass on D2, and the planner reaching for a rising fifth from G1:
an approach from below is now taken only where the close lies inside the lowest voice's
range, and a piece that dies in its last phrase is written once more with the old close.

### The result, fifty pieces in each mode (% of pieces; deviation from his in brackets)

| | Dorian | Mixolydian | Lydian | Phrygian |
|---|---|---|---|---|
| from the fifth | 46 (+15%) | 36 (+33%) | 44 (+7%) | 10 (his 0) |
| from the fourth | 20 (-23%) | 38 (+31%) | 18 (-14%) | 62 (-10%) |
| by step from above | 34 (+17%) | 26 (-10%) | 36 (+6%) | 18 (+6%) |
| his: fifth / fourth / step | 40 / 26 / 29 | 27 / 29 / 29 | 41 / 21 / 34 | 0 / 69 / 17 |
| from the fourth, rising a fifth | 60 (-22%) | 53 (-4%) | 67 (0%) | 97 (+17%) |
| last sonority with a major third | 56 (-24%) | 82 (+3%) | 78 (+4%) | 76 (-24%) |
| his | 74 | 80 | 75 | 100 |
| before C146 | 74 | 82 | 84 | 58 |
| Prospect fit, mean bits | 0.57 (-39%) | 0.55 (-43%) | 0.52 (-46%) | 0.50 (-47%) |
| before C146 | 0.60 | 0.54 | 0.52 | 0.48 |
| his | 0.94 | 0.97 | 0.97 | 0.94 |

Our three ways run a little above his each because the closes he makes another way (from
the tone below, on the final held, rarer leaps: 6, 14, 4 and 14%) are not planned. In
Phrygian the major third is now reached from the fourth (A to G sharp) in 92% of the voices on
it, his 91%, against 7% before. His stored agents on the Audit's path: "Friday the 13th, #1"
32 of 32 pieces, "paly" 30 of 32, both as before the ruling.

### What is not met

1. **The major third in Dorian, 56% against his 74%.** By way: from the fifth 74% (his 85),
   from the fourth 80% (100), by step 18% (31). The search gives up the planned third in
   about one Dorian piece in five, and this sample of fifty drew more step closes than his.
2. **The major third in Phrygian, 76% against his 100%**, and 10% of our Phrygian pieces
   still come from the fifth (B), where he never does: the pieces written once more with
   the old close, and closes where no other way fitted.
3. **The window's fit just before a pause fell** in the 131 together (one event before a
   pause 0.52 to 0.42 bits, his 1.20; overall Prospect 0.56 to 0.55). Not traced. His plagal
   closes mostly follow a close already made on the final (the top voice holding a final it
   reached before the lowest voice moved); ours come straight from the phrase.

### Mended the same night: the Dorian third

Asked why the Dorian pieces lose the major third, each Dorian piece was traced (its plan,
and what the search refused). The search lost a planned third in 5 of 29 pieces; the larger
cause was the draws. The way and the third were drawn from two streams seeded from the
piece's seed by XOR with a constant, and the first draws of such streams move together from
seed to seed: the step closes, drawn from the top of the way's range, came with a high draw
for the third too, and took a planned third in 1 of 16 pieces against his 31%. The third is
now drawn first from the same, properly mixed stream as the way. Result:

| | Dorian | Mixolydian | Lydian | Phrygian | the 131 |
|---|---|---|---|---|---|
| last sonority with a major third | 74 (0%) | 86 (+8%) | 84 (+12%) | 70 (-30%) | 79 (0%) |
| his | 74 | 80 | 75 | 100 | 79 |
| Prospect fit, mean bits | 0.58 (-38%) | 0.54 (-44%) | 0.51 (-47%) | 0.51 (-46%) | 0.55 (-42%) |
| fit one event before a pause | | | | | 0.50 (-58%) |

The fall of the fit before a pause (0.42 above) was the linked draws; it now stands where it
stood before C146 (0.52). Still not met: Phrygian's third, and the step closes in Mixolydian
and Lydian, which take the mode's own major third more often than his (79 and 82% against
47%).

### To hear it

`Tools\PalestrinaCorpus\Results\GeneratedFlowCompositions\mixed-modes-bass-ways-2` (not in
git): the same 131 chants and numbers as `mixed-modes-built`, composed with C146 as mended.
`mixed-modes-bass-ways` beside it was composed before the mend. Audition row 0hfl2 in
`LOOSE_ENDS.md`.

## The fallbacks of the last close (ruling C146 first amendment, 2026-11-19 night)

The Phrygian trace showed the search giving up a voice's whole close, the planned major
third with it, when it could not fit the one tone before it. Asked whether a sequence of
fallbacks would answer that, he ordered it measured first and then built.

### How his voice reaches the last major third

His four-voice movements, the voices that close on the major third, by the way the lowest
voice comes to the final. Counts of the approach: from the second (a step up) / the fourth
(a step down) / the fifth (a third down) / the third itself (held over or struck again).

| mode | after the fifth | after the fourth | after a step from above |
|---|---|---|---|
| Dorian | 35 / 0 / 11 / 0 | 1 / 31 / 0 / 3 | 0 / 3 / 9 / 0 |
| Mixolydian | 25 / 0 / 4 / 0 | 0 / 34 / 0 / 4 | 0 / 10 / 6 / 2 |
| Lydian | 9 / 0 / 8 / 4 | 2 / 11 / 0 / 0 | 0 / 4 / 4 / 1 |
| Phrygian | (never from the fifth) | 0 / 23 / 0 / 1 | 0 / 6 / 0 / 0 |
| Aeolian | 18 / 0 / 3 / 0 | 1 / 38 / 0 / 3 | 1 / 6 / 2 / 0 |
| Ionian | 5 / 0 / 13 / 0 | 0 / 6 / 0 / 0 | 0 / 5 / 1 / 1 |

### What was built, in order

1. The third's approach is planned at his shares for the way the lowest voice was drawn.
2. Refused past its limit, the approach moves to his other approaches after that way, most
   common first; then its place is left to the search, the closing third still planned.
3. Where the finished piece has lost the planned third, the close is written again with his
   next most common way of the lowest voice, the third kept; when every way loses it, or a
   writing does not finish, the first writing stands.

### Result

Fifty pieces in each mode, on the seeds of the sets before. Last sonority with a major third,
% (deviation from his):

| mode | before | with the fallbacks | his |
|---|---|---|---|
| Dorian | 74 (0%) | 78 (+5%) | 74 |
| Mixolydian | 86 (+8%) | 94 (+18%) | 80 |
| Lydian | 84 (+12%) | 92 (+23%) | 75 |
| Phrygian | 70 (-30%) | 84 (-16%) | 100 |
| the 131 together | 79 (0%) | 85 (+8%) | 79 |

Seeds finished, Prospect fit (0.55 the 131 together) and his two stored agents (32 and 30
pieces of 32) are as before. Not met: Phrygian (six pieces lost the third with both his ways;
five could not finish the last phrase and were written with the lowest voice from the fifth;
four came another way). In Mixolydian and Lydian the third now stands ABOVE his: the mode's
own third above the final is major there, a voice the plan left without a third takes it, and
the price on such a third (C143) does not hold it; the planned thirds lost before had hidden
this. Found on the way: in 60% of our Phrygian pieces the voice reaches the G sharp before the
last onset of the piece, which his never do.

To hear it: `mixed-modes-fallbacks` beside `mixed-modes-bass-ways-2` (same chants and
numbers); audition row 0hfl3.


## Cautions

- The analyzer hears roots, not voice leading. It says where our harmony departs from his; it
  does not say which rule of the agent causes it. The causes named under the trials were found
  by reading the agent's code, and each was then confirmed by the trial moving the figure.
- A phrase's end is taken, as the window takes it, from a pause in all voices. Cadences that
  run on without a pause are not counted as closes in section 5b.
- In the corpus the final of a movement is, by the corpus's own practice, the lowest tone of
  its last sonority, so the corpus cannot show a movement ending off its final; finding 3's
  first point rests on the agent's own mode, Dorian on D.
- Our pieces are shorter (a median of 53.5 semibreves against 78). The comparison of the
  Piece so far curve is therefore made over the first hundred root events of each piece.
- Only Dorian on D was composed, because the agent was given no mode and that is its default.
  Nothing here speaks of the other modes, and the trials' prices (100 on the third in the
  bass, 40 on B flat) were fitted in Dorian on D, four voices, Classical polyphony only.
- No trial has been heard. The figures say the pieces are nearer his by these measures; only
  his ear says whether they are better.

The tables follow as the probe wrote them, for the agent as it stands (seeds 1 to 72, the
first 50 that finished).

---

## The tables

Run 2026-11-19 13:50 by `Tests\Zylafaun.Tests\HarmonicFlowComparisonProbe.cs`. Ours: Classical polyphony, 2 voices above and 1 below the Cantus line (four voices), seeds 1 to 72 tried at 120 s each, 32 at once; 59 solved, the first 50 in seed order measured.
Trials switched on: none (the agent as it stands).
Corpus: 1319 movements read from the Palestrina tree's Corpus folder, 499 of them in four voices.
"Corpus, same mix of modes" is 136 of the four-voice movements, thinned so that the modes stand in the same proportions as in our 50 pieces; the "deviation" column in every table is ours against that set, as a percentage of the corpus figure.
Check of the reading: the window's own call (HarmonicCogencyService.Measure) agreed event for event on 5 of 5 pieces checked.
Check of the tables: tables rebuilt from this pass differ from the shipped tables by at most 0 bits on any corpus event's Prospect.
Seeds that did not solve: 27 (PhraseWorkBudgetExhausted); 30 (PhraseWorkBudgetExhausted); 37 (PhraseWorkBudgetExhausted); 38 (PhraseWorkBudgetExhausted); 40 (PhraseWorkBudgetExhausted); 43 (PhraseWorkBudgetExhausted); 50 (PhraseWorkBudgetExhausted); 52 (PhraseWorkBudgetExhausted); 53 (PhraseWorkBudgetExhausted); 59 (PhraseWorkBudgetExhausted); 69 (PhraseWorkBudgetExhausted); 70 (PhraseWorkBudgetExhausted); 71 (PhraseWorkBudgetExhausted).

Fit is in bits over chance (the window's Prospect, Retrospect and Piece so far curves): 0 is a blind guess among the twelve root degrees, higher fits the expectation better. Wherever a corpus figure is a fit, the corpus is scored held out: each movement against tables that never saw it.

## 1. What was measured

| | pieces | root events | semibreves of music | median semibreves per piece |
|---|---|---|---|---|
| ours | 50 | 5186 | 2700 | 53.5 |
| corpus, same mix of modes | 136 | 26491 | 13605 | 78.0 |
| corpus, four voices | 499 | 95906 | 49599 | 78.0 |
| corpus, all | 1319 | 221747 | 120168 | 76.0 |

| mode | ours, pieces | corpus same mix, movements | corpus four voices, movements | corpus all, movements |
|---|---|---|---|---|
| Aeolian | 0 | 0 | 98 | 223 |
| Dorian | 50 | 136 | 136 | 360 |
| Ionian | 0 | 0 | 41 | 94 |
| Lydian | 0 | 0 | 56 | 174 |
| Mixolydian | 0 | 0 | 129 | 346 |
| Phrygian | 0 | 0 | 35 | 117 |
| unclassified | 0 | 0 | 3 | 4 |
| unknown | 0 | 0 | 1 | 1 |

### 1a. The mode of our pieces, and how they end

The agent composed every piece in its default mode, Dorian on D, and every piece is measured here as Dorian on D.
What the Harmonic Flow Analysis window reads as the mode of the same pieces. Since 2026-11-19 the agent writes its mode into each piece and the window reads it; a piece composed before that carries none, and the window works one out: the final from the lowest tone of the last sonority, and one flat when the piece holds more B flats than B naturals.

| the window's reading | pieces |
|---|---|
| Dorian on D | 50 |

| lowest tone of the last sonority | pieces | the last sonorities, lowest tone first (pieces) |
|---|---|---|
| D | 33 | D A D D (9), D F D D (4), D A D F (4), D F A D (4), D D F D (3), D F D F (2), D A A D (2), D A D A (1), D F A A (1), D D A D (1), D F F F (1), D F A F (1) |
| A | 7 | A C E A (2), A A C A (2), A C E C (1), A C C A (1), A A E A (1) |
| G | 6 | G D G Bb (2), G Bb D D (1), G B G B (1), G B D B (1), G B D D (1) |
| E | 2 | E B B E (2) |
| F | 1 | F A C A (1) |
| Bb | 1 | Bb Bb F Bb (1) |

The third in the last sonority, read above its lowest tone (share of pieces, %):

| the last sonority holds | ours, all | ours, the pieces ending over D | corpus, same mix of modes | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| a major third | 8 | 0 | 74 | 80 | 90 |
| a minor third | 58 | 61 | 2 | 1 | 1 |
| no third | 34 | 39 | 24 | 19 | 9 |

Pieces holding more B flats than B naturals: 16 of 50. B flats are 44.2% of all our B's.

## 2. Harmonic rhythm

| measure | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| root events per 100 semibreves | 192.1 | 194.7 | -1% | 193.4 | 184.5 |
| mean length of a root event, in minims | 1.01 | 0.99 | +2% | 0.99 | 1.05 |
| median length of a root event, in minims | 1.00 | 1.00 | 0% | 1.00 | 1.00 |
| events lasting a crotchet or less, % | 28.2 | 32.5 | -13% | 32.6 | 31.7 |
| events lasting over a crotchet, up to a minim, % | 57.7 | 54.4 | +6% | 53.5 | 51.8 |
| events lasting over a minim, up to a semibreve, % | 13.2 | 10.9 | +20% | 11.6 | 13.1 |
| events lasting over a semibreve, % | 1.0 | 2.2 | -57% | 2.3 | 3.4 |
| sounding time with no root read (rootless), % | 4.02 | 5.83 | -31% | 5.69 | 4.49 |
| root events per unbroken stretch | 31.2 | 40.1 | -22% | 42.0 | 53.8 |

## 3. What the sonorities are (share of root events, %)

| kind of reading | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| bare fifth | 6.9 | 4.7 | +46% | 4.7 | 4.1 |
| bare fourth | 6.7 | 6.1 | +9% | 6.1 | 5.2 |
| bare third/sixth | 30.0 | 23.5 | +28% | 24.0 | 18.1 |
| complete triad | 50.1 | 50.6 | -1% | 50.5 | 57.0 |
| fifth with added tone | 5.1 | 11.0 | -54% | 10.9 | 10.8 |
| third with added tone | 0.4 | 1.5 | -70% | 1.3 | 1.1 |
| triad with added tone | 0.8 | 2.6 | -69% | 2.5 | 3.8 |

| quality | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| maj | 38.0 | 35.3 | +8% | 39.9 | 42.6 |
| min | 43.0 | 39.8 | +8% | 35.5 | 34.2 |
| dim | 0.4 | 3.1 | -88% | 2.9 | 3.0 |
| aug | 0.0 | 0.1 | -43% | 0.1 | 0.1 |
| open | 18.6 | 21.8 | -14% | 21.7 | 20.1 |

| which tone is in the bass | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| root | 57.2 | 68.6 | -17% | 68.3 | 69.8 |
| third | 35.4 | 20.5 | +73% | 20.9 | 19.7 |
| fifth | 5.6 | 7.8 | -29% | 7.5 | 7.0 |
| other | 1.8 | 3.1 | -42% | 3.3 | 3.5 |

| measure | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| the fifth is sounding, % | 69.6 | 75.0 | -7% | 74.6 | 80.8 |
| Authority, mean (0 to 1) | 0.909 | 0.934 | -3% | 0.933 | 0.950 |
| Root strength (Hindemith), mean | 0.790 | 0.740 | +7% | 0.746 | 0.769 |
| Hindemith root is the root read from the score, % | 99.4 | 96.3 | +3% | 96.5 | 96.0 |

## 4. How the root moves from one event to the next (share of moves inside a stretch, %)

| move of the root | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| down a fifth (up a fourth) | 14.1 | 18.0 | -22% | 18.0 | 18.9 |
| up a fifth (down a fourth) | 11.7 | 14.8 | -21% | 14.2 | 14.8 |
| up a step | 13.0 | 15.4 | -16% | 15.3 | 14.1 |
| down a step | 11.8 | 8.4 | +40% | 8.2 | 7.5 |
| up a third | 16.4 | 8.8 | +87% | 8.8 | 8.3 |
| down a third | 15.9 | 9.2 | +72% | 10.1 | 10.0 |
| a tritone | 0.9 | 1.9 | -55% | 1.8 | 1.6 |
| the root stays (the sonority changes over it) | 16.4 | 23.6 | -30% | 23.6 | 24.9 |

## 5. How well each harmony fits what the ear expects

The last column is the same-mix corpus figure against the shipped tables, which have seen those movements; it is what the window shows for a corpus composition.

| measure | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all | corpus same mix, shipped tables |
|---|---|---|---|---|---|---|
| Prospect fit, mean | 0.43 | 0.94 | -54% | 0.94 | 1.00 | 0.96 |
| Prospect fit, median | 0.71 | 1.20 | -41% | 1.17 | 1.23 | 1.20 |
| events that fit worse than chance in prospect, % | 31.1 | 18.2 | +71% | 16.8 | 15.9 | 17.7 |
| events more than 2 bits over chance in prospect, % | 5.7 | 15.4 | -63% | 14.5 | 15.7 | 15.3 |
| Retrospect fit, mean | 0.26 | 1.14 | -77% | 1.13 | 1.21 | 1.19 |
| Revelation, mean | -0.16 | 0.21 | -177% | 0.19 | 0.21 | 0.24 |
| Revelation, spread (standard deviation) | 1.07 | 0.88 | +21% | 0.87 | 0.85 | 0.86 |
| events with Revelation of +1 bit or more, % | 10.2 | 14.0 | -27% | 14.1 | 14.0 | 14.5 |
| events with Revelation of -1 bit or less, % | 17.7 | 8.0 | +120% | 8.1 | 7.5 | 7.2 |
| Piece so far fit, mean | 0.23 | 0.58 | -60% | 0.61 | 0.64 | 0.58 |
| Piece so far fit, mean over each piece's first 100 root events | 0.21 | 0.44 | -52% | 0.46 | 0.51 | 0.44 |

### 5a. Prospect fit by mode (mean, bits over chance)

| mode | ours, pieces | ours | corpus four voices, movements | corpus four voices | deviation | corpus all |
|---|---|---|---|---|---|---|
| Dorian | 50 | 0.43 | 136 | 0.94 | -54% | 0.99 |

### 5b. Prospect fit on the approach to a pause (mean, bits over chance)

A phrase here ends where every voice is silent together or the piece ends, as the window reads it.

| place in the phrase | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| the last event before the pause | 0.69 | 1.38 | -50% | 1.36 | 1.45 |
| one event before it | 0.39 | 1.32 | -70% | 1.16 | 1.31 |
| two events before it | 0.35 | 1.05 | -66% | 1.05 | 1.14 |
| three events before it | 0.34 | 0.96 | -64% | 0.91 | 1.11 |
| four to seven events before it | 0.45 | 0.91 | -51% | 0.91 | 0.99 |
| eight or more events before it | 0.42 | 0.92 | -54% | 0.93 | 0.98 |

### 5c. Prospect fit through the piece, by tenth of its length (mean, bits over chance)

| tenth of the piece | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| 1 | 0.43 | 0.88 | -52% | 0.90 | 0.97 |
| 2 | 0.51 | 0.92 | -44% | 0.95 | 0.99 |
| 3 | 0.48 | 0.93 | -48% | 0.95 | 1.00 |
| 4 | 0.39 | 0.91 | -57% | 0.92 | 0.98 |
| 5 | 0.38 | 0.92 | -59% | 0.92 | 0.96 |
| 6 | 0.45 | 0.92 | -51% | 0.92 | 0.97 |
| 7 | 0.41 | 0.93 | -56% | 0.93 | 0.97 |
| 8 | 0.31 | 0.96 | -68% | 0.94 | 0.99 |
| 9 | 0.35 | 0.92 | -63% | 0.92 | 1.01 |
| 10 | 0.60 | 1.11 | -46% | 1.11 | 1.20 |

### 5d. Prospect fit by how the root moved into the event (mean, bits over chance)

| move of the root into the event | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| down a fifth (up a fourth) | 1.09 | 1.42 | -23% | 1.41 | 1.44 |
| up a fifth (down a fourth) | 0.87 | 1.13 | -22% | 1.09 | 1.12 |
| up a step | 0.29 | 0.97 | -70% | 0.97 | 1.02 |
| down a step | -0.39 | -0.20 | -97% | -0.12 | -0.15 |
| up a third | -0.08 | -0.02 | -240% | 0.08 | 0.08 |
| down a third | -0.05 | 0.09 | -155% | 0.21 | 0.20 |
| a tritone | -1.68 | -1.11 | -51% | -1.08 | -1.10 |
| the root stays (the sonority changes over it) | 1.31 | 1.68 | -22% | 1.64 | 1.68 |

Of the gap in mean Prospect fit between ours and the same-mix corpus (-0.51 bits), -0.20 bits come from our different mix of root moves and -0.31 bits from a lower fit inside each kind of move.

### 5e. Roots on degrees the corpus seldom uses in the mode

A degree counts as seldom used in a mode when it carries under 3% of that mode's root events in the whole corpus.

| measure | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| root events standing on a seldom-used degree, % | 12.6 | 7.6 | +66% | 6.1 | 5.5 |
| root events with a seldom-used degree in themselves or the two events before, % | 31.3 | 20.1 | +56% | 16.4 | 15.0 |
| Prospect fit of those events, mean | -0.33 | 0.25 | -231% | 0.27 | 0.30 |
| Prospect fit of all the other events, mean | 0.79 | 1.11 | -29% | 1.08 | 1.12 |

Seldom-used degrees, by mode (semitones above the final): Dorian 1,4,6,8,9,11.

### 5f. Which mode's expectations each piece fits best

Each piece is scored again against each of the six modes' tables, its final kept. A corpus movement is scored against tables that never saw it.

| | pieces | fit best under their own mode | % | mean fit under their own mode | mean fit under the best-fitting mode |
|---|---|---|---|---|---|
| ours | 50 | 45 | 90% | 0.43 | 0.45 |
| corpus, four voices | 495 | 434 | 88% | 0.95 | 0.97 |

Our pieces, by the mode each is measured under, and the mode whose table fits it best:

| measured as | pieces | best-fitting mode (pieces) |
|---|---|---|
| Dorian | 50 | Dorian 45, Aeolian 5 |

## 6. Which degree above the final the root stands on (share of root events, %)

**Dorian** (50 of ours, finals D 50; 136 four-voice corpus movements)

| root on the | ours | corpus, four voices | deviation | corpus, all |
|---|---|---|---|---|
| final | 17.9 | 23.1 | -23% | 23.6 |
| second | 11.0 | 11.6 | -5% | 11.0 |
| minor third | 13.7 | 10.5 | +31% | 10.6 |
| fourth | 14.5 | 13.6 | +7% | 13.7 |
| tritone | 0.0 | 0.6 | -93% | 0.4 |
| fifth | 17.2 | 22.7 | -24% | 23.1 |
| minor sixth | 8.5 | 2.6 | +228% | 2.7 |
| major sixth | 4.0 | 3.2 | +27% | 2.5 |
| minor seventh | 13.1 | 11.0 | +19% | 11.2 |
| major seventh | 0.0 | 0.8 | -100% | 0.7 |

Share of root events that would have to move to another degree to match the four-voice corpus: 13.1%.

### 6a. Which notes are sung (share of all note time on each semitone above the final, %)

This is not the analyzer's reading but the notes under it: it shows which form of a variable degree (B or B flat, in an untransposed piece) each side sings.

**Dorian**

| note | ours | corpus, four voices | deviation |
|---|---|---|---|
| final | 18.9 | 19.8 | -5% |
| second | 12.3 | 14.3 | -14% |
| minor third | 12.6 | 9.9 | +27% |
| major third | 0.0 | 1.5 | -98% |
| fourth | 11.9 | 10.9 | +9% |
| tritone | 0.3 | 0.7 | -59% |
| fifth | 18.0 | 21.9 | -18% |
| minor sixth | 5.4 | 2.1 | +155% |
| major sixth | 7.1 | 6.3 | +14% |
| minor seventh | 13.0 | 11.1 | +17% |
| major seventh | 0.4 | 1.4 | -69% |

## 7. Harmonies forced by a dissonance (a suspension or appoggiatura that resolves into the next event)

| measure | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |
|---|---|---|---|---|---|
| events entered under a suspension, % | 5.01 | 11.44 | -56% | 11.10 | 11.79 |
| events entered under an appoggiatura, % | 1.87 | 0.51 | +270% | 0.48 | 0.49 |
| Prospect fit of the events entered under an obligation, mean | 0.49 | 1.18 | -58% | 1.14 | 1.18 |
| Prospect fit of the other events, mean | 0.42 | 0.90 | -53% | 0.92 | 0.97 |

## 8. Piece by piece: where our pieces fall among the same-mix corpus movements

Each piece gives one figure (its own mean or rate). The corpus columns are the 5th, 50th and 95th of the same-mix movements; the last column counts how many of our pieces fall outside the corpus's 5th-to-95th band.

| measure, per piece | ours 5th | ours median | ours 95th | corpus 5th | corpus median | corpus 95th | deviation of the median | ours outside the corpus band |
|---|---|---|---|---|---|---|---|---|
| Prospect fit, mean | 0.24 | 0.44 | 0.68 | 0.74 | 0.95 | 1.13 | -54% | 49 below, 0 above, of 50 |
| Retrospect fit, mean | -0.13 | 0.32 | 0.67 | 0.83 | 1.15 | 1.45 | -72% | 50 below, 0 above, of 50 |
| Revelation, mean | -0.36 | -0.13 | 0.07 | 0.05 | 0.22 | 0.36 | -158% | 45 below, 0 above, of 50 |
| Revelation, spread | 0.85 | 1.01 | 1.35 | 0.72 | 0.85 | 1.07 | +19% | 0 below, 22 above, of 50 |
| Piece so far fit, mean over the first 100 root events | 0.03 | 0.20 | 0.43 | 0.17 | 0.41 | 0.71 | -50% | 21 below, 0 above, of 50 |
| Authority, mean | 0.872 | 0.911 | 0.934 | 0.897 | 0.934 | 0.967 | -2% | 12 below, 0 above, of 50 |
| Root strength, mean | 0.753 | 0.791 | 0.824 | 0.694 | 0.739 | 0.789 | +7% | 1 below, 25 above, of 50 |
| root events per 100 semibreves | 172.9 | 192.8 | 211.3 | 164.7 | 197.3 | 220.1 | -2% | 0 below, 1 above, of 50 |
| root in the bass, % | 50.2 | 56.3 | 65.9 | 59.9 | 68.7 | 76.4 | -18% | 36 below, 0 above, of 50 |
| third in the bass, % | 25.7 | 35.9 | 43.5 | 14.1 | 20.6 | 26.4 | +74% | 0 below, 46 above, of 50 |
| complete triads, % | 41.6 | 49.5 | 57.7 | 40.5 | 51.1 | 62.3 | -3% | 2 below, 0 above, of 50 |
| root moves by fifth or fourth, % | 19.3 | 25.5 | 31.9 | 25.7 | 32.5 | 39.5 | -22% | 26 below, 0 above, of 50 |
| root moves by third, % | 23.3 | 32.6 | 39.6 | 12.0 | 18.1 | 24.5 | +80% | 0 below, 46 above, of 50 |
| root moves by step, % | 17.1 | 24.3 | 34.1 | 16.3 | 23.6 | 33.2 | +3% | 3 below, 4 above, of 50 |
| events entered under a suspension, % | 1.29 | 4.91 | 9.05 | 6.86 | 10.64 | 16.38 | -54% | 38 below, 0 above, of 50 |
| root events on a seldom-used degree, % | 6.7 | 12.1 | 18.4 | 3.1 | 7.1 | 13.2 | +70% | 0 below, 19 above, of 50 |

## 9. Our pieces, one line each

| piece | the window's reading | last sonority, lowest first | B flats : B naturals | semibreves | root events | Prospect fit, mean | Retrospect fit, mean | Revelation spread | Piece so far fit, mean | Authority | Root strength | third in the bass, % | on a seldom-used degree, % |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| seed 1 | Dorian on D | F A C A | 12 : 31 | 61 | 121 | 0.62 | 0.51 | 0.95 | 0.22 | 0.899 | 0.757 | 32.2 | 8.3 |
| seed 2 | Dorian on D | G Bb D D | 30 : 35 | 50 | 94 | 0.48 | 0.49 | 1.03 | 0.25 | 0.908 | 0.773 | 34.0 | 16.0 |
| seed 3 | Dorian on D | D A D D | 26 : 17 | 50 | 109 | 0.46 | 0.25 | 1.00 | 0.15 | 0.911 | 0.816 | 30.3 | 11.9 |
| seed 4 | Dorian on D | D A D A | 17 : 33 | 63 | 112 | 0.23 | -0.16 | 1.38 | 0.24 | 0.902 | 0.806 | 38.4 | 14.3 |
| seed 5 | Dorian on D | D F A A | 3 : 33 | 39 | 70 | 0.48 | 0.51 | 1.10 | 0.09 | 0.835 | 0.690 | 37.1 | 11.4 |
| seed 6 | Dorian on D | D A D D | 8 : 17 | 49 | 82 | 0.34 | 0.11 | 0.90 | 0.21 | 0.877 | 0.799 | 41.5 | 8.5 |
| seed 7 | Dorian on D | D F D F | 33 : 32 | 69 | 133 | 0.44 | 0.32 | 0.99 | 0.33 | 0.912 | 0.786 | 42.1 | 11.3 |
| seed 8 | Dorian on D | D A D D | 13 : 25 | 41 | 83 | 0.78 | 0.70 | 0.85 | 0.39 | 0.894 | 0.752 | 21.7 | 7.2 |
| seed 9 | Dorian on D | D F D D | 47 : 31 | 61 | 111 | -0.22 | -0.96 | 1.52 | 0.11 | 0.915 | 0.844 | 37.8 | 25.2 |
| seed 10 | Dorian on D | D D A D | 17 : 21 | 43 | 75 | 0.68 | 0.68 | 0.79 | 0.30 | 0.938 | 0.779 | 38.7 | 8.0 |
| seed 11 | Dorian on D | D A D D | 31 : 36 | 75 | 148 | 0.31 | 0.11 | 1.21 | 0.29 | 0.901 | 0.779 | 37.8 | 14.2 |
| seed 12 | Dorian on D | D D F D | 23 : 46 | 68 | 140 | 0.52 | 0.46 | 0.90 | 0.31 | 0.920 | 0.817 | 35.7 | 7.9 |
| seed 13 | Dorian on D | Bb Bb F Bb | 25 : 21 | 47 | 86 | 0.27 | 0.42 | 1.33 | -0.15 | 0.905 | 0.787 | 40.7 | 23.3 |
| seed 14 | Dorian on D | D A D D | 25 : 46 | 77 | 157 | 0.46 | 0.25 | 1.14 | 0.26 | 0.912 | 0.767 | 31.2 | 11.5 |
| seed 15 | Dorian on D | D A D F | 6 : 19 | 48 | 109 | 0.60 | 0.42 | 0.86 | 0.44 | 0.928 | 0.798 | 30.3 | 3.7 |
| seed 16 | Dorian on D | D F A D | 10 : 23 | 39 | 71 | 0.49 | 0.08 | 1.36 | 0.15 | 0.924 | 0.804 | 28.2 | 9.9 |
| seed 17 | Dorian on D | D F D D | 13 : 15 | 44 | 84 | 0.52 | 0.32 | 0.89 | 0.28 | 0.909 | 0.800 | 26.2 | 6.0 |
| seed 18 | Dorian on D | D A A D | 36 : 43 | 69 | 134 | 0.44 | 0.06 | 1.21 | 0.21 | 0.894 | 0.771 | 29.1 | 11.9 |
| seed 19 | Dorian on D | D A D F | 18 : 14 | 53 | 103 | 0.52 | 0.36 | 0.94 | 0.31 | 0.917 | 0.797 | 35.0 | 8.7 |
| seed 20 | Dorian on D | D F A D | 16 : 46 | 59 | 108 | 0.52 | 0.42 | 1.19 | 0.03 | 0.870 | 0.784 | 39.8 | 13.0 |
| seed 21 | Dorian on D | D A D D | 16 : 33 | 56 | 108 | 0.49 | 0.42 | 0.91 | 0.22 | 0.898 | 0.775 | 40.7 | 12.0 |
| seed 22 | Dorian on D | D A D D | 16 : 31 | 51 | 99 | 0.30 | 0.34 | 1.09 | 0.10 | 0.918 | 0.808 | 24.2 | 17.2 |
| seed 23 | Dorian on D | A C E A | 11 : 20 | 54 | 99 | 0.38 | 0.10 | 1.17 | 0.16 | 0.899 | 0.789 | 35.4 | 13.1 |
| seed 24 | Dorian on D | G B G B | 8 : 33 | 40 | 79 | 0.29 | 0.18 | 1.21 | 0.09 | 0.896 | 0.765 | 29.1 | 15.2 |
| seed 25 | Dorian on D | A A C A | 20 : 17 | 53 | 95 | 0.42 | 0.26 | 1.08 | 0.30 | 0.896 | 0.762 | 35.8 | 13.7 |
| seed 26 | Dorian on D | A C E C | 20 : 28 | 63 | 125 | 0.24 | -0.00 | 1.14 | 0.28 | 0.919 | 0.814 | 31.2 | 13.6 |
| seed 28 | Dorian on D | A C C A | 18 : 13 | 43 | 76 | 0.50 | 0.54 | 1.19 | 0.14 | 0.930 | 0.808 | 36.8 | 11.8 |
| seed 29 | Dorian on D | D F A D | 26 : 13 | 51 | 89 | 0.73 | 0.72 | 0.98 | 0.29 | 0.927 | 0.798 | 29.2 | 11.2 |
| seed 31 | Dorian on D | E B B E | 7 : 27 | 38 | 79 | 0.41 | 0.04 | 1.03 | 0.26 | 0.875 | 0.755 | 25.3 | 10.1 |
| seed 32 | Dorian on D | A A C A | 26 : 36 | 45 | 90 | 0.43 | 0.33 | 1.07 | 0.16 | 0.931 | 0.789 | 46.7 | 15.6 |
| seed 33 | Dorian on D | D F D D | 25 : 18 | 53 | 102 | 0.53 | 0.41 | 0.76 | 0.26 | 0.923 | 0.807 | 42.2 | 13.7 |
| seed 34 | Dorian on D | E B B E | 22 : 31 | 48 | 91 | 0.36 | 0.26 | 0.98 | 0.23 | 0.901 | 0.803 | 44.0 | 12.1 |
| seed 35 | Dorian on D | D F D D | 27 : 37 | 71 | 152 | 0.38 | 0.24 | 0.99 | 0.45 | 0.933 | 0.816 | 34.9 | 14.5 |
| seed 36 | Dorian on D | D F A D | 6 : 15 | 39 | 79 | 0.41 | 0.24 | 0.96 | 0.37 | 0.893 | 0.762 | 30.4 | 8.9 |
| seed 39 | Dorian on D | D F F F | 13 : 12 | 41 | 79 | 0.26 | -0.04 | 1.02 | 0.10 | 0.922 | 0.794 | 45.6 | 12.7 |
| seed 41 | Dorian on D | D D F D | 23 : 26 | 59 | 114 | -0.01 | -0.64 | 1.24 | 0.14 | 0.902 | 0.763 | 36.0 | 18.4 |
| seed 42 | Dorian on D | D A D D | 37 : 23 | 56 | 115 | 0.34 | 0.17 | 1.09 | 0.24 | 0.902 | 0.823 | 32.2 | 14.8 |
| seed 44 | Dorian on D | A A E A | 15 : 29 | 64 | 121 | 0.36 | 0.03 | 1.18 | 0.02 | 0.884 | 0.776 | 38.0 | 14.0 |
| seed 45 | Dorian on D | D F D F | 23 : 18 | 61 | 126 | 0.44 | 0.33 | 0.91 | 0.26 | 0.934 | 0.825 | 34.9 | 11.9 |
| seed 46 | Dorian on D | D F A F | 19 : 26 | 55 | 100 | 0.28 | -0.09 | 1.08 | 0.22 | 0.870 | 0.736 | 38.0 | 18.0 |
| seed 47 | Dorian on D | G B D B | 18 : 21 | 57 | 114 | 0.43 | 0.25 | 0.96 | 0.19 | 0.942 | 0.817 | 37.7 | 11.4 |
| seed 48 | Dorian on D | D A D F | 14 : 14 | 49 | 84 | 0.59 | 0.66 | 0.93 | 0.26 | 0.915 | 0.771 | 32.1 | 13.1 |
| seed 49 | Dorian on D | A C E A | 14 : 16 | 64 | 112 | 0.67 | 0.57 | 0.94 | 0.31 | 0.918 | 0.801 | 42.9 | 6.3 |
| seed 51 | Dorian on D | G D G Bb | 18 : 12 | 47 | 92 | 0.51 | 0.47 | 0.96 | 0.27 | 0.909 | 0.796 | 38.0 | 13.0 |
| seed 54 | Dorian on D | D A D D | 41 : 16 | 64 | 125 | 0.51 | 0.29 | 1.00 | 0.20 | 0.917 | 0.786 | 31.2 | 11.2 |
| seed 55 | Dorian on D | G D G Bb | 25 : 27 | 57 | 108 | 0.58 | 0.65 | 0.89 | 0.34 | 0.932 | 0.828 | 36.1 | 11.1 |
| seed 56 | Dorian on D | G B D D | 20 : 21 | 58 | 114 | 0.42 | 0.32 | 1.00 | 0.11 | 0.918 | 0.803 | 41.2 | 13.2 |
| seed 57 | Dorian on D | D D F D | 13 : 11 | 43 | 79 | 0.59 | 0.41 | 1.20 | 0.38 | 0.915 | 0.793 | 36.7 | 10.1 |
| seed 58 | Dorian on D | D A D F | 18 : 12 | 55 | 107 | 0.50 | 0.41 | 0.90 | 0.21 | 0.917 | 0.784 | 39.3 | 15.0 |
| seed 60 | Dorian on D | D A A D | 27 : 38 | 60 | 103 | 0.44 | 0.29 | 1.22 | 0.17 | 0.886 | 0.774 | 35.9 | 18.4 |

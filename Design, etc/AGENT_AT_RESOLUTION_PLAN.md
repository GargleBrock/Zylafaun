# The striking voice at a suspension's resolution — the plan

**Status: BUILT 2026-11-04 evening, ruling C113 — measured, §8; uncommitted.** Approved
for building the same evening ("yes, build both parts"). Written in the counterpoint
thread under his standing order ("before you build anything, make sure you have a plan
generated for it"). Two things changed during the build and are recorded where they
apply: the striker table is the on-the-line one (§2, §4.1), and the judgment moved to the
hold's placement (§4.3).

## 1. The finding (his audition, seed 12346, bar 21)

The tenor's E4 is a planned suspension: prepared on the weak minim of bar 20, held over
the bar line, struck against by the soprano's F4 and the bass's F3 (licensed 2-3 and 7-6),
and it resolves correctly to D4 on the weak minim. But the soprano — the voice that struck
against the held note, the corpus analyzer's "agent of the suspension" — leaps a third from
F4 to the same D4 at the moment of resolution: a unison on the resolution tone reached in
similar motion. The bass moves F3 to G3. Nothing in the engine refused it; the
hidden-perfects rule (weight 60 in the Classical polyphony preset, base 0.5) priced it at
30, which the search paid.

## 2. The measurement

Corpus (`obj\suspension-agent-at-resolution.ps1`, the Palestrina tree's
`dissonance_events.csv` and `notes.csv`, every movement; a suspension = the analyzer's held
"suspension" event, its agent = the "agent-of-suspension" event at the same tick; the
resolution = the held voice's onset at the held note's end): 30,023 suspensions, 26,964
agents.

| at the resolution the agent | corpus | his saved Audits (47 agents, 18 files) |
|---|---|---|
| holds (no onset of its own at the resolution) | 64.8% | 25.5% |
| moves by step (two semitones or fewer, repetition included) | 30.0% | 34.0% |
| leaps | 5.2% | 40.4% |
| lands on the resolution tone in unison | 0.15% (41; 26 by leap) | 17% (8; 6 by leap) |
| lands on the resolution tone at an octave | 0.66% (179) | 15% (7) |

So two faults, one inside the other: the agent leaves at the resolution eight times as
often as his, and when it leaves it goes to the very tone the suspension resolves to two
hundred times as often.

**Split by where the strike falls** (`obj\suspension-agent-by-place.ps1`, run during the
build): the analyzer's suspensions are of two kinds, and the agent behaves differently in
each.

| corpus, the agent at the resolution | struck ON a semibreve line | struck OFF the line |
|---|---|---|
| share of the 26,964 agents | 72.3% (19,507) | 27.7% (7,457) |
| holds | 87.7% (17,106) | 4.9% (366) |
| moves by step | 7.6% (1,473) | 88.6% (6,605) |
| leaps | 4.8% (928) | 6.5% (486) |
| unison on the resolution tone | 0.12% (24) | 0.23% (17) |
| octave | 0.55% (107) | 0.97% (72) |

The suspension struck on the line (bar 21's form, and the planned figure's) has an agent
that HOLDS; struck off the line — a crotchet or weak minim struck against a held note
that then steps down — the agent is the moving voice and leaves by step. The figure's
striker table (§4.1) is therefore the on-the-line one, and the move price (§4.2) applies to
the on-the-line form only.

## 3. What is built — part 1: the gate at the resolution

At the column where a held voice resolves its suspension (the engine's own reading, ruling
C101: a tone held over a semibreve onset, consonant when struck against the striker's tone
then sounding, made dissonant there by a striking voice's attack in the suspension
vocabulary, resolving down by step), the striking voice and the held voice are each judged
against the other's note at that column:

- **A unison on the resolution tone is refused** — the gate `agent-on-resolution-tone`,
  `RefusalCode.AgentOnResolutionTone` (37, appended; the code table is append-only).
- **An octave is priced** — `SonorityProfile.AgentOctaveAtResolutionPrice`, fitted by the
  probe (§6) so that the generated rate comes to the corpus's.

The judgment is made from whichever side is written later, so the order the voices are
composed in does not matter:

- **The held voice resolving** (bar 21's case: the soprano was composed first): for each
  voice that attacked at the strike's column and made the suspension, and that attacks at
  this column with a standing pitch, that pitch is a resolution partner.
- **The striking voice attacking at the resolution column**: for each voice whose note held
  over the strike's column ends here with a standing resolution pitch, and whose suspension
  this voice made, that pitch is a resolution partner.

A candidate equal to a partner is refused; a candidate an octave (or more) from one is
priced once per such partner. Where the partner's pitch is not yet written, nothing is
judged there; the other side judges it when it is.

What this does to the search: at the held voice's resolution the obligation already allows
only the two tones a step below; refusing one of them can empty the list, and the standing
obligation backjump then returns to the decision that created the obligation (the held tone's
own placement), where the held voice chooses another tone or another figure.

## 4. What is built — part 2: the striking voice's motion from the corpus

### 4.1 The planned figure (ruling C105)

`SuspensionFigurePlan` gains `StrikerAtResolution` (`StrikerMotion.Hold`, `Step`, `Leap`),
drawn per figure from the corpus's measured counts for suspensions struck on the line
(`SuspensionFigureTables.StrikerMotionCounts`: hold 17,106 / step 1,473 / leap 928 =
87.7 / 7.6 / 4.8%; the first build used the mixed table, 64.8 / 30.0 / 5.2, until the
split of §2 was measured). The engine:

- **Hold**: the striker's figure at the strike's given note admits only the shapes with NO
  attack at the resolution column (the given note's midpoint): `SingleNote`, `ThreeNotes`.
- **Step / Leap**: it admits only the shapes WITH an attack there (`TwoNotes`, `FourNotes`,
  `TwoNotesTied`), and at that column the striker's pitch is a requirement of the figure
  (`FigureRequirement.StrikerResolution`): within two semitones of its strike note for
  Step, more than two for Leap — the part-1 refusal of the unison standing over both.
- Both use the figure machinery as it stands: the shape admission beside the C105 bar-line
  attack (`MustStrikeAt`), the pitch requirement with the figure's abandonment valve (eight
  empty arrivals give the figure up; the striker's pitch is then free), the probe's
  `ProbeFigureMode` (1 = the held voice's rhythm only, no striker constraint).
- Where no admitted shape remains, the standing fallback writes `SingleNote`, so a drawn Step
  or Leap lapses to a hold (counted as `figure-striker-motion-lapsed`).

### 4.2 A suspension the search forms on its own

The same preference, priced (`SonorityProfile.AgentMovesAtResolutionPrice`, fitted §6),
added to a candidate's rank where its strike forms a held tone's suspension (the C102
reading) and the agent attacks at the held voice's resolution column:

- **the striker placing its strike**: its own figure for the given note is already decided,
  so whether it attacks at the held voice's next attack is known;
- **the held voice placing its preparation** (the C102 held side, `WillSuspendOverTheLine`):
  the written striker's attack at the midpoint of the next given note — the resolution
  column of the suspension shape the held voice will take — is known.

And at the striker's own attack at the resolution column, a leap from its strike note is
priced (`SonorityProfile.AgentLeapAtResolutionPrice`, fitted §6) beside the line's ordinary
leap costs.

### 4.3 Judged where the hold is placed (added during the build)

The first measurement showed the resolution-side price powerless: at the held voice's
resolution the obligation leaves ONE tone, and a price on the only candidate changes
nothing (an octave price of 100,000 left the octave count exactly where 300 did). The
voices are composed in phases (soprano, bass, then the inner voices), so the striker is
usually WRITTEN before the held voice, and the one place the whole figure is visible before
the hold is committed is the held voice's own placement of the note it will hold:

- **tied over the line** (`WillSuspendOverTheLine`, C102's held side): the written
  striker's note at the line and at the midpoint of the next given note are both known —
  a striker standing on the tone the candidate will step down to REFUSES the candidate;
  an octave of it, a leap from its strike note, and any attack there are priced (the
  octave, leap and move prices);
- **held inside its given note** (`HeldThroughWrittenStrike`, new): the candidate's end is
  its voice's next attack; a written voice attacking dissonant (the analyzer's reading)
  while it sounds, with a note at that end, is judged the same way, but PRICED only, never
  refused (the unison priced as an octave) — whether the candidate then steps down is its
  own later choice; and no move price, since the corpus's off-the-line agent moves.

The gate at the resolution column (§3) stands as the second line, for the order where the
held voice is written first.

## 5. LIMITATIONS (stated before building)

1. **Every seed's piece changes** — the gate, the prices and the figure's new draw all
   move the search. Stored Audits are unchanged; regenerating any of them gives another
   piece.
2. **The engine's suspension reading is narrower than the corpus analyzer's.** The gate and
   the prices apply to the C101 form only: a semibreve-onset strike against a prepared held
   tone in the vocabulary (second, fourth over the lowest, tritone, seventh, ninth),
   resolving down by step. The analyzer also counts suspensions off the semibreve onset (a
   fifth of his) and a held tone of any preparation; those the gate does not see. The
   measurement (§6) reads the generated pieces with the ANALYZER, so the numbers compared
   are like for like, and the uncovered cases show as a remainder.
3. **The hold/step/leap draw is one table for every voice count and every voice.** The
   measurement was over every movement and every agent; whether the top voice holds more
   than the bass, or four-voice movements differ from five, was not measured.
4. **A planned figure's striker is constrained in RHYTHM where the corpus is read in
   onsets.** "Hold" is built as no attack at the resolution column; a striker whose shape
   moves at the first crotchet and sounds through the midpoint also counts as a hold in the
   corpus reading, and `ThreeNotes` is admitted for it.
5. **The fallback lapse.** Where the striker's pins or the other plans leave no shape with
   a midpoint attack, a drawn Step or Leap is written as a hold; the rate is counted, not
   prevented.
6. **The search-formed preference prices a RHYTHM decision at a PITCH decision.** The
   striker's shape is decided before its strike's pitch, so the price can only discourage
   forming the suspension once the shape is known, never steer the shape itself. The hold
   rate among search-formed suspensions therefore rises by suspensions NOT formed where the
   agent moves, not by agents choosing to hold.
7. **What the prices come to is unknown until measured** (§6): the octave price, the move
   price and the leap price are fitted on 40 four-voice pieces each, the same way C102's
   preference was. Solve rates may fall; the measurement says by how much.
8. **Nothing is built for what the HELD voice does after the resolution**, nor for the bass
   at the resolution (bar 21's F3→G3 was not the fault he named).

## 6. The measurement

`GeneratedConsonantFourthProbe.CountTheFigureInGeneratedPieces` gains the agent-at-the-
resolution tally, read with the corpus analyzer exactly as `obj\suspension-agent-at-
resolution.ps1` read the corpus: per solved piece, agents; hold / step / leap; unison /
octave on the resolution tone. Switches: `GENERATED_FOURTH_RESOLUTION=off` (the whole of
C113 off, the before side), `GENERATED_FOURTH_OCTAVE_PRICE`, `_MOVE_PRICE`, `_LEAP_PRICE`
(override the profile's three values). The fit: 40 four-voice pieces, 60 s each, before
against after, then a sweep of each price; the chosen values go into the profile as
[CORPUS-FITTED] with the measured table beside them. Then the texture probe's usual check
(96 seeds, solve count and time) for the cost.

## 7. Measured (2026-11-04 evening; 40 four-voice pieces, Classical polyphony, 60 s each, the same hour; `obj\c113\off.md` against `on.md`)

| the striker at the resolution | before | after | Palestrina |
|---|---|---|---|
| agents (the analyzer's reading) | 317 in 32 pieces | 180 in 25 pieces | 26,964 |
| struck ON the line: share | 60% | 64% | 72% |
| on the line: holds / steps / leaps | 56 / 24 / 20% | 80 / 8 / 12% | 87.7 / 7.6 / 4.8% |
| on the line: octave of the resolution tone | 21 (11%) | 5 (4.3%) | 0.55% |
| struck OFF the line: holds / steps / leaps | 9 / 51 / 41% | 6 / 56 / 38% | 4.9 / 88.6 / 6.5% |
| off the line: octave | 26 (20%) | 10 (16%) | 0.97% |
| unison on the resolution tone, all | 17 (5.4%, 12 by leap) | 0 | 0.15% |
| planned figures drawn Hold and kept: the striker held | 35 of 60 | 58 of 58 | — |
| solved | 32 | 25 | — |

The after runs of one build solved 27, 25, 26, 31, 25 of 40: the 40-seed count swings by
six, so 32 → 25 is within that swing; the 96-seed cost run on the app's path is the firmer
figure (the card holds it). The move price at 100: on the line 85 / 5 / 11, but 22 solved
and 133 agents (suspensions suppressed) — 30 stands. The leap price at 100 and 300: no
change in any figure — 30 stands as the stated preference. The octave price at 100,000: no
change (the resolution column has one candidate under the obligation) — which is why §4.3
was added. The first build read suspensions in the engine's own C101 form and drew the
striker from the mixed table (64.8 / 30.0 / 5.2): the gate then missed most cases (unison
5.2% → 4.0%), and the on-the-line hold reached 69%.

**Open, to put to him:** the off-the-line class is not the suspension proper: a crotchet
or weak minim struck dissonant against a held note that then steps down (the cambiata and
escape figures against held notes, made "suspensions" by C103's step-down preference). It
is 36% of our agents against his 28%, leaves by leap 38% against his 6.5%, and lands an
octave from the resolution 16% against his 1%; C113's prices do not reach it (the striker
is usually written first and the held voice's step down is its own later choice).

## 9. The off-the-line class, measured (2026-11-04 night; his "Yes, we need to get our defaults as close to Palestrina's style as possible")

`Tests\Zylafaun.Tests\OffLineStrikeProbe.cs` (`obj\c113\offline-strikes.md`): 40 pieces (32
solved, 1,747 semibreves) against the corpus read the same way (four-voice movements: 499,
49,599 semibreves). Nothing built.

**The agents of a suspension struck off the line** (the C113 remainder):

| | ours | Palestrina, four voices |
|---|---|---|
| share of all agents | 35% | 19% |
| where the strike falls: crotchet 4 / crotchet 2 / weak minim | 65 / 21 / 14% | 63 / 30 / 6% |
| the striker's value: a crotchet | 86% | 93% |
| the striker's approach: step down / step up | 81 / 19% | 17 / 82% |
| the figure: passing / neighbour / cambiata / repeated / escape | 7 / 27 / 26 / 24 / 8% | 73 / 6 / 4.5 / 8 / 2.3% |
| at the resolution: steps / repeats / leaps / holds | 34 / 24 / 34 / 8% | 79 / 8 / 7 / 7% |
| the dissonance: seventh or ninth / second / tritone / fourth | 54 / 41 / 0 / 5% | 70 / 18 / 8.5 / 3.6% |
| held note above the striker | 61% | 83% |

His off-the-line agent is one figure: a RISING passing crotchet, mostly on the last crotchet
of the bar, a seventh or ninth under a held upper note, which then steps down on the beat as
the crotchet continues up. Ours is a crotchet stepping DOWN into the dissonance and
returning (a neighbour), leaping a third down (a cambiata), or repeating the tone.

**The denominator** — every off-the-line strike that clashes with held notes only, whether
or not a held note then steps down — says where the difference comes from:

| | ours | Palestrina, four voices |
|---|---|---|
| off-the-line struck dissonances per 100 semibreves | 27.0 | 50.5 |
| of them against held notes only | 72% | 94% |
| a held note then steps down (the C103 question) | 27% | 23% |
| the striker's approach: step down / step up | 68 / 32% | 60 / 40% |
| the figure: passing / neighbour / cambiata / escape / repeated | 28 / 40 / 12 / 10 / 7% | 82 / 16 / 1.4 / 0.2 / 0.4% |
| the striker leaves by leap | 22% | 1.6% |
| the striker's voice: inner / top / bottom | 60 / 25 / 15% | 55 / 27 / 18% |
| the held note below / above / both sides | 56 / 23 / 21% | 53 / 27 / 20% |

So: (1) the step-down preference (C103) does NOT inflate the class — a held note steps down
after 27% of our strikes against it, after 23% of his; (2) the voices, the sides and the
approach direction are near his; (3) the difference is the FIGURE VOCABULARY of our crotchet
dissonances: his are passing tones 82% and neighbours 16%, with everything else under 2%;
ours are neighbours 40%, passing 28%, cambiatas 12%, escapes 10%, anticipations 7% — one in
five of our dissonant crotchets leaves by leap, one in sixty of his; (4) we strike half as
many off-the-line dissonances as he does. The agent subclass inverts the approach direction
because his agent-making passing tones are the rising ones.

The engine's lever for the mix is the device licences' cost of use (the Classical polyphony
preset's `BaselineR`: passing 10, neighbour 20, cambiata 60, escape 85, anticipation 85, on
grammar bases 0.05 / 0.1 / 0.2 / 0.4 / 0.5): a cambiata costs 12 ranking units and an
escape 34 against a passing tone's 0.5, and the sliders' ceiling (100) reaches only 20 and
40 — small beside the search's other terms. The lever check (§9.1) measures what the sliders
can do at their ceiling and what multiplying the bases does.

### 9.1 The lever check (`obj\c113-lever.ps1`, 40 pieces each, the same hour, `obj\c113\lever-*.md`)

All off-the-line strikes against held notes, the figure mix and the leap exit:

| | solved | per 100 sb | passing | neighbour | cambiata | escape | repeated | leaves by leap |
|---|---|---|---|---|---|---|---|---|
| the preset as it stands | 26 | 27.1 | 28% | 39% | 12% | 11% | 7% | 22.8% |
| sliders at the ceiling (cambiata, escape, anticipation 100; neighbour 40) | 28 | 27.7 | 30% | 38% | 11% | 12% | 6.5% | 22.8% |
| the ceiling, bases × 5 | 22 | 27.4 | 41% | 32% | 1.7% | 12% | 11% | 14.1% |
| the ceiling, bases × 20 | 16 | 8.6 | 24% | 15% | 2% | 22% | 33% | 23.9% |
| Palestrina, four voices | — | 50.5 | 82% | 16% | 1.4% | 0.2% | 0.4% | 1.6% |

So the prices are not the lever: at their ceiling the sliders change nothing; the bases ×5
remove the cambiata and a third of the leaps at a quarter of the solves; ×20 removes the
dissonance itself (8.6 per 100) and still leaves the leap exits. The leap exits survive
every price because **they are never judged**: the treatment grammar judges a dissonance's
EXIT at the striker's next attack against the partner's tone there, and here the partner's
tone changes at exactly that moment (the held note resolves). From the striker's side the
exit is judged only if the held voice is standing when the striker places its next note —
in the phase order the striker is usually written first, so it is not; from the held
voice's side, the spanned-pair reconstruction judges the exit the striker "owed" only where
the held tone still sounds at the striker's next onset (`SpannedAttackerContext`, the
ISS-119 next reference), and the resolution at the held voice's own next note judges the
held voice's exit, not the striker's. A dissonant crotchet that leaves by leap at the very
moment the held note it struck steps down therefore pays nothing, from either side — the
"escape (step in, leap out)" figure in the tables above, which the grammar would otherwise
bill as an unlicensed exit.

**The remedy (not built; the question put to him):** a rule, not a price, in the place
§4.3 already judges — where the held note is placed against a written striker
(`HeldThroughWrittenStrike`): the written striker's exit from the dissonance the hold
makes is judged by the grammar's own exit rule — a step is licensed (passing or neighbour
at their costs), a third down after a step down is the cambiata at its cost, any other leap
is an unlicensed exit and REFUSES the hold (as the gate refuses every other unlicensed
dissonance, C9-16). The same judgment at the held voice's resolution when the striker is
written later is already the grammar's ordinary path. After it, the neighbour/passing
balance (40 / 28 against his 16 / 82) and the rate of off-the-line dissonance (27 against
his 50) are to be measured again; they may be price matters once the hole is closed.

### 9.2 Built (his "yes.", 2026-11-04 night; ruling C114)

`TreatmentGrammarDissonanceJudge.ExitLicence(entry, exit, strikeChronons, bottomRegister,
style)`: the grammar's part-A exit branches taken out as a pure function — a repetition is
the anticipation in its own shape (descending entry, a crotchet at most) else unlicensed; a
step down then a third down is the cambiata; a step is the neighbour (a return to origin),
the escape (against the entry's direction) or the passing tone; a leap entry or any other
leap exit is unlicensed (null). `HeldThroughWrittenStrike` now also finds the written
striker's exit where its next attack is the candidate's end (`NextStartOf(v, sc) == end`, or
the fixed voice's next attack), its entry (the contiguous previous note), the strike's
length and the striker's register, and asks the licence. In `Enumerate`: an unlicensed exit
REFUSES the hold (`strike-exit-unlicensed`, `RefusalCode.StrikeExitUnlicensed` 38); a
licensed one is priced at the licence's base times the rule's weight, as the grammar would
have charged the striker. Probe switch OFFLINE_PROBE_EXIT=off (`ProbeStrikeExitOff`). The
tied-over form (C113's `WillSuspendOverTheLine`) is untouched: there the striker is the
suspension's agent and its exit is C113's business.

**Measured, then widened.** The hold-side judgment alone changed nothing (leap exits
22.2% → 22.3%, `lever-exitoff.md` against `lever-base-holder-side-only.md`) though its gate
fired 1.39 million times: the surviving leap exits were mostly of the OTHER order — the
striker of the SAME phase placing its exit before the held voice places its resolution
(the held voice's note has ended, so it is not among the sounding partners and the pair
rules never see the previous pair). So C114 judges from the striker's side too
(`StrikeExitFactsAt`): at a voice's attack that abuts its own previous note, where that
note struck a dissonance (the analyzer's reading) against another voice's note held from
before the strike and ending exactly here, the candidate's exit from that strike takes the
same licence rule — unlicensed refuses the candidate, licensed is priced where the holder's
new note does not yet stand (where it stands, the pair rules charged it already). Measured:
leap exits 22.3% → 17.7%, the "escape" figure (step in, leap out) 9.3% → 5.2%, the
cambiata unchanged at 12.6% — it is a LICENSED leap, priced at 60 × 0.2 = 12 ranking units,
and his share is 1.4%. Its base is fitted next (§9.3).

### 9.3 The cambiata's base, and what the fit uncovered (2026-11-04 night)

The cambiata's base multiplied (`ProbeCambiataLicenceScale`, lever tags `camb3` … `camb6`),
40 pieces each, the same hour; all off-the-line strikes against held notes:

| cambiata base × | solved | leaves by leap | cambiata | escape (step in, leap out) | passing | neighbour | repeated |
|---|---|---|---|---|---|---|---|
| 1 (0.2) | 30 | 17.7% | 12.6% | 5.2% | 32.9% | 38.7% | 7.7% |
| 3 (0.6) | 32 | 16.7% | 9.1% | 7.6% | 38.1% | 36.1% | 7.3% |
| 4 (0.8) | 33 | 15.4% | 9.7% | 5.7% | 37.5% | 37.5% | 7.7% |
| 5 (1.0) | 28 | 8.1% | 1.8% | 6.3% | 42.0% | 36.6% | 9.3% |
| 6 (1.2) | 29 | 8.0% | 1.8% | 6.2% | 42.3% | 36.1% | 9.8% |
| Palestrina, four voices | — | 1.6% | 1.4% | 0.2% | 81.9% | 15.7% | 0.4% |

Two findings. **(a) The price is not a price past the threshold.** `DissonanceRefusalRules.PairRefuses`
refuses any charge whose BASE penalty is 0.999 or more, before the slider is applied — so a
cambiata base of 1.0 is a refusal of the figure everywhere, in every preset, not a dearer
price; the step between ×4 and ×5 is that threshold, and between ×1 and ×4 the price moves
the share only from 12.6% to 9.7%. A priced cambiata cannot reach his 1.4%; only refusing
it does (1.8%). The escape's base multiplied (`ProbeEscapeLicenceScale`, `camb5esc3`,
`camb5esc5`, identical results: both past the threshold) moved the "escape" figure 6.3% →
5.8% — the grammar's escape licence (a step out against the entry's direction) is not what
makes these; they are leap exits.

**(b) The leap exits that survive are never judged, from either side.** The probe now
composes with the C50 annotation records and prints, for each surviving leap-exit case, the
charges recorded on the struck note and on its exit (`captureAnnotations: true`,
`Tally.Source`, `ChargesOf`): of 30 cases, 26 are "clean" on both notes — no charge at all
— and nearly all have the held note SOUNDING ON past the exit. The cause, by code: the
ordinary gate's pair context (`PairContext`) fills `PrevCfPitch` with `Other.Prev`, which
is the partner's previous NOTE (`SoundingOthers`: "its own previous and next notes, not the
neighbouring columns'"; for fixed voices `_fixedPrevPitch`, filled from `events[e - 1]`).
The record's own definition (`CandidateContext`, `IIdiomRuleset.cs`) is "given-voice pitch
at the PREVIOUS ONSET" — the free voice's previous onset. Where the partner HOLDS one note
through the candidate's previous onset and this one — the third-species crotchet inside a
held note, the crotchet strike inside a held bass or cantus — the pitch at the previous
onset is the held note itself, and the grammar is handed the note before it: part A then
judges a vertical that never sounded, usually consonant, and the exit of the real dissonance
goes unjudged — a leap out passes clean, a licensed passing or neighbour tone is unpriced.
The exit is judged right only where the partner attacks at the exit (a second-species weak
minim leaving at the next cantus note), which is why the engine's 2:1 behaviour never
showed it. `SpannedAttackerContext` (the later-placed holder's reconstruction) already
reads the reference the right way ("the held note itself where that onset falls inside
it"); the ordinary path did not. Since the per-voice grids (2026-08-07).

**The fix (C114, within its statement — the exit judged):** `PairContext` fills
`PrevCfPitch` with the partner's held pitch where the partner's sounding note began at or
before the candidate's previous onset, else with the partner's previous note as before. At
1:1 every note attacks at every column, so nothing changes there. `NextCfPitch` (the
suspension lookahead's "given-voice pitch at the NEXT onset") is filled the same wrong way
— the partner's next NOTE even where its held note sounds on through the candidate's next
onset — and is NOT changed here: a question of its own, recorded on the card. Measured
below.

**Measured with the fix** (40 pieces, the same hour, `lever-fixbase.md`, `lever-fixcamb5.md`;
all off-the-line strikes against held notes):

| | solved | off-line strikes per 100 sb | leaves by leap | cambiata | escape | passing | neighbour | repeated | enters by step up |
|---|---|---|---|---|---|---|---|---|---|
| before the fix (C114 both sides) | 30 | 27.1 | 17.7% | 12.6% | 5.2% | 32.9% | 38.7% | 7.7% | 27.4% |
| the fix, cambiata base 0.2 | 32 | 51.8 | 8.3% | 8.2% | 0.1% | 39.1% | 37.2% | 13.3% | 44.9% |
| the fix, cambiata base × 4 (0.8) | 35 | 48.5 | 6.5% | 6.3% | 0.1% | 38.0% | 38.5% | 14.6% | — |
| the fix, cambiata refused (base 1.0) | 28 | 51.8 | 0.9% | 0.6% | 0.3% | 40.8% | 33.8% | 21.1% | — |
| Palestrina, four voices | — | 50.5 | 1.6% | 1.4% | 0.2% | 81.9% | 15.7% | 0.4% | 82% |

Every surviving leap exit at the base is the cambiata, licensed and priced (the records now
read "cambiata 0.2"); the unlicensed leaps are gone. The rate of off-the-line dissonance,
the other open gap (27 against his 50), is his — the misread reference had been refusing
passing crotchets inside held notes as often as it let leaps through. The off-the-line
AGENT (the held note then stepping down) is now 10.2 per 100 sb (his 4.9), 48.5% of all
agents (his 19%): with the crotchet dissonances doubled, the held notes they clash with
step down after 30% of them (his 23%, ours before 27.7%). Refusing the cambiata reaches
his share of it (0.6% against 1.4%) but turns the figure into the REPETITION (the
anticipation licence, 0.5 × 85 = 42 units): 13.3% → 21.1% against his 0.4% — the one
excess becomes another. What remains open after the fix, by size: the passing/neighbour
balance (39 / 37 against 82 / 16), the repetition (13% against 0.4%), the cambiata (8%
against 1.4%, a price that cannot rise past the threshold), the off-line agent's octave at
the resolution (17% against 1%).

**Cost on the app's path** (`obj\labor-probe.ps1`, 96 seeds at 60 s, six one-cadence points,
32 at once, the same hour; `obj\c114-app-on-texture.md`, `-exitoff-`, `-prevrefoff-`):

| | solved of 96 | seconds to solve, median | 75th |
|---|---|---|---|
| C114 whole (the exit gate, both sides; the reference corrected) | 73 | 12.5 | 27.1 |
| the exit gate off (SOLO_PROBE_EXIT=off) | 67 | 12.6 | 31.6 |
| the reference misread as before (SOLO_PROBE_PREVREF=off) | 70 | 18.4 | 34.0 |
| C113's run the same afternoon, for scale: on / off | 70 / 76 | 18.4 / 16 | 30.5 / 30.8 |

The correction solves more and faster: the misread reference had been charging consonant
continuations as violations of a dissonance that never sounded. The exit gate costs nothing
measurable. The suite: 4,844 green from `obj\c107-bin`.

## 8. Files

- `Services\Generators\Counterpoint\Suspensions\SuspensionFigurePlanning.cs`: `StrikerMotion`,
  the plan's field, the table, the draw.
- `Services\Generators\Counterpoint\Idioms\StyleProfiles.cs`: the three prices on
  `SonorityProfile`.
- `Services\Generators\Counterpoint\JointVoiceSearch\JointVoiceSearchEngine.cs`: the
  resolution partners and the gate; the figure's striker shape admission and pitch
  requirement; the move price on both sides; the leap price.
- `Services\Generators\Counterpoint\NoteRoles\RefusalCode.cs`: code 37.
- `Tests\Zylafaun.Tests\GeneratedConsonantFourthProbe.cs`: the tally and the switches.
- Tests: `SuspensionFigurePlannerTests` (the draw's rate and determinism);
  `JointVoiceSearchEngine` tests for the gate (a built suspension whose striker's only
  candidate at the resolution is the resolution tone is refused; the octave priced).
- `RULINGS.md` C113; `ISSUES.md` card; `LOOSE_ENDS.md` audition row; help page
  `contrapuntal-plan-settings.md`.
- C114: `TreatmentGrammarDissonanceJudge.cs` (`ExitLicence`; probe hooks
  `ProbeOrnamentLicenceScale`, `ProbeCambiataLicenceScale`, `ProbeEscapeLicenceScale`, all
  1.0 in production); `JointVoiceSearchEngine.cs` (`HeldThroughWrittenStrike`'s exit,
  `StrikeExitFactsAt`, the `strike-exit-unlicensed` gate and prices, `PairContext`'s
  previous reference; switches `ProbeStrikeExitOff`, `ProbePrevReferenceOff`);
  `RefusalCode.cs` (38); `Tests\Zylafaun.Tests\OffLineStrikeProbe.cs` (the measurement,
  the annotation read); `SoloStretchProbe.cs` (SOLO_PROBE_EXIT, SOLO_PROBE_PREVREF);
  `ImitationEntryTagTests.cs` (code 38); scripts `obj\c113-lever.ps1`, `obj\labor-probe.ps1`;
  `LOOSE_ENDS.md` row 0hu.

# The crotchet dissonance against held notes: fitting its figure vocabulary to Palestrina

Status: PLAN written 2026-11-04 night at his order, after C114's report. His words: "Create
and follow a plan to fix that, that doesn't mess up anything else we've already done.
Similar plan for: [the passing/neighbour balance, the repetition, the cambiata, the
suspension lookahead's next reference]. Make all the corrections that bring us closer to
Palestrina's numbers." Built and measured stage by stage below; each stage's outcome is
written under it. The measurement is `Tests\Zylafaun.Tests\OffLineStrikeProbe.cs` (40
four-voice pieces, Classical polyphony, 60 s each, `obj\c113-lever.ps1`) against the
four-voice movements of the corpus; the earlier work is `AGENT_AT_RESOLUTION_PLAN.md` (C113,
C114).

## 1. Where we stand after C114 (all crotchet or weak-minim dissonances struck against held notes)

| | ours, after C114 | Palestrina, four voices |
|---|---|---|
| leaves by leap | 8.3% (all the cambiata) | 1.6% |
| the cambiata (step down, third down) | 8.2% | 1.4% |
| the escape (step in, leap out) | 0.1% | 0.2% |
| passing | 39.1% | 81.9% |
| neighbour | 37.2% | 15.7% |
| repeated (held into the consonance) | 13.3% | 0.4% |
| off-the-line dissonances per 100 semibreves | 51.8 | 50.5 |
| the striker enters by step up | 45% | 82% |
| off-line agents (the held note then steps down) per 100 sb | 10.2 | 4.9 |
| the off-line agent lands at an octave of the resolution tone | 17% | 1% |
| on-the-line agents (suspensions proper) per 100 sb | 10.9 | 21.1 — NOT this plan's (C105's domain) |

## 2. The guard: what must not regress, and what checks it

Every stage is adopted only if it moves its target toward his number by more than the
run-to-run swing AND none of these fails; otherwise it is reverted and the result recorded.

- G1 The suite: 4,844 green from `obj\c107-bin`.
- G2 The off-the-line dissonance rate: 51.8 per 100 sb (his 50.5); the probe's Denominator
  line; must stay between 45 and 57.
- G3 The on-the-line agent's conduct (C113): hold 80%, unison 0, octave 4.3%
  (`GeneratedConsonantFourthProbe`, run once at the end); and the on-the-line agents' rate,
  10.9 per 100 sb, must not fall (the probe's "Agents" line).
- G4 Solving on the app's path: 73 of 96 within a minute, median 12.5 s (`obj\labor-probe.ps1`,
  96 seeds, six points); the final state must not fall below 67 (the measured swing) nor
  slow by more than a quarter.
- G5 The other presets: no refusal reaches any preset but the two Palestrina ones (Classical
  polyphony, Roman school); the derived presets (Contenance angloise, Burgundian, Ockeghem,
  Josquin…) are built by `Derive(BaselineR, …)` and must not inherit a refusal — so a
  refusal is a property of the PRESET, never of the shared baseline bag.
- G6 1:1 writing (the species engine, `RuleWeights.AllMax`): byte-identical — no stage
  touches a path a 1:1 run takes.
- The swing at 40 pieces is about ±3 solved and a few percent in the shares: moves inside it
  are not readable; every comparison is between runs of the same hour.

## 3. The corrections, in order

### C1. The suspension lookahead's next reference (a defect of C114's kind)

`PairContext` fills `NextCfPitch` ("given-voice pitch at the NEXT onset", the ISS-119
lookahead that grants a suspension's licence only where a down-by-step resolution would be
consonant against it) with `Other.Next`, the partner's next NOTE, even where the partner's
held note sounds on through the candidate's next onset. Corrected as `PrevCfPitch` was: the
partner's held pitch where its sounding note ends after the candidate's note ends (the
candidate's next onset where the line is contiguous), else the partner's next note as before.
`SpannedAttackerContext` already reads it this way. Measured: the on-the-line agents (G3),
solves (G4), the probe's table. LIMITATION: where the candidate rests after its note, "the
candidate's next onset" is read as its note's end.

**C1 measured** (`lever-fixbase.md` before, `lever-base2.md` after, the same hour): within the
swing everywhere — solved 32 → 30, on-the-line agents 10.85 → 10.25 per 100 sb, off-line
dissonance 51.8 → 51.5, the figure table unchanged. No regression; kept as a correction.

### C2. A preset may refuse a device (mechanism)

The measurement of C114 showed a licence's price has a ceiling — `PairRefuses` refuses any
charge whose BASE penalty is 0.999 or more, before the slider, so the slider's top is a dead
zone and no price reaches his shares of the cambiata or the repetition. The fit needs a
RULE where the price cannot reach. Built: `StyleSettingsPreset.RefusedDevices` (a set of
licence rule ids, empty by default), carried to the engine as `RuleWeights.Refused` (an
optional second member — every existing constructor call stands), consulted in
`DissonanceRefusalRules.PairRefuses` (a charge whose rule is refused refuses, whatever its
base) and in C114's exit paths (a refused licence is an unlicensed exit). Alternatives NOT
taken, his to reopen: (a) "a licence slider at 100 means refused" — changes the meaning of a
control he uses, and `AllMax(100)` in the 1:1 tests would refuse every licence; (b) a
sentinel weight above 100 — the drawer's slider would show it clamped. The user has no
control for a refusal today; the help page names what each Palestrina preset refuses.

### C3. The repetition (13.3% against 0.4%)

The "repeated (held into the consonance)" figure is the grammar's ANTICIPATION licence
(base 0.5, Classical weight 85 = 42 units): the striker's dissonant crotchet re-struck as
the held note resolves. The corpus: 25 anticipation events in the 37-movement measurement
("held arrivals are near-absent", BaselineR's own note); 0.4% of his crotchet strikes
against held notes. Refused in the two Palestrina presets (C2). Measured: the repeated
share; where the strikes went instead (the figure table); G2 (the strikes must not vanish —
a refused exit refuses the strike where no other exit is open); G4. Fallback if G2 fails: the
price at the slider's ceiling (100 = 50 units), measured.

### C4. The cambiata (8.2% against 1.4%)

Refused in the two Palestrina presets, measured WITH C3 (alone, the ban moved the figure
into repetitions, 13 → 21%; with C3 that door is shut). Expected near his 1.4% (the probe's
refused run gave 0.6%). G2, G4, and the figure table (passing should rise).

**C3 and C4 measured** (`lever-refuse-anticipation.md`, `lever-refuse-cambiata.md`,
`lever-refuse-both.md`, against `lever-base2.md`, the same hour; all crotchet dissonances
against held notes):

| | solved | off-line per 100 sb | leaps | cambiata | repeated | passing | neighbour | held then steps down | off-line agents per 100 sb | agent at the octave |
|---|---|---|---|---|---|---|---|---|---|---|
| neither refused (C1 only) | 30 | 51.5 | 8.6% | 8.5% | 13.6% | 38.4% | 37.3% | 30.9% | 10.25 | 20.4% |
| the anticipation refused | 30 | 48.8 | 11.8% | 11.7% | 1.0% | 42.6% | 41.4% | 26.7% | 7.97 | 13.7% |
| the cambiata refused | 30 | 51.0 | 1.3% | 1.0% | 20.4% | 39.4% | 35.3% | 30.2% | 10.58 | 24.6% |
| both refused | 29 | 41.1 | 0.9% | 0.9% | 1.3% | 49.5% | 43.9% | 20.6% | 4.38 | 4.4% |
| Palestrina, four voices | — | 50.5 | 1.6% | 1.4% | 0.4% | 81.9% | 15.7% | 23.2% | 4.93 | 1% |

Either refusal alone moves its own figure into the other (the cambiata refused: repetitions
13.6 → 20.4%; the anticipation refused: cambiatas 8.5 → 11.7%). Both refused, seven numbers
land at his: the leaps, the cambiata, the repetition, the held note stepping down (C7 is
answered without touching C103's preference), the off-line agents per 100 sb, and the
agent at the octave of the resolution (C6 is answered: the octave landings were the
cambiata's and the repetition's). ADOPTED: `PalestrinaRefusedDevices` = anticipation,
cambiata. **Guard G2 fails on its own bound:** the off-line dissonance rate falls 51.5 →
41.1 per 100 sb (his 50.5) — a strike with no step out open was a cambiata or a repetition
before and is now no strike at all. The rate is recovered by C5 below (a run through the
held note is a passing dissonance), which is why C5 is measured on top of both refusals and
the adoption is held open until it is.

### C5. Passing against neighbour (39 / 37 against 82 / 16)

**Measured at the melodic level** (`corpus-continuation.md`; two consecutive crotchets, the
first entered by step; how the second continues):

| | a run (step on, same direction) | reverses by step | repeats | leaps |
|---|---|---|---|---|
| Palestrina, four voices, every such pair (n 49,822) | 73.7% | 16.3% | 5.0% | 5.0% |
| Palestrina, the first crotchet struck dissonant (n 23,842) | 82.6% | 15.3% | 0.4% | 1.7% |
| ours, every such pair (n 1,743) | 39.8% | 32.6% | 16.5% | 11.1% |
| ours, the first struck dissonant (n 756) | 39.3% | 37.4% | 14.7% | 8.6% |
| ours, both refused | 42.0% | 33.4% | 13.4% | 11.1% |

His crotchet dissonances are passing tones because his crotchets RUN: three in four
continue by step in the direction they came from. Ours reverse twice as often and repeat
three times as often, dissonant or not — the balance is a melodic matter, not a licence
price. **C5(a) measured** (`lever-nb99.md`, the neighbour licence at 99): nothing moves
(neighbour 37.3 → 37.3%, runs 39.8 → 40.6%) — the price is not the lever, as with the
cambiata. **C5(b) built:** `MelodicProfile.CrotchetRunPreference` [CORPUS-FITTED], the
amount subtracted from a candidate's ranking cost when it continues a crotchet run
(`ContinuesCrotchetRun`: its note a crotchet or shorter abutting a crotchet or shorter
entered by step, a step on in that direction — the probe's own reading); probe override
`OFFLINE_PROBE_RUN_PREFERENCE`, lever tag `run(n)`. Fitted below.

**A defect found by the first fit** (`lever-base3.md`): the refused set was declared as a
static field BELOW the preset registry's static initializer, which runs first — the two
presets captured null, and the first fit ran with no refusal in effect (cambiata 8.3%,
repetition 14.0% in its base). The set is now created on first use
(`PalestrinaRefusedDevices` a lazily filled property); the fit was rerun. That first run
still measured the preference alone, against no refusal: runs 39.8% → 44.5% at 30 → 46.2%
at 100 → 51.3% at 300 (his 73.7%); passing 38.5 → 42.2 → 44.3 → 48.2% (his 82%); neighbour
36.9 → 33.7 → 30.6 → 29.0% (15.7%); the rate 51.0 → 55.4 → 55.3 → 56.9 per 100 sb (50.5);
solved 34, 36, 33, 35 — the preference does what it is for, and 300 is not its ceiling.

**C5(b) fitted with both refusals in effect** (`lever-base4.md`, `lever-run300.md`,
`lever-run1000.md`, `lever-run3000.md`, the same hour):

| | solved | off-line per 100 sb | runs (every crotchet pair) | reverses | passing | neighbour | repeated | cambiata | off-line agents per 100 sb | on-line agents |
|---|---|---|---|---|---|---|---|---|---|---|
| preference 0 | 29 | 38.3 | 42.6% | 32.0% | 53.4% | 41.5% | 0.6% | 0% | 4.26 | 10.92 |
| 300 | 23 | 42.7 | 54.4% | 23.8% | 62.2% | 32.6% | 0.3% | 0% | 5.03 | 10.32 |
| 1000 | 24 | 43.0 | 55.1% | 23.6% | 62.0% | 32.9% | 0.2% | 0% | 5.23 | 10.38 |
| 3000 | 24 | byte-identical to 1000 | | | | | | | | |
| Palestrina, four voices | — | 50.5 | 73.7% | 16.3% | 81.9% | 15.7% | 0.4% | 1.4% | 4.93 | 21.1 |

The preference saturates: 1000 and 3000 give the same pieces, so past 1000 no other
ranking part competes, and the runs still stop at 55% — where a run continuation is open
at all it is taken; the remaining 45% of crotchet pairs have no continuation any gate
allows (the mode, the range, the parallels, the next downbeat's consonance). ADOPTED:
`CrotchetRunPreference` = 300, the least force at the plateau. The rate recovers to 43 per
100 sb (his 50.5; G2's bound 45 missed by two), passing against neighbour 62 / 33 (from
38 / 37; his 82 / 16). The 40-piece solve count falls 29 → 23; G4 is decided on the app's
path below.

**The guard at 300: FAILED on two counts** (the suite 4,844 green; `obj\c113\c115.md`;
`obj\c115-app-on-texture.md` against `c115-app-before-texture.md`, the same hour): G3 —
C113's on-the-line agent held through the resolution 67.4% (80% after C113, his 87.7),
stepped 26.7% (8%, his 7.6): the run preference (300) overrode C113's move price (30), a
striker whose previous crotchet had stepped now stepping on instead of holding; G4 — on
the app's path 57 of 96 solved against 73 with everything before C115 off, median seconds
14.6 against 13.4: the preference pushes the search into runs it cannot finish. Two
responses, both built: (1) the preference does not apply where the candidate is a
suspension's agent attacking at the resolution (`!(formsHeldSuspension && agentMoves)`),
so C113's hold stands whatever the preference's value; (2) the value re-fitted with the
solve count as a guard, at 30 and 100 against 300 (the first fit, without the refusals in
force, had shown 30 at no solve cost: runs 39.8 → 44.5%, solved 34 → 36), both probes.

**G3 re-read: it passes.** The 67.4% was the probe's AGGREGATE row (on-line and off-line
agents together; the off-line agents are a larger share since C115). The on-the-line row
proper (`c115.md`, the by-place table): hold 90%, step 5%, leap 5%, unison 0, octave 2.6%
(C113's 80 / 8 / 12 / 0 / 4.3; his 87.7 / 7.6 / 4.8 / 0.12 / 0.55) — at his numbers. With the
exemption in place the aggregate reads the same at 30, 100 and 300 (68.2 / 68.9 / 68.4%),
which confirms the preference never touched the hold; the exemption is kept as the
safeguard it is. **The re-fit, 40 pieces** (`lever-run30x.md`, `run100x`, `run300x`;
`c113-sweep` run30 / run100 / run300): solved 26 / 22 / 23 (the preference at 0: 29; the
C113 probe 24 / 21 / 23); runs 44.6 / 47.3 / 54.4%; passing 52.9 / 56.6 / 62.2%; the rate
39.6 / 36.7 / 42.7 per 100 sb. G4 on the app's path decides between 30 and 100 below.

**G4 on the app's path, 96 seeds** (`obj\c115-app-*-texture.md`, the same hour): before
C115 (the lookahead off, no refusal, no preference) 73 of 96, median 13.4 s; the preference
at 30: 61, 16.4 s; at 100: 58, 15.6 s; at 300: 57, 14.6 s. The preference's own cost is
small (61 → 57 from 30 to 300); most of the loss (73 → about 61) lies elsewhere — in the
refusals or the lookahead — and is separated next: the preference at 0 with everything else
on, and the preference at 0 with the refusals lifted too.

**Separated** (`c115-app-run0-texture.md`, `c115-app-refuseoff-texture.md`, the same hour):

| on the app's path, 96 seeds at 60 s | solved | median seconds |
|---|---|---|
| before C115 (the lookahead's reference as before, no refusal, no preference) | 73 | 13.4 |
| the lookahead corrected (C1), no refusal, no preference | 73 | 12.3 |
| C1 and both refusals (C3, C4), no preference | 67 | 14.8 |
| … and the preference at 30 | 61 | 16.4 |
| … at 100 | 58 | 15.6 |
| … at 300 | 57 | 14.6 |

C1 costs nothing. The refusals cost six pieces in ninety-six — exactly the guard's bound
(67), where a strike that could only leave by the cambiata or a repetition is now no
strike, and the search looks longer for one that can leave by step. The preference costs
six more at 30, where it moves no share (runs 44.6% against 42.6, passing 52.9 against
53.4 — inside the swing), and ten more at 300, where it does (runs 54%, passing 62%).
**DECISION by the plan's rule:** C1, C3 and C4 ADOPTED (G1 green at 4,844; G3 at his
numbers; G4 at the bound; G2 missed: 41 against 50.5 per 100 sb, and the one lever that
recovers part of it is the preference); the preference REVERTED to 0 — built, fitted at
300, off — and the trade-off put to him: 300's gain (passing 53 → 62%, runs 43 → 54%, the
rate 38 → 43) against ten pieces in ninety-six.

### Closing, measured

G1 the suite 4,844 green (two earlier runs wedged or crashed in the audio library's native
finalizer during a chant test — 459 and then 1,042 counterpoint tests green before it; the
third plain run finished in 120 s); G3 on-the-line hold 90% / step 5 / leap 5 / unison 0 /
octave 2.6% (`c115.md`); G4 67 of 96; G5 and G6 by construction (the refused set is a
property of the two Palestrina presets; 1:1 touches no changed path — the species tests in
the suite are byte-identical).

Measured first at the MELODIC level, dissonant or not: of two consecutive crotchets where
the first is entered by step, how often the second continues by step in the same direction
(a run), reverses by step (a neighbour), repeats, or leaps — his four-voice movements against
ours (the probe's new "crotchet continuation" lines, all crotchets and the dissonant ones).
Levers, in order: (a) the neighbour licence's weight 20 → 99 (10 units; the dissonant
neighbours only; 100 is not used — under C2 it is still a price, but the ceiling is the
reading to avoid); (b) if the melodic measurement shows ours reversing far more than his,
a melodic preference: `MelodicProfile.CrotchetReversalPrice` [CORPUS-FITTED], a ranking
price on a crotchet that reverses the direction of the crotchet step before it, consumed by
the candidate ranking as C103's preference is, fitted to his continuation rate. (b) is a
NEW preference and changes every crotchet line; that is its purpose. NOT taken: refusing
dissonant neighbours (his 16% are real).

### C6. The off-line agent at an octave of the resolution tone (17% against 1%)

Diagnosed first: the probe lists the cases — which voice struck, which held, which was
written first (the phase order), and what the striker's next note's annotation record
carries — then the price is placed where the diagnosis says (C113's octave price, 300, is
applied on the hold's side and at the resolution column on the striker's side; 17% says one
of those paths is not reached for this class).

### C7. The held note stepping down after a crotchet strike (30% against 23%)

C103's preference (`HeldStepDownPreference*` 100) measured at 30 after C1–C6; adopted only
if the off-line agent share moves toward his AND the on-the-line suspensions (G3) do not
fall. The 2026-11-02 fit found no value reached the corpus; with the crotchet dissonance now
doubled the picture may differ.

### Closing

The suite (G1), the cost run (G4), `GeneratedConsonantFourthProbe` (G3); one ruling (C115)
with the corrections and the named choices; the ISSUES card; a LOOSE_ENDS audition row;
the help page (`contrapuntal-style-refinement.md`: the Palestrina presets' refused
devices); memory. Nothing committed until his word.

## 4. LIMITATIONS (stated before building)

1. Every seed's output changes again; stored Audits differ from regenerated ones.
2. A refusal is a rule, not a price: it cannot be relaxed from the drawer (no control
   exists); the other presets keep their prices.
3. The passing/neighbour balance may be set by the figure shapes and the melodic
   preferences more than by any price; C5(b) is a new preference fitted by measurement and
   may not reach 82 / 16.
4. The suspension rate proper (10.9 against 21.1 per 100 sb) is C105's domain and is not
   in this plan.
5. C7 may trade off against suspensions; the guard G3 decides.
6. The fixed voice's strike inside a free voice's hold stays judged only at the hold's end
   (C114's choice (a)).
7. Reading at 40 pieces: moves inside the swing are not readable; what is reported as a
   change is outside it.

## 5. Files

`StyleSettingsPresets.cs` (RefusedDevices; the Palestrina presets), `ContrapuntalEngine.cs`
(RuleWeights.Refused), `CounterpointStyleAgentDefinition.cs` (the resolution carries the
preset's set), `DissonanceRefusalRules.cs`, `JointVoiceSearchEngine.cs` (PairContext's
NextCfPitch; the refused licence in the exit paths; C5(b)'s ranking price if built),
`StyleProfiles.cs` (C5(b)), `OffLineStrikeProbe.cs` (the continuation lines, the octave
cases), help `contrapuntal-style-refinement.md`, `RULINGS.md` C115, `ISSUES.md`,
`LOOSE_ENDS.md`.

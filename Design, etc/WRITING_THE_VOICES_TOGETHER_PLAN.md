# Writing the voices together — the Stage 3 design, with its alternatives

Written 2026-10-26 at his "yes" to bringing this design before Stage 2 of the parallel-thirds
plan (`PARALLEL_THIRDS_PLAN.md`). Nothing here is built. It is the design pass, done with him.
**His direction on the first question is ruling C94 (2026-10-26): the soprano is not written
first; it is given a mutable design first — its contour and extrema — and is written together
with the other voices.** §5 records what was put to him and his answer; §7 is the design of the
mutable design itself, with its alternatives, for his choices one at a time (§10).

## 1. The question

Palestrina's parallel thirds and sixths are two voices stepping together (92.4% of them, both
voices by step). The generator writes them at 5–6% of both-moved motion against the corpus's
19% + 5%, at every price tried (`PARALLEL_THIRDS_PLAN.md` §5.9, §5.10). The cause left is the
order the voices are written in: a voice written later cannot step with a voice written
earlier when the earlier voice's note is fixed and the step would make a parallel fifth or
octave, a weak-minim dissonance, or plain similar motion against it; and the earlier voice,
when it was written, could not know what the later voice would have liked. This document
designs the ways two voices can be written so that each can step with the other.

## 2. What the engine does today (the standing design, C9 and C10-12)

1. **Slots by register.** Every voice, given or free, is ranked by register; the topmost slot
   is the soprano, the bottommost the bass, the rest inner (C9-9).
2. **Phases.** The soprano is written complete, alone, to the end of the span (C9-3b); then
   the bass, complete, against the soprano (C9-3c); then the inner voices together, column
   by column (C9-5/8). Each committed phase joins the given layer for the phases after it
   (C9-4). The outer voices are always completed before the inner phase starts (C9-32).
3. **Within a multi-voice phase**, the voices are decided one note at a time; at a column the
   voice with the fewest surviving candidates decides first (`PickVoice`, most-constrained
   first, C9-8). A voice's candidate is priced against the voices standing at that column —
   the given voices, the committed phases, the co-voices of its own phase already placed
   there — and against the planned tones of voices not yet written (C74). A co-voice that
   attacks at the same column but has not yet been placed there is otherwise invisible to it.
   The whole-sonority test runs once the column is complete.
4. **Rhythm before pitch.** At each tick, every free voice's figure (its rhythm inside the
   given note) is decided before any pitch at that tick (C27 2a), so the attack lattice at a
   column is known when pitches are chosen there.
5. **The rebuild ladder.** When the linear construction fails, the outer voices are discarded
   and rebuilt interleaved under a varied jitter salt, up to a bounded number of attempts
   (C9-31); then the dead end.
6. **His reason for the linear construction** (C10-12, 2026-08-01): "writing the leader's line
   whole keeps its CONTOUR under control, because nothing later reaches back and bends it."
   The two-voice windowed negotiation (C10-3) was the one house experiment in writing two
   voices together; it solved 0 of 20 florid cases at every step budget and was pulled
   (C10-12 amendment). It negotiated windows of three given notes between a leader and a
   follower with retraction; it is not what this document proposes.
7. **Free fabric.** With a silent scaffold (C21) the soprano phase has NO sounding partner at
   all: its whole line is written against nothing but its own rules and the planned tones.
   In the probe's four-voice runs a quarter of all decisions are of this kind (the "judged
   against 0 partners" row of the plan's §5.5); after C93 that line steps 83–92%, more than
   the corpus's top voice (72%).
8. **Nothing plans a line's shape** (ISS-138): every melodic judgment is note-to-note or
   three-note; no peak is placed, no contour is drawn. The design of a shape plan exists on
   paper — `LINE_SHAPE_PLAN_DESIGN.md` (ISS-138, five questions with leans) and
   `TOP_LINE_TENURE_PLAN.md` §2.3 and §3.5 (the phrase-shape plan drawn from the corpus and
   priced plan-relative) — unruled and unbuilt.

## 3. What the measurements say about the order (all after C93, 100 seeds each)

| texture and prices | steps (voice written against partners) | parallel 3rds | 3rds + 6ths | contrary | chains per 1,000 |
|---|---|---|---|---|---|
| four voices, the preset | 25–37% by partner count | 5.1% | 9.1% | 58.0% | 7.0 |
| four voices, melodic weights 300 | — | 5.9% | 12.1% | 55.1% | 16.6 |
| four voices, melodic weights 1,000 | — | 6.0% | 12.8% | 53.6% | 17.9 |
| four voices, similar-motion charge 0 | — | 7.0% | 12.2% | 53.4% | 16.1 |
| four voices, shape (ii) of §5, no jointness | 23–35% by partner count | 5.6% | 10.4% | 55.9% | 10.8 |
| two voices, the preset | 47.7% | 3.3% | 8.2% | 71.5% | 5.3 |
| two voices, similar-motion charge 0 | 52.5% | 7.7% | 21.2% | 55.2% | 40.3 |
| corpus | 60–72% | 19.0% | 23.9% | 56.5% | 46.3 |

Two readings:

- **In two voices the price is the lever.** With the similar-motion charge at zero, the
  second voice's chains of parallel imperfects reach the corpus's rate (40 against 46 per
  1,000) and contrary motion lands on the corpus (55% against 56.5%); the split between
  thirds and sixths is off (sixths 13.5% against 4.9%; thirds 7.7% against 19%), which is a
  spacing matter — the free voice above sits mostly a sixth or a tenth from the cantus
  voice. The second voice still steps only half the time against the corpus's two thirds.
- **In four voices no price reaches the parallel thirds** (5–6% at every weight), and
  pushing the melodic weights past the 0–100 scale breaks the hierarchy of charges: at
  1,000 a leap of a third costs as much as a parallel octave, and parallel octaves rise
  twelvefold. The pair charges against two or three fixed voices are what refuse the
  steps, and the order of writing is what fixes those voices.

### 3.1 The two measurements made for this document (2026-10-26, 100 seeds each)

- **Four voices, similar-motion charge 0, after C93:** parallel thirds 5.1% → 7.0%, chains
  per 1,000 motions 7 → 16, contrary 58% → 53%; 79 of 100 solved. In four voices the price
  that reaches the corpus in two voices moves the thirds by two points: the fixed voices,
  not the price, refuse the steps.
- **Phase shape (ii) — the soprano complete, then every other voice together — with today's
  one-note-at-a-time decisions and no jointness:** **96 of 100 solved** (the production
  order: 69; all voices together: 98), in the same time; parallel thirds 5.6%, contrary
  55.9%, steps by partner count 87% / 35% / 28% / 23% — the same as the production order.
  So the shape alone cures the unsolved quarter and leaves the thirds where they were; the
  thirds need the jointness of §4 on top of it. The bass, now written beside the inner
  voices instead of against the soprano alone, steps 30% against 45% before; its line is
  judged against more voices sooner, which is what the jointness is for.

### 3.2 The paired goal, diagnosed (2026-10-27; reviewed the same day at his order)

The planner of the C94 second amendment, third-only paired goals in every inner-voice
phrase, all voices together, 100 seeds. The FIRST diagnosis (made under another model) read
"the partner had no note standing" in 54% of the paired decisions as a rhythm effect. The
review found the cause elsewhere: the pairing rule drew the partner above or below at random,
and under the register-precedence order a partner below decides AFTER its pair — so half the
pairs were priced against nothing. A partner holding a note from an earlier attack counts as
standing, so different attack columns were never what that number showed. The review's
corrections (RULINGS.md, the C94 second amendment's note): a paired voice decides after its
partner; the own-contour price reads elapsed time and charges the peak window only until the
peak is reached; the pairing rule no longer needs the partner's own-contour goal; a paired
voice takes no own-contour goal in its paired phrase (the first corrected run showed the
voice's own peak price fighting its pair price); the pair price is not asked at a phrase's
first or last column (a phrase opens and closes on a perfect consonance by rule).

After the corrections, the 4,402 paired decisions inside phrases (strength 30):

| what happened | decisions | share |
|---|---|---|
| the partner stood and ATTACKED at the same column | 2,681 | 61% |
| the partner stood, holding a note from an earlier attack | 994 | 23% |
| the partner was silent (resting, or not yet entered) | 727 | 17% |
| the partner attacked here but had not decided yet | 0 | 0% |
| of the standing: the chosen pitch made the third | 1,556 | 42% |
| of the standing: a third was ranked below the chosen pitch | 826 | 22% |
| of the standing: a third was ranked at or above (tried, lost later) | 709 | 19% |
| of the standing: no pitch in the window made a third | 584 | 16% |

Rhythm is not the obstacle: the partner attacks at the same column in three of five paired
decisions. Where a third was ranked and lost, what it paid more of: a parallel octave or
fifth with similar motion against ANOTHER voice (14,400 of the excess), similar motion alone
(6,450), the leap charges on the way to the third (about 22,000 across their combinations),
hidden perfects (2,900). The pair is now priced against its partner; what refuses the third is
the third and fourth voices, already decided in the column or committed, against which the
paired voice's step makes a forbidden parallel — the jointness of §4 across the whole column,
not the pair alone.

The results, all voices together, 100 seeds:

| run | solved | parallel 3rds | 3rds + 6ths | contrary | chains per 1,000 | parallel 8ves |
|---|---|---|---|---|---|---|
| no designs (control) | 98 | 5.7% | 9.8% | 57.8% | 8.8 | 430 |
| first build, strength 30, any imperfect | 100 | 5.7% | 11.1% | 53.9% | 10.5 | 578 |
| first build, strength 30, a third | 100 | 5.9% | 10.8% | 54.4% | 10.9 | 582 |
| after the review, strength 30, a third | 90 | 7.6% | 11.8% | 55.0% | 14.2 | 459 |
| after the review, strength 60, a third | 89 | 8.4% | 12.0% | 54.4% | 15.7 | 502 |
| corpus | | 19.0% | 23.9% | 56.5% | 46.3 | 76 per 1,200 movements |

The goals now move the thirds — from 5.7% to 8.4% — and the chains from 9 to 16 per 1,000,
with the solve rate down from 98 to 89 (the partner-first order and the prices cost it). The
corpus is still far. The next lever named by the diagnosis is the column-wide jointness of
§4.1 or §4.2, so that the voice decided first in the column sees what the paired voices can
answer; and the pair rates and lengths should come from the corpus measurement §7.0 asks for.

### 3.3 The lone voice's extrema against the corpus (2026-10-27, for Q2; his "Always measure first")

Before choosing where a design's extremum comes from — the corpus's distributions (§7.2 (a))
or a trial line written alone and kept only for its extrema ((b), which he put back in the
running: C94 rejected a KEPT first line, and a draft discarded after its extrema are read
has no fitting problem) — what the engine's lone voice does with its extrema was measured:
`Tests\Zylafaun.Tests\VoiceExtremaProbe.cs`, the Classical polyphony preset with ONE free
voice (the soprano above the corpus-commissioned cantus, "1+0"; the bass below it, "0+1"),
100 seeds each, all 100 solved in about a second apiece; the corpus analyzer's extrema
battery ported line for line (rest-cut phrases of ≥ 4 notes, elapsed-time positions, touches,
approach and departure, the movement ceiling and floor, successive phrase maxima; corpus =
PALESTRINA_ANALYSIS.md §4, 1,319 movements). The full reports are in the session scratchpad;
the rows that decide:

| the lone soprano (587 phrases, 100 pieces) | probe | corpus (top voice) |
|---|---|---|
| peak's position in the phrase: median; share in the LAST tenth | 0.45; 20.6% | 0.29; 3.6% |
| peak is the phrase's last note | 29.0% | 9.4% |
| peak approached by leap ≥ 4th / by step | 5.6% / 66.6% | 18.1% / 46.9% |
| peak touched once | 69.8% | 57.6% |
| trough's position: median; first tenth / last tenth | 0.38; 25.2% / 14.5% | 0.46; 22.0% / 18.1% |
| MOVEMENT ceiling: touched once; median touches | 22%; 3 | 27%; 3 |
| ceiling reached in a single phrase; its median position | 32%; 0.20 | 38%; 0.22 |
| next phrase's peak higher / same / lower; median move | 35.9 / 29.2 / 34.9%; 2 | 33.5 / 34.5 / 31.9%; 2 |
| the highest phrase is the first; median position | 40.0%; 0.20 | 43.7%; 0.17 |
| written span (semitones), median; 80%-of-time band | 14; 9 | 12; 7 |

| the lone bass (588 phrases, 100 pieces) | probe | corpus (bottom voice) |
|---|---|---|
| trough's position: median; first tenth / last tenth | 0.57; 23.6% / 34.5% | 0.53; 21.4% / 24.6% |
| trough approached by leap ≥ 4th | 42.9% | 43.3% |
| trough is the phrase's last note | 50.5% | 45.9% |
| trough touched once | 61.1% | 56.8% |
| peak's position in the phrase: median | 0.50 | 0.27 |
| MOVEMENT floor: touched once; median touches | 51%; 1 | 26%; 3 |
| floor reached in a single phrase; its median position | 60%; 0.46 | 37%; 0.26 |
| floor pitch per piece | A2 ×59, B2 ×8, C3 ×13, D3 ×20 | not quoted (§3.5) |
| written span (semitones), median [range]; 80%-of-time band | 17 [7..27]; 12 | 14 [0..20]; 10 |

**Reading.** (1) THE SOPRANO'S MOVEMENT-LEVEL CEILING IS CORPUS-LIKE AS WRITTEN: touched
three times, reached early (0.20 against 0.22), the highest phrase the first two times in
five, the phrase-to-phrase steps of 2 semitones in the corpus's thirds — a trial line gives
the ceiling's pitch and the phrases that carry it for nothing. (2) ITS PLACE WITHIN THE
PHRASE IS NOT: the lone line climbs to its last note (the peak in the last tenth 20.6%
against 3.6%; the peak the final note 29% against 9%) and reaches it by step where the
corpus leaps to it. That is the contour, which the fourth amendment derives from the
extremum rather than reading off a draft — the place window and the approach come from the
corpus rows (§7.1 (b)), not the trial. (3) THE BASS'S FLOOR IS NOT CORPUS-LIKE AS WRITTEN:
a single late dip (touched once in 51 pieces against 26%, median position 0.46 against 0.26)
to A2 in 59 pieces of 100 — the slot's window floor, an octave below the cantus's lowest,
not a chosen pitch — over a span of 17 semitones against the corpus's 14. A trial bass's
floor reports the window's edge; the corpus's rows must set how many phrases touch the
floor, where, and the span above it. (4) Both lone lines range wider than the corpus (14
and 17 against 12 and 14) and sit in a wider band (9 and 12 against 7 and 10).

**What it says for Q2:** neither source alone. The PITCH and the carrying phrases from the
trial line where the trial is corpus-like (the soprano's ceiling); the PLACE within the
phrase, the touches, the approach, and the span from the corpus rows; for the bass the
corpus's span bounds the floor above the window's edge. The lean is a hybrid — (b) for the
soprano's ceiling pitch, (a) for everything else — put to him in §10 Q2.

### 3.4 The peak goal on the lone soprano (2026-10-27; his "yes", then ruling C95)

His order on §3.3: the Palestrina style conforms to Palestrina's numbers and the baseline is
corrected to match (C95). The first step, at his "yes": the built own-contour goal switched
on for the lone soprano and measured, six runs of 100 seeds, every piece solved in a second
or two (`VoiceExtremaProbe`, switches EXTREMA_PROBE_DESIGN / _DRAW / _LATEPEAK).

| run (100 pieces each) | peak position: median; share in the last tenth | peak is the last note; of those, pinned | approach: leap / phrase-initial | ceiling in one phrase; its position | highest phrase first |
|---|---|---|---|---|---|
| baseline, no designs | 0.45; 20.6% | 29.0%; 70.6% | 5.6% / 20.3% | 32%; 0.20 | 40% |
| goal 30, the first build's uniform draw | 0.42; 24.7% | 32.5%; — | 10.9% / 22.7% | 41%; 0.33 | 28% |
| goal 30, the corpus's decile draw | 0.45; 25.6% | 33.8%; — | 10.9% / 20.7% | 41%; 0.34 | 27% |
| goal 30, decile draw, late-peak price | 0.44; 25.4% | 32.4%; 83.3% | 10.6% / 22.3% | 41%; 0.32 | 27% |
| goal 30, as above, PIN-AWARE | 0.32; 15.7% | 24.7%; 76.2% | 11.6% / 29.9% | 41%; 0.28 | 28% |
| goal 60, as above, PIN-AWARE | **0.29**; 15.9% | 25.5%; 73.6% | 15.0% / 30.3% | 38%; 0.24 | 30% |
| corpus (top voice) | 0.29; 3.6% | 9.4%; — | 18.1% / 22.1% | 38%; 0.22 | 43.7% |

**The cause, measured** (the probe reads the search trace for sole-candidate decisions, the
chain probe's method): 56% of the lone soprano's phrases END ON A PINNED NOTE (the cadence
plan's closing tone). In the baseline the peak was that note in 36.6% of those phrases
against 19.3% of the others, and the peak's median position was 0.56 with the pin against
0.33 without (corpus 0.29). With the goal on but BLIND to the pins it got worse — 0.80
against 0.25, the peak the last note in 48.9% of the pinned phrases — because the goal's
ceiling price pushed the free notes down under the pinned final, which pays nothing. The
line had no way to put its peak above a note it does not choose.

**The correction (built on the probe path; committed at the 2026-10-27 afternoon full merge):** the planner reads the plans'
pinned tones as facts (`PinnedToneFact`: slot, phrase, share of elapsed time, pitch, cadence
or imitation; the engine builds them from its static pins and its per-given dynamic pins at
the given's first column) and sets the peak at least a step above any pin that comes after
the window (`latePin + 2 + PeakTolerance`, my construction; the corpus's peak-above-final
row is not yet measured — the palestrina thread's); the peak's place is drawn from the
corpus's decile row by default (`CorpusTopVoicePeakShares`; the uniform draw kept as
`UniformPeakDraw` for the comparison); after the window a candidate above the phrase's
running maximum pays (`ProbeLatePeakPrice`). Pin-aware at strength 60: the peak's median
0.33 with the pin, 0.19 without; the whole at the corpus's 0.29.

**What remains, in order:** (1) a quarter of phrases still peak on the pinned final, three
in four of them pinned — unmeasured which of: the pin at the window's top (the peak cannot
exceed it), the engine's form phrase holding two rest-cut phrases (the goal's window in the
first, the pin ending the second), or the window price too weak to climb a sixth in two
notes; (2) the movement level — the "same" share of successive maxima 19% against 34.5%,
the highest phrase first 30% against 44% — is the §7.7 ceiling goal, not the phrase goal;
(3) the bass's floor (the mirror: the trough at least a step below any late pin, the
window from the corpus's 14-semitone span); (4) the spans and bands (14 and 9 against 12
and 7); (5) designs on by default in the Palestrina preset and the late-peak price
unconditional — his ruling. Production is byte-identical through all of it.

### 3.5 The remaining pinned-final peaks, and the full texture (2026-10-27, his "yes" to continuing)

**The quarter that still peaks on the pinned final, sorted** (the lone soprano, strength 60;
the engine now hands the probe its plan — goals, windows, pins, phrase spans — through
`JointVoiceSearchEngine.ProbeDesignsPlanned`): of 109 such phrases, **55% have the pin at
the window's top** — the peak cannot clear it; **12%** are the later rest-cut phrase of a
split engine phrase (the goal's window fell in the first); **33%** had a reachable target
the line fell short of, by a median 4 semitones, with the target's place at 0.35. Overall
75.5% of planned peaks were reached within the tolerance, and 58% of planned peaks sat
within 2 semitones of the window's top; the pinned finals sit a median 5 semitones below
the window's top, 28.5% of them within 2.

**Why the pin sits at the top:** two baseline rules meet. The cadence planner's cantizans
close for the top voice is the chant's cadence tone an octave up, always
(`CadencePlanning.PlanCantizans`, `close = t + 12`); and the florid window for a voice
above the chant is the chant's compass plus the C22 reach (7 semitones) per stack
(`MultiVoiceComposer.FloridSideAnchoredWindow`). A lone voice at stack 1 whose chant
cadences within a fourth of its own top therefore closes AT its ceiling, with no room for a
peak above. In the four-voice texture the soprano is stack 2 and has one reach more.

**The full texture, baseline** (2+1 free voices, 100 seeds, 55 solved within 120 s each,
3 min 22 s): the soprano's peak at a median 0.33 (corpus 0.29; the lone voice 0.45) — the
partners' pair rules already shape it more than the lone line's own rules do — but still
the last note 28.7% (corpus 9.4%), 70% of those pinned; and here the pin is NOT the driver:
the peak's median is 0.33 with the last note pinned and 0.39 without. The soprano's range
is the fault instead: span 14 [7..23] against 12 [3..19], the 80%-band 10 against 7, and
the ceilings run to C6, E6 and G6 where the corpus's top voice never exceeds A5 — stack 2's
window (chant top + 14) is a register Palestrina's soprano does not have. Movement level:
the ceiling in one phrase 55% (corpus 38%), successive maxima "same" 16.5% (34.5%). The
alto leaps to its peak 37% (corpus 21%) and from it 25% (14%); its minimum is touched three
or more times 29% (14%). The bass's trough sits at the phrase's END: median 0.75 (corpus
0.53), in the last tenth 40.5% (24.6%), left as the phrase-final 54% (46%) — the bass
close is the final's lower octave (`PlanBass`, `close = t − 12`), its lowest note.

**The full texture with the design on** (the same pin-aware goal, strength 60, the
late-peak price; 100 seeds, **41 solved** against the baseline's 55, 4 min): the soprano's
peak at a median **0.25** (baseline 0.33, corpus 0.29), in the last tenth 9.5% (13.8%,
3.6%), the last note 22.7% (28.7%, 9.4%); the highest phrase first 48.8% at 0.17 (corpus
43.7%, 0.17). Of the 33 phrases still peaking on the pinned final, **82% had a reachable
target the line fell 4 semitones short of** (window-capped 9%, split 9%) — the pin is not
the cause in the full texture; the pinned finals sit a median 9 semitones below the
window's top. The planned peak is drawn at 60–85% of the window, and the window's top is
the chant's top + 14 (stack 2): the targets sit in a register the line does not reach (the
ceilings still run to C6 ×8, D6, F6, G6; the floor at Ab4) — the shortfall is the window's
height as much as the price's weight. Phrase-initial peaks 33.9% (corpus 22.1%): the decile
draw's first tenth (27%) lands on the first note, where the imitation entry is often pinned.
And the design costs solutions: 55 → 41 within 120 s a piece — every one of the lost pieces
a TIME-OUT (the baseline's failures: 42 timed out, 3 exhausted; with the design: 58 timed
out, 1 exhausted), so the design slows the search rather than dead-ending it; a longer
allotment, or the one-phase jointness of §4, is the remedy, not a weaker price.

**Next, in order:** the soprano's
window from the corpus's register rather than from the chant's top plus reach per stack
(§3.5 of the heuristics: span 12, band 7; the absolute compass is the mode's, a measurement
the palestrina thread owes); the bass's close and trough; the split phrases (the design's
phrase should be the rest-cut phrase, or the seam plan's rests should be planner facts —
`RestFact` exists, unfilled).

### 3.6 The soprano's window from the corpus's register (2026-10-29, after his report that the corpus work is done)

The corpus row: PALESTRINA_ANALYSIS.md §21a, the top voice's compass against the tenor's
(1,318 movements): lowest note = the tenor's lowest + 12, highest = the tenor's highest + 10
(medians; the 10th percentile of the low edge +7, the 90th of the high edge +12). Built on
the probe path (`MultiVoiceComposer.CorpusTopVoiceWindow`, switch EXTREMA_PROBE_WINDOW
"median" or "envelope"; production byte-identical), the chant standing as the tenor, and
measured with the design on (strength 60, late-peak price), 100 seeds each. The probe now
prints every voice's compass against the chant's, the way §21a prints it against the tenor's.

**The chant is not a Palestrina tenor.** The commissioned chants (the corpus extractor, D221)
run from a median E3 to a median D5, a span of 20 semitones [17..24]; the corpus's tenor runs
F3 to G4, a span of 14. Its bottom sits where a tenor's does; its top sits seven semitones
higher.

| the soprano, full texture (2+1; 38 / 40 / 38 of 100 solved in 120 s, all failures time-outs) | standing window (chant top + 14) | corpus median (low + 12, high + 10) | corpus envelope (low + 7, high + 12) | corpus |
|---|---|---|---|---|
| highest note − the chant's highest, med | 8.5 | 5 | 7 | 10 |
| lowest note − the chant's lowest, med | 15 | 15.5 | 13 | 12 |
| span; 80% band | 14; 9 | 11; 7 | 14; 10 | 12; 7 |
| ceilings per piece above A5 (the corpus's highest) | G6, F6, D6, C6 ×5, B5 ×11 | C6 ×6 | F6, C6 ×3, B5 ×4 | none |
| peak's place, med; the peak the last note | 0.25; 23.2% | 0.21; 22.2% | 0.25; 20.4% | 0.29; 9.4% |

The lone soprano (1+0, all 100 solved) reads the same way: standing (chant top + 7) high
edge +2, low +10; median +5 and +15; envelope +7 and +13; the median window takes the peaks
on the pinned final from 25.5% to 19.3%.

**Reading.** (1) The soprano's ceilings above A5 come from the chant's height, not from the
spacing rule: the standing window already puts the soprano's top a median 8.5 above the
chant's top, near the corpus's 10. (2) No window anchored to this chant can meet both of
§21a's edges: a 20-semitone chant under a 12-semitone soprano leaves either the low edge or
the high edge off by the six semitones the chant is wider than a tenor. (3) The soprano does
not use its window's top in any variant: the planner draws each phrase's peak at 60–85% of
the window (my construction), so the movement ceiling is set by that draw, not by the
window. That is the §7.7 ceiling goal's work, item 5 of the list, and A2 (§22) now supplies
the peak above the final. Decision put to him: which register the soprano's window follows.

**Correction (2026-10-29, same day).** The "chant" in this section is not the chant. The
probe ran at the engine's default, adherence 0 (the free fabric, C43), where the chant does
not sound: the piece's Cantus line, which the probe read as the chant, is the engine's
composed Cantus voice, its window the form plan scaffold's compass widened six semitones
each way. The commissioned chants themselves (caught at the commissioner, 100 seeds) run a
median C4 to A4, a span of 9 [7 7 9 9 9 10 12 12 14], narrower than a Palestrina tenor, not
wider. The soprano's windows in the table were anchored to that source chant (the standing
stack, and `CorpusTopVoiceWindow`), while its rows were measured against the composed
Cantus voice, so the table's offsets mix two references and are not read further. Reading
(2) stands in substance, for the opposite reason: a 9-semitone chant under §21a's offsets
gives a 7-semitone soprano window, not 12. His answer the same day (RULINGS C62 second
amendment) removes the chant from the register question altogether: a voice's register
comes from its part. The corpus already measured the parts against the mode's final
(PALESTRINA_ANALYSIS.md §21d); in Dorian (360 movements) the tenor runs from the final to 14
above it, the top voice from 10 to 24 above, the bass from 7 below to 7 above.

### 3.7 Every voice's window from its part against the final (2026-10-29, RULINGS C62 third amendment)

His answer "number 1, definitely": a part's range is placed from the mode's final, as §21d
measures it. Built on the probe path (`MultiVoiceComposer.ProbePartWindowsFromFinal`, switch
EXTREMA_PROBE_PARTS "median" or "envelope"; production byte-identical), where the chant does
not sound (adherence 0): every florid voice's window is its position's §21d compass against
the final, the composed Cantus voice the tenor, and the below voices' clearance shift is not
applied. The final's octave puts the tenor's median lowest note nearest F3; all the probe's
chants are Dorian on D, so the final is D3. Median = the medians of the lowest and highest
note (tenor D3–E4, top voice C4–D5, alto F3–G4, bass G2–A3); envelope = the lowest note's
10th percentile to the highest note's 90th (tenor C3–A4, top voice G3–G5, alto C3–C5, bass
F2–E4). Design on (strength 60, late-peak price), 100 seeds.

**Two voices (1+0: the top voice and the composed Cantus voice; all 100 solved in each).**

| against the final (D3), med [10th … 90th] | standing windows | part windows, median | part windows, envelope | corpus, Dorian (§21d) |
|---|---|---|---|---|
| Cantus voice (the tenor): lowest | 2 [2 … 7] | 0 [0 … 0] | −2 [−2 … 0] | 0 (p10 −2) |
| Cantus voice (the tenor): highest | 24 [21 … 27] | 14 [10 … 14] | 19 [17 … 19] | 14 (p90 19) |
| top voice: lowest | 12 [10 … 15] | 10 [10 … 12] | 9 [5 … 14] | 10 (p10 5) |
| top voice: highest | 26 [24 … 29] | 24 [24 … 24] | 29 [26 … 29] | 24 (p90 29) |
| top voice: span, med [min..max] | 14 [7..20] | 14 [10..14] | 19 [8..24] | 12 [3..19] (§3.3) |
| top voice's ceiling touched once | 27% | 12% | 35% | 27% |

Reading: (1) the standing windows give the composed Cantus voice a median span of 20
semitones, from just above the final to two octaves above it, far wider than a tenor. (2) The median
windows put every piece on the median compass exactly: the voices fill their windows to both
edges in nearly every piece (the top voice's ceiling D5 in 98 of 100), so the corpus's
spread from piece to piece is gone. (3) The envelope windows let the voices run to the
corpus's outer edges in most pieces (the top voice's ceiling G5, the 90th percentile, in 65
of 100; the tenor's span 19 against the corpus's 14). Neither reproduces the corpus: the
voices fill whatever window they are given, so the window must itself vary from piece to
piece as the corpus's compasses do.

**Four voices (2+1: two above, the composed Cantus voice as the tenor, one below; 120 s per
piece).** Solved: standing 40 of 100, median **91**, envelope 59 (the failures time-outs but
one or two visit-cap exhaustions per run).

| against the final (D3), med [10th … 90th] | standing windows | part windows, median | part windows, envelope | corpus, Dorian (§21d) |
|---|---|---|---|---|
| top voice: lowest / highest | 18 [15 … 21] / 33 [29 … 34] | 10 [10 … 12] / 24 [24 … 24] | 7 [5 … 14] / 29 [27 … 29] | 10 (p10 5) / 24 (p90 29) |
| inner voice above the tenor: lowest / highest | 12 [9 … 14] / 26 [22 … 29] | 3 [3 … 3] / 17 [15 … 17] | −2 [−2 … 2] / 22 [19 … 22] | 3 (p10 −2) / 17 (p90 22) |
| Cantus voice (the tenor): lowest / highest | 3 [2 … 5] / 24 [21 … 26] | 0 [0 … 0] / 14 [14 … 14] | −2 [−2 … 0] / 19 [19 … 19] | 0 (p10 −2) / 14 (p90 19) |
| bottom voice: lowest / highest | −5 [−5 … 0] / 14.5 [12 … 17] | −7 [−7 … −5] / 7 [7 … 7] | −7 [−9 … −5] / 12 [9 … 14] | −7 (p10 −9) / 7 (p90 14) |
| top voice's ceiling per piece | B5 ×11, C6 ×7, up to G6 | D5 ×89 | G5 ×39, F5 ×16 | median D5, p90 G5 |

Reading: (4) the standing four-voice texture sits far above Palestrina's: the top voice's
compass runs a median 18 to 33 semitones above the final (A♭4 to B5 on D3), against the
corpus's 10 to 24 (C4 to D5); every voice is high, the bass by about seven semitones at the top.
(5) The median part windows more than double the solve rate (40 → 91 of 100): the voices are
spaced as Palestrina spaces them, and the search no longer runs out of time in an overstretched
texture. (6) As with two voices, each voice fills its window to both edges in nearly every
piece, so the median windows give every piece the same compass, and the envelope gives most
pieces the corpus's outer edges (and solves 59). The next step is a compass that varies from
piece to piece as the corpus's do; how it varies is put to him.

### 3.8 Each piece draws its own ranges (2026-10-29, RULINGS C62 fourth amendment)

His choice (1b): per piece, the tenor's compass is drawn against the final from §21d, then
each other voice's against that tenor from §21a's deciles. Built on the probe path (switch
EXTREMA_PROBE_PARTS "drawn"; `MultiVoiceComposer.DrawTenorCompass`, `DrawnPartWindow`;
production byte-identical). The tenor's lowest and highest note share one rank, linear
through §21d's 10th, 50th and 90th percentiles; each other voice draws one rank of its own,
shared by its two edges, linear between §21a's deciles; the draw has its own random stream
off the piece's seed. Same settings as §3.7, 100 seeds, all Dorian on D (final D3).

| against the final (D3), med [10th … 90th] | two voices (1+0), drawn | four voices (2+1), drawn | four voices, median (§3.7) | corpus, Dorian (§21d) |
|---|---|---|---|---|
| solved | 100 of 100 | **79** of 100 (19 time-outs, 2 visit-cap) | 91 | — |
| top voice: lowest / highest | 12 [9 … 17] / 24 [19 … 27] | 12 [9 … 17] / 22 [19 … 27] | 10 [10 … 12] / 24 [24 … 24] | 10 (p10 5) / 24 (p90 29) |
| inner voice above the tenor: lowest / highest | — | 5 [0 … 9] / 15 [12 … 21] | 3 [3 … 3] / 17 [15 … 17] | 3 (p10 −2) / 17 (p90 22) |
| Cantus voice (the tenor): lowest / highest | 0 [−2 … 5] / 14 [10 … 17] | 0 [−2 … 5] / 12 [10 … 17] | 0 [0 … 0] / 14 [14 … 14] | 0 (p10 −2) / 14 (p90 19) |
| bottom voice: lowest / highest | — | −5 [−9 … −5] / 7 [3 … 10] | −7 [−7 … −5] / 7 [7 … 7] | −7 (p10 −9) / 7 (p90 14) |
| top voice's ceiling per piece | F4 to G5, D5 ×23 the most | E4 to A5, D5 ×18 the most | D5 ×89 | median D5, p90 G5 |

Against the Cantus line (the tenor), four voices, med [10th … 90th], with §21a: top voice
lowest +11 [9 … 12] (corpus +12 [7 … 14]), highest +10 [7 … 12] (corpus +10 [7 … 12]); inner
voice +2 [0 … 7] / +3 [0 … 6] (corpus +3 [0 … 9] / +3 [0 … 8]); bottom voice −7 [−10 … −5] /
−7 [−8 … −5] (corpus −7 [−9 … −5] / −7 [−9 … −4]). Written spans, med: top 11, inner 12,
bottom 12, against the corpus's 12, 14 and 14.

Reading: (7) every piece now takes its own compass, and the voices stand against the tenor
as Palestrina's do, piece by piece. (8) The voices run a little narrower than Palestrina's
(spans 11 to 12 against 12 to 14) and the tenor's highest note a little low (12 against 14):
the shared rank holds the tenor's window at 12 to 14 semitones, never wider, and §21d's tenor
spread is reached only in placement, not in span. (9) Four voices solve 79 of 100, between
the median windows' 91 and the envelope's 59; the narrower draws are the harder pieces. (10)
The bottom voice's lowest note sits two semitones above the corpus's median (−5 against −7)
and never lower than −5 in the upper half of the pieces; the cause is not yet examined.

**In production since 2026-10-30** (RULINGS C62 fifth amendment, his words "per-piece
ranges"): the switch is now `MultiVoiceComposer.PartWindows`, Drawn by default; the
probe's EXTREMA_PROBE_PARTS "standing" gives the windows stacked on the chant, as before.

### 3.9 Each voice's two edges drawn separately (2026-10-30, RULINGS C62 sixth amendment)

His order: draw each voice's lowest and highest note separately, and measure. Two ways,
switch EXTREMA_PROBE_PARTS: "drawn-apart" = each edge a rank of its own from the same rows
(`DrawnEdgesSeparately`); "drawn-span" = the lowest note as before, then the span drawn from
the corpus's per-position spans (`DrawnLowestThenSpan`; deciles from
`Tools/PalestrinaCorpus/Results/ambitus.csv`, pooled over modes: top 10 12 12 12 12 14 14 14 15,
internal 10 12 12 13 14 14 15 16 17, tenor 10 12 13 14 14 14 15 16 16, bottom 12 12 14 14 14 15
15 16 17). Same settings as §3.7, 100 seeds, Dorian on D.

| written span, med [10th … 90th] (min..max for the top voice) | shared rank (§3.8) | edges apart | lowest, then span | corpus |
|---|---|---|---|---|
| two voices: solved | 100 | 91 | 100 | — |
| two voices: Cantus voice (tenor) | 12 [10 … 13] | 12 [9 … 17] | 12 [10 … 15] | 14 [10 … 16] |
| two voices: top voice, med [min..max] | 10 [6..14] | 12 [4..20] | 12 [7..15] | 12 [3..19] |
| four voices: solved | 79 | 73 | 76 | — |
| four voices: Cantus voice (tenor) | 12 [10 … 14] | 12 [7 … 17] | 12 [10 … 15] | 14 [10 … 16] |
| four voices: top voice, med [min..max] | 11 [6..14] | 10 [2..17] | 12 [8..15] | 12 [3..19] |
| four voices: inner voice, med [min..max] | 12 [7..14] | 12 [3..21] | 12 [8..17] | 14 [3..19] |
| four voices: bottom voice, med [min..max] | 12 [7..17] | 12 [8..17] | 12 [9..20] | 14 [0..20] |

Reading: (11) the top voice takes Palestrina's span only under "lowest, then span"; the
narrowest pieces (6 and 7 semitones) are gone. (12) "Edges apart" spreads the spans wider
than the corpus at both ends (top 2 to 17, inner 3 to 21) and solves the fewest. (13) Under
every draw the tenor, inner and bottom voices write a median 12, though "lowest, then span"
gives their windows a median of 14: they do not reach both edges of their windows, which
the median windows of §3.7 did. The cause is not yet examined. "Lowest, then span" went
into the app (the sixth amendment, the session's choice).

### 3.10 Parts by place in the texture, and the unisons (2026-10-30, RULINGS C62 seventh amendment)

His audition (seed 12346, one voice above the Cantus line and two below) showed unisons
in measures 33–35. The cause in the ranges: the Cantus line was always the tenor, so with
one voice above it, the voice under it took the corpus's rare "internal below the tenor"
range, almost the bass's. Built: `MultiVoiceComposer.PartPositionsByPlace` — top voice
outer-top, lowest outer-bottom, second from the bottom the tenor, the rest internal above
it. The probe now counts unisons on the quarter-note grid (switch EXTREMA_PROBE_CANTUS_TENOR
"1" restores the old assignment). 100 seeds, 120 s per piece, Dorian on D.

| | 1 above, 2 below: Cantus line the tenor | 1 above, 2 below: by place | 2 above, 1 below: by place | 2 above, 1 below: old ranges |
|---|---|---|---|---|
| solved | 61 | 48 (46 on a second run) | 75 (73) | 38 (37) |
| voice under the Cantus line, lowest / highest − final | −5 / 7 | 0 / 14 | — | — |
| beats with two voices on one pitch, per piece, med | 49% | 51% | 50% | 45% |
| adjacent pairs, unison share of both-sounding time | — | 18.0% | 18.9% | 17.1% |
| other pairs | — | 4.2% | 4.5% | 2.6% |
| by pair, numbered from the top | — | 1–2 8.7, 2–3 28.7, 3–4 16.3, 2–4 8.9 | 1–2 9.2, 2–3 28.2, 3–4 19.2, 2–4 9.7 | 1–2 8.9, 2–3 29.5, 3–4 12.6, 2–4 3.3 |

Corpus (PALESTRINA_ANALYSIS.md §3): adjacent pairs 5.46%, the other pairs 2.12%; two voices
alone (1+0) 0.5% of beats.

Reading: (14) the voice under the Cantus line now takes a tenor's range, but four voices
solve fewer pieces in this texture (46–48 against 61). (15) The unisons are older than the
range work and do not depend on it: about three times Palestrina's rate between adjacent
voices with the old ranges and the new. (16) The worst pair in every setup is the Cantus
line and the voice next to it (2–3), 28–29%, five times Palestrina's. The four-voice search
has no rule against two free voices sharing a pitch; the side-of-the-cantus refusal
(C9-28) is the only unison rule and is off where the chant does not sound. Cause of
(16) not yet examined.

**The follow-up (same day, at his "yes, but also look into 1b").** (17) The unisons follow
the PLACE of the pair, not the Cantus line: the alto–tenor pair shares a pitch 27–29% of
its time together whether the Cantus line is the alto (one above, two below) or the
tenor (two above, one below); tenor–bass 16–19%, soprano–alto 9%, soprano–bass 0%. The
rate follows how close the two voices' ranges sit (alto and tenor a median 3 semitones
apart in the corpus, §21a). The search's prices charge voices too FAR apart (beyond a
tenth, `AdjacencySpacing`), parallel unisons and hidden unisons; holding or arriving on a
unison costs nothing. (18) The solve drop was mostly the measurement: 100 searches shared
64 processor threads under a 120-s limit, and the same configuration gave 46, 48 and 54 on
three runs. With one search per physical core (EXTREMA_PROBE_THREADS 32) and 240 s:

| one above, two below | solved | within 30 s | within 60 s | within 120 s | median time | true dead ends |
|---|---|---|---|---|---|---|
| Cantus line the tenor (before) | 82 | 49 | 68 | 78 | 22.4 s | 18 (visit cap 14, budgets 4) |
| parts by place (now) | 84 | 45 | 60 | 76 | 27.5 s | 16 (visit cap 14, budgets 2) |

No piece reached the 240-s limit in either. The cost of the seventh amendment is speed,
not failure: 60 against 68 finish inside the app's first 60-s allotment (C43; past it the
app asks for more time). The 16–18 true dead ends are older and unchanged. Every solve rate
in §3.7–§3.10 was measured under the same 64-thread contention, so the comparisons between
columns stand but the absolute rates understate what one search on one core finishes.

### 3.11 A price on unisons (2026-10-30, RULINGS C96)

His "yes" to a price on two voices sharing a pitch, tuned toward the corpus's 5.46%
(adjacent) and 2.12% (the others). Built: `JointVoiceSearchEngine.UnisonPricePerVoice`,
charged in the candidate ranking once per judged voice sounding the candidate's pitch at
its attack (held or struck together), florid voices only; probe switch EXTREMA_PROBE_UNISON.
The probe now also classifies every unison attack by its decision: one legal pitch only (a
planned imitation or cadence tone, or nothing else legal), the search's first choice, or a
later choice after backtracking. One voice above, two below; 60 seeds, 64 threads, 120 s
(the crowded measurement: compare columns, not absolute counts).

| price per voice | 0 | 10 | 30 | 100 | 300 |
|---|---|---|---|---|---|
| solved of 60 | 41 | 40 | 42 | 36 | 47–48 |
| median solve time | ~30 s | 47 s | 54 s | 68 s | 66 s |
| adjacent pairs, unison share | 19.5% | 17.7% | 16.0% | 12.8% | 11.1% |
| other pairs | 5.3% | 4.3% | 4.2% | 3.6% | 2.7% |
| alto–tenor | ~28% | 27.3% | 24.3% | 19.4% | 16.9% |
| unison attacks per piece | 55 | — | — | — | 32 |
| of them: one legal pitch / first choice / later choice | 24 / 55 / 20% | — | — | — | 34 / 27 / 39% |

Reading: (19) the price works slowly: at 300 the adjacent pairs still share a pitch twice
as often as Palestrina's (11.1% against 5.46%), the others come near his (2.7% against
2.12%), and the search takes about twice as long. (20) About 11–13 unison attacks per piece
are tones with no alternative — the planners' fixed imitation and cadence tones, or
nothing else legal — and no price reaches them. (21) Under the price the rest are largely
the search's later choices after backtracking. NOT YET: which planned tones make the
forced unisons; production strength (left at 0, the app unchanged).

**Which planned tones make the forced unisons (same day, his "yes").** The probe reads the
tags the search writes on every note (D124: a cadence plan's role; a source pointer for
an imitation tone) for the forced note and its partner. Price 0, 60 seeds each:

| forced unisons, by what fixed the two notes | 1 above, 2 below (557) | 2 above, 1 below (717) |
|---|---|---|
| neither note planned ("free onto free") | 58% | 68% |
| a cadence plan's tone in one or both | 40% | 30% |
| of which two completing voices on the same planned close | — | 61 (8%) |
| an imitation entry's tone | 2% | 1% |

Reading: (22) imitation entries make almost none. (23) The cadence planner makes a third
or more: `CadencePlanner.PlanAltizans` closes every completing voice on the same tone, the
fifth above the cadence's final (t + 7, else t + 19), so two completing voices strike it
together; and the bass's planned close on the final meets another voice with no other legal
pitch. Palestrina's internal voices (PALESTRINA_ANALYSIS.md §24a) close on the final in some
octave about 41% of the time (5.6% in unison with the reference voice), the fifth 17.7%, a
third 14.0%, another pitch 12.6%, and rest 14.4%. (24) The majority, neither note planned,
are moments where the rules left one legal pitch and it was the unison. Forced unisons are a
quarter of all unison attacks; three quarters are chosen by the search.

**The completing voices' closes drawn (RULINGS C97), then the price again.** Built
`CadencePlanner.PlanCompletingVoice` (in production). Same settings, 60 seeds:

| | 1 above, 2 below: solved / median / within 60 s | adjacent | others | 2 above, 1 below: solved / median / within 60 s | adjacent | others |
|---|---|---|---|---|---|---|
| C97, price 0 | 42 / 40.8 s / 25 | 16.7% | 4.5% | 52 / 31.1 s / 44 | 15.9% | 4.1% |
| C97, price 100 | 45 / 32.3 s / 28 | 11.7% | 3.1% | 50 / 20.4 s / 42 | 11.6% | 2.4% |
| C97, price 300 | 45 / 44.0 s / 26 | 9.6% | 2.4% | 51 / 19.6 s / 44 | 9.6% | 2.2% |
| C97, price 1000 | 45 / 43.5 s / 26 | 9.5% | 2.4% | 51 / 20.1 s / 43 | 9.5% | 2.1% |
| corpus | | 5.46% | 2.12% | | 5.46% | 2.12% |

Reading: (25) with C97 the two completing voices no longer meet on a planned close (61 → 0
in 60 pieces) and the adjacent pairs fall about 3 points. (26) With C97 the price no longer
slows the search (the earlier slowdown came with the planned collisions). (27) The price's
effect stops growing at about 300: the other pairs reach Palestrina's rate, the adjacent
pairs stop at 9.5%, 1.75 times his. Of the unison attacks left at 1000, a third are the only
legal pitch, 28% the first choice (every alternative priced higher still) and 40% later
choices after backtracking. Production strength set to 300 (the session's choice). NOT YET:
which rules leave the unison as the only legal pitch.

### 3.12 Why the voices write 12 where their windows hold 14 (2026-10-30, his "yes")

The probe now prints each voice's window as the search was given it beside the compass the
voice wrote (`JointVoiceSearchEngine.ProbeSlotsSolved`, probe only). Production settings
(lowest note then span, C96 at 300, C97), Dorian on D, 60 seeds, 120 s. A = two voices above
the Cantus line and one below with the designs on (strength 60, late-peak price, the setting
of §3.7 to §3.9); B = the same with the designs off, as the app runs; C = one above and two
below, designs off. Semitones, median [10th … 90th]; "short" = how far the written edge
stops inside the window's lowest or highest PITCH OF THE MODE.

| position | window span (B / C) | written span (B / C) | low short; high short (every run) | both edges reached (A / B / C) | a note outside the window (A / B / C) |
|---|---|---|---|---|---|
| top voice | 12 / 12.5 | 12 / 12 | 0 [0 … 0]; 0 [0 … 0, 90th 0–2] | 75% / 88% / 88% | 4% / 4% / 7% |
| inner above the tenor | 14 / 14 | 12 / 12 | 0 [0 … 0]; 0 [0 … 0, 90th 0–2] | 83% / 91% / 91% | 0 |
| tenor | 14 / 14 | 12.5 / 14 | 0 [0 … 0]; 0 [0 … 0, 90th 0–1] | 85% / 82% / 91% | 0 / 0 / 18% |
| bottom voice | 14 / 14 | 12 / 14 | 0 [−3 … 0]; 0 [0 … 0, 90th 0–1] | 75% / 75% / 70% | 39% / 38% / 34% |

Reading: (28) the voices DO reach their windows: against the window's lowest and highest
pitch of the mode, the written edges stop short by nothing at the median and at the 80th
percentile, in every position and every run, and 70–91% of voices touch both. (29) The
semitones are lost in the DRAW: each window edge is drawn in semitones, five of the twelve
pitches of an octave lie outside the mode, and where an edge lands on one the voice's lowest
or highest note can only be the pitch of the mode one semitone inside. Worked through for a
drawn span of 14 from each of the twelve starting pitches in Dorian on D: five give 14,
four give 13, three give 12; a drawn 13 gives 12 or 13. The corpus's spans are measured between
written notes, always pitches of the mode, so a drawn span of 14 becomes 12 or 13 once the
edges fall on the mode. (30) The designs are not the cause (A and B alike). (31) The bottom
voice writes outside its window (below it, by up to three semitones) in about a third of
the pieces, and the tenor of C in 18%:
the cadence floor (C14.1, a below voice reaches the phrase final's lower octave at a
phrase's last two notes) and the C86 relief, both by rule. NOT BUILT: placing each drawn
edge on a pitch of the mode. (Built the same evening, §3.13.)

### 3.13 The drawn edges placed on the mode (2026-10-30, RULINGS C62 eighth amendment)

Each drawn range's lowest note moves to the nearest pitch of the mode, then its highest note
is the pitch of the mode nearest the drawn span above it (`MultiVoiceComposer.EdgesOnMode`);
in a diatonic mode every placement is a tie of one semitone either way, broken by the
piece's range stream. The tenor is placed first and the others are drawn against its placed
lowest note. Probe switch EXTREMA_PROBE_EDGES ("semitone" = the edges as drawn, before this
amendment). The runs of §3.12, B and C (designs off, as the app runs), repeated with the
edges on the mode as B2 and C2: Dorian on D, 60 seeds, 120 s, 32 threads. Written span,
median [10th … 90th], semitones; Palestrina's from `ambitus.csv` (the SpanDeciles rows).

| position | Palestrina | B (before) | B2 (on the mode) | C (before) | C2 (on the mode) |
|---|---|---|---|---|---|
| top voice | 12 [10 … 15] | 12 [10 … 14] | 12 [10 … 14] | 12 [10 … 14] | 12 [11 … 15] |
| inner above the tenor | 14 [10 … 17] | 12 [10 … 15] | 14 [12 … 17] | 12 [10 … 14] | 13 [12 … 16] |
| tenor | 14 [10 … 16] | 12.5 [10 … 15] | 14 [12 … 16] | 14 [10 … 16] | 14 [12 … 17] |
| bottom voice | 14 [12 … 17] | 12 [10 … 17] | 14 [11 … 17] | 14 [10 … 17] | 14 [10 … 17] |

| | B | B2 | C | C2 |
|---|---|---|---|---|
| pieces finished of 60 | 56 | 55 | 56 | 55 |
| both edges reached: top / inner / tenor / bottom | 88 / 91 / 82 / 75% | 73 / 87 / 85 / 64% | 88 / 91 / 91 / 70% | 89 / 76 / 87 / 65% |
| a note outside the range: tenor / bottom | 0 / 38% | 0 / 27% | 18 / 34% | 25 / 25% |

Reading: (32) with the edges on the mode the inner voice, the tenor and the bottom voice write
Palestrina's median 14, and their spread runs as his does; the top voice stays at his 12.
(33) In C the inner voice's place is the Cantus line's, which writes 13. (34) Pieces
finished are unchanged within what 60 pieces can show. (35) Fewer voices touch both edges
of their range, the inner, tenor and bottom ranges now holding more pitches of the mode for
the voice to fill. The top voice of B2 (73% against 88%) is not explained by that, its range
being 12 in both runs; it is not yet known whether it is more than the spread between runs. (36) Notes outside the range are the
cadence floor (C14.1) and the C86 relief, as before. Production: `PartWindowEdgesOnMode` =
true from 2026-10-30 evening; the app writes a different piece for the same seed.

## 4. The alternatives for jointness (how two voices in ONE phase see each other)

Jointness is only possible between voices written in the same phase; under C94 that is every
free voice. The alternatives here are about what "together" means inside the phase.

### 4.1 Alternative A — lookahead ranking within the column

When voice A is enumerated at a column where a co-voice B of the same phase also attacks and
is not yet placed, every candidate of A is ranked with B's cheapest reply added: for each
candidate pitch p of A, the least over B's candidates q of [B's line charge for q + the pair
charge of q against p + q's charges against the standing voices]. B's charges against the
standing voices are computed once per decision; only the pair (p, q) is judged per
combination. With two co-voices B and C, each reply is taken separately (the B–C pair is not
seen). B then decides after A as today, seeing A's placed note; the lookahead is an estimate
of what B will do, not a commitment.

- **What it changes:** the rank in `Enumerate`, in multi-voice phases only; the figure
  decisions, placement (`TryPlace`), the trail, backtracking, obligations, the trace and the
  resumability are untouched.
- **What it buys:** A takes the step when B can step with it, so the pair can move in
  parallel thirds, sixths and tenths wherever the price favors it; the ties and near-ties
  that the plan's §3.3 found are broken in the pair's favor.
- **Cost:** about K_A × M_B pair judgments per decision (the adaptive candidate count,
  twelve, against B's best six replies), roughly the work of three extra partners.
- **Limits:** approximate with three co-voices; blind to the sonority test and to
  obligations in B's reply.

### 4.2 Alternative B — the column as one decision (the joint tuple)

At a column, the voices of the phase that attack there are decided as ONE tuple. The tuple
list is ranked by the sum of every member's charges (line, pair among the members, pair
against the standing voices), built by a bounded inner search over the members' sorted
candidate lists with pruning (a partial sum already above the best complete tuple is cut).
Placement runs today's per-voice checks in tuple order (figures first, as today; the
whole-sonority test at the tuple's end, where the column-complete test already runs it); if
any member is refused the next tuple is tried; undo retracts the whole tuple; each member's
obligations are created as today.

- **What it changes:** the decision record (one entry per column, several notes), `Enumerate`,
  the placement loop, the resumable pop, the adaptive widening (per column), the trace
  events, the resumability of ISS-141, the probe hooks.
- **What it buys:** exact jointness within the column, three voices included.
- **Cost:** the tuple space is bounded by pruning (the plan's survivor counts average 3.8
  candidates per decision after the gates, 6.9 with no partner); the build touches every
  structure of the search; a week's work and a week's risk, every seed changing.
- **Limits:** the figures (rhythm) are still decided per voice.

### 4.3 Alternative C — a repair pass after the search

Keep the search exactly as it is. When the fabric is complete, walk the columns and
re-decide each column's free voices jointly (B's tuple ranking) with everything else
standing; accept a re-decision when it lowers the total charge; repeat left to right until
nothing changes or a bound is reached. Pinned tones (imitation, cadence) are never moved.
This is the bounded repair operator of `JOINT_SEARCH_FEASIBILITY.md` (2026-08-30), applied to
pairs, which that measurement found to be the evidence-backed middle form (64% of stuck
moments needed one note of one frozen voice moved).

- **What it changes:** nothing in the search; a new pass after it; the annotation record (C50)
  rewritten for the repaired notes.
- **What it buys:** a measured improvement on every piece; chains of parallel imperfects
  where consecutive columns improve; a cheap test of how much jointness is worth before B
  is built.
- **Limits:** local — a note whose neighbors forbid every alternative stays; it cannot raise
  the solve rate; it is a second mechanism beside the search.

### 4.4 Alternative D — planned paired passages (FOLDED into the designs by the C94 first amendment)

The form plan marks spans where two voices move as a pair — the same rhythm, parallel thirds
or sixths or tenths — realized the way the imitation planner pins subject tones. This is how
the corpus's LONG chains arise (10% of chains run past four, the longest 22): a passage sung
in thirds is a decision of the texture, not an accident of the search. It addresses the
tail, not the body (79% of the corpus's chains are of length two or three, incidental to two
voices that step). By the C94 first amendment this is one GOAL KIND of a voice's design —
the paired-motion goal of §7.0 — priced, not pinned, drawn in the context of the partner's
design.

### 4.5 Alternative E — prices alone

Measured and rejected in §3: parallel thirds stay at 5–6% in four voices at every price, and
weights past the scale break the hierarchy of charges.

## 5. Which voices are written together — what was put to him, and his answer (C94)

| option | phases | keeps | amends | measured (one note at a time, no jointness) |
|---|---|---|---|---|
| (i) as today | soprano; bass; inner together | all of C9-3, C9-32, C10-12 | nothing | 69 of 100 solved; thirds only between inner voices reachable |
| (ii) soprano, then the rest | soprano alone; then bass + inner together | C9-3b (the leader whole, its contour unbent — his C10-12 reason); the bass's precedence as first choice in its column | C9-3c and C9-32 | 96 of 100 solved; steps and thirds unchanged (§3.1) |
| (iii) all together | one phase | the register precedence as decision order in the column | C9-3 and C9-32; the soprano's contour then bends to the others | 98 of 100 solved in half a minute; steps and thirds unchanged |
| (iv) outer pair, then inner | soprano + bass together; inner | C9-32 | C9-3b; the soprano bends to the bass | 77 of 100; steps and thirds unchanged |

The session recommended (ii) with A, to keep the leader's contour by fixity. **His answer
(C94, verbatim in RULINGS.md):** the reason for writing the soprano first is to give it
maximum freedom in contour, to draw and carry the ear, which is done mostly by contour and
extrema; so rather than write the soprano first, give it a MUTABLE DESIGN first, which lets
it compromise to accommodate other values and achieve goals with slightly higher rankings
depending on context. That is (iii) — every voice written together — with the soprano's
contour and extrema carried by a priced design instead of by fixity. The jointness of §4 then
applies among all the voices.

## 6. The fill-in use (given voices)

Jointness never reaches a given voice: a voice the user supplies is fixed by nature (C62). A
free voice beside given voices steps with them only as far as the prices allow. The two-voice
measurement in §3 is the model of that use: after C93, with the similar-motion charge at
zero, the free voice's chains of parallel imperfects reach the corpus's rate. So the price
work of Stage 1c — splitting the similar-motion charge so that parallel thirds and sixths by
step pay less than other similar motion — is the lever for the fill-in use, independent of
§4 and §7, and is re-measured after C93 (the plan's §5.10 and §5.11). Where several voices
are missing beside given ones, §4 and §7 apply among the missing voices. A user-supplied
soprano takes no design.

## 7. The voices' mutable designs — the data, done with him

A design is a plan made before the search that the search prices against. It is the ISS-138
shape plan, now with a decided purpose (C94) and, by the C94 first amendment, a decided
shape in outline: EVERY voice may carry one; a design's goals are the voice's OWN (its
contour and extrema) or RELATIONAL (a relationship to a named other voice over a span — his
example, the alto and the soprano, or the alto and the tenor, moving in thirds); the designs
are assigned in an order, each drawn in the context of the goals already assigned.
`LINE_SHAPE_PLAN_DESIGN.md` asked five questions and leaned; `TOP_LINE_TENURE_PLAN.md` §2.3
and §3.5 drafted an object and its prices. What follows restates the alternatives for THIS
use, with the corpus numbers each would draw from. Every "lean" is mine; every choice is his.

### 7.0 The shape of a design (his amendment, as data)

**The design of one voice is a LIST of goals.** Each goal holds:

- **a span** — the phrase it governs (the engine's phrase: the chant's, or the form plan's
  point), or a range of given notes inside one;
- **a kind** — one of a small set, first two: OWN CONTOUR (the fields of §7.1) and PAIRED
  MOTION (a named partner slot, an interval family — thirds, sixths, tenths, or any
  imperfect consonance — and the motion wanted: parallel, the pair stepping together);
  further kinds as he names them ("etc.": contrary to a partner, an answer to a partner's
  entry, a register relation). **Corrected by his Q0 answer (C94 third amendment,
  2026-10-27):** the relational kind is a MOTION RELATION to a named partner, contrary
  motion the commoner ("the soprano moving in contrary motion to the bass"), the pair in
  thirds one case; one relational kind whose field names the motion (my construction);
- **a strength** — the weight its price carries; the mutability of C94 (zero = advice the
  search never hears; the scale's top = nearly a pin);
- **its fields**, by kind.

**Alternatives for the shape itself:**

- **(a) A list of goals per voice, kinds open** (above). Any voice, any number of goals, any
  kind over any span; a goal is one record with a kind tag; new kinds are new records in
  the list, no schema change elsewhere. The sketch and a window can edit it later.
- **(b) A fixed record per voice per phrase** — the own-contour fields plus one optional
  partner field (pair with slot X in family F). Smaller; one goal of each kind per phrase;
  a second relationship in one phrase, or a relationship over part of a phrase, needs the
  record widened.
- **(c) Relationships as their own plan beside the shape plans** — paired passages planned
  the way imitation entries are (a pair plan: two slots, a span, a family), the shape plan
  holding own goals only. Two objects; the "in the context of" order then runs across them.

Lean: (a). It is his statement as data — goals differ by voice, are assigned in order, and
"etc." wants the kinds open.

**What a relational goal refers to** (three readings, the choice shapes the search):

- **(i) The partner's LINE as it is written.** The alto's candidate is priced at search
  time against the partner's note placed in the column — the interval's family, and
  whether the alto's motion is parallel to the partner's. Needs the partner to decide
  first in the column (the precedence order of §7.4) or the lookahead of §4.1, under which
  the partner's choice already sees what the alto can answer. Works unchanged when the
  partner is a GIVEN voice (the fill-in use: "the alto in thirds with the given tenor").
- **(ii) The partner's DESIGN.** At planning time the alto's own contour is derived from the
  partner's design over the span (the partner's contour a third below), and priced as an
  own-line goal; the search never sees the pair. Simpler in the search; but when the
  partner departs from its design (it is mutable), the alto follows the design, not the
  partner, and the pair drifts apart.
- **(iii) Both:** the derived contour at planning (so the alto's design is coherent with the
  partner's), and the pair price at search (so the pair actually moves together).

Lean: (iii), with (i) alone where the partner has no design (a given voice).

**The assignment order** ("in the context of pre-existing goals"): the designs are drawn in
precedence order — the soprano's own goals first, then the bass's, then each inner voice's,
by register — and each later draw reads the designs already drawn: a voice paired to the
soprano over a span takes no own-contour goal contradicting the soprano's there; a voice
whose partner rests (the seam plan) over the span is not paired there; a cadence plan's
close bounds every trough. Alternatives: (a) the fixed precedence order above; (b) the
order drawn with the designs (which voice leads a passage is itself a decision of the
texture — the corpus's reduced sections are led by different pairs). Lean: (a) now; (b)
when the pair plans are drawn from the corpus's sectioning data.

**How the relational goals are drawn**: from the corpus — which pairs pair (adjacent
voices, the reduced-section pairs of `PALESTRINA_CORPUS_HEURISTICS.md` §8.3), how often and
how long (the chain-length distribution of §8.2: 19,792 chains, 90% of length 2–4, 10%
longer, up to 22) — which needs ONE measurement the corpus record does not yet hold: paired
passages by voice pair, with their lengths and their rhythm (same rhythm or not). That
measurement is the palestrina thread's; its absence does not block the data shape, only the
default rates. Or assigned by the user (the sketch), later.

### 7.1 What an OWN CONTOUR goal holds (the data)

- **(a) Extrema only.** Per phrase: the peak — where it falls (a share of the phrase's
  elapsed time, or a given-note index) and how high (a pitch or a degree) — and the trough
  — where (the edges, or the final) and how low. Nothing between. The corpus (§3.3): the
  top voice's peak at a median 0.286 of elapsed time, touched once 57.6% and at most twice
  82.7%; the minimum at a median 0.46, U-shaped (22% in the first tenth, 18% in the last),
  at the phrase's final 23.4%; successive peaks higher 33.5% / same 34.5% / lower 31.9%,
  median move two semitones. Sparse: the line is free between its extrema, which is where
  the other voices' values get their say. Cheapest to draw and to price.
- **(b) Contour and extrema** — the minimal `LineShapePlan` of `LINE_SHAPE_PLAN_DESIGN.md`
  Q3 plus the contour class: contour class (arch / rises / falls / level), the peak window
  and peak tone, the trough placement, the first move's direction, the final approach
  (step / repeat / leap). The corpus: opening imitative lines are arches 76.6%, open upward
  60.8%, peak at 0.40, rise 5 and fall 5 semitones; later lines arches 68.9%, peak 0.28,
  rise 3 fall 5; the top voice reaches its final by step 80.6%, leaves its peak by step
  71.7%. This is "contour and extrema" in his words, as data: the extrema of (a) with the
  body's class and the two ends' directions.
- **(c) A drafted line held softly.** Write the soprano alone first, as today (its own
  rules, no partner — the contour the engine already draws), then take that draft as the
  design: when the voices are written together, each soprano candidate pays by its
  distance from the draft's note, dearer at the draft's extrema. Dense: a whole target
  line. No new drawing machinery; but the draft was made blind to the other voices, so its
  interior is as arbitrary as its extrema are deliberate, and pricing distance from it
  holds the line to that arbitrary interior.

Lean: (b). It is what he named; (a) is its subset if the body's class and the ends prove
over-binding in audition; (c) prices the wrong thing between the extrema.

**ANSWERED 2026-10-27 (C94 fourth amendment):** (b), with his corrections. The extremum's
PITCH is the main field, priced the dearer; its place is approximate (a window). The
soprano's goal is its peak, the bass's its trough; the other extremum, and both of an inner
voice's, are of low concern (strength near zero, my construction). The contour — class,
first move, final approach — is DERIVED from the extrema, not drawn beside them: "Extrema
shape the contour rather than the contour shaping the extrema." So the record is an
extremum (pitch, place window, strength) per voice per phrase, the contour fields read off
it; the built `VoiceDesignGoal` (peak fraction and pitch) is the soprano's case only.

### 7.2 How the design is drawn

- **(a) From the corpus distributions**, seeded, per phrase of the soprano slot, conditioned
  on the phrase's place in the form (the opening phrase of a point against a later one —
  the two distributions above) and on what the form plan already fixes there (a cadence
  plan's close tone bounds the trough; an imitation entry's subject tones bound the opening
  move; a planned top-line hand-off, if the tenure plan is ever built, bounds the window).
  This is the plan's own draw, the way the cadence, imitation and seam plans are drawn.
- **(b) From a draft** (7.1 (c)): the draft's measured peak, trough, class and ends become
  the plan's fields; the draft is then discarded. Grounds the design in a line the engine
  could actually write; costs one linear soprano pass per attempt.
- **(c) From the user**, later: a sketched contour (the sketch surface) or a chosen class
  per phrase. Not now; the field set should not preclude it.

Lean: (a); (b) as the fallback if the corpus draw proves unreachable in context.

### 7.3 How the design prices (the mutability)

Plan-relative pricing only (`LINE_SHAPE_PLAN_DESIGN.md` Q4 (a); `TOP_LINE_TENURE_PLAN.md`
§3.5): before the peak window, a candidate above the running maximum by more than the
planned rise pays; inside the window, a candidate short of the peak tone pays nothing yet
(the peak is a goal, met by any note in the window); after the window, a candidate at or
above the peak pays (a second peak); the first move pays when it contradicts the planned
direction; the phrase-final candidate pays when its approach is not the planned one and
when the fall from the peak is short of the plan. Each term base × its own weight. The
weights are the mutability he asked for: at zero the design is advice the search never
hears; at the scale's top it is nearly a pin. The binding strength lives in ONE scalar per
role in the style profile (the LINE_SHAPE lean), the per-term weights beneath it as knobs
with [DESIGNER] drafts — or per plan, if a phrase should ever bind differently (no
measured need).

### 7.4 Who decides first in the column

With every voice in one phase, the order within a column is the one place C9-2's precedence
still acts. Alternatives: (a) most-constrained first, as today (C9-8) — the soprano decides
first only when it has the fewest candidates; (b) precedence first — the soprano, then the
bass, then the inner voices by constraint; (c) precedence first for the outer voices with
the lookahead of §4.1, so the soprano's choice already weighs what the bass and the inner
voices can answer. Lean: (c); under (a) the soprano's design would be priced after the
others had taken the column's consonances.

### 7.5 Where the design rides

A new optional request field on `JointVoiceSearchRequest` — a list of shape plans per
(slot, phrase), null for every caller without one (the house form, byte-identical) —
assembled in `MultiVoiceComposer` beside the cadence, imitation and seam plans, with its
options in `CounterpointPlanSettings` so a caller with no window sets them (D78). The plan
persists with the piece for the annotation record (C50), as the cadence and imitation plans
do; whether a note's record carries which term priced it is the C50 rule-id mechanism
(no schema change) — the plan's own fields are the new record.

### 7.6 The other voices

By the C94 first amendment every voice may carry a design; the soprano's is drawn first
(the assignment order of §7.0). The own-contour goal fits every role with its own corpus
rows: the bass's (peak at 0.273, the minimum at the final 45.9%, the final reached by leap
52.6%) and the internal voices' (the arch discipline nearly intact). The relational goals
are where the inner voices' designs differ from the outer voices': the alto paired to the
soprano or the tenor, the tenor to the bass. The first build draws own goals for every
voice and relational goals for the inner voices; the audition says whether the outer pair
wants relational goals too.

### 7.7 The movement level and the texture's edges (his two factors, 2026-10-27, with Q2)

Put with his answer that the trial line of §7.2 (b) is in the running ("Writing the voice
alone first and then saving only the extrema does not pose the problem finding solutions
that fit, which was the reason we rejected that"), verbatim: "Another factor is that
extrema need to be considered not just at the phrase level, but at the composition or
movement level. Also, with extreme voice crossing, it may be that the extrema don't plot
only in one voice."

**The movement level.** The corpus bears it out (§3.3 of the heuristics; PALESTRINA_ANALYSIS
§4 Movement level): the top voice's ceiling is touched a median of 3 times per movement,
once only in 357 of 1,319; reached within a single phrase in 500 of 1,319; the highest
phrase is the FIRST in 43.7% of movements, at a median position of 0.17 — a level returned
to, not one late summit; successive phrase maxima higher 33.5% / same 34.5% / lower 31.9%,
median move 2 semitones. The bottom voice's floor mirrors it (343 once; 487 single-phrase;
median position 0.26). The design that follows the C94 first amendment's own order: a
MOVEMENT-LEVEL goal per outer voice (the soprano's ceiling pitch, the bass's floor pitch,
each with an approximate place and a count of phrases that touch it) assigned FIRST, and
the phrase goals drawn in its context — no phrase peak above the ceiling, a few phrases
(about three) touching it, the rest below. Under (b) the ceiling comes free from a trial
of the whole voice; under (a) it is a draw from the rows above.

**The texture's edges.** The top-line tenure plan's measurement (`TOP_LINE_TENURE_PLAN.md`
§1): rank 0 holds the top of the texture 76.1% of the sounding time; the top trades owner
about 21 times per 100 semibreves; two thirds of the hand-offs are crossings with both
voices sounding. So about a quarter of the time the texture's highest note is in another
voice. Reading: the extremum goals of C94's fourth amendment are goals of the TEXTURE'S
EDGE — the top edge's ceiling, the bottom edge's floor — carried BY DEFAULT by the soprano
and the bass, and transferred to a crossing voice where the plan (a tenure plan, if ever
built) or the search puts that voice on the edge at the planned extremum. The inner
voices' "low concern" for extrema then falls out of the same rule: an inner voice's
extremum matters only while the voice holds an edge. My construction, flagged; the price
in the search — on the column's top candidate once the column is decided, or on the
first-deciding voice's — is for Q3. Nothing of either factor is built.

### 7.8 What does NOT change

The figure (rhythm) decisions; the imitation, cadence and seam plans and their pins; the
pair rules and the line rules (C93); the whole-sonority test; the rebuild ladder (now a
rebuild of the one phase under a new salt, with a fresh draw of the design per attempt —
the failure policy of `TOP_LINE_TENURE_PLAN.md` §3.7 in its simplest form).

## 8. Order of work, each step gated on measurement and his word

1. His answers to §10, one at a time: the data (Q1), the draw (Q2), the column order (Q3).
2. Build the design's object, draw and prices, and the one-phase composition, with today's
   one-note-at-a-time decisions; measure: solve rate, the soprano's contour against the
   corpus's §3.3 rows (peak position, peak uniqueness, final approach), steps, parallel
   thirds, contrary.
3. Build A (the lookahead); measure the same.
4. Re-measure Stage 1c (the similar-motion split) on top, in four voices and in two.
5. If A plateaus short of the corpus, B or C by his choice; D later, its own plan.

## 9. LIMITATIONS

1. Every seed's music in the joint engine changes again at each step; stored auditions will
   not reproduce.
2. C9-3b, C9-3c and C9-32 are amended by C94; the soprano's contour is held by a price, not
   by fixity — how strongly it holds is a knob whose right value is unmeasurable before
   audition (over-binding gives stiff lines, under-binding gives the shapeless lines of
   ISS-138).
3. A is approximate with three co-voices and blind to the sonority test; how much of the
   thirds gap it closes is unknowable until measured.
4. Jointness never reaches a given voice; the fill-in use rests on prices.
5. The solve rate and the time per piece may rise or fall; measured at every step. All
   voices together solved 98 of 100 without a design; the design's prices may cost some of
   that.
6. Two voices step together only where both attack at the column; the figure decisions are
   untouched here. The generator's both-moved share (51% of transitions) already exceeds the
   corpus's (37%), so attack coincidence is not today's shortage, but the rhythmic
   independence planned in `TOP_LINE_TENURE_PLAN.md` §3.4 will later reduce it.
7. Chains longer than four are unlikely without D.
8. The probe compares shares; it does not hear. His audition is the judge of each step.
9. The design is drawn per phrase of the engine's phrase (the chant's, or the form plan's
   point); the corpus's phrase is the rest-delimited line (TOP_LINE_TENURE §5.10).
10. The top line of the corpus is a relay between voices (the synthetic top line); a design
    for the soprano SLOT shapes that slot's line, not the relay. The tenure plan is a
    separate decision, untouched here.

## 10. Questions for him (one at a time)

- **Q0.** The shape of a design (§7.0): a list of goals per voice, each over a span, of a
  kind (own contour, paired motion, more as named), with a strength; the designs assigned
  in precedence order, each in the context of those already assigned; a relational goal
  priced against the partner's line as written and coherent with the partner's design.
  Confirm, or correct the shape. **ANSWERED 2026-10-27 (C94 third amendment):** confirmed
  — shape (a), reference (iii), order (a) — with his correction that a relational goal is
  any motion relation to another voice, contrary motion (the soprano against the bass) the
  commoner, thirds one case.
- **Q1.** What an own-contour goal holds (§7.1): (a) the extrema only, (b) contour and
  extrema — the class, the peak window and tone, the trough, the first move, the final
  approach — or (c) a drafted line held softly? **ANSWERED 2026-10-27 (C94 fourth
  amendment):** (b); the pitch of the extremum matters most, its place approximately; the
  soprano's peak, the bass's trough, the inner voices' extrema of low concern; the
  extrema shape the contour, not the reverse.
- **Q2.** How the goals are drawn (§7.2, §7.0): from the corpus distributions conditioned on
  the form plan, or from a draft; the paired passages' rates from a corpus measurement not
  yet made. **MEASURED 2026-10-27 (§3.3), at his "Always measure first":** the lone
  soprano's movement ceiling is corpus-like (pitch, touches, which phrase), its place within
  the phrase is not (it climbs to the last note); the lone bass's floor is the window's
  edge, dipped to once, late. Lean: the trial line for the soprano's ceiling pitch and its
  phrases, the corpus rows for the place, the touches, the approach, the span, and the
  bass's floor. His two factors (§7.7) fold into the same ruling. **ANSWERED 2026-10-27
  (C95):** the source is the corpus's rows, (a); the trial line is no source (its extrema
  were the fault); the baseline is corrected to conform — §3.4, the pin-aware peak goal.
- **Q3.** Who decides first in the column (§7.4).
- **Q4.** Then the jointness: A first, with B or C only if A plateaus.
